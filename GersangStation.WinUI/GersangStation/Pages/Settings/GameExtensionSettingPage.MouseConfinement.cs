using Core;
using GersangStation.Shared.MouseConfinement;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using System;
using Windows.Foundation;

namespace GersangStation.Main.Setting;

public sealed partial class GameExtensionSettingPage
{
    private bool _confinementOffsetsReady;
    private MouseConfinementOffsets _confinementOffsets;

    private void RestoreConfinementOffsets(MouseConfinementOffsets offsets)
    {
        MouseConfinementOffsets expansion = ReverseOffsetSigns(offsets);
        _confinementOffsetsReady = false;
        LeftConfinementOffsetSlider.Value = expansion.Left;
        TopConfinementOffsetSlider.Value = expansion.Top;
        RightConfinementOffsetSlider.Value = expansion.Right;
        BottomConfinementOffsetSlider.Value = expansion.Bottom;
        _confinementOffsetsReady = true;
        UpdateConfinementOffsetPreview(offsets);
    }

    private void ConfinementOffset_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (!_confinementOffsetsReady)
            return;

        var expansion = new MouseConfinementOffsets(
            (int)LeftConfinementOffsetSlider.Value,
            (int)TopConfinementOffsetSlider.Value,
            (int)RightConfinementOffsetSlider.Value,
            (int)BottomConfinementOffsetSlider.Value);
        MouseConfinementOffsets offsets = ReverseOffsetSigns(expansion);

        try
        {
            AppDataManager.MouseConfinementOffsetPreferences = offsets;
            UpdateConfinementOffsetPreview(offsets);
        }
        catch (Exception ex)
        {
            RestoreConfinementOffsets(AppDataManager.MouseConfinementOffsetPreferences);
            _ = App.ExceptionHandler.ShowRecoverableAsync(ex, "GameExtensionSettingPage.SaveMouseConfinementOffsets");
        }
    }

    private void ConfinementOffsetPreview_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_confinementOffsetsReady)
            DrawConfinementOffsetPreview(_confinementOffsets);
    }

    private void UpdateConfinementOffsetPreview(MouseConfinementOffsets offsets)
    {
        _confinementOffsets = offsets;
        MouseConfinementOffsets expansion = ReverseOffsetSigns(offsets);
        LeftConfinementOffsetLabel.Text = FormatOffset(expansion.Left);
        TopConfinementOffsetLabel.Text = FormatOffset(expansion.Top);
        RightConfinementOffsetLabel.Text = FormatOffset(expansion.Right);
        BottomConfinementOffsetLabel.Text = FormatOffset(expansion.Bottom);
        DrawConfinementOffsetPreview(offsets);
    }

    // The UI represents positive expansion, while the saved settings represent positive inset.
    private static MouseConfinementOffsets ReverseOffsetSigns(MouseConfinementOffsets offsets)
        => new(-offsets.Left, -offsets.Top, -offsets.Right, -offsets.Bottom);

    private static string FormatOffset(int offset) => $"{offset:+0;−0;0}px";

    private void DrawConfinementOffsetPreview(MouseConfinementOffsets offsets)
    {
        double width = ConfinementOffsetPreview.ActualWidth;
        double height = ConfinementOffsetPreview.ActualHeight;
        const double strokePadding = 3;
        double available = Math.Min(width, height) - 2 * strokePadding;
        if (available <= 0)
            return;

        // Exaggerate each pixel equally in both axes so small offsets are visible.
        double scale = available / 66;
        double halfSide = available / 2 - MouseConfinementOffsets.Maximum * scale;
        double centerX = width / 2;
        double centerY = height / 2;
        double left = centerX - halfSide;
        double top = centerY - halfSide;
        double right = centerX + halfSide;
        double bottom = centerY + halfSide;
        double clipLeft = left + offsets.Left * scale;
        double clipTop = top + offsets.Top * scale;
        double clipRight = right - offsets.Right * scale;
        double clipBottom = bottom - offsets.Bottom * scale;
        SetConfinementOutline(ConfinementClientOutline, left, top, right, bottom);
        SetConfinementOutline(ConfinementBoundsOutline, clipLeft, clipTop, clipRight, clipBottom);

        var arrows = new GeometryGroup();
        AddOffsetArrow(arrows, new Point(left, centerY), new Point(clipLeft, centerY), horizontal: true);
        AddOffsetArrow(arrows, new Point(centerX, top), new Point(centerX, clipTop), horizontal: false);
        AddOffsetArrow(arrows, new Point(right, centerY), new Point(clipRight, centerY), horizontal: true);
        AddOffsetArrow(arrows, new Point(centerX, bottom), new Point(centerX, clipBottom), horizontal: false);
        ConfinementOffsetArrows.Data = arrows;
    }

    private static void SetConfinementOutline(Rectangle outline, double left, double top, double right, double bottom)
    {
        Canvas.SetLeft(outline, left);
        Canvas.SetTop(outline, top);
        outline.Width = right - left;
        outline.Height = bottom - top;
    }

    private static void AddOffsetArrow(GeometryGroup arrows, Point start, Point end, bool horizontal)
    {
        double distance = horizontal ? end.X - start.X : end.Y - start.Y;
        if (distance == 0)
            return;

        double headLength = Math.Min(Math.Abs(distance) * 0.4, 5);
        double headHalfWidth = headLength / 2;
        double along = Math.CopySign(headLength, distance);
        arrows.Children.Add(new LineGeometry { StartPoint = start, EndPoint = end });
        AddOffsetArrowHead(arrows, start, along, headHalfWidth, horizontal);
        AddOffsetArrowHead(arrows, end, -along, headHalfWidth, horizontal);
    }

    private static void AddOffsetArrowHead(GeometryGroup arrows, Point tip, double along, double across, bool horizontal)
    {
        Point first = horizontal ? new Point(tip.X + along, tip.Y - across) : new Point(tip.X - across, tip.Y + along);
        Point second = horizontal ? new Point(tip.X + along, tip.Y + across) : new Point(tip.X + across, tip.Y + along);
        arrows.Children.Add(new LineGeometry { StartPoint = first, EndPoint = tip });
        arrows.Children.Add(new LineGeometry { StartPoint = tip, EndPoint = second });
    }
}
