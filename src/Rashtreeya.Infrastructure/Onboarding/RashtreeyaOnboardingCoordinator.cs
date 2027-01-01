// SPDX-License-Identifier: Apache-2.0
// Copyright 2026 Rashtreeya / Innvt contributors.

using System.Text;
using Innvt.Framework.Contracts.Onboarding;
using Rashtreeya.Core.Contracts;
using Rashtreeya.Infrastructure.Storage;
#if !INNVT_FRAMEWORK_OPENSOURCE
using Innvt.Framework.Abstractions.Lifecycle;
using Innvt.Framework.Abstractions.Onboarding;
using Innvt.Framework.Core.Onboarding;
#endif

namespace Rashtreeya.Infrastructure.Onboarding;

/// <summary>
/// Portable receipt describing an encrypted CNSA 2.0 (<c>INNVTKE1</c> + <c>ML-DSA-87</c>) vault backup
/// written to the user's selected backup destination alongside <c>innvt-backup.manifest.v1.json</c>.
/// </summary>
public sealed record RashtreeyaBackupExportReceipt(
    string DestinationDirectory,
    string BackupFilePath,
    string ManifestFilePath,
    string ProviderDisplayName,
    RashtreeyaPqcBackupBundle Bundle);

/// <summary>
/// Rashtreeya Wave 33 onboarding, WhatsApp-style backup destination choice, and version-gated
/// "What's New" coordinator backed by Innvt Framework's shared zero-flash 3-state startup gate
/// (<c>FirstTimeOnboarding</c> -&gt; <c>WhatsNewUpdate</c> -&gt; <c>WorkspaceReady</c>) and
/// Rashtreeya's Phase 2 NSA CNSA 2.0 <c>INNVTKE1</c> + <c>ML-DSA-87</c> encrypted backup engine.
/// </summary>
public sealed class RashtreeyaOnboardingCoordinator
{
    public const string CurrentAppVersion = "0.1.0";
    public const string RequiredTermsVersion = "rashtreeya.terms-neutrality.2026.1";
    public const string AppDisplayName = "Rashtreeya";
    public const string AppFolderName = "Rashtreeya";
    public const string ApplicationId = "com.rashtreeya.app";

    public const string WelcomeHeadline = "Read the record. See every side.";
    public const string WelcomeSubtitle =
        "Local-first civic literacy across 22 Indian languages — verified primary sources, zero partisan bias.";

    public const string TermsSummary =
        "By continuing, you agree to Rashtreeya's local-first Terms, Privacy Policy & Strictly Non-Partisan Charter.";

    public const string FullAgreementText =
        "Rashtreeya Terms, Privacy & Strictly Non-Partisan Charter (v2026.1)\n\n" +
        "1. Local-First Privacy (Zero Accounts, Zero Telemetry): Your civic notes, policy breakdowns, and saved " +
        "records stay encrypted on your device in an AES-256 SQLCipher vault. Primary-source web verification is " +
        "OFF by default and never sends personal notes.\n\n" +
        "2. Strictly Non-Partisan Charter ([U] > [T] > [A]): Rashtreeya separates verified official records [T] " +
        "(Gazettes, Parliament Bills, Budgets, Court Judgments) from commentary [A], presents steel-manned " +
        "proponents' and critics' perspectives side by side, and never endorses parties, candidates, or opaque " +
        "partisan bias scores.\n\n" +
        "3. User-Controlled Post-Quantum Backups (CNSA 2.0): Choose This Device (Local), Apple iCloud Drive, " +
        "Google Drive, Microsoft OneDrive, or any Custom Folder. Backups are sealed with INNVTKE1 " +
        "(ML-KEM-1024 + HKDF-SHA-512 + AES-256-GCM) and signed with FIPS 204 ML-DSA-87 before touching disk. " +
        "Future optional Innvt One Cloud Sync (Paid Subscription) will be delivered exclusively via Innvt Framework.\n\n" +
        "4. Informational Purpose Only: Rashtreeya supports informed citizenship and does not provide legal, " +
        "financial, or voting advice.";

    private readonly string _stateDirectory;
    private readonly string _localVaultRoot;
    private readonly RashtreeyaPqcBackupService _pqcBackupService;

#if !INNVT_FRAMEWORK_OPENSOURCE
    private static readonly InnvtAppIdentity AppIdentity = new(
        brandId: "rashtreeya",
        displayName: AppDisplayName,
        applicationId: ApplicationId);

