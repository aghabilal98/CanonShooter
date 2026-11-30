using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// Turns the match's events into effects and sounds (GDD: presentation draws snapshots and events): tracers and
    /// muzzle flashes, hits, cartoon explosions with a camera shake, knockout stars, pickup sparkles, landing dust,
    /// and the synthesised sounds, quieter with distance. The particle bursts are built in code and pooled by
    /// RushVfx (no effect packs ship).
    /// </summary>
    public sealed class MatchEffects
    {
        private readonly List<LineRenderer> _tracers = new List<LineRenderer>();
        private readonly List<float> _tracerEnd = new List<float>();
        private Material _tracerMaterial;
        private readonly Transform _root;

        public MatchEffects(Transform root)
        {
            _root = root;
            RegisterAll();
        }

        private static bool _registered;

        private static void RegisterAll()
        {
            if (_registered) return;
            _registered = true;
            Material sparkle = Additive(1f), soft = Additive(0f);
            RushVfx.Register(RushVfxId.MuzzleFlash, () => Burst("MuzzleFlash", sparkle, new Color(1f, 0.8f, 0.35f), 6, 2.5f, 0.09f, 0.6f, 0f));
            RushVfx.Register(RushVfxId.Impact, () => Burst("Impact", Blended(), new Color(0.9f, 0.88f, 0.82f, 0.9f), 6, 2.5f, 0.35f, 0.3f, 0.3f));
            RushVfx.Register(RushVfxId.Spark, () => Burst("Spark", sparkle, new Color(1f, 0.95f, 0.7f), 8, 5f, 0.25f, 0.18f, 0.8f));
            RushVfx.Register(RushVfxId.Explosion, () =>
            {
                GameObject root = Burst("Explosion", soft, new Color(1f, 0.6f, 0.2f), 26, 7f, 0.55f, 2.6f, -0.2f);
                Burst("Smoke", Blended(), new Color(0.35f, 0.33f, 0.36f, 0.8f), 14, 3f, 1.4f, 3.2f, -0.12f).transform.SetParent(root.transform, false);
                Burst("Sparks", sparkle, new Color(1f, 0.9f, 0.5f), 24, 12f, 0.6f, 0.25f, 1.2f).transform.SetParent(root.transform, false);
                return root;
            });
            RushVfx.Register(RushVfxId.Dust, () => Burst("Dust", Blended(), new Color(0.88f, 0.84f, 0.76f, 0.75f), 14, 3.5f, 0.7f, 1.1f, -0.02f));
            RushVfx.Register(RushVfxId.Pickup, () => Burst("Pickup", sparkle, new Color(1f, 0.95f, 0.6f), 10, 2.5f, 0.4f, 0.35f, -0.3f));
            RushVfx.Register(RushVfxId.LootBurst, () => Burst("LootBurst", Blended(), new Color(1f, 0.82f, 0.25f), 30, 6f, 1.1f, 0.28f, 1.4f));
            RushVfx.Register(RushVfxId.Knockout, () => Burst("Stars", sparkle, new Color(1f, 0.9f, 0.3f), 14, 2f, 1.4f, 0.55f, -0.15f));
            RushVfx.Register(RushVfxId.Confetti, () => Burst("Confetti", Blended(), new Color(1f, 0.5f, 0.8f), 60, 8f, 2.2f, 0.25f, 0.9f));
        }

        private static Material Additive(float shape)
        {
            Material m = new Material(Shader.Find("CannonCity/SoftParticle")) { name = "FxAdd" };
            m.SetColor("_Color", Color.white);
            m.SetFloat("_Shape", shape);
            m.SetFloat("_Softness", 0.7f);
            m.SetFloat("_SrcBlend", 5f);
            m.SetFloat("_DstBlend", 1f);
            return m;
        }

        private static Material _blended;

        private static Material Blended()
        {
            if (_blended != null) return _blended;
            _blended = new Material(Shader.Find("CannonCity/SoftParticle")) { name = "FxBlend" };
            _blended.SetColor("_Color", Color.white);
            _blended.SetFloat("_Shape", 0f);
            _blended.SetFloat("_Softness", 0.35f);
            _blended.SetFloat("_SrcBlend", 5f);
            _blended.SetFloat("_DstBlend", 10f);
            return _blended;
        }

        private static GameObject Burst(string name, Material material, Color color, int count, float speed, float life, float size, float gravity)
        {
            GameObject go = new GameObject(name);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.3f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.35f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startColor = color;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count * 2;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.2f;
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.3f)));
            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Plays the events the client released this frame, then clears them.</summary>
        public void Play(MatchClient client, IReadOnlyList<FighterView> views, FollowCamera cam, Vector3 listener)
        {
            List<SimEvent> events = client.Events;
            for (int i = 0; i < events.Count; i++) PlayOne(client, events[i], views, cam, listener);
            events.Clear();
            FadeTracers();
        }

        private void PlayOne(MatchClient client, SimEvent e, IReadOnlyList<FighterView> views, FollowCamera cam, Vector3 listener)
        {
            FighterView a = View(views, e.a), b = View(views, e.b);
            bool mine = e.a == client.MyId;
            switch (e.kind)
            {
                case SimEventKind.Shot:
                {
                    Vector3 muzzle = a != null ? a.Muzzle : e.pos;
                    Tracer(muzzle, e.pos2, (GunKind)e.item == GunKind.Shotgun);
                    RushVfx.Spawn(RushVfxId.MuzzleFlash, muzzle, 1f, 0.2f);
                    if (e.flags == 0) RushVfx.Spawn(RushVfxId.Impact, e.pos2, 1f, 0.6f);
                    a?.OnShot();
                    float pitch = (GunKind)e.item == GunKind.Uzi ? 1.35f : (GunKind)e.item == GunKind.Revolver ? 0.9f : (GunKind)e.item == GunKind.Shotgun ? 0.7f : 1.1f;
                    Sound(RushSfx.WeaponFire, e.pos, listener, mine ? 0.55f : 0.45f, pitch, 0.04f);
                    break;
                }
                case SimEventKind.Hit:
                    b?.OnHit();
                    if ((e.flags & 8) == 0) RushVfx.Spawn(RushVfxId.Spark, e.pos, (e.flags & 1) != 0 ? 1.6f : 1f, 0.4f);
                    if (e.b == client.MyId) cam.Shake(0.25f);
                    if (mine || e.b == client.MyId) Sound(RushSfx.Hit, e.pos, listener, mine ? 0.7f : 0.8f, (e.flags & 1) != 0 ? 1.4f : 1f, 0.05f);
                    break;
                case SimEventKind.Knockout:
                    b?.KnockOut(a != null ? a.Position : e.pos);
                    RushVfx.Spawn(RushVfxId.Knockout, e.pos + Vector3.up * 1.8f, 1f, 1.6f);
                    RushVfx.Spawn(RushVfxId.LootBurst, e.pos + Vector3.up * 0.8f, 1f, 1.4f);
                    Sound(e.b == client.MyId ? RushSfx.Lose : RushSfx.Coin, e.pos, listener, 0.8f, 1f, 0.1f);
                    break;
                case SimEventKind.Explosion:
                {
                    float r = e.value / 10f;
                    RushVfx.Spawn(RushVfxId.Explosion, e.pos + Vector3.up * 0.4f, r / 3f, 2f);
                    float d = Vector3.Distance(e.pos, listener);
                    cam.Shake(Mathf.Clamp01(1f - d / 30f) * 0.9f);
                    Sound(RushSfx.BigExplosion, e.pos, listener, 1f, 1f, 0.05f);
                    break;
                }
                case SimEventKind.PickupRemoved:
                    if (e.b == client.MyId) Sound(RushSfx.Pickup, listener, listener, 0.6f, 1f, 0.05f);
                    break;
                case SimEventKind.Launched:
                    RushVfx.Spawn(RushVfxId.Dust, e.pos, 2f, 1f);
                    Sound(RushSfx.Boost, e.pos, listener, mine ? 1f : 0.5f, 0.8f, 0.05f);
                    if (mine) cam.Shake(0.5f);
                    break;
                case SimEventKind.Landed:
                    RushVfx.Spawn(RushVfxId.Dust, e.pos, 1.4f, 1f);
                    if (mine) Sound(RushSfx.Roll, e.pos, listener, 0.8f, 1f, 0.05f);
                    break;
                case SimEventKind.Thrown:
                    a?.OnThrow();
                    break;
                case SimEventKind.Reload:
                    a?.OnReload();
                    if (mine) Sound(RushSfx.WeaponPickup, listener, listener, 0.4f, 1.3f, 0.05f);
                    break;
                case SimEventKind.Healed:
                    if (mine) Sound(RushSfx.Pickup, listener, listener, 0.5f, 1.4f, 0.05f);
                    if (a != null) RushVfx.Spawn(RushVfxId.Pickup, a.Position + Vector3.up, 1.2f, 0.6f);
                    break;
                case SimEventKind.Punch:
                    a?.OnPunch();
                    if (b != null) b.OnHit();
                    if (b != null) Sound(RushSfx.Hit, e.pos, listener, 0.5f, 0.8f, 0.05f);
                    break;
                case SimEventKind.ZoneClosing:
                    Sound(RushSfx.MissileWarning, listener, listener, 0.6f, 1f, 0.2f);
                    break;
            }
        }

        private static FighterView View(IReadOnlyList<FighterView> views, NetId id)
        {
            int i = (int)id.Value - 1;
            return i >= 0 && i < views.Count ? views[i] : null;
        }

        private static void Sound(RushSfx sfx, Vector3 at, Vector3 listener, float volume, float pitch, float minInterval)
        {
            float d = Vector3.Distance(at, listener);
            float v = volume * Mathf.Clamp01(1f - d / 60f);
            if (v > 0.03f) RushAudio.Play(sfx, v, pitch, minInterval);
        }

        private void Tracer(Vector3 from, Vector3 to, bool pellet)
        {
            if (_tracerMaterial == null) _tracerMaterial = GreyboxKit.Glow(new Color(1f, 0.85f, 0.45f, 0.9f), 4f);
            int slot = -1;
            for (int i = 0; i < _tracers.Count; i++)
                if (Time.time >= _tracerEnd[i]) { slot = i; break; }
            if (slot < 0)
            {
                if (_tracers.Count >= 48) slot = 0;
                else
                {
                    LineRenderer lr = new GameObject("Tracer").AddComponent<LineRenderer>();
                    lr.transform.SetParent(_root, false);
                    lr.positionCount = 2;
                    lr.useWorldSpace = true;
                    lr.sharedMaterial = _tracerMaterial;
                    lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    lr.numCapVertices = 0;
                    _tracers.Add(lr);
                    _tracerEnd.Add(0f);
                    slot = _tracers.Count - 1;
                }
            }
            LineRenderer t = _tracers[slot];
            t.gameObject.SetActive(true);
            t.SetPosition(0, from);
            t.SetPosition(1, to);
            t.widthMultiplier = pellet ? 0.05f : 0.09f;
            _tracerEnd[slot] = Time.time + 0.07f;
        }

        private void FadeTracers()
        {
            for (int i = 0; i < _tracers.Count; i++)
                if (Time.time >= _tracerEnd[i] && _tracers[i].gameObject.activeSelf) _tracers[i].gameObject.SetActive(false);
        }
    }
}
