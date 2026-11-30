using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// Runs matches in the scene: the net session over the chosen backend (offline: host and client in this game,
    /// talking through the Local backend), the fixed 30 Hz tick (controls to input to the authority), and every
    /// view: the city, the fighters, pickups, the gas, the cannon aim, effects and the camera. The HUD reads what it
    /// shows from here (the kill feed, the notices, the results) and calls <see cref="Play"/>.
    /// </summary>
    public sealed class MatchRunner : MonoBehaviour
    {
        public struct FeedLine
        {
            public string text;
            public float time;
            public bool mine;
        }

        private const string MatchesKey = "CannonCity_Matches";

        public NetSession Session { get; private set; }
        public MatchClient Client => Session?.Client;
        public MatchHost Host => Session?.Host;
        public PlayerControls Controls { get; } = new PlayerControls();
        public FollowCamera Cam { get; private set; }
        public MapView Map { get; private set; }
        public IReadOnlyList<FighterView> Fighters => _fighters;
        public readonly List<FeedLine> Feed = new List<FeedLine>();

        /// <summary>True from PLAY until the results card's PLAY AGAIN (a match is on screen).</summary>
        public bool Playing { get; private set; }
        public bool MeOut { get; private set; }
        public float MeOutAt { get; private set; }
        public NetId KnockedOutBy { get; private set; }
        public int Placement { get; private set; }
        public bool Won { get; private set; }
        public bool Over { get; private set; }
        public float OverAt { get; private set; }
        public int MatchesPlayed { get; private set; }

        private NetServices _net;
        private MatchViews _views;
        private MatchEffects _fx;
        private readonly List<FighterView> _fighters = new List<FighterView>();
        private Transform _fighterRoot;
        private int _viewsMatch = -1;
        private float _tickAcc;
        private bool _startPending;
        private bool _helloSent;
        private float _matchStartTime;

        public void Init(NetServices net, Camera cam)
        {
            _net = net;
            Cam = FollowCamera.Attach(cam);
            Map = MapView.Build(MapLayout.Map1, transform);
            _views = MatchViews.Create(transform);
            _fighterRoot = new GameObject("Fighters").transform;
            _fighterRoot.SetParent(transform, false);
            _fx = new MatchEffects(transform);
            MatchesPlayed = PlayerPrefs.GetInt(MatchesKey, 0);
            if (net == null) return;
            net.Matchmaker.Find(new MatchRequest { lobbySize = CannonSettings.Current.lobbySize }, progress =>
            {
                if (progress.state != MatchmakingState.Found || Session != null) return;
                Session = new NetSession(net.Backend, net.Backend.IsHost);
            });
        }

        /// <summary>PLAY on the home screen, or PLAY AGAIN on the results: a new offline match with 15 bots.</summary>
        public void Play()
        {
            Playing = true;
            MeOut = Won = Over = false;
            Placement = 0;
            Feed.Clear();
            _startPending = true;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (Session == null)
            {
                // Until the room is ready the backend still needs its pump, or its answer never arrives
                _net?.Backend.Tick(dt);
                MenuCamera(dt);
                return;
            }
            Session.Pump(dt);

            if (!_helloSent && _net != null)
            {
                _helloSent = true;
                Client.Hello(_net.Identity.PlayerId, _net.Identity.DisplayName, MatchesPlayed < 3);
            }
            if (_startPending && Host != null && Host.Players > 0)
            {
                _startPending = false;
                ulong seed = (ulong)System.DateTime.UtcNow.Ticks ^ ((ulong)MatchesPlayed << 40);
                Host.StartMatch(seed, CannonSettings.Current.offlineLobbySeconds);
            }

            bool running = (Host != null && Host.Sim != null) || Client.InMatch;
            if (running)
            {
                float tick = 1f / Mathf.Max(10, Client.InMatch ? Client.TickRate : CannonSettings.Current.simTickRate);
                _tickAcc += dt;
                int steps = 0;
                while (_tickAcc >= tick && steps < 5)
                {
                    if (Client.InMatch) Client.SendInput(Controls.Build(Client, Cam, tick));
                    Host?.Tick(tick);
                    _tickAcc -= tick;
                    steps++;
                }
                if (steps == 5) _tickAcc = 0f; // a long stall: drop the backlog rather than spiral
            }
            Client.Update(dt);

            if (!Client.InMatch || !Client.HasSnapshot)
            {
                MenuCamera(dt);
                return;
            }
            if (_viewsMatch != Client.MatchNumber) NewMatchViews();
            ReadEvents();
            DrawMatch(dt);
        }

        private void MenuCamera(float dt)
        {
            float t = Time.time * 0.05f;
            Cam.Track(new Vector3(Mathf.Sin(t) * 60f, 0f, Mathf.Cos(t * 0.7f) * 40f), Vector3.zero, FollowCamera.Mode.Flight, null, dt);
            _views?.SetAim(false);
            _views?.SetThrow(false);
        }

        private void NewMatchViews()
        {
            _viewsMatch = Client.MatchNumber;
            foreach (FighterView v in _fighters)
                if (v != null) Destroy(v.gameObject);
            _fighters.Clear();
            _views.ResetMatch();
            for (int i = 0; i < Client.Roster.Length; i++)
            {
                System.Random rng = new System.Random((int)(Client.Seed & 0x7FFFFFFF) + i * 977);
                Outfits.Look look = i % 5 == 3 ? Outfits.Boss(rng.Next(12)) : i % 7 == 5 ? Outfits.Thug(rng) : Outfits.Citizen(rng);
                _fighters.Add(FighterView.Create(_fighterRoot, i, Client.NameOf(new NetId((uint)(i + 1))), i == Client.MyIndex, look));
            }
            Cam.Snap();
            _matchStartTime = Time.time;
            MatchesPlayed++;
            PlayerPrefs.SetInt(MatchesKey, MatchesPlayed);
            GameEvents.SetMatch(MatchesPlayed, Client.Seed.ToString("x"));
            GameEvents.Track("match_start", "fighters", Client.Roster.Length, "backend", Session.Backend.Kind.ToString(),
                "portrait", RushScreenLayout.IsPortrait, "touch", TouchControls.Active);
            Portals.Current.GameplayStart();
            RushAudio.SetMusic(RushMusic.Race);
        }

        /// <summary>The kill feed, knockouts and the end, before the effects play (and clear) the events.</summary>
        private void ReadEvents()
        {
            foreach (SimEvent e in Client.Events)
            {
                if (e.kind == SimEventKind.Knockout)
                {
                    string killer = e.a.IsValid ? Client.NameOf(e.a) : "THE GAS";
                    string gun = e.item != 0 ? CannonSettings.Current.Gun((GunKind)e.item)?.title ?? "" : "";
                    bool mine = e.a == Client.MyId || e.b == Client.MyId;
                    Feed.Add(new FeedLine { text = killer + "  ›  " + Client.NameOf(e.b) + (gun.Length > 0 ? "  (" + gun + ")" : ""), time = Time.time, mine = mine });
                    if (Feed.Count > 6) Feed.RemoveAt(0);
                    if (e.b == Client.MyId)
                    {
                        MeOut = true;
                        MeOutAt = Time.time;
                        KnockedOutBy = e.a;
                        Placement = e.value;
                        EndForMe("knocked_out");
                    }
                }
                else if (e.kind == SimEventKind.MatchOver)
                {
                    Over = true;
                    OverAt = Time.time;
                    if (e.a == Client.MyId)
                    {
                        Won = true;
                        Placement = 1;
                        Portals.Current.HappyTime();
                        RushAudio.Play(RushSfx.Win);
                        RushVfx.Spawn(RushVfxId.Confetti, _fighters[Client.MyIndex].Position + Vector3.up * 3f, 1.5f, 3f);
                        EndForMe("won");
                    }
                }
            }
        }

        private bool _ended;

        private void EndForMe(string how)
        {
            if (_ended && _viewsMatch == _endedMatch) return;
            _ended = true;
            _endedMatch = _viewsMatch;
            PrivateState me = Client.Me;
            GameEvents.Track("match_end", "how", how, "placement", Placement, "knockouts", me.knockouts, "damage", me.damage,
                "seconds", Mathf.RoundToInt(Time.time - _matchStartTime));
            Portals.Current.GameplayStop();
            RushAudio.SetMusic(RushMusic.Menu);
        }

        private int _endedMatch = -1;

        private void DrawMatch(float dt)
        {
            MatchClient c = Client;
            int n = Mathf.Min(c.FighterCount, _fighters.Count);
            SnapFighter me = c.Fighters[c.MyIndex];
            Vector3 focus = Cam.Focus;
            for (int i = 0; i < n; i++) _fighters[i].Apply(c.Fighters[i], dt, Cam.Cam, focus);

            // Cannons point where their fighters aim; ours follows the landing ring
            for (int i = 0; i < n; i++)
            {
                SnapFighter f = c.Fighters[i];
                if (f.mode != FighterMode.Cannon) continue;
                int cannon = i % MapLayout.CannonCount;
                Vector3 at = i == c.MyIndex ? Controls.CannonAim : MapLayout.Map1.cannons[cannon] + FighterInput.YawToDirection(f.yaw) * 200f;
                Map.AimCannon(cannon, at);
            }

            CannonSettings cfg = CannonSettings.Current;
            Vector3 chest = me.position + Vector3.up * 1.25f;
            switch (me.mode)
            {
                case FighterMode.Cannon:
                {
                    Vector3 muzzle = MapLayout.Map1.cannons[c.MyIndex % MapLayout.CannonCount] + new Vector3(0f, 2.4f, 1.4f);
                    Cam.Track(Controls.CannonAim, Vector3.zero, FollowCamera.Mode.Cannon, null, dt);
                    _views.Aim(muzzle, Controls.CannonAim, MapLayout.Map1.PlaceName(Controls.CannonAim.x, Controls.CannonAim.z), Cam.Cam, c.Map.collision);
                    break;
                }
                case FighterMode.Flying:
                    _views.SetAim(false);
                    Cam.Track(me.position, Vector3.zero, FollowCamera.Mode.Flight, null, dt);
                    break;
                case FighterMode.Out:
                {
                    _views.SetAim(false);
                    int watch = Spectated();
                    Vector3 p = watch >= 0 ? c.Fighters[watch].position : me.position;
                    Cam.Track(p, Vector3.zero, FollowCamera.Mode.Spectate, watch >= 0 ? p + Vector3.up * 1.25f : (Vector3?)null, dt);
                    break;
                }
                default:
                {
                    _views.SetAim(false);
                    Vector3 lead = FighterInput.YawToDirection(me.yaw) * cfg.cameraLead;
                    if (me.Has(SnapFlags.Aiming)) lead += FighterInput.YawToDirection(me.yaw) * cfg.scopeLean;
                    Cam.Track(me.position, lead, FollowCamera.Mode.Follow, chest, dt);
                    break;
                }
            }

            if (Controls.Throwing) _views.Throw(me.position, Controls.ThrowTarget, Cam.Cam, c.Map.collision);
            else _views.SetThrow(false);
            int lockOn = Controls.AimTarget;
            _views.Lock(lockOn >= 0 && lockOn < n && TouchControls.Active ? c.Fighters[lockOn].position : (Vector3?)null);
            _views.Tick(c, Cam.Focus, Cam.Cam, dt);
            _fx.Play(c, _fighters, Cam, Cam.Focus);
        }

        /// <summary>Whom to watch once knocked out: who got us, while they last, then whoever is nearest.</summary>
        private int Spectated()
        {
            MatchClient c = Client;
            int killer = (int)KnockedOutBy.Value - 1;
            if (killer >= 0 && killer < c.FighterCount && c.Fighters[killer].mode == FighterMode.Ground) return killer;
            int best = -1;
            float bestD = float.MaxValue;
            Vector3 me = c.Fighters[c.MyIndex].position;
            for (int i = 0; i < c.FighterCount; i++)
            {
                if (c.Fighters[i].mode != FighterMode.Ground) continue;
                float d = (c.Fighters[i].position - me).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        private void OnDestroy() => Shader.SetGlobalVector("_CCSeeThrough", Vector4.zero);
    }
}
