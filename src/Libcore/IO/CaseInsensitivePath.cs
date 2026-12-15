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

using System.Collections.Concurrent;

namespace Khameleon.LibCore.IO;

// Resolves file and directory paths the way Windows does -- ignoring letter case, and accepting '\' as a
// separator -- on case-sensitive file systems (Linux, and macOS volumes formatted case-sensitive).
//
// Skins, lists, .emu files and model folders were authored on Windows, so they are full of names whose
// case doesn't match the file on disk (zookeep.W3D requested as zookeep.w3d, MAME.png as mame.png) and of
// backslash-separated relative paths (images\khameleon\fish.svg). On Windows both just work; elsewhere the
// exact-name lookup fails and the asset silently disappears. Every lookup tries the exact path first, so
// on Windows (and whenever the case already matches) this costs one existence check. Only a miss walks the
// path segment by segment, matching each name case-insensitively against a cached directory listing that
// is refreshed whenever the directory's write time changes.
public static class CaseInsensitivePath
{
    private static readonly bool CaseSensitiveHost = !OperatingSystem.IsWindows();
    private static readonly ConcurrentDictionary<string, DirectoryListing> Listings = new(StringComparer.Ordinal);

    private sealed record DirectoryListing(DateTime WriteTimeUtc, Dictionary<string, string> NamesByFoldedName);

    // Converts Windows-style separators for the current platform. On Windows '\' already is the separator;
    // elsewhere it is a legal file-name character, so a skin's "images\logos\mame.png" must be rewritten.
    public static string NormalizeSeparators(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return path ?? string.Empty;
        }

        return Path.DirectorySeparatorChar == '\\'
            ? path.Replace('/', '\\')
            : path.Replace('\\', '/');
    }

    public static bool TryResolveFile(string? path, out string resolvedPath)
        => TryResolve(path, expectDirectory: false, out resolvedPath);

    public static bool TryResolveDirectory(string? path, out string resolvedPath)
        => TryResolve(path, expectDirectory: true, out resolvedPath);

    public static bool FileExists(string? path) => TryResolveFile(path, out _);

    public static bool DirectoryExists(string? path) => TryResolveDirectory(path, out _);

    // The on-disk spelling of an existing file, or the separator-normalized input when nothing matches.
    public static string ResolveFileOrOriginal(string path)
        => TryResolveFile(path, out string resolved) ? resolved : NormalizeSeparators(path);

    // Options for Directory.EnumerateFiles and friends when given a search pattern. On Linux and macOS .NET
    // matches patterns case-sensitively, so "*.lst" would skip GAMES.LST; this matches the way Windows does.
    // Nothing is skipped for its attributes, as with the SearchOption overloads these replace (dot files are
    // "hidden" on Unix).
    public static EnumerationOptions PatternOptions(SearchOption searchOption = SearchOption.TopDirectoryOnly)
        => new EnumerationOptions
        {
            MatchCasing = MatchCasing.CaseInsensitive,
            RecurseSubdirectories = searchOption == SearchOption.AllDirectories,
            AttributesToSkip = 0
        };

    private static bool TryResolve(string? path, bool expectDirectory, out string resolvedPath)
    {
        resolvedPath = string.Empty;
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(NormalizeSeparators(path.Trim()));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }

        if (expectDirectory ? Directory.Exists(fullPath) : File.Exists(fullPath))
        {
            resolvedPath = fullPath;
            return true;
        }

        if (!CaseSensitiveHost)
        {
            return false;
        }

        string? root = Path.GetPathRoot(fullPath);
        if (string.IsNullOrEmpty(root))
        {
            return false;
        }

        string[] segments = fullPath[root.Length..].Split(
            Path.DirectorySeparatorChar,
            StringSplitOptions.RemoveEmptyEntries);
        string current = root;
        for (int index = 0; index < segments.Length; index++)
        {
            bool isLast = index == segments.Length - 1;
            string exact = Path.Combine(current, segments[index]);
            bool exactExists = isLast
                ? (expectDirectory ? Directory.Exists(exact) : File.Exists(exact))
                : Directory.Exists(exact);
            if (exactExists)
            {
                current = exact;
                continue;
            }

            if (!TryFindEntry(current, segments[index], out string matchedName))
            {
                return false;
            }

            current = Path.Combine(current, matchedName);
        }

        bool found = expectDirectory ? Directory.Exists(current) : File.Exists(current);
        if (found)
        {
            resolvedPath = current;
        }

        return found;
    }

    private static bool TryFindEntry(string directory, string name, out string matchedName)
    {
        matchedName = string.Empty;
        DateTime writeTime;
        try
        {
            writeTime = Directory.GetLastWriteTimeUtc(directory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        if (!Listings.TryGetValue(directory, out DirectoryListing? listing) || listing.WriteTimeUtc != writeTime)
        {
            Dictionary<string, string> names = new(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (string entry in Directory.EnumerateFileSystemEntries(directory))
                {
                    string entryName = Path.GetFileName(entry);
                    // Two names differing only in case can coexist on these file systems; the first one
                    // enumerated wins, and stays the choice until the directory changes.
                    names.TryAdd(entryName, entryName);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return false;
            }

            listing = new DirectoryListing(writeTime, names);
            Listings[directory] = listing;
        }

        return listing.NamesByFoldedName.TryGetValue(name, out matchedName!);
    }
}
