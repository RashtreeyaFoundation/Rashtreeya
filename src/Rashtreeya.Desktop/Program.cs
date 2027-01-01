// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Threading;
using Innvt.Framework.Abstractions.Lifecycle;
using Innvt.Framework.Avalonia.Desktop;
using Innvt.Framework.Core.Lifecycle;
using Rashtreeya.Core.Services;
using Rashtreeya.Infrastructure.AI;
using Rashtreeya.Infrastructure.Storage;
using Rashtreeya.UI;
using Rashtreeya.UI.ViewModels;

namespace Rashtreeya.Desktop;

internal static class Program
{
    public static readonly InnvtAppIdentity AppIdentity = new(
        brandId: "rashtreeya",
        displayName: "Rashtreeya",
        applicationId: "com.rashtreeya.app");

    private static readonly InnvtDesktopBootstrapOptions BootstrapOptions = new(
        UseInterFont: true,
        ShowInDockOnMacOs: true,
        EnableSessionManagementOnLinux: true,
        EnableTraceLogging: true,
        ShutdownMode: ShutdownMode.OnMainWindowClose);

    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length > 0 && string.Equals(args[0], "--cold-launch-smoke", StringComparison.Ordinal))
        {
            return RunColdLaunchSmoke();
        }

        var startupDeepLink = FindStartupDeepLinkUri(args);
        var drainCoordinator = new DesktopShutdownDrainCoordinator();

        return InnvtDesktopBootstrap.StartDesktopLifetime<RashtreeyaDesktopApp>(
            identity: AppIdentity,
            args: args,
            onLifetimeCreated: (lifetime, coordinator) =>
            {
                if (Application.Current is RashtreeyaDesktopApp app)
                {
                    app.AttachDesktopLifecycle(lifetime, coordinator, startupDeepLink);
                }
            },
            drainCoordinator: drainCoordinator,
            options: BootstrapOptions);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        InnvtDesktopBootstrap.Build<RashtreeyaDesktopApp>(AppIdentity, options: BootstrapOptions);

    internal static string? FindStartupDeepLinkUri(string[]? args)
    {
        if (args is null || args.Length == 0)
            return null;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i]?.Trim();
            if (!string.IsNullOrEmpty(arg) &&
                arg.StartsWith($"{RashtreeyaDeepLinkRouter.Scheme}://", StringComparison.OrdinalIgnoreCase))
            {
                return arg;
            }
        }

        return null;
    }

    private static int RunColdLaunchSmoke()
    {
        RashtreeyaSqlCipherRuntime.EnsureInitialized();
        var tempProfile = Path.Combine(Path.GetTempPath(), $"rashtreeya-smoke-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempProfile);
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var orchestrator = RashtreeyaAvaOrchestrator.OpenAsync(
                profileRootDirectory: tempProfile,
                allowStagedNativeOpen: true,
                stagedBaseDirectory: AppContext.BaseDirectory,
                ct: cts.Token).GetAwaiter().GetResult();
            try
            {
                var status = orchestrator.GetRuntimeStatusAsync(cts.Token).GetAwaiter().GetResult();
                var avail = orchestrator.GetAvailabilityAsync(cts.Token).GetAwaiter().GetResult();
                using var vm = new RashtreeyaShellViewModel();
                if (!status.IsNativeAvaReady || !status.IsMemKernelNativeActive || !status.IsFirecrawlNativeActive ||
                    orchestrator.FirecrawlIngestion is null || avail.Stage2ModelsCount != 6 || avail.TotalCatalogModels < 6)
                {
                    Console.Error.WriteLine(
                        $"COLD_LAUNCH_SMOKE_FAILED: nativeAva={status.IsNativeAvaReady} memKernelNative={status.IsMemKernelNativeActive} firecrawlNative={status.IsFirecrawlNativeActive} stage2={avail.Stage2ModelsCount} total={avail.TotalCatalogModels}");
                    return 1;
                }

                var smokeIngest = orchestrator.FirecrawlIngestion.IngestPrimaryDocumentToMemKernelAsync(
                    documentId: "cold-smoke-bill",
                    sourceUri: "https://egazette.gov.in/WriteReadData/2026/smoke-bill.html",
                    inlineUtf8Content: "<html><head><title>Gazette Smoke</title></head><body><main><h1>Section 14</h1><p>Out of the Consolidated Fund, ₹12,400 Crore is allocated as prescribed by rules.</p></main></body></html>",
                    ct: cts.Token).GetAwaiter().GetResult();
                if (!smokeIngest.MemKernelIngest.Succeeded || smokeIngest.DeconstructedPolicy.ImpactMatrix.Length != 6)
                {
                    Console.Error.WriteLine("COLD_LAUNCH_SMOKE_FAILED: Firecrawl primary-source ingestion smoke failed.");
                    return 1;
                }

                // Verify one-way rashtreeya://concept/<slug> deep-link receiver & firewall
                const string validLink = "rashtreeya://concept/finance-commission-horizontal-devolution?lang=ml&ref=ministersofstate&schema=Innvt.CivicConcepts.v1";
                if (!vm.OpenCivicConceptDeepLink(validLink) || !vm.IsConceptCodexOpen)
                {
                    Console.Error.WriteLine("COLD_LAUNCH_SMOKE_FAILED: Valid rashtreeya://concept deep-link failed to open.");
                    return 1;
                }
                if (vm.OpenCivicConceptDeepLink("rashtreeya://vault/write?save=1") ||
                    vm.OpenCivicConceptDeepLink("rashtreeya://concept/finance-commission-horizontal-devolution?ingest=fictional"))
                {
                    Console.Error.WriteLine("COLD_LAUNCH_SMOKE_FAILED: Epistemic firewall failed to block mutating deep-link.");
                    return 1;
                }

                // Verify instant < 200 ms non-blocking desktop shutdown drain
                var drain = new DesktopShutdownDrainCoordinator();
                using var reg = drain.RegisterParticipant(vm);
                var shutdownReport = drain.BeginShutdownAsync().GetAwaiter().GetResult();
                if (shutdownReport.Phase != InnvtShutdownPhase.Completed || shutdownReport.Elapsed >= TimeSpan.FromMilliseconds(200))
                {
                    Console.Error.WriteLine($"COLD_LAUNCH_SMOKE_FAILED: Shutdown drain exceeded 200 ms ({shutdownReport.Elapsed.TotalMilliseconds:F1} ms).");
                    return 1;
                }

                Console.WriteLine(
                    $"COLD_LAUNCH_SMOKE_OK: sqlcipher={RashtreeyaSqlCipherRuntime.LoadedSqliteVersion} nativeAva={status.IsNativeAvaReady} memKernelNative={status.IsMemKernelNativeActive} firecrawlNative={status.IsFirecrawlNativeActive} stage2={avail.Stage2ModelsCount} liveCatalog={avail.TotalCatalogModels} languages={vm.AvailableLanguages.Count} deepLinkCodex=16 drainMs={shutdownReport.Elapsed.TotalMilliseconds:F1} offlineOnly={status.IsOfflineOnlyDefault}");
                return 0;
            }
            finally
            {
                orchestrator.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }
        finally
        {
            if (Directory.Exists(tempProfile))
                Directory.Delete(tempProfile, recursive: true);
        }
    }
}

