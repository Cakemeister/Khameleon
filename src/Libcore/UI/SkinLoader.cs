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
using System.Globalization;
using System.Xml.Linq;
using Khameleon.LibCore.Animation;
using Khameleon.LibCore.Input;
using Khameleon.LibCore.Images;
using Khameleon.LibCore.Scene;
using Khameleon.LibCore.IO;

namespace Khameleon.LibCore.UI;

public static class SkinLoader
{
    private const float SkinScaleBase = 8192f;

    public static Skin? Load(string filePath, int screenWidth, int screenHeight)
    {
        if (!CaseInsensitivePath.TryResolveFile(filePath, out filePath))
        {
            return null;
        }

        XDocument document = XDocument.Load(filePath, LoadOptions.PreserveWhitespace);
        XElement? root = document.Element("Skin_Definition");
        if (root is null)
        {
            return null;
        }

        bool hasExplicitCurrentScreenIndex = root.Element("CurrentScreenIndex") is not null;
        Skin skin = new Skin
        {
            SkinFileName = Path.GetFileName(filePath),
            SoundMapFile = ReadString(root, "SoundMapFile"),
            Version = ReadInt(root, "Version", 0),
            CurrentScreenIndex = Math.Max(0, ReadInt(root, "CurrentScreenIndex", 0)),
            CurrentScreenIndexExplicitlySet = hasExplicitCurrentScreenIndex,
            AnimationLibrary = UiAnimationLoader.LoadFiles(
                ReadAnimationFiles(root, filePath),
                screenWidth / SkinScaleBase,
                screenHeight / SkinScaleBase)
        };

        foreach (SkinShaderFile shaderFile in ReadShaderFiles(root, filePath))
        {
            skin.ShaderFiles.Add(shaderFile);
        }

        skin.Emulators.AddRange(ReadCatalogFileList(root, "Emulators", "Emulator", ".emu"));
        skin.GameCategories.AddRange(ReadCatalogFileList(root, "GameCategories", "GameCategory", ".kat"));

        XElement? screenList = root.Element("ScreenList");
        if (screenList is null)
        {
            return skin;
        }

        foreach (XElement screenElement in screenList.Elements("Screen"))
        {
            SkinScreen? screen = LoadScreen(screenElement, screenWidth, screenHeight);
            if (screen is not null)
            {
                skin.Screens.Add(screen);
            }
        }

        return skin;
    }

    private static SkinScreen? LoadScreen(XElement screenElement, int screenWidth, int screenHeight)
    {
        SkinScreen screen = new SkinScreen
        {
            Name = ReadString(screenElement, "Name"),
            ListItemType = ReadString(screenElement, "ListItemType", "GameList"),
            EmulatorFile = NormalizeCatalogFileName(ReadString(screenElement, "EmulatorFile"), ".emu"),
            GameCategoryFile = NormalizeCatalogFileName(ReadString(screenElement, "GameCategoryFile"), ".kat")
        };

        XElement? background = screenElement.Element("Background");
        if (background is not null)
        {
            screen.BackgroundObject = LoadObject(background, screenWidth, screenHeight);
            if (screen.BackgroundObject is UIText backgroundText && backgroundText.BackColor.HasValue)
            {
                screen.BackgroundColor = backgroundText.BackColor.Value;
            }
        }

        XElement? objectsElement = screenElement.Element("UIObjects");
        if (objectsElement is not null)
        {
            foreach (XElement element in objectsElement.Elements("Element"))
            {
                UIObject? obj = LoadObject(element, screenWidth, screenHeight);
                if (obj is not null)
                {
                    screen.Objects.Add(obj);
                }
            }
        }

        screen.Scene = KHScene.FromObjects(screen.Objects);
        return screen;
    }

    private static UIObject? LoadObject(XElement element, int screenWidth, int screenHeight)
    {
        string type = NormalizeType(ReadString(element, "Type"));
        string subtype = ReadString(element, "Subtype");
        bool visible = ReadBool(element, "Visible", true);
        bool delayWhenScrolling = ReadBool(element, "DelayWhenScrolling", false);
        int listOffset = ReadInt(element, "ListOffset", 0);
        KHRect bounds = ReadBounds(element, screenWidth, screenHeight);
        string name = ReadString(element, "Name");
        KHSceneParams sceneParams = ReadSceneParams(element, screenWidth, screenHeight, bounds);

        return type switch
        {
            "text" => LoadTextObject(element, name, subtype, visible, delayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight),
            "multilinetext" => LoadMultilineObject(element, name, visible, delayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight),
            "gamelist" => LoadListObject(element, name, SceneListKind.Games, visible, delayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight),
            "emulatorlist" => LoadListObject(element, name, SceneListKind.Emulators, visible, delayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight),
            "categorylist" => LoadListObject(element, name, SceneListKind.Categories, visible, delayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight),
            "image" => LoadImageObject(element, name, subtype, visible, delayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight),
            "movie" => LoadMovieObject(element, name, subtype, visible, delayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight),
            "gif" => LoadMovieObject(element, name, subtype, visible, delayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight),
            "grid" => LoadGridObject(element, name, subtype, visible, delayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight),
            "shape" => LoadShapeObject(element, name, subtype, visible, delayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight),
            "panel" => LoadPanelObject(element, name, visible, delayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight),
            "window" => LoadWindowObject(element, name, visible, delayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight),
            "button" => LoadButtonObject(element, name, visible, delayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight),
            "particlesystem" => LoadParticleSystemObject(element, name, visible, delayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight),
            _ => null
        };
    }

    private static UIText LoadTextObject(
        XElement element,
        string name,
        string subtype,
        bool visible,
        bool delayWhenScrolling,
        int listOffset,
        KHRect bounds,
        KHSceneParams sceneParams,
        int screenWidth,
        int screenHeight)
    {
        UIText text = new UIText
        {
            Subtype = subtype,
            Text = ReadString(element, "Text"),
            Template = ReadString(element, "Template"),
            FontName = ReadString(element, "FontName", "Segoe UI"),
            FontSize = ScaleY(ReadFloat(element, "FontSize", 140f), screenHeight),
            FontStyle = ReadBool(element, "Bold", false) ? TextStyle.Bold : TextStyle.Regular,
            Italic = ReadBool(element, "Italic", false),
            Underline = ReadBool(element, "UnderLine", false),
            Alignment = ParseAlignment(ReadString(element, "Alignment", "Left")),
            ForeColor = ReadColor(element, "Color", KHColor.White),
            BackColor = ReadOptionalColor(element, "BackgroundColor"),
            HasShadow = ReadBool(element, "HasShadow", false),
            ShadowDirection = ReadInt(element, "ShadowDirection", 3),
            ShadowDepth = ReadInt(element, "ShadowDepth", 3),
            ExtrudeDepth = Math.Max(0, ReadInt(element, "ExtrudeDepth", 0)),
            ExtrudeDirection = ReadInt(element, "ExtrudeDirection", 4),
            BindingKind = ResolveTextBinding(subtype, name),
            UseImageIfAvailable = ReadBool(element, "UseImage", false)
        };

        return ApplySharedProperties(text, element, name, visible, delayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight);
    }

