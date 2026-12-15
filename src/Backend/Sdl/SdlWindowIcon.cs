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

using System.Runtime.InteropServices;
using SDL3;

namespace Khameleon.Backend.Sdl;

// Sets a window's title-bar and taskbar icon from the Khameleon icon embedded in Backend.dll. SDL_image
// decodes the .ico directly. On macOS the Dock shows this icon too while the app runs unbundled; a .app
// bundle's own icon takes over once one is packaged.
internal static class SdlWindowIcon
{
    private const string ResourceName = "Khameleon.AppIcon.ico";

    public static void Apply(IntPtr window, Action<string>? logWarn)
    {
        if (window == IntPtr.Zero)
        {
            return;
        }

        byte[]? iconBytes = ReadIconBytes();
        if (iconBytes is null || iconBytes.Length == 0)
        {
            logWarn?.Invoke($"Window icon resource '{ResourceName}' is missing.");
            return;
        }

        GCHandle pinned = GCHandle.Alloc(iconBytes, GCHandleType.Pinned);
        try
        {
            IntPtr stream = SDL.IOFromConstMem(pinned.AddrOfPinnedObject(), (UIntPtr)iconBytes.Length);
            if (stream == IntPtr.Zero)
            {
                logWarn?.Invoke($"Unable to open the window icon: {SDL.GetError()}");
                return;
            }

            IntPtr surface = Image.LoadIO(stream, true);
            if (surface == IntPtr.Zero)
            {
                logWarn?.Invoke($"Unable to decode the window icon: {SDL.GetError()}");
                return;
            }

            if (!SDL.SetWindowIcon(window, surface))
            {
                logWarn?.Invoke($"Unable to set the window icon: {SDL.GetError()}");
            }

            SDL.DestroySurface(surface);
        }
        finally
        {
            pinned.Free();
        }
    }

    private static byte[]? ReadIconBytes()
    {
        using Stream? stream = typeof(SdlWindowIcon).Assembly.GetManifestResourceStream(ResourceName);
        if (stream is null)
        {
            return null;
        }

        using MemoryStream buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
