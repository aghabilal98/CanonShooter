using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// Everything in the match that is not a fighter or the city: pickups (only those near the camera are drawn),
    /// throwables in flight (frag, smoke, sticky), the gas wall and the next circle, the cannon's landing ring and arc, and the throw
    /// circle. All of it read from the client every frame.
    /// </summary>
    public sealed class MatchViews : MonoBehaviour
    {
        private static readonly Color[] RarityColours =
        {
            new Color(0.95f, 0.95f, 0.95f), new Color(0.35f, 0.95f, 0.45f), new Color(0.30f, 0.65f, 1f), new Color(0.75f, 0.40f, 1f), new Color(1f, 0.80f, 0.25f)
        };

        private sealed class PickupView
        {
            public GameObject root;
            public Transform spin;
            public float phase, height;
        }

        private readonly Dictionary<uint, PickupView> _pickups = new Dictionary<uint, PickupView>();
        private readonly HashSet<uint> _seen = new HashSet<uint>();
        private readonly List<uint> _drop = new List<uint>();
        private readonly Dictionary<uint, GameObject> _grenades = new Dictionary<uint, GameObject>();
        private readonly HashSet<uint> _grenadesSeen = new HashSet<uint>();
        private float _nextPickupSync;

        private Transform _zoneWall;
        private LineRenderer _nextCircle;
        private Material _zoneMaterial;

        // The cannon's shot: the arc as a ribbon with a dark edge, balls marching along it, its shadow draped over the
        // roofs, and the landing target (a disc as wide as a flight can steer, a bullseye, a beam, the place and distance)
        private GameObject _aimRoot;
        private GameObject _aimRing, _aimDisc, _aimEye;
        private TextMeshPro _aimLabel;
        private LineRenderer _arcLine, _arcEdge, _arcShadow, _aimBeam;
        private readonly List<Transform> _arcDots = new List<Transform>();
        private readonly List<Vector3> _arcPoints = new List<Vector3>(ArcPointCount);
        private readonly Vector3[] _arcBuffer = new Vector3[ArcPointCount];
        private readonly Vector3[] _shadowBuffer = new Vector3[ShadowPointCount];
        private const int ArcPointCount = 48, ShadowPointCount = 64;
        private float _arcDrawn, _arcFlow;
        private bool _aimWasHeld;
        private GameObject _throwRing;
        private readonly List<Transform> _throwDots = new List<Transform>();
        private GameObject _lockMarker;
        private LineRenderer _aimLine;
        private Material _aimLineMaterial;
        private GameObject _aimDot;
        private Transform _bar, _barFill, _barArmour;

        public static MatchViews Create(Transform parent)
        {
            GameObject go = new GameObject("MatchViews");
            go.transform.SetParent(parent, false);
            MatchViews v = go.AddComponent<MatchViews>();
            v.Build();
            return v;
        }

        private void Build()
        {
            // The gas: a tall swirling purple wall (GDD: a shader like the hologram shield), and the next circle on the ground
            _zoneWall = GreyboxKit.MeshObject(transform, "GasWall", CylinderMesh(96), ZoneMaterial()).transform;
            _zoneWall.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _zoneWall.gameObject.SetActive(false);
            _nextCircle = new GameObject("NextCircle").AddComponent<LineRenderer>();
            _nextCircle.transform.SetParent(transform, false);
            _nextCircle.loop = true;
            _nextCircle.positionCount = 96;
            _nextCircle.useWorldSpace = true;
            _nextCircle.widthMultiplier = 0.7f;
            _nextCircle.sharedMaterial = GreyboxKit.Glow(new Color(1f, 1f, 1f, 0.9f), 0f);
            _nextCircle.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _nextCircle.gameObject.SetActive(false);

            BuildAim();
            _throwRing = GreyboxKit.GlowQuad(transform, "ThrowRing", Vector3.zero, Vector3.down, 2f * ThrowRingRadius, new Color(1f, 0.45f, 0.25f), 3f);
            for (int i = 0; i < 12; i++)
                _throwDots.Add(GreyboxKit.GlowQuad(transform, "ThrowDot", Vector3.zero, Vector3.forward, 0.35f, new Color(1f, 0.7f, 0.4f), 0f).transform);
            _lockMarker = GreyboxKit.GlowQuad(transform, "AimLock", Vector3.zero, Vector3.down, 1.8f, new Color(1f, 0.3f, 0.3f), 3f);

            // The aim line: a thin laser from the gun to where the shot goes, white, red on an enemy
            _aimLine = new GameObject("AimLine").AddComponent<LineRenderer>();
            _aimLine.transform.SetParent(transform, false);
            _aimLine.positionCount = 2;
            _aimLine.useWorldSpace = true;
            _aimLine.widthCurve = new AnimationCurve(new Keyframe(0f, 0.035f), new Keyframe(1f, 0.07f));
            _aimLineMaterial = GreyboxKit.Glow(new Color(1f, 1f, 1f, 0.9f), 4f);
            _aimLine.sharedMaterial = _aimLineMaterial;
            _aimLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _aimLine.receiveShadows = false;
            _aimDot = GreyboxKit.GlowQuad(transform, "AimDot", Vector3.zero, Vector3.forward, 0.45f, Color.white, 3f);

            // The target's health and armour over their head
            _bar = new GameObject("TargetBar").transform;
            _bar.SetParent(transform, false);
            GreyboxKit.Box(_bar, "Back", Vector3.zero, new Vector3(1.5f, 0.2f, 0.02f), Quaternion.identity, GreyboxKit.Toon(new Color(0.08f, 0.08f, 0.12f)))
                .GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _barFill = GreyboxKit.Box(_bar, "Health", new Vector3(0f, 0.02f, -0.02f), new Vector3(1.42f, 0.1f, 0.02f), Quaternion.identity, GreyboxKit.Toon(new Color(1f, 0.25f, 0.3f), 1.2f)).transform;
            _barArmour = GreyboxKit.Box(_bar, "Armour", new Vector3(0f, -0.06f, -0.02f), new Vector3(1.42f, 0.04f, 0.02f), Quaternion.identity, GreyboxKit.Toon(new Color(0.3f, 0.7f, 1f), 1.2f)).transform;
            foreach (MeshRenderer r in _bar.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            SetAim(false);
            SetThrow(false);
            _lockMarker.SetActive(false);
            _aimLine.gameObject.SetActive(false);
            _aimDot.SetActive(false);
            _bar.gameObject.SetActive(false);
        }

        private Material ZoneMaterial()
        {
            Shader holo = Shader.Find("CannonCity/Hologram");
            _zoneMaterial = holo != null ? new Material(holo) : GreyboxKit.Glow(new Color(0.6f, 0.2f, 1f, 0.5f), 0f);
            if (holo != null)
            {
                _zoneMaterial.SetColor("_Color", new Color(0.75f, 0.25f, 1.4f, 1f));
                _zoneMaterial.SetFloat("_HexScale", 160f);
                _zoneMaterial.SetFloat("_ScanDensity", 0.6f);
                _zoneMaterial.SetFloat("_Fill", 0.22f);
                _zoneMaterial.SetFloat("_RimPower", 1.2f);
            }
            return _zoneMaterial;
        }

        /// <summary>An open cylinder of radius 1, height 1, base at y = 0 (normals outward).</summary>
        private static Mesh CylinderMesh(int sides)
        {
            Vector3[] v = new Vector3[(sides + 1) * 2];
            Vector3[] n = new Vector3[v.Length];
            Vector2[] uv = new Vector2[v.Length];
            int[] t = new int[sides * 6];
            for (int i = 0; i <= sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v[i * 2] = d;
                v[i * 2 + 1] = d + Vector3.up;
                n[i * 2] = n[i * 2 + 1] = d;
                uv[i * 2] = new Vector2(i / (float)sides, 0f);
                uv[i * 2 + 1] = new Vector2(i / (float)sides, 1f);
            }
            for (int i = 0; i < sides; i++)
            {
                int k = i * 6, a = i * 2;
                t[k] = a; t[k + 1] = a + 1; t[k + 2] = a + 2;
                t[k + 3] = a + 2; t[k + 4] = a + 1; t[k + 5] = a + 3;
            }
            Mesh m = new Mesh { name = "GasWall", vertices = v, normals = n, uv = uv, triangles = t };
            m.bounds = new Bounds(Vector3.up * 0.5f, new Vector3(2f, 1f, 2f) * 1000f);
            return m;
        }

        /// <summary>Clears pickups and grenades from the last match.</summary>
        public void ResetMatch()
        {
            foreach (PickupView p in _pickups.Values) Destroy(p.root);
            _pickups.Clear();
            foreach (GameObject g in _grenades.Values) Destroy(g);
            _grenades.Clear();
            _nextPickupSync = 0f;
        }

        public void Tick(MatchClient client, Vector3 focus, Camera cam, float dt)
        {
            SyncPickups(client, focus, dt);
            SyncGrenades(client);
            Zone(client);
        }

        private void SyncPickups(MatchClient client, Vector3 focus, float dt)
        {
            if (Time.time >= _nextPickupSync)
            {
                _nextPickupSync = Time.time + 0.2f;
                _seen.Clear();
                const float r2 = 48f * 48f;
                foreach (KeyValuePair<uint, Pickup> kv in client.Pickups)
                {
                    Vector3 d = kv.Value.position - focus;
                    if (d.x * d.x + d.z * d.z > r2) continue;
                    _seen.Add(kv.Key);
                    if (!_pickups.ContainsKey(kv.Key)) _pickups[kv.Key] = MakePickup(kv.Value);
                }
                _drop.Clear();
                foreach (uint id in _pickups.Keys)
                    if (!_seen.Contains(id)) _drop.Add(id);
                foreach (uint id in _drop)
                {
                    Destroy(_pickups[id].root);
                    _pickups.Remove(id);
                }
            }
            else
            {
                // Taken since the last sync: gone at once
                _drop.Clear();
                foreach (uint id in _pickups.Keys)
                    if (!client.Pickups.ContainsKey(id)) _drop.Add(id);
                foreach (uint id in _drop)
                {
                    Destroy(_pickups[id].root);
                    _pickups.Remove(id);
                }
            }
            float t = Time.time;
            foreach (PickupView p in _pickups.Values)
            {
                p.spin.localRotation = Quaternion.Euler(0f, (t * 60f + p.phase) % 360f, 0f);
                p.spin.localPosition = new Vector3(0f, p.height + Mathf.Sin(t * 2.4f + p.phase) * 0.1f, 0f);
            }
        }

        private PickupView MakePickup(Pickup k)
        {
            GameObject root = new GameObject("Pickup " + k.id.Value);
            root.transform.SetParent(transform, false);
            root.transform.position = k.position;
            Transform spin = new GameObject("Spin").transform;
            spin.SetParent(root.transform, false);
            // Drawn bigger than life (pickupScale), like the fighters, with a pool of light in the rarity's colour
            float size = CannonSettings.Current.pickupScale;
            spin.localScale = Vector3.one * size;
            int rarity = Mathf.Clamp(Items.Rarity(k.type), 0, RarityColours.Length - 1);
            GreyboxKit.GlowQuad(root.transform, "Glow", k.position + Vector3.up * 0.06f, Vector3.down, 1.1f + 0.75f * size, RarityColours[rarity], 3f);
            GreyboxKit.GlowQuad(root.transform, "Pool", k.position + Vector3.up * 0.05f, Vector3.down, 0.8f + 0.6f * size, RarityColours[rarity] * 0.6f, 0f);

            FighterKit kit = FighterKit.Current;
            FighterKit.GunModel gm = Items.IsGun(k.type) && kit != null ? kit.Gun(Items.Gun(k.type)) : null;
            if (gm != null)
            {
                // On its side, so the camera high above sees the gun's whole profile, its middle on the spin axis
                Transform side = new GameObject("Side").transform;
                side.SetParent(spin, false);
                side.localRotation = Quaternion.Euler(0f, 0f, 72f);
                GameObject g = Instantiate(gm.prefab, side, false);
                foreach (Collider c in g.GetComponentsInChildren<Collider>()) GreyboxKit.Kill(c);
                g.transform.localRotation = Quaternion.Inverse(Quaternion.LookRotation(gm.forward, gm.up));
                g.transform.localScale = Vector3.one * gm.scale;
                Vector3 middle = gm.grip + gm.forward * (gm.length * 0.2f);
                g.transform.localPosition = -(g.transform.localRotation * (middle * gm.scale));
            }
            else ItemShape(spin, k.type);
            return new PickupView { root = root, spin = spin, phase = (k.id.Value * 37) % 360, height = 0.2f + 0.25f * size };
        }

        /// <summary>
        /// Everything that is not a gun: the models made in Blender (session 11: Resources/Props MedKit, Bandage, Grenade,
        /// Vest, AmmoBox), painted by item, or a simple shape when the model is missing.
        /// </summary>
        private static void ItemShape(Transform parent, ItemType type)
        {
            if (ItemModel(parent, type) != null) return;
            switch (type)
            {
                case ItemType.AmmoLight: Shape(parent, new Vector3(0.35f, 0.25f, 0.25f), new Color(1f, 0.85f, 0.3f)); break;
                case ItemType.AmmoHeavy: Shape(parent, new Vector3(0.4f, 0.28f, 0.28f), new Color(0.55f, 0.65f, 0.3f)); break;
                case ItemType.AmmoShells: Shape(parent, new Vector3(0.35f, 0.25f, 0.25f), new Color(0.9f, 0.3f, 0.25f)); break;
                case ItemType.AmmoExplosive: Shape(parent, new Vector3(0.4f, 0.28f, 0.28f), ExplosiveColour); break;
                case ItemType.Smoke:
                case ItemType.Sticky:
                case ItemType.Grenade:
                case ItemType.Impulse:
                case ItemType.FireBomb:
                case ItemType.Flash:
                    GameObject g = GreyboxKit.MeshObject(parent, "Grenade", GreyboxKit.Sphere, GreyboxKit.Toon(ThrowableColour(Items.Throwable(type))));
                    g.transform.localScale = Vector3.one * 0.32f;
                    break;
                case ItemType.Bandage: Shape(parent, new Vector3(0.3f, 0.18f, 0.3f), Color.white); break;
                case ItemType.Medkit:
                    Shape(parent, new Vector3(0.45f, 0.3f, 0.3f), Color.white);
                    GreyboxKit.Box(parent, "Cross", new Vector3(0f, 0f, -0.16f), new Vector3(0.24f, 0.07f, 0.02f), Quaternion.identity, GreyboxKit.Toon(new Color(0.9f, 0.15f, 0.15f)));
                    GreyboxKit.Box(parent, "Cross", new Vector3(0f, 0f, -0.16f), new Vector3(0.07f, 0.24f, 0.02f), Quaternion.identity, GreyboxKit.Toon(new Color(0.9f, 0.15f, 0.15f)));
                    break;
                case ItemType.VestLight: Shape(parent, new Vector3(0.5f, 0.55f, 0.2f), new Color(0.55f, 0.75f, 1f)); break;
                case ItemType.VestMedium: Shape(parent, new Vector3(0.55f, 0.6f, 0.25f), new Color(0.2f, 0.4f, 0.95f)); break;
                default: Shape(parent, new Vector3(0.6f, 0.15f, 0.15f), new Color(0.25f, 0.25f, 0.3f)); break;
            }
        }

        private static void Shape(Transform parent, Vector3 size, Color c) =>
            GreyboxKit.Box(parent, "Item", Vector3.zero, size, Quaternion.identity, GreyboxKit.Toon(c)).transform.localPosition = Vector3.zero;

        /// <summary>The Blender model of an item, centred on <paramref name="parent"/> (null when it has none or it is missing).</summary>
        private static GameObject ItemModel(Transform parent, ItemType type)
        {
            Color red = new Color(0.9f, 0.15f, 0.15f);
            switch (type)
            {
                case ItemType.Medkit: return PropKit.Spawn("MedKit", parent, red, red);
                case ItemType.Bandage: return PropKit.Spawn("Bandage", parent, red, red);
                case ItemType.Grenade:
                case ItemType.Smoke:
                case ItemType.Sticky:
                case ItemType.Impulse:
                case ItemType.FireBomb:
                case ItemType.Flash: return ThrowableModel(parent, Items.Throwable(type));
                case ItemType.VestLight: return PropKit.Spawn("Vest", parent, new Color(0.55f, 0.75f, 1f), new Color(0.3f, 0.42f, 0.6f));
                case ItemType.VestMedium: return PropKit.Spawn("Vest", parent, new Color(0.2f, 0.4f, 0.95f), new Color(0.16f, 0.2f, 0.36f));
                case ItemType.AmmoLight: return PropKit.Spawn("AmmoBox", parent, new Color(1f, 0.85f, 0.3f), Color.white);
                case ItemType.AmmoHeavy: return PropKit.Spawn("AmmoBox", parent, new Color(0.55f, 0.65f, 0.3f), Color.white);
                case ItemType.AmmoShells: return PropKit.Spawn("AmmoBox", parent, new Color(0.9f, 0.3f, 0.25f), Color.white);
                case ItemType.AmmoExplosive: return PropKit.Spawn("AmmoBox", parent, ExplosiveColour, Color.white);
                default: return null;
            }
        }

        private static readonly Color GrenadeColour = new Color(0.35f, 0.5f, 0.25f);
        private static readonly Color ExplosiveColour = new Color(0.95f, 0.5f, 0.15f);

        /// <summary>Paint per throwable (M3): the olive frag, a grey-blue smoke canister, the red sticky charge.</summary>
        private static Color ThrowableColour(ThrowableKind k)
        {
            switch (k)
            {
                case ThrowableKind.Smoke: return new Color(0.55f, 0.62f, 0.72f);
                case ThrowableKind.Sticky: return new Color(0.85f, 0.2f, 0.18f);
                // Session 19: a purple bounce bomb, an orange-red fire pot, a white flash
                case ThrowableKind.Impulse: return new Color(0.62f, 0.3f, 0.95f);
                case ThrowableKind.FireBomb: return new Color(0.95f, 0.4f, 0.12f);
                case ThrowableKind.Flash: return new Color(0.92f, 0.93f, 0.96f);
                default: return GrenadeColour;
            }
        }

        /// <summary>The Blender model of a throwable (session 18: Smoke and Sticky beside session 11's Grenade).</summary>
        private static GameObject ThrowableModel(Transform parent, ThrowableKind k)
        {
            Color c = ThrowableColour(k);
            switch (k)
            {
                case ThrowableKind.Smoke: return PropKit.Spawn("Smoke", parent, c, new Color(0.95f, 0.85f, 0.3f));
                case ThrowableKind.Sticky: return PropKit.Spawn("Sticky", parent, c, new Color(0.62f, 0.9f, 0.22f));
                case ThrowableKind.Impulse: return PropKit.Spawn("Impulse", parent, c, new Color(0.3f, 0.95f, 0.85f));
                case ThrowableKind.FireBomb: return PropKit.Spawn("FireBomb", parent, c, new Color(1f, 0.85f, 0.3f));
                case ThrowableKind.Flash: return PropKit.Spawn("Flash", parent, c, new Color(0.2f, 0.25f, 0.35f));
                default: return PropKit.Spawn("Grenade", parent, c, c);
            }
        }

        private void SyncGrenades(MatchClient client)
        {
            _grenadesSeen.Clear();
            foreach (SnapProjectile p in client.Projectiles)
            {
                _grenadesSeen.Add(p.id);
                if (!_grenades.TryGetValue(p.id, out GameObject g))
                {
                    // The Blender model, a little bigger than life so it reads in flight, tumbling end over end
                    ThrowableKind kind = (ThrowableKind)p.kind;
                    g = new GameObject(kind + " " + p.id);
                    g.transform.SetParent(transform, false);
                    GameObject model = ThrowableModel(g.transform, kind);
                    if (model != null) model.transform.localScale = Vector3.one * 1.6f;
                    else GreyboxKit.MeshObject(g.transform, "Ball", GreyboxKit.Sphere, GreyboxKit.Toon(ThrowableColour(kind), 0.3f)).transform.localScale = Vector3.one * 0.32f;
                    _grenades[p.id] = g;
                }
                g.transform.position = p.position;
                g.transform.localRotation = Quaternion.Euler((Time.time * 540f + p.id * 47f) % 360f, p.id * 61f % 360f, 0f);
            }
            _drop.Clear();
            foreach (uint id in _grenades.Keys)
                if (!_grenadesSeen.Contains(id)) _drop.Add(id);
            foreach (uint id in _drop)
            {
                Destroy(_grenades[id]);
                _grenades.Remove(id);
            }
        }

        private void Zone(MatchClient client)
        {
            ZoneState z = client.ZoneNow;
            bool show = z.shown && client.InMatch;
            if (_zoneWall.gameObject.activeSelf != show) _zoneWall.gameObject.SetActive(show);
            bool next = show && (z.nextRadius < z.radius - 0.5f || z.nextCenter != z.center);
            if (_nextCircle.gameObject.activeSelf != next) _nextCircle.gameObject.SetActive(next);
            if (!show) return;
            _zoneWall.position = new Vector3(z.center.x, -1f, z.center.y);
            _zoneWall.localScale = new Vector3(Mathf.Max(0.5f, z.radius), 70f, Mathf.Max(0.5f, z.radius));
            if (next)
                for (int i = 0; i < 96; i++)
                {
                    float a = i / 96f * Mathf.PI * 2f;
                    _nextCircle.SetPosition(i, new Vector3(z.nextCenter.x + Mathf.Cos(a) * z.nextRadius, 0.2f, z.nextCenter.y + Mathf.Sin(a) * z.nextRadius));
                }
        }

        private void BuildAim()
        {
            _aimRoot = new GameObject("CannonAim");
            _aimRoot.transform.SetParent(transform, false);
            Transform root = _aimRoot.transform;
            Color gold = new Color(1f, 0.8f, 0.22f);
            _aimDisc = GreyboxKit.MeshObject(root, "AimDisc", GreyboxKit.Quad, Blend(new Color(1f, 0.78f, 0.2f, 0.3f), 0f, 3010));
            _aimDisc.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _aimRing = GreyboxKit.GlowQuad(root, "AimRing", Vector3.zero, Vector3.down, 12f, gold, 3f);
            _aimEye = GreyboxKit.GlowQuad(root, "AimEye", Vector3.zero, Vector3.down, 4f, new Color(1f, 0.35f, 0.25f), 3f);
            _aimLabel = GreyboxKit.Label(root, "", Vector3.zero, Vector3.forward, 14f, new Color(1f, 0.88f, 0.35f));
            _aimLabel.rectTransform.sizeDelta = new Vector2(40f, 10f);
            _aimBeam = Line(root, "AimBeam", 2, GreyboxKit.Glow(new Color(1f, 0.75f, 0.25f), 4f));
            _aimBeam.startColor = new Color(1f, 1f, 1f, 0.9f);
            _aimBeam.endColor = new Color(1f, 1f, 1f, 0f);
            _arcShadow = Line(root, "ArcShadow", ShadowPointCount, Blend(new Color(0.08f, 0.06f, 0.2f, 0.55f), 4f, 3005));
            _arcEdge = Line(root, "ArcEdge", ArcPointCount, Blend(new Color(0.1f, 0.06f, 0.25f, 0.8f), 4f, 3020));
            _arcLine = Line(root, "Arc", ArcPointCount, Blend(Color.white, 4f, 3030));
            _arcLine.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.93f, 0.6f), 0.5f), new GradientColorKey(gold, 1f) },
                alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) }
            };
            Material ball = GreyboxKit.Toon(new Color(1f, 0.97f, 0.9f), 0.8f);
            for (int i = 0; i < 16; i++)
            {
                GameObject d = GreyboxKit.MeshObject(root, "ArcBall", GreyboxKit.Sphere, ball);
                d.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _arcDots.Add(d.transform);
            }
        }

        /// <summary>A soft-edged alpha-blended material (shape as <see cref="GreyboxKit.Glow"/>), drawn in its own order.</summary>
        private static Material Blend(Color color, float shape, int queue)
        {
            Material m = new Material(GreyboxKit.Glass) { name = "AimBlend", renderQueue = queue };
            m.SetColor("_Color", color);
            m.SetFloat("_Shape", shape);
            m.SetFloat("_Softness", 0.5f);
            return m;
        }

        private static LineRenderer Line(Transform parent, string name, int points, Material material)
        {
            LineRenderer l = new GameObject(name).AddComponent<LineRenderer>();
            l.transform.SetParent(parent, false);
            l.positionCount = points;
            l.useWorldSpace = true;
            l.sharedMaterial = material;
            l.numCapVertices = 4;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            l.receiveShadows = false;
            return l;
        }

        public void SetAim(bool on)
        {
            if (_aimRoot.activeSelf != on) _aimRoot.SetActive(on);
            if (!on) _aimWasHeld = false;
        }

        /// <summary>Points along the shot's arc from the last <see cref="Aim"/>, for the camera to frame.</summary>
        public IReadOnlyList<Vector3> ArcPoints => _arcPoints;

        /// <summary>
        /// The cannon's shot (owner, 2026-12-02: a path that reads and gives a sense of aim): the same arc the rules fly,
        /// as a ribbon with balls flowing along it towards the landing, its shadow on the roofs below, and the target
        /// where it comes down with the place's name and the distance. While <paramref name="held"/> (the player is
        /// drawing the shot) it is drawn out from the barrel, bright and flowing fast; otherwise a dimmer preview.
        /// Widths scale with the distance to the camera, so it reads the same near and far.
        /// </summary>
        public void Aim(Vector3 from, Vector3 target, string place, Camera cam, MapCollision map, bool held = true, float dt = 0f)
        {
            SetAim(true);
            CannonSettings cfg = CannonSettings.Current;
            if (target != _arcTarget || from != _arcFrom)
            {
                _arcTarget = target;
                _arcFrom = from;
                _arc = FlightPath.Make(from, target, cfg, map);
            }
            Vector3 land = FlightPath.LandingAt(map, target.x, target.z);
            Vector3 eye = cam.transform.position;
            float k = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 2f / Mathf.Max(200f, cam.pixelHeight);

            // Drawn out from the barrel when a hold starts, then flowing
            if (held && !_aimWasHeld) _arcDrawn = 0f;
            _aimWasHeld = held;
            _arcDrawn = Mathf.MoveTowards(_arcDrawn, 1f, dt / 0.35f);
            float drawn = held ? Mathf.SmoothStep(0f, 1f, _arcDrawn) : 1f;
            _arcFlow += dt * (held ? 0.9f : 0.35f);
            float alpha = held ? 1f : 0.6f;

            _arcPoints.Clear();
            for (int i = 0; i < ArcPointCount; i++)
            {
                // Evenly along the ground covered (undo the flight's slow-down to touchdown); the camera frames the
                // whole arc even while it is still being drawn out
                float s = i / (ArcPointCount - 1f);
                if (i % 4 == 0 || i == ArcPointCount - 1) _arcPoints.Add(_arc.At(map, 1f - Mathf.Sqrt(1f - s)));
                _arcBuffer[i] = _arc.At(map, 1f - Mathf.Sqrt(1f - s * drawn));
            }
            _arcLine.SetPositions(_arcBuffer);
            _arcEdge.SetPositions(_arcBuffer);
            // Screen-steady widths: a few pixels at the near end, the far end and the top of the arc
            float px = held ? 11f : 7f;
            float w0 = Vector3.Distance(eye, _arcBuffer[0]) * k * px, w1 = Vector3.Distance(eye, _arcBuffer[ArcPointCount / 2]) * k * px,
                  w2 = Vector3.Distance(eye, _arcBuffer[ArcPointCount - 1]) * k * px;
            _arcLine.widthCurve = new AnimationCurve(new Keyframe(0f, w0), new Keyframe(0.5f, w1), new Keyframe(1f, w2));
            _arcLine.widthMultiplier = 1f;
            _arcEdge.widthCurve = _arcLine.widthCurve;
            _arcEdge.widthMultiplier = 1.9f;
            _arcLine.sharedMaterial.SetColor("_Color", new Color(1f, 1f, 1f, alpha));
            _arcEdge.sharedMaterial.SetColor("_Color", new Color(0.1f, 0.06f, 0.25f, 0.75f * alpha));

            // Balls flowing towards the landing, bigger near the camera
            for (int i = 0; i < _arcDots.Count; i++)
            {
                float s = Mathf.Repeat(i / (float)_arcDots.Count + _arcFlow * 0.25f, 1f) * drawn;
                Vector3 p = _arc.At(map, 1f - Mathf.Sqrt(1f - s));
                _arcDots[i].position = p;
                float fade = Mathf.Clamp01(s * 12f) * Mathf.Clamp01((1f - s) * 10f);
                _arcDots[i].localScale = Vector3.one * (Vector3.Distance(eye, p) * k * (held ? 18f : 12f) * fade);
            }

            // Its shadow straight below, over the roofs and down to the street
            for (int i = 0; i < ShadowPointCount; i++)
            {
                float x = i / (ShadowPointCount - 1f) * drawn;
                Vector3 p = Vector3.Lerp(from, land, x);
                float top = map.MaxTop(p.x, p.z, 0.3f);
                p.y = Mathf.Max(0f, top) + 0.35f;
                _shadowBuffer[i] = p;
            }
            _arcShadow.SetPositions(_shadowBuffer);
            _arcShadow.widthMultiplier = Vector3.Distance(eye, land) * k * 8f;
            _arcShadow.sharedMaterial.SetColor("_Color", new Color(0.08f, 0.06f, 0.2f, 0.62f * alpha));

            // The target: as wide as a flight can steer off it, pulsing; a bullseye; a beam to find it between roofs
            bool landed = drawn > 0.98f;
            float size = 2f * (cfg.flightSteer + 1f);
            float pulse = 1f + Mathf.Sin(Time.time * (held ? 7f : 4f)) * 0.04f;
            Vector3 ground = land + Vector3.up * 0.3f;
            _aimDisc.transform.SetPositionAndRotation(ground, Quaternion.LookRotation(Vector3.down));
            _aimDisc.transform.localScale = Vector3.one * size;
            _aimRing.transform.SetPositionAndRotation(ground + Vector3.up * 0.05f, Quaternion.LookRotation(Vector3.down));
            _aimRing.transform.localScale = Vector3.one * size * 1.38f * pulse;
            _aimEye.transform.SetPositionAndRotation(ground + Vector3.up * 0.1f, Quaternion.LookRotation(Vector3.down));
            _aimEye.transform.localScale = Vector3.one * Mathf.Max(3f, Vector3.Distance(eye, land) * k * 40f) * (2f - pulse);
            if (_aimEye.activeSelf != landed) _aimEye.SetActive(landed);
            float beam = Mathf.Max(30f, Vector3.Distance(eye, land) * 0.25f);
            _aimBeam.SetPosition(0, land);
            _aimBeam.SetPosition(1, land + Vector3.up * beam);
            _aimBeam.widthMultiplier = Vector3.Distance(eye, land) * k * 14f;

            float metres = new Vector2(land.x - from.x, land.z - from.z).magnitude;
            string text = place + "\n<size=70%>" + Mathf.RoundToInt(metres) + " m</size>";
            if (_aimLabel.text != text) _aimLabel.text = text;
            float labelScale = Vector3.Distance(eye, land) * k * 26f;
            _aimLabel.transform.position = land + Vector3.up * (size * 0.25f + labelScale * 1.6f);
            _aimLabel.transform.rotation = cam.transform.rotation;
            _aimLabel.transform.localScale = Vector3.one * labelScale;
            if (_aimLabel.gameObject.activeSelf != landed) _aimLabel.gameObject.SetActive(landed);
        }

        private FlightPath _arc;
        private Vector3 _arcTarget, _arcFrom;
        private readonly List<Transform> _otherDots = new List<Transform>();

        /// <summary>
        /// While aiming the cannon (GDD): the other fighters' landing spots as small dots, where the others are aiming
        /// (from the launch window on: on the deck their cannons are not aimed yet) and where those in flight come
        /// down, so crowded drops show. Screen-steady, under the own path (call after <see cref="Aim"/>).
        /// </summary>
        public void OtherAims(MatchClient client, Camera cam)
        {
            float k = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 2f / Mathf.Max(200f, cam.pixelHeight);
            Vector3 eye = cam.transform.position;
            MapCollision map = client.Map.collision;
            int used = 0;
            for (int i = 0; i < client.FighterCount; i++)
            {
                if (i == client.MyIndex) continue;
                SnapFighter f = client.Fighters[i];
                if (!f.HasAim || f.mode == FighterMode.Cannon && client.Phase == MatchPhase.Lobby) continue;
                if (used == _otherDots.Count)
                {
                    GameObject d = GreyboxKit.GlowQuad(_aimRoot.transform, "OtherAim", Vector3.zero, Vector3.down, 1f, new Color(1f, 0.42f, 0.3f), 3f);
                    _otherDots.Add(d.transform);
                }
                Transform dot = _otherDots[used++];
                Vector3 p = FlightPath.LandingAt(map, f.aim.x, f.aim.y) + Vector3.up * 0.25f;
                dot.SetPositionAndRotation(p, Quaternion.LookRotation(Vector3.down));
                // Brighter once they are on their way
                dot.localScale = Vector3.one * (Vector3.Distance(eye, p) * k * (f.mode == FighterMode.Flying ? 16f : 12f));
                if (!dot.gameObject.activeSelf) dot.gameObject.SetActive(true);
            }
            for (int i = used; i < _otherDots.Count; i++)
                if (_otherDots[i].gameObject.activeSelf) _otherDots[i].gameObject.SetActive(false);
        }

        // Session 18 (owner: "a visible area should always be in front of empty cannons so user can identify them")
        private sealed class FreeMark
        {
            public GameObject root, pad;
            public LineRenderer beam;
            public Transform[] dots;
        }

        private FreeMark[] _free;

        /// <summary>
        /// While the own fighter is on the deck: a glowing pad on the deck side of every free cannon (where you climb
        /// in), a soft column of light over it so free cannons can be told from taken ones down the row, and with fixed
        /// cannon directions a line of dots pointing the way it fires. Taken cannons show nothing.
        /// </summary>
        public void FreeCannons(MapLayout map, ulong taken, bool show, CannonSettings cfg)
        {
            if (_free == null)
            {
                if (!show) return;
                _free = new FreeMark[map.cannons.Length];
                Color green = new Color(0.35f, 1f, 0.55f);
                for (int k = 0; k < _free.Length; k++)
                {
                    FreeMark m = new FreeMark { root = new GameObject("FreeCannon" + k) };
                    m.root.transform.SetParent(transform, false);
                    Vector3 c = map.cannons[k];
                    m.pad = GreyboxKit.GlowQuad(m.root.transform, "Pad", c + new Vector3(0f, 0.1f, -2.2f), Vector3.down, 2.8f, green, 3f);
                    m.beam = Line(m.root.transform, "Beam", 2, GreyboxKit.Glow(green, 4f));
                    m.beam.startColor = new Color(1f, 1f, 1f, 0.55f);
                    m.beam.endColor = new Color(1f, 1f, 1f, 0f);
                    m.beam.widthMultiplier = 0.9f;
                    m.beam.SetPosition(0, c + new Vector3(0f, 0.2f, -2.2f));
                    m.beam.SetPosition(1, c + new Vector3(0f, 7f, -2.2f));
                    Vector3 d = MatchSim.CannonHeading(map, k, cfg);
                    m.dots = new Transform[4];
                    for (int i = 0; i < m.dots.Length; i++)
                        m.dots[i] = GreyboxKit.GlowQuad(m.root.transform, "Dot", c + d * (3f + i * 1.6f) + Vector3.up * 0.25f, Vector3.down, 0.9f - i * 0.12f,
                            new Color(1f, 0.85f, 0.3f), 3f).transform;
                    _free[k] = m;
                }
            }
            for (int k = 0; k < _free.Length; k++)
            {
                FreeMark m = _free[k];
                bool on = show && (taken & (1UL << k)) == 0;
                if (m.root.activeSelf != on) m.root.SetActive(on);
                if (!on) continue;
                float pulse = 1f + Mathf.Sin(Time.time * 4f + k * 0.7f) * 0.1f;
                m.pad.transform.localScale = Vector3.one * 2.8f * pulse;
                bool dots = cfg.cannonFixedDirections;
                for (int i = 0; i < m.dots.Length; i++)
                {
                    if (m.dots[i].gameObject.activeSelf != dots) m.dots[i].gameObject.SetActive(dots);
                    // A ripple running out along the line of fire
                    if (dots) m.dots[i].localScale = Vector3.one * (0.9f - i * 0.12f) * (1f + 0.35f * Mathf.Max(0f, Mathf.Sin(Time.time * 5f - i * 0.9f)));
                }
            }
        }

        private GameObject _boardRing;
        private TextMeshPro _boardLabel;

        /// <summary>On the deck: a pulsing ring round the free cannon the fighter would climb into, with ENTER over it (null: hidden).</summary>
        public void Board(Vector3? cannon)
        {
            bool on = cannon.HasValue;
            if (_boardRing == null)
            {
                if (!on) return;
                _boardRing = GreyboxKit.GlowQuad(transform, "BoardRing", Vector3.zero, Vector3.down, 5f, new Color(0.35f, 1f, 0.5f), 3f);
                _boardLabel = GreyboxKit.Label(transform, TouchControls.Active ? "ENTER" : "[E] ENTER", Vector3.zero, Vector3.forward, 14f, new Color(0.55f, 1f, 0.6f));
            }
            if (_boardRing.activeSelf != on) _boardRing.SetActive(on);
            if (_boardLabel.gameObject.activeSelf != on) _boardLabel.gameObject.SetActive(on);
            if (!on) return;
            float pulse = 1f + Mathf.Sin(Time.time * 8f) * 0.08f;
            _boardRing.transform.position = cannon.Value + Vector3.up * 0.12f;
            _boardRing.transform.localScale = Vector3.one * 5.2f * pulse;
            Camera cam = Camera.main;
            _boardLabel.text = TouchControls.Active ? "ENTER" : "[E] ENTER";
            _boardLabel.transform.position = cannon.Value + Vector3.up * (4.2f + Mathf.Sin(Time.time * 4f) * 0.25f);
            if (cam != null)
            {
                _boardLabel.transform.rotation = cam.transform.rotation;
                // About the same size on screen whatever the camera (the isometric one stands far off)
                float d = Vector3.Distance(cam.transform.position, _boardLabel.transform.position);
                _boardLabel.transform.localScale = Vector3.one * Mathf.Max(1f, d * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 2f / Mathf.Max(200f, cam.pixelHeight) * 22f);
            }
        }

        public void SetThrow(bool on)
        {
            if (_throwRing.activeSelf != on) _throwRing.SetActive(on);
            foreach (Transform d in _throwDots)
                if (d.gameObject.activeSelf != on) d.gameObject.SetActive(on);
        }

        private const float ThrowRingRadius = 4f;

        /// <summary>The throw's landing circle (sized to the carried throwable's radius) and its dotted arc.</summary>
        public void Throw(Vector3 from, Vector3 target, Camera cam, MapCollision map, float radius)
        {
            SetThrow(true);
            _throwRing.transform.localScale = Vector3.one * (radius / ThrowRingRadius);
            target.y = map.GroundHeight(target.x, target.z, 0.2f, from.y + 6f);
            _throwRing.transform.position = target + Vector3.up * 0.08f;
            Vector3 start = from + Vector3.up * 1.6f;
            for (int i = 0; i < _throwDots.Count; i++)
            {
                float s = (i + 1f) / (_throwDots.Count + 1f);
                Vector3 p = Vector3.Lerp(start, target, s);
                p.y += 3f * 4f * s * (1f - s);
                _throwDots[i].position = p;
                _throwDots[i].rotation = cam.transform.rotation;
            }
        }

        /// <summary>The laser from the gun to where the shot goes; red when it is on an enemy.</summary>
        public void AimLine(bool on, Vector3 from, Vector3 to, bool onEnemy)
        {
            if (_aimLine.gameObject.activeSelf != on) _aimLine.gameObject.SetActive(on);
            if (_aimDot.activeSelf != on) _aimDot.SetActive(on);
            if (!on) return;
            from.y = to.y = Mathf.Lerp(from.y, to.y, 0.5f);
            _aimLine.SetPosition(0, from);
            _aimLine.SetPosition(1, to);
            Color c = onEnemy ? new Color(1f, 0.25f, 0.25f, 0.85f) : new Color(1f, 1f, 1f, 0.45f);
            _aimLine.startColor = new Color(c.r, c.g, c.b, c.a * 0.3f);
            _aimLine.endColor = c;
            _aimDot.transform.position = to;
            Camera cam = Camera.main;
            if (cam != null) _aimDot.transform.rotation = cam.transform.rotation;
            _aimDot.transform.localScale = Vector3.one * (onEnemy ? 1.5f : 1f);
        }

        /// <summary>A health and armour bar over the targeted enemy (null: hidden).</summary>
        public void TargetBar(Vector3? at, float health01, float armour01, Camera cam)
        {
            bool on = at.HasValue;
            if (_bar.gameObject.activeSelf != on) _bar.gameObject.SetActive(on);
            if (!on) return;
            _bar.position = at.Value;
            if (cam != null) _bar.rotation = cam.transform.rotation;
            float h = Mathf.Clamp01(health01), a = Mathf.Clamp01(armour01);
            _barFill.localScale = new Vector3(Mathf.Max(0.001f, h * 1.42f), 0.1f, 0.02f);
            _barFill.localPosition = new Vector3(-0.71f + h * 0.71f, 0.02f, -0.02f);
            _barArmour.localScale = new Vector3(Mathf.Max(0.001f, a * 1.42f), 0.04f, 0.02f);
            _barArmour.localPosition = new Vector3(-0.71f + a * 0.71f, -0.06f, -0.02f);
            _barArmour.gameObject.SetActive(a > 0.01f);
        }

        private TextMeshPro _lockLabel;
        private int _lockedOn = -1;
        private float _lockGainedAt = -99f;

        /// <summary>
        /// A red ring under the targeted enemy (null: hidden). <paramref name="locked"/>: touch aim help or auto-aim has
        /// locked <paramref name="target"/> (owner, 2026-12-03: "proper indication that enemy is locked"): LOCKED over
        /// their head, above the health bar, and the ring starts wide and snaps in when the lock is gained.
        /// </summary>
        public void Lock(Vector3? at, int target = -1, bool locked = false)
        {
            bool on = at.HasValue;
            if (_lockMarker.activeSelf != on) _lockMarker.SetActive(on);
            bool label = on && locked && CannonSettings.Current.touchLockMarks;
            if (!label) _lockedOn = -1;
            else if (target != _lockedOn)
            {
                _lockedOn = target;
                _lockGainedAt = Time.time;
            }
            if (label && _lockLabel == null)
                _lockLabel = GreyboxKit.Label(transform, "LOCKED", Vector3.zero, Vector3.forward, 14f, new Color(1f, 0.3f, 0.3f));
            if (_lockLabel != null && _lockLabel.gameObject.activeSelf != label) _lockLabel.gameObject.SetActive(label);
            if (!on) return;
            // The gain pulse: wide and bright at first, settling into the ring's usual beat
            float k = label ? Mathf.Clamp01((Time.time - _lockGainedAt) / Mathf.Max(0.05f, CannonSettings.Current.touchLockPulseSeconds)) : 1f;
            float gain = 1f + (1f - k) * (1f - k) * 1.8f;
            _lockMarker.transform.position = at.Value + Vector3.up * 0.1f;
            _lockMarker.transform.localScale = Vector3.one * gain * (1f + Mathf.Sin(Time.time * 9f) * 0.08f);
            if (!label) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            // About the same size on screen whatever the camera, a little over the health bar
            Vector3 bar = at.Value + Vector3.up * 2.2f;
            float metresPerPixel = Vector3.Distance(cam.transform.position, bar) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 2f / Mathf.Max(200f, cam.pixelHeight);
            // Letters about 30 px tall on any screen (a phone's too), close or far camera alike
            _lockLabel.transform.position = bar + cam.transform.up * (metresPerPixel * 36f);
            _lockLabel.transform.rotation = cam.transform.rotation;
            _lockLabel.transform.localScale = Vector3.one * Mathf.Max(0.02f, metresPerPixel * 30f * gain);
        }

        private Transform _marker;

        /// <summary>
        /// The training's bouncing arrow (owner, 2026-12-03: the gun placed in front of the player), its tip at
        /// <paramref name="tip"/> (null: hidden): over the gun to walk to, or over the practice enemy.
        /// </summary>
        public void Marker(Vector3? tip)
        {
            bool on = tip.HasValue;
            if (_marker == null)
            {
                if (!on) return;
                // A gold arrow pointing down: a cone with a short shaft, tip at its origin
                Mesh arrow = GreyboxKit.LatheY("TrainingArrow", new[]
                {
                    new Vector2(0f, 0f), new Vector2(0.42f, 0.62f), new Vector2(0.17f, 0.62f), new Vector2(0.17f, 1.35f), new Vector2(0f, 1.35f)
                }, 12);
                GameObject go = GreyboxKit.MeshObject(transform, "TrainingArrow", arrow, GreyboxKit.Toon(new Color(1f, 0.78f, 0.24f), 1.1f));
                go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _marker = go.transform;
            }
            if (_marker.gameObject.activeSelf != on) _marker.gameObject.SetActive(on);
            if (!on) return;
            float t = Time.time;
            _marker.position = tip.Value + Vector3.up * (0.35f + Mathf.Abs(Mathf.Sin(t * 4.5f)) * 0.45f);
            _marker.rotation = Quaternion.Euler(0f, t * 120f % 360f, 0f);
        }
    }
}
