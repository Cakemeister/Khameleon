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
using Khameleon.LibCore.Games;
using Khameleon.LibCore.Input;
using Khameleon.LibCore.Scene;
using Khameleon.LibCore.Images;

namespace Khameleon.LibCore.UI;

public sealed class UIGameList : UIObject
{
    private const int MaxItemImagePathCacheEntries = 2048;
    private static readonly object ItemImagePathCacheSync = new();
    private static readonly Dictionary<string, string> ItemImagePathCache = new(StringComparer.OrdinalIgnoreCase);

    public string Title = string.Empty;
    public SceneListKind ListKind = SceneListKind.Games;
    public List<string> Items = [];
    public int SelectedIndex;
    public int VisibleItemCount = 10;
    public bool VerticalOrientation = true;
    public bool Animated;
    public bool UseImageIfAvailable;
    public string TextureSubtype = string.Empty;
    public bool WrapAround = true;
    // When UseImageIfAvailable is set and an entry has no image, draw its name as text (the long-standing
    // behaviour) or, when false, leave the slot empty -- e.g. a cabinet-image list that should show nothing
    // for a game without cabinet art rather than a stray title beside the real text list.
    public bool ShowTextWhenImageMissing = true;
    public bool FollowCylinderCurvature;
    public float CylinderSurfaceInset;
    public float CylinderDepthDiameter;
    public int TopCount = 4;
    public int BottomCount = 4;
    public Vector3 TopSpacing;
    public Vector3 CenterSpacing;
    public Vector3 BottomSpacing;
    public Vector3 TopAngleSpacing;
    public Vector3 CenterAngleSpacing;
    public Vector3 BottomAngleSpacing;
    public string FontName = "Segoe UI";
    public float FontSize = 16;
    public TextAlignment Alignment = TextAlignment.Left;
    public KHColor ForeColor = KHColor.Gainsboro;
    public string TopFontName = "Segoe UI";
    public float TopFontSize = 16;
    public bool TopBold;
    public bool TopItalic;
    public bool TopDrawBackground;
    public KHColor TopColor = KHColor.Gainsboro;
    public KHColor TopBackgroundColor = KHColor.Transparent;
    public bool TopHasShadow;
    public int TopShadowDepth = 3;
    public int TopShadowDirection = 3;
    public string CenterFontName = "Segoe UI";
    public float CenterFontSize = 16;
    public bool CenterBold = true;
    public bool CenterItalic;
    public bool CenterDrawBackground;
    public KHColor HighlightColor = KHColor.White;
    public KHColor CenterBackgroundColor = KHColor.Transparent;
    public bool CenterHasShadow;
    public int CenterShadowDepth = 3;
    public int CenterShadowDirection = 3;
    public string BottomFontName = "Segoe UI";
    public float BottomFontSize = 16;
    public bool BottomBold;
    public bool BottomItalic;
    public bool BottomDrawBackground;
    public KHColor BottomColor = KHColor.Gainsboro;
    public KHColor BottomBackgroundColor = KHColor.Transparent;
    public bool BottomHasShadow;
    public int BottomShadowDepth = 3;
    public int BottomShadowDirection = 3;
    public KHColor AccentColor = KHColor.FromArgb(191, 87, 0);
    public KHColor PanelColor = KHColor.Transparent;
    public float CenterSizeMultiplier = 1.0f;
    public TimeSpan TriggeredAnimationDurationOverride = TimeSpan.Zero;
    public bool AllowGenericItemNavigation;
    public readonly List<string> ItemImagePaths = [];
    public readonly List<KHColor?> ItemTextColors = [];

    public UIGameList CreateRuntimeClone(
        GameList source,
        string? selectedName,
        UiAssetResolutionContext assetResolutionContext,
        Skin templateSkin,
        bool allowGenericItemNavigation,
        EventCode activeAnimationEventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        TimeSpan triggeredAnimationStepDurationOverride)
    {
        UIGameList list = new UIGameList
        {
            Title = string.IsNullOrWhiteSpace(Title) ? ListKind.ToString() : Title,
            ListKind = ListKind,
            FontName = FontName,
            FontSize = FontSize,
            Alignment = Alignment,
            ForeColor = ForeColor,
            TopFontName = TopFontName,
            TopFontSize = TopFontSize,
            TopColor = TopColor,
            CenterFontName = CenterFontName,
            CenterFontSize = CenterFontSize,
            HighlightColor = HighlightColor,
            BottomFontName = BottomFontName,
            BottomFontSize = BottomFontSize,
            BottomColor = BottomColor,
            AccentColor = AccentColor,
            PanelColor = PanelColor,
            CenterSizeMultiplier = CenterSizeMultiplier,
            Animated = Animated,
            UseImageIfAvailable = UseImageIfAvailable,
            TextureSubtype = TextureSubtype,
            WrapAround = source.WrapAround && WrapAround,
            ShowTextWhenImageMissing = ShowTextWhenImageMissing,
            FollowCylinderCurvature = FollowCylinderCurvature,
            CylinderSurfaceInset = CylinderSurfaceInset,
            CylinderDepthDiameter = CylinderDepthDiameter,
            VerticalOrientation = VerticalOrientation,
            TopCount = TopCount,
            BottomCount = BottomCount,
            TopSpacing = TopSpacing,
            CenterSpacing = CenterSpacing,
            BottomSpacing = BottomSpacing,
            TopAngleSpacing = TopAngleSpacing,
            CenterAngleSpacing = CenterAngleSpacing,
            BottomAngleSpacing = BottomAngleSpacing,
            IsSelectObject = IsSelectObject,
            VisibleItemCount = Math.Max(1, VisibleItemCount),
            TopBold = TopBold,
            TopItalic = TopItalic,
            TopDrawBackground = TopDrawBackground,
            TopBackgroundColor = TopBackgroundColor,
            TopHasShadow = TopHasShadow,
            TopShadowDepth = TopShadowDepth,
            TopShadowDirection = TopShadowDirection,
            CenterBold = CenterBold,
            CenterItalic = CenterItalic,
            CenterDrawBackground = CenterDrawBackground,
            CenterBackgroundColor = CenterBackgroundColor,
            CenterHasShadow = CenterHasShadow,
            CenterShadowDepth = CenterShadowDepth,
            CenterShadowDirection = CenterShadowDirection,
            BottomBold = BottomBold,
            BottomItalic = BottomItalic,
            BottomDrawBackground = BottomDrawBackground,
            BottomBackgroundColor = BottomBackgroundColor,
            BottomHasShadow = BottomHasShadow,
            BottomShadowDepth = BottomShadowDepth,
            BottomShadowDirection = BottomShadowDirection,
            TriggeredAnimationDurationOverride = triggeredAnimationStepDurationOverride,
            AllowGenericItemNavigation = allowGenericItemNavigation
        };

        list.CopySharedPropertiesFrom(this);
        foreach (GameEntry sourceEntry in source.Items)
        {
            string itemText = string.IsNullOrWhiteSpace(sourceEntry.Description)
                ? sourceEntry.GameName
                : sourceEntry.Description;
            list.Items.Add(itemText);
            list.ItemImagePaths.Add(string.Empty);
            list.ItemTextColors.Add(ResolveGameItemTextColor(sourceEntry));
        }

        list.SelectedIndex = FindSelectedIndex(source, selectedName);
        list.ResolveVisibleItemImagePaths(source, assetResolutionContext);
        if (list.IsSelectObject)
        {
            list.Title = GetPanelTitle(list.Title, true);
        }

        list.ApplyRuntimeAnimations(this, templateSkin, activeAnimationEventCode, activeAnimationStartedTicks, frameTicks, triggeredAnimationStepDurationOverride);
        return list;
    }

