using AnimalFighter;

var players = new[] { (1, "토끼"), (2, "여우") };
const int minute = 60 * Match.TicksPerSecond;
const int buffDuration = 5 * Match.TicksPerSecond;

var foxes = new (int Id, string Name, string Character, int Slot)[]
{
    (12, "보리", "fox", 2), (35, "호두", "fox", 4), (54, "밤이", "fox", 1)
};
var sameCharacter = new Match("same-character", foxes);
Check(foxes.All(entry => sameCharacter.Players.Single(p => p.Id == entry.Id).Slot == entry.Slot),
    "같은 캐릭터를 골라도 대기실 번호를 유지");
sameCharacter.Disconnect(12);
sameCharacter.Step();
sameCharacter.Disconnect(54);
sameCharacter.Step();
Check(sameCharacter.Results[0].Slot == 4 && sameCharacter.Results[0].Rank == 1 &&
    foxes.All(entry => sameCharacter.Results.Single(p => p.Id == entry.Id).Slot == entry.Slot),
    "이탈자와 우승자의 번호는 결과 순위와 무관하게 유지");

var roster = new[] { (1, "빨강", "fox"), (2, "파랑", "rabbit"), (3, "초록", "turtle"), (4, "보라", "raccoon") };
CheckOpening();
var animals = new Match("four", roster);
var initial = animals.Players;
animals.Input(1, 1, 0, 0, true);
animals.Input(2, 1, 0, 0, true);
animals.Step();
Check(animals.Bullets.Count == 2 && Math.Abs(animals.Bullets[0].Y - initial[0].Y - .44f) < .001f
    && Math.Abs(animals.Bullets[1].Y - initial[1].Y - .4f) < .001f, "여우의 탄속은 다른 캐릭터보다 10% 빠름");
Check(animals.Players[0] is { ShotTick: 1, ShotDx: 0, ShotDy: 1 } && animals.Players[2].ShotTick == 0,
    "서버가 발사를 허용했을 때만 발사 시점과 방향을 표시");
animals.Input(1, 2, 1, 0, false);
animals.Input(2, 2, -1, 0, false);
Advance(animals, Match.TicksPerSecond);
Check(Math.Abs(animals.Players[0].X - initial[0].X - 4) < .001f && Math.Abs(animals.Players[1].X - initial[1].X + 4.4f) < .001f,
    "토끼는 1초 동안 4.4칸 이동");
animals.Disconnect(2);
animals.Disconnect(3);
animals.Disconnect(4);
animals.Step();
Check(roster.All(entry => animals.Results.Single(row => row.Id == entry.Item1).Character == entry.Item3),
    "도중에 나간 플레이어도 선택한 캐릭터로 기록");

var shell = new Match("shell", new[] { (1, "공격", "fox"), (2, "방어", "turtle") });
AlignForDuel(shell);
Advance(shell, Match.TicksPerSecond - 1);
Check(!shell.Players[1].Guarded, "거북은 1초 미만 대기 시 방어하지 않음");
shell.Step();
Check(shell.Players[1].Guarded, "거북은 이동과 사격을 1초 쉬면 방어");
shell.Input(1, 1, 1, 0, true);
shell.Step();
shell.Input(1, 2, 0, 0, true);
Advance(shell, 40);
Check(shell.Players[1].Hp == 70 && !shell.Players[1].Guarded, "등껍질은 두 발 중 한 발의 피해만 10 감소");
Check(shell.Events.Where(e => e.Kind == "hit").Sum(e => e.Damage) == 30,
    "등껍질 적용 직후 두 발의 실제 피해 합계는 30");
shell.Input(1, 3, 0, 0, false);
Advance(shell, 90);
Check(shell.Players[1].Guarded, "피격 후 다시 멈추면 등껍질 재충전");
shell.Input(2, 2, 0, 0, true);
shell.Step();
Check(!shell.Players[1].Guarded, "거북이 사격하면 방어 해제");

