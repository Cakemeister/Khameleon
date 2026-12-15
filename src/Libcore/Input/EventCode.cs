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
namespace Khameleon.LibCore.Input;

public enum EventCode
{
    Unknown = -1,
    NextItem = 0,
    PrevItem = 1,
    NextCategory = 2,
    PrevCategory = 3,
    NextEmulator = 4,
    PrevEmulator = 5,
    NextSong = 6,
    PrevSong = 7,
    NextScreen = 8,
    PrevScreen = 9,
    Select = 10,
    ExitFrontend = 11,
    PageUp = 12,
    PageDown = 13,
    AddToFavorites = 14,
    ExitAndShutdown = 15,
    ToggleGrid = 16,
    ToggleTextBox = 17,
    ToggleDrawFps = 18,
    StartFrontend = 19,
    StartTheme = 20,
    EndTheme = 21,
    TestEvent1 = 22,
    TestEvent2 = 23,
    NextGame = 24,
    PrevGame = 25,
    Rest = 26,
    Idle = 27,
    LoadSkin = 28,
    UiClick = 29,
    UiTextInput = 30
}
