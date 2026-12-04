using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CannonCity.EditorTools
{
    /// <summary>
    /// Fills Streamed/CityKit.asset from the art copied out of Pocket Sniper into Assets/ThirdParty: picks the
    /// pieces, measures each one and works out the scale that makes it real size, makes the character materials and
    /// an animator controller with one state per Mixamo clip. Run again after changing the picks. Since session 16
    /// the kit streams in after the first download (Addressables, StreamSetup), so it is no longer in Resources; the
    /// phones' lighter copy, Streamed/CityKitLite.asset, is made from it here too.
    /// Menu Cannon City/Build City Kit, or headless with -executeMethod CannonCity.EditorTools.CityKitBuilder.Build
    /// </summary>
    public static class CityKitBuilder
    {
        public const string KitPath = "Assets/CannonCity/Streamed/CityKit.asset";
        public const string LiteKitPath = "Assets/CannonCity/Streamed/CityKitLite.asset";
        /// <summary>The Blender props that stream with the city (the rest stay in Resources/Props).</summary>
        public const string StreamedPropsDir = "Assets/CannonCity/Streamed/Props";
        private const string GenDir = "Assets/CannonCity/Generated";
        private const string Mini = "Assets/ThirdParty/PolygonMini_City/Prefabs/";

        // Animator state name -> clip file (Up_Animations). States are played by name; there are no transitions
        public static readonly (string state, string file)[] Clips =
        {
            ("Idle", "FatGuy1@Happy Idle"), ("Idle2", "FatGuy1@Idle"), ("Walk", "FatGuy1@Brutal To Happy Walking"),
            ("Run", "FatGuy1@Goofy Running"), ("Carry", "FatGuy1@Jogging With Box"), ("RifleIdle", "FatGuy1@Rifle Idle"),
            ("Shoot", "FatGuy1@Shooting Pistol"), ("ZombieRun", "FatGuy1@Zombie Running"), ("Scratch", "FatGuy1@Zombie Scratch Idle"),
            ("Prone", "hero@Prone Idle (1)"), ("ProneFire", "hero@Prone Firing Rifle (1)"),
        };

        [MenuItem("Cannon City/Build City Kit", false, 30)]
        public static void Build()
        {
            Directory.CreateDirectory(GenDir);
            Directory.CreateDirectory(Path.GetDirectoryName(KitPath));
            CityKit kit = AssetDatabase.LoadAssetAtPath<CityKit>(KitPath);
            if (kit == null)
            {
                kit = ScriptableObject.CreateInstance<CityKit>();
                AssetDatabase.CreateAsset(kit, KitPath);
            }

            // Polygon Mini City is a miniature: buildings at x9 make 3-8 storey blocks next to real-size people
            kit.buildings = Pieces(9f, null, "Buildings/SM_Bld_Apartments_01", "Buildings/SM_Bld_Apartments_02", "Buildings/SM_Bld_Apartments_03",
                "Buildings/SM_Bld_Apartments_04", "Buildings/SM_Bld_Apartments_Block_01", "Buildings/SM_Bld_Apartments_Block_02",
                "Buildings/SM_Bld_OfficeOctagon_01", "Buildings/SM_Bld_OfficeOld_Large_01", "Buildings/SM_Bld_OfficeOld_Small_01",
                "Buildings/SM_Bld_OfficeRound_01", "Buildings/SM_Bld_OfficeSquare_01", "Buildings/SM_Bld_Shop_01", "Buildings/SM_Bld_Shop_02",
                "Buildings/SM_Bld_Shop_03", "Buildings/SM_Bld_Church_01", "Buildings/SM_Bld_CityHall_01", "Buildings/SM_Bld_House_11");
            // Their diorama plinth (about the bottom seventh) goes under the pavement
            foreach (CityKit.Piece p in kit.buildings) p.sink = p.size.y * 0.14f;
            kit.tallBuildings = PiecesAt(1.4f, new[]
            {
                "Assets/ThirdParty/Buildings/ddd/Building 6-10/Skyscraper1_1.fbx", "Assets/ThirdParty/Buildings/ddd/Building 6-10/Skyscraper2_1.fbx",
                "Assets/ThirdParty/Buildings/ddd/Building 6-10/Skyscraper3_1.fbx", "Assets/ThirdParty/Buildings/ddd/Building 6-10/Skyscraper4_1.fbx",
                "Assets/ThirdParty/Buildings/ddd/Building 6-10/Skyscraper5_1.fbx",
            });
            kit.streetLights = Pieces(0f, 5f, "Props/SM_Prop_StreetLight_01", "Props/SM_Prop_StreetLight_02");
            kit.trees = Pieces(0f, 6.5f, "Environment/SM_Env_Generic_Tree_01", "Environment/SM_Env_Generic_Tree_02", "Environment/SM_Env_Generic_Tree_03",
                "Environment/SM_Env_Generic_Tree_05", "Environment/SM_Env_Generic_Tree_07", "Environment/SM_Env_Generic_Tree_08");
            kit.sidewalkProps = new List<CityKit.Piece>();
            kit.sidewalkProps.AddRange(Pieces(0f, 1.1f, "Props/SM_Prop_ParkBench_01"));
            kit.sidewalkProps.AddRange(Pieces(0f, 0.9f, "Props/SM_Prop_FireHydrant_01"));
            kit.sidewalkProps.AddRange(Pieces(0f, 1.3f, "Props/SM_Prop_MailBox_01", "Props/SM_Prop_RubbishBin_01"));
            kit.sidewalkProps.AddRange(Pieces(0f, 2.3f, "Props/SM_Prop_HotdogCart_01", "Props/SM_Prop_PhoneBooth_01"));
            kit.sidewalkProps.AddRange(Pieces(0f, 1.6f, "Props/SM_Prop_Dumpster_Closed_01", "Props/SM_Prop_Planter_01"));
            kit.rooftopProps = new List<CityKit.Piece>();
            // Rooftop pieces share the buildings' miniature scale
            kit.rooftopProps.AddRange(Pieces(9f, null, "Props/SM_Prop_Billboard_Base_01_Burger", "Props/SM_Prop_Billboard_Base_01_Car",
                "Props/SM_Prop_Billboard_Base_01_City", "Props/SM_Prop_Billboard_Base_01_Donut", "Props/SM_Prop_Billboard_Base_01_Pizza",
                "Props/SM_Prop_WaterTower_01", "Props/SM_Prop_Sign_Burger_01", "Props/SM_Prop_Sign_Coffee_01",
                "Props/SM_Prop_SatDish_01", "Props/SM_Prop_Aircon_01"));
            // Mini City cars at about x3.2 are real size; buses and trucks a little longer
            kit.cars = Pieces(3.2f, null, "Vehicles/SM_Veh_Car_Medium_01", "Vehicles/SM_Veh_Car_Muscle_01", "Vehicles/SM_Veh_Car_Police_01",
                "Vehicles/SM_Veh_Car_Sedan_01", "Vehicles/SM_Veh_Car_Small_01", "Vehicles/SM_Veh_Car_Taxi_01", "Vehicles/SM_Veh_Car_Van_01",
                "Vehicles/SM_Veh_Convertable_01", "Vehicles/SM_Veh_Pickup_01", "Vehicles/SM_Veh_Car_Ambo_01");
            kit.bigVehicles = Pieces(4.4f, null, "Vehicles/SM_Veh_Bus_01", "Vehicles/SM_Veh_SchoolBus_01", "Vehicles/SM_Veh_Truck_01_Delivery",
                "Vehicles/SM_Veh_Truck_01_Garbage", "Vehicles/SM_Veh_Firetruck_01");
            kit.trafficLight = Pieces(0f, 5.5f, "Props/SM_Prop_TrafficLight_01").FirstOrDefault();
            kit.busStop = Pieces(0f, 2.7f, "Props/SM_Prop_BusStop_01").FirstOrDefault();
            kit.hotdogCart = Pieces(0f, 2.3f, "Props/SM_Prop_HotdogCart_01").FirstOrDefault();
            kit.deliveryTruck = Pieces(4.4f, null, "Vehicles/SM_Veh_Truck_01_Delivery").FirstOrDefault();
            kit.clouds = Pieces(14f, null, "Environment/SM_Env_Generic_Cloud_01", "Environment/SM_Env_Generic_Cloud_02", "Environment/SM_Env_Generic_Cloud_03");
            kit.skybox = SkyMaterial();

            // Cannon City's props: Map 1's layout keeps the collision boxes, MapView fits these to them
            kit.dumpster = Pieces(0f, 1.4f, "Props/SM_Prop_Dumpster_Closed_01").FirstOrDefault();
            kit.planter = Pieces(0f, 0.9f, "Props/SM_Prop_Planter_01").FirstOrDefault();
            kit.barrier = Pieces(0f, 1.1f, "Props/SM_Prop_Barrier_01").FirstOrDefault();
            kit.petrolPump = Pieces(0f, 2f, "Props/SM_Prop_PetrolPump_01").FirstOrDefault();
            kit.fountain = Pieces(0f, 2.4f, "Props/SM_Prop_Fountain_01").FirstOrDefault();
            kit.bushes = Pieces(0f, 1.3f, "Environment/SM_Env_Generic_Bush_01", "Environment/SM_Env_Generic_Bush_02");
            kit.cones = Pieces(0f, 0.75f, "Props/SM_Prop_Roadcone_01");
            // Mini City's cardboard box: the storage pack's crates use a vertex-colour surface shader with no URP version
            kit.crate = Pieces(0f, 1.3f, "Props/SM_Prop_CardboardBox_01").FirstOrDefault();
            kit.postProfile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(UrpSetup.ProfilePath);
            // Cannon City has its own fighters, guns and synthesised sounds: none of Ricochet Rush's ship with the kit
            kit.sniperRifle = null;
            kit.guns = new List<CityKit.Gun>();
            kit.playerModel = null;
            kit.characterModel = null;
            kit.characterAnimator = null;
            kit.outfitMaterial = null;
            kit.enemyMaterial = kit.bossMaterial = null;
            kit.civilianMaterials = new List<Material>();
            kit.barrel = null;
            kit.barrelMaterial = null;

            kit.hitEffect = Prefab("CartoonyPunchExtreme");
            kit.killPopEffect = Prefab("KaPow");
            kit.explosionEffect = Prefab("explosion_stylized_medium_originalFire");
            // Only the three MatchEffects uses: the others (Ricochet Rush's muzzle, sparks, dust, confetti, sparkles,
            // the shocked emoji) were shipped and never shown (session 16)
            kit.muzzleEffect = kit.sparkEffect = kit.dustEffect = kit.confettiEffect = kit.sparkleEffect = kit.startleEffect = null;
            kit.glassWindow = null;
            kit.props = StreamedProps();
            kit.rifleShot = kit.bodyHit = kit.explosion = kit.headshot = kit.glassBreak = kit.levelComplete = kit.missed = null;
            kit.extra = new List<AudioClip>();

            BuildLook(kit);
            MakeReadable(pieces: kit);
            UrpSetup.PostProfile();

            EditorUtility.SetDirty(kit);
            BuildLiteKit(kit);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CannonCity] City kit: {kit.buildings.Count} buildings, {kit.tallBuildings.Count} towers, {kit.cars.Count} cars, " +
                      $"{kit.bigVehicles.Count} big vehicles, {kit.sidewalkProps.Count} props, {kit.trees.Count} trees, {kit.streetLights.Count} lights, " +
                      $"{kit.props.Count} Blender props, effects {(kit.hitEffect != null && kit.explosionEffect != null && kit.killPopEffect != null ? "ok" : "MISSING")}");
        }

        /// <summary>The Blender city props in <see cref="StreamedPropsDir"/> (water towers, poles, awnings, fire escapes, solar panels).</summary>
        private static List<GameObject> StreamedProps()
        {
            var props = new List<GameObject>();
            if (!Directory.Exists(StreamedPropsDir)) return props;
            foreach (string file in Directory.GetFiles(StreamedPropsDir, "*.fbx"))
            {
                GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(file.Replace('\\', '/'));
                if (go != null) props.Add(go);
            }
            props.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return props;
        }

        /// <summary>
        /// The phones' lighter kit (owner, session 16): the same city without the skyscraper pack (MapDresser then takes
        /// Mini City blocks for the tall buildings and the skyline) and without the art pack's effects (the game's own
        /// procedural ones stay), with only the toon materials its pieces use, so nothing of the towers comes along.
        /// </summary>
        private static void BuildLiteKit(CityKit kit)
        {
            CityKit lite = AssetDatabase.LoadAssetAtPath<CityKit>(LiteKitPath);
            if (lite == null)
            {
                lite = ScriptableObject.CreateInstance<CityKit>();
                AssetDatabase.CreateAsset(lite, LiteKitPath);
            }
            EditorUtility.CopySerialized(kit, lite);
            lite.name = Path.GetFileNameWithoutExtension(LiteKitPath);
            lite.tallBuildings = new List<CityKit.Piece>();
            lite.hitEffect = lite.killPopEffect = lite.explosionEffect = null;
            var pieces = new List<CityKit.Piece>();
            pieces.AddRange(lite.buildings);
            pieces.AddRange(lite.streetLights);
            pieces.AddRange(lite.trees);
            pieces.AddRange(lite.sidewalkProps);
            pieces.AddRange(lite.rooftopProps);
            pieces.AddRange(lite.cars);
            pieces.AddRange(lite.bigVehicles);
            pieces.AddRange(lite.clouds);
            pieces.AddRange(lite.bushes);
            pieces.AddRange(lite.cones);
            pieces.AddRange(new[] { lite.trafficLight, lite.busStop, lite.hotdogCart, lite.deliveryTruck, lite.crate, lite.dumpster, lite.planter, lite.barrier, lite.petrolPump, lite.fountain });
            var used = new HashSet<Material>();
            foreach (CityKit.Piece p in pieces)
            {
                if (p == null || p.prefab == null) continue;
                foreach (Renderer r in p.prefab.GetComponentsInChildren<Renderer>(true))
                foreach (Material m in r.sharedMaterials)
                    if (m != null) used.Add(m);
            }
            var from = new List<Material>();
            var to = new List<Material>();
            for (int i = 0; i < kit.lookFrom.Count && i < kit.lookTo.Count; i++)
            {
                if (!used.Contains(kit.lookFrom[i])) continue;
                from.Add(kit.lookFrom[i]);
                to.Add(kit.lookTo[i]);
            }
            lite.lookFrom = from;
            lite.lookTo = to;
            lite.ResetLook();
            EditorUtility.SetDirty(lite);
            Debug.Log($"[CannonCity] Lite city kit (phones): {lite.buildings.Count} buildings, no towers, {to.Count} of {kit.lookTo.Count} toon materials, no art pack effects");
        }

        /// <summary>
        /// The city is put together at run time and static-batched there (StaticBatchingUtility), which needs the
        /// pieces' meshes readable on the CPU: a few hundred kilobytes for a few dozen draw calls instead of hundreds.
        /// </summary>
        private static void MakeReadable(CityKit pieces)
        {
            var all = new List<CityKit.Piece>();
            all.AddRange(pieces.buildings);
            all.AddRange(pieces.tallBuildings);
            all.AddRange(pieces.streetLights);
            all.AddRange(pieces.trees);
            all.AddRange(pieces.sidewalkProps);
            all.AddRange(pieces.rooftopProps);
            all.AddRange(pieces.cars);
            all.AddRange(pieces.bigVehicles);
            all.AddRange(pieces.bushes);
            all.AddRange(pieces.cones);
            all.AddRange(pieces.clouds);
            all.AddRange(new[] { pieces.trafficLight, pieces.busStop, pieces.hotdogCart, pieces.crate, pieces.dumpster, pieces.planter, pieces.barrier, pieces.petrolPump, pieces.fountain });
            var paths = new HashSet<string>();
            foreach (CityKit.Piece p in all)
            {
                if (p == null || p.prefab == null) continue;
                foreach (MeshFilter mf in p.prefab.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null) paths.Add(AssetDatabase.GetAssetPath(mf.sharedMesh));
            }
            int changed = 0;
            foreach (string path in paths)
            {
                if (!(AssetImporter.GetAtPath(path) is ModelImporter mi) || mi.isReadable) continue;
                mi.isReadable = true;
                mi.SaveAndReimport();
                changed++;
            }
            Debug.Log($"[CannonCity] City kit: {paths.Count} models, {changed} made readable for static batching");
            MipmapAtlas();
        }

        /// <summary>
        /// Polygon Mini City's atlas came without mipmaps, so far pieces sampled its window panes and stripes one
        /// texel in many and sparkled (session 10, "the far view is shown too much pixelated"). Its colour swatches are
        /// 32 texels, so mips only start mixing neighbours five levels down, on pieces a few pixels big.
        /// </summary>
        private static void MipmapAtlas()
        {
            const string atlas = "Assets/ThirdParty/PolygonMini_City/Materials/PolygonMinis_Texture_01.png";
            if (!(AssetImporter.GetAtPath(atlas) is TextureImporter ti) || ti.mipmapEnabled) return;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();
            Debug.Log("[CannonCity] City kit: mipmaps on for " + atlas);
        }

        /// <summary>
        /// The bright look: every material the placed pieces use gets a toon copy with the same texture (the packs'
        /// URP Lit versions read dark and greasy: metallic windows reflecting nothing, grey shade). The skyscrapers'
        /// tiny palette texture also gets a recoloured, point-filtered copy: its lime-yellow frame colour bled into
        /// every edge as a yellow-green outline.
        /// </summary>
        private static void BuildLook(CityKit kit)
        {
            string dir = GenDir + "/Look";
            Directory.CreateDirectory(dir);
            Texture2D towerPalette = TowerPalette(dir);
            var pieces = new List<CityKit.Piece>();
            pieces.AddRange(kit.buildings);
            pieces.AddRange(kit.tallBuildings);
            pieces.AddRange(kit.streetLights);
            pieces.AddRange(kit.trees);
            pieces.AddRange(kit.sidewalkProps);
            pieces.AddRange(kit.rooftopProps);
            pieces.AddRange(kit.cars);
            pieces.AddRange(kit.bigVehicles);
            pieces.AddRange(kit.clouds);
            pieces.AddRange(kit.bushes);
            pieces.AddRange(kit.cones);
            pieces.AddRange(new[] { kit.trafficLight, kit.busStop, kit.hotdogCart, kit.deliveryTruck, kit.crate, kit.dumpster, kit.planter, kit.barrier, kit.petrolPump, kit.fountain });
            var from = new List<Material>();
            var to = new List<Material>();
            var models = new List<GameObject>();
            foreach (CityKit.Piece p in pieces) if (p != null && p.prefab != null) models.Add(p.prefab);
            if (kit.playerModel != null) models.Add(kit.playerModel);
            foreach (CityKit.Gun g in kit.guns) if (g.prefab != null) models.Add(g.prefab);
            foreach (GameObject model in models)
            {
                // Each skyscraper has its own copies of its flat-coloured materials: each gets its own frame colour
                int tower = kit.tallBuildings.FindIndex(t => t.prefab == model);
                bool cloud = kit.clouds.Exists(c => c.prefab == model);
                foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is ParticleSystemRenderer) continue;
                    foreach (Material m in r.sharedMaterials)
                    {
                        if (m == null || from.Contains(m) || m.shader != null && m.shader.name.StartsWith("CannonCity/")) continue;
                        from.Add(m);
                        to.Add(ToonCopy(m, dir, towerPalette, cloud, tower));
                    }
                }
            }
            kit.lookFrom = from;
            kit.lookTo = to;
            kit.ResetLook();
            Debug.Log($"[CannonCity] City look: {to.Count} toon materials, tower palette {(towerPalette != null ? "recoloured" : "MISSING")}");
        }

        // Skyscraper frames instead of their lime yellow: cream, ice blue, peach, mint, lilac
        private static readonly Color[] TowerFrames =
        {
            new Color(0.96f, 0.93f, 0.86f), new Color(0.88f, 0.94f, 1f), new Color(0.98f, 0.80f, 0.66f),
            new Color(0.80f, 0.94f, 0.85f), new Color(0.87f, 0.84f, 0.97f)
        };

        private static Material ToonCopy(Material src, string dir, Texture2D towerPalette, bool cloud, int tower)
        {
            Texture tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : null;
            if (tex == null && src.HasProperty("_MainTex")) tex = src.GetTexture("_MainTex");
            Color color = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white;
            if (tex != null && tex.name == "City_color_map" && towerPalette != null) tex = towerPalette;
            if (tower >= 0 && tex == null)
            {
                // The towers' flat colours: lime frames, navy glass, near-black trims
                Color.RGBToHSV(color, out float h, out float s, out float v);
                if (s > 0.6f && h > 0.12f && h < 0.25f) color = TowerFrames[tower % TowerFrames.Length];
                else if (h > 0.55f && h < 0.72f && v < 0.6f) color = Color.Lerp(new Color(0.30f, 0.60f, 0.92f), new Color(0.40f, 0.72f, 0.95f), (tower % 3) / 2f);
                else if (v < 0.1f) color = new Color(0.24f, 0.27f, 0.34f);
            }
            string source = AssetDatabase.GetAssetPath(src);
            string safe = new string(src.name.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());
            // Stable across editor sessions (string.GetHashCode is not guaranteed to be)
            uint hash = 2166136261;
            foreach (char ch in source + "|" + src.name) hash = (hash ^ ch) * 16777619;
            string path = $"{dir}/{safe}_{hash:x8}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("CannonCity/ToonLit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", src.HasProperty("_BaseMap") ? src.GetTextureScale("_BaseMap") : Vector2.one);
            m.SetTextureOffset("_BaseMap", src.HasProperty("_BaseMap") ? src.GetTextureOffset("_BaseMap") : Vector2.zero);
            color.a = 1f;
            m.SetColor("_BaseColor", color);
            m.SetColor("_Color", color);
            m.SetFloat("_Toon", 1f);
            // Plenty of sky light on every face and a light, lilac shade: sunny cartoon, not gloomy PBR
            m.SetFloat("_LitAmbient", cloud ? 1f : 0.8f);
            m.SetColor("_ShadowTint", cloud ? Color.white : new Color(0.84f, 0.82f, 0.94f));
            m.SetFloat("_Wrap", 0.5f);
            m.SetFloat("_Rim", 0.12f);
            m.SetFloat("_SpecIntensity", 0.05f);
            // The packs' emission maps are their lit windows: they glow when a district is at night
            Texture windows = src.HasProperty("_EmissionMap") ? src.GetTexture("_EmissionMap") : null;
            m.SetTexture("_NightMap", windows);
            m.SetFloat("_NightGlow", windows != null ? 2.2f : 0f);
            m.SetColor("_EmissionColor", cloud ? new Color(0.25f, 0.27f, 0.3f) : Color.black);
            if (cloud) m.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// The skyscrapers' 4 x 4 palette, recoloured: cream frames instead of lime yellow, bright sky-blue glass instead
        /// of navy, blues instead of the greens; point filtered so no cell bleeds into its neighbour.
        /// </summary>
        private static Texture2D TowerPalette(string dir)
        {
            const string src = "Assets/ThirdParty/Buildings/ddd/Building 6-10/City_color_map.png";
            if (!File.Exists(src)) return null;
            string dst = dir + "/TowerPalette.png";
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(src));
            var swap = new Dictionary<int, int>
            {
                { 0xDDE734, 0xF6F1E4 }, { 0x79B934, 0x9AD6F2 }, { 0x6AA12F, 0x63B4E6 }, { 0x38612B, 0x3277BE },
                { 0x071A53, 0x3F86DA }, { 0x2E2E2E, 0x5A6272 }
            };
            Color32[] px = t.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                int rgb = (px[i].r << 16) | (px[i].g << 8) | px[i].b;
                if (!swap.TryGetValue(rgb, out int n)) continue;
                px[i] = new Color32((byte)(n >> 16), (byte)(n >> 8), (byte)n, 255);
            }
            t.SetPixels32(px);
            t.Apply();
            File.WriteAllBytes(dst, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(dst) is TextureImporter imp)
            {
                imp.filterMode = FilterMode.Point;
                imp.mipmapEnabled = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
        }

        /// <summary>
        /// Works out, in the rifle prefab's own space (unscaled), which way the muzzle points (the barrel's thin end
        /// of the longest axis, not the bulky stock), which way is up, and where the scope's eyepiece is (the rear
        /// end of the highest part), so the game can lay the rifle along the shot with the scope at the camera.
        /// </summary>
        private static void AddGun(CityKit kit, string file, string title, string perk, int power, float assist)
        {
            CityKit.Piece p = PieceAt($"Assets/ThirdParty/Low Poly Guns/Prefabs/Guns/{file}.prefab", 1f, 0f);
            if (p == null) return;
            Measure(p.prefab, out Vector3 forward, out Vector3 up, out Vector3 eye, out float length);
            kit.guns.Add(new CityKit.Gun
            {
                title = title, perk = perk, powerBonus = power, assistBonus = assist, prefab = p.prefab,
                scale = 1.25f / Mathf.Max(0.001f, length), forward = forward, up = up, eye = eye, length = length
            });
        }

        private static void MeasureRifle(CityKit kit)
        {
            Measure(kit.sniperRifle.prefab, out kit.rifleForward, out kit.rifleUp, out kit.rifleEye, out kit.rifleLength);
        }

        private static void Measure(GameObject prefab, out Vector3 rifleForward, out Vector3 rifleUp, out Vector3 rifleEye, out float rifleLength)
        {
            rifleForward = Vector3.forward;
            rifleUp = Vector3.up;
            rifleEye = Vector3.zero;
            rifleLength = 1f;
            var pts = new List<Vector3>();
            Matrix4x4 toRoot = prefab.transform.worldToLocalMatrix;
            foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Matrix4x4 m = toRoot * mf.transform.localToWorldMatrix;
                foreach (Vector3 v in mf.sharedMesh.vertices) pts.Add(m.MultiplyPoint3x4(v));
            }
            if (pts.Count == 0) return;
            Vector3 min = pts[0], max = pts[0];
            foreach (Vector3 p in pts) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
            Vector3 size = max - min;
            int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            int upAxis = axis == 1 ? 2 : 1;
            int side = 3 - axis - upAxis;
            // Cross-section of the last eighth at each end: the muzzle end is the thin one
            float SectionAt(bool high)
            {
                float lo = float.MaxValue, hi = float.MinValue, lo2 = float.MaxValue, hi2 = float.MinValue;
                float edge = high ? max[axis] - size[axis] * 0.12f : min[axis] + size[axis] * 0.12f;
                foreach (Vector3 p in pts)
                {
                    if (high ? p[axis] < edge : p[axis] > edge) continue;
                    lo = Mathf.Min(lo, p[upAxis]); hi = Mathf.Max(hi, p[upAxis]);
                    lo2 = Mathf.Min(lo2, p[side]); hi2 = Mathf.Max(hi2, p[side]);
                }
                return (hi - lo) * (hi2 - lo2);
            }
            float sign = SectionAt(true) < SectionAt(false) ? 1f : -1f;
            Vector3 forward = Vector3.zero, up = Vector3.zero;
            forward[axis] = sign;
            up[upAxis] = 1f;
            // The eyepiece: the rear end of the top tenth of the rifle (the scope)
            float topEdge = max[upAxis] - size[upAxis] * 0.12f;
            float rear = float.MaxValue;
            Vector3 eye = (min + max) * 0.5f;
            foreach (Vector3 p in pts)
            {
                if (p[upAxis] < topEdge) continue;
                float along = p[axis] * sign;
                if (along >= rear) continue;
                rear = along;
                eye = p;
            }
            eye[upAxis] = max[upAxis] - size[upAxis] * 0.06f;
            rifleForward = forward;
            rifleUp = up;
            rifleEye = eye;
            rifleLength = size[axis];
        }

        /// <summary>Mini City pieces: fixed <paramref name="scale"/>, or scaled so the height is <paramref name="height"/>.</summary>
        private static List<CityKit.Piece> Pieces(float scale, float? height, params string[] miniPaths) =>
            miniPaths.Select(p => PieceAt(Mini + p + ".prefab", scale, height ?? 0f)).Where(p => p != null).ToList();

        private static List<CityKit.Piece> PiecesAt(float scale, string[] paths) =>
            paths.Select(p => PieceAt(p, scale, 0f)).Where(p => p != null).ToList();

        private static CityKit.Piece PieceAt(string path, float scale, float height)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning("[CannonCity] City kit: missing " + path);
                return null;
            }
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            Bounds b = Measure(go);
            float s = height > 0f ? height / Mathf.Max(0.001f, b.size.y) : scale;
            RoofProfile(go, b, 1f / Mathf.Max(1e-4f, s), out float roof, out float flat, out float raised);
            Object.DestroyImmediate(go);
            return new CityKit.Piece
            {
                prefab = prefab, scale = s, size = b.size * s,
                baseOffset = new Vector3(b.center.x, b.min.y, b.center.z) * s,
                roof = roof * s, flat = flat, raised = raised
            };
        }

        /// <summary>
        /// The top of a model seen from above (session 11): on a 16 x 16 grid over its bounds, the highest surface at
        /// each point; <paramref name="roof"/> is the median of those heights above the bounds' bottom (unscaled),
        /// <paramref name="flat"/> the share within a metre of it and <paramref name="raised"/> the share more than
        /// 1.5 m above it, in game metres (<paramref name="metre"/>: one game metre in the model's units).
        /// </summary>
        private static void RoofProfile(GameObject go, Bounds b, float metre, out float roof, out float flat, out float raised)
        {
            roof = flat = raised = 0f;
            List<Vector3> tris = new List<Vector3>(8192);
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>())
            {
                Mesh mesh = mf.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                Matrix4x4 w = mf.transform.localToWorldMatrix;
                Vector3[] v = mesh.vertices;
                int[] t = mesh.triangles;
                for (int i = 0; i < t.Length; i++) tris.Add(w.MultiplyPoint3x4(v[t[i]]));
            }
            if (tris.Count == 0) return;
            const int N = 16;
            List<float> tops = new List<float>(N * N);
            for (int gz = 0; gz < N; gz++)
            for (int gx = 0; gx < N; gx++)
            {
                float x = Mathf.Lerp(b.min.x, b.max.x, (gx + 0.5f) / N), z = Mathf.Lerp(b.min.z, b.max.z, (gz + 0.5f) / N);
                float top = float.NegativeInfinity;
                for (int i = 0; i + 2 < tris.Count; i += 3)
                {
                    Vector3 a = tris[i], c = tris[i + 1], d = tris[i + 2];
                    // Barycentric weights of (x, z) in the triangle's footprint
                    float den = (c.z - d.z) * (a.x - d.x) + (d.x - c.x) * (a.z - d.z);
                    if (Mathf.Abs(den) < 1e-9f) continue;
                    float u = ((c.z - d.z) * (x - d.x) + (d.x - c.x) * (z - d.z)) / den;
                    float w2 = ((d.z - a.z) * (x - d.x) + (a.x - d.x) * (z - d.z)) / den;
                    if (u < 0f || w2 < 0f || u + w2 > 1f) continue;
                    float y = u * a.y + w2 * c.y + (1f - u - w2) * d.y;
                    if (y > top) top = y;
                }
                if (!float.IsNegativeInfinity(top)) tops.Add(top - b.min.y);
            }
            if (tops.Count == 0) return;
            tops.Sort();
            roof = tops[tops.Count / 2];
            int near = 0, above = 0;
            foreach (float h in tops)
            {
                if (Mathf.Abs(h - roof) <= metre) near++;
                if (h > roof + 1.5f * metre) above++;
            }
            flat = near / (float)tops.Count;
            raised = above / (float)tops.Count;
        }

        private static Bounds Measure(GameObject go)
        {
            Renderer[] rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(Vector3.zero, Vector3.one);
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs)
                if (!(r is ParticleSystemRenderer)) b.Encapsulate(r.bounds);
            return b;
        }

        private static float MeasureHeight(GameObject model)
        {
            if (model == null) return 1.8f;
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            go.transform.localScale = Vector3.one;
            float h = Measure(go).size.y;
            Object.DestroyImmediate(go);
            return h;
        }

        private static RuntimeAnimatorController BuildAnimator()
        {
            string path = GenDir + "/Pedestrian.controller";
            AssetDatabase.DeleteAsset(path);
            AnimatorController ac = AnimatorController.CreateAnimatorControllerAtPath(path);
            AnimatorStateMachine sm = ac.layers[0].stateMachine;
            foreach (var (state, file) in Clips)
            {
                string fbx = Find(file, "Assets/ThirdParty/Up_Animations", "t:Model");
                AnimationClip clip = fbx == null ? null : AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>()
                    .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                if (clip == null)
                {
                    Debug.LogWarning("[CannonCity] City kit: no clip for " + state + " (" + file + ")");
                    continue;
                }
                AnimatorState s = sm.AddState(state);
                s.motion = clip;
                if (state == "Idle") sm.defaultState = s;
            }
            return ac;
        }

        /// <summary>A bright cartoon-blue procedural sky; the camera clears to it and the fog matches its horizon.</summary>
        private static Material SkyMaterial()
        {
            string path = GenDir + "/Sky.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Skybox/Procedural"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetFloat("_SunSize", 0.035f);
            m.SetFloat("_SunSizeConvergence", 6f);
            m.SetFloat("_AtmosphereThickness", 0.75f);
            m.SetColor("_SkyTint", new Color(0.42f, 0.66f, 1f));
            m.SetColor("_GroundColor", new Color(0.62f, 0.72f, 0.82f));
            m.SetFloat("_Exposure", 1.35f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material ToonMaterial(string name, Color color)
        {
            string path = GenDir + "/Character_" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("CannonCity/ToonLit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetColor("_Color", color);
            m.SetFloat("_Toon", 1f);
            m.SetFloat("_Rim", 0.35f);
            m.SetFloat("_LitAmbient", 0.55f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static GameObject Prefab(string name)
        {
            string p = Find(name, "Assets/ThirdParty", "t:Prefab");
            if (p == null) Debug.LogWarning("[CannonCity] City kit: no effect " + name);
            return p == null ? null : AssetDatabase.LoadAssetAtPath<GameObject>(p);
        }

        private static AudioClip Clip(string namePart)
        {
            string p = Find(namePart, "Assets/ThirdParty", "t:AudioClip");
            if (p == null) Debug.LogWarning("[CannonCity] City kit: no sound " + namePart);
            return p == null ? null : AssetDatabase.LoadAssetAtPath<AudioClip>(p);
        }

        /// <summary>First asset in <paramref name="folder"/> whose file name contains <paramref name="namePart"/>.</summary>
        private static string Find(string namePart, string folder, string filter)
        {
            foreach (string guid in AssetDatabase.FindAssets(filter, new[] { folder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(p).Contains(namePart)) return p;
            }
            return null;
        }
    }
}
