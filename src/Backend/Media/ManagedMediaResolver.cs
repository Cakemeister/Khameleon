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

using System.IO;
using Khameleon.Common.Misc;
using Khameleon.LibCore.Configuration;
using Khameleon.LibCore.Games;
using Khameleon.LibCore.Primitives;
using Khameleon.LibCore.Sound;
using Khameleon.LibCore.UI;
using Khameleon.LibCore.Images;
using Khameleon.LibCore.IO;

namespace Khameleon.Backend.Media;

internal static class ManagedMediaResolver
{
    private static readonly string[] KnownAudioExtensions = [".mp3", ".wav", ".wma", ".aac", ".m4a"];

    public static (string? VideoPath, KHRect? Rect) ResolveVideo(Params libcoreParams, string appRoot, FrontendSnapshot snapshot)
    {
        UIMovie? movieObject = EnumerateVisibleMovies(snapshot).OrderByDescending(GetArea).FirstOrDefault();
        if (movieObject is null)
        {
            return (ResolveConfiguredVideo(libcoreParams, appRoot, snapshot), null);
        }

        TimeSpan timeSinceLastInput = ResolveTimeSinceLastInput(snapshot);
        TimeSpan mediaDelay = ResolveMediaDelay(libcoreParams);
        EnsureMovieRuntimeState(movieObject, libcoreParams, appRoot, snapshot, timeSinceLastInput, mediaDelay);
        if (movieObject.ShouldDelayRender(timeSinceLastInput, mediaDelay))
        {
            return (null, RoundRect(movieObject.Rect));
        }

        string? path = null;
        if (movieObject.CanRenderResolvedAsset())
        {
            path = movieObject.GetResolvedAssetPath();
        }

        if (string.IsNullOrWhiteSpace(path))
        {
            path = ResolveConfiguredVideo(libcoreParams, appRoot, snapshot);
        }

        return (path, RoundRect(movieObject.Rect));
    }

    public static string? ResolveVideoPoster(Params libcoreParams, string appRoot, FrontendSnapshot snapshot)
    {
        UIMovie? movieObject = EnumerateVisibleMovies(snapshot).OrderByDescending(GetArea).FirstOrDefault();
        if (movieObject is null)
        {
            return null;
        }

        TimeSpan timeSinceLastInput = ResolveTimeSinceLastInput(snapshot);
        TimeSpan mediaDelay = ResolveMediaDelay(libcoreParams);
        EnsureMovieRuntimeState(movieObject, libcoreParams, appRoot, snapshot, timeSinceLastInput, mediaDelay);
        if (movieObject.ShouldDelayRender(timeSinceLastInput, mediaDelay))
        {
            return null;
        }

        if (!movieObject.CanRenderFallbackImage())
        {
            return null;
        }

        return movieObject.GetResolvedFallbackImagePath();
    }

