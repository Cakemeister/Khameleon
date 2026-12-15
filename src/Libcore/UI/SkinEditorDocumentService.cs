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
using System.Text;
using System.Globalization;
using System.Xml.Linq;
using Khameleon.LibCore.Input;
using Khameleon.LibCore.Primitives;

namespace Khameleon.LibCore.UI;

public static class SkinEditorDocumentService
{
    private const int DefaultSkinWidth = 8192;
    private const int DefaultSkinHeight = 8192;
    private const float DefaultStageWidth = 1920.0f;
    private const float DefaultStageHeight = 1080.0f;
    private const float SkinCoordinateBase = 8192.0f;
    private static readonly AsyncLocal<StageDimensions?> CurrentStageDimensions = new();
    private static float BaseStageWidth => CurrentStageDimensions.Value?.Width ?? DefaultStageWidth;
    private static float BaseStageHeight => CurrentStageDimensions.Value?.Height ?? DefaultStageHeight;

    private sealed record StageDimensions(float Width, float Height);

    public static bool TryLoad(
        string skinFilePath,
        out Skin skin,
        out string content,
        out string error)
    {
        skin = new Skin();
        content = string.Empty;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(skinFilePath))
        {
            error = "Skin file path is required.";
            return false;
        }

        if (!File.Exists(skinFilePath))
        {
            error = "Skin file not found.";
            return false;
        }

        Skin? loaded = SkinLoader.Load(skinFilePath, DefaultSkinWidth, DefaultSkinHeight);
        if (loaded is null)
        {
            error = "Skin could not be parsed by LibCore.";
            return false;
        }

