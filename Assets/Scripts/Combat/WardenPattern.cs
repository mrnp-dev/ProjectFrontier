using System;

namespace ProjectFrontier.Combat
{
    public enum WardenMove
    {
        /// <summary>Lumbers toward the player.</summary>
        Walk = 0,
        /// <summary>Raises its fists; a ring on the floor shows where the slam will land.</summary>
        SlamWindup = 1,
        Slam = 2,
        /// <summary>Its core glows; a spread of spores follows.</summary>
        VolleyWindup = 3,
        Volley = 4,
        Recover = 5
    }

    public enum WardenEvent
    {
        None = 0,
        /// <summary>Damage everything within <see cref="WardenPattern.SlamRadius"/> of the boss now.</summary>
        SlamLanded = 1,
        /// <summary>Launch <see cref="WardenPattern.VolleyCount"/> spores toward the player now.</summary>
        VolleyFired = 2
    }

    /// <summary>
    /// The Mossback Warden's fight (#22): a slow walk, a telegraphed ground slam when the player is close, and a fan of
    /// slow spores when the player keeps away. Below 40% HP it gets a little quicker and the fan widens. Every attack has
    /// a long, readable wind-up and a recovery window to hit back in. Pure C#; the Unity side moves the boss and applies
    /// the events.
    /// </summary>
    public sealed class WardenPattern
    {
        public const float SlamRadius = 2.6f;
        public const float SlamTriggerRange = 2.8f;
        public const float SlamWindupSeconds = 0.95f;
        public const float VolleyWindupSeconds = 0.75f;
        public const float StrikeSeconds = 0.2f;
        public const float RecoverSeconds = 1.0f;
        public const float VolleyMinRange = 3.4f;
        public const float VolleyCooldownSeconds = 3.2f;
        public const int VolleyCount = 5;
        public const int EnragedVolleyCount = 7;
        public const float EnrageAt = 0.4f;
        public const float VolleySpreadDegrees = 70f;

        public WardenMove Move { get; private set; } = WardenMove.Walk;
        public float MoveTime { get; private set; }
        public bool Enraged { get; private set; }
        public int SlamsSinceVolley { get; private set; }

        public float WindupProgress
        {
            get
            {
                float total = Move == WardenMove.SlamWindup ? Windup(SlamWindupSeconds) : Move == WardenMove.VolleyWindup ? Windup(VolleyWindupSeconds) : 0f;
                return total > 0f ? Math.Min(1f, MoveTime / total) : 0f;
            }
        }

        public int CurrentVolleyCount => Enraged ? EnragedVolleyCount : VolleyCount;
        public bool IsWalking => Move == WardenMove.Walk;

        private float _volleyCd;

        public void Reset()
        {
            Move = WardenMove.Walk;
            MoveTime = 0f;
            Enraged = false;
            SlamsSinceVolley = 0;
            _volleyCd = 1.5f;
        }

        /// <param name="distanceToPlayer">Centre to centre.</param>
        /// <param name="hpFraction">Boss HP 0..1 (for the enrage).</param>
        public WardenEvent Tick(float dt, float distanceToPlayer, float hpFraction)
        {
            if (dt <= 0f) return WardenEvent.None;
            if (!Enraged && hpFraction <= EnrageAt) Enraged = true;
            MoveTime += dt;
            _volleyCd = Math.Max(0f, _volleyCd - dt);

            switch (Move)
            {
                case WardenMove.Walk:
                    // A volley after two slams in a row (variety, even if the player hugs it), a slam up close,
                    // or a volley when the player keeps away.
                    bool volleyReady = _volleyCd <= 0f;
                    if (volleyReady && SlamsSinceVolley >= 2) Enter(WardenMove.VolleyWindup);
                    else if (distanceToPlayer <= SlamTriggerRange) Enter(WardenMove.SlamWindup);
                    else if (volleyReady && distanceToPlayer >= VolleyMinRange && MoveTime >= 0.4f) Enter(WardenMove.VolleyWindup);
                    break;
                case WardenMove.SlamWindup:
                    if (MoveTime >= Windup(SlamWindupSeconds)) { Enter(WardenMove.Slam); SlamsSinceVolley++; return WardenEvent.SlamLanded; }
                    break;
                case WardenMove.VolleyWindup:
                    if (MoveTime >= Windup(VolleyWindupSeconds))
                    {
                        Enter(WardenMove.Volley);
                        SlamsSinceVolley = 0;
                        _volleyCd = VolleyCooldownSeconds;
                        return WardenEvent.VolleyFired;
                    }
                    break;
                case WardenMove.Slam:
                case WardenMove.Volley:
                    if (MoveTime >= StrikeSeconds) Enter(WardenMove.Recover);
                    break;
                case WardenMove.Recover:
                    if (MoveTime >= (Enraged ? RecoverSeconds * 0.8f : RecoverSeconds)) Enter(WardenMove.Walk);
                    break;
            }
            return WardenEvent.None;
        }

        /// <summary>Spore direction angle (degrees, relative to the aim) for volley shot <paramref name="index"/>.</summary>
        public float VolleyAngle(int index)
        {
            int n = CurrentVolleyCount;
            if (n <= 1) return 0f;
            float spread = Enraged ? VolleySpreadDegrees * 1.3f : VolleySpreadDegrees;
            return -spread * 0.5f + spread * index / (n - 1);
        }

        private float Windup(float seconds) => Enraged ? seconds * 0.8f : seconds;

        private void Enter(WardenMove m)
        {
            Move = m;
            MoveTime = 0f;
        }
    }
}
