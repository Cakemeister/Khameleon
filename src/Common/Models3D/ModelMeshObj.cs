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
using Khameleon.LibCore.IO;

namespace Khameleon.Common.Models3D;

public sealed class ModelMeshObj : ModelMesh
{
    private sealed class ObjMaterial
    {
        public required string Name
        {
            get; init;
        }
        public string TextureFile { get; set; } = string.Empty;
        public Vector3 DiffuseColor { get; set; } = Vector3.One;
        public float Opacity { get; set; } = 1.0f;
    }

    private readonly record struct ObjFaceVertex(int VertexIndex, int TextureCoordinateIndex);

    private ModelMeshObj(ModelMesh source)
        : base(source)
    {
    }

    internal static bool TryLoad(string fullPath, out ModelMesh mesh)
    {
        if (!TryLoadWavefrontObj(fullPath, out ModelMesh parsedMesh) || parsedMesh.IsEmpty)
        {
            mesh = ModelMesh.Empty;
            return false;
        }

        mesh = new ModelMeshObj(parsedMesh);
        return true;
    }
    private static bool TryLoadWavefrontObj(string fullPath, out ModelMesh mesh)
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> textureCoordinates = new List<Vector2>();
        List<ModelTriangle> triangles = new List<ModelTriangle>();
        List<ModelLine> lines = new List<ModelLine>();
        List<ObjMaterial> materials = new List<ObjMaterial>();
        Dictionary<string, int> materialIndexByName = new(StringComparer.OrdinalIgnoreCase);
        string modelDirectory = Path.GetDirectoryName(fullPath) ?? Directory.GetCurrentDirectory();
        int currentMaterialIndex = -1;

        foreach (string rawLine in File.ReadLines(fullPath))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            if (line.StartsWith("v ", StringComparison.Ordinal))
            {
                string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (parts.Length >= 4 &&
                    float.TryParse(parts[1], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out float x) &&
                    float.TryParse(parts[2], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out float y) &&
                    float.TryParse(parts[3], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out float z))
                {
                    // OBJ files exported from the cabinet sources use the same Z-up
                    // coordinate system as their 3DS counterparts. Rotate that source
                    // space into the renderer's Y-up space without reflecting winding.
                    vertices.Add(new Vector3(x, -z, y));
                }

                continue;
            }

            if (line.StartsWith("vt ", StringComparison.Ordinal))
            {
                string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (parts.Length >= 3 &&
                    float.TryParse(parts[1], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out float u) &&
                    float.TryParse(parts[2], NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out float v))
                {
                    textureCoordinates.Add(new Vector2(u, 1.0f - v));
                }

                continue;
            }

            if (line.StartsWith("mtllib ", StringComparison.Ordinal))
            {
                foreach (string libraryToken in SplitArguments(line[7..]))
                {
                    string materialLibraryPath = ResolveRelativePath(modelDirectory, libraryToken);
                    LoadMaterialLibrary(
                        materialLibraryPath,
                        modelDirectory,
                        materials,
                        materialIndexByName);
                }

                continue;
            }

            if (line.StartsWith("usemtl ", StringComparison.Ordinal))
            {
                string materialName = line[7..].Trim();
                currentMaterialIndex = GetOrAddMaterial(materialName, materials, materialIndexByName);
                continue;
            }

            if (line.StartsWith("l ", StringComparison.Ordinal))
            {
                // A polyline element: `l v1 v2 v3 ...` is the segments v1-v2, v2-v3, ... Each token may carry
                // a texture index (`v/vt`), which a wireframe edge does not use.
                string[] partsLine = line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                int previousVertexIndex = -1;
                for (int index = 1; index < partsLine.Length; index++)
                {
                    if (!TryResolveObjIndex(partsLine[index].Split('/')[0], vertices.Count, out int vertexIndex))
                    {
                        previousVertexIndex = -1;
                        continue;
                    }

                    if (previousVertexIndex >= 0)
                    {
                        lines.Add(new ModelLine(previousVertexIndex, vertexIndex));
                    }

                    previousVertexIndex = vertexIndex;
                }

                continue;
            }

