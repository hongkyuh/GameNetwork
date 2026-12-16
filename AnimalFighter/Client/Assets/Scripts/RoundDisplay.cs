using System;

namespace AnimalFighter.Client
{
    // 양쪽 클라이언트에서 같은 색상과 위치를 사용한다. 화면 기준은 960 x 640이다.
    readonly struct RoundDisplay
    {
        const int Ink = 0x102522, Pine = 0x26483B, Cream = 0xFCEEC9, Fog = 0xC0D0B8;
        const int Gold = 0xFFBE53, Leaf = 0xAEDF7E, Ember = 0xFF8763, Sky = 0x7CDCFF;
        public delegate void Panel(float x, float y, float w, float h, int rgb, float opacity = 1);
        public delegate void Caption(string value, float x, float y, float w, float h, int size, int rgb,
            bool bold = true, bool center = false, float opacity = 1);
        public delegate void Avatar(Score score, float x, float y, float size);
        readonly Panel box;
        readonly Caption text;
        readonly Avatar avatar;

        public RoundDisplay(Panel panel, Caption caption, Avatar portrait)
        {
            box = panel;
            text = caption;
            avatar = portrait;
        }

        static float Clamp(float value) => Math.Max(0, Math.Min(1, value));

        public void Flash(Player p, float x, float y, int tick)
        {
            int age = tick - p.ShotTick;
            if (p.ShotTick == 0 || age < 0 || age >= 3) return;
            float scale = p.ShotDx * p.ShotDy == 0 ? 1f : .7071f;
            float dx = p.ShotDx * scale, dy = -p.ShotDy * scale;
            float px = x + dx * 24, py = y + dy * 24;
            float a = 1 - age * .28f;
            box(px - 6, py - 6, 12, 12, Gold, a);
            box(px - 3, py - 3, 6, 6, 0xFFFFEF, a);
            for (int i = -1; i <= 1; i++)
            {
                float travel = i == 0 ? 12 : 7;
                box(px + dx * travel - dy * i * 9 - 2, py + dy * travel + dx * i * 9 - 2, 4, 4, Cream, a);
            }
        }

        public void HitMarker(float x, float y, float age, bool knockout)
        {
            if (age >= .19f) return;
            float alpha = Clamp((.19f - age) * 12);
            int color = knockout ? Gold : 0xFFFFFF;
            for (int k = 0; k < 4; k++)
            {
                int dx = k % 2 == 0 ? -1 : 1, dy = k < 2 ? -1 : 1;
                for (int i = 3; i >= 0; i--)
                {
                    float distance = 10 + 2 * i + 5 * Clamp(1 - age * 18);
                    float px = x + dx * distance, py = y + dy * distance;
                    box(px - 3, py - 3, 6, 6, Ink, .8f * alpha);
                    box(px - 2, py - 2, 4, 4, color, alpha);
                }
            }
        }

        public void Burst(KnockoutNotice notice, double now, float x, float y)
        {
            float t = (float)(now - notice.Time);
            if (t < 0 || t >= .64f || notice.Event.Cause == "disconnect") return;
            float a = Clamp((.64f - t) * 4);
            int tint = ArenaTiles.PlayerColor(notice.Slot);
            for (int i = 0; i < 16; i++)
            {
                double angle = i * Math.PI / 8 + notice.Slot;
                float radius = 6 + (i % 3 * 45 + 100) * t * (1 - t * .6f);
                float px = x + (float)Math.Cos(angle) * radius;
                float py = y + (float)Math.Sin(angle) * radius + t * (210 * t - 92);
                if (px < 65 || px > 892 || py < 87 || py > 579) continue;
                float size = (i % 2 == 0 ? 7 : 4) * (1 - .5f * t);
                box(px, py, size, size, i % 4 == 0 ? Cream : tint, a);
            }
        }

        public void Hud(CombatFeedback feedback, int kills, double now)
        {
            float age = (float)(now - feedback.PhaseBegan);
            int count = feedback.Countdown;
            if (count > 0)
            {
                box(358, 249, 244, 144, Ink, .94f);
                text("경기 시작까지", 358, 258, 244, 28, 17, Fog, true, true);
                text(count.ToString(), 358, 277, 244, 95, 62 + (int)(12 * Clamp(1 - age * 6)), Gold, true, true);
                for (int i = 0; i < 3; i++)
                    box(389 + 63 * i, 372, 56, 5, i < 4 - count ? Gold : Pine);
            }
            else if (age < .74f && feedback.Notices.Count == 0)
            {
                float a = Clamp((.74f - age) * 4);
                box(373, 100, 214, 56, Ink, .90f * a);
                box(373, 100, 5, 56, Leaf, a);
                box(582, 100, 5, 56, Leaf, a);
                text("START", 373, 99, 214, 56, 31, Leaf, true, true, a);
            }
            text("처치   " + Math.Max(kills, feedback.MyKills), 716, 590, 85, 44, 17, Gold, true, true);
        }

        public void DrawNotices(CombatFeedback feedback, double now, bool compact = false)
        {
            var notices = feedback.Notices;
            for (int row = 0; row < Math.Min(3, notices.Count); row++)
            {
                var entry = notices[notices.Count - 1 - row];
                float t = (float)(now - entry.Time);
                float alpha = Clamp((3 - t) * 2.5f);
                float x = 590 + 12 * Clamp(1 - t * 8), y = compact ? 5 + row * 25 : 91 + row * 34;
                int height = compact ? 23 : 30;
                int tint = entry.Mine ? Gold : entry.Event.KillerId > 0 ? Leaf : Ember;
                box(x, y, 302, height, Ink, alpha * .88f);
                box(x, y, 4, height, tint, alpha);
                text(entry.Label, x + 5, y, 57, height, 14, tint, true, true, alpha);
                text(entry.Detail, x + 65, y, 235, height, 14, entry.Mine ? Gold : Cream, true, false, alpha);
            }
        }

        public void Results(Score[] scores, int me, string outcome, CombatFeedback feedback, double now, double began)
        {
            Score mine = Array.Find(scores, s => s.Id == me);
            if (mine == null) return;
            bool tied = outcome == "DRAW", invalid = outcome == "VOID";
            bool won = outcome == "WIN" && mine.Rank == 1;
            bool drew = tied && mine.Rank == 1;
            int accent = invalid ? Fog : drew ? Sky : won ? Gold : Ember;
            string title = invalid ? "경기 무효" : drew ? "무승부" : won ? "승리" : "패배";
            Score winner = Array.Find(scores, s => s.Rank == 1) ?? mine;
            var featured = invalid || tied ? mine : winner;
            string subtitle = invalid ? "모든 참가자가 이탈했습니다." : tied
                ? (drew ? "공동 1위" : "공동 우승") + "    " + Array.FindAll(scores, s => s.Rank == 1).Length + "명"
                : "우승    " + winner.Name;
            float t = Clamp((float)(now - began) / .48f);
            float rise = 1 - (1 - t) * (1 - t);
            text("경기 결과", 58, 20, 470, 54, 31, Cream);
            if (feedback.Notices.Count > 0) DrawNotices(feedback, now, true);
            else text("ANIMAL FIGHTER", 712, 22, 185, 48, 17, Fog, true, true);
            box(60, 84, 838, 140, Ink);
            box(60, 84, 6, 140, accent);
            box(80, 98, 118, 112, Pine);
            float size = 82 + 19 * rise;
            float lift = won || drew ? (float)Math.Sin(t * Math.PI) * 12 : 0;
            avatar(featured, 139 - size / 2, 154 - size / 2 - lift, size);
            if (won || drew)
            {
                for (int i = 0; i < 10; i++)
                {
                    float px = 82 + (i * 43 % 109);
                    float py = 95 + (i * 71 % 72) + rise * 48;
                    box(px, py, 4, 6, i % 2 == 0 ? accent : Leaf, 1 - t);
                }
            }
            text(title, 219, 94 + (1 - rise) * 8, 341, 72, 44, accent);
            text(subtitle, 222, 164, 388, 41, 19, Cream);
            box(625, 105, 2, 98, Pine);
            text("이번 경기 획득 점수", 640, 100, 240, 36, 16, Fog, true, true);
            text("+" + mine.Points + "점", 640, 130, 240, 78, 41, Leaf, true, true);

            text("순위", 67, 235, 63, 40, 16, Fog, true, true);
            text("참가자", 146, 235, 235, 40, 16, Fog);
            text("처치", 424, 235, 64, 40, 16, Fog, true, true);
            text("남은 HP", 494, 235, 86, 40, 16, Fog, true, true);
            text("처치 점수", 583, 235, 93, 40, 16, Fog, true, true);
            text("승리 보너스", 677, 235, 118, 40, 16, Fog, true, true);
            text("합계", 796, 235, 94, 40, 16, Fog, true, true);
            for (int i = 0; i < scores.Length; i++)
            {
                var s = scores[i];
                bool self = s.Id == me;
                float y = 278 + i * 52;
                box(60, y, 838, 47, self ? 0x365741 : Pine);
                if (self) box(60, y, 5, 47, Leaf);
                text(s.Rank == 0 ? "-" : s.Rank + "위", 67, y, 63, 47, 18, s.Rank == 1 ? Gold : Cream, true, true);
                text(s.Slot.ToString(), 133, y, 22, 47, 16, ArenaTiles.PlayerColor(s.Slot), true, true);
                avatar(s, 161, y + 5, 37);
                text(s.Name, 207, y, 159, 47, 17, self ? Gold : Cream, self);
                text(s.Left ? "이탈" : self ? "나" : "", 367, y, 50, 47, 14, s.Left ? Ember : Leaf, true, true);
                text(s.Kills.ToString(), 424, y, 64, 47, 17, Cream, false, true);
                text(s.Hp.ToString(), 494, y, 86, 47, 17, Cream, false, true);
                text("+" + s.KillPoints, 583, y, 93, 47, 17, Cream, false, true);
                text("+" + s.WinBonus, 677, y, 118, 47, 17, s.WinBonus > 0 ? Gold : Fog, true, true);
                text("+" + s.Points, 796, y, 94, 47, 20, Leaf, true, true);
            }
            text("처치당 10점    단독 승리 30점", 60, 510, 472, 52, 17, Fog, false);
        }
    }
}
