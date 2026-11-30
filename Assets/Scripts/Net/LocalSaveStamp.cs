namespace ProjectFrontier.Net
{
    /// <summary>Decides the local save stamp after a write attempt (#60): advance only when the write landed.</summary>
    public static class LocalSaveStamp
    {
        /// <summary>Returns <paramref name="now"/> when the local write succeeded, otherwise the previous stamp.</summary>
        public static long Next(long previous, bool writeOk, long now)
        {
            return writeOk ? now : previous;
        }
    }
}
