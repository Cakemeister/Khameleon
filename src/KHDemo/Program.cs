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

using System.Diagnostics;
using System.Globalization;
using System.CommandLine;
using System.CommandLine.Parsing;
using Khameleon.Common.Diagnostics;
using Khameleon.Common.Misc;
using Khameleon.Common.Models3D;
using Khameleon.Common.Runtime;
using Khameleon.Common.Runtime.Interfaces;
using Khameleon.Ffmpeg;
using Khameleon.LibCore.Configuration;
using Khameleon.LibCore.Input;
using Khameleon.LibCore.IO;
using Khameleon.LibCore.Primitives;
using Khameleon.LibCore.Scene;
using Khameleon.LibCore.Sound;
using Khameleon.LibCore.UI;
using Khameleon.Backend;
using Khameleon.Backend.Null;
using Khameleon.Backend.Sdl;
using Khameleon.Sdl;

internal static class Program
{
    private const int DefaultSkinSeconds = 12;
    private const int SkinTransitionCooldownMilliseconds = 350;
    private const string DemoCategoryFile = "demogames.kat";

    private static int Main(string[] args)
    {
        SdlSystem.Init(SdlInitFlags.Video | SdlInitFlags.Audio | SdlInitFlags.EventThread);

        int exitCode = 1;
        try
        {
            exitCode = Run(args);
        }
        catch (Exception ex)
        {
            s_fatalError = ex.ToString();
            exitCode = 1;
        }
        finally
        {
            if (s_fatalError is not null)
            {
                Console.Error.WriteLine($"KHDemo failed to start or stopped unexpectedly:{Environment.NewLine}{s_fatalError}");
                SdlSystem.ShowErrorMessage("KHDemo", s_fatalError);
            }

            if (SdlSystem.InitializedFlags != SdlInitFlags.None)
            {
                SdlSystem.Quit();
            }
        }

        return exitCode;
    }

    // Set when the demo fails; shown to the user by Main, since KHDemo has no console on Windows.
    private static string? s_fatalError;

