using System;

namespace AnimalFighter.Client
{
    // 두 클라이언트는 같은 960 x 640 좌표계를 사용한다.
    sealed class LobbyProfile
    {
        const int PageSize = 8;
        Packet detail;
        string matchId;
        int page;
        double nextRefresh;
        public bool ShowingDetail => matchId != null;
        public bool HasPrevious => page > 0;
        public bool HasNext => (page + 1) * PageSize < (detail?.EventLines?.Length ?? 0);
        public void Refresh(ArenaConnection connection, double now, bool force = false)
        {
            if (ShowingDetail || (!force && now < nextRefresh)) return;
            nextRefresh = now + 10;
            _ = connection.Send(new Packet { Type = "profile" });
        }
        public void Previous() { if (HasPrevious) page--; }
        public void Next() { if (HasNext) page++; }
        public void Close()
        {
            detail = null;
            matchId = null;
            page = 0;
        }
        public Packet Open(RecentMatch entry)
        {
            Close();
            matchId = entry.MatchId;
            return new Packet { Type = "timeline", MatchId = matchId };
        }
        public void Receive(Packet packet)
        {
            if (packet.MatchId == matchId) detail = packet;
        }

        public enum Tone { Normal, Subtle, Gold, Green }
        public delegate void Label(string value, int x, int y, int w, int h, int size, Tone tone = Tone.Normal, bool bold = false);
        public delegate void Panel(int x, int y, int w, int h, bool dark);

        public void Draw(Packet data, MapInfo[] maps, Label text, Panel panel)
        {
            if (ShowingDetail)
            {
                text("경기 기록", 60, 20, 245, 52, 32, Tone.Normal, true);
                text(matchId, 310, 20, 580, 52, 16, Tone.Subtle);
                var lines = detail?.EventLines ?? Array.Empty<string>();
                if (lines.Length == 0) text(detail?.Message ?? "조회 중입니다.", 60, 95, 825, 46, 19, Tone.Subtle);
                for (int i = 0; i < PageSize && page * PageSize + i < lines.Length; i++)
                {
                    int y = 86 + i * 51;
                    panel(60, y, 838, 46, i % 2 == 1);
                    text(lines[page * PageSize + i], 75, y, 809, 46, 17);
                }
                int pages = Math.Max(1, (lines.Length + PageSize - 1) / PageSize);
                text($"{page + 1} / {pages}", 382, 509, 95, 52, 18, Tone.Green, true);
                text("경기 시작부터 지난 시간과 서버 틱 순서로 표시됩니다.", 60, 573, 825, 40, 17, Tone.Subtle);
                return;
            }
            text("누적 랭킹", 60, 20, 240, 52, 32, Tone.Normal, true);
            text("TOP 10", 367, 26, 95, 42, 21, Tone.Green, true);
            text("최근 경기", 505, 20, 230, 52, 32, Tone.Normal, true);
            text("처치당 10점    단독 승리 30점    생존 중 이탈 시 0점", 60, 573, 840, 40, 17, Tone.Subtle);
            if (data == null)
            {
                text("전적을 불러오는 중입니다.", 60, 95, 810, 50, 19, Tone.Subtle);
                return;
            }

            var top = data.Top ?? Array.Empty<RankEntry>();
            if (!data.RankOnline || top.Length == 0)
                text(data.RankOnline ? "아직 등록된 점수가 없습니다." : "Redis에 연결할 수 없습니다.", 62, 93, 410, 40, 17, Tone.Subtle);
            for (int i = 0; i < top.Length; i++)
            {
                var row = top[i];
                int y = 86 + 41 * i;
                panel(60, y, 422, 37, row.IsMe);
                text((row.Tied ? "공동 " : "") + row.Rank + "위", 70, y, 79, 37, row.Tied ? 14 : 17, row.Rank <= 3 ? Tone.Gold : Tone.Subtle, true);
                var name = row.Name.Length > 10 ? row.Name.Substring(0, char.IsHighSurrogate(row.Name[9]) ? 9 : 10) + "…" : row.Name;
                text(name, 151, y, 180, 37, 16, row.IsMe ? Tone.Green : Tone.Normal, true);
                if (row.Guest) text("게스트", 332, y, 52, 37, 13, Tone.Subtle);
                text(row.Points + "점", 390, y, 90, 37, 16, Tone.Gold, true);
            }
            var mine = data.Mine;
            string personal = !data.RankOnline ? "내 순위 조회 불가" : mine == null || mine.Rank == 0
                ? "내 순위    첫 경기 대기 중" : $"내 순위    {(mine.Tied ? "공동 " : "")}{mine.Rank}위     {mine.Points}점";
            text(personal, 243, 509, 305, 52, 18, Tone.Green, true);

            var recent = data.Recent ?? Array.Empty<RecentMatch>();
            if (!data.HistoryOnline || recent.Length == 0)
                text(data.HistoryOnline ? "아직 플레이한 경기가 없습니다." : "MongoDB에 연결할 수 없습니다.", 506, 93, 390, 40, 17, Tone.Subtle);
            for (int i = 0; i < recent.Length; i++)
            {
                var match = recent[i];
                int y = 86 + i * 82;
                panel(505, y, 392, 77, false);
                text(match.Summary(maps), 519, y + 4, 288, 35, 16, Tone.Normal, true);
                text($"{match.Kills}킬    +{match.Points}점", 519, y + 38, 260, 32, 16, Tone.Gold);
            }
        }
    }
}
