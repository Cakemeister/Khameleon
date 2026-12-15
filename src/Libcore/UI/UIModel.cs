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
using Khameleon.LibCore.IO;

namespace Khameleon.LibCore.UI;

public static class UIModel
{
    public static readonly string[] KnownExtensions =
    [
        ".obj",
        ".3ds",
        ".w3d"
    ];

    public static IEnumerable<string> EnumerateExtensionOrder(
        string extensionOrder,
        IEnumerable<string> configuredExtensions)
    {
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        foreach (string extension in ParseExtensionOrder(extensionOrder))
        {
            if (KnownExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase) &&
                seen.Add(extension))
            {
                yield return extension;
            }
        }

        foreach (string extension in configuredExtensions)
        {
            string normalized = NormalizeExtension(extension);
            if (string.IsNullOrWhiteSpace(normalized))
            {
                continue;
            }

            if (KnownExtensions.Contains(normalized, StringComparer.OrdinalIgnoreCase) &&
                seen.Add(normalized))
            {
                yield return normalized;
            }
        }

        foreach (string extension in KnownExtensions)
        {
            if (seen.Add(extension))
            {
                yield return extension;
            }
        }
    }

    public static IReadOnlyList<string> ResolveLibraryExtensions(IEnumerable<string> configuredExtensions)
        => EnumerateExtensionOrder(string.Empty, configuredExtensions).ToArray();

    public static string NormalizeExtension(string extension)
    {
        string normalized = (extension ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return string.Empty;
        }

        return normalized.StartsWith(".", StringComparison.Ordinal)
            ? normalized
            : "." + normalized;
    }

    private static IEnumerable<string> ParseExtensionOrder(string extensionOrder)
    {
        if (string.IsNullOrWhiteSpace(extensionOrder))
        {
            yield break;
        }

        foreach (string token in StringUtil.SplitList(extensionOrder))
        {
            string normalized = NormalizeExtension(token);
            if (!string.IsNullOrWhiteSpace(normalized))
            {
                yield return normalized;
            }
        }
    }
}
