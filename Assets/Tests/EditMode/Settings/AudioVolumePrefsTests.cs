using System.Collections.Generic;
using NUnit.Framework;
using ProjectFrontier.Settings;

namespace ProjectFrontier.Settings.Tests
{
    public class AudioVolumePrefsTests
    {
        private sealed class MemoryStore : IVolumeStore
        {
            public readonly Dictionary<string, float> Values = new Dictionary<string, float>();
            public int FlushCount;
            public bool HasKey(string key) => Values.ContainsKey(key);
            public float GetFloat(string key, float defaultValue) => Values.TryGetValue(key, out float v) ? v : defaultValue;
            public void SetFloat(string key, float value) => Values[key] = value;
            public void Flush() => FlushCount++;
        }

        [Test]
        public void Clamp01_ClampsBothEnds_AndNaNBecomesZero()
        {
            Assert.AreEqual(0f, AudioVolumePrefs.Clamp01(-0.5f));
            Assert.AreEqual(1f, AudioVolumePrefs.Clamp01(1.7f));
            Assert.AreEqual(0.4f, AudioVolumePrefs.Clamp01(0.4f), 1e-6f);
            Assert.AreEqual(0f, AudioVolumePrefs.Clamp01(float.NaN));
        }

        [Test]
        public void Load_MissingKeys_UseDefaults()
        {
            var store = new MemoryStore();
            AudioVolumePrefs.Load(store, 0.8f, 0.85f, out float music, out float sfx);
            Assert.AreEqual(0.8f, music, 1e-6f);
            Assert.AreEqual(0.85f, sfx, 1e-6f);
        }

        [Test]
        public void Load_OutOfRangeStoredValues_AreClamped()
        {
            var store = new MemoryStore();
            store.SetFloat(AudioVolumePrefs.MusicKey, 3f);
            store.SetFloat(AudioVolumePrefs.SfxKey, -1f);
            AudioVolumePrefs.Load(store, 0.8f, 0.85f, out float music, out float sfx);
            Assert.AreEqual(1f, music, 1e-6f);
            Assert.AreEqual(0f, sfx, 1e-6f);
        }

        [Test]
        public void SaveThenLoad_RoundTripsValues_AndFlushesOnce()
        {
            var store = new MemoryStore();
            AudioVolumePrefs.Save(store, 0.25f, 0.6f);
            Assert.AreEqual(1, store.FlushCount);

            AudioVolumePrefs.Load(store, 0.8f, 0.85f, out float music, out float sfx);
            Assert.AreEqual(0.25f, music, 1e-6f);
            Assert.AreEqual(0.6f, sfx, 1e-6f);
        }

        [Test]
        public void Save_ClampsBeforeWriting()
        {
            var store = new MemoryStore();
            AudioVolumePrefs.Save(store, 2f, -2f);
            Assert.AreEqual(1f, store.Values[AudioVolumePrefs.MusicKey], 1e-6f);
            Assert.AreEqual(0f, store.Values[AudioVolumePrefs.SfxKey], 1e-6f);
        }
    }
}
