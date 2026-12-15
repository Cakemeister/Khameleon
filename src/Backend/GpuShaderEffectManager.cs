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
using Khameleon.LibCore.UI;
using Khameleon.Backend.Sdl;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using SDL3;
using Khameleon.LibCore.IO;

namespace Khameleon.Backend;

internal static class GpuShaderEffectManager
{
    public static IShaderEffectManager Create(
        Action<string> logInfo,
        Action<string> logWarn,
        string appRoot,
        int debugShaders)
    {
        return new ShaderEffectManager(logInfo, logWarn, appRoot, debugShaders);
    }

    private sealed class ShaderEffectManager : IShaderEffectManager
    {
        private sealed class ShaderRenderState
        {
            public ShaderRenderState(
                string name,
                IntPtr shaderHandle,
                IntPtr renderStateHandle,
                uint uniformBufferCount,
                uint samplerCount,
                IReadOnlyList<SkinShaderVariable> variables,
                bool usesExtendedUniforms,
                int requiredShaderVariableVectors)
            {
                Name = name;
                ShaderHandle = shaderHandle;
                RenderStateHandle = renderStateHandle;
                UniformBufferCount = uniformBufferCount;
                SamplerCount = samplerCount;
                Variables = variables;
                UsesExtendedUniforms = usesExtendedUniforms;
                RequiredShaderVariableVectors = requiredShaderVariableVectors;
            }

            public string Name { get; }
            public IntPtr ShaderHandle { get; }
            public IntPtr RenderStateHandle { get; }
            public uint UniformBufferCount { get; }
            public uint SamplerCount { get; }
            public IReadOnlyList<SkinShaderVariable> Variables { get; }
            public bool UsesExtendedUniforms { get; }
            public int RequiredShaderVariableVectors { get; }
        }

        private readonly record struct ShaderSourceCandidate(string Source, bool FromFile, string Origin);

        private readonly Action<string> _logInfo;
        private readonly Action<string> _logWarn;
        private readonly string _appRoot;
        private readonly int _debugShaders;
        private readonly Dictionary<string, ShaderRenderState> _states = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _failedShaders = new(StringComparer.OrdinalIgnoreCase);
        private IntPtr _gpuDevice;
        private bool _directGpu;
        private IntPtr _sourceSampler;
        private bool _shaderCrossInitialized;
        private bool _attemptedInitialize;
        private long _shaderClockStartTicks;
        private string? _activeShaderName;
        private string _activeShaderDefinitionSignature = string.Empty;

        public ShaderEffectManager(Action<string> logInfo, Action<string> logWarn, string appRoot, int debugShaders)
        {
            _logInfo = logInfo;
            _logWarn = logWarn;
            _appRoot = appRoot;
            _debugShaders = Math.Max(0, debugShaders);
        }

        public bool Initialize(IntPtr renderer)
        {
            if (_attemptedInitialize)
            {
                return _gpuDevice != IntPtr.Zero && _shaderCrossInitialized;
            }

            _attemptedInitialize = true;
            _directGpu = Sdl3GpuDraw.IsCanvasHandle(renderer);
            _gpuDevice = _directGpu
                ? Sdl3GpuDraw.GetDevice(renderer)
                : TryGetGpuDeviceWithTimeout(renderer);
            if (_gpuDevice == IntPtr.Zero)
            {
                if (_debugShaders > 0)
                {
                    _logWarn("DebugShaders: SDL GPU device is unavailable; shader effects cannot initialize on this renderer.");
                }

                return false;
            }

            _shaderCrossInitialized = TryInitializeShaderCrossWithTimeout();
            if (!_shaderCrossInitialized)
            {
                _logWarn($"DebugShaders: ShaderCross initialization failed: {SDL.GetError()}");
                return false;
            }

            if (_debugShaders > 0)
            {
                SDL.GPUShaderFormat deviceFormats = SDL.GetGPUShaderFormats(_gpuDevice);
                _logInfo($"DebugShaders: initialized (device formats={deviceFormats}).");
            }

            PopulateSpirvCache();
            return true;
        }

        // Where HLSL compiles (Windows), make sure every shader a skin could ask for has cached SPIR-V, so the
        // committed cache is complete for Linux/macOS, whose SDL_shadercross cannot compile HLSL. Only shaders
        // missing from the cache are compiled, so after the first run this is a few hashes and file checks.
        private void PopulateSpirvCache()
        {
            HlslSpirvCache.CacheDirectory = Path.Combine(_appRoot, "shaders", "spirv");
            if (!HlslSpirvCache.CanCompileHlsl)
            {
                if (_debugShaders > 0)
                {
                    _logInfo($"DebugShaders: no HLSL compiler on this platform; using precompiled SPIR-V from {HlslSpirvCache.CacheDirectory}.");
                }

                return;
            }

            List<(string Source, ShaderCross.ShaderStage Stage)> shaders = [];
            foreach (string builtinName in BuiltinShaderNames)
            {
                shaders.Add((GetBuiltinShaderSource(builtinName), ShaderCross.ShaderStage.Fragment));
            }

            string shaderRoot = Path.Combine(_appRoot, "shaders");
            if (Directory.Exists(shaderRoot))
            {
                foreach (string path in Directory.EnumerateFiles(shaderRoot, "*", SearchOption.AllDirectories))
                {
                    if (!ShaderSourceExtensions.Contains(Path.GetExtension(path)))
                    {
                        continue;
                    }

                    string source;
                    try
                    {
                        source = File.ReadAllText(path);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        continue;
                    }

                    if (IsLikelyHlslSource(source))
                    {
                        // The loader may try one file for either stage (name.hlsl is a vertex candidate too).
                        shaders.Add((source, ShaderCross.ShaderStage.Vertex));
                        shaders.Add((source, ShaderCross.ShaderStage.Fragment));
                    }
                }
            }

            int compiled = HlslSpirvCache.Precompile(shaders);
            if (compiled > 0)
            {
                _logInfo($"Shader cache: compiled {compiled} new SPIR-V entries into {HlslSpirvCache.CacheDirectory}.");
            }
        }

        private IntPtr TryGetGpuDeviceWithTimeout(IntPtr renderer)
        {
            try
            {
                Task<IntPtr> task = Task.Run(() => SDL.GetGPURendererDevice(renderer));
                if (!task.Wait(TimeSpan.FromSeconds(2)))
                {
                    _logWarn("DebugShaders: timed out while querying GPU device; shader effects cannot initialize on this renderer.");
                    return IntPtr.Zero;
                }

                return task.Result;
            }
            catch (Exception ex)
            {
                _logWarn($"DebugShaders: GPU device query failed: {ex.Message}");
                return IntPtr.Zero;
            }
        }

        public void ResetInitialization()
        {
            _attemptedInitialize = false;
        }

        private bool TryInitializeShaderCrossWithTimeout()
        {
            try
            {
                Task<bool> initTask = Task.Run(static () => ShaderCrossLibrary.Init());
                if (!initTask.Wait(TimeSpan.FromSeconds(2)))
                {
                    _logWarn("DebugShaders: ShaderCross initialization timed out; disabling shader effects for this run.");
                    return false;
                }

                return initTask.Result;
            }
            catch (Exception ex)
            {
                _logWarn($"DebugShaders: ShaderCross initialization threw an exception: {ex.Message}");
                return false;
            }
        }

