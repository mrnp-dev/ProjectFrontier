namespace ProjectFrontier.Farm
{
    /// <summary>
    /// Live state of one animal (#216). Mutable fields keep the hot path allocation-free.
    /// Fed-until is stored as remaining seconds so the rules need no clock; the save step
    /// converts it to an absolute timestamp later.
    /// </summary>
    public sealed class AnimalState
    {
        public float FedRemainingSec;
        public float EggProgressSec;
        public int EggsStored;
        public bool Removed;
    }
}
