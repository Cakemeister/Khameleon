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

// This file is shared between the main app (Khameleon), the KHDemo app, and the Konfig app.
using System.Diagnostics;
using Khameleon.Common.Config;
using Khameleon.Common.Diagnostics;
using Khameleon.Common.Runtime.Interfaces;
using Khameleon.Common.Misc;
using Khameleon.LibCore.Animation;
using Khameleon.LibCore.Configuration;
using Khameleon.LibCore.Games;
using Khameleon.LibCore.Input;
using Khameleon.LibCore.Primitives;
using Khameleon.LibCore.Scene;
using Khameleon.LibCore.Serialization;
using Khameleon.LibCore.Sound;
using Khameleon.LibCore.UI;
using Khameleon.LibCore.IO;

namespace Khameleon.Common.Runtime;

public sealed class KhameleonFrontend
{
    private static readonly TimeSpan StatusMessageDuration = TimeSpan.FromSeconds(2.5);
    private readonly KhameleonPaths _paths;
    private readonly Params _config;
    private readonly FrontendCatalog _catalog;
    private readonly IKhameleonLogger _logger;
    private readonly IProcessLauncher _processLauncher;
    private readonly GameList _games;
    private readonly GameList _sourceGames = new();
    private string _cloneNamesKey = string.Empty;
    private IReadOnlyList<string> _cloneNames = Array.Empty<string>();
    private Skin? _skinTemplate;
    private Skin? _lastRuntimeSkin;
    private long _lastFrameSampleTicks = AnimationClock.Milliseconds;
    private static readonly bool FrameLogEnabled = Environment.GetEnvironmentVariable("KHDEBUG_FRAME_LOG") == "1";
    private long _lastFrameTimestamp;
    private int _frameCounterSinceSample;
    private double _lastComputedFps;
    private FrontendPane _activePane = FrontendPane.Games;
    private string? _currentEmulatorFilename;
    private string? _currentCategoryFilename;
    private string? _statusMessage;
    private DateTimeOffset? _statusMessageExpiresUtc;
    private bool _showTextBox = true;
    private EventCode _activeAnimationEventCode = EventCode.StartFrontend;
    private long _activeAnimationStartedTicks = AnimationClock.Milliseconds;
    private long _lastInputTicks = AnimationClock.Milliseconds;
    private readonly UiScreenSaverRuntime _screenSaverRuntime = new();
    // The OS screen saver (.scr) while it runs. When it can't run, _osScreenSaverFailed keeps it from being tried
    // every frame until the next input, and the skin's ScreenSaver screen is used meanwhile.
    private Process? _osScreenSaverProcess;
    private bool _osScreenSaverFailed;
    private string _lastLoggedSceneSignature = string.Empty;
    private bool _gridStateInitialized;
    private string _gridStateScreenName = string.Empty;
    private int _gridStateHorizCount;
    private int _gridStateVertCount;
    private int _gridListOffset;
    private int _gridCursorX;
    private int _gridCursorY;
    private string? _lastPersistedEmulatorFilename;
    private string? _lastPersistedCategoryFilename;
    private string _loadedSkinTemplatePath = string.Empty;
    private DateTime _loadedSkinTemplateWriteUtc = DateTime.MinValue;
    private long _nextSkinTemplateReloadCheckTicks;
    private PendingLaunch? _pendingLaunch;
    // When a launch command has an exit delay: the AnimationClock time at which the frontend shuts down.
    private long? _exitAfterLaunchTicks;
    // Shutting down plays the skin's EXIT_FRONTEND animations and sound map sound, and holds the Shutdown state until
    // both have finished (the way a launch waits for the SELECT sound), so the window doesn't close mid-animation or
    // mid-sound. The exit animations hold their final pose meanwhile rather than snapping back.
    private long _shutdownStartedTicks;
    private TimeSpan _shutdownHoldDuration = TimeSpan.Zero;
    private EventCode _pendingSoundEventCode = EventCode.Unknown;
    private string _activeGameFilter = "Unfiltered";
    private string _activeImageTab = "Infos";
    private string _activeValueFilter = string.Empty;
    private string _activeValueFilterValue = string.Empty;

    public EventCode LastResolvedInputEventCode { get; private set; } = EventCode.Unknown;
    // Set each frame by the host: whether Khameleon's window has the keyboard. The OS screen saver starts only then,
    // so it never covers a launched program that is still running.
    public bool WindowHasFocus { get; set; } = true;
    public EventCode LastSoundEventCode { get; private set; } = EventCode.Unknown;

    public KhameleonFrontend(
        KhameleonPaths paths,
        Params config,
        FrontendCatalog catalog,
        GameList games,
        Skin? skinTemplate,
        IProcessLauncher processLauncher,
        IKhameleonLogger logger)
    {
        _paths = paths;
        _config = config;
        _catalog = catalog;
        _games = games;
        _sourceGames.CopyFrom(games);
        _skinTemplate = skinTemplate;
        _processLauncher = processLauncher;
        _logger = logger;
        _currentEmulatorFilename = catalog.Position.EmulatorFilename
            ?? catalog.Emulators.GetCurrentGame()?.GameName
            ?? catalog.Emulators.Items.FirstOrDefault()?.GameName;
        _currentCategoryFilename = catalog.Position.CategoryFilename
            ?? catalog.Categories.GetCurrentGame()?.GameName
            ?? catalog.Categories.Items.FirstOrDefault()?.GameName;
        _lastPersistedEmulatorFilename = _currentEmulatorFilename;
        _lastPersistedCategoryFilename = _currentCategoryFilename;
        EnsureSkinGameList();
        CaptureLoadedSkinTemplateState();
    }

    public static KhameleonFrontend Load(KhameleonPaths paths, Params config, IProcessLauncher processLauncher, IKhameleonLogger logger)
    {
        FrontendPosition position = FrontendPositionStore.Load(paths.PositionFile, logger);
        Skin? skinTemplate = LoadSkinTemplate(paths, config, logger);
        IReadOnlyList<string> configuredEmulators = ResolveSkinCatalogFiles(skinTemplate?.Emulators, config.DefaultEmulator, ".emu");
        IReadOnlyList<string> configuredCategories = ResolveSkinCatalogFiles(
            skinTemplate?.GameCategories,
            config.DefaultGameCategory,
            ".kat",
            config.CategoryFile);
        string? initialEmulatorFilename = ResolveInitialCatalogFile(position.EmulatorFilename, config.DefaultEmulator, configuredEmulators);
        string? initialCategoryFilename = ResolveSkinCategory(skinTemplate, configuredCategories)
            ?? (!string.IsNullOrWhiteSpace(config.CategoryFile)
            ? config.CategoryFile
            : ResolveInitialCatalogFile(position.CategoryFilename, config.DefaultGameCategory, configuredCategories));
        FrontendPosition effectivePosition = new FrontendPosition(initialEmulatorFilename, initialCategoryFilename);
        GameList emulators = BuildCatalogList(
            configuredEmulators,
            emulatorFileName => ReadEmulatorDisplayName(paths, emulatorFileName));
        GameList categories = BuildCatalogList(
            configuredCategories,
            categoryFileName => ReadCategoryDisplayName(paths, categoryFileName));
        emulators.WrapAround = config.ListWraparound;
        categories.WrapAround = config.ListWraparound;

        if (!string.IsNullOrWhiteSpace(initialEmulatorFilename))
        {
            emulators.GotoGame(initialEmulatorFilename);
        }
        else
        {
            emulators.GotoFirstGame();
        }

        if (!string.IsNullOrWhiteSpace(initialCategoryFilename))
        {
            categories.GotoGame(initialCategoryFilename);
        }
        else
        {
            categories.GotoFirstGame();
        }

        FrontendCatalog catalog = new FrontendCatalog(emulators, categories, effectivePosition);
        GameList games = LoadGameList(paths, initialEmulatorFilename, initialCategoryFilename, logger);
        games.WrapAround = config.ListWraparound;
        if (!string.IsNullOrWhiteSpace(config.RomName))
        {
            games.GotoGame(config.RomName);
            logger.Info($"Selected ROM from command/config: {config.RomName}");
        }

        logger.Info($"Frontend state loaded. Current emulator: {initialEmulatorFilename ?? "<none>"}, current category: {initialCategoryFilename ?? "<none>"}");
        return new KhameleonFrontend(paths, config, catalog, games, skinTemplate, processLauncher, logger);
    }

    public void Startup()
    {
        _activeAnimationEventCode = ResolveStartupAnimationEventCode();
        _activeAnimationStartedTicks = AnimationClock.Milliseconds;
        MarkSkinStarted();
        if (_config.DebugAnimations != 0)
        {
            _logger.Info($"Animation startup event: {_activeAnimationEventCode}");
        }

        _logger.Info("Frontend startup complete");
    }

    public void BeginShutdown()
    {
        ApplicationState appState = _config.GetRuntimeAppState();
        if (appState is ApplicationState.Shutdown or ApplicationState.Done)
        {
            return;
        }

        _logger.Info("Frontend shutdown requested");
        StopOsScreenSaver("Khameleon is shutting down");
        _config.SetRuntimeAppState(ApplicationState.Shutdown);
        _shutdownStartedTicks = AnimationClock.Milliseconds;
        _shutdownHoldDuration = ResolveShutdownSoundDuration();
        _pendingSoundEventCode = EventCode.ExitFrontend;
        if (_shutdownHoldDuration > TimeSpan.Zero)
        {
            _logger.Info($"Holding shutdown {_shutdownHoldDuration.TotalMilliseconds:0} ms for the exit sound");
        }

        // The exit key already started EXIT_FRONTEND through HandleEvent; closing the window or a run time running
        // out comes here directly and starts it now.
        if (_activeAnimationEventCode != EventCode.ExitFrontend)
        {
            _activeAnimationEventCode = EventCode.ExitFrontend;
            _activeAnimationStartedTicks = _shutdownStartedTicks;
        }
    }

    // Shutdown is finished when the exit sound has had its time and no exit animation is still running, or after
    // MaxShutdownHold whatever is still going.
    private bool IsShutdownHoldComplete()
    {
        long elapsedTicks = AnimationClock.Milliseconds - _shutdownStartedTicks;
        if (elapsedTicks >= (long)MaxShutdownHold.TotalMilliseconds)
        {
            return true;
        }

        if (elapsedTicks < (long)_shutdownHoldDuration.TotalMilliseconds)
        {
            return false;
        }

        if (_skinTemplate?.CurrentScreen is SkinScreen cannedScreen
            && elapsedTicks < (long)GetCannedExitDuration(cannedScreen).TotalMilliseconds)
        {
            return false;
        }

        return _skinTemplate?.CurrentScreen is not SkinScreen screen
            || !screen.HasActiveTriggeredAnimation(
                _skinTemplate.AnimationLibrary,
                EventCode.ExitFrontend,
                _activeAnimationStartedTicks,
                AnimationClock.Milliseconds);
    }

    // A sound the frontend started on its own rather than in answer to an input event (the exit sound, whichever way
    // shutdown was asked for: the exit key, closing the window, a run time running out). The host takes it once and
    // passes it to the audio backend, as it does LastSoundEventCode after each input event.
    public EventCode TakePendingSoundEvent()
    {
        EventCode eventCode = _pendingSoundEventCode;
        _pendingSoundEventCode = EventCode.Unknown;
        return eventCode;
    }

