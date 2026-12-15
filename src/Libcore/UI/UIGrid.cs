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

using Khameleon.LibCore.Animation;
using Khameleon.LibCore.Input;
using Khameleon.LibCore.Scene;
using Khameleon.LibCore.Games;
using Khameleon.LibCore.Images;

namespace Khameleon.LibCore.UI;

public sealed class UIGrid : UIShape
{
    public readonly List<UIGridCell> Cells = new();

    public int HorizontalCount;
    public int VerticalCount;
    public Vector3 Spacing;
    public float BoundaryX;
    public float BoundaryY;
    public float BoundaryZ;
    public UIShape? Frame;

    // A cell whose game has no image or movie (and no image fallback) shows the game's name instead of
    // staying empty. Off unless the skin asks for it.
    public bool ShowTextWhenImageMissing;
    public string FallbackFontName = "Segoe UI";
    public float FallbackFontSize = 18;
    public KHColor FallbackTextColor = KHColor.White;

    public int CursorX;
    public int CursorY;
    public UIGrid()
    {
        HorizontalCount = 0;
        VerticalCount = 0;
        Spacing = default;
    }

    public UIGrid CreateRuntimeClone(
        UiRuntimeObjectContext runtimeContext,
        Skin templateSkin,
        EventCode activeAnimationEventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        TimeSpan triggeredAnimationStepDurationOverride)
    {
        UIGrid grid = new UIGrid
        {
            HorizontalCount = HorizontalCount,
            VerticalCount = VerticalCount,
            Spacing = Spacing,
            BoundaryX = BoundaryX,
            BoundaryY = BoundaryY,
            BoundaryZ = BoundaryZ,
            CursorX = CursorX,
            CursorY = CursorY,
            ShowTextWhenImageMissing = ShowTextWhenImageMissing,
            FallbackFontName = FallbackFontName,
            FallbackFontSize = FallbackFontSize,
            FallbackTextColor = FallbackTextColor
        };
        grid.TextureAsset = TextureAsset.Clone();
        grid.ModelAsset = ModelAsset.Clone();

        grid.CopySharedPropertiesFrom(this);
        grid.Frame = Frame?.CreateRuntimeClone(
            runtimeContext.AssetResolutionContext,
            templateSkin,
            activeAnimationEventCode,
            activeAnimationStartedTicks,
            frameTicks,
            triggeredAnimationStepDurationOverride);

        grid.BuildCells(
            runtimeContext,
            templateSkin,
            activeAnimationEventCode,
            activeAnimationStartedTicks,
            frameTicks,
            triggeredAnimationStepDurationOverride);

        grid.ApplyRuntimeAnimations(
            this,
            templateSkin,
            activeAnimationEventCode,
            activeAnimationStartedTicks,
            frameTicks,
            triggeredAnimationStepDurationOverride);

        return grid;
    }

    public UIGridCell? GetSelectedCell()
    {
        if (Cells.Count == 0 || HorizontalCount <= 0 || VerticalCount <= 0)
        {
            return null;
        }

        int column = Math.Clamp(CursorX, 0, HorizontalCount - 1);
        int row = Math.Clamp(CursorY, 0, VerticalCount - 1);
        int index = row * HorizontalCount + column;
        if (index < 0 || index >= Cells.Count)
        {
            return null;
        }

        return Cells[index];
    }

    private void BuildCells(
        UiRuntimeObjectContext runtimeContext,
        Skin templateSkin,
        EventCode activeAnimationEventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        TimeSpan triggeredAnimationStepDurationOverride)
    {
        Cells.Clear();
        if (HorizontalCount <= 0 || VerticalCount <= 0)
        {
            return;
        }

        KHRect bounds = Rect;
        float spacingX = Spacing.X;
        float spacingY = Spacing.Y;
        float cellWidth = (bounds.Width - spacingX * Math.Max(0, HorizontalCount - 1)) / HorizontalCount;
        float cellHeight = (bounds.Height - spacingY * Math.Max(0, VerticalCount - 1)) / VerticalCount;
        if (cellWidth <= 0f || cellHeight <= 0f)
        {
            return;
        }

        UIObject prototype = CreateCellPrototype();
        if (prototype is null)
        {
            return;
        }

        int selectedColumn = Math.Clamp(CursorX, 0, HorizontalCount - 1);
        int selectedRow = Math.Clamp(CursorY, 0, VerticalCount - 1);

        for (int row = 0; row < VerticalCount; row++)
        {
            for (int column = 0; column < HorizontalCount; column++)
            {
                int offset = ListOffset + row * HorizontalCount + column;
                prototype.ListOffset = offset;
                UIObject? cellObject = CloneCell(
                    prototype,
                    runtimeContext,
                    templateSkin,
                    activeAnimationEventCode,
                    activeAnimationStartedTicks,
                    frameTicks,
                    triggeredAnimationStepDurationOverride);
                if (cellObject is null)
                {
                    continue;
                }

                if (ShowTextWhenImageMissing &&
                    !prototype.ShouldDelayRender(runtimeContext.TimeSinceLastInput, runtimeContext.MediaDelay) &&
                    !CellHasAsset(cellObject) &&
                    TryCreateFallbackTextCell(prototype, runtimeContext.AssetResolutionContext) is UIMultiline fallbackText)
                {
                    cellObject = fallbackText;
                }
                else if (cellObject is UIMovie movieCell)
                {
                    bool isSelectedCell = row == selectedRow && column == selectedColumn;
                    bool allowVideoPlayback = ShouldAllowGridMoviePlayback(runtimeContext);
                    cellObject = ConvertMovieCellForGridDisplay(
                        movieCell,
                        runtimeContext.AssetResolutionContext,
                        isSelectedCell,
                        allowVideoPlayback);
                }

                float x = bounds.X + column * (cellWidth + spacingX);
                float y = bounds.Y + row * (cellHeight + spacingY);
                KHRect cellBounds = new KHRect(x, y, cellWidth, cellHeight);
                cellObject.Rect = cellBounds;
                cellObject.SceneParams = BuildSceneParamsForRect(cellBounds);

                Cells.Add(new UIGridCell(cellObject));
            }
        }
    }