var reach = new Match("reach", new[] { (1, "너구리", "raccoon"), (2, "여우", "fox") });
reach.TryPlaceItem("speed", new(-4.4f, -3));
reach.TryPlaceItem("rapid", new(4.4f, 3));
reach.Input(1, 1, 1, 0, false);
reach.Input(2, 1, -1, 0, false);
Advance(reach, 2);
Check(reach.Players[0].SpeedTicks == buffDuration && reach.Players[1].RapidTicks == 0
    && reach.Items.Count == 1, "같은 거리에서 너구리만 1.4칸 이내의 아이템을 획득");

var cover = new Match("cover", players);
Check(Match.FindMap("plain") == Match.Plain && Match.FindMap("train") == Match.Railway &&
    Match.FindMap("zone") == Match.Storm && Match.FindMap("unknown") == null, "서버에 등록된 맵만 선택 가능");
Check(cover.MapId == Match.Plain.Id && cover.Obstacles.SequenceEqual(Match.Plain.Obstacles),
    "기본 경기의 장애물 배치가 대기실 미리보기와 일치");
cover.Input(1, 1, 0, 1, false);
Advance(cover, 11);
cover.Input(1, 2, 1, 0, true);
cover.Step();
Check(Math.Abs(cover.Bullets.Single().Radius - .18f) < .0001f, "기본탄 지름은 0.36칸");
cover.Input(1, 3, 1, 0, false);
Advance(cover, 13);
var blocked = cover.Players.Single(p => p.Id == 1);
Check(cover.Bullets.Count == 0 && Math.Abs(blocked.X + 4.65f) < .001f,
    "상자에 닿은 총알은 사라지고 이동은 상자 앞에서 멈춤");
cover.Input(1, 4, 1, 1, false);
Advance(cover, 5);
var sliding = cover.Players.Single(p => p.Id == 1);
Check(sliding.X == blocked.X && sliding.Y > blocked.Y, "대각선 이동으로 상자 옆을 따라갈 수 있음");

var drops = new Match("drops", players);
Advance(drops, 299);
Check(drops.Items.Count == 0 && !drops.TryPlaceItem("heal", new(-3.5f, 1.5f)), "상자 위에 아이템이 생기지 않음");
drops.Step();
Check(drops.Items.Count == 1, "10초째 첫 아이템 생성");
Advance(drops, 600);
Check(drops.Items.Count == 2 && drops.Items[0].Kind != drops.Items[1].Kind, "필드에는 서로 다른 두 아이템까지 유지");

var race = new Match("race", players);
AlignForDuel(race);
race.TryPlaceItem("speed", new(0, -3));
race.Input(1, 1, 1, 0, false);
race.Input(2, 2, -1, 0, false);
Advance(race, 40);
Check(race.PickupsThisTick.Count == 1 && race.Items.Count == 0
    && race.Players.Count(p => p.SpeedTicks > 0) == 1, "동시에 닿아도 한 명만 획득");

var speed = Collect("speed");
float start = speed.Players[0].X;
Advance(speed, buffDuration / 2);
float halfway = speed.Players[0].X;
speed.Input(1, 2, -1, 0, false);
Advance(speed, buffDuration / 2);
float end = speed.Players[0].X;
speed.Step();
Check(Math.Abs(halfway - start - 12.5f) < .001f && Math.Abs(end - start) < .001f
    && speed.Players[0].SpeedTicks == 0 && Math.Abs(end - speed.Players[0].X - 4f / 30) < .001f,
    "가속은 5초 동안 초당 5칸, 이후 초당 4칸");

var rapid = Collect("rapid");
rapid.Input(1, 2, 0, 1, true);
Advance(rapid, 9);
Check(rapid.Bullets.Count == 1, "속사 발사 간격 이전에는 추가 발사 안 됨");
rapid.Step();
Check(rapid.Bullets.Count == 2, "속사 중 기본 발사 간격은 12틱에서 9틱으로 단축");
rapid.Input(1, 3, 0, 0, false);
Advance(rapid, buffDuration - 10 - 1);
Check(rapid.Players[0].RapidTicks == 1, "속사는 획득 후 149틱까지 유지");
rapid.Step();
Check(rapid.Players[0].RapidTicks == 0, "속사는 5초가 지나면 종료");

