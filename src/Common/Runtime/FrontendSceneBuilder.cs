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

using System.Numerics;
using Khameleon.LibCore.Primitives;
//using Khameleon.LibCore.Models;
using Khameleon.LibCore.Animation;
using Khameleon.LibCore.Configuration;
using Khameleon.LibCore.Games;
using Khameleon.LibCore.Input;
using Khameleon.LibCore.Images;
using Khameleon.LibCore.UI;
using Khameleon.Common.Runtime;

namespace Khameleon.Common.Runtime;

public static class FrontendSceneBuilder
{
    private static string _lastScreenCompositionSignature = string.Empty;

    public static Skin Build(
        Params config,
        ApplicationState appState,
        string? currentEmulator,
        string? currentCategory,
        FrontendPane activePane,
        GameList emulators,
        GameList categories,
        GameList games,
        bool showTextBox,
        string? fpsText,
        string? statusMessage,
        Skin? template,
        EventCode activeAnimationEventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        long lastInputTicks,
        int totalGameCount = 0,
        string searchText = "",
        string activeFilter = "",
        string activeImageTab = "")
    {
        bool showDebugTextBox = showTextBox && config.DebugScreen >= 9;

        if (template is not null && template.Screens.Count > 0)
        {
            return BuildFromTemplate(
                template,
                appState,
                config,
                currentEmulator,
                currentCategory,
                activePane,
                emulators,
                categories,
                games,
                showDebugTextBox,
                fpsText,
                statusMessage,
                activeAnimationEventCode,
                activeAnimationStartedTicks,
                frameTicks,
                lastInputTicks,
                totalGameCount,
                searchText,
                activeFilter,
                activeImageTab);
        }

        int width = Math.Max(800, config.MainScreenXRes);
        int height = Math.Max(600, config.MainScreenYRes);

        Skin skin = new Skin
        {
            SkinFileName = config.SkinFile,
            SoundMapFile = template?.SoundMapFile ?? string.Empty,
            CurrentScreenIndex = 0
        };

        SkinScreen screen = new SkinScreen
        {
            Name = "Main",
            BackgroundColor = Color.FromArgb(12, 16, 22)
        };

        screen.Objects.Add(new UIText
        {
            Name = "Title",
            Text = "Khameleon",
            Rect = new RectangleF(48, 28, width - 96, 52),
            SceneParams = CreateSceneParams(new RectangleF(48, 28, width - 96, 52), 0),
            FontName = "Segoe UI",
            FontSize = 28,
            FontStyle = TextStyle.Bold,
            Alignment = TextAlignment.Left,
            ForeColor = Color.FromArgb(240, 232, 220)
        });

        screen.Objects.Add(new UIText
        {
            Name = "Status",
            Text = $"{currentEmulator ?? "<no emulator>"}   /   {currentCategory ?? "<no category>"}",
            Rect = new RectangleF(52, 82, width - 104, 28),
            SceneParams = CreateSceneParams(new RectangleF(52, 82, width - 104, 28), 5),
            FontName = "Segoe UI",
            FontSize = 12,
            Alignment = TextAlignment.Left,
            ForeColor = Color.FromArgb(170, 180, 190)
        });

        screen.Objects.Add(BuildListPanel(
            GetPanelTitle("Emulators", activePane == FrontendPane.Emulators),
            new RectangleF(48, 132, width * 0.26f, height - 184),
            emulators.Items.Select(static item => item.Description).ToList(),
            FindSelectedIndex(emulators, currentEmulator),
            Color.FromArgb(191, 87, 0)));

        screen.Objects.Add(BuildListPanel(
            GetPanelTitle("Categories", activePane == FrontendPane.Categories),
            new RectangleF(width * 0.31f, 132, width * 0.25f, height - 184),
            categories.Items.Select(static item => item.Description).ToList(),
            FindSelectedIndex(categories, currentCategory),
            Color.FromArgb(0, 132, 116)));

        screen.Objects.Add(BuildListPanel(
            GetPanelTitle("Games", activePane == FrontendPane.Games),
            new RectangleF(width * 0.58f, 132, width * 0.36f, height - 184),
            games.Items.Select(static item => item.Description).ToList(),
            FindSelectedIndex(games, games.GetCurrentGame()?.GameName),
            Color.FromArgb(99, 102, 241)));

        if (showDebugTextBox)
        {
            screen.Objects.Add(new UIText
            {
                Name = "InfoBox",
                Text = BuildInfoText(currentEmulator, currentCategory, games),
                Rect = new RectangleF(48, height - 70, width - 96, 40),
                SceneParams = CreateSceneParams(new RectangleF(48, height - 70, width - 96, 40), 30),
                FontName = "Segoe UI",
                FontSize = 11,
                Alignment = TextAlignment.Left,
                ForeColor = Color.FromArgb(225, 232, 240),
                BackColor = Color.FromArgb(170, 24, 28, 36)
            });
        }

        if (!string.IsNullOrWhiteSpace(statusMessage))
        {
            screen.Objects.Add(new UIText
            {
                Name = "StatusMessage",
                Text = statusMessage,
                Rect = new RectangleF(48, height - 108, width - 96, 26),
                SceneParams = CreateSceneParams(new RectangleF(48, height - 108, width - 96, 26), 35),
                FontName = "Segoe UI",
                FontSize = 10,
                Alignment = TextAlignment.Left,
                ForeColor = Color.FromArgb(255, 219, 120),
                BackColor = Color.FromArgb(130, 48, 34, 8)
            });
        }

        if (!string.IsNullOrWhiteSpace(fpsText))
        {
            // User asked for this larger -- the old FontSize 10 in a 128x28 box was hard to read at a
            // glance while comparing rotation performance across models. Scaled up ~2.5x (FontSize 24,
            // 280x48 box) while keeping the same right-edge margin.
            screen.Objects.Add(new UIText
            {
                Name = "FpsOverlay",
                Text = fpsText,
                Rect = new RectangleF(width - 304, 24, 280, 48),
                SceneParams = CreateSceneParams(new RectangleF(width - 304, 24, 280, 48), Khameleon.LibCore.Scene.KHScene.FpsOverlayZ),
                FontName = "Consolas",
                FontSize = 24,
                Alignment = TextAlignment.Right,
                ForeColor = Color.FromArgb(190, 232, 240)
            });
        }

        screen.Scene = Khameleon.LibCore.Scene.KHScene.FromObjects(screen.Objects);
        skin.Screens.Add(screen);
        return skin;
    }

