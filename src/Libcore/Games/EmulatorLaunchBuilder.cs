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
using System.Text;
using Khameleon.LibCore.IO;

namespace Khameleon.LibCore.Games;

public static class EmulatorLaunchBuilder
{
    public static bool TryBuildLaunchRequest(
        string appRoot,
        Emulator emulator,
        GameEntry gameEntry,
        out EmulatorLaunchRequest request,
        out string error)
    {
        request = EmulatorLaunchRequest.Empty;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(appRoot))
        {
            error = "Application root path is not configured.";
            return false;
        }

        if (emulator is null)
        {
            error = "Emulator data is not available.";
            return false;
        }

        if (gameEntry is null)
        {
            error = "Selected game entry is not available.";
            return false;
        }

        LaunchCommand? launchCommand = emulator.LaunchCommands.FirstOrDefault();
        if (launchCommand is null)
        {
            error = "Emulator has no launch command.";
            return false;
        }

        string romName = (gameEntry.GameName ?? string.Empty).Trim();
        string romPath = ResolveRomPath(appRoot, emulator.RomPaths);
        string romExtension = (emulator.RomExtension ?? string.Empty).Trim();
        string romParameters = (gameEntry.RomParameters ?? string.Empty).Trim();

        // The emulator's folder (ExePath) and program (ExeName). Either may use placeholders such as {emulators};
        // ExecutableLocator falls back to PATH when the folder does not hold the program or cannot be used here.
        string folderValue = ConfiguredPath.ExpandPath(
            ResolvePrimaryPartValue(appRoot, launchCommand.DirPart, romName, romPath, romExtension, romParameters),
            appRoot);
        string configuredFolder = folderValue.Length == 0
            ? Path.GetFullPath(appRoot)
            : IsUsablePath(folderValue) ? MakeAbsolutePath(appRoot, folderValue) : folderValue;

        string executableValue = ConfiguredPath.ExpandPath(
            ResolvePrimaryPartValue(appRoot, launchCommand.AppPart, romName, romPath, romExtension, romParameters),
            appRoot);
        if (string.IsNullOrWhiteSpace(executableValue))
        {
            error = $"Launch command does not define an emulator executable (AppPartType={launchCommand.AppPart.PartType}, AppPartData='{launchCommand.AppPart.PartData ?? string.Empty}').";
            return false;
        }

        if (!ExecutableLocator.TryResolve(executableValue, configuredFolder, out string executablePath, out string locateError))
        {
            error = locateError;
            return false;
        }

        // Run in the configured folder when it exists; otherwise (a program found on PATH) in the program's own.
        string workingDirectory = CaseInsensitivePath.TryResolveDirectory(configuredFolder, out string existingFolder)
            ? existingFolder
            : Path.GetDirectoryName(executablePath) ?? Path.GetFullPath(appRoot);

        LaunchTokenContext tokenContext = new(
            appRoot,
            workingDirectory,
            Path.GetFileName(executablePath),
            romName,
            romPath,
            romExtension,
            romParameters);

        StringBuilder argumentsBuilder = new();
        foreach (LaunchPart launchPart in launchCommand.ParmParts)
        {
            argumentsBuilder.Append(ResolveLaunchPartValue(launchPart, tokenContext));
        }

