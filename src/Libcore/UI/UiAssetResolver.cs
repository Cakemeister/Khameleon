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
using Khameleon.LibCore.Games;
using Khameleon.LibCore.Images;
using Khameleon.LibCore.IO;

namespace Khameleon.LibCore.UI;

public static class UiAssetResolver
{
    private static readonly string[] KnownImageExtensions = [".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp", ".svg", ".swf"];
    private static readonly string[] KnownMovieExtensions = [".avi", ".mpeg", ".mpg", ".mp4", ".wmv", ".mov", ".mkv", ".gif", ".swf"];

    public static string? ResolveImagePath(UIImage image, UiAssetResolutionContext context)
    {
        return ResolveImagePathInternal(image, context, allowMovieFallback: true);
    }

    public static string? ResolveMoviePath(UIMovie movie, UiAssetResolutionContext context)
    {
        return ResolveMoviePathInternal(movie, context, allowImageFallback: true);
    }

    private static string? ResolveImagePathInternal(UIImage image, UiAssetResolutionContext context, bool allowMovieFallback)
    {
        string sourceLabel = BuildSourceLabel(image.Asset.SourceKind, image.Asset.SourceToken, image.Asset.FixedFileName);
        foreach (string candidate in EnumerateImageCandidates(image, context))
        {
            if (TryResolveExistingFile(candidate, out string resolvedCandidate))
            {
                UiAssetResolverDiagnostics.Info($"Image resolved: source={sourceLabel}, rom={ResolveSelectedRomName(image, context)}, path={resolvedCandidate}");
                return resolvedCandidate;
            }
        }

        if (allowMovieFallback && context.UseMovieForSnap)
        {
            UIMovie? movieFallback = CreateMovieFallbackFromImage(image);
            if (movieFallback is not null)
            {
                string? moviePath = ResolveMoviePathInternal(movieFallback, context, allowImageFallback: false);
                if (!string.IsNullOrWhiteSpace(moviePath))
                {
                    UiAssetResolverDiagnostics.Info($"Image not found: source={sourceLabel}, rom={ResolveSelectedRomName(image, context)}, using movie fallback");
                    return moviePath;
                }
            }
        }

        UiAssetResolverDiagnostics.Info($"Image not found: source={sourceLabel}, rom={ResolveSelectedRomName(image, context)}");
        return null;
    }

    private static string? ResolveMoviePathInternal(UIMovie movie, UiAssetResolutionContext context, bool allowImageFallback)
    {
        string sourceLabel = BuildSourceLabel(movie.Asset.SourceKind, movie.Asset.SourceToken, movie.Asset.FixedFileName);
        foreach (string candidate in EnumerateMovieCandidates(movie, context))
        {
            if (TryResolveExistingFile(candidate, out string resolvedCandidate))
            {
                UiAssetResolverDiagnostics.Info($"Movie resolved: source={sourceLabel}, rom={ResolveSelectedRomName(movie, context)}, path={resolvedCandidate}");
                return resolvedCandidate;
            }
        }

        if (!allowImageFallback || !context.UseSnapForMovie)
        {
            UiAssetResolverDiagnostics.Info($"Movie not found: source={sourceLabel}, rom={ResolveSelectedRomName(movie, context)}, fallback=disabled");
            return null;
        }

        UiAssetResolverDiagnostics.Info($"Movie not found: source={sourceLabel}, rom={ResolveSelectedRomName(movie, context)}, trying image fallback");
        return ResolveMovieFallbackImagePath(movie, context);
    }

    public static string? ResolveMovieFallbackImagePath(UIMovie movie, UiAssetResolutionContext context)
    {
        TextureSourceKind fallbackKind = ResolveMovieFallbackKind(movie);
        if (fallbackKind == TextureSourceKind.Unknown)
        {
            return null;
        }

        UIImage fallbackImage = new UIImage
        {
            Name = movie.Name,
            ListOffset = movie.ListOffset,
            Asset = new TextureAsset
            {
                ContentKind = TextureContentKind.Image,
                SourceKind = fallbackKind,
                SourceToken = movie.Subtype,
                FixedFileName = string.Empty,
                ResolvedFileName = string.Empty
            }
        };

        return ResolveImagePathInternal(fallbackImage, context, allowMovieFallback: false);
    }

    public static string? ResolveShapeTexturePath(UIShape shape, UiAssetResolutionContext context)
    {
        if (shape.TextureAsset.ContentKind == TextureContentKind.Movie)
        {
            UIMovie movie = new UIMovie
            {
                Name = shape.Name,
                ListOffset = shape.ListOffset,
                FixedFileName = shape.FixedFileName,
                Subtype = shape.TextureAsset.SourceToken,
                Asset = shape.TextureAsset.Clone()
            };

            return ResolveMoviePath(movie, context);
        }

        if (shape.TextureAsset.ContentKind != TextureContentKind.Image &&
            shape.TextureAsset.ContentKind != TextureContentKind.Svg)
        {
            return null;
        }

        UIImage image = new UIImage
        {
            Name = shape.Name,
            ListOffset = shape.ListOffset,
            FixedFileName = shape.FixedFileName,
            Asset = shape.TextureAsset.Clone()
        };

        return ResolveImagePath(image, context);
    }

    // A still image of the given kind (Snap, Marquee, ...) for the game the object shows, found the same way
    // an Image element of that subtype finds it. Never substitutes a movie: the caller textures a surface
    // with the result. Used for model materials whose texture is a per-game placeholder (__G_SNAP__).
    public static string? ResolveGameImagePath(UIObject sourceObject, TextureSourceKind sourceKind, UiAssetResolutionContext context)
    {
        UIImage image = new UIImage
        {
            Name = sourceObject.Name,
            ListOffset = sourceObject.ListOffset,
            Asset = new TextureAsset
            {
                ContentKind = TextureContentKind.Image,
                SourceKind = sourceKind,
                SourceToken = sourceKind.ToString(),
                FixedFileName = string.Empty,
                ResolvedFileName = string.Empty
            }
        };

        return ResolveImagePathInternal(image, context, allowMovieFallback: false);
    }

    public static string? ResolveShapeModelPath(UIShape shape, UiAssetResolutionContext context)
        => ResolveShapeModelPaths(shape, context).FirstOrDefault();

