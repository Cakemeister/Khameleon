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

public static class GameDisplayText
{
    public static string GetGameText(GameEntry? gameEntry)
    {
        return gameEntry?.Description
            ?? gameEntry?.GameName
            ?? string.Empty;
    }

    public static string GetEmulatorText(GameEntry? emulatorEntry, string? currentEmulator)
    {
        return emulatorEntry?.Description
            ?? emulatorEntry?.GameName
            ?? currentEmulator
            ?? string.Empty;
    }

    public static string GetCategoryText(GameEntry? categoryEntry, string? currentCategory)
    {
        return categoryEntry?.Description
            ?? categoryEntry?.GameName
            ?? currentCategory
            ?? string.Empty;
    }

    public static string GetControlsText(GameEntry? gameEntry)
    {
        if (gameEntry is null || gameEntry.Controls.Count == 0)
        {
            return string.Empty;
        }

        return string.Join(", ", gameEntry.Controls);
    }
}
