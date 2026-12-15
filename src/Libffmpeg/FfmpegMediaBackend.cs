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
using Khameleon.Common.Diagnostics;
using Khameleon.Common.Runtime.Interfaces;
using Khameleon.LibCore.Configuration;

namespace Khameleon.Ffmpeg;

public sealed class FfmpegMediaBackend : IMediaBackend
{
    public string BackendName => "FFmpegManagedPort";

    public void Initialize(Params libcoreParams, IKhameleonLogger logger)
    {
        FFmpegAutoGenIntegration.ConfigureLogging(libcoreParams.DebugFFMpeg);
        MovieFrameSourceDiagnostics.DebugLevel = libcoreParams.DebugFFMpeg;
        logger.Info("FFmpeg-style managed media backend initialized");
        logger.Info($"FFmpeg logging configured: DebugFFMpeg={libcoreParams.DebugFFMpeg}");
        LogIfPresent("Intro", libcoreParams.IntroVideoFilename, logger);
        LogIfPresent("Exit", libcoreParams.ExitVideoFilename, logger);
        LogIfPresent("Launch", libcoreParams.LaunchVideoFilename, logger);
    }

    public bool CanLoad(string mediaPath)
        => FfmpegMediaSource.Open(mediaPath) is not null;

    private static void LogIfPresent(string label, string mediaPath, IKhameleonLogger logger)
    {
        if (string.IsNullOrWhiteSpace(mediaPath))
        {
            return;
        }

        string resolved = Path.IsPathRooted(mediaPath)
            ? mediaPath
            : Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), mediaPath));
        FfmpegMediaSource? source = FfmpegMediaSource.Open(resolved);
        if (source is null)
        {
            logger.Warn($"{label} FFmpeg media not found: {resolved}");
            return;
        }

        logger.Info($"{label} FFmpeg media: kind={source.Kind}, codec={source.Metadata.CodecName}, duration={(source.Metadata.Duration?.ToString() ?? "<unknown>")}, file={resolved}");
    }
}
