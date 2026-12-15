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
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Color = Khameleon.LibCore.Primitives.KHColor;
using PointF = Khameleon.LibCore.Primitives.KHPoint;
using RectangleF = Khameleon.LibCore.Primitives.KHRect;
using Khameleon.Common.Models3D;
using Khameleon.Ffmpeg;
using Khameleon.LibCore.Input;
using Khameleon.LibCore.Scene;
using Khameleon.LibCore.UI;
using Khameleon.LibCore.Images;
using SDL3;
using SDL = Khameleon.Backend.Sdl.Sdl3GpuDraw;

namespace Khameleon.Backend;

internal sealed partial class SdlGpuSceneRenderer
{
    private static void DrawBackdrop(IntPtr renderer, int width)
    {
        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SDL.SetRenderDrawColor(renderer, 255, 255, 255, 40);
        SDL.RenderLine(renderer, 36f, 118f, Math.Max(36f, width - 36f), 118f);
    }

    private static void DrawDebugGrid(IntPtr renderer, int width, int height)
    {
        const int gridSize = 64;
        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SDL.SetRenderDrawColor(renderer, 255, 255, 255, 26);
        for (int x = 0; x < width; x += gridSize)
        {
            SDL.RenderLine(renderer, x, 0, x, height);
        }

        for (int y = 0; y < height; y += gridSize)
        {
            SDL.RenderLine(renderer, 0, y, width, y);
        }
    }

    private void DrawPlaceholder(IntPtr renderer, RectangleF bounds, Color color, string label)
    {
        FillRect(renderer, bounds, color, 1.0f);
        DrawRectOutline(renderer, bounds, Color.FromArgb(200, 230, 230, 230), 1.0f);
        DrawDebugText(renderer, bounds.X + 8f, bounds.Y + 8f, label);
    }

    private static void FillRect(IntPtr renderer, RectangleF bounds, Color color, float opacity)
    {
        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SetDrawColor(renderer, ApplyOpacity(color, opacity));
        SDL.FRect rect = new SDL.FRect
        {
            X = bounds.X,
            Y = bounds.Y,
            W = Math.Max(1.0f, bounds.Width),
            H = Math.Max(1.0f, bounds.Height)
        };
        SDL.RenderFillRect(renderer, ref rect);
    }

    private static void FillRect(IntPtr renderer, PixelRect bounds, Color color, float opacity)
    {
        FillRect(renderer, new RectangleF(bounds.X, bounds.Y, bounds.Width, bounds.Height), color, opacity);
    }

    private static float ResolveRoundRectRadius(UIShape shape, RectangleF bounds)
    {
        if (shape.SceneParams.Radius > 0.0f)
        {
            return Math.Clamp(shape.SceneParams.Radius, 1.0f, Math.Min(bounds.Width, bounds.Height) / 2.0f);
        }

        return Math.Max(4.0f, Math.Min(bounds.Width, bounds.Height) * 0.12f);
    }

    private static void FillRoundRect(IntPtr renderer, RectangleF bounds, float radius, Color color, float opacity)
    {
        radius = Math.Clamp(radius, 1.0f, Math.Min(bounds.Width, bounds.Height) / 2.0f);
        FillRect(
            renderer,
            new RectangleF(bounds.X + radius, bounds.Y, Math.Max(1.0f, bounds.Width - (radius * 2.0f)), bounds.Height),
            color,
            opacity);
        FillRect(
            renderer,
            new RectangleF(bounds.X, bounds.Y + radius, bounds.Width, Math.Max(1.0f, bounds.Height - (radius * 2.0f))),
            color,
            opacity);
        DrawFilledCircle(renderer, bounds.X + radius, bounds.Y + radius, radius, color, opacity);
        DrawFilledCircle(renderer, bounds.Right - radius, bounds.Y + radius, radius, color, opacity);
        DrawFilledCircle(renderer, bounds.Right - radius, bounds.Bottom - radius, radius, color, opacity);
        DrawFilledCircle(renderer, bounds.X + radius, bounds.Bottom - radius, radius, color, opacity);
    }

    private static void DrawRotatedRoundRect(
        IntPtr renderer,
        RectangleF bounds,
        Color fillColor,
        Color lineColor,
        float radius,
        float angleDegrees,
        float opacity,
        bool wireframe,
        bool rotationCenterSet,
        PointF rotationCenter)
    {
        float centerX = bounds.X + (bounds.Width / 2.0f);
        float centerY = bounds.Y + (bounds.Height / 2.0f);
        float halfWidth = Math.Max(1.0f, bounds.Width / 2.0f);
        float halfHeight = Math.Max(1.0f, bounds.Height / 2.0f);
        float capRadius = Math.Clamp(radius, 1.0f, Math.Min(halfHeight, halfWidth));

        float bodyHalfWidth = Math.Max(0.0f, halfWidth - capRadius);
        PointF pivot = rotationCenterSet ? rotationCenter : new PointF(centerX, centerY);
        PointF leftCenter = RotatePoint(new PointF(centerX - bodyHalfWidth, centerY), pivot, angleDegrees);
        PointF rightCenter = RotatePoint(new PointF(centerX + bodyHalfWidth, centerY), pivot, angleDegrees);
        PointF p0 = RotatePoint(new PointF(centerX - bodyHalfWidth, centerY - halfHeight), pivot, angleDegrees);
        PointF p1 = RotatePoint(new PointF(centerX + bodyHalfWidth, centerY - halfHeight), pivot, angleDegrees);
        PointF p2 = RotatePoint(new PointF(centerX + bodyHalfWidth, centerY + halfHeight), pivot, angleDegrees);
        PointF p3 = RotatePoint(new PointF(centerX - bodyHalfWidth, centerY + halfHeight), pivot, angleDegrees);

        if (!wireframe)
        {
            FillRotatedQuad(renderer, p0, p1, p2, p3, fillColor, opacity);
            DrawFilledCircle(renderer, leftCenter.X, leftCenter.Y, capRadius, fillColor, opacity);
            DrawFilledCircle(renderer, rightCenter.X, rightCenter.Y, capRadius, fillColor, opacity);
        }

        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SetDrawColor(renderer, ApplyOpacity(lineColor, opacity));
        SDL.RenderLine(renderer, p0.X, p0.Y, p1.X, p1.Y);
        SDL.RenderLine(renderer, p2.X, p2.Y, p3.X, p3.Y);
        DrawCircleOutline(renderer, leftCenter.X, leftCenter.Y, capRadius, lineColor, opacity);
        DrawCircleOutline(renderer, rightCenter.X, rightCenter.Y, capRadius, lineColor, opacity);
    }

    private static PointF RotatePoint(PointF point, PointF pivot, float angleDegrees)
    {
        double radians = angleDegrees * Math.PI / 180.0d;
        float cos = (float)Math.Cos(radians);
        float sin = (float)Math.Sin(radians);
        float dx = point.X - pivot.X;
        float dy = point.Y - pivot.Y;
        return new PointF(
            pivot.X + (dx * cos) - (dy * sin),
            pivot.Y + (dx * sin) + (dy * cos));
    }

