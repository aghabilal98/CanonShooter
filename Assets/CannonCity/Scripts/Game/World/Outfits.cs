using System.Collections.Generic;
using UnityEngine;

namespace CannonCity
{
    public enum OutfitStyle { Citizen, Thug, Boss, Hostage }

    /// <summary>
    /// Clothes for the one character model everybody shares. The mesh is painted with vertex colours by body part
    /// (worked out once from its bone weights: head, torso, arms, hands, legs, feet, plus hair on the top and back of
    /// the head and a belt at the waist), so every look is a recoloured copy of the mesh drawn with one white toon
    /// material. A small "gear" mesh rides on the head bone: eyes for everyone, a robber's beanie and eye mask for
    /// thugs, a top hat and moustache for the boss, a ponytail and bow for the hostage.
    /// Needs the model imported with Read/Write on (Build City Kit sets it); without it callers keep flat colours.
    /// </summary>
    public static class Outfits
    {
        private enum Part : byte { Skin, Head, Top, Belt, Sleeve, Forearm, Hands, Pants, Shin, Shoes }

        public struct Look
        {
            public Color skin, hair, top, belt, sleeve, forearm, hands, pants, shin, shoes;
            /// <summary>0 bald (or under a hat), about 0.4 short hair, 1 long hair down the back.</summary>
            public float hairCover;
            public OutfitStyle style;
            public int variant;
        }

        private static Mesh _source;
        private static Part[] _parts;
        /// <summary>Head vertices: height in the head, 0 chin to 1 crown; -1 for the rest of the body.</summary>
        private static float[] _headY;
        /// <summary>Head vertices: -1 back of the head to 1 the face.</summary>
        private static float[] _headZ;
        private static bool _analysed;
        /// <summary>The head's centre and size in the model's own space, in the rest pose.</summary>
        private static Vector3 _headCenter, _headSize;
        private static readonly Dictionary<string, Mesh> _meshes = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, Mesh> _gear = new Dictionary<string, Mesh>();
        private static Material _material;

        private static readonly Color[] SkinTones = { Hex(0xFFDCB8), Hex(0xF3C49B), Hex(0xDDA472), Hex(0xB07548), Hex(0x7A4A2C) };
        private static readonly Color[] HairColours = { Hex(0x2B1E17), Hex(0x5B3A22), Hex(0xD9B04C), Hex(0xA8452B), Hex(0x161616), Hex(0x9C9C9C) };
        // Citizens never wear thug charcoal-and-red or target gold
        private static readonly Color[] Tops =
        {
            Hex(0x4FC3F7), Hex(0x7FD17F), Hex(0xB57EDC), Hex(0x4DB6AC), Hex(0x7986CB), Hex(0xF48FB1), Hex(0xFFFFFF), Hex(0xFFB74D),
            Hex(0xAED581), Hex(0x64B5F6), Hex(0xFF8A65), Hex(0x90CAF9)
        };
        private static readonly Color[] Trousers = { Hex(0x3F6FB5), Hex(0x2B3A55), Hex(0xC8B28A), Hex(0x5D5D66), Hex(0x303036), Hex(0x6D8F4E) };
        private static readonly Color[] ShoeColours = { Hex(0x222226), Hex(0x6D4C41), Hex(0xF2F2F2), Hex(0xD84B4B) };
        private static readonly Color[] BossTops =
        {
            Hex(0xF2B92A), Hex(0xA94732), Hex(0x197E72), Hex(0x344B72), Hex(0x8D354C), Hex(0x56A8B0),
            Hex(0x593D78), Hex(0x5A4437), Hex(0xB87437), Hex(0x244C62), Hex(0x40834D), Hex(0xAA3157)
        };
        private static readonly Color[] BossPants =
        {
            Hex(0x1E1E26), Hex(0x30252A), Hex(0x293735), Hex(0x252A38), Hex(0x34252C), Hex(0x354C50),
            Hex(0x30293C), Hex(0x282522), Hex(0x553B2B), Hex(0x1F3038), Hex(0x26352A), Hex(0x34303E)
        };
        private static readonly Color[] BossHair =
        {
            Hex(0x1E1A18), Hex(0x302019), Hex(0x1C2520), Hex(0x24262A), Hex(0x301D22), Hex(0x34464A),
            Hex(0x201B27), Hex(0xE5D5C1), Hex(0x3B2418), Hex(0x202A30), Hex(0x3B2C1B), Hex(0x4A1D39)
        };

