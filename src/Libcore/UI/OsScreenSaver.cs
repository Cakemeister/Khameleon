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

using Khameleon.LibCore.IO;

namespace Khameleon.LibCore.UI;

// The operating system screen saver Khameleon runs when Use OS Screen Saver is on and the screen saver timeout
// (ScreenSaverDelay) passes, in place of the skin's ScreenSaver screen. Windows only: the Screen Saver File is a
// Windows .scr program, run with /s to show it full screen. It closes itself when a key is pressed or the mouse
// moves, the way Windows runs it; Khameleon also closes it if input reaches Khameleon first.
//
// Known limitation: with several monitors, it may not appear on Khameleon's monitor. /s has no way to name a
// monitor, so each .scr decides for itself (the primary monitor, all of them, or wherever the mouse is). Running it
// in preview mode (/p <window>) inside a window on Khameleon's monitor would fix that, but was left out.
public static class OsScreenSaver
{
    public const string ShowArguments = "/s";

    // The .scr file to run. A bare file name (Mystify.scr) is looked for in the data folder, then in the Windows
    // system folder, where Windows keeps its own screen savers. False, with the reason, when none can run.
    public static bool TryResolve(string? screenSaverFile, string appRoot, out string path, out string problem)
    {
        path = string.Empty;
        if (!OperatingSystem.IsWindows())
        {
            problem = "OS screen savers (.scr files) run only on Windows.";
            return false;
        }

        string configured = (screenSaverFile ?? string.Empty).Trim();
        if (configured.Length == 0)
        {
            problem = "no Screen Saver File is set.";
            return false;
        }

        if (!string.Equals(Path.GetExtension(configured), ".scr", StringComparison.OrdinalIgnoreCase))
        {
            problem = $"the Screen Saver File '{configured}' is not a .scr file.";
            return false;
        }

        string candidate = ConfiguredPath.MakeAbsolute(configured, appRoot);
        if (File.Exists(candidate))
        {
            path = candidate;
            problem = string.Empty;
            return true;
        }

        if (Path.GetFileName(configured) == configured)
        {
            string systemCandidate = Path.Combine(Environment.SystemDirectory, configured);
            if (File.Exists(systemCandidate))
            {
                path = systemCandidate;
                problem = string.Empty;
                return true;
            }
        }

        problem = $"the Screen Saver File '{configured}' was not found.";
        return false;
    }
}
