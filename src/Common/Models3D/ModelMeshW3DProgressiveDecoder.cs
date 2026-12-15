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

using System.Text;
using System.Numerics;

namespace Khameleon.Common.Models3D;

/// <summary>
/// A deterministic checkpoint produced by the managed Shockwave 3D
/// progressive-mesh decoder.  This is intentionally public so the diagnostic
/// harness can compare decoder transitions with a reference trace.
/// </summary>
public sealed record W3dProgressiveDecoderCheckpoint(
    int ContinuationIndex,
    uint UpdateCount,
    uint NewFaceCount,
    uint NewResolutionChangeCount,
    uint CompiledFaceUpdateCount,
    uint CompiledResolutionChangeCount,
    int BitsConsumed,
    bool Failed);

public sealed record W3dProgressiveDecoderReport(
    string MeshName,
    int SurfaceCount,
    uint MeshAttributes,
    int DeclaredUpdateCount,
    int ContinuationUpdateCount,
    int ScheduledSurfaceUpdateCount,
    int BaseScheduleBitsConsumed,
    bool BaseScheduleFailed,
    int FirstSurfaceIndex,
    int FirstSurfacePayloadBitsConsumed,
    IReadOnlyList<Vector3> FirstSurfaceVertices,
    IReadOnlyList<ModelTriangle> FirstSurfaceFaces,
    IReadOnlyList<uint> FollowingSurfaceCounts,
    IReadOnlyList<W3dProgressiveDecoderCheckpoint> Checkpoints);

public sealed partial class ModelMeshW3D
{
    // Keep malformed or unsupported streams from turning decoded counts into
    // process-sized allocations. This is a loader safety limit, not a claim
    // about the IFX/W3D format's theoretical maximum.
    private const uint MaximumSupportedW3dCompiledElements = 4_000_000;

    // These states follow the progressive-mesh stream's read order.  In
    // particular, contexts 1/3/2/4 are adaptive values; they are not four raw
    // 32-bit continuation-header words.
    private enum W3dNativeProgressiveState
    {
        ReadContinuationUpdateCount,
        ReadNewFaceCount,
        ReadNewResolutionChangeCount,
        ReadCompiledFaceUpdateCount,
        ReadCompiledResolutionChangeCount,
        ReadChangedResolutionIndices,
        ReadNewFaces,
        ReadNewResolutionChanges,
        ReadCompiledFaceUpdates,
        CompleteSurfaceUpdate
    }

    private sealed class W3dCompiledSurfaceState
    {
        public required W3dSurfaceDescriptor Descriptor
        {
            get; init;
        }
        public required List<uint> Schedule
        {
            get; init;
        }
        public List<Vector3> Vertices { get; } = new();
        public List<Vector3> Normals { get; } = new();
        public List<Vector2>[] TextureLayers { get; init; } = [];
        public List<ModelTriangle> Faces { get; } = new();
        public List<W3dCompiledNeighborFace> NeighborFaces { get; } = new();
        public List<W3dDeferredFaceUpdate> FaceUpdates { get; } = new();
        public List<W3dCompiledResolutionChange> ResolutionChanges { get; } = new();
        public int ScheduleCursor
        {
            get; set;
        }
        public int ActiveResolutionChangeCount
        {
            get; set;
        }
        public int ActiveVertexCount
        {
            get; set;
        }
        public int ActiveFaceCount
        {
            get; set;
        }
    }

    // A face update is a four-U32 record: face, corner, newUp, newDown.
    private readonly record struct W3dDeferredFaceUpdate(
        int FaceIndex,
        int Corner,
        int NewUpVertexIndex,
        int NewDownVertexIndex);

    // Each per-surface resolution record holds three U32s: delta vertices,
    // delta faces, and the number of following four-U32 face updates. The
    // decoder keeps the face update start explicitly instead of relying on a
    // running cursor.
    private readonly record struct W3dCompiledResolutionChange(
        int DeltaVertexCount,
        int DeltaFaceCount,
        int FirstFaceUpdate,
        int FaceUpdateCount);

    // The optional contexts 29-36 decode one neighbor record per face: three
    // neighbor-mesh U32s, three neighbor-face U32s, three corner-flag bytes,
    // and one face-flag byte. This is adjacency state, not a second triangle
    // or a texture-coordinate face.
    private sealed class W3dCompiledNeighborFace
    {
        public int[] NeighborMeshes { get; } = new int[3];
        public int[] NeighborFaces { get; } = new int[3];
        public byte[] CornerFlags { get; } = new byte[3];
        public byte FaceFlags
        {
            get; init;
        }
    }