    private UIObject CreateCellPrototype()
    {
        UIObject prototype = TextureAsset.ContentKind == TextureContentKind.Movie
            ? new UIMovie()
            : new UIImage();

        if (prototype is UIImage image)
        {
            image.Subtype = TextureAsset.SourceToken;
            image.Asset = TextureAsset.Clone();
            image.Opacity = Opacity;
            image.DelayWhenScrolling = DelayWhenScrolling;
        }

        if (prototype is UIMovie movie)
        {
            movie.Subtype = TextureAsset.SourceToken;
            movie.Asset = TextureAsset.Clone();
            movie.Opacity = Opacity;
            movie.Loop = true;
            movie.DelayWhenScrolling = DelayWhenScrolling;
        }

        prototype.CopySharedPropertiesFrom(this);
        prototype.Name = $"{Name}_cell";
        prototype.FixedFileName = FixedFileName;
        prototype.ListOffset = ListOffset;
        prototype.Color = Color;
        prototype.BlendMode = BlendMode;
        prototype.AspectConstraint = AspectConstraint;
        prototype.PixelAlphaPosition = PixelAlphaPosition;
        return prototype;
    }

    private UIObject? CloneCell(
        UIObject prototype,
        UiRuntimeObjectContext runtimeContext,
        Skin templateSkin,
        EventCode activeAnimationEventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        TimeSpan triggeredAnimationStepDurationOverride)
    {
        return prototype switch
        {
            UIImage image => image.CreateRuntimeClone(
                runtimeContext.AssetResolutionContext,
                runtimeContext.TimeSinceLastInput,
                runtimeContext.MediaDelay,
                templateSkin,
                activeAnimationEventCode,
                activeAnimationStartedTicks,
                frameTicks,
                triggeredAnimationStepDurationOverride),
            UIMovie movie => movie.CreateRuntimeClone(
                runtimeContext.AssetResolutionContext,
                runtimeContext.TimeSinceLastInput,
                runtimeContext.MediaDelay,
                templateSkin,
                activeAnimationEventCode,
                activeAnimationStartedTicks,
                frameTicks,
                triggeredAnimationStepDurationOverride),
            _ => null
        };
    }

    private static UIObject ConvertMovieCellForGridDisplay(
        UIMovie movieCell,
        UiAssetResolutionContext assetResolutionContext,
        bool isSelectedCell,
        bool allowVideoPlayback)
    {
        _ = isSelectedCell;

        if (!assetResolutionContext.UseSnapForMovie)
        {
            return movieCell;
        }

        string? resolvedPath = movieCell.GetResolvedAssetPath();
        bool hasMovieAsset = IsMoviePath(resolvedPath, assetResolutionContext.MovieExtensions);
        if (hasMovieAsset && allowVideoPlayback)
        {
            return movieCell;
        }

        UIImage? fallbackImage = TryCreateFallbackImageCell(movieCell, assetResolutionContext, resolvedPath);
        if (fallbackImage is not null)
        {
            return fallbackImage;
        }

        if (!hasMovieAsset)
        {
            return movieCell;
        }

        return CreatePlaceholderImageCell(movieCell);
    }

    private static bool CellHasAsset(UIObject cellObject)
    {
        return cellObject switch
        {
            UIMovie movie => !string.IsNullOrWhiteSpace(movie.GetResolvedAssetPath()) ||
                !string.IsNullOrWhiteSpace(movie.GetResolvedFallbackImagePath()),
            UIImage image => !string.IsNullOrWhiteSpace(image.Asset.ResolvedFileName),
            _ => true
        };
    }

