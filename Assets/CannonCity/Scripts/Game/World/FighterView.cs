using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// Draws one fighter from what the client reports (GDD: presentation only reads): the shared fat-guy body in its
    /// outfit, the animator driven from the drawn movement, the gun in hand pointing where shots go, a name tag,
    /// the umbrella before touchdown and a ragdoll on knockout. Without a fighter kit it draws a toy figure of boxes.
    /// </summary>
    public sealed class FighterView : MonoBehaviour
    {
        /// <summary>Animator parameters, shared with the editor's Build Fighter Kit.</summary>
        public static class Params
        {
            public const string MoveX = "MoveX", MoveZ = "MoveZ", Speed = "Speed", Armed = "Armed", Crouch = "Crouch",
                Grounded = "Grounded", Flying = "Flying", Sprint = "Sprint", Shoot = "Shoot", Reload = "Reload",
                Throw = "Throw", Punch = "Punch", Land = "Land", Heavy = "Heavy",
                WallRun = "WallRun", WallClimb = "WallClimb", Hang = "Hang", Climb = "Climb",
                TurnLeft = "TurnLeft", TurnRight = "TurnRight", TurnRate = "TurnRate", Ladder = "Ladder", LadderRate = "LadderRate",
                ClimbDown = "ClimbDown", ClimbDownTime = "ClimbDownTime", Emote = "Emote", Down = "Down", DownBack = "DownBack";
        }

        private static readonly int HMoveX = Animator.StringToHash(Params.MoveX), HMoveZ = Animator.StringToHash(Params.MoveZ),
            HSpeed = Animator.StringToHash(Params.Speed), HArmed = Animator.StringToHash(Params.Armed),
            HCrouch = Animator.StringToHash(Params.Crouch), HGrounded = Animator.StringToHash(Params.Grounded),
            HFlying = Animator.StringToHash(Params.Flying), HSprint = Animator.StringToHash(Params.Sprint),
            HShoot = Animator.StringToHash(Params.Shoot), HReload = Animator.StringToHash(Params.Reload),
            HThrow = Animator.StringToHash(Params.Throw), HPunch = Animator.StringToHash(Params.Punch),
            HLand = Animator.StringToHash(Params.Land), HHeavy = Animator.StringToHash(Params.Heavy),
            HWallRun = Animator.StringToHash(Params.WallRun), HWallClimb = Animator.StringToHash(Params.WallClimb),
            HHang = Animator.StringToHash(Params.Hang), HClimb = Animator.StringToHash(Params.Climb),
            HTurnLeft = Animator.StringToHash(Params.TurnLeft), HTurnRight = Animator.StringToHash(Params.TurnRight),
            HTurnRate = Animator.StringToHash(Params.TurnRate), HLadder = Animator.StringToHash(Params.Ladder),
            HLadderRate = Animator.StringToHash(Params.LadderRate), HClimbDown = Animator.StringToHash(Params.ClimbDown),
            HClimbDownTime = Animator.StringToHash(Params.ClimbDownTime), HEmote = Animator.StringToHash(Params.Emote),
            HDown = Animator.StringToHash(Params.Down), HDownBack = Animator.StringToHash(Params.DownBack);

        public int Index { get; private set; }
        public bool IsMe { get; private set; }
        /// <summary>Kadeo's own colours (the player in the default outfit); otherwise <see cref="Look"/>'s on his regions (M4: the locker's outfits).</summary>
        public bool OwnColours { get; private set; }
        public Vector3 Position => transform.position;
        /// <summary>A ragdoll now (brawl: the runner gives the fighter a fresh view when they respawn).</summary>
        public bool KnockedOut => _ragdoll;
        public Outfits.Look Look { get; private set; }
        /// <summary>Where the torso and head turn to (FighterIK), and how much (0 none, 1 full).</summary>
        public Vector3 AimPoint { get; private set; }
        public float AimWeight { get; private set; }
        /// <summary>The drawn velocity (smoothed), for the chase camera and the animator.</summary>
        public Vector3 Velocity => _vel;
        public SnapFighter State => _state;
        /// <summary>The drawn clock's pace for this fighter (session 14: slow motion; 1 in real time), set by the runner before <see cref="Apply"/>.</summary>
        public float TimeScale { get; set; } = 1f;

        private Transform _body;
        private Animator _anim;
        private readonly HashSet<int> _params = new HashSet<int>();
        private Transform _hand, _handL, _lowerArm, _lowerArmL, _chest;
        /// <summary>Palm centre from the wrist (the IK goals are wrists), measured on the drawn pose each frame.</summary>
        private Vector3 _palm, _palmL;
        /// <summary>How much both hands hold the gun out along the aim (0: it rides in the right hand), and that hold's pose in the fighter's own space.</summary>
        private float _hold;
        /// <summary>HoldGun has posed the current gun (no IK pass yet: it rides in the hand).</summary>
        private bool _holdPosed;
        private Vector3 _holdPos;
        private Quaternion _holdRot = Quaternion.identity;
        private GameObject _gun;
        private GunKind _gunShown = (GunKind)255;
        private FighterKit.GunModel _gunModel;
        private TextMeshPro _tag;
        private GameObject _umbrella;
        private Transform _canopy;
        /// <summary>The parachute's opening (0 folded, 1 open) and the next puff of the flight trail.</summary>
        private float _chute, _nextTrail;
        private Renderer[] _renderers;
        private SkinnedMeshRenderer _skin;
        private MaterialPropertyBlock _mpb;
        private float _flashUntil;
        private bool _ragdoll;
        private float _outAt;
        private SnapFighter _state;
        private Vector3 _lastPos;
        private Vector3 _vel;
        private bool _first = true;
        private Transform _toyGun;
        private float _yawShown;
        private float _lean, _tiltRoll, _tiltPitch;
        /// <summary>Turning on the spot (third person): the player's camera turns with the aim, and the feet stepping round (-1 left, 1 right, 0 planted) at this share of the clips' pace.</summary>
        private bool _turnOnSpot;
        private int _turnStep;
        private float _turnRate = 1f;
        /// <summary>A hit's flinch: the body tipped away from the shot (pitch, roll in degrees), springing back.</summary>
        private Vector2 _flinch;
        /// <summary>Getting onto a ladder from the roof, and since when (the clip's time follows it).</summary>
        private bool _climbingDown;
        private float _climbDownAt;
        /// <summary>Thrown backwards (else forwards) on the last fling: a blast's get-up is from the back (else the front).</summary>
        private bool _flungBack;
        private Material[] _skinMaterials, _skinOutlined, _skinInked;
        private bool _targeted;
        /// <summary>Drawn as Kadeo (else the fat guy), and the body's scale to 1.8 m.</summary>
        private bool _kadeo;
        private float _bodyScale = 1f;
        private static Material _outline, _ink;
        private float _recoil, _squash, _hitStopUntil;
        /// <summary>The skateboard under the feet (session 19), shown while riding; how high it lifts the body, eased.</summary>
        private GameObject _board;
        private float _ride, _boardYaw;
        private bool _riding;

        /// <summary>The skateboard's own size against the 1.8 m figure, its wheels' bottom and its deck's top under the model's middle (Blender, build_items.py).</summary>
        private const float BoardScale = 1.15f, BoardWheels = 0.0765f, BoardDeck = 0.11f;
        /// <summary>A rider stands side-on to the board, the head turned to where it goes.</summary>
        private const float BoardStance = 75f;

        /// <summary>A fighter's view; <paramref name="body"/> overrides <see cref="CannonSettings.Body"/> (the editor's side-by-side previews).</summary>
        public static FighterView Create(Transform parent, int index, string name, bool isMe, Outfits.Look look, FighterBody? body = null, bool ownColours = true)
        {
            GameObject go = new GameObject("Fighter " + index);
            go.transform.SetParent(parent, false);
            FighterView v = go.AddComponent<FighterView>();
            v.Index = index;
            v.IsMe = isMe;
            v.OwnColours = isMe && ownColours;
            v.Look = look;
            v.Build(name, look, body ?? CannonSettings.Current.Body);
            return v;
        }

        private void Build(string displayName, Outfits.Look look, FighterBody bodyKind)
        {
            FighterKit kit = FighterKit.Current;
            // Kadeo when chosen and built (KadeoKitBuilder), else the fat guy
            _kadeo = bodyKind == FighterBody.Kadeo && kit != null && kit.kadeoModel != null;
            GameObject source = kit == null ? null : _kadeo ? kit.kadeoModel : kit.model;
            if (source != null)
            {
                _bodyScale = _kadeo ? kit.kadeoScale : kit.scale;
                GameObject model = Instantiate(source, transform, false);
                model.name = "Body";
                model.transform.localScale = Vector3.one * (_bodyScale * Size);
                _body = model.transform;
                _anim = model.GetComponentInChildren<Animator>();
                if (_anim == null) _anim = model.AddComponent<Animator>();
                _anim.applyRootMotion = false;
                _anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                if (!_kadeo) Outfits.Dress(model, _anim, look);
                _anim.runtimeAnimatorController = kit.animator;
                if (kit.animator != null)
                    foreach (AnimatorControllerParameter p in _anim.parameters) _params.Add(p.nameHash);
                _hand = _anim.isHuman ? _anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
                if (_anim.isHuman)
                {
                    _handL = _anim.GetBoneTransform(HumanBodyBones.LeftHand);
                    _lowerArm = _anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
                    _lowerArmL = _anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                    _chest = _anim.GetBoneTransform(HumanBodyBones.UpperChest);
                    if (_chest == null) _chest = _anim.GetBoneTransform(HumanBodyBones.Chest);
                    if (_chest == null) _chest = _anim.GetBoneTransform(HumanBodyBones.Spine);
                }
                _skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
                if (_anim.isHuman) _anim.gameObject.AddComponent<FighterIK>().view = this;
                Ink();
            }
            else BuildToy(look);

            _renderers = GetComponentsInChildren<Renderer>(true);
            _mpb = new MaterialPropertyBlock();
            LookColours();
            if (!IsMe)
            {
                _tag = GreyboxKit.Label(transform, displayName, Vector3.up * (0.45f + 1.8f * Size), Vector3.forward, 2.6f, Color.white);
                _tag.outlineWidth = 0.3f;
            }
            BuildUmbrella(look.top);
            BuildBoard(look);
        }

        /// <summary>On and off the skateboard: it pops out under the feet with a puff, and goes again the same way.</summary>
        private void Ride(in SnapFighter s, bool hidden, float dt)
        {
            bool riding = s.Has(SnapFlags.Board) && !hidden && !_ragdoll && (s.mode == FighterMode.Ground || s.mode == FighterMode.Deck);
            if (riding != _riding)
            {
                if (riding) _boardYaw = s.yaw;
                if (CartoonFx.Available) CartoonFx.Puff(transform.position + Vector3.up * (0.25f * Size), 0.55f * Size, Vector3.up * 0.6f, 0.45f);
                _riding = riding;
            }
            Vector3 flat = new Vector3(_vel.x, 0f, _vel.z);
            if (riding && flat.sqrMagnitude > 1f) _boardYaw = FighterInput.DirectionToYaw(flat);
            if (_board != null && _board.activeSelf != riding) _board.SetActive(riding);
            _ride = Mathf.MoveTowards(_ride, riding ? 1f : 0f, dt * 8f);
        }

        /// <summary>The Blender skateboard in the fighter's colours, under the feet while riding (none without the model).</summary>
        private void BuildBoard(Outfits.Look look)
        {
            _board = PropKit.Spawn("Skateboard", transform, look.top, look.pants);
            if (_board == null) return;
            float k = BoardScale * Size;
            _board.transform.localScale = Vector3.one * k;
            _board.transform.localPosition = Vector3.up * (BoardWheels * k);
            _board.SetActive(false);
        }

        /// <summary>A figure of boxes in the outfit's colours, for a project without the fighter kit.</summary>
        private void BuildToy(Outfits.Look look)
        {
            _body = new GameObject("Toy").transform;
            _body.SetParent(transform, false);
            GreyboxKit.Box(_body, "Legs", new Vector3(0f, 0.45f, 0f), new Vector3(0.55f, 0.9f, 0.4f), Quaternion.identity, GreyboxKit.Toon(look.pants));
            GreyboxKit.Box(_body, "Torso", new Vector3(0f, 1.2f, 0f), new Vector3(0.75f, 0.7f, 0.5f), Quaternion.identity, GreyboxKit.Toon(look.top));
            GreyboxKit.Box(_body, "Head", new Vector3(0f, 1.75f, 0f), new Vector3(0.42f, 0.42f, 0.42f), Quaternion.identity, GreyboxKit.Toon(look.skin));
            _toyGun = GreyboxKit.Box(_body, "Gun", new Vector3(0.28f, 1.2f, 0.45f), new Vector3(0.1f, 0.12f, 0.6f), Quaternion.identity,
                GreyboxKit.Toon(new Color(0.2f, 0.2f, 0.25f))).transform;
        }

        private void BuildUmbrella(Color colour)
        {
            _umbrella = new GameObject("Umbrella");
            _umbrella.transform.SetParent(transform, false);
            // The Blender parachute (owner, 2026-12-01): a big round canopy in the fighter's colours over their back
            GameObject chute = PropKit.Spawn("Parachute", _umbrella.transform, Color.Lerp(colour, Color.white, 0.08f), new Color(0.98f, 0.97f, 0.93f));
            if (chute != null)
            {
                _umbrella.transform.localPosition = new Vector3(0f, 1.55f * Size, -0.1f * Size);
                chute.transform.localScale = Vector3.one * (0.78f * Size);
                _canopy = PropKit.Find(chute.transform, "Canopy");
                _umbrella.SetActive(false);
                return;
            }
            _umbrella.transform.localPosition = new Vector3(0f, 2.1f * Size, 0f);
            _umbrella.transform.localScale = Vector3.one * Size;
            Mesh canopy = GreyboxKit.LatheY("Umbrella", new[] { new Vector2(1.3f, 0f), new Vector2(1.0f, 0.35f), new Vector2(0.5f, 0.6f), new Vector2(0.02f, 0.7f) }, 12);
            GameObject top = GreyboxKit.MeshObject(_umbrella.transform, "Canopy", canopy, GreyboxKit.Toon(Color.Lerp(colour, Color.white, 0.3f)));
            top.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            GreyboxKit.Box(_umbrella.transform, "Stick", new Vector3(0f, 0.3f, 0f), new Vector3(0.05f, 1.3f, 0.05f), Quaternion.identity, GreyboxKit.Toon(new Color(0.3f, 0.2f, 0.15f)));
            _umbrella.SetActive(false);
        }

        /// <summary>
        /// Moves and animates the fighter to this frame's state. <paramref name="turnOnSpot"/>: the player's camera
        /// turns with the aim (third person), so a standing fighter keeps their feet and steps round on the spot.
        /// </summary>
        public void Apply(in SnapFighter s, float dt, Camera cam, Vector3 focus, bool turnOnSpot = false)
        {
            // In a slow motion the drawn moves come slower: measured and animated on the drawn clock, a run stays a run
            dt *= TimeScale;
            FighterMode before = _state.mode;
            _state = s;
            _turnOnSpot = turnOnSpot;
            if (s.mode == FighterMode.Out)
            {
                if (_board != null && _board.activeSelf) _board.SetActive(false);
                _riding = false;
                if (!_ragdoll) KnockOut(Vector3.zero);
                if (Time.time - _outAt > 6f && _body != null && _body.gameObject.activeSelf) _body.gameObject.SetActive(false);
                if (_tag != null) _tag.gameObject.SetActive(false);
                return;
            }

            Vector3 pos = s.position;
            if (_first)
            {
                _lastPos = pos;
                _first = false;
            }
            Vector3 v = dt > 1e-4f ? (pos - _lastPos) / dt : _vel;
            // A jump in position (launch, landing) is not a speed; flights are fast, so they get a higher limit
            if (v.sqrMagnitude > (s.mode == FighterMode.Flying ? 250f * 250f : 900f)) v = _vel;
            _vel = Vector3.Lerp(_vel, v, 1f - Mathf.Exp(-dt * 14f));
            _lastPos = pos;
            transform.position = pos;
            Turn(s, dt);

            bool hidden = s.mode == FighterMode.Cannon;
            if (_body != null && _body.gameObject.activeSelf == hidden) _body.gameObject.SetActive(!hidden);
            bool handsBusy = s.Has(SnapFlags.Hanging | SnapFlags.Climbing | SnapFlags.WallClimb | SnapFlags.Ladder | SnapFlags.Emote | SnapFlags.Down);
            Ride(s, hidden, dt);
            if (_gun != null) _gun.SetActive(!hidden && s.mode != FighterMode.Flying && !handsBusy);

            // The parachute pops open on the way down, some way above whatever is below (a roof too), and folds away
            // on touchdown (GDD: before touchdown)
            bool falling = s.mode == FighterMode.Flying && _vel.y < -2f;
            // From the height the float starts at (chuteHeight, session 11: a longer float under the canopy)
            float openAt = CannonSettings.Current.chuteHeight + 3f;
            bool chute = falling && pos.y - MapLayout.Map1.collision.GroundHeight(pos.x, pos.z, 0.3f, pos.y) < (_canopy != null ? openAt : openAt - 4f);
            _chute = Mathf.MoveTowards(_chute, chute ? 1f : 0f, dt * (chute ? 2.6f : 5f));
            bool open = _chute > 0.001f && !hidden;
            if (_umbrella.activeSelf != open) _umbrella.SetActive(open);
            if (open) AnimateChute(dt);
            // On the way: a puff trail behind every flier near the camera, and speed lines round your own
            if (s.mode == FighterMode.Flying && !chute && Time.time >= _nextTrail && (focus - pos).sqrMagnitude < 90f * 90f)
            {
                _nextTrail = Time.time + (IsMe ? 0.05f : 0.1f);
                Vector3 back = _vel.sqrMagnitude > 1f ? -_vel.normalized : Vector3.down;
                CartoonFx.Puff(pos + Vector3.up * Size + back * 0.9f, Random.Range(0.45f, 0.7f) * Size, back * 1.5f, 0.6f);
                if (IsMe)
                    CartoonFx.Streak(pos + Vector3.up * Size + Random.insideUnitSphere * 2.6f, _vel, Mathf.Clamp(_vel.magnitude * 0.14f, 1.5f, 5f),
                        new Color(1f, 1f, 1f, 0.55f), 0.22f);
            }

            if (_tag != null)
            {
                // Small and near only (owner, session 18: big names covered the fighters); never over your own head
                bool show = !hidden && !IsMe && (focus - pos).sqrMagnitude < 22f * 22f;
                if (_tag.gameObject.activeSelf != show) _tag.gameObject.SetActive(show);
                if (show && cam != null) _tag.transform.rotation = cam.transform.rotation;
            }

            if (before == FighterMode.Flying && s.mode == FighterMode.Ground) Trigger(HLand);
            Animate(s);
            ShowGun(s.mode == FighterMode.Ground || s.mode == FighterMode.Deck ? s.gun : GunKind.None);

            if (_flashUntil > 0f && Time.time > _flashUntil)
            {
                _flashUntil = 0f;
                LookColours();
            }
        }

        /// <summary>The skin's property block at rest: Kadeo's colours for this fighter (Outfits.Regions), none for the fat guy (his are in the mesh).</summary>
        private void LookColours()
        {
            if (_skin == null) return;
            if (!_kadeo)
            {
                _skin.SetPropertyBlock(null);
                return;
            }
            _mpb.Clear();
            Outfits.Regions(_mpb, Look, OwnColours);
            _skin.SetPropertyBlock(_mpb);
        }

        /// <summary>The canopy pops open past full size and settles, breathes, and swings against the drift.</summary>
        private void AnimateChute(float dt)
        {
            float t = Time.time + Index;
            // An overshoot ease (back out) for the pop, a quick fold for the close
            float k = _chute, pop = 1f + 2.2f * Mathf.Pow(k - 1f, 3f) + 1.2f * Mathf.Pow(k - 1f, 2f);
            Vector3 local = transform.InverseTransformDirection(_vel);
            Quaternion sway = Quaternion.Euler(Mathf.Clamp(-local.z * 1.6f, -18f, 18f) + Mathf.Sin(t * 1.9f) * 4f, 0f,
                Mathf.Clamp(local.x * 1.6f, -18f, 18f) + Mathf.Sin(t * 1.3f) * 5f);
            _umbrella.transform.localRotation = Quaternion.Slerp(_umbrella.transform.localRotation, sway, 1f - Mathf.Exp(-dt * 4f));
            // The lines meet on the fighter's back, between the shoulders
            if (_chest != null) _umbrella.transform.position = _chest.position + Vector3.up * (0.12f * Size) - transform.forward * (0.12f * Size);
            if (_canopy == null)
            {
                _umbrella.transform.localScale = Vector3.one * (Size * Mathf.Max(0.05f, pop));
                return;
            }
            float breathe = Mathf.Sin(t * 5.5f) * 0.05f;
            float w = Mathf.Max(0.05f, pop);
            _canopy.localScale = new Vector3(w * (1f + breathe), Mathf.Max(0.05f, k) * (1f - breathe * 1.4f), w * (1f + breathe));
        }

        /// <summary>
        /// Turns the body towards the fighter's heading smoothly (the rules turn in 30 Hz steps), along the run on a
        /// wall run or a sprint, and leans into turns and away from the wall like Invector's lean movement. With a
        /// third-person camera a standing fighter keeps their feet while the aim turns and steps round once it is
        /// <see cref="CannonSettings.turnOnSpotAngle"/> away (<see cref="TurnOnSpot"/>).
        /// </summary>
        private void Turn(in SnapFighter s, float dt)
        {
            float want = s.yaw;
            Vector3 flat = new Vector3(_vel.x, 0f, _vel.z);
            bool wallRun = s.Has(SnapFlags.WallRun);
            // On the skateboard: side-on to where it rolls (or to the aim while it stands still)
            if (_riding) want = (flat.sqrMagnitude > 1f ? FighterInput.DirectionToYaw(flat) : _boardYaw) + BoardStance;
            else if (wallRun && flat.sqrMagnitude > 1f) want = FighterInput.DirectionToYaw(flat);
            // A sprint has the gun down: the body runs where it goes, wherever the aim is (third person sprints
            // sideways with the camera ahead, owner 2026-12-04; the aim hold after a shot)
            else if (s.Has(SnapFlags.Sprinting) && s.mode == FighterMode.Ground && flat.sqrMagnitude > 2.25f) want = FighterInput.DirectionToYaw(flat);
            else if (s.gun != GunKind.None && s.mode == FighterMode.Ground && flat.magnitude > 1.2f)
            {
                // Shooting on the move: the legs keep to the run and the torso turns to the aim (FighterIK), so
                // the fighter runs and shoots instead of crab-walking; past 75 degrees they turn and strafe
                float moveYaw = FighterInput.DirectionToYaw(flat);
                float off = Mathf.DeltaAngle(moveYaw, s.yaw);
                if (Mathf.Abs(off) < 75f) want = moveYaw + off * 0.35f;
            }
            bool smooth = !_first && (s.mode == FighterMode.Ground || s.mode == FighterMode.Deck || s.mode == FighterMode.Flying);
            float before = smooth ? _yawShown : want;
            if (smooth && _turnOnSpot && CannonSettings.Current.turnOnSpot && Planted(s, flat)) TurnOnSpot(want, dt);
            else
            {
                _turnStep = 0;
                _yawShown = smooth ? Mathf.LerpAngle(_yawShown, want, 1f - Mathf.Exp(-dt * 22f)) : want;
            }
            transform.rotation = Quaternion.Euler(0f, _yawShown, 0f);

            // Lean into a turn while running; on a wall run lean away from the wall; run up a wall leaning back
            float turnRate = dt > 0f ? Mathf.DeltaAngle(before, _yawShown) / dt : 0f;
            float speed = flat.magnitude;
            float lean = s.mode == FighterMode.Ground && s.Has(SnapFlags.Grounded) ? Mathf.Clamp(-turnRate * speed * 0.0012f, -9f, 9f) : 0f;
            // A carve on the board leans further, over the way it rolls (the body is side-on to it)
            if (_riding) lean = s.Has(SnapFlags.Grounded) ? Mathf.Clamp(-turnRate * speed * 0.002f, -18f, 18f) : 0f;
            _lean = Mathf.Lerp(_lean, lean, 1f - Mathf.Exp(-dt * 8f));
            float roll = wallRun ? (s.Has(SnapFlags.WallLeft) ? -24f : 24f) : _riding ? 0f : _lean;
            float pitch = s.Has(SnapFlags.WallClimb) ? -28f : 0f;
            // Thrown through the air (a blast, a hard hit): tipped over the way they fly, Smash style; the way it tips
            // picks the get-up after a blast (from the back or the front)
            if (s.Has(SnapFlags.Flung) && !s.Has(SnapFlags.Grounded) && flat.magnitude > 2f)
            {
                _flungBack = Vector3.Dot(flat, transform.forward) < 0f;
                pitch = _flungBack ? -55f : 50f;
            }
            _tiltRoll = Mathf.Lerp(_tiltRoll, roll, 1f - Mathf.Exp(-dt * 12f));
            // Down after a blast the get-up clip lies them down itself: the tip comes off at once
            _tiltPitch = Mathf.Lerp(_tiltPitch, pitch, 1f - Mathf.Exp(-dt * (s.Has(SnapFlags.Down) ? 30f : 12f)));
            _flinch = Vector2.Lerp(_flinch, Vector2.zero, 1f - Mathf.Exp(-dt * 9f));
            if (_body != null && !_ragdoll && _anim != null)
            {
                // Pivot about the hips, not the feet, so a lean does not swing the head far out
                Quaternion tilt = Quaternion.Euler(_tiltPitch + _flinch.x, 0f, _tiltRoll + _flinch.y);
                // On the board the lean is about the way it rolls, turned into the side-on body's own frame
                if (_ride > 0.001f)
                {
                    Vector3 along = Quaternion.Euler(0f, -BoardStance, 0f) * Vector3.forward;
                    tilt = Quaternion.AngleAxis(_lean * _ride, along) * tilt;
                }
                Vector3 hips = Vector3.up * (0.95f * Size);
                _body.localRotation = tilt;
                _body.localPosition = hips - tilt * hips + Vector3.up * (BoardDeck * BoardScale * Size * _ride);
                if (_board != null && _board.activeSelf)
                    _board.transform.localRotation = Quaternion.Euler(0f, -BoardStance, 0f) * Quaternion.Euler(0f, 0f, _lean * 0.6f);
            }
        }

        /// <summary>Standing on their feet on the street or the deck: nothing but the aim turns them.</summary>
        private bool Planted(in SnapFighter s, Vector3 flat) =>
            !_ragdoll && (s.mode == FighterMode.Ground || s.mode == FighterMode.Deck) && s.Has(SnapFlags.Grounded) && flat.magnitude < 0.6f &&
            !s.Has(SnapFlags.Crouched | SnapFlags.Sprinting | SnapFlags.Flung | SnapFlags.WallRun | SnapFlags.WallClimb | SnapFlags.Hanging | SnapFlags.Climbing |
                   SnapFlags.Emote | SnapFlags.Down | SnapFlags.Board);

        /// <summary>
        /// Turning on the spot (owner, 2026-12-04: third person like Fortnite): the feet stay put while the torso and
        /// head follow the aim (FighterIK), and once it is <see cref="CannonSettings.turnOnSpotAngle"/> away the
        /// fighter steps round to it on Invector's turn clips (the animator's TurnLeft/TurnRight; root motion stays
        /// off, so the body turns here at the clips' pace, twice as fast past 100 degrees).
        /// </summary>
        private void TurnOnSpot(float want, float dt)
        {
            CannonSettings cfg = CannonSettings.Current;
            float off = Mathf.DeltaAngle(_yawShown, want);
            if (_turnStep == 0 && Mathf.Abs(off) > cfg.turnOnSpotAngle) _turnStep = off > 0f ? 1 : -1;
            if (_turnStep == 0) return;
            // Round to the aim, or the aim swung back past the feet
            if (Mathf.Abs(off) < 2f || off > 0f != _turnStep > 0)
            {
                _turnStep = 0;
                return;
            }
            _turnRate = Mathf.Abs(off) > 100f ? 2f : 1f;
            _yawShown = Mathf.MoveTowardsAngle(_yawShown, want, cfg.turnOnSpotSpeed * _turnRate * dt);
        }

        /// <summary>A dark cartoon ink line round every fighter, so they read clearly against the city.</summary>
        private void Ink()
        {
            if (_skin == null) return;
            Shader sh = Shader.Find("CannonCity/Outline");
            if (sh == null) return;
            if (_ink == null)
            {
                _ink = new Material(sh) { name = "Fighter Ink" };
                _ink.SetColor("_Color", new Color(0.07f, 0.06f, 0.14f));
                _ink.SetFloat("_Width", 0.022f);
            }
            if (_outline == null)
            {
                _outline = new Material(sh) { name = "Target Outline" };
                _outline.SetColor("_Color", new Color(1f, 0.12f, 0.12f));
                _outline.SetFloat("_Width", 0.045f);
            }
            _skinMaterials = _skin.sharedMaterials;
            _skinInked = new Material[_skinMaterials.Length + 1];
            _skinMaterials.CopyTo(_skinInked, 0);
            _skinInked[_skinMaterials.Length] = _ink;
            _skinOutlined = new Material[_skinMaterials.Length + 1];
            _skinMaterials.CopyTo(_skinOutlined, 0);
            _skinOutlined[_skinMaterials.Length] = _outline;
            _skin.sharedMaterials = _skinInked;
        }

        /// <summary>A red outline round the enemy under the player's aim (or their auto-aim lock).</summary>
        public void SetTargeted(bool on)
        {
            if (_targeted == on) return;
            _targeted = on;
            if (_tag != null) _tag.color = on ? new Color(1f, 0.35f, 0.35f) : Color.white;
            if (_skin == null || _skinInked == null) return;
            _skin.sharedMaterials = on ? _skinOutlined : _skinInked;
        }

        private void Animate(in SnapFighter s)
        {
            Vector3 local = transform.InverseTransformDirection(new Vector3(_vel.x, 0f, _vel.z));
            CannonSettings cfg = CannonSettings.Current;
            float speed = new Vector2(_vel.x, _vel.z).magnitude;
            if (_anim == null || _anim.runtimeAnimatorController == null)
            {
                // Toy figure: a bounce while moving
                if (_body != null) _body.localPosition = new Vector3(0f, speed > 0.5f ? Mathf.Abs(Mathf.Sin(Time.time * 12f)) * 0.08f : 0f, 0f);
                return;
            }
            // Riding: the legs stand still on the deck (the idle), the board does the moving
            if (_riding) local = Vector3.zero;
            SetFloat(HMoveX, local.x / cfg.runSpeed);
            SetFloat(HMoveZ, local.z / cfg.runSpeed);
            SetFloat(HSpeed, _riding ? 0f : speed);
            SetBool(HArmed, s.gun != GunKind.None);
            SetBool(HHeavy, Long(s.gun));
            SetBool(HCrouch, s.Has(SnapFlags.Crouched));
            SetBool(HSprint, s.Has(SnapFlags.Sprinting));
            SetBool(HGrounded, s.mode == FighterMode.Flying ? false : s.Has(SnapFlags.Grounded) || s.mode == FighterMode.Deck);
            SetBool(HFlying, s.mode == FighterMode.Flying || s.Has(SnapFlags.Flung));
            SetBool(HWallRun, s.Has(SnapFlags.WallRun));
            SetBool(HWallClimb, s.Has(SnapFlags.WallClimb));
            SetBool(HHang, s.Has(SnapFlags.Hanging));
            // A ladder: the climb clip runs with the climb, backwards on the way down, and holds still between
            bool down = s.Has(SnapFlags.Ladder) && s.Has(SnapFlags.Climbing);
            SetBool(HLadder, s.Has(SnapFlags.Ladder) && !down);
            if (s.Has(SnapFlags.Ladder) && _params.Contains(HLadderRate)) _anim.SetFloat(HLadderRate, _vel.y);
            SetBool(HClimb, s.Has(SnapFlags.Climbing) && !down);
            // Onto a ladder from the roof: the pull-up played backwards over the rules' time (both bits)
            if (down && !_climbingDown) _climbDownAt = Time.time;
            _climbingDown = down;
            SetBool(HClimbDown, down);
            if (down && _params.Contains(HClimbDownTime))
                _anim.SetFloat(HClimbDownTime, 1f - Mathf.Clamp01((Time.time - _climbDownAt) / Mathf.Max(0.1f, cfg.ladderMountSeconds)));
            SetBool(HTurnLeft, _turnStep < 0);
            SetBool(HTurnRight, _turnStep > 0);
            if (_turnStep != 0 && _params.Contains(HTurnRate)) _anim.SetFloat(HTurnRate, _turnRate);
            // Emotes (session 14): a dance over the whole body, the gun put away
            if (_params.Contains(HEmote)) _anim.SetInteger(HEmote, s.Has(SnapFlags.Emote) ? s.emote : 0);
            // Down after a blast: Invector's get-up, from the back or the front by which way the fling tipped them
            SetBool(HDownBack, _flungBack);
            SetBool(HDown, s.Has(SnapFlags.Down));

            // The torso and head follow the aim while a gun is out on foot; with a third-person camera, unarmed too
            // (the feet stay planted while the aim turns, TurnOnSpot)
            bool free = (s.mode == FighterMode.Ground || s.mode == FighterMode.Deck) &&
                        !s.Has(SnapFlags.Hanging | SnapFlags.Climbing | SnapFlags.WallClimb | SnapFlags.Ladder | SnapFlags.Sprinting | SnapFlags.Flung | SnapFlags.Emote | SnapFlags.Down);
            bool aim = free && s.gun != GunKind.None && s.mode == FighterMode.Ground;
            float look = aim ? 1f : free && _turnOnSpot && CannonSettings.Current.turnOnSpot ? 0.75f : 0f;
            // A rider's head and shoulders turn to where the board goes
            if (_riding && free) look = 0.8f;
            AimWeight = Mathf.MoveTowards(AimWeight, look, Time.deltaTime * 4f);
            AimPoint = transform.position + Vector3.up * (1.35f * Size) + FighterInput.YawToDirection(_riding ? _yawShown - BoardStance : s.yaw) * 10f;
            // A hit freezes the pose for a blink (hit-stop) and squashes the body, cartoon style
            _anim.speed = (Time.time < _hitStopUntil ? 0.05f : 1f) * TimeScale;
        }

        private void SetFloat(int h, float v)
        {
            if (_params.Contains(h)) _anim.SetFloat(h, v, 0.08f, Time.deltaTime);
        }

        private void SetBool(int h, bool v)
        {
            if (_params.Contains(h)) _anim.SetBool(h, v);
        }

        private void Trigger(int h)
        {
            if (_anim != null && _params.Contains(h)) _anim.SetTrigger(h);
        }

        private void ShowGun(GunKind kind)
        {
            if (kind == _gunShown) return;
            _gunShown = kind;
            if (_gun != null) GreyboxKit.Kill(_gun);
            _gun = null;
            _gunModel = null;
            _holdPosed = false;
            if (_toyGun != null) _toyGun.gameObject.SetActive(kind != GunKind.None);
            FighterKit kit = FighterKit.Current;
            FighterKit.GunModel m = kit != null ? kit.Gun(kind) : null;
            if (m == null || _hand == null) return;
            _gunModel = m;
            _gun = new GameObject("Gun " + kind);
            _gun.transform.SetParent(transform, false);
            GameObject inst = Instantiate(m.prefab, _gun.transform, false);
            foreach (Collider c in inst.GetComponentsInChildren<Collider>()) GreyboxKit.Kill(c);
            // Lay the prefab's own muzzle and up axes along the holder's forward and up, grip at the origin
            inst.transform.localRotation = Quaternion.Inverse(Quaternion.LookRotation(m.forward, m.up));
            inst.transform.localScale = Vector3.one * (m.scale * Size);
            inst.transform.localPosition = -(inst.transform.localRotation * (m.grip * m.scale * Size));
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // A gun modelled in Blender (session 19: the bazooka) comes without materials: painted by its colour roles
            if (System.Array.Exists(inst.GetComponentsInChildren<Renderer>(), r => r.sharedMaterial == null))
                PropKit.Paint(inst, new Color(0.42f, 0.5f, 0.26f), new Color(0.95f, 0.75f, 0.2f), false, false);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (_body != null && !_ragdoll && _squash > 0.001f)
            {
                float k = Mathf.Sin(_squash * Mathf.PI) * 0.12f;
                _body.localScale = new Vector3(1f + k, 1f - k, 1f + k) * BodyScale;
                _squash = Mathf.MoveTowards(_squash, 0f, dt * 5f);
                if (_squash <= 0.001f) _body.localScale = Vector3.one * BodyScale;
            }
            if (_gun == null || _hand == null || !_gun.activeSelf) return;
            // Where the palms are on the drawn pose, for the next frame's hand goals
            Vector3 palm = Palm(_hand, _lowerArm);
            _palm = palm - _hand.position;
            if (_handL != null) _palmL = Palm(_handL, _lowerArmL) - _handL.position;
            // Held out in both hands (HoldGun), or riding in the right palm along the aim during a reload, throw or punch
            Vector3 fwd = FighterInput.YawToDirection(_state.yaw);
            Quaternion inHand = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(-14f * _recoil, 0f, 0f);
            Vector3 handPos = palm - fwd * (0.12f * _recoil);
            if (_hold > 0.001f && _holdPosed)
                _gun.transform.SetPositionAndRotation(Vector3.Lerp(handPos, transform.TransformPoint(_holdPos), _hold),
                    Quaternion.Slerp(inHand, transform.rotation * _holdRot, _hold));
            else _gun.transform.SetPositionAndRotation(handPos, inHand);
            _recoil = Mathf.MoveTowards(_recoil, 0f, dt * 9f);
        }

        /// <summary>The middle of the palm: between the wrist and the finger roots (the rig's hand children), or a hand's length along the forearm.</summary>
        private static Vector3 Palm(Transform hand, Transform lowerArm)
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            float reach = 0.22f * Size;
            for (int i = 0; i < hand.childCount; i++)
            {
                Vector3 p = hand.GetChild(i).position;
                if ((p - hand.position).sqrMagnitude > reach * reach) continue;
                sum += p;
                n++;
            }
            if (n > 0) return Vector3.Lerp(hand.position, sum / n, 0.75f);
            Vector3 along = lowerArm != null ? (hand.position - lowerArm.position).normalized : Vector3.zero;
            return hand.position + along * (0.07f * Size);
        }

        /// <summary>Long guns held at the shoulder (the rifle shots and reloads on the upper body: the animator's Heavy).</summary>
        public static bool Long(GunKind g) =>
            g == GunKind.AK47 || g == GunKind.Shotgun || g == GunKind.DoubleBarrel || g == GunKind.M16 || g == GunKind.Dragunov || g == GunKind.Minigun || g == GunKind.M79 ||
            g == GunKind.Bazooka;

        /// <summary>
        /// Both hands on the gun (called by FighterIK in the base layer's IK pass, owner 2026-12-01: the guns were not
        /// set in the hands). The gun is held in front of the chest along the aim, a rifle at the shoulder and a pistol
        /// out in both hands, or low across the body while sprinting; the right palm goes to its grip and the left to
        /// its fore-end (round the right hand on a pistol). While the upper-body layer plays a reload, throw or punch,
        /// the clip has the arms and the gun rides in the right hand.
        /// </summary>
        internal void HoldGun(Animator anim)
        {
            bool free = anim.layerCount < 2 || (anim.GetCurrentAnimatorStateInfo(1).IsName("Empty") && !anim.IsInTransition(1));
            bool can = free && _gun != null && _gun.activeSelf && _gunModel != null && _chest != null && _handL != null && !_ragdoll &&
                       _state.mode == FighterMode.Ground && !_state.Has(SnapFlags.Flung);
            _hold = Mathf.MoveTowards(_hold, can ? 1f : 0f, Time.deltaTime * (can ? 5f : 12f));
            if (_hold <= 0.001f || _gunModel == null || _chest == null)
            {
                anim.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
                anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
                anim.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0f);
                anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
                return;
            }

            float k = Size;
            bool sprint = _state.Has(SnapFlags.Sprinting) || _riding;
            Quaternion aim = Quaternion.Euler(0f, sprint ? _yawShown : _state.yaw, 0f);
            // Grip offsets from the chest in the aim's frame (right, up, forward; m on a 1.8 m figure)
            Vector3 o;
            Quaternion rot = aim;
            switch (_gunShown)
            {
                case GunKind.AK47:
                case GunKind.Shotgun:
                case GunKind.DoubleBarrel:
                case GunKind.M16:
                case GunKind.Dragunov:
                case GunKind.Minigun:
                case GunKind.M79: o = new Vector3(0.15f, -0.05f, 0.3f); break;
                // On the shoulder: higher and further back than a rifle
                case GunKind.Bazooka: o = new Vector3(0.17f, 0.06f, 0.12f); break;
                case GunKind.Uzi:
                case GunKind.Tech9: o = new Vector3(0.11f, -0.02f, 0.38f); break;
                default: o = new Vector3(0.04f, 0.05f, 0.5f); break;
            }
            if (sprint)
            {
                // Low ready: muzzle down and across the body
                o = new Vector3(0.12f, -0.22f, 0.26f);
                rot = aim * Quaternion.Euler(32f, -28f, 0f);
            }
            rot *= Quaternion.Euler(-10f * _recoil, 0f, 0f);
            Vector3 fwd = rot * Vector3.forward, up = rot * Vector3.up, right = rot * Vector3.right;
            Vector3 grip = _chest.position + aim * (o * k) - fwd * (0.1f * k * _recoil);
            _holdPos = transform.InverseTransformPoint(grip);
            _holdRot = Quaternion.Inverse(transform.rotation) * rot;
            _holdPosed = true;

            // The left palm on the fore-end, a share of the gun's length ahead of the grip; on a revolver round the right hand
            float length = _gunModel.length * _gunModel.scale * k;
            Vector3 left = _gunShown switch
            {
                GunKind.AK47 or GunKind.M16 or GunKind.Dragunov or GunKind.Minigun => grip + fwd * (length * 0.42f) - up * (0.02f * k),
                GunKind.Shotgun or GunKind.DoubleBarrel or GunKind.M79 => grip + fwd * (length * 0.47f) - up * (0.03f * k),
                GunKind.Bazooka => grip + fwd * (length * 0.3f) - up * (0.06f * k),
                GunKind.Uzi or GunKind.Tech9 => grip + fwd * (length * 0.3f) - up * (0.03f * k),
                _ => grip - right * (0.05f * k) - up * (0.03f * k),
            };
            anim.SetIKPositionWeight(AvatarIKGoal.RightHand, _hold);
            anim.SetIKPosition(AvatarIKGoal.RightHand, grip - _palm);
            anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, _hold);
            anim.SetIKPosition(AvatarIKGoal.LeftHand, left - _palmL);
            // Elbows out and down, so the arms frame the gun instead of folding inward
            Vector3 side = transform.right;
            anim.SetIKHintPositionWeight(AvatarIKHint.RightElbow, _hold * 0.6f);
            anim.SetIKHintPosition(AvatarIKHint.RightElbow, _chest.position + (side * 0.45f - Vector3.up * 0.32f) * k);
            anim.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, _hold * 0.6f);
            anim.SetIKHintPosition(AvatarIKHint.LeftElbow, _chest.position + (-side * 0.42f - Vector3.up * 0.38f) * k);
        }

        /// <summary>How much bigger than life the fighters are drawn (CannonSettings.fighterScale).</summary>
        private static float Size => CannonSettings.Current.fighterScale;

        private float BodyScale => (_anim != null ? _bodyScale : 1f) * Size;

        public Vector3 Muzzle
        {
            get
            {
                if (_gun != null && _gunModel != null && _gun.activeSelf) return _gun.transform.position + _gun.transform.forward * (_gunModel.length * _gunModel.scale * 0.7f);
                return transform.position + Vector3.up * (1.25f * Size) + transform.forward * 0.6f;
            }
        }

        /// <summary>For the editor's preview renders: the eased states (the two-handed hold, the parachute) at their end at once.</summary>
        public void SettleForPreview()
        {
            _hold = 1f;
            _chute = 1f;
        }

        /// <summary>A shot: the gun kicks back (no shot clip restart on every bullet, which made walking and shooting judder).</summary>
        public void OnShot() => _recoil = 1f;
        public void OnReload() => Trigger(HReload);
        public void OnThrow() => Trigger(HThrow);
        public void OnPunch() => Trigger(HPunch);

        /// <summary>
        /// Hit (GDD "Getting hit": light, medium and heavy flinches): a flash, a squash, a blink of hit-stop, and the body
        /// snapped away from <paramref name="from"/> by more the harder the hit, springing back (drawn here: the
        /// UFE hit clips keep a fighting game's side-on stance).
        /// </summary>
        public void OnHit(Vector3? from = null, float damage = 15f)
        {
            _squash = 1f;
            _hitStopUntil = Time.time + 0.06f;
            if (from.HasValue)
            {
                Vector3 away = transform.InverseTransformDirection(transform.position - from.Value);
                away.y = 0f;
                if (away.sqrMagnitude > 1e-4f)
                {
                    away.Normalize();
                    float k = Mathf.Lerp(6f, 20f, Mathf.Clamp01(damage / 40f));
                    _flinch = new Vector2(away.z * k, -away.x * k);
                }
            }
            if (_skin == null) return;
            _mpb.Clear();
            if (_kadeo) Outfits.Regions(_mpb, Look, OwnColours);
            _mpb.SetColor("_EmissionColor", new Color(0.9f, 0.9f, 0.9f));
            _skin.SetPropertyBlock(_mpb);
            _flashUntil = Time.time + 0.08f;
        }

        /// <summary>Flops into a ragdoll, pushed away from <paramref name="from"/> (zero: straight down).</summary>
        public void KnockOut(Vector3 from)
        {
            if (_ragdoll) return;
            _ragdoll = true;
            _outAt = Time.time;
            SetTargeted(false);
            if (_body != null && _anim != null)
            {
                _body.localRotation = Quaternion.identity;
                _body.localPosition = Vector3.zero;
            }
            if (_gun != null) _gun.SetActive(false);
            if (_umbrella != null) _umbrella.SetActive(false);
            if (_anim == null || !_anim.isHuman)
            {
                if (_body != null) _body.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                return;
            }
            List<Rigidbody> bodies = Ragdoll.Build(_anim, 70f);
            _anim.enabled = false;
            Vector3 push = from == Vector3.zero ? Vector3.zero : (transform.position - from).normalized;
            push.y = 0f;
            foreach (Rigidbody rb in bodies) rb.AddForce((push * 3f + Vector3.up * 2f) * rb.mass, ForceMode.Impulse);
        }
    }
}
