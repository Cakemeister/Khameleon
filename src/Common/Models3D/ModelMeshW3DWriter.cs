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

using System.Numerics;
using System.Text;
using System.Buffers.Binary;

namespace Khameleon.Common.Models3D;

public sealed partial class ModelMeshW3D
{
    private const int W3dChunkPriority = unchecked((int)0xFFFFFF01);
    private const int W3dChunkFileReference = unchecked((int)0xFFFFFF02);
    private const int W3dChunkDiagnosticMaterial = unchecked((int)0xFFFFFF10);
    private const int W3dChunkDiagnosticShader = unchecked((int)0xFFFFFF36);
    private const int W3dChunkModelNode = unchecked((int)0xFFFFFF72);
    private const int W3dChunkMeshProgressiveContinuation = unchecked((int)0xFFFFFF49);

    /// <summary>
    /// Writes an experimental, flat-container Shockwave 3D diagnostic file.
    /// The payload uses the old flat-file base-count and arithmetic-stream
    /// layout inferred from the repository's Director-era W3D corpus.
    /// This is intended for format research and converter-oracle tests.
    /// </summary>
    public static void WriteDiagnostic(
        string outputPath,
        ModelMesh mesh,
        string? meshName = null,
        ReadOnlyMemory<byte> textureJpeg = default,
        ReadOnlyMemory<byte> encodedBaseStreamOverride = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        ArgumentNullException.ThrowIfNull(mesh);
        ValidateDiagnosticMesh(mesh);

        string resolvedName = SanitizeDiagnosticName(
            string.IsNullOrWhiteSpace(meshName)
                ? Path.GetFileNameWithoutExtension(outputPath)
                : meshName);
        bool hasTexture = mesh.TextureCoordinates.Length > 0;
        string textureResourceName = resolvedName + "_texture";
        byte[] textureBytes = textureJpeg.ToArray();
        int textureWidth = 0;
        int textureHeight = 0;
        if (hasTexture &&
            (textureBytes.Length == 0 ||
             !TryReadJpegDimensions(textureBytes, 0, textureBytes.Length, out textureWidth, out textureHeight)))
        {
            throw new ArgumentException(
                "A textured diagnostic mesh requires a complete JPEG texture payload.",
                nameof(textureJpeg));
        }
        string fullPath = Path.GetFullPath(outputPath);
        string? directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using FileStream stream = new(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using BinaryWriter writer = new(stream, Encoding.UTF8, leaveOpen: true);

        writer.Write((byte)'I');
        writer.Write((byte)'F');
        writer.Write((byte)'X');
        writer.Write((byte)0);
        writer.Write(8U);
        writer.Write(0x11U);
        writer.Write(0U); // Patched with the final file length.

        WriteDiagnosticChunk(writer, W3dChunkPriority, priority => priority.Write(0U));
        WriteDiagnosticChunk(writer, W3dChunkFileReference, fileReference =>
        {
            // This exact three-byte scene-level field recurs once, immediately
            // after the initial priority chunk, in every old W3D in the repo.
            // It is generated here as container structure; no model payload is
            // copied into the independent diagnostic mesh.
            fileReference.Write((byte)0x00);
            fileReference.Write((byte)0x09);
            fileReference.Write((byte)0x04);
        });
        WriteDiagnosticChunk(writer, W3dChunkModelNode, modelNode =>
            WriteDiagnosticModelNode(modelNode, resolvedName));
        string materialName = ResolveDiagnosticMaterialName(resolvedName, mesh);
        WriteDiagnosticChunk(writer, W3dChunkDiagnosticMaterial, material =>
            WriteDiagnosticMaterial(material, materialName, mesh));
        WriteDiagnosticChunk(writer, W3dChunkDiagnosticShader, shader =>
            WriteDiagnosticShader(shader, materialName, hasTexture ? textureResourceName : null));
        WriteDiagnosticChunk(writer, W3dChunkMeshDeclaration, declaration =>
            WriteDiagnosticDeclaration(declaration, resolvedName, mesh));
        if (hasTexture)
        {
            WriteDiagnosticChunk(writer, W3dChunkTextureDeclaration, texture =>
                WriteDiagnosticTextureDeclaration(
                    texture,
                    textureResourceName,
                    textureWidth,
                    textureHeight));
        }
        WriteDiagnosticChunk(writer, W3dChunkMeshBaseContinuation, geometry =>
            WriteDiagnosticStaticGeometry(
                geometry,
                resolvedName,
                mesh,
                encodedBaseStreamOverride));
        if (hasTexture)
        {
            WriteDiagnosticChunk(writer, W3dChunkTextureData, texture =>
                WriteDiagnosticTextureData(texture, textureResourceName, textureBytes));
        }

        long length = stream.Length;
        if (length > uint.MaxValue)
        {
            throw new InvalidOperationException("The diagnostic W3D file exceeds the 32-bit container limit.");
        }

        stream.Position = 12;
        writer.Write((uint)length);
    }

    /// <summary>
    /// Copies an authentic old W3D while removing progressive mesh chunks.
    /// This diagnostic-only path preserves the declaration, base mesh, and
    /// resource bindings so Director can establish whether the base resource
    /// is independently loadable. An optional tail trim applies only to the
    /// complete 0xffffff47 payload and updates all container lengths.
    /// </summary>
    public static void WriteDiagnosticBaseResourceCopy(
        string sourcePath,
        string outputPath,
        int basePayloadTailBytesToTrim = 0,
        bool removeProgressiveChunks = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        if (basePayloadTailBytesToTrim < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(basePayloadTailBytesToTrim));
        }

        byte[] source = File.ReadAllBytes(Path.GetFullPath(sourcePath));
        if (source.Length < 16 ||
            source[0] != (byte)'I' || source[1] != (byte)'F' ||
            source[2] != (byte)'X' || source[3] != 0)
        {
            throw new InvalidDataException("The source is not an old flat IFX W3D container.");
        }

        uint declaredSourceLength = BinaryPrimitives.ReadUInt32LittleEndian(source.AsSpan(12, 4));
        if (declaredSourceLength < 16 || declaredSourceLength > source.Length)
        {
            throw new InvalidDataException(
                $"The W3D declares an invalid container length of {declaredSourceLength} bytes.");
        }

        // A few authentic files contain data after the length declared by the
        // IFX header. It is outside the container and must not be interpreted
        // as another flat chunk (Galaxian is one known example).
        int sourceContainerLength = (int)declaredSourceLength;

        string fullOutputPath = Path.GetFullPath(outputPath);
        string? outputDirectory = Path.GetDirectoryName(fullOutputPath);
        if (!string.IsNullOrEmpty(outputDirectory))
        {
            Directory.CreateDirectory(outputDirectory);
        }

        using FileStream output = new(fullOutputPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using BinaryWriter writer = new(output, Encoding.UTF8, leaveOpen: true);
        writer.Write(source.AsSpan(0, 16));

        int offset = 16;
        int baseChunkCount = 0;
        while (offset < sourceContainerLength)
        {
            if (sourceContainerLength - offset < 8)
            {
                throw new InvalidDataException($"Truncated W3D chunk header at offset {offset}.");
            }

            int chunkId = BinaryPrimitives.ReadInt32LittleEndian(source.AsSpan(offset, 4));
            uint payloadLength = BinaryPrimitives.ReadUInt32LittleEndian(source.AsSpan(offset + 4, 4));
            if (payloadLength > int.MaxValue || offset + 8L + payloadLength > sourceContainerLength)
            {
                throw new InvalidDataException($"Invalid W3D chunk length at offset {offset}.");
            }

            int payloadOffset = offset + 8;
            int payloadBytesToWrite = (int)payloadLength;
            if (chunkId == W3dChunkMeshBaseContinuation)
            {
                baseChunkCount++;
                if (basePayloadTailBytesToTrim >= payloadBytesToWrite)
                {
                    throw new InvalidDataException(
                        "The requested trim would remove the complete W3D base payload.");
                }

                payloadBytesToWrite -= basePayloadTailBytesToTrim;
            }

            if (!removeProgressiveChunks || chunkId != W3dChunkMeshProgressiveContinuation)
            {
                writer.Write(chunkId);
                writer.Write((uint)payloadBytesToWrite);
                writer.Write(source.AsSpan(payloadOffset, payloadBytesToWrite));
                while ((output.Position & 3) != 0)
                {
                    writer.Write((byte)0);
                }
            }

            long nextOffset = (offset + 8L + payloadLength + 3L) & ~3L;
            if (nextOffset > sourceContainerLength)
            {
                throw new InvalidDataException($"Invalid W3D chunk padding at offset {offset}.");
            }

            offset = (int)nextOffset;
        }

        if (baseChunkCount != 1)
        {
            throw new InvalidDataException(
                $"Expected one old W3D base chunk, found {baseChunkCount}.");
        }

        if (output.Length > uint.MaxValue)
        {
            throw new InvalidOperationException("The diagnostic W3D file exceeds the 32-bit container limit.");
        }

        output.Position = 12;
        writer.Write((uint)output.Length);
    }

    private static void ValidateDiagnosticMesh(ModelMesh mesh)
    {
        if (mesh.Vertices.Length == 0)
        {
            throw new ArgumentException("A diagnostic W3D mesh must contain at least one vertex.", nameof(mesh));
        }

        if (mesh.Triangles.Length == 0)
        {
            throw new ArgumentException("A diagnostic W3D mesh must contain at least one triangle.", nameof(mesh));
        }

        for (int index = 0; index < mesh.Vertices.Length; index++)
        {
            Vector3 vertex = mesh.Vertices[index];
            if (!float.IsFinite(vertex.X) || !float.IsFinite(vertex.Y) || !float.IsFinite(vertex.Z))
            {
                throw new ArgumentException($"Vertex {index} contains a non-finite coordinate.", nameof(mesh));
            }
        }

        bool hasTextureCoordinates = mesh.TextureCoordinates.Length > 0;
        for (int index = 0; index < mesh.TextureCoordinates.Length; index++)
        {
            Vector2 textureCoordinate = mesh.TextureCoordinates[index];
            if (!float.IsFinite(textureCoordinate.X) || !float.IsFinite(textureCoordinate.Y))
            {
                throw new ArgumentException($"Texture coordinate {index} contains a non-finite value.", nameof(mesh));
            }
        }

        for (int index = 0; index < mesh.Triangles.Length; index++)
        {
            ModelTriangle triangle = mesh.Triangles[index];
            ValidateDiagnosticIndex(triangle.A, mesh.Vertices.Length, $"Triangle {index} vertex A", mesh);
            ValidateDiagnosticIndex(triangle.B, mesh.Vertices.Length, $"Triangle {index} vertex B", mesh);
            ValidateDiagnosticIndex(triangle.C, mesh.Vertices.Length, $"Triangle {index} vertex C", mesh);

            if (hasTextureCoordinates)
            {
                ValidateDiagnosticIndex(triangle.UVA, mesh.TextureCoordinates.Length, $"Triangle {index} UV A", mesh);
                ValidateDiagnosticIndex(triangle.UVB, mesh.TextureCoordinates.Length, $"Triangle {index} UV B", mesh);
                ValidateDiagnosticIndex(triangle.UVC, mesh.TextureCoordinates.Length, $"Triangle {index} UV C", mesh);
            }

            if (triangle.MaterialIndex > 0)
            {
                throw new NotSupportedException(
                    "The current diagnostic W3D writer supports one material surface; triangle material indices must be -1 or 0.");
            }
        }
    }

    private static void ValidateDiagnosticIndex(int index, int count, string label, ModelMesh mesh)
    {
        if (index < 0 || index >= count)
        {
            throw new ArgumentException($"{label} index {index} is outside 0..{count - 1}.", nameof(mesh));
        }
    }

    private static void WriteDiagnosticDeclaration(BinaryWriter writer, string name, ModelMesh mesh)
    {
        Vector3 min = mesh.Vertices[0];
        Vector3 max = mesh.Vertices[0];
        foreach (Vector3 vertex in mesh.Vertices)
        {
            min = Vector3.Min(min, vertex);
            max = Vector3.Max(max, vertex);
        }

        Vector3 center = (min + max) * 0.5f;
        float radius = mesh.Vertices.Max(vertex => Vector3.Distance(vertex, center));
        radius = MathF.Max(radius, 1.0e-6f);
        string surfaceName = name + "_surface";
        string materialName = ResolveDiagnosticMaterialName(name, mesh);

        WriteDiagnosticString(writer, name);
        writer.Write(4U); // Old flat-CLOD mesh declaration attributes.
        writer.Write(1U); // One surface descriptor.
        writer.Write((uint)mesh.Vertices.Length);
        writer.Write((uint)mesh.Triangles.Length);
        writer.Write(0U); // Normals.
        writer.Write(0U); // Diffuse vertex colors.
        writer.Write(0U); // Specular vertex colors.
        // Corpus evidence identifies these final two old row words as an
        // unresolved flags-like pair, not modern specular/UV array counts.
        // Every Director-era surface row in the active corpus ends in 0,19.
        writer.Write(19U);
        writer.Write(0U); // Reserved/original shading table marker.
        WriteDiagnosticString(writer, name);
        WriteDiagnosticString(writer, surfaceName);
        WriteDiagnosticString(writer, "DefaultShader");
        WriteDiagnosticString(writer, materialName);

        writer.Write(center.X);
        writer.Write(center.Y);
        writer.Write(center.Z);
        writer.Write(radius);
        writer.Write(1.0f); // Position quantization scale.
        writer.Write(1.0f); // Inverse position quantization.
        writer.Write(1.0f); // Inverse normal quantization.
        writer.Write(1.0f); // Inverse texture-coordinate quantization.
        writer.Write(1.0f); // Inverse diffuse-color quantization.
        writer.Write(1.0f); // Inverse specular-color quantization.
        writer.Write(0U);   // No progressive updates.
    }

    private static void WriteDiagnosticModelNode(BinaryWriter writer, string name)
    {
        WriteDiagnosticString(writer, name);
        WriteDiagnosticString(writer, "World");

        // Every old 0xffffff72 model node in the repository places this
        // invariant U16 field between the parent name and its transform.
        // Omitting it shifts the entire matrix and the trailing resource
        // binding, allowing the container to load without exposing a model.
        writer.Write((ushort)0);

        // Column-major identity transform.
        for (int column = 0; column < 4; column++)
        {
            for (int row = 0; row < 4; row++)
            {
                writer.Write(column == row ? 1.0f : 0.0f);
            }
        }

        WriteDiagnosticString(writer, name);
        WriteDiagnosticString(writer, name);
        writer.Write(1U);
        WriteDiagnosticString(writer, "DefaultShader");
    }

    private static string ResolveDiagnosticMaterialName(string name, ModelMesh mesh)
        => mesh.MaterialNames.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))
            ?? name + "_material";

    private static void WriteDiagnosticMaterial(BinaryWriter writer, string materialName, ModelMesh mesh)
    {
        Vector3 diffuse = mesh.MaterialColors.Length > 0
            ? Vector3.Clamp(mesh.MaterialColors[0], Vector3.Zero, Vector3.One)
            : Vector3.One;
        float opacity = mesh.MaterialOpacities.Length > 0
            ? Math.Clamp(mesh.MaterialOpacities[0], 0.0f, 1.0f)
            : 1.0f;

        WriteDiagnosticString(writer, materialName);
        writer.Write(0x3FU); // All six old material properties are present.
        WriteDiagnosticColor(writer, diffuse, opacity); // Ambient.
        WriteDiagnosticColor(writer, diffuse, opacity); // Diffuse.
        WriteDiagnosticColor(writer, Vector3.Zero, 1.0f); // Specular.
        WriteDiagnosticColor(writer, Vector3.Zero, 1.0f); // Emissive.
        writer.Write(0.1f);
        writer.Write(opacity);
    }

    private static void WriteDiagnosticColor(BinaryWriter writer, Vector3 color, float alpha)
    {
        writer.Write(color.X);
        writer.Write(color.Y);
        writer.Write(color.Z);
        writer.Write(alpha);
    }

    private static void WriteDiagnosticShader(
        BinaryWriter writer,
        string materialName,
        string? textureResourceName)
    {
        if (textureResourceName is not null)
        {
            // Corpus-derived one-layer shader: names are authored here, while
            // the sampler/transform tail is invariant in 200 of 201 ordinary
            // textured shader resources in the old repository set.
            WriteDiagnosticString(writer, materialName);
            writer.Write((ushort)3);
            writer.Write(1U);
            writer.Write((ushort)0);
            WriteDiagnosticString(writer, materialName);
            WriteDiagnosticString(writer, textureResourceName);
            writer.Write(Convert.FromHexString(
                "0000803F02010000003F000000803F000000000000000000000000000000000000803F" +
                "000000000000000000000000000000000000803F000000000000000000000000000000" +
                "000000803F0000803F000000000000000000000000000000000000803F000000000000" +
                "000000000000000000000000803F000000000000000000000000000000000000803F01"));
            return;
        }

        WriteDiagnosticString(writer, materialName);
        writer.Write(1U);
        writer.Write(0U);
        WriteDiagnosticString(writer, materialName);
    }

    private static void WriteDiagnosticTextureDeclaration(
        BinaryWriter writer,
        string textureResourceName,
        int width,
        int height)
    {
        WriteDiagnosticString(writer, textureResourceName);
        writer.Write(((uint)width << 8) | 7U);
        writer.Write((uint)height << 8);
        writer.Write((ushort)0x0300);
    }

    private static void WriteDiagnosticTextureData(
        BinaryWriter writer,
        string textureResourceName,
        byte[] jpeg)
    {
        WriteDiagnosticString(writer, textureResourceName);
        writer.Write((byte)1);
        writer.Write(jpeg);
    }

    private static void WriteDiagnosticStaticGeometry(
        BinaryWriter writer,
        string name,
        ModelMesh mesh,
        ReadOnlyMemory<byte> encodedBaseStreamOverride)
    {
        WriteDiagnosticString(writer, name);

        if (mesh.Vertices.Length != 3 || mesh.Triangles.Length != 1 ||
            (mesh.Triangles[0].A, mesh.Triangles[0].B, mesh.Triangles[0].C) != (0, 1, 2))
        {
            throw new NotSupportedException(
                "The current minimal W3D probe supports one diagnostic triangle (0,1,2) only.");
        }

        // Old corpus evidence: 0xffffff47 starts with the base resolution as
        // a plain U32. Everything following it is one carried arithmetic
        // stream; it does not contain the modern static-CLOD count table.
        writer.Write((uint)mesh.Vertices.Length);

        if (!encodedBaseStreamOverride.IsEmpty)
        {
            // Explicit diagnostic escape hatch for byte-splice experiments.
            // The caller supplies only bytes after the plain base-resolution
            // U32; normal writer calls always use the generated stream below.
            if (encodedBaseStreamOverride.Length < 4)
            {
                throw new ArgumentException(
                    "An encoded W3D base-stream probe must contain at least four bytes.",
                    nameof(encodedBaseStreamOverride));
            }

            writer.Write(encodedBaseStreamOverride.Span);
            return;
        }

        const int magnitudeRange = 4;
        W3dStaticArithmeticWriter arithmetic = new();

        // Twenty of the 23 old corpus bases, including all four active
        // primary models, begin their arithmetic payload with physical
        // 0x0000AAAA. Under the static decoder they share these
        // fourteen symbols before model-dependent data. Earlier writer tests
        // could not judge this prefix because their model nodes were not yet
        // discoverable; retest it now with the corrected outer resource graph.
        WriteDiagnosticHistoricalPrefix(arithmetic);

        // Geometry-only control: texture coordinates are intentionally absent
        // from both the ModelMesh and the arithmetic stream. Unlike run 22's
        // combined three-bit sign mask, this pass writes each coordinate's
        // sign immediately before its magnitude. Corpus probes found this
        // sign-each-first position alphabet in the strongest shared bounded
        // base-stage candidate, so it is tested here as one isolated change.
        for (int index = 0; index < 3; index++)
        {
            WriteDiagnosticSignedVector(arithmetic, mesh.Vertices[index], magnitudeRange);
        }

        ModelTriangle face = mesh.Triangles[0];
        arithmetic.WriteStatic(1, 0);
        arithmetic.WriteStatic(mesh.Vertices.Length, face.A);
        arithmetic.WriteStatic(mesh.Vertices.Length, face.B);
        arithmetic.WriteStatic(mesh.Vertices.Length, face.C);

        byte[] encoded = arithmetic.Finish();
        ValidateDiagnosticArithmeticPayload(encoded, mesh, magnitudeRange);
        writer.Write(encoded);
    }

    private static void WriteDiagnosticHistoricalPrefix(W3dStaticArithmeticWriter arithmetic)
    {
        WriteDiagnosticHistoricalPrefixRecord(arithmetic, 2, 2, 2, 2);
        WriteDiagnosticHistoricalPrefixRecord(arithmetic, 5, 1, 1, 0);
        WriteDiagnosticHistoricalPrefixRecord(arithmetic, 0, 0, 0, 0);
        arithmetic.WriteStatic(8, 0);
        arithmetic.WriteStatic(4, 0);
    }

    private static void WriteDiagnosticHistoricalPrefixRecord(
        W3dStaticArithmeticWriter arithmetic,
        int first,
        int second,
        int third,
        int fourth)
    {
        arithmetic.WriteStatic(8, first);
        arithmetic.WriteStatic(4, second);
        arithmetic.WriteStatic(4, third);
        arithmetic.WriteStatic(4, fourth);
    }

    private static void WriteDiagnosticSignedVector(
        W3dStaticArithmeticWriter arithmetic,
        Vector3 vertex,
        int magnitudeRange)
    {
        int x = QuantizeDiagnosticCoordinate(vertex.X, magnitudeRange);
        int y = QuantizeDiagnosticCoordinate(vertex.Y, magnitudeRange);
        int z = QuantizeDiagnosticCoordinate(vertex.Z, magnitudeRange);
        arithmetic.WriteStatic(2, x < 0 ? 1 : 0);
        arithmetic.WriteStatic(magnitudeRange, Math.Abs(x));
        arithmetic.WriteStatic(2, y < 0 ? 1 : 0);
        arithmetic.WriteStatic(magnitudeRange, Math.Abs(y));
        arithmetic.WriteStatic(2, z < 0 ? 1 : 0);
        arithmetic.WriteStatic(magnitudeRange, Math.Abs(z));
    }

    private static void WriteDiagnosticSignedTextureCoordinate(
        W3dStaticArithmeticWriter arithmetic,
        Vector2 textureCoordinate)
    {
        int u = QuantizeDiagnosticCoordinate(textureCoordinate.X, 2);
        int v = QuantizeDiagnosticCoordinate(textureCoordinate.Y, 2);
        int signs = (u < 0 ? 1 : 0) | (v < 0 ? 2 : 0);
        arithmetic.WriteStatic(4, signs);
        arithmetic.WriteStatic(2, Math.Abs(u));
        arithmetic.WriteStatic(2, Math.Abs(v));
    }

    private static int QuantizeDiagnosticCoordinate(float coordinate, int magnitudeRange)
    {
        int quantized = checked((int)MathF.Round(coordinate));
        if (MathF.Abs(coordinate - quantized) > 0.00001f || Math.Abs(quantized) >= magnitudeRange)
        {
            throw new NotSupportedException(
                $"The current old-stream probe requires integral coordinates with magnitude below {magnitudeRange}.");
        }

        return quantized;
    }

    private static void ValidateDiagnosticArithmeticPayload(
        byte[] encoded,
        ModelMesh mesh,
        int magnitudeRange)
    {
        // Reuse the independently developed corpus decoder as a round-trip
        // assertion. This catches arithmetic bit order or termination errors
        // before a GUI converter run can be mistaken for format evidence.
        W3dStaticBitStream stream = new(encoded);
        (int, int, int, int)[] prefixRecords =
        [
            (2, 2, 2, 2),
            (5, 1, 1, 0),
            (0, 0, 0, 0)
        ];
        foreach ((int first, int second, int third, int fourth) in prefixRecords)
        {
            if (((int)stream.ReadStaticSymbol(8) - 1,
                 (int)stream.ReadStaticSymbol(4) - 1,
                 (int)stream.ReadStaticSymbol(4) - 1,
                 (int)stream.ReadStaticSymbol(4) - 1) !=
                (first, second, third, fourth))
            {
                throw new InvalidOperationException("Internal W3D historical-prefix round trip failed.");
            }
        }

        if ((int)stream.ReadStaticSymbol(8) - 1 != 0 ||
            (int)stream.ReadStaticSymbol(4) - 1 != 0)
        {
            throw new InvalidOperationException("Internal W3D historical-prefix tail round trip failed.");
        }

        for (int index = 0; index < 3; index++)
        {
            Vector3 expectedPosition = mesh.Vertices[index];
            int signX = (int)stream.ReadStaticSymbol(2) - 1;
            int x = (int)stream.ReadStaticSymbol(magnitudeRange) - 1;
            int signY = (int)stream.ReadStaticSymbol(2) - 1;
            int y = (int)stream.ReadStaticSymbol(magnitudeRange) - 1;
            int signZ = (int)stream.ReadStaticSymbol(2) - 1;
            int z = (int)stream.ReadStaticSymbol(magnitudeRange) - 1;
            Vector3 decoded = new(
                signX != 0 ? -x : x,
                signY != 0 ? -y : y,
                signZ != 0 ? -z : z);
            if (decoded != expectedPosition)
            {
                throw new InvalidOperationException(
                    $"Internal W3D arithmetic round trip failed: expected {expectedPosition}, decoded {decoded}.");
            }

        }

        _ = stream.ReadStaticSymbol(1);
        ModelTriangle expectedFace = mesh.Triangles[0];
        (int A, int B, int C) decodedFace =
        (
            (int)stream.ReadStaticSymbol(mesh.Vertices.Length) - 1,
            (int)stream.ReadStaticSymbol(mesh.Vertices.Length) - 1,
            (int)stream.ReadStaticSymbol(mesh.Vertices.Length) - 1
        );
        if (decodedFace != (expectedFace.A, expectedFace.B, expectedFace.C))
        {
            throw new InvalidOperationException("Internal W3D explicit face-index round trip failed.");
        }

        if (stream.Failed)
        {
            throw new InvalidOperationException("Internal W3D arithmetic round trip exhausted its coded interval.");
        }
    }

    private sealed class W3dStaticArithmeticWriter
    {
        private const int Half = 0x8000;
        private const int Quarter = 0x4000;
        private const int ThreeQuarters = 0xC000;

        private readonly List<byte> bytes = [];
        private int low;
        private int high = 0xFFFF;
        private int pendingBits;
        private int bitOffset;
        private bool finished;

        public void WriteStatic(int symbolRange, int value)
        {
            if (finished)
            {
                throw new InvalidOperationException("The arithmetic stream has already been finished.");
            }

            if (symbolRange <= 0 || symbolRange > 0x3FFF || value < 0 || value >= symbolRange)
            {
                throw new ArgumentOutOfRangeException(nameof(value), $"Static symbol {value} is outside range {symbolRange}.");
            }

            long interval = high + 1L - low;
            high = checked((int)(low - 1L + interval * (value + 1L) / symbolRange));
            low = checked((int)(low + interval * value / symbolRange));

            while (true)
            {
                if (high < Half)
                {
                    WriteResolvedBit(0);
                }
                else if (low >= Half)
                {
                    WriteResolvedBit(1);
                    low -= Half;
                    high -= Half;
                }
                else if (low >= Quarter && high < ThreeQuarters)
                {
                    pendingBits++;
                    low -= Quarter;
                    high -= Quarter;
                }
                else
                {
                    break;
                }

                low <<= 1;
                high = (high << 1) | 1;
            }
        }

        public byte[] Finish()
        {
            if (!finished)
            {
                pendingBits++;
                WriteResolvedBit(low < Quarter ? 0 : 1);
                finished = true;
            }

            // The decoder peeks a 16-bit code value. Explicit zero lookahead
            // keeps that read deterministic without adding more symbols.
            while (bytes.Count < 4 || bitOffset != 0)
            {
                WriteBit(0);
            }

            bytes.AddRange([0, 0, 0, 0]);
            return bytes.ToArray();
        }

        private void WriteResolvedBit(int bit)
        {
            WriteBit(bit);
            while (pendingBits > 0)
            {
                WriteBit(bit ^ 1);
                pendingBits--;
            }
        }

        private void WriteBit(int bit)
        {
            if (bitOffset == 0)
            {
                bytes.Add(0);
            }

            if (bit != 0)
            {
                bytes[^1] |= (byte)(1 << bitOffset);
            }

            bitOffset = (bitOffset + 1) & 7;
        }
    }

    private static void WriteDiagnosticChunk(BinaryWriter output, int chunkId, Action<BinaryWriter> writePayload)
    {
        using MemoryStream payloadStream = new();
        using (BinaryWriter payload = new(payloadStream, Encoding.UTF8, leaveOpen: true))
        {
            writePayload(payload);
        }

        output.Write(chunkId);
        output.Write((uint)payloadStream.Length);
        payloadStream.Position = 0;
        payloadStream.CopyTo(output.BaseStream);
        while ((output.BaseStream.Position & 3) != 0)
        {
            output.Write((byte)0);
        }
    }

    private static void WriteDiagnosticString(BinaryWriter writer, string value)
    {
        byte[] encoded = Encoding.UTF8.GetBytes(value);
        if (encoded.Length > ushort.MaxValue)
        {
            throw new ArgumentException("A W3D diagnostic name cannot exceed 65535 UTF-8 bytes.", nameof(value));
        }

        writer.Write((ushort)encoded.Length);
        writer.Write(encoded);
    }

    private static string SanitizeDiagnosticName(string value)
    {
        StringBuilder result = new(value.Length);
        foreach (char character in value)
        {
            if (char.IsLetterOrDigit(character) || character is '_' or '-')
            {
                result.Append(character);
            }
        }

        return result.Length == 0 ? "diagnostic_mesh" : result.ToString();
    }
}
