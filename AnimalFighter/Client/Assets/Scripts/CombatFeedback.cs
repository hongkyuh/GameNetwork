using System;
using System.Collections.Generic;

namespace AnimalFighter.Client
{
    public sealed class Impact
    {
        public readonly int Id, Damage;
        public readonly float X, Y;
        public readonly bool Knockout;
        private readonly double started;

        public Impact(HitEvent hit, double now)
        {
            Id = hit.Id;
            Damage = hit.Damage;
            X = hit.X;
            Y = hit.Y;
            Knockout = hit.Knockout;
            started = now;
        }

        public float Age(double now) => (float)Math.Max(0, now - started);
    }

    public sealed class CombatFeedback
    {
        private readonly List<Impact> impacts = new List<Impact>();
        private double suddenStarted = -1;
        public IReadOnlyList<Impact> Impacts => impacts;

        public void Reset()
        {
            impacts.Clear();
            suddenStarted = -1;
        }

        public void Hit(HitEvent hit, double now)
        {
            if (hit.Damage > 0) impacts.Add(new Impact(hit, now));
        }

        public void Prune(double now)
        {
            for (int i = impacts.Count - 1; i >= 0; i--)
                if (impacts[i].Age(now) >= 0.65f) impacts.RemoveAt(i);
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
