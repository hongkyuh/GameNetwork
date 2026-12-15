using System;

namespace AnimalFighter.Client
{
    static class IceArt
    {
        public const string MapId = "ice";
        public static readonly IceView Preview = new IceView
        {
            BrokenMask = (1 << 0) | (1 << 4) | (1 << 10) | (1 << 14),
            Cracking = 5, Warning = 2
        };

        static void Rect(int[,] image, int x, int y, int w, int h, int color)
        {
            for (int i = x; i < x + w; i++)
            for (int j = y; j < y + h; j++)
                image[i, j] = color;
        }

        public static int[,] Water()
        {
            var art = new int[400, 240];
            var random = new Random(422);
            Rect(art, 0, 0, 400, 240, 0x153F63);
            for (int i = 0; i < 660; i++)
            {
                int x = random.Next(380), y = random.Next(236);
                int color = i % 3 == 0 ? 0x24648A : 0x1C5075;
                Rect(art, x, y, random.Next(5, 18), 2, color);
                if (i % 5 == 0) Rect(art, x + 5, y + 2, 6, 1, 0x357EA0);
            }
            return art;
        }

        public static int[,] Tile(int variant)
        {
            var tile = new int[80, 80];
            var random = new Random(38 + variant);
            bool warning = variant >= 3;
            int rim = warning ? 0xF06038 : 0xD4F9FF;
            int face = warning ? (variant == 3 ? 0xFFC971 : 0xFF9860) :
                variant == 0 ? 0x85CFE2 : variant == 1 ? 0x98DBE9 : 0x91D6E8;
            Rect(tile, 4, 7, 72, 72, 0x327EAF);
            Rect(tile, 1, 5, 78, 69, 0x4A9FBE);
            Rect(tile, 2, 4, 76, 67, rim);
            Rect(tile, 5, 1, 70, 73, rim);
            Rect(tile, 4, 6, 72, 62, face);
            Rect(tile, 7, 4, 66, 67, face);
            for (int n = 0; n < 14; n++)
                Rect(tile, random.Next(8, 60), random.Next(8, 65), random.Next(3, 13), 2, warning ? 0xFFE1A6 : 0xB6E9F2);
            for (int i = 0; i < 14; i++)
            {
                Rect(tile, 9 + i, 23 - i, 4, 2, rim);
                if (i < 8) Rect(tile, 18 + i, 22 - i, 2, 1, rim);
            }
            if (!warning) return tile;

            void Crack(params int[] points)
            {
                for (int k = 2; k < points.Length; k += 2)
                {
                    int x = points[k - 2], y = points[k - 1];
                    int dx = points[k] - x, dy = points[k + 1] - y;
                    int steps = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    for (int t = 0; t <= steps; t++)
                        Rect(tile, x + dx * t / steps, y + dy * t / steps, 3, 3, 0x943C33);
                }
            }
            Crack(9, 3, 21, 24, 18, 35, 33, 44, 18, 55, 15, 72);
            Crack(58, 2, 55, 13, 37, 25, 49, 43, 65, 54, 60, 71);
            Crack(3, 52, 18, 35, 30, 31);
            Crack(75, 20, 62, 36, 50, 38);
            Rect(tile, 26, 18, 28, 39, 0x802934);
            Rect(tile, 29, 21, 22, 33, 0xE8412F);
            Rect(tile, 37, 25, 6, 15, 0xFFF7D6);
            Rect(tile, 37, 44, 6, 6, 0xFFF7D6);
            return tile;
        }
    }
}