    public static string? ResolveBackgroundAudio(Params libcoreParams, string appRoot, FrontendSnapshot snapshot)
    {
        if (libcoreParams.MuteAllSound)
        {
            return null;
        }

        string? soundMapFile = snapshot.Skin?.SoundMapFile;
        if (string.IsNullOrWhiteSpace(soundMapFile))
        {
            return null;
        }

        string soundMapPath = ResolvePath(appRoot, Path.Combine("soundmaps", soundMapFile));
        if (!File.Exists(soundMapPath))
        {
            return null;
        }

        SoundMap soundMap = SoundMapLoader.Load(soundMapPath);
        if (!soundMap.PlayBackgroundMusic || string.IsNullOrWhiteSpace(soundMap.PlaylistFileName))
        {
            return null;
        }

        foreach (string playlistEntry in ReadPlaylistEntries(ResolvePath(appRoot, soundMap.PlaylistFileName)))
        {
            string candidate = ResolvePath(appRoot, playlistEntry);
            if (File.Exists(candidate) && KnownAudioExtensions.Contains(Path.GetExtension(candidate), StringComparer.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }

        return null;
    }

    public static bool ShouldSuppressGameplayAudio(Params libcoreParams, FrontendSnapshot snapshot)
    {
        if (libcoreParams.MuteAllSound)
        {
            return true;
        }

        if (!libcoreParams.SuppressGameplaySound)
        {
            return false;
        }

        UIMovie? movieObject = EnumerateVisibleMovies(snapshot).OrderByDescending(GetArea).FirstOrDefault();
        return movieObject is not null && IsGameplayMovie(movieObject);
    }

    private static IEnumerable<UIMovie> EnumerateVisibleMovies(FrontendSnapshot snapshot)
    {
        SkinScreen? screen = snapshot.Skin?.CurrentScreen;
        if (screen is null)
        {
            yield break;
        }

        IEnumerable<UIObject> objects = screen.Scene.Entries.Count > 0
            ? screen.Scene.Entries.Select(static entry => entry.Object)
            : screen.Objects;

        if (screen.BackgroundObject is { Visible: true } backgroundObject)
        {
            foreach (UIMovie backgroundMovie in EnumerateMoviesFromObjects([backgroundObject]))
            {
                if (backgroundMovie.Visible)
                {
                    yield return backgroundMovie;
                }
            }
        }

        foreach (UIMovie movie in EnumerateMoviesFromObjects(objects))
        {
            if (!movie.Visible)
            {
                continue;
            }

            yield return movie;
        }
    }

    private static IEnumerable<UIMovie> EnumerateMoviesFromObjects(IEnumerable<UIObject> objects)
    {
        foreach (UIObject obj in objects)
        {
            if (obj is UIGrid grid)
            {
                UIGridCell? selectedCell = grid.GetSelectedCell();
                if (selectedCell?.Content is UIMovie selectedMovie)
                {
                    yield return selectedMovie;
                }

                continue;
            }

            if (obj is UIMovie movie)
            {
                yield return movie;
                continue;
            }

            if (obj is UIShape shape &&
                shape is not UIGrid &&
                shape.TextureAsset.ContentKind == TextureContentKind.Movie)
            {
                yield return CreateMovieFromShape(shape);
                continue;
            }

            if (obj is UIPanel panel)
            {
                foreach (UIMovie panelMovie in EnumerateMoviesFromObjects(panel.Children))
                {
                    yield return panelMovie;
                }

                continue;
            }

            if (obj is UIWindow window)
            {
                foreach (UIMovie windowMovie in EnumerateMoviesFromObjects(window.Children))
                {
                    yield return windowMovie;
                }
            }
        }
    }

    private static int GetArea(UIMovie movie)
    {
        KHRect bounds = RoundRect(movie.Rect);
        return (int)(Math.Max(0f, bounds.Width) * Math.Max(0f, bounds.Height));
    }

    private static bool IsGameplayMovie(UIMovie movie)
        => movie.Asset.SourceKind == TextureSourceKind.Gameplay ||
           string.Equals(movie.Subtype, "Gameplay", StringComparison.OrdinalIgnoreCase) ||
           string.Equals(movie.Asset.SourceToken, "Gameplay", StringComparison.OrdinalIgnoreCase);

    private static KHRect RoundRect(KHRect bounds)
    {
        float left = MathF.Round(bounds.X);
        float top = MathF.Round(bounds.Y);
        float right = MathF.Round(bounds.X + bounds.Width);
        float bottom = MathF.Round(bounds.Y + bounds.Height);
        return KHRect.FromLTRB(left, top, right, bottom);
    }

    private static void EnsureMovieRuntimeState(
        UIMovie movieObject,
        Params libcoreParams,
        string appRoot,
        FrontendSnapshot snapshot,
        TimeSpan timeSinceLastInput,
        TimeSpan mediaDelay)
    {
        UiAssetResolutionContext context = BuildResolutionContext(libcoreParams, appRoot, snapshot);
        movieObject.UpdateRuntimeState(context, timeSinceLastInput, mediaDelay);
    }

    private static UIMovie CreateMovieFromShape(UIShape shape)
    {
        UIMovie movie = new UIMovie
        {
            Subtype = shape.TextureAsset.SourceToken,
            Opacity = shape.Opacity,
            Loop = true,
            IsBackgroundMovie = string.Equals(shape.Name, "BACKGROUND", StringComparison.OrdinalIgnoreCase),
            Asset = shape.TextureAsset.Clone()
        };
        movie.CopySharedPropertiesFrom(shape);
        movie.FixedFileName = string.IsNullOrWhiteSpace(shape.TextureAsset.FixedFileName)
            ? shape.FixedFileName
            : shape.TextureAsset.FixedFileName;
        movie.Name = string.IsNullOrWhiteSpace(shape.Name)
            ? "__SHAPE_MOVIE"
            : $"__SHAPE_MOVIE_{shape.Name}";
        return movie;
    }

    private static UiObjectContext CreateObjectContext(FrontendSnapshot snapshot)
    {
        return new UiObjectContext
        {
            FrontendState = snapshot.AppState,
            CurrentEmulatorText = snapshot.CurrentEmulator ?? string.Empty,
            CurrentCategoryText = snapshot.CurrentCategory ?? string.Empty,
            CurrentGameName = snapshot.SelectedRom ?? string.Empty,
            CurrentGameDescription = snapshot.SelectedGameDescription ?? snapshot.SelectedRom ?? string.Empty
        };
    }

    internal static UiAssetResolutionContext BuildResolutionContext(Params libcoreParams, string appRoot, FrontendSnapshot snapshot)
    {
        return new UiAssetResolutionContext
        {
            AppRoot = appRoot,
            CurrentEmulatorFileName = snapshot.CurrentEmulator ?? string.Empty,
            CurrentCategoryFileName = snapshot.CurrentCategory ?? string.Empty,
            SkinFileName = libcoreParams.SkinFile,
            SelectedRomName = snapshot.SelectedRom ?? string.Empty,
            // Carries the selected game's parent ROM, so a clone without a model of its own uses its parent's.
            CurrentGame = string.IsNullOrWhiteSpace(snapshot.SelectedRom)
                ? null
                : new GameEntry
                {
                    GameName = snapshot.SelectedRom,
                    CloneOf = snapshot.SelectedCloneOf ?? string.Empty
                },
            // The other ROMs in the selected game's family, so a parent can use a model named after a clone.
            CurrentGameCloneNames = snapshot.SelectedCloneNames,
            DefaultSnapsPath = libcoreParams.DefaultSnapsPath,
            DefaultMoviesPath = libcoreParams.DefaultMoviesPath,
            DefaultTitlesPath = libcoreParams.DefaultTitlesPath,
            DefaultMarqueesPath = libcoreParams.DefaultMarqueesPath,
            DefaultCabinetsPath = libcoreParams.DefaultCabinetsPath,
            DefaultFlyersPath = libcoreParams.DefaultFlyersPath,
            DefaultCpanelsPath = libcoreParams.DefaultCpanelsPath,
            DefaultBezelsPath = libcoreParams.DefaultBezelsPath,
            DefaultBoxartsPath = libcoreParams.DefaultBoxartsPath,
            DefaultCoversPath = libcoreParams.DefaultCoversPath,
            DefaultControlsPath = libcoreParams.DefaultControlsPath,
            DefaultModelsPath = libcoreParams.DefaultModelsPath,
            MiscImagesPath = libcoreParams.MiscImagesPath,
            MiscMoviesPath = libcoreParams.MiscMoviesPath,
            EmulatorLogoPath = libcoreParams.EmulatorLogosPath,
            EmulatorImageOther1Path = libcoreParams.EmulatorImageOther1Path,
            EmulatorImageOther2Path = libcoreParams.EmulatorImageOther2Path,
            EmulatorMovieOther1Path = libcoreParams.EmulatorMovieOther1Path,
            EmulatorMovieOther2Path = libcoreParams.EmulatorMovieOther2Path,
            EmulatorDemoMoviesPath = libcoreParams.EmulatorDemoMoviesPath,
            CategoryLogoPath = libcoreParams.CategoryLogosPath,
            CategoryImageOther1Path = libcoreParams.CategoryImageOther1Path,
            CategoryImageOther2Path = libcoreParams.CategoryImageOther2Path,
            CategoryMovieOther1Path = libcoreParams.CategoryMovieOther1Path,
            CategoryMovieOther2Path = libcoreParams.CategoryMovieOther2Path,
            CategoryDemoMoviesPath = libcoreParams.CategoryDemoMoviesPath,
            UseSnapForMovie = libcoreParams.UseSnapForMovie,
            UseMovieForSnap = libcoreParams.UseMovieForSnap,
            ImageExtensions = libcoreParams.ImageExtensions,
            MovieExtensions = libcoreParams.MovieExtensions,
            ModelExtensions = libcoreParams.ModelExtensions,
            ModelExtensionOrder = libcoreParams.ModelExtensionOrder
        };
    }

    private static string? ResolveConfiguredVideo(Params libcoreParams, string appRoot, FrontendSnapshot snapshot)
    {
        if (snapshot.AppState == ApplicationState.Startup && libcoreParams.UseIntroVideo && !string.IsNullOrWhiteSpace(libcoreParams.IntroVideoFilename))
        {
            string path = ResolvePath(appRoot, libcoreParams.IntroVideoFilename);
            if (File.Exists(path))
            {
                return path;
            }
        }

        if (snapshot.AppState == ApplicationState.Shutdown && libcoreParams.UseExitVideo && !string.IsNullOrWhiteSpace(libcoreParams.ExitVideoFilename))
        {
            string path = ResolvePath(appRoot, libcoreParams.ExitVideoFilename);
            if (File.Exists(path))
            {
                return path;
            }
        }

        if (snapshot.AppState == ApplicationState.Launching && libcoreParams.UseLaunchVideo && !string.IsNullOrWhiteSpace(libcoreParams.LaunchVideoFilename))
        {
            string path = ResolvePath(appRoot, libcoreParams.LaunchVideoFilename);
            if (File.Exists(path))
            {
                return path;
            }
        }

        return null;
    }

    // A path from a config, sound map or playlist, as it exists on disk: '\' separators and letter case that
    // differs from the file's are accepted on Linux/macOS too. Unchanged (but separator-normalized) if missing.
    private static string ResolvePath(string appRoot, string value)
    {
        string normalized = CaseInsensitivePath.NormalizeSeparators(value.Trim());
        string combined = Path.IsPathRooted(normalized)
            ? normalized
            : Path.GetFullPath(Path.Combine(appRoot, normalized));
        return CaseInsensitivePath.ResolveFileOrOriginal(combined);
    }

    private static TimeSpan ResolveTimeSinceLastInput(FrontendSnapshot snapshot)
    {
        long elapsedTicks = snapshot.FrameTicks - snapshot.LastInputTicks;
        return TimeSpan.FromMilliseconds(Math.Max(0L, elapsedTicks));
    }

    private static TimeSpan ResolveMediaDelay(Params libcoreParams)
    {
        return TimeSpan.FromMilliseconds(Math.Max(0, libcoreParams.MovieDelay));
    }

    private static IEnumerable<string> ReadPlaylistEntries(string playlistPath)
    {
        if (!File.Exists(playlistPath))
        {
            yield break;
        }

        foreach (string rawLine in File.ReadLines(playlistPath))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith(';'))
            {
                continue;
            }

            yield return line;
        }
    }
}

