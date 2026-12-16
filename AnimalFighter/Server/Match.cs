using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace AnimalFighter;

internal sealed record MatchEvent(int Tick, string Kind, int? Player = null, int? Attacker = null,
    int? Damage = null, int? Hp = null, string? Cause = null, string? Item = null, int? Heal = null)
{
    public DateTime TimeUtc { get; init; } = DateTime.UtcNow;
}

public sealed class Match
{
    public const int TicksPerSecond = 30;
    private const int SuddenTick = 60 * TicksPerSecond;
    private const int EndTick = 120 * TicksPerSecond;
    private const int StormClosedTick = EndTick - 5 * TicksPerSecond;
    private const float ItemRadius = .4f;
    private const float HalfWidth = 10f, HalfHeight = 6f, PlayerRadius = 0.45f;
    private const float BulletRadius = 0.18f;
    private const int ShotDamage = 20;
    private const int BuffTicks = 5 * TicksPerSecond;
    private const float PickupRange = 0.7f;
    private static readonly string[] ItemKinds = { "heal", "speed", "rapid", "large" };
    // 어느 자리에서 시작해도 자기장 중심까지의 거리가 같다.
    private static readonly Vector2[] Starts = [new(-5.4f, -4.7f), new(6.5f, -3), new(-6.5f, 3), new(5.4f, 4.7f)];
    private static readonly Vector2[] IceStarts = [new(-3.25f, -4.75f), new(4.75f, -3.25f), new(-4.75f, 3.25f), new(3.25f, 4.75f)];

    private sealed class Fighter
    {
        public int Id, Slot, Hp = 100, Kills, LastSeq = -1, OutTick = -1;
        public int SpeedUntil, RapidUntil, LargeUntil;
        public float LastShot = -30;
        public int ShotTick;
        public Vector2 ShotDirection;
        public string Name = "";
        public string Character = "fox";
        public int RestTicks;
        public bool Guarded => Alive && Character == "turtle" && RestTicks >= TicksPerSecond;
        public float Reach => Character == "raccoon" ? PickupRange * 2 : PickupRange;
        public Vector2 Position, Move, Facing = Vector2.UnitY;
        public bool FireHeld, FirePressed, Leaving, Left;
        public bool Alive => OutTick < 0;
        public readonly Dictionary<int, int> Hits = new();
    }

    private sealed class Shot
    {
        public int Id, Owner, Age;
        public float Radius;
        public Vector2 Position, Direction;
    }

    private readonly Dictionary<int, Fighter> fighters = new();
    private readonly List<Shot> shots = new();
    private readonly List<Pickup> items = new();
    private int nextShotId, nextItemId;
    public IReadOnlyList<Pickup> Items => items;
    public List<PickupEvent> PickupsThisTick { get; } = new();
    public static readonly MapInfo Plain = new("plain", "기본맵", new Obstacle[]
    {
        new(-3.5f, -1.5f, 1.4f), new(3.5f, -1.5f, 1.4f),
        new(-3.5f, 1.5f, 1.4f), new(3.5f, 1.5f, 1.4f)
    });
    public static readonly MapInfo Railway = new("train", "폭주 열차", new Obstacle[]
    {
        new(-3.5f, -3.2f, 1.4f), new(3.5f, -3.2f, 1.4f),
        new(-3.5f, 3.2f, 1.4f), new(3.5f, 3.2f, 1.4f)
    });
    public static readonly MapInfo Storm = new("zone", "폭풍 초원", new Obstacle[]
    {
        new(-4.6f, -1.55f, 1.4f), new(4.6f, -1.55f, 1.4f),
        new(-4.6f, 1.55f, 1.4f), new(4.6f, 1.55f, 1.4f)
    });
    public static readonly MapInfo IceMap = new("ice", "균열 빙판", Array.Empty<Obstacle>());
    public static IReadOnlyList<MapInfo> AvailableMaps { get; } = new[] { Plain, Storm, IceMap, Railway };
    private readonly IceFloor? ice;
    public IceView? Ice => ice?.State;
    public static MapInfo? FindMap(string id) => AvailableMaps.FirstOrDefault(map => map.Id == id);
    public IReadOnlyList<Obstacle> Obstacles { get; }
    public string MatchId { get; }
    public string MapId { get; }
    public int Tick { get; private set; }
    private int countdownTicks;
    public int Countdown => (countdownTicks + TicksPerSecond - 1) / TicksPerSecond;
    public int Remaining => (EndTick - Tick + TicksPerSecond - 1) / TicksPerSecond;
    public bool Sudden => Tick >= SuddenTick;
    private const float TrainHalfHeight = .8f;
    public TrainView? Train { get; private set; }
    // -1은 자기장 비활성, 0은 중앙까지 모두 잠긴 상태다.
    public float SafeRadius => MapId == Storm.Id && Sudden
        ? 12f * Math.Max(0, StormClosedTick - Tick) / (StormClosedTick - SuddenTick) : -1;
    public string Outcome { get; private set; } = "";
    internal DateTime StartedUtc { get; private set; } = DateTime.UtcNow;
    internal DateTime FinishedUtc { get; private set; }
    internal string EndReason { get; private set; } = "";
    internal Dictionary<int, string> PlayerIds { get; } = new();
    internal List<MatchEvent> Events { get; } = new();
    public bool Finished => Outcome.Length != 0;
    public List<ResultView> Results { get; } = new();
    public List<HitEvent> HitsThisTick { get; } = new();
    public List<Elimination> EliminationsThisTick { get; } = new();

