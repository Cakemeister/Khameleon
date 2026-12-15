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
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Color = Khameleon.LibCore.Primitives.KHColor;
using PointF = Khameleon.LibCore.Primitives.KHPoint;
using RectangleF = Khameleon.LibCore.Primitives.KHRect;
using Khameleon.Common.Misc;
using Khameleon.Common.Models3D;
using Khameleon.Ffmpeg;
using Khameleon.LibCore.Input;
using Khameleon.LibCore.Scene;
using Khameleon.LibCore.UI;
using Khameleon.LibCore.Images;
using SDL3;
using SDL = Khameleon.Backend.Sdl.Sdl3GpuDraw;

namespace Khameleon.Backend;

internal sealed partial class SdlGpuSceneRenderer : IDisposable
{
    private readonly record struct PixelRect(int X, int Y, int Width, int Height)
    {
        public int Left => X;
        public int Top => Y;
        public int Right => X + Width;
        public int Bottom => Y + Height;
    }

    private readonly record struct PixelSize(int Width, int Height);

    private sealed class TextureEntry
    {
        public TextureEntry(
            IntPtr texture,
            int width,
            int height,
            long lastUsedTicks,
            object? sourceFrameIdentity = null,
            bool preferNearestScale = false)
        {
            Texture = texture;
            Width = width;
            Height = height;
            LastUsedTicks = lastUsedTicks;
            SourceFrameIdentity = sourceFrameIdentity;
            PreferNearestScale = preferNearestScale;
        }

        public IntPtr Texture { get; }

        public int Width { get; }

        public int Height { get; }

        public long LastUsedTicks
        {
            get; set;
        }

        public object? SourceFrameIdentity
        {
            get; set;
        }

        public bool PreferNearestScale { get; }
    }

    private sealed class AsyncMovieFrameState
    {
        public readonly object Gate = new();
        public Task<MoviePixelFrame?>? DecodeTask;
        public MoviePixelFrame? CompletedFrame;
        public Exception? Error;
    }

    private readonly record struct ModelMaterialRenderData(
        TextureEntry? Texture,
        string Name,
        Color DiffuseColor,
        bool TextureIsOpaque,
        bool TextureHasAlpha,
        Color TextureFallbackColor,
        Vector2 UvOffset,
        Vector2 UvScale,
        float Opacity,
        int PaintPriority);

    private readonly record struct ModelTextureFallbackData(
        bool IsOpaque,
        Color AverageColor,
        bool IsCutout);

    private readonly record struct ModelMaterialUvTransform(
        Vector2 Offset,
        Vector2 Scale,
        int RepeatColumns,
        int RepeatRows)
    {
        public bool IsIdentity => Offset == Vector2.Zero && Scale == Vector2.One;

        public bool RequiresTiledTexture => RepeatColumns > 1 || RepeatRows > 1;
    }

    private readonly record struct ModelRenderTriangle(
        PointF A,
        PointF B,
        PointF C,
        Vector2 UvA,
        Vector2 UvB,
        Vector2 UvC,
        float DepthA,
        float DepthB,
        float DepthC,
        float AverageDepth,
        float MinDepth,
        float MaxDepth,
        TextureEntry? Texture,
        bool TextureHasAlpha,
        SDL.FColor TextureVertexColor,
        Color FillColor,
        int PaintPriority,
        int SourceTriangleIndex);

    private readonly record struct ModelSubdividedVertex(
        PointF Position,
        Vector2 Uv,
        float Depth);

    private readonly record struct PlanarCylinderGeometry(
        PointF[] TopRing,
        PointF[] BottomRing,
        PointF TopLeft,
        PointF TopRight,
        PointF BottomRight,
        PointF BottomLeft);

    private readonly record struct PlanarConeGeometry(
        PointF[] BaseRing,
        PointF Apex,
        PointF LeftBase,
        PointF RightBase);

    private readonly record struct ProjectedCylinderVertex(
        PointF ProjectedPoint,
        float Depth,
        float U,
        float V);

    private readonly record struct ProjectedCylinderTriangle(
        ProjectedCylinderVertex A,
        ProjectedCylinderVertex B,
        ProjectedCylinderVertex C,
        float AverageDepth);

    private readonly Action<string, Exception> _logManagedException;
    private readonly Action<string> _logInfo;
    private readonly SdlGpuFontRenderer _fontRenderer;
    private readonly bool _useAntialiasing;
    private readonly bool _useMultipleCores;
    private readonly int _debugScreen;
    private readonly int _debugScene;
    private readonly int _debugSkin;
    private readonly int _debugModels;
    private readonly int _debugParticleSystem;
    private readonly Dictionary<string, TextureEntry> _imageTextureCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, TextureEntry> _movieTextureCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ModelTextureFallbackData> _modelTextureFallbackCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IMovieFrameSource> _movieFrameSources = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, AsyncMovieFrameState> _asyncMovieFrameStates = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, long> _movieLastUsedTicks = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _failedImagePaths = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _failedMoviePaths = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _reportedMoviePaths = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _loggedModelPaths = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _loggedBatchOrderModelPaths = new(StringComparer.OrdinalIgnoreCase);
    private FrontendSnapshot? _snapshot;
    private UiAssetResolutionContext? _assetResolutionContext;
    private Func<IntPtr, string, RectangleF, bool>? _applyShaderEffect;
    private Action<IntPtr>? _clearShaderEffect;
    private long _nextMoviePruneTicks;
    private string? _activeShaderName;
    private RectangleF? _activeShaderRegion;
    private bool _loggedFirstPaint;
    [ThreadStatic]
    private static int s_renderClipWidth;
    [ThreadStatic]
    private static int s_renderClipHeight;

    private const long MovieSourceIdleMilliseconds = 15000L;
    private const long MovieSourcePruneIntervalMilliseconds = 3000L;
    private const int MaxMovieSourcesPrunedPerPass = 4;
    private const int FallbackDebugFontPixelHeight = 8;
    private const int CubeTextureSubdivision = 6;
    private const int ModelTextureMaxSubdivision = 12;
    private const int ModelGeometryMaxSubdivision = 8;
    private const int ModelTiledTextureMaxDimension = 4096;
    private const int ModelTiledTextureMaxRepeatsPerAxis = 256;
    private static readonly ModelMesh FallbackCabinetWireframeMesh = CreateFallbackCabinetWireframeMesh();

    public SdlGpuSceneRenderer(
        Action<string, Exception> logManagedException,
        Action<string> logInfo,
        bool useAntialiasing,
        bool useMultipleCores,
        int debugScreen,
        int debugScene,
        int debugSkin,
        int debugModels,
        int debugParticleSystem)
    {
        _logManagedException = logManagedException;
        _logInfo = logInfo;
        _useAntialiasing = useAntialiasing;
        _useMultipleCores = useMultipleCores;
        _debugScreen = Math.Max(0, debugScreen);
        _debugScene = Math.Max(0, debugScene);
        _debugSkin = Math.Max(0, debugSkin);
        _debugModels = Math.Max(0, debugModels);
        _debugParticleSystem = Math.Max(0, debugParticleSystem);
        _fontRenderer = new SdlGpuFontRenderer(
            _logManagedException,
            () => _assetResolutionContext?.AppRoot ?? Directory.GetCurrentDirectory(),
            _useAntialiasing,
            _logInfo);
    }

    public string? ActiveShaderName => _activeShaderName;

    public RectangleF? ActiveShaderRegion => _activeShaderRegion;

    public void ConfigureShaderEffects(
        Func<IntPtr, string, RectangleF, bool>? applyShaderEffect,
        Action<IntPtr>? clearShaderEffect)
    {
        _applyShaderEffect = applyShaderEffect;
        _clearShaderEffect = clearShaderEffect;
    }

    public void UpdateSnapshot(FrontendSnapshot snapshot, UiAssetResolutionContext? assetResolutionContext)
    {
        _snapshot = snapshot;
        _assetResolutionContext = assetResolutionContext;
        (_activeShaderName, _activeShaderRegion) = ResolveActiveShader(snapshot.Skin?.CurrentScreen);
    }

    public bool Render(IntPtr renderer, int width, int height)
    {
        if (renderer == IntPtr.Zero)
        {
            return false;
        }

        s_renderClipWidth = Math.Max(0, width);
        s_renderClipHeight = Math.Max(0, height);

        SkinScreen? screen = _snapshot?.Skin?.CurrentScreen;
        if (!_loggedFirstPaint)
        {
            string screenName = screen?.Name ?? "<none>";
            _logInfo($"SDL3 scene renderer first paint: size={width}x{height}, screen={screenName}");
            _loggedFirstPaint = true;
        }

        Color backgroundColor = screen?.BackgroundColor ?? Color.Black;
        SetDrawColor(renderer, backgroundColor);
        SDL.RenderClear(renderer);
        if (_debugScreen > 1)
        {
            DrawBackdrop(renderer, width);
        }

        // The debug grid takes its place in the scene's draw order at KHScene.DebugGridZ, over the skin and under the FPS.
        bool gridPending = _snapshot?.ShowGrid == true;
        if (screen is null)
        {
            if (gridPending)
            {
                DrawDebugGrid(renderer, width, height);
            }

            if (_debugScreen > 0)
            {
                DrawDebugText(renderer, 18f, 18f, "Khameleon waiting for scene...");
            }

            PruneMovieSources(renderer);
            _fontRenderer.PruneCaches();
            return true;
        }

        if (screen.BackgroundObject is { Visible: true } backgroundObject)
        {
            try
            {
                DrawObject(renderer, backgroundObject);
            }
            catch (Exception ex)
            {
                _logInfo($"GPU draw exception (background): type={backgroundObject.GetType().Name}, object={backgroundObject.Name}, error={ex.GetType().Name}: {ex.Message}");
                _logManagedException($"GPU draw failed for background object {backgroundObject.GetType().Name} {backgroundObject.Name}", ex);
            }
        }

        if (screen.Scene.Entries.Count > 0)
        {
            foreach (KHSceneEntry entry in screen.Scene.Entries)
            {
                if (gridPending && entry.Params.CenterZ > KHScene.DebugGridZ)
                {
                    DrawDebugGrid(renderer, width, height);
                    gridPending = false;
                }

                if (!entry.Object.Visible)
                {
                    continue;
                }

                try
                {
                    DrawObject(renderer, entry.Object);
                }
                catch (Exception ex)
                {
                    _logInfo($"GPU draw exception (scene entry): type={entry.EntryType}, object={entry.Object.Name}, error={ex.GetType().Name}: {ex.Message}");
                    _logManagedException($"GPU draw failed for scene entry {entry.EntryType} object {entry.Object.Name}", ex);
                }
            }
        }
        else
        {
            foreach (UIObject obj in screen.Objects)
            {
                if (!obj.Visible)
                {
                    continue;
                }

                try
                {
                    DrawObject(renderer, obj);
                }
                catch (Exception ex)
                {
                    _logInfo($"GPU draw exception (object): type={obj.GetType().Name}, object={obj.Name}, error={ex.GetType().Name}: {ex.Message}");
                    _logManagedException($"GPU draw failed for object {obj.GetType().Name} {obj.Name}", ex);
                }
            }
        }

        // Nothing in the scene sits above the grid's z, so it goes on top.
        if (gridPending)
        {
            DrawDebugGrid(renderer, width, height);
        }

        PruneMovieSources(renderer);
        _fontRenderer.PruneCaches();
        return true;
    }

    public void Dispose()
    {
        WaitForAllAsyncMovieFrameStates();
        foreach (IMovieFrameSource source in _movieFrameSources.Values)
        {
            source.Dispose();
        }

        _asyncMovieFrameStates.Clear();
        _movieFrameSources.Clear();
        _movieLastUsedTicks.Clear();

        foreach (TextureEntry entry in _imageTextureCache.Values)
        {
            SDL.DestroyTexture(entry.Texture);
        }

        _imageTextureCache.Clear();

        foreach (TextureEntry entry in _movieTextureCache.Values)
        {
            SDL.DestroyTexture(entry.Texture);
        }

        _movieTextureCache.Clear();

        _fontRenderer.Dispose();
        _failedImagePaths.Clear();
        _failedMoviePaths.Clear();
        _reportedMoviePaths.Clear();
    }

    private static (string? Name, RectangleF? Region) ResolveActiveShader(SkinScreen? screen)
    {
        if (screen is null)
        {
            return (null, null);
        }

        if (screen.BackgroundObject is { Visible: true } backgroundObject &&
            !UsesObjectLevelShader(backgroundObject) &&
            GpuShaderEffectSupport.TryNormalizeSupportedName(backgroundObject.ShaderName, out string backgroundShaderName))
        {
            return (backgroundShaderName, backgroundObject.Rect);
        }

        if (screen.Scene.Entries.Count > 0)
        {
            foreach (KHSceneEntry entry in screen.Scene.Entries)
            {
                if (!entry.Object.Visible)
                {
                    continue;
                }

                if (!UsesObjectLevelShader(entry.Object) &&
                    GpuShaderEffectSupport.TryNormalizeSupportedName(entry.Object.ShaderName, out string shaderName))
                {
                    return (shaderName, entry.Object.Rect);
                }
            }
        }
        else
        {
            foreach (UIObject obj in screen.Objects)
            {
                if (!obj.Visible)
                {
                    continue;
                }

                if (!UsesObjectLevelShader(obj) &&
                    GpuShaderEffectSupport.TryNormalizeSupportedName(obj.ShaderName, out string shaderName))
                {
                    return (shaderName, obj.Rect);
                }
            }
        }

        return (null, null);
    }

    // A Text element's <Shader> shades that text only. It used to fall through to ResolveActiveShader and
    // become the frame shader for the whole screen: fonttest.skn's "Inferno shaded" line turned every
    // panel, sphere, glyph and drop shadow pale yellow, and the shadows -- now pale instead of dark -- read
    // as doubled text.
    private static bool UsesObjectLevelShader(UIObject obj)
        => obj is UIShape shape && IsObjectLevelShaderShape(shape) ||
           obj is UIParticleSystem particleSystem && IsObjectLevelShaderParticleSystem(particleSystem) ||
           obj is UIText text && !string.IsNullOrWhiteSpace(text.ShaderName) ||
           obj is UIImage image && !string.IsNullOrWhiteSpace(image.ShaderName);

    private void DrawObject(IntPtr renderer, UIObject obj)
    {
        switch (obj)
        {
            case UIText text:
                DrawTextObject(renderer, text);
                break;
            case UIMultiline multiline:
                DrawMultilineObject(renderer, multiline);
                break;
            case UIImage image:
                DrawImageObject(renderer, image);
                break;
            case UIMovie movie:
                DrawMovieObject(renderer, movie);
                break;
            case UIGrid grid:
                DrawGridObject(renderer, grid);
                break;
            case UIShape shape:
                DrawShapeObject(renderer, shape);
                break;
            case UIGameList list:
                DrawGameListObject(renderer, list);
                break;
            case UIPanel panel:
                DrawPanelObject(renderer, panel);
                foreach (UIObject child in panel.Children)
                {
                    if (child.Visible)
                    {
                        DrawObject(renderer, child);
                    }
                }

                break;
            case UIWindow window:
                DrawWindowObject(renderer, window);
                foreach (UIObject child in window.Children)
                {
                    if (child.Visible)
                    {
                        DrawObject(renderer, child);
                    }
                }

                break;
            case UIButton button:
                DrawButtonObject(renderer, button);
                break;
            case UIParticleSystem particleSystem:
                DrawParticleSystemObject(renderer, particleSystem);
                break;
            default:
                if (_debugScreen > 0)
                {
                    DrawDebugText(renderer, obj.Rect.X + 4f, obj.Rect.Y + 4f, obj.GetType().Name);
                }

                break;
        }
    }

    private void DrawImageObject(IntPtr renderer, UIImage image)
    {
        string? imagePath = ResolveAssetPath(
            image.GetResolvedAssetPath(),
            image.Asset.FixedFileName,
            image.FixedFileName);

        bool imageShaderApplied = TryApplyImageShader(renderer, image);
        try
        {
            if (TryDrawMoviePath(
                    renderer,
                    imagePath,
                    image.Rect,
                    image.SceneParams,
                    image.RotationCenterSet,
                    image.RotationCenter,
                    image.AspectConstraint,
                    image.BlendMode,
                    image.PixelAlphaPosition,
                    image.ScrollPositionX,
                    image.ScrollPositionY,
                    ResolveLegacyColorKey(image)))
            {
                return;
            }
        }
        finally
        {
            if (imageShaderApplied)
            {
                _clearShaderEffect!(renderer);
                SDL.SetGPURenderState(renderer, IntPtr.Zero);
            }
        }

        if (_debugScreen > 0)
        {
            DrawPlaceholder(renderer, image.Rect, Color.FromArgb(60, 80, 120), "Image");
        }
    }