    private static int Run(string[] args)
    {
        DemoOptions options = DemoOptions.Parse(args);
        string appRoot = DirManager.LocateAppRoot() ?? Path.GetFullPath(Directory.GetCurrentDirectory());

        DirManager dirManager = new DirManager();
        dirManager.SetAppPath(appRoot);
        dirManager.RestoreCwd();

        string configDirectory = Path.Combine(appRoot, "config");
        KhameleonPaths paths = new(
            appRoot,
            configDirectory,
            Path.Combine(configDirectory, "khameleon.kfg"),
            Path.Combine(configDirectory, "khameleon.evt"),
            Path.Combine(configDirectory, "khdemo.nfo"),
            Path.Combine(appRoot, "khdemo.log"));

        using IKhameleonLogger logger = new KhameleonLogger(paths.LogFile);
        logger.Info($"Starting KHDemo from {appRoot}");

        if (!File.Exists(paths.ConfigFile))
        {
            logger.Fatal($"Khameleon config file not found: {paths.ConfigFile}");
            s_fatalError = $"KHDemo could not find its data folder. It looked for config and skins folders in the working directory and beside the program, and expected the config file at '{paths.ConfigFile}'.";
            return 1;
        }

        Params libcoreParams = new Params();
        if (!libcoreParams.Load(paths.ConfigFile))
        {
            logger.Error($"Unable to parse Khameleon config file '{paths.ConfigFile}'.");
            return 1;
        }

        libcoreParams.LoadLocalSettings(Path.GetDirectoryName(paths.ConfigFile) ?? appRoot);
        ConfiguredPath.EmulatorsFolder = libcoreParams.EmulatorsFolder;

        logger.SetLevel(libcoreParams.LogLevel);

        List<string> skinList = LoadDemoSkinList(appRoot, logger, options.Skins);
        if (skinList.Count == 0)
        {
            logger.Error("No demo skins are available.");
            return 1;
        }

        libcoreParams.AppName = "Khameleon Demo";
        libcoreParams.SkinFile = skinList[0];
        libcoreParams.CategoryFile = DemoCategoryFile;
        libcoreParams.DefaultGameCategory = DemoCategoryFile;

        libcoreParams.WindowMode = WindowMode.Windowed;
        libcoreParams.Fullscreen = false;
        ParamsCommandLine.ApplyTo(libcoreParams, args, logger);
        logger.SetLevel(libcoreParams.LogLevel);

        UiAssetResolverDiagnostics.Level = libcoreParams.DebugImages;
        UiAssetResolverDiagnostics.LogInfo = libcoreParams.DebugImages >= 9 ? logger.Info : null;

        SdlEventQueue eventQueue = new SdlEventQueue();
        eventQueue.KeyRepeatDelayMilliseconds = Math.Max(0, libcoreParams.InputRepeatDelay);
        using SdlGlWindowHost windowHost = new SdlGlWindowHost(eventQueue);
        SdlPresentationRenderBackend renderBackend = new SdlPresentationRenderBackend();
        SdlAudioBackend audioBackend = new SdlAudioBackend();
        FfmpegMediaBackend mediaBackend = new FfmpegMediaBackend();
        DemoProcessLauncher processLauncher = new DemoProcessLauncher();
        KhameleonFrontend frontend = KhameleonFrontend.Load(paths, libcoreParams, processLauncher, logger);

        try
        {
            if (!windowHost.CreateWindow(libcoreParams, logger)
                || !windowHost.Initialize(libcoreParams, logger)
                || !renderBackend.Initialize(windowHost, libcoreParams, logger))
            {
                logger.Error("KHDemo failed to initialize the window or renderer.");
                return 1;
            }

            mediaBackend.Initialize(libcoreParams, logger);
            audioBackend.Startup(libcoreParams, logger);
            frontend.Startup();

            DemoState state = new DemoState(options.SkinDuration, skinList)
            {
                DisplayToggleKeys = LoadDisplayToggleKeys(paths.EventsFile, logger)
            };
            state.IgnoreControlsUntilTicks = Environment.TickCount64 + 750L;
            DateTimeOffset runStartedUtc = DateTimeOffset.UtcNow;
            FramePacer framePacer = new();
            bool done = false;
            while (!done)
            {
                bool keepWindowAlive = windowHost.PumpEvents(logger);
                if (!keepWindowAlive)
                {
                    frontend.BeginShutdown();
                }

                DrainDemoEvents(eventQueue, frontend, audioBackend, state, libcoreParams, logger);
                // With a single skin there is nothing to move on to; reloading it would only replay its start animation.
                if (!state.Paused && state.Skins.Count > 1 && state.ElapsedSinceSkinChange >= state.SkinDuration)
                {
                    AdvanceSkin(frontend, audioBackend, state, libcoreParams, logger, 1);
                }

                audioBackend.OnFrontendEvent(frontend.TakePendingSoundEvent(), logger);
                FrontendSnapshot snapshot = frontend.Tick();
                AddDemoControls(snapshot, state.Paused, libcoreParams);
                audioBackend.Update(logger);
                renderBackend.Render(snapshot, logger);
                // An exit waits while the frontend holds Shutdown for its exit sound.
                done = snapshot.AppState == ApplicationState.Done
                    || (state.ExitRequested && snapshot.AppState != ApplicationState.Shutdown);
                if (!done
                    && options.RunDuration is { } runDuration
                    && DateTimeOffset.UtcNow - runStartedUtc >= runDuration)
                {
                    logger.Info($"KHDemo run duration elapsed after {runDuration.TotalMilliseconds:0} ms.");
                    frontend.BeginShutdown();
                    state.ExitRequested = true;
                    done = true;
                }

                framePacer.Wait();
            }

            logger.Info("KHDemo shutdown complete");
            GC.KeepAlive(processLauncher);
            return 0;
        }
        catch (Exception ex)
        {
            logger.Fatal($"KHDemo unhandled exception: {ex}");
            s_fatalError = $"{ex.Message}{Environment.NewLine}{Environment.NewLine}Details were written to {paths.LogFile}.";
            return 1;
        }
        finally
        {
            audioBackend.Shutdown(logger);
            renderBackend.Shutdown(logger);
        }
    }

