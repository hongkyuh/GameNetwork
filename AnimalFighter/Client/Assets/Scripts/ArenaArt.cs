using UnityEngine;

namespace AnimalFighter.Client
{
    static class ArenaArt
    {
        internal static readonly Color Ink = Tint(0x102522), Night = Tint(0x142E29), Pine = Tint(0x214139), Moss = Tint(0x506E53), Cream = Tint(0xFAE8B3), Fog = Tint(0xB8CAB4), Honey = Tint(0xFFB84B), Leaf = Tint(0xAFDB80);
        internal static Color PlayerColor(int slot) => Tint(ArenaTiles.PlayerColor(slot));
        public static Color Tint(int n) => new Color32((byte)(n >> 16), (byte)(n >> 8), (byte)n, 255);

        public static Texture2D Tile(string[] rows) => Sprite(rows, pixel => ArenaTiles.Color(pixel), false);

        public static Texture2D PixelImage(int[,] pixels)
        {
            int w = pixels.GetLength(0), h = pixels.GetLength(1);
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var colors = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int c = pixels[x, y];
                if (c != 0) colors[(h - y - 1) * w + x] = new Color32((byte)(c >> 16), (byte)(c >> 8), (byte)c, FieldArt.Alpha(c));
            }
            texture.SetPixels32(colors);
            texture.filterMode = FilterMode.Point;
            texture.Apply(false, true);
            return texture;
        }

        public static Texture2D CharacterSprite(string id, bool hit = false) =>
            Sprite(CharacterArt.Rows(id), CharacterArt.Color, hit);

        static Texture2D Sprite(string[] rows, System.Func<char, int> palette, bool hit)
        {
            var texture = new Texture2D(rows[0].Length, rows.Length, TextureFormat.RGBA32, false);
            for (int y = 0; y < rows.Length; y++)
                for (int x = 0; x < rows[y].Length; x++)
                {
                    char pixel = rows[y][x];
                    Color color = pixel == '.' ? Color.clear : Tint(palette(pixel));
                    if (hit && pixel != '.')
                        color = Color.Lerp(color, Color.white, .68f);
                    texture.SetPixel(x, texture.height - 1 - y, color);
                }
            texture.filterMode = FilterMode.Point;
            texture.Apply(false, true);
            return texture;
        }

        public static Texture2D GuardRing()
        {
            const int side = 32;
            var tex = new Texture2D(side, side, TextureFormat.RGBA32, false);
            for (int y = 0; y < side; y++)
                for (int x = 0; x < side; x++)
                {
                    float r = new Vector2(x - 15.5f, y - 15.5f).magnitude;
                    var color = Color.clear;
                    if (r >= 13.5f && r < 15.5f)
                        color = r < 14.5f ? Tint(0x438B84) : Tint(0xA2FFE3);
                    tex.SetPixel(x, y, color);
                }

            tex.filterMode = FilterMode.Point;
            tex.Apply(false, true);
            return tex;
        }

        public static Texture2D Meadow()
        {
            const int w = 320, h = 192;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var rng = new System.Random(132);
            var colors = new[]
            {
                Tint(0x67865A),
                Tint(0x6B8B5E),
                Tint(0x638458),
                Tint(0x628154)
            };
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float stream = Mathf.Sin(x * .024f + y * .023f);
                    int patch = Mathf.FloorToInt((Mathf.PerlinNoise(x / 56f, y / 44f)) * 8);
                    Color c = colors[patch % colors.Length];
                    if (Mathf.Abs(y - h * .50f - stream * 28f) < 15 + 3 * stream)
                        c = Tint(0x9D9B68);
                    if (x % 16 == 0 || y % 16 == 0)
                        c = Color.Lerp(c, Ink, .045f);
                    if (x < 4 || y < 4 || x >= w - 4 || y >= h - 4)
                        c = Tint(0x4E6B49);
                    pixels[y * w + x] = c;
                }

            for (int i = 0; i < 1600; i++)
            {
                int x = rng.Next(5, w - 5), y = rng.Next(5, h - 5);
                int offset = y * w + x;
                Color c = pixels[offset];
                pixels[offset] = Color.Lerp(c, Ink, .15f);
                pixels[offset + 1 + w] = Color.Lerp(c, Cream, .18f);
                if (i % 13 == 0)
                    pixels[offset + 2 + 2 * w] = Cream;
            }

            tex.SetPixels32(pixels);
            tex.filterMode = FilterMode.Point;
            tex.Apply();
            return tex;
        }

        public static void Box(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }
}
