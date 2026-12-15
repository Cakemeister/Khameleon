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
using System.Globalization;

namespace Khameleon.LibCore.Games;

public static class GameListFilter
{
    public static IEnumerable<GameEntry> Apply(
        IEnumerable<GameEntry> entries,
        string searchText,
        string activeFilter,
        string valueFilter,
        string valueFilterValue,
        Func<GameEntry, bool>? isFavorite = null)
    {
        string normalizedFilter = NormalizeToken(activeFilter);
        foreach (GameEntry entry in entries)
        {
            if (MatchesFilter(entry, normalizedFilter, isFavorite)
                && MatchesValueFilter(entry, normalizedFilter, valueFilter, valueFilterValue)
                && MatchesSearch(entry, searchText))
            {
                yield return entry;
            }
        }
    }

    public static IReadOnlyList<string> BuildValueChoices(IEnumerable<GameEntry> entries, string filter)
    {
        string normalized = NormalizeToken(filter);
        IEnumerable<string> values = normalized switch
        {
            "manufacturer" => entries.Select(static entry => entry.Manufacturer),
            "year" => entries
                .Where(static entry => entry.Year > 0)
                .Select(static entry => entry.Year.ToString(CultureInfo.InvariantCulture)),
            "category" => entries.Select(static entry => entry.CategoryInfo),
            "customfilter" => entries.Select(static entry => entry.Manufacturer),
            _ => []
        };

        return values
            .Select(static value => value?.Trim() ?? string.Empty)
            .Where(static value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .Take(250)
            .ToList();
    }

    public static bool RequiresValueChoice(string filter)
        => NormalizeToken(filter) is "manufacturer" or "year" or "customfilter";

    public static string NormalizeToken(string value)
        => new string((value ?? string.Empty).Where(static ch => char.IsLetterOrDigit(ch)).ToArray()).ToLowerInvariant();

    private static bool MatchesSearch(GameEntry entry, string searchText)
    {
        string query = searchText.Trim();
        if (string.IsNullOrWhiteSpace(query))
        {
            return true;
        }

        return Contains(entry.GameName, query)
            || Contains(entry.Description, query)
            || Contains(entry.Manufacturer, query)
            || Contains(entry.CloneOf, query)
            || Contains(entry.CategoryInfo, query)
            || (entry.Year >= 0 && entry.Year.ToString(CultureInfo.InvariantCulture).Contains(query, StringComparison.OrdinalIgnoreCase));
    }

    private static bool MatchesFilter(GameEntry entry, string filter, Func<GameEntry, bool>? isFavorite)
    {
        string category = entry.CategoryInfo ?? string.Empty;
        return filter switch
        {
            "" or "unfiltered" => true,
            "available" => true,
            "unavailable" => GameStatusDisplay.ResolveAuditLevel(entry) == GameAuditLevel.NotWorking,
            "working" => GameStatusDisplay.ResolveAuditLevel(entry) != GameAuditLevel.NotWorking,
            "notworking" => GameStatusDisplay.ResolveAuditLevel(entry) == GameAuditLevel.NotWorking,
            "mechanical" => Contains(category, "mechanical"),
            "notmechanical" => !Contains(category, "mechanical"),
            "category" => !string.IsNullOrWhiteSpace(category),
            "favorites" => isFavorite?.Invoke(entry) == true,
            "bios" => ContainsAny(category, "bios", "device"),
            "notbios" => !ContainsAny(category, "bios", "device"),
            "parents" => IsParentGame(entry),
            "clones" => !IsParentGame(entry),
            "manufacturer" => !string.IsNullOrWhiteSpace(entry.Manufacturer),
            "year" => entry.Year > 0,
            "savesupported" => Contains(entry.GamePlay, "save"),
            "saveunsupported" => !Contains(entry.GamePlay, "save"),
            "chdrequired" => Contains(category, "chd") || Contains(entry.RomParameters, "chd"),
            "nochdrequired" => !Contains(category, "chd") && !Contains(entry.RomParameters, "chd"),
            "verticalscreen" => Contains(entry.Orientation, "vertical") || Contains(category, "vertical"),
            "horizontalscreen" => Contains(entry.Orientation, "horizontal") || Contains(category, "horizontal"),
            "customfilter" => true,
            _ => true
        };
    }

    private static bool MatchesValueFilter(
        GameEntry entry,
        string normalizedActiveFilter,
        string valueFilter,
        string valueFilterValue)
    {
        if (string.IsNullOrWhiteSpace(valueFilter)
            || string.IsNullOrWhiteSpace(valueFilterValue)
            || !string.Equals(normalizedActiveFilter, NormalizeToken(valueFilter), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return normalizedActiveFilter switch
        {
            "manufacturer" or "customfilter" => string.Equals(entry.Manufacturer, valueFilterValue, StringComparison.OrdinalIgnoreCase),
            "year" => entry.Year > 0
                && string.Equals(entry.Year.ToString(CultureInfo.InvariantCulture), valueFilterValue, StringComparison.OrdinalIgnoreCase),
            "category" => string.Equals(entry.CategoryInfo, valueFilterValue, StringComparison.OrdinalIgnoreCase),
            _ => true
        };
    }

    private static bool IsParentGame(GameEntry entry)
        => string.IsNullOrWhiteSpace(entry.CloneOf)
            || string.Equals(entry.CloneOf, entry.GameName, StringComparison.OrdinalIgnoreCase);

    private static bool ContainsAny(string value, params string[] needles)
        => needles.Any(needle => Contains(value, needle));

    private static bool Contains(string? value, string needle)
        => !string.IsNullOrWhiteSpace(value)
            && value.Contains(needle, StringComparison.OrdinalIgnoreCase);
}
