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
using System.Text;

namespace Khameleon.SdlMixer;

internal static class MixMediaInspector
{
    public static MixMediaMetadata Inspect(string filePath)
    {
        string extension = Path.GetExtension(filePath).ToLowerInvariant();
        return extension switch
        {
            ".wav" => InspectWave(filePath),
            ".mp3" => InspectMp3(filePath),
            ".mp4" or ".m4a" or ".m4v" => InspectMp4(filePath),
            _ => new MixMediaMetadata
            {
                MediaKind = MixMediaKind.Unknown,
                Notes = $"Unsupported media extension {extension}"
            }
        };
    }

    private static MixMediaMetadata InspectWave(string filePath)
    {
        using FileStream stream = File.OpenRead(filePath);
        using BinaryReader reader = new BinaryReader(stream, Encoding.ASCII, leaveOpen: false);

        if (stream.Length < 12)
        {
            return new MixMediaMetadata { MediaKind = MixMediaKind.Wave, Notes = "Truncated WAV file" };
        }

        string riff = new string(reader.ReadChars(4));
        _ = reader.ReadUInt32();
        string wave = new string(reader.ReadChars(4));
        if (!string.Equals(riff, "RIFF", StringComparison.Ordinal) || !string.Equals(wave, "WAVE", StringComparison.Ordinal))
        {
            return new MixMediaMetadata { MediaKind = MixMediaKind.Wave, Notes = "Missing RIFF/WAVE header" };
        }

        ushort formatTag = 0;
        ushort channels = 0;
        uint sampleRate = 0;
        ushort bitsPerSample = 0;
        uint dataBytes = 0;

        while (stream.Position + 8 <= stream.Length)
        {
            string chunkId = new string(reader.ReadChars(4));
            uint chunkSize = reader.ReadUInt32();
            long next = stream.Position + chunkSize + (chunkSize % 2);

            if (string.Equals(chunkId, "fmt ", StringComparison.Ordinal) && chunkSize >= 16)
            {
                formatTag = reader.ReadUInt16();
                channels = reader.ReadUInt16();
                sampleRate = reader.ReadUInt32();
                _ = reader.ReadUInt32();
                _ = reader.ReadUInt16();
                bitsPerSample = reader.ReadUInt16();
            }
            else if (string.Equals(chunkId, "data", StringComparison.Ordinal))
            {
                dataBytes = chunkSize;
            }

            stream.Position = Math.Min(next, stream.Length);
        }

        TimeSpan? duration = null;
        if (channels > 0 && sampleRate > 0 && bitsPerSample > 0 && dataBytes > 0)
        {
            double bytesPerSecond = sampleRate * channels * (bitsPerSample / 8.0);
            if (bytesPerSecond > 0)
            {
                duration = TimeSpan.FromSeconds(dataBytes / bytesPerSecond);
            }
        }

        return new MixMediaMetadata
        {
            MediaKind = MixMediaKind.Wave,
            CodecName = formatTag switch
            {
                1 => "PCM",
                3 => "IEEE_FLOAT",
                85 => "MP3_IN_WAV",
                _ => $"WAVE_FMT_{formatTag}"
            },
            Channels = channels,
            SampleRate = checked((int)sampleRate),
            BitsPerSample = bitsPerSample,
            DataBytes = dataBytes,
            Duration = duration
        };
    }

    private static MixMediaMetadata InspectMp3(string filePath)
    {
        using FileStream stream = File.OpenRead(filePath);
        long fileLength = stream.Length;

        long startOffset = SkipId3v2(stream);
        if (!TryReadMp3FrameHeader(stream, out int bitrateKbps, out int sampleRate, out int channels))
        {
            return new MixMediaMetadata
            {
                MediaKind = MixMediaKind.Mp3,
                Notes = "Unable to find a valid MP3 frame header"
            };
        }

        TimeSpan? duration = null;
        if (bitrateKbps > 0)
        {
            long audioBytes = Math.Max(0, fileLength - startOffset);
            duration = TimeSpan.FromSeconds((audioBytes * 8d) / (bitrateKbps * 1000d));
        }

        return new MixMediaMetadata
        {
            MediaKind = MixMediaKind.Mp3,
            CodecName = "MPEG_LAYER_3",
            Channels = channels,
            SampleRate = sampleRate,
            BitsPerSample = 16,
            DataBytes = Math.Max(0, fileLength - startOffset),
            Duration = duration
        };
    }

