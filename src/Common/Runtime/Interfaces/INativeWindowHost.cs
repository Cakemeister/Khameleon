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
using Khameleon.Common.Misc;
using Khameleon.LibCore.Configuration;

namespace Khameleon.Common.Runtime.Interfaces;

public interface INativeWindowHost : IDisposable
{
    string BackendName { get; }
    bool IsInteractive { get; }
    // True while Khameleon's window has the keyboard: false while a launched program is in front of it.
    bool HasInputFocus { get; }
    bool CreateWindow(Params libcoreParams, IKhameleonLogger logger);
    bool Initialize(Params libcoreParams, IKhameleonLogger logger);
    bool PumpEvents(IKhameleonLogger logger);
    void Present(FrontendSnapshot snapshot, IKhameleonLogger logger);
}
