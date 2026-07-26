using System;
using UnityEngine;

namespace CapySwarm.Editor.Import
{
    /// <summary>
    /// Shared anti-aliased primitive rasterizer for baking pictogram icons into an atlas cell.
    /// Coordinates passed to every primitive are cell-local, y-up, normalized to [-1, 1] and
    /// centered at the cell middle, so recipes read like ordinary math and are cell-size
    /// independent. The texture's Y already grows upward for the cells this draws into, so
    /// normalized-y-up maps straight to pixel-y-up with no flip.
    ///
    /// Every primitive blends source-over onto the existing cell pixel (read via
    /// <see cref="Texture2D.GetPixel(int, int)"/>, written via
    /// <see cref="Texture2D.SetPixel(int, int, Color)"/>), so outline-then-fill and overlapping
    /// shapes compose correctly. Edge anti-aliasing is coverage-based: each pixel is sampled on an
    /// NxN sub-grid and the inside fraction becomes that pixel's alpha.
    ///
    /// Callers own <see cref="Texture2D.Apply"/> — this class only writes pixels.
    /// </summary>
    internal static class IconRasterizer
    {
        private const int CoverageSamples = 3;

        // Outline treatment: outline is the same primitive drawn ~6% larger, near-black, before the fill.
        private const float OutlineScale = 1.06f;
        public static readonly Color32 OutlineColor = new Color32(0x20, 0x20, 0x20, 220);

        // ---- Primitives ---------------------------------------------------------------------

        public static void FillDisc(Texture2D tex, int originX, int originY, int size, float cx, float cy, float radius, Color32 color, bool outline = true)
        {
            if (outline)
            {
                Rasterize(tex, originX, originY, size, OutlineColor,
                    (nx, ny) => InsideDisc(nx, ny, cx, cy, radius * OutlineScale));
            }
            Rasterize(tex, originX, originY, size, color,
                (nx, ny) => InsideDisc(nx, ny, cx, cy, radius));
        }

        public static void FillRect(Texture2D tex, int originX, int originY, int size, float cx, float cy, float halfWidth, float halfHeight, Color32 color, bool outline = true)
        {
            if (outline)
            {
                Rasterize(tex, originX, originY, size, OutlineColor,
                    (nx, ny) => InsideRect(nx, ny, cx, cy, halfWidth * OutlineScale, halfHeight * OutlineScale));
            }
            Rasterize(tex, originX, originY, size, color,
                (nx, ny) => InsideRect(nx, ny, cx, cy, halfWidth, halfHeight));
        }

        public static void FillRoundedRect(Texture2D tex, int originX, int originY, int size, float cx, float cy, float halfWidth, float halfHeight, float cornerRadius, Color32 color, bool outline = true)
        {
            if (outline)
            {
                Rasterize(tex, originX, originY, size, OutlineColor,
                    (nx, ny) => InsideRoundedRect(nx, ny, cx, cy, halfWidth * OutlineScale, halfHeight * OutlineScale, cornerRadius * OutlineScale));
            }
            Rasterize(tex, originX, originY, size, color,
                (nx, ny) => InsideRoundedRect(nx, ny, cx, cy, halfWidth, halfHeight, cornerRadius));
        }

        public static void FillPolygon(Texture2D tex, int originX, int originY, int size, Vector2[] points, Color32 color, bool outline = true)
        {
            if (outline)
            {
                Vector2[] outlinePoints = ScaleFromCentroid(points, OutlineScale);
                Rasterize(tex, originX, originY, size, OutlineColor,
                    (nx, ny) => InsidePolygon(nx, ny, outlinePoints));
            }
            Rasterize(tex, originX, originY, size, color,
                (nx, ny) => InsidePolygon(nx, ny, points));
        }

        public static void FillTriangle(Texture2D tex, int originX, int originY, int size, Vector2 a, Vector2 b, Vector2 c, Color32 color, bool outline = true)
        {
            FillPolygon(tex, originX, originY, size, new[] { a, b, c }, color, outline);
        }

