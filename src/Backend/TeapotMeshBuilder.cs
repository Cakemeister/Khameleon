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

using System.Collections.Concurrent;
using System.Numerics;
using Khameleon.LibCore.Primitives;

namespace Khameleon.Backend;

internal static class TeapotMeshBuilder
{
    private static readonly Vector3 TeapotLightDirection = Vector3.Normalize(new Vector3(-0.25f, -0.35f, 1.0f));

    // The teapot's Bezier patches never change -- only a particle's rotation, size, and position do -- so
    // each grid resolution is tessellated once and every later call only rotates and projects the cached
    // points. Re-evaluating all 32 patches per call cost ~3,900 patch evaluations (each allocating two
    // basis arrays) per teapot per frame, which made the shapes skin's juggled teapots the dominant CPU cost.
    private static readonly ConcurrentDictionary<int, Vector3[][]> TessellationCache = new();

    private readonly record struct TeapotSample(Vector3 Rotated, KHPoint Projected, float Depth);

    private readonly record struct TeapotRotation(double CosX, double SinX, double CosY, double SinY, double CosZ, double SinZ);

    internal readonly record struct TeapotRenderedTriangle(KHPoint A, KHPoint B, KHPoint C, float AverageDepth, float LightAmount);

    internal static bool TryBuildProjectedTeapotMesh(
        KHRect bounds,
        int grid,
        float cameraDistance,
        float fillRatio,
        out List<TeapotRenderedTriangle> triangles,
        out List<(KHPoint A, KHPoint B)> wireSegments,
        float angleXDegrees = 0.0f,
        float angleYDegrees = 0.0f,
        float angleZDegrees = 0.0f,
        bool includeWireSegments = true,
        bool includeTriangles = true)
    {
        triangles = [];
        wireSegments = [];
        if (grid < 1 || bounds.Width <= 1 || bounds.Height <= 1)
        {
            return false;
        }

        Vector3[][] patches = GetTessellation(grid);
        TeapotRotation rotation = CreateRotation(angleXDegrees, angleYDegrees, angleZDegrees);
        List<TeapotSample[]> patchSamples = new(patches.Length);
        float minX = float.PositiveInfinity;
        float minY = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float maxY = float.NegativeInfinity;
        foreach (Vector3[] patch in patches)
        {
            TryAddTeapotPatchSamples(patch, cameraDistance, rotation, patchSamples, ref minX, ref minY, ref maxX, ref maxY);
        }

        if (patchSamples.Count == 0 ||
            !float.IsFinite(minX) ||
            !float.IsFinite(minY) ||
            !float.IsFinite(maxX) ||
            !float.IsFinite(maxY))
        {
            return false;
        }

        float meshWidth = Math.Max(0.001f, maxX - minX);
        float meshHeight = Math.Max(0.001f, maxY - minY);
        float scaleX = (bounds.Width * fillRatio) / meshWidth;
        float scaleY = (bounds.Height * fillRatio) / meshHeight;
        float scale = Math.Max(0.001f, Math.Min(scaleX, scaleY));
        float drawWidth = meshWidth * scale;
        float drawHeight = meshHeight * scale;
        float offsetX = bounds.X + ((bounds.Width - drawWidth) / 2.0f) - (minX * scale);
        float offsetY = bounds.Y + ((bounds.Height - drawHeight) / 2.0f) - (minY * scale);

        int side = grid + 1;
        if (includeTriangles)
        {
            triangles.Capacity = patchSamples.Count * grid * grid * 2;
        }

        if (includeWireSegments)
        {
            wireSegments.Capacity = patchSamples.Count * side * grid * 2;
        }

        KHPoint[] screenPoints = new KHPoint[side * side];
        foreach (TeapotSample[] samples in patchSamples)
        {
            for (int index = 0; index < samples.Length; index++)
            {
                TeapotSample sample = samples[index];
                screenPoints[index] = new KHPoint(
                    (sample.Projected.X * scale) + offsetX,
                    (sample.Projected.Y * scale) + offsetY);
            }

            if (includeWireSegments)
            {
                for (int uIndex = 0; uIndex <= grid; uIndex++)
                {
                    for (int vIndex = 0; vIndex < grid; vIndex++)
                    {
                        wireSegments.Add((screenPoints[(uIndex * side) + vIndex], screenPoints[(uIndex * side) + vIndex + 1]));
                    }
                }

                for (int vIndex = 0; vIndex <= grid; vIndex++)
                {
                    for (int uIndex = 0; uIndex < grid; uIndex++)
                    {
                        wireSegments.Add((screenPoints[(uIndex * side) + vIndex], screenPoints[((uIndex + 1) * side) + vIndex]));
                    }
                }
            }

            if (!includeTriangles)
            {
                continue;
            }

            for (int uIndex = 0; uIndex < grid; uIndex++)
            {
                for (int vIndex = 0; vIndex < grid; vIndex++)
                {
                    int index00 = (uIndex * side) + vIndex;
                    int index10 = ((uIndex + 1) * side) + vIndex;
                    int index01 = index00 + 1;
                    int index11 = index10 + 1;
                    TeapotSample sample00 = samples[index00];
                    TeapotSample sample10 = samples[index10];
                    TeapotSample sample01 = samples[index01];
                    TeapotSample sample11 = samples[index11];

                    AddTeapotTriangle(
                        triangles,
                        screenPoints[index00],
                        screenPoints[index10],
                        screenPoints[index11],
                        sample00.Rotated,
                        sample10.Rotated,
                        sample11.Rotated,
                        sample00.Depth,
                        sample10.Depth,
                        sample11.Depth);
                    AddTeapotTriangle(
                        triangles,
                        screenPoints[index00],
                        screenPoints[index11],
                        screenPoints[index01],
                        sample00.Rotated,
                        sample11.Rotated,
                        sample01.Rotated,
                        sample00.Depth,
                        sample11.Depth,
                        sample01.Depth);
                }
            }
        }

        return (!includeTriangles || triangles.Count > 0) && (!includeWireSegments || wireSegments.Count > 0);
    }

