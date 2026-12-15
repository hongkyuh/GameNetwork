using System;

namespace AnimalFighter.Client
{
    static class FieldArt
    {
        public const string Storm = "zone";
        public static readonly int[] Radii = { 12, 10, 8, 6, 4, 2 };

        // 기존 RGB 타일은 불투명하고, 자기장만 상위 8비트로 투명도를 지정한다.
        public static byte Alpha(int color) => (byte)((color >> 24) == 0 ? 255 : color >> 24);

        public static string StormLabel(float radius, int remaining, bool outside)
        {
            if (outside) return "자기장 밖   초당 체력 5 감소";
            if (radius <= 2) return "최종 안전 구역   반경 2칸";
            return $"안전 반경 {radius:0}칸   {(remaining - 1) % 10 + 1}초 뒤 축소";
        }

        public static int[,] Grassland()
        {
            var art = new int[400, 240];
            var random = new Random(163);
            int[] shades = { 0x487754, 0x508359, 0x598F5E, 0x659961, 0x70A365 };
            for (int y = 0; y < 240; y += 8)
            for (int x = 0; x < 400; x += 8)
            {
                double ridge = Math.Sin(x * .048 + Math.Cos(y * .072)) + Math.Cos(y * .046 + x * .024);
                int index = (int)Math.Round(2 + ridge * .78 + random.NextDouble() - .5);
                int color = shades[Math.Max(0, Math.Min(shades.Length - 1, index))];
                for (int j = y; j < y + 8; j++)
                for (int i = x; i < x + 8; i++) art[i, j] = color;
            }
            for (int n = 0; n < 1800; n++)
            {
                int x = random.Next(1, 397), y = random.Next(3, 239);
                art[x, y] = art[x + 1, y] = 0x376749;
                art[x, y - 1] = art[x + 2, y - 2] = 0x91B96C;
                if (n % 29 == 0)
                {
                    art[x, y - 2] = art[x + 1, y - 3] = art[x + 2, y - 2] = 0xF4E6FC;
                    art[x + 1, y - 2] = 0xE9BC68;
                }
            }
            return art;
        }

        public static int[,] StormRing(int radius)
        {
            var art = new int[400, 240];
            var random = new Random(114);
            for (int y = 0; y < 240; y++)
            for (int x = 0; x < 400; x++)
            {
                double dx = x - 199.5, dy = y - 119.5;
                double d = Math.Sqrt(dx * dx + dy * dy) - radius * 20;
                if (d < 0)
                {
                    // 다음 안전 구역 경계는 점선으로 미리 표시한다.
                    if (radius > 2 && Math.Abs(d + 40) < .9 && Math.Cos(32 * Math.Atan2(dy, dx)) > .15)
                        art[x, y] = 0xF5E1FF;
                    continue;
                }
                int alpha = Math.Min(180, 120 + (int)d);
                art[x, y] = d < 2 ? 0xF5E9FF : d < 6 ? 0xB695FF : d < 10 ? 0x8458BC :
                    random.Next(220) == 0 ? 0xC59DF9 : (alpha << 24) | 0x481A89;
            }
            foreach (var p in new[] { (19, 38), (365, 176), (32, 184), (370, 30), (110, 20), (295, 195) })
            {
                int dx = p.Item1 - 200, dy = p.Item2 - 120;
                if (dx * dx + dy * dy < (radius * 20 + 30) * (radius * 20 + 30)) continue;
                for (int j = 0; j < 23; j++)
                {
                    int x = p.Item1 + (j > 10 ? 7 : 0) - j / 2;
                    for (int i = -2; i <= 2; i++) art[x + i, p.Item2 + j] = Math.Abs(i) == 2 ? 0x986BEC : 0xF7E7FF;
                }
                for (int i = -5; i <= 3; i++) art[p.Item1 + i, p.Item2 + 10] = 0xF7E7FF;
            }
            return art;
        }
    }
}
