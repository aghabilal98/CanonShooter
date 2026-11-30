using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CannonCity.EditorTools
{
    /// <summary>
    /// Fills Resources/CityKit.asset from the art copied out of Pocket Sniper into Assets/ThirdParty: picks the
    /// pieces, measures each one and works out the scale that makes it real size, makes the character materials and
    /// an animator controller with one state per Mixamo clip. Run again after changing the picks.
    /// Menu Cannon City/Build City Kit, or headless with -executeMethod CannonCity.EditorTools.CityKitBuilder.Build
    /// </summary>
    public static class CityKitBuilder
    {
        public const string KitPath = "Assets/CannonCity/Resources/CityKit.asset";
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

            kit.barrel = PieceAt("Assets/ThirdParty/models/New folder/BarrelDanger.fbx", 0f, 1.25f);
            kit.barrelMaterial = ToonMaterial("Barrel", Color.white);
            kit.barrelMaterial.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/models/New folder/BarrelTexture.png"));
            kit.barrelMaterial.SetFloat("_LitAmbient", 0.6f);
            // Mini City's cardboard box: the storage pack's crates use a vertex-colour surface shader with no URP version
            kit.crate = Pieces(0f, 1.3f, "Props/SM_Prop_CardboardBox_01").FirstOrDefault();
            kit.postProfile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(UrpSetup.ProfilePath);
            // The player and his rifle, as in Pocket Sniper: the hero lying prone with a Dragunov
            kit.sniperRifle = PieceAt("Assets/ThirdParty/Low Poly Guns/Prefabs/Guns/Dragunov.prefab", 1f, 0f);
            if (kit.sniperRifle != null)
            {
                float length = Mathf.Max(kit.sniperRifle.size.x, Mathf.Max(kit.sniperRifle.size.y, kit.sniperRifle.size.z));
                float s = 1.25f / Mathf.Max(0.001f, length);
                kit.sniperRifle.scale = s;
                kit.sniperRifle.size *= s;
                kit.sniperRifle.baseOffset *= s;
                MeasureRifle(kit);
            }
            // The starting rifle, then the guns the weapon crate hands out, each with its perk
            kit.guns = new List<CityKit.Gun>();
            AddGun(kit, "Dragunov", "DRAGUNOV", "STANDARD ISSUE", 0, 0f);
            AddGun(kit, "AK-47", "AK-47", "+1 POWER EVERY SHOT", 1, 0f);
            AddGun(kit, "M16", "M16", "SMART ROUNDS: AIM ASSIST +40%", 0, 0.4f);
            AddGun(kit, "Minigun", "MINIGUN", "+2 POWER EVERY SHOT", 2, 0.15f);
            kit.playerModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Models 1/hero_color.fbx");
            kit.playerScale = 1.75f / Mathf.Max(0.1f, MeasureHeight(kit.playerModel));

            const string characterPath = "Assets/ThirdParty/Models 1/fatGuy_riggrd.fbx";
            // Outfits paint the mesh with vertex colours at runtime, which needs its data on the CPU
            if (AssetImporter.GetAtPath(characterPath) is ModelImporter characterImporter && !characterImporter.isReadable)
            {
                characterImporter.isReadable = true;
                characterImporter.SaveAndReimport();
            }
            kit.characterModel = AssetDatabase.LoadAssetAtPath<GameObject>(characterPath);
            kit.characterScale = 1.8f / Mathf.Max(0.1f, MeasureHeight(kit.characterModel));
            kit.characterAnimator = BuildAnimator();
            kit.outfitMaterial = ToonMaterial("Outfit", Color.white);
            kit.outfitMaterial.SetFloat("_LitAmbient", 0.7f);
            kit.outfitMaterial.SetFloat("_Rim", 0.3f);
            kit.outfitMaterial.SetColor("_ShadowTint", new Color(0.82f, 0.78f, 0.92f));
            kit.enemyMaterial = ToonMaterial("Enemy", new Color(0.86f, 0.16f, 0.16f));
            kit.bossMaterial = ToonMaterial("Boss", new Color(1f, 0.76f, 0.18f));
            kit.civilianMaterials = new List<Material>
            {
                ToonMaterial("Civilian_White", new Color(0.94f, 0.94f, 0.96f)), ToonMaterial("Civilian_Blue", new Color(0.42f, 0.66f, 0.95f)),
                ToonMaterial("Civilian_Teal", new Color(0.36f, 0.82f, 0.78f)), ToonMaterial("Civilian_Lilac", new Color(0.72f, 0.64f, 0.95f)),
                ToonMaterial("Civilian_Mint", new Color(0.62f, 0.90f, 0.62f)), ToonMaterial("Civilian_Sky", new Color(0.70f, 0.86f, 1f)),
            };

            kit.hitEffect = Prefab("CartoonyPunchExtreme");
            kit.killPopEffect = Prefab("KaPow");
            kit.explosionEffect = Prefab("explosion_stylized_medium_originalFire");
            kit.muzzleEffect = Prefab("GunFireYellow");
            kit.sparkEffect = Prefab("SparkExplosionYellow");
            kit.dustEffect = Prefab("DustDirtyPoof");
            kit.confettiEffect = Prefab("ConfettiBlastOrangePurple");
            kit.sparkleEffect = Prefab("SparkleYellow");
            kit.startleEffect = Prefab("EmojiShocked");
            kit.glassWindow = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Breakable Windows/Prefabs/Window.prefab");

            kit.rifleShot = Clip("Rifle Shooting");
            kit.bodyHit = Clip("zapsplat_impacts_body_hit");
            kit.explosion = Clip("etfx_explosion_rocket");
            kit.headshot = Clip("headshot");
            kit.glassBreak = Clip("breakingwindow");
            kit.levelComplete = Clip("Level Complete Ring");
            kit.missed = Clip("missed key");

            BuildLook(kit);
            UrpSetup.PostProfile();

            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CannonCity] City kit: {kit.buildings.Count} buildings, {kit.tallBuildings.Count} towers, {kit.cars.Count} cars, " +
                      $"{kit.bigVehicles.Count} big vehicles, {kit.sidewalkProps.Count} props, character scale {kit.characterScale:0.00}, " +
                      $"rifle {(kit.sniperRifle != null ? "found" : "missing")}, effects {(kit.hitEffect != null && kit.explosionEffect != null ? "ok" : "MISSING")}");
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
            pieces.AddRange(new[] { kit.trafficLight, kit.busStop, kit.hotdogCart, kit.deliveryTruck, kit.crate, kit.sniperRifle });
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
            Object.DestroyImmediate(go);
            float s = height > 0f ? height / Mathf.Max(0.001f, b.size.y) : scale;
            return new CityKit.Piece
            {
                prefab = prefab, scale = s, size = b.size * s,
                baseOffset = new Vector3(b.center.x, b.min.y, b.center.z) * s
            };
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