        public static void FillStar(Texture2D tex, int originX, int originY, int size, float cx, float cy, int points, float outerRadius, float innerRadius, Color32 color, float rotationDeg = 90f, bool outline = true)
        {
            int vertexCount = points * 2;
            var verts = new Vector2[vertexCount];
            float step = 360f / vertexCount;
            for (int i = 0; i < vertexCount; i++)
            {
                float angleRad = (rotationDeg + i * step) * Mathf.Deg2Rad;
                float r = (i % 2 == 0) ? outerRadius : innerRadius;
                verts[i] = new Vector2(cx + r * Mathf.Cos(angleRad), cy + r * Mathf.Sin(angleRad));
            }
            FillPolygon(tex, originX, originY, size, verts, color, outline);
        }

        public static void StrokeLine(Texture2D tex, int originX, int originY, int size, float x0, float y0, float x1, float y1, float thickness, Color32 color, bool outline = true)
        {
            if (outline)
            {
                Rasterize(tex, originX, originY, size, OutlineColor,
                    (nx, ny) => InsideStroke(nx, ny, x0, y0, x1, y1, thickness * OutlineScale));
            }
            Rasterize(tex, originX, originY, size, color,
                (nx, ny) => InsideStroke(nx, ny, x0, y0, x1, y1, thickness));
        }

        /// <summary>Arc ring: a stroked circle segment from startAngleDeg, sweeping sweepDeg (standard math convention: 0deg = +x, 90deg = +y, counter-clockwise).</summary>
        public static void Ring(Texture2D tex, int originX, int originY, int size, float cx, float cy, float radius, float thickness, float startAngleDeg, float sweepDeg, Color32 color, bool outline = true)
        {
            if (outline)
            {
                Rasterize(tex, originX, originY, size, OutlineColor,
                    (nx, ny) => InsideRing(nx, ny, cx, cy, radius * OutlineScale, thickness * OutlineScale, startAngleDeg, sweepDeg));
            }
            Rasterize(tex, originX, originY, size, color,
                (nx, ny) => InsideRing(nx, ny, cx, cy, radius, thickness, startAngleDeg, sweepDeg));
        }

        // ---- Inside tests (cell-local normalized space) --------------------------------------

        private static bool InsideDisc(float nx, float ny, float cx, float cy, float radius)
        {
            float dx = nx - cx;
            float dy = ny - cy;
            return dx * dx + dy * dy <= radius * radius;
        }

        private static bool InsideRect(float nx, float ny, float cx, float cy, float halfWidth, float halfHeight)
            => Mathf.Abs(nx - cx) <= halfWidth && Mathf.Abs(ny - cy) <= halfHeight;

        // Standard rounded-box SDF (Inigo Quilez form): shrink the box by the corner radius, then
        // add that radius back as a circular offset — avoids a branchy corner/edge/side case split.
        private static bool InsideRoundedRect(float nx, float ny, float cx, float cy, float halfWidth, float halfHeight, float cornerRadius)
        {
            float qx = Mathf.Abs(nx - cx) - (halfWidth - cornerRadius);
            float qy = Mathf.Abs(ny - cy) - (halfHeight - cornerRadius);
            float outsideX = Mathf.Max(qx, 0f);
            float outsideY = Mathf.Max(qy, 0f);
            float outsideDist = Mathf.Sqrt(outsideX * outsideX + outsideY * outsideY);
            float insideDist = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return outsideDist + insideDist - cornerRadius <= 0f;
        }

        // Even-odd ray-casting point-in-polygon test.
        private static bool InsidePolygon(float nx, float ny, Vector2[] points)
        {
            bool inside = false;
            for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
            {
                Vector2 pi = points[i];
                Vector2 pj = points[j];
                bool crosses = (pi.y > ny) != (pj.y > ny);
                if (crosses && nx < (pj.x - pi.x) * (ny - pi.y) / (pj.y - pi.y) + pi.x)
                    inside = !inside;
            }
            return inside;
        }

