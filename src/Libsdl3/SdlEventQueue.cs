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
using System.Diagnostics;
using SDL3;

namespace Khameleon.Sdl;

public sealed class SdlEventQueue
{
    // Key repeats are timed with a high-resolution clock. Environment.TickCount64 moves in ~15.6 ms steps on
    // Windows, so a "125 ms" repeat could arrive ~110 ms after the last one -- before the 125 ms game-list
    // scroll it should follow had finished -- and the frontend dropped it, skipping a list step.
    private static readonly long s_clockOrigin = Stopwatch.GetTimestamp();

    private static long NowMilliseconds()
        => (long)Stopwatch.GetElapsedTime(s_clockOrigin).TotalMilliseconds;

    private readonly ConcurrentQueue<SdlEvent> _events = new();
    private readonly SdlMouseState _mouseState = new();
    private readonly Dictionary<SdlKeycode, long> _pressedKeys = [];
    private volatile bool _hasInputFocus = true;
    private int _mouseSourceWidth;
    private int _mouseSourceHeight;
    private int _mouseLogicalWidth;
    private int _mouseLogicalHeight;

    public SdlMouseState MouseState => _mouseState;
    public bool HasInputFocus => _hasInputFocus;
    public int KeyRepeatDelayMilliseconds { get; set; } = 125;

    public void ConfigureLogicalMouseCoordinates(int sourceWidth, int sourceHeight, int logicalWidth, int logicalHeight)
    {
        _mouseSourceWidth = Math.Max(0, sourceWidth);
        _mouseSourceHeight = Math.Max(0, sourceHeight);
        _mouseLogicalWidth = Math.Max(0, logicalWidth);
        _mouseLogicalHeight = Math.Max(0, logicalHeight);
    }

    public void PumpFromSdl()
    {
        long now = NowMilliseconds();
        while (SDL.PollEvent(out SDL.Event nativeEvent))
        {
            SDL.EventType eventType = (SDL.EventType)nativeEvent.Type;
            switch (eventType)
            {
                case SDL.EventType.Quit:
                case SDL.EventType.WindowCloseRequested:
                    PushQuit();
                    break;

                case SDL.EventType.KeyDown:
                    if (Sdl3KeycodeMapper.TryMap(nativeEvent.Key.Key, out SdlKeycode keyDown))
                    {
                        if (!_pressedKeys.ContainsKey(keyDown))
                        {
                            _pressedKeys[keyDown] = now + Math.Max(0, KeyRepeatDelayMilliseconds);
                            PushKeyDown(keyDown);
                        }
                    }
                    break;

                case SDL.EventType.KeyUp:
                    if (Sdl3KeycodeMapper.TryMap(nativeEvent.Key.Key, out SdlKeycode keyUp))
                    {
                        _pressedKeys.Remove(keyUp);
                        PushKeyUp(keyUp);
                    }
                    break;

                case SDL.EventType.WindowFocusLost:
                case SDL.EventType.WindowHidden:
                case SDL.EventType.WindowMinimized:
                    _hasInputFocus = false;
                    ReleasePressedKeys();
                    break;

                case SDL.EventType.WindowFocusGained:
                case SDL.EventType.WindowShown:
                case SDL.EventType.WindowRestored:
                    _hasInputFocus = true;
                    break;

                case SDL.EventType.MouseMotion:
                    PushMouseMove((int)Math.Round(nativeEvent.Motion.X), (int)Math.Round(nativeEvent.Motion.Y));
                    break;

                case SDL.EventType.MouseButtonDown:
                    PushMouseButtonDown(
                        (int)Math.Round(nativeEvent.Button.X),
                        (int)Math.Round(nativeEvent.Button.Y),
                        nativeEvent.Button.Button);
                    break;

                case SDL.EventType.MouseButtonUp:
                    PushMouseButtonUp(
                        (int)Math.Round(nativeEvent.Button.X),
                        (int)Math.Round(nativeEvent.Button.Y),
                        nativeEvent.Button.Button);
                    break;
            }
        }

        EnqueueKeyRepeats(now);
    }

    public void PushKeyDown(SdlKeycode keycode, bool isRepeat = false)
        => _events.Enqueue(new SdlEvent(SdlEventType.KeyDown, keycode, IsRepeat: isRepeat));

    public void PushKeyUp(SdlKeycode keycode)
        => _events.Enqueue(new SdlEvent(SdlEventType.KeyUp, keycode));

    public void PushQuit()
        => _events.Enqueue(new SdlEvent(SdlEventType.Quit));

    public void PushMouseMove(int x, int y)
    {
        (int logicalX, int logicalY) = MapMouseCoordinates(x, y);
        _mouseState.Update(logicalX, logicalY);
        _events.Enqueue(new SdlEvent(SdlEventType.MouseMove, MouseX: logicalX, MouseY: logicalY));
    }

    public void PushMouseButtonDown(int x, int y, int button)
    {
        (int logicalX, int logicalY) = MapMouseCoordinates(x, y);
        _mouseState.Update(logicalX, logicalY);
        _events.Enqueue(new SdlEvent(SdlEventType.MouseButtonDown, MouseX: logicalX, MouseY: logicalY, MouseButton: button));
    }

    public void PushMouseButtonUp(int x, int y, int button)
    {
        (int logicalX, int logicalY) = MapMouseCoordinates(x, y);
        _mouseState.Update(logicalX, logicalY);
        _events.Enqueue(new SdlEvent(SdlEventType.MouseButtonUp, MouseX: logicalX, MouseY: logicalY, MouseButton: button));
    }

    public bool TryDequeue(out SdlEvent sdlEvent)
        => _events.TryDequeue(out sdlEvent);

    private (int X, int Y) MapMouseCoordinates(int x, int y)
    {
        int sourceWidth = _mouseSourceWidth;
        int sourceHeight = _mouseSourceHeight;
        int logicalWidth = _mouseLogicalWidth;
        int logicalHeight = _mouseLogicalHeight;
        if (sourceWidth <= 0 ||
            sourceHeight <= 0 ||
            logicalWidth <= 0 ||
            logicalHeight <= 0 ||
            (sourceWidth == logicalWidth && sourceHeight == logicalHeight))
        {
            return (x, y);
        }

        int logicalX = (int)Math.Round(x * (logicalWidth / (double)sourceWidth), MidpointRounding.AwayFromZero);
        int logicalY = (int)Math.Round(y * (logicalHeight / (double)sourceHeight), MidpointRounding.AwayFromZero);
        return (logicalX, logicalY);
    }

    private void ReleasePressedKeys()
    {
        if (_pressedKeys.Count == 0)
        {
            return;
        }

        foreach (SdlKeycode pressedKey in _pressedKeys.Keys)
        {
            _events.Enqueue(new SdlEvent(SdlEventType.KeyUp, pressedKey));
        }

        _pressedKeys.Clear();
    }

    private void EnqueueKeyRepeats(long now)
    {
        if (!_hasInputFocus || _pressedKeys.Count == 0)
        {
            return;
        }

        int repeatDelay = Math.Max(0, KeyRepeatDelayMilliseconds);
        SdlKeycode[] keys = [.. _pressedKeys.Keys];
        foreach (SdlKeycode key in keys)
        {
            if (!_pressedKeys.TryGetValue(key, out long nextRepeatTicks) || now < nextRepeatTicks)
            {
                continue;
            }

            PushKeyDown(key, isRepeat: true);
            _pressedKeys[key] = now + repeatDelay;
        }
    }
}