    /// <summary>
    /// Decodes the compiled-mesh stream, following its read order and
    /// adaptive-context identifiers, without any of the former candidate
    /// grammars.
    /// </summary>
    private static bool TryCreateW3dCompiledMesh(
        W3dMeshDeclaration declaration,
        List<W3dMaterial> parsedMaterials,
        byte[] baseContinuationPayload,
        bool baseContinuationIsUncompressed,
        List<byte[]> continuationPayloads,
        IReadOnlyList<bool> continuationIsUncompressed,
        out ModelMesh mesh)
    {
        mesh = ModelMesh.Empty;
        TraceW3d(
            $"compiled decoder start surfaces={declaration.Surfaces.Count} continuations={continuationPayloads.Count} " +
            $"quantized={declaration.HasQuantizationTail} invP={declaration.InverseQuantizedPosition}");
        if (!declaration.HasQuantizationTail ||
            declaration.InverseQuantizedPosition <= 0.0f ||
            !IsSupportedW3dCompiledDeclaration(declaration) ||
            !TryReadW3dNamedPayloadStream(baseContinuationPayload, out byte[] baseData))
        {
            TraceW3d("compiled decoder rejected before schedule read");
            return false;
        }

        W3dStaticBitStream baseStream = new(baseData, baseContinuationIsUncompressed);
        List<W3dCompiledSurfaceState> surfaces = new(declaration.Surfaces.Count);
        foreach (W3dSurfaceDescriptor descriptor in declaration.Surfaces)
        {
            List<uint> schedule = new((int)descriptor.CompiledResolutionChangeCount);
            uint previous = 0;
            for (uint index = 0; index < descriptor.CompiledResolutionChangeCount; index++)
            {
                uint delta = baseStream.ReadCompressedUInt32(1);
                if (baseStream.Failed || delta > uint.MaxValue - previous)
                {
                    TraceW3d($"compiled decoder schedule failed surface={surfaces.Count} entry={index} bit={baseStream.BitCount}");
                    return false;
                }

                previous += delta;
                schedule.Add(previous);
            }

            int attributeMask = (int)(descriptor.CompiledAttributeWord1 & 0xFFU);
            int textureLayerCount = (attributeMask >> 4) & 0xF;
            surfaces.Add(new W3dCompiledSurfaceState
            {
                Descriptor = descriptor,
                Schedule = schedule,
                TextureLayers = Enumerable.Range(0, textureLayerCount)
                    .Select(_ => new List<Vector2>())
                    .ToArray()
            });
        }

        // Schedule comparison uses the one-based global resolution. The
        // completed-update counter trails it by one while the current
        // resolution is being decoded.
        uint globalResolution = 1;
        long decodedUpdates = 0;
        int continuationIndex = -1;
        foreach (byte[] payload in continuationPayloads)
        {
            continuationIndex++;
            if (!TryReadW3dNamedPayloadStream(payload, out byte[] data) || data.Length < 4)
            {
                TraceW3d($"compiled decoder continuation payload rejected index={continuationIndex}");
                return false;
            }

            // Every FFFFFF49 continuation block is read with a new bit stream:
            // its adaptive models start fresh with the arithmetic state, and no
            // model table is copied from the preceding block.
            bool noCompression = continuationIndex < continuationIsUncompressed.Count &&
                continuationIsUncompressed[continuationIndex];
            W3dStaticBitStream stream = new(data, noCompression);
            uint updateCount = stream.ReadUInt32();
            long remainingUpdates = (long)declaration.DeclaredProgressiveUpdateCount - decodedUpdates;
            if (stream.Failed || remainingUpdates < 0 || updateCount > remainingUpdates)
            {
                TraceW3d(
                    $"compiled decoder rejected continuation update count index={continuationIndex} " +
                    $"count={updateCount} remaining={remainingUpdates}");
                return false;
            }
            decodedUpdates += updateCount;
            for (uint update = 0; update < updateCount; update++, globalResolution++)
            {
                // Publication uses the pre-increment global resolution and
                // activates every per-surface record whose threshold is
                // strictly below that target.
                AdvanceW3dPublishedResolution(surfaces, globalResolution - 1);
                foreach (W3dCompiledSurfaceState surface in surfaces)
                {
                    if (surface.ScheduleCursor >= surface.Schedule.Count ||
                        surface.Schedule[surface.ScheduleCursor] > globalResolution)
                    {
                        continue;
                    }

                    uint newVertexCount = stream.ReadCompressedUInt32(1);
                    uint faceUpdateCount = stream.ReadCompressedUInt32(3);
                    uint newFaceCount = stream.ReadCompressedUInt32(2);
                    uint changedFaceCount = stream.ReadCompressedUInt32(4);
                    TraceW3d(
                        $"compiled update continuation={continuationIndex} global={globalResolution} " +
                        $"surface={surfaces.IndexOf(surface)} bit={stream.BitCount} " +
                        $"v={newVertexCount} fu={faceUpdateCount} f={newFaceCount} changed={changedFaceCount}");
                    if (stream.Failed ||
                        (uint)surface.Vertices.Count > surface.Descriptor.CompiledVertexCount ||
                        newVertexCount > surface.Descriptor.CompiledVertexCount - (uint)surface.Vertices.Count ||
                        (uint)surface.FaceUpdates.Count > surface.Descriptor.CompiledFaceUpdateCount ||
                        faceUpdateCount > surface.Descriptor.CompiledFaceUpdateCount - (uint)surface.FaceUpdates.Count ||
                        (uint)surface.Faces.Count > surface.Descriptor.FinalFaceCount ||
                        newFaceCount > surface.Descriptor.FinalFaceCount - (uint)surface.Faces.Count ||
                        changedFaceCount > (uint)surface.Faces.Count)
                    {
                        TraceW3d(
                            $"compiled decoder rejected impossible counts continuation={continuationIndex} " +
                            $"global={globalResolution} surface={surfaces.IndexOf(surface)} " +
                            $"vertices={newVertexCount}/{surface.Vertices.Count}/{surface.Descriptor.CompiledVertexCount} " +
                            $"faceUpdates={faceUpdateCount}/{surface.FaceUpdates.Count}/{surface.Descriptor.CompiledFaceUpdateCount} " +
                            $"faces={newFaceCount}/{surface.Faces.Count}/{surface.Descriptor.FinalFaceCount} " +
                            $"changed={changedFaceCount}/{surface.Faces.Count}");
                        return false;
                    }
                    List<uint> changedFaces = ReadW3dChangedVertexIndices(
                        stream,
                        changedFaceCount,
                        surface.Faces.Count);
                    int oldVertexCount = surface.Vertices.Count;
                    DecodeW3dCompiledVertices(
                        stream,
                        surface.Descriptor,
                        newVertexCount,
                        changedFaces,
                        surface.Faces,
                        declaration.InverseQuantizedPosition,
                        declaration.InverseQuantizedNormal,
                        declaration.InverseQuantizedTextureCoordinate,
                        surface.Vertices,
                        surface.Normals,
                        surface.TextureLayers);
                    int firstFaceUpdate = surface.FaceUpdates.Count;
                    DecodeW3dCompiledFaceUpdates(
                        stream,
                        faceUpdateCount,
                        changedFaces,
                        oldVertexCount,
                        surface.Faces,
                        surface.FaceUpdates);
                    DecodeW3dCompiledFaces(
                        stream,
                        newFaceCount,
                        changedFaces,
                        surface.Vertices.Count,
                        (int)newVertexCount,
                        surface.Faces,
                        (declaration.MeshAttributes & 2U) != 0,
                        surfaces,
                        surfaces.IndexOf(surface));
                    surface.ResolutionChanges.Add(new W3dCompiledResolutionChange(
                        checked((int)newVertexCount),
                        checked((int)newFaceCount),
                        firstFaceUpdate,
                        checked((int)faceUpdateCount)));
                    surface.ScheduleCursor++;
                    if (stream.Failed)
                    {
                        TraceW3d(
                            $"compiled decoder failed continuation={continuationIndex} global={globalResolution} " +
                            $"surface={surfaces.IndexOf(surface)} bit={stream.BitCount}");
                        return false;
                    }
                }
            }

            if (stream.Failed)
            {
                TraceW3d($"compiled decoder failed at continuation end={continuationIndex} bit={stream.BitCount}");
                return false;
            }
        }

        W3dCompiledSurfaceState? mismatchedSurface = surfaces.FirstOrDefault(surface =>
                surface.ScheduleCursor != surface.Schedule.Count ||
                surface.Vertices.Count != surface.Descriptor.CompiledVertexCount ||
                surface.Faces.Count != surface.Descriptor.FinalFaceCount ||
                ((declaration.MeshAttributes & 2U) != 0 && surface.NeighborFaces.Count != surface.Faces.Count) ||
                surface.FaceUpdates.Count != surface.Descriptor.CompiledFaceUpdateCount);
        if (decodedUpdates != declaration.DeclaredProgressiveUpdateCount || mismatchedSurface is not null)
        {
            int mismatchIndex = mismatchedSurface is null ? -1 : surfaces.IndexOf(mismatchedSurface);
            TraceW3d(
                $"compiled decoder totals mismatch updates={decodedUpdates}/{declaration.DeclaredProgressiveUpdateCount} " +
                $"surface={mismatchIndex} " +
                (mismatchedSurface is null
                    ? string.Empty
                    : $"schedule={mismatchedSurface.ScheduleCursor}/{mismatchedSurface.Schedule.Count} " +
                      $"vertices={mismatchedSurface.Vertices.Count}/{mismatchedSurface.Descriptor.CompiledVertexCount} " +
                      $"faces={mismatchedSurface.Faces.Count}/{mismatchedSurface.Descriptor.FinalFaceCount} " +
                      $"neighbors={mismatchedSurface.NeighborFaces.Count}/{mismatchedSurface.Faces.Count} " +
                      $"faceUpdates={mismatchedSurface.FaceUpdates.Count}/{mismatchedSurface.Descriptor.CompiledFaceUpdateCount}"));
            return false;
        }

        // While each record is reconstructed, the pre-update resolution is
        // the published one. Once the complete resource is available, a fixed
        // level of detail can request the resource maximum. This loader is
        // synchronous, so publish that fully loaded state rather than the
        // decoder's penultimate in-flight state.
        AdvanceW3dPublishedResolution(
            surfaces,
            checked((uint)declaration.DeclaredProgressiveUpdateCount));
        TraceW3d(
            $"compiled final publication target={declaration.DeclaredProgressiveUpdateCount}");

        List<Vector3> vertices = new();
        List<Vector2> textureCoordinates = new();
        List<ModelTriangle> triangles = new();
        int decodedFaceCount = 0;
        int rejectedOutOfRangeFaceCount = 0;
        int retainedRepeatedIndexFaceCount = 0;
        for (int surfaceIndex = 0; surfaceIndex < surfaces.Count; surfaceIndex++)
        {
            W3dCompiledSurfaceState surface = surfaces[surfaceIndex];
            int surfaceOutOfRangeFaces = 0;
            int surfaceRepeatedIndexFaces = 0;
            int vertexOffset = vertices.Count;
            int uvOffset = textureCoordinates.Count;
            int publishedVertexCount = Math.Min(surface.ActiveVertexCount, surface.Vertices.Count);
            int publishedFaceCount = Math.Min(surface.ActiveFaceCount, surface.Faces.Count);
            vertices.AddRange(surface.Vertices
                .Take(publishedVertexCount)
                .Select(vertex => MapW3dSourceToApp(vertex + declaration.Center)));
            if (surface.TextureLayers.Length > 0)
            {
                textureCoordinates.AddRange(surface.TextureLayers[0]
                    .Take(publishedVertexCount)
                    .Select(static uv => uv + new Vector2(0.5f, 0.5f)));
            }

            foreach (ModelTriangle face in surface.Faces.Take(publishedFaceCount))
            {
                decodedFaceCount++;
                if (face.A < 0 || face.B < 0 || face.C < 0 ||
                    face.A >= publishedVertexCount || face.B >= publishedVertexCount || face.C >= publishedVertexCount)
                {
                    rejectedOutOfRangeFaceCount++;
                    surfaceOutOfRangeFaces++;
                    continue;
                }
                if (face.A == face.B || face.B == face.C || face.C == face.A)
                {
                    // Director keeps authored repeated-index faces, and its
                    // exports include them. Retain them here too;
                    // they may be geometrically degenerate, but they are not
                    // a publication-time filtering condition.
                    retainedRepeatedIndexFaceCount++;
                    surfaceRepeatedIndexFaces++;
                }

                int uvA = surface.TextureLayers.Length > 0 && face.A < surface.TextureLayers[0].Count ? uvOffset + face.A : -1;
                int uvB = surface.TextureLayers.Length > 0 && face.B < surface.TextureLayers[0].Count ? uvOffset + face.B : -1;
                int uvC = surface.TextureLayers.Length > 0 && face.C < surface.TextureLayers[0].Count ? uvOffset + face.C : -1;
                triangles.Add(new ModelTriangle(
                    vertexOffset + face.A,
                    vertexOffset + face.B,
                    vertexOffset + face.C,
                    uvA,
                    uvB,
                    uvC,
                    surfaceIndex));
            }
            TraceW3d(
                $"compiled surface totals surface={surfaceIndex} material={surface.Descriptor.MaterialName} " +
                $"storedVertices={surface.Vertices.Count} storedFaces={surface.Faces.Count} " +
                $"activeResolution={surface.ActiveResolutionChangeCount}/{surface.ResolutionChanges.Count} " +
                $"publishedVertices={publishedVertexCount} publishedFaces={publishedFaceCount} " +
                $"rejectedRange={surfaceOutOfRangeFaces} retainedRepeatedIndex={surfaceRepeatedIndexFaces}");
        }
        TraceW3d(
            $"compiled mesh totals vertices={vertices.Count} uv={textureCoordinates.Count} " +
            $"faces={triangles.Count}/{decodedFaceCount} rejectedRange={rejectedOutOfRangeFaceCount} " +
            $"retainedRepeatedIndex={retainedRepeatedIndexFaceCount}");

        // Publication uses the active vertex/face counts, with no final
        // newDown pass. Keep the possible exporter retention domains visible
        // so paired OBJ counts can distinguish active compiled vertices,
        // referenced vertices, and shared positions.
        if (IsTruthyEnvironmentVariable(W3dTraceVariable))
        {
            HashSet<int> referencedVertexIndices = triangles
                .SelectMany(static face => new[] { face.A, face.B, face.C })
                .ToHashSet();
            int distinctCompiledPositionCount = vertices.Distinct().Count();
            int distinctReferencedPositionCount = referencedVertexIndices
                .Select(index => vertices[index])
                .Distinct()
                .Count();
            int distinctReferencedPositionUvCount = referencedVertexIndices
                .Select(index => (
                    Position: vertices[index],
                    TextureCoordinate: index < textureCoordinates.Count
                        ? textureCoordinates[index]
                        : Vector2.Zero))
                .Distinct()
                .Count();
            TraceW3d(
                $"compiled retention domains active={vertices.Count} referenced={referencedVertexIndices.Count} " +
                $"distinctActivePosition={distinctCompiledPositionCount} " +
                $"distinctReferencedPosition={distinctReferencedPositionCount} " +
                $"distinctReferencedPositionUv={distinctReferencedPositionUvCount}");
        }

        // Director publishes the complete active vertex prefix: its OBJ
        // exports list every active vertex, including ones no currently
        // published face references. Keeping those slots also preserves the
        // compiled vertex/UV identity used by face corners; referenced-only
        // compaction is not part of publication.
        BuildW3dCompiledMaterials(
            parsedMaterials,
            surfaces,
            out List<string> materialNames,
            out List<string> materialTextureFiles,
            out List<Vector3> materialColors,
            out List<float> materialOpacities);
        mesh = CreateNormalizedMesh(
            vertices,
            triangles,
            textureCoordinates,
            materialNames,
            materialTextureFiles,
            materialColors,
            materialOpacities);
        return !mesh.IsEmpty;
    }

