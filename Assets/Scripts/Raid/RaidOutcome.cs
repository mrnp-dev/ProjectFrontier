using System;

namespace ProjectFrontier.Raid
{
    public enum RaidOutcome
    {
        None = 0,
        Victory = 1,        // every wave cleared, few fled: full rewards
        HeldWithDamage = 2, // every wave cleared but the line wavered: smaller reward, some damage
        Overrun = 3         // the town was overrun: soft loss (cozy: damage and a small loss, never a wipe)
    }

    /// <summary>What a raid costs or pays. Every number is bounded so progress can never be wiped.</summary>
    public readonly struct RaidAftermath
    {
        public readonly RaidOutcome Outcome;
        public readonly int GoldDelta;            // negative on a loss, never below -player's gold
        public readonly int ReputationDelta;
        public readonly int DamagedBuildings;     // repairable
        public readonly int VillagerMoodDelta;    // applied as a clamped social delta by the caller

        public RaidAftermath(RaidOutcome outcome, int gold, int rep, int buildings, int mood)
        {
            Outcome = outcome; GoldDelta = gold; ReputationDelta = rep; DamagedBuildings = buildings; VillagerMoodDelta = mood;
        }
    }

    /// <summary>Pure outcome and aftermath rules (#24). Game rules stay in C#; the LLM only writes flavour.</summary>
    public static class RaidOutcomeRules
    {
        public const int VictoryRewardGold = 120;
        public const int HeldRewardGold = 60;
        public const int MaxLossPercentOfGold = 15;   // a loss costs at most this share of the player's coins
        public const int MaxLossGold = 100;
        public const int MaxDamagedBuildings = 3;

        /// <summary>
        /// Decide how the raid ended. <paramref name="fighters"/> counts adventurers who joined, <paramref name="fled"/> those still
        /// panicking or fled at the end. <paramref name="townIntegrityPercent"/> is what is left of the defended town (0-100).
        /// </summary>
        public static RaidOutcome Decide(int wavesCleared, int wavesTotal, int fighters, int fled, int townIntegrityPercent)
        {
            if (wavesTotal <= 0) throw new ArgumentOutOfRangeException(nameof(wavesTotal));
            int integrity = Math.Clamp(townIntegrityPercent, 0, 100);
            if (wavesCleared < wavesTotal || integrity <= 0) return RaidOutcome.Overrun;
            bool wavered = integrity < 60 || (fighters > 0 && fled * 2 > fighters);
            return wavered ? RaidOutcome.HeldWithDamage : RaidOutcome.Victory;
        }

        public static RaidAftermath Aftermath(RaidOutcome outcome, int playerGold, int townIntegrityPercent)
        {
            int integrity = Math.Clamp(townIntegrityPercent, 0, 100);
            int lostIntegrity = 100 - integrity;
            int buildings = Math.Min(MaxDamagedBuildings, (lostIntegrity + 24) / 25);
            switch (outcome)
            {
                case RaidOutcome.Victory:
                    return new RaidAftermath(outcome, VictoryRewardGold, 10, buildings, 3);
                case RaidOutcome.HeldWithDamage:
                    return new RaidAftermath(outcome, HeldRewardGold, 4, Math.Max(1, buildings), -1);
                case RaidOutcome.Overrun:
                    int loss = Math.Min(Math.Min(Math.Max(0, playerGold), MaxLossGold), Math.Max(0, playerGold) * MaxLossPercentOfGold / 100);
                    return new RaidAftermath(outcome, -loss, -3, Math.Max(1, buildings), -4);
                default:
                    return new RaidAftermath(RaidOutcome.None, 0, 0, 0, 0);
            }
        }
    }
}