    private static void DrainDemoEvents(
        SdlEventQueue eventQueue,
        KhameleonFrontend frontend,
        SdlAudioBackend audioBackend,
        DemoState state,
        Params libcoreParams,
        IKhameleonLogger logger)
    {
        while (eventQueue.TryDequeue(out SdlEvent sdlEvent))
        {
            if (sdlEvent.Type == SdlEventType.Quit)
            {
                frontend.BeginShutdown();
                state.ExitRequested = true;
                continue;
            }

            if (sdlEvent.Type == SdlEventType.MouseButtonDown)
            {
                if (ShouldIgnoreDemoControlInput(state))
                {
                    continue;
                }

                DemoControl mouseControl = HitTestControl(sdlEvent.MouseX, sdlEvent.MouseY, libcoreParams);
                if (mouseControl != DemoControl.None)
                {
                    ExecuteControl(mouseControl, frontend, audioBackend, state, libcoreParams, logger);
                }
                else
                {
                    SendFrontendEvent(
                        frontend,
                        audioBackend,
                        logger,
                        EventCode.UiClick,
                        string.Create(CultureInfo.InvariantCulture, $"{sdlEvent.MouseX},{sdlEvent.MouseY}"),
                        libcoreParams);
                }

                continue;
            }

            if (sdlEvent.Type != SdlEventType.KeyDown)
            {
                continue;
            }

            if (ShouldIgnoreDemoControlInput(state))
            {
                continue;
            }

            DemoControl keyboardControl = sdlEvent.Keycode switch
            {
                SdlKeycode.Left => DemoControl.PreviousSkin,
                SdlKeycode.Right => DemoControl.NextSkin,
                SdlKeycode.Up => DemoControl.PreviousGame,
                SdlKeycode.Down => DemoControl.NextGame,
                SdlKeycode.Space or SdlKeycode.P => DemoControl.TogglePause,
                SdlKeycode.Escape => DemoControl.Exit,
                _ => DemoControl.None
            };

            if (sdlEvent.IsRepeat && !IsRepeatingDemoControl(keyboardControl))
            {
                continue;
            }

            if (keyboardControl != DemoControl.None)
            {
                ExecuteControl(keyboardControl, frontend, audioBackend, state, libcoreParams, logger);
                continue;
            }

            if (TryResolveUiTextInput(sdlEvent.Keycode, out string? textInput))
            {
                SendFrontendEvent(
                    frontend,
                    audioBackend,
                    logger,
                    EventCode.UiTextInput,
                    textInput!,
                    libcoreParams);
            }

            if (SdlKeycodeMapper.TryToConsoleKey(sdlEvent.Keycode, out ConsoleKey key)
                && state.DisplayToggleKeys.TryGetValue(key, out List<EventCode>? toggleEvents))
            {
                foreach (EventCode toggleEvent in toggleEvents)
                {
                    SendFrontendEvent(frontend, audioBackend, logger, toggleEvent);
                }
            }
        }
    }

    // The demo drives navigation with its own fixed keys, but the display toggles (FPS, grid, text box) follow the
    // same key bindings as Khameleon, read from khameleon.evt. Only single-key keyboard bindings are honoured.
    private static Dictionary<ConsoleKey, List<EventCode>> LoadDisplayToggleKeys(string eventsFile, IKhameleonLogger logger)
    {
        Dictionary<ConsoleKey, List<EventCode>> toggleKeys = [];
        if (!CaseInsensitivePath.TryResolveFile(eventsFile, out string resolvedEventsFile))
        {
            logger.Warn($"KHDemo found no input event map at {eventsFile}; display toggle keys are unavailable.");
            return toggleKeys;
        }

        KeyRefs keyRefs = new KeyRefs();
        Dictionary<int, ConsoleKey> keysByIndex = [];
        foreach (ConsoleKey consoleKey in Enum.GetValues<ConsoleKey>())
        {
            int index = keyRefs.GetKeyDefIndex(consoleKey, InputIoType.Keyboard);
            if (index >= 0)
            {
                keysByIndex.TryAdd(index, consoleKey);
            }
        }

        InputEventMap eventMap = InputEventMapLoader.Load(resolvedEventsFile);
        foreach (InputEventDefinition definition in eventMap.Events)
        {
            if (definition.Action is not (EventCode.ToggleDrawFps or EventCode.ToggleGrid or EventCode.ToggleTextBox))
            {
                continue;
            }

            for (int blockIndex = 0; blockIndex < definition.InputCodes.Count; blockIndex++)
            {
                InputBlock block = definition.InputCodes[blockIndex];
                bool joinedByAnd = (blockIndex < definition.InputOperators.Count && definition.InputOperators[blockIndex] == InputOperator.And)
                    || (blockIndex > 0 && blockIndex - 1 < definition.InputOperators.Count && definition.InputOperators[blockIndex - 1] == InputOperator.And);
                if (block.IoType != InputIoType.Keyboard || joinedByAnd)
                {
                    continue;
                }

                int index = block.Index >= 0 ? block.Index : keyRefs.GetKeyDefIndex(block.Code, InputIoType.Keyboard);
                if (!keysByIndex.TryGetValue(index, out ConsoleKey key))
                {
                    continue;
                }

                if (!toggleKeys.TryGetValue(key, out List<EventCode>? events))
                {
                    events = [];
                    toggleKeys[key] = events;
                }

                if (!events.Contains(definition.Action))
                {
                    events.Add(definition.Action);
                }
            }
        }

        logger.Info($"KHDemo display toggle keys: {(toggleKeys.Count == 0 ? "none" : string.Join(", ", toggleKeys.Select(static pair => $"{pair.Key}={string.Join("/", pair.Value)}")))}");
        return toggleKeys;
    }