    private readonly IInnvtOnboardingGate _gate;
    private readonly InnvtBackupLocationResolver _locationResolver;

    public RashtreeyaOnboardingCoordinator(
        IInnvtOnboardingStateStore store,
        string localVaultRoot,
        IInnvtBackupEnvironmentProbe? environmentProbe = null,
        RashtreeyaPqcBackupService? pqcBackupService = null,
        string? stateDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentException.ThrowIfNullOrWhiteSpace(localVaultRoot);

        _gate = new InnvtOnboardingGate(store);
        _localVaultRoot = Path.GetFullPath(localVaultRoot);
        _stateDirectory = string.IsNullOrWhiteSpace(stateDirectory)
            ? Path.GetDirectoryName(_localVaultRoot) ?? _localVaultRoot
            : Path.GetFullPath(stateDirectory);
        _locationResolver = new InnvtBackupLocationResolver(environmentProbe);
        _pqcBackupService = pqcBackupService ?? new RashtreeyaPqcBackupService();
    }

    public InnvtOnboardingState CurrentState => _gate.CurrentState;
    public string StateDirectory => _stateDirectory;
    public string LocalVaultRoot => _localVaultRoot;
    public RashtreeyaPqcBackupService PqcBackupService => _pqcBackupService;

    public static RashtreeyaOnboardingCoordinator CreatePersistent(
        string? stateDirectory = null,
        string? localVaultRoot = null,
        IInnvtBackupEnvironmentProbe? environmentProbe = null,
        RashtreeyaPqcBackupService? pqcBackupService = null)
    {
        var resolvedStateDir = string.IsNullOrWhiteSpace(stateDirectory)
            ? GetDefaultStateDirectory()
            : Path.GetFullPath(stateDirectory);
        var resolvedVaultRoot = string.IsNullOrWhiteSpace(localVaultRoot)
            ? Path.Combine(resolvedStateDir, "vault")
            : Path.GetFullPath(localVaultRoot);

        var store = new InnvtOnboardingStateStore(resolvedStateDir);
        return new RashtreeyaOnboardingCoordinator(store, resolvedVaultRoot, environmentProbe, pqcBackupService, resolvedStateDir);
    }

    /// <summary>
    /// Creates an in-memory pre-completed coordinator for deterministic headless workspace visual tests
    /// that render the main Civic Brief shell directly without touching disk state.
    /// </summary>
    public static RashtreeyaOnboardingCoordinator CreateInMemoryCompleted(
        string currentAppVersion = CurrentAppVersion,
        IInnvtBackupEnvironmentProbe? environmentProbe = null,
        RashtreeyaPqcBackupService? pqcBackupService = null)
    {
        var store = new InMemoryOnboardingStateStore(new InnvtOnboardingState
        {
            SchemaVersion = InnvtOnboardingState.CurrentSchemaVersion,
            OnboardingCompleted = true,
            TermsAcceptedVersion = RequiredTermsVersion,
            TermsAcceptedUtc = DateTimeOffset.UtcNow,
            LastSeenAppVersion = currentAppVersion,
            BackupProvider = InnvtBackupProvider.LocalOnly,
            BackupCadence = InnvtBackupCadence.Daily,
        });

        var tempVaultRoot = Path.Combine(Path.GetTempPath(), "rashtreeya-ephemeral-vault");
        return new RashtreeyaOnboardingCoordinator(store, tempVaultRoot, environmentProbe, pqcBackupService);
    }

    public static IReadOnlyList<InnvtOnboardingStoryItem> BuildCivicStoryItems() =>
        Array.AsReadOnly(new[]
        {
            new InnvtOnboardingStoryItem(
                "shield",
                "Constitutional Rights & Verified Data",
                "Decode Bills, Gazettes & Budgets with verbatim [T] citations — zero partisan endorsements."),
            new InnvtOnboardingStoryItem(
                "document",
                "Constituency Literacy in 22 Languages",
                "Read between the lines across all 22 Indian languages + English, with automatic RTL."),
            new InnvtOnboardingStoryItem(
                "sparkles",
                "Local-First & Post-Quantum Safe",
                "Encrypted SQLCipher vault and CNSA 2.0 ML-KEM-1024 + ML-DSA-87 backups you control."),
        });