    private static void FillRotatedQuad(IntPtr renderer, PointF p0, PointF p1, PointF p2, PointF p3, Color color, float opacity)
    {
        SDL.FColor vertexColor = ToSdlFColor(ApplyOpacity(color, opacity));
        SDL.Vertex[] vertices =
        [
            new SDL.Vertex { Position = new SDL.FPoint { X = p0.X, Y = p0.Y }, Color = vertexColor, TexCoord = new SDL.FPoint() },
            new SDL.Vertex { Position = new SDL.FPoint { X = p1.X, Y = p1.Y }, Color = vertexColor, TexCoord = new SDL.FPoint() },
            new SDL.Vertex { Position = new SDL.FPoint { X = p2.X, Y = p2.Y }, Color = vertexColor, TexCoord = new SDL.FPoint() },
            new SDL.Vertex { Position = new SDL.FPoint { X = p3.X, Y = p3.Y }, Color = vertexColor, TexCoord = new SDL.FPoint() }
        ];
        int[] indices = [0, 1, 2, 0, 2, 3];

        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SDL.RenderGeometry(renderer, IntPtr.Zero, vertices, vertices.Length, indices, indices.Length);
    }

    private static void DrawCircleOutline(IntPtr renderer, float centerX, float centerY, float radius, Color color, float opacity)
    {
        const int segments = 32;
        SDL.FPoint[] points = new SDL.FPoint[segments + 1];
        for (int index = 0; index < segments; index++)
        {
            double angle = index * (Math.PI * 2.0d) / segments;
            points[index] = new SDL.FPoint
            {
                X = centerX + ((float)Math.Cos(angle) * radius),
                Y = centerY + ((float)Math.Sin(angle) * radius)
            };
        }

        points[^1] = points[0];
        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SetDrawColor(renderer, ApplyOpacity(color, opacity));
        for (int index = 0; index < points.Length - 1; index++)
        {
            RenderClippedLine(
                renderer,
                points[index].X,
                points[index].Y,
                points[index + 1].X,
                points[index + 1].Y);
        }
    }

    private static void FillEllipse(IntPtr renderer, RectangleF bounds, Color color, float opacity)
    {
        float cx = bounds.X + (bounds.Width / 2.0f);
        float cy = bounds.Y + (bounds.Height / 2.0f);
        float rx = Math.Max(1.0f, bounds.Width / 2.0f);
        float ry = Math.Max(1.0f, bounds.Height / 2.0f);
        int yStart = (int)Math.Floor(bounds.Y);
        int yEnd = (int)Math.Ceiling(bounds.Bottom);

        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SetDrawColor(renderer, ApplyOpacity(color, opacity));
        for (int y = yStart; y <= yEnd; y++)
        {
            float normalizedY = (y - cy) / ry;
            float inside = 1.0f - (normalizedY * normalizedY);
            if (inside < 0.0f)
            {
                continue;
            }

            float horizontal = MathF.Sqrt(inside) * rx;
            SDL.RenderLine(renderer, cx - horizontal, y, cx + horizontal, y);
        }
    }

    private static void DrawLineShape(IntPtr renderer, UIShape shape, RectangleF bounds, Color lineColor)
    {
        float centerX = bounds.X + (bounds.Width / 2.0f);
        float centerY = bounds.Y + (bounds.Height / 2.0f);
        PointF start = RotatePoint(new PointF(bounds.X, centerY), centerX, centerY, shape.SceneParams.AngleZ);
        PointF end = RotatePoint(new PointF(bounds.Right, centerY), centerX, centerY, shape.SceneParams.AngleZ);
        DrawThickLine(renderer, start, end, lineColor, shape.SceneParams.Opacity, shape.StrokeWidth);
    }

    private static void DrawArcShape(IntPtr renderer, UIShape shape, RectangleF bounds, Color lineColor)
    {
        PointF[] points = CreateArcPoints(bounds, shape.StartAngle, shape.SweepAngle, shape.SceneParams.AngleZ);
        DrawThickPolyline(renderer, points, lineColor, shape.SceneParams.Opacity, shape.StrokeWidth);
    }

    private static void DrawPieShape(IntPtr renderer, UIShape shape, RectangleF bounds, Color fillColor, Color lineColor, bool textured)
    {
        PointF[] arcPoints = CreateArcPoints(bounds, shape.StartAngle, shape.SweepAngle, shape.SceneParams.AngleZ);
        if (arcPoints.Length < 2)
        {
            return;
        }

        float centerX = bounds.X + (bounds.Width / 2.0f);
        float centerY = bounds.Y + (bounds.Height / 2.0f);
        PointF center = RotatePoint(new PointF(centerX, centerY), centerX, centerY, shape.SceneParams.AngleZ);
        PointF[] piePoints = new PointF[arcPoints.Length + 1];
        piePoints[0] = center;
        Array.Copy(arcPoints, 0, piePoints, 1, arcPoints.Length);

        if (!textured && !shape.IsWireframe)
        {
            FillPolygonFan(renderer, piePoints, fillColor, shape.SceneParams.Opacity);
        }

        DrawThickPolyline(renderer, arcPoints, lineColor, shape.SceneParams.Opacity, shape.StrokeWidth);
        DrawThickLine(renderer, center, arcPoints[0], lineColor, shape.SceneParams.Opacity, shape.StrokeWidth);
        DrawThickLine(renderer, center, arcPoints[^1], lineColor, shape.SceneParams.Opacity, shape.StrokeWidth);
    }

    private static PointF[] CreateArcPoints(RectangleF bounds, float startAngleDegrees, float sweepAngleDegrees, float rotationDegrees)
    {
        float centerX = bounds.X + (bounds.Width / 2.0f);
        float centerY = bounds.Y + (bounds.Height / 2.0f);
        float radiusX = Math.Max(1.0f, bounds.Width / 2.0f);
        float radiusY = Math.Max(1.0f, bounds.Height / 2.0f);
        return CreateArcPoints(centerX, centerY, radiusX, radiusY, startAngleDegrees, sweepAngleDegrees, rotationDegrees);
    }

    private static PointF[] CreateArcPoints(
        float centerX,
        float centerY,
        float radiusX,
        float radiusY,
        float startAngleDegrees,
        float sweepAngleDegrees,
        float rotationDegrees)
    {
        int segmentCount = Math.Clamp((int)MathF.Ceiling(MathF.Abs(sweepAngleDegrees) / 6.0f), 2, 96);
        PointF[] points = new PointF[segmentCount + 1];
        for (int index = 0; index <= segmentCount; index++)
        {
            float t = index / (float)segmentCount;
            float angle = startAngleDegrees + (sweepAngleDegrees * t);
            double radians = DegreesToRadians(angle);
            PointF point = new PointF(
                centerX + ((float)Math.Cos(radians) * radiusX),
                centerY + ((float)Math.Sin(radians) * radiusY));
            points[index] = RotatePoint(point, centerX, centerY, rotationDegrees);
        }

        return points;
    }

    private static void DrawThickPolyline(IntPtr renderer, PointF[] points, Color color, float opacity, float strokeWidth)
    {
        if (points.Length < 2)
        {
            return;
        }

        for (int index = 0; index < points.Length - 1; index++)
        {
            DrawThickLine(renderer, points[index], points[index + 1], color, opacity, strokeWidth);
        }

        float capRadius = MathF.Max(1.5f, strokeWidth / 2.0f);
        foreach (PointF point in points)
        {
            FillEllipse(
                renderer,
                new RectangleF(point.X - capRadius, point.Y - capRadius, capRadius * 2.0f, capRadius * 2.0f),
                color,
                opacity);
        }
    }

    private static void DrawThickLine(IntPtr renderer, PointF start, PointF end, Color color, float opacity, float strokeWidth)
    {
        float dx = end.X - start.X;
        float dy = end.Y - start.Y;
        float length = MathF.Sqrt((dx * dx) + (dy * dy));
        if (length <= 0.001f)
        {
            return;
        }

        float halfWidth = MathF.Max(0.5f, strokeWidth / 2.0f);
        float normalX = -dy / length;
        float normalY = dx / length;
        int steps = Math.Max(1, (int)MathF.Ceiling(halfWidth));
        for (int offset = -steps; offset <= steps; offset++)
        {
            float scale = offset;
            DrawLine(
                renderer,
                new PointF(start.X + (normalX * scale), start.Y + (normalY * scale)),
                new PointF(end.X + (normalX * scale), end.Y + (normalY * scale)),
                color,
                opacity);
        }
    }

