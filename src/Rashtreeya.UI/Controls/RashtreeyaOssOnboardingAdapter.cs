// SPDX-License-Identifier: Apache-2.0
// Copyright 2026 Rashtreeya / Innvt contributors.

using Innvt.Framework.Contracts.Avalonia;
using Innvt.Framework.Contracts.Onboarding;
using Rashtreeya.Infrastructure.Onboarding;

namespace Rashtreeya.UI.Controls;

/// <summary>
/// Apache-2.0 onboarding adapter backed by <see cref="InnvtOssOnboardingView"/> so
/// <c>InnvtFrameworkMode=OpenSource</c> builds provide visual-first onboarding, collapsed Terms/Charter,
/// and local/custom backup destination choice with zero proprietary Framework dependencies.
/// </summary>
public static class RashtreeyaOssOnboardingAdapter
{
    public static InnvtOssOnboardingView CreateView(Action<InnvtContractBackupProvider, string>? onCompleted = null)
    {
        var view = new InnvtOssOnboardingView(
            appName: RashtreeyaOnboardingCoordinator.AppDisplayName,
            tagline: RashtreeyaOnboardingCoordinator.WelcomeHeadline,
            fullTermsText: RashtreeyaOnboardingCoordinator.FullAgreementText);

        if (onCompleted is not null)
        {
            view.Completed += (_, provider) => onCompleted(provider, view.CustomFolderPath);
        }

        return view;
    }
}
