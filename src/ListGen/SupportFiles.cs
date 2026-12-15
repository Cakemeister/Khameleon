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

using System.Xml;

namespace ListGen;

// catver.ini (progettoSNAPS / the MAME catlist project): an INI file whose [Category] section maps a
// romname to "Genre / Subgenre" (with " * Mature *" appended for adult games) and whose [VerAdded] section
// maps a romname to the MAME version that added it.
internal sealed class CatverIni
{
    public Dictionary<string, string> Categories { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> VersionsAdded { get; } = new(StringComparer.OrdinalIgnoreCase);

    public static CatverIni Load(string path)
    {
        CatverIni catver = new();
        Dictionary<string, string>? section = null;
        foreach (string rawLine in File.ReadLines(path))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith(';'))
            {
                continue;
            }

            if (line.StartsWith('['))
            {
                section = line.Equals("[Category]", StringComparison.OrdinalIgnoreCase) ? catver.Categories
                    : line.Equals("[VerAdded]", StringComparison.OrdinalIgnoreCase) ? catver.VersionsAdded
                    : null;
                continue;
            }

            int separator = line.IndexOf('=');
            if (section is not null && separator > 0)
            {
                section[line[..separator].Trim()] = line[(separator + 1)..].Trim();
            }
        }

        return catver;
    }
}

// controls.xml (the XML form of SirPoonga's controls.dat): describes the real control panel of a game,
// one <game romname=""> per entry. Only parent sets are listed; clones share their parent's controls.
internal static class ControlsDat
{
    public static HashSet<string> LoadRomNames(string path)
    {
        HashSet<string> romNames = new(StringComparer.OrdinalIgnoreCase);
        XmlReaderSettings settings = new()
        {
            DtdProcessing = DtdProcessing.Ignore,
            IgnoreComments = true,
            IgnoreWhitespace = true
        };

        using XmlReader reader = XmlReader.Create(path, settings);
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.Element && reader.Name == "game")
            {
                string? romName = reader.GetAttribute("romname");
                if (!string.IsNullOrWhiteSpace(romName))
                {
                    romNames.Add(romName.Trim());
                }
            }
        }

        return romNames;
    }
}
