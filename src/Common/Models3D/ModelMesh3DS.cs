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

using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;

namespace Khameleon.Common.Models3D;

public sealed class ModelMesh3DS : ModelMesh
{
    private ModelMesh3DS(ModelMesh source)
        : base(source)
    {
    }

    internal static bool TryLoad(string fullPath, out ModelMesh mesh)
    {
        if (!TryLoadStudio3ds(fullPath, out ModelMesh parsedMesh) || parsedMesh.IsEmpty)
        {
            mesh = ModelMesh.Empty;
            return false;
        }

        mesh = new ModelMesh3DS(parsedMesh);
        return true;
    }
    private sealed class Studio3dsObjectMesh
    {
        public Studio3dsObjectMesh(
            string name,
            List<Vector3> vertices,
            List<Vector2> textureCoordinates,
            List<Studio3dsFace> faces)
        {
            Name = name;
            Vertices = vertices;
            TextureCoordinates = textureCoordinates;
            Faces = faces;
        }

        public string Name { get; }

        public List<Vector3> Vertices { get; }

        public List<Vector2> TextureCoordinates { get; }

        public List<Studio3dsFace> Faces { get; }
    }

    private readonly record struct Studio3dsFace(int A, int B, int C, string MaterialName);

    private sealed class Studio3dsMaterial
    {
        public string Name { get; init; } = string.Empty;

        public string TextureFileName { get; init; } = string.Empty;

        public Vector3 DiffuseColor { get; init; } = Vector3.One;

        public float Opacity { get; init; } = 1.0f;
    }

    private readonly record struct Studio3dsNodeTransform(
        string Name,
        Vector3 Position,
        Quaternion Rotation,
        Vector3 Scale);

    private const ushort ChunkEditObject = 0x4000;
    private const ushort ChunkMain = 0x4D4D;
    private const ushort ChunkEditor = 0x3D3D;
    private const ushort ChunkTriangularMesh = 0x4100;
    private const ushort ChunkVerticesList = 0x4110;
    private const ushort ChunkFacesDescription = 0x4120;
    private const ushort ChunkFacesMaterial = 0x4130;
    private const ushort ChunkMappingCoordinatesList = 0x4140;
    private const ushort ChunkMaterialBlock = 0xAFFF;
    private const ushort ChunkMaterialName = 0xA000;
    private const ushort ChunkMaterialDiffuseColor = 0xA020;
    private const ushort ChunkMaterialTransparency = 0xA050;
    private const ushort ChunkMaterialTextureMap = 0xA200;
    private const ushort ChunkMaterialMapFileName = 0xA300;
    private const ushort ChunkColorFloat = 0x0010;
    private const ushort ChunkColor24 = 0x0011;
    private const ushort ChunkLinearColor24 = 0x0012;
    private const ushort ChunkLinearColorFloat = 0x0013;
    private const ushort ChunkPercentInt = 0x0030;
    private const ushort ChunkPercentFloat = 0x0031;
    private const ushort ChunkKeyframer = 0xB000;
    private const ushort ChunkKeyframeObjectNode = 0xB002;
    private const ushort ChunkKeyframeNodeHeader = 0xB010;
    private const ushort ChunkKeyframePositionTrack = 0xB020;
    private const ushort ChunkKeyframeRotationTrack = 0xB021;
    private const ushort ChunkKeyframeScaleTrack = 0xB022;
    private const ushort TrackKeyUseTension = 0x0001;
    private const ushort TrackKeyUseContinuity = 0x0002;
    private const ushort TrackKeyUseBias = 0x0004;
    private const ushort TrackKeyUseEaseTo = 0x0008;
    private const ushort TrackKeyUseEaseFrom = 0x0010;
    private static bool TryLoadStudio3ds(string fullPath, out ModelMesh mesh)
    {
        List<Studio3dsObjectMesh> objectMeshes = new List<Studio3dsObjectMesh>();
        List<Studio3dsMaterial> materials = new List<Studio3dsMaterial>();
        List<Vector3> vertices = new List<Vector3>();
        List<ModelTriangle> triangles = new List<ModelTriangle>();
        List<Vector2> textureCoordinates = new List<Vector2>();
        Dictionary<string, int> materialIndexByName = new(StringComparer.OrdinalIgnoreCase);
        List<string> materialNames = new List<string>();
        List<string> materialTextureFiles = new List<string>();
        List<Vector3> materialColors = new List<Vector3>();
        List<float> materialOpacities = new List<float>();

        using FileStream stream = File.OpenRead(fullPath);
        using BinaryReader reader = new BinaryReader(stream);
        Parse3dsChunks(reader, stream.Length, objectMeshes, materials);
        foreach (Studio3dsMaterial material in materials)
        {
            if (string.IsNullOrWhiteSpace(material.Name) || materialIndexByName.ContainsKey(material.Name))
            {
                continue;
            }

            materialIndexByName[material.Name] = materialTextureFiles.Count;
            materialNames.Add(material.Name);
            materialTextureFiles.Add(material.TextureFileName ?? string.Empty);
            materialColors.Add(material.DiffuseColor);
            materialOpacities.Add(material.Opacity);
        }

        foreach (Studio3dsObjectMesh objectMesh in objectMeshes)
        {
            AppendObjectMeshGeometry(
                vertices,
                triangles,
                textureCoordinates,
                objectMesh,
                null,
                materialIndexByName);
        }

        mesh = CreateNormalizedMesh(vertices, triangles, textureCoordinates, materialNames, materialTextureFiles, materialColors, materialOpacities);
        return !mesh.IsEmpty;
    }