    private static void FillPolygonFan(IntPtr renderer, PointF[] points, Color color, float opacity)
    {
        if (points.Length < 3)
        {
            return;
        }

        PointF center = points[0];
        for (int index = 1; index < points.Length - 1; index++)
        {
            FillTriangle(renderer, center, points[index], points[index + 1], color, opacity);
        }
    }

    private static PointF RotatePoint(PointF point, float centerX, float centerY, float angleDegrees)
    {
        if (MathF.Abs(angleDegrees) <= 0.001f)
        {
            return point;
        }

        double radians = DegreesToRadians(angleDegrees);
        float dx = point.X - centerX;
        float dy = point.Y - centerY;
        return new PointF(
            centerX + (float)((dx * Math.Cos(radians)) - (dy * Math.Sin(radians))),
            centerY + (float)((dx * Math.Sin(radians)) + (dy * Math.Cos(radians))));
    }

    private static void DrawSphere(
        IntPtr renderer,
        RectangleF bounds,
        Color fillColor,
        Color lineColor,
        float opacity,
        bool wireframe)
    {
        if (wireframe)
        {
            DrawEllipseOutline(renderer, bounds, lineColor, opacity);
            DrawEllipseOutline(
                renderer,
                new RectangleF(bounds.X + (bounds.Width * 0.29f), bounds.Y, bounds.Width * 0.42f, bounds.Height),
                ScaleColor(lineColor, 0.82f),
                opacity);
            DrawEllipseOutline(
                renderer,
                new RectangleF(bounds.X, bounds.Y + (bounds.Height * 0.34f), bounds.Width, bounds.Height * 0.32f),
                ScaleColor(lineColor, 0.82f),
                opacity);
            DrawEllipseOutline(
                renderer,
                new RectangleF(bounds.X + (bounds.Width * 0.08f), bounds.Y + (bounds.Height * 0.18f), bounds.Width * 0.84f, bounds.Height * 0.64f),
                ScaleColor(lineColor, 0.62f),
                opacity);
            return;
        }

        FillShadedSphere(renderer, bounds, fillColor, opacity);
        DrawEllipseOutline(renderer, bounds, ScaleColor(lineColor, 0.85f), opacity);

        RectangleF highlight = new RectangleF(
            bounds.X + (bounds.Width * 0.23f),
            bounds.Y + (bounds.Height * 0.19f),
            bounds.Width * 0.22f,
            bounds.Height * 0.16f);
        FillEllipse(renderer, highlight, ScaleColor(fillColor, 1.65f), opacity * 0.42f);
    }

    private static void DrawCylinderShape(
        IntPtr renderer,
        UIShape shape,
        RectangleF bounds,
        Color fillColor,
        Color lineColor,
        float opacity,
        bool wireframe)
    {
        DrawPlanarCylinderShape(renderer, bounds, fillColor, lineColor, opacity, wireframe, shape.SceneParams.AngleZ);
    }

    private static void DrawProjectedSolidCylinderShape(IntPtr renderer, UIShape shape, RectangleF bounds, Color color)
    {
        DrawProjectedCylinderShape(renderer, shape, bounds, color);
    }

    private static void DrawProjectedCylinderShape(IntPtr renderer, UIShape shape, RectangleF bounds, Color color)
    {
        const int segmentCount = 48;
        float length = shape.SceneParams.SizeX > 0.01f ? shape.SceneParams.SizeX : Math.Max(1.0f, bounds.Width);
        float diameterY = shape.SceneParams.SizeY > 0.01f ? shape.SceneParams.SizeY : Math.Max(1.0f, bounds.Height);
        float diameterZ = shape.SceneParams.SizeZ > 0.01f ? shape.SceneParams.SizeZ : diameterY;
        float halfLength = length / 2.0f;
        float radiusY = diameterY / 2.0f;
        float radiusZ = diameterZ / 2.0f;
        float largestDimension = Math.Max(length, Math.Max(diameterY, diameterZ));
        float cameraDistance = Math.Max(900.0f, largestDimension * 1.8f);
        float worldDistance = cameraDistance + (shape.SceneParams.CenterZ * 0.25f);
        double angleX = DegreesToRadians(shape.SceneParams.AngleX);
        double angleY = DegreesToRadians(shape.SceneParams.AngleY);
        double angleZ = DegreesToRadians(shape.SceneParams.AngleZ);
        ProjectedCylinderVertex[] leftRing = new ProjectedCylinderVertex[segmentCount];
        ProjectedCylinderVertex[] rightRing = new ProjectedCylinderVertex[segmentCount];

        for (int index = 0; index < segmentCount; index++)
        {
            float normalizedAngle = index / (float)segmentCount;
            double angle = normalizedAngle * Math.PI * 2.0d;
            float y = (float)Math.Cos(angle) * radiusY;
            float z = (float)Math.Sin(angle) * radiusZ;
            leftRing[index] = ProjectCylinderVertex(
                -halfLength, y, z, normalizedAngle, 0.0f, shape.SceneParams,
                angleX, angleY, angleZ, cameraDistance, worldDistance);
            rightRing[index] = ProjectCylinderVertex(
                halfLength, y, z, normalizedAngle, 1.0f, shape.SceneParams,
                angleX, angleY, angleZ, cameraDistance, worldDistance);
        }

        ProjectedCylinderVertex leftCenter = ProjectCylinderVertex(
            -halfLength, 0.0f, 0.0f, 0.5f, 0.5f, shape.SceneParams,
            angleX, angleY, angleZ, cameraDistance, worldDistance);
        ProjectedCylinderVertex rightCenter = ProjectCylinderVertex(
            halfLength, 0.0f, 0.0f, 0.5f, 0.5f, shape.SceneParams,
            angleX, angleY, angleZ, cameraDistance, worldDistance);
        List<ProjectedCylinderTriangle> triangles = new(segmentCount * 4);
        for (int index = 0; index < segmentCount; index++)
        {
            int nextIndex = (index + 1) % segmentCount;
            float currentU = index / (float)segmentCount;
            float nextU = (index + 1) / (float)segmentCount;
            ProjectedCylinderVertex left = leftRing[index] with
            {
                U = currentU,
                V = 0.0f
            };
            ProjectedCylinderVertex right = rightRing[index] with
            {
                U = currentU,
                V = 1.0f
            };
            ProjectedCylinderVertex nextLeft = leftRing[nextIndex] with
            {
                U = nextU,
                V = 0.0f
            };
            ProjectedCylinderVertex nextRight = rightRing[nextIndex] with
            {
                U = nextU,
                V = 1.0f
            };
            triangles.Add(CreateProjectedCylinderTriangle(left, right, nextRight));
            triangles.Add(CreateProjectedCylinderTriangle(left, nextRight, nextLeft));

            double capAngle = currentU * Math.PI * 2.0d;
            double nextCapAngle = nextU * Math.PI * 2.0d;
            ProjectedCylinderVertex leftCap = leftRing[index] with
            {
                U = 0.5f + ((float)Math.Cos(capAngle) * 0.5f),
                V = 0.5f + ((float)Math.Sin(capAngle) * 0.5f)
            };
            ProjectedCylinderVertex nextLeftCap = leftRing[nextIndex] with
            {
                U = 0.5f + ((float)Math.Cos(nextCapAngle) * 0.5f),
                V = 0.5f + ((float)Math.Sin(nextCapAngle) * 0.5f)
            };
            ProjectedCylinderVertex rightCap = rightRing[index] with
            {
                U = 0.5f + ((float)Math.Cos(capAngle) * 0.5f),
                V = 0.5f + ((float)Math.Sin(capAngle) * 0.5f)
            };
            ProjectedCylinderVertex nextRightCap = rightRing[nextIndex] with
            {
                U = 0.5f + ((float)Math.Cos(nextCapAngle) * 0.5f),
                V = 0.5f + ((float)Math.Sin(nextCapAngle) * 0.5f)
            };
            triangles.Add(CreateProjectedCylinderTriangle(leftCenter, nextLeftCap, leftCap));
            triangles.Add(CreateProjectedCylinderTriangle(rightCenter, rightCap, nextRightCap));
        }

        triangles.Sort(static (left, right) => right.AverageDepth.CompareTo(left.AverageDepth));
        SDL.FColor vertexColor = ToSdlFColor(ApplyOpacity(color, shape.SceneParams.Opacity));
        foreach (ProjectedCylinderTriangle triangle in triangles)
        {
            DrawProjectedShaderCylinderTriangle(renderer, triangle, vertexColor);
        }
    }

