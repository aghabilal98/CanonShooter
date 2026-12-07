using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// Turns the match's events into effects and sounds (GDD: presentation draws snapshots and events): bullets you
    /// can see fly (from the Shot events, ended at the wall or at the fighter the Hit event names), muzzle flashes,
    /// hits with damage numbers, a squash and a cartoon splash, KA-POW knockouts, explosions, the camera's shakes and
    /// kicks, pickup sparkles, landing dust, and the synthesised sounds, quieter with distance. Bursts are built in
    /// code and pooled by RushVfx; the cartoon pops come from Epic Toon FX through the city kit when it is built.
    /// </summary>
    public sealed class MatchEffects
    {
        private sealed class BulletFx
        {
            public LineRenderer line;
            public Vector3 from, dir;
            public float speed, length, born;
            public uint owner;
            public bool active, hitFighter;
            /// <summary>A rocket (session 19: the bazooka): a puff trail behind it, and when the next puff is due.</summary>
            public bool trail;
            public float nextPuff;
        }

        private sealed class NumberFx
        {
            public TextMeshPro text;
            public Vector3 at;
            public float born;
            public Color color;
        }

        private readonly List<BulletFx> _bullets = new List<BulletFx>(64);
        private readonly List<NumberFx> _numbers = new List<NumberFx>(24);
        private Material _bulletMaterial;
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
            RushVfx.Register(RushVfxId.KaPow, () => Burst("Pow", sparkle, new Color(1f, 0.85f, 0.3f), 40, 9f, 0.5f, 0.6f, 0.4f));
            RushVfx.Register(RushVfxId.BigHit, () => Burst("BigHit", sparkle, new Color(1f, 0.95f, 0.8f), 16, 6f, 0.3f, 0.4f, 0.2f));
            UseKit(CityKit.Current);
        }

        /// <summary>
        /// The cartoon pops of the art pack, when the city kit carries them (the desktop kit; the phones' lighter kit
        /// keeps the procedural ones). Called again when the streamed kit lands (session 16).
        /// </summary>
        public static void UseKit(CityKit kit)
        {
            if (kit == null) return;
            if (kit.killPopEffect != null) RushVfx.Register(RushVfxId.KaPow, () => Object.Instantiate(kit.killPopEffect));
            if (kit.hitEffect != null) RushVfx.Register(RushVfxId.BigHit, () => Object.Instantiate(kit.hitEffect), 0.6f);
            if (kit.explosionEffect != null) RushVfx.Register(RushVfxId.Explosion, () => Object.Instantiate(kit.explosionEffect), 0.8f);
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

        /// <summary>
        /// The bullets' clock: real time, slower in a slow motion and faster while the drawn world catches up
        /// (<see cref="MatchClient.ViewRate"/>), so shots fly with the fighters who fired them.
        /// </summary>
        private float _now;

        /// <summary>Plays the events the client released this frame, then clears them.</summary>
        public void Play(MatchClient client, IReadOnlyList<FighterView> views, FollowCamera cam, Vector3 listener, float dt)
        {
            _now += dt * client.ViewRate;
            List<SimEvent> events = client.Events;
            for (int i = 0; i < events.Count; i++) PlayOne(client, events[i], views, cam, listener);
            events.Clear();
            FadeTracers();
            UpdateBullets();
            UpdateFires(cam.Focus);
            UpdateNumbers(cam.Cam);
        }

        /// <summary>A new match: no bullets or numbers left over.</summary>
        public void Clear()
        {
            foreach (BulletFx b in _bullets) { b.active = false; b.line.gameObject.SetActive(false); }
            foreach (NumberFx n in _numbers) n.text.gameObject.SetActive(false);
            CartoonFx.Clear();
            _predicted.Clear();
            _fires.Clear();
            _shotSeqs.Clear();
            _nextShotSeq = 0f;
            _predictedSlot = -1;
        }

        private void PlayOne(MatchClient client, SimEvent e, IReadOnlyList<FighterView> views, FollowCamera cam, Vector3 listener)
        {
            FighterView a = View(views, e.a), b = View(views, e.b);
            bool mine = e.a == client.MyId;
            switch (e.kind)
            {
                case SimEventKind.Shot:
                {
                    // Already shown when the trigger was pulled (PredictShot)
                    if (mine && TakePredicted()) break;
                    Vector3 muzzle = a != null ? a.Muzzle : e.pos;
                    GunKind g = (GunKind)e.item;
                    if ((e.flags & 2) != 0) SpawnBullet(muzzle, e.pos2, e.value / 10f, e.a.Value, g);
                    else
                    {
                        Tracer(muzzle, e.pos2, g == GunKind.Shotgun);
                        if (e.flags == 0) RushVfx.Spawn(RushVfxId.Impact, e.pos2, 1f, 0.6f);
                    }
                    Bang(a, muzzle, g, mine, cam, e.pos, listener);
                    break;
                }
                case SimEventKind.Hit:
                    b?.OnHit(a != null ? a.Position : (Vector3?)null, e.value);
                    // A bullet that found its fighter ends there
                    if ((e.flags & 12) == 0 && e.item != 0) EndBullet(e.a.Value, e.pos);
                    if ((e.flags & 8) == 0) RushVfx.Spawn(RushVfxId.Spark, e.pos, (e.flags & 1) != 0 ? 1.8f : 1.1f, 0.4f);
                    if (e.value >= 28 || (e.flags & 1) != 0) RushVfx.Spawn(RushVfxId.BigHit, e.pos, 1f, 0.8f);
                    if (e.b == client.MyId) cam.Shake(0.3f + Mathf.Min(0.5f, e.value / 80f));
                    else if (mine) cam.Shake(0.07f);
                    if (mine && e.b != client.MyId) Number(e.pos, e.value, (e.flags & 1) != 0);
                    if (mine || e.b == client.MyId) Sound(RushSfx.Hit, e.pos, listener, mine ? 0.7f : 0.8f, (e.flags & 1) != 0 ? 1.4f : 1f, 0.05f);
                    break;
                case SimEventKind.Knockout:
                    b?.KnockOut(a != null ? a.Position : e.pos);
                    // Smaller than they were (owner, session 18: big pops covered the fight)
                    RushVfx.Spawn(RushVfxId.KaPow, e.pos + Vector3.up * 1.6f, 0.6f, 1.2f);
                    RushVfx.Spawn(RushVfxId.Knockout, e.pos + Vector3.up * 1.8f, 0.7f, 1.2f);
                    RushVfx.Spawn(RushVfxId.LootBurst, e.pos + Vector3.up * 0.8f, 1f, 1.4f);
                    Sound(e.b == client.MyId ? RushSfx.Lose : RushSfx.Coin, e.pos, listener, 0.8f, 1f, 0.1f);
                    break;
                case SimEventKind.Explosion:
                {
                    float r = e.value / 10f;
                    // An M79 round ends at its burst (its blast hits carry no bullet)
                    if (e.a.IsValid) EndBullet(e.a.Value, e.pos);
                    RushVfx.Spawn(RushVfxId.Explosion, e.pos + Vector3.up * 0.4f, r / 3f, 2f);
                    float d = Vector3.Distance(e.pos, listener);
                    cam.Shake(Mathf.Clamp01(1f - d / 35f) * 1.2f);
                    Sound(RushSfx.BigExplosion, e.pos, listener, 1f, 1f, 0.05f);
                    break;
                }
                case SimEventKind.Car:
                    // A car catching (whoosh) or going up (its blast is an Explosion of its own): a pop of flame and a burst of black smoke
                    if ((CarStage)e.item == CarStage.Burning)
                    {
                        if (CartoonFx.Available) CartoonFx.Burst(e.pos + Vector3.up, Vector3.up, 2f, new Color(1f, 0.6f, 0.15f), 0.4f);
                        Sound(RushSfx.Boost, e.pos, listener, 0.5f, 0.6f, 0.1f);
                    }
                    else if ((CarStage)e.item == CarStage.Wreck && CartoonFx.Available)
                    {
                        CartoonFx.Ring(e.pos, Vector3.up, 7f, new Color(1f, 0.55f, 0.15f), 0.5f);
                        for (int k = 0; k < 6; k++)
                            CartoonFx.Puff(e.pos + Random.insideUnitSphere * 1.5f + Vector3.up, Random.Range(1.2f, 2f), Random.insideUnitSphere * 3f + Vector3.up * 2f, 1.8f,
                                new Color(0.18f, 0.17f, 0.18f));
                    }
                    break;
                case SimEventKind.Fire:
                    // A fire bomb bursting: a pop of flame, then flames over the patch until it burns out
                    _fires.Add(new FireFx { at = e.pos, radius = e.value / 10f, until = Time.time + e.item });
                    if (CartoonFx.Available) CartoonFx.Burst(e.pos + Vector3.up * 0.5f, Vector3.up, e.value / 10f, new Color(1f, 0.55f, 0.12f), 0.45f);
                    Sound(RushSfx.Boost, e.pos, listener, 0.6f, 0.55f, 0.1f);
                    break;
                case SimEventKind.Flash:
                    if (CartoonFx.Available)
                    {
                        CartoonFx.Burst(e.pos, Vector3.up, 3.5f, Color.white, 0.35f);
                        CartoonFx.Ring(e.pos, Vector3.up, e.value / 10f, new Color(1f, 1f, 0.9f), 0.4f);
                    }
                    Sound(RushSfx.BigExplosion, e.pos, listener, 0.6f, 1.8f, 0.05f);
                    break;
                case SimEventKind.Smoke:
                    SmokeCloud(e.pos, e.value / 10f, e.item);
                    Sound(RushSfx.Pickup, e.pos, listener, 0.5f, 0.55f, 0.1f);
                    break;
                case SimEventKind.PickupRemoved:
                    if (e.b == client.MyId) Sound(RushSfx.Pickup, listener, listener, 0.6f, 1f, 0.05f);
                    break;
                case SimEventKind.Launched:
                    if (!CartoonFx.Available) RushVfx.Spawn(RushVfxId.Dust, e.pos, 2f, 1f);
                    Sound(RushSfx.Boost, e.pos, listener, mine ? 1f : 0.5f, 0.8f, 0.05f);
                    Sound(RushSfx.BigExplosion, e.pos, listener, mine ? 0.7f : 0.3f, 1.35f, 0.05f);
                    // Your own shot out of the cannon: a big shake and a zoom kick, so the launch is felt
                    if (mine)
                    {
                        cam.Shake(1.1f);
                        cam.Kick(1.4f);
                    }
                    break;
                case SimEventKind.Boarded:
                    // Into the barrel: a pop and a puff (the cannon hops by itself once it is loaded)
                    RushVfx.Spawn(RushVfxId.Dust, e.pos + Vector3.up * 2.2f, 1f, 1f);
                    Sound(RushSfx.WeaponPickup, e.pos, listener, mine ? 0.9f : 0.3f, 0.7f, 0.05f);
                    if (mine) cam.Shake(0.25f);
                    break;
                case SimEventKind.Landed:
                    if (CartoonFx.Available) CartoonFx.Landing(e.pos, CannonSettings.Current.fighterScale);
                    else RushVfx.Spawn(RushVfxId.Dust, e.pos, 1.4f, 1f);
                    if (mine)
                    {
                        Sound(RushSfx.Roll, e.pos, listener, 0.8f, 1f, 0.05f);
                        cam.Shake(0.4f);
                    }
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
                    if (b != null) b.OnHit(a != null ? a.Position : (Vector3?)null, 25f);
                    if (b != null) Sound(RushSfx.Hit, e.pos, listener, 0.5f, 0.8f, 0.05f);
                    break;
                case SimEventKind.Respawned:
                    RushVfx.Spawn(RushVfxId.Dust, e.pos, 1.6f, 1f);
                    if (mine) Sound(RushSfx.Boost, e.pos, listener, 0.6f, 1.2f, 0.05f);
                    break;
                case SimEventKind.ZoneClosing:
                    Sound(RushSfx.MissileWarning, listener, listener, 0.6f, 1f, 0.2f);
                    break;
            }
        }

        /// <summary>A fire bomb's patch of fire (session 19), drawn until it burns out.</summary>
        private struct FireFx
        {
            public Vector3 at;
            public float radius, until;
        }

        private readonly List<FireFx> _fires = new List<FireFx>();
        private float _nextFlame;

        /// <summary>Flames licking up over each fire near the camera, a few a frame.</summary>
        private void UpdateFires(Vector3 focus)
        {
            if (_fires.Count == 0) return;
            float now = Time.time;
            bool emit = now >= _nextFlame && CartoonFx.Available;
            if (emit) _nextFlame = now + 0.08f;
            for (int i = _fires.Count - 1; i >= 0; i--)
            {
                FireFx f = _fires[i];
                if (now >= f.until)
                {
                    _fires.RemoveAt(i);
                    continue;
                }
                if (!emit || (f.at - focus).sqrMagnitude > 70f * 70f) continue;
                for (int k = 0; k < 2; k++)
                {
                    Vector2 p = Random.insideUnitCircle * f.radius * 0.85f;
                    CartoonFx.Burst(f.at + new Vector3(p.x, 0.3f, p.y), Vector3.up, Random.Range(0.6f, 1.1f),
                        Color.Lerp(new Color(1f, 0.45f, 0.08f), new Color(1f, 0.85f, 0.25f), Random.value), 0.4f);
                }
                if (Random.value < 0.25f)
                    CartoonFx.Puff(f.at + Vector3.up * 1.2f, Random.Range(0.6f, 1f), Vector3.up * 1.6f, 1.2f, new Color(0.25f, 0.24f, 0.25f));
            }
        }

        /// <summary>
        /// A smoke grenade's cloud (M3): big slow puffs that swell, hang for the cloud's seconds and shrink away. Only
        /// the bots are blinded by the rules; for players the puffs are the cover.
        /// </summary>
        private static void SmokeCloud(Vector3 at, float radius, float seconds)
        {
            if (!CartoonFx.Available)
            {
                RushVfx.Spawn(RushVfxId.Dust, at, radius, seconds);
                return;
            }
            for (int i = 0; i < 16; i++)
            {
                float a = i * 2.39996f, d = radius * 0.75f * Mathf.Sqrt((i + 0.5f) / 16f);
                Vector3 p = at + new Vector3(Mathf.Cos(a) * d, 0.6f + (i % 3) * 0.9f, Mathf.Sin(a) * d);
                CartoonFx.Puff(p, radius * Random.Range(0.55f, 0.8f), new Vector3(Mathf.Cos(a), 0.15f, Mathf.Sin(a)) * 0.25f, seconds * Random.Range(0.85f, 1.05f));
            }
        }

        /// <summary>A gun going off: the flash, the gun's kick, the camera's kick on your own, the sound.</summary>
        private static void Bang(FighterView a, Vector3 muzzle, GunKind g, bool mine, FollowCamera cam, Vector3 at, Vector3 listener)
        {
            RushVfx.Spawn(RushVfxId.MuzzleFlash, muzzle, 1.5f, 0.2f);
            a?.OnShot();
            if (mine) cam.Kick(Kick(g));
            Sound(RushSfx.WeaponFire, at, listener, mine ? 0.55f : 0.45f, Pitch(g), 0.04f);
        }

        /// <summary>How hard your own shot kicks the camera, per gun.</summary>
        private static float Kick(GunKind g)
        {
            switch (g)
            {
                case GunKind.Shotgun:
                case GunKind.DoubleBarrel: return 0.7f;
                case GunKind.M79: return 0.6f;
                case GunKind.Bazooka: return 0.9f;
                case GunKind.Dragunov:
                case GunKind.DesertEagle: return 0.5f;
                case GunKind.Revolver: return 0.45f;
                case GunKind.AK47:
                case GunKind.M16: return 0.22f;
                default: return 0.14f;
            }
        }

        /// <summary>The shot's pitch, per gun: light guns higher, heavy ones lower.</summary>
        private static float Pitch(GunKind g)
        {
            switch (g)
            {
                case GunKind.Uzi:
                case GunKind.Tech9: return 1.35f;
                case GunKind.Minigun: return 1.5f;
                case GunKind.Revolver:
                case GunKind.DesertEagle: return 0.9f;
                case GunKind.Shotgun:
                case GunKind.DoubleBarrel: return 0.7f;
                case GunKind.Dragunov: return 0.6f;
                case GunKind.M79: return 0.5f;
                case GunKind.Bazooka: return 0.4f;
                default: return 1.1f;
            }
        }

        // ------------------------------------------------------------------ own shots ahead of the authority

        /// <summary>Own shots shown before the authority's Shot events came back (one entry a bullet, with when; Time.time).</summary>
        private readonly Queue<float> _predicted = new Queue<float>(16);
        /// <summary>The input number the next own shot may go off at (the gun's rate, in ticks), the slot it was worked out for, and the shots sent since the last ack.</summary>
        private float _nextShotSeq;
        private int _predictedSlot = -1;
        private readonly Queue<uint> _shotSeqs = new Queue<uint>(16);

        /// <summary>
        /// Own shots ahead of the authority (session 14: with lag, your own shot waited a round trip): when this tick's
        /// input pulls the trigger and the client can tell the gun goes off (on foot and free, a loaded gun at its rate,
        /// no reload, sprint or wall), the flash, the bullets, the kick and the sound play at once, along the line the
        /// rules will fire (the same height aim, the spread drawn here). The authority's Shot events for them are then
        /// skipped (<see cref="TakePredicted"/>); its hits still end the bullets. Call after <see cref="MatchClient.SendInput"/>.
        /// </summary>
        public void PredictShot(MatchClient client, IReadOnlyList<FighterView> views, in FighterInput input, FollowCamera cam)
        {
            CannonSettings cfg = CannonSettings.Current;
            uint seq = client.Seq;
            while (_shotSeqs.Count > 0 && _shotSeqs.Peek() <= client.Acked) _shotSeqs.Dequeue();
            int me = client.MyIndex;
            if (!cfg.predictOwnShots || me < 0 || me >= client.FighterCount || me >= views.Count) return;
            if (input.slot != _predictedSlot)
            {
                // Switching guns holds the trigger a moment (MatchSim.StepItems)
                if (_predictedSlot >= 0) _nextShotSeq = Mathf.Max(_nextShotSeq, seq + 0.25f * client.TickRate);
                _predictedSlot = input.slot;
            }
            if (!input.Has(InputButtons.Fire)) return;
            SnapFighter f = client.Fighters[me];
            PrivateState p = client.Me;
            FighterMotion m = client.Predicted;
            if (f.mode != FighterMode.Ground || p.stunned || p.reload01 > 0f || m.Has(MotionFlags.Sprinting) || FighterMotor.FacesWall(m, out _)) return;
            GunSlot slot = p.Gun(input.slot);
            GunStats gun = cfg.Gun(slot.kind);
            // Fists, an empty magazine (counting the shots the authority has not answered yet) or the rate: nothing yet
            if (gun == null || slot.mag - _shotSeqs.Count <= 0 || seq < _nextShotSeq) return;
            float period = client.TickRate / Mathf.Max(0.1f, gun.shotsPerSecond);
            _nextShotSeq = seq - _nextShotSeq < 1f ? _nextShotSeq + period : seq + period;
            _shotSeqs.Enqueue(seq);

            // Where the rules will fire from and how high they aim (MatchSim.FireGun, AimSlope)
            bool crouched = m.Has(MotionFlags.Crouched);
            Vector3 flat = FighterInput.YawToDirection(input.Yaw);
            Vector3 from = m.position + Vector3.up * Fighter.ChestHeight(crouched) + flat * 0.55f;
            float maxDist = gun.range * Mathf.Max(1f, cfg.bulletReach), best = maxDist, slope = 0f;
            MapCollision map = client.Map.collision;
            for (int i = 0; i < client.FighterCount && gun.bulletSpeed > 0f; i++)
            {
                SnapFighter t = client.Fighters[i];
                if (i == me || t.mode != FighterMode.Ground) continue;
                Vector3 rel = t.position - from;
                float along = rel.x * flat.x + rel.z * flat.z;
                if (along < 0.5f || along > best || Mathf.Abs(rel.x * flat.z - rel.z * flat.x) > cfg.fighterRadius * 1.6f) continue;
                Vector3 chest = t.position + Vector3.up * Fighter.ChestHeight(t.Has(SnapFlags.Crouched));
                if (!map.LineClear(from, chest, SolidFlags.Shots)) continue;
                best = along;
                float dy = chest.y - from.y;
                slope = Mathf.Abs(dy) > 0.35f ? Mathf.Clamp(dy / along, -1.5f, 1.5f) : 0f;
            }
            float speed01 = Mathf.Clamp01(new Vector2(m.velocity.x, m.velocity.z).magnitude / cfg.runSpeed);
            float spread = gun.spread + gun.moveSpread * speed01;
            if (crouched || input.Has(InputButtons.Aim)) spread *= cfg.steadySpread;
            FighterView view = views[me];
            Vector3 muzzle = view.Muzzle;
            for (int k = 0; k < gun.pellets; k++)
            {
                float yaw = input.Yaw + (Random.value + Random.value - 1f) * spread;
                Vector3 d = gun.bulletSpeed > 0f ? (FighterInput.YawToDirection(yaw) + Vector3.up * slope).normalized : FighterInput.YawToDirection(yaw);
                float wall = map.Raycast(from, d, maxDist, SolidFlags.Shots, out RayHit hit) ? hit.distance : maxDist;
                if (gun.bulletSpeed > 0f) SpawnBullet(muzzle, from + d * wall, gun.bulletSpeed, client.MyId.Value, gun.kind);
                else Tracer(muzzle, from + d * wall, gun.kind == GunKind.Shotgun);
                _predicted.Enqueue(Time.time);
            }
            Bang(view, muzzle, gun.kind, true, cam, from, cam.Focus);
        }

        /// <summary>One own Shot event was shown already (a bullet predicted in the last second): skip it.</summary>
        private bool TakePredicted()
        {
            while (_predicted.Count > 0 && Time.time - _predicted.Peek() > 1f) _predicted.Dequeue();
            if (_predicted.Count == 0) return false;
            _predicted.Dequeue();
            return true;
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

        /// <summary>A bullet you can see: a bright head and a short glowing tail flying at the bullet's speed.</summary>
        private void SpawnBullet(Vector3 from, Vector3 to, float speed, uint owner, GunKind gun)
        {
            if (speed <= 0f) return;
            if (_bulletMaterial == null) _bulletMaterial = GreyboxKit.Glow(new Color(1f, 0.92f, 0.6f, 1f), 4f);
            BulletFx b = null;
            foreach (BulletFx x in _bullets)
                if (!x.active) { b = x; break; }
            if (b == null)
            {
                if (_bullets.Count >= 160) b = _bullets[0];
                else
                {
                    LineRenderer lr = new GameObject("Bullet").AddComponent<LineRenderer>();
                    lr.transform.SetParent(_root, false);
                    lr.positionCount = 2;
                    lr.useWorldSpace = true;
                    lr.sharedMaterial = _bulletMaterial;
                    lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    lr.receiveShadows = false;
                    lr.numCapVertices = 2;
                    lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.02f), new Keyframe(1f, 0.13f));
                    b = new BulletFx { line = lr };
                    _bullets.Add(b);
                }
            }
            Vector3 d = to - from;
            b.from = from;
            b.length = d.magnitude;
            b.dir = b.length > 1e-4f ? d / b.length : Vector3.forward;
            b.speed = speed;
            b.born = _now;
            b.owner = owner;
            b.active = true;
            b.hitFighter = false;
            Color head = gun == GunKind.Shotgun || gun == GunKind.DoubleBarrel ? new Color(1f, 0.7f, 0.35f) : gun == GunKind.AK47 || gun == GunKind.M16 || gun == GunKind.Dragunov ? new Color(1f, 0.95f, 0.55f)
                : gun == GunKind.M79 || gun == GunKind.Bazooka ? new Color(1f, 0.5f, 0.2f) : new Color(1f, 0.85f, 0.45f);
            b.line.startColor = new Color(head.r, head.g * 0.6f, head.b * 0.4f, 0f);
            b.line.endColor = head;
            b.line.widthMultiplier = gun == GunKind.Shotgun || gun == GunKind.DoubleBarrel ? 0.7f : gun == GunKind.Uzi || gun == GunKind.Tech9 || gun == GunKind.Minigun ? 0.8f : gun == GunKind.M79 ? 1.8f : gun == GunKind.Bazooka ? 2.6f : 1f;
            b.trail = gun == GunKind.Bazooka;
            b.nextPuff = 0f;
            b.line.SetPosition(0, from);
            b.line.SetPosition(1, from);
            b.line.gameObject.SetActive(true);
        }

        /// <summary>Stops the shooter's bullet that passes through <paramref name="at"/> there (its Hit event).</summary>
        private void EndBullet(uint owner, Vector3 at)
        {
            BulletFx best = null;
            float bestD = 1.6f;
            foreach (BulletFx b in _bullets)
            {
                if (!b.active || b.owner != owner || b.hitFighter) continue;
                Vector3 rel = at - b.from;
                float along = Vector3.Dot(rel, b.dir);
                if (along < -0.5f || along > b.length + 0.5f) continue;
                float perp = (rel - b.dir * along).magnitude;
                if (perp >= bestD) continue;
                bestD = perp;
                best = b;
            }
            if (best == null) return;
            best.length = Mathf.Max(0f, Vector3.Dot(at - best.from, best.dir));
            best.hitFighter = true;
        }

        private void UpdateBullets()
        {
            float now = _now;
            foreach (BulletFx b in _bullets)
            {
                if (!b.active) continue;
                float travelled = (now - b.born) * b.speed;
                if (travelled >= b.length)
                {
                    // At its wall: a puff of dust (a fighter hit has its own spark)
                    if (!b.hitFighter) RushVfx.Spawn(RushVfxId.Impact, b.from + b.dir * b.length, 1f, 0.6f);
                    b.active = false;
                    b.line.gameObject.SetActive(false);
                    continue;
                }
                float tail = Mathf.Max(0f, travelled - Mathf.Min(2.4f, b.speed * 0.035f));
                b.line.SetPosition(0, b.from + b.dir * tail);
                b.line.SetPosition(1, b.from + b.dir * travelled);
                if (b.trail && now >= b.nextPuff && CartoonFx.Available)
                {
                    b.nextPuff = now + 0.04f;
                    CartoonFx.Puff(b.from + b.dir * travelled, Random.Range(0.35f, 0.55f), Random.insideUnitSphere * 0.4f, 0.7f);
                }
            }
        }

        /// <summary>A damage number that pops up where the hit landed (head shots bigger, in orange).</summary>
        private void Number(Vector3 at, int value, bool head)
        {
            NumberFx n = null;
            foreach (NumberFx x in _numbers)
                if (!x.text.gameObject.activeSelf) { n = x; break; }
            if (n == null)
            {
                if (_numbers.Count >= 24) n = _numbers[0];
                else
                {
                    TextMeshPro t = GreyboxKit.Label(_root, "", Vector3.zero, Vector3.forward, 6f, Color.white);
                    t.outlineWidth = 0.32f;
                    t.fontStyle = FontStyles.Bold;
                    n = new NumberFx { text = t };
                    _numbers.Add(n);
                }
            }
            n.text.text = head ? value + "!" : value.ToString();
            n.color = head ? new Color(1f, 0.5f, 0.15f) : new Color(1f, 0.95f, 0.55f);
            n.text.fontSize = head ? 4.8f : 3.6f;
            n.at = at + new Vector3(Random.Range(-0.3f, 0.3f), 0.6f, 0f);
            n.born = Time.time;
            n.text.gameObject.SetActive(true);
        }

        private void UpdateNumbers(Camera cam)
        {
            float now = Time.time;
            foreach (NumberFx n in _numbers)
            {
                if (!n.text.gameObject.activeSelf) continue;
                float t = (now - n.born) / 0.8f;
                if (t >= 1f)
                {
                    n.text.gameObject.SetActive(false);
                    continue;
                }
                n.text.transform.position = n.at + Vector3.up * (1.4f * t - 0.6f * t * t);
                if (cam != null) n.text.transform.rotation = cam.transform.rotation;
                float pop = t < 0.15f ? Mathf.Lerp(1.25f, 1f, t / 0.15f) : 1f;
                n.text.transform.localScale = Vector3.one * pop;
                Color c = n.color;
                c.a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                n.text.color = c;
            }
        }

        private void FadeTracers()
        {
            for (int i = 0; i < _tracers.Count; i++)
                if (Time.time >= _tracerEnd[i] && _tracers[i].gameObject.activeSelf) _tracers[i].gameObject.SetActive(false);
        }
    }
}
