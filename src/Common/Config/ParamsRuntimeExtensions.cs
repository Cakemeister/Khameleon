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

using Khameleon.Common.Misc;
using Khameleon.LibCore.Configuration;

namespace Khameleon.Common.Config;

public static class ParamsRuntimeExtensions
{
    public static ApplicationState GetRuntimeAppState(this Params libcoreParams)
        => libcoreParams.AppState;

    public static void SetRuntimeAppState(this Params libcoreParams, ApplicationState appState)
    {
        libcoreParams.AppState = appState;
    }

    public static DisplayResolution GetMainResolution(this Params libcoreParams)
        => new(libcoreParams.MainScreenXRes, libcoreParams.MainScreenYRes);

    public static void ApplyResolution(this Params libcoreParams, DisplayResolution resolution)
    {
        libcoreParams.MainScreenXRes = resolution.Width;
        libcoreParams.MainScreenYRes = resolution.Height;
    }
}
