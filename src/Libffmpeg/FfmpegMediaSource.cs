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
using Khameleon.SdlMixer;

namespace Khameleon.Ffmpeg;

public sealed class FfmpegMediaSource
{
    private FfmpegMediaSource(string filePath, MixMediaMetadata metadata, FfmpegMediaKind kind)
    {
        FilePath = filePath;
        Metadata = metadata;
        Kind = kind;
    }

    public string FilePath { get; }

    public MixMediaMetadata Metadata { get; }

    public FfmpegMediaKind Kind { get; }

    public static FfmpegMediaSource? Open(string filePath)
    {
        if (!File.Exists(filePath))
        {
            return null;
        }

        MixMediaMetadata metadata = Khameleon.SdlMixer.SdlMixer.Inspect(filePath);
        string extension = Path.GetExtension(filePath).ToLowerInvariant();
        FfmpegMediaKind kind = extension switch
        {
            ".mp4" or ".m4v" => FfmpegMediaKind.AudioVideo,
            ".mp3" or ".wav" or ".ogg" => FfmpegMediaKind.Audio,
            _ => metadata.MediaKind == MixMediaKind.Mp4 ? FfmpegMediaKind.AudioVideo : FfmpegMediaKind.Unknown
        };

        return new FfmpegMediaSource(filePath, metadata, kind);
    }
}