    private static bool IsSupportedW3dCompiledDeclaration(W3dMeshDeclaration declaration)
    {
        if (declaration.DeclaredProgressiveUpdateCount < 0 ||
            declaration.DeclaredProgressiveUpdateCount > MaximumSupportedW3dCompiledElements)
        {
            return false;
        }

        ulong vertices = 0;
        ulong faces = 0;
        ulong faceUpdates = 0;
        ulong resolutionChanges = 0;
        foreach (W3dSurfaceDescriptor surface in declaration.Surfaces)
        {
            vertices += surface.CompiledVertexCount;
            faces += surface.FinalFaceCount;
            faceUpdates += surface.CompiledFaceUpdateCount;
            resolutionChanges += surface.CompiledResolutionChangeCount;
        }

        return vertices <= MaximumSupportedW3dCompiledElements &&
               faces <= MaximumSupportedW3dCompiledElements &&
               faceUpdates <= MaximumSupportedW3dCompiledElements &&
               resolutionChanges <= MaximumSupportedW3dCompiledElements;
    }

    /// <summary>
    /// Runs the deterministic prefix of the progressive-mesh state machine.
    /// Each continuation has a fresh arithmetic coder and adaptive context
    /// table.  The method currently stops at the first surface-update boundary
    /// because it does not decode the remaining topology mutations.
    /// </summary>
    public static W3dProgressiveDecoderReport InspectProgressiveDecoder(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        W3dMeshDeclaration? declaration = null;
        byte[]? baseContinuation = null;
        bool baseContinuationIsUncompressed = false;
        List<byte[]> continuations = new();
        List<bool> continuationIsUncompressed = new();
        using FileStream file = File.OpenRead(Path.GetFullPath(path));
        using BinaryReader reader = new(file, Encoding.UTF8, leaveOpen: true);
        if (file.Length < 16 || reader.ReadUInt32() != 0x00584649U)
        {
            throw new InvalidDataException("The file is not an IFX/W3D stream.");
        }

        file.Position = 12;
        uint declaredLength = reader.ReadUInt32();
        if (declaredLength < 16 || declaredLength > file.Length)
        {
            throw new InvalidDataException("The W3D declares an invalid container length.");
        }

        long containerEnd = declaredLength;
        file.Position = 16;
        while (file.Position + 8 <= containerEnd)
        {
            int chunkId = reader.ReadInt32();
            uint chunkLength = reader.ReadUInt32();
            long payloadStart = file.Position;
            long payloadEnd = payloadStart + chunkLength;
            if (payloadEnd < payloadStart || payloadEnd > containerEnd)
            {
                // Match the production loader: old files can have trailing
                // container bytes that are not another top-level chunk.
                break;
            }

            if (chunkId == W3dChunkMeshDeclaration)
            {
                declaration = ReadW3dMeshDeclaration(reader, payloadEnd);
            }
            else if (chunkId == W3dChunkMeshBaseContinuationUncompressed ||
                     chunkId == W3dChunkMeshBaseContinuation)
            {
                baseContinuation = ReadW3dPayload(reader, payloadStart, chunkLength);
                baseContinuationIsUncompressed = chunkId == W3dChunkMeshBaseContinuationUncompressed;
            }
            else if (chunkId == W3dChunkMeshContinuationUncompressed ||
                     chunkId == W3dChunkMeshContinuation)
            {
                continuations.Add(ReadW3dPayload(reader, payloadStart, chunkLength));
                continuationIsUncompressed.Add(chunkId == W3dChunkMeshContinuationUncompressed);
            }

            // IFX payload lengths exclude their four-byte alignment padding.
            file.Position = payloadStart + AlignW3dLength(chunkLength);
        }

        if (declaration is null)
        {
            throw new InvalidDataException("The W3D has no mesh declaration.");
        }
        if (!IsSupportedW3dCompiledDeclaration(declaration))
        {
            throw new InvalidDataException("The W3D compiled-mesh counts exceed the supported safety limits.");
        }

        int scheduledSurfaceUpdates = 0;
        int baseScheduleBits = 0;
        bool baseScheduleFailed = true;
        List<List<uint>> schedules = declaration.Surfaces.Select(_ => new List<uint>()).ToList();
        if (baseContinuation is not null &&
            TryReadW3dNamedPayloadStream(baseContinuation, out byte[] baseData))
        {
            W3dStaticBitStream baseStream = new(baseData, baseContinuationIsUncompressed);
            baseScheduleFailed = false;
            for (int surfaceIndex = 0; surfaceIndex < declaration.Surfaces.Count; surfaceIndex++)
            {
                W3dSurfaceDescriptor surface = declaration.Surfaces[surfaceIndex];
                uint previous = 0;
                for (uint change = 0; change < surface.CompiledResolutionChangeCount; change++)
                {
                    uint delta = baseStream.ReadCompressedUInt32(1);
                    if (baseStream.Failed || delta > uint.MaxValue - previous)
                    {
                        baseScheduleFailed = true;
                        break;
                    }

                    previous += delta;
                    schedules[surfaceIndex].Add(previous);
                    scheduledSurfaceUpdates++;
                }

                if (baseScheduleFailed)
                {
                    break;
                }
            }

            baseScheduleBits = baseStream.BitCount;
        }

        List<W3dProgressiveDecoderCheckpoint> checkpoints = new();
        List<Vector3> firstVertices = new();
        List<ModelTriangle> firstFaces = new();
        List<uint> followingSurfaceCounts = new();
        int firstSurfaceIndex = -1;
        int firstSurfacePayloadBits = 0;
        long continuationUpdates = 0;
        for (int index = 0; index < continuations.Count; index++)
        {
            if (!TryReadW3dNamedPayloadStream(continuations[index], out byte[] data) || data.Length < 4)
            {
                continue;
            }

            W3dStaticBitStream stream = new(
                data,
                index < continuationIsUncompressed.Count && continuationIsUncompressed[index]);
            W3dNativeProgressiveState state = W3dNativeProgressiveState.ReadContinuationUpdateCount;
            uint updateCount = stream.ReadUInt32();
            continuationUpdates += updateCount;
            state = W3dNativeProgressiveState.ReadNewFaceCount;
            uint newFaces = stream.ReadCompressedUInt32(1);
            state = W3dNativeProgressiveState.ReadNewResolutionChangeCount;
            uint newResolutionChanges = stream.ReadCompressedUInt32(3);
            state = W3dNativeProgressiveState.ReadCompiledFaceUpdateCount;
            uint compiledFaceUpdates = stream.ReadCompressedUInt32(2);
            state = W3dNativeProgressiveState.ReadCompiledResolutionChangeCount;
            uint compiledResolutionChanges = stream.ReadCompressedUInt32(4);
            state = W3dNativeProgressiveState.ReadChangedResolutionIndices;

            if (firstSurfaceIndex < 0)
            {
                firstSurfaceIndex = FindFirstScheduledSurface(schedules, updateCount);
                if (firstSurfaceIndex >= 0)
                {
                    W3dSurfaceDescriptor descriptor = declaration.Surfaces[firstSurfaceIndex];
                    if (stream.Failed ||
                        newFaces > descriptor.CompiledVertexCount ||
                        newResolutionChanges > descriptor.CompiledFaceUpdateCount ||
                        compiledFaceUpdates > descriptor.FinalFaceCount ||
                        compiledResolutionChanges != 0)
                    {
                        checkpoints.Add(new W3dProgressiveDecoderCheckpoint(
                            index,
                            updateCount,
                            newFaces,
                            newResolutionChanges,
                            compiledFaceUpdates,
                            compiledResolutionChanges,
                            stream.BitCount,
                            true));
                        continue;
                    }
                    List<uint> changedIndices = ReadW3dChangedVertexIndices(
                        stream,
                        compiledResolutionChanges,
                        currentVertexCount: 0);
                    DecodeW3dCompiledVertices(
                        stream,
                        descriptor,
                        newFaces,
                        changedIndices,
                        firstFaces,
                        declaration.InverseQuantizedPosition,
                        declaration.InverseQuantizedNormal,
                        declaration.InverseQuantizedTextureCoordinate,
                        firstVertices,
                        new List<Vector3>(),
                        Enumerable.Range(0, (int)((descriptor.CompiledAttributeWord1 >> 4) & 0xFU))
                            .Select(_ => new List<Vector2>())
                            .ToArray());
                    SkipW3dCompiledFaceUpdates(
                        stream,
                        newResolutionChanges,
                        changedIndices,
                        firstVertices.Count,
                        (int)newFaces);
                    DecodeW3dCompiledFaces(
                        stream,
                        compiledFaceUpdates,
                        changedIndices,
                        firstVertices.Count,
                        (int)newFaces,
                        firstFaces,
                        (declaration.MeshAttributes & 2U) != 0);
                    firstSurfacePayloadBits = stream.BitCount;
                    followingSurfaceCounts.Add(stream.ReadCompressedUInt32(1));
                    followingSurfaceCounts.Add(stream.ReadCompressedUInt32(3));
                    followingSurfaceCounts.Add(stream.ReadCompressedUInt32(2));
                    followingSurfaceCounts.Add(stream.ReadCompressedUInt32(4));
                }
            }

            // Retain the next state explicitly.  It documents the exact
            // transition without guessing at the mutation records that follow
            // it, which this method does not decode.
            _ = state;
            checkpoints.Add(new W3dProgressiveDecoderCheckpoint(
                index,
                updateCount,
                newFaces,
                newResolutionChanges,
                compiledFaceUpdates,
                compiledResolutionChanges,
                stream.BitCount,
                stream.Failed));
        }

        return new W3dProgressiveDecoderReport(
            declaration.Name,
            declaration.Surfaces.Count,
            declaration.MeshAttributes,
            declaration.DeclaredProgressiveUpdateCount,
            continuationUpdates > int.MaxValue ? int.MaxValue : (int)continuationUpdates,
            scheduledSurfaceUpdates,
            baseScheduleBits,
            baseScheduleFailed,
            firstSurfaceIndex,
            firstSurfacePayloadBits,
            firstVertices,
            firstFaces,
            followingSurfaceCounts,
            checkpoints);
    }

