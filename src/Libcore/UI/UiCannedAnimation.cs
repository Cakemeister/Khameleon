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
using Khameleon.LibCore.Input;

namespace Khameleon.LibCore.UI;

public sealed class UiCannedAnimation
{
    public string Animation = string.Empty;
    public string Type = string.Empty;
    public string Start = string.Empty;
    // The side a translation (normal, bounce, elastic) leaves by: the object moves from where it rests to just off
    // that side of the screen and stays there, an exit; start instead brings it in from a side. For exit animations
    // (action EXIT_FRONTEND), which the 2008 canned animations never had.
    public string End = string.Empty;
    public string Rest = string.Empty;
    public string Time = string.Empty;
    public string Delay = string.Empty;
    public string In = string.Empty;
    public string Out = string.Empty;
    public string Length = string.Empty;
    public EventCode EventCode = EventCode.Unknown;
}

