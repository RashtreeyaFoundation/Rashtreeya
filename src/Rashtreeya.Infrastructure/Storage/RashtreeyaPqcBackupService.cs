// SPDX-License-Identifier: Apache-2.0
// Copyright 2026 Rashtreeya / Innvt contributors.

using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Innvt.Framework.Contracts.Crypto;
using Rashtreeya.Core.Contracts;
using Rashtreeya.Core.Domain;

namespace Rashtreeya.Infrastructure.Storage;

/// <summary>
/// Plaintext Rashtreeya local civic vault backup snapshot prior to CNSA 2.0 <c>INNVTKE1</c> encryption.
/// </summary>
public sealed record RashtreeyaVaultBackupPayload(
    string BackupId,
    string AppId,
    DateTimeOffset CreatedAtUtc,
    ImmutableArray<PolicyDeconstructionV1> Policies,
    ImmutableArray<CivicStatementAnalysisV1> Statements,
    CivicAccessibilityProfile? AccessibilityProfile);

/// <summary>
/// Authenticated, NSA CNSA 2.0 post-quantum encrypted backup bundle:
/// encrypted with <c>INNVTKE1</c> (<c>ML-KEM-1024 + HKDF-SHA-512 + AES-256-GCM</c>) and
/// signed (verify-before-decrypt) with FIPS 204 <c>ML-DSA-87</c> using context <c>"rashtreeya-backup-v1"</c>.
/// </summary>
public sealed record RashtreeyaPqcBackupBundle(
    string Schema,
    string BackupId,
    string AppId,
    DateTimeOffset CreatedAtUtc,
    string KemAlgorithm,
    string EnvelopeMagic,
    string SignatureAlgorithm,
    string SignatureContext,
    string SignerPublicKeyFingerprintSha384Hex,
    string EnvelopeSha512Hex,
    string EnvelopeBase64,
    string SignatureBase64);

/// <summary>
/// Fail-closed result of restoring a CNSA 2.0 <c>INNVTKE1</c> backup bundle.
/// </summary>
public sealed record RashtreeyaBackupRestoreResult(
    bool Succeeded,
    RashtreeyaVaultBackupPayload? Payload,
    string? ErrorCode,
    string? ErrorMessage)
{
    public static RashtreeyaBackupRestoreResult Success(RashtreeyaVaultBackupPayload payload) =>
        new(true, payload, null, null);

    public static RashtreeyaBackupRestoreResult Fail(string code, string message) =>
        new(false, null, code, message);
}

/// <summary>
/// Local-first CNSA 2.0 post-quantum encrypted backup and restore service for Rashtreeya.
/// Consumes <see cref="IPqcCryptoProvider"/> (<see cref="BouncyCastlePqcCryptoProvider"/>):
/// - Hybrid encryption: <c>INNVTKE1</c> (<c>ML-KEM-1024 + HKDF-SHA-512 + AES-256-GCM</c>)
/// - Signature: FIPS 204 <c>ML-DSA-87</c> with domain context <c>"rashtreeya-backup-v1"</c>
/// - Enforces strict verify-before-decrypt and deterministic zeroization of decrypted plaintext buffers.
/// </summary>
public sealed class RashtreeyaPqcBackupService
{
    public const string BackupSchema = "rashtreeya.pqc-backup.v1";
    public const string ApplicationId = "com.rashtreeya.app";
    public const string SigningContext = "rashtreeya-backup-v1";
    public const string HybridEnvelopeMagic = "INNVTKE1";
    public const string KemAlgorithmName = "ML-KEM-1024";
    public const string SignatureAlgorithmName = "ML-DSA-87";