    public static IReadOnlyList<string> ResolveShapeModelPaths(UIShape shape, UiAssetResolutionContext context)
        => ResolveModelPathsForGame(
            GetShapeModelFixedFileName(shape),
            GetShapeModelSourceLabel(shape),
            context,
            ResolveSelectedRomName(shape, context),
            ResolveCloneOf(shape, context),
            ResolveCloneNames(shape, context));

    // The fixed model file a shape names, if any (the model asset's own name before the shape's).
    public static string GetShapeModelFixedFileName(UIShape shape)
        => !string.IsNullOrWhiteSpace(shape.ModelAsset.FixedFileName)
            ? shape.ModelAsset.FixedFileName
            : shape.FixedFileName;

    // How a shape's model is named in diagnostics.
    public static string GetShapeModelSourceLabel(UIShape shape)
        => !string.IsNullOrWhiteSpace(shape.ModelAsset.FixedFileName)
            ? shape.ModelAsset.FixedFileName
            : !string.IsNullOrWhiteSpace(shape.ModelAsset.SourceToken)
                ? shape.ModelAsset.SourceToken
                : "model";

    // The existing model files for one game, in the order they are tried. Reads only its arguments and the
    // context's AppRoot, DefaultModelsPath, ModelExtensions and ModelExtensionOrder -- never the game list or the
    // selection -- so it can run off the render thread on a context that is not changed meanwhile.
    public static IReadOnlyList<string> ResolveModelPathsForGame(
        string? fixedFileName,
        string sourceLabel,
        UiAssetResolutionContext context,
        string selectedRom,
        string cloneOf,
        IReadOnlyList<string> cloneNames)
    {
        List<string> resolvedCandidates = new();
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        foreach (string candidate in EnumerateModelCandidates(fixedFileName, context, selectedRom, cloneOf, cloneNames))
        {
            if (CaseInsensitivePath.TryResolveFile(candidate, out string existingCandidate) && seen.Add(existingCandidate))
            {
                UiAssetResolverDiagnostics.Info($"Model resolved: source={sourceLabel}, rom={selectedRom}, cloneof={cloneOf}, path={existingCandidate}");
                resolvedCandidates.Add(existingCandidate);
            }
        }

        if (resolvedCandidates.Count == 0)
        {
            UiAssetResolverDiagnostics.Info($"Model not found: source={sourceLabel}, rom={selectedRom}, cloneof={cloneOf}");
        }

        return resolvedCandidates;
    }

    public static string? ResolveParticleImagePath(UIParticleSystem particleSystem, UiAssetResolutionContext context)
    {
        string normalizedParticleType = NormalizeToken(particleSystem.ParticleType);
        if (normalizedParticleType == "image")
        {
            UIImage imageParticle = new UIImage
            {
                Name = particleSystem.Name,
                ListOffset = particleSystem.ListOffset,
                FixedFileName = particleSystem.FixedFileName,
                Asset = CreateParticleImageAsset(particleSystem.ParticleSubtype, particleSystem.FixedFileName)
            };

            return ResolveImagePath(imageParticle, context);
        }

        if (normalizedParticleType == "movie")
        {
            UIMovie movieParticle = new UIMovie
            {
                Name = particleSystem.Name,
                ListOffset = particleSystem.ListOffset,
                FixedFileName = particleSystem.FixedFileName,
                Asset = CreateParticleMovieAsset(particleSystem.ParticleSubtype, particleSystem.FixedFileName)
            };

            return ResolveMovieFallbackImagePath(movieParticle, context);
        }

        if (particleSystem.TextureContentKind == TextureContentKind.Image ||
            particleSystem.TextureContentKind == TextureContentKind.Svg)
        {
            UIImage texturedParticle = new UIImage
            {
                Name = particleSystem.Name,
                ListOffset = particleSystem.ListOffset,
                FixedFileName = particleSystem.FixedFileName,
                Asset = particleSystem.TextureAsset.Clone()
            };

            return ResolveImagePath(texturedParticle, context);
        }

        return null;
    }

    public static string ResolveSelectedRomName(UIObject uiObject, UiAssetResolutionContext context)
    {
        GameEntry? resolvedEntry = ResolveObjectGameEntry(uiObject, context);
        return resolvedEntry is null || string.IsNullOrWhiteSpace(resolvedEntry.GameName)
            ? context.SelectedRomName
            : resolvedEntry.GameName;
    }

    // The clone-of of the game this object shows -- the game at its own list offset, not the selected game.
    public static string ResolveCloneOf(UIObject uiObject, UiAssetResolutionContext context)
    {
        GameEntry? resolvedEntry = ResolveObjectGameEntry(uiObject, context);
        return resolvedEntry is null || string.IsNullOrWhiteSpace(resolvedEntry.GameName)
            ? context.CurrentGame?.CloneOf ?? string.Empty
            : resolvedEntry.CloneOf ?? string.Empty;
    }

    // The other ROMs in the parent/clone family of the game this object shows (see
    // UiAssetResolutionContext.CurrentGameCloneNames). Known only for the selected game.
    public static IReadOnlyList<string> ResolveCloneNames(UIObject uiObject, UiAssetResolutionContext context)
    {
        string selectedRom = ResolveSelectedRomName(uiObject, context);
        return string.Equals(selectedRom, context.SelectedRomName, StringComparison.OrdinalIgnoreCase)
            ? context.CurrentGameCloneNames
            : Array.Empty<string>();
    }

    // The game an object shows: the entry at its ListOffset from the selection (following any running
    // list animation). Null only when there is no game list to index into.
    public static GameEntry? ResolveObjectGameEntry(UIObject uiObject, UiAssetResolutionContext context)
    {
        if (context.Games.Items.Count == 0)
        {
            return null;
        }

        return UiObjectAnimationState.ResolveAnimatedEntry(
            context.Games,
            uiObject,
            context.AnimationLibrary,
            context.ActiveAnimationEventCode,
            context.ActiveAnimationStartedTicks,
            context.FrameTicks,
            uiObject.ListOffset,
            context.CurrentGame,
            context.TriggeredAnimationStepDurationOverride);
    }