    private static int FindFirstScheduledSurface(IReadOnlyList<List<uint>> schedules, uint continuationUpdateCount)
    {
        for (uint update = 0; update < continuationUpdateCount; update++)
        {
            for (int surface = 0; surface < schedules.Count; surface++)
            {
                if (schedules[surface].Count > 0 && schedules[surface][0] == update)
                {
                    return surface;
                }
            }
        }

        return -1;
    }

    private static List<uint> ReadW3dChangedVertexIndices(
        W3dStaticBitStream stream,
        uint count,
        int currentVertexCount)
    {
        List<uint> indices = new((int)Math.Min(count, int.MaxValue));
        uint previous = 0;
        for (uint index = 0; index < count; index++)
        {
            int range = index == 0
                ? currentVertexCount
                : currentVertexCount - (int)previous;
            uint delta = stream.ReadCompressedUInt32(0x400 + Math.Max(1, range));
            uint value = index == 0 ? delta : previous + delta;
            TraceW3d(
                $"compiled changed face index={index} currentFaces={currentVertexCount} range={range} " +
                $"delta={delta} value={value} bit={stream.BitCount}");
            indices.Add(value);
            previous = value;
        }

        return indices;
    }

    private static void DecodeW3dCompiledVertices(
        W3dStaticBitStream stream,
        W3dSurfaceDescriptor descriptor,
        uint count,
        IReadOnlyList<uint> changedIndices,
        IReadOnlyList<ModelTriangle> faces,
        float inversePosition,
        float inverseNormal,
        float inverseTextureCoordinate,
        List<Vector3> vertices,
        List<Vector3> normals,
        List<Vector2>[] textureLayers)
    {
        int attributeMask = (int)(descriptor.CompiledAttributeWord1 & 0xFFU);
        int textureLayerCount = (attributeMask >> 4) & 0xF;
        if (textureLayers.Length != textureLayerCount)
        {
            throw new InvalidDataException("Compiled texture-layer state does not match its declaration.");
        }

        for (uint vertex = 0; vertex < count && !stream.Failed; vertex++)
        {
            uint positionOperation = 0, positionArgument = 0, positionSigns = 0, positionX = 0, positionY = 0, positionZ = 0;
            uint normalOperation = 0, normalSigns = 0, normalMagnitude = 0;
            uint textureOperation = 0, textureSigns = 0, textureU = 0, textureV = 0;
            Vector3 position = Vector3.Zero;
            if ((attributeMask & 1) != 0)
            {
                uint operation = stream.ReadCompressedByte(6);
                positionOperation = operation;
                uint argument = operation == 4 ? 0 : stream.ReadCompressedUInt32(5);
                positionArgument = argument;
                Vector3 predictor = ResolveW3dVectorPredictor(operation, argument, changedIndices, faces, vertices);
                uint signs = stream.ReadCompressedByte(7);
                uint x = stream.ReadCompressedUInt32(8);
                uint y = stream.ReadCompressedUInt32(8);
                uint z = stream.ReadCompressedUInt32(8);
                positionSigns = signs;
                positionX = x;
                positionY = y;
                positionZ = z;
                position = new Vector3(
                    predictor.X + (((signs & 1U) != 0 ? -(float)x : x) * inversePosition),
                    predictor.Y + (((signs & 2U) != 0 ? -(float)y : y) * inversePosition),
                    predictor.Z + (((signs & 4U) != 0 ? -(float)z : z) * inversePosition));
            }

            vertices.Add(position);

            if ((attributeMask & 2) != 0)
            {
                uint operation = stream.ReadCompressedByte(10);
                normalOperation = operation;
                uint argument = operation == 4 ? 0 : stream.ReadCompressedUInt32(9);
                _ = ResolveW3dVectorPredictor(operation, argument, changedIndices, faces, normals);
                normalSigns = stream.ReadCompressedByte(11);
                uint latitudeMagnitude = stream.ReadCompressedUInt32(12);
                normalMagnitude = latitudeMagnitude;
                float latitude = Math.Clamp(latitudeMagnitude * inverseNormal, 0.0f, 1.0f);
                // acos(0) supplies pi/2. That angle scales the available
                // longitude symbols at this latitude before the result is
                // rounded and 0x401 is added.
                int longitudeRange = inverseNormal > 0.0f
                    ? (int)Math.Floor(
                        (Math.Sqrt(Math.Max(0.0, (1.0 - latitude) * (1.0 + latitude))) *
                            Math.Acos(0.0) / inverseNormal) +
                        0.5)
                    : 0;
                uint longitudeMagnitude = stream.ReadCompressedUInt32(
                    0x401 + Math.Max(0, longitudeRange));
                TraceW3d(
                    $"compiled vertex normal vertex={vertex} op={operation} arg={argument} sign={normalSigns} " +
                    $"latitude={latitudeMagnitude} range={longitudeRange} longitude={longitudeMagnitude} bit={stream.BitCount}");
                // Position-only decoding needs the exact stream transition,
                // not the runtime's spherical normal reconstruction.
                normals.Add(Vector3.UnitZ);
            }

            for (int layer = 0; layer < textureLayerCount; layer++)
            {
                uint operation = stream.ReadCompressedByte(14);
                textureOperation = operation;
                uint argument = operation == 4 ? 0 : stream.ReadCompressedUInt32(15);
                Vector2 predictor = ResolveW3dVector2Predictor(operation, argument, changedIndices, faces, textureLayers[layer]);
                uint signs = stream.ReadCompressedByte(16);
                uint u = stream.ReadCompressedUInt32(17);
                uint v = stream.ReadCompressedUInt32(17);
                textureSigns = signs;
                textureU = u;
                textureV = v;
                textureLayers[layer].Add(new Vector2(
                    predictor.X + (((signs & 1U) != 0 ? -(float)u : u) * inverseTextureCoordinate),
                    predictor.Y + (((signs & 2U) != 0 ? -(float)v : v) * inverseTextureCoordinate)));
                TraceW3d(
                    $"compiled vertex uv vertex={vertex} layer={layer} op={operation} arg={argument} sign={signs} " +
                    $"u={u} v={v} bit={stream.BitCount}");
            }

            uint weightCount = stream.ReadCompressedUInt32(18);
            TraceW3d(
                $"compiled vertex vertex={vertex} positionOp={positionOperation} arg={positionArgument} sign={positionSigns} " +
                $"xyz={positionX},{positionY},{positionZ} weights={weightCount} bit={stream.BitCount}");
            if (weightCount > 64)
            {
                throw new InvalidDataException(
                    $"Compiled vertex tail lost synchronization at vertex {vertex}: " +
                    $"weightCount={weightCount}, bit={stream.BitCount}; " +
                    $"P={positionOperation}/{positionSigns}/{positionX},{positionY},{positionZ}; " +
                    $"N={normalOperation}/{normalSigns}/{normalMagnitude}; " +
                    $"U={textureOperation}/{textureSigns}/{textureU},{textureV}.");
            }
            for (uint weight = 0; weight < weightCount; weight++)
            {
                _ = stream.ReadCompressedUInt32(19);
                if (weight > 0)
                {
                    _ = stream.ReadCompressedUInt32(20);
                }
            }
        }
    }

