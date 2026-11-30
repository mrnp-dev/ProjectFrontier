using ProjectFrontier.Combat;
using ProjectFrontier.Dungeon;
using ProjectFrontier.Farm;
using UnityEngine;

namespace ProjectFrontier
{
    /// <summary>
    /// The player's pet in the ruins (#23). Uses the #22 ally AI (<see cref="AllyBrain"/>) with a stance from its role
    /// (<see cref="PetCompanion.Stance"/>), sits on the Ally layer of the shared spatial hash (enemies can target it),
    /// and steers with the same context steering as Lyra. Knocked out = it trots home to the pen for the rest of the
    /// run; no penalty, bond never drops. A run together earns a little bond once a day.
    /// </summary>
    public sealed partial class FrontierCombatManager
    {
        private GameObject _pet;
        private SpriteRenderer _petBody;
        private string _petSpecies;
        private int _petHp, _petHandle = -1;
        private float _petAttackCd, _petFlash;
        private Vector2 _petKnock;
        private bool _petDownedThisRun, _petJoinedThisRun;

        /// <summary>True while the pet is fighting beside the player.</summary>
        public bool PetInParty => _pet != null && _pet.activeSelf;

        private PetState PetData() => _farm != null ? _farm.Pet : null;

        private void PlacePet(DungeonFloorContext floor)
        {
            PetState data = PetData();
            if (floor.FloorNumber == 1) { _petDownedThisRun = false; _petJoinedThisRun = false; }
            if (data == null || !data.IsOutWithPlayer || _petDownedThisRun) { HidePet(); return; }
            if (_pet == null) BuildPet();
            if (_petSpecies != data.Species.Id)
            {
                _petBody.sprite = PixelArtFactory.GetPetSprite(data.Species.Id);
                _petSpecies = data.Species.Id;
            }
            if (floor.FloorNumber == 1 || !_pet.activeSelf) _petHp = data.MaxHp;
            var player = PlayerController2D.Instance;
            Vector2 p = player != null ? (Vector2)player.transform.position + new Vector2(0.9f, -0.3f) : (Vector2)floor.CellToWorld(floor.Layout.Entry);
            _pet.transform.position = p;
            _petKnock = Vector2.zero;
            _petHandle = _grid.Insert(p, CombatLayers.Ally, PetPayload);
            _pet.SetActive(true);
            _petJoinedThisRun = true;
        }

        private void HidePet()
        {
            if (_pet != null) _pet.SetActive(false);
            if (_petHandle >= 0 && _grid.IsValid(_petHandle)) _grid.Remove(_petHandle);
            _petHandle = -1;
        }

        private void EndPetRun()
        {
            HidePet();
            PetState data = PetData();
            if (_petJoinedThisRun && data != null && _farm != null) data.RecordAdventure(_farm.CurrentDay);
            _petJoinedThisRun = false;
        }

