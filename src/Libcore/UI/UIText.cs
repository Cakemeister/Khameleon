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
using Khameleon.LibCore.Animation;
using Khameleon.LibCore.Games;
using Khameleon.LibCore.Input;
using Khameleon.LibCore.Images;

namespace Khameleon.LibCore.UI;

public sealed class UIText : UIObject
{
    private string _lastResolvedImagePath = string.Empty;

    private string _lastResolvedImageKey = string.Empty;

    public string Subtype = string.Empty;
    public string Text = string.Empty;
    public string Template = string.Empty;
    public string FontName = "Segoe UI";
    public float FontSize = 18;
    public TextStyle FontStyle = TextStyle.Regular;
    public bool Italic;
    public bool Underline;
    public TextAlignment Alignment = TextAlignment.Left;
    public KHColor ForeColor = KHColor.White;
    public KHColor? BackColor;
    public bool HasShadow;
    public int ShadowDirection = 3;
    public int ShadowDepth = 3;
    // Faux 3D extrusion: the text is stacked ExtrudeDepth pixels back toward ExtrudeDirection (same
    // 1-8 compass codes as ShadowDirection), each layer darker, so it reads as solid lettering with depth.
    // 0 = flat text.
    public int ExtrudeDepth;
    public int ExtrudeDirection = 4;
    public TextBindingKind BindingKind = TextBindingKind.None;
    public bool UseImageIfAvailable;
    public string ResolvedImagePath = string.Empty;
    public UIText CreateRuntimeClone(
        UiTextRuntimeContext context,
        Skin templateSkin,
        EventCode activeAnimationEventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        TimeSpan triggeredAnimationStepDurationOverride)
    {
        GameEntry? gameEntry = ResolveRuntimeGameEntry(context);
        UIText text = new UIText
        {
            Subtype = Subtype,
            FontName = FontName,
            FontSize = FontSize,
            FontStyle = FontStyle,
            Italic = Italic,
            Underline = Underline,
            Alignment = Alignment,
            ForeColor = ForeColor,
            BackColor = BackColor,
            HasShadow = HasShadow,
            ShadowDirection = ShadowDirection,
            ShadowDepth = ShadowDepth,
            ExtrudeDepth = ExtrudeDepth,
            ExtrudeDirection = ExtrudeDirection,
            Template = Template,
            BindingKind = BindingKind,
            UseImageIfAvailable = UseImageIfAvailable
        };

        text.CopySharedPropertiesFrom(this);
        text.Text = ResolveRuntimeText(context);
        UpdateRuntimeState(context, gameEntry);
        text.ResolvedImagePath = ResolvedImagePath;
        text.ApplyRuntimeAnimations(this, templateSkin, activeAnimationEventCode, activeAnimationStartedTicks, frameTicks, triggeredAnimationStepDurationOverride);
        return text;
    }

