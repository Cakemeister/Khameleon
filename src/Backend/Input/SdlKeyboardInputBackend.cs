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

using Khameleon.Common.Diagnostics;
using Khameleon.Common.Runtime;
using Khameleon.Common.Runtime.Interfaces;
using Khameleon.LibCore.Configuration;
using Khameleon.LibCore.Input;
using Khameleon.Sdl;

namespace Khameleon.Backend.Input;

public sealed class SdlKeyboardInputBackend : IInputBackend
{
    private readonly SdlEventQueue _eventQueue;
    private readonly Queue<FiredInputEvent> _events = new();
    private readonly KeyRefs _keyRefs = new();
    private readonly InputState _inputState = new();
    private EventManager? _eventManager;
    private int _repeatDelayMilliseconds = 80;
    private bool _exitRequested;
    private bool _pollLogged;
    private bool _debugInput;
    private IKhameleonLogger? _logger;

    public SdlKeyboardInputBackend(SdlEventQueue eventQueue)
    {
        _eventQueue = eventQueue;
    }

    public string BackendName => "SDLKeyboard";

    public bool ExitRequested => _exitRequested;

    public void Configure(Params libcoreParams, KhameleonPaths paths, IKhameleonLogger logger)
    {
        _repeatDelayMilliseconds = Math.Max(0, libcoreParams.InputRepeatDelay);
        _eventQueue.KeyRepeatDelayMilliseconds = _repeatDelayMilliseconds;
        InputEventMap eventMap = KhameleonInputMapLoader.LoadEventMap(paths.EventsFile, logger);
        _inputState.ResetInput(_keyRefs.KeyDefs.Concat(_keyRefs.MouseKeyDefs));
        _eventManager = new EventManager(_keyRefs, _inputState)
        {
            RepeatDelayMilliseconds = _repeatDelayMilliseconds
        };
        _eventManager.Init(eventMap);
        _debugInput = libcoreParams.DebugInput != 0;
        _logger = logger;
    }

    public void Poll(IKhameleonLogger logger)
    {
        _inputState.RefreshInput();
        while (_eventQueue.TryDequeue(out SdlEvent sdlEvent))
        {
            TranslateEvent(sdlEvent);
        }

        _eventManager?.HandleInputEvents();
        DrainEventManager();

        if (_pollLogged)
        {
            return;
        }

        logger.Info("SDL keyboard input backend initialized");
        if (_debugInput)
        {
            logger.Info("SDL keyboard backend debug logging enabled");
        }
        _pollLogged = true;
    }

    public bool TryDequeueEvent(out FiredInputEvent firedEvent)
    {
        if (_events.Count > 0)
        {
            firedEvent = _events.Dequeue();
            return true;
        }

        firedEvent = new FiredInputEvent();
        return false;
    }

    private void TranslateEvent(SdlEvent sdlEvent)
    {
        if (sdlEvent.Type == SdlEventType.Quit)
        {
            _exitRequested = true;
            _logger?.Info("SDL input received quit event");
            return;
        }

        if ((sdlEvent.Type is not SdlEventType.KeyDown and not SdlEventType.KeyUp)
            || !SdlKeycodeMapper.TryToConsoleKey(sdlEvent.Keycode, out ConsoleKey key))
        {
            TranslateMouseEvent(sdlEvent);
            return;
        }

        if (_debugInput)
        {
            _logger?.Info($"SDL input {(sdlEvent.Type == SdlEventType.KeyDown ? "down" : "up")} {key}");
        }

        if (_eventManager is null)
        {
            return;
        }

        if (sdlEvent.Type == SdlEventType.KeyDown)
        {
            EnqueueUiTextInput(sdlEvent);
            int index = _keyRefs.GetKeyDefIndex(key, InputIoType.Keyboard);
            if (index < 0)
            {
                // Preserve otherwise-unmapped keyboard activity so any key
                // can dismiss the skin screen saver.
                _events.Enqueue(new FiredInputEvent());
                return;
            }

            if (_inputState.Check(InputIoType.Keyboard, index))
            {
                return;
            }

            _inputState.SetKeyState(index, true);
            _eventManager.TriggerImmediateEvent(InputIoType.Keyboard, index);
        }
        else
        {
            int index = _keyRefs.GetKeyDefIndex(key, InputIoType.Keyboard);
            if (index < 0)
            {
                return;
            }

            _inputState.SetKeyState(index, false);
            _eventManager.CancelImmediateEvent(InputIoType.Keyboard, index);
        }
    }

    private void TranslateMouseEvent(SdlEvent sdlEvent)
    {
        if (sdlEvent.Type is not SdlEventType.MouseButtonDown and not SdlEventType.MouseButtonUp)
        {
            return;
        }

        if (_eventManager is null)
        {
            return;
        }

        string buttonName = sdlEvent.MouseButton switch
        {
            1 => "MOUSE_BUTTON1",
            2 => "MOUSE_BUTTON2",
            3 => "MOUSE_BUTTON3",
            _ => string.Empty
        };

        if (string.IsNullOrWhiteSpace(buttonName))
        {
            return;
        }

        int index = _keyRefs.GetKeyDefIndex(buttonName, InputIoType.Mouse);
        if (index < 0)
        {
            return;
        }

        bool pressed = sdlEvent.Type == SdlEventType.MouseButtonDown;
        _inputState.SetKeyState(InputIoType.Mouse, index, pressed);
        if (pressed)
        {
            _events.Enqueue(new FiredInputEvent
            {
                EventCode = EventCode.UiClick,
                Parameter = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{sdlEvent.MouseX},{sdlEvent.MouseY}")
            });
            _eventManager.TriggerImmediateEvent(InputIoType.Mouse, index);
        }
        else
        {
            _eventManager.CancelImmediateEvent(InputIoType.Mouse, index);
        }
    }

    private void EnqueueUiTextInput(SdlEvent sdlEvent)
    {
        string text = sdlEvent.Keycode switch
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
            _ => string.Empty
        };

        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        _events.Enqueue(new FiredInputEvent
        {
            EventCode = EventCode.UiTextInput,
            Parameter = text
        });
    }

    private void DrainEventManager()
    {
        if (_eventManager is null)
        {
            return;
        }

        while (_eventManager.TryDequeueFiredEvent(out FiredInputEvent firedEvent))
        {
            if (_debugInput)
            {
                _logger?.Info($"SDL event runtime fired {firedEvent.EventCode} parameter={firedEvent.Parameter}");
            }

            if (firedEvent.EventCode == EventCode.Unknown)
            {
                continue;
            }

            _events.Enqueue(firedEvent);
            if (_debugInput)
            {
                _logger?.Info($"Queued frontend event {firedEvent.EventCode} parameter={firedEvent.Parameter}");
            }
        }
    }
}