    private static UIMultiline LoadMultilineObject(
        XElement element,
        string name,
        bool visible,
        bool delayWhenScrolling,
        int listOffset,
        KHRect bounds,
        KHSceneParams sceneParams,
        int screenWidth,
        int screenHeight)
    {
        UIMultiline multiline = new UIMultiline
        {
            Text = ReadString(element, "Text"),
            Citation = ReadString(element, "Citation"),
            FontName = ReadString(element, "FontName", "Segoe UI"),
            FontSize = ScaleY(ReadFloat(element, "FontSize", 140f), screenHeight),
            ForeColor = ReadColor(element, "Color", KHColor.White),
            VerticalSpacing = ScaleY(ReadFloat(element, "VerticalSpacing", 0.0f), screenHeight),
            TimeIntervalMilliseconds = ReadInt(element, "TimeInterval", 0),
            HasShadow = ReadBool(element, "HasShadow", false),
            ShadowDirection = ReadInt(element, "ShadowDirection", 3),
            ShadowDepth = ReadInt(element, "ShadowDepth", 3),
            Alignment = ParseAlignment(ReadString(element, "Alignment", "Left"))
        };

        return ApplySharedProperties(multiline, element, name, visible, delayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight);
    }

    private static UIGameList LoadListObject(
        XElement element,
        string name,
        SceneListKind listKind,
        bool visible,
        bool delayWhenScrolling,
        int listOffset,
        KHRect bounds,
        KHSceneParams sceneParams,
        int screenWidth,
        int screenHeight)
    {
        UIGameList list = new UIGameList
        {
            Title = ReadString(element, "Title", string.IsNullOrWhiteSpace(name) ? listKind.ToString() : name),
            ListKind = listKind,
            FontName = ReadString(element, "CenterFontName", ReadString(element, "FontName", "Segoe UI")),
            FontSize = ScaleY(ReadFloat(element, "CenterFontSize", ReadFloat(element, "FontSize", 140f)), screenHeight),
            Alignment = ParseAlignment(ReadString(element, "Alignment", "Left")),
            ForeColor = ReadColor(element, "Color", KHColor.Gainsboro),
            VisibleItemCount = Math.Max(1, ReadInt(element, "VisibleItemCount", 10)),
            TopCount = ReadInt(element, "TopCount", 4),
            BottomCount = ReadInt(element, "BottomCount", 4),
            TopFontName = ReadString(element, "TopFontName", ReadString(element, "FontName", "Segoe UI")),
            TopFontSize = ScaleY(ReadFloat(element, "TopFontSize", ReadFloat(element, "FontSize", 140f)), screenHeight),
            TopBold = ReadBool(element, "TopBold", false),
            TopItalic = ReadBool(element, "TopItalic", false),
            TopDrawBackground = ReadBool(element, "TopDrawBackground", false),
            TopColor = ReadColor(element, "TopColor", ReadColor(element, "Color", KHColor.Gainsboro)),
            TopBackgroundColor = ReadOptionalColor(element, "TopBackgroundColor") ?? KHColor.Transparent,
            TopHasShadow = ReadBool(element, "TopHasShadow", false),
            TopShadowDepth = ReadInt(element, "TopShadowDepth", 3),
            TopShadowDirection = ReadInt(element, "TopShadowDir", 3),
            CenterFontName = ReadString(element, "CenterFontName", ReadString(element, "FontName", "Segoe UI")),
            CenterFontSize = ScaleY(ReadFloat(element, "CenterFontSize", ReadFloat(element, "FontSize", 140f)), screenHeight),
            CenterBold = ReadBool(element, "CenterBold", true),
            CenterItalic = ReadBool(element, "CenterItalic", false),
            CenterDrawBackground = ReadBool(element, "CenterDrawBackground", false),
            HighlightColor = ReadColor(element, "CenterColor", KHColor.White),
            CenterBackgroundColor = ReadOptionalColor(element, "CenterBackgroundColor") ?? KHColor.Transparent,
            CenterHasShadow = ReadBool(element, "CenterHasShadow", false),
            CenterShadowDepth = ReadInt(element, "CenterShadowDepth", 3),
            CenterShadowDirection = ReadInt(element, "CenterShadowDir", 3),
            BottomFontName = ReadString(element, "BottomFontName", ReadString(element, "FontName", "Segoe UI")),
            BottomFontSize = ScaleY(ReadFloat(element, "BottomFontSize", ReadFloat(element, "FontSize", 140f)), screenHeight),
            BottomBold = ReadBool(element, "BottomBold", false),
            BottomItalic = ReadBool(element, "BottomItalic", false),
            BottomDrawBackground = ReadBool(element, "BottomDrawBackground", false),
            BottomColor = ReadColor(element, "BottomColor", ReadColor(element, "Color", KHColor.Gainsboro)),
            BottomBackgroundColor = ReadOptionalColor(element, "BottomBackgroundColor") ?? KHColor.Transparent,
            BottomHasShadow = ReadBool(element, "BottomHasShadow", false),
            BottomShadowDepth = ReadInt(element, "BottomShadowDepth", 3),
            BottomShadowDirection = ReadInt(element, "BottomShadowDir", 3),
            AccentColor = ReadColor(element, "AccentColor", KHColor.FromArgb(191, 87, 0)),
            PanelColor = ReadOptionalColor(element, "BackgroundColor") ?? KHColor.Transparent,
            CenterSizeMultiplier = Math.Clamp(ReadFloat(element, "CenterSizeMultiplier", 1.0f), 0.01f, 8.0f),
            TriggeredAnimationDurationOverride = TimeSpan.FromMilliseconds(Math.Max(0.0f, ReadFloat(element, "TriggeredAnimationDurationMs", 0.0f))),
            AllowGenericItemNavigation = ReadBool(element, "AllowGenericItemNavigation", false),
            Animated = ReadBool(element, "Animated", false),
            UseImageIfAvailable = ReadBool(element, "UseImage", false),
            TextureSubtype = ReadString(element, "TextureSubtype").Trim(),
            WrapAround = ReadBool(element, "WrapAround", true),
            ShowTextWhenImageMissing = ReadBool(element, "ShowTextWhenImageMissing", true),
            FollowCylinderCurvature = ReadBool(element, "FollowCylinderCurvature", false),
            CylinderSurfaceInset = Math.Max(0.0f, ScaleY(ReadFloat(element, "CylinderSurfaceInset", 0.0f), screenHeight)),
            CylinderDepthDiameter = Math.Max(0.0f, ScaleX(ReadFloat(element, "CylinderDepthDiameter", 0.0f), screenWidth)),
            VerticalOrientation = ReadBool(element, "VerticalOrientation", true),
            TopSpacing = ReadScaledVector3(ReadVectorElement(element, "TopSpacing"), screenWidth, screenHeight),
            CenterSpacing = ReadScaledVector3(ReadVectorElement(element, "CenterSpacing"), screenWidth, screenHeight),
            BottomSpacing = ReadScaledVector3(ReadVectorElement(element, "BottomSpacing"), screenWidth, screenHeight),
            TopAngleSpacing = ReadRawVector3(ReadVectorElement(element, "TopAngleSpacing")),
            CenterAngleSpacing = ReadRawVector3(ReadVectorElement(element, "CenterAngleSpacing")),
            BottomAngleSpacing = ReadRawVector3(ReadVectorElement(element, "BottomAngleSpacing"))
        };

        return ApplySharedProperties(list, element, name, visible, delayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight);
    }

