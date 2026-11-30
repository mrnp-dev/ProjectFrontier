using System;

namespace ProjectFrontier.Raid
{
    /// <summary>
    /// Pure, allocation-free-per-tick raid simulation (#24). Raiders walk a <see cref="RaidFlowField"/> to the town
    /// centre; the adventurers in <see cref="RaidState"/> fight them with damage scaled by morale and stance.
    /// Morale lives in <see cref="RaidState.morale"/> so a save/load round trip keeps it. No Unity types, no Physics2D.
    /// A wave that is interrupted by a load restarts from its beginning with the saved morale (enemies are not saved).
    /// </summary>
    public sealed class RaidSimulation
    {
        public const int MaxRaiders = 24;
        public const float StepSeconds = 0.5f;
        public const float FightSeconds = 1f;
        public const int RaiderHp = 12;
        public const int BruteHp = 30;
        public const int FighterDamage = 6;
        public const int GateDamage = 5;          // town integrity lost per raider that reaches the centre
        public const float MaxRaidSeconds = 240f;
        /// <summary>Defenders only hit raiders within this many flow-field steps of the gate (#81: they used to hit raiders anywhere, so every raider died at the spawn point, unseen).</summary>
        public const int EngageRange = 14;

        public static int WaveSize(int wave) => Math.Min(MaxRaiders, 4 + 3 * Math.Max(0, wave));

        private readonly RaidState _state;
        private readonly RaidFlowField _field;
        private readonly AdventurerTemperament[] _temps;
        private readonly int _spawnX, _spawnY;
        private readonly bool[] _alive = new bool[MaxRaiders];
        private readonly int[] _x = new int[MaxRaiders];
        private readonly int[] _y = new int[MaxRaiders];
        private readonly int[] _hp = new int[MaxRaiders];
        private readonly float[] _flattered;
        private float _stepTimer, _fightTimer, _elapsed;
        private int _spawned, _waveSize, _wavesCleared, _fightTick;

        public bool Finished { get; private set; }
        public RaidOutcome Result { get; private set; }
        public int WavesCleared => _wavesCleared;
        public int AliveCount { get; private set; }
        public int FighterCount => _temps.Length;

        public bool IsAlive(int i) => i >= 0 && i < MaxRaiders && _alive[i];
        public int RaiderX(int i) => _x[i];
        public int RaiderY(int i) => _y[i];
        public bool IsBrute(int i) => _hp[i] > RaiderHp;
        /// <summary>True while the raider is inside the defenders' reach (the view tints it).</summary>
        public bool IsEngaged(int i) => i >= 0 && i < MaxRaiders && _alive[i] && _field.Distance(_x[i], _y[i]) <= EngageRange;
        /// <summary>Counts fight rounds; the view pulses the defenders when it changes.</summary>
        public int FightRound => _fightTick;
        public int SpawnX => _spawnX;
        public int SpawnY => _spawnY;

        public RaidSimulation(RaidState state, RaidFlowField field, int spawnX, int spawnY)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _field = field ?? throw new ArgumentNullException(nameof(field));
            _spawnX = spawnX; _spawnY = spawnY;
            _temps = new AdventurerTemperament[state.fighterIds.Length];
            for (int i = 0; i < _temps.Length; i++) _temps[i] = AdventurerRoster.Find(state.fighterIds[i]);
            _flattered = new float[_temps.Length];
            _wavesCleared = state.wave;   // earlier waves were already cleared before the save
            BeginWave();
        }

        private void BeginWave()
        {
            _waveSize = WaveSize(_state.wave);
            _spawned = 0;
            AliveCount = 0;
            for (int i = 0; i < MaxRaiders; i++) _alive[i] = false;
            _stepTimer = 0f;
        }

        public int MoraleOf(int fighter) => _state.morale[fighter];
        public RaidStance StanceOf(int fighter) => _temps[fighter] == null ? RaidStance.Steady : RaidMoraleRules.Stance(_temps[fighter], _state.morale[fighter]);

        /// <summary>Average morale 0..100 across fighters (50 when there are none).</summary>
        public int AverageMorale()
        {
            if (_state.morale.Length == 0) return 50;
            int sum = 0;
            for (int i = 0; i < _state.morale.Length; i++) sum += _state.morale[i];
            return sum / _state.morale.Length;
        }

        public int PanickingCount()
        {
            int n = 0;
            for (int i = 0; i < _temps.Length; i++) if (StanceOf(i) == RaidStance.Panicking) n++;
            return n;
        }

