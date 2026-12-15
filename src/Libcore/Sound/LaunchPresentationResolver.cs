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
using Khameleon.LibCore.Configuration;
using Khameleon.LibCore.Input;
using Khameleon.LibCore.IO;

namespace Khameleon.LibCore.Sound;

public static class LaunchPresentationResolver
{
    public static TimeSpan ResolveDuration(Params config, SoundMap soundMap, string appRoot)
    {
        TimeSpan soundDuration = ResolveEventSoundDuration(soundMap, EventCode.Select, appRoot);
        TimeSpan extraDuration = TimeSpan.FromMilliseconds(Math.Max(0, config.LaunchStateExtraMilliseconds));
        return soundDuration + extraDuration;
    }

    public static TimeSpan ResolveEventSoundDuration(SoundMap soundMap, EventCode eventCode, string appRoot)
    {
        SoundMapEntry? entry = soundMap.FindEntry(eventCode);
        if (entry is null)
        {
            return TimeSpan.Zero;
        }

        foreach (string soundFile in entry.SoundFiles)
        {
            string resolvedPath = ResolvePath(appRoot, soundFile);
            TimeSpan duration = ResolveWaveDuration(resolvedPath);
            if (duration > TimeSpan.Zero)
            {
                return duration;
            }
        }

        return TimeSpan.Zero;
    }

    public static TimeSpan ResolveWaveDuration(string filePath)
    {
        if (!CaseInsensitivePath.TryResolveFile(filePath, out filePath))
        {
            return TimeSpan.Zero;
        }

        try
        {
            using FileStream stream = File.OpenRead(filePath);
            using BinaryReader reader = new BinaryReader(stream);

            if (!ReadFourCc(reader).Equals("RIFF", StringComparison.Ordinal))
            {
                return TimeSpan.Zero;
            }

            _ = reader.ReadUInt32();
            if (!ReadFourCc(reader).Equals("WAVE", StringComparison.Ordinal))
            {
                return TimeSpan.Zero;
            }

            uint byteRate = 0;
            ushort blockAlign = 0;
            uint sampleRate = 0;
            uint dataSize = 0;

            while (stream.Position + 8 <= stream.Length)
            {
                string chunkId = ReadFourCc(reader);
                uint chunkSize = reader.ReadUInt32();
                long chunkStart = stream.Position;
                long nextChunk = Math.Min(stream.Length, chunkStart + chunkSize + (chunkSize & 1U));

                if (chunkId.Equals("fmt ", StringComparison.Ordinal) && chunkSize >= 16)
                {
                    _ = reader.ReadUInt16();
                    _ = reader.ReadUInt16();
                    sampleRate = reader.ReadUInt32();
                    byteRate = reader.ReadUInt32();
                    blockAlign = reader.ReadUInt16();
                }
                else if (chunkId.Equals("data", StringComparison.Ordinal))
                {
                    dataSize = chunkSize;
                }

                stream.Position = nextChunk;

                if (dataSize > 0 && (byteRate > 0 || (sampleRate > 0 && blockAlign > 0)))
                {
                    break;
                }
            }

            if (dataSize == 0)
            {
                return TimeSpan.Zero;
            }

            if (byteRate > 0)
            {
                return TimeSpan.FromSeconds(dataSize / (double)byteRate);
            }

            return sampleRate > 0 && blockAlign > 0
                ? TimeSpan.FromSeconds(dataSize / (double)blockAlign / sampleRate)
                : TimeSpan.Zero;
        }
        catch
        {
            return TimeSpan.Zero;
        }
    }

    private static string ResolvePath(string appRoot, string path)
        => Path.IsPathRooted(path)
            ? path
            : Path.GetFullPath(Path.Combine(appRoot, path));

    private static string ReadFourCc(BinaryReader reader)
    {
        Span<char> chars = stackalloc char[4];
        for (int i = 0; i < chars.Length; i++)
        {
            chars[i] = (char)reader.ReadByte();
        }

        return new string(chars);
    }
}
