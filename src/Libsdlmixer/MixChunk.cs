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
using Khameleon.SdlMixer.Wav;

namespace Khameleon.SdlMixer;

public sealed class MixChunk : IDisposable
{
    private readonly byte[] _buffer;

    internal MixChunk(string filePath)
    {
        FilePath = filePath;
        Metadata = MixMediaInspector.Inspect(filePath);
        Capability = Metadata.MediaKind == MixMediaKind.Wave
            ? MixPlaybackCapability.Buffered
            : MixPlaybackCapability.Unsupported;
        CanPlay = Capability != MixPlaybackCapability.Unsupported;
        _buffer = CanPlay ? LoadBuffer(filePath) : [];
    }

    public string FilePath { get; }

    public bool CanPlay { get; }

    public MixMediaMetadata Metadata { get; }

    public MixPlaybackCapability Capability { get; }

    public int LastChannel { get; private set; } = -1;

    public bool IsPlaying
    {
        get; private set;
    }

    public bool IsDisposed
    {
        get; private set;
    }

    public int Play(int channel = -1)
    {
        if (IsDisposed)
        {
            return -1;
        }

        if (Capability == MixPlaybackCapability.Unsupported)
        {
            return -1;
        }

        LastChannel = channel >= 0 ? channel : 0;
        IsPlaying = true;
        return LastChannel;
    }

    public void Stop()
    {
        if (IsDisposed)
        {
            return;
        }

        IsPlaying = false;
        LastChannel = -1;
    }

    public void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }

        Stop();
        IsDisposed = true;
    }

    public ReadOnlyMemory<byte> GetBuffer() => _buffer;

    private static byte[] LoadBuffer(string filePath)
    {
        using WavStream? wav = WavStreamLoader.Load(filePath);
        if (wav is null)
        {
            return [];
        }

        wav.Start();
        using MemoryStream output = new MemoryStream();
        Span<byte> chunk = stackalloc byte[4096];
        while (true)
        {
            int read = wav.Read(chunk);
            if (read == 0)
            {
                break;
            }

            output.Write(chunk[..read]);
        }

        return output.ToArray();
    }
}
