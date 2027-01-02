// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Innvt.Framework.Abstractions.Lifecycle;
using Innvt.Framework.Abstractions.Onboarding;
using Innvt.Framework.Abstractions.Security;
using Innvt.Framework.Avalonia.Controls;
using Innvt.Framework.Avalonia.Controls.Onboarding;
using Innvt.Framework.Avalonia.Presentation;
using Innvt.Framework.Core.Lifecycle;
using Innvt.Framework.Core.Onboarding;
using Innvt.Framework.Profile.Desktop.Security;
using Rashtreeya.Desktop;
using Rashtreeya.UI.Controls;
using Rashtreeya.UI.ViewModels;
using Rashtreeya.UI.Views;
using SkiaSharp;

namespace Rashtreeya.UI.Tests;

public sealed class RashtreeyaSpatialShellTests
{
    private static string ResolveArtifactsParityDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Rashtreeya.slnx")))
            {
                var workspaceRoot = Path.GetFullPath(Path.Combine(dir.FullName, "..", ".."));
                var outDir = Path.Combine(workspaceRoot, "artifacts", "visual-parity-phase2");
                Directory.CreateDirectory(outDir);
                return outDir;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate Rashtreeya.slnx workspace root.");
    }

    private static void AssertNonBlankVisual(SKBitmap bmp, string label)
    {
        var uniqueColors = new HashSet<uint>();
        var stepX = Math.Max(1, bmp.Width / 40);
        var stepY = Math.Max(1, bmp.Height / 40);
        for (var y = 0; y < bmp.Height; y += stepY)
        {
            for (var x = 0; x < bmp.Width; x += stepX)
            {
                uniqueColors.Add((uint)bmp.GetPixel(x, y));
            }
        }
        Assert.True(uniqueColors.Count >= 12, $"{label} rendered too few distinct colors ({uniqueColors.Count}); expected rich Tricolour glass UI.");
    }

    [Fact]
    public void Desktop_Dark_Light_Mobile_Ornament_And_RTL_Urdu_Render_Cleanly_Without_Crash()
    {
        HeadlessAvaloniaHarness.RunOnUiThread(() =>
        {
            var outDir = ResolveArtifactsParityDir();
            using var vm = new RashtreeyaShellViewModel();
            var view = new MainShellView { DataContext = vm };

            // 1. Desktop Dark (Civic Brief Home — D01)
            using (var darkBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                view, 1280, 800, ThemeVariant.Dark, Path.Combine(outDir, "01-desktop-civic-brief-dark-2x.png")))
            {
                Assert.Equal(2560, darkBmp.Width);
                Assert.Equal(1600, darkBmp.Height);
                AssertNonBlankVisual(darkBmp, "Desktop Dark Civic Brief");
            }

            // 2. Desktop Light (Civic Brief Home — D02)
            vm.ToggleThemeCommand.Execute(null);
            using (var lightBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                view, 1280, 800, ThemeVariant.Light, Path.Combine(outDir, "02-desktop-civic-brief-light-2x.png")))
            {
                Assert.Equal(2560, lightBmp.Width);
                Assert.Equal(1600, lightBmp.Height);
                AssertNonBlankVisual(lightBmp, "Desktop Light Civic Brief");
            }

            // Switch back to Dark for D03 Policy Deconstructor & D04 Statement Lens
            vm.ToggleThemeCommand.Execute(null);
            vm.SelectSection("policy");
            Assert.True(vm.IsPolicyVisible);
            using (var policyBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                view, 1280, 800, ThemeVariant.Dark, Path.Combine(outDir, "03-desktop-policy-deconstructor-dark-2x.png")))
            {
                Assert.Equal(2560, policyBmp.Width);
                AssertNonBlankVisual(policyBmp, "Desktop Dark Policy Deconstructor");
            }

