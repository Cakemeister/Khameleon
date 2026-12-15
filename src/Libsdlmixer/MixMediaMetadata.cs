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
namespace Khameleon.SdlMixer;

public sealed class MixMediaMetadata
{
    public MixMediaKind MediaKind
    {
        get; init;
    }

    public string CodecName { get; init; } = string.Empty;

    public int Channels
    {
        get; init;
    }

    public int SampleRate
    {
        get; init;
    }

    public int BitsPerSample
    {
        get; init;
    }

    public long DataBytes
    {
        get; init;
    }

    public TimeSpan? Duration
    {
        get; init;
    }

    public string Notes { get; init; } = string.Empty;
}
