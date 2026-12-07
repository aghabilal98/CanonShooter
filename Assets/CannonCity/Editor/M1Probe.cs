using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace CannonCity.EditorTools
{
    /// <summary>
    /// Headless checks of the M1 slice, written to Builds/Previews/m1_probe.txt (menu Cannon City/M1 Probe, or
    /// -executeMethod CannonCity.EditorTools.M1Probe.RunAll, which builds the fighter kit first):
    /// Map 1's numbers; a whole match of 16 bots through the simulation (phases, landings, loot, shots, knockouts,
    /// the zone, the winner, cost per tick); a net session over the Local backend with 120 ms lag, jitter and 5%
    /// loss and a scripted player (prediction corrections, bytes, snapshots); and preview renders of the blockout
    /// from the game's camera in landscape and portrait, the cannon view and the whole map from above.
    /// </summary>
    public static class M1Probe
    {
        private const string OutDir = "Builds/Previews";

        public static void RunAll()
        {
            CityKitBuilder.Build();
            FighterKitBuilder.Build();
            Run();
        }

        /// <summary>The fighter kit (the animator) rebuilt, then <see cref="Run"/>; the city kit as it is.</summary>
        public static void RunFighter()
        {
            FighterKitBuilder.Build();
            Run();
        }

        /// <summary>The map, parkour and cannon-arc checks and the previews, without the matches (about a minute).</summary>
        public static void RunQuick()
        {
            Directory.CreateDirectory(OutDir);
            _report = "m1_probe_quick.txt";
            StringBuilder log = new StringBuilder();
            log.AppendLine("M1 quick probe " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            Step(log, "Map", () => MapStats(log));
            Step(log, "Content", () => Content(log));
            Step(log, "Layout", () => LayoutProbe.Measures(log));
            Step(log, "Parkour", () => Parkour(log));
            Step(log, "Skateboard", () => Skateboard(log));
            Step(log, "Roof edges", () => RoofEdges(log));
            Step(log, "Kit roofs", () => KitRoofs(log));
            Step(log, "Cannon arcs", () => Arcs(log));
            Step(log, "Blender props", () => Props(log));
            Step(log, "Streaming", () => Streaming(log));
            Step(log, "Previews", () => Previews(log));
            Step(log, "Kadeo", () => KadeoRenders(log));
            Step(log, "Moves", () => MoveRenders(log));
            File.WriteAllText(Path.Combine(OutDir, "m1_probe_quick.txt"), log.ToString());
            _report = "m1_probe.txt";
            Debug.Log("[CannonCity] M1 quick probe\n" + log);
        }

        [MenuItem("Cannon City/M1 Probe (bot match, lagged net session, previews)", false, 40)]
        public static void Run()
        {
            Directory.CreateDirectory(OutDir);
            StringBuilder log = new StringBuilder();
            log.AppendLine("M1 probe " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            Step(log, "Map", () => MapStats(log));
            Step(log, "Content", () => Content(log));
            Step(log, "Layout", () => LayoutProbe.Measures(log));
            Step(log, "Bot match", () => BotMatch(log, 0xC0FFEE12UL));
            Step(log, "Bot match 2", () => BotMatch(log, 0xBADA55UL));
            Step(log, "Player against bots", () => PlayerMatches(log));
            Step(log, "Net session", () => NetLoop(log));
            Step(log, "Parkour", () => Parkour(log));
            Step(log, "Skateboard", () => Skateboard(log));
            Step(log, "Roof edges", () => RoofEdges(log));
            Step(log, "Cannon arcs", () => Arcs(log));
            Step(log, "Blender props", () => Props(log));
            Step(log, "Streaming", () => Streaming(log));
            Step(log, "Previews", () => Previews(log));
            Step(log, "Kadeo", () => KadeoRenders(log));
            Step(log, "Moves", () => MoveRenders(log));
            File.WriteAllText(Path.Combine(OutDir, "m1_probe.txt"), log.ToString());
            Debug.Log("[CannonCity] M1 probe\n" + log);
        }

        /// <summary>The report being written: saved after every step, so a run that dies (out of memory) keeps what it did.</summary>
        private static string _report = "m1_probe.txt";

        /// <summary>The report file the steps save to (LayoutProbe writes its own).</summary>
        internal static string Report { get => _report; set => _report = value; }

        internal static void Step(StringBuilder log, string name, Action a)
        {
            log.AppendLine().AppendLine("== " + name);
            try { a(); }
            catch (Exception e) { log.AppendLine("EXCEPTION " + e); }
            File.WriteAllText(Path.Combine(OutDir, _report), log.ToString());
        }

        /// <summary>One bot match and the moves on a bare ground (a couple of minutes). Report m1_probe_moves.txt.</summary>
        public static void RunMoves()
        {
            Directory.CreateDirectory(OutDir);
            _report = "m1_probe_moves.txt";
            StringBuilder log = new StringBuilder();
            log.AppendLine("M1 probe (a bot match and the moves) " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            Step(log, "Bot match", () => BotMatch(log, 0xC0FFEE12UL));
            Step(log, "Moves", () => MoveRenders(log));
            _report = "m1_probe.txt";
        }

        /// <summary>
        /// Session 14's checks without the city renders (they ran the machine out of memory with another editor open):
        /// the matches, the player against bots, the net session (with the slow motion), the parkour and ladder checks,
        /// the roof edges, then the moves rendered on a bare ground. Report m1_probe_sim.txt.
        /// </summary>
        public static void RunSim()
        {
            Directory.CreateDirectory(OutDir);
            _report = "m1_probe_sim.txt";
            StringBuilder log = new StringBuilder();
            log.AppendLine("M1 probe (simulation and moves) " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            Step(log, "Map", () => MapStats(log));
            Step(log, "Content", () => Content(log));
            Step(log, "Layout", () => LayoutProbe.Measures(log));
            Step(log, "Bot match", () => BotMatch(log, 0xC0FFEE12UL));
            Step(log, "Bot match 2", () => BotMatch(log, 0xBADA55UL));
            Step(log, "Player against bots", () => PlayerMatches(log));
            Step(log, "Net session", () => NetLoop(log));
            Step(log, "Parkour", () => Parkour(log));
            Step(log, "Skateboard", () => Skateboard(log));
            Step(log, "Roof edges", () => RoofEdges(log));
            Step(log, "Moves", () => MoveRenders(log));
            _report = "m1_probe.txt";
            Debug.Log("[CannonCity] M1 probe (simulation and moves)\n" + log);
        }

        internal static void MapStats(StringBuilder log)
        {
            Stopwatch sw = Stopwatch.StartNew();
            MapLayout map = MapLayout.Map1;
            sw.Stop();
            log.AppendLine($"narrow gaps (session 18): {map.NarrowGaps.x} closed, {map.NarrowGaps.y} opened to 1.25 m, {map.NarrowGaps.z} left");
            NavGrid nav = map.nav;
            int open = 0;
            for (int r = 0; r < nav.rows; r++)
            for (int c = 0; c < nav.cols; c++)
                if (nav.IsOpen(c, r)) open++;
            log.AppendLine($"built in {sw.ElapsedMilliseconds} ms: {map.buildings.Count} buildings, {map.props.Count} props, {map.collision.Count} solids, " +
                           $"{map.lootSpots.Count} loot spots, {map.places.Count} places, nav {open}/{nav.cols * nav.rows} cells open ({100f * open / (nav.cols * nav.rows):0}%)");
            log.AppendLine("places: " + string.Join(", ", map.places.Select(p => p.name)));
            List<Pickup> loot = LootSystem.SpawnInitial(map, 1, CannonSettings.Current);
            log.AppendLine($"initial loot (seed 1): {loot.Count} pickups, guns {loot.Count(p => Items.IsGun(p.type))}, " +
                           string.Join(" ", loot.GroupBy(p => p.type).OrderBy(g => g.Key).Select(g => g.Key + "=" + g.Count())));
            Stopwatch path = Stopwatch.StartNew();
            List<Vector3> pts = new List<Vector3>();
            bool ok = nav.FindPath(new Vector3(-180f, 0f, -180f), new Vector3(180f, 0f, 180f), pts);
            path.Stop();
            log.AppendLine($"path corner to corner: {(ok ? pts.Count + " waypoints" : "NOT FOUND")} in {path.Elapsed.TotalMilliseconds:0.0} ms");
            // Every loot spot at street level should be reachable from the plaza
            int unreachable = 0, street = 0;
            foreach (LootSpot s in map.lootSpots)
            {
                if (s.position.y > 0.1f) continue;
                street++;
                if (!nav.FindPath(new Vector3(0f, 0f, -20f), s.position, pts)) unreachable++;
            }
            log.AppendLine($"street-level loot spots reachable from the plaza: {street - unreachable}/{street}");
        }

        internal static void BotMatch(StringBuilder log, ulong seed)
        {
            CannonSettings cfg = CannonSettings.Current;
            MatchSim sim = new MatchSim(seed, cfg, cfg.offlineLobbySeconds);
            BotDirector bots = new BotDirector(sim);
            MatchRandom names = new MatchRandom(seed);
            for (int i = 0; i < cfg.lobbySize; i++)
            {
                Fighter f = sim.AddFighter(BotNames.Make(ref names), true, BotDirector.PickSkill(ref names, cfg, false));
                bots.Add(f, (BotPersonality)names.Range(0, 4));
            }
            sim.Begin();
            sim.Events.Clear();
            // Session 18: every throwable pickup by kind, and how many of each were taken
            Dictionary<uint, ItemType> throwableIds = sim.Pickups.Values.Where(p => Items.IsThrowable(p.type)).ToDictionary(p => p.id.Value, p => p.type);
            Dictionary<ItemType, int> throwablesTaken = new Dictionary<ItemType, int>();
            int smokes = 0, deckBoards = 0;
            float deckTime = 0f;
            Dictionary<int, float> deckSince = new Dictionary<int, float>();

            int shots = 0, hits = 0, kos = 0, gasKos = 0, blastKos = 0, taken = 0, launches = 0, landings = 0, throws = 0, explosions = 0, heals = 0, respawns = 0;
            float firstLanding = -1f, lastLanding = 0f, firstKo = -1f, firstShot = -1f;
            Dictionary<int, int> koByGun = new Dictionary<int, int>();
            double total = 0, worst = 0;
            int ticks = 0;
            var placements = new List<int>();
            Stopwatch sw = new Stopwatch();
            int limit = (int)sim.SecondsToTicks(9f * 60f);
            MapLayout map = sim.map;
            HashSet<int> ladderBots = new HashSet<int>();
            bool[] wasClimbing = new bool[sim.Fighters.Count], wasMounting = new bool[sim.Fighters.Count];
            int ladderTops = 0, ladderDowns = 0, dances = 0;
            byte[] lastEmote = new byte[sim.Fighters.Count];
            // Session 19: cars broken, and the knockouts in the ticks their blasts went off; bots on skateboards
            int carsSmoking = 0, carsBurning = 0, carsWrecked = 0, carKos = 0, boardOns = 0, boardBails = 0;
            // Session 19, second part: crates and barriers broken, fire patches, flashes
            int broke = 0, fires = 0, flashes = 0;
            float boardTime = 0f, boardTop = 0f;
            HashSet<int> riders = new HashSet<int>();
            bool[] wasRiding = new bool[sim.Fighters.Count];
            while (!sim.Finished && ticks < limit)
            {
                sw.Restart();
                bots.Think();
                sim.Step();
                bots.Observe(sim.Events);
                sw.Stop();
                double ms = sw.Elapsed.TotalMilliseconds;
                total += ms;
                if (ms > worst && ticks > 10) worst = ms;
                ticks++;
                foreach (SimEvent e in sim.Events)
                    switch (e.kind)
                    {
                        case SimEventKind.Shot: shots++; if (firstShot < 0f) firstShot = sim.Time; break;
                        case SimEventKind.Broke: broke++; break;
                        case SimEventKind.Fire: fires++; break;
                        case SimEventKind.Flash: flashes++; break;
                        case SimEventKind.Hit: if ((e.flags & 8) == 0) hits++; break;
                        case SimEventKind.Knockout:
                            kos++;
                            if (firstKo < 0f) firstKo = sim.Time;
                            if (!e.a.IsValid) gasKos++;
                            else if (e.item == 0) blastKos++;
                            koByGun[e.item] = koByGun.TryGetValue(e.item, out int n) ? n + 1 : 1;
                            placements.Add(e.value);
                            break;
                        case SimEventKind.PickupRemoved:
                            if (e.b.IsValid) taken++;
                            if (e.b.IsValid && throwableIds.TryGetValue(e.a.Value, out ItemType tt)) throwablesTaken[tt] = throwablesTaken.TryGetValue(tt, out int tn) ? tn + 1 : 1;
                            break;
                        case SimEventKind.PickupAdded: if (Items.IsThrowable((ItemType)e.item)) throwableIds[e.a.Value] = (ItemType)e.item; break;
                        case SimEventKind.Smoke: smokes++; break;
                        case SimEventKind.Boarded:
                            if (sim.Phase == MatchPhase.Play)
                            {
                                Fighter bf = sim.FighterById(e.a);
                                deckBoards++;
                                if (bf != null && deckSince.TryGetValue(bf.index, out float since)) deckTime += sim.Time - since;
                            }
                            break;
                        case SimEventKind.Launched: launches++; break;
                        case SimEventKind.Landed: landings++; if (firstLanding < 0f) firstLanding = sim.Time; lastLanding = sim.Time; break;
                        case SimEventKind.Thrown: throws++; break;
                        case SimEventKind.Explosion: explosions++; break;
                        case SimEventKind.Healed: heals++; break;
                        case SimEventKind.Respawned:
                            respawns++;
                            Fighter rf = sim.FighterById(e.a);
                            if (rf != null) deckSince[rf.index] = sim.Time;
                            break;
                    }
                bool carBlew = sim.Events.Exists(e => e.kind == SimEventKind.Car && e.item == (byte)CarStage.Wreck);
                foreach (SimEvent e in sim.Events)
                {
                    if (e.kind == SimEventKind.Car)
                    {
                        if (e.item == (byte)CarStage.Smoking) carsSmoking++;
                        else if (e.item == (byte)CarStage.Burning) carsBurning++;
                        else if (e.item == (byte)CarStage.Wreck) carsWrecked++;
                    }
                    else if (carBlew && e.kind == SimEventKind.Knockout && e.item == 0 && e.a.IsValid) carKos++;
                }
                foreach (Fighter f in sim.Fighters)
                {
                    bool riding = f.motion.Has(MotionFlags.Board);
                    if (riding)
                    {
                        riders.Add(f.index);
                        boardTime += sim.dt;
                        boardTop = Mathf.Max(boardTop, new Vector2(f.motion.velocity.x, f.motion.velocity.z).magnitude);
                        if (!wasRiding[f.index]) boardOns++;
                    }
                    else if (wasRiding[f.index] && f.motion.Has(MotionFlags.Flung)) boardBails++;
                    wasRiding[f.index] = riding;
                }
                sim.Events.Clear();
                // Session 14: bots up roof ladders (to pickups, fighters and gunfire up on a roof)
                foreach (Fighter f in sim.Fighters)
                {
                    if (f.motion.Has(MotionFlags.Ladder)) ladderBots.Add(f.index);
                    if (f.motion.Has(MotionFlags.Climbing) && f.motion.ledge > 0f && map.Ladders.Exists(l => Mathf.Abs(l.top - f.motion.ledge) < 0.05f &&
                            Vector2.Distance(new Vector2(l.foot.x, l.foot.z), new Vector2(f.motion.position.x, f.motion.position.z)) < 0.8f) && !wasClimbing[f.index])
                        ladderTops++;
                    wasClimbing[f.index] = f.motion.Has(MotionFlags.Climbing);
                    // Session 17: and down them, over the top from the roof
                    if (f.motion.Has(MotionFlags.LadderTop) && !wasMounting[f.index]) ladderDowns++;
                    wasMounting[f.index] = f.motion.Has(MotionFlags.LadderTop);
                    if (f.emote != 0 && lastEmote[f.index] == 0) dances++;
                    lastEmote[f.index] = f.emote;
                }
            }
            Fighter winner = sim.FighterById(sim.Winner);
            placements.Add(1);
            log.AppendLine($"roof ladders: {ladderBots.Count} bots got on one, {ladderTops} climbs over a ladder's top onto its roof, {ladderDowns} down from a roof; " +
                           $"dances {dances}; the winner {(winner != null && winner.emote != 0 ? "danced emote " + winner.emote + " at the end" : "did not dance (" + (winner != null ? winner.mode.ToString() : "none") + ")")}");
            // A brawl places everyone by score at the end; the battle royale by order of knockout
            bool placementsOk = sim.Brawl
                ? sim.Fighters.Select(f => f.placement).Distinct().Count() == sim.Fighters.Count && sim.Fighters.Max(f => f.placement) == cfg.lobbySize
                : placements.Distinct().Count() == placements.Count && placements.Max() == cfg.lobbySize;
            log.AppendLine($"seed {seed:x}: {(sim.Finished ? "finished" : "NOT FINISHED")} after {sim.Time / 60f:0.0} min sim ({ticks} ticks), " +
                           $"match clock {sim.MatchClock / 60f:0.0} min, winner {(winner != null ? winner.name + " (" + winner.skill + ", " + winner.knockouts + " KO)" : "none")}");
            log.AppendLine($"launches {launches}, landings {landings} (first {firstLanding:0.0} s, last {lastLanding:0.0} s), pickups taken {taken}, first shot {firstShot:0.0} s");
            log.AppendLine($"shots {shots}, hits {hits}, throws {throws}, explosions {explosions}, heals/vests {heals}");
            log.AppendLine($"knockouts {kos} (first at {firstKo:0.0} s; gas {gasKos}, blasts/fists {blastKos}; by gun: " +
                           string.Join(", ", koByGun.OrderBy(k => k.Key).Select(k => (k.Key == 0 ? "none" : ((GunKind)k.Key).ToString()) + " " + k.Value)) + ")");
            log.AppendLine($"placements 1..{cfg.lobbySize} each once: {placementsOk}");
            if (sim.Brawl)
                log.AppendLine($"brawl ({cfg.brawlSeconds:0} s): respawns {respawns}, top scores " +
                               string.Join(" ", sim.Fighters.OrderBy(f => f.placement).Take(5).Select(f => f.knockouts + "/" + f.deaths)) + " (knockouts/knocked out)");
            int armed = sim.Fighters.Count(f => f.guns.Any(g => g.kind != GunKind.None) || !f.Alive);
            log.AppendLine($"respawns on the deck (session 18, respawnOnDeck {cfg.respawnOnDeck}): climbed into a cannon mid-match {deckBoards} times, {(deckBoards > 0 ? deckTime / deckBoards : 0f):0.0} s on the deck on average");
            log.AppendLine("throwable pickups taken: " + (throwablesTaken.Count == 0 ? "none" : string.Join(", ", throwablesTaken.OrderBy(k => k.Key).Select(k => k.Key + " " + k.Value))) + $"; smoke clouds {smokes}");
            log.AppendLine($"fighters who ever held a gun at the end or were knocked out: {armed}/{sim.Fighters.Count}");
            log.AppendLine($"breakables (session 19): {broke} crates and barriers broken; fire patches {fires}; flashes {flashes}");
            log.AppendLine($"cars (session 19, {sim.Cars.Count} breakable): {carsSmoking} smoking, {carsBurning} caught fire, {carsWrecked} blown up; " +
                           $"{carKos} knockouts by blasts in a tick a car blew up");
            log.AppendLine($"skateboards (session 19): {riders.Count} bots rode, got on {boardOns} times, {boardTime:0} s on boards in all, top speed {boardTop:0.0} m/s, " +
                           $"thrown off {boardBails} times (a crash or a blast)");
            log.AppendLine($"cost: {total / Math.Max(1, ticks):0.000} ms per tick average (bots + rules), worst {worst:0.00} ms (editor, Mono)");
        }

        /// <summary>
        /// A scripted player among the bots: it walks to its cannon and climbs in, fires at the plaza, then picks up a
        /// gun and shoots the nearest fighter in sight. The same seeds run under session 8's rules (16 fighters, bots
        /// never sent to the player) and the current settings (owner, 2026-12-02: 24 fighters, bots come to the player
        /// after 30 s), on a copy of the settings, so the asset is untouched.
        /// </summary>
        private static void PlayerMatches(StringBuilder log)
        {
            // Session 10's bots against session 11's (owner, 2026-12-02: enemies still too strong; shot from behind
            // buildings): bot damage at players, their aim at players, the shooters per player and fair sight past buildings
            CannonSettings now = CannonSettings.Current;
            CannonSettings before = UnityEngine.Object.Instantiate(now);
            before.botDamageToPlayers = new Vector2(0.4f, 0.75f);
            before.botAimAtPlayers = 1f;
            before.botShootersPerPlayer = 0;
            before.fairSightBuildings = false;
            ulong[] seeds = { 0xA11CEUL, 0xB0B0UL, 0xC4FEUL, 0xD00DUL, 0xE66UL, 0xF00DUL, 0x5EEDUL, 0x1CEUL };
            foreach (ulong seed in seeds)
            {
                PlayerMatch(log, seed, before, "before");
                PlayerMatch(log, seed, now, "now   ");
            }
            UnityEngine.Object.DestroyImmediate(before);
        }

        private static void PlayerMatch(StringBuilder log, ulong seed, CannonSettings cfg, string label)
        {
            MatchSim sim = new MatchSim(seed, cfg, cfg.offlineLobbySeconds);
            BotDirector bots = new BotDirector(sim);
            MatchRandom names = new MatchRandom(seed);
            Fighter me = sim.AddFighter("Probe", false, BotSkill.Regular);
            // What the isometric camera shows round the fighter (fair sight), as the game would report it
            me.view = IsoView(cfg);
            Vector3 wanderTo = new Vector3(0f, 0f, 20f);
            float wanderUntil = 0f;
            int myKnockouts = 0;
            for (int i = 1; i < cfg.lobbySize; i++)
            {
                Fighter f = sim.AddFighter(BotNames.Make(ref names), true, BotDirector.PickSkill(ref names, cfg, false));
                bots.Add(f, (BotPersonality)names.Range(0, 4));
            }
            sim.Begin();
            sim.Events.Clear();
            int seq = 0, ticks = 0, boardedSelf = 0, kos = 0;
            float boardedAt = -1f, launchAt = -1f, firstLanding = -1f, firstHit = -1f, firstKo = -1f;
            float damage30 = 0f, damage60 = 0f, damageAll = 0f, lifeSum = 0f, lastLanding = -1f;
            int lives = 0, groundTicks = 0;
            // From 30 s after the launch, on foot: ticks with someone on the probe's screen, and fighters within 25 m
            int footTicks = 0, companyTicks = 0, nearSum = 0;
            int limit = (int)sim.SecondsToTicks(9f * 60f);
            while (!sim.Finished && ticks < limit)
            {
                if (me.mode == FighterMode.Ground && sim.Phase == MatchPhase.Play) groundTicks++;
                if (me.mode == FighterMode.Ground && sim.Phase == MatchPhase.Play && sim.SinceLaunch >= 30f)
                {
                    footTicks++;
                    bool company = false;
                    foreach (Fighter o in sim.Fighters)
                    {
                        if (o == me || !o.Damageable) continue;
                        if (me.OnScreen(o.Position, cfg)) company = true;
                        if (Vector3.Distance(o.Position, me.Position) < 25f) nearSum++;
                    }
                    if (company) companyTicks++;
                }
                seq++;
                FighterInput input = new FighterInput { seq = (uint)seq, viewTick = (ushort)sim.Tick };
                switch (me.mode)
                {
                    case FighterMode.Deck:
                    {
                        // Up to the breech of the cannon kept for it, then Use
                        Vector3 spot = sim.map.cannons[me.cannon] + new Vector3(0f, 0f, -1.9f), go = spot - me.Position;
                        go.y = 0f;
                        if (go.magnitude > 0.35f) input.SetMove(new Vector2(go.x, go.z).normalized);
                        if ((seq & 1) == 0 && new Vector2(sim.map.cannons[me.cannon].x - me.Position.x, sim.map.cannons[me.cannon].z - me.Position.z).magnitude < cfg.boardRange)
                            input.buttons |= InputButtons.Use;
                        break;
                    }
                    case FighterMode.Cannon:
                        input.SetTarget(new Vector3(0f, 0f, 20f));
                        if (sim.Phase != MatchPhase.Lobby && (seq % 30) == 0) input.buttons |= InputButtons.Fire;
                        break;
                    case FighterMode.Ground:
                        PlayLikeAPlayer(sim, me, ref input, ref wanderTo, ref wanderUntil);
                        break;
                }
                me.input = input;
                me.lastSeq = input.seq;
                bots.Think();
                sim.Step();
                bots.Observe(sim.Events);
                ticks++;
                foreach (SimEvent e in sim.Events)
                    switch (e.kind)
                    {
                        case SimEventKind.Boarded:
                            if (e.a == me.id) boardedAt = sim.Time;
                            else boardedSelf++;
                            break;
                        case SimEventKind.Phase:
                            if ((MatchPhase)e.value == MatchPhase.Launch) launchAt = sim.Time;
                            break;
                        case SimEventKind.Landed:
                            if (e.a != me.id) break;
                            lastLanding = sim.Time;
                            if (firstLanding < 0f) firstLanding = sim.Time;
                            break;
                        case SimEventKind.Hit:
                            if (e.b != me.id || firstLanding < 0f) break;
                            if (firstHit < 0f) firstHit = sim.Time;
                            damageAll += e.value;
                            if (sim.Time - firstLanding < 30f) damage30 += e.value;
                            if (sim.Time - firstLanding < 60f) damage60 += e.value;
                            break;
                        case SimEventKind.Knockout:
                            if (e.a == me.id && e.b != me.id) myKnockouts++;
                            if (e.b != me.id) break;
                            kos++;
                            if (firstKo < 0f) firstKo = sim.Time;
                            if (lastLanding >= 0f) { lifeSum += sim.Time - lastLanding; lives++; }
                            break;
                    }
                sim.Events.Clear();
            }
            log.AppendLine($"{label} seed {seed:x}: deck {launchAt:0.0} s (probe climbed in at {boardedAt:0.0} s, {boardedSelf} bots by themselves), " +
                           $"landed {firstLanding - launchAt:0.0} s after the launch; first hit taken {(firstHit >= 0f ? (firstHit - firstLanding).ToString("0.0") + " s" : "never")} after landing, " +
                           $"damage taken in the first 30 s {damage30:0} and 60 s {damage60:0} (health {cfg.maxHealth:0}), " +
                           $"{damageAll / Mathf.Max(1f / 60f, groundTicks / (float)sim.SecondsToTicks(60f)):0} a minute on foot over the match; " +
                           $"knocked out {kos}x (first {(firstKo >= 0f ? (firstKo - firstLanding).ToString("0.0") + " s after landing" : "never")}, " +
                           $"mean life {(lives > 0 ? lifeSum / lives : 0f):0.0} s); its own knockouts {myKnockouts}, rank {me.placement} of {sim.Fighters.Count}; " +
                           $"after 30 s on foot someone on its screen {100f * companyTicks / Mathf.Max(1, footTicks):0}% of the time, {(float)nearSum / Mathf.Max(1, footTicks):0.00} fighters within 25 m on average; match {(sim.Finished ? "finished" : "NOT FINISHED")}");
        }

        /// <summary>
        /// The probe's player on foot, roughly as a person plays: to the nearest gun while unarmed, then shooting the
        /// nearest fighter it can see within its gun's reach (bots hear it and come), otherwise roaming loot spots.
        /// </summary>
        private static void PlayLikeAPlayer(MatchSim sim, Fighter me, ref FighterInput input, ref Vector3 wanderTo, ref float wanderUntil)
        {
            CannonSettings cfg = sim.cfg;
            int slot = -1;
            for (int i = 0; i < Fighter.Slots; i++)
            {
                GunStats g = cfg.Gun(me.guns[i].kind);
                if (g != null && (me.guns[i].mag > 0 || me.ammo[(int)g.ammo] > 0)) { slot = i; break; }
            }
            Vector3 goal = wanderTo;
            if (slot < 0)
            {
                // Unarmed: the nearest gun lying about
                float best = 45f;
                foreach (Pickup p in sim.Pickups.Values)
                {
                    if (!Items.IsGun(p.type)) continue;
                    float d = Vector3.Distance(p.position, me.Position);
                    if (d < best) { best = d; goal = p.position; }
                }
            }
            else
            {
                input.slot = (byte)slot;
                GunStats gun = cfg.Gun(me.guns[slot].kind);
                Fighter target = null;
                float best = Mathf.Min(gun.range, 22f);
                foreach (Fighter o in sim.Fighters)
                {
                    if (o == me || !o.Damageable) continue;
                    float d = Vector3.Distance(o.Position, me.Position);
                    if (d > best || !sim.map.collision.LineClear(me.Position + Vector3.up * 1.4f, o.Position + Vector3.up * 1.2f, SolidFlags.Sight)) continue;
                    best = d;
                    target = o;
                }
                if (target != null)
                {
                    Vector3 to = target.Position - me.Position;
                    input.SetYaw(FighterInput.DirectionToYaw(to));
                    input.buttons |= InputButtons.Fire;
                    // A little sideways while shooting
                    Vector3 side = new Vector3(to.z, 0f, -to.x).normalized * (Mathf.Sin(sim.Time * 1.3f) > 0f ? 0.6f : -0.6f);
                    input.SetMove(new Vector2(side.x, side.z));
                    return;
                }
            }
            if (sim.Time > wanderUntil || Vector3.Distance(goal, me.Position) < 3f)
            {
                LootSpot s = sim.map.lootSpots[(int)(sim.Tick * 2654435761u % (uint)sim.map.lootSpots.Count)];
                if (Vector3.Distance(s.position, me.Position) < 70f) wanderTo = s.position;
                wanderUntil = sim.Time + 10f;
            }
            Vector3 go = goal - me.Position;
            go.y = 0f;
            if (go.magnitude > 0.5f)
            {
                input.SetMove(new Vector2(go.x, go.z).normalized);
                input.SetYaw(FighterInput.DirectionToYaw(go));
            }
            if ((sim.Tick % 45) == 0) input.buttons |= InputButtons.Jump;
        }

        /// <summary>The isometric camera's view round the fighter's feet at chest height, as FollowCamera.ScreenOutline reports it (landscape).</summary>
        private static Vector2[] IsoView(CannonSettings cfg)
        {
            Vector2[] corners = new Vector2[4];
            cfg.Rig(ViewMode.Isometric).Outline(16f / 9f, cfg.viewMargin, corners);
            return corners;
        }

        private static void NetLoop(StringBuilder log)
        {
            LocalBackend backend = new LocalBackend { LatencyMs = 120f, JitterMs = 20f, LossPercent = 5f };
            backend.CreateRoom(new RoomOptions(), r => { }, e => { });
            NetSession session = new NetSession(backend, true);
            MatchClient client = session.Client;
            MatchHost host = session.Host;
            session.Pump(0f);
            client.Hello("probe", "Probe", false);
            const float frame = 1f / 60f;
            float tick = 1f / CannonSettings.Current.simTickRate;
            float acc = 0f, t = 0f;
            bool started = false, landed = false;
            int snaps = 0, events = 0, frames = 0, corrections = 0, fireTicks = 0;
            uint lastTick = 0;
            float corrSum = 0f, corrMax = 0f, lastCorr = -1f, landedAt = -1f;
            float deckSum = 0f, deckMax = 0f, lastDeckCorr = -1f, boardedAt = -1f;
            int deckCorrections = 0, deckSeen = 0, deckShoves = 0;
            float shovedAt = -9f, shoveCorrMax = 0f;
            int seq = 0;
            float slowAt = -1f, caughtAt = -1f, slowBehind = 0f, slowRate = 9f;
            while (t < 70f)
            {
                session.Pump(frame);
                if (!started && host.Players > 0)
                {
                    host.StartMatch(0x5EEDUL, 6f);
                    started = true;
                }
                acc += frame;
                while (acc >= tick)
                {
                    acc -= tick;
                    if (client.InMatch && client.HasSnapshot && client.MyIndex >= 0 && client.MyIndex < client.FighterCount)
                    {
                        FighterInput input = new FighterInput();
                        SnapFighter me = client.Fighters[client.MyIndex];
                        seq++;
                        if (me.mode == FighterMode.Cannon)
                        {
                            input.SetTarget(new Vector3(-90f, 0f, -90f));
                            if (seq % 40 == 0) input.buttons |= InputButtons.Fire;
                            if (boardedAt < 0f) boardedAt = t;
                        }
                        else if (me.mode == FighterMode.Deck && t > 3f)
                        {
                            // After a walk about the deck, up to the cannon kept for it and in
                            Vector3 cannon = MapLayout.Map1.cannons[me.cannon], go = cannon + new Vector3(0f, 0f, -1.9f) - me.position;
                            go.y = 0f;
                            if (go.magnitude > 0.35f) input.SetMove(new Vector2(go.x, go.z).normalized);
                            if (seq % 2 == 0 && new Vector2(cannon.x - me.position.x, cannon.z - me.position.z).magnitude < CannonSettings.Current.boardRange)
                                input.buttons |= InputButtons.Use;
                        }
                        else
                        {
                            float a = t * 0.8f;
                            input.SetMove(new Vector2(Mathf.Sin(a), Mathf.Cos(a)));
                            input.SetYaw(a * 40f);
                            if ((int)t % 3 == 0 && me.mode == FighterMode.Ground) { input.buttons |= InputButtons.Fire; fireTicks++; }
                            if (seq % 90 == 0) input.buttons |= InputButtons.Jump;
                        }
                        client.SendInput(input);
                    }
                    host.Tick(tick);
                }
                client.Update(frame);
                // Session 14: the kill cam's slow motion at 50 s: how far the drawn world falls behind, its slowest pace,
                // and when it has caught up with the live view again
                if (t >= 50f && slowAt < 0f)
                {
                    client.SlowMotion(CannonSettings.Current.killCamSlowSeconds, CannonSettings.Current.killCamSlow);
                    slowAt = t;
                }
                if (slowAt >= 0f && caughtAt < 0f)
                {
                    float behind = client.LiveRenderTick - client.RenderTick;
                    slowBehind = Mathf.Max(slowBehind, behind);
                    if (t < slowAt + CannonSettings.Current.killCamSlowSeconds - 0.4f) slowRate = Mathf.Min(slowRate, client.ViewRate);
                    if (t > slowAt + CannonSettings.Current.killCamSlowSeconds && behind < 0.05f) caughtAt = t;
                }
                events += client.Events.Count;
                // Session 17: a bot's friendly shove on the deck (a punch) moves the player where the prediction cannot know
                foreach (SimEvent e in client.Events)
                    if (e.kind == SimEventKind.Punch && e.b == client.MyId && client.MyIndex >= 0 && client.MyIndex < client.FighterCount &&
                        client.Fighters[client.MyIndex].mode == FighterMode.Deck) { deckShoves++; shovedAt = t; }
                client.Events.Clear();
                if (client.LatestTick != lastTick) { snaps++; lastTick = client.LatestTick; }
                if (client.InMatch && client.MyIndex >= 0 && client.MyIndex < client.FighterCount && client.Fighters[client.MyIndex].mode == FighterMode.Ground)
                {
                    if (!landed) { landed = true; landedAt = t; }
                    if (client.LastCorrection != lastCorr)
                    {
                        lastCorr = client.LastCorrection;
                        corrections++;
                        corrSum += lastCorr;
                        corrMax = Mathf.Max(corrMax, lastCorr);
                    }
                }
                // The deck is predicted too (owner, 2026-12-02: the walk to the cannon jittered); the first
                // correction is the snap to the starting spot, so it is left out
                else if (client.InMatch && client.HasSnapshot && client.MyIndex >= 0 && client.MyIndex < client.FighterCount &&
                         client.Fighters[client.MyIndex].mode == FighterMode.Deck && client.LastCorrection != lastDeckCorr)
                {
                    lastDeckCorr = client.LastCorrection;
                    if (deckSeen++ > 0)
                    {
                        deckCorrections++;
                        deckSum += lastDeckCorr;
                        deckMax = Mathf.Max(deckMax, lastDeckCorr);
                        if (t - shovedAt < 1f) shoveCorrMax = Mathf.Max(shoveCorrMax, lastDeckCorr);
                    }
                }
                t += frame;
                frames++;
            }
            log.AppendLine($"Local backend 120 ms round trip, ±20 ms jitter, 5% loss; 70 s at 60 fps: in match {client.InMatch}, " +
                           $"snapshots {snaps} ({snaps / 70f:0.0}/s), events {events}, unreliable dropped {backend.Dropped}");
            log.AppendLine($"slow motion ({CannonSettings.Current.killCamSlowSeconds} s at {CannonSettings.Current.killCamSlow}): the drawn world ran at {slowRate:0.00} of real time, " +
                           $"fell {slowBehind / client.TickRate:0.00} s behind, " + (caughtAt > 0f ? $"caught up {caughtAt - slowAt:0.00} s after it began" : "DID NOT catch up"));
            log.AppendLine($"on the deck: prediction corrections {deckCorrections}, mean {(deckCorrections > 0 ? deckSum / deckCorrections : 0f):0.000} m, max {deckMax:0.000} m; climbed into a cannon at {boardedAt:0.0} s; " +
                           $"shoved by bots {deckShoves} times, largest correction within 1 s of a shove {shoveCorrMax:0.000} m");
            log.AppendLine($"landed at {landedAt:0.0} s; prediction corrections on foot: {corrections}, mean {(corrections > 0 ? corrSum / corrections : 0f):0.000} m, max {corrMax:0.000} m (fire held {fireTicks} ticks)");
            log.AppendLine($"host upload to this player: {host.BytesPerSecond / 1024f:0.0} KB/s (last second), phase {client.Phase}, alive {client.Alive}");
        }

        /// <summary>
        /// The motor's parkour on Map 1: a run and jump at a container (wall climb, hang, pull-up, standing on top),
        /// and a jump alongside a building wall at sprint (wall run, how far along the wall).
        /// </summary>
        /// <summary>
        /// Off the roofs (owner, 2026-12-02: walking off a roof, the fighter does not fall for a second or two): from the
        /// middle of every roof a fighter can stand on, runs (and sprints) in 8 directions, holding the stick, and times
        /// from the moment the body is wholly past the roof's edge to the moment it has dropped 0.3 m, with the parkour
        /// states seen on the way.
        /// </summary>
        internal static void RoofEdges(StringBuilder log)
        {
            MapLayout map = MapLayout.Map1;
            CannonSettings cfg = CannonSettings.Current;
            const float dt = 1f / 30f;
            int runs = 0, late = 0, stuck = 0;
            float worst = 0f, sum = 0f;
            MotionFlags seenAll = MotionFlags.None;
            string worstAt = "";
            List<string> examples = new List<string>();
            foreach (Building b in map.buildings)
            {
                Vector3 c = (b.min + b.max) * 0.5f;
                if (b.max.y < 4f || Mathf.Abs(map.collision.GroundHeight(c.x, c.z, 0.3f, b.max.y + 0.1f) - b.max.y) > 0.01f) continue;
                for (int k = 0; k < 16; k++)
                {
                    float a = (k % 8) * 45f;
                    bool sprint = k >= 8;
                    Vector3 dir = FighterInput.YawToDirection(a);
                    FighterMotion m = new FighterMotion { position = new Vector3(c.x, b.max.y, c.z), flags = MotionFlags.Grounded };
                    FighterInput input = new FighterInput();
                    input.SetMove(new Vector2(dir.x, dir.z));
                    input.SetYaw(a);
                    if (sprint) input.buttons = InputButtons.Sprint;
                    float past = -1f, dropped = -1f;
                    bool neighbour = false;
                    MotionFlags seen = MotionFlags.None;
                    for (int t = 0; t < 300 && dropped < 0f && !neighbour; t++)
                    {
                        FighterMotor.Step(ref m, input, map.collision, dt, cfg, true, true);
                        if (past >= 0f) seen |= m.flags;
                        Vector3 p = m.position;
                        float r = cfg.fighterRadius;
                        bool off = p.x + r < b.min.x || p.x - r > b.max.x || p.z + r < b.min.z || p.z - r > b.max.z;
                        if (off && past < 0f) past = (t + 1) * dt;
                        if (past >= 0f && p.y < b.max.y - 0.3f) dropped = (t + 1) * dt;
                        // Straight onto a neighbour's roof at the same height: no drop to time
                        if (past >= 0f && m.Has(MotionFlags.Grounded) && map.collision.GroundHeight(p.x, p.z, r * 0.6f, p.y + 0.1f) > b.max.y - 0.3f) neighbour = true;
                    }
                    if (past < 0f || neighbour) continue;
                    runs++;
                    seenAll |= seen;
                    float delay = dropped >= 0f ? dropped - past : 99f;
                    if (dropped < 0f) stuck++;
                    sum += Mathf.Min(delay, 10f);
                    if (delay > 0.4f)
                    {
                        late++;
                        if (examples.Count < 8)
                            examples.Add($"({c.x:0}, {c.z:0}) {b.max.y:0} m high, heading {a:0}{(sprint ? " sprinting" : "")}: " +
                                         $"{(dropped >= 0f ? delay.ToString("0.00") + " s" : "never dropped")}, states {seen & (MotionFlags.OnWall | MotionFlags.Grounded)}, feet {m.position.y:0.0} m");
                    }
                    if (delay > worst) { worst = delay; worstAt = $"({c.x:0}, {c.z:0}) heading {a:0}"; }
                }
            }
            log.AppendLine($"{runs} runs off roofs: drop starts {sum / Mathf.Max(1, runs):0.00} s after the body clears the edge on average, worst {worst:0.00} s at {worstAt}; " +
                           $"{late} later than 0.4 s, {stuck} never dropped; parkour states seen {seenAll & MotionFlags.OnWall}");
            foreach (string e in examples) log.AppendLine("   " + e);
        }

        /// <summary>
        /// How the city kit's buildings fill the box they are fitted to (session 11): the footprint of their walls
        /// (above the sunk plinth) and of their roof (the top 2 m) against the whole bounds the fit stretches to the
        /// collision box, per side, in the piece's metres. A wall set in from the bounds is collision with nothing
        /// drawn round it; a roof lower than the top is a floor in the air.
        /// </summary>
        private static void KitRoofs(StringBuilder log)
        {
            CityKit kit = CityKit.Current;
            if (kit == null) { log.AppendLine("no city kit"); return; }
            foreach (List<CityKit.Piece> list in new[] { kit.buildings, kit.tallBuildings })
            foreach (CityKit.Piece p in list)
            {
                if (p == null || p.prefab == null) continue;
                GameObject go = UnityEngine.Object.Instantiate(p.prefab);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                go.transform.localScale = Vector3.one * p.scale;
                Vector3 lo = Vector3.one * 1e9f, hi = -lo;
                List<Vector3> verts = new List<Vector3>(4096);
                foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>())
                {
                    Mesh mesh = mf.sharedMesh;
                    if (mesh == null || !mesh.isReadable) continue;
                    Matrix4x4 w = mf.transform.localToWorldMatrix;
                    foreach (Vector3 v in mesh.vertices)
                    {
                        Vector3 q = w.MultiplyPoint3x4(v);
                        verts.Add(q);
                        lo = Vector3.Min(lo, q);
                        hi = Vector3.Max(hi, q);
                    }
                }
                UnityEngine.Object.DestroyImmediate(go);
                if (verts.Count == 0) { log.AppendLine($"{p.prefab.name}: no readable mesh"); continue; }
                float cut = lo.y + p.sink + 0.3f, roof = hi.y - 2f;
                Vector3 wlo = Vector3.one * 1e9f, whi = -wlo, rlo = wlo, rhi = whi;
                foreach (Vector3 q in verts)
                {
                    if (q.y > cut) { wlo = Vector3.Min(wlo, q); whi = Vector3.Max(whi, q); }
                    if (q.y > roof) { rlo = Vector3.Min(rlo, q); rhi = Vector3.Max(rhi, q); }
                }
                log.AppendLine($"{p.prefab.name}: bounds {hi.x - lo.x:0.0} x {hi.y - lo.y:0.0} x {hi.z - lo.z:0.0} m (sink {p.sink:0.0}); " +
                               $"walls in from the bounds -x {wlo.x - lo.x:0.0} +x {hi.x - whi.x:0.0} -z {wlo.z - lo.z:0.0} +z {hi.z - whi.z:0.0}; " +
                               $"top 2 m covers {rhi.x - rlo.x:0.0} x {rhi.z - rlo.z:0.0} of the walls' {whi.x - wlo.x:0.0} x {whi.z - wlo.z:0.0}; " +
                               $"main roof {p.roof:0.0} m (flat {p.flat:0.00}, raised {p.raised:0.00}): " +
                               (p.roof <= 0f ? "not measured" : p.flat >= CannonSettings.Current.kitRoofFlat && p.raised <= CannonSettings.Current.kitRoofRaised ? "dresses the city" : "left out"));
            }
        }

        /// <summary>
        /// The skateboard on the motor alone (session 19): getting on, pushing up to speed, a carve round to the east,
        /// gliding, braking, getting off by firing, and riding into a wall at full speed.
        /// </summary>
        internal static void Skateboard(StringBuilder log)
        {
            CannonSettings cfg = CannonSettings.Current;
            MapCollision map = MapLayout.Map1.collision;
            float dt = 1f / Mathf.Max(10, cfg.simTickRate);
            FighterMotion m = new FighterMotion { position = new Vector3(-45f, 0f, -209f), flags = MotionFlags.Grounded };
            void Run(float seconds, Vector2 stick, InputButtons buttons, InputButtons once = InputButtons.None)
            {
                for (int i = 0, n = Mathf.Max(1, Mathf.RoundToInt(seconds / dt)); i < n; i++)
                {
                    FighterInput input = new FighterInput { buttons = buttons | (i == 0 ? once : InputButtons.None) };
                    input.SetMove(stick);
                    FighterMotor.Step(ref m, input, map, dt, cfg, true, true, 1f, true);
                }
            }
            float Speed() => new Vector2(m.velocity.x, m.velocity.z).magnitude;
            Run(0.1f, Vector2.zero, InputButtons.None, InputButtons.Board);
            bool on = m.Has(MotionFlags.Board);
            Vector3 start = m.position;
            Run(1f, Vector2.up, InputButtons.None);
            float s1 = Speed();
            Run(1f, Vector2.up, InputButtons.None);
            float s2 = Speed();
            Run(1f, Vector2.up, InputButtons.None);
            float s3 = Speed(), d3 = Vector3.Distance(start, m.position);
            // Carve to the east: how long until the board heads within 10 degrees of it, and how far north it ran on
            Vector3 before = m.position;
            float turned = -1f;
            for (int i = 0; i < 90 && turned < 0f; i++)
            {
                Run(dt, Vector2.right, InputButtons.None);
                if (Vector3.Angle(new Vector3(m.velocity.x, 0f, m.velocity.z), Vector3.right) < 10f) turned = (i + 1) * dt;
            }
            float wide = m.position.z - before.z;
            Run(2f, Vector2.zero, InputButtons.None);
            float glide = Speed();
            Run(0.5f, Vector2.right, InputButtons.None);
            Run(0.5f, Vector2.left, InputButtons.None);
            float braked = Speed();
            Run(dt, Vector2.zero, InputButtons.Fire);
            bool offByFire = !m.Has(MotionFlags.Board);
            log.AppendLine($"on: {on}; speed after 1/2/3 s {s1:0.0}/{s2:0.0}/{s3:0.0} m/s (boardSpeed {cfg.boardSpeed}), {d3:0.0} m in 3 s (a sprint covers {cfg.sprintSpeed * 3f:0.0}); " +
                           $"carve to the east in {turned:0.00} s, running on {wide:0.0} m; after a 2 s glide {glide:0.0} m/s; braked to {braked:0.0} m/s in 0.5 s; off by firing: {offByFire}");

            // Into a wall at full speed: a building whose south face has open street in front
            string crash = "no wall found";
            foreach (Building b in MapLayout.Map1.buildings)
            {
                Vector3 p0 = new Vector3((b.min.x + b.max.x) * 0.5f, 0f, b.min.z - 16f);
                bool clear = true;
                for (float z = p0.z; z < b.min.z - 1f && clear; z += 1f) clear = !map.Blocked(new Vector3(p0.x, 0f, z), cfg.fighterRadius + 0.4f, 1.8f, cfg.stepHeight);
                if (!clear || map.GroundHeight(p0.x, p0.z, 0.3f, 1f) > 0.1f) continue;
                m = new FighterMotion { position = p0, flags = MotionFlags.Grounded };
                Run(dt, Vector2.zero, InputButtons.None, InputButtons.Board);
                float hit = -1f, at = 0f;
                for (int i = 0; i < 150 && hit < 0f; i++)
                {
                    at = Speed();
                    Run(dt, Vector2.up, InputButtons.None);
                    if (!m.Has(MotionFlags.Board)) hit = (i + 1) * dt;
                }
                crash = hit < 0f ? $"still riding after 5 s against the wall at z {b.min.z:0}" :
                    $"thrown off at {at:0.0} m/s {hit:0.00} s after setting off (flung {m.Has(MotionFlags.Flung)}), {b.min.z - m.position.z:0.0} m short of the wall";
                break;
            }
            log.AppendLine("crash: " + crash);
        }

        internal static void Parkour(StringBuilder log)
        {
            MapLayout map = MapLayout.Map1;
            CannonSettings cfg = CannonSettings.Current;
            const float dt = 1f / 30f;

            // Into a container: approach from 3 m, holding forward and jump
            // A container with nothing stacked on it (a fighter has to fit on top)
            int boxAt = map.props.FindIndex(pr => pr.kind == PropKind.Container && pr.min.y < 0.1f &&
                !map.collision.Blocked(new Vector3((pr.min.x + pr.max.x) * 0.5f, pr.max.y, (pr.min.z + pr.max.z) * 0.5f), cfg.fighterRadius, 1.7f, 0.05f) &&
                !map.collision.Blocked(new Vector3((pr.min.x + pr.max.x) * 0.5f, 0f, pr.min.z - 4f), cfg.fighterRadius, 1.7f, 0.3f));
            if (boxAt < 0) log.AppendLine("no container on the map");
            else
            {
                Prop box = map.props[boxAt];
                Vector3 c = (box.min + box.max) * 0.5f;
                FighterMotion m = new FighterMotion { position = new Vector3(c.x, 0f, box.min.z - 4f), flags = MotionFlags.Grounded };
                FighterInput input = new FighterInput();
                input.SetMove(Vector2.up);
                MotionFlags seen = MotionFlags.None;
                int ticks = 0;
                for (; ticks < 150; ticks++)
                {
                    // Run at it, press jump a metre from the wall and hold it
                    if (box.min.z - m.position.z < 1.4f) input.buttons = InputButtons.Jump;
                    FighterMotor.Step(ref m, input, map.collision, dt, cfg, true, true);
                    seen |= m.flags;
                    if (m.Has(MotionFlags.Grounded) && m.position.y > box.max.y - 0.05f) break;
                }
                log.AppendLine($"container {box.max.y - box.min.y:0.0} m high: states {seen & (MotionFlags.OnWall)}, " +
                               (m.position.y > box.max.y - 0.05f ? $"standing on top after {ticks * dt:0.00} s" : $"NOT on top (feet {m.position.y:0.00} m)"));
            }

            // Along a building: the first one with a long south wall on a street, 0.6 m off it, sprinting east
            int bAt = map.buildings.FindIndex(x => x.max.x - x.min.x > 20f && x.style != BuildingStyle.Unfinished);
            if (bAt >= 0)
            {
                Building b = map.buildings[bAt];
                FighterMotion m = new FighterMotion { position = new Vector3(b.min.x + 2f, 0f, b.min.z - cfg.fighterRadius - 0.15f), flags = MotionFlags.Grounded };
                FighterInput input = new FighterInput();
                input.SetMove(Vector2.right);
                input.buttons = InputButtons.Sprint;
                for (int i = 0; i < 20; i++) FighterMotor.Step(ref m, input, map.collision, dt, cfg, true, true);
                input.buttons |= InputButtons.Jump;
                float startX = 0f, endX = 0f, peak = 0f;
                bool ran = false;
                for (int i = 0; i < 90; i++)
                {
                    FighterMotor.Step(ref m, input, map.collision, dt, cfg, true, true);
                    if (m.Has(MotionFlags.WallRun))
                    {
                        if (!ran) startX = m.position.x;
                        ran = true;
                        endX = m.position.x;
                        peak = Mathf.Max(peak, m.position.y);
                    }
                    if (m.Has(MotionFlags.Grounded) && i > 5) break;
                }
                log.AppendLine(ran ? $"wall run along a building: {endX - startX:0.0} m, up to {peak:0.0} m off the street" : "wall run: DID NOT START");
            }

            // Roof ladders (session 13): walk at every one from 2 m out and keep pushing: on, up, over the top onto the
            // roof; then the first one again, down it from halfway and off at the foot, and jumping off
            int up = 0, worst = 0;
            float slowest = 0f;
            foreach (Ladder l in map.Ladders)
            {
                Vector3 wd = FighterMotion.WallDir(l.side);
                FighterMotion m = new FighterMotion { position = l.foot - wd * 2f, flags = MotionFlags.Grounded };
                FighterInput input = new FighterInput();
                input.SetMove(new Vector2(wd.x, wd.z));
                int ticks = 0;
                bool climbed = false;
                for (; ticks < 30 * 20; ticks++)
                {
                    FighterMotor.Step(ref m, input, map.collision, dt, cfg, true, true);
                    climbed |= m.Has(MotionFlags.Ladder);
                    if (m.Has(MotionFlags.Grounded) && m.position.y > l.top - 0.05f) break;
                }
                if (climbed && m.position.y > l.top - 0.05f)
                {
                    up++;
                    slowest = Mathf.Max(slowest, ticks * dt);
                }
                else worst++;
            }
            log.AppendLine($"roof ladders: {map.Ladders.Count}, {up} climbed onto the roof (slowest {slowest:0.0} s), {worst} not");

            // Session 14: down every one from its roof (walking over the edge from 1.5 m in, and keep pulling away from the
            // wall: turned round onto the rungs, down to the street), and up every one as a bot does (no parkour: Use at the foot)
            int downs = 0, botUps = 0;
            float slowestDown = 0f;
            foreach (Ladder l in map.Ladders)
            {
                Vector3 wd = FighterMotion.WallDir(l.side);
                FighterMotion m = new FighterMotion { position = l.roof + wd * 1.5f, flags = MotionFlags.Grounded };
                FighterInput input = new FighterInput();
                input.SetMove(new Vector2(-wd.x, -wd.z));
                bool mounted = false;
                int ticks = 0;
                for (; ticks < 30 * 20; ticks++)
                {
                    FighterMotor.Step(ref m, input, map.collision, dt, cfg, true, true);
                    mounted |= m.Has(MotionFlags.LadderTop);
                    if (m.Has(MotionFlags.Grounded) && m.position.y < l.foot.y + 0.05f) break;
                }
                if (mounted && m.Has(MotionFlags.Grounded) && m.position.y < l.foot.y + 0.05f && Vector2.Distance(new Vector2(m.position.x, m.position.z), new Vector2(l.foot.x, l.foot.z)) < 1.5f)
                {
                    downs++;
                    slowestDown = Mathf.Max(slowestDown, ticks * dt);
                }

                m = new FighterMotion { position = l.foot - wd * 0.6f, flags = MotionFlags.Grounded };
                input = new FighterInput();
                input.SetMove(new Vector2(wd.x, wd.z));
                for (int i = 0; i < 30 * 20; i++)
                {
                    // Use every other tick, as BotBrain presses it
                    input.buttons = (i & 1) == 0 && !m.Has(MotionFlags.OnWall) ? InputButtons.Use : InputButtons.None;
                    FighterMotor.Step(ref m, input, map.collision, dt, cfg, true, true, 1f, false);
                    if (m.Has(MotionFlags.Grounded) && m.position.y > l.top - 0.05f) break;
                }
                if (m.position.y > l.top - 0.05f) botUps++;
            }
            log.AppendLine($"roof ladders from the roof: {downs} of {map.Ladders.Count} down to the street (slowest {slowestDown:0.0} s); " +
                           $"without parkour (bots, Use at the foot): {botUps} of {map.Ladders.Count} up onto the roof");
            if (map.Ladders.Count > 0)
            {
                Ladder l = map.Ladders[0];
                Vector3 wd = FighterMotion.WallDir(l.side);
                FighterMotion m = new FighterMotion { position = l.foot - wd * 1f, flags = MotionFlags.Grounded };
                FighterInput input = new FighterInput();
                input.SetMove(new Vector2(wd.x, wd.z));
                for (int i = 0; i < 300 && m.position.y < (l.top - l.foot.y) * 0.5f; i++) FighterMotor.Step(ref m, input, map.collision, dt, cfg, true, true);
                float half = m.position.y;
                input.SetMove(new Vector2(-wd.x, -wd.z));
                int down = 0;
                for (; down < 300 && !m.Has(MotionFlags.Grounded); down++) FighterMotor.Step(ref m, input, map.collision, dt, cfg, true, true);
                bool downOk = m.Has(MotionFlags.Grounded) && !m.Has(MotionFlags.Ladder) && m.position.y < l.foot.y + 0.05f;
                input.SetMove(new Vector2(wd.x, wd.z));
                for (int i = 0; i < 20; i++) FighterMotor.Step(ref m, input, map.collision, dt, cfg, true, true);
                input.buttons = InputButtons.Jump;
                FighterMotor.Step(ref m, input, map.collision, dt, cfg, true, true);
                bool jumped = !m.Has(MotionFlags.Ladder);
                log.AppendLine($"ladder 0 ({l.top:0.0} m): down from {half:0.0} m " + (downOk ? $"to the street in {down * dt:0.0} s" : "DID NOT reach the street") +
                               (jumped ? ", jump lets go" : ", jump DID NOT let go"));
            }

            // Third person (session 13): moving straight back from where the fighter faces is a backpedal
            ViewMode was = cfg.view;
            cfg.view = ViewMode.ThirdPerson;
            float[] speeds = new float[3];
            for (int k = 0; k < 3; k++)
            {
                FighterMotion m = new FighterMotion { position = new Vector3(MapLayout.StreetCenter(2), 0f, MapLayout.StreetCenter(2)), flags = MotionFlags.Grounded };
                FighterInput input = new FighterInput();
                input.SetYaw(0f);
                input.SetMove(k == 0 ? Vector2.up : k == 1 ? Vector2.right : Vector2.down);
                Vector3 start = m.position;
                for (int i = 0; i < 30; i++) FighterMotor.Step(ref m, input, map.collision, dt, cfg, true, true);
                speeds[k] = new Vector2(m.velocity.x, m.velocity.z).magnitude;
            }
            cfg.view = was;
            log.AppendLine($"third person: forwards {speeds[0]:0.00} m/s, sideways {speeds[1]:0.00}, backwards {speeds[2]:0.00} (lookBackpedal {cfg.lookBackpedal})");
        }

        /// <summary>Cannon arcs from every seat to a grid of aim points: how many pass through a roof on the way.</summary>
        internal static void Arcs(StringBuilder log)
        {
            MapLayout map = MapLayout.Map1;
            CannonSettings cfg = CannonSettings.Current;
            int arcs = 0, clipped = 0;
            float maxApex = 0f;
            for (int k = 0; k < map.cannons.Length; k += 3)
            for (float x = -MapLayout.Half + 10f; x < MapLayout.Half; x += 23f)
            for (float z = -MapLayout.Half + 10f; z < MapLayout.Half; z += 23f)
            {
                Vector3 muzzle = map.cannons[k] + new Vector3(0f, 2.4f, 1.4f);
                FlightPath f = FlightPath.Make(muzzle, new Vector3(x, 0f, z), cfg, map.collision);
                Vector3 end = f.Landing(map.collision);
                maxApex = Mathf.Max(maxApex, f.apex);
                arcs++;
                for (int i = 1; i < 400; i++)
                {
                    Vector3 pt = f.At(map.collision, i / 400f);
                    if (new Vector2(pt.x - end.x, pt.z - end.z).sqrMagnitude < 2.5f * 2.5f) continue;
                    if (new Vector2(pt.x - muzzle.x, pt.z - muzzle.z).sqrMagnitude < 10f * 10f) continue;
                    float top = map.collision.MaxTop(pt.x, pt.z, 0.4f);
                    if (top > pt.y)
                    {
                        if (clipped < 4)
                            log.AppendLine($"  clips: seat {k} {muzzle} to ({x:0},{z:0}) landing {end}, apex {f.apex:0}, at s {i / 400f:0.000} {pt} under a top of {top:0.0}");
                        clipped++;
                        break;
                    }
                }
            }
            log.AppendLine($"{arcs} arcs from every third seat over a 23 m grid: {clipped} pass through a roof; highest apex {maxApex:0} m");
        }

        /// <summary>
        /// Session 16's streaming (the city kit arrives after the first download): a map dressed at once against one
        /// built before the kit lands (the blockout) and dressed when it does; the phones' lighter kit; and where each
        /// Blender prop is found.
        /// </summary>
        private static void Streaming(StringBuilder log)
        {
            CityKit full = AssetDatabase.LoadAssetAtPath<CityKit>(CityKitBuilder.KitPath);
            CityKit lite = AssetDatabase.LoadAssetAtPath<CityKit>(CityKitBuilder.LiteKitPath);
            log.AppendLine($"kits: {CityKitBuilder.KitPath} {(full != null ? "found" : "MISSING")}, {CityKitBuilder.LiteKitPath} {(lite != null ? "found" : "MISSING")}; " +
                           $"Blender props in the full kit: {(full != null ? string.Join(", ", full.props.Select(p => p != null ? p.name : "null")) : "-")}");
            if (full == null) return;
            Func<CityKit> editorLoad = CityKit.EditorLoad;
            GameObject root = new GameObject("Streaming probe");
            try
            {
                Stopwatch sw = Stopwatch.StartNew();
                MapView direct = MapView.Build(MapLayout.Map1, root.transform);
                sw.Stop();
                log.AppendLine($"dressed at once: {direct.Dressed} pieces, {direct.MergedFrom} boxes in {direct.MergedTo} renderers, {sw.ElapsedMilliseconds} ms");

                // Nothing has landed yet
                CityKit.EditorLoad = null;
                sw.Restart();
                MapView late = MapView.Build(MapLayout.Map1, root.transform);
                sw.Stop();
                log.AppendLine($"before the kit lands: {late.Dressed} pieces, {late.MergedFrom} boxes in {late.MergedTo} renderers, can dress {late.CanDress}, " +
                               $"blockout up {late.transform.Find("Static/Blockout") != null}, {sw.ElapsedMilliseconds} ms");
                // It lands
                CityKit.EditorLoad = editorLoad;
                sw.Restart();
                bool dressed = late.Dress();
                sw.Stop();
                log.AppendLine($"after it lands: dressed {dressed} in {sw.ElapsedMilliseconds} ms, {late.Dressed} pieces " +
                               $"({(late.Dressed == direct.Dressed && late.MergedFrom == direct.MergedFrom ? "the same as dressed at once" : "DIFFERENT from dressed at once")}), " +
                               $"{late.MergedFrom} boxes in {late.MergedTo} renderers, blockout gone {late.transform.Find("Static/Blockout") == null}, " +
                               $"a second Dress {late.Dress()}");

                if (lite != null)
                {
                    CityKit.Arrive(lite);
                    MapView phone = MapView.Build(MapLayout.Map1, root.transform);
                    Transform dressing = phone.transform.Find("Dressing");
                    int towers = 0;
                    if (dressing != null)
                        foreach (Transform t in dressing)
                            if (t.name.StartsWith("Skyscraper")) towers++;
                    log.AppendLine($"lite kit (phones): {phone.Dressed} pieces, {towers} skyscraper-pack pieces, {lite.lookTo.Count} toon materials " +
                                   $"(full kit {full.lookTo.Count}), effects {(lite.hitEffect == null && lite.killPopEffect == null && lite.explosionEffect == null ? "none (procedural)" : "PRESENT")}");
                }
            }
            finally
            {
                CityKit.EditorLoad = editorLoad;
                CityKit.Arrive(null);
                UnityEngine.Object.DestroyImmediate(root);
                EditorUtility.UnloadUnusedAssetsImmediate();
            }
            var where = new StringBuilder();
            foreach (string name in PropNames)
                where.Append(name).Append(Resources.Load<GameObject>(PropKit.Folder + name) != null ? " first download, " : full.Prop(name) != null ? " streamed, " : " MISSING, ");
            log.AppendLine("Blender props: " + where.ToString().TrimEnd(',', ' '));
        }

        private static readonly string[] PropNames =
            { "Cannon", "Parachute", "FxPuff", "FxRing", "FxBurst", "FxStreak", "WaterTower", "UtilityPole", "Awning", "FireEscape", "SolarPanel",
              "MedKit", "Bandage", "Grenade", "Vest", "AmmoBox", "Smoke", "Sticky", "Skateboard", "Bazooka", "Impulse", "FireBomb", "Flash",
              "BusShelter", "Kiosk", "WallLow", "WallGarden", "Statue", "StatueBase", "Island", "ClockTower", "Crane", "SignPylon",
              "GateArch", "Obelisk", "Billboard" };

        /// <summary>
        /// Session 18 (M3): every gun and throwable has its numbers, its item and its art, and turns up in the loot. Gun
        /// models come from the fighter kit (built by FighterKitBuilder), the throwables' from Resources/Props.
        /// </summary>
        private static void Content(StringBuilder log)
        {
            CannonSettings cfg = CannonSettings.Current;
            FighterKit kit = FighterKit.Current;
            Dictionary<ItemType, int> loot = new Dictionary<ItemType, int>();
            foreach (ulong seed in new[] { 1UL, 2UL, 3UL, 4UL })
                foreach (Pickup p in LootSystem.SpawnInitial(MapLayout.Map1, seed, cfg))
                    loot[p.type] = loot.TryGetValue(p.type, out int n) ? n + 1 : 1;
            int bad = 0;
            foreach (GunKind g in Enum.GetValues(typeof(GunKind)))
            {
                if (g == GunKind.None) continue;
                GunStats s = cfg.Gun(g);
                ItemType item = Items.FromGun(g);
                bool roundTrip = Items.IsGun(item) && Items.Gun(item) == g;
                bool model = kit != null && kit.Gun(g) != null;
                loot.TryGetValue(item, out int count);
                bool ok = s != null && roundTrip && model && count > 0 && (s.ammo != AmmoKind.Explosive || loot.ContainsKey(ItemType.AmmoExplosive));
                if (!ok) bad++;
                log.AppendLine($"gun {g}: {(s != null ? s.title + ", " + s.ammo + (s.explosive ? ", explosive " + s.explodeRadius + " m" : "") : "NO STATS")}, item {item}{(roundTrip ? "" : " (NO ROUND TRIP)")}, " +
                               $"model {(model ? "ok" : "MISSING")}, in the loot of seeds 1-4: {count}{(ok ? "" : "  << check")}");
            }
            foreach (ThrowableKind k in Enum.GetValues(typeof(ThrowableKind)))
            {
                ThrowableStats s = cfg.Throwable(k);
                ItemType item = Items.FromThrowable(k);
                bool roundTrip = Items.IsThrowable(item) && Items.Throwable(item) == k && (int)k == (int)(ProjectileKind)(int)k;
                string prop = k == ThrowableKind.Grenade ? "Grenade" : k.ToString();
                bool art = PropKit.Load(prop) != null;
                loot.TryGetValue(item, out int count);
                bool ok = s != null && s.kind == k && roundTrip && art && count > 0;
                if (!ok) bad++;
                log.AppendLine($"throwable {k}: {(s != null && s.kind == k ? s.title + ", fuse " + s.fuseSeconds + " s, radius " + s.radius + " m, damage " + s.damage + (s.sticky ? ", sticky" : "") + (s.smoke ? ", smoke " + s.smokeSeconds + " s" : "") : "NO STATS")}, " +
                               $"item {item}, art {(art ? "ok" : "MISSING")}, in the loot of seeds 1-4: {count}{(ok ? "" : "  << check")}");
            }
            log.AppendLine("loot of seeds 1-4 by type: " + string.Join(", ", loot.OrderBy(k => k.Key).Select(k => k.Key + " " + k.Value)));
            log.AppendLine(bad == 0 ? "content: every gun and throwable complete" : $"content: {bad} incomplete");
        }

        /// <summary>The Blender props (PropKit): re-imported with PropImportSetup's settings, then each one's parts, roles, sizes and empties.</summary>
        private static void Props(StringBuilder log)
        {
            foreach (string name in PropNames)
            {
                string path = PropImportSetup.PathOf(name);
                if (!File.Exists(path))
                {
                    log.AppendLine($"{name}: MISSING ({path})");
                    continue;
                }
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    log.AppendLine($"{name}: did not import");
                    continue;
                }
                GameObject go = UnityEngine.Object.Instantiate(prefab);
                Bounds b = new Bounds();
                bool any = false;
                int tris = 0;
                StringBuilder parts = new StringBuilder();
                foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    tris += mf.sharedMesh.triangles.Length / 3;
                    Renderer r = mf.GetComponent<Renderer>();
                    if (r != null)
                    {
                        if (any) b.Encapsulate(r.bounds);
                        else { b = r.bounds; any = true; }
                    }
                    parts.Append(' ').Append(mf.name).Append('[').Append(PropKit.Role(mf.name)).Append(']');
                }
                log.AppendLine($"{name}: {tris} tris, bounds centre {b.center:F2} size {b.size:F2}, readable {go.GetComponentInChildren<MeshFilter>()?.sharedMesh?.isReadable}");
                log.AppendLine("   meshes:" + parts);
                foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                    if (t.GetComponent<MeshFilter>() == null && t != go.transform)
                        log.AppendLine($"   empty {t.name}: world {t.position:F2}, local rotation {t.localEulerAngles:F0}, parent {t.parent.name}");
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        /// <summary>The preview scene: sun, sky, Map 1 dressed, six fighters in the street south of City Hall Plaza and one under the parachute.</summary>
        private sealed class PreviewScene
        {
            public GameObject root;
            public MapView mapView;
            public Vector3 focus, air;
            public Vector3[] spots;
            public Light sun;
            public Material sky;
        }

        private static void Previews(StringBuilder log)
        {
            PreviewScene scene = BuildPreviewScene(log);
            CannonSettings cfg = CannonSettings.Current;
            GameObject root = scene.root;
            MapView mapView = scene.mapView;
            Vector3 focus = scene.focus, air = scene.air;
            Vector3[] spots = scene.spots;
            Material sky = scene.sky;

            Camera cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = sky != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = cfg.skyHorizon;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 900f;
            cam.gameObject.tag = "MainCamera";

            // The first render after a new scene can come out before the shaders are ready: one to throw away
            Render(cam, focus, cfg.cameraPitch, cfg.cameraDistance, cfg.cameraFov, 320, 180, null, "m1_warmup");
            PreviewRenders(log, cam, root, mapView, focus, air, spots, cfg);
        }

        /// <summary>
        /// The preview scene without the city (session 14: building the dressed map with the kung fu editor open ran
        /// the machine out of memory): sun, sky and a plain ground, for renders of fighters alone.
        /// </summary>
        private static PreviewScene BareScene()
        {
            PreviewScene scene = LitScene();
            scene.root = new GameObject("Probe");
            GreyboxKit.Box(scene.root.transform, "Ground", new Vector3(0f, -0.05f, -22f), new Vector3(60f, 0.1f, 30f), Quaternion.identity,
                GreyboxKit.Toon(new Color(0.62f, 0.6f, 0.56f)));
            return scene;
        }

        /// <summary>A new empty scene lit like the game: the sun, the ambient light, the sky and the city shader's globals.</summary>
        private static PreviewScene LitScene()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CannonSettings cfg = CannonSettings.Current;
            Light sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = cfg.sunIntensity;
            sun.color = cfg.sunColor;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(cfg.sunAngles.x, cfg.sunAngles.y, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = cfg.ambientSky;
            RenderSettings.ambientEquatorColor = cfg.ambientEquator;
            RenderSettings.ambientGroundColor = cfg.ambientGround;
            Shader.SetGlobalVector("_CCCity", new Vector4(cfg.neon, cfg.haze.x, cfg.haze.y, 0f));
            Shader.SetGlobalColor("_CCSkyHorizon", cfg.skyHorizon);
            Material sky = Shader.Find("CannonCity/Sky") != null ? new Material(Shader.Find("CannonCity/Sky")) : null;
            if (sky != null)
            {
                sky.SetColor("_Top", cfg.skyTop);
                sky.SetColor("_Horizon", cfg.skyHorizon);
                sky.SetVector("_SunDir", -sun.transform.forward);
                RenderSettings.skybox = sky;
            }
            return new PreviewScene { sun = sun, sky = sky };
        }

        private static PreviewScene BuildPreviewScene(StringBuilder log)
        {
            PreviewScene lit = LitScene();
            CannonSettings cfg = CannonSettings.Current;
            Light sun = lit.sun;
            Material sky = lit.sky;

            GameObject root = new GameObject("Probe");
            MapView mapView = MapView.Build(MapLayout.Map1, root.transform);
            log.AppendLine($"map view: {mapView.MergedFrom} boxes merged into {mapView.MergedTo} renderers, {mapView.Dressed} kit pieces placed (static-batched)");

            // A few fighters in the street south of City Hall Plaza, one tucked behind a building to show the see-through hole
            Vector3 focus = new Vector3(-6f, 0f, -42f);
            GunKind[] guns = { GunKind.AK47, GunKind.Shotgun, GunKind.Uzi, GunKind.Revolver, GunKind.None, GunKind.AK47 };
            Vector3[] spots = { focus, focus + new Vector3(5f, 0f, 3f), focus + new Vector3(-6f, 0f, 2f), focus + new Vector3(2f, 0f, -5f), focus + new Vector3(9f, 0f, -2f), focus + new Vector3(-3f, 0f, 7f) };
            for (int i = 0; i < spots.Length; i++)
            {
                System.Random rng = new System.Random(i * 31 + 7);
                FighterView v = FighterView.Create(root.transform, i, BotNameFor(i), i == 0, i % 3 == 1 ? Outfits.Boss(i) : Outfits.Citizen(rng));
                SnapFighter s = new SnapFighter { index = (byte)i, mode = FighterMode.Ground, flags = SnapFlags.Grounded, position = spots[i], yaw = i * 55f, gun = guns[i], health = 100 };
                v.Apply(s, 0.016f, null, focus);
                v.SettleForPreview();
                Animator anim = v.GetComponentInChildren<Animator>();
                if (anim != null && anim.runtimeAnimatorController != null)
                {
                    anim.SetBool(FighterView.Params.Armed, guns[i] != GunKind.None);
                    anim.SetBool(FighterView.Params.Grounded, true);
                    anim.SetFloat(FighterView.Params.MoveZ, i % 2 == 0 ? 0f : 0.9f);
                    for (int k = 0; k < 6; k++) anim.Update(0.1f);
                }
                foreach (SkinnedMeshRenderer smr in v.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
            }
            // Gun placement and the palm measures happen in LateUpdate, which does not run in the editor: run it, pose
            // again so the hands reach the measured grips (FighterIK), and place the guns once more
            foreach (FighterView v in root.GetComponentsInChildren<FighterView>())
            {
                v.SendMessage("LateUpdate", SendMessageOptions.DontRequireReceiver);
                Animator anim = v.GetComponentInChildren<Animator>();
                if (anim != null && anim.runtimeAnimatorController != null) anim.Update(0.02f);
                v.SendMessage("LateUpdate", SendMessageOptions.DontRequireReceiver);
            }
            // One more fighter floating down under the parachute over the street
            Vector3 air = focus + new Vector3(4f, 10f, 10f);
            FighterView flier = FighterView.Create(root.transform, 6, BotNameFor(6), false, Outfits.Citizen(new System.Random(99)));
            for (int k = 0; k < 24; k++)
            {
                SnapFighter s = new SnapFighter { index = 6, mode = FighterMode.Flying, position = air + Vector3.up * (0.12f * (24 - k)), yaw = 200f, health = 100 };
                if (k == 20) flier.SettleForPreview();
                flier.Apply(s, 0.02f, null, focus);
            }
            return new PreviewScene { root = root, mapView = mapView, focus = focus, air = air, spots = spots, sun = sun, sky = sky };
        }

        private static void PreviewRenders(StringBuilder log, Camera cam, GameObject root, MapView mapView, Vector3 focus, Vector3 air, Vector3[] spots, CannonSettings cfg)
        {
            Render(cam, focus, cfg.cameraPitch, cfg.cameraDistance, cfg.cameraFov, 1280, 720, focus + Vector3.up * 1.25f, "m1_view_landscape");
            Render(cam, focus, cfg.cameraPitch, cfg.portraitDistance, cfg.portraitFov, 720, 1280, focus + Vector3.up * 1.25f, "m1_view_portrait");
            // Cannon 8 aiming at the plaza and at a far corner, framed as FollowCamera.Cannon places it, with the
            // path drawn as the player draws it (owner, 2026-12-02: a path that reads)
            Vector3 cannon = MapLayout.Map1.cannons[8] + Vector3.up * 1.5f, aim = new Vector3(0f, 0f, 20f);
            MatchViews views = MatchViews.Create(root.transform);
            // The game hides the clouds while aiming (they float between the high view and the city)
            mapView.ShowClouds(false);
            RenderShot(cam, views, cannon, aim, 1280, 720, "m1_view_cannon");
            RenderShot(cam, views, cannon, new Vector3(-150f, 0f, 170f), 1280, 720, "m1_view_cannon_far");
            RenderShot(cam, views, cannon, new Vector3(60f, 0f, -150f), 720, 1280, "m1_view_cannon_portrait");
            views.SetAim(false);
            mapView.ShowClouds(true);
            // The deck in the isometric view: fighters behind the row, the ring round the cannon one would climb into
            Vector3 deck = MapLayout.Map1.cannons[12] + new Vector3(0f, 0f, -5f);
            for (int i = 0; i < 5; i++)
            {
                FighterView v = FighterView.Create(root.transform, 10 + i, BotNameFor(10 + i), i == 0, Outfits.Citizen(new System.Random(40 + i)));
                Vector3 stand = i == 0 ? MapLayout.Map1.cannons[12] + new Vector3(0.4f, 0f, -2.2f) : deck + new Vector3(-7f + i * 3.2f, 0f, -2f - (i % 2) * 3f);
                v.Apply(new SnapFighter { index = (byte)(10 + i), mode = FighterMode.Deck, flags = SnapFlags.Grounded, position = stand, yaw = i * 40f, health = 150 }, 0.016f, null, deck);
                v.SettleForPreview();
            }
            CameraRig iso = cfg.Rig(ViewMode.Isometric);
            Quaternion isoRot = Quaternion.Euler(iso.pitch, iso.yaw, 0f);
            // The camera first: the ENTER sign keeps its size on screen from where the camera stands
            RenderTexture deckSize = new RenderTexture(1280, 720, 16);
            cam.targetTexture = deckSize;
            cam.fieldOfView = iso.fov;
            cam.transform.SetPositionAndRotation(deck - isoRot * Vector3.forward * iso.distance, isoRot);
            views.Board(MapLayout.Map1.cannons[12]);
            cam.targetTexture = null;
            deckSize.Release();
            UnityEngine.Object.DestroyImmediate(deckSize);
            RenderLook(cam, deck - isoRot * Vector3.forward * iso.distance, deck, iso.fov, 1280, 720, "m1_view_deck");
            views.Board(null);
            UnityEngine.Object.DestroyImmediate(views.gameObject);
            // The chase camera a third of the way along that flight
            FlightPath flight = FlightPath.Make(MapLayout.Map1.cannons[8] + new Vector3(0f, 2.4f, 1.4f), aim, cfg, MapLayout.Map1.collision);
            Vector3 at = flight.At(MapLayout.Map1.collision, 0.3f), ahead = flight.At(MapLayout.Map1.collision, 0.32f) - at;
            ahead.y = 0f;
            Vector3 heading = ahead.normalized;
            RenderLook(cam, at - heading * cfg.flightCameraOffset.x + Vector3.up * cfg.flightCameraOffset.y, at + heading * 6f + Vector3.down * 0.5f, cfg.flightFov, 1280, 720, "m1_view_flight");
            // Without the clouds, which hide whole blocks from straight above
            mapView.ShowClouds(false);
            Render(cam, new Vector3(0f, 0f, -10f), 89.9f, 560f, 50f, 1024, 1024, null, "m1_map_top");
            mapView.ShowClouds(true);
            // Fighter close-up
            Render(cam, focus, 30f, 6f, 40f, 1024, 768, null, "m1_fighters");
            // Each gun in both hands, from the front and to the fighter's right
            string[] gunShots = { "m1_gun_ak47", "m1_gun_shotgun", "m1_gun_uzi", "m1_gun_revolver" };
            for (int i = 0; i < gunShots.Length; i++)
            {
                Vector3 fwd = FighterInput.YawToDirection(i * 55f), right = new Vector3(fwd.z, 0f, -fwd.x);
                Vector3 body = spots[i] + Vector3.up * 1.2f;
                RenderLook(cam, body + fwd * 3.4f + right * 1.6f + Vector3.up * 0.7f, body, 40f, 768, 768, gunShots[i]);
            }
            // The parachute, the Blender cannon, and a district's streets with the props
            RenderLook(cam, air + new Vector3(6f, 1.5f, -9f), air + Vector3.up * 2.5f, 50f, 1024, 768, "m1_parachute");
            Vector3 seat = MapLayout.Map1.cannons[8];
            RenderLook(cam, seat + new Vector3(4.5f, 3f, -6.5f), seat + Vector3.up * 1.4f, 45f, 1024, 768, "m1_cannon_model");
            // Along the street the fighters stand in (it runs east-west), from above the lamps
            RenderLook(cam, focus + new Vector3(-34f, 9f, 0f), focus + new Vector3(8f, 3f, 0f), 50f, 1280, 720, "m1_street_props");
            Render(cam, focus, 42f, 70f, 40f, 1280, 720, null, "m1_district");
            // The third-person camera (owner, 2026-12-02: a second build with it) behind the first fighter, posed as
            // FollowCamera.FollowBehind poses it at rest: the rig's arm, pulled in by the spring arm
            CameraRig third = cfg.Rig(ViewMode.ThirdPerson);
            if (third.followsAim)
            {
                const float facing = 0f;
                third.Arm(facing, third.pitch, third.distance, out Vector3 pivot, out Vector3 side, out Vector3 back);
                Vector3 shoulder = CameraCut.Arm(MapLayout.Map1.collision, spots[0] + pivot, side, Vector3.zero, cfg.lookArmRadius);
                Vector3 eye = CameraCut.Arm(MapLayout.Map1.collision, shoulder, Vector3.zero, back, cfg.lookArmRadius);
                cam.transform.SetPositionAndRotation(eye, Quaternion.Euler(third.pitch, facing + third.yaw, 0f));
                cam.fieldOfView = third.fov;
                Shader.SetGlobalVector("_CCSeeThrough", Vector4.zero);
                Capture(cam, 1280, 720, "m1_view_third");
                log.AppendLine($"third person: camera {Vector3.Distance(shoulder, eye):0.0} m behind the shoulder (rest {third.distance} m), {eye.y - spots[0].y:0.0} m up; standard view {cfg.Rig(ViewMode.ThirdPerson).ReachOutline(16f / 9f, cfg.viewMargin, new Vector2[8])} corners");
            }
            CutawayRenders(log, cam, root, mapView, cfg);
            log.AppendLine("rendered m1_view_landscape, m1_view_portrait, m1_view_cannon(_far, _portrait), m1_view_deck, m1_view_flight, m1_map_top, m1_fighters, m1_gun_*, m1_parachute, m1_cannon_model, m1_street_props, m1_district, m1_view_third, m1_view_cutaway(_off) (Builds/Previews)");
            log.AppendLine("fighter kit: " + (FighterKit.Current != null ? FighterKit.Current.guns.Count + " guns, animator " + (FighterKit.Current.animator != null ? FighterKit.Current.animator.name : "none") : "MISSING (toy figures)"));
            UnityEngine.Object.DestroyImmediate(root);
            Shader.SetGlobalVector("_CCSeeThrough", Vector4.zero);
        }

        /// <summary>
        /// The cutaway (session 11, owner: no large buildings between the camera and the player): how often a spot on
        /// the streets has a large building faded for the standard view, and the iso view at the spot with the most,
        /// whole and faded (m1_view_cutaway_off, m1_view_cutaway).
        /// </summary>
        private static void CutawayRenders(StringBuilder log, Camera cam, GameObject root, MapView mapView, CannonSettings cfg)
        {
            MapLayout map = MapLayout.Map1;
            Vector3[] samples = new Vector3[CameraCut.MaxSamples];
            int spots = 0, withCut = 0, cuts = 0, best = -1;
            Vector3 bestSpot = Vector3.zero;
            for (int k = 0; k <= MapLayout.Blocks; k++)
            for (float a = -MapLayout.Half + 10f; a < MapLayout.Half - 10f; a += 6f)
            for (int axis = 0; axis < 2; axis++)
            {
                float c = MapLayout.StreetCenter(k);
                Vector3 feet = axis == 0 ? new Vector3(c, 0f, a) : new Vector3(a, 0f, c);
                int n = CameraCut.Samples(map, feet, cfg, samples), here = 0;
                Vector3 eye = feet + cfg.StandardEye;
                foreach (Building b in map.buildings)
                    if (CameraCut.Cuts(b, eye, samples, n, cfg)) here++;
                spots++;
                cuts += here;
                if (here > 0) withCut++;
                if (here > best) { best = here; bestSpot = feet; }
            }
            log.AppendLine($"cutaway (standard view, buildings >= {cfg.cutawayMinHeight} m): {withCut} of {spots} street spots have a large building cut ({100f * withCut / Mathf.Max(1, spots):0}%), {cuts / (float)Mathf.Max(1, spots):0.00} cut on average, at most {best} (at {bestSpot.x:0}, {bestSpot.z:0})");

            FighterView v = FighterView.Create(root.transform, 20, BotNameFor(20), true, Outfits.Citizen(new System.Random(5)));
            v.Apply(new SnapFighter { index = 20, mode = FighterMode.Ground, flags = SnapFlags.Grounded, position = bestSpot, yaw = 30f, gun = GunKind.AK47, health = 150 }, 0.016f, null, bestSpot);
            v.SettleForPreview();
            CameraRig iso = cfg.Rig(ViewMode.Isometric);
            cam.transform.SetPositionAndRotation(bestSpot + iso.Eye(), Quaternion.Euler(iso.pitch, iso.yaw, 0f));
            cam.fieldOfView = iso.fov;
            mapView.Cutaway(cam.transform.position, null, 10f);
            Capture(cam, 1280, 720, "m1_view_cutaway_off");
            mapView.Cutaway(cam.transform.position, bestSpot, 10f);
            log.AppendLine($"cutaway view at that spot: {mapView.CutCount} cut (real camera {Vector3.Distance(cam.transform.position, bestSpot):0} m away)");
            Capture(cam, 1280, 720, "m1_view_cutaway");
            // Near the west edge the camera stands behind the skyline towers outside the map (owner: they blocked the view)
            Vector3 edge = new Vector3(-MapLayout.Half + 6f, 0f, MapLayout.StreetCenter(2));
            v.Apply(new SnapFighter { index = 20, mode = FighterMode.Ground, flags = SnapFlags.Grounded, position = edge, yaw = 30f, gun = GunKind.AK47, health = 150 }, 0.016f, null, edge);
            cam.transform.SetPositionAndRotation(edge + iso.Eye(), Quaternion.Euler(iso.pitch, iso.yaw, 0f));
            mapView.Cutaway(cam.transform.position, null, 10f);
            Capture(cam, 1280, 720, "m1_view_cutaway_edge_off");
            mapView.Cutaway(cam.transform.position, edge, 10f);
            log.AppendLine($"at the west edge: {mapView.CutCount} faded (skyline towers included)");
            Capture(cam, 1280, 720, "m1_view_cutaway_edge");
            mapView.Cutaway(cam.transform.position, null, 10f);

            // A roof ladder (session 13), a fighter partway up it
            if (map.Ladders.Count > 0)
            {
                Ladder l = map.Ladders[0];
                Vector3 wd = FighterMotion.WallDir(l.side), side = new Vector3(-wd.z, 0f, wd.x);
                Vector3 at = new Vector3(l.foot.x, l.foot.y + (l.top - l.foot.y) * 0.4f, l.foot.z);
                SnapFighter climber = new SnapFighter { index = 20, mode = FighterMode.Ground, flags = SnapFlags.Ladder, position = at, yaw = FighterInput.DirectionToYaw(wd), gun = GunKind.AK47, health = 150 };
                v.Apply(climber, 0.016f, null, at);
                // Into the animator's ladder state (the renders do not play it)
                Animator anim = v.GetComponentInChildren<Animator>();
                if (anim != null)
                {
                    anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    for (int i = 0; i < 8; i++)
                    {
                        v.Apply(climber, 0.1f, null, at);
                        anim.Update(0.1f);
                    }
                }
                v.SettleForPreview();
                foreach (SkinnedMeshRenderer smr in v.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
                v.SendMessage("LateUpdate", SendMessageOptions.DontRequireReceiver);
                RenderLook(cam, at - wd * 8f + side * 4f + Vector3.up * 1.5f, at + Vector3.up * 1.2f, 50f, 1280, 720, "m1_view_ladder");
                // From above: the ladder's top against the roof it leads to
                Vector3 edgeTop = new Vector3(l.foot.x, l.top, l.foot.z) + wd * 1f;
                RenderLook(cam, edgeTop - wd * 11f + side * 3f + Vector3.up * 6f, edgeTop, 50f, 1280, 720, "m1_view_ladder_top");
                Building owner = map.buildings.Find(b => Mathf.Abs(b.max.y - l.top) < 0.01f && edgeTop.x > b.min.x && edgeTop.x < b.max.x && edgeTop.z > b.min.z && edgeTop.z < b.max.z);
                log.AppendLine($"ladder render: ladder 0 at ({l.foot.x:0}, {l.foot.z:0}) up to {l.top:0.0} m, side {l.side}, on a {owner.style} " +
                               $"{owner.max.x - owner.min.x:0} x {owner.max.z - owner.min.z:0} m, dressed with a kit piece: {MapDresser.Available}");
            }
        }

        private static string BotNameFor(int i)
        {
            MatchRandom r = new MatchRandom((ulong)(i + 3));
            return BotNames.Make(ref r);
        }

        /// <summary>The framed cannon view of a shot with its path drawn (the drawing done), as the game shows it while held.</summary>
        private static void RenderShot(Camera cam, MatchViews views, Vector3 cannon, Vector3 aim, int w, int h, string name)
        {
            PoseShot(cam, views, cannon, aim, w, h);
            Capture(cam, w, h, name);
        }

        /// <summary>Poses the camera for <see cref="RenderShot"/>; returns its distance to the landing spot.</summary>
        private static float PoseShot(Camera cam, MatchViews views, Vector3 cannon, Vector3 aim, int w, int h)
        {
            CannonSettings cfg = CannonSettings.Current;
            MapCollision map = MapLayout.Map1.collision;
            Vector3 muzzle = cannon - Vector3.up * 1.5f + new Vector3(0f, 2.4f, 1.4f);
            Vector3 land = FlightPath.LandingAt(map, aim.x, aim.z);
            float fov = h > w ? cfg.cannonFraming.z : cfg.cannonFraming.y;
            // The widths follow the camera's pixel height: give it the render's size first
            RenderTexture sizing = new RenderTexture(w, h, 16);
            cam.targetTexture = sizing;
            cam.aspect = w / (float)h;
            cam.fieldOfView = fov;
            float yaw = FighterInput.DirectionToYaw(land - cannon) + cfg.cannonFramingSide;
            for (int pass = 0; pass < 2; pass++)
            {
                views.Aim(muzzle, aim, MapLayout.Map1.PlaceName(aim.x, aim.z), cam, map, true, 1f);
                FollowCamera.FramePose(cannon, land, views.ArcPoints, yaw, cfg.cannonFraming.x, fov, cam.aspect, out Vector3 pos, out Quaternion rot);
                cam.transform.SetPositionAndRotation(pos, rot);
            }
            views.Aim(muzzle, aim, MapLayout.Map1.PlaceName(aim.x, aim.z), cam, map, true, 1f);
            cam.targetTexture = null;
            sizing.Release();
            UnityEngine.Object.DestroyImmediate(sizing);
            Shader.SetGlobalVector("_CCSeeThrough", Vector4.zero);
            return Vector3.Distance(cam.transform.position, land);
        }

        private static void RenderLook(Camera cam, Vector3 eye, Vector3 lookAt, float fov, int w, int h, string name)
        {
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(lookAt - eye, Vector3.up));
            cam.fieldOfView = fov;
            Shader.SetGlobalVector("_CCSeeThrough", Vector4.zero);
            Capture(cam, w, h, name);
        }

        internal static void Render(Camera cam, Vector3 focus, float pitch, float distance, float fov, int w, int h, Vector3? seeThrough, string name)
        {
            Quaternion rot = Quaternion.Euler(pitch, 0f, 0f);
            Vector3 lead = pitch < 80f ? new Vector3(0f, 0f, 1.2f) : Vector3.zero;
            cam.transform.SetPositionAndRotation(focus + lead - rot * Vector3.forward * distance, rot);
            cam.fieldOfView = fov;
            if (seeThrough.HasValue)
            {
                Vector3 v = cam.worldToCameraMatrix.MultiplyPoint(seeThrough.Value);
                float z = Mathf.Max(0.1f, -v.z);
                Shader.SetGlobalVector("_CCSeeThrough", new Vector4(v.x / z, v.y / z, z, CannonSettings.Current.seeThroughRadius / z));
            }
            else Shader.SetGlobalVector("_CCSeeThrough", Vector4.zero);
            Capture(cam, w, h, name);
        }

        internal static void Capture(Camera cam, int w, int h, string name)
        {
            RenderTexture rt = new RenderTexture(w, h, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.aspect = w / (float)h;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        // ------------------------------------------------------------------ Kadeo (session 10)

        /// <summary>
        /// Kadeo as the fighter (owner, 2026-12-02: "yes try kadeo"): builds the fighter kit (with his body) and renders
        /// him next to the fat guy, idle and running with a rifle, in his own colours and as bots dressed by
        /// <see cref="Outfits"/> (Builds/Previews/m1_kadeo_*), lit as a desktop web build. About two minutes.
        /// </summary>
        public static void RunKadeo()
        {
            Directory.CreateDirectory(OutDir);
            FighterKitBuilder.Build();
            StringBuilder log = new StringBuilder();
            log.AppendLine("Kadeo probe " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            Step(log, "Kadeo", () => KadeoRenders(log));
            File.WriteAllText(Path.Combine(OutDir, "m1_kadeo.txt"), log.ToString());
            Debug.Log("[CannonCity] Kadeo probe\n" + log);
        }

        private static void KadeoRenders(StringBuilder log)
        {
            CannonSettings cfg = CannonSettings.Current;
            FighterKit kit = FighterKit.Current;
            if (kit == null || kit.kadeoModel == null)
            {
                log.AppendLine("no Kadeo in the fighter kit");
                return;
            }
            SkinnedMeshRenderer body = kit.kadeoModel.GetComponentInChildren<SkinnedMeshRenderer>();
            Mesh mesh = body != null ? body.sharedMesh : null;
            if (mesh != null)
                log.AppendLine($"Kadeo body: {mesh.vertexCount} vertices, submeshes {mesh.subMeshCount} ({string.Join("/", Enumerable.Range(0, mesh.subMeshCount).Select(s => mesh.GetIndexCount(s) / 3))} triangles), " +
                               $"{body.bones.Length} bones, materials {string.Join(", ", body.sharedMaterials.Select(m => m != null ? m.name : "none"))}, scale {kit.kadeoScale:0.000}");
            foreach (Material m in body.sharedMaterials)
            {
                if (m == null) continue;
                foreach (string p in new[] { "_BaseMap", "_RegionMap" })
                    if (m.HasProperty(p) && m.GetTexture(p) is Texture2D t)
                        log.AppendLine($"  {m.name} {p}: {t.name} {t.width}x{t.height} {t.format}, {UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t) / 1024} KB in memory");
            }

            PreviewScene scene = BuildPreviewScene(log);
            // Does the fighter animator move Kadeo's rig once a camera has seen him (it skips bodies off screen)? The
            // right hand from the bind pose after six updates, and where the body's bounds are
            foreach (FighterBody kind in new[] { FighterBody.FatGuy, FighterBody.Kadeo })
            {
                Vector3 spot = new Vector3(4f, 0f, -34f);
                FighterView probe = FighterView.Create(scene.root.transform, 39, "probe", false, Outfits.Citizen(new System.Random(1)), kind);
                probe.transform.position = spot;
                Animator a = probe.GetComponentInChildren<Animator>();
                SkinnedMeshRenderer s = probe.GetComponentInChildren<SkinnedMeshRenderer>();
                Camera look = new GameObject("Check camera").AddComponent<Camera>();
                look.transform.SetPositionAndRotation(spot + new Vector3(0f, 2f, -8f), Quaternion.LookRotation(new Vector3(0f, -0.2f, 1f)));
                RenderTexture tiny = new RenderTexture(64, 64, 16);
                look.targetTexture = tiny;
                look.Render();
                Transform hand = a != null && a.isHuman ? a.GetBoneTransform(HumanBodyBones.RightHand) : null;
                Vector3 before = hand != null ? hand.position : Vector3.zero;
                if (a != null) for (int k = 0; k < 6; k++) a.Update(0.1f);
                float moved = hand != null ? Vector3.Distance(before, hand.position) : -1f;
                log.AppendLine($"animator check {kind}: human {a != null && a.isHuman}, avatar {(a != null && a.avatar != null ? a.avatar.name + (a.avatar.isValid ? " valid" : " INVALID") : "none")}, " +
                               $"seen by a camera then updated: right hand moved {moved:0.00} m; body bounds centre {(s != null ? (s.bounds.center - spot).ToString("F2") : "-")} " +
                               $"size {(s != null ? s.bounds.size.ToString("F2") : "-")} (from the feet), mesh {(s != null && s.sharedMesh != null ? s.sharedMesh.name : "MISSING")}");
                look.targetTexture = null;
                tiny.Release();
                UnityEngine.Object.DestroyImmediate(tiny);
                UnityEngine.Object.DestroyImmediate(look.gameObject);
                UnityEngine.Object.DestroyImmediate(probe.gameObject);
            }
            Vector3 at = new Vector3(4f, 0f, -22f);
            // A row: the fat guy, Kadeo in his own colours (idle, then running with a rifle), and Kadeo dressed as bots
            var row = new List<(FighterBody body, bool own, Outfits.Look look, GunKind gun, float move)>
            {
                (FighterBody.FatGuy, false, Outfits.Citizen(new System.Random(5)), GunKind.None, 0f),
                (FighterBody.Kadeo, true, Outfits.Citizen(new System.Random(5)), GunKind.None, 0f),
                (FighterBody.Kadeo, true, Outfits.Citizen(new System.Random(5)), GunKind.AK47, 0.9f),
                (FighterBody.Kadeo, false, Outfits.Citizen(new System.Random(11)), GunKind.Shotgun, 0f),
                (FighterBody.Kadeo, false, Outfits.Boss(3), GunKind.Uzi, 0f),
                (FighterBody.Kadeo, false, Outfits.Thug(new System.Random(2)), GunKind.Revolver, 0f),
                (FighterBody.Kadeo, false, Outfits.Citizen(new System.Random(23)), GunKind.AK47, 0.9f),
                (FighterBody.FatGuy, false, Outfits.Boss(3), GunKind.AK47, 0.9f),
            };
            float spacing = 1.9f * cfg.fighterScale;
            var spots = new List<Vector3>();
            for (int i = 0; i < row.Count; i++)
            {
                var r = row[i];
                Vector3 p = at + new Vector3((i - (row.Count - 1) * 0.5f) * spacing, 0f, 0f);
                spots.Add(p);
                FighterView v = FighterView.Create(scene.root.transform, 40 + i, BotNameFor(40 + i), r.own, r.look, r.body);
                v.Apply(new SnapFighter { index = (byte)(40 + i), mode = FighterMode.Ground, flags = SnapFlags.Grounded, position = p, yaw = 180f, gun = r.gun, health = 150 }, 0.016f, null, at);
                v.SettleForPreview();
                Animator anim = v.GetComponentInChildren<Animator>();
                if (anim != null && anim.runtimeAnimatorController != null)
                {
                    // Posed before any camera has seen them (the check above covers the culling)
                    anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    anim.SetBool(FighterView.Params.Armed, r.gun != GunKind.None);
                    anim.SetBool(FighterView.Params.Grounded, true);
                    anim.SetFloat(FighterView.Params.MoveZ, r.move);
                    for (int k = 0; k < 6; k++) anim.Update(0.1f);
                }
                foreach (SkinnedMeshRenderer smr in v.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
                v.SendMessage("LateUpdate", SendMessageOptions.DontRequireReceiver);
                if (anim != null && anim.runtimeAnimatorController != null) anim.Update(0.02f);
                v.SendMessage("LateUpdate", SendMessageOptions.DontRequireReceiver);
            }

            Camera cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = scene.sky != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = cfg.skyHorizon;
            cam.gameObject.tag = "MainCamera";
            List<RenderTier> ladder = new List<RenderTier>();
            RushPerformance.BuildLadder(false, cfg, ladder);
            int quality = QualitySettings.GetQualityLevel();
            var saved = new List<(UniversalRenderPipelineAssetState, UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)>();
            for (int i = 0; i < QualitySettings.count; i++)
                if (QualitySettings.GetRenderPipelineAssetAt(i) is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset u)
                    saved.Add((UniversalRenderPipelineAssetState.Of(u), u));
            try
            {
                RushPerformance.Preview(ladder[0], false, 65f, cam, scene.sun);
                CannonGame.ApplyHaze(cfg, 10f);
                Shader.SetGlobalVector("_CCSeeThrough", Vector4.zero);
                Vector3 mid = at + Vector3.up * 1.3f * cfg.fighterScale;
                // The row from the front, a little above
                RenderLookAA(cam, mid + new Vector3(0f, 2.2f, -9.5f) * cfg.fighterScale, mid, 50f, 1920, 900, 4, "m1_kadeo_lineup");
                // Close: Kadeo's own colours, idle and with the rifle
                Vector3 close = (spots[1] + spots[2]) * 0.5f + Vector3.up * 1.2f * cfg.fighterScale;
                RenderLookAA(cam, close + new Vector3(1.2f, 0.9f, -4.2f) * cfg.fighterScale, close, 40f, 1280, 960, 4, "m1_kadeo_close");
                // His face, and a recoloured one's
                for (int f = 0; f < 2; f++)
                {
                    Vector3 head = spots[f == 0 ? 1 : 3] + Vector3.up * 1.62f * cfg.fighterScale;
                    RenderLookAA(cam, head + new Vector3(0.25f, 0.12f, -1.1f) * cfg.fighterScale, head, 40f, 768, 768, 4, f == 0 ? "m1_kadeo_face" : "m1_kadeo_face_bot");
                }
                // The game's isometric view of the row
                CameraRig iso = cfg.Rig(ViewMode.Isometric);
                PoseIso(cam, iso, at, 1920, 1080);
                Shader.SetGlobalVector("_CCSeeThrough", Vector4.zero);
                FollowCamera.ClipPlanes(iso.distance, out float near, out float far);
                cam.nearClipPlane = near;
                cam.farClipPlane = far;
                CaptureAA(cam, 1920, 1080, 4, "m1_kadeo_iso");
            }
            finally
            {
                QualitySettings.SetQualityLevel(quality, true);
                foreach (var (state, urp) in saved) state.Restore(urp);
                RenderSettings.fog = false;
                UnityEngine.Object.DestroyImmediate(scene.root);
                UnityEngine.Object.DestroyImmediate(cam.gameObject);
            }
            log.AppendLine("rendered m1_kadeo_lineup (fat guy, Kadeo own idle, own with AK running, citizen, boss, thug, citizen running, fat guy boss), m1_kadeo_close, m1_kadeo_iso");
        }

        /// <summary>
        /// Session 14's moves on Kadeo, each frozen part way through its animator state: the three emotes (the third is
        /// the victory dance), the get-ups after a blast from the back and the front (start and middle), and getting onto a
        /// ladder from its roof. For each: the hips' height over the feet and how far the body turns from the fighter's
        /// facing (a fighting game's side-on clip would show about 90), and a render, m1_moves_lineup.
        /// </summary>
        private static void MoveRenders(StringBuilder log)
        {
            CannonSettings cfg = CannonSettings.Current;
            PreviewScene scene = BareScene();
            Vector3 at = new Vector3(4f, 0f, -22f);
            var poses = new List<(string state, float time, string label)>
            {
                ("Emote1", 0.3f, "emote 1 (YMCA)"), ("Emote2", 0.3f, "emote 2"), ("Emote3", 0.25f, "emote 3 (victory)"), ("Emote3", 0.6f, "emote 3 later"),
                ("GetUpFromBack", 0.05f, "get-up from the back, start"), ("GetUpFromBack", 0.5f, "from the back, middle"),
                ("GetUpFromBelly", 0.05f, "get-up from the front, start"), ("GetUpFromBelly", 0.5f, "from the front, middle"),
                ("ClimbDown", 0.5f, "onto a ladder from the roof, middle"),
            };
            float spacing = 2.1f * cfg.fighterScale;
            for (int i = 0; i < poses.Count; i++)
            {
                (string state, float time, string label) = poses[i];
                Vector3 p = at + new Vector3((i - (poses.Count - 1) * 0.5f) * spacing, 0f, 0f);
                FighterView v = FighterView.Create(scene.root.transform, 50 + i, BotNameFor(50 + i), true, Outfits.Citizen(new System.Random(5)), FighterBody.Kadeo);
                // A few frames, so the body has turned to face the camera (the view eases the turn)
                for (int k = 0; k < 10; k++)
                    v.Apply(new SnapFighter { index = (byte)(50 + i), mode = FighterMode.Ground, flags = SnapFlags.Grounded, position = p, yaw = 180f, health = 150 }, 0.1f, null, at);
                v.SettleForPreview();
                Animator anim = v.GetComponentInChildren<Animator>();
                if (anim == null || anim.runtimeAnimatorController == null)
                {
                    log.AppendLine("no fighter animator");
                    break;
                }
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.SetBool(FighterView.Params.Grounded, true);
                if (state.StartsWith("Emote")) anim.SetInteger(FighterView.Params.Emote, state[5] - '0');
                if (state.StartsWith("GetUp"))
                {
                    anim.SetBool(FighterView.Params.Down, true);
                    anim.SetBool(FighterView.Params.DownBack, state == "GetUpFromBack");
                }
                if (state == "ClimbDown")
                {
                    anim.SetBool(FighterView.Params.ClimbDown, true);
                    anim.SetFloat(FighterView.Params.ClimbDownTime, 1f - time);
                }
                int hash = Animator.StringToHash(state);
                bool has = anim.HasState(0, hash);
                if (has)
                {
                    anim.Play(hash, 0, time);
                    anim.Update(0f);
                    anim.Update(0.001f);
                }
                foreach (SkinnedMeshRenderer smr in v.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
                Transform hips = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Hips) : null;
                Transform head = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
                // The way the chest faces: across the shoulders, turned a quarter
                Transform l = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.LeftUpperArm) : null, r = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightUpperArm) : null;
                float turn = float.NaN;
                if (l != null && r != null)
                {
                    Vector3 across = r.position - l.position;
                    across.y = 0f;
                    if (across.sqrMagnitude > 1e-4f) turn = Vector3.SignedAngle(v.transform.forward, Vector3.Cross(across, Vector3.up).normalized, Vector3.up);
                }
                AnimatorStateInfo info = anim.GetCurrentAnimatorStateInfo(0);
                log.AppendLine($"{label}: state {(has ? (info.shortNameHash == hash ? state : "OTHER") : state + " MISSING")}, hips {(hips != null ? hips.position.y - p.y : -1f):0.00} m, " +
                               $"head {(head != null ? head.position.y - p.y : -1f):0.00} m, chest faces {turn:0} deg from the facing");
            }

            Camera cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = scene.sky != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = cfg.skyHorizon;
            cam.gameObject.tag = "MainCamera";
            List<RenderTier> ladder = new List<RenderTier>();
            RushPerformance.BuildLadder(false, cfg, ladder);
            int quality = QualitySettings.GetQualityLevel();
            var saved = new List<(UniversalRenderPipelineAssetState, UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)>();
            for (int i = 0; i < QualitySettings.count; i++)
                if (QualitySettings.GetRenderPipelineAssetAt(i) is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset u)
                    saved.Add((UniversalRenderPipelineAssetState.Of(u), u));
            try
            {
                RushPerformance.Preview(ladder[0], false, 65f, cam, scene.sun);
                CannonGame.ApplyHaze(cfg, 10f);
                Shader.SetGlobalVector("_CCSeeThrough", Vector4.zero);
                Vector3 mid = at + Vector3.up * 1.1f * cfg.fighterScale;
                RenderLookAA(cam, mid + new Vector3(0f, 2.6f, -12.5f) * cfg.fighterScale, mid, 55f, 1920, 820, 4, "m1_moves_lineup");
            }
            finally
            {
                QualitySettings.SetQualityLevel(quality, true);
                foreach (var (state, urp) in saved) state.Restore(urp);
                RenderSettings.fog = false;
                UnityEngine.Object.DestroyImmediate(scene.root);
                UnityEngine.Object.DestroyImmediate(cam.gameObject);
            }
            log.AppendLine("rendered m1_moves_lineup (left to right as listed)");
        }

        private static void RenderLookAA(Camera cam, Vector3 eye, Vector3 lookAt, float fov, int w, int h, int msaa, string name)
        {
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(lookAt - eye, Vector3.up));
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 900f;
            CaptureAA(cam, w, h, msaa, name);
        }

        private static void CaptureAA(Camera cam, int w, int h, int msaa, string name)
        {
            RenderTexture rt = new RenderTexture(w, h, 24) { antiAliasing = msaa };
            cam.targetTexture = rt;
            cam.aspect = w / (float)h;
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        // ------------------------------------------------------------------ the look as web builds draw it (session 10)

        /// <summary>
        /// The owner's "the far view is shown too much pixelated in web" (session 10): the isometric view of a street
        /// fight and two framed cannon views, rendered as a web build sets up the pipeline (Quality level, MSAA or FXAA,
        /// render scale, shadow map, soft or hard shadows, bloom) on a 1080p desktop and a phone (844 x 390 at 1.5x),
        /// at the top of the quality ladder and at its floor, each timed on this machine's GPU (a frame rendered and
        /// read back at a time, so CPU and GPU add up; the editor's renderer, not the browser's). Command line:
        /// -lookTag NAME names the files (Builds/Previews/look/NAME_*.png and NAME.txt; default "now");
        /// -lookStates legacy uses session 9's web settings instead of today's (the ladder that ended at 0.65 with no
        /// anti-aliasing, the Mobile level's hard shadows, a 0.3 m near plane, no fog, no detail culling).
        /// </summary>
        public static void RunLook()
        {
            string tag = Arg("-lookTag") ?? "now";
            string dir = Path.Combine(OutDir, "look");
            Directory.CreateDirectory(dir);
            StringBuilder log = new StringBuilder();
            log.AppendLine("Look probe '" + tag + "' " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ", " + SystemInfo.graphicsDeviceName + " (" + SystemInfo.graphicsDeviceType + ")");
            Step(log, "Look", () => Look(log, dir, tag, Arg("-lookStates") == "legacy"));
            File.WriteAllText(Path.Combine(dir, tag + ".txt"), log.ToString());
            Debug.Log("[CannonCity] look probe\n" + log);
        }

        private static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        private struct LookState
        {
            public string name;
            public RenderTier tier;
            public bool lowTier;
            public int w, h;
        }

        private static List<LookState> LookStates(bool legacy, CannonSettings cfg)
        {
            List<LookState> states = new List<LookState>();
            RenderTier desk, floor, phone, phoneFloor;
            if (legacy)
            {
                // What session 9's RushPerformance did: the WebGL default Quality level ("Mobile", whose pipeline asset
                // has no soft shadows), MSAA 2 in HDR on a desktop; FXAA, LDR and a 1024 map on a phone; and where the
                // ladder ended after 2 s windows under 48 fps: no bloom, no MSAA, no FXAA, scale 0.65, no shadows
                desk = new RenderTier { name = "desktop", quality = "Mobile", msaa = 2, hdr = true, renderScale = 1f, shadowMap = 2048, bloom = true };
                floor = new RenderTier { name = "floor", quality = "Mobile", msaa = 1, hdr = true, renderScale = 0.65f, shadowMap = 0, bloom = false };
                phone = new RenderTier { name = "phone", quality = "Mobile", msaa = 1, fxaa = true, hdr = false, renderScale = 1f, shadowMap = 1024, bloom = true };
                phoneFloor = new RenderTier { name = "phone floor", quality = "Mobile", msaa = 1, hdr = false, renderScale = 0.65f, shadowMap = 0, bloom = false };
            }
            else
            {
                List<RenderTier> ladder = new List<RenderTier>();
                RushPerformance.BuildLadder(false, cfg, ladder);
                desk = ladder[0];
                floor = ladder[ladder.Count - 1];
                RushPerformance.BuildLadder(true, cfg, ladder);
                phone = ladder[0];
                phoneFloor = ladder[ladder.Count - 1];
            }
            states.Add(new LookState { name = "desk", tier = desk, w = 1920, h = 1080 });
            if (!legacy)
            {
                // The top rung with one change undone at a time, for what each costs
                RenderTier t = desk;
                t.msaa = 2;
                t.name = "top, MSAA 2";
                states.Add(new LookState { name = "deskmsaa2", tier = t, w = 1920, h = 1080 });
                t = desk;
                t.shadowMap = 2048;
                t.name = "top, shadows 2048";
                states.Add(new LookState { name = "deskshadow2048", tier = t, w = 1920, h = 1080 });
                t = desk;
                t.softShadows = false;
                t.name = "top, hard shadows";
                states.Add(new LookState { name = "deskhard", tier = t, w = 1920, h = 1080 });
            }
            states.Add(new LookState { name = "deskfloor", tier = floor, w = 1920, h = 1080 });
            states.Add(new LookState { name = "phone", tier = phone, lowTier = true, w = 1266, h = 585 });
            states.Add(new LookState { name = "phonefloor", tier = phoneFloor, lowTier = true, w = 1266, h = 585 });
            return states;
        }

        private static void Look(StringBuilder log, string dir, string tag, bool legacy)
        {
            CannonSettings cfg = CannonSettings.Current;
            PreviewScene scene = BuildPreviewScene(log);
            log.AppendLine($"detail layer: {scene.mapView.DetailPieces} of {scene.mapView.Dressed} pieces");
            Camera cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = scene.sky != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = cfg.skyHorizon;
            cam.gameObject.tag = "MainCamera";
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/CannonCity/Rendering/PostFX.asset");
            UnityEngine.Rendering.Universal.Bloom bloom = null;
            bool bloomWas = false;
            if (profile != null)
            {
                Volume post = new GameObject("PostFX").AddComponent<Volume>();
                post.transform.SetParent(scene.root.transform, false);
                post.isGlobal = true;
                post.sharedProfile = profile;
                if (profile.TryGet(out bloom)) bloomWas = bloom.active;
            }
            MatchViews views = MatchViews.Create(scene.root.transform);
            scene.mapView.ShowClouds(false);
            // Three fighters on City Hall Plaza for an open isometric view (the street one stands behind a building)
            Vector3 plaza = new Vector3(4f, 0f, -22f);
            GunKind[] plazaGuns = { GunKind.AK47, GunKind.Shotgun, GunKind.Uzi };
            for (int i = 0; i < 3; i++)
            {
                FighterView v = FighterView.Create(scene.root.transform, 20 + i, BotNameFor(20 + i), i == 0, i == 1 ? Outfits.Boss(i) : Outfits.Citizen(new System.Random(70 + i)));
                Vector3 at = plaza + new Vector3(i * 3.5f - 3.5f, 0f, (i % 2) * 3f);
                v.Apply(new SnapFighter { index = (byte)(20 + i), mode = FighterMode.Ground, flags = SnapFlags.Grounded, position = at, yaw = 30f + i * 70f, gun = plazaGuns[i], health = 150 }, 0.016f, null, plaza);
                v.SettleForPreview();
                Animator anim = v.GetComponentInChildren<Animator>();
                if (anim != null && anim.runtimeAnimatorController != null)
                {
                    anim.SetBool(FighterView.Params.Armed, true);
                    anim.SetBool(FighterView.Params.Grounded, true);
                    anim.SetFloat(FighterView.Params.MoveZ, i == 1 ? 0.9f : 0f);
                    for (int k = 0; k < 6; k++) anim.Update(0.1f);
                }
                foreach (SkinnedMeshRenderer smr in v.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.forceMatrixRecalculationPerRender = true;
                v.SendMessage("LateUpdate", SendMessageOptions.DontRequireReceiver);
            }
            if (legacy)
            {
                RenderSettings.fog = false;
                cam.layerCullDistances = new float[32];
            }
            else
            {
                CannonGame.ApplyHaze(cfg, 0f);
                MapDresser.CullDetail(cam, cfg.detailCullDistance);
            }

            int quality = QualitySettings.GetQualityLevel();
            List<(UniversalRenderPipelineAssetState state, UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)> saved =
                new List<(UniversalRenderPipelineAssetState, UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)>();
            for (int i = 0; i < QualitySettings.count; i++)
                if (QualitySettings.GetRenderPipelineAssetAt(i) is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset u)
                    saved.Add((UniversalRenderPipelineAssetState.Of(u), u));
            try
            {
                CameraRig iso = cfg.Rig(ViewMode.Isometric);
                string[] viewNames = { "iso", "isoplaza", "cannon", "cannonfar" };
                Texture2D probe = new Texture2D(1, 1, TextureFormat.RGB24, false);
                foreach (LookState s in LookStates(legacy, cfg))
                {
                    // Shadows reach the isometric camera's distance + 25 m (FollowCamera.Follow); the cannon view keeps
                    // that, phones 70% of it
                    RushPerformance.Preview(s.tier, s.lowTier, (iso.distance + 25f) * (s.lowTier ? 0.7f : 1f), cam, scene.sun);
                    if (bloom != null) bloom.active = s.tier.bloom;
                    StringBuilder line = new StringBuilder();
                    line.Append($"{s.name,-10} {s.w}x{s.h} [{s.tier.name}: {s.tier.quality}, MSAA {s.tier.msaa}, FXAA {(s.tier.fxaa ? "on" : "off")}, " +
                                $"scale {s.tier.renderScale:0.00}, shadows {(s.tier.shadowMap <= 0 ? "off" : s.tier.shadowMap + (s.tier.softShadows ? " soft" : " hard"))}, " +
                                $"bloom {(s.tier.bloom ? "on" : "off")}, HDR {(s.tier.hdr ? "on" : "off")}]");
                    foreach (string view in viewNames)
                    {
                        float d;
                        if (view == "iso" || view == "isoplaza")
                        {
                            views.SetAim(false);
                            d = PoseIso(cam, iso, view == "iso" ? scene.focus : plaza, s.w, s.h);
                        }
                        else
                        {
                            Vector3 cannon = MapLayout.Map1.cannons[8] + Vector3.up * 1.5f;
                            d = PoseShot(cam, views, cannon, view == "cannon" ? new Vector3(0f, 0f, 20f) : new Vector3(-150f, 0f, 170f), s.w, s.h);
                        }
                        if (legacy)
                        {
                            cam.nearClipPlane = 0.3f;
                            cam.farClipPlane = 600f;
                        }
                        else
                        {
                            FollowCamera.ClipPlanes(d, out float near, out float far);
                            cam.nearClipPlane = near;
                            cam.farClipPlane = far;
                            CannonGame.ApplyHaze(cfg, d);
                        }
                        RenderTexture rt = new RenderTexture(s.w, s.h, 24) { antiAliasing = Mathf.Max(1, s.tier.msaa) };
                        cam.targetTexture = rt;
                        cam.aspect = s.w / (float)s.h;
                        for (int k = 0; k < 3; k++) cam.Render();
                        // Timed: each frame read back before the next, so the GPU's share counts; the best of four
                        // batches, as the editor's own work comes and goes
                        const int frames = 10;
                        double best = double.MaxValue;
                        for (int batch = 0; batch < 4; batch++)
                        {
                            Stopwatch sw = Stopwatch.StartNew();
                            for (int k = 0; k < frames; k++)
                            {
                                cam.Render();
                                RenderTexture.active = rt;
                                probe.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                                RenderTexture.active = null;
                            }
                            sw.Stop();
                            best = Math.Min(best, sw.Elapsed.TotalMilliseconds / frames);
                        }
                        line.Append($"  {view} {best:0.0} ms");
                        cam.Render();
                        RenderTexture.active = rt;
                        Texture2D tex = new Texture2D(s.w, s.h, TextureFormat.RGB24, false);
                        tex.ReadPixels(new Rect(0, 0, s.w, s.h), 0, 0);
                        tex.Apply();
                        RenderTexture.active = null;
                        cam.targetTexture = null;
                        File.WriteAllBytes(Path.Combine(dir, $"{tag}_{view}_{s.name}.png"), tex.EncodeToPNG());
                        UnityEngine.Object.DestroyImmediate(tex);
                        rt.Release();
                        UnityEngine.Object.DestroyImmediate(rt);
                    }
                    log.AppendLine(line.ToString());
                }
                UnityEngine.Object.DestroyImmediate(probe);
            }
            finally
            {
                QualitySettings.SetQualityLevel(quality, true);
                foreach (var (state, urp) in saved) state.Restore(urp);
                if (bloom != null) bloom.active = bloomWas;
                RenderSettings.fog = false;
                Shader.SetGlobalVector("_CCSeeThrough", Vector4.zero);
                UnityEngine.Object.DestroyImmediate(scene.root);
                UnityEngine.Object.DestroyImmediate(cam.gameObject);
            }
        }

        /// <summary>The isometric follow camera at rest on <paramref name="focus"/>, lens shift included (FollowCamera.Follow), with the see-through hole on the fighter there.</summary>
        private static float PoseIso(Camera cam, CameraRig rig, Vector3 focus, int w, int h)
        {
            float fov = rig.fov;
            float want = CannonSettings.Current.viewAspect, aspect = w / (float)h;
            if (aspect < want) fov = 2f * Mathf.Atan(Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * want / aspect) * Mathf.Rad2Deg;
            Quaternion rot = Quaternion.Euler(rig.pitch, rig.yaw, 0f);
            Vector3 pos = focus - rot * Vector3.forward * rig.distance;
            pos -= rot * Vector3.up * ((rig.screenHeight - 0.5f) * 2f * rig.distance * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad));
            cam.transform.SetPositionAndRotation(pos, rot);
            cam.fieldOfView = fov;
            cam.aspect = aspect;
            Vector3 v = cam.worldToCameraMatrix.MultiplyPoint(focus + Vector3.up * 1.25f);
            float z = Mathf.Max(0.1f, -v.z);
            Shader.SetGlobalVector("_CCSeeThrough", new Vector4(v.x / z, v.y / z, z, CannonSettings.Current.seeThroughRadius / z));
            return rig.distance;
        }

        /// <summary>The fields of a pipeline asset that <see cref="RushPerformance.Preview"/> changes, to put back.</summary>
        private struct UniversalRenderPipelineAssetState
        {
            private float _scale, _shadowDistance;
            private int _msaa, _cascades, _shadowMap;
            private bool _hdr, _depth;

            public static UniversalRenderPipelineAssetState Of(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset u) => new UniversalRenderPipelineAssetState
            {
                _scale = u.renderScale, _shadowDistance = u.shadowDistance, _msaa = u.msaaSampleCount, _cascades = u.shadowCascadeCount,
                _shadowMap = u.mainLightShadowmapResolution, _hdr = u.supportsHDR, _depth = u.supportsCameraDepthTexture,
            };

            public void Restore(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset u)
            {
                u.renderScale = _scale;
                u.shadowDistance = _shadowDistance;
                u.msaaSampleCount = _msaa;
                u.shadowCascadeCount = _cascades;
                u.mainLightShadowmapResolution = _shadowMap;
                u.supportsHDR = _hdr;
                u.supportsCameraDepthTexture = _depth;
            }
        }
    }
}
