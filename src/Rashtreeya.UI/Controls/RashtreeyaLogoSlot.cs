// SPDX-License-Identifier: MIT
// Copyright 2026 Rashtreeya / Innvt contributors.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;

namespace Rashtreeya.UI.Controls;

/// <summary>
/// Reusable 24x24 (r=8) Civic Aperture Logo Slot mirroring Figma master component 3:2.
/// Enables a single atomic asset swap once Human delivers final custom Logo/Rashtreeya.svg.
/// </summary>
public sealed class RashtreeyaLogoSlot : ContentControl
{
    public static readonly StyledProperty<double> SlotSizeProperty =
        AvaloniaProperty.Register<RashtreeyaLogoSlot, double>(nameof(SlotSize), 24d);

    public static readonly StyledProperty<bool> ShowBadgeContainerProperty =
        AvaloniaProperty.Register<RashtreeyaLogoSlot, bool>(nameof(ShowBadgeContainer), true);

    public double SlotSize
    {
        get => GetValue(SlotSizeProperty);
        set => SetValue(SlotSizeProperty, value);
    }

    public bool ShowBadgeContainer
    {
        get => GetValue(ShowBadgeContainerProperty);
        set => SetValue(ShowBadgeContainerProperty, value);
    }

    public RashtreeyaLogoSlot()
    {
        RebuildVisual();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SlotSizeProperty || change.Property == ShowBadgeContainerProperty)
            RebuildVisual();
    }

    private void RebuildVisual()
    {
        var iconDim = ShowBadgeContainer ? Math.Max(14d, SlotSize - 8d) : SlotSize;
        var canvas = new Canvas
        {
            Width = 24,
            Height = 24,
        };

        var outerRing = new Ellipse
        {
            Width = 17,
            Height = 17,
            StrokeThickness = 1.8,
        };
        Canvas.SetLeft(outerRing, 3.5);
        Canvas.SetTop(outerRing, 3.5);
        outerRing.Bind(Shape.StrokeProperty, this.GetResourceObservable("InnvtAccentBrush"));

        var centerChakra = new Ellipse
        {
            Width = 5.6,
            Height = 5.6,
        };
        Canvas.SetLeft(centerChakra, 9.2);
        Canvas.SetTop(centerChakra, 9.2);
        centerChakra.Bind(Shape.FillProperty, this.GetResourceObservable("InnvtBrandInstitutionalBrush"));

        var spokeTop = new Line { StartPoint = new Point(12, 3.5), EndPoint = new Point(12, 7.2), StrokeThickness = 1.5, StrokeLineCap = PenLineCap.Round };
        spokeTop.Bind(Shape.StrokeProperty, this.GetResourceObservable("InnvtTextBrush"));

        var spokeBottom = new Line { StartPoint = new Point(12, 16.8), EndPoint = new Point(12, 20.5), StrokeThickness = 1.5, StrokeLineCap = PenLineCap.Round };
        spokeBottom.Bind(Shape.StrokeProperty, this.GetResourceObservable("InnvtBrandVerifiedBrush"));

        var spokeLeft = new Line { StartPoint = new Point(3.5, 12), EndPoint = new Point(7.2, 12), StrokeThickness = 1.5, StrokeLineCap = PenLineCap.Round };
        spokeLeft.Bind(Shape.StrokeProperty, this.GetResourceObservable("InnvtAccentBrush"));

        var spokeRight = new Line { StartPoint = new Point(16.8, 12), EndPoint = new Point(20.5, 12), StrokeThickness = 1.5, StrokeLineCap = PenLineCap.Round };
        spokeRight.Bind(Shape.StrokeProperty, this.GetResourceObservable("InnvtBrandVerifiedBrush"));

        canvas.Children.Add(outerRing);
        canvas.Children.Add(centerChakra);
        canvas.Children.Add(spokeTop);
        canvas.Children.Add(spokeBottom);
        canvas.Children.Add(spokeLeft);
        canvas.Children.Add(spokeRight);

        var viewbox = new Viewbox
        {
            Width = iconDim,
            Height = iconDim,
            Child = canvas,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };

        if (!ShowBadgeContainer)
        {
            Content = viewbox;
            return;
        }

        var badge = new Border
        {
            Width = SlotSize,
            Height = SlotSize,
            CornerRadius = new CornerRadius(Math.Min(10d, SlotSize / 3d)),
            BorderThickness = new Thickness(1),
            Child = viewbox,
        };
        badge.Bind(Border.BackgroundProperty, this.GetResourceObservable("InnvtAccentSoftBrush"));
        badge.Bind(Border.BorderBrushProperty, this.GetResourceObservable("InnvtAccentBorderBrush"));
        Content = badge;
    }
}