    // An Image element's (or background's) <Shader> shades that image only, scoped like text and shapes.
    // It used to become the frame shader for the whole screen: khameleon.skn's lightning shader on the
    // ARENA background also struck the fighter and the gameplay movie, each in its own texture space.
    private bool TryApplyImageShader(IntPtr renderer, UIImage image)
    {
        return _applyShaderEffect is not null &&
            _clearShaderEffect is not null &&
            image.Rect.Width > 0.0f &&
            image.Rect.Height > 0.0f &&
            GpuShaderEffectSupport.TryNormalizeSupportedName(image.ShaderName, out string shaderName) &&
            !string.Equals(shaderName, _activeShaderName, StringComparison.OrdinalIgnoreCase) &&
            _applyShaderEffect(renderer, shaderName, image.Rect);
    }

    private void DrawMovieObject(IntPtr renderer, UIMovie movie)
    {
        string? resolvedPath = ResolveAssetPath(
            movie.GetResolvedAssetPath(),
            movie.Asset.ResolvedFileName,
            movie.Asset.FixedFileName,
            movie.FixedFileName);

        if (TryDrawMoviePath(
                renderer,
                resolvedPath,
                movie.Rect,
                movie.SceneParams,
                movie.RotationCenterSet,
                movie.RotationCenter,
                movie.AspectConstraint,
                movie.BlendMode,
                movie.PixelAlphaPosition,
                keyAlphaColor: ResolveLegacyColorKey(movie)))
        {
            return;
        }

        string? fallbackPath = ResolveAssetPath(
            movie.GetResolvedFallbackImagePath(),
            movie.Asset.ResolvedFileName,
            movie.Asset.FixedFileName,
            movie.FixedFileName);
        if (TryDrawMoviePath(
                renderer,
                fallbackPath,
                movie.Rect,
                movie.SceneParams,
                movie.RotationCenterSet,
                movie.RotationCenter,
                movie.AspectConstraint,
                movie.BlendMode,
                movie.PixelAlphaPosition,
                keyAlphaColor: ResolveLegacyColorKey(movie)))
        {
            return;
        }

        if (_debugScreen > 0)
        {
            DrawPlaceholder(renderer, movie.Rect, Color.FromArgb(95, 58, 22), "Movie");
        }
    }

    private void DrawShapeObject(IntPtr renderer, UIShape shape)
    {
        RectangleF bounds = ApplyShapeAspectConstraint(
            ResolveAnimatedBounds(shape.Rect, shape.SceneParams),
            shape.AspectConstraint);
        string subtype = UIShape.NormalizeSubtype(shape.Subtype);
        bool modelSubtype = subtype == "model";
        bool forceModelWireframe = modelSubtype && _snapshot?.ModelWireframeOnly == true;
        int firstModelSegmentDiagnostic = modelSubtype
            ? Math.Clamp(_snapshot?.ModelFirstSegmentDiagnostic ?? 0, 0, 6)
            : 0;
        bool projectedBoxSubtype = UIShape.IsProjectedBoxSubtype(subtype);
        bool shaderTextured = TryDrawProceduralShaderShape(renderer, shape, bounds, subtype);
        bool textured = !shaderTextured && !projectedBoxSubtype && !modelSubtype && TryDrawShapeTexture(renderer, shape, bounds);
        Color fillColor = ResolveShapeColor(shape, Color.FromArgb(80, 160, 160, 160));
        Color lineColor = ResolveShapeColor(shape, Color.White);

        if (subtype == "line")
        {
            if (shaderTextured)
            {
                return;
            }

            DrawLineShape(renderer, shape, bounds, lineColor);
            return;
        }

        if (subtype == "arc")
        {
            if (shaderTextured)
            {
                return;
            }

            DrawArcShape(renderer, shape, bounds, lineColor);
            return;
        }

        if (subtype == "pie")
        {
            DrawPieShape(renderer, shape, bounds, fillColor, lineColor, textured || shaderTextured);
            return;
        }

        if (subtype == "sphere")
        {
            if (!textured && !shaderTextured)
            {
                RectangleF sphereBounds = CreateCenteredSquareBounds(bounds);
                DrawSphere(renderer, sphereBounds, fillColor, lineColor, shape.SceneParams.Opacity, shape.IsWireframe);
            }
            else
            {
                DrawEllipseOutline(renderer, bounds, lineColor, shape.SceneParams.Opacity);
            }

            return;
        }

        if (subtype is "ellipse" or "circle")
        {
            if (!textured && !shaderTextured && !shape.IsWireframe)
            {
                FillEllipse(renderer, bounds, fillColor, shape.SceneParams.Opacity);
            }

            DrawEllipseOutline(renderer, bounds, lineColor, shape.SceneParams.Opacity);
            return;
        }

        if (subtype == "triangle")
        {
            SDL.FPoint[] trianglePoints = CreateTrianglePoints(bounds);
            if (!textured && !shaderTextured && !shape.IsWireframe)
            {
                DrawSolidTriangle(
                    renderer,
                    trianglePoints,
                    fillColor,
                    shape.SceneParams.Opacity);
            }

            if (shape.IsWireframe)
            {
                DrawTriangleOutline(renderer, bounds, lineColor, shape.SceneParams.Opacity);
            }

            return;
        }

        if (subtype is "roundrect" or "roundrectangle")
        {
            if (!textured && !shaderTextured && Math.Abs(shape.SceneParams.AngleZ) > 0.01f)
            {
                DrawRotatedRoundRect(
                    renderer,
                    bounds,
                    fillColor,
                    lineColor,
                    ResolveRoundRectRadius(shape, bounds),
                    shape.SceneParams.AngleZ,
                    shape.SceneParams.Opacity,
                    shape.IsWireframe,
                    shape.RotationCenterSet,
                    shape.RotationCenter);
                return;
            }

            if (!textured && !shaderTextured && !shape.IsWireframe)
            {
                FillRoundRect(renderer, bounds, ResolveRoundRectRadius(shape, bounds), fillColor, shape.SceneParams.Opacity);
            }

            DrawRoundRectOutline(renderer, bounds, ResolveRoundRectRadius(shape, bounds), lineColor, shape.SceneParams.Opacity, shape.StrokeWidth);
            return;
        }

        if (projectedBoxSubtype)
        {
            if (shaderTextured)
            {
                DrawProjectedBoxShape(renderer, shape, bounds, lineColor, shape.SceneParams.Opacity, forceCube: subtype == "cube", forceWireframe: true);
                return;
            }

            DrawProjectedBoxShape(renderer, shape, bounds, lineColor, shape.SceneParams.Opacity, forceCube: subtype == "cube");
            if (_debugScreen > 1)
            {
                DrawDebugText(renderer, bounds.X + 6f, bounds.Y + 6f, subtype);
            }

            return;
        }

        if (subtype == "teapot")
        {
            if (shaderTextured)
            {
                DrawTeapotShape(renderer, bounds, fillColor, lineColor, shape.SceneParams.Opacity, wireframe: true);
                return;
            }

            DrawTeapotShape(renderer, bounds, fillColor, lineColor, shape.SceneParams.Opacity, shape.IsWireframe);
            if (_debugScreen > 1)
            {
                DrawDebugText(renderer, bounds.X + 6f, bounds.Y + 6f, subtype);
            }

            return;
        }

        if (modelSubtype)
        {
            Color modelFillColor = ResolveShapeColor(shape, Color.FromArgb(200, 180, 210, 235));
            if (TryDrawModelShape(
                    renderer,
                    shape,
                    bounds,
                    modelFillColor,
                    lineColor,
                    forceModelWireframe,
                    firstModelSegmentDiagnostic))
            {
                if (_debugModels > 1)
                {
                    DrawDebugText(renderer, bounds.X + 6f, bounds.Y + 6f, subtype);
                }

                return;
            }

            DrawFallbackCabinetModelShape(renderer, shape, bounds, lineColor);
            if (_debugModels > 1)
            {
                DrawDebugText(renderer, bounds.X + 6f, bounds.Y + 6f, "model-fallback");
            }

            return;
        }

        if (subtype is "cone" or "cylinder")
        {
            if (shaderTextured)
            {
                if (subtype == "cone")
                {
                    DrawConeShape(renderer, shape, bounds, fillColor, lineColor, shape.SceneParams.Opacity, wireframe: true);
                }
                else
                {
                    DrawProjectedCylinderCapSegments(renderer, shape, bounds);
                }

                return;
            }

            if (subtype == "cylinder")
            {
                if (shape.CylinderCapSegments > 0)
                {
                    DrawProjectedSolidCylinderShape(renderer, shape, bounds, fillColor);
                }
                else
                {
                    DrawCylinderShape(renderer, shape, bounds, fillColor, lineColor, shape.SceneParams.Opacity, shape.IsWireframe);
                }

                DrawProjectedCylinderCapSegments(renderer, shape, bounds);
            }
            else
            {
                DrawConeShape(renderer, shape, bounds, fillColor, lineColor, shape.SceneParams.Opacity, shape.IsWireframe);
            }

            if (_debugScreen > 0)
            {
                DrawDebugText(renderer, bounds.X + 6f, bounds.Y + 6f, subtype);
            }

            return;
        }

        if (!textured && !shaderTextured && !shape.IsWireframe)
        {
            FillRect(renderer, bounds, fillColor, shape.SceneParams.Opacity);
        }

        DrawRectOutline(renderer, bounds, lineColor, shape.SceneParams.Opacity);
    }

    private static void DrawTeapotShape(
        IntPtr renderer,
        RectangleF bounds,
        Color fillColor,
        Color lineColor,
        float opacity,
        bool wireframe,
        float angleXDegrees = 0.0f,
        float angleYDegrees = 0.0f,
        float angleZDegrees = 0.0f)
    {
        RectangleF teapotBounds = new RectangleF(
            (int)MathF.Round(bounds.X),
            (int)MathF.Round(bounds.Y),
            Math.Max(1, (int)MathF.Round(bounds.Width)),
            Math.Max(1, (int)MathF.Round(bounds.Height)));
        if (!TeapotMeshBuilder.TryBuildProjectedTeapotMesh(
                teapotBounds,
                grid: 10,
                cameraDistance: 12.0f,
                fillRatio: 0.92f,
                out List<TeapotMeshBuilder.TeapotRenderedTriangle> triangles,
                out List<(PointF A, PointF B)> wireSegments,
                angleXDegrees: angleXDegrees,
                angleYDegrees: angleYDegrees,
                angleZDegrees: angleZDegrees,
                includeWireSegments: wireframe,
                includeTriangles: !wireframe))
        {
            FillRect(renderer, bounds, fillColor, opacity);
            DrawRectOutline(renderer, bounds, lineColor, opacity);
            return;
        }

        if (wireframe)
        {
            DrawTeapotWireBatch(renderer, wireSegments, ToSdlFColor(ApplyOpacity(lineColor, opacity)));
            return;
        }

        // The whole teapot goes out as one depth-sorted triangle list in a single RenderGeometry call.
        // Filling each of its ~6,400 triangles through FillTriangle issued one scanline draw command per
        // pixel row of every triangle -- thousands of GPU draws per teapot, which held the shapes skin's
        // juggling streams well under 20fps. The canvas depth test is LessOrEqual and every vertex of one
        // call shares the call's depth, so later (nearer) triangles still paint over earlier ones.
        triangles.Sort(static (left, right) => right.AverageDepth.CompareTo(left.AverageDepth));
        DrawTeapotTriangleBatch(
            renderer,
            triangles,
            triangle => ToSdlFColor(ApplyOpacity(ScaleColor(fillColor, triangle.LightAmount), opacity)),
            null);
    }

    private static void DrawTeapotTriangleBatch(
        IntPtr renderer,
        List<TeapotMeshBuilder.TeapotRenderedTriangle> triangles,
        Func<TeapotMeshBuilder.TeapotRenderedTriangle, SDL.FColor> colorForTriangle,
        RectangleF? texCoordBounds)
    {
        SDL.Vertex[] vertices = new SDL.Vertex[triangles.Count * 3];
        int vertexCount = 0;
        foreach (TeapotMeshBuilder.TeapotRenderedTriangle triangle in triangles)
        {
            PointF a = new PointF(triangle.A.X, triangle.A.Y);
            PointF b = new PointF(triangle.B.X, triangle.B.Y);
            PointF c = new PointF(triangle.C.X, triangle.C.Y);
            if (!IsFinite(a) || !IsFinite(b) || !IsFinite(c))
            {
                continue;
            }

            SDL.FColor color = colorForTriangle(triangle);
            vertices[vertexCount++] = CreateTeapotVertex(a, color, texCoordBounds);
            vertices[vertexCount++] = CreateTeapotVertex(b, color, texCoordBounds);
            vertices[vertexCount++] = CreateTeapotVertex(c, color, texCoordBounds);
        }

        if (vertexCount == 0)
        {
            return;
        }

        int[] indices = new int[vertexCount];
        for (int index = 0; index < indices.Length; index++)
        {
            indices[index] = index;
        }

        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SDL.RenderGeometry(renderer, IntPtr.Zero, vertices, vertexCount, indices, indices.Length);
    }

    // A wireframe teapot has ~7,000 grid segments. Each one went through SDL.RenderLine as its own draw
    // command; this emits the same one-pixel-wide quad per segment that RenderLine builds, but for the
    // whole teapot in one call.
    private static void DrawTeapotWireBatch(IntPtr renderer, List<(PointF A, PointF B)> segments, SDL.FColor color)
    {
        if (segments.Count == 0)
        {
            return;
        }

        SDL.Vertex[] vertices = new SDL.Vertex[segments.Count * 4];
        int[] indices = new int[segments.Count * 6];
        int vertexCursor = 0;
        int indexCursor = 0;
        foreach ((PointF A, PointF B) segment in segments)
        {
            Vector2 start = new Vector2(segment.A.X, segment.A.Y);
            Vector2 end = new Vector2(segment.B.X, segment.B.Y);
            Vector2 delta = end - start;
            if (delta.LengthSquared() < 0.0001f)
            {
                delta = Vector2.UnitX;
            }

            Vector2 normal = Vector2.Normalize(new Vector2(-delta.Y, delta.X)) * 0.5f;
            int first = vertexCursor;
            vertices[vertexCursor++] = CreateTeapotWireVertex(start + normal, color);
            vertices[vertexCursor++] = CreateTeapotWireVertex(end + normal, color);
            vertices[vertexCursor++] = CreateTeapotWireVertex(end - normal, color);
            vertices[vertexCursor++] = CreateTeapotWireVertex(start - normal, color);
            indices[indexCursor++] = first;
            indices[indexCursor++] = first + 1;
            indices[indexCursor++] = first + 2;
            indices[indexCursor++] = first;
            indices[indexCursor++] = first + 2;
            indices[indexCursor++] = first + 3;
        }

        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SDL.RenderGeometry(renderer, IntPtr.Zero, vertices, vertices.Length, indices, indices.Length);
    }

    private static SDL.Vertex CreateTeapotWireVertex(Vector2 position, SDL.FColor color)
        => new SDL.Vertex
        {
            Position = new SDL.FPoint { X = position.X, Y = position.Y },
            Color = color
        };

    private static SDL.Vertex CreateTeapotVertex(PointF point, SDL.FColor color, RectangleF? texCoordBounds)
        => texCoordBounds is RectangleF bounds
            ? CreateShaderVertex(point, bounds, color)
            : new SDL.Vertex
            {
                Position = new SDL.FPoint { X = point.X, Y = point.Y },
                Color = color
            };

