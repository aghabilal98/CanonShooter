using System;
using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// Every piece of third-party art the levels use, in one asset (Resources/CityKit, filled by the editor menu
    /// Cannon City/Build City Kit from Assets/ThirdParty). Only what this asset references ships in a build.
    /// Packs come at different scales (Polygon Mini City is a miniature), so each piece carries the scale that makes
    /// it real size, and its footprint at that scale.
    /// </summary>
    [CreateAssetMenu(fileName = "CityKit", menuName = "Cannon City/City Kit")]
    public sealed class CityKit : ScriptableObject
    {
        public const string ResourcePath = "CityKit";

        [Serializable]
        public sealed class Piece
        {
            public GameObject prefab;
            public float scale = 1f;
            /// <summary>Size at <see cref="scale"/>: x across the street front, y up, z depth.</summary>
            public Vector3 size;
            /// <summary>Centre of the bounds relative to the pivot at <see cref="scale"/>, with y = the bounds' bottom.</summary>
            public Vector3 baseOffset;
            /// <summary>Extra yaw so the piece's front faces the street.</summary>
            public float yaw;
            /// <summary>How far to sink it into the ground (Mini City buildings stand on a diorama plinth).</summary>
            public float sink;
        }

        [Header("Street")]
        public List<Piece> buildings = new List<Piece>();
        public List<Piece> tallBuildings = new List<Piece>();
        public List<Piece> streetLights = new List<Piece>();
        public List<Piece> trees = new List<Piece>();
        public List<Piece> sidewalkProps = new List<Piece>();
        public List<Piece> rooftopProps = new List<Piece>();
        public List<Piece> cars = new List<Piece>();
        public List<Piece> bigVehicles = new List<Piece>();
        public Piece trafficLight;
        public Piece busStop;
        public Piece hotdogCart;
        public Piece deliveryTruck;
        public List<Piece> clouds = new List<Piece>();
        [Tooltip("Procedural sky (made by Build City Kit).")]
        public Material skybox;

        [Header("Gameplay pieces")]
        public Piece barrel;
        [Tooltip("Pocket Sniper's red skull-and-crossbones barrel texture on the toon shader.")]
        public Material barrelMaterial;
        public Piece crate;
        [Tooltip("The player's rifle (Low Poly Guns Dragunov), scaled to about 1.25 m long; its longest axis is the barrel.")]
        public Piece sniperRifle;

        [Header("The player")]
        [Tooltip("Pocket Sniper's own player, the hero (humanoid; the prone clips were made for it).")]
        public GameObject playerModel;
        public float playerScale = 1.3f;
        [Tooltip("In the rifle prefab's own (unscaled) space: towards the muzzle, up, the scope's eyepiece, and its length. Measured by Build City Kit.")]
        public Vector3 rifleForward = Vector3.forward;
        public Vector3 rifleUp = Vector3.up;
        public Vector3 rifleEye;
        public float rifleLength = 1f;

        /// <summary>A gun the player can own: the first is his starting rifle, the rest are won in the weapon crate.</summary>
        [Serializable]
        public sealed class Gun
        {
            public string title;
            [Tooltip("What it gives, as the unlock card says it.")]
            public string perk;
            [Tooltip("Extra Power at the start of every shot.")]
            public int powerBonus;
            [Tooltip("Aim assist range multiplier on top of 1 (0.4 = 40% wider).")]
            public float assistBonus;
            public GameObject prefab;
            [Tooltip("Scale that makes it about 1.25 m long.")]
            public float scale = 1f;
            [Tooltip("In the prefab's own (unscaled) space: towards the muzzle, up, the eyepiece (or rear sight), and its length.")]
            public Vector3 forward = Vector3.forward, up = Vector3.up, eye;
            public float length = 1f;
        }

        [Header("Guns")]
        public List<Gun> guns = new List<Gun>();

        [Header("Characters (humanoid, Mixamo clips)")]
        public GameObject characterModel;
        public float characterScale = 1.25f;
        public RuntimeAnimatorController characterAnimator;
        public Material enemyMaterial;
        public Material bossMaterial;
        public List<Material> civilianMaterials = new List<Material>();

        [Tooltip("White toon material the character outfits are painted on with vertex colours (see Outfits).")]
        public Material outfitMaterial;

        [Header("Look")]
        [Tooltip("Post-processing (bloom, tonemapping, colour grading, vignette), made by Cannon City/Set Up URP.")]
        public UnityEngine.Rendering.VolumeProfile postProfile;
        [Tooltip("The art packs' own materials (dull PBR) ...")]
        public List<Material> lookFrom = new List<Material>();
        [Tooltip("... and the bright toon materials placed pieces get instead (same textures).")]
        public List<Material> lookTo = new List<Material>();

        [NonSerialized] private Dictionary<Material, Material> _look;

        /// <summary>Swaps every material on a freshly placed piece for its toon version.</summary>
        public void ApplyLook(GameObject go)
        {
            if (lookFrom.Count == 0 || go == null) return;
            if (_look == null)
            {
                _look = new Dictionary<Material, Material>();
                for (int i = 0; i < lookFrom.Count && i < lookTo.Count; i++)
                    if (lookFrom[i] != null && lookTo[i] != null) _look[lookFrom[i]] = lookTo[i];
            }
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !_look.TryGetValue(mats[i], out Material to)) continue;
                    mats[i] = to;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        /// <summary>Forget the swap table (the editor rebuilds the lists).</summary>
        public void ResetLook() => _look = null;

        [Header("Effects")]
        public GameObject hitEffect;
        public GameObject killPopEffect;
        public GameObject explosionEffect;
        public GameObject muzzleEffect;
        public GameObject sparkEffect;
        public GameObject dustEffect;
        public GameObject confettiEffect;
        public GameObject sparkleEffect;
        public GameObject startleEffect;
        public GameObject glassWindow;

        [Header("Sounds")]
        public AudioClip rifleShot;
        public AudioClip bodyHit;
        public AudioClip explosion;
        public AudioClip headshot;
        public AudioClip glassBreak;
        public AudioClip levelComplete;
        public AudioClip missed;
        public List<AudioClip> extra = new List<AudioClip>();

        private static CityKit _current;

        public static CityKit Current => _current != null ? _current : (_current = Resources.Load<CityKit>(ResourcePath));

        public Piece Pick(List<Piece> list, System.Random rng) => list.Count == 0 ? null : list[rng.Next(list.Count)];
    }
}
