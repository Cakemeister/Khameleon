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
namespace Khameleon.Sdl;

public static class SdlKeycodeMapper
{
    public static bool TryToConsoleKey(SdlKeycode keycode, out ConsoleKey consoleKey)
    {
        consoleKey = keycode switch
        {
            SdlKeycode.Key0 => ConsoleKey.D0,
            SdlKeycode.Key1 => ConsoleKey.D1,
            SdlKeycode.Key2 => ConsoleKey.D2,
            SdlKeycode.Key3 => ConsoleKey.D3,
            SdlKeycode.Key4 => ConsoleKey.D4,
            SdlKeycode.Key5 => ConsoleKey.D5,
            SdlKeycode.Key6 => ConsoleKey.D6,
            SdlKeycode.Key7 => ConsoleKey.D7,
            SdlKeycode.Key8 => ConsoleKey.D8,
            SdlKeycode.Key9 => ConsoleKey.D9,
            SdlKeycode.A => ConsoleKey.A,
            SdlKeycode.B => ConsoleKey.B,
            SdlKeycode.C => ConsoleKey.C,
            SdlKeycode.D => ConsoleKey.D,
            SdlKeycode.E => ConsoleKey.E,
            SdlKeycode.F => ConsoleKey.F,
            SdlKeycode.G => ConsoleKey.G,
            SdlKeycode.H => ConsoleKey.H,
            SdlKeycode.I => ConsoleKey.I,
            SdlKeycode.J => ConsoleKey.J,
            SdlKeycode.K => ConsoleKey.K,
            SdlKeycode.L => ConsoleKey.L,
            SdlKeycode.M => ConsoleKey.M,
            SdlKeycode.N => ConsoleKey.N,
            SdlKeycode.O => ConsoleKey.O,
            SdlKeycode.P => ConsoleKey.P,
            SdlKeycode.Q => ConsoleKey.Q,
            SdlKeycode.R => ConsoleKey.R,
            SdlKeycode.S => ConsoleKey.S,
            SdlKeycode.T => ConsoleKey.T,
            SdlKeycode.U => ConsoleKey.U,
            SdlKeycode.V => ConsoleKey.V,
            SdlKeycode.W => ConsoleKey.W,
            SdlKeycode.X => ConsoleKey.X,
            SdlKeycode.Y => ConsoleKey.Y,
            SdlKeycode.Z => ConsoleKey.Z,
            SdlKeycode.F1 => ConsoleKey.F1,
            SdlKeycode.F2 => ConsoleKey.F2,
            SdlKeycode.F3 => ConsoleKey.F3,
            SdlKeycode.F4 => ConsoleKey.F4,
            SdlKeycode.F5 => ConsoleKey.F5,
            SdlKeycode.F6 => ConsoleKey.F6,
            SdlKeycode.F7 => ConsoleKey.F7,
            SdlKeycode.F8 => ConsoleKey.F8,
            SdlKeycode.F9 => ConsoleKey.F9,
            SdlKeycode.F10 => ConsoleKey.F10,
            SdlKeycode.F11 => ConsoleKey.F11,
            SdlKeycode.F12 => ConsoleKey.F12,
            SdlKeycode.Escape => ConsoleKey.Escape,
            SdlKeycode.Return or SdlKeycode.KeypadEnter => ConsoleKey.Enter,
            SdlKeycode.Backspace => ConsoleKey.Backspace,
            SdlKeycode.Tab => ConsoleKey.Tab,
            SdlKeycode.Space => ConsoleKey.Spacebar,
            SdlKeycode.Slash => ConsoleKey.Oem2,
            SdlKeycode.Comma => ConsoleKey.OemComma,
            SdlKeycode.Minus => ConsoleKey.OemMinus,
            SdlKeycode.Equals => ConsoleKey.OemPlus,
            SdlKeycode.KeypadDivide => ConsoleKey.Divide,
            SdlKeycode.KeypadPlus => ConsoleKey.Add,
            SdlKeycode.KeypadMinus => ConsoleKey.Subtract,
            SdlKeycode.Up => ConsoleKey.UpArrow,
            SdlKeycode.Down => ConsoleKey.DownArrow,
            SdlKeycode.Left => ConsoleKey.LeftArrow,
            SdlKeycode.Right => ConsoleKey.RightArrow,
            SdlKeycode.PageUp => ConsoleKey.PageUp,
            SdlKeycode.PageDown => ConsoleKey.PageDown,
            SdlKeycode.Home => ConsoleKey.Home,
            SdlKeycode.End => ConsoleKey.End,
            SdlKeycode.Insert => ConsoleKey.Insert,
            SdlKeycode.Delete => ConsoleKey.Delete,
            _ => default
        };

        return consoleKey != default || keycode == SdlKeycode.Key0;
    }
}