        public bool Apply(
            IntPtr renderer,
            IntPtr sourceTexture,
            string? shaderName,
            KHRect? shaderRegion,
            Skin? skin,
            long frameTicks,
            long lastInputTicks,
            int frameWidth,
            int frameHeight,
            bool uniformsAlreadyUpdated = false)
        {
            if (renderer == IntPtr.Zero || _gpuDevice == IntPtr.Zero || !_shaderCrossInitialized)
            {
                Clear(renderer);
                return false;
            }

            if (string.IsNullOrWhiteSpace(shaderName))
            {
                Clear(renderer);
                return false;
            }

            EnsureShaderDefinitionState(renderer, skin);
            string normalizedName = shaderName.Trim();
            ShaderRenderState? state = GetOrCreateState(renderer, normalizedName, skin, out _);

            if (state is null)
            {
                if (_debugShaders > 0)
                {
                    _logWarn($"DebugShaders: render state unavailable for '{normalizedName}', clearing GPU render state.");
                }

                Clear(renderer);
                return false;
            }

            if (_directGpu)
            {
                byte[]? uniforms = state.UniformBufferCount == 0
                    ? null
                    : BuildUniformBytes(state, frameTicks, lastInputTicks, frameWidth, frameHeight, shaderRegion, skin?.StartedTicks ?? 0L);
                bool selected = Sdl3GpuDraw.SetShaderPipeline(renderer, state.RenderStateHandle, uniforms);
                _activeShaderName = selected ? normalizedName : null;
                return selected;
            }

            bool shaderChanged = !string.Equals(_activeShaderName, normalizedName, StringComparison.OrdinalIgnoreCase);
            if (_debugShaders > 1 && shaderChanged)
            {
                _logInfo($"DebugShaders: activating render state '{normalizedName}'.");
            }

            if (!UpdateSamplerBindings(state, sourceTexture))
            {
                Clear(renderer);
                return false;
            }

            if (!uniformsAlreadyUpdated)
            {
                if (_debugShaders > 1)
                {
                    _logInfo($"DebugShaders: updating uniforms for render state '{normalizedName}'.");
                }

                UpdateUniforms(state, frameTicks, lastInputTicks, frameWidth, frameHeight, shaderRegion, skin?.StartedTicks ?? 0L);
            }

            if (_debugShaders > 1)
            {
                _logInfo($"DebugShaders: setting render state '{normalizedName}'.");
            }

            if (!SDL.SetGPURenderState(renderer, state.RenderStateHandle))
            {
                _logWarn($"DebugShaders: failed to set GPU render state for shader {normalizedName}: {SDL.GetError()}");
                Clear(renderer);
                return false;
            }

            if (_debugShaders > 1 && shaderChanged)
            {
                _logInfo($"DebugShaders: applied render state '{normalizedName}'.");
            }

            _activeShaderName = normalizedName;
            return true;
        }

        public bool Prepare(
            IntPtr renderer,
            string? shaderName,
            KHRect? shaderRegion,
            Skin? skin,
            long frameTicks,
            long lastInputTicks,
            int frameWidth,
            int frameHeight)
        {
            if (renderer == IntPtr.Zero || _gpuDevice == IntPtr.Zero || !_shaderCrossInitialized)
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(shaderName))
            {
                return false;
            }

            EnsureShaderDefinitionState(renderer, skin);
            ShaderRenderState? state = GetOrCreateState(renderer, shaderName.Trim(), skin, out _);
            if (state is null)
            {
                return false;
            }

            if (_directGpu)
            {
                return true;
            }

            if (_debugShaders > 1)
            {
                _logInfo($"DebugShaders: updating uniforms before pre-bind for render state '{state.Name}'.");
            }

            UpdateUniforms(state, frameTicks, lastInputTicks, frameWidth, frameHeight, shaderRegion, skin?.StartedTicks ?? 0L);

            if (_debugShaders > 1)
            {
                _logInfo($"DebugShaders: pre-binding render state '{state.Name}'.");
            }

            if (!SDL.SetGPURenderState(renderer, state.RenderStateHandle))
            {
                _logWarn($"DebugShaders: failed to pre-bind GPU render state for shader {state.Name}: {SDL.GetError()}");
                return false;
            }

            SDL.SetGPURenderState(renderer, IntPtr.Zero);
            if (_debugShaders > 1)
            {
                _logInfo($"DebugShaders: pre-bound render state '{state.Name}'.");
            }

            return true;
        }

        public void Dispose()
        {
            Dispose(IntPtr.Zero);
        }

        public void Dispose(IntPtr renderer)
        {
            ReleaseRenderStates(renderer);
            _activeShaderName = null;

            if (_shaderCrossInitialized)
            {
                ShaderCross.Quit();
                _shaderCrossInitialized = false;
            }

            if (_sourceSampler != IntPtr.Zero && _gpuDevice != IntPtr.Zero)
            {
                SDL.ReleaseGPUSampler(_gpuDevice, _sourceSampler);
                _sourceSampler = IntPtr.Zero;
            }

            _gpuDevice = IntPtr.Zero;
        }

        private void Clear(IntPtr renderer)
        {
            if (renderer == IntPtr.Zero || string.IsNullOrWhiteSpace(_activeShaderName))
            {
                _activeShaderName = null;
                return;
            }

            if (_directGpu)
            {
                Sdl3GpuDraw.SetShaderPipeline(renderer, IntPtr.Zero, null);
            }
            else
            {
                SDL.SetGPURenderState(renderer, IntPtr.Zero);
            }
            _activeShaderName = null;
        }

        public void ClearActiveState(IntPtr renderer)
        {
            Clear(renderer);
        }

        private byte[] BuildUniformBytes(ShaderRenderState state, long frameTicks, long lastInputTicks, int frameWidth, int frameHeight, KHRect? shaderRegion, long skinStartedTicks)
        {
            if (state.UniformBufferCount == 0)
            {
                return [];
            }

            float idleSeconds = lastInputTicks > 0L
                ? Math.Max(0.0f, (frameTicks - lastInputTicks) / 1000.0f)
                : 0.0f;
            float regionLeft = 0.0f;
            float regionTop = 0.0f;
            float regionRight = 1.0f;
            float regionBottom = 1.0f;
            if (shaderRegion.HasValue)
            {
                KHRect region = shaderRegion.Value;
                float width = Math.Max(1.0f, frameWidth);
                float height = Math.Max(1.0f, frameHeight);
                regionLeft = Math.Clamp(region.X / width, 0.0f, 1.0f);
                regionTop = Math.Clamp(region.Y / height, 0.0f, 1.0f);
                regionRight = Math.Clamp((region.X + region.Width) / width, regionLeft, 1.0f);
                regionBottom = Math.Clamp((region.Y + region.Height) / height, regionTop, 1.0f);
            }

            long effectiveFrameTicks = frameTicks > 0L ? frameTicks : Environment.TickCount64;
            if (_shaderClockStartTicks <= 0L || effectiveFrameTicks < _shaderClockStartTicks)
            {
                _shaderClockStartTicks = effectiveFrameTicks;
            }

            // Time since the skin started when the frontend stamped it, so time-scripted effects (such as
            // khameleon_lightning's opening strikes) restart with each skin load; otherwise time since the
            // first shaded frame.
            long shaderClockStartTicks = skinStartedTicks > 0L && skinStartedTicks <= effectiveFrameTicks
                ? skinStartedTicks
                : _shaderClockStartTicks;
            long shaderFrameTicks = Math.Max(0L, effectiveFrameTicks - shaderClockStartTicks);

            List<float> values =
            [
                shaderFrameTicks / 1000.0f,
                frameWidth,
                frameHeight,
                idleSeconds,
                regionLeft,
                regionTop,
                regionRight,
                regionBottom
            ];
            if (state.UsesExtendedUniforms)
            {
                AppendExtendedShaderUniforms(values, state, shaderFrameTicks, frameWidth, frameHeight);
            }

            byte[] uniformBytes = new byte[sizeof(float) * values.Count];
            Buffer.BlockCopy(values.ToArray(), 0, uniformBytes, 0, uniformBytes.Length);

            return uniformBytes;
        }

        private void UpdateUniforms(ShaderRenderState state, long frameTicks, long lastInputTicks, int frameWidth, int frameHeight, KHRect? shaderRegion, long skinStartedTicks)
        {
            byte[] uniformBytes = BuildUniformBytes(state, frameTicks, lastInputTicks, frameWidth, frameHeight, shaderRegion, skinStartedTicks);
            if (uniformBytes.Length == 0)
            {
                return;
            }

            GCHandle uniformHandle = GCHandle.Alloc(uniformBytes, GCHandleType.Pinned);
            try
            {
                if (!SDL.SetGPURenderStateFragmentUniforms(
                        state.RenderStateHandle,
                        0,
                        uniformHandle.AddrOfPinnedObject(),
                        (uint)uniformBytes.Length) &&
                    _debugShaders > 0)
                {
                    _logWarn($"DebugShaders: failed to update fragment uniforms for shader {state.Name}: {SDL.GetError()}");
                }
            }
            finally
            {
                uniformHandle.Free();
            }
        }

