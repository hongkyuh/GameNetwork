using System;

namespace AnimalFighter.Client
{
    static class FieldArt
    {
        public const string Storm = "zone";

        public static bool Outside(Player player, float radius) =>
            player?.Alive == true && (radius == 0 || player.X * player.X + player.Y * player.Y > radius * radius);

        public static string StormLabel(float radius, int remaining, bool outside)
        {
            if (radius == 0) return "안전 구역 없음   초당 체력 5 감소";
            if (outside) return "자기장 밖   초당 체력 5 감소";
            double shown = Math.Ceiling(radius * 10) / 10;
            return $"안전 반경 {shown:0.0}칸   {remaining - 5}초 뒤 소멸";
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

    }

    sealed class StormLayer
    {
        public const int Width = 400, Height = 240;
        const int Opaque = 255 << 24;
        public readonly int[] Pixels = new int[Width * Height];
        readonly float[] distance = new float[Width * Height];
        readonly int[] fog = new int[Width * Height];
        float previous = -1;

        public StormLayer()
        {
            // 번개와 안개 무늬는 고정하고, 원의 중심에서 각 픽셀까지 거리는 한 번만 계산한다.
            var random = new Random(114);
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                float dx = x + .5f - Width / 2, dy = y + .5f - Height / 2;
                int index = y * Width + x;
                distance[index] = (float)Math.Sqrt(dx * dx + dy * dy);
                fog[index] = random.Next(220) == 0 ? Opaque | 0xC59DF9 : (166 << 24) | 0x481A89;
            }
            foreach (var p in new[] { (19, 38), (365, 176), (32, 184), (370, 30), (110, 20), (295, 195) })
            {
                for (int j = 0; j < 23; j++)
                {
                    int x = p.Item1 + (j > 10 ? 7 : 0) - j / 2;
                    for (int i = -2; i <= 2; i++)
                        fog[(p.Item2 + j) * Width + x + i] = Opaque | (Math.Abs(i) == 2 ? 0x986BEC : 0xF7E7FF);
                }
                for (int i = -5; i <= 3; i++) fog[(p.Item2 + 10) * Width + p.Item1 + i] = Opaque | 0xF7E7FF;
            }
        }

        public bool Update(float radius)
        {
            if (radius == previous) return false;
            previous = radius;
            if (radius <= 0)
            {
                Array.Copy(fog, Pixels, fog.Length);
                return true;
            }

            float r = radius * (Width / 20f);
            float rim = Math.Min(10f, r);
            for (int i = 0; i < Pixels.Length; i++)
            {
                float d = distance[i] - r;
                if (d >= rim) Pixels[i] = fog[i];
                else if (d <= -.5f) Pixels[i] = 0;
                else if (d < .5f) Pixels[i] = (int)((d + .5f) * 255) << 24 | 0xF5E9FF;
                else if (d < rim * .2f) Pixels[i] = Opaque | 0xF5E9FF;
                else if (d < rim * .6f) Pixels[i] = Opaque | 0xB695FF;
                else Pixels[i] = Opaque | 0x8458BC;
            }
            return true;
        }
    }
}