        public static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        /// <summary>A random everyday look for a citizen.</summary>
        public static Look Citizen(System.Random rng)
        {
            Color skin = SkinTones[rng.Next(SkinTones.Length)];
            Color top = Tops[rng.Next(Tops.Length)];
            Color pants = Trousers[rng.Next(Trousers.Length)];
            bool longSleeves = rng.NextDouble() < 0.4, shorts = rng.NextDouble() < 0.15;
            return new Look
            {
                style = OutfitStyle.Citizen, skin = skin, hair = HairColours[rng.Next(HairColours.Length)], top = top,
                belt = pants * 0.7f, sleeve = top, forearm = longSleeves ? top : skin, hands = skin, pants = pants,
                shin = shorts ? skin : pants, shoes = ShoeColours[rng.Next(ShoeColours.Length)],
                hairCover = rng.NextDouble() < 0.12 ? 0f : 0.3f + (float)rng.NextDouble() * 0.4f
            };
        }

        /// <summary>The robber: black sweater, jeans, black beanie and eye mask (the reference art).</summary>
        public static Look Thug(System.Random rng)
        {
            Color skin = SkinTones[rng.Next(3)];
            Color sweater = rng.NextDouble() < 0.5 ? Hex(0x2A2C33) : Hex(0x3A3D46);
            return new Look
            {
                style = OutfitStyle.Thug, skin = skin, hair = Hex(0x1C1C1F), top = sweater, belt = Hex(0x4A3020), sleeve = sweater,
                forearm = sweater, hands = skin, pants = Hex(0x3D63B0), shin = Hex(0x3D63B0), shoes = Hex(0x1A1A1D), hairCover = 0f
            };
        }

        /// <summary>A contract-specific boss palette and headpiece so targets stay visually distinct.</summary>
        public static Look Boss(int variant = 0)
        {
            int i = Mathf.Abs(variant) % BossTops.Length;
            Color suit = BossTops[i], trousers = BossPants[i];
            return new Look
            {
                style = OutfitStyle.Boss, variant = i, skin = SkinTones[(i + 1) % SkinTones.Length], hair = BossHair[i],
                top = suit, belt = Color.Lerp(trousers, suit, 0.28f), sleeve = suit,
                forearm = suit, hands = Hex(0xFFFFFF), pants = trousers, shin = trousers,
                shoes = i % 3 == 0 ? Hex(0xD5B45B) : Hex(0x211F25), hairCover = 0f
            };
        }

        /// <summary>The hostage: pink top and skirt, long brown hair, white shoes.</summary>
        public static Look Hostage() => new Look
        {
            style = OutfitStyle.Hostage, skin = SkinTones[0], hair = Hex(0x6B3F22), top = Hex(0xFF7EB9), belt = Hex(0xFF7EB9),
            sleeve = Hex(0xFF7EB9), forearm = SkinTones[0], hands = SkinTones[0], pants = Hex(0xFFB3D6), shin = SkinTones[0],
            shoes = Hex(0xFFFFFF), hairCover = 1f
        };

        /// <summary>The white toon material outfits are drawn with (vertex colours carry the clothes).</summary>
        public static Material Material
        {
            get
            {
                if (_material != null) return _material;
                FighterKit kit = FighterKit.Current;
                _material = kit != null && kit.outfitMaterial != null ? kit.outfitMaterial : GreyboxKit.Toon(Color.white);
                return _material;
            }
        }

