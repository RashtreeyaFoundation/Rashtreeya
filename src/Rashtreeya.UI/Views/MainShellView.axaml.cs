// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Innvt.Framework.Abstractions.Onboarding;
using Innvt.Framework.Avalonia.Controls;
using Innvt.Framework.Avalonia.Controls.Onboarding;
using Innvt.Framework.Avalonia.Presentation;
using Rashtreeya.UI.Controls;
using Rashtreeya.UI.ViewModels;

namespace Rashtreeya.UI.Views;

public partial class MainShellView : UserControl
{
    private bool _brandMarkMounted;

    public MainShellView()
    {
        InitializeComponent();
        AttachRashtreeyaBrandMark();

        var drawerAvaMark = InnvtBrandMarks.CreateAvaSereneHoverMonochromeMark(15d);
        drawerAvaMark.Name = "PART_AskAvaDrawerMark";
        drawerAvaMark.Bind(Shape.FillProperty, AskAvaDrawerTitle.GetObservable(TextBlock.ForegroundProperty));
        AskAvaDrawerMarkHost.Content = drawerAvaMark;

        SpatialShell.AttachedToVisualTree += (_, _) => AttachRashtreeyaBrandMark();
        SpatialShell.NavItemSelected += (_, args) =>
        {
            if (DataContext is RashtreeyaShellViewModel vm)
                vm.SelectSection(args.Item.Id);
        };
        SpatialShell.CollectionItemSelected += (_, args) =>
        {
            if (DataContext is RashtreeyaShellViewModel vm)
                vm.SelectWatchlist(args.Item.Id);
        };
        SpatialShell.PropertyChanged += (_, args) =>
        {
            if (args.Property == InnvtSpatialShell.IsCompactLayoutProperty)
                SyncCompactLayoutState();
        };
        SpatialShell.LayoutUpdated += (_, _) =>
        {
            AttachRashtreeyaBrandMark();
            SyncCompactLayoutState();
        };
        SpatialShell.SizeChanged += (_, _) => SyncCompactLayoutState();
        SizeChanged += (_, _) => SyncCompactLayoutState();
        DataContextChanged += (_, _) => SyncCompactLayoutState();

        // Wave 38.1: shared backdrop window drag helper (ignores interactive controls automatically).
        InnvtOverlayDragHelper.AttachBackdropWindowDrag(ModalBackdropScrim);

        // Wave 38: native OS folder picker for Step 2 onboarding Custom Folder browse button.
        OnboardingFlowHost.BrowseFolderCommand = new AsyncRelayCommand(PickOnboardingBackupFolderAsync);

        AddHandler(KeyDownEvent, OnShellKeyDown, RoutingStrategies.Tunnel);
    }

    public InnvtSpatialShell Shell => SpatialShell;
    public InnvtStartupGateOverlayHost StartupGateHost => StartupGateOverlayHost;
    public InnvtStartupRecoveryHost RecoveryHost => StartupRecoveryHost;
    public InnvtOnboardingFlowHost OnboardingHost => OnboardingFlowHost;
    public InnvtWhatsNewDialog WhatsNewDialog => WhatsNewOverlay;
    public VaultSettingsView VaultSettings => VaultSettingsViewHost;
    public InnvtBackupDestinationSettingsView SettingsBackupDestinationView => VaultSettingsViewHost.BackupDestinationView;

    private async Task PickOnboardingBackupFolderAsync()
    {
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null || !storage.CanPickFolder)
            return;

