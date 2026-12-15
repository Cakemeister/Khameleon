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

namespace Khameleon.Common.Misc;

public readonly record struct DisplayResolution(int Width, int Height)
{
    public static bool TryParse(string? text, out DisplayResolution resolution)
    {
        resolution = default;

        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string[] parts = text.Split('x', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length is not (2 or 3))
        {
            return false;
        }

        if (!int.TryParse(parts[0], out int width) ||
            !int.TryParse(parts[1], out int height))
        {
            return false;
        }

        if (parts.Length == 3 && !int.TryParse(parts[2], out _))
        {
            return false;
        }

        if (width <= 0 || height <= 0)
        {
            return false;
        }

        resolution = new DisplayResolution(width, height);
        return true;
    }

    public override string ToString() => $"{Width}x{Height}";
}
