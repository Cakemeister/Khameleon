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

using System.Runtime.InteropServices;
using SkiaSharp;
using Khameleon.LibCore.IO;

namespace Khameleon.Backend;

internal static class RasterImageLoader
{
    public sealed class TexturePixels
    {
        public TexturePixels(byte[] pixels, int width, int height, int stride)
        {
            Pixels = pixels;
            Width = width;
            Height = height;
            Stride = stride;
        }

        public byte[] Pixels { get; }

        public int Width { get; }

        public int Height { get; }

        public int Stride { get; }
    }

    public static TexturePixels? LoadTexturePixels(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return null;
        }

        using FileStream fileStream = File.OpenRead(path);
        return LoadTexturePixels(fileStream);
    }

    public static TexturePixels? LoadTexturePixels(byte[] encodedBytes)
    {
        if (encodedBytes.Length == 0)
        {
            return null;
        }

        using MemoryStream stream = new MemoryStream(encodedBytes, writable: false);
        return LoadTexturePixels(stream);
    }

    private static TexturePixels? LoadTexturePixels(Stream stream)
    {
        using SKManagedStream skStream = new SKManagedStream(stream);
        using SKCodec? codec = SKCodec.Create(skStream);
        if (codec is null || codec.Info.Width <= 0 || codec.Info.Height <= 0)
        {
            return null;
        }

        SKImageInfo info = new SKImageInfo(
            codec.Info.Width,
            codec.Info.Height,
            SKColorType.Bgra8888,
            SKAlphaType.Unpremul);
        using SKBitmap bitmap = new SKBitmap(info);
        SKCodecResult result = codec.GetPixels(info, bitmap.GetPixels());
        if (result != SKCodecResult.Success && result != SKCodecResult.IncompleteInput)
        {
            return null;
        }

        int byteCount = info.BytesSize;
        byte[] pixels = new byte[byteCount];
        Marshal.Copy(bitmap.GetPixels(), pixels, 0, byteCount);
        ApplyAlphaSidecar(stream, pixels, info.Width, info.Height, info.RowBytes);
        return new TexturePixels(pixels, info.Width, info.Height, info.RowBytes);
    }

    private static void ApplyAlphaSidecar(Stream source, byte[] pixels, int width, int height, int stride)
    {
        if (source is not FileStream fileStream ||
            width <= 0 || height <= 0 || stride < width * 4)
        {
            return;
        }

        string alphaPath = fileStream.Name + ".alpha8";
        if (!CaseInsensitivePath.TryResolveFile(alphaPath, out alphaPath))
        {
            return;
        }

        byte[] alpha;
        try
        {
            alpha = File.ReadAllBytes(alphaPath);
        }
        catch
        {
            return;
        }

        if (alpha.Length != checked(width * height))
        {
            return;
        }

        for (int y = 0; y < height; y++)
        {
            int pixelOffset = y * stride + 3;
            // Legacy W3D alpha continuations use bottom-up scanlines while
            // the embedded JPEG and Skia bitmap use top-down scanlines.
            int alphaOffset = (height - 1 - y) * width;
            for (int x = 0; x < width; x++, pixelOffset += 4, alphaOffset++)
            {
                pixels[pixelOffset] = (byte)((pixels[pixelOffset] * alpha[alphaOffset] + 127) / 255);
            }
        }
    }

    public static TexturePixels? CreateTiledTexturePixels(TexturePixels source, int repeatColumns, int repeatRows, int maxDimension)
    {
        if (source.Width <= 0 || source.Height <= 0 || source.Stride < source.Width * 4)
        {
            return null;
        }

        repeatColumns = Math.Max(1, repeatColumns);
        repeatRows = Math.Max(1, repeatRows);
        maxDimension = Math.Max(1, maxDimension);
        int tileWidth = Math.Max(1, Math.Min(source.Width, maxDimension / repeatColumns));
        int tileHeight = Math.Max(1, Math.Min(source.Height, maxDimension / repeatRows));
        int outputWidth = tileWidth * repeatColumns;
        int outputHeight = tileHeight * repeatRows;
        int outputStride = outputWidth * 4;
        byte[] outputPixels = new byte[outputStride * outputHeight];

        for (int repeatY = 0; repeatY < repeatRows; repeatY++)
        {
            for (int repeatX = 0; repeatX < repeatColumns; repeatX++)
            {
                CopyResizedTile(source, outputPixels, outputStride, repeatX * tileWidth, repeatY * tileHeight, tileWidth, tileHeight);
            }
        }

        return new TexturePixels(outputPixels, outputWidth, outputHeight, outputStride);
    }

    private static void CopyResizedTile(
        TexturePixels source,
        byte[] outputPixels,
        int outputStride,
        int destinationX,
        int destinationY,
        int tileWidth,
        int tileHeight)
    {
        int sourceRowBytes = source.Width * 4;
        for (int y = 0; y < tileHeight; y++)
        {
            int sourceY = tileHeight == source.Height
                ? y
                : Math.Min(source.Height - 1, (int)((long)y * source.Height / tileHeight));
            int destinationOffset = ((destinationY + y) * outputStride) + (destinationX * 4);
            if (tileWidth == source.Width)
            {
                Buffer.BlockCopy(source.Pixels, sourceY * source.Stride, outputPixels, destinationOffset, sourceRowBytes);
                continue;
            }

            int sourceRowOffset = sourceY * source.Stride;
            for (int x = 0; x < tileWidth; x++)
            {
                int sourceX = Math.Min(source.Width - 1, (int)((long)x * source.Width / tileWidth));
                int sourceOffset = sourceRowOffset + (sourceX * 4);
                int outputOffset = destinationOffset + (x * 4);
                outputPixels[outputOffset] = source.Pixels[sourceOffset];
                outputPixels[outputOffset + 1] = source.Pixels[sourceOffset + 1];
                outputPixels[outputOffset + 2] = source.Pixels[sourceOffset + 2];
                outputPixels[outputOffset + 3] = source.Pixels[sourceOffset + 3];
            }
        }
    }
}