    private static bool TryResolveUiTextInput(SdlKeycode keycode, out string? text)
    {
        text = keycode switch
        {
            SdlKeycode.Key0 => "0",
            SdlKeycode.Key1 => "1",
            SdlKeycode.Key2 => "2",
            SdlKeycode.Key3 => "3",
            SdlKeycode.Key4 => "4",
            SdlKeycode.Key5 => "5",
            SdlKeycode.Key6 => "6",
            SdlKeycode.Key7 => "7",
            SdlKeycode.Key8 => "8",
            SdlKeycode.Key9 => "9",
            SdlKeycode.A => "a",
            SdlKeycode.B => "b",
            SdlKeycode.C => "c",
            SdlKeycode.D => "d",
            SdlKeycode.E => "e",
            SdlKeycode.F => "f",
            SdlKeycode.G => "g",
            SdlKeycode.H => "h",
            SdlKeycode.I => "i",
            SdlKeycode.J => "j",
            SdlKeycode.K => "k",
            SdlKeycode.L => "l",
            SdlKeycode.M => "m",
            SdlKeycode.N => "n",
            SdlKeycode.O => "o",
            SdlKeycode.P => "p",
            SdlKeycode.Q => "q",
            SdlKeycode.R => "r",
            SdlKeycode.S => "s",
            SdlKeycode.T => "t",
            SdlKeycode.U => "u",
            SdlKeycode.V => "v",
            SdlKeycode.W => "w",
            SdlKeycode.X => "x",
            SdlKeycode.Y => "y",
            SdlKeycode.Z => "z",
            SdlKeycode.Space => " ",
            SdlKeycode.Minus => "-",
            SdlKeycode.Comma => ",",
            SdlKeycode.Backspace => "\b",
            SdlKeycode.Delete => "\u007f",
            _ => null
        };

        return text is not null;
    }

    private static bool ShouldIgnoreDemoControlInput(DemoState state)
        => Environment.TickCount64 < state.IgnoreControlsUntilTicks;

    private static bool IsRepeatingDemoControl(DemoControl control)
        => control is DemoControl.PreviousSkin
            or DemoControl.NextSkin
            or DemoControl.PreviousGame
            or DemoControl.NextGame;

    private static void ExecuteControl(
        DemoControl control,
        KhameleonFrontend frontend,
        SdlAudioBackend audioBackend,
        DemoState state,
        Params libcoreParams,
        IKhameleonLogger logger)
    {
        switch (control)
        {
            case DemoControl.PreviousSkin:
                AdvanceSkin(frontend, audioBackend, state, libcoreParams, logger, -1);
                break;
            case DemoControl.NextSkin:
                AdvanceSkin(frontend, audioBackend, state, libcoreParams, logger, 1);
                break;
            case DemoControl.PreviousGame:
                SendFrontendEvent(frontend, audioBackend, logger, EventCode.PrevGame);
                break;
            case DemoControl.NextGame:
                SendFrontendEvent(frontend, audioBackend, logger, EventCode.NextGame);
                break;
            case DemoControl.TogglePause:
                state.Paused = !state.Paused;
                logger.Info(state.Paused ? "KHDemo skin cycling paused." : "KHDemo skin cycling resumed.");
                state.RestartSkinTimer();
                break;
            case DemoControl.Exit:
                frontend.BeginShutdown();
                state.ExitRequested = true;
                break;
        }
    }

