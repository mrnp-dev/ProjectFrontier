using System;

namespace ProjectFrontier.Combat
{
    /// <summary>
    /// The player's fight state in the ruins (#22): HP, the attack chain, dodge roll with invulnerability frames, and the
    /// short mercy invulnerability after each hit. Pure C#, ticked with the hitstop-scaled combat delta.
    /// <para>Knocked out = <see cref="IsDowned"/>. That only sends the player home (see <c>DungeonRules</c>); nothing here
    /// touches inventory, gold, gear or progress.</para>
    /// </summary>
    public sealed class PlayerCombatState
    {
        public const float AttackCooldown = 0.34f;
        public const float ComboWindow = 0.75f;
        public const float DodgeDuration = 0.26f;
        public const float DodgeCooldown = 0.6f;
        public const float DodgeSpeedMultiplier = 2.6f;
        public const float HurtInvulnerability = 0.7f;
        public const float HurtKnockbackSeconds = 0.12f;

        public int MaxHp { get; private set; }
        public int Hp { get; private set; }
        public bool IsDowned => Hp <= 0;
        public float HpFraction => MaxHp > 0 ? (float)Hp / MaxHp : 0f;

        /// <summary>0, 1, 2 for the swing just started; 2 is the finisher.</summary>
        public int ComboStep { get; private set; } = -1;
        public bool IsDodging => _dodgeTime > 0f;
        public bool IsInvulnerable => _dodgeTime > 0f || _invulnTime > 0f || IsDowned;
        public bool IsKnockedBack => _knockTime > 0f;
        public bool CanAttack => !IsDowned && _attackCd <= 0f && !IsDodging;
        public bool CanDodge => !IsDowned && _dodgeCd <= 0f && !IsDodging;
        /// <summary>Seconds left in the current attack's swing pose (for visuals).</summary>
        public float SwingTime { get; private set; }

        private float _attackCd, _comboTimer, _dodgeTime, _dodgeCd, _invulnTime, _knockTime;

        public PlayerCombatState(int maxHp)
        {
            ResetFull(maxHp);
        }

        /// <summary>Full HP, all timers clear (entering the ruins, or after any exit).</summary>
        public void ResetFull(int maxHp)
        {
            MaxHp = Math.Max(1, maxHp);
            Hp = MaxHp;
            ComboStep = -1;
            _attackCd = _comboTimer = _dodgeTime = _dodgeCd = _invulnTime = _knockTime = 0f;
            SwingTime = 0f;
        }

        /// <summary>Max HP changed (armour): keep the same missing HP, never below 1 while alive.</summary>
        public void SetMaxHp(int maxHp)
        {
            maxHp = Math.Max(1, maxHp);
            if (maxHp == MaxHp) return;
            int missing = MaxHp - Hp;
            MaxHp = maxHp;
            Hp = IsDowned ? 0 : Math.Max(1, Math.Min(MaxHp, MaxHp - missing));
        }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            _attackCd = Math.Max(0f, _attackCd - dt);
            _dodgeCd = Math.Max(0f, _dodgeCd - dt);
            _dodgeTime = Math.Max(0f, _dodgeTime - dt);
            _invulnTime = Math.Max(0f, _invulnTime - dt);
            _knockTime = Math.Max(0f, _knockTime - dt);
            SwingTime = Math.Max(0f, SwingTime - dt);
            if (_comboTimer > 0f)
            {
                _comboTimer -= dt;
                if (_comboTimer <= 0f) ComboStep = -1;
            }
        }

        /// <summary>Starts a swing if ready. Returns the combo step (0..2) or -1 when the swing couldn't start.</summary>
        public int TryAttack()
        {
            if (!CanAttack) return -1;
            ComboStep = ComboStep >= 2 || _comboTimer <= 0f ? 0 : ComboStep + 1;
            _comboTimer = ComboWindow;
            _attackCd = ComboStep == 2 ? AttackCooldown * 1.6f : AttackCooldown;
            SwingTime = 0.16f;
            return ComboStep;
        }

        public bool TryDodge()
        {
            if (!CanDodge) return false;
            _dodgeTime = DodgeDuration;
            _dodgeCd = DodgeDuration + DodgeCooldown;
            ComboStep = -1;
            _comboTimer = 0f;
            return true;
        }

        /// <summary>Applies a hit after armour. Returns the HP actually lost (0 while dodging, in mercy frames, or downed).</summary>
        public int TakeHit(int damageAfterArmor)
        {
            if (damageAfterArmor <= 0 || IsInvulnerable) return 0;
            int lost = Math.Min(Hp, damageAfterArmor);
            Hp -= lost;
            _invulnTime = HurtInvulnerability;
            _knockTime = HurtKnockbackSeconds;
            return lost;
        }

        /// <summary>Heals up to max; returns the HP restored. A downed player can't be healed (they're already on the way home).</summary>
        public int Heal(int amount)
        {
            if (amount <= 0 || IsDowned) return 0;
            int healed = Math.Min(amount, MaxHp - Hp);
            Hp += healed;
            return healed;
        }
    }
}