        private static void AppendExtendedShaderUniforms(
            List<float> values,
            ShaderRenderState state,
            long frameTicks,
            int frameWidth,
            int frameHeight)
        {
            if (string.Equals(state.Name, "gradient", StringComparison.OrdinalIgnoreCase))
            {
                AppendShaderVariable(
                    values,
                    state.Variables,
                    "GradientSettings",
                    [1.0f, 0.55f, 0.07f, 1.0f],
                    frameTicks,
                    frameWidth,
                    frameHeight);
                AppendShaderVariable(
                    values,
                    state.Variables,
                    "GradientTopLeft",
                    [0.02f, 0.16f, 0.38f, 1.0f],
                    frameTicks,
                    frameWidth,
                    frameHeight);
                AppendShaderVariable(
                    values,
                    state.Variables,
                    "GradientTopRight",
                    [0.94f, 0.28f, 0.16f, 1.0f],
                    frameTicks,
                    frameWidth,
                    frameHeight);
                AppendShaderVariable(
                    values,
                    state.Variables,
                    "GradientBottomLeft",
                    [0.05f, 0.68f, 0.48f, 1.0f],
                    frameTicks,
                    frameWidth,
                    frameHeight);
                AppendShaderVariable(
                    values,
                    state.Variables,
                    "GradientBottomRight",
                    [0.98f, 0.82f, 0.22f, 1.0f],
                    frameTicks,
                    frameWidth,
                    frameHeight);
                return;
            }

            int appendedVectors = 0;
            foreach (SkinShaderVariable variable in state.Variables)
            {
                AppendShaderVariable(values, variable, [0.0f, 0.0f, 0.0f, 0.0f], frameTicks, frameWidth, frameHeight);
                appendedVectors++;
            }

            for (int index = appendedVectors; index < state.RequiredShaderVariableVectors; index++)
            {
                values.AddRange(ResolveShaderVariableFallback(state.Name, index));
            }
        }

        private static float[] ResolveShaderVariableFallback(string shaderName, int variableIndex)
        {
            if (variableIndex == 0)
            {
                if (string.Equals(shaderName, "gallery_flames", StringComparison.OrdinalIgnoreCase))
                {
                    return [18.0f, 1.20f, 1.18f, 1.0f];
                }

                if (string.Equals(shaderName, "gallery_lava", StringComparison.OrdinalIgnoreCase))
                {
                    return [2.2f, 4.2f, 0.7f, 1.0f];
                }

                if (string.Equals(shaderName, "gallery_scanlines", StringComparison.OrdinalIgnoreCase))
                {
                    return [80.0f, 0.18f, 0.10f, 1.0f];
                }

                if (string.Equals(shaderName, "gallery_rings", StringComparison.OrdinalIgnoreCase))
                {
                    return [18.0f, 0.22f, 0.40f, 1.0f];
                }
            }

            return [0.0f, 0.0f, 0.0f, 0.0f];
        }

        private static void AppendShaderVariable(
            List<float> values,
            IReadOnlyList<SkinShaderVariable> variables,
            string variableName,
            float[] fallback,
            long frameTicks,
            int frameWidth,
            int frameHeight)
        {
            SkinShaderVariable? variable = null;
            foreach (SkinShaderVariable candidate in variables)
            {
                if (string.Equals(candidate.Name, variableName, StringComparison.OrdinalIgnoreCase))
                {
                    variable = candidate;
                    break;
                }
            }

            if (variable is null)
            {
                values.AddRange(fallback);
                return;
            }

            AppendShaderVariable(values, variable, fallback, frameTicks, frameWidth, frameHeight);
        }

        private static void AppendShaderVariable(
            List<float> values,
            SkinShaderVariable variable,
            float[] fallback,
            long frameTicks,
            int frameWidth,
            int frameHeight)
        {
            Span<float> parsed = stackalloc float[4];
            for (int i = 0; i < parsed.Length; i++)
            {
                parsed[i] = i < fallback.Length ? fallback[i] : 0.0f;
            }

            float[] defaultValues = ParseShaderFloats(variable.DefaultValue);
            for (int i = 0; i < parsed.Length && i < defaultValues.Length; i++)
            {
                parsed[i] = defaultValues[i];
            }

            if (TryParsePositiveFloat(variable.Period, out float periodSeconds) && defaultValues.Length >= 2)
            {
                float phase = (float)(((frameTicks / 1000.0d) % periodSeconds) / periodSeconds);
                parsed[0] = Lerp(defaultValues[0], defaultValues[1], phase);
            }

            if (variable.Scaled)
            {
                parsed[0] = ScaleShaderValue(parsed[0], frameWidth);
                parsed[1] = ScaleShaderValue(parsed[1], frameHeight);
                parsed[2] = ScaleShaderValue(parsed[2], Math.Max(frameWidth, frameHeight));
            }

            values.Add(parsed[0]);
            values.Add(parsed[1]);
            values.Add(parsed[2]);
            values.Add(parsed[3]);
        }

        private static float[] ParseShaderFloats(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return [];
            }

            string[] parts = value.Split([' ', ',', ';', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
            List<float> result = [];
            foreach (string part in parts)
            {
                if (float.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
                {
                    result.Add(parsed);
                }
            }

            return result.ToArray();
        }

        private static bool TryParsePositiveFloat(string value, out float parsed)
        {
            if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) && parsed > 0.0f)
            {
                return true;
            }

            parsed = 0.0f;
            return false;
        }

        private static float ScaleShaderValue(float value, int size)
            => Math.Abs(value) <= 8192.0f
                ? value * (Math.Max(1, size) / 8192.0f)
                : value;

        private static float Lerp(float start, float end, float progress)
            => start + ((end - start) * Math.Clamp(progress, 0.0f, 1.0f));

        private bool UpdateSamplerBindings(ShaderRenderState state, IntPtr sourceTexture)
        {
            if (state.SamplerCount == 0)
            {
                return true;
            }

            if (sourceTexture == IntPtr.Zero)
            {
                if (_debugShaders > 0)
                {
                    _logWarn($"DebugShaders: shader '{state.Name}' expects a texture sampler but no source texture was provided.");
                }

                return false;
            }

            if (_gpuDevice == IntPtr.Zero)
            {
                return false;
            }

            IntPtr gpuTexture = ResolveGpuTexture(sourceTexture);
            IntPtr sampler = EnsureSourceSampler();
            if (_debugShaders > 1)
            {
                _logInfo(
                    $"DebugShaders: sampler bind for '{state.Name}' source={(sourceTexture == IntPtr.Zero ? "null" : "ok")}, gpuTexture={(gpuTexture == IntPtr.Zero ? "null" : "ok")}, sampler={(sampler == IntPtr.Zero ? "null" : "ok")}.");
            }

            if (gpuTexture == IntPtr.Zero || sampler == IntPtr.Zero)
            {
                if (_debugShaders > 0)
                {
                    _logWarn(
                        $"DebugShaders: could not bind source texture sampler for shader {state.Name}: gpuTexture={(gpuTexture == IntPtr.Zero ? "null" : "ok")}, sampler={(sampler == IntPtr.Zero ? "null" : "ok")}.");
                }

                return false;
            }

            SDL.GPUTextureSamplerBinding[] bindings =
            [
                new SDL.GPUTextureSamplerBinding
                {
                    Texture = gpuTexture,
                    Sampler = sampler
                }
            ];

            bool bound = SDL.SetGPURenderStateSamplerBindings(state.RenderStateHandle, bindings.Length, bindings);
            if (!bound && _debugShaders > 0)
            {
                _logWarn($"DebugShaders: failed to bind source texture sampler for shader {state.Name}: {SDL.GetError()}");
            }
            else if (bound && _debugShaders > 1)
            {
                _logInfo($"DebugShaders: bound {bindings.Length} sampler(s) for shader {state.Name}.");
            }

            return bound;
        }