    private static void AdvanceSkin(
        KhameleonFrontend frontend,
        SdlAudioBackend audioBackend,
        DemoState state,
        Params libcoreParams,
        IKhameleonLogger logger,
        int direction)
    {
        if (state.Skins.Count == 0)
        {
            return;
        }

        if (!state.TryBeginSkinChange())
        {
            return;
        }

        int nextIndex = (state.CurrentSkinIndex + direction) % state.Skins.Count;
        if (nextIndex < 0)
        {
            nextIndex += state.Skins.Count;
        }

        state.CurrentSkinIndex = nextIndex;
        string skinFile = state.Skins[state.CurrentSkinIndex];
        libcoreParams.SkinFile = skinFile;
        SendFrontendEvent(frontend, audioBackend, logger, EventCode.LoadSkin, skinFile, libcoreParams);
        state.RestartSkinTimer();
    }

    private static void SendFrontendEvent(
        KhameleonFrontend frontend,
        SdlAudioBackend audioBackend,
        IKhameleonLogger logger,
        EventCode eventCode,
        string parameter = "",
        Params? libcoreParams = null)
    {
        frontend.HandleEvent(new FiredInputEvent
        {
            EventCode = eventCode,
            Parameter = parameter
        });

        if (eventCode == EventCode.LoadSkin && libcoreParams is not null)
        {
            audioBackend.ReloadSkinAudio(libcoreParams, logger);
        }

        if (audioBackend is IAudioEventSink audioEventSink)
        {
            EventCode audioEventCode = frontend.LastSoundEventCode;
            audioEventSink.OnFrontendEvent(audioEventCode, logger);
        }
    }

    private static void AddDemoControls(FrontendSnapshot snapshot, bool paused, Params libcoreParams)
    {
        Skin? currentSkin = snapshot.Skin;
        SkinScreen? screen = currentSkin?.CurrentScreen;
        if (screen is null)
        {
            return;
        }

        screen.Objects.RemoveAll(static obj => obj.Name.StartsWith("demo-", StringComparison.OrdinalIgnoreCase));
        foreach (DemoButtonSpec spec in BuildButtonSpecs(paused, libcoreParams.MainScreenXRes, libcoreParams.MainScreenYRes))
        {
            screen.Objects.Add(CreateButton(spec));
        }

        screen.Scene = KHScene.FromObjects(screen.Objects);
    }

    private static UIButton CreateButton(DemoButtonSpec spec)
    {
        KHRect rect = spec.Rect;
        return new UIButton
        {
            Name = spec.Name,
            Text = spec.Text,
            FontName = "Segoe UI",
            FontSize = 24.0f,
            ForeColor = KHColor.White,
            BackgroundColor = KHColor.FromArgb(190, 24, 30, 38),
            PressedBackgroundColor = KHColor.FromArgb(225, 18, 107, 116),
            Rect = rect,
            Visible = true,
            Selected = true,
            SceneParams = new KHSceneParams
            {
                CenterX = rect.X + (rect.Width / 2.0f),
                CenterY = rect.Y + (rect.Height / 2.0f),
                CenterZ = 7800.0f,
                SizeX = rect.Width,
                SizeY = rect.Height,
                SizeZ = 1.0f,
                Opacity = 1.0f
            }
        };
    }

    private static DemoControl HitTestControl(int mouseX, int mouseY, Params libcoreParams)
    {
        float x = mouseX;
        float y = mouseY;
        foreach (DemoButtonSpec spec in BuildButtonSpecs(paused: false, libcoreParams.MainScreenXRes, libcoreParams.MainScreenYRes))
        {
            if (spec.Rect.InRect(x, y))
            {
                return spec.Control;
            }
        }

        return DemoControl.None;
    }

