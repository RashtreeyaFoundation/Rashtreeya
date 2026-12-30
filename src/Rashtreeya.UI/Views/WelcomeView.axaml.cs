// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Rashtreeya.UI.ViewModels;

namespace Rashtreeya.UI.Views;

public partial class WelcomeView : UserControl
{
    public WelcomeView()
    {
        InitializeComponent();
    }

    private void OnLanguageChipClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string code } && DataContext is RashtreeyaShellViewModel vm)
            vm.SelectLanguage(code);
    }
}
