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

using System.Diagnostics;
using Khameleon.Common.Diagnostics;

namespace Khameleon.Common.Runtime.Interfaces;

public interface IProcessLauncher
{
    bool Launch(string executablePath, string workingDirectory, string arguments, bool waitForExit, IKhameleonLogger logger);

    // Starts a program and returns at once with its process, so the caller can watch it and close it (the OS screen
    // saver). Null when it did not start, or when this launcher does not start programs.
    Process? StartWatched(string executablePath, string arguments, IKhameleonLogger logger);
}
