using NUnit.Framework;
using ProjectFrontier.World;
using UnityEngine;

namespace ProjectFrontier.World.Tests
{
    public class SunLightingTests
    {
        [Test] public void SunIsDownAtNightAndUpByDay()
        {
            Assert.AreEqual(0f, SunLighting.Evaluate(0f).Intensity);
            Assert.AreEqual(0f, SunLighting.Evaluate(0.9f).Intensity);
            Assert.Greater(SunLighting.Evaluate(0.41f).Intensity, 0.5f);
        }

        [Test] public void SunArcsEastToWestAndPeaksAtNoon()
        {
            var am = SunLighting.Evaluate(0.15f); var noon = SunLighting.Evaluate(0.41f); var pm = SunLighting.Evaluate(0.7f);
            Assert.Less(am.Offset.x, noon.Offset.x);
            Assert.Less(noon.Offset.x, pm.Offset.x);
            Assert.Greater(noon.Offset.y, am.Offset.y);
            Assert.Greater(noon.Offset.y, pm.Offset.y);
        }

        [Test] public void SunIsWarmerAtDawnAndDuskThanNoon()
        {
            var dawn = SunLighting.Evaluate(0.08f); var noon = SunLighting.Evaluate(0.41f); var dusk = SunLighting.Evaluate(0.75f);
            Assert.Greater(dawn.Color.r - dawn.Color.b, noon.Color.r - noon.Color.b);
            Assert.Greater(dusk.Color.r - dusk.Color.b, noon.Color.r - noon.Color.b);
        }

        [Test] public void SunFadesSmoothly()
        {
            float prev = SunLighting.Evaluate(0f).Intensity;
            for (int i = 1; i <= 200; i++)
            {
                float cur = SunLighting.Evaluate(i / 200f).Intensity;
                Assert.LessOrEqual(Mathf.Abs(cur - prev), 0.12f, "step " + i);
                prev = cur;
            }
        }

        [Test] public void AreaTints_FarmWarm_DungeonCool_UnknownNeutral()
        {
            var farm = SunLighting.AreaTint("farm"); var dun = SunLighting.AreaTint("dungeon");
            Assert.Greater(farm.r, farm.b);
            Assert.Greater(dun.b, dun.r);
            Assert.AreEqual(Color.white, SunLighting.AreaTint("zzz"));
            Assert.AreEqual(Color.white, SunLighting.AreaTint(null));
        }

        [Test] public void TintStrength_ByTier()
        {
            Assert.AreEqual(0f, SunLighting.TintStrength(0));
            Assert.AreEqual(0.5f, SunLighting.TintStrength(1));
            Assert.AreEqual(1f, SunLighting.TintStrength(2));
        }

        [Test] public void ApplyTint_LowLeavesGradeUntouched_AndClamps()
        {
            var g = new Color(0.8f, 0.7f, 0.6f);
            Assert.AreEqual(g, SunLighting.ApplyTint(g, SunLighting.AreaTint("dungeon"), 0f));
            var hi = SunLighting.ApplyTint(Color.white, SunLighting.AreaTint("dungeon"), 1f);
            Assert.LessOrEqual(hi.b, 1f);
            Assert.Less(hi.r, hi.b + 0.001f);
        }

        [Test] public void SunLightEnabled_NeedsDaylightAndDynamicLights()
        {
            Assert.IsTrue(SunLighting.SunLightEnabled(0.4f, true));
            Assert.IsFalse(SunLighting.SunLightEnabled(0.4f, false));
            Assert.IsFalse(SunLighting.SunLightEnabled(0.95f, true));
        }
    }
}
