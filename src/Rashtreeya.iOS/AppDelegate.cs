// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using Avalonia;
using Avalonia.iOS;
using Foundation;
using Rashtreeya.UI;

namespace Rashtreeya.iOS;

[Register("AppDelegate")]
public sealed class AppDelegate : AvaloniaAppDelegate<RashtreeyaApp>
{
    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
    {
        SQLitePCL.raw.InstallAndFreezeProvider(new SQLitePCL.SQLite3Provider_internal());
        return base.CustomizeAppBuilder(builder).WithInterFont();
    }
}
