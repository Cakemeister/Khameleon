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

using System.Globalization;
using System.Runtime.InteropServices;
using System.Xml;
using System.Xml.Linq;
using SkiaSharp;

namespace Khameleon.Backend;

// Small, dependency-free SVG raster path for skin assets. It intentionally
// targets the SVG drawing vocabulary used by this repository: paths, rects,
// circles, ellipses, groups, solid colors, and linear/radial gradients.
internal static class SvgRasterImageLoader
{
    private sealed record GradientStop(float Offset, SKColor Color);
    private sealed record GradientDefinition(bool Radial, float X1, float Y1, float X2, float Y2, IReadOnlyList<GradientStop> Stops);

    public static RasterImageLoader.TexturePixels? LoadTexturePixels(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return null;
        }

        try
        {
            XDocument document = LoadSvgDocument(path);
            XElement? root = document.Root;
            if (root is null)
            {
                return null;
            }

            ParseViewport(root, out float viewX, out float viewY, out float viewWidth, out float viewHeight, out int width, out int height);
            Dictionary<string, GradientDefinition> gradients = ParseGradients(root);
            SKImageInfo info = new(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul);
            using SKBitmap bitmap = new(info);
            using SKCanvas canvas = new(bitmap);
            canvas.Clear(SKColors.Transparent);
            canvas.Scale(width / viewWidth, height / viewHeight);
            canvas.Translate(-viewX, -viewY);
            DrawChildren(canvas, root, gradients, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase), 1f);
            canvas.Flush();