    private static void Parse3dsChunks(
        BinaryReader reader,
        long endPosition,
        List<Studio3dsObjectMesh> objectMeshes,
        List<Studio3dsMaterial> materials)
    {
        while (reader.BaseStream.Position + 6 <= endPosition)
        {
            long chunkStart = reader.BaseStream.Position;
            ushort chunkId = reader.ReadUInt16();
            uint chunkLength = reader.ReadUInt32();
            if (chunkLength < 6)
            {
                break;
            }

            long chunkEnd = chunkStart + chunkLength;
            if (chunkEnd > endPosition)
            {
                reader.BaseStream.Position = endPosition;
                break;
            }

            switch (chunkId)
            {
                case ChunkMain:
                case ChunkEditor:
                case ChunkTriangularMesh:
                    Parse3dsChunks(reader, chunkEnd, objectMeshes, materials);
                    break;
                case ChunkEditObject:
                    Parse3dsObjectChunk(reader, chunkEnd, objectMeshes);
                    break;
                case ChunkMaterialBlock:
                    Parse3dsMaterialBlock(reader, chunkEnd, materials);
                    break;
                default:
                    reader.BaseStream.Position = chunkEnd;
                    break;
            }

            reader.BaseStream.Position = chunkEnd;
        }
    }

    private static void Parse3dsObjectChunk(
        BinaryReader reader,
        long objectChunkEnd,
        List<Studio3dsObjectMesh> objectMeshes)
    {
        string objectName = ReadNullTerminatedString(reader, objectChunkEnd);

        List<Vector3> objectVertices = new List<Vector3>();
        List<Vector2> objectTextureCoordinates = new List<Vector2>();
        List<Studio3dsFace> objectFaces = new List<Studio3dsFace>();
        Parse3dsObjectData(reader, objectChunkEnd, objectVertices, objectTextureCoordinates, objectFaces);
        if (objectVertices.Count == 0 || objectFaces.Count == 0)
        {
            return;
        }

        objectMeshes.Add(new Studio3dsObjectMesh(objectName, objectVertices, objectTextureCoordinates, objectFaces));
    }

