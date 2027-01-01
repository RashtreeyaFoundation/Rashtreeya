// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using System.Collections.Immutable;
using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Innvt.Framework.Contracts.Storage;
using Microsoft.Data.Sqlite;
using Rashtreeya.Core.Contracts;
using Rashtreeya.Core.Domain;
#if !INNVT_FRAMEWORK_OPENSOURCE
using Innvt.Framework.Abstractions.Lifecycle;
using Innvt.Framework.Core.Recovery;
#endif

namespace Rashtreeya.Infrastructure.Storage;

/// <summary>Portable migration outcome across both LocalSource and OpenSource builds.</summary>
public enum RashtreeyaVaultMigrationOutcome
{
    UpToDate = 0,
    Migrated = 1,
    RestoredPreMigrationSnapshotAfterFailure = 2,
    IntegrityCheckFailedBeforeMigration = 3,
    ChecksumMismatch = 4,
    DowngradeDetected = 5,
    Failed = 6,
}

/// <summary>Immutable SQL schema migration step executed inside Wave 35's zero-loss migration runner.</summary>
public sealed record RashtreeyaSqlMigrationStep(
    int TargetVersion,
    string Name,
    string Description,
    string SqlScript);

/// <summary>Structured summary emitted by Wave 35's protected SQLCipher startup migration pass.</summary>
public sealed record RashtreeyaVaultMigrationReport(
    RashtreeyaVaultMigrationOutcome Outcome,
    int InitialSchemaVersion,
    int FinalSchemaVersion,
    IReadOnlyList<int> AppliedVersions,
    string? PreMigrationSnapshotPath,
    string? PreMigrationSnapshotSha384,
    bool IntegrityCheckPassed,
    bool RestoredFromSnapshot,
    string? DiagnosticMessage);

/// <summary>
/// Raised when Wave 35 zero-loss startup migration detects a schema downgrade, checksum mismatch,
/// pre-migration corruption, or a failed upgrade whose pre-update snapshot was safely restored.
/// </summary>
public sealed class RashtreeyaVaultMigrationException : InvalidOperationException
{
    public RashtreeyaVaultMigrationException(RashtreeyaVaultMigrationReport report)
        : base(report.DiagnosticMessage ?? $"Rashtreeya vault migration failed with outcome {report.Outcome}.")
    {
        ArgumentNullException.ThrowIfNull(report);
        Report = report;
    }

    public RashtreeyaVaultMigrationReport Report { get; }

#if !INNVT_FRAMEWORK_OPENSOURCE
    public InnvtStartupRecoveryReason RecoveryReason => Report.Outcome switch
    {
        RashtreeyaVaultMigrationOutcome.DowngradeDetected => InnvtStartupRecoveryReason.DowngradeRequired,
        RashtreeyaVaultMigrationOutcome.RestoredPreMigrationSnapshotAfterFailure => InnvtStartupRecoveryReason.MigrationFailedRestored,
        _ => InnvtStartupRecoveryReason.ProfileCorruptOrLocked,
    };
#endif
}

/// <summary>
/// Local-first AES-256 SQLCipher encrypted Civic Vault persisting policy deconstructions,
/// 6-part statement analyses, Unicode/Indic FTS5 full-text search index, and accessibility preferences.
/// Protected by Innvt Framework Wave 35 zero-loss automatic migrations (<c>PRAGMA wal_checkpoint(TRUNCATE)</c>,
/// pre/post <c>PRAGMA integrity_check(1)</c>, SHA-384 <c>.pre-v*.bak</c> rolling snapshots, automatic restore
/// on failure, and schema downgrade protection) in both <c>LocalSource</c> and <c>OpenSource</c> modes.
/// </summary>
public sealed class RashtreeyaVaultStore : IRashtreeyaVaultStore
{
    public const string ApplicationId = "com.rashtreeya.app";
    public const int CurrentSchemaVersion = 2;

