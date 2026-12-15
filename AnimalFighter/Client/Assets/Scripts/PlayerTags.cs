using System;

namespace AnimalFighter.Client
{
    // 두 화면 모두 960 x 640 기준으로 이름표를 배치한다.
    sealed class PlayerTags
    {
        public const int Height = 21;

        public sealed class Tag
        {
            public Player Player;
            public bool Mine;
            public float X, Y, Width, Left, Top;
            public float Head => Y - (Mine ? 51 : 34);
            public float Feet => Y + (Player.Guarded ? 27 : 20);
        }

        readonly Tag[] tags = { new Tag(), new Tag(), new Tag(), new Tag() };
        public int Count { get; private set; }
        public Tag this[int index] => tags[index];
        public void Clear() => Count = 0;

        public void Add(Player player, bool mine, float x, float y, float nameWidth)
        {
            var tag = tags[Count++];
            tag.Player = player;
            tag.Mine = mine;
            tag.X = x;
            tag.Y = y;
            tag.Width = Math.Max(62, Math.Min(158, (float)Math.Ceiling(nameWidth) + 32));
        }

        public void Arrange(float left, float top, float right, float bottom)
        {
            for (int i = 0; i < Count; i++)
            {
                var tag = tags[i];
                float best = float.MaxValue;
                // 발밑이 다른 캐릭터나 화살표를 가리면 머리 위, 양옆 순으로 시도한다.
                TryPlace(tag.X - tag.Width / 2, tag.Feet + 1);
                TryPlace(tag.X - tag.Width / 2, tag.Head - Height - 3);
                for (int step = 0; step <= 4 && best > 0; step++)
                {
                    float delta = step * (Height + 3);
                    TrySides(tag.Y - Height / 2 - delta);
                    if (step > 0) TrySides(tag.Y - Height / 2 + delta);
                }

                void TrySides(float y)
                {
                    TryPlace(tag.X + 30, y);
                    TryPlace(tag.X - tag.Width - 30, y);
                }

                void TryPlace(float x, float y)
                {
                    if (best == 0) return;
                    x = Math.Max(left, Math.Min(right - tag.Width, x));
                    y = Math.Max(top, Math.Min(bottom - Height, y));
                    float overlap = 0;
                    for (int j = 0; j < Count; j++)
                    {
                        var other = tags[j];
                        overlap += Area(other.X - 26, other.Head, other.X + 26, other.Feet);
                        if (j < i)
                            overlap += Area(other.Left - 2, other.Top - 2, other.Left + other.Width + 2, other.Top + Height + 2);
                    }
                    if (overlap >= best) return;
                    best = overlap;
                    tag.Left = x;
                    tag.Top = y;

                    float Area(float x1, float y1, float x2, float y2) =>
                        Math.Max(0, Math.Min(x + tag.Width, x2) - Math.Max(x, x1)) *
                        Math.Max(0, Math.Min(y + Height, y2) - Math.Max(y, y1));
                }
            }
        }
    }
}
