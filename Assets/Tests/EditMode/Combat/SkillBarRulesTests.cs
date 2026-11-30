using NUnit.Framework;
using ProjectFrontier.Combat;

namespace ProjectFrontier.Combat.Tests
{
    public class SkillBarRulesTests
    {
        [TestCase(-3, 0), TestCase(0, 0), TestCase(1, 1), TestCase(3, 3), TestCase(4, 4), TestCase(9, 4)]
        public void VisibleCount_ClampsToZeroToFour(int skills, int expected) => Assert.AreEqual(expected, SkillBarRules.VisibleCount(skills));

        [Test]
        public void IsVisible_OnlyForSlotsBelowSkillCount()
        {
            for (int skills = 0; skills <= 6; skills++)
                for (int slot = 0; slot < 4; slot++)
                    Assert.AreEqual(slot < System.Math.Min(skills, 4), SkillBarRules.IsVisible(slot, skills), skills + "/" + slot);
            Assert.IsFalse(SkillBarRules.IsVisible(-1, 4));
            Assert.IsFalse(SkillBarRules.IsVisible(4, 4));
        }

        [Test]
        public void Placeholder_FollowsTierTable_AndNeverExceedsMax()
        {
            Assert.AreEqual(1, SkillBarRules.PlaceholderSkillCount(0));
            Assert.AreEqual(1, SkillBarRules.PlaceholderSkillCount(1));
            Assert.AreEqual(2, SkillBarRules.PlaceholderSkillCount(2));
            Assert.AreEqual(2, SkillBarRules.PlaceholderSkillCount(3));
            Assert.AreEqual(3, SkillBarRules.PlaceholderSkillCount(4));
            Assert.AreEqual(1, SkillBarRules.PlaceholderSkillCount(-5));
            Assert.LessOrEqual(SkillBarRules.PlaceholderSkillCount(99), SkillBarRules.MaxButtons);
        }

        [Test]
        public void Labels_AreCachedAndClamped()
        {
            Assert.AreEqual("SKILL 1", SkillBarRules.Label(0));
            Assert.AreEqual("SKILL 4", SkillBarRules.Label(7));
            Assert.AreSame(SkillBarRules.Label(2), SkillBarRules.Label(2));
        }
    }
}