    private static ProjectedCylinderVertex ProjectCylinderVertex(
        float x,
        float y,
        float z,
        float u,
        float v,
        KHSceneParams sceneParams,
        double angleX,
        double angleY,
        double angleZ,
        float cameraDistance,
        float worldDistance)
    {
        float rotatedY = (float)((y * Math.Cos(angleX)) - (z * Math.Sin(angleX)));
        float rotatedZ = (float)((y * Math.Sin(angleX)) + (z * Math.Cos(angleX)));
        y = rotatedY;
        z = rotatedZ;

        float rotatedX = (float)((x * Math.Cos(angleY)) + (z * Math.Sin(angleY)));
        rotatedZ = (float)((-x * Math.Sin(angleY)) + (z * Math.Cos(angleY)));
        x = rotatedX;
        z = rotatedZ;

        rotatedX = (float)((x * Math.Cos(angleZ)) - (y * Math.Sin(angleZ)));
        rotatedY = (float)((x * Math.Sin(angleZ)) + (y * Math.Cos(angleZ)));
        x = rotatedX;
        y = rotatedY;

        float depth = Math.Max(1.0f, worldDistance + z);
        float perspective = cameraDistance / depth;
        return new ProjectedCylinderVertex(
            new PointF(
                sceneParams.CenterX + (x * perspective),
                sceneParams.CenterY + (y * perspective)),
            depth,
            u,
            v);
    }

    private static ProjectedCylinderTriangle CreateProjectedCylinderTriangle(
        ProjectedCylinderVertex a,
        ProjectedCylinderVertex b,
        ProjectedCylinderVertex c)
        => new(a, b, c, (a.Depth + b.Depth + c.Depth) / 3.0f);

    private static void DrawProjectedCylinderCapSegments(IntPtr renderer, UIShape shape, RectangleF bounds)
    {
        int segmentCount = Math.Max(0, shape.CylinderCapSegments);
        if (segmentCount < 3)
        {
            return;
        }

        float length = shape.SceneParams.SizeX > 0.01f ? shape.SceneParams.SizeX : Math.Max(1.0f, bounds.Width);
        float diameterY = shape.SceneParams.SizeY > 0.01f ? shape.SceneParams.SizeY : Math.Max(1.0f, bounds.Height);
        float diameterZ = shape.SceneParams.SizeZ > 0.01f ? shape.SceneParams.SizeZ : diameterY;
        float halfLength = length / 2.0f;
        float radiusY = diameterY / 2.0f;
        float radiusZ = diameterZ / 2.0f;
        float largestDimension = Math.Max(length, Math.Max(diameterY, diameterZ));
        float cameraDistance = Math.Max(900.0f, largestDimension * 1.8f);
        float worldDistance = cameraDistance + (shape.SceneParams.CenterZ * 0.25f);
        double angleX = DegreesToRadians(shape.SceneParams.AngleX);
        double angleY = DegreesToRadians(shape.SceneParams.AngleY);
        double angleZ = DegreesToRadians(shape.SceneParams.AngleZ);
        ProjectedCylinderVertex center = ProjectCylinderVertex(
            halfLength, 0.0f, 0.0f, 0.5f, 0.5f, shape.SceneParams,
            angleX, angleY, angleZ, cameraDistance, worldDistance);
        float segmentAngle = Math.Max(0.1f, shape.CylinderCapSegmentAngle);
        float halfSpan = segmentCount * segmentAngle / 2.0f;
        PointF[] edgePoints = new PointF[segmentCount + 1];

        for (int index = 0; index < edgePoints.Length; index++)
        {
            double angle = DegreesToRadians(-90.0f - halfSpan + (index * segmentAngle));
            edgePoints[index] = ProjectCylinderVertex(
                halfLength,
                (float)Math.Cos(angle) * radiusY,
                (float)Math.Sin(angle) * radiusZ,
                0.0f,
                0.0f,
                shape.SceneParams,
                angleX,
                angleY,
                angleZ,
                cameraDistance,
                worldDistance).ProjectedPoint;
        }

        Color firstColor = shape.CylinderCapSegmentColor;
        Color alternateColor = shape.CylinderCapAlternateSegmentColor;
        float opacity = shape.SceneParams.Opacity;
        for (int index = 0; index < edgePoints.Length - 1; index++)
        {
            float centerAngle = -90.0f - halfSpan + ((index + 0.5f) * segmentAngle) + shape.SceneParams.AngleX;
            float lighting = 0.5f + (0.5f * (float)Math.Cos(DegreesToRadians(centerAngle)));
            float colorMix = Math.Clamp((index % 2 == 0 ? 0.76f : 0.24f) + ((lighting - 0.5f) * 0.22f), 0.0f, 1.0f);
            FillTriangle(
                renderer,
                center.ProjectedPoint,
                edgePoints[index],
                edgePoints[index + 1],
                BlendColors(alternateColor, firstColor, colorMix),
                opacity);
        }

        Color lineColor = ScaleColor(firstColor, 0.58f);
        for (int index = 0; index < edgePoints.Length - 1; index++)
        {
            DrawLine(renderer, edgePoints[index], edgePoints[index + 1], lineColor, opacity);
        }

        foreach (PointF edgePoint in edgePoints)
        {
            DrawLine(renderer, center.ProjectedPoint, edgePoint, lineColor, opacity);
        }
    }

    private static Color BlendColors(Color from, Color to, float amount)
    {
        float t = Math.Clamp(amount, 0.0f, 1.0f);
        return Color.FromArgb(
            (int)Math.Round(from.A + ((to.A - from.A) * t), MidpointRounding.AwayFromZero),
            (int)Math.Round(from.R + ((to.R - from.R) * t), MidpointRounding.AwayFromZero),
            (int)Math.Round(from.G + ((to.G - from.G) * t), MidpointRounding.AwayFromZero),
            (int)Math.Round(from.B + ((to.B - from.B) * t), MidpointRounding.AwayFromZero));
    }

    private static void DrawProjectedShaderCylinderTriangle(
        IntPtr renderer,
        ProjectedCylinderTriangle triangle,
        SDL.FColor color)
    {
        SDL.Vertex[] vertices =
        [
            CreateProjectedShaderCylinderVertex(triangle.A, color),
            CreateProjectedShaderCylinderVertex(triangle.B, color),
            CreateProjectedShaderCylinderVertex(triangle.C, color)
        ];
        int[] indices = [0, 1, 2];
        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SDL.RenderGeometry(renderer, IntPtr.Zero, vertices, vertices.Length, indices, indices.Length);
    }

