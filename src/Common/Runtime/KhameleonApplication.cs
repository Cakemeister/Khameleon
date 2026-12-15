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

using Khameleon.Common.Config;
using Khameleon.Common.Diagnostics;
using Khameleon.Common.Misc;
using Khameleon.Common.Runtime.Interfaces;
using Khameleon.LibCore.Animation;
using Khameleon.LibCore.IO;
using Khameleon.LibCore.Input;
using Khameleon.LibCore.Configuration;
using Khameleon.LibCore.UI;
using System.Threading;

namespace Khameleon.Common.Runtime;

public sealed class KhameleonApplication
{
    private readonly INativeWindowHost _windowHost;
    private readonly IRenderBackend _renderBackend;
    private readonly IInputBackend _inputBackend;
    private readonly IAudioBackend _audioBackend;
    private readonly IMediaBackend _mediaBackend;
    private readonly IProcessLauncher _processLauncher;

    // Set when Run fails; a one-paragraph description the host can show the user.
    public string? FatalError { get; private set; }

    public KhameleonApplication(
        INativeWindowHost windowHost,
        IRenderBackend renderBackend,
        IInputBackend inputBackend,
        IAudioBackend audioBackend,
        IMediaBackend mediaBackend,
        IProcessLauncher processLauncher)
    {
        _windowHost = windowHost;
        _renderBackend = renderBackend;
        _inputBackend = inputBackend;
        _audioBackend = audioBackend;
        _mediaBackend = mediaBackend;
        _processLauncher = processLauncher;
    }