            vm.SelectSection("lens");
            Assert.True(vm.IsStatementLensVisible);
            using (var lensBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                view, 1280, 800, ThemeVariant.Dark, Path.Combine(outDir, "04-desktop-statement-lens-dark-2x.png")))
            {
                Assert.Equal(2560, lensBmp.Width);
                AssertNonBlankVisual(lensBmp, "Desktop Dark Statement Lens");
            }

            // 5. Mobile compact VisionOS 50px ornament viewport (393x852 < 680px — M01)
            vm.ShowSimulatedTrafficLights = false;
            vm.SelectSection("brief");
            using (var mobileBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                view, 393, 852, ThemeVariant.Dark, Path.Combine(outDir, "05-mobile-ornament-393x852-dark-2x.png")))
            {
                Assert.Equal(786, mobileBmp.Width);
                Assert.Equal(1704, mobileBmp.Height);
                Assert.True(vm.IsCompactViewport);
                AssertNonBlankVisual(mobileBmp, "Mobile 393x852 Dark Ornament");
            }

            // 6. RTL Urdu language selection flips ActiveFlowDirection automatically & renders Light RTL view
            vm.ShowSimulatedTrafficLights = true;
            vm.SelectLanguage("ur-IN");
            Assert.Equal(FlowDirection.RightToLeft, vm.ActiveFlowDirection);
            vm.SelectSection("lens");
            vm.ToggleThemeCommand.Execute(null);
            using (var rtlBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                view, 1280, 800, ThemeVariant.Light, Path.Combine(outDir, "06-desktop-rtl-urdu-light-2x.png")))
            {
                Assert.Equal(2560, rtlBmp.Width);
                AssertNonBlankVisual(rtlBmp, "Desktop Light RTL Urdu Statement Lens");
            }

            vm.SelectLanguage("en-IN");
            Assert.Equal(FlowDirection.LeftToRight, vm.ActiveFlowDirection);
        });
    }

    [Fact]
    public void RashtreeyaDesktopApp_Initializes_Shared_Tricolour_Resources_Cleanly()
    {
        HeadlessAvaloniaHarness.RunOnUiThread(() =>
        {
            Assert.Equal("Rashtreeya", Avalonia.Application.Current?.Name);

            var app = new RashtreeyaDesktopApp();
            app.Initialize();
            Assert.Equal("Rashtreeya", app.Name);
            Assert.Equal(3, app.Resources.MergedDictionaries.Count);
            Assert.Equal(5, app.Styles.Count);
            Assert.True(app.TryFindResource("InnvtCalmDisclosureToggleTheme", ThemeVariant.Dark, out var calmTheme));
            Assert.NotNull(calmTheme);
        });
    }

    [Fact]
    public async Task DeepLink_ConceptCodex_QuickSearch_And_Instant_NonBlocking_Shutdown_Under_200ms()
    {
        var ct = TestContext.Current.CancellationToken;
        var outDir = ResolveArtifactsParityDir();

        using var vm = HeadlessAvaloniaHarness.RunOnUiThread(() => new RashtreeyaShellViewModel());

        // 1. Capture MemKernel snapshot before deep-link (prove ZERO vault/MemKernel writes)
        var beforeSnap = await vm.MemKernel.SnapshotAsync(ct);

        HeadlessAvaloniaHarness.RunOnUiThread(() =>
        {
            var view = new MainShellView { DataContext = vm };

            const string mosUri = "rashtreeya://concept/finance-commission-horizontal-devolution?lang=ml&ref=ministersofstate&schema=Innvt.CivicConcepts.v1";
            Assert.True(vm.OpenCivicConceptDeepLink(mosUri));
            Assert.True(vm.IsConceptCodexOpen);
            Assert.Equal("ml-IN", vm.ActiveLanguageCode);
            Assert.Equal("finance-commission-horizontal-devolution", vm.ActiveConceptSlug);
            Assert.Contains("ധനകാര്യ കമ്മീഷനും", vm.ActiveConceptTitle, StringComparison.Ordinal);
            Assert.Contains("ministersofstate", vm.ActiveConceptReferrerBanner, StringComparison.Ordinal);
            Assert.Contains("Zero Vault Write", vm.ActiveConceptReferrerBanner, StringComparison.Ordinal);

            // Render Retina 2x parity capture of Read-Only Constitutional Concept Codex overlay
            using var codexBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                view, 1280, 800, ThemeVariant.Dark, Path.Combine(outDir, "07-desktop-concept-deeplink-dark-2x.png"));
            Assert.Equal(2560, codexBmp.Width);
            Assert.Equal(1600, codexBmp.Height);
            AssertNonBlankVisual(codexBmp, "Desktop Dark Constitutional Concept Deep-Link Overlay");
        });

        // Confirm ZERO MemKernel mutation after deep-link open
        var afterSnap = await vm.MemKernel.SnapshotAsync(ct);
        Assert.Equal(beforeSnap.Facts.Length, afterSnap.Facts.Length);
        Assert.Equal(beforeSnap.PayloadSha256Hex, afterSnap.PayloadSha256Hex);

        HeadlessAvaloniaHarness.RunOnUiThread(() =>
        {
            // Blocked mutating deep-links must fail closed
            Assert.False(vm.OpenCivicConceptDeepLink("rashtreeya://vault/write?save=1"));
            Assert.Contains("epistemic_firewall_blocked", vm.DeepLinkStatusMessage, StringComparison.Ordinal);

            // 2. Cmd+K Quick Search filters all 16 concepts & recent briefs offline
            vm.OpenQuickSearchCommand.Execute(null);
            Assert.True(vm.IsQuickSearchOpen);
            Assert.False(vm.IsConceptCodexOpen);

            vm.QuickSearchQuery = "GST Council";
            Assert.Contains(vm.QuickSearchResults, r => r.IdOrSlug == "gst-council-cooperative-federalism");
            var gstHit = vm.QuickSearchResults.First(r => r.IdOrSlug == "gst-council-cooperative-federalism");
            vm.OpenSearchResult(gstHit);
            Assert.True(vm.IsConceptCodexOpen);
            Assert.Equal("gst-council-cooperative-federalism", vm.ActiveConceptSlug);

            // Esc closes active overlay cleanly
            vm.CloseActiveOverlayCommand.Execute(null);
            Assert.False(vm.HasActiveOverlay);
        });

        // 3. Instant non-blocking shutdown drain (< 200 ms SLA via Framework DesktopShutdownDrainCoordinator)
        var drain = new DesktopShutdownDrainCoordinator();
        using var reg = drain.RegisterParticipant(vm);
        var report = await drain.BeginShutdownAsync();
        Assert.Equal(InnvtShutdownPhase.Completed, report.Phase);
        Assert.Empty(report.TimedOutParticipants);
        Assert.Empty(report.FailedParticipants);
        Assert.True(report.Elapsed < TimeSpan.FromMilliseconds(200), $"Shutdown drain took {report.Elapsed.TotalMilliseconds:F1} ms (limit 200 ms).");
    }

    [Fact]
    public void Wave33_ZeroFlash_ThreeState_Onboarding_WhatsNew_SettingsReEntry_And_OssAdapter_Render_Desktop_And_Mobile()
    {
        var tempStateDir = Path.Combine(Path.GetTempPath(), $"rashtreeya-ui-wave33-{Guid.NewGuid():N}");
        var tempCustomBackupDir = Path.Combine(tempStateDir, "custom-backup-target");
        Directory.CreateDirectory(tempStateDir);
        Directory.CreateDirectory(tempCustomBackupDir);

        try
        {
            HeadlessAvaloniaHarness.RunOnUiThread(() =>
            {
                var outDir = ResolveArtifactsParityDir();

                // 1. State 1: FirstRun (Zero-Flash persistent onboarding — NEVER auto-dismisses!)
                using (var firstRunVm = RashtreeyaShellViewModel.CreateForLiveStartup(tempStateDir, "0.1.0"))
                {
                    Assert.Equal(InnvtStartupRouteDecision.FirstTimeOnboarding, firstRunVm.InitialStartupRoute);
                    Assert.True(firstRunVm.IsOnboardingGateActive);
                    Assert.False(firstRunVm.IsWorkspaceShellVisible);
                    Assert.False(firstRunVm.IsWhatsNewDialogOpen);
                    Assert.Equal(3, firstRunVm.OnboardingStoryItems.Count);
                    Assert.Equal(6, firstRunVm.DetectedBackupLocations.Count);

                    // Attempting to dismiss mandatory first-run via CloseActiveOverlay MUST leave gate active
                    firstRunVm.CloseActiveOverlayCommand.Execute(null);
                    Assert.True(firstRunVm.IsOnboardingGateActive);
                    Assert.False(firstRunVm.IsWorkspaceShellVisible);

                    var firstRunView = new MainShellView { DataContext = firstRunVm };
                    using (var welcomeBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                        firstRunView, 1280, 800, ThemeVariant.Dark, Path.Combine(outDir, "08-desktop-wave33-onboarding-welcome-dark-2x.png")))
                    {
                        Assert.Equal(2560, welcomeBmp.Width);
                        AssertNonBlankVisual(welcomeBmp, "Desktop Dark Wave 33 Onboarding Welcome");
                    }

                    // Advance to Step 2 (WhatsApp-style Backup Choice) & render Mobile 393x852 Retina 2x
                    firstRunVm.ActiveOnboardingStep = InnvtOnboardingStep.Backup;
                    firstRunVm.ShowSimulatedTrafficLights = false;
                    using (var mobileBackupBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                        firstRunView, 393, 852, ThemeVariant.Dark, Path.Combine(outDir, "09-mobile-wave33-onboarding-backup-dark-2x.png")))
                    {
                        Assert.Equal(786, mobileBackupBmp.Width);
                        AssertNonBlankVisual(mobileBackupBmp, "Mobile 393x852 Dark Wave 33 Backup Choice");
                    }

                    // Complete onboarding cleanly -> enters workspace
                    firstRunVm.CompleteOnboardingCommand.Execute(
                        new InnvtOnboardingCompletionArgs(InnvtBackupProvider.LocalOnly, null, InnvtBackupCadence.Daily, TermsAccepted: true));
                    Assert.False(firstRunVm.IsOnboardingGateActive);
                    Assert.True(firstRunVm.IsWorkspaceShellVisible);
                    Assert.False(firstRunVm.IsWhatsNewDialogOpen);
                }

                // 2. State 2: Version bump 0.1.0 -> 0.2.0 shows What's New ONCE inside exclusive InnvtStartupGateOverlayHost
                using (var upgradeVm = RashtreeyaShellViewModel.CreateForLiveStartup(tempStateDir, "0.2.0"))
                {
                    Assert.Equal(InnvtStartupRouteDecision.WhatsNewUpdate, upgradeVm.InitialStartupRoute);
                    Assert.Equal(InnvtStartupStage.WhatsNew, upgradeVm.ActiveStartupStage);
                    Assert.False(upgradeVm.IsOnboardingGateActive);
                    Assert.False(upgradeVm.IsWorkspaceShellVisible);
                    Assert.True(upgradeVm.IsWhatsNewDialogOpen);

                    var upgradeView = new MainShellView { DataContext = upgradeVm };
                    using (var whatsNewBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                        upgradeView, 1280, 800, ThemeVariant.Dark, Path.Combine(outDir, "10-desktop-wave33-whatsnew-dark-2x.png")))
                    {
                        Assert.Equal(2560, whatsNewBmp.Width);
                        AssertNonBlankVisual(whatsNewBmp, "Desktop Dark Wave 33 What's New Overlay");
                    }

                    upgradeVm.AcknowledgeWhatsNewCommand.Execute(null);
                    Assert.False(upgradeVm.IsWhatsNewDialogOpen);
                    Assert.Equal(InnvtStartupStage.Workspace, upgradeVm.ActiveStartupStage);
                    Assert.True(upgradeVm.IsWorkspaceShellVisible);
                }

                // 3. State 3: Returning launch on 0.2.0 goes straight to WorkspaceReady (zero flash!) + Settings re-entry
                using (var readyVm = RashtreeyaShellViewModel.CreateForLiveStartup(tempStateDir, "0.2.0"))
                {
                    Assert.Equal(InnvtStartupRouteDecision.WorkspaceReady, readyVm.InitialStartupRoute);
                    Assert.False(readyVm.IsOnboardingGateActive);
                    Assert.False(readyVm.IsWhatsNewDialogOpen);
                    Assert.True(readyVm.IsWorkspaceShellVisible);

                    // Settings re-entry: What's New, Terms/Charter, Backup Destination, Replay Tour
                    readyVm.OpenWhatsNewFromSettingsCommand.Execute(null);
                    Assert.True(readyVm.IsWhatsNewDialogOpen);
                    readyVm.CloseActiveOverlayCommand.Execute(null);
                    Assert.False(readyVm.IsWhatsNewDialogOpen);

                    readyVm.OpenTermsFromSettingsCommand.Execute(null);
                    Assert.True(readyVm.IsTermsModalOpen);
                    readyVm.CloseActiveOverlayCommand.Execute(null);
                    Assert.False(readyVm.IsTermsModalOpen);

                    readyVm.OpenBackupSettingsFromSettingsCommand.Execute(null);
                    Assert.True(readyVm.IsBackupDestinationPickerOpen);
                    readyVm.SelectedBackupProvider = InnvtBackupProvider.CustomFolder;
                    readyVm.BackupCustomPath = tempCustomBackupDir;
                    readyVm.SelectedBackupCadence = InnvtBackupCadence.Weekly;
                    readyVm.SaveBackupPreferenceCommand.Execute(null);
                    Assert.False(readyVm.IsBackupDestinationPickerOpen);
                    Assert.Contains("Custom Folder", readyVm.ActiveBackupSummaryText, StringComparison.Ordinal);

                    readyVm.ReplayOnboardingTourCommand.Execute(null);
                    Assert.True(readyVm.IsOnboardingGateActive);
                    Assert.True(readyVm.IsOnboardingReplayMode);
                    readyVm.CloseActiveOverlayCommand.Execute(null);
                    Assert.False(readyVm.IsOnboardingGateActive);
                }

                // 4. Apache-2.0 OpenSource fallback onboarding view constructs cleanly
                var ossView = RashtreeyaOssOnboardingAdapter.CreateView();
                Assert.NotNull(ossView);
            });
        }
        finally
        {
            if (Directory.Exists(tempStateDir))
                Directory.Delete(tempStateDir, recursive: true);
        }
    }

    [Fact]
    public void Wave34_Wave36_CalmStartupRecovery_ZeroArchive_NoJargon_And_Retina_Render()
    {
        var tempStateDir = Path.Combine(Path.GetTempPath(), $"rashtreeya-ui-wave36-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempStateDir);

        try
        {
            HeadlessAvaloniaHarness.RunOnUiThread(() =>
            {
                var outDir = ResolveArtifactsParityDir();

                using (var seedVm = RashtreeyaShellViewModel.CreateForLiveStartup(tempStateDir, "0.1.0"))
                {
                    seedVm.CompleteOnboardingCommand.Execute(
                        new InnvtOnboardingCompletionArgs(InnvtBackupProvider.LocalOnly, null, InnvtBackupCadence.Daily, TermsAccepted: true));
                }

                const string rawDiagnostics = "StartupException: SQLCipher page 1 header mismatch (code 26) at RashtreeyaVaultStore.InitializeAsync";
                using var recoveryVm = RashtreeyaShellViewModel.CreateForStartupRecovery(
                    InnvtStartupRecoveryReason.ProfileCorruptOrLocked,
                    rawDiagnostics,
                    tempStateDir,
                    "0.1.0");

                // 1. Exclusive StartupRecovery stage active — zero workspace bleed or duplicate error surfaces
                Assert.Equal(InnvtStartupStage.StartupRecovery, recoveryVm.ActiveStartupStage);
                Assert.True(recoveryVm.IsStartupRecoveryActive);
                Assert.False(recoveryVm.IsWorkspaceShellVisible);
                Assert.False(recoveryVm.IsOnboardingGateActive);

                // 2. Visible copy MUST be calm plain English with ZERO internal jargon and ZERO "archive" option
                var visibleCopy = $"{recoveryVm.StartupRecoveryTitle} {recoveryVm.StartupRecoverySummary}";
                foreach (var forbidden in new[] { "keychain", "sqlcipher", "vault", "sqlite", "exception", "stacktrace", "archive" })
                {
                    Assert.DoesNotContain(forbidden, visibleCopy, StringComparison.OrdinalIgnoreCase);
                }
                Assert.Contains("SQLCipher page 1 header mismatch", recoveryVm.StartupRecoveryDiagnostics, StringComparison.Ordinal);

                // 3. Mandatory recovery cannot be dismissed via CloseActiveOverlayCommand
                recoveryVm.CloseActiveOverlayCommand.Execute(null);
                Assert.True(recoveryVm.IsStartupRecoveryActive);
                Assert.Equal(InnvtStartupStage.StartupRecovery, recoveryVm.ActiveStartupStage);

                var view = new MainShellView { DataContext = recoveryVm };
                Assert.NotNull(view.StartupGateHost);
                Assert.NotNull(view.RecoveryHost);
                Assert.False(view.RecoveryHost.IsTechnicalDetailsExpanded);

                // Wave 36: ZERO Archive & Start Fresh button or confirmation banner anywhere in the visual/logical tree
                var buttons = view.RecoveryHost.GetLogicalDescendants().OfType<Button>().ToList();
                Assert.DoesNotContain(buttons, b => b.Name == "PART_ArchiveButton");
                Assert.DoesNotContain(buttons, b => b.Name == "PART_ConfirmArchiveButton");
                Assert.True(Assert.Single(buttons, b => b.Name == "PART_RetryButton").IsVisible);
                Assert.True(Assert.Single(buttons, b => b.Name == "PART_QuitButton").IsVisible);

                // 4. Render Retina 2x Desktop & Mobile calm zero-garbage startup recovery captures
                using (var desktopRecoveryBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                    view, 1280, 800, ThemeVariant.Dark, Path.Combine(outDir, "11-desktop-wave34-startup-recovery-dark-2x.png")))
                {
                    Assert.Equal(2560, desktopRecoveryBmp.Width);
                    Assert.Equal(1600, desktopRecoveryBmp.Height);
                    AssertNonBlankVisual(desktopRecoveryBmp, "Desktop Dark Wave 36 Zero-Garbage Startup Recovery");
                }

                recoveryVm.ShowSimulatedTrafficLights = false;
                using (var mobileRecoveryBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                    view, 393, 852, ThemeVariant.Dark, Path.Combine(outDir, "12-mobile-wave34-startup-recovery-dark-2x.png")))
                {
                    Assert.Equal(786, mobileRecoveryBmp.Width);
                    Assert.Equal(1704, mobileRecoveryBmp.Height);
                    AssertNonBlankVisual(mobileRecoveryBmp, "Mobile 393x852 Dark Wave 36 Zero-Garbage Startup Recovery");
                }

                // 5. Retry failure keeps recovery active with calm non-jargon, non-archive status message
                recoveryVm.StartupRetryHandler = () => false;
                recoveryVm.RetryStartupRecoveryCommand.Execute(InnvtStartupRecoveryReason.ProfileCorruptOrLocked);
                Assert.True(recoveryVm.IsStartupRecoveryActive);
                Assert.False(string.IsNullOrWhiteSpace(recoveryVm.StartupRecoveryStatusMessage));
                Assert.DoesNotContain("sqlcipher", recoveryVm.StartupRecoveryStatusMessage, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("archive", recoveryVm.StartupRecoveryStatusMessage, StringComparison.OrdinalIgnoreCase);

                // 6. QuitFromRecoveryCommand invokes host shutdown cleanly
                var shutdownRequested = false;
                recoveryVm.RequestAppShutdown = () => shutdownRequested = true;
                recoveryVm.QuitFromRecoveryCommand.Execute(InnvtStartupRecoveryReason.ProfileCorruptOrLocked);
                Assert.True(shutdownRequested);

                // 7. Retry success returns cleanly into WorkspaceReady with zero recovery-archives created
                recoveryVm.StartupRetryHandler = () => true;
                recoveryVm.RetryStartupRecoveryCommand.Execute(InnvtStartupRecoveryReason.ProfileCorruptOrLocked);
                Assert.False(recoveryVm.IsStartupRecoveryActive);
                Assert.Equal(InnvtStartupStage.Workspace, recoveryVm.ActiveStartupStage);
                Assert.False(Directory.Exists(Path.Combine(tempStateDir, "recovery-archives")));
            });
        }
        finally
        {
            if (Directory.Exists(tempStateDir))
                Directory.Delete(tempStateDir, recursive: true);
        }
    }

    [Fact]
    public async Task Wave35_Wave36_CalmRecovery_RestoreFromBackup_DowngradeRequired_ZeroArchive_And_InnvtSecureStorage_Render_Retina_2x()
    {
        var tempStateDir = Path.Combine(Path.GetTempPath(), $"rashtreeya-ui-wave35-{Guid.NewGuid():N}");
        var backupDir = Path.Combine(tempStateDir, "vault", "backups");
        var secureDir = Path.Combine(tempStateDir, "secure-custody");
        Directory.CreateDirectory(backupDir);
        Directory.CreateDirectory(secureDir);

        // Seed a realistic encrypted backup file so auto-discovery populates BackupSummaryPreview
        File.WriteAllText(Path.Combine(backupDir, "rashtreeya-bk-20270101.innvtke1.json"), "{\"schema\":\"rashtreeya.pqc-backup.v1\"}");

        try
        {
            // 1. Verify InnvtSecureStorage continuity across instances (Profile.Desktop Wave 35 custody wrapper)
            var identity = new InnvtAppIdentity("rashtreeya", "Rashtreeya", "com.rashtreeya.app");
            var storageOpts = new InnvtSecureStorageOptions(
                identity,
                secureDir,
                AllowPosixFallbackWhenDesktopKeyringUnavailable: true);
            using (var storage1 = InnvtSecureStorage.Create(storageOpts))
            {
                await storage1.SetAsync("civic-vault-continuity-check", "cnsa2-ready-2027");
                Assert.Equal(MasterKeyCustodyStatus.Success, storage1.LastCustodyStatus);
            }

            using (var storage2 = InnvtSecureStorage.Create(storageOpts))
            {
                var loaded = await storage2.GetAsync("civic-vault-continuity-check");
                Assert.Equal("cnsa2-ready-2027", loaded);
                Assert.Equal(MasterKeyCustodyStatus.Success, storage2.LastCustodyStatus);
            }

            HeadlessAvaloniaHarness.RunOnUiThread(() =>
            {
                var outDir = ResolveArtifactsParityDir();

                using (var seedVm = RashtreeyaShellViewModel.CreateForLiveStartup(tempStateDir, "0.1.0"))
                {
                    seedVm.CompleteOnboardingCommand.Execute(
                        new InnvtOnboardingCompletionArgs(InnvtBackupProvider.LocalOnly, null, InnvtBackupCadence.Daily, TermsAccepted: true));
                }

                // 2. BackupAvailable calm zero-garbage hierarchy: Restore from Backup primary, Try Again + Quit secondary, ZERO Archive button!
                using (var backupVm = RashtreeyaShellViewModel.CreateForStartupRecovery(
                    InnvtStartupRecoveryReason.BackupAvailable,
                    "SQLCipher header checksum mismatch; encrypted backup discovered.",
                    tempStateDir,
                    "0.1.0"))
                {
                    Assert.Equal(InnvtStartupStage.StartupRecovery, backupVm.ActiveStartupStage);
                    Assert.True(backupVm.CanRestoreFromBackup);
                    Assert.True(backupVm.CanRetryStartupRecovery);
                    Assert.False(string.IsNullOrWhiteSpace(backupVm.StartupRecoveryBackupSummary));
                    Assert.Contains("This Device (Local)", backupVm.StartupRecoveryBackupSummary, StringComparison.Ordinal);

                    var visibleCopy = $"{backupVm.StartupRecoveryTitle} {backupVm.StartupRecoverySummary} {backupVm.StartupRecoveryBackupSummary}";
                    foreach (var forbidden in new[] { "keychain", "sqlcipher", "vault", "sqlite", "exception", "archive" })
                        Assert.DoesNotContain(forbidden, visibleCopy, StringComparison.OrdinalIgnoreCase);

                    var view = new MainShellView { DataContext = backupVm };
                    using (var desktopBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                        view, 1280, 800, ThemeVariant.Dark, Path.Combine(outDir, "13-desktop-wave35-recovery-restore-backup-dark-2x.png")))
                    {
                        Assert.Equal(2560, desktopBmp.Width);
                        AssertNonBlankVisual(desktopBmp, "Desktop Dark Wave 36 Restore from Backup Recovery");
                    }

                    var buttons = view.RecoveryHost.GetLogicalDescendants().OfType<Button>().ToList();
                    var restoreBtn = Assert.Single(buttons, b => b.Name == "PART_RestoreBackupButton");
                    Assert.True(restoreBtn.IsVisible);
                    Assert.Contains("primary", restoreBtn.Classes);
                    Assert.DoesNotContain(buttons, b => b.Name == "PART_ArchiveButton");
                    Assert.DoesNotContain(buttons, b => b.Name == "PART_ConfirmArchiveButton");

                    backupVm.ShowSimulatedTrafficLights = false;
                    using (var mobileBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                        view, 393, 852, ThemeVariant.Dark, Path.Combine(outDir, "14-mobile-wave35-recovery-restore-backup-dark-2x.png")))
                    {
                        Assert.Equal(786, mobileBmp.Width);
                        AssertNonBlankVisual(mobileBmp, "Mobile Dark Wave 36 Restore from Backup Recovery");
                    }

                    // RestoreFromBackupCommand failure shows calm status, success returns cleanly to workspace
                    backupVm.StartupRestoreFromBackupHandler = () => false;
                    backupVm.RestoreFromBackupCommand.Execute(InnvtStartupRecoveryReason.BackupAvailable);
                    Assert.True(backupVm.IsStartupRecoveryActive);
                    Assert.False(string.IsNullOrWhiteSpace(backupVm.StartupRecoveryStatusMessage));

                    backupVm.StartupRestoreFromBackupHandler = () => true;
                    backupVm.RestoreFromBackupCommand.Execute(InnvtStartupRecoveryReason.BackupAvailable);
                    Assert.False(backupVm.IsStartupRecoveryActive);
                    Assert.Equal(InnvtStartupStage.Workspace, backupVm.ActiveStartupStage);
                }

                // 3. DowngradeRequired: Try Again & Restore hidden; Quit stays responsive; ZERO Archive button
                using (var downgradeVm = RashtreeyaShellViewModel.CreateForStartupRecovery(
                    InnvtStartupRecoveryReason.DowngradeRequired,
                    "Database schema v99 is newer than max supported v2 in com.rashtreeya.app.",
                    tempStateDir,
                    "0.1.0"))
                {
                    Assert.Equal(InnvtStartupStage.StartupRecovery, downgradeVm.ActiveStartupStage);
                    Assert.False(downgradeVm.CanRetryStartupRecovery);
                    Assert.False(downgradeVm.CanRestoreFromBackup);
                    Assert.Contains("Update Rashtreeya", downgradeVm.StartupRecoveryTitle, StringComparison.Ordinal);

                    var view = new MainShellView { DataContext = downgradeVm };
                    using (var downgradeBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                        view, 1280, 800, ThemeVariant.Dark, Path.Combine(outDir, "15-desktop-wave35-recovery-downgrade-dark-2x.png")))
                    {
                        Assert.Equal(2560, downgradeBmp.Width);
                        AssertNonBlankVisual(downgradeBmp, "Desktop Dark Wave 36 Downgrade Protection Recovery");
                    }

                    var buttons = view.RecoveryHost.GetLogicalDescendants().OfType<Button>().ToList();
                    Assert.DoesNotContain(buttons, b => b.Name == "PART_ArchiveButton");
                    Assert.False(Assert.Single(buttons, b => b.Name == "PART_RetryButton").IsVisible);
                    Assert.True(Assert.Single(buttons, b => b.Name == "PART_QuitButton").IsVisible);
                }

                // 4. MigrationFailedRestored calm reassurance state
                using (var restoredVm = RashtreeyaShellViewModel.CreateForStartupRecovery(
                    InnvtStartupRecoveryReason.MigrationFailedRestored,
                    "Migration v3 failed; pre-update snapshot automatically restored.",
                    tempStateDir,
                    "0.1.0"))
                {
                    Assert.Contains("Update paused", restoredVm.StartupRecoveryTitle, StringComparison.Ordinal);
                    Assert.Contains("zero data loss", restoredVm.StartupRecoverySummary, StringComparison.OrdinalIgnoreCase);
                    Assert.True(restoredVm.CanRetryStartupRecovery);
                }

                Assert.False(Directory.Exists(Path.Combine(tempStateDir, "recovery-archives")));
            });
        }
        finally
        {
            if (Directory.Exists(tempStateDir))
                Directory.Delete(tempStateDir, recursive: true);
        }
    }

    [Fact]
    public void Wave37_DraggableOverlayChrome_GoogleStyleCalmTermsSheet_HonestCopy_And_Retina_Render()
    {
        var tempStateDir = Path.Combine(Path.GetTempPath(), $"rashtreeya-ui-wave37-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempStateDir);

        try
        {
            HeadlessAvaloniaHarness.RunOnUiThread(() =>
            {
                var outDir = ResolveArtifactsParityDir();

                using var vm = RashtreeyaShellViewModel.CreateForLiveStartup(tempStateDir, "0.1.0");
                Assert.Equal(InnvtStartupStage.FirstTimeOnboarding, vm.ActiveStartupStage);
                Assert.Equal(4, vm.OnboardingTermsHighlights.Count);
                Assert.Equal("https://rashtreeya.in/legal", vm.OnboardingFullTermsUrl);

                // Honest non-contradictory copy check (zero template placeholders, zero innvt.in branding, zero "Private & Offline")
                var allOnboardingCopy = string.Join(" ", new[]
                {
                    vm.OnboardingHeadline,
                    vm.OnboardingSubtitle,
                    vm.OnboardingTermsSummary,
                    vm.OnboardingFullAgreementText,
                    vm.OnboardingFullTermsUrl,
                }.Concat(vm.OnboardingStoryItems.Select(s => $"{s.Title} {s.Subtitle}"))
                 .Concat(vm.OnboardingTermsHighlights.Select(h => $"{h.Title} {h.Summary}")));
                Assert.DoesNotContain("Pre-Release Template", allOnboardingCopy, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("Private & Offline", allOnboardingCopy, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("innvt.in", allOnboardingCopy, StringComparison.OrdinalIgnoreCase);

                var view = new MainShellView { DataContext = vm };

                // 1. Draggable overlay window chrome (44px PART_WindowDragStrip + PART_BackdropDragSurface) across ALL overlays
                static Border AssertDragStrip(Control host, string label)
                {
                    var strip = host.GetLogicalDescendants().OfType<Border>()
                        .FirstOrDefault(b => b.Name == "PART_WindowDragStrip");
                    Assert.True(strip is not null, $"Missing PART_WindowDragStrip in {label}.");
                    Assert.Equal(44d, strip!.Height);
                    return strip;
                }

                _ = AssertDragStrip(view.StartupGateHost, "StartupGateHost");
                _ = AssertDragStrip(view.OnboardingHost, "OnboardingHost");
                _ = AssertDragStrip(view.RecoveryHost, "RecoveryHost");
                _ = AssertDragStrip(view.WhatsNewDialog, "WhatsNewDialog");

                Assert.Contains(view.OnboardingHost.GetLogicalDescendants().OfType<Border>(), b => b.Name == "PART_BackdropDragSurface");
                Assert.Contains(view.RecoveryHost.GetLogicalDescendants().OfType<Border>(), b => b.Name == "PART_BackdropDragSurface");

                // 2. Google-style calm disclosure toggle (custom frosted theme, zero Fluent #0078D4 blue)
                var agreementToggle = Assert.Single(
                    view.OnboardingHost.GetLogicalDescendants().OfType<ToggleButton>(),
                    t => t.Name == "PART_AgreementToggle");
                Assert.NotNull(agreementToggle.Theme);

                agreementToggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var agreementBody = Assert.Single(
                    view.OnboardingHost.GetLogicalDescendants().OfType<Border>(),
                    b => b.Name == "PART_AgreementBody");
                Assert.True(agreementBody.IsVisible);

                // Render Retina 2x Desktop Onboarding with expanded Google-style Terms highlights
                using (var expandedBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                    view, 1280, 800, ThemeVariant.Dark, Path.Combine(outDir, "16-desktop-wave37-onboarding-terms-expanded-dark-2x.png")))
                {
                    Assert.Equal(2560, expandedBmp.Width);
                    AssertNonBlankVisual(expandedBmp, "Desktop Dark Wave 37 Onboarding Expanded Terms Highlights");
                }

                // 3. PART_ReadFullTermsButton opens frosted scrollable PART_FullTermsSheet modal
                var readFullBtn = Assert.Single(
                    view.OnboardingHost.GetLogicalDescendants().OfType<Button>(),
                    b => b.Name == "PART_ReadFullTermsButton");
                readFullBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.True(view.OnboardingHost.IsFullTermsOpen);
                Assert.True(vm.IsOnboardingFullTermsOpen);

                using (var sheetBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                    view, 1280, 800, ThemeVariant.Dark, Path.Combine(outDir, "17-desktop-wave37-full-terms-sheet-dark-2x.png")))
                {
                    Assert.Equal(2560, sheetBmp.Width);
                    AssertNonBlankVisual(sheetBmp, "Desktop Dark Wave 37 Full Terms Glass Sheet");
                }

                vm.ShowSimulatedTrafficLights = false;
                using (var mobileSheetBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                    view, 393, 852, ThemeVariant.Dark, Path.Combine(outDir, "18-mobile-wave37-full-terms-sheet-dark-2x.png")))
                {
                    Assert.Equal(786, mobileSheetBmp.Width);
                    AssertNonBlankVisual(mobileSheetBmp, "Mobile Dark Wave 37 Full Terms Glass Sheet");
                }

                // 4. Done closes Full Terms Sheet while keeping first-run onboarding persistent
                var doneBtn = Assert.Single(
                    view.OnboardingHost.GetLogicalDescendants().OfType<Button>(),
                    b => b.Name == "PART_DoneFullTermsButton");
                doneBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.False(view.OnboardingHost.IsFullTermsOpen);
                Assert.False(vm.IsOnboardingFullTermsOpen);
                Assert.True(vm.IsOnboardingGateActive);

                // 5. Wave 37.1 (49260f49): post-Show() live IsReducedMotion toggle (true -> false -> true) MUST NOT throw
                var liveWindow = new Window
                {
                    Width = 1280,
                    Height = 800,
                    RequestedThemeVariant = ThemeVariant.Dark,
                    Content = view,
                };
                try
                {
                    liveWindow.Show();
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();

                    view.OnboardingHost.IsReducedMotion = true;
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Assert.True(view.OnboardingHost.IsReducedMotion);

                    view.OnboardingHost.IsReducedMotion = false;
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Assert.False(view.OnboardingHost.IsReducedMotion);

                    view.OnboardingHost.IsReducedMotion = true;
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Assert.True(view.OnboardingHost.IsReducedMotion);

                    // Disclosure toggle remains responsive after live IsReducedMotion hot-toggles
                    var wasExpanded = agreementBody.IsVisible;
                    agreementToggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Assert.Equal(!wasExpanded, agreementBody.IsVisible);
                }
                finally
                {
                    liveWindow.Content = null;
                    liveWindow.Close();
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                }
            });
        }
        finally
        {
            if (Directory.Exists(tempStateDir))
                Directory.Delete(tempStateDir, recursive: true);
        }
    }

    [Fact]
    public void Wave38_Wave381_SplitBackFooter_LiveSettingsBackupMigration_ConflictSheet_And_TilingSafeWindow_Render_Retina_2x()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"rashtreeya-ui-wave38-{Guid.NewGuid():N}");
        var tempStateDir = Path.Combine(tempRoot, "state");
        var targetBackupDir = Path.Combine(tempRoot, "target-cloud-folder");
        Directory.CreateDirectory(tempStateDir);
        Directory.CreateDirectory(targetBackupDir);

        try
        {
            HeadlessAvaloniaHarness.RunOnUiThread(() =>
            {
                var outDir = ResolveArtifactsParityDir();

                // 1. Wave 38 Pillar A: balanced <- Back split footer on Step 2 Backup & Step 3 Quick Start
                using var vm = RashtreeyaShellViewModel.CreateForLiveStartup(tempStateDir, "0.1.0");
                var view = new MainShellView { DataContext = vm };

                vm.ActiveOnboardingStep = InnvtOnboardingStep.Backup;
                using (var step2Bmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                    view, 1280, 800, ThemeVariant.Dark, Path.Combine(outDir, "19-desktop-wave38-step2-split-footer-dark-2x.png")))
                {
                    Assert.Equal(2560, step2Bmp.Width);
                    AssertNonBlankVisual(step2Bmp, "Desktop Dark Wave 38 Step 2 Split Back Footer");
                }

                var backupBackBtn = Assert.Single(
                    view.OnboardingHost.GetLogicalDescendants().OfType<Button>(),
                    b => b.Name == "PART_BackupBackButton");
                Assert.True(backupBackBtn.MinWidth >= 96d);
                Assert.True(backupBackBtn.MinHeight >= 40d);
                var backChevron = Assert.Single(
                    backupBackBtn.GetLogicalDescendants().OfType<IconView>(),
                    i => i.IconId == "chevron-left");
                Assert.NotNull(backChevron);

                var quickStartBackBtn = Assert.Single(
                    view.OnboardingHost.GetLogicalDescendants().OfType<Button>(),
                    b => b.Name == "PART_QuickStartBackButton");
                Assert.True(quickStartBackBtn.MinWidth >= 96d);
                Assert.True(quickStartBackBtn.MinHeight >= 40d);

                // 2. Complete onboarding -> enter Settings -> verify live InnvtBackupDestinationSettingsView + "Back up now"
                vm.CompleteOnboardingCommand.Execute(
                    new InnvtOnboardingCompletionArgs(InnvtBackupProvider.LocalOnly, null, InnvtBackupCadence.Daily, TermsAccepted: true));
                vm.SelectSection("settings");

                var settingsBackupView = view.SettingsBackupDestinationView;
                Assert.NotNull(settingsBackupView);

                static void PumpUntilDone(Task task)
                {
                    var deadline = System.Diagnostics.Stopwatch.StartNew();
                    while (!task.IsCompleted && deadline.Elapsed < TimeSpan.FromSeconds(15))
                    {
                        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                        Thread.Sleep(5);
                    }
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Assert.True(task.IsCompleted, "Async UI task timed out.");
                    task.GetAwaiter().GetResult();
                }

                static T PumpUntilCompleted<T>(Task<T> task)
                {
                    PumpUntilDone(task);
                    return task.GetAwaiter().GetResult();
                }

                // Run real encrypted SQLCipher snapshot via "Back up now"
                PumpUntilDone(vm.RunBackupNowCommand.ExecuteAsync(null));
                Assert.NotNull(vm.LastBackupUtc);
                Assert.True(vm.LastBackupSizeBytes > 0);
                Assert.NotNull(vm.BackupMigrationStatusResult);
                Assert.True(vm.BackupMigrationStatusResult.IsSuccess);

                // Open inline destination picker & capture Retina 2x Settings Backup Migration screenshot
                vm.IsBackupDestinationPickerOpen = true;
                vm.SelectedBackupProvider = InnvtBackupProvider.CustomFolder;
                vm.BackupCustomPath = targetBackupDir;
                using (var settingsBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                    view, 1280, 800, ThemeVariant.Dark, Path.Combine(outDir, "20-desktop-wave38-settings-backup-migration-dark-2x.png")))
                {
                    Assert.Equal(2560, settingsBmp.Width);
                    AssertNonBlankVisual(settingsBmp, "Desktop Dark Wave 38 Settings Backup Migration View");
                }

                // 3. Seed existing backup file in resolved target folder -> trigger live migration -> ConflictResolution sheet opens!
                var localActiveDir = vm.OnboardingCoordinator.ResolveActiveBackupDirectory();
                var resolvedTargetDir = vm.OnboardingCoordinator.ResolveDirectoryForProvider(
                    InnvtBackupProvider.CustomFolder,
                    targetBackupDir);
                Directory.CreateDirectory(resolvedTargetDir);
                File.Copy(
                    Path.Combine(localActiveDir, Rashtreeya.Infrastructure.Storage.RashtreeyaBackupSnapshotTransferAdapter.VaultDatabaseFileName),
                    Path.Combine(resolvedTargetDir, Rashtreeya.Infrastructure.Storage.RashtreeyaBackupSnapshotTransferAdapter.VaultDatabaseFileName),
                    overwrite: true);
                File.Copy(
                    Path.Combine(localActiveDir, InnvtBackupArchiveManifest.FileName),
                    Path.Combine(resolvedTargetDir, InnvtBackupArchiveManifest.FileName),
                    overwrite: true);

                var conflictRes = PumpUntilCompleted(vm.ExecuteLiveBackupMigrationAsync(
                    settingsBackupView,
                    new InnvtBackupDestinationChangeRequestedArgs(
                        InnvtBackupProvider.CustomFolder,
                        targetBackupDir,
                        InnvtBackupCadence.Weekly,
                        InnvtBackupOldDestinationDisposition.KeepOldCopy)));

                Assert.Equal(InnvtBackupMigrationStatus.TargetBackupConflict, conflictRes.Status);
                Assert.True(settingsBackupView.MigrationSheet.IsOpen);
                Assert.Equal(InnvtBackupMigrationSheetMode.ConflictResolution, settingsBackupView.MigrationSheet.Mode);

                var overwriteBtn = Assert.Single(
                    settingsBackupView.MigrationSheet.GetLogicalDescendants().OfType<Button>(),
                    b => b.Name == "PART_ConflictOverwriteButton");
                var restoreBtn = Assert.Single(
                    settingsBackupView.MigrationSheet.GetLogicalDescendants().OfType<Button>(),
                    b => b.Name == "PART_ConflictRestoreButton");
                var cancelBtn = Assert.Single(
                    settingsBackupView.MigrationSheet.GetLogicalDescendants().OfType<Button>(),
                    b => b.Name == "PART_ConflictCancelButton");
                Assert.True(overwriteBtn.IsVisible);
                Assert.True(restoreBtn.IsVisible);
                Assert.True(cancelBtn.IsVisible);

                using (var conflictBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                    view, 1280, 800, ThemeVariant.Dark, Path.Combine(outDir, "21-desktop-wave38-backup-conflict-sheet-dark-2x.png")))
                {
                    Assert.Equal(2560, conflictBmp.Width);
                    AssertNonBlankVisual(conflictBmp, "Desktop Dark Wave 38 Backup Conflict Resolution Sheet");
                }

                // Resolve conflict via "Use this device's data" (OverwriteTargetWithCurrent) -> succeeds & closes sheet
                overwriteBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                // Wait briefly for async conflict resolution callback on UI dispatcher
                var sw = System.Diagnostics.Stopwatch.StartNew();
                while (settingsBackupView.MigrationSheet.IsOpen && sw.Elapsed < TimeSpan.FromSeconds(5))
                {
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Thread.Sleep(20);
                }
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();

                Assert.False(settingsBackupView.MigrationSheet.IsOpen);
                Assert.Equal(InnvtBackupProvider.CustomFolder, vm.ActiveBackupProvider);
                Assert.Equal(Path.GetFullPath(resolvedTargetDir), Path.GetFullPath(vm.ActiveBackupDirectoryDisplay));

                // 4. Wave 38.1: tiling-safe desktop window defaults (CanResize, MinWidth <= 480, MinHeight <= 480)
                var desktopWindow = new MainWindow(vm);
                Assert.True(desktopWindow.CanResize);
                Assert.True(desktopWindow.MinWidth <= 480d, $"Expected MinWidth <= 480 for WM tiling, got {desktopWindow.MinWidth}");
                Assert.True(desktopWindow.MinHeight <= 480d, $"Expected MinHeight <= 480 for WM tiling, got {desktopWindow.MinHeight}");
                Assert.Equal(1280d, desktopWindow.Width);
                Assert.Equal(800d, desktopWindow.Height);
                desktopWindow.Content = null;
            });
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void Wave39_AnimatedHeroHalo_FrostedMedallions_PrunedLowText_DiagnosticCode_And_WidenedQuit_Render_Retina_2x()
    {
        var tempStateDir = Path.Combine(Path.GetTempPath(), $"rashtreeya-ui-wave39-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempStateDir);

        static int WordCount(string? s) =>
            string.IsNullOrWhiteSpace(s)
                ? 0
                : s.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Length;

        try
        {
            HeadlessAvaloniaHarness.RunOnUiThread(() =>
            {
                var outDir = ResolveArtifactsParityDir();

                // 1. Wave 39 Pruned Low-Text Discipline across Welcome, Terms, Backup & What's New
                using var vm = RashtreeyaShellViewModel.CreateForLiveStartup(tempStateDir, "0.1.0");
                Assert.True(WordCount(vm.OnboardingSubtitle) <= 10, $"Welcome subtitle too wordy: {vm.OnboardingSubtitle}");
                Assert.True(WordCount(vm.OnboardingTermsSummary) <= 10, $"Terms summary too wordy: {vm.OnboardingTermsSummary}");
                foreach (var item in vm.OnboardingStoryItems)
                {
                    Assert.True(WordCount(item.Title) <= 4, $"Story title > 4 words: '{item.Title}'");
                    Assert.True(WordCount(item.Subtitle) <= 8, $"Story caption > 8 words: '{item.Subtitle}'");
                }
                foreach (var bullet in vm.OnboardingTermsHighlights)
                {
                    Assert.True(WordCount(bullet.Title) <= 4, $"Terms bullet title > 4 words: '{bullet.Title}'");
                    Assert.True(WordCount(bullet.Summary) <= 10, $"Terms bullet summary > 10 words: '{bullet.Summary}'");
                }
                Assert.True(WordCount(vm.ActiveWhatsNewRelease.Headline) <= 10);
                foreach (var h in vm.ActiveWhatsNewRelease.Highlights)
                {
                    Assert.True(WordCount(h.Headline) <= 4, $"What's New headline > 4 words: '{h.Headline}'");
                    Assert.True(WordCount(h.UserBenefit) <= 9, $"What's New benefit > 9 words: '{h.UserBenefit}'");
                }

                // 2. Step 1 Welcome: animated breathing hero halos + 44px frosted icon medallions + post-Show IsReducedMotion toggle
                var view = new MainShellView { DataContext = vm };
                using (var darkWelcome = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                    view, 1280, 800, ThemeVariant.Dark, Path.Combine(outDir, "22-desktop-wave39-visual-welcome-dark-2x.png")))
                {
                    Assert.Equal(2560, darkWelcome.Width);
                    AssertNonBlankVisual(darkWelcome, "Desktop Dark Wave 39 Visual Welcome");
                }

                vm.ActiveTheme = ThemeVariant.Light;
                using (var lightWelcome = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                    view, 1280, 800, ThemeVariant.Light, Path.Combine(outDir, "23-desktop-wave39-visual-welcome-light-2x.png")))
                {
                    Assert.Equal(2560, lightWelcome.Width);
                    AssertNonBlankVisual(lightWelcome, "Desktop Light Wave 39 Visual Welcome");
                }
                vm.ActiveTheme = ThemeVariant.Dark;

                var liveWindow = new Window
                {
                    Width = 1280,
                    Height = 800,
                    RequestedThemeVariant = ThemeVariant.Dark,
                    Content = view,
                };
                try
                {
                    liveWindow.Show();
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();

                    var centerpiece = Assert.Single(view.OnboardingHost.GetVisualDescendants().OfType<Grid>(), g => g.Name == "PART_HeroCenterpiece");
                    var outerHalo = Assert.Single(view.OnboardingHost.GetVisualDescendants().OfType<Border>(), b => b.Name == "PART_HeroHaloOuter");
                    var innerHalo = Assert.Single(view.OnboardingHost.GetVisualDescendants().OfType<Border>(), b => b.Name == "PART_HeroHaloInner");
                    Assert.True(centerpiece.Bounds.Width >= 88d);
                    Assert.True(outerHalo.Bounds.Width >= 88d);
                    Assert.True(innerHalo.Bounds.Width >= 72d);

                    for (var i = 0; i < 3; i++)
                    {
                        var cardIcon = Assert.Single(view.OnboardingHost.GetVisualDescendants().OfType<Border>(), b => b.Name == $"PART_StoryCardIcon_{i}");
                        Assert.True(cardIcon.Bounds.Width >= 40d, $"Expected frosted story icon medallion >= 40px, got {cardIcon.Bounds.Width}");
                    }

                    // Step 2 Backup: concise captions + compact 1-line Innvt One pill <= 56px
                    vm.ActiveOnboardingStep = InnvtOnboardingStep.Backup;
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    var innvtOneCard = Assert.Single(view.OnboardingHost.GetVisualDescendants().OfType<Border>(), b => b.Name == "PART_InnvtOneComingSoonCard");
                    Assert.True(innvtOneCard.Bounds.Height <= 56d, $"Expected compact Innvt One pill <= 56px, got {innvtOneCard.Bounds.Height:F1}");

                    // Step 3 Quick Start: single primary Finish CTA + single Back button (zero competing primary buttons)
                    vm.ActiveOnboardingStep = InnvtOnboardingStep.ProductQuickStart;
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    var finishBtn = Assert.Single(view.OnboardingHost.GetVisualDescendants().OfType<Button>(), b => b.Name == "PART_FinishButton");
                    var quickBackBtn = Assert.Single(view.OnboardingHost.GetVisualDescendants().OfType<Button>(), b => b.Name == "PART_QuickStartBackButton");
                    Assert.True(finishBtn.IsVisible);
                    Assert.True(quickBackBtn.IsVisible);
                    Assert.Contains("primary", finishBtn.Classes);

                    // Post-Show IsReducedMotion toggle preserves ControlTheme stability
                    var toggle = Assert.Single(view.OnboardingHost.GetLogicalDescendants().OfType<ToggleButton>(), t => t.Name == "PART_AgreementToggle");
                    var originalTheme = toggle.Theme;
                    view.OnboardingHost.IsReducedMotion = true;
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Assert.Same(originalTheme, toggle.Theme);
                    view.OnboardingHost.IsReducedMotion = false;
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Assert.Same(originalTheme, toggle.Theme);
                }
                finally
                {
                    liveWindow.Content = null;
                    liveWindow.Close();
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                }

                // Render Wave 39 Step 2 Backup & What's New Retina 2x captures
                vm.ActiveOnboardingStep = InnvtOnboardingStep.Backup;
                using (var step2Bmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                    view, 1280, 800, ThemeVariant.Dark, Path.Combine(outDir, "24-desktop-wave39-backup-step-dark-2x.png")))
                {
                    Assert.Equal(2560, step2Bmp.Width);
                    AssertNonBlankVisual(step2Bmp, "Desktop Dark Wave 39 Backup Step");
                }

                vm.CompleteOnboardingCommand.Execute(
                    new InnvtOnboardingCompletionArgs(InnvtBackupProvider.LocalOnly, null, InnvtBackupCadence.Daily, TermsAccepted: true));
                vm.OpenWhatsNewFromSettingsCommand.Execute(null);
                using (var whatsNewBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                    view, 1280, 800, ThemeVariant.Dark, Path.Combine(outDir, "25-desktop-wave39-whatsnew-dark-2x.png")))
                {
                    Assert.Equal(2560, whatsNewBmp.Width);
                    AssertNonBlankVisual(whatsNewBmp, "Desktop Dark Wave 39 What's New Frosted Medallions");
                }

                // 3. Wave 39 Startup Recovery: structured non-secret DiagnosticCode + widened >= 96x40 Quit button
                using var recoveryVm = RashtreeyaShellViewModel.CreateForStartupRecovery(
                    InnvtStartupRecoveryReason.BackupAvailable,
                    "SQLCipher header checksum mismatch; encrypted backup discovered.",
                    tempStateDir,
                    "0.1.0",
                    backupSummaryPreview: "This Device (Local) · Today 10:15 AM");
                Assert.Equal("BACKUP_RECOVERY_READY", recoveryVm.StartupRecoveryDiagnosticCode);

                var recoveryView = new MainShellView { DataContext = recoveryVm };
                Assert.Equal("BACKUP_RECOVERY_READY", recoveryView.RecoveryHost.DiagnosticCode);

                var quitBtn = Assert.Single(
                    recoveryView.RecoveryHost.GetLogicalDescendants().OfType<Button>(),
                    b => b.Name == "PART_QuitButton");
                Assert.True(quitBtn.MinWidth >= 96d, $"Expected Wave 39 widened Quit MinWidth >= 96, got {quitBtn.MinWidth}");
                Assert.True(quitBtn.MinHeight >= 40d, $"Expected Wave 39 Quit MinHeight >= 40, got {quitBtn.MinHeight}");

                // Expand Technical Details to confirm structured non-secret DiagnosticCode StatusTag renders cleanly
                recoveryView.RecoveryHost.IsTechnicalDetailsExpanded = true;
                var diagTag = Assert.Single(
                    recoveryView.RecoveryHost.GetLogicalDescendants().OfType<StatusTag>(),
                    s => s.Name == "PART_DiagnosticCodeTag");
                Assert.True(diagTag.IsVisible);
                Assert.Equal("BACKUP_RECOVERY_READY", diagTag.Text);

                using (var recBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                    recoveryView, 1280, 800, ThemeVariant.Dark, Path.Combine(outDir, "26-desktop-wave39-recovery-diagnostic-dark-2x.png")))
                {
                    Assert.Equal(2560, recBmp.Width);
                    AssertNonBlankVisual(recBmp, "Desktop Dark Wave 39 Recovery DiagnosticCode & Widened Quit");
                }

                // DowngradeRequired maps cleanly to APP_UPDATE_REQUIRED
                recoveryVm.EnterStartupRecovery(InnvtStartupRecoveryReason.DowngradeRequired, "Schema v99 > v2");
                Assert.Equal("APP_UPDATE_REQUIRED", recoveryVm.StartupRecoveryDiagnosticCode);
            });
        }
        finally
        {
            if (Directory.Exists(tempStateDir))
                Directory.Delete(tempStateDir, recursive: true);
        }
    }
}
