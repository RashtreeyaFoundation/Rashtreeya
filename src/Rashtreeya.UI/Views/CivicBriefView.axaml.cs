// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Rashtreeya.UI.ViewModels;

namespace Rashtreeya.UI.Views;

public partial class CivicBriefView : UserControl
{
    public CivicBriefView()
    {
        InitializeComponent();
    }

    private void OnBriefCardClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string briefId } && DataContext is RashtreeyaShellViewModel vm)
            vm.OpenBrief(briefId);
    }
}
