using System;
using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// The art a fighter is drawn with, in one asset (Resources/FighterKit, made by the editor menu Cannon City/Build
    /// Fighter Kit): the shared fat-guy body, its animator (Invector, Mixamo and UFE clips), the outfit material and
    /// the gun models. Only what this asset references ships in a build. Without it fighters are drawn as toy
    /// figures made of boxes, so a fresh checkout still plays.
    /// </summary>
    [CreateAssetMenu(fileName = "FighterKit", menuName = "Cannon City/Fighter Kit")]
    public sealed class FighterKit : ScriptableObject
    {
        public const string ResourcePath = "FighterKit";

        [Serializable]
        public sealed class GunModel
        {
            public GunKind kind;
            public GameObject prefab;
            [Tooltip("Scale that gives the gun its length in the hand.")]
            public float scale = 1f;
            [Tooltip("In the prefab's own (unscaled) space: towards the muzzle, up, and its length.")]
            public Vector3 forward = Vector3.forward, up = Vector3.up;
            public float length = 1f;
            [Tooltip("The grip point in the prefab's own space (where the right hand holds it).")]
            public Vector3 grip;
        }

        [Header("Body (humanoid, Read/Write on for the outfits)")]
        public GameObject model;
        [Tooltip("Scale that makes the model about 1.8 m tall.")]
        public float scale = 1f;
        public RuntimeAnimatorController animator;
        [Tooltip("White toon material the outfits are painted on with vertex colours (see Outfits).")]
        public Material outfitMaterial;

        [Header("Kadeo (session 10; CannonSettings.fighterBody picks him)")]
        [Tooltip("Kadeo, the owner's character from Fun-Factory, as one skinned mesh (Generated/Kadeo, made by KadeoKitBuilder): outfit, face and ink-outline submeshes.")]
        public GameObject kadeoModel;
        [Tooltip("Scale that makes Kadeo 1.8 m tall, like the fat guy (the hand and gun poses are tuned for that).")]
        public float kadeoScale = 1f;

        [Header("Guns")]
        public List<GunModel> guns = new List<GunModel>();

        private static FighterKit _current;
        private static bool _looked;

        public static FighterKit Current
        {
            get
            {
                if (_current == null && !_looked)
                {
                    _looked = true;
                    _current = Resources.Load<FighterKit>(ResourcePath);
                }
                return _current;
            }
        }

        public GunModel Gun(GunKind kind)
        {
            for (int i = 0; i < guns.Count; i++)
                if (guns[i] != null && guns[i].kind == kind && guns[i].prefab != null) return guns[i];
            return null;
        }
    }

    /// <summary>
    /// Builds a ragdoll on a humanoid's bones at runtime (Rigidbody, collider and CharacterJoint per part), so any
    /// Mixamo character falls over properly without a ragdoll prefab (from Ricochet Rush). Used only by the view:
    /// a knocked-out fighter's body flops, the rules never see it.
    /// </summary>
    public static class Ragdoll
    {
        private enum Shape { Box, Capsule, Sphere }

        private static readonly (HumanBodyBones bone, HumanBodyBones parent, HumanBodyBones end, float mass, Shape shape)[] Parts =
        {
            (HumanBodyBones.Hips, HumanBodyBones.LastBone, HumanBodyBones.Spine, 0.18f, Shape.Box),
            (HumanBodyBones.Spine, HumanBodyBones.Hips, HumanBodyBones.Head, 0.26f, Shape.Box),
            (HumanBodyBones.Head, HumanBodyBones.Spine, HumanBodyBones.LastBone, 0.08f, Shape.Sphere),
            (HumanBodyBones.LeftUpperArm, HumanBodyBones.Spine, HumanBodyBones.LeftLowerArm, 0.04f, Shape.Capsule),
            (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftHand, 0.03f, Shape.Capsule),
            (HumanBodyBones.RightUpperArm, HumanBodyBones.Spine, HumanBodyBones.RightLowerArm, 0.04f, Shape.Capsule),
            (HumanBodyBones.RightLowerArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightHand, 0.03f, Shape.Capsule),
            (HumanBodyBones.LeftUpperLeg, HumanBodyBones.Hips, HumanBodyBones.LeftLowerLeg, 0.1f, Shape.Capsule),
            (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftFoot, 0.06f, Shape.Capsule),
            (HumanBodyBones.RightUpperLeg, HumanBodyBones.Hips, HumanBodyBones.RightLowerLeg, 0.1f, Shape.Capsule),
            (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightFoot, 0.06f, Shape.Capsule),
        };

        public static List<Rigidbody> Build(Animator anim, float totalMass)
        {
            var bodies = new List<Rigidbody>();
            var byBone = new Dictionary<HumanBodyBones, Rigidbody>();
            if (anim == null || !anim.isHuman) return bodies;
            foreach (var part in Parts)
            {
                Transform t = anim.GetBoneTransform(part.bone);
                if (t == null) continue;
                Rigidbody rb = t.gameObject.AddComponent<Rigidbody>();
                rb.mass = totalMass * part.mass;
                rb.linearDamping = 0.05f;
                rb.angularDamping = 0.8f;
                byBone[part.bone] = rb;
                bodies.Add(rb);

                Transform end = part.end == HumanBodyBones.LastBone ? null : anim.GetBoneTransform(part.end);
                Vector3 local = end != null ? t.InverseTransformPoint(end.position) : Vector3.up * (0.12f / Mathf.Max(0.0001f, t.lossyScale.y));
                float length = Mathf.Max(0.0001f, local.magnitude);
                int axis = Mathf.Abs(local.x) > Mathf.Abs(local.y) ? (Mathf.Abs(local.x) > Mathf.Abs(local.z) ? 0 : 2) : (Mathf.Abs(local.y) > Mathf.Abs(local.z) ? 1 : 2);
                switch (part.shape)
                {
                    case Shape.Capsule:
                        CapsuleCollider c = t.gameObject.AddComponent<CapsuleCollider>();
                        c.direction = axis;
                        c.center = local * 0.5f;
                        c.height = length;
                        c.radius = length * 0.26f;
                        break;
                    case Shape.Sphere:
                        SphereCollider s = t.gameObject.AddComponent<SphereCollider>();
                        s.radius = length;
                        s.center = local * 0.6f;
                        break;
                    default:
                        BoxCollider b = t.gameObject.AddComponent<BoxCollider>();
                        Vector3 size = Vector3.one * length * 1.1f;
                        size[axis] = length;
                        b.size = size;
                        b.center = local * 0.5f;
                        break;
                }

                if (part.parent != HumanBodyBones.LastBone && byBone.TryGetValue(part.parent, out Rigidbody parentBody))
                {
                    CharacterJoint j = t.gameObject.AddComponent<CharacterJoint>();
                    j.connectedBody = parentBody;
                    j.enableProjection = true;
                    j.lowTwistLimit = new SoftJointLimit { limit = -30f };
                    j.highTwistLimit = new SoftJointLimit { limit = 40f };
                    j.swing1Limit = new SoftJointLimit { limit = 45f };
                    j.swing2Limit = new SoftJointLimit { limit = 30f };
                }
            }
            return bodies;
        }
    }
}
