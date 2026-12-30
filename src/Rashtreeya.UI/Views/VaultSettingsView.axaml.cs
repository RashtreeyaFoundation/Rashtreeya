// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Rashtreeya.UI.ViewModels;

namespace Rashtreeya.UI.Views;

public partial class VaultSettingsView : UserControl
{
    public VaultSettingsView()
    {
        InitializeComponent();
    }

    private void OnCountryPackClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string packId } && DataContext is RashtreeyaShellViewModel vm)
            vm.SelectCountryPack(packId);
    }
}
