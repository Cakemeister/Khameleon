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

public sealed class UIGameListLayoutItem
{
    public string Name = string.Empty;
    public string Text = string.Empty;
    public KHRect Rect;
    public KHSceneParams SceneParams = new();
    public string FontName = "Segoe UI";
    public float FontSize = 16.0f;
    public TextAlignment Alignment = TextAlignment.Left;
    public bool Bold;
    public bool Italic;
    public KHColor TextColor = KHColor.Gainsboro;
    public KHColor BackgroundColor = KHColor.Transparent;
    public bool DrawBackground;
    public bool HasShadow;
    public int ShadowDirection = 3;
    public int ShadowDepth = 3;
    public bool IsSelected;
    public bool IsSelectObject;
    public bool UseImageIfAvailable;
    public string ResolvedImagePath = string.Empty;
    public UiBlendMode BlendMode = UiBlendMode.Superimpose;
    public UiAspectConstraint AspectConstraint = UiAspectConstraint.None;
    public int PixelAlphaPosition;
    public KHColor TransparentColor = KHColor.Transparent;
    public bool TransparentColorSet;
    public int ItemIndex;
    public int ListOffset;
    public float Opacity = 1.0f;
    public float CenterZ;
    public float AngleXDegrees;
    public float AngleYDegrees;
    public float AngleZDegrees;
    public float Scale = 1.0f;
    public float FontScale = 1.0f;
    public float ProjectionReferenceSize;
    public bool RotateAroundItemCenter;
    public bool DrawOnCylinderSurface;
    public float CylinderSurfaceAngleDegrees;
    public float CylinderAngularSpanDegrees;
    public UIText CreateTextObject()
    {
        UIText textObject = new UIText
        {
            Name = Name,
            Text = Text,
            Rect = Rect,
            FontName = FontName,
            FontSize = FontSize,
            FontStyle = Bold ? TextStyle.Bold : TextStyle.Regular,
            Italic = Italic,
            Alignment = Alignment,
            ForeColor = TextColor,
            BackColor = DrawBackground ? BackgroundColor : null,
            HasShadow = HasShadow,
            ShadowDirection = ShadowDirection,
            ShadowDepth = ShadowDepth,
            ListOffset = ListOffset,
            IsSelectObject = IsSelectObject,
            Selected = IsSelected,
            BlendMode = BlendMode,
            AspectConstraint = AspectConstraint,
            PixelAlphaPosition = PixelAlphaPosition,
            TransparentColor = TransparentColor,
            TransparentColorSet = TransparentColorSet,
            SceneParams = SceneParams.Clone(),
            UseImageIfAvailable = UseImageIfAvailable,
            ResolvedImagePath = ResolvedImagePath
        };

        return textObject;
    }
}