    public string ResolveRuntimeText(UiTextRuntimeContext context)
    {
        string subtype = NormalizeToken(Subtype);
        GameEntry? gameEntry = ResolveRuntimeGameEntry(context);
        GameEntry? emulatorEntry = ResolveRuntimeEmulatorEntry(context);
        GameEntry? categoryEntry = ResolveRuntimeCategoryEntry(context);

        return BindingKind switch
        {
            TextBindingKind.Static => Text,
            TextBindingKind.Template => ExpandTemplate(
                string.IsNullOrWhiteSpace(Template) ? Text : Template,
                GameDisplayText.GetEmulatorText(emulatorEntry, context.CurrentEmulator),
                GameDisplayText.GetCategoryText(categoryEntry, context.CurrentCategory),
                gameEntry,
                context.Games,
                context.Emulators,
                context.Categories,
                context.Now,
                context.TotalGameCount,
                context.SearchText,
                context.ActiveFilter,
                context.ActiveImageTab),
            TextBindingKind.CurrentEmulator => GameDisplayText.GetEmulatorText(emulatorEntry, context.CurrentEmulator) ?? Text,
            TextBindingKind.CurrentCategory => GameDisplayText.GetCategoryText(categoryEntry, context.CurrentCategory) ?? Text,
            TextBindingKind.CurrentGameName => gameEntry?.GameName ?? Text,
            TextBindingKind.CurrentGameDescription => GameDisplayText.GetGameText(gameEntry) ?? Text,
            _ => subtype switch
            {
                "description" or "gamedescription" => GameDisplayText.GetGameText(gameEntry),
                "name" or "gamename" => gameEntry?.GameName ?? Text,
                "cloneof" => gameEntry?.CloneOf ?? string.Empty,
                "manufacturer" => gameEntry?.Manufacturer ?? string.Empty,
                "year" => gameEntry is null ? string.Empty : FormatNonNegativeNumber(gameEntry.Year),
                "catinfo" => gameEntry?.CategoryInfo ?? string.Empty,
                "orientation" => gameEntry?.Orientation ?? string.Empty,
                "screentype" => gameEntry?.ScreenType ?? string.Empty,
                "chdrequired" => gameEntry is null ? string.Empty : GameStatusDisplay.YesNo(IsChdRequired(gameEntry)),
                "xsize" or "horizsize" => gameEntry is null ? string.Empty : FormatNonNegativeNumber(gameEntry.XSize),
                "ysize" or "vertsize" => gameEntry is null ? string.Empty : FormatNonNegativeNumber(gameEntry.YSize),
                "controls" => GameDisplayText.GetControlsText(gameEntry),
                "gameplay" => gameEntry?.GamePlay ?? string.Empty,
                "controllo" => gameEntry?.ControlLayout ?? string.Empty,
                "nosp" => gameEntry is null ? string.Empty : FormatNonNegativeNumber(gameEntry.NumberOfSimultaneousPlayers),
                "buttoncount" or "gamebuttoncount" => gameEntry is null ? string.Empty : FormatNonNegativeNumber(gameEntry.ButtonCount),
                "mnop" => gameEntry is null ? string.Empty : FormatNonNegativeNumber(gameEntry.MaximumNumberOfPlayers),
                "parentstatus" => GameStatusDisplay.ParentStatusLabel(gameEntry),
                "overallstatus" => GameStatusDisplay.OverallLabel(gameEntry),
                "driverstatus" => gameEntry?.DriverStatus ?? string.Empty,
                "graphicsstatus" => GameStatusDisplay.GraphicsLabel(gameEntry),
                "colorstatus" => gameEntry?.ColorStatus ?? string.Empty,
                "soundstatus" => GameStatusDisplay.SoundLabel(gameEntry),
                "emulatortext" => GameDisplayText.GetEmulatorText(emulatorEntry, context.CurrentEmulator),
                "categorytext" => GameDisplayText.GetCategoryText(categoryEntry, context.CurrentCategory),
                "gameindex" => gameEntry is null ? "0" : Math.Max(1, gameEntry.Index + 1).ToString(),
                "gamecount" => context.Games.Items.Count.ToString(),
                "emulatorindex" => emulatorEntry is null ? "0" : Math.Max(1, emulatorEntry.Index + 1).ToString(),
                "emulatorcount" => context.Emulators.Items.Count.ToString(),
                "categoryindex" => categoryEntry is null ? "0" : Math.Max(1, categoryEntry.Index + 1).ToString(),
                "categorycount" => context.Categories.Items.Count.ToString(),
                "currenttimehh12" => context.Now.ToString("hh"),
                "currenttimehh24" => context.Now.ToString("HH"),
                "currenttimemm" => context.Now.ToString("mm"),
                "currenttimess" => context.Now.ToString("ss"),
                "currenttimeampm" => context.Now.ToString("tt"),
                "currentdateyyyy" => context.Now.ToString("yyyy"),
                "currentdateyy" => context.Now.ToString("yy"),
                "currentdatemm" => context.Now.ToString("MM"),
                "currentdatedd" => context.Now.ToString("dd"),
                _ => Text
            }
        };
    }

    private static string NormalizeToken(string value)
    {
        return new string(value.Where(static ch => !char.IsWhiteSpace(ch) && ch != '_').ToArray()).ToLowerInvariant();
    }

    private GameEntry? ResolveRuntimeGameEntry(UiTextRuntimeContext context)
    {
        return UiObjectAnimationState.ResolveAnimatedEntry(
            context.Games,
            this,
            context.AnimationLibrary,
            context.ActiveAnimationEventCode,
            context.ActiveAnimationStartedTicks,
            context.FrameTicks,
            ListOffset,
            context.CurrentGame,
            context.TriggeredAnimationStepDurationOverride);
    }

    private GameEntry? ResolveRuntimeEmulatorEntry(UiTextRuntimeContext context)
    {
        return UiObjectAnimationState.ResolveAnimatedEntry(
            context.Emulators,
            this,
            context.AnimationLibrary,
            context.ActiveAnimationEventCode,
            context.ActiveAnimationStartedTicks,
            context.FrameTicks,
            ListOffset,
            context.Emulators.GetCurrentGame(),
            context.TriggeredAnimationStepDurationOverride);
    }