    private static void Parse3dsObjectData(
        BinaryReader reader,
        long endPosition,
        List<Vector3> objectVertices,
        List<Vector2> objectTextureCoordinates,
        List<Studio3dsFace> objectFaces)
    {
        while (reader.BaseStream.Position + 6 <= endPosition)
        {
            long chunkStart = reader.BaseStream.Position;
            ushort chunkId = reader.ReadUInt16();
            uint chunkLength = reader.ReadUInt32();
            if (chunkLength < 6)
            {
                break;
            }

            long chunkEnd = chunkStart + chunkLength;
            if (chunkEnd > endPosition)
            {
                reader.BaseStream.Position = endPosition;
                break;
            }

            switch (chunkId)
            {
                case ChunkTriangularMesh:
                    Parse3dsObjectData(reader, chunkEnd, objectVertices, objectTextureCoordinates, objectFaces);
                    break;
                case ChunkVerticesList:
                    Read3dsVertices(reader, chunkEnd, objectVertices);
                    break;
                case ChunkFacesDescription:
                    Read3dsFaces(reader, chunkEnd, objectVertices.Count, objectFaces);
                    break;
                case ChunkMappingCoordinatesList:
                    Read3dsTextureCoordinates(reader, chunkEnd, objectTextureCoordinates);
                    break;
                default:
                    reader.BaseStream.Position = chunkEnd;
                    break;
            }

            reader.BaseStream.Position = chunkEnd;
        }
    }

    private static void Read3dsVertices(BinaryReader reader, long chunkEnd, List<Vector3> objectVertices)
    {
        if (reader.BaseStream.Position + 2 > chunkEnd)
        {
            return;
        }

        ushort count = reader.ReadUInt16();
        for (int index = 0; index < count; index++)
        {
            if (reader.BaseStream.Position + 12 > chunkEnd)
            {
                break;
            }

            float x = reader.ReadSingle();
            float y = reader.ReadSingle();
            float z = reader.ReadSingle();
            // Match legacy Khameleon 3DS loader axis mapping:
            // source (x,y,z) -> app (x,-z,y), so models stand upright.
            objectVertices.Add(new Vector3(x, -z, y));
        }
    }

    private static void Read3dsFaces(
        BinaryReader reader,
        long chunkEnd,
        int vertexCount,
        List<Studio3dsFace> objectFaces)
    {
        if (reader.BaseStream.Position + 2 > chunkEnd)
        {
            return;
        }

        ushort count = reader.ReadUInt16();
        int[] faceA = new int[count];
        int[] faceB = new int[count];
        int[] faceC = new int[count];
        string[] faceMaterialNames = new string[count];
        for (int index = 0; index < count; index++)
        {
            faceA[index] = -1;
            faceB[index] = -1;
            faceC[index] = -1;
            faceMaterialNames[index] = string.Empty;
        }

        for (int index = 0; index < count; index++)
        {
            if (reader.BaseStream.Position + 8 > chunkEnd)
            {
                break;
            }

            int a = reader.ReadUInt16();
            int b = reader.ReadUInt16();
            int c = reader.ReadUInt16();
            _ = reader.ReadUInt16();

            if (a < vertexCount &&
                b < vertexCount &&
                c < vertexCount &&
                a != b &&
                b != c &&
                c != a)
            {
                faceA[index] = a;
                faceB[index] = b;
                faceC[index] = c;
            }
        }

        while (reader.BaseStream.Position + 6 <= chunkEnd)
        {
            long subChunkStart = reader.BaseStream.Position;
            ushort subChunkId = reader.ReadUInt16();
            uint subChunkLength = reader.ReadUInt32();
            if (subChunkLength < 6)
            {
                break;
            }

            long subChunkEnd = subChunkStart + subChunkLength;
            if (subChunkEnd > chunkEnd)
            {
                reader.BaseStream.Position = chunkEnd;
                break;
            }

            if (subChunkId == ChunkFacesMaterial)
            {
                string materialName = ReadNullTerminatedString(reader, subChunkEnd);
                if (reader.BaseStream.Position + 2 <= subChunkEnd)
                {
                    ushort assignedFaceCount = reader.ReadUInt16();
                    for (int index = 0; index < assignedFaceCount; index++)
                    {
                        if (reader.BaseStream.Position + 2 > subChunkEnd)
                        {
                            break;
                        }

                        int faceIndex = reader.ReadUInt16();
                        if (faceIndex >= 0 && faceIndex < faceMaterialNames.Length)
                        {
                            faceMaterialNames[faceIndex] = materialName;
                        }
                    }
                }
            }

            reader.BaseStream.Position = subChunkEnd;
        }

        for (int index = 0; index < count; index++)
        {
            if (faceA[index] < 0 || faceB[index] < 0 || faceC[index] < 0)
            {
                continue;
            }

            objectFaces.Add(new Studio3dsFace(faceA[index], faceB[index], faceC[index], faceMaterialNames[index]));
        }
    }

