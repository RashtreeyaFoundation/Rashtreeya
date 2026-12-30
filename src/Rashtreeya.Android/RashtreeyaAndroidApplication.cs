// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using Android.App;
using Android.Runtime;
using Avalonia;
using Avalonia.Android;
using Rashtreeya.Infrastructure.Storage;
using Rashtreeya.UI;

namespace Rashtreeya.Android;

[Application]
public sealed class RashtreeyaAndroidApplication : AvaloniaAndroidApplication<RashtreeyaApp>
{
    public RashtreeyaAndroidApplication(nint javaReference, JniHandleOwnership transfer)
        : base(javaReference, transfer)
    {
    }

    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
    {
        RashtreeyaSqlCipherRuntime.EnsureInitialized();
        return base.CustomizeAppBuilder(builder).WithInterFont();
    }
}