    private static Vector3 ResolveW3dVectorPredictor(
        uint operation,
        uint argument,
        IReadOnlyList<uint> changedIndices,
        IReadOnlyList<ModelTriangle> faces,
        IReadOnlyList<Vector3> values)
    {
        if (operation >= 3 || argument >= changedIndices.Count || changedIndices[(int)argument] >= faces.Count)
        {
            return Vector3.Zero;
        }

        ModelTriangle face = faces[(int)changedIndices[(int)argument]];
        int valueIndex = operation switch
        {
            0 => face.A,
            1 => face.B,
            _ => face.C
        };
        return valueIndex >= 0 && valueIndex < values.Count ? values[valueIndex] : Vector3.Zero;
    }

    private static Vector2 ResolveW3dVector2Predictor(
        uint operation,
        uint argument,
        IReadOnlyList<uint> changedIndices,
        IReadOnlyList<ModelTriangle> faces,
        IReadOnlyList<Vector2> values)
    {
        if (operation >= 3 || argument >= changedIndices.Count || changedIndices[(int)argument] >= faces.Count)
        {
            return Vector2.Zero;
        }

        ModelTriangle face = faces[(int)changedIndices[(int)argument]];
        int valueIndex = operation switch
        {
            0 => face.A,
            1 => face.B,
            _ => face.C
        };
        return valueIndex >= 0 && valueIndex < values.Count ? values[valueIndex] : Vector2.Zero;
    }