        /// <summary>
        /// Dresses one freshly spawned character (still in its rest pose): recoloured mesh, outfit material and head
        /// gear. Returns false when the model cannot be painted (mesh not readable, no humanoid rig).
        /// </summary>
        public static bool Dress(GameObject model, Animator anim, Look look)
        {
            SkinnedMeshRenderer smr = model.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr == null || anim == null || !anim.isHuman) return false;
            if (!_analysed) Analyse(model.transform, anim, smr);
            if (_parts == null || smr.sharedMesh != _source) return false;

            smr.sharedMesh = MeshFor(look);
            smr.sharedMaterial = Material;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
                if (r != smr) r.sharedMaterial = Material;

            Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (head != null)
            {
                GameObject gear = GreyboxKit.MeshObject(model.transform, "Gear", GearFor(look), Material);
                gear.transform.localPosition = Vector3.zero;
                gear.transform.localRotation = Quaternion.identity;
                gear.transform.localScale = Vector3.one;
                gear.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                gear.transform.SetParent(head, true);
            }
            return true;
        }

        private static readonly int RegionMix = Shader.PropertyToID("_RegionMix"), RegionTop = Shader.PropertyToID("_RegionTop"),
            RegionPants = Shader.PropertyToID("_RegionPants"), RegionSkin = Shader.PropertyToID("_RegionSkin"), RegionHair = Shader.PropertyToID("_RegionHair");

        /// <summary>
        /// Kadeo's colours for <paramref name="look"/> (session 10): his sweater, trousers, skin and hair take the
        /// look's top, trousers, skin and hair (the toon shader's _REGIONS keeps the painted shading and details);
        /// <paramref name="own"/> keeps Kadeo's own colours (the player).
        /// </summary>
        public static void Regions(MaterialPropertyBlock block, Look look, bool own)
        {
            block.SetFloat(RegionMix, own ? 0f : 1f);
            block.SetColor(RegionTop, look.top);
            block.SetColor(RegionPants, look.pants);
            block.SetColor(RegionSkin, look.skin);
            block.SetColor(RegionHair, look.hair);
        }

        /// <summary>Top of the head in the model's space (for markers and bubbles).</summary>
        public static float HeadTop => _headCenter.y + _headSize.y * 0.5f;

        // ---------------------------------------------------------------- analysis of the shared mesh

        private static void Analyse(Transform model, Animator anim, SkinnedMeshRenderer smr)
        {
            _analysed = true;
            Mesh mesh = smr.sharedMesh;
            if (mesh == null || !mesh.isReadable) return;

            var role = new Dictionary<Transform, HumanBodyBones>();
            for (HumanBodyBones hb = 0; hb < HumanBodyBones.LastBone; hb++)
            {
                Transform t = anim.GetBoneTransform(hb);
                if (t != null && !role.ContainsKey(t)) role[t] = hb;
            }
            Transform[] bones = smr.bones;
            var boneClass = new Part[bones.Length];
            var isHead = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                // The nearest humanoid bone up the chain (finger tips, head-top ends...); the armature root counts as torso
                HumanBodyBones hb = HumanBodyBones.Spine;
                for (Transform t = bones[i]; t != null; t = t.parent)
                {
                    if (!role.TryGetValue(t, out HumanBodyBones found)) continue;
                    hb = found;
                    break;
                }
                isHead[i] = hb == HumanBodyBones.Head || hb == HumanBodyBones.Jaw || hb == HumanBodyBones.LeftEye || hb == HumanBodyBones.RightEye;
                boneClass[i] = Classify(hb);
            }

            Vector3[] v = mesh.vertices;
            BoneWeight[] w = mesh.boneWeights;
            Matrix4x4[] bind = mesh.bindposes;
            if (w.Length != v.Length) return;
            Matrix4x4 toModel = model.worldToLocalMatrix;
            var pos = new Vector3[v.Length];
            var dominant = new int[v.Length];
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            Vector3 hMin = Vector3.positiveInfinity, hMax = Vector3.negativeInfinity;
            for (int i = 0; i < v.Length; i++)
            {
                int b = w[i].boneIndex0;
                if (b < 0 || b >= bones.Length || bones[b] == null) b = 0;
                dominant[i] = b;
                // Where the vertex sits now (the rest pose), in the model's own space
                pos[i] = toModel.MultiplyPoint3x4(bones[b].localToWorldMatrix.MultiplyPoint3x4(bind[b].MultiplyPoint3x4(v[i])));
                min = Vector3.Min(min, pos[i]);
                max = Vector3.Max(max, pos[i]);
                if (!isHead[b]) continue;
                hMin = Vector3.Min(hMin, pos[i]);
                hMax = Vector3.Max(hMax, pos[i]);
            }
            if (hMin.x > hMax.x) return;
            _headCenter = (hMin + hMax) * 0.5f;
            _headSize = hMax - hMin;