    public static readonly IReadOnlyList<RashtreeyaSqlMigrationStep> CanonicalMigrations =
    [
        new RashtreeyaSqlMigrationStep(
            TargetVersion: 1,
            Name: "001_initial_civic_vault_schema",
            Description: "Initial encrypted Civic Vault tables (policies, statements, FTS5 brief index, settings).",
            SqlScript: """
                CREATE TABLE IF NOT EXISTS civic_policies (
                    document_id TEXT PRIMARY KEY NOT NULL,
                    title TEXT NOT NULL,
                    language_code TEXT NOT NULL,
                    country_pack_id TEXT NOT NULL,
                    updated_at_utc TEXT NOT NULL,
                    payload_json TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS civic_statements (
                    analysis_id TEXT PRIMARY KEY NOT NULL,
                    speaker TEXT NOT NULL,
                    language_code TEXT NOT NULL,
                    quote_ring INTEGER NOT NULL,
                    updated_at_utc TEXT NOT NULL,
                    payload_json TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS civic_brief_index (
                    brief_id TEXT PRIMARY KEY NOT NULL,
                    title TEXT NOT NULL,
                    kind_badge TEXT NOT NULL,
                    source_citation TEXT NOT NULL,
                    meta_line TEXT NOT NULL,
                    trust_ring INTEGER NOT NULL,
                    language_code TEXT NOT NULL,
                    updated_at_utc TEXT NOT NULL
                );

                CREATE VIRTUAL TABLE IF NOT EXISTS civic_briefs_fts USING fts5(
                    brief_id UNINDEXED,
                    title,
                    kind_badge,
                    body_text
                );

                CREATE TABLE IF NOT EXISTS civic_settings (
                    setting_key TEXT PRIMARY KEY NOT NULL,
                    payload_json TEXT NOT NULL
                );
                """),
        new RashtreeyaSqlMigrationStep(
            TargetVersion: 2,
            Name: "002_civic_vault_indexes_and_audit_metadata",
            Description: "Adds language-scoped brief index and vault continuity metadata table.",
            SqlScript: """
                CREATE INDEX IF NOT EXISTS idx_civic_brief_index_lang_updated
                    ON civic_brief_index (language_code, updated_at_utc DESC);

                CREATE TABLE IF NOT EXISTS civic_vault_audit_metadata (
                    meta_key TEXT PRIMARY KEY NOT NULL,
                    meta_value TEXT NOT NULL,
                    updated_at_utc TEXT NOT NULL
                );
                """),
    ];

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly string _databasePath;
    private readonly string _appVersion;
    private readonly string? _snapshotDirectory;
    private string _hexKey;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _schemaReady;

    public RashtreeyaVaultStore(
        string databasePath,
        string passphrase,
        string appVersion = "0.1.0",
        string? snapshotDirectory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(passphrase);
        ArgumentException.ThrowIfNullOrWhiteSpace(appVersion);

        _databasePath = Path.GetFullPath(databasePath);
        _appVersion = appVersion.Trim();
        _snapshotDirectory = string.IsNullOrWhiteSpace(snapshotDirectory) ? null : Path.GetFullPath(snapshotDirectory);
        _hexKey = DeriveVaultHexKey(passphrase);
    }

    public string DatabasePath => _databasePath;
    public RashtreeyaVaultMigrationReport? LastMigrationReport { get; private set; }

