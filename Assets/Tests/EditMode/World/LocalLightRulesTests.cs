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
            // Retuned night floor 0.52f: the day grading bottoms out at 0.52f at midnight, so glow reaches full MaxIntensity there.
            Assert.AreEqual(LocalLightRules.MaxIntensity, LocalLightRules.WindowIntensity(0.52f), 1e-4f);
            Assert.AreEqual(0f, LocalLightRules.WindowIntensity(0.9f));
            Assert.AreEqual(0f, LocalLightRules.WindowIntensity(1f));
            Assert.Greater(LocalLightRules.WindowIntensity(0.55f), LocalLightRules.WindowIntensity(0.7f));
            Assert.Greater(LocalLightRules.WindowIntensity(0.7f), LocalLightRules.WindowIntensity(0.85f));
        }
    }
}
