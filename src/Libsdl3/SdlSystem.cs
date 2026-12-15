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

public static class SdlSystem
{
    private static SdlInitFlags _initializedFlags;

    public static SdlInitFlags InitializedFlags => _initializedFlags;

    public static void Init(SdlInitFlags flags)
    {
        SDL.Init(ToNativeFlags(flags));
        _initializedFlags |= flags;
    }

    public static void InitSubSystem(SdlInitFlags flags)
    {
        SDL.InitSubSystem(ToNativeFlags(flags));
        _initializedFlags |= flags;
    }

    public static void QuitSubSystem(SdlInitFlags flags)
    {
        SDL.QuitSubSystem(ToNativeFlags(flags));
        _initializedFlags &= ~flags;
    }

    // Shows a modal error box. SDL supports this before SDL_Init and without a window, on every desktop
    // platform; it returns false if no message box backend is available.
    public static bool ShowErrorMessage(string title, string message)
    {
        try
        {
            return SDL.ShowSimpleMessageBox(SDL.MessageBoxFlags.Error, title, message, IntPtr.Zero);
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static void Quit()
    {
        SDL.Quit();
        _initializedFlags = SdlInitFlags.None;
    }

    private static SDL.InitFlags ToNativeFlags(SdlInitFlags flags)
    {
        SDL.InitFlags nativeFlags = 0;

        if (flags.HasFlag(SdlInitFlags.Audio))
        {
            nativeFlags |= SDL.InitFlags.Audio;
        }

        if (flags.HasFlag(SdlInitFlags.Video))
        {
            nativeFlags |= SDL.InitFlags.Video;
        }

        if (flags.HasFlag(SdlInitFlags.EventThread))
        {
            nativeFlags |= SDL.InitFlags.Events;
        }

        return nativeFlags;
    }
}
