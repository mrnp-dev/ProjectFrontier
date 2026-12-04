namespace ProjectFrontier.Farm
{
    /// <summary>
    /// Static definition of one animal species (#216). All numbers are data; rules never decide them.
    /// The <see cref="FeedItemId"/>, <see cref="EggItemId"/> and <see cref="MeatItemId"/> strings are
    /// placeholders that are NOT yet in <see cref="ItemCatalog"/>; wiring them up is a separate step.
    /// </summary>
    public sealed class AnimalDef
    {
        public AnimalDef(
            string id,
            AnimalKind kind,
            string name,
            float feedDurationSec,
            float eggIntervalSec,
            int maxEggsStored,
            string feedItemId,
            string eggItemId,
            string meatItemId,
            int meatYield,
            int eggSellValue)
        {
            Id = id;
            Kind = kind;
            Name = name;
            FeedDurationSec = feedDurationSec;
            EggIntervalSec = eggIntervalSec;
            MaxEggsStored = maxEggsStored;
            FeedItemId = feedItemId;
            EggItemId = eggItemId;
            MeatItemId = meatItemId;
            MeatYield = meatYield;
            EggSellValue = eggSellValue;
        }

        public string Id { get; }
        public AnimalKind Kind { get; }
        public string Name { get; }
        public float FeedDurationSec { get; }
        public float EggIntervalSec { get; }
        public int MaxEggsStored { get; }
        public string FeedItemId { get; }
        public string EggItemId { get; }
        public string MeatItemId { get; }
        public int MeatYield { get; }
        public int EggSellValue { get; }
    }
}