        private static IntPtr ResolveGpuTexture(IntPtr texture)
        {
            uint properties = SDL.GetTextureProperties(texture);
            return properties == 0
                ? IntPtr.Zero
                : SDL.GetPointerProperty(properties, SDL.Props.TextureGPUTexturePointer, IntPtr.Zero);
        }

        private IntPtr EnsureSourceSampler()
        {
            if (_sourceSampler != IntPtr.Zero || _gpuDevice == IntPtr.Zero)
            {
                return _sourceSampler;
            }

            SDL.GPUSamplerCreateInfo samplerCreateInfo = new SDL.GPUSamplerCreateInfo
            {
                MinFilter = SDL.GPUFilter.Linear,
                MagFilter = SDL.GPUFilter.Linear,
                MipmapMode = SDL.GPUSamplerMipmapMode.Linear,
                AddressModeU = SDL.GPUSamplerAddressMode.ClampToEdge,
                AddressModeV = SDL.GPUSamplerAddressMode.ClampToEdge,
                AddressModeW = SDL.GPUSamplerAddressMode.ClampToEdge,
                MinLod = 0.0f,
                MaxLod = 1.0f
            };
            _sourceSampler = SDL.CreateGPUSampler(_gpuDevice, in samplerCreateInfo);
            if (_sourceSampler == IntPtr.Zero && _debugShaders > 0)
            {
                _logWarn($"DebugShaders: failed to create source texture sampler: {SDL.GetError()}");
            }

            return _sourceSampler;
        }

        private void EnsureShaderDefinitionState(IntPtr renderer, Skin? skin)
        {
            string signature = ComputeShaderDefinitionSignature(skin);
            if (string.Equals(signature, _activeShaderDefinitionSignature, StringComparison.Ordinal))
            {
                return;
            }

            ReleaseRenderStates(renderer);
            _activeShaderDefinitionSignature = signature;
        }

        private static string ComputeShaderDefinitionSignature(Skin? skin)
        {
            if (skin is null || skin.ShaderFiles.Count == 0)
            {
                return "<none>";
            }

            int hash = 17;
            foreach (SkinShaderFile shader in skin.ShaderFiles)
            {
                hash = (hash * 31) + StringComparer.OrdinalIgnoreCase.GetHashCode(shader.Name ?? string.Empty);
                hash = (hash * 31) + StringComparer.OrdinalIgnoreCase.GetHashCode(shader.VertexProgram ?? string.Empty);
                hash = (hash * 31) + StringComparer.OrdinalIgnoreCase.GetHashCode(shader.FragmentProgram ?? string.Empty);
                foreach (SkinShaderVariable variable in shader.Variables)
                {
                    hash = (hash * 31) + StringComparer.OrdinalIgnoreCase.GetHashCode(variable.Name ?? string.Empty);
                    hash = (hash * 31) + StringComparer.OrdinalIgnoreCase.GetHashCode(variable.Type ?? string.Empty);
                    hash = (hash * 31) + StringComparer.OrdinalIgnoreCase.GetHashCode(variable.DefaultValue ?? string.Empty);
                    hash = (hash * 31) + StringComparer.OrdinalIgnoreCase.GetHashCode(variable.Period ?? string.Empty);
                    hash = (hash * 31) + variable.Scaled.GetHashCode();
                }
            }

            return $"{skin.SkinFileName}|{skin.ShaderFiles.Count}|{hash}";
        }

        private void ReleaseRenderStates(IntPtr renderer)
        {
            if (!_directGpu && _states.Count > 0 && renderer != IntPtr.Zero)
            {
                SDL.SetGPURenderState(renderer, IntPtr.Zero);
                if (!SDL.FlushRenderer(renderer) && _debugShaders > 0)
                {
                    _logWarn($"DebugShaders: SDL FlushRenderer failed before releasing render states: {SDL.GetError()}");
                }
            }

            foreach (KeyValuePair<string, ShaderRenderState> pair in _states)
            {
                if (_directGpu)
                {
                    Sdl3GpuDraw.DestroyShaderPipeline(renderer, pair.Value.RenderStateHandle);
                }
                else
                {
                    SDL.DestroyGPURenderState(pair.Value.RenderStateHandle);
                }
                SDL.ReleaseGPUShader(_gpuDevice, pair.Value.ShaderHandle);
            }

            _states.Clear();
            _failedShaders.Clear();
            _activeShaderName = null;
        }

        private ShaderRenderState? GetOrCreateState(IntPtr renderer, string shaderName, Skin? skin, out bool createdNewState)
        {
            createdNewState = false;
            if (_states.TryGetValue(shaderName, out ShaderRenderState? existing))
            {
                return existing;
            }

            if (_failedShaders.Contains(shaderName))
            {
                return null;
            }

            SkinShaderFile? shaderDefinition = FindShaderDefinition(skin, shaderName);
            bool vertexCompiled = false;
            bool vertexFromFile = false;
            string vertexOrigin = string.Empty;
            if (shaderDefinition is not null)
            {
                vertexCompiled = TryCompileVertexShader(shaderName, shaderDefinition, out vertexFromFile, out vertexOrigin);
                if (!vertexCompiled && _debugShaders > 0)
                {
                    _logWarn($"DebugShaders: unable to compile vertex program '{shaderDefinition.VertexProgram}' for shader '{shaderName}'.");
                }
                else if (_debugShaders > 0)
                {
                    string origin = vertexFromFile ? vertexOrigin : "builtin";
                    _logInfo($"DebugShaders: compiled vertex program '{shaderDefinition.VertexProgram}' for shader '{shaderName}' ({origin}).");
                }
            }

            if (!TryCompileFragmentShader(
                    shaderName,
                    shaderDefinition,
                    out IntPtr fragmentShader,
                    out string source,
                    out bool fromFile,
                    out string fragmentOrigin))
            {
                _failedShaders.Add(shaderName);
                _logWarn($"DebugShaders: no shader source was found for '{shaderName}'.");
                return null;
            }

            uint uniformBufferCount = ReflectUniformBufferCount(source);
            uint samplerCount = ReflectSamplerCount(source);
            if (_debugShaders > 0)
            {
                _logInfo($"DebugShaders: creating render state for '{shaderName}' (uniforms={uniformBufferCount}, samplers={samplerCount}).");
            }

            if (_directGpu)
            {
                IntPtr pipeline = Sdl3GpuDraw.CreateShaderPipeline(renderer, fragmentShader);
                if (pipeline == IntPtr.Zero)
                {
                    _failedShaders.Add(shaderName);
                    SDL.ReleaseGPUShader(_gpuDevice, fragmentShader);
                    _logWarn($"DebugShaders: failed to create direct SDL_GPU pipeline for '{shaderName}': {SDL.GetError()}");
                    return null;
                }

                IReadOnlyList<SkinShaderVariable> directVariables = shaderDefinition is null
                    ? []
                    : shaderDefinition.Variables.ToArray();
                ShaderRenderState directState = new(
                    shaderName,
                    fragmentShader,
                    pipeline,
                    uniformBufferCount,
                    samplerCount,
                    directVariables,
                    UsesExtendedShaderUniforms(source),
                    CountRequiredShaderVariableVectors(source));
                _states[shaderName] = directState;
                createdNewState = true;
                return directState;
            }

            SDL.GPURenderStateCreateInfo stateInfo = new SDL.GPURenderStateCreateInfo
            {
                FragmentShader = fragmentShader,
                NumSamplerBindings = 0,
                SamplerBindings = IntPtr.Zero,
                NumStorageTextures = 0,
                StorageTextures = IntPtr.Zero,
                NumStorageBuffers = 0,
                StorageBuffers = IntPtr.Zero,
                Props = 0
            };

            IntPtr stateInfoPtr = Marshal.AllocHGlobal(Marshal.SizeOf<SDL.GPURenderStateCreateInfo>());
            IntPtr renderState;
            try
            {
                Marshal.StructureToPtr(stateInfo, stateInfoPtr, false);
                renderState = SDL.CreateGPURenderState(renderer, stateInfoPtr);
            }
            finally
            {
                Marshal.FreeHGlobal(stateInfoPtr);
            }

            if (_debugShaders > 0)
            {
                _logInfo($"DebugShaders: render state create returned for '{shaderName}' (handle={(renderState == IntPtr.Zero ? "null" : "ok")}).");
            }

            if (renderState == IntPtr.Zero)
            {
                _failedShaders.Add(shaderName);
                SDL.ReleaseGPUShader(_gpuDevice, fragmentShader);
                _logWarn($"DebugShaders: failed to create GPU render state for '{shaderName}': {SDL.GetError()}");
                return null;
            }

            IReadOnlyList<SkinShaderVariable> variables = shaderDefinition is null
                ? []
                : shaderDefinition.Variables.ToArray();
            bool usesExtendedUniforms = UsesExtendedShaderUniforms(source);
            int requiredShaderVariableVectors = CountRequiredShaderVariableVectors(source);
            ShaderRenderState created = new ShaderRenderState(
                shaderName,
                fragmentShader,
                renderState,
                uniformBufferCount,
                samplerCount,
                variables,
                usesExtendedUniforms,
                requiredShaderVariableVectors);
            _states[shaderName] = created;
            if (!SDL.FlushRenderer(renderer) && _debugShaders > 0)
            {
                _logWarn($"DebugShaders: SDL FlushRenderer failed after creating render state for '{shaderName}': {SDL.GetError()}");
            }

            if (_debugShaders > 0)
            {
                string origin = fromFile ? fragmentOrigin : "builtin";
                _logInfo($"DebugShaders: compiled shader '{shaderName}' ({origin}).");
            }

            createdNewState = true;
            return created;
        }

