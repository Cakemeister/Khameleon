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
using Khameleon.LibCore.Configuration;

namespace Konfig;

internal sealed class SkinPreviewProcessService
{
    private static readonly object PreviewGate = new();
    private static Process? previewProcess;
    private static string stagedSkinPath = string.Empty;

    private readonly KonfigState _state;

    public SkinPreviewProcessService(KonfigState state)
    {
        _state = state;
    }

    public bool IsRunning
    {
        get
        {
            lock (PreviewGate)
            {
                return IsRunningNoLock();
            }
        }
    }

    public bool LaunchOrRefresh(string requestedSkinFileName, string skinContent, out string message)
    {
        message = string.Empty;
        if (string.IsNullOrWhiteSpace(skinContent))
        {
            message = "Skin content is required to launch preview.";
            return false;
        }

        if (!TryResolveKhameleonLaunch(out string executableFile, out List<string> launchArguments))
        {
            message = "Khameleon launch target could not be located.";
            return false;
        }

        string normalizedName = NormalizeSkinName(requestedSkinFileName);
        string stageBaseName = NormalizeStageBaseName(Path.GetFileNameWithoutExtension(normalizedName));
        Directory.CreateDirectory(_state.SkinDirectory);
        string newStagedSkinPath = Path.Combine(_state.SkinDirectory, $".konfig-preview-{stageBaseName}-{Guid.NewGuid():N}.skn");

        lock (PreviewGate)
        {
            if (IsRunningNoLock() && File.Exists(stagedSkinPath))
            {
                try
                {
                    File.WriteAllText(stagedSkinPath, skinContent, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                    message = "SDL preview refreshed.";
                    return true;
                }
                catch (Exception ex)
                {
                    message = $"Failed to refresh running preview: {ex.Message}";
                    return false;
                }
            }

            StopNoLock();
            CleanupStalePreviewSkinsNoLock();

            try
            {
                File.WriteAllText(newStagedSkinPath, skinContent, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                ProcessStartInfo startInfo = new()
                {
                    FileName = executableFile,
                    WorkingDirectory = _state.AppRoot,
                    UseShellExecute = false,
                    RedirectStandardOutput = false,
                    RedirectStandardError = false,
                    CreateNoWindow = true
                };

                foreach (string argument in launchArguments)
                {
                    startInfo.ArgumentList.Add(argument);
                }

                AddPreviewArguments(startInfo, Path.GetFileName(newStagedSkinPath), _state.Config);
                Process? process = Process.Start(startInfo);
                if (process is null)
                {
                    TryDeleteFile(newStagedSkinPath);
                    message = "Khameleon preview process did not start.";
                    return false;
                }

                process.EnableRaisingEvents = true;
                process.Exited += static (_, _) => CleanupPreviewSessionFiles();
                previewProcess = process;
                stagedSkinPath = newStagedSkinPath;
                message = $"SDL preview launched with {Path.GetFileName(newStagedSkinPath)}.";
                return true;
            }
            catch (Exception ex)
            {
                TryDeleteFile(newStagedSkinPath);
                message = $"Failed to launch skin preview: {ex.Message}";
                return false;
            }
        }
    }

    public string Stop()
    {
        lock (PreviewGate)
        {
            bool stopped = StopNoLock();
            return stopped ? "Skin preview process stopped." : "Skin preview process was not running.";
        }
    }

    private void AddPreviewArguments(ProcessStartInfo startInfo, string stagedSkinFileName, Params config)
    {
        startInfo.ArgumentList.Add("--windowmode");
        startInfo.ArgumentList.Add("windowed");
        startInfo.ArgumentList.Add("--resolution");
        startInfo.ArgumentList.Add($"{Math.Max(640, config.MainScreenXRes)}x{Math.Max(480, config.MainScreenYRes)}");
        startInfo.ArgumentList.Add("--preview");
        startInfo.ArgumentList.Add("--skin");
        startInfo.ArgumentList.Add(stagedSkinFileName);
        startInfo.ArgumentList.Add("--rom");
        startInfo.ArgumentList.Add("preview");

        string categoryFile = config.DefaultGameCategory.Trim();
        if (!string.IsNullOrWhiteSpace(categoryFile))
        {
            startInfo.ArgumentList.Add("--category");
            startInfo.ArgumentList.Add(categoryFile);
        }
    }

    private bool TryResolveKhameleonLaunch(out string executableFile, out List<string> launchArguments)
    {
        launchArguments = [];

        if (TryResolveConfiguredPreviewApp(out executableFile, out launchArguments))
        {
            return true;
        }

        foreach (string executableCandidate in CandidatePaths("Khameleon.exe", "Khameleon"))
        {
            if (File.Exists(executableCandidate))
            {
                executableFile = executableCandidate;
                return true;
            }
        }

        foreach (string dllCandidate in CandidatePaths("Khameleon.dll"))
        {
            if (File.Exists(dllCandidate))
            {
                executableFile = "dotnet";
                launchArguments.Add(dllCandidate);
                return true;
            }
        }

        foreach (string projectCandidate in CandidatePaths("Khameleon.csproj"))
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

    private bool TryResolveConfiguredPreviewApp(out string executableFile, out List<string> launchArguments)
    {
        executableFile = string.Empty;
        launchArguments = [];

        string configuredPath = (_state.Config.PreviewApp ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(configuredPath))
        {
            return false;
        }

        string candidate = Path.IsPathRooted(configuredPath)
            ? configuredPath
            : Path.Combine(_state.AppRoot, configuredPath);
        candidate = Path.GetFullPath(candidate);
        if (!File.Exists(candidate))
        {
            return false;
        }

        return TryCreateLaunchTarget(candidate, out executableFile, out launchArguments);
    }

    private static bool TryCreateLaunchTarget(string candidate, out string executableFile, out List<string> launchArguments)
    {
        executableFile = string.Empty;
        launchArguments = [];

        string extension = Path.GetExtension(candidate);
        if (string.Equals(extension, ".dll", StringComparison.OrdinalIgnoreCase))
        {
            executableFile = "dotnet";
            launchArguments.Add(candidate);
            return true;
        }

        if (string.Equals(extension, ".csproj", StringComparison.OrdinalIgnoreCase))
        {
            executableFile = "dotnet";
            launchArguments.Add("run");
            launchArguments.Add("--project");
            launchArguments.Add(candidate);
            launchArguments.Add("--");
            return true;
        }

        executableFile = candidate;
        return true;
    }

    private IEnumerable<string> CandidatePaths(params string[] fileNames)
    {
        string[] roots =
        [
            Path.Combine(_state.AppRoot, "src", "Khameleon", "bin", "Debug", "net10.0"),
            Path.Combine(_state.AppRoot, "src", "Khameleon", "bin", "Release", "net10.0"),
            Path.Combine(_state.AppRoot, "Khameleon", "bin", "Debug", "net10.0"),
            Path.Combine(_state.AppRoot, "Khameleon", "bin", "Release", "net10.0"),
            Path.Combine(_state.AppRoot, "Khameleon"),
            Path.Combine(_state.AppRoot, "src", "Khameleon")
        ];

        foreach (string root in roots)
        {
            foreach (string fileName in fileNames)
            {
                yield return Path.Combine(root, fileName);
            }
        }
    }

    private static string NormalizeSkinName(string value)
    {
        string normalized = Path.GetFileName((value ?? string.Empty).Trim());
        if (string.IsNullOrWhiteSpace(normalized))
        {
            normalized = "preview.skn";
        }

        return normalized.EndsWith(".skn", StringComparison.OrdinalIgnoreCase) ? normalized : normalized + ".skn";
    }

    private static string NormalizeStageBaseName(string value)
    {
        string normalized = new((value ?? string.Empty).Where(static ch => char.IsLetterOrDigit(ch) || ch is '-' or '_').ToArray());
        return string.IsNullOrWhiteSpace(normalized) ? "preview" : normalized;
    }

    private static bool StopNoLock()
    {
        Process? process = previewProcess;
        previewProcess = null;
        if (process is null)
        {
            CleanupPreviewSessionFilesNoLock();
            return false;
        }

        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(5000);
            }

            return true;
        }
        catch
        {
            return false;
        }
        finally
        {
            process.Dispose();
            CleanupPreviewSessionFilesNoLock();
        }
    }

    private static bool IsRunningNoLock()
    {
        Process? process = previewProcess;
        if (process is null)
        {
            return false;
        }

        try
        {
            return !process.HasExited;
        }
        catch
        {
            return false;
        }
    }

    private static void CleanupPreviewSessionFiles()
    {
        lock (PreviewGate)
        {
            CleanupPreviewSessionFilesNoLock();
        }
    }

    private static void CleanupPreviewSessionFilesNoLock()
    {
        if (!string.IsNullOrWhiteSpace(stagedSkinPath))
        {
            TryDeleteFile(stagedSkinPath);
            stagedSkinPath = string.Empty;
        }
    }

    private void CleanupStalePreviewSkinsNoLock()
    {
        if (!Directory.Exists(_state.SkinDirectory))
        {
            return;
        }

        foreach (string filePath in Directory.EnumerateFiles(_state.SkinDirectory, ".konfig-preview-*.skn", SearchOption.TopDirectoryOnly))
        {
            if (string.Equals(filePath, stagedSkinPath, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            TryDeleteFile(filePath);
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
        }
    }
}
