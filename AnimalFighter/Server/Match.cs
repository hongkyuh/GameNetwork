using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace AnimalFighter;

public sealed class Match
{
    public const int TicksPerSecond = 30;
    private const int SuddenTick = 60 * TicksPerSecond;
    private const int EndTick = 120 * TicksPerSecond;
    private const float HalfWidth = 10f, HalfHeight = 6f, HitRadius = 0.45f;
    private const int ShotDamage = 20;
    private static readonly Vector2[] Starts =
    {
        new(-6, -3), new(6, -3), new(-6, 3), new(6, 3)
    };

    private sealed class Fighter
    {
        public int Id, Hp = 100, Kills, LastSeq = -1, LastShot = -30, OutTick = -1;
        public string Name = "";
        public Vector2 Position, Move, Facing = Vector2.UnitY;
        public bool FireHeld, FirePressed, Leaving, Left;
        public bool Alive => OutTick < 0;
        public readonly Dictionary<int, int> Hits = new();
    }

    private sealed class Shot
    {
        public int Id, Owner, Age;
        public Vector2 Position, Direction;
    }

    private readonly Dictionary<int, Fighter> fighters = new();
    private readonly List<Shot> shots = new();
    private int nextShotId;
    public string MatchId { get; }
    public string MapId { get; }
    public int Tick { get; private set; }
    public int Remaining => (EndTick - Tick + TicksPerSecond - 1) / TicksPerSecond;
    public bool Sudden => Tick >= SuddenTick;
    public float SafeRadius => MapId == "zone" && Sudden
        ? Math.Max(2, 12 - 2 * ((Tick - SuddenTick) / (10 * TicksPerSecond))) : -1;
    public string Outcome { get; private set; } = "";
    public bool Finished => Outcome.Length != 0;
    public List<ResultView> Results { get; } = new();
    public List<HitEvent> HitsThisTick { get; } = new();

    public List<PlayerView> Players => fighters.Values.Select(p => new PlayerView
    {
        Id = p.Id, Name = p.Name, X = p.Position.X, Y = p.Position.Y,
        Hp = p.Hp, Alive = p.Alive, Ready = true, Dx = (int)p.Facing.X, Dy = (int)p.Facing.Y
    }).ToList();

    public List<BulletView> Bullets => shots.Select(s => new BulletView
    {
        Id = s.Id, X = s.Position.X, Y = s.Position.Y
    }).ToList();

    public Match(string matchId, IReadOnlyList<(int Id, string Name)> roster, string mapId = "plain")
    {
        if (roster.Count is < 2 or > 4)
            throw new ArgumentOutOfRangeException(nameof(roster));
        MatchId = matchId;
        MapId = mapId is "zone" or "magnetic" ? "zone" : "plain";
        for (int i = 0; i < roster.Count; i++)
        {
            var (id, name) = roster[i];
            fighters.Add(id, new Fighter { Id = id, Name = name, Position = Starts[i] });
        }
    }

    public void Input(int id, int seq, int dx, int dy, bool fire)
    {
        if (Finished || !fighters.TryGetValue(id, out var p) || !p.Alive || p.Leaving || seq <= p.LastSeq) return;
        p.LastSeq = seq;
        p.Move = new Vector2(Math.Sign(dx), Math.Sign(dy));
        if (p.Move != Vector2.Zero) p.Facing = p.Move;
        if (fire && !p.FireHeld) p.FirePressed = true;
        p.FireHeld = fire;
    }

    public void Disconnect(int id)
    {
        if (!Finished && fighters.TryGetValue(id, out var p) && p.Alive) p.Leaving = true;
    }

    public void Step()
    {
        HitsThisTick.Clear();
        if (Finished) return;
        Tick++;
        foreach (var p in fighters.Values)
        {
            if (!p.Alive) continue;
            if (p.Leaving)
            {
                p.Left = true;
                p.OutTick = Tick;
                p.Hp = 0;
                continue;
            }
            if (p.Move != Vector2.Zero)
            {
                var pos = p.Position + Vector2.Normalize(p.Move) * (4f / TicksPerSecond);
                p.Position = Vector2.Clamp(pos, new(-HalfWidth, -HalfHeight), new(HalfWidth, HalfHeight));
            }
            if ((p.FireHeld || p.FirePressed) && Tick - p.LastShot >= (Sudden ? 6 : 12))
            {
                p.LastShot = Tick;
                shots.Add(new Shot
                {
                    Id = ++nextShotId, Owner = p.Id, Position = p.Position, Direction = Vector2.Normalize(p.Facing)
                });
            }
            p.FirePressed = false;
        }

        StepShots();
        ApplyDamage();
        if (Tick == EndTick || fighters.Values.Count(p => p.Alive) <= 1) Finish();
    }