            byte[] pixels = new byte[info.BytesSize];
            Marshal.Copy(bitmap.GetPixels(), pixels, 0, pixels.Length);
            return new RasterImageLoader.TexturePixels(pixels, width, height, info.RowBytes);
        }
        catch
        {
            return null;
        }
    }

    // Editor-written SVGs are often not well-formed XML namespaces-wise: older Inkscape output uses
    // `inkscape:`/`sodipodi:` attributes without declaring those prefixes, which XDocument.Load rejects
    // outright (the vectorimages.skn fish failed this way and silently rendered as nothing). Pre-declaring
    // the usual editor/metadata prefixes lets them parse; the attributes themselves are ignored. The
    // external DTD is never fetched.
    private static XDocument LoadSvgDocument(string path)
    {
        NameTable nameTable = new();
        XmlNamespaceManager namespaces = new(nameTable);
        namespaces.AddNamespace("svg", "http://www.w3.org/2000/svg");
        namespaces.AddNamespace("xlink", "http://www.w3.org/1999/xlink");
        namespaces.AddNamespace("inkscape", "http://www.inkscape.org/namespaces/inkscape");
        namespaces.AddNamespace("sodipodi", "http://sodipodi.sourceforge.net/DTD/sodipodi-0.dtd");
        namespaces.AddNamespace("rdf", "http://www.w3.org/1999/02/22-rdf-syntax-ns#");
        namespaces.AddNamespace("cc", "http://creativecommons.org/ns#");
        namespaces.AddNamespace("dc", "http://purl.org/dc/elements/1.1/");
        XmlReaderSettings settings = new()
        {
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null,
            NameTable = nameTable
        };
        using FileStream stream = File.OpenRead(path);
        using XmlReader reader = XmlReader.Create(stream, settings, new XmlParserContext(nameTable, namespaces, null, XmlSpace.None));
        return XDocument.Load(reader, LoadOptions.None);
    }

    private static void ParseViewport(XElement root, out float x, out float y, out float viewWidth, out float viewHeight, out int width, out int height)
    {
        float[] viewBox = ParseNumbers(Attr(root, "viewBox"));
        x = viewBox.Length >= 4 ? viewBox[0] : 0f;
        y = viewBox.Length >= 4 ? viewBox[1] : 0f;
        viewWidth = viewBox.Length >= 4 ? Math.Max(1f, viewBox[2]) : Math.Max(1f, ParseLength(Attr(root, "width"), 512f));
        viewHeight = viewBox.Length >= 4 ? Math.Max(1f, viewBox[3]) : Math.Max(1f, ParseLength(Attr(root, "height"), 512f));
        width = Math.Clamp((int)MathF.Round(ParseLength(Attr(root, "width"), viewWidth)), 1, 2048);
        height = Math.Clamp((int)MathF.Round(ParseLength(Attr(root, "height"), viewHeight)), 1, 2048);
    }

    private static Dictionary<string, GradientDefinition> ParseGradients(XElement root)
    {
        Dictionary<string, GradientDefinition> result = new(StringComparer.OrdinalIgnoreCase);
        foreach (XElement element in root.Descendants().Where(static e => e.Name.LocalName is "linearGradient" or "radialGradient"))
        {
            string id = Attr(element, "id");
            if (string.IsNullOrWhiteSpace(id))
            {
                continue;
            }

            bool radial = element.Name.LocalName == "radialGradient";
            List<GradientStop> stops = [];
            foreach (XElement stop in element.Elements().Where(static e => e.Name.LocalName == "stop"))
            {
                Dictionary<string, string> style = ReadStyle(stop, null);
                float offset = ParseLength(Attr(stop, "offset"), 0f, percentageScale: 0.01f);
                SKColor color = ParseColor(Value(stop, style, "stop-color", "#000000"), SKColors.Black);
                color = WithOpacity(color, ParseOpacity(Value(stop, style, "stop-opacity", "1"), 1f));
                stops.Add(new GradientStop(Math.Clamp(offset, 0f, 1f), color));
            }

            string href = element.Attributes().FirstOrDefault(static a => a.Name.LocalName == "href")?.Value ?? string.Empty;
            if (stops.Count == 0 && href.StartsWith('#') && result.TryGetValue(href[1..], out GradientDefinition? inherited))
            {
                stops.AddRange(inherited.Stops);
            }
            if (stops.Count == 0)
            {
                continue;
            }

            float x1 = ParseLength(Attr(element, radial ? "cx" : "x1"), radial ? 0.5f : 0f, 0.01f);
            float y1 = ParseLength(Attr(element, radial ? "cy" : "y1"), radial ? 0.5f : 0f, 0.01f);
            float x2 = ParseLength(Attr(element, radial ? "r" : "x2"), radial ? 0.5f : 1f, 0.01f);
            float y2 = ParseLength(Attr(element, radial ? "fy" : "y2"), radial ? y1 : 0f, 0.01f);
            result[id] = new GradientDefinition(radial, x1, y1, x2, y2, stops);
        }
        return result;
    }

    private static void DrawChildren(SKCanvas canvas, XElement parent, Dictionary<string, GradientDefinition> gradients, Dictionary<string, string> inheritedStyle, float inheritedOpacity)
    {
        foreach (XElement element in parent.Elements())
        {
            string name = element.Name.LocalName;
            if (name is "defs" or "metadata" or "title" or "desc" or "pattern" or "clipPath" or "mask" or "symbol")
            {
                continue;
            }

            Dictionary<string, string> style = ReadStyle(element, inheritedStyle);
            float opacity = inheritedOpacity * ParseOpacity(Value(element, style, "opacity", "1"), 1f);

            // An element's transform applies to it and everything inside it. Ignoring it placed artwork
            // that is positioned by a group matrix -- the Inkscape-era fish in vectorimages.skn are drawn
            // at x=-430 and pulled onto the 180px canvas by one -- entirely off-canvas, as a blank image.
            int saveCount = canvas.Save();
            try
            {
                if (TryParseTransform(Attr(element, "transform"), out SKMatrix transform))
                {
                    canvas.Concat(in transform);
                }

                if (name is "g" or "svg")
                {
                    DrawChildren(canvas, element, gradients, style, opacity);
                    continue;
                }

                using SKPath? path = CreatePath(element);
                if (path is null || path.IsEmpty)
                {
                    continue;
                }

                DrawPath(canvas, path, element, style, opacity, gradients);
            }
            finally
            {
                canvas.RestoreToCount(saveCount);
            }
        }
    }

    // SVG transform lists: matrix(a b c d e f), translate(x [y]), scale(x [y]), rotate(a [cx cy]),
    // skewX(a), skewY(a), applied left to right.
    private static bool TryParseTransform(string value, out SKMatrix result)
    {
        result = SKMatrix.Identity;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        bool any = false;
        int index = 0;
        while (index < value.Length)
        {
            int open = value.IndexOf('(', index);
            if (open < 0)
            {
                break;
            }

            int close = value.IndexOf(')', open);
            if (close < 0)
            {
                break;
            }

            string function = value[index..open].Trim().TrimStart(',').Trim().ToLowerInvariant();
            float[] args = ParseNumbers(value[(open + 1)..close]);
            index = close + 1;
            SKMatrix step;
            switch (function)
            {
                case "matrix" when args.Length >= 6:
                    step = new SKMatrix(args[0], args[2], args[4], args[1], args[3], args[5], 0f, 0f, 1f);
                    break;
                case "translate" when args.Length >= 1:
                    step = SKMatrix.CreateTranslation(args[0], args.Length >= 2 ? args[1] : 0f);
                    break;
                case "scale" when args.Length >= 1:
                    step = SKMatrix.CreateScale(args[0], args.Length >= 2 ? args[1] : args[0]);
                    break;
                case "rotate" when args.Length >= 1:
                    float radians = args[0] * MathF.PI / 180f;
                    step = args.Length >= 3
                        ? SKMatrix.CreateRotation(radians, args[1], args[2])
                        : SKMatrix.CreateRotation(radians);
                    break;
                case "skewx" when args.Length >= 1:
                    step = SKMatrix.CreateSkew(MathF.Tan(args[0] * MathF.PI / 180f), 0f);
                    break;
                case "skewy" when args.Length >= 1:
                    step = SKMatrix.CreateSkew(0f, MathF.Tan(args[0] * MathF.PI / 180f));
                    break;
                default:
                    continue;
            }

            result = result.PreConcat(step);
            any = true;
        }

        return any;
    }

    private static SKPath? CreatePath(XElement element)
    {
        string name = element.Name.LocalName;
        if (name == "path")
        {
            return SKPath.ParseSvgPathData(Attr(element, "d"));
        }

        SKPath path = new();
        switch (name)
        {
            case "rect":
                float x = ParseLength(Attr(element, "x"), 0f), y = ParseLength(Attr(element, "y"), 0f);
                float w = ParseLength(Attr(element, "width"), 0f), h = ParseLength(Attr(element, "height"), 0f);
                float rx = ParseLength(Attr(element, "rx"), 0f), ry = ParseLength(Attr(element, "ry"), rx);
                path.AddRoundRect(new SKRect(x, y, x + w, y + h), rx, ry);
                break;
            case "circle":
                path.AddCircle(ParseLength(Attr(element, "cx"), 0f), ParseLength(Attr(element, "cy"), 0f), ParseLength(Attr(element, "r"), 0f));
                break;
            case "ellipse":
                float cx = ParseLength(Attr(element, "cx"), 0f), cy = ParseLength(Attr(element, "cy"), 0f);
                float erx = ParseLength(Attr(element, "rx"), 0f), ery = ParseLength(Attr(element, "ry"), 0f);
                path.AddOval(new SKRect(cx - erx, cy - ery, cx + erx, cy + ery));
                break;
            default:
                path.Dispose();
                return null;
        }
        return path;
    }

    private static void DrawPath(SKCanvas canvas, SKPath path, XElement element, Dictionary<string, string> style, float opacity, Dictionary<string, GradientDefinition> gradients)
    {
        string fill = Value(element, style, "fill", "#000000");
        float fillOpacity = opacity * ParseOpacity(Value(element, style, "fill-opacity", "1"), 1f);
        if (!fill.Equals("none", StringComparison.OrdinalIgnoreCase) && fillOpacity > 0f)
        {
            using SKPaint paint = new()
            {
                IsAntialias = true,
                Style = SKPaintStyle.Fill,
                Color = WithOpacity(ParseColor(fill, SKColors.Black), fillOpacity)
            };
            paint.Shader = CreateGradientShader(fill, path.Bounds, gradients, fillOpacity);
            canvas.DrawPath(path, paint);
        }

        string stroke = Value(element, style, "stroke", "none");
        float strokeOpacity = opacity * ParseOpacity(Value(element, style, "stroke-opacity", "1"), 1f);
        if (!stroke.Equals("none", StringComparison.OrdinalIgnoreCase) && strokeOpacity > 0f)
        {
            using SKPaint paint = new()
            {
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = Math.Max(0.1f, ParseLength(Value(element, style, "stroke-width", "1"), 1f)),
                Color = WithOpacity(ParseColor(stroke, SKColors.Black), strokeOpacity),
                StrokeCap = Value(element, style, "stroke-linecap", "butt") == "round" ? SKStrokeCap.Round : SKStrokeCap.Butt
            };
            canvas.DrawPath(path, paint);
        }
    }

    private static SKShader? CreateGradientShader(string fill, SKRect bounds, Dictionary<string, GradientDefinition> gradients, float opacity)
    {
        if (!fill.StartsWith("url(#", StringComparison.OrdinalIgnoreCase) || !fill.EndsWith(')'))
        {
            return null;
        }

        string id = fill[5..^1];
        if (!gradients.TryGetValue(id, out GradientDefinition? gradient))
        {
            return null;
        }

        SKColor[] colors = gradient.Stops.Select(s => WithOpacity(s.Color, opacity)).ToArray();
        float[] positions = gradient.Stops.Select(static s => s.Offset).ToArray();
        float X(float unit) => bounds.Left + (bounds.Width * unit);
        float Y(float unit) => bounds.Top + (bounds.Height * unit);
        return gradient.Radial
            ? SKShader.CreateRadialGradient(new SKPoint(X(gradient.X1), Y(gradient.Y1)), Math.Max(1f, Math.Max(bounds.Width, bounds.Height) * gradient.X2), colors, positions, SKShaderTileMode.Clamp)
            : SKShader.CreateLinearGradient(new SKPoint(X(gradient.X1), Y(gradient.Y1)), new SKPoint(X(gradient.X2), Y(gradient.Y2)), colors, positions, SKShaderTileMode.Clamp);
    }

    private static Dictionary<string, string> ReadStyle(XElement element, Dictionary<string, string>? inherited)
    {
        Dictionary<string, string> style = inherited is null ? new(StringComparer.OrdinalIgnoreCase) : new(inherited, StringComparer.OrdinalIgnoreCase);
        foreach (string key in new[] { "fill", "fill-opacity", "stroke", "stroke-opacity", "stroke-width", "stroke-linecap", "opacity" })
        {
            string value = Attr(element, key);
            if (!string.IsNullOrWhiteSpace(value))
            {
                style[key] = value;
            }
        }
        foreach (string item in Attr(element, "style").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int separator = item.IndexOf(':');
            if (separator > 0)
            {
                style[item[..separator].Trim()] = item[(separator + 1)..].Trim();
            }
        }
        return style;
    }

    private static string Value(XElement element, Dictionary<string, string> style, string key, string fallback)
        => !string.IsNullOrWhiteSpace(Attr(element, key)) ? Attr(element, key) : style.TryGetValue(key, out string? value) ? value : fallback;
    private static string Attr(XElement element, string name) => element.Attributes().FirstOrDefault(a => a.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase))?.Value ?? string.Empty;
    private static float ParseOpacity(string value, float fallback) => Math.Clamp(ParseLength(value, fallback, 0.01f), 0f, 1f);
    private static float ParseLength(string value, float fallback, float percentageScale = 1f)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        string text = value.Trim();
        bool percent = text.EndsWith('%');
        if (percent)
        {
            text = text[..^1];
        }

        text = text.TrimEnd('p', 'x', 't');
        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float result) ? result * (percent ? percentageScale : 1f) : fallback;
    }
    private static float[] ParseNumbers(string value) => value.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(v => float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float n) ? n : 0f).ToArray();
    private static SKColor ParseColor(string value, SKColor fallback)
    {
        string text = value.Trim();
        if (text.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            return SKColors.Transparent;
        }

        if (SKColor.TryParse(text, out SKColor color))
        {
            return color;
        }

        return text.ToLowerInvariant() switch
        {
            "white" => SKColors.White,
            "black" => SKColors.Black,
            "transparent" => SKColors.Transparent,
            _ => fallback
        };
    }
    private static SKColor WithOpacity(SKColor color, float opacity) => color.WithAlpha((byte)Math.Clamp((int)MathF.Round(color.Alpha * opacity), 0, 255));
}
