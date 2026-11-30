using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// Everything in the match that is not a fighter or the city: pickups (only those near the camera are drawn),
    /// grenades in flight, the gas wall and the next circle, the cannon's landing ring and arc, and the throw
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
            public float phase;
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

        private GameObject _aimRing;
        private TextMeshPro _aimLabel;
        private readonly List<Transform> _arcDots = new List<Transform>();
        private GameObject _throwRing;
        private readonly List<Transform> _throwDots = new List<Transform>();
        private GameObject _lockMarker;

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

            _aimRing = GreyboxKit.GlowQuad(transform, "AimRing", Vector3.zero, Vector3.down, 12f, new Color(1f, 0.82f, 0.25f), 3f);
            _aimLabel = GreyboxKit.Label(transform, "", Vector3.zero, Vector3.forward, 14f, new Color(1f, 0.85f, 0.3f));
            for (int i = 0; i < 26; i++)
                _arcDots.Add(GreyboxKit.GlowQuad(transform, "ArcDot", Vector3.zero, Vector3.forward, 1.6f, new Color(1f, 0.9f, 0.5f), 0f).transform);
            _throwRing = GreyboxKit.GlowQuad(transform, "ThrowRing", Vector3.zero, Vector3.down, 2f * CannonSettings.Current.grenadeRadius, new Color(1f, 0.45f, 0.25f), 3f);
            for (int i = 0; i < 12; i++)
                _throwDots.Add(GreyboxKit.GlowQuad(transform, "ThrowDot", Vector3.zero, Vector3.forward, 0.35f, new Color(1f, 0.7f, 0.4f), 0f).transform);
            _lockMarker = GreyboxKit.GlowQuad(transform, "AimLock", Vector3.zero, Vector3.down, 1.8f, new Color(1f, 0.3f, 0.3f), 3f);
            SetAim(false);
            SetThrow(false);
            _lockMarker.SetActive(false);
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
                p.spin.localPosition = new Vector3(0f, 0.45f + Mathf.Sin(t * 2.4f + p.phase) * 0.08f, 0f);
            }
        }

        private PickupView MakePickup(Pickup k)
        {
            GameObject root = new GameObject("Pickup " + k.id.Value);
            root.transform.SetParent(transform, false);
            root.transform.position = k.position;
            Transform spin = new GameObject("Spin").transform;
            spin.SetParent(root.transform, false);
            int rarity = Mathf.Clamp(Items.Rarity(k.type), 0, RarityColours.Length - 1);
            GreyboxKit.GlowQuad(root.transform, "Glow", k.position + Vector3.up * 0.06f, Vector3.down, 1.6f, RarityColours[rarity], 3f);

            FighterKit kit = FighterKit.Current;
            FighterKit.GunModel gm = Items.IsGun(k.type) && kit != null ? kit.Gun(Items.Gun(k.type)) : null;
            if (gm != null)
            {
                GameObject g = Instantiate(gm.prefab, spin, false);
                foreach (Collider c in g.GetComponentsInChildren<Collider>()) GreyboxKit.Kill(c);
                g.transform.localRotation = Quaternion.Inverse(Quaternion.LookRotation(gm.forward, gm.up));
                g.transform.localScale = Vector3.one * gm.scale;
                g.transform.localPosition = -(g.transform.localRotation * (gm.grip * gm.scale)) + Vector3.back * 0.2f;
            }
            else ItemShape(spin, k.type);
            return new PickupView { root = root, spin = spin, phase = (k.id.Value * 37) % 360 };
        }

        /// <summary>Simple shapes for everything that is not a gun model.</summary>
        private static void ItemShape(Transform parent, ItemType type)
        {
            switch (type)
            {
                case ItemType.AmmoLight: Shape(parent, new Vector3(0.35f, 0.25f, 0.25f), new Color(1f, 0.85f, 0.3f)); break;
                case ItemType.AmmoHeavy: Shape(parent, new Vector3(0.4f, 0.28f, 0.28f), new Color(0.55f, 0.65f, 0.3f)); break;
                case ItemType.AmmoShells: Shape(parent, new Vector3(0.35f, 0.25f, 0.25f), new Color(0.9f, 0.3f, 0.25f)); break;
                case ItemType.Grenade:
                    GameObject g = GreyboxKit.MeshObject(parent, "Grenade", GreyboxKit.Sphere, GreyboxKit.Toon(new Color(0.35f, 0.5f, 0.25f)));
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

        private void SyncGrenades(MatchClient client)
        {
            _grenadesSeen.Clear();
            foreach (SnapProjectile p in client.Projectiles)
            {
                _grenadesSeen.Add(p.id);
                if (!_grenades.TryGetValue(p.id, out GameObject g))
                {
                    g = GreyboxKit.MeshObject(transform, "Grenade", GreyboxKit.Sphere, GreyboxKit.Toon(new Color(0.3f, 0.45f, 0.22f), 0.3f));
                    g.transform.localScale = Vector3.one * 0.32f;
                    _grenades[p.id] = g;
                }
                g.transform.position = p.position;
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

        public void SetAim(bool on)
        {
            if (_aimRing.activeSelf != on) _aimRing.SetActive(on);
            if (_aimLabel.gameObject.activeSelf != on) _aimLabel.gameObject.SetActive(on);
            foreach (Transform d in _arcDots)
                if (d.gameObject.activeSelf != on) d.gameObject.SetActive(on);
        }

        /// <summary>The cannon's landing ring with the place's name, and a dotted arc from the muzzle.</summary>
        public void Aim(Vector3 from, Vector3 target, string place, Camera cam, MapCollision map)
        {
            SetAim(true);
            Vector3 land = FlightPath.LandingAt(map, target.x, target.z);
            _aimRing.transform.position = land + Vector3.up * 0.3f;
            _aimRing.transform.localScale = Vector3.one * (12f + Mathf.Sin(Time.time * 5f) * 0.8f);
            _aimLabel.text = place;
            _aimLabel.transform.position = land + Vector3.up * 9f;
            _aimLabel.transform.rotation = cam.transform.rotation;
            float dist = Vector2.Distance(new Vector2(from.x, from.z), new Vector2(land.x, land.z));
            float apex = Mathf.Clamp(dist * 0.22f, 18f, 70f);
            for (int i = 0; i < _arcDots.Count; i++)
            {
                float s = (i + 1f) / (_arcDots.Count + 1f);
                Vector3 p = Vector3.Lerp(from, land, s);
                p.y += apex * 4f * s * (1f - s);
                _arcDots[i].position = p;
                _arcDots[i].rotation = cam.transform.rotation;
                _arcDots[i].localScale = Vector3.one * Mathf.Lerp(1.2f, 3.2f, s);
            }
        }

        public void SetThrow(bool on)
        {
            if (_throwRing.activeSelf != on) _throwRing.SetActive(on);
            foreach (Transform d in _throwDots)
                if (d.gameObject.activeSelf != on) d.gameObject.SetActive(on);
        }

        public void Throw(Vector3 from, Vector3 target, Camera cam, MapCollision map)
        {
            SetThrow(true);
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

        /// <summary>A red ring under the enemy auto-aim is locked on (null: hidden).</summary>
        public void Lock(Vector3? at)
        {
            bool on = at.HasValue;
            if (_lockMarker.activeSelf != on) _lockMarker.SetActive(on);
            if (on) _lockMarker.transform.position = at.Value + Vector3.up * 0.1f;
        }
    }
}
