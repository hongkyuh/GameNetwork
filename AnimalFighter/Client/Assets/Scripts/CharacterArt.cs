namespace AnimalFighter.Client
{
    static class CharacterArt
    {
        public static readonly string[] Ids = { "fox", "rabbit", "turtle", "raccoon" };

        public static string Label(string id)
        {
            switch (id)
            {
                case "rabbit": return "토끼";
                case "turtle": return "거북";
                case "raccoon": return "너구리";
                default: return "여우";
            }
        }

        public static string Brief(string id)
        {
            switch (id)
            {
                case "rabbit": return "이동 속도 +10%";
                case "turtle": return "등껍질 방어";
                case "raccoon": return "획득 반경 2배";
                default: return "총알 속도 +10%";
            }
        }

        public static string Description(string id)
        {
            switch (id)
            {
                case "rabbit": return "이동 속도가 10% 빨라집니다. 가속 아이템과 함께 적용됩니다.";
                case "turtle": return "이동과 사격을 1초간 멈추면 다음 한 발의 피해가 10 줄어듭니다.";
                case "raccoon": return "아이템을 2배 더 먼 거리에서 주울 수 있습니다.";
                default: return "총알이 10% 더 빠릅니다. 서든데스에도 적용됩니다.";
            }
        }

        public static string[] Rows(string id)
        {
            switch (id)
            {
                case "rabbit": return Rabbit;
                case "turtle": return Turtle;
                case "raccoon": return Raccoon;
                default: return Fox;
            }
        }

        public static int Color(char pixel)
        {
            switch (pixel)
            {
                case '#': return 0x192B2B;
                case 'k': return 0x181C27;
                case 'o': return 0xF4863B;
                case 's': return 0xB54C29;
                case 'h': return 0xFFB457;
                case 'p': return 0xF78692;
                case 'w': return 0xFFF1CE;
                case 'm': return 0xC9C4BB;
                case 'v': return 0xB78DF0;
                case 'l': return 0xB2E37B;
                case 'g': return 0x7ACA78;
                case 't': return 0x399779;
                case 'd': return 0x235C57;
                case 'y': return 0xFFE187;
                case 'i': return 0xC88A4E;
                case 'a': return 0xA5B9C7;
                case 'b': return 0x48516A;
                default: return 0;
            }
        }

        private static readonly string[] Fox =
        {
            "..##............##..",
            "..#o#..........#o#..",
            "..#so#........#os#..",
            "..#spo########ops#..",
            "..#sppohoooohopps#..",
            "..#soooooooooooos#..",
            ".#soooooooooooooos#.",
            ".#ooooohoooohooooo#.",
            "#soooo#oooooo#oooos#",
            "#swooo#oooooo#ooows#",
            "#wwppowwwwwwwwoppww#",
            ".#wwwwwwwkkwwwwwww#.",
            "..##wwwwwwwwwwww##..",
            "....##swwwwwws##....",
            ".....#ooggggoo#.....",
            "....#oswwoowwso#....",
            "....#oswwwwwwso#....",
            ".....#oswwwwso#.....",
            ".....#ss####ss#.....",
            "......##....##......"
        };

        private static readonly string[] Rabbit =
        {
            ".....###....###.....",
            "....#www#..#www#....",
            "....#wpw#..#wpw#....",
            "....#wpw#..#wpw#....",
            "....#wpw#..#wpw#....",
            "....#wpw####wpw#....",
            "...#wwwwwwwwwwww#...",
            "..#wwwwwwwwwwwwww#..",
            "..#wwwwwwwwwwwwww#..",
            ".#wwww#wwwwww#wwww#.",
            ".#wwww#wwwwww#wwww#.",
            ".#wppwwwwppwwwwppw#.",
            "..#wwwwwwwwwwwwww#..",
            "...##mmwwwwwwmm##...",
            ".....#mmmmmmmm#.....",
            "....#mwvvvvvvwm#....",
            "....#wmwwwwwwmw#....",
            ".....#mwwwwwwm#.....",
            ".....#mm####mm#.....",
            "......##....##......"
        };

        private static readonly string[] Turtle =
        {
            "....................",
            "....................",
            ".......######.......",
            ".....##llllll##.....",
            "....#llggggggll#....",
            "...#lggggggggggl#...",
            "...#gggggggggggg#...",
            "..#ggg#gggggg#ggg#..",
            "..#lgg#gggggg#ggl#..",
            "..#ggggggyygggggg#..",
            "..#gpyyyyyyyyyypg#..",
            "...#yyyyykkyyyyy#...",
            "....##yyyyyyyy##....",
            "...#dt########td#...",
            "..#tdttdiyyidttdt#..",
            "..#ddtdiyyyyidtdd#..",
            ".#gg#tdyiyyiydt#gg#.",
            ".#gg#dtyyyyyytd#gg#.",
            "..##.#gg####gg#.##..",
            "......##....##......"
        };

        private static readonly string[] Raccoon =
        {
            "....................",
            "...###........###...",
            "..#bbb#......#bbb#..",
            "..#bpm########mpb#..",
            "..#bmpmaaaaaampmb#..",
            "..#bmaaaaaaaaaamb#..",
            "..#aaaaaaaaaaaaaa#..",
            ".#aaawwaaaaaawwaaa#.",
            ".#aabbbbaaaabbbbaa#.",
            "#abbbwkbbaabbkwbbba#",
            "#abbbkkbbwwbbkkbbba#",
            "#maabbbbwwwwbbbbaam#",
            ".#mmwwwwwkkwwwwwmm#.",
            "..##wwwwwwwwwww.###.",
            "....##aammmmaa##aab#",
            "....#baawwwwaab#bbb#",
            "....#babwwwwbab#aaa#",
            ".....#bawwwwab##bb#.",
            ".....#bb####bb####..",
            "......##....##......"
        };
    }
}