    private static void Read3dsTextureCoordinates(BinaryReader reader, long chunkEnd, List<Vector2> objectTextureCoordinates)
    {
        if (reader.BaseStream.Position + 2 > chunkEnd)
        {
            return;
        }

        ushort count = reader.ReadUInt16();
        for (int index = 0; index < count; index++)
        {
            if (reader.BaseStream.Position + 8 > chunkEnd)
            {
                break;
            }

            float u = reader.ReadSingle();
            float v = reader.ReadSingle();
            // Classic 3DS UV space uses bottom-left origin; SDL expects top-left.
            objectTextureCoordinates.Add(new Vector2(u, 1.0f - v));
        }
    }

    private static void Parse3dsMaterialBlock(BinaryReader reader, long chunkEnd, List<Studio3dsMaterial> materials)
    {
        string materialName = string.Empty;
        string textureFileName = string.Empty;
        Vector3 diffuseColor = Vector3.One;
        float opacity = 1.0f;

        while (reader.BaseStream.Position + 6 <= chunkEnd)
        {
            long subChunkStart = reader.BaseStream.Position;
            ushort subChunkId = reader.ReadUInt16();
            uint subChunkLength = reader.ReadUInt32();
            if (subChunkLength < 6)
            {
                break;
            }

            long subChunkEnd = subChunkStart + subChunkLength;
            if (subChunkEnd > chunkEnd)
            {
                reader.BaseStream.Position = chunkEnd;
                break;
            }

            switch (subChunkId)
            {
                case ChunkMaterialName:
                    materialName = ReadNullTerminatedString(reader, subChunkEnd);
                    break;
                case ChunkMaterialDiffuseColor:
                    if (TryRead3dsColor(reader, subChunkEnd, out Vector3 parsedColor))
                    {
                        diffuseColor = parsedColor;
                    }

                    break;
                case ChunkMaterialTransparency:
                    if (TryRead3dsPercentage(reader, subChunkEnd, out float transparency))
                    {
                        opacity = Math.Clamp(1.0f - transparency, 0.0f, 1.0f);
                    }

                    break;
                case ChunkMaterialTextureMap:
                    textureFileName = Parse3dsMaterialTextureMap(reader, subChunkEnd);
                    break;
            }

            reader.BaseStream.Position = subChunkEnd;
        }

        if (string.IsNullOrWhiteSpace(materialName))
        {
            return;
        }

        materials.Add(new Studio3dsMaterial
        {
            Name = materialName.Trim(),
            TextureFileName = (textureFileName ?? string.Empty).Trim(),
            DiffuseColor = diffuseColor,
            Opacity = opacity
        });
    }

    private static bool TryRead3dsPercentage(BinaryReader reader, long chunkEnd, out float percentage)
    {
        percentage = 0.0f;
        while (reader.BaseStream.Position + 6 <= chunkEnd)
        {
            long subChunkStart = reader.BaseStream.Position;
            ushort subChunkId = reader.ReadUInt16();
            uint subChunkLength = reader.ReadUInt32();
            if (subChunkLength < 6)
            {
                break;
            }

            long subChunkEnd = subChunkStart + subChunkLength;
            if (subChunkEnd > chunkEnd)
            {
                reader.BaseStream.Position = chunkEnd;
                break;
            }

            switch (subChunkId)
            {
                case ChunkPercentInt:
                    if (reader.BaseStream.Position + 2 <= subChunkEnd)
                    {
                        percentage = Math.Clamp(reader.ReadUInt16() / 100.0f, 0.0f, 1.0f);
                        return true;
                    }

                    break;
                case ChunkPercentFloat:
                    if (reader.BaseStream.Position + 4 <= subChunkEnd)
                    {
                        percentage = Math.Clamp(reader.ReadSingle() / 100.0f, 0.0f, 1.0f);
                        return true;
                    }

                    break;
            }

            reader.BaseStream.Position = subChunkEnd;
        }

        return false;
    }