    private static UIImage LoadImageObject(
        XElement element,
        string name,
        string subtype,
        bool visible,
        bool delayWhenScrolling,
        int listOffset,
        KHRect bounds,
        KHSceneParams sceneParams,
        int screenWidth,
        int screenHeight)
    {
        bool resolvedDelayWhenScrolling = element.Element("DelayWhenScrolling") is null
            ? UIImage.GetDefaultDelayWhenScrolling(subtype)
            : delayWhenScrolling;
        UiAspectConstraint defaultAspectConstraint = UIImage.GetDefaultAspectConstraint(subtype);

        UIImage image = new UIImage
        {
            Subtype = subtype,
            Opacity = ReadOpacity(element),
            ScrollSpeedX = ScaleX(ReadFloatAttribute(element.Element("ScrollSpeed"), "x", 0f), screenWidth),
            ScrollSpeedY = ScaleY(ReadFloatAttribute(element.Element("ScrollSpeed"), "y", 0f), screenHeight),
            ScrollSpeedZ = ScaleX(ReadFloatAttribute(element.Element("ScrollSpeed"), "z", 0f), screenWidth),
            Asset = BuildTextureAsset(
                TextureContentKind.Image,
                subtype,
                ReadString(element, "FixedFileName"))
        };

        return ApplySharedProperties(image, element, name, visible, resolvedDelayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight, defaultAspectConstraint);
    }

    private static UIMovie LoadMovieObject(
        XElement element,
        string name,
        string subtype,
        bool visible,
        bool delayWhenScrolling,
        int listOffset,
        KHRect bounds,
        KHSceneParams sceneParams,
        int screenWidth,
        int screenHeight)
    {
        bool resolvedDelayWhenScrolling = element.Element("DelayWhenScrolling") is null
            ? UIMovie.GetDefaultDelayWhenScrolling()
            : delayWhenScrolling;

        UIMovie movie = new UIMovie
        {
            Subtype = subtype,
            Opacity = ReadOpacity(element),
            Loop = ReadBool(element, "Loop", true),
            IsBackgroundMovie = string.Equals(name, "BACKGROUND", StringComparison.OrdinalIgnoreCase),
            Asset = BuildTextureAsset(
                TextureContentKind.Movie,
                subtype,
                ReadString(element, "FixedFileName"))
        };

        return ApplySharedProperties(movie, element, name, visible, resolvedDelayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight);
    }

    private static UIShape LoadShapeObject(
        XElement element,
        string name,
        string subtype,
        bool visible,
        bool delayWhenScrolling,
        int listOffset,
        KHRect bounds,
        KHSceneParams sceneParams,
        int screenWidth,
        int screenHeight)
    {
        string fixedFileName = ReadString(element, "FixedFileName");
        (string textureType, string textureSubtype) = ResolveTextureDefinition(element);

        TextureContentKind textureContentKind = ResolveTextureContentKind(textureType);
        UIShape shape = new UIShape
        {
            Subtype = subtype,
            IsWireframe = string.Equals(textureType, "wireframe", StringComparison.Ordinal),
            Opacity = ReadOpacity(element),
            StartAngle = ReadFloat(element, "StartAngle", 0.0f),
            SweepAngle = ReadFloat(element, "SweepAngle", 90.0f),
            StrokeWidth = Math.Max(1.0f, ScaleY(ReadFloat(element, "StrokeWidth", ReadFloat(element, "LineWidth", 1.0f)), screenHeight)),
            CylinderCapSegments = Math.Max(0, ReadInt(element, "CylinderCapSegments", 0)),
            CylinderCapSegmentAngle = Math.Max(0.1f, ReadFloat(element, "CylinderCapSegmentAngle", 10.0f)),
            CylinderRotationStep = ReadFloat(element, "CylinderRotationStep", 0.0f),
            CylinderCapSegmentColor = ReadOptionalColor(element, "CylinderCapSegmentColor") ?? KHColor.FromArgb(155, 54, 30, 14),
            CylinderCapAlternateSegmentColor = ReadOptionalColor(element, "CylinderCapAlternateSegmentColor") ?? KHColor.FromArgb(155, 118, 72, 28),
            FillColor = ReadOptionalColor(element, "Color") ?? KHColor.Transparent,
            TextureAsset = BuildTextureAsset(textureContentKind, textureSubtype, fixedFileName),
            ModelAsset = BuildModelAsset(subtype, fixedFileName)
        };

        shape = ApplySharedProperties(shape, element, name, visible, delayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight);
        ApplyProceduralTextureShader(shape);
        return shape;
    }

    private static UIGrid LoadGridObject(
        XElement element,
        string name,
        string subtype,
        bool visible,
        bool delayWhenScrolling,
        int listOffset,
        KHRect bounds,
        KHSceneParams sceneParams,
        int screenWidth,
        int screenHeight)
    {
        (string textureType, string textureSubtype) = ResolveTextureDefinition(element);

        UIGrid grid = new UIGrid
        {
            Subtype = subtype,
            TextureAsset = BuildTextureAsset(
                ResolveTextureContentKind(textureType),
                textureSubtype,
                ReadString(element, "FixedFileName")),
            HorizontalCount = Math.Max(1, ReadInt(element, "HorizCount", 1)),
            VerticalCount = Math.Max(1, ReadInt(element, "VertCount", 1)),
            Spacing = ReadScaledVector3(ReadVectorElement(element, "Spacing"), screenWidth, screenHeight),
            ShowTextWhenImageMissing = ReadBool(element, "ShowTextWhenImageMissing", false),
            FallbackFontName = ReadString(element, "FontName", "Segoe UI"),
            FallbackFontSize = ScaleY(ReadFloat(element, "FontSize", 140f), screenHeight),
            FallbackTextColor = ReadColor(element, "TextColor", KHColor.White)
        };

        XElement? frameElement = element.Element("Frame");
        if (frameElement is not null)
        {
            UIObject? frameObject = LoadObject(frameElement, screenWidth, screenHeight);
            if (frameObject is UIShape shape)
            {
                grid.Frame = shape;
            }

            Vector3 boundary = ReadScaledVector3(ReadVectorElement(frameElement, "Boundary"), screenWidth, screenHeight);
            grid.BoundaryX = boundary.X;
            grid.BoundaryY = boundary.Y;
            grid.BoundaryZ = boundary.Z;
        }

        return ApplySharedProperties(grid, element, name, visible, delayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight);
    }

    private static UIPanel LoadPanelObject(
        XElement element,
        string name,
        bool visible,
        bool delayWhenScrolling,
        int listOffset,
        KHRect bounds,
        KHSceneParams sceneParams,
        int screenWidth,
        int screenHeight)
    {
        UIPanel panel = new UIPanel
        {
            BackgroundColor = ReadOptionalColor(element, "BackgroundColor") ?? KHColor.FromArgb(180, 24, 28, 36),
            BorderColor = ReadOptionalColor(element, "BorderColor") ?? KHColor.FromArgb(180, 220, 220, 220),
            PageSize = Math.Max(1, ReadInt(element, "PageSize", 24))
        };

        LoadChildObjects(panel.Children, element, screenWidth, screenHeight);
        return ApplySharedProperties(panel, element, name, visible, delayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight);
    }

    private static UIWindow LoadWindowObject(
        XElement element,
        string name,
        bool visible,
        bool delayWhenScrolling,
        int listOffset,
        KHRect bounds,
        KHSceneParams sceneParams,
        int screenWidth,
        int screenHeight)
    {
        UIWindow window = new UIWindow
        {
            Title = ReadString(element, "Title", string.IsNullOrWhiteSpace(name) ? "Window" : name),
            TitleBarColor = ReadOptionalColor(element, "TitleBarColor") ?? KHColor.FromArgb(210, 0, 128, 0),
            TitleColor = ReadOptionalColor(element, "TitleColor") ?? KHColor.White,
            BackgroundColor = ReadOptionalColor(element, "BackgroundColor") ?? KHColor.FromArgb(180, 24, 28, 36)
        };

        LoadChildObjects(window.Children, element, screenWidth, screenHeight);
        return ApplySharedProperties(window, element, name, visible, delayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight);
    }

