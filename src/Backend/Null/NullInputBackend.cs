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
using Khameleon.Common.Runtime;
using Khameleon.Common.Runtime.Interfaces;
using Khameleon.LibCore.Configuration;
using Khameleon.LibCore.Input;

namespace Khameleon.Backend.Null;

public sealed class NullInputBackend : IInputBackend
{
    private bool _polled;

    public string BackendName => "NullInput";

    public bool ExitRequested
    {
        get; private set;
    }

    public void Configure(Params libcoreParams, KhameleonPaths paths, IKhameleonLogger logger)
    {
    }

    public void Poll(IKhameleonLogger logger)
    {
        if (_polled)
        {
            return;
        }

        logger.Info("Input backend placeholder polled once");
        _polled = true;
    }

    public bool TryDequeueEvent(out FiredInputEvent firedEvent)
    {
        firedEvent = new FiredInputEvent();
        return false;
    }
}
