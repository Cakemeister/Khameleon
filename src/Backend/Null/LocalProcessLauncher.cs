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
using System.IO;
using System.Threading;
using Khameleon.Common.Diagnostics;
using Khameleon.Common.Runtime.Interfaces;

namespace Khameleon.Backend.Null;

public sealed class LocalProcessLauncher : IProcessLauncher
{
    private const int StartupWindowTimeoutMilliseconds = 12000;
    private const int WaitPollIntervalMilliseconds = 100;

    public bool Launch(string executablePath, string workingDirectory, string arguments, bool waitForExit, IKhameleonLogger logger)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
        {
            logger.Error("Launch failed: executable path is empty.");
            return false;
        }

        bool rootedPath = Path.IsPathRooted(executablePath);
        if (rootedPath && !File.Exists(executablePath))
        {
            logger.Error($"Executable not found: {executablePath}");
            return false;
        }

        string launchWorkingDirectory = string.IsNullOrWhiteSpace(workingDirectory)
            ? Directory.GetCurrentDirectory()
            : workingDirectory;

        ProcessStartInfo startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            WorkingDirectory = launchWorkingDirectory,
            Arguments = arguments,
            UseShellExecute = false
        };

        Process? process = Process.Start(startInfo);
        if (process is null)
        {
            logger.Error($"Failed to start process {executablePath}");
            return false;
        }

        if (!waitForExit)
        {
            logger.Info($"Process started: {executablePath}");
            process.Dispose();
            return true;
        }

        using (process)
        {
            logger.Info($"Process started (wait mode): {executablePath}");
            // The no-window watchdog relies on Process.MainWindowHandle, which only Windows reports; elsewhere it
            // is always zero, so the watchdog would kill every emulator after the timeout.
            bool watchForWindow = OperatingSystem.IsWindows();
            bool sawWindow = !watchForWindow || process.MainWindowHandle != IntPtr.Zero;
            Stopwatch startupStopwatch = Stopwatch.StartNew();
            while (!process.HasExited)
            {
                if (!sawWindow)
                {
                    process.Refresh();
                    if (process.MainWindowHandle != IntPtr.Zero)
                    {
                        sawWindow = true;
                    }
                }

                if (!sawWindow && startupStopwatch.ElapsedMilliseconds >= StartupWindowTimeoutMilliseconds)
                {
                    logger.Error(
                        $"Launch failed: process '{Path.GetFileName(executablePath)}' did not create a window within {StartupWindowTimeoutMilliseconds} ms. " +
                        "Assuming startup error and aborting wait to prevent frontend hang.");
                    TryTerminate(process, logger);
                    return false;
                }

                Thread.Sleep(WaitPollIntervalMilliseconds);
            }

            logger.Info($"Process exited with code {process.ExitCode}");
            return process.ExitCode == 0;
        }
    }

    public Process? StartWatched(string executablePath, string arguments, IKhameleonLogger logger)
    {
        try
        {
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = executablePath,
                WorkingDirectory = Path.GetDirectoryName(executablePath) ?? Directory.GetCurrentDirectory(),
                Arguments = arguments,
                UseShellExecute = false
            };

            Process? process = Process.Start(startInfo);
            if (process is null)
            {
                logger.Error($"Failed to start process {executablePath}");
            }

            return process;
        }
        catch (Exception ex)
        {
            logger.Error($"Failed to start process {executablePath}: {ex.Message}");
            return null;
        }
    }

    private static void TryTerminate(Process process, IKhameleonLogger logger)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(3000);
                logger.Warn($"Terminated stuck launch process PID {process.Id}.");
            }
        }
        catch (Exception ex)
        {
            logger.Warn($"Unable to terminate stuck launch process PID {process.Id}: {ex.Message}");
        }
    }
}
