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

namespace Khameleon.LibCore.IO;

// Paths written in data files (.emu, .kfg, .kat, skins) are shared between Windows, Linux and macOS, so they may
// use placeholders for the parts that differ between machines:
//
//   {emulators}  the folder holding the user's emulators, set once per machine (Konfig > Advanced, or
//                EmulatorsFolder in config/local.kfg); e.g. {emulators}/mame/roms
//   {data}       Khameleon's data folder (the one holding config/ and skins/)
//   {home} or ~  the user's home folder
//   %NAME%       an environment variable
//
// Either '\' or '/' may separate folders; a relative path is relative to the data folder.
public static class ConfiguredPath
{
    public const string EmulatorsToken = "{emulators}";
    public const string DataToken = "{data}";
    public const string HomeToken = "{home}";

    // The machine's emulators folder, as configured (it may itself use {home}, ~ or %NAME%). Set from the loaded
    // Params by each program at startup and whenever Konfig changes it.
    public static string EmulatorsFolder { get; set; } = string.Empty;

    // Replaces the placeholders only, leaving separators and everything else alone: for command-line arguments,
    // where '/' may start an option. {emulators} stays as is when no emulators folder is configured.
    public static string ExpandPlaceholders(string? value, string appRoot)
    {
        string text = value ?? string.Empty;
        if (text.IndexOf('{') < 0 && !text.StartsWith('~'))
        {
            return text;
        }

        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        text = text.Replace(DataToken, TrimTrailingSeparators(appRoot), StringComparison.OrdinalIgnoreCase);
        text = text.Replace(HomeToken, home, StringComparison.OrdinalIgnoreCase);
        if (text == "~" || text.StartsWith("~/", StringComparison.Ordinal) || text.StartsWith("~\\", StringComparison.Ordinal))
        {
            text = home + text[1..];
        }

        if (text.Contains(EmulatorsToken, StringComparison.OrdinalIgnoreCase))
        {
            string emulators = ExpandEmulatorsFolder(appRoot);
            if (emulators.Length > 0)
            {
                text = text.Replace(EmulatorsToken, emulators, StringComparison.OrdinalIgnoreCase);
            }
        }

        return text;
    }

    // Expands placeholders and environment variables and converts separators to this platform's. The result is
    // still relative when the value was; see MakeAbsolute.
    public static string ExpandPath(string? value, string appRoot)
    {
        string text = ExpandPlaceholders((value ?? string.Empty).Trim(), appRoot);
        text = Environment.ExpandEnvironmentVariables(text);
        return CaseInsensitivePath.NormalizeSeparators(text);
    }

    // ExpandPath, then made absolute against the data folder. Returns empty for an empty value.
    public static string MakeAbsolute(string? value, string appRoot)
    {
        string expanded = ExpandPath(value, appRoot);
        if (expanded.Length == 0)
        {
            return string.Empty;
        }

        return Path.IsPathRooted(expanded)
            ? Path.GetFullPath(expanded)
            : Path.GetFullPath(Path.Combine(appRoot, expanded));
    }

    // True while the value still needs the emulators folder, which is not configured on this machine.
    public static bool HasUnresolvedEmulatorsFolder(string? expandedValue)
        => (expandedValue ?? string.Empty).Contains(EmulatorsToken, StringComparison.OrdinalIgnoreCase);

    // A Windows drive path such as C:\emulators\mame, which cannot exist on Linux or macOS.
    public static bool IsForeignDrivePath(string? value)
    {
        if (OperatingSystem.IsWindows())
        {
            return false;
        }

        string text = (value ?? string.Empty).Trim();
        return text.Length >= 2 && char.IsAsciiLetter(text[0]) && text[1] == ':';
    }

    // Says why a configured folder or file cannot be used on this computer. A value may list several paths
    // separated by ';'; the first one with a problem is described. Blank values have no problem.
    public static ConfiguredPathProblem CheckPath(string? value, string appRoot, ConfiguredPathTarget target, out string message)
    {
        message = string.Empty;
        foreach (string part in (value ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string expanded = ExpandPath(part, appRoot);
            if (HasUnresolvedEmulatorsFolder(expanded))
            {
                message = $"{part} uses {EmulatorsToken}, but no Emulators Folder is set on this computer (Advanced Configuration).";
                return ConfiguredPathProblem.UnresolvedEmulatorsFolder;
            }

            if (IsForeignDrivePath(expanded))
            {
                message = $"{part} is a Windows drive path, which cannot exist on this computer. Use a relative path or {EmulatorsToken}/...";
                return ConfiguredPathProblem.ForeignDrivePath;
            }

            string absolute = MakeAbsolute(expanded, appRoot);
            bool exists = target switch
            {
                ConfiguredPathTarget.Folder => CaseInsensitivePath.TryResolveDirectory(absolute, out _),
                ConfiguredPathTarget.File => CaseInsensitivePath.TryResolveFile(absolute, out _),
                _ => CaseInsensitivePath.TryResolveDirectory(absolute, out _) || CaseInsensitivePath.TryResolveFile(absolute, out _)
            };
            if (!exists)
            {
                message = $"Not found on this computer: {absolute}";
                return ConfiguredPathProblem.NotFound;
            }
        }

        return ConfiguredPathProblem.None;
    }

    // The value to store for a folder or file picked on this computer: relative to the data folder when inside
    // it, {emulators}/... when inside the emulators folder, otherwise the full path. '/' separates folders, which
    // every platform reads.
    public static string ToPortable(string absolutePath, string appRoot)
    {
        string selected = Path.GetFullPath(absolutePath);
        string? best = null;
        int bestRootLength = -1;

        void Consider(string root, string prefix)
        {
            if (root.Length == 0 || root.Length <= bestRootLength)
            {
                return;
            }

            string relative = Path.GetRelativePath(root, selected);
            if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                return;
            }

            relative = relative == "." ? string.Empty : relative.Replace('\\', '/');
            best = prefix.Length == 0
                ? (relative.Length == 0 ? "." : relative)
                : (relative.Length == 0 ? prefix : prefix + "/" + relative);
            bestRootLength = root.Length;
        }

        Consider(TrimTrailingSeparators(Path.GetFullPath(appRoot)), string.Empty);
        Consider(ExpandEmulatorsFolder(appRoot), EmulatorsToken);
        return best ?? selected;
    }

    private static string ExpandEmulatorsFolder(string appRoot)
    {
        string folder = (EmulatorsFolder ?? string.Empty).Trim();
        if (folder.Length == 0 || folder.Contains(EmulatorsToken, StringComparison.OrdinalIgnoreCase))
        {
            return string.Empty;
        }

        string expanded = ExpandPath(folder, appRoot);
        string absolute = Path.IsPathRooted(expanded)
            ? Path.GetFullPath(expanded)
            : Path.GetFullPath(Path.Combine(appRoot, expanded));
        return TrimTrailingSeparators(CaseInsensitivePath.TryResolveDirectory(absolute, out string existing) ? existing : absolute);
    }

    private static string TrimTrailingSeparators(string path)
    {
        // Keep a root such as "/" or "C:\" whole.
        string trimmed = path.TrimEnd('\\', '/');
        return trimmed.Length == 0 || trimmed.EndsWith(':') ? path : trimmed;
    }
}

public enum ConfiguredPathTarget
{
    Folder,
    File,
    FolderOrFile
}

public enum ConfiguredPathProblem
{
    None,
    // Cannot work on this computer until the setting is changed.
    UnresolvedEmulatorsFolder,
    ForeignDrivePath,
    // Could work, but nothing is there yet.
    NotFound
}