    private static UIButton LoadButtonObject(
        XElement element,
        string name,
        bool visible,
        bool delayWhenScrolling,
        int listOffset,
        KHRect bounds,
        KHSceneParams sceneParams,
        int screenWidth,
        int screenHeight)
    {
        UIButton button = new UIButton
        {
            Text = ReadString(element, "Text", name),
            Action = ReadString(element, "Action"),
            FontName = ReadString(element, "FontName", "Segoe UI"),
            FontSize = ScaleY(ReadFloat(element, "FontSize", 140f), screenHeight),
            ForeColor = ReadColor(element, "Color", KHColor.White),
            BackgroundColor = ReadOptionalColor(element, "BackgroundColor") ?? KHColor.FromArgb(180, 36, 40, 48),
            PressedBackgroundColor = ReadOptionalColor(element, "PressedBackgroundColor") ?? KHColor.FromArgb(220, 72, 78, 92),
            BorderColor = ReadOptionalColor(element, "BorderColor") ?? KHColor.FromArgb(200, 230, 230, 230)
        };

        return ApplySharedProperties(button, element, name, visible, delayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight);
    }

    private static UIParticleSystem LoadParticleSystemObject(
        XElement element,
        string name,
        bool visible,
        bool delayWhenScrolling,
        int listOffset,
        KHRect bounds,
        KHSceneParams sceneParams,
        int screenWidth,
        int screenHeight)
    {
        string particleType = ReadString(element, "ParticleType");
        string particleSubtype = ReadString(element, "ParticleSubtype");
        if (string.IsNullOrWhiteSpace(particleSubtype))
        {
            particleSubtype = ReadString(element, "Subtype");
        }

        (string textureType, string textureSubtype) = ResolveTextureDefinition(element);

        UIParticleSystem particleSystem = new UIParticleSystem
        {
            ParticleType = particleType,
            ParticleSubtype = particleSubtype,
            ShapeTypes = ReadShapeTypeList(element),
            TextureContentKind = ResolveTextureContentKind(textureType),
            TextureSubtype = textureSubtype,
            ParticleTextureStyle = ReadString(element, "ParticleTextureStyle", ReadString(element, "ParticleTextureType")),
            TextureAsset = BuildTextureAsset(ResolveTextureContentKind(textureType), textureSubtype, ReadString(element, "FixedFileName")),
            Lifetime = ReadFloat(element, "Lifetime", 0.0f),
            SizeVariance = ReadFloat(element, "SizeVariance", 1.0f),
            TranslationSpeed = ReadPoint(ReadVectorElement(element, "Speed"), screenWidth, screenHeight),
            TranslationSpeedZ = ScaleX(ReadFloatAttribute(ReadVectorElement(element, "Speed"), "z", 0.0f), screenWidth),
            SpeedVariance = ReadPoint(ReadVectorElement(element, "SpeedVariance"), screenWidth, screenHeight),
            SpeedVarianceZ = ScaleX(ReadFloatAttribute(ReadVectorElement(element, "SpeedVariance"), "z", 0.0f), screenWidth),
            RotSpeedVariance = ReadPoint(ReadVectorElement(element, "RotSpeedVariance"), screenWidth, screenHeight),
            RotSpeedVarianceZ = ReadFloatAttribute(ReadVectorElement(element, "RotSpeedVariance"), "z", 0.0f),
            AllowFlatRandomRotation = ReadBool(element, "AllowFlatRandomRotation", false),
            PositionVariance = ReadPoint(ReadVectorElement(element, "PositionVariance"), screenWidth, screenHeight),
            PositionVarianceZ = ScaleX(ReadFloatAttribute(ReadVectorElement(element, "PositionVariance"), "z", 0.0f), screenWidth),
            Gravity = ReadPoint(ReadVectorElement(element, "Gravity"), screenWidth, screenHeight),
            GravityZ = ScaleX(ReadFloatAttribute(ReadVectorElement(element, "Gravity"), "z", 0.0f), screenWidth),
            ColorVariance = ReadOptionalColor(element, "ColorVariance") ?? KHColor.Transparent,
            EmitSingleParticle = ReadBool(element, "EmitSingleParticle", true),
            ParticleCount = ReadInt(element, "ParticleCount", 0),
            EmissionRate = ReadFloat(element, "EmissionRate", 0.0f),
            EmissionInterval = ReadFloat(element, "EmissionInterval", 0.0f),
            EmissionDelay = ReadFloat(element, "EmissionDelay", 0.0f)
        };

        foreach (ParticleBouncePlane bouncePlane in ReadBouncePlanes(element, screenWidth, screenHeight))
        {
            particleSystem.BouncePlanes.Add(bouncePlane);
        }

        return ApplySharedProperties(particleSystem, element, name, visible, delayWhenScrolling, listOffset, bounds, sceneParams, screenWidth, screenHeight);
    }

    private static UIShapeTypeList ReadShapeTypeList(XElement element)
    {
        UIShapeTypeList shapeTypes = new UIShapeTypeList();
        XElement? shapeTypesElement = FindElement(element, "ShapeTypes");
        if (shapeTypesElement is not null)
        {
            foreach (XElement shapeTypeElement in shapeTypesElement.Elements())
            {
                if (string.Equals(shapeTypeElement.Name.LocalName, "ShapeType", StringComparison.OrdinalIgnoreCase))
                {
                    shapeTypes.Add(shapeTypeElement.Value);
                }
            }

            if (!shapeTypes.HasItems)
            {
                shapeTypes.SetFromText(shapeTypesElement.Value);
            }
        }

        foreach (XElement shapeTypeElement in element.Elements())
        {
            if (string.Equals(shapeTypeElement.Name.LocalName, "ShapeType", StringComparison.OrdinalIgnoreCase))
            {
                shapeTypes.Add(shapeTypeElement.Value);
            }
        }

        return shapeTypes;
    }

