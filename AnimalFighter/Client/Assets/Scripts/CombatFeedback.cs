using System;
using System.Collections.Generic;

namespace AnimalFighter.Client
{
    public sealed class Impact
    {
        public readonly int Id, Damage;
        public readonly float X, Y;
        public readonly bool Knockout, MyHit;
        private readonly double started;

        public Impact(HitEvent hit, int me, double now)
        {
            Id = hit.Id;
            Damage = hit.Damage;
            X = hit.X;
            Y = hit.Y;
            Knockout = hit.Knockout;
            MyHit = hit.Attackers != null && Array.IndexOf(hit.Attackers, me) >= 0;
            started = now;
        }

        public float Age(double now) => (float)Math.Max(0, now - started);
    }

    public sealed class KnockoutNotice
    {
        public readonly Elimination Event;
        public readonly double Time;
        public readonly int Slot;
        public readonly string Label, Detail;
        public readonly bool Mine;

        public KnockoutNotice(Elimination entry, Player[] players, int me, double now)
        {
            Event = entry;
            Time = now;
            Slot = Array.Find(players, p => p.Id == entry.Id)?.Slot ?? 0;
            Mine = entry.KillerId == me;
            string Name(int id)
            {
                var p = Array.Find(players, person => person.Id == id);
                if (p == null) return "참가자";
                string name = p.Name ?? "";
                if (name.Length > 7) name = name.Substring(0, char.IsHighSurrogate(name[6]) ? 6 : 7) + "…";
                return name;
            }
            string victim = Name(entry.Id);
            if (entry.KillerId > 0)
            {
                Label = Mine ? "내 처치" : "처치";
                Detail = Name(entry.KillerId) + "  →  " + victim;
                return;
            }
            Label = entry.Cause == "disconnect" ? "이탈" : "탈락";
            string cause = entry.Cause switch
            {
                "train" => "열차 충돌", "ice" => "빙판 붕괴", "storm" => "자기장",
                "disconnect" => "접속 종료", _ => "탈락"
            };
            Detail = victim + "  ·  " + cause;
        }
    }

    public sealed class CombatFeedback
    {
        private readonly List<Impact> impacts = new List<Impact>();
        private readonly List<KnockoutNotice> notices = new List<KnockoutNotice>();
        private double suddenStarted = -1;
        public IReadOnlyList<Impact> Impacts => impacts;
        public IReadOnlyList<KnockoutNotice> Notices => notices;
        public int MyKills { get; private set; }
        public int Countdown { get; private set; }
        public double PhaseBegan { get; private set; }
        public double ShowUntil { get; private set; }

        public void Reset(int countdown = 0, double now = 0)
        {
            impacts.Clear();
            notices.Clear();
            MyKills = 0;
            Countdown = countdown;
            PhaseBegan = now;
            ShowUntil = 0;
            suddenStarted = -1;
        }

        public bool Record(Packet packet, Player[] players, int me, double now)
        {
            bool scored = false;
            foreach (var hit in packet.Hits ?? Array.Empty<HitEvent>())
                if (hit.Damage > 0) impacts.Add(new Impact(hit, me, now));
            foreach (var entry in packet.Eliminations ?? Array.Empty<Elimination>())
            {
                var notice = new KnockoutNotice(entry, players, me, now);
                notices.Add(notice);
                ShowUntil = now + 1.15;
                if (notice.Mine)
                {
                    scored = true;
                    MyKills++;
                }
            }
            return scored;
        }

        public void Prune(double now)
        {
            for (int i = impacts.Count - 1; i >= 0; i--)
                if (impacts[i].Age(now) >= 0.65f) impacts.RemoveAt(i);
            for (int i = notices.Count - 1; i >= 0; i--)
                if (now - notices[i].Time >= 3) notices.RemoveAt(i);
        }

        public void SetSudden(bool sudden, double now)
        {
            if (sudden && suddenStarted < 0) suddenStarted = now;
        }

        public float Intro(double now)
        {
            if (suddenStarted < 0) return 0;
            return (float)Math.Min(1, Math.Max(0, (1.55 - (now - suddenStarted)) / 0.4));
        }

        public float Pulse(double now, int remaining)
        {
            if (suddenStarted < 0) return 0;
            double seconds = now - suddenStarted;
            double period = remaining <= 10 ? 0.8 : 1.6;
            return (float)(0.5 - 0.5 * Math.Cos(seconds * 2 * Math.PI / period));
        }
    }
}
