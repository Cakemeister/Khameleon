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

using System.Diagnostics;
using System.Globalization;
using System.Security;
using System.Text;
using System.Xml.Linq;
using Khameleon.LibCore.Configuration;
using Khameleon.LibCore.Games;
using Khameleon.LibCore.IO;

namespace ListGen;

internal sealed class ListGenApp
{
    private readonly List<string> _logLines = [];
    private ListGenConfiguration _config = new();

    private static void LoadEmulatorsFolder()
    {
        try
        {
            Params local = new();
            if (local.LoadLocalSettings(Path.Combine(Directory.GetCurrentDirectory(), "config")))
            {
                ConfiguredPath.EmulatorsFolder = local.EmulatorsFolder;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Xml.XmlException)
        {
            // Without the local settings {emulators} stays unresolved and the paths using it are reported missing.
        }
    }

    public int Run(string[] args)
    {
        try
        {
            // The standard help spellings print usage. System.CommandLine recognises them but only acts on
            // them when a command is invoked, and ListGen only parses, so they would otherwise be ignored.
            if (args.Any(static arg => arg is "--help" or "-h" or "-?" or "/?" or "/h" or "help"))
            {
                new ListGenOptionParser().WriteUsage(Console.Out);
                return 0;
            }

            // {emulators} in listgen.ini means this machine's emulators folder, set in config/local.kfg.
            LoadEmulatorsFolder();

            ListGenOptionParser parser = new();
            parser.ParseCommandLine(args, strictUnknown: true);
            parser.ParseIniFile(Path.Combine("lists", "listgen.ini"), Warn);
            parser.ParseIniFile("listgen.ini", Warn);
            parser.ParseCommandLine(args, strictUnknown: true);

            _config = parser.BuildConfiguration();

            if (_config.ShowUsage)
            {
                parser.WriteUsage(Console.Out);
                return 0;
            }

            if (_config.ShowVersion)
            {
                Console.WriteLine("ListGen version 2008.080825");
                Console.WriteLine("Created by Cakemeister (cakemeister1467 AT gmail DOT com)");
                Console.WriteLine("usage: listgen [options]");
                Console.WriteLine("listgen -showusage for a full list of options");
                return 0;
            }

            if (!FileUtil.MatchString(_config.FrontendName, "khameleon") && !FileUtil.MatchString(_config.FrontendName, "hyperspin"))
            {
                Error($"Frontend {_config.FrontendName} not supported yet.");
                return 1;
            }

            List<XElement> gameElements;
            if (!string.IsNullOrWhiteSpace(_config.XmlFilename))
            {
                // A supplied MAME -listxml file (any MAME version) replaces running MAME entirely.
                string xmlPath = ResolvePathWithMameFallback(_config.XmlFilename.Trim());
                if (!File.Exists(xmlPath))
                {
                    Error($"Could not find XML game data file {_config.XmlFilename}");
                    return 1;
                }

                if (!string.IsNullOrWhiteSpace(_config.DatFilename))
                {
                    Warn($"Both an XML and a DAT file were given; using the XML file and ignoring {_config.DatFilename}");
                }

                Info($"Using XML game data from {xmlPath}");
                gameElements = LoadXmlGames(xmlPath);
            }
            else if (!string.IsNullOrWhiteSpace(_config.DatFilename))
            {
                // A -listinfo DAT from MAME before 0.84, which could not produce XML yet.
                string datPath = ResolvePathWithMameFallback(_config.DatFilename.Trim());
                if (!File.Exists(datPath))
                {
                    Error($"Could not find DAT game data file {_config.DatFilename}");
                    return 1;
                }

                Info($"Using DAT (-listinfo) game data from {datPath}");
                gameElements = ListInfoDatReader.ReadGames(datPath);
            }
            else
            {
                bool listXmlExists = _config.ReuseMameData && FileExistsWithMameFallback(_config.InputFilename);
                bool gameListExists = _config.ReuseMameData && FileExistsWithMameFallback("gamelist.txt");
                bool listFullExists = _config.ReuseMameData && FileExistsWithMameFallback("listfull.txt");

                // The name may come without ".exe" (or with it on Linux/macOS) and MAME may only be on PATH.
                string mameExecutablePath = ExecutableLocator.TryResolve(_config.MameName, _config.MamePath, out string locatedMame, out string mameError)
                    ? locatedMame
                    : Path.Combine(_config.MamePath, _config.MameName);
                if (!File.Exists(mameExecutablePath) && !listXmlExists && !gameListExists && !listFullExists)
                {
                    Error($"Could not find a valid MAME executable. {mameError} Check mamepath and mamename in listgen.ini.");
                    parser.WriteResolvedOptions(Console.Out);
                    return 1;
                }

                if (!listXmlExists)
                {
                    if (!CreateListXml(mameExecutablePath))
                    {
                        return 1;
                    }
                }
                else
                {
                    Trace($"Reusing XML data from {_config.InputFilename}");
                }

                gameElements = LoadXmlGames(_config.InputFilename);
            }

            List<GameRecord> records = IndexGames(gameElements);
            Trace($"Loaded {records.Count} game record(s)");
            ApplySupportFiles(records);

            WriteIntermediateFile("listgen.tmp", records);

            List<GameRecord> filteredRecords = ApplyFilter(records);
            if (_config.WorkingArcadeOnly)
            {
                List<GameRecord>? arcadeRecords = ApplyArcadeFilter(filteredRecords);
                if (arcadeRecords is null)
                {
                    return 1;
                }

                filteredRecords = arcadeRecords;
            }

            WriteIntermediateFile("result.tmp", filteredRecords);

            if (_config.SkipFinalStep)
            {
                if (!_config.Silent)
                {
                    Console.WriteLine($"Renaming result.tmp to {_config.OutputFilename}");
                }

                if (File.Exists(_config.OutputFilename))
                {
                    File.Delete(_config.OutputFilename);
                }

                File.Move("result.tmp", _config.OutputFilename);
                return 0;
            }

            List<GameRecord> outputRecords = filteredRecords
                .Where(record => _config.UseClones || !record.IsClone)
                .ToList();

            GameList gameList = BuildGameList(outputRecords);
            if (FileUtil.MatchString(_config.FrontendName, "khameleon"))
            {
                WriteKhameleonList(gameList, outputRecords);
            }
            else
            {
                WriteHyperspinList(gameList, outputRecords);
            }

            if (!_config.Debug && !_config.Verbose)
            {
                TryDeleteFile("result.tmp");
            }

            return 0;
        }
        catch (ListGenOptionException ex)
        {
            Error(ex.Message);
            return 1;
        }
        catch (Exception ex)
        {
            Error(ex.Message);
            Log(ex.ToString());
            return 1;
        }
        finally
        {
            SaveLog();
        }
    }

    private bool CreateListXml(string mameExecutablePath)
    {
        if (!File.Exists(mameExecutablePath))
        {
            Error($"Could not find MAME executable at {mameExecutablePath}");
            return false;
        }

        string? outputDirectory = Path.GetDirectoryName(Path.GetFullPath(_config.InputFilename));
        if (!string.IsNullOrWhiteSpace(outputDirectory))
        {
            Directory.CreateDirectory(outputDirectory);
        }

        Info($"Calling MAME to build {_config.InputFilename}");

        ProcessStartInfo startInfo = new()
        {
            FileName = mameExecutablePath,
            Arguments = "-listxml",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using Process? process = Process.Start(startInfo);
        if (process is null)
        {
            Error("Failed to launch MAME process.");
            return false;
        }

        using (FileStream output = File.Create(_config.InputFilename))
        {
            process.StandardOutput.BaseStream.CopyTo(output);
        }

        string errorText = process.StandardError.ReadToEnd();
        process.WaitForExit();

        if (process.ExitCode != 0)
        {
            Error($"MAME -listxml failed with exit code {process.ExitCode}");
            if (!string.IsNullOrWhiteSpace(errorText))
            {
                Error(errorText.Trim());
            }

            return false;
        }

        if (!File.Exists(_config.InputFilename) || new FileInfo(_config.InputFilename).Length == 0)
        {
            Error($"MAME did not generate {_config.InputFilename}");
            return false;
        }

        return true;
    }

    private static List<XElement> LoadXmlGames(string xmlPath)
    {
        if (!File.Exists(xmlPath))
        {
            throw new FileNotFoundException($"Could not open input XML file {xmlPath}", xmlPath);
        }

        XDocument document = XDocument.Load(xmlPath, LoadOptions.PreserveWhitespace);
        XElement? root = document.Root;
        if (root is null)
        {
            throw new InvalidDataException("Input XML has no root element.");
        }

        return root.Elements().Where(IsGameElement).ToList();
    }

    private List<GameRecord> IndexGames(IEnumerable<XElement> gameElements)
    {
        Dictionary<string, GameRecord> romIndex = new(StringComparer.Ordinal);
        Dictionary<string, GameRecord> descriptionIndex = new(StringComparer.Ordinal);

        foreach (XElement gameElement in gameElements)
        {
            string romName = GetAttributeValue(gameElement, "name");
            if (string.IsNullOrWhiteSpace(romName))
            {
                continue;
            }

            GameRecord record = CreateRecord(gameElement, romName);
            if (_config.AuditRoms && !RomExists(record.Entry.GameName))
            {
                Trace($"Skipping {record.Entry.GameName}; rom file not found");
                continue;
            }

            if (!_config.MergeDescriptions)
            {
                romIndex[record.Entry.GameName] = record;
                continue;
            }

            string descriptionKey = _config.StripDescription
                ? record.StrippedDescription
                : record.FullDescription;

            if (descriptionIndex.TryGetValue(descriptionKey, out GameRecord? existing))
            {
                if (record.Priority > existing.Priority)
                {
                    descriptionIndex[descriptionKey] = record;
                    romIndex.Remove(existing.Entry.GameName);
                    romIndex[record.Entry.GameName] = record;
                    Trace($"Replaced {existing.Entry.GameName} with {record.Entry.GameName} for description key '{descriptionKey}'");
                }

                continue;
            }

            descriptionIndex[descriptionKey] = record;
            romIndex[record.Entry.GameName] = record;
        }

        return romIndex.Values
            .OrderBy(record => record.Entry.GameName, StringComparer.Ordinal)
            .ToList();
    }

    // With -use_catver, catver.ini fills catver_category/catver_veradded (and the list's m_catinfo); with
    // -use_controls, controls.xml sets is_in_controls_dat, and parent_in_controls_dat for clones whose parent it
    // describes. Both are off by default; a missing file only leaves those fields empty.
    private void ApplySupportFiles(List<GameRecord> records)
    {
        string catverPath = Path.Combine(_config.CatVerPath, "catver.ini");
        if (!_config.UseCatver)
        {
            Trace("catver.ini not in use (-use_catver is off)");
        }
        else if (File.Exists(catverPath))
        {
            CatverIni catver = CatverIni.Load(catverPath);
            int categorized = 0;
            foreach (GameRecord record in records)
            {
                if (catver.Categories.TryGetValue(record.Entry.GameName, out string? category))
                {
                    record.CatverCategory = category;
                    record.Entry.CategoryInfo = category;
                    categorized++;
                }

                if (catver.VersionsAdded.TryGetValue(record.Entry.GameName, out string? versionAdded))
                {
                    record.CatverVerAdded = versionAdded;
                }
            }

            Info($"Read {catverPath}: categories for {categorized} of {records.Count} game(s)");
        }
        else
        {
            Info($"{catverPath} not found; catver_category will be empty");
        }

        string controlsPath = Path.Combine(_config.ControlsPath, "controls.xml");
        if (!_config.UseControls)
        {
            Trace("controls.xml not in use (-use_controls is off)");
        }
        else if (File.Exists(controlsPath))
        {
            HashSet<string> controlsRomNames = ControlsDat.LoadRomNames(controlsPath);
            int listed = 0;
            foreach (GameRecord record in records)
            {
                record.IsInControlsDat = controlsRomNames.Contains(record.Entry.GameName);
                record.ParentInControlsDat = record.IsClone && controlsRomNames.Contains(record.Entry.CloneOf);
                if (record.IsInControlsDat || record.ParentInControlsDat)
                {
                    listed++;
                }
            }

            Info($"Read {controlsPath}: control panel data for {listed} of {records.Count} game(s)");
        }
        else
        {
            Info($"{controlsPath} not found; is_in_controls_dat will be inaccurate");
        }
    }

    private GameRecord CreateRecord(XElement gameElement, string romName)
    {
        string fullDescription = GetChildValue(gameElement, "description");
        if (string.IsNullOrWhiteSpace(fullDescription))
        {
            fullDescription = romName;
        }

        (string normalizedFull, string stripped, string versionText) = NormalizeDescriptions(fullDescription);

        GameEntry entry = new()
        {
            GameName = romName,
            Description = normalizedFull,
            EmulatorFilename = _config.EmulatorName,
            Manufacturer = GetChildValue(gameElement, "manufacturer"),
            CategoryInfo = string.Empty,
            XSize = 0,
            YSize = 0,
            NumberOfSimultaneousPlayers = 0,
            MaximumNumberOfPlayers = 0,
            ButtonCount = 0
        };

        string cloneOf = GetChildValue(gameElement, "cloneof");
        if (string.IsNullOrWhiteSpace(cloneOf))
        {
            cloneOf = GetAttributeValue(gameElement, "cloneof");
        }

        entry.CloneOf = cloneOf;

        string yearText = GetChildValue(gameElement, "year");
        if (int.TryParse(yearText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int yearValue))
        {
            entry.Year = yearValue;
        }

        XElement? displayElement = gameElement.Elements().FirstOrDefault(element => NameEquals(element, "display"))
                                   ?? gameElement.Elements().FirstOrDefault(element => NameEquals(element, "video"));

        if (displayElement is not null)
        {
            entry.ScreenType = GetAttributeValue(displayElement, "type");
            if (string.IsNullOrWhiteSpace(entry.ScreenType))
            {
                entry.ScreenType = GetAttributeValue(displayElement, "screen");
            }

            entry.Orientation = GetAttributeValue(displayElement, "rotate");
            if (string.IsNullOrWhiteSpace(entry.Orientation))
            {
                entry.Orientation = GetAttributeValue(displayElement, "orientation");
            }

            entry.XSize = GetAttributeIntValue(displayElement, "width", entry.XSize);
            entry.YSize = GetAttributeIntValue(displayElement, "height", entry.YSize);
        }

        XElement? inputElement = gameElement.Elements().FirstOrDefault(element => NameEquals(element, "input"));
        int players = 0;
        int coins = 0;
        if (inputElement is not null)
        {
            players = GetAttributeIntValue(inputElement, "players", 0);
            coins = GetAttributeIntValue(inputElement, "coins", 0);
            entry.ButtonCount = GetAttributeIntValue(inputElement, "buttons", 0);
            entry.NumberOfSimultaneousPlayers = players;
            entry.MaximumNumberOfPlayers = players;

            // Older MAME XML (and -listinfo DATs) name the control on <input control="joy4way">.
            string inputControl = GetAttributeValue(inputElement, "control");
            if (!string.IsNullOrWhiteSpace(inputControl))
            {
                entry.Controls.Add(inputControl);
            }

            foreach (XElement controlElement in inputElement.Elements().Where(element => NameEquals(element, "control")))
            {
                string controlType = GetAttributeValue(controlElement, "type");
                if (!string.IsNullOrWhiteSpace(controlType) && !entry.Controls.Contains(controlType))
                {
                    entry.Controls.Add(controlType);
                }

                // Newer MAME XML counts buttons per <control buttons=""> instead of on <input>.
                if (inputElement.Attribute("buttons") is null)
                {
                    entry.ButtonCount = Math.Max(entry.ButtonCount, GetAttributeIntValue(controlElement, "buttons", 0));
                }
            }
        }

        XElement? driverElement = gameElement.Elements().FirstOrDefault(element => NameEquals(element, "driver"));
        if (driverElement is not null)
        {
            entry.DriverStatus = GetAttributeValue(driverElement, "status");
            if (string.IsNullOrWhiteSpace(entry.DriverStatus))
            {
                entry.DriverStatus = GetAttributeValue(driverElement, "emulation");
            }

            entry.ColorStatus = GetAttributeValue(driverElement, "color");
            entry.SoundStatus = GetAttributeValue(driverElement, "sound");

            // Newer MAME dropped <driver color/sound> for <feature type="..." status|overall="unemulated|imperfect">.
            // Map that back onto the old good/imperfect/preliminary scale so filters work across MAME versions.
            if (driverElement.Attribute("sound") is null)
            {
                entry.SoundStatus = IsTruthy(GetAttributeValue(driverElement, "nosoundhardware"))
                    ? "none"
                    : GetFeatureStatus(gameElement, "sound");
            }

            if (driverElement.Attribute("color") is null)
            {
                string paletteStatus = GetFeatureStatus(gameElement, "palette");
                string graphicsStatus = GetFeatureStatus(gameElement, "graphics");
                entry.ColorStatus = paletteStatus == "preliminary" || graphicsStatus == "preliminary" ? "preliminary"
                    : paletteStatus == "imperfect" || graphicsStatus == "imperfect" ? "imperfect"
                    : "good";
            }
        }

        return new GameRecord(entry)
        {
            FullDescription = normalizedFull,
            StrippedDescription = stripped,
            Priority = DeterminePriority(versionText),
            YearText = yearText,
            VersionText = versionText,
            IsBios = IsTruthy(GetAttributeValue(gameElement, "isbios")) || IsTruthy(GetAttributeValue(gameElement, "isdevice")),
            IsDevice = IsTruthy(GetAttributeValue(gameElement, "isdevice")),
            IsMechanical = IsTruthy(GetAttributeValue(gameElement, "ismechanical")),
            Runnable = !GetAttributeValue(gameElement, "runnable").Equals("no", StringComparison.OrdinalIgnoreCase),
            HasSoftwareList = gameElement.Elements().Any(element => NameEquals(element, "softwarelist")),
            Incomplete = driverElement is not null && IsTruthy(GetAttributeValue(driverElement, "incomplete")),
            NoSoundHardware = driverElement is not null && IsTruthy(GetAttributeValue(driverElement, "nosoundhardware")),
            Emulation = driverElement is null ? string.Empty : GetAttributeValue(driverElement, "emulation"),
            IsClone = !string.IsNullOrWhiteSpace(entry.CloneOf),
            Players = players,
            Coins = coins,
            GameplayMnop = players,
            GameplayNosp = players,
            SourceFile = GetAttributeValue(gameElement, "sourcefile"),
            RomOf = GetAttributeValue(gameElement, "romof"),
            HasChd = gameElement.Elements().Any(element => NameEquals(element, "disk")),
            SaveState = driverElement is null ? string.Empty : GetAttributeValue(driverElement, "savestate"),
            GameDataFlipScreen = driverElement is null ? string.Empty : GetAttributeValue(driverElement, "flip_screen")
        };
    }

    private int DeterminePriority(string versionText)
    {
        if (string.IsNullOrWhiteSpace(versionText))
        {
            return 0;
        }

        string trimmed = versionText.TrimStart();
        if (trimmed.StartsWith("US", StringComparison.OrdinalIgnoreCase))
        {
            return _config.UsVersionPriority;
        }

        if (trimmed.StartsWith("World", StringComparison.OrdinalIgnoreCase))
        {
            return _config.WorldVersionPriority;
        }

        if (trimmed.StartsWith("Japan", StringComparison.OrdinalIgnoreCase))
        {
            return _config.JapanVersionPriority;
        }

        if (trimmed.StartsWith("Euro", StringComparison.OrdinalIgnoreCase))
        {
            return _config.EuroVersionPriority;
        }

        return 0;
    }

    private bool RomExists(string romName)
    {
        string[] romDirectories = _config.RomPath
            .Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        foreach (string romDirectory in romDirectories)
        {
            string relativeCandidate = Path.Combine(romDirectory, romName + _config.RomExtension);
            if (File.Exists(relativeCandidate))
            {
                return true;
            }

            if (!Path.IsPathRooted(relativeCandidate))
            {
                string mameRelative = Path.Combine(_config.MamePath, relativeCandidate);
                if (File.Exists(mameRelative))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // -working_arcade_only: keep only records that also pass the arcade filter (filters/arcade_working.flt by
    // default), on top of the category's own filter, whose sort order is kept. Returns null if it is missing.
    private List<GameRecord>? ApplyArcadeFilter(List<GameRecord> records)
    {
        string filterPath = ResolvePathWithMameFallback(_config.ArcadeFilterFilename);
        if (!File.Exists(filterPath))
        {
            Error($"Arcade filter {_config.ArcadeFilterFilename} was not found; it is required by -working_arcade_only");
            return null;
        }

        if (!_config.UseCatver)
        {
            Warn("-working_arcade_only without -use_catver: computers, consoles and other non-arcade machines can only be recognized from MAME's XML flags, so some will remain");
        }

        SqlQuery query = SqlFilterParser.Parse(File.ReadAllText(filterPath));
        List<GameRecord> kept = query.WhereExpression is null
            ? [.. records]
            : records.Where(record => query.WhereExpression.Evaluate(record)).ToList();
        Info($"Fully working arcade games only ({filterPath}): kept {kept.Count} of {records.Count} game(s)");
        return kept;
    }

    private List<GameRecord> ApplyFilter(List<GameRecord> records)
    {
        string queryText;
        if (!FileExistsWithMameFallback(_config.FilterFilename))
        {
            Info($"Filter file {_config.FilterFilename} not found; no filtering will be applied");
            queryText = "select * from gamedata;";
        }
        else
        {
            string filterPath = ResolvePathWithMameFallback(_config.FilterFilename);
            queryText = File.ReadAllText(filterPath);
        }

        SqlQuery query = SqlFilterParser.Parse(queryText);

        List<GameRecord> filtered = query.WhereExpression is null
            ? [.. records]
            : records.Where(record => query.WhereExpression.Evaluate(record)).ToList();

        if (query.OrderClauses.Count > 0)
        {
            filtered.Sort((left, right) => CompareByOrder(left, right, query.OrderClauses));
        }

        return filtered;
    }

    private static int CompareByOrder(GameRecord left, GameRecord right, IReadOnlyList<SqlOrderClause> clauses)
    {
        foreach (SqlOrderClause clause in clauses)
        {
            int comparison = CompareField(left.GetField(clause.FieldName), right.GetField(clause.FieldName));
            if (comparison != 0)
            {
                return clause.Descending ? -comparison : comparison;
            }
        }

        return 0;
    }

    private static int CompareField(string left, string right)
    {
        if (TryParseDouble(left, out double leftNumber) && TryParseDouble(right, out double rightNumber))
        {
            return leftNumber.CompareTo(rightNumber);
        }

        return string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
    }

    private void WriteIntermediateFile(string filename, IEnumerable<GameRecord> records)
    {
        using StreamWriter writer = new(filename, false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        foreach (GameRecord record in records)
        {
            writer.WriteLine(record.ToIntermediateLine());
        }
    }

    private GameList BuildGameList(IReadOnlyList<GameRecord> records)
    {
        GameList list = new()
        {
            GameListFilename = Path.GetFileName(_config.OutputFilename),
            FilterFilename = Path.GetFileName(_config.FilterFilename),
            ListGenerationParameters = _config.KonfigParams,
            EmulatorName = _config.EmulatorName
        };

        foreach (GameRecord record in records)
        {
            GameEntry entry = record.Entry.Clone();
            entry.Description = _config.StripDescription ? record.StrippedDescription : record.FullDescription;
            entry.EmulatorFilename = _config.EmulatorName;

            if (_config.ForceUppercaseRomNames)
            {
                entry.GameName = entry.GameName.ToUpperInvariant();
                entry.CloneOf = entry.CloneOf.ToUpperInvariant();
            }

            if (_config.ForceLowercaseRomNames)
            {
                entry.GameName = entry.GameName.ToLowerInvariant();
                entry.CloneOf = entry.CloneOf.ToLowerInvariant();
            }

            if (FileUtil.MatchString(_config.FrontendName, "khameleon") && string.IsNullOrWhiteSpace(entry.CloneOf))
            {
                entry.CloneOf = entry.GameName;
            }

            list.Items.Add(entry);
        }

        return list;
    }

    private void WriteKhameleonList(GameList list, IReadOnlyList<GameRecord> records)
    {
        using StreamWriter writer = new(_config.OutputFilename, false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        writer.WriteLine("<GameList>");
        writer.WriteLine($"   <List_Filename>{EscapeXml(Path.GetFileName(_config.OutputFilename))}</List_Filename>");
        writer.WriteLine($"   <FilterFilename>{EscapeXml(Path.GetFileName(_config.FilterFilename))}</FilterFilename>");
        writer.WriteLine("   <Version>2</Version>");
        writer.WriteLine($"   <KonfigParams>{_config.KonfigParams}</KonfigParams>");

        for (int index = 0; index < list.Items.Count; index++)
        {
            GameEntry entry = list.Items[index];
            GameRecord source = records[index];
            string cloneOf = string.IsNullOrWhiteSpace(entry.CloneOf) ? entry.GameName : entry.CloneOf;
            string yearText = string.IsNullOrWhiteSpace(source.YearText) && entry.Year >= 0
                ? entry.Year.ToString(CultureInfo.InvariantCulture)
                : source.YearText;

            writer.WriteLine("   <Entry>");
            writer.WriteLine($"      <m_gamename>{EscapeXml(entry.GameName)}</m_gamename>");
            writer.WriteLine($"      <m_description>{EscapeXml(entry.Description)}</m_description>");
            writer.WriteLine($"      <m_manufacturer>{EscapeXml(entry.Manufacturer)}</m_manufacturer>");
            writer.WriteLine($"      <m_cloneof>{EscapeXml(cloneOf)}</m_cloneof>");
            writer.WriteLine($"      <m_catinfo>{EscapeXml(entry.CategoryInfo)}</m_catinfo>");
            writer.WriteLine($"      <year>{EscapeXml(yearText)}</year>");
            writer.WriteLine($"      <orientation>{EscapeXml(entry.Orientation)}</orientation>");
            writer.WriteLine($"      <screentype>{EscapeXml(entry.ScreenType)}</screentype>");
            writer.WriteLine($"      <xsize>{entry.XSize}</xsize>");
            writer.WriteLine($"      <ysize>{entry.YSize}</ysize>");
            writer.WriteLine("      <controls>");
            foreach (string control in entry.Controls)
            {
                writer.WriteLine("         <control>");
                writer.WriteLine($"            <ControlName>{EscapeXml(control)}</ControlName>");
                writer.WriteLine("         </control>");
            }

            writer.WriteLine("      </controls>");
            writer.WriteLine($"      <ButtonCount>{entry.ButtonCount}</ButtonCount>");
            writer.WriteLine($"      <NOSP>{source.GameplayNosp}</NOSP>");
            writer.WriteLine($"      <MNOP>{source.GameplayMnop}</MNOP>");
            writer.WriteLine($"      <Gameplay>{EscapeXml(entry.GamePlay)}</Gameplay>");
            writer.WriteLine($"      <ControlLayout>{EscapeXml(entry.ControlLayout)}</ControlLayout>");
            writer.WriteLine($"      <DriverStatus>{EscapeXml(entry.DriverStatus)}</DriverStatus>");
            writer.WriteLine($"      <ColorStatus>{EscapeXml(entry.ColorStatus)}</ColorStatus>");
            writer.WriteLine($"      <SoundStatus>{EscapeXml(entry.SoundStatus)}</SoundStatus>");
            writer.WriteLine($"      <Emulator>{EscapeXml(entry.EmulatorFilename)}</Emulator>");
            writer.WriteLine($"      <RomParms>{EscapeXml(entry.RomParameters)}</RomParms>");
            writer.WriteLine("   </Entry>");
        }

        writer.WriteLine("</GameList>");
    }

    private void WriteHyperspinList(GameList list, IReadOnlyList<GameRecord> records)
    {
        using StreamWriter writer = new(_config.OutputFilename, false, Encoding.Latin1);

        writer.WriteLine("<?xml version=\"1.0\" encoding=\"iso-8859-1\"?>");
        writer.WriteLine("<menu>");

        for (int index = 0; index < list.Items.Count; index++)
        {
            GameEntry entry = list.Items[index];
            GameRecord source = records[index];
            string yearText = string.IsNullOrWhiteSpace(source.YearText) && entry.Year >= 0
                ? entry.Year.ToString(CultureInfo.InvariantCulture)
                : source.YearText;

            writer.WriteLine($"   <game name=\"{EscapeXml(entry.GameName)}\">");
            writer.WriteLine($"      <description>{EscapeXml(entry.Description)}</description>");
            writer.WriteLine($"      <cloneof>{EscapeXml(entry.CloneOf)}</cloneof>");
            writer.WriteLine($"      <manufacturer>{EscapeXml(entry.Manufacturer)}</manufacturer>");
            writer.WriteLine($"      <year>{EscapeXml(yearText)}</year>");
            writer.WriteLine("      <genre></genre>");
            writer.WriteLine("   </game>");
        }

        writer.WriteLine("</menu>");
    }

    private static (string FullDescription, string StrippedDescription, string VersionText) NormalizeDescriptions(string fullDescription)
    {
        string normalizedFull = CapitalizeFirst(fullDescription ?? string.Empty).TrimEnd();
        string stripped = normalizedFull;
        string version = string.Empty;

        int parenIndex = stripped.IndexOf('(');
        if (parenIndex >= 0)
        {
            version = stripped[(parenIndex + 1)..];
            stripped = stripped[..parenIndex];
        }

        int slashIndex = stripped.IndexOf('/');
        if (slashIndex > 2)
        {
            stripped = stripped[..slashIndex];
        }

        stripped = CapitalizeFirst(stripped).TrimEnd();
        return (normalizedFull, stripped, version);
    }

    private bool FileExistsWithMameFallback(string path)
    {
        if (File.Exists(path))
        {
            return true;
        }

        if (Path.IsPathRooted(path))
        {
            return false;
        }

        return File.Exists(Path.Combine(_config.MamePath, path));
    }

    private string ResolvePathWithMameFallback(string path)
    {
        if (File.Exists(path))
        {
            return path;
        }

        string mameRelative = Path.Combine(_config.MamePath, path);
        return File.Exists(mameRelative) ? mameRelative : path;
    }

    private static bool IsGameElement(XElement element)
        => NameEquals(element, "game") || NameEquals(element, "machine");

    private static bool NameEquals(XElement element, string name)
        => string.Equals(element.Name.LocalName, name, StringComparison.OrdinalIgnoreCase);

    private static string GetAttributeValue(XElement element, string name)
        => element.Attribute(name)?.Value.Trim() ?? string.Empty;

    private static string GetChildValue(XElement parent, string childName)
    {
        XElement? child = parent.Elements().FirstOrDefault(element => NameEquals(element, childName));
        return child?.Value.Trim() ?? string.Empty;
    }

    private static int GetAttributeIntValue(XElement element, string name, int fallback)
    {
        string value = GetAttributeValue(element, name);
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : fallback;
    }

    // Worst status of a <feature type="..."> as good/imperfect/preliminary; "overall" is set when the problem
    // comes from a device the machine uses rather than the machine's own driver.
    private static string GetFeatureStatus(XElement gameElement, string featureType)
    {
        string worst = "good";
        foreach (XElement feature in gameElement.Elements().Where(element => NameEquals(element, "feature")))
        {
            if (!GetAttributeValue(feature, "type").Equals(featureType, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (string status in new[] { GetAttributeValue(feature, "status"), GetAttributeValue(feature, "overall") })
            {
                if (status.Equals("unemulated", StringComparison.OrdinalIgnoreCase))
                {
                    return "preliminary";
                }

                if (status.Equals("imperfect", StringComparison.OrdinalIgnoreCase))
                {
                    worst = "imperfect";
                }
            }
        }

        return worst;
    }

    private static bool IsTruthy(string value)
        => value.Equals("1", StringComparison.OrdinalIgnoreCase)
           || value.Equals("yes", StringComparison.OrdinalIgnoreCase)
           || value.Equals("true", StringComparison.OrdinalIgnoreCase);

    private static bool TryParseDouble(string value, out double parsed)
        => double.TryParse(value, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out parsed);

    private static string CapitalizeFirst(string value)
    {
        if (string.IsNullOrEmpty(value) || !char.IsLower(value[0]))
        {
            return value;
        }

        return char.ToUpperInvariant(value[0]) + value[1..];
    }

    private static string EscapeXml(string value)
        => SecurityElement.Escape(value) ?? string.Empty;

    private static void TryDeleteFile(string filename)
    {
        if (File.Exists(filename))
        {
            File.Delete(filename);
        }
    }

    private void Info(string message)
    {
        Log(message);
        if (!_config.Silent)
        {
            Console.WriteLine(message);
        }
    }

    private void Trace(string message)
    {
        Log(message);
        if (_config.Verbose && !_config.Silent)
        {
            Console.WriteLine(message);
        }
    }

    private void Warn(string message)
    {
        Log("Warning: " + message);
        if (!_config.Silent)
        {
            Console.Error.WriteLine("Warning: " + message);
        }
    }

    private void Error(string message)
    {
        Log("Error: " + message);
        Console.Error.WriteLine("Error: " + message);
    }

    private void Log(string message)
        => _logLines.Add($"[{DateTime.Now:O}] {message}");

    private void SaveLog()
    {
        if (!_config.WriteLog)
        {
            return;
        }

        try
        {
            File.WriteAllLines("listgen.log", _logLines, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
        catch
        {
            // best-effort logging only
        }
    }
}
