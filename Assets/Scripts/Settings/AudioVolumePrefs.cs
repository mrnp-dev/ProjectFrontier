namespace ProjectFrontier.Settings
{
    /// <summary>Minimal key/value store so the volume rules can be tested without PlayerPrefs (#151).</summary>
    public interface IVolumeStore
    {
        bool HasKey(string key);
        float GetFloat(string key, float defaultValue);
        void SetFloat(string key, float value);
        void Flush();
    }

    /// <summary>
    /// Pure rules for persisted Music/SFX volume (#151 part 1). Values are clamped to 0..1 on read and write.
    /// Optional fields only: no save-version change, and a missing key falls back to the default.
    /// </summary>
    public static class AudioVolumePrefs
    {
        public const string MusicKey = "frontier.audio.music";
        public const string SfxKey = "frontier.audio.sfx";

        public static float Clamp01(float value)
        {
            if (float.IsNaN(value)) return 0f;
            if (value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }

        /// <summary>Reads both volumes. Missing or invalid stored values use the given defaults.</summary>
        public static void Load(IVolumeStore store, float defaultMusic, float defaultSfx, out float music, out float sfx)
        {
            music = store.HasKey(MusicKey) ? Clamp01(store.GetFloat(MusicKey, defaultMusic)) : Clamp01(defaultMusic);
            sfx = store.HasKey(SfxKey) ? Clamp01(store.GetFloat(SfxKey, defaultSfx)) : Clamp01(defaultSfx);
        }

        /// <summary>Writes both volumes (clamped) and flushes once.</summary>
        public static void Save(IVolumeStore store, float music, float sfx)
        {
            store.SetFloat(MusicKey, Clamp01(music));
            store.SetFloat(SfxKey, Clamp01(sfx));
            store.Flush();
        }
    }

    /// <summary>PlayerPrefs-backed store used at runtime by SynthAudioManager.</summary>
    public sealed class PlayerPrefsVolumeStore : IVolumeStore
    {
        public bool HasKey(string key) => UnityEngine.PlayerPrefs.HasKey(key);
        public float GetFloat(string key, float defaultValue) => UnityEngine.PlayerPrefs.GetFloat(key, defaultValue);
        public void SetFloat(string key, float value) => UnityEngine.PlayerPrefs.SetFloat(key, value);
        public void Flush() => UnityEngine.PlayerPrefs.Save();
    }
}
