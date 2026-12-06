using System;
using System.Globalization;
using System.Text;
using NUnit.Framework;

namespace ProjectFrontier.Farm.Tests
{
    public class CurrencyRulesTests
    {
        [Test]
        public void Constants_MatchThreeTierRates()
        {
            Assert.AreEqual(100, CurrencyRules.CopperPerSilver);
            Assert.AreEqual(1000, CurrencyRules.SilverPerGold);
            Assert.AreEqual(100000L, CurrencyRules.CopperPerGold);
        }

        [TestCase(0L, 0L, 0, 0)]
        [TestCase(1L, 0L, 0, 1)]
        [TestCase(99L, 0L, 0, 99)]
        [TestCase(100L, 0L, 1, 0)]
        [TestCase(101L, 0L, 1, 1)]
        [TestCase(99999L, 0L, 999, 99)]
        [TestCase(100000L, 1L, 0, 0)]
        [TestCase(100005L, 1L, 0, 5)]
        [TestCase(125040L, 1L, 250, 40)]
        [TestCase(2147483648L, 21474L, 836, 48)]
        [TestCase(long.MaxValue, 92233720368547L, 758, 7)]
        public void FromTotalCopper_SplitsAtBoundaries(long total, long gold, int silver, int copper)
        {
            var amount = CurrencyRules.FromTotalCopper(total);

            Assert.AreEqual(total, amount.TotalCopper);
            Assert.AreEqual(gold, amount.Gold);
            Assert.AreEqual(silver, amount.Silver);
            Assert.AreEqual(copper, amount.Copper);
        }

        [TestCase(-1L)]
        [TestCase(-100L)]
        [TestCase(-100000L)]
        [TestCase(long.MinValue)]
        public void FromTotalCopper_ClampsNegativeToZero(long total)
        {
            var amount = CurrencyRules.FromTotalCopper(total);

            Assert.AreEqual(0L, amount.TotalCopper);
            Assert.AreEqual(CurrencyAmount.Zero, amount);
        }

        [Test]
        public void FromTotalCopper_HandlesAboveIntMax()
        {
            var amount = CurrencyRules.FromTotalCopper(2147483648L);
            Assert.AreEqual(21474L, amount.Gold);
            Assert.AreEqual(836, amount.Silver);
            Assert.AreEqual(48, amount.Copper);
        }

        [Test]
        public void TryFromParts_NormalizesCarry()
        {
            AssertCarry(0, 0, 150, 150, 0, 1, 50);
            AssertCarry(0, 1200, 0, 120000, 1, 200, 0);
            AssertCarry(0, 0, 100000, 100000, 1, 0, 0);
            AssertCarry(0, 999, 99, 99999, 0, 999, 99);
            AssertCarry(1, 1000, 100, 200100, 2, 1, 0);
        }

        private static void AssertCarry(long gold, long silver, long copper, long expectedTotal,
            long expectedGold, int expectedSilver, int expectedCopper)
        {
            Assert.IsTrue(CurrencyRules.TryFromParts(gold, silver, copper, out var amount));
            Assert.AreEqual(expectedTotal, amount.TotalCopper);
            Assert.AreEqual(expectedGold, amount.Gold);
            Assert.AreEqual(expectedSilver, amount.Silver);
            Assert.AreEqual(expectedCopper, amount.Copper);
        }

        [Test]
        public void TryFromParts_ZeroPartsIsZero()
        {
            Assert.IsTrue(CurrencyRules.TryFromParts(0, 0, 0, out var amount));
            Assert.AreEqual(CurrencyAmount.Zero, amount);
        }

        [TestCase(-1L, 0L, 0L)]
        [TestCase(0L, -1L, 0L)]
        [TestCase(0L, 0L, -1L)]
        [TestCase(-1L, -1L, -1L)]
        public void TryFromParts_RejectsNegativeParts(long gold, long silver, long copper)
        {
            Assert.IsFalse(CurrencyRules.TryFromParts(gold, silver, copper, out var amount));
            Assert.AreEqual(CurrencyAmount.Zero, amount);
        }

