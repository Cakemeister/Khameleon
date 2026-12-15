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
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Khameleon.Common.Diagnostics;
using Khameleon.Common.Misc;
using Khameleon.Common.Runtime.Interfaces;
using Khameleon.Ffmpeg;
using Khameleon.LibCore.Configuration;
using Khameleon.LibCore.IO;
using Khameleon.LibCore.Primitives;
using Khameleon.LibCore.Scene;
using Khameleon.LibCore.Images;
using Khameleon.LibCore.UI;
//using Khameleon.Backend.Input;
//using Khameleon.Backend.Media;
using Khameleon.Backend.Media;
using Khameleon.Backend.Sdl;
using Khameleon.Sdl;
using SDL3;
using KhVsyncMode = Khameleon.LibCore.Configuration.VsyncMode;
using KhWindowMode = Khameleon.LibCore.Configuration.WindowMode;

namespace Khameleon.Backend;

public sealed class SdlGlWindowHost : INativeWindowHost
{
    private readonly SdlEventQueue _eventQueue;
    private SdlGpuSceneRenderer? _gpuSceneRenderer;
    private SdlGpuSceneRenderer? _secondaryGpuSceneRenderer;
    private IntPtr _window;
    private IntPtr _renderer;
    private Sdl3GpuDeviceContext? _directGpuContext;
    private Sdl3GpuDraw? _directGpuDraw;
    private IntPtr _secondaryWindow;
    private IntPtr _secondaryRenderer;
    private Sdl3GpuDeviceContext? _secondaryDirectGpuContext;
    private Sdl3GpuDraw? _secondaryDirectGpuDraw;
    private IntPtr _gpuSceneRenderTarget;
    private int _gpuSceneRenderTargetWidth;
    private int _gpuSceneRenderTargetHeight;
    private bool _windowOpen;
    private bool _secondaryWindowOpen;
    private bool _initializedVideo;
    private bool _initializedEvents;
    private string _appRoot = Directory.GetCurrentDirectory();
    private Params? _config;
    private Action<string>? _logInfo;
    private Action<string>? _logWarn;
    private Action<string>? _logException;
    private bool _presentationSuspended;
    private IShaderEffectManager? _gpuShaderEffectManager;
    private long _nextWindowRecoveryTick;
    private int _debugCaptureRemainingFrames;
    private int _debugCaptureFrameIndex;
    private string? _debugCaptureDirectory;
    private MngCaptureSession? _mngCaptureSession;
    private int _primaryLogicalRenderWidth;
    private int _primaryLogicalRenderHeight;

    public SdlGlWindowHost(SdlEventQueue eventQueue)
    {
        _eventQueue = eventQueue;
    }

    public string BackendName => "SdlGlManagedWindow";

    public bool IsInteractive => true;

    // Keyboard focus only: the mouse resting over the window while another program is in front doesn't count.
    public bool HasInputFocus => _window != IntPtr.Zero &&
        ((SDL.GetWindowFlags(_window) & SDL.WindowFlags.InputFocus) != 0 || SDL.GetKeyboardFocus() == _window);

    public bool CreateWindow(Params config, IKhameleonLogger logger)
    {
        _appRoot = Directory.GetCurrentDirectory();
        _config = config;
        SystemFontLocator.Configure(FontDirectories.GetSearchDirectories(config.SystemFontPath, _appRoot));
        _logInfo = logger.Info;
        _logWarn = logger.Warn;
        _logException = logger.LogException;
        ConfigureDebugCapture(config, logger);
        ConfigureMngWrite(config, logger);
        SDL.SetMainReady();
        SDL.SetHint(SDL.Hints.WindowsEnableMessageLoop, "1");
        SDL.SetHint(SDL.Hints.ForceRaiseWindow, "1");
        _nextWindowRecoveryTick = 0L;
        if (!_initializedVideo || !_initializedEvents)
        {
            SdlInitFlags missingFlags = SdlInitFlags.None;
            if (!_initializedVideo)
            {
                missingFlags |= SdlInitFlags.Video;
            }

            if (!_initializedEvents)
            {
                missingFlags |= SdlInitFlags.EventThread;
            }

            if (missingFlags != SdlInitFlags.None)
            {
                SdlSystem.InitSubSystem(missingFlags);
            }

            _initializedVideo = true;
            _initializedEvents = true;
        }

        logger.Info("SDL event subsystem initialized for keyboard input");
        return CreateManagedSdlGlWindow(config, logger);
    }

    public bool Initialize(Params config, IKhameleonLogger logger)
    {
        logger.Info("Initializing SDL video subsystem");
        logger.Info($"Screen Z resolution = {Math.Max(256, config.MainScreenZRes)}, depth size = {ComputeDepthBits(Math.Max(256, config.MainScreenZRes))} bits");
        logger.Info("SDL3 GPU managed display host initialized");
        return true;
    }

    public bool PumpEvents(IKhameleonLogger logger)
    {
        UpdatePrimaryMouseCoordinateMapping();
        _eventQueue.PumpFromSdl();
        return _windowOpen;
    }