    private static void SkipW3dCompiledFaceUpdates(
        W3dStaticBitStream stream,
        uint count,
        IReadOnlyList<uint> changedFaceIndices,
        int currentVertexCount,
        int newVertexCount)
    {
        List<W3dDeferredFaceUpdate> ignored = new();
        DecodeW3dCompiledFaceUpdates(
            stream,
            count,
            changedFaceIndices,
            currentVertexCount - newVertexCount,
            [],
            ignored);
    }

    private static void DecodeW3dCompiledFaceUpdates(
        W3dStaticBitStream stream,
        uint count,
        IReadOnlyList<uint> changedFaceIndices,
        int oldVertexCount,
        IReadOnlyList<ModelTriangle> faces,
        List<W3dDeferredFaceUpdate> updates)
    {
        for (uint index = 0; index < count && !stream.Failed; index++)
        {
            int startBit = stream.BitCount;
            uint changedSelector = stream.ReadCompressedUInt32(21);
            uint faceIndex = changedSelector < changedFaceIndices.Count
                ? changedFaceIndices[(int)changedSelector]
                : uint.MaxValue;
            int corner = (int)stream.ReadCompressedByte(22);
            uint vertexDelta = stream.ReadCompressedUInt32(23);
            int vertexIndex;
            if (vertexDelta == 0)
            {
                vertexIndex = unchecked((int)stream.ReadUInt32());
            }
            else
            {
                vertexIndex = oldVertexCount + (int)vertexDelta - 1;
            }

            uint attributeOperation = stream.ReadCompressedByte(24);
            if (attributeOperation > 3)
            {
                throw new InvalidDataException(
                    $"Unsupported compiled face-update attribute operation {attributeOperation}.");
            }

            // The attribute operation reconstructs the face update's newDown:
            // operations 0-2 copy one of the old face's position indices and
            // operation 3 carries a raw U32. An earlier version of this
            // decoder consumed it only as an unnamed attribute field.
            int newDownVertexIndex;
            if (attributeOperation == 3)
            {
                newDownVertexIndex = unchecked((int)stream.ReadUInt32());
            }
            else if (faceIndex < faces.Count)
            {
                ModelTriangle oldFace = faces[(int)faceIndex];
                newDownVertexIndex = attributeOperation switch
                {
                    0 => oldFace.A,
                    1 => oldFace.B,
                    _ => oldFace.C
                };
            }
            else
            {
                // InspectProgressiveDecoder deliberately has no reconstructed
                // face state. It still consumes the exact stream fields.
                newDownVertexIndex = unchecked((int)attributeOperation);
            }
            TraceW3d(
                $"compiled face update bit={startBit}->{stream.BitCount} changedSelector={changedSelector} " +
                $"face={faceIndex} context22={corner} delta={vertexDelta} vertex={vertexIndex} " +
                $"downOp={attributeOperation} down={newDownVertexIndex}");
            updates.Add(new W3dDeferredFaceUpdate(
                unchecked((int)faceIndex),
                corner,
                vertexIndex,
                newDownVertexIndex));
        }
    }

    private static void ApplyW3dFaceUpdatesUp(
        List<ModelTriangle> faces,
        IReadOnlyList<W3dDeferredFaceUpdate> updates,
        int firstUpdate,
        int updateCount)
    {
        int endUpdate = Math.Min(updates.Count, firstUpdate + updateCount);
        for (int index = firstUpdate; index < endUpdate; index++)
        {
            W3dDeferredFaceUpdate update = updates[index];
            if (update.FaceIndex < 0 || update.FaceIndex >= faces.Count || update.Corner is < 0 or > 2)
            {
                continue;
            }

            ModelTriangle face = faces[update.FaceIndex];
            faces[update.FaceIndex] = update.Corner switch
            {
                0 => face with { A = update.NewUpVertexIndex },
                1 => face with { B = update.NewUpVertexIndex },
                _ => face with { C = update.NewUpVertexIndex }
            };
        }
    }

