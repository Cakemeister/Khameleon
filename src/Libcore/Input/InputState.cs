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
namespace Khameleon.LibCore.Input;

public sealed class InputState
{
    private readonly Dictionary<InputStateKey, bool> _keyState = [];
    private readonly Dictionary<InputStateKey, bool> _oldKeyState = [];

    public long LastInputTimeTicks;
    public void ResetInput(IEnumerable<KeyDefinition> keyDefinitions)
    {
        _keyState.Clear();
        _oldKeyState.Clear();

        foreach (KeyDefinition keyDefinition in keyDefinitions)
        {
            InputStateKey key = new(keyDefinition.IoType, keyDefinition.Index);
            _keyState[key] = false;
            _oldKeyState[key] = false;
        }

        LastInputTimeTicks = 0L;
    }

    public void RefreshInput()
    {
        foreach (KeyValuePair<InputStateKey, bool> pair in _keyState)
        {
            _oldKeyState[pair.Key] = pair.Value;
        }
    }

    public void SetKeyState(int index, bool pressed)
        => SetKeyState(InputIoType.Keyboard, index, pressed);

    public void SetKeyState(InputIoType ioType, int index, bool pressed)
    {
        InputStateKey key = new(ioType, index);
        _keyState[key] = pressed;

        if (_oldKeyState.TryGetValue(key, out bool oldState) && oldState != pressed)
        {
            LastInputTimeTicks = Khameleon.LibCore.Animation.AnimationClock.Milliseconds;
        }
    }

    public void RecordInputActivity(long now)
    {
        LastInputTimeTicks = now;
    }

    public bool Check(InputIoType ioType, int index)
    {
        return _keyState.TryGetValue(new InputStateKey(ioType, index), out bool pressed)
            && pressed;
    }

    private readonly record struct InputStateKey(InputIoType IoType, int Index);
}