    private static IReadOnlyList<DemoButtonSpec> BuildButtonSpecs(bool paused, int screenWidth, int screenHeight)
    {
        float width = Math.Max(320.0f, screenWidth);
        float height = Math.Max(240.0f, screenHeight);
        float buttonSize = Math.Clamp(Math.Min(width, height) * 0.085f, 34.0f, 68.0f);
        float gap = Math.Clamp(buttonSize * 0.22f, 8.0f, 14.0f);
        float centerX = width / 2.0f;
        float margin = Math.Clamp(height * 0.035f, 12.0f, 30.0f);
        float centerY = height - margin - (buttonSize / 2.0f) - buttonSize - gap;
        float spacingX = buttonSize + gap;
        float spacingY = buttonSize + gap;

        return
        [
            new DemoButtonSpec("demo-previous-game", "^", DemoControl.PreviousGame, CenteredRect(centerX, centerY - spacingY, buttonSize, buttonSize)),
            new DemoButtonSpec("demo-previous-skin", "<", DemoControl.PreviousSkin, CenteredRect(centerX - spacingX, centerY, buttonSize, buttonSize)),
            new DemoButtonSpec("demo-toggle-pause", paused ? ">" : "||", DemoControl.TogglePause, CenteredRect(centerX, centerY, buttonSize, buttonSize)),
            new DemoButtonSpec("demo-next-skin", ">", DemoControl.NextSkin, CenteredRect(centerX + spacingX, centerY, buttonSize, buttonSize)),
            new DemoButtonSpec("demo-next-game", "v", DemoControl.NextGame, CenteredRect(centerX, centerY + spacingY, buttonSize, buttonSize))
        ];
    }

    private static KHRect CenteredRect(float centerX, float centerY, float width, float height)
        => new(centerX - (width / 2.0f), centerY - (height / 2.0f), width, height);

    private static List<string> LoadDemoSkinList(
        string appRoot,
        IKhameleonLogger logger,
        IReadOnlyList<string> requestedSkinOverrides)
    {
        string listPath = Path.Combine(appRoot, "demoskins.txt");
        string skinsDirectory = Path.Combine(appRoot, "skins");
        IEnumerable<string> requestedSkins = requestedSkinOverrides.Count > 0
            ? requestedSkinOverrides
            : File.Exists(listPath)
            ? File.ReadLines(listPath)
            : ["khameleon.skn", "vectorimages.skn", "atomic.skn", "models.skn", "shapes.skn"];

        List<string> skins = [];
        foreach (string requestedSkin in requestedSkins)
        {
            string normalized = NormalizeSkinEntry(requestedSkin, skinsDirectory);
            if (string.IsNullOrWhiteSpace(normalized))
            {
                continue;
            }

            string skinPath = Path.Combine(skinsDirectory, normalized);
            if (!File.Exists(skinPath))
            {
                logger.Warn($"KHDemo skipped missing skin '{normalized}'.");
                continue;
            }

            if (!skins.Contains(normalized, StringComparer.OrdinalIgnoreCase))
            {
                skins.Add(normalized);
            }
        }

        if (requestedSkinOverrides.Count == 0 && !File.Exists(listPath))
        {
            logger.Warn($"demoskins.txt was not found at {listPath}; using the built-in demo skin list.");
        }

        return skins;
    }

    private static string NormalizeSkinEntry(string entry, string skinsDirectory)
    {
        string trimmed = (entry ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed) || trimmed.StartsWith('#'))
        {
            return string.Empty;
        }

        trimmed = trimmed.Trim('"');
        if (Path.IsPathRooted(trimmed))
        {
            string fullPath = Path.GetFullPath(trimmed);
            string fullSkinsDirectory = Path.GetFullPath(skinsDirectory);
            if (fullPath.StartsWith(fullSkinsDirectory, StringComparison.OrdinalIgnoreCase))
            {
                return Path.GetRelativePath(fullSkinsDirectory, fullPath);
            }

            return Path.GetFileName(fullPath);
        }

        string normalized = trimmed.Replace('/', Path.DirectorySeparatorChar);
        string skinsPrefix = "skins" + Path.DirectorySeparatorChar;
        if (normalized.StartsWith(skinsPrefix, StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized[skinsPrefix.Length..];
        }

        return normalized;
    }

    // KHDemo never starts an emulator or any other program: a skin's launch/select button, or any other route to a
    // launch, ends here and is refused.
    private sealed class DemoProcessLauncher : IProcessLauncher
    {
        public bool Launch(string executablePath, string workingDirectory, string arguments, bool waitForExit, IKhameleonLogger logger)
        {
            logger.Info($"KHDemo does not launch programs; ignored launch of '{executablePath}'.");
            return false;
        }