    private static SDL.Vertex CreateProjectedShaderCylinderVertex(
        ProjectedCylinderVertex vertex,
        SDL.FColor color)
        => new()
        {
            Position = new SDL.FPoint { X = vertex.ProjectedPoint.X, Y = vertex.ProjectedPoint.Y },
            Color = color,
            TexCoord = new SDL.FPoint { X = vertex.U, Y = vertex.V }
        };

    private static void DrawPlanarCylinderShape(
        IntPtr renderer,
        RectangleF bounds,
        Color fillColor,
        Color lineColor,
        float opacity,
        bool wireframe,
        float rotationDegrees)
    {
        PlanarCylinderGeometry geometry = BuildPlanarCylinderGeometry(bounds, rotationDegrees);
        if (!wireframe)
        {
            FillTriangle(renderer, geometry.TopLeft, geometry.TopRight, geometry.BottomRight, fillColor, opacity);
            FillTriangle(renderer, geometry.TopLeft, geometry.BottomRight, geometry.BottomLeft, fillColor, opacity);
            FillRotatedPolygonFan(renderer, geometry.TopRing, LightenColor(fillColor, 0.18f), opacity);
            FillRotatedPolygonFan(renderer, geometry.BottomRing, ScaleColor(fillColor, 0.86f), opacity);
        }

        DrawClosedPolyline(renderer, geometry.TopRing, lineColor, opacity);
        if (wireframe)
        {
            DrawClosedPolyline(renderer, geometry.BottomRing, lineColor, opacity);
        }
        else
        {
            DrawFrontEllipseArc(renderer, geometry.BottomRing, lineColor, opacity);
        }

        DrawLine(renderer, geometry.TopLeft, geometry.BottomLeft, lineColor, opacity);
        DrawLine(renderer, geometry.TopRight, geometry.BottomRight, lineColor, opacity);
    }

    private static PlanarCylinderGeometry BuildPlanarCylinderGeometry(RectangleF bounds, float rotationDegrees)
    {
        float capHeight = Math.Max(1.0f, bounds.Height * 0.22f);
        RectangleF top = new RectangleF(bounds.X, bounds.Y, bounds.Width, capHeight);
        RectangleF bottom = new RectangleF(bounds.X, bounds.Bottom - capHeight, bounds.Width, capHeight);
        PointF pivot = GetRectCenter(bounds);
        float topCenterY = top.Y + (top.Height / 2.0f);
        float bottomCenterY = bottom.Y + (bottom.Height / 2.0f);
        return new PlanarCylinderGeometry(
            CreateRotatedEllipsePoints(top, pivot, rotationDegrees),
            CreateRotatedEllipsePoints(bottom, pivot, rotationDegrees),
            RotatePoint(new PointF(bounds.X, topCenterY), pivot, rotationDegrees),
            RotatePoint(new PointF(bounds.Right, topCenterY), pivot, rotationDegrees),
            RotatePoint(new PointF(bounds.Right, bottomCenterY), pivot, rotationDegrees),
            RotatePoint(new PointF(bounds.X, bottomCenterY), pivot, rotationDegrees));
    }

    private static void DrawConeShape(
        IntPtr renderer,
        UIShape shape,
        RectangleF bounds,
        Color fillColor,
        Color lineColor,
        float opacity,
        bool wireframe)
    {
        DrawPlanarConeShape(renderer, bounds, fillColor, lineColor, opacity, wireframe, shape.SceneParams.AngleZ);
    }

    private static void DrawPlanarConeShape(
        IntPtr renderer,
        RectangleF bounds,
        Color fillColor,
        Color lineColor,
        float opacity,
        bool wireframe,
        float rotationDegrees)
    {
        PlanarConeGeometry geometry = BuildPlanarConeGeometry(bounds, rotationDegrees);
        if (!wireframe)
        {
            FillTriangle(renderer, geometry.Apex, geometry.RightBase, geometry.LeftBase, fillColor, opacity);
            FillRotatedPolygonFan(renderer, geometry.BaseRing, ScaleColor(fillColor, 0.86f), opacity);
        }

        DrawLine(renderer, geometry.Apex, geometry.LeftBase, lineColor, opacity);
        DrawLine(renderer, geometry.Apex, geometry.RightBase, lineColor, opacity);
        if (wireframe)
        {
            DrawClosedPolyline(renderer, geometry.BaseRing, lineColor, opacity);
        }
        else
        {
            DrawFrontEllipseArc(renderer, geometry.BaseRing, lineColor, opacity);
        }
    }

    private static PlanarConeGeometry BuildPlanarConeGeometry(RectangleF bounds, float rotationDegrees)
    {
        float capHeight = Math.Max(4.0f, bounds.Height * 0.18f);
        RectangleF baseEllipse = new RectangleF(bounds.X, bounds.Bottom - capHeight, bounds.Width, capHeight);
        PointF pivot = GetRectCenter(bounds);
        float baseCenterY = baseEllipse.Y + (baseEllipse.Height / 2.0f);
        return new PlanarConeGeometry(
            CreateRotatedEllipsePoints(baseEllipse, pivot, rotationDegrees),
            RotatePoint(new PointF(bounds.X + (bounds.Width / 2.0f), bounds.Y), pivot, rotationDegrees),
            RotatePoint(new PointF(bounds.X, baseCenterY), pivot, rotationDegrees),
            RotatePoint(new PointF(bounds.Right, baseCenterY), pivot, rotationDegrees));
    }

    private static void DrawFrontEllipseArc(IntPtr renderer, PointF[] points, Color color, float opacity)
    {
        int endIndex = points.Length / 2;
        for (int index = 0; index < endIndex; index++)
        {
            DrawLine(renderer, points[index], points[index + 1], color, opacity);
        }
    }

    private static RectangleF CreateCenteredSquareBounds(RectangleF bounds)
    {
        float size = Math.Min(bounds.Width, bounds.Height);
        float centerX = bounds.X + (bounds.Width / 2.0f);
        float centerY = bounds.Y + (bounds.Height / 2.0f);
        return new RectangleF(centerX - (size / 2.0f), centerY - (size / 2.0f), size, size);
    }

    private static void FillShadedSphere(IntPtr renderer, RectangleF bounds, Color color, float opacity)
    {
        float cx = bounds.X + (bounds.Width / 2.0f);
        float cy = bounds.Y + (bounds.Height / 2.0f);
        float rx = Math.Max(1.0f, bounds.Width / 2.0f);
        float ry = Math.Max(1.0f, bounds.Height / 2.0f);
        int yStart = (int)Math.Floor(bounds.Y);
        int yEnd = (int)Math.Ceiling(bounds.Bottom);

        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        for (int y = yStart; y <= yEnd; y++)
        {
            float normalizedY = (y - cy) / ry;
            float inside = 1.0f - (normalizedY * normalizedY);
            if (inside < 0.0f)
            {
                continue;
            }

            float horizontal = MathF.Sqrt(inside) * rx;
            float lightY = -normalizedY * 0.38f;
            float lightZ = inside * 0.62f;
            float shade = Math.Clamp(0.48f + lightY + lightZ, 0.28f, 1.28f);
            SetDrawColor(renderer, ApplyOpacity(ScaleColor(color, shade), opacity));
            SDL.RenderLine(renderer, cx - horizontal, y, cx + horizontal, y);
        }
    }