    private void StepShots()
    {
        float travel = (Sudden ? 18f : 12f) / TicksPerSecond;
        for (int i = shots.Count - 1; i >= 0; i--)
        {
            var s = shots[i];
            Fighter? hit = null;
            float nearest = float.PositiveInfinity;
            foreach (var p in fighters.Values)
            {
                if (!p.Alive || p.Id == s.Owner) continue;
                // 한 틱 동안 총알이 지나간 선분에서 가장 먼저 만난 캐릭터를 고른다.
                var offset = p.Position - s.Position;
                float along = Vector2.Dot(offset, s.Direction);
                float discriminant = HitRadius * HitRadius - (offset.LengthSquared() - along * along);
                if (discriminant < 0) continue;
                float halfChord = MathF.Sqrt(discriminant);
                float distance = MathF.Max(0, along - halfChord);
                if (along + halfChord < 0 || distance > travel) continue;
                if (distance < nearest || (distance == nearest && hit != null && p.Id < hit.Id))
                {
                    nearest = distance;
                    hit = p;
                }
            }
            if (hit != null)
            {
                hit.Hits[s.Owner] = hit.Hits.GetValueOrDefault(s.Owner) + ShotDamage;
                shots.RemoveAt(i);
                continue;
            }
            s.Position += s.Direction * travel;
            if (++s.Age >= TicksPerSecond || MathF.Abs(s.Position.X) > HalfWidth || MathF.Abs(s.Position.Y) > HalfHeight)
                shots.RemoveAt(i);
        }
    }

    private void ApplyDamage()
    {
        float radius = SafeRadius;
        foreach (var p in fighters.Values)
        {
            if (!p.Alive) continue;
            int damage = p.Hits.Values.Sum();
            bool killedByShot = damage >= p.Hp;
            if (radius >= 0 && Tick % TicksPerSecond == 0 && p.Position.LengthSquared() > radius * radius)
                damage += 5;
            if (damage == 0) continue;
            int lostHp = Math.Min(p.Hp, damage);
            p.Hp -= lostHp;
            HitsThisTick.Add(new HitEvent
            {
                Id = p.Id, Damage = lostHp, X = p.Position.X, Y = p.Position.Y, Knockout = p.Hp == 0
            });
            if (p.Hp == 0)
            {
                p.OutTick = Tick;
                if (killedByShot)
                {
                    int killer = p.Hits.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key).First().Key;
                    fighters[killer].Kills++;
                }
            }
            p.Hits.Clear();
        }
    }

    private static (int Alive, int Score, int Stayed) Standing(Fighter p) =>
        (p.Alive ? 1 : 0, p.Alive ? p.Hp : p.OutTick, p.Left ? 0 : 1);

    private void Finish()
    {
        var order = fighters.Values.OrderByDescending(Standing).ThenBy(p => p.Id).ToList();
        bool allLeft = order.All(p => !p.Alive) && order.Where(p => p.OutTick == Tick).All(p => p.Left);
        var best = Standing(order[0]);
        int firstPlaces = order.Count(p => Standing(p) == best);
        Outcome = allLeft ? "VOID" : firstPlaces > 1 ? "DRAW" : "WIN";
        int rank = 1;
        for (int i = 0; i < order.Count; i++)
        {
            var p = order[i];
            if (i > 0 && Standing(p) != Standing(order[i - 1])) rank = i + 1;
            int bonus = Outcome == "WIN" && rank == 1 ? 30 : 0;
            Results.Add(new ResultView
            {
                Id = p.Id, Name = p.Name, Rank = allLeft ? 0 : rank,
                Kills = p.Kills, Hp = p.Hp, Left = p.Left,
                Points = p.Left || allLeft ? 0 : 10 * p.Kills + bonus
            });
        }
    }
}
