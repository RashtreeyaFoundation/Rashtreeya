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
        InnvtWindowChrome.ApplyForMaterial(this, isSolid: false);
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
