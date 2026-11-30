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
                cannon = Fighters.Count % MapLayout.CannonCount
            };
            Fighters.Add(f);
            return f;
        }

        public Fighter FighterById(NetId id)
        {
            int i = (int)id.Value - 1;
            return i >= 0 && i < Fighters.Count ? Fighters[i] : null;
        }

        /// <summary>Puts everyone on the deck and lays out the loot. Call once, after adding the fighters.</summary>
        public void Begin()
        {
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
            ZoneNow = zone.Evaluate(MatchClock);

            switch (Phase)
            {
                case MatchPhase.Lobby:
                    if (Tick >= PhaseEndTick) StartLaunch();
                    break;
                case MatchPhase.Launch:
                    if (Tick >= PhaseEndTick)
                    {
                        // Whoever is still aiming is fired at their current aim (GDD)
                        foreach (Fighter f in Fighters)
                            if (f.mode == FighterMode.Cannon) Launch(f);
                        SetPhase(MatchPhase.Play, 0);
                    }
                    break;
                case MatchPhase.Ended:
                    if (!Finished && Tick >= PhaseEndTick) Finished = true;
                    break;
            }

            for (int i = 0; i < Fighters.Count; i++) StepFighter(Fighters[i]);
            StepProjectiles();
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

        private void StartLaunch()
        {
            SetPhase(MatchPhase.Launch, Tick + SecondsToTicks(cfg.launchWindowSeconds));
            foreach (Fighter f in Fighters)
            {
                if (!f.Alive) continue;
                f.mode = FighterMode.Cannon;
                f.motion.position = map.cannons[f.cannon] + new Vector3(0f, 1.2f, 0f);
                f.motion.velocity = Vector3.zero;
                f.launched = false;
                // Until the player aims, the cannon points up the street in front of it
                f.input.SetTarget(new Vector3(f.motion.position.x, 0f, 0f));
            }
        }

        private void Launch(Fighter f)
        {
            Vector3 muzzle = map.cannons[f.cannon] + new Vector3(0f, 2.4f, 1.4f);
            f.flight = FlightPath.Make(muzzle, f.input.Target, cfg);
            f.mode = FighterMode.Flying;
            f.launched = true;
            f.motion.position = muzzle;
            Emit(new SimEvent
            {
                kind = SimEventKind.Launched, a = f.id, pos = muzzle, pos2 = f.flight.target,
                value = Mathf.RoundToInt(f.flight.duration * tickRate)
            });
        }

        private void StepFighter(Fighter f)
        {
            FighterInput input = f.input;
            switch (f.mode)
            {
                case FighterMode.Deck:
                    f.yaw = input.Yaw;
                    FighterMotor.Step(ref f.motion, input, map.collision, dt, cfg, true, true);
                    if (f.Pressed(InputButtons.Fire)) Punch(f, false);
                    break;

                case FighterMode.Cannon:
                {
                    Vector3 aim = input.Target;
                    f.yaw = FighterInput.DirectionToYaw(aim - f.motion.position);
                    if (f.Pressed(InputButtons.Fire)) Launch(f);
                    break;
                }

                case FighterMode.Flying:
                {
                    f.flight.Step(input.Move, input.Has(InputButtons.Dive), dt, cfg);
                    Vector3 before = f.motion.position;
                    f.motion.position = f.flight.Position(map.collision);
                    Vector3 v = (f.motion.position - before) / dt;
                    f.motion.velocity = v;
                    if (new Vector2(v.x, v.z).sqrMagnitude > 0.5f) f.yaw = FighterInput.DirectionToYaw(v);
                    if (f.flight.progress >= 1f) Land(f);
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
            Emit(new SimEvent { kind = SimEventKind.Landed, a = f.id, pos = f.motion.position });
        }

        private void StepGround(Fighter f, FighterInput input)
        {
            bool stunned = Time < f.stunnedUntil;
            if (stunned)
            {
                input.moveX = input.moveZ = 0;
                input.buttons = InputButtons.None;
            }
            else f.yaw = input.Yaw;

            // Healing allows walking; sprinting or jumping cancels it (GDD)
            if (f.Healing && (input.Has(InputButtons.Sprint) || input.Has(InputButtons.Jump))) CancelHeal(f);

            bool wasFlung = f.motion.Has(MotionFlags.Flung);
            FighterMotor.Step(ref f.motion, input, map.collision, dt, cfg, !f.Healing, !f.Healing);
            if (wasFlung && !f.motion.Has(MotionFlags.Flung) && f.blasted)
            {
                f.blasted = false;
                f.stunnedUntil = Time + 0.8f;
            }
            if (stunned) return;

            StepItems(f, input);
            StepCombat(f, input);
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

        private void CheckEnd()
        {
            if (Phase == MatchPhase.Ended || Phase == MatchPhase.Lobby) return;
            if (AliveCount > 1) return;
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
        }

        public void Emit(SimEvent e) => Events.Add(e);
    }
}
