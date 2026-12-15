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
using System.Threading.Tasks;
using Khameleon.LibCore.IO;

namespace Khameleon.Common.Models3D;

public readonly record struct ModelTriangle(
    int A,
    int B,
    int C,
    int UVA = -1,
    int UVB = -1,
    int UVC = -1,
    int MaterialIndex = -1);

// A wireframe edge between two vertices -- an OBJ `l` element. A mesh may consist of lines alone (the
// frontend's default fallback model is a line-only wireframe).
public readonly record struct ModelLine(int A, int B);

public class ModelMesh
{
    public static readonly ModelMesh Empty = new(
        Array.Empty<Vector3>(),
        Array.Empty<ModelTriangle>(),
        Array.Empty<Vector2>(),
        Array.Empty<string>(),
        Array.Empty<string>(),
        Array.Empty<Vector3>(),
        Array.Empty<float>());

    public ModelMesh(
        Vector3[] vertices,
        ModelTriangle[] triangles,
        Vector2[] textureCoordinates,
        string[] materialNames,
        string[] materialTextureFiles,
        Vector3[] materialColors,
        float[] materialOpacities,
        ModelLine[]? lines = null)
    {
        Vertices = vertices;
        Triangles = triangles;
        TextureCoordinates = textureCoordinates;
        MaterialNames = materialNames;
        MaterialTextureFiles = materialTextureFiles;
        MaterialColors = materialColors;
        MaterialOpacities = materialOpacities;
        Lines = lines ?? Array.Empty<ModelLine>();
    }

    public Vector3[] Vertices { get; }

    public ModelTriangle[] Triangles { get; }

    public Vector2[] TextureCoordinates { get; }

    public string[] MaterialNames { get; }

    public string[] MaterialTextureFiles { get; }

    public Vector3[] MaterialColors { get; }

    public float[] MaterialOpacities { get; }

    public ModelLine[] Lines { get; }

    public bool IsEmpty => Vertices.Length == 0 || (Triangles.Length == 0 && Lines.Length == 0);

    protected ModelMesh(ModelMesh source)
        : this(
            source.Vertices,
            source.Triangles,
            source.TextureCoordinates,
            source.MaterialNames,
            source.MaterialTextureFiles,
            source.MaterialColors,
            source.MaterialOpacities,
            source.Lines)
    {
    }