    public static InnvtWhatsNewRelease BuildWhatsNewRelease(string appVersion = CurrentAppVersion)
    {
        var ver = string.IsNullOrWhiteSpace(appVersion) ? CurrentAppVersion : appVersion.Trim();
        return new InnvtWhatsNewRelease(
            appVersion: ver,
            headline: "Calm civic literacy, post-quantum encrypted backups you control, and read-only constitutional references.",
            highlights: new[]
            {
                new InnvtWhatsNewHighlight(
                    "shield",
                    "Encrypted Backup Choice You Control",
                    "Back up your civic vault to This Device, iCloud Drive, Google Drive, OneDrive, or any folder with CNSA 2.0 INNVTKE1 + ML-DSA-87 encryption."),
                new InnvtWhatsNewHighlight(
                    "document",
                    "22 Scheduled Indian Languages + Auto RTL",
                    "Read bills, budgets, and statement analyses in your language with automatic right-to-left layout mirroring for Urdu, Kashmiri, and Sindhi."),
                new InnvtWhatsNewHighlight(
                    "sparkles",
                    "Read-Only Constitutional Concept Codex",
                    "Open 16 verified constitutional concepts via rashtreeya://concept/<slug> without ever modifying your private vault."),
            },
            technicalReleaseNotes:
                $"Rashtreeya v{ver} · Wave 33 Shared Zero-Flash 3-State Onboarding · NSA CNSA 2.0 INNVTKE1 (ML-KEM-1024 + HKDF-SHA-512 + AES-256-GCM) & ML-DSA-87 (rashtreeya-backup-v1) · SQLCipher 4.19.0 · MemKernel U > T > A · 3-Mode OpenSource/OfficialPackage/LocalSource boundary.");
    }

    public InnvtStartupRouteDecision EvaluateStartupRoute(
        string currentAppVersion = CurrentAppVersion,
        bool hasReleaseHighlights = true,
        bool requireTermsReacceptanceOnVersionChange = false)
    {
        var context = new InnvtOnboardingGateContext(
            currentAppVersion: currentAppVersion,
            requiredTermsVersion: RequiredTermsVersion,
            hasReleaseHighlightsForCurrentVersion: hasReleaseHighlights,
            requireTermsReacceptanceOnVersionChange: requireTermsReacceptanceOnVersionChange);
        return _gate.EvaluateStartupRoute(context);
    }

    public InnvtOnboardingState CompleteOnboarding(
        string currentAppVersion,
        InnvtBackupProvider backupProvider,
        string? backupCustomPath,
        InnvtBackupCadence backupCadence,
        DateTimeOffset? acceptedUtc = null) =>
        _gate.CompleteOnboarding(
            currentAppVersion: currentAppVersion,
            acceptedTermsVersion: RequiredTermsVersion,
            backupProvider: backupProvider,
            backupCustomPath: backupCustomPath,
            backupCadence: backupCadence,
            acceptedUtc: acceptedUtc);

    public InnvtOnboardingState MarkWhatsNewSeen(string currentAppVersion = CurrentAppVersion) =>
        _gate.MarkWhatsNewSeen(currentAppVersion);

    public InnvtOnboardingState UpdateBackupPreference(
        InnvtBackupProvider backupProvider,
        string? backupCustomPath,
        InnvtBackupCadence backupCadence) =>
        _gate.UpdateBackupPreference(backupProvider, backupCustomPath, backupCadence);

    public static bool RequiresInitialTermsAcceptance(string? termsAcceptedVersion) =>
        InnvtOnboardingState.RequiresInitialTermsAcceptance(termsAcceptedVersion);

    /// <summary>
    /// Clears persisted and in-memory onboarding state via <see cref="IInnvtOnboardingGate.ResetForFreshStart"/>
    /// so subsequent startup routing evaluates cleanly as <see cref="InnvtStartupRouteDecision.FirstTimeOnboarding"/>.
    /// </summary>
    public InnvtOnboardingState ResetForFreshStart() => _gate.ResetForFreshStart();

    /// <summary>
    /// Safely archives any existing local data directory into a timestamped <c>recovery-archives</c>
    /// subfolder (never deleting user files) and resets onboarding via <see cref="ResetForFreshStart"/>
    /// so the user enters Wave 33 Visual Onboarding cleanly.
    /// </summary>
    public string ArchiveUnreadableLocalDataAndResetForFreshStart(DateTimeOffset? timestampUtc = null)
    {
        var archiveDir = BuildArchiveDestinationPath(timestampUtc);
        if (Directory.Exists(_localVaultRoot) && Directory.EnumerateFileSystemEntries(_localVaultRoot).Any())
        {
            Directory.CreateDirectory(archiveDir);
            foreach (var entry in Directory.EnumerateFileSystemEntries(_localVaultRoot))
            {
                var name = Path.GetFileName(entry);
                var dest = Path.Combine(archiveDir, name);
                if (Directory.Exists(entry))
                    Directory.Move(entry, dest);
                else if (File.Exists(entry))
                    File.Move(entry, dest, overwrite: true);
            }
        }

        _ = ResetForFreshStart();
        return archiveDir;
    }

