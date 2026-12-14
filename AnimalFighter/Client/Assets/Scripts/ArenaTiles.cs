namespace AnimalFighter.Client
{
    static class ArenaTiles
    {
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

        public static int Color(int code)
        {
            switch (code)
            {
                case 'H': return 0xFFDA8B;
                case 'W': return 0xD9914B;
                case 'b': return 0x70412F;
                case 'c': return 0xAB6039;
                default: return 0x332B21;
            }
        }
    }
}
