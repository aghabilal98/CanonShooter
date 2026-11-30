using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    public enum BotPersonality : byte { Bold, Careful, Sniper, Driver }

    /// <summary>
    /// Runs every bot on the authority (GDD "Bots"): each one writes the same input command a player's controls
    /// write, so the rules never know who is a bot. Three layers at their own rates: plan (where to go), tactics
    /// (what it sees and hears, whom to fight) and hands (paths, steering and aim, every tick). Sight rays are
    /// shared out across ticks so 15 bots stay cheap.
    /// </summary>
    public sealed class BotDirector
    {
        private readonly MatchSim _sim;
        private readonly List<BotBrain> _brains = new List<BotBrain>();
        /// <summary>Recent shots, for bots to hear (position and time).</summary>
        internal readonly List<Vector4> shots = new List<Vector4>(32);
        /// <summary>Landing spots already picked, so bots spread out over the city.</summary>
        internal readonly List<Vector3> landings = new List<Vector3>(32);
        internal int sightBudget;

        public BotDirector(MatchSim sim) => _sim = sim;

        public void Add(Fighter f, BotPersonality personality) => _brains.Add(new BotBrain(_sim, this, f, personality));

        /// <summary>Writes every living bot's input for the coming tick. Call before <see cref="MatchSim.Step"/>.</summary>
        public void Think()
        {
            sightBudget = 28;
            float now = _sim.Time;
            for (int i = shots.Count - 1; i >= 0; i--)
                if (now - shots[i].w > 2f) shots.RemoveAt(i);
            for (int i = 0; i < _brains.Count; i++) _brains[i].Think();
        }

        /// <summary>Feeds the last tick's events in (shots to hear).</summary>
        public void Observe(List<SimEvent> events)
        {
            for (int i = 0; i < events.Count; i++)
                if (events[i].kind == SimEventKind.Shot || events[i].kind == SimEventKind.Explosion)
                {
                    Vector3 p = events[i].pos;
                    if (shots.Count < 48) shots.Add(new Vector4(p.x, p.y, p.z, _sim.Time));
                }
        }

        public static BotSkill PickSkill(ref MatchRandom rng, CannonSettings cfg, bool newPlayer)
        {
            // A new player's first matches are mostly Rookies, so an early win is likely (GDD)
            if (newPlayer) return rng.Chance(0.8f) ? BotSkill.Rookie : BotSkill.Regular;
            float total = 0f;
            foreach (BotSkillStats s in cfg.botSkills) total += Mathf.Max(0f, s.share);
            float r = rng.Value * total;
            foreach (BotSkillStats s in cfg.botSkills)
            {
                r -= Mathf.Max(0f, s.share);
                if (r <= 0f) return s.skill;
            }
            return BotSkill.Regular;
        }
    }

    internal sealed class BotBrain
    {
        private readonly MatchSim _sim;
        private readonly BotDirector _dir;
        private readonly Fighter _f;
        private readonly BotPersonality _personality;
        private MatchRandom _rng;

        private float _nextPlan, _nextTactics;
        private Vector3 _goal;
        private bool _hasGoal;
        private uint _goalPickup;
        private readonly List<Vector3> _path = new List<Vector3>(32);
        private int _pathIndex;
        private float _repathAt;

        private Fighter _target;
        private bool _targetVisible;
        private float _reactionReady;
        private Vector3 _lastSeen;
        private float _lastSeenTime = -99f;
        private float _aimError, _aimErrorUntil, _burstStart;
        private float _strafeSign = 1f, _strafeUntil;
        private float _nextThrow;

        private Vector3 _cannonAim;
        private float _cannonFireAt = -1f;
        private Vector3 _deckGoal;
        private float _deckGoalUntil;

        private Vector3 _stuckFrom;
        private float _stuckCheck;
        private int _stuckCount;

        public BotBrain(MatchSim sim, BotDirector dir, Fighter f, BotPersonality personality)
        {
            _sim = sim;
            _dir = dir;
            _f = f;
            _personality = personality;
            _rng = new MatchRandom(sim.seed * 31UL + (ulong)f.index * 7919UL + 17UL);
            _nextTactics = f.index * 0.037f;
        }

        private CannonSettings Cfg => _sim.cfg;

        public void Think()
        {
            FighterInput input = _f.input;
            input.buttons = InputButtons.None;
            input.viewTick = (ushort)_sim.Tick;
            input.seq++;
            switch (_f.mode)
            {
                case FighterMode.Deck: Deck(ref input); break;
                case FighterMode.Cannon: Cannon(ref input); break;
                case FighterMode.Flying: input.SetMove(Vector2.zero); break;
                case FighterMode.Ground: Ground(ref input); break;
                default: input.SetMove(Vector2.zero); break;
            }
            _f.input = input;
        }

        // ------------------------------------------------------------------ deck and cannon

        private void Deck(ref FighterInput input)
        {
            float now = _sim.Time;
            MapLayout map = _sim.map;
            if (now > _deckGoalUntil)
            {
                _deckGoal = new Vector3(_rng.Range(map.pierMin.x + 3f, map.pierMax.x - 3f), 0f, _rng.Range(map.pierMin.y + 3f, map.pierMax.y - 6f));
                _deckGoalUntil = now + _rng.Range(1.5f, 4f);
            }
            Vector3 to = _deckGoal - _f.Position;
            to.y = 0f;
            Vector2 move = to.magnitude > 1f ? new Vector2(to.x, to.z).normalized * 0.5f : Vector2.zero;
            input.SetMove(move);
            if (move.sqrMagnitude > 0f) input.SetYaw(FighterInput.DirectionToYaw(to));
            // The odd friendly shove
            foreach (Fighter o in _sim.Fighters)
            {
                if (o == _f || o.mode != FighterMode.Deck) continue;
                Vector3 d = o.Position - _f.Position;
                if (d.sqrMagnitude < 2f && _rng.Chance(0.02f))
                {
                    input.SetYaw(FighterInput.DirectionToYaw(d));
                    input.buttons |= InputButtons.Fire;
                    break;
                }
            }
        }

        private void Cannon(ref FighterInput input)
        {
            if (_cannonFireAt < 0f)
            {
                _cannonAim = PickLanding();
                _dir.landings.Add(_cannonAim);
                _cannonFireAt = _sim.Time + _rng.Range(1.2f, Cfg.launchWindowSeconds - 1f);
            }
            input.SetTarget(_cannonAim);
            if (_sim.Time >= _cannonFireAt) input.buttons |= InputButtons.Fire;
        }

        /// <summary>A landing spot by loot value, crowding and personality (bold bots go where the crowd goes).</summary>
        private Vector3 PickLanding()
        {
            List<LootSpot> spots = _sim.map.lootSpots;
            Vector3 best = Vector3.zero;
            float bestScore = float.MinValue;
            for (int k = 0; k < 8; k++)
            {
                LootSpot s = spots[_rng.Range(0, spots.Count)];
                float crowd = 0f;
                foreach (Vector3 l in _dir.landings)
                {
                    float d = Vector3.Distance(l, s.position);
                    if (d < 40f) crowd += 1f - d / 40f;
                }
                float score = s.tier * (_personality == BotPersonality.Careful ? 0.3f : 1.2f) + _rng.Range(0f, 1f);
                score += _personality == BotPersonality.Bold ? crowd * 0.6f : -crowd * 1.2f;
                if (_personality == BotPersonality.Careful) score += new Vector2(s.position.x, s.position.z).magnitude / MapLayout.Half;
                if (score > bestScore) { bestScore = score; best = s.position; }
            }
            return best + new Vector3(_rng.Range(-3f, 3f), 0f, _rng.Range(-3f, 3f));
        }

        // ------------------------------------------------------------------ on the ground

        private void Ground(ref FighterInput input)
        {
            float now = _sim.Time;
            input.slot = (byte)BestSlot();
            if (now >= _nextTactics)
            {
                _nextTactics = now + _rng.Range(0.2f, 0.45f);
                Tactics();
            }
            if (now >= _nextPlan)
            {
                _nextPlan = now + _rng.Range(1f, 2f);
                Plan();
            }

            Vector2 move = Vector2.zero;
            float yaw = _f.yaw;
            GunStats gun = Cfg.Gun(_f.guns[input.slot].kind);
            bool armed = gun != null && (_f.guns[input.slot].mag > 0 || _f.ammo[(int)gun.ammo] > 0);
            float hp = _f.health + _f.armour * 0.5f;

            if (_target != null && _target.Alive && _targetVisible && (armed || Vector3.Distance(_target.Position, _f.Position) < 12f))
            {
                Vector3 to = _target.Position - _f.Position;
                to.y = 0f;
                float dist = to.magnitude;
                Vector3 dirTo = dist > 0.01f ? to / dist : Vector3.forward;
                bool flee = hp < 35f && _personality != BotPersonality.Bold && dist > 6f;
                float want = armed ? Mathf.Clamp(gun.range * (_personality == BotPersonality.Sniper ? 0.9f : 0.6f), 3f, 30f) : 0.8f;

                Vector3 side = new Vector3(dirTo.z, 0f, -dirTo.x) * _strafeSign;
                if (now > _strafeUntil)
                {
                    _strafeSign = _rng.Chance(0.5f) ? 1f : -1f;
                    _strafeUntil = now + _rng.Range(0.5f, 1.6f);
                }
                Vector3 m = flee ? -dirTo + side * 0.4f : (dist > want + 2f ? dirTo : dist < want - 2f ? -dirTo * 0.7f : Vector3.zero) + side * 0.7f;
                if (_f.skill == BotSkill.Rookie) m *= 0.6f;
                move = new Vector2(m.x, m.z);
                if (move.sqrMagnitude > 1f) move.Normalize();

                // Aim like a person: reaction delay, then an error that tightens over a burst (GDD)
                if (now > _aimErrorUntil)
                {
                    float burst = Mathf.Clamp01((now - _burstStart) / 1.2f);
                    float sigma = Cfg.Skill(_f.skill).aimError * Mathf.Lerp(1.6f, 1f, burst);
                    _aimError = Gaussian() * sigma;
                    _aimErrorUntil = now + 0.25f;
                }
                yaw = FighterInput.DirectionToYaw(to) + _aimError;
                bool inRange = armed ? dist <= Mathf.Min(gun.range, gun.autoAimRange * 1.2f) : dist <= Cfg.punchRange + 0.8f;
                if (now >= _reactionReady && inRange && !flee) input.buttons |= InputButtons.Fire;
                else _burstStart = now;
                if (_f.skill >= BotSkill.Veteran && armed && dist > 8f && _rng.Chance(0.004f)) input.buttons |= InputButtons.Crouch;
                // Now and then a grenade at someone in grenade range (they flush fighters out of cover)
                if (_throwAtVisible && _f.grenades > 0 && dist > 7f && dist < Cfg.throwRange * 0.85f)
                {
                    _throwAtVisible = false;
                    input.SetTarget(_target.Position);
                    input.buttons |= InputButtons.Throw;
                    input.buttons &= ~InputButtons.Fire;
                    _nextThrow = now + _rng.Range(5f, 10f);
                }
            }
            else
            {
                _burstStart = now;
                // Behind cover: a grenade at where they were last seen (Regular and up, GDD)
                if (_target != null && _target.Alive && !_targetVisible && _f.grenades > 0 && now >= _nextThrow &&
                    now - _lastSeenTime < 3f && Cfg.Skill(_f.skill).throws)
                {
                    float d = Vector3.Distance(_lastSeen, _f.Position);
                    if (d > 6f && d < Cfg.throwRange)
                    {
                        input.SetTarget(_lastSeen);
                        input.buttons |= InputButtons.Throw;
                        _nextThrow = now + _rng.Range(4f, 8f);
                    }
                }
                move = FollowPath(out bool far);
                if (move.sqrMagnitude > 0.01f) yaw = FighterInput.DirectionToYaw(new Vector3(move.x, 0f, move.y));
                if (far && _target == null && _f.skill != BotSkill.Rookie) input.buttons |= InputButtons.Sprint;
                // Heal when nobody is in sight
                if (_f.health < 70f && (_f.bandages > 0 || _f.medkits > 0) && !_f.Healing && _target == null)
                {
                    input.buttons |= InputButtons.Heal;
                    input.buttons &= ~InputButtons.Sprint;
                    move *= 0.5f;
                }
                if (gun != null && _f.guns[input.slot].mag == 0 && _f.ammo[(int)gun.ammo] > 0) input.buttons |= InputButtons.Reload;
            }

            // Next to the gun it came for with no free slot: swap
            if (_goalPickup != 0 && _sim.Pickups.TryGetValue(_goalPickup, out Pickup gp) && Items.IsGun(gp.type) &&
                Vector3.Distance(gp.position, _f.Position) < Cfg.pickupRange)
                input.buttons |= InputButtons.Use;

            Unstick(ref input, move);
            input.SetMove(move);
            input.SetYaw(yaw);
        }

        private int BestSlot()
        {
            int best = _f.activeSlot;
            float bestScore = -1f;
            for (int i = 0; i < Fighter.Slots; i++)
            {
                GunStats g = Cfg.Gun(_f.guns[i].kind);
                if (g == null) continue;
                bool loaded = _f.guns[i].mag > 0 || _f.ammo[(int)g.ammo] > 0;
                if (!loaded) continue;
                float dps = g.damage * g.pellets * g.shotsPerSecond;
                // Close up a shotgun shines, far away a rifle
                float dist = _target != null ? Vector3.Distance(_target.Position, _f.Position) : 20f;
                float score = dps * (dist <= g.range ? 1f : g.range / dist);
                if (score > bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        private void Tactics()
        {
            float now = _sim.Time;
            Vector3 eye = _f.Position + Vector3.up * 1.5f;
            Fighter best = null;
            float bestD = Cfg.botSightRange;
            int checks = 0;
            // Nearest few first; each check is one sight ray, from a shared budget
            foreach (Fighter o in _sim.Fighters)
            {
                if (o == _f || !o.Damageable) continue;
                float d = Vector3.Distance(o.Position, _f.Position);
                if (d > bestD) continue;
                if (o == _target && _targetVisible && d < bestD * 0.9f) { best = o; bestD = d; continue; }
                if (_dir.sightBudget <= 0 || checks >= 3) continue;
                _dir.sightBudget--;
                checks++;
                if (!_sim.map.collision.LineClear(eye, o.Position + Vector3.up * 1.3f, SolidFlags.Sight)) continue;
                best = o;
                bestD = d;
            }
            if (best != null)
            {
                if (best != _target) _reactionReady = now + Cfg.Skill(_f.skill).reaction * _rng.Range(0.8f, 1.3f);
                _target = best;
                _targetVisible = true;
                _lastSeen = best.Position;
                _lastSeenTime = now;
                _throwAtVisible = _f.grenades > 0 && now >= _nextThrow && Cfg.Skill(_f.skill).throws && _rng.Chance(0.12f);
                return;
            }
            _targetVisible = false;
            if (_target != null && (!_target.Alive || now - _lastSeenTime > 6f)) _target = null;

            // Shots nearby: go and look (bots join fights they hear, GDD)
            if (_target == null && !_hasGoalFromShot && _dir.shots.Count > 0 && _rng.Chance(0.35f))
            {
                Vector4 s = _dir.shots[_rng.Range(0, _dir.shots.Count)];
                Vector3 sp = new Vector3(s.x, s.y, s.z);
                float d = Vector3.Distance(sp, _f.Position);
                if (d > 8f && d < Cfg.botHearing && (_personality != BotPersonality.Careful || d < 30f))
                {
                    SetGoal(sp, 0);
                    _hasGoalFromShot = true;
                    _nextPlan = now + 4f;
                }
            }
        }

        private bool _hasGoalFromShot;
        private bool _throwAtVisible;

        private void Plan()
        {
            _hasGoalFromShot = false;
            Vector3 me = _f.Position;
            ZoneState z = _sim.ZoneNow;

            // The zone first when it matters: outside the current circle, or outside the next one and it closes soon
            if (z.shown)
            {
                Vector2 p = new Vector2(me.x, me.z);
                bool outsideNow = (p - z.center).magnitude > z.radius - 4f;
                float soon = _personality == BotPersonality.Careful ? 45f : 20f;
                bool outsideNext = (p - z.nextCenter).magnitude > z.nextRadius - 4f;
                if (outsideNow || (outsideNext && (z.closing || z.secondsLeft < soon)))
                {
                    Vector2 c = z.nextCenter;
                    Vector2 dir = p - c;
                    Vector2 g = c + (dir.sqrMagnitude > 1f ? dir.normalized : Vector2.zero) * z.nextRadius * _rng.Range(0.2f, 0.6f);
                    SetGoal(new Vector3(g.x, 0f, g.y), 0);
                    return;
                }
            }

            // What it lacks: a gun, ammo for its guns, armour, heals, grenades
            bool hasGun = false;
            for (int i = 0; i < Fighter.Slots; i++)
            {
                GunStats g = Cfg.Gun(_f.guns[i].kind);
                if (g != null && (_f.guns[i].mag > 0 || _f.ammo[(int)g.ammo] > 0)) hasGun = true;
            }
            uint bestId = 0;
            float bestScore = 0f;
            Vector3 bestPos = Vector3.zero;
            foreach (KeyValuePair<uint, Pickup> kv in _sim.Pickups)
            {
                Pickup k = kv.Value;
                float d = Vector3.Distance(k.position, me);
                if (d > 55f) continue;
                float want = Want(k, hasGun);
                if (want <= 0f) continue;
                float score = want / (4f + d);
                if (score > bestScore) { bestScore = score; bestId = kv.Key; bestPos = k.position; }
            }
            if (bestId != 0)
            {
                SetGoal(bestPos, bestId);
                return;
            }

            // Nothing to fetch: roam to a loot spot or a place, inside the circle
            if (!_hasGoal || Vector3.Distance(_goal, me) < 4f || _rng.Chance(0.2f))
            {
                for (int k = 0; k < 6; k++)
                {
                    LootSpot s = _sim.map.lootSpots[_rng.Range(0, _sim.map.lootSpots.Count)];
                    if (Vector3.Distance(s.position, me) > 90f) continue;
                    if (z.shown && (new Vector2(s.position.x, s.position.z) - z.nextCenter).magnitude > z.nextRadius) continue;
                    SetGoal(s.position, 0);
                    return;
                }
                Vector2 c = z.shown ? z.nextCenter : new Vector2(me.x, me.z);
                float r = z.shown ? Mathf.Min(z.nextRadius, 60f) : 40f;
                Vector2 g = MapLayout.ClampToLand(c + Random2() * r);
                SetGoal(new Vector3(g.x, 0f, g.y), 0);
            }
        }

        private float Want(Pickup k, bool hasGun)
        {
            if (Items.IsGun(k.type))
            {
                GunKind g = Items.Gun(k.type);
                for (int i = 0; i < Fighter.Slots; i++)
                    if (_f.guns[i].kind == g) return 0f;
                if (_f.FreeSlot() >= 0) return hasGun ? 3f : 12f;
                GunStats now = Cfg.Gun(_f.ActiveGun), next = Cfg.Gun(g);
                return now != null && next != null && next.rarity > now.rarity ? 2f : 0f;
            }
            switch (k.type)
            {
                case ItemType.AmmoLight:
                case ItemType.AmmoHeavy:
                case ItemType.AmmoShells:
                    for (int i = 0; i < Fighter.Slots; i++)
                    {
                        GunStats g = Cfg.Gun(_f.guns[i].kind);
                        if (g != null && Items.AmmoItem(g.ammo) == k.type) return _f.ammo[(int)g.ammo] < g.magazine * 2 ? 3f : 0.5f;
                    }
                    return 0f;
                case ItemType.VestLight: return _f.armour < Cfg.lightVest ? 3f : 0f;
                case ItemType.VestMedium: return _f.armour < Cfg.mediumVest ? 4f : 0f;
                case ItemType.Bandage: return _f.bandages < 4 ? 1.5f : 0f;
                case ItemType.Medkit: return _f.medkits < 2 ? 2.5f : 0f;
                case ItemType.Grenade: return !Cfg.Skill(_f.skill).throws || _f.grenades >= Cfg.maxGrenades ? 0f : _f.grenades == 0 ? 3f : 1.2f;
                default: return 0f;
            }
        }

        private void SetGoal(Vector3 goal, uint pickup)
        {
            bool changed = !_hasGoal || (goal - _goal).sqrMagnitude > 4f;
            _goal = goal;
            _goalPickup = pickup;
            _hasGoal = true;
            if (changed) _repathAt = 0f;
        }

        /// <summary>Walks the path to the goal; finds a new path when the goal changes or every few seconds.</summary>
        private Vector2 FollowPath(out bool far)
        {
            far = false;
            if (!_hasGoal) return Vector2.zero;
            Vector3 me = _f.Position;
            float now = _sim.Time;
            if (now >= _repathAt)
            {
                _repathAt = now + _rng.Range(2.5f, 4f);
                _pathIndex = 0;
                if (!_sim.map.nav.FindPath(me, _goal, _path)) { _path.Clear(); _path.Add(_goal); }
            }
            while (_pathIndex < _path.Count - 1 && Flat(_path[_pathIndex] - me).magnitude < 1.4f) _pathIndex++;
            if (_path.Count == 0) return Vector2.zero;
            Vector3 to = Flat(_path[_pathIndex] - me);
            float left = Flat(_goal - me).magnitude;
            far = left > 25f;
            if (_pathIndex == _path.Count - 1 && to.magnitude < 0.6f)
            {
                if (_goalPickup == 0) _hasGoal = false;
                return Vector2.zero;
            }
            Vector2 m = new Vector2(to.x, to.z).normalized;
            return left < 2f ? m * 0.5f : m;
        }

        /// <summary>Not getting anywhere for a second: jump; for three: a new path; for longer: a new goal.</summary>
        private void Unstick(ref FighterInput input, Vector2 move)
        {
            float now = _sim.Time;
            if (now < _stuckCheck) return;
            _stuckCheck = now + 1f;
            float moved = Flat(_f.Position - _stuckFrom).magnitude;
            _stuckFrom = _f.Position;
            if (move.sqrMagnitude < 0.2f || moved > 0.6f)
            {
                _stuckCount = 0;
                return;
            }
            _stuckCount++;
            input.buttons |= InputButtons.Jump;
            if (_stuckCount == 3) _repathAt = 0f;
            if (_stuckCount >= 5)
            {
                _hasGoal = false;
                _goalPickup = 0;
                _nextPlan = 0f;
                _stuckCount = 0;
            }
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private Vector2 Random2()
        {
            float a = _rng.Range(0f, Mathf.PI * 2f), d = Mathf.Sqrt(_rng.Value);
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
        }

        /// <summary>A normal-ish number (sum of uniforms), mean 0, deviation about 1.</summary>
        private float Gaussian() => (_rng.Value + _rng.Value + _rng.Value + _rng.Value - 2f) * 1.732f;
    }

    /// <summary>Player-style names for bots (GDD: bots carry player-style names and appear as players).</summary>
    public static class BotNames
    {
        private static readonly string[] First =
        {
            "Shadow", "Pixel", "Turbo", "Ninja", "Mango", "Rocket", "Lucky", "Captain", "Big", "Lil", "Crazy", "Silent",
            "Frosty", "Noob", "Pro", "Epic", "Chill", "Spicy", "Mighty", "Sneaky", "Happy", "Cosmic", "Salty", "Fluffy",
            "Dark", "Golden", "Super", "Mega", "Tiny", "Wild"
        };

        private static readonly string[] Second =
        {
            "Wolf", "Cat", "Gamer", "Slayer", "Potato", "Panda", "King", "Boss", "Hunter", "Duck", "Taco", "Fox", "Bean",
            "Storm", "Byte", "Muffin", "Tiger", "Pickle", "Nacho", "Ghost", "Dragon", "Waffle", "Bandit", "Sniper",
            "Hamster", "Burrito", "Llama", "Knight", "Cookie", "Shark"
        };

        public static string Make(ref MatchRandom rng)
        {
            string a = First[rng.Range(0, First.Length)], b = Second[rng.Range(0, Second.Length)];
            switch (rng.Range(0, 7))
            {
                case 0: return a + b;
                case 1: return a + b + rng.Range(1, 100);
                case 2: return a + "_" + b;
                case 3: return b + rng.Range(2000, 2016);
                case 4: return (a + b).ToLowerInvariant();
                case 5: return "xX" + b + "Xx";
                default: return a + b + rng.Range(100, 1000);
            }
        }
    }
}
