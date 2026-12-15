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
using System.IO.Compression;

namespace Khameleon.Ffmpeg;

public static class AviPreviewFrameExtractor
{
    public static int ExtractFirstFrameToPng(string inputPath, string outputPath)
    {
        if (!File.Exists(inputPath))
        {
            return 2;
        }

        string? outputDirectory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrWhiteSpace(outputDirectory))
        {
            Directory.CreateDirectory(outputDirectory);
        }

        if (File.Exists(outputPath))
        {
            File.Delete(outputPath);
        }

        using IMovieFrameSource? frameSource = MovieFrameSourceFactory.Open(inputPath);
        if (frameSource is null)
        {
            return 3;
        }

        if (!frameSource.CanDecode)
        {
            return 4;
        }

        MoviePixelFrame? frame = frameSource.GetPixelFrame(0L);
        if (frame is null)
        {
            return 5;
        }

        WritePng(frame, outputPath);
        return 0;
    }

    private static void WritePng(MoviePixelFrame frame, string outputPath)
    {
        using FileStream stream = File.Create(outputPath);
        stream.Write([137, 80, 78, 71, 13, 10, 26, 10]);

        Span<byte> ihdr = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr[0..4], frame.Width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr[4..8], frame.Height);
        ihdr[8] = 8;
        ihdr[9] = 6;
        ihdr[10] = 0;
        ihdr[11] = 0;
        ihdr[12] = 0;
        WriteChunk(stream, "IHDR", ihdr);

        byte[] imageData = ConvertBgraToPngScanlines(frame);
        using MemoryStream compressed = new();
        using (ZLibStream zlib = new(compressed, CompressionLevel.Fastest, leaveOpen: true))
        {
            zlib.Write(imageData);
        }

        WriteChunk(stream, "IDAT", compressed.ToArray());
        WriteChunk(stream, "IEND", []);
    }

    private static byte[] ConvertBgraToPngScanlines(MoviePixelFrame frame)
    {
        int rowBytes = checked(frame.Width * 4);
        if (frame.Stride < rowBytes)
        {
            throw new InvalidOperationException("Movie pixel frame has an unexpected stride.");
        }

        byte[] result = new byte[checked((rowBytes + 1) * frame.Height)];
        for (int y = 0; y < frame.Height; y++)
        {
            int sourceRow = y * frame.Stride;
            int destinationRow = y * (rowBytes + 1);
            result[destinationRow] = 0;
            int destination = destinationRow + 1;
            for (int x = 0; x < frame.Width; x++)
            {
                int source = sourceRow + (x * 4);
                result[destination++] = frame.Pixels[source + 2];
                result[destination++] = frame.Pixels[source + 1];
                result[destination++] = frame.Pixels[source];
                result[destination++] = frame.Pixels[source + 3];
            }
        }

        return result;
    }

    private static void WriteChunk(Stream stream, string type, ReadOnlySpan<byte> data)
    {
        Span<byte> lengthBytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(lengthBytes, data.Length);
        stream.Write(lengthBytes);

        byte[] typeBytes = new byte[4];
        for (int i = 0; i < 4; i++)
        {
            typeBytes[i] = (byte)type[i];
        }

        stream.Write(typeBytes);
        stream.Write(data);

        Span<byte> crcBytes = stackalloc byte[4];
        uint crc = Crc32(typeBytes, data);
        BinaryPrimitives.WriteUInt32BigEndian(crcBytes, crc);
        stream.Write(crcBytes);
    }

    private static uint Crc32(ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        uint crc = 0xffffffffu;
        crc = UpdateCrc32(crc, type);
        crc = UpdateCrc32(crc, data);
        return crc ^ 0xffffffffu;
    }

    private static uint UpdateCrc32(uint crc, ReadOnlySpan<byte> data)
    {
        foreach (byte value in data)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xedb88320u : crc >> 1;
            }
        }

        return crc;
    }
}