    private static Skin BuildFromTemplate(
        Skin template,
        ApplicationState appState,
        Params config,
        string? currentEmulator,
        string? currentCategory,
        FrontendPane activePane,
        GameList emulators,
        GameList categories,
        GameList games,
        bool showTextBox,
        string? fpsText,
        string? statusMessage,
        EventCode activeAnimationEventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        long lastInputTicks,
        int totalGameCount,
        string searchText,
        string activeFilter,
        string activeImageTab)
    {
        GameEntry? currentGame = games.GetCurrentGame();
        UiObjectContext objectContext = CreateObjectContext(appState, currentEmulator, currentCategory, currentGame);
        UiAssetResolutionContext assetResolutionContext = CreateAssetResolutionContext(
            config,
            currentEmulator,
            currentCategory,
            games,
            template,
            activeAnimationEventCode,
            activeAnimationStartedTicks,
            frameTicks);
        TimeSpan timeSinceLastInput = TimeSpan.FromMilliseconds(Math.Max(0L, frameTicks - lastInputTicks));
        TimeSpan mediaDelay = TimeSpan.FromMilliseconds(Math.Max(0, config.MovieDelay));
        TimeSpan triggeredAnimationStepDurationOverride = ResolveTriggeredAnimationStepDurationOverride(config, activeAnimationEventCode);
        UiRuntimeObjectContext runtimeObjectContext = CreateRuntimeObjectContext(
            objectContext,
            assetResolutionContext,
            timeSinceLastInput,
            mediaDelay,
            triggeredAnimationStepDurationOverride,
            Math.Max(800, config.MainScreenXRes),
            Math.Max(600, config.MainScreenYRes),
            activePane,
            currentEmulator,
            currentCategory,
            games,
            emulators,
            categories,
            template,
            activeAnimationEventCode,
            activeAnimationStartedTicks,
            frameTicks,
            totalGameCount,
            searchText,
            activeFilter,
            activeImageTab);

        Skin skin = new Skin
        {
            SkinFileName = template.SkinFileName,
            SoundMapFile = template.SoundMapFile,
            Version = template.Version,
            AnimationLibrary = template.AnimationLibrary,
            CurrentScreenIndex = ResolveCurrentScreenIndex(template, currentEmulator, currentCategory, emulators, categories, games),
            CurrentScreenIndexExplicitlySet = template.CurrentScreenIndexExplicitlySet,
            StartedTicks = template.StartedTicks
        };

        foreach (SkinShaderFile shaderFile in template.ShaderFiles)
        {
            SkinShaderFile shaderClone = new SkinShaderFile
            {
                Name = shaderFile.Name,
                VertexProgram = shaderFile.VertexProgram,
                FragmentProgram = shaderFile.FragmentProgram
            };

            foreach (SkinShaderVariable variable in shaderFile.Variables)
            {
                shaderClone.Variables.Add(new SkinShaderVariable
                {
                    Name = variable.Name,
                    Type = variable.Type,
                    DefaultValue = variable.DefaultValue,
                    Period = variable.Period,
                    Scaled = variable.Scaled
                });
            }

            skin.ShaderFiles.Add(shaderClone);
        }

        for (int screenIndex = 0; screenIndex < template.Screens.Count; screenIndex++)
        {
            SkinScreen templateScreen = template.Screens[screenIndex];
            SkinScreen screen = new SkinScreen
            {
                Name = templateScreen.Name,
                ListItemType = templateScreen.ListItemType,
                EmulatorFile = templateScreen.EmulatorFile,
                GameCategoryFile = templateScreen.GameCategoryFile,
                BackgroundColor = templateScreen.BackgroundColor,
                BackgroundObject = UiRuntimeObjectFactory.CreateRuntimeObject(
                    templateScreen.BackgroundObject,
                    runtimeObjectContext)
            };

            if (screen.BackgroundObject is not null && screen.BackgroundObject.Visible)
            {
                screen.Objects.Add(screen.BackgroundObject);
            }

            foreach (UIObject obj in templateScreen.Objects)
            {
                UIObject? clone = UiRuntimeObjectFactory.CreateRuntimeObject(
                    obj,
                    runtimeObjectContext);
                if (clone is not null)
                {
                    screen.Objects.Add(clone);
                }
            }

            if (!showTextBox)
            {
                HideDefaultListTitles(screen);
            }

            foreach (UIObject overlayObject in BuildTemplateOverlayObjects(
                config,
                templateScreen,
                currentEmulator,
                currentCategory,
                games,
                showTextBox,
                fpsText,
                statusMessage))
            {
                if (overlayObject.Visible)
                {
                    screen.Objects.Add(overlayObject);
                }
            }

            ApplyHyperspinDefaultScreenFallbacks(template, screen, config);
            ApplyRuntimeButtonState(screen, activeFilter, activeImageTab);
            ApplyRuntimeMetadataState(screen, currentGame, activeImageTab, assetResolutionContext);
            AddShapeMovieProxies(screen, assetResolutionContext, timeSinceLastInput, mediaDelay);
            AddGridSelectedMovieProxy(
                screen,
                assetResolutionContext,
                timeSinceLastInput,
                mediaDelay);

            if (screenIndex == skin.CurrentScreenIndex)
            {
                LogSelectedScreenComposition(templateScreen, screen);
            }

            screen.Scene = Khameleon.LibCore.Scene.KHScene.FromObjects(screen.Objects, runtimeObjectContext.ObjectContext);
            skin.Screens.Add(screen);
        }

        return skin;
    }

