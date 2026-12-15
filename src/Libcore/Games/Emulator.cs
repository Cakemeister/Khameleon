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
using Khameleon.LibCore.IO;

namespace Khameleon.LibCore.Games;

public sealed class Emulator
{
    public const int CurrentVersion = 3;

    public string CategoryFilename = string.Empty;
    public string EmulatorFilename = "emulator.emu";
    public string EmulatorDisplayName = "Emulator";
    public string EmulatorLogoFile = string.Empty;
    public string EmulatorDemoFile = string.Empty;
    public string RomExtension = string.Empty;
    public string PreferredSkinScreen = string.Empty;
    public List<string> RomPaths = [];
    public List<LaunchCommand> LaunchCommands = [];
    public string SnapPath = Path.Combine("images", "snaps");
    public string MoviePath = "movies";
    public string MovieOverlayPath = string.Empty;
    public string TitlePath = Path.Combine("images", "titles");
    public string MarqueePath = Path.Combine("images", "marquees");
    public string CabinetPath = Path.Combine("images", "cabinets");
    public string FlyerPath = Path.Combine("images", "flyers");
    public string ControlPanelPath = Path.Combine("images", "cpanels");
    public string BezelPath = Path.Combine("images", "bezels");
    public string BoxArtPath = Path.Combine("images", "boxarts");
    public string CoverPath = string.Empty;
    public string ControlPath = Path.Combine("images", "controls");
    public string WheelPath = string.Empty;
    public string Other1Path = string.Empty;
    public string Other2Path = string.Empty;
    public string Other3Path = string.Empty;
    public string Other4Path = string.Empty;
    public string ParticlePath = string.Empty;
    public string KymaeraSkinFilename = string.Empty;
    public bool Load(string filename, bool loadSkinAndGameList = true)
    {
        string emulatorPath = ResolveEmulatorPath(filename);
        if (!CaseInsensitivePath.TryResolveFile(emulatorPath, out emulatorPath))
        {
            return false;
        }

        XDocument document = XDocument.Load(emulatorPath, LoadOptions.PreserveWhitespace);
        XElement? root = document.Root;
        if (root is null || !string.Equals(root.Name.LocalName, "Emulator", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string fallbackFilename = Path.GetFileName(emulatorPath);
        CategoryFilename = ReadString(root, ["CategoryFilename"], CategoryFilename);
        EmulatorFilename = ReadString(root, ["EmulatorFilename"], fallbackFilename);
        EmulatorDisplayName = ReadString(root, ["EmulatorDisplayName"], EmulatorDisplayName);
        EmulatorLogoFile = ReadString(root, ["EmulatorLogoFile"], EmulatorLogoFile);
        RomExtension = ReadString(root, ["RomExtension", "RomExtensions"], RomExtension);

        SnapPath = ReadString(root, ["SnapPath", "SnapsPath"], SnapPath);
        MoviePath = ReadString(root, ["MoviePath", "MoviesPath"], MoviePath);
        MovieOverlayPath = ReadString(root, ["MovieOverlayPath"], MovieOverlayPath);
        TitlePath = ReadString(root, ["TitlePath", "TitlesPath"], TitlePath);
        MarqueePath = ReadString(root, ["MarqueePath", "MarqueesPath"], MarqueePath);
        CabinetPath = ReadString(root, ["CabinetPath", "CabinetsPath"], CabinetPath);
        FlyerPath = ReadString(root, ["FlyerPath", "FlyersPath"], FlyerPath);
        ControlPanelPath = ReadString(root, ["ControlPanelPath", "ControlPanelsPath"], ControlPanelPath);
        BezelPath = ReadString(root, ["BezelPath", "BezelsPath"], BezelPath);
        BoxArtPath = ReadString(root, ["BoxArtPath", "BoxArtsPath"], BoxArtPath);
        CoverPath = ReadString(root, ["CoverPath", "CoversPath"], CoverPath);
        ControlPath = ReadString(root, ["ControlPath", "ControlsPath"], ControlPath);
        Other1Path = ReadString(root, ["Other1Path"], Other1Path);
        Other2Path = ReadString(root, ["Other2Path"], Other2Path);
        Other3Path = ReadString(root, ["Other3Path"], Other3Path);
        Other4Path = ReadString(root, ["Other4Path"], Other4Path);
        WheelPath = ReadString(root, ["WheelPath"], WheelPath);
        ParticlePath = ReadString(root, ["ParticlePath"], ParticlePath);

        RomPaths.Clear();
        XElement? romPathsElement = root.Element("RomPaths");
        if (romPathsElement is not null)
        {
            foreach (XElement romPathElement in romPathsElement.Elements("RomPath"))
            {
                string romPath = romPathElement.Value.Trim();
                if (!string.IsNullOrWhiteSpace(romPath))
                {
                    RomPaths.Add(romPath);
                }
            }
        }

        if (RomPaths.Count == 0)
        {
            XElement? legacyRomPathElement = root.Element("RomPath");
            if (legacyRomPathElement is not null)
            {
                AddLegacyRomPaths(legacyRomPathElement.Value);
            }

            string legacyRomPathAttribute = ReadString(root, ["RomPath", "RomPaths"], string.Empty);
            if (!string.IsNullOrWhiteSpace(legacyRomPathAttribute))
            {
                AddLegacyRomPaths(legacyRomPathAttribute);
            }
        }

        LaunchCommands.Clear();
        XElement? launchCommandsElement = root.Element("LaunchCommands");
        if (launchCommandsElement is not null)
        {
            foreach (XElement commandElement in launchCommandsElement.Elements("Command"))
            {
                LaunchCommands.Add(LaunchCommand.FromXmlElement(commandElement));
            }
        }

        string legacyExeName = ReadString(root, ["ExeName"], string.Empty);
        string legacyExePath = ReadString(root, ["ExePath"], string.Empty);
        ApplyLegacyCommandCompatibility(legacyExeName, legacyExePath);

        _ = loadSkinAndGameList;
        return true;
    }

    public bool Save(string filename)
    {
        string emulatorPath = ResolveEmulatorPath(filename);
        string fileNameOnly = Path.GetFileName(emulatorPath);
        string? directory = Path.GetDirectoryName(emulatorPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        EmulatorFilename = fileNameOnly;

        XDocument document = ToXDocument(fileNameOnly);
        document.Save(emulatorPath);
        return true;
    }

    public XDocument ToXDocument(string? fileNameOverride = null)
    {
        string fileName = string.IsNullOrWhiteSpace(fileNameOverride)
            ? EmulatorFilename
            : Path.GetFileName(fileNameOverride);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = "emulator.emu";
        }

        XElement root = new(
            "Emulator",
            new XElement("Version", CurrentVersion),
            new XElement("CategoryFilename", CategoryFilename),
            new XElement("EmulatorFilename", fileName),
            new XElement("EmulatorDisplayName", EmulatorDisplayName),
            new XElement("EmulatorLogoFile", EmulatorLogoFile),
            new XElement("RomExtension", RomExtension),
            new XElement("RomPaths", RomPaths.Where(static path => !string.IsNullOrWhiteSpace(path)).Select(static path => new XElement("RomPath", path))),
            new XElement("SnapPath", SnapPath),
            new XElement("MoviePath", MoviePath),
            new XElement("MovieOverlayPath", MovieOverlayPath),
            new XElement("TitlePath", TitlePath),
            new XElement("MarqueePath", MarqueePath),
            new XElement("CabinetPath", CabinetPath),
            new XElement("FlyerPath", FlyerPath),
            new XElement("ControlPanelPath", ControlPanelPath),
            new XElement("BezelPath", BezelPath),
            new XElement("BoxArtPath", BoxArtPath),
            new XElement("CoverPath", CoverPath),
            new XElement("ControlPath", ControlPath),
            new XElement("Other1Path", Other1Path),
            new XElement("Other2Path", Other2Path),
            new XElement("Other3Path", Other3Path),
            new XElement("Other4Path", Other4Path),
            new XElement("WheelPath", WheelPath),
            new XElement("ParticlePath", ParticlePath),
            new XElement("LaunchCommands", LaunchCommands.Select(static command => command.ToXmlElement())));

        return new XDocument(root);
    }

    public string ToXmlString(string? fileNameOverride = null)
    {
        return ToXDocument(fileNameOverride).ToString();
    }

    public static bool TryLoadFromContent(string content, string fallbackFileName, out Emulator emulator, out string error)
    {
        emulator = new Emulator();
        error = string.Empty;
        string fileName = string.IsNullOrWhiteSpace(fallbackFileName)
            ? "emulator.emu"
            : Path.GetFileName(fallbackFileName);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = "emulator.emu";
        }

        if (!fileName.EndsWith(".emu", StringComparison.OrdinalIgnoreCase))
        {
            fileName += ".emu";
        }

        string tempDirectory = Path.Combine(Path.GetTempPath(), "KhameleonKonfig");
        string tempPath = Path.Combine(tempDirectory, Guid.NewGuid().ToString("N") + ".emu");
        try
        {
            Directory.CreateDirectory(tempDirectory);
            File.WriteAllText(tempPath, content);
            if (!emulator.Load(tempPath, loadSkinAndGameList: false))
            {
                error = "Source is not a valid emulator file.";
                return false;
            }

            string tempFileName = Path.GetFileName(tempPath);
            if (string.IsNullOrWhiteSpace(emulator.EmulatorFilename)
                || string.Equals(emulator.EmulatorFilename, tempFileName, StringComparison.OrdinalIgnoreCase))
            {
                emulator.EmulatorFilename = fileName;
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch
            {
                // Temporary source files are best-effort cleanup only.
            }
        }
    }

    public string ExpandRomPath()
    {
        return string.Join(";", RomPaths.Where(static path => !string.IsNullOrWhiteSpace(path)));
    }

    private static string ResolveEmulatorPath(string filename)
    {
        string normalized = filename.Trim();
        if (!normalized.EndsWith(".emu", StringComparison.OrdinalIgnoreCase))
        {
            normalized += ".emu";
        }

        if (Path.IsPathRooted(normalized))
        {
            return normalized;
        }

        if (CaseInsensitivePath.TryResolveFile(normalized, out string resolvednormalized))
        {
            return resolvednormalized;
        }

        return Path.Combine("emulators", normalized);
    }

    private static string ReadString(XElement parent, IReadOnlyList<string> names, string fallback)
    {
        foreach (string name in names)
        {
            string? value = parent.Element(name)?.Value.Trim();
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return fallback;
    }

    private void ApplyLegacyCommandCompatibility(string legacyExeName, string legacyExePath)
    {
        if (LaunchCommands.Count == 0 && (!string.IsNullOrWhiteSpace(legacyExeName) || !string.IsNullOrWhiteSpace(legacyExePath)))
        {
            LaunchCommand launchCommand = new();
            if (!string.IsNullOrWhiteSpace(legacyExeName))
            {
                launchCommand.AppPart = new LaunchPart
                {
                    PartType = LaunchPartType.ExeName,
                    PartData = legacyExeName.Trim()
                };
            }

            if (!string.IsNullOrWhiteSpace(legacyExePath))
            {
                launchCommand.DirPart = new LaunchPart
                {
                    PartType = LaunchPartType.ExePath,
                    PartData = legacyExePath.Trim()
                };
            }

            launchCommand.ClearParmParts();
            launchCommand.AddParmPart(
                new LaunchPart
                {
                    PartType = LaunchPartType.RomName,
                    PartData = string.Empty
                });
            LaunchCommands.Add(launchCommand);
        }

        foreach (LaunchCommand launchCommand in LaunchCommands)
        {
            if (string.IsNullOrWhiteSpace(launchCommand.AppPart.PartData) && !string.IsNullOrWhiteSpace(legacyExeName))
            {
                launchCommand.AppPart.PartType = LaunchPartType.ExeName;
                launchCommand.AppPart.PartData = legacyExeName.Trim();
            }

            if (string.IsNullOrWhiteSpace(launchCommand.DirPart.PartData) && !string.IsNullOrWhiteSpace(legacyExePath))
            {
                launchCommand.DirPart.PartType = LaunchPartType.ExePath;
                launchCommand.DirPart.PartData = legacyExePath.Trim();
            }
        }
    }

    private void AddLegacyRomPaths(string rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return;
        }

        string[] parts = rawValue.Split(
            [';', '|', '\r', '\n'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (string part in parts)
        {
            if (string.IsNullOrWhiteSpace(part))
            {
                continue;
            }

            bool alreadyExists = RomPaths.Any(existing => string.Equals(existing, part, StringComparison.OrdinalIgnoreCase));
            if (!alreadyExists)
            {
                RomPaths.Add(part);
            }
        }
    }
}

