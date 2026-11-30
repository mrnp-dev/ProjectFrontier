using System;

namespace ProjectFrontier.Dungeon
{
    public enum MiniBossState
    {
        /// <summary>Waiting in its arena (full strength).</summary>
        Dormant = 0,
        /// <summary>The player is in the arena: the fight is on (#22 runs it).</summary>
        Engaged = 1,
        Defeated = 2
    }

    /// <summary>Static identity of a mini-boss (gameplay numbers for the fight belong to #22).</summary>
    public sealed class MiniBossDef
    {
        public string Id { get; }
        public string DisplayName { get; }
        public string Title { get; }

        public MiniBossDef(string id, string displayName, string title)
        {
            Id = id;
            DisplayName = displayName;
            Title = title;
        }

        /// <summary>Frontier Ruins floor 3: a moss-grown stone guardian that wakes when someone enters its hall.</summary>
        public static readonly MiniBossDef MossbackWarden = new MiniBossDef("mossback_warden", "Mossback Warden", "Keeper of the Sunken Hall");
    }

    /// <summary>
    /// Mini-boss encounter shell (#21): Dormant → Engaged when the player steps into the arena → Defeated when #22 reports
    /// it. Cozy rules: there are no locked doors; walking out for <see cref="DisengageSeconds"/>, or being knocked out,
    /// puts the boss back to Dormant at full strength so the player can simply try again. Defeated is final for the run.
    /// </summary>
    public sealed class MiniBossEncounter
    {
        public const float DisengageSeconds = 3f;

        public MiniBossDef Def { get; }
        public MiniBossState State { get; private set; } = MiniBossState.Dormant;
        public int TimesEngaged { get; private set; }

        /// <summary>(previous, next) on every state change.</summary>
        public event Action<MiniBossState, MiniBossState> StateChanged;

        private float _outsideSeconds;

        public MiniBossEncounter(MiniBossDef def)
        {
            Def = def ?? throw new ArgumentNullException(nameof(def));
        }

        /// <summary>Call every frame while on the boss floor.</summary>
        public void Tick(float deltaSeconds, bool playerInArena)
        {
            switch (State)
            {
                case MiniBossState.Dormant:
                    if (playerInArena)
                    {
                        TimesEngaged++;
                        _outsideSeconds = 0f;
                        Set(MiniBossState.Engaged);
                    }
                    break;
                case MiniBossState.Engaged:
                    if (playerInArena)
                    {
                        _outsideSeconds = 0f;
                    }
                    else
                    {
                        _outsideSeconds += Math.Max(0f, deltaSeconds);
                        if (_outsideSeconds >= DisengageSeconds) Set(MiniBossState.Dormant);
                    }
                    break;
            }
        }

        /// <summary>#22: the boss's health reached zero. Only counts during the fight.</summary>
        public bool ReportDefeated()
        {
            if (State != MiniBossState.Engaged) return false;
            Set(MiniBossState.Defeated);
            return true;
        }

        /// <summary>#22: the player was knocked out. The boss resets; nothing else is lost.</summary>
        public void ReportPlayerDowned()
        {
            if (State == MiniBossState.Engaged) Set(MiniBossState.Dormant);
        }

        private void Set(MiniBossState next)
        {
            if (State == next) return;
            MiniBossState prev = State;
            State = next;
            _outsideSeconds = 0f;
            StateChanged?.Invoke(prev, next);
        }
    }
}