    public IReadOnlyList<UIGameListLayoutItem> BuildLayoutItems(KHRect bounds)
    {
        return BuildLayoutItems(bounds, EventCode.Unknown, 0L, 0L);
    }

    public IReadOnlyList<UIGameListLayoutItem> BuildLayoutItems(
        KHRect bounds,
        EventCode activeAnimationEventCode,
        long activeAnimationStartedTicks,
        long frameTicks)
    {
        List<UIGameListLayoutItem> layoutItems = new List<UIGameListLayoutItem>();
        if (Items.Count == 0)
        {
            return layoutItems;
        }

        int selectedIndex = Math.Clamp(SelectedIndex, 0, Math.Max(0, Items.Count - 1));
        int maxTopOffset = Math.Max(1, TopCount > 0 ? TopCount : VisibleItemCount / 2);
        int maxBottomOffset = Math.Max(1, BottomCount > 0 ? BottomCount : VisibleItemCount / 2);

        if (VerticalOrientation)
        {
            BuildVerticalLayoutItems(layoutItems, bounds, selectedIndex, maxTopOffset, maxBottomOffset);
        }
        else
        {
            BuildHorizontalLayoutItems(layoutItems, bounds, selectedIndex, maxTopOffset, maxBottomOffset);
        }

        ApplyAnimatedMovement(layoutItems, bounds, activeAnimationEventCode, activeAnimationStartedTicks, frameTicks);
        CenterCompleteNonWrappingList(layoutItems, bounds);
        ApplyCylindricalPlacement(layoutItems, bounds);
        ApplyParentQuaternionRotation(layoutItems);
        SortLayoutItemsByDepth(layoutItems);
        return layoutItems;
    }

    private void CenterCompleteNonWrappingList(List<UIGameListLayoutItem> layoutItems, KHRect bounds)
    {
        if (WrapAround || layoutItems.Count == 0 || layoutItems.Count != Items.Count)
        {
            return;
        }

        float firstCenter = float.MaxValue;
        float lastCenter = float.MinValue;
        foreach (UIGameListLayoutItem layoutItem in layoutItems)
        {
            float itemCenter = VerticalOrientation
                ? layoutItem.Rect.Y + (layoutItem.Rect.Height / 2.0f)
                : layoutItem.Rect.X + (layoutItem.Rect.Width / 2.0f);
            firstCenter = Math.Min(firstCenter, itemCenter);
            lastCenter = Math.Max(lastCenter, itemCenter);
        }

        float boundsCenter = VerticalOrientation
            ? bounds.Y + (bounds.Height / 2.0f)
            : bounds.X + (bounds.Width / 2.0f);
        float translation = boundsCenter - ((firstCenter + lastCenter) / 2.0f);
        if (Math.Abs(translation) <= float.Epsilon)
        {
            return;
        }

        foreach (UIGameListLayoutItem layoutItem in layoutItems)
        {
            KHRect itemBounds = layoutItem.Rect;
            layoutItem.Rect = VerticalOrientation
                ? new KHRect(itemBounds.X, itemBounds.Y + translation, itemBounds.Width, itemBounds.Height)
                : new KHRect(itemBounds.X + translation, itemBounds.Y, itemBounds.Width, itemBounds.Height);
            UpdateSceneParams(layoutItem);
        }
    }

