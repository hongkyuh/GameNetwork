using AnimalFighter;

var players = new[] { (1, "토끼"), (2, "여우") };
const int minute = 60 * Match.TicksPerSecond;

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

static void Advance(Match match, int ticks)
{
    for (int i = 0; i < ticks && !match.Finished; i++) match.Step();
}

static void Check(bool passed, string rule)
{
    if (!passed) throw new InvalidOperationException(rule);
    Console.WriteLine($"통과 - {rule}");
}
