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

// The folders searched for a font a skin names but Khameleon does not ship (the renderer looks in the data folder's
// fonts/ folder before these):
//   1. the System Font Path setting, when one is set;
//   2. the operating system's own font folders:
//        Windows: %WINDIR%\Fonts, plus per-user installs in %LOCALAPPDATA%\Microsoft\Windows\Fonts.
//        macOS:   CoreText's folders: ~/Library/Fonts, /Library/Fonts, /System/Library/Fonts.
//        Linux:   fontconfig's folders: $XDG_DATA_HOME/fonts (~/.local/share/fonts), ~/.fonts and
//                 <each $XDG_DATA_DIRS entry>/fonts (/usr/local/share/fonts, /usr/share/fonts).
// Earlier folders win when two hold a font with the same name.
public static class FontDirectories
{
    public static IReadOnlyList<string> GetSearchDirectories(string? systemFontPath, string appRoot)
    {
        List<string> directories = [];
        string configured = ConfiguredPath.MakeAbsolute(systemFontPath, appRoot);
        if (configured.Length > 0)
        {
            directories.Add(configured);
        }

        directories.AddRange(GetPlatformDirectories());
        return directories
            .Distinct(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
            .ToList();
    }

    public static IReadOnlyList<string> GetPlatformDirectories()
    {
        List<string> directories = [];
        if (OperatingSystem.IsWindows())
        {
            directories.Add(Environment.GetFolderPath(Environment.SpecialFolder.Fonts));
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrWhiteSpace(localAppData))
            {
                directories.Add(Path.Combine(localAppData, "Microsoft", "Windows", "Fonts"));
            }
        }
        else if (OperatingSystem.IsMacOS())
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(home))
            {
                directories.Add(Path.Combine(home, "Library", "Fonts"));
            }

            directories.Add("/Library/Fonts");
            directories.Add("/System/Library/Fonts");
            directories.Add("/Network/Library/Fonts");
        }
        else
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string? dataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
            if (string.IsNullOrWhiteSpace(dataHome) && !string.IsNullOrWhiteSpace(home))
            {
                dataHome = Path.Combine(home, ".local", "share");
            }

            if (!string.IsNullOrWhiteSpace(dataHome))
            {
                directories.Add(Path.Combine(dataHome, "fonts"));
            }

            if (!string.IsNullOrWhiteSpace(home))
            {
                directories.Add(Path.Combine(home, ".fonts"));
            }

            string? dataDirs = Environment.GetEnvironmentVariable("XDG_DATA_DIRS");
            if (string.IsNullOrWhiteSpace(dataDirs))
            {
                dataDirs = "/usr/local/share:/usr/share";
            }

            foreach (string dataDir in dataDirs.Split(':', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                directories.Add(Path.Combine(dataDir, "fonts"));
            }

            directories.Add("/usr/share/fonts");
            directories.Add("/usr/local/share/fonts");
        }

        return directories
            .Where(static directory => !string.IsNullOrWhiteSpace(directory))
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }
}
