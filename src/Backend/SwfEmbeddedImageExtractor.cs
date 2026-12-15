/* -------------------------------------------------------------------------
*    __  __  _                                   _
*   | | / / | |__     ___    ________      __   | |    __     __     _____
*   |  / /  |  _  \  /   \  /  _   _ \   /`__'\ | |  /`__'\  /   \  |  _  |
*   |  \ \  | | | | |  O  | | | | | | | |  ___/ | | |  ___/ |  O  | | | | |
*   |_| \_\ |_| |_|  \_/|_| |_| |_| |_|  \___\  |_|  \___|  \___/  |_| |_|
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

using System.IO.Compression;

namespace Khameleon.Backend;

internal static class SwfEmbeddedImageExtractor
{
    private const int TagEnd = 0;
    private const int TagDefineBits = 6;
    private const int TagDefineBitsJpeg2 = 21;
    private const int TagDefineBitsJpeg3 = 35;

    public static RasterImageLoader.TexturePixels? TryExtractFirstTexturePixels(string swfPath)
    {
        if (string.IsNullOrWhiteSpace(swfPath) || !File.Exists(swfPath))
        {
            return null;
        }

        try
        {
            byte[] swfBytes = File.ReadAllBytes(swfPath);
            byte[]? body = ReadSwfBody(swfBytes);
            if (body is null)
            {
                return null;
            }

            int tagOffset = GetFirstTagOffset(body);
            while (tagOffset + 2 <= body.Length)
            {
                ushort tagHeader = BitConverter.ToUInt16(body, tagOffset);
                tagOffset += 2;
                int tagCode = tagHeader >> 6;
                uint tagLength = (uint)(tagHeader & 0x3f);
                if (tagLength == 0x3f)
                {
                    if (tagOffset + 4 > body.Length)
                    {
                        return null;
                    }

                    tagLength = BitConverter.ToUInt32(body, tagOffset);
                    tagOffset += 4;
                }

                if (tagLength > int.MaxValue || tagOffset + tagLength > body.Length)
                {
                    return null;
                }

                if (TryExtractJpegPayload(body, tagOffset, (int)tagLength, tagCode, out byte[]? jpegBytes) &&
                    jpegBytes is not null)
                {
                    RasterImageLoader.TexturePixels? pixels = RasterImageLoader.LoadTexturePixels(jpegBytes);
                    if (pixels is not null)
                    {
                        return pixels;
                    }
                }

                tagOffset += (int)tagLength;
                if (tagCode == TagEnd)
                {
                    break;
                }
            }
        }
        catch
        {
        }

        return null;
    }

    private static byte[]? ReadSwfBody(byte[] swfBytes)
    {
        if (swfBytes.Length < 8)
        {
            return null;
        }

        string signature = System.Text.Encoding.ASCII.GetString(swfBytes, 0, 3);
        if (signature == "FWS")
        {
            return swfBytes[8..];
        }

        if (signature != "CWS" || swfBytes.Length < 14)
        {
            return null;
        }

        using MemoryStream compressedStream = new MemoryStream(swfBytes, 10, swfBytes.Length - 14, writable: false);
        using DeflateStream deflateStream = new DeflateStream(compressedStream, CompressionMode.Decompress);
        using MemoryStream decompressedStream = new MemoryStream();
        deflateStream.CopyTo(decompressedStream);
        return decompressedStream.ToArray();
    }

    private static int GetFirstTagOffset(byte[] body)
    {
        if (body.Length == 0)
        {
            return 0;
        }

        int rectBits = ReadBits(body, 0, 5);
        int rectBitLength = 5 + (rectBits * 4);
        int rectByteLength = (rectBitLength + 7) / 8;
        return rectByteLength + 4;
    }

    private static bool TryExtractJpegPayload(
        byte[] body,
        int tagOffset,
        int tagLength,
        int tagCode,
        out byte[]? jpegBytes)
    {
        jpegBytes = null;
        if (tagLength < 3)
        {
            return false;
        }

        int jpegOffset;
        int jpegLength;
        if (tagCode == TagDefineBits || tagCode == TagDefineBitsJpeg2)
        {
            jpegOffset = tagOffset + 2;
            jpegLength = tagLength - 2;
        }
        else if (tagCode == TagDefineBitsJpeg3)
        {
            if (tagLength < 7)
            {
                return false;
            }

            uint alphaDataOffset = BitConverter.ToUInt32(body, tagOffset + 2);
            if (alphaDataOffset > int.MaxValue || alphaDataOffset == 0)
            {
                return false;
            }

            jpegOffset = tagOffset + 6;
            jpegLength = (int)alphaDataOffset;
        }
        else
        {
            return false;
        }

        if (jpegLength < 4 ||
            jpegOffset < 0 ||
            jpegOffset + jpegLength > body.Length ||
            body[jpegOffset] != 0xff ||
            body[jpegOffset + 1] != 0xd8)
        {
            return false;
        }

        jpegBytes = new byte[jpegLength];
        Buffer.BlockCopy(body, jpegOffset, jpegBytes, 0, jpegLength);
        return true;
    }

    private static int ReadBits(byte[] data, int startBit, int bitCount)
    {
        int value = 0;
        for (int bit = 0; bit < bitCount; bit++)
        {
            int bitIndex = startBit + bit;
            if (bitIndex / 8 >= data.Length)
            {
                return value;
            }

            int sourceByte = data[bitIndex / 8];
            int sourceBit = (sourceByte >> (7 - (bitIndex % 8))) & 1;
            value = (value << 1) | sourceBit;
        }

        return value;
    }
}