        private static bool InsideStroke(float nx, float ny, float x0, float y0, float x1, float y1, float thickness)
        {
            float dx = x1 - x0;
            float dy = y1 - y0;
            float lengthSq = dx * dx + dy * dy;
            float t = lengthSq > 0f ? Mathf.Clamp01(((nx - x0) * dx + (ny - y0) * dy) / lengthSq) : 0f;
            float closestX = x0 + t * dx;
            float closestY = y0 + t * dy;
            float ddx = nx - closestX;
            float ddy = ny - closestY;
            float halfThickness = thickness * 0.5f;
            return ddx * ddx + ddy * ddy <= halfThickness * halfThickness;
        }

        private static bool InsideRing(float nx, float ny, float cx, float cy, float radius, float thickness, float startAngleDeg, float sweepDeg)
        {
            float dx = nx - cx;
            float dy = ny - cy;
            float dist = Mathf.Sqrt(dx * dx + dy * dy);
            float halfThickness = thickness * 0.5f;
            if (dist < radius - halfThickness || dist > radius + halfThickness)
                return false;

            float angleDeg = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
            float relative = angleDeg - startAngleDeg;
            relative -= 360f * Mathf.Floor(relative / 360f); // normalize into [0, 360)
            return relative <= sweepDeg;
        }

        private static Vector2[] ScaleFromCentroid(Vector2[] points, float scale)
        {
            Vector2 centroid = Vector2.zero;
            for (int i = 0; i < points.Length; i++)
                centroid += points[i];
            centroid /= points.Length;

            var scaled = new Vector2[points.Length];
            for (int i = 0; i < points.Length; i++)
                scaled[i] = centroid + (points[i] - centroid) * scale;
            return scaled;
        }

        // ---- Coverage-AA rasterization core ---------------------------------------------------

        private static void Rasterize(Texture2D tex, int originX, int originY, int size, Color32 color, Func<float, float, bool> insideTest)
        {
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float coverage = SampleCoverage(x, y, size, insideTest);
                    if (coverage <= 0f)
                        continue;

                    BlendPixel(tex, originX + x, originY + y, color, coverage);
                }
            }
        }

        private static float SampleCoverage(int x, int y, int size, Func<float, float, bool> insideTest)
        {
            int inside = 0;
            for (int sy = 0; sy < CoverageSamples; sy++)
            {
                for (int sx = 0; sx < CoverageSamples; sx++)
                {
                    float samplePxX = x + (sx + 0.5f) / CoverageSamples;
                    float samplePxY = y + (sy + 0.5f) / CoverageSamples;
                    float nx = ToNormalized(samplePxX, size);
                    float ny = ToNormalized(samplePxY, size);
                    if (insideTest(nx, ny))
                        inside++;
                }
            }
            return inside / (float)(CoverageSamples * CoverageSamples);
        }

        private static float ToNormalized(float pixelCoord, int size)
            => (pixelCoord - size * 0.5f) / (size * 0.5f);

        // Source-over blend of an unpremultiplied color (coverage-scaled alpha) onto the existing
        // pixel, so repeated outline/fill/overlap draws into the same cell composite correctly.
        private static void BlendPixel(Texture2D tex, int px, int py, Color32 color, float coverage)
        {
            float srcAlpha = (color.a / 255f) * coverage;
            if (srcAlpha <= 0f)
                return;

            Color dst = tex.GetPixel(px, py);
            float outAlpha = srcAlpha + dst.a * (1f - srcAlpha);
            if (outAlpha <= 0f)
            {
                tex.SetPixel(px, py, new Color(0f, 0f, 0f, 0f));
                return;
            }

            float srcR = color.r / 255f;
            float srcG = color.g / 255f;
            float srcB = color.b / 255f;
            float dstWeight = dst.a * (1f - srcAlpha);
            Color blended = new Color(
                (srcR * srcAlpha + dst.r * dstWeight) / outAlpha,
                (srcG * srcAlpha + dst.g * dstWeight) / outAlpha,
                (srcB * srcAlpha + dst.b * dstWeight) / outAlpha,
                outAlpha);
            tex.SetPixel(px, py, blended);
        }
    }
}