    // How long shutdown waits for the exit sound: its length, nothing when sound is muted or the skin has none, and
    // never more than MaxShutdownHold, so a long file can't keep the frontend from closing.
    private TimeSpan ResolveShutdownSoundDuration()
    {
        if (_config.MuteAllSound)
        {
            return TimeSpan.Zero;
        }

        string soundMapPath = ResolveCurrentSoundMapPath();
        if (string.IsNullOrWhiteSpace(soundMapPath))
        {
            return TimeSpan.Zero;
        }

        TimeSpan duration = LaunchPresentationResolver.ResolveEventSoundDuration(
            SoundMapLoader.Load(soundMapPath),
            EventCode.ExitFrontend,
            _paths.AppRoot);
        return duration < MaxShutdownHold ? duration : MaxShutdownHold;
    }

    // The longest canned EXIT_FRONTEND animation on the screen, so shutdown waits for those as it does for event clips.
    private static TimeSpan GetCannedExitDuration(SkinScreen screen)
    {
        TimeSpan longest = TimeSpan.Zero;
        Stack<UIObject> pending = new();
        if (screen.BackgroundObject is not null)
        {
            pending.Push(screen.BackgroundObject);
        }

        foreach (UIObject obj in screen.Objects)
        {
            pending.Push(obj);
        }

        while (pending.Count > 0)
        {
            UIObject obj = pending.Pop();
            foreach (UiCannedAnimation cannedAnimation in obj.CannedAnimations)
            {
                if (cannedAnimation.EventCode == EventCode.ExitFrontend)
                {
                    TimeSpan duration = UiCannedAnimationRuntime.GetTriggeredDuration(cannedAnimation);
                    longest = duration > longest ? duration : longest;
                }
            }

            IEnumerable<UIObject> children = obj switch
            {
                UIPanel panel => panel.Children,
                UIWindow window => window.Children,
                _ => []
            };
            foreach (UIObject child in children)
            {
                pending.Push(child);
            }
        }

        return longest;
    }

    private static readonly TimeSpan MaxShutdownHold = TimeSpan.FromSeconds(10);

    public void HandleEvent(FiredInputEvent firedEvent)
    {
        EventCode eventCode = firedEvent.EventCode;
        LastResolvedInputEventCode = EventCode.Unknown;
        LastSoundEventCode = EventCode.Unknown;
        if (_config.GetRuntimeAppState() == ApplicationState.Startup)
        {
            _config.SetRuntimeAppState(ApplicationState.Normal);
        }

        if (_config.GetRuntimeAppState() != ApplicationState.Normal)
        {
            return;
        }

        long inputTicks = AnimationClock.Milliseconds;
        _lastInputTicks = inputTicks;
        _osScreenSaverFailed = false;
        if (StopOsScreenSaver("input reached Khameleon"))
        {
            return;
        }

        if (_screenSaverRuntime.Deactivate(_skinTemplate))
        {
            _config.ScreenSaverRunning = false;
            _activeAnimationEventCode = EventCode.Unknown;
            _activeAnimationStartedTicks = inputTicks;
            _logger.Info("Screen saver stopped by input activity.");
            return;
        }

        if (_config.DebugInput != 0)
        {
            _logger.Info($"Handling frontend event {eventCode} parameter={firedEvent.Parameter}");
        }

        if (eventCode == EventCode.UiClick)
        {
            _lastInputTicks = AnimationClock.Milliseconds;
            HandleUiClick(firedEvent.Parameter);
            return;
        }

        if (eventCode == EventCode.UiTextInput)
        {
            _lastInputTicks = AnimationClock.Milliseconds;
            HandleUITextInput(firedEvent.Parameter);
            return;
        }

        UIPanel? modalPanel = UiInputRouter.FindModalPanel(_skinTemplate, visibleOnly: true);
        if (modalPanel?.HandleUIEvent(eventCode, out string? selectedValue) == true)
        {
            if (!string.IsNullOrWhiteSpace(selectedValue))
            {
                ApplyValueFilter(modalPanel.InputContext, selectedValue);
            }

            _lastInputTicks = AnimationClock.Milliseconds;
            return;
        }

        if (UiInputRouter.HasFocusedTextInput(_skinTemplate, "Search") && eventCode == EventCode.Select)
        {
            _lastInputTicks = AnimationClock.Milliseconds;
            return;
        }

        EventCode resolvedAnimationEventCode = ResolveAnimationEventCode(eventCode);
        LastResolvedInputEventCode = resolvedAnimationEventCode;
        long nowTicks = AnimationClock.Milliseconds;
        if (TryHandleGridNavigation(eventCode, out bool gridSelectionChanged))
        {
            _activePane = FrontendPane.Games;
            _activeAnimationEventCode = EventCode.Unknown;
            _activeAnimationStartedTicks = nowTicks;
            _lastInputTicks = nowTicks;
            SetNavigationSoundEvent(resolvedAnimationEventCode, gridSelectionChanged);
            return;
        }

        if (ShouldDeferRepeatedNavigationAnimation(eventCode, resolvedAnimationEventCode, nowTicks))
        {
            if (_config.DebugAnimations != 0)
            {
                _logger.Info($"Animation defer: event={resolvedAnimationEventCode} still active ({nowTicks - _activeAnimationStartedTicks} ms after it started)");
            }

            _lastInputTicks = nowTicks;
            return;
        }

        // Kept so a navigation event that turns out not to move anything can put the animation back.
        EventCode previousAnimationEventCode = _activeAnimationEventCode;
        long previousAnimationStartedTicks = _activeAnimationStartedTicks;
        _activeAnimationEventCode = resolvedAnimationEventCode;
        _activeAnimationStartedTicks = nowTicks;
        _lastInputTicks = nowTicks;
        if (_config.DebugAnimations != 0)
        {
            _logger.Info($"Animation trigger: event={_activeAnimationEventCode} started={_activeAnimationStartedTicks}");
        }

        switch (eventCode)
        {
            case EventCode.PrevItem:
            case EventCode.PrevGame:
                CompleteNavigation(
                    resolvedAnimationEventCode,
                    HandleContextualItemMove(previous: true),
                    previousAnimationEventCode,
                    previousAnimationStartedTicks);
                break;
            case EventCode.NextItem:
            case EventCode.NextGame:
                CompleteNavigation(
                    resolvedAnimationEventCode,
                    HandleContextualItemMove(previous: false),
                    previousAnimationEventCode,
                    previousAnimationStartedTicks);
                break;
            case EventCode.PageUp:
                CompleteNavigation(
                    eventCode,
                    MoveCurrentListByPage(previous: true),
                    previousAnimationEventCode,
                    previousAnimationStartedTicks);
                break;
            case EventCode.PageDown:
                CompleteNavigation(
                    eventCode,
                    MoveCurrentListByPage(previous: false),
                    previousAnimationEventCode,
                    previousAnimationStartedTicks);
                break;
            case EventCode.Select:
                SelectCurrent();
                LastSoundEventCode = eventCode;
                break;
            case EventCode.NextCategory:
                CompleteNavigation(
                    eventCode,
                    MoveCategory(previous: false),
                    previousAnimationEventCode,
                    previousAnimationStartedTicks);
                break;
            case EventCode.PrevCategory:
                CompleteNavigation(
                    eventCode,
                    MoveCategory(previous: true),
                    previousAnimationEventCode,
                    previousAnimationStartedTicks);
                break;
            case EventCode.NextEmulator:
                CompleteNavigation(
                    eventCode,
                    MoveEmulator(previous: false),
                    previousAnimationEventCode,
                    previousAnimationStartedTicks);
                break;
            case EventCode.PrevEmulator:
                CompleteNavigation(
                    eventCode,
                    MoveEmulator(previous: true),
                    previousAnimationEventCode,
                    previousAnimationStartedTicks);
                break;
            case EventCode.ToggleGrid:
            case EventCode.ToggleDrawFps:
                ApplySettingToggle(eventCode);
                break;
            case EventCode.ToggleTextBox:
                _showTextBox = !_showTextBox;
                SetStatusMessage(_showTextBox ? "Text box enabled" : "Text box hidden");
                break;
            case EventCode.AddToFavorites:
                ToggleFavorite();
                break;
            case EventCode.ExitFrontend:
                BeginShutdown();
                break;
            case EventCode.ExitAndShutdown:
                _config.ExitFlag = true;
                SetStatusMessage("Frontend exit requested. System shutdown passthrough is not enabled in the managed port.");
                BeginShutdown();
                break;
            case EventCode.LoadSkin:
                HandleLoadSkin(firedEvent.Parameter);
                break;
        }
    }

    // A navigation event that did not move the selection -- scrolling past either end of a list that does
    // not wrap -- must not animate: the scroll animation was started before the move, and playing it with
    // an unchanged selection slid the list toward the next item and snapped it back (a visible bounce at
    // the top or bottom). Restore whatever animation was running before the event instead.
    private void CompleteNavigation(
        EventCode soundEventCode,
        bool selectionChanged,
        EventCode previousAnimationEventCode,
        long previousAnimationStartedTicks)
    {
        SetNavigationSoundEvent(soundEventCode, selectionChanged);
        if (selectionChanged)
        {
            return;
        }

        _activeAnimationEventCode = previousAnimationEventCode;
        _activeAnimationStartedTicks = previousAnimationStartedTicks;
        if (_config.DebugAnimations != 0)
        {
            _logger.Info($"Animation cancelled: {soundEventCode} did not change the selection");
        }
    }

    private void SetNavigationSoundEvent(EventCode eventCode, bool selectionChanged)
    {
        if (!selectionChanged)
        {
            return;
        }

        LastSoundEventCode = eventCode;
    }

    private bool HandleContextualItemMove(bool previous)
    {
        switch (NormalizeListItemType(_skinTemplate?.CurrentScreen?.ListItemType))
        {
            case "emulatorlist":
                return MoveEmulator(previous);
            case "categorylist":
                return MoveCategory(previous);
            default:
                _activePane = FrontendPane.Games;
                return MoveCurrentList(previous);
        }
    }

    private EventCode ResolveAnimationEventCode(EventCode eventCode)
    {
        if (eventCode == EventCode.NextItem)
        {
            return NormalizeListItemType(_skinTemplate?.CurrentScreen?.ListItemType) switch
            {
                "emulatorlist" => EventCode.NextEmulator,
                "categorylist" => EventCode.NextCategory,
                _ => EventCode.NextGame
            };
        }

        if (eventCode == EventCode.PrevItem)
        {
            return NormalizeListItemType(_skinTemplate?.CurrentScreen?.ListItemType) switch
            {
                "emulatorlist" => EventCode.PrevEmulator,
                "categorylist" => EventCode.PrevCategory,
                _ => EventCode.PrevGame
            };
        }

        return eventCode;
    }

