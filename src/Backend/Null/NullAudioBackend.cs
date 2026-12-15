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

using Khameleon.Common.Diagnostics;
using Khameleon.Common.Runtime.Interfaces;
using Khameleon.LibCore.Configuration;

namespace Khameleon.Backend.Null;

public sealed class NullAudioBackend : IAudioBackend
{
    public string BackendName => "NullAudio";

    public void Startup(Params libcoreParams, IKhameleonLogger logger)
        => logger.Info("Audio backend placeholder started");

    public void Update(IKhameleonLogger logger)
    {
    }

    public void Pause(IKhameleonLogger logger)
        => logger.Info("Audio backend placeholder paused");

    public void Resume(IKhameleonLogger logger)
        => logger.Info("Audio backend placeholder resumed");

    public void Shutdown(IKhameleonLogger logger)
        => logger.Info("Audio backend placeholder stopped");
}
