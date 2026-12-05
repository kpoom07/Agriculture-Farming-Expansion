#nullable enable
using System;
using UnityEngine;

namespace AgricultureExpansion.Utilities
{
    public static class FarmIconGenerator
    {
        private static Sprite? _cachedLeafSprite;
        private static Sprite? _cachedUniSprite;

        public static Sprite? GetOrCreateUniversitySprite()
        {
            if (_cachedUniSprite != null)
                return _cachedUniSprite;

            try
            {
                const int size = 64;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var bg = new Color32(218, 124, 28, 255);
                var cap = new Color32(255, 252, 244, 255);
                var tassel = new Color32(255, 214, 102, 255);

                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float nx = (x - 32f) / 28f;
                        float ny = (y - 32f) / 28f;
                        if (nx * nx + ny * ny > 1.0f)
                        {
                            tex.SetPixel(x, y, new Color32(0, 0, 0, 0));
                            continue;
                        }

                        // Mortarboard diamond top
                        bool isTop = (Math.Abs(nx) * 0.58f + Math.Abs(ny - 0.16f) * 1.15f) <= 0.48f;
                        // Cap base band
                        bool isBase = Math.Abs(nx) <= 0.34f && ny >= -0.34f && ny <= -0.02f;
                        // Tassel on right
                        bool isTassel = nx >= 0.44f && nx <= 0.56f && ny >= -0.38f && ny <= 0.14f;

                        tex.SetPixel(x, y, isTassel ? tassel : ((isTop || isBase) ? cap : bg));
                    }
                }

                tex.Apply();
                _cachedUniSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
                return _cachedUniSprite;
            }
            catch
            {
                return null;
            }
        }

        public static Sprite? GetOrCreateFarmSprite()
        {
            if (_cachedLeafSprite != null)
                return _cachedLeafSprite;

            try
            {
                const int size = 64;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var bg = new Color32(28, 92, 54, 255);
                var leaf = new Color32(118, 214, 96, 255);
                var vein = new Color32(220, 248, 200, 255);

                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float nx = (x - 32f) / 28f;
                        float ny = (y - 32f) / 28f;
                        float r2 = nx * nx + ny * ny;
                        if (r2 > 1.0f)
                        {
                            tex.SetPixel(x, y, new Color32(0, 0, 0, 0));
                            continue;
                        }

                        bool isLeaf = Math.Abs(nx + ny * 0.25f) < (0.55f - Math.Abs(ny) * 0.45f) && ny > -0.65f && ny < 0.72f;
                        bool isVein = Math.Abs(nx + ny * 0.25f) < 0.06f && ny > -0.70f && ny < 0.58f;
                        tex.SetPixel(x, y, isVein ? vein : (isLeaf ? leaf : bg));
                    }
                }

                tex.Apply();
                _cachedLeafSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
                return _cachedLeafSprite;
            }
            catch
            {
                return null;
            }
        }
    }
}