    private bool ShouldDeferRepeatedNavigationAnimation(EventCode sourceEventCode, EventCode resolvedAnimationEventCode, long nowTicks)
    {
        if (!IsNavigationEvent(sourceEventCode))
        {
            return false;
        }

        if (_skinTemplate?.CurrentScreen is null)
        {
            return false;
        }

        if (_activeAnimationEventCode != resolvedAnimationEventCode)
        {
            return false;
        }

        TimeSpan durationOverride = ResolveTriggeredAnimationStepDurationOverride(resolvedAnimationEventCode);
        TimeSpan activeDuration = _skinTemplate.CurrentScreen.GetTriggeredAnimationDuration(
            _skinTemplate.AnimationLibrary,
            resolvedAnimationEventCode,
            durationOverride);
        if (activeDuration <= TimeSpan.Zero && durationOverride > TimeSpan.Zero)
        {
            activeDuration = durationOverride;
        }

        if (activeDuration <= TimeSpan.Zero)
        {
            return false;
        }

        // A held key repeats every InputRepeatDelay, the same length as the step animation, but the repeat is
        // timed by the input backend and handled a little later in the frame than the event that started the
        // running animation. A repeat that lands within this slack of the end is the held key's next step, not
        // a mid-animation repeat; dropping it skipped a whole list step and made held-key scrolling stutter.
        const long RepeatDeferralSlackMilliseconds = 8;
        long elapsedTicks = Math.Max(0L, nowTicks - _activeAnimationStartedTicks);
        return elapsedTicks + RepeatDeferralSlackMilliseconds < (long)activeDuration.TotalMilliseconds;
    }

    private static bool IsNavigationEvent(EventCode eventCode)
    {
        return eventCode is EventCode.PrevItem
            or EventCode.NextItem
            or EventCode.PrevGame
            or EventCode.NextGame
            or EventCode.PrevCategory
            or EventCode.NextCategory
            or EventCode.PrevEmulator
            or EventCode.NextEmulator;
    }

    private TimeSpan ResolveTriggeredAnimationStepDurationOverride(EventCode eventCode)
    {
        switch (eventCode)
        {
            case EventCode.NextGame:
            case EventCode.PrevGame:
            case EventCode.NextCategory:
            case EventCode.PrevCategory:
            case EventCode.NextEmulator:
            case EventCode.PrevEmulator:
            case EventCode.NextItem:
            case EventCode.PrevItem:
                return TimeSpan.FromMilliseconds(Math.Max(1, _config.InputRepeatDelay));
        }

        return TimeSpan.Zero;
    }

    public FrontendSnapshot Tick()
    {
        ApplicationState appState = _config.GetRuntimeAppState();
        if (appState == ApplicationState.Startup && !_config.UseIntroVideo)
        {
            _config.SetRuntimeAppState(ApplicationState.Normal);
        }
        else if (appState == ApplicationState.Shutdown && IsShutdownHoldComplete())
        {
            _config.SetRuntimeAppState(ApplicationState.Done);
        }

        appState = _config.GetRuntimeAppState();
        TryRunPendingLaunch();
        TryExitAfterLaunch();
        UpdateFps();
        TryHotReloadSkinTemplate();
        ExpireCompletedAnimationEvent();
        string? currentEmulator = ResolveCurrentEmulator();
        string? currentCategory = ResolveCurrentCategory();
        string? selectedRom = ResolveSelectedRom();
        GameEntry? selectedGame = _games.GetCurrentGame();
        string? selectedGameDescription = selectedGame?.Description;
        // The parent ROM of the selected game, so the renderer can fall back to the parent's model.
        string? selectedCloneOf = selectedGame is not null &&
            string.Equals(selectedGame.GameName, selectedRom, StringComparison.OrdinalIgnoreCase)
                ? selectedGame.CloneOf
                : null;
        // The other ROMs in its parent/clone family, so a parent can use a model named after one of its clones.
        IReadOnlyList<string> selectedCloneNames = ResolveCloneNames(selectedRom, selectedCloneOf);
        string? statusMessage = GetVisibleStatusMessage();
        long nowTicks = AnimationClock.Milliseconds;
        bool osScreenSaverRunning = UpdateOsScreenSaver(appState, nowTicks);
        bool screenSaverChanged = _screenSaverRuntime.Update(
            _skinTemplate,
            _config.UseScreenSaver && !osScreenSaverRunning,
            _config.ScreenSaverDelay,
            nowTicks,
            _lastInputTicks);
        _config.ScreenSaverRunning = _screenSaverRuntime.IsActive || osScreenSaverRunning;
        if (screenSaverChanged)
        {
            _logger.Info(_screenSaverRuntime.IsActive
                ? $"Screen saver started after {_config.ScreenSaverDelay} seconds of inactivity."
                : "Screen saver stopped because it is disabled or unavailable in the current skin.");
        }
        ApplyGridRuntimeState();

        // create a Skin object that reflects the current state of the frontend
        Skin currentSkin = FrontendSceneBuilder.Build(
            _config,
            appState,
            currentEmulator,
            currentCategory,
            _activePane,
            _catalog.Emulators,
            _catalog.Categories,
            _games,
            _showTextBox,
            _config.DrawFps != 0 ? $"FPS {Math.Max(0, _lastComputedFps):0.0}" : null,
            statusMessage,
            _skinTemplate,
            _activeAnimationEventCode,
            _activeAnimationStartedTicks,
            nowTicks,
            _lastInputTicks,
            _sourceGames.Items.Count,
            GetSearchText(),
            _activeGameFilter,
            _activeImageTab);
        PopulateVisibleModalPanel(currentSkin);
        _lastRuntimeSkin = currentSkin;
        Skin? currentSecondarySkin = BuildSecondaryScene(currentSkin);
        if (_skinTemplate is not null)
        {
            _skinTemplate.CurrentScreenIndex = currentSkin.CurrentScreenIndex;
        }
        LogSceneSelection(currentSkin);

        return new FrontendSnapshot(
            appState,
            _config.SkinFile,
            currentEmulator,
            currentCategory,
            selectedRom,
            selectedGameDescription,
            selectedCloneOf,
            selectedCloneNames,
            _activePane,
            _config.DrawGrid != 0,
            _config.ModelWireframeOnly,
            _config.ModelFirstSegmentDiagnostic,
            currentSkin,
            currentSecondarySkin,
            _activeAnimationEventCode,
            _activeAnimationStartedTicks,
            nowTicks,
            _lastInputTicks);
    }

    private Skin? BuildSecondaryScene(Skin primaryScene)
    {
        if (_config.SecondScreenXRes <= 0 || _config.SecondScreenYRes <= 0)
        {
            return null;
        }

        if (primaryScene.Screens.Count < 2)
        {
            return null;
        }

        int secondaryScreenIndex = ResolveSecondaryScreenIndex(primaryScene);
        if (secondaryScreenIndex < 0 || secondaryScreenIndex >= primaryScene.Screens.Count)
        {
            return null;
        }

        if (secondaryScreenIndex == primaryScene.CurrentScreenIndex)
        {
            return null;
        }

        Skin currentSkin = new Skin
        {
            SkinFileName = primaryScene.SkinFileName,
            SoundMapFile = primaryScene.SoundMapFile,
            Version = primaryScene.Version,
            AnimationLibrary = primaryScene.AnimationLibrary,
            CurrentScreenIndex = 0
        };

        foreach (SkinShaderFile shaderFile in primaryScene.ShaderFiles)
        {
            currentSkin.ShaderFiles.Add(shaderFile);
        }

        currentSkin.Screens.Add(primaryScene.Screens[secondaryScreenIndex]);
        return currentSkin;
    }

    private static int ResolveSecondaryScreenIndex(Skin currentSkin)
    {
        for (int index = 0; index < currentSkin.Screens.Count; index++)
        {
            SkinScreen screen = currentSkin.Screens[index];
            if (index != currentSkin.CurrentScreenIndex &&
                !UiScreenSaverRuntime.IsScreenSaverScreen(screen) &&
                IsSecondaryDisplayScreen(screen))
            {
                return index;
            }
        }

        return -1;
    }

    private static bool IsSecondaryDisplayScreen(SkinScreen screen)
    {
        string normalizedName = new string(screen.Name.Where(char.IsLetterOrDigit).ToArray());
        return normalizedName.Equals("Marquee", StringComparison.OrdinalIgnoreCase) ||
            normalizedName.Equals("Secondary", StringComparison.OrdinalIgnoreCase) ||
            normalizedName.Equals("SecondScreen", StringComparison.OrdinalIgnoreCase) ||
            normalizedName.Equals("Display2", StringComparison.OrdinalIgnoreCase);
    }

    private void ExpireCompletedAnimationEvent()
    {
        if (_activeAnimationEventCode is EventCode.Unknown or EventCode.Rest or EventCode.Idle)
        {
            return;
        }

        // The exit animations end with elements gone (spun away, faded out); expiring them would bring everything
        // back on screen for the rest of the shutdown.
        if (_config.GetRuntimeAppState() == ApplicationState.Shutdown)
        {
            return;
        }

        if (_skinTemplate?.CurrentScreen is null)
        {
            return;
        }

        TimeSpan durationOverride = IsNavigationEvent(_activeAnimationEventCode)
            ? ResolveTriggeredAnimationStepDurationOverride(_activeAnimationEventCode)
            : TimeSpan.Zero;
        long nowTicks = AnimationClock.Milliseconds;
        if (_skinTemplate.CurrentScreen.HasActiveTriggeredAnimation(
                _skinTemplate.AnimationLibrary,
                _activeAnimationEventCode,
                _activeAnimationStartedTicks,
                nowTicks,
                durationOverride))
        {
            return;
        }

        if (durationOverride > TimeSpan.Zero)
        {
            long elapsedTicks = Math.Max(0L, nowTicks - _activeAnimationStartedTicks);
            if (elapsedTicks < (long)durationOverride.TotalMilliseconds)
            {
                return;
            }
        }

        _activeAnimationEventCode = EventCode.Unknown;
    }

    private void LogSceneSelection(Skin currentSkin)
    {
        SkinScreen? currentScreen = currentSkin.CurrentScreen;
        if (currentScreen is null)
        {
            return;
        }

        string sceneSignature = string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{currentSkin.CurrentScreenIndex}|{currentScreen.Name}|{currentScreen.Objects.Count}|{currentScreen.Scene.Entries.Count}");
        if (string.Equals(sceneSignature, _lastLoggedSceneSignature, StringComparison.Ordinal))
        {
            return;
        }

        _lastLoggedSceneSignature = sceneSignature;
        _logger.Info(
            $"Scene selection: index={currentSkin.CurrentScreenIndex}, screen={currentScreen.Name}, objects={currentScreen.Objects.Count}, sceneEntries={currentScreen.Scene.Entries.Count}");
    }

    private string? ResolveCurrentEmulator()
    {
        if (!string.IsNullOrWhiteSpace(_currentEmulatorFilename))
        {
            return _currentEmulatorFilename;
        }

        return _catalog.Emulators.GetCurrentGame()?.GameName
            ?? _catalog.Emulators.Items.FirstOrDefault()?.GameName;
    }

    private string? ResolveCurrentCategory()
    {
        if (!string.IsNullOrWhiteSpace(_config.CategoryFile))
        {
            return _config.CategoryFile;
        }

        if (!string.IsNullOrWhiteSpace(_currentCategoryFilename))
        {
            return _currentCategoryFilename;
        }

        return _catalog.Categories.GetCurrentGame()?.GameName
            ?? _catalog.Categories.Items.FirstOrDefault()?.GameName;
    }