    private static MixMediaMetadata InspectMp4(string filePath)
    {
        using FileStream stream = File.OpenRead(filePath);
        using BinaryReader reader = new BinaryReader(stream, Encoding.ASCII, leaveOpen: false);

        string codec = string.Empty;
        TimeSpan? duration = null;

        while (stream.Position + 8 <= stream.Length)
        {
            long atomStart = stream.Position;
            uint atomSize = ReadUInt32BigEndian(reader);
            string atomType = new string(reader.ReadChars(4));
            long payloadSize = atomSize switch
            {
                0 => stream.Length - atomStart,
                1 when stream.Position + 8 <= stream.Length => (long)ReadUInt64BigEndian(reader),
                _ => atomSize
            };

            if (payloadSize < 8)
            {
                break;
            }

            long atomEnd = atomStart + payloadSize;
            if (string.Equals(atomType, "ftyp", StringComparison.Ordinal) && stream.Position + 4 <= atomEnd)
            {
                codec = new string(reader.ReadChars(4));
            }
            else if (string.Equals(atomType, "moov", StringComparison.Ordinal))
            {
                duration = ReadMp4MovieDuration(stream, atomEnd);
            }

            stream.Position = Math.Min(atomEnd, stream.Length);
        }

        return new MixMediaMetadata
        {
            MediaKind = MixMediaKind.Mp4,
            CodecName = string.IsNullOrWhiteSpace(codec) ? "MP4" : codec,
            DataBytes = stream.Length,
            Duration = duration,
            Notes = duration.HasValue ? string.Empty : "MP4 container detected; track-level audio/video parsing not fully ported yet"
        };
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

    private static bool TryReadMp3FrameHeader(Stream stream, out int bitrateKbps, out int sampleRate, out int channels)
    {
        bitrateKbps = 0;
        sampleRate = 0;
        channels = 0;

        Span<byte> header = stackalloc byte[4];
        while (stream.Position + 4 <= stream.Length)
        {
            long start = stream.Position;
            _ = stream.Read(header);
            uint value = BinaryPrimitives.ReadUInt32BigEndian(header);
            if ((value & 0xFFE00000) == 0xFFE00000)
            {
                int versionId = (int)((value >> 19) & 0x3);
                int layer = (int)((value >> 17) & 0x3);
                int bitrateIndex = (int)((value >> 12) & 0xF);
                int sampleRateIndex = (int)((value >> 10) & 0x3);
                int channelMode = (int)((value >> 6) & 0x3);

                if (versionId != 1 && layer == 1 && bitrateIndex is > 0 and < 15 && sampleRateIndex < 3)
                {
                    bitrateKbps = Mp3BitrateTable[bitrateIndex];
                    sampleRate = versionId switch
                    {
                        3 => Mp3SampleRates[sampleRateIndex],
                        2 => Mp3SampleRates[sampleRateIndex] / 2,
                        0 => Mp3SampleRates[sampleRateIndex] / 4,
                        _ => 0
                    };
                    channels = channelMode == 3 ? 1 : 2;
                    return sampleRate > 0;
                }
            }

            stream.Position = start + 1;
        }

        return false;
    }

    private static TimeSpan? ReadMp4MovieDuration(Stream stream, long moovEnd)
    {
        using BinaryReader reader = new BinaryReader(stream, Encoding.ASCII, leaveOpen: true);
        while (stream.Position + 8 <= moovEnd)
        {
            long atomStart = stream.Position;
            uint atomSize = ReadUInt32BigEndian(reader);
            string atomType = new string(reader.ReadChars(4));
            if (atomSize < 8)
            {
                break;
            }

            long atomEnd = atomStart + atomSize;
            if (string.Equals(atomType, "mvhd", StringComparison.Ordinal))
            {
                byte version = reader.ReadByte();
                _ = reader.ReadBytes(3);
                if (version == 1)
                {
                    _ = reader.ReadBytes(16);
                    uint timescale = ReadUInt32BigEndian(reader);
                    ulong duration = ReadUInt64BigEndian(reader);
                    return timescale == 0 ? null : TimeSpan.FromSeconds(duration / (double)timescale);
                }

                _ = reader.ReadBytes(8);
                uint timeScale32 = ReadUInt32BigEndian(reader);
                uint duration32 = ReadUInt32BigEndian(reader);
                return timeScale32 == 0 ? null : TimeSpan.FromSeconds(duration32 / (double)timeScale32);
            }

            stream.Position = Math.Min(atomEnd, moovEnd);
        }

        return null;
    }

    private static uint ReadUInt32BigEndian(BinaryReader reader)
        => BinaryPrimitives.ReadUInt32BigEndian(reader.ReadBytesRequired(4));

    private static ulong ReadUInt64BigEndian(BinaryReader reader)
        => BinaryPrimitives.ReadUInt64BigEndian(reader.ReadBytesRequired(8));

    private static readonly int[] Mp3BitrateTable = [0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 0];
    private static readonly int[] Mp3SampleRates = [44100, 48000, 32000];

    private static byte[] ReadBytesRequired(this BinaryReader reader, int count)
    {
        byte[] bytes = reader.ReadBytes(count);
        if (bytes.Length != count)
        {
            throw new EndOfStreamException();
        }

        return bytes;
    }
}