    public List<PlayerView> Players => fighters.Values.Select(p => new PlayerView
    {
        Id = p.Id, Slot = p.Slot, Name = p.Name, X = p.Position.X, Y = p.Position.Y,
        Character = p.Character, Guarded = p.Guarded,
        Kills = p.Kills, ShotTick = p.ShotTick, ShotDx = (int)p.ShotDirection.X, ShotDy = (int)p.ShotDirection.Y,
        Hp = p.Hp, Alive = p.Alive, Ready = true, Dx = (int)p.Facing.X, Dy = (int)p.Facing.Y,
        SpeedTicks = p.Alive ? Math.Max(0, p.SpeedUntil - Tick) : 0,
        RapidTicks = p.Alive ? Math.Max(0, p.RapidUntil - Tick) : 0,
        LargeTicks = p.Alive ? Math.Max(0, p.LargeUntil - Tick) : 0
    }).ToList();

    public List<BulletView> Bullets => shots.Select(s => new BulletView
    {
        Id = s.Id, X = s.Position.X, Y = s.Position.Y, Radius = s.Radius
    }).ToList();

    public static bool IsCharacter(string id) => id is "fox" or "rabbit" or "turtle" or "raccoon";

    public Match(string matchId, IReadOnlyList<(int Id, string Name)> roster, string mapId = "plain")
        : this(matchId, roster.Select(p => (p.Id, p.Name, "fox")).ToArray(), mapId) { }

    public Match(string matchId, IReadOnlyList<(int Id, string Name, string Character)> roster, string mapId = "plain")
        : this(matchId, roster.Select((p, i) => (p.Id, p.Name, p.Character, i + 1)).ToArray(), mapId) { }

    public Match(string matchId, IReadOnlyList<(int Id, string Name, string Character, int Slot)> roster, string mapId = "plain")
    {
        if (roster.Count is < 2 or > 4)
            throw new ArgumentOutOfRangeException(nameof(roster));
        if (roster.Any(p => p.Slot is < 1 or > 4) || roster.DistinctBy(p => p.Slot).Count() != roster.Count)
            throw new ArgumentException("참가자 번호는 1~4 사이에서 서로 달라야 합니다.", nameof(roster));
        MatchId = matchId;
        var map = FindMap(mapId) ?? Plain;
        MapId = map.Id;
        Obstacles = map.Obstacles;
        if (map == IceMap) ice = new IceFloor(Random.Shared.Next(IceFloor.Patterns));
        for (int i = 0; i < roster.Count; i++)
        {
            var (id, name, character, slot) = roster[i];
            if (!IsCharacter(character)) throw new ArgumentException("등록되지 않은 캐릭터입니다.", nameof(roster));
            // 2인전은 맞은편에서, 3~4인전은 서로의 8방향 사선에서 벗어나게 배치한다.
            var position = roster.Count == 2
                ? (ice == null ? new Vector2(-6, -3) : IceStarts[0]) * (i == 0 ? 1 : -1)
                : (ice == null ? Starts : IceStarts)[i];
            fighters.Add(id, new Fighter { Id = id, Slot = slot, Name = name, Character = character, Position = position });
        }
    }

