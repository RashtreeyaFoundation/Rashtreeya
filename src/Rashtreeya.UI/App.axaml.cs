// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Innvt.Framework.Abstractions.Lifecycle;
using Rashtreeya.Infrastructure.Storage;
using Rashtreeya.UI.ViewModels;
using Rashtreeya.UI.Views;

namespace Rashtreeya.UI;

public sealed class RashtreeyaApp : Application
{
    private bool _initialized;
    private string? _pendingDeepLinkUri;

    public RashtreeyaShellViewModel? MobileShellViewModel { get; private set; }

    public override void Initialize()
    {
        if (_initialized)
            return;
        Name = "Rashtreeya";
        AvaloniaXamlLoader.Load(this);
        _initialized = true;
    }

    /// <summary>
    /// Attaches fresh, unowned ResourceInclude and StyleInclude instances for Innvt Framework's
    /// DesignTokens, RashtreeyaBrandTokens (Indian Tricolour Civic Glassmorphism), FluentTheme,
    /// InnvtSpatialShell, and Rashtreeya card styles directly to a host Application.
    /// </summary>
    public static void ApplySharedTheme(Application app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.Name = "Rashtreeya";
        app.RequestedThemeVariant ??= ThemeVariant.Dark;

        var baseUri = new Uri("avares://Rashtreeya.UI/");
        if (app.Resources.MergedDictionaries.Count == 0)
        {
            app.Resources.MergedDictionaries.Add(new ResourceInclude(baseUri)
            {
                Source = new Uri("avares://Innvt.Framework.Design/Themes/DesignTokens.axaml"),
            });
            app.Resources.MergedDictionaries.Add(new ResourceInclude(baseUri)
            {
                Source = new Uri("avares://Innvt.Framework.Design/Themes/RashtreeyaBrandTokens.axaml"),
            });
            app.Resources.MergedDictionaries.Add(new ResourceInclude(baseUri)
            {
                Source = new Uri("avares://Rashtreeya.UI/Tokens/RashtreeyaTheme.axaml"),
            });
        }

        if (app.Styles.Count == 0)
        {
            app.Styles.Add(new FluentTheme(null));
            app.Styles.Add(new StyleInclude(baseUri)
            {
                Source = new Uri("avares://Innvt.Framework.Design/Themes/InnvtTheme.axaml"),
            });
            app.Styles.Add(new StyleInclude(baseUri)
            {
                Source = new Uri("avares://Innvt.Framework.Avalonia/Themes/InnvtSpatialShell.axaml"),
            });
            app.Styles.Add(new StyleInclude(baseUri)
            {
                Source = new Uri("avares://Innvt.Framework.Avalonia/Themes/DisclosureAndNotice.axaml"),
            });
            app.Styles.Add(new StyleInclude(baseUri)
            {
                Source = new Uri("avares://Rashtreeya.UI/Tokens/RashtreeyaStyles.axaml"),
            });
        }
    }

    public bool HandleIncomingDeepLink(string? rawUri)
    {
        if (string.IsNullOrWhiteSpace(rawUri))
            return false;

        if (MobileShellViewModel is null)
        {
            _pendingDeepLinkUri = rawUri.Trim();
            return true;
        }

        if (Dispatcher.UIThread.CheckAccess())
            return MobileShellViewModel.OpenCivicConceptDeepLink(rawUri);

        Dispatcher.UIThread.Post(() => _ = MobileShellViewModel.OpenCivicConceptDeepLink(rawUri), DispatcherPriority.Normal);
        return true;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is ISingleViewApplicationLifetime singleView)
        {
            RashtreeyaShellViewModel vm;
            try
            {
                vm = RashtreeyaShellViewModel.CreateForLiveStartup();
            }
            catch (RashtreeyaVaultMigrationException migEx)
            {
                vm = RashtreeyaShellViewModel.CreateForStartupRecovery(
                    migEx.RecoveryReason,
                    migEx.ToString());
            }
            catch (Exception ex)
            {
                vm = RashtreeyaShellViewModel.CreateForStartupRecovery(
                    InnvtStartupRecoveryReason.ProfileCorruptOrLocked,
                    ex.ToString());
            }

            vm.ShowSimulatedTrafficLights = false;
            MobileShellViewModel = vm;
            singleView.MainView = new MainShellView { DataContext = vm };

            if (this.TryGetFeature<IActivatableLifetime>() is { } activatable)
            {
                activatable.Activated += (_, e) =>
                {
                    if (e is ProtocolActivatedEventArgs protocol && protocol.Uri is not null)
                        _ = HandleIncomingDeepLink(protocol.Uri.AbsoluteUri);
                };
            }

            if (!string.IsNullOrWhiteSpace(_pendingDeepLinkUri))
            {
                var pending = _pendingDeepLinkUri;
                _pendingDeepLinkUri = null;
                _ = vm.OpenCivicConceptDeepLink(pending);
            }
        }
        base.OnFrameworkInitializationCompleted();
    }
}
