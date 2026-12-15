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
namespace Khameleon.LibCore.Games;

public enum GameAuditLevel
{
    Working,
    Imperfect,
    NotWorking
}

public static class GameStatusDisplay
{
    public static GameAuditLevel ResolveAuditLevel(GameEntry? entry)
    {
        if (entry is null)
        {
            return GameAuditLevel.Working;
        }

        string driver = entry.DriverStatus ?? string.Empty;
        string category = entry.CategoryInfo ?? string.Empty;
        string color = entry.ColorStatus ?? string.Empty;
        string sound = entry.SoundStatus ?? string.Empty;

        if (ContainsAny(driver, "preliminary", "not", "unemulated", "unsupported", "nonfunctional")
            || ContainsAny(category, "unavailable", "unplayable", "not working"))
        {
            return GameAuditLevel.NotWorking;
        }

        if (ContainsAny(driver, "imperfect", "preliminary")
            || ContainsAny(color, "imperfect", "preliminary")
            || ContainsAny(sound, "imperfect", "preliminary"))
        {
            return GameAuditLevel.Imperfect;
        }

        return GameAuditLevel.Working;
    }

    public static string OverallLabel(GameEntry? entry)
        => ResolveAuditLevel(entry) switch
        {
            GameAuditLevel.NotWorking => "NOT WORKING",
            GameAuditLevel.Imperfect => "Imperfect",
            _ => "Working"
        };

    public static string GraphicsLabel(GameEntry? entry)
        => AuditLabel(entry?.ColorStatus);

    public static string SoundLabel(GameEntry? entry)
        => AuditLabel(entry?.SoundStatus);

    public static string ParentStatusLabel(GameEntry? entry)
    {
        if (entry is null)
        {
            return string.Empty;
        }

        string cloneOf = entry.CloneOf ?? string.Empty;
        if (string.IsNullOrWhiteSpace(cloneOf)
            || string.Equals(cloneOf, entry.GameName, StringComparison.OrdinalIgnoreCase))
        {
            return "System is parent";
        }

        return $"System is clone of: {cloneOf}";
    }

    public static string YesNo(bool value)
        => value ? "Yes" : "No";

    private static string AuditLabel(string? rawStatus)
    {
        if (string.IsNullOrWhiteSpace(rawStatus))
        {
            return "OK";
        }

        if (ContainsAny(rawStatus, "good", "ok", "supported"))
        {
            return "OK";
        }

        if (ContainsAny(rawStatus, "imperfect"))
        {
            return "Imperfect";
        }

        if (ContainsAny(rawStatus, "preliminary", "not", "unemulated", "unsupported"))
        {
            return "Disabled";
        }

        return rawStatus.Trim();
    }

    private static bool ContainsAny(string value, params string[] needles)
        => needles.Any(needle => ContainsIgnoreCase(value, needle));

    private static bool ContainsIgnoreCase(string? value, string needle)
        => !string.IsNullOrWhiteSpace(value)
            && value.Contains(needle, StringComparison.OrdinalIgnoreCase);
}
