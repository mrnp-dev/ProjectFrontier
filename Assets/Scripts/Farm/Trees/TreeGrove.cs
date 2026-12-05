using System;

namespace ProjectFrontier.Farm
{
    /// <summary>One fixed tree position on the Homestead (#232). X/Y are the trunk base in world units.</summary>
    public readonly struct TreeSpot
    {
        public readonly TreeKind Kind;
        public readonly float X;
        public readonly float Y;

        public TreeSpot(TreeKind kind, float x, float y)
        {
            Kind = kind;
            X = x;
            Y = y;
        }
    }

    /// <summary>What one swing of the axe did to the grove (#232).</summary>
    public readonly struct GroveChop
    {
        public readonly int Index;
        public readonly ChopOutcome Outcome;
        public readonly int Wood;
        /// <summary>The axe was already broken: nothing happened and nothing was spent.</summary>
        public readonly bool AxeWasBroken;
        /// <summary>This swing spent the last point of durability.</summary>
        public readonly bool AxeBrokeNow;

        public GroveChop(int index, ChopOutcome outcome, int wood, bool axeWasBroken, bool axeBrokeNow)
        {
            Index = index;
            Outcome = outcome;
            Wood = wood;
            AxeWasBroken = axeWasBroken;
            AxeBrokeNow = axeBrokeNow;
        }

        public bool Landed => Outcome == ChopOutcome.Hit || Outcome == ChopOutcome.Felled;
    }

    /// <summary>
    /// The Homestead trees (#232, step 2 of #112): a fixed set of spots, one <see cref="TreeState"/> each, driven by
    /// the merged <see cref="TreeRules"/>. Pure C#: no scene, no per-tree MonoBehaviour. Regrowth runs on elapsed
    /// seconds, so an offline gap catches up on load with no timers.
    /// </summary>
    public sealed class TreeGrove
    {
        /// <summary>
        /// Trunk bases around the Homestead edge: a row south of the 8x4 plot block (plots span x -21.5..-14.5, y -3.5..-0.5) and two on the east side, clear of the cottage (-18.5, 4.2), bench (-15.2, 2.1) and rest post (-21.2, 2.1).
        /// Placeholder layout (assumption in the #232 PR): positions are easy to retune here.
        /// </summary>
        public static readonly TreeSpot[] DefaultSpots =
        {
            new TreeSpot(TreeKind.Oak,  -22.3f, -6.6f),
            new TreeSpot(TreeKind.Pine, -19.4f, -6.6f),
            new TreeSpot(TreeKind.Oak,  -16.5f, -6.6f),
            new TreeSpot(TreeKind.Pine, -13.6f, -6.6f),
            new TreeSpot(TreeKind.Oak,  -12.4f, -1.8f),
            new TreeSpot(TreeKind.Pine, -12.6f,  5.6f),
        };

        private readonly TreeSpot[] _spots;
        private readonly TreeState[] _states;

        /// <summary>Raised with the tree index after it changed (hit, felled, regrown, loaded).</summary>
        public event Action<int> TreeChanged;

        public TreeGrove() : this(null) { }

        public TreeGrove(TreeSpot[] spots)
        {
            _spots = spots ?? DefaultSpots;
            _states = new TreeState[_spots.Length];
            for (int i = 0; i < _states.Length; i++) _states[i] = new TreeState();
        }

        public int Count => _spots.Length;

        /// <summary>True while at least one stump is regrowing, so callers can skip the tick otherwise.</summary>
        public bool AnyFelled
        {
            get
            {
                for (int i = 0; i < _states.Length; i++) if (_states[i].Felled) return true;
                return false;
            }
        }
        public TreeSpot Spot(int index) => _spots[index];
        public TreeDef Def(int index) => TreeTable.Get(_spots[index].Kind);
        public TreeState State(int index) => _states[index];

        /// <summary>Nearest standing tree within <paramref name="radius"/> of the point, or false when none.</summary>
        public bool TryFindNearest(float x, float y, float radius, out int index)
        {
            index = -1;
            float best = radius * radius;
            for (int i = 0; i < _spots.Length; i++)
            {
                if (_states[i].Felled) continue;
                float dx = _spots[i].X - x, dy = _spots[i].Y - y;
                float d = dx * dx + dy * dy;
                if (d > best) continue;
                best = d;
                index = i;
            }
            return index >= 0;
        }