    private void ApplyAnimatedMovement(
        List<UIGameListLayoutItem> layoutItems,
        KHRect listBounds,
        EventCode activeAnimationEventCode,
        long activeAnimationStartedTicks,
        long frameTicks)
    {
        if (!Animated)
        {
            return;
        }

        int direction = GetAnimationDirection(activeAnimationEventCode);
        if (direction == 0)
        {
            return;
        }

        double animationDurationMilliseconds = ResolveAnimationDurationMilliseconds();
        long elapsedMilliseconds = Math.Max(0L, frameTicks - activeAnimationStartedTicks);
        if (elapsedMilliseconds >= (long)animationDurationMilliseconds)
        {
            return;
        }

        float progress = Math.Clamp((float)(elapsedMilliseconds / animationDurationMilliseconds), 0.0f, 1.0f);
        Vector3 topSpacing = TopSpacing == Vector3.Zero ? ResolveDefaultCenterSpacing() : TopSpacing;
        Vector3 centerSpacing = CenterSpacing == Vector3.Zero ? ResolveDefaultCenterSpacing() : CenterSpacing;
        Vector3 bottomSpacing = BottomSpacing == Vector3.Zero ? ResolveDefaultCenterSpacing() : BottomSpacing;

        foreach (UIGameListLayoutItem layoutItem in layoutItems)
        {
            int originOffset = layoutItem.ListOffset + direction;
            KHRect originBounds = ResolveAnimatedOriginBounds(
                listBounds,
                layoutItem.Rect,
                originOffset,
                topSpacing,
                centerSpacing,
                bottomSpacing);
            float targetCenterZ = layoutItem.CenterZ;
            float targetScale = layoutItem.Scale;
            float targetOpacity = layoutItem.Opacity;
            float originCenterZ = ResolveCenterZ(originOffset, topSpacing, centerSpacing, bottomSpacing);
            ResolveDepthPresentation(originOffset, originCenterZ, out float originScale, out float originOpacity);
            originScale *= ResolveSizeMultiplier(originOffset);
            bool imageBackedItem = IsImageBackedLayoutItem(layoutItem);

            float originFontSize = ResolveFontSize(originOffset);
            float targetFontSize = ResolveFontSize(layoutItem.ListOffset);
            float visualFontSize = Lerp(originFontSize, targetFontSize, progress);
            float stableFontSize = Math.Max(1.0f, layoutItem.FontSize);

            layoutItem.Rect = LerpRectangle(originBounds, layoutItem.Rect, progress);
            ApplyAnimatedAngles(layoutItem, originOffset, progress);
            layoutItem.CenterZ = Lerp(originCenterZ, targetCenterZ, progress);
            layoutItem.Scale = imageBackedItem
                ? Lerp(originScale * ResolveImageSlotScale(originOffset), targetScale * ResolveImageSlotScale(layoutItem.ListOffset), progress)
                : Lerp(originScale, targetScale, progress);
            layoutItem.Opacity = Math.Clamp(Lerp(originOpacity, targetOpacity, progress), 0.0f, 1.0f);
            layoutItem.FontScale = Math.Clamp(visualFontSize / stableFontSize, 0.01f, 4.0f);
            layoutItem.TextColor = LerpColor(ResolveTextColor(originOffset), layoutItem.TextColor, progress);
            UpdateSceneParams(layoutItem);
        }
    }

    private int GetAnimationDirection(EventCode activeAnimationEventCode)
    {
        switch (ListKind)
        {
            case SceneListKind.Emulators:
                if (activeAnimationEventCode == EventCode.NextEmulator)
                {
                    return 1;
                }

                if (activeAnimationEventCode == EventCode.PrevEmulator)
                {
                    return -1;
                }

                break;
            case SceneListKind.Categories:
                if (activeAnimationEventCode == EventCode.NextCategory)
                {
                    return 1;
                }

                if (activeAnimationEventCode == EventCode.PrevCategory)
                {
                    return -1;
                }

                break;
            default:
                if (activeAnimationEventCode == EventCode.NextGame)
                {
                    return 1;
                }

                if (activeAnimationEventCode == EventCode.PrevGame)
                {
                    return -1;
                }

                break;
        }

        if (!AllowGenericItemNavigation)
        {
            return 0;
        }

        if (activeAnimationEventCode == EventCode.NextItem)
        {
            return 1;
        }

        if (activeAnimationEventCode == EventCode.PrevItem)
        {
            return -1;
        }

        return 0;
    }

    private Vector3 ResolvePositionSpacing(int offset)
    {
        if (offset > 0)
        {
            return BottomSpacing == Vector3.Zero ? ResolveDefaultCenterSpacing() : BottomSpacing;
        }

        if (offset < 0)
        {
            return TopSpacing == Vector3.Zero ? ResolveDefaultCenterSpacing() : TopSpacing;
        }

        return CenterSpacing == Vector3.Zero ? ResolveDefaultCenterSpacing() : CenterSpacing;
    }

    private Vector3 ResolveAngleSpacing(int offset)
    {
        if (offset > 0)
        {
            return BottomAngleSpacing;
        }

        if (offset < 0)
        {
            return TopAngleSpacing;
        }

        return CenterAngleSpacing;
    }

    private float ResolveFontSize(int offset)
    {
        if (offset > 0)
        {
            return BottomFontSize;
        }

        if (offset < 0)
        {
            return TopFontSize;
        }

        return CenterFontSize;
    }

    private float ResolveImageSlotScale(int offset)
    {
        return Math.Clamp(ResolveFontSize(offset) / Math.Max(1.0f, CenterFontSize), 0.01f, 4.0f);
    }

    private static bool IsImageBackedLayoutItem(UIGameListLayoutItem layoutItem)
    {
        return layoutItem.UseImageIfAvailable && !string.IsNullOrWhiteSpace(layoutItem.ResolvedImagePath);
    }

    private KHColor ResolveTextColor(int offset)
    {
        if (offset > 0)
        {
            return BottomColor;
        }

        if (offset < 0)
        {
            return TopColor;
        }

        return HighlightColor;
    }

    private Vector3 ResolveDefaultCenterSpacing()
    {
        if (VerticalOrientation)
        {
            return new Vector3(0.0f, Math.Max(28.0f, CenterFontSize + 6.0f), 0.0f);
        }

        return new Vector3(Math.Max(96.0f, CenterFontSize * 4.0f), 0.0f, 0.0f);
    }

    private double ResolveAnimationDurationMilliseconds()
    {
        if (TriggeredAnimationDurationOverride > TimeSpan.Zero)
        {
            return Math.Max(1.0d, TriggeredAnimationDurationOverride.TotalMilliseconds);
        }

        return 250.0d;
    }

    private static KHPoint ResolveAnimatedTranslation(int direction, Vector3 positionSpacing)
    {
        if (direction > 0)
        {
            return new KHPoint(positionSpacing.X, -positionSpacing.Y);
        }

        return new KHPoint(-positionSpacing.X, positionSpacing.Y);
    }

    private void ApplyAnimatedAngles(
        UIGameListLayoutItem layoutItem,
        int originOffset,
        float progress)
    {
        float originAngleX = ResolveBaseAngleDegrees(originOffset, TopAngleSpacing.X, BottomAngleSpacing.X);
        float originAngleY = ResolveBaseAngleDegrees(originOffset, TopAngleSpacing.Y, BottomAngleSpacing.Y);
        float originAngleZ = ResolveBaseAngleDegrees(originOffset, TopAngleSpacing.Z, BottomAngleSpacing.Z);
        layoutItem.AngleXDegrees = Lerp(originAngleX, layoutItem.AngleXDegrees, progress);
        layoutItem.AngleYDegrees = Lerp(originAngleY, layoutItem.AngleYDegrees, progress);
        layoutItem.AngleZDegrees = Lerp(originAngleZ, layoutItem.AngleZDegrees, progress);
    }