    private GameEntry? ResolveRuntimeCategoryEntry(UiTextRuntimeContext context)
    {
        return UiObjectAnimationState.ResolveAnimatedEntry(
            context.Categories,
            this,
            context.AnimationLibrary,
            context.ActiveAnimationEventCode,
            context.ActiveAnimationStartedTicks,
            context.FrameTicks,
            ListOffset,
            context.Categories.GetCurrentGame(),
            context.TriggeredAnimationStepDurationOverride);
    }

    private string ResolveRuntimeImagePath(UiTextRuntimeContext context, GameEntry? gameEntry)
    {
        if (!UseImageIfAvailable)
        {
            return string.Empty;
        }

        if (context.AssetResolutionContext is null)
        {
            return string.Empty;
        }

        if (gameEntry is null || string.IsNullOrWhiteSpace(gameEntry.GameName))
        {
            return string.Empty;
        }

        UiAssetResolutionContext resolutionContext = CloneAssetResolutionContext(
            context.AssetResolutionContext,
            gameEntry.GameName);

        string? resolvedPath = ResolveTextImagePathForSource(TextureSourceKind.Marquee, resolutionContext);
        if (!string.IsNullOrWhiteSpace(resolvedPath))
        {
            return resolvedPath;
        }

        resolvedPath = ResolveTextImagePathForSource(TextureSourceKind.Wheel, resolutionContext);
        if (!string.IsNullOrWhiteSpace(resolvedPath))
        {
            return resolvedPath;
        }

        resolvedPath = ResolveTextImagePathForSource(TextureSourceKind.Title, resolutionContext);
        return resolvedPath ?? string.Empty;
    }

    private void UpdateRuntimeState(UiTextRuntimeContext context, GameEntry? gameEntry)
    {
        if (!UseImageIfAvailable)
        {
            ResolvedImagePath = string.Empty;
            _lastResolvedImagePath = string.Empty;
            _lastResolvedImageKey = string.Empty;
            return;
        }

        if (ShouldDelayRender(context.TimeSinceLastInput, context.MediaDelay))
        {
            ResolvedImagePath = _lastResolvedImagePath;
            return;
        }

        string resolutionKey = BuildRuntimeImageResolutionKey(context, gameEntry);
        if (Dirty || !string.Equals(_lastResolvedImageKey, resolutionKey, StringComparison.Ordinal))
        {
            _lastResolvedImagePath = ResolveRuntimeImagePath(context, gameEntry);
            _lastResolvedImageKey = resolutionKey;
            Dirty = false;
        }

        ResolvedImagePath = _lastResolvedImagePath;
    }

