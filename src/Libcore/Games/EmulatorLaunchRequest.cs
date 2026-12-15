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
namespace Khameleon.LibCore.Games;

public sealed class EmulatorLaunchRequest
{
    public static EmulatorLaunchRequest Empty = new(string.Empty, string.Empty, string.Empty, true);
    public EmulatorLaunchRequest(string executablePath, string workingDirectory, string arguments, bool waitForExit)
    {
        ExecutablePath = executablePath;
        WorkingDirectory = workingDirectory;
        Arguments = arguments;
        WaitForExit = waitForExit;
    }

    public string ExecutablePath;
    public string WorkingDirectory;
    public string Arguments;
    public bool WaitForExit;
    // Milliseconds after the launch at which Khameleon exits; null to keep running (see LaunchCommand.ExitDelay).
    public int? ExitDelay;
}

