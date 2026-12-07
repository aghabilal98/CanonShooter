using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CannonCity.EditorTools
{
    /// <summary>
    /// Builds Resources/FighterKit.asset (menu Cannon City/Build Fighter Kit, or headless with -executeMethod
    /// CannonCity.EditorTools.FighterKitBuilder.Build): the fat-guy body made readable for the outfits and scaled to
    /// 1.8 m, the outfit material, the four M1 guns from Low Poly Guns measured for the hand, and the fighter
    /// animator (GDD "Animation set"): Invector free-movement and strafe sets unarmed, the Invector shooter strafe set
    /// armed, aimed crouch, sprint, falling and the landing roll on the base layer; shots, reloads, the grenade throw
    /// and a Mixamo punch on an upper-body layer. Root motion stays off (the simulation moves fighters).
    /// </summary>
    public static class FighterKitBuilder
    {
        public const string KitPath = "Assets/CannonCity/Resources/FighterKit.asset";
        private const string GenDir = "Assets/CannonCity/Generated/Fighter";
        private const string ControllerPath = GenDir + "/Fighter.controller";
        private const string MaskPath = GenDir + "/UpperBody.mask";
        private const string ModelPath = "Assets/ThirdParty/Models 1/fatGuy_riggrd.fbx";
        private const string Anim = "Assets/CannonCity/Animations/";
        private const string Free = Anim + "Invector/BasicLocomotion/Basic_FreeMovement.fbx";
        private const string Strafe = Anim + "Invector/BasicLocomotion/Basic_StrafeMoveset.fbx";
        private const string Actions = Anim + "Invector/BasicLocomotion/Basic_Actions.fbx";
        private const string Shooter = Anim + "Invector/Shooter/Shooter_StrafeMoveset.fbx";
        private const string Shots = Anim + "Invector/Shooter/Shooter_Shot&Reload.fbx";
        private const string Ladder = Anim + "Invector/BasicLocomotion/Ladder_Action_Animation_L.fbx";
        private const string Punch = Anim + "Mixamo/Extras/Standing Melee Punch.fbx";
        private const string Extras = Anim + "UFE/Extras/";
        /// <summary>The emotes' dances, by emote number (1..3); the last is the winner's victory dance by default (CannonSettings.victoryEmote).</summary>
        public static readonly string[] Dances = { "Ymca Dance", "danceanimm", "Northern Soul Spin Combo" };

        // Clips the blend trees loop
        private static readonly Dictionary<string, string[]> Loops = new Dictionary<string, string[]>
        {
            { Free, new[] { "Idle", "Walk", "Run", "Sprint", "Crouch_Idle", "Crouch_Walk", "Turn_90_L", "Turn_90_R" } },
            { Strafe, new[] { "WalkBack", "WalkBackRight", "WalkForwardRight", "WalkRight", "RunBack", "RunBackRight", "RunForwardRight", "RunRight" } },
            { Shooter, new[] { "AimedIdle", "AimedWalk", "AimedWalkBack", "AimedWalkLeft", "AimedWalkRight", "AimedCrouchIdle", "AimedCrouchWalk", "AimedCrouchWalkBack", "AimedCrouchWalkLeft", "AimedCrouchWalkRight", "AimedRunForward/Back", "AimedRunRight/Left" } },
            { Actions, new[] { "Falling" } },
            { Ladder, new[] { "IdleLadder_Left", "ClimbLadder_Left" } },
        };

        private static readonly List<string> Missing = new List<string>();

        [MenuItem("Cannon City/Build Fighter Kit", false, 22)]
        public static void Build()
        {
            Missing.Clear();
            Directory.CreateDirectory(GenDir);
            Directory.CreateDirectory(Path.GetDirectoryName(KitPath));
            SetLoops();

            FighterKit kit = AssetDatabase.LoadAssetAtPath<FighterKit>(KitPath);
            if (kit == null)
            {
                kit = ScriptableObject.CreateInstance<FighterKit>();
                AssetDatabase.CreateAsset(kit, KitPath);
            }

            // Outfits paint the mesh with vertex colours at runtime, which needs its data on the CPU
            if (AssetImporter.GetAtPath(ModelPath) is ModelImporter mi && !mi.isReadable)
            {
                mi.isReadable = true;
                mi.SaveAndReimport();
            }
            kit.model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            kit.scale = 1.8f / Mathf.Max(0.1f, MeasureHeight(kit.model));
            kit.outfitMaterial = OutfitMaterial();
            kit.animator = BuildController();
            kit.guns = new List<FighterKit.GunModel>
            {
                Gun(GunKind.Revolver, "Revolver", 0.34f),
                Gun(GunKind.Uzi, "Uzi", 0.40f),
                Gun(GunKind.Shotgun, "Shotgun", 1.0f),
                Gun(GunKind.AK47, "AK-47", 0.9f),
                // M3 (session 18): the pack's other seven
                Gun(GunKind.Tech9, "Tech9", 0.34f),
                Gun(GunKind.DesertEagle, "Desert Eagle", 0.30f),
                Gun(GunKind.DoubleBarrel, "Double Barrel", 1.0f),
                Gun(GunKind.M16, "M16", 0.95f),
                Gun(GunKind.Dragunov, "Dragunov", 1.15f),
                Gun(GunKind.Minigun, "Minigun", 1.05f),
                Gun(GunKind.M79, "M79", 0.75f),
                // Session 19: modelled in Blender (its muzzle is Blender's front, -Y: +Z here; its bell is wider than its back, so the thin-end guess would turn it round)
                Gun(GunKind.Bazooka, "Assets/CannonCity/Resources/Props/Bazooka.fbx", 1.15f, Vector3.forward, new Vector3(0f, -0.119f, -0.217f)),
            }.Where(g => g != null).ToList();
            var kadeo = new System.Text.StringBuilder();
            KadeoKitBuilder.Build(kit, kadeo);

            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CannonCity] Fighter kit built: scale {kit.scale:0.00}, {kit.guns.Count} guns" +
                      (Missing.Count > 0 ? ", missing clips: " + string.Join(", ", Missing) : ", every clip found") + "." + kadeo);
        }

        /// <summary>Locomotion clips must loop in the blend trees; the copied Invector settings are kept otherwise.</summary>
        private static void SetLoops()
        {
            foreach (KeyValuePair<string, string[]> kv in Loops)
            {
                if (!(AssetImporter.GetAtPath(kv.Key) is ModelImporter imp)) continue;
                ModelImporterClipAnimation[] clips = imp.clipAnimations;
                if (clips == null || clips.Length == 0) clips = imp.defaultClipAnimations;
                bool changed = false;
                foreach (ModelImporterClipAnimation c in clips)
                {
                    if (!kv.Value.Contains(c.name) || c.loopTime) continue;
                    c.loopTime = true;
                    c.loopPose = true;
                    changed = true;
                }
                if (!changed) continue;
                imp.clipAnimations = clips;
                imp.SaveAndReimport();
            }
        }

        private static AnimationClip Clip(string fbx, string name)
        {
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__") && (name == null || c.name == name));
            if (clip == null) Missing.Add(Path.GetFileNameWithoutExtension(fbx) + "/" + (name ?? "*"));
            return clip;
        }

        private static RuntimeAnimatorController BuildController()
        {
            AssetDatabase.DeleteAsset(ControllerPath);
            AnimatorController ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            foreach (string p in new[] { FighterView.Params.MoveX, FighterView.Params.MoveZ, FighterView.Params.Speed })
                ac.AddParameter(p, AnimatorControllerParameterType.Float);
            ac.AddParameter(new AnimatorControllerParameter { name = FighterView.Params.TurnRate, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            ac.AddParameter(FighterView.Params.LadderRate, AnimatorControllerParameterType.Float);
            ac.AddParameter(FighterView.Params.ClimbDownTime, AnimatorControllerParameterType.Float);
            foreach (string p in new[] { FighterView.Params.Armed, FighterView.Params.Heavy, FighterView.Params.Crouch, FighterView.Params.Grounded, FighterView.Params.Flying, FighterView.Params.Sprint,
                         FighterView.Params.WallRun, FighterView.Params.WallClimb, FighterView.Params.Hang, FighterView.Params.Climb,
                         FighterView.Params.TurnLeft, FighterView.Params.TurnRight, FighterView.Params.Ladder, FighterView.Params.ClimbDown,
                         FighterView.Params.Down, FighterView.Params.DownBack })
                ac.AddParameter(p, AnimatorControllerParameterType.Bool);
            ac.AddParameter(FighterView.Params.Emote, AnimatorControllerParameterType.Int);
            foreach (string p in new[] { FighterView.Params.Shoot, FighterView.Params.Reload, FighterView.Params.Throw, FighterView.Params.Punch, FighterView.Params.Land })
                ac.AddParameter(p, AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = ac.layers[0].stateMachine;
            const float walk = 0.55f, run = 1f, crouch = 0.36f, diag = 0.707f;

            BlendTree unarmed = Tree(ac, "Unarmed");
            Child(unarmed, Clip(Free, "Idle"), 0f, 0f);
            Child(unarmed, Clip(Free, "Walk"), 0f, walk);
            Child(unarmed, Clip(Free, "Run"), 0f, run);
            Child(unarmed, Clip(Strafe, "WalkBack"), 0f, -walk);
            Child(unarmed, Clip(Strafe, "RunBack"), 0f, -run);
            Child(unarmed, Clip(Strafe, "WalkRight"), walk, 0f);
            Child(unarmed, Clip(Strafe, "WalkRight"), -walk, 0f, true);
            Child(unarmed, Clip(Strafe, "RunRight"), run, 0f);
            Child(unarmed, Clip(Strafe, "RunRight"), -run, 0f, true);
            Child(unarmed, Clip(Strafe, "WalkForwardRight"), walk * diag, walk * diag);
            Child(unarmed, Clip(Strafe, "WalkForwardRight"), -walk * diag, walk * diag, true);
            Child(unarmed, Clip(Strafe, "RunForwardRight"), run * diag, run * diag);
            Child(unarmed, Clip(Strafe, "RunForwardRight"), -run * diag, run * diag, true);
            Child(unarmed, Clip(Strafe, "WalkBackRight"), walk * diag, -walk * diag);
            Child(unarmed, Clip(Strafe, "WalkBackRight"), -walk * diag, -walk * diag, true);
            Child(unarmed, Clip(Strafe, "RunBackRight"), run * diag, -run * diag);
            Child(unarmed, Clip(Strafe, "RunBackRight"), -run * diag, -run * diag, true);

            BlendTree armed = Tree(ac, "Armed");
            Child(armed, Clip(Shooter, "AimedIdle"), 0f, 0f);
            Child(armed, Clip(Shooter, "AimedWalk"), 0f, walk);
            Child(armed, Clip(Shooter, "AimedRunForward/Back"), 0f, run);
            Child(armed, Clip(Shooter, "AimedWalkBack"), 0f, -walk);
            Child(armed, Clip(Shooter, "AimedWalkBack"), 0f, -run, false, 1.6f);
            Child(armed, Clip(Shooter, "AimedWalkLeft"), -walk, 0f);
            Child(armed, Clip(Shooter, "AimedWalkRight"), walk, 0f);
            Child(armed, Clip(Shooter, "AimedRunRight/Left"), run, 0f);
            Child(armed, Clip(Shooter, "AimedRunRight/Left"), -run, 0f, true);

            BlendTree crouched = Tree(ac, "Crouched");
            Child(crouched, Clip(Shooter, "AimedCrouchIdle"), 0f, 0f);
            Child(crouched, Clip(Shooter, "AimedCrouchWalk"), 0f, crouch);
            Child(crouched, Clip(Shooter, "AimedCrouchWalkBack"), 0f, -crouch);
            Child(crouched, Clip(Shooter, "AimedCrouchWalkLeft"), -crouch, 0f);
            Child(crouched, Clip(Shooter, "AimedCrouchWalkRight"), crouch, 0f);

            AnimatorState sUnarmed = sm.AddState("Unarmed", new Vector3(300f, 0f));
            sUnarmed.motion = unarmed;
            AnimatorState sArmed = sm.AddState("Armed", new Vector3(300f, 120f));
            sArmed.motion = armed;
            AnimatorState sCrouch = sm.AddState("Crouch", new Vector3(560f, 60f));
            sCrouch.motion = crouched;
            AnimatorState sSprint = sm.AddState("Sprint", new Vector3(40f, 60f));
            sSprint.motion = Clip(Free, "Sprint");
            AnimatorState sAir = sm.AddState("Air", new Vector3(300f, -140f));
            sAir.motion = Clip(Actions, "Falling");
            AnimatorState sLand = sm.AddState("Land", new Vector3(560f, -140f));
            sLand.motion = Clip(Actions, "Roll");
            sm.defaultState = sUnarmed;

            string A = FighterView.Params.Armed, C = FighterView.Params.Crouch, S = FighterView.Params.Sprint,
                G = FighterView.Params.Grounded, F = FighterView.Params.Flying;
            Link(sUnarmed, sArmed, 0.15f, (A, true));
            Link(sArmed, sUnarmed, 0.15f, (A, false));
            Link(sUnarmed, sCrouch, 0.15f, (C, true));
            Link(sArmed, sCrouch, 0.15f, (C, true));
            Link(sCrouch, sArmed, 0.15f, (C, false), (A, true));
            Link(sCrouch, sUnarmed, 0.15f, (C, false), (A, false));
            Link(sUnarmed, sSprint, 0.15f, (S, true));
            Link(sArmed, sSprint, 0.15f, (S, true));
            Link(sSprint, sArmed, 0.15f, (S, false), (A, true));
            Link(sSprint, sUnarmed, 0.15f, (S, false), (A, false));

            // Turning on the spot (owner, 2026-12-04: third person like Fortnite): Invector's turn clips step the feet
            // round while FighterView turns the body (root motion stays off, so the clips' own turn is dropped); played
            // at the view's turn speed (turnOnSpotSpeed against the clip's 90 degrees), doubled by TurnRate
            float turnSpeed = CannonSettings.Current.turnOnSpotSpeed;
            foreach ((string name, string param, Vector3 at) in new[] { ("TurnLeft", FighterView.Params.TurnLeft, new Vector3(560f, 180f)), ("TurnRight", FighterView.Params.TurnRight, new Vector3(560f, 240f)) })
            {
                AnimationClip turn = Clip(Free, name == "TurnLeft" ? "Turn_90_L" : "Turn_90_R");
                if (turn == null) continue;
                AnimatorState s = sm.AddState(name, at);
                s.motion = turn;
                s.speed = Mathf.Clamp(turnSpeed * turn.length / 90f, 0.5f, 3f);
                s.speedParameter = FighterView.Params.TurnRate;
                s.speedParameterActive = true;
                Link(sUnarmed, s, 0.12f, (param, true));
                Link(sArmed, s, 0.12f, (param, true));
                Link(s, sUnarmed, 0.15f, (param, false), (A, false));
                Link(s, sArmed, 0.15f, (param, false), (A, true));
                Link(s, sCrouch, 0.15f, (C, true));
                Link(s, sSprint, 0.15f, (S, true));
            }

            // Parkour (owner, 2026-11-30): the wall run and the run up a wall on Invector's sprint (FighterView
            // tilts the body), the hang on the ladder idle (hands up on the wall), the pull-up on the ladder's top exit
            string WR = FighterView.Params.WallRun, WC = FighterView.Params.WallClimb, HG = FighterView.Params.Hang, CL = FighterView.Params.Climb;
            AnimatorState sWallRun = sm.AddState("WallRun", new Vector3(40f, -260f));
            sWallRun.motion = Clip(Free, "Sprint");
            sWallRun.speed = 1.25f;
            AnimatorState sWallClimb = sm.AddState("WallClimb", new Vector3(240f, -260f));
            sWallClimb.motion = Clip(Free, "Sprint");
            sWallClimb.speed = 1.45f;
            AnimatorState sHang = sm.AddState("Hang", new Vector3(440f, -260f));
            sHang.motion = Clip(Ladder, "IdleLadder_Left");
            AnimatorState sClimb = sm.AddState("Climb", new Vector3(640f, -260f));
            AnimationClip exit = Clip(Ladder, "ExitLadderTop_Left");
            sClimb.motion = exit;
            // Played over the rules' pull-up time
            if (exit != null) sClimb.speed = Mathf.Clamp(exit.length / Mathf.Max(0.2f, CannonSettings.Current.climbSeconds), 0.5f, 3f);
            // Roof ladders (GDD): Invector's ladder climb, run by the climb's speed (LadderRate, m/s: backwards on the
            // way down, still between); its own rise per second (root motion, off here) sets the pace. Over the top
            // is the pull-up above (the ladder's top exit)
            string LD = FighterView.Params.Ladder;
            AnimatorState sLadder = sm.AddState("Ladder", new Vector3(840f, -260f));
            AnimationClip rungs = Clip(Ladder, "ClimbLadder_Left");
            sLadder.motion = rungs;
            float rise = rungs != null ? Mathf.Abs(rungs.averageSpeed.y) : 0f;
            sLadder.speed = 1f / Mathf.Clamp(rise > 0.3f ? rise : 1.1f, 0.5f, 2.5f);
            Debug.Log($"[CannonCity] Ladder climb clip rises {rise:0.00} m/s (state speed {sLadder.speed:0.00} per m/s of climb).");
            sLadder.speedParameter = FighterView.Params.LadderRate;
            sLadder.speedParameterActive = true;
            // Onto a ladder from its roof (session 14): the pull-up backwards, its time set by the view (ClimbDownTime, 1 to 0)
            string CD = FighterView.Params.ClimbDown;
            AnimatorState sClimbDown = sm.AddState("ClimbDown", new Vector3(1040f, -260f));
            sClimbDown.motion = exit;
            sClimbDown.timeParameter = FighterView.Params.ClimbDownTime;
            sClimbDown.timeParameterActive = true;
            foreach ((AnimatorState state, string param) in new[] { (sClimb, CL), (sLadder, LD), (sClimbDown, CD), (sHang, HG), (sWallClimb, WC), (sWallRun, WR) })
            {
                AnimatorStateTransition into = sm.AddAnyStateTransition(state);
                into.AddCondition(AnimatorConditionMode.If, 0f, param);
                into.duration = state == sClimb ? 0.06f : 0.12f;
                into.canTransitionToSelf = false;
                AnimatorStateTransition outAir = state.AddTransition(sAir);
                outAir.AddCondition(AnimatorConditionMode.IfNot, 0f, param);
                outAir.AddCondition(AnimatorConditionMode.IfNot, 0f, G);
                outAir.duration = 0.15f;
                AnimatorStateTransition outGround = state.AddTransition(sUnarmed);
                outGround.AddCondition(AnimatorConditionMode.IfNot, 0f, param);
                outGround.AddCondition(AnimatorConditionMode.If, 0f, G);
                outGround.duration = 0.15f;
            }

            // Emotes and the victory dance (GDD; session 14): the kung fu project's dances (Mixamo's, facing forward)
            // over the whole body, by the Emote number (1..3; the snapshot's), back to the legs' state when it ends
            string E = FighterView.Params.Emote;
            for (int k = 0; k < Dances.Length; k++)
            {
                AnimationClip dance = AssetDatabase.LoadAssetAtPath<AnimationClip>(Extras + Dances[k] + ".anim");
                if (dance == null)
                {
                    Missing.Add("UFE/Extras/" + Dances[k]);
                    continue;
                }
                AnimatorState s = sm.AddState("Emote" + (k + 1), new Vector3(40f + 220f * k, 320f));
                s.motion = dance;
                AnimatorStateTransition into = sm.AddAnyStateTransition(s);
                into.AddCondition(AnimatorConditionMode.Equals, k + 1, E);
                into.duration = 0.2f;
                into.canTransitionToSelf = false;
                AnimatorStateTransition done = s.AddTransition(sUnarmed);
                done.AddCondition(AnimatorConditionMode.NotEqual, k + 1, E);
                done.duration = 0.2f;
            }

            // Down after a blast (session 14): Invector's get-ups, from the back or the front (they face forward; the
            // UFE knock-downs keep a fighting game's side-on stance), paced to the rules' time down
            string D = FighterView.Params.Down, DB = FighterView.Params.DownBack;
            foreach ((string name, bool fromBack) in new[] { ("GetUpFromBack", true), ("GetUpFromBelly", false) })
            {
                AnimationClip getUp = Clip(Actions, name);
                if (getUp == null) continue;
                AnimatorState s = sm.AddState(name, new Vector3(fromBack ? 40f : 260f, 440f));
                s.motion = getUp;
                s.speed = Mathf.Clamp(getUp.length / Mathf.Max(0.3f, CannonSettings.Current.blastGetUpSeconds), 0.5f, 3f);
                AnimatorStateTransition into = sm.AddAnyStateTransition(s);
                into.AddCondition(AnimatorConditionMode.If, 0f, D);
                into.AddCondition(fromBack ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, DB);
                into.duration = 0.1f;
                into.canTransitionToSelf = false;
                AnimatorStateTransition done = s.AddTransition(sUnarmed);
                done.AddCondition(AnimatorConditionMode.IfNot, 0f, D);
                done.duration = 0.2f;
            }

            AnimatorStateTransition toAir = sm.AddAnyStateTransition(sAir);
            toAir.AddCondition(AnimatorConditionMode.If, 0f, F);
            toAir.duration = 0.15f;
            toAir.canTransitionToSelf = false;
            AnimatorStateTransition fall = sm.AddAnyStateTransition(sAir);
            fall.AddCondition(AnimatorConditionMode.IfNot, 0f, G);
            fall.AddCondition(AnimatorConditionMode.IfNot, 0f, F);
            foreach (string p in new[] { WR, WC, HG, CL, LD, CD }) fall.AddCondition(AnimatorConditionMode.IfNot, 0f, p);
            fall.duration = 0.2f;
            fall.canTransitionToSelf = false;
            AnimatorStateTransition land = sAir.AddTransition(sLand);
            land.AddCondition(AnimatorConditionMode.If, 0f, FighterView.Params.Land);
            land.duration = 0.05f;
            AnimatorStateTransition back = sAir.AddTransition(sUnarmed);
            back.AddCondition(AnimatorConditionMode.If, 0f, G);
            back.AddCondition(AnimatorConditionMode.IfNot, 0f, F);
            back.duration = 0.12f;
            AnimatorStateTransition rolled = sLand.AddTransition(sUnarmed);
            rolled.hasExitTime = true;
            rolled.exitTime = 0.85f;
            rolled.duration = 0.15f;

            // Upper body: shots, reloads, the throw and the punch over whatever the legs do
            AvatarMask mask = UpperBodyMask();
            ac.AddLayer("Upper");
            AnimatorControllerLayer[] layers = ac.layers;
            // The base layer's IK pass lets FighterIK turn the torso and head to the aim while the legs run
            layers[0].iKPass = true;
            layers[1].avatarMask = mask;
            layers[1].defaultWeight = 1f;
            layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
            ac.layers = layers;
            AnimatorStateMachine up = ac.layers[1].stateMachine;
            AnimatorState empty = up.AddState("Empty", new Vector3(300f, 0f));
            up.defaultState = empty;
            string H = FighterView.Params.Heavy;
            Action(up, empty, "ShootRifle", Clip(Shots, "Shot_Rifle"), FighterView.Params.Shoot, (H, true), 0.05f);
            Action(up, empty, "ShootPistol", Clip(Shots, "Shot_Pistol"), FighterView.Params.Shoot, (H, false), 0.05f);
            Action(up, empty, "ReloadRifle", Clip(Shots, "Reload_Rifle"), FighterView.Params.Reload, (H, true), 0.1f);
            Action(up, empty, "ReloadPistol", Clip(Shots, "Reload_Pistol"), FighterView.Params.Reload, (H, false), 0.1f);
            Action(up, empty, "Throw", Clip(Shots, "Grenade_throw"), FighterView.Params.Throw, (null, false), 0.08f);
            Action(up, empty, "Punch", Clip(Punch, null), FighterView.Params.Punch, (null, false), 0.05f);

            EditorUtility.SetDirty(ac);
            return ac;
        }

        private static BlendTree Tree(AnimatorController ac, string name)
        {
            BlendTree t = new BlendTree
            {
                name = name,
                blendType = BlendTreeType.FreeformDirectional2D,
                blendParameter = FighterView.Params.MoveX,
                blendParameterY = FighterView.Params.MoveZ,
                useAutomaticThresholds = false,
                hideFlags = HideFlags.HideInHierarchy
            };
            AssetDatabase.AddObjectToAsset(t, ac);
            return t;
        }

        private static void Child(BlendTree t, AnimationClip clip, float x, float z, bool mirror = false, float speed = 1f)
        {
            if (clip == null) return;
            t.AddChild(clip, new Vector2(x, z));
            ChildMotion[] c = t.children;
            c[c.Length - 1].mirror = mirror;
            c[c.Length - 1].timeScale = speed;
            t.children = c;
        }

        private static void Link(AnimatorState from, AnimatorState to, float duration, params (string param, bool on)[] conditions)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = duration;
            foreach ((string param, bool on) in conditions)
                t.AddCondition(on ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, param);
        }

        private static void Action(AnimatorStateMachine sm, AnimatorState empty, string name, AnimationClip clip, string trigger, (string param, bool on) extra, float fade)
        {
            if (clip == null) return;
            AnimatorState s = sm.AddState(name, new Vector3(560f, 60f * sm.states.Length));
            s.motion = clip;
            AnimatorStateTransition t = sm.AddAnyStateTransition(s);
            t.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            if (extra.param != null) t.AddCondition(extra.on ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, extra.param);
            t.duration = fade;
            t.canTransitionToSelf = true;
            AnimatorStateTransition done = s.AddTransition(empty);
            done.hasExitTime = true;
            done.exitTime = 0.9f;
            done.duration = 0.12f;
        }

        private static AvatarMask UpperBodyMask()
        {
            AssetDatabase.DeleteAsset(MaskPath);
            AvatarMask m = new AvatarMask();
            for (AvatarMaskBodyPart p = 0; p < AvatarMaskBodyPart.LastBodyPart; p++) m.SetHumanoidBodyPartActive(p, false);
            foreach (AvatarMaskBodyPart p in new[]
                     {
                         AvatarMaskBodyPart.Body, AvatarMaskBodyPart.Head, AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm,
                         AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers, AvatarMaskBodyPart.LeftHandIK, AvatarMaskBodyPart.RightHandIK
                     })
                m.SetHumanoidBodyPartActive(p, true);
            AssetDatabase.CreateAsset(m, MaskPath);
            return m;
        }

        private static Material OutfitMaterial()
        {
            string path = GenDir + "/Outfit.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("CannonCity/ToonLit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", Color.white);
            m.SetColor("_Color", Color.white);
            m.SetFloat("_Toon", 1f);
            m.SetFloat("_LitAmbient", 0.7f);
            m.SetFloat("_Rim", 0.3f);
            m.SetColor("_ShadowTint", new Color(0.82f, 0.78f, 0.92f));
            EditorUtility.SetDirty(m);
            return m;
        }

        private static float MeasureHeight(GameObject model)
        {
            if (model == null) return 1.8f;
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            go.transform.localScale = Vector3.one;
            Bounds b = new Bounds(go.transform.position, Vector3.zero);
            bool any = false;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            Object.DestroyImmediate(go);
            return any ? b.size.y : 1.8f;
        }

        /// <summary>
        /// A Low Poly Guns model measured in its own space: the muzzle end of the longest axis (the thin end), up, the
        /// length, and a grip about a third of the way from the back, low down (where the right hand holds it).
        /// </summary>
        private static FighterKit.GunModel Gun(GunKind kind, string file, float length, Vector3? muzzle = null, Vector3? gripAt = null)
        {
            string path = file.StartsWith("Assets/") ? file : $"Assets/ThirdParty/Low Poly Guns/Prefabs/Guns/{file}.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Missing.Add("gun " + file);
                return null;
            }
            var pts = new List<Vector3>();
            Matrix4x4 toRoot = prefab.transform.worldToLocalMatrix;
            foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Matrix4x4 m = toRoot * mf.transform.localToWorldMatrix;
                foreach (Vector3 v in mf.sharedMesh.vertices) pts.Add(m.MultiplyPoint3x4(v));
            }
            if (pts.Count == 0) return null;
            Vector3 min = pts[0], max = pts[0];
            foreach (Vector3 p in pts) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
            Vector3 size = max - min;
            int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            int upAxis = axis == 1 ? 2 : 1;
            int side = 3 - axis - upAxis;
            float Section(bool high)
            {
                float lo = float.MaxValue, hi = float.MinValue, lo2 = float.MaxValue, hi2 = float.MinValue;
                float edge = high ? max[axis] - size[axis] * 0.12f : min[axis] + size[axis] * 0.12f;
                foreach (Vector3 p in pts)
                {
                    if (high ? p[axis] < edge : p[axis] > edge) continue;
                    lo = Mathf.Min(lo, p[upAxis]); hi = Mathf.Max(hi, p[upAxis]);
                    lo2 = Mathf.Min(lo2, p[side]); hi2 = Mathf.Max(hi2, p[side]);
                }
                return (hi - lo) * (hi2 - lo2);
            }
            float sign = muzzle.HasValue ? Mathf.Sign(muzzle.Value[axis] != 0f ? muzzle.Value[axis] : 1f) : Section(true) < Section(false) ? 1f : -1f;
            Vector3 forward = Vector3.zero, up = Vector3.zero;
            forward[axis] = sign;
            up[upAxis] = 1f;
            Vector3 grip = (min + max) * 0.5f;
            grip[axis] = sign > 0f ? min[axis] + size[axis] * 0.3f : max[axis] - size[axis] * 0.3f;
            grip[upAxis] = min[upAxis] + size[upAxis] * 0.35f;
            // A model of our own says where its pistol grip is (the bazooka's hangs under the tube)
            if (gripAt.HasValue) grip = gripAt.Value;
            return new FighterKit.GunModel
            {
                kind = kind, prefab = prefab, scale = length / Mathf.Max(0.001f, size[axis]),
                forward = forward, up = up, length = size[axis], grip = grip
            };
        }
    }
}
