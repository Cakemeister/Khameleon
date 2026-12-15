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

namespace Khameleon.LibCore.Games;

public sealed class GameCategory
{
    public string GameListFilename = string.Empty;
    public string CategoryName = string.Empty;
    public string CategoryFilename = string.Empty;
    public string CategoryImageFilename = string.Empty;
    public string CategoryMovieFilename = string.Empty;
    public string DatFilename = string.Empty;
    public string XmlFilename = string.Empty;
    public string FilterFilename = string.Empty;
    public bool UseClones;
    public bool UniqueGames;
    public bool StripDescriptions;
    public bool AuditRoms;
    public bool UseCategoryImage;
    public bool MergeDescriptions = true;
    public bool UseCatver;
    public bool UseControlsDat;
    public bool WorkingArcadeOnly;
    public ListGenerationMethod ListGenerationMethod = ListGenerationMethod.FromMame;
    public GameList? GameList;
    public bool Load(string filename)
    {
        string categoryPath = ResolveCategoryPath(filename);
        if (!CaseInsensitivePath.TryResolveFile(categoryPath, out categoryPath))
        {
            return false;
        }

        XDocument document = XDocument.Load(categoryPath, LoadOptions.PreserveWhitespace);
        XElement? root = document.Root;
        if (root is null || !string.Equals(root.Name.LocalName, "GameCategory", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string fallbackFile = Path.GetFileName(categoryPath);
        CategoryFilename = ReadString(root, "CategoryFile", fallbackFile);
        CategoryName = ReadString(root, "CategoryName", CategoryName);
        GameListFilename = ReadString(root, "GameListFile", GameListFilename);
        CategoryImageFilename = ReadString(root, "ImageFile", CategoryImageFilename);
        CategoryMovieFilename = ReadString(root, "MovieFile", CategoryMovieFilename);
        FilterFilename = ReadString(root, "FilterFile", FilterFilename);
        UseClones = ParseXmlBool(ReadString(root, "UseClones", UseClones ? "True" : "False"), UseClones);
        UniqueGames = ParseXmlBool(ReadString(root, "UniqueGames", UniqueGames ? "True" : "False"), UniqueGames);
        StripDescriptions = ParseXmlBool(ReadString(root, "StripDescriptions", StripDescriptions ? "True" : "False"), StripDescriptions);
        AuditRoms = ParseXmlBool(ReadString(root, "AuditRoms", AuditRoms ? "True" : "False"), AuditRoms);
        UseCategoryImage = ParseXmlBool(ReadString(root, "UseCategoryImage", UseCategoryImage ? "True" : "False"), UseCategoryImage);
        MergeDescriptions = ParseXmlBool(ReadString(root, "MergeDescriptions", MergeDescriptions ? "True" : "False"), MergeDescriptions);
        UseCatver = ParseXmlBool(ReadString(root, "UseCatver", UseCatver ? "True" : "False"), UseCatver);
        UseControlsDat = ParseXmlBool(ReadString(root, "UseControlsDat", UseControlsDat ? "True" : "False"), UseControlsDat);
        WorkingArcadeOnly = ParseXmlBool(ReadString(root, "WorkingArcadeOnly", WorkingArcadeOnly ? "True" : "False"), WorkingArcadeOnly);
        ListGenerationMethod = ParseListGenerationMethod(ReadString(root, "ListGenerationMethod", "FromMame"));
        DatFilename = ReadString(root, "DatFile", DatFilename);
        XmlFilename = ReadString(root, "XmlFile", XmlFilename);
        GameList = null;
        return true;
    }

    public bool Save(string filename)
    {
        string categoryPath = ResolveCategoryPath(filename);
        string? directory = Path.GetDirectoryName(categoryPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string categoryFile = string.IsNullOrWhiteSpace(CategoryFilename)
            ? Path.GetFileName(categoryPath)
            : CategoryFilename;

        XDocument document = ToXDocument(categoryFile);
        document.Save(categoryPath);
        CategoryFilename = categoryFile;
        return true;
    }

    public XDocument ToXDocument(string? fileNameOverride = null)
    {
        string categoryFile = string.IsNullOrWhiteSpace(fileNameOverride)
            ? CategoryFilename
            : Path.GetFileName(fileNameOverride);
        if (string.IsNullOrWhiteSpace(categoryFile))
        {
            categoryFile = "category.kat";
        }

        XElement root = new(
            "GameCategory",
            new XElement("CategoryFile", categoryFile),
            new XElement("CategoryName", CategoryName),
            new XElement("GameListFile", GameListFilename),
            new XElement("ImageFile", CategoryImageFilename),
            new XElement("MovieFile", CategoryMovieFilename),
            new XElement("FilterFile", FilterFilename),
            new XElement("UseClones", UseClones ? "True" : "False"),
            new XElement("UniqueGames", UniqueGames ? "True" : "False"),
            new XElement("StripDescriptions", StripDescriptions ? "True" : "False"),
            new XElement("AuditRoms", AuditRoms ? "True" : "False"),
            new XElement("UseCategoryImage", UseCategoryImage ? "True" : "False"),
            new XElement("MergeDescriptions", MergeDescriptions ? "True" : "False"),
            new XElement("UseCatver", UseCatver ? "True" : "False"),
            new XElement("UseControlsDat", UseControlsDat ? "True" : "False"),
            new XElement("WorkingArcadeOnly", WorkingArcadeOnly ? "True" : "False"),
            new XElement("ListGenerationMethod", ToXmlListGenerationMethod(ListGenerationMethod)),
            new XElement("DatFile", DatFilename),
            new XElement("XmlFile", XmlFilename));

        return new XDocument(root);
    }

    public string ToXmlString(string? fileNameOverride = null)
    {
        return ToXDocument(fileNameOverride).ToString();
    }

    public static bool TryLoadFromContent(string content, string fallbackFileName, out GameCategory category, out string error)
    {
        category = new GameCategory();
        error = string.Empty;
        string fileName = string.IsNullOrWhiteSpace(fallbackFileName)
            ? "category.kat"
            : Path.GetFileName(fallbackFileName);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = "category.kat";
        }

        if (!fileName.EndsWith(".kat", StringComparison.OrdinalIgnoreCase))
        {
            fileName += ".kat";
        }

        string tempDirectory = Path.Combine(Path.GetTempPath(), "KhameleonKonfig");
        string tempPath = Path.Combine(tempDirectory, Guid.NewGuid().ToString("N") + ".kat");
        try
        {
            Directory.CreateDirectory(tempDirectory);
            File.WriteAllText(tempPath, content);
            if (!category.Load(tempPath))
            {
                error = "Source is not a valid game category file.";
                return false;
            }

            string tempFileName = Path.GetFileName(tempPath);
            if (string.IsNullOrWhiteSpace(category.CategoryFilename)
                || string.Equals(category.CategoryFilename, tempFileName, StringComparison.OrdinalIgnoreCase))
            {
                category.CategoryFilename = fileName;
            }

            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch
            {
                // Temporary source files are best-effort cleanup only.
            }
        }
    }

    public void SaveFilePosition()
    {
        if (GameList is null)
        {
            return;
        }

        GameEntry? currentGame = GameList.GetCurrentGame();
        if (currentGame is null || string.IsNullOrWhiteSpace(currentGame.GameName))
        {
            return;
        }

        string infoPath = ResolveListInfoPath(GameListFilename);
        string? directory = Path.GetDirectoryName(infoPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        XDocument document = new(new XElement("GamePosition", new XElement("current_game", currentGame.GameName)));
        document.Save(infoPath);
    }

    public void LoadFilePosition()
    {
        if (GameList is null)
        {
            return;
        }

        string infoPath = ResolveListInfoPath(GameListFilename);
        if (!CaseInsensitivePath.TryResolveFile(infoPath, out infoPath))
        {
            if (GameList.GetCurrentGame() is null)
            {
                GameList.GotoFirstGame();
            }

            return;
        }

        try
        {
            XDocument document = XDocument.Load(infoPath, LoadOptions.PreserveWhitespace);
            string? gameName = document.Descendants("current_game").FirstOrDefault()?.Value.Trim();
            if (!string.IsNullOrWhiteSpace(gameName))
            {
                GameList.GotoGame(gameName);
            }
        }
        catch
        {
            // Best-effort restore only.
        }

        if (GameList.GetCurrentGame() is null)
        {
            GameList.GotoFirstGame();
        }
    }

    private static string ResolveCategoryPath(string filename)
    {
        string normalized = filename.Trim();
        if (!normalized.EndsWith(".kat", StringComparison.OrdinalIgnoreCase))
        {
            normalized += ".kat";
        }

        if (Path.IsPathRooted(normalized))
        {
            return normalized;
        }

        if (CaseInsensitivePath.TryResolveFile(normalized, out string resolvednormalized))
        {
            return resolvednormalized;
        }

        return Path.Combine("categories", normalized);
    }

    private static string ResolveListInfoPath(string listFilename)
    {
        string baseName = Path.GetFileNameWithoutExtension(listFilename);
        if (string.IsNullOrWhiteSpace(baseName))
        {
            baseName = "gamelist";
        }

        return Path.Combine("lists", baseName + ".nfo");
    }

    private static string ReadString(XElement parent, string elementName, string fallback)
    {
        string? value = parent.Element(elementName)?.Value.Trim();
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }

    private static bool ParseXmlBool(string? value, bool fallback)
    {
        if (bool.TryParse(value, out bool parsed))
        {
            return parsed;
        }

        if (string.Equals(value, "1", StringComparison.Ordinal))
        {
            return true;
        }

        if (string.Equals(value, "0", StringComparison.Ordinal))
        {
            return false;
        }

        return fallback;
    }

    private static ListGenerationMethod ParseListGenerationMethod(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return ListGenerationMethod.FromMame;
        }

        return value.Trim().ToLowerInvariant() switch
        {
            "frommame" => ListGenerationMethod.FromMame,
            "fromdat" => ListGenerationMethod.FromDat,
            "fromxml" => ListGenerationMethod.FromXml,
            _ => ListGenerationMethod.Unknown
        };
    }

    private static string ToXmlListGenerationMethod(ListGenerationMethod method)
    {
        return method switch
        {
            ListGenerationMethod.FromMame => "FromMame",
            ListGenerationMethod.FromDat => "FromDat",
            ListGenerationMethod.FromXml => "FromXml",
            _ => "Unknown"
        };
    }
}