    private static void HideDefaultListTitles(SkinScreen screen)
    {
        foreach (UIGameList list in screen.Objects.OfType<UIGameList>())
        {
            if (ShouldHideListTitle(list))
            {
                list.Title = string.Empty;
            }
        }
    }

    private static void ApplyRuntimeMetadataState(
        SkinScreen screen,
        GameEntry? currentGame,
        string activeImageTab,
        UiAssetResolutionContext assetResolutionContext)
    {
        bool showInfos = string.Equals(NormalizeToken(activeImageTab), "infos", StringComparison.OrdinalIgnoreCase);
        Color footerColor = GameStatusDisplay.ResolveAuditLevel(currentGame) switch
        {
            GameAuditLevel.NotWorking => Color.FromArgb(183, 0, 0),
            GameAuditLevel.Imperfect => Color.FromArgb(130, 130, 0),
            _ => Color.FromArgb(0, 103, 8)
        };

        foreach (UIObject obj in EnumerateUiObjects(screen.Objects))
        {
            if (string.Equals(obj.Name, "Status Footer", StringComparison.OrdinalIgnoreCase)
                && obj is UIPanel footer)
            {
                footer.BackgroundColor = footerColor;
            }

            if (IsInfoPaneObject(obj))
            {
                obj.Visible = showInfos;
            }
            else if (IsImagePaneObject(obj))
            {
                obj.Visible = !showInfos;
            }

            if (string.Equals(obj.Name, "Image Preview", StringComparison.OrdinalIgnoreCase)
                && obj is UIImage previewImage)
            {
                string subtype = ResolveImageSubtype(activeImageTab);
                previewImage.Subtype = subtype;
                previewImage.Asset = new TextureAsset
                {
                    ContentKind = TextureContentKind.Image,
                    SourceKind = UiAssetResolver.ResolveTextureSourceKind(subtype, string.Empty),
                    SourceToken = subtype
                };
                previewImage.RefreshContents(assetResolutionContext);
            }
        }
    }

