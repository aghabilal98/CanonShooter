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
        /// <summary>Where and when each fighter (by index) last fired or set off a blast, for bots to hear.</summary>
        internal Vector3[] heardAt = new Vector3[0];
        internal float[] heardTime = new float[0];
        /// <summary>Landing spots already picked, so bots spread out over the city.</summary>
        internal readonly List<Vector3> landings = new List<Vector3>(32);
        internal int sightBudget;
        private float _nextSeek;

        public BotDirector(MatchSim sim) => _sim = sim;

        public void Add(Fighter f, BotPersonality personality) => _brains.Add(new BotBrain(_sim, this, f, personality));

        /// <summary>Writes every living bot's input for the coming tick. Call before <see cref="MatchSim.Step"/>.</summary>
        public void Think()
        {
            sightBudget = 28;
            if (_sim.Time >= _nextSeek)
            {
                _nextSeek = _sim.Time + 1f;
                SendSeekers();
            }
            ShareTurns();
            for (int i = 0; i < _brains.Count; i++) _brains[i].Think();
        }

        private readonly List<BotBrain> _queue = new List<BotBrain>(8);

        /// <summary>
        /// At most <see cref="CannonSettings.botShootersPerPlayer"/> bots fire at one player at a time (owner,
        /// 2026-12-02: enemies still too strong): of the bots that would fire at a player, those that had a turn last
        /// tick keep it, then the nearest; the rest hang back. Fights between bots are not limited.
        /// </summary>
        private void ShareTurns()
        {
            int cap = _sim.cfg.botShootersPerPlayer;
            for (int i = 0; i < _brains.Count; i++)
            {
                BotBrain b = _brains[i];
                b.hadTurn = b.wantShoot != null && b.wantShoot == b.turnOn;
                b.turn = cap <= 0 || b.wantShoot == null || b.wantShoot.isBot;
            }
            if (cap <= 0) return;
            foreach (Fighter p in _sim.Fighters)
            {
                if (p.isBot) continue;
                _queue.Clear();
                for (int i = 0; i < _brains.Count; i++)
                    if (_brains[i].wantShoot == p) _queue.Add(_brains[i]);
                for (int k = 0; k < cap && _queue.Count > 0; k++)
                {
                    // Keepers first, then the nearest (the list is in bot order, so ties go the same way every time)
                    int best = 0;
                    float bestScore = float.MaxValue;
                    for (int i = 0; i < _queue.Count; i++)
                    {
                        float score = Vector3.Distance(_queue[i].Body.Position, p.Position) + (_queue[i].hadTurn ? 0f : 1000f);
                        if (score < bestScore) { bestScore = score; best = i; }
                    }
                    _queue[best].turn = true;
                    _queue.RemoveAt(best);
                }
            }
            for (int i = 0; i < _brains.Count; i++) _brains[i].turnOn = _brains[i].turn ? _brains[i].wantShoot : null;
        }

        /// <summary>
        /// Bots come to the players (owner, 2026-12-02: the city felt empty): from <see cref="CannonSettings.botSeekAfter"/>
        /// on, the <see cref="CannonSettings.botSeekers"/> bots nearest each player on the ground (armed, fit, not in a
        /// fight with a bot in sight, within <see cref="CannonSettings.botSeekRange"/>) walk to them. Picked again every
        /// second, so the nearest ones go; a player who has just landed is left alone for the landing grace.
        /// </summary>
        private void SendSeekers()
        {
            CannonSettings cfg = _sim.cfg;
            for (int i = 0; i < _brains.Count; i++) _brains[i].seek = null;
            if (cfg.botSeekers <= 0 || _sim.Phase != MatchPhase.Play || _sim.SinceLaunch < cfg.botSeekAfter) return;
            foreach (Fighter p in _sim.Fighters)
            {
                if (p.isBot || !p.Damageable || _sim.Time - p.landedAt < cfg.botLandingGrace) continue;
                for (int k = 0; k < cfg.botSeekers; k++)
                {
                    BotBrain best = null;
                    float bestD = cfg.botSeekRange;
                    for (int i = 0; i < _brains.Count; i++)
                    {
                        BotBrain b = _brains[i];
                        if (b.seek != null || !b.CanSeek) continue;
                        float d = Vector3.Distance(b.Body.Position, p.Position);
                        if (d < bestD) { bestD = d; best = b; }
                    }
                    if (best == null) break;
                    best.seek = p;
                }
            }
        }

        /// <summary>Feeds the last tick's events in (shots and blasts to hear, by who made them).</summary>
        public void Observe(List<SimEvent> events)
        {
            int n = _sim.Fighters.Count;
            if (heardTime.Length != n)
            {
                heardAt = new Vector3[n];
                heardTime = new float[n];
                for (int i = 0; i < n; i++) heardTime[i] = -99f;
            }
            for (int i = 0; i < events.Count; i++)
            {
                SimEvent e = events[i];
                if (e.kind != SimEventKind.Shot && e.kind != SimEventKind.Explosion) continue;
                int who = (int)e.a.Value - 1;
                if (who < 0 || who >= n) continue;
                heardAt[who] = e.pos;
                heardTime[who] = _sim.Time;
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
        /// <summary>The roof ladder the way to the goal goes up (-1: none), and whether to press Use at its foot this tick.</summary>
        private int _ladder = -1;
        private bool _useLadder;
        /// <summary>The ladder is for going down from the roof this bot stands on (session 17), not up.</summary>
        private bool _ladderDown;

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
        private float _boardAt;
        /// <summary>Fixed cannon directions (session 18): the landing chosen on the deck, which picked the cannon.</summary>
        private Vector3 _landing;
        private bool _hasLanding;

        private Vector3 _stuckFrom;
        private float _stuckCheck;
        private int _stuckCount;
        private FighterMode _lastMode;
        /// <summary>Knockouts already seen (a new one may start a dance), and when that dance starts (0: none due).</summary>
        private int _knockoutsSeen;
        private float _danceAt;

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

        internal Fighter Body => _f;

        /// <summary>The player this bot was sent to (<see cref="BotDirector"/>, every second), or null.</summary>
        internal Fighter seek;

        /// <summary>Free to go to a player: on the ground with a loaded gun, fit, and not fighting a bot it can see.</summary>
        internal bool CanSeek => _f.mode == FighterMode.Ground && _f.health > Cfg.maxHealth * 0.4f && HasGun() &&
                                 !(_targetVisible && _target != null && _target.isBot && _target.Alive);

        /// <summary>Whom it would have fired at last tick (fair sight allowing), for <see cref="BotDirector"/>'s turns.</summary>
        internal Fighter wantShoot;
        /// <summary>Whether it may fire at <see cref="wantShoot"/> this tick (botShootersPerPlayer); set by the director.</summary>
        internal bool turn = true;
        /// <summary>The player it had its turn on, and whether it still holds that turn (keepers go first).</summary>
        internal Fighter turnOn;
        internal bool hadTurn;

        public void Think()
        {
            if (_f.mode != FighterMode.Ground) wantShoot = null;
            FighterInput input = _f.input;
            input.buttons = InputButtons.None;
            input.viewTick = (ushort)_sim.Tick;
            input.seq++;
            // Brawl: back in the cannon (or on the deck) after a knockout, so a fresh landing and a fresh plan
            if ((_f.mode == FighterMode.Cannon || _f.mode == FighterMode.Deck) && _lastMode == FighterMode.Out)
            {
                _cannonFireAt = -1f;
                _boardAt = 0f;
                _hasLanding = false;
                _target = null;
                _hunt = null;
                _hasGoal = false;
                _goalPickup = 0;
                _path.Clear();
                _nextPlan = 0f;
            }
            _lastMode = _f.mode;
            if (_sim.IsDummy(_f))
            {
                Dummy(ref input);
                _f.input = input;
                return;
            }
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

        /// <summary>
        /// The training's practice enemy (<see cref="MatchSim.Dummy"/>): faces the nearest player and strafes a little
        /// either side of where it stands (<see cref="CannonSettings.tutorialEnemyStrafe"/>), walking back there when a
        /// hit shoves it off. It never fires or throws; the rules ignore both for it anyway.
        /// </summary>
        private void Dummy(ref FighterInput input)
        {
            input.SetMove(Vector2.zero);
            if (_f.mode != FighterMode.Ground) return;
            Vector3 me = _f.motion.position;
            Fighter player = null;
            float best = float.MaxValue;
            foreach (Fighter o in _sim.Fighters)
            {
                if (o.isBot || o.mode != FighterMode.Ground) continue;
                float d = (o.motion.position - me).sqrMagnitude;
                if (d < best) { best = d; player = o; }
            }
            Vector3 look = player != null ? player.motion.position - me : -_sim.DummyHome;
            look.y = 0f;
            if (look.sqrMagnitude < 0.01f) look = Vector3.back;
            input.SetYaw(FighterInput.DirectionToYaw(look));

            float now = _sim.Time, range = Mathf.Max(0f, Cfg.tutorialEnemyStrafe);
            Vector3 side = new Vector3(look.z, 0f, -look.x).normalized;
            Vector3 to = _sim.DummyHome + side * (_strafeSign * range) - me;
            to.y = 0f;
            // At the end of a strafe, or after a while: the other way
            if (to.magnitude < 0.4f || now >= _strafeUntil)
            {
                _strafeSign = -_strafeSign;
                _strafeUntil = now + _rng.Range(1.5f, 3f);
            }
            if (to.magnitude > 0.2f) input.SetMove(new Vector2(to.x, to.z).normalized * Cfg.tutorialEnemyPace);
        }

        // ------------------------------------------------------------------ deck and cannon

        private void Deck(ref FighterInput input)
        {
            float now = _sim.Time;
            MapLayout map = _sim.map;
            // A moment on the deck, then off to a free cannon (the one kept for it if nobody took it) and in
            // Back on the deck mid-match (a respawn): no lingering
            if (_boardAt <= 0f) _boardAt = now + (_sim.Phase == MatchPhase.Lobby ? _rng.Range(1f, 5f) : _rng.Range(0.3f, 1.5f));
            if (now >= _boardAt)
            {
                ulong taken = _sim.TakenCannons();
                int k = (taken & (1UL << _f.cannon)) == 0 ? _f.cannon : MatchSim.CannonInReach(map, _f.Position, float.MaxValue, taken);
                // Every cannon firing its own way: choose the landing first, then the free cannon whose line passes nearest it
                if (Cfg.cannonFixedDirections)
                {
                    if (!_hasLanding)
                    {
                        _landing = PickLanding();
                        _hasLanding = true;
                    }
                    int best = LaneCannon(_landing, taken);
                    if (best >= 0) k = best;
                }
                if (k >= 0)
                {
                    // Up to the breech from behind, then a press of Use (every other tick, so each is a fresh press)
                    Vector3 spot = map.cannons[k] + new Vector3(0f, 0f, -1.9f);
                    Vector3 go = Flat(spot - _f.Position);
                    if (go.magnitude > 0.35f)
                    {
                        input.SetMove(new Vector2(go.x, go.z).normalized * (go.magnitude > 3f ? 1f : 0.6f));
                        input.SetYaw(FighterInput.DirectionToYaw(go));
                    }
                    else input.SetMove(Vector2.zero);
                    if (Flat(map.cannons[k] - _f.Position).magnitude < Cfg.boardRange && (_sim.Tick & 1) == 0) input.buttons |= InputButtons.Use;
                    return;
                }
            }
            // While it waits, now and then a dance (session 14): it stands still for it
            if (_f.emote != 0)
            {
                input.SetMove(Vector2.zero);
                return;
            }
            if (Cfg.botEmoteChance > 0f && _boardAt - now > 2f && _rng.Chance(0.004f))
            {
                input.SetEmote(_rng.Range(1, 3));
                input.SetMove(Vector2.zero);
                return;
            }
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
            // Climbed in on the deck: the cannons fire from the launch window on, so the timing starts there
            if (_sim.Phase == MatchPhase.Lobby)
            {
                input.SetTarget(_f.Position + Vector3.forward * 100f);
                return;
            }
            if (_cannonFireAt < 0f)
            {
                _cannonAim = _hasLanding ? MatchSim.CannonLane(_sim.map, _f.cannon, _landing, Cfg) : MatchSim.CannonLane(_sim.map, _f.cannon, PickLanding(), Cfg);
                _hasLanding = false;
                _dir.landings.Add(_cannonAim);
                float window = _f.cannonUntil > 0f ? Cfg.respawnAimSeconds - 0.4f : Cfg.launchWindowSeconds - 1f;
                _cannonFireAt = _sim.Time + _rng.Range(Mathf.Min(1.2f, window * 0.3f), Mathf.Max(0.6f, window));
            }
            input.SetTarget(_cannonAim);
            if (_sim.Time >= _cannonFireAt) input.buttons |= InputButtons.Fire;
        }

        /// <summary>The free cannon whose line of fire passes nearest <paramref name="landing"/> (-1: none free).</summary>
        private int LaneCannon(Vector3 landing, ulong taken)
        {
            MapLayout map = _sim.map;
            int best = -1;
            float bestD = float.MaxValue;
            for (int k = 0; k < map.cannons.Length && k < 64; k++)
            {
                if ((taken & (1UL << k)) != 0) continue;
                float d = Flat(MatchSim.CannonLane(map, k, landing, Cfg) - landing).magnitude;
                if (d < bestD) { bestD = d; best = k; }
            }
            return best;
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

            // A knockout of its own with nobody else in sight: now and then a dance on the spot (session 14), which
            // ends as soon as someone shows up (it moves or shoots)
            bool clear = !(_targetVisible && _target != null && _target.Alive);
            if (_f.knockouts > _knockoutsSeen)
            {
                _knockoutsSeen = _f.knockouts;
                if (_rng.Chance(Cfg.botEmoteChance)) _danceAt = now + _rng.Range(0.5f, 1.2f);
            }
            if (_danceAt > 0f && now >= _danceAt)
            {
                _danceAt = 0f;
                if (clear) input.SetEmote(_rng.Range(1, 3));
            }
            if (clear && (_f.emote != 0 || input.Emote != 0))
            {
                wantShoot = null;
                input.SetMove(Vector2.zero);
                input.SetYaw(_f.yaw);
                return;
            }

            Vector2 move = Vector2.zero;
            float yaw = _f.yaw;
            GunStats gun = Cfg.Gun(_f.guns[input.slot].kind);
            bool armed = gun != null && (_f.guns[input.slot].mag > 0 || _f.ammo[(int)gun.ammo] > 0);
            float hp = _f.health + _f.armour * 0.5f;

            // Up a roof ladder: it keeps climbing (no shooting on a ladder: the rules keep the gun away until the roof)
            bool onLadder = _f.motion.Has(MotionFlags.Ladder | MotionFlags.Climbing | MotionFlags.LadderTop);
            bool fighting = !onLadder && _target != null && _target.Alive && _targetVisible && (armed || Vector3.Distance(_target.Position, _f.Position) < 12f);
            // Fair sight: a player is shot at only from inside their screen; off it, the bot closes in first, and once
            // on screen it waits a moment before the first shot, so the player sees who is coming. A player who has
            // just landed is left alone for a moment
            bool canShoot = fighting && InView(_target) && !Spared(_target);
            // Only a few bots fire at one player at a time (botShootersPerPlayer); the others hang back until a turn frees up
            wantShoot = canShoot ? _target : null;
            bool waiting = canShoot && !turn;
            if (waiting) canShoot = false;
            if (canShoot && !_couldShoot) _reactionReady = Mathf.Max(_reactionReady, now + Cfg.Skill(_f.skill).reaction * 0.7f + WarmupDelay(_target));
            _couldShoot = canShoot;
            if (fighting)
            {
                Vector3 to = _target.Position - _f.Position;
                to.y = 0f;
                float dist = to.magnitude;
                Vector3 dirTo = dist > 0.01f ? to / dist : Vector3.forward;
                bool flee = hp < Cfg.maxHealth * 0.35f && _personality != BotPersonality.Bold && dist > 6f;
                float want = armed ? Mathf.Clamp(gun.range * (_personality == BotPersonality.Sniper ? 0.9f : 0.6f), 3f, 30f) : 0.8f;
                // Keep the fight on the target's screen, not at the gun's full range
                if (armed) want = Mathf.Max(3f, Mathf.Min(want, ViewReach(_target, -dirTo) * 0.7f));

                Vector3 side = new Vector3(dirTo.z, 0f, -dirTo.x) * _strafeSign;
                if (now > _strafeUntil)
                {
                    _strafeSign = _rng.Chance(0.5f) ? 1f : -1f;
                    _strafeUntil = now + _rng.Range(0.5f, 1.6f);
                }
                Vector3 m = flee ? -dirTo + side * 0.4f
                    : waiting ? (dist > want + 4f ? dirTo : dist < want ? -dirTo * 0.7f : Vector3.zero) + side * 0.6f
                    : !canShoot ? dirTo + side * 0.25f
                    : (dist > want + 2f ? dirTo : dist < want - 2f ? -dirTo * 0.7f : Vector3.zero) + side * 0.7f;
                if (_f.skill == BotSkill.Rookie) m *= 0.6f;
                move = new Vector2(m.x, m.z);
                if (move.sqrMagnitude > 1f) move.Normalize();

                // Aim like a person: reaction delay, then an error that tightens over a burst (GDD)
                if (now > _aimErrorUntil)
                {
                    float burst = Mathf.Clamp01((now - _burstStart) / 1.2f);
                    float sigma = Cfg.Skill(_f.skill).aimError * Mathf.Lerp(1.6f, 1f, burst);
                    // Early in the match bots miss players more (they ease in)
                    if (!_target.isBot) sigma *= Mathf.Lerp(Cfg.botWarmupAimError, 1f, Warm) * Cfg.botAimAtPlayers;
                    _aimError = Gaussian() * sigma;
                    _aimErrorUntil = now + 0.25f;
                }
                // Flying bullets: lead a moving target, better with skill
                if (gun != null && gun.bulletSpeed > 0f)
                {
                    float lead = _f.skill == BotSkill.Rookie ? 0.35f : _f.skill == BotSkill.Regular ? 0.7f : 0.95f;
                    Vector3 tv = _target.motion.velocity;
                    to += new Vector3(tv.x, 0f, tv.z) * (dist / gun.bulletSpeed * lead);
                }
                yaw = FighterInput.DirectionToYaw(to) + _aimError;
                // A damaged car right beside the target: shoot the car instead and let it go up (session 19)
                if (_carShot >= 0 && armed && !gun.explosive)
                {
                    Vector3 car = Flat(_sim.Cars[_carShot].Center - _f.Position);
                    if (car.magnitude < gun.range) yaw = FighterInput.DirectionToYaw(car) + _aimError * 0.5f;
                }
                bool inRange = armed ? dist <= Mathf.Min(gun.range, gun.autoAimRange * 1.2f) : dist <= Cfg.punchRange + 0.8f;
                if (canShoot && now >= _reactionReady && inRange && !flee) input.buttons |= InputButtons.Fire;
                else _burstStart = now;
                if (canShoot && _f.skill >= BotSkill.Veteran && armed && dist > 8f && _rng.Chance(0.004f)) input.buttons |= InputButtons.Crouch;
                // Now and then a throwable at someone in range (they flush fighters out of cover; smoke and sticky the same, for now)
                if (_f.throwables > 0 && now >= _nextThrow && ThrowNow(canShoot, flee, dist, dirTo, out Vector3 at))
                {
                    _throwAtVisible = false;
                    input.SetTarget(at);
                    input.buttons |= InputButtons.Throw;
                    input.buttons &= ~InputButtons.Fire;
                    _nextThrow = now + _rng.Range(5f, 10f);
                }
            }
            else
            {
                _burstStart = now;
                // Behind cover: a grenade at where they were last seen (Regular and up, GDD)
                if (_target != null && _target.Alive && !_targetVisible && _f.throwables > 0 && now >= _nextThrow && _f.throwableKind != ThrowableKind.Smoke &&
                    _f.throwableKind != ThrowableKind.Flash &&
                    now - _lastSeenTime < 3f && Cfg.Skill(_f.skill).throws && InView(_target) && !Spared(_target))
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
                // At a ladder's foot: Use gets it on (bots have no parkour to walk onto it); every other tick, as on the deck
                if (_useLadder && (_sim.Tick & 1) == 0) input.buttons |= InputButtons.Use;
                // Heal when nobody is in sight
                if (_f.health < Cfg.maxHealth * 0.7f && (_f.bandages > 0 || _f.medkits > 0) && !_f.Healing && _target == null)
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

            // A burning car close by: away from it before it goes up (session 19)
            if (_carDanger)
            {
                Vector3 away = Flat(_f.Position - _carAt);
                Vector2 off = away.sqrMagnitude > 0.01f ? new Vector2(away.x, away.z).normalized : Vector2.zero;
                move = (move + off * 1.3f).normalized;
                if (!fighting) yaw = FighterInput.DirectionToYaw(new Vector3(move.x, 0f, move.y));
            }
            Board(ref input, ref move, fighting);

            Unstick(ref input, move);
            input.SetMove(move);
            input.SetYaw(yaw);
        }

        /// <summary>
        /// The skateboard (session 19): on for a long way to its goal with nobody in sight, off near it, at a ladder,
        /// to heal or in a fight (a shot gets it off anyway). Riding, it eases off the stick before a sharp turn, so it
        /// carves round the corners of its path instead of running wide.
        /// </summary>
        private void Board(ref FighterInput input, ref Vector2 move, bool fighting)
        {
            if (!Cfg.board) return;
            bool riding = _f.motion.Has(MotionFlags.Board);
            float left = _hasGoal ? Flat(_goal - _f.Position).magnitude : 0f;
            bool want = !fighting && _target == null && !_carDanger && _hasGoal && _ladder < 0 && !_f.Healing && !input.Has(InputButtons.Heal) &&
                        !_f.motion.Has(MotionFlags.OnWall) && left > (riding ? Cfg.boardBotOff : Cfg.boardBotRide);
            if (want != riding && _sim.Time >= _nextBoard && (riding || _f.motion.Has(MotionFlags.Grounded)))
            {
                input.buttons |= InputButtons.Board;
                _nextBoard = _sim.Time + 1f;
            }
            if (!riding || move.sqrMagnitude < 0.01f) return;
            Vector3 v = Flat(_f.motion.velocity);
            if (v.magnitude < 3f) return;
            float c = Vector3.Dot(v.normalized, new Vector3(move.x, 0f, move.y).normalized);
            if (c < 0.6f) move *= Mathf.Lerp(0.25f, 0.6f, Mathf.Clamp01(c + 0.2f));
        }

        /// <summary>
        /// Whether to throw what it carries now, and where (session 19, by kind): smoke at its own feet while it runs
        /// for it at low health; a flash or a bounce bomb at the target from mid range; a sticky bomb up close; a frag
        /// or a fire bomb at the target from mid range. The frag's old chance per sighting gates all but the smoke.
        /// </summary>
        private bool ThrowNow(bool canShoot, bool flee, float dist, Vector3 dirTo, out Vector3 at)
        {
            at = _target.Position;
            ThrowableKind k = _f.throwableKind;
            if (k == ThrowableKind.Smoke)
            {
                at = _f.Position + dirTo * 2.5f;
                return flee && dist < 25f;
            }
            if (!canShoot || !_throwAtVisible) return false;
            switch (k)
            {
                case ThrowableKind.Sticky: return dist > 4f && dist < 12f;
                case ThrowableKind.Flash:
                case ThrowableKind.Impulse: return dist > 5f && dist < 16f;
                default: return dist > 7f && dist < Cfg.throwRange * 0.85f;
            }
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

        /// <summary>A burning car close by (session 19), which the bot keeps away from until it has gone up; its middle.</summary>
        private bool _carDanger;
        private Vector3 _carAt;
        /// <summary>When the bot may press the board button again (it gets on and off at most once a second).</summary>
        private float _nextBoard;

        /// <summary>A smoking or burning car right beside <paramref name="target"/> and well away from this bot (-1: none), to shoot at instead (session 19).</summary>
        private int _carShot = -1;

        private int CarBeside(Fighter target)
        {
            if (_f.skill == BotSkill.Rookie || _sim.Cars.Count == 0) return -1;
            int best = -1;
            float bestD = 3.2f * 3.2f;
            for (int c = 0; c < _sim.Cars.Count; c++)
            {
                MatchSim.CarState car = _sim.Cars[c];
                if (car.stage != CarStage.Smoking && car.stage != CarStage.Burning) continue;
                Vector3 near = new Vector3(Mathf.Clamp(target.Position.x, car.min.x, car.max.x), 0f, Mathf.Clamp(target.Position.z, car.min.z, car.max.z));
                float d = Flat(near - target.Position).sqrMagnitude;
                if (d >= bestD || Flat(car.Center - _f.Position).magnitude < Cfg.carBlastRadius + 3f) continue;
                bestD = d;
                best = c;
            }
            return best;
        }

        /// <summary>The nearest burning car within its blast's reach, or none.</summary>
        private void WatchCars()
        {
            _carDanger = false;
            // A fire bomb's flames (session 19) are kept out of like a burning car
            for (int i = 0; i < _sim.Fires.Count; i++)
            {
                Vector3 d = Flat(_f.Position - _sim.Fires[i].position);
                float r = _sim.Fires[i].radius + 1.5f;
                if (d.sqrMagnitude >= r * r) continue;
                _carDanger = true;
                _carAt = _sim.Fires[i].position;
                return;
            }
            float best = Cfg.carBlastRadius + 2f;
            best *= best;
            foreach (MatchSim.CarState c in _sim.Cars)
            {
                if (c.stage != CarStage.Burning) continue;
                Vector3 d = Flat(c.Center - _f.Position);
                if (d.sqrMagnitude >= best) continue;
                best = d.sqrMagnitude;
                _carDanger = true;
                _carAt = c.Center;
            }
        }

        private void Tactics()
        {
            float now = _sim.Time;
            WatchCars();
            // Blinded by a flash (session 19): nobody in sight until it wears off
            if (now < _f.blindUntil)
            {
                _targetVisible = false;
                return;
            }
            Vector3 eye = _f.Position + Vector3.up * 1.5f;
            Fighter best = null;
            float bestD = Cfg.botSightRange;
            int checks = 0;
            // Nearest few first; each check is one sight ray, from a shared budget
            // Early in the match a player counts as further away, so bots go for each other first
            float playerFar = Mathf.Lerp(Cfg.botWarmupPlayerDistance, 1f, Warm);
            foreach (Fighter o in _sim.Fighters)
            {
                if (o == _f || !o.Damageable || Spared(o)) continue;
                float d = Vector3.Distance(o.Position, _f.Position);
                if (!o.isBot) d *= playerFar;
                // The fighter it chose to go after (Hear) or was sent to counts as nearer, so it fights them first when both are in sight
                if (o == _hunt || o == seek) d *= 0.6f;
                if (d > bestD) continue;
                // A smoke cloud between them hides a fighter (M3)
                if (_sim.Smokes.Count > 0 && _sim.BlocksSight(eye, o.Position)) continue;
                if (o == _target && _targetVisible && d < bestD * 0.9f) { best = o; bestD = d; continue; }
                if (_dir.sightBudget <= 0 || checks >= 3) continue;
                _dir.sightBudget--;
                checks++;
                if (!_sim.map.collision.LineClear(eye, o.Position + Vector3.up * 1.3f, SolidFlags.Sight)) continue;
                best = o;
                bestD = d;
            }
            _carShot = best != null ? CarBeside(best) : -1;
            if (best != null)
            {
                if (best != _target) _reactionReady = now + Cfg.Skill(_f.skill).reaction * _rng.Range(0.8f, 1.3f) + WarmupDelay(best);
                _target = best;
                _targetVisible = true;
                _lastSeen = best.Position;
                _lastSeenTime = now;
                _throwAtVisible = _f.throwables > 0 && now >= _nextThrow && Cfg.Skill(_f.skill).throws && _rng.Chance(0.12f);
                return;
            }
            _targetVisible = false;
            if (_target != null && (!_target.Alive || now - _lastSeenTime > 6f)) _target = null;

            Hear(now);
        }

        /// <summary>
        /// Gunfire nearby (GDD: bots join fights they hear; owner 2026-12-01: nearby enemies come when they hear
        /// shots, and each decides whom to go after, player or not). Every fighter heard firing in the last moments
        /// is weighed: how near, whether the shots land close to this bot (someone is after it), how big the fight
        /// there is, its personality, health and gun, the leader's knockouts, and whom it already hunts. The best one
        /// over the bot's keenness becomes its hunt: it walks to where it heard them, and fights them first on sight.
        /// </summary>
        private void Hear(float now)
        {
            float[] when = _dir.heardTime;
            Vector3[] where = _dir.heardAt;
            int n = Mathf.Min(when.Length, _sim.Fighters.Count);
            bool armed = HasGun();
            float fit = Mathf.Clamp01((_f.health + _f.armour * 0.5f) / Mathf.Max(1f, Cfg.maxHealth));
            Fighter best = null;
            int bestIndex = -1;
            float bestScore = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                if (i == _f.index || now - when[i] > 2.5f) continue;
                Fighter o = _sim.Fighters[i];
                if (o == _f || !o.Damageable) continue;
                float d = Vector3.Distance(where[i], _f.Position);
                if (d > Cfg.botHearing || d < 3f) continue;
                float score = 1f - d / Cfg.botHearing;
                // Others firing close to the same spot: a big fight
                int crowd = 0;
                for (int j = 0; j < n; j++)
                    if (j != i && j != _f.index && now - when[j] < 2.5f && (where[j] - where[i]).sqrMagnitude < 18f * 18f) crowd++;
                switch (_personality)
                {
                    case BotPersonality.Bold: score += 0.25f * crowd + 0.05f * o.knockouts; break;
                    case BotPersonality.Careful: score -= 0.2f * crowd + (d < 20f ? 0.25f : 0f); break;
                    case BotPersonality.Sniper: score += d > 25f && d < 60f ? 0.25f : 0f; break;
                    default: score += 0.1f * crowd; break;
                }
                // Shots this close are probably at it: answer them
                if (d < 14f) score += 0.35f;
                if (o == _hunt) score += 0.3f;
                // Early in the match it would rather join a fight between bots than go after a player
                if (!o.isBot) score -= 0.35f * (1f - Warm);
                score -= (1f - fit) * 0.6f;
                if (!armed) score -= 0.45f;
                score += _rng.Range(0f, 0.25f);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = o;
                    bestIndex = i;
                }
            }
            float keen = _personality == BotPersonality.Bold ? 0.3f : _personality == BotPersonality.Careful ? 0.6f : 0.45f;
            if (best == null || bestScore < keen)
            {
                if (_hunt != null && (!_hunt.Alive || now - _huntHeardAt > 6f)) _hunt = null;
                return;
            }
            _hunt = best;
            _huntSpot = where[bestIndex];
            _huntHeardAt = now;
            SetGoal(_huntSpot, 0);
            _hasGoalFromShot = true;
            if (_nextPlan < now + 3f) _nextPlan = now + 3f;
        }

        private bool HasGun()
        {
            for (int i = 0; i < Fighter.Slots; i++)
            {
                GunStats g = Cfg.Gun(_f.guns[i].kind);
                if (g != null && (_f.guns[i].mag > 0 || _f.ammo[(int)g.ammo] > 0)) return true;
            }
            return false;
        }

        private Fighter _hunt;
        private Vector3 _huntSpot;
        private float _huntHeardAt;
        private bool _hasGoalFromShot;
        private bool _throwAtVisible;
        private bool _couldShoot;

        /// <summary>
        /// How far into its ease-in the match is: 0 at the launch, 1 once bots fight players at full strength
        /// (owner, 2026-12-02: weak bots at the start; <see cref="CannonSettings.botWarmupSeconds"/>).
        /// </summary>
        private float Warm => Mathf.Clamp01(_sim.SinceLaunch / Mathf.Max(1f, Cfg.botWarmupSeconds));

        /// <summary>Extra reaction time before the first shot at <paramref name="o"/>: only at players, and only early in the match.</summary>
        private float WarmupDelay(Fighter o) => o.isBot ? 0f : Cfg.botWarmupReaction * (1f - Warm);

        /// <summary>A player who touched down moments ago (landing or back from a knockout): left alone for botLandingGrace.</summary>
        private bool Spared(Fighter o) => !o.isBot && _sim.Time - o.landedAt < Cfg.botLandingGrace;

        /// <summary>
        /// Whether this bot may shoot or throw at <paramref name="o"/> from where it stands (fair sight, owner
        /// 2026-12-01). Every fighter has the same screen (owner, 2026-12-02: the standard view), so the bot sees as a
        /// player would: <paramref name="o"/> must be on the bot's screen, and the bot on <paramref name="o"/>'s (for a
        /// player, as their game reports it too).
        /// </summary>
        private bool InView(Fighter o) => !Cfg.fairSight || SeenFrom(_f.Position, o) && SeenPast(o);

        /// <summary>
        /// A player's camera sees this bot past the city (owner, 2026-12-02: enemies we could not see behind buildings
        /// still shot us): its chest, with large buildings cut away as the player's game draws them.
        /// </summary>
        private bool SeenPast(Fighter o) =>
            o.isBot || !Cfg.fairSightBuildings || o.SeesPast(_sim.map, _f.Position + Vector3.up * Fighter.ChestHeight(_f.Crouched), Cfg);

        private bool SeenFrom(Vector3 from, Fighter o)
        {
            Vector3 d = o.Position - from;
            // The bot's own screen, turned with its aim when the camera follows the aim (third person)
            return Fighter.InStandardView(new Vector2(d.x, d.z), _f.yaw, Cfg) && o.OnScreen(from, Cfg);
        }

        /// <summary>How far from <paramref name="o"/> along <paramref name="dir"/> (flat, unit) this bot would still be in view (m).</summary>
        private float ViewReach(Fighter o, Vector3 dir)
        {
            float far = Cfg.botSightRange;
            if (!Cfg.fairSight) return far;
            // The screens are convex outlines: halve the interval a few times
            float lo = 0f, hi = far;
            for (int i = 0; i < 7; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (SeenFrom(o.Position + dir * mid, o)) lo = mid;
                else hi = mid;
            }
            return lo;
        }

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

            // Sent to a player (BotDirector): walk to where they are now; once in sight, Tactics takes over
            bool hasGun = HasGun();
            if (hasGun && seek != null && seek.Damageable)
            {
                SetGoal(seek.Position, 0);
                return;
            }

            // A fight it chose to join (Hear): keep heading there while it still hears it, once it has a gun
            if (hasGun && _hunt != null && _hunt.Damageable && _sim.Time - _huntHeardAt < 4f)
            {
                SetGoal(_huntSpot, 0);
                _hasGoalFromShot = true;
                return;
            }

            // What it lacks: a gun, ammo for its guns, armour, heals, grenades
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
                case ItemType.AmmoExplosive:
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
                case ItemType.Grenade:
                case ItemType.Smoke:
                case ItemType.Sticky:
                case ItemType.Impulse:
                case ItemType.FireBomb:
                case ItemType.Flash:
                {
                    // One kind is carried at a time: bots keep what they have and only top it up
                    if (!Cfg.Skill(_f.skill).throws) return 0f;
                    ThrowableKind kind = Items.Throwable(k.type);
                    if (_f.throwables > 0 && kind != _f.throwableKind) return 0f;
                    ThrowableStats th = Cfg.Throwable(kind);
                    if (th == null || _f.throwables >= th.maxCarry) return 0f;
                    return _f.throwables == 0 ? (th.smoke ? 1.5f : 3f) : 1.2f;
                }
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

        /// <summary>
        /// Walks the path to the goal; finds a new path when the goal changes or every few seconds. A goal up on a roof
        /// with a ladder (a pickup, a fighter, a shooter heard up there) goes by the ladder: the path to its foot, Use and
        /// up into the wall, over the top, then straight to the goal across the roof (session 14: bots use ladders). A goal
        /// below the roof this bot is on goes down a ladder of that roof when there is one: across the roof to its top,
        /// Use, back down the rungs, then the street paths (session 17; before, bots walked off the edge).
        /// </summary>
        private Vector2 FollowPath(out bool far)
        {
            far = false;
            _useLadder = false;
            if (!_hasGoal) return Vector2.zero;
            Vector3 me = _f.Position;
            float now = _sim.Time;
            if (now >= _repathAt)
            {
                _repathAt = now + _rng.Range(2.5f, 4f);
                _pathIndex = 0;
                _ladder = LadderTo(_goal);
                _ladderDown = false;
                if (_ladder < 0 && !_f.motion.Has(MotionFlags.OnWall))
                {
                    _ladder = LadderDown(_goal);
                    _ladderDown = _ladder >= 0;
                }
                Vector3 way = _ladder >= 0 ? (_ladderDown ? _sim.map.Ladders[_ladder].roof : _sim.map.Ladders[_ladder].foot) : _goal;
                // The street grid knows no roofs: across one it is a straight line
                if (_ladderDown || !_sim.map.nav.FindPath(me, way, _path)) { _path.Clear(); _path.Add(way); }
            }
            // On a skateboard a corner is taken sooner, as the board carves round it
            float reach = _f.motion.Has(MotionFlags.Board) ? 3.5f : 1.4f;
            while (_pathIndex < _path.Count - 1 && Flat(_path[_pathIndex] - me).magnitude < reach) _pathIndex++;
            if (_path.Count == 0) return Vector2.zero;
            if (_ladder >= 0 && _ladderDown)
            {
                Ladder l = _sim.map.Ladders[_ladder];
                Vector3 wd = FighterMotion.WallDir(l.side);
                // Over the edge, then pulled back from the wall all the way down (off at the foot)
                if (_f.motion.Has(MotionFlags.OnWall)) return new Vector2(-wd.x, -wd.z);
                if (me.y < l.foot.y + 0.6f || me.y < l.top - 1.5f)
                {
                    // Down (or off the roof some other way): the street paths from here
                    _ladder = -1;
                    _ladderDown = false;
                    _repathAt = 0f;
                    return Vector2.zero;
                }
                Vector3 top = Flat(l.roof - me);
                if (top.magnitude < Cfg.ladderReach * 0.9f)
                {
                    _useLadder = true;
                    return new Vector2(-wd.x, -wd.z) * 0.6f;
                }
                return new Vector2(top.x, top.z).normalized * (top.magnitude < 2.5f ? 0.6f : 1f);
            }
            if (_ladder >= 0)
            {
                Ladder l = _sim.map.Ladders[_ladder];
                Vector3 wd = FighterMotion.WallDir(l.side);
                if (_f.motion.Has(MotionFlags.OnWall)) return new Vector2(wd.x, wd.z);
                Vector3 foot = Flat(l.foot - me);
                if (me.y > l.top - 0.5f)
                {
                    // Up: across the roof to the goal
                    _ladder = -1;
                    _path.Clear();
                    _path.Add(_goal);
                    _pathIndex = 0;
                }
                else if (foot.magnitude < Cfg.ladderReach * 0.9f)
                {
                    _useLadder = true;
                    return new Vector2(wd.x, wd.z);
                }
                // The last stretch (the path ends at the open cell nearest the foot): straight to the foot
                else if (foot.magnitude < 2.5f || (_pathIndex >= _path.Count - 1 && Flat(_path[_pathIndex] - me).magnitude < 1.4f))
                    return new Vector2(foot.x, foot.z).normalized * 0.6f;
            }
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

        /// <summary>
        /// A roof ladder up to the roof <paramref name="goal"/> stands on, the one with the shortest way round (-1: the
        /// goal is not up on a roof with a ladder, or this bot is up there already).
        /// </summary>
        private int LadderTo(Vector3 goal)
        {
            List<Ladder> ladders = _sim.map.Ladders;
            if (ladders.Count == 0) return -1;
            Vector3 me = _f.Position;
            float roofY = _sim.map.collision.GroundHeight(goal.x, goal.z, 0.3f, goal.y + 1f);
            if (roofY < me.y + 2.5f) return -1;
            Vector3 onRoof = new Vector3(goal.x, roofY, goal.z);
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < ladders.Count; i++)
            {
                Ladder l = ladders[i];
                if (!l.OnRoof(onRoof)) continue;
                float d = Flat(l.foot - me).magnitude + Flat(goal - l.roof).magnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        /// <summary>
        /// A ladder down from the roof this bot stands on, towards a <paramref name="goal"/> below it: the one with the
        /// shortest way round, if its top is within 30 m (-1: on the street, the goal is up here too, or no ladder).
        /// </summary>
        private int LadderDown(Vector3 goal)
        {
            List<Ladder> ladders = _sim.map.Ladders;
            Vector3 me = _f.Position;
            if (ladders.Count == 0 || me.y < 2.5f) return -1;
            float goalY = _sim.map.collision.GroundHeight(goal.x, goal.z, 0.3f, goal.y + 1f);
            if (goalY > me.y - 2.5f) return -1;
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < ladders.Count; i++)
            {
                Ladder l = ladders[i];
                if (!l.OnRoof(me) || Flat(l.roof - me).magnitude > 30f) continue;
                float d = Flat(l.roof - me).magnitude + Flat(goal - l.foot).magnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        /// <summary>Not getting anywhere for a second: jump; for three: a new path; for longer: a new goal.</summary>
        private void Unstick(ref FighterInput input, Vector2 move)
        {
            float now = _sim.Time;
            // On a ladder it moves up, not along: a jump there would throw it off
            if (_f.motion.Has(MotionFlags.OnWall))
            {
                _stuckFrom = _f.Position;
                _stuckCount = 0;
                return;
            }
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
            // Stuck on the board: off it, and on foot for a while
            if (_f.motion.Has(MotionFlags.Board))
            {
                input.buttons |= InputButtons.Board;
                _nextBoard = now + 4f;
            }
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
