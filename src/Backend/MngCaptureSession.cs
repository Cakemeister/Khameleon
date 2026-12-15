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

internal sealed class MngCaptureSession : IDisposable
{
    private const uint TicksPerSecond = 60;
    private readonly Dictionary<string, MngStreamWriter> _writers = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _configuredPath;
    private readonly string _appRoot;
    private readonly string? _captureDirectory;
    private readonly Action<string>? _logInfo;
    private readonly Action<string>? _logWarn;
    private bool _disposed;

    private MngCaptureSession(string configuredPath, string appRoot, string? captureDirectory, Action<string>? logInfo, Action<string>? logWarn)
    {
        _configuredPath = configuredPath;
        _appRoot = appRoot;
        _captureDirectory = captureDirectory;
        _logInfo = logInfo;
        _logWarn = logWarn;
    }

    public static MngCaptureSession Create(string configuredPath, string appRoot, Action<string>? logInfo, Action<string>? logWarn)
    {
        string trimmedPath = string.IsNullOrWhiteSpace(configuredPath)
            ? Path.Combine("mng-captures")
            : configuredPath.Trim();
        string fullPath = Path.IsPathRooted(trimmedPath)
            ? trimmedPath
            : Path.Combine(appRoot, trimmedPath);

        string? captureDirectory = null;
        if (!IsMngFilePath(fullPath))
        {
            captureDirectory = Path.Combine(fullPath, DateTimeOffset.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture));
            Directory.CreateDirectory(captureDirectory);
            logInfo?.Invoke($"MNG capture enabled: path={captureDirectory}");
        }
        else
        {
            string? directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            logInfo?.Invoke($"MNG capture enabled: file={fullPath}");
        }

