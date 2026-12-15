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

public sealed class LaunchCommand
{
    // MAME's executable carries ".exe" only on Windows.
    // Written without ".exe" so the same .emu file works everywhere; ExecutableLocator adds it on Windows.
    public static readonly string DefaultMameExecutable = "mame";

    public string Title = "Launch Emulator";
    public bool Wait = true;
    // When set, Khameleon exits this many milliseconds after starting the program, instead of waiting for it or
    // staying in the frontend (Wait is then ignored). Null: Khameleon doesn't exit.
    public int? ExitDelay;
    public LaunchPart AppPart = new() { PartType = LaunchPartType.ExeName, PartData = DefaultMameExecutable };
    public LaunchPart DirPart = new() { PartType = LaunchPartType.ExePath, PartData = "." };
    public List<LaunchPart> ParmParts = [];
    public void ClearParmParts()
    {
        ParmParts.Clear();
    }

    public void AddParmPart(LaunchPart launchPart)
    {
        ParmParts.Add(launchPart);
    }

    public string ToTemplateString()
    {
        return string.Concat(ParmParts.Select(static part => part.ToTemplateString()));
    }

    public XElement ToXmlElement()
    {
        return new XElement(
            "Command",
            new XElement("Title", Title),
            new XElement("Wait", Wait ? "True" : "False"),
            ExitDelay is int exitDelay ? new XElement("ExitDelay", exitDelay) : null,
            AppPart.ToXmlElement("AppPart"),
            DirPart.ToXmlElement("DirPart"),
            new XElement("LaunchParts", ParmParts.Select(static part => part.ToXmlElement("Part"))));
    }

    public static LaunchCommand FromXmlElement(XElement element)
    {
        LaunchCommand launchCommand = new()
        {
            Title = element.Element("Title")?.Value.Trim() ?? "Launch Emulator",
            Wait = ParseXmlBool(element.Element("Wait")?.Value.Trim(), true),
            ExitDelay = int.TryParse(element.Element("ExitDelay")?.Value.Trim(), out int exitDelay) && exitDelay >= 0
                ? exitDelay
                : null
        };

        XElement? appPartElement = element.Element("AppPart");
        if (appPartElement is not null)
        {
            launchCommand.AppPart = LaunchPart.FromXmlElement(appPartElement);
        }

        XElement? dirPartElement = element.Element("DirPart");
        if (dirPartElement is not null)
        {
            launchCommand.DirPart = LaunchPart.FromXmlElement(dirPartElement);
        }

        XElement? launchPartsElement = element.Element("LaunchParts");
        launchCommand.ParmParts.Clear();
        if (launchPartsElement is not null)
        {
            foreach (XElement partElement in launchPartsElement.Elements("Part"))
            {
                launchCommand.ParmParts.Add(LaunchPart.FromXmlElement(partElement));
            }
        }

        return launchCommand;
    }

    private static bool ParseXmlBool(string? value, bool fallback)
    {
        if (bool.TryParse(value, out bool parsed))
        {
            return parsed;
        }

        if (string.Equals(value, "1", StringComparison.Ordinal))
        {
            return true;
        }

        if (string.Equals(value, "0", StringComparison.Ordinal))
        {
            return false;
        }

        return fallback;
    }
}

