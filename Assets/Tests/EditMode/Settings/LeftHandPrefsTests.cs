using System.Collections.Generic;
using NUnit.Framework;
using ProjectFrontier.Settings;

namespace ProjectFrontier.Settings.Tests
{
    public class LeftHandPrefsTests
    {
        private sealed class MemoryFlagStore : IFlagStore
        {
            public readonly Dictionary<string, int> Values = new Dictionary<string, int>();
            public int FlushCount;
            public bool HasKey(string key) => Values.ContainsKey(key);
            public int GetInt(string key, int defaultValue) => Values.TryGetValue(key, out int v) ? v : defaultValue;
            public void SetInt(string key, int value) => Values[key] = value;
            public void Flush() => FlushCount++;
        }

        [Test]
        public void Load_MissingKey_DefaultsToRightHand()
        {
            var store = new MemoryFlagStore();
            Assert.IsFalse(LeftHandPrefs.Load(store));
        }

        [Test]
        public void SaveTrue_ThenLoad_ReadsTrue()
        {
            var store = new MemoryFlagStore();
            LeftHandPrefs.Save(store, true);
            Assert.IsTrue(LeftHandPrefs.Load(store));
        }

        [Test]
        public void SaveFalse_ThenLoad_ReadsFalse()
        {
            var store = new MemoryFlagStore();
            LeftHandPrefs.Save(store, true);
            LeftHandPrefs.Save(store, false);
            Assert.IsFalse(LeftHandPrefs.Load(store));
        }

        [Test]
        public void Key_IsNotEmptyAndStable()
        {
            Assert.IsFalse(string.IsNullOrEmpty(LeftHandPrefs.Key));
            Assert.AreEqual("frontier.layout.lefthand", LeftHandPrefs.Key);
        }

        [Test]
        public void Save_FlushesOnce()
        {
            var store = new MemoryFlagStore();
            LeftHandPrefs.Save(store, true);
            Assert.AreEqual(1, store.FlushCount);
        }
    }
}
