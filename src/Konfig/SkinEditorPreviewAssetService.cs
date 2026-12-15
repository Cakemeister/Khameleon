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
* -------------------------------------------------------------------------- */
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Khameleon.LibCore.UI;

namespace Konfig;

internal sealed class SkinEditorPreviewAssetService : IDisposable
{
    private readonly KonfigState _state;
    private readonly Dictionary<string, Bitmap?> _bitmapCache = new(StringComparer.OrdinalIgnoreCase);

    public SkinEditorPreviewAssetService(KonfigState state)
    {
        _state = state;
    }

    public IBrush? CreatePreviewBrush(Skin skin, SkinScreen screen, UIObject obj)
    {
        string? path = ResolvePreviewImagePath(skin, screen, obj);
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        Bitmap? bitmap = GetBitmap(path);
        return bitmap is null
            ? null
            : new ImageBrush(bitmap)
            {
                Stretch = ResolveStretch(obj.AspectConstraint),
                Opacity = ResolveOpacity(obj)
            };
    }

    public void Dispose()
    {
        foreach (Bitmap? bitmap in _bitmapCache.Values)
        {
            bitmap?.Dispose();
        }

        _bitmapCache.Clear();
    }

    private string? ResolvePreviewImagePath(Skin skin, SkinScreen screen, UIObject obj)
    {
        UiAssetResolutionContext context = CreateAssetResolutionContext(skin, screen);
        return obj switch
        {
            UIImage image => UiAssetResolver.ResolveImagePath(image, context),
            UIMovie movie => UiAssetResolver.ResolveMovieFallbackImagePath(movie, context),
            UIShape shape => UiAssetResolver.ResolveShapeTexturePath(shape, context),
            _ => null
        };
    }

    private UiAssetResolutionContext CreateAssetResolutionContext(Skin skin, SkinScreen screen)
    {
        string emulatorFile = string.IsNullOrWhiteSpace(screen.EmulatorFile)
            ? _state.Config.DefaultEmulator
            : screen.EmulatorFile;
        string categoryFile = string.IsNullOrWhiteSpace(screen.GameCategoryFile)
            ? _state.Config.DefaultGameCategory
            : screen.GameCategoryFile;

        return new UiAssetResolutionContext
        {
            AppRoot = _state.AppRoot,
            SkinFileName = skin.SkinFileName,
            CurrentEmulatorFileName = emulatorFile,
            CurrentCategoryFileName = categoryFile,
            DefaultSnapsPath = _state.Config.DefaultSnapsPath,
            DefaultMoviesPath = _state.Config.DefaultMoviesPath,
            DefaultTitlesPath = _state.Config.DefaultTitlesPath,
            DefaultMarqueesPath = _state.Config.DefaultMarqueesPath,
            DefaultCabinetsPath = _state.Config.DefaultCabinetsPath,
            DefaultFlyersPath = _state.Config.DefaultFlyersPath,
            DefaultCpanelsPath = _state.Config.DefaultCpanelsPath,
            DefaultBezelsPath = _state.Config.DefaultBezelsPath,
            DefaultBoxartsPath = _state.Config.DefaultBoxartsPath,
            DefaultCoversPath = _state.Config.DefaultCoversPath,
            DefaultControlsPath = _state.Config.DefaultControlsPath,
            DefaultModelsPath = _state.Config.DefaultModelsPath,
            MiscImagesPath = _state.Config.MiscImagesPath,
            MiscMoviesPath = _state.Config.MiscMoviesPath,
            EmulatorLogoPath = _state.Config.EmulatorLogosPath,
            EmulatorImageOther1Path = _state.Config.EmulatorImageOther1Path,
            EmulatorImageOther2Path = _state.Config.EmulatorImageOther2Path,
            EmulatorMovieOther1Path = _state.Config.EmulatorMovieOther1Path,
            EmulatorMovieOther2Path = _state.Config.EmulatorMovieOther2Path,
            EmulatorDemoMoviesPath = _state.Config.EmulatorDemoMoviesPath,
            CategoryLogoPath = _state.Config.CategoryLogosPath,
            CategoryImageOther1Path = _state.Config.CategoryImageOther1Path,
            CategoryImageOther2Path = _state.Config.CategoryImageOther2Path,
            CategoryMovieOther1Path = _state.Config.CategoryMovieOther1Path,
            CategoryMovieOther2Path = _state.Config.CategoryMovieOther2Path,
            CategoryDemoMoviesPath = _state.Config.CategoryDemoMoviesPath,
            UseSnapForMovie = _state.Config.UseSnapForMovie,
            UseMovieForSnap = _state.Config.UseMovieForSnap,
            ImageExtensions = _state.Config.ImageExtensions,
            MovieExtensions = _state.Config.MovieExtensions,
            ModelExtensions = _state.Config.ModelExtensions,
            ModelExtensionOrder = _state.Config.ModelExtensionOrder
        };
    }

    private Bitmap? GetBitmap(string path)
    {
        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch
        {
            return null;
        }

        if (_bitmapCache.TryGetValue(fullPath, out Bitmap? cached))
        {
            return cached;
        }

        Bitmap? bitmap = null;
        try
        {
            if (File.Exists(fullPath))
            {
                bitmap = new Bitmap(fullPath);
            }
        }
        catch
        {
            bitmap = null;
        }

        _bitmapCache[fullPath] = bitmap;
        return bitmap;
    }

    private static double ResolveOpacity(UIObject obj)
    {
        float opacity = obj switch
        {
            UIImage image => image.Opacity,
            UIMovie movie => movie.Opacity,
            UIShape shape => shape.Opacity,
            _ => obj.SceneParams.Opacity
        };
        return Math.Clamp(opacity, 0.0f, 1.0f);
    }

    private static Stretch ResolveStretch(UiAspectConstraint aspectConstraint)
        => aspectConstraint switch
        {
            UiAspectConstraint.None => Stretch.Fill,
            _ => Stretch.Uniform
        };
}