        /// <summary>
        /// One swing at tree <paramref name="index"/>. A broken axe does nothing and costs nothing. Every swing that
        /// lands (a hit or the felling blow) wears the axe by <see cref="AxeState.CostPerChop"/>. Wood is the caller's to add.
        /// </summary>
        public GroveChop Chop(int index, AxeState axe)
        {
            if (index < 0 || index >= _spots.Length || axe == null)
                return new GroveChop(index, ChopOutcome.None, 0, false, false);
            if (axe.IsBroken)
                return new GroveChop(index, ChopOutcome.None, 0, true, false);

            ChopResult r = TreeRules.Chop(_states[index], Def(index), AxeState.Tier);
            bool landed = r.Outcome == ChopOutcome.Hit || r.Outcome == ChopOutcome.Felled;
            bool brokeNow = false;
            if (landed)
            {
                axe.TryUse();
                brokeNow = axe.IsBroken;
                TreeChanged?.Invoke(index);
            }
            return new GroveChop(index, r.Outcome, r.WoodYielded, false, brokeNow);
        }

        /// <summary>Advances every stump's regrow timer. Returns how many trees stood up again.</summary>
        public int Advance(float elapsedSec)
        {
            int regrown = 0;
            for (int i = 0; i < _states.Length; i++)
            {
                if (!_states[i].Felled) continue;
                TreeRules.Advance(_states[i], Def(i), elapsedSec);
                if (_states[i].Felled) continue;
                regrown++;
                TreeChanged?.Invoke(i);
            }
            return regrown;
        }

        /// <summary>Trees that are not in their default state, plus the axe. Written into an optional save block.</summary>
        public GroveSaveData ToSave(AxeState axe)
        {
            var data = new GroveSaveData { axeDurability = axe != null ? axe.ToSaved() : -1 };
            for (int i = 0; i < _states.Length; i++)
            {
                TreeState s = _states[i];
                if (!s.Felled && s.HitsTaken <= 0) continue;
                data.trees.Add(new TreeSaveEntry { index = i, hits = s.HitsTaken, felled = s.Felled, regrowSec = s.RegrowRemainingSec });
            }
            return data;
        }

        /// <summary>
        /// Restores a save block. A null block (older save) gives every tree standing and a full axe. Out-of-range
        /// indices are skipped; hits and regrow time are clamped; a felled entry with no time left stands again.
        /// <paramref name="offlineSec"/> is the time since the save was written; stumps regrow by it.
        /// </summary>
        public void LoadFrom(GroveSaveData data, AxeState axe, float offlineSec)
        {
            for (int i = 0; i < _states.Length; i++)
            {
                _states[i].HitsTaken = 0;
                _states[i].Felled = false;
                _states[i].RegrowRemainingSec = 0f;
            }
            if (axe != null) axe.LoadSaved(data != null ? data.axeDurability : -1);
            if (data != null && data.trees != null)
            {
                for (int n = 0; n < data.trees.Count; n++)
                {
                    TreeSaveEntry e = data.trees[n];
                    if (e == null || e.index < 0 || e.index >= _states.Length) continue;
                    TreeDef def = Def(e.index);
                    TreeState s = _states[e.index];
                    float regrow = float.IsNaN(e.regrowSec) ? 0f : Math.Max(0f, Math.Min(def.RegrowSec, e.regrowSec));
                    if (e.felled && regrow > 0f)
                    {
                        s.Felled = true;
                        s.RegrowRemainingSec = regrow;
                        s.HitsTaken = 0;
                    }
                    else if (!e.felled)
                    {
                        s.HitsTaken = Math.Max(0, Math.Min(def.HitsToFell - 1, e.hits));
                    }
                }
            }
            if (offlineSec > 0f)
            {
                for (int i = 0; i < _states.Length; i++) TreeRules.Advance(_states[i], Def(i), offlineSec);
            }
            for (int i = 0; i < _states.Length; i++) TreeChanged?.Invoke(i);
        }
    }
}
