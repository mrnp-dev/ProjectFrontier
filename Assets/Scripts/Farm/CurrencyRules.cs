using System;
using System.Text;

namespace ProjectFrontier.Farm
{
    /// <summary>
    /// Pure three-tier currency rules (Step 1 of #240): 100 Copper = 1 Silver, 1,000 Silver = 1 Gold.
    /// No Unity types and no per-frame allocation on the hot <see cref="AppendFormatted"/> path.
    /// </summary>
    public static class CurrencyRules
    {
        public const int CopperPerSilver = 100;
        public const int SilverPerGold = 1000;
        public const long CopperPerGold = 100000;

        /// <summary>Splits copper into Gold/Silver/Copper. Negative totals clamp to zero.</summary>
        public static CurrencyAmount FromTotalCopper(long totalCopper) => new CurrencyAmount(totalCopper);

        /// <summary>
        /// Builds an amount from loose parts. Negative parts are rejected and carry is normalized
        /// (150C = 1S 50C, 1200S = 1G 200S). Overflow returns false and <see cref="CurrencyAmount.Zero"/>.
        /// </summary>
        public static bool TryFromParts(long gold, long silver, long copper, out CurrencyAmount amount)
        {
            amount = CurrencyAmount.Zero;
            if (gold < 0 || silver < 0 || copper < 0) return false;

            long total;
            try
            {
                checked
                {
                    total = gold * CopperPerGold;
                    total += silver * CopperPerSilver;
                    total += copper;
                }
            }
            catch (OverflowException)
            {
                return false;
            }

            amount = new CurrencyAmount(total);
            return true;
        }

        /// <summary>True only when both values are valid and the balance covers the cost.</summary>
        public static bool CanAfford(long balanceCopper, long costCopper)
        {
            if (balanceCopper < 0 || costCopper < 0) return false;
            return balanceCopper >= costCopper;
        }

        /// <summary>
        /// Spends copper. Returns false and leaves <paramref name="remainingCopper"/> equal to the
        /// balance when the balance or cost is negative, or the balance is insufficient.
        /// </summary>
        public static bool TrySpend(long balanceCopper, long costCopper, out long remainingCopper)
        {
            remainingCopper = balanceCopper;
            if (balanceCopper < 0 || costCopper < 0 || balanceCopper < costCopper) return false;
            remainingCopper = balanceCopper - costCopper;
            return true;
        }

        /// <summary>
        /// Adds copper. Returns false and leaves <paramref name="newBalanceCopper"/> equal to the
        /// balance when the balance or delta is negative, or the addition would overflow.
        /// </summary>
        public static bool TryAdd(long balanceCopper, long deltaCopper, out long newBalanceCopper)
        {
            newBalanceCopper = balanceCopper;
            if (balanceCopper < 0 || deltaCopper < 0) return false;
            if (balanceCopper > long.MaxValue - deltaCopper) return false;
            newBalanceCopper = balanceCopper + deltaCopper;
            return true;
        }

        /// <summary>Formats copper as compact, largest-to-smallest units, e.g. 125040 -&gt; "1G 250S 40C".</summary>
        public static string Format(long totalCopper)
        {
            var builder = new StringBuilder(24);
            AppendFormatted(builder, totalCopper);
            return builder.ToString();
        }

        /// <summary>Formats an amount; delegates to <see cref="Format(long)"/>.</summary>
        public static string Format(CurrencyAmount amount) => Format(amount.TotalCopper);

        /// <summary>
        /// Appends the same text as <see cref="Format(long)"/> without intermediate string allocation.
        /// A null builder is a safe no-op.
        /// </summary>
        public static void AppendFormatted(StringBuilder builder, long totalCopper)
        {
            if (builder == null) return;

            long total = totalCopper < 0 ? 0 : totalCopper;
            if (total == 0)
            {
                builder.Append('0');
                builder.Append('C');
                return;
            }

            long gold = total / CopperPerGold;
            int silver = (int)((total / CopperPerSilver) % SilverPerGold);
            int copper = (int)(total % CopperPerSilver);

            bool wrote = false;
            if (gold > 0)
            {
                AppendNumber(builder, gold);
                builder.Append('G');
                wrote = true;
            }
            if (silver > 0)
            {
                if (wrote) builder.Append(' ');
                AppendNumber(builder, silver);
                builder.Append('S');
                wrote = true;
            }
            if (copper > 0)
            {
                if (wrote) builder.Append(' ');
                AppendNumber(builder, copper);
                builder.Append('C');
            }
        }

        // Invariant integer digits only: no locale separators and no temporary string/array.
        private static void AppendNumber(StringBuilder builder, long value)
        {
            if (value <= 0)
            {
                builder.Append('0');
                return;
            }

            long divisor = 1;
            while (value / divisor >= 10) divisor *= 10;

            while (divisor > 0)
            {
                builder.Append((char)('0' + (int)((value / divisor) % 10)));
                divisor /= 10;
            }
        }
    }

    /// <summary>
    /// Immutable copper amount with derived Gold/Silver/Copper units. Negative totals clamp to zero.
    /// </summary>
    public readonly struct CurrencyAmount : IEquatable<CurrencyAmount>
    {
        public CurrencyAmount(long totalCopper)
        {
            TotalCopper = totalCopper < 0 ? 0 : totalCopper;
        }

        public long TotalCopper { get; }
        public long Gold => TotalCopper / CurrencyRules.CopperPerGold;
        public int Silver => (int)((TotalCopper / CurrencyRules.CopperPerSilver) % CurrencyRules.SilverPerGold);
        public int Copper => (int)(TotalCopper % CurrencyRules.CopperPerSilver);

        public static CurrencyAmount Zero => default;

        public bool Equals(CurrencyAmount other) => TotalCopper == other.TotalCopper;
        public override bool Equals(object obj) => obj is CurrencyAmount other && Equals(other);
        public override int GetHashCode() => TotalCopper.GetHashCode();
        public static bool operator ==(CurrencyAmount left, CurrencyAmount right) => left.Equals(right);
        public static bool operator !=(CurrencyAmount left, CurrencyAmount right) => !left.Equals(right);
        public override string ToString() => CurrencyRules.Format(TotalCopper);
    }
}
