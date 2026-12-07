using System;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// Which backend finds rooms and moves bytes (GDD "Multiplayer and modular backends"). Each adapter is its own
    /// assembly, compiled in by a build define; a kind whose adapter is not in the build falls back to Local.
    /// </summary>
    public enum NetBackendKind
    {
        /// <summary>Authority and client in the same game, no sockets. Always in the build (offline play).</summary>
        Local,
        /// <summary>Poki's peer-to-peer library (WebRTC); the host player's browser is the authority. Define NET_POKI_P2P.</summary>
        PokiP2P,
        /// <summary>Playgama's multiplayer, once Playgama gives access. Define NET_PLAYGAMA.</summary>
        Playgama,
        /// <summary>A dedicated server running the simulation headless (Steam, ranked). Define NET_SERVER.</summary>
        Server
    }

    /// <summary>The guns in the game (GDD "Weapons"). M1 has four; the other eight follow in M3. Sent as a byte.</summary>
    public enum GunKind : byte { None, Revolver, Uzi, Shotgun, AK47, Tech9, DesertEagle, DoubleBarrel, M16, Dragunov, Minigun, M79, Bazooka }

    /// <summary>What a fighter throws (M3). One kind is carried at a time, with a count. Same order as the sim's ProjectileKind.</summary>
    public enum ThrowableKind : byte { Grenade, Smoke, Sticky, Impulse, FireBomb, Flash }

    /// <summary>The four kinds of ammo (GDD).</summary>
    public enum AmmoKind : byte { Light, Heavy, Shells, Explosive }

    /// <summary>How well a bot plays (GDD "Bots", difficulty table).</summary>
    public enum BotSkill : byte { Rookie, Regular, Veteran, Elite }

    /// <summary>How a match is won.</summary>
    public enum MatchMode
    {
        /// <summary>A timed brawl (owner, 2026-12-01): knocked-out fighters are fired back in from their cannon; most knockouts when the clock runs out wins.</summary>
        Brawl,
        /// <summary>The GDD's battle royale: one life, the gas closes in, last one standing wins.</summary>
        BattleRoyale
    }

    /// <summary>Which way a player's fighter faces on foot.</summary>
    public enum FacingMode
    {
        /// <summary>Invector free movement: turns to face where they run; faces the aim only while shooting, aiming or throwing.</summary>
        MoveDirection,
        /// <summary>Twin-stick: always faces the mouse or the aim stick and strafes.</summary>
        Aim
    }

    /// <summary>The camera while aiming the cannon.</summary>
    public enum CannonCameraMode
    {
        /// <summary>Low behind the cannon, looking down the barrel at the landing ring; drag turns the cannon and sets the distance.</summary>
        BehindCannon,
        /// <summary>High over the landing ring on the fixed heading; drag moves the ring (M1's first version).</summary>
        Overhead,
        /// <summary>High behind the shot, pulled back until the cannon, the whole flight and the landing ring are on screen (owner, 2026-12-02: a readable path); drag as behind the cannon.</summary>
        Framed
    }

    /// <summary>The camera on foot (owner, 2026-12-01: modes to try out; V or the CAM button cycles them in a match).</summary>
    public enum ViewMode
    {
        /// <summary>The close high three-quarter view of the first playtests.</summary>
        Close,
        /// <summary>Higher and further, the fighter a little above the middle so as much street shows behind as in front.</summary>
        Brawl,
        /// <summary>Nearly straight down from high up: the widest, most even view.</summary>
        TopDown,
        /// <summary>A long lens on the diagonal, like an isometric toy city; the controls turn with it.</summary>
        Isometric,
        /// <summary>
        /// Behind and a little above the fighter, turning with the player (owner, 2026-12-02: "3rd person proper
        /// camera"): the mouse or the aim stick turns it and the fighter aims where it looks (<see cref="CameraRig.followsAim"/>).
        /// </summary>
        ThirdPerson
    }

    /// <summary>The fighters' body (session 10): the fat guy from Pocket Sniper, or Kadeo, the owner's own character from Fun-Factory.</summary>
    public enum FighterBody
    {
        FatGuy,
        Kadeo
    }

    /// <summary>The camera in flight.</summary>
    public enum FlightCameraMode
    {
        /// <summary>Close behind the fighter along the flight, turning with it.</summary>
        Chase,
        /// <summary>The high three-quarter view on the fixed heading, pulled back (M1's first version).</summary>
        High
    }

    /// <summary>One gun's numbers (GDD gun table: all of them are starting values to tune here).</summary>
    [Serializable]
    public sealed class GunStats
    {
        public GunKind kind;
        public string title;
        public AmmoKind ammo;
        [Tooltip("Damage per hit (per pellet for shotguns).")]
        public float damage = 20f;
        [Tooltip("Hitscan rays per shot (8 for the shotgun).")]
        [Min(1)] public int pellets = 1;
        public float shotsPerSecond = 2f;
        [Min(1)] public int magazine = 10;
        [Tooltip("Full damage up to this distance (m); it falls to half at twice the range; shots stop at bulletReach times it.")]
        public float range = 30f;
        [Tooltip("Spread when standing still (degrees, either side).")]
        public float spread = 1.5f;
        [Tooltip("Extra spread while moving (degrees).")]
        public float moveSpread = 3f;
        public float reloadSeconds = 1.6f;
        [Tooltip("Damage multiplier on a head shot (a hit close to the middle of the body).")]
        public float headMultiplier = 2f;
        [Tooltip("0 common (white), 1 uncommon (green), 2 rare (blue), 3 epic (purple), 4 legendary (gold).")]
        [Range(0, 4)] public int rarity;
        [Tooltip("Touch auto-aim and bots: the gun's useful range (m).")]
        public float autoAimRange = 25f;
        [Tooltip("Bullet speed (m/s): bullets fly and can be seen and dodged. 0 = an instant hit (hitscan).")]
        public float bulletSpeed = 70f;
        [Tooltip("How hard a hit shoves the target (m/s). Hits in one tick add up; past flingKnockback the target is sent flying.")]
        public float knockback = 1.5f;
        [Tooltip("The bullet bursts where it ends (a fighter, a wall or its reach) instead of hitting: a blast of its damage within explodeRadius (the M79).")]
        public bool explosive;
        public float explodeRadius = 3.5f;
    }

    /// <summary>M4: what a daily mission counts (one match's worth is added at its end).</summary>
    public enum MissionKind : byte { Knockouts, Wins, TopFive, Matches, Damage, Pickups, ExplosiveKnockouts, HeadShotKnockouts, CarsWrecked, BoardMetres }

    /// <summary>M4: one mission of the daily pool: "{0}" in the title is the target.</summary>
    [Serializable]
    public sealed class MissionStats
    {
        public MissionKind kind;
        public string title;
        [Min(1)] public int target = 5;
        [Min(0)] public int coins = 60;
        [Min(0)] public int xp = 150;
    }

    /// <summary>M4: an outfit for the locker: the colours Kadeo's sweater, trousers, skin and hair take (the toon shader's regions).</summary>
    [Serializable]
    public sealed class OutfitStats
    {
        public string title;
        public Color top = Color.white, pants = Color.gray, skin = new Color(1f, 0.86f, 0.72f), hair = new Color(0.17f, 0.12f, 0.09f);
        [Tooltip("0: free. The first outfit (Kadeo's own colours) is always owned.")]
        [Min(0)] public int price;
        [Tooltip("The player level it unlocks at (it can be bought from then on).")]
        [Min(1)] public int level = 1;
    }

    /// <summary>One throwable's numbers (M3; starting values to tune here).</summary>
    [Serializable]
    public sealed class ThrowableStats
    {
        public ThrowableKind kind;
        public string title;
        [Tooltip("Seconds from the throw to the blast (a sticky charge: from when it sticks).")]
        public float fuseSeconds = 3f;
        [Tooltip("Blast radius (m), or the smoke cloud's radius.")]
        public float radius = 4f;
        [Tooltip("Blast damage at the centre (0 for smoke).")]
        public float damage = 100f;
        [Tooltip("Sticks to the first wall or ground it touches instead of bouncing.")]
        public bool sticky;
        [Tooltip("Makes a smoke cloud instead of a blast: bots cannot see through it.")]
        public bool smoke;
        public float smokeSeconds = 10f;
        [Tooltip("Session 19: the blast flings this many times a frag's fling (blastFling); a blast with no damage leaves nobody down to get up (the bounce bomb).")]
        public float fling = 1f;
        [Tooltip("Session 19: bursts the moment it touches anything (the fire bomb) instead of bouncing until its fuse runs out.")]
        public bool impact;
        [Tooltip("Session 19: leaves a patch of fire as wide as radius for fireSeconds, hurting whoever stands in it fireDamage a second (cars too).")]
        public bool fire;
        public float fireSeconds = 6f, fireDamage = 16f;
        [Tooltip("Session 19: a flash instead of a blast: bots who see it within radius are blinded for up to flashSeconds; players get a white screen.")]
        public bool flash;
        public float flashSeconds = 3.5f;
        [Range(1, 12)] public int maxCarry = 6;
        [Range(0, 4)] public int rarity = 1;
    }

    /// <summary>One on-foot camera (<see cref="ViewMode"/>): where it sits and how much it shows, landscape and portrait.</summary>
    [Serializable]
    public sealed class CameraRig
    {
        public ViewMode mode;
        public string title;
        [Tooltip("Tilt down from level (degrees). The fixed cameras look steeply down; the third-person one nearly level, along the street.")]
        [Range(0f, 89f)] public float pitch = 47f;
        [Tooltip("Heading of the view (degrees): 0 looks north up the street grid, 45 along the diagonal. The controls turn with it. A rig that follows the aim adds it to the aim (0: straight behind).")]
        public float yaw;
        [Tooltip("Landscape: distance from the fighter (m) and vertical field of view.")]
        public float distance = 11f;
        public float fov = 45f;
        [Tooltip("Portrait phones: distance and vertical field of view.")]
        public float portraitDistance = 13.5f;
        public float portraitFov = 56f;
        [Tooltip("The view leads this far towards where the fighter aims or moves (m).")]
        public float lead = 1.6f;
        [Tooltip("Where the fighter sits on the screen, up from the bottom edge (0.5 the middle). A little above the middle shows as much street behind them as in front.")]
        [Range(0.3f, 0.7f)] public float screenHeight = 0.5f;
        [Tooltip("Turns with the player (third person): the mouse or the aim stick turns it, the fighter aims where it looks, and fair sight turns this view with each fighter's aim. Off: the fixed heading above.")]
        public bool followsAim;
        [Tooltip("Following the aim: the camera turns round a point this high above the feet (m), about the drawn fighter's head.")]
        public float pivotHeight;
        [Tooltip("Following the aim: the camera stands this far to the right of that point (m), so the fighter does not hide the middle of the screen where the crosshair is.")]
        public float shoulder;
        [Tooltip("Following the aim: fair sight counts this view no further than this ahead of the feet (m). A screen that looks along the street shows the horizon, so its top never meets chest height.")]
        public float viewReach;

        /// <summary>
        /// What this camera shows round a fighter's feet at rest on a landscape screen <paramref name="aspect"/> wide
        /// for its height: the screen's corners, inset by <paramref name="margin"/> of its size, where they meet chest
        /// height, relative to the feet (x, z). The pose FollowCamera gives it, without the lead, spring and run pull-back.
        /// </summary>
        public void Outline(float aspect, float margin, Vector2[] corners)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            float t = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            Vector3 pos = Eye();
            for (int i = 0; i < 4 && i < corners.Length; i++)
            {
                float x = i == 1 || i == 2 ? 1f - margin : margin, y = i >= 2 ? 1f - margin : margin;
                Vector3 dir = rot * new Vector3((x * 2f - 1f) * t * aspect, (y * 2f - 1f) * t, 1f);
                Vector3 p = pos + dir * ((1.2f - pos.y) / Mathf.Min(-1e-3f, dir.y));
                corners[i] = new Vector2(p.x, p.z);
            }
        }

        /// <summary>
        /// Where this camera sits at rest in landscape, from the fighter's feet (FollowCamera's pose with its lens shift,
        /// without the lead). A rig that follows the aim turns round its pivot over the head, out at the shoulder, for
        /// a fighter aiming north (turn it by the fighter's yaw).
        /// </summary>
        public Vector3 Eye()
        {
            if (followsAim)
            {
                Arm(0f, pitch, distance, out Vector3 pivot, out Vector3 side, out Vector3 back);
                return pivot + side + back;
            }
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            float t = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            return -(rot * Vector3.forward) * distance - rot * Vector3.up * ((screenHeight - 0.5f) * 2f * distance * t);
        }

        /// <summary>
        /// A rig that follows the aim (screenHeight and lead unused): from the feet, the point it turns round (over the
        /// head), the step out to the shoulder, and the arm back to the camera, for a fighter aiming along
        /// <paramref name="aimYaw"/> (plus this rig's yaw) with the camera at <paramref name="armPitch"/> and
        /// <paramref name="armDistance"/>. The spring arm (CameraCut.Arm) shortens the last two where the city is in the way.
        /// </summary>
        public void Arm(float aimYaw, float armPitch, float armDistance, out Vector3 pivot, out Vector3 side, out Vector3 back)
        {
            float heading = aimYaw + yaw;
            pivot = Vector3.up * pivotHeight;
            side = Quaternion.Euler(0f, heading, 0f) * Vector3.right * shoulder;
            back = -(Quaternion.Euler(armPitch, heading, 0f) * Vector3.forward) * armDistance;
        }

        /// <summary>
        /// For a rig that follows the aim: what it shows at rest round the feet of a fighter aiming north, as a convex
        /// outline (x, z from the feet) into <paramref name="into"/> (8 long); returns the corner count. Unlike
        /// <see cref="Outline"/> it holds when the top of the screen looks above the horizon: it ends
        /// <see cref="viewReach"/> ahead of the feet.
        /// </summary>
        public int ReachOutline(float aspect, float margin, Vector2[] into)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            return ClippedOutline(Eye(), rot, Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), aspect, margin, 1.2f, viewReach > 0f ? viewReach : 40f, into);
        }

        private static readonly Vector2[] ClipA = new Vector2[12], ClipB = new Vector2[12];

        /// <summary>
        /// What a camera at <paramref name="eye"/> turned by <paramref name="rot"/> (lens <paramref name="tan"/> of half
        /// its vertical field of view) shows at height <paramref name="chest"/>, no further than <paramref name="reach"/>
        /// ahead of the origin along its heading: the screen's four edges, inset by <paramref name="margin"/>, and the
        /// reach line, clipped from a large square into a convex outline (x, z) in <paramref name="into"/>. Returns the
        /// corner count, 0 when nothing at that height is on screen.
        /// </summary>
        public static int ClippedOutline(Vector3 eye, Quaternion rot, float tan, float aspect, float margin, float chest, float reach, Vector2[] into)
        {
            float big = Mathf.Abs(reach) * 4f + 200f;
            ClipA[0] = new Vector2(-big, -big);
            ClipA[1] = new Vector2(big, -big);
            ClipA[2] = new Vector2(big, big);
            ClipA[3] = new Vector2(-big, big);
            int n = 4;
            float tx = (1f - 2f * margin) * tan * aspect, ty = (1f - 2f * margin) * tan;
            Vector2[] src = ClipA, dst = ClipB;
            // Each screen edge is a plane through the eye; the inside of it (camera space: left, right, bottom, top)
            // meets the height in a half-plane
            for (int k = 0; k < 4 && n > 0; k++)
            {
                Vector3 inward = k == 0 ? new Vector3(1f, 0f, tx) : k == 1 ? new Vector3(-1f, 0f, tx) : k == 2 ? new Vector3(0f, 1f, ty) : new Vector3(0f, -1f, ty);
                Vector3 w = rot * inward;
                // Inside: w.x x + w.z z >= w.x eye.x + w.z eye.z - w.y (chest - eye.y)
                n = ClipHalf(src, n, new Vector2(-w.x, -w.z), -(w.x * eye.x + w.z * eye.z - w.y * (chest - eye.y)), dst);
                Vector2[] swap = src; src = dst; dst = swap;
            }
            Vector3 f = rot * Vector3.forward;
            Vector2 ahead = new Vector2(f.x, f.z);
            if (n > 0 && ahead.sqrMagnitude > 1e-6f)
            {
                n = ClipHalf(src, n, ahead.normalized, reach, dst);
                src = dst;
            }
            int m = Mathf.Min(n, into.Length);
            for (int i = 0; i < m; i++) into[i] = src[i];
            return m;
        }

        /// <summary>Clips a convex polygon to the half-plane a · p &lt;= c (Sutherland-Hodgman); returns the new corner count.</summary>
        private static int ClipHalf(Vector2[] src, int n, Vector2 a, float c, Vector2[] dst)
        {
            if (a.sqrMagnitude < 1e-12f) return c >= 0f ? Copy(src, n, dst) : 0;
            int m = 0;
            for (int i = 0; i < n && m < dst.Length - 1; i++)
            {
                Vector2 p = src[i], q = src[(i + 1) % n];
                float dp = Vector2.Dot(a, p) - c, dq = Vector2.Dot(a, q) - c;
                if (dp <= 0f) dst[m++] = p;
                if ((dp <= 0f) != (dq <= 0f)) dst[m++] = p + (q - p) * (dp / (dp - dq));
            }
            return m;
        }

        private static int Copy(Vector2[] src, int n, Vector2[] dst)
        {
            for (int i = 0; i < n; i++) dst[i] = src[i];
            return n;
        }
    }

    /// <summary>How phones are held (GDD: one setting forces landscape on phones if portrait does not perform).</summary>
    public enum PhoneOrientation
    {
        /// <summary>Upright on phones, landscape on tablets and desktops (the GDD's first plan).</summary>
        Portrait,
        /// <summary>Sideways on every touch device: the browser is asked to lock landscape, and a phone held upright is asked to turn.</summary>
        Landscape
    }

    /// <summary>How much of the dressed city a device streams after the first download (session 16).</summary>
    public enum ArtTier
    {
        /// <summary>Everything: the city kit with the skyscraper pack and the art pack's effects.</summary>
        Full,
        /// <summary>The phones' kit: no skyscraper pack (Mini City blocks instead), no art pack effects (the game's own).</summary>
        Lite,
        /// <summary>Nothing: the box blockout and the game's own effects.</summary>
        None
    }

    /// <summary>One phase of the knockout-gas zone (GDD zone table).</summary>
    [Serializable]
    public sealed class ZonePhase
    {
        [Tooltip("Seconds the circle waits before it starts closing (phase 1: from the match start).")]
        public float wait;
        [Tooltip("Seconds it takes to close.")]
        public float close;
        [Tooltip("Radius once closed (m).")]
        public float radius;
        [Tooltip("Health lost per second outside the circle (armour does not help).")]
        public float damagePerSecond;
    }

    /// <summary>A bot difficulty level (GDD difficulty table).</summary>
    [Serializable]
    public sealed class BotSkillStats
    {
        public BotSkill skill;
        [Tooltip("Seconds from seeing a new target to the first shot.")]
        public float reaction = 0.5f;
        [Tooltip("Aim error (degrees, one standard deviation). 4.5 hits about 20% at 20 m, 1.4 about 60%.")]
        public float aimError = 2.5f;
        [Tooltip("Throws grenades at fighters behind cover.")]
        public bool throws = true;
        [Tooltip("Share of bots at this level in an offline match (weights, normalised).")]
        public float share = 1f;
    }

    /// <summary>
    /// Designer-facing tuning in one asset: Assets/CannonCity/Resources/CannonSettings.asset
    /// (menu Cannon City/Settings). Values are read when they are used, so edits in the Inspector apply in Play mode.
    /// A build or project without the asset falls back to these defaults. New tunables and design switches go here,
    /// not into constants or #if blocks, so they can be flipped in the Inspector and A/B tested.
    /// The simulation reads these on the authority, and a predicting client reads the same values, so a field that
    /// changes the rules must be the same on every machine in a room (M2 sends a hash with the welcome).
    /// </summary>
    [CreateAssetMenu(fileName = "CannonSettings", menuName = "Cannon City/Settings")]
    public class CannonSettings : ScriptableObject
    {
        public const string ResourcePath = "CannonSettings";

        [Header("Match")]
        [Tooltip("Fighters in a match, players and bots together (owner, 2026-11-27: 16 so it can grow; 2026-12-02: 24, the city felt empty). Map 1 has 24 cannons, so 24 at most.")]
        [Range(2, 24)] public int lobbySize = 24;
        [Tooltip("Bots use player-style names and count as players. On: their name tags say BOT (only if a portal requires it).")]
        public bool labelBots;
        [Tooltip("Simulation ticks per second on the authority (GDD: 30).")]
        [Range(10, 60)] public int simTickRate = 30;
        [Tooltip("Seconds on the cannon deck before the launch window (GDD: 15).")]
        public float lobbySeconds = 15f;
        [Tooltip("Offline: the most the deck lasts (seconds). It ends as soon as every player has climbed into a cannon; whoever is still on the deck then is put into a free one.")]
        public float offlineLobbySeconds = 25f;
        [Tooltip("The deck (owner, 2026-12-02): fighters walk to a cannon and climb in. A free cannon whose middle is this close (m) can be boarded with Use (E, or the ENTER button).")]
        public float boardRange = 2.6f;
        [Tooltip("Walking into a free cannon (pushing towards it this close to its middle, m) climbs in too, without Use. 0: Use only.")]
        public float boardByWalking = 1.9f;
        [Tooltip("Seconds everyone has to aim and fire their cannon; whoever is still aiming is fired at the end (GDD: 10).")]
        public float launchWindowSeconds = 10f;
        [Tooltip("Seconds between the last fighter standing and the end of the match (victory pose).")]
        public float endSeconds = 4f;
        [Tooltip("The winner's victory dance at the end (GDD: the victory pose), if they are on their feet: emote 1..3 (0: none). The camera closes in on them until the results card.")]
        [Range(0, 3)] public int victoryEmote = 3;
        [Tooltip("Emotes (GDD; session 14: B, or DANCE on touch, cycles three dances): one plays this long (s) unless the fighter moves, acts or is hit. 0: no emotes.")]
        public float emoteSeconds = 4.5f;
        [Tooltip("Brawl (timed, respawns, most knockouts wins) or the battle royale (one life, the gas, last one standing).")]
        public MatchMode matchMode = MatchMode.Brawl;
        [Tooltip("Brawl: length of the fight after the launch window (s).")]
        public float brawlSeconds = 240f;
        [Tooltip("Brawl: seconds a knocked-out fighter waits before going back into their cannon.")]
        public float respawnSeconds = 2.5f;
        [Tooltip("Brawl: seconds to aim the cannon on a respawn before it fires by itself.")]
        public float respawnAimSeconds = 4f;
        [Tooltip("Brawl: respawn flights take this share of a first flight's time.")]
        [Range(0.3f, 1f)] public float respawnFlightScale = 0.6f;
        [Tooltip("Brawl (owner, session 18): a knocked-out fighter comes back on the deck and walks into a free cannon of their choosing. Off: straight back into their own cannon.")]
        public bool respawnOnDeck = true;
        [Tooltip("Brawl, respawnOnDeck: still on the deck after this long (s), they are put into the nearest free cannon.")]
        public float respawnDeckSeconds = 12f;
        [Tooltip("Owner (session 18): every cannon fires its own way, a fan over the city from the pier, so choosing a cannon chooses where you can land. Off: any cannon aims anywhere.")]
        public bool cannonFixedDirections = true;
        [Tooltip("cannonFixedDirections: how far either side of its line a cannon can still aim (degrees).")]
        [Range(1f, 30f)] public float cannonLaneAngle = 7f;
        [Tooltip("cannonFixedDirections: the fan's outer lines point at this share of the map's half width either side.")]
        [Range(0.3f, 1f)] public float cannonFanWidth = 0.85f;
        [Tooltip("Brawl: the gun everyone respawns with (None: fists), with one magazine and two more in the pocket.")]
        public GunKind respawnGun = GunKind.Revolver;

        [Header("Cannon flight")]
        [Tooltip("Flight time to the nearest landing spot (s).")]
        public float flightMinSeconds = 5f;
        [Tooltip("Flight time to the far side of the city (s).")]
        public float flightMaxSeconds = 10f;
        [Tooltip("How far a fighter can steer off the aim point in flight (m).")]
        public float flightSteer = 15f;
        [Tooltip("Steering speed in flight (m/s).")]
        public float flightSteerSpeed = 7f;
        [Tooltip("Diving makes the rest of the flight this much faster.")]
        public float diveSpeedUp = 1.7f;
        [Tooltip("The parachute (owner, 2026-12-03: float and steer a little longer, more real): the arc ends this high (m) over the landing spot, the canopy opens and the fighter floats down from there.")]
        public float chuteHeight = 24f;
        [Tooltip("How fast the fighter sinks under the canopy (m/s; 24 m at 4 m/s is 6 s of floating), and when diving.")]
        public float chuteFallSpeed = 4f;
        public float chuteDiveSpeed = 10f;
        [Tooltip("Under the canopy the fighter can steer this far off the aim point in all (m), at this speed (m/s).")]
        public float chuteSteer = 30f;
        public float chuteSteerSpeed = 6f;
        [Tooltip("Seconds a fighter cannot be hurt after landing; ends early if they fire.")]
        public float landingProtection = 2.5f;
        [Tooltip("Cannon aim (owner, 2026-12-02): press and hold, drag to draw the flight, let go to fire. A press let go sooner than this (s) with less drag than cannonTapPixels does not fire.")]
        public float cannonMinHold = 0.3f;
        [Tooltip("A press that moved less than this (screen pixels at 1000 px high) and was shorter than cannonMinHold is a tap: it does not fire.")]
        public float cannonTapPixels = 14f;

        [Header("Fighters")]
        [Tooltip("Health (owner, 2026-12-02: 150, half again the GDD's 100, so fights last longer).")]
        public float maxHealth = 150f;
        public float maxArmour = 100f;
        public float walkSpeed = 3f;
        public float runSpeed = 5.5f;
        public float sprintSpeed = 7f;
        public float crouchSpeed = 2f;
        [Tooltip("Jump height (m).")]
        public float jumpHeight = 1.2f;
        [Tooltip("Cartoon gravity (m/s²).")]
        public float gravity = 24f;
        [Tooltip("Fighter body radius for movement and hits (m); a little wider than the body, as the fighters are drawn big.")]
        public float fighterRadius = 0.5f;
        [Tooltip("Drawn size of the fighters (owner, 2026-12-01: bigger than life, brawler style, so they read on screen). Their gun, name tag and umbrella scale with them.")]
        [Range(0.8f, 1.8f)] public float fighterScale = 1.3f;
        [Tooltip("The body every fighter is drawn with (owner, 2026-12-02: \"yes try kadeo\"): Kadeo, recoloured per fighter (the player in his own colours), or the fat guy. Also ?body=fat|kadeo on a web build. Falls back to the fat guy while the fighter kit has no Kadeo.")]
        public FighterBody fighterBody = FighterBody.Kadeo;
        [Tooltip("Ledges up to this height are walked up without a jump (m).")]
        public float stepHeight = 0.45f;
        [Tooltip("Fist damage (no damage on the cannon deck).")]
        public float punchDamage = 15f;
        public float punchRange = 1.5f;
        public float punchesPerSecond = 2f;
        [Tooltip("Horizontal control in the air (m/s² towards the stick).")]
        public float airControl = 14f;

        [Header("Parkour (Invector-style wall run, ledge hang and climb)")]
        [Tooltip("Master switch for wall runs, wall climbs and ledge hangs.")]
        public bool parkour = true;
        [Tooltip("Bots use parkour too (off: they keep to the streets their paths know).")]
        public bool botsParkour;
        [Tooltip("Jumping alongside a wall while running runs along it for up to this long (s).")]
        public float wallRunSeconds = 0.85f;
        [Tooltip("Speed along the wall during a wall run (m/s).")]
        public float wallRunSpeed = 7.5f;
        [Tooltip("Gravity during a wall run, as a share of normal gravity (the run sags slowly).")]
        [Range(0f, 1f)] public float wallRunGravity = 0.22f;
        [Tooltip("Speed needed along the wall to start a wall run (m/s).")]
        public float wallRunMinSpeed = 4f;
        [Tooltip("Jumping into a wall runs up it this fast (m/s)...")]
        public float wallClimbSpeed = 6f;
        [Tooltip("...for this long (s), then hangs if a ledge is in reach or falls off.")]
        public float wallClimbSeconds = 0.38f;
        [Tooltip("A wall jump off a wall run or a hang: away from the wall (m/s) and up (m/s).")]
        public Vector2 wallJump = new Vector2(6f, 7.5f);
        [Tooltip("A ledge can be grabbed when its top is this far above the feet (m), min and max.")]
        public Vector2 hangReach = new Vector2(1.1f, 2.5f);
        [Tooltip("Pulling up from a hang onto the ledge takes this long (s).")]
        public float climbSeconds = 0.6f;
        [Tooltip("Moving sideways along a ledge while hanging (m/s).")]
        public float shimmySpeed = 1.8f;
        [Tooltip("Roof ladders (GDD): how many low flat-roofed buildings get one, on a wall facing the street (0: none). The map's layout, so a change needs every player on the same build.")]
        public int roofLadders = 40;
        [Tooltip("Roof ladders: only on buildings this tall (m), min and max.")]
        public Vector2 ladderHeights = new Vector2(4f, 15f);
        [Tooltip("Climbing a ladder (m/s). Invector's climb clip rises about 0.55 m/s, so it plays sped up to match.")]
        public float ladderSpeed = 2f;
        [Tooltip("A fighter this close (m, flat) to a ladder's foot and pushing into its wall climbs on.")]
        public float ladderReach = 0.9f;
        [Tooltip("Getting onto a ladder from its roof (session 14): walking over the edge where its top is (or Use there) turns the fighter to the wall and steps them back down onto the rungs in this long (s). 0: they walk off the edge instead.")]
        public float ladderMountSeconds = 0.7f;

        [Header("Map 1 layout (session 15: shooter level design; the map's layout, so a change needs every player on the same build)")]
        [Tooltip("Session 15's layout pass (owner, session 4: shooter level design for inspiration, nothing copied): three lanes through every block each way, cover every 8-10 m, monuments on the junctions and trucks in the lanes against long sightlines, a landmark per named place, crate stacks and sheds to climb. Off: the city of sessions 3-14.")]
        public bool shooterLayout = true;
        [Tooltip("Kerb cover along the streets comes every this many metres, min and max (the sides take turns).")]
        public Vector2 coverSpacing = new Vector2(8f, 10f);

        [Header("Guns (M3: eleven of the GDD's twelve)")]
        public GunStats[] guns =
        {
            new GunStats { kind = GunKind.Revolver, title = "REVOLVER", ammo = AmmoKind.Light, damage = 34f, shotsPerSecond = 2f, magazine = 6, range = 30f, spread = 1f, moveSpread = 2.5f, reloadSeconds = 1.8f, rarity = 0, autoAimRange = 24f, bulletSpeed = 70f, knockback = 3.2f },
            new GunStats { kind = GunKind.Uzi, title = "UZI", ammo = AmmoKind.Light, damage = 12f, shotsPerSecond = 12f, magazine = 30, range = 18f, spread = 4f, moveSpread = 3f, reloadSeconds = 1.6f, rarity = 0, autoAimRange = 18f, bulletSpeed = 60f, knockback = 0.9f },
            new GunStats { kind = GunKind.Shotgun, title = "SHOTGUN", ammo = AmmoKind.Shells, damage = 11f, pellets = 8, shotsPerSecond = 1.1f, magazine = 6, range = 12f, spread = 7f, moveSpread = 2f, reloadSeconds = 2.2f, headMultiplier = 1.5f, rarity = 0, autoAimRange = 12f, bulletSpeed = 50f, knockback = 1.4f },
            new GunStats { kind = GunKind.AK47, title = "AK-47", ammo = AmmoKind.Heavy, damage = 24f, shotsPerSecond = 8f, magazine = 30, range = 40f, spread = 1.8f, moveSpread = 3.5f, reloadSeconds = 2f, rarity = 1, autoAimRange = 30f, bulletSpeed = 85f, knockback = 1.6f },
            // M3 (session 18): the art pack's other seven guns
            new GunStats { kind = GunKind.Tech9, title = "TEC-9", ammo = AmmoKind.Light, damage = 10f, shotsPerSecond = 12f, magazine = 20, range = 16f, spread = 4.5f, moveSpread = 3f, reloadSeconds = 1.4f, rarity = 0, autoAimRange = 16f, bulletSpeed = 58f, knockback = 0.8f },
            new GunStats { kind = GunKind.DesertEagle, title = "DESERT EAGLE", ammo = AmmoKind.Heavy, damage = 46f, shotsPerSecond = 1.6f, magazine = 7, range = 26f, spread = 1.2f, moveSpread = 3f, reloadSeconds = 2f, rarity = 1, autoAimRange = 24f, bulletSpeed = 80f, knockback = 3.8f },
            new GunStats { kind = GunKind.DoubleBarrel, title = "DOUBLE BARREL", ammo = AmmoKind.Shells, damage = 18f, pellets = 10, shotsPerSecond = 0.8f, magazine = 2, range = 10f, spread = 8f, moveSpread = 2f, reloadSeconds = 2.8f, headMultiplier = 1.5f, rarity = 1, autoAimRange = 10f, bulletSpeed = 50f, knockback = 1.2f },
            new GunStats { kind = GunKind.M16, title = "M16", ammo = AmmoKind.Heavy, damage = 20f, shotsPerSecond = 9f, magazine = 30, range = 38f, spread = 1.4f, moveSpread = 3.2f, reloadSeconds = 1.9f, rarity = 1, autoAimRange = 30f, bulletSpeed = 90f, knockback = 1.4f },
            new GunStats { kind = GunKind.Dragunov, title = "DRAGUNOV", ammo = AmmoKind.Heavy, damage = 62f, shotsPerSecond = 0.9f, magazine = 10, range = 55f, spread = 0.4f, moveSpread = 5f, reloadSeconds = 2.4f, headMultiplier = 2.5f, rarity = 2, autoAimRange = 38f, bulletSpeed = 110f, knockback = 3f },
            new GunStats { kind = GunKind.Minigun, title = "MINIGUN", ammo = AmmoKind.Heavy, damage = 14f, shotsPerSecond = 16f, magazine = 100, range = 35f, spread = 3.5f, moveSpread = 4f, reloadSeconds = 3.5f, rarity = 2, autoAimRange = 28f, bulletSpeed = 80f, knockback = 1f },
            new GunStats { kind = GunKind.M79, title = "M79", ammo = AmmoKind.Explosive, damage = 70f, shotsPerSecond = 0.7f, magazine = 1, range = 30f, spread = 1f, moveSpread = 2.5f, reloadSeconds = 2.6f, headMultiplier = 1f, rarity = 2, autoAimRange = 26f, bulletSpeed = 40f, knockback = 0f, explosive = true, explodeRadius = 3.5f },
            // Session 19: the twelfth, modelled in Blender (owner, session 1: bazookas are core): a slow rocket with a big blast
            new GunStats { kind = GunKind.Bazooka, title = "BAZOOKA", ammo = AmmoKind.Explosive, damage = 105f, shotsPerSecond = 0.45f, magazine = 1, range = 42f, spread = 0.6f, moveSpread = 3f, reloadSeconds = 3f, headMultiplier = 1f, rarity = 3, autoAimRange = 32f, bulletSpeed = 30f, knockback = 0f, explosive = true, explodeRadius = 4.5f },
        };
        [Tooltip("Spread multiplier while crouched or aiming down sights.")]
        [Range(0.2f, 1f)] public float steadySpread = 0.55f;
        [Tooltip("Lag compensation: the authority rewinds targets to what the shooter saw, up to this many ms (GDD: 200). Hitscan guns only.")]
        public float lagCompensationMs = 200f;
        [Tooltip("Knockback from the hits of one tick past this (m/s) sends the target flying, Smash style; less is a shove.")]
        public float flingKnockback = 4f;
        [Tooltip("A shot flies this many times its gun's range before it drops (it does half damage at twice the range). Short, so stray bullets rarely come in from far off screen.")]
        [Range(1f, 2.5f)] public float bulletReach = 1.6f;

        [Header("Throwables and items")]
        public ThrowableStats[] throwables =
        {
            new ThrowableStats { kind = ThrowableKind.Grenade, title = "FRAG GRENADE", fuseSeconds = 3f, radius = 4f, damage = 100f, maxCarry = 6, rarity = 1 },
            new ThrowableStats { kind = ThrowableKind.Smoke, title = "SMOKE", fuseSeconds = 1.5f, radius = 5f, damage = 0f, smoke = true, smokeSeconds = 10f, maxCarry = 4, rarity = 1 },
            new ThrowableStats { kind = ThrowableKind.Sticky, title = "STICKY BOMB", fuseSeconds = 1.2f, radius = 2.5f, damage = 130f, sticky = true, maxCarry = 4, rarity = 2 },
            // Session 19: three more, as claude picked them for a cartoon brawl (no blood)
            new ThrowableStats { kind = ThrowableKind.Impulse, title = "BOUNCE BOMB", fuseSeconds = 1.6f, radius = 5f, damage = 0f, fling = 1.8f, maxCarry = 4, rarity = 2 },
            new ThrowableStats { kind = ThrowableKind.FireBomb, title = "FIRE BOMB", fuseSeconds = 4f, radius = 3.5f, damage = 0f, impact = true, fire = true, fireSeconds = 6f, fireDamage = 16f, maxCarry = 4, rarity = 1 },
            new ThrowableStats { kind = ThrowableKind.Flash, title = "FLASH", fuseSeconds = 1.6f, radius = 10f, damage = 0f, flash = true, flashSeconds = 3.5f, maxCarry = 4, rarity = 1 },
        };
        [Tooltip("A sticky bomb thrown into a fighter sticks to them (session 19); off: only to walls and the ground.")]
        public bool stickToFighters = true;
        [Tooltip("Furthest throw (m).")]
        public float throwRange = 22f;
        [Tooltip("Blasts that do not knock you out fling you this fast at the centre (m/s).")]
        public float blastFling = 11f;
        [Tooltip("After a blast's fling, down on the ground and getting up (Invector's get-up, from the back or the front by how they landed) for this long (s): no control until then.")]
        public float blastGetUpSeconds = 0.8f;
        [Tooltip("Health a bandage gives back, up to bandageCap (scaled with the 150 health).")]
        public float bandageHeal = 22f;
        public float bandageCap = 112f;
        public float bandageSeconds = 2f;
        public float medkitSeconds = 5f;
        public float lightVest = 25f;
        public float mediumVest = 50f;

        [Header("Skateboard (session 19, owner: \"a skateboard or cycle type vehicle that user can equip or dequip using a button and for traveling\")")]
        [Tooltip("Every fighter carries a skateboard: the board button (Q, BOARD on touch) gets on and off it on the street and the deck. Off: no boards.")]
        public bool board = true;
        [Tooltip("Top speed on the board (m/s; running is 5.5, sprinting 7).")]
        public float boardSpeed = 10f;
        [Tooltip("Pushing off: speed gained a second towards the top speed (m/s²), so getting on is a short run-up, not a jump to full speed.")]
        public float boardAccel = 7f;
        [Tooltip("Rolling on with the stick let go loses this much speed a second (m/s²).")]
        public float boardGlide = 3f;
        [Tooltip("Pulling the stick back brakes this hard (m/s²).")]
        public float boardBrake = 14f;
        [Tooltip("How fast the board carves round to the stick (degrees a second): lower is a wider turn.")]
        public float boardTurnRate = 230f;
        [Tooltip("Running into a wall faster than this (m/s, the speed into it) throws the rider off, cartoon style.")]
        public float boardCrashSpeed = 7.5f;
        [Tooltip("A hit of at least this much damage knocks the rider off the board (0: hits never do; blasts and flings always do).")]
        public float boardFallDamage = 30f;
        [Tooltip("Bots ride their boards to goals further than this (m) when nobody is in sight, and get off within boardBotOff of it.")]
        public float boardBotRide = 45f;
        public float boardBotOff = 12f;

        [Header("Breakable cars (session 19, owner: \"instead of making cars driveables, lets just make them destroyable\")")]
        [Tooltip("Parked cars and trucks take damage from bullets and blasts, catch fire and blow up. Off: they are plain cover.")]
        public bool carsBreak = true;
        [Tooltip("A car's health; trucks (the long lane blockers) have truckHealthScale times as much.")]
        public float carHealth = 260f;
        public float truckHealthScale = 1.7f;
        [Tooltip("Under this share of its health a car smokes (a warning), under carBurnShare it burns...")]
        [Range(0f, 1f)] public float carSmokeShare = 0.6f;
        [Range(0f, 1f)] public float carBurnShare = 0.3f;
        [Tooltip("...and blows up by itself this long after it caught fire (s), if nobody finishes it first.")]
        public float carBurnSeconds = 5f;
        [Tooltip("A car at 0 health blows up after a moment between these (s), so a blast next to a row of cars sets them off one after another.")]
        public Vector2 carChainDelay = new Vector2(0.15f, 0.4f);
        [Tooltip("The car's blast: radius (m) and damage at the middle (a frag is 4 m, 100). The last fighter to damage the car is credited.")]
        public float carBlastRadius = 5.5f;
        public float carBlastDamage = 95f;
        [Tooltip("Blasts (frags, stickies, M79 rounds, other cars) hurt cars this many times what they do to a fighter, so a row of cars goes up one after another.")]
        public float blastsOnCars = 2.5f;
        [Tooltip("Session 19: wooden crates and road barriers can be shot to bits (and blown up), and are gone, cover and all. Off: they are plain cover.")]
        public bool propsBreak = true;
        public float crateHealth = 70f, barrierHealth = 110f;
        [Tooltip("A wreck stays where the car was as cover (it keeps its collision); this much lower when drawn (m).")]
        public float wreckSink = 0.25f;

        [Header("Loot")]
        [Tooltip("Items a ground spot rolls: chance of none, one, two (named places add one more roll).")]
        public Vector3 spotItemOdds = new Vector3(0.35f, 0.45f, 0.20f);
        [Tooltip("Pickups within this distance can be picked up (m).")]
        public float pickupRange = 1.6f;
        [Tooltip("Drawn size of the items lying on the ground, against life size (owner, 2026-12-01: guns on the ground were too small to see). Guns lie on their side so the high camera sees their whole profile.")]
        [Range(1f, 3f)] public float pickupScale = 1.8f;

        [Header("Zone (GDD: five phases from 1:30 to about 7:00)")]
        [Tooltip("Radius of the first circle, shown at zoneShownAt (m).")]
        public float zoneStartRadius = 260f;
        [Tooltip("Seconds after the match start when the first circle shows.")]
        public float zoneShownAt = 35f;
        public ZonePhase[] zonePhases =
        {
            new ZonePhase { wait = 90f, close = 40f, radius = 160f, damagePerSecond = 2f },
            new ZonePhase { wait = 45f, close = 35f, radius = 100f, damagePerSecond = 4f },
            new ZonePhase { wait = 40f, close = 30f, radius = 60f, damagePerSecond = 6f },
            new ZonePhase { wait = 35f, close = 25f, radius = 30f, damagePerSecond = 8f },
            new ZonePhase { wait = 30f, close = 20f, radius = 0f, damagePerSecond = 12f },
        };

        [Header("Bots")]
        public BotSkillStats[] botSkills =
        {
            new BotSkillStats { skill = BotSkill.Rookie, reaction = 0.7f, aimError = 4.5f, throws = false, share = 4f },
            new BotSkillStats { skill = BotSkill.Regular, reaction = 0.5f, aimError = 2.5f, throws = true, share = 6f },
            new BotSkillStats { skill = BotSkill.Veteran, reaction = 0.35f, aimError = 1.7f, throws = true, share = 3f },
            new BotSkillStats { skill = BotSkill.Elite, reaction = 0.25f, aimError = 1.4f, throws = true, share = 1f },
        };
        [Tooltip("How far a bot notices a fighter in its line of sight and walks over (m); it shoots only once both are on each other's screen (fair sight).")]
        public float botSightRange = 36f;
        [Tooltip("Bots dance too (session 14): the chance after a knockout of their own, with nobody else in sight, of a dance on the spot (on the deck a few dance while they wait). 0: never.")]
        [Range(0f, 1f)] public float botEmoteChance = 0.3f;
        [Tooltip("Fair sight (owner, 2026-12-01): a bot shoots, throws at or locks on to a fighter only when each is on the other's screen, so nobody is shot by someone they cannot see. Every fighter, player or bot, has the same screen (owner, 2026-12-02): the standard view, see viewAspect.")]
        public bool fairSight = true;
        [Tooltip("Fair sight past the buildings (owner, 2026-12-02: enemies we could not see behind buildings still shot us): a bot shoots or throws at a player only when the player's camera (the standard view's) sees it, large buildings cut away as the cutaway draws them.")]
        public bool fairSightBuildings = true;
        [Tooltip("The standard view (owner, 2026-12-02: every player and bot sees the same): the on-foot camera at rest on a landscape screen this many times wider than high. Fair sight uses it for everyone; the camera fits it whole on any screen (a narrower one gets a wider lens, a wider one shows a little more at the sides).")]
        public float viewAspect = 16f / 9f;
        [Tooltip("Share of the screen at each edge that does not count as on screen, so a fighter is wholly in view before they can shoot.")]
        [Range(0f, 0.2f)] public float viewMargin = 0.07f;
        [Tooltip("Bots hear shots this far away and come to look (m).")]
        public float botHearing = 80f;
        [Tooltip("Bots ease in (owner, 2026-12-02: being knocked out right after landing does not feel good). For this long after the launch (s) bots aim worse and react slower at players, and go for other bots first, easing to full strength.")]
        public float botWarmupSeconds = 75f;
        [Tooltip("At the launch, a bot's aim error at a player is this many times its skill's, easing to 1 over botWarmupSeconds.")]
        [Min(1f)] public float botWarmupAimError = 2.4f;
        [Tooltip("At the launch, a bot takes this much longer (s) to fire at a player it has just seen, easing to 0 over botWarmupSeconds.")]
        public float botWarmupReaction = 0.8f;
        [Tooltip("At the launch, a player counts as this many times further away when a bot picks whom to fight, easing to 1 over botWarmupSeconds.")]
        [Min(1f)] public float botWarmupPlayerDistance = 2f;
        [Tooltip("A player who has just landed (or come back from a knockout) is left alone by bots for this long (s).")]
        public float botLandingGrace = 5f;
        [Tooltip("Damage bots deal to players, as a share of the gun's (owner, 2026-12-02: less, rising a little over the match; session 11: still too strong, was 0.4 to 0.75): x at the launch, y after botDamageRampSeconds.")]
        public Vector2 botDamageToPlayers = new Vector2(0.3f, 0.55f);
        [Tooltip("A bot's aim error at a player is this many times its skill's for the whole match (on top of the ease-in), so players are missed more than bots are (owner, 2026-12-02: enemies still too strong).")]
        [Min(1f)] public float botAimAtPlayers = 1.4f;
        [Tooltip("At most this many bots fire at one player at a time: those already firing keep their turn, then the nearest; the others keep their distance until a turn frees up. 0: no limit.")]
        [Range(0, 6)] public int botShootersPerPlayer = 2;
        [Tooltip("Seconds from the launch over which bot damage to players rises from botDamageToPlayers.x to .y.")]
        public float botDamageRampSeconds = 250f;
        [Tooltip("A player's first matches on this device get mostly Rookie bots (GDD: an early win is likely).")]
        [Min(0)] public int easyMatches = 5;
        [Tooltip("Bots come to the players (owner, 2026-12-02: the city felt empty). From this many seconds after the launch the bots nearest each player walk over and pick a fight (the GDD's bots never went after a player first).")]
        public float botSeekAfter = 30f;
        [Tooltip("Bots sent to each player at once: the nearest ones that are armed, fit and not already in a fight, within botSeekRange. 0: never.")]
        [Range(0, 6)] public int botSeekers = 2;
        [Tooltip("How far from a player (m) a bot may be to be sent to them.")]
        public float botSeekRange = 90f;

        [Header("Coins (session 11: the first meta, for a rewarded ad to test on Poki)")]
        [Tooltip("Coins for playing a match to its end (or until knocked out in the battle royale).")]
        [Min(0)] public int coinsPerMatch = 10;
        [Tooltip("Coins for each knockout scored.")]
        [Min(0)] public int coinsPerKnockout = 10;
        [Tooltip("Extra coins for finishing first, and for finishing in the top five.")]
        [Min(0)] public int coinsWin = 50;
        [Min(0)] public int coinsTopFive = 20;
        [Tooltip("The end card offers a rewarded video that pays the match's coins again (DOUBLE COINS).")]
        public bool rewardedDoubleCoins = true;

        [Header("Progression (M4: levels, daily missions, the locker)")]
        [Tooltip("XP a match pays: for playing it, per knockout, for the win or a top-five place, per point of damage.")]
        [Min(0)] public int xpPerMatch = 60;
        [Min(0)] public int xpPerKnockout = 25;
        [Min(0)] public int xpWin = 150;
        [Min(0)] public int xpTopFive = 60;
        [Min(0f)] public float xpPerDamage = 0.15f;
        [Tooltip("XP from level 1 to 2; each level after needs levelXpGrowth times the one before.")]
        [Min(1)] public int levelXp = 400;
        [Range(1f, 1.5f)] public float levelXpGrowth = 1.12f;
        [Range(2, 200)] public int maxLevel = 100;
        [Tooltip("Coins on every level up (times the new level's tenth, at least once).")]
        [Min(0)] public int coinsPerLevel = 40;
        [Tooltip("Daily missions: how many from the pool each day (the same three all day, a new set at midnight UTC).")]
        [Range(1, 5)] public int dailyMissions = 3;
        public MissionStats[] missions =
        {
            new MissionStats { kind = MissionKind.Knockouts, title = "Knock out {0} fighters", target = 12, coins = 80, xp = 200 },
            new MissionStats { kind = MissionKind.Wins, title = "Win {0} match", target = 1, coins = 120, xp = 300 },
            new MissionStats { kind = MissionKind.TopFive, title = "Finish in the top five {0} times", target = 3, coins = 80, xp = 200 },
            new MissionStats { kind = MissionKind.Matches, title = "Play {0} matches", target = 3, coins = 50, xp = 150 },
            new MissionStats { kind = MissionKind.Damage, title = "Deal {0} damage", target = 1500, coins = 70, xp = 200 },
            new MissionStats { kind = MissionKind.Pickups, title = "Pick up {0} items", target = 40, coins = 50, xp = 150 },
            new MissionStats { kind = MissionKind.ExplosiveKnockouts, title = "Knock out {0} fighters with blasts", target = 3, coins = 90, xp = 250 },
            new MissionStats { kind = MissionKind.HeadShotKnockouts, title = "Finish {0} fighters with head shots", target = 3, coins = 90, xp = 250 },
            new MissionStats { kind = MissionKind.CarsWrecked, title = "Blow up {0} cars", target = 3, coins = 70, xp = 200 },
            new MissionStats { kind = MissionKind.BoardMetres, title = "Skate {0} metres", target = 600, coins = 50, xp = 150 },
        };
        [Tooltip("The locker's outfits. The first is Kadeo's own colours, always owned.")]
        public OutfitStats[] outfits =
        {
            new OutfitStats { title = "KADEO", price = 0 },
            new OutfitStats { title = "TOMATO", top = new Color(0.92f, 0.22f, 0.2f), pants = new Color(0.16f, 0.17f, 0.22f), price = 150, level = 1 },
            new OutfitStats { title = "MINT", top = new Color(0.42f, 0.88f, 0.7f), pants = new Color(0.95f, 0.95f, 0.92f), hair = new Color(0.86f, 0.68f, 0.3f), price = 200, level = 2 },
            new OutfitStats { title = "NAVY", top = new Color(0.16f, 0.25f, 0.5f), pants = new Color(0.78f, 0.7f, 0.52f), price = 250, level = 3 },
            new OutfitStats { title = "SUNSHINE", top = new Color(1f, 0.82f, 0.18f), pants = new Color(0.25f, 0.42f, 0.78f), hair = new Color(0.6f, 0.25f, 0.15f), price = 350, level = 5 },
            new OutfitStats { title = "GRAPE", top = new Color(0.55f, 0.3f, 0.82f), pants = new Color(0.2f, 0.16f, 0.26f), hair = new Color(0.95f, 0.95f, 0.98f), price = 450, level = 7 },
            new OutfitStats { title = "CAMO", top = new Color(0.4f, 0.5f, 0.28f), pants = new Color(0.36f, 0.3f, 0.2f), skin = new Color(0.86f, 0.64f, 0.45f), price = 600, level = 10 },
            new OutfitStats { title = "MIDNIGHT", top = new Color(0.1f, 0.1f, 0.14f), pants = new Color(0.1f, 0.1f, 0.14f), hair = new Color(0.9f, 0.2f, 0.3f), price = 800, level = 14 },
            new OutfitStats { title = "GOLDEN", top = new Color(1f, 0.78f, 0.24f), pants = new Color(1f, 0.78f, 0.24f), hair = new Color(0.98f, 0.92f, 0.6f), price = 1500, level = 20 },
        };

        [Header("First-match tutorial (owner, 2026-12-03: \"a tutorial FTUE, for the first level\")")]
        [Tooltip("The first match on a device is a training: on foot in a quiet street, a gun in front, a second gun further on, one practice enemy that never shoots. ?tutorial=1 on a web build forces it (once per page load), ?tutorial=0 skips it.")]
        public bool tutorial = true;
        [Tooltip("Training: the gun lying in front of the player, and the second gun further on for the weapon-switch step.")]
        public GunKind tutorialFirstGun = GunKind.Revolver;
        public GunKind tutorialSecondGun = GunKind.AK47;
        [Tooltip("Training: how far ahead of the player (m) the first gun, the second gun and the practice enemy stand.")]
        public float tutorialFirstGunDistance = 4f;
        public float tutorialSecondGunDistance = 8f;
        public float tutorialEnemyDistance = 14f;
        [Tooltip("Training: how far (m) the practice enemy strafes either side of where it stands, and how fast (share of walking pace).")]
        public float tutorialEnemyStrafe = 2f;
        [Range(0f, 1f)] public float tutorialEnemyPace = 0.5f;
        [Tooltip("Training: the practice enemy's name tag.")]
        public string tutorialEnemyName = "PRACTICE DUMMY";
        [Tooltip("PLAY FOR REAL on the training's end card asks the portal for a commercial break before the first real match (owner, 2026-12-03). Off: straight into the match.")]
        public bool tutorialBreak = true;

        [Header("Touch lock (session 12)")]
        [Tooltip("Touch: when aim help or auto-aim locks an enemy, a LOCKED label over them, a pulse of the ring as the lock is gained, and an aim line to them while the right stick is held.")]
        public bool touchLockMarks = true;
        [Tooltip("Touch lock: seconds the ring's pulse lasts when a lock is gained.")]
        public float touchLockPulseSeconds = 0.45f;

        [Header("Multiplayer")]
        [Tooltip("Backend to use. A backend whose adapter is not compiled into this build falls back to Local.")]
        public NetBackendKind netBackend = NetBackendKind.Local;
        [Tooltip("Snapshots per second from the authority (GDD: 15 to 20).")]
        [Range(5, 30)] public int snapshotRate = 15;
        [Tooltip("Other fighters are drawn this far in the past and interpolated (ms, GDD: 100).")]
        public float interpolationMs = 100f;
        [Tooltip("Own shots ahead of the authority (session 14): the flash, the bullets, the kick and the sound play when the trigger is pulled, not a round trip later; the authority's events for them are skipped. Matters with lag (online, or ?lag= offline).")]
        public bool predictOwnShots = true;

        [Header("Local backend test conditions (also ?lag=, ?jitter=, ?loss= on a web build)")]
        [Tooltip("Round trip added to every message on the Local backend (ms), to test prediction offline. 0 for real play.")]
        [Min(0f)] public float simLatencyMs;
        [Tooltip("Random extra delay per message, either way (ms).")]
        [Min(0f)] public float simJitterMs;
        [Tooltip("Share of unreliable messages dropped (percent); reliable ones arrive late instead.")]
        [Range(0f, 50f)] public float simLossPercent;

        [Header("Screen")]
        [Tooltip("Phones and tablets (owner, 2026-12-02: landscape for now): Landscape asks the browser to lock it and covers the game with TURN YOUR PHONE while the device is held upright; Portrait plays upright on phones (the GDD's first plan).")]
        public PhoneOrientation phoneOrientation = PhoneOrientation.Landscape;

        [Header("Camera (GDD: high three-quarter view, fixed heading)")]
        [Tooltip("The on-foot camera (owner, 2026-12-02: isometric for now). With cameraSwitch on, V (or the CAM button on touch) cycles the modes in a match and the choice is kept. Also ?cam=close|brawl|top|iso|third on a web build; CannonBatchBuild.BuildPokiThirdPerson makes a Poki build with ThirdPerson here.")]
        public ViewMode view = ViewMode.Isometric;
        [Tooltip("Players may switch the on-foot camera (V, the CAM button) and the choice is kept. Off (owner, 2026-12-02): only the view above, the switch hidden.")]
        public bool cameraSwitch;
        [Tooltip("The on-foot cameras (owner, 2026-12-01: modes to try out). Close is the first playtests' camera.")]
        public CameraRig[] cameraRigs =
        {
            new CameraRig { mode = ViewMode.Close, title = "CLOSE", pitch = 47f, distance = 11f, fov = 45f, portraitDistance = 13.5f, portraitFov = 56f, lead = 1.6f, screenHeight = 0.5f },
            new CameraRig { mode = ViewMode.Brawl, title = "BRAWL", pitch = 55f, distance = 18f, fov = 42f, portraitDistance = 24f, portraitFov = 60f, lead = 1.2f, screenHeight = 0.56f },
            new CameraRig { mode = ViewMode.TopDown, title = "TOP DOWN", pitch = 70f, distance = 26f, fov = 40f, portraitDistance = 34f, portraitFov = 58f, lead = 1f, screenHeight = 0.52f },
            new CameraRig { mode = ViewMode.Isometric, title = "ISOMETRIC", pitch = 35f, yaw = 45f, distance = 40f, fov = 22f, portraitDistance = 52f, portraitFov = 30f, lead = 1.5f, screenHeight = 0.55f },
            new CameraRig { mode = ViewMode.ThirdPerson, title = "THIRD PERSON", pitch = 12f, yaw = 0f, distance = 5.5f, fov = 58f, portraitDistance = 6.5f, portraitFov = 72f, lead = 0f, screenHeight = 0.5f,
                followsAim = true, pivotHeight = 2.3f, shoulder = 0.7f, viewReach = 38f },
        };
        [Tooltip("The close camera's numbers, also used by the menu, the overhead cannon view and the high flight view.")]
        [Range(30f, 80f)] public float cameraPitch = 47f;
        [Tooltip("Distance from the fighter in landscape (m).")]
        public float cameraDistance = 11f;
        [Tooltip("Vertical field of view in landscape.")]
        public float cameraFov = 45f;
        [Tooltip("Portrait phones: distance and vertical field of view, so the narrow screen still shows the street.")]
        public float portraitDistance = 13.5f;
        public float portraitFov = 56f;
        [Tooltip("Lively camera: seconds the view lags behind the fighter (a spring), so moves read as motion.")]
        public float cameraLag = 0.12f;
        [Tooltip("Lively camera: running pulls the view back this much (share of the distance) and widens the view a little.")]
        public float cameraRunPullBack = 0.1f;
        [Tooltip("Lively camera: how hard shots, hits, knockouts and blasts shake and punch the view (0 off).")]
        [Range(0f, 2f)] public float cameraShake = 1f;
        [Tooltip("The view leads this far towards where the fighter aims or moves (m). Keep it small: the close camera shows about 5 m either side of the fighter.")]
        public float cameraLead = 1.6f;
        [Tooltip("Aiming down sights leans the view forward along the aim (m) and pulls the camera back by scopePullBack.")]
        public float scopeLean = 3f;
        public float scopePullBack = 1.25f;
        [Tooltip("Radius of the see-through hole cut in buildings in front of the fighter (m).")]
        public float seeThroughRadius = 3.2f;
        [Tooltip("Cutaway (owner, 2026-12-02: no large buildings between the camera and the player, small ones are fine; not squashed, see-through): on foot, a large building in the way of the camera's view of the fighter or the street round them fades to a ghost (cutawayOpacity). Fair sight sees through it the same way.")]
        public bool cutaway = true;
        [Tooltip("Buildings at least this tall (m) are large and fade; lower ones stay whole (Map 1's houses are under 12 m).")]
        public float cutawayMinHeight = 12f;
        [Tooltip("The camera must see the fighter's chest and the street this far round them (m, at chest height); a large building in the way of any of it fades.")]
        public float cutawayRadius = 9f;
        [Tooltip("How much of a faded building is still drawn (owner: 80% transparent; 0 invisible): a dithered screen, so it works on the opaque city.")]
        [Range(0f, 1f)] public float cutawayOpacity = 0.2f;
        [Tooltip("Seconds a building takes to fade out, or to come back.")]
        public float cutawayFadeSeconds = 0.25f;
        [Tooltip("The fade reaches this far (m) past a building's walls, so what hangs on them (fire escapes, awnings) goes with it.")]
        public float cutawayMargin = 1.5f;
        [Tooltip("Cannon aim: high behind the shot framing the whole flight (owner, 2026-12-02), low behind the barrel, or high over the landing ring (M1's first version).")]
        public CannonCameraMode cannonCamera = CannonCameraMode.Framed;
        [Tooltip("Framed cannon view: pitch (degrees) and vertical field of view (landscape, portrait).")]
        public Vector3 cannonFraming = new Vector3(50f, 50f, 62f);
        [Tooltip("Framed cannon view: the camera stands this far round to the side of the shot (degrees), so the arc shows as a curve over its shadow on the ground.")]
        public float cannonFramingSide = 32f;
        [Tooltip("Behind the cannon: distance behind the breech and height above it (m).")]
        public Vector2 cannonCameraOffset = new Vector2(9f, 5.5f);
        [Tooltip("Flight: a chase camera close behind the fighter (new) or the high view pulled back (M1's first version).")]
        public FlightCameraMode flightCamera = FlightCameraMode.Chase;
        [Tooltip("Chase camera: distance behind the fighter and height above them (m).")]
        public Vector2 flightCameraOffset = new Vector2(8f, 3.2f);
        [Tooltip("Chase camera field of view.")]
        public float flightFov = 62f;
        [Tooltip("Seconds the camera takes to swing from the chase view down to the follow view after touchdown.")]
        public float landingCameraSeconds = 0.9f;

        [Tooltip("Knocked out (GDD): the camera closes in on whoever got you this long (s), outlined, with who, with what and their health left on screen; then it watches them (spectating) until the respawn. 0: no kill cam.")]
        public float killCamSeconds = 2f;
        [Tooltip("The kill cam's camera distance as a share of the on-foot camera's.")]
        [Range(0.4f, 1f)] public float killCamZoom = 0.7f;
        [Tooltip("Slow motion (GDD: the kill cam and the slow-motion finish; session 14): the drawn world (everyone else, their shots, the ragdolls) runs at this share of real time, then catches up with the live view. 1: none. The rules never slow down.")]
        [Range(0.1f, 1f)] public float killCamSlow = 0.3f;
        [Tooltip("How long the kill cam's slow motion lasts (s, real time; the last third of a second eases back).")]
        public float killCamSlowSeconds = 1.2f;
        [Tooltip("Battle royale: the last knockout (the win) in slow motion for this long (s); 0: none.")]
        public float finishSlowSeconds = 1.6f;

        [Header("Controls")]
        [Tooltip("On foot: face where you run (Invector free movement, owner 2026-11-30) or always face the aim.")]
        public FacingMode facing = FacingMode.MoveDirection;
        [Tooltip("How fast the fighter turns to face where they run (degrees per second; Invector's free rotation is about 900).")]
        public float turnSpeed = 760f;
        [Tooltip("After a shot the fighter keeps facing the aim this long before turning back to the run (s).")]
        public float aimHoldSeconds = 0.7f;
        [Tooltip("Third person (a camera that follows the aim): mouse look, degrees per unit of mouse movement sideways (x) and up and down (y). The pointer is locked on foot in a match and freed on the deck, in the cannon, on the results card, in menus and during a break; a click locks it again.")]
        public Vector2 lookSensitivity = new Vector2(2.2f, 1.4f);
        [Tooltip("Third person on touch: the aim stick held fully sideways turns the camera this fast (degrees per second); pushed to the edge it still fires.")]
        public float lookStickSpeed = 150f;
        [Tooltip("Third person: how far up (x, negative) and down (y) the mouse may tilt the camera (degrees of pitch).")]
        public Vector2 lookPitch = new Vector2(-8f, 45f);
        [Tooltip("Third person: Aim keeps the fighter facing where the camera looks and strafing, a shooter's third person like Fortnite (owner, 2026-12-04; fair sight turns the view with the fighter's facing, so this keeps it with the camera); MoveDirection turns them to the run as on the fixed cameras.")]
        public FacingMode lookFacing = FacingMode.Aim;
        [Tooltip("Third person, shooter style (owner, 2026-12-04: \"like in fortnite\"): a sprint may go this far off where the camera looks (degrees); further back it is a backpedal at run speed. The body turns to the run while sprinting (the gun is down), the aim stays with the camera.")]
        [Range(45f, 180f)] public float lookSprintAngle = 110f;
        [Tooltip("Third person: moving away from where the fighter faces is a backpedal at this share of the speed (1 = as fast as forwards). A rule, so it holds for bots too in a third-person build; fixed cameras ignore it.")]
        [Range(0.4f, 1f)] public float lookBackpedal = 0.75f;
        [Tooltip("Third person: a standing fighter keeps their feet planted while the aim turns (the torso and head follow it) and steps round on the spot (Invector's turn clips) once it is turnOnSpotAngle away.")]
        public bool turnOnSpot = true;
        [Tooltip("Turn on the spot: how far the aim may turn from the feet before they step round (degrees).")]
        [Range(10f, 120f)] public float turnOnSpotAngle = 50f;
        [Tooltip("Turn on the spot: how fast the feet step round (degrees per second; twice that past 100 degrees). Build Fighter Kit sets the turn clips' pace from it (Invector's turn 90 degrees in about 0.67 s, 135 a second).")]
        public float turnOnSpotSpeed = 180f;
        [Tooltip("Third person: aiming down sights (right mouse, SCOPE) brings the camera in to this share of its distance and lens.")]
        [Range(0.4f, 1f)] public float lookAimZoom = 0.75f;
        [Tooltip("Third person: the spring arm keeps the camera this far (m) in front of whatever blocks the view from the fighter's head.")]
        public float lookArmRadius = 0.3f;
        [Tooltip("Mouse: a crosshair at the cursor, and an aim line from the gun to where the shot goes.")]
        public bool crosshair = true;
        [Tooltip("The enemy under the aim (or locked by auto-aim) gets a red outline, a ring and their health bar.")]
        public bool highlightTarget = true;
        [Tooltip("Crosshair size (1 = the default).")]
        [Range(0.6f, 1.8f)] public float crosshairScale = 1f;
        [Tooltip("Red arrows at the screen edge point at whoever hits you from off screen, small ones at fighters shooting just off screen.")]
        public bool offscreenArrows = true;
        [Tooltip("Shot markers (owner, 2026-12-01): an enemy who fires is marked with their distance, over their head on screen or by an arrow at the edge off it; red, big and pulsing when close, orange when near, yellow when far.")]
        public bool shotMarkers = true;
        [Tooltip("Shot markers: fighters firing within this distance are marked (m).")]
        public float shotMarkerRange = 45f;
        [Tooltip("Shot markers: closer than x is close (red, !!), closer than y is near (orange), further is far (yellow) (m).")]
        public Vector2 shotMarkerBands = new Vector2(10f, 22f);
        [Tooltip("Touch only: the aim stick snaps to an enemy close to where it points (owner: on by default).")]
        public bool aimAssist = true;
        [Tooltip("Touch in portrait: with the aim stick idle, aim at the closest visible enemy in the gun's range.")]
        public bool autoAimPortrait = true;
        [Tooltip("Touch: fire on its own while auto-aim has a target.")]
        public bool autoFire;

        [Header("Look")]
        [Tooltip("Sun brightness.")]
        [Range(0.5f, 2.5f)] public float sunIntensity = 1.25f;
        [Tooltip("Sun colour: a warm golden key light against the cooler sky light, like the owner's reference picture (2026-12-01).")]
        public Color sunColor = new Color(1f, 0.87f, 0.68f, 1f);
        [Tooltip("Sun height above the horizon and heading (degrees): lower means longer, crisper shadows.")]
        public Vector2 sunAngles = new Vector2(42f, -35f);
        [Tooltip("Sky light colour (trilight ambient, top). Brighter makes shaded sides less gloomy.")]
        public Color ambientSky = new Color(0.80f, 0.87f, 1.00f, 1f);
        [Tooltip("Sky light colour (trilight ambient, horizon).")]
        public Color ambientEquator = new Color(0.82f, 0.82f, 0.86f, 1f);
        [Tooltip("Sky light colour (trilight ambient, from the ground).")]
        public Color ambientGround = new Color(0.58f, 0.55f, 0.50f, 1f);
        [Tooltip("City shader: 0 a sunny cartoon town, 1 a futuristic toy city (neon roof trims, glowing windows and street lines).")]
        [Range(0f, 1f)] public float neon = 0.6f;
        [Tooltip("Sky colours, top and horizon (also the distance haze).")]
        public Color skyTop = new Color(0.36f, 0.62f, 1.00f, 1f);
        public Color skyHorizon = new Color(0.93f, 0.86f, 1.00f, 1f);
        [Tooltip("Distance haze: starts (m) and is full (m).")]
        public Vector2 haze = new Vector2(90f, 480f);
        [Tooltip("Sun shadows reach this far from the camera on desktop (m); phones use 70% of it. One cascade.")]
        public float shadowDistance = 55f;
        [Tooltip("Desktop anti-aliasing samples (1 off, 2, 4). Phones use FXAA.")]
        public int msaa = 4;

        [Header("Render quality (web; session 10: the far view looked pixelated)")]
        [Tooltip("Desktop render scale at the top of the quality ladder: over 1 renders more pixels than the screen has and scales them down (sharper edges and patterns, at that many times the pixel cost; the ladder drops it first).")]
        [Range(1f, 2f)] public float renderScale = 1f;
        [Tooltip("Lowest render scale the quality ladder may use: desktop (x), phones (y). The old ladder went down to 0.65 with no anti-aliasing: soft, blocky and jagged.")]
        public Vector2 minRenderScale = new Vector2(0.85f, 0.8f);
        [Tooltip("Sun shadow map size (texels a side): desktop (x), phones (y). The isometric camera shows about 1.4 cm a pixel on a 1080p screen; a 2048 map over its 65 m reach is several centimetres a texel, so shadow edges came out as stair steps.")]
        public Vector2Int shadowMapSize = new Vector2Int(4096, 2048);
        [Tooltip("Desktop: soft (filtered) sun shadows. Phones use hard ones.")]
        public bool softShadows = true;
        [Tooltip("Quality ladder: steps down one rung while the frame rate stays low and back up when it recovers. Off keeps the top rung whatever the frame rate. ?rung=N on a web build pins a rung.")]
        public bool adaptiveQuality = true;
        [Tooltip("Quality ladder: one rung down after two 2 s windows under x fps, one up after two over y.")]
        public Vector2 adaptiveFps = new Vector2(48f, 57f);
        [Tooltip("The camera's near clip plane, as a share of its distance to what it looks at (at least 0.3 m): the high cameras see nothing close to them, and a far near plane keeps depth precise far away (no flicker where faces nearly touch).")]
        [Range(0.01f, 0.3f)] public float nearClipShare = 0.1f;
        [Tooltip("Small street dressing (benches, hydrants, bins, crates, lamps...) is not drawn further than this from the camera (m; 0 always). The cannon view looks over the city from 300-450 m, where these are a pixel or two that only sparkle.")]
        public float detailCullDistance = 170f;
        [Tooltip("Dressing pieces smaller than this in every direction count as small for detailCullDistance (m).")]
        public float detailMaxSize = 2.6f;
        [Tooltip("Kit buildings (owner, 2026-12-02: walking off a roof, the fighter hung in the air): each building's collision is one box, so only kit buildings whose roof is this flat (share of the footprint within a metre of the main roof) dress the city, fitted by their main roof; the others are left out (with none left, a building keeps the box blockout).")]
        [Range(0f, 1f)] public float kitRoofFlat = 0.6f;
        [Tooltip("...and with at most this share of the footprint rising more than 1.5 m above the main roof (penthouses, towers, ridges), which fighters would walk through.")]
        [Range(0f, 1f)] public float kitRoofRaised = 0.2f;
        [Tooltip("City shader: windows, floor lines, roof tiles, paving and asphalt grain fade to their average colour once a pattern is smaller than this many pixels, instead of crawling and sparkling (0 never).")]
        [Range(0f, 8f)] public float detailFadePixels = 3f;
        [Tooltip("The ink outline round fighters is at least this many pixels wide, however far the camera (it was a fixed width in metres, under a pixel from the cannon view, so it flickered).")]
        [Range(0f, 3f)] public float outlineMinPixels = 1f;
        [Tooltip("The distance haze (above) on everything, not only the city's own mesh: kit buildings, cars, props and fighters fade into the horizon colour the same way (Unity's linear fog).")]
        public bool hazeEverything = true;
        [Tooltip("The haze starts at least this far beyond what the camera looks at (m): the cannon view looks at a landing spot 300-450 m away, and a haze from 90 m washed the whole city out there.")]
        public float hazeBeyondFocus = 60f;

        [Header("Streaming (web; session 16: the dressed city loads after the first download)")]
        [Tooltip("The dressed city (the city kit's buildings, cars, trees, street furniture, skyline and clouds, the Blender city props and the art pack's effects) streams in through Addressables from files next to the web build once the game runs; until it lands the city is the box blockout. Off: the blockout only (also ?art=none).")]
        public bool streamArt = true;
        [Tooltip("What phones and tablets (the light quality tier) stream (owner, session 16): Lite, the city without the skyscraper pack and the art pack's effects (Mini City blocks stand in for the towers, the game's own effects stay); Full, what a desktop streams; None, the blockout only. ?art=full|lite|none picks one on any device.")]
        public ArtTier phoneArt = ArtTier.Lite;
        [Tooltip("Asks for the streamed art this many seconds after the start, to see the blockout and the swap (?artdelay=N on a web build).")]
        [Min(0f)] public float artDelaySeconds;
        [Tooltip("A city that lands while the own fighter is on foot in a running match swaps in at once, with a short hitch. Off: it waits for a quiet moment (the home screen, the deck, the cannon, the flight, a knockout, the results; owner, session 16).")]
        public bool dressInFights;

        [Header("Developer")]
        [Tooltip("Shows the frame rate in the corner (also on in a web build opened with ?fps=1).")]
        public bool showFps;
        [Tooltip("Writes every tracked game event to the console as one [CC-EVENT] JSON line (the page always receives them, see GameEvents).")]
        public bool logEvents = true;
        [Tooltip("Shows the net line (ping, loss, snapshot age, prediction error) under the frame rate.")]
        public bool showNetStats;

        [Header("Audio (all of it is synthesised in code, see RushSynth)")]
        [Tooltip("Music loudness.")]
        [Range(0f, 1f)] public float musicVolume = 0.45f;
        [Tooltip("Sound effects loudness.")]
        [Range(0f, 1f)] public float sfxVolume = 0.8f;
        [Tooltip("Loudness of the looping engine sound.")]
        [Range(0f, 1f)] public float engineVolume = 0.16f;

        [Header("Portals")]
        [Tooltip("On portals that do not pace interstitials themselves (YouTube, GamePix): shortest time since the last ad of any kind before the next commercial break (seconds).")]
        [Min(0f)] public float minSecondsBetweenBreaks = 150f;

        private static CannonSettings _current;

        /// <summary>The settings asset from Resources, or the defaults when it is missing.</summary>
        public static CannonSettings Current
        {
            get
            {
                if (_current != null) return _current;
                _current = Resources.Load<CannonSettings>(ResourcePath);
                if (_current == null)
                {
                    _current = CreateInstance<CannonSettings>();
                    _current.hideFlags = HideFlags.DontSave;
                }
                return _current;
            }
        }

        /// <summary>The numbers for a gun, or null for <see cref="GunKind.None"/> and guns missing from the table.</summary>
        public GunStats Gun(GunKind kind)
        {
            if (guns == null) return null;
            for (int i = 0; i < guns.Length; i++)
                if (guns[i] != null && guns[i].kind == kind) return guns[i];
            return null;
        }

        /// <summary>The numbers for a throwable; the first row if the kind is missing from the table.</summary>
        public ThrowableStats Throwable(ThrowableKind kind)
        {
            if (throwables == null || throwables.Length == 0) return null;
            for (int i = 0; i < throwables.Length; i++)
                if (throwables[i] != null && throwables[i].kind == kind) return throwables[i];
            return throwables[0];
        }

        /// <summary>The body to draw fighters with: <see cref="fighterBody"/>, or ?body=fat|kadeo on a web build (to compare the two).</summary>
        public FighterBody Body
        {
            get
            {
                string url = Application.absoluteURL ?? "";
                int q = url.IndexOf("body=", StringComparison.OrdinalIgnoreCase);
                if (q < 0) return fighterBody;
                string v = url.Substring(q + 5).ToLowerInvariant();
                return v.StartsWith("fat") ? FighterBody.FatGuy : v.StartsWith("kadeo") ? FighterBody.Kadeo : fighterBody;
            }
        }

        /// <summary>
        /// The streamed art for this device: <see cref="phoneArt"/> on the light tier (phones and tablets), Full
        /// elsewhere, None with <see cref="streamArt"/> off; ?art=full|lite|none on a web build picks one.
        /// </summary>
        public ArtTier Art(bool lightTier)
        {
            string v = UrlValue("art");
            if (v != null)
                return v.StartsWith("full") ? ArtTier.Full : v.StartsWith("lite") || v.StartsWith("phone") ? ArtTier.Lite : ArtTier.None;
            if (!streamArt) return ArtTier.None;
            return lightTier ? phoneArt : ArtTier.Full;
        }

        /// <summary>Seconds to wait before asking for the streamed art: <see cref="artDelaySeconds"/>, or ?artdelay=N.</summary>
        public float ArtDelay => float.TryParse(UrlValue("artdelay"), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out float s) ? Mathf.Max(0f, s) : artDelaySeconds;

        /// <summary>A query parameter of the page's address (lower case, up to the next &amp;), or null.</summary>
        private static string UrlValue(string key)
        {
            string url = Application.absoluteURL ?? "";
            int q = url.IndexOf('?');
            if (q < 0) return null;
            foreach (string part in url.Substring(q + 1).Split('&', '#'))
                if (part.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase)) return part.Substring(key.Length + 1).ToLowerInvariant();
            return null;
        }

        /// <summary>The on-foot camera for a mode (the first rig, or the close defaults, when it is missing).</summary>
        public CameraRig Rig(ViewMode mode)
        {
            if (cameraRigs != null)
            {
                for (int i = 0; i < cameraRigs.Length; i++)
                    if (cameraRigs[i] != null && cameraRigs[i].mode == mode) return cameraRigs[i];
                if (cameraRigs.Length > 0 && cameraRigs[0] != null) return cameraRigs[0];
            }
            return new CameraRig { mode = mode, title = mode.ToString().ToUpperInvariant(), pitch = cameraPitch, distance = cameraDistance, fov = cameraFov, portraitDistance = portraitDistance, portraitFov = portraitFov, lead = cameraLead };
        }

        [NonSerialized] private Vector2[] _standardView;
        [NonSerialized] private float[] _standardKey;

        /// <summary>
        /// The standard view (owner, 2026-12-02: every player and bot sees the same): what the default on-foot camera
        /// shows round a fighter's feet at rest on a <see cref="viewAspect"/> screen, inset by <see cref="viewMargin"/>
        /// (corners relative to the feet, x and z). Worked out again only when its numbers change. A camera that
        /// follows the aim (third person) gives it for a fighter aiming north, capped at its viewReach, with as many
        /// corners as the clip leaves (fewer than 3: nothing counts as on screen); turn points by the fighter's yaw
        /// first (<see cref="StandardTurns"/>, Fighter.InStandardView).
        /// </summary>
        public Vector2[] StandardView
        {
            get
            {
                CameraRig rig = Rig(view);
                if (_standardView == null)
                {
                    _standardView = new Vector2[4];
                    _standardKey = new float[11];
                    _standardKey[0] = float.NaN;
                }
                // Non-short-circuit &, so every key is brought up to date
                if (Same(0, rig.pitch) & Same(1, rig.yaw) & Same(2, rig.distance) & Same(3, rig.fov) & Same(4, rig.screenHeight) &
                    Same(5, viewAspect) & Same(6, viewMargin) & Same(7, rig.followsAim ? 1f : 0f) & Same(8, rig.pivotHeight) &
                    Same(9, rig.shoulder) & Same(10, rig.viewReach)) return _standardView;
                if (rig.followsAim)
                {
                    Vector2[] clip = new Vector2[8];
                    int n = rig.ReachOutline(Mathf.Max(1f, viewAspect), viewMargin, clip);
                    _standardView = new Vector2[n];
                    Array.Copy(clip, _standardView, n);
                    return _standardView;
                }
                if (_standardView.Length != 4) _standardView = new Vector2[4];
                rig.Outline(Mathf.Max(1f, viewAspect), viewMargin, _standardView);
                return _standardView;
            }
        }

        /// <summary>
        /// Where the standard view's camera sits from a fighter's feet (fair sight looks from there past the buildings);
        /// for a camera that follows the aim, of a fighter aiming north (turn it by the fighter's yaw).
        /// </summary>
        public Vector3 StandardEye => Rig(view).Eye();

        /// <summary>True when the standard view turns with each fighter's aim (a third-person camera): fair sight turns the outline and the eye by the fighter's yaw.</summary>
        public bool StandardTurns => Rig(view).followsAim;

        private bool Same(int i, float value)
        {
            bool same = _standardKey[i] == value;
            _standardKey[i] = value;
            return same;
        }

        public BotSkillStats Skill(BotSkill skill)
        {
            if (botSkills != null)
                for (int i = 0; i < botSkills.Length; i++)
                    if (botSkills[i] != null && botSkills[i].skill == skill) return botSkills[i];
            return new BotSkillStats { skill = skill };
        }
    }
}