    protected static ModelMesh CreateNormalizedMesh(
        List<Vector3> vertices,
        List<ModelTriangle> triangles,
        List<Vector2>? textureCoordinates = null,
        List<string>? materialNames = null,
        List<string>? materialTextureFiles = null,
        List<Vector3>? materialColors = null,
        List<float>? materialOpacities = null,
        List<ModelLine>? lines = null)
    {
        lines ??= new List<ModelLine>();
        if (vertices.Count == 0 || (triangles.Count == 0 && lines.Count == 0))
        {
            return ModelMesh.Empty;
        }

        textureCoordinates ??= new List<Vector2>();
        materialNames ??= new List<string>();
        materialTextureFiles ??= new List<string>();
        materialColors ??= new List<Vector3>();
        materialOpacities ??= new List<float>();
        List<ModelTriangle> validTriangles = new List<ModelTriangle>(triangles.Count);
        foreach (ModelTriangle triangle in triangles)
        {
            if (triangle.A < 0 || triangle.A >= vertices.Count ||
                triangle.B < 0 || triangle.B >= vertices.Count ||
                triangle.C < 0 || triangle.C >= vertices.Count)
            {
                continue;
            }

            // Normalize UV indices: if any UV index is out of range, set it to -1
            int uva = (triangle.UVA >= 0 && triangle.UVA < textureCoordinates.Count) ? triangle.UVA : -1;
            int uvb = (triangle.UVB >= 0 && triangle.UVB < textureCoordinates.Count) ? triangle.UVB : -1;
            int uvc = (triangle.UVC >= 0 && triangle.UVC < textureCoordinates.Count) ? triangle.UVC : -1;

            // Normalize material index: if it's not a valid material, use -1 (no material)
            int mat = (triangle.MaterialIndex >= 0 &&
                       triangle.MaterialIndex < materialTextureFiles.Count &&
                       triangle.MaterialIndex < materialNames.Count &&
                       triangle.MaterialIndex < materialColors.Count &&
                       triangle.MaterialIndex < materialOpacities.Count)
                ? triangle.MaterialIndex
                : -1;

            ModelTriangle normalized = new(triangle.A, triangle.B, triangle.C, uva, uvb, uvc, mat);
            validTriangles.Add(normalized);
        }

        List<ModelLine> validLines = new List<ModelLine>(lines.Count);
        foreach (ModelLine line in lines)
        {
            if (line.A >= 0 && line.A < vertices.Count &&
                line.B >= 0 && line.B < vertices.Count &&
                line.A != line.B)
            {
                validLines.Add(line);
            }
        }

        if (validTriangles.Count == 0 && validLines.Count == 0)
        {
            return ModelMesh.Empty;
        }

        HashSet<int> referencedVertexIndices = new HashSet<int>();
        foreach (ModelTriangle triangle in validTriangles)
        {
            referencedVertexIndices.Add(triangle.A);
            referencedVertexIndices.Add(triangle.B);
            referencedVertexIndices.Add(triangle.C);
        }

        foreach (ModelLine line in validLines)
        {
            referencedVertexIndices.Add(line.A);
            referencedVertexIndices.Add(line.B);
        }

        if (referencedVertexIndices.Count == 0)
        {
            return ModelMesh.Empty;
        }

        int firstReferencedIndex = referencedVertexIndices.First();
        Vector3 min = vertices[firstReferencedIndex];
        Vector3 max = vertices[firstReferencedIndex];
        foreach (int vertexIndex in referencedVertexIndices)
        {
            Vector3 vertex = vertices[vertexIndex];
            min = Vector3.Min(min, vertex);
            max = Vector3.Max(max, vertex);
        }

        Vector3 center = (min + max) * 0.5f;
        float extentX = max.X - min.X;
        float extentY = max.Y - min.Y;
        float extentZ = max.Z - min.Z;
        float longestAxis = Math.Max(extentX, Math.Max(extentY, extentZ));
        if (longestAxis <= 0.0001f)
        {
            longestAxis = 1.0f;
        }

        Vector3[] normalizedVertices = new Vector3[vertices.Count];
        for (int index = 0; index < vertices.Count; index++)
        {
            normalizedVertices[index] = (vertices[index] - center) / longestAxis;
        }

        return new ModelMesh(
            normalizedVertices,
            validTriangles.ToArray(),
            textureCoordinates.ToArray(),
            materialNames.ToArray(),
            materialTextureFiles.ToArray(),
            materialColors.ToArray(),
            materialOpacities.ToArray(),
            validLines.ToArray());
    }
}

public enum ModelMeshLoadState
{
    Loaded,
    Pending,
    Failed
}

// Decodes model files and caches the result per file (keyed by path, size and write time). TryLoad decodes on the
// calling thread; TryGetOrStartLoad and LoadAsync decode on a thread-pool thread, so a frame never waits for a
// file to be read and decoded. Both share one cache, and a file is decoded once even when both ask for it.
public static class ModelMeshLoader
{
    private sealed class CacheEntry
    {
        public DateTime LastWriteUtc
        {
            get; init;
        }
        public long Length
        {
            get; init;
        }
        public bool Success
        {
            get; init;
        }
        public ModelMesh Mesh { get; init; } = ModelMesh.Empty;
    }

    private static readonly object CacheSync = new();
    private static readonly Dictionary<string, CacheEntry> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Task<bool>> PendingLoads = new(StringComparer.OrdinalIgnoreCase);

    public static bool TryLoad(string modelPath, out ModelMesh mesh)
    {
        mesh = ModelMesh.Empty;
        if (!TryResolveFile(modelPath, out string fullPath, out DateTime lastWriteUtc, out long length))
        {
            return false;
        }

        Task<bool>? pending;
        lock (CacheSync)
        {
            if (TryGetCached(fullPath, lastWriteUtc, length, out mesh, out bool cachedSuccess))
            {
                return cachedSuccess;
            }

            PendingLoads.TryGetValue(fullPath, out pending);
        }

        if (pending is not null)
        {
            // A background decode of this file is already running: wait for it rather than decode it twice.
            pending.Wait();
            lock (CacheSync)
            {
                if (TryGetCached(fullPath, lastWriteUtc, length, out mesh, out bool cachedSuccess))
                {
                    return cachedSuccess;
                }
            }
        }

        bool success = TryLoadUncached(fullPath, out ModelMesh parsedMesh);
        Store(fullPath, lastWriteUtc, length, success, parsedMesh);
        mesh = parsedMesh;
        return success && !mesh.IsEmpty;
    }