    private static bool IsInfoPaneObject(UIObject obj)
    {
        string name = obj.Name ?? string.Empty;
        if (!name.StartsWith("Info ", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return !string.Equals(name, "Info Tab", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(name, "Info Button", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsImagePaneObject(UIObject obj)
    {
        string name = obj.Name ?? string.Empty;
        return string.Equals(name, "Snapshot Preview", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "Image Preview", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("Image Type ", StringComparison.OrdinalIgnoreCase);
    }

    private static string ResolveImageSubtype(string activeImageTab)
    {
        string normalized = NormalizeToken(activeImageTab);
        return normalized switch
        {
            "cabinet" or "cabinets" => "Cabinet",
            "marquee" or "marquees" => "Marquee",
            "title" or "titles" => "Title",
            "flyer" or "flyers" => "Flyer",
            "controlpanel" or "cpanel" or "cpanels" => "ControlPanel",
            "boxart" or "boxarts" => "Boxart",
            "cover" or "covers" => "Cover",
            "snapshot" or "snapshots" or "images" => "Snap",
            _ => "Snap"
        };
    }

    private static void ApplyRuntimeButtonState(SkinScreen screen, string activeFilter, string activeImageTab)
    {
        foreach (UIButton button in EnumerateButtons(screen.Objects))
        {
            string action = button.Action.Trim();
            if (UiInputRouter.TryGetActionValue(action, "filter", out string filter))
            {
                bool active = string.Equals(NormalizeToken(filter), NormalizeToken(activeFilter), StringComparison.OrdinalIgnoreCase);
                button.Pressed = active;
                string cleanText = RemoveSelectionPrefix(button.Text);
                button.Text = active ? "> " + cleanText : cleanText;
            }
            else if (UiInputRouter.TryGetActionValue(action, "image", out string tab))
            {
                bool active = IsImageButtonActive(button, tab, activeImageTab);
                button.Pressed = active;
                string cleanText = RemoveSelectionSuffix(button.Text);
                button.Text = active && ShouldShowImageMarker(button)
                    ? cleanText + "  >"
                    : cleanText;
            }
        }
    }

    private static bool IsImageButtonActive(UIButton button, string tab, string activeImageTab)
    {
        string normalizedTab = NormalizeToken(tab);
        string normalizedActiveTab = NormalizeToken(activeImageTab);
        if (string.Equals(normalizedTab, "images", StringComparison.OrdinalIgnoreCase))
        {
            return !string.Equals(normalizedActiveTab, "infos", StringComparison.OrdinalIgnoreCase);
        }

        return string.Equals(normalizedTab, normalizedActiveTab, StringComparison.OrdinalIgnoreCase);
    }

    private static bool ShouldShowImageMarker(UIButton button)
    {
        string name = button.Name ?? string.Empty;
        return name.StartsWith("Image Type ", StringComparison.OrdinalIgnoreCase);
    }

    private static string RemoveSelectionPrefix(string text)
    {
        string trimmed = (text ?? string.Empty).TrimStart();
        return trimmed.StartsWith(">", StringComparison.Ordinal)
            ? trimmed[1..].TrimStart()
            : text ?? string.Empty;
    }

    private static string RemoveSelectionSuffix(string text)
    {
        string trimmed = (text ?? string.Empty).TrimEnd();
        return trimmed.EndsWith(">", StringComparison.Ordinal)
            ? trimmed[..^1].TrimEnd()
            : text ?? string.Empty;
    }

    private static IEnumerable<UIButton> EnumerateButtons(IEnumerable<UIObject> objects)
    {
        foreach (UIObject obj in objects)
        {
            if (obj is UIButton button)
            {
                yield return button;
            }

            IEnumerable<UIObject>? children = obj switch
            {
                UIPanel panel => panel.Children,
                UIWindow window => window.Children,
                _ => null
            };

            if (children is null)
            {
                continue;
            }

            foreach (UIButton childButton in EnumerateButtons(children))
            {
                yield return childButton;
            }
        }
    }

    private static IEnumerable<UIObject> EnumerateUiObjects(IEnumerable<UIObject> objects)
    {
        foreach (UIObject obj in objects)
        {
            yield return obj;

            IEnumerable<UIObject>? children = obj switch
            {
                UIPanel panel => panel.Children,
                UIWindow window => window.Children,
                _ => null
            };

            if (children is null)
            {
                continue;
            }

            foreach (UIObject child in EnumerateUiObjects(children))
            {
                yield return child;
            }
        }
    }

    private static bool ShouldHideListTitle(UIGameList list)
    {
        if (string.IsNullOrWhiteSpace(list.Title))
        {
            return false;
        }

        string normalizedTitle = NormalizeToken(list.Title.TrimStart('>', ' '));
        string normalizedName = NormalizeToken(list.Name);
        if (normalizedTitle == normalizedName)
        {
            return true;
        }

        return normalizedTitle is "gamelist" or "emulatorlist" or "categorylist";
    }

    private static int ResolveCurrentScreenIndex(
        Skin template,
        string? currentEmulator,
        string? currentCategory,
        GameList emulators,
        GameList categories,
        GameList games)
    {
        if (template.Screens.Count == 0)
        {
            return 0;
        }

        // The inactivity controller selects this page deliberately. Catalog
        // matching must not immediately replace it with a game/system page.
        if (UiScreenSaverRuntime.IsScreenSaverScreen(template.CurrentScreen))
        {
            return template.CurrentScreenIndex;
        }

        if (template.CurrentScreenIndexExplicitlySet && template.CurrentScreenIndex > 0 && template.CurrentScreenIndex < template.Screens.Count)
        {
            return template.CurrentScreenIndex;
        }

        GameEntry? currentGame = games.GetCurrentGame();
        string emulatorDisplayName = ResolveEmulatorDisplayName(currentEmulator, emulators);
        List<string> candidateNames = BuildScreenNameCandidates(currentGame, emulatorDisplayName);

        for (int screenIndex = 0; screenIndex < template.Screens.Count; screenIndex++)
        {
            if (ScreenMatchesCatalogSelection(template.Screens[screenIndex], currentEmulator, currentCategory))
            {
                return screenIndex;
            }
        }

        for (int screenIndex = 0; screenIndex < template.Screens.Count; screenIndex++)
        {
            SkinScreen screen = template.Screens[screenIndex];
            for (int candidateIndex = 0; candidateIndex < candidateNames.Count; candidateIndex++)
            {
                string candidateName = candidateNames[candidateIndex];
                if (string.Equals(screen.Name, candidateName, StringComparison.OrdinalIgnoreCase))
                {
                    return screenIndex;
                }
            }
        }

        return Math.Clamp(template.CurrentScreenIndex, 0, template.Screens.Count - 1);
    }

    private static bool ScreenMatchesCatalogSelection(SkinScreen screen, string? currentEmulator, string? currentCategory)
    {
        bool hasEmulator = !string.IsNullOrWhiteSpace(screen.EmulatorFile);
        bool hasCategory = !string.IsNullOrWhiteSpace(screen.GameCategoryFile);
        if (!hasEmulator && !hasCategory)
        {
            return false;
        }

        bool emulatorMatches = !hasEmulator
            || string.Equals(Path.GetFileName(screen.EmulatorFile), Path.GetFileName(currentEmulator), StringComparison.OrdinalIgnoreCase);
        bool categoryMatches = !hasCategory
            || string.Equals(Path.GetFileName(screen.GameCategoryFile), Path.GetFileName(currentCategory), StringComparison.OrdinalIgnoreCase);
        return emulatorMatches && categoryMatches;
    }

    private static string ResolveEmulatorDisplayName(string? currentEmulator, GameList emulators)
    {
        if (!string.IsNullOrWhiteSpace(currentEmulator))
        {
            GameEntry? emulatorEntry = emulators.FindByName(currentEmulator);
            if (emulatorEntry is not null)
            {
                if (!string.IsNullOrWhiteSpace(emulatorEntry.Description))
                {
                    return emulatorEntry.Description.Trim();
                }

                return Path.GetFileNameWithoutExtension(emulatorEntry.GameName);
            }

            return Path.GetFileNameWithoutExtension(currentEmulator);
        }

        GameEntry? currentEmulatorEntry = emulators.GetCurrentGame();
        if (currentEmulatorEntry is not null)
        {
            if (!string.IsNullOrWhiteSpace(currentEmulatorEntry.Description))
            {
                return currentEmulatorEntry.Description.Trim();
            }

            return Path.GetFileNameWithoutExtension(currentEmulatorEntry.GameName);
        }

        return string.Empty;
    }

    private static List<string> BuildScreenNameCandidates(GameEntry? currentGame, string emulatorDisplayName)
    {
        List<string> candidateNames = new List<string>();
        AddCandidate(candidateNames, currentGame?.ScreenName);
        AddCandidate(candidateNames, currentGame?.GameName);
        AddCandidate(candidateNames, emulatorDisplayName + (currentGame?.GameName ?? string.Empty));
        AddCandidate(candidateNames, currentGame?.CloneOf);
        AddCandidate(candidateNames, emulatorDisplayName + (currentGame?.CloneOf ?? string.Empty));
        AddCandidate(candidateNames, emulatorDisplayName + "default");
        AddCandidate(candidateNames, "Game List");
        AddCandidate(candidateNames, "Main Game List");
        AddCandidate(candidateNames, "Horizontal");
        AddCandidate(candidateNames, "default");
        return candidateNames;
    }

    private static void AddCandidate(List<string> candidateNames, string? candidateName)
    {
        if (string.IsNullOrWhiteSpace(candidateName))
        {
            return;
        }

        for (int index = 0; index < candidateNames.Count; index++)
        {
            if (string.Equals(candidateNames[index], candidateName, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        candidateNames.Add(candidateName.Trim());
    }

    private static void ApplyHyperspinDefaultScreenFallbacks(Skin template, SkinScreen screen, Params config)
    {
        if (!string.Equals(template.SkinFileName, "hyperspin.skn", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (!screen.Name.EndsWith("default", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        for (int objectIndex = 0; objectIndex < screen.Objects.Count; objectIndex++)
        {
            UIObject obj = screen.Objects[objectIndex];
            if (obj is UIGameList gameList)
            {
                if (IsObviouslyOffscreen(gameList.Rect, config))
                {
                    RectangleF correctedBounds = new RectangleF(
                        config.MainScreenXRes * 0.625f,
                        0.0f,
                        config.MainScreenXRes * 0.3f,
                        config.MainScreenYRes);
                    SetObjectBounds(gameList, correctedBounds, gameList.SceneParams.CenterZ);
                    gameList.RotationCenter = new PointF(
                        config.MainScreenXRes * 0.85f,
                        correctedBounds.Y + (correctedBounds.Height / 2.0f));
                    gameList.RotationCenterSet = true;
                }

                continue;
            }

            if (obj is UIText text && IsObviouslyOffscreen(text.Rect, config))
            {
                if (string.Equals(text.Name, screen.Name + "TEXT2", StringComparison.OrdinalIgnoreCase))
                {
                    RectangleF correctedBounds = CreateScaledBounds(
                        config,
                        4336.0f,
                        1002.67f,
                        8192.0f,
                        725.333f);
                    SetObjectBounds(text, correctedBounds, text.SceneParams.CenterZ);
                }
                else if (string.Equals(text.Name, screen.Name + "TEXT1", StringComparison.OrdinalIgnoreCase))
                {
                    RectangleF correctedBounds = CreateScaledBounds(
                        config,
                        4352.0f,
                        1429.33f,
                        8192.0f,
                        512.0f);
                    SetObjectBounds(text, correctedBounds, text.SceneParams.CenterZ);
                }
            }
        }
    }

    private static bool IsObviouslyOffscreen(RectangleF bounds, Params config)
    {
        if (bounds.GetRight() < 0.0f || bounds.GetBottom() < 0.0f)
        {
            return true;
        }

        if (bounds.X > config.MainScreenXRes || bounds.Y > config.MainScreenYRes)
        {
            return true;
        }

        return false;
    }

    private static RectangleF CreateScaledBounds(
        Params config,
        float rawCenterX,
        float rawCenterY,
        float rawWidth,
        float rawHeight)
    {
        float width = rawWidth / 8192.0f * config.MainScreenXRes;
        float height = rawHeight / 8192.0f * config.MainScreenYRes;
        float centerX = rawCenterX / 8192.0f * config.MainScreenXRes;
        float centerY = rawCenterY / 8192.0f * config.MainScreenYRes;
        return new RectangleF(
            centerX - (width / 2.0f),
            centerY - (height / 2.0f),
            width,
            height);
    }

    private static void SetObjectBounds(UIObject obj, RectangleF bounds, float centerZ)
    {
        Khameleon.LibCore.Scene.KHSceneParams sceneParams = obj.SceneParams.Clone();
        sceneParams.CenterX = bounds.X + (bounds.Width / 2.0f);
        sceneParams.CenterY = bounds.Y + (bounds.Height / 2.0f);
        sceneParams.CenterZ = centerZ;
        sceneParams.SizeX = bounds.Width;
        sceneParams.SizeY = bounds.Height;
        obj.Rect = bounds;
        obj.SceneParams = sceneParams;
    }

    private static IEnumerable<UIObject> BuildTemplateOverlayObjects(
        Params config,
        SkinScreen templateScreen,
        string? currentEmulator,
        string? currentCategory,
        GameList games,
        bool showTextBox,
        string? fpsText,
        string? statusMessage)
    {
        List<UIObject> overlayObjects = new List<UIObject>();

        if (!string.IsNullOrWhiteSpace(statusMessage))
        {
            float statusTop = Math.Max(24, templateScreen.Objects.Select(static o => o.Rect.GetBottom()).DefaultIfEmpty(0).Max() + 12);
            overlayObjects.Add(new UIText
            {
                Name = "StatusMessage",
                Text = statusMessage,
                Rect = new RectangleF(48, statusTop, 900, 26),
                SceneParams = CreateSceneParams(new RectangleF(48, statusTop, 900, 26), 35),
                FontName = "Segoe UI",
                FontSize = 10,
                Alignment = TextAlignment.Left,
                ForeColor = Color.FromArgb(255, 219, 120),
                BackColor = Color.FromArgb(130, 48, 34, 8)
            });
        }

        if (!string.IsNullOrWhiteSpace(fpsText))
        {
            // Same enlarge as the primary-screen FpsOverlay above -- FontSize 10 was hard to read at a
            // glance; scaled up ~2.5x (FontSize 24, 280px box).
            float screenWidth = Math.Max(800, config.MainScreenXRes);
            const float fpsWidth = 280.0f;
            float fpsX = Math.Max(24.0f, screenWidth - fpsWidth - 48.0f);
            overlayObjects.Add(new UIText
            {
                Name = "FpsOverlay",
                Text = fpsText,
                Rect = new RectangleF(fpsX, 24, fpsWidth, 48),
                SceneParams = CreateSceneParams(new RectangleF(fpsX, 24, fpsWidth, 48), Khameleon.LibCore.Scene.KHScene.FpsOverlayZ),
                FontName = "Consolas",
                FontSize = 24,
                Alignment = TextAlignment.Right,
                ForeColor = Color.FromArgb(190, 232, 240)
            });
        }

        if (showTextBox)
        {
            overlayObjects.Add(new UIText
            {
                Name = "InfoBox",
                Text = BuildInfoText(currentEmulator, currentCategory, games),
                Rect = new RectangleF(48, 980, 1600, 40),
                SceneParams = CreateSceneParams(new RectangleF(48, 980, 1600, 40), 30),
                FontName = "Segoe UI",
                FontSize = 11,
                Alignment = TextAlignment.Left,
                ForeColor = Color.FromArgb(225, 232, 240),
                BackColor = Color.FromArgb(170, 24, 28, 36)
            });
        }

        return overlayObjects;
    }

    private static void AddShapeMovieProxies(
        SkinScreen screen,
        UiAssetResolutionContext assetResolutionContext,
        TimeSpan timeSinceLastInput,
        TimeSpan mediaDelay)
    {
        List<UIShape> movieShapes = screen.Objects
            .OfType<UIShape>()
            .Where(static shape => shape is not UIGrid)
            .Where(static shape => shape.Visible && shape.TextureAsset.ContentKind == TextureContentKind.Movie)
            .ToList();
        if (movieShapes.Count == 0)
        {
            return;
        }

        foreach (UIShape movieShape in movieShapes)
        {
            string movieShapeSubtype = movieShape.Subtype?.Trim() ?? string.Empty;
            bool isProjectedBoxShape =
                string.Equals(movieShapeSubtype, "cube", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(movieShapeSubtype, "cuboid", StringComparison.OrdinalIgnoreCase);
            if (isProjectedBoxShape)
            {
                // Keep projected box shapes visible so renderers can project movie textures onto their faces.
                continue;
            }

            UIMovie proxyMovie = new UIMovie
            {
                Subtype = movieShape.TextureAsset.SourceToken,
                Opacity = movieShape.Opacity,
                Loop = true,
                IsBackgroundMovie = string.Equals(movieShape.Name, "BACKGROUND", StringComparison.OrdinalIgnoreCase),
                Asset = movieShape.TextureAsset.Clone()
            };
            proxyMovie.CopySharedPropertiesFrom(movieShape);
            proxyMovie.Name = $"__SHAPE_MOVIE_PROXY_{movieShape.Name}";
            proxyMovie.IsSelectObject = false;
            proxyMovie.Visible = true;
            proxyMovie.Selected = true;
            proxyMovie.DelayWhenScrolling = movieShape.DelayWhenScrolling;
            proxyMovie.FixedFileName = string.IsNullOrWhiteSpace(movieShape.TextureAsset.FixedFileName)
                ? movieShape.FixedFileName
                : movieShape.TextureAsset.FixedFileName;
            proxyMovie.UpdateRuntimeState(assetResolutionContext, timeSinceLastInput, mediaDelay);

            // Hide movie-textured shape so the media bridge can draw decoded video/fallback unobstructed.
            movieShape.Visible = false;
            screen.Objects.Add(proxyMovie);
        }
    }

    private static void AddGridSelectedMovieProxy(
        SkinScreen screen,
        UiAssetResolutionContext assetResolutionContext,
        TimeSpan timeSinceLastInput,
        TimeSpan mediaDelay)
    {
        bool hasSelectableMovie = screen.Objects
            .OfType<UIMovie>()
            .Any(static movie => movie.Visible && movie.Selected);
        if (hasSelectableMovie)
        {
            return;
        }

        foreach (UIGrid grid in screen.Objects.OfType<UIGrid>())
        {
            UIGridCell? selectedCell = grid.GetSelectedCell();
            if (selectedCell is null)
            {
                continue;
            }

            if (selectedCell.Content is UIMovie selectedMovie && selectedMovie.Visible)
            {
                UIMovie proxyMovie = new UIMovie
                {
                    Subtype = selectedMovie.Subtype,
                    Opacity = selectedMovie.Opacity,
                    Loop = selectedMovie.Loop,
                    IsBackgroundMovie = selectedMovie.IsBackgroundMovie,
                    Asset = selectedMovie.Asset.Clone()
                };
                proxyMovie.CopyRuntimeStateFrom(selectedMovie);
                proxyMovie.CopySharedPropertiesFrom(selectedMovie);
                proxyMovie.Name = "__GRID_SELECTED_MOVIE_PROXY";
                proxyMovie.IsSelectObject = false;
                proxyMovie.Visible = true;
                proxyMovie.Selected = true;
                screen.Objects.Add(proxyMovie);
                return;
            }

            bool canDriveGridVideo = grid.TextureAsset.ContentKind == TextureContentKind.Movie &&
                ShouldAllowGridMoviePlayback(timeSinceLastInput, mediaDelay);
            if (!canDriveGridVideo)
            {
                continue;
            }

            UIMovie synthesizedProxy = new UIMovie
            {
                Subtype = grid.TextureAsset.SourceToken,
                Opacity = grid.Opacity,
                Loop = true,
                IsBackgroundMovie = false,
                Asset = grid.TextureAsset.Clone()
            };
            synthesizedProxy.CopySharedPropertiesFrom(selectedCell.Content);
            synthesizedProxy.Name = "__GRID_SELECTED_MOVIE_PROXY";
            synthesizedProxy.IsSelectObject = false;
            synthesizedProxy.DelayWhenScrolling = grid.DelayWhenScrolling;
            synthesizedProxy.Visible = true;
            synthesizedProxy.Selected = true;
            synthesizedProxy.FixedFileName = string.IsNullOrWhiteSpace(grid.TextureAsset.FixedFileName)
                ? selectedCell.Content.FixedFileName
                : grid.TextureAsset.FixedFileName;
            synthesizedProxy.UpdateRuntimeState(assetResolutionContext, timeSinceLastInput, mediaDelay);
            screen.Objects.Add(synthesizedProxy);
            return;
        }
    }

    private static bool ShouldAllowGridMoviePlayback(TimeSpan timeSinceLastInput, TimeSpan mediaDelay)
    {
        double baseDelayMs = Math.Max(350d, mediaDelay.TotalMilliseconds);
        TimeSpan playbackSafetyDelay = TimeSpan.FromMilliseconds(baseDelayMs + 500d);
        return timeSinceLastInput >= playbackSafetyDelay;
    }

    private static string BuildInfoText(string? currentEmulator, string? currentCategory, GameList games)
    {
        GameEntry? currentGame = games.GetCurrentGame();
        string gameText = GameDisplayText.GetGameText(currentGame);
        if (string.IsNullOrWhiteSpace(gameText))
        {
            gameText = "<no game selected>";
        }

        return $"Game: {gameText}   Emulator: {currentEmulator ?? "<none>"}   Category: {currentCategory ?? "<none>"}";
    }

    private static string GetPanelTitle(string title, bool active)
    {
        return active ? $"> {title}" : title;
    }

    private static string NormalizeToken(string value)
        => new string(value.Where(static ch => !char.IsWhiteSpace(ch) && ch != '_').ToArray()).ToLowerInvariant();

    private static string FormatNonNegativeNumber(int value)
    {
        if (value < 0)
        {
            return string.Empty;
        }

        return value.ToString();
    }

    private static UiRuntimeObjectContext CreateRuntimeObjectContext(
        UiObjectContext objectContext,
        UiAssetResolutionContext assetResolutionContext,
        TimeSpan timeSinceLastInput,
        TimeSpan mediaDelay,
        TimeSpan triggeredAnimationStepDurationOverride,
        int stageWidth,
        int stageHeight,
        FrontendPane activePane,
        string? currentEmulator,
        string? currentCategory,
        GameList games,
        GameList emulators,
        GameList categories,
        Skin templateSkin,
        EventCode activeAnimationEventCode,
        long activeAnimationStartedTicks,
        long frameTicks,
        int totalGameCount,
        string searchText,
        string activeFilter,
        string activeImageTab)
    {
        return new UiRuntimeObjectContext
        {
            ObjectContext = objectContext,
            AssetResolutionContext = assetResolutionContext,
            TextContext = new UiTextRuntimeContext
            {
                AssetResolutionContext = assetResolutionContext,
                CurrentEmulator = currentEmulator ?? string.Empty,
                CurrentCategory = currentCategory ?? string.Empty,
                Games = games,
                Emulators = emulators,
                Categories = categories,
                CurrentGame = games.GetCurrentGame(),
                AnimationLibrary = templateSkin.AnimationLibrary,
                ActiveAnimationEventCode = activeAnimationEventCode,
                ActiveAnimationStartedTicks = activeAnimationStartedTicks,
                FrameTicks = frameTicks,
                TriggeredAnimationStepDurationOverride = triggeredAnimationStepDurationOverride,
                TimeSinceLastInput = timeSinceLastInput,
                MediaDelay = mediaDelay,
                Now = DateTime.Now,
                TotalGameCount = totalGameCount,
                SearchText = searchText,
                ActiveFilter = activeFilter,
                ActiveImageTab = activeImageTab
            },
            TimeSinceLastInput = timeSinceLastInput,
            MediaDelay = mediaDelay,
            CurrentEmulator = currentEmulator ?? string.Empty,
            CurrentCategory = currentCategory ?? string.Empty,
            Games = games,
            Emulators = emulators,
            Categories = categories,
            TemplateSkin = templateSkin,
            AllowGenericGameItemNavigation = activePane == FrontendPane.Games,
            AllowGenericCategoryItemNavigation = activePane == FrontendPane.Categories,
            AllowGenericEmulatorItemNavigation = activePane == FrontendPane.Emulators,
            ActiveAnimationEventCode = activeAnimationEventCode,
            ActiveAnimationStartedTicks = activeAnimationStartedTicks,
            FrameTicks = frameTicks,
            TriggeredAnimationStepDurationOverride = triggeredAnimationStepDurationOverride,
            ViewportWidth = Math.Max(1, stageWidth),
            ViewportHeight = Math.Max(1, stageHeight)
        };
    }

    private static UiObjectContext CreateObjectContext(
        ApplicationState appState,
        string? currentEmulator,
        string? currentCategory,
        GameEntry? currentGame)
    {
        return new UiObjectContext
        {
            FrontendState = appState,
            CurrentEmulatorText = currentEmulator ?? string.Empty,
            CurrentCategoryText = currentCategory ?? string.Empty,
            CurrentGameName = currentGame?.GameName ?? string.Empty,
            CurrentGameDescription = currentGame?.Description ?? currentGame?.GameName ?? string.Empty
        };
    }

    private static UiAssetResolutionContext CreateAssetResolutionContext(
        Params config,
        string? currentEmulator,
        string? currentCategory,
        GameList games,
        Skin templateSkin,
        EventCode activeAnimationEventCode,
        long activeAnimationStartedTicks,
        long frameTicks)
    {
        return new UiAssetResolutionContext
        {
            AppRoot = Directory.GetCurrentDirectory(),
            CurrentEmulatorFileName = currentEmulator ?? string.Empty,
            CurrentCategoryFileName = currentCategory ?? string.Empty,
            SkinFileName = config.SkinFile,
            SelectedRomName = games.GetCurrentGame()?.GameName ?? string.Empty,
            Games = games,
            CurrentGame = games.GetCurrentGame(),
            AnimationLibrary = templateSkin.AnimationLibrary,
            ActiveAnimationEventCode = activeAnimationEventCode,
            ActiveAnimationStartedTicks = activeAnimationStartedTicks,
            FrameTicks = frameTicks,
            TriggeredAnimationStepDurationOverride = ResolveTriggeredAnimationStepDurationOverride(config, activeAnimationEventCode),
            DefaultSnapsPath = config.DefaultSnapsPath,
            DefaultMoviesPath = config.DefaultMoviesPath,
            DefaultTitlesPath = config.DefaultTitlesPath,
            DefaultMarqueesPath = config.DefaultMarqueesPath,
            DefaultCabinetsPath = config.DefaultCabinetsPath,
            DefaultFlyersPath = config.DefaultFlyersPath,
            DefaultCpanelsPath = config.DefaultCpanelsPath,
            DefaultBezelsPath = config.DefaultBezelsPath,
            DefaultBoxartsPath = config.DefaultBoxartsPath,
            DefaultCoversPath = config.DefaultCoversPath,
            DefaultControlsPath = config.DefaultControlsPath,
            DefaultModelsPath = config.DefaultModelsPath,
            MiscImagesPath = config.MiscImagesPath,
            MiscMoviesPath = config.MiscMoviesPath,
            EmulatorLogoPath = config.EmulatorLogosPath,
            EmulatorImageOther1Path = config.EmulatorImageOther1Path,
            EmulatorImageOther2Path = config.EmulatorImageOther2Path,
            EmulatorMovieOther1Path = config.EmulatorMovieOther1Path,
            EmulatorMovieOther2Path = config.EmulatorMovieOther2Path,
            EmulatorDemoMoviesPath = config.EmulatorDemoMoviesPath,
            CategoryLogoPath = config.CategoryLogosPath,
            CategoryImageOther1Path = config.CategoryImageOther1Path,
            CategoryImageOther2Path = config.CategoryImageOther2Path,
            CategoryMovieOther1Path = config.CategoryMovieOther1Path,
            CategoryMovieOther2Path = config.CategoryMovieOther2Path,
            CategoryDemoMoviesPath = config.CategoryDemoMoviesPath,
            UseSnapForMovie = config.UseSnapForMovie,
            UseMovieForSnap = config.UseMovieForSnap,
            ImageExtensions = config.ImageExtensions,
            MovieExtensions = config.MovieExtensions,
            ModelExtensions = config.ModelExtensions,
            ModelExtensionOrder = config.ModelExtensionOrder
        };
    }

    private static TimeSpan ResolveTriggeredAnimationStepDurationOverride(
        Params config,
        EventCode activeAnimationEventCode)
    {
        switch (activeAnimationEventCode)
        {
            case EventCode.NextGame:
            case EventCode.PrevGame:
            case EventCode.NextCategory:
            case EventCode.PrevCategory:
            case EventCode.NextEmulator:
            case EventCode.PrevEmulator:
            case EventCode.NextItem:
            case EventCode.PrevItem:
                return TimeSpan.FromMilliseconds(Math.Max(1, config.InputRepeatDelay));
        }

        return TimeSpan.Zero;
    }

    private static void LogSelectedScreenComposition(SkinScreen templateScreen, SkinScreen runtimeScreen)
    {
        List<string> runtimeObjectDescriptions = new List<string>();
        foreach (UIObject runtimeObject in runtimeScreen.Objects)
        {
            runtimeObjectDescriptions.Add(
                $"{runtimeObject.GetType().Name}:{runtimeObject.Name}" +
                $"[b=({runtimeObject.Rect.X:0.#},{runtimeObject.Rect.Y:0.#},{runtimeObject.Rect.Width:0.#},{runtimeObject.Rect.Height:0.#})" +
                $" c=({runtimeObject.SceneParams.CenterX:0.#},{runtimeObject.SceneParams.CenterY:0.#},{runtimeObject.SceneParams.CenterZ:0.#})]");
        }

        string runtimeSummary = runtimeObjectDescriptions.Count == 0
            ? "<none>"
            : string.Join(", ", runtimeObjectDescriptions);
        string signature = $"{templateScreen.Name}|{templateScreen.Objects.Count}|{runtimeScreen.Objects.Count}|{runtimeSummary}";
        if (string.Equals(signature, _lastScreenCompositionSignature, StringComparison.Ordinal))
        {
            return;
        }

        _lastScreenCompositionSignature = signature;
        FrontendSceneDiagnostics.Info(
            $"Selected screen build: template={templateScreen.Name}, templateObjects={templateScreen.Objects.Count}, runtimeObjects={runtimeScreen.Objects.Count}, runtime={runtimeSummary}");
    }

    private static UIGameList BuildListPanel(string title, RectangleF bounds, List<string> items, int selectedIndex, Color accentColor)
        => new UIGameList()
        {
            Name = title,
            Title = title,
            Rect = bounds,
            SceneParams = CreateSceneParams(bounds, bounds.GetTop()),
            SelectedIndex = selectedIndex,
            VisibleItemCount = Math.Max(8, (int)(bounds.Height / 30f) - 2),
            FontName = "Segoe UI",
            FontSize = 15,
            ForeColor = Color.FromArgb(210, 216, 224),
            TopFontName = "Segoe UI",
            TopFontSize = 14,
            TopColor = Color.FromArgb(210, 216, 224),
            CenterFontName = "Segoe UI",
            CenterFontSize = 16,
            HighlightColor = Color.White,
            BottomFontName = "Segoe UI",
            BottomFontSize = 14,
            BottomColor = Color.FromArgb(210, 216, 224),
            AccentColor = accentColor,
            PanelColor = Color.FromArgb(190, 18, 22, 28),
            VerticalOrientation = true,
            CenterSpacing = new Vector3(0f, 32f, 0f),
            TopSpacing = new Vector3(0f, 32f, 0f),
            BottomSpacing = new Vector3(0f, 32f, 0f)
        }.WithItems(items);

    private static int FindSelectedIndex(GameList list, string? selectedName)
    {
        if (string.IsNullOrWhiteSpace(selectedName))
        {
            return Math.Max(0, list.Items.FindIndex(static _ => true));
        }

        int index = list.Items.FindIndex(item => string.Equals(item.GameName, selectedName, StringComparison.OrdinalIgnoreCase));
        return Math.Max(0, index);
    }

    private static UIGameList WithItems(this UIGameList list, IEnumerable<string> items)
    {
        list.Items.AddRange(items);
        return list;
    }

    private static Khameleon.LibCore.Scene.KHSceneParams CreateSceneParams(RectangleF bounds, float z)
        => new()
        {
            CenterX = bounds.X + bounds.Width / 2f,
            CenterY = bounds.Y + bounds.Height / 2f,
            CenterZ = z,
            SizeX = bounds.Width,
            SizeY = bounds.Height,
            SizeZ = 0,
            Opacity = 1f
        };
}