        private static SkinShaderFile? FindShaderDefinition(Skin? skin, string shaderName)
        {
            if (skin is null)
            {
                return null;
            }

            foreach (SkinShaderFile shaderFile in skin.ShaderFiles)
            {
                if (string.Equals(shaderFile.Name, shaderName, StringComparison.OrdinalIgnoreCase))
                {
                    return shaderFile;
                }
            }

            return null;
        }

        private bool TryCompileVertexShader(
            string shaderName,
            SkinShaderFile shaderDefinition,
            out bool fromFile,
            out string origin)
        {
            fromFile = false;
            origin = string.Empty;
            foreach (ShaderSourceCandidate candidate in EnumerateVertexSourceCandidates(shaderName, shaderDefinition))
            {
                IntPtr compiled = CompileGraphicsShader(shaderName, candidate, ShaderCross.ShaderStage.Vertex);
                if (compiled == IntPtr.Zero)
                {
                    continue;
                }

                SDL.ReleaseGPUShader(_gpuDevice, compiled);
                fromFile = candidate.FromFile;
                origin = candidate.Origin;
                return true;
            }

            return false;
        }

        private bool TryCompileFragmentShader(
            string shaderName,
            SkinShaderFile? shaderDefinition,
            out IntPtr fragmentShader,
            out string source,
            out bool fromFile,
            out string origin)
        {
            foreach (ShaderSourceCandidate candidate in EnumerateFragmentSourceCandidates(shaderName, shaderDefinition))
            {
                IntPtr compiled = CompileGraphicsShader(shaderName, candidate, ShaderCross.ShaderStage.Fragment);
                if (compiled == IntPtr.Zero)
                {
                    continue;
                }

                fragmentShader = compiled;
                source = candidate.Source;
                fromFile = candidate.FromFile;
                origin = candidate.Origin;
                return true;
            }

            fragmentShader = IntPtr.Zero;
            source = string.Empty;
            fromFile = false;
            origin = string.Empty;
            return false;
        }

        private IntPtr CompileGraphicsShader(string shaderName, ShaderSourceCandidate candidate, ShaderCross.ShaderStage shaderStage)
        {
            string source = candidate.Source;
            if (string.IsNullOrWhiteSpace(source))
            {
                return IntPtr.Zero;
            }

            if (!IsLikelyHlslSource(source))
            {
                string reason = IsLikelyGlslSource(source) ? "looks like GLSL" : "does not look like HLSL";
                _logWarn($"DebugShaders: source '{candidate.Origin}' for '{shaderName}' {shaderStage} {reason}; skipping because shader effects are HLSL-only.");
                return IntPtr.Zero;
            }

            ShaderCross.HLSLInfo hlslInfo = new ShaderCross.HLSLInfo
            {
                ManagedSource = source,
                ManagedEntrypoint = "main",
                ShaderStage = shaderStage,
                Props = 0
            };

            // SDL_Renderer render-state shaders historically needed the native
            // DXIL/DXBC path. Direct SDL_GPU pipelines are more reliable through
            // ShaderCross reflection and backend translation; raw DXIL handles were
            // accepted by CreateGPUShader but rejected by CreateGraphicsPipelineState.
            IntPtr nativeShader = _directGpu
                ? IntPtr.Zero
                : CompileGraphicsShaderFromHlslBytecode(shaderName, candidate, source, hlslInfo, shaderStage);
            if (nativeShader != IntPtr.Zero)
            {
                return nativeShader;
            }

            IntPtr spirvByteCode = HlslSpirvCache.GetSpirv(source, shaderStage, out UIntPtr spirvSize);
            if (spirvByteCode == IntPtr.Zero || spirvSize == UIntPtr.Zero)
            {
                _logWarn($"DebugShaders: failed to compile '{shaderName}' {shaderStage} source '{candidate.Origin}' HLSL to SPIR-V: {HlslSpirvCache.DescribeFailure()}");
                return IntPtr.Zero;
            }

            IntPtr metadataPtr = ShaderCross.ReflectGraphicsSPIRV(spirvByteCode, spirvSize, 0);
            if (metadataPtr == IntPtr.Zero)
            {
                SDL.Free(spirvByteCode);
                _logWarn($"DebugShaders: failed to reflect {shaderStage} SPIR-V metadata for '{shaderName}': {SDL.GetError()}");
                return IntPtr.Zero;
            }

            try
            {
                ShaderCross.GraphicsShaderMetadata metadata = Marshal.PtrToStructure<ShaderCross.GraphicsShaderMetadata>(metadataPtr);
                ShaderCross.GraphicsShaderResourceInfo resourceInfo = metadata.ResourceInfo;
                ShaderCross.SPIRVInfo spirvInfo = new ShaderCross.SPIRVInfo
                {
                    ByteCode = spirvByteCode,
                    ByteCodeSize = spirvSize,
                    ManagedEntrypoint = "main",
                    ShaderStage = shaderStage,
                    Props = 0
                };

                IntPtr compiledShader = ShaderCross.CompileGraphicsShaderFromSPIRV(_gpuDevice, ref spirvInfo, ref resourceInfo, 0);
                if (compiledShader == IntPtr.Zero)
                {
                    _logWarn($"DebugShaders: failed to compile GPU {shaderStage} shader '{shaderName}' from SPIR-V: {SDL.GetError()}");
                }

                return compiledShader;
            }
            finally
            {
                SDL.Free(metadataPtr);
                SDL.Free(spirvByteCode);
            }
        }