    public void Present(FrontendSnapshot snapshot, IKhameleonLogger logger)
    {
        if (_gpuSceneRenderer is null)
        {
            RenderSecondaryDisplay(snapshot, logger);
            return;
        }

        UiAssetResolutionContext? assetResolutionContext = null;
        if (_config is not null)
        {
            assetResolutionContext = ManagedMediaResolver.BuildResolutionContext(_config, _appRoot, snapshot);
        }

        bool suspendForInactiveWindow = ShouldSuspendPresentation();
        if (suspendForInactiveWindow)
        {
            if (TryRecoverWindowVisibility("inactive/minimized"))
            {
                suspendForInactiveWindow = false;
            }
        }

        if (suspendForInactiveWindow)
        {
            if (!_presentationSuspended)
            {
                _presentationSuspended = true;
                _logInfo?.Invoke("Presentation suspended while window is inactive/minimized.");
            }

            RenderSecondaryDisplay(snapshot, logger);
            return;
        }

        if (_presentationSuspended)
        {
            _presentationSuspended = false;
            _logInfo?.Invoke("Presentation resumed after window activity returned.");
        }

        if (_gpuSceneRenderer is not null && _directGpuDraw is not null)
        {
            _gpuSceneRenderer.UpdateSnapshot(snapshot, assetResolutionContext);
            if (!SDL.GetWindowSizeInPixels(_window, out int outputWidth, out int outputHeight))
            {
                outputWidth = Math.Max(1, _config?.MainScreenXRes ?? 640);
                outputHeight = Math.Max(1, _config?.MainScreenYRes ?? 480);
            }

            outputWidth = Math.Max(1, outputWidth);
            outputHeight = Math.Max(1, outputHeight);
            int logicalWidth = Math.Max(1, _primaryLogicalRenderWidth > 0 ? _primaryLogicalRenderWidth : outputWidth);
            int logicalHeight = Math.Max(1, _primaryLogicalRenderHeight > 0 ? _primaryLogicalRenderHeight : outputHeight);
            _directGpuDraw.BeginRecording(logicalWidth, logicalHeight);
            _gpuSceneRenderer.ConfigureShaderEffects(
                (renderer, objectShaderName, objectRegion) =>
                    _gpuShaderEffectManager?.Apply(
                        renderer,
                        IntPtr.Zero,
                        objectShaderName,
                        objectRegion,
                        snapshot.Skin,
                        snapshot.FrameTicks,
                        snapshot.LastInputTicks,
                        logicalWidth,
                        logicalHeight) == true,
                renderer => _gpuShaderEffectManager?.ClearActiveState(renderer));
            string? activeShaderName = _gpuSceneRenderer.ActiveShaderName;
            if (!string.IsNullOrWhiteSpace(activeShaderName))
            {
                bool appliedGlobalShader = _gpuShaderEffectManager?.Apply(
                    _renderer,
                    IntPtr.Zero,
                    activeShaderName,
                    _gpuSceneRenderer.ActiveShaderRegion,
                    snapshot.Skin,
                    snapshot.FrameTicks,
                    snapshot.LastInputTicks,
                    logicalWidth,
                    logicalHeight) == true;
                if (appliedGlobalShader)
                {
                    Sdl3GpuDraw.PromoteActiveShaderToFrameDefault(_renderer);
                }
            }
            if (_gpuSceneRenderer.Render(_renderer, logicalWidth, logicalHeight))
            {
                _gpuShaderEffectManager?.ClearActiveState(_renderer);
                Action<uint, uint, SDL.GPUTextureFormat, IntPtr, int>? capture = _mngCaptureSession is null
                    ? null
                    : (width, height, format, pixels, pitch) => CaptureDirectGpuMngFrame(
                        width,
                        height,
                        format,
                        pixels,
                        pitch,
                        snapshot.FrameTicks);
                if (!_directGpuDraw.Present(capture))
                {
                    _logWarn?.Invoke($"Direct SDL_GPU frame submission failed: {SDL.GetError()}");
                }
                RenderSecondaryDisplay(snapshot, logger);
                return;
            }
        }

        RenderSecondaryDisplay(snapshot, logger);
    }

    public void Dispose()
    {
        _gpuSceneRenderer?.Dispose();
        _gpuSceneRenderer = null;
        _gpuShaderEffectManager?.Dispose(_renderer);
        _gpuShaderEffectManager = null;
        _directGpuDraw?.Dispose();
        _directGpuDraw = null;
        _directGpuContext?.Dispose();
        _directGpuContext = null;
        _renderer = IntPtr.Zero;

        DestroySecondaryWindow();
        _mngCaptureSession?.Dispose();
        _mngCaptureSession = null;

        if (_window != IntPtr.Zero)
        {
            SDL.DestroyWindow(_window);
            _window = IntPtr.Zero;
        }

        if (_initializedEvents)
        {
            SdlSystem.QuitSubSystem(SdlInitFlags.EventThread);
            _initializedEvents = false;
        }

        if (_initializedVideo)
        {
            SdlSystem.QuitSubSystem(SdlInitFlags.Video);
            _initializedVideo = false;
        }
    }