    internal void BeginCountdown()
    {
        if (Tick != 0 || Countdown > 0) throw new InvalidOperationException("이미 시작된 경기입니다.");
        countdownTicks = 3 * TicksPerSecond;
    }

    public void Input(int id, int seq, int dx, int dy, bool fire)
    {
        if (Countdown > 0 || Finished || !fighters.TryGetValue(id, out var p) || !p.Alive || p.Leaving || seq <= p.LastSeq) return;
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
        EliminationsThisTick.Clear();
        PickupsThisTick.Clear();
        if (Finished) return;
        if (countdownTicks > 0)
        {
            if (--countdownTicks == 0) StartedUtc = DateTime.UtcNow;
            return;
        }
        Tick++;
        if (Tick == SuddenTick) Events.Add(new(Tick, "sudden_death"));
        Train = TrainAtTick();
        if (ice != null)
        {
            int before = ice.State.BrokenMask;
            ice.Advance(Tick);
            if (before != ice.State.BrokenMask)
                items.RemoveAll(item => ice.IsWater(new Vector2(item.X, item.Y)));
        }
        if (SafeRadius >= 0 && items.Count > 0)
            items.RemoveAll(item => !ItemFits(new Vector2(item.X, item.Y)));
        if (Tick % (10 * TicksPerSecond) == 0 && Tick < EndTick && items.Count < 2)
            SpawnItem();
        foreach (var p in fighters.Values)
        {
            if (!p.Alive) continue;
            if (p.Leaving)
            {
                p.Left = true;
                Events.Add(new(Tick, "disconnect", p.Id));
                Eliminate(p, "disconnect");
                continue;
            }
            if (p.Move != Vector2.Zero)
            {
                float speed = Tick <= p.SpeedUntil ? 5f : 4f;
                if (p.Character == "rabbit") speed *= 1.1f;
                p.Position = Move(p.Position, Vector2.Normalize(p.Move) * (speed / TicksPerSecond));
            }
            if (ice != null && ice.IsWater(p.Position))
            {
                HitsThisTick.Add(new HitEvent { Id = p.Id, X = p.Position.X, Y = p.Position.Y, Damage = p.Hp, Knockout = true });
                Events.Add(new(Tick, "hit", p.Id, Damage: p.Hp, Hp: 0, Cause: "ice"));
                Eliminate(p, "ice");
                continue;
            }
            if (p.Character == "turtle")
            {
                bool resting = p.Move == Vector2.Zero && !p.FireHeld && !p.FirePressed;
                p.RestTicks = resting ? p.RestTicks + 1 : 0;
            }
        }
        CollectItems();
        foreach (var p in fighters.Values)
        {
            if (!p.Alive) continue;
            float interval = Sudden ? 6 : 12;
            if (Tick < p.RapidUntil) interval *= .75f;
            float nextShot = p.LastShot + interval;
            if ((p.FireHeld || p.FirePressed) && Tick >= nextShot)
            {
                // 서든데스 속사는 4.5틱 간격이므로 연사 중 남은 반 틱을 다음 발에 반영한다.
                p.LastShot = Tick - nextShot < 1 ? nextShot : Tick;
                p.ShotTick = Tick;
                p.ShotDirection = p.Facing;
                shots.Add(new Shot
                {
                    Id = ++nextShotId, Owner = p.Id, Position = p.Position,
                    Direction = Vector2.Normalize(p.Facing),
                    Radius = Tick < p.LargeUntil ? BulletRadius * 1.5f : BulletRadius
                });
            }
            p.FirePressed = false;
        }

        StepShots();
        ApplyDamage();
        if (Tick == EndTick || fighters.Values.Count(p => p.Alive) <= 1) Finish();
    }

