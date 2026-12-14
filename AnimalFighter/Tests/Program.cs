using AnimalFighter;

var players = new[] { (1, "토끼"), (2, "여우") };
const int minute = 60 * Match.TicksPerSecond;
const int buffDuration = 5 * Match.TicksPerSecond;

var cover = new Match("cover", players);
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
race.TryPlaceItem("speed", new(0, -3));
race.Input(1, 1, 1, 0, false);
race.Input(2, 1, -1, 0, false);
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
healing.Input(2, 1, -1, 0, true);
Advance(healing, 13);
healing.Input(2, 2, 0, 0, false);
Advance(healing, 35);
healing.TryPlaceItem("heal", new(-4.45f, -3));
healing.Input(1, 1, 1, 0, false);
Advance(healing, 7);
Check(healing.Players[0].Hp == 85 && healing.PickupsThisTick.Single().Amount == 25, "회복으로 HP 25 증가");
healing.TryPlaceItem("heal", new(-3, -3));
Advance(healing, 11);
Check(healing.Players[0].Hp == 100 && healing.PickupsThisTick.Single().Amount == 15, "회복은 최대 HP 100까지 적용");

var duel = new Match("duel", players);
duel.Input(1, 1, 1, 0, true);
duel.Input(2, 1, -1, 0, true);
duel.Step();
duel.Input(1, 2, 0, 0, true);
duel.Input(2, 2, 0, 0, true);
Advance(duel, 100);
Check(duel.Outcome == "DRAW" && duel.Results.Count == 2
    && duel.Results.All(p => p.Hp == 0 && p.Rank == 1 && p.Kills == 1 && p.Points == 10),
    "마지막 두 명이 동시에 죽으면 처치 점수만 받고 공동 1위");
Check(duel.HitsThisTick.Count == 2 && duel.HitsThisTick.Select(h => h.Id).Distinct().Count() == 2
    && duel.HitsThisTick.All(h => h.Knockout && h.Damage == 20),
    "동시 탈락한 마지막 틱에도 두 사람의 피격이 각각 남음");

var leave = new Match("leave", players);
leave.Disconnect(2);
leave.Step();
var winner = leave.Results.Single(p => p.Id == 1);
var leaver = leave.Results.Single(p => p.Id == 2);
Check(leave.Outcome == "WIN" && winner.Rank == 1 && winner.Points == 30
    && leaver.Left && leaver.Rank == 2 && leaver.Points == 0, "한 명이 이탈하면 남은 플레이어 승리");
Check(leave.HitsThisTick.Count == 0, "접속 종료로 탈락하면 피격 연출을 보내지 않음");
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
hp.Input(1, 1, 1, 0, true);
hp.Step();
hp.Input(1, 2, 0, 0, false);
while (hp.Tick < Match.TicksPerSecond && hp.HitsThisTick.Count == 0) hp.Step();
var hit = hp.HitsThisTick.Single();
var target = hp.Players.Single(p => p.Id == 2);
Check(hit.Id == target.Id && hit.Damage == 20 && !hit.Knockout && hit.X == target.X && hit.Y == target.Y,
    "피격 패킷에 실제 피해와 피격자의 서버 좌표를 사용");
hp.Step();
Check(hp.HitsThisTick.Count == 0, "새 피해가 없는 틱에는 이전 피격을 반복하지 않음");
Advance(hp, 2 * minute - hp.Tick);
Check(hp.Tick == 2 * minute && hp.Outcome == "WIN" && hp.Results[0].Id == 1
    && hp.Results[0].Hp == 100 && hp.Results[1].Hp == 80, "제한 시간에 체력이 다르면 HP가 높은 플레이어 승리");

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
