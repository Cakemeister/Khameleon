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

namespace Khameleon.Common.Diagnostics;

public interface IKhameleonLogger : IDisposable
{
    // Applies the configured Log level: 0 discards everything (including messages held since startup),
    // any positive level writes them. Until this is called, messages are held in memory.
    void SetLevel(int level);
    void Info(string message);
    void Warn(string message);
    void Error(string message);
    void LogException(string message);

    // Writes a fatal error whatever the Log level, including 0, so a failed run always leaves a record.
    void Fatal(string message);
}
