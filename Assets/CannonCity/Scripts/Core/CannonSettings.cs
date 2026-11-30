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
    public enum GunKind : byte { None, Revolver, Uzi, Shotgun, AK47 }

    /// <summary>The four kinds of ammo (GDD).</summary>
    public enum AmmoKind : byte { Light, Heavy, Shells, Explosive }

    /// <summary>How well a bot plays (GDD "Bots", difficulty table).</summary>
    public enum BotSkill : byte { Rookie, Regular, Veteran, Elite }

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
        [Tooltip("Full damage up to this distance (m); it falls to half at twice the range and stops at 2.5 times.")]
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
        [Tooltip("Fighters in a match, players and bots together (owner, 2026-11-27: 16 for now, so it can grow).")]
        [Range(2, 64)] public int lobbySize = 16;
        [Tooltip("Bots use player-style names and count as players. On: their name tags say BOT (only if a portal requires it).")]
        public bool labelBots;
        [Tooltip("Simulation ticks per second on the authority (GDD: 30).")]
        [Range(10, 60)] public int simTickRate = 30;
        [Tooltip("Seconds on the cannon deck before the launch window (GDD: 15).")]
        public float lobbySeconds = 15f;
        [Tooltip("Offline there is nobody to wait for: a shorter deck (seconds).")]
        public float offlineLobbySeconds = 6f;
        [Tooltip("Seconds everyone has to aim and fire their cannon; whoever is still aiming is fired at the end (GDD: 10).")]
        public float launchWindowSeconds = 10f;
        [Tooltip("Seconds between the last fighter standing and the end of the match (victory pose).")]
        public float endSeconds = 4f;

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
        [Tooltip("Seconds a fighter cannot be hurt after landing; ends early if they fire.")]
        public float landingProtection = 1f;

        [Header("Fighters")]
        public float maxHealth = 100f;
        public float maxArmour = 100f;
        public float walkSpeed = 3f;
        public float runSpeed = 5.5f;
        public float sprintSpeed = 7f;
        public float crouchSpeed = 2f;
        [Tooltip("Jump height (m).")]
        public float jumpHeight = 1.2f;
        [Tooltip("Cartoon gravity (m/s²).")]
        public float gravity = 24f;
        [Tooltip("Fighter body radius for movement and hits (m).")]
        public float fighterRadius = 0.42f;
        [Tooltip("Ledges up to this height are walked up without a jump (m).")]
        public float stepHeight = 0.45f;
        [Tooltip("Fist damage (no damage on the cannon deck).")]
        public float punchDamage = 15f;
        public float punchRange = 1.5f;
        public float punchesPerSecond = 2f;

        [Header("Guns (M1: four of the GDD's twelve)")]
        public GunStats[] guns =
        {
            new GunStats { kind = GunKind.Revolver, title = "REVOLVER", ammo = AmmoKind.Light, damage = 34f, shotsPerSecond = 2f, magazine = 6, range = 30f, spread = 1f, moveSpread = 2.5f, reloadSeconds = 1.8f, rarity = 0, autoAimRange = 24f },
            new GunStats { kind = GunKind.Uzi, title = "UZI", ammo = AmmoKind.Light, damage = 12f, shotsPerSecond = 12f, magazine = 30, range = 18f, spread = 4f, moveSpread = 3f, reloadSeconds = 1.6f, rarity = 0, autoAimRange = 18f },
            new GunStats { kind = GunKind.Shotgun, title = "SHOTGUN", ammo = AmmoKind.Shells, damage = 11f, pellets = 8, shotsPerSecond = 1.1f, magazine = 6, range = 12f, spread = 7f, moveSpread = 2f, reloadSeconds = 2.2f, headMultiplier = 1.5f, rarity = 0, autoAimRange = 12f },
            new GunStats { kind = GunKind.AK47, title = "AK-47", ammo = AmmoKind.Heavy, damage = 24f, shotsPerSecond = 8f, magazine = 30, range = 40f, spread = 1.8f, moveSpread = 3.5f, reloadSeconds = 2f, rarity = 1, autoAimRange = 30f },
        };
        [Tooltip("Spread multiplier while crouched or aiming down sights.")]
        [Range(0.2f, 1f)] public float steadySpread = 0.55f;
        [Tooltip("Lag compensation: the authority rewinds targets to what the shooter saw, up to this many ms (GDD: 200).")]
        public float lagCompensationMs = 200f;

        [Header("Throwables and items")]
        public float grenadeFuse = 3f;
        public float grenadeRadius = 4f;
        public float grenadeDamage = 100f;
        [Tooltip("Furthest throw (m).")]
        public float throwRange = 22f;
        [Range(1, 12)] public int maxGrenades = 6;
        [Tooltip("Blasts that do not knock you out fling you this fast at the centre (m/s).")]
        public float blastFling = 11f;
        public float bandageHeal = 15f;
        public float bandageCap = 75f;
        public float bandageSeconds = 2f;
        public float medkitSeconds = 5f;
        public float lightVest = 25f;
        public float mediumVest = 50f;

        [Header("Loot")]
        [Tooltip("Items a ground spot rolls: chance of none, one, two (named places add one more roll).")]
        public Vector3 spotItemOdds = new Vector3(0.35f, 0.45f, 0.20f);
        [Tooltip("Pickups within this distance can be picked up (m).")]
        public float pickupRange = 1.6f;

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
        [Tooltip("How far a bot sees (m).")]
        public float botSightRange = 36f;
        [Tooltip("Bots hear shots this far away and come to look (m).")]
        public float botHearing = 80f;

        [Header("Multiplayer")]
        [Tooltip("Backend to use. A backend whose adapter is not compiled into this build falls back to Local.")]
        public NetBackendKind netBackend = NetBackendKind.Local;
        [Tooltip("Snapshots per second from the authority (GDD: 15 to 20).")]
        [Range(5, 30)] public int snapshotRate = 15;
        [Tooltip("Other fighters are drawn this far in the past and interpolated (ms, GDD: 100).")]
        public float interpolationMs = 100f;

        [Header("Local backend test conditions (also ?lag=, ?jitter=, ?loss= on a web build)")]
        [Tooltip("Round trip added to every message on the Local backend (ms), to test prediction offline. 0 for real play.")]
        [Min(0f)] public float simLatencyMs;
        [Tooltip("Random extra delay per message, either way (ms).")]
        [Min(0f)] public float simJitterMs;
        [Tooltip("Share of unreliable messages dropped (percent); reliable ones arrive late instead.")]
        [Range(0f, 50f)] public float simLossPercent;

        [Header("Camera (GDD: high three-quarter view, fixed heading)")]
        [Range(30f, 80f)] public float cameraPitch = 55f;
        [Tooltip("Distance from the fighter in landscape (m).")]
        public float cameraDistance = 16f;
        [Tooltip("Vertical field of view in landscape.")]
        public float cameraFov = 40f;
        [Tooltip("Portrait phones: distance and vertical field of view, so the narrow screen still shows the street.")]
        public float portraitDistance = 24f;
        public float portraitFov = 64f;
        [Tooltip("The view leads this far towards where the fighter aims or moves (m).")]
        public float cameraLead = 4f;
        [Tooltip("Aiming down sights leans the view forward along the aim (m).")]
        public float scopeLean = 9f;
        [Tooltip("Radius of the see-through hole cut in buildings in front of the fighter (m).")]
        public float seeThroughRadius = 3.2f;

        [Header("Controls")]
        [Tooltip("Touch only: the aim stick snaps to an enemy close to where it points (owner: on by default).")]
        public bool aimAssist = true;
        [Tooltip("Touch in portrait: with the aim stick idle, aim at the closest visible enemy in the gun's range.")]
        public bool autoAimPortrait = true;
        [Tooltip("Touch: fire on its own while auto-aim has a target.")]
        public bool autoFire;

        [Header("Look")]
        [Tooltip("Sun brightness.")]
        [Range(0.5f, 2.5f)] public float sunIntensity = 1.25f;
        [Tooltip("Sky light colour (trilight ambient, top). Brighter makes shaded sides less gloomy.")]
        public Color ambientSky = new Color(0.80f, 0.87f, 1.00f, 1f);
        [Tooltip("Sky light colour (trilight ambient, horizon).")]
        public Color ambientEquator = new Color(0.82f, 0.82f, 0.86f, 1f);
        [Tooltip("Sky light colour (trilight ambient, from the ground).")]
        public Color ambientGround = new Color(0.58f, 0.55f, 0.50f, 1f);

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

        public BotSkillStats Skill(BotSkill skill)
        {
            if (botSkills != null)
                for (int i = 0; i < botSkills.Length; i++)
                    if (botSkills[i] != null && botSkills[i].skill == skill) return botSkills[i];
            return new BotSkillStats { skill = skill };
        }
    }
}
