namespace AnimalFighter;

public sealed class PlayerView
{
    public int Id, Slot, Hp, Dx, Dy;
    public int Kills, ShotTick, ShotDx, ShotDy;
    public int SpeedTicks, RapidTicks, LargeTicks;
    public string Character = "fox";
    public string Name = "";
    public float X, Y;
    public bool Alive, Ready, Guarded;
}

public sealed class BulletView
{
    public int Id;
    public float X, Y, Radius;
}

public sealed record Obstacle(float X, float Y, float Size);
public sealed record MapInfo(string Id, string Name, IReadOnlyList<Obstacle> Obstacles);
public sealed record TrainView(int Warning, float Front, float Rear, float HalfHeight);
public sealed record IceView(int BrokenMask, int Cracking, int Warning);
public sealed record Pickup(int Id, string Kind, float X, float Y);
public sealed record PickupEvent(int Id, string Kind, float X, float Y, int Amount);

public sealed class HitEvent
{
    public int Id, Damage;
    public int[] Attackers = [];
    public float X, Y;
    public bool Knockout;
}

public sealed record Elimination(int Id, int KillerId, string Cause, float X, float Y);

public sealed class ResultView
{
    public int Id, Slot, Rank, Kills, Hp, Points;
    public int KillPoints, WinBonus;
    public int OutTick = -1, EliminationOrder;
    public string Character = "fox";
    public string Name = "";
    public bool Left;
}

// Unity의 JsonUtility와 서버가 같은 필드 이름을 사용한다.
public sealed class Wire
{
    public string Character = "";
    public string Type = "", Name = "", Token = "", MatchId = "", MapId = "";
    public string Outcome = "", Message = "";
    public string LoginId = "", Password = "";
    public bool Register;
    public int Id, Required, Seq, Dx, Dy, Tick, Remaining;
    public bool Ready, Fire, Sudden;
    public float SafeRadius = -1;
    public PlayerView[] Players = [];
    public BulletView[] Bullets = [];
    public ResultView[] Results = [];
}
