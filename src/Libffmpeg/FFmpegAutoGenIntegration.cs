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

using FFmpeg.AutoGen;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Khameleon.Ffmpeg;

internal static class FFmpegAutoGenIntegration
{
    private const int MinimumSupportedAvcodecMajorVersion = 62;
    private const string InitializedStatus = "FFmpeg.AutoGen initialized.";
    // AVERROR(EAGAIN), "send more input first". FFmpeg returns the C library's errno negated, and EAGAIN is 35 on
    // macOS and the BSDs but 11 on Linux and Windows, so a fixed -11 made every frame look like an error on macOS.
    internal static readonly int AvErrorAgain =
        OperatingSystem.IsMacOS() || OperatingSystem.IsIOS() || OperatingSystem.IsTvOS() || OperatingSystem.IsMacCatalyst() || OperatingSystem.IsFreeBSD()
            ? -35
            : -11;

    private static readonly object SyncRoot = new object();
    private static bool _initialized;
    private static bool _initializedSuccessfully;
    private static int _configuredDebugFfmpeg;
    private static string _statusText = "FFmpeg.AutoGen has not been initialized yet.";

    public static void ConfigureLogging(int debugFfmpeg)
    {
        lock (SyncRoot)
        {
            _configuredDebugFfmpeg = Math.Max(0, debugFfmpeg);
            if (_initializedSuccessfully)
            {
                ApplyConfiguredLogging();
            }
        }
    }

    public static bool TryInitialize(out string statusText)
    {
        lock (SyncRoot)
        {
            if (_initialized)
            {
                statusText = _statusText;
                return _initializedSuccessfully;
            }

            string[] candidateDirectories = BuildCandidateDirectories();
            // Why each folder that holds FFmpeg libraries was passed over, for the failure message.
            List<string> rejections = new List<string>();
            for (int index = 0; index < candidateDirectories.Length; index++)
            {
                string candidateDirectory = candidateDirectories[index];
                if (!Directory.Exists(candidateDirectory))
                {
                    continue;
                }

                ffmpeg.RootPath = candidateDirectory;
                try
                {
                    InitializeDynamicBindings(candidateDirectory);
                    uint avcodecVersion = ffmpeg.avcodec_version();
                    int majorVersion = (int)(avcodecVersion >> 16);
                    if (majorVersion < MinimumSupportedAvcodecMajorVersion)
                    {
                        rejections.Add($"{candidateDirectory}: avcodec {majorVersion} is older than {MinimumSupportedAvcodecMajorVersion}");
                        continue;
                    }

                    _initialized = true;
                    _initializedSuccessfully = true;
                    _statusText = $"{InitializedStatus} avcodec {majorVersion} from {candidateDirectory}";
                    ApplyConfiguredLogging();
                    statusText = _statusText;
                    return true;
                }
                catch (Exception ex)
                {
                    // Most candidates are PATH folders with no FFmpeg at all; only report the ones that have it.
                    if (ContainsAvcodec(candidateDirectory))
                    {
                        rejections.Add($"{candidateDirectory}: {ex.GetType().Name}: {ex.Message}");
                    }
                }
            }

            _initialized = true;
            _initializedSuccessfully = false;
            string runtimeArtifactNames = string.Join(", ", GetRuntimeArtifactNames().Distinct(StringComparer.OrdinalIgnoreCase));
            _statusText =
                $"Compatible FFmpeg native libraries were not found. Install FFmpeg shared libraries with avcodec major {MinimumSupportedAvcodecMajorVersion} or newer beside the app, in an ffmpeg subfolder, in artifacts\\ffmpeg\\<runtime> ({runtimeArtifactNames}), or in a system FFmpeg library path.";
            if (rejections.Count > 0)
            {
                _statusText += " Rejected: " + string.Join("; ", rejections);
            }

            statusText = _statusText;
            return false;
        }
    }