    private void SpawnItem()
    {
        float limit = SafeRadius < 0 ? HalfWidth : SafeRadius - ItemRadius;
        if (limit <= 0) return;
        var choices = ItemKinds.Where(kind => items.All(item => item.Kind != kind)).ToArray();
        string kind = choices[Random.Shared.Next(choices.Length)];
        float rangeX = Math.Min(limit, HalfWidth - 1);
        float rangeY = Math.Min(limit, HalfHeight - 1);
        for (int attempt = 0; attempt < 32; attempt++)
        {
            var position = new Vector2((Random.Shared.NextSingle() * 2 - 1) * rangeX,
                                       (Random.Shared.NextSingle() * 2 - 1) * rangeY);
            if (TryPlaceItem(kind, position)) return;
        }
    }

    private bool ItemFits(Vector2 position)
    {
        float radius = SafeRadius;
        if (radius < 0) return true;
        float limit = radius - ItemRadius;
        return limit > 0 && position.LengthSquared() <= limit * limit;
    }

    internal bool TryPlaceItem(string kind, Vector2 position)
    {
        if (items.Count >= 2 || !ItemKinds.Contains(kind) || !ItemFits(position)) return false;
        if (ice != null && !ice.CanSpawn(position)) return false;
        if (MapId == Railway.Id && Math.Abs(position.Y) <= TrainHalfHeight + PlayerRadius) return false;
        if (Math.Abs(position.X) > HalfWidth - ItemRadius || Math.Abs(position.Y) > HalfHeight - ItemRadius) return false;
        if (Obstacles.Any(box => Math.Abs(position.X - box.X) < box.Size / 2 + .5f
                             && Math.Abs(position.Y - box.Y) < box.Size / 2 + .5f)) return false;
        if (items.Any(item => Vector2.DistanceSquared(new(item.X, item.Y), position) < 1.44f)) return false;
        if (fighters.Values.Any(p => p.Alive &&
            Vector2.DistanceSquared(p.Position, position) <= Math.Max(1f, p.Reach * p.Reach))) return false;
        items.Add(new Pickup(++nextItemId, kind, position.X, position.Y));
        return true;
    }

    private void CollectItems()
    {
        for (int i = items.Count - 1; i >= 0; i--)
        {
            var item = items[i];
            var position = new Vector2(item.X, item.Y);
            Fighter? receiver = null;
            float nearest = float.PositiveInfinity;
            foreach (var p in fighters.Values)
            {
                if (!p.Alive || (item.Kind == "heal" && p.Hp == 100)) continue;
                float distance = Vector2.DistanceSquared(p.Position, position);
                if (distance > p.Reach * p.Reach) continue;
                if (distance > nearest || (distance == nearest && receiver != null && p.Id > receiver.Id)) continue;
                nearest = distance;
                receiver = p;
            }
            if (receiver == null) continue;
            int before = receiver.Hp;
            switch (item.Kind)
            {
                case "heal": receiver.Hp = Math.Min(100, before + 25); break;
                case "speed": receiver.SpeedUntil = Tick + BuffTicks; break;
                case "rapid": receiver.RapidUntil = Tick + BuffTicks; break;
                case "large": receiver.LargeUntil = Tick + BuffTicks; break;
            }
            items.RemoveAt(i);
            PickupsThisTick.Add(new PickupEvent(receiver.Id, item.Kind, item.X, item.Y, receiver.Hp - before));
            Events.Add(new(Tick, "pickup", receiver.Id, Hp: receiver.Hp, Item: item.Kind, Heal: receiver.Hp - before));
        }
    }

    private Vector2 Move(Vector2 position, Vector2 delta)
    {
        // 축별로 처리해 대각선으로 부딪혔을 때도 상자 옆을 따라 움직일 수 있다.
        float x = Math.Clamp(position.X + delta.X, -HalfWidth, HalfWidth);
        float y = Math.Clamp(position.Y + delta.Y, -HalfHeight, HalfHeight);
        foreach (var box in Obstacles)
        {
            float extent = box.Size / 2 + PlayerRadius;
            if (position.Y > box.Y - extent && position.Y < box.Y + extent)
                x = StopAtEdge(position.X, x, box.X, extent);
        }
        foreach (var box in Obstacles)
        {
            float extent = box.Size / 2 + PlayerRadius;
            if (x > box.X - extent && x < box.X + extent)
                y = StopAtEdge(position.Y, y, box.Y, extent);
        }
        return new Vector2(x, y);
    }