var large = Collect("large");
large.Input(1, 2, 0, 0, false);
Advance(large, buffDuration - 2);
large.Input(1, 3, 0, 0, true);
large.Step();
Check(large.Players[0].LargeTicks == 1, "대형탄은 5초 만료 직전까지 적용");
Advance(large, 12);
Check(large.Bullets.Count == 2 && Math.Abs(large.Bullets[0].Radius - .27f) < .001f
    && Math.Abs(large.Bullets[1].Radius - .18f) < .001f, "효과가 끝나도 발사된 대형탄은 크기 유지");

var healing = new Match("healing", players);
AlignForDuel(healing);
healing.Input(2, 2, -1, 0, true);
Advance(healing, 13);
healing.Input(2, 3, 0, 0, false);
Advance(healing, 35);
healing.TryPlaceItem("heal", new(-4.45f, -3));
healing.Input(1, 1, 1, 0, false);
Advance(healing, 7);
Check(healing.Players[0].Hp == 85 && healing.PickupsThisTick.Single().Amount == 25, "회복으로 HP 25 증가");
healing.TryPlaceItem("heal", new(-3, -3));
Advance(healing, 11);
Check(healing.Players[0].Hp == 100 && healing.PickupsThisTick.Single().Amount == 15, "회복은 최대 HP 100까지 적용");

var duel = new Match("duel", players);
AlignForDuel(duel);
duel.Input(1, 1, 1, 0, true);
duel.Input(2, 2, -1, 0, true);
duel.Step();
duel.Input(1, 2, 0, 0, true);
duel.Input(2, 3, 0, 0, true);
Advance(duel, 100);
Check(duel.Outcome == "DRAW" && duel.Results.Count == 2
    && duel.Results.All(p => p.Hp == 0 && p.Rank == 1 && p.Kills == 1 && p.Points == 10),
    "마지막 두 명이 동시에 죽으면 처치 점수만 받고 공동 1위");
Check(duel.HitsThisTick.Count == 2 && duel.HitsThisTick.Select(h => h.Id).Distinct().Count() == 2
    && duel.HitsThisTick.All(h => h.Knockout && h.Damage == 20),
    "동시 탈락한 마지막 틱에도 두 사람의 피격이 각각 남음");
Check(duel.EliminationsThisTick.Count == 2 && duel.EliminationsThisTick.All(e => e.Cause == "shot" &&
    e.KillerId != e.Id && e.KillerId > 0) && duel.Results.All(s => s.WinBonus == 0 && s.KillPoints == 10),
    "동시 처치 알림과 무승부 점수 분리");

var leave = new Match("leave", players);
leave.Disconnect(2);
leave.Step();
var winner = leave.Results.Single(p => p.Id == 1);
var leaver = leave.Results.Single(p => p.Id == 2);
Check(leave.Outcome == "WIN" && winner.Rank == 1 && winner.Points == 30
    && leaver.Left && leaver.Rank == 2 && leaver.Points == 0, "한 명이 이탈하면 남은 플레이어 승리");
Check(leave.HitsThisTick.Count == 0, "접속 종료로 탈락하면 피격 연출을 보내지 않음");
Check(leave.EliminationsThisTick.Single() is { Id: 2, KillerId: 0, Cause: "disconnect" } &&
    winner.WinBonus == 30 && winner.KillPoints == 0, "이탈은 처치로 집계하지 않고 단독 승리 보너스만 부여");
leave.Disconnect(1);
leave.Step();
Check(leave.Tick == 1 && leave.Outcome == "WIN" && leave.Results.Count == 2
    && leave.Results.Sum(p => p.Points) == 30, "종료 후 이탈이나 추가 틱으로 결과 중복 계산 방지");

var empty = new Match("empty", players);
empty.Disconnect(1);
empty.Disconnect(2);
empty.Step();
Check(empty.Outcome == "VOID" && empty.Results.Count == 2
    && empty.Results.All(p => p.Left && p.Rank == 0 && p.Points == 0), "같은 틱에 모두 이탈하면 무효");

