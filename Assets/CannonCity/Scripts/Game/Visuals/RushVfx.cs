using System;
using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    /// <summary>One-shot and attached effects. Each id gets a builder at startup (<see cref="RushVfx.Register"/>).</summary>
    public enum RushVfxId
    {
        MuzzleFlash = 0,
        Impact = 1,
        Explosion = 2,
        Spark = 3,
        Dust = 4,
        Pickup = 5,
        LootBurst = 6,
        Knockout = 7,
        Confetti = 8,
        /// <summary>A cartoon "KA-POW" pop on a knockout (Epic Toon FX through the city kit, else a big burst).</summary>
        KaPow = 9,
        /// <summary>A cartoon punch splash on a heavy hit.</summary>
        BigHit = 10
    }

    /// <summary>
    /// Spawns pooled effects built in code: the game ships no effect packs (download size), so every effect is a
    /// procedural particle setup registered with <see cref="Register"/>. Every call is safe when an id has no builder:
    /// it returns null and callers carry on without the effect.
    /// </summary>
    public static class RushVfx
    {
        private sealed class Entry
        {
            public Func<GameObject> build;
            public float scale;
        }

        private static readonly Dictionary<RushVfxId, Entry> _table = new Dictionary<RushVfxId, Entry>();
        private static Transform _inactiveHolder;

        /// <summary>
        /// Registers the builder for an effect. <paramref name="build"/> returns a new, unparented effect object;
        /// <paramref name="scale"/> is applied on top of the scale each spawn asks for.
        /// </summary>
        public static void Register(RushVfxId id, Func<GameObject> build, float scale = 1f)
        {
            if (build == null) return;
            _table[id] = new Entry { build = build, scale = scale };
            // Registered again (the streamed art pack's effect over the procedural one): the old pooled copies go
            if (!_pools.TryGetValue(id, out List<PooledEffect> pool)) return;
            foreach (PooledEffect p in pool)
                GreyboxKit.Kill(p.go);
            _pools.Remove(id);
        }

        public static bool Has(RushVfxId id) => _table.ContainsKey(id);

        /// <summary>
        /// One-shot effect at a world position, recycled after <paramref name="life"/> seconds. Instances are pooled
        /// per effect: instantiating particle systems mid-flight causes hitches on mobile browsers.
        /// With <paramref name="life"/> 0 or less the caller owns a fresh, unpooled instance.
        /// </summary>
        public static GameObject Spawn(RushVfxId id, Vector3 position, float scale = 1f, float life = 2.5f)
        {
            if (life <= 0f) return Create(id, null, position, scale);
            if (!_table.TryGetValue(id, out Entry entry)) return null;

            if (!_pools.TryGetValue(id, out List<PooledEffect> pool))
            {
                pool = new List<PooledEffect>(4);
                _pools[id] = pool;
            }

            float now = Time.time;
            PooledEffect effect = null;
            PooledEffect oldest = null;
            for (int i = pool.Count - 1; i >= 0; i--)
            {
                PooledEffect p = pool[i];
                if (p.go == null)
                {
                    pool.RemoveAt(i); // the effect destroyed itself (stop action) or the scene went away
                    continue;
                }
                if (p.freeAt <= now)
                {
                    effect = p;
                    break;
                }
                if (oldest == null || p.freeAt < oldest.freeAt) oldest = p;
            }

            if (effect == null && pool.Count >= MaxPooledPerEffect) effect = oldest;
            if (effect == null)
            {
                GameObject go = Create(id, PoolRoot, position, 1f);
                if (go == null) return null;
                effect = new PooledEffect
                {
                    go = go,
                    systems = go.GetComponentsInChildren<ParticleSystem>(true),
                    trails = go.GetComponentsInChildren<TrailRenderer>(true)
                };
                effect.authoredModes = new ParticleSystemScalingMode[effect.systems.Length];
                for (int i = 0; i < effect.systems.Length; i++) effect.authoredModes[i] = effect.systems[i].main.scalingMode;
                pool.Add(effect);
            }

            effect.freeAt = now + life;
            Transform t = effect.go.transform;
            t.SetPositionAndRotation(position, Quaternion.identity);
            // Particle sizes only follow the transform when the system scales with its hierarchy;
            // at scale 1 the effect's own setting is kept
            float finalScale = scale * (entry.scale > 0.001f ? entry.scale : 1f);
            bool rescaled = Mathf.Abs(finalScale - 1f) > 0.01f;
            for (int i = 0; i < effect.systems.Length; i++)
            {
                ParticleSystem.MainModule main = effect.systems[i].main;
                ParticleSystemScalingMode mode = rescaled ? ParticleSystemScalingMode.Hierarchy : effect.authoredModes[i];
                if (main.scalingMode != mode) main.scalingMode = mode;
            }
            t.localScale = Vector3.one * finalScale;

            if (!effect.go.activeSelf) effect.go.SetActive(true);
            for (int i = 0; i < effect.trails.Length; i++) effect.trails[i].Clear();
            for (int i = 0; i < effect.systems.Length; i++)
            {
                effect.systems[i].Clear(false);
                effect.systems[i].Play(false);
            }
            return effect.go;
        }

        /// <summary>
        /// WebGL compiles a shader the first time it draws, so the first impact of a flight would stall a frame.
        /// Fires every registered effect once, too small to see, at a point the camera is looking at.
        /// </summary>
        public static void Prewarm(Vector3 position)
        {
            foreach (RushVfxId id in _table.Keys)
            {
                Spawn(id, position, 0.01f, 0.4f);
            }
        }

        private const int MaxPooledPerEffect = 8;

        private sealed class PooledEffect
        {
            public GameObject go;
            public ParticleSystem[] systems;
            public ParticleSystemScalingMode[] authoredModes;
            public TrailRenderer[] trails;
            public float freeAt;
        }

        private static readonly Dictionary<RushVfxId, List<PooledEffect>> _pools = new Dictionary<RushVfxId, List<PooledEffect>>();
        private static Transform _poolRoot;

        private static Transform PoolRoot
        {
            get
            {
                if (_poolRoot == null)
                {
                    GameObject root = new GameObject("RushVfxPool");
                    root.AddComponent<RushVfxPoolSweeper>().Bind(_pools);
                    _poolRoot = root.transform;
                }
                return _poolRoot;
            }
        }

        /// <summary>Switches finished pooled effects off so idle particle systems cost nothing.</summary>
        private sealed class RushVfxPoolSweeper : MonoBehaviour
        {
            private Dictionary<RushVfxId, List<PooledEffect>> _sweep;
            private float _nextSweep;

            public void Bind(Dictionary<RushVfxId, List<PooledEffect>> pools) => _sweep = pools;

            private void Update()
            {
                if (_sweep == null || Time.time < _nextSweep) return;
                _nextSweep = Time.time + 0.25f;
                float now = Time.time;
                foreach (List<PooledEffect> pool in _sweep.Values)
                {
                    for (int i = 0; i < pool.Count; i++)
                    {
                        PooledEffect p = pool[i];
                        if (p.go != null && p.freeAt <= now && p.go.activeSelf) p.go.SetActive(false);
                    }
                }
            }
        }

        /// <summary>Looping or follow-along effect parented to <paramref name="parent"/>. The caller owns its lifetime.</summary>
        public static GameObject Attach(RushVfxId id, Transform parent, Vector3 localPosition, float scale = 1f)
        {
            GameObject go = Create(id, parent, Vector3.zero, scale);
            if (go != null)
            {
                go.transform.localPosition = localPosition;
                go.transform.localRotation = Quaternion.identity;
            }
            return go;
        }

        private static GameObject Create(RushVfxId id, Transform parent, Vector3 position, float scale)
        {
            if (!_table.TryGetValue(id, out Entry entry)) return null;

            // Built under a switched-off holder so particle systems set to play on awake wait until they are placed
            if (_inactiveHolder == null)
            {
                _inactiveHolder = new GameObject("RushVfxHolder").transform;
                _inactiveHolder.gameObject.SetActive(false);
            }
            GameObject go = entry.build();
            if (go == null) return null;
            go.transform.SetParent(_inactiveHolder, false);

            if (parent != null)
            {
                go.transform.SetParent(parent, false);
            }
            else
            {
                go.transform.SetParent(null, false);
                go.transform.SetPositionAndRotation(position, Quaternion.identity);
            }

            float finalScale = scale * (entry.scale > 0.001f ? entry.scale : 1f);
            if (Mathf.Abs(finalScale - 1f) > 0.01f)
            {
                // Particle sizes only follow the transform when the system scales with its hierarchy
                ParticleSystem[] systems = go.GetComponentsInChildren<ParticleSystem>(true);
                for (int i = 0; i < systems.Length; i++)
                {
                    ParticleSystem.MainModule main = systems[i].main;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                }
                go.transform.localScale = Vector3.one * finalScale;
            }
            return go;
        }
    }
}