        [Test]
        public void TryFromParts_RejectsOverflow()
        {
            Assert.IsFalse(CurrencyRules.TryFromParts(long.MaxValue, 0, 0, out var a));
            Assert.AreEqual(CurrencyAmount.Zero, a);

            Assert.IsFalse(CurrencyRules.TryFromParts(0, long.MaxValue, 0, out var b));
            Assert.AreEqual(CurrencyAmount.Zero, b);

            Assert.IsFalse(CurrencyRules.TryFromParts(long.MaxValue, long.MaxValue, long.MaxValue, out var c));
            Assert.AreEqual(CurrencyAmount.Zero, c);
        }

        [Test]
        public void TryFromParts_AcceptsLongMaxBoundary()
        {
            Assert.IsTrue(CurrencyRules.TryFromParts(92233720368547L, 0, 75807, out var amount));
            Assert.AreEqual(long.MaxValue, amount.TotalCopper);
        }

        [TestCase(-1L, 0L, false)]
        [TestCase(0L, -1L, false)]
        [TestCase(0L, 0L, true)]
        [TestCase(99L, 100L, false)]
        [TestCase(100L, 100L, true)]
        [TestCase(101L, 100L, true)]
        [TestCase(long.MaxValue, long.MaxValue, true)]
        [TestCase(0L, long.MaxValue, false)]
        public void CanAfford_ComparesValidValues(long balance, long cost, bool expected)
        {
            Assert.AreEqual(expected, CurrencyRules.CanAfford(balance, cost));
        }

        [Test]
        public void TrySpend_SucceedsAndLeavesRemainder()
        {
            Assert.IsTrue(CurrencyRules.TrySpend(100, 30, out var remaining));
            Assert.AreEqual(70L, remaining);

            Assert.IsTrue(CurrencyRules.TrySpend(100, 100, out remaining));
            Assert.AreEqual(0L, remaining);

            Assert.IsTrue(CurrencyRules.TrySpend(long.MaxValue, long.MaxValue, out remaining));
            Assert.AreEqual(0L, remaining);
        }

        [Test]
        public void TrySpend_RejectsBadInput_AndKeepsBalance()
        {
            Assert.IsFalse(CurrencyRules.TrySpend(-1, 0, out var remaining));
            Assert.AreEqual(-1L, remaining);

            Assert.IsFalse(CurrencyRules.TrySpend(100, -1, out remaining));
            Assert.AreEqual(100L, remaining);

            Assert.IsFalse(CurrencyRules.TrySpend(100, 101, out remaining));
            Assert.AreEqual(100L, remaining);

            Assert.IsFalse(CurrencyRules.TrySpend(0, long.MaxValue, out remaining));
            Assert.AreEqual(0L, remaining);
        }

        [Test]
        public void TryAdd_AddsAndAcceptsLongMax()
        {
            Assert.IsTrue(CurrencyRules.TryAdd(100, 50, out var result));
            Assert.AreEqual(150L, result);

            Assert.IsTrue(CurrencyRules.TryAdd(0, long.MaxValue, out result));
            Assert.AreEqual(long.MaxValue, result);

            Assert.IsTrue(CurrencyRules.TryAdd(0, 0, out result));
            Assert.AreEqual(0L, result);
        }

        [Test]
        public void TryAdd_RejectsBadInput_AndKeepsBalance()
        {
            Assert.IsFalse(CurrencyRules.TryAdd(-1, 0, out var result));
            Assert.AreEqual(-1L, result);

            Assert.IsFalse(CurrencyRules.TryAdd(100, -1, out result));
            Assert.AreEqual(100L, result);

            Assert.IsFalse(CurrencyRules.TryAdd(long.MaxValue, 1, out result));
            Assert.AreEqual(long.MaxValue, result);
        }