    private static bool ContainsAvcodec(string directory)
    {
        try
        {
            return Directory.EnumerateFiles(directory, "*avcodec*").Any();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void ApplyConfiguredLogging()
    {
        int level = _configuredDebugFfmpeg switch
        {
            <= 0 => ffmpeg.AV_LOG_QUIET,
            1 => ffmpeg.AV_LOG_WARNING,
            2 => ffmpeg.AV_LOG_INFO,
            3 => ffmpeg.AV_LOG_VERBOSE,
            _ => ffmpeg.AV_LOG_DEBUG
        };

        ffmpeg.av_log_set_level(level);
    }

    private static void InitializeDynamicBindings(string candidateDirectory)
    {
        Assembly ffmpegAssembly = typeof(ffmpeg).Assembly;
        Type? dynamicallyLoadedBindingsType = ffmpegAssembly.GetType("FFmpeg.AutoGen.DynamicallyLoadedBindings", false);
        if (dynamicallyLoadedBindingsType is null)
        {
            return;
        }

        PropertyInfo? librariesPathProperty = dynamicallyLoadedBindingsType.GetProperty("LibrariesPath", BindingFlags.Public | BindingFlags.Static);
        if (librariesPathProperty is not null && librariesPathProperty.CanWrite)
        {
            librariesPathProperty.SetValue(null, candidateDirectory);
        }

        MethodInfo? initializeMethod = dynamicallyLoadedBindingsType.GetMethod("Initialize", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null, Type.EmptyTypes, null);
        if (initializeMethod is null)
        {
            return;
        }

        try
        {
            initializeMethod.Invoke(null, null);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            throw ex.InnerException;
        }
    }

    private static string[] BuildCandidateDirectories()
    {
        List<string> candidates = new List<string>();
        string appBaseDirectory = AppContext.BaseDirectory;
        AddCandidate(candidates, appBaseDirectory);
        AddCandidate(candidates, Path.Combine(appBaseDirectory, "ffmpeg"));
        foreach (string runtimeArtifactName in GetRuntimeArtifactNames())
        {
            AddCandidate(candidates, Path.Combine(appBaseDirectory, "runtimes", runtimeArtifactName, "native"));
        }

        string? repositoryRoot = FindRepositoryRoot(appBaseDirectory);
        if (!string.IsNullOrWhiteSpace(repositoryRoot))
        {
            foreach (string runtimeArtifactName in GetRuntimeArtifactNames())
            {
                AddArtifactCandidates(candidates, repositoryRoot, runtimeArtifactName);
            }
        }

        AddPlatformCandidates(candidates);
        AddPathCandidates(candidates);
        return candidates.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static IEnumerable<string> GetRuntimeArtifactNames()
    {
        yield return RuntimeInformation.RuntimeIdentifier;

        Architecture architecture = RuntimeInformation.ProcessArchitecture;
        string architectureName = architecture switch
        {
            Architecture.X64 => "x64",
            Architecture.X86 => "x86",
            Architecture.Arm64 => "arm64",
            Architecture.Arm => "arm",
            _ => architecture.ToString().ToLowerInvariant()
        };

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            yield return $"win-{architectureName}";
            yield return $"windows-{architectureName}";
            yield break;
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            yield return $"linux-{architectureName}";
            yield break;
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            yield return $"osx-{architectureName}";
            yield return $"macos-{architectureName}";
        }
    }

    private static void AddArtifactCandidates(List<string> candidates, string repositoryRoot, string rid)
    {
        string artifactsDirectory = Path.Combine(repositoryRoot, "artifacts", "ffmpeg", rid);
        AddCandidate(candidates, Path.Combine(artifactsDirectory, "install", "bin"));
        AddCandidate(candidates, Path.Combine(artifactsDirectory, "install", "lib"));
        AddCandidate(candidates, Path.Combine(artifactsDirectory, "build", "bin"));
        AddCandidate(candidates, Path.Combine(artifactsDirectory, "build", "bin", "Release"));
        AddCandidate(candidates, Path.Combine(artifactsDirectory, "build", "bin", "Debug"));
        AddCandidate(candidates, Path.Combine(artifactsDirectory, "build", "lib"));
    }

    private static void AddPlatformCandidates(List<string> candidates)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            AddCandidate(candidates, "/opt/homebrew/lib");
            AddCandidate(candidates, "/opt/homebrew/opt/ffmpeg/lib");
            AddCandidate(candidates, "/usr/local/lib");
            AddCandidate(candidates, "/usr/local/opt/ffmpeg/lib");
            return;
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            AddCandidate(candidates, "/usr/lib");
            AddCandidate(candidates, "/usr/local/lib");
            AddCandidate(candidates, "/usr/lib/x86_64-linux-gnu");
            AddCandidate(candidates, "/usr/lib/aarch64-linux-gnu");
        }
    }

    private static void AddPathCandidates(List<string> candidates)
    {
        string? pathValue = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(pathValue))
        {
            return;
        }

        foreach (string pathEntry in pathValue.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            AddCandidate(candidates, pathEntry);
        }
    }

    private static void AddCandidate(List<string> candidates, string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        candidates.Add(Path.GetFullPath(path));
    }

    private static string? FindRepositoryRoot(string startDirectory)
    {
        DirectoryInfo? directory = new DirectoryInfo(startDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "src")) &&
                Directory.Exists(Path.Combine(directory.FullName, "config")) &&
                Directory.Exists(Path.Combine(directory.FullName, "skins")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return null;
    }
}

