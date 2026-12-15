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
using System.Xml.Linq;

namespace Khameleon.LibCore.Games;

public sealed class LaunchPart
{
    public LaunchPartType PartType = LaunchPartType.Unknown;
    public string PartData = string.Empty;
    public void SetPart(string part, LaunchPartType type)
    {
        PartData = part;
        PartType = type;
    }

    public string ToTemplateString()
    {
        return PartType switch
        {
            LaunchPartType.ExeName => "($EXENAME)",
            LaunchPartType.ExePath => "($EXEPATH)",
            LaunchPartType.RomName => "($ROMNAME)",
            LaunchPartType.RomPath => "($ROMPATH)",
            LaunchPartType.RomExt => "($ROMEXT)",
            LaunchPartType.Literal => $"($LITERAL)({PartData})",
            LaunchPartType.RomParms => "($ROMPARMS)",
            LaunchPartType.Space => "($SPACE)",
            _ => string.Empty
        };
    }

    public XElement ToXmlElement(string elementName)
    {
        return new XElement(
            elementName,
            new XElement("PartType", ToXmlPartType(PartType)),
            new XElement("PartData", PartData));
    }

    public static LaunchPart FromXmlElement(XElement element)
    {
        XElement sourceElement = element;
        XElement? nestedPartElement = element.Element("Part");
        if (nestedPartElement is not null)
        {
            sourceElement = nestedPartElement;
        }

        string? partTypeText = sourceElement.Element("PartType")?.Value.Trim();
        string partData = sourceElement.Element("PartData")?.Value.Trim() ?? string.Empty;

        LaunchPart launchPart = new()
        {
            PartType = ParsePartType(partTypeText),
            PartData = partData
        };

        return launchPart;
    }

    public static LaunchPartType ParsePartType(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return LaunchPartType.Unknown;
        }

        if (int.TryParse(value.Trim(), out int numericType))
        {
            return numericType switch
            {
                0 => LaunchPartType.ExeName,
                1 => LaunchPartType.RomName,
                2 => LaunchPartType.RomPath,
                3 => LaunchPartType.RomExt,
                4 => LaunchPartType.Literal,
                5 => LaunchPartType.RomParms,
                6 => LaunchPartType.Space,
                7 => LaunchPartType.ExePath,
                _ => LaunchPartType.Unknown
            };
        }

        return value.Trim().ToLowerInvariant() switch
        {
            "exename" => LaunchPartType.ExeName,
            "exepath" => LaunchPartType.ExePath,
            "romname" => LaunchPartType.RomName,
            "rompath" => LaunchPartType.RomPath,
            "romext" => LaunchPartType.RomExt,
            "literal" => LaunchPartType.Literal,
            "romparms" => LaunchPartType.RomParms,
            "space" => LaunchPartType.Space,
            _ => LaunchPartType.Unknown
        };
    }

    public static string ToXmlPartType(LaunchPartType type)
    {
        return type switch
        {
            LaunchPartType.ExeName => "ExeName",
            LaunchPartType.ExePath => "ExePath",
            LaunchPartType.RomName => "RomName",
            LaunchPartType.RomPath => "RomPath",
            LaunchPartType.RomExt => "RomExt",
            LaunchPartType.Literal => "Literal",
            LaunchPartType.RomParms => "RomParms",
            LaunchPartType.Space => "Space",
            _ => "Unknown"
        };
    }
}

