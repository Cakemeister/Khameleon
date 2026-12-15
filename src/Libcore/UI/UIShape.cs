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
using Khameleon.LibCore.Images;
using Khameleon.LibCore.Input;

namespace Khameleon.LibCore.UI;

public class UIShape : UIObject
{
    public static readonly string[] BuiltInSubtypes =
    [
        "Rectangle",
        "RoundRect",
        "Circle",
        "Ellipse",
        "Triangle",
        "Line",
        "Arc",
        "Pie",
        "Sphere",
        "Cylinder",
        "Cone",
        "Cube",
        "Cuboid",
        "Box",
        "Rectangle3D",
        "Teapot",
        "Model"
    ];

    public static bool IsProjectedBoxSubtype(string subtype)
    {
        string normalized = NormalizeSubtype(subtype);
        return normalized is "cube" or "rectangle3d" or "rect3d" or "box" or "cuboid";
    }

    public static string NormalizeSubtype(string value)
        => new string(value.Where(static ch => !char.IsWhiteSpace(ch) && ch != '_').ToArray()).ToLowerInvariant();

    private string _lastTextureResolutionKey = string.Empty;

    public string Subtype = string.Empty;
    public bool IsWireframe;
    public TextureAsset TextureAsset = new();
    public ModelAsset ModelAsset = new();
    public KHColor FillColor = KHColor.Transparent;
    public float Opacity = 1f;
    public float StartAngle;
    public float SweepAngle = 90f;
    public float StrokeWidth = 1f;
    public int CylinderCapSegments;
    public float CylinderCapSegmentAngle = 10.0f;
    public float CylinderRotationStep;
    public KHColor CylinderCapSegmentColor = KHColor.FromArgb(155, 54, 30, 14);
    public KHColor CylinderCapAlternateSegmentColor = KHColor.FromArgb(155, 118, 72, 28);
    public UIShape CreateRuntimeClone(
        UiAssetResolutionContext context,
        Skin templateSkin,
        EventCode activeAnimationEventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        TimeSpan triggeredAnimationStepDurationOverride)
    {
        UpdateRuntimeState(context);

        UIShape shape = new UIShape
        {
            Subtype = Subtype,
            IsWireframe = IsWireframe,
            FillColor = FillColor,
            Opacity = Opacity,
            StartAngle = StartAngle,
            SweepAngle = SweepAngle,
            StrokeWidth = StrokeWidth,
            CylinderCapSegments = CylinderCapSegments,
            CylinderCapSegmentAngle = CylinderCapSegmentAngle,
            CylinderRotationStep = CylinderRotationStep,
            CylinderCapSegmentColor = CylinderCapSegmentColor,
            CylinderCapAlternateSegmentColor = CylinderCapAlternateSegmentColor,
            TextureAsset = TextureAsset.Clone(),
            ModelAsset = ModelAsset.Clone()
        };

        shape.CopySharedPropertiesFrom(this);
        shape.ApplyCylinderRotationStep(context);
        shape.ApplyRuntimeAnimations(this, templateSkin, activeAnimationEventCode, activeAnimationStartedTicks, frameTicks, triggeredAnimationStepDurationOverride);
        return shape;
    }

    private void ApplyCylinderRotationStep(UiAssetResolutionContext context)
    {
        if (Math.Abs(CylinderRotationStep) <= float.Epsilon || context.Games.Items.Count == 0)
        {
            return;
        }

        string selectedGameName = context.CurrentGame?.GameName ?? context.SelectedRomName;
        int selectedIndex = context.Games.Items.FindIndex(
            item => string.Equals(item.GameName, selectedGameName, StringComparison.OrdinalIgnoreCase));
        if (selectedIndex >= 0)
        {
            SceneParams.AngleX -= selectedIndex * CylinderRotationStep;
        }
    }

    public void UpdateRuntimeState(UiAssetResolutionContext context)
    {
        if (TextureAsset.ContentKind is TextureContentKind.Image or TextureContentKind.Movie or TextureContentKind.Svg)
        {
            RefreshTextureAsset(context);
        }
    }

    public void RefreshTextureAsset(UiAssetResolutionContext context)
    {
        string resolutionKey = BuildTextureResolutionKey(context);
        bool shouldRefresh = Dirty ||
            !string.Equals(_lastTextureResolutionKey, resolutionKey, StringComparison.Ordinal);
        if (!shouldRefresh)
        {
            return;
        }

        ResolveTextureAssetPath(context);
        _lastTextureResolutionKey = resolutionKey;
    }

    public string? ResolveTextureAssetPath(UiAssetResolutionContext context)
    {
        string? resolvedPath = UiAssetResolver.ResolveShapeTexturePath(this, context);
        TextureAsset.ResolvedFileName = resolvedPath ?? string.Empty;
        Dirty = false;
        return resolvedPath;
    }

    public string? ResolveModelAssetPath(UiAssetResolutionContext context)
    {
        string? resolvedPath = UiAssetResolver.ResolveShapeModelPath(this, context);
        ModelAsset.ResolvedFileName = resolvedPath ?? string.Empty;
        Dirty = false;
        return resolvedPath;
    }

    private string BuildTextureResolutionKey(UiAssetResolutionContext context)
    {
        string resolvedRomName = UiAssetResolver.ResolveSelectedRomName(this, context);
        return string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{TextureAsset.ContentKind}|{TextureAsset.SourceKind}|{TextureAsset.SourceToken}|{context.CurrentEmulatorFileName}|{context.CurrentCategoryFileName}|{resolvedRomName}|{context.UseSnapForMovie}|{TextureAsset.FixedFileName}|{FixedFileName}");
    }
}