        string loadedContent = File.ReadAllText(skinFilePath);
        skin = loaded;
        content = loadedContent;
        return true;
    }

    public static bool TryLoad(
        string skinFilePath,
        int screenWidth,
        int screenHeight,
        out Skin skin,
        out XDocument document,
        out string content,
        out string error)
    {
        skin = new Skin();
        document = new XDocument();
        content = string.Empty;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(skinFilePath))
        {
            error = "Skin file path is required.";
            return false;
        }

        if (!File.Exists(skinFilePath))
        {
            error = "Skin file not found.";
            return false;
        }

        Skin? loaded = SkinLoader.Load(skinFilePath, screenWidth, screenHeight);
        if (loaded is null)
        {
            error = "Skin could not be parsed by LibCore.";
            return false;
        }

        string loadedContent = File.ReadAllText(skinFilePath);
        XDocument loadedDocument = XDocument.Parse(loadedContent, LoadOptions.PreserveWhitespace);
        skin = loaded;
        document = loadedDocument;
        content = loadedContent;
        return true;
    }

    public static bool TrySave(
        string skinFilePath,
        string content,
        out Skin skin,
        out string savedContent,
        out string error)
    {
        skin = new Skin();
        savedContent = string.Empty;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(skinFilePath))
        {
            error = "Skin file path is required.";
            return false;
        }

        string incomingContent = content ?? string.Empty;
        if (string.IsNullOrWhiteSpace(incomingContent))
        {
            error = "Skin content is empty.";
            return false;
        }

        string tempFilePath = Path.Combine(Path.GetTempPath(), "khameleon-skin-" + Guid.NewGuid().ToString("N") + ".skn");
        try
        {
            File.WriteAllText(tempFilePath, incomingContent, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            Skin? parsed = SkinLoader.Load(tempFilePath, DefaultSkinWidth, DefaultSkinHeight);
            if (parsed is null)
            {
                error = "Skin could not be parsed by LibCore.";
                return false;
            }

            string? directory = Path.GetDirectoryName(skinFilePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(skinFilePath, incomingContent, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            Skin? savedParsed = SkinLoader.Load(skinFilePath, DefaultSkinWidth, DefaultSkinHeight);
            if (savedParsed is null)
            {
                error = "Saved skin could not be parsed by LibCore.";
                return false;
            }

            skin = savedParsed;
            savedContent = File.ReadAllText(skinFilePath);
            return true;
        }
        finally
        {
            try
            {
                if (File.Exists(tempFilePath))
                {
                    File.Delete(tempFilePath);
                }
            }
            catch
            {
            }
        }
    }

    public static bool TryParseContent(
        string content,
        int screenWidth,
        int screenHeight,
        out Skin skin,
        out XDocument document,
        out string normalizedContent,
        out string error)
    {
        skin = new Skin();
        document = new XDocument();
        normalizedContent = string.Empty;
        error = string.Empty;

        string incomingContent = content ?? string.Empty;
        if (string.IsNullOrWhiteSpace(incomingContent))
        {
            error = "Skin content is empty.";
            return false;
        }

        XDocument parsedDocument;
        try
        {
            parsedDocument = XDocument.Parse(incomingContent, LoadOptions.PreserveWhitespace);
        }
        catch (Exception ex)
        {
            error = $"Skin XML could not be parsed: {ex.Message}";
            return false;
        }

        string tempFilePath = Path.Combine(Path.GetTempPath(), "khameleon-skin-parse-" + Guid.NewGuid().ToString("N") + ".skn");
        try
        {
            File.WriteAllText(tempFilePath, incomingContent, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            Skin? parsed = SkinLoader.Load(tempFilePath, screenWidth, screenHeight);
            if (parsed is null)
            {
                error = "Skin could not be parsed by LibCore.";
                return false;
            }

            skin = parsed;
            document = parsedDocument;
            normalizedContent = incomingContent;
            return true;
        }
        finally
        {
            try
            {
                if (File.Exists(tempFilePath))
                {
                    File.Delete(tempFilePath);
                }
            }
            catch
            {
            }
        }
    }

    public static bool TrySave(
        string skinFilePath,
        Skin skin,
        XDocument document,
        int screenWidth,
        int screenHeight,
        out Skin savedSkin,
        out XDocument savedDocument,
        out string savedContent,
        out string error)
    {
        savedSkin = new Skin();
        savedDocument = new XDocument();
        savedContent = string.Empty;
        error = string.Empty;

        if (!TryApplySkinToDocument(skin, document, screenWidth, screenHeight, out error))
        {
            return false;
        }

        string declaration = document.Declaration is null
            ? string.Empty
            : document.Declaration + Environment.NewLine;
        string content = declaration + document.ToString(SaveOptions.DisableFormatting);
        if (!TrySave(skinFilePath, content, out _, out string validatedContent, out error))
        {
            return false;
        }

        if (!TryLoad(skinFilePath, screenWidth, screenHeight, out Skin reloaded, out XDocument reloadedDocument, out string reloadedContent, out error))
        {
            return false;
        }

        savedSkin = reloaded;
        savedDocument = reloadedDocument;
        savedContent = reloadedContent;
        return true;
    }

    public static bool TryRender(
        Skin skin,
        XDocument document,
        out XDocument renderedDocument,
        out string renderedContent,
        out string error)
        => TryRender(skin, document, (int)DefaultStageWidth, (int)DefaultStageHeight, out renderedDocument, out renderedContent, out error);

    public static bool TryRender(
        Skin skin,
        XDocument document,
        int screenWidth,
        int screenHeight,
        out XDocument renderedDocument,
        out string renderedContent,
        out string error)
    {
        renderedDocument = new XDocument(document);
        renderedContent = string.Empty;
        error = string.Empty;

        if (!TryApplySkinToDocument(skin, renderedDocument, screenWidth, screenHeight, out error))
        {
            renderedDocument = new XDocument();
            return false;
        }

        string declaration = renderedDocument.Declaration is null
            ? string.Empty
            : renderedDocument.Declaration + Environment.NewLine;
        renderedContent = declaration + renderedDocument.ToString(SaveOptions.DisableFormatting);
        return true;
    }

    private static bool TryApplySkinToDocument(Skin skin, XDocument document, int screenWidth, int screenHeight, out string error)
    {
        StageDimensions? previous = CurrentStageDimensions.Value;
        CurrentStageDimensions.Value = new StageDimensions(Math.Max(1, screenWidth), Math.Max(1, screenHeight));
        try
        {
            return TryApplySkinToDocument(skin, document, out error);
        }
        finally
        {
            CurrentStageDimensions.Value = previous;
        }
    }

    private static bool TryApplySkinToDocument(Skin skin, XDocument document, out string error)
    {
        error = string.Empty;
        if (document.Root is null)
        {
            error = "Skin document is not loaded.";
            return false;
        }

        XElement? screenListElement = FindXmlChild(document.Root, "ScreenList");
        if (screenListElement is null)
        {
            error = "Skin document does not contain a ScreenList.";
            return false;
        }

        SetIntChild(document.Root, "Version", skin.Version);
        SetStringChild(document.Root, "SoundMapFile", skin.SoundMapFile);
        SetCatalogListChild(document.Root, "Emulators", "Emulator", skin.Emulators);
        SetCatalogListChild(document.Root, "GameCategories", "GameCategory", skin.GameCategories);
        if (skin.CurrentScreenIndexExplicitlySet)
        {
            SetIntChild(document.Root, "CurrentScreenIndex", Math.Max(0, skin.CurrentScreenIndex));
        }

        List<XElement> screenElements = screenListElement.Elements()
            .Where(static element => IsXmlElement(element, "Screen"))
            .ToList();
        for (int screenIndex = 0; screenIndex < skin.Screens.Count; screenIndex++)
        {
            SkinScreen screen = skin.Screens[screenIndex];
            XElement screenElement;
            if (screenIndex < screenElements.Count)
            {
                screenElement = screenElements[screenIndex];
            }
            else
            {
                screenElement = CreateScreenElement(screen);
                screenListElement.Add(screenElement);
                screenElements.Add(screenElement);
            }

            SetStringChild(screenElement, "Name", screen.Name);
            SetStringChild(screenElement, "ListItemType", screen.ListItemType);
            SetStringChild(screenElement, "EmulatorFile", screen.EmulatorFile);
            SetStringChild(screenElement, "GameCategoryFile", screen.GameCategoryFile);

            XElement? backgroundElement = FindXmlChild(screenElement, "Background");
            if (screen.BackgroundObject is not null)
            {
                if (backgroundElement is null)
                {
                    XElement? uiObjectsElementBefore = FindXmlChild(screenElement, "UIObjects");
                    backgroundElement = new XElement("Background");
                    if (uiObjectsElementBefore is not null)
                    {
                        uiObjectsElementBefore.AddBeforeSelf(backgroundElement);
                    }
                    else
                    {
                        screenElement.Add(backgroundElement);
                    }
                }

                ApplyObjectToSource(backgroundElement, screen.BackgroundObject);
            }
            else
            {
                backgroundElement?.Remove();
            }

            XElement uiObjectsElement = EnsureXmlChild(screenElement, "UIObjects");

            List<XElement> objectElements = uiObjectsElement.Elements()
                .Where(static element => IsXmlElement(element, "Element"))
                .ToList();
            HashSet<XElement> usedElements = [];
            foreach (UIObject obj in screen.Objects)
            {
                XElement? element = FindBestObjectElement(objectElements, usedElements, obj);
                if (element is null)
                {
                    element = new XElement("Element");
                    uiObjectsElement.Add(element);
                    objectElements.Add(element);
                }

                usedElements.Add(element);
                ApplyObjectToSource(element, obj);
            }

            foreach (XElement unusedElement in objectElements.Where(element => !usedElements.Contains(element)).ToList())
            {
                unusedElement.Remove();
            }
        }

        foreach (XElement unusedScreen in screenElements.Skip(skin.Screens.Count).ToList())
        {
            unusedScreen.Remove();
        }

        return true;
    }

    private static XElement CreateScreenElement(SkinScreen screen)
        => new(
            "Screen",
            new XElement("Name", screen.Name),
            new XElement("ListItemType", screen.ListItemType),
            new XElement("EmulatorFile", screen.EmulatorFile),
            new XElement("GameCategoryFile", screen.GameCategoryFile),
            new XElement("UIObjects"));

    private static XElement? FindBestObjectElement(List<XElement> elements, HashSet<XElement> usedElements, UIObject obj)
    {
        string expectedName = obj.Name;
        string expectedType = GetSkinTypeName(obj);
        XElement? byNameAndType = elements.FirstOrDefault(element =>
            !usedElements.Contains(element)
            && string.Equals(ReadXmlString(element, "Name"), expectedName, StringComparison.OrdinalIgnoreCase)
            && string.Equals(ReadXmlString(element, "Type"), expectedType, StringComparison.OrdinalIgnoreCase));
        if (byNameAndType is not null)
        {
            return byNameAndType;
        }

        XElement? byType = elements.FirstOrDefault(element =>
            !usedElements.Contains(element)
            && string.Equals(ReadXmlString(element, "Type"), expectedType, StringComparison.OrdinalIgnoreCase));
        return byType ?? elements.FirstOrDefault(element => !usedElements.Contains(element));
    }

    private static void ApplyObjectToSource(XElement element, UIObject obj)
    {
        EnsureObjectGeometry(obj);
        KHRect bounds = obj.Rect;
        float centerX = bounds.X + (bounds.Width / 2.0f);
        float centerY = bounds.Y + (bounds.Height / 2.0f);

        XElement? centerElement = FindXmlChild(element, "Center");
        XElement? positionElement = FindXmlChild(element, "Position");
        XElement sizeElement = EnsureXmlChild(element, "Size");
        if (centerElement is null && positionElement is null && FindXmlChild(element, "X") is null && FindXmlChild(element, "Y") is null)
        {
            centerElement = new XElement("Center");
            sizeElement.AddBeforeSelf(centerElement);
        }

        if (centerElement is not null)
        {
            SetSkinCoordinateAttribute(centerElement, "x", centerX, BaseStageWidth);
            SetSkinCoordinateAttribute(centerElement, "y", centerY, BaseStageHeight);
            SetSkinCoordinateAttribute(centerElement, "z", obj.SceneParams.CenterZ, BaseStageWidth);
        }

        if (positionElement is not null)
        {
            SetSkinCoordinateAttribute(positionElement, "x", bounds.X, BaseStageWidth);
            SetSkinCoordinateAttribute(positionElement, "y", bounds.Y, BaseStageHeight);
            SetSkinCoordinateAttribute(positionElement, "z", obj.SceneParams.CenterZ, BaseStageWidth);
        }

        SetSkinCoordinateAttribute(sizeElement, "x", bounds.Width, BaseStageWidth);
        SetSkinCoordinateAttribute(sizeElement, "y", bounds.Height, BaseStageHeight);
        if (sizeElement.Attribute("z") is not null || obj.SceneParams.SizeZ > 0.0f)
        {
            SetSkinCoordinateAttribute(sizeElement, "z", obj.SceneParams.SizeZ, BaseStageWidth);
        }

        UpdateScalarChildIfPresent(element, "X", bounds.X, BaseStageWidth);
        UpdateScalarChildIfPresent(element, "Y", bounds.Y, BaseStageHeight);
        UpdateScalarChildIfPresent(element, "Z", obj.SceneParams.CenterZ, BaseStageWidth);
        UpdateScalarChildIfPresent(element, "Width", bounds.Width, BaseStageWidth);
        UpdateScalarChildIfPresent(element, "Height", bounds.Height, BaseStageHeight);

        SetStringChild(element, "Type", GetSkinTypeName(obj));
        SetStringChild(element, "Name", obj.Name);
        SetBoolChild(element, "Visible", obj.Visible);
        SetBoolChild(element, "DelayWhenScrolling", obj.DelayWhenScrolling);
        SetBoolChild(element, "IsSelectObject", obj.IsSelectObject);
        SetIntChild(element, "ListOffset", obj.ListOffset);
        SetStringChild(element, "FixedFileName", obj.FixedFileName);
        SetStringChild(element, "Condition", obj.Condition);
        SetBoolChild(element, "Modal", obj.IsModal);
        SetBoolChild(element, "AcceptsTextInput", obj.AcceptsTextInput);
        SetStringChild(element, "InputRole", obj.InputRole);
        SetStringChild(element, "InputText", obj.InputText);
        SetIntChild(element, "MaximumInputTextLength", Math.Max(0, obj.MaximumInputTextLength));
        SetStringChild(element, "Shader", obj.ShaderName);
        SetOptionalColorChild(element, "Color", obj.ColorSet ? obj.Color : null);
        SetOptionalColorChild(element, "TransparentColor", obj.TransparentColorSet ? obj.TransparentColor : null);
        SetStringChild(element, "BlendMode", obj.BlendMode.ToString());
        SetStringChild(element, "AspectRatioConstraint", obj.AspectConstraint.ToString());
        SetIntChild(element, "PixelAlphaPosition", obj.PixelAlphaPosition);
        SetVectorChild(element, "Rotation", obj.SceneParams.AngleX, obj.SceneParams.AngleY, obj.SceneParams.AngleZ, scale: false);
        SetOptionalVectorChild(element, "RotationCenter", obj.RotationCenter.X, obj.RotationCenter.Y, obj.RotationCenterZ, scale: true, obj.RotationCenterSet);
        SetVectorChild(element, "RotSpeed", obj.RotationSpeed.X, obj.RotationSpeed.Y, obj.RotationSpeedZ, scale: false);
        SetFloatChild(element, "Opacity", obj.SceneParams.Opacity, scale: false);
        SetEventAnimationsChild(element, obj.EventAnimations);
        SetCannedAnimationsChild(element, obj.CannedAnimations);

        switch (obj)
        {
            case UIGameList gameList:
                ApplyGameListToSource(element, gameList);
                break;
            case UIText text:
                ApplyTextToSource(element, text);
                break;
            case UIMultiline multiline:
                ApplyMultilineToSource(element, multiline);
                break;
            case UIImage image:
                ApplyImageToSource(element, image);
                break;
            case UIMovie movie:
                ApplyMovieToSource(element, movie);
                break;
            case UIGrid grid:
                ApplyGridToSource(element, grid);
                break;
            case UIShape shape:
                ApplyShapeToSource(element, shape);
                break;
            case UIParticleSystem particleSystem:
                ApplyParticleSystemToSource(element, particleSystem);
                break;
            case UIButton button:
                ApplyButtonToSource(element, button);
                break;
            case UIPanel panel:
                SetColorChild(element, "BackgroundColor", panel.BackgroundColor);
                SetColorChild(element, "BorderColor", panel.BorderColor);
                SetIntChild(element, "PageSize", Math.Max(1, panel.PageSize));
                ApplyObjectListToSource(element, panel.Children);
                break;
            case UIWindow window:
                SetStringChild(element, "Title", window.Title);
                SetColorChild(element, "TitleBarColor", window.TitleBarColor);
                SetColorChild(element, "TitleColor", window.TitleColor);
                SetColorChild(element, "BackgroundColor", window.BackgroundColor);
                ApplyObjectListToSource(element, window.Children);
                break;
        }
    }

    private static void ApplyObjectListToSource(XElement parentElement, List<UIObject> objects)
    {
        XElement? uiObjectsElement = FindXmlChild(parentElement, "UIObjects");
        if (objects.Count == 0)
        {
            uiObjectsElement?.Remove();
            return;
        }

        uiObjectsElement ??= new XElement("UIObjects");
        if (uiObjectsElement.Parent is null)
        {
            parentElement.Add(uiObjectsElement);
        }

        List<XElement> objectElements = uiObjectsElement.Elements()
            .Where(static element => IsXmlElement(element, "Element"))
            .ToList();
        HashSet<XElement> usedElements = [];
        foreach (UIObject obj in objects)
        {
            XElement? element = FindBestObjectElement(objectElements, usedElements, obj);
            if (element is null)
            {
                element = new XElement("Element");
                uiObjectsElement.Add(element);
                objectElements.Add(element);
            }

            usedElements.Add(element);
            ApplyObjectToSource(element, obj);
        }

        foreach (XElement unusedElement in objectElements.Where(element => !usedElements.Contains(element)).ToList())
        {
            unusedElement.Remove();
        }
    }

    private static void ApplyGameListToSource(XElement element, UIGameList gameList)
    {
        SetStringChild(element, "Name", gameList.Name);
        SetStringChild(element, "Title", gameList.Title);
        SetStringChild(element, "Alignment", gameList.Alignment.ToString());
        SetColorChild(element, "Color", gameList.ForeColor);
        SetStringChild(element, "FontName", gameList.FontName);
        SetFloatChild(element, "FontSize", gameList.FontSize, scale: true, editorSpan: BaseStageHeight);
        SetStringChild(element, "CenterFontName", gameList.CenterFontName);
        SetFloatChild(element, "CenterFontSize", gameList.CenterFontSize, scale: true, editorSpan: BaseStageHeight);
        SetStringChild(element, "TopFontName", gameList.TopFontName);
        SetFloatChild(element, "TopFontSize", gameList.TopFontSize, scale: true, editorSpan: BaseStageHeight);
        SetStringChild(element, "BottomFontName", gameList.BottomFontName);
        SetFloatChild(element, "BottomFontSize", gameList.BottomFontSize, scale: true, editorSpan: BaseStageHeight);
        SetIntChild(element, "VisibleItemCount", Math.Max(1, gameList.VisibleItemCount));
        SetIntChild(element, "TopCount", gameList.TopCount);
        SetIntChild(element, "BottomCount", gameList.BottomCount);
        SetBoolChild(element, "VerticalOrientation", gameList.VerticalOrientation);
        SetBoolChild(element, "Animated", gameList.Animated);
        SetBoolChild(element, "UseImage", gameList.UseImageIfAvailable);
        SetStringChild(element, "TextureSubtype", gameList.TextureSubtype);
        SetBoolChild(element, "WrapAround", gameList.WrapAround);
        SetBoolChild(element, "ShowTextWhenImageMissing", gameList.ShowTextWhenImageMissing);
        SetBoolChild(element, "FollowCylinderCurvature", gameList.FollowCylinderCurvature);
        SetFloatChild(element, "CylinderSurfaceInset", gameList.CylinderSurfaceInset, scale: true, editorSpan: BaseStageHeight);
        SetFloatChild(element, "CylinderDepthDiameter", gameList.CylinderDepthDiameter, scale: true, editorSpan: BaseStageWidth);
        SetBoolChild(element, "AllowGenericItemNavigation", gameList.AllowGenericItemNavigation);
        SetFloatChild(element, "TriggeredAnimationDurationMs", (float)gameList.TriggeredAnimationDurationOverride.TotalMilliseconds, scale: false);
        SetFloatChild(element, "CenterSizeMultiplier", gameList.CenterSizeMultiplier, scale: false);
        SetColorChild(element, "CenterColor", gameList.HighlightColor);
        SetColorChild(element, "AccentColor", gameList.AccentColor);
        SetColorChild(element, "TopColor", gameList.TopColor);
        SetColorChild(element, "BottomColor", gameList.BottomColor);
        SetColorChild(element, "BackgroundColor", gameList.PanelColor);
        SetBoolChild(element, "TopBold", gameList.TopBold);
        SetBoolChild(element, "TopItalic", gameList.TopItalic);
        SetBoolChild(element, "TopDrawBackground", gameList.TopDrawBackground);
        SetColorChild(element, "TopBackgroundColor", gameList.TopBackgroundColor);
        SetBoolChild(element, "TopHasShadow", gameList.TopHasShadow);
        SetIntChild(element, "TopShadowDepth", gameList.TopShadowDepth);
        SetIntChild(element, "TopShadowDir", gameList.TopShadowDirection);
        SetBoolChild(element, "CenterBold", gameList.CenterBold);
        SetBoolChild(element, "CenterItalic", gameList.CenterItalic);
        SetBoolChild(element, "CenterDrawBackground", gameList.CenterDrawBackground);
        SetColorChild(element, "CenterBackgroundColor", gameList.CenterBackgroundColor);
        SetBoolChild(element, "CenterHasShadow", gameList.CenterHasShadow);
        SetIntChild(element, "CenterShadowDepth", gameList.CenterShadowDepth);
        SetIntChild(element, "CenterShadowDir", gameList.CenterShadowDirection);
        SetBoolChild(element, "BottomBold", gameList.BottomBold);
        SetBoolChild(element, "BottomItalic", gameList.BottomItalic);
        SetBoolChild(element, "BottomDrawBackground", gameList.BottomDrawBackground);
        SetColorChild(element, "BottomBackgroundColor", gameList.BottomBackgroundColor);
        SetBoolChild(element, "BottomHasShadow", gameList.BottomHasShadow);
        SetIntChild(element, "BottomShadowDepth", gameList.BottomShadowDepth);
        SetIntChild(element, "BottomShadowDir", gameList.BottomShadowDirection);
        SetVectorChild(element, "TopSpacing", gameList.TopSpacing.X, gameList.TopSpacing.Y, gameList.TopSpacing.Z, scale: true);
        SetVectorChild(element, "CenterSpacing", gameList.CenterSpacing.X, gameList.CenterSpacing.Y, gameList.CenterSpacing.Z, scale: true);
        SetVectorChild(element, "BottomSpacing", gameList.BottomSpacing.X, gameList.BottomSpacing.Y, gameList.BottomSpacing.Z, scale: true);
        SetVectorChild(element, "TopAngleSpacing", gameList.TopAngleSpacing.X, gameList.TopAngleSpacing.Y, gameList.TopAngleSpacing.Z, scale: false);
        SetVectorChild(element, "CenterAngleSpacing", gameList.CenterAngleSpacing.X, gameList.CenterAngleSpacing.Y, gameList.CenterAngleSpacing.Z, scale: false);
        SetVectorChild(element, "BottomAngleSpacing", gameList.BottomAngleSpacing.X, gameList.BottomAngleSpacing.Y, gameList.BottomAngleSpacing.Z, scale: false);
    }

    private static void ApplyTextToSource(XElement element, UIText text)
    {
        SetStringChild(element, "Subtype", text.Subtype);
        SetStringChild(element, "Text", text.Text);
        SetStringChild(element, "Template", text.Template);
        SetStringChild(element, "FontName", text.FontName);
        SetFloatChild(element, "FontSize", text.FontSize, scale: true, editorSpan: BaseStageHeight);
        SetStringChild(element, "Alignment", text.Alignment.ToString());
        SetBoolChild(element, "Bold", text.FontStyle == TextStyle.Bold);
        SetBoolChild(element, "Italic", text.Italic);
        SetBoolChild(element, "UnderLine", text.Underline);
        SetColorChild(element, "Color", text.ForeColor);
        SetOptionalColorChild(element, "BackgroundColor", text.BackColor);
        SetBoolChild(element, "HasShadow", text.HasShadow);
        SetIntChild(element, "ShadowDirection", text.ShadowDirection);
        SetIntChild(element, "ShadowDepth", text.ShadowDepth);
        SetIntChild(element, "ExtrudeDepth", text.ExtrudeDepth);
        SetIntChild(element, "ExtrudeDirection", text.ExtrudeDirection);
        SetBoolChild(element, "UseImage", text.UseImageIfAvailable);
    }

    private static void ApplyMultilineToSource(XElement element, UIMultiline multiline)
    {
        SetStringChild(element, "Text", multiline.Text);
        SetStringChild(element, "Citation", multiline.Citation);
        SetStringChild(element, "FontName", multiline.FontName);
        SetFloatChild(element, "FontSize", multiline.FontSize, scale: true, editorSpan: BaseStageHeight);
        SetColorChild(element, "Color", multiline.ForeColor);
        SetFloatChild(element, "VerticalSpacing", multiline.VerticalSpacing, scale: true, editorSpan: BaseStageHeight);
        SetIntChild(element, "TimeInterval", multiline.TimeIntervalMilliseconds);
        SetBoolChild(element, "HasShadow", multiline.HasShadow);
        SetIntChild(element, "ShadowDirection", multiline.ShadowDirection);
        SetIntChild(element, "ShadowDepth", multiline.ShadowDepth);
        SetStringChild(element, "Alignment", multiline.Alignment.ToString());
    }

    private static void ApplyImageToSource(XElement element, UIImage image)
    {
        SetStringChild(element, "Subtype", image.Subtype);
        SetStringChild(element, "FixedFileName", FirstNonWhiteSpace(image.Asset.FixedFileName, image.FixedFileName));
        SetFloatChild(element, "Opacity", image.Opacity, scale: false);
        SetVectorChild(element, "ScrollSpeed", image.ScrollSpeedX, image.ScrollSpeedY, image.ScrollSpeedZ, scale: true);
    }

    private static void ApplyMovieToSource(XElement element, UIMovie movie)
    {
        SetStringChild(element, "Subtype", movie.Subtype);
        SetStringChild(element, "FixedFileName", FirstNonWhiteSpace(movie.Asset.FixedFileName, movie.FixedFileName));
        SetFloatChild(element, "Opacity", movie.Opacity, scale: false);
        SetBoolChild(element, "Loop", movie.Loop);
    }

    private static void ApplyShapeToSource(XElement element, UIShape shape)
    {
        SetStringChild(element, "Subtype", shape.Subtype);
        SetBoolChild(element, "Wireframe", shape.IsWireframe);
        SetColorChild(element, "Color", shape.FillColor);
        SetFloatChild(element, "Opacity", shape.Opacity, scale: false);
        SetFloatChild(element, "StartAngle", shape.StartAngle, scale: false);
        SetFloatChild(element, "SweepAngle", shape.SweepAngle, scale: false);
        SetFloatChild(element, "StrokeWidth", shape.StrokeWidth, scale: true, editorSpan: BaseStageHeight);
        SetIntChild(element, "CylinderCapSegments", Math.Max(0, shape.CylinderCapSegments));
        SetFloatChild(element, "CylinderCapSegmentAngle", shape.CylinderCapSegmentAngle, scale: false);
        SetFloatChild(element, "CylinderRotationStep", shape.CylinderRotationStep, scale: false);
        SetColorChild(element, "CylinderCapSegmentColor", shape.CylinderCapSegmentColor);
        SetColorChild(element, "CylinderCapAlternateSegmentColor", shape.CylinderCapAlternateSegmentColor);
        SetStringChild(element, "TextureType", ToSkinTextureType(shape.TextureAsset.ContentKind));
        SetStringChild(element, "TextureSubtype", shape.TextureAsset.SourceToken);
        SetStringChild(element, "FixedFileName", FirstNonWhiteSpace(shape.TextureAsset.FixedFileName, shape.ModelAsset.FixedFileName, shape.FixedFileName));
    }

    private static void ApplyGridToSource(XElement element, UIGrid grid)
    {
        ApplyShapeToSource(element, grid);
        SetIntChild(element, "HorizCount", Math.Max(1, grid.HorizontalCount));
        SetIntChild(element, "VertCount", Math.Max(1, grid.VerticalCount));
        SetVectorChild(element, "Spacing", grid.Spacing.X, grid.Spacing.Y, grid.Spacing.Z, scale: true);
        SetBoolChild(element, "ShowTextWhenImageMissing", grid.ShowTextWhenImageMissing);
        SetStringChild(element, "FontName", grid.FallbackFontName);
        SetFloatChild(element, "FontSize", grid.FallbackFontSize, scale: true, editorSpan: BaseStageHeight);
        SetColorChild(element, "TextColor", grid.FallbackTextColor);

        if (grid.Frame is null)
        {
            FindXmlChild(element, "Frame")?.Remove();
            return;
        }

        XElement frameElement = EnsureXmlChild(element, "Frame");
        ApplyObjectToSource(frameElement, grid.Frame);
        SetVectorChild(frameElement, "Boundary", grid.BoundaryX, grid.BoundaryY, grid.BoundaryZ, scale: true);
    }

    private static void ApplyParticleSystemToSource(XElement element, UIParticleSystem particleSystem)
    {
        SetStringChild(element, "ParticleType", particleSystem.ParticleType);
        SetStringChild(element, "ParticleSubtype", particleSystem.ParticleSubtype);
        SetStringChild(element, "TextureType", ToSkinTextureType(particleSystem.TextureContentKind));
        SetStringChild(element, "TextureSubtype", particleSystem.TextureSubtype);
        SetStringChild(element, "ParticleTextureStyle", particleSystem.ParticleTextureStyle);
        SetStringChild(element, "FixedFileName", FirstNonWhiteSpace(particleSystem.TextureAsset.FixedFileName, particleSystem.FixedFileName));
        SetColorChild(element, "ColorVariance", particleSystem.ColorVariance);
        SetShapeTypesChild(element, particleSystem.ShapeTypes);
        SetFloatChild(element, "Lifetime", particleSystem.Lifetime, scale: false);
        SetFloatChild(element, "SizeVariance", particleSystem.SizeVariance, scale: false);
        SetIntChild(element, "ParticleCount", particleSystem.ParticleCount);
        SetFloatChild(element, "EmissionRate", particleSystem.EmissionRate, scale: false);
        SetFloatChild(element, "EmissionInterval", particleSystem.EmissionInterval, scale: false);
        SetFloatChild(element, "EmissionDelay", particleSystem.EmissionDelay, scale: false);
        SetBoolChild(element, "AllowFlatRandomRotation", particleSystem.AllowFlatRandomRotation);
        SetBoolChild(element, "EmitSingleParticle", particleSystem.EmitSingleParticle);
        SetVectorChild(element, "Speed", particleSystem.TranslationSpeed.X, particleSystem.TranslationSpeed.Y, particleSystem.TranslationSpeedZ, scale: true);
        SetVectorChild(element, "SpeedVariance", particleSystem.SpeedVariance.X, particleSystem.SpeedVariance.Y, particleSystem.SpeedVarianceZ, scale: true);
        SetVectorChildMixed(element, "RotSpeedVariance", particleSystem.RotSpeedVariance.X, particleSystem.RotSpeedVariance.Y, particleSystem.RotSpeedVarianceZ, scaleXY: true, scaleZ: false);
        SetVectorChild(element, "PositionVariance", particleSystem.PositionVariance.X, particleSystem.PositionVariance.Y, particleSystem.PositionVarianceZ, scale: true);
        SetVectorChild(element, "Gravity", particleSystem.Gravity.X, particleSystem.Gravity.Y, particleSystem.GravityZ, scale: true);
        SetBouncePlanesChild(element, particleSystem.BouncePlanes);
    }

    private static void ApplyButtonToSource(XElement element, UIButton button)
    {
        SetStringChild(element, "Text", button.Text);
        SetStringChild(element, "Action", button.Action);
        SetStringChild(element, "FontName", button.FontName);
        SetFloatChild(element, "FontSize", button.FontSize, scale: true, editorSpan: BaseStageHeight);
        SetColorChild(element, "Color", button.ForeColor);
        SetColorChild(element, "BackgroundColor", button.BackgroundColor);
        SetColorChild(element, "PressedBackgroundColor", button.PressedBackgroundColor);
        SetColorChild(element, "BorderColor", button.BorderColor);
    }

    private static string GetSkinTypeName(UIObject obj)
        => obj switch
        {
            UIImage => "Image",
            UIText => "Text",
            UIMovie => "Movie",
            UIGrid => "Grid",
            UIShape => "Shape",
            UIParticleSystem => "ParticleSystem",
            UIButton => "Button",
            UIPanel => "Panel",
            UIMultiline => "MultilineText",
            UIGameList gameList => gameList.ListKind switch
            {
                SceneListKind.Emulators => "EmulatorList",
                SceneListKind.Categories => "CategoryList",
                _ => "GameList"
            },
            UIWindow => "Window",
            _ => obj.GetType().Name
        };

    private static void EnsureObjectGeometry(UIObject obj)
    {
        KHRect bounds = obj.Rect;
        if (bounds.Width <= 0.0f && obj.SceneParams.SizeX > 0.0f)
        {
            bounds.Width = obj.SceneParams.SizeX;
        }

        if (bounds.Height <= 0.0f && obj.SceneParams.SizeY > 0.0f)
        {
            bounds.Height = obj.SceneParams.SizeY;
        }

        if ((bounds.X == 0.0f && bounds.Y == 0.0f) && (obj.SceneParams.CenterX != 0.0f || obj.SceneParams.CenterY != 0.0f))
        {
            bounds.X = obj.SceneParams.CenterX - (bounds.Width / 2.0f);
            bounds.Y = obj.SceneParams.CenterY - (bounds.Height / 2.0f);
        }

        obj.Rect = bounds;
        obj.SceneParams.CenterX = bounds.X + (bounds.Width / 2.0f);
        obj.SceneParams.CenterY = bounds.Y + (bounds.Height / 2.0f);
        obj.SceneParams.SizeX = bounds.Width;
        obj.SceneParams.SizeY = bounds.Height;
        if (obj.SceneParams.Opacity <= 0.0f)
        {
            obj.SceneParams.Opacity = 1.0f;
        }
    }

    private static XElement EnsureXmlChild(XElement parent, string name)
    {
        XElement? existing = FindXmlChild(parent, name);
        if (existing is not null)
        {
            return existing;
        }

        XElement created = new(name);
        parent.Add(created);
        return created;
    }

    private static XElement? FindXmlChild(XElement parent, string name)
    {
        foreach (XElement child in parent.Elements())
        {
            if (IsXmlElement(child, name))
            {
                return child;
            }
        }

        return null;
    }

    private static bool IsXmlElement(XElement element, string name)
        => string.Equals(element.Name.LocalName, name, StringComparison.OrdinalIgnoreCase);

    private static string ReadXmlString(XElement parent, string name)
        => FindXmlChild(parent, name)?.Value.Trim() ?? string.Empty;

    private static void SetSkinCoordinateAttribute(XElement element, string name, float value, float editorSpan)
    {
        element.SetAttributeValue(name, FormatSkinCoordinate(value, editorSpan));
    }

    private static void UpdateScalarChildIfPresent(XElement parent, string name, float value, float editorSpan)
    {
        XElement? child = FindXmlChild(parent, name);
        if (child is not null)
        {
            child.Value = FormatSkinCoordinate(value, editorSpan);
        }
    }

    private static void SetStringChild(XElement parent, string name, string value)
    {
        XElement child = EnsureXmlChild(parent, name);
        child.Value = value;
    }

    private static void SetCatalogListChild(XElement parent, string listName, string itemName, IEnumerable<string> values)
    {
        XElement listElement = EnsureXmlChild(parent, listName);
        listElement.RemoveNodes();

        foreach (string value in values)
        {
            string fileName = Path.GetFileName((value ?? string.Empty).Trim());
            if (!string.IsNullOrWhiteSpace(fileName))
            {
                listElement.Add(new XElement(itemName, fileName));
            }
        }
    }

    private static void SetBoolChild(XElement parent, string name, bool value)
    {
        XElement child = EnsureXmlChild(parent, name);
        child.Value = value ? "True" : "False";
    }

    private static void SetIntChild(XElement parent, string name, int value)
    {
        XElement child = EnsureXmlChild(parent, name);
        child.Value = value.ToString(CultureInfo.InvariantCulture);
    }

    private static void SetFloatChild(XElement parent, string name, float value, bool scale, float editorSpan = 0.0f)
    {
        XElement child = EnsureXmlChild(parent, name);
        float resolvedEditorSpan = editorSpan > 0.0f ? editorSpan : BaseStageWidth;
        child.Value = scale
            ? FormatSkinCoordinate(value, resolvedEditorSpan)
            : FormatRawFloat(value);
    }

    private static void SetColorChild(XElement parent, string name, KHColor color)
    {
        XElement child = EnsureXmlChild(parent, name);
        child.Value = string.Empty;
        child.SetAttributeValue("a", color.A.ToString(CultureInfo.InvariantCulture));
        child.SetAttributeValue("r", color.R.ToString(CultureInfo.InvariantCulture));
        child.SetAttributeValue("g", color.G.ToString(CultureInfo.InvariantCulture));
        child.SetAttributeValue("b", color.B.ToString(CultureInfo.InvariantCulture));
    }

    private static void SetOptionalColorChild(XElement parent, string name, KHColor? color)
    {
        if (color.HasValue)
        {
            SetColorChild(parent, name, color.Value);
            return;
        }

        FindXmlChild(parent, name)?.Remove();
    }

    private static void SetShapeTypesChild(XElement parent, UIShapeTypeList shapeTypes)
    {
        XElement? existing = FindXmlChild(parent, "ShapeTypes");
        if (!shapeTypes.HasItems)
        {
            existing?.Remove();
            return;
        }

        XElement shapeTypesElement = existing ?? new XElement("ShapeTypes");
        if (shapeTypesElement.Parent is null)
        {
            parent.Add(shapeTypesElement);
        }

        shapeTypesElement.RemoveNodes();
        foreach (string shapeType in shapeTypes.ShapeTypes)
        {
            shapeTypesElement.Add(new XElement("ShapeType", shapeType));
        }
    }

    private static void SetEventAnimationsChild(XElement parent, List<UiEventAnimation> eventAnimations)
    {
        XElement? existing = FindXmlChild(parent, "EventAnimations");
        List<UiEventAnimation> persisted = eventAnimations
            .Where(static animation => !string.IsNullOrWhiteSpace(animation.AnimationName))
            .ToList();
        if (persisted.Count == 0)
        {
            existing?.Remove();
            return;
        }

        XElement eventAnimationsElement = existing ?? new XElement("EventAnimations");
        if (eventAnimationsElement.Parent is null)
        {
            parent.Add(eventAnimationsElement);
        }

        eventAnimationsElement.RemoveNodes();
        foreach (UiEventAnimation animation in persisted)
        {
            eventAnimationsElement.Add(new XElement(
                "EventAnimation",
                new XAttribute("action", EventCodeMapper.ToName(animation.EventCode)),
                new XAttribute("animation", animation.AnimationName)));
        }
    }

    private static void SetCannedAnimationsChild(XElement parent, List<UiCannedAnimation> cannedAnimations)
    {
        XElement? existing = FindXmlChild(parent, "CannedAnimations");
        List<UiCannedAnimation> persisted = cannedAnimations
            .Where(static animation =>
                !string.IsNullOrWhiteSpace(animation.Animation)
                || !string.IsNullOrWhiteSpace(animation.Type)
                || !string.IsNullOrWhiteSpace(animation.Start)
                || !string.IsNullOrWhiteSpace(animation.Rest)
                || !string.IsNullOrWhiteSpace(animation.Time)
                || !string.IsNullOrWhiteSpace(animation.Delay)
                || !string.IsNullOrWhiteSpace(animation.In)
                || !string.IsNullOrWhiteSpace(animation.Out)
                || !string.IsNullOrWhiteSpace(animation.Length))
            .ToList();
        if (persisted.Count == 0)
        {
            existing?.Remove();
            return;
        }

        XElement cannedAnimationsElement = existing ?? new XElement("CannedAnimations");
        if (cannedAnimationsElement.Parent is null)
        {
            parent.Add(cannedAnimationsElement);
        }

        cannedAnimationsElement.RemoveNodes();
        foreach (UiCannedAnimation animation in persisted)
        {
            XElement cannedAnimationElement = new XElement(
                "CannedAnimation",
                new XAttribute("action", EventCodeMapper.ToName(animation.EventCode)),
                new XAttribute("animation", animation.Animation),
                new XAttribute("type", animation.Type),
                new XAttribute("start", animation.Start),
                new XAttribute("rest", animation.Rest),
                new XAttribute("time", animation.Time),
                new XAttribute("delay", animation.Delay),
                new XAttribute("in", animation.In),
                new XAttribute("out", animation.Out),
                new XAttribute("length", animation.Length));
            // Only exits use end, so it is written only when set.
            if (!string.IsNullOrWhiteSpace(animation.End))
            {
                cannedAnimationElement.Add(new XAttribute("end", animation.End));
            }

            cannedAnimationsElement.Add(cannedAnimationElement);
        }
    }

    private static void SetBouncePlanesChild(XElement parent, List<ParticleBouncePlane> bouncePlanes)
    {
        XElement? existing = FindXmlChild(parent, "BouncePlanes");
        if (bouncePlanes.Count == 0)
        {
            existing?.Remove();
            return;
        }

        XElement bouncePlanesElement = existing ?? new XElement("BouncePlanes");
        if (bouncePlanesElement.Parent is null)
        {
            parent.Add(bouncePlanesElement);
        }

        bouncePlanesElement.RemoveNodes();
        foreach (ParticleBouncePlane bouncePlane in bouncePlanes)
        {
            XElement point = new("Point");
            SetSkinCoordinateAttribute(point, "x", bouncePlane.Point.X, BaseStageWidth);
            SetSkinCoordinateAttribute(point, "y", bouncePlane.Point.Y, BaseStageHeight);
            SetSkinCoordinateAttribute(point, "z", bouncePlane.PointZ, BaseStageWidth);

            XElement normal = new("Normal");
            SetSkinCoordinateAttribute(normal, "x", bouncePlane.Normal.X, BaseStageWidth);
            SetSkinCoordinateAttribute(normal, "y", bouncePlane.Normal.Y, BaseStageHeight);
            SetSkinCoordinateAttribute(normal, "z", bouncePlane.NormalZ, BaseStageWidth);

            bouncePlanesElement.Add(new XElement(
                "BouncePlane",
                new XAttribute("friction", FormatRawFloat(bouncePlane.Friction)),
                new XAttribute("resilience", FormatRawFloat(bouncePlane.Resilience)),
                new XAttribute("cutoff", FormatRawFloat(bouncePlane.Cutoff)),
                new XElement("PlaneDefinition", point, normal)));
        }
    }

    private static void SetVectorChild(XElement parent, string name, float x, float y, float z, bool scale)
    {
        XElement child = EnsureXmlChild(parent, name);
        child.SetAttributeValue("x", scale ? FormatSkinCoordinate(x, BaseStageWidth) : FormatRawFloat(x));
        child.SetAttributeValue("y", scale ? FormatSkinCoordinate(y, BaseStageHeight) : FormatRawFloat(y));
        child.SetAttributeValue("z", scale ? FormatSkinCoordinate(z, BaseStageWidth) : FormatRawFloat(z));
    }

    private static void SetOptionalVectorChild(XElement parent, string name, float x, float y, float z, bool scale, bool persist)
    {
        if (!persist)
        {
            FindXmlChild(parent, name)?.Remove();
            return;
        }

        SetVectorChild(parent, name, x, y, z, scale);
    }

    private static void SetVectorChildMixed(XElement parent, string name, float x, float y, float z, bool scaleXY, bool scaleZ)
    {
        XElement child = EnsureXmlChild(parent, name);
        child.SetAttributeValue("x", scaleXY ? FormatSkinCoordinate(x, BaseStageWidth) : FormatRawFloat(x));
        child.SetAttributeValue("y", scaleXY ? FormatSkinCoordinate(y, BaseStageHeight) : FormatRawFloat(y));
        child.SetAttributeValue("z", scaleZ ? FormatSkinCoordinate(z, BaseStageWidth) : FormatRawFloat(z));
    }

    private static string ToSkinTextureType(LibCore.Images.TextureContentKind contentKind)
        => contentKind switch
        {
            LibCore.Images.TextureContentKind.Image => "image",
            LibCore.Images.TextureContentKind.Movie => "movie",
            LibCore.Images.TextureContentKind.Svg => "svg",
            LibCore.Images.TextureContentKind.Color => "color",
            LibCore.Images.TextureContentKind.Mandelbrot => "mandelbrot",
            LibCore.Images.TextureContentKind.Gradient => "gradient",
            _ => string.Empty
        };

    private static string FormatSkinCoordinate(float value, float editorSpan)
    {
        float scaled = value / Math.Max(1.0f, editorSpan) * SkinCoordinateBase;
        return scaled.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static string FormatRawFloat(float value)
        => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string FirstNonWhiteSpace(params string[] values)
    {
        foreach (string value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return string.Empty;
    }
}