    public string BuildArchiveDestinationPath(DateTimeOffset? timestampUtc = null)
    {
        var ts = (timestampUtc ?? DateTimeOffset.UtcNow).ToString("yyyyMMdd-HHmmss");
        return Path.Combine(_stateDirectory, "recovery-archives", $"rashtreeya-archive-{ts}");
    }

    /// <summary>
    /// Scans the configured backup destination (and local fallback backup directory) for the newest
    /// encrypted <c>*.innvtke1.json</c> backup and returns a plain-English summary safe for Wave 35's
    /// <c>InnvtStartupRecoveryHost.BackupSummaryPreview</c> (zero raw host paths or internal jargon).
    /// </summary>
    public (string? BackupFilePath, string? CalmPreviewSummary) DiscoverLatestEncryptedBackupSummary()
    {
        var candidateDirs = new List<(string Dir, string ProviderLabel)>();
        var activeDir = ResolveActiveBackupDirectory(allowLocalFallbackWhenCloudUnavailable: true);
        candidateDirs.Add((activeDir, FormatProviderDisplayName(CurrentState.BackupProvider)));

        var localDir = _locationResolver.ResolveBackupDirectory(
            InnvtBackupProvider.LocalOnly,
            AppFolderName,
            _localVaultRoot,
            customFolderPath: null);
        if (!string.Equals(Path.GetFullPath(localDir), Path.GetFullPath(activeDir), StringComparison.Ordinal))
        {
            candidateDirs.Add((localDir, "This Device (Local)"));
        }

        FileInfo? newest = null;
        string? newestLabel = null;
        foreach (var (dir, label) in candidateDirs)
        {
            if (!Directory.Exists(dir))
                continue;

            try
            {
                var found = Directory.EnumerateFiles(dir, "*.innvtke1.json", SearchOption.TopDirectoryOnly)
                    .Select(p => new FileInfo(p))
                    .OrderByDescending(static f => f.LastWriteTimeUtc)
                    .ThenByDescending(static f => f.Name, StringComparer.Ordinal)
                    .FirstOrDefault();
                if (found is not null && (newest is null || found.LastWriteTimeUtc > newest.LastWriteTimeUtc))
                {
                    newest = found;
                    newestLabel = label;
                }
            }
            catch (IOException)
            {
                // Ignore unreadable external drive during recovery scan.
            }
            catch (UnauthorizedAccessException)
            {
                // Ignore unmounted/restricted external folder during recovery scan.
            }
        }

        if (newest is null || newestLabel is null)
            return (null, null);

        var stamp = newest.LastWriteTimeUtc.ToString("yyyy-MM-dd HH:mm 'UTC'");
        return (newest.FullName, $"{newestLabel} · {stamp}");
    }

    public IReadOnlyList<InnvtDetectedBackupLocation> DetectBackupLocations()
    {
        var detected = _locationResolver.DetectLocations(AppFolderName, _localVaultRoot);
        var normalized = new InnvtDetectedBackupLocation[detected.Count];
        for (var i = 0; i < detected.Count; i++)
        {
            var item = detected[i];
            normalized[i] = item.Provider switch
            {
                InnvtBackupProvider.LocalOnly => item with
                {
                    DisplayName = "This Device (Local)",
                    Subtitle = "Encrypted INNVTKE1 vault backups stored privately on this device",
                },
                InnvtBackupProvider.InnvtOneFuture => item with
                {
                    DisplayName = "Innvt One Cloud Sync",
                    Subtitle = "Coming Soon — Paid Subscription (delivered exclusively via Innvt Framework)",
                    IsDetected = false,
                    SuggestedDirectoryPath = null,
                    IsComingSoon = true,
                },
                _ => item,
            };
        }

        return Array.AsReadOnly(normalized);
    }

