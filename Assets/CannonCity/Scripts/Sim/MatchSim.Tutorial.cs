using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// The first-match training (owner, 2026-12-03: "a tutorial FTUE, for the first level where player is directly
    /// placed in the environment and a gun is placed in front of him"): no deck, no cannon, no flight, no zone and no
    /// clock. The players start on foot in a quiet street with a gun lying in front of them and a second gun further
    /// on; one practice enemy (the dummy, a bot) stands further up the street and never fires or throws. Knocking it
    /// out ends the match. These are the rules; the steps on screen are worked out by the client (TutorialGuide).
    /// </summary>
    public sealed partial class MatchSim
    {
        /// <summary>True for the training match (set with <see cref="SetTutorial"/> before <see cref="Begin"/>).</summary>
        public bool Tutorial { get; private set; }
        /// <summary>Training: the practice enemy, a bot that never fires or throws; null in other matches.</summary>
        public Fighter Dummy { get; private set; }
        /// <summary>Training: where the practice enemy stands; it strafes a little either side of it.</summary>
        public Vector3 DummyHome { get; private set; }
        /// <summary>
        /// Training: a player has switched between two guns. Until then the practice enemy keeps 1 health, so a player
        /// who knocks it down with the first gun still gets the weapon-switch step.
        /// </summary>
        public bool TutorialSwitched { get; private set; }

        public bool IsDummy(Fighter f) => f != null && f == Dummy;

        /// <summary>Makes this match the training, with <paramref name="dummy"/> (already added) as the practice enemy.</summary>
        public void SetTutorial(Fighter dummy)
        {
            Tutorial = true;
            Dummy = dummy;
        }

        /// <summary>Everyone on foot in the training street, the two guns (each with a spare magazine) on the ground, the fight on.</summary>
        private void BeginTutorial()
        {
            TrainingSpot(map, cfg, out Vector3 start, out Vector3 ahead);
            Vector3 side = new Vector3(ahead.z, 0f, -ahead.x);
            float yaw = FighterInput.DirectionToYaw(ahead);
            AliveCount = Fighters.Count;
            int players = 0;
            foreach (Fighter f in Fighters)
            {
                Vector3 at;
                if (f == Dummy)
                {
                    at = start + ahead * cfg.tutorialEnemyDistance;
                    DummyHome = at;
                }
                // A second player (online, later) stands beside the first
                else at = start + side * (2.5f * players++);
                at.y = map.collision.GroundHeight(at.x, at.z, 0.2f, 1f);
                f.mode = FighterMode.Ground;
                f.motion = new FighterMotion { position = at, flags = MotionFlags.Grounded };
                f.yaw = f == Dummy ? yaw + 180f : yaw;
                f.launched = true;
                f.landedAt = 0f;
                for (int h = 0; h < Fighter.HistoryLength; h++) f.history[h] = at;
            }
            TrainingGun(cfg.tutorialFirstGun, start + ahead * cfg.tutorialFirstGunDistance, side);
            TrainingGun(cfg.tutorialSecondGun, start + ahead * cfg.tutorialSecondGunDistance, -side);
            LaunchTime = 0f;
            // Straight into the fight, with no clock
            SetPhase(MatchPhase.Play, 0);
        }

        /// <summary>A gun on the ground, and a spare magazine beside it, so nobody runs dry before the dummy is down.</summary>
        private void TrainingGun(GunKind kind, Vector3 at, Vector3 side)
        {
            GunStats g = cfg.Gun(kind);
            if (g == null) return;
            at.y = map.collision.GroundHeight(at.x, at.z, 0.2f, 1f);
            AddPickup(new Pickup { id = NewId(), type = Items.FromGun(kind), amount = g.magazine, position = at, fresh = true });
            Vector3 ammo = at + side * 1.1f;
            ammo.y = map.collision.GroundHeight(ammo.x, ammo.z, 0.2f, 1f);
            AddPickup(new Pickup { id = NewId(), type = Items.AmmoItem(g.ammo), amount = g.magazine, position = ammo });
        }

        /// <summary>Training: a player's gun in hand changed while they carry two (the switch step); called from the slot change.</summary>
        private void NoteSwitch(Fighter f)
        {
            if (!Tutorial || f.isBot || TutorialSwitched) return;
            int guns = 0;
            for (int i = 0; i < Fighter.Slots; i++)
                if (f.guns[i].kind != GunKind.None) guns++;
            if (guns >= 2) TutorialSwitched = true;
        }

        /// <summary>Training: the practice enemy is down, so the training is done; whoever knocked it out wins.</summary>
        private void CheckTutorialEnd()
        {
            if (Dummy == null || Dummy.Alive) return;
            Fighter winner = FighterById(Dummy.knockedOutBy);
            if (winner == null || winner.isBot)
            {
                winner = null;
                foreach (Fighter f in Fighters)
                    if (!f.isBot) { winner = f; break; }
            }
            foreach (Fighter f in Fighters) f.placement = f == Dummy ? Fighters.Count : 1;
            Winner = winner != null ? winner.id : NetId.None;
            Bullets.Clear();
            Smokes.Clear();
            SetPhase(MatchPhase.Ended, Tick + SecondsToTicks(cfg.endSeconds));
            Emit(new SimEvent { kind = SimEventKind.MatchOver, a = Winner });
            Victory();
        }

        private static readonly int[] TrainingStreets = { 2, 3, 1, 4 };
        private static readonly float[] TrainingOffsets = { 0f, -3f, 3f };

        /// <summary>
        /// Where the training starts and which way it runs: the first stretch of an ordinary street (no named place)
        /// in a fixed search order, long enough for the player, the two guns and the practice enemy in a line, flat,
        /// with nothing within 3 m of the line and a clear shot along it. The same answer on every machine (the
        /// layout is fixed).
        /// </summary>
        public static void TrainingSpot(MapLayout map, CannonSettings cfg, out Vector3 start, out Vector3 ahead)
        {
            float length = Mathf.Max(cfg.tutorialEnemyDistance, cfg.tutorialSecondGunDistance) + Mathf.Max(0f, cfg.tutorialEnemyStrafe) + 4f;
            // Up a north-south street from near a block's south corner (the third-person camera starts facing north),
            // then along an east-west one
            for (int pass = 0; pass < 2; pass++)
            foreach (int i in TrainingStreets)
            for (int j = 0; j < MapLayout.Blocks; j++)
            foreach (float off in TrainingOffsets)
            {
                float across = MapLayout.StreetCenter(i) + off, along = MapLayout.BlockMin(j) + 6f;
                Vector3 a = pass == 0 ? new Vector3(across, 0f, along) : new Vector3(along, 0f, across);
                Vector3 d = pass == 0 ? Vector3.forward : Vector3.right;
                if (!TrainingClear(map, cfg, a, d, length)) continue;
                start = a;
                ahead = d;
                return;
            }
            start = new Vector3(MapLayout.StreetCenter(2), 0f, MapLayout.BlockMin(2) + 6f);
            ahead = Vector3.forward;
        }

        private static bool TrainingClear(MapLayout map, CannonSettings cfg, Vector3 a, Vector3 d, float length)
        {
            MapCollision c = map.collision;
            for (float s = -3f; s <= length; s += 1f)
            {
                Vector3 p = a + d * s;
                if (map.PlaceAt(p.x, p.z) != null) return false;
                if (c.GroundHeight(p.x, p.z, 0.3f, 3f) > cfg.stepHeight) return false;
                if (c.Blocked(p, 3f, 1.8f, cfg.stepHeight)) return false;
            }
            Vector3 eye = a + Vector3.up * 1.25f;
            return c.LineClear(eye, eye + d * length, SolidFlags.Shots | SolidFlags.Sight);
        }
    }
}