        public Process? StartWatched(string executablePath, string arguments, IKhameleonLogger logger)
        {
            logger.Info($"KHDemo does not launch programs; ignored start of '{executablePath}'.");
            return null;
        }
    }

    private sealed class DemoState
    {
        private readonly Stopwatch _skinStopwatch = Stopwatch.StartNew();

        public DemoState(TimeSpan skinDuration, List<string> skins)
        {
            SkinDuration = skinDuration;
            Skins = skins;
        }

        public TimeSpan SkinDuration { get; }
        public List<string> Skins { get; }
        public Dictionary<ConsoleKey, List<EventCode>> DisplayToggleKeys { get; init; } = [];
        public int CurrentSkinIndex
        {
            get; set;
        }
        public bool Paused
        {
            get; set;
        }
        public bool ExitRequested
        {
            get; set;
        }
        public long IgnoreControlsUntilTicks
        {
            get; set;
        }
        public long NextSkinChangeAllowedTicks
        {
            get; set;
        }
        public TimeSpan ElapsedSinceSkinChange => _skinStopwatch.Elapsed;

        public void RestartSkinTimer()
            => _skinStopwatch.Restart();

        public bool TryBeginSkinChange()
        {
            long now = Environment.TickCount64;
            if (now < NextSkinChangeAllowedTicks)
            {
                return false;
            }

            NextSkinChangeAllowedTicks = now + SkinTransitionCooldownMilliseconds;
            IgnoreControlsUntilTicks = Math.Max(IgnoreControlsUntilTicks, NextSkinChangeAllowedTicks);
            return true;
        }
    }

    private sealed class DemoOptions
    {
        public TimeSpan SkinDuration { get; private init; } = TimeSpan.FromSeconds(DefaultSkinSeconds);
        public TimeSpan? RunDuration
        {
            get; private init;
        }
        public IReadOnlyList<string> Skins { get; private init; } = [];

        public static DemoOptions Parse(string[] args)
        {
            TimeSpan skinDuration = TimeSpan.FromSeconds(DefaultSkinSeconds);
            TimeSpan? runDuration = null;
            List<string> skins = [];

            for (int index = 0; index < args.Length; index++)
            {
                string arg = args[index];
                if (IsOption(arg, "--demo-skin"))
                {
                    if (TryReadOptionValue(args, ref index, out string? value) &&
                        !string.IsNullOrWhiteSpace(value))
                    {
                        skins.Add(value);
                    }

                    continue;
                }

                if (IsOption(arg, "--seconds", "--duration", "--skin-seconds"))
                {
                    if (TryReadOptionValue(args, ref index, out string? value) &&
                        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds))
                    {
                        skinDuration = TimeSpan.FromSeconds(Math.Clamp(seconds, 1.0, 3600.0));
                    }

                    continue;
                }

                if (IsOption(arg, "--runms", "-runms", "--run-ms"))
                {
                    if (TryReadOptionValue(args, ref index, out string? value) &&
                        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int runMilliseconds) &&
                        runMilliseconds > 0)
                    {
                        runDuration = TimeSpan.FromMilliseconds(runMilliseconds);
                    }
                }
            }

            return new DemoOptions
            {
                SkinDuration = skinDuration,
                RunDuration = runDuration,
                Skins = skins
            };
        }

        private static bool IsOption(string arg, params string[] names)
            => names.Any(name => string.Equals(arg, name, StringComparison.OrdinalIgnoreCase));

        private static bool TryReadOptionValue(string[] args, ref int index, out string? value)
        {
            value = null;
            if (index + 1 >= args.Length)
            {
                return false;
            }

            string candidate = args[index + 1];
            if (candidate.StartsWith("-", StringComparison.Ordinal))
            {
                return false;
            }

            value = candidate;
            index++;
            return true;
        }
    }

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

    private readonly record struct DemoButtonSpec(string Name, string Text, DemoControl Control, KHRect Rect);

    private enum DemoControl
    {
        None,
        PreviousSkin,
        NextSkin,
        PreviousGame,
        NextGame,
        TogglePause,
        Exit
    }
}
