using System.Numerics;

namespace AnimalFighter;

internal sealed class IceFloor
{
    public const int Patterns = 64;
    private const int Interval = 8 * Match.TicksPerSecond;
    private const int WarningTicks = 2 * Match.TicksPerSecond;
    private static readonly int[] Ring = { 1, 2, 3, 8, 13, 12, 11, 6 };
    private readonly int[] order = new int[11];
    private int step;
    public IceView State { get; private set; } = new(0, -1, 0);

    public IceFloor(int pattern)
    {
        if (pattern < 0 || pattern >= Patterns) throw new ArgumentOutOfRangeException(nameof(pattern));
        // 왼쪽 위부터 행 순서로 0~14번이다. 양 끝 열은 대각선 맞은편과 번갈아 없앤다.
        int col = (pattern & 1) == 0 ? 0 : 4;
        int row = (pattern & 2) == 0 ? 0 : 10;
        order[0] = row + col;
        order[1] = 14 - order[0];
        order[2] = 10 - row + col;
        order[3] = 14 - order[2];
        order[4] = 5 + col;
        order[5] = 9 - col;
        order[6] = 7;

        // 중앙이 무너진 뒤에는 고리 한쪽 끝에서만 다음 칸을 고른다.
        int start = (pattern >> 2) % Ring.Length;
        int direction = pattern < 32 ? 1 : -1;
        for (int i = 0; i < 4; i++)
            order[7 + i] = Ring[(start + Ring.Length + i * direction) % Ring.Length];

        int broken = 0;
        foreach (int cell in order)
        {
            broken |= 1 << cell;
            if (!Connected(broken)) throw new InvalidOperationException("빙판 이동 경로가 끊어집니다.");
        }
    }

    private static bool Connected(int broken)
    {
        const int all = (1 << 15) - 1;
        const int left = (1 << 0) | (1 << 5) | (1 << 10);
        const int right = left << 4;
        int floor = all & ~broken;
        // 남은 칸 하나에서 시작해 상하좌우로 갈 수 있는 칸을 넓힌다. 행 끝에서는 옆 행으로 넘어가지 않는다.
        int reached = floor & -floor;
        while (reached != floor)
        {
            int sides = ((reached & ~left) >> 1) | ((reached & ~right) << 1);
            int next = (reached | sides | (reached >> 5) | (reached << 5)) & floor;
            if (next == reached) return false;
            reached = next;
        }
        return true;
    }

    public void Advance(int tick)
    {
        if (step == order.Length) return;
        int until = (step + 1) * Interval - tick;
        if (until == 0)
        {
            int broken = State.BrokenMask | (1 << order[step++]);
            State = new IceView(broken, -1, 0);
        }
        else if (until == WarningTicks || until == Match.TicksPerSecond)
            State = new IceView(State.BrokenMask, order[step], until / Match.TicksPerSecond);
    }

    internal static int Cell(Vector2 point)
    {
        int col = Math.Clamp((int)((point.X + 10) / 4), 0, 4);
        int row = Math.Clamp((int)((6 - point.Y) / 4), 0, 2);
        return row * 5 + col;
    }

    public bool IsWater(Vector2 point) => (State.BrokenMask & (1 << Cell(point))) != 0;
    public bool CanSpawn(Vector2 point) =>
        !IsWater(point) && (step == order.Length || Cell(point) != order[step]);
}
