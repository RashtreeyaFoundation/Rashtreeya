// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using Avalonia.Controls;
using Innvt.Framework.Avalonia.Presentation;
using Rashtreeya.UI.ViewModels;

namespace Rashtreeya.Desktop;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        InnvtWindowChrome.ApplyDesktopWindowDefaults(
            this,
            defaultWidth: 1280d,
            defaultHeight: 800d,
            minWidth: InnvtWindowChrome.DefaultTilingSafeMinWidth,
            minHeight: InnvtWindowChrome.DefaultTilingSafeMinHeight,
            allowTransparency: true);
    }

    public MainWindow(RashtreeyaShellViewModel viewModel) : this()
    {
        DataContext = viewModel;
        viewModel.ShowSimulatedTrafficLights = false;
        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(RashtreeyaShellViewModel.IsSolidGlass))
                InnvtWindowChrome.ApplyForMaterial(this, isSolid: viewModel.IsSolidGlass);
        };
    }
}
