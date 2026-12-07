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
        /// <summary>PlayerPrefs: 1 once the first-match training is done on this device (it never shows again).</summary>
        private const string TutorialKey = "CannonCity_TutorialDone";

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
        /// <summary>The kill cam (GDD: 2 s of who got you, with what, their health left): until when (Time.time), and the gun.</summary>
        public float KillCamUntil { get; private set; } = -99f;
        public GunKind KillCamGun { get; private set; }
        public bool InKillCam => MeOut && !Over && Time.time < KillCamUntil;
        public int Placement { get; private set; }
        public bool Won { get; private set; }
        public bool Over { get; private set; }
        public float OverAt { get; private set; }
        public int MatchesPlayed { get; private set; }
        /// <summary>Brawl: when the own fighter goes back into the cannon, and when that cannon fires by itself (Time.time).</summary>
        public float RespawnAt { get; private set; }
        /// <summary>Brawl, back on the deck: when the rules put the own fighter into the nearest free cannon (Time.time).</summary>
        public float DeckUntil { get; private set; }
        public float CannonFiresAt { get; private set; }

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
            // The ragdolls are stepped by the runner (StepRagdolls), so they slow down with the drawn world
            Physics.simulationMode = SimulationMode.Script;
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

        /// <summary>PLAY on the home screen, or PLAY AGAIN on the results: a new offline match with 15 bots (the training first on a new device).</summary>
        public void Play()
        {
            Playing = true;
            MeOut = Won = Over = false;
            Placement = 0;
            Feed.Clear();
            Stats = default;
            Reward = null;
            _boardFrom = null;
            _startPending = true;
            _tutorialNext = TutorialDue();
        }

        /// <summary>The first-match training's steps (the HUD words them, the views draw the arrow).</summary>
        public TutorialGuide Guide { get; } = new TutorialGuide();
        /// <summary>The match on screen is the first-match training.</summary>
        public bool Tutorial => Client != null && Client.InMatch && Client.Tutorial;
        private bool _tutorialNext;
        private static bool _tutorialForced;
        private int _guideStep;

        /// <summary>
        /// Whether the next match is the training (owner, 2026-12-03): until it has been finished once on this device,
        /// while <see cref="CannonSettings.tutorial"/> is on. ?tutorial=1 on a web build forces it once per page load,
        /// ?tutorial=0 skips it.
        /// </summary>
        private static bool TutorialDue()
        {
            string url = Application.absoluteURL ?? "";
            if (url.Contains("tutorial=0")) return false;
            if (url.Contains("tutorial=1") && !_tutorialForced)
            {
                _tutorialForced = true;
                return true;
            }
            return CannonSettings.Current.tutorial && PlayerPrefs.GetInt(TutorialKey, 0) == 0;
        }

        private void Update()
        {
            // Browser frame times wobble by a few milliseconds around the display's steady beat; stepping the ticks,
            // the clock and the camera by the raw numbers moved everything unevenly from frame to frame (judder)
            float dt = RushPerformance.SmoothDeltaTime(Time.unscaledDeltaTime);
            DressWhenQuiet();
            StepRagdolls(dt * (Client != null && Client.InMatch ? Client.ViewRate : 1f));
            if (Input.GetKeyDown(KeyCode.V) && CannonSettings.Current.cameraSwitch) NextView();
            Controls.UpdatePointer(WantsPointerLock());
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
                Client.Hello(_net.Identity.PlayerId, _net.Identity.DisplayName, MatchesPlayed < CannonSettings.Current.easyMatches);
            }
            if (_startPending && Host != null && Host.Players > 0)
            {
                _startPending = false;
                ulong seed = (ulong)System.DateTime.UtcNow.Ticks ^ ((ulong)MatchesPlayed << 40);
                Host.StartMatch(seed, CannonSettings.Current.offlineLobbySeconds, _tutorialNext);
            }

            bool running = (Host != null && Host.Sim != null) || Client.InMatch;
            float tick = 1f / Mathf.Max(10, Client.InMatch ? Client.TickRate : CannonSettings.Current.simTickRate);
            // Presses are read every frame and kept for the next tick, so none falls between ticks
            Controls.LookOff = Over;
            if (Client.InMatch) Controls.Poll(Client, Cam, dt);
            if (running)
            {
                _tickAcc += dt;
                int steps = 0;
                while (_tickAcc >= tick && steps < 5)
                {
                    if (Client.InMatch)
                    {
                        FighterInput input = Controls.Build(Client, Cam, tick);
                        Client.SendInput(input);
                        // The own shot shows at once, not a round trip later (the authority's events for it are skipped)
                        if (_viewsMatch == Client.MatchNumber && Client.HasSnapshot) _fx.PredictShot(Client, _fighters, input, Cam);
                    }
                    // Deliver the input before the authority's tick (at once on a loopback without simulated lag), so
                    // each input runs there exactly once, in step with the prediction. Before, a frame with two ticks
                    // ran the newest input twice on the authority: a correction the player saw as a jolt while moving
                    Session.Pump(0f);
                    Host?.Tick(tick);
                    _tickAcc -= tick;
                    steps++;
                }
                if (steps == 5) _tickAcc = 0f; // a long stall: drop the backlog rather than spiral
            }
            Client.TickAlpha = _tickAcc / tick;
            Client.Update(dt);
            Map.AnimateCannons(dt, Cam.Focus);
            Map.AnimateCars(Cam.Focus);

            if (!Client.InMatch || !Client.HasSnapshot)
            {
                MenuCamera(dt);
                return;
            }
            if (_viewsMatch != Client.MatchNumber) NewMatchViews();
            ReadEvents();
            DrawMatch(dt);
        }

        /// <summary>
        /// Third person on desktop: the pointer stays locked while the own fighter is on foot in a running match, so the
        /// mouse turns the camera; it is freed on the deck and in the cannon (the cannon aims by dragging), when knocked
        /// out, on the results card, in menus, during a break and while the tab is in the background.
        /// </summary>
        private bool WantsPointerLock()
        {
            if (Cam == null || !Cam.TurnsWithPlayer || !Playing || Over || MeOut || Session == null) return false;
            MatchClient c = Client;
            if (c == null || !c.InMatch || !c.HasSnapshot || c.MyIndex < 0 || c.MyIndex >= c.FighterCount) return false;
            if (c.Fighters[c.MyIndex].mode != FighterMode.Ground) return false;
            return Application.isFocused && !Portals.Current.IsAdPlaying;
        }

        /// <summary>
        /// The streamed city (ArtStream) replaces the blockout once it has landed, at a quiet moment (owner, session
        /// 16): dressing the map takes a hitch, so not while the own fighter is on foot in a running match, unless
        /// <see cref="CannonSettings.dressInFights"/>. The art pack's effects come in with it.
        /// </summary>
        private void DressWhenQuiet()
        {
            if (Map == null || !Map.CanDress) return;
            if (!CannonSettings.Current.dressInFights && OnFootInMatch()) return;
            float start = Time.realtimeSinceStartup;
            Map.Dress();
            MatchEffects.UseKit(CityKit.Current);
            Debug.Log($"[MatchRunner] City dressed: {Map.Dressed} pieces in {(Time.realtimeSinceStartup - start) * 1000f:0} ms");
        }

        /// <summary>The own fighter is on foot in a running match (not on the deck, in the cannon or flight, knocked out or done).</summary>
        private bool OnFootInMatch()
        {
            MatchClient c = Client;
            if (Session == null || Over || MeOut || c == null || !c.InMatch || !c.HasSnapshot) return false;
            return c.MyIndex >= 0 && c.MyIndex < c.FighterCount && c.Fighters[c.MyIndex].mode == FighterMode.Ground;
        }

        private float _physicsAcc;

        /// <summary>
        /// Unity's physics moves only the ragdolls (the rules have their own collision), stepped here at the drawn
        /// clock's pace so a knockout's ragdoll flies in slow motion with everything else (session 14).
        /// </summary>
        private void StepRagdolls(float dt)
        {
            float step = Time.fixedDeltaTime;
            if (step <= 0f) return;
            _physicsAcc = Mathf.Min(_physicsAcc + dt, step * 4f);
            while (_physicsAcc >= step)
            {
                Physics.Simulate(step);
                _physicsAcc -= step;
            }
        }

        private void MenuCamera(float dt)
        {
            float t = Time.time * 0.05f;
            Cam.Menu(new Vector3(Mathf.Sin(t) * 60f, 0f, Mathf.Cos(t * 0.7f) * 40f), dt);
            _views?.SetAim(false);
            _views?.Board(null);
            _views?.FreeCannons(null, 0, false, null);
            Map?.ShowClouds(true);
            Map?.Cutaway(Cam.Cam.transform.position, null, dt);
            BoardCannon = -1;
            _views?.SetThrow(false);
            _views?.AimLine(false, default, default, false);
            _views?.TargetBar(null, 0f, 0f, null);
            _views?.Lock(null);
            _views?.Marker(null);
            SetTargeted(-1);
        }

        private void NewMatchViews()
        {
            _viewsMatch = Client.MatchNumber;
            foreach (FighterView v in _fighters)
                if (v != null) Destroy(v.gameObject);
            _fighters.Clear();
            _views.ResetMatch();
            _fx.Clear();
            Map.ResetCars();
            _targeted = -1;
            _shotAt = new float[Client.Roster.Length];
            _hitMeAt = new float[Client.Roster.Length];
            for (int i = 0; i < _shotAt.Length; i++) _shotAt[i] = _hitMeAt[i] = -99f;
            for (int i = 0; i < Client.Roster.Length; i++)
            {
                System.Random rng = new System.Random((int)(Client.Seed & 0x7FFFFFFF) + i * 977);
                Outfits.Look look = i % 5 == 3 ? Outfits.Boss(rng.Next(12)) : i % 7 == 5 ? Outfits.Thug(rng) : Outfits.Citizen(rng);
                // M4: the player wears the locker's outfit (Kadeo's own colours by default)
                bool dressed = false;
                if (i == Client.MyIndex && Profile.WornLook(out Outfits.Look worn))
                {
                    look = worn;
                    dressed = true;
                }
                _fighters.Add(FighterView.Create(_fighterRoot, i, Client.NameOf(new NetId((uint)(i + 1))), i == Client.MyIndex, look, null, !dressed));
            }
            Cam.Snap();
            _matchStartTime = Time.time;
            // The training is not a match: the easy first matches (easyMatches) still come after it
            if (!Client.Tutorial)
            {
                MatchesPlayed++;
                PlayerPrefs.SetInt(MatchesKey, MatchesPlayed);
            }
            Guide.Reset(Client.Tutorial);
            _guideStep = Guide.Step;
            GameEvents.SetMatch(MatchesPlayed, Client.Seed.ToString("x"));
            GameEvents.Track("match_start", "fighters", Client.Roster.Length, "backend", Session.Backend.Kind.ToString(),
                "portrait", RushScreenLayout.IsPortrait, "touch", TouchControls.Active, "tutorial", Client.Tutorial);
            Portals.Current.GameplayStart();
            RushAudio.SetMusic(RushMusic.Race);
        }

        /// <summary>The kill feed, knockouts and the end, before the effects play (and clear) the events.</summary>
        private void ReadEvents()
        {
            foreach (SimEvent e in Client.Events)
            {
                CountStats(e);
                // Breakable cars (session 19): smoke, fire, the wreck
                if (e.kind == SimEventKind.Car) Map.SetCarStage(e.value, (CarStage)e.item);
                else if (e.kind == SimEventKind.Broke) Map.Break(e.value, e.pos);
                // A flash the own fighter can see (session 19): the HUD whites out the screen, more the nearer
                if (e.kind == SimEventKind.Flash) Flashed(e);
                int from = (int)e.a.Value - 1;
                if (from >= 0 && from < _shotAt.Length)
                {
                    if (e.kind == SimEventKind.Shot || e.kind == SimEventKind.Thrown) _shotAt[from] = Time.time;
                    else if (e.kind == SimEventKind.Hit && e.b == Client.MyId && from != Client.MyIndex) _hitMeAt[from] = Time.time;
                }
                // The crosshair's kick and hit markers
                if (e.a == Client.MyId && e.b != Client.MyId)
                {
                    if (e.kind == SimEventKind.Shot) MyShotAt = Time.time;
                    else if (e.kind == SimEventKind.Hit && (e.flags & 8) == 0)
                    {
                        MyHitAt = Time.time;
                        MyHitHead = (e.flags & 1) != 0;
                    }
                    else if (e.kind == SimEventKind.Knockout)
                    {
                        MyKnockoutAt = Time.time;
                        MyVictim = Client.NameOf(e.b);
                        MyKnockoutGun = (GunKind)e.item;
                        MyKnockoutCount++;
                    }
                }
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
                        // The kill cam closes in on whoever did it (not the gas, not a fall of one's own)
                        bool byOther = e.a.IsValid && e.a != Client.MyId;
                        KillCamUntil = byOther ? Time.time + CannonSettings.Current.killCamSeconds : -99f;
                        KillCamGun = (GunKind)e.item;
                        if (byOther && CannonSettings.Current.killCamSeconds > 0f)
                        {
                            Cam.Punch(0.45f);
                            // The moment in slow motion (the drawn world only: the rules go on)
                            Client.SlowMotion(CannonSettings.Current.killCamSlowSeconds, CannonSettings.Current.killCamSlow);
                        }
                        // A brawl goes on: back into the cannon in a moment
                        if (Client.Brawl) RespawnAt = Time.time + CannonSettings.Current.respawnSeconds;
                        else EndForMe("knocked_out");
                    }
                    if (e.a == Client.MyId && e.b != Client.MyId) Cam.Punch(0.6f);
                }
                else if (e.kind == SimEventKind.Launched && from >= 0) Map.FireCannon(e.item);
                else if (e.kind == SimEventKind.Respawned && e.a == Client.MyId)
                {
                    MeOut = false;
                    // Back on the deck (session 18): the cannon's own clock starts when they climb in
                    if (CannonSettings.Current.respawnOnDeck) DeckUntil = Time.time + CannonSettings.Current.respawnDeckSeconds;
                    else CannonFiresAt = Time.time + CannonSettings.Current.respawnAimSeconds;
                }
                else if (e.kind == SimEventKind.Boarded && e.a == Client.MyId && Client.Phase == MatchPhase.Play)
                    CannonFiresAt = Time.time + CannonSettings.Current.respawnAimSeconds;
                else if (e.kind == SimEventKind.MatchOver)
                {
                    Over = true;
                    OverAt = Time.time;
                    // The battle royale's last knockout, the win, in slow motion (GDD: the slow-motion finish)
                    if (!Client.Brawl && !Client.Tutorial) Client.SlowMotion(CannonSettings.Current.finishSlowSeconds, CannonSettings.Current.killCamSlow);
                    // The training is done: it never shows again on this device
                    if (Client.Tutorial && e.a == Client.MyId)
                    {
                        PlayerPrefs.SetInt(TutorialKey, 1);
                        PlayerPrefs.Save();
                        GameEvents.Track("tutorial_done", "seconds", Mathf.RoundToInt(Time.time - _matchStartTime));
                    }
                    if (Client.Brawl) Placement = RankOf(Client.MyIndex);
                    if (e.a == Client.MyId)
                    {
                        Won = true;
                        Placement = 1;
                        Portals.Current.HappyTime();
                        RushAudio.Play(RushSfx.Win);
                        RushVfx.Spawn(RushVfxId.Confetti, _fighters[Client.MyIndex].Position + Vector3.up * 3f, 1.5f, 3f);
                        EndForMe("won");
                    }
                    else if (Client.Brawl) EndForMe("time_up");
                }
            }
        }

        /// <summary>A fighter's place on the brawl scoreboard: most knockouts, then fewest times knocked out (1 = top).</summary>
        public int RankOf(int index)
        {
            MatchClient c = Client;
            if (c == null || index < 0 || index >= c.FighterCount) return 0;
            SnapFighter me = c.Fighters[index];
            int rank = 1;
            for (int i = 0; i < c.FighterCount; i++)
            {
                if (i == index) continue;
                SnapFighter o = c.Fighters[i];
                if (o.kills > me.kills || (o.kills == me.kills && (o.deaths < me.deaths || (o.deaths == me.deaths && i < index)))) rank++;
            }
            return rank;
        }

        private bool _ended;

        private void EndForMe(string how)
        {
            if (_ended && _viewsMatch == _endedMatch) return;
            _ended = true;
            _endedMatch = _viewsMatch;
            PrivateState me = Client.Me;
            // The match's coins, paid at once; the end card may double them with a rewarded video
            MatchCoins = Coins.Pay(me.knockouts, Won ? 1 : Placement, CannonSettings.Current);
            CoinsDoubled = false;
            Coins.Add(MatchCoins);
            // M4: XP, levels and the daily missions (not for the training)
            Stats.knockouts = me.knockouts;
            Stats.damage = me.damage;
            Stats.placement = Won ? 1 : Placement > 0 ? Placement : RankOf(Client.MyIndex);
            Stats.won = Won;
            Reward = Client.Tutorial ? null : Profile.Finish(Stats);
            if (Reward != null)
                GameEvents.Track("progress", "xp", Reward.xp, "level", Reward.levelAfter, "missions", Reward.missionsDone.Count, "coins", Reward.levelCoins + Reward.missionCoins);
            GameEvents.Track("match_end", "how", how, "placement", Placement, "knockouts", me.knockouts, "damage", me.damage,
                "seconds", Mathf.RoundToInt(Time.time - _matchStartTime), "coins", MatchCoins);
            Portals.Current.GameplayStop();
            RushAudio.SetMusic(RushMusic.Menu);
        }

        private int _endedMatch = -1;

        /// <summary>M4: what the own fighter did this match (for XP and the daily missions), and what the profile paid at its end (null before, and for the training).</summary>
        public MatchStats Stats;
        public MatchReward Reward { get; private set; }
        private readonly Dictionary<uint, float> _blastHitAt = new Dictionary<uint, float>();
        private Vector3? _boardFrom;

        /// <summary>The own pickups, knockouts by blast or head shot, and cars blown up, from the events.</summary>
        private void CountStats(in SimEvent e)
        {
            NetId me = Client.MyId;
            switch (e.kind)
            {
                case SimEventKind.PickupRemoved:
                    if (e.b == me) Stats.pickups++;
                    break;
                case SimEventKind.Hit:
                    if (e.a == me && (e.flags & 4) != 0) _blastHitAt[e.b.Value] = Time.time;
                    break;
                case SimEventKind.Knockout:
                    if (e.a != me || e.b == me) break;
                    GunStats g = CannonSettings.Current.Gun((GunKind)e.item);
                    if ((g != null && g.explosive) || (e.item == 0 && _blastHitAt.TryGetValue(e.b.Value, out float at) && Time.time - at < 0.25f)) Stats.explosiveKnockouts++;
                    else if (g != null && MyHitHead) Stats.headShotKnockouts++;
                    break;
                case SimEventKind.Car:
                    if (e.a == me && e.item == (byte)CarStage.Wreck) Stats.carsWrecked++;
                    break;
            }
        }

        /// <summary>Metres the own fighter rides a skateboard (a daily mission counts them).</summary>
        private void SkateMetres(in SnapFighter me)
        {
            if (!me.Has(SnapFlags.Board) || me.mode != FighterMode.Ground)
            {
                _boardFrom = null;
                return;
            }
            Vector3 p = me.position;
            if (_boardFrom.HasValue)
            {
                Vector3 d = p - _boardFrom.Value;
                d.y = 0f;
                // A respawn or a snap is not a ride
                if (d.magnitude < 3f) Stats.boardMetres += d.magnitude;
            }
            _boardFrom = p;
        }

        /// <summary>Coins the last match paid (before any doubling), and whether a rewarded video doubled them.</summary>
        public int MatchCoins { get; private set; }
        public bool CoinsDoubled { get; private set; }

        /// <summary>
        /// The end card's DOUBLE COINS (a rewarded video, watched through): the match's coins paid again, once.
        /// </summary>
        public void DoubleCoins()
        {
            if (CoinsDoubled || MatchCoins <= 0) return;
            CoinsDoubled = true;
            Coins.Add(MatchCoins);
            RushAudio.Play(RushSfx.Coin);
            GameEvents.Track("coins_doubled", "coins", MatchCoins, "total", Coins.Total);
        }

        private void DrawMatch(float dt)
        {
            MatchClient c = Client;
            int n = Mathf.Min(c.FighterCount, _fighters.Count);
            SnapFighter me = c.Fighters[c.MyIndex];
            Vector3 focus = Cam.Focus;
            BoardCannon = -1;
            bool meLive = me.mode == FighterMode.Ground || me.mode == FighterMode.Deck;
            for (int i = 0; i < n; i++)
            {
                // Brawl: a knocked-out fighter back in their cannon gets a fresh body (the old one is a ragdoll)
                if (_fighters[i].KnockedOut && c.Fighters[i].mode != FighterMode.Out) RebuildFighter(i);
                // In a slow motion everyone drawn from the snapshots moves and animates at the drawn clock's pace; the
                // own fighter on foot is predicted, live
                _fighters[i].TimeScale = i == c.MyIndex && meLive ? 1f : c.ViewRate;
                _fighters[i].Apply(c.Fighters[i], dt, Cam.Cam, focus, Cam.TurnsWithPlayer);
            }

            // Cannons point where their fighters aim (ours follows the landing ring) and rumble harder as the shot nears
            for (int i = 0; i < n; i++)
            {
                SnapFighter f = c.Fighters[i];
                if (f.mode != FighterMode.Cannon) continue;
                int cannon = f.cannon % MapLayout.CannonCount;
                Vector3 at = i == c.MyIndex ? Controls.CannonAim : MapLayout.Map1.cannons[cannon] + FighterInput.YawToDirection(f.yaw) * 200f;
                Map.AimCannon(cannon, at);
                CannonSettings s = CannonSettings.Current;
                float urgency = c.Phase == MatchPhase.Lobby ? 0.2f
                    : c.Phase == MatchPhase.Launch ? 1f - c.SecondsLeftInPhase / Mathf.Max(1f, s.launchWindowSeconds)
                    : i == c.MyIndex ? 1f - (CannonFiresAt - Time.time) / Mathf.Max(1f, s.respawnAimSeconds) : 0.5f;
                Map.LoadCannon(cannon, urgency);
            }

            CannonSettings cfg = CannonSettings.Current;
            Vector3 chest = me.position + Vector3.up * 1.25f;
            // The third-person camera's spring arm keeps it in front of the city's walls
            Cam.Collision = c.Map.collision;
            // The cannon's high view looks down through the clouds: they go while aiming
            Map.ShowClouds(me.mode != FighterMode.Cannon);
            // The end (GDD: the victory pose): the camera closes in on the winner's dance until the results card
            int winner = Over ? (int)c.Winner.Value - 1 : -1;
            if (winner >= 0 && winner < n && c.Fighters[winner].mode == FighterMode.Ground && c.Fighters[winner].Has(SnapFlags.Emote))
            {
                SnapFighter w = c.Fighters[winner];
                _views.SetAim(false);
                _views.Board(null);
                _views.FreeCannons(null, 0, false, null);
                Cam.Follow(w.position, Vector3.zero, w.position + Vector3.up * 1.25f, dt, true, heading: w.yaw + 180f, zoom: cfg.killCamZoom);
            }
            else switch (me.mode)
            {
                case FighterMode.Cannon:
                {
                    _views.Board(null);
                    _views.FreeCannons(null, 0, false, null);
                    Vector3 cannon = MapLayout.Map1.cannons[me.cannon % MapLayout.CannonCount];
                    Vector3 muzzle = cannon + new Vector3(0f, 2.4f, 1.4f);
                    // The path first, so the camera frames the whole of it
                    _views.Aim(muzzle, Controls.CannonAim, MapLayout.Map1.PlaceName(Controls.CannonAim.x, Controls.CannonAim.z), Cam.Cam, c.Map.collision,
                        Controls.CannonHeld, dt);
                    _views.OtherAims(c, Cam.Cam);
                    Vector3 land = FlightPath.LandingAt(c.Map.collision, Controls.CannonAim.x, Controls.CannonAim.z);
                    Cam.Cannon(cannon + Vector3.up * 1.5f, land, dt, _views.ArcPoints);
                    break;
                }
                case FighterMode.Flying:
                    _views.SetAim(false);
                    _views.Board(null);
                    _views.FreeCannons(null, 0, false, null);
                    Cam.Flight(me.position, _fighters[c.MyIndex].Velocity, dt);
                    break;
                case FighterMode.Out:
                {
                    _views.SetAim(false);
                    _views.Board(null);
                    _views.FreeCannons(null, 0, false, null);
                    int watch = Spectated();
                    Vector3 p = watch >= 0 ? c.Fighters[watch].position : me.position;
                    Cam.Follow(p, Vector3.zero, watch >= 0 ? p + Vector3.up * 1.25f : (Vector3?)null, dt, true,
                        heading: watch >= 0 ? c.Fighters[watch].yaw : (float?)null, zoom: InKillCam ? cfg.killCamZoom : 1f);
                    break;
                }
                default:
                {
                    _views.SetAim(false);
                    // On the deck: the cannon a press of Use (or a walk into it) would climb into
                    _views.Board(me.mode == FighterMode.Deck ? BoardableCannon(c, me) : (Vector3?)null);
                    _views.FreeCannons(c.Map, TakenCannons(c), me.mode == FighterMode.Deck, cfg);
                    SkateMetres(me);
                    bool scoped = me.Has(SnapFlags.Aiming);
                    Vector3 lead = FighterInput.YawToDirection(me.yaw) * (Cam.Rig.lead + (scoped ? cfg.scopeLean : 0f));
                    Cam.Follow(me.position, lead, chest, dt, false, scoped, _fighters[c.MyIndex].Velocity);
                    if (me.mode == FighterMode.Ground) SendView(me.position);
                    break;
                }
            }
            // Large buildings between the camera and the fighter on foot sink to a stub (the cutaway)
            int watched = winner >= 0 && winner < n && c.Fighters[winner].Has(SnapFlags.Emote) ? winner : me.mode == FighterMode.Out ? Spectated() : -1;
            Vector3? cutFor = watched >= 0 && watched == winner ? c.Fighters[winner].position
                : me.mode == FighterMode.Ground ? me.position : watched >= 0 ? c.Fighters[watched].position : (Vector3?)null;
            Map.Cutaway(Cam.Cam.transform.position, cutFor, dt);

            if (Controls.Throwing) _views.Throw(me.position, Controls.ThrowTarget, Cam.Cam, c.Map.collision, cfg.Throwable(c.Me.throwableKind)?.radius ?? 4f);
            else _views.SetThrow(false);

            // Where the gun points, and the enemy under it (or locked by auto-aim): outline, ring and health bar
            bool aimLine = cfg.crosshair && Controls.Aiming && me.mode == FighterMode.Ground && (TouchControls.Active || Controls.FacingAim);
            int target = Controls.AimTarget;
            bool hasTarget = cfg.highlightTarget && target >= 0 && target < n && c.Fighters[target].mode == FighterMode.Ground && me.mode == FighterMode.Ground;
            // Touch (owner, 2026-12-03: "proper indication that enemy is locked and how aim works visually"): a locked
            // enemy gets LOCKED and a pulse of the ring, and while the right stick is held the aim line runs to them
            bool touchLock = hasTarget && TouchControls.Active && Controls.Locked && cfg.touchLockMarks;
            Vector3 aimTo = Controls.AimPoint;
            if (touchLock && TouchControls.AimHeld)
            {
                SnapFighter t = c.Fighters[target];
                aimLine = true;
                aimTo = t.position + Vector3.up * Fighter.ChestHeight(t.Has(SnapFlags.Crouched));
            }
            _views.AimLine(aimLine, _fighters[c.MyIndex].Muzzle, aimTo, hasTarget);
            _views.Lock(hasTarget ? c.Fighters[target].position : (Vector3?)null, target, touchLock);
            // The training's steps and its arrow
            Guide.Update(c, this);
            _views.Marker(Guide.Marker);
            if (Guide.Step != _guideStep)
            {
                _guideStep = Guide.Step;
                if (_guideStep > 0) GameEvents.Track("tutorial_step", "step", _guideStep);
            }
            if (hasTarget)
            {
                SnapFighter t = c.Fighters[target];
                _views.TargetBar(t.position + Vector3.up * 2.2f, t.health / cfg.maxHealth, t.armour / cfg.maxArmour, Cam.Cam);
            }
            else _views.TargetBar(null, 0f, 0f, null);
            // The kill cam outlines whoever got us
            int killer = InKillCam ? (int)KnockedOutBy.Value - 1 : -1;
            SetTargeted(hasTarget ? target : killer >= 0 && killer < n ? killer : -1);
            _views.Tick(c, Cam.Focus, Cam.Cam, dt);
            _fx.Play(c, _fighters, Cam, Cam.Focus, dt);
        }

        /// <summary>On the deck: the free cannon in reach of the own fighter (-1 none), for the HUD's ENTER prompt.</summary>
        public int BoardCannon { get; private set; } = -1;

        /// <summary>
        /// The free cannon the own fighter would climb into (as the authority decides it, <see cref="MatchSim.CannonInReach"/>),
        /// highlighted on the deck; also kept in <see cref="BoardCannon"/> for the HUD.
        /// </summary>
        private Vector3? BoardableCannon(MatchClient c, SnapFighter me)
        {
            BoardCannon = MatchSim.CannonInReach(c.Map, me.position, CannonSettings.Current.boardRange, TakenCannons(c));
            return BoardCannon >= 0 ? c.Map.cannons[BoardCannon] : (Vector3?)null;
        }

        /// <summary>The cannons someone sits in, as the client sees them (one bit each).</summary>
        private static ulong TakenCannons(MatchClient c)
        {
            ulong taken = 0;
            for (int i = 0; i < c.FighterCount; i++)
                if (c.Fighters[i].mode == FighterMode.Cannon) taken |= 1UL << c.Fighters[i].cannon;
            return taken;
        }

        /// <summary>Where a cannon fires, for the deck's prompt: the first named place along its line (fixed directions only).</summary>
        public string CannonGoesTo(int k)
        {
            CannonSettings cfg = CannonSettings.Current;
            MatchClient c = Client;
            if (!cfg.cannonFixedDirections || c == null || k < 0 || k >= c.Map.cannons.Length) return "";
            Vector3 from = c.Map.cannons[k], d = MatchSim.CannonHeading(c.Map, k, cfg);
            for (float s = 120f; s < 520f; s += 20f)
            {
                Vector3 p = from + d * s;
                if (Mathf.Abs(p.x) > MapLayout.Half || Mathf.Abs(p.z) > MapLayout.Half) break;
                MapPlace place = c.Map.PlaceAt(p.x, p.z);
                if (place != null && !string.IsNullOrEmpty(place.name)) return place.name;
            }
            return d.x < -0.25f ? "THE WEST SIDE" : d.x > 0.25f ? "THE EAST SIDE" : "DOWNTOWN";
        }

        /// <summary>The next on-foot camera (V, or the CAM button on touch, while players may switch); the HUD names it.</summary>
        public void NextView()
        {
            if (!CannonSettings.Current.cameraSwitch) return;
            ViewTitle = Cam.NextView();
            ViewChangedAt = Time.unscaledTime;
            _viewSentAt = -99f;
        }

        /// <summary>The on-foot camera's name after the last switch, and when (unscaled time), for the HUD's notice.</summary>
        public string ViewTitle { get; private set; } = "";
        public float ViewChangedAt { get; private set; } = -99f;

        /// <summary>The own last shot, hit (and whether it was a head shot) and knockout (Time.time), for the crosshair.</summary>
        public float MyShotAt { get; private set; } = -99f;
        /// <summary>A flash the own fighter saw (session 19): how strong (0..1) and when it has faded (Time.time), and how long it lasts.</summary>
        public float FlashStrength { get; private set; }
        public float FlashUntil { get; private set; } = -99f;
        public float FlashSeconds { get; private set; } = 1f;

        private void Flashed(in SimEvent e)
        {
            if (Client.MyIndex < 0 || Client.MyIndex >= Client.FighterCount) return;
            SnapFighter me = Client.Fighters[Client.MyIndex];
            if (me.mode != FighterMode.Ground) return;
            Vector3 eye = me.position + Vector3.up * 1.5f;
            float radius = e.value / 10f, d = Vector3.Distance(e.pos, eye);
            if (d > radius || !MapLayout.Map1.collision.LineClear(e.pos, eye, SolidFlags.Sight)) return;
            FlashStrength = 1f - 0.6f * d / radius;
            FlashSeconds = Mathf.Max(0.3f, e.item / 10f * FlashStrength);
            FlashUntil = Time.time + FlashSeconds;
        }
        public float MyHitAt { get; private set; } = -99f;
        public bool MyHitHead { get; private set; }
        public float MyKnockoutAt { get; private set; } = -99f;
        /// <summary>The own last knockout's victim and gun, and a count that rises with each one (the HUD's knockout popup).</summary>
        public string MyVictim { get; private set; } = "";
        public GunKind MyKnockoutGun { get; private set; }
        public int MyKnockoutCount { get; private set; }

        /// <summary>When fighter i last fired or threw, and last hit the own fighter (Time.time): the HUD's off-screen arrows.</summary>
        public float ShotAt(int i) => i >= 0 && i < _shotAt.Length ? _shotAt[i] : -99f;
        public float HitMeAt(int i) => i >= 0 && i < _hitMeAt.Length ? _hitMeAt[i] : -99f;
        private float[] _shotAt = new float[0], _hitMeAt = new float[0];

        private Vector2[] _view = new Vector2[4], _viewSent = new Vector2[4];
        private readonly Vector2[] _viewOutline = new Vector2[8];
        private float _viewSentAt = -99f;

        /// <summary>
        /// Fair sight: tells the authority what the screen shows round the own fighter whenever that changes (another
        /// camera, the phone turned, running pulls the view back), so bots shoot only from inside it.
        /// </summary>
        private void SendView(Vector3 feet)
        {
            if (Time.unscaledTime - _viewSentAt < 0.25f) return;
            // Four corners on a fixed camera; a third-person one's outline ends at its reach and can have more
            int n = Cam.ScreenOutline(feet, CannonSettings.Current.viewMargin, _viewOutline);
            if (n < 3) return;
            if (_view.Length != n)
            {
                _view = new Vector2[n];
                _viewSent = new Vector2[n];
                _viewSentAt = -99f;
            }
            System.Array.Copy(_viewOutline, _view, n);
            float moved = 0f;
            for (int i = 0; i < _view.Length; i++) moved = Mathf.Max(moved, (_view[i] - _viewSent[i]).sqrMagnitude);
            if (_viewSentAt > 0f && moved < 0.5f * 0.5f) return;
            System.Array.Copy(_view, _viewSent, _view.Length);
            _viewSentAt = Time.unscaledTime;
            Client.SendView(_view);
        }

        private void RebuildFighter(int i)
        {
            FighterView old = _fighters[i];
            Outfits.Look look = old.Look;
            _fighters[i] = FighterView.Create(_fighterRoot, i, Client.NameOf(new NetId((uint)(i + 1))), i == Client.MyIndex, look, null, old.OwnColours || i != Client.MyIndex);
            if (_targeted == i) _targeted = -1;
            Destroy(old.gameObject);
        }

        private int _targeted = -1;

        /// <summary>Outlines the targeted enemy (-1: nobody).</summary>
        private void SetTargeted(int index)
        {
            if (index == _targeted) return;
            if (_targeted >= 0 && _targeted < _fighters.Count) _fighters[_targeted].SetTargeted(false);
            _targeted = index;
            if (index >= 0 && index < _fighters.Count) _fighters[index].SetTargeted(true);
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

        private void OnDestroy()
        {
            Shader.SetGlobalVector("_CCSeeThrough", Vector4.zero);
            // A project setting: set back, so a play session in the editor does not leave it stepped by hand
            Physics.simulationMode = SimulationMode.FixedUpdate;
        }
    }
}
