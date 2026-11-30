using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// What the on-screen controls report (the UI assembly writes it, the game reads it: the game never references
    /// the UI). Sticks are -1..1; the one-shot fields are cleared once read.
    /// </summary>
    public static class TouchControls
    {
        /// <summary>True while touch controls are on screen (a touch was seen this session).</summary>
        public static bool Active;
        public static Vector2 Move;
        public static Vector2 Aim;
        public static bool AimHeld;
        public static bool FireHeld;
        public static bool Jump, Crouch, Scope;
        public static bool ReloadTap, HealTap, UseTap;
        public static int SlotTap = -1;
        /// <summary>Throw button held; the landing circle moves by the drag (screen pixels since the press).</summary>
        public static bool ThrowHeld;
        public static Vector2 ThrowDrag;
        public static bool ThrowRelease;
        /// <summary>Cannon aim: screen pixels dragged since the last read, and a release that fires.</summary>
        public static Vector2 CannonDrag;
        public static bool CannonRelease;

        public static bool Take(ref bool flag)
        {
            bool v = flag;
            flag = false;
            return v;
        }
    }

    /// <summary>
    /// Turns the player's controls into one <see cref="FighterInput"/> per tick (GDD "Controls"): WASD and the mouse
    /// on desktop, two sticks and buttons on touch. Touch gets aim help (snap to an enemy near the stick's
    /// direction) and, in portrait, auto-aim at the closest visible enemy in range (owner: on by default). Also
    /// keeps the cannon's aim point and the throw circle the views draw.
    /// </summary>
    public sealed class PlayerControls
    {
        public Vector3 CannonAim { get; private set; }
        public bool Throwing { get; private set; }
        public Vector3 ThrowTarget { get; private set; }
        /// <summary>The enemy auto-aim or aim help is locked on (-1 none), for the HUD's marker.</summary>
        public int AimTarget { get; private set; } = -1;
        public int Slot => _slot;

        private int _slot;
        private bool _cannonHeld, _throwHeldLast;
        private Vector3 _throwAnchor;
        private Vector2 _lastMouse;
        private bool _crouchToggle;
        private int _lastMatch = -1;

        /// <summary>Builds this tick's input from the controls and the client's view of the match.</summary>
        public FighterInput Build(MatchClient client, FollowCamera cam, float dt)
        {
            FighterInput input = new FighterInput();
            if (client.MyIndex < 0 || client.MyIndex >= client.FighterCount) return input;
            if (client.MatchNumber != _lastMatch)
            {
                _lastMatch = client.MatchNumber;
                _slot = 0;
                CannonAim = Vector3.zero;
                _cannonHeld = false;
            }
            SnapFighter me = client.Fighters[client.MyIndex];
            bool touch = TouchControls.Active;
            CannonSettings cfg = CannonSettings.Current;

            Vector2 move = touch ? TouchControls.Move : Keys();
            input.SetMove(move);

            switch (me.mode)
            {
                case FighterMode.Cannon:
                    CannonControls(ref input, client, cam, me, dt, touch);
                    return input;
                case FighterMode.Flying:
                    if (touch ? TouchControls.Jump || TouchControls.Crouch : Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.C) || Input.GetKey(KeyCode.LeftControl))
                        input.buttons |= InputButtons.Dive;
                    input.SetYaw(me.yaw);
                    return input;
            }

            // Slots: 1-3 and the wheel, or a tap on the slot icons; an empty hand takes the first gun there is
            PrivateState mine = client.Me;
            if (Input.GetKeyDown(KeyCode.Alpha1)) _slot = 0;
            if (Input.GetKeyDown(KeyCode.Alpha2)) _slot = 1;
            if (Input.GetKeyDown(KeyCode.Alpha3)) _slot = 2;
            float wheel = Input.mouseScrollDelta.y;
            if (wheel > 0.1f) _slot = (_slot + 2) % 3;
            if (wheel < -0.1f) _slot = (_slot + 1) % 3;
            if (TouchControls.SlotTap >= 0)
            {
                _slot = Mathf.Clamp(TouchControls.SlotTap, 0, 2);
                TouchControls.SlotTap = -1;
            }
            if (mine.Gun(_slot).kind == GunKind.None)
                for (int i = 0; i < 3; i++)
                    if (mine.Gun(i).kind != GunKind.None) { _slot = i; break; }
            input.slot = (byte)_slot;

            Vector3 chest = me.position + Vector3.up * 1.25f;
            float yaw = me.yaw;
            bool fire;
            AimTarget = -1;
            GunStats gun = cfg.Gun(mine.Gun(_slot).kind);
            float range = gun != null ? gun.autoAimRange : 6f;

            if (touch)
            {
                Vector2 aim = TouchControls.Aim;
                if (TouchControls.AimHeld && aim.sqrMagnitude > 0.04f)
                {
                    yaw = FighterInput.DirectionToYaw(new Vector3(aim.x, 0f, aim.y));
                    if (cfg.aimAssist)
                    {
                        int t = FindTarget(client, me, range * 1.2f, yaw, 14f);
                        if (t >= 0) { yaw = YawTo(me, client.Fighters[t]); AimTarget = t; }
                    }
                    fire = aim.magnitude > 0.92f || TouchControls.FireHeld;
                }
                else
                {
                    int t = cfg.autoAimPortrait && RushScreenLayout.IsPortrait || TouchControls.FireHeld ? FindTarget(client, me, range, 0f, 360f) : -1;
                    if (t >= 0) { yaw = YawTo(me, client.Fighters[t]); AimTarget = t; }
                    else if (move.sqrMagnitude > 0.04f) yaw = FighterInput.DirectionToYaw(new Vector3(move.x, 0f, move.y));
                    fire = TouchControls.FireHeld || (cfg.autoFire && t >= 0);
                }
                if (move.magnitude > 0.95f && !fire) input.buttons |= InputButtons.Sprint;
                if (TouchControls.Jump) input.buttons |= InputButtons.Jump;
                if (TouchControls.Crouch) input.buttons |= InputButtons.Crouch;
                if (TouchControls.Scope) input.buttons |= InputButtons.Aim;
                if (TouchControls.Take(ref TouchControls.ReloadTap)) input.buttons |= InputButtons.Reload;
                if (TouchControls.Take(ref TouchControls.HealTap)) input.buttons |= InputButtons.Heal;
                if (TouchControls.Take(ref TouchControls.UseTap)) input.buttons |= InputButtons.Use;
            }
            else
            {
                if (cam.ScreenToGround(Input.mousePosition, chest.y, out Vector3 p))
                {
                    Vector3 d = p - chest;
                    if (new Vector2(d.x, d.z).sqrMagnitude > 0.04f) yaw = FighterInput.DirectionToYaw(d);
                }
                fire = Input.GetMouseButton(0);
                if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) input.buttons |= InputButtons.Sprint;
                if (Input.GetKey(KeyCode.Space)) input.buttons |= InputButtons.Jump;
                if (Input.GetKeyDown(KeyCode.LeftControl)) _crouchToggle = !_crouchToggle;
                if (Input.GetKey(KeyCode.C) || _crouchToggle) input.buttons |= InputButtons.Crouch;
                if (Input.GetMouseButton(1)) input.buttons |= InputButtons.Aim;
                if (Input.GetKey(KeyCode.R)) input.buttons |= InputButtons.Reload;
                if (Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.F)) input.buttons |= InputButtons.Use;
                if (Input.GetKey(KeyCode.H) || Input.GetKey(KeyCode.Q)) input.buttons |= InputButtons.Heal;
            }

            // Grenade: hold to place the landing circle, let go to throw (sent for one tick)
            bool throwHeld = touch ? TouchControls.ThrowHeld : Input.GetKey(KeyCode.G);
            if (throwHeld && mine.grenades > 0 && me.mode == FighterMode.Ground)
            {
                if (!_throwHeldLast) _throwAnchor = me.position + FighterInput.YawToDirection(yaw) * 10f;
                Vector3 t;
                if (touch)
                {
                    Vector2 drag = TouchControls.ThrowDrag * cam.MetresPerPixel * 1.4f;
                    t = _throwAnchor + new Vector3(drag.x, 0f, drag.y);
                }
                else t = cam.ScreenToGround(Input.mousePosition, me.position.y, out Vector3 g) ? g : _throwAnchor;
                Vector3 flat = t - me.position;
                flat.y = 0f;
                if (flat.magnitude > cfg.throwRange) flat = flat.normalized * cfg.throwRange;
                ThrowTarget = me.position + flat;
                yaw = FighterInput.DirectionToYaw(flat);
                Throwing = true;
                fire = false;
            }
            else
            {
                bool release = touch ? TouchControls.Take(ref TouchControls.ThrowRelease) : _throwHeldLast;
                if (Throwing && release)
                {
                    input.buttons |= InputButtons.Throw;
                    input.SetTarget(ThrowTarget);
                }
                Throwing = false;
            }
            _throwHeldLast = throwHeld;

            if (fire) input.buttons |= InputButtons.Fire;
            // Sprinting lowers the gun (GDD), so the fighter faces where they run
            if (!fire && !Throwing && input.Has(InputButtons.Sprint) && move.sqrMagnitude > 0.04f)
                yaw = FighterInput.DirectionToYaw(new Vector3(move.x, 0f, move.y));
            input.SetYaw(yaw);
            return input;
        }

        private static Vector2 Keys()
        {
            Vector2 m = Vector2.zero;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) m.y += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) m.y -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) m.x += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) m.x -= 1f;
            return m.sqrMagnitude > 1f ? m.normalized : m;
        }

        /// <summary>
        /// The cannon (GDD): drag or hold the mouse and move to place the landing ring (relative aim), let go to fire;
        /// keys move the ring too and Space fires.
        /// </summary>
        private void CannonControls(ref FighterInput input, MatchClient client, FollowCamera cam, SnapFighter me, float dt, bool touch)
        {
            if (CannonAim == Vector3.zero) CannonAim = new Vector3(Mathf.Clamp(me.position.x * 3f, -150f, 150f), 0f, -60f);
            Vector3 aim = CannonAim;
            Vector2 keys = Keys();
            aim += new Vector3(keys.x, 0f, keys.y) * (90f * dt);
            bool fire = false;
            float mpp = cam.MetresPerPixel;
            if (touch)
            {
                Vector2 drag = TouchControls.CannonDrag;
                TouchControls.CannonDrag = Vector2.zero;
                aim += new Vector3(drag.x, 0f, drag.y) * mpp * 1.3f;
                fire = TouchControls.Take(ref TouchControls.CannonRelease);
            }
            else
            {
                Vector2 mouse = Input.mousePosition;
                if (Input.GetMouseButton(0))
                {
                    if (_cannonHeld)
                    {
                        Vector2 d = mouse - _lastMouse;
                        aim += new Vector3(d.x, 0f, d.y) * mpp * 1.3f;
                    }
                    _cannonHeld = true;
                }
                else if (_cannonHeld)
                {
                    _cannonHeld = false;
                    fire = true;
                }
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) fire = true;
                _lastMouse = mouse;
            }
            Vector2 land = MapLayout.ClampToLand(new Vector2(aim.x, aim.z));
            CannonAim = new Vector3(land.x, 0f, land.y);
            input.SetTarget(CannonAim);
            input.SetYaw(FighterInput.DirectionToYaw(CannonAim - me.position));
            if (fire) input.buttons |= InputButtons.Fire;
        }

        public bool CannonHeld => _cannonHeld;

        private static float YawTo(SnapFighter me, SnapFighter t) => FighterInput.DirectionToYaw(t.position - me.position);

        /// <summary>
        /// The closest living enemy within <paramref name="range"/> and <paramref name="cone"/> degrees of
        /// <paramref name="yaw"/> that the fighter can see (the map's own sight rays), or -1.
        /// </summary>
        private static int FindTarget(MatchClient client, SnapFighter me, float range, float yaw, float cone)
        {
            int best = -1;
            float bestScore = float.MaxValue;
            Vector3 eye = me.position + Vector3.up * 1.4f;
            for (int i = 0; i < client.FighterCount; i++)
            {
                if (i == client.MyIndex) continue;
                SnapFighter o = client.Fighters[i];
                if (o.mode != FighterMode.Ground) continue;
                Vector3 d = o.position - me.position;
                float dist = new Vector2(d.x, d.z).magnitude;
                if (dist > range || dist < 0.1f) continue;
                float off = Mathf.Abs(Mathf.DeltaAngle(yaw, FighterInput.DirectionToYaw(d)));
                if (cone < 360f && off > cone) continue;
                if (!client.Map.collision.LineClear(eye, o.position + Vector3.up * 1.2f, SolidFlags.Sight)) continue;
                float score = dist + (cone < 360f ? off * 0.3f : 0f);
                if (score < bestScore) { bestScore = score; best = i; }
            }
            return best;
        }
    }
}
