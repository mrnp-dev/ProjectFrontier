namespace ProjectFrontier.Farm
{
    /// <summary>
    /// Mutable per-tree runtime state (#220). Regrowth is stored as remaining seconds so the
    /// rules need no clock; callers feed elapsed time to <see cref="TreeRules.Advance"/>.
    /// </summary>
    public sealed class TreeState
    {
        public int HitsTaken;
        public bool Felled;
        public float RegrowRemainingSec;
    }
}