    private KHRect ResolveAnimatedOriginBounds(
        KHRect listBounds,
        KHRect targetBounds,
        int originOffset,
        Vector3 topSpacing,
        Vector3 centerSpacing,
        Vector3 bottomSpacing)
    {
        float centerX = listBounds.X + (listBounds.Width / 2.0f);
        float centerY = listBounds.Y + (listBounds.Height / 2.0f);
        KHPoint originCenter = ResolveNativeItemCenter(centerX, centerY, originOffset, topSpacing, centerSpacing, bottomSpacing);
        float width = targetBounds.Width;
        float height = targetBounds.Height;
        return new KHRect(
            originCenter.X - (width / 2.0f),
            originCenter.Y - (height / 2.0f),
            width,
            height);
    }

    private static KHRect LerpRectangle(KHRect start, KHRect end, float progress)
    {
        return new KHRect(
            Lerp(start.X, end.X, progress),
            Lerp(start.Y, end.Y, progress),
            Lerp(start.Width, end.Width, progress),
            Lerp(start.Height, end.Height, progress));
    }

    private static float Lerp(float start, float end, float progress)
    {
        return start + ((end - start) * progress);
    }

    private static KHColor LerpColor(KHColor start, KHColor end, float progress)
    {
        return KHColor.FromArgb(
            (int)Math.Round(Lerp(start.A, end.A, progress), MidpointRounding.AwayFromZero),
            (int)Math.Round(Lerp(start.R, end.R, progress), MidpointRounding.AwayFromZero),
            (int)Math.Round(Lerp(start.G, end.G, progress), MidpointRounding.AwayFromZero),
            (int)Math.Round(Lerp(start.B, end.B, progress), MidpointRounding.AwayFromZero));
    }

    private static float ResolveBaseAngleDegrees(int offset, float topAngleSpacing, float bottomAngleSpacing)
    {
        if (offset < 0)
        {
            return topAngleSpacing * offset;
        }

        if (offset > 0)
        {
            return bottomAngleSpacing * offset;
        }

        return 0.0f;
    }

    private void BuildVerticalLayoutItems(
        List<UIGameListLayoutItem> layoutItems,
        KHRect bounds,
        int selectedIndex,
        int maxTopOffset,
        int maxBottomOffset)
    {
        float centerX = bounds.X + (bounds.Width / 2.0f);
        float centerY = bounds.Y + (bounds.Height / 2.0f);
        Vector3 centerSpacing = CenterSpacing == Vector3.Zero
            ? new Vector3(0.0f, Math.Max(28.0f, CenterFontSize + 6.0f), 0.0f)
            : CenterSpacing;
        Vector3 topSpacing = TopSpacing == Vector3.Zero ? centerSpacing : TopSpacing;
        Vector3 bottomSpacing = BottomSpacing == Vector3.Zero ? centerSpacing : BottomSpacing;
        Vector3 topAngleSpacing = TopAngleSpacing;
        Vector3 centerAngleSpacing = CenterAngleSpacing;
        Vector3 bottomAngleSpacing = BottomAngleSpacing;

        for (int offset = -maxTopOffset; offset <= maxBottomOffset; offset++)
        {
            int itemIndex = ResolveVisibleItemIndex(selectedIndex, offset);
            if (itemIndex < 0 || IsRepeatedWrappedItem(offset, maxTopOffset, maxBottomOffset))
            {
                continue;
            }

            UIGameListLayoutItem layoutItem = CreateLayoutItem(itemIndex, offset);
            layoutItem.CenterZ = ResolveCenterZ(offset, topSpacing, centerSpacing, bottomSpacing);
            KHPoint itemCenter = ResolveNativeItemCenter(centerX, centerY, offset, topSpacing, centerSpacing, bottomSpacing);
            float width = bounds.Width;
            float height = Math.Max(1.0f, Math.Abs(centerSpacing.Y));
            layoutItem.Rect = new KHRect(
                itemCenter.X - (width / 2.0f),
                itemCenter.Y - (height / 2.0f),
                width,
                height);
            ApplyAngles(layoutItem, offset, topAngleSpacing, centerAngleSpacing, bottomAngleSpacing);
            UpdateSceneParams(layoutItem);
            ApplyDepthPresentation(layoutItem);
            layoutItems.Add(layoutItem);
        }

        SortLayoutItemsByDepth(layoutItems);
    }

    private void BuildHorizontalLayoutItems(
        List<UIGameListLayoutItem> layoutItems,
        KHRect bounds,
        int selectedIndex,
        int maxTopOffset,
        int maxBottomOffset)
    {
        float centerX = bounds.X + (bounds.Width / 2.0f);
        float centerY = bounds.Y + (bounds.Height / 2.0f);
        Vector3 centerSpacing = CenterSpacing == Vector3.Zero
            ? new Vector3(Math.Max(96.0f, CenterFontSize * 4.0f), 0.0f, 0.0f)
            : CenterSpacing;
        Vector3 topSpacing = TopSpacing == Vector3.Zero ? centerSpacing : TopSpacing;
        Vector3 bottomSpacing = BottomSpacing == Vector3.Zero ? centerSpacing : BottomSpacing;
        Vector3 topAngleSpacing = TopAngleSpacing;
        Vector3 centerAngleSpacing = CenterAngleSpacing;
        Vector3 bottomAngleSpacing = BottomAngleSpacing;

        for (int offset = -maxTopOffset; offset <= maxBottomOffset; offset++)
        {
            int itemIndex = ResolveVisibleItemIndex(selectedIndex, offset);
            if (itemIndex < 0 || IsRepeatedWrappedItem(offset, maxTopOffset, maxBottomOffset))
            {
                continue;
            }

            UIGameListLayoutItem layoutItem = CreateLayoutItem(itemIndex, offset);
            layoutItem.CenterZ = ResolveCenterZ(offset, topSpacing, centerSpacing, bottomSpacing);
            KHPoint itemCenter = ResolveNativeItemCenter(centerX, centerY, offset, topSpacing, centerSpacing, bottomSpacing);
            float width = Math.Max(1.0f, Math.Abs(centerSpacing.X));
            float height = bounds.Height;
            layoutItem.Rect = new KHRect(
                itemCenter.X - (width / 2.0f),
                itemCenter.Y - (height / 2.0f),
                width,
                height);
            ApplyAngles(layoutItem, offset, topAngleSpacing, centerAngleSpacing, bottomAngleSpacing);
            UpdateSceneParams(layoutItem);
            ApplyDepthPresentation(layoutItem);
            layoutItems.Add(layoutItem);
        }

        SortLayoutItemsByDepth(layoutItems);
    }