        var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Choose Encrypted Backup Folder",
            AllowMultiple = false,
        });
        var picked = folders.FirstOrDefault()?.TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(picked))
        {
            OnboardingFlowHost.SelectedBackupProvider = InnvtBackupProvider.CustomFolder;
            OnboardingFlowHost.BackupCustomPath = picked;
        }
    }

    private void OnShellKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not RashtreeyaShellViewModel vm)
            return;

        // Mandatory startup recovery or first-run onboarding MUST NOT be bypassed by keyboard shortcuts or Escape.
        if (vm.IsStartupRecoveryActive || (vm.IsOnboardingGateActive && !vm.IsOnboardingReplayMode))
            return;

        if (e.Key == Key.Escape && vm.HasActiveOverlay)
        {
            vm.CloseActiveOverlayCommand.Execute(null);
            e.Handled = true;
            return;
        }

        var primaryMod = e.KeyModifiers.HasFlag(KeyModifiers.Meta) || e.KeyModifiers.HasFlag(KeyModifiers.Control);
        if (!primaryMod)
            return;

        switch (e.Key)
        {
            case Key.K:
                vm.OpenQuickSearchCommand.Execute(null);
                if (vm.IsQuickSearchOpen)
                    QuickSearchTextBox.Focus();
                e.Handled = true;
                break;
            case Key.D1:
                vm.CloseActiveOverlayCommand.Execute(null);
                vm.SelectSection("brief");
                e.Handled = true;
                break;
            case Key.D2:
                vm.CloseActiveOverlayCommand.Execute(null);
                vm.SelectSection("policy");
                e.Handled = true;
                break;
            case Key.D3:
                vm.CloseActiveOverlayCommand.Execute(null);
                vm.SelectSection("lens");
                e.Handled = true;
                break;
            case Key.D4:
                vm.CloseActiveOverlayCommand.Execute(null);
                vm.SelectSection("precedents");
                e.Handled = true;
                break;
            case Key.D5:
                vm.CloseActiveOverlayCommand.Execute(null);
                vm.SelectSection("vault");
                e.Handled = true;
                break;
            case Key.OemComma:
                vm.CloseActiveOverlayCommand.Execute(null);
                vm.SelectSection("settings");
                e.Handled = true;
                break;
            case Key.L when e.KeyModifiers.HasFlag(KeyModifiers.Shift):
                vm.ToggleThemeCommand.Execute(null);
                e.Handled = true;
                break;
        }
    }

    private void OnQuickSearchResultClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: CivicQuickSearchItem item } && DataContext is RashtreeyaShellViewModel vm)
            vm.OpenSearchResult(item);
    }

    private void OnOnboardingLanguageChipClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string code } && DataContext is RashtreeyaShellViewModel vm)
            vm.SelectLanguage(code);
    }

    private void AttachRashtreeyaBrandMark()
    {
        if (_brandMarkMounted)
            return;

        var topBar = SpatialShell.GetLogicalDescendants()
            .OfType<Border>()
            .FirstOrDefault(b => b.Name == "PART_TopBar")
            ?? SpatialShell.GetVisualDescendants()
                .OfType<Border>()
                .FirstOrDefault(b => b.Name == "PART_TopBar");

        var brandBadge = topBar?.GetLogicalDescendants()
            .OfType<Border>()
            .FirstOrDefault(b => b.Width == 24d && b.Height == 24d && b.Child is IconView)
            ?? topBar?.GetVisualDescendants()
                .OfType<Border>()
                .FirstOrDefault(b => b.Width == 24d && b.Height == 24d && b.Child is IconView);

        if (brandBadge is null)
            return;

        brandBadge.Child = new RashtreeyaLogoSlot
        {
            Name = "PART_RashtreeyaTopBarLogo",
            SlotSize = 20d,
            ShowBadgeContainer = false,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _brandMarkMounted = true;
    }

    private void SyncCompactLayoutState()
    {
        var compact = SpatialShell.IsCompactLayout;
        var w = Bounds.Width;
        var h = Bounds.Height;
        var tabletSplit = !compact && w >= 680d && w <= 1040d;
        if (DataContext is RashtreeyaShellViewModel vm)
        {
            if (vm.IsCompactViewport != compact)
                vm.IsCompactViewport = compact;
            if (vm.IsTabletSplitViewport != tabletSplit)
                vm.IsTabletSplitViewport = tabletSplit;
        }

        SpatialShell.Margin = compact ? new Thickness(0) : new Thickness(10);
        SpatialShell.ShellCornerRadius = compact ? new CornerRadius(0) : new CornerRadius(20);
    }
}