    private static Vector3[][] GetTessellation(int grid)
        => TessellationCache.GetOrAdd(grid, BuildTessellation);

    // Patch order matches the original per-call build: each patch, its Y mirror, then (for the body, lid,
    // and rim patches) the two X-mirrored copies. Points are stored already swapped into the teapot's
    // upright (X, Z, -Y) frame, so a call only has to rotate and project them.
    private static Vector3[][] BuildTessellation(int grid)
    {
        List<Vector3[]> patches = [];
        for (int patchIndex = 0; patchIndex < LegacyTeapotPatchData.Length; patchIndex++)
        {
            int[] patchData = LegacyTeapotPatchData[patchIndex];
            patches.Add(TessellatePatch(BuildTeapotPatch(patchData, reverseColumns: false, mirrorX: false, mirrorY: false), grid));
            patches.Add(TessellatePatch(BuildTeapotPatch(patchData, reverseColumns: true, mirrorX: false, mirrorY: true), grid));
            if (patchIndex < 6)
            {
                patches.Add(TessellatePatch(BuildTeapotPatch(patchData, reverseColumns: true, mirrorX: true, mirrorY: false), grid));
                patches.Add(TessellatePatch(BuildTeapotPatch(patchData, reverseColumns: false, mirrorX: true, mirrorY: true), grid));
            }
        }

        WeldCoincidentPoints(patches);
        return patches.ToArray();
    }

    // Neighbouring patches sample the same boundary curve, but a mirrored copy evaluates it with its
    // columns reversed (and at v = 1 - k/grid rather than k/grid), so the two sides of a seam land a few
    // ULPs apart. Rasterized as real triangles those near-misses leave single-pixel pinholes of
    // background along every seam; snapping every point to the first one seen at (effectively) the same
    // position makes the seams share bit-identical vertices, so the mesh is watertight.
    private static void WeldCoincidentPoints(List<Vector3[]> patches)
    {
        const float weldQuantum = 1.0f / 65536.0f;
        Dictionary<(int X, int Y, int Z), Vector3> canonicalPoints = new();
        foreach (Vector3[] points in patches)
        {
            for (int index = 0; index < points.Length; index++)
            {
                Vector3 point = points[index];
                (int X, int Y, int Z) key = (
                    (int)MathF.Round(point.X / weldQuantum),
                    (int)MathF.Round(point.Y / weldQuantum),
                    (int)MathF.Round(point.Z / weldQuantum));
                if (TryFindCanonicalPoint(canonicalPoints, key, point, weldQuantum, out Vector3 canonical))
                {
                    points[index] = canonical;
                }
                else
                {
                    canonicalPoints[key] = point;
                }
            }
        }
    }

