using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace CannonCity.EditorTools
{
    /// <summary>
    /// Session 15's layout pass, checked headless (-executeMethod CannonCity.EditorTools.LayoutProbe.Run, a few
    /// minutes): the shooter level-design numbers of the city before the pass and after it (<see cref="LayoutMeasure"/>),
    /// then on the map the game builds (CannonSettings.shooterLayout) M1Probe's map numbers, reachability, ladders,
    /// roof edges and cannon arcs, the training's street, one bot match, and renders of both cities from above, over
    /// the street south of City Hall Plaza, over an ordinary block and in the isometric view (Builds/Previews,
    /// *_before for the old city). Report m1_probe_layout.txt.
    /// </summary>
    public static class LayoutProbe
    {
        private const string OutDir = "Builds/Previews";

        [MenuItem("Cannon City/Layout Probe (before and after the layout pass)", false, 41)]
        public static void Run()
        {
            Directory.CreateDirectory(OutDir);
            StringBuilder log = new StringBuilder();
            log.AppendLine("Layout probe " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + $" (CannonSettings.shooterLayout {CannonSettings.Current.shooterLayout})");
            M1Probe.Report = "m1_probe_layout.txt";
            M1Probe.Step(log, "Layout", () => Measures(log));
            M1Probe.Step(log, "Map", () => M1Probe.MapStats(log));
            M1Probe.Step(log, "Training street", () => Training(log));
            M1Probe.Step(log, "Parkour", () => M1Probe.Parkour(log));
            M1Probe.Step(log, "Roof edges", () => M1Probe.RoofEdges(log));
            M1Probe.Step(log, "Cannon arcs", () => M1Probe.Arcs(log));
            M1Probe.Step(log, "Bot match", () => M1Probe.BotMatch(log, 0xC0FFEE12UL));
            M1Probe.Step(log, "Renders", () => Renders(log));
            M1Probe.Report = "m1_probe.txt";
            Debug.Log("[CannonCity] Layout probe\n" + log);
        }

        /// <summary>Both cities side by side (LayoutMeasure), each built apart from the shared Map 1.</summary>
        public static void Measures(StringBuilder log)
        {
            LayoutMeasure.Numbers before = LayoutMeasure.Measure(MapLayout.Make(false), "before");
            LayoutMeasure.Numbers after = LayoutMeasure.Measure(MapLayout.Make(true), "after");
            LayoutMeasure.Report(log, before, after);
        }

        /// <summary>The training's street (MatchSim.TrainingSpot) and whether its run is clear, as the training needs it.</summary>
        private static void Training(StringBuilder log)
        {
            MapLayout map = MapLayout.Map1;
            CannonSettings cfg = CannonSettings.Current;
            MatchSim.TrainingSpot(map, cfg, out Vector3 start, out Vector3 ahead);
            float length = Mathf.Max(cfg.tutorialEnemyDistance, cfg.tutorialSecondGunDistance) + Mathf.Max(0f, cfg.tutorialEnemyStrafe) + 4f;
            bool clear = true;
            for (float s = -3f; s <= length && clear; s += 1f)
            {
                Vector3 p = start + ahead * s;
                clear = map.PlaceAt(p.x, p.z) == null && map.collision.GroundHeight(p.x, p.z, 0.3f, 3f) <= cfg.stepHeight && !map.collision.Blocked(p, 3f, 1.8f, cfg.stepHeight);
            }
            Vector3 eye = start + Vector3.up * 1.25f;
            clear &= map.collision.LineClear(eye, eye + ahead * length, SolidFlags.Shots | SolidFlags.Sight);
            log.AppendLine($"training starts at ({start.x:0}, {start.z:0}) heading ({ahead.x:0}, {ahead.z:0}): its {length:0} m run is {(clear ? "clear" : "NOT CLEAR (the fallback street)")}");
        }

        // ------------------------------------------------------------------ renders

        private static void Renders(StringBuilder log)
        {
            foreach (bool shooter in new[] { false, true })
            {
                string tag = shooter ? "" : "_before";
                MapLayout map = MapLayout.Make(shooter);
                Lit();
                GameObject root = new GameObject("Probe");
                MapView view = MapView.Build(map, root.transform);
                view.ShowClouds(false);
                log.AppendLine($"{(shooter ? "after" : "before")}: {view.MergedFrom} boxes merged into {view.MergedTo} renderers, {view.Dressed} kit pieces placed");
                Camera cam = new GameObject("Camera").AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.backgroundColor = CannonSettings.Current.skyHorizon;
                cam.nearClipPlane = 0.3f;
                cam.farClipPlane = 900f;
                // One to throw away (the first render after a new scene can beat the shaders)
                M1Probe.Render(cam, Vector3.zero, 45f, 60f, 40f, 320, 180, null, "m1_warmup");
                M1Probe.Render(cam, new Vector3(0f, 0f, -10f), 89.9f, 560f, 50f, 1024, 1024, null, "m1_map_top" + tag);
                // M1Probe's district: the street south of City Hall Plaza
                M1Probe.Render(cam, new Vector3(-6f, 0f, -42f), 42f, 70f, 40f, 1280, 720, null, "m1_district" + tag);
                // An ordinary inner block (1, 1) from the south-west, and the isometric view at its courtyard and at a junction
                Vector3 block = new Vector3(MapLayout.BlockMin(1) + MapLayout.BlockSize * 0.5f, 0f, MapLayout.BlockMin(1) + MapLayout.BlockSize * 0.5f);
                Vector3 eye = block + new Vector3(-55f, 62f, -55f);
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(block - eye, Vector3.up));
                cam.fieldOfView = 45f;
                M1Probe.Capture(cam, 1280, 720, "m1_layout_block" + tag);
                CameraRig iso = CannonSettings.Current.Rig(ViewMode.Isometric);
                foreach ((Vector3 at, string name) in new[] { (block, "m1_layout_iso" + tag), (new Vector3(MapLayout.StreetCenter(2), 0f, MapLayout.StreetCenter(2) + 28f), "m1_layout_street" + tag) })
                {
                    cam.transform.SetPositionAndRotation(at + iso.Eye(), Quaternion.Euler(iso.pitch, iso.yaw, 0f));
                    cam.fieldOfView = iso.fov;
                    view.Cutaway(cam.transform.position, at, 10f);
                    M1Probe.Capture(cam, 1280, 720, name);
                    view.Cutaway(cam.transform.position, null, 10f);
                }
                UnityEngine.Object.DestroyImmediate(cam.gameObject);
                UnityEngine.Object.DestroyImmediate(root);
            }
            log.AppendLine("rendered m1_map_top, m1_district, m1_layout_block, m1_layout_iso, m1_layout_street and each _before (Builds/Previews)");
        }

        /// <summary>A new empty scene lit like the game (as M1Probe's preview scene): sun, ambient light, sky, the city shader's globals.</summary>
        private static void Lit()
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
            Shader sky = Shader.Find("CannonCity/Sky");
            if (sky == null) return;
            Material m = new Material(sky);
            m.SetColor("_Top", cfg.skyTop);
            m.SetColor("_Horizon", cfg.skyHorizon);
            m.SetVector("_SunDir", -sun.transform.forward);
            RenderSettings.skybox = m;
        }
    }
}
