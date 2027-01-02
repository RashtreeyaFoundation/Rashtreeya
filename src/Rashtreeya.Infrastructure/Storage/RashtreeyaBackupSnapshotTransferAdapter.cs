// SPDX-License-Identifier: Apache-2.0
// Copyright 2026 Rashtreeya / Innvt contributors.

using System.Security.Cryptography;
using Innvt.Framework.Contracts.Onboarding;
using Microsoft.Data.Sqlite;
#if !INNVT_FRAMEWORK_OPENSOURCE
using Innvt.Framework.Abstractions.Onboarding;
#endif

namespace Rashtreeya.Infrastructure.Storage;

/// <summary>
/// Wave 38 SQLCipher snapshot export, read-only integrity verification, and verified restore adapter
/// for <see cref="RashtreeyaVaultStore"/>. Normalizes every backup snapshot to single-file
/// <c>PRAGMA journal_mode = DELETE</c> with zero <c>-wal</c>/<c>-shm</c> sidecar files and verifies
/// read-only <c>PRAGMA integrity_check(1)</c> + key-fingerprint continuity in both <c>LocalSource</c>
/// and Apache-2.0 <c>OpenSource</c> build modes.
/// </summary>
public sealed class RashtreeyaBackupSnapshotTransferAdapter :
    IInnvtContractBackupSnapshotTransferAdapter
#if !INNVT_FRAMEWORK_OPENSOURCE
    , IBackupSnapshotTransferAdapter
#endif
{
    public const string VaultDatabaseFileName = "civic-vault.db";
    private const long MinimumEstimatedBackupBytes = 64L * 1024L;
    private static readonly byte[] PlaintextSqliteHeader = "SQLite format 3\0"u8.ToArray();

    private readonly string _vaultPassphrase;
    private readonly string _appVersion;
    private readonly string _hexKey;
    private readonly SemaphoreSlim _snapshotLock = new(1, 1);

    public RashtreeyaBackupSnapshotTransferAdapter(
        string vaultPassphrase,
        string appVersion = "0.1.0")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(vaultPassphrase);
        ArgumentException.ThrowIfNullOrWhiteSpace(appVersion);

        _vaultPassphrase = vaultPassphrase;
        _appVersion = appVersion.Trim();

        var keyBytes = RashtreeyaVaultStore.DeriveVaultKeyBytes(vaultPassphrase);
        try
        {
            _hexKey = Convert.ToHexString(keyBytes);
            KeyFingerprintSha256 = Convert.ToHexString(SHA256.HashData(keyBytes)).ToLowerInvariant();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(keyBytes);
        }
    }

    /// <summary>64-hex lowercase SHA-256 fingerprint of the derived SQLCipher vault key.</summary>
    public string KeyFingerprintSha256 { get; }

    public Task<long> EstimateBackupSizeBytesAsync(string liveVaultDirectory, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentException.ThrowIfNullOrWhiteSpace(liveVaultDirectory);

        var dbPath = Path.Combine(liveVaultDirectory, VaultDatabaseFileName);
        long total = 0;
        if (File.Exists(dbPath))
        {
            total += new FileInfo(dbPath).Length;
        }

        var walPath = dbPath + "-wal";
        if (File.Exists(walPath))
        {
            total += new FileInfo(walPath).Length;
        }

        return Task.FromResult(Math.Max(MinimumEstimatedBackupBytes, total));
    }

#if !INNVT_FRAMEWORK_OPENSOURCE
    public Task ExportConsistentBackupSnapshotAsync(
        string liveVaultDirectory,
        string stagingDirectory,
        InnvtBackupMigrationRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ExportConsistentSnapshotCoreAsync(liveVaultDirectory, stagingDirectory, cancellationToken);
    }

    public Task RestoreVerifiedBackupAsync(
        string sourceDirectory,
        string liveVaultDirectory,
        InnvtBackupArchiveManifest manifest,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        return RestoreVerifiedBackupCoreAsync(
            sourceDirectory,
            liveVaultDirectory,
            manifest.KeyFingerprintSha256,
            manifest.Files.Select(static f => f.RelativePath),
            cancellationToken);
    }
