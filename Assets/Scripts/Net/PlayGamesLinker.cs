using System.Threading.Tasks;

namespace ProjectFrontier.Net
{
    /// <summary>Platform seam for Play Games linking (#188). Slice 3 supplies the real plugin-backed implementation.</summary>
    public interface IPlayGamesLinker
    {
        bool IsLinked { get; }
        Task<LinkOutcome> LinkAsync();
        /// <summary>Back up the local slot, then sign in as the linked player. Returns false (and changes nothing) if the backup or switch fails.</summary>
        Task<bool> BackupAndSwitchAsync();
    }

    /// <summary>Slice 2 stub: Play Games is not available until the plugin and Play Console setup exist.</summary>
    public sealed class StubPlayGamesLinker : IPlayGamesLinker
    {
        public bool IsLinked => false;
        public Task<LinkOutcome> LinkAsync() => Task.FromResult(LinkOutcome.NotAvailable);
        public Task<bool> BackupAndSwitchAsync() => Task.FromResult(false);
    }

    public static class PlayGamesLinker
    {
        /// <summary>Slice 3 replaces this at startup.</summary>
        public static IPlayGamesLinker Current = new StubPlayGamesLinker();

        private static readonly IPlayGamesLinker Fallback = new StubPlayGamesLinker();

        /// <summary>Current, or the stub if something set it to null.</summary>
        public static IPlayGamesLinker Get() => Current ?? Fallback;
    }
}
