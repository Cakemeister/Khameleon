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

namespace Khameleon.Ffmpeg;

public static class MovieFrameSourceDiagnostics
{
    public static int DebugLevel
    {
        get; set;
    }

    public static Action<string>? LogInfo
    {
        get; set;
    }
    public static Action<string>? LogWarning
    {
        get; set;
    }

    public static void Info(string message)
    {
        if (DebugLevel > 0)
        {
            LogInfo?.Invoke(message);
        }
    }

    public static void Warn(string message)
    {
        LogWarning?.Invoke(message);
    }
}