        string arguments = argumentsBuilder.ToString().Trim();
        request = new EmulatorLaunchRequest(
            executablePath,
            workingDirectory,
            arguments,
            launchCommand.Wait && launchCommand.ExitDelay is null)
        {
            ExitDelay = launchCommand.ExitDelay
        };
        return true;
    }

    // The first configured ROM folder that exists, else the first one this machine can use at all.
    private static string ResolveRomPath(string appRoot, IEnumerable<string> configuredRomPaths)
    {
        string? firstUsable = null;
        foreach (string configuredPath in configuredRomPaths)
        {
            if (string.IsNullOrWhiteSpace(configuredPath))
            {
                continue;
            }

            string[] candidates = configuredPath.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (string candidate in candidates)
            {
                if (string.IsNullOrWhiteSpace(candidate))
                {
                    continue;
                }

                string expanded = ConfiguredPath.ExpandPath(candidate, appRoot);
                if (!IsUsablePath(expanded))
                {
                    continue;
                }

                string fullPath = MakeAbsolutePath(appRoot, expanded);
                if (string.IsNullOrWhiteSpace(fullPath))
                {
                    continue;
                }

                if (CaseInsensitivePath.TryResolveDirectory(fullPath, out string existing))
                {
                    return existing;
                }

                firstUsable ??= fullPath;
            }
        }

        return firstUsable ?? string.Empty;
    }

    // False for a value this machine cannot use: {emulators} with no emulators folder configured, or a Windows
    // drive path on Linux/macOS.
    private static bool IsUsablePath(string expandedValue)
        => !ConfiguredPath.HasUnresolvedEmulatorsFolder(expandedValue) && !ConfiguredPath.IsForeignDrivePath(expandedValue);

    private static string ResolvePrimaryPartValue(
        string appRoot,
        LaunchPart launchPart,
        string romName,
        string romPath,
        string romExtension,
        string romParameters)
    {
        LaunchTokenContext tokenContext = new(
            appRoot,
            string.Empty,
            string.Empty,
            romName,
            romPath,
            romExtension,
            romParameters);

        string configuredValue = ExpandTemplateTokens(launchPart.PartData ?? string.Empty, tokenContext).Trim();
        if ((launchPart.PartType is LaunchPartType.ExeName or LaunchPartType.ExePath) &&
            !string.IsNullOrWhiteSpace(configuredValue))
        {
            return TrimWrappingQuotes(configuredValue);
        }

        string resolved = ResolveLaunchPartValue(launchPart, tokenContext).Trim();
        if (string.IsNullOrWhiteSpace(resolved) && !string.IsNullOrWhiteSpace(configuredValue))
        {
            resolved = configuredValue;
        }

        return TrimWrappingQuotes(resolved);
    }

    private static string ResolveLaunchPartValue(LaunchPart launchPart, LaunchTokenContext context)
    {
        string partData = launchPart.PartData ?? string.Empty;
        return launchPart.PartType switch
        {
            LaunchPartType.ExeName => context.ExecutableName,
            LaunchPartType.ExePath => context.WorkingDirectory,
            LaunchPartType.RomName => context.RomName,
            LaunchPartType.RomPath => context.RomPath,
            LaunchPartType.RomExt => context.RomExtension,
            LaunchPartType.Literal => ExpandTemplateTokens(partData, context),
            LaunchPartType.RomParms => context.RomParameters,
            LaunchPartType.Space => " ",
            _ => ExpandTemplateTokens(partData, context)
        };
    }

    private static string ExpandTemplateTokens(string text, LaunchTokenContext context)
    {
        string resolved = text ?? string.Empty;
        resolved = ReplaceToken(resolved, "($EXENAME)", context.ExecutableName);
        resolved = ReplaceToken(resolved, "($EXEPATH)", context.WorkingDirectory);
        resolved = ReplaceToken(resolved, "($ROMNAME)", context.RomName);
        resolved = ReplaceToken(resolved, "($ROMPATH)", context.RomPath);
        resolved = ReplaceToken(resolved, "($ROMEXT)", context.RomExtension);
        resolved = ReplaceToken(resolved, "($ROMPARMS)", context.RomParameters);
        resolved = ReplaceToken(resolved, "($SPACE)", " ");
        return ConfiguredPath.ExpandPlaceholders(resolved, context.AppRoot);
    }

    private static string ReplaceToken(string text, string token, string replacement)
    {
        return text.Replace(token, replacement ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    private static string MakeAbsolutePath(string appRoot, string value)
    {
        string trimmed = TrimWrappingQuotes((value ?? string.Empty).Trim());
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return string.Empty;
        }

        if (IsRootedPath(trimmed))
        {
            return Path.GetFullPath(trimmed);
        }

        return Path.GetFullPath(Path.Combine(appRoot, trimmed));
    }

    private static bool IsRootedPath(string path)
    {
        if (Path.IsPathRooted(path))
        {
            return true;
        }

        return path.Length >= 3
            && char.IsLetter(path[0])
            && path[1] == ':'
            && (path[2] == Path.DirectorySeparatorChar || path[2] == Path.AltDirectorySeparatorChar || path[2] == '\\' || path[2] == '/');
    }

    private static string TrimWrappingQuotes(string value)
    {
        string trimmed = value.Trim();
        if (trimmed.Length >= 2 &&
            trimmed.StartsWith("\"", StringComparison.Ordinal) &&
            trimmed.EndsWith("\"", StringComparison.Ordinal))
        {
            return trimmed[1..^1].Trim();
        }

        return trimmed;
    }

    private readonly record struct LaunchTokenContext(
        string AppRoot,
        string WorkingDirectory,
        string ExecutableName,
        string RomName,
        string RomPath,
        string RomExtension,
        string RomParameters);
}
