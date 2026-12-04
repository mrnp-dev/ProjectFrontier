namespace ProjectFrontier.Farm
{
    public enum IntroHintPhase
    {
        Loading = 0,
        Hint = 1,
        Gap = 2,
        Done = 3
    }

    /// <summary>
    /// Pure active-time countdown rules for <c>IntroHintsHud</c> (#197 step 5, owner decision #8).
    /// Stores remaining active seconds instead of an absolute wall-clock deadline so time spent inactive
    /// on Home / Save Slots / Map Select (or while paused) never skips the first-time Loading card or any hint.
    /// </summary>
    public struct IntroHintTimerState
    {
        public const float DefaultLoadingSeconds = 1.6f;
        public const float DefaultHintSeconds = 5f;
        public const float DefaultGapSeconds = 1.5f;
        public const float MaxFrameDeltaSeconds = 0.1f;

        public IntroHintPhase Phase;
        public int SeenMask;
        public int CurrentHint;
        public float RemainingSeconds;

        public bool IsPanelVisible => Phase == IntroHintPhase.Loading || Phase == IntroHintPhase.Hint;
        public bool IsDone => Phase == IntroHintPhase.Done;

        /// <summary>Clamps a single frame delta so a scene-load hitch cannot expire the Loading card in one frame.</summary>
        public static float ClampDelta(float deltaSeconds)
        {
            if (deltaSeconds <= 0f) return 0f;
            return deltaSeconds > MaxFrameDeltaSeconds ? MaxFrameDeltaSeconds : deltaSeconds;
        }

        public static IntroHintTimerState Create(int seenMask, float loadingSeconds = DefaultLoadingSeconds)
        {
            return new IntroHintTimerState
            {
                Phase = IntroHintPhase.Loading,
                SeenMask = seenMask,
                CurrentHint = -1,
                RemainingSeconds = loadingSeconds > 0f ? loadingSeconds : 0f
            };
        }

        /// <summary>
        /// Advances the countdown by <paramref name="deltaSeconds"/> only while <paramref name="isActive"/> is true.
        /// Returns true when the phase or active hint changes.
        /// </summary>
        public bool Tick(
            float deltaSeconds,
            bool isActive,
            out bool maskChanged,
            float hintSeconds = DefaultHintSeconds,
            float gapSeconds = DefaultGapSeconds)
        {
            maskChanged = false;
            if (!isActive || Phase == IntroHintPhase.Done) return false;
            float dt = ClampDelta(deltaSeconds);
            if (dt <= 0f) return false;

            RemainingSeconds -= dt;
            if (RemainingSeconds > 0f) return false;

            return Advance(out maskChanged, hintSeconds, gapSeconds);
        }

        /// <summary>Skips or finishes the current phase (tap to skip or timer expiry).</summary>
        public bool Advance(
            out bool maskChanged,
            float hintSeconds = DefaultHintSeconds,
            float gapSeconds = DefaultGapSeconds)
        {
            maskChanged = false;
            switch (Phase)
            {
                case IntroHintPhase.Loading:
                    return EnterNextHint(hintSeconds);
                case IntroHintPhase.Hint:
                    int nextMask = HintRules.MarkSeen(SeenMask, CurrentHint);
                    maskChanged = nextMask != SeenMask;
                    SeenMask = nextMask;
                    CurrentHint = -1;
                    if (HintRules.NextUnseen(SeenMask) < 0)
                    {
                        Phase = IntroHintPhase.Done;
                        RemainingSeconds = 0f;
                    }
                    else
                    {
                        Phase = IntroHintPhase.Gap;
                        RemainingSeconds = gapSeconds > 0f ? gapSeconds : 0f;
                    }
                    return true;
                case IntroHintPhase.Gap:
                    return EnterNextHint(hintSeconds);
                default:
                    return false;
            }
        }

        private bool EnterNextHint(float hintSeconds)
        {
            int next = HintRules.NextUnseen(SeenMask);
            if (next < 0)
            {
                Phase = IntroHintPhase.Done;
                CurrentHint = -1;
                RemainingSeconds = 0f;
                return true;
            }
            Phase = IntroHintPhase.Hint;
            CurrentHint = next;
            RemainingSeconds = hintSeconds > 0f ? hintSeconds : 0f;
            return true;
        }
    }
}