    private static float StopAtEdge(float start, float end, float center, float extent)
    {
        if (start <= center - extent) return Math.Min(end, center - extent);
        if (start >= center + extent) return Math.Max(end, center + extent);
        return end;
    }

    private float DistanceToCover(Shot shot, float travel)
    {
        float nearest = float.PositiveInfinity;
        foreach (var box in Obstacles)
        {
            // 진행 선분이 상자의 X, Y 범위에 동시에 들어가는 첫 거리를 구한다.
            float enter = 0, exit = travel;
            float extent = box.Size / 2 + shot.Radius;
            if (ClipAxis(shot.Position.X - box.X, shot.Direction.X, extent, ref enter, ref exit)
                && ClipAxis(shot.Position.Y - box.Y, shot.Direction.Y, extent, ref enter, ref exit))
                nearest = Math.Min(nearest, enter);
        }
        return nearest;
    }

    private static bool ClipAxis(float offset, float direction, float extent, ref float enter, ref float exit)
    {
        if (direction == 0) return Math.Abs(offset) <= extent;
        float a = (-extent - offset) / direction;
        float b = (extent - offset) / direction;
        enter = Math.Max(enter, Math.Min(a, b));
        exit = Math.Min(exit, Math.Max(a, b));
        return enter <= exit;
    }

