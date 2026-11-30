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
            FighterKitBuilder.Build();
            Run();
        }

        [MenuItem("Cannon City/M1 Probe (bot match, lagged net session, previews)", false, 40)]
        public static void Run()
        {
            Directory.CreateDirectory(OutDir);
            StringBuilder log = new StringBuilder();
            log.AppendLine("M1 probe " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            Step(log, "Map", () => MapStats(log));
            Step(log, "Bot match", () => BotMatch(log, 0xC0FFEE12UL));
            Step(log, "Bot match 2", () => BotMatch(log, 0xBADA55UL));
            Step(log, "Net session", () => NetLoop(log));
            Step(log, "Previews", () => Previews(log));
            File.WriteAllText(Path.Combine(OutDir, "m1_probe.txt"), log.ToString());
            Debug.Log("[CannonCity] M1 probe\n" + log);
        }

        private static void Step(StringBuilder log, string name, Action a)
        {
            log.AppendLine().AppendLine("== " + name);
            try { a(); }
            catch (Exception e) { log.AppendLine("EXCEPTION " + e); }
        }

        private static void MapStats(StringBuilder log)
        {
            Stopwatch sw = Stopwatch.StartNew();
            MapLayout map = MapLayout.Map1;
            sw.Stop();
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

        private static void BotMatch(StringBuilder log, ulong seed)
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
            HashSet<uint> grenadeIds = new HashSet<uint>(sim.Pickups.Values.Where(p => p.type == ItemType.Grenade).Select(p => p.id.Value));
            int grenadesTaken = 0;

            int shots = 0, hits = 0, kos = 0, gasKos = 0, blastKos = 0, taken = 0, launches = 0, landings = 0, throws = 0, explosions = 0, heals = 0;
            float firstLanding = -1f, lastLanding = 0f, firstKo = -1f, firstShot = -1f;
            Dictionary<int, int> koByGun = new Dictionary<int, int>();
            double total = 0, worst = 0;
            int ticks = 0;
            var placements = new List<int>();
            Stopwatch sw = new Stopwatch();
            int limit = (int)sim.SecondsToTicks(9f * 60f);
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
                            if (e.b.IsValid && grenadeIds.Contains(e.a.Value)) grenadesTaken++;
                            break;
                        case SimEventKind.PickupAdded: if ((ItemType)e.item == ItemType.Grenade) grenadeIds.Add(e.a.Value); break;
                        case SimEventKind.Launched: launches++; break;
                        case SimEventKind.Landed: landings++; if (firstLanding < 0f) firstLanding = sim.Time; lastLanding = sim.Time; break;
                        case SimEventKind.Thrown: throws++; break;
                        case SimEventKind.Explosion: explosions++; break;
                        case SimEventKind.Healed: heals++; break;
                    }
                sim.Events.Clear();
            }
            Fighter winner = sim.FighterById(sim.Winner);
            placements.Add(1);
            bool placementsOk = placements.Distinct().Count() == placements.Count && placements.Max() == cfg.lobbySize;
            log.AppendLine($"seed {seed:x}: {(sim.Finished ? "finished" : "NOT FINISHED")} after {sim.Time / 60f:0.0} min sim ({ticks} ticks), " +
                           $"match clock {sim.MatchClock / 60f:0.0} min, winner {(winner != null ? winner.name + " (" + winner.skill + ", " + winner.knockouts + " KO)" : "none")}");
            log.AppendLine($"launches {launches}, landings {landings} (first {firstLanding:0.0} s, last {lastLanding:0.0} s), pickups taken {taken}, first shot {firstShot:0.0} s");
            log.AppendLine($"shots {shots}, hits {hits}, throws {throws}, explosions {explosions}, heals/vests {heals}");
            log.AppendLine($"knockouts {kos} (first at {firstKo:0.0} s; gas {gasKos}, blasts/fists {blastKos}; by gun: " +
                           string.Join(", ", koByGun.OrderBy(k => k.Key).Select(k => (k.Key == 0 ? "none" : ((GunKind)k.Key).ToString()) + " " + k.Value)) + ")");
            log.AppendLine($"placements 1..{cfg.lobbySize} each once: {placementsOk}");
            int armed = sim.Fighters.Count(f => f.guns.Any(g => g.kind != GunKind.None) || !f.Alive);
            log.AppendLine($"grenade pickups taken {grenadesTaken}");
            log.AppendLine($"fighters who ever held a gun at the end or were knocked out: {armed}/{sim.Fighters.Count}");
            log.AppendLine($"cost: {total / Math.Max(1, ticks):0.000} ms per tick average (bots + rules), worst {worst:0.00} ms (editor, Mono)");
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
            int seq = 0;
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
                        }
                        else
                        {
                            float a = t * 0.8f;
                            input.SetMove(new Vector2(Mathf.Sin(a), Mathf.Cos(a)));
                            input.SetYaw(a * 40f);
                            if ((int)t % 3 == 0) { input.buttons |= InputButtons.Fire; fireTicks++; }
                            if (seq % 90 == 0) input.buttons |= InputButtons.Jump;
                        }
                        client.SendInput(input);
                    }
                    host.Tick(tick);
                }
                client.Update(frame);
                events += client.Events.Count;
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
                t += frame;
                frames++;
            }
            log.AppendLine($"Local backend 120 ms round trip, ±20 ms jitter, 5% loss; 70 s at 60 fps: in match {client.InMatch}, " +
                           $"snapshots {snaps} ({snaps / 70f:0.0}/s), events {events}, unreliable dropped {backend.Dropped}");
            log.AppendLine($"landed at {landedAt:0.0} s; prediction corrections on foot: {corrections}, mean {(corrections > 0 ? corrSum / corrections : 0f):0.000} m, max {corrMax:0.000} m (fire held {fireTicks} ticks)");
            log.AppendLine($"host upload to this player: {host.BytesPerSecond / 1024f:0.0} KB/s (last second), phase {client.Phase}, alive {client.Alive}");
        }

        private static void Previews(StringBuilder log)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CannonSettings cfg = CannonSettings.Current;
            Light sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = cfg.sunIntensity;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = cfg.ambientSky;
            RenderSettings.ambientEquatorColor = cfg.ambientEquator;
            RenderSettings.ambientGroundColor = cfg.ambientGround;

            GameObject root = new GameObject("Probe");
            MapView mapView = MapView.Build(MapLayout.Map1, root.transform);
            log.AppendLine($"map view: {mapView.MergedFrom} boxes merged into {mapView.MergedTo} renderers");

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
            // Gun placement follows the hand in LateUpdate, which does not run in the editor: place them once
            foreach (FighterView v in root.GetComponentsInChildren<FighterView>())
                v.SendMessage("LateUpdate", SendMessageOptions.DontRequireReceiver);

            Camera cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.78f, 0.98f);
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 900f;

            // The first render after a new scene can come out before the shaders are ready: one to throw away
            Render(cam, focus, cfg.cameraPitch, cfg.cameraDistance, cfg.cameraFov, 320, 180, null, "m1_warmup");
            Render(cam, focus, cfg.cameraPitch, cfg.cameraDistance, cfg.cameraFov, 1280, 720, focus + Vector3.up * 1.25f, "m1_view_landscape");
            Render(cam, focus, cfg.cameraPitch, cfg.portraitDistance, cfg.portraitFov, 720, 1280, focus + Vector3.up * 1.25f, "m1_view_portrait");
            Render(cam, new Vector3(0f, 0f, -120f), Mathf.Min(70f, cfg.cameraPitch + 10f), cfg.cameraDistance * 5.5f, cfg.cameraFov, 1280, 720, null, "m1_view_cannon");
            Render(cam, new Vector3(0f, 0f, -10f), 89.9f, 560f, 50f, 1024, 1024, null, "m1_map_top");
            // Fighter close-up
            Render(cam, focus, 30f, 6f, 40f, 1024, 768, null, "m1_fighters");
            log.AppendLine("rendered m1_view_landscape, m1_view_portrait, m1_view_cannon, m1_map_top, m1_fighters (Builds/Previews)");
            log.AppendLine("fighter kit: " + (FighterKit.Current != null ? FighterKit.Current.guns.Count + " guns, animator " + (FighterKit.Current.animator != null ? FighterKit.Current.animator.name : "none") : "MISSING (toy figures)"));
            UnityEngine.Object.DestroyImmediate(root);
            Shader.SetGlobalVector("_CCSeeThrough", Vector4.zero);
        }

        private static string BotNameFor(int i)
        {
            MatchRandom r = new MatchRandom((ulong)(i + 3));
            return BotNames.Make(ref r);
        }

        private static void Render(Camera cam, Vector3 focus, float pitch, float distance, float fov, int w, int h, Vector3? seeThrough, string name)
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
    }
}