    private static void FillGradientEllipse(IntPtr renderer, RectangleF bounds, Color color, float opacity)
    {
        float cx = bounds.X + (bounds.Width / 2.0f);
        float cy = bounds.Y + (bounds.Height / 2.0f);
        float rx = Math.Max(1.0f, bounds.Width / 2.0f);
        float ry = Math.Max(1.0f, bounds.Height / 2.0f);
        int yStart = (int)Math.Floor(bounds.Y);
        int yEnd = (int)Math.Ceiling(bounds.Bottom);

        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        for (int y = yStart; y <= yEnd; y++)
        {
            float normalizedY = (y - cy) / ry;
            float inside = 1.0f - (normalizedY * normalizedY);
            if (inside < 0.0f)
            {
                continue;
            }

            float verticalMix = Math.Clamp((y - bounds.Y) / Math.Max(1.0f, bounds.Height), 0.0f, 1.0f);
            Color scanlineColor = verticalMix < 0.5f
                ? LightenColor(color, 0.28f * (1.0f - (verticalMix * 2.0f)))
                : ScaleColor(color, 1.0f - ((verticalMix - 0.5f) * 0.48f));
            SetDrawColor(renderer, ApplyOpacity(scanlineColor, opacity));
            float horizontal = MathF.Sqrt(inside) * rx;
            SDL.RenderLine(renderer, cx - horizontal, y, cx + horizontal, y);
        }
    }

    private static void DrawRectOutline(IntPtr renderer, RectangleF bounds, Color color, float opacity)
    {
        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SetDrawColor(renderer, ApplyOpacity(color, opacity));
        SDL.FRect rect = new SDL.FRect
        {
            X = bounds.X,
            Y = bounds.Y,
            W = Math.Max(1.0f, bounds.Width),
            H = Math.Max(1.0f, bounds.Height)
        };
        SDL.RenderRect(renderer, ref rect);
    }

    private static void DrawStrokedRectOutline(IntPtr renderer, RectangleF bounds, Color color, float opacity, float strokeWidth)
    {
        float left = MathF.Round(bounds.X);
        float top = MathF.Round(bounds.Y);
        float right = MathF.Round(bounds.Right);
        float bottom = MathF.Round(bounds.Bottom);
        int stroke = Math.Max(1, (int)MathF.Round(strokeWidth));
        float width = Math.Max(stroke, right - left);
        float height = Math.Max(stroke, bottom - top);

        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SetDrawColor(renderer, ApplyOpacity(color, opacity));
        for (int inset = 0; inset < stroke; inset++)
        {
            float insetSize = inset * 2.0f;
            float insetWidth = width - insetSize;
            float insetHeight = height - insetSize;
            if (insetWidth <= 0.0f || insetHeight <= 0.0f)
            {
                break;
            }

            SDL.FRect rect = new SDL.FRect
            {
                X = left + inset,
                Y = top + inset,
                W = Math.Max(1.0f, insetWidth),
                H = Math.Max(1.0f, insetHeight)
            };
            SDL.RenderRect(renderer, ref rect);
        }
    }

    private static void DrawRectOutline(IntPtr renderer, PixelRect bounds, Color color, float opacity)
    {
        DrawRectOutline(renderer, new RectangleF(bounds.X, bounds.Y, bounds.Width, bounds.Height), color, opacity);
    }

    private static void DrawRoundRectOutline(IntPtr renderer, RectangleF bounds, float radius, Color color, float opacity, float strokeWidth)
    {
        radius = Math.Clamp(radius, 1.0f, Math.Min(bounds.Width, bounds.Height) / 2.0f);
        float stroke = Math.Max(1.0f, strokeWidth);
        float halfStroke = stroke / 2.0f;
        RectangleF outerBounds = new RectangleF(
            bounds.X - halfStroke,
            bounds.Y - halfStroke,
            bounds.Width + stroke,
            bounds.Height + stroke);
        RectangleF innerBounds = new RectangleF(
            bounds.X + halfStroke,
            bounds.Y + halfStroke,
            Math.Max(1.0f, bounds.Width - stroke),
            Math.Max(1.0f, bounds.Height - stroke));
        float outerRadius = Math.Clamp(radius + halfStroke, 1.0f, Math.Min(outerBounds.Width, outerBounds.Height) / 2.0f);
        float innerRadius = Math.Clamp(radius - halfStroke, 1.0f, Math.Min(innerBounds.Width, innerBounds.Height) / 2.0f);

        PointF[] outer = CreateRoundRectPathPoints(outerBounds, outerRadius);
        PointF[] inner = CreateRoundRectPathPoints(innerBounds, innerRadius);
        if (outer.Length != inner.Length || outer.Length < 2)
        {
            return;
        }

        SDL.FColor vertexColor = ToSdlFColor(ApplyOpacity(color, opacity));
        SDL.Vertex[] vertices = new SDL.Vertex[outer.Length * 2];
        for (int index = 0; index < outer.Length; index++)
        {
            vertices[index * 2] = new SDL.Vertex
            {
                Position = new SDL.FPoint { X = outer[index].X, Y = outer[index].Y },
                Color = vertexColor,
                TexCoord = new SDL.FPoint()
            };
            vertices[(index * 2) + 1] = new SDL.Vertex
            {
                Position = new SDL.FPoint { X = inner[index].X, Y = inner[index].Y },
                Color = vertexColor,
                TexCoord = new SDL.FPoint()
            };
        }

        int[] indices = new int[outer.Length * 6];
        int cursor = 0;
        for (int index = 0; index < outer.Length; index++)
        {
            int next = (index + 1) % outer.Length;
            int outerA = index * 2;
            int innerA = outerA + 1;
            int outerB = next * 2;
            int innerB = outerB + 1;
            indices[cursor++] = outerA;
            indices[cursor++] = outerB;
            indices[cursor++] = innerB;
            indices[cursor++] = outerA;
            indices[cursor++] = innerB;
            indices[cursor++] = innerA;
        }

        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SDL.RenderGeometry(renderer, IntPtr.Zero, vertices, vertices.Length, indices, indices.Length);
    }

    private static PointF[] CreateRoundRectPathPoints(RectangleF bounds, float radius)
    {
        radius = Math.Clamp(radius, 1.0f, Math.Min(bounds.Width, bounds.Height) / 2.0f);
        const int segmentsPerCorner = 12;
        List<PointF> points = new List<PointF>((segmentsPerCorner + 1) * 4);
        AddRoundRectCorner(points, bounds.Right - radius, bounds.Y + radius, radius, 270.0f, 360.0f, segmentsPerCorner);
        AddRoundRectCorner(points, bounds.Right - radius, bounds.Bottom - radius, radius, 0.0f, 90.0f, segmentsPerCorner);
        AddRoundRectCorner(points, bounds.X + radius, bounds.Bottom - radius, radius, 90.0f, 180.0f, segmentsPerCorner);
        AddRoundRectCorner(points, bounds.X + radius, bounds.Y + radius, radius, 180.0f, 270.0f, segmentsPerCorner);
        if (points.Count > 1 && DistanceSquared(points[0], points[^1]) <= 0.0001f)
        {
            points.RemoveAt(points.Count - 1);
        }

        return points.ToArray();
    }

    private static float DistanceSquared(PointF left, PointF right)
    {
        float dx = left.X - right.X;
        float dy = left.Y - right.Y;
        return (dx * dx) + (dy * dy);
    }