            float height = Mathf.Max(0.001f, max.y - min.y);
            Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            float waist = (hips != null ? toModel.MultiplyPoint3x4(hips.position).y : min.y + height * 0.45f) + height * 0.03f;

            _parts = new Part[v.Length];
            _headY = new float[v.Length];
            _headZ = new float[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                int b = dominant[i];
                Part p = boneClass[b];
                _headY[i] = -1f;
                if (isHead[b])
                {
                    p = Part.Head;
                    _headY[i] = (pos[i].y - hMin.y) / Mathf.Max(0.001f, _headSize.y);
                    _headZ[i] = (pos[i].z - _headCenter.z) / Mathf.Max(0.001f, _headSize.z * 0.5f);
                }
                else if (p == Part.Top || p == Part.Pants)
                {
                    // Torso and hips split at the waist, with a belt along it
                    float y = pos[i].y;
                    p = y >= waist ? Part.Top : y >= waist - height * 0.035f ? Part.Belt : Part.Pants;
                }
                _parts[i] = p;
            }
            _source = mesh;
        }

        private static Part Classify(HumanBodyBones hb)
        {
            switch (hb)
            {
                case HumanBodyBones.Head:
                case HumanBodyBones.Jaw:
                case HumanBodyBones.LeftEye:
                case HumanBodyBones.RightEye:
                    return Part.Head;
                case HumanBodyBones.Neck:
                    return Part.Skin;
                case HumanBodyBones.Hips:
                case HumanBodyBones.LeftUpperLeg:
                case HumanBodyBones.RightUpperLeg:
                    return Part.Pants;
                case HumanBodyBones.LeftLowerLeg:
                case HumanBodyBones.RightLowerLeg:
                    return Part.Shin;
                case HumanBodyBones.LeftFoot:
                case HumanBodyBones.RightFoot:
                case HumanBodyBones.LeftToes:
                case HumanBodyBones.RightToes:
                    return Part.Shoes;
                case HumanBodyBones.LeftUpperArm:
                case HumanBodyBones.RightUpperArm:
                    return Part.Sleeve;
                case HumanBodyBones.LeftLowerArm:
                case HumanBodyBones.RightLowerArm:
                    return Part.Forearm;
                case HumanBodyBones.Spine:
                case HumanBodyBones.Chest:
                case HumanBodyBones.UpperChest:
                case HumanBodyBones.LeftShoulder:
                case HumanBodyBones.RightShoulder:
                    return Part.Top;
                default:
                    // Hands and every finger bone
                    return hb >= HumanBodyBones.LeftThumbProximal || hb == HumanBodyBones.LeftHand || hb == HumanBodyBones.RightHand ? Part.Hands : Part.Top;
            }
        }

        private static Mesh MeshFor(Look look)
        {
            string key = $"{look.style}:{look.variant}|{Key(look.skin)}{Key(look.hair)}{Key(look.top)}{Key(look.belt)}{Key(look.sleeve)}{Key(look.forearm)}" +
                         $"{Key(look.hands)}{Key(look.pants)}{Key(look.shin)}{Key(look.shoes)}|{look.hairCover:0.00}";
            if (_meshes.TryGetValue(key, out Mesh m) && m != null) return m;
            m = Object.Instantiate(_source);
            m.name = "Outfit " + look.style;
            // Vertex colours reach the shader as they are: in a linear project they must be linear already
            var colors = new Color[_parts.Length];
            float c = look.hairCover;
            for (int i = 0; i < colors.Length; i++)
            {
                Color col;
                switch (_parts[i])
                {
                    case Part.Head:
                    {
                        // Hair: a cap over the crown, and down the back of the head as the cover grows
                        float y = _headY[i], z = _headZ[i];
                        bool hair = c > 0f && (y > 0.74f - 0.1f * c || z < 0.15f && y > 0.62f - 0.55f * c);
                        col = hair ? look.hair : look.skin;
                        break;
                    }
                    case Part.Top: col = look.top; break;
                    case Part.Belt: col = look.belt; break;
                    case Part.Sleeve: col = look.sleeve; break;
                    case Part.Forearm: col = look.forearm; break;
                    case Part.Hands: col = look.hands; break;
                    case Part.Pants: col = look.pants; break;
                    case Part.Shin: col = look.shin; break;
                    case Part.Shoes: col = look.shoes; break;
                    default: col = look.skin; break;
                }
                colors[i] = col.linear;
            }
            m.colors = colors;
            _meshes[key] = m;
            return m;
        }

        private static string Key(Color c) => ColorUtility.ToHtmlStringRGB(c);

        // ---------------------------------------------------------------- head gear

        private static Mesh GearFor(Look look)
        {
            string key = $"{look.style}:{look.variant}";
            if (_gear.TryGetValue(key, out Mesh m) && m != null) return m;
            var b = new GearBuilder(_headCenter, _headSize);
            Color white = Color.white, ink = new Color(0.06f, 0.06f, 0.08f, 1f);
            switch (look.style)
            {
                case OutfitStyle.Thug:
                {
                    Color black = Hex(0x18181C);
                    // Eye mask: a band round the head at eye level, the eyes peeping through it
                    b.Band(0.56f, 0.13f, 0.555f, black);
                    // Watch cap pulled down to the brow, with a turned-up rim
                    b.Dome(0.66f, 1.07f, 1.1f, Hex(0x222228));
                    b.Band(0.69f, 0.08f, 0.6f, Hex(0x2E2E36));
                    b.Eyes(0.56f, 0.57f, white, ink, 0.115f);
                    break;
                }
                case OutfitStyle.Boss:
                {
                    Color black = look.hair;
                    b.Eyes(0.58f, 0.5f, white, ink, 0.1f);
                    b.Brows(0.69f, 0.51f, ink, look.variant % 2 == 0 ? 12f : -12f);
                    Color trim = iTrim(look.variant);
                    switch (look.variant % 12)
                    {
                        case 0: // gold-suited don, tall black top hat and curled moustache
                            Moustache(b, black);
                            b.Disc(0.88f, 0.72f, 0.035f, black);
                            b.Cylinder(0.9f, 1.55f, 0.44f, black);
                            b.Cylinder(0.9f, 1.02f, 0.455f, trim);
                            break;
                        case 1: // rust-coloured fedora
                            b.Disc(0.84f, 0.76f, 0.035f, black);
                            b.Dome(0.76f, 1.2f, 1f, black);
                            b.Band(0.82f, 0.055f, 0.92f, trim);
                            break;
                        case 2: // market boss's bright fez
                            b.Cylinder(0.68f, 1.2f, 0.53f, Hex(0xB73532));
                            b.Disc(0.7f, 0.6f, 0.035f, trim);
                            b.Blob(new Vector3(0.34f, 0.47f, 0.35f), new Vector3(0.045f, 0.12f, 0.04f), Quaternion.identity, trim);
                            break;
                        case 3: // junction marshal's peaked cap
                            b.Disc(0.82f, 0.78f, 0.05f, black);
                            b.Dome(0.77f, 1.08f, 0.88f, black);
                            b.Band(0.81f, 0.06f, 0.95f, trim);
                            break;
                        case 4: // theatre boss with a red showman's hat
                            Moustache(b, black);
                            b.Disc(0.84f, 0.8f, 0.04f, trim);
                            b.Cylinder(0.84f, 1.18f, 0.53f, Hex(0x8F2848));
                            b.Blob(new Vector3(0.16f, 1.03f, -0.08f), new Vector3(0.17f, 0.3f, 0.08f), Quaternion.Euler(0f, 0f, -25f), Hex(0xF2B92A));
                            break;
                        case 5: // glassworks owner in a pale glass dome
                            b.Dome(0.7f, 1.32f, 1.08f, Hex(0x8DE4E4));
                            b.Band(0.74f, 0.045f, 1.02f, trim);
                            break;
                        case 6: // alley fixer, low flat cap and eyepatch
                            b.Disc(0.81f, 0.7f, 0.05f, black);
                            b.Dome(0.77f, 1.04f, 0.82f, black);
                            b.Blob(new Vector3(-0.17f, 0.57f, 0.52f), new Vector3(0.13f, 0.1f, 0.06f), Quaternion.identity, Hex(0x211D2B));
                            break;
                        case 7: // silver-haired godfather with a broad white fedora
                            Moustache(b, Hex(0xE5D5C1));
                            b.Disc(0.83f, 0.82f, 0.04f, Hex(0xE5D5C1));
                            b.Dome(0.78f, 1.18f, 0.94f, Hex(0xE5D5C1));
                            b.Band(0.84f, 0.05f, 0.94f, trim);
                            break;
                        case 8: // desert outlaw's cowboy hat
                            Moustache(b, black);
                            b.Disc(0.82f, 0.94f, 0.045f, Hex(0x714628));
                            b.Cylinder(0.82f, 1.08f, 0.5f, Hex(0x714628));
                            b.Dome(1.02f, 1.19f, 0.96f, Hex(0x8A5732));
                            b.Band(0.88f, 0.055f, 0.98f, trim);
                            break;
                        case 9: // dock captain's navy sailor cap and gold badge
                            b.Disc(0.82f, 0.78f, 0.045f, white);
                            b.Dome(0.8f, 1.13f, 0.92f, Hex(0x203B54));
                            b.Band(0.82f, 0.055f, 0.94f, trim);
                            b.Blob(new Vector3(0f, 0.78f, 0.51f), new Vector3(0.1f, 0.11f, 0.035f), Quaternion.identity, trim);
                            break;
                        case 10: // casino king's jeweled crown
                            b.Band(0.83f, 0.1f, 0.8f, trim);
                            for (int k = -2; k <= 2; k++)
                                b.Blob(new Vector3(k * 0.22f, 0.98f + (Mathf.Abs(k) == 1 ? 0.08f : 0f), 0f),
                                    new Vector3(0.1f, 0.17f, 0.1f), Quaternion.identity, k == 0 ? Hex(0xD83B61) : trim);
                            break;
                        default: // finale showman: striped carnival cap and bow tie shaped cheek rosettes
                            b.Disc(0.82f, 0.82f, 0.04f, Hex(0xF2B92A));
                            b.Dome(0.8f, 1.27f, 0.9f, Hex(0xC43D69));
                            b.Band(0.84f, 0.08f, 0.95f, white);
                            b.Blob(new Vector3(-0.4f, 0.5f, 0.15f), new Vector3(0.12f, 0.12f, 0.05f), Quaternion.identity, trim);
                            b.Blob(new Vector3(0.4f, 0.5f, 0.15f), new Vector3(0.12f, 0.12f, 0.05f), Quaternion.identity, trim);
                            break;
                    }
                    break;
                }
                case OutfitStyle.Hostage:
                {
                    b.Eyes(0.55f, 0.5f, white, ink, 0.11f);
                    // Worried little "o" of a mouth, a ponytail and a bow
                    b.Blob(new Vector3(0f, 0.33f, 0.49f), new Vector3(0.045f, 0.055f, 0.03f), Quaternion.identity, Hex(0x8A2E3B));
                    b.Blob(new Vector3(0f, 0.66f, -0.56f), new Vector3(0.2f, 0.26f, 0.2f), Quaternion.Euler(-20f, 0f, 0f), Hex(0x6B3F22));
                    b.Blob(new Vector3(0f, 0.38f, -0.6f), new Vector3(0.12f, 0.22f, 0.12f), Quaternion.Euler(-10f, 0f, 0f), Hex(0x6B3F22));
                    b.Blob(new Vector3(-0.1f, 0.86f, -0.44f), new Vector3(0.12f, 0.08f, 0.06f), Quaternion.Euler(0f, 0f, 20f), Hex(0xFF4F9A));
                    b.Blob(new Vector3(0.1f, 0.86f, -0.44f), new Vector3(0.12f, 0.08f, 0.06f), Quaternion.Euler(0f, 0f, -20f), Hex(0xFF4F9A));
                    break;
                }
                default:
                    b.Eyes(0.56f, 0.5f, white, ink, 0.1f);
                    break;
            }
            m = b.Build("Gear " + key);
            _gear[key] = m;
            return m;
        }

        private static Color iTrim(int variant)
        {
            switch (Mathf.Abs(variant) % 4)
            {
                case 0: return Hex(0xD6A82C);
                case 1: return Hex(0xC28A54);
                case 2: return Hex(0xE8D39A);
                default: return Hex(0xB7CCD4);
            }
        }

        private static void Moustache(GearBuilder b, Color color)
        {
            b.Blob(new Vector3(-0.11f, 0.38f, 0.5f), new Vector3(0.13f, 0.05f, 0.05f), Quaternion.Euler(0f, 0f, -12f), color);
            b.Blob(new Vector3(0.11f, 0.38f, 0.5f), new Vector3(0.13f, 0.05f, 0.05f), Quaternion.Euler(0f, 0f, 12f), color);
        }

        /// <summary>
        /// Builds one vertex-coloured mesh from simple shapes placed on the head. Coordinates are head-relative:
        /// x and z in head widths/depths from the centre, y from the chin (0) to the crown (1).
        /// </summary>
        private sealed class GearBuilder
        {
            private readonly Vector3 _c, _s;
            private readonly List<Vector3> _v = new List<Vector3>();
            private readonly List<Vector3> _n = new List<Vector3>();
            private readonly List<Color32> _col = new List<Color32>();
            private readonly List<int> _t = new List<int>();

            public GearBuilder(Vector3 center, Vector3 size)
            {
                _c = center;
                _s = size;
            }

            private Vector3 P(float x, float y, float z) => new Vector3(_c.x + x * _s.x, _c.y + (y - 0.5f) * _s.y, _c.z + z * _s.z);

            /// <summary>Front surface of the head (an ellipse of half-size 0.5) at sideways offset x, scaled out by r.</summary>
            private static float FrontZ(float x, float r) => r * Mathf.Sqrt(Mathf.Max(0f, 1f - (x / r) * (x / r)));

            public void Eyes(float y, float surface, Color white, Color pupil, float size)
            {
                for (int k = -1; k <= 1; k += 2)
                {
                    float x = k * 0.17f;
                    float z = FrontZ(x, surface);
                    Blob(new Vector3(x, y, z - 0.01f), new Vector3(size, size * 1.25f, size * 0.55f), Quaternion.identity, white);
                    Blob(new Vector3(x * 0.92f, y - 0.01f, z + size * 0.4f), new Vector3(size * 0.5f, size * 0.62f, size * 0.3f), Quaternion.identity, pupil);
                }
            }

            /// <summary>Angry brows: inner ends low.</summary>
            public void Brows(float y, float surface, Color color, float tilt)
            {
                for (int k = -1; k <= 1; k += 2)
                {
                    float x = k * 0.17f;
                    Blob(new Vector3(x, y, FrontZ(x, surface) + 0.01f), new Vector3(0.15f, 0.035f, 0.04f), Quaternion.Euler(0f, 0f, k * tilt), color);
                }
            }

            /// <summary>An ellipsoid at head-relative <paramref name="at"/>, radii in head units.</summary>
            public void Blob(Vector3 at, Vector3 radii, Quaternion rotation, Color color)
            {
                const int rings = 6, sides = 10;
                Vector3 centre = P(at.x, at.y, at.z);
                Vector3 r = new Vector3(radii.x * _s.x, radii.y * _s.y, radii.z * _s.z);
                int start = _v.Count;
                for (int i = 0; i <= rings; i++)
                {
                    float lat = Mathf.PI * i / rings - Mathf.PI * 0.5f;
                    for (int j = 0; j <= sides; j++)
                    {
                        float lon = Mathf.PI * 2f * j / sides;
                        Vector3 unit = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                        _v.Add(centre + rotation * Vector3.Scale(unit, r));
                        _n.Add((rotation * new Vector3(unit.x / Mathf.Max(r.x, 1e-4f), unit.y / Mathf.Max(r.y, 1e-4f), unit.z / Mathf.Max(r.z, 1e-4f))).normalized);
                        _col.Add(color.linear);
                    }
                }
                Grid(start, rings, sides);
            }

            /// <summary>A ring round the head at height y, half height h, radius r (head widths; the head's side is at 0.5).</summary>
            public void Band(float y, float h, float r, Color color) => Lathe(new[] { new Vector2(r, y - h), new Vector2(r * 1.02f, y), new Vector2(r, y + h) }, color);

            /// <summary>A cap over the crown from height y0, its top at y1, radius r times the head's.</summary>
            public void Dome(float y0, float y1, float r, Color color)
            {
                var profile = new List<Vector2>();
                for (int i = 0; i <= 6; i++)
                {
                    float y = Mathf.Lerp(y0, 1f, i / 6f);
                    float d = (y - 0.5f) / 0.5f;
                    profile.Add(new Vector2(0.5f * r * Mathf.Sqrt(Mathf.Max(0.02f, 1f - d * d)), y));
                }
                profile.Add(new Vector2(0f, y1));
                Lathe(profile, color);
            }

            public void Cylinder(float y0, float y1, float r, Color color) =>
                Lathe(new[] { new Vector2(r, y0), new Vector2(r, y1), new Vector2(0f, y1) }, color);

            public void Disc(float y, float r, float h, Color color) =>
                Lathe(new[] { new Vector2(0f, y - h), new Vector2(r, y - h), new Vector2(r, y + h), new Vector2(0f, y + h) }, color);

            /// <summary>Profile points (radius in head widths, height in head units) turned round the head's axis.</summary>
            private void Lathe(IList<Vector2> profile, Color color)
            {
                const int sides = 18;
                int start = _v.Count;
                for (int i = 0; i < profile.Count; i++)
                {
                    Vector2 a = profile[Mathf.Max(0, i - 1)], b = profile[Mathf.Min(profile.Count - 1, i + 1)];
                    Vector2 along = (b - a).normalized;
                    Vector2 outward = new Vector2(along.y, -along.x);
                    for (int j = 0; j <= sides; j++)
                    {
                        float ang = Mathf.PI * 2f * j / sides;
                        Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                        Vector2 p = profile[i];
                        _v.Add(P(dir.x * p.x, p.y, dir.z * p.x));
                        _n.Add(new Vector3(dir.x * outward.x, outward.y, dir.z * outward.x).normalized);
                        _col.Add(color.linear);
                    }
                }
                Grid(start, profile.Count - 1, sides);
            }

            private void Grid(int start, int rows, int sides)
            {
                for (int i = 0; i < rows; i++)
                {
                    for (int j = 0; j < sides; j++)
                    {
                        int a = start + i * (sides + 1) + j, b = a + sides + 1;
                        _t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                    }
                }
            }

            public Mesh Build(string name)
            {
                Mesh m = new Mesh { name = name };
                m.SetVertices(_v);
                m.SetNormals(_n);
                m.SetColors(_col);
                m.SetTriangles(_t, 0);
                // Faces outward whatever the winding above came out as
                Vector3[] v = m.vertices;
                Vector3[] n = m.normals;
                int[] t = m.triangles;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                    if (Vector3.Dot(face, n[t[i]] + n[t[i + 1]] + n[t[i + 2]]) < 0f) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
                }
                m.triangles = t;
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