var clock = new Match("clock", players);
Advance(clock, minute - 1);
Check(!clock.Sudden && clock.Remaining == 61, "일반전 마지막 틱");
clock.Step();
Check(clock.Sudden && clock.Remaining == 60 && !clock.Finished, "60초 남았을 때 서든데스 시작");
Advance(clock, minute);
Check(clock.Tick == 2 * minute && clock.Remaining == 0 && clock.Outcome == "DRAW"
    && clock.Results.Count == 2 && clock.Results.All(p => p.Hp == 100 && p.Rank == 1),
    "제한 시간에 체력이 같으면 공동 1위");

var hp = new Match("hp", players);
AlignForDuel(hp);
int shotAt = hp.Tick;
hp.Input(1, 1, 1, 0, true);
hp.Step();
hp.Input(1, 2, 0, 0, false);
while (hp.Tick < shotAt + Match.TicksPerSecond && hp.HitsThisTick.Count == 0) hp.Step();
var hit = hp.HitsThisTick.Single();
var target = hp.Players.Single(p => p.Id == 2);
Check(hit.Id == target.Id && hit.Damage == 20 && !hit.Knockout && hit.X == target.X && hit.Y == target.Y,
    "피격 패킷에 실제 피해와 피격자의 서버 좌표를 사용");
Check(hit.Attackers.SequenceEqual(new[] { 1 }), "피해를 준 플레이어에게만 명중 표시");
hp.Step();
Check(hp.HitsThisTick.Count == 0, "새 피해가 없는 틱에는 이전 피격을 반복하지 않음");
Advance(hp, 2 * minute - hp.Tick);
Check(hp.Tick == 2 * minute && hp.Outcome == "WIN" && hp.Results[0].Id == 1
    && hp.Results[0].Hp == 100 && hp.Results[1].Hp == 80, "제한 시간에 체력이 다르면 HP가 높은 플레이어 승리");

CheckRailway();
CheckStorm();
CheckIce();
CheckRecords();

static void AlignForDuel(Match match)
{
    // 2번을 1번과 같은 높이로 이동시켜 수평 사격과 아이템 경합을 검사한다.
    match.Input(2, 0, 0, -1, false);
    Advance(match, 45);
    match.Input(2, 1, 0, 0, false);
}

void CheckOpening()
{
    var countdown = new Match("countdown", players);
    var before = countdown.Players;
    countdown.BeginCountdown();
    for (int i = 0; i < 90; i++)
    {
        if (countdown.Countdown != 3 - i / 30) throw new InvalidOperationException("경기 시작 초 표시");
        countdown.Input(1, i + 1, 1, 1, true);
        countdown.Step();
    }
    Check(countdown.Countdown == 0 && countdown.Tick == 0 && countdown.Remaining == 120 &&
        countdown.Players[0].X == before[0].X && countdown.Bullets.Count == 0,
        "시작 전 90틱 동안 이동과 공격을 막고 경기 시간 유지");
    countdown.Step();
    Check(countdown.Bullets.Count == 0 && countdown.Players[0].X == before[0].X, "카운트다운 입력을 예약하지 않음");
    countdown.Input(1, 1, 1, 0, true);
    countdown.Step();
    Check(countdown.Players[0].X > before[0].X && countdown.Bullets.Count == 1, "시작 신호 뒤 첫 입력 처리");
    foreach (var map in Match.AvailableMaps)
    foreach (int count in new[] { 2, 3, 4 })
    {
        var round = new Match("opening", roster.Take(count).Select(p => (p.Item1, p.Item2)).ToArray(), map.Id);
        var distances = round.Players.Select(p => p.X * p.X + p.Y * p.Y).ToArray();
        if (distances.Max() - distances.Min() > .0001f) throw new InvalidOperationException("시작 위치와 중심 거리");
        foreach (var a in round.Players)
        foreach (var b in round.Players.Where(x => x.Id != a.Id))
        {
            float dx = Math.Abs(a.X - b.X), dy = Math.Abs(a.Y - b.Y);
            float clearance = Math.Min(Math.Min(dx, dy), Math.Abs(dx - dy) / MathF.Sqrt(2));
            if (clearance <= .45f + .27f) throw new InvalidOperationException($"{map.Id} {count}인 시작 사선 겹침");
        }
        foreach (var p in round.Players) round.Input(p.Id, 1, 0, 0, true);
        Advance(round, 90);
        Check(round.Players.All(p => p.Hp == 100), $"{map.Name} {count}인 시작 위치에서 제자리 연사 시 전원 생존");
    }
}