    private static readonly byte[] MagicBytes = "INNVTKE1"u8.ToArray();
    private static readonly byte[] SigningContextBytes = Encoding.UTF8.GetBytes(SigningContext);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false,
    };

    private readonly IPqcCryptoProvider _crypto;

    public RashtreeyaPqcBackupService(IPqcCryptoProvider? cryptoProvider = null)
    {
        _crypto = cryptoProvider ?? new BouncyCastlePqcCryptoProvider();
    }

    public IPqcCryptoProvider CryptoProvider => _crypto;

    public (byte[] PublicKey, byte[] PrivateKey) GenerateBackupEncryptionKeyPair() =>
        _crypto.GenerateMlKem1024KeyPair();

    public (byte[] PublicKey, byte[] PrivateKey) GenerateBackupSigningKeyPair() =>
        _crypto.GenerateSigningKeyPair(InnvtPqcSignatureAlgorithm.MlDsa87);

    /// <summary>
    /// Seals a Rashtreeya backup payload inside an <c>INNVTKE1</c> (<c>ML-KEM-1024 + HKDF-SHA-512 + AES-256-GCM</c>)
    /// envelope and signs the framed AAD + ciphertext envelope with FIPS 204 <c>ML-DSA-87</c> (<c>"rashtreeya-backup-v1"</c>).
    /// </summary>
    public RashtreeyaPqcBackupBundle CreateEncryptedBackup(
        RashtreeyaVaultBackupPayload payload,
        ReadOnlySpan<byte> recipientMlKem1024PublicKey,
        ReadOnlySpan<byte> signerMlDsa87PublicKey,
        ReadOnlySpan<byte> signerMlDsa87PrivateKey)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (string.IsNullOrWhiteSpace(payload.BackupId))
            throw new ArgumentException("BackupId must be non-empty.", nameof(payload));
        if (signerMlDsa87PublicKey.Length != InnvtPqcConstants.MlDsa87PublicKeyBytes)
            throw new ArgumentException($"ML-DSA-87 public key must be {InnvtPqcConstants.MlDsa87PublicKeyBytes} bytes.", nameof(signerMlDsa87PublicKey));

        var aad = BuildAssociatedData(BackupSchema, payload.AppId, payload.BackupId, payload.CreatedAtUtc);
        var plaintext = JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions);
        try
        {
            var envelope = _crypto.SealHybridEnvelope(recipientMlKem1024PublicKey, plaintext, aad);
            var envelopeSha512 = _crypto.HashSha512(envelope);
            var signingTranscript = BuildSigningTranscript(aad, envelope);
            var signature = _crypto.Sign(
                InnvtPqcSignatureAlgorithm.MlDsa87,
                signerMlDsa87PrivateKey,
                signingTranscript,
                SigningContextBytes);
            var signerFingerprint = Convert.ToHexString(_crypto.HashSha384(signerMlDsa87PublicKey)).ToLowerInvariant();

            return new RashtreeyaPqcBackupBundle(
                Schema: BackupSchema,
                BackupId: payload.BackupId,
                AppId: payload.AppId,
                CreatedAtUtc: payload.CreatedAtUtc,
                KemAlgorithm: KemAlgorithmName,
                EnvelopeMagic: HybridEnvelopeMagic,
                SignatureAlgorithm: SignatureAlgorithmName,
                SignatureContext: SigningContext,
                SignerPublicKeyFingerprintSha384Hex: signerFingerprint,
                EnvelopeSha512Hex: Convert.ToHexString(envelopeSha512).ToLowerInvariant(),
                EnvelopeBase64: Convert.ToBase64String(envelope),
                SignatureBase64: Convert.ToBase64String(signature));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    /// <summary>
    /// Verifies <c>ML-DSA-87</c> signature (<c>"rashtreeya-backup-v1"</c>) and SHA-512 integrity BEFORE
    /// decapsulating and decrypting the <c>INNVTKE1</c> envelope. Fails closed on any tampering.
    /// </summary>
    public RashtreeyaBackupRestoreResult TryRestoreEncryptedBackup(
        RashtreeyaPqcBackupBundle bundle,
        ReadOnlySpan<byte> recipientMlKem1024PrivateKey,
        ReadOnlySpan<byte> expectedSignerMlDsa87PublicKey)
    {
        if (bundle is null)
            return RashtreeyaBackupRestoreResult.Fail("invalid_bundle", "Backup bundle is null.");
        if (!string.Equals(bundle.Schema, BackupSchema, StringComparison.Ordinal))
            return RashtreeyaBackupRestoreResult.Fail("unsupported_schema", $"Unsupported backup schema '{bundle.Schema}'.");
        if (!string.Equals(bundle.AppId, ApplicationId, StringComparison.Ordinal))
            return RashtreeyaBackupRestoreResult.Fail("app_id_mismatch", $"Backup AppId '{bundle.AppId}' does not match '{ApplicationId}'.");
        if (!string.Equals(bundle.EnvelopeMagic, HybridEnvelopeMagic, StringComparison.Ordinal) ||
            !string.Equals(bundle.KemAlgorithm, KemAlgorithmName, StringComparison.Ordinal))
            return RashtreeyaBackupRestoreResult.Fail("unsupported_envelope", "Backup bundle does not declare INNVTKE1 / ML-KEM-1024.");
        if (!string.Equals(bundle.SignatureAlgorithm, SignatureAlgorithmName, StringComparison.Ordinal) ||
            !string.Equals(bundle.SignatureContext, SigningContext, StringComparison.Ordinal))
            return RashtreeyaBackupRestoreResult.Fail("unsupported_signature", "Backup bundle does not declare ML-DSA-87 with context 'rashtreeya-backup-v1'.");
        if (expectedSignerMlDsa87PublicKey.Length != InnvtPqcConstants.MlDsa87PublicKeyBytes)
            return RashtreeyaBackupRestoreResult.Fail("invalid_signer_key", "Expected signer ML-DSA-87 public key length is invalid.");

        byte[] envelopeBytes;
        byte[] signatureBytes;
        byte[] expectedEnvelopeSha512;
        byte[] expectedSignerFingerprint;
        try
        {
            if (string.IsNullOrWhiteSpace(bundle.EnvelopeBase64) ||
                string.IsNullOrWhiteSpace(bundle.SignatureBase64) ||
                string.IsNullOrWhiteSpace(bundle.EnvelopeSha512Hex) ||
                string.IsNullOrWhiteSpace(bundle.SignerPublicKeyFingerprintSha384Hex))
            {
                return RashtreeyaBackupRestoreResult.Fail("malformed_encoding", "Backup envelope, signature, or digest field is missing.");
            }

            envelopeBytes = Convert.FromBase64String(bundle.EnvelopeBase64);
            signatureBytes = Convert.FromBase64String(bundle.SignatureBase64);
            expectedEnvelopeSha512 = Convert.FromHexString(bundle.EnvelopeSha512Hex);
            expectedSignerFingerprint = Convert.FromHexString(bundle.SignerPublicKeyFingerprintSha384Hex);
        }
        catch (FormatException)
        {
            return RashtreeyaBackupRestoreResult.Fail("malformed_encoding", "Backup envelope, signature, or digest encoding is invalid.");
        }

        if (envelopeBytes.Length < InnvtPqcConstants.HybridEnvelopeHeaderBytes ||
            !envelopeBytes.AsSpan(0, MagicBytes.Length).SequenceEqual(MagicBytes))
        {
            return RashtreeyaBackupRestoreResult.Fail("invalid_magic", "Encrypted backup envelope missing INNVTKE1 magic header.");
        }

        if (signatureBytes.Length != InnvtPqcConstants.MlDsa87SignatureBytes)
            return RashtreeyaBackupRestoreResult.Fail("invalid_signature_length", "ML-DSA-87 signature length is invalid.");

        // 1. Constant-time SHA-384 signer public-key fingerprint check BEFORE calling Verify()
        var actualSignerFingerprint = _crypto.HashSha384(expectedSignerMlDsa87PublicKey);
        if (actualSignerFingerprint.Length != expectedSignerFingerprint.Length ||
            !CryptographicOperations.FixedTimeEquals(actualSignerFingerprint, expectedSignerFingerprint))
        {
            return RashtreeyaBackupRestoreResult.Fail("signer_fingerprint_mismatch", "Signer ML-DSA-87 public key SHA-384 fingerprint mismatch.");
        }

        // 2. Constant-time SHA-512 check on ciphertext envelope
        var actualEnvelopeSha512 = _crypto.HashSha512(envelopeBytes);
        if (actualEnvelopeSha512.Length != expectedEnvelopeSha512.Length ||
            !CryptographicOperations.FixedTimeEquals(actualEnvelopeSha512, expectedEnvelopeSha512))
        {
            return RashtreeyaBackupRestoreResult.Fail("envelope_hash_mismatch", "Encrypted backup SHA-512 integrity check failed.");
        }

        // 3. Verify-before-decrypt under FIPS 204 ML-DSA-87 with context "rashtreeya-backup-v1"
        var aad = BuildAssociatedData(bundle.Schema, bundle.AppId, bundle.BackupId, bundle.CreatedAtUtc);
        var signingTranscript = BuildSigningTranscript(aad, envelopeBytes);
        if (!_crypto.Verify(
                InnvtPqcSignatureAlgorithm.MlDsa87,
                expectedSignerMlDsa87PublicKey,
                signingTranscript,
                signatureBytes,
                SigningContextBytes))
        {
            return RashtreeyaBackupRestoreResult.Fail("signature_verification_failed", "ML-DSA-87 backup signature verification failed.");
        }

        // 4. Decapsulate ML-KEM-1024 + HKDF-SHA-512 + AES-256-GCM decrypt
        if (!_crypto.TryOpenHybridEnvelope(recipientMlKem1024PrivateKey, envelopeBytes, aad, out var plaintext))
        {
            return RashtreeyaBackupRestoreResult.Fail("envelope_decryption_failed", "INNVTKE1 hybrid envelope decryption failed.");
        }

        try
        {
            var payload = JsonSerializer.Deserialize<RashtreeyaVaultBackupPayload>(plaintext, JsonOptions);
            if (payload is null ||
                !string.Equals(payload.BackupId, bundle.BackupId, StringComparison.Ordinal) ||
                !string.Equals(payload.AppId, ApplicationId, StringComparison.Ordinal))
            {
                return RashtreeyaBackupRestoreResult.Fail("payload_binding_mismatch", "Decrypted payload metadata does not match signed envelope metadata.");
            }

            return RashtreeyaBackupRestoreResult.Success(payload);
        }
        catch (JsonException)
        {
            return RashtreeyaBackupRestoreResult.Fail("payload_corrupt", "Decrypted backup payload JSON is malformed.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    /// <summary>
    /// Exports all policies, statement analyses, and accessibility settings from a live SQLCipher
    /// <see cref="IRashtreeyaVaultStore"/> into an atomically written <c>0600</c> CNSA 2.0 <c>INNVTKE1</c> backup file.
    /// </summary>
    public async Task<RashtreeyaPqcBackupBundle> ExportVaultToFileAsync(
        IRashtreeyaVaultStore vault,
        string destinationFilePath,
        byte[] recipientMlKem1024PublicKey,
        byte[] signerMlDsa87PublicKey,
        byte[] signerMlDsa87PrivateKey,
        string? backupId = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(vault);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationFilePath);

        var policies = await vault.ListAllPoliciesAsync(ct).ConfigureAwait(false);
        var statements = await vault.ListAllStatementsAsync(ct).ConfigureAwait(false);
        var profile = await vault.LoadAccessibilityProfileAsync(ct).ConfigureAwait(false);

        var payload = new RashtreeyaVaultBackupPayload(
            BackupId: string.IsNullOrWhiteSpace(backupId) ? $"rashtreeya-bk-{Guid.NewGuid():N}" : backupId.Trim(),
            AppId: ApplicationId,
            CreatedAtUtc: DateTimeOffset.UtcNow,
            Policies: policies,
            Statements: statements,
            AccessibilityProfile: profile);

        var bundle = CreateEncryptedBackup(
            payload,
            recipientMlKem1024PublicKey,
            signerMlDsa87PublicKey,
            signerMlDsa87PrivateKey);

        var fullPath = Path.GetFullPath(destinationFilePath);
        var dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var tempPath = $"{fullPath}.{Guid.NewGuid():N}.tmp";
        var serialized = JsonSerializer.SerializeToUtf8Bytes(bundle, JsonOptions);
        var streamOptions = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.Write,
            Share = FileShare.None,
            Options = FileOptions.Asynchronous,
        };
        if (!OperatingSystem.IsWindows())
        {
            streamOptions.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        try
        {
            await using (var fs = new FileStream(tempPath, streamOptions))
            {
                await fs.WriteAsync(serialized, ct).ConfigureAwait(false);
                await fs.FlushAsync(ct).ConfigureAwait(false);
            }

            File.Move(tempPath, fullPath, overwrite: true);
        }
        catch
        {
            try
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
            catch
            {
                // Best-effort cleanup of temp file on write/move failure.
            }

            throw;
        }

        return bundle;
    }

    /// <summary>
    /// Verifies, decrypts, and restores a CNSA 2.0 <c>INNVTKE1</c> backup file into a target SQLCipher
    /// <see cref="IRashtreeyaVaultStore"/>. Never mutates the target vault if verification or decryption fails.
    /// </summary>
    public async Task<RashtreeyaBackupRestoreResult> RestoreVaultFromFileAsync(
        IRashtreeyaVaultStore targetVault,
        string sourceFilePath,
        byte[] recipientMlKem1024PrivateKey,
        byte[] expectedSignerMlDsa87PublicKey,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(targetVault);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFilePath);

        if (!File.Exists(sourceFilePath))
            return RashtreeyaBackupRestoreResult.Fail("file_not_found", $"Backup file not found: {sourceFilePath}");

        RashtreeyaPqcBackupBundle? bundle;
        try
        {
            var raw = await File.ReadAllBytesAsync(sourceFilePath, ct).ConfigureAwait(false);
            bundle = JsonSerializer.Deserialize<RashtreeyaPqcBackupBundle>(raw, JsonOptions);
        }
        catch (JsonException)
        {
            return RashtreeyaBackupRestoreResult.Fail("bundle_corrupt", "Backup bundle file is not valid JSON.");
        }

        if (bundle is null)
            return RashtreeyaBackupRestoreResult.Fail("bundle_corrupt", "Backup bundle file decoded to null.");

        var restored = TryRestoreEncryptedBackup(bundle, recipientMlKem1024PrivateKey, expectedSignerMlDsa87PublicKey);
        if (!restored.Succeeded || restored.Payload is null)
            return restored;

        await targetVault.InitializeAsync(ct).ConfigureAwait(false);
        foreach (var policy in restored.Payload.Policies)
            await targetVault.UpsertPolicyAsync(policy, ct).ConfigureAwait(false);
        foreach (var statement in restored.Payload.Statements)
            await targetVault.UpsertStatementAsync(statement, ct).ConfigureAwait(false);
        if (restored.Payload.AccessibilityProfile is not null)
            await targetVault.SaveAccessibilityProfileAsync(restored.Payload.AccessibilityProfile, ct).ConfigureAwait(false);

        return restored;
    }

    private static byte[] BuildAssociatedData(string schema, string appId, string backupId, DateTimeOffset createdAtUtc) =>
        Encoding.UTF8.GetBytes($"rashtreeya-backup-aad-v1|{schema}|{appId}|{backupId}|{createdAtUtc.ToUniversalTime():O}");

    private static byte[] BuildSigningTranscript(ReadOnlySpan<byte> aad, ReadOnlySpan<byte> envelope)
    {
        var transcript = new byte[4 + aad.Length + envelope.Length];
        BinaryPrimitives.WriteInt32BigEndian(transcript.AsSpan(0, 4), aad.Length);
        aad.CopyTo(transcript.AsSpan(4));
        envelope.CopyTo(transcript.AsSpan(4 + aad.Length));
        return transcript;
    }
}
