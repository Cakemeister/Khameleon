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
using System.Runtime.InteropServices;
using System.Text;

namespace Khameleon.Backend;

internal static class SdlPngImageWriter
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static void WriteArgb32Png(string filePath, IntPtr argb32Pixels, int pitch, int width, int height)
    {
        if (argb32Pixels == IntPtr.Zero)
        {
            throw new ArgumentException("Pixel buffer cannot be null.", nameof(argb32Pixels));
        }

        if (width <= 0 || height <= 0 || pitch < checked(width * 4))
        {
            throw new ArgumentOutOfRangeException(nameof(width), "PNG dimensions and pitch must describe a valid ARGB32 buffer.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        using FileStream stream = File.Create(filePath);
        stream.Write(PngSignature);
        WritePngImage(stream, argb32Pixels, pitch, width, height);
    }

    internal static void WritePngImage(Stream stream, IntPtr argb32Pixels, int pitch, int width, int height)
    {
        Span<byte> ihdr = stackalloc byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(ihdr[..4], (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(ihdr.Slice(4, 4), (uint)height);
        ihdr[8] = 8;
        ihdr[9] = 6;
        ihdr[10] = 0;
        ihdr[11] = 0;
        ihdr[12] = 0;
        WriteChunk(stream, "IHDR", ihdr);

        byte[] sourceRow = new byte[checked(width * 4)];
        byte[] rgbaRow = new byte[checked(width * 4 + 1)];
        using MemoryStream compressed = new();
        using (ZLibStream zlib = new(compressed, CompressionLevel.Fastest, leaveOpen: true))
        {
            for (int y = 0; y < height; y++)
            {
                Marshal.Copy(IntPtr.Add(argb32Pixels, y * pitch), sourceRow, 0, sourceRow.Length);
                rgbaRow[0] = 0;
                for (int x = 0; x < width; x++)
                {
                    int sourceOffset = x * 4;
                    int destinationOffset = 1 + sourceOffset;
                    rgbaRow[destinationOffset] = sourceRow[sourceOffset + 2];
                    rgbaRow[destinationOffset + 1] = sourceRow[sourceOffset + 1];
                    rgbaRow[destinationOffset + 2] = sourceRow[sourceOffset];
                    rgbaRow[destinationOffset + 3] = sourceRow[sourceOffset + 3];
                }

                zlib.Write(rgbaRow, 0, rgbaRow.Length);
            }
        }

        WriteChunk(stream, "IDAT", compressed.ToArray());
        WriteChunk(stream, "IEND", ReadOnlySpan<byte>.Empty);
    }

    internal static void WriteChunk(Stream stream, string type, ReadOnlySpan<byte> data)
    {
        Span<byte> lengthBytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(lengthBytes, (uint)data.Length);
        stream.Write(lengthBytes);

        Span<byte> typeBytes = stackalloc byte[4];
        Encoding.ASCII.GetBytes(type, typeBytes);
        stream.Write(typeBytes);
        stream.Write(data);

        PngCrc32 crc = new();
        crc.Update(typeBytes);
        crc.Update(data);
        Span<byte> crcBytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crcBytes, crc.Value);
        stream.Write(crcBytes);
    }

    internal struct PngCrc32
    {
        private uint _value;

        public PngCrc32()
        {
            _value = 0xFFFFFFFF;
        }

        public uint Value => ~_value;

        public void Update(ReadOnlySpan<byte> bytes)
        {
            foreach (byte current in bytes)
            {
                _value ^= current;
                for (int bit = 0; bit < 8; bit++)
                {
                    uint mask = (uint)-(int)(_value & 1);
                    _value = (_value >> 1) ^ (0xEDB88320u & mask);
                }
            }
        }
    }
}