    private string BuildRuntimeImageResolutionKey(UiTextRuntimeContext context, GameEntry? gameEntry)
    {
        return string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{NormalizeToken(Subtype)}|{gameEntry?.GameName}|{context.CurrentEmulator}|{context.CurrentCategory}|{ListOffset}|{UseImageIfAvailable}");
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

    private static string? ResolveTextImagePathForSource(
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

    private static string FormatNonNegativeNumber(int value)
    {
        if (value < 0)
        {
            return string.Empty;
        }

        return value.ToString();
    }

    private static bool IsChdRequired(GameEntry entry)
        => ContainsIgnoreCase(entry.CategoryInfo, "chd")
            || ContainsIgnoreCase(entry.RomParameters, "chd");

    private static bool ContainsIgnoreCase(string? value, string needle)
        => !string.IsNullOrWhiteSpace(value)
            && value.Contains(needle, StringComparison.OrdinalIgnoreCase);

    private static string ExpandTemplate(
        string template,
        string? currentEmulator,
        string? currentCategory,
        GameEntry? currentGame,
        GameList games,
        GameList emulators,
        GameList categories,
        DateTime now,
        int totalGameCount,
        string searchText,
        string activeFilter,
        string activeImageTab)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return string.Empty;
        }

        GameEntry? currentEmulatorEntry = emulators.GetCurrentGame();
        GameEntry? currentCategoryEntry = categories.GetCurrentGame();
        Dictionary<string, string> replacements = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["__G_DESCRIPTION__"] = GameDisplayText.GetGameText(currentGame),
            ["__G_ROMNAME__"] = currentGame?.GameName ?? string.Empty,
            ["__G_CLONEOF__"] = currentGame?.CloneOf ?? string.Empty,
            ["__G_MANUFACTURER__"] = currentGame?.Manufacturer ?? string.Empty,
            ["__G_YEAR__"] = currentGame is null ? string.Empty : FormatNonNegativeNumber(currentGame.Year),
            ["__G_CATINFO__"] = currentGame?.CategoryInfo ?? string.Empty,
            ["__G_ORIENTATION__"] = currentGame?.Orientation ?? string.Empty,
            ["__G_SCREENTYPE__"] = currentGame?.ScreenType ?? string.Empty,
            ["__G_CHD_REQUIRED__"] = currentGame is null ? string.Empty : GameStatusDisplay.YesNo(IsChdRequired(currentGame)),
            ["__G_ROMPARAMETERS__"] = currentGame?.RomParameters ?? string.Empty,
            ["__G_HORIZ_SIZE__"] = currentGame is null ? string.Empty : FormatNonNegativeNumber(currentGame.XSize),
            ["__G_VERT_SIZE__"] = currentGame is null ? string.Empty : FormatNonNegativeNumber(currentGame.YSize),
            ["__G_CONTROLS__"] = GameDisplayText.GetControlsText(currentGame),
            ["__G_PARENT_STATUS__"] = GameStatusDisplay.ParentStatusLabel(currentGame),
            ["__G_OVERALL_STATUS__"] = GameStatusDisplay.OverallLabel(currentGame),
            ["__G_DRIVER_STATUS__"] = currentGame?.DriverStatus ?? string.Empty,
            ["__G_GRAPHICS_STATUS__"] = GameStatusDisplay.GraphicsLabel(currentGame),
            ["__G_COLOR_STATUS__"] = currentGame?.ColorStatus ?? string.Empty,
            ["__G_SOUND_STATUS__"] = GameStatusDisplay.SoundLabel(currentGame),
            ["__G_NOSP__"] = currentGame is null ? string.Empty : FormatNonNegativeNumber(currentGame.NumberOfSimultaneousPlayers),
            ["__G_MNOP__"] = currentGame is null ? string.Empty : FormatNonNegativeNumber(currentGame.MaximumNumberOfPlayers),
            ["__G_GAMEPLAY__"] = currentGame?.GamePlay ?? string.Empty,
            ["__G_CONTROLLO__"] = currentGame?.ControlLayout ?? string.Empty,
            ["__G_GAMEINDEX__"] = currentGame is null ? "0" : Math.Max(1, currentGame.Index + 1).ToString(),
            ["__G_GAMECOUNT__"] = games.Items.Count.ToString(),
            ["__G_FILTERED_GAMECOUNT__"] = games.Items.Count.ToString(),
            ["__G_TOTAL_GAMECOUNT__"] = Math.Max(totalGameCount, games.Items.Count).ToString(),
            ["__G_GAME_BUTTON_COUNT__"] = currentGame is null ? string.Empty : FormatNonNegativeNumber(currentGame.ButtonCount),
            ["__UI_SEARCH_TEXT__"] = searchText ?? string.Empty,
            ["__UI_ACTIVE_FILTER__"] = activeFilter ?? string.Empty,
            ["__UI_ACTIVE_IMAGE_TAB__"] = activeImageTab ?? string.Empty,
            ["__E_NAME__"] = currentEmulator ?? string.Empty,
            ["__E_TEXT__"] = currentEmulator ?? string.Empty,
            ["__E_INDEX__"] = currentEmulatorEntry is null ? "0" : Math.Max(1, currentEmulatorEntry.Index + 1).ToString(),
            ["__E_COUNT__"] = emulators.Items.Count.ToString(),
            ["__C_NAME__"] = currentCategory ?? string.Empty,
            ["__C_TEXT__"] = currentCategory ?? string.Empty,
            ["__C_INDEX__"] = currentCategoryEntry is null ? "0" : Math.Max(1, currentCategoryEntry.Index + 1).ToString(),
            ["__C_COUNT__"] = categories.Items.Count.ToString(),
            ["__TIME_HH12__"] = now.ToString("hh"),
            ["__TIME_HH24__"] = now.ToString("HH"),
            ["__TIME_MM__"] = now.ToString("mm"),
            ["__TIME_SS__"] = now.ToString("ss"),
            ["__TIME_AMPM__"] = now.ToString("tt"),
            ["__DATE_YYYY__"] = now.ToString("yyyy"),
            ["__DATE_YY__"] = now.ToString("yy"),
            ["__DATE_MM__"] = now.ToString("MM"),
            ["__DATE_DD__"] = now.ToString("dd"),
            ["__CURRENT_TIME_HH24__"] = now.ToString("HH"),
            ["__CURRENT_TIME_MM__"] = now.ToString("mm"),
            ["__CURRENT_DATE_YYYY__"] = now.ToString("yyyy"),
            ["__CURRENT_DATE_MM__"] = now.ToString("MM"),
            ["__CURRENT_DATE_DD__"] = now.ToString("dd")
        };

        string expanded = template;
        foreach (KeyValuePair<string, string> pair in replacements)
        {
            expanded = expanded.Replace(pair.Key, pair.Value, StringComparison.Ordinal);
        }

        return expanded;
    }
}


