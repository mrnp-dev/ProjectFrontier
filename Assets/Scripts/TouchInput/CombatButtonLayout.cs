namespace ProjectFrontier.TouchInput
{
    public enum CombatSlot
    {
        Attack = 0,
        Dodge = 1,
        Skill1 = 2,
        Skill2 = 3,
        Skill3 = 4,
        Skill4 = 5,
        Potion = 6,
        Companion = 7,
        /// <summary>The TALK/interact button, moved here while the combat HUD is up so it never covers Attack/Dodge.</summary>
        Interact = 8
    }

    /// <summary>
    /// Pure layout table for the bottom-right combat cluster (#92). Units are canvas reference pixels (1280x720),
    /// measured from the bottom-right corner of the SAFE AREA (the HUD sits under SafeAreaFitter): a slot occupies
    /// x in [Right, Right+Width] leftwards from the right edge and y in [Bottom, Bottom+Height] upwards.
    /// One low row along the bottom keeps the fight in view: Attack in the corner (thumb rest), Dodge beside it,
    /// then four skill slots (#94). #93 makes Attack multifunction in place; the Potion sits above the corner and
    /// the Companion toggle above the Dodge/skill row. The joystick owns the lower-left 40% of the width, so the row never reaches it.
    /// </summary>
    public static class CombatButtonLayout
    {
        public const float CanvasWidth = 1280f;
        public const float CanvasHeight = 720f;
        public const float JoystickZoneWidth = CanvasWidth * 0.4f;
        public const float Margin = 16f;
        public const float Gap = 10f;
        /// <summary>Smallest allowed button side (about 48 dp on a 6-inch 1080p phone).</summary>
        public const float MinTouchSize = 76f;
        /// <summary>The cluster may never rise above this fraction of the height (view stays clear).</summary>
        public const float MaxClusterHeightFraction = 0.36f;

        public struct SlotRect
        {
            public float Right, Bottom, Width, Height;
            public float Left => Right + Width;
            public float Top => Bottom + Height;
        }

        public const int SlotCount = 9;
        public const int SkillSlotCount = 4;

        public static SlotRect Get(CombatSlot slot)
        {
            const float attack = 104f, dodge = 80f, skill = 76f;
            float dodgeRight = Margin + attack + Gap;               // 130
            float skillRight0 = dodgeRight + dodge + Gap;           // 220
            float stack = Margin + attack + Gap;                    // 130: above the corner
            switch (slot)
            {
                case CombatSlot.Attack: return R(Margin, Margin, attack, attack);
                case CombatSlot.Dodge: return R(dodgeRight, Margin, dodge, dodge);
                case CombatSlot.Skill1: return R(skillRight0, Margin, skill, skill);
                case CombatSlot.Skill2: return R(skillRight0 + (skill + Gap), Margin, skill, skill);
                case CombatSlot.Skill3: return R(skillRight0 + 2f * (skill + Gap), Margin, skill, skill);
                case CombatSlot.Skill4: return R(skillRight0 + 3f * (skill + Gap), Margin, skill, skill);
                case CombatSlot.Potion: return R(Margin + 14f, stack, skill, skill);
                case CombatSlot.Interact: return R(350f, 102f, 148f, 92f);   // above the skill row, right of the Companion toggle, clear of Potion
                default: return R(dodgeRight, Margin + dodge + Gap, 210f, 52f);   // companion toggle above the Dodge/skill row, only at the ruins gate
            }
        }

        public static CombatSlot SkillSlot(int index) => (CombatSlot)((int)CombatSlot.Skill1 + (index < 0 ? 0 : index > 3 ? 3 : index));

        public static bool Overlaps(SlotRect a, SlotRect b) =>
            a.Right < b.Left && b.Right < a.Left && a.Bottom < b.Top && b.Bottom < a.Top;

        /// <summary>Furthest the cluster reaches from the right edge.</summary>
        public static float ClusterWidth()
        {
            float w = 0f;
            for (int i = 0; i < SlotCount; i++) { float l = Get((CombatSlot)i).Left; if (l > w) w = l; }
            return w;
        }

        public static float ClusterHeight()
        {
            float h = 0f;
            for (int i = 0; i < SlotCount; i++) { float t = Get((CombatSlot)i).Top; if (t > h) h = t; }
            return h;
        }

        private static SlotRect R(float right, float bottom, float w, float h) =>
            new SlotRect { Right = right, Bottom = bottom, Width = w, Height = h };
    }
}
