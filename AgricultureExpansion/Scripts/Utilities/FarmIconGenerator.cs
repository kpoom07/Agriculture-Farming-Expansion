#nullable enable
using System;
using UnityEngine;

namespace AgricultureExpansion.Utilities
{
    public static class FarmIconGenerator
    {
        private static Sprite? _cachedLeafSprite;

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