        private IntPtr CompileGraphicsShaderFromHlslBytecode(
            string shaderName,
            ShaderSourceCandidate candidate,
            string source,
            ShaderCross.HLSLInfo hlslInfo,
            ShaderCross.ShaderStage shaderStage)
        {
            if (_gpuDevice == IntPtr.Zero)
            {
                return IntPtr.Zero;
            }

            SDL.GPUShaderFormat supportedFormats = SDL.GetGPUShaderFormats(_gpuDevice) & ShaderCross.GetHLSLShaderFormats();
            SDL.GPUShaderFormat[] preferredFormats =
            [
                SDL.GPUShaderFormat.DXIL,
                SDL.GPUShaderFormat.DXBC
            ];

            foreach (SDL.GPUShaderFormat format in preferredFormats)
            {
                if ((supportedFormats & format) == 0)
                {
                    continue;
                }

                ShaderCross.HLSLInfo compileInfo = hlslInfo;
                IntPtr byteCode = format == SDL.GPUShaderFormat.DXIL
                    ? ShaderCross.CompileDXILFromHLSL(in compileInfo, out UIntPtr byteCodeSize)
                    : ShaderCross.CompileDXBCFromHLSL(in compileInfo, out byteCodeSize);
                if (byteCode == IntPtr.Zero || byteCodeSize == UIntPtr.Zero)
                {
                    if (_debugShaders > 0)
                    {
                        _logWarn($"DebugShaders: failed to compile '{shaderName}' {shaderStage} source '{candidate.Origin}' HLSL to {format}: {SDL.GetError()}");
                    }

                    continue;
                }

                SDL.GPUShaderCreateInfo shaderCreateInfo = new SDL.GPUShaderCreateInfo
                {
                    Code = byteCode,
                    CodeSize = byteCodeSize,
                    Entrypoint = "main",
                    Format = format,
                    Stage = shaderStage == ShaderCross.ShaderStage.Vertex
                        ? SDL.GPUShaderStage.Vertex
                        : SDL.GPUShaderStage.Fragment,
                    NumSamplers = ReflectSamplerCount(source),
                    NumStorageTextures = 0,
                    NumStorageBuffers = 0,
                    NumUniformBuffers = ReflectUniformBufferCount(source),
                    Props = 0
                };

                IntPtr shader = SDL.CreateGPUShader(_gpuDevice, in shaderCreateInfo);
                if (shader != IntPtr.Zero)
                {
                    // SDL's GPU renderer can compile render-state shaders lazily; freeing
                    // this bytecode immediately has been observed to block the render thread.
                    return shader;
                }

                if (_debugShaders > 0)
                {
                    _logWarn($"DebugShaders: failed to create GPU {shaderStage} shader '{shaderName}' from {format}: {SDL.GetError()}");
                }
            }

            return IntPtr.Zero;
        }

        private static bool IsLikelyHlslSource(string source)
        {
            return ContainsToken(source, "cbuffer") ||
                   ContainsToken(source, "Texture2D") ||
                   ContainsToken(source, "SamplerState") ||
                   ContainsToken(source, "SV_Target") ||
                   ContainsToken(source, "register(") ||
                   ContainsToken(source, ": TEXCOORD");
        }

        private static bool IsLikelyGlslSource(string source)
        {
            return ContainsToken(source, "#version") ||
                   ContainsToken(source, "varying ") ||
                   ContainsToken(source, "attribute ") ||
                   ContainsToken(source, "uniform ") ||
                   ContainsToken(source, "gl_FragColor") ||
                   ContainsToken(source, "gl_Position") ||
                   ContainsToken(source, "texture2D(") ||
                   ContainsToken(source, "vec2") ||
                   ContainsToken(source, "vec3") ||
                   ContainsToken(source, "vec4");
        }

        private static bool ContainsToken(string source, string token)
        {
            return source.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static uint ReflectUniformBufferCount(string source)
        {
            return source.IndexOf("cbuffer", StringComparison.OrdinalIgnoreCase) >= 0 ? 1u : 0u;
        }

        private static uint ReflectSamplerCount(string source)
        {
            uint maxSamplerSlot = 0;
            bool hasExplicitSamplerSlot = false;
            foreach (Match match in Regex.Matches(source, @"register\s*\(\s*[ts](\d+)\s*,\s*space2\s*\)", RegexOptions.IgnoreCase))
            {
                if (uint.TryParse(match.Groups[1].Value, out uint slot))
                {
                    maxSamplerSlot = Math.Max(maxSamplerSlot, slot);
                    hasExplicitSamplerSlot = true;
                }
            }

            if (hasExplicitSamplerSlot)
            {
                return maxSamplerSlot + 1u;
            }

            bool hasTexture = source.IndexOf("Texture2D", StringComparison.OrdinalIgnoreCase) >= 0;
            bool hasSampler = source.IndexOf("SamplerState", StringComparison.OrdinalIgnoreCase) >= 0;
            return hasTexture || hasSampler ? 1u : 0u;
        }

        private static bool UsesExtendedShaderUniforms(string source)
            => source.IndexOf("u_shader", StringComparison.OrdinalIgnoreCase) >= 0 ||
               source.IndexOf("u_gradient", StringComparison.OrdinalIgnoreCase) >= 0;

        private static int CountRequiredShaderVariableVectors(string source)
        {
            int requiredCount = 0;
            foreach (Match match in Regex.Matches(source, @"\bu_shader(\d+)\b", RegexOptions.IgnoreCase))
            {
                if (int.TryParse(match.Groups[1].Value, out int index))
                {
                    requiredCount = Math.Max(requiredCount, index + 1);
                }
            }

            return requiredCount;
        }

        private IEnumerable<ShaderSourceCandidate> EnumerateVertexSourceCandidates(string shaderName, SkinShaderFile shaderDefinition)
        {
            List<string> candidatePaths = [];
            HashSet<string> seenPaths = new(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(shaderDefinition.VertexProgram))
            {
                foreach (string candidate in BuildCandidatePaths(shaderDefinition.VertexProgram, ShaderCross.ShaderStage.Vertex))
                {
                    if (seenPaths.Add(candidate))
                    {
                        candidatePaths.Add(candidate);
                    }
                }
            }

            foreach (string candidate in BuildCandidatePaths(shaderName, ShaderCross.ShaderStage.Vertex))
            {
                if (seenPaths.Add(candidate))
                {
                    candidatePaths.Add(candidate);
                }
            }

            foreach (ShaderSourceCandidate candidate in ReadSourceCandidates(candidatePaths))
            {
                yield return candidate;
            }
        }

        private IEnumerable<ShaderSourceCandidate> EnumerateFragmentSourceCandidates(string shaderName, SkinShaderFile? shaderDefinition)
        {
            List<string> candidatePaths = [];
            HashSet<string> seenPaths = new(StringComparer.OrdinalIgnoreCase);
            if (shaderDefinition is not null && !string.IsNullOrWhiteSpace(shaderDefinition.FragmentProgram))
            {
                foreach (string candidate in BuildCandidatePaths(shaderDefinition.FragmentProgram, ShaderCross.ShaderStage.Fragment))
                {
                    if (seenPaths.Add(candidate))
                    {
                        candidatePaths.Add(candidate);
                    }
                }
            }

            foreach (string candidate in BuildCandidatePaths(shaderName, ShaderCross.ShaderStage.Fragment))
            {
                if (seenPaths.Add(candidate))
                {
                    candidatePaths.Add(candidate);
                }
            }

            foreach (ShaderSourceCandidate candidate in ReadSourceCandidates(candidatePaths))
            {
                yield return candidate;
            }

            yield return new ShaderSourceCandidate(GetBuiltinShaderSource(shaderName), false, "builtin");
        }

        private IEnumerable<ShaderSourceCandidate> ReadSourceCandidates(IEnumerable<string> candidatePaths)
        {
            foreach (string requestedPath in candidatePaths)
            {
                if (!CaseInsensitivePath.TryResolveFile(requestedPath, out string candidatePath))
                {
                    continue;
                }

                string source = string.Empty;
                try
                {
                    source = File.ReadAllText(candidatePath);
                }
                catch (Exception ex)
                {
                    _logWarn($"DebugShaders: failed to read shader source '{candidatePath}': {ex.Message}");
                }

                if (!string.IsNullOrWhiteSpace(source))
                {
                    yield return new ShaderSourceCandidate(source, true, candidatePath);
                }
            }
        }

        private List<string> BuildCandidatePaths(string shaderToken, ShaderCross.ShaderStage stage)
        {
            List<string> candidatePaths = [];
            HashSet<string> seenPaths = new(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(shaderToken))
            {
                return candidatePaths;
            }

            string normalizedToken = NormalizeShaderToken(shaderToken);
            if (Path.IsPathRooted(normalizedToken))
            {
                AddPathVariants(candidatePaths, seenPaths, normalizedToken, stage);
                return candidatePaths;
            }

            AddPathVariants(candidatePaths, seenPaths, Path.Combine(_appRoot, "shaders", "hlsl", normalizedToken), stage);
            AddPathVariants(candidatePaths, seenPaths, Path.Combine(_appRoot, "shaders", normalizedToken), stage);
            AddPathVariants(candidatePaths, seenPaths, Path.Combine(_appRoot, normalizedToken), stage);
            return candidatePaths;
        }

        private static string NormalizeShaderToken(string value)
        {
            return value.Trim()
                .Replace('\\', Path.DirectorySeparatorChar)
                .Replace('/', Path.DirectorySeparatorChar);
        }

        private static void AddPathVariants(
            List<string> candidatePaths,
            HashSet<string> seenPaths,
            string basePath,
            ShaderCross.ShaderStage stage)
        {
            void AddCandidate(string path)
            {
                if (seenPaths.Add(path))
                {
                    candidatePaths.Add(path);
                }
            }

            string extension = Path.GetExtension(basePath);
            if (extension.Equals(".hlsl", StringComparison.OrdinalIgnoreCase))
            {
                AddCandidate(basePath);
                return;
            }

            string stageSuffix = stage == ShaderCross.ShaderStage.Vertex ? ".vert" : ".frag";
            if (!string.IsNullOrWhiteSpace(extension))
            {
                AddCandidate(basePath);
            }

            if (string.IsNullOrWhiteSpace(extension))
            {
                AddCandidate($"{basePath}{stageSuffix}");
                AddCandidate($"{basePath}.hlsl");
                AddCandidate($"{basePath}{stageSuffix}.hlsl");
                return;
            }

            string withoutExtension = Path.Combine(
                Path.GetDirectoryName(basePath) ?? string.Empty,
                Path.GetFileNameWithoutExtension(basePath));
            AddCandidate($"{withoutExtension}.hlsl");
            AddCandidate($"{withoutExtension}{stageSuffix}.hlsl");
            AddCandidate($"{basePath}.hlsl");
        }

        // Every name GetBuiltinShaderSource answers, for the SPIR-V cache precompile.
        private static readonly string[] BuiltinShaderNames = ["warp", "blur", "blur_horiz", "blur_vert", "inferno", "mandelbrot", "gradient"];

        private static readonly HashSet<string> ShaderSourceExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".hlsl", ".frag", ".vert", ".fsh", ".vsh", ".fx", ".ps", ".vs"
        };

