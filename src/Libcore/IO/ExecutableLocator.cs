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

using System.Text.RegularExpressions;

namespace Khameleon.LibCore.IO;

// Finds an emulator program from the folder and name an .emu file gives, the same way on every platform:
//   - the name may be written with or without ".exe": Windows adds it when missing, Linux and macOS drop it;
//   - on macOS a name or path may also be an application bundle (MAME.app), whose program inside is run;
//   - when the configured folder does not hold it (or is not set), the program is looked up by name on PATH,
//     plus /usr/games on Linux and the Applications folders on macOS, where package managers put emulators.
// File names match without regard to case, so data written on Windows works on case-sensitive file systems.
public static class ExecutableLocator
{
    public static bool TryResolve(string programValue, string folder, out string executablePath, out string error)
    {
        executablePath = string.Empty;
        error = string.Empty;
        string program = TrimQuotes(programValue);
        if (program.Length == 0)
        {
            error = "No emulator program is named.";
            return false;
        }

        // A Windows drive path on Linux/macOS, or {emulators} with no emulators folder set, cannot be used here; the
        // search by name below still runs for them.
        List<string> tried = [];
        bool programUsable = !ConfiguredPath.IsForeignDrivePath(program) && !ConfiguredPath.HasUnresolvedEmulatorsFolder(program);
        bool folderUsable = folder.Length > 0 && !ConfiguredPath.IsForeignDrivePath(folder) && !ConfiguredPath.HasUnresolvedEmulatorsFolder(folder);
        if (programUsable && Path.IsPathRooted(program))
        {
            if (TryCandidate(program, tried, out executablePath))
            {
                return true;
            }
        }
        else if (programUsable && folderUsable)
        {
            if (TryCandidate(Path.Combine(folder, program), tried, out executablePath))
            {
                return true;
            }
        }

        string name = Path.GetFileName(program.TrimEnd('\\', '/').Replace('\\', '/').Split('/')[^1]);
        foreach (string directory in EnumerateSearchDirectories())
        {
            if (TryCandidate(Path.Combine(directory, name), tried: null, out executablePath))
            {
                return true;
            }
        }

        string location = tried.Count > 0 ? $"at {string.Join(", ", tried)}, nor " : string.Empty;
        string advice = ConfiguredPath.HasUnresolvedEmulatorsFolder(program) || ConfiguredPath.HasUnresolvedEmulatorsFolder(folder)
            ? $" Set the emulators folder (Konfig > Advanced > Emulators Folder) so {ConfiguredPath.EmulatorsToken} can be resolved, or install it on PATH."
            : ConfiguredPath.IsForeignDrivePath(program) || ConfiguredPath.IsForeignDrivePath(folder)
                ? " The emulator's settings hold a Windows path; set its folder for this machine in Konfig."
                : string.Empty;
        error = $"Emulator program '{name}' was not found {location}on PATH.{advice}";
        return false;
    }

    private static bool TryCandidate(string candidate, List<string>? tried, out string executablePath)
    {
        string fullPath = Path.GetFullPath(CaseInsensitivePath.NormalizeSeparators(candidate));
        tried?.Add(fullPath);
        foreach (string variant in EnumerateNameVariants(fullPath))
        {
            if (OperatingSystem.IsMacOS() && TryResolveAppBundle(variant, out executablePath))
            {
                return true;
            }

            if (CaseInsensitivePath.TryResolveFile(variant, out executablePath))
            {
                return true;
            }
        }

        executablePath = string.Empty;
        return false;
    }

    private static IEnumerable<string> EnumerateNameVariants(string path)
    {
        yield return path;
        bool hasExe = path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
        if (OperatingSystem.IsWindows())
        {
            if (!Path.HasExtension(path))
            {
                yield return path + ".exe";
            }
        }
        else if (hasExe)
        {
            yield return path[..^4];
        }

        if (OperatingSystem.IsMacOS())
        {
            string withoutExe = hasExe ? path[..^4] : path;
            if (!withoutExe.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
            {
                yield return withoutExe + ".app";
            }
        }
    }

    private static bool TryResolveAppBundle(string path, out string executablePath)
    {
        executablePath = string.Empty;
        if (!path.EndsWith(".app", StringComparison.OrdinalIgnoreCase) ||
            !CaseInsensitivePath.TryResolveDirectory(path, out string bundle))
        {
            return false;
        }

        string macOsFolder = Path.Combine(bundle, "Contents", "MacOS");
        string? bundleExecutable = ReadBundleExecutableName(Path.Combine(bundle, "Contents", "Info.plist"));
        foreach (string? name in new[] { bundleExecutable, Path.GetFileNameWithoutExtension(bundle) })
        {
            if (!string.IsNullOrWhiteSpace(name) &&
                CaseInsensitivePath.TryResolveFile(Path.Combine(macOsFolder, name), out executablePath))
            {
                return true;
            }
        }

        if (Directory.Exists(macOsFolder))
        {
            string[] programs = Directory.GetFiles(macOsFolder);
            if (programs.Length == 1)
            {
                executablePath = programs[0];
                return true;
            }
        }

        return false;
    }

    // CFBundleExecutable from an XML Info.plist; a binary plist is not read and falls back to the bundle name.
    private static string? ReadBundleExecutableName(string infoPlistPath)
    {
        try
        {
            if (!File.Exists(infoPlistPath))
            {
                return null;
            }

            string text = File.ReadAllText(infoPlistPath);
            Match match = Regex.Match(text, @"<key>\s*CFBundleExecutable\s*</key>\s*<string>\s*([^<]+?)\s*</string>");
            return match.Success ? match.Groups[1].Value : null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static IEnumerable<string> EnumerateSearchDirectories()
    {
        HashSet<string> seen = new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        string pathValue = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        List<string> directories = pathValue
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
        if (OperatingSystem.IsLinux())
        {
            // Debian and Ubuntu install MAME and other games here, which a desktop launcher's PATH may lack.
            directories.AddRange(["/usr/games", "/usr/local/games", "/usr/local/bin", "/usr/bin"]);
        }
        else if (OperatingSystem.IsMacOS())
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            directories.AddRange(["/Applications", Path.Combine(home, "Applications"), "/opt/homebrew/bin", "/usr/local/bin"]);
        }

        foreach (string directory in directories)
        {
            string trimmed = TrimQuotes(directory);
            if (trimmed.Length > 0 && Path.IsPathRooted(trimmed) && seen.Add(trimmed))
            {
                yield return trimmed;
            }
        }
    }

    private static string TrimQuotes(string? value)
    {
        string trimmed = (value ?? string.Empty).Trim();
        if (trimmed.Length >= 2 && trimmed[0] == '"' && trimmed[^1] == '"')
        {
            trimmed = trimmed[1..^1].Trim();
        }

        return trimmed;
    }
}
