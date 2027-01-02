// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using System.Collections.ObjectModel;
using Avalonia.Collections;
using Avalonia.Media;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Innvt.Framework.Abstractions.Lifecycle;
using Innvt.Framework.Abstractions.Onboarding;
using Innvt.Framework.Avalonia.Controls;
using Innvt.Framework.Avalonia.Controls.Onboarding;
using Rashtreeya.Core.Domain;
using Rashtreeya.Core.Services;
using Rashtreeya.Infrastructure.Memory;
using Rashtreeya.Infrastructure.Onboarding;

namespace Rashtreeya.UI.ViewModels;

public sealed record CivicQuickSearchItem(
    string Kind,
    string IdOrSlug,
    string Title,
    string Subtitle,
    string BadgeText);

public partial class RashtreeyaShellViewModel : ObservableObject, IAsyncShutdownParticipant, IDisposable
{
    private readonly CountryCivicPackRegistry _packRegistry = new();
    private readonly CivicConceptCodexRegistry _conceptCodex = new();
    private readonly CivicAnalysisEngine _analysisEngine;
    private readonly OptInPrimarySourceGroundingService _groundingService;
    private readonly CivicMemKernelService _memKernel;
    private readonly RashtreeyaOnboardingCoordinator _onboarding;
    private Innvt.Framework.Core.Onboarding.InnvtBackupDestinationMigrationCoordinator? _backupMigrationCoordinator;
    private int _disposed;

