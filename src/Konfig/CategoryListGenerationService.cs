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
using System.Text;
using Khameleon.LibCore.Games;
using Khameleon.LibCore.IO;

namespace Konfig;

internal sealed class CategoryListGenerationService
{
    private const string DefaultCategoryFilterText = "select * from gamedata;";

    private readonly KonfigState _state;

    public CategoryListGenerationService(KonfigState state)
    {
        _state = state;
    }

    public CategoryListGenerationResult Generate(GameCategory category)
    {
        CategoryListGenerationResult result = new();
        try
        {
            string normalizedCategoryFile = NormalizeFileName(category.CategoryFilename, ".kat", "new.kat");
            Emulator emulator = FindEmulatorForCategory(normalizedCategoryFile);

            string categoryBaseName = Path.GetFileNameWithoutExtension(normalizedCategoryFile);
            if (string.IsNullOrWhiteSpace(categoryBaseName))
            {
                categoryBaseName = "newcategory";
            }

            string listFileName = NormalizeFileName(category.GameListFilename, ".lst", categoryBaseName + ".lst");
            string outputFilePath = Path.Combine(_state.ListDirectory, listFileName);
            string filterFileName = NormalizeFileName(category.FilterFilename, ".flt", categoryBaseName + ".flt");
            string filterFilePath = Path.Combine(_state.FilterDirectory, filterFileName);
            if (!File.Exists(filterFilePath))
            {
                Directory.CreateDirectory(_state.FilterDirectory);
                File.WriteAllText(filterFilePath, DefaultCategoryFilterText, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            }

            if (!TryResolveListGenLaunch(out string executableFile, out List<string> launchArguments))
            {
                result.Succeeded = false;
                result.Message = "ListGen executable could not be located.";
                result.OutputFile = outputFilePath;
                return result;
            }

            List<string> arguments = [];
            arguments.AddRange(launchArguments);
            arguments.Add("-frontend");
            arguments.Add("khameleon");
            arguments.Add("-output");
            arguments.Add(outputFilePath);
            arguments.Add("-filter");
            arguments.Add(filterFilePath);
            arguments.Add("-category_name");
            arguments.Add((category.CategoryName ?? string.Empty).Trim());
            arguments.Add("-category_image");
            arguments.Add((category.CategoryImageFilename ?? string.Empty).Trim());
            AddBooleanSwitch(arguments, "strip_description", category.StripDescriptions);
            AddBooleanSwitch(arguments, "use_clones", category.UseClones);
            AddBooleanSwitch(arguments, "unique", category.UniqueGames);
            AddBooleanSwitch(arguments, "audit_roms", category.AuditRoms);
            AddBooleanSwitch(arguments, "merge_descriptions", category.MergeDescriptions);
            AddBooleanSwitch(arguments, "use_catver", category.UseCatver);
            AddBooleanSwitch(arguments, "use_controls", category.UseControlsDat);
            AddBooleanSwitch(arguments, "working_arcade_only", category.WorkingArcadeOnly);
            arguments.Add("-konfig_params");
            arguments.Add("1");

            if (!string.IsNullOrWhiteSpace(emulator.EmulatorFilename))
            {
                arguments.Add("-emuname");
                arguments.Add(Path.GetFileName(emulator.EmulatorFilename.Trim()));
            }

            if (emulator.RomPaths.Count > 0)
            {
                // ListGen gets real folders: placeholders such as {emulators} resolved, relative paths made absolute.
                string romPath = string.Join(';', emulator.RomPaths
                    .SelectMany(static value => value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    .Select(value => ConfiguredPath.ExpandPath(value, _state.AppRoot))
                    .Where(static value => value.Length > 0 && !ConfiguredPath.HasUnresolvedEmulatorsFolder(value) && !ConfiguredPath.IsForeignDrivePath(value))
                    .Select(value => ConfiguredPath.MakeAbsolute(value, _state.AppRoot)));
                if (!string.IsNullOrWhiteSpace(romPath))
                {
                    arguments.Add("-rompath");
                    arguments.Add(romPath);
                }
            }

            if (!string.IsNullOrWhiteSpace(emulator.RomExtension))
            {
                arguments.Add("-romext");
                arguments.Add(emulator.RomExtension.Trim());
            }

            LaunchCommand? command = emulator.LaunchCommands.FirstOrDefault();
            string exePath = ConfiguredPath.ExpandPath(command?.DirPart.PartData, _state.AppRoot);
            string exeName = ConfiguredPath.ExpandPath(command?.AppPart.PartData, _state.AppRoot);
            string exeFolder = exePath.Length == 0 ? _state.AppRoot : ConfiguredPath.MakeAbsolute(exePath, _state.AppRoot);
            if (exeName.Length > 0 && ExecutableLocator.TryResolve(exeName, exeFolder, out string mameExecutable, out _))
            {
                exePath = Path.GetDirectoryName(mameExecutable) ?? exePath;
                exeName = Path.GetFileName(mameExecutable);
            }
            if (!string.IsNullOrWhiteSpace(exePath))
            {
                arguments.Add("-mamepath");
                arguments.Add(exePath.Trim());
            }

            if (!string.IsNullOrWhiteSpace(exeName))
            {
                arguments.Add("-mamename");
                arguments.Add(exeName.Trim());
            }

            AddOptionalDataFile(arguments, "-dat_filename", category.DatFilename);
            AddOptionalDataFile(arguments, "-xml_filename", category.XmlFilename);

            ProcessStartInfo startInfo = new()
            {
                FileName = executableFile,
                WorkingDirectory = _state.AppRoot,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            foreach (string argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            using Process process = Process.Start(startInfo)!;
            string standardOutput = process.StandardOutput.ReadToEnd();
            string standardError = process.StandardError.ReadToEnd();
            if (!process.WaitForExit(240000))
            {
                TryKill(process);
                result.Succeeded = false;
                result.ExitCode = -1;
                result.OutputFile = outputFilePath;
                result.Message = "List generation timed out.";
                result.StandardOutput = standardOutput;
                result.StandardError = standardError;
                return result;
            }

            result.ExitCode = process.ExitCode;
            result.OutputFile = outputFilePath;
            result.StandardOutput = standardOutput;
            result.StandardError = standardError;
            result.Succeeded = process.ExitCode == 0 && File.Exists(outputFilePath);
            result.Message = result.Succeeded ? "Game list generated." : "ListGen failed. See output details.";
            return result;
        }
        catch (Exception ex)
        {
            result.Succeeded = false;
            result.ExitCode = -1;
            result.Message = ex.Message;
            return result;
        }
    }

    private Emulator FindEmulatorForCategory(string normalizedCategoryFile)
    {
        foreach (string emulatorFile in _state.GetFiles("emulators"))
        {
            Emulator emulator = _state.LoadEmulator(emulatorFile);
            if (string.Equals(Path.GetFileName(emulator.CategoryFilename), normalizedCategoryFile, StringComparison.OrdinalIgnoreCase))
            {
                return emulator;
            }
        }

        string? fallback = _state.GetFiles("emulators").FirstOrDefault();
        return string.IsNullOrWhiteSpace(fallback) ? CreateDefaultEmulator() : _state.LoadEmulator(fallback);
    }

    private static Emulator CreateDefaultEmulator()
    {
        Emulator emulator = new()
        {
            EmulatorFilename = "new.emu",
            EmulatorDisplayName = "New Emulator",
            CategoryFilename = "allgames.kat",
            RomExtension = ".zip"
        };
        emulator.LaunchCommands.Add(new LaunchCommand
        {
            Title = "Launch Emulator",
            Wait = true,
            AppPart = new LaunchPart { PartType = LaunchPartType.ExeName, PartData = LaunchCommand.DefaultMameExecutable },
            DirPart = new LaunchPart { PartType = LaunchPartType.ExePath, PartData = "." }
        });
        return emulator;
    }

    private bool TryResolveListGenLaunch(out string executableFile, out List<string> launchArguments)
    {
        launchArguments = [];

        foreach (string executableCandidate in CandidatePaths("ListGen.exe", "ListGen"))
        {
            if (File.Exists(executableCandidate))
            {
                executableFile = executableCandidate;
                return true;
            }
        }

        foreach (string dllCandidate in CandidatePaths("ListGen.dll"))
        {
            if (File.Exists(dllCandidate))
            {
                executableFile = "dotnet";
                launchArguments.Add(dllCandidate);
                return true;
            }
        }

        foreach (string projectCandidate in CandidatePaths("ListGen.csproj"))
        {
            if (File.Exists(projectCandidate))
            {
                executableFile = "dotnet";
                launchArguments.Add("run");
                launchArguments.Add("--project");
                launchArguments.Add(projectCandidate);
                launchArguments.Add("--");
                return true;
            }
        }

        executableFile = string.Empty;
        return false;
    }

    private IEnumerable<string> CandidatePaths(params string[] fileNames)
    {
        string[] roots =
        [
            Path.Combine(_state.AppRoot, "src", "ListGen", "bin", "Debug", "net10.0"),
            Path.Combine(_state.AppRoot, "src", "ListGen", "bin", "Release", "net10.0"),
            Path.Combine(_state.AppRoot, "ListGen", "bin", "Debug", "net10.0"),
            Path.Combine(_state.AppRoot, "ListGen", "bin", "Release", "net10.0"),
            Path.Combine(_state.AppRoot, "ListGen"),
            Path.Combine(_state.AppRoot, "src", "ListGen")
        ];

        foreach (string root in roots)
        {
            foreach (string fileName in fileNames)
            {
                yield return Path.Combine(root, fileName);
            }
        }
    }

    private void AddOptionalDataFile(List<string> arguments, string switchName, string? value)
    {
        string text = (value ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        arguments.Add(switchName);
        string expanded = ConfiguredPath.ExpandPath(text, _state.AppRoot);
        arguments.Add(Path.IsPathRooted(expanded) ? expanded : Path.Combine(_state.DataDirectory, expanded));
    }

    // ListGen flags take no value: -name turns one on, -noname turns it off.
    private static void AddBooleanSwitch(List<string> arguments, string name, bool enabled)
    {
        arguments.Add(enabled ? "-" + name : "-no" + name);
    }

    private static string NormalizeFileName(string? value, string extension, string fallback)
    {
        string fileName = Path.GetFileName((value ?? string.Empty).Trim());
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = fallback;
        }

        return fileName.EndsWith(extension, StringComparison.OrdinalIgnoreCase) ? fileName : fileName + extension;
    }

    private static void TryKill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch
        {
        }
    }
}
