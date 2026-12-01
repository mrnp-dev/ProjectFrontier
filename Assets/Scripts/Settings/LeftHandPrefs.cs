namespace ProjectFrontier.Settings
{
    /// <summary>Minimal integer flag store so the left-hand layout setting can be tested without PlayerPrefs (#159).</summary>
    public interface IFlagStore
    {
        bool HasKey(string key);
        int GetInt(string key, int defaultValue);
        void SetInt(string key, int value);
        void Flush();
    }

    /// <summary>
    /// Persisted "left-hand layout" boolean (#159). Missing key means false (the existing right-hand layout).
    /// This assembly has no references, so it stays free of TouchInput/UI types; the caller decides when to save.
    /// </summary>
    public static class LeftHandPrefs
    {
        public const string Key = "frontier.layout.lefthand";

        public static bool Load(IFlagStore store) => store.GetInt(Key, 0) == 1;

        public static void Save(IFlagStore store, bool leftHand)
        {
            store.SetInt(Key, leftHand ? 1 : 0);
            store.Flush();
        }
    }

    /// <summary>PlayerPrefs-backed flag store used at runtime by the shell's settings toggle.</summary>
    public sealed class PlayerPrefsFlagStore : IFlagStore
    {
        public bool HasKey(string key) => UnityEngine.PlayerPrefs.HasKey(key);
        public int GetInt(string key, int defaultValue) => UnityEngine.PlayerPrefs.GetInt(key, defaultValue);
        public void SetInt(string key, int value) => UnityEngine.PlayerPrefs.SetInt(key, value);
        public void Flush() => UnityEngine.PlayerPrefs.Save();
    }
}
