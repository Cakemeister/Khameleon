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
using Libcore.Primitives;

namespace Khameleon.LibCore.IO;

public static partial class StringUtil
{
    // A list of short names typed into one text box, such as file extensions: "png;jpg", "obj,3ds,w3d",
    // "avi | mpg" and "png jpg" all work. Any character other than a letter, digit, '.', '_' or '-' separates
    // entries, so whichever separator the user types is accepted. Empty entries are dropped.
    public static List<string> SplitList(string? text)
        => ListSeparator().Split(text ?? string.Empty).Where(static item => item.Length > 0).ToList();

    [GeneratedRegex(@"[^\p{L}\p{N}._-]+")]
    private static partial Regex ListSeparator();

    public static KHString ToUpper(KHString value) => new(value.ToUpper().ToString());

    public static bool HasExtension(string filename) => Path.HasExtension(filename);

    public static string RemoveExtension(string fileName)
        => HasExtension(fileName) ? Path.Combine(Path.GetDirectoryName(fileName) ?? string.Empty, Path.GetFileNameWithoutExtension(fileName)).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) : fileName;

    public static string GetExtension(string sourceFile)
        => Path.GetExtension(sourceFile).TrimStart('.');

    public static string GetFilePath(string fileName)
        => Path.GetDirectoryName(fileName) switch
        {
            null or "" => ".",
            string value => value
        };

    public static string GetFileName(string fileName) => Path.GetFileName(fileName);

    public static string GetFileBase(string fileName)
        => Path.Combine(Path.GetDirectoryName(fileName) ?? string.Empty, Path.GetFileNameWithoutExtension(fileName)).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    public static string GetFileTitle(string fileName) => Path.GetFileNameWithoutExtension(fileName);

    public static string RelativeFile(string fullPath, string rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath))
        {
            return fullPath;
        }

        return Path.GetRelativePath(rootPath, fullPath);
    }

    public static void MakeUpper(ref string value) => value = value.ToUpperInvariant();

    public static void MakeLower(ref string value) => value = value.ToLowerInvariant();

    public static void TrimLeft(ref string value, string charsToRemove = " ")
        => value = value.TrimStart(charsToRemove.ToCharArray());

    public static void TrimRight(ref string value, string charsToRemove = " ")
        => value = value.TrimEnd(charsToRemove.ToCharArray());

    public static void ReplaceLeading(ref string value, string charsToReplace, char replacement)
    {
        int index = 0;
        while (index < value.Length && charsToReplace.Contains(value[index]))
        {
            index++;
        }

        if (index > 0)
        {
            value = new string(replacement, index) + value[index..];
        }
    }

    public static void ReplaceAll(ref string value, string oldValue, string newValue)
        => value = value.Replace(oldValue, newValue, StringComparison.Ordinal);

    public static string Left(string value, int length)
        => length <= 0 ? string.Empty : value[..Math.Min(length, value.Length)];

    public static string Mid(string value, int index)
        => index < 0 || index >= value.Length ? string.Empty : value[index..];

    public static string Mid(string value, int index, int length)
        => index < 0 || index >= value.Length || length <= 0 ? string.Empty : value.Substring(index, Math.Min(length, value.Length - index));

    public static string Right(string value, int length)
        => length <= 0 ? string.Empty : value[Math.Max(0, value.Length - length)..];

    public static bool NoCaseEqual(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    public static bool NoCaseLess(string a, string b) => string.Compare(a, b, StringComparison.OrdinalIgnoreCase) < 0;

    public static bool NoCaseGreater(string a, string b) => string.Compare(a, b, StringComparison.OrdinalIgnoreCase) > 0;

    public static int NoCaseCompare(string a, string b) => string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
}