    public string ResolveActiveBackupDirectory(bool allowLocalFallbackWhenCloudUnavailable = true)
    {
        var state = CurrentState;
        try
        {
            return _locationResolver.ResolveBackupDirectory(
                state.BackupProvider,
                AppFolderName,
                _localVaultRoot,
                state.BackupCustomPath);
        }
        catch (InvalidOperationException) when (allowLocalFallbackWhenCloudUnavailable)
        {
            return _locationResolver.ResolveBackupDirectory(
                InnvtBackupProvider.LocalOnly,
                AppFolderName,
                _localVaultRoot,
                customFolderPath: null);
        }
    }

    public static string FormatProviderDisplayName(InnvtBackupProvider provider) => provider switch
    {
        InnvtBackupProvider.LocalOnly => "This Device (Local)",
        InnvtBackupProvider.AppleICloudDrive => "Apple iCloud Drive",
        InnvtBackupProvider.GoogleDrive => "Google Drive",
        InnvtBackupProvider.OneDrive => "Microsoft OneDrive",
        InnvtBackupProvider.CustomFolder => "Custom Folder",
        InnvtBackupProvider.InnvtOneFuture => "Innvt One Cloud Sync (Coming Soon — Paid Subscription)",
        _ => "This Device (Local)",
    };

    /// <summary>
    /// Exports a live SQLCipher vault directly into the user's configured WhatsApp-style backup destination
    /// using Rashtreeya's Phase 2 CNSA 2.0 <c>INNVTKE1</c> + <c>ML-DSA-87</c> engine and writes the companion
    /// Framework <c>innvt-backup.manifest.v1.json</c> atomically with <c>0600</c> Unix permissions.
    /// </summary>
    public async Task<RashtreeyaBackupExportReceipt> ExportEncryptedBackupToConfiguredDestinationAsync(
        IRashtreeyaVaultStore vault,
        byte[] recipientMlKem1024PublicKey,
        byte[] signerMlDsa87PublicKey,
        byte[] signerMlDsa87PrivateKey,
        string appVersion = CurrentAppVersion,
        string? backupId = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(vault);

        var state = CurrentState;
        var destinationDir = ResolveActiveBackupDirectory(allowLocalFallbackWhenCloudUnavailable: true);
        Directory.CreateDirectory(destinationDir);

        var effectiveId = string.IsNullOrWhiteSpace(backupId)
            ? $"rashtreeya-bk-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..8]}"
            : backupId.Trim();
        var backupFilePath = Path.Combine(destinationDir, $"{effectiveId}.innvtke1.json");
        var manifestFilePath = Path.Combine(destinationDir, InnvtBackupLocationResolver.ManifestFileName);

        var bundle = await _pqcBackupService.ExportVaultToFileAsync(
            vault,
            backupFilePath,
            recipientMlKem1024PublicKey,
            signerMlDsa87PublicKey,
            signerMlDsa87PrivateKey,
            backupId: effectiveId,
            ct: ct).ConfigureAwait(false);

        var manifest = InnvtBackupLocationResolver.CreateEncryptedBackupManifest(
            AppIdentity,
            appVersion,
            state.BackupProvider,
            state.BackupCadence,
            createdUtc: bundle.CreatedAtUtc);
        var manifestJson = InnvtBackupLocationResolver.SerializeManifestJson(manifest);
        await WriteUtf8Atomically0600Async(manifestFilePath, manifestJson, ct).ConfigureAwait(false);

        return new RashtreeyaBackupExportReceipt(
            DestinationDirectory: destinationDir,
            BackupFilePath: backupFilePath,
            ManifestFilePath: manifestFilePath,
            ProviderDisplayName: FormatProviderDisplayName(state.BackupProvider),
            Bundle: bundle);
    }

    private sealed class InMemoryOnboardingStateStore : IInnvtOnboardingStateStore
    {
        private InnvtOnboardingState _state;

        public InMemoryOnboardingStateStore(InnvtOnboardingState initialState)
        {
            _state = initialState;
        }

        public InnvtOnboardingState Load() => _state;
        public void Save(InnvtOnboardingState state) => _state = state;
        public void Reset() => _state = InnvtOnboardingState.Empty;
    }
#else
    private readonly FileInnvtContractOnboardingStore _contractStore;
    private readonly InnvtContractOnboardingGate _contractGate;

