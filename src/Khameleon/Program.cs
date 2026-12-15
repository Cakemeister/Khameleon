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

using Khameleon.Common.Runtime;
using Khameleon.Common.Runtime.Interfaces;
using Khameleon.Ffmpeg;
using Khameleon.Backend;
using Khameleon.Backend.Input;
using Khameleon.Backend.Null;
using Khameleon.Backend.Sdl;
using Khameleon.Sdl;

internal static class Program
{
    private static int Main(string[] args)
    {
        SdlSystem.Init(SdlInitFlags.Video | SdlInitFlags.Audio | SdlInitFlags.EventThread);

        int exitCode = 1;
        try
        {
            SdlEventQueue eventQueue = new SdlEventQueue();
            KhameleonApplication app = new KhameleonApplication(
                new SdlGlWindowHost(eventQueue),
                new SdlPresentationRenderBackend(),
                new SdlKeyboardInputBackend(eventQueue),
                new SdlAudioBackend(),
                new FfmpegMediaBackend(),
                new LocalProcessLauncher());
            exitCode = app.Run(args, "Khameleon");
            if (exitCode != 0 && app.FatalError is { } fatalError)
            {
                ReportFatalError(fatalError);
            }
        }
        catch (Exception ex)
        {
            ReportFatalError(ex.ToString());
            exitCode = 1;
        }
        finally
        {
            if (SdlSystem.InitializedFlags != SdlInitFlags.None)
            {
                SdlSystem.Quit();
            }
        }

        return exitCode;
    }

    // Khameleon is a GUI app with no console on Windows, so stderr alone is invisible there: show a
    // message box as well, unless the run is scripted (-runms), where a modal box would block.
    private static void ReportFatalError(string message)
    {
        Console.Error.WriteLine($"Khameleon failed to start or stopped unexpectedly:{Environment.NewLine}{message}");
        if (!Environment.GetCommandLineArgs().Any(static arg => string.Equals(arg, "-runms", StringComparison.OrdinalIgnoreCase)))
        {
            SdlSystem.ShowErrorMessage("Khameleon", message);
        }
    }
}