    private static IReadOnlyList<string> EnumerateSourceBaseNames(
        TextureSourceKind sourceKind,
        UIObject sourceObject,
        UiAssetResolutionContext context)
    {
        HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static void AddName(HashSet<string> target, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                target.Add(value.Trim());
            }
        }

        bool emulatorScoped = sourceKind is TextureSourceKind.EmulatorImage
            or TextureSourceKind.EmulatorOther1
            or TextureSourceKind.EmulatorOther2
            or TextureSourceKind.EmulatorOther3
            or TextureSourceKind.EmulatorOther4
            or TextureSourceKind.EmulatorMovieOverlay;
        bool categoryScoped = sourceKind is TextureSourceKind.CategoryImage
            or TextureSourceKind.CategoryOther1
            or TextureSourceKind.CategoryOther2
            or TextureSourceKind.CategoryOther3
            or TextureSourceKind.CategoryOther4
            or TextureSourceKind.CategoryMovieOverlay;

        if (emulatorScoped)
        {
            AddName(names, Path.GetFileNameWithoutExtension(context.CurrentEmulatorFileName));
        }
        else if (categoryScoped)
        {
            AddName(names, Path.GetFileNameWithoutExtension(context.CurrentCategoryFileName));
        }
        else
        {
            // Only the game this object shows (and its parent). The selected game's name and clone-of used to
            // be added as further fallbacks, so an offset slot (a -2 or +1 preview) whose own game had no
            // movie or image silently showed the SELECTED game's movie/image instead of its own fallback.
            AddName(names, ResolveSelectedRomName(sourceObject, context));
            AddName(names, ResolveCloneOf(sourceObject, context));
        }