        private static string GetBuiltinShaderSource(string shaderName)
        {
            string key = shaderName.Trim().ToLowerInvariant();
            return key switch
            {
                "warp" => WarpShaderSource,
                "wobble" => WarpShaderSource,
                "blur" => BlurShaderSource,
                "blur_horiz" => HorizontalBlurShaderSource,
                "blur_vert" => VerticalBlurShaderSource,
                "inferno" => InfernoShaderSource,
                "mandelbrot" => MandelbrotShaderSourceHlsl,
                "gradient" => FourCornerGradientShaderSourceHlsl,
                _ => string.Empty
            };
        }

        private const string PassthroughShaderSource = """
            cbuffer Params : register(b0, space3)
            {
                float4 u_params;
            };
            Texture2D<float4> Texture : register(t0, space2);
            SamplerState Sampler : register(s0, space2);

            struct PSInput
            {
                float4 Color : COLOR0;
                float2 TexCoord : TEXCOORD0;
            };

            float4 main(PSInput input) : SV_Target0
            {
                float2 uv = saturate(input.TexCoord);
                float4 sampled = Texture.Sample(Sampler, clamp(uv, 0.0, 1.0));
                return float4(sampled.rgb, sampled.a * input.Color.a);
            }
            """;

        private const string WarpShaderSource = """
            cbuffer Params : register(b0, space3)
            {
                float4 u_params;
            };
            Texture2D<float4> Texture : register(t0, space2);
            SamplerState Sampler : register(s0, space2);

            struct PSInput
            {
                float4 Color : COLOR0;
                float2 TexCoord : TEXCOORD0;
            };

            float4 main(PSInput input) : SV_Target0
            {
                float2 uv = saturate(input.TexCoord);
                float t = u_params.x;
                float2 warped = uv;
                warped.x += sin((uv.y * 32.0) + (t * 2.2)) * 0.012;
                warped.y += cos((uv.x * 24.0) + (t * 1.8)) * 0.010;
                float4 sampled = Texture.Sample(Sampler, clamp(warped, 0.0, 1.0));
                return float4(sampled.rgb, sampled.a * input.Color.a);
            }
            """;

        private const string HorizontalBlurShaderSource = """
            cbuffer Params : register(b0, space3)
            {
                float4 u_params;
            };
            Texture2D<float4> Texture : register(t0, space2);
            SamplerState Sampler : register(s0, space2);

            struct PSInput
            {
                float4 Color : COLOR0;
                float2 TexCoord : TEXCOORD0;
            };

            float4 main(PSInput input) : SV_Target0
            {
                float2 uv = saturate(input.TexCoord);
                float pixel = 1.0 / max(u_params.y, 1.0);
                float4 sum = float4(0.0, 0.0, 0.0, 0.0);
                sum += Texture.Sample(Sampler, clamp(uv + float2(-2.0 * pixel, 0.0), 0.0, 1.0)) * 0.12;
                sum += Texture.Sample(Sampler, clamp(uv + float2(-pixel, 0.0), 0.0, 1.0)) * 0.24;
                sum += Texture.Sample(Sampler, clamp(uv, 0.0, 1.0)) * 0.28;
                sum += Texture.Sample(Sampler, clamp(uv + float2(pixel, 0.0), 0.0, 1.0)) * 0.24;
                sum += Texture.Sample(Sampler, clamp(uv + float2(2.0 * pixel, 0.0), 0.0, 1.0)) * 0.12;
                return float4(sum.rgb, sum.a * input.Color.a);
            }
            """;

        private const string BlurShaderSource = """
            cbuffer Params : register(b0, space3)
            {
                float4 u_params;
            };
            Texture2D<float4> Texture : register(t0, space2);
            SamplerState Sampler : register(s0, space2);

            struct PSInput
            {
                float4 Color : COLOR0;
                float2 TexCoord : TEXCOORD0;
            };

            float4 main(PSInput input) : SV_Target0
            {
                float2 uv = saturate(input.TexCoord);
                float2 pixel = 1.0 / max(u_params.yz, float2(1.0, 1.0));
                float4 sum = Texture.Sample(Sampler, clamp(uv, 0.0, 1.0)) * 0.24;
                sum += Texture.Sample(Sampler, clamp(uv + float2(-pixel.x, 0.0), 0.0, 1.0)) * 0.12;
                sum += Texture.Sample(Sampler, clamp(uv + float2(pixel.x, 0.0), 0.0, 1.0)) * 0.12;
                sum += Texture.Sample(Sampler, clamp(uv + float2(0.0, -pixel.y), 0.0, 1.0)) * 0.12;
                sum += Texture.Sample(Sampler, clamp(uv + float2(0.0, pixel.y), 0.0, 1.0)) * 0.12;
                sum += Texture.Sample(Sampler, clamp(uv + float2(-pixel.x, -pixel.y), 0.0, 1.0)) * 0.07;
                sum += Texture.Sample(Sampler, clamp(uv + float2(pixel.x, -pixel.y), 0.0, 1.0)) * 0.07;
                sum += Texture.Sample(Sampler, clamp(uv + float2(-pixel.x, pixel.y), 0.0, 1.0)) * 0.07;
                sum += Texture.Sample(Sampler, clamp(uv + float2(pixel.x, pixel.y), 0.0, 1.0)) * 0.07;
                return float4(sum.rgb, sum.a * input.Color.a);
            }
            """;

