// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Avalonia;
using Avalonia.Android;
using Rashtreeya.UI;

namespace Rashtreeya.Android;

[Activity(
    Label = "Rashtreeya",
    Theme = "@android:style/Theme.Material.NoActionBar",
    MainLauncher = true,
    Exported = true,
    LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
[IntentFilter(
    [Intent.ActionView],
    Categories = [Intent.CategoryDefault, Intent.CategoryBrowsable],
    DataScheme = "rashtreeya",
    DataHost = "concept")]
public sealed class MainActivity : AvaloniaMainActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        DispatchDeepLink(Intent);
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        DispatchDeepLink(intent);
    }

    private static void DispatchDeepLink(Intent? intent)
    {
        var rawUri = intent?.DataString;
        if (!string.IsNullOrWhiteSpace(rawUri) && Avalonia.Application.Current is RashtreeyaApp app)
        {
            _ = app.HandleIncomingDeepLink(rawUri);
        }
    }
}
