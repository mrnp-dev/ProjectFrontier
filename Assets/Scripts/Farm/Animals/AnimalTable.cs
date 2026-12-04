namespace ProjectFrontier.Farm
{
    /// <summary>
    /// Placeholder animal balance numbers and the definitions (#216). The item ids are not in
    /// <see cref="ItemCatalog"/> yet; that is a separate step.
    /// </summary>
    public static class AnimalTable
    {
        // Chicken balance placeholders.
        public const float ChickenFeedDurationSec = 1800f;          // 30 min of fed time per feed
        public const float ChickenEggIntervalSec = 600f;
        public const int ChickenMaxEggsStored = 4;
        public const int ChickenMeatYield = 2;
        public const int ChickenEggSellValue = 12;

        /// <summary>Feed stacking cap: 4 feeds at 1800 s each (2 hours).</summary>
        public const float MaxFedStackSec = 4f * ChickenFeedDurationSec;

        /// <summary>Clamp for offline catch-up input: 30 days.</summary>
        public const float MaxElapsedSec = 30f * 86400f;

        public static readonly AnimalDef Chicken = new AnimalDef(
            "animal_chicken",
            AnimalKind.Chicken,
            "Chicken",
            ChickenFeedDurationSec,
            ChickenEggIntervalSec,
            ChickenMaxEggsStored,
            "item_chicken_feed",
            "item_egg",
            "item_chicken_meat",
            ChickenMeatYield,
            ChickenEggSellValue);

        public static AnimalDef Get(AnimalKind kind)
        {
            switch (kind)
            {
                case AnimalKind.Chicken: return Chicken;
                default: return null;
            }
        }
    }
}