        return [.. names];
    }

    private static IEnumerable<string> EnumerateImageCandidates(UIImage image, UiAssetResolutionContext context)
    {
        string fixedFileName = !string.IsNullOrWhiteSpace(image.Asset.FixedFileName)
            ? image.Asset.FixedFileName
            : image.FixedFileName;
        if (!string.IsNullOrWhiteSpace(fixedFileName))
        {
            yield return ResolvePath(context.AppRoot, fixedFileName);
        }

        // An emulator's own .emu file names its logo (<EmulatorLogoFile>, e.g. mame.emu ->
        // images\logos\mamelogo.png). That explicit choice comes first; the configured logo folder +
        // emulator-name lookup below is only the fallback. Without it an Emulator image showed nothing
        // whenever the logo folder didn't hold a file named after the emulator.
        if (image.Asset.SourceKind == TextureSourceKind.EmulatorImage)
        {
            string emulatorLogoFile = ResolveEmulatorLogoFile(context);
            if (!string.IsNullOrWhiteSpace(emulatorLogoFile))
            {
                yield return ResolvePath(context.AppRoot, emulatorLogoFile);
            }
        }

        IReadOnlyList<string> sourceNames = EnumerateSourceBaseNames(image.Asset.SourceKind, image, context);
        if (sourceNames.Count == 0)
        {
            yield break;
        }

        foreach (string root in EnumerateImageRoots(image.Asset.SourceKind, context))
        {
            foreach (string sourceName in sourceNames)
            {
                foreach (string extension in EnumerateImageExtensions(context))
                {
                    yield return Path.Combine(root, sourceName + extension);
                }
            }
        }
    }

    // The current emulator's .emu file, loaded once and re-checked for changes at most once a second, so the
    // per-frame image and movie lookups that consult its media folders don't read it every time.
    private sealed record CachedEmulator(string Path, DateTime WriteTimeUtc, long CheckedTicks, Emulator? Emulator);

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, CachedEmulator> EmulatorCache =
        new(StringComparer.OrdinalIgnoreCase);

    private const long EmulatorRecheckMilliseconds = 1000;

    private static Emulator? LoadCurrentEmulator(UiAssetResolutionContext context)
    {
        if (string.IsNullOrWhiteSpace(context.CurrentEmulatorFileName))
        {
            return null;
        }

        string emulatorFile = context.CurrentEmulatorFileName.Trim();
        string key = context.AppRoot + "|" + emulatorFile;
        long now = Environment.TickCount64;
        EmulatorCache.TryGetValue(key, out CachedEmulator? cached);
        if (cached is not null && now - cached.CheckedTicks < EmulatorRecheckMilliseconds)
        {
            return cached.Emulator;
        }

        string emulatorPath = Path.IsPathRooted(emulatorFile)
            ? emulatorFile
            : ResolvePath(context.AppRoot, Path.Combine("emulators", Path.GetFileName(emulatorFile)));
        if (!CaseInsensitivePath.TryResolveFile(emulatorPath, out emulatorPath))
        {
            EmulatorCache[key] = new CachedEmulator(string.Empty, default, now, null);
            return null;
        }

        DateTime writeTime = File.GetLastWriteTimeUtc(emulatorPath);
        if (cached is not null &&
            string.Equals(cached.Path, emulatorPath, StringComparison.OrdinalIgnoreCase) &&
            cached.WriteTimeUtc == writeTime)
        {
            EmulatorCache[key] = cached with { CheckedTicks = now };
            return cached.Emulator;
        }

        Emulator emulator = new Emulator();
        Emulator? loaded = emulator.Load(emulatorPath, loadSkinAndGameList: false) ? emulator : null;
        EmulatorCache[key] = new CachedEmulator(emulatorPath, writeTime, now, loaded);
        return loaded;
    }

    private static string ResolveEmulatorLogoFile(UiAssetResolutionContext context)
        => LoadCurrentEmulator(context)?.EmulatorLogoFile.Trim() ?? string.Empty;

    // The current emulator's own folders for a kind of game image (its .emu file's Snap Path, Marquee Path, ...),
    // searched before the Advanced default folders. Blank ones are skipped.
    private static IEnumerable<string> GetEmulatorImageFolders(TextureSourceKind sourceKind, UiAssetResolutionContext context)
    {
        Emulator? emulator = LoadCurrentEmulator(context);
        if (emulator is null)
        {
            yield break;
        }

        switch (sourceKind)
        {
            case TextureSourceKind.Snap:
            case TextureSourceKind.Gameplay:
                yield return emulator.SnapPath;
                break;
            case TextureSourceKind.Marquee:
                yield return emulator.MarqueePath;
                break;
            case TextureSourceKind.Cabinet:
                yield return emulator.CabinetPath;
                break;
            case TextureSourceKind.Flyer:
                yield return emulator.FlyerPath;
                break;
            case TextureSourceKind.Overlay:
                yield return emulator.BezelPath;
                break;
            case TextureSourceKind.Title:
                yield return emulator.TitlePath;
                break;
            case TextureSourceKind.Controls:
                yield return emulator.ControlPath;
                yield return emulator.ControlPanelPath;
                break;
            case TextureSourceKind.Boxart:
                yield return emulator.BoxArtPath;
                break;
            case TextureSourceKind.Cover:
                yield return emulator.CoverPath;
                break;
            case TextureSourceKind.Wheel:
                yield return emulator.WheelPath;
                break;
            case TextureSourceKind.GameOther1:
                yield return emulator.Other1Path;
                break;
            case TextureSourceKind.GameOther2:
                yield return emulator.Other2Path;
                break;
            case TextureSourceKind.GameOther3:
                yield return emulator.Other3Path;
                break;
            case TextureSourceKind.GameOther4:
                yield return emulator.Other4Path;
                break;
            case TextureSourceKind.GameMovieOverlay:
                yield return emulator.MovieOverlayPath;
                break;
            case TextureSourceKind.Particle:
                yield return emulator.ParticlePath;
                break;
        }
    }

    private static IEnumerable<string> EnumerateMovieCandidates(UIMovie movie, UiAssetResolutionContext context)
    {
        string fixedFileName = !string.IsNullOrWhiteSpace(movie.Asset.FixedFileName)
            ? movie.Asset.FixedFileName
            : movie.FixedFileName;
        if (!string.IsNullOrWhiteSpace(fixedFileName))
        {
            yield return ResolvePath(context.AppRoot, fixedFileName);
        }

        IReadOnlyList<string> sourceNames = EnumerateSourceBaseNames(movie.Asset.SourceKind, movie, context);
        if (sourceNames.Count == 0)
        {
            yield break;
        }

        foreach (string root in EnumerateMovieRoots(movie, context))
        {
            foreach (string sourceName in sourceNames)
            {
                foreach (string extension in EnumerateMovieExtensions(context))
                {
                    yield return Path.Combine(root, sourceName + extension);
                }
            }
        }
    }

    private static IEnumerable<string> EnumerateModelCandidates(
        string? fixedFileName,
        UiAssetResolutionContext context,
        string selectedRomName,
        string cloneOf,
        IReadOnlyList<string> cloneNames)
    {
        if (!string.IsNullOrWhiteSpace(fixedFileName) &&
            UIModel.KnownExtensions.Contains(Path.GetExtension(fixedFileName), StringComparer.OrdinalIgnoreCase))
        {
            yield return ResolvePath(context.AppRoot, fixedFileName);
        }

        // A model is found by file name only: the file must be named after the ROM, or after another ROM of its
        // parent/clone family -- a clone uses its parent's model, and a parent (or clone) uses a model named after
        // another clone. The ROM's own name is tried first, then its parent's, then the other clones in list order;
        // within each name the format order applies (.obj, then .3ds, then .w3d unless configured otherwise).
        // The game's own folder (models/<name>/<name>.<ext>) is tried before a file of that name elsewhere.
        foreach (string gameName in EnumerateModelGameNames(selectedRomName, cloneOf, cloneNames))
        {
            foreach (string extension in EnumerateModelExtensions(context))
            {
                foreach (string modelsRoot in EnumerateModelRoots(context))
                {
                    yield return ResolvePath(context.AppRoot, Path.Combine(modelsRoot, gameName, gameName + extension));
                }
            }

            foreach (string candidate in EnumerateExactNamedModelFilesInChildFolders(context, gameName))
            {
                yield return candidate;
            }
        }

        foreach (string defaultModelBase in EnumerateDefaultModelBases(context))
        {
            foreach (string extension in EnumerateModelExtensions(context))
            {
                yield return ResolvePath(context.AppRoot, defaultModelBase + extension);
            }
        }
    }

    private static IEnumerable<string> EnumerateDefaultModelBases(UiAssetResolutionContext context)
    {
        yield return Path.Combine(context.DefaultModelsPath, "default");
        yield return Path.Combine("models", "default", "default");
    }

    private static IEnumerable<string> EnumerateModelRoots(UiAssetResolutionContext context)
    {
        yield return context.DefaultModelsPath;
        if (!string.Equals(context.DefaultModelsPath, "models", StringComparison.OrdinalIgnoreCase))
        {
            yield return "models";
        }
    }

    private static IEnumerable<string> EnumerateExactNamedModelFilesInChildFolders(
        UiAssetResolutionContext context,
        string gameName)
    {
        HashSet<string> seenRoots = new(StringComparer.OrdinalIgnoreCase);
        foreach (string root in EnumerateModelRoots(context).Select(modelsRoot => ResolvePath(context.AppRoot, modelsRoot)))
        {
            if (!seenRoots.Add(root) || !CaseInsensitivePath.TryResolveDirectory(root, out string existingRoot))
            {
                continue;
            }

            string[] childFolders;
            try
            {
                childFolders = Directory.GetDirectories(existingRoot);
            }
            catch
            {
                continue;
            }

            Array.Sort(childFolders, StringComparer.OrdinalIgnoreCase);
            foreach (string extension in EnumerateModelExtensions(context))
            {
                foreach (string childFolder in childFolders)
                {
                    string? candidate;
                    try
                    {
                        candidate = Directory.EnumerateFiles(childFolder)
                            .FirstOrDefault(file =>
                                string.Equals(Path.GetFileNameWithoutExtension(file), gameName, StringComparison.OrdinalIgnoreCase) &&
                                string.Equals(Path.GetExtension(file), extension, StringComparison.OrdinalIgnoreCase));
                    }
                    catch
                    {
                        continue;
                    }

                    if (!string.IsNullOrWhiteSpace(candidate))
                    {
                        yield return candidate;
                    }
                }
            }
        }
    }

    private static IEnumerable<string> EnumerateImageRoots(TextureSourceKind sourceKind, UiAssetResolutionContext context)
    {
        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string candidate in GetImageRootCandidates(sourceKind, context))
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                continue;
            }

            string resolved = ResolvePath(context.AppRoot, candidate);
            if (seen.Add(resolved))
            {
                yield return resolved;
            }
        }
    }

    private static IEnumerable<string> GetImageRootCandidates(TextureSourceKind sourceKind, UiAssetResolutionContext context)
    {
        foreach (string emulatorFolder in GetEmulatorImageFolders(sourceKind, context))
        {
            yield return emulatorFolder;
        }

        switch (sourceKind)
        {
            case TextureSourceKind.Marquee:
                yield return context.DefaultMarqueesPath;
                break;
            case TextureSourceKind.Cabinet:
                yield return context.DefaultCabinetsPath;
                break;
            case TextureSourceKind.Flyer:
                yield return context.DefaultFlyersPath;
                break;
            case TextureSourceKind.Snap:
            case TextureSourceKind.Gameplay:
                yield return context.DefaultSnapsPath;
                break;
            case TextureSourceKind.Overlay:
                yield return context.DefaultBezelsPath;
                break;
            case TextureSourceKind.Title:
                yield return context.DefaultTitlesPath;
                break;
            case TextureSourceKind.Controls:
                yield return context.DefaultControlsPath;
                yield return context.DefaultCpanelsPath;
                break;
            case TextureSourceKind.Boxart:
                yield return context.DefaultBoxartsPath;
                break;
            case TextureSourceKind.Cover:
                yield return context.DefaultCoversPath;
                break;
            case TextureSourceKind.CategoryImage:
                yield return context.CategoryLogoPath;
                break;
            case TextureSourceKind.EmulatorImage:
                yield return context.EmulatorLogoPath;
                break;
            case TextureSourceKind.Wheel:
                foreach (string wheelRoot in GetHyperSpinImageCandidates(context, "Wheel"))
                {
                    yield return wheelRoot;
                }

                yield return context.DefaultMarqueesPath;
                yield return context.EmulatorLogoPath;
                break;
            case TextureSourceKind.GameOther1:
                foreach (string artworkRoot in GetHyperSpinImageCandidates(context, "Artwork1"))
                {
                    yield return artworkRoot;
                }

                yield return Path.Combine(context.MiscImagesPath, "gameother1");
                break;
            case TextureSourceKind.GameOther2:
                foreach (string artworkRoot in GetHyperSpinImageCandidates(context, "Artwork2"))
                {
                    yield return artworkRoot;
                }

                yield return Path.Combine(context.MiscImagesPath, "gameother2");
                break;
            case TextureSourceKind.GameOther3:
                foreach (string artworkRoot in GetHyperSpinImageCandidates(context, "Artwork3"))
                {
                    yield return artworkRoot;
                }

                yield return Path.Combine(context.MiscImagesPath, "gameother3");
                break;
            case TextureSourceKind.GameOther4:
                foreach (string artworkRoot in GetHyperSpinImageCandidates(context, "Artwork4"))
                {
                    yield return artworkRoot;
                }

                yield return Path.Combine(context.MiscImagesPath, "gameother4");
                break;
            case TextureSourceKind.EmulatorOther1:
                yield return context.EmulatorImageOther1Path;
                yield return Path.Combine(context.MiscImagesPath, "emulatorother1");
                break;
            case TextureSourceKind.EmulatorOther2:
                yield return context.EmulatorImageOther2Path;
                yield return Path.Combine(context.MiscImagesPath, "emulatorother2");
                break;
            case TextureSourceKind.EmulatorOther3:
                yield return Path.Combine(context.MiscImagesPath, "emulatorother3");
                break;
            case TextureSourceKind.EmulatorOther4:
                yield return Path.Combine(context.MiscImagesPath, "emulatorother4");
                break;
            case TextureSourceKind.CategoryOther1:
                yield return context.CategoryImageOther1Path;
                yield return Path.Combine(context.MiscImagesPath, "categoryother1");
                break;
            case TextureSourceKind.CategoryOther2:
                yield return context.CategoryImageOther2Path;
                yield return Path.Combine(context.MiscImagesPath, "categoryother2");
                break;
            case TextureSourceKind.CategoryOther3:
                yield return Path.Combine(context.MiscImagesPath, "categoryother3");
                break;
            case TextureSourceKind.CategoryOther4:
                yield return Path.Combine(context.MiscImagesPath, "categoryother4");
                break;
            case TextureSourceKind.GameMovieOverlay:
            case TextureSourceKind.EmulatorMovieOverlay:
            case TextureSourceKind.CategoryMovieOverlay:
                yield return context.DefaultBezelsPath;
                break;
            case TextureSourceKind.Particle:
                yield return Path.Combine(context.MiscImagesPath, "particles");
                break;
        }

        // A recognised kind looks only in its own folders. This used to fall through for every kind to the
        // titles/boxarts/covers/controls/cpanels/logos folders, so a game with no snap showed its CONTROL
        // PANEL (or title, box art, ...) in a gameplay slot instead of the skin's real fallback or nothing.
        // Only an element whose kind couldn't be identified still searches the general folders.
        if (sourceKind != TextureSourceKind.Unknown)
        {
            yield break;
        }

        string[] fallbackRoots =
        [
            context.DefaultTitlesPath,
            context.DefaultBoxartsPath,
            context.DefaultCoversPath,
            context.DefaultControlsPath,
            context.DefaultCpanelsPath,
            context.EmulatorLogoPath,
            context.EmulatorImageOther1Path,
            context.EmulatorImageOther2Path,
            context.CategoryLogoPath,
            context.CategoryImageOther1Path,
            context.CategoryImageOther2Path,
            context.MiscImagesPath
        ];

        foreach (string fallbackRoot in fallbackRoots)
        {
            yield return fallbackRoot;
        }
    }

    private static IEnumerable<string> EnumerateMovieRoots(UIMovie movie, UiAssetResolutionContext context)
    {
        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string emulatorBase = Path.GetFileNameWithoutExtension(context.CurrentEmulatorFileName);

        foreach (string candidate in GetMovieRootCandidates(movie.Asset.SourceKind, context, emulatorBase))
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                continue;
            }

            string resolved = ResolvePath(context.AppRoot, candidate);
            if (seen.Add(resolved))
            {
                yield return resolved;
            }
        }
    }

    private static TextureSourceKind ResolveMovieFallbackKind(UIMovie movie)
    {
        string subtype = NormalizeToken(movie.Subtype);
        return subtype switch
        {
            "gameplay" => TextureSourceKind.Snap,
            "emulatordemo" => TextureSourceKind.EmulatorImage,
            "categorydemo" => TextureSourceKind.CategoryImage,
            "gameother1" => TextureSourceKind.GameOther1,
            "gameother2" => TextureSourceKind.GameOther2,
            "gameother3" => TextureSourceKind.GameOther3,
            "gameother4" => TextureSourceKind.GameOther4,
            "emulatorother1" => TextureSourceKind.EmulatorOther1,
            "emulatorother2" => TextureSourceKind.EmulatorOther2,
            "emulatorother3" => TextureSourceKind.EmulatorOther3,
            "emulatorother4" => TextureSourceKind.EmulatorOther4,
            "categoryother1" => TextureSourceKind.CategoryOther1,
            "categoryother2" => TextureSourceKind.CategoryOther2,
            "categoryother3" => TextureSourceKind.CategoryOther3,
            "categoryother4" => TextureSourceKind.CategoryOther4,
            "gamemovieoverlay" => TextureSourceKind.GameMovieOverlay,
            "emulatormovieoverlay" => TextureSourceKind.EmulatorMovieOverlay,
            "categorymovieoverlay" => TextureSourceKind.CategoryMovieOverlay,
            _ => TextureSourceKind.Unknown
        };
    }

    private static UIMovie? CreateMovieFallbackFromImage(UIImage image)
    {
        TextureSourceKind fallbackKind = ResolveImageFallbackMovieKind(image.Asset.SourceKind, image.Asset.SourceToken);
        if (fallbackKind == TextureSourceKind.Unknown)
        {
            return null;
        }

        string sourceToken = !string.IsNullOrWhiteSpace(image.Asset.SourceToken)
            ? image.Asset.SourceToken
            : image.Subtype;
        if (string.IsNullOrWhiteSpace(sourceToken))
        {
            sourceToken = fallbackKind switch
            {
                TextureSourceKind.Gameplay => "Gameplay",
                TextureSourceKind.EmulatorImage => "EmulatorDemo",
                TextureSourceKind.CategoryImage => "CategoryDemo",
                _ => string.Empty
            };
        }

        UIMovie movie = new UIMovie
        {
            Name = image.Name,
            ListOffset = image.ListOffset,
            FixedFileName = image.FixedFileName,
            Subtype = sourceToken,
            Asset = new TextureAsset
            {
                ContentKind = TextureContentKind.Movie,
                SourceKind = fallbackKind,
                SourceToken = sourceToken,
                FixedFileName = image.Asset.FixedFileName,
                ResolvedFileName = string.Empty
            }
        };
        movie.CopySharedPropertiesFrom(image);
        movie.Opacity = image.Opacity;
        movie.DelayWhenScrolling = image.DelayWhenScrolling;
        movie.Loop = true;
        return movie;
    }

    private static TextureSourceKind ResolveImageFallbackMovieKind(TextureSourceKind sourceKind, string sourceToken)
    {
        if (sourceKind != TextureSourceKind.Unknown)
        {
            return sourceKind switch
            {
                TextureSourceKind.Snap => TextureSourceKind.Gameplay,
                TextureSourceKind.Gameplay => TextureSourceKind.Gameplay,
                TextureSourceKind.EmulatorImage => TextureSourceKind.EmulatorImage,
                TextureSourceKind.CategoryImage => TextureSourceKind.CategoryImage,
                TextureSourceKind.GameOther1 => TextureSourceKind.GameOther1,
                TextureSourceKind.GameOther2 => TextureSourceKind.GameOther2,
                TextureSourceKind.GameOther3 => TextureSourceKind.GameOther3,
                TextureSourceKind.GameOther4 => TextureSourceKind.GameOther4,
                TextureSourceKind.EmulatorOther1 => TextureSourceKind.EmulatorOther1,
                TextureSourceKind.EmulatorOther2 => TextureSourceKind.EmulatorOther2,
                TextureSourceKind.EmulatorOther3 => TextureSourceKind.EmulatorOther3,
                TextureSourceKind.EmulatorOther4 => TextureSourceKind.EmulatorOther4,
                TextureSourceKind.CategoryOther1 => TextureSourceKind.CategoryOther1,
                TextureSourceKind.CategoryOther2 => TextureSourceKind.CategoryOther2,
                TextureSourceKind.CategoryOther3 => TextureSourceKind.CategoryOther3,
                TextureSourceKind.CategoryOther4 => TextureSourceKind.CategoryOther4,
                TextureSourceKind.GameMovieOverlay => TextureSourceKind.GameMovieOverlay,
                TextureSourceKind.EmulatorMovieOverlay => TextureSourceKind.EmulatorMovieOverlay,
                TextureSourceKind.CategoryMovieOverlay => TextureSourceKind.CategoryMovieOverlay,
                _ => TextureSourceKind.Unknown
            };
        }

        string normalizedToken = NormalizeToken(sourceToken);
        return normalizedToken switch
        {
            "snap" => TextureSourceKind.Gameplay,
            "gameplay" => TextureSourceKind.Gameplay,
            "emulator" or "emulatorimage" or "emulatordemo" => TextureSourceKind.EmulatorImage,
            "category" or "categoryimage" or "categorydemo" => TextureSourceKind.CategoryImage,
            "gameother1" => TextureSourceKind.GameOther1,
            "gameother2" => TextureSourceKind.GameOther2,
            "gameother3" => TextureSourceKind.GameOther3,
            "gameother4" => TextureSourceKind.GameOther4,
            "emulatorother1" => TextureSourceKind.EmulatorOther1,
            "emulatorother2" => TextureSourceKind.EmulatorOther2,
            "emulatorother3" => TextureSourceKind.EmulatorOther3,
            "emulatorother4" => TextureSourceKind.EmulatorOther4,
            "categoryother1" => TextureSourceKind.CategoryOther1,
            "categoryother2" => TextureSourceKind.CategoryOther2,
            "categoryother3" => TextureSourceKind.CategoryOther3,
            "categoryother4" => TextureSourceKind.CategoryOther4,
            "gamemovieoverlay" => TextureSourceKind.GameMovieOverlay,
            "emulatormovieoverlay" => TextureSourceKind.EmulatorMovieOverlay,
            "categorymovieoverlay" => TextureSourceKind.CategoryMovieOverlay,
            _ => TextureSourceKind.Unknown
        };
    }

    private static TextureAsset CreateParticleImageAsset(string subtype, string fixedFileName)
    {
        return new TextureAsset
        {
            ContentKind = TextureContentKind.Image,
            SourceKind = ResolveTextureSourceKind(subtype, fixedFileName),
            SourceToken = subtype.Trim(),
            FixedFileName = fixedFileName.Trim(),
            ResolvedFileName = fixedFileName.Trim()
        };
    }

    private static TextureAsset CreateParticleMovieAsset(string subtype, string fixedFileName)
    {
        return new TextureAsset
        {
            ContentKind = TextureContentKind.Movie,
            SourceKind = ResolveTextureSourceKind(subtype, fixedFileName),
            SourceToken = subtype.Trim(),
            FixedFileName = fixedFileName.Trim(),
            ResolvedFileName = fixedFileName.Trim()
        };
    }

    public static TextureSourceKind ResolveTextureSourceKind(string subtype, string fixedFileName)
    {
        if (!string.IsNullOrWhiteSpace(fixedFileName))
        {
            return TextureSourceKind.StaticFile;
        }

        return NormalizeToken(subtype) switch
        {
            "gameplay" => TextureSourceKind.Gameplay,
            "marquee" => TextureSourceKind.Marquee,
            "cabinet" => TextureSourceKind.Cabinet,
            "flyer" => TextureSourceKind.Flyer,
            "snapshot" => TextureSourceKind.Snap,
            "snap" => TextureSourceKind.Snap,
            "overlay" => TextureSourceKind.Overlay,
            "snapoverlay" => TextureSourceKind.Overlay,
            "title" => TextureSourceKind.Title,
            "controls" => TextureSourceKind.Controls,
            "controlpanel" => TextureSourceKind.Controls,
            "cpanel" => TextureSourceKind.Controls,
            "boxart" => TextureSourceKind.Boxart,
            "cover" => TextureSourceKind.Cover,
            "wheel" => TextureSourceKind.Wheel,
            "emulator" => TextureSourceKind.EmulatorImage,
            "emulatorimage" => TextureSourceKind.EmulatorImage,
            "categoryimage" => TextureSourceKind.CategoryImage,
            "category" => TextureSourceKind.CategoryImage,
            "gameother1" => TextureSourceKind.GameOther1,
            "gameother2" => TextureSourceKind.GameOther2,
            "gameother3" => TextureSourceKind.GameOther3,
            "gameother4" => TextureSourceKind.GameOther4,
            "emulatorother1" => TextureSourceKind.EmulatorOther1,
            "emulatorother2" => TextureSourceKind.EmulatorOther2,
            "emulatorother3" => TextureSourceKind.EmulatorOther3,
            "emulatorother4" => TextureSourceKind.EmulatorOther4,
            "categoryother1" => TextureSourceKind.CategoryOther1,
            "categoryother2" => TextureSourceKind.CategoryOther2,
            "categoryother3" => TextureSourceKind.CategoryOther3,
            "categoryother4" => TextureSourceKind.CategoryOther4,
            "gamemovieoverlay" => TextureSourceKind.GameMovieOverlay,
            "emulatormovieoverlay" => TextureSourceKind.EmulatorMovieOverlay,
            "categorymovieoverlay" => TextureSourceKind.CategoryMovieOverlay,
            "particle" => TextureSourceKind.Particle,
            _ => TextureSourceKind.Unknown
        };
    }

    private static IEnumerable<string> GetMovieRootCandidates(
        TextureSourceKind sourceKind,
        UiAssetResolutionContext context,
        string emulatorBase)
    {
        // A game's own movie: the current emulator's Movie Path first, then the default movies folder.
        if (sourceKind is TextureSourceKind.Snap or TextureSourceKind.Gameplay or TextureSourceKind.Unknown &&
            LoadCurrentEmulator(context) is Emulator emulator)
        {
            yield return emulator.MoviePath;
        }

        yield return context.DefaultMoviesPath;

        if (!string.IsNullOrWhiteSpace(emulatorBase))
        {
            yield return Path.Combine("movies", emulatorBase);
        }

        switch (sourceKind)
        {
            case TextureSourceKind.EmulatorImage:
                yield return context.EmulatorDemoMoviesPath;
                break;
            case TextureSourceKind.CategoryImage:
                yield return context.CategoryDemoMoviesPath;
                break;
            case TextureSourceKind.GameOther1:
                yield return Path.Combine(context.MiscMoviesPath, "gameother1");
                break;
            case TextureSourceKind.GameOther2:
                yield return Path.Combine(context.MiscMoviesPath, "gameother2");
                break;
            case TextureSourceKind.GameOther3:
                yield return Path.Combine(context.MiscMoviesPath, "gameother3");
                break;
            case TextureSourceKind.GameOther4:
                yield return Path.Combine(context.MiscMoviesPath, "gameother4");
                break;
            case TextureSourceKind.EmulatorOther1:
                yield return context.EmulatorMovieOther1Path;
                yield return Path.Combine(context.MiscMoviesPath, "emulatorother1");
                break;
            case TextureSourceKind.EmulatorOther2:
                yield return context.EmulatorMovieOther2Path;
                yield return Path.Combine(context.MiscMoviesPath, "emulatorother2");
                break;
            case TextureSourceKind.EmulatorOther3:
                yield return Path.Combine(context.MiscMoviesPath, "emulatorother3");
                break;
            case TextureSourceKind.EmulatorOther4:
                yield return Path.Combine(context.MiscMoviesPath, "emulatorother4");
                break;
            case TextureSourceKind.CategoryOther1:
                yield return context.CategoryMovieOther1Path;
                yield return Path.Combine(context.MiscMoviesPath, "categoryother1");
                break;
            case TextureSourceKind.CategoryOther2:
                yield return context.CategoryMovieOther2Path;
                yield return Path.Combine(context.MiscMoviesPath, "categoryother2");
                break;
            case TextureSourceKind.CategoryOther3:
                yield return Path.Combine(context.MiscMoviesPath, "categoryother3");
                break;
            case TextureSourceKind.CategoryOther4:
                yield return Path.Combine(context.MiscMoviesPath, "categoryother4");
                break;
            case TextureSourceKind.GameMovieOverlay:
                yield return Path.Combine(context.MiscMoviesPath, "gamemovieoverlay");
                break;
            case TextureSourceKind.EmulatorMovieOverlay:
                yield return Path.Combine(context.MiscMoviesPath, "emulatormovieoverlay");
                break;
            case TextureSourceKind.CategoryMovieOverlay:
                yield return Path.Combine(context.MiscMoviesPath, "categorymovieoverlay");
                break;
            case TextureSourceKind.Particle:
                yield return Path.Combine(context.MiscMoviesPath, "particles");
                break;
        }

        yield return context.EmulatorDemoMoviesPath;
        yield return context.CategoryDemoMoviesPath;
        yield return context.MiscMoviesPath;
    }

    private static IEnumerable<string> EnumerateImageExtensions(UiAssetResolutionContext context)
    {
        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string extension in context.ImageExtensions)
        {
            string normalized = NormalizeExtension(extension);
            if (seen.Add(normalized))
            {
                yield return normalized;
            }
        }

        foreach (string extension in KnownImageExtensions)
        {
            if (seen.Add(extension))
            {
                yield return extension;
            }
        }
    }

    private static IEnumerable<string> EnumerateMovieExtensions(UiAssetResolutionContext context)
    {
        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string extension in context.MovieExtensions)
        {
            string normalized = NormalizeExtension(extension);
            if (seen.Add(normalized))
            {
                yield return normalized;
            }
        }

        foreach (string extension in KnownMovieExtensions)
        {
            if (seen.Add(extension))
            {
                yield return extension;
            }
        }
    }

    private static IEnumerable<string> EnumerateModelExtensions(UiAssetResolutionContext context)
        => UIModel.EnumerateExtensionOrder(context.ModelExtensionOrder, context.ModelExtensions);

    private static bool IsTruthyEnvironmentVariable(string variableName)
    {
        string? value = Environment.GetEnvironmentVariable(variableName);
        return !string.IsNullOrWhiteSpace(value) &&
            !value.Equals("0", StringComparison.OrdinalIgnoreCase) &&
            !value.Equals("false", StringComparison.OrdinalIgnoreCase) &&
            !value.Equals("no", StringComparison.OrdinalIgnoreCase) &&
            !value.Equals("off", StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<string> EnumerateModelGameNames(
        string selectedRomName,
        string cloneOf,
        IReadOnlyList<string> cloneNames)
    {
        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(selectedRomName) && seen.Add(selectedRomName))
        {
            yield return selectedRomName;
        }

        if (!string.IsNullOrWhiteSpace(cloneOf) && seen.Add(cloneOf))
        {
            yield return cloneOf;
        }

        foreach (string cloneName in cloneNames)
        {
            if (!string.IsNullOrWhiteSpace(cloneName) && seen.Add(cloneName))
            {
                yield return cloneName;
            }
        }
    }

    private static string ResolvePath(string appRoot, string value)
    {
        string expanded = ConfiguredPath.ExpandPath(value, appRoot);
        if (expanded.Length == 0)
        {
            return Path.GetFullPath(appRoot);
        }

        if (Path.IsPathRooted(expanded))
        {
            string rootedPath = Path.GetFullPath(expanded);
            if (CaseInsensitivePath.TryResolveFile(rootedPath, out string existingRooted) ||
                CaseInsensitivePath.TryResolveDirectory(rootedPath, out existingRooted))
            {
                return existingRooted;
            }

            // Legacy skins may provide rooted-looking values such as "\frontends\...".
            // If that root isn't valid on the current machine, treat it as app-root relative.
            string trimmed = expanded.TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (trimmed.Length > 0)
            {
                string appRelative = Path.GetFullPath(Path.Combine(appRoot, trimmed));
                if (CaseInsensitivePath.TryResolveFile(appRelative, out string existingRelative) ||
                    CaseInsensitivePath.TryResolveDirectory(appRelative, out existingRelative))
                {
                    return existingRelative;
                }
            }

            return rootedPath;
        }

        return Path.GetFullPath(Path.Combine(appRoot, expanded));
    }

    // Images and movies named by skins and lists may differ in case (and use '\' separators) from the files
    // on disk; see CaseInsensitivePath.
    private static bool TryResolveExistingFile(string candidatePath, out string resolvedPath)
        => CaseInsensitivePath.TryResolveFile(candidatePath, out resolvedPath);

    private static string NormalizeExtension(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return value.StartsWith(".", StringComparison.Ordinal) ? value : "." + value;
    }

    private static IEnumerable<string> GetHyperSpinImageCandidates(
        UiAssetResolutionContext context,
        string imageFolderName)
    {
        if (string.IsNullOrWhiteSpace(context.SkinFileName))
        {
            yield break;
        }

        string skinBaseName = Path.GetFileNameWithoutExtension(context.SkinFileName);
        string emulatorBaseName = Path.GetFileNameWithoutExtension(context.CurrentEmulatorFileName);
        if (string.IsNullOrWhiteSpace(skinBaseName) || string.IsNullOrWhiteSpace(emulatorBaseName))
        {
            yield break;
        }

        string upperEmulatorName = emulatorBaseName.ToUpperInvariant();
        yield return Path.Combine("saved", "skins", skinBaseName, "Media", upperEmulatorName, "Images", imageFolderName);
        yield return Path.Combine("saved", "skins", skinBaseName, "Media", emulatorBaseName, "Images", imageFolderName);
    }

    private static string BuildSourceLabel(
        TextureSourceKind sourceKind,
        string sourceToken,
        string fixedFileName)
    {
        if (!string.IsNullOrWhiteSpace(fixedFileName))
        {
            return fixedFileName;
        }

        if (!string.IsNullOrWhiteSpace(sourceToken))
        {
            return sourceToken;
        }

        return sourceKind.ToString();
    }

    private static string NormalizeToken(string value)
    {
        return new string(value.Where(static character => !char.IsWhiteSpace(character) && character != '_').ToArray()).ToLowerInvariant();
    }
}