public sealed class RashtreeyaDesktopApp : Application
{
    private RashtreeyaShellViewModel? _shellViewModel;
    private MainWindow? _mainWindow;
    private InnvtDesktopLifecycleCoordinator? _lifecycleCoordinator;
    private string? _pendingDeepLinkUri;

    public override void Initialize()
    {
        Name = "Rashtreeya";
        InnvtDesktopBootstrap.ConfigureApplicationIdentity(this, Program.AppIdentity);
        RequestedThemeVariant = ThemeVariant.Dark;
        RashtreeyaApp.ApplySharedTheme(this);
    }

    public void AttachDesktopLifecycle(
        IClassicDesktopStyleApplicationLifetime lifetime,
        InnvtDesktopLifecycleCoordinator coordinator,
        string? startupDeepLinkUri)
    {
        _lifecycleCoordinator = coordinator;
        if (!string.IsNullOrWhiteSpace(startupDeepLinkUri))
            _pendingDeepLinkUri = startupDeepLinkUri;

        if (_mainWindow is not null)
            coordinator.AttachWindow(_mainWindow);
        if (_shellViewModel is not null)
            _ = coordinator.DrainCoordinator.RegisterParticipant(_shellViewModel);

        if (_shellViewModel is not null && !string.IsNullOrWhiteSpace(_pendingDeepLinkUri))
        {
            var pending = _pendingDeepLinkUri;
            _pendingDeepLinkUri = null;
            _ = _shellViewModel.OpenCivicConceptDeepLink(pending);
        }

        if (this.TryGetFeature<IActivatableLifetime>() is { } activatable)
        {
            activatable.Activated += OnApplicationActivated;
        }
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            try
            {
                _shellViewModel = RashtreeyaShellViewModel.CreateForLiveStartup();
            }
            catch (RashtreeyaVaultMigrationException migEx)
            {
                _shellViewModel = RashtreeyaShellViewModel.CreateForStartupRecovery(
                    migEx.RecoveryReason,
                    $"{migEx.GetType().Name}: {migEx.Message}");
            }
            catch (Exception ex)
            {
                _shellViewModel = RashtreeyaShellViewModel.CreateForStartupRecovery(
                    InnvtStartupRecoveryReason.ProfileCorruptOrLocked,
                    $"{ex.GetType().Name}: {ex.Message}");
            }

            _shellViewModel.RequestAppShutdown = () => desktop.Shutdown(0);
            _mainWindow = new MainWindow(_shellViewModel);
            desktop.MainWindow = _mainWindow;

            if (_lifecycleCoordinator is not null)
            {
                _lifecycleCoordinator.AttachWindow(_mainWindow);
                _ = _lifecycleCoordinator.DrainCoordinator.RegisterParticipant(_shellViewModel);
            }

            var initialLink = _pendingDeepLinkUri ?? Program.FindStartupDeepLinkUri(desktop.Args);
            if (!string.IsNullOrWhiteSpace(initialLink))
            {
                _pendingDeepLinkUri = null;
                _ = _shellViewModel.OpenCivicConceptDeepLink(initialLink);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void OnApplicationActivated(object? sender, ActivatedEventArgs e)
    {
        if (e is not ProtocolActivatedEventArgs protocol || protocol.Uri is null)
            return;

        var rawUri = protocol.Uri.AbsoluteUri;
        if (Dispatcher.UIThread.CheckAccess())
        {
            DispatchDeepLinkOnUi(rawUri);
        }
        else
        {
            Dispatcher.UIThread.Post(() => DispatchDeepLinkOnUi(rawUri), DispatcherPriority.Normal);
        }
    }

    private void DispatchDeepLinkOnUi(string rawUri)
    {
        if (_shellViewModel is null)
        {
            _pendingDeepLinkUri = rawUri;
            return;
        }

        _ = _shellViewModel.OpenCivicConceptDeepLink(rawUri);
        _mainWindow?.Activate();
    }
}
