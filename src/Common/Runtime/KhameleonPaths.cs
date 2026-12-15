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

namespace Khameleon.Common.Runtime;

public sealed record KhameleonPaths(
    string AppRoot,
    string ConfigDirectory,
    string ConfigFile,
    string EventsFile,
    string PositionFile,
    string LogFile)
{
    public static KhameleonPaths FromWorkingDirectory(string appRoot, string appName)
    {
        string configDirectory = Path.Combine(appRoot, "config");
        return new KhameleonPaths(
            appRoot,
            configDirectory,
            Path.Combine(configDirectory, $"{appName.ToLowerInvariant()}.kfg"),
            Path.Combine(configDirectory, $"{appName.ToLowerInvariant()}.evt"),
            Path.Combine(configDirectory, $"{appName.ToLowerInvariant()}.nfo"),
            Path.Combine(appRoot, $"{appName.ToLowerInvariant()}.log"));
    }
}