void CheckRecords()
{
    Check(sameCharacter.Results.Single(p => p.Id == 12).EliminationOrder == 1 &&
          sameCharacter.Results.Single(p => p.Id == 54).EliminationOrder == 2 &&
          sameCharacter.Results[0].EliminationOrder == 0, "이탈한 순서와 생존자 구분");
    Check(duel.Results.All(p => p.EliminationOrder == 1 && p.OutTick == duel.Tick) &&
          duel.EndReason == "mutual_elimination", "동시 탈락은 같은 탈락 순서로 저장");
    Check(clock.Events.Count(e => e.Kind == "sudden_death" && e.Tick == minute) == 1 &&
          clock.Events.Last() is { Kind: "end", Cause: "time_limit" }, "서든데스 진입과 시간 만료 기록");
    Check(leave.Events.Select(e => e.Kind).SequenceEqual(new[] { "disconnect", "elimination", "end" })
          && empty.EndReason == "all_left", "접속 종료와 경기 무효 사유 기록");
    Check(healing.Events.Last() is { Kind: "pickup", Player: 1, Item: "heal", Heal: 15, Hp: 100 },
        "회복 아이템을 사용할 때 실제 회복량과 남은 체력을 기록");
    duel.PlayerIds[1] = "u:" + new string('a', 32);
    var record = MatchRecord.From(duel);
    var doc = MatchArchive.Document(record);
    var events = doc["events"].AsBsonArray;
    Check(doc["_id"].AsString == duel.MatchId && events.Count == duel.Events.Count &&
          events.Any(e => e["kind"] == "hit" && e["attackerId"] == duel.PlayerIds[1] &&
              e["playerId"] == record.KeyFor(2) && e["damage"] == 20 && e["hp"] == 0),
        "경기 ID와 참가자 ID로 MongoDB 피격 기록을 연결");
    Check(events.Select(e => e["tick"].AsInt32).SequenceEqual(duel.Events.Select(e => e.Tick)) &&
          MatchArchive.Describe(doc)[^1].Contains("동시 탈락"), "경기 상세 목록은 서버 틱 순서로 조회");
    var legacy = new MatchRecord("legacy", "plain", "WIN", DateTime.UtcNow, leave.Results);
    Check(legacy.KeyFor(1) == PlayerAccount.GuestKey("토끼") &&
          PlayerAccount.GuestKey("Fox") == PlayerAccount.GuestKey("fox") &&
          MatchArchive.Document(legacy)["events"].AsBsonArray.Count == 0, "이전 버전의 경기 기록은 게스트 전적으로 읽기");
    var password = Guid.NewGuid().ToString();
    var hash = PlayerDatabase.HashPassword(password);
    Check(hash != PlayerDatabase.HashPassword(password) && PlayerDatabase.Verify(password, hash) &&
          !PlayerDatabase.Verify(password + "0", hash) && !PlayerDatabase.Verify(password, "invalid"),
        "같은 비밀번호도 해시가 다르며 올바른 입력만 인증");
}