    // The other ROMs of a game's parent/clone family in the loaded list, in list order: the clones of its parent,
    // or of the game itself when it is the parent. Recomputed only when the game or the list changes.
    private IReadOnlyList<string> ResolveCloneNames(string? romName, string? cloneOf)
    {
        if (string.IsNullOrWhiteSpace(romName))
        {
            return Array.Empty<string>();
        }

        string familyRoot = string.IsNullOrWhiteSpace(cloneOf) ? romName : cloneOf;
        string key = string.Join('|', romName, familyRoot, _sourceGames.GameListFilename, _sourceGames.Items.Count);
        if (string.Equals(key, _cloneNamesKey, StringComparison.OrdinalIgnoreCase))
        {
            return _cloneNames;
        }

        List<string> names = new();
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase) { romName, familyRoot };
        foreach (GameEntry entry in _sourceGames.Items)
        {
            if (string.Equals(entry.CloneOf, familyRoot, StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(entry.GameName) &&
                seen.Add(entry.GameName))
            {
                names.Add(entry.GameName);
            }
        }

        _cloneNamesKey = key;
        _cloneNames = names;
        return _cloneNames;
    }

    private string? ResolveSelectedRom()
        => !string.IsNullOrWhiteSpace(_config.RomName)
            ? _config.RomName
            : _games.GetCurrentGame()?.GameName;

    private bool MoveCurrentList(bool previous)
    {
        GameList list = GetActiveList();
        string? before = list.GetCurrentGame()?.GameName;
        bool wrapAround = ResolveActiveListWrapAround();
        if (previous)
        {
            list.MovePrev(wrapAround);
        }
        else
        {
            list.MoveNext(wrapAround);
        }

        SyncSelectionAfterNavigation();
        string? after = list.GetCurrentGame()?.GameName;
        return !string.Equals(before, after, StringComparison.OrdinalIgnoreCase);
    }

    // The .skn format lets a skin author declare per-list <WrapAround> behavior directly on its "Game
    // List" UI element. That value only ever fed UIGameList (the rendering/layout object used by
    // ResolveVisibleItemIndex to decide which slots to populate) -- the actual navigation GameList
    // object's WrapAround FIELD was independently assigned from the separate, global
    // Params.ListWraparound config value at several different call sites (initial load, filter reload,
    // skin-driven list reload), so a skin explicitly declaring WrapAround=False was silently ignored
    // for real navigation (reported on shapes.skn: selection could still move past the end of the list
    // even though the skin said not to). Resolved fresh at the point of each move, for the currently
    // active pane's list, rather than trusting a field that multiple sites could set inconsistently.
    private bool ResolveActiveListWrapAround()
    {
        if (_activePane == FrontendPane.Games
            && UiInputRouter.FindObject(_skinTemplate, static obj => obj is UIGameList) is UIGameList gameList)
        {
            return gameList.WrapAround;
        }

        return _config.ListWraparound;
    }

    private bool MoveCurrentListByPage(bool previous)
    {
        bool moved = false;
        int steps = 10;
        for (int i = 0; i < steps; i++)
        {
            moved |= MoveCurrentList(previous);
        }

        return moved;
    }

    private void SelectCurrent()
    {
        SyncSelectionAfterNavigation(forceReloadGames: true);
        _activePane = FrontendPane.Games;
        TryLaunchSelectedGame();
    }

    private void TryLaunchSelectedGame()
    {
        if (_config.PreviewMode)
        {
            SetStatusMessage("Preview mode: game launching is disabled.");
            _logger.Info("Preview mode ignored selected-game launch request.");
            return;
        }

        GameEntry? selectedGame = _games.GetCurrentGame();
        if (selectedGame is null)
        {
            SetStatusMessage("No game is selected to launch.");
            return;
        }

        string? selectedEmulator = ResolveLaunchEmulatorFilename(selectedGame);
        if (string.IsNullOrWhiteSpace(selectedEmulator))
        {
            SetStatusMessage("No emulator is selected for launch.");
            return;
        }

        string emulatorFileName = Path.GetFileName(selectedEmulator);
        if (string.IsNullOrWhiteSpace(emulatorFileName))
        {
            SetStatusMessage("Selected emulator filename is invalid.");
            return;
        }

        string emulatorPath = Path.Combine(_paths.AppRoot, "emulators", emulatorFileName);
        Emulator emulator = new Emulator();
        if (!emulator.Load(emulatorPath))
        {
            SetStatusMessage($"Unable to load emulator file '{emulatorFileName}'.");
            return;
        }

        if (!EmulatorLaunchBuilder.TryBuildLaunchRequest(_paths.AppRoot, emulator, selectedGame, out EmulatorLaunchRequest launchRequest, out string launchError))
        {
            SetStatusMessage($"Launch failed: {launchError}");
            return;
        }

        _logger.Info($"Preparing launch for game '{selectedGame.GameName}' via '{launchRequest.ExecutablePath}' with args '{launchRequest.Arguments}'.");
        _config.SetRuntimeAppState(ApplicationState.Launching);
        _pendingLaunch = new PendingLaunch(
            launchRequest,
            selectedGame.DescriptionOrName(),
            AnimationClock.Milliseconds,
            ResolveLaunchPresentationDuration());
    }

    private void TryRunPendingLaunch()
    {
        if (_pendingLaunch is not PendingLaunch pendingLaunch || _config.GetRuntimeAppState() != ApplicationState.Launching)
        {
            return;
        }

        long elapsedTicks = Math.Max(0L, AnimationClock.Milliseconds - pendingLaunch.StartedTicks);
        if (elapsedTicks < (long)pendingLaunch.Duration.TotalMilliseconds)
        {
            return;
        }

        _pendingLaunch = null;
        EmulatorLaunchRequest launchRequest = pendingLaunch.Request;
        _logger.Info($"Launching game '{pendingLaunch.GameDescription}' via '{launchRequest.ExecutablePath}' with args '{launchRequest.Arguments}'.");
        bool success = _processLauncher.Launch(
            launchRequest.ExecutablePath,
            launchRequest.WorkingDirectory,
            launchRequest.Arguments,
            launchRequest.WaitForExit,
            _logger);
        // Time spent in the launched program isn't idle time: the screen saver timeout starts again from here.
        _lastInputTicks = AnimationClock.Milliseconds;

        if (!success)
        {
            _config.SetRuntimeAppState(ApplicationState.Normal);
            SetStatusMessage($"Failed to launch {pendingLaunch.GameDescription}");
            return;
        }

        _config.SetRuntimeAppState(ApplicationState.Launched);
        _config.SetRuntimeAppState(ApplicationState.Normal);
        if (launchRequest.WaitForExit)
        {
            SetStatusMessage($"Returned from {pendingLaunch.GameDescription}");
        }

        if (launchRequest.ExitDelay is int exitDelay)
        {
            _logger.Info($"Exiting {exitDelay} ms after launching {pendingLaunch.GameDescription}, as its launch command asks.");
            _exitAfterLaunchTicks = AnimationClock.Milliseconds + exitDelay;
        }
    }

    // Runs the OS screen saver (Use OS Screen Saver, Screen Saver File) once the screen saver timeout passes, and
    // notices when it closes. Returns whether it is running.
    private bool UpdateOsScreenSaver(ApplicationState appState, long nowTicks)
    {
        if (_osScreenSaverProcess is Process running)
        {
            if (!HasProcessExited(running))
            {
                return true;
            }

            running.Dispose();
            _osScreenSaverProcess = null;
            _lastInputTicks = nowTicks;
            _logger.Info("OS screen saver closed.");
            return false;
        }

        if (!_config.UseOsScreenSaver ||
            _osScreenSaverFailed ||
            appState != ApplicationState.Normal ||
            _pendingLaunch is not null ||
            !WindowHasFocus ||
            !UiScreenSaverRuntime.HasTimedOut(_config.ScreenSaverDelay, nowTicks, _lastInputTicks))
        {
            return false;
        }

        if (!OsScreenSaver.TryResolve(_config.ScreenSaverFileName, _paths.AppRoot, out string screenSaverPath, out string problem))
        {
            _osScreenSaverFailed = true;
            _logger.Warn($"OS screen saver not started: {problem}");
            return false;
        }

        _osScreenSaverProcess = _processLauncher.StartWatched(screenSaverPath, OsScreenSaver.ShowArguments, _logger);
        if (_osScreenSaverProcess is null)
        {
            _osScreenSaverFailed = true;
            return false;
        }

        _logger.Info($"OS screen saver {Path.GetFileName(screenSaverPath)} started after {_config.ScreenSaverDelay} seconds of inactivity.");
        return true;
    }

    // Closes the OS screen saver if it is running. Returns whether it was.
    private bool StopOsScreenSaver(string reason)
    {
        if (_osScreenSaverProcess is not Process running)
        {
            return false;
        }

        _osScreenSaverProcess = null;
        try
        {
            if (!running.HasExited)
            {
                running.Kill(entireProcessTree: true);
            }
        }
        catch (Exception ex)
        {
            _logger.Warn($"Unable to close the OS screen saver: {ex.Message}");
        }
        finally
        {
            running.Dispose();
        }

        _logger.Info($"OS screen saver closed: {reason}.");
        return true;
    }

    private static bool HasProcessExited(Process process)
    {
        try
        {
            return process.HasExited;
        }
        catch (InvalidOperationException)
        {
            return true;
        }
    }

    private void TryExitAfterLaunch()
    {
        if (_exitAfterLaunchTicks is not long exitTicks || AnimationClock.Milliseconds < exitTicks)
        {
            return;
        }

        _exitAfterLaunchTicks = null;
        BeginShutdown();
    }

    private TimeSpan ResolveLaunchPresentationDuration()
    {
        string soundMapPath = ResolveCurrentSoundMapPath();
        SoundMap soundMap = string.IsNullOrWhiteSpace(soundMapPath)
            ? new SoundMap()
            : SoundMapLoader.Load(soundMapPath);

        return LaunchPresentationResolver.ResolveDuration(_config, soundMap, _paths.AppRoot);
    }

    private string ResolveCurrentSoundMapPath()
    {
        string soundMapFile = _skinTemplate?.SoundMapFile ?? string.Empty;
        if (string.IsNullOrWhiteSpace(soundMapFile))
        {
            return string.Empty;
        }

        string candidatePath = Path.IsPathRooted(soundMapFile)
            ? soundMapFile
            : Path.Combine(_paths.AppRoot, "soundmaps", soundMapFile);

        return CaseInsensitivePath.TryResolveFile(candidatePath, out string resolvedcandidatePath) ? resolvedcandidatePath : string.Empty;
    }

    private string? ResolveLaunchEmulatorFilename(GameEntry selectedGame)
    {
        if (!string.IsNullOrWhiteSpace(selectedGame.EmulatorFilename))
        {
            return selectedGame.EmulatorFilename;
        }

        return ResolveCurrentEmulator();
    }

