using System;

namespace ProjectFrontier.Combat
{
    public enum EnemyAction
    {
        Idle = 0,
        Wander = 1,
        Chase = 2,
        /// <summary>Ranged enemies back off to their preferred distance.</summary>
        Kite = 3,
        /// <summary>Went too far from its spawn: walks back and forgets the target (cozy: nothing chases you across the floor).</summary>
        Return = 4,
        Windup = 5,
        Strike = 6,
        Recover = 7,
        Stagger = 8
    }

    /// <summary>What an enemy knows when it thinks. Filled by the Unity side from the spatial hash.</summary>
    public struct EnemySenses
    {
        public bool HasTarget;
        public float TargetDistance;
        public float HomeDistance;

        public EnemySenses(bool hasTarget, float targetDistance, float homeDistance)
        {
            HasTarget = hasTarget;
            TargetDistance = targetDistance;
            HomeDistance = homeDistance;
        }
    }

    [Flags]
    public enum EnemyEvent
    {
        None = 0,
        /// <summary>The wind-up finished: melee lunge / charge starts, a ranged enemy fires now.</summary>
        StrikeBegan = 1,
        StrikeEnded = 2,
        Died = 4
    }

    /// <summary>
    /// Utility AI scoring (#22). Each candidate action gets a 0..1 score from simple curves over distance, leash and
    /// cooldown; the current action gets a small bonus so enemies don't dither between two close scores.
    /// </summary>
    public static class UtilityScorer
    {
        public const float Commitment = 0.08f;
        public const float LeashFactor = 1.6f;

        public static float LeashRange(EnemyDef def) => def.AggroRange * LeashFactor;

        public static float Score(EnemyAction action, EnemyDef def, in EnemySenses s, bool attackReady)
        {
            bool leashed = s.HomeDistance > LeashRange(def);
            switch (action)
            {
                case EnemyAction.Return:
                    return leashed ? 1f : 0f;
                case EnemyAction.Idle:
                    return 0.12f;
                case EnemyAction.Wander:
                    return s.HasTarget && s.TargetDistance <= def.AggroRange ? 0f : 0.15f;
                case EnemyAction.Chase:
                {
                    if (!s.HasTarget || s.TargetDistance > def.AggroRange) return 0f;
                    float closeness = 1f - s.TargetDistance / Math.Max(0.01f, def.AggroRange);
                    float score = 0.35f + 0.5f * closeness;
                    if (def.Style == EnemyAttackStyle.Ranged && s.TargetDistance <= def.PreferredRange) score = 0.1f;
                    return score;
                }
                case EnemyAction.Kite:
                    if (def.Style != EnemyAttackStyle.Ranged || !s.HasTarget) return 0f;
                    return s.TargetDistance < def.PreferredRange * 0.7f ? 0.88f : 0f;
                case EnemyAction.Windup:
                    if (!attackReady || !s.HasTarget || s.TargetDistance > def.AttackRange) return 0f;
                    return 0.95f;
                default:
                    return 0f;
            }
        }

        private static readonly EnemyAction[] Candidates =
            { EnemyAction.Return, EnemyAction.Windup, EnemyAction.Kite, EnemyAction.Chase, EnemyAction.Wander, EnemyAction.Idle };

        public static EnemyAction Choose(EnemyDef def, in EnemySenses s, bool attackReady, EnemyAction current)
        {
            EnemyAction best = EnemyAction.Idle;
            float bestScore = -1f;
            for (int i = 0; i < Candidates.Length; i++)
            {
                EnemyAction a = Candidates[i];
                float score = Score(a, def, s, attackReady);
                if (score <= 0f) continue;
                if (a == current) score += Commitment;
                if (score > bestScore) { bestScore = score; best = a; }
            }
            return best;
        }
    }

    /// <summary>
    /// Spreads AI thinking over frames (#22 "staggered"): agent i thinks on frames where (i + frame) % interval == 0, so
    /// with an interval of 4 a quarter of the enemies decide each frame while all of them still move every frame.
    /// </summary>
    public static class StaggeredScheduler
    {
        public const int DefaultInterval = 4;

        public static bool ShouldThink(int agentIndex, int frame, int interval = DefaultInterval)
        {
            if (interval <= 1) return true;
            int v = (agentIndex + frame) % interval;
            return v == 0;
        }
    }

