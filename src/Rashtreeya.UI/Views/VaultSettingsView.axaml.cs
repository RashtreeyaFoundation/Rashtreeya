// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Innvt.Framework.Abstractions.Onboarding;
using Innvt.Framework.Avalonia.Controls;
using Rashtreeya.UI.ViewModels;

namespace Rashtreeya.UI.Views;

public partial class VaultSettingsView : UserControl
{
    public VaultSettingsView()
    {
        InitializeComponent();

        SettingsBackupDestinationView.BrowseFolderRequested += async (_, _) =>
        {
            var picked = await PickBackupFolderAsync();
            if (!string.IsNullOrWhiteSpace(picked))
            {
                SettingsBackupDestinationView.PendingProvider = InnvtBackupProvider.CustomFolder;
                SettingsBackupDestinationView.PendingCustomFolderPath = picked;
            }
        };

        SettingsBackupDestinationView.DestinationChangeRequested += async (_, args) =>
        {
            if (DataContext is RashtreeyaShellViewModel vm)
            {
                _ = await vm.ExecuteLiveBackupMigrationAsync(SettingsBackupDestinationView, args);
            }
        };

        SettingsBackupDestinationView.PropertyChanged += (_, change) =>
        {
            if (change.Property == InnvtBackupDestinationSettingsView.StatusResultProperty
                && DataContext is RashtreeyaShellViewModel vm
                && SettingsBackupDestinationView.StatusResult is { } status)
            {
                vm.SyncAfterMigrationOutcome(status);
            }
        };
    }

    public InnvtBackupDestinationSettingsView BackupDestinationView => SettingsBackupDestinationView;

    private async Task<string?> PickBackupFolderAsync()
    {
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null || !storage.CanPickFolder)
            return null;

        var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Choose Encrypted Backup Folder",
            AllowMultiple = false,
        });
        return folders.FirstOrDefault()?.TryGetLocalPath();
    }

    private void OnCountryPackClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string packId } && DataContext is RashtreeyaShellViewModel vm)
            vm.SelectCountryPack(packId);
    }
}
