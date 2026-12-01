using NUnit.Framework;
using ProjectFrontier.Net;

namespace ProjectFrontier.Net.Tests
{
    public class AreaCatalogTests
    {
        [Test] public void FarmIsUnlockedFromDayOne() => Assert.IsTrue(AreaCatalog.IsUnlocked(AreaCatalog.Find("farm"), 1));

        [Test] public void UnbuiltAreasStayLockedWithAHint()
        {
            var d = AreaCatalog.Find("dungeon");
            Assert.IsFalse(AreaCatalog.IsUnlocked(d, 999));
            Assert.AreEqual("Coming soon", AreaCatalog.Hint(d, 999));
        }

        [Test] public void IdsAreUniqueAndFarmFirst()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (var a in AreaCatalog.All) Assert.IsTrue(seen.Add(a.Id));
            Assert.AreEqual("farm", AreaCatalog.All[0].Id);
        }

        [Test] public void Hint_EmptyWhenUnlocked() => Assert.IsEmpty(AreaCatalog.Hint(AreaCatalog.Find("farm"), 1));

        [Test] public void Hint_UnknownArea() => Assert.IsEmpty(AreaCatalog.Hint(null, 1));

        [TestCase(null), TestCase(""), TestCase("nope"), TestCase("dungeon")]
        public void ResolveOrDefault_FallsBackToFarm(string saved) => Assert.AreEqual("farm", AreaCatalog.ResolveOrDefault(saved, 5));

        [Test] public void ResolveOrDefault_KeepsUnlockedArea() => Assert.AreEqual("farm", AreaCatalog.ResolveOrDefault("farm", 1));

        [Test] public void Find_Unknown() { Assert.IsNull(AreaCatalog.Find("x")); Assert.IsNull(AreaCatalog.Find(null)); }
    }
}
