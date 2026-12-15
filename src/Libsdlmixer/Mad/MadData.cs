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
using System.Buffers.Binary;

namespace Khameleon.SdlMixer.Mad;

public sealed class MadData : IDisposable
{
    private readonly FileStream _stream;
    private readonly List<MadFrameHeader> _frames = [];
    private int _currentFrameIndex;

    private MadData(string filePath, MixMediaMetadata metadata)
    {
        FilePath = filePath;
        Metadata = metadata;
        _stream = File.OpenRead(filePath);
    }

    public string FilePath { get; }

    public MixMediaMetadata Metadata { get; }

    public bool IsPlaying
    {
        get; private set;
    }

    public IReadOnlyList<MadFrameHeader> Frames => _frames;

    public static MadData? Open(string filePath)
    {
        if (!File.Exists(filePath))
        {
            return null;
        }

        MixMediaMetadata metadata = MixMediaInspector.Inspect(filePath);
        if (metadata.MediaKind != MixMediaKind.Mp3)
        {
            return null;
        }

        MadData data = new MadData(filePath, metadata);
        data.ScanFrames();
        return data;
    }

    public void Start()
        => IsPlaying = true;

    public void Stop()
        => IsPlaying = false;

    public void Seek(double positionSeconds)
    {
        if (_frames.Count == 0 || Metadata.Duration is null || Metadata.Duration.Value.TotalSeconds <= 0)
        {
            _currentFrameIndex = 0;
            return;
        }

        double normalized = Math.Clamp(positionSeconds / Metadata.Duration.Value.TotalSeconds, 0, 1);
        _currentFrameIndex = Math.Min(_frames.Count - 1, (int)Math.Floor(normalized * _frames.Count));
    }

    public byte[] GetPacketBytes(int maxBytes)
    {
        if (_frames.Count == 0 || _currentFrameIndex >= _frames.Count)
        {
            return [];
        }

        MadFrameHeader frame = _frames[_currentFrameIndex];
        _stream.Position = frame.Offset;
        byte[] frameBytes = GC.AllocateUninitializedArray<byte>(Math.Min(maxBytes, frame.FrameLength));
        int read = _stream.Read(frameBytes, 0, frameBytes.Length);
        _currentFrameIndex++;
        return frameBytes[..read];
    }

    private void ScanFrames()
    {
        long startOffset = SkipId3v2(_stream);
        Span<byte> headerBytes = stackalloc byte[4];
        while (_stream.Position + 4 <= _stream.Length)
        {
            long frameOffset = _stream.Position;
            _ = _stream.Read(headerBytes);
            uint header = BinaryPrimitives.ReadUInt32BigEndian(headerBytes);
            if ((header & 0xFFE00000) != 0xFFE00000)
            {
                _stream.Position = frameOffset + 1;
                continue;
            }

            int versionId = (int)((header >> 19) & 0x3);
            int layer = (int)((header >> 17) & 0x3);
            int bitrateIndex = (int)((header >> 12) & 0xF);
            int sampleRateIndex = (int)((header >> 10) & 0x3);
            int padding = (int)((header >> 9) & 0x1);
            int channelMode = (int)((header >> 6) & 0x3);

            if (versionId == 1 || layer != 1 || bitrateIndex is <= 0 or >= 15 || sampleRateIndex >= 3)
            {
                _stream.Position = frameOffset + 1;
                continue;
            }

            int bitrate = Mp3BitrateTable[bitrateIndex] * 1000;
            int sampleRate = versionId switch
            {
                3 => Mp3SampleRates[sampleRateIndex],
                2 => Mp3SampleRates[sampleRateIndex] / 2,
                0 => Mp3SampleRates[sampleRateIndex] / 4,
                _ => 0
            };

            if (bitrate == 0 || sampleRate == 0)
            {
                _stream.Position = frameOffset + 1;
                continue;
            }

            int frameLength = (144 * bitrate) / sampleRate + padding;
            _frames.Add(new MadFrameHeader
            {
                BitrateKbps = bitrate / 1000,
                SampleRate = sampleRate,
                Channels = channelMode == 3 ? 1 : 2,
                FrameLength = frameLength,
                Offset = frameOffset
            });

            _stream.Position = frameOffset + frameLength;
        }

        _stream.Position = startOffset;
    }

    private static long SkipId3v2(Stream stream)
    {
        if (stream.Length < 10)
        {
            return 0;
        }

        Span<byte> header = stackalloc byte[10];
        _ = stream.Read(header);
        if (header[0] == (byte)'I' && header[1] == (byte)'D' && header[2] == (byte)'3')
        {
            int size = (header[6] & 0x7f) << 21 | (header[7] & 0x7f) << 14 | (header[8] & 0x7f) << 7 | (header[9] & 0x7f);
            stream.Position = 10 + size;
            return stream.Position;
        }

        stream.Position = 0;
        return 0;
    }

    private static readonly int[] Mp3BitrateTable = [0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 0];
    private static readonly int[] Mp3SampleRates = [44100, 48000, 32000];

    public void Dispose()
        => _stream.Dispose();
}
