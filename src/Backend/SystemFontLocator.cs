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

using System.Diagnostics;
using System.Text;
using Khameleon.LibCore.IO;

namespace Khameleon.Backend;

// One face of a font file. FaceIndex is non-zero only for the later faces of a collection (.ttc/.otc).
internal readonly record struct FontFace(string Path, int FaceIndex);

// Finds fonts installed on the operating system, or in the System Font Path folder. SDL_ttf opens fonts by file
// path only, so a font a skin names but Khameleon does not ship has to be located on disk. The folders searched
// come from Libcore's FontDirectories (Configure sets them); subfolders are searched too, as distros nest them.
// Every face is indexed once by file name, by file name without extension, and by the family names in the
// font's own 'name' table (name IDs 1 and 16), which is what skins and OS font pickers call a font: the
// file for "Segoe UI Symbol" is seguisym.ttf, so only the name table connects the two. Within a family the
// regular face is preferred.
internal static class SystemFontLocator
{
    private static readonly string[] FontExtensions = [".ttf", ".otf", ".ttc", ".otc", ".fon", ".fnt"];
    private static readonly object ConfigureLock = new();
    private static IReadOnlyList<string> _directories = FontDirectories.GetPlatformDirectories();
    private static Lazy<FontIndex> Index = CreateIndex(_directories);
    private static readonly Lazy<FontFace?> DefaultSans = new(FindDefaultSansFont, LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly Lazy<IReadOnlyList<FontFace>> SymbolFallbacks = new(FindSymbolFallbackFonts, LazyThreadSafetyMode.ExecutionAndPublication);

    private sealed class FontIndex
    {
        public readonly Dictionary<string, FontFace> ByFileName = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, FontFace> ByStem = new(StringComparer.Ordinal);
        public readonly Dictionary<string, (FontFace Face, bool IsRegular)> ByFamily = new(StringComparer.Ordinal);
    }

    // Sets the folders searched (FontDirectories.GetSearchDirectories), before the first lookup. Setting different
    // ones later indexes them again.
    public static void Configure(IReadOnlyList<string> directories)
    {
        lock (ConfigureLock)
        {
            if (_directories.SequenceEqual(directories, StringComparer.Ordinal))
            {
                return;
            }

            _directories = directories.ToList();
            Index = CreateIndex(_directories);
        }
    }

    private static Lazy<FontIndex> CreateIndex(IReadOnlyList<string> directories)
        => new(() => BuildIndex(directories), LazyThreadSafetyMode.ExecutionAndPublication);

    // Builds the index on a worker thread so the first lookup during rendering does not wait for it.
    public static void WarmUp()
    {
        Lazy<FontIndex> index = Index;
        _ = Task.Run(() => _ = index.Value);
    }

    // A font installed on the system matching a file name or family name: "impact.ttf", "Impact",
    // "fonts\IMPACT.TTF" or "Segoe UI Symbol".
    public static FontFace? FindByName(string fontNameOrFile)
    {
        if (string.IsNullOrWhiteSpace(fontNameOrFile))
        {
            return null;
        }

        FontIndex index = Index.Value;
        string fileName = Path.GetFileName(fontNameOrFile.Trim().Replace('\\', '/'));
        if (index.ByFileName.TryGetValue(fileName, out FontFace byFile))
        {
            return byFile;
        }

        string family = Normalize(fontNameOrFile.Trim());
        if (family.Length > 0 && index.ByFamily.TryGetValue(family, out (FontFace Face, bool IsRegular) byFamily))
        {
            return byFamily.Face;
        }

        string stem = Normalize(Path.GetFileNameWithoutExtension(fileName));
        if (stem.Length > 0 && index.ByFamily.TryGetValue(stem, out (FontFace Face, bool IsRegular) byStemFamily))
        {
            return byStemFamily.Face;
        }

        return stem.Length > 0 && index.ByStem.TryGetValue(stem, out FontFace byStem) ? byStem : null;
    }

    // The platform's ordinary user-interface sans-serif font, or null if none is found.
    public static FontFace? DefaultSansFont => DefaultSans.Value;

    // Fonts with wide symbol coverage, used per character when the chosen font has no glyph for it.
    public static IReadOnlyList<FontFace> SymbolFallbackFonts => SymbolFallbacks.Value;

    private static FontIndex BuildIndex(IReadOnlyList<string> directories)
    {
        // Earlier folders win, so the System Font Path folder overrides installed fonts, and a user's own install
        // overrides the system copy on macOS and Linux.
        FontIndex index = new FontIndex();
        EnumerationOptions options = new()
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = 0,
            MaxRecursionDepth = 8
        };

        foreach (string directory in directories)
        {
            if (!Directory.Exists(directory))
            {
                continue;
            }

            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(directory, "*", options).ToList();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // An unreadable font folder only removes its fonts from the candidates.
                continue;
            }

            foreach (string file in files)
            {
                if (!FontExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }

                FontFace firstFace = new FontFace(file, 0);
                index.ByFileName.TryAdd(Path.GetFileName(file), firstFace);
                string stem = Normalize(Path.GetFileNameWithoutExtension(file));
                if (stem.Length > 0)
                {
                    index.ByStem.TryAdd(stem, firstFace);
                }

                foreach ((int faceIndex, IReadOnlyCollection<string> families, bool isRegular) in ReadFaceNames(file))
                {
                    FontFace face = new FontFace(file, faceIndex);
                    foreach (string family in families)
                    {
                        string key = Normalize(family);
                        if (key.Length == 0)
                        {
                            continue;
                        }

                        if (!index.ByFamily.TryGetValue(key, out (FontFace Face, bool IsRegular) existing) ||
                            (isRegular && !existing.IsRegular))
                        {
                            index.ByFamily[key] = (face, isRegular);
                        }
                    }
                }
            }
        }

