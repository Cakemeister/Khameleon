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
using Khameleon.LibCore.Scene;
using Khameleon.LibCore.UI;

namespace Khameleon.Common.Models3D;

public readonly record struct ProjectedModelTriangle(
    int A,
    int B,
    int C,
    float AverageDepth,
    float LightAmount,
    int SourceTriangleIndex = -1);

public readonly record struct ProjectedModelGeometry(
    PointF[] ScreenPoints,
    Vector3[] WorldPoints,
    ProjectedModelTriangle[] Triangles);

public static class ModelProjection
{
    private static readonly Vector3 LightDirection = Vector3.Normalize(new Vector3(-0.25f, -0.35f, 1.0f));

    public static bool TryProject(
        ModelMesh mesh,
        KHSceneParams sceneParams,
        UiAspectConstraint aspectConstraint,
        RectangleF bounds,
        float minimumCameraDistance,
        float centerZScale,
        out ProjectedModelGeometry geometry)
    {
        geometry = default;
        if (mesh.IsEmpty)
        {
            return false;
        }

        KHSceneParams resolvedParams = ResolveSceneParams(sceneParams, aspectConstraint, bounds);
        float cameraDistance = Math.Max(minimumCameraDistance, ResolveLargestSize(resolvedParams) * 2.35f);
        float worldDistance = cameraDistance + (resolvedParams.CenterZ * centerZScale);

        double angleX = DegreesToRadians(resolvedParams.AngleX);
        double angleY = DegreesToRadians(resolvedParams.AngleY);
        double angleZ = DegreesToRadians(resolvedParams.AngleZ);

        Vector3[] worldPoints = new Vector3[mesh.Vertices.Length];
        PointF[] screenPoints = new PointF[mesh.Vertices.Length];
        float[] depthValues = new float[mesh.Vertices.Length];
        for (int index = 0; index < mesh.Vertices.Length; index++)
        {
            Vector3 scaled = new Vector3(
                mesh.Vertices[index].X * resolvedParams.SizeX,
                mesh.Vertices[index].Y * resolvedParams.SizeY,
                mesh.Vertices[index].Z * resolvedParams.SizeZ);
            Vector3 rotated = RotatePoint(scaled, angleX, angleY, angleZ);
            float translatedZ = worldDistance + rotated.Z;
            float perspective = cameraDistance / Math.Max(1.0f, translatedZ);

            worldPoints[index] = new Vector3(rotated.X, rotated.Y, translatedZ);
            depthValues[index] = translatedZ;
            screenPoints[index] = new PointF(
                resolvedParams.CenterX + (rotated.X * perspective),
                resolvedParams.CenterY + (rotated.Y * perspective));
        }

        ProjectedModelTriangle[] projectedTriangles = new ProjectedModelTriangle[mesh.Triangles.Length];
        for (int index = 0; index < mesh.Triangles.Length; index++)
        {
            ModelTriangle triangle = mesh.Triangles[index];
            Vector3 a = worldPoints[triangle.A];
            Vector3 b = worldPoints[triangle.B];
            Vector3 c = worldPoints[triangle.C];
            Vector3 normal = Vector3.Cross(b - a, c - a);
            float lightAmount = 0.35f;
            if (normal.LengthSquared() > 0.0001f)
            {
                normal = Vector3.Normalize(normal);
                lightAmount = Math.Clamp(0.18f + MathF.Abs(Vector3.Dot(normal, LightDirection)) * 0.82f, 0.18f, 1.0f);
            }

            float averageDepth = (depthValues[triangle.A] + depthValues[triangle.B] + depthValues[triangle.C]) / 3.0f;
            projectedTriangles[index] = new ProjectedModelTriangle(
                triangle.A,
                triangle.B,
                triangle.C,
                averageDepth,
                lightAmount,
                index);
        }

        geometry = new ProjectedModelGeometry(screenPoints, worldPoints, projectedTriangles);
        // A line-only (wireframe) mesh has no triangles but still projects: its lines are drawn from the
        // projected ScreenPoints/WorldPoints.
        return projectedTriangles.Length > 0 || mesh.Lines.Length > 0;
    }

    private static KHSceneParams ResolveSceneParams(KHSceneParams sceneParams, UiAspectConstraint aspectConstraint, RectangleF bounds)
    {
        KHSceneParams resolved = sceneParams.Clone();
        if (Math.Abs(resolved.CenterX) <= float.Epsilon)
        {
            resolved.CenterX = bounds.X + (bounds.Width / 2.0f);
        }

        if (Math.Abs(resolved.CenterY) <= float.Epsilon)
        {
            resolved.CenterY = bounds.Y + (bounds.Height / 2.0f);
        }

        if (resolved.SizeX <= 0.01f)
        {
            resolved.SizeX = Math.Max(1.0f, bounds.Width);
        }

        if (resolved.SizeY <= 0.01f)
        {
            resolved.SizeY = Math.Max(1.0f, bounds.Height);
        }

        if (resolved.SizeZ <= 0.01f)
        {
            resolved.SizeZ = Math.Max(1.0f, Math.Min(resolved.SizeX, resolved.SizeY));
        }

        if (aspectConstraint != UiAspectConstraint.None)
        {
            float uniformSize = aspectConstraint switch
            {
                UiAspectConstraint.Horizontal => resolved.SizeX,
                UiAspectConstraint.Vertical => resolved.SizeY,
                _ => Math.Min(resolved.SizeX, resolved.SizeY)
            };
            uniformSize = Math.Max(1.0f, uniformSize);
            resolved.SizeX = uniformSize;
            resolved.SizeY = uniformSize;
            resolved.SizeZ = uniformSize;
        }

        return resolved;
    }

    private static float ResolveLargestSize(KHSceneParams sceneParams)
    {
        return Math.Max(sceneParams.SizeX, Math.Max(sceneParams.SizeY, sceneParams.SizeZ));
    }

    private static Vector3 RotatePoint(Vector3 point, double angleX, double angleY, double angleZ)
    {
        float rotatedY = (float)((point.Y * Math.Cos(angleX)) - (point.Z * Math.Sin(angleX)));
        float rotatedZ = (float)((point.Y * Math.Sin(angleX)) + (point.Z * Math.Cos(angleX)));
        float rotatedX = point.X;

        float rotatedX2 = (float)((rotatedX * Math.Cos(angleY)) + (rotatedZ * Math.Sin(angleY)));
        float rotatedZ2 = (float)((-rotatedX * Math.Sin(angleY)) + (rotatedZ * Math.Cos(angleY)));
        rotatedX = rotatedX2;
        rotatedZ = rotatedZ2;

        float rotatedX3 = (float)((rotatedX * Math.Cos(angleZ)) - (rotatedY * Math.Sin(angleZ)));
        float rotatedY3 = (float)((rotatedX * Math.Sin(angleZ)) + (rotatedY * Math.Cos(angleZ)));
        return new Vector3(rotatedX3, rotatedY3, rotatedZ2);
    }

    private static double DegreesToRadians(float degrees)
    {
        return degrees * Math.PI / 180.0d;
    }
}