            if (!line.StartsWith("f ", StringComparison.Ordinal))
            {
                continue;
            }

            string[] partsFace = line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (partsFace.Length < 4)
            {
                continue;
            }

            List<ObjFaceVertex> faceVertices = new List<ObjFaceVertex>(partsFace.Length - 1);
            bool validFace = true;
            for (int index = 1; index < partsFace.Length; index++)
            {
                if (!TryParseObjFaceVertex(
                    partsFace[index],
                    vertices.Count,
                    textureCoordinates.Count,
                    out ObjFaceVertex faceVertex))
                {
                    validFace = false;
                    break;
                }

                faceVertices.Add(faceVertex);
            }

            if (!validFace || faceVertices.Count < 3)
            {
                continue;
            }

            for (int index = 1; index < faceVertices.Count - 1; index++)
            {
                ObjFaceVertex a = faceVertices[0];
                ObjFaceVertex b = faceVertices[index];
                ObjFaceVertex c = faceVertices[index + 1];
                triangles.Add(new ModelTriangle(
                    a.VertexIndex,
                    b.VertexIndex,
                    c.VertexIndex,
                    a.TextureCoordinateIndex,
                    b.TextureCoordinateIndex,
                    c.TextureCoordinateIndex,
                    currentMaterialIndex));
            }
        }

        mesh = CreateNormalizedMesh(
            vertices,
            triangles,
            textureCoordinates,
            materials.Select(static material => material.Name).ToList(),
            materials.Select(static material => material.TextureFile).ToList(),
            materials.Select(static material => material.DiffuseColor).ToList(),
            materials.Select(static material => material.Opacity).ToList(),
            lines);
        return !mesh.IsEmpty;
    }

    private static bool TryParseObjFaceVertex(
        string token,
        int vertexCount,
        int textureCoordinateCount,
        out ObjFaceVertex faceVertex)
    {
        faceVertex = default;
        string[] indices = token.Split('/');
        if (indices.Length == 0 || !TryResolveObjIndex(indices[0], vertexCount, out int vertexIndex))
        {
            return false;
        }

        int textureCoordinateIndex = -1;
        if (indices.Length >= 2 &&
            indices[1].Length > 0 &&
            !TryResolveObjIndex(indices[1], textureCoordinateCount, out textureCoordinateIndex))
        {
            return false;
        }

        faceVertex = new ObjFaceVertex(vertexIndex, textureCoordinateIndex);
        return true;
    }

    private static bool TryResolveObjIndex(string token, int itemCount, out int resolvedIndex)
    {
        resolvedIndex = -1;
        if (!int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out int rawIndex))
        {
            return false;
        }

        resolvedIndex = rawIndex > 0
            ? rawIndex - 1
            : rawIndex < 0
                ? itemCount + rawIndex
                : -1;
        return resolvedIndex >= 0 && resolvedIndex < itemCount;
    }

    private static void LoadMaterialLibrary(
        string materialLibraryPath,
        string modelDirectory,
        List<ObjMaterial> materials,
        Dictionary<string, int> materialIndexByName)
    {
        if (!CaseInsensitivePath.TryResolveFile(materialLibraryPath, out materialLibraryPath))
        {
            return;
        }

        int currentMaterialIndex = -1;
        string materialDirectory = Path.GetDirectoryName(materialLibraryPath) ?? modelDirectory;
        foreach (string rawLine in File.ReadLines(materialLibraryPath))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            if (line.StartsWith("newmtl ", StringComparison.Ordinal))
            {
                currentMaterialIndex = GetOrAddMaterial(line[7..].Trim(), materials, materialIndexByName);
                continue;
            }

            if (currentMaterialIndex < 0 || currentMaterialIndex >= materials.Count)
            {
                continue;
            }

            ObjMaterial material = materials[currentMaterialIndex];
            if (line.StartsWith("Kd ", StringComparison.Ordinal))
            {
                string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (parts.Length >= 4 &&
                    TryParseFloat(parts[1], out float red) &&
                    TryParseFloat(parts[2], out float green) &&
                    TryParseFloat(parts[3], out float blue))
                {
                    material.DiffuseColor = new Vector3(
                        Math.Clamp(red, 0.0f, 1.0f),
                        Math.Clamp(green, 0.0f, 1.0f),
                        Math.Clamp(blue, 0.0f, 1.0f));
                }

                continue;
            }

            if (line.StartsWith("d ", StringComparison.Ordinal) && TryParseFloat(line[2..], out float opacity))
            {
                material.Opacity = Math.Clamp(opacity, 0.0f, 1.0f);
                continue;
            }

            if (line.StartsWith("Tr ", StringComparison.Ordinal) && TryParseFloat(line[3..], out float transparency))
            {
                material.Opacity = 1.0f - Math.Clamp(transparency, 0.0f, 1.0f);
                continue;
            }

            if (line.StartsWith("map_Kd ", StringComparison.Ordinal))
            {
                string textureToken = ParseTextureMapToken(line[7..]);
                if (!string.IsNullOrWhiteSpace(textureToken))
                {
                    string texturePath = CaseInsensitivePath.ResolveFileOrOriginal(ResolveRelativePath(materialDirectory, textureToken));
                    material.TextureFile = Path.GetRelativePath(modelDirectory, texturePath);
                }
            }
        }
    }

    private static int GetOrAddMaterial(
        string materialName,
        List<ObjMaterial> materials,
        Dictionary<string, int> materialIndexByName)
    {
        if (string.IsNullOrWhiteSpace(materialName))
        {
            return -1;
        }

        if (materialIndexByName.TryGetValue(materialName, out int existingIndex))
        {
            return existingIndex;
        }

        int materialIndex = materials.Count;
        materialIndexByName[materialName] = materialIndex;
        materials.Add(new ObjMaterial { Name = materialName });
        return materialIndex;
    }

    private static string ResolveRelativePath(string baseDirectory, string token)
    {
        string normalizedToken = token.Trim().Trim('"')
            .Replace('\\', Path.DirectorySeparatorChar)
            .Replace('/', Path.DirectorySeparatorChar);
        return Path.GetFullPath(Path.Combine(baseDirectory, normalizedToken));
    }

    private static string ParseTextureMapToken(string value)
    {
        List<string> tokens = SplitArguments(value);
        int index = 0;
        while (index < tokens.Count && tokens[index].StartsWith("-", StringComparison.Ordinal))
        {
            string option = tokens[index++].ToLowerInvariant();
            int argumentCount = option switch
            {
                "-mm" => 2,
                "-o" or "-s" or "-t" => CountVectorOptionArguments(tokens, index),
                _ => 1
            };
            index = Math.Min(tokens.Count, index + argumentCount);
        }

        return index < tokens.Count ? string.Join(' ', tokens.Skip(index)) : string.Empty;
    }

    private static int CountVectorOptionArguments(List<string> tokens, int startIndex)
    {
        int count = 0;
        while (count < 3 && startIndex + count < tokens.Count && TryParseFloat(tokens[startIndex + count], out _))
        {
            count++;
        }

        return count;
    }

    private static List<string> SplitArguments(string value)
    {
        List<string> tokens = new List<string>();
        int index = 0;
        while (index < value.Length)
        {
            while (index < value.Length && char.IsWhiteSpace(value[index]))
            {
                index++;
            }

            if (index >= value.Length)
            {
                break;
            }

            char quote = value[index] is '"' or '\'' ? value[index++] : '\0';
            int start = index;
            if (quote != '\0')
            {
                while (index < value.Length && value[index] != quote)
                {
                    index++;
                }
            }
            else
            {
                while (index < value.Length && !char.IsWhiteSpace(value[index]))
                {
                    index++;
                }
            }

            if (index > start)
            {
                tokens.Add(value[start..index]);
            }

            if (quote != '\0' && index < value.Length && value[index] == quote)
            {
                index++;
            }
        }

        return tokens;
    }

    private static bool TryParseFloat(string token, out float value)
        => float.TryParse(
            token.Trim(),
            NumberStyles.Float | NumberStyles.AllowThousands,
            CultureInfo.InvariantCulture,
            out value);
}
