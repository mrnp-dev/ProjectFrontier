namespace ProjectFrontier.Farm
{
    /// <summary>Static definition of a coop (#216). Capacity is the only rule that matters to the model.</summary>
    public sealed class CoopDef
    {
        public CoopDef(int capacity)
        {
            Capacity = capacity;
        }

        public int Capacity { get; }

        /// <summary>The default coop every farm starts with.</summary>
        public static readonly CoopDef Standard = new CoopDef(4);
    }
}
