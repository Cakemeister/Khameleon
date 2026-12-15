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

public sealed class DirManager
{
    private readonly Dictionary<string, HashSet<string>> _directoryEntries = new(StringComparer.OrdinalIgnoreCase);

    public string AppPath = string.Empty;
    public void SetAppPath(string directory)
    {
        AppPath = string.IsNullOrWhiteSpace(directory)
            ? string.Empty
            : Path.GetFullPath(directory);
    }

    public string GetAppPath() => AppPath;

    // Finds the folder that holds Khameleon's data (config/ and skins/). The working directory is tried
    // first so a launch from the repository root or a configured shortcut keeps working; after that the
    // executable's own folder and its parents are searched, which covers a double-click on the exe, a
    // macOS .app bundle (data in Contents/Resources) and a Linux desktop launcher, none of which set the
    // working directory to the data folder. Returns null when no candidate holds the data.
    public static string? LocateAppRoot()
    {
        if (IsAppRoot(Directory.GetCurrentDirectory()))
        {
            return Path.GetFullPath(Directory.GetCurrentDirectory());
        }

        DirectoryInfo? current = new DirectoryInfo(Path.GetFullPath(AppContext.BaseDirectory));
        while (current is not null)
        {
            if (IsAppRoot(current.FullName))
            {
                return current.FullName;
            }

            string bundleResources = Path.Combine(current.FullName, "Resources");
            if (string.Equals(current.Name, "Contents", StringComparison.Ordinal) && IsAppRoot(bundleResources))
            {
                return bundleResources;
            }

            current = current.Parent;
        }

        return null;
    }

    public static bool IsAppRoot(string directory)
    {
        return Directory.Exists(Path.Combine(directory, "config"))
            && Directory.Exists(Path.Combine(directory, "skins"));
    }

    public void RestoreCwd()
    {
        if (!string.IsNullOrWhiteSpace(AppPath) && Directory.Exists(AppPath))
        {
            Directory.SetCurrentDirectory(AppPath);
        }
    }

    public bool FileExists(string fileName)
    {
        string resolvedPath = ResolvePath(fileName);
        string? directory = Path.GetDirectoryName(resolvedPath);
        string leafName = Path.GetFileName(resolvedPath);
        if (string.IsNullOrWhiteSpace(directory) || string.IsNullOrWhiteSpace(leafName) || !Directory.Exists(directory))
        {
            return false;
        }

        HashSet<string> files = GetDirectoryCache(directory);
        return files.Contains(leafName);
    }

    public IReadOnlyList<string> GetDirStringList(string directory)
    {
        string resolvedDirectory = ResolvePath(directory);
        if (!Directory.Exists(resolvedDirectory))
        {
            return [];
        }

        return Directory
            .EnumerateFileSystemEntries(resolvedDirectory)
            .Select(Path.GetFileName)
            .Where(static name => !string.IsNullOrWhiteSpace(name))
            .Cast<string>()
            .ToList();
    }

    public void InvalidateDirectory(string directory)
    {
        _directoryEntries.Remove(NormalizeDirectory(directory));
    }

    public void ClearCache() => _directoryEntries.Clear();

    private HashSet<string> GetDirectoryCache(string directory)
    {
        string normalizedDirectory = NormalizeDirectory(directory);
        if (_directoryEntries.TryGetValue(normalizedDirectory, out HashSet<string>? cached))
        {
            return cached;
        }

        HashSet<string> files = new HashSet<string>(
            Directory.EnumerateFileSystemEntries(normalizedDirectory)
                .Select(Path.GetFileName)
                .Where(static name => !string.IsNullOrWhiteSpace(name))
                .Cast<string>(),
            StringComparer.OrdinalIgnoreCase);

        _directoryEntries[normalizedDirectory] = files;
        return files;
    }

    private string ResolvePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.IsNullOrWhiteSpace(AppPath) ? Directory.GetCurrentDirectory() : AppPath;
        }

        return Path.IsPathRooted(path) || string.IsNullOrWhiteSpace(AppPath)
            ? Path.GetFullPath(path)
            : Path.GetFullPath(Path.Combine(AppPath, path));
    }

    private string NormalizeDirectory(string directory) => Path.GetFullPath(directory);
}