        return new MngCaptureSession(fullPath, appRoot, captureDirectory, logInfo, logWarn);
    }

    public void WriteFrame(string rendererLabel, int width, int height, IntPtr argb32Pixels, int pitch, long frameTicks, bool sourceIsRgba = false)
    {
        if (_disposed || argb32Pixels == IntPtr.Zero || width <= 0 || height <= 0 || pitch <= 0)
        {
            return;
        }

        MngStreamWriter writer = GetOrCreateWriter(rendererLabel, width, height);
        if (!writer.TryAcceptFrame(width, height))
        {
            return;
        }

        writer.WriteFrame(argb32Pixels, pitch, frameTicks, sourceIsRgba);
    }

    public void CloseWriter(string rendererLabel)
    {
        if (!_writers.Remove(rendererLabel, out MngStreamWriter? writer))
        {
            return;
        }

        writer.Dispose();
        _logInfo?.Invoke($"MNG capture closed for {rendererLabel}: {writer.FilePath}");
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (KeyValuePair<string, MngStreamWriter> pair in _writers)
        {
            pair.Value.Dispose();
            _logInfo?.Invoke($"MNG capture closed for {pair.Key}: {pair.Value.FilePath}");
        }

        _writers.Clear();
    }

    private MngStreamWriter GetOrCreateWriter(string rendererLabel, int width, int height)
    {
        if (_writers.TryGetValue(rendererLabel, out MngStreamWriter? writer))
        {
            return writer;
        }

        string filePath = ResolveFilePath(rendererLabel);
        writer = new MngStreamWriter(filePath, width, height, TicksPerSecond, _logWarn);
        _writers.Add(rendererLabel, writer);
        _logInfo?.Invoke($"MNG capture writing {rendererLabel}: {filePath}");
        return writer;
    }

    private string ResolveFilePath(string rendererLabel)
    {
        string safeLabel = MakeSafeFileName(rendererLabel);
        if (!string.IsNullOrWhiteSpace(_captureDirectory))
        {
            return Path.Combine(_captureDirectory, $"{safeLabel}.mng");
        }

        string directory = Path.GetDirectoryName(_configuredPath) ?? _appRoot;
        string baseName = Path.GetFileNameWithoutExtension(_configuredPath);
        string extension = Path.GetExtension(_configuredPath);
        string fileName = rendererLabel.Equals("primary", StringComparison.OrdinalIgnoreCase)
            ? $"{baseName}{extension}"
            : $"{baseName}-{safeLabel}{extension}";
        return Path.Combine(directory, fileName);
    }

    private static bool IsMngFilePath(string path)
        => Path.GetExtension(path).Equals(".mng", StringComparison.OrdinalIgnoreCase);

    private static string MakeSafeFileName(string value)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        StringBuilder builder = new(value.Length);
        foreach (char c in value)
        {
            builder.Append(invalid.Contains(c) ? '_' : c);
        }

        return builder.Length == 0 ? "window" : builder.ToString();
    }

    private sealed class MngStreamWriter : IDisposable
    {
        private static readonly byte[] MngSignature = [0x8A, 0x4D, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        private readonly FileStream _stream;
        private readonly int _width;
        private readonly int _height;
        private readonly uint _ticksPerSecond;
        private readonly Action<string>? _logWarn;
        private readonly byte[] _sourceRow;
        private readonly byte[] _rgbaRow;
        private readonly HashSet<string> _warnings = new(StringComparer.Ordinal);
        private uint _frameCount;
        private bool _disposed;

        public MngStreamWriter(string filePath, int width, int height, uint ticksPerSecond, Action<string>? logWarn)
        {
            FilePath = filePath;
            _width = width;
            _height = height;
            _ticksPerSecond = ticksPerSecond;
            _logWarn = logWarn;
            _sourceRow = new byte[checked(width * 4)];
            _rgbaRow = new byte[checked((width * 4) + 1)];
            _stream = new FileStream(filePath, FileMode.Create, FileAccess.ReadWrite, FileShare.Read);
            _stream.Write(MngSignature);
            WriteMhdr(frameCount: 0, playTime: 0);
        }

        public string FilePath { get; }

        public bool TryAcceptFrame(int width, int height)
        {
            if (width == _width && height == _height)
            {
                return true;
            }

            WarnOnce(
                "dimensions",
                $"MNG capture skipped frame for {FilePath}: renderer dimensions changed from {_width}x{_height} to {width}x{height}.");
            return false;
        }

        public void WriteFrame(IntPtr argb32Pixels, int pitch, long frameTicks, bool sourceIsRgba)
        {
            if (_disposed)
            {
                return;
            }

            WriteFram();
            WritePngImage(argb32Pixels, pitch, sourceIsRgba);
            _frameCount++;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            WriteChunk("MEND", ReadOnlySpan<byte>.Empty);
            long endPosition = _stream.Position;
            _stream.Position = MngSignature.Length;
            WriteMhdr(_frameCount, _frameCount);
            _stream.Position = endPosition;
            _stream.Flush();
            _stream.Dispose();
        }

        private void WriteMhdr(uint frameCount, uint playTime)
        {
            Span<byte> data = stackalloc byte[28];
            BinaryPrimitives.WriteUInt32BigEndian(data[..4], (uint)_width);
            BinaryPrimitives.WriteUInt32BigEndian(data.Slice(4, 4), (uint)_height);
            BinaryPrimitives.WriteUInt32BigEndian(data.Slice(8, 4), _ticksPerSecond);
            BinaryPrimitives.WriteUInt32BigEndian(data.Slice(12, 4), 0);
            BinaryPrimitives.WriteUInt32BigEndian(data.Slice(16, 4), frameCount);
            BinaryPrimitives.WriteUInt32BigEndian(data.Slice(20, 4), playTime);
            BinaryPrimitives.WriteUInt32BigEndian(data.Slice(24, 4), 0);
            WriteChunk("MHDR", data);
        }

        private void WriteFram()
        {
            Span<byte> data = stackalloc byte[10];
            data[0] = 4;
            data[1] = 0;
            data[2] = 2;
            data[3] = 0;
            data[4] = 0;
            data[5] = 0;
            BinaryPrimitives.WriteUInt32BigEndian(data.Slice(6, 4), 1);
            WriteChunk("FRAM", data);
        }

        private void WritePngImage(IntPtr argb32Pixels, int pitch, bool sourceIsRgba)
        {
            Span<byte> ihdr = stackalloc byte[13];
            BinaryPrimitives.WriteUInt32BigEndian(ihdr[..4], (uint)_width);
            BinaryPrimitives.WriteUInt32BigEndian(ihdr.Slice(4, 4), (uint)_height);
            ihdr[8] = 8;
            ihdr[9] = 6;
            ihdr[10] = 0;
            ihdr[11] = 0;
            ihdr[12] = 0;
            WriteChunk("IHDR", ihdr);

            using MemoryStream compressed = new();
            using (ZLibStream zlib = new(compressed, CompressionLevel.Fastest, leaveOpen: true))
            {
                for (int y = 0; y < _height; y++)
                {
                    Marshal.Copy(IntPtr.Add(argb32Pixels, y * pitch), _sourceRow, 0, _sourceRow.Length);
                    _rgbaRow[0] = 0;
                    for (int x = 0; x < _width; x++)
                    {
                        int sourceOffset = x * 4;
                        int destinationOffset = 1 + sourceOffset;
                        _rgbaRow[destinationOffset] = _sourceRow[sourceOffset + (sourceIsRgba ? 0 : 2)];
                        _rgbaRow[destinationOffset + 1] = _sourceRow[sourceOffset + 1];
                        _rgbaRow[destinationOffset + 2] = _sourceRow[sourceOffset + (sourceIsRgba ? 2 : 0)];
                        _rgbaRow[destinationOffset + 3] = _sourceRow[sourceOffset + 3];
                    }

                    zlib.Write(_rgbaRow, 0, _rgbaRow.Length);
                }
            }

            WriteChunk("IDAT", compressed.ToArray());
            WriteChunk("IEND", ReadOnlySpan<byte>.Empty);
        }

        private void WriteChunk(string type, ReadOnlySpan<byte> data)
        {
            Span<byte> lengthBytes = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(lengthBytes, (uint)data.Length);
            _stream.Write(lengthBytes);

            Span<byte> typeBytes = stackalloc byte[4];
            Encoding.ASCII.GetBytes(type, typeBytes);
            _stream.Write(typeBytes);
            _stream.Write(data);

            Crc32 crc = new();
            crc.Update(typeBytes);
            crc.Update(data);
            Span<byte> crcBytes = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(crcBytes, crc.Value);
            _stream.Write(crcBytes);
        }

        private void WarnOnce(string key, string message)
        {
            if (_warnings.Add(key))
            {
                _logWarn?.Invoke(message);
            }
        }
    }

    private struct Crc32
    {
        private uint _value;

        public Crc32()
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