        private const string VerticalBlurShaderSource = """
            cbuffer Params : register(b0, space3)
            {
                float4 u_params;
            };
            Texture2D<float4> Texture : register(t0, space2);
            SamplerState Sampler : register(s0, space2);

            struct PSInput
            {
                float4 Color : COLOR0;
                float2 TexCoord : TEXCOORD0;
            };

            float4 main(PSInput input) : SV_Target0
            {
                float2 uv = saturate(input.TexCoord);
                float pixel = 1.0 / max(u_params.z, 1.0);
                float4 sum = float4(0.0, 0.0, 0.0, 0.0);
                sum += Texture.Sample(Sampler, clamp(uv + float2(0.0, -2.0 * pixel), 0.0, 1.0)) * 0.12;
                sum += Texture.Sample(Sampler, clamp(uv + float2(0.0, -pixel), 0.0, 1.0)) * 0.24;
                sum += Texture.Sample(Sampler, clamp(uv, 0.0, 1.0)) * 0.28;
                sum += Texture.Sample(Sampler, clamp(uv + float2(0.0, pixel), 0.0, 1.0)) * 0.24;
                sum += Texture.Sample(Sampler, clamp(uv + float2(0.0, 2.0 * pixel), 0.0, 1.0)) * 0.12;
                return float4(sum.rgb, sum.a * input.Color.a);
            }
            """;

        private const string InfernoShaderSource = """
            cbuffer Params : register(b0, space3)
            {
                float4 u_params;
            };
            Texture2D<float4> Texture : register(t0, space2);
            SamplerState Sampler : register(s0, space2);

            float3 InfernoMap(float x)
            {
                float3 a = float3(0.07, 0.03, 0.18);
                float3 b = float3(1.36, 0.56, 0.02);
                float3 c = float3(0.84, 0.96, 0.54);
                return saturate(a + b * x + c * x * x);
            }

            struct PSInput
            {
                float4 Color : COLOR0;
                float2 TexCoord : TEXCOORD0;
            };

            float4 main(PSInput input) : SV_Target0
            {
                float2 uv = saturate(input.TexCoord);
                // Tinted by the vertex colour first, as the default pipeline does: glyphs are white textures
                // coloured per draw, so without it text (and its black drop shadow) all mapped to one pale tint.
                float4 sampled = Texture.Sample(Sampler, clamp(uv, 0.0, 1.0)) * float4(input.Color.rgb, 1.0);
                float luminance = dot(sampled.rgb, float3(0.299, 0.587, 0.114));
                float pulse = 0.08 * sin((u_params.x * 1.5) + (uv.x + uv.y) * 8.0);
                float mapped = saturate(luminance + pulse);
                float3 tint = InfernoMap(mapped);
                float3 mixed = lerp(sampled.rgb, tint, 0.65);
                return float4(saturate(mixed), sampled.a * input.Color.a);
            }
            """;

        private const string MandelbrotShaderSourceHlsl = """
            cbuffer Params : register(b0, space3)
            {
                float4 u_params;
                float4 u_region;
                float4 u_shader0;
                float4 u_shader1;
                float4 u_shader2;
                float4 u_shader3;
                float4 u_shader4;
            };

            struct PSInput
            {
                float4 Color : COLOR0;
                float2 TexCoord : TEXCOORD0;
            };

            float3 Palette(float value, float time)
            {
                float3 a = float3(0.48, 0.48, 0.52);
                float3 b = float3(0.50, 0.42, 0.36);
                float3 c = float3(1.00, 0.86, 0.72);
                float3 d = float3(0.08 + 0.04 * sin(time * 0.17), 0.33, 0.67);
                return saturate(a + b * cos(6.2831853 * ((c * value) + d + (time * 0.025))));
            }

            float EscapeValue(float2 c, out float orbit)
            {
                float2 z = float2(0.0, 0.0);
                float escapedRadius = 0.0;
                float escapedIteration = 0.0;
                orbit = 256.0;

                [loop]
                for (int i = 0; i < 112; i++)
                {
                    z = float2((z.x * z.x) - (z.y * z.y), 2.0 * z.x * z.y) + c;
                    float radiusSquared = dot(z, z);
                    orbit = min(orbit, radiusSquared);
                    if (radiusSquared > 256.0)
                    {
                        escapedRadius = radiusSquared;
                        escapedIteration = (float)i;
                        break;
                    }
                }

                if (escapedRadius <= 0.0)
                {
                    return -1.0;
                }

                float smoothIteration = escapedIteration + 1.0 - log2(log2(max(sqrt(escapedRadius), 1.0001)));
                return saturate(smoothIteration / 112.0);
            }

            float4 main(PSInput input) : SV_Target0
            {
                float2 localUv = saturate(input.TexCoord);
                float2 regionMin = u_region.xy;
                float2 regionMax = max(u_region.zw, u_region.xy + float2(0.0001, 0.0001));
                float2 regionSpan = regionMax - regionMin;
                float time = u_params.x * 2.8;
                float regionAspect = max(regionSpan.x * u_params.y, 1.0) / max(regionSpan.y * u_params.z, 1.0);
                float2 p = (localUv * 2.0) - 1.0;
                p.x *= regionAspect;

                float zoom = 0.012 + (0.018 * (0.5 + 0.5 * sin(time * 0.19)));
                float2 center = float2(-0.7436439, 0.1318259) +
                    float2(0.010 * sin(time * 0.11), 0.008 * cos(time * 0.13));
                float2 c = center + (p * zoom);

                float orbit;
                float escape = EscapeValue(c, orbit);
                float3 fractalColor;
                if (escape < 0.0)
                {
                    float interiorPulse = 0.12 + (0.10 * sin(time + orbit * 10.0));
                    fractalColor = float3(0.02, 0.025 + interiorPulse, 0.05 + interiorPulse);
                }
                else
                {
                    float edgeGlow = pow(saturate(1.0 - abs((escape * 2.0) - 1.0)), 2.0);
                    fractalColor = Palette(escape + (0.035 * sin(time * 0.7)), time);
                    fractalColor += edgeGlow * float3(0.16, 0.24, 0.30);
                }

                float vignette = 1.0 - smoothstep(0.10, 1.35, length(p));
                float3 finalColor = saturate(fractalColor * (0.64 + 0.36 * vignette));
                return float4(finalColor, input.Color.a);
            }
            """;

        private const string FourCornerGradientShaderSourceHlsl = """
            cbuffer Params : register(b0, space3)
            {
                float4 u_params;
                float4 u_region;
            };

            struct PSInput
            {
                float4 Color : COLOR0;
                float2 TexCoord : TEXCOORD0;
            };

            float4 main(PSInput input) : SV_Target0
            {
                float2 uv = saturate(input.TexCoord);
                float2 localUv = uv;
                float animationEnabled = step(0.5, u_shader0.x);
                float animationSpeed = max(0.0, u_shader0.y);
                float shimmerAmount = max(0.0, u_shader0.z);
                float gradientType = u_shader0.w;
                float time = u_params.x * animationSpeed * animationEnabled;

                float3 topLeft = u_shader1.rgb;
                float3 topRight = u_shader2.rgb;
                float3 bottomLeft = u_shader3.rgb;
                float3 bottomRight = u_shader4.rgb;
                float cornerPulse = 0.06 * sin(time * 0.55);
                topLeft += float3(0.04, 0.02, 0.10) * cornerPulse;
                topRight += float3(0.10, 0.02, 0.02) * -cornerPulse;
                bottomLeft += float3(0.02, 0.10, 0.07) * -cornerPulse;
                bottomRight += float3(0.10, 0.08, 0.02) * cornerPulse;

                float3 top = lerp(topLeft, topRight, localUv.x);
                float3 bottom = lerp(bottomLeft, bottomRight, localUv.x);
                float linearMix = localUv.y;
                float radialMix = saturate(length(localUv - 0.5) * 1.55);
                float colorMix = lerp(linearMix, radialMix, step(1.5, gradientType));
                float3 gradient = lerp(top, bottom, colorMix);
                float shimmer = shimmerAmount * sin((localUv.x * 9.0) + (localUv.y * 6.0) + (time * 0.9));
                float diagonal = smoothstep(0.04, 0.92, 1.0 - abs((localUv.x + localUv.y) - 1.0));
                float3 finalColor = saturate(gradient + shimmer + (diagonal * float3(0.05, 0.06, 0.08)));
                return float4(finalColor, input.Color.a);
            }
            """;
    }
}