    private static T ApplySharedProperties<T>(
        T obj,
        XElement element,
        string name,
        bool visible,
        bool delayWhenScrolling,
        int listOffset,
        KHRect bounds,
        KHSceneParams sceneParams,
        int screenWidth,
        int screenHeight,
        UiAspectConstraint? defaultAspectConstraint = null)
        where T : UIObject
    {
        obj.Name = name;
        obj.Visible = visible;
        obj.DelayWhenScrolling = delayWhenScrolling;
        obj.IsSelectObject = ReadBool(element, "IsSelectObject", false);
        obj.ListOffset = listOffset;
        obj.Rect = bounds;
        obj.FixedFileName = ReadString(element, "FixedFileName");
        obj.Condition = ReadString(element, "Condition");
        obj.IsModal = ReadBool(element, "Modal", false);
        obj.AcceptsTextInput = ReadBool(element, "AcceptsTextInput", false);
        obj.InputRole = ReadString(element, "InputRole");
        obj.InputText = ReadString(element, "InputText");
        obj.MaximumInputTextLength = Math.Max(0, ReadInt(element, "MaximumInputTextLength", 64));
        string shaderName = ReadString(element, "Shader");
        if (string.IsNullOrWhiteSpace(shaderName))
        {
            shaderName = ReadString(element, "FirstShader");
        }

        obj.ShaderName = shaderName;
        KHColor? color = ReadOptionalColor(element, "Color");
        obj.Color = color ?? KHColor.Black;
        obj.ColorSet = color.HasValue;
        KHColor? transparentColor = ReadOptionalColor(element, "TransparentColor");
        obj.TransparentColor = transparentColor ?? KHColor.Transparent;
        obj.TransparentColorSet = transparentColor.HasValue;
        obj.BlendMode = ParseBlendMode(ReadString(element, "BlendMode", "superimpose"));
        obj.AspectConstraint = ResolveAspectConstraint(element, defaultAspectConstraint);
        obj.PixelAlphaPosition = ReadInt(element, "PixelAlphaPosition", 0);
        Vector3 rotationSpeed = ReadRawVector3(ReadVectorElement(element, "RotSpeed"));
        Vector3 rotationCenter = ReadScaledVector3(ReadVectorElement(element, "RotationCenter"), screenWidth, screenHeight);
        obj.RotationCenter = new KHPoint(rotationCenter.X, rotationCenter.Y);
        obj.RotationCenterZ = rotationCenter.Z;
        obj.RotationCenterSet = element.Element("RotationCenter") is not null;
        obj.RotationSpeed = new KHPoint(rotationSpeed.X, rotationSpeed.Y);
        obj.RotationSpeedZ = rotationSpeed.Z;
        obj.SceneParams = sceneParams;

        foreach (UiEventAnimation eventAnimation in ReadEventAnimations(element))
        {
            obj.EventAnimations.Add(eventAnimation);
        }

        foreach (UiCannedAnimation cannedAnimation in ReadCannedAnimations(element))
        {
            obj.CannedAnimations.Add(cannedAnimation);
        }

        return obj;
    }

    private static void LoadChildObjects(List<UIObject> children, XElement parentElement, int screenWidth, int screenHeight)
    {
        XElement? objectsElement = parentElement.Element("UIObjects");
        if (objectsElement is null)
        {
            return;
        }

        foreach (XElement childElement in objectsElement.Elements("Element"))
        {
            UIObject? childObject = LoadObject(childElement, screenWidth, screenHeight);
            if (childObject is not null)
            {
                children.Add(childObject);
            }
        }
    }

    private static KHRect ReadBounds(XElement element, int screenWidth, int screenHeight)
    {
        XElement? position = FindElement(element, "Position");
        XElement? center = FindElement(element, "Center");
        XElement? size = FindElement(element, "Size");

        float widthRaw = ReadFloatAttribute(size, "x", float.NaN);
        if (!float.IsFinite(widthRaw))
        {
            widthRaw = ReadFloat(element, "Width", 0f);
        }

        float heightRaw = ReadFloatAttribute(size, "y", float.NaN);
        if (!float.IsFinite(heightRaw))
        {
            heightRaw = ReadFloat(element, "Height", 0f);
        }

        float width = ScaleX(widthRaw, screenWidth);
        float height = ScaleY(heightRaw, screenHeight);

        if (position is not null)
        {
            float x = ScaleX(ReadFloatAttribute(position, "x", 0f), screenWidth);
            float y = ScaleY(ReadFloatAttribute(position, "y", 0f), screenHeight);
            return new KHRect(x, y, width, height);
        }

        if (FindElement(element, "X") is not null || FindElement(element, "Y") is not null)
        {
            float x = ScaleX(ReadFloat(element, "X", 0f), screenWidth);
            float y = ScaleY(ReadFloat(element, "Y", 0f), screenHeight);
            return new KHRect(x, y, width, height);
        }

        if (center is not null)
        {
            float cx = ScaleX(ReadFloatAttribute(center, "x", 0f), screenWidth);
            float cy = ScaleY(ReadFloatAttribute(center, "y", 0f), screenHeight);
            return new KHRect(cx - width / 2f, cy - height / 2f, width, height);
        }

        return new KHRect(0, 0, width, height);
    }

    private static XElement? ReadVectorElement(XElement element, string name)
    {
        return FindElement(element, name);
    }

    private static KHPoint ReadPoint(XElement? element, int screenWidth, int screenHeight)
    {
        if (element is null)
        {
            return KHPoint.Empty;
        }

        float x = ScaleX(ReadFloatAttribute(element, "x", 0f), screenWidth);
        float y = ScaleY(ReadFloatAttribute(element, "y", 0f), screenHeight);
        return new KHPoint(x, y);
    }

    private static Vector3 ReadScaledVector3(XElement? element, int screenWidth, int screenHeight)
    {
        if (element is null)
        {
            return default;
        }

        float x = ScaleX(ReadFloatAttribute(element, "x", 0f), screenWidth);
        float y = ScaleY(ReadFloatAttribute(element, "y", 0f), screenHeight);
        float z = ScaleX(ReadFloatAttribute(element, "z", 0f), screenWidth);
        return new Vector3(x, y, z);
    }

    private static Vector3 ReadRawVector3(XElement? element)
    {
        if (element is null)
        {
            return default;
        }

        float x = ReadFloatAttribute(element, "x", 0f);
        float y = ReadFloatAttribute(element, "y", 0f);
        float z = ReadFloatAttribute(element, "z", 0f);
        return new Vector3(x, y, z);
    }

    private static KHSceneParams ReadSceneParams(XElement element, int screenWidth, int screenHeight, KHRect bounds)
    {
        XElement? position = FindElement(element, "Position");
        XElement? center = FindElement(element, "Center");
        XElement? size = FindElement(element, "Size");
        XElement? rotation = FindElement(element, "Rotation");

        float sizeZRaw = ReadFloatAttribute(size, "z", float.NaN);
        if (!float.IsFinite(sizeZRaw))
        {
            sizeZRaw = ReadFloat(element, "Depth", 0f);
        }

        KHSceneParams paramsValue = new KHSceneParams
        {
            SizeX = bounds.Width,
            SizeY = bounds.Height,
            SizeZ = ScaleX(sizeZRaw, screenWidth),
            Radius = ScaleX(ReadFloatAttribute(size, "r", 0f), screenWidth),
            Opacity = ReadOpacity(element),
            AngleX = ReadFloatAttribute(rotation, "x", 0f),
            AngleY = ReadFloatAttribute(rotation, "y", 0f),
            AngleZ = ReadFloatAttribute(rotation, "z", 0f)
        };

        if (center is not null)
        {
            paramsValue.CenterX = ScaleX(ReadFloatAttribute(center, "x", 0f), screenWidth);
            paramsValue.CenterY = ScaleY(ReadFloatAttribute(center, "y", 0f), screenHeight);
            paramsValue.CenterZ = ScaleX(ReadFloatAttribute(center, "z", 0f), screenWidth);
            return paramsValue;
        }

        paramsValue.CenterX = bounds.X + bounds.Width / 2f;
        paramsValue.CenterY = bounds.Y + bounds.Height / 2f;
        paramsValue.CenterZ = position is not null
            ? ScaleX(ReadFloatAttribute(position, "z", 0f), screenWidth)
            : ScaleX(ReadFloat(element, "Z", 0f), screenWidth);
        return paramsValue;
    }

