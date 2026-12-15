/* -------------------------------------------------------------------------
*    __  __  _                                   _
*   | | / / | |__     ___    ________      __   | |    __     __     _____
*   |  / /  |  _  \  /   \  /  _   _ \   /`__'\ | |  /`__'\  /   \  |  _  |
*   |  \ \  | | | | |  O  | | | | | | | |  ___/ | | |  ___/ |  O  | | | | |
*   |_| \_\ |_| |_|  \_/|_| |_| |_| |_|  \___\  |_|  \___\   \___/  |_| |_|
*
*
*   Khameleon (c) 2006-2026  - Universal Arcade Cabinet Front End
*
*   Written by Cakemeister: cakemeister1467@gmail.com
*
*   Licensed under the GNU General Public License, version 3 or
*   (at your option) any later version.
*
*   See README.md and LICENSE for more information
*
* --------------------------------------------------------------------------
*/
using Avalonia.Controls;
using Avalonia.Media;
using Khameleon.LibCore.Primitives;
using Khameleon.LibCore.UI;

namespace Konfig;

internal static class SkinEditorGameListPreview
{
    public static void AddEntrySlots(Canvas canvas, UIGameList source, SkinEditorCanvasTransform transform)
    {
        foreach (UIGameListLayoutItem item in BuildEntrySlots(source))
        {
            KHRect slotBounds = ScaleFromCenter(item.Rect, item.Scale);
            Border slot = new()
            {
                Width = Math.Max(2.0, transform.ToCanvasX(slotBounds.Width)),
                Height = Math.Max(2.0, transform.ToCanvasY(slotBounds.Height)),
                Background = item.IsSelected
                    ? new SolidColorBrush(Color.FromArgb(42, 30, 144, 255))
                    : new SolidColorBrush(Color.FromArgb(20, 255, 255, 255)),
                BorderBrush = item.IsSelected
                    ? new SolidColorBrush(Color.FromArgb(150, 0, 191, 255))
                    : new SolidColorBrush(Color.FromArgb(92, 211, 211, 211)),
                BorderThickness = new Avalonia.Thickness(item.IsSelected ? 2 : 1),
                IsHitTestVisible = false,
                Opacity = Math.Clamp(item.Opacity * 0.55f, 0.20f, 0.55f)
            };
            Canvas.SetLeft(slot, transform.ToCanvasX(slotBounds.X));
            Canvas.SetTop(slot, transform.ToCanvasY(slotBounds.Y));
            canvas.Children.Add(slot);
        }
    }

    private static IReadOnlyList<UIGameListLayoutItem> BuildEntrySlots(UIGameList source)
    {
        int topCount = Math.Max(1, source.TopCount > 0 ? source.TopCount : source.VisibleItemCount / 2);
        int bottomCount = Math.Max(1, source.BottomCount > 0 ? source.BottomCount : source.VisibleItemCount / 2);
        UIGameList preview = new()
        {
            VerticalOrientation = source.VerticalOrientation,
            WrapAround = false,
            FollowCylinderCurvature = source.FollowCylinderCurvature,
            CylinderSurfaceInset = source.CylinderSurfaceInset,
            CylinderDepthDiameter = source.CylinderDepthDiameter,
            VisibleItemCount = Math.Max(1, source.VisibleItemCount),
            TopCount = topCount,
            BottomCount = bottomCount,
            TopSpacing = source.TopSpacing,
            CenterSpacing = source.CenterSpacing,
            BottomSpacing = source.BottomSpacing,
            TopAngleSpacing = source.TopAngleSpacing,
            CenterAngleSpacing = source.CenterAngleSpacing,
            BottomAngleSpacing = source.BottomAngleSpacing,
            TopFontSize = source.TopFontSize,
            CenterFontSize = source.CenterFontSize,
            BottomFontSize = source.BottomFontSize,
            CenterSizeMultiplier = source.CenterSizeMultiplier
        };

        for (int index = 0; index < topCount + bottomCount + 1; index++)
        {
            preview.Items.Add($"Entry {index + 1}");
        }

        preview.SelectedIndex = topCount;
        return preview.BuildLayoutItems(source.Rect);
    }

    private static KHRect ScaleFromCenter(KHRect bounds, float scale)
    {
        float width = bounds.Width * Math.Max(0.01f, scale);
        float height = bounds.Height * Math.Max(0.01f, scale);
        return new KHRect(
            bounds.X + ((bounds.Width - width) / 2.0f),
            bounds.Y + ((bounds.Height - height) / 2.0f),
            width,
            height);
    }
}