        return index;
    }

    // Reads the family names and regular-ness of every face in an sfnt font (TrueType, OpenType or a
    // collection of either). Other formats (.fon, .fnt) and unreadable files yield nothing.
    private static IEnumerable<(int FaceIndex, IReadOnlyCollection<string> Families, bool IsRegular)> ReadFaceNames(string file)
    {
        List<(int, IReadOnlyCollection<string>, bool)> faces = [];
        try
        {
            using FileStream stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.RandomAccess);
            uint tag = ReadUInt32(stream, 0);
            if (tag == 0x74746366u)
            {
                // 'ttcf': a collection; the face table offsets follow the header.
                uint faceCount = Math.Min(ReadUInt32(stream, 8), 256u);
                for (int face = 0; face < faceCount; face++)
                {
                    uint offset = ReadUInt32(stream, 12 + (face * 4));
                    if (TryReadNames(stream, offset, out HashSet<string> families, out bool isRegular))
                    {
                        faces.Add((face, families, isRegular));
                    }
                }
            }
            else if (tag is 0x00010000u or 0x4F54544Fu or 0x74727565u)
            {
                // TrueType (1.0 or 'true') or CFF OpenType ('OTTO').
                if (TryReadNames(stream, 0, out HashSet<string> families, out bool isRegular))
                {
                    faces.Add((0, families, isRegular));
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or EndOfStreamException)
        {
            // A damaged or locked font file is simply left out of the family index.
        }

        return faces;
    }

    private static bool TryReadNames(FileStream stream, long fontOffset, out HashSet<string> families, out bool isRegular)
    {
        families = new HashSet<string>(StringComparer.Ordinal);
        isRegular = false;
        ushort tableCount = ReadUInt16(stream, fontOffset + 4);
        for (int table = 0; table < Math.Min((int)tableCount, 512); table++)
        {
            long record = fontOffset + 12 + (table * 16);
            if (ReadUInt32(stream, record) != 0x6E616D65u)
            {
                continue;
            }

            // The 'name' table.
            long nameOffset = ReadUInt32(stream, record + 8);
            ushort count = ReadUInt16(stream, nameOffset + 2);
            long storage = nameOffset + ReadUInt16(stream, nameOffset + 4);
            string? subfamily = null;
            for (int i = 0; i < Math.Min((int)count, 2048); i++)
            {
                long entry = nameOffset + 6 + (i * 12);
                ushort platformId = ReadUInt16(stream, entry);
                ushort languageId = ReadUInt16(stream, entry + 4);
                ushort nameId = ReadUInt16(stream, entry + 6);
                ushort length = ReadUInt16(stream, entry + 8);
                ushort offset = ReadUInt16(stream, entry + 10);
                if ((nameId != 1 && nameId != 2 && nameId != 16 && nameId != 17) || length == 0 || length > 512)
                {
                    continue;
                }

                byte[] bytes = ReadBytes(stream, storage + offset, length);
                string value = platformId == 1
                    ? Encoding.Latin1.GetString(bytes)
                    : Encoding.BigEndianUnicode.GetString(bytes);
                if (nameId is 1 or 16)
                {
                    families.Add(value);
                }
                else if (subfamily is null || nameId == 17 || languageId is 0x409 or 0)
                {
                    subfamily = value;
                }
            }

            isRegular = subfamily is null ||
                subfamily.Equals("Regular", StringComparison.OrdinalIgnoreCase) ||
                subfamily.Equals("Normal", StringComparison.OrdinalIgnoreCase) ||
                subfamily.Equals("Book", StringComparison.OrdinalIgnoreCase) ||
                subfamily.Equals("Roman", StringComparison.OrdinalIgnoreCase);
            return families.Count > 0;
        }

        return false;
    }

    private static FontFace? FindDefaultSansFont()
    {
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsMacOS())
        {
            // fontconfig knows the desktop's configured default; ask it before guessing names.
            string? configured = QueryFontconfig("sans-serif");
            if (configured is not null)
            {
                return new FontFace(configured, 0);
            }
        }

        string[] candidates = OperatingSystem.IsWindows()
            ? ["Segoe UI", "Arial", "Tahoma", "Verdana"]
            : OperatingSystem.IsMacOS()
                ? ["SFNS.ttf", "Helvetica", "Helvetica Neue", "Arial", "Geneva"]
                : ["DejaVu Sans", "Liberation Sans", "Noto Sans", "FreeSans", "Ubuntu", "Cantarell"];
        return FirstAvailable(candidates);
    }

    private static IReadOnlyList<FontFace> FindSymbolFallbackFonts()
    {
        string[] candidates = OperatingSystem.IsWindows()
            ? ["Segoe UI Symbol", "Segoe UI Emoji", "Segoe UI Historic", "Arial Unicode MS"]
            : OperatingSystem.IsMacOS()
                ? ["Apple Symbols", "Menlo", "Arial Unicode MS"]
                : ["DejaVu Sans", "Noto Sans Symbols 2", "Noto Sans Symbols", "Noto Sans Math", "Symbola", "FreeSerif"];

        List<FontFace> fonts = [];
        foreach (string candidate in candidates)
        {
            FontFace? face = FindByName(candidate);
            if (face is not null && !fonts.Contains(face.Value))
            {
                fonts.Add(face.Value);
            }
        }

        if (DefaultSansFont is { } defaultSans && !fonts.Contains(defaultSans))
        {
            fonts.Add(defaultSans);
        }

        return fonts;
    }

    private static FontFace? FirstAvailable(IEnumerable<string> candidates)
    {
        foreach (string candidate in candidates)
        {
            FontFace? face = FindByName(candidate);
            if (face is not null)
            {
                return face;
            }
        }

        return null;
    }

    private static string? QueryFontconfig(string pattern)
    {
        try
        {
            ProcessStartInfo startInfo = new("fc-match")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            startInfo.ArgumentList.Add("--format=%{file}");
            startInfo.ArgumentList.Add(pattern);

            using Process? process = Process.Start(startInfo);
            if (process is null)
            {
                return null;
            }

            Task<string> output = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit(2000))
            {
                process.Kill();
                return null;
            }

            string path = output.Result.Trim();
            return path.Length > 0 && File.Exists(path) ? path : null;
        }
        catch (Exception)
        {
            // fontconfig is not installed: fall back to the known family names.
            return null;
        }
    }

    private static string Normalize(string name)
    {
        StringBuilder builder = new StringBuilder(name.Length);
        foreach (char ch in name)
        {
            if (char.IsLetterOrDigit(ch))
            {
                builder.Append(char.ToLowerInvariant(ch));
            }
        }

        return builder.ToString();
    }

    private static byte[] ReadBytes(FileStream stream, long offset, int count)
    {
        byte[] buffer = new byte[count];
        stream.Position = offset;
        stream.ReadExactly(buffer);
        return buffer;
    }

    private static ushort ReadUInt16(FileStream stream, long offset)
    {
        byte[] bytes = ReadBytes(stream, offset, 2);
        return (ushort)((bytes[0] << 8) | bytes[1]);
    }

    private static uint ReadUInt32(FileStream stream, long offset)
    {
        byte[] bytes = ReadBytes(stream, offset, 4);
        return ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3];
    }
}