    private static TextBindingKind ResolveTextBinding(string subtype, string name)
    {
        string token = NormalizeType(subtype);
        return token switch
        {
            "statictext" => TextBindingKind.Static,
            "template" => TextBindingKind.Template,
            "uitextsubtypetemplate" => TextBindingKind.Template,
            "emulatortext" => TextBindingKind.CurrentEmulator,
            "emulator" => TextBindingKind.CurrentEmulator,
            "emulatorname" => TextBindingKind.CurrentEmulator,
            "system" => TextBindingKind.CurrentEmulator,
            "systemname" => TextBindingKind.CurrentEmulator,
            "categorytext" => TextBindingKind.CurrentCategory,
            "category" => TextBindingKind.CurrentCategory,
            "categoryname" => TextBindingKind.CurrentCategory,
            "gamesystem" => TextBindingKind.CurrentCategory,
            "gamesystemname" => TextBindingKind.CurrentCategory,
            "gamename" => TextBindingKind.CurrentGameName,
            "gamedescription" => TextBindingKind.CurrentGameDescription,
            _ => NormalizeType(name) switch
            {
                "emulatortext" => TextBindingKind.CurrentEmulator,
                "emulatorname" => TextBindingKind.CurrentEmulator,
                "catagorytext" => TextBindingKind.CurrentCategory,
                "categorytext" => TextBindingKind.CurrentCategory,
                "categoryname" => TextBindingKind.CurrentCategory,
                "gamedescription" => TextBindingKind.CurrentGameDescription,
                "gamename" => TextBindingKind.CurrentGameName,
                _ => TextBindingKind.None
            }
        };
    }

    private static TextAlignment ParseAlignment(string alignment)
        => NormalizeType(alignment) switch
        {
            "center" => TextAlignment.Center,
            "right" => TextAlignment.Right,
            _ => TextAlignment.Left
        };

    private static UiBlendMode ParseBlendMode(string blendMode)
        => NormalizeType(blendMode) switch
        {
            "solidalpha" => UiBlendMode.SolidAlpha,
            "sourcealpha" => UiBlendMode.SourceAlpha,
            "fixedalpha" => UiBlendMode.FixedAlpha,
            "keyalpha" => UiBlendMode.KeyAlpha,
            "pixelalpha" => UiBlendMode.PixelAlpha,
            "pulsealpha" => UiBlendMode.PulseAlpha,
            "external" => UiBlendMode.External,
            "superimpose" => UiBlendMode.Superimpose,
            _ => UiBlendMode.Superimpose
        };

    private static UiAspectConstraint ParseAspectConstraint(string value)
        => NormalizeType(value) switch
        {
            "horizontal" => UiAspectConstraint.Horizontal,
            "vertical" => UiAspectConstraint.Vertical,
            "both" => UiAspectConstraint.Both,
            _ => UiAspectConstraint.None
        };

    private static UiAspectConstraint ResolveAspectConstraint(XElement element, UiAspectConstraint? defaultAspectConstraint)
    {
        XElement? aspectElement = FindElement(element, "AspectRatioConstraint");
        if (aspectElement is not null)
        {
            return ParseAspectConstraint(aspectElement.Value.Trim());
        }

        XElement? preserveAspectElement = FindElement(element, "PreserveAspectRatio");
        if (preserveAspectElement is not null)
        {
            return ReadBool(element, "PreserveAspectRatio", false)
                ? UiAspectConstraint.Both
                : UiAspectConstraint.None;
        }

        return defaultAspectConstraint ?? UiAspectConstraint.None;
    }

    private static KHColor ReadColor(XElement parent, string name, KHColor fallback)
        => ReadOptionalColor(parent, name) ?? fallback;

    private static KHColor? ReadOptionalColor(XElement parent, string name)
    {
        XElement? color = FindElement(parent, name);
        if (color is null)
        {
            return null;
        }

        string scalarColor = color.Value.Trim();
        if (!string.IsNullOrWhiteSpace(scalarColor))
        {
            if (int.TryParse(scalarColor, NumberStyles.Integer, CultureInfo.InvariantCulture, out int packedColor))
            {
                return KHColor.FromArgb(
                    255,
                    (packedColor >> 16) & 0xFF,
                    (packedColor >> 8) & 0xFF,
                    packedColor & 0xFF);
            }
        }

        float r = ReadFloatAttribute(color, "r", ReadFloatAttribute(color, "red", 255f));
        float g = ReadFloatAttribute(color, "g", ReadFloatAttribute(color, "green", 255f));
        float b = ReadFloatAttribute(color, "b", ReadFloatAttribute(color, "blue", 255f));
        float a = ReadFloatAttribute(color, "a", ReadFloatAttribute(color, "alpha", 255f));
        return KHColor.FromArgb(ClampColor(a), ClampColor(r), ClampColor(g), ClampColor(b));
    }

    private static TextureAsset BuildTextureAsset(TextureContentKind contentKind, string subtype, string fixedFileName)
        => new()
        {
            ContentKind = contentKind,
            SourceToken = subtype.Trim(),
            SourceKind = ResolveTextureSourceKind(subtype, fixedFileName),
            FixedFileName = fixedFileName.Trim(),
            ResolvedFileName = fixedFileName.Trim()
        };

    private static ModelAsset BuildModelAsset(string subtype, string fixedFileName)
        => new()
        {
            SourceToken = subtype.Trim(),
            FixedFileName = fixedFileName.Trim(),
            ResolvedFileName = fixedFileName.Trim(),
            Format = ResolveModelFormat(fixedFileName)
        };

    private static TextureContentKind ResolveTextureContentKind(string normalizedTextureType)
        => normalizedTextureType switch
        {
            "image" => TextureContentKind.Image,
            "movie" => TextureContentKind.Movie,
            "gif" => TextureContentKind.Movie,
            "swf" => TextureContentKind.Movie,
            "flash" => TextureContentKind.Movie,
            "svg" => TextureContentKind.Svg,
            "color" => TextureContentKind.Color,
            "mandelbrot" => TextureContentKind.Mandelbrot,
            "gradient" => TextureContentKind.Gradient,
            "cornergradient" => TextureContentKind.Gradient,
            "fourcornergradient" => TextureContentKind.Gradient,
            "fourcornersgradient" => TextureContentKind.Gradient,
            _ => TextureContentKind.Unknown
        };

    private static void ApplyProceduralTextureShader(UIShape shape)
    {
        shape.ShaderName = shape.TextureAsset.ContentKind switch
        {
            TextureContentKind.Mandelbrot => "mandelbrot",
            TextureContentKind.Gradient => "gradient",
            _ => shape.ShaderName
        };
    }

    private static (string TextureType, string TextureSubtype) ResolveTextureDefinition(XElement element)
    {
        string textureType = NormalizeType(ReadString(element, "TextureType"));
        string textureSubtype = ReadString(element, "TextureSubtype").Trim();
        return (textureType, textureSubtype);
    }