    private static void AdvanceW3dPublishedResolution(
        IReadOnlyList<W3dCompiledSurfaceState> surfaces,
        uint targetResolution)
    {
        foreach (W3dCompiledSurfaceState surface in surfaces)
        {
            while (surface.ActiveResolutionChangeCount < surface.ResolutionChanges.Count &&
                   surface.ActiveResolutionChangeCount < surface.Schedule.Count &&
                   targetResolution > surface.Schedule[surface.ActiveResolutionChangeCount])
            {
                W3dCompiledResolutionChange change =
                    surface.ResolutionChanges[surface.ActiveResolutionChangeCount];
                surface.ActiveVertexCount = checked(surface.ActiveVertexCount + change.DeltaVertexCount);
                surface.ActiveFaceCount = checked(surface.ActiveFaceCount + change.DeltaFaceCount);
                ApplyW3dFaceUpdatesUp(
                    surface.Faces,
                    surface.FaceUpdates,
                    change.FirstFaceUpdate,
                    change.FaceUpdateCount);
                surface.ActiveResolutionChangeCount++;
            }
        }
    }

    private static void CompactW3dCompiledMesh(
        IReadOnlyList<Vector3> vertices,
        IReadOnlyList<Vector2> textureCoordinates,
        IReadOnlyList<ModelTriangle> triangles,
        out List<Vector3> compactVertices,
        out List<Vector2> compactTextureCoordinates,
        out List<ModelTriangle> compactTriangles)
    {
        HashSet<int> referencedVertices = new();
        HashSet<int> referencedTextureCoordinates = new();
        foreach (ModelTriangle triangle in triangles)
        {
            referencedVertices.Add(triangle.A);
            referencedVertices.Add(triangle.B);
            referencedVertices.Add(triangle.C);
            if (triangle.UVA >= 0)
            {
                referencedTextureCoordinates.Add(triangle.UVA);
            }

            if (triangle.UVB >= 0)
            {
                referencedTextureCoordinates.Add(triangle.UVB);
            }

            if (triangle.UVC >= 0)
            {
                referencedTextureCoordinates.Add(triangle.UVC);
            }
        }

        Dictionary<int, int> vertexRemap = new(referencedVertices.Count);
        Dictionary<int, int> uvRemap = new(referencedTextureCoordinates.Count);
        List<Vector3> resultVertices = new();
        List<Vector2> resultTextureCoordinates = new();
        for (int sourceIndex = 0; sourceIndex < vertices.Count; sourceIndex++)
        {
            if (referencedVertices.Contains(sourceIndex))
            {
                vertexRemap[sourceIndex] = resultVertices.Count;
                resultVertices.Add(vertices[sourceIndex]);
            }
        }
        for (int sourceIndex = 0; sourceIndex < textureCoordinates.Count; sourceIndex++)
        {
            if (referencedTextureCoordinates.Contains(sourceIndex))
            {
                uvRemap[sourceIndex] = resultTextureCoordinates.Count;
                resultTextureCoordinates.Add(textureCoordinates[sourceIndex]);
            }
        }

        List<ModelTriangle> resultTriangles = new(triangles.Count);
        foreach (ModelTriangle triangle in triangles)
        {
            int a = vertexRemap[triangle.A];
            int b = vertexRemap[triangle.B];
            int c = vertexRemap[triangle.C];
            int uvA = triangle.UVA >= 0 && uvRemap.TryGetValue(triangle.UVA, out int mappedUvA) ? mappedUvA : -1;
            int uvB = triangle.UVB >= 0 && uvRemap.TryGetValue(triangle.UVB, out int mappedUvB) ? mappedUvB : -1;
            int uvC = triangle.UVC >= 0 && uvRemap.TryGetValue(triangle.UVC, out int mappedUvC) ? mappedUvC : -1;
            resultTriangles.Add(triangle with
            {
                A = a,
                B = b,
                C = c,
                UVA = uvA,
                UVB = uvB,
                UVC = uvC
            });
        }

        compactVertices = resultVertices;
        compactTextureCoordinates = resultTextureCoordinates;
        compactTriangles = resultTriangles;
    }