void CheckIce()
{
    const int second = Match.TicksPerSecond;
    var patterns = new HashSet<string>();
    for (int pattern = 0; pattern < IceFloor.Patterns; pattern++)
    {
        var floor = new IceFloor(pattern);
        var order = new List<int>();
        var remaining = Enumerable.Range(0, 15).ToHashSet();
        for (int step = 1; step <= 11; step++)
        {
            int tick = 8 * step * second;
            floor.Advance(tick - 2 * second);
            int cell = floor.State.Cracking;
            if (floor.State.Warning != 2 || !remaining.Contains(cell) ||
                (step <= 6 && cell % 5 is not (0 or 4)) || (step == 7 && cell != 7))
                throw new InvalidOperationException("빙판 경고 순서");
            var center = new System.Numerics.Vector2(cell % 5 * 4 - 8, 4 - cell / 5 * 4);
            if (floor.CanSpawn(center) || floor.IsWater(center)) throw new InvalidOperationException("경고 중 빙판");
            floor.Advance(tick - second);
            if (floor.State.Warning != 1 || floor.State.Cracking != cell) throw new InvalidOperationException("빙판 경고 시간");
            floor.Advance(tick);
            order.Add(cell);
            remaining.Remove(cell);
            if (!floor.IsWater(center) || floor.CanSpawn(center) || floor.State.Warning != 0 ||
                floor.State.BrokenMask != order.Sum(n => 1 << n))
                throw new InvalidOperationException("빙판 붕괴 판정");

            var visited = new HashSet<int>();
            var todo = new Queue<int>();
            todo.Enqueue(remaining.First());
            while (todo.TryDequeue(out int at))
            {
                if (!visited.Add(at)) continue;
                foreach (int next in remaining)
                    if (Math.Abs(next / 5 - at / 5) + Math.Abs(next % 5 - at % 5) == 1)
                        todo.Enqueue(next);
            }
            if (!remaining.SetEquals(visited)) throw new InvalidOperationException($"빙판 고립 {pattern}, {step}");
        }
        var final = floor.State;
        for (int tick = 88 * second + 1; tick <= 120 * second; tick++) floor.Advance(tick);
        if (remaining.Count != 4 || floor.State != final) throw new InvalidOperationException("마지막 4칸 유지");
        patterns.Add(string.Join(",", order));
    }
    Check(patterns.Count == 64, "빙판 64가지 순서의 704단계에서 경고 시간과 상하좌우 연결 확인");
    Check(IceFloor.Cell(new(-10, 6)) == 0 && IceFloor.Cell(new(10, -6)) == 14 &&
        IceFloor.Cell(new(0, 0)) == 7, "맵 가장자리와 정중앙의 빙판 번호");

    var fall = new Match("fall", players, "ice");
    fall.TryPlaceItem("heal", new(0, 0));
    Advance(fall, 56 * second);
    Check(fall.Ice?.BrokenMask == 0b10001_10101_10001 && fall.Items.All(p => IceFloor.Cell(new(p.X, p.Y)) != 7),
        "양 끝 열과 정중앙이 사라지면 8칸이 남고 물에 빠진 아이템은 사라짐");
    fall.Input(1, 1, -1, 0, false);
    Advance(fall, second);
    Check(fall.Finished && fall.Results[0].Id == 2 && fall.Results[0].Kills == 0 && !fall.Results[1].Left,
        "이미 무너진 칸에 들어가도 즉시 탈락하며 상대에게 킬을 주지 않음");

    var simultaneous = new Match("ice-draw", new[] { (1, "거북", "turtle"), (2, "여우", "fox") }, "ice");
    simultaneous.Input(1, 1, 1, 1, false);
    simultaneous.Input(2, 1, -1, -1, false);
    Advance(simultaneous, 42);
    simultaneous.Input(1, 2, 0, 0, false);
    simultaneous.Input(2, 2, 0, 0, false);
    Advance(simultaneous, 56 * second - 1 - simultaneous.Tick);
    Check(simultaneous.Ice is { Cracking: 7, Warning: 1 } && simultaneous.Players[0].Guarded,
        "정중앙 붕괴 직전까지 두 캐릭터 모두 생존");
    simultaneous.Step();
    Check(simultaneous.Outcome == "DRAW" && simultaneous.HitsThisTick.Count == 2 &&
        simultaneous.Results.All(p => p.Hp == 0 && p.Kills == 0), "방어 상태여도 낙하하고 마지막 두 명이 함께 빠지면 무승부");
}

