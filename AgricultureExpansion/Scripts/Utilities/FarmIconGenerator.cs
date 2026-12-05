#nullable enable
using System;
using UnityEngine;

namespace AgricultureExpansion.Utilities
{
    /// <summary>
    /// Generates crisp 128x128 anti-aliased rounded-square (squircle) BizPhone app icons
    /// with subtle vertical gradients and clean pure-white flat glyphs matching Big Ambitions / RLO style.
    /// </summary>
    public static class FarmIconGenerator
    {
        private static Sprite? _cachedLeafSprite;
        private static Sprite? _cachedUniSprite;

        public static Sprite? GetOrCreateFarmSprite()
        {
            if (_cachedLeafSprite != null)
                return _cachedLeafSprite;

            try
            {
                // Emerald green rounded-square gradient + crisp white twin-leaf sprout glyph
                var topCol = new Color(0.18f, 0.72f, 0.42f, 1f);
                var botCol = new Color(0.11f, 0.50f, 0.28f, 1f);
                _cachedLeafSprite = BuildRoundedSquareIcon("AGRI_FarmAppIcon", topCol, botCol, (nx, ny) =>
                {
                    // Vertical stem (x near 0, y from -0.46 to 0.08)
                    float stemDist = SdSegment(nx, ny, 0f, -0.46f, 0f, 0.12f) - 0.048f;

                    // Small soil/base arc under stem
                    float baseDist = SdSegment(nx, ny, -0.24f, -0.46f, 0.24f, -0.46f) - 0.042f;

                    // Right leaf (tilted oval)
                    float rx = (nx - 0.22f) * 0.78f + (ny - 0.14f) * 0.62f;
                    float ry = -(nx - 0.22f) * 0.62f + (ny - 0.14f) * 0.78f;
                    float rightLeaf = (rx * rx) / (0.28f * 0.28f) + (ry * ry) / (0.14f * 0.14f) - 1.0f;
                    float rightDist = rightLeaf * 0.14f;

                    // Left leaf (mirrored tilted oval, slightly lower)
                    float lx = (-nx - 0.21f) * 0.80f + (ny - 0.02f) * 0.60f;
                    float ly = -(-nx - 0.21f) * 0.60f + (ny - 0.02f) * 0.80f;
                    float leftLeaf = (lx * lx) / (0.25f * 0.25f) + (ly * ly) / (0.13f * 0.13f) - 1.0f;
                    float leftDist = leftLeaf * 0.13f;

                    // Top center bud leaf
                    float tx = nx;
                    float ty = ny - 0.30f;
                    float topLeaf = (tx * tx) / (0.12f * 0.12f) + (ty * ty) / (0.20f * 0.20f) - 1.0f;
                    float topDist = topLeaf * 0.12f;

                    return Math.Min(Math.Min(stemDist, baseDist), Math.Min(Math.Min(rightDist, leftDist), topDist));
                });
                return _cachedLeafSprite;
            }
            catch
            {
                return null;
            }
        }

        public static Sprite? GetOrCreateUniversitySprite()
        {
            if (_cachedUniSprite != null)
                return _cachedUniSprite;

            try
            {
                // Warm amber-gold rounded-square gradient (matching RLO College icon!) + crisp white mortarboard cap
                var topCol = new Color(0.84f, 0.58f, 0.20f, 1f);
                var botCol = new Color(0.67f, 0.43f, 0.13f, 1f);
                _cachedUniSprite = BuildRoundedSquareIcon("AGRI_UniAppIcon", topCol, botCol, (nx, ny) =>
                {
                    // 1. Mortarboard diamond top centered at (0, 0.14)
                    float dx = Math.Abs(nx) / 0.54f;
                    float dy = Math.Abs(ny - 0.14f) / 0.26f;
                    float diamondDist = (dx + dy - 1.0f) * 0.24f;

                    // 2. Cap crown / lower bowl under the diamond (curved bottom)
                    float bx = Math.Abs(nx) - 0.30f;
                    float capTop = ny - 0.02f;
                    float capBot = -(ny + 0.24f - 0.14f * (nx * nx / (0.30f * 0.30f)));
                    float capDist = Math.Max(bx, Math.Max(capTop, capBot));
                    // Narrow gap between diamond and cap bowl for crisp RLO-like silhouette
                    float gapMask = Math.Max(Math.Abs(nx) - 0.36f, Math.Abs(ny - (-0.01f)) - 0.035f);
                    if (gapMask < 0f) capDist = Math.Max(capDist, -gapMask);

                    // 3. Tassel hanging cleanly on the right side
                    float tasselLine = SdSegment(nx, ny, 0.45f, 0.11f, 0.45f, -0.22f) - 0.036f;

                    return Math.Min(diamondDist, Math.Min(capDist, tasselLine));
                });
                return _cachedUniSprite;
            }
            catch
            {
                return null;
            }
        }

        private static Sprite BuildRoundedSquareIcon(string name, Color topColor, Color bottomColor, Func<float, float, float> glyphSdf)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = name
            };

            float half = (size - 1) * 0.5f;
            float cornerRadius = size * 0.23f;
            float boxHalf = half - 2.0f;
            var pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float tGrad = y / (float)(size - 1);
                Color bg = Color.Lerp(bottomColor, topColor, tGrad);

                for (int x = 0; x < size; x++)
                {
                    // Rounded-square SDF
                    float qx = Mathf.Abs(x - half) - (boxHalf - cornerRadius);
                    float qy = Mathf.Abs(y - half) - (boxHalf - cornerRadius);
                    float boxDist = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f))
                                    + Mathf.Min(Mathf.Max(qx, qy), 0f) - cornerRadius;
                    float bgAlpha = Mathf.Clamp01(0.5f - boxDist);

                    if (bgAlpha <= 0.001f)
                    {
                        pixels[y * size + x] = new Color(0f, 0f, 0f, 0f);
                        continue;
                    }

                    // Normalized [-1, 1] coordinates inside icon
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float gDist = glyphSdf(nx, ny);
                    float glyphAlpha = Mathf.Clamp01(0.5f - gDist * (size * 0.36f));

                    Color finalCol = Color.Lerp(bg, Color.white, glyphAlpha);
                    finalCol.a = bgAlpha;
                    pixels[y * size + x] = finalCol;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static float SdSegment(float px, float py, float ax, float ay, float bx, float by)
        {
            float pax = px - ax, pay = py - ay;
            float bax = bx - ax, bay = by - ay;
            float denom = bax * bax + bay * bay;
            float h = denom > 1e-6f ? Mathf.Clamp01((pax * bax + pay * bay) / denom) : 0f;
            float dx = pax - bax * h;
            float dy = pay - bay * h;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }
    }
}
