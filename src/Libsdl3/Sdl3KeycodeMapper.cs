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
using SDL3;

namespace Khameleon.Sdl;

internal static class Sdl3KeycodeMapper
{
    public static bool TryMap(SDL.Keycode keycode, out SdlKeycode sdlKeycode)
    {
        sdlKeycode = keycode switch
        {
            SDL.Keycode.Alpha0 => SdlKeycode.Key0,
            SDL.Keycode.Alpha1 => SdlKeycode.Key1,
            SDL.Keycode.Alpha2 => SdlKeycode.Key2,
            SDL.Keycode.Alpha3 => SdlKeycode.Key3,
            SDL.Keycode.Alpha4 => SdlKeycode.Key4,
            SDL.Keycode.Alpha5 => SdlKeycode.Key5,
            SDL.Keycode.Alpha6 => SdlKeycode.Key6,
            SDL.Keycode.Alpha7 => SdlKeycode.Key7,
            SDL.Keycode.Alpha8 => SdlKeycode.Key8,
            SDL.Keycode.Alpha9 => SdlKeycode.Key9,
            SDL.Keycode.A => SdlKeycode.A,
            SDL.Keycode.B => SdlKeycode.B,
            SDL.Keycode.C => SdlKeycode.C,
            SDL.Keycode.D => SdlKeycode.D,
            SDL.Keycode.E => SdlKeycode.E,
            SDL.Keycode.F => SdlKeycode.F,
            SDL.Keycode.G => SdlKeycode.G,
            SDL.Keycode.H => SdlKeycode.H,
            SDL.Keycode.I => SdlKeycode.I,
            SDL.Keycode.J => SdlKeycode.J,
            SDL.Keycode.K => SdlKeycode.K,
            SDL.Keycode.L => SdlKeycode.L,
            SDL.Keycode.M => SdlKeycode.M,
            SDL.Keycode.N => SdlKeycode.N,
            SDL.Keycode.O => SdlKeycode.O,
            SDL.Keycode.P => SdlKeycode.P,
            SDL.Keycode.Q => SdlKeycode.Q,
            SDL.Keycode.R => SdlKeycode.R,
            SDL.Keycode.S => SdlKeycode.S,
            SDL.Keycode.T => SdlKeycode.T,
            SDL.Keycode.U => SdlKeycode.U,
            SDL.Keycode.V => SdlKeycode.V,
            SDL.Keycode.W => SdlKeycode.W,
            SDL.Keycode.X => SdlKeycode.X,
            SDL.Keycode.Y => SdlKeycode.Y,
            SDL.Keycode.Z => SdlKeycode.Z,
            SDL.Keycode.Escape => SdlKeycode.Escape,
            SDL.Keycode.Return => SdlKeycode.Return,
            SDL.Keycode.Backspace => SdlKeycode.Backspace,
            SDL.Keycode.Tab => SdlKeycode.Tab,
            SDL.Keycode.Space => SdlKeycode.Space,
            SDL.Keycode.Slash or SDL.Keycode.Question => SdlKeycode.Slash,
            SDL.Keycode.Comma => SdlKeycode.Comma,
            SDL.Keycode.Minus => SdlKeycode.Minus,
            SDL.Keycode.Equals or SDL.Keycode.Plus => SdlKeycode.Equals,
            SDL.Keycode.Colon or SDL.Keycode.Semicolon => SdlKeycode.Colon,
            SDL.Keycode.LShift => SdlKeycode.LeftShift,
            SDL.Keycode.RShift => SdlKeycode.RightShift,
            SDL.Keycode.LCtrl => SdlKeycode.LeftControl,
            SDL.Keycode.RCtrl => SdlKeycode.RightControl,
            SDL.Keycode.LAlt => SdlKeycode.LeftAlt,
            SDL.Keycode.RAlt => SdlKeycode.RightAlt,
            SDL.Keycode.NumLockClear => SdlKeycode.NumLock,
            SDL.Keycode.ScrollLock => SdlKeycode.ScrollLock,
            SDL.Keycode.Capslock => SdlKeycode.CapsLock,
            SDL.Keycode.F1 => SdlKeycode.F1,
            SDL.Keycode.F2 => SdlKeycode.F2,
            SDL.Keycode.F3 => SdlKeycode.F3,
            SDL.Keycode.F4 => SdlKeycode.F4,
            SDL.Keycode.F5 => SdlKeycode.F5,
            SDL.Keycode.F6 => SdlKeycode.F6,
            SDL.Keycode.F7 => SdlKeycode.F7,
            SDL.Keycode.F8 => SdlKeycode.F8,
            SDL.Keycode.F9 => SdlKeycode.F9,
            SDL.Keycode.F10 => SdlKeycode.F10,
            SDL.Keycode.F11 => SdlKeycode.F11,
            SDL.Keycode.F12 => SdlKeycode.F12,
            SDL.Keycode.Kp0 => SdlKeycode.Keypad0,
            SDL.Keycode.Kp1 => SdlKeycode.Keypad1,
            SDL.Keycode.Kp2 => SdlKeycode.Keypad2,
            SDL.Keycode.Kp3 => SdlKeycode.Keypad3,
            SDL.Keycode.Kp4 => SdlKeycode.Keypad4,
            SDL.Keycode.Kp5 => SdlKeycode.Keypad5,
            SDL.Keycode.Kp6 => SdlKeycode.Keypad6,
            SDL.Keycode.Kp7 => SdlKeycode.Keypad7,
            SDL.Keycode.Kp8 => SdlKeycode.Keypad8,
            SDL.Keycode.Kp9 => SdlKeycode.Keypad9,
            SDL.Keycode.KpMinus => SdlKeycode.KeypadMinus,
            SDL.Keycode.KpPlus => SdlKeycode.KeypadPlus,
            SDL.Keycode.KpPeriod => SdlKeycode.KeypadPeriod,
            SDL.Keycode.KpDivide => SdlKeycode.KeypadDivide,
            SDL.Keycode.KpMultiply => SdlKeycode.KeypadMultiply,
            SDL.Keycode.KpEnter => SdlKeycode.KeypadEnter,
            SDL.Keycode.Insert => SdlKeycode.Insert,
            SDL.Keycode.Delete => SdlKeycode.Delete,
            SDL.Keycode.Home => SdlKeycode.Home,
            SDL.Keycode.End => SdlKeycode.End,
            SDL.Keycode.Pageup => SdlKeycode.PageUp,
            SDL.Keycode.Pagedown => SdlKeycode.PageDown,
            SDL.Keycode.Up => SdlKeycode.Up,
            SDL.Keycode.Down => SdlKeycode.Down,
            SDL.Keycode.Left => SdlKeycode.Left,
            SDL.Keycode.Right => SdlKeycode.Right,
            _ => SdlKeycode.Unknown
        };

        return sdlKeycode != SdlKeycode.Unknown;
    }
}
