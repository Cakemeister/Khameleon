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

namespace Khameleon.SdlMixer.Wav;

public static class WavStreamLoader
{
    public static WavStream? Load(string filePath)
    {
        if (!File.Exists(filePath))
        {
            return null;
        }

        using FileStream stream = File.OpenRead(filePath);
        using BinaryReader reader = new BinaryReader(stream, Encoding.ASCII, leaveOpen: false);

        if (stream.Length < 12)
        {
            return null;
        }

        string riff = new string(reader.ReadChars(4));
        _ = reader.ReadUInt32();
        string wave = new string(reader.ReadChars(4));
        if (!string.Equals(riff, "RIFF", StringComparison.Ordinal) || !string.Equals(wave, "WAVE", StringComparison.Ordinal))
        {
            return null;
        }

        ushort formatTag = 0;
        ushort channels = 0;
        uint sampleRate = 0;
        ushort bitsPerSample = 0;
        long dataStart = 0;
        uint dataBytes = 0;
        Span<byte> idBytes = stackalloc byte[4];
        Span<byte> sizeBytes = stackalloc byte[4];

        while (stream.Position + 8 <= stream.Length)
        {
            _ = stream.Read(idBytes);
            string chunkId = Encoding.ASCII.GetString(idBytes);
            _ = stream.Read(sizeBytes);
            uint chunkSize = BinaryPrimitives.ReadUInt32LittleEndian(sizeBytes);
            long contentStart = stream.Position;

            if (chunkId == "fmt " && chunkSize >= 16)
            {
                formatTag = reader.ReadUInt16();
                channels = reader.ReadUInt16();
                sampleRate = reader.ReadUInt32();
                _ = reader.ReadUInt32();
                _ = reader.ReadUInt16();
                bitsPerSample = reader.ReadUInt16();
            }
            else if (chunkId == "data")
            {
                dataStart = contentStart;
                dataBytes = chunkSize;
                break;
            }

            stream.Position = contentStart + chunkSize + (chunkSize % 2);
        }

        if (dataStart == 0 || dataBytes == 0)
        {
            return null;
        }

        TimeSpan? duration = null;
        if (channels > 0 && sampleRate > 0 && bitsPerSample > 0)
        {
            double bytesPerSecond = sampleRate * channels * (bitsPerSample / 8.0);
            if (bytesPerSecond > 0)
            {
                duration = TimeSpan.FromSeconds(dataBytes / bytesPerSecond);
            }
        }

        MixMediaMetadata metadata = new MixMediaMetadata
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

        return new WavStream(filePath, metadata, dataStart, dataBytes);
    }
}