void CheckStorm()
{
    const int second = Match.TicksPerSecond;
    var idle = new Match("four-idle", roster, "zone");
    Advance(idle, 120 * second);
    Check(idle.Outcome == "DRAW" && idle.EliminationsThisTick.Count == 4 &&
        idle.EliminationsThisTick.All(e => e.Cause == "storm" && e.KillerId == 0),
        "네 시작 지점의 자기장 피해 시점이 같아 제자리에 남은 전원이 동시에 탈락");
    var storm = new Match("storm", new[] { (1, "거북", "turtle"), (2, "여우", "fox") }, "zone");
    storm.TryPlaceItem("speed", new(-8, 4));
    storm.TryPlaceItem("heal", new(8, 4));
    Advance(storm, 60 * second - 1);
    Check(storm.SafeRadius < 0 && storm.Players.All(p => p.Hp == 100), "일반전에는 자기장 피해 없음");
    storm.Step();
    Check(storm.SafeRadius == 12 && storm.Sudden, "서든데스 시작 시 안전 반경 12칸");
    Advance(storm, 12 * second);
    Check(storm.Items.Count == 2 && storm.SafeRadius > 9.35f, "경계가 닿기 전까지 아이템 유지");
    Advance(storm, 6);
    Check(storm.Items.Count == 0 && !storm.TryPlaceItem("speed", new(-8, 4)),
        "움직이는 자기장이 아이템에 닿으면 즉시 제거하고 구역 밖 재생성 차단");
    Advance(storm, 85 * second - storm.Tick);
    Check(storm.Players.All(p => p.Hp == 95) && storm.Players[0].Guarded,
        "자기장 밖에서는 등껍질 방어와 관계없이 체력 5 감소");
    Advance(storm, second - 1);
    Check(storm.Players.All(p => p.Hp == 95), "같은 초에 자기장 피해가 반복되지 않음");
    storm.Step();
    Check(storm.Players.All(p => p.Hp == 90), "자기장 밖에 머무르면 초당 5 피해");
    Advance(storm, 18 * second);
    Check(storm.Outcome == "DRAW" && storm.Results.All(p => p.Kills == 0 && !p.Left),
        "자기장 동시 탈락은 무승부이며 킬 점수 없음");

    var inside = new Match("center", players, "zone");
    inside.TryPlaceItem("speed", new(-8, 4));
    inside.TryPlaceItem("rapid", new(8, 4));
    inside.Input(1, 1, 1, 0, false);
    inside.Input(2, 1, -1, 0, false);
    Advance(inside, 45);
    foreach (int id in new[] { 1, 2 }) inside.Input(id, 2, 0, id == 1 ? 1 : -1, false);
    Advance(inside, 22);
    foreach (int id in new[] { 1, 2 }) inside.Input(id, 3, 0, 0, false);
    Advance(inside, 60 * second - inside.Tick);
    for (int i = 1; i < 55 * second; i++)
    {
        float before = inside.SafeRadius;
        inside.Step();
        if (Math.Abs((before - inside.SafeRadius) - 12f / (55 * second)) > .00001f)
            throw new InvalidOperationException($"자기장 축소 속도 오류 {inside.Tick}");
    }
    Check(inside.SafeRadius > 0 && inside.Remaining == 6 && inside.Players.All(p => p.Hp == 100),
        "남은 5초 직전까지 55초 동안 매 틱 같은 속도로 축소");
    inside.Step();
    Check(inside.SafeRadius == 0 && inside.Remaining == 5 && inside.InStorm(System.Numerics.Vector2.Zero)
        && inside.Players.All(p => p.Hp == 95), "남은 5초에는 정중앙까지 위험 구역으로 전환");
    Check(inside.Items.Count == 0 && !inside.TryPlaceItem("heal", new(0, 0)), "안전 구역 소멸 후 아이템 없음");
    Advance(inside, 5 * second);
    Check(inside.SafeRadius == 0 && inside.Finished && inside.Results.All(p => p.Hp == 75),
        "마지막 5초 동안 전원에게 총 25 피해, 종료 시 중복 피해 없음");
}