    private static void SortLayoutItemsByDepth(List<UIGameListLayoutItem> layoutItems)
    {
        layoutItems.Sort(static (left, right) =>
        {
            int depthComparison = left.RotateAroundItemCenter && right.RotateAroundItemCenter
                ? right.CenterZ.CompareTo(left.CenterZ)
                : left.CenterZ.CompareTo(right.CenterZ);
            if (depthComparison != 0)
            {
                return depthComparison;
            }

            return Math.Abs(left.ListOffset).CompareTo(Math.Abs(right.ListOffset));
        });
    }

    private static KHPoint ResolveNativeItemCenter(
        float centerX,
        float centerY,
        int offset,
        Vector3 topSpacing,
        Vector3 centerSpacing,
        Vector3 bottomSpacing)
    {
        if (offset == 0)
        {
            return new KHPoint(centerX, centerY);
        }

        if (offset > 0)
        {
            return new KHPoint(
                centerX + (bottomSpacing.X * offset),
                centerY + (bottomSpacing.Y * offset));
        }

        return new KHPoint(
            centerX + (topSpacing.X * offset),
            centerY + (topSpacing.Y * offset));
    }

    private static void ApplyAngles(
        UIGameListLayoutItem layoutItem,
        int offset,
        Vector3 topAngleSpacing,
        Vector3 centerAngleSpacing,
        Vector3 bottomAngleSpacing)
    {
        if (offset < 0)
        {
            layoutItem.AngleXDegrees = topAngleSpacing.X * offset;
            layoutItem.AngleYDegrees = topAngleSpacing.Y * offset;
            layoutItem.AngleZDegrees = topAngleSpacing.Z * offset;
            return;
        }

        if (offset > 0)
        {
            layoutItem.AngleXDegrees = bottomAngleSpacing.X * offset;
            layoutItem.AngleYDegrees = bottomAngleSpacing.Y * offset;
            layoutItem.AngleZDegrees = bottomAngleSpacing.Z * offset;
            return;
        }

        layoutItem.AngleXDegrees = 0.0f;
        layoutItem.AngleYDegrees = 0.0f;
        layoutItem.AngleZDegrees = 0.0f;
    }

    private void ApplyCylindricalPlacement(List<UIGameListLayoutItem> layoutItems, KHRect bounds)
    {
        if (!FollowCylinderCurvature || !VerticalOrientation)
        {
            return;
        }

        float centerX = bounds.X + (bounds.Width / 2.0f);
        float centerY = bounds.Y + (bounds.Height / 2.0f);
        float inset = Math.Max(0.0f, CylinderSurfaceInset);
        float radiusY = Math.Max(1.0f, (bounds.Height / 2.0f) - inset);
        float radiusZ = Math.Max(
            1.0f,
            ((CylinderDepthDiameter > 0.0f ? CylinderDepthDiameter : bounds.Height) / 2.0f) - inset);
        float projectionReferenceSize = Math.Max(bounds.Width, bounds.Height);
        float cameraDistance = Math.Max(900.0f, projectionReferenceSize * 1.8f);
        float cylinderCenterDepth = RotationCenterZ;
        float worldDistance = cameraDistance + (cylinderCenterDepth * 0.25f);
        Quaternion parentRotation = CreateRotationQuaternion(
            SceneParams.AngleX,
            SceneParams.AngleY,
            SceneParams.AngleZ);

        foreach (UIGameListLayoutItem layoutItem in layoutItems)
        {
            float angleRadians = DegreesToRadians(layoutItem.AngleXDegrees);
            float depth = -radiusZ * MathF.Cos(angleRadians);
            Vector3 surfaceOffset = Vector3.Transform(
                new Vector3(0.0f, radiusY * MathF.Sin(angleRadians), depth),
                parentRotation);
            float perspective = cameraDistance / Math.Max(1.0f, worldDistance + surfaceOffset.Z);
            float width = layoutItem.Rect.Width;
            float height = layoutItem.Rect.Height;
            layoutItem.Rect = new KHRect(
                centerX + (surfaceOffset.X * perspective) - (width / 2.0f),
                centerY + (surfaceOffset.Y * perspective) - (height / 2.0f),
                width,
                height);
            layoutItem.CenterZ = radiusZ + surfaceOffset.Z;
            layoutItem.ProjectionReferenceSize = projectionReferenceSize;
            layoutItem.RotateAroundItemCenter = true;
            layoutItem.DrawOnCylinderSurface = true;
            layoutItem.CylinderSurfaceAngleDegrees = RadiansToDegrees(angleRadians);
            layoutItem.CylinderAngularSpanDegrees = RadiansToDegrees(height / radiusY);
            layoutItem.AngleXDegrees = RadiansToDegrees(MathF.Atan2(
                radiusZ * MathF.Sin(angleRadians),
                radiusY * MathF.Cos(angleRadians)));
            ApplyDepthPresentation(layoutItem);
            layoutItem.CenterZ = cylinderCenterDepth + (surfaceOffset.Z * 4.0f);
            UpdateSceneParams(layoutItem);
        }
    }

