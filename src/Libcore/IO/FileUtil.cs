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
using Khameleon.LibCore.Games;

namespace Khameleon.LibCore.IO;

public static class FileUtil
{
    public static string ToUpper(string value) => value.ToUpperInvariant();

    public static string FixPath(string pathName)
    {
        if (string.IsNullOrWhiteSpace(pathName))
        {
            return string.Empty;
        }

        return pathName.EndsWith(Path.DirectorySeparatorChar) || pathName.EndsWith(Path.AltDirectorySeparatorChar)
            ? pathName
            : pathName + Path.DirectorySeparatorChar;
    }

    public static void FileCopy(string sourceFileName, string destinationFileName, bool overwrite = true)
        => File.Copy(sourceFileName, destinationFileName, overwrite);

    public static long GetFileLength(string fileName)
        => new FileInfo(fileName).Length;

    public static bool FileExists(string fileName)
        => CaseInsensitivePath.FileExists(fileName);

    public static string FileDateTime(string fileName)
        => File.GetLastWriteTime(fileName).ToString("R");

    public static string ChangeExtension(string path, string newExtension)
        => Path.ChangeExtension(path, newExtension.StartsWith('.') ? newExtension : "." + newExtension) ?? path;

    public static bool MatchString(string left, string right)
        => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    public static string RelativePath(string path, string basePath)
        => string.IsNullOrWhiteSpace(basePath) ? path : Path.GetRelativePath(basePath, path);

    public static string RelativeFile(string fullPath, string basePath)
        => RelativePath(fullPath, basePath);

    public static void ExistOrDie(string fileName, string message)
    {
        if (!FileExists(fileName))
        {
            throw new FileNotFoundException(message, fileName);
        }
    }

    public static IReadOnlyList<string> GetDirListing(string directory)
        => Directory.Exists(directory)
            ? Directory.EnumerateFileSystemEntries(directory)
                .Select(Path.GetFileName)
                .Where(static value => !string.IsNullOrWhiteSpace(value))
                .Cast<string>()
                .ToList()
            : [];

    public static void UserMessage(string message, bool fatal = true)
    {
        if (fatal)
        {
            throw new InvalidOperationException(message);
        }
    }

    public static bool TryFindRomFile(
        string gameName,
        IEnumerable<string> romDirectories,
        IEnumerable<string> extensions,
        out string foundPath,
        out string foundExtension)
    {
        foundPath = string.Empty;
        foundExtension = string.Empty;

        foreach (string directory in romDirectories)
        {
            foreach (string extension in extensions)
            {
                string normalizedExtension = extension.TrimStart('.');
                string candidate = Path.Combine(directory, $"{gameName}.{normalizedExtension}");
                if (!CaseInsensitivePath.TryResolveFile(candidate, out string resolvedCandidate))
                {
                    continue;
                }

                foundPath = resolvedCandidate;
                foundExtension = normalizedExtension;
                return true;
            }
        }

        return false;
    }

    public static bool TryFindRomFile(
        GameEntry gameEntry,
        IEnumerable<string> romDirectories,
        IEnumerable<string> extensions,
        out string foundPath,
        out string foundExtension)
        => TryFindRomFile(gameEntry.GameName, romDirectories, extensions, out foundPath, out foundExtension);
}
