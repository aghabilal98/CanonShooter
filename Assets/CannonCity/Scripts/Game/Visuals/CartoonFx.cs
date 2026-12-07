using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CannonCity
{
    /// <summary>
    /// Cartoon effects made of the effect meshes modelled in Blender (owner, 2026-12-01; PropKit's FxPuff, FxRing,
    /// FxBurst, FxStreak): smoke puffs that swell and then shrink away (cartoon smoke shrinks instead of fading, so it
    /// stays opaque and cheap), glowing shockwave rings that race out and fade, a star-shaped muzzle blast and speed
    /// streaks. Pooled and stepped in one update. Without the meshes every call does nothing.
    /// </summary>
    public sealed class CartoonFx : MonoBehaviour
    {
        private enum Kind : byte { Puff, Ring, Burst, Streak }

        private sealed class Fx
        {
            public Transform t;
            public MeshRenderer r;
            public Kind kind;
            public float born, life, size, length;
            public Vector3 velocity;
            public Quaternion facing, spin;
            public Color colour;
            public bool active;
        }

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static CartoonFx _instance;
        private static bool _loaded;
        private static Mesh _puff, _ring, _burst, _streak;
        private static Material _smoke, _glow;
        private readonly List<Fx> _fx = new List<Fx>(128);
        private MaterialPropertyBlock _mpb;

        public static bool Available
        {
            get
            {
                Load();
                return _puff != null;
            }
        }

        private static CartoonFx Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new GameObject("CartoonFx").AddComponent<CartoonFx>();
                    _instance._mpb = new MaterialPropertyBlock();
                }
                return _instance;
            }
        }

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _puff = PropKit.FirstMesh("FxPuff");
            // The glow shader shapes its alpha from the UVs: centred UVs give the whole mesh full alpha
            _ring = Centred(PropKit.FirstMesh("FxRing"));
            _burst = Centred(PropKit.FirstMesh("FxBurst"));
            _streak = Centred(PropKit.FirstMesh("FxStreak"));
            _smoke = GreyboxKit.Toon(new Color(0.95f, 0.95f, 0.97f));
            _glow = new Material(GreyboxKit.Glow(Color.white, 0f)) { name = "Cartoon Glow" };
            _glow.SetFloat("_Softness", 0.01f);
        }

        private static Mesh Centred(Mesh source)
        {
            if (source == null || !source.isReadable) return source;
            Mesh m = Instantiate(source);
            m.name = source.name + " (centred)";
            Vector2[] uv = new Vector2[m.vertexCount];
            for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(0.5f, 0.5f);
            m.uv = uv;
            return m;
        }

        /// <summary>A smoke puff of <paramref name="size"/> m that drifts along <paramref name="drift"/> (m/s, slowing down).</summary>
        public static void Puff(Vector3 at, float size, Vector3 drift, float life = 0.9f) => Puff(at, size, drift, life, null);

        /// <summary>A puff in a colour of its own (session 19: grey and black smoke over a broken car).</summary>
        public static void Puff(Vector3 at, float size, Vector3 drift, float life, Color? tint)
        {
            if (!Available) return;
            Fx f = Instance.Take(Kind.Puff, _puff, tint.HasValue ? GreyboxKit.Toon(tint.Value) : _smoke);
            f.t.position = at;
            f.size = size;
            f.life = life;
            f.velocity = drift;
            f.facing = Random.rotation;
            f.spin = Quaternion.Euler(Random.insideUnitSphere * 90f);
        }

        /// <summary>A glowing shockwave ring round <paramref name="normal"/> that races out to <paramref name="radius"/>.</summary>
        public static void Ring(Vector3 at, Vector3 normal, float radius, Color colour, float life = 0.45f)
        {
            if (!Available || _ring == null) return;
            Fx f = Instance.Take(Kind.Ring, _ring, _glow);
            f.t.position = at;
            f.facing = Quaternion.FromToRotation(Vector3.up, normal.sqrMagnitude > 1e-6f ? normal.normalized : Vector3.up);
            f.size = radius;
            f.life = life;
            f.colour = colour;
            f.velocity = Vector3.zero;
        }

        /// <summary>A star-shaped blast opening along <paramref name="along"/>.</summary>
        public static void Burst(Vector3 at, Vector3 along, float size, Color colour, float life = 0.3f)
        {
            if (!Available || _burst == null) return;
            Fx f = Instance.Take(Kind.Burst, _burst, _glow);
            f.t.position = at;
            f.facing = Quaternion.LookRotation(along.sqrMagnitude > 1e-6f ? along : Vector3.forward) * Quaternion.Euler(0f, 0f, Random.Range(0f, 45f));
            f.size = size;
            f.life = life;
            f.colour = colour;
            f.velocity = Vector3.zero;
        }

        /// <summary>A speed line along <paramref name="along"/>, <paramref name="length"/> m long.</summary>
        public static void Streak(Vector3 at, Vector3 along, float length, Color colour, float life = 0.3f)
        {
            if (!Available || _streak == null) return;
            Fx f = Instance.Take(Kind.Streak, _streak, _glow);
            f.t.position = at;
            f.facing = Quaternion.LookRotation(along.sqrMagnitude > 1e-6f ? along : Vector3.forward);
            f.size = 1f;
            f.length = length;
            f.life = life;
            f.colour = colour;
            f.velocity = along.normalized * -2f;
        }

        /// <summary>A cannon shot: a star of fire, a ring round the muzzle, a cloud of puffs rolling out along the barrel and a ring on the ground.</summary>
        public static void CannonBlast(Vector3 muzzle, Vector3 along, Vector3 ground)
        {
            if (!Available) return;
            Color fire = new Color(1f, 0.62f, 0.2f, 1f);
            Burst(muzzle + along * 0.3f, along, 2.6f, fire, 0.28f);
            Ring(muzzle + along * 0.8f, along, 2.4f, new Color(1f, 0.9f, 0.6f, 0.9f), 0.4f);
            for (int i = 0; i < 8; i++)
            {
                Vector3 at = muzzle + along * (0.6f + i * 0.5f) + Random.insideUnitSphere * 0.45f;
                Vector3 drift = along * Random.Range(2.5f, 6f) + Vector3.up * Random.Range(0.4f, 1.6f) + Random.insideUnitSphere;
                Puff(at, Random.Range(1.1f, 1.9f) * (1f - i * 0.05f), drift, Random.Range(0.8f, 1.4f));
            }
            Ring(ground + Vector3.up * 0.08f, Vector3.up, 4.5f, new Color(1f, 1f, 1f, 0.7f), 0.5f);
            for (int i = 0; i < 5; i++)
            {
                Vector2 c = Random.insideUnitCircle.normalized;
                Vector3 out2 = new Vector3(c.x, 0f, c.y);
                Puff(ground + out2 * 1.2f + Vector3.up * 0.3f, Random.Range(0.6f, 1f), out2 * 3f + Vector3.up * 0.4f, 0.7f);
            }
        }

        /// <summary>A touchdown: a ring of dust racing out and puffs kicked up round the feet.</summary>
        public static void Landing(Vector3 feet, float size)
        {
            if (!Available) return;
            Ring(feet + Vector3.up * 0.08f, Vector3.up, 3.2f * size, new Color(1f, 0.95f, 0.85f, 0.8f), 0.45f);
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Puff(feet + d * 0.7f * size + Vector3.up * 0.25f, Random.Range(0.6f, 0.9f) * size, d * 2.8f + Vector3.up * 0.5f, 0.65f);
            }
        }

        public static void Clear()
        {
            if (_instance == null) return;
            foreach (Fx f in _instance._fx)
            {
                f.active = false;
                f.t.gameObject.SetActive(false);
            }
        }

        private Fx Take(Kind kind, Mesh mesh, Material material)
        {
            Fx f = null;
            for (int i = 0; i < _fx.Count; i++)
                if (!_fx[i].active) { f = _fx[i]; break; }
            if (f == null)
            {
                if (_fx.Count >= 160)
                {
                    // Full: reuse the oldest
                    f = _fx[0];
                    for (int i = 1; i < _fx.Count; i++)
                        if (_fx[i].born < f.born) f = _fx[i];
                }
                else
                {
                    GameObject go = new GameObject("Fx");
                    go.transform.SetParent(transform, false);
                    f = new Fx { t = go.transform, r = go.AddComponent<MeshRenderer>() };
                    go.AddComponent<MeshFilter>();
                    f.r.shadowCastingMode = ShadowCastingMode.Off;
                    f.r.receiveShadows = false;
                    f.r.lightProbeUsage = LightProbeUsage.Off;
                    f.r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    _fx.Add(f);
                }
            }
            f.kind = kind;
            f.born = Time.time;
            f.active = true;
            f.t.GetComponent<MeshFilter>().sharedMesh = mesh;
            f.r.sharedMaterial = material;
            f.r.SetPropertyBlock(null);
            f.t.localScale = Vector3.zero;
            if (!f.t.gameObject.activeSelf) f.t.gameObject.SetActive(true);
            return f;
        }

        private void Update()
        {
            float now = Time.time, dt = Time.deltaTime;
            for (int i = 0; i < _fx.Count; i++)
            {
                Fx f = _fx[i];
                if (!f.active) continue;
                float t = (now - f.born) / Mathf.Max(0.01f, f.life);
                if (t >= 1f)
                {
                    f.active = false;
                    f.t.gameObject.SetActive(false);
                    continue;
                }
                f.t.position += f.velocity * dt;
                f.velocity *= Mathf.Exp(-dt * 3f);
                switch (f.kind)
                {
                    case Kind.Puff:
                    {
                        // Pops up past full size, then shrinks away with an ease-in, rising a little
                        float s = t < 0.16f ? Mathf.Lerp(0.3f, 1.12f, t / 0.16f) : 1.12f * (1f - Mathf.Pow((t - 0.16f) / 0.84f, 2f));
                        f.velocity += Vector3.up * (dt * 0.8f);
                        f.facing = Quaternion.Slerp(f.facing, f.facing * f.spin, dt);
                        f.t.SetPositionAndRotation(f.t.position, f.facing);
                        f.t.localScale = Vector3.one * (f.size * Mathf.Max(0f, s));
                        break;
                    }
                    case Kind.Ring:
                    {
                        float r = f.size * (0.25f + 0.75f * (1f - Mathf.Pow(1f - t, 3f)));
                        f.t.rotation = f.facing;
                        f.t.localScale = new Vector3(r, Mathf.Lerp(1.4f, 0.3f, t), r);
                        Fade(f, 1f - t * t);
                        break;
                    }
                    case Kind.Burst:
                    {
                        float s = f.size * (t < 0.25f ? Mathf.Lerp(0.4f, 1.15f, t / 0.25f) : Mathf.Lerp(1.15f, 0.8f, (t - 0.25f) / 0.75f));
                        f.t.rotation = f.facing;
                        f.t.localScale = Vector3.one * s;
                        Fade(f, 1f - t);
                        break;
                    }
                    default:
                    {
                        f.t.rotation = f.facing;
                        f.t.localScale = new Vector3(1f - t * 0.5f, 1f - t * 0.5f, f.length * (1f - t * 0.6f));
                        Fade(f, 1f - t);
                        break;
                    }
                }
            }
        }

        private void Fade(Fx f, float alpha)
        {
            Color c = f.colour;
            c.a *= Mathf.Clamp01(alpha);
            _mpb.SetColor(ColorId, c);
            f.r.SetPropertyBlock(_mpb);
        }
    }
}
