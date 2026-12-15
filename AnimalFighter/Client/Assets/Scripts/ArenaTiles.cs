namespace AnimalFighter.Client
{
    static class ArenaTiles
    {
        public static readonly string[] LocalArrow =
        {
            "------------",
            "-yyyyyyyyyy-",
            ".-yyyyyyyy-.",
            "..-yyyyyy-..",
            "...-yyyy-...",
            "....-yy-....",
            ".....--....."
        };

        public static int PlayerColor(int slot)
        {
            switch (slot)
            {
                case 1: return 0xFF886F;
                case 2: return 0x74DDFF;
                case 3: return 0xA6E784;
                case 4: return 0xD4A6FF;
                default: return 0xFCEEC9;
            }
        }

        // 캐릭터와 같은 20칸 크기로 만들어 피격 중에도 목도리 색을 유지한다.
        public static string[] Scarf(int slot)
        {
            var rows = new string[20];
            for (int y = 0; y < rows.Length; y++) rows[y] = "....................";
            char color = (char)('0' + slot);
            rows[14] = ".....----------.....";
            rows[15] = ".....-@@@@@@@@---...".Replace('@', color);
            rows[16] = ".....-@@@@@@@@@@@-..".Replace('@', color);
            rows[17] = "......--------@@@-..".Replace('@', color);
            rows[18] = "..............---...";
            return rows;
        }

        public static readonly string[] Crate =
        {
            "################",
            "#HWWWWWWWWWWWWH#",
            "#WbbbbbbbbbbbbW#",
            "#WbWWbbccbbWWbW#",
            "#WbcWWbccbWWcbW#",
            "#WbcbWWccWWbcbW#",
            "#WbcbbWWWWbbcbW#",
            "#WbcccHWWbcccbW#",
            "#WbcccWWWWcccbW#",
            "#WbcbWWccWWbcbW#",
            "#WbcWWbccbWWcbW#",
            "#WbWWbbccbbWWbW#",
            "#WbbbbbbbbbbbbW#",
            "#HWWWWWWWWWWWWH#",
            "#bbbbbbbbbbbbbb#",
            "################"
        };

        private static readonly string[] Heal = Badge('r',
            "   ++++   ",
            "   ++++   ",
            "   ++++   ",
            "++++++++++",
            "++++++++++",
            "++++++++++",
            "++++++++++",
            "   ++++   ",
            "   ++++   ",
            "   ++++   ");
        private static readonly string[] Speed = Badge('t',
            "          ",
            "++   ++   ",
            "+++  +++  ",
            " +++  +++ ",
            "  +++  +++",
            "  +++  +++",
            " +++  +++ ",
            "+++  +++  ",
            "++   ++   ",
            "          ");
        private static readonly string[] Rapid = Badge('y',
            "     ++++ ",
            "    ++++  ",
            "   ++++   ",
            "  ++++    ",
            " ++++++++ ",
            " +++++++  ",
            "    +++   ",
            "   +++    ",
            "  +++     ",
            "  +       ");
        private static readonly string[] Large = Badge('v',
            "   ++++   ",
            "  ++++++  ",
            " +++  +++ ",
            "+++    +++",
            "+++    +++",
            "++++++++++",
            "++++++++++",
            " ++++++++ ",
            "  ++++++  ",
            "   ++++   ");

        private static string[] Badge(char color, params string[] symbol)
        {
            var pixels = new string[16];
            pixels[0] = pixels[15] = "...##########...";
            pixels[1] = pixels[14] = ".##@@@@@@@@@@##.".Replace('@', color);
            pixels[2] = pixels[13] = ".#@----------@#.".Replace('@', color);
            for (int i = 0; i < symbol.Length; i++)
                pixels[i + 3] = ("#@-" + symbol[i] + "-@#").Replace('@', color).Replace(' ', '-');
            return pixels;
        }

        public static string[] Icon(string kind)
        {
            switch (kind)
            {
                case "heal": return Heal;
                case "speed": return Speed;
                case "rapid": return Rapid;
                default: return Large;
            }
        }

        public static string Label(string kind)
        {
            switch (kind)
            {
                case "heal": return "회복";
                case "speed": return "가속";
                case "rapid": return "속사";
                default: return "대형탄";
            }
        }

        public static int Accent(string kind)
        {
            switch (kind)
            {
                case "heal": return Color('r');
                case "speed": return Color('t');
                case "rapid": return Color('y');
                default: return Color('v');
            }
        }

        public static int Color(int code)
        {
            if (code >= '1' && code <= '4') return PlayerColor(code - '0');
            switch (code)
            {
                case 'H': return 0xFFDA8B;
                case 'W': return 0xD9914B;
                case 'b': return 0x70412F;
                case 'c': return 0xAB6039;
                case '-': return 0x182C34;
                case '+': return 0xFFF9E1;
                case 'r': return 0xFF7971;
                case 't': return 0x65E9CA;
                case 'y': return 0xFFCC51;
                case 'v': return 0xD2A1FF;
                default: return 0x332B21;
            }
        }
    }
}