    private bool CreateManagedSdlGlWindow(Params config, IKhameleonLogger logger)
    {
        KhWindowMode windowMode = config.WindowMode;
        bool isWindowedMode = windowMode == KhWindowMode.Windowed;
        SDL.WindowFlags windowFlags = SDL.WindowFlags.HighPixelDensity;
        int windowWidth = Math.Max(640, config.MainScreenXRes);
        int windowHeight = Math.Max(480, config.MainScreenYRes);
        if (isWindowedMode)
        {
            windowFlags |= SDL.WindowFlags.Resizable;
            windowWidth = Math.Min(windowWidth, 1280);
            windowHeight = Math.Min(windowHeight, 720);
        }

        _window = SDL.CreateWindow(
            config.AppName,
            windowWidth,
            windowHeight,
            windowFlags);

        if (_window == IntPtr.Zero)
        {
            _logWarn?.Invoke($"SDL CreateWindow failed: {SDL.GetError()}");
            return false;
        }

        SdlWindowIcon.Apply(_window, _logWarn);

        if (isWindowedMode)
        {
            SDL.SetWindowBordered(_window, true);
            SDL.SetWindowAlwaysOnTop(_window, false);
            SDL.SetWindowPosition(_window, 40, 40);
            SDL.SetWindowSize(_window, windowWidth, windowHeight);
            _logInfo?.Invoke("Windowed mode visibility hint: always-on-top disabled and window moved to (40,40).");
        }
        else
        {
            ConfigureFullscreenWindowMode(windowMode, config);
        }

        SDL.ShowWindow(_window);
        if (!isWindowedMode)
        {
            SDL.SyncWindow(_window);
        }

        TryRecoverWindowVisibility("create-window", allowWhenUnfocused: true);
        LogSdlWindowState("after show");

        if (!Sdl3GpuDeviceContext.TryCreate(
                _window,
                message => _logInfo?.Invoke(message),
                message => _logWarn?.Invoke(message),
                out _directGpuContext) ||
            _directGpuContext is null)
        {
            _logWarn?.Invoke($"Direct SDL_GPU device creation failed: {SDL.GetError()}");
            SDL.DestroyWindow(_window);
            _window = IntPtr.Zero;
            return false;
        }

        try
        {
            _directGpuDraw = new Sdl3GpuDraw(_directGpuContext, message => _logWarn?.Invoke(message));
            _renderer = _directGpuDraw.Handle;
        }
        catch (Exception ex)
        {
            _logException?.Invoke($"Direct SDL_GPU pipeline initialization failed: {ex}");
            _directGpuContext.Dispose();
            _directGpuContext = null;
            SDL.DestroyWindow(_window);
            _window = IntPtr.Zero;
            return false;
        }

        if (_renderer == IntPtr.Zero)
        {
            _logWarn?.Invoke($"SDL GPU renderer creation failed: {SDL.GetError()}");
            SDL.DestroyWindow(_window);
            _window = IntPtr.Zero;
            return false;
        }

        int logicalRenderWidth = Math.Max(640, config.MainScreenXRes);
        int logicalRenderHeight = Math.Max(480, config.MainScreenYRes);
        _primaryLogicalRenderWidth = logicalRenderWidth;
        _primaryLogicalRenderHeight = logicalRenderHeight;
        UpdatePrimaryMouseCoordinateMapping();

        _logInfo?.Invoke("Using direct SDL3 GPU 3D renderer backend with a shared depth attachment.");

        // Avoid extra SDL queries during window creation on some GPU drivers.

        _gpuSceneRenderer?.Dispose();
        _gpuSceneRenderer = new SdlGpuSceneRenderer(
            LogManagedException,
            message => _logInfo?.Invoke(message),
            config.UseAntialiasing,
            config.UseMultipleCores,
            config.DebugScreen,
            config.DebugScene,
            config.DebugSkin,
            config.DebugModels,
            config.DebugParticleSystem);

        _gpuShaderEffectManager = GpuShaderEffectManager.Create(
            message => _logInfo?.Invoke(message),
            message => _logWarn?.Invoke(message),
            _appRoot,
            config.DebugShaders);
        if (!_gpuShaderEffectManager.Initialize(_renderer))
        {
            _logWarn?.Invoke("Window init: direct SDL_GPU shader manager failed to initialize.");
            _gpuShaderEffectManager.Dispose(_renderer);
            _gpuShaderEffectManager = null;
            _gpuSceneRenderer.Dispose();
            _gpuSceneRenderer = null;
            _directGpuDraw.Dispose();
            _directGpuDraw = null;
            _directGpuContext.Dispose();
            _directGpuContext = null;
            _renderer = IntPtr.Zero;
            SDL.DestroyWindow(_window);
            _window = IntPtr.Zero;
            return false;
        }

        _logInfo?.Invoke("Window init: direct SDL_GPU shader manager initialized.");
        _windowOpen = true;
        _secondaryWindowOpen = false;
        FocusPrimaryWindow("startup");
        logger.Info($"Creating window: title {config.AppName}, size ({config.MainScreenXRes},{config.MainScreenYRes}), mode={windowMode}");
        logger.Info($"Created SDL3 GPU managed window successfully at {config.MainScreenXRes}x{config.MainScreenYRes}, mode={windowMode}, fullscreen={config.Fullscreen}");
        logger.Info($"Surface renderer antialias enabled={config.UseAntialiasing}");
        _logInfo?.Invoke($"SDL video driver={SDL.GetCurrentVideoDriver()}");
        return true;
    }

    private IntPtr CreateGpuRenderer(IntPtr window)
    {
        uint properties = SDL.CreateProperties();
        IntPtr renderer;
        if (properties == 0)
        {
            renderer = SDL.CreateRenderer(window, "gpu");
            return EnsureGpuRendererDevice(renderer);
        }

        try
        {
            SDL.SetStringProperty(properties, SDL.Props.RendererCreateNameString, "gpu");
            SDL.SetPointerProperty(properties, SDL.Props.RendererCreateWindowPointer, window);
            renderer = SDL.CreateRendererWithProperties(properties);
            return EnsureGpuRendererDevice(renderer);
        }
        finally
        {
            SDL.DestroyProperties(properties);
        }
    }

