// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using Innvt.Framework.Abstractions.Presentation;
using Innvt.Framework.Core.Presentation;

namespace Rashtreeya.UI.Tokens;

/// <summary>
/// Canonical Indian Tricolour Civic Glassmorphism token registry and Figma bridge
/// linking Rashtreeya's Figma file (K3eKFABfSvpKiOOY2hy8pc) to Innvt Framework's
/// <c>brands.rashtreeya</c> overlay in <c>design/tokens.json</c> and <c>RashtreeyaBrandTokens.axaml</c>.
/// </summary>
public static class RashtreeyaDesignTokenBridge
{
    public const string ProductName = "Rashtreeya";
    public const string ApplicationId = "com.rashtreeya.app";
    public const string SnapName = "rashtreeya";
    public const string FigmaFileKey = "K3eKFABfSvpKiOOY2hy8pc";
    public const string FigmaSemanticCollectionId = "VariableCollectionId:2:9";

    // Locked Indian Tricolour Civic Glassmorphism Palette (2026-12-28)
    public const string DarkSaffronHex = "#FF9933";
    public const string DarkSaffronHighlightHex = "#FFB366";
    public const string DarkOnAccentHex = "#140B02";
    public const string DarkAshokaNavyHex = "#4F74D6";
    public const string DarkAshokaNavyTextHex = "#7B9CF0";
    public const string DarkForestGreenHex = "#22A855";
    public const string DarkCanvasHex = "#080B14";

    public const string LightSaffronHex = "#C85A00";
    public const string LightSaffronHoverAndTextHex = "#A84900";
    public const string LightOnAccentHex = "#FFFFFF";
    public const string LightAshokaNavyHex = "#132B75";
    public const string LightForestGreenHex = "#138808";
    public const string LightCanvasHex = "#F8FAFC";

    /// <summary>
    /// Evaluates WCAG AA+ brand contrast using the locked Dark Saffron (#FF9933 / #140B02, 9.14:1 AAA)
    /// and Light WCAG-AA Small-Text/Hover Saffron (#A84900 / #FFFFFF, 5.80:1 AA) companion ink.
    /// </summary>
    public static DesignBrandOverlayProfile CreateWcagTextBrandOverlayProfile() => new(
        SchemaVersion: 1,
        PaletteMode: DesignTokenBrandOverlayEvaluator.BrandOverlayModeV1,
        Accent: new DesignBrandColorPair(LightSaffronHoverAndTextHex, DarkSaffronHex),
        OnAccent: new DesignBrandColorPair(LightOnAccentHex, DarkOnAccentHex),
        Name: ProductName,
        Description: "Rashtreeya Indian Tricolour Civic Glassmorphism: Deep Civic Saffron + Ashoka Chakra Navy + India Forest Green.");

    public static DesignBrandOverlayEvaluationResult EvaluateWcagTextOverlay() =>
        DesignTokenBrandOverlayEvaluator.EvaluateBrandOverlay(CreateWcagTextBrandOverlayProfile());

    public static DesignFigmaBridgeValidationResult ValidateFigmaBridge(
        IReadOnlySet<string> canonicalColorRoles,
        string expectedTokenSourceSha256)
    {
        var entries = new DesignFigmaVariableBridgeEntry[]
        {
            new("Accent", FigmaSemanticCollectionId, $"{FigmaFileKey}:brand/saffron:light", "Light", expectedTokenSourceSha256, DesignFeatureReviewTag.Pending),
            new("Accent", FigmaSemanticCollectionId, $"{FigmaFileKey}:brand/saffron:dark", "Dark", expectedTokenSourceSha256, DesignFeatureReviewTag.Pending),
            new("OnAccent", FigmaSemanticCollectionId, $"{FigmaFileKey}:brand/on-accent:light", "Light", expectedTokenSourceSha256, DesignFeatureReviewTag.Pending),
            new("OnAccent", FigmaSemanticCollectionId, $"{FigmaFileKey}:brand/on-accent:dark", "Dark", expectedTokenSourceSha256, DesignFeatureReviewTag.Pending),
        };
        return DesignTokenBrandOverlayEvaluator.ValidateFigmaVariableBridge(entries, canonicalColorRoles, expectedTokenSourceSha256);
    }
}