    private static void AddRoundRectCorner(
        List<PointF> points,
        float centerX,
        float centerY,
        float radius,
        float startDegrees,
        float endDegrees,
        int segments)
    {
        int startIndex = points.Count == 0 ? 0 : 1;
        for (int index = startIndex; index <= segments; index++)
        {
            float t = index / (float)segments;
            float angle = startDegrees + ((endDegrees - startDegrees) * t);
            double radians = DegreesToRadians(angle);
            points.Add(new PointF(
                centerX + ((float)Math.Cos(radians) * radius),
                centerY + ((float)Math.Sin(radians) * radius)));
        }
    }

    private static void DrawEllipseOutline(IntPtr renderer, RectangleF bounds, Color color, float opacity)
    {
        const int segments = 48;
        SDL.FPoint[] points = new SDL.FPoint[segments + 1];
        float cx = bounds.X + (bounds.Width / 2f);
        float cy = bounds.Y + (bounds.Height / 2f);
        float rx = Math.Max(1.0f, bounds.Width / 2f);
        float ry = Math.Max(1.0f, bounds.Height / 2f);

        for (int index = 0; index < segments; index++)
        {
            double angle = index * (Math.PI * 2.0) / segments;
            points[index] = new SDL.FPoint
            {
                X = cx + ((float)Math.Cos(angle) * rx),
                Y = cy + ((float)Math.Sin(angle) * ry)
            };
        }

        points[^1] = points[0];
        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SetDrawColor(renderer, ApplyOpacity(color, opacity));
        for (int index = 0; index < points.Length - 1; index++)
        {
            RenderClippedLine(
                renderer,
                points[index].X,
                points[index].Y,
                points[index + 1].X,
                points[index + 1].Y);
        }
    }

    private static void DrawTriangleOutline(IntPtr renderer, RectangleF bounds, Color color, float opacity)
    {
        SDL.FPoint[] points = CreateTrianglePoints(bounds);

        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        SetDrawColor(renderer, ApplyOpacity(color, opacity));
        SDL.RenderLines(renderer, points, points.Length);
    }

    private static SDL.FPoint[] CreateTrianglePoints(RectangleF bounds)
        =>
        [
            new SDL.FPoint { X = bounds.X + (bounds.Width / 2f), Y = bounds.Y },
            new SDL.FPoint { X = bounds.Right, Y = bounds.Bottom },
            new SDL.FPoint { X = bounds.X, Y = bounds.Bottom },
            new SDL.FPoint { X = bounds.X + (bounds.Width / 2f), Y = bounds.Y }
        ];

    private static void AppendArc(List<PointF> points, float cx, float cy, float radius, float startDeg, float endDeg)
    {
        const int segmentCount = 8;
        for (int index = 0; index <= segmentCount; index++)
        {
            float t = index / (float)segmentCount;
            float angle = startDeg + ((endDeg - startDeg) * t);
            double radians = angle * Math.PI / 180.0;
            points.Add(new PointF(
                cx + ((float)Math.Cos(radians) * radius),
                cy + ((float)Math.Sin(radians) * radius)));
        }
    }

    private static void DrawTexture(
        IntPtr renderer,
        IntPtr texture,
        PixelRect bounds,
        KHSceneParams sceneParams,
        bool rotationCenterSet,
        PointF rotationCenter,
        UiBlendMode blendMode)
    {
        if (texture == IntPtr.Zero)
        {
            return;
        }

        SDL.SetTextureBlendMode(texture, ToSdlBlendMode(blendMode));
        byte alpha = (byte)Math.Clamp(
            (int)Math.Round(Math.Clamp(sceneParams.Opacity, 0.0f, 1.0f) * 255.0f, MidpointRounding.AwayFromZero),
            0,
            255);
        SDL.SetTextureAlphaMod(texture, alpha);
        SDL.SetTextureScaleMode(texture, SDL.ScaleMode.Linear);

        SDL.FRect destination = new SDL.FRect
        {
            X = bounds.X,
            Y = bounds.Y,
            W = Math.Max(1, bounds.Width),
            H = Math.Max(1, bounds.Height)
        };

        bool hasProjectedRotation = Math.Abs(sceneParams.AngleX) > 0.01f ||
            Math.Abs(sceneParams.AngleY) > 0.01f;
        if (hasProjectedRotation)
        {
            DrawProjectedTexture(renderer, texture, destination, sceneParams, rotationCenterSet, rotationCenter);
            return;
        }

        bool flipHorizontally = ShouldFlipHorizontally(sceneParams.AngleY);
        bool hasRotation = Math.Abs(sceneParams.AngleZ) > 0.01f || rotationCenterSet;
        if (!flipHorizontally && !hasRotation)
        {
            SDL.RenderTexture(renderer, texture, IntPtr.Zero, ref destination);
            return;
        }

        SDL.FPoint rotationPivot = new SDL.FPoint
        {
            X = rotationCenterSet ? rotationCenter.X - destination.X : destination.W / 2.0f,
            Y = rotationCenterSet ? rotationCenter.Y - destination.Y : destination.H / 2.0f
        };

        SDL.FlipMode flipMode = flipHorizontally
            ? SDL.FlipMode.Horizontal
            : SDL.FlipMode.None;

        SDL.RenderTextureRotated(
            renderer,
            texture,
            IntPtr.Zero,
            ref destination,
            sceneParams.AngleZ,
            ref rotationPivot,
            flipMode);
    }

    private static RectangleF ApplySceneSize(PixelRect bounds, KHSceneParams sceneParams)
    {
        float width = sceneParams.SizeX > 0.01f ? sceneParams.SizeX : bounds.Width;
        float height = sceneParams.SizeY > 0.01f ? sceneParams.SizeY : bounds.Height;
        float centerX = Math.Abs(sceneParams.CenterX) > float.Epsilon
            ? sceneParams.CenterX
            : bounds.X + (bounds.Width / 2.0f);
        float centerY = Math.Abs(sceneParams.CenterY) > float.Epsilon
            ? sceneParams.CenterY
            : bounds.Y + (bounds.Height / 2.0f);

        return new RectangleF(
            centerX - (Math.Max(1.0f, width) / 2.0f),
            centerY - (Math.Max(1.0f, height) / 2.0f),
            Math.Max(1.0f, width),
            Math.Max(1.0f, height));
    }

    private static void DrawProjectedTexture(
        IntPtr renderer,
        IntPtr texture,
        SDL.FRect destination,
        KHSceneParams sceneParams,
        bool rotationCenterSet,
        PointF rotationCenter)
    {
        float pivotX = rotationCenterSet
            ? rotationCenter.X
            : destination.X + (destination.W / 2.0f);
        float pivotY = rotationCenterSet
            ? rotationCenter.Y
            : destination.Y + (destination.H / 2.0f);
        float largestDimension = Math.Max(destination.W, destination.H);
        largestDimension = Math.Max(largestDimension, Math.Max(sceneParams.SizeX, sceneParams.SizeY));
        bool hasProjectionReferenceSize = sceneParams.SizeZ > 0.01f;
        largestDimension = Math.Max(largestDimension, sceneParams.SizeZ);
        float cameraDistance = Math.Max(900.0f, largestDimension * (hasProjectionReferenceSize ? 1.8f : 2.2f));
        float worldDistance = cameraDistance + (sceneParams.CenterZ * 0.25f);
        SDL.FColor vertexColor = new SDL.FColor(1.0f, 1.0f, 1.0f, 1.0f);

        SDL.Vertex[] vertices =
        [
            CreateProjectedTextureVertex(
                destination.X,
                destination.Y,
                0.0f,
                0.0f,
                pivotX,
                pivotY,
                cameraDistance,
                worldDistance,
                sceneParams,
                vertexColor),
            CreateProjectedTextureVertex(
                destination.X + destination.W,
                destination.Y,
                1.0f,
                0.0f,
                pivotX,
                pivotY,
                cameraDistance,
                worldDistance,
                sceneParams,
                vertexColor),
            CreateProjectedTextureVertex(
                destination.X + destination.W,
                destination.Y + destination.H,
                1.0f,
                1.0f,
                pivotX,
                pivotY,
                cameraDistance,
                worldDistance,
                sceneParams,
                vertexColor),
            CreateProjectedTextureVertex(
                destination.X,
                destination.Y + destination.H,
                0.0f,
                1.0f,
                pivotX,
                pivotY,
                cameraDistance,
                worldDistance,
                sceneParams,
                vertexColor)
        ];
        int[] indices = [0, 1, 2, 0, 2, 3];
        SDL.RenderGeometry(renderer, texture, vertices, vertices.Length, indices, indices.Length);
    }

