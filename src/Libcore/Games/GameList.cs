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
using Khameleon.LibCore.Serialization;
using Khameleon.LibCore.IO;

namespace Khameleon.LibCore.Games;

public sealed class GameList
{
    private readonly Random _random = new();
    private int _currentIndex = -1;
    private int _savedIndex = -1;
    private int _lastIndex;

    public List<GameEntry> Items = [];
    public string GameListFilename = string.Empty;
    public string EmulatorName = string.Empty;
    public int ListGenerationParameters;
    public string FilterFilename = string.Empty;
    public bool WrapAround = true;
    public void MoveRandom()
    {
        if (Items.Count == 0)
        {
            return;
        }

        _currentIndex = _random.Next(Items.Count);
    }

    // wrapAround is an explicit parameter, not read from the WrapAround field directly, on purpose: the
    // field is assigned independently at several places in the frontend (initial load, filter reload,
    // skin-driven list reload -- see KhameleonFrontend.cs), and it's easy for one of those assignment
    // sites to end up stale or to disagree with what a specific caller actually wants for this
    // particular move (e.g. a skin's own declared per-list wrap preference vs. the app-wide config
    // default). Requiring the caller to pass the value it actually wants for THIS call removes that
    // whole class of "which assignment site won" bug -- there's no shared mutable state for two call
    // sites to disagree about. The WrapAround field itself is left in place for existing callers
    // (FindByListoffset, serialization) that don't have a more specific value to pass.
    public void MoveNext(bool wrapAround)
    {
        if (Items.Count == 0 || _currentIndex < 0)
        {
            return;
        }

        if (_currentIndex < Items.Count - 1)
        {
            _currentIndex++;
        }
        else if (wrapAround)
        {
            _currentIndex = 0;
        }
    }

    public void MoveNext() => MoveNext(WrapAround);

    public void MovePrev(bool wrapAround)
    {
        if (Items.Count == 0 || _currentIndex < 0)
        {
            return;
        }

        if (_currentIndex > 0)
        {
            _currentIndex--;
        }
        else if (wrapAround)
        {
            _currentIndex = Items.Count - 1;
        }
    }

    public void MovePrev() => MovePrev(WrapAround);

    public void SavePosition() => _savedIndex = _currentIndex;

    public void RestorePosition() => _currentIndex = _savedIndex;

    public void Release()
    {
        Items.Clear();
        _currentIndex = -1;
        _savedIndex = -1;
        _lastIndex = 0;
    }

    public GameEntry? FindByName(string name)
        => Items.FirstOrDefault(item => string.Equals(item.GameName, name, StringComparison.Ordinal));

    public GameEntry? FindByListoffset(int offset)
    {
        if (Items.Count == 0 || _currentIndex < 0)
        {
            return null;
        }

        SavePosition();
        int current = 0;
        while (current != offset)
        {
            if (offset < 0)
            {
                MovePrev();
                current--;
            }
            else
            {
                MoveNext();
                current++;
            }
        }

        GameEntry? result = GetCurrentGame();
        RestorePosition();
        return result;
    }

    public bool Load(string filename)
    {
        Release();

        string fullPath = ResolveGameListPath(filename);
        XMLFile xmlDocument = new XMLFile();
        if (!xmlDocument.Load(fullPath))
        {
            return false;
        }

        if (!xmlDocument.FindElem("GameList"))
        {
            return false;
        }

        GameListFilename = filename;
        xmlDocument.IntoElem();

        if (xmlDocument.LoadXMLString("List_Filename", out string? listFilename))
        {
            GameListFilename = listFilename;
        }
        if (xmlDocument.LoadXMLString("Filter_Filename", out string? filterFilename))
        {
            FilterFilename = filterFilename;
        }
        if (xmlDocument.LoadXMLVar("KonfigParams", out int listGenParams))
        {
            ListGenerationParameters = listGenParams;
        }

        bool usingEntriesWrapper = xmlDocument.FindElem("Entries");
        if (usingEntriesWrapper)
        {
            xmlDocument.IntoElem();
        }

        bool result = xmlDocument.FindElem("Entry");
        while (result)
        {
            xmlDocument.PushElem();
            xmlDocument.IntoElem();
            GameEntry entry = new GameEntry { Index = _lastIndex++ };
            entry.Load(xmlDocument);
            Items.Add(entry);
            xmlDocument.OutOfElem();
            xmlDocument.PopElem();
            result = xmlDocument.NextElem("Entry");
        }

        if (usingEntriesWrapper)
        {
            xmlDocument.OutOfElem();
        }

        xmlDocument.OutOfElem();
        _currentIndex = Items.Count > 0 ? 0 : -1;
        return Items.Count > 0;
    }