    private void ApplyParentQuaternionRotation(List<UIGameListLayoutItem> layoutItems)
    {
        if (Math.Abs(SceneParams.AngleX) <= float.Epsilon &&
            Math.Abs(SceneParams.AngleY) <= float.Epsilon &&
            Math.Abs(SceneParams.AngleZ) <= float.Epsilon)
        {
            return;
        }

        Quaternion parentRotation = CreateRotationQuaternion(
            SceneParams.AngleX,
            SceneParams.AngleY,
            SceneParams.AngleZ);

        foreach (UIGameListLayoutItem layoutItem in layoutItems)
        {
            if (layoutItem.RotateAroundItemCenter)
            {
                layoutItem.AngleXDegrees += SceneParams.AngleX;
                layoutItem.AngleYDegrees += SceneParams.AngleY;
                layoutItem.AngleZDegrees += SceneParams.AngleZ;
                UpdateSceneParams(layoutItem);
                continue;
            }

            Quaternion entryRotation = CreateRotationQuaternion(
                layoutItem.AngleXDegrees,
                layoutItem.AngleYDegrees,
                layoutItem.AngleZDegrees);
            Quaternion composedRotation = Quaternion.Normalize(Quaternion.Concatenate(entryRotation, parentRotation));
            Vector3 composedAngles = ResolveEulerAngles(composedRotation);
            layoutItem.AngleXDegrees = composedAngles.X;
            layoutItem.AngleYDegrees = composedAngles.Y;
            layoutItem.AngleZDegrees = composedAngles.Z;
            UpdateSceneParams(layoutItem);
        }
    }