    private IntPtr EnsureGpuRendererDevice(IntPtr renderer)
    {
        if (renderer == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        if (SDL.GetGPURendererDevice(renderer) != IntPtr.Zero)
        {
            return renderer;
        }

        _logWarn?.Invoke("SDL renderer did not expose a GPU shader device; refusing non-shader renderer.");
        SDL.DestroyRenderer(renderer);
        return IntPtr.Zero;
    }

    private bool CreateSecondaryWindow(Params config, IKhameleonLogger logger)
    {
        if (config.SecondScreenXRes <= 0 || config.SecondScreenYRes <= 0)
        {
            return false;
        }

        int secondaryWidth = Math.Max(320, config.SecondScreenXRes);
        int secondaryHeight = Math.Max(240, config.SecondScreenYRes);
        SDL.WindowFlags secondaryFlags = SDL.WindowFlags.HighPixelDensity | SDL.WindowFlags.Resizable;
        _secondaryWindow = SDL.CreateWindow(
            $"{config.AppName} - Display 2",
            secondaryWidth,
            secondaryHeight,
            secondaryFlags);
        if (_secondaryWindow == IntPtr.Zero)
        {
            logger.Warn($"SDL CreateWindow failed for display 2: {SDL.GetError()}");
            return false;
        }

        SdlWindowIcon.Apply(_secondaryWindow, logger.Warn);

        SDL.SetWindowBordered(_secondaryWindow, true);
        SDL.SetWindowAlwaysOnTop(_secondaryWindow, false);
        SDL.SetWindowPosition(_secondaryWindow, Math.Max(40, config.MainScreenXRes + 80), 40);
        SDL.ShowWindow(_secondaryWindow);
        SDL.SyncWindow(_secondaryWindow);

        if (!Sdl3GpuDeviceContext.TryCreate(
                _secondaryWindow,
                message => _logInfo?.Invoke(message),
                message => _logWarn?.Invoke(message),
                out _secondaryDirectGpuContext) ||
            _secondaryDirectGpuContext is null)
        {
            logger.Warn($"Direct SDL_GPU device creation failed for display 2: {SDL.GetError()}");
            SDL.DestroyWindow(_secondaryWindow);
            _secondaryWindow = IntPtr.Zero;
            return false;
        }
        try
        {
            _secondaryDirectGpuDraw = new Sdl3GpuDraw(_secondaryDirectGpuContext, message => _logWarn?.Invoke(message));
            _secondaryRenderer = _secondaryDirectGpuDraw.Handle;
        }
        catch (Exception ex)
        {
            logger.Warn($"Direct SDL_GPU pipeline initialization failed for display 2: {ex.Message}");
            _secondaryDirectGpuContext.Dispose();
            _secondaryDirectGpuContext = null;
            SDL.DestroyWindow(_secondaryWindow);
            _secondaryWindow = IntPtr.Zero;
            return false;
        }

        _secondaryGpuSceneRenderer?.Dispose();
        _secondaryGpuSceneRenderer = new SdlGpuSceneRenderer(
            LogManagedException,
            message => _logInfo?.Invoke(message),
            config.UseAntialiasing,
            config.UseMultipleCores,
            config.DebugScreen,
            config.DebugScene,
            config.DebugSkin,
            config.DebugModels,
            config.DebugParticleSystem);

        return true;
    }

    private void ConfigureRendererVsync(IntPtr renderer, KhVsyncMode mode, string rendererLabel)
    {
        if (renderer == IntPtr.Zero)
        {
            return;
        }

        int interval = (int)mode;
        if (SDL.SetRenderVSync(renderer, interval))
        {
            _logInfo?.Invoke($"SDL renderer vsync configured: renderer={rendererLabel}, mode={mode}, interval={interval}.");
            return;
        }

        _logWarn?.Invoke($"SDL SetRenderVSync failed for renderer={rendererLabel}, mode={mode}, interval={interval}: {SDL.GetError()}");
    }

    private void ConfigureFullscreenWindowMode(KhWindowMode windowMode, Params config)
    {
        if (_window == IntPtr.Zero)
        {
            return;
        }

        SDL.SetWindowBordered(_window, false);

        switch (windowMode)
        {
            case KhWindowMode.WindowedFullScreen:
                if (!SDL.SetWindowFullscreenMode(_window, IntPtr.Zero))
                {
                    _logWarn?.Invoke($"SDL SetWindowFullscreenMode(borderless) failed: {SDL.GetError()}");
                }

                if (!SDL.SetWindowFullscreen(_window, true))
                {
                    _logWarn?.Invoke($"SDL SetWindowFullscreen(windowed-fullscreen) failed: {SDL.GetError()}");
                }
                else
                {
                    _logInfo?.Invoke("Window mode: WindowedFullScreen (borderless desktop fullscreen).");
                }

                break;

            case KhWindowMode.FullScreen:
            default:
                if (!TrySetExclusiveFullscreenMode(config) &&
                    !SDL.SetWindowFullscreenMode(_window, IntPtr.Zero))
                {
                    _logWarn?.Invoke($"SDL SetWindowFullscreenMode(fallback borderless) failed: {SDL.GetError()}");
                }

                if (!SDL.SetWindowFullscreen(_window, true))
                {
                    _logWarn?.Invoke($"SDL SetWindowFullscreen(fullscreen) failed: {SDL.GetError()}");
                }
                else
                {
                    _logInfo?.Invoke("Window mode: FullScreen.");
                }

                break;
        }
    }

    private bool TrySetExclusiveFullscreenMode(Params config)
    {
        if (_window == IntPtr.Zero)
        {
            return false;
        }

        uint displayId = SDL.GetDisplayForWindow(_window);
        if (displayId == 0)
        {
            _logWarn?.Invoke($"SDL GetDisplayForWindow failed while selecting fullscreen mode: {SDL.GetError()}");
            return false;
        }

        int preferredWidth = Math.Max(640, config.MainScreenXRes);
        int preferredHeight = Math.Max(480, config.MainScreenYRes);
        if (!SDL.GetClosestFullscreenDisplayMode(
                displayId,
                preferredWidth,
                preferredHeight,
                0.0f,
                true,
                out SDL.DisplayMode closestMode))
        {
            _logWarn?.Invoke($"SDL GetClosestFullscreenDisplayMode failed for {preferredWidth}x{preferredHeight}: {SDL.GetError()}");
            return false;
        }

        if (!SDL.SetWindowFullscreenMode(_window, closestMode))
        {
            _logWarn?.Invoke($"SDL SetWindowFullscreenMode(exclusive) failed: {SDL.GetError()}");
            return false;
        }

        _logInfo?.Invoke(
            $"Requested exclusive fullscreen mode {closestMode.W}x{closestMode.H} @ {closestMode.RefreshRate:0.##}Hz.");
        return true;
    }

    private void LogSdlWindowState(string label)
    {
        if (_window == IntPtr.Zero || _logInfo is null)
        {
            return;
        }

        SDL.GetWindowPosition(_window, out int x, out int y);
        SDL.GetWindowSize(_window, out int width, out int height);
        uint windowId = SDL.GetWindowID(_window);
        SDL.WindowFlags flags = SDL.GetWindowFlags(_window);
        _logInfo($"SDL window {label}: id={windowId}, pos=({x},{y}), size={width}x{height}, flags={flags}");
    }

    private void UpdatePrimaryMouseCoordinateMapping()
    {
        if (_window == IntPtr.Zero)
        {
            return;
        }

        int logicalWidth = _primaryLogicalRenderWidth > 0
            ? _primaryLogicalRenderWidth
            : Math.Max(640, _config?.MainScreenXRes ?? 640);
        int logicalHeight = _primaryLogicalRenderHeight > 0
            ? _primaryLogicalRenderHeight
            : Math.Max(480, _config?.MainScreenYRes ?? 480);

        if (SDL.GetWindowSize(_window, out int windowWidth, out int windowHeight))
        {
            _eventQueue.ConfigureLogicalMouseCoordinates(windowWidth, windowHeight, logicalWidth, logicalHeight);
        }
    }

    private static bool ScreenHasActiveShader(SkinScreen? screen)
    {
        if (screen is null)
        {
            return false;
        }

        if (screen.BackgroundObject is { Visible: true } backgroundObject &&
            GpuShaderEffectSupport.TryNormalizeSupportedName(backgroundObject.ShaderName, out _))
        {
            return true;
        }

        if (screen.Scene.Entries.Count > 0)
        {
            foreach (KHSceneEntry entry in screen.Scene.Entries)
            {
                if (!entry.Object.Visible)
                {
                    continue;
                }

                if (GpuShaderEffectSupport.TryNormalizeSupportedName(entry.Object.ShaderName, out _))
                {
                    return true;
                }
            }

            return false;
        }

        foreach (UIObject obj in screen.Objects)
        {
            if (!obj.Visible)
            {
                continue;
            }

            if (GpuShaderEffectSupport.TryNormalizeSupportedName(obj.ShaderName, out _))
            {
                return true;
            }
        }

        return false;
    }

    private bool ShouldSuspendPresentation()
    {
        if (_window == IntPtr.Zero)
        {
            return true;
        }

        SDL.WindowFlags flags = SDL.GetWindowFlags(_window);
        bool hidden = (flags & SDL.WindowFlags.Hidden) != 0;
        bool minimized = (flags & SDL.WindowFlags.Minimized) != 0;
        return hidden || minimized;
    }

    private bool HasWindowInputFocus()
    {
        if (_window == IntPtr.Zero)
        {
            return false;
        }

        SDL.WindowFlags windowFlags = SDL.GetWindowFlags(_window);
        bool hasInputFocusByQueue = _eventQueue.HasInputFocus;
        bool hasInputFocusByFlag = (windowFlags & SDL.WindowFlags.InputFocus) != 0;
        bool hasMouseFocusByFlag = (windowFlags & SDL.WindowFlags.MouseFocus) != 0;
        bool hasFocusByWindowHandle = SDL.GetKeyboardFocus() == _window || SDL.GetMouseFocus() == _window;
        return hasInputFocusByQueue || hasInputFocusByFlag || hasMouseFocusByFlag || hasFocusByWindowHandle;
    }

    private bool TryRecoverWindowVisibility(string reason, bool allowWhenUnfocused = false)
    {
        if (_window == IntPtr.Zero)
        {
            return false;
        }

        if (!allowWhenUnfocused && !HasWindowInputFocus())
        {
            return false;
        }

        long now = Environment.TickCount64;
        if (now < _nextWindowRecoveryTick)
        {
            return !ShouldSuspendPresentation();
        }

        _nextWindowRecoveryTick = now + 1000L;

        SDL.ShowWindow(_window);
        SDL.RestoreWindow(_window);
        SDL.RaiseWindow(_window);

        LogSdlWindowState($"recovery [{reason}]");
        return !ShouldSuspendPresentation();
    }

    private void FocusPrimaryWindow(string reason)
    {
        if (_window == IntPtr.Zero)
        {
            return;
        }

        SDL.ShowWindow(_window);
        SDL.RestoreWindow(_window);
        if (!SDL.RaiseWindow(_window))
        {
            _logWarn?.Invoke($"SDL RaiseWindow failed during {reason}: {SDL.GetError()}");
        }

        SDL.SyncWindow(_window);
        LogSdlWindowState($"focus [{reason}]");
    }


    private bool EnsureGpuSceneRenderTarget(int width, int height)
    {
        if (width <= 0 || height <= 0 || _renderer == IntPtr.Zero)
        {
            return false;
        }

        if (_gpuSceneRenderTarget != IntPtr.Zero &&
            _gpuSceneRenderTargetWidth == width &&
            _gpuSceneRenderTargetHeight == height)
        {
            return true;
        }

        DestroyGpuSceneRenderTarget();
        _gpuSceneRenderTarget = SDL.CreateTexture(
            _renderer,
            SDL.PixelFormat.ARGB8888,
            SDL.TextureAccess.Target,
            width,
            height);
        if (_gpuSceneRenderTarget == IntPtr.Zero)
        {
            _logWarn?.Invoke($"SDL CreateTexture failed for shader render target: {SDL.GetError()}");
            return false;
        }

        _gpuSceneRenderTargetWidth = width;
        _gpuSceneRenderTargetHeight = height;
        SDL.SetTextureBlendMode(_gpuSceneRenderTarget, SDL.BlendMode.None);
        SDL.SetTextureAlphaMod(_gpuSceneRenderTarget, 255);
        SDL.SetTextureColorMod(_gpuSceneRenderTarget, 255, 255, 255);
        return true;
    }

    private void DestroyGpuSceneRenderTarget()
    {
        if (_gpuSceneRenderTarget != IntPtr.Zero)
        {
            SDL.DestroyTexture(_gpuSceneRenderTarget);
            _gpuSceneRenderTarget = IntPtr.Zero;
        }

        _gpuSceneRenderTargetWidth = 0;
        _gpuSceneRenderTargetHeight = 0;
    }

    private bool RenderGpuSceneWithShader(FrontendSnapshot snapshot, string shaderName, KHRect? shaderRegion, int width, int height)
    {
        int logicalWidth = Math.Max(1, _config?.MainScreenXRes ?? width);
        int logicalHeight = Math.Max(1, _config?.MainScreenYRes ?? height);
        if (_renderer == IntPtr.Zero ||
            _gpuSceneRenderer is null ||
            string.IsNullOrWhiteSpace(shaderName) ||
            !EnsureGpuSceneRenderTarget(logicalWidth, logicalHeight))
        {
            return false;
        }

        if (_gpuShaderEffectManager?.Prepare(
                _renderer,
                shaderName,
                shaderRegion,
                snapshot.Skin,
                snapshot.FrameTicks,
                snapshot.LastInputTicks,
                logicalWidth,
                logicalHeight) != true)
        {
            return false;
        }

        SDL.SetGPURenderState(_renderer, IntPtr.Zero);
        if (!SDL.SetRenderTarget(_renderer, _gpuSceneRenderTarget))
        {
            _logWarn?.Invoke($"SDL SetRenderTarget failed for shader scene render: {SDL.GetError()}");
            return false;
        }

        bool sceneRendered;
        try
        {
            sceneRendered = _gpuSceneRenderer.Render(_renderer, logicalWidth, logicalHeight);
        }
        finally
        {
            SDL.SetRenderTarget(_renderer, IntPtr.Zero);
        }

        if (!sceneRendered)
        {
            return false;
        }

        if (!SDL.FlushRenderer(_renderer))
        {
            _logWarn?.Invoke($"SDL FlushRenderer failed before shader scene presentation: {SDL.GetError()}");
        }

        PrepareTextureBackbuffer(_gpuSceneRenderTarget);

        bool shaderApplied = _gpuShaderEffectManager?.Apply(
            _renderer,
            _gpuSceneRenderTarget,
            shaderName,
                shaderRegion,
                snapshot.Skin,
                snapshot.FrameTicks,
                snapshot.LastInputTicks,
                logicalWidth,
                logicalHeight,
                uniformsAlreadyUpdated: true) == true;
        if (!shaderApplied)
        {
            SDL.SetGPURenderState(_renderer, IntPtr.Zero);
            return false;
        }

        RenderPreparedTextureQuadToBackbuffer(
            _gpuSceneRenderTarget,
            logicalWidth,
            logicalHeight);
        SDL.SetGPURenderState(_renderer, IntPtr.Zero);
        CaptureDebugFrameIfNeeded(snapshot.FrameTicks);
        CaptureMngFrameIfNeeded(_renderer, "primary", snapshot.FrameTicks);
        SDL.RenderPresent(_renderer);
        return true;
    }


    private void ConfigureDebugCapture(Params config, IKhameleonLogger logger)
    {
        _debugCaptureRemainingFrames = Math.Max(0, config.DebugCaptureFrames);
        _debugCaptureFrameIndex = 0;
        _debugCaptureDirectory = null;
        if (_debugCaptureRemainingFrames <= 0)
        {
            return;
        }

        string configuredPath = string.IsNullOrWhiteSpace(config.DebugCapturePath)
            ? Path.Combine("debug-captures")
            : config.DebugCapturePath.Trim();
        string baseDirectory = Path.IsPathRooted(configuredPath)
            ? configuredPath
            : Path.Combine(_appRoot, configuredPath);
        _debugCaptureDirectory = Path.Combine(baseDirectory, DateTimeOffset.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
        Directory.CreateDirectory(_debugCaptureDirectory);
        logger.Info($"Debug frame capture enabled: {_debugCaptureRemainingFrames} frame(s), path={_debugCaptureDirectory}");
    }

    private void ConfigureMngWrite(Params config, IKhameleonLogger logger)
    {
        _mngCaptureSession?.Dispose();
        _mngCaptureSession = null;
        if (string.IsNullOrWhiteSpace(config.MngWritePath))
        {
            return;
        }

        _mngCaptureSession = MngCaptureSession.Create(config.MngWritePath, _appRoot, logger.Info, logger.Warn);
    }

    private void CaptureDebugFrameIfNeeded(long frameTicks)
    {
        if (_debugCaptureRemainingFrames <= 0 || _renderer == IntPtr.Zero || string.IsNullOrWhiteSpace(_debugCaptureDirectory))
        {
            return;
        }

        IntPtr surface = SDL.RenderReadPixels(_renderer, null);
        if (surface == IntPtr.Zero)
        {
            _logWarn?.Invoke($"SDL RenderReadPixels failed during debug frame capture: {SDL.GetError()}");
            _debugCaptureRemainingFrames = 0;
            return;
        }

        IntPtr convertedSurface = IntPtr.Zero;
        try
        {
            SDL.Surface surfaceInfo = Marshal.PtrToStructure<SDL.Surface>(surface);
            IntPtr captureSurface = surface;
            if (surfaceInfo.Format != SDL.PixelFormat.ARGB8888)
            {
                convertedSurface = SDL.ConvertSurface(surface, SDL.PixelFormat.ARGB8888);
                if (convertedSurface == IntPtr.Zero)
                {
                    _logWarn?.Invoke($"SDL ConvertSurface failed during debug frame capture: {SDL.GetError()}");
                    _debugCaptureRemainingFrames = 0;
                    return;
                }

                captureSurface = convertedSurface;
                surfaceInfo = Marshal.PtrToStructure<SDL.Surface>(captureSurface);
            }

            if (surfaceInfo.Pixels == IntPtr.Zero || surfaceInfo.Width <= 0 || surfaceInfo.Height <= 0 || surfaceInfo.Pitch <= 0)
            {
                _debugCaptureRemainingFrames = 0;
                return;
            }

            string fileName = $"frame-{_debugCaptureFrameIndex:000000}-ticks-{frameTicks}.png";
            SdlPngImageWriter.WriteArgb32Png(
                Path.Combine(_debugCaptureDirectory, fileName),
                surfaceInfo.Pixels,
                surfaceInfo.Pitch,
                Math.Min(surfaceInfo.Width, 640),
                Math.Min(surfaceInfo.Height, 480));
            _debugCaptureFrameIndex++;
            _debugCaptureRemainingFrames--;
            if (_debugCaptureRemainingFrames == 0)
            {
                _logInfo?.Invoke($"Debug frame capture complete: {_debugCaptureFrameIndex} frame(s) in {_debugCaptureDirectory}");
            }
        }
        catch (Exception ex)
        {
            _debugCaptureRemainingFrames = 0;
            _logException?.Invoke($"Debug frame capture failed: {ex}");
        }
        finally
        {
            if (convertedSurface != IntPtr.Zero)
            {
                SDL.DestroySurface(convertedSurface);
            }

            SDL.DestroySurface(surface);
        }
    }

    private void CaptureMngFrameIfNeeded(IntPtr renderer, string rendererLabel, long frameTicks)
    {
        if (_mngCaptureSession is null || renderer == IntPtr.Zero)
        {
            return;
        }

        IntPtr surface = SDL.RenderReadPixels(renderer, null);
        if (surface == IntPtr.Zero)
        {
            _logWarn?.Invoke($"SDL RenderReadPixels failed during MNG capture for {rendererLabel}: {SDL.GetError()}");
            _mngCaptureSession.CloseWriter(rendererLabel);
            return;
        }

        IntPtr convertedSurface = IntPtr.Zero;
        try
        {
            SDL.Surface surfaceInfo = Marshal.PtrToStructure<SDL.Surface>(surface);
            IntPtr captureSurface = surface;
            if (surfaceInfo.Format != SDL.PixelFormat.ARGB8888)
            {
                convertedSurface = SDL.ConvertSurface(surface, SDL.PixelFormat.ARGB8888);
                if (convertedSurface == IntPtr.Zero)
                {
                    _logWarn?.Invoke($"SDL ConvertSurface failed during MNG capture for {rendererLabel}: {SDL.GetError()}");
                    _mngCaptureSession.CloseWriter(rendererLabel);
                    return;
                }

                captureSurface = convertedSurface;
                surfaceInfo = Marshal.PtrToStructure<SDL.Surface>(captureSurface);
            }

            if (surfaceInfo.Pixels == IntPtr.Zero || surfaceInfo.Width <= 0 || surfaceInfo.Height <= 0 || surfaceInfo.Pitch <= 0)
            {
                return;
            }

            _mngCaptureSession.WriteFrame(rendererLabel, surfaceInfo.Width, surfaceInfo.Height, surfaceInfo.Pixels, surfaceInfo.Pitch, frameTicks);
        }
        catch (Exception ex)
        {
            _logException?.Invoke($"MNG capture failed for {rendererLabel}: {ex}");
            _mngCaptureSession.CloseWriter(rendererLabel);
        }
        finally
        {
            if (convertedSurface != IntPtr.Zero)
            {
                SDL.DestroySurface(convertedSurface);
            }

            SDL.DestroySurface(surface);
        }
    }

    private void CaptureDirectGpuMngFrame(
        uint width,
        uint height,
        SDL.GPUTextureFormat format,
        IntPtr pixels,
        int pitch,
        long frameTicks)
    {
        if (_mngCaptureSession is null || pixels == IntPtr.Zero)
        {
            return;
        }

        bool sourceIsRgba = format is SDL.GPUTextureFormat.R8G8B8A8Unorm or SDL.GPUTextureFormat.R8G8B8A8UnormSRGB;
        bool sourceIsBgra = format is SDL.GPUTextureFormat.B8G8R8A8Unorm or SDL.GPUTextureFormat.B8G8R8A8UnormSRGB;
        if (!sourceIsRgba && !sourceIsBgra)
        {
            _logWarn?.Invoke($"MNG capture does not support SDL_GPU swapchain format {format}.");
            _mngCaptureSession.CloseWriter("primary");
            return;
        }

        _mngCaptureSession.WriteFrame(
            "primary",
            checked((int)width),
            checked((int)height),
            pixels,
            pitch,
            frameTicks,
            sourceIsRgba);
    }

    private void RenderSecondaryDisplay(FrontendSnapshot snapshot, IKhameleonLogger logger)
    {
        Skin? secondarySkin = snapshot.SecondarySkin;
        if (secondarySkin?.CurrentScreen is null)
        {
            if (_secondaryWindowOpen)
            {
                DestroySecondaryWindow();
                logger.Info("Destroyed secondary SDL window because the current skin has no secondary screen.");
            }

            return;
        }

        if (!_secondaryWindowOpen || _secondaryGpuSceneRenderer is null || _secondaryRenderer == IntPtr.Zero)
        {
            if (_config is null || !CreateSecondaryWindow(_config, logger))
            {
                return;
            }

            _secondaryWindowOpen = true;
            logger.Info($"Created secondary SDL window for display 2 at {Math.Max(320, _config.SecondScreenXRes)}x{Math.Max(240, _config.SecondScreenYRes)}.");
        }

        if (_secondaryGpuSceneRenderer is null || _secondaryDirectGpuDraw is null)
        {
            return;
        }

        FrontendSnapshot secondarySnapshot = CreateSecondarySnapshot(snapshot, secondarySkin);
        UiAssetResolutionContext? secondaryAssetResolutionContext = null;
        if (_config is not null)
        {
            secondaryAssetResolutionContext = ManagedMediaResolver.BuildResolutionContext(_config, _appRoot, secondarySnapshot);
        }

        _secondaryGpuSceneRenderer.UpdateSnapshot(secondarySnapshot, secondaryAssetResolutionContext);
        if (!SDL.GetWindowSizeInPixels(_secondaryWindow, out int outputWidth, out int outputHeight))
        {
            outputWidth = Math.Max(320, _config?.SecondScreenXRes ?? 320);
            outputHeight = Math.Max(240, _config?.SecondScreenYRes ?? 240);
        }

        outputWidth = Math.Max(1, outputWidth);
        outputHeight = Math.Max(1, outputHeight);
        int logicalWidth = Math.Max(320, _config?.SecondScreenXRes ?? outputWidth);
        int logicalHeight = Math.Max(240, _config?.SecondScreenYRes ?? outputHeight);
        _secondaryDirectGpuDraw.BeginRecording(logicalWidth, logicalHeight);
        if (_secondaryGpuSceneRenderer.Render(_secondaryRenderer, logicalWidth, logicalHeight))
        {
            _secondaryDirectGpuDraw.Present();
        }
    }

    private static FrontendSnapshot CreateSecondarySnapshot(FrontendSnapshot snapshot, Skin secondarySkin)
    {
        return new FrontendSnapshot(
            snapshot.AppState,
            snapshot.SkinFile,
            snapshot.CurrentEmulator,
            snapshot.CurrentCategory,
            snapshot.SelectedRom,
            snapshot.SelectedGameDescription,
            snapshot.SelectedCloneOf,
            snapshot.SelectedCloneNames,
            snapshot.ActivePane,
            snapshot.ShowGrid,
            snapshot.ModelWireframeOnly,
            snapshot.ModelFirstSegmentDiagnostic,
            secondarySkin,
            null,
            snapshot.ActiveAnimationEventCode,
            snapshot.ActiveAnimationStartedTicks,
            snapshot.FrameTicks,
            snapshot.LastInputTicks);
    }


    private void RenderTextureToBackbuffer(IntPtr texture)
    {
        if (_renderer == IntPtr.Zero || texture == IntPtr.Zero)
        {
            return;
        }

        PrepareTextureBackbuffer(texture);
        RenderPreparedTextureToBackbuffer(texture);
    }

    private void PrepareTextureBackbuffer(IntPtr texture)
    {
        if (_renderer == IntPtr.Zero || texture == IntPtr.Zero)
        {
            return;
        }

        SDL.SetRenderDrawColor(_renderer, 0, 0, 0, 255);
        SDL.RenderClear(_renderer);
        SDL.SetRenderDrawColor(_renderer, 255, 255, 255, 255);
        SDL.SetTextureBlendMode(texture, SDL.BlendMode.None);
        SDL.SetTextureAlphaMod(texture, 255);
        SDL.SetTextureColorMod(texture, 255, 255, 255);
    }

    private void RenderPreparedTextureToBackbuffer(IntPtr texture)
    {
        if (_renderer == IntPtr.Zero || texture == IntPtr.Zero)
        {
            return;
        }

        bool rendered = SDL.RenderTexture(_renderer, texture, IntPtr.Zero, IntPtr.Zero);
        if (!rendered)
        {
            _logWarn?.Invoke($"SDL RenderTexture failed: {SDL.GetError()}");
        }
    }

    private void RenderPreparedTextureQuadToBackbuffer(IntPtr texture, int width, int height)
    {
        if (_renderer == IntPtr.Zero || texture == IntPtr.Zero)
        {
            return;
        }

        float drawWidth = Math.Max(1.0f, width);
        float drawHeight = Math.Max(1.0f, height);
        SDL.FColor vertexColor = new SDL.FColor(1.0f, 1.0f, 1.0f, 1.0f);
        SDL.Vertex[] vertices =
        [
            new SDL.Vertex
            {
                Position = new SDL.FPoint { X = 0.0f, Y = 0.0f },
                Color = vertexColor,
                TexCoord = new SDL.FPoint { X = 0.0f, Y = 0.0f }
            },
            new SDL.Vertex
            {
                Position = new SDL.FPoint { X = drawWidth, Y = 0.0f },
                Color = vertexColor,
                TexCoord = new SDL.FPoint { X = 1.0f, Y = 0.0f }
            },
            new SDL.Vertex
            {
                Position = new SDL.FPoint { X = drawWidth, Y = drawHeight },
                Color = vertexColor,
                TexCoord = new SDL.FPoint { X = 1.0f, Y = 1.0f }
            },
            new SDL.Vertex
            {
                Position = new SDL.FPoint { X = 0.0f, Y = drawHeight },
                Color = vertexColor,
                TexCoord = new SDL.FPoint { X = 0.0f, Y = 1.0f }
            }
        ];
        int[] indices = [0, 1, 2, 0, 2, 3];
        bool rendered = SDL.RenderGeometry(_renderer, IntPtr.Zero, vertices, vertices.Length, indices, indices.Length);
        if (!rendered)
        {
            _logWarn?.Invoke($"SDL RenderGeometry failed for shader presentation: {SDL.GetError()}");
        }
    }

    private void DestroySecondaryWindow()
    {
        _mngCaptureSession?.CloseWriter("secondary");
        _secondaryGpuSceneRenderer?.Dispose();
        _secondaryGpuSceneRenderer = null;

        _secondaryDirectGpuDraw?.Dispose();
        _secondaryDirectGpuDraw = null;
        _secondaryDirectGpuContext?.Dispose();
        _secondaryDirectGpuContext = null;
        _secondaryRenderer = IntPtr.Zero;

        if (_secondaryWindow != IntPtr.Zero)
        {
            SDL.DestroyWindow(_secondaryWindow);
            _secondaryWindow = IntPtr.Zero;
        }

        _secondaryWindowOpen = false;
    }

    private void FlushRendererBeforeDisposal(IntPtr renderer, string rendererLabel)
    {
        if (renderer != IntPtr.Zero && !SDL.FlushRenderer(renderer))
        {
            _logWarn?.Invoke($"SDL FlushRenderer failed before disposing {rendererLabel} renderer resources: {SDL.GetError()}");
        }
    }

    private void OnApplicationThreadException(object sender, ThreadExceptionEventArgs e)
    {
        LogManagedException("UI thread exception", e.Exception);
    }

    private void OnUnhandledException(object? sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            LogManagedException("Unhandled exception", exception);
        }
    }

    private void LogManagedException(string context, Exception exception)
    {
        if (_config?.LogExceptions != true)
        {
            return;
        }

        _logException?.Invoke($"{context}: {exception}");
    }

    private static int ComputeDepthBits(int zResolution)
    {
        int depth = 0;
        while (zResolution > 1)
        {
            depth++;
            zResolution >>= 1;
        }

        return depth;
    }
}




