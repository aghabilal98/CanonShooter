using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// The match camera. On foot: the high three-quarter view of the GDD, close (owner, 2026-11-30: close whenever
    /// the player is in control), on a fixed heading with the fighter a little below the centre and the view leading
    /// towards the aim. In the cannon: far, from behind the barrel looking out at the landing ring (or high over the
    /// ring, <see cref="CannonCameraMode"/>). In flight: a chase camera close behind the fighter that turns with the
    /// flight and looks down on the landing as they drop (or the old high view, <see cref="FlightCameraMode"/>), then
    /// swings down into the follow view on touchdown. Mode changes blend; buildings in front of the followed
    /// fighter get a see-through hole (the toon and city shaders' _CCSeeThrough).
    /// On foot there are several cameras to try (<see cref="ViewMode"/>, the settings' <see cref="CameraRig"/>s:
    /// close, brawl, top down, isometric), and <see cref="ScreenOutline"/> tells the authority what the screen shows,
    /// so bots shoot the player only from inside it (fair sight).
    /// The third-person camera (<see cref="ViewMode.ThirdPerson"/>) turns with the player instead (<see cref="Look"/>,
    /// <see cref="FollowBehind"/>), on a spring arm that keeps it in front of walls.
    /// </summary>
    public sealed class FollowCamera : MonoBehaviour
    {
        public enum Mode { Follow, Cannon, Flight, Spectate, Menu }

        private static readonly int SeeThroughId = Shader.PropertyToID("_CCSeeThrough");

        private const string ViewKey = "CannonCity_View";

        public Camera Cam { get; private set; }
        /// <summary>What the view is about (the followed fighter, the cannon's landing spot): pickups and name tags are drawn near it.</summary>
        public Vector3 Focus => _focus;
        /// <summary>The heading the controls are turned by (degrees): the on-foot camera's (0, the street grid, or 45 isometric), the flight's heading in a chase.</summary>
        public float Yaw { get; private set; }
        public Mode Current => _mode;
        /// <summary>How far the camera is from what it looks at (the clip planes and the haze follow it).</summary>
        public float FocusDistance { get; private set; }
        /// <summary>The on-foot camera (owner, 2026-12-01: modes to try out). <see cref="NextView"/> cycles them; the choice is kept.</summary>
        public ViewMode View { get; private set; }
        public CameraRig Rig => CannonSettings.Current.Rig(View);
        /// <summary>
        /// True while the on-foot camera turns with the player (third person, <see cref="CameraRig.followsAim"/>): the
        /// mouse or the aim stick turns it (<see cref="Look"/>), the fighter aims where it looks, the crosshair sits in
        /// the middle of the screen.
        /// </summary>
        public bool TurnsWithPlayer => Rig.followsAim;
        /// <summary>Third person: where the player has turned the camera (degrees; the yaw is the heading the fighter aims along).</summary>
        public float LookYaw => _lookYaw;
        public float LookPitch => _lookPitch;
        /// <summary>The map's collision, for the third-person spring arm (set by the match; null: no arm).</summary>
        public MapCollision Collision { get; set; }

        private Mode _mode = Mode.Menu;
        private float _lookYaw, _lookPitch, _arm = -1f;
        private Vector3 _focus, _lead;
        private Vector3 _pos;
        private Quaternion _rot = Quaternion.identity;
        private float _fov = 45f;
        private bool _snap = true;
        private float _shake;
        private Vector3 _seeThroughTarget;
        private bool _seeThrough;
        private float _chaseYaw;
        private float _chaseDrop;
        private bool _hasChase;
        private float _followDistance;
        private Vector3 _focusVel;
        private float _run01;
        // Punch: a quick zoom in that springs back (a knockout); kick: a small zoom out (the own shots)
        private float _punch, _kick;

        // A blend from the pose the camera had when the mode changed
        private Vector3 _fromPos;
        private Quaternion _fromRot;
        private float _fromFov;
        private float _blend = 1f, _blendSeconds = 0.6f;

        public static FollowCamera Attach(Camera cam)
        {
            FollowCamera f = cam.gameObject.AddComponent<FollowCamera>();
            f.Cam = cam;
            f._pos = cam.transform.position;
            f._rot = cam.transform.rotation;
            f._fov = cam.fieldOfView;
            f.View = StartView();
            return f;
        }

        /// <summary>
        /// ?cam=close|brawl|top|iso|third on a web build, else the player's last choice (only while players may switch:
        /// <see cref="CannonSettings.cameraSwitch"/>), else the settings' default.
        /// </summary>
        private static ViewMode StartView()
        {
            string url = Application.absoluteURL ?? "";
            int q = url.IndexOf("cam=", System.StringComparison.OrdinalIgnoreCase);
            if (q >= 0)
            {
                string v = url.Substring(q + 4).ToLowerInvariant();
                if (v.StartsWith("close") || v.StartsWith("1")) return ViewMode.Close;
                if (v.StartsWith("brawl") || v.StartsWith("2")) return ViewMode.Brawl;
                if (v.StartsWith("top") || v.StartsWith("3")) return ViewMode.TopDown;
                if (v.StartsWith("iso") || v.StartsWith("4")) return ViewMode.Isometric;
                if (v.StartsWith("third") || v.StartsWith("5")) return ViewMode.ThirdPerson;
            }
            int saved = PlayerPrefs.GetInt(ViewKey, -1);
            if (CannonSettings.Current.cameraSwitch && System.Enum.IsDefined(typeof(ViewMode), saved)) return (ViewMode)saved;
            return CannonSettings.Current.view;
        }

        /// <summary>Switches to the next on-foot camera in the settings' list, gliding over; returns its title. Nothing while the switch is off.</summary>
        public string NextView()
        {
            CameraRig[] rigs = CannonSettings.Current.cameraRigs;
            if (rigs == null || rigs.Length == 0 || !CannonSettings.Current.cameraSwitch) return Rig.title;
            int at = 0;
            for (int i = 0; i < rigs.Length; i++)
                if (rigs[i] != null && rigs[i].mode == View) at = i;
            for (int k = 1; k <= rigs.Length; k++)
            {
                CameraRig r = rigs[(at + k) % rigs.Length];
                if (r == null) continue;
                View = r.mode;
                break;
            }
            PlayerPrefs.SetInt(ViewKey, (int)View);
            if (Rig.followsAim) StartLook(Yaw);
            if (!_snap && (_mode == Mode.Follow || _mode == Mode.Spectate))
            {
                _fromPos = transform.position;
                _fromRot = transform.rotation;
                _fromFov = Cam.fieldOfView;
                _blend = 0f;
                _blendSeconds = 0.5f;
            }
            return Rig.title;
        }

        /// <summary>Jump straight to the next pose instead of gliding (a new match).</summary>
        public void Snap() => _snap = true;

        public void Shake(float amount) => _shake = Mathf.Max(_shake, amount * CannonSettings.Current.cameraShake);

        /// <summary>A zoom-in punch that springs back, with a jolt (a knockout scored).</summary>
        public void Punch(float amount)
        {
            float k = CannonSettings.Current.cameraShake;
            _punch = Mathf.Max(_punch, amount * k);
            Shake(amount * 0.4f);
        }

        /// <summary>A small zoom-out kick and jolt (the own gun firing).</summary>
        public void Kick(float amount)
        {
            float k = CannonSettings.Current.cameraShake;
            _kick = Mathf.Min(1.5f, _kick + amount * k);
            _shake = Mathf.Max(_shake, amount * 0.25f * k);
        }

        private void SetMode(Mode mode)
        {
            if (mode == _mode) return;
            float seconds = _mode == Mode.Flight && mode == Mode.Follow ? CannonSettings.Current.landingCameraSeconds
                : mode == Mode.Flight ? 0.45f : 0.7f;
            // Third person: on foot the camera starts on the heading it had (the flight's: a landing carries on the
            // way it flew; north up the deck from the menu), at the rig's pitch
            if ((mode == Mode.Follow || mode == Mode.Spectate) && _mode != Mode.Follow && _mode != Mode.Spectate) StartLook(Yaw);
            _mode = mode;
            _hasFrame = false;
            if (_snap) return;
            _fromPos = transform.position;
            _fromRot = transform.rotation;
            _fromFov = Cam.fieldOfView;
            _blend = 0f;
            _blendSeconds = Mathf.Max(0.05f, seconds);
        }

        private static float FollowDistance(out float fov)
        {
            CannonSettings cfg = CannonSettings.Current;
            bool portrait = RushScreenLayout.IsPortrait;
            fov = portrait ? cfg.portraitFov : cfg.cameraFov;
            return portrait ? cfg.portraitDistance : cfg.cameraDistance;
        }

        /// <summary>
        /// The same view on every landscape screen (owner, 2026-12-02): a screen narrower than the standard one
        /// (<see cref="CannonSettings.viewAspect"/>, e.g. a 4:3 tablet) gets a wider lens so the standard view's width
        /// still fits; a wider one keeps the lens and shows a little more at the sides, which fair sight ignores.
        /// </summary>
        private static float FitFov(float fov, float aspect)
        {
            float want = CannonSettings.Current.viewAspect;
            if (aspect >= want) return fov;
            return 2f * Mathf.Atan(Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * want / Mathf.Max(0.1f, aspect)) * Mathf.Rad2Deg;
        }

        private void StartLook(float yaw)
        {
            _lookYaw = Mathf.Repeat(yaw - Rig.yaw, 360f);
            _lookPitch = Rig.pitch;
            _arm = -1f;
        }

        /// <summary>
        /// Third person: turns the camera by <paramref name="yaw"/> and <paramref name="pitch"/> degrees (the mouse, the
        /// aim stick); the pitch stays within <see cref="CannonSettings.lookPitch"/>. Nothing on a fixed camera.
        /// </summary>
        public void Look(float yaw, float pitch)
        {
            if (!TurnsWithPlayer) return;
            Vector2 range = CannonSettings.Current.lookPitch;
            _lookYaw = Mathf.Repeat(_lookYaw + yaw, 360f);
            _lookPitch = Mathf.Clamp(_lookPitch + pitch, Mathf.Min(range.x, range.y), Mathf.Max(range.x, range.y));
            if (_mode == Mode.Follow) Yaw = _lookYaw + Rig.yaw;
        }

        /// <summary>
        /// On foot: follows <paramref name="target"/> with <paramref name="lead"/> (metres on the ground); <paramref name="seeThrough"/> is the chest to keep visible.
        /// A third-person rig stands behind the look heading instead (<see cref="FollowBehind"/>); when watching
        /// someone, <paramref name="heading"/> is where they face and the camera swings round behind them.
        /// <paramref name="zoom"/> brings it in (the kill cam).
        /// </summary>
        public void Follow(Vector3 target, Vector3 lead, Vector3? seeThrough, float dt, bool spectate = false, bool scoped = false, Vector3 velocity = default,
            float? heading = null, float zoom = 1f)
        {
            SetMode(spectate ? Mode.Spectate : Mode.Follow);
            CannonSettings cfg = CannonSettings.Current;
            CameraRig rig = Rig;
            if (rig.followsAim)
            {
                FollowBehind(rig, target, seeThrough, dt, spectate, scoped, velocity, heading, zoom);
                return;
            }
            bool portrait = RushScreenLayout.IsPortrait;
            float fov = portrait ? rig.portraitFov : FitFov(rig.fov, Cam.aspect);
            float rest = portrait ? rig.portraitDistance : rig.distance;
            RushPerformance.SetShadowReach(rest);
            // Running pulls the view back a little and widens it; standing still it settles in close
            float run = Mathf.Clamp01(new Vector2(velocity.x, velocity.z).magnitude / Mathf.Max(0.1f, cfg.sprintSpeed));
            _run01 = Mathf.Lerp(_run01, run, 1f - Mathf.Exp(-dt * 2.5f));
            float want = rest * zoom * (spectate ? 1.15f : scoped ? Mathf.Max(1f, cfg.scopePullBack) : 1f) * (1f + cfg.cameraRunPullBack * _run01);
            _followDistance = _snap || _followDistance <= 0f ? want : Mathf.Lerp(_followDistance, want, 1f - Mathf.Exp(-dt * 4f));
            // A spring, so the fighter's moves read as motion; the fighter stays near the centre, the lead is small
            if (_snap) { _focus = target; _focusVel = Vector3.zero; }
            else _focus = Vector3.SmoothDamp(_focus, target, ref _focusVel, Mathf.Max(0.01f, cfg.cameraLag), Mathf.Infinity, dt);
            _lead = _snap ? lead : Vector3.Lerp(_lead, lead, 1f - Mathf.Exp(-dt * 5f));
            Quaternion rot = Quaternion.Euler(rig.pitch - 2f * _run01, rig.yaw, 0f);
            _rot = rot;
            // A slow breath while standing
            float breath = Mathf.Sin(Time.time * 1.3f) * 0.05f * (1f - _run01);
            Vector3 pos = _focus + _lead + Vector3.up * breath - rot * Vector3.forward * _followDistance;
            // A lens shift: the camera slides in its own plane so the fighter sits at the rig's height on the screen
            // (a little above the middle shows as much street behind them as in front)
            pos -= rot * Vector3.up * ((rig.screenHeight - 0.5f) * 2f * _followDistance * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad));
            _pos = pos;
            _fov = fov + 3f * _run01;
            Yaw = rig.yaw;
            _hasChase = false;
            _seeThrough = seeThrough.HasValue;
            if (_seeThrough) _seeThroughTarget = seeThrough.Value;
        }

        /// <summary>
        /// The third-person camera (owner, 2026-12-02: "3rd person proper camera"): behind and a little above the
        /// fighter on the heading the player turned it to, round a point over the head and out at the shoulder, so the
        /// middle of the screen (the crosshair) looks past the fighter along the aim. The spring arm
        /// (<see cref="CameraCut.Arm"/>, the rule fair sight uses too) pulls it in at once in front of whatever blocks
        /// the view from the head, never inside a wall, and lets it back out smoothly. Aiming down sights brings it in
        /// (<see cref="CannonSettings.lookAimZoom"/>).
        /// </summary>
        private void FollowBehind(CameraRig rig, Vector3 target, Vector3? seeThrough, float dt, bool spectate, bool scoped, Vector3 velocity, float? heading, float zoom)
        {
            CannonSettings cfg = CannonSettings.Current;
            bool portrait = RushScreenLayout.IsPortrait;
            zoom *= scoped && !spectate ? cfg.lookAimZoom : 1f;
            float fov = portrait ? rig.portraitFov : FitFov(rig.fov, Cam.aspect);
            float rest = portrait ? rig.portraitDistance : rig.distance;
            RushPerformance.SetShadowReach(rest);
            float run = Mathf.Clamp01(new Vector2(velocity.x, velocity.z).magnitude / Mathf.Max(0.1f, cfg.sprintSpeed));
            _run01 = Mathf.Lerp(_run01, run, 1f - Mathf.Exp(-dt * 2.5f));
            float want = rest * zoom * (spectate ? 1.15f : 1f) * (1f + cfg.cameraRunPullBack * _run01);
            _followDistance = _snap || _followDistance <= 0f ? want : Mathf.Lerp(_followDistance, want, 1f - Mathf.Exp(-dt * 6f));
            if (_snap) { _focus = target; _focusVel = Vector3.zero; }
            else _focus = Vector3.SmoothDamp(_focus, target, ref _focusVel, Mathf.Max(0.01f, cfg.cameraLag), Mathf.Infinity, dt);
            // Watching someone else: swing round behind where they face
            if (spectate && heading.HasValue)
                _lookYaw = Mathf.Repeat(Mathf.LerpAngle(_lookYaw, heading.Value - rig.yaw, 1f - Mathf.Exp(-dt * 3f)), 360f);
            rig.Arm(_lookYaw, _lookPitch, _followDistance, out Vector3 pivot, out Vector3 side, out Vector3 back);
            float breath = Mathf.Sin(Time.time * 1.3f) * 0.04f * (1f - _run01);
            Vector3 from = _focus + pivot + Vector3.up * breath;
            Vector3 shoulder = CameraCut.Arm(Collision, from, side, Vector3.zero, cfg.lookArmRadius);
            Vector3 eye = CameraCut.Arm(Collision, shoulder, Vector3.zero, back, cfg.lookArmRadius);
            float arm = Vector3.Distance(shoulder, eye);
            // In at once (never inside a wall), back out smoothly
            _arm = _snap || _arm < 0f || arm < _arm ? arm : Mathf.Lerp(_arm, arm, 1f - Mathf.Exp(-dt * 4f));
            float full = back.magnitude;
            _pos = shoulder + (full > 1e-4f ? back / full : Vector3.zero) * _arm;
            _rot = Quaternion.Euler(_lookPitch, _lookYaw + rig.yaw, 0f);
            _fov = fov * zoom + 3f * _run01;
            Yaw = _lookYaw + rig.yaw;
            _hasChase = false;
            _seeThrough = seeThrough.HasValue;
            if (_seeThrough) _seeThroughTarget = seeThrough.Value;
        }

        /// <summary>
        /// In the cannon: high behind the shot with the cannon, the whole flight (<paramref name="frame"/>, the arc's
        /// points) and the landing ring on screen; or low behind the barrel; or high over the ring.
        /// </summary>
        public void Cannon(Vector3 cannon, Vector3 aim, float dt, IReadOnlyList<Vector3> frame = null)
        {
            SetMode(Mode.Cannon);
            CannonSettings cfg = CannonSettings.Current;
            _focus = aim;
            _seeThrough = false;
            Yaw = 0f;
            _hasChase = false;
            if (cfg.cannonCamera == CannonCameraMode.Framed)
            {
                bool portrait = RushScreenLayout.IsPortrait;
                float fov = portrait ? cfg.cannonFraming.z : cfg.cannonFraming.y;
                float want = FighterInput.DirectionToYaw(aim - cannon) + cfg.cannonFramingSide;
                // The heading turns with the aim, smoothly, so a sideways drag swings the view like a golf shot
                _frameYaw = _snap || !_hasFrame ? want : Mathf.LerpAngle(_frameYaw, want, 1f - Mathf.Exp(-dt * 5f));
                FramePose(cannon, aim, frame, _frameYaw, cfg.cannonFraming.x, fov, Cam.aspect, out Vector3 framed, out Quaternion framedRot);
                _framePos = !_hasFrame || _snap ? framed : Vector3.Lerp(_framePos, framed, 1f - Mathf.Exp(-dt * 4f));
                _hasFrame = true;
                _pos = _framePos;
                _rot = framedRot;
                _fov = fov;
                return;
            }
            float dist = FollowDistance(out float fov0);
            if (cfg.cannonCamera == CannonCameraMode.Overhead)
            {
                Quaternion rot = Quaternion.Euler(Mathf.Min(70f, cfg.cameraPitch + 12f), 0f, 0f);
                _rot = rot;
                _pos = aim - rot * Vector3.forward * (dist * 6f);
                _fov = fov0;
                return;
            }
            Vector3 flat = aim - cannon;
            flat.y = 0f;
            float range = flat.magnitude;
            Vector3 dir = range > 0.1f ? flat / range : Vector3.forward;
            // Further out and higher for a long shot, so the ring and the roofs before it stay in view
            float back = cfg.cannonCameraOffset.x + range * 0.12f, up = cfg.cannonCameraOffset.y + range * 0.2f;
            Vector3 pos = cannon - dir * back + Vector3.up * up;
            Vector3 look = Vector3.Lerp(cannon, aim, 0.85f);
            _pos = pos;
            _rot = Quaternion.LookRotation(look - pos, Vector3.up);
            _fov = Mathf.Max(fov0, 52f);
        }

        private float _frameYaw;
        private Vector3 _framePos;
        private bool _hasFrame;
        private static readonly List<Vector3> FramePoints = new List<Vector3>(48);

        /// <summary>
        /// The closest camera on heading <paramref name="yaw"/> and <paramref name="pitch"/> that has every point of
        /// the shot on screen with a margin: the cannon, the landing ring (a flight can be steered
        /// <see cref="CannonSettings.flightSteer"/> off it) and the arc. Static, so a headless render poses it the same.
        /// </summary>
        public static void FramePose(Vector3 cannon, Vector3 aim, IReadOnlyList<Vector3> arc, float yaw, float pitch, float fov, float aspect,
            out Vector3 position, out Quaternion rotation)
        {
            rotation = Quaternion.Euler(pitch, yaw, 0f);
            Quaternion inverse = Quaternion.Inverse(rotation);
            float ring = CannonSettings.Current.flightSteer + 4f;
            FramePoints.Clear();
            FramePoints.Add(cannon);
            FramePoints.Add(cannon + Vector3.up * 3f);
            Vector3 land = new Vector3(aim.x, Mathf.Max(0f, aim.y), aim.z);
            FramePoints.Add(land + new Vector3(ring, 0f, 0f));
            FramePoints.Add(land + new Vector3(-ring, 0f, 0f));
            FramePoints.Add(land + new Vector3(0f, 0f, ring));
            FramePoints.Add(land + new Vector3(0f, 0f, -ring));
            if (arc != null)
                for (int i = 0; i < arc.Count; i++) FramePoints.Add(arc[i]);
            float tv = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * 0.86f, th = tv * Mathf.Max(0.3f, aspect);
            position = cannon + rotation * Fit(cannon, inverse, tv, th);
            // The place name and distance stand over the ring at a steady size on screen (MatchViews.Aim): with the
            // camera's distance known, room for them too
            float far = Vector3.Distance(position, land);
            FramePoints.Add(land + Vector3.up * (ring * 0.35f + far * 0.11f));
            position = cannon + rotation * Fit(cannon, inverse, tv, th);
        }

        /// <summary>
        /// In the camera's own axes: for each framed point, how far forward the camera may sit and still see it above
        /// and below (and left and right of) the middle; the best spot balances the two sides.
        /// </summary>
        private static Vector3 Fit(Vector3 origin, Quaternion inverse, float tv, float th)
        {
            float upA = float.MaxValue, upB = float.MaxValue, sideA = float.MaxValue, sideB = float.MaxValue;
            foreach (Vector3 p in FramePoints)
            {
                Vector3 l = inverse * (p - origin);
                upA = Mathf.Min(upA, l.z - l.y / tv);
                upB = Mathf.Min(upB, l.z + l.y / tv);
                sideA = Mathf.Min(sideA, l.z - l.x / th);
                sideB = Mathf.Min(sideB, l.z + l.x / th);
            }
            float cy = (upB - upA) * tv * 0.5f, cx = (sideB - sideA) * th * 0.5f;
            float cz = Mathf.Min((upA + upB) * 0.5f, (sideA + sideB) * 0.5f);
            // Never closer than a few metres to the cannon, so a short shot still shows the deck round it
            return new Vector3(cx, cy, Mathf.Min(cz, -18f));
        }

        /// <summary>In flight: chases <paramref name="position"/> along <paramref name="velocity"/>, or the high view.</summary>
        public void Flight(Vector3 position, Vector3 velocity, float dt)
        {
            SetMode(Mode.Flight);
            CannonSettings cfg = CannonSettings.Current;
            _focus = position;
            _seeThrough = false;
            if (cfg.flightCamera == FlightCameraMode.High)
            {
                float dist = FollowDistance(out float fov) * 2.2f;
                Quaternion rot = Quaternion.Euler(cfg.cameraPitch, 0f, 0f);
                _rot = rot;
                _pos = position - rot * Vector3.forward * dist;
                _fov = fov;
                Yaw = 0f;
                return;
            }
            Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
            // The heading follows the flight while it moves across; on the drop under the umbrella it holds
            if (flat.magnitude > 2.5f)
            {
                float want = FighterInput.DirectionToYaw(flat);
                _chaseYaw = !_hasChase || _snap ? want : Mathf.LerpAngle(_chaseYaw, want, 1f - Mathf.Exp(-dt * 2.5f));
                _hasChase = true;
            }
            else if (!_hasChase)
            {
                _chaseYaw = 0f;
                _hasChase = true;
            }
            // Dropping: the camera rises and tips down to show where they will land
            float drop = Mathf.Clamp01(-velocity.y / 14f);
            _chaseDrop = _snap ? drop : Mathf.Lerp(_chaseDrop, drop, 1f - Mathf.Exp(-dt * 2f));
            Vector3 heading = FighterInput.YawToDirection(_chaseYaw);
            float back = Mathf.Lerp(cfg.flightCameraOffset.x, cfg.flightCameraOffset.x * 0.7f, _chaseDrop);
            float up = Mathf.Lerp(cfg.flightCameraOffset.y, cfg.flightCameraOffset.y * 2.6f, _chaseDrop);
            Vector3 pos = position - heading * back + Vector3.up * up;
            Vector3 look = position + heading * Mathf.Lerp(6f, 2f, _chaseDrop) + Vector3.down * Mathf.Lerp(0.5f, 6f, _chaseDrop);
            _pos = pos;
            _rot = Quaternion.LookRotation(look - pos, Vector3.up);
            _fov = cfg.flightFov;
            Yaw = _chaseYaw;
        }

        /// <summary>The home screen: a slow drift high over the city.</summary>
        public void Menu(Vector3 over, float dt)
        {
            SetMode(Mode.Menu);
            CannonSettings cfg = CannonSettings.Current;
            float dist = FollowDistance(out float fov) * 3.2f;
            Quaternion rot = Quaternion.Euler(cfg.cameraPitch, 0f, 0f);
            _focus = _snap ? over : Vector3.Lerp(_focus, over, 1f - Mathf.Exp(-dt * 2f));
            _rot = rot;
            _pos = _focus - rot * Vector3.forward * dist;
            _fov = fov;
            _seeThrough = false;
            Yaw = 0f;
            _hasChase = false;
        }

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            Vector3 pos = _pos;
            Quaternion rot = _rot;
            float fov = _fov;
            if (_snap)
            {
                _snap = false;
                _blend = 1f;
            }
            else if (_blend < 1f)
            {
                _blend = Mathf.Min(1f, _blend + dt / _blendSeconds);
                float k = Mathf.SmoothStep(0f, 1f, _blend);
                pos = Vector3.Lerp(_fromPos, pos, k);
                rot = Quaternion.Slerp(_fromRot, rot, k);
                fov = Mathf.Lerp(_fromFov, fov, k);
            }
            if (_shake > 0.001f)
            {
                // Position and a little roll and pitch, so a hit is felt and not just a slide
                float t = Time.time;
                Vector3 n = new Vector3(Mathf.PerlinNoise(t * 31f, 0f) - 0.5f, Mathf.PerlinNoise(0f, t * 29f) - 0.5f, Mathf.PerlinNoise(t * 23f, t * 17f) - 0.5f);
                pos += rot * new Vector3(n.x, n.y, 0f) * _shake;
                rot *= Quaternion.Euler(n.y * _shake * 4f, 0f, n.z * _shake * 6f);
                _shake = Mathf.MoveTowards(_shake, 0f, dt * 2.5f);
            }
            fov += _kick * 1.6f - _punch * 7f;
            _kick = Mathf.MoveTowards(_kick, 0f, dt * 6f);
            _punch = Mathf.MoveTowards(_punch, 0f, dt * 2.2f);
            transform.SetPositionAndRotation(pos, rot);
            Cam.fieldOfView = fov;
            FocusDistance = Vector3.Distance(pos, _focus);
            ClipPlanes(FocusDistance, out float near, out float far);
            // Third person: the spring arm can bring the camera close beside a wall, nearer than the usual near plane
            if (TurnsWithPlayer && (_mode == Mode.Follow || _mode == Mode.Spectate)) near = Mathf.Min(near, 0.15f);
            Cam.nearClipPlane = near;
            Cam.farClipPlane = far;

            if (_seeThrough)
            {
                Vector3 v = Cam.worldToCameraMatrix.MultiplyPoint(_seeThroughTarget);
                float z = Mathf.Max(0.1f, -v.z);
                Shader.SetGlobalVector(SeeThroughId, new Vector4(v.x / z, v.y / z, z, CannonSettings.Current.seeThroughRadius / z));
            }
            else Shader.SetGlobalVector(SeeThroughId, Vector4.zero);
        }

        /// <summary>
        /// Clip planes for a camera <paramref name="focusDistance"/> from what it looks at: the near plane a share of
        /// that (<see cref="CannonSettings.nearClipShare"/>, 0.3 to 10 m), so depth stays precise hundreds of metres
        /// out in the cannon view (with 0.3 m it stepped about 4 cm at 440 m, and faces that nearly touch flickered);
        /// the far plane far enough past the focus for the whole city.
        /// </summary>
        public static void ClipPlanes(float focusDistance, out float near, out float far)
        {
            near = Mathf.Clamp(focusDistance * CannonSettings.Current.nearClipShare, 0.3f, 10f);
            far = Mathf.Max(600f, focusDistance + 600f);
        }

        /// <summary>Where a screen point meets the horizontal plane at <paramref name="height"/>.</summary>
        public bool ScreenToGround(Vector2 screen, float height, out Vector3 point)
        {
            Ray ray = Cam.ScreenPointToRay(screen);
            point = default;
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return false;
            float t = (height - ray.origin.y) / ray.direction.y;
            if (t <= 0f) return false;
            point = ray.origin + ray.direction * t;
            return true;
        }

        /// <summary>
        /// What the screen shows round <paramref name="feet"/> (fair sight): the screen's corners, inset by
        /// <paramref name="margin"/> of its size, where they meet chest height, relative to the feet (x, z). From the
        /// camera's resting pose, without shakes and blends. Returns the corner count: 4, or 0 when a corner looks above
        /// the horizon. A third-person camera always shows the horizon: its outline is clipped at the rig's viewReach
        /// ahead of the feet (up to 8 corners, <see cref="CameraRig.ClippedOutline"/>).
        /// </summary>
        public int ScreenOutline(Vector3 feet, float margin, Vector2[] corners)
        {
            float t = Mathf.Tan(_fov * 0.5f * Mathf.Deg2Rad), aspect = Cam.aspect, h = feet.y + 1.2f;
            CameraRig rig = Rig;
            if (rig.followsAim && (_mode == Mode.Follow || _mode == Mode.Spectate))
                return CameraRig.ClippedOutline(_pos - feet, _rot, t, aspect, margin, 1.2f, rig.viewReach > 0f ? rig.viewReach : 40f, corners);
            for (int i = 0; i < 4 && i < corners.Length; i++)
            {
                float x = i == 1 || i == 2 ? 1f - margin : margin;
                float y = i >= 2 ? 1f - margin : margin;
                Vector3 dir = _rot * new Vector3((x * 2f - 1f) * t * aspect, (y * 2f - 1f) * t, 1f);
                if (dir.y > -1e-3f) return 0;
                Vector3 p = _pos + dir * ((h - _pos.y) / dir.y);
                corners[i] = new Vector2(p.x - feet.x, p.z - feet.z);
            }
            return 4;
        }

        /// <summary>Metres on the ground per screen pixel at the focus (for relative aiming with a drag).</summary>
        public float MetresPerPixel
        {
            get
            {
                float d = Vector3.Distance(transform.position, _focus);
                float h = 2f * d * Mathf.Tan(Cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                return h / Mathf.Max(1f, Screen.height);
            }
        }
    }
}