        private void UpdatePet(Vector2 ppos, float dt)
        {
            if (_pet == null || !_pet.activeSelf) return;
            PetState data = PetData();
            if (data == null || !data.HasPet) { HidePet(); return; }
            PetSpeciesDef sp = data.Species;
            _petAttackCd = Mathf.Max(0f, _petAttackCd - dt);
            Vector2 pos = _pet.transform.position;
            int enemy = _grid.QueryNearest(pos, 8f, CombatLayers.Enemy);
            Vector2 epos = enemy >= 0 ? _grid.GetPosition(enemy) : pos;
            bool enemyOk = enemy >= 0 && (_grid.GetPayload(enemy) != BossPayload || _bossFightLive);
            var senses = new AllySenses(Vector2.Distance(pos, ppos), enemyOk, Vector2.Distance(pos, epos), Vector2.Distance(epos, ppos), _petAttackCd <= 0f);
            float hpFrac = data.MaxHp > 0 ? (float)_petHp / data.MaxHp : 1f;
            AllyStance stance = AllyStanceSource != null ? AllyStanceSource.GetStance(PetCompanion.AllyId, hpFrac) : PetCompanion.Stance(sp.Role, hpFrac);
            AllyAction act = AllyBrain.Choose(stance, senses);

            Vector2 goal = pos;
            switch (act)
            {
                case AllyAction.Follow: goal = ppos + new Vector2(0.9f, -0.3f); break;
                case AllyAction.Engage: goal = epos; break;
                case AllyAction.Retreat: goal = pos + (pos - epos); break;
                case AllyAction.Attack:
                    _petAttackCd = PetCompanion.AttackCooldown(sp.Role);
                    int payload = _grid.GetPayload(enemy);
                    int dmg = data.Damage;
                    if (payload == BossPayload) HitBoss(dmg, false, epos);
                    else if (payload >= 0 && payload < MaxEnemies && _agents[payload].gameObject.activeSelf)
                        HitEnemy(_agents[payload], dmg, false, epos - pos);
                    SynthAudioManager.Instance?.PlaySwing();
                    break;
            }

            Vector2 v = Vector2.zero;
            DungeonFloorContext floor = _dungeon.CurrentFloor;
            if ((goal - pos).sqrMagnitude > 0.04f)
            {
                _steering.Clear();
                _steering.AddInterest(goal - pos, 1f);
                _steering.AddWallDanger(floor.Layout, pos - (Vector2)floor.Origin, 0.7f, 0.2f);
                v = _steering.Resolve() * sp.MoveSpeed;
                if (act == AllyAction.Follow && senses.DistanceToPlayer > AllyBrain.CatchUpDistance) v *= 1.4f;
            }
            Vector2 delta = (v + _petKnock) * dt;
            _petKnock = Vector2.MoveTowards(_petKnock, Vector2.zero, dt * 30f);
            if (delta.sqrMagnitude > 1e-8f)
            {
                pos = DungeonGridCollision.Move(floor.Layout, pos - (Vector2)floor.Origin, delta, new Vector2(0.18f, 0.12f)) + (Vector2)floor.Origin;
                _pet.transform.position = pos;
                if (Mathf.Abs(v.x) > 0.05f) _petBody.flipX = v.x < 0f;
            }
            if (Vector2.Distance(pos, ppos) > PetCompanion.WarpDistance) { pos = ppos + new Vector2(0.8f, -0.2f); _pet.transform.position = pos; }
            _grid.Move(_petHandle, pos);

            if (_petFlash > 0f) { _petFlash -= dt; _petBody.color = HurtColor; }
            else _petBody.color = Color.white;
        }

        private void HurtPet(int rawDamage, Vector2 from)
        {
            if (_pet == null || !_pet.activeSelf) return;
            _petHp -= Mathf.Max(1, rawDamage - 1);
            _petFlash = 0.12f;
            Vector2 pos = _pet.transform.position;
            Vector2 away = pos - from;
            _petKnock = (away.sqrMagnitude > 1e-4f ? away.normalized : Vector2.down) * 5.5f;
            if (_petHp > 0) return;
            _petDownedThisRun = true;
            SpawnSpark(pos);
            HidePet();
            PetState data = PetData();
            string name = data != null && data.HasPet ? data.Species.DisplayName.ToUpperInvariant() : "YOUR PET";
            FeelManager.Instance?.PlayMilestoneMoment(name + " TROTS HOME TO THE PEN FOR A REST", FrontierPalette.HerbOlive);
        }

        private void BuildPet()
        {
            _pet = new GameObject("PetAlly");
            _pet.SetActive(false);
            _pet.transform.SetParent(PoolRoot(), false);
            var body = new GameObject("Body");
            body.transform.SetParent(_pet.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            _petBody = body.AddComponent<SpriteRenderer>();
            _petBody.sortingOrder = 18;
            if (Mat() != null) _petBody.sharedMaterial = Mat();
        }
    }
}