    [ObservableProperty] private string _activeNavId = "brief";
    [ObservableProperty] private string _activeSectionTitle = "Civic Brief";
    [ObservableProperty] private ThemeVariant _activeTheme = ThemeVariant.Dark;
    [ObservableProperty] private bool _isSolidGlass;
    [ObservableProperty] private bool _showSimulatedTrafficLights = true;
    [ObservableProperty] private bool _isCompactViewport;
    [ObservableProperty] private bool _isTabletSplitViewport;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActiveStartupStage), nameof(IsWorkspaceShellVisible), nameof(HasActiveOverlay))]
    private bool _isStartupRecoveryActive;

    [ObservableProperty] private InnvtStartupRecoveryReason _startupRecoveryReason = InnvtStartupRecoveryReason.ProfileCorruptOrLocked;
    [ObservableProperty] private string _startupRecoveryTitle = "We couldn't open your saved workspace";
    [ObservableProperty] private string _startupRecoverySummary =
        "Your saved files on this device haven't been changed. You can try again, restore from an encrypted backup, or quit.";
    [ObservableProperty] private string _startupRecoveryDiagnostics = string.Empty;
    [ObservableProperty] private bool _canRetryStartupRecovery = true;
    [ObservableProperty] private bool _canRestoreFromBackup;
    [ObservableProperty] private string? _startupRecoveryBackupSummary;
    [ObservableProperty] private bool _isStartupRecoveryBusy;
    [ObservableProperty] private string? _startupRecoveryStatusMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActiveStartupStage), nameof(IsWorkspaceShellVisible), nameof(HasActiveOverlay))]
    private bool _isOnboardingGateActive;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveOverlay))]
    private bool _isOnboardingReplayMode;

    [ObservableProperty] private InnvtOnboardingStep _activeOnboardingStep = InnvtOnboardingStep.Welcome;
    [ObservableProperty] private bool _isOnboardingFullTermsOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActiveStartupStage), nameof(IsWorkspaceShellVisible), nameof(HasActiveOverlay))]
    private bool _isWhatsNewDialogOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveOverlay), nameof(IsModalDialogOpen))]
    private bool _isTermsModalOpen;

    [ObservableProperty] private InnvtStartupRouteDecision _initialStartupRoute = InnvtStartupRouteDecision.WorkspaceReady;
    [ObservableProperty] private InnvtBackupProvider _selectedBackupProvider = InnvtBackupProvider.LocalOnly;
    [ObservableProperty] private string? _backupCustomPath;
    [ObservableProperty] private InnvtBackupCadence _selectedBackupCadence = InnvtBackupCadence.Daily;
    [ObservableProperty] private InnvtBackupOldDestinationDisposition _selectedBackupOldDisposition =
        InnvtBackupOldDestinationDisposition.RemoveAfterVerifiedCommit;
    [ObservableProperty] private bool _isBackupDestinationPickerOpen;
    [ObservableProperty] private DateTimeOffset? _lastBackupUtc;
    [ObservableProperty] private long? _lastBackupSizeBytes;
    [ObservableProperty] private InnvtBackupMigrationResult? _backupMigrationStatusResult;
    [ObservableProperty] private string _backupSettingsValidationError = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveOverlay))]
    private bool _isAskAvaOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveOverlay), nameof(IsModalDialogOpen))]
    private bool _isGroundingSheetOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveOverlay), nameof(IsModalDialogOpen))]
    private bool _isConceptCodexOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveOverlay), nameof(IsModalDialogOpen))]
    private bool _isQuickSearchOpen;
    [ObservableProperty] private bool _isWelcomeVisible;
    [ObservableProperty] private bool _isSettingsActive;

    [ObservableProperty] private string _activeConceptSlug = string.Empty;
    [ObservableProperty] private string _activeConceptTitle = string.Empty;
    [ObservableProperty] private string _activeConceptAnchor = string.Empty;
    [ObservableProperty] private string _activeConceptSummary = string.Empty;
    [ObservableProperty] private string _activeConceptPrimarySources = string.Empty;
    [ObservableProperty] private string _activeConceptReferrerBanner = "Read-Only Constitutional Reference · Innvt.CivicConcepts.v1";
    [ObservableProperty] private string _activeConceptRelatedSection = "policy";
    [ObservableProperty] private string _deepLinkStatusMessage = string.Empty;

    [ObservableProperty] private string _quickSearchQuery = string.Empty;

    [ObservableProperty] private string _activeCountryPackId = CountryCivicPackRegistry.IndiaPackId;
    [ObservableProperty] private string _activeLanguageCode = "en-IN";
    [ObservableProperty] private string _activeLanguageDisplay = "EN · हिन्दी (+21)";
    [ObservableProperty] private FlowDirection _activeFlowDirection = FlowDirection.LeftToRight;

    [ObservableProperty] private bool _isAirGappedOfflineLock = true;
    [ObservableProperty] private bool _isOptInPrimarySourceEnabled;
    [ObservableProperty] private bool _useDyslexiaReadingRuler;
    [ObservableProperty] private bool _useHyperlegibleFont;

    [ObservableProperty] private string _askAvaPrompt = string.Empty;
    [ObservableProperty] private string _askAvaResponse =
        "Ask any civic question locally offline. Verified official records [T] stay strictly isolated from political commentary [A] via MemKernel U > T > A.";

    [ObservableProperty] private string _groundingQueryInput =
        "Union Budget FY 2026-27 Capital Expenditure MGNREGA Demand for Grants";
    [ObservableProperty] private string _groundingSanitizedPreview =
        "Union Budget FY 2026-27 Capital Expenditure MGNREGA Demand for Grants";
    [ObservableProperty] private string _groundingStatusMessage =
        "Default OFF · Air-Gap Offline Lock active. Enable Opt-In Primary-Source Research to verify against allowlisted official portals.";

    [ObservableProperty] private string _customStatementInput = string.Empty;
    [ObservableProperty] private PolicyDeconstructionV1 _activePolicy;
    [ObservableProperty] private CivicStatementAnalysisV1 _activeStatement;
    [ObservableProperty] private CivicTimelineV1 _activeTimeline;
    [ObservableProperty] private MilestoneDiffComparison _activeMilestoneDiff;
    [ObservableProperty] private CivicAudioBriefingScript _activeAudioBriefing;
    [ObservableProperty] private string _memKernelSummaryText =
        "MemKernel 5-Zone OS-MMU · U > T > A Strict Isolation Active";

    public AvaloniaList<SpatialNavItem> PrimaryNavItems { get; } = [];
    public AvaloniaList<SpatialCollectionItem> CollectionItems { get; } = [];
    public ObservableCollection<CivicLanguageDescriptor> AvailableLanguages { get; } = [];
    public ObservableCollection<CountryCivicPack> AvailableCountryPacks { get; } = [];
    public ObservableCollection<CivicBriefSummary> RecentBriefs { get; } = [];
    public ObservableCollection<CivicQuickSearchItem> QuickSearchResults { get; } = [];

    public CivicMemKernelService MemKernel => _memKernel;
    public CivicConceptCodexRegistry ConceptCodex => _conceptCodex;
    public RashtreeyaOnboardingCoordinator OnboardingCoordinator => _onboarding;
    public string CurrentAppVersion { get; }
    public IReadOnlyList<InnvtOnboardingStoryItem> OnboardingStoryItems { get; }
    public IReadOnlyList<InnvtTermsHighlight> OnboardingTermsHighlights { get; }
    public IReadOnlyList<InnvtDetectedBackupLocation> DetectedBackupLocations { get; private set; }
    public InnvtWhatsNewRelease ActiveWhatsNewRelease { get; }

    public string OnboardingHeadline => RashtreeyaOnboardingCoordinator.WelcomeHeadline;
    public string OnboardingSubtitle => RashtreeyaOnboardingCoordinator.WelcomeSubtitle;
    public string OnboardingTermsSummary => RashtreeyaOnboardingCoordinator.TermsSummary;
    public string OnboardingFullAgreementText => RashtreeyaOnboardingCoordinator.FullAgreementText;
    public string OnboardingFullTermsUrl => RashtreeyaOnboardingCoordinator.FullTermsUrl;
    public string WhatsNewButtonLabel => $"What's New (v{CurrentAppVersion})";
    public InnvtStartupStage ActiveStartupStage =>
        IsStartupRecoveryActive ? InnvtStartupStage.StartupRecovery
        : IsOnboardingGateActive ? InnvtStartupStage.FirstTimeOnboarding
        : IsWhatsNewDialogOpen ? InnvtStartupStage.WhatsNew
        : InnvtStartupStage.Workspace;
    public bool IsWorkspaceShellVisible => ActiveStartupStage == InnvtStartupStage.Workspace;
    public bool HasBackupValidationError => !string.IsNullOrWhiteSpace(BackupSettingsValidationError);
    public Func<bool>? StartupRetryHandler { get; set; }
    public Func<bool>? StartupRestoreFromBackupHandler { get; set; }
    public Action? RequestAppShutdown { get; set; }

    public InnvtBackupProvider ActiveBackupProvider => _onboarding.CurrentState.BackupProvider;
    public InnvtBackupCadence ActiveBackupCadence => _onboarding.CurrentState.BackupCadence;

    public string ActiveBackupSummaryText =>
        $"{RashtreeyaOnboardingCoordinator.FormatProviderDisplayName(_onboarding.CurrentState.BackupProvider)} · {_onboarding.CurrentState.BackupCadence} · CNSA 2.0 INNVTKE1 + ML-DSA-87";

    public string ActiveBackupDirectoryDisplay =>
        _onboarding.ResolveActiveBackupDirectory(allowLocalFallbackWhenCloudUnavailable: true);

    public string AcceptedTermsMetaText =>
        _onboarding.CurrentState.TermsAcceptedVersion is { Length: > 0 } ver
            ? $"Accepted {ver} ({_onboarding.CurrentState.TermsAcceptedUtc?.ToString("yyyy-MM-dd") ?? "Active"}) · Local-First & Strictly Non-Partisan"
            : "Pending Acceptance · Local-First & Strictly Non-Partisan Charter";

    string IAsyncShutdownParticipant.Name => nameof(RashtreeyaShellViewModel);

    public RashtreeyaShellViewModel()
        : this(RashtreeyaOnboardingCoordinator.CreateInMemoryCompleted(), RashtreeyaOnboardingCoordinator.CurrentAppVersion)
    {
    }

    public RashtreeyaShellViewModel(
        RashtreeyaOnboardingCoordinator onboardingCoordinator,
        string currentAppVersion = RashtreeyaOnboardingCoordinator.CurrentAppVersion)
    {
        ArgumentNullException.ThrowIfNull(onboardingCoordinator);
        ArgumentException.ThrowIfNullOrWhiteSpace(currentAppVersion);

        _onboarding = onboardingCoordinator;
        CurrentAppVersion = currentAppVersion.Trim();
        OnboardingStoryItems = RashtreeyaOnboardingCoordinator.BuildCivicStoryItems();
        OnboardingTermsHighlights = RashtreeyaOnboardingCoordinator.BuildTermsHighlights();
        DetectedBackupLocations = _onboarding.DetectBackupLocations();
        ActiveWhatsNewRelease = RashtreeyaOnboardingCoordinator.BuildWhatsNewRelease(CurrentAppVersion);

        var persisted = _onboarding.CurrentState;
        _selectedBackupProvider = persisted.BackupProvider;
        _backupCustomPath = persisted.BackupCustomPath;
        _selectedBackupCadence = persisted.BackupCadence;
        var (lastUtc, lastSize) = _onboarding.ReadActiveBackupMetadata();
        _lastBackupUtc = lastUtc;
        _lastBackupSizeBytes = lastSize;

        // Synchronous zero-flash 3-state cold-start gate evaluated BEFORE mounting any view:
        // FirstTimeOnboarding (persistent, never auto-dismisses) -> WhatsNewUpdate (once/version) -> WorkspaceReady.
        _initialStartupRoute = _onboarding.EvaluateStartupRoute(CurrentAppVersion);
        _isOnboardingGateActive = _initialStartupRoute == InnvtStartupRouteDecision.FirstTimeOnboarding;
        _isWhatsNewDialogOpen = _initialStartupRoute == InnvtStartupRouteDecision.WhatsNewUpdate;

        _analysisEngine = new CivicAnalysisEngine(_packRegistry);
        _groundingService = new OptInPrimarySourceGroundingService(_packRegistry);
        _memKernel = CivicMemKernelService.CreateDefault();
        _memKernelSummaryText = _memKernel.IsNativeBackendActive
            ? "MemKernel Native Rust 5-Zone OS-MMU · U > T > A Strict Isolation Active"
            : "MemKernel 5-Zone OS-MMU · U > T > A Strict Isolation Active";

        _ = _memKernel.SeedCivicConstitutionRulesAsync(_activeLanguageCode, _activeCountryPackId);
        var budgetSpan = CivicSampleCorpus.CreateSampleBudgetPrimarySpan();
        _ = _memKernel.RecordVerifiedPrimaryFactAsync("budget.fy27.capex_mgnrega", budgetSpan.VerbatimText, budgetSpan.SourceAttribution);

        _activePolicy = _analysisEngine.DeconstructPolicyOffline(
            documentId: "finance-bill-2026",
            title: "Finance & Agricultural Markets Amendment Bill, 2026",
            rawPrimaryText: CivicSampleCorpus.SampleFinanceBillRawText,
            sourceAttribution: "egazette.gov.in · Bill No. 42 of 2026",
            countryPackId: _activeCountryPackId,
            languageCode: _activeLanguageCode);

        _activeStatement = _analysisEngine.AnalyzeStatementOffline(
            analysisId: "lok-sabha-capex-2026",
            verbatimQuote: CivicSampleCorpus.SampleLokSabhaQuote,
            speaker: "Parliamentary Budget Debate",
            speakerRole: "Lok Sabha Floor Reply",
            dateIso: "2026-02-12",
            forumOrOrigin: "Lok Sabha Transcript · sansad.in p. 41",
            quoteProvenanceRing: CivicTrustRing.CommentaryOrDraft,
            localVerifiedRecords: [budgetSpan],
            countryPackId: _activeCountryPackId,
            languageCode: _activeLanguageCode);

        _activeTimeline = CivicSampleCorpus.CreateSampleDpdpPrecedentTimeline();
        _activeMilestoneDiff = _analysisEngine.CompareTimelineMilestones(
            _activeTimeline.Milestones[2],
            _activeTimeline.Milestones[3]);

        _activeAudioBriefing = _analysisEngine.BuildOfflineAudioScript(
            _activePolicy.DocumentId,
            _activePolicy.Title,
            "hi-IN",
            _activePolicy.CitizenKeyTakeaways);

        InitializeNavigation();
        LoadPacksAndLanguages();
        LoadSampleBriefs();
        RefreshQuickSearch();
    }

    public static RashtreeyaShellViewModel CreateForLiveStartup(
        string? stateDirectory = null,
        string currentAppVersion = RashtreeyaOnboardingCoordinator.CurrentAppVersion)
    {
        var vm = new RashtreeyaShellViewModel(RashtreeyaOnboardingCoordinator.CreatePersistent(stateDirectory), currentAppVersion);
        _ = vm.RecoverInterruptedBackupMigrationAsync();
        return vm;
    }

    /// <summary>
    /// Cleans any interrupted Wave 38 backup destination migration staging artifacts recorded in
    /// the crash-safe migration journal on startup.
    /// </summary>
    public async Task<InnvtBackupRecoveryReport> RecoverInterruptedBackupMigrationAsync(CancellationToken ct = default)
    {
        try
        {
            return await _onboarding.RecoverInterruptedBackupMigrationAsync(ct: ct).ConfigureAwait(false);
        }
        catch (Exception)
        {
            return new InnvtBackupRecoveryReport(
                InnvtBackupMigrationStatus.Failed,
                FoundInterruptedMigration: false,
                InterruptedStage: null,
                PreservedEndpoint: null,
                CleanedStagingDirectoriesCount: 0,
                Message: "Startup backup journal check skipped.");
        }
    }

    public static RashtreeyaShellViewModel CreateForStartupRecovery(
        InnvtStartupRecoveryReason reason,
        string technicalDiagnostics,
        string? stateDirectory = null,
        string currentAppVersion = RashtreeyaOnboardingCoordinator.CurrentAppVersion,
        string? backupSummaryPreview = null)
    {
        RashtreeyaOnboardingCoordinator coordinator;
        try
        {
            coordinator = RashtreeyaOnboardingCoordinator.CreatePersistent(stateDirectory);
        }
        catch (Exception)
        {
            coordinator = RashtreeyaOnboardingCoordinator.CreateInMemoryCompleted(currentAppVersion);
        }

        var vm = new RashtreeyaShellViewModel(coordinator, currentAppVersion);
        vm.EnterStartupRecovery(reason, technicalDiagnostics, backupSummaryPreview: backupSummaryPreview);
        return vm;
    }

    /// <summary>
    /// Transitions the exclusive full-window startup gate into Framework Wave 36's calm zero-garbage
    /// <see cref="InnvtStartupRecoveryHost"/> with plain-English copy, optional <c>Restore from Backup</c>
    /// priority, <c>DowngradeRequired</c> protection (hiding Try Again), and collapsed diagnostics.
    /// </summary>
    public void EnterStartupRecovery(
        InnvtStartupRecoveryReason reason,
        string technicalDiagnostics,
        string? calmTitle = null,
        string? calmSummary = null,
        string? backupSummaryPreview = null)
    {
        CloseNonBlockingModals();
        StartupRecoveryReason = reason;

        var discoveredBackup = string.IsNullOrWhiteSpace(backupSummaryPreview)
            ? _onboarding.DiscoverLatestEncryptedBackupSummary().CalmPreviewSummary
            : backupSummaryPreview.Trim();

        if (reason == InnvtStartupRecoveryReason.DowngradeRequired)
        {
            CanRetryStartupRecovery = false;
            CanRestoreFromBackup = false;
            StartupRecoveryBackupSummary = null;
            StartupRecoveryTitle = string.IsNullOrWhiteSpace(calmTitle)
                ? "Update Rashtreeya to open this workspace"
                : calmTitle.Trim();
            StartupRecoverySummary = string.IsNullOrWhiteSpace(calmSummary)
                ? "This local data was saved by a newer version of Rashtreeya. Your files are safe and untouched — install the latest version to continue without losing any data."
                : calmSummary.Trim();
        }
        else if (reason == InnvtStartupRecoveryReason.MigrationFailedRestored)
        {
            var hasBackup = !string.IsNullOrWhiteSpace(discoveredBackup);
            CanRetryStartupRecovery = true;
            CanRestoreFromBackup = hasBackup;
            StartupRecoveryBackupSummary = hasBackup ? discoveredBackup : null;
            StartupRecoveryTitle = string.IsNullOrWhiteSpace(calmTitle)
                ? "Update paused — your Rashtreeya data is safe"
                : calmTitle.Trim();
            StartupRecoverySummary = string.IsNullOrWhiteSpace(calmSummary)
                ? "A workspace update could not finish cleanly, so Rashtreeya automatically restored your pre-update copy with zero data loss. You can try again or inspect technical details."
                : calmSummary.Trim();
        }
        else if (reason == InnvtStartupRecoveryReason.BackupAvailable)
        {
            var resolvedPreview = string.IsNullOrWhiteSpace(discoveredBackup)
                ? "This Device (Local) · Encrypted backup ready"
                : discoveredBackup;
            CanRetryStartupRecovery = true;
            CanRestoreFromBackup = true;
            StartupRecoveryBackupSummary = resolvedPreview;
            StartupRecoveryTitle = string.IsNullOrWhiteSpace(calmTitle)
                ? "Restore your Rashtreeya workspace"
                : calmTitle.Trim();
            StartupRecoverySummary = string.IsNullOrWhiteSpace(calmSummary)
                ? "Your saved workspace couldn't be opened, but an encrypted backup is ready to restore. Your files remain safe and unchanged."
                : calmSummary.Trim();
        }
        else
        {
            var hasBackup = !string.IsNullOrWhiteSpace(discoveredBackup);
            CanRetryStartupRecovery = true;
            CanRestoreFromBackup = hasBackup;
            StartupRecoveryBackupSummary = hasBackup ? discoveredBackup : null;
            StartupRecoveryTitle = string.IsNullOrWhiteSpace(calmTitle)
                ? "We couldn't open your saved workspace"
                : calmTitle.Trim();
            StartupRecoverySummary = string.IsNullOrWhiteSpace(calmSummary)
                ? (hasBackup
                    ? "Your saved files on this device haven't been changed. You can restore from your latest encrypted backup, try again, or quit."
                    : "Your saved files on this device haven't been changed. You can try again, review technical details, or quit.")
                : calmSummary.Trim();
        }

        StartupRecoveryDiagnostics = technicalDiagnostics?.Trim() ?? string.Empty;
        StartupRecoveryStatusMessage = null;
        IsStartupRecoveryBusy = false;
        IsStartupRecoveryActive = true;
    }

    [RelayCommand]
    private void RestoreFromBackup(InnvtStartupRecoveryReason? reason)
    {
        _ = reason;
        IsStartupRecoveryBusy = true;
        try
        {
            var restored = StartupRestoreFromBackupHandler?.Invoke() ?? false;
            if (!restored)
            {
                StartupRecoveryStatusMessage =
                    "We couldn't restore from that backup automatically. Verify your backup folder is accessible, try again, or quit.";
                return;
            }

            StartupRecoveryStatusMessage = null;
            IsStartupRecoveryActive = false;
            InitialStartupRoute = _onboarding.EvaluateStartupRoute(CurrentAppVersion);
            IsOnboardingGateActive = InitialStartupRoute == InnvtStartupRouteDecision.FirstTimeOnboarding;
            IsWhatsNewDialogOpen = InitialStartupRoute == InnvtStartupRouteDecision.WhatsNewUpdate;
            RefreshOnboardingDisplayBindings();
        }
        finally
        {
            IsStartupRecoveryBusy = false;
        }
    }

    [RelayCommand]
    private void RetryStartupRecovery(InnvtStartupRecoveryReason? reason)
    {
        _ = reason;
        IsStartupRecoveryBusy = true;
        try
        {
            var recovered = StartupRetryHandler?.Invoke() ?? true;
            if (!recovered)
            {
                StartupRecoveryStatusMessage = CanRestoreFromBackup
                    ? "We still couldn't open your saved workspace. You can restore from your encrypted backup, review technical details, or quit."
                    : "We still couldn't open your saved workspace. Review technical details, try again, or quit.";
                return;
            }

            StartupRecoveryStatusMessage = null;
            IsStartupRecoveryActive = false;
            InitialStartupRoute = _onboarding.EvaluateStartupRoute(CurrentAppVersion);
            IsOnboardingGateActive = InitialStartupRoute == InnvtStartupRouteDecision.FirstTimeOnboarding;
            IsWhatsNewDialogOpen = InitialStartupRoute == InnvtStartupRouteDecision.WhatsNewUpdate;
        }
        finally
        {
            IsStartupRecoveryBusy = false;
        }
    }

    [RelayCommand]
    private void QuitFromRecovery(InnvtStartupRecoveryReason? reason)
    {
        _ = reason;
        RequestAppShutdown?.Invoke();
    }

    public bool IsCivicBriefVisible => !IsWelcomeVisible && ActiveNavId == "brief";
    public bool IsPolicyVisible => !IsWelcomeVisible && ActiveNavId == "policy";
    public bool IsStatementLensVisible => !IsWelcomeVisible && ActiveNavId == "lens";
    public bool IsPrecedentsVisible => !IsWelcomeVisible && ActiveNavId == "precedents";
    public bool IsVaultOrSettingsVisible => !IsWelcomeVisible && (ActiveNavId == "vault" || ActiveNavId == "settings");

    public string ThemeToggleLabel => ActiveTheme == ThemeVariant.Dark ? "Light" : "Dark";
    public string OfflineBadgeText => IsAirGappedOfflineLock ? "LOCAL-FIRST · AIR-GAP" : "LOCAL-FIRST · OPT-IN READY";
    public bool HasActiveOverlay => IsAskAvaOpen || IsModalDialogOpen || IsWhatsNewDialogOpen || (IsOnboardingGateActive && IsOnboardingReplayMode);
    public bool IsModalDialogOpen => IsGroundingSheetOpen || IsConceptCodexOpen || IsQuickSearchOpen || IsTermsModalOpen;

    partial void OnBackupSettingsValidationErrorChanged(string value) =>
        OnPropertyChanged(nameof(HasBackupValidationError));

    partial void OnQuickSearchQueryChanged(string value) => RefreshQuickSearch();

    partial void OnIsAirGappedOfflineLockChanged(bool value)
    {
        if (value)
            IsOptInPrimarySourceEnabled = false;
        OnPropertyChanged(nameof(OfflineBadgeText));
    }

    public void SelectSection(string sectionId)
    {
        if (string.IsNullOrWhiteSpace(sectionId))
            return;

        IsWelcomeVisible = string.Equals(sectionId, "welcome", StringComparison.OrdinalIgnoreCase);
        IsSettingsActive = string.Equals(sectionId, "settings", StringComparison.OrdinalIgnoreCase);

        if (!IsWelcomeVisible)
            ActiveNavId = sectionId.ToLowerInvariant();

        ActiveSectionTitle = sectionId.ToLowerInvariant() switch
        {
            "brief" => "Civic Brief",
            "policy" => "Bill & Policy",
            "lens" => "Statement Lens",
            "precedents" => "Precedents",
            "vault" => "Civic Vault",
            "settings" => "Settings & Languages",
            "welcome" => "Welcome · 22 Languages",
            _ => "Civic Brief",
        };

        foreach (var item in PrimaryNavItems)
            item.IsActive = string.Equals(item.Id, ActiveNavId, StringComparison.OrdinalIgnoreCase);

        RaiseVisibilityChanged();
    }

    public void SelectLanguage(string languageCode)
    {
        var pack = _packRegistry.GetPack(ActiveCountryPackId);
        var desc = pack.Languages.FirstOrDefault(l => string.Equals(l.Code, languageCode, StringComparison.OrdinalIgnoreCase))
            ?? pack.Languages[0];

        ActiveLanguageCode = desc.Code;
        ActiveLanguageDisplay = $"{desc.NativeName} · {desc.Code}";
        ActiveFlowDirection = desc.IsRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        ActiveAudioBriefing = _analysisEngine.BuildOfflineAudioScript(
            ActivePolicy.DocumentId,
            ActivePolicy.Title,
            desc.Code,
            ActivePolicy.CitizenKeyTakeaways);

        if (IsConceptCodexOpen && _conceptCodex.TryGetBySlug(ActiveConceptSlug, out var activeConcept) && activeConcept is not null)
        {
            ActiveConceptTitle = activeConcept.GetLocalizedTitle(desc.Code);
            ActiveConceptSummary = activeConcept.GetLocalizedSummary(desc.Code);
        }
    }

    public void SelectCountryPack(string packId)
    {
        var pack = _packRegistry.GetPack(packId);
        ActiveCountryPackId = pack.PackId;
        AvailableLanguages.Clear();
        foreach (var lang in pack.Languages)
            AvailableLanguages.Add(lang);
        SelectLanguage(pack.Languages[0].Code);
    }

    [RelayCommand]
    private void ToggleTheme()
    {
        ActiveTheme = ActiveTheme == ThemeVariant.Dark ? ThemeVariant.Light : ThemeVariant.Dark;
        OnPropertyChanged(nameof(ThemeToggleLabel));
    }

    /// <summary>
    /// Strictly read-only receiver for <c>rashtreeya://concept/&lt;slug&gt;</c> deep-links
    /// (<c>Innvt.CivicConcepts.v1</c>). Enforces one-way epistemic firewall: zero writes to
    /// SQLCipher vault or MemKernel (<c>[U]</c>/<c>[T]</c>/<c>[A]</c>).
    /// </summary>
    public bool OpenCivicConceptDeepLink(string rawUri)
    {
        if (!RashtreeyaDeepLinkRouter.TryResolve(rawUri, _conceptCodex, out var resolution, out var refusal) ||
            resolution is null)
        {
            DeepLinkStatusMessage = refusal ?? "epistemic_firewall_blocked: Deep-link rejected.";
            return false;
        }

        if (!string.IsNullOrWhiteSpace(resolution.Request.NormalizedLanguageCode))
            SelectLanguage(resolution.Request.NormalizedLanguageCode);

        PresentConceptReference(
            resolution.Concept,
            resolution.Request.ReferrerTag is { Length: > 0 } referrer
                ? $"One-Way Read-Only Bridge ({referrer} → Rashtreeya) · {resolution.Request.Schema} · Zero Vault Write"
                : $"Read-Only Constitutional Reference · {resolution.Request.Schema} · Zero Vault Write");

        DeepLinkStatusMessage = $"Opened read-only concept '{resolution.Concept.Slug}' ({ActiveLanguageCode}).";
        return true;
    }

    public bool OpenConceptBySlug(string slug)
    {
        if (!_conceptCodex.TryGetBySlug(slug, out var concept) || concept is null)
            return false;

        PresentConceptReference(
            concept,
            $"Read-Only Constitutional Reference · {CivicConceptCodexRegistry.CanonicalSchema} · Offline Codex");
        return true;
    }

    private void PresentConceptReference(CivicConceptReference concept, string banner)
    {
        ActiveConceptSlug = concept.Slug;
        ActiveConceptTitle = concept.GetLocalizedTitle(ActiveLanguageCode);
        ActiveConceptAnchor = concept.ConstitutionalAnchor;
        ActiveConceptSummary = concept.GetLocalizedSummary(ActiveLanguageCode);
        ActiveConceptPrimarySources = string.Join("  ·  ", concept.PrimarySourceUrls);
        ActiveConceptReferrerBanner = banner;
        ActiveConceptRelatedSection = concept.RelatedSectionId;

        IsAskAvaOpen = false;
        IsGroundingSheetOpen = false;
        IsQuickSearchOpen = false;
        IsWelcomeVisible = false;
        IsConceptCodexOpen = true;
        RaiseVisibilityChanged();
    }

    public void OpenBrief(string briefId)
    {
        if (string.IsNullOrWhiteSpace(briefId))
            return;

        CloseActiveOverlay();
        switch (briefId.Trim().ToLowerInvariant())
        {
            case "lok-sabha-capex-2026":
                SelectSection("lens");
                break;
            case "state-water-circular-ml":
                SelectLanguage("ml-IN");
                SelectSection("policy");
                break;
            default:
                SelectSection("policy");
                break;
        }
    }

    public void SelectWatchlist(string watchlistId)
    {
        CloseActiveOverlay();
        switch (watchlistId?.Trim().ToLowerInvariant())
        {
            case "wl-dpdp":
                SelectSection("precedents");
                break;
            case "wl-constituency":
                SelectSection("lens");
                break;
            default:
                SelectSection("policy");
                break;
        }
    }

    public void RefreshQuickSearch()
    {
        QuickSearchResults.Clear();
        var q = QuickSearchQuery?.Trim() ?? string.Empty;

        foreach (var brief in RecentBriefs)
        {
            if (string.IsNullOrEmpty(q) ||
                brief.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                brief.KindBadge.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                brief.SourceCitation.Contains(q, StringComparison.OrdinalIgnoreCase))
            {
                QuickSearchResults.Add(new CivicQuickSearchItem(
                    Kind: "brief",
                    IdOrSlug: brief.Id,
                    Title: brief.Title,
                    Subtitle: $"{brief.SourceCitation} · {brief.MetaLine}",
                    BadgeText: brief.KindBadge));
            }
        }

        foreach (var concept in _conceptCodex.Search(q, maxResults: 6))
        {
            QuickSearchResults.Add(new CivicQuickSearchItem(
                Kind: "concept",
                IdOrSlug: concept.Slug,
                Title: concept.GetLocalizedTitle(ActiveLanguageCode),
                Subtitle: concept.ConstitutionalAnchor,
                BadgeText: "[T] CODEX"));
        }
    }

    public void OpenSearchResult(CivicQuickSearchItem? item)
    {
        if (item is null)
            return;

        if (string.Equals(item.Kind, "concept", StringComparison.OrdinalIgnoreCase))
        {
            OpenConceptBySlug(item.IdOrSlug);
        }
        else
        {
            OpenBrief(item.IdOrSlug);
        }
    }

    [RelayCommand]
    private void ToggleAskAva()
    {
        IsAskAvaOpen = !IsAskAvaOpen;
        if (IsAskAvaOpen)
        {
            IsGroundingSheetOpen = false;
            IsConceptCodexOpen = false;
            IsQuickSearchOpen = false;
        }
    }

    [RelayCommand]
    private void OpenQuickSearch()
    {
        RefreshQuickSearch();
        IsQuickSearchOpen = !IsQuickSearchOpen;
        if (IsQuickSearchOpen)
        {
            IsAskAvaOpen = false;
            IsGroundingSheetOpen = false;
            IsConceptCodexOpen = false;
        }
    }

    [RelayCommand]
    private void OpenSampleConceptCodex() =>
        OpenConceptBySlug("finance-commission-horizontal-devolution");

    [RelayCommand]
    private void ExploreConceptRelatedSection()
    {
        var target = string.IsNullOrWhiteSpace(ActiveConceptRelatedSection) ? "policy" : ActiveConceptRelatedSection;
        IsConceptCodexOpen = false;
        SelectSection(target);
    }

    [RelayCommand]
    private void SwitchCountryPack(string? packId)
    {
        if (!string.IsNullOrWhiteSpace(packId))
            SelectCountryPack(packId);
    }

    [RelayCommand]
    private void OpenSettings() => SelectSection("settings");

    [RelayCommand]
    private void OpenWelcome() => SelectSection("welcome");

    [RelayCommand]
    private void EnterCivicBrief() => SelectSection("brief");

    [RelayCommand]
    private void OpenGroundingSheet()
    {
        var preview = _groundingService.PreviewRedactedQuery(
            string.IsNullOrWhiteSpace(GroundingQueryInput) ? ActivePolicy.Title : GroundingQueryInput);
        GroundingSanitizedPreview = preview.SanitizedQuery;
        IsGroundingSheetOpen = true;
        IsAskAvaOpen = false;
        IsConceptCodexOpen = false;
        IsQuickSearchOpen = false;
    }

    [RelayCommand]
    private void CompleteOnboarding(InnvtOnboardingCompletionArgs? args)
    {
        var provider = args?.BackupProvider ?? SelectedBackupProvider;
        var customPath = args is not null ? args.BackupCustomPath : BackupCustomPath;
        var cadence = args?.BackupCadence ?? SelectedBackupCadence;

        var saved = _onboarding.CompleteOnboarding(
            currentAppVersion: CurrentAppVersion,
            backupProvider: provider,
            backupCustomPath: customPath,
            backupCadence: cadence);

        SelectedBackupProvider = saved.BackupProvider;
        BackupCustomPath = saved.BackupCustomPath;
        SelectedBackupCadence = saved.BackupCadence;
        IsOnboardingGateActive = false;
        IsOnboardingReplayMode = false;
        IsWhatsNewDialogOpen = false;
        ActiveOnboardingStep = InnvtOnboardingStep.Welcome;
        RefreshOnboardingDisplayBindings();
        SelectSection("brief");
    }

    [RelayCommand]
    private void AcknowledgeWhatsNew()
    {
        _ = _onboarding.MarkWhatsNewSeen(CurrentAppVersion);
        IsWhatsNewDialogOpen = false;
        RefreshOnboardingDisplayBindings();
    }

    [RelayCommand]
    private void OpenWhatsNewFromSettings()
    {
        CloseNonBlockingModals();
        IsWhatsNewDialogOpen = true;
    }

    [RelayCommand]
    private void OpenTermsFromSettings()
    {
        CloseNonBlockingModals();
        IsTermsModalOpen = true;
    }

    [RelayCommand]
    private void OpenBackupSettingsFromSettings()
    {
        CloseNonBlockingModals();
        SelectSection("settings");
        DetectedBackupLocations = _onboarding.DetectBackupLocations();
        OnPropertyChanged(nameof(DetectedBackupLocations));
        var state = _onboarding.CurrentState;
        SelectedBackupProvider = state.BackupProvider;
        BackupCustomPath = state.BackupCustomPath;
        SelectedBackupCadence = state.BackupCadence;
        BackupSettingsValidationError = string.Empty;
        IsBackupDestinationPickerOpen = true;
    }

    [RelayCommand]
    private async Task RunBackupNowAsync()
    {
        try
        {
            var (manifest, destinationDir) = await _onboarding.RunBackupNowAsync(CurrentAppVersion).ConfigureAwait(true);
            LastBackupUtc = manifest.CreatedUtc;
            LastBackupSizeBytes = manifest.Files.Sum(static f => f.SizeBytes);
            BackupMigrationStatusResult = new InnvtBackupMigrationResult
            {
                Status = InnvtBackupMigrationStatus.Succeeded,
                Message = "Encrypted backup snapshot created and verified.",
                ActiveEndpoint = new InnvtBackupEndpoint(
                    manifest.Provider,
                    destinationDir,
                    manifest.Cadence),
                CommittedManifest = manifest,
                AsyncCloudSyncNote = Innvt.Framework.Core.Onboarding.InnvtBackupDestinationMigrationCoordinator
                    .BuildAsyncCloudSyncNote(manifest.Provider),
            };
            RefreshOnboardingDisplayBindings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            BackupMigrationStatusResult = new InnvtBackupMigrationResult
            {
                Status = ex is UnauthorizedAccessException
                    ? InnvtBackupMigrationStatus.PermissionDenied
                    : InnvtBackupMigrationStatus.Failed,
                Message = $"Could not create encrypted backup snapshot: {ex.Message}",
            };
        }
    }

    /// <summary>
    /// Executes a live Wave 38 backup destination migration driven by <see cref="InnvtBackupDestinationSettingsView"/>,
    /// presenting progress, 3-way conflict resolution, Move vs Keep old copy, and verification outcomes.
    /// </summary>
    public async Task<InnvtBackupMigrationResult> ExecuteLiveBackupMigrationAsync(
        InnvtBackupDestinationSettingsView settingsView,
        InnvtBackupDestinationChangeRequestedArgs args,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(settingsView);
        ArgumentNullException.ThrowIfNull(args);

        if (args.TargetProvider == InnvtBackupProvider.CustomFolder
            && string.IsNullOrWhiteSpace(args.CustomFolderPath))
        {
            var missingPath = new InnvtBackupMigrationResult
            {
                Status = InnvtBackupMigrationStatus.DestinationUnavailable,
                Message = "Choose or enter a writable destination folder before switching backups.",
            };
            BackupMigrationStatusResult = missingPath;
            settingsView.StatusResult = missingPath;
            return missingPath;
        }

        try
        {
            _backupMigrationCoordinator ??= _onboarding.CreateBackupMigrationCoordinator();
            var request = _onboarding.BuildBackupMigrationRequest(
                targetProvider: args.TargetProvider,
                targetCustomFolderPath: args.CustomFolderPath,
                targetCadence: args.Cadence,
                oldDisposition: args.OldDisposition,
                conflictResolution: InnvtBackupTargetConflictResolution.Prompt,
                appVersion: CurrentAppVersion);

            var result = await settingsView.RunMigrationAsync(_backupMigrationCoordinator, request, ct).ConfigureAwait(true);
            SyncAfterMigrationOutcome(result);
            return result;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            var failed = new InnvtBackupMigrationResult
            {
                Status = ex is UnauthorizedAccessException
                    ? InnvtBackupMigrationStatus.PermissionDenied
                    : InnvtBackupMigrationStatus.DestinationUnavailable,
                Message = ex.Message,
            };
            BackupMigrationStatusResult = failed;
            settingsView.StatusResult = failed;
            return failed;
        }
    }

    public void SyncAfterMigrationOutcome(InnvtBackupMigrationResult? result)
    {
        BackupMigrationStatusResult = result;
        var state = _onboarding.CurrentState;
        SelectedBackupProvider = state.BackupProvider;
        BackupCustomPath = state.BackupCustomPath;
        SelectedBackupCadence = state.BackupCadence;
        if (result?.CommittedManifest is { } manifest)
        {
            LastBackupUtc = manifest.CreatedUtc;
            LastBackupSizeBytes = manifest.Files.Sum(static f => f.SizeBytes);
        }
        else
        {
            var (lastUtc, lastSize) = _onboarding.ReadActiveBackupMetadata();
            LastBackupUtc = lastUtc;
            LastBackupSizeBytes = lastSize;
        }

        if (result?.IsSuccess == true)
        {
            IsBackupDestinationPickerOpen = false;
        }

        RefreshOnboardingDisplayBindings();
    }

    [RelayCommand]
    private void SaveBackupPreference()
    {
        if (SelectedBackupProvider == InnvtBackupProvider.CustomFolder &&
            string.IsNullOrWhiteSpace(BackupCustomPath))
        {
            BackupSettingsValidationError = "Please enter a backup folder path or choose This Device (Local).";
            return;
        }

        var saved = _onboarding.UpdateBackupPreference(
            SelectedBackupProvider,
            BackupCustomPath,
            SelectedBackupCadence);
        SelectedBackupProvider = saved.BackupProvider;
        BackupCustomPath = saved.BackupCustomPath;
        SelectedBackupCadence = saved.BackupCadence;
        BackupSettingsValidationError = string.Empty;
        IsBackupDestinationPickerOpen = false;
        RefreshOnboardingDisplayBindings();
    }

    [RelayCommand]
    private void ResetBackupToLocal()
    {
        var saved = _onboarding.UpdateBackupPreference(
            InnvtBackupProvider.LocalOnly,
            backupCustomPath: null,
            SelectedBackupCadence);
        SelectedBackupProvider = saved.BackupProvider;
        BackupCustomPath = saved.BackupCustomPath;
        SelectedBackupCadence = saved.BackupCadence;
        BackupSettingsValidationError = string.Empty;
        IsBackupDestinationPickerOpen = false;
        RefreshOnboardingDisplayBindings();
    }

    [RelayCommand]
    private void CancelBackupSettings()
    {
        var state = _onboarding.CurrentState;
        SelectedBackupProvider = state.BackupProvider;
        BackupCustomPath = state.BackupCustomPath;
        SelectedBackupCadence = state.BackupCadence;
        BackupSettingsValidationError = string.Empty;
        IsBackupDestinationPickerOpen = false;
    }

    [RelayCommand]
    private void ReplayOnboardingTour()
    {
        CloseNonBlockingModals();
        DetectedBackupLocations = _onboarding.DetectBackupLocations();
        OnPropertyChanged(nameof(DetectedBackupLocations));
        ActiveOnboardingStep = InnvtOnboardingStep.Welcome;
        IsOnboardingReplayMode = true;
        IsOnboardingGateActive = true;
    }

    [RelayCommand]
    private void CloseActiveOverlay()
    {
        CloseNonBlockingModals();
        if (IsWhatsNewDialogOpen && _onboarding.CurrentState.OnboardingCompleted)
        {
            AcknowledgeWhatsNew();
        }
        // Mandatory FirstTimeOnboarding NEVER dismisses on Escape; only Settings replay can be dismissed.
        if (IsOnboardingGateActive && IsOnboardingReplayMode)
        {
            IsOnboardingGateActive = false;
            IsOnboardingReplayMode = false;
        }
    }

    private void CloseNonBlockingModals()
    {
        IsAskAvaOpen = false;
        IsGroundingSheetOpen = false;
        IsConceptCodexOpen = false;
        IsQuickSearchOpen = false;
        IsTermsModalOpen = false;
    }

    private void RefreshOnboardingDisplayBindings()
    {
        OnPropertyChanged(nameof(ActiveBackupProvider));
        OnPropertyChanged(nameof(ActiveBackupCadence));
        OnPropertyChanged(nameof(ActiveBackupSummaryText));
        OnPropertyChanged(nameof(ActiveBackupDirectoryDisplay));
        OnPropertyChanged(nameof(AcceptedTermsMetaText));
    }

    public ValueTask DrainAsync(CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return ValueTask.CompletedTask;
        _backupMigrationCoordinator?.Dispose();
        _backupMigrationCoordinator = null;
        return _memKernel.DisposeAsync();
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        _backupMigrationCoordinator?.Dispose();
        _backupMigrationCoordinator = null;
        _ = _memKernel.DisposeAsync();
    }

    [RelayCommand]
    private async Task RunPrimarySourceVerificationAsync()
    {
        var preview = _groundingService.PreviewRedactedQuery(
            string.IsNullOrWhiteSpace(GroundingQueryInput) ? ActivePolicy.Title : GroundingQueryInput);
        GroundingSanitizedPreview = preview.SanitizedQuery;

        var result = await _groundingService.VerifyOfficialUrlAsync(
            rawQuery: GroundingQueryInput,
            candidateUrl: new Uri("https://indiabudget.gov.in/doc/Budget_at_Glance.pdf"),
            isOptInEnabled: IsOptInPrimarySourceEnabled,
            isAirGapped: IsAirGappedOfflineLock,
            explicitUserConsentConfirmed: IsOptInPrimarySourceEnabled && !IsAirGappedOfflineLock,
            countryPackId: ActiveCountryPackId);

        GroundingStatusMessage = result.StatusMessage;
    }

    [RelayCommand]
    private async Task SendAskAvaAsync()
    {
        if (string.IsNullOrWhiteSpace(AskAvaPrompt))
            return;

        var prompt = AskAvaPrompt.Trim();
        var brief = await _memKernel.BuildCivicBriefAsync(prompt, tokenBudget: 800);
        AskAvaResponse =
            $"MemKernel Brief ({brief.UserRules.Length} [U] · {brief.ToolFacts.Length} [T] · {brief.AssistantNotes.Length} [A]):\n" +
            $"For \"{prompt}\" — Primary records [T] cite {ActivePolicy.ConstitutionalJurisdiction} & exact statutory clauses in Pane A. " +
            "Proponents emphasize formalization/capital outlay goals; critics raise compliance readiness, federal balance, and delegated rule limits. (100% offline)";
        AskAvaPrompt = string.Empty;
    }

    [RelayCommand]
    private void AnalyzeCustomStatement()
    {
        if (string.IsNullOrWhiteSpace(CustomStatementInput))
            return;

        ActiveStatement = _analysisEngine.AnalyzeStatementOffline(
            analysisId: $"stmt-{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}",
            verbatimQuote: CustomStatementInput.Trim(),
            speaker: "User-Submitted Statement",
            speakerRole: "Public Statement / Forward",
            dateIso: DateTimeOffset.UtcNow.ToString("yyyy-MM-dd"),
            forumOrOrigin: "Local Offline Input (Origin Unverified [A])",
            quoteProvenanceRing: CivicTrustRing.CommentaryOrDraft,
            localVerifiedRecords: [CivicSampleCorpus.CreateSampleBudgetPrimarySpan()],
            countryPackId: ActiveCountryPackId,
            languageCode: ActiveLanguageCode);

        SelectSection("lens");
    }

    [RelayCommand]
    private void ToggleAirGap()
    {
        IsAirGappedOfflineLock = !IsAirGappedOfflineLock;
        if (IsAirGappedOfflineLock)
            IsOptInPrimarySourceEnabled = false;
        OnPropertyChanged(nameof(OfflineBadgeText));
    }

    private void InitializeNavigation()
    {
        PrimaryNavItems.Add(new SpatialNavItem { Id = "brief", Label = "Civic Brief", IconId = "home", Badge = "3", IsActive = true });
        PrimaryNavItems.Add(new SpatialNavItem { Id = "policy", Label = "Bill & Policy", IconId = "document", Badge = "12" });
        PrimaryNavItems.Add(new SpatialNavItem { Id = "lens", Label = "Statement Lens", IconId = "quote", Badge = "8" });
        PrimaryNavItems.Add(new SpatialNavItem { Id = "precedents", Label = "Precedents", IconId = "clock" });
        PrimaryNavItems.Add(new SpatialNavItem { Id = "vault", Label = "Civic Vault", IconId = "shield", Badge = "29" });

        foreach (var wl in CivicSampleCorpus.CreateDefaultWatchlists())
        {
            CollectionItems.Add(new SpatialCollectionItem
            {
                Id = wl.WatchlistId,
                Label = wl.Title,
                Meta = wl.ItemCount.ToString(),
            });
        }
    }

    private void LoadPacksAndLanguages()
    {
        foreach (var pack in _packRegistry.AllPacks)
            AvailableCountryPacks.Add(pack);

        var india = _packRegistry.GetIndiaPack();
        foreach (var lang in india.Languages)
            AvailableLanguages.Add(lang);
    }

    private void LoadSampleBriefs()
    {
        RecentBriefs.Add(new CivicBriefSummary(
            "finance-bill-2026",
            "Union Finance Bill 2026 · Sections 14–19 Direct Tax & MSME Credit",
            "BILL DECONSTRUCTOR",
            "egazette.gov.in · Verified [T]",
            "6 sectors mapped · 3 delegated rule alerts · Audio 3m 20s (EN / HI / ML)",
            CivicTrustRing.PrimaryOfficialRecord,
            "en-IN",
            DateTimeOffset.UtcNow));

        RecentBriefs.Add(new CivicBriefSummary(
            "lok-sabha-capex-2026",
            "Parliamentary Debate Quote · Rural Employment Outlay vs. Actual Spend",
            "STATEMENT LENS",
            "Lok Sabha Transcript · [T] + [A]",
            "Factual baseline verified (MoSPI) · Proponents (2+) · Critics (2+) · 3 Context Lenses",
            CivicTrustRing.PrimaryOfficialRecord,
            "en-IN",
            DateTimeOffset.UtcNow.AddMinutes(-15)));

        RecentBriefs.Add(new CivicBriefSummary(
            "state-water-circular-ml",
            "State Water & Irrigation Circular · Canal Modernization Allocation",
            "INDIC OCR SCAN",
            "Local PDF · Malayalam → EN/HI",
            "Jurisdiction: State List (Schedule VII, List II) · Citizen eligibility extracted",
            CivicTrustRing.CommentaryOrDraft,
            "ml-IN",
            DateTimeOffset.UtcNow.AddHours(-2)));
    }

    private void RaiseVisibilityChanged()
    {
        OnPropertyChanged(nameof(IsCivicBriefVisible));
        OnPropertyChanged(nameof(IsPolicyVisible));
        OnPropertyChanged(nameof(IsStatementLensVisible));
        OnPropertyChanged(nameof(IsPrecedentsVisible));
        OnPropertyChanged(nameof(IsVaultOrSettingsVisible));
    }
}
