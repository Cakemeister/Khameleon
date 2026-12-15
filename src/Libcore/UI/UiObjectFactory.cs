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
using Khameleon.LibCore.Primitives;
using Khameleon.LibCore.Scene;

namespace Khameleon.LibCore.UI;

public static class UiObjectFactory
{
    public static UIPanel CreatePanel(
        string name,
        KHRect rect,
        KHColor backgroundColor,
        KHColor borderColor,
        float z)
        => new()
        {
            Name = name,
            Rect = rect,
            SceneParams = CreateSceneParams(rect, z),
            BackgroundColor = backgroundColor,
            BorderColor = borderColor,
            BlendMode = UiBlendMode.SourceAlpha
        };

    public static UIText CreateText(
        string name,
        string text,
        KHRect rect,
        float fontSize,
        TextAlignment alignment,
        KHColor color,
        float z)
        => new()
        {
            Name = name,
            Text = text,
            Rect = rect,
            SceneParams = CreateSceneParams(rect, z),
            FontName = "Segoe UI",
            FontSize = fontSize,
            Alignment = alignment,
            ForeColor = color,
            BlendMode = UiBlendMode.SourceAlpha
        };

    public static UIButton CreateButton(
        string name,
        string text,
        string action,
        KHRect rect,
        float fontSize,
        KHColor color,
        KHColor backgroundColor,
        KHColor pressedBackgroundColor,
        KHColor borderColor,
        float z)
        => new()
        {
            Name = name,
            Text = text,
            Action = action,
            Rect = rect,
            SceneParams = CreateSceneParams(rect, z),
            FontName = "Segoe UI",
            FontSize = fontSize,
            ForeColor = color,
            BackgroundColor = backgroundColor,
            PressedBackgroundColor = pressedBackgroundColor,
            BorderColor = borderColor,
            BlendMode = UiBlendMode.SourceAlpha
        };

    public static UIButton CreateButtonFromTemplate(
        UIButton template,
        string name,
        string text,
        string action,
        KHRect rect)
    {
        UIButton button = new UIButton
        {
            Text = text,
            Action = action,
            FontName = template.FontName,
            FontSize = template.FontSize,
            ForeColor = template.ForeColor,
            BackgroundColor = template.BackgroundColor,
            PressedBackgroundColor = template.PressedBackgroundColor,
            BorderColor = template.BorderColor,
            Pressed = template.Pressed
        };

        button.CopySharedPropertiesFrom(template);
        button.Name = name;
        button.Text = text;
        button.Action = action;
        button.Rect = rect;
        button.SceneParams.CenterX = rect.X + (rect.Width / 2.0f);
        button.SceneParams.CenterY = rect.Y + (rect.Height / 2.0f);
        button.SceneParams.SizeX = rect.Width;
        button.SceneParams.SizeY = rect.Height;
        button.Visible = true;
        return button;
    }

    public static KHSceneParams CreateSceneParams(KHRect rect, float z)
        => new()
        {
            CenterX = rect.X + (rect.Width / 2.0f),
            CenterY = rect.Y + (rect.Height / 2.0f),
            CenterZ = z,
            SizeX = rect.Width,
            SizeY = rect.Height,
            SizeZ = 0,
            Opacity = 1.0f
        };
}
