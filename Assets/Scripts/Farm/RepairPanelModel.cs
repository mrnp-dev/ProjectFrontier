using System.Collections.Generic;

namespace ProjectFrontier.Farm
{
    /// <summary>One row of Bram's repair panel (#236). Plain data so EditMode can test the row building.</summary>
    public struct RepairRow
    {
        public GearInstance Gear;
        public string Title;
        /// <summary>Price line when repairable, otherwise the refusal text.</summary>
        public string Detail;
        public string ButtonLabel;
        public bool CanConfirm;
        public RepairRefusal Refusal;
    }

    /// <summary>
    /// Builds the repair rows from the player's gear and gold using the merged <see cref="RepairService"/> and
    /// <see cref="RepairServiceText"/> (#233). Pure C#; runs on open/refresh only, never per frame.
    /// </summary>
    public static class RepairPanelModel
    {
        /// <summary>
        /// Fills <paramref name="rows"/> with every damaged piece (full-durability gear is not listed). Broken weapons and
        /// armor are listed and refused. The refusal is checked first: QuoteText prints 0G on a full or broken item.
        /// </summary>
        public static void Build(IReadOnlyList<GearInstance> gear, int gold, List<RepairRow> rows)
        {
            rows.Clear();
            if (gear == null) return;
            for (int i = 0; i < gear.Count; i++)
            {
                GearInstance g = gear[i];
                GearDef def = g != null ? GearDefs.Get(g.DefId) : null;
                if (def == null || RepairRules.Missing(g, def) <= 0) continue;
                rows.Add(MakeRow(g, def, gold));
            }
        }

        public static RepairRow MakeRow(GearInstance g, GearDef def, int gold)
        {
            RepairQuote quote = RepairService.Quote(g, gold);
            int cur = g.Durability < 0 ? 0 : g.Durability;
            var row = new RepairRow
            {
                Gear = g,
                Title = def.Name.ToUpperInvariant() + " (" + cur + "/" + def.DurabilityMax + ")",
                Refusal = quote.Refusal,
                CanConfirm = quote.Ok
            };
            if (quote.Ok)
            {
                row.Detail = RepairServiceText.QuoteText(g);
                row.ButtonLabel = "REPAIR " + quote.Cost + "G";
            }
            else
            {
                // Refusal first: never show QuoteText for a refused row.
                row.Detail = RepairServiceText.RefusalText(quote.Refusal);
                row.ButtonLabel = quote.Refusal == RepairRefusal.Broken ? "BROKEN"
                    : quote.Refusal == RepairRefusal.NotEnoughGold ? "NEED " + quote.Cost + "G"
                    : "FULL";
            }
            return row;
        }
    }
}