    private void StepShots()
    {
        float baseTravel = (Sudden ? 18f : 12f) / TicksPerSecond;
        for (int i = shots.Count - 1; i >= 0; i--)
        {
            var s = shots[i];
            float travel = fighters[s.Owner].Character == "fox" ? baseTravel * 1.1f : baseTravel;
            Fighter? hit = null;
            float nearest = DistanceToCover(s, travel);
            float hitRadius = PlayerRadius + s.Radius;
            foreach (var p in fighters.Values)
            {
                if (!p.Alive || p.Id == s.Owner) continue;
                // 한 틱 동안 총알이 지나간 선분에서 가장 먼저 만난 캐릭터를 고른다.
                var offset = p.Position - s.Position;
                float along = Vector2.Dot(offset, s.Direction);
                float discriminant = hitRadius * hitRadius - (offset.LengthSquared() - along * along);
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
            if (float.IsFinite(nearest))
            {
                if (hit != null)
                    hit.Hits[s.Owner] = hit.Hits.GetValueOrDefault(s.Owner) + ShotDamage;
                shots.RemoveAt(i);
                continue;
            }
            s.Position += s.Direction * travel;
            if (++s.Age >= TicksPerSecond || MathF.Abs(s.Position.X) > HalfWidth || MathF.Abs(s.Position.Y) > HalfHeight)
                shots.RemoveAt(i);
        }
    }

    private TrainView? TrainAtTick()
    {
        const int interval = 20 * TicksPerSecond;
        const int duration = 10 * TicksPerSecond;
        const int warning = 3 * TicksPerSecond;
        const float length = 80f;
        if (MapId != Railway.Id || Tick >= EndTick) return null;
        int phase = Tick % interval;
        if (Tick >= interval && phase < duration)
        {
            float front = -HalfWidth + (2 * HalfWidth + length) * phase / duration;
            return new TrainView(0, front, front - length, TrainHalfHeight);
        }

        // 경기 종료 시각에 출발하는 열차는 예고하지 않는다.
        int until = interval - phase;
        if (until > warning || Tick + until >= EndTick) return null;
        return new TrainView((until + TicksPerSecond - 1) / TicksPerSecond, 0, 0, TrainHalfHeight);
    }

    private bool TouchesTrain(Vector2 position)
    {
        if (Train is not { Warning: 0 } train) return false;
        float x = Math.Clamp(position.X, train.Rear, train.Front);
        float y = Math.Clamp(position.Y, -train.HalfHeight, train.HalfHeight);
        return Vector2.DistanceSquared(position, new(x, y)) <= PlayerRadius * PlayerRadius;
    }

    internal bool InStorm(Vector2 position)
    {
        float radius = SafeRadius;
        return radius == 0 || (radius > 0 && position.LengthSquared() > radius * radius);
    }

    private void Eliminate(Fighter p, string cause, int? killer = null)
    {
        p.OutTick = Tick;
        p.Hp = 0;
        if (killer.HasValue) fighters[killer.Value].Kills++;
        EliminationsThisTick.Add(new(p.Id, killer ?? 0, cause, p.Position.X, p.Position.Y));
        Events.Add(new(Tick, "elimination", p.Id, killer, Cause: cause));
    }

    private void ApplyDamage()
    {
        // 남은 5초부터 1초까지 한 번씩만 적용하고 종료 시각에는 중복으로 깎지 않는다.
        bool damageTick = Tick < EndTick && Tick % TicksPerSecond == 0;
        foreach (var p in fighters.Values)
        {
            if (!p.Alive) continue;
            int before = p.Hp;
            int block = p.Guarded && p.Hits.Count > 0 ? 10 : 0;
            if (block > 0) p.RestTicks = 0;
            int? killer = null;
            int[] attackers = [];
            string cause = "shot";
            if (TouchesTrain(p.Position))
            {
                cause = "train";
                Events.Add(new(Tick, "hit", p.Id, Damage: p.Hp, Hp: 0, Cause: cause));
                p.Hp = 0;
            }
            else if (p.Hits.Count > 0)
            {
                // 동시 피격은 기여도가 높은 순서로 기록하고 방어는 한 번만 적용한다.
                var hits = p.Hits.OrderByDescending(x => x.Value).ThenBy(x => x.Key).ToArray();
                var credited = new List<int>();
                foreach (var hit in hits)
                {
                    int lost = Math.Min(p.Hp, hit.Value - block);
                    if (lost > 0) credited.Add(hit.Key);
                    block = 0;
                    p.Hp -= lost;
                    Events.Add(new(Tick, "hit", p.Id, hit.Key, lost, p.Hp, cause));
                }
                attackers = credited.ToArray();
                if (p.Hp == 0) killer = hits[0].Key;
            }
            if (p.Hp > 0 && damageTick && InStorm(p.Position))
            {
                cause = "storm";
                int lost = Math.Min(5, p.Hp);
                p.Hp -= lost;
                Events.Add(new(Tick, "hit", p.Id, Damage: lost, Hp: p.Hp, Cause: cause));
            }
            p.Hits.Clear();
            if (before == p.Hp) continue;
            HitsThisTick.Add(new HitEvent
            {
                Id = p.Id, Damage = before - p.Hp, X = p.Position.X, Y = p.Position.Y, Knockout = p.Hp == 0,
                Attackers = attackers
            });
            if (p.Hp == 0) Eliminate(p, cause, killer);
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
        FinishedUtc = DateTime.UtcNow;
        EndReason = allLeft ? "all_left" : order.All(p => !p.Alive) ? "mutual_elimination" :
            order.Count(p => p.Alive) == 1 ? "last_alive" : "time_limit";
        Events.Add(new(Tick, "end", Cause: EndReason));
        int rank = 1;
        for (int i = 0; i < order.Count; i++)
        {
            var p = order[i];
            if (i > 0 && Standing(p) != Standing(order[i - 1])) rank = i + 1;
            int bonus = Outcome == "WIN" && rank == 1 ? 30 : 0;
            int killPoints = p.Left || allLeft ? 0 : 10 * p.Kills;
            Results.Add(new ResultView
            {
                Id = p.Id, Slot = p.Slot, Name = p.Name, Character = p.Character, Rank = allLeft ? 0 : rank,
                Kills = p.Kills, Hp = p.Hp, Left = p.Left,
                OutTick = p.OutTick,
                EliminationOrder = p.Alive ? 0 : 1 + order.Count(other => !other.Alive && other.OutTick < p.OutTick),
                KillPoints = killPoints, WinBonus = bonus, Points = killPoints + bonus
            });
        }
    }
}
