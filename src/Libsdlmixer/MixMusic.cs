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
using Khameleon.SdlMixer.Mad;
using Khameleon.SdlMixer.Wav;

namespace Khameleon.SdlMixer;

public sealed class MixMusic : IDisposable
{
    private readonly WavStream? _wavStream;
    private readonly MadData? _madData;

    internal MixMusic(string filePath)
    {
        FilePath = filePath;
        Metadata = MixMediaInspector.Inspect(filePath);
        Capability = Metadata.MediaKind switch
        {
            MixMediaKind.Wave => MixPlaybackCapability.Streamed,
            MixMediaKind.Mp3 => MixPlaybackCapability.Streamed,
            MixMediaKind.Mp4 => MixPlaybackCapability.MetadataOnly,
            _ => MixPlaybackCapability.Unsupported
        };
        CanPlay = Capability != MixPlaybackCapability.Unsupported;
        _wavStream = Metadata.MediaKind == MixMediaKind.Wave ? WavStreamLoader.Load(filePath) : null;
        _madData = Metadata.MediaKind == MixMediaKind.Mp3 ? MadData.Open(filePath) : null;
    }

    public string FilePath { get; }

    public bool CanPlay { get; }

    public MixMediaMetadata Metadata { get; }

    public MixPlaybackCapability Capability { get; }

    public bool IsPlaying
    {
        get; private set;
    }

    public bool IsDisposed
    {
        get; private set;
    }

    public void Play(bool loop)
    {
        if (IsDisposed)
        {
            return;
        }

        if (Capability == MixPlaybackCapability.Unsupported)
        {
            return;
        }

        _wavStream?.Start();
        _madData?.Start();
        IsPlaying = true;
    }

    public void Stop()
    {
        if (IsDisposed)
        {
            return;
        }

        _wavStream?.Stop();
        _madData?.Stop();
        IsPlaying = false;
    }

    public void Pause()
    {
        Stop();
    }

    public void Resume()
    {
        if (CanPlay)
        {
            Play(loop: false);
        }
    }

    public void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }

        Stop();
        _wavStream?.Dispose();
        _madData?.Dispose();
        IsDisposed = true;
    }

    public byte[] GetSamples(int maxBytes)
    {
        if (IsDisposed)
        {
            return [];
        }

        if (!IsPlaying)
        {
            return [];
        }

        if (_wavStream is not null)
        {
            byte[] bytes = _wavStream.PlaySome(maxBytes);
            if (bytes.Length == 0)
            {
                Stop();
            }

            return bytes;
        }

        if (_madData is not null)
        {
            byte[] bytes = _madData.GetPacketBytes(maxBytes);
            if (bytes.Length == 0)
            {
                Stop();
            }

            return bytes;
        }

        return [];
    }
}