    public RashtreeyaOnboardingCoordinator(
        string stateDirectory,
        string? localVaultRoot = null,
        RashtreeyaPqcBackupService? pqcBackupService = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stateDirectory);
        _stateDirectory = Path.GetFullPath(stateDirectory);
        _contractStore = new FileInnvtContractOnboardingStore(_stateDirectory);
        _contractGate = new InnvtContractOnboardingGate(_contractStore);
        _localVaultRoot = string.IsNullOrWhiteSpace(localVaultRoot)
            ? Path.Combine(_stateDirectory, "vault")
            : Path.GetFullPath(localVaultRoot);
        _pqcBackupService = pqcBackupService ?? new RashtreeyaPqcBackupService();
    }

    public string StateDirectory => _stateDirectory;
    public string LocalVaultRoot => _localVaultRoot;
    public RashtreeyaPqcBackupService PqcBackupService => _pqcBackupService;

    public static bool RequiresInitialTermsAcceptance(string? termsAcceptedVersion) =>
        InnvtContractOnboardingGate.RequiresInitialTermsAcceptance(termsAcceptedVersion);

    public InnvtContractStartupRoute EvaluateOpenSourceStartupRoute(
        string currentAppVersion = CurrentAppVersion,
        bool hasWhatsNewContent = true) =>
        _contractGate.EvaluateStartupRoute(currentAppVersion, hasWhatsNewContent);

    public void ResetForFreshStart() => _contractGate.ResetForFreshStart();

    public string ArchiveUnreadableLocalDataAndResetForFreshStart(DateTimeOffset? timestampUtc = null)
    {
        var ts = (timestampUtc ?? DateTimeOffset.UtcNow).ToString("yyyyMMdd-HHmmss");
        var archiveDir = Path.Combine(_stateDirectory, "recovery-archives", $"rashtreeya-archive-{ts}");
        if (Directory.Exists(_localVaultRoot) && Directory.EnumerateFileSystemEntries(_localVaultRoot).Any())
        {
            Directory.CreateDirectory(archiveDir);
            foreach (var entry in Directory.EnumerateFileSystemEntries(_localVaultRoot))
            {
                var name = Path.GetFileName(entry);
                var dest = Path.Combine(archiveDir, name);
                if (Directory.Exists(entry))
                    Directory.Move(entry, dest);
                else if (File.Exists(entry))
                    File.Move(entry, dest, overwrite: true);
            }
        }

        ResetForFreshStart();
        return archiveDir;
    }

    public IReadOnlyList<InnvtContractBackupLocation> DetectOpenSourceBackupLocations(string? userProfilePath = null) =>
        InnvtContractBackupDetector.DetectAvailableLocations(userProfilePath);

    public void CompleteOpenSourceOnboarding(
        string currentAppVersion,
        InnvtContractBackupProvider provider,
        InnvtContractBackupCadence cadence,
        string? customBackupDirectory)
    {
        var next = new InnvtContractOnboardingState(
            HasCompletedOnboarding: true,
            AcceptedTermsVersion: RequiredTermsVersion,
            LastSeenAppVersion: currentAppVersion,
            SelectedBackupProvider: provider,
            BackupCadence: cadence,
            CustomBackupDirectory: provider == InnvtContractBackupProvider.CustomFolder ? customBackupDirectory : null,
            UpdatedAtUtc: DateTimeOffset.UtcNow);
        _contractStore.Save(next);
    }
#endif

    /// <summary>
    /// Creates an Apache-2.0 contract gate backed by <see cref="FileInnvtContractOnboardingStore"/>
    /// (verified identical across <c>OpenSource</c>, <c>OfficialPackage</c>, and <c>LocalSource</c> builds).
    /// </summary>
    public static InnvtContractOnboardingGate CreateOpenSourceContractGate(string stateDirectory)
    {
        var store = new FileInnvtContractOnboardingStore(stateDirectory);
        return new InnvtContractOnboardingGate(store);
    }

    public static string GetDefaultStateDirectory()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
            localAppData = Path.GetTempPath();
        return Path.Combine(localAppData, AppFolderName, "state");
    }

    private static async Task WriteUtf8Atomically0600Async(string destinationPath, string utf8Content, CancellationToken ct)
    {
        var fullPath = Path.GetFullPath(destinationPath);
        var dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var tempPath = $"{fullPath}.{Guid.NewGuid():N}.tmp";
        var bytes = Encoding.UTF8.GetBytes(utf8Content);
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
                await fs.WriteAsync(bytes, ct).ConfigureAwait(false);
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
                // Best-effort temp file cleanup.
            }

            throw;
        }
    }
}
