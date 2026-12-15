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

public sealed class KeyRefs
{
    public readonly List<KeyDefinition> KeyDefs = [];
    public readonly List<KeyDefinition> MouseKeyDefs = [];

    public KeyRefs()
    {
        InitKeyDefs();
    }

    public int GetKeyboardInputCount()
    {
        return KeyDefs.Count;
    }

    public int GetMouseInputCount()
    {
        return MouseKeyDefs.Count;
    }

    public void InitKeyDefs()
    {
        KeyDefs.Clear();
        MouseKeyDefs.Clear();

        foreach (string keyName in KnownKeyboardTokens)
        {
            if (!ConsoleKeyMapper.TryMapToken(keyName, out ConsoleKey key))
            {
                continue;
            }

            KeyDefs.Add(new KeyDefinition
            {
                Index = KeyDefs.Count,
                IoType = InputIoType.Keyboard,
                KeyName = keyName,
                Key = key
            });
        }

        AddMouse("MOUSE_RIGHT");
        AddMouse("MOUSE_LEFT");
        AddMouse("MOUSE_UP");
        AddMouse("MOUSE_DOWN");
        AddMouse("MOUSE_BUTTON1");
        AddMouse("MOUSE_BUTTON2");
        AddMouse("MOUSE_BUTTON3");
    }

    public int GetKeyDefCode(string keyName, InputIoType ioType)
    {
        KeyDefinition? definition = FindByName(keyName, ioType);
        return definition is null ? -1 : (int)definition.Key;
    }

    public int GetKeyDefIndex(string keyName, InputIoType ioType)
    {
        KeyDefinition? definition = FindByName(keyName, ioType);
        return definition?.Index ?? -1;
    }

    public int GetKeyDefIndex(ConsoleKey key, InputIoType ioType)
    {
        KeyDefinition? definition = FindByKey(key, ioType);
        return definition?.Index ?? -1;
    }

    public string GetKeyDefNameFromIndex(int index, InputIoType ioType)
    {
        List<KeyDefinition> source = ioType == InputIoType.Mouse ? MouseKeyDefs : KeyDefs;
        return index >= 0 && index < source.Count ? source[index].KeyName : string.Empty;
    }

    public string GetKeyDefNameFromKeycode(ConsoleKey key, InputIoType ioType)
    {
        KeyDefinition? definition = FindByKey(key, ioType);
        return definition?.KeyName ?? string.Empty;
    }

    private KeyDefinition? FindByName(string keyName, InputIoType ioType)
    {
        List<KeyDefinition> source = ioType == InputIoType.Mouse ? MouseKeyDefs : KeyDefs;
        return source.FirstOrDefault(definition => string.Equals(definition.KeyName, keyName, StringComparison.OrdinalIgnoreCase));
    }

    private KeyDefinition? FindByKey(ConsoleKey key, InputIoType ioType)
    {
        List<KeyDefinition> source = ioType == InputIoType.Mouse ? MouseKeyDefs : KeyDefs;
        return source.FirstOrDefault(definition => definition.Key == key);
    }

    private void AddMouse(string name)
    {
        MouseKeyDefs.Add(new KeyDefinition
        {
            Index = MouseKeyDefs.Count,
            IoType = InputIoType.Mouse,
            KeyName = name,
            Key = default
        });
    }

    private static readonly string[] KnownKeyboardTokens =
    [
        "KEY_0", "KEY_1", "KEY_2", "KEY_3", "KEY_4", "KEY_5", "KEY_6", "KEY_7", "KEY_8", "KEY_9",
        "KEY_A", "KEY_B", "KEY_C", "KEY_D", "KEY_E", "KEY_F", "KEY_G", "KEY_H", "KEY_I", "KEY_J", "KEY_K", "KEY_L", "KEY_M",
        "KEY_N", "KEY_O", "KEY_P", "KEY_Q", "KEY_R", "KEY_S", "KEY_T", "KEY_U", "KEY_V", "KEY_W", "KEY_X", "KEY_Y", "KEY_Z",
        "KEY_MINUS", "KEY_EQUALS", "KEY_SLASH", "KEY_COMMA",
        "KEY_ESC", "KEY_ENTER", "KEY_BACKSPACE", "KEY_TAB", "KEY_SPACE",
        "KEY_F1", "KEY_F2", "KEY_F3", "KEY_F4", "KEY_F5", "KEY_F6", "KEY_F7", "KEY_F8", "KEY_F9", "KEY_F10", "KEY_F11", "KEY_F12",
        "KEY_0_PAD", "KEY_1_PAD", "KEY_2_PAD", "KEY_3_PAD", "KEY_4_PAD", "KEY_5_PAD", "KEY_6_PAD", "KEY_7_PAD", "KEY_8_PAD", "KEY_9_PAD",
        "KEY_MINUS_PAD", "KEY_PLUS_PAD", "KEY_SLASH_PAD", "KEY_ASTERISK",
        "KEY_INSERT", "KEY_PAGEUP", "KEY_PAGEDOWN", "KEY_UP", "KEY_DOWN", "KEY_LEFT", "KEY_RIGHT"
    ];
}
