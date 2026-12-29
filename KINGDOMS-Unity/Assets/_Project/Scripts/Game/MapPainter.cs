using Kingdoms.Core;
using Kingdoms.World;
using UnityEngine;

namespace Kingdoms.Game
{
    /// <summary>Draws a land from above: for the small map and for the preview in the room.</summary>
    public static class MapPainter
    {
        /// <summary>Laid out as the camera sees the land at the start: -Z is up, -X is right.</summary>
        public static Texture2D Paint(ITerrain terrain, int size)
        {
            var pixels = new Color32[size * size];
            float half = (float)terrain.HalfSize;
            var land = terrain as ILandscape;
            RegionId theme = land?.Theme ?? RegionId.Aurenhold;
            float water = land != null && land.HasWater ? (float)land.WaterLevel : -0.95f;
            Palette(theme, out Color low, out Color high, out Color wood, out Color road, out Color sea);
            for (int j = 0; j < size; j += 1)
            {
                for (int i = 0; i < size; i += 1)
                {
                    float x = -((i + 0.5f) / size * 2 - 1) * half;
                    float z = ((j + 0.5f) / size * 2 - 1) * -half;
                    float height = (float)terrain.HeightAt(x, z);
                    float slope = (float)(terrain.HeightAt(x + 2, z) - terrain.HeightAt(x - 2, z)) * 0.11f + (float)(terrain.HeightAt(x, z + 2) - terrain.HeightAt(x, z - 2)) * 0.09f;
                    Color color = Color.Lerp(low, high, Mathf.InverseLerp(0, 9, height));
                    if (land != null)
                    {
                        color = Color.Lerp(color, wood, (float)land.WoodAt(x, z) * 0.85f);
                        color = Color.Lerp(color, road, 1 - Mathf.InverseLerp(1.4f, 3, (float)land.RoadDistance(x, z)));
                    }
                    color *= 1 + Mathf.Clamp(slope, -0.3f, 0.3f);
                    if (terrain.IsWater(x, z)) color = sea;
                    else if (height < water + 0.2f) color = Color.Lerp(color, sea, 0.55f);
                    color.a = 1;
                    pixels[j * size + i] = color;
                }
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Map", wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        /// <summary>Place on the drawn map, 0 to 1 from the upper left corner.</summary>
        public static Vector2 ToMap(ITerrain terrain, double x, double z)
        {
            float half = (float)terrain.HalfSize;
            return new Vector2(0.5f - (float)x / half / 2, 0.5f + (float)z / half / 2);
        }

        public static Vector2 ToWorld(ITerrain terrain, Vector2 map)
        {
            float half = (float)terrain.HalfSize;
            return new Vector2((0.5f - map.x) * 2 * half, (map.y - 0.5f) * 2 * half);
        }

        private static void Palette(RegionId theme, out Color low, out Color high, out Color wood, out Color road, out Color sea)
        {
            sea = new Color(0.16f, 0.3f, 0.36f);
            road = new Color(0.62f, 0.5f, 0.34f);
            switch (theme)
            {
                case RegionId.Varkhen:
                    low = new Color(0.72f, 0.77f, 0.83f);
                    high = new Color(0.9f, 0.93f, 0.97f);
                    wood = new Color(0.4f, 0.49f, 0.5f);
                    break;
                case RegionId.Thalmor:
                    low = new Color(0.56f, 0.57f, 0.34f);
                    high = new Color(0.72f, 0.66f, 0.46f);
                    wood = new Color(0.24f, 0.38f, 0.2f);
                    break;
                case RegionId.Eldraeth:
                    low = new Color(0.33f, 0.44f, 0.2f);
                    high = new Color(0.5f, 0.55f, 0.28f);
                    wood = new Color(0.46f, 0.42f, 0.14f);
                    break;
                case RegionId.Drakhmar:
                    low = new Color(0.29f, 0.26f, 0.25f);
                    high = new Color(0.45f, 0.38f, 0.34f);
                    wood = new Color(0.17f, 0.14f, 0.14f);
                    sea = new Color(0.88f, 0.34f, 0.08f);
                    break;
                default:
                    low = new Color(0.42f, 0.5f, 0.25f);
                    high = new Color(0.6f, 0.6f, 0.36f);
                    wood = new Color(0.17f, 0.3f, 0.13f);
                    break;
            }
        }
    }
}
