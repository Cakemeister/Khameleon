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
using System.CommandLine;
using System.CommandLine.Parsing;
using System.Text;

using Khameleon.LibCore.Games;
using Khameleon.LibCore.IO;

namespace ListGen;

internal sealed class ListGenOptionException(string message) : Exception(message);

internal sealed class ListGenOptionParser
{
    private static readonly OptionDefinition[] Definitions =
    [
        new("output", "output.txt", false, false, "output filename"),
        new("secondary_output", string.Empty, false, false, "secondary output filename"),
        new("filter", "filter.flt", false, false, "filter SQL filename"),
        new("frontend", "khameleon", false, false, "frontend name"),
        new("emuname", "MAME", false, false, "emulator name"),
        new("category_name", string.Empty, false, false, "category name"),
        new("category_image", string.Empty, false, false, "category image"),
        new("verbose", "0", true, false, "verbose screen output"),
        new("debug", "0", true, false, "additional debugging screen output"),
        new("strip_description", "0", true, false, "strip extra text from game descriptions"),
        new("us_version_priority", "0", false, false, "set priority of US versions"),
        new("world_version_priority", "0", false, false, "set priority of World versions"),
        new("japan_version_priority", "0", false, false, "set priority of Japan versions"),
        new("euro_version_priority", "0", false, false, "set priority of Euro versions"),
        new("silent", "0", true, false, "no screen output at all"),
        new("log", "0", true, false, "write listgen.log"),
        new("reuse_mame_data", "0", true, false, "reuse generated MAME data"),
        new("use_clones", "0", true, false, "include clones in list"),
        new("unique", "0", true, false, "include only unique games"),
        new("audit_roms", "0", true, false, "remove games with missing ROM files"),
        new("rompath", Path.Combine("..", "mame", "roms"), false, false, "set ROM path"),
        new("romext", ".zip", false, false, "set ROM extension"),
        new("mamepath", Path.Combine("..", "mame"), false, false, "set MAME path"),
        new("mamename", LaunchCommand.DefaultMameExecutable, false, false, "set MAME executable name"),
        new("catverpath", "data", false, false, "path for catver.ini"),
        new("controlspath", "data", false, false, "path for controls.xml"),
        new("merge_descriptions", "1", true, false, "merge games that share a description, keeping the preferred version"),
        new("use_catver", "0", true, false, "read catver.ini categories from catverpath"),
        new("use_controls", "0", true, false, "read controls.xml from controlspath"),
        new("working_arcade_only", "0", true, false, "include only fully working arcade games (applies arcade_filter)"),
        new("arcade_filter", Path.Combine("filters", "arcade_working.flt"), false, false, "filter used by working_arcade_only"),
        new("gameplaypath", ".", false, false, "path for gameplay.ini"),
        new("nplayerspath", ".", false, false, "path for nplayers.ini"),
        new("input", "listxml.txt", false, false, "input XML filename"),
        new("showusage", "0", false, true, "show usage", aliases: ["su"]),
        new("showversion", "0", false, true, "show version", aliases: ["sv"]),
        new("boundary_path", ".", false, false, "path for boundary file"),
        new("boundary_file", "boundary.txt", false, false, "boundary filename"),
        new("dat_filename", string.Empty, false, false, "dat filename"),
        new("xml_filename", string.Empty, false, false, "xml filename"),
        new("konfig_params", "0", false, false, "parameters passed by konfig"),
        new("force_uppercase_romnames", "0", true, false, "force upper case rom names"),
        new("force_lowercase_romnames", "0", true, false, "force lower case rom names"),
        new("skip_final_step", "0", true, false, "use SQL result file as final output")
    ];

    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);

    public ListGenOptionParser()
    {
        foreach (OptionDefinition definition in Definitions)
        {
            _values[definition.Name] = definition.DefaultValue;
        }
    }

    public void ParseCommandLine(string[] args, bool strictUnknown)
    {
        RootCommand command = new("ListGen options")
        {
            TreatUnmatchedTokensAsErrors = strictUnknown
        };

        List<(OptionDefinition Definition, Option<string?> Option)> valueOptions = [];
        List<(OptionDefinition Definition, Option<bool> PositiveOption, Option<bool> NegativeOption)> flagOptions = [];
        foreach (OptionDefinition definition in Definitions)
        {
            if (definition.IsBoolean || definition.IsCommand)
            {
                Option<bool> positiveOption = CreateFlagOption(definition, negative: false);
                Option<bool> negativeOption = CreateFlagOption(definition, negative: true);
                command.Add(positiveOption);
                command.Add(negativeOption);
                flagOptions.Add((definition, positiveOption, negativeOption));
                continue;
            }

            Option<string?> valueOption = CreateValueOption(definition);
            command.Add(valueOption);
            valueOptions.Add((definition, valueOption));
        }

        ParseResult result = command.Parse(args, new ParserConfiguration { EnablePosixBundling = false });
        if (result.Errors.Count > 0)
        {
            throw new ListGenOptionException(string.Join("; ", result.Errors.Select(static error => error.Message)));
        }

        foreach ((OptionDefinition definition, Option<string?> option) in valueOptions)
        {
            if (WasProvided(result, option))
            {
                _values[definition.Name] = CleanValue(result.GetValue(option) ?? string.Empty);
            }
        }

        foreach ((OptionDefinition definition, Option<bool> positiveOption, Option<bool> negativeOption) in flagOptions)
        {
            if (WasProvided(result, positiveOption))
            {
                _values[definition.Name] = result.GetValue(positiveOption) ? "1" : "0";
            }

            if (WasProvided(result, negativeOption))
            {
                _values[definition.Name] = result.GetValue(negativeOption) ? "0" : "1";
            }
        }
    }

    public void ParseIniFile(string fileName, Action<string> warn)
    {
        if (!File.Exists(fileName))
        {
            return;
        }

        foreach (string line in File.ReadLines(fileName))
        {
            int index = 0;
            while (index < line.Length && char.IsWhiteSpace(line[index]))
            {
                index++;
            }

            if (index >= line.Length || line[index] == '#')
            {
                continue;
            }

            int nameStart = index;
            while (index < line.Length && !char.IsWhiteSpace(line[index]))
            {
                index++;
            }

            if (index >= line.Length)
            {
                warn($"Invalid line in INI: {line}");
                continue;
            }

            string optionName = line[nameStart..index];
            while (index < line.Length && char.IsWhiteSpace(line[index]))
            {
                index++;
            }

            string optionData = index < line.Length ? line[index..] : string.Empty;
            bool inQuotes = false;
            StringBuilder builder = new(optionData.Length);
            foreach (char ch in optionData)
            {
                if (ch == '"')
                {
                    inQuotes = !inQuotes;
                }

                if (ch == '#' && !inQuotes)
                {
                    break;
                }

                builder.Append(ch);
            }

            OptionDefinition? definition = FindDefinition(optionName, isCommandLine: false);
            if (definition is null)
            {
                warn($"Unknown option in INI: {optionName}");
                continue;
            }

            _values[definition.Name] = CleanValue(builder.ToString());
        }
    }
    public ListGenConfiguration BuildConfiguration()
    {
        return new ListGenConfiguration
        {
            InputFilename = GetPath("input"),
            OutputFilename = GetPath("output"),
            FilterFilename = GetPath("filter"),
            FrontendName = GetString("frontend"),
            EmulatorName = GetString("emuname"),
            Verbose = GetBool("verbose"),
            Debug = GetBool("debug"),
            StripDescription = GetBool("strip_description"),
            UsVersionPriority = GetInt("us_version_priority"),
            WorldVersionPriority = GetInt("world_version_priority"),
            JapanVersionPriority = GetInt("japan_version_priority"),
            EuroVersionPriority = GetInt("euro_version_priority"),
            Silent = GetBool("silent"),
            WriteLog = GetBool("log"),
            MamePath = GetPath("mamepath"),
            MameName = GetString("mamename"),
            ReuseMameData = GetBool("reuse_mame_data"),
            UseClones = GetBool("use_clones"),
            Unique = GetBool("unique"),
            AuditRoms = GetBool("audit_roms"),
            RomPath = GetPath("rompath"),
            RomExtension = GetString("romext"),
            CatVerPath = GetPath("catverpath"),
            ControlsPath = GetPath("controlspath"),
            MergeDescriptions = GetBool("merge_descriptions"),
            UseCatver = GetBool("use_catver"),
            UseControls = GetBool("use_controls"),
            WorkingArcadeOnly = GetBool("working_arcade_only"),
            ArcadeFilterFilename = GetPath("arcade_filter"),
            GameplayPath = GetPath("gameplaypath"),
            NPlayersPath = GetPath("nplayerspath"),
            BoundaryPath = GetPath("boundary_path"),
            BoundaryFilename = GetString("boundary_file"),
            ForceUppercaseRomNames = GetBool("force_uppercase_romnames"),
            ForceLowercaseRomNames = GetBool("force_lowercase_romnames"),
            SkipFinalStep = GetBool("skip_final_step"),
            CategoryName = GetString("category_name"),
            CategoryImage = GetString("category_image"),
            KonfigParams = GetInt("konfig_params"),
            DatFilename = GetPath("dat_filename"),
            XmlFilename = GetPath("xml_filename"),
            ShowUsage = GetBool("showusage"),
            ShowVersion = GetBool("showversion"),
            SecondaryOutput = GetPath("secondary_output")
        };
    }

    public void WriteUsage(TextWriter writer)
    {
        writer.WriteLine("Options:");
        foreach (OptionDefinition definition in Definitions)
        {
            writer.WriteLine($"{definition.Name,-25} {definition.DefaultValue}");
        }
    }

    public void WriteResolvedOptions(TextWriter writer)
    {
        foreach (OptionDefinition definition in Definitions)
        {
            writer.WriteLine($"{definition.Name,-25} {GetString(definition.Name)}");
        }
    }

    private OptionDefinition? FindDefinition(string optionName, bool isCommandLine)
    {
        bool hasNoPrefix = isCommandLine && optionName.StartsWith("no", StringComparison.OrdinalIgnoreCase);
        string compareName = hasNoPrefix ? optionName[2..] : optionName;

        foreach (OptionDefinition definition in Definitions)
        {
            if (definition.Matches(compareName))
            {
                return definition;
            }
        }

        return null;
    }

    private static Option<string?> CreateValueOption(OptionDefinition definition)
    {
        string[] aliases = BuildCommandLineAliases(definition, negative: false);
        return new Option<string?>(aliases[0], aliases[1..])
        {
            Description = definition.Description,
            Arity = ArgumentArity.ExactlyOne
        };
    }

    private static Option<bool> CreateFlagOption(OptionDefinition definition, bool negative)
    {
        string[] aliases = BuildCommandLineAliases(definition, negative);
        return new Option<bool>(aliases[0], aliases[1..])
        {
            Description = negative ? $"disable {definition.Description}" : definition.Description
        };
    }

    private static string[] BuildCommandLineAliases(OptionDefinition definition, bool negative)
    {
        HashSet<string> aliases = new(StringComparer.OrdinalIgnoreCase);
        foreach (string name in definition.Names)
        {
            AddAliasVariants(aliases, negative ? "no" + name : name);
            string hyphenatedName = name.Replace('_', '-');
            if (!string.Equals(hyphenatedName, name, StringComparison.Ordinal))
            {
                AddAliasVariants(aliases, negative ? "no-" + hyphenatedName : hyphenatedName);
            }
        }

        return [.. aliases];
    }

    private static void AddAliasVariants(HashSet<string> aliases, string token)
    {
        aliases.Add("--" + token);
        aliases.Add("-" + token);
    }

    private static bool WasProvided(ParseResult result, Option option)
        => result.GetResult(option) is { Implicit: false };

    private static string CleanValue(string value)
    {
        string trimmed = value.Trim();
        if (trimmed.Length >= 2 && trimmed[0] == '"' && trimmed[^1] == '"')
        {
            return trimmed[1..^1];
        }

        return trimmed;
    }

    // Paths in listgen.ini and on the command line may use either separator and the placeholders .emu files use
    // ({emulators}, {data}, ~); relative paths stay relative to the working folder.
    private string GetPath(string name)
        => ConfiguredPath.ExpandPath(GetString(name), Directory.GetCurrentDirectory());

    private string GetString(string name)
        => _values.TryGetValue(name, out string? value) ? value : string.Empty;

    private bool GetBool(string name)
    {
        string raw = GetString(name);
        if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int numeric))
        {
            return numeric != 0;
        }

        return raw.Equals("true", StringComparison.OrdinalIgnoreCase)
               || raw.Equals("yes", StringComparison.OrdinalIgnoreCase)
               || raw.Equals("on", StringComparison.OrdinalIgnoreCase);
    }

    private int GetInt(string name)
    {
        string raw = GetString(name);
        return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
            ? parsed
            : 0;
    }

    private sealed class OptionDefinition
    {
        private readonly HashSet<string> _names;

        public OptionDefinition(string name, string defaultValue, bool isBoolean, bool isCommand, string description, string[]? aliases = null)
        {
            Name = name;
            DefaultValue = defaultValue;
            IsBoolean = isBoolean;
            IsCommand = isCommand;
            Description = description;

            _names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { name };
            if (aliases is not null)
            {
                foreach (string alias in aliases)
                {
                    _names.Add(alias);
                }
            }
        }

        public string Name { get; }

        public string DefaultValue { get; }

        public bool IsBoolean { get; }

        public bool IsCommand { get; }

        public string Description { get; }

        public IEnumerable<string> Names => _names;

        public bool Matches(string name)
            => _names.Contains(name);
    }
}
