using NUnit.Framework;
using ProjectFrontier.Farm;

namespace ProjectFrontier.Farm.Tests
{
    public class StatusHudMathTests
    {
        [TestCase(10, 20, 0.5f), TestCase(0, 20, 0f), TestCase(25, 20, 1f), TestCase(-3, 20, 0f), TestCase(5, 0, 0f)]
        public void Fraction_IsClamped(int hp, int max, float e) => Assert.AreEqual(e, StatusHudMath.HpFraction(hp, max), 1e-5f);

        [Test] public void FillWidth_ScalesBar() => Assert.AreEqual(30f, StatusHudMath.HpFillWidth(60f, 10, 20), 1e-4f);

        [Test] public void Color_ChangesAtThresholds()
        {
            Assert.AreNotEqual(StatusHudMath.HpColor(0.1f), StatusHudMath.HpColor(0.4f));
            Assert.AreNotEqual(StatusHudMath.HpColor(0.4f), StatusHudMath.HpColor(0.9f));
        }

        [TestCase(12, 20, "HP 12/20"), TestCase(30, 20, "HP 20/20"), TestCase(-1, 20, "HP 0/20"), TestCase(5, 0, "HP 1/1")]
        public void Label(int hp, int max, string e) => Assert.AreEqual(e, StatusHudMath.HpLabel(hp, max));

        [Test] public void DisplayName_FallbackTrimAndCap()
        {
            Assert.AreEqual("Hero", StatusHudMath.DisplayName("  ", "Hero"));
            Assert.AreEqual("Hero", StatusHudMath.DisplayName(null, "Hero"));
            Assert.AreEqual("Mira", StatusHudMath.DisplayName(" Mira ", "Hero"));
            Assert.AreEqual(StatusHudMath.MaxNameChars, StatusHudMath.DisplayName("ABCDEFGHIJKLMNOPQRST", "Hero").Length);
        }

        [Test] public void Changed_OnlyWhenDifferent()
        {
            Assert.IsFalse(StatusHudMath.Changed(5, 10, 5, 10));
            Assert.IsTrue(StatusHudMath.Changed(5, 10, 6, 10));
            Assert.IsTrue(StatusHudMath.Changed(5, 10, 5, 12));
        }
    }
}
