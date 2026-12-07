using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// One fighter in the authority's simulation: a player or a bot, the same rules for both (GDD). Presentation
    /// never sees this class; it gets snapshots.
    /// </summary>
    public sealed class Fighter
    {
        public const int Slots = 3;
        public const int HistoryLength = 16;

        public NetId id;
        public int index;
        public string name;
        public bool isBot;
        public BotSkill skill;

        public FighterMode mode;
        public FighterMotion motion;
        /// <summary>Aim heading in degrees (0 north, clockwise).</summary>
        public float yaw;
        public float health, armour;

        public readonly GunSlot[] guns = new GunSlot[Slots];
        public int activeSlot;
        public readonly int[] ammo = new int[4];
        /// <summary>What they carry to throw (M3: one kind at a time) and how many.</summary>
        public ThrowableKind throwableKind;
        public int throwables, bandages, medkits;

        public float nextFireTime;
        /// <summary>When the running reload finishes (0 when not reloading).</summary>
        public float reloadEnd;
        public float reloadStart;
        /// <summary>When the running heal finishes (0 when not healing); healKind 1 bandage, 2 medkit.</summary>
        public float healEnd;
        public float healStart;
        public int healKind;
        public float protectedUntil;
        /// <summary>Getting up after a blast; no control until then.</summary>
        public float stunnedUntil;
        /// <summary>In the air from a blast (a shove from fists is not one): getting up follows the landing.</summary>
        public bool blasted;
        /// <summary>The emote being danced (1..3, 0 none; GDD emotes, session 14) and until when; the winner's victory dance has no end.</summary>
        public byte emote;
        public float emoteUntil;
        /// <summary>A bot blinded by a flash (session 19) until then: it sees nobody.</summary>
        public float blindUntil;

        /// <summary>The cannon this fighter sits in (or, on the deck, the one kept for them: bots walk to it).</summary>
        public int cannon;
        public FlightPath flight;
        public bool launched;
        /// <summary>When this fighter last touched down from a cannon (bots leave a player alone for a moment after).</summary>
        public float landedAt = -99f;

        public int knockouts;
        /// <summary>Brawl: times knocked out; the scoreboard's tie-break.</summary>
        public int deaths;
        /// <summary>Brawl: when a knocked-out fighter goes back into their cannon.</summary>
        public float respawnAt;
        /// <summary>Brawl respawn: the cannon fires by itself at this time (0: the launch window decides).</summary>
        public float cannonUntil;
        /// <summary>Brawl respawn on the deck (session 18): put into the nearest free cannon at this time if still walking (0: none).</summary>
        public float deckUntil;
        /// <summary>Knockback from the hits of this tick, applied once at the end of it.</summary>
        public Vector3 pendingKnock;
        public float damageDealt;
        /// <summary>Final position, 1 = winner; 0 while still in.</summary>
        public int placement;
        public NetId knockedOutBy;

        public FighterInput input, prevInput;
        /// <summary>The last input number this fighter's controls ran (acked to the player).</summary>
        public uint lastSeq;

        /// <summary>Feet positions of the last ticks, for lag compensation (index = tick % HistoryLength).</summary>
        public readonly Vector3[] history = new Vector3[HistoryLength];
        public readonly bool[] historyCrouched = new bool[HistoryLength];

        /// <summary>
        /// A player's screen on the ground round their fighter (fair sight): its corners relative to the feet (x, z),
        /// as their game last reported them; null until it has (and for bots). Bots shoot a player only from inside
        /// it and the standard view both.
        /// </summary>
        public Vector2[] view;

        public bool Alive => mode != FighterMode.Out;
        public bool Damageable => mode == FighterMode.Ground;
        public GunKind ActiveGun => guns[activeSlot].kind;
        public Vector3 Position => motion.position;
        public bool Crouched => motion.Has(MotionFlags.Crouched);
        public bool Reloading => reloadEnd > 0f;
        public bool Healing => healEnd > 0f;

        /// <summary>Height of the chest above the feet, where shots aim (GDD: aim height is automatic).</summary>
        public static float ChestHeight(bool crouched) => crouched ? 0.85f : 1.25f;
        public static float BodyHeight(bool crouched) => crouched ? 1.25f : 1.8f;

        public bool Pressed(InputButtons b) => input.Has(b) && !prevInput.Has(b);

        /// <summary>
        /// Whether a point is on this fighter's screen (fair sight): inside the standard view round their feet, which
        /// is the same for every player and bot (owner, 2026-12-02), and, for a player, inside what their game last
        /// reported too (a screen that shows less, a camera still settling).
        /// </summary>
        public bool OnScreen(Vector3 point, CannonSettings cfg)
        {
            Vector2 p = new Vector2(point.x - motion.position.x, point.z - motion.position.z);
            if (!InStandardView(p, yaw, cfg)) return false;
            return view == null || view.Length < 3 || InOutline(view, p);
        }

        /// <summary>
        /// Whether a point <paramref name="rel"/> from a fighter's feet (x, z) is inside the standard view of a fighter
        /// aiming along <paramref name="aimYaw"/>. A fixed camera's view does not turn; a third-person camera's turns
        /// with the aim (<see cref="CannonSettings.StandardTurns"/>), so the point is turned back to an aim north first.
        /// </summary>
        public static bool InStandardView(Vector2 rel, float aimYaw, CannonSettings cfg)
        {
            Vector2[] outline = cfg.StandardView;
            if (!cfg.StandardTurns) return InOutline(outline, rel);
            if (outline.Length < 3) return false;
            float r = aimYaw * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return InOutline(outline, new Vector2(rel.x * c - rel.y * s, rel.x * s + rel.y * c));
        }

        /// <summary>
        /// Whether this fighter's camera (the standard view's, at rest) sees <paramref name="point"/> past the city:
        /// nothing in between, a large building the cutaway cuts counting only as its stub (owner, 2026-12-02: enemies
        /// we could not see behind buildings still shot us; <see cref="CameraCut"/>). A third-person camera stands
        /// behind the fighter's aim, pulled in by its spring arm (<see cref="CameraCut.RestEye"/>).
        /// </summary>
        public bool SeesPast(MapLayout map, Vector3 point, CannonSettings cfg) =>
            CameraCut.Sees(map, CameraCut.RestEye(map, motion.position, yaw, cfg), motion.position, point, cfg);

        /// <summary>Inside a convex outline (corners in order): on the same side of every edge.</summary>
        public static bool InOutline(Vector2[] corners, Vector2 p)
        {
            int sign = 0;
            for (int i = 0; i < corners.Length; i++)
            {
                Vector2 a = corners[i], b = corners[(i + 1) % corners.Length];
                float cross = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
                int s = cross > 0f ? 1 : cross < 0f ? -1 : 0;
                if (s == 0) continue;
                if (sign == 0) sign = s;
                else if (s != sign) return false;
            }
            return true;
        }

        public int FreeSlot()
        {
            for (int i = 0; i < Slots; i++)
                if (guns[i].kind == GunKind.None) return i;
            return -1;
        }
    }

    /// <summary>
    /// Walking, running, crouching, jumping and falling against the map's solids, and the Invector-style parkour on
    /// top (owner, 2026-11-30): a short wall run along a wall beside a jumping fighter, a run up the wall in front,
    /// a ledge hang with shimmying, and the pull-up onto the ledge. Shared by the authority and the predicting client,
    /// so both move a fighter the same way for the same inputs; every parkour state lives in <see cref="FighterMotion"/>.
    /// </summary>
    public static class FighterMotor
    {
        /// <summary>How far the ledge is above the feet while hanging by the hands (m).</summary>
        public const float HangDrop = 2.05f;

        public static void Step(ref FighterMotion m, in FighterInput input, MapCollision map, float dt, CannonSettings cfg,
            bool canSprint, bool canJump, float speedScale = 1f, bool parkour = true)
        {
            bool grounded = m.Has(MotionFlags.Grounded);
            bool flung = m.Has(MotionFlags.Flung);
            Vector2 move = input.Move;
            float mag = Mathf.Min(1f, move.magnitude);
            Vector3 moveDir = mag > 0.05f ? new Vector3(move.x, 0f, move.y).normalized : Vector3.zero;
            bool jump = input.Has(InputButtons.Jump);
            bool jumpPressed = jump && !m.Has(MotionFlags.JumpHeld);
            if (m.cooldown > 0f) m.cooldown = Mathf.Max(0f, m.cooldown - dt);
            parkour &= cfg.parkour && !flung;
            if (flung && m.Has(MotionFlags.OnWall)) EndParkour(ref m);

            // Hanging and climbing: the motor moves the fighter along the ledge, not the stick
            if (m.Has(MotionFlags.Hanging | MotionFlags.Climbing))
            {
                StepLedge(ref m, input, map, dt, cfg, moveDir, mag, jumpPressed);
                m.Set(MotionFlags.JumpHeld, jump);
                return;
            }
            // On a roof ladder: up and down it, off at the bottom, over the top onto the roof
            if (m.Has(MotionFlags.Ladder))
            {
                StepLadder(ref m, input, map, dt, cfg, moveDir, mag, jumpPressed);
                m.Set(MotionFlags.JumpHeld, jump);
                return;
            }
            if (m.Has(MotionFlags.LadderTop))
            {
                StepLadderTop(ref m, map, dt, cfg);
                m.Set(MotionFlags.JumpHeld, jump);
                return;
            }
            // Ladders: walking into them (parkour), or Use at the foot or the top (how bots get on: they have no parkour)
            bool use = input.Has(InputButtons.Use);
            if ((parkour || use) && !flung && !m.Has(MotionFlags.Board) && (TryLadder(ref m, map, cfg, moveDir, mag, use) || TryLadderTop(ref m, map, cfg, moveDir, mag, use, jump)))
                return;

            // The skateboard (session 19): on and off with the board button; it carves and glides instead of running
            bool riding = BoardToggle(ref m, input, cfg, grounded, flung);
            bool crouch = !riding && input.Has(InputButtons.Crouch) && grounded && !flung;
            m.Set(MotionFlags.Crouched, crouch);
            bool sprint = !riding && !crouch && canSprint && input.Has(InputButtons.Sprint) && mag > 0.5f;
            m.Set(MotionFlags.Sprinting, sprint);

            if (riding) Carve(ref m, cfg, grounded, moveDir, mag, dt);
            else if (!flung && !m.Has(MotionFlags.WallRun | MotionFlags.WallClimb))
            {
                float top = crouch ? cfg.crouchSpeed : sprint ? cfg.sprintSpeed : cfg.runSpeed;
                // A stick pushed only part way walks; past halfway it runs
                float speed = mag < 0.55f ? cfg.walkSpeed * (mag / 0.55f) : (crouch ? cfg.crouchSpeed : top);
                speed *= speedScale;
                // Third person, shooter style (owner, 2026-12-04): moving away from where the fighter faces is a backpedal
                if (cfg.StandardTurns && moveDir != Vector3.zero) speed *= Backpedal(moveDir, input.AimDirection, cfg);
                Vector3 want = moveDir * speed;
                Vector3 hv = new Vector3(m.velocity.x, 0f, m.velocity.z);
                hv = Vector3.MoveTowards(hv, want, (grounded ? 48f : cfg.airControl) * dt);
                m.velocity.x = hv.x;
                m.velocity.z = hv.z;
            }

            if (jumpPressed && canJump && !flung && !crouch)
            {
                if (grounded)
                {
                    m.velocity.y = Mathf.Sqrt(2f * cfg.gravity * cfg.jumpHeight);
                    grounded = false;
                }
                else if (m.Has(MotionFlags.WallRun)) WallJump(ref m, cfg);
            }
            m.Set(MotionFlags.JumpHeld, jump);

            if (parkour && !riding && !grounded && !crouch)
            {
                if (TryGrab(ref m, map, cfg, moveDir, jump)) return;
                if (m.Has(MotionFlags.WallClimb)) StepWallClimb(ref m, map, dt, cfg, moveDir);
                else if (m.Has(MotionFlags.WallRun)) StepWallRun(ref m, map, dt, cfg, moveDir);
                else if (jump && canJump) TryStartWall(ref m, map, cfg, moveDir);
            }
            else if (m.Has(MotionFlags.WallRun | MotionFlags.WallClimb)) EndParkour(ref m);

            if (!m.Has(MotionFlags.WallClimb))
                m.velocity.y -= cfg.gravity * (m.Has(MotionFlags.WallRun) ? cfg.wallRunGravity : 1f) * dt;
            Vector3 p = m.position + m.velocity * dt;
            float r = cfg.fighterRadius;
            Vector3 before = p;
            map.ResolveCylinder(ref p, r, Fighter.BodyHeight(crouch), cfg.stepHeight);
            if (flung && (p - before).sqrMagnitude > 1e-6f)
            {
                // Thrown into a wall: bounce off it a little, cartoon style
                m.velocity.x *= -0.3f;
                m.velocity.z *= -0.3f;
            }
            else if (riding && (p - before).sqrMagnitude > 1e-8f) BoardWall(ref m, p - before, cfg);

            float ground = map.GroundHeight(p.x, p.z, r * 0.6f, Mathf.Max(m.position.y, p.y) + cfg.stepHeight);
            if (p.y <= ground + 0.001f && m.velocity.y <= 0f)
            {
                p.y = ground;
                m.velocity.y = 0f;
                if (flung)
                {
                    m.velocity.x *= 0.2f;
                    m.velocity.z *= 0.2f;
                    m.Set(MotionFlags.Flung, false);
                }
                grounded = true;
            }
            else if (grounded && m.velocity.y <= 0f && p.y - ground <= cfg.stepHeight)
            {
                // Down a kerb or off a crate edge without leaving the ground
                p.y = ground;
                m.velocity.y = 0f;
            }
            else grounded = false;

            if (grounded && m.Has(MotionFlags.WallRun | MotionFlags.WallClimb | MotionFlags.ParkourUsed))
            {
                m.flags &= ~(MotionFlags.WallRun | MotionFlags.WallClimb | MotionFlags.ParkourUsed);
                m.wall = 0;
                m.timer = 0f;
            }
            m.Set(MotionFlags.Grounded, grounded);
            m.position = p;
        }

        /// <summary>What gets a rider off the board as well as the board button: the gun or a throw coming up, a heal.</summary>
        private const InputButtons BoardOff = InputButtons.Fire | InputButtons.Aim | InputButtons.Throw | InputButtons.Heal;

        /// <summary>
        /// Getting on and off the skateboard (session 19): a fresh press of the board button gets on standing on
        /// something, or off; firing, aiming, throwing or healing gets off too (the gun comes straight up), and so does a
        /// fling. True while riding.
        /// </summary>
        private static bool BoardToggle(ref FighterMotion m, in FighterInput input, CannonSettings cfg, bool grounded, bool flung)
        {
            bool held = input.Has(InputButtons.Board);
            bool press = held && !m.Has(MotionFlags.BoardHeld);
            m.Set(MotionFlags.BoardHeld, held);
            if (m.Has(MotionFlags.Board))
            {
                if (press || flung || !cfg.board || (input.buttons & BoardOff) != 0) m.Set(MotionFlags.Board, false);
            }
            else if (press && cfg.board && grounded && !flung && (input.buttons & BoardOff) == 0) m.Set(MotionFlags.Board, true);
            return m.Has(MotionFlags.Board);
        }

        /// <summary>
        /// Riding: the board keeps its speed and carves round towards the stick at boardTurnRate, pushes up to
        /// boardSpeed (less with the stick part way), glides down with the stick let go and brakes with it pulled back.
        /// In the air it keeps what it had.
        /// </summary>
        private static void Carve(ref FighterMotion m, CannonSettings cfg, bool grounded, Vector3 moveDir, float mag, float dt)
        {
            if (!grounded) return;
            Vector3 hv = new Vector3(m.velocity.x, 0f, m.velocity.z);
            float speed = hv.magnitude;
            Vector3 dir = speed > 0.3f ? hv / speed : moveDir;
            if (mag > 0.05f)
            {
                if (speed > 1f && Vector3.Dot(moveDir, dir) < -0.5f) speed = Mathf.Max(0f, speed - cfg.boardBrake * dt);
                else
                {
                    dir = Vector3.RotateTowards(dir, moveDir, cfg.boardTurnRate * Mathf.Deg2Rad * dt, 0f);
                    float top = cfg.boardSpeed * Mathf.Min(1f, mag);
                    // Easing off the stick slows the board (half a brake), so a tight turn can be taken slower
                    speed = speed < top ? Mathf.Min(top, speed + cfg.boardAccel * dt) : Mathf.Max(top, speed - cfg.boardBrake * 0.5f * dt);
                }
            }
            else speed = Mathf.Max(0f, speed - cfg.boardGlide * dt);
            m.velocity.x = dir.x * speed;
            m.velocity.z = dir.z * speed;
        }

        /// <summary>
        /// A rider pushed out of a wall (<paramref name="push"/>, flat): the board slides along it, or past
        /// boardCrashSpeed into it the rider is thrown off, cartoon style.
        /// </summary>
        private static void BoardWall(ref FighterMotion m, Vector3 push, CannonSettings cfg)
        {
            push.y = 0f;
            if (push.sqrMagnitude < 1e-10f) return;
            Vector3 n = push.normalized;
            float into = -(m.velocity.x * n.x + m.velocity.z * n.z);
            if (into <= 0f) return;
            if (into > cfg.boardCrashSpeed)
            {
                Vector3 along = new Vector3(m.velocity.x, 0f, m.velocity.z) + n * into;
                m.velocity = n * 2.5f + along * 0.3f + Vector3.up * 4f;
                m.flags &= ~(MotionFlags.Board | MotionFlags.Grounded);
                m.flags |= MotionFlags.Flung;
                return;
            }
            m.velocity.x += n.x * into;
            m.velocity.z += n.z * into;
        }

        /// <summary>
        /// The share of the speed moving along <paramref name="moveDir"/> while facing <paramref name="facing"/> (both
        /// flat, unit): 1 forwards and sideways, easing to <see cref="CannonSettings.lookBackpedal"/> straight back.
        /// </summary>
        public static float Backpedal(Vector3 moveDir, Vector3 facing, CannonSettings cfg)
        {
            float back = -Vector3.Dot(moveDir, facing);
            return Mathf.Lerp(1f, cfg.lookBackpedal, Mathf.Clamp01((back - 0.3f) / 0.6f));
        }

        /// <summary>The yaw a fighter faces in a parkour state that turns them to the wall (hang, climb, run up).</summary>
        public static bool FacesWall(in FighterMotion m, out float yaw)
        {
            yaw = 0f;
            if (!m.Has(MotionFlags.Hanging | MotionFlags.Climbing | MotionFlags.WallClimb | MotionFlags.Ladder | MotionFlags.LadderTop) || m.wall == 0) return false;
            yaw = FighterInput.DirectionToYaw(m.WallDirection);
            return true;
        }

        /// <summary>The wall side (1..4) along the dominant axis of a horizontal direction.</summary>
        private static byte SideOf(Vector3 d) =>
            Mathf.Abs(d.x) >= Mathf.Abs(d.z) ? (byte)(d.x >= 0f ? 1 : 2) : (byte)(d.z >= 0f ? 3 : 4);

        private static void EndParkour(ref FighterMotion m)
        {
            m.flags &= ~MotionFlags.OnWall;
            m.wall = 0;
            m.timer = 0f;
        }

        /// <summary>Starts a run up the wall in front or along the wall beside, while jumping with jump held.</summary>
        private static void TryStartWall(ref FighterMotion m, MapCollision map, CannonSettings cfg, Vector3 moveDir)
        {
            if (m.Has(MotionFlags.ParkourUsed) || m.cooldown > 0f || m.velocity.y < -4f) return;
            float r = cfg.fighterRadius;
            Vector3 feet = m.position;
            float y0 = feet.y + 0.3f, y1 = feet.y + 1.6f;

            // Into the wall in front: run up it
            if (moveDir != Vector3.zero)
            {
                byte front = SideOf(moveDir);
                if (Vector3.Dot(moveDir, FighterMotion.WallDir(front)) > 0.6f && map.WallBeside(feet, front, r, 0.3f, y0, y1) >= 0)
                {
                    m.flags |= MotionFlags.WallClimb | MotionFlags.ParkourUsed;
                    m.wall = front;
                    m.timer = 0f;
                    return;
                }
            }

            // Along a wall beside: run along it
            Vector3 hv = new Vector3(m.velocity.x, 0f, m.velocity.z);
            if (hv.magnitude < cfg.wallRunMinSpeed) return;
            bool alongX = Mathf.Abs(hv.x) >= Mathf.Abs(hv.z);
            if (Mathf.Abs(alongX ? hv.x : hv.z) < cfg.wallRunMinSpeed * 0.8f) return;
            if (feet.y - map.GroundHeight(feet.x, feet.z, r * 0.6f, feet.y + 0.1f) < 0.25f) return;
            for (int k = 0; k < 2; k++)
            {
                byte side = alongX ? (byte)(k == 0 ? 3 : 4) : (byte)(k == 0 ? 1 : 2);
                if (Vector3.Dot(moveDir, FighterMotion.WallDir(side)) < -0.3f) continue;
                if (map.WallBeside(feet, side, r, 0.35f, y0, y1) < 0) continue;
                m.flags |= MotionFlags.WallRun | MotionFlags.ParkourUsed;
                m.wall = side;
                m.timer = 0f;
                m.velocity.y = Mathf.Max(m.velocity.y, 2.5f);
                return;
            }
        }

        private static void StepWallRun(ref FighterMotion m, MapCollision map, float dt, CannonSettings cfg, Vector3 moveDir)
        {
            Vector3 wd = m.WallDirection;
            m.timer += dt;
            float r = cfg.fighterRadius;
            bool wall = map.WallBeside(m.position, m.wall, r, 0.4f, m.position.y + 0.3f, m.position.y + 1.6f) >= 0;
            if (!wall || m.timer > cfg.wallRunSeconds || Vector3.Dot(moveDir, wd) < -0.5f)
            {
                EndParkour(ref m);
                m.velocity -= wd * 1.2f;
                return;
            }
            // Keep the speed along the wall and lean into it so the body stays in touch
            Vector3 along = new Vector3(Mathf.Abs(wd.x) > 0f ? 0f : m.velocity.x, 0f, Mathf.Abs(wd.z) > 0f ? 0f : m.velocity.z);
            float speed = Mathf.Max(along.magnitude, cfg.wallRunSpeed);
            along = along.sqrMagnitude > 1e-4f ? along.normalized * speed : Vector3.zero;
            m.velocity.x = along.x + wd.x * 1f;
            m.velocity.z = along.z + wd.z * 1f;
        }

        private static void WallJump(ref FighterMotion m, CannonSettings cfg)
        {
            Vector3 wd = m.WallDirection;
            Vector3 hv = new Vector3(m.velocity.x, 0f, m.velocity.z) - wd * Vector3.Dot(new Vector3(m.velocity.x, 0f, m.velocity.z), wd);
            m.velocity = hv * 0.7f - wd * cfg.wallJump.x + Vector3.up * cfg.wallJump.y;
            EndParkour(ref m);
            m.cooldown = 0.25f;
        }

        private static void StepWallClimb(ref FighterMotion m, MapCollision map, float dt, CannonSettings cfg, Vector3 moveDir)
        {
            Vector3 wd = m.WallDirection;
            m.timer += dt;
            float r = cfg.fighterRadius;
            bool wall = map.WallBeside(m.position, m.wall, r, 0.35f, m.position.y + 0.2f, m.position.y + 1.4f) >= 0;
            if (!wall || m.timer > cfg.wallClimbSeconds || Vector3.Dot(moveDir, wd) < -0.3f)
            {
                // Out of wall: over the top keeps the push forward, otherwise slip back off it
                EndParkour(ref m);
                m.velocity = wall ? -wd * 1.5f : wd * 2.5f + Vector3.up * Mathf.Min(m.velocity.y, 2f);
                return;
            }
            float slow = 1f - 0.45f * Mathf.Clamp01(m.timer / Mathf.Max(0.05f, cfg.wallClimbSeconds));
            m.velocity = wd * 0.6f + Vector3.up * (cfg.wallClimbSpeed * slow);
        }

        /// <summary>
        /// Grabs a ledge in front while airborne: its top within hangReach of the feet, room to stand on it, and the
        /// player pushing at it or holding jump. Low ledges (the feet would touch the ground) go straight to the climb.
        /// </summary>
        private static bool TryGrab(ref FighterMotion m, MapCollision map, CannonSettings cfg, Vector3 moveDir, bool jump)
        {
            if (m.cooldown > 0f) return false;
            bool climbingWall = m.Has(MotionFlags.WallClimb);
            if (!climbingWall && m.velocity.y > 3f) return false;
            Vector3 dir = climbingWall ? m.WallDirection : moveDir;
            if (dir == Vector3.zero)
            {
                if (!jump) return false;
                dir = new Vector3(m.velocity.x, 0f, m.velocity.z);
                if (dir.sqrMagnitude < 0.5f) return false;
            }
            byte side = climbingWall ? m.wall : SideOf(dir);
            Vector3 wd = FighterMotion.WallDir(side);
            if (!climbingWall && !jump && Vector3.Dot(moveDir, wd) < 0.6f) return false;

            float r = cfg.fighterRadius;
            Vector3 feet = m.position;
            int si = map.WallBeside(feet, side, r, 0.3f, feet.y + cfg.hangReach.x - 0.6f, feet.y + cfg.hangReach.y);
            if (si < 0) return false;
            Solid s = map[si];
            float top = s.max.y, rel = top - feet.y;
            if (rel < cfg.hangReach.x || rel > cfg.hangReach.y) return false;
            if (!RoomOnTop(map, feet, wd, s, top, r)) return false;

            // Pressed to the face, hands on the top
            Vector3 p = feet;
            switch (side)
            {
                case 1: p.x = s.min.x - (r + 0.02f); break;
                case 2: p.x = s.max.x + (r + 0.02f); break;
                case 3: p.z = s.min.z - (r + 0.02f); break;
                default: p.z = s.max.z + (r + 0.02f); break;
            }
            float ground = map.GroundHeight(p.x, p.z, r * 0.6f, feet.y + 0.1f);
            p.y = Mathf.Max(top - HangDrop, ground);
            m.position = p;
            m.velocity = Vector3.zero;
            m.flags &= ~(MotionFlags.WallRun | MotionFlags.WallClimb | MotionFlags.Sprinting | MotionFlags.Crouched | MotionFlags.Grounded);
            // Too low to hang from (the feet would be on the ground): straight into the pull-up
            m.flags |= p.y > ground + 0.3f ? MotionFlags.Hanging : MotionFlags.Climbing;
            m.wall = side;
            m.ledge = top;
            m.timer = 0f;
            return true;
        }

        /// <summary>True when a fighter can stand on the top of <paramref name="s"/> just past its edge.</summary>
        private static bool RoomOnTop(MapCollision map, Vector3 feet, Vector3 wd, in Solid s, float top, float r)
        {
            Vector3 on = feet + wd * (r * 2f + 0.45f);
            on.y = top;
            if (on.x < s.min.x || on.x > s.max.x || on.z < s.min.z || on.z > s.max.z)
            {
                // A thin wall: the top is only usable when something walkable continues at that height
                if (map.GroundHeight(on.x, on.z, r * 0.6f, top + 0.1f) < top - 0.05f) return false;
            }
            return !map.Blocked(on, r, 1.7f, 0.05f);
        }

        /// <summary>
        /// Onto a roof ladder (GDD): standing or jumping at its foot and pushing into its wall (or pressing Use there),
        /// crouch not held. The fighter is put on the ladder facing the wall.
        /// </summary>
        private static bool TryLadder(ref FighterMotion m, MapCollision map, CannonSettings cfg, Vector3 moveDir, float mag, bool use)
        {
            if (m.cooldown > 0f || (mag < 0.3f && !use) || map.ladders.Count == 0) return false;
            int i = map.LadderAt(m.position, cfg.ladderReach);
            if (i < 0) return false;
            Ladder l = map.ladders[i];
            if (!use && Vector3.Dot(moveDir, FighterMotion.WallDir(l.side)) < 0.7f) return false;
            m.position = new Vector3(l.foot.x, Mathf.Max(m.position.y, l.foot.y), l.foot.z);
            m.velocity = Vector3.zero;
            m.flags &= ~(MotionFlags.WallRun | MotionFlags.WallClimb | MotionFlags.Sprinting | MotionFlags.Crouched | MotionFlags.Grounded);
            m.flags |= MotionFlags.Ladder;
            m.wall = l.side;
            m.ledge = l.top;
            m.timer = 0f;
            return true;
        }

        /// <summary>
        /// Onto a roof ladder from its roof (session 14): walking over the edge where its top is (or Use there), jump
        /// not held. The fighter turns to the wall and steps back down onto the rungs (<see cref="StepLadderTop"/>).
        /// </summary>
        private static bool TryLadderTop(ref FighterMotion m, MapCollision map, CannonSettings cfg, Vector3 moveDir, float mag, bool use, bool jump)
        {
            if (cfg.ladderMountSeconds <= 0f || m.cooldown > 0f || jump || !m.Has(MotionFlags.Grounded) || (mag < 0.3f && !use) || map.ladders.Count == 0) return false;
            int i = map.LadderTopAt(m.position, cfg.ladderReach);
            if (i < 0) return false;
            Ladder l = map.ladders[i];
            // Over the edge, or Use standing still (Use on the way somewhere else, a bot after a gun, does not)
            if (Vector3.Dot(moveDir, -FighterMotion.WallDir(l.side)) < 0.7f && !(use && mag < 0.3f)) return false;
            m.velocity = Vector3.zero;
            m.flags &= ~(MotionFlags.WallRun | MotionFlags.WallClimb | MotionFlags.Sprinting | MotionFlags.Crouched | MotionFlags.Grounded);
            m.flags |= MotionFlags.LadderTop;
            m.wall = l.side;
            m.ledge = l.top;
            m.timer = 0f;
            return true;
        }

        /// <summary>
        /// Getting onto a ladder from the roof: the pull-up backwards, back over the edge first, then down until the
        /// hands are just under the roof's edge, then on the ladder (pulling away from the wall goes on down).
        /// </summary>
        private static void StepLadderTop(ref FighterMotion m, MapCollision map, float dt, CannonSettings cfg)
        {
            int i = -1;
            float best = 9f;
            for (int k = 0; k < map.ladders.Count; k++)
            {
                Ladder c = map.ladders[k];
                if (c.side != m.wall || Mathf.Abs(c.top - m.ledge) > 0.05f) continue;
                float d = new Vector2(c.foot.x - m.position.x, c.foot.z - m.position.z).sqrMagnitude;
                if (d < best) { best = d; i = k; }
            }
            if (i < 0)
            {
                EndParkour(ref m);
                return;
            }
            Ladder l = map.ladders[i];
            m.velocity = Vector3.zero;
            float total = Mathf.Max(0.1f, cfg.ladderMountSeconds);
            float p0 = Mathf.Clamp01(m.timer / total);
            m.timer += dt;
            float p1 = Mathf.Clamp01(m.timer / total);
            // Each step covers its share of what is left of the eased way, so it ends exactly on the rungs
            float h0 = Mathf.SmoothStep(0f, 1f, p0 / 0.55f), h1 = Mathf.SmoothStep(0f, 1f, p1 / 0.55f);
            float v0 = Mathf.SmoothStep(0f, 1f, (p0 - 0.4f) / 0.6f), v1 = Mathf.SmoothStep(0f, 1f, (p1 - 0.4f) / 0.6f);
            float bottom = m.ledge - HangDrop - 0.05f;
            Vector3 p = m.position;
            float hk = h0 >= 1f ? 1f : (h1 - h0) / (1f - h0), vk = v0 >= 1f ? 1f : (v1 - v0) / (1f - v0);
            p.x += (l.foot.x - p.x) * hk;
            p.z += (l.foot.z - p.z) * hk;
            p.y += (bottom - p.y) * vk;
            m.position = p;
            if (p1 < 1f) return;
            m.position = new Vector3(l.foot.x, bottom, l.foot.z);
            m.flags = (m.flags & ~MotionFlags.LadderTop) | MotionFlags.Ladder;
            m.timer = 0f;
        }

        /// <summary>
        /// Climbing a roof ladder: pushing into the wall climbs, pulling away goes down (stepping off at the bottom),
        /// jump pushes off backwards, crouch lets go. With the hands at the roof's edge the fighter pulls up onto it
        /// (the ledge's pull-up).
        /// </summary>
        private static void StepLadder(ref FighterMotion m, in FighterInput input, MapCollision map, float dt, CannonSettings cfg,
            Vector3 moveDir, float mag, bool jumpPressed)
        {
            Vector3 wd = m.WallDirection;
            m.timer += dt;
            if (jumpPressed || input.Has(InputButtons.Crouch))
            {
                EndParkour(ref m);
                m.velocity = jumpPressed ? -wd * 3.5f + Vector3.up * 3f : -wd * 1.2f;
                m.cooldown = 0.5f;
                return;
            }
            float along = mag > 0.2f ? Vector3.Dot(moveDir, wd) : 0f;
            float climb = Mathf.Abs(along) < 0.3f ? 0f : Mathf.Sign(along) * cfg.ladderSpeed * Mathf.Min(1f, mag);
            m.velocity = new Vector3(0f, climb, 0f);
            m.position.y += climb * dt;
            float ground = map.GroundHeight(m.position.x, m.position.z, cfg.fighterRadius * 0.6f, m.position.y + 0.1f);
            if (m.position.y <= ground)
            {
                // Down at the foot: back on the street, a moment before it can be climbed again
                m.position.y = ground;
                m.velocity = Vector3.zero;
                EndParkour(ref m);
                m.flags |= MotionFlags.Grounded;
                m.cooldown = 0.3f;
                return;
            }
            if (m.position.y >= m.ledge - HangDrop)
            {
                // Hands on the roof's edge: the pull-up over it
                m.position.y = m.ledge - HangDrop;
                m.velocity = Vector3.zero;
                m.flags = (m.flags & ~MotionFlags.Ladder) | MotionFlags.Climbing;
                m.timer = 0f;
            }
        }

        private static void StepLedge(ref FighterMotion m, in FighterInput input, MapCollision map, float dt, CannonSettings cfg,
            Vector3 moveDir, float mag, bool jumpPressed)
        {
            Vector3 wd = m.WallDirection;
            float r = cfg.fighterRadius;
            m.velocity = Vector3.zero;
            if (m.Has(MotionFlags.Hanging))
            {
                m.timer += dt;
                float into = mag > 0.3f ? Vector3.Dot(moveDir, wd) : 0f;
                if (input.Has(InputButtons.Crouch) || (into < -0.6f && m.timer > 0.2f))
                {
                    // Let go: drop off the wall
                    EndParkour(ref m);
                    m.flags |= MotionFlags.ParkourUsed;
                    m.velocity = -wd * 2f;
                    m.cooldown = 0.45f;
                    return;
                }
                if ((jumpPressed || into > 0.6f) && m.timer > 0.15f)
                {
                    m.flags = (m.flags & ~MotionFlags.Hanging) | MotionFlags.Climbing;
                    m.timer = 0f;
                    return;
                }
                // Shimmy along the ledge while it goes on
                Vector3 tangent = new Vector3(-wd.z, 0f, wd.x);
                float side = mag > 0.3f ? Vector3.Dot(moveDir, tangent) : 0f;
                if (Mathf.Abs(side) > 0.3f)
                {
                    Vector3 next = m.position + tangent * (Mathf.Sign(side) * cfg.shimmySpeed * dt);
                    int si = map.WallBeside(next, m.wall, r, 0.3f, m.ledge - 0.6f, m.ledge - 0.05f);
                    if (si >= 0 && Mathf.Abs(map[si].max.y - m.ledge) < 0.15f && RoomOnTop(map, next, wd, map[si], m.ledge, r))
                        m.position = next;
                }
                return;
            }

            // Climbing: up to the top first, then over the edge onto it
            float total = Mathf.Max(0.1f, cfg.climbSeconds);
            float p0 = Mathf.Clamp01(m.timer / total);
            m.timer += dt;
            float p1 = Mathf.Clamp01(m.timer / total);
            float e0 = Mathf.SmoothStep(0f, 1f, p0 / 0.6f), e1 = Mathf.SmoothStep(0f, 1f, p1 / 0.6f);
            float h0 = Mathf.SmoothStep(0f, 1f, (p0 - 0.45f) / 0.55f), h1 = Mathf.SmoothStep(0f, 1f, (p1 - 0.45f) / 0.55f);
            Vector3 pos = m.position;
            pos.y = e0 >= 1f ? m.ledge : pos.y + (m.ledge - pos.y) * ((e1 - e0) / (1f - e0));
            pos += wd * ((r * 2f + 0.3f) * (h1 - h0));
            m.position = pos;
            if (p1 >= 1f)
            {
                m.position.y = m.ledge;
                EndParkour(ref m);
                m.flags &= ~MotionFlags.ParkourUsed;
                m.flags |= MotionFlags.Grounded;
                m.ledge = 0f;
            }
        }
    }

    /// <summary>
    /// A fighter's flight from the cannon (GDD "Cannon launch"): up steeply out of the barrel, a high glide over the
    /// city, and a near-vertical drop under the umbrella onto the aim point, steered up to 15 m. The arc's height over
    /// the ground covered is a rounded box (<see cref="Shape"/>), so buildings close to the pier or to the landing
    /// spot are cleared without a sky-high apex; the apex is raised until the whole arc passes over every roof on
    /// the way (owner, 2026-11-30: no flying through buildings), and steering never pushes into a wall. The fighter
    /// moves along the arc at an even pace (<see cref="arc"/>), fast out of the barrel and slowing to touchdown.
    /// </summary>
    public struct FlightPath
    {
        private const int ArcSamples = 64;

        public Vector3 start;
        /// <summary>Aim point on the ground (y unused).</summary>
        public Vector3 target;
        public Vector2 steer;
        public float progress;
        public float duration;
        public float apex;
        public bool diving;
        /// <summary>The height the arc comes down to: the steered landing spot's, eased so a roof edge is no jump.</summary>
        public float endY;
        /// <summary>How high over the landing spot the arc ends and the canopy opens (cfg.chuteHeight), and the height of the float under it (NaN until then).</summary>
        public float chute, chuteY;
        /// <summary>Arc length so far (0..1) at even shares of the ground covered; null moves evenly over the ground.</summary>
        public float[] arc;

        public Vector3 Landing(MapCollision map) => LandingAt(map, target.x + steer.x, target.z + steer.y);

        public static Vector3 LandingAt(MapCollision map, float x, float z)
        {
            Vector2 p = MapLayout.ClampToLand(new Vector2(x, z));
            return new Vector3(p.x, map.GroundHeight(p.x, p.y, 0.3f, 500f), p.y);
        }

        public static FlightPath Make(Vector3 start, Vector3 aim, CannonSettings cfg, MapCollision map)
        {
            Vector2 a = MapLayout.ClampToLand(new Vector2(aim.x, aim.z));
            float dist = Vector2.Distance(new Vector2(start.x, start.z), a);
            float far = MapLayout.Half * 2f;
            FlightPath f = new FlightPath
            {
                start = start,
                target = new Vector3(a.x, 0f, a.y),
                duration = Mathf.Lerp(cfg.flightMinSeconds, cfg.flightMaxSeconds, Mathf.Clamp01((dist - 30f) / (far - 30f))),
                // The arc stays near its apex most of the way, so a lower apex than a cannonball's
                apex = Mathf.Clamp(dist * 0.12f, 16f, 45f),
                chute = Mathf.Max(0f, cfg.chuteHeight),
                chuteY = float.NaN
            };
            f.endY = f.Landing(map).y;
            f.apex = Mathf.Max(f.apex, f.ClearApex(map));
            f.BuildArc(dist);
            return f;
        }

        /// <summary>
        /// The arc's height (share of the apex) over the share of the ground covered: a rounded box, steep at both
        /// ends and flat over the top (a superellipse, exponent 3).
        /// </summary>
        public static float Shape(float x)
        {
            float u = Mathf.Abs(2f * Mathf.Clamp01(x) - 1f);
            return Mathf.Pow(Mathf.Max(0f, 1f - u * u * u), 1f / 3f);
        }

        /// <summary>Height of the arc over a share <paramref name="x"/> of the ground covered (it ends <see cref="chute"/> over the landing spot).</summary>
        public float Height(float x) => Mathf.Lerp(start.y, endY + chute, x) + apex * Shape(x);

        /// <summary>Under the canopy: the arc is flown and the fighter floats down (<see cref="chuteY"/>).</summary>
        public bool Floating => progress >= 1f && !float.IsNaN(chuteY);

        /// <summary>Down on whatever is under the steered aim point: the flight is over.</summary>
        public bool Landed(MapCollision map) => progress >= 1f && (chute <= 0f || Floating && chuteY <= Landing(map).y + 0.01f);

        private void BuildArc(float dist)
        {
            arc = new float[ArcSamples + 1];
            float total = 0f, prev = Height(0f), dx = Mathf.Max(1f, dist) / ArcSamples;
            for (int i = 1; i <= ArcSamples; i++)
            {
                float y = Height(i / (float)ArcSamples);
                total += Mathf.Sqrt(dx * dx + (y - prev) * (y - prev));
                arc[i] = total;
                prev = y;
            }
            for (int i = 1; i <= ArcSamples; i++) arc[i] /= Mathf.Max(1e-4f, total);
        }

        /// <summary>Share of the ground covered at progress s: even along the arc, fast out of the barrel, slowing to touchdown.</summary>
        public float Across(float s)
        {
            float u = 1f - Mathf.Clamp01(s);
            float t = 1f - u * u;
            if (arc == null || arc.Length != ArcSamples + 1) return t;
            int lo = 0, hi = ArcSamples;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (arc[mid] <= t) lo = mid;
                else hi = mid;
            }
            float span = arc[hi] - arc[lo];
            return (lo + (span > 1e-6f ? Mathf.Clamp01((t - arc[lo]) / span) : 0f)) / ArcSamples;
        }

        /// <summary>Where the fighter is at progress <paramref name="s"/>, landing on whatever is under the steered aim point.</summary>
        public Vector3 At(MapCollision map, float s)
        {
            Vector3 end = Landing(map);
            // Under the canopy: straight over the steered landing spot, sinking
            if (s >= 1f && !float.IsNaN(chuteY)) return new Vector3(end.x, Mathf.Max(end.y, chuteY), end.z);
            float x = Across(s);
            Vector3 p = Vector3.Lerp(start, end, x);
            p.y = Height(x);
            return p;
        }

        public Vector3 Position(MapCollision map) => At(map, progress);

        /// <summary>The smallest apex whose arc passes 3 m over every roof between the cannon and the landing column.</summary>
        private float ClearApex(MapCollision map)
        {
            Vector3 end = Landing(map);
            float len = Mathf.Max(1f, Vector2.Distance(new Vector2(start.x, start.z), new Vector2(end.x, end.z)));
            float need = 0f;
            // Every 2 m of ground, and every half metre over the last 12 m where the drop passes close to walls;
            // the landing column itself and the cannon deck (the shot rises over the other cannons at once) are skipped
            int samples = Mathf.Clamp(Mathf.CeilToInt(len / 2f), 16, 400);
            for (int i = 1; i < samples; i++) need = Mathf.Max(need, Need(map, i / (float)samples * len, len, end));
            for (float d = 2.5f; d < 12f; d += 0.5f) need = Mathf.Max(need, Need(map, len - d, len, end));
            return Mathf.Min(need, 220f);
        }

        /// <summary>The apex needed to pass 3 m over whatever stands <paramref name="along"/> metres from the cannon.</summary>
        private float Need(MapCollision map, float along, float len, Vector3 end)
        {
            if (along < 10f || along > len - 2.5f) return 0f;
            float x = along / len;
            Vector3 p = Vector3.Lerp(start, end, x);
            float top = map.MaxTop(p.x, p.z, 1.2f);
            if (top <= 0f) return 0f;
            return (top + 3f - Mathf.Lerp(start.y, endY + chute, x)) / Mathf.Max(0.05f, Shape(x));
        }

        public void Step(Vector2 move, bool dive, float dt, CannonSettings cfg, MapCollision map)
        {
            diving |= dive;
            if (progress < 1f)
            {
                float rate = diving ? cfg.diveSpeedUp : 1f;
                progress = Mathf.Min(1f, progress + dt / Mathf.Max(0.5f, duration) * rate);
                // The arc is flown: the canopy opens where it ends, over the landing spot
                if (progress >= 1f && chute > 0f) chuteY = Position(map).y;
            }
            else if (Floating) chuteY -= (diving ? cfg.chuteDiveSpeed : cfg.chuteFallSpeed) * dt;
            if (move.sqrMagnitude > 1f) move.Normalize();
            Vector2 before = steer;
            // Under the canopy the fighter steers further and longer (owner, 2026-12-03)
            float speed = Floating ? cfg.chuteSteerSpeed : cfg.flightSteerSpeed, range = Floating ? Mathf.Max(cfg.flightSteer, cfg.chuteSteer) : cfg.flightSteer;
            steer += move * (speed * (diving ? 0.4f : 1f) * dt);
            if (steer.magnitude > range) steer = steer.normalized * range;
            if (steer != before)
            {
                // Steering never pushes the fighter into the side of a building
                Vector3 p = Position(map);
                if (map.MaxTop(p.x, p.z, 0.45f) > p.y - 0.3f) steer = before;
            }
            endY = Mathf.MoveTowards(endY, Landing(map).y, 40f * dt);
        }
    }
}
