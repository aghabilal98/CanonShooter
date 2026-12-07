using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// The match rules at a fixed tick (GDD "Match simulation", only on the authority): the cannon deck, the launch,
    /// flights, fighters, guns, grenades, pickups, the zone and the end. Inputs go in (each fighter's
    /// <see cref="Fighter.input"/>, set before <see cref="Step"/>), state and <see cref="Events"/> come out. No
    /// rendering and no scene, so the same code runs headless on a server. Every random number comes from
    /// <see cref="Rng"/>, seeded per match. Partial: Combat (guns, fists, grenades, damage) and Items (pickups,
    /// reloads, heals).
    /// </summary>
    public sealed partial class MatchSim
    {
        public readonly CannonSettings cfg;
        public readonly MapLayout map;
        public readonly ulong seed;
        public readonly float dt;
        public readonly int tickRate;
        /// <summary>Seconds of cannon deck this match (shorter offline).</summary>
        public readonly float lobbySeconds;
        public readonly Zone zone;

        /// <summary>A timed brawl with respawns (true) or the battle royale.</summary>
        public bool Brawl => cfg.matchMode == MatchMode.Brawl;

        public uint Tick { get; private set; }
        public float Time => Tick * dt;
        public MatchPhase Phase { get; private set; } = MatchPhase.Lobby;
        /// <summary>Tick when the current phase ends (deck, launch window, results countdown); 0 when open-ended.</summary>
        public uint PhaseEndTick { get; private set; }
        public int AliveCount { get; private set; }
        public NetId Winner { get; private set; }
        /// <summary>True once the results countdown has run out: the host may start the next match.</summary>
        public bool Finished { get; private set; }
        public ZoneState ZoneNow { get; private set; }

        public readonly List<Fighter> Fighters = new List<Fighter>();
        public readonly List<Projectile> Projectiles = new List<Projectile>();
        public readonly Dictionary<uint, Pickup> Pickups = new Dictionary<uint, Pickup>();
        /// <summary>Events of the last <see cref="Step"/> (the host sends and clears them).</summary>
        public readonly List<SimEvent> Events = new List<SimEvent>();

        public MatchRandom Rng;
        private uint _nextDynamicId = LootSystem.DynamicIdStart;
        private int _zoneDamageTick;
        private int _lastZonePhase;

        public MatchSim(ulong seed, CannonSettings cfg, float lobbySeconds, MapLayout map = null)
        {
            this.seed = seed;
            this.cfg = cfg;
            this.map = map ?? MapLayout.Map1;
            tickRate = Mathf.Max(10, cfg.simTickRate);
            dt = 1f / tickRate;
            this.lobbySeconds = Mathf.Max(1f, lobbySeconds);
            Rng = new MatchRandom(seed);
            zone = new Zone(seed, cfg);
        }

        /// <summary>
        /// Seconds on the GDD's match clock (0:00 = the start of a 15 s cannon deck), which the zone runs on; a
        /// shorter deck offline starts the clock part way, so the fight's timings never change.
        /// </summary>
        public float MatchClock => MatchClockAt(Time, lobbySeconds, cfg);

        public static float MatchClockAt(float time, float lobbySeconds, CannonSettings cfg) => time + (cfg.lobbySeconds - lobbySeconds);

        public uint SecondsToTicks(float s) => (uint)Mathf.Max(0, Mathf.RoundToInt(s * tickRate));

        public NetId NewId() => new NetId(_nextDynamicId++);

        public Fighter AddFighter(string name, bool bot, BotSkill skill)
        {
            Fighter f = new Fighter
            {
                index = Fighters.Count,
                id = new NetId((uint)(Fighters.Count + 1)),
                name = name,
                isBot = bot,
                skill = skill,
                health = cfg.maxHealth,
                cannon = SeatOrder(Fighters.Count)
            };
            Fighters.Add(f);
            return f;
        }

        /// <summary>Cannons are kept for fighters from the middle of the row outwards, so the players start in the middle.</summary>
        private static int SeatOrder(int i)
        {
            int n = MapLayout.CannonCount, k = (i + 1) / 2;
            int c = n / 2 + (i % 2 == 0 ? k : -k);
            return (c % n + n) % n;
        }

        /// <summary>Seconds since the launch window opened (0 on the deck): bots ease in over the first part of it.</summary>
        public float SinceLaunch => Phase == MatchPhase.Lobby ? 0f : Time - LaunchTime;
        public float LaunchTime { get; private set; }

        /// <summary>The cannons someone sits in, one bit each.</summary>
        public ulong TakenCannons()
        {
            ulong taken = 0;
            for (int i = 0; i < Fighters.Count; i++)
                if (Fighters[i].mode == FighterMode.Cannon) taken |= 1UL << Fighters[i].cannon;
            return taken;
        }

        /// <summary>
        /// The free cannon (not in <paramref name="taken"/>) whose middle is nearest <paramref name="at"/> on the
        /// ground, within <paramref name="range"/> metres, or -1. The deck's boarding and the HUD's prompt share it.
        /// </summary>
        public static int CannonInReach(MapLayout map, Vector3 at, float range, ulong taken)
        {
            int best = -1;
            float bestD = range * range;
            for (int k = 0; k < map.cannons.Length && k < 64; k++)
            {
                if ((taken & (1UL << k)) != 0) continue;
                Vector3 d = map.cannons[k] - at;
                float d2 = d.x * d.x + d.z * d.z;
                if (d2 <= bestD) { bestD = d2; best = k; }
            }
            return best;
        }

        /// <summary>
        /// The way cannon <paramref name="k"/> fires (flat, unit), when <see cref="CannonSettings.cannonFixedDirections"/>:
        /// the cannons fan out over the city from the pier, the row's ends to the map's sides (owner, session 18).
        /// </summary>
        public static Vector3 CannonHeading(MapLayout map, int k, CannonSettings cfg)
        {
            int n = map.cannons.Length;
            float s = n > 1 ? (float)k / (n - 1) : 0.5f;
            Vector3 c = map.cannons[k];
            Vector3 at = new Vector3(Mathf.Lerp(-1f, 1f, s) * MapLayout.Half * cfg.cannonFanWidth, 0f, 20f);
            Vector3 d = at - c;
            d.y = 0f;
            return d.normalized;
        }

        /// <summary>
        /// Where cannon <paramref name="k"/> can send a fighter who aims at <paramref name="target"/>: with fixed
        /// directions, onto its line (any distance), at most <see cref="CannonSettings.cannonLaneAngle"/> either side;
        /// otherwise the target itself. The rules fire through it, the cannon view draws through it.
        /// </summary>
        public static Vector3 CannonLane(MapLayout map, int k, Vector3 target, CannonSettings cfg)
        {
            if (!cfg.cannonFixedDirections || k < 0 || k >= map.cannons.Length) return target;
            Vector3 c = map.cannons[k], d = CannonHeading(map, k, cfg), side = new Vector3(d.z, 0f, -d.x);
            Vector3 rel = target - c;
            rel.y = 0f;
            float along = Mathf.Max(25f, Vector3.Dot(rel, d));
            float wide = along * Mathf.Tan(cfg.cannonLaneAngle * Mathf.Deg2Rad);
            float lat = Mathf.Clamp(Vector3.Dot(rel, side), -wide, wide);
            Vector3 p = c + d * along + side * lat;
            return new Vector3(p.x, 0f, p.z);
        }

        public Fighter FighterById(NetId id)
        {
            int i = (int)id.Value - 1;
            return i >= 0 && i < Fighters.Count ? Fighters[i] : null;
        }

        /// <summary>Puts everyone on the deck and lays out the loot. Call once, after adding the fighters.</summary>
        public void Begin()
        {
            SetUpCars();
            SetUpBreakables();
            // The first-match training has its own street, two guns and no deck (MatchSim.Tutorial.cs)
            if (Tutorial)
            {
                BeginTutorial();
                return;
            }
            foreach (Pickup p in LootSystem.SpawnInitial(map, seed, cfg)) Pickups[p.id.Value] = p;
            AliveCount = Fighters.Count;
            foreach (Fighter f in Fighters)
            {
                f.mode = FighterMode.Deck;
                Vector3 cannon = map.cannons[f.cannon];
                f.motion.position = new Vector3(cannon.x + Rng.Range(-1.5f, 1.5f), 0f, cannon.z - 6f - Rng.Range(0f, 8f));
                f.motion.flags = MotionFlags.Grounded;
                f.yaw = 0f;
                for (int h = 0; h < Fighter.HistoryLength; h++) f.history[h] = f.motion.position;
            }
            Phase = MatchPhase.Lobby;
            PhaseEndTick = SecondsToTicks(lobbySeconds);
            Emit(new SimEvent { kind = SimEventKind.Phase, value = (int)Phase });
        }

        public void Step()
        {
            Tick++;
            // The brawl has no gas: the clock ends it; the training has neither
            ZoneNow = Brawl || Tutorial ? default : zone.Evaluate(MatchClock);

            switch (Phase)
            {
                case MatchPhase.Lobby:
                    if (Tick >= PhaseEndTick || EveryoneSeated()) StartLaunch();
                    break;
                case MatchPhase.Launch:
                    if (Tick >= PhaseEndTick)
                    {
                        // Whoever is still aiming is fired at their current aim (GDD)
                        foreach (Fighter f in Fighters)
                            if (f.mode == FighterMode.Cannon) Launch(f);
                        SetPhase(MatchPhase.Play, Brawl ? Tick + SecondsToTicks(cfg.brawlSeconds) : 0);
                    }
                    break;
                case MatchPhase.Play:
                    if (Brawl && PhaseEndTick > 0 && Tick >= PhaseEndTick) EndBrawl();
                    break;
                case MatchPhase.Ended:
                    if (!Finished && Tick >= PhaseEndTick) Finished = true;
                    break;
            }

            for (int i = 0; i < Fighters.Count; i++) StepFighter(Fighters[i]);
            StepBullets();
            for (int i = 0; i < Fighters.Count; i++) ApplyKnockback(Fighters[i]);
            StepProjectiles();
            StepCars();
            StepFires();
            StepSmokes();
            StepZone();
            CheckEnd();

            int slot = (int)(Tick % Fighter.HistoryLength);
            for (int i = 0; i < Fighters.Count; i++)
            {
                Fighter f = Fighters[i];
                f.history[slot] = f.motion.position;
                f.historyCrouched[slot] = f.Crouched;
                f.prevInput = f.input;
            }
        }

        private void SetPhase(MatchPhase phase, uint endTick)
        {
            Phase = phase;
            PhaseEndTick = endTick;
            Emit(new SimEvent { kind = SimEventKind.Phase, value = (int)phase });
        }

        /// <summary>
        /// The deck is over once every player has climbed into a cannon (nobody to wait for); a match of bots only
        /// waits for all of them, or the clock.
        /// </summary>
        private bool EveryoneSeated()
        {
            int players = 0, seatedPlayers = 0, seated = 0;
            foreach (Fighter f in Fighters)
            {
                bool inCannon = f.mode == FighterMode.Cannon;
                if (inCannon) seated++;
                if (f.isBot) continue;
                players++;
                if (inCannon) seatedPlayers++;
            }
            return players > 0 ? seatedPlayers == players : seated == Fighters.Count;
        }

        private void StartLaunch()
        {
            SetPhase(MatchPhase.Launch, Tick + SecondsToTicks(cfg.launchWindowSeconds));
            LaunchTime = Time;
            foreach (Fighter f in Fighters)
            {
                // Whoever already climbed in keeps their cannon and their aim
                if (!f.Alive || f.mode == FighterMode.Cannon) continue;
                // Still on the deck: the cannon kept for them, or the nearest free one
                ulong taken = TakenCannons();
                int k = (taken & (1UL << f.cannon)) == 0 ? f.cannon : CannonInReach(map, f.motion.position, float.MaxValue, taken);
                Seat(f, k >= 0 ? k : f.cannon);
                // Until the player aims, the cannon points up the street in front of it
                f.input.SetTarget(new Vector3(f.motion.position.x, 0f, 0f));
            }
        }

        /// <summary>Into cannon <paramref name="k"/>: the fighter disappears into the barrel and aims (GDD "Cannon launch").</summary>
        private void Seat(Fighter f, int k)
        {
            f.cannon = k;
            f.mode = FighterMode.Cannon;
            f.emote = 0;
            f.motion = new FighterMotion { position = map.cannons[k] + new Vector3(0f, 1.2f, 0f) };
            f.launched = false;
            // Back in after a knockout (climbed in from the deck): it fires by itself after the respawn's aiming time
            if (f.deckUntil > 0f) f.cannonUntil = Time + Mathf.Max(0.5f, cfg.respawnAimSeconds);
            f.deckUntil = 0f;
            for (int h = 0; h < Fighter.HistoryLength; h++) f.history[h] = f.motion.position;
        }

        /// <summary>
        /// On the deck (owner, 2026-12-02): a fighter walks up to a free cannon and climbs in with Use, or by walking
        /// into it. True when they did.
        /// </summary>
        private bool TryBoard(Fighter f, FighterInput input)
        {
            int k = CannonInReach(map, f.motion.position, cfg.boardRange, TakenCannons());
            if (k < 0) return false;
            bool board = f.Pressed(InputButtons.Use);
            if (!board && cfg.boardByWalking > 0f)
            {
                Vector3 to = map.cannons[k] - f.motion.position;
                Vector2 flat = new Vector2(to.x, to.z), move = input.Move;
                board = flat.magnitude < cfg.boardByWalking && move.sqrMagnitude > 0.25f && Vector2.Dot(move.normalized, flat.normalized) > 0.7f;
            }
            if (!board) return false;
            Seat(f, k);
            Emit(new SimEvent { kind = SimEventKind.Boarded, a = f.id, pos = map.cannons[k], item = (byte)k });
            return true;
        }

        private void Launch(Fighter f)
        {
            Vector3 muzzle = map.cannons[f.cannon] + new Vector3(0f, 2.4f, 1.4f);
            f.flight = FlightPath.Make(muzzle, CannonLane(map, f.cannon, f.input.Target, cfg), cfg, map.collision);
            // Back in after a knockout: a quicker flight
            if (f.cannonUntil > 0f) f.flight.duration *= cfg.respawnFlightScale;
            f.cannonUntil = 0f;
            f.mode = FighterMode.Flying;
            f.launched = true;
            f.motion.position = muzzle;
            Emit(new SimEvent
            {
                kind = SimEventKind.Launched, a = f.id, pos = muzzle, pos2 = f.flight.target,
                value = Mathf.RoundToInt(f.flight.duration * tickRate), item = (byte)f.cannon
            });
        }

        private void StepFighter(Fighter f)
        {
            FighterInput input = f.input;
            switch (f.mode)
            {
                case FighterMode.Deck:
                    if (f.emote == 0) f.yaw = input.Yaw;
                    FighterMotor.Step(ref f.motion, input, map.collision, dt, cfg, true, true, 1f, Parkour(f));
                    if (FighterMotor.FacesWall(f.motion, out float deckYaw)) f.yaw = deckYaw;
                    StepEmote(f, input);
                    if (TryBoard(f, input))
                    {
                        f.emote = 0;
                        break;
                    }
                    // Back on the deck after a knockout and still walking when time is up: the nearest free cannon
                    if (f.deckUntil > 0f && Time >= f.deckUntil)
                    {
                        int k = CannonInReach(map, f.motion.position, float.MaxValue, TakenCannons());
                        if (k >= 0)
                        {
                            Seat(f, k);
                            Emit(new SimEvent { kind = SimEventKind.Boarded, a = f.id, pos = map.cannons[k], item = (byte)k });
                            break;
                        }
                    }
                    if (f.Pressed(InputButtons.Fire)) Punch(f, false);
                    break;

                case FighterMode.Cannon:
                {
                    Vector3 aim = CannonLane(map, f.cannon, input.Target, cfg);
                    f.yaw = FighterInput.DirectionToYaw(aim - f.motion.position);
                    // Seated early on the deck: aim, but the cannons fire from the launch window on
                    if (Phase != MatchPhase.Lobby && (f.Pressed(InputButtons.Fire) || (f.cannonUntil > 0f && Time >= f.cannonUntil))) Launch(f);
                    break;
                }

                case FighterMode.Out:
                    if (Brawl && Phase == MatchPhase.Play && Time >= f.respawnAt) Respawn(f);
                    break;

                case FighterMode.Flying:
                {
                    f.flight.Step(input.Move, input.Has(InputButtons.Dive), dt, cfg, map.collision);
                    Vector3 before = f.motion.position;
                    f.motion.position = f.flight.Position(map.collision);
                    Vector3 v = (f.motion.position - before) / dt;
                    f.motion.velocity = v;
                    if (new Vector2(v.x, v.z).sqrMagnitude > 0.5f) f.yaw = FighterInput.DirectionToYaw(v);
                    if (f.flight.Landed(map.collision)) Land(f);
                    break;
                }

                case FighterMode.Ground:
                    StepGround(f, input);
                    break;
            }
        }

        private void Land(Fighter f)
        {
            f.mode = FighterMode.Ground;
            f.motion.position = f.flight.Landing(map.collision);
            f.motion.velocity = Vector3.zero;
            f.motion.flags = MotionFlags.Grounded;
            f.protectedUntil = Time + cfg.landingProtection;
            f.landedAt = Time;
            Emit(new SimEvent { kind = SimEventKind.Landed, a = f.id, pos = f.motion.position });
        }

        private void StepGround(Fighter f, FighterInput input)
        {
            bool stunned = Time < f.stunnedUntil;
            // A winner still in the air at the whistle (a respawn flight, a jump) starts the dance on landing
            if (Phase == MatchPhase.Ended && f.id == Winner && f.emoteUntil != float.MaxValue && f.motion.Has(MotionFlags.Grounded)) Victory();
            // The winner's victory dance (GDD: the victory pose) holds them on the spot until the end
            bool victory = f.emote != 0 && f.emoteUntil == float.MaxValue;
            if (stunned || victory)
            {
                input.moveX = input.moveZ = 0;
                input.buttons = InputButtons.None;
            }
            // A dance keeps the way it faced when it started
            else if (f.emote == 0) f.yaw = input.Yaw;

            // Healing allows walking; sprinting or jumping cancels it (GDD)
            if (f.Healing && (input.Has(InputButtons.Sprint) || input.Has(InputButtons.Jump))) CancelHeal(f);

            bool wasFlung = f.motion.Has(MotionFlags.Flung);
            FighterMotor.Step(ref f.motion, input, map.collision, dt, cfg, !f.Healing, !f.Healing, 1f, Parkour(f));
            if (wasFlung && !f.motion.Has(MotionFlags.Flung) && f.blasted)
            {
                // Down on the ground after a blast: getting up (the view plays Invector's get-up)
                f.blasted = false;
                f.stunnedUntil = Time + cfg.blastGetUpSeconds;
            }
            // Onto the skateboard: no healing on it (getting on cancels a heal under way)
            if (f.Healing && f.motion.Has(MotionFlags.Board)) CancelHeal(f);
            if (!victory) StepEmote(f, input);
            if (stunned || victory) return;
            // The training's practice enemy picks nothing up and never fires or throws, whatever its input says
            if (IsDummy(f)) return;

            StepItems(f, input);
            // Hands on a wall or a ledge: no shooting until the feet are back under them
            if (FighterMotor.FacesWall(f.motion, out float wallYaw)) f.yaw = wallYaw;
            else StepCombat(f, input);
        }

        /// <summary>Players always get the parkour moves; bots only when the settings allow it (their paths are street-level).</summary>
        private bool Parkour(Fighter f) => !f.isBot || cfg.botsParkour;

        /// <summary>
        /// Emotes (GDD: emotes and the victory pose; session 14): a dance on the spot (1..3), started standing on the
        /// ground with nothing else going on, ended by moving, any action, a hit (<see cref="Damage"/>), leaving the
        /// ground, or after <see cref="CannonSettings.emoteSeconds"/>.
        /// </summary>
        private void StepEmote(Fighter f, in FighterInput input)
        {
            bool free = f.motion.Has(MotionFlags.Grounded) && !f.motion.Has(MotionFlags.OnWall | MotionFlags.Flung | MotionFlags.Crouched | MotionFlags.Board) &&
                        !f.Reloading && !f.Healing && Time >= f.stunnedUntil;
            int want = input.Emote;
            // Standing still: a dance asked for on the run would end on the same tick
            if (want != 0 && want != f.prevInput.Emote && free && cfg.emoteSeconds > 0f && input.Move.sqrMagnitude <= 0.04f)
            {
                f.emote = (byte)want;
                f.emoteUntil = Time + cfg.emoteSeconds;
                return;
            }
            if (f.emote == 0) return;
            const InputButtons busy = InputButtons.Fire | InputButtons.Aim | InputButtons.Sprint | InputButtons.Crouch | InputButtons.Jump |
                                      InputButtons.Reload | InputButtons.Use | InputButtons.Throw | InputButtons.Heal;
            if (!free || Time >= f.emoteUntil || (input.buttons & busy) != 0 || input.Move.sqrMagnitude > 0.04f) f.emote = 0;
        }

        /// <summary>The end (GDD: the victory pose): the winner, on their feet, dances until the results.</summary>
        private void Victory()
        {
            Fighter w = FighterById(Winner);
            if (w == null || w.mode != FighterMode.Ground || cfg.victoryEmote <= 0) return;
            w.emote = (byte)Mathf.Clamp(cfg.victoryEmote, 1, 3);
            w.emoteUntil = float.MaxValue;
            w.reloadEnd = w.healEnd = 0f;
            w.healKind = 0;
        }

        private void StepZone()
        {
            ZoneState z = ZoneNow;
            if (z.closing && z.phase != _lastZonePhase)
            {
                _lastZonePhase = z.phase;
                Emit(new SimEvent { kind = SimEventKind.ZoneClosing, value = z.phase });
            }
            // Gas damage once a second, armour does not help (GDD)
            if (!z.shown || ++_zoneDamageTick < tickRate) return;
            _zoneDamageTick = 0;
            foreach (Fighter f in Fighters)
                if (f.mode == FighterMode.Ground && z.Outside(f.motion.position))
                    Damage(f, null, z.damagePerSecond, GunKind.None, f.motion.position + Vector3.up, 8, true);
        }

        /// <summary>
        /// Brawl: back with full health and the respawn gun, on the deck to walk into a free cannon of their choosing
        /// (<see cref="CannonSettings.respawnOnDeck"/>, owner session 18), or straight into their own cannon. The client
        /// sees the fighter's mode change and a Respawned event; the fighter aims and is fired again like at the start.
        /// </summary>
        private void Respawn(Fighter f)
        {
            f.mode = cfg.respawnOnDeck ? FighterMode.Deck : FighterMode.Cannon;
            f.health = cfg.maxHealth;
            f.armour = 0f;
            for (int i = 0; i < Fighter.Slots; i++) f.guns[i] = default;
            for (int i = 0; i < f.ammo.Length; i++) f.ammo[i] = 0;
            f.throwables = f.bandages = f.medkits = 0;
            f.throwableKind = ThrowableKind.Grenade;
            f.activeSlot = 0;
            GunStats g = cfg.Gun(cfg.respawnGun);
            if (g != null)
            {
                f.guns[0] = new GunSlot { kind = g.kind, mag = g.magazine };
                f.ammo[(int)g.ammo] = g.magazine * 2;
            }
            f.reloadEnd = f.healEnd = 0f;
            f.healKind = 0;
            f.stunnedUntil = 0f;
            f.blindUntil = 0f;
            f.blasted = false;
            f.emote = 0;
            f.pendingKnock = Vector3.zero;
            f.launched = false;
            if (cfg.respawnOnDeck)
            {
                // Somewhere along the deck behind the row, like the start, facing the cannons
                Vector3 c = map.cannons[Rng.Range(0, map.cannons.Length)];
                f.motion = new FighterMotion
                {
                    position = new Vector3(c.x + Rng.Range(-1.5f, 1.5f), 0f, c.z - 6f - Rng.Range(0f, 8f)),
                    flags = MotionFlags.Grounded
                };
                f.yaw = 0f;
                f.cannonUntil = 0f;
                f.deckUntil = Time + Mathf.Max(1f, cfg.respawnDeckSeconds);
            }
            else
            {
                f.motion = new FighterMotion { position = map.cannons[f.cannon] + new Vector3(0f, 1.2f, 0f) };
                f.cannonUntil = Time + Mathf.Max(0.5f, cfg.respawnAimSeconds);
            }
            f.knockedOutBy = NetId.None;
            for (int h = 0; h < Fighter.HistoryLength; h++) f.history[h] = f.motion.position;
            Emit(new SimEvent { kind = SimEventKind.Respawned, a = f.id, pos = f.motion.position });
        }

        /// <summary>Brawl: time is up. Most knockouts wins; fewer times knocked out, then more damage, break ties.</summary>
        private void EndBrawl()
        {
            List<Fighter> order = new List<Fighter>(Fighters);
            order.Sort((x, y) =>
                y.knockouts != x.knockouts ? y.knockouts.CompareTo(x.knockouts) :
                x.deaths != y.deaths ? x.deaths.CompareTo(y.deaths) :
                y.damageDealt.CompareTo(x.damageDealt));
            for (int i = 0; i < order.Count; i++) order[i].placement = i + 1;
            Winner = order.Count > 0 ? order[0].id : NetId.None;
            Bullets.Clear();
            Smokes.Clear();
            Fires.Clear();
            SetPhase(MatchPhase.Ended, Tick + SecondsToTicks(cfg.endSeconds));
            Emit(new SimEvent { kind = SimEventKind.MatchOver, a = Winner });
            Victory();
        }

        private void CheckEnd()
        {
            if (Phase == MatchPhase.Ended || Phase == MatchPhase.Lobby) return;
            if (Tutorial)
            {
                CheckTutorialEnd();
                return;
            }
            if (Brawl || AliveCount > 1) return;
            Fighter winner = null;
            foreach (Fighter f in Fighters)
                if (f.Alive) { winner = f; break; }
            if (winner != null)
            {
                winner.placement = 1;
                Winner = winner.id;
            }
            SetPhase(MatchPhase.Ended, Tick + SecondsToTicks(cfg.endSeconds));
            Emit(new SimEvent { kind = SimEventKind.MatchOver, a = Winner });
            Victory();
        }

        public void Emit(SimEvent e) => Events.Add(e);
    }
}