    public void GotoGame(string gameRomName)
    {
        int index = Items.FindIndex(item => string.Equals(item.GameName, gameRomName, StringComparison.Ordinal));
        _currentIndex = index >= 0 ? index : (Items.Count > 0 ? 0 : -1);
    }

    public void AppendFrom(GameList source)
    {
        foreach (GameEntry sourceEntry in source.Items)
        {
            GameEntry copy = sourceEntry.Clone();
            copy.Index = _lastIndex++;
            Items.Add(copy);
        }

        GameListFilename = source.GameListFilename;
        if (_currentIndex < 0 && Items.Count > 0)
        {
            _currentIndex = 0;
        }
    }

    public void CopyFrom(GameList source)
    {
        Release();
        AppendFrom(source);
        EmulatorName = source.EmulatorName;
        ListGenerationParameters = source.ListGenerationParameters;
        FilterFilename = source.FilterFilename;
        WrapAround = source.WrapAround;
    }

    public void CreateDummyData()
    {
        Release();
        for (int i = 0; i < 5; i++)
        {
            Items.Add(new GameEntry
            {
                GameName = $"game{i + 1}",
                Description = $"Game {i + 1}",
                Index = _lastIndex++
            });
        }

        _currentIndex = Items.Count > 0 ? 0 : -1;
    }

    public bool Save(string filename)
    {
        XMLFile xmlDocument = new XMLFile();
        xmlDocument.AddElem("GameList");
        xmlDocument.IntoElem();
        xmlDocument.SaveXMLString("List_Filename", GameListFilename);
        xmlDocument.SaveXMLString("Filter_Filename", FilterFilename);
        xmlDocument.SaveXMLVar("KonfigParams", ListGenerationParameters);
        xmlDocument.SaveXMLLongVar("Version", 3);

        foreach (GameEntry entry in Items)
        {
            xmlDocument.AddElem("Entry");
            xmlDocument.IntoElem();
            entry.Save(xmlDocument);
            xmlDocument.OutOfElem();
        }

        xmlDocument.OutOfElem();
        return xmlDocument.Save(ResolveGameListPath(filename));
    }

    public void GotoFirstGame()
    {
        _currentIndex = Items.Count > 0 ? 0 : -1;
    }

    public string GetEntryText(int offset)
        => FindByListoffset(offset)?.Description ?? string.Empty;

    public GameEntry? GetCurrentGame()
        => _currentIndex >= 0 && _currentIndex < Items.Count ? Items[_currentIndex] : null;

    public GameEntry? InList(GameEntry gameEntry)
        => Items.FirstOrDefault(item => string.Equals(item.GameName, gameEntry.GameName, StringComparison.Ordinal));

    public void CreateFromDirectory(string directory)
    {
        Release();

        if (!Directory.Exists(directory))
        {
            return;
        }

        foreach (string file in Directory.EnumerateFileSystemEntries(directory))
        {
            string fileName = Path.GetFileName(file);
            if (string.IsNullOrWhiteSpace(fileName) || fileName is "." or "..")
            {
                continue;
            }

            string description = Path.GetFileNameWithoutExtension(fileName);
            Items.Add(new GameEntry
            {
                GameName = description,
                Description = description,
                Index = _lastIndex++
            });
        }

        _currentIndex = Items.Count > 0 ? 0 : -1;
    }

    public void SetToEmuFilename(string emulatorFilename)
    {
        foreach (GameEntry entry in Items)
        {
            entry.EmulatorFilename = emulatorFilename;
        }
    }

    private static string ResolveGameListPath(string filename)
    {
        if (CaseInsensitivePath.TryResolveFile(filename, out string resolvedfilename))
        {
            return resolvedfilename;
        }

        if (Path.IsPathRooted(filename))
        {
            return filename;
        }

        string listsPath = Path.Combine("lists", filename);
        if (CaseInsensitivePath.TryResolveFile(listsPath, out string resolvedListsPath))
        {
            return resolvedListsPath;
        }

        return !string.Equals(Path.GetDirectoryName(filename), "lists", StringComparison.OrdinalIgnoreCase)
            ? listsPath
            : filename;
    }
}