    // Returns the decoded mesh when it is cached (Loaded), or Failed when the file is missing or could not be
    // decoded. Otherwise starts decoding it on a thread-pool thread, if that is not already running, and returns
    // Pending: ask again on a later frame.
    public static ModelMeshLoadState TryGetOrStartLoad(string modelPath, out ModelMesh mesh)
    {
        mesh = ModelMesh.Empty;
        if (!TryResolveFile(modelPath, out string fullPath, out DateTime lastWriteUtc, out long length))
        {
            return ModelMeshLoadState.Failed;
        }

        lock (CacheSync)
        {
            if (TryGetCached(fullPath, lastWriteUtc, length, out mesh, out bool cachedSuccess))
            {
                return cachedSuccess ? ModelMeshLoadState.Loaded : ModelMeshLoadState.Failed;
            }

            StartLoadLocked(fullPath, lastWriteUtc, length);
        }

        return ModelMeshLoadState.Pending;
    }

    // Decodes a file on a thread-pool thread (or returns the cached result); the task's result says whether it
    // produced a usable mesh. Used to decode models before they are shown.
    public static Task<bool> LoadAsync(string modelPath)
    {
        if (!TryResolveFile(modelPath, out string fullPath, out DateTime lastWriteUtc, out long length))
        {
            return Task.FromResult(false);
        }

        lock (CacheSync)
        {
            if (TryGetCached(fullPath, lastWriteUtc, length, out _, out bool cachedSuccess))
            {
                return Task.FromResult(cachedSuccess);
            }

            return StartLoadLocked(fullPath, lastWriteUtc, length);
        }
    }

    private static Task<bool> StartLoadLocked(string fullPath, DateTime lastWriteUtc, long length)
    {
        if (PendingLoads.TryGetValue(fullPath, out Task<bool>? pending))
        {
            return pending;
        }

        Task<bool> task = Task.Run(() =>
        {
            bool success = false;
            ModelMesh parsedMesh = ModelMesh.Empty;
            try
            {
                success = TryLoadUncached(fullPath, out parsedMesh);
            }
            finally
            {
                Store(fullPath, lastWriteUtc, length, success, parsedMesh);
                lock (CacheSync)
                {
                    PendingLoads.Remove(fullPath);
                }
            }

            return success;
        });
        PendingLoads[fullPath] = task;
        return task;
    }

    private static bool TryResolveFile(string modelPath, out string fullPath, out DateTime lastWriteUtc, out long length)
    {
        fullPath = string.Empty;
        lastWriteUtc = default;
        length = 0;
        if (string.IsNullOrWhiteSpace(modelPath))
        {
            return false;
        }

        try
        {
            fullPath = Path.GetFullPath(modelPath);
            if (!CaseInsensitivePath.TryResolveFile(fullPath, out fullPath))
            {
                return false;
            }

            FileInfo fileInfo = new FileInfo(fullPath);
            lastWriteUtc = fileInfo.LastWriteTimeUtc;
            length = fileInfo.Length;
            return true;
        }
        catch
        {
            return false;
        }
    }

    // Call with CacheSync held.
    private static bool TryGetCached(string fullPath, DateTime lastWriteUtc, long length, out ModelMesh mesh, out bool success)
    {
        if (Cache.TryGetValue(fullPath, out CacheEntry? cached) &&
            cached.Length == length &&
            cached.LastWriteUtc == lastWriteUtc)
        {
            mesh = cached.Mesh;
            success = cached.Success && !mesh.IsEmpty;
            return true;
        }

        mesh = ModelMesh.Empty;
        success = false;
        return false;
    }

    private static void Store(string fullPath, DateTime lastWriteUtc, long length, bool success, ModelMesh mesh)
    {
        lock (CacheSync)
        {
            Cache[fullPath] = new CacheEntry
            {
                LastWriteUtc = lastWriteUtc,
                Length = length,
                Success = success,
                Mesh = mesh
            };
        }
    }

    private static bool TryLoadUncached(string fullPath, out ModelMesh mesh)
    {
        mesh = ModelMesh.Empty;
        try
        {
            string extension = Path.GetExtension(fullPath).ToLowerInvariant();
            bool loaded = extension switch
            {
                ".obj" => ModelMeshObj.TryLoad(fullPath, out mesh),
                ".3ds" => ModelMesh3DS.TryLoad(fullPath, out mesh),
                ".w3d" => ModelMeshW3D.TryLoad(fullPath, out mesh),
                _ => false
            };

            if (!loaded)
            {
                mesh = ModelMesh.Empty;
            }

            return loaded && !mesh.IsEmpty;
        }
        catch
        {
            mesh = ModelMesh.Empty;
            return false;
        }
    }
}
