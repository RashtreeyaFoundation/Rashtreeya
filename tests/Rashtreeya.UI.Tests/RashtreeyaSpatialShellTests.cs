// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using Avalonia.Media;
using Avalonia.Styling;
using Innvt.Framework.Abstractions.Lifecycle;
using Innvt.Framework.Abstractions.Onboarding;
using Innvt.Framework.Avalonia.Controls;
using Innvt.Framework.Avalonia.Controls.Onboarding;
using Innvt.Framework.Core.Lifecycle;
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
            Assert.Equal(4, app.Styles.Count);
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
                    Assert.True(readyVm.IsBackupSettingsModalOpen);
                    readyVm.SelectedBackupProvider = InnvtBackupProvider.CustomFolder;
                    readyVm.BackupCustomPath = tempCustomBackupDir;
                    readyVm.SelectedBackupCadence = InnvtBackupCadence.Weekly;
                    readyVm.SaveBackupPreferenceCommand.Execute(null);
                    Assert.False(readyVm.IsBackupSettingsModalOpen);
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
    public void Wave34_CalmStartupRecovery_SingleSurface_NoJargon_ResetForFreshStart_And_Retina_Render()
    {
        var tempStateDir = Path.Combine(Path.GetTempPath(), $"rashtreeya-ui-wave34-{Guid.NewGuid():N}");
        var vaultDir = Path.Combine(tempStateDir, "vault");
        Directory.CreateDirectory(vaultDir);
        var dummyDataFile = Path.Combine(vaultDir, "civic-vault.db");
        File.WriteAllText(dummyDataFile, "corrupted-fixture");

        try
        {
            HeadlessAvaloniaHarness.RunOnUiThread(() =>
            {
                var outDir = ResolveArtifactsParityDir();

                // Pre-complete onboarding so ArchiveAndStartFresh proves ResetForFreshStart() clears state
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

                // 2. Visible copy MUST be calm plain English with ZERO internal jargon
                var visibleCopy = $"{recoveryVm.StartupRecoveryTitle} {recoveryVm.StartupRecoverySummary}";
                foreach (var jargon in new[] { "keychain", "sqlcipher", "vault", "sqlite", "exception", "stacktrace" })
                {
                    Assert.DoesNotContain(jargon, visibleCopy, StringComparison.OrdinalIgnoreCase);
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

                // 4. Render Retina 2x Desktop & Mobile calm startup recovery captures for visual verification
                using (var desktopRecoveryBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                    view, 1280, 800, ThemeVariant.Dark, Path.Combine(outDir, "11-desktop-wave34-startup-recovery-dark-2x.png")))
                {
                    Assert.Equal(2560, desktopRecoveryBmp.Width);
                    Assert.Equal(1600, desktopRecoveryBmp.Height);
                    AssertNonBlankVisual(desktopRecoveryBmp, "Desktop Dark Wave 34 Calm Startup Recovery");
                }

                recoveryVm.ShowSimulatedTrafficLights = false;
                using (var mobileRecoveryBmp = HeadlessAvaloniaHarness.RenderRetina2xToPng(
                    view, 393, 852, ThemeVariant.Dark, Path.Combine(outDir, "12-mobile-wave34-startup-recovery-dark-2x.png")))
                {
                    Assert.Equal(786, mobileRecoveryBmp.Width);
                    Assert.Equal(1704, mobileRecoveryBmp.Height);
                    AssertNonBlankVisual(mobileRecoveryBmp, "Mobile 393x852 Dark Wave 34 Calm Startup Recovery");
                }

                // 5. Retry failure keeps recovery active with calm non-jargon status message
                recoveryVm.StartupRetryHandler = () => false;
                recoveryVm.RetryStartupRecoveryCommand.Execute(InnvtStartupRecoveryReason.ProfileCorruptOrLocked);
                Assert.True(recoveryVm.IsStartupRecoveryActive);
                Assert.False(string.IsNullOrWhiteSpace(recoveryVm.StartupRecoveryStatusMessage));
                Assert.DoesNotContain("sqlcipher", recoveryVm.StartupRecoveryStatusMessage, StringComparison.OrdinalIgnoreCase);

                // 6. QuitFromRecoveryCommand invokes host shutdown cleanly
                var shutdownRequested = false;
                recoveryVm.RequestAppShutdown = () => shutdownRequested = true;
                recoveryVm.QuitFromRecoveryCommand.Execute(InnvtStartupRecoveryReason.ProfileCorruptOrLocked);
                Assert.True(shutdownRequested);

                // 7. ArchiveAndStartFresh moves local files to archive, calls ResetForFreshStart(), and enters FirstTimeOnboarding
                recoveryVm.ArchiveAndStartFreshCommand.Execute(InnvtStartupRecoveryReason.ProfileCorruptOrLocked);
                Assert.False(recoveryVm.IsStartupRecoveryActive);
                Assert.True(recoveryVm.IsOnboardingGateActive);
                Assert.Equal(InnvtStartupStage.FirstTimeOnboarding, recoveryVm.ActiveStartupStage);
                Assert.Equal(InnvtOnboardingStep.Welcome, recoveryVm.ActiveOnboardingStep);
                Assert.False(File.Exists(dummyDataFile));
            });
        }
        finally
        {
            if (Directory.Exists(tempStateDir))
                Directory.Delete(tempStateDir, recursive: true);
        }
    }
}
