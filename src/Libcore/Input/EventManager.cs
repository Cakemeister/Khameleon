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
using Khameleon.LibCore.Animation;
using Khameleon.LibCore.Configuration;

namespace Khameleon.LibCore.Input;

public sealed class EventManager
{
    private static readonly HashSet<EventCode> NonRepeatingEvents =
    [
        EventCode.ExitFrontend,
        EventCode.Select,
        EventCode.LoadSkin,
        EventCode.StartFrontend,
        EventCode.StartTheme,
        EventCode.EndTheme
    ];

    private readonly ConcurrentQueue<FiredInputEvent> _firedEvents = new();

    public EventManager(KeyRefs keyRefs, InputState inputState)
    {
        KeyRefs = keyRefs;
        InputState = inputState;
    }

    public KeyRefs KeyRefs;
    public InputState InputState;
    public List<Event> Events = [];
    public EventCode LastEvent = EventCode.Unknown;
    public long RepeatDelayMilliseconds = 80;
    public void Init(InputEventMap map)
    {
        Events.Clear();

        foreach (InputEventDefinition definition in map.Events)
        {
            InputEventDefinition cloned = new InputEventDefinition
            {
                Action = definition.Action,
                Parameter = definition.Parameter
            };

            foreach (InputBlock block in definition.InputCodes)
            {
                InputBlock resolved = new InputBlock
                {
                    IoType = block.IoType,
                    Code = block.Code,
                    Index = block.Index >= 0 ? block.Index : KeyRefs.GetKeyDefIndex(block.Code, block.IoType)
                };
                cloned.InputCodes.Add(resolved);
            }

            foreach (InputOperator inputOperator in definition.InputOperators)
            {
                cloned.InputOperators.Add(inputOperator);
            }

            Event inputEvent = new Event
            {
                Action = cloned.Action,
                Parameter = cloned.Parameter
            };

            foreach (InputBlock block in cloned.InputCodes)
            {
                inputEvent.InputEvents.InputCodes.Add(block);
            }

            foreach (InputOperator inputOperator in cloned.InputOperators)
            {
                inputEvent.InputEvents.InputOperators.Add(inputOperator);
            }

            Events.Add(inputEvent);
        }
    }

    public int TriggerImmediateEvent(InputIoType ioType, int index)
    {
        int fired = 0;
        long now = AnimationClock.Milliseconds;

        foreach (Event inputEvent in Events)
        {
            if (!inputEvent.CheckInput(ioType, index, InputState))
            {
                continue;
            }

            Fire(inputEvent.Action, inputEvent.Parameter, now);
            fired++;
        }

        return fired;
    }

    public void CancelImmediateEvent(InputIoType ioType, int index)
    {
        LastEvent = EventCode.Unknown;

        foreach (Event inputEvent in Events)
        {
            if (inputEvent.CheckInput(ioType, index, InputState))
            {
                continue;
            }
        }
    }

    public int HandleInputEvents()
    {
        int fired = 0;
        long now = AnimationClock.Milliseconds;

        if (now <= InputState.LastInputTimeTicks + RepeatDelayMilliseconds)
        {
            return 0;
        }

        foreach (Event inputEvent in Events)
        {
            if (NonRepeatingEvents.Contains(inputEvent.Action))
            {
                continue;
            }

            if (!inputEvent.CheckInput(InputState))
            {
                continue;
            }

            Fire(inputEvent.Action, inputEvent.Parameter, now);
            fired++;
        }

        return fired;
    }

    public bool TryDequeueFiredEvent(out FiredInputEvent firedEvent)
    {
        if (_firedEvents.TryDequeue(out FiredInputEvent? dequeuedEvent))
        {
            firedEvent = dequeuedEvent;
            return true;
        }

        firedEvent = new FiredInputEvent();
        return false;
    }

    // Events that toggle a display setting (ToggleGrid, ToggleDrawFps): the setting in config is flipped for the
    // running session only. Nothing is written to the config file; saving settings is Konfig's job. Returns false
    // for any other event; statusMessage describes the new state.
    public static bool TryApplySettingToggle(EventCode eventCode, Params config, out string statusMessage)
    {
        switch (eventCode)
        {
            case EventCode.ToggleGrid:
                config.DrawGrid = config.DrawGrid == 0 ? 1 : 0;
                statusMessage = config.DrawGrid == 0 ? "Grid overlay disabled" : "Grid overlay enabled";
                return true;
            case EventCode.ToggleDrawFps:
                config.DrawFps = config.DrawFps == 0 ? 1 : 0;
                statusMessage = config.DrawFps == 0 ? "FPS overlay disabled" : "FPS overlay enabled";
                return true;
            default:
                statusMessage = string.Empty;
                return false;
        }
    }

    private void Fire(EventCode eventCode, string parameter, long now)
    {
        LastEvent = eventCode;
        InputState.RecordInputActivity(now);
        _firedEvents.Enqueue(new FiredInputEvent
        {
            EventCode = eventCode,
            Parameter = parameter
        });
    }
}