        [TestCase(-1L, "0C")]
        [TestCase(-100000L, "0C")]
        [TestCase(0L, "0C")]
        [TestCase(1L, "1C")]
        [TestCase(45L, "45C")]
        [TestCase(99L, "99C")]
        [TestCase(100L, "1S")]
        [TestCase(101L, "1S 1C")]
        [TestCase(105L, "1S 5C")]
        [TestCase(150L, "1S 50C")]
        [TestCase(99999L, "999S 99C")]
        [TestCase(100000L, "1G")]
        [TestCase(100005L, "1G 5C")]
        [TestCase(100100L, "1G 1S")]
        [TestCase(125040L, "1G 250S 40C")]
        [TestCase(2147483648L, "21474G 836S 48C")]
        [TestCase(long.MaxValue, "92233720368547G 758S 7C")]
        public void Format_OmitsZeroDenominations(long total, string expected)
        {
            Assert.AreEqual(expected, CurrencyRules.Format(total));
        }

        [Test]
        public void Format_AcceptsCurrencyAmount()
        {
            Assert.AreEqual("1G 250S 40C", CurrencyRules.Format(CurrencyRules.FromTotalCopper(125040)));
            Assert.AreEqual("0C", CurrencyRules.Format(CurrencyAmount.Zero));
        }

        [Test]
        public void Format_UsesInvariantDigits_NoLocaleGrouping()
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                Assert.AreEqual("92233720368547G 758S 7C", CurrencyRules.Format(long.MaxValue));
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }

        [Test]
        public void AppendFormatted_MatchesFormat()
        {
            long[] values = { -1, 0, 1, 99, 100, 105, 125040, 2147483648L, long.MaxValue };
            foreach (long value in values)
            {
                var builder = new StringBuilder();
                CurrencyRules.AppendFormatted(builder, value);
                Assert.AreEqual(CurrencyRules.Format(value), builder.ToString(), "value " + value);
            }
        }

        [Test]
        public void AppendFormatted_AppendsToNonEmptyBuilder()
        {
            var builder = new StringBuilder("Price: ");
            CurrencyRules.AppendFormatted(builder, 125040);
            Assert.AreEqual("Price: 1G 250S 40C", builder.ToString());

            builder.Clear();
            CurrencyRules.AppendFormatted(builder, 0);
            Assert.AreEqual("0C", builder.ToString());
        }

        [Test]
        public void AppendFormatted_NullBuilderIsNoOp()
        {
            StringBuilder builder = null;
            Assert.DoesNotThrow(() => CurrencyRules.AppendFormatted(builder, 100000));
        }

        [Test]
        public void CurrencyAmount_EqualityAndHash()
        {
            var fromRules = CurrencyRules.FromTotalCopper(125040);
            var constructed = new CurrencyAmount(125040);

            Assert.IsTrue(fromRules.Equals(constructed));
            Assert.IsTrue(fromRules.Equals((object)constructed));
            Assert.IsTrue(fromRules == constructed);
            Assert.IsFalse(fromRules != constructed);
            Assert.AreEqual(fromRules.GetHashCode(), constructed.GetHashCode());

            Assert.IsTrue(fromRules != CurrencyRules.FromTotalCopper(125041));
            Assert.IsFalse(fromRules.Equals(CurrencyRules.FromTotalCopper(125041)));
        }

        [Test]
        public void CurrencyAmount_ZeroIsDefault_AndToStringDelegates()
        {
            Assert.AreEqual(0L, CurrencyAmount.Zero.TotalCopper);
            Assert.AreEqual(CurrencyAmount.Zero, default(CurrencyAmount));
            Assert.AreEqual("0C", CurrencyAmount.Zero.ToString());

            Assert.AreEqual("1G 250S 40C", CurrencyRules.FromTotalCopper(125040).ToString());
            Assert.AreEqual(CurrencyAmount.Zero, new CurrencyAmount(-1));
        }
    }
}
