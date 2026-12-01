using NUnit.Framework;
using ProjectFrontier.World;

namespace ProjectFrontier.World.Tests
{
    public class LocalLightRulesTests
    {
        [TestCase(0, true, 0), TestCase(1, true, 2), TestCase(2, true, 4), TestCase(2, false, 0)]
        public void Cap_ByTier(int tier, bool dyn, int expected) => Assert.AreEqual(expected, LocalLightRules.MaxWindowLights(tier, dyn));

        [TestCase("Tavern_Mira", true), TestCase("Cottage_Pip", true), TestCase("PineTree_1", false), TestCase(null, false)]
        public void HasWindows_ByName(string n, bool e) => Assert.AreEqual(e, LocalLightRules.HasWindows(n));

        [Test] public void Window_OffByDay_FullAtNight_Monotonic()
        {
            Assert.AreEqual(0f, LocalLightRules.WindowIntensity(1f));
            Assert.AreEqual(LocalLightRules.MaxIntensity, LocalLightRules.WindowIntensity(0.2f), 1e-4f);
            Assert.Greater(LocalLightRules.WindowIntensity(0.5f), LocalLightRules.WindowIntensity(0.7f));
        }
    }
}
