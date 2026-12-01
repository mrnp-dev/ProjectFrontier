using NUnit.Framework;
using ProjectFrontier.World;
using UnityEngine;

namespace ProjectFrontier.World.Tests
{
    public class ShadowRulesTests
    {
        [TestCase(0, true, false), TestCase(1, true, false), TestCase(2, true, true), TestCase(2, false, false), TestCase(3, true, true)]
        public void SunShadows_OnlyHighWithDynamicLights(int tier, bool dyn, bool expected) => Assert.AreEqual(expected, ShadowRules.SunShadowsEnabled(tier, dyn));

        [TestCase("PineTree_3", true), TestCase("HomesteadCottage", true), TestCase("Cottage_Pip", true), TestCase("Forge_Bram", true),
         TestCase("FenceN_4", false), TestCase("LanternPost_1", false), TestCase("Anvil", false), TestCase("", false), TestCase(null, false)]
        public void IsCaster_ByName(string name, bool expected) => Assert.AreEqual(expected, ShadowRules.IsCaster(name));

        [Test] public void Footprint_IsSquatAtTheBase()
        {
            ShadowRules.Footprint(4f, 6f, out var scale, out var off);
            Assert.Less(scale.y, 6f * 0.5f);
            Assert.Less(scale.x, 4f);
            Assert.Less(off.y, 0f);
        }

        [Test] public void Footprint_TinySpritesAreClamped()
        {
            ShadowRules.Footprint(0f, -1f, out var scale, out _);
            Assert.Greater(scale.x, 0f);
            Assert.Greater(scale.y, 0f);
        }

        [Test] public void ShadowIntensity_IsSoft() => Assert.That(ShadowRules.SunShadowIntensity, Is.InRange(0.1f, 0.7f));
    }
}