    // The name of the game at this cell's list offset, word-wrapped and centred in the cell so long titles
    // stay inside it. Null when the offset runs past the end of a non-wrapping list, so that cell stays empty.
    private UIMultiline? TryCreateFallbackTextCell(UIObject prototype, UiAssetResolutionContext assetResolutionContext)
    {
        GameEntry? entry = UiAssetResolver.ResolveObjectGameEntry(prototype, assetResolutionContext);
        if (entry is null)
        {
            return null;
        }

        string name = !string.IsNullOrWhiteSpace(entry.Description) ? entry.Description : entry.GameName;
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        UIMultiline text = new UIMultiline();
        text.CopySharedPropertiesFrom(prototype);
        text.Name = $"{Name}_cell_text";
        text.Text = name;
        text.UseVerseLibrary = false;
        text.FontName = FallbackFontName;
        text.FontSize = FallbackFontSize;
        text.Alignment = TextAlignment.Center;
        text.ForeColor = FallbackTextColor;
        text.ListOffset = prototype.ListOffset;
        return text;
    }

    private static bool ShouldAllowGridMoviePlayback(UiRuntimeObjectContext runtimeContext)
    {
        double baseDelayMs = Math.Max(350d, runtimeContext.MediaDelay.TotalMilliseconds);
        TimeSpan playbackSafetyDelay = TimeSpan.FromMilliseconds(baseDelayMs + 500d);
        return runtimeContext.TimeSinceLastInput >= playbackSafetyDelay;
    }

    private static UIImage CreatePlaceholderImageCell(UIMovie movieCell)
    {
        UIImage placeholderImage = new UIImage
        {
            Subtype = movieCell.Subtype,
            Opacity = movieCell.Opacity,
            Asset = movieCell.Asset.Clone()
        };
        placeholderImage.CopySharedPropertiesFrom(movieCell);
        placeholderImage.Asset.ContentKind = TextureContentKind.Image;
        placeholderImage.Asset.ResolvedFileName = string.Empty;
        placeholderImage.Dirty = false;
        return placeholderImage;
    }

    private static UIImage? TryCreateFallbackImageCell(
        UIMovie movieCell,
        UiAssetResolutionContext assetResolutionContext,
        string? resolvedPath)
    {
        string? fallbackImagePath = movieCell.GetResolvedFallbackImagePath();
        if (string.IsNullOrWhiteSpace(fallbackImagePath) &&
            IsImagePath(resolvedPath, assetResolutionContext.ImageExtensions))
        {
            fallbackImagePath = resolvedPath;
        }

        if (string.IsNullOrWhiteSpace(fallbackImagePath))
        {
            return null;
        }

        UIImage fallbackImage = new UIImage
        {
            Subtype = movieCell.Subtype,
            Opacity = movieCell.Opacity,
            Asset = movieCell.Asset.Clone()
        };
        fallbackImage.CopySharedPropertiesFrom(movieCell);
        fallbackImage.Asset.ContentKind = TextureContentKind.Image;
        fallbackImage.Asset.ResolvedFileName = fallbackImagePath;
        fallbackImage.Dirty = false;
        return fallbackImage;
    }

    private static bool IsMoviePath(string? path, IReadOnlyList<string> movieExtensions)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        string extension = Path.GetExtension(path);
        if (string.IsNullOrWhiteSpace(extension))
        {
            return false;
        }

        if (movieExtensions.Any(movieExtension => string.Equals(
            NormalizeExtension(movieExtension),
            extension,
            StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return extension.Equals(".avi", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".mpg", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".mpeg", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".mp4", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".wmv", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".mov", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".mkv", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".flv", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".gif", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".mng", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsImagePath(string? path, IReadOnlyList<string> imageExtensions)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        string extension = Path.GetExtension(path);
        if (string.IsNullOrWhiteSpace(extension))
        {
            return false;
        }

        if (imageExtensions.Any(imageExtension => string.Equals(
            NormalizeExtension(imageExtension),
            extension,
            StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return extension.Equals(".png", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".bmp", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".gif", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".webp", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".tga", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".svg", StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeExtension(string extension)
    {
        if (string.IsNullOrWhiteSpace(extension))
        {
            return string.Empty;
        }

        return extension.StartsWith(".", StringComparison.Ordinal)
            ? extension
            : "." + extension;
    }

    private KHSceneParams BuildSceneParamsForRect(KHRect bounds)
    {
        return new KHSceneParams
        {
            CenterX = bounds.X + bounds.Width / 2f,
            CenterY = bounds.Y + bounds.Height / 2f,
            CenterZ = SceneParams.CenterZ,
            SizeX = bounds.Width,
            SizeY = bounds.Height,
            SizeZ = SceneParams.SizeZ,
            AngleX = SceneParams.AngleX,
            AngleY = SceneParams.AngleY,
            AngleZ = SceneParams.AngleZ,
            Opacity = SceneParams.Opacity,
            ViewportWidth = SceneParams.ViewportWidth,
            ViewportHeight = SceneParams.ViewportHeight
        };
    }
}

public sealed class UIGridCell
{
    public UIGridCell(UIObject content)
    {
        Content = content;
    }

    public UIObject Content;

    public KHRect Rect
    {
        get => Content.Rect;
        set => Content.Rect = value;
    }

    public KHRect GetRect()
    {
        return Content.Rect;
    }

    public KHSceneParams GetSceneParams()
    {
        return Content.SceneParams;
    }
}



