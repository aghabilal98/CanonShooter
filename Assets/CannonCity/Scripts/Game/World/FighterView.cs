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
                Throw = "Throw", Punch = "Punch", Land = "Land", Heavy = "Heavy";
        }

        private static readonly int HMoveX = Animator.StringToHash(Params.MoveX), HMoveZ = Animator.StringToHash(Params.MoveZ),
            HSpeed = Animator.StringToHash(Params.Speed), HArmed = Animator.StringToHash(Params.Armed),
            HCrouch = Animator.StringToHash(Params.Crouch), HGrounded = Animator.StringToHash(Params.Grounded),
            HFlying = Animator.StringToHash(Params.Flying), HSprint = Animator.StringToHash(Params.Sprint),
            HShoot = Animator.StringToHash(Params.Shoot), HReload = Animator.StringToHash(Params.Reload),
            HThrow = Animator.StringToHash(Params.Throw), HPunch = Animator.StringToHash(Params.Punch),
            HLand = Animator.StringToHash(Params.Land), HHeavy = Animator.StringToHash(Params.Heavy);

        public int Index { get; private set; }
        public bool IsMe { get; private set; }
        public Vector3 Position => transform.position;
        public SnapFighter State => _state;

        private Transform _body;
        private Animator _anim;
        private readonly HashSet<int> _params = new HashSet<int>();
        private Transform _hand;
        private GameObject _gun;
        private GunKind _gunShown = (GunKind)255;
        private FighterKit.GunModel _gunModel;
        private TextMeshPro _tag;
        private GameObject _umbrella;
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

        public static FighterView Create(Transform parent, int index, string name, bool isMe, Outfits.Look look)
        {
            GameObject go = new GameObject("Fighter " + index);
            go.transform.SetParent(parent, false);
            FighterView v = go.AddComponent<FighterView>();
            v.Index = index;
            v.IsMe = isMe;
            v.Build(name, look);
            return v;
        }

        private void Build(string displayName, Outfits.Look look)
        {
            FighterKit kit = FighterKit.Current;
            if (kit != null && kit.model != null)
            {
                GameObject model = Instantiate(kit.model, transform, false);
                model.name = "Body";
                model.transform.localScale = Vector3.one * kit.scale;
                _body = model.transform;
                _anim = model.GetComponentInChildren<Animator>();
                if (_anim == null) _anim = model.AddComponent<Animator>();
                _anim.applyRootMotion = false;
                _anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                Outfits.Dress(model, _anim, look);
                _anim.runtimeAnimatorController = kit.animator;
                if (kit.animator != null)
                    foreach (AnimatorControllerParameter p in _anim.parameters) _params.Add(p.nameHash);
                _hand = _anim.isHuman ? _anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
                _skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            }
            else BuildToy(look);

            _renderers = GetComponentsInChildren<Renderer>(true);
            _mpb = new MaterialPropertyBlock();
            if (!IsMe)
            {
                _tag = GreyboxKit.Label(transform, displayName, Vector3.up * 2.4f, Vector3.forward, 4.5f, Color.white);
                _tag.outlineWidth = 0.3f;
            }
            BuildUmbrella(look.top);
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
            _umbrella.transform.localPosition = new Vector3(0f, 2.1f, 0f);
            Mesh canopy = GreyboxKit.LatheY("Umbrella", new[] { new Vector2(1.3f, 0f), new Vector2(1.0f, 0.35f), new Vector2(0.5f, 0.6f), new Vector2(0.02f, 0.7f) }, 12);
            GameObject top = GreyboxKit.MeshObject(_umbrella.transform, "Canopy", canopy, GreyboxKit.Toon(Color.Lerp(colour, Color.white, 0.3f)));
            top.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            GreyboxKit.Box(_umbrella.transform, "Stick", new Vector3(0f, 0.3f, 0f), new Vector3(0.05f, 1.3f, 0.05f), Quaternion.identity, GreyboxKit.Toon(new Color(0.3f, 0.2f, 0.15f)));
            _umbrella.SetActive(false);
        }

        /// <summary>Moves and animates the fighter to this frame's state.</summary>
        public void Apply(in SnapFighter s, float dt, Camera cam, Vector3 focus)
        {
            FighterMode before = _state.mode;
            _state = s;
            if (s.mode == FighterMode.Out)
            {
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
            Vector3 v = dt > 0f ? (pos - _lastPos) / dt : Vector3.zero;
            if (v.sqrMagnitude > 900f) v = Vector3.zero; // a jump in position (launch, landing)
            _vel = Vector3.Lerp(_vel, v, 1f - Mathf.Exp(-dt * 14f));
            _lastPos = pos;
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0f, s.yaw, 0f);

            bool hidden = s.mode == FighterMode.Cannon;
            if (_body != null && _body.gameObject.activeSelf == hidden) _body.gameObject.SetActive(!hidden);
            if (_gun != null) _gun.SetActive(!hidden && s.mode != FighterMode.Flying);

            // The umbrella pops open on the way down, just before touchdown (GDD)
            bool umbrella = s.mode == FighterMode.Flying && _vel.y < -2f && pos.y < 14f;
            if (_umbrella.activeSelf != umbrella) _umbrella.SetActive(umbrella);

            if (_tag != null)
            {
                bool show = !hidden && (focus - pos).sqrMagnitude < 40f * 40f;
                if (_tag.gameObject.activeSelf != show) _tag.gameObject.SetActive(show);
                if (show && cam != null) _tag.transform.rotation = cam.transform.rotation;
            }

            if (before == FighterMode.Flying && s.mode == FighterMode.Ground) Trigger(HLand);
            Animate(s);
            ShowGun(s.mode == FighterMode.Ground || s.mode == FighterMode.Deck ? s.gun : GunKind.None);

            if (_flashUntil > 0f && Time.time > _flashUntil)
            {
                _flashUntil = 0f;
                if (_skin != null) _skin.SetPropertyBlock(null);
            }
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
            SetFloat(HMoveX, local.x / cfg.runSpeed);
            SetFloat(HMoveZ, local.z / cfg.runSpeed);
            SetFloat(HSpeed, speed);
            SetBool(HArmed, s.gun != GunKind.None);
            SetBool(HHeavy, s.gun == GunKind.AK47 || s.gun == GunKind.Shotgun);
            SetBool(HCrouch, s.Has(SnapFlags.Crouched));
            SetBool(HSprint, s.Has(SnapFlags.Sprinting));
            SetBool(HGrounded, s.mode == FighterMode.Flying ? false : s.Has(SnapFlags.Grounded) || s.mode == FighterMode.Deck);
            SetBool(HFlying, s.mode == FighterMode.Flying || s.Has(SnapFlags.Flung));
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
            inst.transform.localScale = Vector3.one * m.scale;
            inst.transform.localPosition = -(inst.transform.localRotation * (m.grip * m.scale));
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void LateUpdate()
        {
            // The gun follows the right hand but always points along the aim, where the shots go
            if (_gun == null || _hand == null || !_gun.activeSelf) return;
            Vector3 fwd = transform.forward;
            _gun.transform.SetPositionAndRotation(_hand.position + fwd * 0.05f, Quaternion.LookRotation(fwd, Vector3.up));
        }

        public Vector3 Muzzle
        {
            get
            {
                if (_gun != null && _gunModel != null && _gun.activeSelf) return _gun.transform.position + _gun.transform.forward * (_gunModel.length * _gunModel.scale * 0.7f);
                return transform.position + Vector3.up * 1.25f + transform.forward * 0.6f;
            }
        }

        public void OnShot() => Trigger(HShoot);
        public void OnReload() => Trigger(HReload);
        public void OnThrow() => Trigger(HThrow);
        public void OnPunch() => Trigger(HPunch);

        public void OnHit()
        {
            if (_skin == null) return;
            _mpb.Clear();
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