    private bool MoveCategory(bool previous)
    {
        _activePane = FrontendPane.Categories;
        string? before = _catalog.Categories.GetCurrentGame()?.GameName;
        if (previous)
        {
            _catalog.Categories.MovePrev();
        }
        else
        {
            _catalog.Categories.MoveNext();
        }

        SyncSelectionAfterNavigation(forceReloadGames: true);
        string? after = _catalog.Categories.GetCurrentGame()?.GameName;
        return !string.Equals(before, after, StringComparison.OrdinalIgnoreCase);
    }

    private void ToggleFavorite()
    {
        GameEntry? currentGame = _games.GetCurrentGame();
        if (currentGame is null)
        {
            SetStatusMessage("No game selected to add to favorites");
            return;
        }

        string favoritesPath = Path.Combine(_paths.AppRoot, "lists", "favorites.lst");
        GameList favorites = new GameList
        {
            GameListFilename = "favorites.lst",
            WrapAround = _config.ListWraparound
        };

        if (CaseInsensitivePath.FileExists(favoritesPath))
        {
            favorites.Load(favoritesPath);
        }

        GameEntry? existing = favorites.FindByName(currentGame.GameName);
        if (existing is null)
        {
            GameEntry favoriteEntry = currentGame.Clone();
            favoriteEntry.EmulatorFilename = string.IsNullOrWhiteSpace(favoriteEntry.EmulatorFilename)
                ? (_currentEmulatorFilename ?? string.Empty)
                : favoriteEntry.EmulatorFilename;
            favoriteEntry.Index = favorites.Items.Count;
            favorites.Items.Add(favoriteEntry);
            favorites.Save(favoritesPath);
            SetStatusMessage($"Added {currentGame.DescriptionOrName()} to favorites");
        }
        else
        {
            favorites.Items.RemoveAll(entry => string.Equals(entry.GameName, currentGame.GameName, StringComparison.Ordinal));
            favorites.Save(favoritesPath);
            SetStatusMessage($"Removed {currentGame.DescriptionOrName()} from favorites");

            if (IsFavoritesListActive())
            {
                if (favorites.Items.Count > 0 && _games.Load(favoritesPath))
                {
                    _games.GotoFirstGame();
                }
                else
                {
                    _games.Items.Clear();
                    _games.GameListFilename = "favorites.lst";
                    _games.GotoFirstGame();
                    _config.RomName = string.Empty;
                }
            }
        }
    }

    private void HandleUiClick(string parameter)
    {
        UiInputRouter.ClearTextInputFocus(_skinTemplate);
        if (!UiInputRouter.TryParseClickCoordinates(parameter, out float x, out float y))
        {
            return;
        }

        UIButton? button = UiInputRouter.HitTestButton(_lastRuntimeSkin, x, y);
        string action = button?.Action?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(action))
        {
            return;
        }

        if (UiInputRouter.IsAction(action, "modal:close"))
        {
            UiInputRouter.FindModalPanel(_skinTemplate, visibleOnly: true)?.CloseModal();
            return;
        }

        if (UiInputRouter.TryGetActionValue(action, "modal:value", out string value))
        {
            string inputContext = UiInputRouter.FindModalPanel(_skinTemplate, visibleOnly: true)?.InputContext ?? string.Empty;
            ApplyValueFilter(inputContext, value);
            return;
        }

        if (UiInputRouter.TryGetActionValue(action, "filter", out string filter))
        {
            _activeGameFilter = filter;
            _activeValueFilter = string.Empty;
            _activeValueFilterValue = string.Empty;
            if (GameListFilter.RequiresValueChoice(_activeGameFilter))
            {
                ShowValueFilterDialog(_activeGameFilter);
                return;
            }

            ApplyGameFilters();
            SetStatusMessage($"Filter: {_activeGameFilter}");
            return;
        }

        if (UiInputRouter.TryGetActionValue(action, "image", out string imageTab))
        {
            string requestedImageTab = imageTab;
            _activeImageTab = string.Equals(GameListFilter.NormalizeToken(requestedImageTab), "images", StringComparison.OrdinalIgnoreCase)
                ? "Snapshots"
                : requestedImageTab;
            SetStatusMessage($"Image panel: {_activeImageTab}");
            return;
        }

        if (UiInputRouter.IsAction(action, "favorites"))
        {
            ToggleFavorite();
            return;
        }

        if (UiInputRouter.IsAction(action, "export"))
        {
            SetStatusMessage("Export selected list to file");
            return;
        }

        if (UiInputRouter.IsAction(action, "auditmedia"))
        {
            SetStatusMessage("Audit media");
            return;
        }

        if (UiInputRouter.IsAction(action, "dats"))
        {
            _activeImageTab = "Infos";
            SetStatusMessage("DATs view");
            return;
        }

        if (UiInputRouter.IsAction(action, "pageup"))
        {
            SetNavigationSoundEvent(EventCode.PageUp, MoveCurrentListByPage(previous: true));
            return;
        }

        if (UiInputRouter.IsAction(action, "pagedown"))
        {
            SetNavigationSoundEvent(EventCode.PageDown, MoveCurrentListByPage(previous: false));
            return;
        }

        if (UiInputRouter.IsAction(action, "search") || UiInputRouter.IsAction(action, "search:focus"))
        {
            UiInputRouter.FocusTextInput(_skinTemplate, "Search");
            return;
        }