    private static void BuildW3dCompiledMaterials(
        IReadOnlyList<W3dMaterial> parsedMaterials,
        IReadOnlyList<W3dCompiledSurfaceState> surfaces,
        out List<string> names,
        out List<string> textureFiles,
        out List<Vector3> colors,
        out List<float> opacities)
    {
        names = new List<string>(surfaces.Count);
        textureFiles = new List<string>(surfaces.Count);
        colors = new List<Vector3>(surfaces.Count);
        opacities = new List<float>(surfaces.Count);
        Dictionary<string, W3dMaterial> materialsByName = parsedMaterials
            .Where(static material => !string.IsNullOrWhiteSpace(material.Name))
            .GroupBy(static material => material.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(static group => group.Key, static group => group.First(), StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < surfaces.Count; index++)
        {
            string declaredMaterialName = surfaces[index].Descriptor.MaterialName;
            W3dMaterial? material = materialsByName.GetValueOrDefault(declaredMaterialName) ??
                (index < parsedMaterials.Count ? parsedMaterials[index] : null);
            names.Add(!string.IsNullOrWhiteSpace(material?.Name)
                ? material.Name
                : !string.IsNullOrWhiteSpace(declaredMaterialName)
                    ? declaredMaterialName
                    : $"W3D Surface {index}");
            textureFiles.Add(material?.TextureFileName ?? string.Empty);
            colors.Add(material?.DiffuseColor ?? new Vector3(0.72f, 0.72f, 0.78f));
            opacities.Add(material?.Opacity ?? 1.0f);
            TraceW3d(
                $"compiled material surface={index} declared={declaredMaterialName} " +
                $"resolved={material?.Name ?? string.Empty} texture={material?.TextureFileName ?? string.Empty} " +
                $"diffuse={(material?.DiffuseColor.X ?? 0.72f):R}," +
                $"{(material?.DiffuseColor.Y ?? 0.72f):R},{(material?.DiffuseColor.Z ?? 0.78f):R} " +
                $"opacity={material?.Opacity ?? 1.0f:R}");
        }
    }

    private static void DecodeW3dCompiledFaces(
        W3dStaticBitStream stream,
        uint count,
        IReadOnlyList<uint> changedFaceIndices,
        int currentVertexCount,
        int newVertexCount,
        List<ModelTriangle> faces,
        bool hasNeighborFaceStream,
        IReadOnlyList<W3dCompiledSurfaceState>? surfaces = null,
        int surfaceIndex = 0)
    {
        if (hasNeighborFaceStream && surfaces is null)
        {
            surfaces =
            [
                new W3dCompiledSurfaceState
                {
                    Descriptor = new W3dSurfaceDescriptor(),
                    Schedule = []
                }
            ];
        }

        int oldVertexCount = currentVertexCount - newVertexCount;
        for (uint faceIndex = 0; faceIndex < count && !stream.Failed; faceIndex++)
        {
            int a = ReadW3dCompiledFacePosition(
                stream, changedFaceIndices, faces, oldVertexCount, currentVertexCount);
            int b = ReadW3dCompiledFacePosition(
                stream, changedFaceIndices, faces, oldVertexCount, currentVertexCount);
            int c = ReadW3dCompiledFacePosition(
                stream, changedFaceIndices, faces, oldVertexCount, currentVertexCount);

            if (hasNeighborFaceStream)
            {
                W3dCompiledNeighborFace neighborFace = DecodeW3dCompiledNeighborFace(
                    stream,
                    changedFaceIndices,
                    faces.Count,
                    surfaces!,
                    surfaceIndex);
                surfaces![surfaceIndex].NeighborFaces.Add(neighborFace);
            }

            faces.Add(new ModelTriangle(a, b, c));
        }
    }

    /// <summary>
    /// Reconstructs the optional per-face adjacency record guarded by
    /// mesh-attribute bit 1. The record is decoder bookkeeping rather than a
    /// second render triangle, but it must be consumed to keep contexts 1/3/2/4
    /// aligned for the following surface update.
    /// </summary>
    private static W3dCompiledNeighborFace DecodeW3dCompiledNeighborFace(
        W3dStaticBitStream stream,
        IReadOnlyList<uint> changedFaceIndices,
        int currentFaceCount,
        IReadOnlyList<W3dCompiledSurfaceState> surfaces,
        int surfaceIndex)
    {
        uint faceType = stream.ReadCompressedByte(29);
        uint cornerType0 = stream.ReadCompressedByte(30);
        uint cornerType1 = stream.ReadCompressedByte(30);
        uint cornerType2 = stream.ReadCompressedByte(30);
        W3dCompiledNeighborFace result = new()
        {
            FaceFlags = checked((byte)faceType)
        };
        TraceW3d(
            $"compiled neighbor face={currentFaceCount} faceFlags={faceType} " +
            $"cornerTypes={cornerType0},{cornerType1},{cornerType2} bit={stream.BitCount}");

        uint[] cornerTypes = [cornerType0, cornerType1, cornerType2];

        for (int corner = 0; corner < 3 && !stream.Failed; corner++)
        {
            uint operation = stream.ReadCompressedByte(31);
            int neighborMesh;
            int neighborFace;
            if (operation <= 2)
            {
                uint changedSelector = stream.ReadCompressedUInt32(34);
                uint chainDepth = stream.ReadCompressedUInt32(35);
                if (changedSelector >= changedFaceIndices.Count)
                {
                    throw new InvalidDataException(
                        $"Compiled auxiliary face selector {changedSelector} exceeds " +
                        $"the changed-face list of {changedFaceIndices.Count} entries.");
                }

                neighborMesh = surfaceIndex;
                neighborFace = checked((int)changedFaceIndices[(int)changedSelector]);
                int neighborCorner = checked((int)operation);
                for (uint link = 0; link < chainDepth; link++)
                {
                    if (neighborMesh < 0 || neighborMesh >= surfaces.Count ||
                        neighborFace < 0 || neighborFace >= surfaces[neighborMesh].NeighborFaces.Count)
                    {
                        throw new InvalidDataException(
                            $"Compiled neighbor chain leaves the reconstructed adjacency store at " +
                            $"mesh={neighborMesh}, face={neighborFace}, corner={neighborCorner}.");
                    }

                    W3dCompiledNeighborFace linked = surfaces[neighborMesh].NeighborFaces[neighborFace];
                    neighborMesh = linked.NeighborMeshes[neighborCorner];
                    neighborFace = linked.NeighborFaces[neighborCorner];
                    neighborCorner = linked.CornerFlags[neighborCorner] & 3;
                }
            }
            else if (operation == 3)
            {
                // Operation 3 has no meaning of its own: read as an extended
                // operation, its unsigned changed-face selector (operation - 6)
                // is out of range, so no valid stream uses it.
                throw new InvalidDataException("Compiled auxiliary face operation 3 is reserved.");
            }
            else if (operation == 4)
            {
                neighborMesh = checked((int)stream.ReadCompressedUInt32(32));
                neighborFace = checked((int)stream.ReadCompressedUInt32(0x400 + Math.Max(0, currentFaceCount)));
            }
            else if (operation == 5)
            {
                neighborMesh = checked((int)stream.ReadCompressedUInt32(32));
                neighborFace = checked(currentFaceCount + (int)stream.ReadCompressedUInt32(33));
            }
            else
            {
                uint changedSelector = operation - 6;
                neighborMesh = checked((int)stream.ReadCompressedUInt32(32));
                uint delta = stream.ReadCompressedUInt32(36);
                if (changedSelector >= changedFaceIndices.Count)
                {
                    throw new InvalidDataException(
                        $"Compiled auxiliary operation {operation} selects changed face " +
                        $"{changedSelector} from {changedFaceIndices.Count} entries.");
                }

                neighborFace = checked((int)(changedFaceIndices[(int)changedSelector] + delta));
            }

            result.NeighborMeshes[corner] = neighborMesh;
            result.NeighborFaces[corner] = neighborFace;
            result.CornerFlags[corner] = checked((byte)cornerTypes[corner]);
            TraceW3d(
                $"compiled neighbor corner={corner} op={operation} " +
                $"mesh={neighborMesh} face={neighborFace} flags={cornerTypes[corner]} bit={stream.BitCount}");
        }

        return result;
    }

    private static int ReadW3dCompiledFacePosition(
        W3dStaticBitStream stream,
        IReadOnlyList<uint> changedFaceIndices,
        IReadOnlyList<ModelTriangle> faces,
        int oldVertexCount,
        int currentVertexCount)
    {
        uint operation = stream.ReadCompressedByte(25);
        if (operation == 0)
        {
            int value = unchecked((int)stream.ReadUInt32());
            TraceW3d($"compiled face position op=0 value={value} bit={stream.BitCount}");
            return value;
        }

        if (operation == 1)
        {
            uint delta = stream.ReadCompressedUInt32(26);
            int value = oldVertexCount + unchecked((int)delta);
            TraceW3d($"compiled face position op=1 delta={delta} value={value} bit={stream.BitCount}");
            return value;
        }

        if (operation is >= 2 and <= 4)
        {
            uint selector = stream.ReadCompressedUInt32(27);
            uint delta = stream.ReadCompressedUInt32(28);
            if (selector >= changedFaceIndices.Count || changedFaceIndices[(int)selector] >= faces.Count)
            {
                return -1;
            }

            ModelTriangle predictor = faces[(int)changedFaceIndices[(int)selector]];
            int value = operation switch
            {
                2 => predictor.A,
                3 => predictor.B,
                _ => predictor.C
            };
            int result = value + unchecked((int)delta);
            TraceW3d($"compiled face position op={operation} selector={selector} delta={delta} value={result} bit={stream.BitCount}");
            return result;
        }

        throw new InvalidDataException(
            $"Unsupported compiled face position operation {operation} for {currentVertexCount} vertices.");
    }
}
