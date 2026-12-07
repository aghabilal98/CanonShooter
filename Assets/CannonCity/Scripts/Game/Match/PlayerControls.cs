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
        /// <summary>DANCE: the next emote.</summary>
        public static bool EmoteTap;
        /// <summary>BOARD: on or off the skateboard (session 19).</summary>
        public static bool BoardTap;
        public static int SlotTap = -1;
        /// <summary>Throw button held; the landing circle moves by the drag (screen pixels since the press).</summary>
        public static bool ThrowHeld;
        public static Vector2 ThrowDrag;
        public static bool ThrowRelease;
        /// <summary>Cannon aim: a finger is down (held), screen pixels dragged since the last read, and its release.</summary>
        public static bool CannonHeld;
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
    /// on desktop, two sticks and buttons on touch. Presses are polled every frame (<see cref="Poll"/>) and kept
    /// until the next tick reads them, so a quick tap is never lost between ticks or counted twice.
    /// On foot the fighter faces where they run, turning at Invector's free-movement pace, and turns to the aim only
    /// while shooting, aiming or throwing (owner, 2026-11-30; <see cref="FacingMode"/> switches back to twin-stick).
    /// With the third-person camera the fighter faces where the camera looks and strafes, like Fortnite
    /// (<see cref="CannonSettings.lookFacing"/>, owner 2026-12-04), sprinting forwards and sideways only.
    /// Touch gets aim help and, in portrait, auto-aim at the closest visible enemy in range. Also keeps the cannon's
    /// aim point, the throw circle, and where the gun points for the crosshair, the aim line and the target highlight.
    /// </summary>
    public sealed class PlayerControls
    {
        public Vector3 CannonAim { get; private set; }
        public bool Throwing { get; private set; }
        public Vector3 ThrowTarget { get; private set; }
        /// <summary>The enemy under the aim, or locked by auto-aim or aim help (-1 none): the crosshair turns red and they are outlined.</summary>
        public int AimTarget => _lockOn >= 0 ? _lockOn : _lineTarget;
        /// <summary>Touch: aim help or auto-aim has locked <see cref="AimTarget"/> (the LOCKED marks, owner 2026-12-03).</summary>
        public bool Locked => _lockOn >= 0;
        /// <summary>True while the fighter has a gun out on foot: the crosshair and the aim line show.</summary>
        public bool Aiming { get; private set; }
        /// <summary>Where the next shot starts and ends: the first wall or fighter along the aim, within the gun's range.</summary>
        public Vector3 AimFrom { get; private set; }
        public Vector3 AimPoint { get; private set; }
        /// <summary>True while the fighter faces the aim (shooting, aiming, throwing, just after a shot, or twin-stick facing): the aim line shows.</summary>
        public bool FacingAim { get; private set; }
        public int Slot => _slot;
        /// <summary>The cannon's aim is being drawn (a press held): the path shows bright and a release fires.</summary>
        public bool CannonHeld => _cannonHeld;
        /// <summary>When a quick tap on the cannon was let go without firing (Time.time): the HUD says how to fire.</summary>
        public float CannonTapAt { get; private set; } = -99f;

        private int _slot;
        private bool _cannonHeld, _throwHeldLast, _wasInCannon, _cannonBlocked;
        private float _holdStart, _holdMoved;
        private Vector3 _throwAnchor;
        private Vector2 _lastMouse;
        private bool _crouchToggle;
        private int _lastMatch = -1;
        private float _faceYaw;
        private float _aimHoldUntil;
        private int _lockOn = -1, _lineTarget = -1;
        private float _mouseYaw;
        // Third person: the heading that sends a shot through the crosshair, and a click that only locked the pointer
        private float _lookAimYaw;
        private bool _lockClick;

        /// <summary>Third person: the mouse and the aim stick leave the camera alone (the match is over: the end card has the pointer).</summary>
        public bool LookOff { get; set; }

        // Presses seen by Poll since the last tick
        private int _slotPick = -1;
        private int _wheelSteps;
        private bool _jumpLatch, _useLatch, _reloadLatch, _healLatch, _cannonFire, _throwRelease, _emoteLatch, _boardLatch;
        /// <summary>The last emote danced (1..3): B or DANCE plays the next.</summary>
        private int _emoteLast;

        /// <summary>Every frame: reads key and button presses, moves the cannon's aim and works out the aim line.</summary>
        public void Poll(MatchClient client, FollowCamera cam, float dt)
        {
            if (client.MyIndex < 0 || client.MyIndex >= client.FighterCount) return;
            if (client.MatchNumber != _lastMatch)
            {
                _lastMatch = client.MatchNumber;
                _slot = 0;
                CannonAim = Vector3.zero;
                _cannonHeld = _wasInCannon = false;
                _crouchToggle = false;
                _faceYaw = 0f;
            }
            SnapFighter me = client.Fighters[client.MyIndex];
            bool touch = TouchControls.Active;

            if (Input.GetKeyDown(KeyCode.Alpha1)) _slotPick = 0;
            if (Input.GetKeyDown(KeyCode.Alpha2)) _slotPick = 1;
            if (Input.GetKeyDown(KeyCode.Alpha3)) _slotPick = 2;
            float wheel = Input.mouseScrollDelta.y;
            if (wheel > 0.1f) _wheelSteps--;
            if (wheel < -0.1f) _wheelSteps++;
            if (Input.GetKeyDown(KeyCode.Space)) _jumpLatch = true;
            if (Input.GetKeyDown(KeyCode.LeftControl)) _crouchToggle = !_crouchToggle;
            if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.F)) _useLatch = true;
            if (Input.GetKeyDown(KeyCode.R)) _reloadLatch = true;
            if (Input.GetKeyDown(KeyCode.H)) _healLatch = true;
            // Q was a second heal key; since session 19 it is the skateboard's
            if (Input.GetKeyDown(KeyCode.Q)) _boardLatch = true;
            if (Input.GetKeyDown(KeyCode.B)) _emoteLatch = true;
            if (!touch && Input.GetKeyUp(KeyCode.G)) _throwRelease = true;
            if (me.mode != FighterMode.Ground) _crouchToggle = false;

            if (me.mode == FighterMode.Cannon)
            {
                // A button still down from before (punching on the deck, shooting when knocked out) is no hold:
                // the aim starts with a fresh press
                if (!_wasInCannon) _cannonBlocked = true;
                CannonControls(client, cam, me, dt, touch);
            }
            else
            {
                _cannonHeld = false;
                TouchControls.CannonRelease = false;
            }
            _wasInCannon = me.mode == FighterMode.Cannon;
            if (cam.TurnsWithPlayer)
            {
                // Third person: the mouse (or the aim stick held sideways) turns the camera, on foot and on the deck;
                // the fighter aims where it looks
                if ((me.mode == FighterMode.Ground || me.mode == FighterMode.Deck) && !LookOff) Look(cam, touch, dt);
                _lookAimYaw = LookAim(client, me, cam);
                UpdateAimLine(client, me, touch ? me.yaw : _lookAimYaw);
                TrackVelocities(client, dt);
                return;
            }
            // The mouse: where a click will shoot (the fighter turns to it on the click)
            _mouseYaw = me.yaw;
            if (!touch && cam.ScreenToGround(Input.mousePosition, me.position.y + 1.25f, out Vector3 mp))
            {
                Vector3 d = mp - me.position;
                if (new Vector2(d.x, d.z).sqrMagnitude > 0.04f) _mouseYaw = FighterInput.DirectionToYaw(d);
            }
            UpdateAimLine(client, me, touch ? me.yaw : _mouseYaw);
            TrackVelocities(client, dt);
        }

        /// <summary>Builds this tick's input from the controls and the client's view of the match.</summary>
        public FighterInput Build(MatchClient client, FollowCamera cam, float dt)
        {
            FighterInput input = new FighterInput();
            if (client.MyIndex < 0 || client.MyIndex >= client.FighterCount) return input;
            SnapFighter me = client.Fighters[client.MyIndex];
            bool touch = TouchControls.Active;
            CannonSettings cfg = CannonSettings.Current;

            // The stick is on screen, the world is turned by the camera's heading (fixed on foot, turning in flight)
            Vector2 move = CameraRelative(touch ? TouchControls.Move : Keys(), cam);
            input.SetMove(move);

            switch (me.mode)
            {
                case FighterMode.Cannon:
                {
                    _lockOn = -1;
                    input.SetTarget(CannonAim);
                    input.SetYaw(FighterInput.DirectionToYaw(CannonAim - me.position));
                    if (_cannonFire) input.buttons |= InputButtons.Fire;
                    _cannonFire = false;
                    ClearLatches();
                    return input;
                }
                case FighterMode.Flying:
                    if (touch ? TouchControls.Jump || TouchControls.Crouch : Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.C) || Input.GetKey(KeyCode.LeftControl))
                        input.buttons |= InputButtons.Dive;
                    input.SetYaw(me.yaw);
                    _faceYaw = me.yaw;
                    _lockOn = -1;
                    ClearLatches();
                    return input;
            }

            // Slots: 1-3 and the wheel, or a tap on the slot icons; an empty hand takes the first gun there is
            PrivateState mine = client.Me;
            if (_slotPick >= 0) _slot = _slotPick;
            _slot = ((_slot + _wheelSteps) % 3 + 3) % 3;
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
            GunStats gun = cfg.Gun(mine.Gun(_slot).kind);
            float range = gun != null ? gun.autoAimRange : 6f;
            bool moving = move.sqrMagnitude > 0.04f;
            float moveYaw = moving ? FighterInput.DirectionToYaw(new Vector3(move.x, 0f, move.y)) : _faceYaw;
            // Third person: the aim is where the camera looks (through the crosshair), not where the pointer is
            bool look = cam != null && cam.TurnsWithPlayer;
            float aimYaw = look ? _lookAimYaw : _faceYaw;
            bool fire, aimHeld;
            int lockOn = -1;

            if (touch)
            {
                Vector2 aim = CameraRelative(TouchControls.Aim, cam);
                if (TouchControls.AimHeld && aim.sqrMagnitude > 0.04f)
                {
                    // Third person: the stick turns the camera (Poll) and the gun points along it
                    if (!look) aimYaw = FighterInput.DirectionToYaw(new Vector3(aim.x, 0f, aim.y));
                    if (cfg.aimAssist)
                    {
                        int t = FindTarget(client, me, range * 1.2f, aimYaw, 14f, cam.Cam);
                        if (t >= 0) { aimYaw = YawTo(me, client.Fighters[t], t, gun); lockOn = t; }
                    }
                    fire = aim.magnitude > 0.92f || TouchControls.FireHeld;
                    aimHeld = true;
                }
                else
                {
                    int t = cfg.autoAimPortrait && RushScreenLayout.IsPortrait || TouchControls.FireHeld ? FindTarget(client, me, range, 0f, 360f, cam.Cam) : -1;
                    if (t >= 0) { aimYaw = YawTo(me, client.Fighters[t], t, gun); lockOn = t; }
                    fire = TouchControls.FireHeld || (cfg.autoFire && t >= 0);
                    aimHeld = t >= 0;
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
                if (!look && cam.ScreenToGround(Input.mousePosition, chest.y, out Vector3 p))
                {
                    Vector3 d = p - chest;
                    if (new Vector2(d.x, d.z).sqrMagnitude > 0.04f) aimYaw = FighterInput.DirectionToYaw(d);
                }
                // The click that locked the pointer (third person) does not shoot
                fire = Input.GetMouseButton(0) && !_lockClick;
                aimHeld = Input.GetMouseButton(1) && !_lockClick;
                if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) input.buttons |= InputButtons.Sprint;
                if (Input.GetKey(KeyCode.Space) || _jumpLatch) input.buttons |= InputButtons.Jump;
                if (Input.GetKey(KeyCode.C) || _crouchToggle) input.buttons |= InputButtons.Crouch;
                if (aimHeld) input.buttons |= InputButtons.Aim;
                if (Input.GetKey(KeyCode.R) || _reloadLatch) input.buttons |= InputButtons.Reload;
                if (Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.F) || _useLatch) input.buttons |= InputButtons.Use;
                if (Input.GetKey(KeyCode.H) || _healLatch) input.buttons |= InputButtons.Heal;
            }
            // Third person, shooter style (owner, 2026-12-04: "like in fortnite"): the fighter faces where the camera
            // looks and strafes; a sprint goes forwards and sideways (the body turns to the run, FighterView), never
            // backwards: that is a backpedal
            if (look && moving && Mathf.Abs(Mathf.DeltaAngle(cam.Yaw, moveYaw)) > cfg.lookSprintAngle) input.buttons &= ~InputButtons.Sprint;

            // Throwable (frag, smoke or sticky): hold to place the landing circle, let go to throw (sent for one tick)
            bool throwHeld = touch ? TouchControls.ThrowHeld : Input.GetKey(KeyCode.G);
            if (throwHeld && mine.throwables > 0 && me.mode == FighterMode.Ground)
            {
                if (!_throwHeldLast) _throwAnchor = me.position + FighterInput.YawToDirection(aimYaw) * 10f;
                Vector3 t;
                if (touch)
                {
                    Vector2 drag = CameraRelative(TouchControls.ThrowDrag * cam.MetresPerPixel * 1.4f, cam);
                    t = _throwAnchor + new Vector3(drag.x, 0f, drag.y);
                }
                else if (look)
                {
                    // Third person: where the middle of the screen meets the ground, or as far as a throw goes ahead
                    Vector2 middle = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                    t = cam.ScreenToGround(middle, me.position.y, out Vector3 g) ? g : me.position + FighterInput.YawToDirection(cam.Yaw) * cfg.throwRange;
                }
                else t = cam.ScreenToGround(Input.mousePosition, me.position.y, out Vector3 g) ? g : _throwAnchor;
                Vector3 flat = t - me.position;
                flat.y = 0f;
                if (flat.magnitude > cfg.throwRange) flat = flat.normalized * cfg.throwRange;
                ThrowTarget = me.position + flat;
                aimYaw = FighterInput.DirectionToYaw(flat);
                Throwing = true;
                fire = false;
            }
            else
            {
                bool release = touch ? TouchControls.Take(ref TouchControls.ThrowRelease) : _throwRelease || _throwHeldLast;
                if (Throwing && release)
                {
                    input.buttons |= InputButtons.Throw;
                    input.SetTarget(ThrowTarget);
                }
                Throwing = false;
            }
            _throwHeldLast = throwHeld;

            if (fire)
            {
                input.buttons |= InputButtons.Fire;
                // Shooting lowers nothing: the trigger wins over sprint, which would lower the gun (GDD)
                input.buttons &= ~InputButtons.Sprint;
                _aimHoldUntil = Time.time + cfg.aimHoldSeconds;
            }
            // Emotes (session 14): B, or DANCE on touch, dances the next of the three (sent for one tick)
            if (TouchControls.Take(ref TouchControls.EmoteTap) | _emoteLatch)
            {
                _emoteLast = _emoteLast % 3 + 1;
                input.SetEmote(_emoteLast);
            }
            // The skateboard (session 19): Q, or BOARD on touch, gets on or off (sent for one tick; the motor wants a fresh press)
            if (TouchControls.Take(ref TouchControls.BoardTap) | _boardLatch) input.buttons |= InputButtons.Board;

            // Facing: the aim while shooting, aiming or throwing (and a moment after a shot), else where they run
            FacingMode facing = look ? cfg.lookFacing : cfg.facing;
            bool faceAim = facing == FacingMode.Aim || fire || aimHeld || Throwing || Time.time < _aimHoldUntil;
            FacingAim = faceAim;
            if (faceAim) _faceYaw = aimYaw;
            else if (moving) _faceYaw = Mathf.MoveTowardsAngle(_faceYaw, moveYaw, cfg.turnSpeed * dt);
            input.SetYaw(_faceYaw);
            _lockOn = lockOn;
            ClearLatches();
            return input;
        }

        /// <summary>
        /// Third person: turns the camera. Desktop: the mouse (degrees per unit, <see cref="CannonSettings.lookSensitivity"/>),
        /// up and down within <see cref="CannonSettings.lookPitch"/>. Touch: the aim stick held sideways turns it at a
        /// rate (<see cref="CannonSettings.lookStickSpeed"/>, gentle near the middle); pushed to the edge it still fires.
        /// </summary>
        private static void Look(FollowCamera cam, bool touch, float dt)
        {
            CannonSettings cfg = CannonSettings.Current;
            if (touch)
            {
                if (!TouchControls.AimHeld) return;
                float x = TouchControls.Aim.x, k = Mathf.Clamp01((Mathf.Abs(x) - 0.1f) / 0.9f);
                cam.Look(Mathf.Sign(x) * k * k * cfg.lookStickSpeed * dt, 0f);
                return;
            }
            cam.Look(Input.GetAxisRaw("Mouse X") * cfg.lookSensitivity.x, -Input.GetAxisRaw("Mouse Y") * cfg.lookSensitivity.y);
        }

        /// <summary>
        /// Third person: the heading that sends a shot through the middle of the screen. The camera stands out at the
        /// shoulder, so its line of sight runs beside the fighter's: the fighter aims at the first wall or enemy on the
        /// camera's line within the gun's reach (at least 4 m out), so the shot crosses the crosshair there. Aim is flat
        /// with automatic height (the rules), so only the heading counts.
        /// </summary>
        private static float LookAim(MatchClient client, SnapFighter me, FollowCamera cam)
        {
            CannonSettings cfg = CannonSettings.Current;
            float yaw = cam.Yaw;
            GunStats gun = cfg.Gun(me.gun);
            if (gun == null) return yaw;
            Vector3 dir = FighterInput.YawToDirection(yaw), eye = cam.Cam.transform.position;
            float chest = me.position.y + Fighter.ChestHeight(me.Has(SnapFlags.Crouched));
            // The camera's line at chest height, from abreast of the fighter
            Vector3 line = new Vector3(eye.x, chest, eye.z);
            line += dir * Vector3.Dot(new Vector3(me.position.x - eye.x, 0f, me.position.z - eye.z), dir);
            float reach = gun.range * Mathf.Max(1f, cfg.bulletReach);
            if (client.Map.collision.Raycast(line, dir, reach, SolidFlags.Shots, out RayHit hit)) reach = hit.distance;
            for (int i = 0; i < client.FighterCount; i++)
            {
                if (i == client.MyIndex) continue;
                SnapFighter o = client.Fighters[i];
                if (o.mode != FighterMode.Ground) continue;
                Vector3 d = o.position - line;
                d.y = 0f;
                float along = Vector3.Dot(d, dir);
                if (along <= 1f || along > reach) continue;
                if ((d - dir * along).sqrMagnitude > 0.55f * 0.55f) continue;
                reach = along;
            }
            Vector3 to = line + dir * Mathf.Max(4f, reach) - me.position;
            return new Vector2(to.x, to.z).sqrMagnitude > 0.01f ? FighterInput.DirectionToYaw(to) : yaw;
        }

        /// <summary>
        /// Third person on desktop: the pointer is locked while <paramref name="want"/> (on foot in a match), so the
        /// mouse turns the camera without leaving the window, and freed otherwise (menus, the deck, the cannon's drag,
        /// the results card, a break, the tab in the background). Browsers lock it only on a user's click, so a click
        /// locks it again, and that click does not shoot.
        /// </summary>
        public void UpdatePointer(bool want)
        {
            if (!want || TouchControls.Active)
            {
                if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
                _lockClick = false;
                return;
            }
            if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1))
            {
                if (Cursor.lockState != CursorLockMode.Locked) _lockClick = true;
                Cursor.lockState = CursorLockMode.Locked;
            }
            if (_lockClick && !Input.GetMouseButton(0) && !Input.GetMouseButton(1)) _lockClick = false;
        }

        private void ClearLatches()
        {
            _slotPick = -1;
            _wheelSteps = 0;
            _jumpLatch = _useLatch = _reloadLatch = _healLatch = _throwRelease = _emoteLatch = _boardLatch = false;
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

        /// <summary>A stick or key direction on screen turned into the world by the camera's heading.</summary>
        private static Vector2 CameraRelative(Vector2 v, FollowCamera cam)
        {
            float yaw = cam != null ? cam.Yaw : 0f;
            if (Mathf.Abs(yaw) < 0.01f || v == Vector2.zero) return v;
            Vector3 w = Quaternion.Euler(0f, yaw, 0f) * new Vector3(v.x, 0f, v.y);
            return new Vector2(w.x, w.z);
        }

        /// <summary>
        /// The cannon (owner, 2026-12-02: hold, aim, release): press and hold (the mouse, a finger, or Space), drag to
        /// draw the flight, let go to fire. A quick tap does not fire (<see cref="CannonTapAt"/>). The keys move the
        /// aim too. Behind the cannon or framed, sideways turns the barrel and up and down sets the distance;
        /// overhead, the drag moves the ring.
        /// </summary>
        private void CannonControls(MatchClient client, FollowCamera cam, SnapFighter me, float dt, bool touch)
        {
            CannonSettings cfg = CannonSettings.Current;
            int k = me.cannon % MapLayout.CannonCount;
            Vector3 cannon = MapLayout.Map1.cannons[k];
            // A fixed-direction cannon starts along its own line (session 18)
            if (CannonAim == Vector3.zero)
                CannonAim = cfg.cannonFixedDirections ? MatchSim.CannonLane(MapLayout.Map1, k, cannon + MatchSim.CannonHeading(MapLayout.Map1, k, cfg) * 190f, cfg)
                    : new Vector3(Mathf.Clamp(cannon.x * 3f, -150f, 150f), 0f, -60f);
            float px = 1000f / Mathf.Max(400f, Screen.height);
            Vector2 drag = Vector2.zero;
            bool held, released;
            if (touch)
            {
                drag = TouchControls.CannonDrag * 1.3f;
                TouchControls.CannonDrag = Vector2.zero;
                held = TouchControls.CannonHeld;
                released = TouchControls.Take(ref TouchControls.CannonRelease);
            }
            else
            {
                Vector2 mouse = Input.mousePosition;
                bool mouseHeld = Input.GetMouseButton(0), keyHeld = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.Return);
                if (mouseHeld && _cannonHeld && !Input.GetMouseButtonDown(0)) drag = (mouse - _lastMouse) * 1.3f;
                held = mouseHeld || keyHeld;
                released = _cannonHeld && !held;
                _lastMouse = mouse;
            }
            if (_cannonBlocked)
            {
                if (!held) _cannonBlocked = false;
                held = released = false;
                drag = Vector2.zero;
            }
            if (held && !_cannonHeld)
            {
                _holdStart = Time.time;
                _holdMoved = 0f;
            }
            if (held) _holdMoved += drag.magnitude * px / 1.3f;
            bool fire = false;
            if (released)
            {
                // A tap is not a shot: the hold has to last, or the drag has to have aimed. On the deck (waiting for
                // the others to climb in) the cannons do not fire yet
                if (client.Phase != MatchPhase.Lobby && (Time.time - _holdStart >= cfg.cannonMinHold || _holdMoved >= cfg.cannonTapPixels)) fire = true;
                else CannonTapAt = Time.time;
            }
            _cannonHeld = held;
            Vector2 keys = Keys();
            Vector3 aim = CannonAim;
            if (cfg.cannonCamera != CannonCameraMode.Overhead)
            {
                // Turn about the cannon and push the ring out or in, so dragging feels like aiming the barrel
                Vector3 rel = aim - cannon;
                rel.y = 0f;
                float yaw = FighterInput.DirectionToYaw(rel), dist = rel.magnitude;
                yaw += drag.x * 0.11f * px + keys.x * 55f * dt;
                // In proportion to the distance, as the framed view pulls back with it: fine near, quick far
                dist = dist * Mathf.Exp(drag.y * 0.004f * px) + keys.y * 140f * dt;
                dist = Mathf.Clamp(dist, 25f, MapLayout.Half * 2.4f);
                aim = cannon + FighterInput.YawToDirection(yaw) * dist;
            }
            else aim += new Vector3(drag.x, 0f, drag.y) * cam.MetresPerPixel + new Vector3(keys.x, 0f, keys.y) * (90f * dt);
            // The cannon's own line, as the rules fire it (MatchSim.CannonLane), then onto the land
            aim = MatchSim.CannonLane(MapLayout.Map1, k, aim, cfg);
            Vector2 land = MapLayout.ClampToLand(new Vector2(aim.x, aim.z));
            CannonAim = new Vector3(land.x, 0f, land.y);
            if (fire) _cannonFire = true;
        }

        /// <summary>Where the gun points: the first wall or enemy along the aim within the gun's range, and who that enemy is.</summary>
        private void UpdateAimLine(MatchClient client, SnapFighter me, float yaw)
        {
            CannonSettings cfg = CannonSettings.Current;
            GunStats gun = cfg.Gun(me.gun);
            Aiming = me.mode == FighterMode.Ground && gun != null && !Throwing &&
                     !me.Has(SnapFlags.Hanging | SnapFlags.Climbing | SnapFlags.WallClimb | SnapFlags.Ladder | SnapFlags.Sprinting);
            Vector3 dir = FighterInput.YawToDirection(yaw);
            Vector3 from = me.position + Vector3.up * Fighter.ChestHeight(me.Has(SnapFlags.Crouched)) + dir * 0.55f;
            float reach = gun != null ? gun.range * Mathf.Max(1f, cfg.bulletReach) : cfg.punchRange + 4f;
            if (client.Map.collision.Raycast(from, dir, reach, SolidFlags.Shots, out RayHit hit)) reach = hit.distance;
            // The crosshair stays up while running, sprinting or unarmed (owner, 2026-12-01), so the point moves on
            AimFrom = from;
            AimPoint = from + dir * reach;
            if (!Aiming)
            {
                _lineTarget = -1;
                return;
            }
            int target = -1;
            for (int i = 0; i < client.FighterCount; i++)
            {
                if (i == client.MyIndex) continue;
                SnapFighter o = client.Fighters[i];
                if (o.mode != FighterMode.Ground) continue;
                Vector3 d = o.position - me.position;
                d.y = 0f;
                float along = Vector3.Dot(d, dir);
                if (along <= 0f || along > reach) continue;
                if ((d - dir * along).sqrMagnitude > 0.55f * 0.55f) continue;
                reach = along;
                target = i;
            }
            AimFrom = from;
            AimPoint = from + dir * reach;
            _lineTarget = target;
        }

        private Vector3[] _seenAt = new Vector3[0], _seenVel = new Vector3[0];

        /// <summary>The others' drawn velocities, so auto-aim can lead a runner (bullets take time to arrive).</summary>
        private void TrackVelocities(MatchClient client, float dt)
        {
            int n = client.FighterCount;
            if (_seenAt.Length != n)
            {
                _seenAt = new Vector3[n];
                _seenVel = new Vector3[n];
                for (int i = 0; i < n; i++) _seenAt[i] = client.Fighters[i].position;
                return;
            }
            if (dt <= 0f) return;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = client.Fighters[i].position;
                Vector3 v = (p - _seenAt[i]) / dt;
                _seenVel[i] = v.sqrMagnitude > 400f ? Vector3.zero : Vector3.Lerp(_seenVel[i], v, 1f - Mathf.Exp(-dt * 10f));
                _seenAt[i] = p;
            }
        }

        /// <summary>The heading to a target, led by the bullet's travel time when the gun's bullets fly.</summary>
        private float YawTo(SnapFighter me, SnapFighter t, int index, GunStats gun)
        {
            Vector3 to = t.position - me.position;
            if (gun != null && gun.bulletSpeed > 0f && index >= 0 && index < _seenVel.Length)
            {
                float time = new Vector2(to.x, to.z).magnitude / gun.bulletSpeed;
                Vector3 v = _seenVel[index];
                to += new Vector3(v.x, 0f, v.z) * time;
            }
            return FighterInput.DirectionToYaw(to);
        }

        /// <summary>
        /// The closest living enemy within <paramref name="range"/> and <paramref name="cone"/> degrees of
        /// <paramref name="yaw"/> that the fighter can see (the map's own sight rays) and that is on the screen
        /// (nobody is locked on to from off screen), or -1.
        /// </summary>
        private static int FindTarget(MatchClient client, SnapFighter me, float range, float yaw, float cone, Camera view)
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
                if (view != null)
                {
                    Vector3 v = view.WorldToViewportPoint(o.position + Vector3.up * 1.2f);
                    if (v.z <= 0f || v.x < 0.03f || v.x > 0.97f || v.y < 0.03f || v.y > 0.97f) continue;
                }
                if (!client.Map.collision.LineClear(eye, o.position + Vector3.up * 1.2f, SolidFlags.Sight)) continue;
                float score = dist + (cone < 360f ? off * 0.3f : 0f);
                if (score < bestScore) { bestScore = score; best = i; }
            }
            return best;
        }
    }
}