        switch (action.ToLowerInvariant())
        {
            case "launch":
            case "select":
                SelectCurrent();
                LastSoundEventCode = EventCode.Select;
                break;
            case "prevgame":
            case "prev_game":
            case "previousgame":
            case "previous_game":
                SetNavigationSoundEvent(EventCode.PrevGame, MoveCurrentList(previous: true));
                break;
            case "nextgame":
            case "next_game":
                SetNavigationSoundEvent(EventCode.NextGame, MoveCurrentList(previous: false));
                break;
            case "pageup":
                SetNavigationSoundEvent(EventCode.PageUp, MoveCurrentListByPage(previous: true));
                break;
            case "pagedown":
                SetNavigationSoundEvent(EventCode.PageDown, MoveCurrentListByPage(previous: false));
                break;
            case "search:focus":
                UiInputRouter.FocusTextInput(_skinTemplate, "Search");
                break;
            case "exit":
            case "exit_frontend":
                BeginShutdown();
                break;
        }
    }

    private void HandleUITextInput(string text)
    {
        if (!UiInputRouter.HandleUITextInput(_skinTemplate, text, out UIObject? target))
        {
            return;
        }

        if (string.Equals(target?.InputRole, "Search", StringComparison.OrdinalIgnoreCase))
        {
            ApplyGameFilters();
        }
    }

    private void PopulateVisibleModalPanel(Skin skin)
    {
        UIPanel? modalPanel = UiInputRouter.FindModalPanel(skin, visibleOnly: true);
        if (modalPanel is null)
        {
            return;
        }

        UIPanel? dialog = UiInputRouter.FindObject(
            modalPanel.Children,
            static obj => obj is UIPanel
                && string.Equals(obj.Name, "Modal Dialog", StringComparison.OrdinalIgnoreCase)) as UIPanel;
        UIText? title = UiInputRouter.FindObject(
            modalPanel.Children,
            static obj => obj is UIText
                && string.Equals(obj.Name, "Modal Title", StringComparison.OrdinalIgnoreCase)) as UIText;
        UIButton? itemTemplate = UiInputRouter.FindObject(
            modalPanel.Children,
            static obj => obj is UIButton
                && string.Equals(obj.Name, "Modal Value Template", StringComparison.OrdinalIgnoreCase)) as UIButton;
        if (dialog is null || itemTemplate is null)
        {
            return;
        }

        if (title is not null)
        {
            title.Text = $"{modalPanel.InputContext} - Search: {modalPanel.InputText}_";
        }

        IReadOnlyList<string> modalValues = modalPanel.GetVisibleItems();
        modalPanel.SelectedItemIndex = Math.Clamp(modalPanel.SelectedItemIndex, 0, Math.Max(0, modalValues.Count - 1));
        int visibleCount = Math.Min(
            Math.Max(1, modalPanel.PageSize),
            Math.Max(0, modalValues.Count - modalPanel.SelectedItemIndex));
        dialog.Children.RemoveAll(static obj => obj.Name.StartsWith("Modal Value ", StringComparison.OrdinalIgnoreCase));
        for (int index = 0; index < visibleCount; index++)
        {
            string value = modalValues[modalPanel.SelectedItemIndex + index];
            KHRect templateRect = itemTemplate.Rect;
            KHRect rowRect = new(
                templateRect.X,
                templateRect.Y + (index * templateRect.Height),
                templateRect.Width,
                templateRect.Height);
            UIButton row = UiObjectFactory.CreateButtonFromTemplate(
                itemTemplate,
                $"Modal Value {index}",
                value,
                $"ui:modal:value:{value}",
                rowRect);
            if (index == 0)
            {
                row.BackgroundColor = KHColor.FromArgb(190, 130, 130, 0);
            }

            dialog.Children.Add(row);
        }

        if (skin.CurrentScreen is { } screen)
        {
            screen.Scene = KHScene.FromObjects(screen.Objects);
        }
    }

    private void ShowValueFilterDialog(string filter)
    {
        IReadOnlyList<string> values = GameListFilter.BuildValueChoices(_sourceGames.Items, filter);
        UIPanel? modalPanel = UiInputRouter.FindModalPanel(_skinTemplate, visibleOnly: false);
        if (values.Count == 0 || modalPanel is null)
        {
            ApplyGameFilters();
            SetStatusMessage($"Filter: {filter}");
            return;
        }

        UiInputRouter.ClearTextInputFocus(_skinTemplate);
        modalPanel.ShowModal(filter, values);
        SetStatusMessage($"Choose {filter}");
    }

    private void ApplyValueFilter(string filter, string value)
    {
        if (string.IsNullOrWhiteSpace(filter) || string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        _activeGameFilter = filter;
        _activeValueFilter = filter;
        _activeValueFilterValue = value;
        UiInputRouter.FindModalPanel(_skinTemplate, visibleOnly: true)?.CloseModal();
        ApplyGameFilters();
        SetStatusMessage($"{_activeValueFilter}: {value}");
    }

    private void ApplyGameFilters()
    {
        string selectedBefore = _games.GetCurrentGame()?.GameName ?? _config.RomName;
        List<GameEntry> matches = GameListFilter.Apply(
                _sourceGames.Items,
                GetSearchText(),
                _activeGameFilter,
                _activeValueFilter,
                _activeValueFilterValue,
                IsGameInFavorites)
            .Select(static entry => entry.Clone())
            .ToList();

        _games.Release();
        _games.GameListFilename = _sourceGames.GameListFilename;
        _games.EmulatorName = _sourceGames.EmulatorName;
        _games.ListGenerationParameters = _sourceGames.ListGenerationParameters;
        _games.FilterFilename = _sourceGames.FilterFilename;
        _games.WrapAround = _sourceGames.WrapAround;

        for (int index = 0; index < matches.Count; index++)
        {
            matches[index].Index = index;
            _games.Items.Add(matches[index]);
        }

        if (!string.IsNullOrWhiteSpace(selectedBefore))
        {
            _games.GotoGame(selectedBefore);
        }
        else
        {
            _games.GotoFirstGame();
        }

        _config.RomName = _games.GetCurrentGame()?.GameName ?? string.Empty;
        ResetGridNavigationState();
    }

    private string GetSearchText()
        => UiInputRouter.FindTextInput(_skinTemplate, "Search")?.InputText ?? string.Empty;

    private bool IsGameInFavorites(GameEntry entry)
    {
        string favoritesPath = Path.Combine(_paths.AppRoot, "lists", "favorites.lst");
        if (!CaseInsensitivePath.FileExists(favoritesPath))
        {
            return false;
        }

        GameList favorites = new GameList();
        return favorites.Load(favoritesPath) && favorites.FindByName(entry.GameName) is not null;
    }

    private bool MoveEmulator(bool previous)
    {
        _activePane = FrontendPane.Emulators;
        string? before = _catalog.Emulators.GetCurrentGame()?.GameName;
        if (previous)
        {
            _catalog.Emulators.MovePrev();
        }
        else
        {
            _catalog.Emulators.MoveNext();
        }

        SyncSelectionAfterNavigation(forceReloadGames: true);
        string? after = _catalog.Emulators.GetCurrentGame()?.GameName;
        return !string.Equals(before, after, StringComparison.OrdinalIgnoreCase);
    }

    private GameList GetActiveList()
        => _activePane switch
        {
            FrontendPane.Emulators => _catalog.Emulators,
            FrontendPane.Categories => _catalog.Categories,
            _ => _games
        };

    private void SyncSelectionAfterNavigation(bool forceReloadGames = false)
    {
        string? emulator = _catalog.Emulators.GetCurrentGame()?.GameName;
        string? category = _catalog.Categories.GetCurrentGame()?.GameName;

        _currentEmulatorFilename = emulator ?? _currentEmulatorFilename;
        _currentCategoryFilename = category ?? _currentCategoryFilename;
        PersistPositionIfChanged();

        if (_activePane == FrontendPane.Games)
        {
            _config.RomName = _games.GetCurrentGame()?.GameName ?? _config.RomName;
            return;
        }

        _config.RomName = string.Empty;
        if (forceReloadGames || _activePane is FrontendPane.Emulators or FrontendPane.Categories)
        {
            ReloadGamesForSelection(emulator, category);
        }
    }

    private void ReloadGamesForSelection(string? emulatorFilename, string? categoryFilename)
    {
        bool reloaded = TryLoadGamesForSelection(_sourceGames, _paths, emulatorFilename, categoryFilename, _logger);
        if (!reloaded && _sourceGames.Items.Count == 0)
        {
            _sourceGames.CreateDummyData();
        }

        ApplyGameFilters();
        if (_games.Items.Count == 0)
        {
            _games.CopyFrom(_sourceGames);
        }

        _config.RomName = _games.GetCurrentGame()?.GameName ?? string.Empty;
        ResetGridNavigationState();
    }

    private void EnsureSkinGameList()
    {
        string? categoryFilename = _skinTemplate?.Screens
            .Select(static screen => NormalizeCatalogFileName(screen.GameCategoryFile, ".kat"))
            .FirstOrDefault(static file => !string.IsNullOrWhiteSpace(file))
            ?? _currentCategoryFilename;
        string? expectedListFile = ReadCategoryGameListFile(_paths, categoryFilename);
        if (string.IsNullOrWhiteSpace(expectedListFile)
            || string.Equals(Path.GetFileName(_games.GameListFilename), Path.GetFileName(expectedListFile), StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        string expectedListPath = CaseInsensitivePath.ResolveFileOrOriginal(
            Path.Combine(_paths.AppRoot, "lists", Path.GetFileName(expectedListFile)));
        GameList reloaded = new GameList();
        if (!File.Exists(expectedListPath) || !reloaded.Load(expectedListPath))
        {
            _logger.Warn($"Skin expected list {expectedListPath} could not be loaded; keeping {_games.GameListFilename}.");
            return;
        }

        reloaded.WrapAround = _config.ListWraparound;
        reloaded.GotoFirstGame();
        _games.CopyFrom(reloaded);
        _sourceGames.CopyFrom(reloaded);
        _currentCategoryFilename = categoryFilename;
        if (!string.IsNullOrWhiteSpace(categoryFilename))
        {
            _catalog.Categories.GotoGame(categoryFilename);
        }

        _config.RomName = _games.GetCurrentGame()?.GameName ?? string.Empty;
        _logger.Info($"Skin selected game list {expectedListFile} from {categoryFilename}.");
    }

    private void PersistPositionIfChanged()
    {
        if (string.Equals(_lastPersistedEmulatorFilename, _currentEmulatorFilename, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(_lastPersistedCategoryFilename, _currentCategoryFilename, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        FrontendPositionStore.Save(
            _paths.PositionFile,
            new FrontendPosition(_currentEmulatorFilename, _currentCategoryFilename),
            _logger);
        _lastPersistedEmulatorFilename = _currentEmulatorFilename;
        _lastPersistedCategoryFilename = _currentCategoryFilename;
    }

    // The toggle itself is Libcore's EventManager.TryApplySettingToggle; it changes only the running session and
    // never writes khameleon.kfg (Konfig is what saves settings). The frontend just reports the new state.
    private void ApplySettingToggle(EventCode eventCode)
    {
        if (EventManager.TryApplySettingToggle(eventCode, _config, out string statusMessage))
        {
            _logger.Info(statusMessage);
            SetStatusMessage(statusMessage);
        }
    }

    private bool IsFavoritesListActive()
        => string.Equals(Path.GetFileName(_games.GameListFilename), "favorites.lst", StringComparison.OrdinalIgnoreCase);

    private void SetStatusMessage(string message)
    {
        _statusMessage = message;
        _statusMessageExpiresUtc = DateTimeOffset.UtcNow.Add(StatusMessageDuration);
        _logger.Info(message);
    }

    private string? GetVisibleStatusMessage()
    {
        if (_statusMessageExpiresUtc is null || DateTimeOffset.UtcNow <= _statusMessageExpiresUtc.Value)
        {
            return _statusMessage;
        }

        _statusMessage = null;
        _statusMessageExpiresUtc = null;
        return null;
    }

    private void UpdateFps()
    {
        // KHDEBUG_FRAME_LOG=1 logs every frame's duration, which the 250 ms FPS average hides: a single long
        // frame (a stall loading a model or a texture) shows up here as one large value.
        if (FrameLogEnabled)
        {
            long timestamp = System.Diagnostics.Stopwatch.GetTimestamp();
            if (_lastFrameTimestamp != 0)
            {
                double frameMs = System.Diagnostics.Stopwatch.GetElapsedTime(_lastFrameTimestamp, timestamp).TotalMilliseconds;
                Console.Error.WriteLine($"TRACE frame: {frameMs.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)} ms");
            }

            _lastFrameTimestamp = timestamp;
        }

        _frameCounterSinceSample++;
        long now = AnimationClock.Milliseconds;
        long elapsed = now - _lastFrameSampleTicks;
        if (elapsed < 250)
        {
            return;
        }

        _lastComputedFps = _frameCounterSinceSample * 1000d / elapsed;
        _frameCounterSinceSample = 0;
        _lastFrameSampleTicks = now;
        // Logs the same value the on-screen FPS overlay shows (KHDEBUG_FPS_LOG=1) -- a headless/scripted
        // way to read real frame timing without visually parsing the tiny overlay text from a screenshot,
        // and without the -mngwrite capture path's own disk-I/O overhead skewing the measurement.
        if (Environment.GetEnvironmentVariable("KHDEBUG_FPS_LOG") == "1")
        {
            Console.Error.WriteLine($"TRACE fps: {_lastComputedFps:0.0}");
        }
    }

    private static GameList BuildCatalogList(
        IEnumerable<string> fileNames,
        Func<string, string?>? displayNameResolver = null)
    {
        GameList list = new GameList();
        foreach (string? fileName in fileNames.Where(static value => !string.IsNullOrWhiteSpace(value)))
        {
            string trimmedFileName = fileName.Trim();
            string fallbackDescription = Path.GetFileNameWithoutExtension(trimmedFileName);
            list.Items.Add(new GameEntry
            {
                GameName = trimmedFileName,
                Description = displayNameResolver?.Invoke(trimmedFileName) ?? fallbackDescription,
                Index = list.Items.Count
            });
        }

        list.GotoFirstGame();
        return list;
    }

    private static IReadOnlyList<string> ResolveSkinCatalogFiles(
        IEnumerable<string>? skinFiles,
        string defaultFile,
        string extension,
        params string[] preferredFiles)
    {
        List<string> files = (skinFiles ?? [])
            .Select(file => NormalizeCatalogFileName(file, extension))
            .Where(static file => !string.IsNullOrWhiteSpace(file))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        AddCatalogFile(defaultFile);
        foreach (string preferredFile in preferredFiles)
        {
            AddCatalogFile(preferredFile);
        }

        return files;

        void AddCatalogFile(string file)
        {
            string normalizedFile = NormalizeCatalogFileName(file, extension);
            if (!string.IsNullOrWhiteSpace(normalizedFile) &&
                !files.Contains(normalizedFile, StringComparer.OrdinalIgnoreCase))
            {
                files.Add(normalizedFile);
            }
        }
    }

    private static string? ResolveSkinCategory(Skin? skinTemplate, IReadOnlyList<string> availableFiles)
    {
        string? skinCategory = skinTemplate?.Screens
            .Select(static screen => NormalizeCatalogFileName(screen.GameCategoryFile, ".kat"))
            .FirstOrDefault(static file => !string.IsNullOrWhiteSpace(file));
        if (string.IsNullOrWhiteSpace(skinCategory))
        {
            return null;
        }

        if (availableFiles.Any(file => string.Equals(file, skinCategory, StringComparison.OrdinalIgnoreCase)))
        {
            return skinCategory;
        }

        return availableFiles.FirstOrDefault();
    }

    private static string? ResolveInitialCatalogFile(string? savedFile, string defaultFile, IReadOnlyList<string> availableFiles)
    {
        string normalizedSaved = NormalizeCatalogFileName(savedFile, Path.GetExtension(defaultFile));
        if (!string.IsNullOrWhiteSpace(normalizedSaved)
            && availableFiles.Any(file => string.Equals(file, normalizedSaved, StringComparison.OrdinalIgnoreCase)))
        {
            return normalizedSaved;
        }

        string normalizedDefault = NormalizeCatalogFileName(defaultFile, Path.GetExtension(defaultFile));
        if (!string.IsNullOrWhiteSpace(normalizedDefault)
            && availableFiles.Any(file => string.Equals(file, normalizedDefault, StringComparison.OrdinalIgnoreCase)))
        {
            return normalizedDefault;
        }

        return availableFiles.FirstOrDefault();
    }

    private static string NormalizeCatalogFileName(string? value, string extension)
    {
        string fileName = Path.GetFileName((value ?? string.Empty).Trim());
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return string.Empty;
        }

        if (string.IsNullOrWhiteSpace(extension))
        {
            extension = Path.GetExtension(fileName);
        }

        return !string.IsNullOrWhiteSpace(extension) && !fileName.EndsWith(extension, StringComparison.OrdinalIgnoreCase)
            ? fileName + extension
            : fileName;
    }

    private static GameList LoadGameList(
        KhameleonPaths paths,
        string? emulatorFilename,
        string? categoryFilename,
        IKhameleonLogger logger)
    {
        GameList gameList = new GameList();
        if (TryLoadGamesForSelection(gameList, paths, emulatorFilename, categoryFilename, logger))
        {
            gameList.GotoFirstGame();
            return gameList;
        }

        gameList.CreateDummyData();
        logger.Warn("No loadable game list was found. Using dummy frontend game data.");
        return gameList;
    }

    private void MarkSkinStarted()
    {
        if (_skinTemplate is not null)
        {
            _skinTemplate.StartedTicks = _activeAnimationStartedTicks;
        }
    }

    private static Skin? LoadSkinTemplate(KhameleonPaths paths, Params config, IKhameleonLogger logger)
    {
        string skinPath = Path.Combine(paths.AppRoot, "skins", config.SkinFile);
        Skin? originalSkin = SkinLoader.Load(skinPath, Math.Max(800, config.MainScreenXRes), Math.Max(600, config.MainScreenYRes));
        if (originalSkin is null)
        {
            logger.Warn($"Unable to load skin template from {skinPath}. Falling back to generated frontend scene.");
            return null;
        }

        logger.Info($"Loaded skin template from {skinPath} with {originalSkin.Screens.Count} screens");
        return originalSkin;
    }

    private void HandleLoadSkin(string parameter)
    {
        if (string.IsNullOrWhiteSpace(parameter))
        {
            SetStatusMessage("Load skin event ignored because no skin file was provided.");
            return;
        }

        string resolvedSkinFile = parameter.Trim();
        _config.SkinFile = resolvedSkinFile;
        Skin? reloadedSkin = LoadSkinTemplate(_paths, _config, _logger);
        if (reloadedSkin is null)
        {
            SetStatusMessage($"Unable to load skin {resolvedSkinFile}");
            return;
        }

        _skinTemplate = reloadedSkin;
        CaptureLoadedSkinTemplateState();
        ResetGridNavigationState();
        _activeAnimationEventCode = ResolveStartupAnimationEventCode();
        _activeAnimationStartedTicks = AnimationClock.Milliseconds;
        MarkSkinStarted();
        if (_config.DebugAnimations != 0)
        {
            _logger.Info($"Animation startup event after skin load: {_activeAnimationEventCode}");
        }

        SetStatusMessage($"Loaded skin {resolvedSkinFile}");
    }

    private void CaptureLoadedSkinTemplateState()
    {
        // Stored as resolved on disk, the way TryHotReloadSkinTemplate compares it; otherwise a skin named with
        // different letter case on Linux/macOS would look changed, and reload, on every check.
        bool skinExists = CaseInsensitivePath.TryResolveFile(
            Path.Combine(_paths.AppRoot, "skins", _config.SkinFile),
            out string skinPath);
        _loadedSkinTemplatePath = skinExists ? skinPath : Path.Combine(_paths.AppRoot, "skins", _config.SkinFile);
        _loadedSkinTemplateWriteUtc = skinExists
            ? File.GetLastWriteTimeUtc(skinPath)
            : DateTime.MinValue;
    }

    private void TryHotReloadSkinTemplate()
    {
        if (_skinTemplate is null)
        {
            return;
        }

        long nowTicks = AnimationClock.Milliseconds;
        if (nowTicks < _nextSkinTemplateReloadCheckTicks)
        {
            return;
        }

        _nextSkinTemplateReloadCheckTicks = nowTicks + 260L;
        string currentSkinPath = Path.Combine(_paths.AppRoot, "skins", _config.SkinFile);
        if (!CaseInsensitivePath.TryResolveFile(currentSkinPath, out currentSkinPath))
        {
            return;
        }

        DateTime writeUtc = File.GetLastWriteTimeUtc(currentSkinPath);
        if (string.Equals(_loadedSkinTemplatePath, currentSkinPath, StringComparison.OrdinalIgnoreCase)
            && writeUtc <= _loadedSkinTemplateWriteUtc)
        {
            return;
        }

        Skin? reloaded = SkinLoader.Load(
            currentSkinPath,
            Math.Max(800, _config.MainScreenXRes),
            Math.Max(600, _config.MainScreenYRes));
        if (reloaded is null)
        {
            _logger.Warn($"Hot reload skipped because skin could not be parsed: {currentSkinPath}");
            _loadedSkinTemplatePath = currentSkinPath;
            _loadedSkinTemplateWriteUtc = writeUtc;
            return;
        }

        _skinTemplate = reloaded;
        _loadedSkinTemplatePath = currentSkinPath;
        _loadedSkinTemplateWriteUtc = writeUtc;
        ResetGridNavigationState();
        _activeAnimationEventCode = ResolveStartupAnimationEventCode();
        _activeAnimationStartedTicks = AnimationClock.Milliseconds;
        MarkSkinStarted();
        SetStatusMessage($"Reloaded skin {_config.SkinFile}");
        if (_config.DebugAnimations != 0)
        {
            _logger.Info($"Animation startup event after hot reload: {_activeAnimationEventCode}");
        }
    }

    private EventCode ResolveStartupAnimationEventCode()
    {
        if (_skinTemplate is null || _skinTemplate.Screens.Count == 0)
        {
            return EventCode.StartFrontend;
        }

        SkinScreen currentScreen = _skinTemplate.CurrentScreen ?? _skinTemplate.Screens[0];
        if (ScreenHasStartupAnimation(currentScreen, EventCode.StartTheme))
        {
            return EventCode.StartTheme;
        }

        if (ScreenHasStartupAnimation(currentScreen, EventCode.StartFrontend))
        {
            return EventCode.StartFrontend;
        }

        return EventCode.StartTheme;
    }

    private static bool ScreenHasStartupAnimation(SkinScreen screen, EventCode startupEventCode)
    {
        if (screen.BackgroundObject is not null && ObjectHasStartupAnimation(screen.BackgroundObject, startupEventCode))
        {
            return true;
        }

        foreach (UIObject obj in screen.Objects)
        {
            if (ObjectHasStartupAnimation(obj, startupEventCode))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ObjectHasStartupAnimation(UIObject obj, EventCode startupEventCode)
    {
        foreach (UiEventAnimation eventAnimation in obj.EventAnimations)
        {
            if (eventAnimation.EventCode == startupEventCode)
            {
                return true;
            }
        }

        foreach (UiCannedAnimation cannedAnimation in obj.CannedAnimations)
        {
            if (cannedAnimation.EventCode == startupEventCode)
            {
                return true;
            }
        }

        if (obj is UIPanel panel)
        {
            foreach (UIObject child in panel.Children)
            {
                if (ObjectHasStartupAnimation(child, startupEventCode))
                {
                    return true;
                }
            }
        }
        else if (obj is UIWindow window)
        {
            foreach (UIObject child in window.Children)
            {
                if (ObjectHasStartupAnimation(child, startupEventCode))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool TryHandleGridNavigation(EventCode eventCode, out bool selectionChanged)
    {
        selectionChanged = false;
        if (NormalizeListItemType(_skinTemplate?.CurrentScreen?.ListItemType) != "gamelist" ||
            _games.Items.Count == 0)
        {
            return false;
        }
        UIGrid? grid = GetActiveGrid();
        if (grid is null)
        {
            return false;
        }

        GridDirection direction = eventCode switch
        {
            EventCode.PrevItem => GridDirection.Up,
            EventCode.PrevGame => GridDirection.Up,
            EventCode.NextItem => GridDirection.Down,
            EventCode.NextGame => GridDirection.Down,
            EventCode.PrevCategory => GridDirection.Left,
            EventCode.PrevEmulator => GridDirection.Left,
            EventCode.NextCategory => GridDirection.Right,
            EventCode.NextEmulator => GridDirection.Right,
            EventCode.PageUp => GridDirection.Left,
            EventCode.PageDown => GridDirection.Right,
            _ => GridDirection.None
        };
        if (direction == GridDirection.None)
        {
            return false;
        }

        int columns = Math.Max(1, grid.HorizontalCount);
        int rows = Math.Max(1, grid.VerticalCount);
        EnsureGridStateInitialized(columns, rows);
        bool moved = MoveGrid(direction, columns, rows, _games.Items.Count);

        if (!moved)
        {
            ApplyGridStateToTemplate(columns, rows);
            return true;
        }

        string? before = _games.GetCurrentGame()?.GameName;
        int selectedIndex = ResolveGridSelectedIndex(columns, _games.Items.Count);
        if (selectedIndex >= 0 && selectedIndex < _games.Items.Count)
        {
            _games.GotoGame(_games.Items[selectedIndex].GameName);
            _activePane = FrontendPane.Games;
            SyncSelectionAfterNavigation();
        }

        string? after = _games.GetCurrentGame()?.GameName;
        selectionChanged = !string.Equals(before, after, StringComparison.OrdinalIgnoreCase);
        ApplyGridStateToTemplate(columns, rows);
        return true;
    }

    private void ApplyGridRuntimeState()
    {
        UIGrid? grid = GetActiveGrid();
        if (grid is null || _games.Items.Count == 0)
        {
            ResetGridNavigationState();
            return;
        }

        int columns = Math.Max(1, grid.HorizontalCount);
        int rows = Math.Max(1, grid.VerticalCount);
        EnsureGridStateInitialized(columns, rows);
        ApplyGridStateToTemplate(columns, rows);
    }

    private bool MoveGrid(GridDirection direction, int columns, int rows, int itemCount)
    {
        int startOffset = _gridListOffset;
        int startCursorX = _gridCursorX;
        int startCursorY = _gridCursorY;

        switch (direction)
        {
            case GridDirection.Up:
                if (_gridCursorY > 0)
                {
                    _gridCursorY--;
                }
                else if (_gridListOffset >= columns)
                {
                    _gridListOffset -= columns;
                }

                break;
            case GridDirection.Down:
                {
                    int downIndex = _gridListOffset + ((_gridCursorY + 1) * columns) + _gridCursorX;
                    if (_gridCursorY < rows - 1 && downIndex < itemCount)
                    {
                        _gridCursorY++;
                    }
                    else
                    {
                        int scrolledDownIndex = _gridListOffset + columns + (_gridCursorY * columns) + _gridCursorX;
                        if (scrolledDownIndex < itemCount)
                        {
                            _gridListOffset += columns;
                        }
                    }

                    break;
                }
            case GridDirection.Left:
                if (_gridCursorX > 0)
                {
                    _gridCursorX--;
                }
                else if (_gridListOffset > 0)
                {
                    _gridListOffset--;
                }

                break;
            case GridDirection.Right:
                {
                    int rightIndex = _gridListOffset + (_gridCursorY * columns) + (_gridCursorX + 1);
                    if (_gridCursorX < columns - 1 && rightIndex < itemCount)
                    {
                        _gridCursorX++;
                    }
                    else
                    {
                        int scrolledRightIndex = _gridListOffset + 1 + (_gridCursorY * columns) + _gridCursorX;
                        if (scrolledRightIndex < itemCount)
                        {
                            _gridListOffset++;
                        }
                    }

                    break;
                }
        }

        NormalizeGridState(columns, rows, itemCount);
        return startOffset != _gridListOffset || startCursorX != _gridCursorX || startCursorY != _gridCursorY;
    }

    private int ResolveGridSelectedIndex(int columns, int itemCount)
    {
        if (itemCount == 0)
        {
            return -1;
        }

        int selectedIndex = _gridListOffset + (_gridCursorY * columns) + _gridCursorX;
        return Math.Clamp(selectedIndex, 0, itemCount - 1);
    }

    private void EnsureGridStateInitialized(int columns, int rows)
    {
        string screenName = _skinTemplate?.CurrentScreen?.Name ?? string.Empty;
        int selectedIndex = ResolveCurrentGameIndex();
        bool shouldReset = !_gridStateInitialized
            || !string.Equals(_gridStateScreenName, screenName, StringComparison.OrdinalIgnoreCase)
            || _gridStateHorizCount != columns
            || _gridStateVertCount != rows;

        if (shouldReset)
        {
            _gridStateInitialized = true;
            _gridStateScreenName = screenName;
            _gridStateHorizCount = columns;
            _gridStateVertCount = rows;
            _gridListOffset = selectedIndex;
            _gridCursorX = 0;
            _gridCursorY = 0;
        }

        NormalizeGridState(columns, rows, _games.Items.Count);
        int gridSelectedIndex = ResolveGridSelectedIndex(columns, _games.Items.Count);
        if (gridSelectedIndex != selectedIndex)
        {
            _gridListOffset = selectedIndex;
            _gridCursorX = 0;
            _gridCursorY = 0;
            NormalizeGridState(columns, rows, _games.Items.Count);
        }
    }

    private void ApplyGridStateToTemplate(int columns, int rows)
    {
        if (_skinTemplate?.CurrentScreen is null)
        {
            return;
        }

        NormalizeGridState(columns, rows, _games.Items.Count);
        foreach (UIGrid grid in _skinTemplate.CurrentScreen.Objects.OfType<UIGrid>())
        {
            grid.ListOffset = _gridListOffset;
            grid.CursorX = _gridCursorX;
            grid.CursorY = _gridCursorY;
        }
    }

    private void NormalizeGridState(int columns, int rows, int itemCount)
    {
        if (itemCount <= 0)
        {
            _gridListOffset = 0;
            _gridCursorX = 0;
            _gridCursorY = 0;
            return;
        }

        _gridListOffset = Math.Clamp(_gridListOffset, 0, itemCount - 1);
        int visibleSlots = Math.Max(1, columns * rows);
        int maxOffset = Math.Min(visibleSlots - 1, itemCount - 1 - _gridListOffset);
        int cursorOffset = (_gridCursorY * columns) + _gridCursorX;
        cursorOffset = Math.Clamp(cursorOffset, 0, maxOffset);
        _gridCursorY = cursorOffset / columns;
        _gridCursorX = cursorOffset % columns;
    }

    private int ResolveCurrentGameIndex()
    {
        GameEntry? currentGame = _games.GetCurrentGame();
        if (currentGame is null)
        {
            return 0;
        }

        int selectedIndex = _games.Items.FindIndex(
            entry => string.Equals(entry.GameName, currentGame.GameName, StringComparison.OrdinalIgnoreCase));
        return selectedIndex >= 0 ? selectedIndex : 0;
    }

    private UIGrid? GetActiveGrid()
        => _skinTemplate?.CurrentScreen?.Objects.OfType<UIGrid>().FirstOrDefault();

    private void ResetGridNavigationState()
    {
        _gridStateInitialized = false;
        _gridStateScreenName = string.Empty;
        _gridStateHorizCount = 0;
        _gridStateVertCount = 0;
        _gridListOffset = 0;
        _gridCursorX = 0;
        _gridCursorY = 0;
    }

    private static bool TryLoadGamesForSelection(GameList gameList, KhameleonPaths paths, string? emulatorFilename, string? categoryFilename, IKhameleonLogger logger)
    {
        string? effectiveCategoryFilename = ResolveEffectiveCategoryFilename(paths, emulatorFilename, categoryFilename);
        foreach (string requestedList in BuildGameListCandidates(paths, emulatorFilename, categoryFilename))
        {
            if (!CaseInsensitivePath.TryResolveFile(requestedList, out string candidate))
            {
                continue;
            }

            if (gameList.Load(candidate))
            {
                logger.Info($"Loaded frontend game list from {candidate}");
                return true;
            }
        }

        if (!string.IsNullOrWhiteSpace(effectiveCategoryFilename) &&
            !string.Equals(effectiveCategoryFilename, categoryFilename, StringComparison.OrdinalIgnoreCase))
        {
            foreach (string requestedList in BuildGameListCandidates(paths, emulatorFilename, effectiveCategoryFilename))
            {
                if (!CaseInsensitivePath.TryResolveFile(requestedList, out string candidate))
                {
                    continue;
                }

                if (gameList.Load(candidate))
                {
                    logger.Info($"Loaded frontend game list from {candidate}");
                    return true;
                }
            }
        }

        return false;
    }

    private static IEnumerable<string> BuildGameListCandidates(KhameleonPaths paths, string? emulatorFilename, string? categoryFilename)
    {
        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string listsRoot = Path.Combine(paths.AppRoot, "lists");
        string? effectiveCategoryFilename = ResolveEffectiveCategoryFilename(paths, emulatorFilename, categoryFilename);

        foreach (string fileName in GetConfiguredListFiles(paths, effectiveCategoryFilename))
        {
            string fullPath = Path.Combine(listsRoot, fileName);
            if (seen.Add(fullPath))
            {
                yield return fullPath;
            }
        }

        foreach (string? fileName in new[]
                 {
                     ConvertCatalogFileToListFile(effectiveCategoryFilename),
                     ConvertCatalogFileToListFile(emulatorFilename),
                     "favorites.lst",
                     "allgames.lst"
                 })
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                continue;
            }

            string fullPath = Path.Combine(listsRoot, fileName);
            if (seen.Add(fullPath))
            {
                yield return fullPath;
            }
        }

        if (!Directory.Exists(listsRoot))
        {
            yield break;
        }

        foreach (string fullPath in Directory.EnumerateFiles(listsRoot, "*.lst", CaseInsensitivePath.PatternOptions()))
        {
            if (seen.Add(fullPath))
            {
                yield return fullPath;
            }
        }
    }

    private static string? ResolveEffectiveCategoryFilename(KhameleonPaths paths, string? emulatorFilename, string? categoryFilename)
    {
        if (!string.IsNullOrWhiteSpace(categoryFilename))
        {
            return categoryFilename;
        }

        return ReadEmulatorCategoryFilename(paths, emulatorFilename);
    }

    private static IEnumerable<string> GetConfiguredListFiles(KhameleonPaths paths, string? categoryFilename)
    {
        string? configuredListFile = ReadCategoryGameListFile(paths, categoryFilename);
        if (!string.IsNullOrWhiteSpace(configuredListFile))
        {
            yield return configuredListFile;
        }
    }

    private static string? ReadEmulatorCategoryFilename(KhameleonPaths paths, string? emulatorFilename)
    {
        if (string.IsNullOrWhiteSpace(emulatorFilename))
        {
            return null;
        }

        string emulatorPath = Path.Combine(paths.AppRoot, "emulators", Path.GetFileName(emulatorFilename));
        if (!CaseInsensitivePath.TryResolveFile(emulatorPath, out emulatorPath))
        {
            return null;
        }

        XMLFile xmlDocument = new XMLFile();
        if (!xmlDocument.Load(emulatorPath) || !xmlDocument.FindElem("Emulator"))
        {
            return null;
        }

        xmlDocument.IntoElem();
        bool loaded = xmlDocument.LoadXMLString("CategoryFilename", out string categoryFileName);
        xmlDocument.OutOfElem();
        if (!loaded || string.IsNullOrWhiteSpace(categoryFileName))
        {
            return null;
        }

        return categoryFileName;
    }

    private static string? ReadCategoryGameListFile(KhameleonPaths paths, string? categoryFilename)
    {
        if (string.IsNullOrWhiteSpace(categoryFilename))
        {
            return null;
        }

        string categoryPath = Path.Combine(paths.AppRoot, "categories", Path.GetFileName(categoryFilename));
        if (!CaseInsensitivePath.TryResolveFile(categoryPath, out categoryPath))
        {
            return null;
        }

        XMLFile xmlDocument = new XMLFile();
        if (!xmlDocument.Load(categoryPath) || !xmlDocument.FindElem("GameCategory"))
        {
            return null;
        }

        xmlDocument.IntoElem();
        bool loaded = xmlDocument.LoadXMLString("GameListFile", out string gameListFile);
        xmlDocument.OutOfElem();
        if (!loaded || string.IsNullOrWhiteSpace(gameListFile))
        {
            return null;
        }

        return gameListFile;
    }

    private static string? ReadCategoryDisplayName(KhameleonPaths paths, string? categoryFilename)
    {
        if (string.IsNullOrWhiteSpace(categoryFilename))
        {
            return null;
        }

        string categoryPath = Path.Combine(paths.AppRoot, "categories", Path.GetFileName(categoryFilename));
        if (!CaseInsensitivePath.TryResolveFile(categoryPath, out categoryPath))
        {
            return null;
        }

        XMLFile xmlDocument = new XMLFile();
        if (!xmlDocument.Load(categoryPath) || !xmlDocument.FindElem("GameCategory"))
        {
            return null;
        }

        xmlDocument.IntoElem();
        bool loaded = xmlDocument.LoadXMLString("CategoryName", out string categoryName);
        xmlDocument.OutOfElem();
        return loaded && !string.IsNullOrWhiteSpace(categoryName)
            ? categoryName
            : null;
    }

    private static string? ReadEmulatorDisplayName(KhameleonPaths paths, string? emulatorFilename)
    {
        if (string.IsNullOrWhiteSpace(emulatorFilename))
        {
            return null;
        }

        string emulatorPath = Path.Combine(paths.AppRoot, "emulators", Path.GetFileName(emulatorFilename));
        if (!CaseInsensitivePath.TryResolveFile(emulatorPath, out emulatorPath))
        {
            return null;
        }

        XMLFile xmlDocument = new XMLFile();
        if (!xmlDocument.Load(emulatorPath) || !xmlDocument.FindElem("Emulator"))
        {
            return null;
        }

        xmlDocument.IntoElem();
        bool loaded = xmlDocument.LoadXMLString("EmulatorDisplayName", out string displayName);
        xmlDocument.OutOfElem();
        return loaded && !string.IsNullOrWhiteSpace(displayName)
            ? displayName
            : null;
    }

    private static string? ConvertCatalogFileToListFile(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return null;
        }

        return Path.ChangeExtension(Path.GetFileName(fileName), ".lst");
    }

    private static string NormalizeListItemType(string? value)
        => string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : new string(value.Where(static ch => !char.IsWhiteSpace(ch) && ch != '_').ToArray()).ToLowerInvariant();

    private enum GridDirection
    {
        None = 0,
        Up = 1,
        Down = 2,
        Left = 3,
        Right = 4
    }

    private sealed record PendingLaunch(
        EmulatorLaunchRequest Request,
        string GameDescription,
        long StartedTicks,
        TimeSpan Duration);
}

internal static class GameEntryExtensions
{
    public static string DescriptionOrName(this GameEntry gameEntry)
        => !string.IsNullOrWhiteSpace(gameEntry.Description) ? gameEntry.Description : gameEntry.GameName;
}