    /// <summary>
    /// One enemy's decision state (#22). Free choices (chase, kite, wander, return) are re-scored on think frames; an
    /// attack, once started, plays out as Windup → Strike → Recover and can't be cancelled by thinking (that's the
    /// telegraph the player reads). A hit staggers light enemies, which also cancels a wind-up (forgiving, cozy).
    /// Pooled with the enemy object: <see cref="Reset"/> reuses it, nothing allocates per frame.
    /// </summary>
    public sealed class EnemyBrain
    {
        public const float StaggerSeconds = 0.28f;

        public EnemyDef Def { get; private set; }
        public EnemyAction Action { get; private set; }
        public float StateTime { get; private set; }
        public int Hp { get; private set; }
        /// <summary>Floor-scaled max HP for this spawn (see <see cref="FloorScaling"/>).</summary>
        public int MaxHp { get; private set; }
        /// <summary>Floor-scaled damage for this spawn; 0 means the enemy deals no damage.</summary>
        public int Damage { get; private set; }
        public bool IsDead => Hp <= 0;
        public float HpFraction => Def != null ? (float)Hp / MaxHp : 0f;
        public bool AttackReady => _cooldown <= 0f;
        public bool IsCommitted => Action == EnemyAction.Windup || Action == EnemyAction.Strike || Action == EnemyAction.Recover || Action == EnemyAction.Stagger;
        /// <summary>0..1 through the wind-up (drives the telegraph flash).</summary>
        public float WindupProgress => Action == EnemyAction.Windup && Def.WindupSeconds > 0f ? Math.Min(1f, StateTime / Def.WindupSeconds) : 0f;

        private float _cooldown;

        public void Reset(EnemyDef def, float hpMultiplier = 1f, float damageMultiplier = 1f)
        {
            Def = def ?? throw new ArgumentNullException(nameof(def));
            MaxHp = FloorScaling.Scale(def.MaxHp, hpMultiplier);
            Damage = def.Damage == 0 ? 0 : FloorScaling.Scale(def.Damage, damageMultiplier);
            Hp = MaxHp;
            Action = EnemyAction.Idle;
            StateTime = 0f;
            _cooldown = 0.6f;   // a beat before the first attack
        }

        /// <summary>Think frame: pick a new free action (ignored while committed to an attack or stagger).</summary>
        public void Think(in EnemySenses senses)
        {
            if (IsDead || IsCommitted) return;
            if (Action == EnemyAction.Return && senses.HomeDistance > 1f) return;   // finish walking home
            EnemyAction next = UtilityScorer.Choose(Def, senses, AttackReady, Action);
            if (next != Action) Enter(next);
        }

        public EnemyEvent Tick(float dt)
        {
            if (IsDead || dt <= 0f) return EnemyEvent.None;
            StateTime += dt;
            _cooldown = Math.Max(0f, _cooldown - dt);
            switch (Action)
            {
                case EnemyAction.Windup:
                    if (StateTime >= Def.WindupSeconds) { Enter(EnemyAction.Strike); return EnemyEvent.StrikeBegan; }
                    break;
                case EnemyAction.Strike:
                    if (StateTime >= Def.ActiveSeconds) { Enter(EnemyAction.Recover); return EnemyEvent.StrikeEnded; }
                    break;
                case EnemyAction.Recover:
                    if (StateTime >= Def.RecoverSeconds) { _cooldown = Def.CooldownSeconds; Enter(EnemyAction.Idle); }
                    break;
                case EnemyAction.Stagger:
                    if (StateTime >= StaggerSeconds) Enter(EnemyAction.Idle);
                    break;
            }
            return EnemyEvent.None;
        }

        /// <summary>Applies damage; returns <see cref="EnemyEvent.Died"/> on the killing blow.</summary>
        public EnemyEvent TakeHit(int damage)
        {
            if (IsDead || damage <= 0) return EnemyEvent.None;
            Hp = Math.Max(0, Hp - damage);
            if (Hp == 0) return EnemyEvent.Died;
            // Light enemies flinch, which also cancels a wind-up. Mid-strike and the boss keep going.
            if (Def.KnockbackResist < 0.9f && Action != EnemyAction.Strike)
            {
                if (Action == EnemyAction.Windup) _cooldown = Def.CooldownSeconds * 0.5f;
                Enter(EnemyAction.Stagger);
            }
            return EnemyEvent.None;
        }

        private void Enter(EnemyAction a)
        {
            Action = a;
            StateTime = 0f;
        }
    }
}
