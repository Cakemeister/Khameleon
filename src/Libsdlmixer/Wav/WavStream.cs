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
namespace Khameleon.SdlMixer.Wav;

public sealed class WavStream : IDisposable
{
    private readonly FileStream _stream;
    private readonly long _dataStart;
    private readonly long _dataEnd;

    internal WavStream(string filePath, MixMediaMetadata metadata, long dataStart, long dataBytes)
    {
        FilePath = filePath;
        Metadata = metadata;
        _stream = File.OpenRead(filePath);
        _dataStart = dataStart;
        _dataEnd = dataStart + dataBytes;
        _stream.Position = _dataStart;
    }

    public string FilePath { get; }

    public MixMediaMetadata Metadata { get; }

    public bool Active => _stream.Position < _dataEnd;

    public void Start()
        => _stream.Position = _dataStart;

    public int Read(Span<byte> buffer)
    {
        if (!Active)
        {
            return 0;
        }

        int remaining = (int)Math.Min(buffer.Length, _dataEnd - _stream.Position);
        return _stream.Read(buffer[..remaining]);
    }

    public byte[] PlaySome(int length)
    {
        byte[] buffer = GC.AllocateUninitializedArray<byte>(length);
        int read = Read(buffer);
        if (read == length)
        {
            return buffer;
        }

        return buffer[..read];
    }

    public void Stop()
        => _stream.Position = _dataEnd;

    public void Dispose()
        => _stream.Dispose();
}
