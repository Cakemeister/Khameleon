/* -------------------------------------------------------------------------
*    __  __  _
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
using KHColor = Khameleon.LibCore.Primitives.KHColor;
using PointF = Khameleon.LibCore.Primitives.KHPoint;
using RectangleF = Khameleon.LibCore.Primitives.KHRect;
using KHPoint = Khameleon.LibCore.Primitives.KHPoint;
using KHRect = Khameleon.LibCore.Primitives.KHRect;
using Khameleon.LibCore.Scene;
using Khameleon.LibCore.UI;
using SDL3;
using SDL = Khameleon.Backend.Sdl.Sdl3GpuDraw;
using Khameleon.LibCore.IO;

namespace Khameleon.Backend;

internal sealed class SdlGpuFontRenderer : IDisposable
{
    private readonly record struct PixelPoint(int X, int Y);
    private readonly record struct PixelRect(int X, int Y, int Width, int Height);
    private readonly record struct FontKey(
        string FontName,
        float FontSize,
        TextStyle FontStyle,
        bool Italic,
        bool Underline);

    private readonly record struct GlyphKey(
        FontKey Font,
        char Character);

    private readonly record struct MultilineWrapKey(
        FontKey Font,
        string Text,
        string Citation,
        float MaxWidth);

    private sealed class TtfFontEntry
    {
        public required IntPtr Font
        {
            get; init;
        }
        public required float LineHeight
        {
            get; init;
        }

        // Symbol fonts at the same size and style, opened the first time this font lacks a glyph.
        public List<IntPtr>? Fallbacks
        {
            get; set;
        }
    }

    private sealed class GlyphEntry
    {
        public IntPtr Texture
        {
            get; init;
        }
        public float AdvanceX
        {
            get; init;
        }
        public int Width
        {
            get; init;
        }
        public int Height
        {
            get; init;
        }
        public float TrailingOverhang
        {
            get; init;
        }
        public bool IsDrawable
        {
            get; init;
        }
        public long LastUsedTicks
        {
            get; set;
        }
    }
    private readonly Action<string, Exception> _logManagedException;
    private readonly Action<string>? _logInfo;
    private readonly Func<string> _appRootResolver;
    private readonly Dictionary<string, FontFace?> _resolvedFontPaths = new(StringComparer.OrdinalIgnoreCase);
    private readonly bool _useAntialiasing;
    private readonly Dictionary<GlyphKey, GlyphEntry> _glyphCache = new();
    private readonly Dictionary<FontKey, TtfFontEntry> _ttfFontCache = new();
    private readonly Dictionary<MultilineWrapKey, IReadOnlyList<string>> _multilineWrapCache = new();
    private long _nextPruneTicks;
    private bool _ttfInitialized;
    private bool _ttfUnavailable;

    private const long GlyphCachePruneIntervalMilliseconds = 3000L;
    private const long GlyphCacheIdleMilliseconds = 15000L;
    private const int MaxMultilineWrapCacheEntries = 128;
    private const int GlyphPaddingY = 4;
    private const int ItalicGlyphPaddingX = 12;
    private const int RegularGlyphPaddingX = 4;
    private const string DefaultFontFamily = "Segoe UI";

    // Shipped with Khameleon under the SIL Open Font License: the font of last resort, always present.
    private const string BundledFallbackFont = "Teko-wght.ttf";

    public SdlGpuFontRenderer(
        Action<string, Exception> logManagedException,
        Func<string> appRootResolver,
        bool useAntialiasing,
        Action<string>? logInfo = null)
    {
        _logManagedException = logManagedException;
        _appRootResolver = appRootResolver;
        _useAntialiasing = useAntialiasing;
        _logInfo = logInfo;
        SystemFontLocator.WarmUp();
    }

    public void DrawText(IntPtr renderer, UIText text)
    {
        if (renderer == IntPtr.Zero)
        {
            return;
        }

        if (text.BackColor.HasValue)
        {
            FillRect(renderer, ToDrawingRect(text.Rect), ApplyOpacity(ToDrawingColor(text.BackColor.Value), text.SceneParams.Opacity));
        }

        string content = NormalizeMultilineText(text.Text ?? string.Empty);
        if (content.Length == 0)
        {
            return;
        }

        FontKey fontKey = new FontKey(
            text.FontName,
            Math.Max(1.0f, text.FontSize),
            text.FontStyle,
            text.Italic,
            text.Underline);

        TtfFontEntry? ttfFont = TryGetOrCreateTtfFont(fontKey);
        if (ttfFont is null)
        {
            return;
        }

        string[] lines = content.Split('\n', StringSplitOptions.None);
        if (lines.Length == 0)
        {
            lines = [string.Empty];
        }

        float lineHeight = Math.Max(1.0f, ttfFont.LineHeight);
        float totalHeight = lines.Length * lineHeight;
        float startY = text.Rect.Y + ((text.Rect.Height - totalHeight) / 2.0f);
        RectangleF textBounds = ToDrawingRect(text.Rect);
        KHColor foregroundColor = ApplyOpacity(ToDrawingColor(text.ForeColor), text.SceneParams.Opacity);
        PointF transformCenter = ResolveTransformCenter(textBounds, text.SceneParams, text.Alignment);
        PointF transformScale = ResolveTransformScale(textBounds, text.SceneParams);

        for (int index = 0; index < lines.Length; index++)
        {
            string line = lines[index];
            float lineY = startY + (index * lineHeight);
            float lineWidth = MeasureLineWidth(fontKey, line);
            float lineX = ResolveAlignedX(text.Alignment, textBounds, lineWidth);

            if (text.HasShadow)
            {
                PixelPoint shadowOffset = ResolveShadowOffset(text.ShadowDirection, text.ShadowDepth);
                DrawLine(
                    renderer,
                    fontKey,
                    line,
                    lineX + shadowOffset.X,
                    lineY + shadowOffset.Y,
                    text.SceneParams,
                    text.RotationCenterSet,
                    ToDrawingPoint(text.RotationCenter),
                    text.BlendMode,
                    transformCenter,
                    transformScale,
                    ApplyOpacity(KHColor.FromArgb(160, 0, 0, 0), text.SceneParams.Opacity),
                    textBounds);
            }

            // Extrusion: one copy per pixel of depth, farthest (darkest) first, so the stack reads as the
            // solid side walls of the letters receding behind the face drawn last.
            int extrudeDepth = Math.Clamp(text.ExtrudeDepth, 0, 96);
            RectangleF extrudeBounds = new RectangleF(
                textBounds.X - extrudeDepth,
                textBounds.Y - extrudeDepth,
                textBounds.Width + (extrudeDepth * 2),
                textBounds.Height + (extrudeDepth * 2));
            // The side walls stay close in tone (62-80% of the face colour) so they read as one solid
            // surface of the same material -- like the sides of cut block letters -- not a fading shadow.
            for (int layer = extrudeDepth; layer >= 1; layer--)
            {
                PixelPoint layerOffset = ResolveShadowOffset(text.ExtrudeDirection, layer);
                float nearness = 1.0f - ((layer - 1) / (float)Math.Max(1, extrudeDepth));
                DrawLine(
                    renderer,
                    fontKey,
                    line,
                    lineX + layerOffset.X,
                    lineY + layerOffset.Y,
                    text.SceneParams,
                    text.RotationCenterSet,
                    ToDrawingPoint(text.RotationCenter),
                    text.BlendMode,
                    transformCenter,
                    transformScale,
                    ShadeColor(foregroundColor, 0.62f + (0.18f * nearness)),
                    extrudeBounds);
            }

            if (extrudeDepth > 0)
            {
                // Carved edges: a dark rim where each letter face meets its side walls, then a one-pixel
                // highlight on the face's upper-left edge, so the face reads as the bevelled front of a
                // solid block instead of flat text sitting on its own shadow.
                (int X, int Y)[] rimOffsets = [(-1, 0), (1, 0), (0, -1), (0, 1)];
                foreach ((int rimX, int rimY) in rimOffsets)
                {
                    DrawLine(
                        renderer,
                        fontKey,
                        line,
                        lineX + rimX,
                        lineY + rimY,
                        text.SceneParams,
                        text.RotationCenterSet,
                        ToDrawingPoint(text.RotationCenter),
                        text.BlendMode,
                        transformCenter,
                        transformScale,
                        ShadeColor(foregroundColor, 0.55f),
                        extrudeBounds);
                }

                DrawLine(
                    renderer,
                    fontKey,
                    line,
                    lineX - 1,
                    lineY - 1,
                    text.SceneParams,
                    text.RotationCenterSet,
                    ToDrawingPoint(text.RotationCenter),
                    text.BlendMode,
                    transformCenter,
                    transformScale,
                    LightenTowardWhite(foregroundColor, 0.35f),
                    extrudeBounds);
            }

            DrawLine(
                renderer,
                fontKey,
                line,
                lineX,
                lineY,
                text.SceneParams,
                text.RotationCenterSet,
                ToDrawingPoint(text.RotationCenter),
                text.BlendMode,
                transformCenter,
                transformScale,
                foregroundColor,
                textBounds);
        }
    }

    public bool DrawProjectedText(
        IntPtr renderer,
        UIText text,
        Func<PointF, PointF> projectPoint)
    {
        if (renderer == IntPtr.Zero || projectPoint is null)
        {
            return false;
        }

        string content = NormalizeMultilineText(text.Text ?? string.Empty);
        if (content.Length == 0)
        {
            return false;
        }

        FontKey fontKey = new FontKey(
            text.FontName,
            Math.Max(1.0f, text.FontSize),
            text.FontStyle,
            text.Italic,
            text.Underline);
        TtfFontEntry? ttfFont = TryGetOrCreateTtfFont(fontKey);
        if (ttfFont is null)
        {
            return false;
        }

        string[] lines = content.Split('\n', StringSplitOptions.None);
        float lineHeight = Math.Max(1.0f, ttfFont.LineHeight);
        float startY = text.Rect.Y + ((text.Rect.Height - (lines.Length * lineHeight)) / 2.0f);
        RectangleF textBounds = ToDrawingRect(text.Rect);
        PointF transformCenter = ResolveTransformCenter(textBounds, text.SceneParams, text.Alignment);
        PointF transformScale = ResolveTransformScale(textBounds, text.SceneParams);
        KHColor foregroundColor = ApplyOpacity(ToDrawingColor(text.ForeColor), text.SceneParams.Opacity);

        for (int lineIndex = 0; lineIndex < lines.Length; lineIndex++)
        {
            string line = lines[lineIndex];
            float lineY = startY + (lineIndex * lineHeight);
            float lineX = ResolveAlignedX(text.Alignment, textBounds, MeasureLineWidth(fontKey, line));
            if (text.HasShadow)
            {
                PixelPoint shadowOffset = ResolveShadowOffset(text.ShadowDirection, text.ShadowDepth);
                DrawProjectedLine(
                    renderer,
                    fontKey,
                    line,
                    lineX + shadowOffset.X,
                    lineY + shadowOffset.Y,
                    transformCenter,
                    transformScale,
                    ApplyOpacity(KHColor.FromArgb(160, 0, 0, 0), text.SceneParams.Opacity),
                    text.BlendMode,
                    textBounds,
                    projectPoint);
            }

            DrawProjectedLine(
                renderer,
                fontKey,
                line,
                lineX,
                lineY,
                transformCenter,
                transformScale,
                foregroundColor,
                text.BlendMode,
                textBounds,
                projectPoint);
        }

        return true;
    }

    private void DrawProjectedLine(
        IntPtr renderer,
        FontKey fontKey,
        string line,
        float x,
        float y,
        PointF transformCenter,
        PointF transformScale,
        KHColor color,
        UiBlendMode blendMode,
        RectangleF clipBounds,
        Func<PointF, PointF> projectPoint)
    {
        float cursorX = x;
        TtfFontEntry? ttfFont = TryGetOrCreateTtfFont(fontKey);
        char previous = '\0';
        foreach (char ch in line)
        {
            if (previous != '\0' && ttfFont is not null &&
                TTF.GetGlyphKerning(ttfFont.Font, previous, ch, out int kerning))
            {
                cursorX += kerning;
            }

            GlyphEntry glyph = GetOrCreateGlyph(renderer, fontKey, ch);
            if (cursorX > clipBounds.Right)
            {
                break;
            }

            if (glyph.IsDrawable && glyph.Texture != IntPtr.Zero)
            {
                RectangleF glyphBounds = TransformRect(
                    new RectangleF(cursorX, y, Math.Max(1.0f, glyph.Width), Math.Max(1.0f, glyph.Height)),
                    transformCenter,
                    transformScale);
                if (glyphBounds.Right >= clipBounds.X && glyphBounds.X <= clipBounds.Right &&
                    glyphBounds.Bottom >= clipBounds.Y && glyphBounds.Y <= clipBounds.Bottom)
                {
                    PointF topLeft = projectPoint(new PointF(glyphBounds.X, glyphBounds.Y));
                    PointF topRight = projectPoint(new PointF(glyphBounds.Right, glyphBounds.Y));
                    PointF bottomRight = projectPoint(new PointF(glyphBounds.Right, glyphBounds.Bottom));
                    PointF bottomLeft = projectPoint(new PointF(glyphBounds.X, glyphBounds.Bottom));
                    SDL.FColor vertexColor = new SDL.FColor
                    {
                        R = color.R / 255.0f,
                        G = color.G / 255.0f,
                        B = color.B / 255.0f,
                        A = color.A / 255.0f
                    };
                    SDL.Vertex[] vertices =
                    [
                        new SDL.Vertex { Position = new SDL.FPoint { X = topLeft.X, Y = topLeft.Y }, Color = vertexColor, TexCoord = new SDL.FPoint { X = 0.0f, Y = 0.0f } },
                        new SDL.Vertex { Position = new SDL.FPoint { X = topRight.X, Y = topRight.Y }, Color = vertexColor, TexCoord = new SDL.FPoint { X = 1.0f, Y = 0.0f } },
                        new SDL.Vertex { Position = new SDL.FPoint { X = bottomRight.X, Y = bottomRight.Y }, Color = vertexColor, TexCoord = new SDL.FPoint { X = 1.0f, Y = 1.0f } },
                        new SDL.Vertex { Position = new SDL.FPoint { X = bottomLeft.X, Y = bottomLeft.Y }, Color = vertexColor, TexCoord = new SDL.FPoint { X = 0.0f, Y = 1.0f } }
                    ];
                    SDL.SetTextureBlendMode(glyph.Texture, ToSdlBlendMode(blendMode));
                    SDL.SetTextureColorMod(glyph.Texture, 255, 255, 255);
                    SDL.SetTextureAlphaMod(glyph.Texture, 255);
                    SDL.SetTextureScaleMode(glyph.Texture, SDL.ScaleMode.Linear);
                    SDL.RenderGeometry(renderer, glyph.Texture, vertices, vertices.Length, [0, 1, 2, 0, 2, 3], 6);
                }
            }

            cursorX += glyph.AdvanceX;
            previous = ch;
        }
    }

    public void DrawMultiline(IntPtr renderer, UIMultiline multiline, MultilineDisplayContent content)
    {
        if (renderer == IntPtr.Zero)
        {
            return;
        }

        FontKey fontKey = new FontKey(
            multiline.FontName,
            Math.Max(1.0f, multiline.FontSize),
            TextStyle.Regular,
            false,
            false);
        TtfFontEntry? ttfFont = TryGetOrCreateTtfFont(fontKey);
        if (ttfFont is null)
        {
            return;
        }

        IReadOnlyList<string> lines = GetOrCreateWrappedMultilineContent(fontKey, content, Math.Max(1.0f, multiline.Rect.Width));
        float lineHeight = ttfFont.LineHeight + Math.Max(0.0f, multiline.VerticalSpacing);
        float totalHeight = lines.Count * lineHeight;
        float startY = multiline.Rect.Y + Math.Max(0.0f, (multiline.Rect.Height - totalHeight) / 2.0f);
        RectangleF multilineBounds = ToDrawingRect(multiline.Rect);
        KHColor foregroundColor = ApplyOpacity(ToDrawingColor(multiline.ForeColor), multiline.SceneParams.Opacity);
        PointF transformCenter = ResolveTransformCenter(multilineBounds, multiline.SceneParams, multiline.Alignment);
        PointF transformScale = ResolveTransformScale(multilineBounds, multiline.SceneParams);

        for (int index = 0; index < lines.Count; index++)
        {
            string line = lines[index];
            float y = startY + (index * lineHeight);
            if (y > multiline.Rect.Bottom)
            {
                break;
            }

            float lineX = multiline.Alignment == TextAlignment.Left
                ? multiline.Rect.X
                : ResolveAlignedX(multiline.Alignment, multilineBounds, MeasureLineWidth(fontKey, line));
            if (multiline.HasShadow)
            {
                PixelPoint shadowOffset = ResolveShadowOffset(multiline.ShadowDirection, multiline.ShadowDepth);
                DrawLine(
                    renderer,
                    fontKey,
                    line,
                    lineX + shadowOffset.X,
                    y + shadowOffset.Y,
                    multiline.SceneParams,
                    multiline.RotationCenterSet,
                    ToDrawingPoint(multiline.RotationCenter),
                    multiline.BlendMode,
                    transformCenter,
                    transformScale,
                    ApplyOpacity(KHColor.FromArgb(160, 0, 0, 0), multiline.SceneParams.Opacity),
                    multilineBounds);
            }

            DrawLine(
                renderer,
                fontKey,
                line,
                lineX,
                y,
                multiline.SceneParams,
                multiline.RotationCenterSet,
                ToDrawingPoint(multiline.RotationCenter),
                multiline.BlendMode,
                transformCenter,
                transformScale,
                foregroundColor,
                multilineBounds);
        }
    }

    public void DrawLabel(
        IntPtr renderer,
        string value,
        KHRect bounds,
        string fontName,
        float fontSize,
        TextStyle textStyle,
        bool italic,
        bool underline,
        TextAlignment alignment,
        KHColor color)
    {
        if (renderer == IntPtr.Zero || string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        RectangleF drawingBounds = ToDrawingRect(bounds);
        FontKey fontKey = new FontKey(fontName, Math.Max(1.0f, fontSize), textStyle, italic, underline);

        TtfFontEntry? ttfFont = TryGetOrCreateTtfFont(fontKey);
        if (ttfFont is null)
        {
            return;
        }

        float lineWidth = MeasureLineWidth(fontKey, value);
        float x = ResolveAlignedX(alignment, drawingBounds, lineWidth);
        float y = drawingBounds.Y + Math.Max(0.0f, (drawingBounds.Height - ttfFont.LineHeight) / 2.0f);
        DrawLine(
            renderer,
            fontKey,
            value,
            x,
            y,
            new KHSceneParams { Opacity = 1.0f },
            rotationCenterSet: false,
            rotationCenter: PointF.Empty,
            UiBlendMode.SourceAlpha,
            new PointF(drawingBounds.X + (drawingBounds.Width / 2.0f), drawingBounds.Y + (drawingBounds.Height / 2.0f)),
            new PointF(1.0f, 1.0f),
            ToDrawingColor(color),
            drawingBounds);
    }

    public void PruneCaches()
    {
        long now = Environment.TickCount64;
        if (now < _nextPruneTicks)
        {
            return;
        }

        _nextPruneTicks = now + GlyphCachePruneIntervalMilliseconds;
        if (_glyphCache.Count > 0)
        {
            List<GlyphKey> staleGlyphs = new List<GlyphKey>();
            foreach (KeyValuePair<GlyphKey, GlyphEntry> pair in _glyphCache)
            {
                if (now - pair.Value.LastUsedTicks > GlyphCacheIdleMilliseconds)
                {
                    staleGlyphs.Add(pair.Key);
                }
            }

            foreach (GlyphKey staleKey in staleGlyphs)
            {
                if (_glyphCache.TryGetValue(staleKey, out GlyphEntry? glyph))
                {
                    if (glyph.Texture != IntPtr.Zero)
                    {
                        SDL.DestroyTexture(glyph.Texture);
                    }

                    _glyphCache.Remove(staleKey);
                }
            }
        }
    }

    public void Dispose()
    {
        foreach (GlyphEntry glyph in _glyphCache.Values)
        {
            if (glyph.Texture != IntPtr.Zero)
            {
                SDL.DestroyTexture(glyph.Texture);
            }
        }

        _glyphCache.Clear();
        _multilineWrapCache.Clear();
        foreach (TtfFontEntry font in _ttfFontCache.Values)
        {
            if (font.Font != IntPtr.Zero)
            {
                TTF.CloseFont(font.Font);
            }

            foreach (IntPtr fallback in font.Fallbacks ?? [])
            {
                TTF.CloseFont(fallback);
            }
        }

        _ttfFontCache.Clear();
        if (_ttfInitialized)
        {
            TTF.Quit();
            _ttfInitialized = false;
        }
    }

    private void DrawLine(
        IntPtr renderer,
        FontKey fontKey,
        string line,
        float x,
        float y,
        KHSceneParams sceneParams,
        bool rotationCenterSet,
        PointF rotationCenter,
        UiBlendMode blendMode,
        PointF transformCenter,
        PointF transformScale,
        KHColor color,
        RectangleF clipBounds)
    {
        float cursorX = x;
        TtfFontEntry? ttfFont = TryGetOrCreateTtfFont(fontKey);
        char previous = '\0';
        foreach (char ch in line)
        {
            if (previous != '\0' &&
                ttfFont is not null &&
                TTF.GetGlyphKerning(ttfFont.Font, previous, ch, out int kerning))
            {
                cursorX += kerning;
            }

            GlyphEntry glyph = GetOrCreateGlyph(renderer, fontKey, ch);
            if (cursorX > clipBounds.Right)
            {
                break;
            }

            if (glyph.IsDrawable && glyph.Texture != IntPtr.Zero)
            {
                float glyphWidth = Math.Max(1.0f, glyph.Width);
                float glyphHeight = Math.Max(1.0f, glyph.Height);
                if (cursorX + glyphWidth < clipBounds.X ||
                    y > clipBounds.Bottom ||
                    y + glyphHeight < clipBounds.Y)
                {
                    cursorX += glyph.AdvanceX;
                    continue;
                }

                RectangleF glyphBounds = new RectangleF(
                    cursorX,
                    y,
                    glyphWidth,
                    glyphHeight);
                RectangleF transformedGlyphBounds = TransformRect(glyphBounds, transformCenter, transformScale);
                PixelRect destination = new PixelRect(
                    (int)Math.Round(transformedGlyphBounds.X, MidpointRounding.AwayFromZero),
                    (int)Math.Round(transformedGlyphBounds.Y, MidpointRounding.AwayFromZero),
                    Math.Max(1, (int)Math.Round(transformedGlyphBounds.Width, MidpointRounding.AwayFromZero)),
                    Math.Max(1, (int)Math.Round(transformedGlyphBounds.Height, MidpointRounding.AwayFromZero)));
                DrawGlyphTexture(
                    renderer,
                    glyph.Texture,
                    destination,
                    sceneParams,
                    rotationCenterSet,
                    rotationCenter,
                    blendMode,
                    color);
            }

            cursorX += glyph.AdvanceX;
            previous = ch;
        }
    }

    private float MeasureLineWidth(FontKey fontKey, string line)
    {
        float width = 0.0f;
        float trailingOverhang = 0.0f;
        TtfFontEntry? ttfFont = TryGetOrCreateTtfFont(fontKey);
        char previous = '\0';
        foreach (char ch in line)
        {
            if (previous != '\0' &&
                ttfFont is not null &&
                TTF.GetGlyphKerning(ttfFont.Font, previous, ch, out int kerning))
            {
                width += kerning;
            }

            GlyphEntry glyph = GetOrCreateGlyph(IntPtr.Zero, fontKey, ch);
            width += glyph.AdvanceX;
            if (!char.IsWhiteSpace(ch))
            {
                trailingOverhang = glyph.TrailingOverhang;
            }

            previous = ch;
        }

        return width + trailingOverhang;
    }

    private IReadOnlyList<string> WrapMultilineContent(FontKey fontKey, MultilineDisplayContent content, float maxWidth)
    {
        List<string> lines = new List<string>();
        string normalized = NormalizeMultilineText(content.Text);
        string[] paragraphs = normalized.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (string paragraph in paragraphs)
        {
            foreach (string line in WrapParagraphToWidth(fontKey, paragraph, maxWidth))
            {
                lines.Add(line);
            }
        }

        if (!string.IsNullOrWhiteSpace(content.Citation))
        {
            lines.Add(string.Empty);
            foreach (string line in WrapParagraphToWidth(fontKey, content.Citation.Trim(), maxWidth))
            {
                lines.Add(line);
            }
        }

        if (lines.Count == 0)
        {
            lines.Add(string.Empty);
        }

        return lines;
    }

    private IReadOnlyList<string> GetOrCreateWrappedMultilineContent(FontKey fontKey, MultilineDisplayContent content, float maxWidth)
    {
        MultilineWrapKey key = new MultilineWrapKey(
            fontKey,
            NormalizeMultilineText(content.Text),
            NormalizeMultilineText(content.Citation),
            (float)Math.Round(maxWidth, 2, MidpointRounding.AwayFromZero));
        if (_multilineWrapCache.TryGetValue(key, out IReadOnlyList<string>? cached))
        {
            return cached;
        }

        IReadOnlyList<string> wrapped = WrapMultilineContent(fontKey, content, maxWidth);
        if (_multilineWrapCache.Count >= MaxMultilineWrapCacheEntries)
        {
            _multilineWrapCache.Clear();
        }

        _multilineWrapCache[key] = wrapped;
        return wrapped;
    }
    private IReadOnlyList<string> WrapParagraphToWidth(FontKey fontKey, string paragraph, float maxWidth)
    {
        List<string> lines = new List<string>();
        string trimmed = paragraph.Trim();
        if (trimmed.Length == 0)
        {
            return lines;
        }

        float clampedWidth = Math.Max(32.0f, maxWidth);
        string[] words = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string currentLine = string.Empty;
        foreach (string word in words)
        {
            if (currentLine.Length == 0)
            {
                if (MeasureLineWidth(fontKey, word) <= clampedWidth)
                {
                    currentLine = word;
                }
                else
                {
                    currentLine = AppendLongWordChunks(lines, fontKey, word, clampedWidth);
                }

                continue;
            }

            string candidateLine = currentLine + " " + word;
            if (MeasureLineWidth(fontKey, candidateLine) <= clampedWidth)
            {
                currentLine = candidateLine;
                continue;
            }

            lines.Add(currentLine);
            currentLine = MeasureLineWidth(fontKey, word) <= clampedWidth
                ? word
                : AppendLongWordChunks(lines, fontKey, word, clampedWidth);
        }

        if (currentLine.Length > 0)
        {
            lines.Add(currentLine);
        }

        return lines;
    }

    private string AppendLongWordChunks(List<string> lines, FontKey fontKey, string word, float maxWidth)
    {
        int remainingStart = 0;
        while (remainingStart < word.Length)
        {
            int chunkLength = Math.Min(
                word.Length - remainingStart,
                Math.Max(1, EstimateCharCountForWidth(fontKey, maxWidth)));
            string chunk = word.Substring(remainingStart, chunkLength);
            while (chunk.Length > 1 && MeasureLineWidth(fontKey, chunk) > maxWidth)
            {
                chunkLength -= 1;
                chunk = word.Substring(remainingStart, chunkLength);
            }

            remainingStart += chunk.Length;
            if (remainingStart >= word.Length)
            {
                return chunk;
            }

            lines.Add(chunk);
        }

        return string.Empty;
    }

    private int EstimateCharCountForWidth(FontKey fontKey, float maxWidth)
    {
        float averageAdvance = MeasureLineWidth(fontKey, "abcdefghij") / 10.0f;
        if (averageAdvance <= 0.01f)
        {
            averageAdvance = Math.Max(1.0f, fontKey.FontSize * 0.6f);
        }

        return Math.Max(1, (int)Math.Floor(maxWidth / averageAdvance));
    }
    private GlyphEntry GetOrCreateGlyph(IntPtr renderer, FontKey fontKey, char ch)
    {
        GlyphKey glyphKey = new GlyphKey(fontKey, ch);
        if (_glyphCache.TryGetValue(glyphKey, out GlyphEntry? cached))
        {
            if (renderer != IntPtr.Zero && !char.IsWhiteSpace(ch) && (cached.Texture == IntPtr.Zero || !cached.IsDrawable))
            {
                _glyphCache.Remove(glyphKey);
            }
            else
            {
                cached.LastUsedTicks = Environment.TickCount64;
                return cached;
            }
        }

        TtfFontEntry? ttfFont = TryGetOrCreateTtfFont(fontKey);
        float advance = ttfFont is not null
            ? MeasureTtfGlyphAdvance(GetGlyphFont(ttfFont, fontKey, ch), ch)
            : Math.Max(1.0f, fontKey.FontSize * (ch == '\t' ? 2.4f : 0.6f));

        if (char.IsWhiteSpace(ch) || ttfFont is null)
        {
            GlyphEntry spacingGlyph = new GlyphEntry
            {
                Texture = IntPtr.Zero,
                AdvanceX = advance,
                Width = 0,
                Height = 0,
                TrailingOverhang = 0.0f,
                IsDrawable = false,
                LastUsedTicks = Environment.TickCount64
            };
            _glyphCache[glyphKey] = spacingGlyph;
            return spacingGlyph;
        }

        int glyphPaddingX = fontKey.Italic ? ItalicGlyphPaddingX : RegularGlyphPaddingX;
        int glyphWidth = Math.Max(1, (int)Math.Ceiling(advance) + glyphPaddingX);
        int glyphHeight = Math.Max(1, (int)Math.Ceiling(ttfFont.LineHeight) + GlyphPaddingY);
        if (renderer == IntPtr.Zero)
        {
            GlyphEntry measuredGlyph = new GlyphEntry
            {
                Texture = IntPtr.Zero,
                AdvanceX = advance,
                Width = glyphWidth,
                Height = glyphHeight,
                TrailingOverhang = Math.Max(0.0f, glyphWidth - advance),
                IsDrawable = false,
                LastUsedTicks = Environment.TickCount64
            };
            _glyphCache[glyphKey] = measuredGlyph;
            return measuredGlyph;
        }

        GlyphEntry created = CreateTtfGlyph(renderer, fontKey, ttfFont, ch, advance, glyphWidth, glyphHeight);
        _glyphCache[glyphKey] = created;
        return created;
    }
    private static void DrawGlyphTexture(
        IntPtr renderer,
        IntPtr texture,
        PixelRect bounds,
        KHSceneParams sceneParams,
        bool rotationCenterSet,
        PointF rotationCenter,
        UiBlendMode blendMode,
        KHColor color)
    {
        SDL.SetTextureBlendMode(texture, ToSdlBlendMode(blendMode));
        SDL.SetTextureColorMod(texture, color.R, color.G, color.B);
        SDL.SetTextureAlphaMod(texture, color.A);
        SDL.SetTextureScaleMode(texture, SDL.ScaleMode.Linear);

        SDL.FRect destination = new SDL.FRect
        {
            X = bounds.X,
            Y = bounds.Y,
            W = Math.Max(1, bounds.Width),
            H = Math.Max(1, bounds.Height)
        };

        bool flipHorizontally = ShouldFlipHorizontally(sceneParams.AngleY);
        bool hasRotation = Math.Abs(sceneParams.AngleZ) > 0.01f || rotationCenterSet;
        if (!flipHorizontally && !hasRotation)
        {
            SDL.RenderTexture(renderer, texture, IntPtr.Zero, ref destination);
            return;
        }

        SDL.FPoint rotationPivot = new SDL.FPoint
        {
            X = rotationCenterSet ? rotationCenter.X - destination.X : destination.W / 2.0f,
            Y = rotationCenterSet ? rotationCenter.Y - destination.Y : destination.H / 2.0f
        };

        SDL.FlipMode flipMode = flipHorizontally
            ? SDL.FlipMode.Horizontal
            : SDL.FlipMode.None;

        SDL.RenderTextureRotated(
            renderer,
            texture,
            IntPtr.Zero,
            ref destination,
            sceneParams.AngleZ,
            ref rotationPivot,
            flipMode);
    }

    private static SDL.BlendMode ToSdlBlendMode(UiBlendMode blendMode)
    {
        return blendMode switch
        {
            UiBlendMode.SourceAlpha => SDL.BlendMode.Blend,
            UiBlendMode.FixedAlpha => SDL.BlendMode.Blend,
            UiBlendMode.SolidAlpha => SDL.BlendMode.Blend,
            UiBlendMode.KeyAlpha => SDL.BlendMode.Blend,
            UiBlendMode.PixelAlpha => SDL.BlendMode.Blend,
            UiBlendMode.PulseAlpha => SDL.BlendMode.Add,
            UiBlendMode.External => SDL.BlendMode.Blend,
            _ => SDL.BlendMode.Blend
        };
    }

    private static float ResolveAlignedX(TextAlignment alignment, RectangleF bounds, float lineWidth)
    {
        return alignment switch
        {
            TextAlignment.Center => bounds.X + ((bounds.Width - lineWidth) / 2.0f),
            TextAlignment.Right => bounds.Right - lineWidth - 2.0f,
            _ => bounds.X + 2.0f
        };
    }

    private static PointF ResolveTransformCenter(RectangleF bounds, KHSceneParams sceneParams, TextAlignment alignment)
    {
        float centerX = alignment switch
        {
            TextAlignment.Center => Math.Abs(sceneParams.CenterX) > float.Epsilon
                ? sceneParams.CenterX
                : bounds.X + (bounds.Width / 2.0f),
            TextAlignment.Right => bounds.Right - 2.0f,
            _ => bounds.X + 2.0f
        };
        float centerY = Math.Abs(sceneParams.CenterY) > float.Epsilon
            ? sceneParams.CenterY
            : bounds.Y + (bounds.Height / 2.0f);
        return new PointF(centerX, centerY);
    }

    private static PointF ResolveTransformScale(RectangleF bounds, KHSceneParams sceneParams)
    {
        float scaleX = 1.0f;
        float scaleY = 1.0f;

        if (bounds.Width > 0.01f && sceneParams.SizeX > 0.01f)
        {
            scaleX = Math.Max(0.01f, sceneParams.SizeX / bounds.Width);
        }

        if (bounds.Height > 0.01f && sceneParams.SizeY > 0.01f)
        {
            scaleY = Math.Max(0.01f, sceneParams.SizeY / bounds.Height);
        }

        return new PointF(scaleX, scaleY);
    }

    private static RectangleF TransformRect(RectangleF bounds, PointF center, PointF scale)
    {
        if (Math.Abs(scale.X - 1.0f) < 0.001f && Math.Abs(scale.Y - 1.0f) < 0.001f)
        {
            return bounds;
        }

        return new RectangleF(
            center.X + ((bounds.X - center.X) * scale.X),
            center.Y + ((bounds.Y - center.Y) * scale.Y),
            Math.Max(1.0f, bounds.Width * scale.X),
            Math.Max(1.0f, bounds.Height * scale.Y));
    }

    private TtfFontEntry? TryGetOrCreateTtfFont(FontKey fontKey)
    {
        if (_ttfUnavailable)
        {
            return null;
        }

        if (_ttfFontCache.TryGetValue(fontKey, out TtfFontEntry? cached))
        {
            return cached;
        }

        FontFace? resolvedFace = ResolveFontPath(fontKey.FontName);
        if (resolvedFace is null)
        {
            return null;
        }

        if (!_ttfInitialized)
        {
            try
            {
                if (!TTF.Init())
                {
                    _ttfUnavailable = true;
                    return null;
                }

                _ttfInitialized = true;
            }
            catch (Exception ex)
            {
                _logManagedException("SDL_ttf initialization failed", ex);
                _ttfUnavailable = true;
                return null;
            }
        }

        IntPtr font = OpenFontFace(resolvedFace.Value, fontKey.FontSize);
        if (font == IntPtr.Zero)
        {
            return null;
        }

        ApplyFontStyle(font, fontKey);
        TtfFontEntry created = new TtfFontEntry
        {
            Font = font,
            LineHeight = Math.Max(1.0f, TTF.GetFontHeight(font))
        };
        _ttfFontCache[fontKey] = created;
        return created;
    }

    private static IntPtr OpenFontFace(FontFace face, float fontSize)
    {
        float size = Math.Max(1.0f, fontSize);
        if (face.FaceIndex == 0)
        {
            return TTF.OpenFont(face.Path, size);
        }

        uint properties = SDL3.SDL.CreateProperties();
        try
        {
            SDL3.SDL.SetStringProperty(properties, TTF.Props.FontCreateFilenameString, face.Path);
            SDL3.SDL.SetFloatProperty(properties, TTF.Props.FontCreateSizeFloat, size);
            SDL3.SDL.SetNumberProperty(properties, TTF.Props.FontCreateFaceNumber, face.FaceIndex);
            return TTF.OpenFontWithProperties(properties);
        }
        finally
        {
            SDL3.SDL.DestroyProperties(properties);
        }
    }

    private static void ApplyFontStyle(IntPtr font, FontKey fontKey)
    {
        TTF.FontStyleFlags style = TTF.FontStyleFlags.Normal;
        if (fontKey.FontStyle == TextStyle.Bold)
        {
            style |= TTF.FontStyleFlags.Bold;
        }

        if (fontKey.Italic)
        {
            style |= TTF.FontStyleFlags.Italic;
        }

        if (fontKey.Underline)
        {
            style |= TTF.FontStyleFlags.Underline;
        }

        TTF.SetFontStyle(font, style);
    }

    // The font to draw one character with: the skin's font when it has the glyph, otherwise the first symbol
    // fallback that does (Segoe UI Symbol on Windows, Apple Symbols on macOS, DejaVu Sans or Noto Symbols on
    // Linux, then the default sans and the bundled Teko). With no font covering it, the skin's font draws
    // its missing-glyph box as before.
    private IntPtr GetGlyphFont(TtfFontEntry entry, FontKey fontKey, char ch)
    {
        if (char.IsWhiteSpace(ch) || char.IsSurrogate(ch) || TTF.FontHasGlyph(entry.Font, ch))
        {
            return entry.Font;
        }

        if (entry.Fallbacks is null)
        {
            entry.Fallbacks = [];
            List<FontFace> candidates = [.. SystemFontLocator.SymbolFallbackFonts];
            if (CaseInsensitivePath.TryResolveFile(Path.Combine(_appRootResolver(), "fonts", BundledFallbackFont), out string bundled))
            {
                candidates.Add(new FontFace(bundled, 0));
            }

            foreach (FontFace candidate in candidates)
            {
                IntPtr fallback = OpenFontFace(candidate, fontKey.FontSize);
                if (fallback != IntPtr.Zero)
                {
                    ApplyFontStyle(fallback, fontKey);
                    entry.Fallbacks.Add(fallback);
                }
            }
        }

        foreach (IntPtr fallback in entry.Fallbacks)
        {
            if (TTF.FontHasGlyph(fallback, ch))
            {
                return fallback;
            }
        }

        return entry.Font;
    }

    private static float MeasureTtfGlyphAdvance(IntPtr font, char ch)
    {
        if (ch == '\t')
        {
            return MeasureTtfGlyphAdvance(font, ' ') * 4.0f;
        }

        if (TTF.GetGlyphMetrics(
                font,
                ch,
                out _,
                out int maxX,
                out _,
                out _,
                out int advance))
        {
            return Math.Max(1.0f, advance > 0 ? advance : maxX);
        }

        string text = ch.ToString();
        return TTF.GetStringSize(font, text, (UIntPtr)text.Length, out int width, out _)
            ? Math.Max(1.0f, width)
            : 1.0f;
    }

    private GlyphEntry CreateTtfGlyph(
        IntPtr renderer,
        FontKey fontKey,
        TtfFontEntry font,
        char ch,
        float advance,
        int fallbackWidth,
        int fallbackHeight)
    {
        IntPtr surface = IntPtr.Zero;
        IntPtr texture = IntPtr.Zero;
        int textureWidth = fallbackWidth;
        int textureHeight = fallbackHeight;
        try
        {
            SDL.Color white = new SDL.Color
            {
                R = 255,
                G = 255,
                B = 255,
                A = 255
            };
            surface = TTF.RenderGlyphBlended(GetGlyphFont(font, fontKey, ch), ch, white);
            if (surface != IntPtr.Zero)
            {
                texture = SDL.CreateTextureFromSurface(renderer, surface);
                if (texture != IntPtr.Zero &&
                    SDL.GetTextureSize(texture, out float width, out float height) &&
                    width > 0.0f &&
                    height > 0.0f)
                {
                    textureWidth = Math.Max(1, (int)Math.Ceiling(width));
                    textureHeight = Math.Max(1, (int)Math.Ceiling(height));
                }
            }
        }
        catch (Exception ex)
        {
            _logManagedException($"Failed to rasterize SDL_ttf glyph '{ch}' for font '{fontKey.FontName}'", ex);
        }
        finally
        {
            if (surface != IntPtr.Zero)
            {
                SDL.DestroySurface(surface);
            }
        }

        if (texture != IntPtr.Zero)
        {
            SDL.SetTextureBlendMode(texture, SDL.BlendMode.Blend);
            SDL.SetTextureScaleMode(texture, SDL.ScaleMode.Linear);
        }

        return new GlyphEntry
        {
            Texture = texture,
            AdvanceX = advance,
            Width = textureWidth,
            Height = textureHeight,
            TrailingOverhang = Math.Max(0.0f, textureWidth - advance),
            IsDrawable = texture != IntPtr.Zero,
            LastUsedTicks = Environment.TickCount64
        };
    }
    // Resolves a skin's font to a file, so text is always drawn even when the named font is missing:
    //   1. the skin's font as a path, or in the app's fonts folder;
    //   2. a font installed on the system with that name (SystemFontLocator);
    //   3. the known aliases for common family names (Segoe UI, Arial, Impact, Consolas);
    //   4. the platform's default sans-serif font;
    //   5. the bundled Teko font.
    // Each substitution is logged once per font name.
    private FontFace? ResolveFontPath(string fontNameOrPath)
    {
        string trimmed = string.IsNullOrWhiteSpace(fontNameOrPath)
            ? DefaultFontFamily
            : fontNameOrPath.Trim();
        if (_resolvedFontPaths.TryGetValue(trimmed, out FontFace? cachedFace))
        {
            return cachedFace;
        }

        FontFace? resolved = ResolveFontPathUncached(trimmed, out bool substituted);
        _resolvedFontPaths[trimmed] = resolved;
        if (substituted || resolved is null)
        {
            _logInfo?.Invoke(resolved is null
                ? $"Font '{trimmed}' not found and no fallback font is available; text using it is not drawn."
                : $"Font '{trimmed}' not found; using '{resolved.Value.Path}'.");
        }

        return resolved;
    }

    private FontFace? ResolveFontPathUncached(string fontNameOrPath, out bool substituted)
    {
        substituted = false;
        if (Path.IsPathRooted(fontNameOrPath) && CaseInsensitivePath.TryResolveFile(fontNameOrPath, out string existingFont))
        {
            return new FontFace(existingFont, 0);
        }

        string appRoot = _appRootResolver();
        foreach (string candidate in EnumerateFontPathCandidates(appRoot, fontNameOrPath))
        {
            if (CaseInsensitivePath.TryResolveFile(candidate, out string existingCandidate))
            {
                return new FontFace(existingCandidate, 0);
            }
        }

        FontFace? systemFont = SystemFontLocator.FindByName(fontNameOrPath);
        if (systemFont is not null)
        {
            return systemFont;
        }

        substituted = true;
        foreach (string aliasFileName in EnumerateFontAliasFileNames(fontNameOrPath))
        {
            if (CaseInsensitivePath.TryResolveFile(Path.Combine(appRoot, "fonts", aliasFileName), out string bundledAlias))
            {
                return new FontFace(bundledAlias, 0);
            }

            FontFace? systemAlias = SystemFontLocator.FindByName(aliasFileName);
            if (systemAlias is not null)
            {
                return systemAlias;
            }
        }

        FontFace? defaultSans = SystemFontLocator.DefaultSansFont;
        if (defaultSans is not null)
        {
            return defaultSans;
        }

        return CaseInsensitivePath.TryResolveFile(Path.Combine(appRoot, "fonts", BundledFallbackFont), out string bundled)
            ? new FontFace(bundled, 0)
            : null;
    }

    private static IEnumerable<string> EnumerateFontPathCandidates(string appRoot, string fontNameOrPath)
    {
        string normalized = fontNameOrPath.Replace('/', Path.DirectorySeparatorChar);
        string fileName = Path.GetFileName(normalized);
        bool hasExtension = !string.IsNullOrWhiteSpace(Path.GetExtension(normalized));

        yield return Path.GetFullPath(Path.Combine(appRoot, normalized));
        yield return Path.GetFullPath(Path.Combine(appRoot, "fonts", normalized));

        if (!string.IsNullOrWhiteSpace(fileName))
        {
            yield return Path.GetFullPath(Path.Combine(appRoot, "fonts", fileName));
        }

        if (!hasExtension)
        {
            yield return Path.GetFullPath(Path.Combine(appRoot, normalized + ".ttf"));
            yield return Path.GetFullPath(Path.Combine(appRoot, "fonts", normalized + ".ttf"));

            if (!string.IsNullOrWhiteSpace(fileName))
            {
                yield return Path.GetFullPath(Path.Combine(appRoot, "fonts", fileName + ".ttf"));
            }
        }

    }

    private static IEnumerable<string> EnumerateFontAliasFileNames(string fontNameOrPath)
    {
        string normalized = Path.GetFileNameWithoutExtension(fontNameOrPath)
            .Replace(" ", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("-", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("_", string.Empty, StringComparison.OrdinalIgnoreCase)
            .ToLowerInvariant();

        switch (normalized)
        {
            case "":
            case "segoeui":
            case "segoe":
            case "default":
                yield return "segoeui.ttf";
                yield return "DejaVuSans.ttf";
                yield return "LiberationSans-Regular.ttf";
                yield return "Arial.ttf";
                break;
            case "arial":
                yield return "arial.ttf";
                yield return "Arial.ttf";
                yield return "DejaVuSans.ttf";
                yield return "LiberationSans-Regular.ttf";
                break;
            case "impact":
                yield return "impact.ttf";
                yield return "Impact.ttf";
                yield return "Teko-wght.ttf";
                break;
            case "consolas":
            case "monospace":
            case "mono":
                yield return "consola.ttf";
                yield return "Consolas.ttf";
                yield return "DejaVuSansMono.ttf";
                yield return "LiberationMono-Regular.ttf";
                break;
            case "teko":
                yield return "Teko-wght.ttf";
                break;
        }
    }
    private static void FillRect(IntPtr renderer, RectangleF bounds, KHColor color)
    {
        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SDL.SetRenderDrawColor(renderer, color.R, color.G, color.B, color.A);
        SDL.FRect rect = new SDL.FRect
        {
            X = bounds.X,
            Y = bounds.Y,
            W = Math.Max(1.0f, bounds.Width),
            H = Math.Max(1.0f, bounds.Height)
        };
        SDL.RenderFillRect(renderer, ref rect);
    }

    private static bool ShouldFlipHorizontally(float angleY)
    {
        float normalized = angleY % 360.0f;
        if (normalized < 0.0f)
        {
            normalized += 360.0f;
        }

        return normalized >= 90.0f && normalized < 270.0f;
    }

    private static KHColor ApplyOpacity(KHColor color, float opacity)
    {
        int alpha = Math.Clamp(
            (int)Math.Round(color.A * opacity, MidpointRounding.AwayFromZero),
            0,
            255);
        return KHColor.FromArgb(alpha, color.R, color.G, color.B);
    }

    private static KHColor ToDrawingColor(KHColor color)
    {
        return KHColor.FromArgb(color.A, color.R, color.G, color.B);
    }

    private static PointF ToDrawingPoint(KHPoint point)
    {
        return new PointF(point.X, point.Y);
    }

    private static RectangleF ToDrawingRect(KHRect rect)
    {
        return new RectangleF(rect.X, rect.Y, rect.Width, rect.Height);
    }

    private static string NormalizeMultilineText(string value)
        => (value ?? string.Empty).Replace("`r`n", "`n", StringComparison.Ordinal).Replace("`r", "`n", StringComparison.Ordinal);

    private static KHColor ShadeColor(KHColor color, float scale)
        => KHColor.FromArgb(
            color.A,
            Math.Clamp((int)(color.R * scale), 0, 255),
            Math.Clamp((int)(color.G * scale), 0, 255),
            Math.Clamp((int)(color.B * scale), 0, 255));

    private static KHColor LightenTowardWhite(KHColor color, float amount)
        => KHColor.FromArgb(
            color.A,
            Math.Clamp((int)(color.R + ((255 - color.R) * amount)), 0, 255),
            Math.Clamp((int)(color.G + ((255 - color.G) * amount)), 0, 255),
            Math.Clamp((int)(color.B + ((255 - color.B) * amount)), 0, 255));

    private static PixelPoint ResolveShadowOffset(int direction, int depth)
    {
        int clampedDepth = Math.Max(0, depth);
        return direction switch
        {
            1 => new PixelPoint(0, -clampedDepth),
            2 => new PixelPoint(clampedDepth, -clampedDepth),
            3 => new PixelPoint(clampedDepth, 0),
            4 => new PixelPoint(clampedDepth, clampedDepth),
            5 => new PixelPoint(0, clampedDepth),
            6 => new PixelPoint(-clampedDepth, clampedDepth),
            7 => new PixelPoint(-clampedDepth, 0),
            8 => new PixelPoint(-clampedDepth, -clampedDepth),
            _ => new PixelPoint(clampedDepth, clampedDepth)
        };
    }
}