    public int Run(string[] args, string appName = "Khameleon")
    {
        DirManager dirManager = new DirManager();
        dirManager.SetAppPath(DirManager.LocateAppRoot() ?? Directory.GetCurrentDirectory());
        dirManager.RestoreCwd();

        string appRoot = dirManager.GetAppPath();
        KhameleonPaths paths = KhameleonPaths.FromWorkingDirectory(appRoot, appName);
        KhameleonRunOptions runOptions = KhameleonRunOptions.Parse(
            args,
            allowConfigFile: string.Equals(appName, "Khameleon", StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(runOptions.ConfigFileName))
        {
            paths = paths with
            {
                ConfigFile = Path.Combine(paths.ConfigDirectory, runOptions.ConfigFileName)
            };
        }

        using IKhameleonLogger logger = new KhameleonLogger(paths.LogFile);
        logger.Info($"Starting {appName} from {appRoot}");
        if (!string.IsNullOrWhiteSpace(runOptions.ConfigFileName))
        {
            logger.Info($"Applied config file override: {runOptions.ConfigFileName}");
        }

        if (runOptions.RunDuration is { } configuredRunDuration)
        {
            logger.Info($"Applied run duration override: {configuredRunDuration.TotalMilliseconds:0} ms");
        }

        Params? libcoreParams = null;
        try
        {
            if (!CaseInsensitivePath.FileExists(paths.ConfigFile))
            {
                throw new FileNotFoundException(
                    $"Khameleon could not find its data folder. It looked for config and skins folders in the working directory and beside the program, and expected the config file at '{paths.ConfigFile}'.",
                    paths.ConfigFile);
            }

            logger.Info($"Loading config file {paths.ConfigFile}");
            libcoreParams = new Params();
            if (!libcoreParams.Load(paths.ConfigFile))
            {
                throw new InvalidDataException($"Unable to parse Khameleon config file '{paths.ConfigFile}'.");
            }

            if (libcoreParams.LoadLocalSettings(paths.ConfigDirectory))
            {
                logger.Info($"Loaded machine settings {Path.Combine(paths.ConfigDirectory, Params.LocalSettingsFileName)}: emulators folder '{libcoreParams.EmulatorsFolder}'");
            }

            ConfiguredPath.EmulatorsFolder = libcoreParams.EmulatorsFolder;

            logger.Info($"Config load complete: default emulator {libcoreParams.DefaultEmulator}, default category {libcoreParams.DefaultGameCategory}, skin {libcoreParams.SkinFile}");
            libcoreParams.AppName = appName;
            FrontendSceneDiagnostics.LogInfo = libcoreParams.DebugScene >= 9 ? logger.Info : null;
            UiAssetResolverDiagnostics.Level = libcoreParams.DebugImages;
            UiAssetResolverDiagnostics.LogInfo = libcoreParams.DebugImages >= 9 ? logger.Info : null;
            ApplyDailySkin(libcoreParams, appRoot, logger);
            ApplyCommandLineOverrides(libcoreParams, args, logger);
            logger.SetLevel(libcoreParams.LogLevel);
            _inputBackend.Configure(libcoreParams, paths, logger);

            logger.Info($"Window backend: {_windowHost.BackendName}, renderer backend: {_renderBackend.BackendName}");
            logger.Info($"Input backend: {_inputBackend.BackendName}, audio backend: {_audioBackend.BackendName}, media backend: {_mediaBackend.BackendName}");
            logger.Info($"Configured resolution: {libcoreParams.GetMainResolution()}, window_mode={libcoreParams.WindowMode}, fullscreen={libcoreParams.Fullscreen}");
            logger.Info($"Rendering config: use_antialiasing={libcoreParams.UseAntialiasing}, use_multiple_cores={libcoreParams.UseMultipleCores}, vsync_mode={libcoreParams.VsyncMode} ({(int)libcoreParams.VsyncMode})");

            KhameleonFrontend frontend = KhameleonFrontend.Load(paths, libcoreParams, _processLauncher, logger);

            if (!_windowHost.CreateWindow(libcoreParams, logger))
            {
                logger.Error("Failed to create the main window.");
                return 1;
            }

            if (!_windowHost.Initialize(libcoreParams, logger))
            {
                logger.Error("Failed to initialize the main window.");
                return 1;
            }

            if (!_renderBackend.Initialize(_windowHost, libcoreParams, logger))
            {
                logger.Error("Failed to initialize the render backend.");
                return 1;
            }

            _mediaBackend.Initialize(libcoreParams, logger);
            _audioBackend.Startup(libcoreParams, logger);
            frontend.Startup();

            bool done = false;
            DateTimeOffset runStartedUtc = DateTimeOffset.UtcNow;
            TimeSpan? runDuration = runOptions.RunDuration;
            bool runDurationElapsed = false;
            FramePacer framePacer = new();
            // KHDEBUG_AUTO_NEXT_MS=<ms>: after 5 seconds, fires NextItem every <ms>, as if Down were held (each next
            // fire is scheduled from when the last one fired, like SDL key repeat) -- a
            // scripted way to change games for timing tests (with KHDEBUG_FRAME_LOG=1 and -runms).
            long autoNextMs = long.TryParse(Environment.GetEnvironmentVariable("KHDEBUG_AUTO_NEXT_MS"), out long parsedAutoNextMs)
                ? Math.Max(0, parsedAutoNextMs)
                : 0;
            long nextAutoNextTicks = AnimationClock.Milliseconds + 5000;
            while (!done)
            {
                bool keepWindowAlive = _windowHost.PumpEvents(logger);
                if (!keepWindowAlive)
                {
                    frontend.BeginShutdown();
                }

                _inputBackend.Poll(logger);
                while (_inputBackend.TryDequeueEvent(out FiredInputEvent firedEvent))
                {
                    frontend.HandleEvent(firedEvent);
                    if (_audioBackend is IAudioEventSink audioEventSink)
                    {
                        EventCode audioEventCode = frontend.LastSoundEventCode;
                        audioEventSink.OnFrontendEvent(audioEventCode, logger);
                    }
                }

                if (autoNextMs > 0 && AnimationClock.Milliseconds >= nextAutoNextTicks)
                {
                    nextAutoNextTicks = AnimationClock.Milliseconds + autoNextMs;
                    Console.Error.WriteLine("TRACE auto next");
                    frontend.HandleEvent(new FiredInputEvent { EventCode = EventCode.NextItem });
                }

                if (_inputBackend.ExitRequested)
                {
                    frontend.BeginShutdown();
                }

                if (_audioBackend is IAudioEventSink pendingSoundSink)
                {
                    pendingSoundSink.OnFrontendEvent(frontend.TakePendingSoundEvent(), logger);
                }

                frontend.WindowHasFocus = _windowHost.HasInputFocus;
                FrontendSnapshot snapshot = frontend.Tick();
                _audioBackend.Update(logger);
                _renderBackend.Render(snapshot, logger);
                done = snapshot.AppState == ApplicationState.Done;
                framePacer.Wait();

                if (!_windowHost.IsInteractive && snapshot.AppState == ApplicationState.Normal)
                {
                    frontend.BeginShutdown();
                }

                // Once: shutdown can hold for the exit sound, and this would otherwise ask again every frame meanwhile.
                if (!done
                    && !runDurationElapsed
                    && runDuration is { } maxRunDuration
                    && DateTimeOffset.UtcNow - runStartedUtc >= maxRunDuration)
                {
                    runDurationElapsed = true;
                    logger.Info($"Run duration elapsed after {maxRunDuration.TotalMilliseconds:0} ms; requesting shutdown.");
                    frontend.BeginShutdown();
                }
            }

            _audioBackend.Shutdown(logger);
            _renderBackend.Shutdown(logger);
            logger.Info("Khameleon shutdown complete");
            GC.KeepAlive(_processLauncher);
            return 0;
        }
        catch (Exception ex)
        {
            // Always recorded, whatever the Log setting: a failed run must leave something to report.
            logger.Fatal($"Unhandled exception: {ex}");
            FatalError = $"{ex.Message}{Environment.NewLine}{Environment.NewLine}Details were written to {paths.LogFile}.";
            return 1;
        }
    }

    // The daily skin rotation: when the configuration lists skins, today's pick replaces SkinFile. It runs before the
    // command-line overrides, so an explicit skin on the command line (a Konfig preview, a capture) still wins.
    private static void ApplyDailySkin(Params libcoreParams, string appRoot, IKhameleonLogger logger)
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        string? dailySkin = libcoreParams.GetDailySkin(today);
        if (string.IsNullOrWhiteSpace(dailySkin))
        {
            return;
        }

        long julianDay = Params.JulianDayNumber(today);
        if (!CaseInsensitivePath.FileExists(Path.Combine(appRoot, "skins", dailySkin)))
        {
            logger.Warn($"Daily skin {dailySkin} (julian day {julianDay}, {libcoreParams.DailySkins.Count} skins) was not found; using {libcoreParams.SkinFile}");
            return;
        }

        libcoreParams.SkinFile = dailySkin;
        logger.Info($"Applied daily skin: {dailySkin} (julian day {julianDay} mod {libcoreParams.DailySkins.Count} skins)");
    }

    private static void ApplyCommandLineOverrides(Params libcoreParams, string[] args, IKhameleonLogger logger)
        => ParamsCommandLine.ApplyTo(libcoreParams, args, logger);

    private sealed class FramePacer
    {
        private const int TargetFrameMilliseconds = 8;
        private long _nextFrameTicks = Environment.TickCount64 + TargetFrameMilliseconds;

        public void Wait()
        {
            long now = Environment.TickCount64;
            long remaining = _nextFrameTicks - now;
            if (remaining > 0)
            {
                Thread.Sleep((int)Math.Min(remaining, TargetFrameMilliseconds));
            }
            else
            {
                Thread.Yield();
            }

            now = Environment.TickCount64;
            _nextFrameTicks = Math.Max(_nextFrameTicks + TargetFrameMilliseconds, now + TargetFrameMilliseconds);
        }
    }
}
