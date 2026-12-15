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

public static class ConsoleKeyMapper
{
    public static bool TryMapToken(string keyName, out ConsoleKey key)
    {
        key = keyName.ToUpperInvariant() switch
        {
            "KEY_UP" => ConsoleKey.UpArrow,
            "KEY_DOWN" => ConsoleKey.DownArrow,
            "KEY_LEFT" => ConsoleKey.LeftArrow,
            "KEY_RIGHT" => ConsoleKey.RightArrow,
            "KEY_ESC" => ConsoleKey.Escape,
            "KEY_ENTER" => ConsoleKey.Enter,
            "KEY_TAB" => ConsoleKey.Tab,
            "KEY_BACKSPACE" => ConsoleKey.Backspace,
            "KEY_SPACE" => ConsoleKey.Spacebar,
            "KEY_SLASH" => ConsoleKey.Oem2,
            "KEY_COMMA" => ConsoleKey.OemComma,
            "KEY_MINUS" => ConsoleKey.OemMinus,
            "KEY_EQUALS" => ConsoleKey.OemPlus,
            "KEY_INSERT" => ConsoleKey.Insert,
            "KEY_F1" => ConsoleKey.F1,
            "KEY_F2" => ConsoleKey.F2,
            "KEY_F3" => ConsoleKey.F3,
            "KEY_F4" => ConsoleKey.F4,
            "KEY_F5" => ConsoleKey.F5,
            "KEY_F6" => ConsoleKey.F6,
            "KEY_F7" => ConsoleKey.F7,
            "KEY_F8" => ConsoleKey.F8,
            "KEY_F9" => ConsoleKey.F9,
            "KEY_F10" => ConsoleKey.F10,
            "KEY_F11" => ConsoleKey.F11,
            "KEY_F12" => ConsoleKey.F12,
            "KEY_0_PAD" => ConsoleKey.NumPad0,
            "KEY_1_PAD" => ConsoleKey.NumPad1,
            "KEY_2_PAD" => ConsoleKey.NumPad2,
            "KEY_3_PAD" => ConsoleKey.NumPad3,
            "KEY_4_PAD" => ConsoleKey.NumPad4,
            "KEY_5_PAD" => ConsoleKey.NumPad5,
            "KEY_6_PAD" => ConsoleKey.NumPad6,
            "KEY_7_PAD" => ConsoleKey.NumPad7,
            "KEY_8_PAD" => ConsoleKey.NumPad8,
            "KEY_9_PAD" => ConsoleKey.NumPad9,
            "KEY_MINUS_PAD" => ConsoleKey.Subtract,
            "KEY_PLUS_PAD" => ConsoleKey.Add,
            "KEY_SLASH_PAD" => ConsoleKey.Divide,
            "KEY_ASTERISK" => ConsoleKey.Multiply,
            _ => TryMapAlphaNumeric(keyName, out key) ? key : default
        };

        return Enum.IsDefined(key);
    }

    private static bool TryMapAlphaNumeric(string keyName, out ConsoleKey key)
    {
        key = default;
        if (keyName.Length == 5 && keyName.StartsWith("KEY_", StringComparison.OrdinalIgnoreCase))
        {
            char ch = keyName[4];
            if (ch is >= '0' and <= '9')
            {
                key = ConsoleKey.D0 + (ch - '0');
                return true;
            }

            if (ch is >= 'A' and <= 'Z')
            {
                key = ConsoleKey.A + (ch - 'A');
                return true;
            }
        }

        return false;
    }
}