    private static SDL.Vertex CreateProjectedTextureVertex(
        float x,
        float y,
        float u,
        float v,
        float pivotX,
        float pivotY,
        float cameraDistance,
        float worldDistance,
        KHSceneParams sceneParams,
        SDL.FColor color)
    {
        SDL.FPoint point = ProjectTexturePoint(x, y, pivotX, pivotY, cameraDistance, worldDistance, sceneParams);
        return new SDL.Vertex
        {
            Position = point,
            Color = color,
            TexCoord = new SDL.FPoint { X = u, Y = v }
        };
    }

    private static SDL.FPoint ProjectTexturePoint(
        float screenX,
        float screenY,
        float pivotX,
        float pivotY,
        float cameraDistance,
        float worldDistance,
        KHSceneParams sceneParams)
    {
        float x = screenX - pivotX;
        float y = screenY - pivotY;
        float z = 0.0f;
        double angleX = DegreesToRadians(sceneParams.AngleX);
        double angleY = DegreesToRadians(sceneParams.AngleY);
        double angleZ = DegreesToRadians(sceneParams.AngleZ);

        float rotatedY = (float)((y * Math.Cos(angleX)) - (z * Math.Sin(angleX)));
        float rotatedZ = (float)((y * Math.Sin(angleX)) + (z * Math.Cos(angleX)));
        y = rotatedY;
        z = rotatedZ;

        float rotatedX = (float)((x * Math.Cos(angleY)) + (z * Math.Sin(angleY)));
        rotatedZ = (float)((-x * Math.Sin(angleY)) + (z * Math.Cos(angleY)));
        x = rotatedX;
        z = rotatedZ;

        rotatedX = (float)((x * Math.Cos(angleZ)) - (y * Math.Sin(angleZ)));
        rotatedY = (float)((x * Math.Sin(angleZ)) + (y * Math.Cos(angleZ)));
        x = rotatedX;
        y = rotatedY;

        float translatedZ = Math.Max(1.0f, worldDistance + z);
        float perspective = cameraDistance / translatedZ;
        return new SDL.FPoint
        {
            X = pivotX + (x * perspective),
            Y = pivotY + (y * perspective)
        };
    }

    private static void DrawScrollingTexture(
        IntPtr renderer,
        IntPtr texture,
        PixelRect viewport,
        KHSceneParams sceneParams,
        UiBlendMode blendMode,
        double scrollPositionX,
        double scrollPositionY)
    {
        if (texture == IntPtr.Zero || viewport.Width <= 0 || viewport.Height <= 0)
        {
            return;
        }

        SDL.SetTextureBlendMode(texture, ToSdlBlendMode(blendMode));
        byte alpha = (byte)Math.Clamp(
            (int)Math.Round(Math.Clamp(sceneParams.Opacity, 0.0f, 1.0f) * 255.0f, MidpointRounding.AwayFromZero),
            0,
            255);
        SDL.SetTextureAlphaMod(texture, alpha);
        SDL.SetTextureScaleMode(texture, SDL.ScaleMode.Linear);

        float tileWidth = Math.Max(1.0f, viewport.Width);
        float tileHeight = Math.Max(1.0f, viewport.Height);
        // Wrapped in double precision first; only the small in-tile offset becomes a float.
        float offsetX = (float)PositiveModulo(scrollPositionX, tileWidth);
        float offsetY = (float)PositiveModulo(scrollPositionY, tileHeight);
        float startX = viewport.X - offsetX;
        float startY = viewport.Y - offsetY;
        SDL.FColor vertexColor = ToSdlFColor(ApplyOpacity(Color.White, sceneParams.Opacity));
        int[] indices = [0, 1, 2, 0, 2, 3];

        SDL.SetRenderDrawBlendMode(renderer, SDL.BlendMode.Blend);
        for (float y = startY; y < viewport.Bottom; y += tileHeight)
        {
            float clippedTop = Math.Max(viewport.Top, y);
            float clippedBottom = Math.Min(viewport.Bottom, y + tileHeight);
            if (clippedBottom <= clippedTop)
            {
                continue;
            }

            for (float x = startX; x < viewport.Right; x += tileWidth)
            {
                float clippedLeft = Math.Max(viewport.Left, x);
                float clippedRight = Math.Min(viewport.Right, x + tileWidth);
                if (clippedRight <= clippedLeft)
                {
                    continue;
                }

                float u0 = (clippedLeft - x) / tileWidth;
                float u1 = (clippedRight - x) / tileWidth;
                float v0 = (clippedTop - y) / tileHeight;
                float v1 = (clippedBottom - y) / tileHeight;
                SDL.Vertex[] vertices =
                [
                    new SDL.Vertex
                    {
                        Position = new SDL.FPoint { X = clippedLeft, Y = clippedTop },
                        Color = vertexColor,
                        TexCoord = new SDL.FPoint { X = u0, Y = v0 }
                    },
                    new SDL.Vertex
                    {
                        Position = new SDL.FPoint { X = clippedRight, Y = clippedTop },
                        Color = vertexColor,
                        TexCoord = new SDL.FPoint { X = u1, Y = v0 }
                    },
                    new SDL.Vertex
                    {
                        Position = new SDL.FPoint { X = clippedRight, Y = clippedBottom },
                        Color = vertexColor,
                        TexCoord = new SDL.FPoint { X = u1, Y = v1 }
                    },
                    new SDL.Vertex
                    {
                        Position = new SDL.FPoint { X = clippedLeft, Y = clippedBottom },
                        Color = vertexColor,
                        TexCoord = new SDL.FPoint { X = u0, Y = v1 }
                    }
                ];

                SDL.RenderGeometry(renderer, texture, vertices, vertices.Length, indices, indices.Length);
            }
        }
    }

    private static double PositiveModulo(double value, double modulus)
    {
        if (modulus <= 0.0d)
        {
            return 0.0d;
        }

        double result = value % modulus;
        return result < 0.0d ? result + modulus : result;
    }

    private static float PositiveModulo(float value, float modulus)
    {
        if (modulus <= 0.0f)
        {
            return 0.0f;
        }

        float result = value % modulus;
        return result < 0.0f ? result + modulus : result;
    }

    private static SDL.BlendMode ToSdlBlendMode(UiBlendMode blendMode)
    {
        return blendMode switch
        {
            UiBlendMode.SourceAlpha => SDL.BlendMode.Blend,
            UiBlendMode.FixedAlpha => SDL.BlendMode.Blend,
            UiBlendMode.SolidAlpha => SDL.BlendMode.Blend,
            UiBlendMode.KeyAlpha => SDL.BlendMode.Blend,
            UiBlendMode.PixelAlpha => SDL.BlendMode.Blend,
            UiBlendMode.PulseAlpha => SDL.BlendMode.Add,
            UiBlendMode.External => SDL.BlendMode.Blend,
            _ => SDL.BlendMode.Blend
        };
    }

}