    private static bool TryRead3dsColor(BinaryReader reader, long chunkEnd, out Vector3 color)
    {
        color = Vector3.One;
        while (reader.BaseStream.Position + 6 <= chunkEnd)
        {
            long subChunkStart = reader.BaseStream.Position;
            ushort subChunkId = reader.ReadUInt16();
            uint subChunkLength = reader.ReadUInt32();
            if (subChunkLength < 6)
            {
                break;
            }

            long subChunkEnd = subChunkStart + subChunkLength;
            if (subChunkEnd > chunkEnd)
            {
                reader.BaseStream.Position = chunkEnd;
                break;
            }

            switch (subChunkId)
            {
                case ChunkColorFloat:
                case ChunkLinearColorFloat:
                    if (reader.BaseStream.Position + 12 <= subChunkEnd)
                    {
                        float r = Math.Clamp(reader.ReadSingle(), 0.0f, 1.0f);
                        float g = Math.Clamp(reader.ReadSingle(), 0.0f, 1.0f);
                        float b = Math.Clamp(reader.ReadSingle(), 0.0f, 1.0f);
                        color = new Vector3(r, g, b);
                        return true;
                    }

                    break;
                case ChunkColor24:
                case ChunkLinearColor24:
                    if (reader.BaseStream.Position + 3 <= subChunkEnd)
                    {
                        const float byteToFloat = 1.0f / 255.0f;
                        float r = reader.ReadByte() * byteToFloat;
                        float g = reader.ReadByte() * byteToFloat;
                        float b = reader.ReadByte() * byteToFloat;
                        color = new Vector3(r, g, b);
                        return true;
                    }

                    break;
            }

            reader.BaseStream.Position = subChunkEnd;
        }

        return false;
    }

    private static string Parse3dsMaterialTextureMap(BinaryReader reader, long chunkEnd)
    {
        string textureFileName = string.Empty;
        while (reader.BaseStream.Position + 6 <= chunkEnd)
        {
            long subChunkStart = reader.BaseStream.Position;
            ushort subChunkId = reader.ReadUInt16();
            uint subChunkLength = reader.ReadUInt32();
            if (subChunkLength < 6)
            {
                break;
            }

            long subChunkEnd = subChunkStart + subChunkLength;
            if (subChunkEnd > chunkEnd)
            {
                reader.BaseStream.Position = chunkEnd;
                break;
            }

            if (subChunkId == ChunkMaterialMapFileName)
            {
                textureFileName = ReadNullTerminatedString(reader, subChunkEnd);
            }

            reader.BaseStream.Position = subChunkEnd;
        }

        return textureFileName;
    }

    private static void AppendObjectMeshGeometry(
        List<Vector3> vertices,
        List<ModelTriangle> triangles,
        List<Vector2> textureCoordinates,
        Studio3dsObjectMesh objectMesh,
        Matrix4x4? transform,
        Dictionary<string, int> materialIndexByName)
    {
        if (objectMesh.Vertices.Count == 0 || objectMesh.Faces.Count == 0)
        {
            return;
        }

        int vertexOffset = vertices.Count;
        if (transform.HasValue)
        {
            Matrix4x4 matrix = transform.Value;
            foreach (Vector3 vertex in objectMesh.Vertices)
            {
                vertices.Add(Vector3.Transform(vertex, matrix));
            }
        }
        else
        {
            vertices.AddRange(objectMesh.Vertices);
        }

        int textureOffset = textureCoordinates.Count;
        textureCoordinates.AddRange(objectMesh.TextureCoordinates);

        foreach (Studio3dsFace face in objectMesh.Faces)
        {
            int materialIndex = ResolveMaterialIndex(face.MaterialName, materialIndexByName);
            int uvA = face.A >= 0 && face.A < objectMesh.TextureCoordinates.Count
                ? face.A + textureOffset
                : -1;
            int uvB = face.B >= 0 && face.B < objectMesh.TextureCoordinates.Count
                ? face.B + textureOffset
                : -1;
            int uvC = face.C >= 0 && face.C < objectMesh.TextureCoordinates.Count
                ? face.C + textureOffset
                : -1;
            triangles.Add(
                new ModelTriangle(
                    face.A + vertexOffset,
                    face.B + vertexOffset,
                    face.C + vertexOffset,
                    uvA,
                    uvB,
                    uvC,
                    materialIndex));
        }
    }