#endif

    public Task ExportConsistentBackupSnapshotAsync(
        string liveVaultDirectory,
        string stagingDirectory,
        InnvtContractBackupMigrationRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ExportConsistentSnapshotCoreAsync(liveVaultDirectory, stagingDirectory, cancellationToken);
    }

    public Task RestoreVerifiedBackupAsync(
        string sourceDirectory,
        string liveVaultDirectory,
        InnvtContractBackupArchiveManifest manifest,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        return RestoreVerifiedBackupCoreAsync(
            sourceDirectory,
            liveVaultDirectory,
            manifest.KeyFingerprintSha256,
            manifest.Files.Select(static f => f.RelativePath),
            cancellationToken);
    }

    public async Task<bool> VerifyEncryptedBackupFileAsync(
        string backupFilePath,
        string expectedKeyFingerprintSha256,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(backupFilePath) || !File.Exists(backupFilePath))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(expectedKeyFingerprintSha256)
            || !string.Equals(expectedKeyFingerprintSha256.Trim(), KeyFingerprintSha256, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // Only single-file normalized backups without WAL/SHM sidecars are accepted.
        if (File.Exists(backupFilePath + "-wal") || File.Exists(backupFilePath + "-shm"))
        {
            return false;
        }

        // Verify the file is encrypted at rest (never a plaintext SQLite header).
        try
        {
            var header = new byte[PlaintextSqliteHeader.Length];
            await using var fs = new FileStream(backupFilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (fs.Length < 4096)
            {
                return false;
            }

            var read = await fs.ReadAsync(header, cancellationToken).ConfigureAwait(false);
            if (read == PlaintextSqliteHeader.Length && header.AsSpan().SequenceEqual(PlaintextSqliteHeader))
            {
                return false;
            }
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }

        return await VerifySqlCipherReadOnlyIntegrityAsync(backupFilePath, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Exports a consistent encrypted SQLCipher snapshot of <c>civic-vault.db</c> into
    /// <paramref name="stagingDirectory"/> normalized to <c>PRAGMA journal_mode = DELETE</c>
    /// with zero <c>-wal</c>/<c>-shm</c> sidecars and verified via read-only <c>PRAGMA integrity_check(1)</c>.
    /// </summary>
    public async Task ExportConsistentSnapshotCoreAsync(
        string liveVaultDirectory,
        string stagingDirectory,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(liveVaultDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(stagingDirectory);
        cancellationToken.ThrowIfCancellationRequested();

        await _snapshotLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            RashtreeyaSqlCipherRuntime.EnsureInitialized();
            Directory.CreateDirectory(liveVaultDirectory);
            Directory.CreateDirectory(stagingDirectory);

            var liveDbPath = Path.Combine(liveVaultDirectory, VaultDatabaseFileName);
            if (!File.Exists(liveDbPath))
            {
                var bootstrapStore = new RashtreeyaVaultStore(liveDbPath, _vaultPassphrase, _appVersion);
                await bootstrapStore.InitializeAsync(cancellationToken).ConfigureAwait(false);
            }

            // 1. Flush any live WAL frames cleanly into the encrypted main database file without changing live journal mode.
            await using (var liveConn = await OpenEncryptedConnectionAsync(liveDbPath, SqliteOpenMode.ReadWrite, cancellationToken).ConfigureAwait(false))
            {
                await using (var busyCmd = liveConn.CreateCommand())
                {
                    busyCmd.CommandText = "PRAGMA busy_timeout = 5000; PRAGMA wal_checkpoint(TRUNCATE);";
                    await busyCmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                }

                var liveIntegrity = await ExecuteIntegrityCheckAsync(liveConn, cancellationToken).ConfigureAwait(false);
                if (!liveIntegrity)
                {
                    throw new InvalidDataException("Live encrypted SQLCipher vault failed pre-backup integrity verification.");
                }
            }

            // 2. Copy encrypted database (and any remaining WAL frames if a concurrent reader existed) into staging.
            var stagedDbPath = Path.Combine(stagingDirectory, VaultDatabaseFileName);
            var stagedWalPath = stagedDbPath + "-wal";
            var stagedShmPath = stagedDbPath + "-shm";

            File.Copy(liveDbPath, stagedDbPath, overwrite: true);
            var liveWalPath = liveDbPath + "-wal";
            var liveShmPath = liveDbPath + "-shm";
            if (File.Exists(liveWalPath) && new FileInfo(liveWalPath).Length > 0)
            {
                File.Copy(liveWalPath, stagedWalPath, overwrite: true);
                if (File.Exists(liveShmPath))
                {
                    File.Copy(liveShmPath, stagedShmPath, overwrite: true);
                }
            }

            // 3. Normalize staged copy to journal_mode=DELETE so zero -wal/-shm sidecars exist in backups.
            await using (var stagedConn = await OpenEncryptedConnectionAsync(stagedDbPath, SqliteOpenMode.ReadWrite, cancellationToken).ConfigureAwait(false))
            {
                await using var normalizeCmd = stagedConn.CreateCommand();
                normalizeCmd.CommandText = "PRAGMA wal_checkpoint(TRUNCATE); PRAGMA journal_mode = DELETE;";
                var journalMode = await normalizeCmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) as string;
                if (!string.Equals(journalMode, "delete", StringComparison.OrdinalIgnoreCase))
                {
                    await using var modeCheck = stagedConn.CreateCommand();
                    modeCheck.CommandText = "PRAGMA journal_mode;";
                    var confirmedMode = await modeCheck.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) as string;
                    if (!string.Equals(confirmedMode, "delete", StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidDataException($"Staged backup could not be normalized to journal_mode=DELETE (actual: '{confirmedMode}').");
                    }
                }
            }

            // Ensure no transient WAL/SHM sidecar remains in stagingDirectory.
            if (File.Exists(stagedWalPath))
                File.Delete(stagedWalPath);
            if (File.Exists(stagedShmPath))
                File.Delete(stagedShmPath);

            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(stagedDbPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }

            // 4. Confirm the normalized staged snapshot passes read-only SQLCipher integrity_check(1).
            var verified = await VerifyEncryptedBackupFileAsync(stagedDbPath, KeyFingerprintSha256, cancellationToken).ConfigureAwait(false);
            if (!verified)
            {
                throw new InvalidDataException("Normalized SQLCipher backup snapshot failed post-export read-only verification.");
            }
        }
        finally
        {
            _snapshotLock.Release();
        }
    }

    private async Task RestoreVerifiedBackupCoreAsync(
        string sourceDirectory,
        string liveVaultDirectory,
        string manifestKeyFingerprintSha256,
        IEnumerable<string> manifestRelativePaths,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(liveVaultDirectory);
        cancellationToken.ThrowIfCancellationRequested();

        var relativeDb = manifestRelativePaths.FirstOrDefault(
            static p => p.EndsWith(".db", StringComparison.OrdinalIgnoreCase))
            ?? VaultDatabaseFileName;
        var sourceDbPath = Path.Combine(sourceDirectory, relativeDb);

        var verified = await VerifyEncryptedBackupFileAsync(sourceDbPath, manifestKeyFingerprintSha256, cancellationToken)
            .ConfigureAwait(false);
        if (!verified)
        {
            throw new InvalidDataException("Target backup failed read-only SQLCipher integrity or key-fingerprint verification; restore aborted.");
        }

        await _snapshotLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Directory.CreateDirectory(liveVaultDirectory);
            var liveDbPath = Path.Combine(liveVaultDirectory, VaultDatabaseFileName);
            var tempRestorePath = Path.Combine(liveVaultDirectory, $".civic-vault-restore-{Guid.NewGuid():N}.tmp");

            try
            {
                File.Copy(sourceDbPath, tempRestorePath, overwrite: true);
                if (!OperatingSystem.IsWindows())
                {
                    File.SetUnixFileMode(tempRestorePath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
                }

                var tempVerified = await VerifySqlCipherReadOnlyIntegrityAsync(tempRestorePath, cancellationToken).ConfigureAwait(false);
                if (!tempVerified)
                {
                    throw new InvalidDataException("Copied restore payload failed read-only integrity check.");
                }

                SqliteConnection.ClearAllPools();
                var liveWal = liveDbPath + "-wal";
                var liveShm = liveDbPath + "-shm";
                if (File.Exists(liveWal))
                    File.Delete(liveWal);
                if (File.Exists(liveShm))
                    File.Delete(liveShm);

                File.Move(tempRestorePath, liveDbPath, overwrite: true);
            }
            finally
            {
                if (File.Exists(tempRestorePath))
                {
                    try
                    {
                        File.Delete(tempRestorePath);
                    }
                    catch (IOException)
                    {
                        // Best-effort temporary file cleanup.
                    }
                }
            }
        }
        finally
        {
            _snapshotLock.Release();
        }
    }

    private async Task<bool> VerifySqlCipherReadOnlyIntegrityAsync(string databasePath, CancellationToken cancellationToken)
    {
        try
        {
            RashtreeyaSqlCipherRuntime.EnsureInitialized();
            await using var conn = await OpenEncryptedConnectionAsync(databasePath, SqliteOpenMode.ReadOnly, cancellationToken)
                .ConfigureAwait(false);
            return await ExecuteIntegrityCheckAsync(conn, cancellationToken).ConfigureAwait(false);
        }
        catch (SqliteException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private async Task<SqliteConnection> OpenEncryptedConnectionAsync(
        string databasePath,
        SqliteOpenMode mode,
        CancellationToken cancellationToken)
    {
        var csb = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = mode,
            Pooling = false,
        };
        var conn = new SqliteConnection(csb.ToString());
        await conn.OpenAsync(cancellationToken).ConfigureAwait(false);

        await using var keyCmd = conn.CreateCommand();
        keyCmd.CommandText = $"PRAGMA key = \"x'{_hexKey}'\"; PRAGMA cipher_memory_security = ON;";
        await keyCmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        return conn;
    }

    private static async Task<bool> ExecuteIntegrityCheckAsync(SqliteConnection conn, CancellationToken cancellationToken)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA integrity_check(1);";
        var result = await cmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) as string;
        return string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase);
    }
}