    private static Quaternion CreateRotationQuaternion(float angleXDegrees, float angleYDegrees, float angleZDegrees)
    {
        Quaternion rotationX = Quaternion.CreateFromAxisAngle(Vector3.UnitX, DegreesToRadians(angleXDegrees));
        Quaternion rotationY = Quaternion.CreateFromAxisAngle(Vector3.UnitY, DegreesToRadians(angleYDegrees));
        Quaternion rotationZ = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, DegreesToRadians(angleZDegrees));
        return Quaternion.Normalize(Quaternion.Concatenate(Quaternion.Concatenate(rotationX, rotationY), rotationZ));
    }

    private static Vector3 ResolveEulerAngles(Quaternion rotation)
    {
        Vector3 transformedX = Vector3.Transform(Vector3.UnitX, rotation);
        Vector3 transformedY = Vector3.Transform(Vector3.UnitY, rotation);
        Vector3 transformedZ = Vector3.Transform(Vector3.UnitZ, rotation);
        float angleY = MathF.Asin(Math.Clamp(-transformedX.Z, -1.0f, 1.0f));
        float cosY = MathF.Cos(angleY);
        float angleX;
        float angleZ;

        if (Math.Abs(cosY) > 0.00001f)
        {
            angleX = MathF.Atan2(transformedY.Z, transformedZ.Z);
            angleZ = MathF.Atan2(transformedX.Y, transformedX.X);
        }
        else
        {
            angleX = MathF.Atan2(-transformedZ.Y, transformedY.Y);
            angleZ = 0.0f;
        }

        return new Vector3(
            RadiansToDegrees(angleX),
            RadiansToDegrees(angleY),
            RadiansToDegrees(angleZ));
    }

    private static float DegreesToRadians(float degrees)
    {
        return degrees * MathF.PI / 180.0f;
    }

    private static float RadiansToDegrees(float radians)
    {
        return radians * 180.0f / MathF.PI;
    }

    private void ApplyDepthPresentation(UIGameListLayoutItem layoutItem)
    {
        ResolveDepthPresentation(layoutItem.ListOffset, layoutItem.CenterZ, out float scale, out float opacity);
        layoutItem.Scale = scale * ResolveSizeMultiplier(layoutItem.ListOffset);
        layoutItem.FontScale = Math.Clamp(ResolveFontSize(layoutItem.ListOffset) / Math.Max(1.0f, layoutItem.FontSize), 0.01f, 4.0f);
        layoutItem.Opacity = opacity * Math.Clamp(SceneParams.Opacity, 0.0f, 1.0f);
        UpdateSceneParams(layoutItem);
    }

    private float ResolveSizeMultiplier(int offset)
    {
        if (offset != 0)
        {
            return 1.0f;
        }

        return Math.Clamp(CenterSizeMultiplier, 0.01f, 8.0f);
    }

    private static void ResolveDepthPresentation(int listOffset, float centerZ, out float scale, out float opacity)
    {
        _ = listOffset;
        float depthScaleDrop = Math.Min(0.20f, Math.Abs(centerZ) * 0.0008f);
        float depthOpacityDrop = Math.Min(0.25f, Math.Abs(centerZ) * 0.0010f);
        scale = Math.Max(0.60f, 1.0f - depthScaleDrop);
        opacity = Math.Max(0.45f, 1.0f - depthOpacityDrop);
    }

    private static float ResolveCenterZ(
        int offset,
        Vector3 topSpacing,
        Vector3 centerSpacing,
        Vector3 bottomSpacing)
    {
        if (offset == 0)
        {
            return 0.0f;
        }

        if (offset > 0)
        {
            return -Math.Abs(bottomSpacing.Z) * offset;
        }

        return -Math.Abs(topSpacing.Z) * -offset;
    }

    private UIGameListLayoutItem CreateLayoutItem(int itemIndex, int offset)
    {
        bool isSelected = offset == 0;
        float stableFontSize = ResolveStableFontSize();
        UIGameListLayoutItem layoutItem = new UIGameListLayoutItem
        {
            Name = string.IsNullOrWhiteSpace(Name) ? $"entry_{offset}" : $"{Name}_entry_{offset}",
            Text = Items[itemIndex],
            IsSelected = isSelected,
            IsSelectObject = isSelected,
            ItemIndex = itemIndex,
            ListOffset = offset,
            Alignment = Alignment,
            UseImageIfAvailable = UseImageIfAvailable,
            BlendMode = BlendMode,
            AspectConstraint = AspectConstraint,
            PixelAlphaPosition = PixelAlphaPosition,
            TransparentColor = TransparentColor,
            TransparentColorSet = TransparentColorSet,
            ResolvedImagePath = itemIndex >= 0 && itemIndex < ItemImagePaths.Count
                ? ItemImagePaths[itemIndex]
                : string.Empty
        };

        if (isSelected)
        {
            layoutItem.FontName = CenterFontName;
            layoutItem.FontSize = stableFontSize;
            layoutItem.Bold = CenterBold;
            layoutItem.Italic = CenterItalic;
            layoutItem.TextColor = HighlightColor;
            layoutItem.BackgroundColor = CenterBackgroundColor;
            layoutItem.DrawBackground = CenterDrawBackground;
            layoutItem.HasShadow = CenterHasShadow;
            layoutItem.ShadowDepth = CenterShadowDepth;
            layoutItem.ShadowDirection = CenterShadowDirection;
            return layoutItem;
        }

        if (offset < 0)
        {
            layoutItem.FontName = TopFontName;
            layoutItem.FontSize = stableFontSize;
            layoutItem.Bold = TopBold;
            layoutItem.Italic = TopItalic;
            layoutItem.TextColor = TopColor;
            layoutItem.BackgroundColor = TopBackgroundColor;
            layoutItem.DrawBackground = TopDrawBackground;
            layoutItem.HasShadow = TopHasShadow;
            layoutItem.ShadowDepth = TopShadowDepth;
            layoutItem.ShadowDirection = TopShadowDirection;
            ApplyRuntimeItemTextColor(layoutItem, itemIndex);
            return layoutItem;
        }

        layoutItem.FontName = BottomFontName;
        layoutItem.FontSize = stableFontSize;
        layoutItem.Bold = BottomBold;
        layoutItem.Italic = BottomItalic;
        layoutItem.TextColor = BottomColor;
        layoutItem.BackgroundColor = BottomBackgroundColor;
        layoutItem.DrawBackground = BottomDrawBackground;
        layoutItem.HasShadow = BottomHasShadow;
        layoutItem.ShadowDepth = BottomShadowDepth;
        layoutItem.ShadowDirection = BottomShadowDirection;
        ApplyRuntimeItemTextColor(layoutItem, itemIndex);
        return layoutItem;
    }

    private void ApplyRuntimeItemTextColor(UIGameListLayoutItem layoutItem, int itemIndex)
    {
        if (itemIndex < 0 || itemIndex >= ItemTextColors.Count)
        {
            return;
        }

        KHColor? color = ItemTextColors[itemIndex];
        if (color.HasValue)
        {
            layoutItem.TextColor = color.Value;
        }
    }

    private static KHColor? ResolveGameItemTextColor(GameEntry entry)
    {
        // Audit state must not silently replace the colors authored by a skin's
        // Color/TopColor/CenterColor/BottomColor properties. A future explicit
        // per-entry color feature can populate this value deliberately.
        _ = entry;
        return null;
    }

    private float ResolveStableFontSize()
    {
        return Math.Max(
            1.0f,
            Math.Max(
                Math.Max(FontSize, CenterFontSize),
                Math.Max(TopFontSize, BottomFontSize)));
    }

    private static void UpdateSceneParams(UIGameListLayoutItem layoutItem)
    {
        KHRect bounds = layoutItem.Rect;
        layoutItem.SceneParams = new KHSceneParams
        {
            CenterX = bounds.X + (bounds.Width / 2.0f),
            CenterY = bounds.Y + (bounds.Height / 2.0f),
            CenterZ = layoutItem.CenterZ,
            SizeX = bounds.Width * layoutItem.Scale,
            SizeY = bounds.Height * layoutItem.Scale,
            SizeZ = layoutItem.ProjectionReferenceSize,
            AngleX = layoutItem.AngleXDegrees,
            AngleY = layoutItem.AngleYDegrees,
            AngleZ = layoutItem.AngleZDegrees,
            Opacity = layoutItem.Opacity
        };
    }

    private static int FindSelectedIndex(GameList list, string? selectedName)
    {
        if (string.IsNullOrWhiteSpace(selectedName))
        {
            return Math.Max(0, list.Items.FindIndex(static _ => true));
        }

        int index = list.Items.FindIndex(item => string.Equals(item.GameName, selectedName, StringComparison.OrdinalIgnoreCase));
        return Math.Max(0, index);
    }

    private static string GetPanelTitle(string title, bool active)
    {
        return active ? $"> {title}" : title;
    }

    // A wrapping list with fewer items than rows would show an item again in each row a whole lap of the list
    // away. Each item is shown once, in the row nearest the selection that it reaches (a tie goes to the row below),
    // so the list keeps its wraparound order and leaves the remaining rows empty.
    private bool IsRepeatedWrappedItem(int offset, int maxTopOffset, int maxBottomOffset)
    {
        int itemCount = Items.Count;
        if (!WrapAround || itemCount == 0 || maxTopOffset + maxBottomOffset + 1 <= itemCount)
        {
            return false;
        }

        for (int other = -maxTopOffset; other <= maxBottomOffset; other++)
        {
            if (other == offset || (other - offset) % itemCount != 0)
            {
                continue;
            }

            int otherDistance = Math.Abs(other);
            int distance = Math.Abs(offset);
            if (otherDistance < distance || (otherDistance == distance && other > offset))
            {
                return true;
            }
        }

        return false;
    }

    private int ResolveVisibleItemIndex(int selectedIndex, int offset)
    {
        if (Items.Count == 0)
        {
            return -1;
        }

        int itemIndex = selectedIndex + offset;
        if (WrapAround)
        {
            itemIndex %= Items.Count;
            if (itemIndex < 0)
            {
                itemIndex += Items.Count;
            }

            return itemIndex;
        }

        return itemIndex < 0 || itemIndex >= Items.Count ? -1 : itemIndex;
    }

    private void ResolveVisibleItemImagePaths(GameList source, UiAssetResolutionContext assetResolutionContext)
    {
        if (!UseImageIfAvailable || source.Items.Count == 0 || ItemImagePaths.Count == 0)
        {
            return;
        }

        int maxTopOffset = Math.Max(1, TopCount > 0 ? TopCount : VisibleItemCount / 2);
        int maxBottomOffset = Math.Max(1, BottomCount > 0 ? BottomCount : VisibleItemCount / 2);
        const int PreloadOffset = 2;
        for (int offset = -maxTopOffset - PreloadOffset; offset <= maxBottomOffset + PreloadOffset; offset++)
        {
            int itemIndex = ResolveVisibleItemIndex(SelectedIndex, offset);
            if (itemIndex < 0 || itemIndex >= source.Items.Count || itemIndex >= ItemImagePaths.Count)
            {
                continue;
            }

            ItemImagePaths[itemIndex] = ResolveCachedItemImagePath(source.Items[itemIndex], assetResolutionContext);
        }
    }

    private string ResolveItemImagePath(GameEntry sourceEntry, UiAssetResolutionContext assetResolutionContext)
    {
        if (!UseImageIfAvailable)
        {
            return string.Empty;
        }

        if (string.IsNullOrWhiteSpace(sourceEntry.GameName))
        {
            return string.Empty;
        }

        UiAssetResolutionContext resolutionContext = CloneAssetResolutionContext(assetResolutionContext, sourceEntry.GameName);
        foreach (TextureSourceKind sourceKind in ResolveImageSourceOrder())
        {
            string? resolvedPath = ResolveItemImagePathForSource(sourceKind, resolutionContext);
            if (!string.IsNullOrWhiteSpace(resolvedPath))
            {
                return resolvedPath;
            }
        }

        return string.Empty;
    }

    private string ResolveCachedItemImagePath(GameEntry sourceEntry, UiAssetResolutionContext assetResolutionContext)
    {
        if (!UseImageIfAvailable || string.IsNullOrWhiteSpace(sourceEntry.GameName))
        {
            return string.Empty;
        }

        string cacheKey = string.Join(
            "|",
            sourceEntry.GameName,
            assetResolutionContext.CurrentEmulatorFileName,
            assetResolutionContext.CurrentCategoryFileName,
            assetResolutionContext.DefaultMarqueesPath,
            assetResolutionContext.DefaultCabinetsPath,
            assetResolutionContext.DefaultTitlesPath,
            assetResolutionContext.DefaultSnapsPath,
            TextureSubtype,
            assetResolutionContext.SkinFileName);

        lock (ItemImagePathCacheSync)
        {
            if (ItemImagePathCache.TryGetValue(cacheKey, out string? cachedPath))
            {
                return cachedPath;
            }
        }

        string resolvedPath = ResolveItemImagePath(sourceEntry, assetResolutionContext);
        lock (ItemImagePathCacheSync)
        {
            if (ItemImagePathCache.Count >= MaxItemImagePathCacheEntries)
            {
                ItemImagePathCache.Clear();
            }

            ItemImagePathCache[cacheKey] = resolvedPath;
        }

        return resolvedPath;
    }

    private static UiAssetResolutionContext CloneAssetResolutionContext(
        UiAssetResolutionContext source,
        string selectedRomName)
    {
        GameList selectedGames = new GameList
        {
            GameListFilename = source.Games.GameListFilename,
            EmulatorName = source.Games.EmulatorName,
            ListGenerationParameters = source.Games.ListGenerationParameters,
            FilterFilename = source.Games.FilterFilename,
            WrapAround = source.Games.WrapAround
        };
        selectedGames.CopyFrom(source.Games);
        selectedGames.GotoGame(selectedRomName);
        GameEntry? selectedGame = selectedGames.GetCurrentGame() ?? source.CurrentGame;
        return new UiAssetResolutionContext
        {
            AppRoot = source.AppRoot,
            CurrentEmulatorFileName = source.CurrentEmulatorFileName,
            CurrentCategoryFileName = source.CurrentCategoryFileName,
            SkinFileName = source.SkinFileName,
            SelectedRomName = selectedRomName,
            Games = selectedGames,
            CurrentGame = selectedGame,
            AnimationLibrary = source.AnimationLibrary,
            ActiveAnimationEventCode = source.ActiveAnimationEventCode,
            ActiveAnimationStartedTicks = source.ActiveAnimationStartedTicks,
            FrameTicks = source.FrameTicks,
            TriggeredAnimationStepDurationOverride = source.TriggeredAnimationStepDurationOverride,
            DefaultSnapsPath = source.DefaultSnapsPath,
            DefaultMoviesPath = source.DefaultMoviesPath,
            DefaultTitlesPath = source.DefaultTitlesPath,
            DefaultMarqueesPath = source.DefaultMarqueesPath,
            DefaultCabinetsPath = source.DefaultCabinetsPath,
            DefaultFlyersPath = source.DefaultFlyersPath,
            DefaultCpanelsPath = source.DefaultCpanelsPath,
            DefaultBezelsPath = source.DefaultBezelsPath,
            DefaultBoxartsPath = source.DefaultBoxartsPath,
            DefaultCoversPath = source.DefaultCoversPath,
            DefaultControlsPath = source.DefaultControlsPath,
            DefaultModelsPath = source.DefaultModelsPath,
            MiscImagesPath = source.MiscImagesPath,
            MiscMoviesPath = source.MiscMoviesPath,
            EmulatorLogoPath = source.EmulatorLogoPath,
            EmulatorImageOther1Path = source.EmulatorImageOther1Path,
            EmulatorImageOther2Path = source.EmulatorImageOther2Path,
            EmulatorMovieOther1Path = source.EmulatorMovieOther1Path,
            EmulatorMovieOther2Path = source.EmulatorMovieOther2Path,
            EmulatorDemoMoviesPath = source.EmulatorDemoMoviesPath,
            CategoryLogoPath = source.CategoryLogoPath,
            CategoryImageOther1Path = source.CategoryImageOther1Path,
            CategoryImageOther2Path = source.CategoryImageOther2Path,
            CategoryMovieOther1Path = source.CategoryMovieOther1Path,
            CategoryMovieOther2Path = source.CategoryMovieOther2Path,
            CategoryDemoMoviesPath = source.CategoryDemoMoviesPath,
            UseSnapForMovie = source.UseSnapForMovie,
            UseMovieForSnap = source.UseMovieForSnap,
            ImageExtensions = source.ImageExtensions,
            MovieExtensions = source.MovieExtensions,
            ModelExtensions = source.ModelExtensions,
            ModelExtensionOrder = source.ModelExtensionOrder
        };
    }

    private static string? ResolveItemImagePathForSource(
        TextureSourceKind sourceKind,
        UiAssetResolutionContext context)
    {
        UIImage image = new UIImage
        {
            Asset = new TextureAsset
            {
                ContentKind = TextureContentKind.Image,
                SourceKind = sourceKind,
                SourceToken = sourceKind.ToString()
            }
        };

        return UiAssetResolver.ResolveImagePath(image, context);
    }

    private TextureSourceKind[] ResolveImageSourceOrder()
    {
        TextureSourceKind configuredSource = UiAssetResolver.ResolveTextureSourceKind(TextureSubtype, string.Empty);
        if (configuredSource != TextureSourceKind.Unknown)
        {
            return [configuredSource, TextureSourceKind.Wheel, TextureSourceKind.Marquee, TextureSourceKind.Title];
        }

        return [TextureSourceKind.Wheel, TextureSourceKind.Marquee, TextureSourceKind.Title];
    }
}


