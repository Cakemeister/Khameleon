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
using System.Xml.Linq;
using Khameleon.LibCore.IO;

namespace Khameleon.LibCore.UI;

public static class VerseLibrary
{
    private static readonly object Sync = new object();
    private static IReadOnlyList<VerseEntry>? _cachedVerses;
    private static string? _cachedAppRoot;

    public static IReadOnlyList<VerseEntry> Load(string appRoot)
    {
        lock (Sync)
        {
            if (_cachedVerses is not null &&
                string.Equals(_cachedAppRoot, appRoot, StringComparison.OrdinalIgnoreCase))
            {
                return _cachedVerses;
            }

            IReadOnlyList<VerseEntry> verses = LoadFromFile(appRoot);
            if (verses.Count == 0)
            {
                verses = CreateFallbackVerses();
            }

            _cachedVerses = verses;
            _cachedAppRoot = appRoot;
            return verses;
        }
    }

    private static IReadOnlyList<VerseEntry> LoadFromFile(string appRoot)
    {
        if (!CaseInsensitivePath.TryResolveFile(Path.Combine(appRoot, "verses.xml"), out string versesPath))
        {
            return Array.Empty<VerseEntry>();
        }

        XDocument document = XDocument.Load(versesPath, LoadOptions.PreserveWhitespace);
        XElement? root = document.Element("Verses");
        if (root is null)
        {
            return Array.Empty<VerseEntry>();
        }

        List<VerseEntry> verses = new List<VerseEntry>();
        foreach (XElement verseElement in root.Elements("Verse"))
        {
            string quote = verseElement.Element("Quote")?.Value?.Trim() ?? string.Empty;
            string citation = verseElement.Element("Citation")?.Value?.Trim() ?? string.Empty;
            if (quote.Length == 0)
            {
                continue;
            }

            verses.Add(new VerseEntry(quote, citation));
        }

        return verses;
    }

    private static IReadOnlyList<VerseEntry> CreateFallbackVerses()
    {
        return new List<VerseEntry>
        {
            new VerseEntry(
                "The managed port is loading more of libcore each pass so more native skins can survive intact.",
                "Khameleon Managed Port"),
            new VerseEntry(
                "Particle systems, multiline text, and richer UI object graphs are now part of the shared libcore layer.",
                "Khameleon Managed Port"),
            new VerseEntry(
                "The goal stays the same: load all skin elements, animations, media types, and display the original frontend faithfully.",
                "Khameleon Managed Port")
        };
    }
}
