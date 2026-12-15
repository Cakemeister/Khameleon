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
using Khameleon.LibCore.Serialization;

namespace Khameleon.Common.Config;

public static class FrontendPositionStore
{
    public static FrontendPosition Load(string filePath, IKhameleonLogger logger)
    {
        if (!File.Exists(filePath))
        {
            logger.Warn($"No frontend position file found at {filePath}");
            return new FrontendPosition(null, null);
        }

        XMLFile xml = new XMLFile();
        if (!xml.Load(filePath) || !xml.FindElem("Current"))
        {
            logger.Warn($"Unable to parse frontend position file at {filePath}");
            return new FrontendPosition(null, null);
        }

        xml.IntoElem();
        xml.LoadXMLString("CurrentEmulatorFilename", out string? emulatorFilename);
        xml.LoadXMLString("CurrentCategoryFilename", out string? categoryFilename);
        xml.OutOfElem();
        return new FrontendPosition(NullIfWhiteSpace(emulatorFilename), NullIfWhiteSpace(categoryFilename));
    }

    public static void Save(string filePath, FrontendPosition position, IKhameleonLogger logger)
    {
        XMLFile xml = new XMLFile();
        xml.AddElem("Current");
        xml.IntoElem();
        xml.SaveXMLString("CurrentEmulatorFilename", position.EmulatorFilename ?? string.Empty);
        xml.SaveXMLString("CurrentCategoryFilename", position.CategoryFilename ?? string.Empty);
        xml.OutOfElem();
        xml.Save(filePath);
        logger.Info($"Saved frontend position to {filePath}");
    }

    private static string? NullIfWhiteSpace(string value)
        => string.IsNullOrWhiteSpace(value) ? null : value;
}
