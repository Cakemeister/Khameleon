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

namespace Khameleon.Backend.Input;

public sealed class ManagedKeyboardInputBackend : IInputBackend
{
    private readonly ManagedKeyboardInputQueue _queue;
    private readonly Queue<FiredInputEvent> _events = new();
    private readonly KeyRefs _keyRefs = new();
    private readonly InputState _inputState = new();
    private EventManager? _eventManager;
    private int _repeatDelayMilliseconds = 80;
    private bool _pollLogged;

    public ManagedKeyboardInputBackend(ManagedKeyboardInputQueue queue)
    {
        _queue = queue;
    }

    public string BackendName => "ManagedKeyboard";

    public bool ExitRequested => false;

    public void Configure(Params libcoreParams, KhameleonPaths paths, IKhameleonLogger logger)
    {
        _repeatDelayMilliseconds = Math.Max(0, libcoreParams.InputRepeatDelay);
        _inputState.ResetInput(_keyRefs.KeyDefs);
        _eventManager = new EventManager(_keyRefs, _inputState)
        {
            RepeatDelayMilliseconds = _repeatDelayMilliseconds
        };
        _eventManager.Init(KhameleonInputMapLoader.LoadEventMap(paths.EventsFile, logger));
    }

    public void Poll(IKhameleonLogger logger)
    {
        _inputState.RefreshInput();
        while (_queue.TryDequeueKey(out ConsoleKey key))
        {
            int index = _keyRefs.GetKeyDefIndex(key, InputIoType.Keyboard);
            if (index < 0 || _eventManager is null)
            {
                _events.Enqueue(new FiredInputEvent());
                continue;
            }

            _inputState.SetKeyState(index, true);
            _eventManager.TriggerImmediateEvent(InputIoType.Keyboard, index);
            _inputState.SetKeyState(index, false);
            _eventManager.CancelImmediateEvent(InputIoType.Keyboard, index);
        }

        _eventManager?.HandleInputEvents();
        DrainEventManager();

        if (_pollLogged)
        {
            return;
        }

        logger.Info("Managed keyboard input initialized");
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

    private void DrainEventManager()
    {
        if (_eventManager is null)
        {
            return;
        }

        while (_eventManager.TryDequeueFiredEvent(out FiredInputEvent firedEvent))
        {
            if (firedEvent.EventCode == EventCode.Unknown)
            {
                continue;
            }

            _events.Enqueue(firedEvent);
        }
    }
}
