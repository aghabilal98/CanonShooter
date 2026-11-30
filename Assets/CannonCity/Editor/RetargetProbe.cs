using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace CannonCity.EditorTools
{
    /// <summary>
    /// Checks that the humanoid clips retarget onto the fat-guy fighter (GDD risk: "UFE clips do not retarget well").
    /// Plays each clip on the model in an empty scene and renders six moments of it into two contact sheets,
    /// Builds/Previews/retarget_sheet.png (three-quarter front) and retarget_side.png (profile, facing right), one row
    /// per clip in the order of retarget_probe.txt, which also lists hip, head and foot heights per frame. A red arrow
    /// on the ground points where the model faces. Row 2 is the reference: a Mixamo clip made on this very model
    /// (Pocket Sniper's FatGuy1@ files, which Ricochet Rush's citizens play). <see cref="RunBorrowed"/> does the same for
    /// the clips copied from D:\Fun-Factory (Invector, Starter Assets, Mixamo extras) into retarget_ff_*. A clip inside a
    /// multi-clip FBX is named after a '#'. Menu Cannon City/Probe Retargeting, or headless (editor closed, ~1 min):
    /// Unity.exe -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod CannonCity.EditorTools.RetargetProbe.Run
    /// (or .RunBorrowed)
    /// </summary>
    public static class RetargetProbe
    {
        private const string ModelPath = "Assets/ThirdParty/Models 1/fatGuy_riggrd.fbx";
        private const string OutDir = "Builds/Previews";
        private const int Cell = 256;
        private const int Columns = 6;

        private static readonly string[] M0Clips =
        {
            "Assets/CannonCity/Animations/Mixamo/LocomotionPack/running.fbx",
            "Assets/ThirdParty/Up_Animations/FatGuy1@Goofy Running.fbx",
            "Assets/CannonCity/Animations/Mixamo/LocomotionPack/walking.fbx",
            "Assets/CannonCity/Animations/Mixamo/LocomotionPack/jump.fbx",
            "Assets/CannonCity/Animations/UFE/RobotKyle/Run_Loop.anim",
            "Assets/CannonCity/Animations/UFE/Extras/Rolling_Front.anim",
            "Assets/CannonCity/Animations/UFE/RobotKyle/KnockBack.anim",
            "Assets/CannonCity/Animations/UFE/RobotKyle/PunchStandingHeavy.anim",
        };

        private const string Invector = "Assets/CannonCity/Animations/Invector/";
        private static readonly string[] BorrowedClips =
        {
            // Reference with the arms held forward, made by Mixamo on this very model
            "Assets/ThirdParty/Up_Animations/FatGuy1@Jogging With Box.fbx",
            Invector + "Shooter/Shooter_StrafeMoveset.fbx#AimedWalkLeft",
            Invector + "Shooter/Shooter_Shot&Reload.fbx#Reload_Rifle",
            Invector + "Shooter/Shooter_Shot&Reload.fbx#Grenade_throw",
            Invector + "BasicLocomotion/Ladder_Action_Animation_L.fbx#ClimbLadder_Left",
            Invector + "BasicLocomotion/Basic_StrafeMoveset.fbx",
            "Assets/CannonCity/Animations/StarterAssets/Locomotion--Run_N.anim.fbx",
            "Assets/CannonCity/Animations/Mixamo/Extras/Standing Melee Punch.fbx",
        };

        [MenuItem("Cannon City/Probe Retargeting (fat guy)", false, 41)]
        public static void Run() => Probe(M0Clips, "retarget");

        /// <summary>The same clips on Pocket Sniper's hero too, to tell a clip's fault from the fat guy's.</summary>
        [MenuItem("Cannon City/Probe Retargeting of Fun-Factory Clips", false, 42)]
        public static void RunBorrowed()
        {
            Probe(BorrowedClips, "retarget_ff");
            Probe(BorrowedClips, "retarget_ff_hero", HeroPath);
        }

        private const string HeroPath = "Assets/ThirdParty/Models 1/hero_color.fbx";

        private static void Probe(string[] clipPaths, string prefix, string modelPath = ModelPath)
        {
            AnimationImportSetup.Apply();
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Directory.CreateDirectory(OutDir);
            StringBuilder log = new StringBuilder();

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault();
            if (prefab == null || avatar == null)
            {
                Debug.LogError("[CannonCity] Retarget probe: model or avatar missing at " + modelPath);
                return;
            }
            log.AppendLine($"Model {modelPath}: avatar human={avatar.isHuman} valid={avatar.isValid}");

            GameObject guy = Object.Instantiate(prefab);
            Animator animator = guy.GetComponent<Animator>();
            if (animator == null) animator = guy.AddComponent<Animator>();
            animator.avatar = avatar;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            // Every pose is rendered inside one editor frame, and skinning normally runs once a frame
            SkinnedMeshRenderer[] skins = guy.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (SkinnedMeshRenderer skin in skins)
            {
                skin.forceMatrixRecalculationPerRender = true;
                skin.updateWhenOffscreen = true;
            }
            Mesh baked = new Mesh();

            // Skinned bounds overstate the height; the head bone plus the big cartoon head is what shows
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform headBone = animator.GetBoneTransform(HumanBodyBones.Head);
            float height = headBone != null ? headBone.position.y * 1.35f : Mathf.Max(0.5f, WorldBounds(guy).size.y);
            float restHips = hips != null ? hips.position.y : height * 0.5f;
            log.AppendLine($"Bind pose: height {F(height)} m, hips {F(restHips)} m");

            Camera cam = new GameObject("ProbeCamera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.78f, 0.95f);
            cam.fieldOfView = 35f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 100f;
            Light sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.3f;
            sun.transform.rotation = Quaternion.Euler(45f, 150f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.66f);
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 4f;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit != null) ground.GetComponent<Renderer>().sharedMaterial = new Material(lit) { color = new Color(0.55f, 0.6f, 0.55f) };
            GameObject arrow = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arrow.transform.localScale = new Vector3(0.04f, 0.01f, height * 0.5f);
            if (lit != null) arrow.GetComponent<Renderer>().sharedMaterial = new Material(lit) { color = new Color(0.9f, 0.15f, 0.1f) };

            RenderTexture rt = new RenderTexture(Cell, Cell, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            Texture2D cell = new Texture2D(Cell, Cell, TextureFormat.RGB24, false);
            Texture2D sheet = new Texture2D(Cell * Columns, Cell * clipPaths.Length, TextureFormat.RGB24, false);
            Texture2D side = new Texture2D(Cell * Columns, Cell * clipPaths.Length, TextureFormat.RGB24, false);
            float distance = height * 1.3f * 0.5f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);

            // The first render of a batch run can come out with unsettled lighting: throw one away
            cam.transform.SetPositionAndRotation(new Vector3(0f, height, distance), Quaternion.Euler(10f, 180f, 0f));
            cam.Render();

            for (int row = 0; row < clipPaths.Length; row++)
            {
                string path = clipPaths[row];
                AnimationClip clip = LoadClip(path);
                if (clip == null)
                {
                    log.AppendLine($"Row {row + 1}: {path}: NO CLIP");
                    continue;
                }
                log.AppendLine($"Row {row + 1}: {path} ('{clip.name}'): {F(clip.length)} s, humanMotion={clip.humanMotion}, loop={clip.isLooping}");

                PlayableGraph graph = PlayableGraph.Create("RetargetProbe");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                AnimationPlayableOutput output = AnimationPlayableOutput.Create(graph, "Probe", animator);
                AnimationClipPlayable playable = AnimationClipPlayable.Create(graph, clip);
                output.SetSourcePlayable(playable);
                graph.Play();

                for (int col = 0; col < Columns; col++)
                {
                    float t = clip.length * col / (Columns - 1) * 0.999f;
                    playable.SetTime(t);
                    graph.Evaluate();

                    Vector3 hip = hips != null ? hips.position : guy.transform.position;
                    Vector3 target = new Vector3(hip.x, hip.y - restHips + height * 0.5f, hip.z);
                    arrow.transform.position = new Vector3(hip.x, 0.01f, hip.z + height * 0.25f);
                    // Three-quarter front view and a profile with the model facing right (it faces +z)
                    Snap(cam, rt, cell, target, Quaternion.Euler(12f, 210f, 0f) * Vector3.forward, distance, sheet, col, row);
                    Snap(cam, rt, cell, target, Quaternion.Euler(5f, 270f, 0f) * Vector3.forward, distance, side, col, row);

                    // Does the skinned mesh follow the bones? Its widest point against the hands' widest point
                    float meshSpan = 0f;
                    foreach (SkinnedMeshRenderer skin in skins)
                    {
                        skin.BakeMesh(baked, true);
                        foreach (Vector3 v in baked.vertices)
                            meshSpan = Mathf.Max(meshSpan, Mathf.Abs(guy.transform.InverseTransformPoint(skin.transform.TransformPoint(v)).x));
                    }
                    Transform lh = animator.GetBoneTransform(HumanBodyBones.LeftHand), rh = animator.GetBoneTransform(HumanBodyBones.RightHand);
                    float handSpan = lh != null && rh != null
                        ? Mathf.Max(Mathf.Abs(guy.transform.InverseTransformPoint(lh.position).x), Mathf.Abs(guy.transform.InverseTransformPoint(rh.position).x))
                        : float.NaN;
                    float head = Y(animator, HumanBodyBones.Head), lf = Y(animator, HumanBodyBones.LeftFoot), rf = Y(animator, HumanBodyBones.RightFoot);
                    log.AppendLine($"  half-width: baked mesh {F(meshSpan)} m, hands {F(handSpan)} m");
                    log.AppendLine($"  t={F(t)}  hips {F(hip.y)}  head {F(head)}  feet {F(lf)} / {F(rf)}  hip drift {F(new Vector2(hip.x, hip.z).magnitude)} m" +
                                   $"  hands from chest (x right, y up, z fwd) L {FromChest(animator, HumanBodyBones.LeftHand)} R {FromChest(animator, HumanBodyBones.RightHand)}");
                }
                graph.Destroy();
            }

            sheet.Apply();
            side.Apply();
            File.WriteAllBytes(Path.Combine(OutDir, prefix + "_sheet.png"), sheet.EncodeToPNG());
            File.WriteAllBytes(Path.Combine(OutDir, prefix + "_side.png"), side.EncodeToPNG());
            File.WriteAllText(Path.Combine(OutDir, prefix + "_probe.txt"), log.ToString());
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Debug.Log("[CannonCity] Retarget probe written to " + OutDir + "/" + prefix + "_sheet.png\n" + log);
        }

        private static void Snap(Camera cam, RenderTexture rt, Texture2D cell, Vector3 target, Vector3 dir, float distance,
            Texture2D sheet, int col, int row)
        {
            cam.transform.position = target - dir * distance;
            cam.transform.LookAt(target);
            cam.Render();
            RenderTexture.active = rt;
            cell.ReadPixels(new Rect(0, 0, Cell, Cell), 0, 0);
            cell.Apply();
            RenderTexture.active = null;
            // Row 1 at the top of the sheet (texture rows count from the bottom)
            int rows = sheet.height / Cell;
            sheet.SetPixels(col * Cell, (rows - 1 - row) * Cell, Cell, Cell, cell.GetPixels());
        }

        private static AnimationClip LoadClip(string path)
        {
            if (path.EndsWith(".anim")) return AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            int hash = path.IndexOf('#');
            string clipName = hash >= 0 ? path.Substring(hash + 1) : null;
            if (hash >= 0) path = path.Substring(0, hash);
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__") && (clipName == null || c.name == clipName));
        }

        private static Bounds WorldBounds(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            Bounds b = renderers[0].bounds;
            foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        private static float Y(Animator animator, HumanBodyBones bone)
        {
            Transform t = animator.GetBoneTransform(bone);
            return t != null ? t.position.y : float.NaN;
        }

        private static string F(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);

        /// <summary>A hand's position from the chest in the model's own frame, in metres.</summary>
        private static string FromChest(Animator animator, HumanBodyBones bone)
        {
            Transform hand = animator.GetBoneTransform(bone), chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (hand == null || chest == null) return "?";
            Transform root = animator.transform;
            Vector3 d = root.InverseTransformPoint(hand.position) - root.InverseTransformPoint(chest.position);
            return $"({F(d.x)}, {F(d.y)}, {F(d.z)})";
        }
    }
}