    // Two points a rounding error apart can still straddle a quantum boundary, so the neighbouring cells
    // are searched as well, not only the point's own cell.
    private static bool TryFindCanonicalPoint(
        Dictionary<(int X, int Y, int Z), Vector3> canonicalPoints,
        (int X, int Y, int Z) key,
        Vector3 point,
        float weldQuantum,
        out Vector3 canonical)
    {
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (canonicalPoints.TryGetValue((key.X + dx, key.Y + dy, key.Z + dz), out canonical) &&
                        Vector3.DistanceSquared(canonical, point) <= weldQuantum * weldQuantum)
                    {
                        return true;
                    }
                }
            }
        }

        canonical = default;
        return false;
    }

    private static Vector3[] TessellatePatch(Vector3[,] patch, int grid)
    {
        int side = grid + 1;
        Vector3[] points = new Vector3[side * side];
        for (int uIndex = 0; uIndex <= grid; uIndex++)
        {
            float u = uIndex / (float)grid;
            for (int vIndex = 0; vIndex <= grid; vIndex++)
            {
                float v = vIndex / (float)grid;
                Vector3 point = EvaluateTeapotPatch(patch, u, v);
                points[(uIndex * side) + vIndex] = new Vector3(point.X, point.Z, -point.Y);
            }
        }

        return points;
    }

    private static void TryAddTeapotPatchSamples(
        Vector3[] patch,
        float cameraDistance,
        TeapotRotation rotation,
        List<TeapotSample[]> patchSamples,
        ref float minX,
        ref float minY,
        ref float maxX,
        ref float maxY)
    {
        TeapotSample[] samples = new TeapotSample[patch.Length];
        float localMinX = float.PositiveInfinity;
        float localMinY = float.PositiveInfinity;
        float localMaxX = float.NegativeInfinity;
        float localMaxY = float.NegativeInfinity;
        for (int index = 0; index < patch.Length; index++)
        {
            if (!TryProjectTeapotPoint(patch[index], cameraDistance, rotation, out TeapotSample projected))
            {
                return;
            }

            samples[index] = projected;
            localMinX = Math.Min(localMinX, projected.Projected.X);
            localMinY = Math.Min(localMinY, projected.Projected.Y);
            localMaxX = Math.Max(localMaxX, projected.Projected.X);
            localMaxY = Math.Max(localMaxY, projected.Projected.Y);
        }

        patchSamples.Add(samples);
        minX = Math.Min(minX, localMinX);
        minY = Math.Min(minY, localMinY);
        maxX = Math.Max(maxX, localMaxX);
        maxY = Math.Max(maxY, localMaxY);
    }

    private static void AddTeapotTriangle(
        List<TeapotRenderedTriangle> triangles,
        KHPoint a,
        KHPoint b,
        KHPoint c,
        Vector3 worldA,
        Vector3 worldB,
        Vector3 worldC,
        float depthA,
        float depthB,
        float depthC)
    {
        Vector3 normal = Vector3.Cross(worldB - worldA, worldC - worldA);
        float lightAmount = 0.35f;
        if (normal.LengthSquared() > 0.0001f)
        {
            normal = Vector3.Normalize(normal);
            lightAmount = Math.Clamp(0.18f + (MathF.Abs(Vector3.Dot(normal, TeapotLightDirection)) * 0.82f), 0.18f, 1.0f);
        }

        float averageDepth = (depthA + depthB + depthC) / 3.0f;
        triangles.Add(new TeapotRenderedTriangle(a, b, c, averageDepth, lightAmount));
    }

    private static Vector3[,] BuildTeapotPatch(int[] patchData, bool reverseColumns, bool mirrorX, bool mirrorY)
    {
        Vector3[,] patch = new Vector3[4, 4];
        for (int row = 0; row < 4; row++)
        {
            for (int column = 0; column < 4; column++)
            {
                int sourceColumn = reverseColumns ? 3 - column : column;
                Vector3 point = LegacyTeapotControlPoints[patchData[(row * 4) + sourceColumn]];
                patch[row, column] = new Vector3(
                    mirrorX ? -point.X : point.X,
                    mirrorY ? -point.Y : point.Y,
                    point.Z);
            }
        }

        return patch;
    }

    private static Vector3 EvaluateTeapotPatch(Vector3[,] patch, float u, float v)
    {
        float[] basisU = GetBernsteinBasis(u);
        float[] basisV = GetBernsteinBasis(v);

        Vector3 result = Vector3.Zero;
        for (int row = 0; row < 4; row++)
        {
            for (int column = 0; column < 4; column++)
            {
                result += patch[row, column] * (basisU[row] * basisV[column]);
            }
        }

        return result;
    }

    private static float[] GetBernsteinBasis(float t)
    {
        float oneMinusT = 1.0f - t;
        float oneMinusTSquared = oneMinusT * oneMinusT;
        float tSquared = t * t;
        return
        [
            oneMinusTSquared * oneMinusT,
            3.0f * t * oneMinusTSquared,
            3.0f * tSquared * oneMinusT,
            tSquared * t
        ];
    }

    private static bool TryProjectTeapotPoint(
        Vector3 point,
        float cameraDistance,
        TeapotRotation rotation,
        out TeapotSample projected)
    {
        Vector3 rotated = RotateTeapotPoint(point, rotation);
        float depth = cameraDistance + rotated.Z;
        if (depth <= 0.01f)
        {
            projected = default;
            return false;
        }

        float perspective = cameraDistance / depth;
        projected = new TeapotSample(
            rotated,
            new KHPoint(rotated.X * perspective, -rotated.Y * perspective),
            depth);
        return true;
    }

    // Sines and cosines are taken once per teapot instead of six times per sampled point; the per-point
    // arithmetic is unchanged, so the rotated positions are identical to the old per-point evaluation.
    private static TeapotRotation CreateRotation(float angleXDegrees, float angleYDegrees, float angleZDegrees)
    {
        double angleX = DegreesToRadians(angleXDegrees);
        double angleY = DegreesToRadians(angleYDegrees);
        double angleZ = DegreesToRadians(angleZDegrees);
        return new TeapotRotation(
            Math.Cos(angleX),
            Math.Sin(angleX),
            Math.Cos(angleY),
            Math.Sin(angleY),
            Math.Cos(angleZ),
            Math.Sin(angleZ));
    }

    private static Vector3 RotateTeapotPoint(Vector3 point, TeapotRotation rotation)
    {
        float y = (float)((point.Y * rotation.CosX) - (point.Z * rotation.SinX));
        float z = (float)((point.Y * rotation.SinX) + (point.Z * rotation.CosX));
        float x = point.X;

        float rotatedX = (float)((x * rotation.CosY) + (z * rotation.SinY));
        z = (float)((-x * rotation.SinY) + (z * rotation.CosY));
        x = rotatedX;

        rotatedX = (float)((x * rotation.CosZ) - (y * rotation.SinZ));
        y = (float)((x * rotation.SinZ) + (y * rotation.CosZ));
        return new Vector3(rotatedX, y, z);
    }

    private static double DegreesToRadians(float degrees)
        => degrees * Math.PI / 180.0d;

    private static readonly int[][] LegacyTeapotPatchData =
        [
            [102, 103, 104, 105, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15],
            [12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27],
            [24, 25, 26, 27, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40],
            [96, 96, 96, 96, 97, 98, 99, 100, 101, 101, 101, 101, 0, 1, 2, 3],
            [0, 1, 2, 3, 106, 107, 108, 109, 110, 111, 112, 113, 114, 115, 116, 117],
            [118, 118, 118, 118, 124, 122, 119, 121, 123, 126, 125, 120, 40, 39, 38, 37],
            [41, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51, 52, 53, 54, 55, 56],
            [53, 54, 55, 56, 57, 58, 59, 60, 61, 62, 63, 64, 28, 65, 66, 67],
            [68, 69, 70, 71, 72, 73, 74, 75, 76, 77, 78, 79, 80, 81, 82, 83],
            [80, 81, 82, 83, 84, 85, 86, 87, 88, 89, 90, 91, 92, 93, 94, 95],
    ];

    private static readonly Vector3[] LegacyTeapotControlPoints =
        [
            new Vector3(0.2f, 0.0f, 2.7f),
            new Vector3(0.2f, -0.112f, 2.7f),
            new Vector3(0.112f, -0.2f, 2.7f),
            new Vector3(0.0f, -0.2f, 2.7f),
            new Vector3(1.3375f, 0.0f, 2.53125f),
            new Vector3(1.3375f, -0.749f, 2.53125f),
            new Vector3(0.749f, -1.3375f, 2.53125f),
            new Vector3(0.0f, -1.3375f, 2.53125f),
            new Vector3(1.4375f, 0.0f, 2.53125f),
            new Vector3(1.4375f, -0.805f, 2.53125f),
            new Vector3(0.805f, -1.4375f, 2.53125f),
            new Vector3(0.0f, -1.4375f, 2.53125f),
            new Vector3(1.5f, 0.0f, 2.4f),
            new Vector3(1.5f, -0.84f, 2.4f),
            new Vector3(0.84f, -1.5f, 2.4f),
            new Vector3(0.0f, -1.5f, 2.4f),
            new Vector3(1.75f, 0.0f, 1.875f),
            new Vector3(1.75f, -0.98f, 1.875f),
            new Vector3(0.98f, -1.75f, 1.875f),
            new Vector3(0.0f, -1.75f, 1.875f),
            new Vector3(2.0f, 0.0f, 1.35f),
            new Vector3(2.0f, -1.12f, 1.35f),
            new Vector3(1.12f, -2.0f, 1.35f),
            new Vector3(0.0f, -2.0f, 1.35f),
            new Vector3(2.0f, 0.0f, 0.9f),
            new Vector3(2.0f, -1.12f, 0.9f),
            new Vector3(1.12f, -2.0f, 0.9f),
            new Vector3(0.0f, -2.0f, 0.9f),
            new Vector3(-2.0f, 0.0f, 0.9f),
            new Vector3(2.0f, 0.0f, 0.45f),
            new Vector3(2.0f, -1.12f, 0.45f),
            new Vector3(1.12f, -2.0f, 0.45f),
            new Vector3(0.0f, -2.0f, 0.45f),
            new Vector3(1.5f, 0.0f, 0.225f),
            new Vector3(1.5f, -0.84f, 0.225f),
            new Vector3(0.84f, -1.5f, 0.225f),
            new Vector3(0.0f, -1.5f, 0.225f),
            new Vector3(1.5f, 0.0f, 0.15f),
            new Vector3(1.5f, -0.84f, 0.15f),
            new Vector3(0.84f, -1.5f, 0.15f),
            new Vector3(0.0f, -1.5f, 0.15f),
            new Vector3(-1.6f, 0.0f, 2.025f),
            new Vector3(-1.6f, -0.3f, 2.025f),
            new Vector3(-1.5f, -0.3f, 2.25f),
            new Vector3(-1.5f, 0.0f, 2.25f),
            new Vector3(-2.3f, 0.0f, 2.025f),
            new Vector3(-2.3f, -0.3f, 2.025f),
            new Vector3(-2.5f, -0.3f, 2.25f),
            new Vector3(-2.5f, 0.0f, 2.25f),
            new Vector3(-2.7f, 0.0f, 2.025f),
            new Vector3(-2.7f, -0.3f, 2.025f),
            new Vector3(-3.0f, -0.3f, 2.25f),
            new Vector3(-3.0f, 0.0f, 2.25f),
            new Vector3(-2.7f, 0.0f, 1.8f),
            new Vector3(-2.7f, -0.3f, 1.8f),
            new Vector3(-3.0f, -0.3f, 1.8f),
            new Vector3(-3.0f, 0.0f, 1.8f),
            new Vector3(-2.7f, 0.0f, 1.575f),
            new Vector3(-2.7f, -0.3f, 1.575f),
            new Vector3(-3.0f, -0.3f, 1.35f),
            new Vector3(-3.0f, 0.0f, 1.35f),
            new Vector3(-2.5f, 0.0f, 1.125f),
            new Vector3(-2.5f, -0.3f, 1.125f),
            new Vector3(-2.65f, -0.3f, 0.9375f),
            new Vector3(-2.65f, 0.0f, 0.9375f),
            new Vector3(-2.0f, -0.3f, 0.9f),
            new Vector3(-1.9f, -0.3f, 0.6f),
            new Vector3(-1.9f, 0.0f, 0.6f),
            new Vector3(1.7f, 0.0f, 1.425f),
            new Vector3(1.7f, -0.66f, 1.425f),
            new Vector3(1.7f, -0.66f, 0.6f),
            new Vector3(1.7f, 0.0f, 0.6f),
            new Vector3(2.6f, 0.0f, 1.425f),
            new Vector3(2.6f, -0.66f, 1.425f),
            new Vector3(3.1f, -0.66f, 0.825f),
            new Vector3(3.1f, 0.0f, 0.825f),
            new Vector3(2.3f, 0.0f, 2.1f),
            new Vector3(2.3f, -0.25f, 2.1f),
            new Vector3(2.4f, -0.25f, 2.025f),
            new Vector3(2.4f, 0.0f, 2.025f),
            new Vector3(2.7f, 0.0f, 2.4f),
            new Vector3(2.7f, -0.25f, 2.4f),
            new Vector3(3.3f, -0.25f, 2.4f),
            new Vector3(3.3f, 0.0f, 2.4f),
            new Vector3(2.8f, 0.0f, 2.475f),
            new Vector3(2.8f, -0.25f, 2.475f),
            new Vector3(3.525f, -0.25f, 2.49375f),
            new Vector3(3.525f, 0.0f, 2.49375f),
            new Vector3(2.9f, 0.0f, 2.475f),
            new Vector3(2.9f, -0.15f, 2.475f),
            new Vector3(3.45f, -0.15f, 2.5125f),
            new Vector3(3.45f, 0.0f, 2.5125f),
            new Vector3(2.8f, 0.0f, 2.4f),
            new Vector3(2.8f, -0.15f, 2.4f),
            new Vector3(3.2f, -0.15f, 2.4f),
            new Vector3(3.2f, 0.0f, 2.4f),
            new Vector3(0.0f, 0.0f, 3.15f),
            new Vector3(0.8f, 0.0f, 3.15f),
            new Vector3(0.8f, -0.45f, 3.15f),
            new Vector3(0.45f, -0.8f, 3.15f),
            new Vector3(0.0f, -0.8f, 3.15f),
            new Vector3(0.0f, 0.0f, 2.85f),
            new Vector3(1.4f, 0.0f, 2.4f),
            new Vector3(1.4f, -0.784f, 2.4f),
            new Vector3(0.784f, -1.4f, 2.4f),
            new Vector3(0.0f, -1.4f, 2.4f),
            new Vector3(0.4f, 0.0f, 2.55f),
            new Vector3(0.4f, -0.224f, 2.55f),
            new Vector3(0.224f, -0.4f, 2.55f),
            new Vector3(0.0f, -0.4f, 2.55f),
            new Vector3(1.3f, 0.0f, 2.55f),
            new Vector3(1.3f, -0.728f, 2.55f),
            new Vector3(0.728f, -1.3f, 2.55f),
            new Vector3(0.0f, -1.3f, 2.55f),
            new Vector3(1.3f, 0.0f, 2.4f),
            new Vector3(1.3f, -0.728f, 2.4f),
            new Vector3(0.728f, -1.3f, 2.4f),
            new Vector3(0.0f, -1.3f, 2.4f),
            new Vector3(0.0f, 0.0f, 0.0f),
            new Vector3(1.425f, -0.798f, 0.0f),
            new Vector3(1.5f, 0.0f, 0.075f),
            new Vector3(1.425f, 0.0f, 0.0f),
            new Vector3(0.798f, -1.425f, 0.0f),
            new Vector3(0.0f, -1.5f, 0.075f),
            new Vector3(0.0f, -1.425f, 0.0f),
            new Vector3(1.5f, -0.84f, 0.075f),
            new Vector3(0.84f, -1.5f, 0.075f),
    ];




}