    private static void Append3dsInstancedMeshes(
        List<Vector3> vertices,
        List<ModelTriangle> triangles,
        List<Vector2> textureCoordinates,
        List<Studio3dsObjectMesh> objectMeshes,
        List<Studio3dsNodeTransform> nodeTransforms,
        Dictionary<string, int> materialIndexByName)
    {
        if (objectMeshes.Count == 0 || nodeTransforms.Count == 0)
        {
            return;
        }

        Dictionary<string, Studio3dsObjectMesh> objectMeshByName = new(StringComparer.OrdinalIgnoreCase);
        foreach (Studio3dsObjectMesh objectMesh in objectMeshes)
        {
            if (string.IsNullOrWhiteSpace(objectMesh.Name) || objectMeshByName.ContainsKey(objectMesh.Name))
            {
                continue;
            }

            objectMeshByName[objectMesh.Name] = objectMesh;
        }

        Dictionary<string, List<Studio3dsNodeTransform>> nodesByName = new(StringComparer.OrdinalIgnoreCase);
        foreach (Studio3dsNodeTransform nodeTransform in nodeTransforms)
        {
            if (string.IsNullOrWhiteSpace(nodeTransform.Name) ||
                nodeTransform.Name.Equals("$$$DUMMY", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!nodesByName.TryGetValue(nodeTransform.Name, out List<Studio3dsNodeTransform>? transforms))
            {
                transforms = new List<Studio3dsNodeTransform>();
                nodesByName[nodeTransform.Name] = transforms;
            }

            transforms.Add(nodeTransform);
        }

        foreach ((string objectName, List<Studio3dsNodeTransform> transforms) in nodesByName)
        {
            if (transforms.Count <= 1 || !objectMeshByName.TryGetValue(objectName, out Studio3dsObjectMesh? objectMesh))
            {
                continue;
            }

            int baseTransformIndex = Resolve3dsBaseTransformIndex(objectMesh, transforms);
            if (baseTransformIndex < 0 || baseTransformIndex >= transforms.Count)
            {
                continue;
            }

            Vector3 basePosition = transforms[baseTransformIndex].Position;
            for (int index = 0; index < transforms.Count; index++)
            {
                if (index == baseTransformIndex)
                {
                    continue;
                }

                Vector3 delta = transforms[index].Position - basePosition;
                Matrix4x4 relativeTransform = Matrix4x4.CreateTranslation(delta);
                AppendObjectMeshGeometry(
                    vertices,
                    triangles,
                    textureCoordinates,
                    objectMesh,
                    relativeTransform,
                    materialIndexByName);
            }
        }
    }

    private static int Resolve3dsBaseTransformIndex(Studio3dsObjectMesh objectMesh, List<Studio3dsNodeTransform> transforms)
    {
        if (transforms.Count == 0)
        {
            return -1;
        }

        if (objectMesh.Vertices.Count == 0)
        {
            return 0;
        }

        Vector3 centroid = Vector3.Zero;
        for (int index = 0; index < objectMesh.Vertices.Count; index++)
        {
            centroid += objectMesh.Vertices[index];
        }

        centroid /= objectMesh.Vertices.Count;
        int bestIndex = 0;
        float bestDistanceSquared = float.PositiveInfinity;
        for (int index = 0; index < transforms.Count; index++)
        {
            Vector3 delta = transforms[index].Position - centroid;
            float distanceSquared = delta.LengthSquared();
            if (distanceSquared < bestDistanceSquared)
            {
                bestDistanceSquared = distanceSquared;
                bestIndex = index;
            }
        }

        return bestIndex;
    }

    private static int ResolveMaterialIndex(string materialName, Dictionary<string, int> materialIndexByName)
    {
        if (string.IsNullOrWhiteSpace(materialName))
        {
            return -1;
        }

        return materialIndexByName.TryGetValue(materialName.Trim(), out int materialIndex)
            ? materialIndex
            : -1;
    }

    private static List<Studio3dsNodeTransform> Parse3dsNodeTransforms(BinaryReader reader, long endPosition)
    {
        List<Studio3dsNodeTransform> nodeTransforms = new List<Studio3dsNodeTransform>();
        Parse3dsNodeChunks(reader, endPosition, nodeTransforms);
        return nodeTransforms;
    }

    private static void Parse3dsNodeChunks(BinaryReader reader, long endPosition, List<Studio3dsNodeTransform> nodeTransforms)
    {
        while (reader.BaseStream.Position + 6 <= endPosition)
        {
            long chunkStart = reader.BaseStream.Position;
            ushort chunkId = reader.ReadUInt16();
            uint chunkLength = reader.ReadUInt32();
            if (chunkLength < 6)
            {
                break;
            }

            long chunkEnd = chunkStart + chunkLength;
            if (chunkEnd > endPosition)
            {
                reader.BaseStream.Position = endPosition;
                break;
            }

            switch (chunkId)
            {
                case ChunkMain:
                case ChunkKeyframer:
                    Parse3dsNodeChunks(reader, chunkEnd, nodeTransforms);
                    break;
                case ChunkEditObject:
                    ReadNullTerminatedString(reader, chunkEnd);
                    Parse3dsNodeChunks(reader, chunkEnd, nodeTransforms);
                    break;
                case ChunkKeyframeObjectNode:
                    Parse3dsKeyframeObjectNode(reader, chunkEnd, nodeTransforms);
                    break;
                default:
                    reader.BaseStream.Position = chunkEnd;
                    break;
            }

            reader.BaseStream.Position = chunkEnd;
        }
    }

    private static void Parse3dsKeyframeObjectNode(BinaryReader reader, long chunkEnd, List<Studio3dsNodeTransform> nodeTransforms)
    {
        string nodeName = string.Empty;
        Vector3 position = Vector3.Zero;
        Quaternion rotation = Quaternion.Identity;
        Vector3 scale = Vector3.One;

        while (reader.BaseStream.Position + 6 <= chunkEnd)
        {
            long subChunkStart = reader.BaseStream.Position;
            ushort subChunkId = reader.ReadUInt16();
            uint subChunkLength = reader.ReadUInt32();
            if (subChunkLength < 6)
            {
                break;
            }

            long subChunkEnd = subChunkStart + subChunkLength;
            if (subChunkEnd > chunkEnd)
            {
                reader.BaseStream.Position = chunkEnd;
                break;
            }

            switch (subChunkId)
            {
                case ChunkKeyframeNodeHeader:
                    nodeName = ReadNullTerminatedString(reader, subChunkEnd);
                    break;
                case ChunkKeyframePositionTrack:
                    if (TryRead3dsPositionTrack(reader, subChunkEnd, out Vector3 trackedPosition))
                    {
                        position = trackedPosition;
                    }

                    break;
                case ChunkKeyframeRotationTrack:
                    if (TryRead3dsRotationTrack(reader, subChunkEnd, out Quaternion trackedRotation))
                    {
                        rotation = trackedRotation;
                    }

                    break;
                case ChunkKeyframeScaleTrack:
                    if (TryRead3dsScaleTrack(reader, subChunkEnd, out Vector3 trackedScale))
                    {
                        scale = trackedScale;
                    }

                    break;
                default:
                    reader.BaseStream.Position = subChunkEnd;
                    break;
            }

            reader.BaseStream.Position = subChunkEnd;
        }

        if (!string.IsNullOrWhiteSpace(nodeName))
        {
            nodeTransforms.Add(new Studio3dsNodeTransform(nodeName, position, rotation, scale));
        }
    }

    private static bool TryRead3dsPositionTrack(BinaryReader reader, long chunkEnd, out Vector3 position)
    {
        position = Vector3.Zero;
        if (!TryRead3dsTrackFirstKeyHeader(reader, chunkEnd, out ushort splineFlags))
        {
            return false;
        }

        Skip3dsTrackSplineParams(reader, chunkEnd, splineFlags);
        if (reader.BaseStream.Position + 12 > chunkEnd)
        {
            return false;
        }

        float x = reader.ReadSingle();
        float y = reader.ReadSingle();
        float z = reader.ReadSingle();
        // Match the same source->app axis mapping used for vertex positions.
        position = new Vector3(x, -z, y);
        return true;
    }

    private static bool TryRead3dsRotationTrack(BinaryReader reader, long chunkEnd, out Quaternion rotation)
    {
        rotation = Quaternion.Identity;
        if (!TryRead3dsTrackFirstKeyHeader(reader, chunkEnd, out ushort splineFlags))
        {
            return false;
        }

        Skip3dsTrackSplineParams(reader, chunkEnd, splineFlags);
        if (reader.BaseStream.Position + 16 > chunkEnd)
        {
            return false;
        }

        float angle = reader.ReadSingle();
        float axisX = reader.ReadSingle();
        float axisY = reader.ReadSingle();
        float axisZ = reader.ReadSingle();
        // Match the same source->app axis mapping used for vertex positions.
        Vector3 axis = new Vector3(axisX, -axisZ, axisY);
        if (axis.LengthSquared() <= 0.000001f || float.IsNaN(axis.X) || float.IsNaN(axis.Y) || float.IsNaN(axis.Z))
        {
            return true;
        }

        axis = Vector3.Normalize(axis);
        rotation = Quaternion.CreateFromAxisAngle(axis, angle);
        return true;
    }

    private static bool TryRead3dsScaleTrack(BinaryReader reader, long chunkEnd, out Vector3 scale)
    {
        scale = Vector3.One;
        if (!TryRead3dsTrackFirstKeyHeader(reader, chunkEnd, out ushort splineFlags))
        {
            return false;
        }

        Skip3dsTrackSplineParams(reader, chunkEnd, splineFlags);
        if (reader.BaseStream.Position + 12 > chunkEnd)
        {
            return false;
        }

        float scaleX = reader.ReadSingle();
        float scaleY = reader.ReadSingle();
        float scaleZ = reader.ReadSingle();
        // Keep scale aligned with the source->app axis mapping.
        scale = new Vector3(scaleX, scaleZ, scaleY);
        return true;
    }

    private static bool TryRead3dsTrackFirstKeyHeader(BinaryReader reader, long chunkEnd, out ushort splineFlags)
    {
        splineFlags = 0;
        // Track header: flags (u16), unknown1 (u32), unknown2 (u32), keyCount (u32).
        if (reader.BaseStream.Position + 14 > chunkEnd)
        {
            return false;
        }

        _ = reader.ReadUInt16();
        _ = reader.ReadUInt32();
        _ = reader.ReadUInt32();
        uint keyCount = reader.ReadUInt32();
        if (keyCount == 0 || reader.BaseStream.Position + 6 > chunkEnd)
        {
            return false;
        }

        // Key header: frame (u32), splineFlags (u16).
        _ = reader.ReadUInt32();
        splineFlags = reader.ReadUInt16();
        return true;
    }

    private static void Skip3dsTrackSplineParams(BinaryReader reader, long chunkEnd, ushort splineFlags)
    {
        ushort[] knownSplineFlags =
        [
            TrackKeyUseTension,
            TrackKeyUseContinuity,
            TrackKeyUseBias,
            TrackKeyUseEaseTo,
            TrackKeyUseEaseFrom
        ];
        foreach (ushort flag in knownSplineFlags)
        {
            if ((splineFlags & flag) == 0 || reader.BaseStream.Position + 4 > chunkEnd)
            {
                continue;
            }

            _ = reader.ReadSingle();
        }
    }

    private static string ReadNullTerminatedString(BinaryReader reader, long chunkEnd)
    {
        List<byte> bytes = new List<byte>();
        while (reader.BaseStream.Position < chunkEnd)
        {
            byte next = reader.ReadByte();
            if (next == 0)
            {
                break;
            }

            bytes.Add(next);
        }

        return bytes.Count == 0
            ? string.Empty
            : System.Text.Encoding.ASCII.GetString(bytes.ToArray());
    }

}