    public static byte[] DeriveVaultKeyBytes(string passphrase)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passphrase);
        return SHA256.HashData(Encoding.UTF8.GetBytes($"rashtreeya-civic-vault-v1:{passphrase}"));
    }

    private static string DeriveVaultHexKey(string passphrase) =>
        Convert.ToHexString(DeriveVaultKeyBytes(passphrase));

    public Task InitializeAsync(CancellationToken ct = default) =>
        InitializeWithMigrationsAsync(CanonicalMigrations, ct);

    /// <summary>
    /// Runs Wave 35's zero-loss forward migration runner with WAL checkpoint, pre/post integrity check,
    /// SHA-384 rolling snapshots (max 3 retained), automatic restore on failure, and downgrade protection.
    /// </summary>
    public async Task<RashtreeyaVaultMigrationReport> InitializeWithMigrationsAsync(
        IReadOnlyList<RashtreeyaSqlMigrationStep> migrations,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(migrations);

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            RashtreeyaSqlCipherRuntime.EnsureInitialized();
            var dir = Path.GetDirectoryName(_databasePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            await using var conn = await OpenEncryptedConnectionAsync(ct).ConfigureAwait(false);
            var report = await RunProtectedMigrationsAsync(conn, migrations, ct).ConfigureAwait(false);
            LastMigrationReport = report;

            if (report.Outcome is not (RashtreeyaVaultMigrationOutcome.UpToDate or RashtreeyaVaultMigrationOutcome.Migrated))
            {
                _schemaReady = false;
                throw new RashtreeyaVaultMigrationException(report);
            }

            _schemaReady = true;
            return report;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Re-keys the encrypted SQLCipher vault inside Wave 35's snapshot-protected rekey coordinator,
    /// automatically restoring the pre-rekey snapshot if re-keying or post-verification fails.
    /// </summary>
    public async Task<RashtreeyaVaultMigrationReport> RekeyWithSnapshotProtectionAsync(
        string newPassphrase,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newPassphrase);
        await EnsureReadyAsync(ct).ConfigureAwait(false);

        var newKeyBytes = DeriveVaultKeyBytes(newPassphrase);
        var newHexKey = Convert.ToHexString(newKeyBytes);

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await OpenEncryptedConnectionAsync(ct).ConfigureAwait(false);
            RashtreeyaVaultMigrationReport report;

#if !INNVT_FRAMEWORK_OPENSOURCE
            var options = new InnvtDatabaseMigrationOptions
            {
                ApplicationId = ApplicationId,
                CurrentAppVersion = _appVersion,
                DatabaseFilePath = _databasePath,
                SnapshotDirectory = _snapshotDirectory,
                MaxRetainedSnapshots = InnvtDatabaseMigrationOptions.DefaultMaxRetainedSnapshots,
                RequireIntegrityCheckBeforeAndAfter = true,
                DeleteTemporarySnapshotAfterVerifiedSuccess = true,
                LegacyBaselineVersionProbeAsync = ProbeLegacyBaselineVersionAsync,
                PrepareDatabaseFileReplacementAsync = _ =>
                {
                    SqliteConnection.ClearAllPools();
                    return ValueTask.CompletedTask;
                },
            };

            var raw = await InnvtDatabaseRekeyCoordinator.RekeyWithSnapshotProtectionAsync(
                conn,
                options,
                async (rekeyConn, innerCt) =>
                {
                    await using var cmd = rekeyConn.CreateCommand();
                    cmd.CommandText = InnvtDatabaseRekeyCoordinator.FormatSqlCipherHexRekeySql(newKeyBytes);
                    await cmd.ExecuteNonQueryAsync(innerCt).ConfigureAwait(false);
                    _hexKey = newHexKey;
                },
                ct).ConfigureAwait(false);
            report = MapReport(raw);
#else
            var options = new InnvtContractDatabaseMigrationOptions
            {
                ApplicationId = ApplicationId,
                CurrentAppVersion = _appVersion,
                DatabaseFilePath = _databasePath,
                SnapshotDirectory = _snapshotDirectory,
                MaxRetainedSnapshots = InnvtContractDatabaseMigrationOptions.DefaultMaxRetainedSnapshots,
                RequireIntegrityCheckBeforeAndAfter = true,
                DeleteTemporarySnapshotAfterVerifiedSuccess = true,
                LegacyBaselineVersionProbeAsync = ProbeLegacyBaselineVersionAsync,
                PrepareDatabaseFileReplacementAsync = _ =>
                {
                    SqliteConnection.ClearAllPools();
                    return ValueTask.CompletedTask;
                },
            };

            var raw = await InnvtContractDatabaseRekeyCoordinator.RekeyWithSnapshotProtectionAsync(
                conn,
                options,
                async (rekeyConn, innerCt) =>
                {
                    await using var cmd = rekeyConn.CreateCommand();
                    cmd.CommandText = InnvtContractDatabaseRekeyCoordinator.FormatSqlCipherHexRekeySql(newKeyBytes);
                    await cmd.ExecuteNonQueryAsync(innerCt).ConfigureAwait(false);
                    _hexKey = newHexKey;
                },
                ct).ConfigureAwait(false);
            report = MapContractReport(raw);
#endif

            LastMigrationReport = report;
            if (report.Outcome is not (RashtreeyaVaultMigrationOutcome.UpToDate or RashtreeyaVaultMigrationOutcome.Migrated))
            {
                throw new RashtreeyaVaultMigrationException(report);
            }

            return report;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(newKeyBytes);
            _gate.Release();
        }
    }

    /// <summary>
    /// Direct Apache-2.0 OpenSource contract migration entry point for cross-mode parity verification.
    /// </summary>
    public async Task<RashtreeyaVaultMigrationReport> RunOpenSourceContractMigrationsAsync(
        IReadOnlyList<RashtreeyaSqlMigrationStep>? migrations = null,
        CancellationToken ct = default)
    {
        var steps = migrations ?? CanonicalMigrations;
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            RashtreeyaSqlCipherRuntime.EnsureInitialized();
            var dir = Path.GetDirectoryName(_databasePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            await using var conn = await OpenEncryptedConnectionAsync(ct).ConfigureAwait(false);
            var runner = new InnvtContractDatabaseMigrationRunner();
            var options = new InnvtContractDatabaseMigrationOptions
            {
                ApplicationId = ApplicationId,
                CurrentAppVersion = _appVersion,
                DatabaseFilePath = _databasePath,
                SnapshotDirectory = _snapshotDirectory,
                MaxRetainedSnapshots = InnvtContractDatabaseMigrationOptions.DefaultMaxRetainedSnapshots,
                RequireIntegrityCheckBeforeAndAfter = true,
                DeleteTemporarySnapshotAfterVerifiedSuccess = true,
                LegacyBaselineVersionProbeAsync = ProbeLegacyBaselineVersionAsync,
                PrepareDatabaseFileReplacementAsync = _ =>
                {
                    SqliteConnection.ClearAllPools();
                    return ValueTask.CompletedTask;
                },
            };

            var contractMigrations = steps.Select(s =>
                (IInnvtContractDatabaseMigration)new InnvtContractSqlMigration(s.TargetVersion, s.Name, s.Description, s.SqlScript));
            var raw = await runner.MigrateAsync(conn, options, contractMigrations, ct).ConfigureAwait(false);
            var report = MapContractReport(raw);
            LastMigrationReport = report;
            if (report.Outcome is RashtreeyaVaultMigrationOutcome.UpToDate or RashtreeyaVaultMigrationOutcome.Migrated)
            {
                _schemaReady = true;
            }

            return report;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<RashtreeyaVaultMigrationReport> RunProtectedMigrationsAsync(
        SqliteConnection conn,
        IReadOnlyList<RashtreeyaSqlMigrationStep> migrations,
        CancellationToken ct)
    {
#if !INNVT_FRAMEWORK_OPENSOURCE
        var runner = new InnvtDatabaseMigrationRunner();
        var options = new InnvtDatabaseMigrationOptions
        {
            ApplicationId = ApplicationId,
            CurrentAppVersion = _appVersion,
            DatabaseFilePath = _databasePath,
            SnapshotDirectory = _snapshotDirectory,
            MaxRetainedSnapshots = InnvtDatabaseMigrationOptions.DefaultMaxRetainedSnapshots,
            RequireIntegrityCheckBeforeAndAfter = true,
            LegacyBaselineVersionProbeAsync = ProbeLegacyBaselineVersionAsync,
            PrepareDatabaseFileReplacementAsync = _ =>
            {
                SqliteConnection.ClearAllPools();
                return ValueTask.CompletedTask;
            },
        };

        var fwMigrations = migrations.Select(s =>
            (IInnvtDatabaseMigration)new InnvtSqlMigration(s.TargetVersion, s.Name, s.Description, s.SqlScript));
        var raw = await runner.MigrateAsync(conn, options, fwMigrations, ct).ConfigureAwait(false);
        return MapReport(raw);
#else
        var runner = new InnvtContractDatabaseMigrationRunner();
        var options = new InnvtContractDatabaseMigrationOptions
        {
            ApplicationId = ApplicationId,
            CurrentAppVersion = _appVersion,
            DatabaseFilePath = _databasePath,
            SnapshotDirectory = _snapshotDirectory,
            MaxRetainedSnapshots = InnvtContractDatabaseMigrationOptions.DefaultMaxRetainedSnapshots,
            RequireIntegrityCheckBeforeAndAfter = true,
            LegacyBaselineVersionProbeAsync = ProbeLegacyBaselineVersionAsync,
            PrepareDatabaseFileReplacementAsync = _ =>
            {
                SqliteConnection.ClearAllPools();
                return ValueTask.CompletedTask;
            },
        };

        var contractMigrations = migrations.Select(s =>
            (IInnvtContractDatabaseMigration)new InnvtContractSqlMigration(s.TargetVersion, s.Name, s.Description, s.SqlScript));
        var raw = await runner.MigrateAsync(conn, options, contractMigrations, ct).ConfigureAwait(false);
        return MapContractReport(raw);
#endif
    }

    private static async ValueTask<int> ProbeLegacyBaselineVersionAsync(DbConnection conn, CancellationToken ct)
    {
        await using (var verCmd = conn.CreateCommand())
        {
            verCmd.CommandText = "PRAGMA user_version;";
            var scalar = await verCmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
            var userVersion = scalar is null or DBNull ? 0 : Convert.ToInt32(scalar);
            if (userVersion > 0)
            {
                return userVersion;
            }
        }

        await using var legacyCheck = conn.CreateCommand();
        legacyCheck.CommandText = "SELECT count(*) FROM sqlite_master WHERE type = 'table' AND name = 'civic_policies';";
        var existingTables = Convert.ToInt32(await legacyCheck.ExecuteScalarAsync(ct).ConfigureAwait(false) ?? 0);
        return existingTables > 0 ? 1 : 0;
    }

#if !INNVT_FRAMEWORK_OPENSOURCE
    private static RashtreeyaVaultMigrationReport MapReport(InnvtDatabaseMigrationReport raw) => new(
        Outcome: (RashtreeyaVaultMigrationOutcome)(int)raw.Outcome,
        InitialSchemaVersion: raw.InitialSchemaVersion,
        FinalSchemaVersion: raw.FinalSchemaVersion,
        AppliedVersions: raw.AppliedVersions,
        PreMigrationSnapshotPath: raw.PreMigrationSnapshotPath,
        PreMigrationSnapshotSha384: raw.PreMigrationSnapshotSha384,
        IntegrityCheckPassed: raw.IntegrityCheckPassed,
        RestoredFromSnapshot: raw.RestoredFromSnapshot,
        DiagnosticMessage: raw.DiagnosticMessage);
#endif

    private static RashtreeyaVaultMigrationReport MapContractReport(InnvtContractDatabaseMigrationReport raw) => new(
        Outcome: (RashtreeyaVaultMigrationOutcome)(int)raw.Outcome,
        InitialSchemaVersion: raw.InitialSchemaVersion,
        FinalSchemaVersion: raw.FinalSchemaVersion,
        AppliedVersions: raw.AppliedVersions,
        PreMigrationSnapshotPath: raw.PreMigrationSnapshotPath,
        PreMigrationSnapshotSha384: raw.PreMigrationSnapshotSha384,
        IntegrityCheckPassed: raw.IntegrityCheckPassed,
        RestoredFromSnapshot: raw.RestoredFromSnapshot,
        DiagnosticMessage: raw.DiagnosticMessage);

    public async Task UpsertPolicyAsync(PolicyDeconstructionV1 policy, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(policy);
        await EnsureReadyAsync(ct).ConfigureAwait(false);

        var json = JsonSerializer.Serialize(policy, JsonOptions);
        var citation = policy.SourceSpans.FirstOrDefault()?.SourceAttribution ?? "Local Primary Document";
        var meta = $"{policy.ImpactMatrix.Length} sectors mapped · {policy.DelegatedRuleAlerts.Length} rule alerts · {policy.LanguageCode}";
        var ftsBody = $"{policy.CitizenHeadline} {string.Join(' ', policy.CitizenKeyTakeaways)} {string.Join(' ', policy.ExactNumericFacts)}";

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await OpenEncryptedConnectionAsync(ct).ConfigureAwait(false);
            await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct).ConfigureAwait(false);

            await using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = """
                    INSERT INTO civic_policies (document_id, title, language_code, country_pack_id, updated_at_utc, payload_json)
                    VALUES ($id, $title, $lang, $pack, $ts, $json)
                    ON CONFLICT(document_id) DO UPDATE SET
                        title = excluded.title,
                        language_code = excluded.language_code,
                        country_pack_id = excluded.country_pack_id,
                        updated_at_utc = excluded.updated_at_utc,
                        payload_json = excluded.payload_json;
                    """;
                cmd.Parameters.AddWithValue("$id", policy.DocumentId);
                cmd.Parameters.AddWithValue("$title", policy.Title);
                cmd.Parameters.AddWithValue("$lang", policy.LanguageCode);
                cmd.Parameters.AddWithValue("$pack", policy.CountryPackId);
                cmd.Parameters.AddWithValue("$ts", policy.GeneratedAtUtc.ToString("O"));
                cmd.Parameters.AddWithValue("$json", json);
                await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }

            await UpsertBriefIndexCoreAsync(
                conn, tx, policy.DocumentId, policy.Title, "BILL DECONSTRUCTOR", citation, meta,
                CivicTrustRing.PrimaryOfficialRecord, policy.LanguageCode, policy.GeneratedAtUtc, ftsBody, ct).ConfigureAwait(false);

            await tx.CommitAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UpsertStatementAsync(CivicStatementAnalysisV1 statement, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(statement);
        await EnsureReadyAsync(ct).ConfigureAwait(false);

        var json = JsonSerializer.Serialize(statement, JsonOptions);
        var title = $"{statement.Speaker} · {statement.ForumOrOrigin}";
        var meta = $"Claims: {statement.ExtractedClaims.Length} · Proponents ({statement.ProponentsRationale.Length}) · Critics ({statement.CriticsAndAffectedCounterArguments.Length})";
        var ftsBody = $"{statement.VerbatimQuote} {string.Join(' ', statement.ProponentsRationale)} {string.Join(' ', statement.CriticsAndAffectedCounterArguments)}";

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await OpenEncryptedConnectionAsync(ct).ConfigureAwait(false);
            await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct).ConfigureAwait(false);

            await using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = """
                    INSERT INTO civic_statements (analysis_id, speaker, language_code, quote_ring, updated_at_utc, payload_json)
                    VALUES ($id, $speaker, $lang, $ring, $ts, $json)
                    ON CONFLICT(analysis_id) DO UPDATE SET
                        speaker = excluded.speaker,
                        language_code = excluded.language_code,
                        quote_ring = excluded.quote_ring,
                        updated_at_utc = excluded.updated_at_utc,
                        payload_json = excluded.payload_json;
                    """;
                cmd.Parameters.AddWithValue("$id", statement.AnalysisId);
                cmd.Parameters.AddWithValue("$speaker", statement.Speaker);
                cmd.Parameters.AddWithValue("$lang", statement.LanguageCode);
                cmd.Parameters.AddWithValue("$ring", (int)statement.QuoteProvenanceRing);
                cmd.Parameters.AddWithValue("$ts", statement.GeneratedAtUtc.ToString("O"));
                cmd.Parameters.AddWithValue("$json", json);
                await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }

            await UpsertBriefIndexCoreAsync(
                conn, tx, statement.AnalysisId, title, "STATEMENT LENS", statement.ForumOrOrigin, meta,
                statement.QuoteProvenanceRing, statement.LanguageCode, statement.GeneratedAtUtc, ftsBody, ct).ConfigureAwait(false);

            await tx.CommitAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ImmutableArray<CivicBriefSummary>> SearchBriefsAsync(string query, int limit = 25, CancellationToken ct = default)
    {
        await EnsureReadyAsync(ct).ConfigureAwait(false);
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await OpenEncryptedConnectionAsync(ct).ConfigureAwait(false);
            await using var cmd = conn.CreateCommand();

            if (string.IsNullOrWhiteSpace(query))
            {
                cmd.CommandText = """
                    SELECT brief_id, title, kind_badge, source_citation, meta_line, trust_ring, language_code, updated_at_utc
                    FROM civic_brief_index
                    ORDER BY updated_at_utc DESC
                    LIMIT $limit;
                    """;
                cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 100));
            }
            else
            {
                var terms = query
                    .Split([' ', '\t', '\r', '\n', '"', '\''], StringSplitOptions.RemoveEmptyEntries)
                    .Select(t => $"\"{t.Replace("\"", string.Empty, StringComparison.Ordinal)}\"*");
                var matchExpr = string.Join(" OR ", terms);
                cmd.CommandText = """
                    SELECT i.brief_id, i.title, i.kind_badge, i.source_citation, i.meta_line, i.trust_ring, i.language_code, i.updated_at_utc
                    FROM civic_briefs_fts f
                    JOIN civic_brief_index i ON i.brief_id = f.brief_id
                    WHERE civic_briefs_fts MATCH $q
                    ORDER BY bm25(civic_briefs_fts)
                    LIMIT $limit;
                    """;
                cmd.Parameters.AddWithValue("$q", matchExpr);
                cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 100));
            }

            var results = ImmutableArray.CreateBuilder<CivicBriefSummary>();
            await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                results.Add(new CivicBriefSummary(
                    Id: reader.GetString(0),
                    Title: reader.GetString(1),
                    KindBadge: reader.GetString(2),
                    SourceCitation: reader.GetString(3),
                    MetaLine: reader.GetString(4),
                    TrustRing: (CivicTrustRing)reader.GetInt32(5),
                    LanguageCode: reader.GetString(6),
                    UpdatedAtUtc: DateTimeOffset.Parse(reader.GetString(7))));
            }
            return results.ToImmutable();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<PolicyDeconstructionV1?> GetPolicyAsync(string documentId, CancellationToken ct = default)
    {
        await EnsureReadyAsync(ct).ConfigureAwait(false);
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await OpenEncryptedConnectionAsync(ct).ConfigureAwait(false);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT payload_json FROM civic_policies WHERE document_id = $id;";
            cmd.Parameters.AddWithValue("$id", documentId);
            var json = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false) as string;
            return json is null ? null : JsonSerializer.Deserialize<PolicyDeconstructionV1>(json, JsonOptions);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<CivicStatementAnalysisV1?> GetStatementAsync(string analysisId, CancellationToken ct = default)
    {
        await EnsureReadyAsync(ct).ConfigureAwait(false);
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await OpenEncryptedConnectionAsync(ct).ConfigureAwait(false);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT payload_json FROM civic_statements WHERE analysis_id = $id;";
            cmd.Parameters.AddWithValue("$id", analysisId);
            var json = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false) as string;
            return json is null ? null : JsonSerializer.Deserialize<CivicStatementAnalysisV1>(json, JsonOptions);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ImmutableArray<PolicyDeconstructionV1>> ListAllPoliciesAsync(CancellationToken ct = default)
    {
        await EnsureReadyAsync(ct).ConfigureAwait(false);
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await OpenEncryptedConnectionAsync(ct).ConfigureAwait(false);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT payload_json FROM civic_policies ORDER BY updated_at_utc DESC, document_id ASC;";
            var builder = ImmutableArray.CreateBuilder<PolicyDeconstructionV1>();
            await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                var item = JsonSerializer.Deserialize<PolicyDeconstructionV1>(reader.GetString(0), JsonOptions);
                if (item is not null)
                    builder.Add(item);
            }
            return builder.ToImmutable();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<ImmutableArray<CivicStatementAnalysisV1>> ListAllStatementsAsync(CancellationToken ct = default)
    {
        await EnsureReadyAsync(ct).ConfigureAwait(false);
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await OpenEncryptedConnectionAsync(ct).ConfigureAwait(false);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT payload_json FROM civic_statements ORDER BY updated_at_utc DESC, analysis_id ASC;";
            var builder = ImmutableArray.CreateBuilder<CivicStatementAnalysisV1>();
            await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                var item = JsonSerializer.Deserialize<CivicStatementAnalysisV1>(reader.GetString(0), JsonOptions);
                if (item is not null)
                    builder.Add(item);
            }
            return builder.ToImmutable();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAccessibilityProfileAsync(CivicAccessibilityProfile profile, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(profile);
        await EnsureReadyAsync(ct).ConfigureAwait(false);
        var json = JsonSerializer.Serialize(profile, JsonOptions);

        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await OpenEncryptedConnectionAsync(ct).ConfigureAwait(false);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO civic_settings (setting_key, payload_json)
                VALUES ('accessibility_profile', $json)
                ON CONFLICT(setting_key) DO UPDATE SET payload_json = excluded.payload_json;
                """;
            cmd.Parameters.AddWithValue("$json", json);
            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<CivicAccessibilityProfile?> LoadAccessibilityProfileAsync(CancellationToken ct = default)
    {
        await EnsureReadyAsync(ct).ConfigureAwait(false);
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await using var conn = await OpenEncryptedConnectionAsync(ct).ConfigureAwait(false);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT payload_json FROM civic_settings WHERE setting_key = 'accessibility_profile';";
            var json = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false) as string;
            return json is null ? null : JsonSerializer.Deserialize<CivicAccessibilityProfile>(json, JsonOptions);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task EnsureReadyAsync(CancellationToken ct)
    {
        if (!_schemaReady)
            await InitializeAsync(ct).ConfigureAwait(false);
    }

    private async Task<SqliteConnection> OpenEncryptedConnectionAsync(CancellationToken ct)
    {
        var csb = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false,
        };
        var conn = new SqliteConnection(csb.ToString());
        // Re-apply SQLCipher PRAGMA key automatically whenever Wave 35's snapshot guard closes and reopens conn.
        conn.StateChange += (_, e) =>
        {
            if (e.CurrentState == ConnectionState.Open)
            {
                using var keyCmd = conn.CreateCommand();
                keyCmd.CommandText = $"PRAGMA key = \"x'{_hexKey}'\"; PRAGMA cipher_memory_security = ON;";
                keyCmd.ExecuteNonQuery();
            }
        };
        await conn.OpenAsync(ct).ConfigureAwait(false);

        // Verify valid key immediately (throws SqliteException on wrong passphrase).
        await using (var checkCmd = conn.CreateCommand())
        {
            checkCmd.CommandText = "SELECT count(*) FROM sqlite_master;";
            _ = await checkCmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
        }

        return conn;
    }

    private static async Task UpsertBriefIndexCoreAsync(
        SqliteConnection conn,
        SqliteTransaction tx,
        string id,
        string title,
        string kindBadge,
        string citation,
        string meta,
        CivicTrustRing trustRing,
        string languageCode,
        DateTimeOffset updatedAtUtc,
        string ftsBody,
        CancellationToken ct)
    {
        await using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO civic_brief_index (brief_id, title, kind_badge, source_citation, meta_line, trust_ring, language_code, updated_at_utc)
                VALUES ($id, $title, $kind, $cite, $meta, $ring, $lang, $ts)
                ON CONFLICT(brief_id) DO UPDATE SET
                    title = excluded.title,
                    kind_badge = excluded.kind_badge,
                    source_citation = excluded.source_citation,
                    meta_line = excluded.meta_line,
                    trust_ring = excluded.trust_ring,
                    language_code = excluded.language_code,
                    updated_at_utc = excluded.updated_at_utc;
                """;
            cmd.Parameters.AddWithValue("$id", id);
            cmd.Parameters.AddWithValue("$title", title);
            cmd.Parameters.AddWithValue("$kind", kindBadge);
            cmd.Parameters.AddWithValue("$cite", citation);
            cmd.Parameters.AddWithValue("$meta", meta);
            cmd.Parameters.AddWithValue("$ring", (int)trustRing);
            cmd.Parameters.AddWithValue("$lang", languageCode);
            cmd.Parameters.AddWithValue("$ts", updatedAtUtc.ToString("O"));
            await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        await using (var delCmd = conn.CreateCommand())
        {
            delCmd.Transaction = tx;
            delCmd.CommandText = "DELETE FROM civic_briefs_fts WHERE brief_id = $id;";
            delCmd.Parameters.AddWithValue("$id", id);
            await delCmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        await using (var insCmd = conn.CreateCommand())
        {
            insCmd.Transaction = tx;
            insCmd.CommandText = "INSERT INTO civic_briefs_fts (brief_id, title, kind_badge, body_text) VALUES ($id, $title, $kind, $body);";
            insCmd.Parameters.AddWithValue("$id", id);
            insCmd.Parameters.AddWithValue("$title", title);
            insCmd.Parameters.AddWithValue("$kind", kindBadge);
            insCmd.Parameters.AddWithValue("$body", ftsBody);
            await insCmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
    }
}