    private static TextureSourceKind ResolveTextureSourceKind(string subtype, string fixedFileName)
    {
        if (!string.IsNullOrWhiteSpace(fixedFileName))
        {
            return TextureSourceKind.StaticFile;
        }

        return NormalizeType(subtype) switch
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

    private static ModelFormat ResolveModelFormat(string fixedFileName)
        => Path.GetExtension(fixedFileName).ToLowerInvariant() switch
        {
            ".obj" => ModelFormat.WavefrontObj,
            // ".3ds" => ModelFormat.Studio3ds,
            // ".w3d" => ModelFormat.Shockwave3d,
            _ => ModelFormat.Unknown
        };

    private static float ScaleX(float value, int screenWidth) => value / SkinScaleBase * screenWidth;

    private static float ScaleY(float value, int screenHeight) => value / SkinScaleBase * screenHeight;

    private static int ClampColor(float value)
        => Math.Clamp((int)Math.Round(value, MidpointRounding.AwayFromZero), 0, 255);

    private static float ReadOpacity(XElement element)
    {
        string? opacityRaw = FindElement(element, "Opacity")?.Value.Trim();
        if (float.TryParse(opacityRaw, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out float opacity))
        {
            return opacity;
        }

        string? legacyAlphaRaw = FindElement(element, "AlphaVal")?.Value.Trim();
        if (float.TryParse(legacyAlphaRaw, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out float alpha))
        {
            if (alpha > 1.0f)
            {
                alpha /= 255.0f;
            }

            return Math.Clamp(alpha, 0.0f, 1.0f);
        }

        return 1f;
    }

    private static string NormalizeType(string value)
        => new string(value.Where(static ch => !char.IsWhiteSpace(ch) && ch != '_').ToArray()).ToLowerInvariant();

    private static IEnumerable<string> ReadCatalogFileList(XElement parent, string listName, string itemName, string extension)
    {
        XElement? listElement = FindElement(parent, listName);
        if (listElement is null)
        {
            yield break;
        }

        foreach (XElement item in listElement.Elements())
        {
            if (!string.Equals(item.Name.LocalName, itemName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string fileName = NormalizeCatalogFileName(item.Value, extension);
            if (!string.IsNullOrWhiteSpace(fileName))
            {
                yield return fileName;
            }
        }
    }

    private static string NormalizeCatalogFileName(string value, string extension)
    {
        string fileName = Path.GetFileName((value ?? string.Empty).Trim());
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return string.Empty;
        }

        return fileName.EndsWith(extension, StringComparison.OrdinalIgnoreCase)
            ? fileName
            : fileName + extension;
    }

    private static XElement? FindElement(XElement parent, string name)
    {
        XElement? exact = parent.Element(name);
        if (exact is not null)
        {
            return exact;
        }

        foreach (XElement child in parent.Elements())
        {
            if (string.Equals(child.Name.LocalName, name, StringComparison.OrdinalIgnoreCase))
            {
                return child;
            }
        }

        return null;
    }

    private static string ReadString(XElement parent, string name, string fallback = "")
        => FindElement(parent, name)?.Value.Trim() is { Length: > 0 } value ? value : fallback;

    private static int ReadInt(XElement parent, string name, int fallback)
        => int.TryParse(FindElement(parent, name)?.Value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : fallback;

    private static float ReadFloat(XElement parent, string name, float fallback)
        => float.TryParse(FindElement(parent, name)?.Value.Trim(), NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out float value) ? value : fallback;

    private static bool ReadBool(XElement parent, string name, bool fallback)
    {
        string? rawValue = FindElement(parent, name)?.Value.Trim();
        return TryParseBool(rawValue, out bool value) ? value : fallback;
    }

    private static float ReadFloatAttribute(XElement? element, string name, float fallback)
        => float.TryParse(element?.Attribute(name)?.Value, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out float value) ? value : fallback;

    private static bool TryParseBool(string? value, out bool parsed)
    {
        if (bool.TryParse(value, out parsed))
        {
            return true;
        }

        if (string.Equals(value, "1", StringComparison.Ordinal))
        {
            parsed = true;
            return true;
        }

        if (string.Equals(value, "0", StringComparison.Ordinal))
        {
            parsed = false;
            return true;
        }

        parsed = false;
        return false;
    }

    private static IEnumerable<UiEventAnimation> ReadEventAnimations(XElement element)
    {
        XElement? eventAnimationsElement = element.Element("EventAnimations");
        if (eventAnimationsElement is null)
        {
            yield break;
        }

        foreach (XElement eventAnimationElement in eventAnimationsElement.Elements("EventAnimation"))
        {
            string action = eventAnimationElement.Attribute("action")?.Value?.Trim() ?? string.Empty;
            string animation = eventAnimationElement.Attribute("animation")?.Value?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(animation))
            {
                continue;
            }

            yield return new UiEventAnimation
            {
                Canned = false,
                AnimationName = animation,
                EventCode = EventCodeMapper.FromName(action)
            };
        }
    }

    private static IEnumerable<UiCannedAnimation> ReadCannedAnimations(XElement element)
    {
        XElement? cannedAnimationsElement = element.Element("CannedAnimations");
        if (cannedAnimationsElement is null)
        {
            yield break;
        }

        foreach (XElement cannedAnimationElement in cannedAnimationsElement.Elements("CannedAnimation"))
        {
            yield return new UiCannedAnimation
            {
                Animation = cannedAnimationElement.Attribute("animation")?.Value?.Trim() ?? string.Empty,
                Type = cannedAnimationElement.Attribute("type")?.Value?.Trim() ?? string.Empty,
                Start = cannedAnimationElement.Attribute("start")?.Value?.Trim() ?? string.Empty,
                End = cannedAnimationElement.Attribute("end")?.Value?.Trim() ?? string.Empty,
                Rest = cannedAnimationElement.Attribute("rest")?.Value?.Trim() ?? string.Empty,
                Time = cannedAnimationElement.Attribute("time")?.Value?.Trim() ?? string.Empty,
                Delay = cannedAnimationElement.Attribute("delay")?.Value?.Trim() ?? string.Empty,
                In = cannedAnimationElement.Attribute("in")?.Value?.Trim() ?? string.Empty,
                Out = cannedAnimationElement.Attribute("out")?.Value?.Trim() ?? string.Empty,
                Length = cannedAnimationElement.Attribute("length")?.Value?.Trim() ?? string.Empty,
                EventCode = EventCodeMapper.FromName(cannedAnimationElement.Attribute("action")?.Value?.Trim() ?? string.Empty)
            };
        }
    }

    private static IEnumerable<ParticleBouncePlane> ReadBouncePlanes(XElement element, int screenWidth, int screenHeight)
    {
        XElement? bouncePlanesElement = element.Element("BouncePlanes");
        if (bouncePlanesElement is null)
        {
            yield break;
        }

        foreach (XElement bouncePlaneElement in bouncePlanesElement.Descendants("BouncePlane"))
        {
            XElement? planeDefinitionElement = bouncePlaneElement.Element("PlaneDefinition");
            XElement? pointElement = planeDefinitionElement?.Element("Point");
            XElement? normalElement = planeDefinitionElement?.Element("Normal");

            yield return new ParticleBouncePlane
            {
                Friction = ReadFloatAttribute(bouncePlaneElement, "friction", 0.0f),
                Resilience = ReadFloatAttribute(bouncePlaneElement, "resilience", 0.0f),
                Cutoff = ReadFloatAttribute(bouncePlaneElement, "cutoff", 0.0f),
                Point = ReadPoint(pointElement, screenWidth, screenHeight),
                PointZ = ScaleX(ReadFloatAttribute(pointElement, "z", 0.0f), screenWidth),
                Normal = ReadPoint(normalElement, screenWidth, screenHeight),
                NormalZ = ScaleX(ReadFloatAttribute(normalElement, "z", 0.0f), screenWidth)
            };
        }
    }

    private static IEnumerable<SkinShaderFile> ReadShaderFiles(XElement root, string skinFilePath)
    {
        string skinDirectory = Path.GetDirectoryName(skinFilePath) ?? Directory.GetCurrentDirectory();
        string appRoot = Directory.GetParent(skinDirectory)?.FullName ?? skinDirectory;
        HashSet<string> loadedShaderFilePaths = new(StringComparer.OrdinalIgnoreCase);

        XElement? shaderFilesElement = root.Element("ShaderFiles");
        if (shaderFilesElement is not null)
        {
            foreach (XElement shaderFileElement in shaderFilesElement.Elements("ShaderFile"))
            {
                foreach (SkinShaderFile inlineShader in ReadShaderDefinitions(shaderFileElement))
                {
                    yield return inlineShader;
                }

                string shaderFileName = shaderFileElement.Attribute("filename")?.Value?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(shaderFileName) && !shaderFileElement.HasElements)
                {
                    shaderFileName = shaderFileElement.Value.Trim();
                }

                if (string.IsNullOrWhiteSpace(shaderFileName))
                {
                    continue;
                }

                string? shaderFilePath = ResolveShaderFilePath(shaderFileName, skinDirectory, appRoot);
                if (string.IsNullOrWhiteSpace(shaderFilePath))
                {
                    continue;
                }

                if (!loadedShaderFilePaths.Add(shaderFilePath))
                {
                    continue;
                }

                foreach (SkinShaderFile shader in ReadShaderDefinitionsFromFile(shaderFilePath))
                {
                    yield return shader;
                }
            }
        }

        XElement? shadersElement = root.Element("Shaders");
        if (shadersElement is null)
        {
            yield break;
        }

        foreach (SkinShaderFile shader in ReadShaderDefinitions(shadersElement))
        {
            yield return shader;
        }
    }

    private static string? ResolveShaderFilePath(string shaderFileName, string skinDirectory, string appRoot)
    {
        if (Path.IsPathRooted(shaderFileName))
        {
            return CaseInsensitivePath.TryResolveFile(shaderFileName, out string resolvedshaderFileName) ? resolvedshaderFileName : null;
        }

        string normalizedFileName = shaderFileName
            .Replace('\\', Path.DirectorySeparatorChar)
            .Replace('/', Path.DirectorySeparatorChar);

        string[] candidates =
        [
            Path.Combine(skinDirectory, normalizedFileName),
            Path.Combine(appRoot, "shaders", normalizedFileName),
            Path.Combine(appRoot, normalizedFileName)
        ];

        foreach (string candidate in candidates)
        {
            if (CaseInsensitivePath.TryResolveFile(candidate, out string resolvedcandidate))
            {
                return resolvedcandidate;
            }
        }

        return null;
    }

    private static IEnumerable<SkinShaderFile> ReadShaderDefinitionsFromFile(string shaderFilePath)
    {
        XDocument shaderDocument;
        try
        {
            shaderDocument = XDocument.Load(shaderFilePath, LoadOptions.PreserveWhitespace);
        }
        catch
        {
            yield break;
        }

        XElement? root = shaderDocument.Root;
        if (root is null)
        {
            yield break;
        }

        foreach (SkinShaderFile shader in ReadShaderDefinitions(root))
        {
            yield return shader;
        }
    }

    private static IEnumerable<SkinShaderFile> ReadShaderDefinitions(XElement element)
    {
        if (TryReadShaderDefinition(element, out SkinShaderFile? shader))
        {
            yield return shader!;
        }

        foreach (XElement shaderElement in element.Elements("Shader"))
        {
            if (TryReadShaderDefinition(shaderElement, out SkinShaderFile? childShader))
            {
                yield return childShader!;
            }
        }

        foreach (XElement shaderFileElement in element.Elements("ShaderFile"))
        {
            foreach (SkinShaderFile childShader in ReadShaderDefinitions(shaderFileElement))
            {
                yield return childShader;
            }
        }
    }

    private static bool TryReadShaderDefinition(XElement element, out SkinShaderFile? shader)
    {
        string name = ReadString(element, "Name");
        if (string.IsNullOrWhiteSpace(name))
        {
            name = element.Attribute("name")?.Value?.Trim() ?? string.Empty;
        }

        string vertexProgram = ReadString(element, "VertexProgram");
        if (string.IsNullOrWhiteSpace(vertexProgram))
        {
            vertexProgram = element.Attribute("vertex_program")?.Value?.Trim() ?? string.Empty;
        }

        string fragmentProgram = ReadString(element, "FragmentProgram");
        if (string.IsNullOrWhiteSpace(fragmentProgram))
        {
            fragmentProgram = element.Attribute("fragment_program")?.Value?.Trim() ?? string.Empty;
        }

        if (string.IsNullOrWhiteSpace(name) ||
            string.IsNullOrWhiteSpace(vertexProgram) ||
            string.IsNullOrWhiteSpace(fragmentProgram))
        {
            shader = null;
            return false;
        }

        SkinShaderFile parsedShader = new SkinShaderFile
        {
            Name = name,
            VertexProgram = vertexProgram,
            FragmentProgram = fragmentProgram
        };

        foreach (SkinShaderVariable variable in ReadShaderVariables(element))
        {
            parsedShader.Variables.Add(variable);
        }

        shader = parsedShader;
        return true;
    }

    private static IEnumerable<SkinShaderVariable> ReadShaderVariables(XElement shaderElement)
    {
        XElement? shaderVariablesElement = shaderElement.Element("ShaderVariables");
        if (shaderVariablesElement is null)
        {
            yield break;
        }

        // Intentionally parse only ShaderVariable, so disabled xShaderVariable entries are ignored.
        foreach (XElement variableElement in shaderVariablesElement.Elements("ShaderVariable"))
        {
            bool scaled = TryParseBool(variableElement.Attribute("scaled")?.Value?.Trim(), out bool parsedScaled) && parsedScaled;
            yield return new SkinShaderVariable
            {
                Name = variableElement.Attribute("name")?.Value?.Trim() ?? string.Empty,
                Type = variableElement.Attribute("type")?.Value?.Trim() ?? string.Empty,
                DefaultValue = variableElement.Attribute("default")?.Value?.Trim() ?? string.Empty,
                Period = variableElement.Attribute("period")?.Value?.Trim() ?? string.Empty,
                Scaled = scaled
            };
        }
    }

    private static IEnumerable<string> ReadAnimationFiles(XElement root, string skinFilePath)
    {
        XElement? animationFilesElement = root.Element("AnimationFiles");
        if (animationFilesElement is null)
        {
            yield break;
        }

        string skinDirectory = Path.GetDirectoryName(skinFilePath) ?? Directory.GetCurrentDirectory();
        string appRoot = Directory.GetParent(skinDirectory)?.FullName ?? skinDirectory;

        foreach (XElement animationFileElement in animationFilesElement.Elements("AnimationFile"))
        {
            string fileName = animationFileElement.Attribute("filename")?.Value?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(fileName))
            {
                fileName = animationFileElement.Value.Trim();
            }

            if (string.IsNullOrWhiteSpace(fileName))
            {
                continue;
            }

            string? resolvedPath = ResolveAnimationFilePath(fileName, skinDirectory, appRoot);
            if (!string.IsNullOrWhiteSpace(resolvedPath))
            {
                yield return resolvedPath;
            }
        }
    }

    private static string? ResolveAnimationFilePath(string fileName, string skinDirectory, string appRoot)
    {
        if (Path.IsPathRooted(fileName))
        {
            return CaseInsensitivePath.TryResolveFile(fileName, out string resolvedfileName) ? resolvedfileName : null;
        }

        string normalized = fileName.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
        string[] candidates =
        [
            Path.Combine(appRoot, "animations", normalized),
            Path.Combine(skinDirectory, normalized),
            Path.Combine(appRoot, normalized)
        ];

        foreach (string candidate in candidates)
        {
            if (CaseInsensitivePath.TryResolveFile(candidate, out string resolvedcandidate))
            {
                return resolvedcandidate;
            }
        }

        return null;
    }
}


