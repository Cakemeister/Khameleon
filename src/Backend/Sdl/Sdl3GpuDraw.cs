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

using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.InteropServices;
using SDL3;

namespace Khameleon.Backend.Sdl;

// SDL_Renderer-shaped recording facade backed exclusively by direct SDL_GPU.
// Keeping this narrow facade lets the mature skin layout code migrate without
// changing its object semantics at the same time as the rendering API.
internal sealed class Sdl3GpuDraw : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    public struct FPoint
    {
        public float X; public float Y;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct FRect
    {
        public float X; public float Y; public float W; public float H;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct FColor
    {
        public float R; public float G; public float B; public float A;
        public FColor(float r, float g, float b, float a)
        {
            R = r;
            G = g;
            B = b;
            A = a;
        }
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct Color
    {
        public byte R; public byte G; public byte B; public byte A;
        public static implicit operator SDL.Color(Color value)
            => new()
            {
                R = value.R,
                G = value.G,
                B = value.B,
                A = value.A
            };
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct Vertex
    {
        public FPoint Position; public FColor Color; public FPoint TexCoord; public float Depth; public float DepthBias;
    }
    public enum BlendMode
    {
        None, Blend, BlendPremultiplied, Add, AddPremultiplied, Mod, Mul
    }
    public enum ScaleMode
    {
        Nearest, Linear, PixelArt
    }
    public enum FlipMode
    {
        None, Horizontal, Vertical
    }
    public enum PixelFormat
    {
        ARGB8888
    }
    public enum TextureAccess
    {
        Static, Streaming, Target
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GpuVertex
    {
        public Vector4 Position;
        public Vector4 Color;
        public Vector2 TexCoord;
    }

    private sealed class TextureState
    {
        public required Sdl3GpuDraw Owner;
        public required IntPtr Texture;
        public required int Width;
        public required int Height;
        public byte R = 255;
        public byte G = 255;
        public byte B = 255;
        public byte A = 255;
        public ScaleMode Scale = ScaleMode.Linear;
        public BlendMode Blend = BlendMode.Blend;
        public bool PixelsOpaque = true;
        // A CUTOUT texture is one whose alpha is effectively binary -- every pixel either fully
        // transparent or fully opaque, with a negligible anti-aliased fringe. That is a hole punched in an
        // otherwise solid surface (a side-art decal, a bezel surround), not a see-through surface, and it
        // wants alpha TESTING with normal depth writes rather than alpha blending.
        public bool PixelsCutout;
        public bool IsOpaque => PixelsOpaque && A == 255;
        public bool IsCutout => !PixelsOpaque && PixelsCutout && A == 255;
    }

    private readonly record struct DrawCommand(int FirstIndex, int IndexCount, int FirstVertex, IntPtr Texture, IntPtr Pipeline, byte[]? Uniforms, BlendMode Blend, bool IsModelGeometry, bool Translucent);

    // A model surface is translucent when its MATERIAL says so, which reaches this layer as the vertex
    // colour's alpha (Max2Obj's decoded `d`, already multiplied by any texture tint in Record below).
    // Deliberately the same 0.98 cutoff `IsModelRenderTriangleTranslucent` uses for the CPU paint sort in
    // SdlGpuSceneRenderer.Models.cs, so the two can never disagree about what is see-through. It must NOT
    // be tightened towards 1.0: 614 of ~700 materials in this corpus read exactly d=0.995 (an artist's
    // Material Editor default, faithfully decoded -- not a converter bug), against only three genuinely
    // translucent ones at 0.9, 0.25 and 0.05. A stricter threshold classifies nearly the whole corpus as
    // see-through; that exact mistake caused Centipede's speckled-seam artifact once already.
    private const float ModelTranslucentAlphaThreshold = 0.98f;

    private static readonly ConcurrentDictionary<IntPtr, TextureState> Textures = new();
    private readonly Sdl3GpuDeviceContext _context;
    private readonly Action<string> _logWarning;
    private readonly List<GpuVertex> _vertices = [];
    private readonly List<uint> _indices = [];
    private readonly List<DrawCommand> _commands = [];
    private readonly Dictionary<IntPtr, IntPtr> _transparentPipelineByPipeline = [];
    private readonly HashSet<IntPtr> _tracedTextures = [];
    private readonly GCHandle _selfHandle;
    private IntPtr _pipeline;
    private IntPtr _transparentPipeline;
    private IntPtr _addPipeline;
    private IntPtr _addTransparentPipeline;
    // Backface-culled variants, used only for model geometry (see DrawCommand.IsModelGeometry in Present()).
    // CullMode.None on the pipelines above is intentional for UI/text/icon drawing -- those 2D quads are not
    // consistently authored with a front-facing winding order, so culling them would risk making some
    // disappear. Model triangles are different: they come from real closed(-ish) 3D meshes with a
    // consistent CCW front-facing convention (matching FrontFace=CounterClockwise below), so an authored-
    // but-normally-hidden interior face (e.g. a side panel's inward-facing return flange) should be culled
    // like any real-time 3D renderer would, instead of becoming visible just because this renderer never
    // culls anything. Confirmed via 3ds Max ground truth on Pac-Man: a panel's interior return-flange faces
    // (normal pointing back into the cabinet) are genuinely assigned the control-panel material in the
    // source .max file -- correct, since a real renderer would never show them -- but this renderer's
    // CullMode.None on the shared pipeline was rendering them anyway, matching the user's "the inside of
    // the side panel has the wrong texture" report and (per the user) recurring across many other cabinets
    // with the same normally-hidden-interior-geometry pattern.
    // Alpha-tested variants: same blending, but depth-write ON and a fragment shader that discards
    // anything below half alpha instead of only the exactly-transparent texels the default shader clips.
    private IntPtr _cutoutPipeline;
    private IntPtr _cutoutPipelineCulled;
    private IntPtr _addCutoutPipeline;
    private IntPtr _addCutoutPipelineCulled;
    private IntPtr _pipelineCulled;
    private IntPtr _transparentPipelineCulled;
    private IntPtr _addPipelineCulled;
    private IntPtr _addTransparentPipelineCulled;
    private IntPtr _samplerLinear;
    private IntPtr _samplerNearest;
    private IntPtr _whiteTexture;
    private IntPtr _vertexBuffer;
    private IntPtr _indexBuffer;
    private uint _vertexCapacity;
    private uint _indexCapacity;
    private float _width = 1;
    private float _height = 1;
    private float _scaleX = 1;
    private float _scaleY = 1;
    private FColor _drawColor = new() { R = 1, G = 1, B = 1, A = 1 };
    private BlendMode _drawBlend = BlendMode.Blend;
    private FColor _clearColor = new() { R = 0, G = 0, B = 0, A = 1 };
    private float? _nextDepth;
    private IntPtr _activePipeline;
    private byte[]? _activeFragmentUniforms;
    private IntPtr _defaultPipeline;
    private byte[]? _defaultFragmentUniforms;
    private int _drawSerial;
    private bool _mergeCommands = true;
    private uint _lastFrameWidth;
    private uint _lastFrameHeight;
    private bool _disposed;

    public Sdl3GpuDraw(Sdl3GpuDeviceContext context, Action<string> logWarning)
    {
        _context = context;
        _logWarning = logWarning;
        _selfHandle = GCHandle.Alloc(this);
        Handle = GCHandle.ToIntPtr(_selfHandle);
        if (!InitializeGpuResources())
        {
            string error = SDL.GetError();
            throw new InvalidOperationException($"Could not initialize direct SDL_GPU drawing resources: {error}");
        }
    }

    public IntPtr Handle { get; }

    public static bool IsCanvasHandle(IntPtr handle) => Resolve(handle) is not null;
    public static IntPtr GetDevice(IntPtr handle) => Resolve(handle)?._context.Device ?? IntPtr.Zero;
    public static IntPtr CreateShaderPipeline(IntPtr handle, IntPtr fragmentShader)
    {
        Sdl3GpuDraw? canvas = Resolve(handle);
        if (canvas is null)
        {
            return IntPtr.Zero;
        }

        IntPtr opaquePipeline = canvas.CreatePipeline(fragmentShader, enableDepthWrite: true);
        if (opaquePipeline == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        IntPtr transparentPipeline = canvas.CreatePipeline(fragmentShader, enableDepthWrite: false);
        if (transparentPipeline == IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(canvas._context.Device, opaquePipeline);
            return IntPtr.Zero;
        }

        canvas._transparentPipelineByPipeline[opaquePipeline] = transparentPipeline;
        return opaquePipeline;
    }
    public static void DestroyShaderPipeline(IntPtr handle, IntPtr pipeline)
    {
        Sdl3GpuDraw? canvas = Resolve(handle);
        if (canvas is not null && pipeline != IntPtr.Zero)
        {
            if (canvas._transparentPipelineByPipeline.Remove(pipeline, out IntPtr transparentPipeline) &&
                transparentPipeline != IntPtr.Zero)
            {
                SDL.ReleaseGPUGraphicsPipeline(canvas._context.Device, transparentPipeline);
            }

            SDL.ReleaseGPUGraphicsPipeline(canvas._context.Device, pipeline);
        }
    }
    public static bool SetShaderPipeline(IntPtr handle, IntPtr pipeline, byte[]? uniforms)
    {
        Sdl3GpuDraw? canvas = Resolve(handle);
        if (canvas is null)
        {
            return false;
        }

        canvas._activePipeline = pipeline == IntPtr.Zero ? canvas._defaultPipeline : pipeline;
        canvas._activeFragmentUniforms = pipeline == IntPtr.Zero
            ? canvas._defaultFragmentUniforms?.ToArray()
            : uniforms?.ToArray();
        return true;
    }
    public static void PromoteActiveShaderToFrameDefault(IntPtr handle)
    {
        Sdl3GpuDraw? canvas = Resolve(handle);
        if (canvas is null)
        {
            return;
        }

        canvas._defaultPipeline = canvas._activePipeline;
        canvas._defaultFragmentUniforms = canvas._activeFragmentUniforms?.ToArray();
    }

    public void BeginRecording(int width, int height)
    {
        _width = Math.Max(1, width);
        _height = Math.Max(1, height);
        _scaleX = 1;
        _scaleY = 1;
        _drawSerial = 0;
        _mergeCommands = Environment.GetEnvironmentVariable("KHDEBUG_DISABLE_DRAW_MERGE") != "1";
        _defaultPipeline = _pipeline;
        _defaultFragmentUniforms = null;
        _activePipeline = _pipeline;
        _activeFragmentUniforms = null;
        // Fit the depth mapping to the model geometry measured while recording the PREVIOUS frame. The
        // camera moves little between frames and SetRange adds margin, so this frame's geometry lands
        // inside the fitted range; anything that does not is clamped rather than mis-ordered.
        if (_frameDepthLo <= _frameDepthHi)
        {
            ModelDepthProjection.SetRange(_frameDepthLo, _frameDepthHi);
            if (Environment.GetEnvironmentVariable("KHDEBUG_DEPTH_RANGE") == "1")
            {
                try
                {
                    System.IO.File.AppendAllText("khdemo.timing.log",
                    $"DEPTHRANGE fitted to {_frameDepthLo:F2}..{_frameDepthHi:F2}{Environment.NewLine}");
                }
                catch (System.IO.IOException) { }
            }
        }
        _frameDepthLo = float.MaxValue;
        _frameDepthHi = float.MinValue;
        _vertices.Clear();
        _indices.Clear();
        _commands.Clear();
    }

    public bool Present(Action<uint, uint, SDL.GPUTextureFormat, IntPtr, int>? capture = null)
    {
        if (!UploadGeometry() || !_context.TryAcquireFrame(out Sdl3GpuDeviceContext.Frame frame, forCapture: capture is not null))
        {
            return false;
        }

        SDL.FColor clearColor = new()
        {
            R = _clearColor.R,
            G = _clearColor.G,
            B = _clearColor.B,
            A = _clearColor.A
        };
        _lastFrameWidth = frame.Width;
        _lastFrameHeight = frame.Height;
        IntPtr renderPass = _context.BeginRenderPass(frame, clearColor);
        if (renderPass == IntPtr.Zero)
        {
            SDL.CancelGPUCommandBuffer(frame.CommandBuffer);
            return false;
        }

        if (_commands.Count > 0)
        {
            SDL.GPUBufferBinding[] vertexBindings = [new() { Buffer = _vertexBuffer, Offset = 0 }];
            SDL.BindGPUVertexBuffers(renderPass, 0, vertexBindings, 1);
            SDL.GPUBufferBinding indexBinding = new()
            {
                Buffer = _indexBuffer,
                Offset = 0
            };
            SDL.BindGPUIndexBuffer(renderPass, in indexBinding, SDL.GPUIndexElementSize.IndexElementSize32Bit);
            // A high-poly model (tens of thousands of triangles, one DrawCommand each -- see
            // SdlGpuSceneRenderer.Models.cs, which doesn't batch by material) used to rebind the pipeline
            // and fragment sampler on every single command even when both were identical to the previous
            // one, since consecutive commands are sorted by paint depth, not grouped by texture, they
            // rarely WERE identical -- but tracking and skipping the redundant bind calls is still a free
            // win (real bind calls have per-call driver overhead independent of geometry size) and every
            // consecutive same-texture/same-pipeline run (there are some) now costs one bind instead of
            // one per triangle. Confirmed via measurement: Phoenix (60,400 triangles) rendered at ~1fps
            // before any of this session's batching-adjacent work.
            IntPtr lastBoundPipeline = IntPtr.Zero;
            IntPtr lastBoundSamplerTexture = IntPtr.Zero;
            ScaleMode lastBoundSamplerScale = (ScaleMode)(-1);
            foreach (DrawCommand command in _commands)
            {
                TextureState textureState = ResolveTexture(command.Texture) ?? ResolveTexture(_whiteTexture)!;
                // Depth-write used to be chosen from `textureState.IsOpaque` alone -- a scan of the
                // TEXTURE's alpha channel, which knows nothing about the material's opacity. A surface
                // whose material is see-through but whose texture image happens to carry no alpha (a JPEG,
                // say) was therefore drawn with depth-write ON and occluded whatever sat behind it.
                //
                // Pooyan is the clear case: its monitor glass is d=0.15 over `2x2black.jpg`, a JPEG with
                // no alpha channel at all. It wrote depth, so the cabinet's own black back wall behind it
                // was depth-rejected and never drawn -- the bezel rendered as the window background
                // (measured at exactly 0.85 x 64 = (54,54,54), the glass blended over nothing) instead of
                // black. Deleting just the glass quad from the .obj and re-rendering brought the wall back
                // as (0,0,0), which is what isolated this to the pipeline choice rather than the geometry.
                // A diffuse map's ALPHA CHANNEL IS NOT OPACITY. Ground-truthed in 3ds Max on two models:
                // centiped's `bezel` and zookeep's cabinet both use a heavily transparent PNG (41% and 47%
                // of texels below half alpha) as their DIFFUSE map, and both materials read
                // `opacity 100.0 / opacityMap NONE` -- 3ds Max renders them fully OPAQUE. It never reads
                // diffuse alpha as transparency unless the opacity slot is itself mapped. Nothing in this
                // corpus maps it: every material dumped reads `opacityMap NONE`, and no `.mtl` we write
                // emits `map_d`.
                //
                // We were deriving see-through-ness from the image's own alpha content instead, which made
                // 37 models' textures wrongly translucent -- almost all of them `bezel.png`. Centipede's
                // reported "side-art wedge over the screen" is exactly this: the bezel centre went
                // transparent and the far side panel's artwork showed through an opening 3ds Max fills with
                // opaque white. Zoo Keeper's reported transparent cabinet panel is the same texture bug.
                //
                // Material-declared translucency (`d` < 1, which is what `command.Translucent` carries) is
                // untouched -- that IS a real opacity statement, and it still blends.
                // KHDEBUG_DIFFUSE_ALPHA_IS_OPACITY=1 restores the old behaviour for A/B comparison.
                bool modelIgnoresTextureAlpha = command.IsModelGeometry &&
                    Environment.GetEnvironmentVariable("KHDEBUG_DIFFUSE_ALPHA_IS_OPACITY") != "1";
                bool drawsAsOpaque = (textureState.IsOpaque || modelIgnoresTextureAlpha) && !command.Translucent;
                // A cutout texture on a non-translucent material is drawn alpha-TESTED with depth writes.
                // Without this it fell into the blended, non-depth-writing path purely because it has an
                // alpha channel, which left its ordering entirely to the CPU paint sort -- and for a decal
                // lying just in front of the panel it decorates, that ordering is a near-tie that can
                // resolve differently from frame to frame. That is the artwork flicker: Aliens' side art
                // (1.04% partial alpha) and Golden Tee's bezel (0.00%) are both pure cutouts. With depth
                // writes the decal wins on depth regardless of draw order, so the result is stable.
                // KHDEBUG_DISABLE_ALPHA_TEST=1 forces the old blended, non-depth-writing path for cutout
                // textures, so a flicker can be measured with and without this without a rebuild.
                bool drawsAsCutout = !drawsAsOpaque && textureState.IsCutout && !command.Translucent
                    && Environment.GetEnvironmentVariable("KHDEBUG_DISABLE_ALPHA_TEST") != "1";
                IntPtr selectedPipeline = command.Pipeline;
                if (command.Pipeline == _pipeline)
                {
                    // KHDEBUG_DISABLE_MODEL_CULLING=1: bypasses backface culling for model geometry only,
                    // for diagnosing whether a visual artifact is a winding-order bug (goes away or changes
                    // shape with culling off) versus a genuine geometry/UV issue (unaffected). Used to
                    // isolate Ms. Pac-Man's/Galaga's marquee Box winding bug (a mirrored-transform winding
                    // fix in the converter) from an unrelated grazing-angle rendering quirk.
                    bool culled = command.IsModelGeometry && Environment.GetEnvironmentVariable("KHDEBUG_DISABLE_MODEL_CULLING") != "1";
                    selectedPipeline = command.Blend == BlendMode.Add
                        ? (drawsAsOpaque ? (culled ? _addPipelineCulled : _addPipeline)
                            : drawsAsCutout ? (culled ? _addCutoutPipelineCulled : _addCutoutPipeline)
                            : (culled ? _addTransparentPipelineCulled : _addTransparentPipeline))
                        : (drawsAsOpaque ? (culled ? _pipelineCulled : _pipeline)
                            : drawsAsCutout ? (culled ? _cutoutPipelineCulled : _cutoutPipeline)
                            : (culled ? _transparentPipelineCulled : _transparentPipeline));
                    if (Environment.GetEnvironmentVariable("KHDEBUG_PIPELINE_TRACE") == "1" &&
                        _tracedTextures.Add(command.Texture))
                    {
                        Console.Error.WriteLine($"TRACE pipeline: texture={command.Texture} {textureState.Width}x{textureState.Height} opaque={textureState.IsOpaque} cutout={textureState.IsCutout} materialTranslucent={command.Translucent} blend={command.Blend} depthWrite={drawsAsOpaque || drawsAsCutout}");
                    }
                }
                else if (!drawsAsOpaque &&
                         _transparentPipelineByPipeline.TryGetValue(command.Pipeline, out IntPtr transparentPipeline))
                {
                    // A promoted global/object shader keeps its fragment logic,
                    // but alpha-bearing geometry must use the shader's matching
                    // no-depth-write pipeline variant.
                    selectedPipeline = transparentPipeline;
                }
                if (selectedPipeline != lastBoundPipeline)
                {
                    SDL.BindGPUGraphicsPipeline(renderPass, selectedPipeline);
                    lastBoundPipeline = selectedPipeline;
                }
                if (command.Uniforms is { Length: > 0 })
                {
                    SDL.PushGPUFragmentUniformData(frame.CommandBuffer, 0, command.Uniforms, (uint)command.Uniforms.Length);
                }
                if (textureState.Texture != lastBoundSamplerTexture || textureState.Scale != lastBoundSamplerScale)
                {
                    SDL.GPUTextureSamplerBinding[] samplerBindings =
                    [
                        new()
                        {
                            Texture = textureState.Texture,
                            Sampler = textureState.Scale == ScaleMode.Nearest ? _samplerNearest : _samplerLinear
                        }
                    ];
                    SDL.BindGPUFragmentSamplers(renderPass, 0, samplerBindings, 1);
                    lastBoundSamplerTexture = textureState.Texture;
                    lastBoundSamplerScale = textureState.Scale;
                }
                SDL.DrawGPUIndexedPrimitives(
                    renderPass,
                    (uint)command.IndexCount,
                    1,
                    (uint)command.FirstIndex,
                    command.FirstVertex,
                    0);
            }
        }

        return _context.EndFrame(frame, renderPass, capture);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        SDL.WaitForGPUIdle(_context.Device);
        foreach (KeyValuePair<IntPtr, TextureState> pair in Textures.Where(pair => ReferenceEquals(pair.Value.Owner, this)).ToArray())
        {
            DestroyTexture(pair.Key);
        }
        ReleaseBuffers();
        foreach (IntPtr transparentPipeline in _transparentPipelineByPipeline.Values)
        {
            if (transparentPipeline != IntPtr.Zero)
            {
                SDL.ReleaseGPUGraphicsPipeline(_context.Device, transparentPipeline);
            }
        }
        _transparentPipelineByPipeline.Clear();
        if (_pipeline != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(_context.Device, _pipeline);
        }

        if (_transparentPipeline != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(_context.Device, _transparentPipeline);
        }

        if (_addPipeline != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(_context.Device, _addPipeline);
        }

        if (_addTransparentPipeline != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(_context.Device, _addTransparentPipeline);
        }

        if (_cutoutPipeline != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(_context.Device, _cutoutPipeline);
        }

        if (_cutoutPipelineCulled != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(_context.Device, _cutoutPipelineCulled);
        }

        if (_addCutoutPipeline != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(_context.Device, _addCutoutPipeline);
        }

        if (_addCutoutPipelineCulled != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(_context.Device, _addCutoutPipelineCulled);
        }

        if (_pipelineCulled != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(_context.Device, _pipelineCulled);
        }

        if (_transparentPipelineCulled != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(_context.Device, _transparentPipelineCulled);
        }

        if (_addPipelineCulled != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(_context.Device, _addPipelineCulled);
        }

        if (_addTransparentPipelineCulled != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(_context.Device, _addTransparentPipelineCulled);
        }

        if (_samplerLinear != IntPtr.Zero)
        {
            SDL.ReleaseGPUSampler(_context.Device, _samplerLinear);
        }

        if (_samplerNearest != IntPtr.Zero)
        {
            SDL.ReleaseGPUSampler(_context.Device, _samplerNearest);
        }

        if (_selfHandle.IsAllocated)
        {
            _selfHandle.Free();
        }
    }

    public static bool SetRenderDrawBlendMode(IntPtr renderer, BlendMode mode)
    {
        Sdl3GpuDraw? canvas = Resolve(renderer);
        if (canvas is null)
        {
            return false;
        }

        canvas._drawBlend = mode;
        return true;
    }

    public static bool SetRenderDrawColor(IntPtr renderer, byte r, byte g, byte b, byte a)
    {
        Sdl3GpuDraw? canvas = Resolve(renderer);
        if (canvas is null)
        {
            return false;
        }

        canvas._drawColor = new FColor { R = r / 255f, G = g / 255f, B = b / 255f, A = a / 255f };
        return true;
    }

    public static bool SetRenderScale(IntPtr renderer, float x, float y)
    {
        Sdl3GpuDraw? canvas = Resolve(renderer);
        if (canvas is null)
        {
            return false;
        }

        canvas._scaleX = x;
        canvas._scaleY = y;
        return true;
    }
    public static bool RenderClear(IntPtr renderer)
    {
        Sdl3GpuDraw? canvas = Resolve(renderer);
        if (canvas is null)
        {
            return false;
        }

        canvas._clearColor = canvas._drawColor;
        return true;
    }
    public static bool FlushRenderer(IntPtr renderer) => Resolve(renderer) is not null;
    public static bool SetGPURenderState(IntPtr renderer, IntPtr state) => Resolve(renderer) is not null;
    public static string GetError() => SDL.GetError();
    // How many logical (scene) units one output pixel spans, from the last presented frame. The scene is
    // laid out at the configured resolution and scaled to the window, so at 1920x1080 logical in a 1280x720
    // window a one-unit-wide quad is only 0.67px wide and rasterizes as a dashed line. Thin-line drawing
    // can widen itself by this factor to stay exactly one pixel wide. 1 until the first frame is shown.
    public static float GetLogicalUnitsPerPixel(IntPtr renderer)
    {
        Sdl3GpuDraw? canvas = Resolve(renderer);
        if (canvas is null || canvas._lastFrameWidth == 0 || canvas._lastFrameHeight == 0)
        {
            return 1.0f;
        }

        return Math.Max(canvas._width / canvas._lastFrameWidth, canvas._height / canvas._lastFrameHeight);
    }

    public static void SetNextDepth(IntPtr renderer, float depth)
    {
        Sdl3GpuDraw? canvas = Resolve(renderer);
        if (canvas is not null)
        {
            canvas._nextDepth = Math.Clamp(depth, 0.001f, 0.998f);
        }
    }
    public static bool RenderGeometry(IntPtr renderer, IntPtr texture, Vertex[] vertices, int[]? indices, int numIndices)
    {
        Sdl3GpuDraw? canvas = Resolve(renderer);
        if (canvas is null || vertices.Length == 0)
        {
            return false;
        }
        // A caller that already built an exactly-sized array (numIndices == indices.Length -- the common
        // case for a batched model draw, see SdlGpuSceneRenderer.Models.cs's DrawModelRenderTriangleBatch/
        // DrawModelRenderTriangleFlatBatch) doesn't need Take(...).ToArray()'s defensive copy; that copy
        // used to run unconditionally, doubling the allocation+copy cost of every batched draw for no
        // reason (the array was already exactly what's needed).
        int[] actualIndices = indices is null
            ? Enumerable.Range(0, vertices.Length).ToArray()
            : numIndices == indices.Length ? indices : indices.Take(numIndices).ToArray();
        canvas.Record(texture, vertices, actualIndices);
        return true;
    }

    public static bool RenderGeometry(IntPtr renderer, IntPtr texture, Vertex[] vertices, int numVertices, int[]? indices, int numIndices)
        => RenderGeometry(renderer, texture, numVertices == vertices.Length ? vertices : vertices.Take(numVertices).ToArray(), indices, numIndices);

    public static bool RenderLine(IntPtr renderer, float x1, float y1, float x2, float y2)
        => RenderLine(renderer, new FPoint { X = x1, Y = y1 }, new FPoint { X = x2, Y = y2 });
    public static bool RenderLine(IntPtr renderer, FPoint a, FPoint b)
    {
        Sdl3GpuDraw? canvas = Resolve(renderer);
        if (canvas is null)
        {
            return false;
        }

        Vector2 start = new(a.X, a.Y);
        Vector2 end = new(b.X, b.Y);
        Vector2 delta = end - start;
        if (delta.LengthSquared() < 0.0001f)
        {
            delta = Vector2.UnitX;
        }

        Vector2 normal = Vector2.Normalize(new Vector2(-delta.Y, delta.X)) * 0.5f;
        Vertex[] vertices =
        [
            canvas.MakeVertex(start + normal), canvas.MakeVertex(end + normal),
            canvas.MakeVertex(end - normal), canvas.MakeVertex(start - normal)
        ];
        canvas.Record(IntPtr.Zero, vertices, [0, 1, 2, 0, 2, 3]);
        return true;
    }
    public static bool RenderLines(IntPtr renderer, FPoint[] points, int count)
    {
        for (int i = 1; i < Math.Min(count, points.Length); i++)
        {
            RenderLine(renderer, points[i - 1], points[i]);
        }

        return true;
    }
    public static bool RenderRect(IntPtr renderer, ref FRect rect)
    {
        RenderLine(renderer, rect.X, rect.Y, rect.X + rect.W, rect.Y);
        RenderLine(renderer, rect.X + rect.W, rect.Y, rect.X + rect.W, rect.Y + rect.H);
        RenderLine(renderer, rect.X + rect.W, rect.Y + rect.H, rect.X, rect.Y + rect.H);
        return RenderLine(renderer, rect.X, rect.Y + rect.H, rect.X, rect.Y);
    }
    public static bool RenderFillRect(IntPtr renderer, ref FRect rect)
    {
        Sdl3GpuDraw? canvas = Resolve(renderer);
        if (canvas is null)
        {
            return false;
        }

        Vertex[] vertices =
        [
            canvas.MakeVertex(new(rect.X, rect.Y)), canvas.MakeVertex(new(rect.X + rect.W, rect.Y)),
            canvas.MakeVertex(new(rect.X + rect.W, rect.Y + rect.H)), canvas.MakeVertex(new(rect.X, rect.Y + rect.H))
        ];
        canvas.Record(IntPtr.Zero, vertices, [0, 1, 2, 0, 2, 3]);
        return true;
    }
    public static bool RenderTexture(IntPtr renderer, IntPtr texture, IntPtr source, ref FRect destination)
        => RenderTextureRotated(renderer, texture, source, ref destination, 0, IntPtr.Zero, FlipMode.None);
    public static bool RenderTextureRotated(IntPtr renderer, IntPtr texture, IntPtr source, ref FRect destination, double angle, ref FPoint center, FlipMode flip)
        => RenderTextureRotated(renderer, texture, source, ref destination, angle, center, flip);
    private static bool RenderTextureRotated(IntPtr renderer, IntPtr texture, IntPtr source, ref FRect destination, double angle, object centerValue, FlipMode flip)
    {
        Sdl3GpuDraw? canvas = Resolve(renderer);
        TextureState? state = ResolveTexture(texture);
        if (canvas is null || state is null)
        {
            return false;
        }

        FPoint center = centerValue is FPoint point ? point : new FPoint { X = destination.W / 2, Y = destination.H / 2 };
        Vector2 pivot = new(destination.X + center.X, destination.Y + center.Y);
        Vector2[] positions =
        [
            new(destination.X, destination.Y), new(destination.X + destination.W, destination.Y),
            new(destination.X + destination.W, destination.Y + destination.H), new(destination.X, destination.Y + destination.H)
        ];
        if (Math.Abs(angle) > 0.001)
        {
            float radians = (float)(angle * Math.PI / 180.0);
            for (int i = 0; i < positions.Length; i++)
            {
                positions[i] = Vector2.Transform(positions[i] - pivot, Matrix3x2.CreateRotation(radians)) + pivot;
            }
        }
        float left = flip == FlipMode.Horizontal ? 1 : 0;
        float right = flip == FlipMode.Horizontal ? 0 : 1;
        // Record applies the texture modulation exactly once. Supplying the
        // modulation here as vertex color as well squared colored text/images.
        FColor color = new()
        {
            R = 1f,
            G = 1f,
            B = 1f,
            A = 1f
        };
        Vertex[] vertices =
        [
            MakeVertex(positions[0], color, left, 0), MakeVertex(positions[1], color, right, 0),
            MakeVertex(positions[2], color, right, 1), MakeVertex(positions[3], color, left, 1)
        ];
        canvas.Record(texture, vertices, [0, 1, 2, 0, 2, 3]);
        return true;
    }

    public static IntPtr CreateTexture(IntPtr renderer, PixelFormat format, TextureAccess access, int width, int height)
    {
        Sdl3GpuDraw? canvas = Resolve(renderer);
        return canvas?.CreateTexture(width, height, IntPtr.Zero, width * 4) ?? IntPtr.Zero;
    }

    public static bool UpdateTexture(IntPtr texture, IntPtr rect, IntPtr pixels, int pitch)
    {
        TextureState? state = ResolveTexture(texture);
        return state is not null && state.Owner.UploadTexture(state, pixels, pitch);
    }

    public static void DestroyTexture(IntPtr texture)
    {
        if (!Textures.TryRemove(texture, out TextureState? state))
        {
            return;
        }

        SDL.ReleaseGPUTexture(state.Owner._context.Device, state.Texture);
    }

    public static bool GetTextureSize(IntPtr texture, out float width, out float height)
    {
        TextureState? state = ResolveTexture(texture);
        width = state?.Width ?? 0;
        height = state?.Height ?? 0;
        return state is not null;
    }

    public static bool SetTextureAlphaMod(IntPtr texture, byte alpha)
    {
        TextureState? s = ResolveTexture(texture);
        if (s is null)
        {
            return false;
        }
        s.A = alpha;
        return true;
    }

    public static bool SetTextureColorMod(IntPtr texture, byte r, byte g, byte b)
    {
        TextureState? s = ResolveTexture(texture);
        if (s is null)
        {
            return false;
        }

        s.R = r;
        s.G = g;
        s.B = b;
        return true;
    }
    public static bool SetTextureScaleMode(IntPtr texture, ScaleMode mode)
    {
        TextureState? s = ResolveTexture(texture);
        if (s is null)
        {
            return false;
        }

        s.Scale = mode;
        return true;
    }
    public static bool SetTextureBlendMode(IntPtr texture, BlendMode mode)
    {
        TextureState? state = ResolveTexture(texture);
        if (state is null)
        {
            return false;
        }

        state.Blend = mode;
        return true;
    }
    public static void DestroySurface(IntPtr surface) => SDL.DestroySurface(surface);
    public static IntPtr CreateTextureFromSurface(IntPtr renderer, IntPtr surface)
    {
        Sdl3GpuDraw? canvas = Resolve(renderer);
        if (canvas is null || surface == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        IntPtr converted = SDL.ConvertSurface(surface, SDL.PixelFormat.ARGB8888);
        if (converted == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        try
        {
            SDL.Surface info = Marshal.PtrToStructure<SDL.Surface>(converted);
            return canvas.CreateTexture(info.Width, info.Height, info.Pixels, info.Pitch);
        }
        finally { SDL.DestroySurface(converted); }
    }
    public static bool RenderDebugText(IntPtr renderer, float x, float y, string text) => true;

    private Vertex MakeVertex(Vector2 position) => MakeVertex(position, _drawColor, 0, 0);
    private static Vertex MakeVertex(Vector2 position, FColor color, float u, float v)
        => new()
        {
            Position = new FPoint { X = position.X, Y = position.Y },
            Color = color,
            TexCoord = new FPoint { X = u, Y = v }
        };

    private static float _frameDepthLo = float.MaxValue;
    private static float _frameDepthHi = float.MinValue;

    private void Record(IntPtr texture, Vertex[] vertices, int[] indices)
    {
        int firstVertex = _vertices.Count;
        int firstIndex = _indices.Count;
        float serialDepth = Math.Max(0.01f, 0.999f - (++_drawSerial * 0.000001f));
        float commandDepth = _nextDepth ?? serialDepth;
        _nextDepth = null;
        TextureState? textureState = ResolveTexture(texture);
        float minimumAlpha = 1f;
        foreach (Vertex vertex in vertices)
        {
            FColor c = vertex.Color;
            if (textureState is not null)
            {
                c.R *= textureState.R / 255f;
                c.G *= textureState.G / 255f;
                c.B *= textureState.B / 255f;
                c.A *= textureState.A / 255f;
            }
            minimumAlpha = Math.Min(minimumAlpha, c.A);
            float ndcX = ((vertex.Position.X * _scaleX) / _width * 2f) - 1f;
            float ndcY = 1f - ((vertex.Position.Y * _scaleY) / _height * 2f);
            float perspectiveW = vertex.Depth > 0f ? Math.Max(0.001f, vertex.Depth) : 1f;
            float rasterDepth = Math.Max(0.001f, vertex.Depth - Math.Max(0f, vertex.DepthBias));
            float depth = vertex.Depth > 0f
                ? ModelDepthProjection.Project(rasterDepth)
                : commandDepth;
            _vertices.Add(new GpuVertex
            {
                // Model vertices carry camera depth in W. Multiplying the already
                // projected screen position and Z by W preserves the CPU projection
                // after the perspective divide while enabling perspective-correct UVs.
                Position = new Vector4(ndcX * perspectiveW, ndcY * perspectiveW, depth * perspectiveW, perspectiveW),
                Color = new Vector4(c.R, c.G, c.B, c.A),
                TexCoord = new Vector2(vertex.TexCoord.X, vertex.TexCoord.Y)
            });
        }
        // Track the camera-distance span of this frame's model geometry so the next frame's depth mapping
        // can be fitted to it -- see ModelDepthProjection.SetRange for why a fixed 1..10000 range made
        // small gaps collapse to identical depth values.
        if (vertices.Length > 0 && vertices[0].Depth > 0f)
        {
            foreach (Vertex probe in vertices)
            {
                if (probe.Depth <= 0f)
                {
                    continue;
                }

                _frameDepthLo = Math.Min(_frameDepthLo, probe.Depth);
                _frameDepthHi = Math.Max(_frameDepthHi, probe.Depth);
            }
        }
        BlendMode blend = textureState?.Blend ?? _drawBlend;
        // Same signal used per-vertex above (vertex.Depth > 0f) to tell model geometry apart from UI/text/
        // icon quads, which never set a real depth. A single Record() call's vertices come from one
        // homogeneous source, so checking the first vertex is enough.
        bool isModelGeometry = vertices.Length > 0 && vertices[0].Depth > 0f;
        // Only model geometry. UI/text/icon quads legitimately fade in and out, and their ordering is
        // already handled by the serial depth above rather than by real depth testing, so leaving their
        // pipeline choice exactly as it was keeps this change scoped to 3D surfaces.
        bool translucent = isModelGeometry && minimumAlpha < ModelTranslucentAlphaThreshold;
        IntPtr commandTexture = texture == IntPtr.Zero ? _whiteTexture : texture;
        IntPtr commandPipeline = _activePipeline == IntPtr.Zero ? _pipeline : _activePipeline;

        // Append to the previous command when nothing Present() decides per command would differ. The
        // procedural shape primitives draw one RenderLine per scanline and per outline segment, so a single
        // shaded sphere or cone arrived here as hundreds of separate records -- the shapes skin issued
        // ~18,700 GPU draws a frame and spent most of its frame time submitting them. Merging changes no
        // pixels: every vertex already carries its own depth (the per-record serial depth is baked in
        // above), and a GPU draw rasterizes, depth-tests, and blends its primitives in submission order,
        // exactly as the separate draws did. KHDEBUG_DISABLE_DRAW_MERGE=1 restores one draw per record for
        // A/B comparison.
        if (_mergeCommands && _commands.Count > 0)
        {
            DrawCommand previous = _commands[^1];
            if (previous.Texture == commandTexture &&
                previous.Pipeline == commandPipeline &&
                previous.Blend == blend &&
                previous.IsModelGeometry == isModelGeometry &&
                previous.Translucent == translucent &&
                previous.FirstIndex + previous.IndexCount == firstIndex &&
                UniformsEqual(previous.Uniforms, _activeFragmentUniforms))
            {
                // Indices are relative to their command's FirstVertex, so rebase this record's indices onto
                // the previous command's vertex base.
                int rebase = firstVertex - previous.FirstVertex;
                foreach (int index in indices)
                {
                    _indices.Add((uint)(index + rebase));
                }

                _commands[^1] = previous with
                {
                    IndexCount = previous.IndexCount + indices.Length
                };
                return;
            }
        }

        foreach (int index in indices)
        {
            _indices.Add((uint)index);
        }

        _commands.Add(new DrawCommand(
            firstIndex,
            indices.Length,
            firstVertex,
            commandTexture,
            commandPipeline,
            _activeFragmentUniforms?.ToArray(),
            blend,
            isModelGeometry,
            translucent));
    }

    private static bool UniformsEqual(byte[]? left, byte[]? right)
    {
        if (left is null || left.Length == 0)
        {
            return right is null || right.Length == 0;
        }

        return right is not null && left.AsSpan().SequenceEqual(right);
    }

    private bool InitializeGpuResources()
    {
        _samplerLinear = CreateSampler(SDL.GPUFilter.Linear);
        _samplerNearest = CreateSampler(SDL.GPUFilter.Nearest);
        _whiteTexture = CreateTexture(1, 1, IntPtr.Zero, 4);
        byte[] white = [255, 255, 255, 255];
        GCHandle whiteHandle = GCHandle.Alloc(white, GCHandleType.Pinned);
        try
        {
            if (!UpdateTexture(_whiteTexture, IntPtr.Zero, whiteHandle.AddrOfPinnedObject(), 4))
            {
                return false;
            }
        }
        finally { whiteHandle.Free(); }
        _pipeline = CreatePipeline(IntPtr.Zero, enableDepthWrite: true, BlendMode.Blend);
        // Alpha-bearing overlays still depth-test against opaque cabinet
        // geometry, but must not populate the depth buffer themselves. Writing
        // their depth made coplanar side art and monitor layers suppress one
        // another as the model rotated.
        _transparentPipeline = CreatePipeline(IntPtr.Zero, enableDepthWrite: false, BlendMode.Blend);
        _addPipeline = CreatePipeline(IntPtr.Zero, enableDepthWrite: true, BlendMode.Add);
        _addTransparentPipeline = CreatePipeline(IntPtr.Zero, enableDepthWrite: false, BlendMode.Add);
        _cutoutPipeline = CreatePipeline(IntPtr.Zero, enableDepthWrite: true, BlendMode.Blend, alphaTest: true);
        _cutoutPipelineCulled = CreatePipeline(IntPtr.Zero, enableDepthWrite: true, BlendMode.Blend, cull: true, alphaTest: true);
        _addCutoutPipeline = CreatePipeline(IntPtr.Zero, enableDepthWrite: true, BlendMode.Add, alphaTest: true);
        _addCutoutPipelineCulled = CreatePipeline(IntPtr.Zero, enableDepthWrite: true, BlendMode.Add, cull: true, alphaTest: true);
        _pipelineCulled = CreatePipeline(IntPtr.Zero, enableDepthWrite: true, BlendMode.Blend, cull: true);
        _transparentPipelineCulled = CreatePipeline(IntPtr.Zero, enableDepthWrite: false, BlendMode.Blend, cull: true);
        _addPipelineCulled = CreatePipeline(IntPtr.Zero, enableDepthWrite: true, BlendMode.Add, cull: true);
        _addTransparentPipelineCulled = CreatePipeline(IntPtr.Zero, enableDepthWrite: false, BlendMode.Add, cull: true);
        _activePipeline = _pipeline;
        _defaultPipeline = _pipeline;
        return _samplerLinear != IntPtr.Zero && _samplerNearest != IntPtr.Zero && _whiteTexture != IntPtr.Zero &&
            _pipelineCulled != IntPtr.Zero && _transparentPipelineCulled != IntPtr.Zero &&
            _addPipelineCulled != IntPtr.Zero && _addTransparentPipelineCulled != IntPtr.Zero &&
            _pipeline != IntPtr.Zero && _transparentPipeline != IntPtr.Zero && _addPipeline != IntPtr.Zero && _addTransparentPipeline != IntPtr.Zero;
    }

    private IntPtr CreateSampler(SDL.GPUFilter filter, SDL.GPUSamplerAddressMode addressMode = SDL.GPUSamplerAddressMode.ClampToEdge)
    {
        SDL.GPUSamplerCreateInfo info = new()
        {
            MinFilter = filter,
            MagFilter = filter,
            MipmapMode = SDL.GPUSamplerMipmapMode.Nearest,
            AddressModeU = addressMode,
            AddressModeV = addressMode,
            AddressModeW = addressMode
        };
        return SDL.CreateGPUSampler(_context.Device, in info);
    }

    private IntPtr CreatePipeline(IntPtr suppliedFragmentShader, bool enableDepthWrite = true, BlendMode blendMode = BlendMode.Blend, bool cull = false, bool alphaTest = false)
    {
        const string vs = "struct I{float4 p:TEXCOORD0;float4 c:TEXCOORD1;float2 u:TEXCOORD2;};struct O{float4 p:SV_Position;float4 c:COLOR0;float2 u:TEXCOORD0;};O main(I i){O o;o.p=i.p;o.c=i.c;o.u=i.u;return o;}";
        const string ps = "Texture2D<float4> T:register(t0,space2);SamplerState S:register(s0,space2);struct I{float4 c:COLOR0;float2 u:TEXCOORD0;};float4 main(I i):SV_Target0{float4 o=T.Sample(S,i.u)*i.c;clip(o.a-0.0039);return o;}";
        // Alpha-test variant: cut at half alpha so a cutout texture's hole is a real hole in the depth
        // buffer too, rather than a fully-transparent texel that still writes depth.
        const string psAlphaTest = "Texture2D<float4> T:register(t0,space2);SamplerState S:register(s0,space2);struct I{float4 c:COLOR0;float2 u:TEXCOORD0;};float4 main(I i):SV_Target0{float4 o=T.Sample(S,i.u)*i.c;clip(o.a-0.5);return o;}";
        IntPtr vertexShader = CompileShader(vs, ShaderCross.ShaderStage.Vertex);
        IntPtr fragmentShader = suppliedFragmentShader != IntPtr.Zero
            ? suppliedFragmentShader
            : CompileShader(alphaTest ? psAlphaTest : ps, ShaderCross.ShaderStage.Fragment);
        if (vertexShader == IntPtr.Zero || fragmentShader == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        SDL.GPUVertexBufferDescription[] buffers = [new() { Slot = 0, Pitch = (uint)Marshal.SizeOf<GpuVertex>(), InputRate = SDL.GPUVertexInputRate.Vertex }];
        SDL.GPUVertexAttribute[] attributes =
        [
            new() { Location = 0, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float4, Offset = 0 },
            new() { Location = 1, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float4, Offset = 16 },
            new() { Location = 2, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float2, Offset = 32 }
        ];
        SDL.GPUColorTargetDescription[] targets = [new()
        {
            Format = _context.ColorFormat,
            BlendState = new SDL.GPUColorTargetBlendState
            {
                SrcColorBlendFactor = SDL.GPUBlendFactor.SrcAlpha,
                DstColorBlendFactor = blendMode == BlendMode.Add
                    ? SDL.GPUBlendFactor.One
                    : SDL.GPUBlendFactor.OneMinusSrcAlpha,
                ColorBlendOp = SDL.GPUBlendOp.Add,
                SrcAlphaBlendFactor = SDL.GPUBlendFactor.One,
                DstAlphaBlendFactor = SDL.GPUBlendFactor.OneMinusSrcAlpha,
                AlphaBlendOp = SDL.GPUBlendOp.Add,
                EnableBlend = true
            }
        }];
        GCHandle bh = GCHandle.Alloc(buffers, GCHandleType.Pinned), ah = GCHandle.Alloc(attributes, GCHandleType.Pinned), th = GCHandle.Alloc(targets, GCHandleType.Pinned);
        try
        {
            SDL.GPUGraphicsPipelineCreateInfo info = new()
            {
                VertexShader = vertexShader,
                FragmentShader = fragmentShader,
                VertexInputState = new SDL.GPUVertexInputState { VertexBufferDescriptions = bh.AddrOfPinnedObject(), NumVertexBuffers = 1, VertexAttributes = ah.AddrOfPinnedObject(), NumVertexAttributes = 3 },
                PrimitiveType = SDL.GPUPrimitiveType.TriangleList,
                RasterizerState = new SDL.GPURasterizerState { FillMode = SDL.GPUFillMode.Fill, CullMode = cull ? SDL.GPUCullMode.Back : SDL.GPUCullMode.None, FrontFace = SDL.GPUFrontFace.CounterClockwise, EnableDepthClip = true },
                DepthStencilState = new SDL.GPUDepthStencilState { CompareOp = SDL.GPUCompareOp.LessOrEqual, EnableDepthTest = true, EnableDepthWrite = enableDepthWrite },
                TargetInfo = new SDL.GPUGraphicsPipelineTargetInfo { ColorTargetDescriptions = th.AddrOfPinnedObject(), NumColorTargets = 1, DepthStencilFormat = _context.DepthFormat, HasDepthStencilTarget = true }
            };
            return SDL.CreateGPUGraphicsPipeline(_context.Device, in info);
        }
        finally
        {
            bh.Free();
            ah.Free();
            th.Free();
            SDL.ReleaseGPUShader(_context.Device, vertexShader);
            if (suppliedFragmentShader == IntPtr.Zero)
            {
                SDL.ReleaseGPUShader(_context.Device, fragmentShader);
            }
        }
    }

    private IntPtr CompileShader(string source, ShaderCross.ShaderStage stage)
    {
        if (!ShaderCrossLibrary.Init())
        {
            return IntPtr.Zero;
        }

        IntPtr spirv = HlslSpirvCache.GetSpirv(source, stage, out UIntPtr size);
        if (spirv == IntPtr.Zero)
        {
            _logWarning($"Built-in {stage} shader unavailable: {HlslSpirvCache.DescribeFailure()}");
            return IntPtr.Zero;
        }
        IntPtr metadataPointer = ShaderCross.ReflectGraphicsSPIRV(spirv, size, 0);
        if (metadataPointer == IntPtr.Zero)
        {
            SDL.Free(spirv);
            return IntPtr.Zero;
        }
        try
        {
            ShaderCross.GraphicsShaderMetadata metadata = Marshal.PtrToStructure<ShaderCross.GraphicsShaderMetadata>(metadataPointer);
            ShaderCross.SPIRVInfo info = new()
            {
                ByteCode = spirv,
                ByteCodeSize = size,
                ManagedEntrypoint = "main",
                ShaderStage = stage
            };
            ShaderCross.GraphicsShaderResourceInfo resources = metadata.ResourceInfo;
            return ShaderCross.CompileGraphicsShaderFromSPIRV(_context.Device, ref info, ref resources, 0);
        }
        finally { SDL.Free(metadataPointer); SDL.Free(spirv); }
    }

    private IntPtr CreateTexture(int width, int height, IntPtr pixels, int pitch)
    {
        SDL.GPUTextureCreateInfo info = new()
        {
            Type = SDL.GPUTextureType.TextureType2D,
            Format = SDL.GPUTextureFormat.B8G8R8A8Unorm,
            Usage = SDL.GPUTextureUsageFlags.Sampler,
            Width = (uint)Math.Max(1, width),
            Height = (uint)Math.Max(1, height),
            LayerCountOrDepth = 1,
            NumLevels = 1,
            SampleCount = SDL.GPUSampleCount.SampleCount1
        };
        IntPtr texture = SDL.CreateGPUTexture(_context.Device, in info);
        if (texture == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        TextureState state = new()
        {
            Owner = this,
            Texture = texture,
            Width = width,
            Height = height
        };
        Textures[texture] = state;
        if (pixels != IntPtr.Zero && !UploadTexture(state, pixels, pitch))
        {
            DestroyTexture(texture);
            return IntPtr.Zero;
        }
        return texture;
    }

    // On Direct3D 12, rows in the transfer buffer start every UploadRowAlignment bytes. D3D12 requires 256: given
    // rows that are not, SDL's D3D12 backend creates a second buffer for every upload and copies the image into it
    // row by row, reading back from upload memory, which is very slow to read (38 ms for one 1012x1000 texture).
    // Only there: SDL 3.2's Metal backend (METAL_UploadToTexture) ignores pixels_per_row and reads the rows at the
    // image's own width, so padded rows shear every image whose row isn't already a multiple of 256 bytes (seen on
    // an Apple Silicon Mac: text and images streaked while movie frames, uploaded unpadded, were right). Later SDL
    // honours pixels_per_row, but unpadded rows are correct on every backend and version.
    private const int UploadRowAlignment = 256;

    private bool? _padUploadRows;

    private bool PadUploadRows => _padUploadRows ??=
        string.Equals(SDL.GetGPUDeviceDriver(_context.Device), "direct3d12", StringComparison.OrdinalIgnoreCase);

    private bool UploadTexture(TextureState state, IntPtr pixels, int pitch)
    {
        uint size = (uint)(pitch * state.Height);
        int rowBytes = state.Width * 4;
        int transferPitch = PadUploadRows
            ? (rowBytes + UploadRowAlignment - 1) / UploadRowAlignment * UploadRowAlignment
            : rowBytes;
        SDL.GPUTransferBufferCreateInfo transferInfo = new()
        {
            Usage = SDL.GPUTransferBufferUsage.Upload,
            Size = (uint)(transferPitch * state.Height)
        };
        IntPtr transfer = SDL.CreateGPUTransferBuffer(_context.Device, in transferInfo);
        if (transfer == IntPtr.Zero)
        {
            return false;
        }

        IntPtr mapped = SDL.MapGPUTransferBuffer(_context.Device, transfer, false);
        if (mapped == IntPtr.Zero)
        {
            SDL.ReleaseGPUTransferBuffer(_context.Device, transfer);
            return false;
        }
        byte[] uploadBytes = new byte[size];
        Marshal.Copy(pixels, uploadBytes, 0, (int)size);
        state.PixelsOpaque = true;
        bool alphaTraceEnabled = Environment.GetEnvironmentVariable("KHDEBUG_ALPHA_TRACE") == "1";
        if (alphaTraceEnabled)
        {
            Console.Error.WriteLine($"TRACE upload texture={state.Texture} {state.Width}x{state.Height} pitch={pitch} size={size} firstBytes={string.Join(",", uploadBytes.Take(16))}");
        }
        int alphaTraceLogged = 0;
        // Model rendering only gets real per-pixel GPU depth testing (EnableDepthWrite) for textures this
        // scan calls opaque -- everything else falls back to the CPU painter's-algorithm sort for ordering
        // (see Present() above and CompareModelRenderTrianglesForPaint in SdlGpuSceneRenderer.Models.cs).
        // A single incidentally-non-255 alpha byte (sub-pixel resampling/rounding noise at a resized or
        // re-encoded texture's edge, not real intended transparency) used to disqualify an otherwise fully
        // opaque texture from real depth testing entirely. Tolerate near-255 noise (>=250) as opaque while
        // still correctly treating genuine transparency (verified on Aliens' side-art decals, which have
        // deliberate alpha=0 background pixels -- far below this threshold, still correctly non-opaque) as
        // needing the blended, non-depth-writing pipeline.
        const byte opaqueAlphaThreshold = 250;
        // Alongside "is it fully opaque", measure how much of the alpha is an intermediate value. A decal
        // cut out of a solid sheet is ~all 0 or ~all 255 with only an anti-aliased edge in between; a
        // genuinely translucent surface (glass, a tinted bezel) has a large partial population. Only the
        // former can be alpha-TESTED, which is what lets it keep normal depth writes -- see IsCutout.
        long partialAlphaPixels = 0, totalAlphaPixels = 0;
        for (int offset = 3; offset < uploadBytes.Length; offset += 4)
        {
            totalAlphaPixels++;
            if (uploadBytes[offset] > 8 && uploadBytes[offset] < opaqueAlphaThreshold)
            {
                partialAlphaPixels++;
            }

            if (alphaTraceEnabled && uploadBytes[offset] < opaqueAlphaThreshold && alphaTraceLogged < 10)
            {
                int pixelIndex = offset / 4;
                Console.Error.WriteLine($"TRACE non-opaque byte at offset={offset} pixel=({pixelIndex % state.Width},{pixelIndex / state.Width}) value={uploadBytes[offset]} rgb=({uploadBytes[offset - 3]},{uploadBytes[offset - 2]},{uploadBytes[offset - 1]})");
                alphaTraceLogged++;
            }
            if (uploadBytes[offset] < opaqueAlphaThreshold)
            {
                state.PixelsOpaque = false;
            }
        }
        // 2% of the image allowed as anti-aliased fringe. Measured across this corpus's real textures:
        // Aliens' side art is 1.04% partial, Golden Tee's bezel is 0.00%, while Centipede's genuinely soft
        // bezel is 41.97% -- the two populations are three orders of magnitude apart, so nothing sits near
        // this boundary and it is not a tuned value.
        state.PixelsCutout = !state.PixelsOpaque && totalAlphaPixels > 0 && partialAlphaPixels * 50 < totalAlphaPixels;
        if (transferPitch == pitch)
        {
            Marshal.Copy(uploadBytes, 0, mapped, (int)size);
        }
        else
        {
            for (int row = 0; row < state.Height; row++)
            {
                Marshal.Copy(uploadBytes, row * pitch, mapped + (row * transferPitch), Math.Min(rowBytes, pitch));
            }
        }

        SDL.UnmapGPUTransferBuffer(_context.Device, transfer);
        IntPtr command = SDL.AcquireGPUCommandBuffer(_context.Device);
        IntPtr copy = SDL.BeginGPUCopyPass(command);
        SDL.GPUTextureTransferInfo source = new()
        {
            TransferBuffer = transfer,
            PixelsPerRow = (uint)(transferPitch / 4),
            RowsPerLayer = (uint)state.Height
        };
        SDL.GPUTextureRegion destination = new()
        {
            Texture = state.Texture,
            W = (uint)state.Width,
            H = (uint)state.Height,
            D = 1
        };
        SDL.UploadToGPUTexture(copy, in source, in destination, false);
        SDL.EndGPUCopyPass(copy);
        bool submitted = SDL.SubmitGPUCommandBuffer(command);
        SDL.ReleaseGPUTransferBuffer(_context.Device, transfer);
        return submitted;
    }

    private bool UploadGeometry()
    {
        if (_vertices.Count == 0)
        {
            return true;
        }

        byte[] vertexBytes = MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(_vertices)).ToArray();
        byte[] indexBytes = MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(_indices)).ToArray();
        if (!EnsureBuffers((uint)vertexBytes.Length, (uint)indexBytes.Length))
        {
            return false;
        }

        uint totalSize = (uint)(vertexBytes.Length + indexBytes.Length);
        SDL.GPUTransferBufferCreateInfo transferInfo = new()
        {
            Usage = SDL.GPUTransferBufferUsage.Upload,
            Size = totalSize
        };
        IntPtr transfer = SDL.CreateGPUTransferBuffer(_context.Device, in transferInfo);
        IntPtr mapped = SDL.MapGPUTransferBuffer(_context.Device, transfer, false);
        Marshal.Copy(vertexBytes, 0, mapped, vertexBytes.Length);
        Marshal.Copy(indexBytes, 0, mapped + vertexBytes.Length, indexBytes.Length);
        SDL.UnmapGPUTransferBuffer(_context.Device, transfer);
        IntPtr command = SDL.AcquireGPUCommandBuffer(_context.Device);
        IntPtr copy = SDL.BeginGPUCopyPass(command);
        SDL.GPUTransferBufferLocation vertexSource = new()
        {
            TransferBuffer = transfer,
            Offset = 0
        };
        SDL.GPUBufferRegion vertexDestination = new()
        {
            Buffer = _vertexBuffer,
            Size = (uint)vertexBytes.Length
        };
        SDL.UploadToGPUBuffer(copy, in vertexSource, in vertexDestination, true);
        SDL.GPUTransferBufferLocation indexSource = new()
        {
            TransferBuffer = transfer,
            Offset = (uint)vertexBytes.Length
        };
        SDL.GPUBufferRegion indexDestination = new()
        {
            Buffer = _indexBuffer,
            Size = (uint)indexBytes.Length
        };
        SDL.UploadToGPUBuffer(copy, in indexSource, in indexDestination, true);
        SDL.EndGPUCopyPass(copy);
        bool submitted = SDL.SubmitGPUCommandBuffer(command);
        SDL.ReleaseGPUTransferBuffer(_context.Device, transfer);
        return submitted;
    }

    private bool EnsureBuffers(uint vertexSize, uint indexSize)
    {
        if (_vertexBuffer != IntPtr.Zero && vertexSize <= _vertexCapacity && indexSize <= _indexCapacity)
        {
            return true;
        }

        SDL.WaitForGPUIdle(_context.Device);
        ReleaseBuffers();
        _vertexCapacity = Math.Max(65536, NextPowerOfTwo(vertexSize));
        _indexCapacity = Math.Max(32768, NextPowerOfTwo(indexSize));
        SDL.GPUBufferCreateInfo vi = new()
        {
            Usage = SDL.GPUBufferUsageFlags.Vertex,
            Size = _vertexCapacity
        };
        SDL.GPUBufferCreateInfo ii = new()
        {
            Usage = SDL.GPUBufferUsageFlags.Index,
            Size = _indexCapacity
        };
        _vertexBuffer = SDL.CreateGPUBuffer(_context.Device, in vi);
        _indexBuffer = SDL.CreateGPUBuffer(_context.Device, in ii);
        return _vertexBuffer != IntPtr.Zero && _indexBuffer != IntPtr.Zero;
    }
    private void ReleaseBuffers()
    {
        if (_vertexBuffer != IntPtr.Zero)
        {
            SDL.ReleaseGPUBuffer(_context.Device, _vertexBuffer);
        }

        if (_indexBuffer != IntPtr.Zero)
        {
            SDL.ReleaseGPUBuffer(_context.Device, _indexBuffer);
        }

        _vertexBuffer = _indexBuffer = IntPtr.Zero;
        _vertexCapacity = _indexCapacity = 0;
    }
    private static uint NextPowerOfTwo(uint value)
    {
        uint result = 1;
        while (result < value)
        {
            result <<= 1;
        }

        return result;
    }
    private static Sdl3GpuDraw? Resolve(IntPtr handle)
    {
        if (handle == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            return GCHandle.FromIntPtr(handle).Target as Sdl3GpuDraw;
        }
        catch { return null; }
    }
    private static TextureState? ResolveTexture(IntPtr texture) => Textures.TryGetValue(texture, out TextureState? state) ? state : null;
}
