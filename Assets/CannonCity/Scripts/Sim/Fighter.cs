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
        public int grenades, bandages, medkits;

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

        public int cannon;
        public FlightPath flight;
        public bool launched;

        public int knockouts;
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

        public int FreeSlot()
        {
            for (int i = 0; i < Slots; i++)
                if (guns[i].kind == GunKind.None) return i;
            return -1;
        }
    }

    /// <summary>
    /// Walking, running, crouching, jumping and falling against the map's solids. Shared by the authority and the
    /// predicting client, so both move a fighter the same way for the same inputs.
    /// </summary>
    public static class FighterMotor
    {
        public static void Step(ref FighterMotion m, in FighterInput input, MapCollision map, float dt, CannonSettings cfg,
            bool canSprint, bool canJump, float speedScale = 1f)
        {
            bool grounded = m.Has(MotionFlags.Grounded);
            bool flung = m.Has(MotionFlags.Flung);
            Vector2 move = input.Move;
            float mag = Mathf.Min(1f, move.magnitude);

            bool crouch = input.Has(InputButtons.Crouch) && grounded && !flung;
            m.Set(MotionFlags.Crouched, crouch);
            bool sprint = !crouch && canSprint && input.Has(InputButtons.Sprint) && mag > 0.5f;
            m.Set(MotionFlags.Sprinting, sprint);

            if (!flung)
            {
                float top = crouch ? cfg.crouchSpeed : sprint ? cfg.sprintSpeed : cfg.runSpeed;
                // A stick pushed only part way walks; past halfway it runs
                float speed = mag < 0.55f ? cfg.walkSpeed * (mag / 0.55f) : (crouch ? cfg.crouchSpeed : top);
                speed *= speedScale;
                Vector3 want = mag > 0.05f ? new Vector3(move.x, 0f, move.y) / mag * speed : Vector3.zero;
                Vector3 hv = new Vector3(m.velocity.x, 0f, m.velocity.z);
                hv = Vector3.MoveTowards(hv, want, (grounded ? 48f : 14f) * dt);
                m.velocity.x = hv.x;
                m.velocity.z = hv.z;
            }

            bool jump = input.Has(InputButtons.Jump);
            if (jump && !m.Has(MotionFlags.JumpHeld) && grounded && canJump && !flung && !crouch)
            {
                m.velocity.y = Mathf.Sqrt(2f * cfg.gravity * cfg.jumpHeight);
                grounded = false;
            }
            m.Set(MotionFlags.JumpHeld, jump);

            m.velocity.y -= cfg.gravity * dt;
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

            m.Set(MotionFlags.Grounded, grounded);
            m.position = p;
        }
    }

    /// <summary>A fighter's flight from the cannon (GDD "Cannon launch"): an arc to the aim point, steered up to 15 m.</summary>
    public struct FlightPath
    {
        public Vector3 start;
        /// <summary>Aim point on the ground (y unused).</summary>
        public Vector3 target;
        public Vector2 steer;
        public float progress;
        public float duration;
        public float apex;
        public bool diving;

        public Vector3 Landing(MapCollision map) => LandingAt(map, target.x + steer.x, target.z + steer.y);

        public static Vector3 LandingAt(MapCollision map, float x, float z)
        {
            Vector2 p = MapLayout.ClampToLand(new Vector2(x, z));
            return new Vector3(p.x, map.GroundHeight(p.x, p.y, 0.3f, 500f), p.y);
        }

        public static FlightPath Make(Vector3 start, Vector3 aim, CannonSettings cfg)
        {
            Vector2 a = MapLayout.ClampToLand(new Vector2(aim.x, aim.z));
            float dist = Vector2.Distance(new Vector2(start.x, start.z), a);
            float far = MapLayout.Half * 2f;
            return new FlightPath
            {
                start = start,
                target = new Vector3(a.x, 0f, a.y),
                duration = Mathf.Lerp(cfg.flightMinSeconds, cfg.flightMaxSeconds, Mathf.Clamp01((dist - 30f) / (far - 30f))),
                apex = Mathf.Clamp(dist * 0.22f, 18f, 70f)
            };
        }

        /// <summary>Where the fighter is at the current progress, landing on whatever is under the steered aim point.</summary>
        public Vector3 Position(MapCollision map)
        {
            Vector3 end = Landing(map);
            float s = Mathf.Clamp01(progress);
            Vector3 p = Vector3.Lerp(start, end, s);
            p.y += apex * 4f * s * (1f - s);
            return p;
        }

        public void Step(Vector2 move, bool dive, float dt, CannonSettings cfg)
        {
            diving |= dive;
            float rate = diving ? cfg.diveSpeedUp : 1f;
            progress += dt / Mathf.Max(0.5f, duration) * rate;
            if (move.sqrMagnitude > 1f) move.Normalize();
            steer += move * (cfg.flightSteerSpeed * (diving ? 0.4f : 1f) * dt);
            if (steer.magnitude > cfg.flightSteer) steer = steer.normalized * cfg.flightSteer;
        }
    }
}