    private bool TryDrawProceduralShaderShape(IntPtr renderer, UIShape shape, RectangleF bounds, string subtype)
    {
        if (_applyShaderEffect is null ||
            _clearShaderEffect is null ||
            shape.IsWireframe ||
            !IsObjectLevelShaderShape(shape) ||
            bounds.Width <= 0.0f ||
            bounds.Height <= 0.0f ||
            !GpuShaderEffectSupport.TryNormalizeSupportedName(shape.ShaderName, out string shaderName) ||
            string.Equals(shaderName, _activeShaderName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!_applyShaderEffect(renderer, shaderName, bounds))
        {
            return false;
        }

        try
        {
            return DrawShaderShape(renderer, shape, bounds, subtype);
        }
        finally
        {
            _clearShaderEffect(renderer);
            SDL.SetGPURenderState(renderer, IntPtr.Zero);
        }
    }

    private static bool IsObjectLevelShaderShape(UIShape shape)
        => shape.TextureAsset.ContentKind is TextureContentKind.Gradient or TextureContentKind.Mandelbrot ||
           !string.IsNullOrWhiteSpace(shape.ShaderName);

    private static bool IsObjectLevelShaderParticleSystem(UIParticleSystem particleSystem)
        => particleSystem.TextureContentKind is TextureContentKind.Gradient or TextureContentKind.Mandelbrot ||
           !string.IsNullOrWhiteSpace(particleSystem.ShaderName);

    private bool DrawShaderShape(IntPtr renderer, UIShape shape, RectangleF bounds, string subtype)
    {
        switch (subtype)
        {
            case "line":
                DrawShaderLineShape(renderer, shape, bounds);
                return true;
            case "arc":
                DrawShaderArcShape(renderer, shape, bounds);
                return true;
            case "pie":
                DrawShaderPieShape(renderer, shape, bounds);
                return true;
            case "sphere":
                DrawShaderEllipse(renderer, CreateCenteredSquareBounds(bounds), shape.SceneParams.Opacity);
                return true;
            case "ellipse":
            case "circle":
                DrawShaderEllipse(renderer, bounds, shape.SceneParams.Opacity);
                return true;
            case "triangle":
                DrawShaderTriangle(renderer, bounds, shape.SceneParams.Opacity);
                return true;
            case "roundrect":
            case "roundrectangle":
                DrawShaderRoundRect(renderer, shape, bounds);
                return true;
            case "cube":
            case "rectangle3d":
            case "rect3d":
            case "box":
            case "cuboid":
                DrawShaderProjectedBoxShape(renderer, shape, bounds, forceCube: subtype == "cube");
                return true;
            case "cylinder":
                DrawShaderCylinderShape(renderer, shape, bounds);
                return true;
            case "cone":
                DrawShaderConeShape(renderer, shape, bounds);
                return true;
            case "teapot":
                DrawShaderTeapotShape(renderer, shape, bounds);
                return true;
            case "model":
                return TryDrawShaderModelShape(renderer, shape, bounds);
            default:
                DrawShaderRectangle(renderer, shape, bounds);
                return true;
        }
    }

    private static void DrawShaderQuad(IntPtr renderer, RectangleF bounds, float opacity)
    {
        SDL.FColor vertexColor = ToSdlFColor(ApplyOpacity(Color.White, opacity));
        float left = bounds.X;
        float top = bounds.Y;
        float right = bounds.Right;
        float bottom = bounds.Bottom;
        SDL.Vertex[] vertices =
        [
            new SDL.Vertex
            {
                Position = new SDL.FPoint { X = left, Y = top },
                Color = vertexColor,
                TexCoord = new SDL.FPoint { X = 0.0f, Y = 0.0f }
            },
            new SDL.Vertex
            {
                Position = new SDL.FPoint { X = right, Y = top },
                Color = vertexColor,
                TexCoord = new SDL.FPoint { X = 1.0f, Y = 0.0f }
            },
            new SDL.Vertex
            {
                Position = new SDL.FPoint { X = right, Y = bottom },
                Color = vertexColor,
                TexCoord = new SDL.FPoint { X = 1.0f, Y = 1.0f }
            },
            new SDL.Vertex
            {
                Position = new SDL.FPoint { X = left, Y = bottom },
                Color = vertexColor,
                TexCoord = new SDL.FPoint { X = 0.0f, Y = 1.0f }
            }
        ];
        int[] indices = [0, 1, 2, 0, 2, 3];
        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SDL.RenderGeometry(renderer, IntPtr.Zero, vertices, vertices.Length, indices, indices.Length);
    }

    private static void DrawShaderRectangle(IntPtr renderer, UIShape shape, RectangleF bounds)
    {
        PointF pivot = shape.RotationCenterSet
            ? shape.RotationCenter
            : new PointF(bounds.X + (bounds.Width / 2.0f), bounds.Y + (bounds.Height / 2.0f));
        PointF[] points =
        [
            RotatePoint(new PointF(bounds.X, bounds.Y), pivot, shape.SceneParams.AngleZ),
            RotatePoint(new PointF(bounds.Right, bounds.Y), pivot, shape.SceneParams.AngleZ),
            RotatePoint(new PointF(bounds.Right, bounds.Bottom), pivot, shape.SceneParams.AngleZ),
            RotatePoint(new PointF(bounds.X, bounds.Bottom), pivot, shape.SceneParams.AngleZ)
        ];
        DrawShaderQuadPoints(renderer, points, bounds, shape.SceneParams.Opacity);
    }

    private static void DrawShaderEllipse(IntPtr renderer, RectangleF bounds, float opacity)
    {
        const int segments = 64;
        float cx = bounds.X + (bounds.Width / 2.0f);
        float cy = bounds.Y + (bounds.Height / 2.0f);
        float rx = Math.Max(1.0f, bounds.Width / 2.0f);
        float ry = Math.Max(1.0f, bounds.Height / 2.0f);
        PointF[] points = new PointF[segments];
        for (int index = 0; index < segments; index++)
        {
            double angle = index * (Math.PI * 2.0d) / segments;
            points[index] = new PointF(
                cx + ((float)Math.Cos(angle) * rx),
                cy + ((float)Math.Sin(angle) * ry));
        }

        DrawShaderClosedFan(renderer, new PointF(cx, cy), points, bounds, opacity);
    }

    private static void DrawShaderRoundRect(IntPtr renderer, UIShape shape, RectangleF bounds)
    {
        PointF[] points = CreateRoundRectPathPoints(bounds, ResolveRoundRectRadius(shape, bounds));
        if (Math.Abs(shape.SceneParams.AngleZ) > 0.01f || shape.RotationCenterSet)
        {
            PointF pivot = shape.RotationCenterSet
                ? shape.RotationCenter
                : new PointF(bounds.X + (bounds.Width / 2.0f), bounds.Y + (bounds.Height / 2.0f));
            for (int index = 0; index < points.Length; index++)
            {
                points[index] = RotatePoint(points[index], pivot, shape.SceneParams.AngleZ);
            }
        }

        DrawShaderClosedFan(
            renderer,
            new PointF(bounds.X + (bounds.Width / 2.0f), bounds.Y + (bounds.Height / 2.0f)),
            points,
            bounds,
            shape.SceneParams.Opacity);
    }

    private static void DrawShaderLineShape(IntPtr renderer, UIShape shape, RectangleF bounds)
    {
        float centerX = bounds.X + (bounds.Width / 2.0f);
        float centerY = bounds.Y + (bounds.Height / 2.0f);
        PointF start = RotatePoint(new PointF(bounds.X, centerY), centerX, centerY, shape.SceneParams.AngleZ);
        PointF end = RotatePoint(new PointF(bounds.Right, centerY), centerX, centerY, shape.SceneParams.AngleZ);
        DrawShaderThickLine(renderer, start, end, bounds, shape.SceneParams.Opacity, shape.StrokeWidth);
    }

    private static void DrawShaderArcShape(IntPtr renderer, UIShape shape, RectangleF bounds)
    {
        PointF[] points = CreateArcPoints(bounds, shape.StartAngle, shape.SweepAngle, shape.SceneParams.AngleZ);
        for (int index = 0; index < points.Length - 1; index++)
        {
            DrawShaderThickLine(renderer, points[index], points[index + 1], bounds, shape.SceneParams.Opacity, shape.StrokeWidth);
        }
    }

    private static void DrawShaderPieShape(IntPtr renderer, UIShape shape, RectangleF bounds)
    {
        PointF[] arcPoints = CreateArcPoints(bounds, shape.StartAngle, shape.SweepAngle, shape.SceneParams.AngleZ);
        if (arcPoints.Length < 2)
        {
            return;
        }

        float centerX = bounds.X + (bounds.Width / 2.0f);
        float centerY = bounds.Y + (bounds.Height / 2.0f);
        PointF center = RotatePoint(new PointF(centerX, centerY), centerX, centerY, shape.SceneParams.AngleZ);
        DrawShaderOpenFan(renderer, center, arcPoints, bounds, shape.SceneParams.Opacity);
    }

    private static void DrawShaderProjectedBoxShape(IntPtr renderer, UIShape shape, RectangleF bounds, bool forceCube)
    {
        KHSceneParams resolvedParams = ResolveBoxSceneParams(shape.SceneParams, bounds);
        CubeVertex[] projectedVertices = BuildProjectedBoxVertices(resolvedParams, forceCube);
        CubeFace[] faces =
        [
            CreateCubeFace(projectedVertices, 0, 1, 3, 2, Color.White),
            CreateCubeFace(projectedVertices, 4, 5, 7, 6, Color.White),
            CreateCubeFace(projectedVertices, 0, 1, 5, 4, Color.White),
            CreateCubeFace(projectedVertices, 2, 3, 7, 6, Color.White),
            CreateCubeFace(projectedVertices, 0, 2, 6, 4, Color.White),
            CreateCubeFace(projectedVertices, 1, 3, 7, 5, Color.White)
        ];
        Array.Sort(faces, static (left, right) => right.AverageDepth.CompareTo(left.AverageDepth));
        foreach (CubeFace face in faces)
        {
            DrawShaderQuadPoints(renderer, face.ProjectedPoints, bounds, shape.SceneParams.Opacity);
        }
    }

    private static void DrawShaderCylinderShape(IntPtr renderer, UIShape shape, RectangleF bounds)
    {
        DrawProjectedCylinderShape(renderer, shape, bounds, Color.White);
    }

    private static void DrawShaderConeShape(IntPtr renderer, UIShape shape, RectangleF bounds)
    {
        PlanarConeGeometry geometry = BuildPlanarConeGeometry(bounds, shape.SceneParams.AngleZ);
        DrawShaderTrianglePoints(renderer, geometry.Apex, geometry.RightBase, geometry.LeftBase, bounds, shape.SceneParams.Opacity);
        DrawShaderClosedFan(renderer, GetAveragePoint(geometry.BaseRing), geometry.BaseRing, bounds, shape.SceneParams.Opacity);
    }

    private static void DrawShaderTeapotShape(IntPtr renderer, UIShape shape, RectangleF bounds)
    {
        RectangleF teapotBounds = new RectangleF(
            (int)MathF.Round(bounds.X),
            (int)MathF.Round(bounds.Y),
            Math.Max(1, (int)MathF.Round(bounds.Width)),
            Math.Max(1, (int)MathF.Round(bounds.Height)));
        if (!TeapotMeshBuilder.TryBuildProjectedTeapotMesh(
                teapotBounds,
                grid: 10,
                cameraDistance: 12.0f,
                fillRatio: 0.92f,
                out List<TeapotMeshBuilder.TeapotRenderedTriangle> triangles,
                out _,
                angleXDegrees: shape.SceneParams.AngleX,
                angleYDegrees: shape.SceneParams.AngleY,
                angleZDegrees: shape.SceneParams.AngleZ,
                includeWireSegments: false))
        {
            DrawShaderRectangle(renderer, shape, bounds);
            return;
        }

        // One batched draw per teapot, as in DrawTeapotShape; each triangle used to be its own draw command.
        triangles.Sort(static (left, right) => right.AverageDepth.CompareTo(left.AverageDepth));
        SDL.FColor vertexColor = ToSdlFColor(ApplyOpacity(Color.White, shape.SceneParams.Opacity));
        DrawTeapotTriangleBatch(renderer, triangles, _ => vertexColor, bounds);
    }

    private bool TryDrawShaderModelShape(IntPtr renderer, UIShape shape, RectangleF bounds)
    {
        if (!TryLoadShapeModel(shape, out _, out ModelMesh mesh, out bool modelPending))
        {
            // Still being found or decoded on another thread: draw nothing for now.
            return modelPending;
        }

        if (!ModelProjection.TryProject(
                mesh,
                shape.SceneParams,
                shape.AspectConstraint,
                bounds,
                minimumCameraDistance: 900.0f,
                centerZScale: 0.25f,
                out ProjectedModelGeometry geometry))
        {
            return false;
        }

        ProjectedModelTriangle[] sortedTriangles = (ProjectedModelTriangle[])geometry.Triangles.Clone();
        Array.Sort(sortedTriangles, CompareProjectedModelTrianglesForPaint);
        foreach (ProjectedModelTriangle triangle in sortedTriangles)
        {
            DrawShaderTrianglePoints(
                renderer,
                geometry.ScreenPoints[triangle.A],
                geometry.ScreenPoints[triangle.B],
                geometry.ScreenPoints[triangle.C],
                bounds,
                shape.SceneParams.Opacity);
        }

        return true;
    }

    private static void DrawShaderThickLine(
        IntPtr renderer,
        PointF start,
        PointF end,
        RectangleF bounds,
        float opacity,
        float strokeWidth)
    {
        float dx = end.X - start.X;
        float dy = end.Y - start.Y;
        float length = MathF.Sqrt((dx * dx) + (dy * dy));
        if (length <= 0.001f)
        {
            return;
        }

        float halfWidth = MathF.Max(0.5f, strokeWidth / 2.0f);
        float normalX = -dy / length;
        float normalY = dx / length;
        PointF[] points =
        [
            new(start.X + (normalX * halfWidth), start.Y + (normalY * halfWidth)),
            new(end.X + (normalX * halfWidth), end.Y + (normalY * halfWidth)),
            new(end.X - (normalX * halfWidth), end.Y - (normalY * halfWidth)),
            new(start.X - (normalX * halfWidth), start.Y - (normalY * halfWidth))
        ];
        DrawShaderQuadPoints(renderer, points, bounds, opacity);
    }

    private static void DrawShaderClosedFan(
        IntPtr renderer,
        PointF center,
        PointF[] points,
        RectangleF bounds,
        float opacity)
    {
        if (points.Length < 3)
        {
            return;
        }

        SDL.FColor vertexColor = ToSdlFColor(ApplyOpacity(Color.White, opacity));
        SDL.Vertex[] vertices = new SDL.Vertex[points.Length + 1];
        vertices[0] = CreateShaderVertex(center, bounds, vertexColor);
        for (int index = 0; index < points.Length; index++)
        {
            vertices[index + 1] = CreateShaderVertex(points[index], bounds, vertexColor);
        }

        int[] indices = new int[points.Length * 3];
        int cursor = 0;
        for (int index = 0; index < points.Length; index++)
        {
            indices[cursor++] = 0;
            indices[cursor++] = index + 1;
            indices[cursor++] = ((index + 1) % points.Length) + 1;
        }

        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SDL.RenderGeometry(renderer, IntPtr.Zero, vertices, vertices.Length, indices, indices.Length);
    }

    private static void DrawShaderOpenFan(
        IntPtr renderer,
        PointF center,
        PointF[] points,
        RectangleF bounds,
        float opacity)
    {
        if (points.Length < 2)
        {
            return;
        }

        SDL.FColor vertexColor = ToSdlFColor(ApplyOpacity(Color.White, opacity));
        SDL.Vertex[] vertices = new SDL.Vertex[points.Length + 1];
        vertices[0] = CreateShaderVertex(center, bounds, vertexColor);
        for (int index = 0; index < points.Length; index++)
        {
            vertices[index + 1] = CreateShaderVertex(points[index], bounds, vertexColor);
        }

        int[] indices = new int[(points.Length - 1) * 3];
        int cursor = 0;
        for (int index = 0; index < points.Length - 1; index++)
        {
            indices[cursor++] = 0;
            indices[cursor++] = index + 1;
            indices[cursor++] = index + 2;
        }

        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SDL.RenderGeometry(renderer, IntPtr.Zero, vertices, vertices.Length, indices, indices.Length);
    }

    private static void DrawShaderQuadPoints(IntPtr renderer, PointF[] points, RectangleF bounds, float opacity)
    {
        if (points.Length < 4)
        {
            return;
        }

        SDL.FColor vertexColor = ToSdlFColor(ApplyOpacity(Color.White, opacity));
        SDL.Vertex[] vertices =
        [
            CreateShaderVertex(points[0], bounds, vertexColor),
            CreateShaderVertex(points[1], bounds, vertexColor),
            CreateShaderVertex(points[2], bounds, vertexColor),
            CreateShaderVertex(points[3], bounds, vertexColor)
        ];
        int[] indices = [0, 1, 2, 0, 2, 3];
        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SDL.RenderGeometry(renderer, IntPtr.Zero, vertices, vertices.Length, indices, indices.Length);
    }

    private static void DrawShaderTrianglePoints(
        IntPtr renderer,
        PointF a,
        PointF b,
        PointF c,
        RectangleF bounds,
        float opacity)
    {
        SDL.FColor vertexColor = ToSdlFColor(ApplyOpacity(Color.White, opacity));
        SDL.Vertex[] vertices =
        [
            CreateShaderVertex(a, bounds, vertexColor),
            CreateShaderVertex(b, bounds, vertexColor),
            CreateShaderVertex(c, bounds, vertexColor)
        ];
        int[] indices = [0, 1, 2];
        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SDL.RenderGeometry(renderer, IntPtr.Zero, vertices, vertices.Length, indices, indices.Length);
    }

    private static void DrawShaderTriangle(IntPtr renderer, RectangleF bounds, float opacity)
    {
        SDL.FPoint[] points = CreateTrianglePoints(bounds);
        SDL.FColor vertexColor = ToSdlFColor(ApplyOpacity(Color.White, opacity));
        float left = bounds.X;
        float top = bounds.Y;
        float width = Math.Max(1.0f, bounds.Width);
        float height = Math.Max(1.0f, bounds.Height);
        SDL.Vertex[] vertices =
        [
            CreateShaderVertex(points[0], left, top, width, height, vertexColor),
            CreateShaderVertex(points[1], left, top, width, height, vertexColor),
            CreateShaderVertex(points[2], left, top, width, height, vertexColor)
        ];
        int[] indices = [0, 1, 2];
        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SDL.RenderGeometry(renderer, IntPtr.Zero, vertices, vertices.Length, indices, indices.Length);
    }

    private static void DrawSolidTriangle(IntPtr renderer, SDL.FPoint[] points, Color color, float opacity)
    {
        if (points.Length < 3)
        {
            return;
        }

        SDL.FColor vertexColor = ToSdlFColor(ApplyOpacity(color, opacity));
        SDL.Vertex[] vertices =
        [
            new SDL.Vertex
            {
                Position = points[0],
                Color = vertexColor,
                TexCoord = new SDL.FPoint()
            },
            new SDL.Vertex
            {
                Position = points[1],
                Color = vertexColor,
                TexCoord = new SDL.FPoint()
            },
            new SDL.Vertex
            {
                Position = points[2],
                Color = vertexColor,
                TexCoord = new SDL.FPoint()
            }
        ];
        int[] indices = [0, 1, 2];
        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SDL.RenderGeometry(renderer, IntPtr.Zero, vertices, vertices.Length, indices, indices.Length);
    }

    private static SDL.Vertex CreateShaderVertex(
        SDL.FPoint point,
        float left,
        float top,
        float width,
        float height,
        SDL.FColor color)
    {
        return new SDL.Vertex
        {
            Position = point,
            Color = color,
            TexCoord = new SDL.FPoint
            {
                X = Math.Clamp((point.X - left) / width, 0.0f, 1.0f),
                Y = Math.Clamp((point.Y - top) / height, 0.0f, 1.0f)
            }
        };
    }

    private static SDL.Vertex CreateShaderVertex(PointF point, RectangleF bounds, SDL.FColor color)
        => CreateShaderVertex(
            new SDL.FPoint { X = point.X, Y = point.Y },
            bounds.X,
            bounds.Y,
            Math.Max(1.0f, bounds.Width),
            Math.Max(1.0f, bounds.Height),
            color);

    private bool TryDrawShapeTexture(IntPtr renderer, UIShape shape, RectangleF bounds)
    {
        string? resolvedPath = ResolveAssetPath(
            shape.TextureAsset.ResolvedFileName,
            shape.TextureAsset.FixedFileName,
            shape.FixedFileName);
        if (string.IsNullOrWhiteSpace(resolvedPath) && _assetResolutionContext is not null)
        {
            resolvedPath = ResolveAssetPath(
                shape.ResolveTextureAssetPath(_assetResolutionContext),
                shape.TextureAsset.FixedFileName,
                shape.FixedFileName);
        }

        return TryDrawMoviePath(
            renderer,
            resolvedPath,
            bounds,
            shape.SceneParams,
            shape.RotationCenterSet,
            shape.RotationCenter,
            shape.AspectConstraint,
            shape.BlendMode,
            shape.PixelAlphaPosition,
            keyAlphaColor: ResolveLegacyColorKey(shape));
    }

    private bool TryDrawMoviePath(
        IntPtr renderer,
        string? resolvedPath,
        RectangleF bounds,
        KHSceneParams sceneParams,
        bool rotationCenterSet,
        PointF rotationCenter,
        UiAspectConstraint aspectConstraint,
        UiBlendMode blendMode,
        int pixelAlphaPosition,
        double scrollPositionX = 0.0d,
        double scrollPositionY = 0.0d,
        Color? keyAlphaColor = null)
    {
        if (string.IsNullOrWhiteSpace(resolvedPath))
        {
            return false;
        }

        string extension = Path.GetExtension(resolvedPath);
        if (string.IsNullOrWhiteSpace(extension))
        {
            return false;
        }

        if (IsKnownMovieExtension(extension))
        {
            if (TryGetMovieTexture(renderer, resolvedPath, out TextureEntry? movieTexture) && movieTexture is not null)
            {
                PixelRect drawBounds = CalculateImageBounds(
                    RoundRect(bounds),
                    new PixelSize(movieTexture.Width, movieTexture.Height),
                    aspectConstraint);
                DrawTexture(renderer, movieTexture.Texture, drawBounds, sceneParams, rotationCenterSet, rotationCenter, blendMode);
                return true;
            }

            if (!IsKnownImageExtension(extension))
            {
                return false;
            }
        }

        if (IsKnownImageExtension(extension) &&
            TryGetImageTexture(renderer, resolvedPath, blendMode, pixelAlphaPosition, keyAlphaColor, out TextureEntry? imageTexture) &&
            imageTexture is not null)
        {
            PixelRect drawBounds = CalculateImageBounds(
                RoundRect(bounds),
                new PixelSize(imageTexture.Width, imageTexture.Height),
                aspectConstraint);
            bool scrolls = Math.Abs(scrollPositionX) > 0.01d || Math.Abs(scrollPositionY) > 0.01d;
            bool canTile = !rotationCenterSet
                && Math.Abs(sceneParams.AngleZ) <= 0.01f
                && !ShouldFlipHorizontally(sceneParams.AngleY);
            if (scrolls && canTile)
            {
                DrawScrollingTexture(renderer, imageTexture.Texture, drawBounds, sceneParams, blendMode, scrollPositionX, scrollPositionY);
            }
            else
            {
                DrawTexture(renderer, imageTexture.Texture, drawBounds, sceneParams, rotationCenterSet, rotationCenter, blendMode);
            }

            return true;
        }

        return false;
    }

    private void DrawGridObject(IntPtr renderer, UIGrid grid)
    {
        UIGridCell? selectedCell = grid.GetSelectedCell();
        if (selectedCell is not null && grid.Frame is not null && grid.Frame.Visible)
        {
            RectangleF frameBounds = selectedCell.Rect;
            frameBounds = InflateRect(frameBounds, grid.BoundaryX, grid.BoundaryY);
            UIShape frame = grid.Frame;
            RectangleF originalBounds = frame.Rect;
            KHSceneParams originalParams = frame.SceneParams.Clone();
            try
            {
                frame.Rect = frameBounds;
                KHSceneParams baseParams = grid.SceneParams;
                frame.SceneParams = new KHSceneParams
                {
                    CenterX = frameBounds.X + (frameBounds.Width / 2.0f),
                    CenterY = frameBounds.Y + (frameBounds.Height / 2.0f),
                    CenterZ = baseParams.CenterZ,
                    SizeX = frameBounds.Width,
                    SizeY = frameBounds.Height,
                    SizeZ = baseParams.SizeZ,
                    AngleX = baseParams.AngleX,
                    AngleY = baseParams.AngleY,
                    AngleZ = baseParams.AngleZ,
                    Opacity = baseParams.Opacity
                };
                DrawShapeObject(renderer, frame);
            }
            finally
            {
                frame.Rect = originalBounds;
                frame.SceneParams = originalParams;
            }
        }

        foreach (UIGridCell cell in grid.Cells)
        {
            if (!cell.Content.Visible)
            {
                continue;
            }

            DrawObject(renderer, cell.Content);
        }
    }

    private void DrawGameListObject(IntPtr renderer, UIGameList list)
    {
        PixelRect bounds = RoundRect(list.Rect);
        if (list.PanelColor.A > 0)
        {
            FillRect(renderer, bounds, list.PanelColor, 1.0f);
            DrawRectOutline(renderer, bounds, Color.FromArgb(70, list.AccentColor), 1.0f);
        }

        if (!string.IsNullOrWhiteSpace(list.Title))
        {
            DrawDebugText(renderer, bounds.X + 16f, bounds.Y + 12f, list.Title);
        }

        FrontendSnapshot? snapshot = _snapshot;
        EventCode activeAnimationEventCode = snapshot?.ActiveAnimationEventCode ?? EventCode.Unknown;
        long activeAnimationStartedTicks = snapshot?.ActiveAnimationStartedTicks ?? 0L;
        long frameTicks = snapshot?.FrameTicks ?? 0L;
        IReadOnlyList<UIGameListLayoutItem> layoutItems = list.BuildLayoutItems(
            list.Rect,
            activeAnimationEventCode,
            activeAnimationStartedTicks,
            frameTicks);
        List<RectangleF>? debugItemBounds = _debugSkin > 0 ? [] : null;

        foreach (UIGameListLayoutItem layoutItem in layoutItems)
        {
            UIText textObject = layoutItem.CreateTextObject();
            float fontScale = Math.Clamp(layoutItem.FontScale, 0.01f, 4.0f);
            bool hasImageBackedText = textObject.UseImageIfAvailable &&
                !string.IsNullOrWhiteSpace(textObject.ResolvedImagePath);
            RectangleF drawBounds = layoutItem.Rect;
            float contentScale = layoutItem.Scale * fontScale;
            debugItemBounds?.Add(drawBounds);
            textObject.Rect = drawBounds;
            textObject.SceneParams.CenterX = drawBounds.X + (drawBounds.Width / 2.0f);
            textObject.SceneParams.CenterY = drawBounds.Y + (drawBounds.Height / 2.0f);
            textObject.SceneParams.SizeX = drawBounds.Width * contentScale;
            textObject.SceneParams.SizeY = drawBounds.Height * contentScale;
            textObject.SceneParams.CenterZ = layoutItem.CenterZ;
            textObject.SceneParams.AngleX = layoutItem.AngleXDegrees;
            textObject.SceneParams.AngleY = layoutItem.AngleYDegrees;
            textObject.SceneParams.AngleZ = layoutItem.AngleZDegrees;
            textObject.SceneParams.Opacity = layoutItem.Opacity;
            textObject.RotationCenter = list.RotationCenter;
            textObject.RotationCenterSet = list.RotationCenterSet && !layoutItem.RotateAroundItemCenter;

            // An image list that opts out of the text fallback shows only images: a missing (or unloadable)
            // image leaves its slot empty instead of drawing the game's name there.
            if (list.UseImageIfAvailable && !list.ShowTextWhenImageMissing)
            {
                if (hasImageBackedText)
                {
                    _ = layoutItem.DrawOnCylinderSurface
                        ? TryDrawCurvedGameListImage(renderer, list, layoutItem, textObject)
                        : TryDrawTextImage(renderer, textObject);
                }

                continue;
            }

            bool drawConfiguredBackground = layoutItem.DrawBackground;
            bool drawDebugSelectedBackdrop = (_debugScene > 1 || _debugScreen > 1) && layoutItem.IsSelected;
            if (!hasImageBackedText && (drawConfiguredBackground || drawDebugSelectedBackdrop))
            {
                Color fillColor = drawConfiguredBackground
                    ? ApplyOpacity(layoutItem.BackgroundColor, layoutItem.Opacity)
                    : ApplyOpacity(Color.FromArgb(40, list.AccentColor), layoutItem.Opacity);
                FillRect(renderer, drawBounds, fillColor, 1.0f);
                if (drawDebugSelectedBackdrop)
                {
                    RectangleF accentRect = new RectangleF(
                        drawBounds.X,
                        drawBounds.Bottom - 2.0f,
                        drawBounds.Width,
                        2.0f);
                    FillRect(renderer, accentRect, ApplyOpacity(list.HighlightColor, layoutItem.Opacity), 1.0f);
                }
            }

            bool drewCurvedContent = layoutItem.DrawOnCylinderSurface &&
                (hasImageBackedText
                    ? TryDrawCurvedGameListImage(renderer, list, layoutItem, textObject)
                    : TryDrawCurvedGameListText(renderer, list, layoutItem, textObject));
            if (!drewCurvedContent)
            {
                DrawTextObject(renderer, textObject);
            }
        }

        if (debugItemBounds is not null)
        {
            foreach (RectangleF itemBounds in debugItemBounds)
            {
                DrawStrokedRectOutline(renderer, itemBounds, Color.FromArgb(230, 255, 255, 255), 1.0f, 2.0f);
            }
        }

        if (_debugSkin > 0)
        {
            DrawStrokedRectOutline(renderer, list.Rect, Color.FromArgb(255, 255, 0, 0), 1.0f, 3.0f);
        }
    }

    private void DrawMultilineObject(IntPtr renderer, UIMultiline multiline)
    {
        long frameTicks = _snapshot?.FrameTicks ?? Environment.TickCount64;
        string appRoot = _assetResolutionContext?.AppRoot ?? Directory.GetCurrentDirectory();
        MultilineDisplayContent content = multiline.GetDisplayContent(frameTicks, appRoot);
        _fontRenderer.DrawMultiline(renderer, multiline, content);
    }

    private void DrawTextObject(IntPtr renderer, UIText text)
    {
        if (text.UseImageIfAvailable && TryDrawTextImage(renderer, text))
        {
            return;
        }

        if (TryDrawShaderText(renderer, text))
        {
            return;
        }

        _fontRenderer.DrawText(renderer, text);
    }

    // The text's own shader is active only while its glyphs are drawn, the same scoping shapes get in
    // TryDrawProceduralShaderShape.
    private bool TryDrawShaderText(IntPtr renderer, UIText text)
    {
        if (_applyShaderEffect is null ||
            _clearShaderEffect is null ||
            text.Rect.Width <= 0.0f ||
            text.Rect.Height <= 0.0f ||
            !GpuShaderEffectSupport.TryNormalizeSupportedName(text.ShaderName, out string shaderName) ||
            string.Equals(shaderName, _activeShaderName, StringComparison.OrdinalIgnoreCase) ||
            !_applyShaderEffect(renderer, shaderName, text.Rect))
        {
            return false;
        }

        try
        {
            _fontRenderer.DrawText(renderer, text);
            return true;
        }
        finally
        {
            _clearShaderEffect(renderer);
            SDL.SetGPURenderState(renderer, IntPtr.Zero);
        }
    }

    private bool TryDrawTextImage(IntPtr renderer, UIText text)
    {
        string? textImagePath = ResolveAssetPath(text.ResolvedImagePath);
        if (!TryGetImageTexture(
                renderer,
                textImagePath,
                text.BlendMode,
                text.PixelAlphaPosition,
                ResolveLegacyColorKey(text),
                out TextureEntry? entry) ||
            entry is null)
        {
            return false;
        }

        PixelRect textBounds = RoundRect(text.Rect);
        PixelRect targetBounds = RoundRect(ApplySceneSize(textBounds, text.SceneParams));
        PixelRect drawBounds = CalculateImageBounds(
            targetBounds,
            new PixelSize(entry.Width, entry.Height),
            text.AspectConstraint);
        DrawTexture(
            renderer,
            entry.Texture,
            drawBounds,
            text.SceneParams,
            text.RotationCenterSet,
            text.RotationCenter,
            text.BlendMode);
        return true;
    }

    private bool TryDrawCurvedGameListImage(
        IntPtr renderer,
        UIGameList list,
        UIGameListLayoutItem layoutItem,
        UIText text)
    {
        string? textImagePath = ResolveAssetPath(text.ResolvedImagePath);
        if (!TryGetImageTexture(
                renderer,
                textImagePath,
                text.BlendMode,
                text.PixelAlphaPosition,
                ResolveLegacyColorKey(text),
                out TextureEntry? entry) ||
            entry is null)
        {
            return false;
        }

        const int subdivisions = 6;
        float inset = Math.Max(0.0f, list.CylinderSurfaceInset);
        float radiusY = Math.Max(1.0f, (list.Rect.Height / 2.0f) - inset);
        float radiusZ = Math.Max(
            1.0f,
            ((list.CylinderDepthDiameter > 0.0f ? list.CylinderDepthDiameter : list.Rect.Height) / 2.0f) - inset);
        float halfWidth = list.Rect.Width / 2.0f;
        float halfAngularSpan = layoutItem.CylinderAngularSpanDegrees / 2.0f;
        float largestDimension = Math.Max(list.Rect.Width, Math.Max(radiusY * 2.0f, radiusZ * 2.0f));
        float cameraDistance = Math.Max(900.0f, largestDimension * 1.8f);
        float cylinderCenterDepth = list.RotationCenterSet ? list.RotationCenterZ : list.SceneParams.CenterZ;
        float worldDistance = cameraDistance + (cylinderCenterDepth * 0.25f);
        KHSceneParams projectionParams = new KHSceneParams
        {
            CenterX = list.Rect.X + (list.Rect.Width / 2.0f),
            CenterY = list.Rect.Y + (list.Rect.Height / 2.0f),
            CenterZ = cylinderCenterDepth,
            AngleX = list.SceneParams.AngleX,
            AngleY = list.SceneParams.AngleY,
            AngleZ = list.SceneParams.AngleZ
        };
        double parentAngleX = DegreesToRadians(projectionParams.AngleX);
        double parentAngleY = DegreesToRadians(projectionParams.AngleY);
        double parentAngleZ = DegreesToRadians(projectionParams.AngleZ);
        SDL.FColor vertexColor = ToSdlFColor(ApplyOpacity(Color.White, layoutItem.Opacity));
        SDL.Vertex[] vertices = new SDL.Vertex[(subdivisions + 1) * 2];
        int[] indices = new int[subdivisions * 6];

        SDL.SetTextureBlendMode(entry.Texture, ToSdlBlendMode(text.BlendMode));
        SDL.SetTextureAlphaMod(entry.Texture, 255);
        SDL.SetTextureScaleMode(entry.Texture, SDL.ScaleMode.Linear);
        for (int index = 0; index <= subdivisions; index++)
        {
            float progress = index / (float)subdivisions;
            float angleDegrees = layoutItem.CylinderSurfaceAngleDegrees +
                (-halfAngularSpan + ((halfAngularSpan * 2.0f) * progress));
            double angleRadians = DegreesToRadians(angleDegrees);
            float y = (float)Math.Sin(angleRadians) * radiusY;
            float z = -(float)Math.Cos(angleRadians) * radiusZ;
            ProjectedCylinderVertex left = ProjectCylinderVertex(
                -halfWidth,
                y,
                z,
                0.0f,
                progress,
                projectionParams,
                parentAngleX,
                parentAngleY,
                parentAngleZ,
                cameraDistance,
                worldDistance);
            ProjectedCylinderVertex right = ProjectCylinderVertex(
                halfWidth,
                y,
                z,
                1.0f,
                progress,
                projectionParams,
                parentAngleX,
                parentAngleY,
                parentAngleZ,
                cameraDistance,
                worldDistance);
            vertices[index * 2] = new SDL.Vertex
            {
                Position = new SDL.FPoint { X = left.ProjectedPoint.X, Y = left.ProjectedPoint.Y },
                Color = vertexColor,
                TexCoord = new SDL.FPoint { X = 0.0f, Y = progress }
            };
            vertices[(index * 2) + 1] = new SDL.Vertex
            {
                Position = new SDL.FPoint { X = right.ProjectedPoint.X, Y = right.ProjectedPoint.Y },
                Color = vertexColor,
                TexCoord = new SDL.FPoint { X = 1.0f, Y = progress }
            };
        }

        for (int index = 0; index < subdivisions; index++)
        {
            int first = index * 2;
            int output = index * 6;
            indices[output] = first;
            indices[output + 1] = first + 1;
            indices[output + 2] = first + 3;
            indices[output + 3] = first;
            indices[output + 4] = first + 3;
            indices[output + 5] = first + 2;
        }

        SDL.RenderGeometry(renderer, entry.Texture, vertices, vertices.Length, indices, indices.Length);
        return true;
    }

    private bool TryDrawCurvedGameListText(
        IntPtr renderer,
        UIGameList list,
        UIGameListLayoutItem layoutItem,
        UIText text)
    {
        float inset = Math.Max(0.0f, list.CylinderSurfaceInset);
        float radiusY = Math.Max(1.0f, (list.Rect.Height / 2.0f) - inset);
        float radiusZ = Math.Max(
            1.0f,
            ((list.CylinderDepthDiameter > 0.0f ? list.CylinderDepthDiameter : list.Rect.Height) / 2.0f) - inset);
        float largestDimension = Math.Max(list.Rect.Width, Math.Max(radiusY * 2.0f, radiusZ * 2.0f));
        float cameraDistance = Math.Max(900.0f, largestDimension * 1.8f);
        float cylinderCenterDepth = list.RotationCenterSet ? list.RotationCenterZ : list.SceneParams.CenterZ;
        float worldDistance = cameraDistance + (cylinderCenterDepth * 0.25f);
        KHSceneParams projectionParams = new KHSceneParams
        {
            CenterX = list.Rect.X + (list.Rect.Width / 2.0f),
            CenterY = list.Rect.Y + (list.Rect.Height / 2.0f),
            CenterZ = cylinderCenterDepth,
            AngleX = list.SceneParams.AngleX,
            AngleY = list.SceneParams.AngleY,
            AngleZ = list.SceneParams.AngleZ
        };
        double parentAngleX = DegreesToRadians(projectionParams.AngleX);
        double parentAngleY = DegreesToRadians(projectionParams.AngleY);
        double parentAngleZ = DegreesToRadians(projectionParams.AngleZ);
        float itemCenterX = layoutItem.Rect.X + (layoutItem.Rect.Width / 2.0f);
        float itemHeight = Math.Max(1.0f, layoutItem.Rect.Height);
        float halfAngularSpan = layoutItem.CylinderAngularSpanDegrees / 2.0f;

        PointF ProjectTextPoint(PointF point)
        {
            float progress = Math.Clamp((point.Y - layoutItem.Rect.Y) / itemHeight, 0.0f, 1.0f);
            float angleDegrees = layoutItem.CylinderSurfaceAngleDegrees +
                (-halfAngularSpan + ((halfAngularSpan * 2.0f) * progress));
            double angleRadians = DegreesToRadians(angleDegrees);
            ProjectedCylinderVertex projected = ProjectCylinderVertex(
                point.X - itemCenterX,
                (float)Math.Sin(angleRadians) * radiusY,
                -(float)Math.Cos(angleRadians) * radiusZ,
                0.0f,
                progress,
                projectionParams,
                parentAngleX,
                parentAngleY,
                parentAngleZ,
                cameraDistance,
                worldDistance);
            return projected.ProjectedPoint;
        }

        return _fontRenderer.DrawProjectedText(renderer, text, ProjectTextPoint);
    }

    private void DrawPanelObject(IntPtr renderer, UIPanel panel)
    {
        FillRect(renderer, panel.Rect, panel.BackgroundColor, 1.0f);
        DrawRectOutline(renderer, panel.Rect, panel.BorderColor, 1.0f);
    }

    private void DrawWindowObject(IntPtr renderer, UIWindow window)
    {
        RectangleF bounds = window.Rect;
        FillRect(renderer, bounds, window.BackgroundColor, 1.0f);
        RectangleF titleBounds = new RectangleF(bounds.X, bounds.Y, bounds.Width, Math.Min(34.0f, bounds.Height));
        FillRect(renderer, titleBounds, window.TitleBarColor, 1.0f);
        DrawRectOutline(renderer, bounds, Color.FromArgb(210, 230, 230, 230), 1.0f);
        _fontRenderer.DrawLabel(
            renderer,
            window.Title,
            new RectangleF(bounds.X + 12f, bounds.Y + 6f, Math.Max(4f, bounds.Width - 24f), Math.Max(4f, titleBounds.Height - 8f)),
            "Segoe UI",
            12f,
            TextStyle.Bold,
            italic: false,
            underline: false,
            TextAlignment.Left,
            window.TitleColor);
    }

    private void DrawButtonObject(IntPtr renderer, UIButton button)
    {
        RectangleF bounds = button.Rect;
        FillRect(renderer, bounds, button.Pressed ? button.PressedBackgroundColor : button.BackgroundColor, 1.0f);
        if (button.BorderColor.A > 0)
        {
            DrawStrokedRectOutline(renderer, bounds, button.BorderColor, 1.0f, 2.0f);
        }

        _fontRenderer.DrawLabel(
            renderer,
            button.Text,
            new RectangleF(bounds.X + 8f, bounds.Y + 2f, Math.Max(4f, bounds.Width - 16f), Math.Max(4f, bounds.Height - 4f)),
            button.FontName,
            button.FontSize,
            TextStyle.Bold,
            italic: false,
            underline: false,
            TextAlignment.Center,
            button.ForeColor);
    }

    private void DrawParticleSystemObject(IntPtr renderer, UIParticleSystem particleSystem)
    {
        RectangleF bounds = particleSystem.Rect;
        IReadOnlyList<ParticleSystemMcAllisterParticle> particles = particleSystem.Particles;

        string? particleImagePath = ResolveAssetPath(particleSystem.ResolvedParticleImagePath);
        if (string.IsNullOrWhiteSpace(particleImagePath) && _assetResolutionContext is not null)
        {
            particleImagePath = ResolveAssetPath(
                particleSystem.ResolveParticleImagePath(_assetResolutionContext),
                particleSystem.TextureAsset.FixedFileName,
                particleSystem.FixedFileName);
        }

        bool hasParticleTexture = TryGetImageTexture(
                                      renderer,
                                      particleImagePath,
                                      particleSystem.BlendMode,
                                      particleSystem.PixelAlphaPosition,
                                      ResolveLegacyColorKey(particleSystem),
                                      out TextureEntry? textureEntry) &&
                                  textureEntry is not null;

        foreach (ParticleSystemMcAllisterParticle particle in particles)
        {
            int alpha = Math.Clamp((int)Math.Round(particle.Color.A * particle.Opacity, MidpointRounding.AwayFromZero), 0, 255);
            if (alpha <= 0)
            {
                continue;
            }

            RectangleF particleBounds = new RectangleF(
                particle.Position.X - (particle.Width / 2.0f),
                particle.Position.Y - (particle.Height / 2.0f),
                Math.Max(2.0f, particle.Width),
                Math.Max(2.0f, particle.Height));

            if (hasParticleTexture && textureEntry is not null)
            {
                // Honour the element's aspect constraint, as image elements do. The particle box is square in
                // skin units but not on screen (8192x8192 maps to e.g. 1920x1080), so stretching the texture
                // to fill it flattened round art such as bubbles into ellipses, which the spin then tilted.
                DrawTexture(
                    renderer,
                    textureEntry.Texture,
                    CalculateImageBounds(
                        RoundRect(particleBounds),
                        new PixelSize(textureEntry.Width, textureEntry.Height),
                        particleSystem.AspectConstraint),
                    new KHSceneParams
                    {
                        AngleZ = particle.RotationDegrees,
                        Opacity = alpha / 255.0f
                    },
                    rotationCenterSet: false,
                    rotationCenter: default,
                    UiBlendMode.SourceAlpha);
            }
            else if (TryDrawParticleShaderShape(renderer, particleSystem, particle, particleBounds, alpha / 255.0f))
            {
                continue;
            }
            else
            {
                Color drawColor = Color.FromArgb(alpha, particle.Color);
                DrawUntexturedParticle(renderer, particleSystem, particle, particleBounds, drawColor);
            }
        }

        if (_debugScreen > 1)
        {
            DrawFilledCircle(
                renderer,
                bounds.X + (bounds.Width * 0.5f),
                bounds.Y + (bounds.Height * 0.5f),
                3.0f,
                Color.FromArgb(230, 255, 48, 48),
                1.0f);
        }
    }

    private bool TryDrawParticleShaderShape(
        IntPtr renderer,
        UIParticleSystem particleSystem,
        ParticleSystemMcAllisterParticle particle,
        RectangleF bounds,
        float opacity)
    {
        if (_applyShaderEffect is null ||
            _clearShaderEffect is null ||
            bounds.Width <= 0.0f ||
            bounds.Height <= 0.0f ||
            !TryResolveParticleShaderName(particleSystem, out string shaderName) ||
            string.Equals(shaderName, _activeShaderName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string subtype = UIParticleSystem.NormalizeShapeToken(string.IsNullOrWhiteSpace(particle.ShapeSubtype)
            ? particleSystem.ParticleSubtype
            : particle.ShapeSubtype);
        string textureType = UIParticleSystem.NormalizeTextureStyle(particle.TextureType);
        if (textureType == "wireframe" || !UIParticleSystem.IsKnownShapeSubtype(subtype))
        {
            return false;
        }

        if (!_applyShaderEffect(renderer, shaderName, bounds))
        {
            return false;
        }

        UIShape shape = new UIShape
        {
            Subtype = subtype,
            StrokeWidth = Math.Max(2.0f, Math.Min(bounds.Width, bounds.Height) * 0.10f),
            SceneParams = new KHSceneParams
            {
                CenterX = bounds.X + (bounds.Width / 2.0f),
                CenterY = bounds.Y + (bounds.Height / 2.0f),
                CenterZ = particle.PositionZ,
                SizeX = bounds.Width,
                SizeY = bounds.Height,
                SizeZ = Math.Max(1.0f, particle.Depth),
                AngleX = particle.RotationDegreesX,
                AngleY = particle.RotationDegreesY,
                AngleZ = particle.RotationDegreesZ,
                Opacity = opacity
            },
            AspectConstraint = particleSystem.AspectConstraint
        };

        try
        {
            return DrawShaderShape(renderer, shape, bounds, subtype);
        }
        finally
        {
            _clearShaderEffect(renderer);
            SDL.SetGPURenderState(renderer, IntPtr.Zero);
        }
    }

    private static bool TryResolveParticleShaderName(UIParticleSystem particleSystem, out string shaderName)
    {
        string requestedName = particleSystem.ShaderName;
        if (string.IsNullOrWhiteSpace(requestedName))
        {
            requestedName = particleSystem.TextureContentKind switch
            {
                TextureContentKind.Gradient => "gradient",
                TextureContentKind.Mandelbrot => "mandelbrot",
                _ => string.Empty
            };
        }

        return GpuShaderEffectSupport.TryNormalizeSupportedName(requestedName, out shaderName);
    }

    private static void DrawUntexturedParticle(
        IntPtr renderer,
        UIParticleSystem particleSystem,
        ParticleSystemMcAllisterParticle particle,
        RectangleF bounds,
        Color color)
    {
        string particleType = UIParticleSystem.NormalizeShapeToken(particleSystem.ParticleType);
        string subtype = UIParticleSystem.NormalizeShapeToken(string.IsNullOrWhiteSpace(particle.ShapeSubtype) ? particleSystem.ParticleSubtype : particle.ShapeSubtype);
        string textureType = UIParticleSystem.NormalizeTextureStyle(particle.TextureType);
        if (particleType != "shape" && !UIParticleSystem.IsKnownShapeSubtype(subtype))
        {
            FillRect(renderer, bounds, color, 1.0f);
            return;
        }

        bool wireframe = textureType == "wireframe";
        bool shaded = textureType == "shaded";
        bool gradient = textureType == "gradient";
        Color fillColor = shaded ? ScaleColor(color, 0.86f) : color;
        Color lineColor = shaded || gradient ? LightenColor(color, 0.22f) : color;

        switch (subtype)
        {
            case "circle":
                RectangleF circleBounds = CreateCenteredSquareBounds(bounds);
                if (!wireframe)
                {
                    float radius = Math.Max(1.0f, Math.Min(circleBounds.Width, circleBounds.Height) * 0.5f);
                    DrawFilledCircle(
                        renderer,
                        circleBounds.X + (circleBounds.Width * 0.5f),
                        circleBounds.Y + (circleBounds.Height * 0.5f),
                        radius,
                        gradient ? color : fillColor,
                        1.0f);
                    DrawCircleOutline(
                        renderer,
                        circleBounds.X + (circleBounds.Width * 0.5f),
                        circleBounds.Y + (circleBounds.Height * 0.5f),
                        radius,
                        lineColor,
                        1.0f);
                }
                else
                {
                    float radius = Math.Max(1.0f, Math.Min(circleBounds.Width, circleBounds.Height) * 0.5f);
                    DrawCircleOutline(
                        renderer,
                        circleBounds.X + (circleBounds.Width * 0.5f),
                        circleBounds.Y + (circleBounds.Height * 0.5f),
                        radius,
                        lineColor,
                        1.0f);
                }

                break;
            case "ellipse":
                if (!wireframe)
                {
                    if (gradient)
                    {
                        DrawRotatedEllipse(renderer, bounds, color, lineColor, 1.0f, particle, fill: true);
                    }
                    else
                    {
                        DrawRotatedEllipse(renderer, bounds, fillColor, lineColor, 1.0f, particle, fill: true);
                    }
                }
                else
                {
                    DrawRotatedEllipse(renderer, bounds, fillColor, lineColor, 1.0f, particle, fill: false);
                }
                break;
            case "sphere":
                DrawSphere(renderer, CreateCenteredSquareBounds(bounds), fillColor, lineColor, 1.0f, wireframe);
                break;
            case "triangle":
                PointF[] trianglePoints = TransformParticlePoints(CreateTriangleShapePoints(bounds), bounds, particle);
                if (!wireframe)
                {
                    FillTriangle(
                        renderer,
                        trianglePoints[0],
                        trianglePoints[1],
                        trianglePoints[2],
                        gradient ? LightenColor(fillColor, 0.12f) : fillColor,
                        1.0f);
                }

                DrawClosedPolyline(renderer, trianglePoints, lineColor, 1.0f);
                break;
            case "roundrect":
            case "roundrectangle":
                if (!wireframe)
                {
                    if (gradient)
                    {
                        FillRotatedPolygonFan(renderer, CreateRotatedRoundRectPoints(bounds, particle), ScaleColor(color, 0.78f), 1.0f);
                    }
                    else
                    {
                        FillRotatedPolygonFan(renderer, CreateRotatedRoundRectPoints(bounds, particle), fillColor, 1.0f);
                    }
                }

                DrawClosedPolyline(renderer, CreateRotatedRoundRectPoints(bounds, particle), lineColor, 1.0f);
                break;
            case "cylinder":
                DrawRotatedCylinderShape(renderer, bounds, fillColor, lineColor, 1.0f, wireframe, particle);
                break;
            case "cone":
                DrawRotatedConeShape(renderer, bounds, fillColor, lineColor, 1.0f, wireframe, particle);
                break;
            case "cube":
                DrawParticleBoxShape(renderer, particle, bounds, fillColor, lineColor, 1.0f, wireframe, forceCube: true);
                break;
            case "cuboid":
                DrawParticleBoxShape(renderer, particle, bounds, fillColor, lineColor, 1.0f, wireframe, forceCube: false);
                break;
            case "teapot":
                DrawTeapotShape(
                    renderer,
                    CreateCenteredSquareBounds(bounds),
                    fillColor,
                    lineColor,
                    1.0f,
                    wireframe,
                    particle.RotationDegreesX,
                    particle.RotationDegreesY,
                    particle.RotationDegreesZ);
                break;
            case "rectangle":
            case "rect":
            case "square":
            default:
                if (!wireframe)
                {
                    DrawRotatedRectangle(renderer, bounds, fillColor, lineColor, 1.0f, particle, fill: true);
                    if (gradient)
                    {
                        DrawRotatedRectangle(
                            renderer,
                            new RectangleF(bounds.X, bounds.Y, bounds.Width, bounds.Height * 0.45f),
                            LightenColor(color, 0.2f),
                            lineColor,
                            1.0f,
                            particle,
                            fill: true,
                            bounds);
                    }
                }
                else
                {
                    DrawRotatedRectangle(renderer, bounds, fillColor, lineColor, 1.0f, particle, fill: false);
                }
                break;
        }
    }

    private static void DrawRotatedRectangle(
        IntPtr renderer,
        RectangleF bounds,
        Color fillColor,
        Color lineColor,
        float opacity,
        ParticleSystemMcAllisterParticle particle,
        bool fill,
        RectangleF? rotationBounds = null)
    {
        PointF[] points = TransformParticlePoints(
            [
                new PointF(bounds.X, bounds.Y),
                new PointF(bounds.Right, bounds.Y),
                new PointF(bounds.Right, bounds.Bottom),
                new PointF(bounds.X, bounds.Bottom)
            ],
            rotationBounds ?? bounds,
            particle);
        if (fill)
        {
            FillTriangle(renderer, points[0], points[1], points[2], fillColor, opacity);
            FillTriangle(renderer, points[0], points[2], points[3], fillColor, opacity);
        }

        DrawClosedPolyline(renderer, points, lineColor, opacity);
    }

    private static void DrawRotatedEllipse(
        IntPtr renderer,
        RectangleF bounds,
        Color fillColor,
        Color lineColor,
        float opacity,
        ParticleSystemMcAllisterParticle particle,
        bool fill,
        RectangleF? rotationBounds = null)
    {
        PointF[] points = CreateRotatedEllipsePoints(bounds, rotationBounds ?? bounds, particle);
        if (fill)
        {
            FillRotatedPolygonFan(renderer, points, fillColor, opacity);
        }

        DrawClosedPolyline(renderer, points, lineColor, opacity);
    }

    private static void DrawRotatedCylinderShape(
        IntPtr renderer,
        RectangleF bounds,
        Color fillColor,
        Color lineColor,
        float opacity,
        bool wireframe,
        ParticleSystemMcAllisterParticle particle)
    {
        DrawPlanarCylinderShape(renderer, bounds, fillColor, lineColor, opacity, wireframe, particle.RotationDegreesZ);
    }

    private static void DrawRotatedConeShape(
        IntPtr renderer,
        RectangleF bounds,
        Color fillColor,
        Color lineColor,
        float opacity,
        bool wireframe,
        ParticleSystemMcAllisterParticle particle)
    {
        DrawPlanarConeShape(renderer, bounds, fillColor, lineColor, opacity, wireframe, particle.RotationDegreesZ);
    }

    private static PointF[] CreateTriangleShapePoints(RectangleF bounds)
        =>
        [
            new PointF(bounds.X + (bounds.Width / 2.0f), bounds.Y),
            new PointF(bounds.Right, bounds.Bottom),
            new PointF(bounds.X, bounds.Bottom)
        ];

    private static PointF[] CreateRotatedEllipsePoints(RectangleF bounds, RectangleF rotationBounds, ParticleSystemMcAllisterParticle particle)
    {
        const int segmentCount = 36;
        PointF[] points = new PointF[segmentCount];
        float centerX = bounds.X + (bounds.Width / 2.0f);
        float centerY = bounds.Y + (bounds.Height / 2.0f);
        float radiusX = Math.Max(0.5f, bounds.Width / 2.0f);
        float radiusY = Math.Max(0.5f, bounds.Height / 2.0f);
        for (int index = 0; index < segmentCount; index++)
        {
            float angle = (MathF.Tau * index) / segmentCount;
            points[index] = TransformParticlePoint(
                new PointF(centerX + (MathF.Cos(angle) * radiusX), centerY + (MathF.Sin(angle) * radiusY)),
                rotationBounds,
                particle);
        }

        return points;
    }

    private static PointF[] CreateRotatedEllipsePoints(RectangleF bounds, PointF pivot, float rotationDegrees)
    {
        const int segmentCount = 36;
        PointF[] points = new PointF[segmentCount];
        float centerX = bounds.X + (bounds.Width / 2.0f);
        float centerY = bounds.Y + (bounds.Height / 2.0f);
        float radiusX = Math.Max(0.5f, bounds.Width / 2.0f);
        float radiusY = Math.Max(0.5f, bounds.Height / 2.0f);
        for (int index = 0; index < segmentCount; index++)
        {
            float angle = (MathF.Tau * index) / segmentCount;
            points[index] = RotatePoint(
                new PointF(centerX + (MathF.Cos(angle) * radiusX), centerY + (MathF.Sin(angle) * radiusY)),
                pivot,
                rotationDegrees);
        }

        return points;
    }

    private static PointF GetRectCenter(RectangleF bounds)
        => new PointF(bounds.X + (bounds.Width / 2.0f), bounds.Y + (bounds.Height / 2.0f));

    private static PointF[] CreateRotatedRoundRectPoints(RectangleF bounds, ParticleSystemMcAllisterParticle particle)
    {
        const int cornerSegments = 6;
        float radius = Math.Max(1.0f, Math.Min(bounds.Width, bounds.Height) * 0.12f);
        List<PointF> points = new List<PointF>(cornerSegments * 4);
        AddArc(points, bounds.Right - radius, bounds.Y + radius, radius, -90.0f, 0.0f, cornerSegments);
        AddArc(points, bounds.Right - radius, bounds.Bottom - radius, radius, 0.0f, 90.0f, cornerSegments);
        AddArc(points, bounds.X + radius, bounds.Bottom - radius, radius, 90.0f, 180.0f, cornerSegments);
        AddArc(points, bounds.X + radius, bounds.Y + radius, radius, 180.0f, 270.0f, cornerSegments);
        return TransformParticlePoints(points.ToArray(), bounds, particle);
    }

    private static void AddArc(List<PointF> points, float centerX, float centerY, float radius, float startDegrees, float endDegrees, int segments)
    {
        for (int index = 0; index <= segments; index++)
        {
            float t = index / (float)segments;
            float angle = DegreesToRadiansF(startDegrees + ((endDegrees - startDegrees) * t));
            points.Add(new PointF(centerX + (MathF.Cos(angle) * radius), centerY + (MathF.Sin(angle) * radius)));
        }
    }

    private static void FillRotatedPolygonFan(IntPtr renderer, PointF[] points, Color color, float opacity)
    {
        if (points.Length < 3)
        {
            return;
        }

        PointF center = GetAveragePoint(points);
        for (int index = 0; index < points.Length; index++)
        {
            FillTriangle(renderer, center, points[index], points[(index + 1) % points.Length], color, opacity);
        }
    }

    private static void DrawClosedPolyline(IntPtr renderer, PointF[] points, Color color, float opacity)
    {
        if (points.Length < 2)
        {
            return;
        }

        SDL.FPoint[] polyline = new SDL.FPoint[points.Length + 1];
        for (int index = 0; index < points.Length; index++)
        {
            polyline[index] = new SDL.FPoint { X = points[index].X, Y = points[index].Y };
        }

        polyline[^1] = polyline[0];
        DrawPolyline(renderer, polyline, color, opacity);
    }

    private static void DrawLine(IntPtr renderer, PointF start, PointF end, Color color, float opacity)
    {
        if (!IsFinite(start) || !IsFinite(end))
        {
            return;
        }

        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SetDrawColor(renderer, ApplyOpacity(color, opacity));
        RenderClippedLine(renderer, start.X, start.Y, end.X, end.Y);
    }

    private static PointF[] TransformParticlePoints(
        PointF[] points,
        RectangleF bounds,
        ParticleSystemMcAllisterParticle particle)
    {
        if (Math.Abs(particle.RotationDegreesX) < 0.001f &&
            Math.Abs(particle.RotationDegreesY) < 0.001f &&
            Math.Abs(particle.RotationDegreesZ) < 0.001f)
        {
            return points;
        }

        PointF[] rotated = new PointF[points.Length];
        for (int index = 0; index < points.Length; index++)
        {
            rotated[index] = TransformParticlePoint(points[index], bounds, particle);
        }

        return rotated;
    }

    private static PointF TransformParticlePoint(
        PointF point,
        RectangleF bounds,
        ParticleSystemMcAllisterParticle particle)
    {
        float centerX = bounds.X + (bounds.Width / 2.0f);
        float centerY = bounds.Y + (bounds.Height / 2.0f);
        float x = point.X - centerX;
        float y = point.Y - centerY;
        float z = 0.0f;

        float angleX = DegreesToRadiansF(particle.RotationDegreesX);
        float cosX = MathF.Cos(angleX);
        float sinX = MathF.Sin(angleX);
        float rotatedY = (y * cosX) - (z * sinX);
        float rotatedZ = (y * sinX) + (z * cosX);
        y = rotatedY;
        z = rotatedZ;

        float angleY = DegreesToRadiansF(particle.RotationDegreesY);
        float cosY = MathF.Cos(angleY);
        float sinY = MathF.Sin(angleY);
        float rotatedX = (x * cosY) + (z * sinY);
        z = (-x * sinY) + (z * cosY);
        x = rotatedX;

        float angleZ = DegreesToRadiansF(particle.RotationDegreesZ);
        float cosZ = MathF.Cos(angleZ);
        float sinZ = MathF.Sin(angleZ);
        rotatedX = (x * cosZ) - (y * sinZ);
        rotatedY = (x * sinZ) + (y * cosZ);
        x = rotatedX;
        y = rotatedY;

        float largestDimension = Math.Max(bounds.Width, bounds.Height);
        float cameraDistance = Math.Max(240.0f, largestDimension * 3.0f);
        float cameraSpaceZ = Math.Max(cameraDistance * 0.25f, cameraDistance + z);
        float perspective = Math.Min(4.0f, cameraDistance / cameraSpaceZ);
        PointF projected = new PointF(centerX + (x * perspective), centerY + (y * perspective));
        return IsFinite(projected) ? projected : new PointF(centerX, centerY);
    }

    private static bool IsFinite(PointF point)
        => float.IsFinite(point.X) && float.IsFinite(point.Y);

    private static PointF GetAveragePoint(PointF[] points)
    {
        float x = 0.0f;
        float y = 0.0f;
        foreach (PointF point in points)
        {
            x += point.X;
            y += point.Y;
        }

        return new PointF(x / points.Length, y / points.Length);
    }

    private static float DegreesToRadiansF(float degrees)
        => degrees * MathF.PI / 180.0f;

    private static void DrawParticleCubeShape(
        IntPtr renderer,
        ParticleSystemMcAllisterParticle particle,
        RectangleF bounds,
        Color fillColor,
        Color lineColor,
        float opacity,
        bool wireframe)
    {
        DrawParticleBoxShape(renderer, particle, bounds, fillColor, lineColor, opacity, wireframe, forceCube: true);
    }

    private static void DrawParticleBoxShape(
        IntPtr renderer,
        ParticleSystemMcAllisterParticle particle,
        RectangleF bounds,
        Color fillColor,
        Color lineColor,
        float opacity,
        bool wireframe,
        bool forceCube)
    {
        KHSceneParams sceneParams = CreateParticleSceneParams(particle, bounds);
        CubeVertex[] projectedVertices = BuildProjectedBoxVertices(sceneParams, forceCube);
        CubeFace[] faces =
        [
            CreateCubeFace(projectedVertices, 0, 1, 3, 2, ScaleColor(fillColor, 0.40f)),
            CreateCubeFace(projectedVertices, 4, 5, 7, 6, ScaleColor(fillColor, 1.06f)),
            CreateCubeFace(projectedVertices, 0, 1, 5, 4, ScaleColor(fillColor, 0.90f)),
            CreateCubeFace(projectedVertices, 2, 3, 7, 6, ScaleColor(fillColor, 0.35f)),
            CreateCubeFace(projectedVertices, 0, 2, 6, 4, ScaleColor(fillColor, 0.68f)),
            CreateCubeFace(projectedVertices, 1, 3, 7, 5, ScaleColor(fillColor, 0.78f))
        ];
        Array.Sort(faces, static (left, right) => right.AverageDepth.CompareTo(left.AverageDepth));

        foreach (CubeFace face in faces)
        {
            if (!wireframe)
            {
                FillTriangle(renderer, face.ProjectedPoints[0], face.ProjectedPoints[1], face.ProjectedPoints[2], face.FillColor, opacity);
                FillTriangle(renderer, face.ProjectedPoints[0], face.ProjectedPoints[2], face.ProjectedPoints[3], face.FillColor, opacity);
            }

            DrawPolyline(renderer, CreateFacePolyline(face.ProjectedPoints), lineColor, opacity);
        }
    }

    private static KHSceneParams CreateParticleSceneParams(ParticleSystemMcAllisterParticle particle, RectangleF bounds)
    {
        float sizeZ = particle.Depth > 1.0f
            ? particle.Depth
            : Math.Min(bounds.Width, bounds.Height);
        return new KHSceneParams
        {
            CenterX = bounds.X + (bounds.Width / 2.0f),
            CenterY = bounds.Y + (bounds.Height / 2.0f),
            CenterZ = particle.PositionZ,
            SizeX = Math.Max(1.0f, bounds.Width),
            SizeY = Math.Max(1.0f, bounds.Height),
            SizeZ = Math.Max(1.0f, sizeZ),
            AngleX = particle.RotationDegreesX,
            AngleY = particle.RotationDegreesY,
            AngleZ = particle.RotationDegreesZ,
            Opacity = 1.0f
        };
    }

    private static PixelRect CalculateImageBounds(PixelRect targetBounds, PixelSize imageSize, UiAspectConstraint aspectConstraint)
    {
        if (aspectConstraint == UiAspectConstraint.None || imageSize.Width <= 0 || imageSize.Height <= 0)
        {
            return targetBounds;
        }

        float widthScale = targetBounds.Width / (float)imageSize.Width;
        float heightScale = targetBounds.Height / (float)imageSize.Height;
        float scale = aspectConstraint switch
        {
            UiAspectConstraint.Horizontal => widthScale,
            UiAspectConstraint.Vertical => heightScale,
            UiAspectConstraint.Both => Math.Min(widthScale, heightScale),
            _ => 1.0f
        };
        int width = Math.Max(1, (int)Math.Round(imageSize.Width * scale, MidpointRounding.AwayFromZero));
        int height = Math.Max(1, (int)Math.Round(imageSize.Height * scale, MidpointRounding.AwayFromZero));
        int x = targetBounds.X + ((targetBounds.Width - width) / 2);
        int y = targetBounds.Y + ((targetBounds.Height - height) / 2);
        return new PixelRect(x, y, width, height);
    }

    private static PixelRect RoundRect(RectangleF bounds)
    {
        return new PixelRect((int)MathF.Round(bounds.X), (int)MathF.Round(bounds.Y), Math.Max(1, (int)MathF.Round(bounds.Width)), Math.Max(1, (int)MathF.Round(bounds.Height)));
    }

    private static RectangleF InflateRect(RectangleF bounds, float x, float y)
    {
        return new RectangleF(
            bounds.X - x,
            bounds.Y - y,
            bounds.Width + (x * 2.0f),
            bounds.Height + (y * 2.0f));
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

    private void DrawProjectedCubeShape(
        IntPtr renderer,
        UIShape shape,
        RectangleF bounds,
        Color baseColor,
        float opacity,
        bool forceWireframe = false)
    {
        DrawProjectedBoxShape(renderer, shape, bounds, baseColor, opacity, forceCube: true, forceWireframe: forceWireframe);
    }

    private void DrawProjectedBoxShape(
        IntPtr renderer,
        UIShape shape,
        RectangleF bounds,
        Color baseColor,
        float opacity,
        bool forceCube,
        bool forceWireframe = false)
    {
        bool drawWireframe = shape.IsWireframe || forceWireframe;
        KHSceneParams resolvedParams = ResolveBoxSceneParams(shape.SceneParams, bounds);
        CubeVertex[] projectedVertices = BuildProjectedBoxVertices(resolvedParams, forceCube);
        CubeFace[] faces =
        [
            CreateCubeFace(projectedVertices, 0, 1, 3, 2, ScaleColor(baseColor, 0.40f)),
            CreateCubeFace(projectedVertices, 4, 5, 7, 6, ScaleColor(baseColor, 1.06f)),
            CreateCubeFace(projectedVertices, 0, 1, 5, 4, ScaleColor(baseColor, 0.90f)),
            CreateCubeFace(projectedVertices, 2, 3, 7, 6, ScaleColor(baseColor, 0.35f)),
            CreateCubeFace(projectedVertices, 0, 2, 6, 4, ScaleColor(baseColor, 0.68f)),
            CreateCubeFace(projectedVertices, 1, 3, 7, 5, ScaleColor(baseColor, 0.78f))
        ];
        Array.Sort(
            faces,
            static (left, right) => right.AverageDepth.CompareTo(left.AverageDepth));

        TextureEntry? textureEntry = null;
        bool hasTexture = !drawWireframe &&
            TryResolveCubeTextureEntry(renderer, shape, out textureEntry) &&
            textureEntry is not null;
        if (hasTexture)
        {
            ResetTextureModulation(textureEntry!.Texture);
        }
        foreach (CubeFace face in faces)
        {
            if (drawWireframe)
            {
                continue;
            }

            if (!hasTexture || !TryDrawTexturedCubeFace(renderer, textureEntry!, face, opacity))
            {
                if (!TryDrawSolidCubeFace(renderer, face, opacity))
                {
                    FillTriangle(
                        renderer,
                        face.ProjectedPoints[0],
                        face.ProjectedPoints[1],
                        face.ProjectedPoints[2],
                        face.FillColor,
                        opacity);
                    FillTriangle(
                        renderer,
                        face.ProjectedPoints[0],
                        face.ProjectedPoints[2],
                        face.ProjectedPoints[3],
                        face.FillColor,
                        opacity);
                }
            }
        }

        if (drawWireframe || _debugScreen > 1)
        {
            Color edgeColor = drawWireframe
                ? ScaleColor(baseColor, 1.35f)
                : ScaleColor(baseColor, 1.12f);
            foreach (CubeFace face in faces)
            {
                DrawPolyline(renderer, CreateFacePolyline(face.ProjectedPoints), edgeColor, opacity);
            }
        }
    }

    private static void DrawPolyline(IntPtr renderer, SDL.FPoint[] points, Color color, float opacity)
    {
        if (points.Length < 2)
        {
            return;
        }

        for (int index = 0; index < points.Length; index++)
        {
            if (!float.IsFinite(points[index].X) || !float.IsFinite(points[index].Y))
            {
                return;
            }
        }

        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SetDrawColor(renderer, ApplyOpacity(color, opacity));
        SDL.RenderLines(renderer, points, points.Length);
    }

    private static void DrawFilledCircle(IntPtr renderer, float centerX, float centerY, float radius, Color color, float opacity)
    {
        int roundedRadius = Math.Max(1, (int)Math.Ceiling(radius));
        float squaredRadius = radius * radius;
        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SetDrawColor(renderer, ApplyOpacity(color, opacity));
        for (int offsetY = -roundedRadius; offsetY <= roundedRadius; offsetY++)
        {
            float y = offsetY;
            float horizontal = MathF.Sqrt(Math.Max(0.0f, squaredRadius - (y * y)));
            RenderClippedHorizontalLine(renderer, centerX - horizontal, centerX + horizontal, centerY + y);
        }
    }

    private static void RenderClippedHorizontalLine(IntPtr renderer, float x0, float x1, float y)
    {
        if (s_renderClipWidth > 0 && s_renderClipHeight > 0)
        {
            if (y < 0.0f || y > s_renderClipHeight - 1)
            {
                return;
            }

            float left = Math.Min(x0, x1);
            float right = Math.Max(x0, x1);
            if (right < 0.0f || left > s_renderClipWidth - 1)
            {
                return;
            }

            x0 = Math.Clamp(x0, 0.0f, s_renderClipWidth - 1);
            x1 = Math.Clamp(x1, 0.0f, s_renderClipWidth - 1);
        }

        SDL.RenderLine(renderer, x0, y, x1, y);
    }

    private static void RenderClippedLine(IntPtr renderer, float x0, float y0, float x1, float y1)
    {
        if (!float.IsFinite(x0) || !float.IsFinite(y0) || !float.IsFinite(x1) || !float.IsFinite(y1))
        {
            return;
        }

        if (s_renderClipWidth > 0 && s_renderClipHeight > 0 &&
            !ClipLineToRenderBounds(ref x0, ref y0, ref x1, ref y1))
        {
            return;
        }

        SDL.RenderLine(renderer, x0, y0, x1, y1);
    }

    private static bool ClipLineToRenderBounds(ref float x0, ref float y0, ref float x1, ref float y1)
    {
        float left = 0.0f;
        float top = 0.0f;
        float right = s_renderClipWidth - 1.0f;
        float bottom = s_renderClipHeight - 1.0f;

        int code0 = ComputeClipCode(x0, y0, left, top, right, bottom);
        int code1 = ComputeClipCode(x1, y1, left, top, right, bottom);
        while (true)
        {
            if ((code0 | code1) == 0)
            {
                return true;
            }

            if ((code0 & code1) != 0)
            {
                return false;
            }

            int outsideCode = code0 != 0 ? code0 : code1;
            float x = 0.0f;
            float y = 0.0f;
            if ((outsideCode & ClipBottom) != 0)
            {
                if (Math.Abs(y1 - y0) < 0.0001f)
                {
                    return false;
                }

                x = x0 + ((x1 - x0) * (bottom - y0) / (y1 - y0));
                y = bottom;
            }
            else if ((outsideCode & ClipTop) != 0)
            {
                if (Math.Abs(y1 - y0) < 0.0001f)
                {
                    return false;
                }

                x = x0 + ((x1 - x0) * (top - y0) / (y1 - y0));
                y = top;
            }
            else if ((outsideCode & ClipRight) != 0)
            {
                if (Math.Abs(x1 - x0) < 0.0001f)
                {
                    return false;
                }

                y = y0 + ((y1 - y0) * (right - x0) / (x1 - x0));
                x = right;
            }
            else if ((outsideCode & ClipLeft) != 0)
            {
                if (Math.Abs(x1 - x0) < 0.0001f)
                {
                    return false;
                }

                y = y0 + ((y1 - y0) * (left - x0) / (x1 - x0));
                x = left;
            }

            if (outsideCode == code0)
            {
                x0 = x;
                y0 = y;
                code0 = ComputeClipCode(x0, y0, left, top, right, bottom);
            }
            else
            {
                x1 = x;
                y1 = y;
                code1 = ComputeClipCode(x1, y1, left, top, right, bottom);
            }
        }
    }

    private const int ClipLeft = 1;
    private const int ClipRight = 2;
    private const int ClipTop = 4;
    private const int ClipBottom = 8;

    private static int ComputeClipCode(float x, float y, float left, float top, float right, float bottom)
    {
        int code = 0;
        if (x < left)
        {
            code |= ClipLeft;
        }
        else if (x > right)
        {
            code |= ClipRight;
        }

        if (y < top)
        {
            code |= ClipTop;
        }
        else if (y > bottom)
        {
            code |= ClipBottom;
        }

        return code;
    }

    private static void FillTriangle(IntPtr renderer, PointF p0, PointF p1, PointF p2, Color color, float opacity)
    {
        if (!IsFinite(p0) || !IsFinite(p1) || !IsFinite(p2))
        {
            return;
        }

        Span<PointF> points = stackalloc PointF[3] { p0, p1, p2 };
        if (points[1].Y < points[0].Y)
        {
            (points[0], points[1]) = (points[1], points[0]);
        }

        if (points[2].Y < points[1].Y)
        {
            (points[1], points[2]) = (points[2], points[1]);
        }

        if (points[1].Y < points[0].Y)
        {
            (points[0], points[1]) = (points[1], points[0]);
        }

        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SetDrawColor(renderer, ApplyOpacity(color, opacity));
        if (Math.Abs(points[1].Y - points[2].Y) < 0.001f)
        {
            FillFlatBottomTriangle(renderer, points[0], points[1], points[2]);
            return;
        }

        if (Math.Abs(points[0].Y - points[1].Y) < 0.001f)
        {
            FillFlatTopTriangle(renderer, points[0], points[1], points[2]);
            return;
        }

        float splitFactor = (points[1].Y - points[0].Y) / (points[2].Y - points[0].Y);
        PointF splitPoint = new PointF(
            points[0].X + ((points[2].X - points[0].X) * splitFactor),
            points[1].Y);
        FillFlatBottomTriangle(renderer, points[0], points[1], splitPoint);
        FillFlatTopTriangle(renderer, points[1], splitPoint, points[2]);
    }

    private static void FillFlatBottomTriangle(IntPtr renderer, PointF top, PointF bottomLeft, PointF bottomRight)
    {
        float leftSlope = (bottomLeft.X - top.X) / Math.Max(0.001f, bottomLeft.Y - top.Y);
        float rightSlope = (bottomRight.X - top.X) / Math.Max(0.001f, bottomRight.Y - top.Y);
        int yStart = (int)Math.Ceiling(top.Y);
        int yEnd = (int)Math.Floor(Math.Max(bottomLeft.Y, bottomRight.Y));

        float leftX = top.X + ((yStart - top.Y) * leftSlope);
        float rightX = top.X + ((yStart - top.Y) * rightSlope);
        for (int y = yStart; y <= yEnd; y++)
        {
            float xMin = Math.Min(leftX, rightX);
            float xMax = Math.Max(leftX, rightX);
            RenderClippedHorizontalLine(renderer, xMin, xMax, y);
            leftX += leftSlope;
            rightX += rightSlope;
        }
    }

    private static void FillFlatTopTriangle(IntPtr renderer, PointF topLeft, PointF topRight, PointF bottom)
    {
        float leftSlope = (bottom.X - topLeft.X) / Math.Max(0.001f, bottom.Y - topLeft.Y);
        float rightSlope = (bottom.X - topRight.X) / Math.Max(0.001f, bottom.Y - topRight.Y);
        int yStart = (int)Math.Ceiling(Math.Min(topLeft.Y, topRight.Y));
        int yEnd = (int)Math.Floor(bottom.Y);

        float leftX = topLeft.X + ((yStart - topLeft.Y) * leftSlope);
        float rightX = topRight.X + ((yStart - topRight.Y) * rightSlope);
        for (int y = yStart; y <= yEnd; y++)
        {
            float xMin = Math.Min(leftX, rightX);
            float xMax = Math.Max(leftX, rightX);
            RenderClippedHorizontalLine(renderer, xMin, xMax, y);
            leftX += leftSlope;
            rightX += rightSlope;
        }
    }

    // Image and movie textures are cached by file, so one texture is shared by every element that shows
    // the same file, and SDL-style colour/alpha modulation is state ON that texture. A draw that doesn't set
    // it inherits whatever the last user left: ultrastyle.skn's movie cube came up see-through because the
    // tablet skins had just drawn the same gameplay movie as a 60%-opacity background. Geometry that carries
    // its opacity in vertex colours (cube faces, model surfaces) resets the modulation to neutral so the
    // element's own Opacity setting is the only thing that applies.
    internal static void ResetTextureModulation(IntPtr texture)
    {
        if (texture == IntPtr.Zero)
        {
            return;
        }

        SDL.SetTextureColorMod(texture, 255, 255, 255);
        SDL.SetTextureAlphaMod(texture, 255);
    }

    private bool TryResolveCubeTextureEntry(IntPtr renderer, UIShape shape, out TextureEntry? textureEntry)
    {
        textureEntry = null;
        string? resolvedTexturePath = ResolveAssetPath(
            shape.TextureAsset.ResolvedFileName,
            shape.TextureAsset.FixedFileName,
            shape.FixedFileName);
        if (string.IsNullOrWhiteSpace(resolvedTexturePath) && _assetResolutionContext is not null)
        {
            resolvedTexturePath = ResolveAssetPath(
                shape.ResolveTextureAssetPath(_assetResolutionContext),
                shape.TextureAsset.FixedFileName,
                shape.FixedFileName);
        }

        if (string.IsNullOrWhiteSpace(resolvedTexturePath))
        {
            return false;
        }

        string extension = Path.GetExtension(resolvedTexturePath);
        if (string.IsNullOrWhiteSpace(extension))
        {
            return false;
        }

        if (IsKnownMovieExtension(extension))
        {
            if (TryGetMovieTexture(renderer, resolvedTexturePath, out textureEntry) &&
                textureEntry is not null)
            {
                return true;
            }

            string? fallbackImagePath = ResolveCubeMovieFallbackImagePath(shape);
            if (TryGetImageTexture(
                    renderer,
                    fallbackImagePath,
                    shape.BlendMode,
                    shape.PixelAlphaPosition,
                    ResolveLegacyColorKey(shape),
                    out textureEntry) &&
                textureEntry is not null)
            {
                return true;
            }

            if (!IsKnownImageExtension(extension))
            {
                return false;
            }
        }

        if (IsKnownImageExtension(extension))
        {
            return TryGetImageTexture(
                       renderer,
                       resolvedTexturePath,
                       shape.BlendMode,
                       shape.PixelAlphaPosition,
                       ResolveLegacyColorKey(shape),
                       out textureEntry) &&
                   textureEntry is not null;
        }

        return false;
    }

    private string? ResolveCubeMovieFallbackImagePath(UIShape shape)
    {
        if (_assetResolutionContext is null)
        {
            return null;
        }

        UIMovie movie = new UIMovie
        {
            Name = shape.Name,
            ListOffset = shape.ListOffset,
            FixedFileName = string.IsNullOrWhiteSpace(shape.TextureAsset.FixedFileName)
                ? shape.FixedFileName
                : shape.TextureAsset.FixedFileName,
            Subtype = shape.TextureAsset.SourceToken,
            Asset = shape.TextureAsset.Clone()
        };
        movie.CopySharedPropertiesFrom(shape);
        return UiAssetResolver.ResolveMovieFallbackImagePath(movie, _assetResolutionContext);
    }

    private static bool TryDrawTexturedCubeFace(IntPtr renderer, TextureEntry textureEntry, CubeFace face, float opacity)
    {
        SDL.FColor vertexColor = ToSdlFColor(ApplyOpacity(face.FillColor, opacity));
        int subdivision = Math.Max(1, CubeTextureSubdivision);
        int verticesPerRow = subdivision + 1;
        SDL.Vertex[] vertices = new SDL.Vertex[verticesPerRow * verticesPerRow];
        List<int> indices = new List<int>(subdivision * subdivision * 6);

        for (int row = 0; row <= subdivision; row++)
        {
            float v = row / (float)subdivision;
            for (int col = 0; col <= subdivision; col++)
            {
                float u = col / (float)subdivision;
                PointF point = BilinearInterpolate(face.ProjectedPoints[0], face.ProjectedPoints[1], face.ProjectedPoints[2], face.ProjectedPoints[3], u, v);
                int vertexIndex = (row * verticesPerRow) + col;
                vertices[vertexIndex] = new SDL.Vertex
                {
                    Position = new SDL.FPoint { X = point.X, Y = point.Y },
                    Color = vertexColor,
                    TexCoord = new SDL.FPoint { X = u, Y = v }
                };
            }
        }

        for (int row = 0; row < subdivision; row++)
        {
            for (int col = 0; col < subdivision; col++)
            {
                int a = (row * verticesPerRow) + col;
                int b = a + 1;
                int d = ((row + 1) * verticesPerRow) + col;
                int c = d + 1;
                indices.Add(a);
                indices.Add(b);
                indices.Add(c);
                indices.Add(a);
                indices.Add(c);
                indices.Add(d);
            }
        }

        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        return SDL.RenderGeometry(renderer, textureEntry.Texture, vertices, vertices.Length, indices.ToArray(), indices.Count);
    }

    private static bool TryDrawSolidCubeFace(IntPtr renderer, CubeFace face, float opacity)
    {
        SDL.FColor vertexColor = ToSdlFColor(ApplyOpacity(face.FillColor, opacity));
        SDL.Vertex[] vertices =
        [
            new SDL.Vertex
            {
                Position = new SDL.FPoint { X = face.ProjectedPoints[0].X, Y = face.ProjectedPoints[0].Y },
                Color = vertexColor,
                TexCoord = new SDL.FPoint { X = 0.0f, Y = 0.0f }
            },
            new SDL.Vertex
            {
                Position = new SDL.FPoint { X = face.ProjectedPoints[1].X, Y = face.ProjectedPoints[1].Y },
                Color = vertexColor,
                TexCoord = new SDL.FPoint { X = 1.0f, Y = 0.0f }
            },
            new SDL.Vertex
            {
                Position = new SDL.FPoint { X = face.ProjectedPoints[2].X, Y = face.ProjectedPoints[2].Y },
                Color = vertexColor,
                TexCoord = new SDL.FPoint { X = 1.0f, Y = 1.0f }
            },
            new SDL.Vertex
            {
                Position = new SDL.FPoint { X = face.ProjectedPoints[3].X, Y = face.ProjectedPoints[3].Y },
                Color = vertexColor,
                TexCoord = new SDL.FPoint { X = 0.0f, Y = 1.0f }
            }
        ];
        int[] indices = [0, 1, 2, 0, 2, 3];
        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        return SDL.RenderGeometry(renderer, IntPtr.Zero, vertices, vertices.Length, indices, indices.Length);
    }

    private static PointF BilinearInterpolate(PointF p00, PointF p10, PointF p11, PointF p01, float u, float v)
    {
        float oneMinusU = 1.0f - u;
        float oneMinusV = 1.0f - v;
        float x =
            (p00.X * oneMinusU * oneMinusV) +
            (p10.X * u * oneMinusV) +
            (p11.X * u * v) +
            (p01.X * oneMinusU * v);
        float y =
            (p00.Y * oneMinusU * oneMinusV) +
            (p10.Y * u * oneMinusV) +
            (p11.Y * u * v) +
            (p01.Y * oneMinusU * v);
        return new PointF(x, y);
    }

    private static CubeFace CreateCubeFace(CubeVertex[] vertices, int a, int b, int c, int d, Color fillColor)
    {
        PointF[] projectedPoints =
        [
            vertices[a].ProjectedPoint,
            vertices[b].ProjectedPoint,
            vertices[c].ProjectedPoint,
            vertices[d].ProjectedPoint
        ];
        float averageDepth = (vertices[a].Depth + vertices[b].Depth + vertices[c].Depth + vertices[d].Depth) / 4.0f;
        return new CubeFace(projectedPoints, averageDepth, fillColor);
    }

    private static SDL.FPoint[] CreateFacePolyline(PointF[] points)
    {
        return
        [
            new SDL.FPoint { X = points[0].X, Y = points[0].Y },
            new SDL.FPoint { X = points[1].X, Y = points[1].Y },
            new SDL.FPoint { X = points[2].X, Y = points[2].Y },
            new SDL.FPoint { X = points[3].X, Y = points[3].Y },
            new SDL.FPoint { X = points[0].X, Y = points[0].Y }
        ];
    }

    private static KHSceneParams ResolveBoxSceneParams(KHSceneParams sceneParams, RectangleF bounds)
    {
        KHSceneParams resolved = sceneParams.Clone();
        if (Math.Abs(resolved.CenterX) <= float.Epsilon)
        {
            resolved.CenterX = bounds.X + (bounds.Width / 2.0f);
        }

        if (Math.Abs(resolved.CenterY) <= float.Epsilon)
        {
            resolved.CenterY = bounds.Y + (bounds.Height / 2.0f);
        }

        if (resolved.SizeX <= 0.01f)
        {
            resolved.SizeX = Math.Max(1.0f, bounds.Width);
        }

        if (resolved.SizeY <= 0.01f)
        {
            resolved.SizeY = Math.Max(1.0f, bounds.Height);
        }

        if (resolved.SizeZ <= 0.01f)
        {
            resolved.SizeZ = Math.Max(1.0f, Math.Min(resolved.SizeX, resolved.SizeY));
        }

        return resolved;
    }

    private static CubeVertex[] BuildProjectedCubeVertices(KHSceneParams sceneParams)
    {
        return BuildProjectedBoxVertices(sceneParams, forceCube: true);
    }

    private static CubeVertex[] BuildProjectedBoxVertices(KHSceneParams sceneParams, bool forceCube)
    {
        (float width, float height, float depth) = ResolveBoxDimensions(sceneParams, forceCube);
        float halfWidth = width / 2.0f;
        float halfHeight = height / 2.0f;
        float halfDepth = depth / 2.0f;

        (float X, float Y, float Z)[] vertices =
        [
            (-halfWidth, -halfHeight, -halfDepth),
            (halfWidth, -halfHeight, -halfDepth),
            (-halfWidth, halfHeight, -halfDepth),
            (halfWidth, halfHeight, -halfDepth),
            (-halfWidth, -halfHeight, halfDepth),
            (halfWidth, -halfHeight, halfDepth),
            (-halfWidth, halfHeight, halfDepth),
            (halfWidth, halfHeight, halfDepth)
        ];

        CubeVertex[] projected = new CubeVertex[vertices.Length];
        double angleX = DegreesToRadians(sceneParams.AngleX);
        double angleY = DegreesToRadians(sceneParams.AngleY);
        double angleZ = DegreesToRadians(sceneParams.AngleZ);
        float largestDimension = Math.Max(sceneParams.SizeX, Math.Max(sceneParams.SizeY, sceneParams.SizeZ));
        // Keep enough perspective for 3D shapes so cubes do not collapse into a flat-looking projection.
        float cameraDistance = Math.Max(900.0f, largestDimension * 1.8f);
        float worldDistance = cameraDistance + (sceneParams.CenterZ * 0.25f);

        for (int index = 0; index < vertices.Length; index++)
        {
            (float x, float y, float z) = vertices[index];

            float rotatedY = (float)((y * Math.Cos(angleX)) - (z * Math.Sin(angleX)));
            float rotatedZ = (float)((y * Math.Sin(angleX)) + (z * Math.Cos(angleX)));
            y = rotatedY;
            z = rotatedZ;

            float rotatedX = (float)((x * Math.Cos(angleY)) + (z * Math.Sin(angleY)));
            rotatedZ = (float)((-x * Math.Sin(angleY)) + (z * Math.Cos(angleY)));
            x = rotatedX;
            z = rotatedZ;

            rotatedX = (float)((x * Math.Cos(angleZ)) - (y * Math.Sin(angleZ)));
            rotatedY = (float)((x * Math.Sin(angleZ)) + (y * Math.Cos(angleZ)));
            x = rotatedX;
            y = rotatedY;

            float translatedZ = worldDistance + z;
            float denominator = Math.Max(1.0f, translatedZ);
            float perspective = cameraDistance / denominator;
            projected[index] = new CubeVertex(
                new PointF(
                    sceneParams.CenterX + (x * perspective),
                    sceneParams.CenterY + (y * perspective)),
                translatedZ);
        }

        return projected;
    }

    private static (float Width, float Height, float Depth) ResolveBoxDimensions(KHSceneParams sceneParams, bool forceCube)
    {
        if (forceCube)
        {
            float sideLength = ResolveCubeSideLength(sceneParams);
            return (sideLength, sideLength, sideLength);
        }

        float width = sceneParams.SizeX > 0.0f ? sceneParams.SizeX : 1.0f;
        float height = sceneParams.SizeY > 0.0f ? sceneParams.SizeY : 1.0f;
        float depth = sceneParams.SizeZ > 0.0f
            ? sceneParams.SizeZ
            : Math.Max(1.0f, Math.Min(width, height));
        return (width, height, depth);
    }

    private static float ResolveCubeSideLength(KHSceneParams sceneParams)
    {
        List<float> positiveSizes = new List<float>();
        if (sceneParams.SizeX > 0.0f)
        {
            positiveSizes.Add(sceneParams.SizeX);
        }

        if (sceneParams.SizeY > 0.0f)
        {
            positiveSizes.Add(sceneParams.SizeY);
        }

        if (sceneParams.SizeZ > 0.0f)
        {
            positiveSizes.Add(sceneParams.SizeZ);
        }

        if (positiveSizes.Count == 0)
        {
            return 1.0f;
        }

        float cubeSideLength = positiveSizes[0];
        for (int index = 1; index < positiveSizes.Count; index++)
        {
            cubeSideLength = Math.Min(cubeSideLength, positiveSizes[index]);
        }

        return cubeSideLength;
    }

    private static double DegreesToRadians(float degrees)
    {
        return degrees * Math.PI / 180.0d;
    }

    private static Color ScaleColor(Color color, float scale)
    {
        return Color.FromArgb(
            color.A,
            Math.Clamp((int)Math.Round(color.R * scale, MidpointRounding.AwayFromZero), 0, 255),
            Math.Clamp((int)Math.Round(color.G * scale, MidpointRounding.AwayFromZero), 0, 255),
            Math.Clamp((int)Math.Round(color.B * scale, MidpointRounding.AwayFromZero), 0, 255));
    }

    private static Color LightenColor(Color color, float amount)
    {
        float clampedAmount = Math.Clamp(amount, 0.0f, 1.0f);
        return Color.FromArgb(
            color.A,
            Math.Clamp((int)Math.Round(color.R + ((255 - color.R) * clampedAmount), MidpointRounding.AwayFromZero), 0, 255),
            Math.Clamp((int)Math.Round(color.G + ((255 - color.G) * clampedAmount), MidpointRounding.AwayFromZero), 0, 255),
            Math.Clamp((int)Math.Round(color.B + ((255 - color.B) * clampedAmount), MidpointRounding.AwayFromZero), 0, 255));
    }

    private static RectangleF ResolveAnimatedBounds(RectangleF fallbackBounds, KHSceneParams sceneParams)
    {
        float width = sceneParams.SizeX > 0.01f
            ? sceneParams.SizeX
            : Math.Max(1.0f, fallbackBounds.Width);
        float height = sceneParams.SizeY > 0.01f
            ? sceneParams.SizeY
            : Math.Max(1.0f, fallbackBounds.Height);
        float centerX = Math.Abs(sceneParams.CenterX) > float.Epsilon
            ? sceneParams.CenterX
            : fallbackBounds.X + (fallbackBounds.Width / 2.0f);
        float centerY = Math.Abs(sceneParams.CenterY) > float.Epsilon
            ? sceneParams.CenterY
            : fallbackBounds.Y + (fallbackBounds.Height / 2.0f);

        return new RectangleF(
            centerX - (width / 2.0f),
            centerY - (height / 2.0f),
            Math.Max(1.0f, width),
            Math.Max(1.0f, height));
    }

    private static RectangleF ApplyShapeAspectConstraint(RectangleF bounds, UiAspectConstraint aspectConstraint)
    {
        if (aspectConstraint == UiAspectConstraint.None ||
            s_renderClipWidth <= 0 ||
            s_renderClipHeight <= 0 ||
            bounds.Width <= 0.0f ||
            bounds.Height <= 0.0f)
        {
            return bounds;
        }

        float xScale = s_renderClipWidth / 8192.0f;
        float yScale = s_renderClipHeight / 8192.0f;
        if (xScale <= 0.0f || yScale <= 0.0f)
        {
            return bounds;
        }

        float targetScale = aspectConstraint switch
        {
            UiAspectConstraint.Horizontal => xScale,
            UiAspectConstraint.Vertical => yScale,
            UiAspectConstraint.Both => Math.Min(xScale, yScale),
            _ => 0.0f
        };
        if (targetScale <= 0.0f)
        {
            return bounds;
        }

        float width = Math.Max(1.0f, bounds.Width * (targetScale / xScale));
        float height = Math.Max(1.0f, bounds.Height * (targetScale / yScale));
        float centerX = bounds.X + (bounds.Width / 2.0f);
        float centerY = bounds.Y + (bounds.Height / 2.0f);
        return new RectangleF(centerX - (width / 2.0f), centerY - (height / 2.0f), width, height);
    }

    private static Color ResolveShapeColor(UIShape shape, Color fallbackColor)
    {
        Color baseColor = shape.FillColor.A == 0 ? fallbackColor : shape.FillColor;
        int alpha = Math.Clamp((int)Math.Round(shape.Opacity * 255.0f, MidpointRounding.AwayFromZero), 0, 255);
        if (baseColor.A != 255)
        {
            alpha = Math.Clamp((int)Math.Round(alpha * (baseColor.A / 255.0f), MidpointRounding.AwayFromZero), 0, 255);
        }

        return Color.FromArgb(alpha, baseColor.R, baseColor.G, baseColor.B);
    }

    private static RectangleF ScaleRectangleAroundCenter(RectangleF bounds, float scale)
    {
        if (Math.Abs(scale - 1.0f) < float.Epsilon)
        {
            return bounds;
        }

        float centerX = bounds.X + (bounds.Width / 2.0f);
        float centerY = bounds.Y + (bounds.Height / 2.0f);
        float scaledWidth = bounds.Width * scale;
        float scaledHeight = bounds.Height * scale;
        return new RectangleF(
            centerX - (scaledWidth / 2.0f),
            centerY - (scaledHeight / 2.0f),
            scaledWidth,
            scaledHeight);
    }

    private static Color ApplyOpacity(Color color, float opacity)
    {
        int alpha = Math.Clamp(
            (int)Math.Round(color.A * opacity, MidpointRounding.AwayFromZero),
            0,
            255);
        return Color.FromArgb(alpha, color.R, color.G, color.B);
    }

    private static SDL.FColor ToSdlFColor(Color color)
    {
        const float byteToFloat = 1.0f / 255.0f;
        return new SDL.FColor(
            color.R * byteToFloat,
            color.G * byteToFloat,
            color.B * byteToFloat,
            color.A * byteToFloat);
    }

    private static void DrawDebugText(
        IntPtr renderer,
        float x,
        float y,
        string value,
        Color? color = null,
        float fontSize = 12f)
    {
        float scale = Math.Clamp(fontSize / FallbackDebugFontPixelHeight, 0.6f, 4.0f);
        Color drawColor = color ?? Color.White;
        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SetDrawColor(renderer, drawColor);
        SDL.SetRenderScale(renderer, scale, scale);
        SDL.RenderDebugText(renderer, x / scale, y / scale, value);
        SDL.SetRenderScale(renderer, 1.0f, 1.0f);
    }

    private static void SetDrawColor(IntPtr renderer, Color color)
    {
        SDL.SetRenderDrawColor(renderer, color.R, color.G, color.B, color.A);
    }

    private readonly record struct CubeFace(PointF[] ProjectedPoints, float AverageDepth, Color FillColor);
    private readonly record struct CubeVertex(PointF ProjectedPoint, float Depth);
}