        /// <summary>
        /// A player action (Encouraged / Flattered / Taunted). Fighters who ignore orders at their current morale
        /// ignore Encouraged unless flattered in the last 20 seconds. Returns how many fighters were affected.
        /// </summary>
        public int PlayerAction(RaidMoraleEvent e)
        {
            int n = 0;
            for (int i = 0; i < _temps.Length; i++)
            {
                AdventurerTemperament t = _temps[i];
                if (t == null) continue;
                if (e == RaidMoraleEvent.Flattered) _flattered[i] = 20f;
                else if (e == RaidMoraleEvent.Encouraged && !RaidMoraleRules.FollowsOrders(t, _state.morale[i], _flattered[i] > 0f)) continue;
                _state.morale[i] = RaidMoraleRules.Apply(t, _state.morale[i], e);
                n++;
            }
            return n;
        }

        public void Tick(float dt)
        {
            if (Finished || dt <= 0f) return;
            _elapsed += dt;
            for (int i = 0; i < _flattered.Length; i++) if (_flattered[i] > 0f) _flattered[i] -= dt;
            _stepTimer += dt;
            while (_stepTimer >= StepSeconds && !Finished) { _stepTimer -= StepSeconds; Step(); }
            _fightTimer += dt;
            while (_fightTimer >= FightSeconds && !Finished) { _fightTimer -= FightSeconds; Fight(); }
            if (!Finished && _elapsed >= MaxRaidSeconds) Finish();
        }

        private void Step()
        {
            if (_spawned < _waveSize) SpawnOne();
            for (int i = 0; i < MaxRaiders; i++)
            {
                if (!_alive[i]) continue;
                if (_field.Distance(_x[i], _y[i]) == 0)
                {
                    _alive[i] = false; AliveCount--;
                    _state.townIntegrity = Math.Max(0, _state.townIntegrity - GateDamage);
                    ApplyToAll(RaidMoraleEvent.HeavyHit);
                    continue;
                }
                if (_field.NextStep(_x[i], _y[i], out int dx, out int dy)) { _x[i] += dx; _y[i] += dy; }
                else { _alive[i] = false; AliveCount--; }   // cut off from the goal: the raider gives up
            }
            CheckWave();
        }

        private void SpawnOne()
        {
            for (int i = 0; i < MaxRaiders; i++)
            {
                if (_alive[i]) continue;
                bool brute = _state.wave == _state.wavesTotal - 1 && _spawned == _waveSize - 1;
                _alive[i] = true; _x[i] = _spawnX; _y[i] = _spawnY; _hp[i] = brute ? BruteHp : RaiderHp;
                _spawned++; AliveCount++;
                if (brute) ApplyToAll(RaidMoraleEvent.BigEnemyAppears);
                return;
            }
        }

        private void Fight()
        {
            int n = _temps.Length;
            for (int f = 0; f < n; f++)
            {
                AdventurerTemperament t = _temps[f];
                if (t == null || StanceOf(f) == RaidStance.Panicking) continue;
                int target = ClosestToGoal();
                if (target < 0) break;
                int dmg = (int)Math.Round(FighterDamage * RaidMoraleRules.DamageDealtMultiplier(t, _state.morale[f]));
                _hp[target] -= Math.Max(1, dmg);
                if (_hp[target] <= 0)
                {
                    _alive[target] = false; AliveCount--;
                    _state.morale[f] = RaidMoraleRules.Apply(t, _state.morale[f], RaidMoraleEvent.EnemySlain);
                }
            }
            _fightTick++;
            if (n > 0 && AliveCount > n * 2 && _temps[_fightTick % n] != null)
            {
                int k = _fightTick % n;
                _state.morale[k] = RaidMoraleRules.Apply(_temps[k], _state.morale[k], RaidMoraleEvent.HeavyHit);
            }
            CheckWave();
        }

        private int ClosestToGoal()
        {
            int best = -1, bestD = int.MaxValue;
            for (int i = 0; i < MaxRaiders; i++)
            {
                if (!_alive[i]) continue;
                int d = _field.Distance(_x[i], _y[i]);
                if (d > EngageRange) continue;   // out of reach: still walking in
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        private void ApplyToAll(RaidMoraleEvent e)
        {
            for (int i = 0; i < _temps.Length; i++)
                if (_temps[i] != null) _state.morale[i] = RaidMoraleRules.Apply(_temps[i], _state.morale[i], e);
        }

        private void CheckWave()
        {
            if (Finished) return;
            if (_state.townIntegrity <= 0) { Finish(); return; }
            if (_spawned < _waveSize || AliveCount > 0) return;
            _wavesCleared++;
            ApplyToAll(RaidMoraleEvent.WaveCleared);
            _state.wave++;
            if (_state.wave >= _state.wavesTotal) { _state.wave = _state.wavesTotal - 1; Finish(); }
            else BeginWave();
        }

        private void Finish()
        {
            Finished = true;
            for (int i = 0; i < MaxRaiders; i++) _alive[i] = false;
            AliveCount = 0;
            Result = RaidOutcomeRules.Decide(_wavesCleared, _state.wavesTotal, _temps.Length, PanickingCount(), _state.townIntegrity);
        }
    }
}