void CheckRailway()
{
    const int second = Match.TicksPerSecond;
    var clock = new Match("schedule", players, "train");
    Check(clock.Players[0].Y * clock.Players[1].Y < 0 && !clock.TryPlaceItem("speed", new(0, 0)),
        "열차 맵 2인전은 선로 양쪽에서 시작하고 선로 위에는 아이템이 나오지 않음");
    int passes = 0, activeTicks = 0, warningTicks = 0;
    while (!clock.Finished)
    {
        clock.Step();
        if (clock.Train is { Warning: > 0 } warning)
        {
            warningTicks++;
            if (warning.Warning != 20 - (clock.Tick / second) % 20 || clock.Tick >= 117 * second)
                throw new InvalidOperationException("열차 경고 시각");
        }
        if (clock.Train is { Warning: 0 } train)
        {
            if (train.Front == -10) passes++;
            if (clock.Tick < 20 * second || clock.Tick % (20 * second) >= 10 * second)
                throw new InvalidOperationException("열차 통과 시각");
            activeTicks++;
        }
    }
    Check(passes == 5 && activeTicks == 5 * 10 * second && warningTicks == 5 * 3 * second,
        "20초부터 20초 간격으로 3초 예고 후 10초간 통과, 종료 직전 예고 없음");

    var guard = new Match("train-hit", new[] { (1, "거북", "turtle"), (2, "여우", "fox") }, "train");
    guard.Input(1, 1, 0, 1, false);
    Advance(guard, 22);
    guard.Input(1, 2, 0, 0, false);
    Advance(guard, 17 * second - guard.Tick);
    Check(guard.Train?.Warning == 3 && guard.Players[0].Guarded, "열차 경고 중에는 선로 위에서도 생존");
    Advance(guard, 3 * second + 10);
    Check(!guard.Finished && guard.Train?.Front < -6.45f, "기관차가 닿기 전까지 생존");
    guard.Step();
    Check(guard.Finished && guard.HitsThisTick.Single().Knockout && guard.HitsThisTick[0].Damage == 100 &&
        guard.Results[0].Id == 2 && guard.Results[0].Kills == 0 && !guard.Results[1].Left,
        "열차에 닿으면 등껍질 방어 중에도 즉시 탈락하며 킬을 주지 않음");

    var four = new[] { (1, "가"), (2, "나"), (3, "다"), (4, "라") };
    var cross = new Match("cross", four, "train");
    cross.Input(3, 1, 1, 0, false);
    Advance(cross, 8);
    cross.Input(3, 2, 0, 1, false);
    Advance(cross, 12);
    cross.Input(3, 3, 0, 0, false);
    cross.TryPlaceItem("speed", new(8, 5));
    cross.TryPlaceItem("rapid", new(8, -5));
    Advance(cross, 24 * second - cross.Tick);
    cross.Input(1, 1, 0, 0, true);
    cross.Step();
    cross.Input(1, 2, 0, 0, false);
    Advance(cross, 20);
    Check(cross.Train is { Front: > 10, Rear: < -10 } && cross.Players.Single(p => p.Id == 3).Hp == 80,
        "열차가 선로 전체를 덮고 있어도 건너편 캐릭터에게 총알이 도달");
    cross.Disconnect(2);
    cross.Disconnect(4);
    cross.Input(1, 3, 0, 1, false);
    cross.Input(3, 4, 0, -1, false);
    Advance(cross, 26);
    Check(cross.Outcome == "DRAW" && cross.HitsThisTick.Count == 2 && cross.Results.All(p => p.Kills == 0),
        "마지막 두 명이 같은 틱에 열차에 닿으면 무승부");

    var rear = new Match("train-rear", players, "train");
    rear.TryPlaceItem("speed", new(8, 5));
    rear.TryPlaceItem("rapid", new(8, -5));
    Advance(rear, 29 * second);
    rear.Input(1, 1, 0, 1, false);
    Advance(rear, 22);
    Check(rear.Train is { Rear: > 0 } && rear.Players[0].Alive && Math.Abs(rear.Players[0].Y) < .3f,
        "마지막 객차가 지나간 구간은 바로 통행 가능");
}

Match Collect(string kind)
{
    var game = new Match(kind, players);
    game.TryPlaceItem(kind, new(-4.45f, -3));
    game.Input(1, 1, 1, 0, false);
    Advance(game, 7);
    if (game.PickupsThisTick.Single().Kind != kind) throw new InvalidOperationException(kind);
    return game;
}

static void Advance(Match match, int ticks)
{
    for (int i = 0; i < ticks && !match.Finished; i++) match.Step();
}

static void Check(bool passed, string rule)
{
    if (!passed) throw new InvalidOperationException(rule);
    Console.WriteLine($"통과 - {rule}");
}
