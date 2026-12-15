using System;
using System.Collections.Generic;

namespace AnimalFighter.Client
{
    static class RailwayArt
    {
        public const string MapId = "train";
        const int Ink = 0x18282D, Steel = 0x536774, Light = 0xB4C6C7;
        public const int CarKinds = 5;
        public static readonly TrainView Preview = new TrainView { Front = 5, Rear = -75, HalfHeight = .8f };

        public static IEnumerable<(int Kind, float Left, float Width)> Cars(TrainView train)
        {
            const int count = 16;
            float width = (train.Front - train.Rear) / count;
            for (int i = 0; i < count; i++)
            {
                float left = train.Front - (i + 1) * width;
                if (left >= 10) continue;
                if (left + width <= -10) break;
                int kind = i == 0 ? 0 : i == count - 1 ? 4 : 1 + (i - 1) % 3;
                yield return (kind, left, width);
            }
        }

        // 왼쪽 위가 원점이고 색이 0인 픽셀은 투명하다.
        static void Rect(int[,] art, int x, int y, int w, int h, int color)
        {
            for (int j = y; j < y + h; j++)
            for (int i = x; i < x + w; i++)
                art[i, j] = color;
        }

        public static int[,] Yard()
        {
            var art = new int[400, 240];
            var random = new Random(932);
            int[] soil = { 0xAC7950, 0xB17F53, 0xB68254, 0xAF7C51 };
            for (int y = 0; y < 240; y += 8)
            for (int x = 0; x < 400; x += 8)
                Rect(art, x, y, 8, 8, soil[random.Next(soil.Length)]);
            for (int i = 0; i < 2900; i++)
                Rect(art, random.Next(396), random.Next(239), random.Next(1, 4), 1,
                    i % 4 == 0 ? 0xD6A46C : 0x976844);
            for (int i = 0; i < 88; i++)
            {
                int x = random.Next(5, 392), y = random.Next(7, 234);
                Rect(art, x, y, 5, 1, 0x72563E);
                Rect(art, x, y - 2, 2, 2, 0x7C853C);
                Rect(art, x + 3, y - 3, 1, 3, 0xD3B954);
            }
            for (int x = 0; x < 400; x += 8)
                Rect(art, x, 96 + random.Next(4), 8, 43 + random.Next(4), 0x665B50);
            for (int i = 0; i < 1700; i++)
                Rect(art, random.Next(398), random.Next(100, 139), 2, 2, i % 2 == 0 ? 0x807264 : 0x504944);
            for (int x = 2; x < 400; x += 10)
            {
                Rect(art, x, 102, 6, 36, 0x382F2C);
                Rect(art, x + 1, 103, 4, 33, 0x936145);
                Rect(art, x + 1, 103, 1, 33, 0xBE8353);
            }
            foreach (int y in new[] { 108, 128 })
            {
                Rect(art, 0, y - 1, 400, 6, Ink);
                Rect(art, 0, y, 400, 3, Steel);
                Rect(art, 0, y, 400, 1, Light);
                for (int x = 4; x < 400; x += 10) Rect(art, x, y + 2, 2, 2, 0x90A4A7);
            }
            foreach (int y in new[] { 92, 145 })
            for (int x = 0; x < 400; x += 12)
                Rect(art, x, y, 4, 2, 0xFFCA63);
            return art;
        }

        public static int[,] WarningLane()
        {
            var art = new int[400, 50];
            Rect(art, 0, 0, 400, 2, 0xFF4B3B);
            Rect(art, 0, 48, 400, 2, 0xFF4B3B);
            for (int x = 12; x < 392; x += 32)
            for (int j = 0; j < 7; j++)
            {
                Rect(art, x + j, 18 + j, 4, 2, 0xFFE6B3);
                Rect(art, x + j, 30 - j, 4, 2, 0xFFE6B3);
            }
            return art;
        }

        public static int[,] Car(int kind)
        {
            var art = new int[100, 32];
            int[] body = { 0xBC382C, 0x277677, 0xAF542C, 0x485D7E, 0xB93E2E };
            int[] trim = { 0xFA7545, 0x66B8AA, 0xE4894D, 0x8099BC, 0xF47148 };
            int paint = body[kind], edge = trim[kind];
            Rect(art, 0, 12, 100, 8, Ink);
            Rect(art, 0, 13, 100, 2, Steel);
            Rect(art, 3, 2, 94, 28, Ink);
            Rect(art, 5, 0, 90, 32, Ink);
            Rect(art, 5, 3, 90, 25, paint);
            Rect(art, 6, 2, 88, 3, edge);
            Rect(art, 6, 25, 88, 2, 0xF9C972);
            foreach (int x in new[] { 10, 77 })
            {
                Rect(art, x, 28, 14, 3, Steel);
                Rect(art, x + 3, 29, 8, 2, Ink);
            }
            if (kind == 0)
            {
                // 기관차의 통풍구와 운전실
                Rect(art, 8, 6, 47, 17, Ink);
                for (int x = 10; x < 53; x += 4)
                    Rect(art, x, 8, 2, 13, Steel);
                Rect(art, 58, 2, 28, 24, Ink);
                Rect(art, 60, 3, 16, 21, 0xFFD47C);
                Rect(art, 62, 5, 12, 17, 0xF7AB43);
                foreach (int y in new[] { 4, 15 })
                {
                    Rect(art, 78, y, 6, 9, 0x337D94);
                    Rect(art, 79, y, 4, 3, 0xA1E3E3);
                }
                foreach (int y in new[] { 4, 21 })
                {
                    Rect(art, 90, y, 8, 7, Ink);
                    Rect(art, 92, y + 1, 6, 5, 0xFFB931);
                    Rect(art, 94, y + 2, 6, 3, 0xFFF6C5);
                }
                for (int y = 11; y <= 19; y += 4) Rect(art, 88, y, 8, 2, Ink);
            }
            else
            {
                for (int x = 11; x < 92; x += 7)
                {
                    Rect(art, x, 6, 3, 17, Ink);
                    Rect(art, x, 6, 2, 17, edge);
                }
                Rect(art, 39, 8, 22, 13, Ink);
                Rect(art, 40, 9, 20, 11, 0xF6D191);
                for (int x = 43; x <= 53; x += 5)
                for (int i = 0; i < 6; i++)
                    Rect(art, x + i / 2, 12 + i, 2, 1, paint);
                if (kind == 4)
                    foreach (int y in new[] { 5, 21 }) Rect(art, 2, y, 5, 5, 0xFF6243);
            }
            return art;
        }
    }
}
