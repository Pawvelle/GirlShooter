using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class TacticalAnimationBuilder
{
    const string AnimDir = "Assets/Env/Harbor/Animations/";
    const string ControllerPath = "Assets/Env/Harbor/Rifle Locomotion.controller";
    const string MaskPath = AnimDir + "UpperBodyMask.mask";

    static readonly Dictionary<string, int> MuscleLookup = BuildMuscleLookup();

    static Dictionary<string, int> BuildMuscleLookup()
    {
        var map = new Dictionary<string, int>(StringComparer.Ordinal);
        string[] names = HumanTrait.MuscleName;
        for (int i = 0; i < names.Length; i++)
            map[names[i]] = i;
        return map;
    }

    sealed class ClipBuilder
    {
        readonly AnimationClip clip;
        readonly float duration;
        readonly bool loop;
        readonly Dictionary<string, AnimationCurve> curves = new Dictionary<string, AnimationCurve>(StringComparer.Ordinal);

        public ClipBuilder(string name, float duration, bool loop)
        {
            this.duration = duration;
            this.loop = loop;
            clip = new AnimationClip { name = name, frameRate = 60f };
        }

        AnimationCurve Curve(string property)
        {
            if (!curves.TryGetValue(property, out var curve))
            {
                curve = new AnimationCurve();
                curves[property] = curve;
            }
            return curve;
        }

        public void Muscle(string muscleName, float tNorm, float value)
        {
            if (!MuscleLookup.ContainsKey(muscleName))
                throw new InvalidOperationException("Unknown Humanoid muscle: '" + muscleName + "'. Valid: " + string.Join(" | ", HumanTrait.MuscleName));
            Curve(muscleName).AddKey(tNorm * duration, value);
        }

        public void RootPose(float tNorm, Vector3 rootT, Vector3 eulerDeg)
        {
            float t = tNorm * duration;
            Curve("RootT.x").AddKey(t, rootT.x);
            Curve("RootT.y").AddKey(t, rootT.y);
            Curve("RootT.z").AddKey(t, rootT.z);
            Quaternion q = Quaternion.Euler(eulerDeg);
            Curve("RootQ.x").AddKey(t, q.x);
            Curve("RootQ.y").AddKey(t, q.y);
            Curve("RootQ.z").AddKey(t, q.z);
            Curve("RootQ.w").AddKey(t, q.w);
        }

        public AnimationClip Save(string path)
        {
            foreach (var kv in curves)
            {
                var curve = kv.Value;
                if (loop && curve.length >= 2)
                {
                    var last = curve.keys[curve.length - 1];
                    last.value = curve.keys[0].value;
                    curve.MoveKey(curve.length - 1, last);
                }
                for (int i = 0; i < curve.length; i++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
                    AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
                }
                clip.SetCurve(string.Empty, typeof(Animator), kv.Key, curve);
            }

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            settings.loopBlend = loop;
            settings.keepOriginalOrientation = true;
            settings.keepOriginalPositionY = true;
            settings.keepOriginalPositionXZ = true;
            settings.heightFromFeet = false;
            settings.cycleOffset = 0f;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(clip, existing);
                UnityEngine.Object.DestroyImmediate(clip);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }
    }

    static AnimationClip LoadMocap(string suffix)
    {
        string source = "Assets/UnityChan/Animations/unitychan_" + suffix + ".fbx";
        var clip = AssetDatabase.LoadAllAssetsAtPath(source).OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__", StringComparison.Ordinal));
        if (clip == null)
            throw new InvalidOperationException("Missing UnityChan mocap clip: " + source);
        return clip;
    }

    static AvatarMask BuildUpperBodyMask()
    {
        var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(MaskPath);
        if (mask == null)
        {
            mask = new AvatarMask();
            AssetDatabase.CreateAsset(mask, MaskPath);
        }

        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Root, false);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg, false);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg, false);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFootIK, false);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFootIK, false);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftHandIK, false);
        mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightHandIK, false);
        EditorUtility.SetDirty(mask);
        return mask;
    }

    [MenuItem("GirlShooter/Rebuild Character Locomotion")]
    public static void RebuildFromCli() => BuildAll();

    public static AnimatorController BuildAll()
    {
        Directory.CreateDirectory(AnimDir);

        // Genuine 60fps Humanoid mocap: direct straight/turn clips for ZZZ free locomotion,
        // and symmetrical straight-derived angled clips for crisp 8-way combat strafing.
        var idle = LoadMocap("WAIT00");
        var walkF = LoadMocap("WALK00_F");
        var walkL = LoadMocap("WALK00_L");
        var walkR = LoadMocap("WALK00_R");
        var walkB = LoadMocap("WALK00_B");
        var runF = LoadMocap("RUN00_F");
        var runL = LoadMocap("RUN00_L");
        var runR = LoadMocap("RUN00_R");
        var walkDiagL = BuildAngledMocapClip("Tactical_Walk_DiagL", walkF, -42f);
        var walkDiagR = BuildAngledMocapClip("Tactical_Walk_DiagR", walkF, 42f);
        var runFwdL = BuildAngledMocapClip("Tactical_Run_FwdL", runF, -32f);
        var runFwdR = BuildAngledMocapClip("Tactical_Run_FwdR", runF, 32f);
        var runDiagL = BuildAngledMocapClip("Tactical_Run_DiagL", runF, -42f);
        var runDiagR = BuildAngledMocapClip("Tactical_Run_DiagR", runF, 42f);
        var backDiagL = BuildAngledMocapClip("Tactical_Back_DiagL", walkB, 30f);
        var backDiagR = BuildAngledMocapClip("Tactical_Back_DiagR", walkB, -30f);

        var jumpRise = BuildZzzJump("Tactical_Jump_Rise", 1);
        var jumpApex = BuildZzzJump("Tactical_Jump_Apex", 0);
        var jumpFall = BuildZzzJump("Tactical_Jump_Fall", -1);
        var jumpLand = BuildJumpLandFromMocap(LoadMocap("JUMP00B"));
        var runStopClip = BuildRunStop("Tactical_Run_Stop");
        var turn180Clip = BuildTurn180("Tactical_Turn_180");
        var slideClip = BuildSlide("Tactical_Slide");
        var deathClip = BuildDeath("Tactical_Death");

        // True knee-bent crouch idle + real 60fps mocap-derived 8-way crouch walk
        var crouchIdle = BuildCrouchIdle("Tactical_Crouch_Idle");
        var crouchF = BuildCrouchedMocapClip("Tactical_Crouch_F", walkF, 0f);
        var crouchB = BuildCrouchedMocapClip("Tactical_Crouch_B", walkB, 0f);
        var crouchL = BuildCrouchedMocapClip("Tactical_Crouch_L", walkF, -44f);
        var crouchR = BuildCrouchedMocapClip("Tactical_Crouch_R", walkF, 44f);
        var crouchFwdL = BuildCrouchedMocapClip("Tactical_Crouch_FwdL", walkF, -30f);
        var crouchFwdR = BuildCrouchedMocapClip("Tactical_Crouch_FwdR", walkF, 30f);
        var crouchBackL = BuildCrouchedMocapClip("Tactical_Crouch_BackL", walkB, 30f);
        var crouchBackR = BuildCrouchedMocapClip("Tactical_Crouch_BackR", walkB, -30f);

        var dodgeF = BuildDodge("Tactical_Dodge_F", 0f, 1f);
        var dodgeB = BuildDodge("Tactical_Dodge_B", 0f, -1f);
        var dodgeL = BuildDodge("Tactical_Dodge_L", -1f, 0f);
        var dodgeR = BuildDodge("Tactical_Dodge_R", 1f, 0f);

        // Layer 1 upper-body tactical torso stabilization (negative Front-Back in Unity Humanoid flexes forward)
        var upperCombat = BuildUpperBodyClip("Tactical_Upper_Combat", 2.0f, -0.14f, -0.10f, -0.05f, 0.02f, 0f);
        var upperSprint = BuildUpperBodyClip("Tactical_Upper_Sprint", 1.4f, -0.22f, -0.15f, -0.07f, 0.08f, -0.06f);
        var upperCrouch = BuildUpperBodyClip("Tactical_Upper_Crouch", 1.8f, 0.05f, 0.04f, 0.02f, -0.04f, -0.05f);
        var upperAirborne = BuildUpperBodyClip("Tactical_Upper_Airborne", 1.2f, -0.22f, -0.14f, -0.06f, 0.06f, 0.14f);
        var upperSlide = BuildUpperBodyClip("Tactical_Upper_Slide", 1.2f, 0f, 0f, 0f, 0f, -0.08f);

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        else
        {
            controller.layers = Array.Empty<AnimatorControllerLayer>();
            controller.parameters = Array.Empty<AnimatorControllerParameter>();
            foreach (var subAsset in AssetDatabase.LoadAllAssetsAtPath(ControllerPath))
                if (subAsset != controller) UnityEngine.Object.DestroyImmediate(subAsset, true);
            controller.AddLayer("Base Layer");
        }

        controller.AddParameter("Side", AnimatorControllerParameterType.Float);
        controller.AddParameter("Forward", AnimatorControllerParameterType.Float);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("FreeMove", AnimatorControllerParameterType.Bool);
        controller.AddParameter("FreeSpeed", AnimatorControllerParameterType.Float);
        controller.AddParameter("Turn", AnimatorControllerParameterType.Float);
        controller.AddParameter(new AnimatorControllerParameter
        {
            name = "LocomotionSpeed",
            type = AnimatorControllerParameterType.Float,
            defaultFloat = 1f
        });
        controller.AddParameter("RunStop", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Turn180", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Crouched", AnimatorControllerParameterType.Float);
        controller.AddParameter("Sprinting", AnimatorControllerParameterType.Float);
        controller.AddParameter("Aiming", AnimatorControllerParameterType.Float);
        controller.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
        controller.AddParameter("VerticalSpeed", AnimatorControllerParameterType.Float);
        controller.AddParameter("Sliding", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Dead", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Dodge", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("DodgeX", AnimatorControllerParameterType.Float);
        controller.AddParameter("DodgeZ", AnimatorControllerParameterType.Float);

        var upperMask = BuildUpperBodyMask();

        var layers = controller.layers;
        layers[0].iKPass = true;
        controller.layers = layers;
        var sm = controller.layers[0].stateMachine;

        // 1) Base Layer Combat Locomotion (Idle + 13-point omnidirectional diagonal run/walk)
        var standState = sm.AddState("StandLocomotion");
        var standBlend = new BlendTree
        {
            name = "Stand Locomotion",
            blendType = BlendTreeType.FreeformCartesian2D,
            blendParameter = "Side",
            blendParameterY = "Forward",
            useAutomaticThresholds = false
        };
        AssetDatabase.AddObjectToAsset(standBlend, controller);
        standState.motion = standBlend;

        standBlend.AddChild(idle, Vector2.zero);                                // 0
        standBlend.AddChild(walkF, new Vector2(0f, 0.45f));                     // 1
        standBlend.AddChild(walkB, new Vector2(0f, -0.45f));                    // 2
        standBlend.AddChild(walkDiagL, new Vector2(-0.45f, 0f));                // 3
        standBlend.AddChild(walkDiagR, new Vector2(0.45f, 0f));                 // 4
        standBlend.AddChild(runF, new Vector2(0f, 1.0f));                       // 5
        standBlend.AddChild(walkB, new Vector2(0f, -1.0f));                     // 6
        standBlend.AddChild(runFwdL, new Vector2(-0.70f, 0.70f));               // 7
        standBlend.AddChild(runFwdR, new Vector2(0.70f, 0.70f));                // 8
        standBlend.AddChild(runDiagL, new Vector2(-1.0f, 0f));                  // 9
        standBlend.AddChild(runDiagR, new Vector2(1.0f, 0f));                   // 10
        standBlend.AddChild(backDiagL, new Vector2(-0.70f, -0.70f));            // 11
        standBlend.AddChild(backDiagR, new Vector2(0.70f, -0.70f));             // 12
        standBlend.AddChild(runF, new Vector2(0f, 1.45f));                      // 13

        var standChildren = standBlend.children;
        standChildren[6].timeScale = 1.35f;   // fast backpedal
        standChildren[11].timeScale = 1.25f;
        standChildren[12].timeScale = 1.25f;
        standChildren[13].timeScale = 1.22f;  // tactical sprint stride
        standBlend.children = standChildren;

        // 1b) Base Layer ZZZ Free Locomotion (360-deg directional run/sprint with turn banking)
        var freeState = sm.AddState("FreeLocomotion");
        var freeBlend = new BlendTree
        {
            name = "Free Locomotion",
            blendType = BlendTreeType.FreeformCartesian2D,
            blendParameter = "Turn",
            blendParameterY = "FreeSpeed",
            useAutomaticThresholds = false
        };
        AssetDatabase.AddObjectToAsset(freeBlend, controller);
        freeState.motion = freeBlend;
        freeState.speedParameterActive = true;
        freeState.speedParameter = "LocomotionSpeed";

        freeBlend.AddChild(idle, Vector2.zero);                                 // 0
        freeBlend.AddChild(walkL, new Vector2(-1.4f, 0.45f));                   // 1
        freeBlend.AddChild(walkF, new Vector2(0f, 0.45f));                      // 2
        freeBlend.AddChild(walkR, new Vector2(1.4f, 0.45f));                    // 3
        freeBlend.AddChild(runL, new Vector2(-1.4f, 1.0f));                     // 4
        freeBlend.AddChild(runF, new Vector2(0f, 1.0f));                        // 5
        freeBlend.AddChild(runR, new Vector2(1.4f, 1.0f));                      // 6
        freeBlend.AddChild(runL, new Vector2(-1.4f, 1.45f));                    // 7
        freeBlend.AddChild(runF, new Vector2(0f, 1.45f));                       // 8
        freeBlend.AddChild(runR, new Vector2(1.4f, 1.45f));                     // 9

        var freeChildren = freeBlend.children;
        freeChildren[7].timeScale = 1.24f;
        freeChildren[8].timeScale = 1.24f;
        freeChildren[9].timeScale = 1.24f;
        freeBlend.children = freeChildren;

        // 1c) ZZZ Quick-Stop & 180-deg Pivot States
        var runStopState = sm.AddState("RunStop");
        runStopState.motion = runStopClip;
        runStopState.speed = 1.0f;

        var turn180State = sm.AddState("Turn180");
        turn180State.motion = turn180Clip;
        turn180State.speed = 1.0f;

        // 2) Crouch Locomotion (8-way mocap-derived crouch walk)
        var crouchState = sm.AddState("CrouchLocomotion");
        var crouchBlend = new BlendTree
        {
            name = "Crouch Locomotion",
            blendType = BlendTreeType.FreeformCartesian2D,
            blendParameter = "Side",
            blendParameterY = "Forward",
            useAutomaticThresholds = false
        };
        AssetDatabase.AddObjectToAsset(crouchBlend, controller);
        crouchState.motion = crouchBlend;

        crouchBlend.AddChild(crouchIdle, Vector2.zero);
        crouchBlend.AddChild(crouchF, new Vector2(0f, 0.55f));
        crouchBlend.AddChild(crouchB, new Vector2(0f, -0.55f));
        crouchBlend.AddChild(crouchL, new Vector2(-0.55f, 0f));
        crouchBlend.AddChild(crouchR, new Vector2(0.55f, 0f));
        crouchBlend.AddChild(crouchFwdL, new Vector2(-0.39f, 0.39f));
        crouchBlend.AddChild(crouchFwdR, new Vector2(0.39f, 0.39f));
        crouchBlend.AddChild(crouchBackL, new Vector2(-0.39f, -0.39f));
        crouchBlend.AddChild(crouchBackR, new Vector2(0.39f, -0.39f));

        // 3) Tactical Slide State (Low knee-slide with extended lead leg)
        var slideState = sm.AddState("Slide");
        slideState.motion = slideClip;
        slideState.speed = 1.0f;

        // 4) Airborne & Land (mocap-sliced JUMP00B rise -> apex -> fall -> landing absorb)
        var airState = sm.AddState("Airborne");
        var airBlend = new BlendTree
        {
            name = "Airborne Blend",
            blendType = BlendTreeType.Simple1D,
            blendParameter = "VerticalSpeed",
            useAutomaticThresholds = false
        };
        AssetDatabase.AddObjectToAsset(airBlend, controller);
        airBlend.AddChild(jumpFall, -5.5f);
        airBlend.AddChild(jumpApex, 0.0f);
        airBlend.AddChild(jumpRise, 4.8f);
        airState.motion = airBlend;
        airState.speed = 1.0f;

        var landState = sm.AddState("Land");
        landState.motion = jumpLand;

        // 5) Evasive Tactical Dodge
        var dodgeState = sm.AddState("Dodge");
        var dodgeBlend = new BlendTree
        {
            name = "Dodge Blend",
            blendType = BlendTreeType.FreeformDirectional2D,
            blendParameter = "DodgeX",
            blendParameterY = "DodgeZ",
            useAutomaticThresholds = false
        };
        AssetDatabase.AddObjectToAsset(dodgeBlend, controller);
        dodgeState.motion = dodgeBlend;
        dodgeBlend.AddChild(dodgeF, new Vector2(0f, 1f));
        dodgeBlend.AddChild(dodgeB, new Vector2(0f, -1f));
        dodgeBlend.AddChild(dodgeL, new Vector2(-1f, 0f));
        dodgeBlend.AddChild(dodgeR, new Vector2(1f, 0f));

        // 6) 2-Phase Combat Death State (Kneel -> Topple to asphalt)
        var deathState = sm.AddState("Death");
        deathState.motion = deathClip;
        deathState.speed = 1.0f;

        sm.defaultState = standState;

        // Transitions: Combat (StandLocomotion) <-> ZZZ FreeLocomotion
        var toFree = standState.AddTransition(freeState);
        toFree.AddCondition(AnimatorConditionMode.If, 0f, "FreeMove");
        toFree.hasExitTime = false;
        toFree.duration = 0.11f;
        toFree.interruptionSource = TransitionInterruptionSource.Destination;

        var toCombat = freeState.AddTransition(standState);
        toCombat.AddCondition(AnimatorConditionMode.IfNot, 0f, "FreeMove");
        toCombat.hasExitTime = false;
        toCombat.duration = 0.09f;
        toCombat.interruptionSource = TransitionInterruptionSource.Destination;

        // Transitions: FreeLocomotion <-> RunStop (Quick-Stop) & Turn180 (Pivot)
        var toRunStop = freeState.AddTransition(runStopState);
        toRunStop.AddCondition(AnimatorConditionMode.If, 0f, "RunStop");
        toRunStop.hasExitTime = false;
        toRunStop.duration = 0.06f;

        var runStopResume = runStopState.AddTransition(freeState);
        runStopResume.AddCondition(AnimatorConditionMode.Greater, 0.15f, "FreeSpeed");
        runStopResume.AddCondition(AnimatorConditionMode.If, 0f, "FreeMove");
        runStopResume.hasExitTime = false;
        runStopResume.duration = 0.07f;
        runStopResume.interruptionSource = TransitionInterruptionSource.Destination;

        var runStopToCombat = runStopState.AddTransition(standState);
        runStopToCombat.AddCondition(AnimatorConditionMode.IfNot, 0f, "FreeMove");
        runStopToCombat.hasExitTime = false;
        runStopToCombat.duration = 0.07f;
        runStopToCombat.interruptionSource = TransitionInterruptionSource.Destination;

        var runStopToCrouch = runStopState.AddTransition(crouchState);
        runStopToCrouch.AddCondition(AnimatorConditionMode.Greater, 0.5f, "Crouched");
        runStopToCrouch.hasExitTime = false;
        runStopToCrouch.duration = 0.09f;
        runStopToCrouch.interruptionSource = TransitionInterruptionSource.Destination;

        var runStopToSlide = runStopState.AddTransition(slideState);
        runStopToSlide.AddCondition(AnimatorConditionMode.If, 0f, "Sliding");
        runStopToSlide.hasExitTime = false;
        runStopToSlide.duration = 0.06f;
        runStopToSlide.interruptionSource = TransitionInterruptionSource.Destination;

        var runStopToAir = runStopState.AddTransition(airState);
        runStopToAir.AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");
        runStopToAir.hasExitTime = false;
        runStopToAir.duration = 0.06f;
        runStopToAir.interruptionSource = TransitionInterruptionSource.Destination;

        var runStopEnd = runStopState.AddTransition(freeState);
        runStopEnd.hasExitTime = true;
        runStopEnd.exitTime = 0.85f;
        runStopEnd.duration = 0.14f;
        runStopEnd.interruptionSource = TransitionInterruptionSource.Destination;

        var toTurn180 = freeState.AddTransition(turn180State);
        toTurn180.AddCondition(AnimatorConditionMode.If, 0f, "Turn180");
        toTurn180.hasExitTime = false;
        toTurn180.duration = 0.05f;

        var turnToCombat = turn180State.AddTransition(standState);
        turnToCombat.AddCondition(AnimatorConditionMode.IfNot, 0f, "FreeMove");
        turnToCombat.hasExitTime = false;
        turnToCombat.duration = 0.07f;
        turnToCombat.interruptionSource = TransitionInterruptionSource.Destination;

        var turnToCrouch = turn180State.AddTransition(crouchState);
        turnToCrouch.AddCondition(AnimatorConditionMode.Greater, 0.5f, "Crouched");
        turnToCrouch.hasExitTime = false;
        turnToCrouch.duration = 0.09f;
        turnToCrouch.interruptionSource = TransitionInterruptionSource.Destination;

        var turnToSlide = turn180State.AddTransition(slideState);
        turnToSlide.AddCondition(AnimatorConditionMode.If, 0f, "Sliding");
        turnToSlide.hasExitTime = false;
        turnToSlide.duration = 0.06f;
        turnToSlide.interruptionSource = TransitionInterruptionSource.Destination;

        var turnToAir = turn180State.AddTransition(airState);
        turnToAir.AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");
        turnToAir.hasExitTime = false;
        turnToAir.duration = 0.06f;
        turnToAir.interruptionSource = TransitionInterruptionSource.Destination;

        var turnEnd = turn180State.AddTransition(freeState);
        turnEnd.hasExitTime = true;
        turnEnd.exitTime = 0.78f;
        turnEnd.duration = 0.12f;
        turnEnd.interruptionSource = TransitionInterruptionSource.Destination;

        // Transitions: Stand/Free <-> Crouch (smooth ZZZ-style ease)
        foreach (var s in new[] { standState, freeState })
        {
            var toCrouch = s.AddTransition(crouchState);
            toCrouch.AddCondition(AnimatorConditionMode.Greater, 0.5f, "Crouched");
            toCrouch.hasExitTime = false;
            toCrouch.duration = 0.15f;
        }

        var crouchToFree = crouchState.AddTransition(freeState);
        crouchToFree.AddCondition(AnimatorConditionMode.Less, 0.5f, "Crouched");
        crouchToFree.AddCondition(AnimatorConditionMode.If, 0f, "FreeMove");
        crouchToFree.hasExitTime = false;
        crouchToFree.duration = 0.16f;

        var toStand = crouchState.AddTransition(standState);
        toStand.AddCondition(AnimatorConditionMode.Less, 0.5f, "Crouched");
        toStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "FreeMove");
        toStand.hasExitTime = false;
        toStand.duration = 0.16f;

        // Transitions: Stand/Free/Crouch -> Slide -> Crouch/Free/Stand
        foreach (var s in new[] { standState, freeState, crouchState })
        {
            var toSlide = s.AddTransition(slideState);
            toSlide.AddCondition(AnimatorConditionMode.If, 0f, "Sliding");
            toSlide.hasExitTime = false;
            toSlide.duration = 0.07f;
        }

        var slideToCrouch = slideState.AddTransition(crouchState);
        slideToCrouch.AddCondition(AnimatorConditionMode.IfNot, 0f, "Sliding");
        slideToCrouch.AddCondition(AnimatorConditionMode.Greater, 0.5f, "Crouched");
        slideToCrouch.hasExitTime = false;
        slideToCrouch.duration = 0.18f;
        slideToCrouch.interruptionSource = TransitionInterruptionSource.Destination;

        var slideToFree = slideState.AddTransition(freeState);
        slideToFree.AddCondition(AnimatorConditionMode.IfNot, 0f, "Sliding");
        slideToFree.AddCondition(AnimatorConditionMode.Less, 0.5f, "Crouched");
        slideToFree.AddCondition(AnimatorConditionMode.If, 0f, "FreeMove");
        slideToFree.hasExitTime = false;
        slideToFree.duration = 0.18f;
        slideToFree.interruptionSource = TransitionInterruptionSource.Destination;

        var slideToStand = slideState.AddTransition(standState);
        slideToStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "Sliding");
        slideToStand.AddCondition(AnimatorConditionMode.Less, 0.5f, "Crouched");
        slideToStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "FreeMove");
        slideToStand.hasExitTime = false;
        slideToStand.duration = 0.18f;
        slideToStand.interruptionSource = TransitionInterruptionSource.Destination;

        // Stand/Free/Crouch/Slide -> Airborne
        foreach (var s in new[] { standState, freeState, crouchState, slideState })
        {
            var toAir = s.AddTransition(airState);
            toAir.AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");
            toAir.hasExitTime = false;
            toAir.duration = 0.08f;
        }

        var toLand = airState.AddTransition(landState);
        toLand.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
        toLand.hasExitTime = false;
        toLand.duration = 0.06f;

        var landMoveToFree = landState.AddTransition(freeState);
        landMoveToFree.AddCondition(AnimatorConditionMode.If, 0f, "FreeMove");
        landMoveToFree.AddCondition(AnimatorConditionMode.Greater, 1.3f, "Speed");
        landMoveToFree.hasExitTime = true;
        landMoveToFree.exitTime = 0.22f;
        landMoveToFree.duration = 0.12f;
        landMoveToFree.interruptionSource = TransitionInterruptionSource.Destination;

        var landMoveToStand = landState.AddTransition(standState);
        landMoveToStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "FreeMove");
        landMoveToStand.AddCondition(AnimatorConditionMode.Greater, 1.3f, "Speed");
        landMoveToStand.hasExitTime = true;
        landMoveToStand.exitTime = 0.22f;
        landMoveToStand.duration = 0.12f;
        landMoveToStand.interruptionSource = TransitionInterruptionSource.Destination;

        var landToFree = landState.AddTransition(freeState);
        landToFree.AddCondition(AnimatorConditionMode.If, 0f, "FreeMove");
        landToFree.hasExitTime = true;
        landToFree.exitTime = 0.56f;
        landToFree.duration = 0.14f;
        landToFree.interruptionSource = TransitionInterruptionSource.Destination;

        var landToStand = landState.AddTransition(standState);
        landToStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "FreeMove");
        landToStand.hasExitTime = true;
        landToStand.exitTime = 0.56f;
        landToStand.duration = 0.14f;
        landToStand.interruptionSource = TransitionInterruptionSource.Destination;

        // AnyState -> Dodge
        var anyDodge = sm.AddAnyStateTransition(dodgeState);
        anyDodge.AddCondition(AnimatorConditionMode.If, 0f, "Dodge");
        anyDodge.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
        anyDodge.hasExitTime = false;
        anyDodge.duration = 0.06f;

        var dodgeToFree = dodgeState.AddTransition(freeState);
        dodgeToFree.AddCondition(AnimatorConditionMode.If, 0f, "FreeMove");
        dodgeToFree.hasExitTime = true;
        dodgeToFree.exitTime = 0.80f;
        dodgeToFree.duration = 0.16f;
        dodgeToFree.interruptionSource = TransitionInterruptionSource.Destination;

        var dodgeToStand = dodgeState.AddTransition(standState);
        dodgeToStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "FreeMove");
        dodgeToStand.hasExitTime = true;
        dodgeToStand.exitTime = 0.80f;
        dodgeToStand.duration = 0.16f;
        dodgeToStand.interruptionSource = TransitionInterruptionSource.Destination;

        // AnyState -> Death & Death -> Stand (on Reset)
        var anyDeath = sm.AddAnyStateTransition(deathState);
        anyDeath.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
        anyDeath.hasExitTime = false;
        anyDeath.duration = 0.14f;
        anyDeath.canTransitionToSelf = false;

        var deathToStand = deathState.AddTransition(standState);
        deathToStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
        deathToStand.hasExitTime = false;
        deathToStand.duration = 0.05f;

        // Layer 1: Tactical Upper Body Stabilization
        controller.AddLayer(new AnimatorControllerLayer
        {
            name = "TacticalUpperBody",
            defaultWeight = 0.86f,
            blendingMode = AnimatorLayerBlendingMode.Override,
            avatarMask = upperMask,
            iKPass = false,
            stateMachine = new AnimatorStateMachine { name = "TacticalUpperBody", hideFlags = HideFlags.HideInHierarchy }
        });
        var upperSm = controller.layers[1].stateMachine;
        AssetDatabase.AddObjectToAsset(upperSm, controller);

        var upperReadyState = upperSm.AddState("UpperBodyReady");
        var upperBlend = new BlendTree
        {
            name = "Upper Body Ready",
            blendType = BlendTreeType.Simple1D,
            blendParameter = "Sprinting",
            useAutomaticThresholds = false
        };
        AssetDatabase.AddObjectToAsset(upperBlend, controller);
        upperBlend.AddChild(upperCombat, 0f);
        upperBlend.AddChild(upperSprint, 1f);
        upperReadyState.motion = upperBlend;

        var upperSlideState = upperSm.AddState("UpperBodySlide");
        upperSlideState.motion = upperSlide;

        var upperCrouchState = upperSm.AddState("UpperBodyCrouch");
        upperCrouchState.motion = upperCrouch;

        var upperAirborneState = upperSm.AddState("UpperBodyAirborne");
        upperAirborneState.motion = upperAirborne;

        upperSm.defaultState = upperReadyState;

        var uToSlide = upperReadyState.AddTransition(upperSlideState);
        uToSlide.AddCondition(AnimatorConditionMode.If, 0f, "Sliding");
        uToSlide.hasExitTime = false;
        uToSlide.duration = 0.08f;

        var uFromSlide = upperSlideState.AddTransition(upperReadyState);
        uFromSlide.AddCondition(AnimatorConditionMode.IfNot, 0f, "Sliding");
        uFromSlide.hasExitTime = false;
        uFromSlide.duration = 0.12f;

        var uToCrouch = upperReadyState.AddTransition(upperCrouchState);
        uToCrouch.AddCondition(AnimatorConditionMode.Greater, 0.5f, "Crouched");
        uToCrouch.AddCondition(AnimatorConditionMode.IfNot, 0f, "Sliding");
        uToCrouch.hasExitTime = false;
        uToCrouch.duration = 0.11f;

        var uFromCrouch = upperCrouchState.AddTransition(upperReadyState);
        uFromCrouch.AddCondition(AnimatorConditionMode.Less, 0.45f, "Crouched");
        uFromCrouch.hasExitTime = false;
        uFromCrouch.duration = 0.12f;

        var uCrouchToSlide = upperCrouchState.AddTransition(upperSlideState);
        uCrouchToSlide.AddCondition(AnimatorConditionMode.If, 0f, "Sliding");
        uCrouchToSlide.hasExitTime = false;
        uCrouchToSlide.duration = 0.08f;

        var uToAir = upperReadyState.AddTransition(upperAirborneState);
        uToAir.AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");
        uToAir.hasExitTime = false;
        uToAir.duration = 0.09f;

        var uCrouchToAir = upperCrouchState.AddTransition(upperAirborneState);
        uCrouchToAir.AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");
        uCrouchToAir.hasExitTime = false;
        uCrouchToAir.duration = 0.08f;

        var uFromAir = upperAirborneState.AddTransition(upperReadyState);
        uFromAir.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
        uFromAir.hasExitTime = false;
        uFromAir.duration = 0.10f;

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    static AnimationClip BuildSlide(string name)
    {
        var b = new ClipBuilder(name, 0.60f, true);
        for (int i = 0; i <= 4; i++)
        {
            float t = i / 4f;
            float breath = Mathf.Sin(t * Mathf.PI * 2f) * 0.004f;
            // Clean neutral slide reference clip; world-space leg extension & recline driven smoothly in LateUpdate
            b.RootPose(t, new Vector3(0f, 0.52f + breath, 0f), new Vector3(0f, 18f, 0f));

            b.Muscle("Spine Front-Back", t, 0f);
            b.Muscle("Chest Front-Back", t, 0f);
            b.Muscle("UpperChest Front-Back", t, 0f);
            b.Muscle("Spine Twist Left-Right", t, -0.12f);
            b.Muscle("Chest Twist Left-Right", t, -0.12f);
            b.Muscle("Head Turn Left-Right", t, 0.14f);

            b.Muscle("Left Upper Leg Front-Back", t, 0f);
            b.Muscle("Left Upper Leg In-Out", t, 0.08f);
            b.Muscle("Left Lower Leg Stretch", t, 0.92f);
            b.Muscle("Left Foot Up-Down", t, 0f);

            b.Muscle("Right Upper Leg Front-Back", t, 0f);
            b.Muscle("Right Upper Leg In-Out", t, 0.08f);
            b.Muscle("Right Lower Leg Stretch", t, 0.92f);
            b.Muscle("Right Foot Up-Down", t, 0f);
        }
        return b.Save(AnimDir + name + ".anim");
    }

    static AnimationClip BuildUpperBodyClip(string name, float duration, float spineFwd, float chestFwd, float upperChestFwd, float headNod = 0.02f, float shoulderLift = 0f)
    {
        var b = new ClipBuilder(name, duration, true);
        for (int k = 0; k <= 4; k++)
        {
            float t = k / 4f;
            float breath = Mathf.Sin(t * Mathf.PI * 2f);
            // Negative Spine/Chest Front-Back flexes torso forward; positive Neck/Head lifts gaze back on target
            b.Muscle("Spine Front-Back", t, spineFwd + 0.018f * breath);
            b.Muscle("Spine Left-Right", t, -0.02f);
            b.Muscle("Spine Twist Left-Right", t, -0.06f);
            b.Muscle("Chest Front-Back", t, chestFwd + 0.015f * breath);
            b.Muscle("Chest Twist Left-Right", t, -0.08f);
            b.Muscle("UpperChest Front-Back", t, upperChestFwd + 0.010f * breath);
            b.Muscle("Neck Nod Down-Up", t, headNod);
            b.Muscle("Head Nod Down-Up", t, headNod * 0.85f);
            b.Muscle("Head Turn Left-Right", t, 0.12f);

            b.Muscle("Left Shoulder Down-Up", t, shoulderLift);
            b.Muscle("Right Shoulder Down-Up", t, shoulderLift);
            b.Muscle("Left Arm Down-Up", t, -0.45f);
            b.Muscle("Left Arm Front-Back", t, 0.36f);
            b.Muscle("Left Forearm Stretch", t, 0.30f);
            b.Muscle("Right Arm Down-Up", t, -0.46f);
            b.Muscle("Right Arm Front-Back", t, 0.28f);
            b.Muscle("Right Forearm Stretch", t, 0.25f);
        }
        return b.Save(AnimDir + name + ".anim");
    }

    static AnimationClip BuildIdle(string name, bool aiming)
    {
        var b = new ClipBuilder(name, 2.4f, true);
        float yaw = aiming ? 16f : 18f;
        float lean = aiming ? 4.5f : 2.5f;
        for (int k = 0; k <= 4; k++)
        {
            float t = k / 4f;
            float breath = Mathf.Sin(t * Mathf.PI * 2f);
            float sway = Mathf.Cos(t * Mathf.PI * 2f);
            b.RootPose(t, new Vector3(0.005f * sway, 0.925f + 0.004f * breath, 0f),
                new Vector3(lean, yaw + 0.8f * sway, 0f));

            // Negative Spine/Chest Front-Back = forward athletic ready lean
            b.Muscle("Spine Front-Back", t, (aiming ? -0.12f : -0.08f) + 0.018f * breath);
            b.Muscle("Spine Left-Right", t, -0.02f + 0.012f * sway);
            b.Muscle("Spine Twist Left-Right", t, -0.08f);
            b.Muscle("Chest Front-Back", t, -0.08f + 0.015f * breath);
            b.Muscle("Chest Twist Left-Right", t, -0.10f);
            b.Muscle("UpperChest Front-Back", t, -0.04f + 0.012f * breath);
            b.Muscle("Neck Nod Down-Up", t, 0.04f);
            b.Muscle("Head Nod Down-Up", t, 0.04f);
            b.Muscle("Head Turn Left-Right", t, 0.14f);

            // Grounded shoulder-width combat stance: POSITIVE In-Out abducts legs outward!
            b.Muscle("Left Upper Leg Front-Back", t, 0.18f);
            b.Muscle("Left Upper Leg In-Out", t, 0.14f);
            b.Muscle("Left Upper Leg Twist In-Out", t, 0.06f);
            b.Muscle("Left Lower Leg Stretch", t, 0.80f);
            b.Muscle("Left Foot Up-Down", t, -0.06f);

            b.Muscle("Right Upper Leg Front-Back", t, -0.14f);
            b.Muscle("Right Upper Leg In-Out", t, 0.15f);
            b.Muscle("Right Upper Leg Twist In-Out", t, -0.08f);
            b.Muscle("Right Lower Leg Stretch", t, 0.83f);
            b.Muscle("Right Foot Up-Down", t, -0.04f);

            b.Muscle("Left Arm Down-Up", t, -0.45f);
            b.Muscle("Left Arm Front-Back", t, 0.35f);
            b.Muscle("Left Forearm Stretch", t, 0.30f);
            b.Muscle("Right Arm Down-Up", t, -0.48f);
            b.Muscle("Right Arm Front-Back", t, 0.28f);
            b.Muscle("Right Forearm Stretch", t, 0.25f);
        }
        return b.Save(AnimDir + name + ".anim");
    }

    static AnimationClip BuildCrouchIdle(string name)
    {
        // Clean neutral upright base so HarborFighter.LateUpdate executes exact world-space one-knee kneel kinematics
        var b = new ClipBuilder(name, 2.0f, true);
        for (int i = 0; i <= 4; i++)
        {
            float t = i / 4f;
            float breath = Mathf.Sin(t * Mathf.PI * 2f);
            b.RootPose(t, new Vector3(0f, 0.85f + 0.003f * breath, 0f), new Vector3(0f, 12f, 0f));

            b.Muscle("Spine Front-Back", t, 0.04f + 0.010f * breath);
            b.Muscle("Chest Front-Back", t, 0.03f + 0.008f * breath);
            b.Muscle("UpperChest Front-Back", t, 0.02f);
            b.Muscle("Spine Twist Left-Right", t, -0.06f);
            b.Muscle("Chest Twist Left-Right", t, -0.06f);
            b.Muscle("Neck Nod Down-Up", t, -0.03f);
            b.Muscle("Head Nod Down-Up", t, -0.03f);
            b.Muscle("Head Turn Left-Right", t, 0.08f);

            b.Muscle("Left Upper Leg Front-Back", t, 0f);
            b.Muscle("Left Upper Leg In-Out", t, 0.06f);
            b.Muscle("Left Lower Leg Stretch", t, 1.0f);
            b.Muscle("Left Foot Up-Down", t, 0f);

            b.Muscle("Right Upper Leg Front-Back", t, 0f);
            b.Muscle("Right Upper Leg In-Out", t, 0.06f);
            b.Muscle("Right Lower Leg Stretch", t, 1.0f);
            b.Muscle("Right Foot Up-Down", t, 0f);
        }
        return b.Save(AnimDir + name + ".anim");
    }

    static AnimationClip BuildRunStop(string name)
    {
        var b = new ClipBuilder(name, 0.34f, false);
        void Key(float t, Vector3 rootT, Vector3 eul, float spineFB, float chestFB, float spineTwist,
            float lUp, float lLow, float lFoot, float rUp, float rLow, float rFoot)
        {
            b.RootPose(t, rootT, eul);
            b.Muscle("Spine Front-Back", t, spineFB);
            b.Muscle("Chest Front-Back", t, chestFB);
            b.Muscle("UpperChest Front-Back", t, chestFB * 0.5f);
            b.Muscle("Spine Twist Left-Right", t, spineTwist);
            b.Muscle("Chest Twist Left-Right", t, spineTwist);
            b.Muscle("Neck Nod Down-Up", t, 0.06f);
            b.Muscle("Head Nod Down-Up", t, 0.05f);
            b.Muscle("Left Upper Leg Front-Back", t, lUp);
            b.Muscle("Left Upper Leg In-Out", t, -0.08f);
            b.Muscle("Left Lower Leg Stretch", t, lLow);
            b.Muscle("Left Foot Up-Down", t, lFoot);
            b.Muscle("Right Upper Leg Front-Back", t, rUp);
            b.Muscle("Right Upper Leg In-Out", t, -0.08f);
            b.Muscle("Right Lower Leg Stretch", t, rLow);
            b.Muscle("Right Foot Up-Down", t, rFoot);
        }

        Key(0.00f, new Vector3(0f, 0.840f, 0f), new Vector3(6f, 6f, 0f), -0.16f, -0.10f, -0.05f, -0.22f, 0.48f, -0.12f, 0.52f, 0.52f, 0.22f);
        Key(0.35f, new Vector3(0f, 0.760f, 0f), new Vector3(2f, 14f, -3f), -0.06f, -0.04f, -0.10f, -0.30f, 0.36f, -0.18f, 0.56f, 0.34f, 0.24f);
        Key(0.72f, new Vector3(0f, 0.900f, 0f), new Vector3(3f, 10f, 0f), -0.10f, -0.06f, -0.06f, 0.08f, 0.72f, 0.02f, 0.14f, 0.74f, 0.04f);
        Key(1.00f, new Vector3(0f, 0.935f, 0f), new Vector3(2f, 8f, 0f), -0.08f, -0.06f, -0.05f, 0.06f, 0.82f, 0.00f, -0.04f, 0.84f, 0.00f);
        return b.Save(AnimDir + name + ".anim");
    }

    static AnimationClip BuildTurn180(string name)
    {
        var b = new ClipBuilder(name, 0.26f, false);
        void Key(float t, Vector3 rootT, Vector3 eul, float spineFB, float chestFB,
            float lUp, float lLow, float lFoot, float rUp, float rLow, float rFoot)
        {
            b.RootPose(t, rootT, eul);
            b.Muscle("Spine Front-Back", t, spineFB);
            b.Muscle("Chest Front-Back", t, chestFB);
            b.Muscle("UpperChest Front-Back", t, chestFB * 0.5f);
            b.Muscle("Neck Nod Down-Up", t, 0.08f);
            b.Muscle("Head Nod Down-Up", t, 0.06f);
            b.Muscle("Left Upper Leg Front-Back", t, lUp);
            b.Muscle("Left Upper Leg In-Out", t, -0.09f);
            b.Muscle("Left Lower Leg Stretch", t, lLow);
            b.Muscle("Left Foot Up-Down", t, lFoot);
            b.Muscle("Right Upper Leg Front-Back", t, rUp);
            b.Muscle("Right Upper Leg In-Out", t, -0.09f);
            b.Muscle("Right Lower Leg Stretch", t, rLow);
            b.Muscle("Right Foot Up-Down", t, rFoot);
        }

        Key(0.00f, new Vector3(0f, 0.820f, 0f), new Vector3(6f, 8f, 0f), -0.18f, -0.11f, -0.14f, 0.42f, -0.08f, 0.48f, 0.36f, 0.18f);
        Key(0.45f, new Vector3(0f, 0.780f, 0f), new Vector3(9f, 12f, -4f), -0.22f, -0.14f, 0.34f, 0.30f, 0.14f, 0.28f, 0.34f, 0.10f);
        Key(1.00f, new Vector3(0f, 0.890f, 0f), new Vector3(8f, 0f, 0f), -0.20f, -0.12f, 0.62f, 0.38f, 0.10f, -0.32f, 0.64f, -0.24f);
        return b.Save(AnimDir + name + ".anim");
    }

    static AnimationClip BuildZzzJump(string name, int phaseMode)
    {
        var b = new ClipBuilder(name, 0.60f, phaseMode == 0);
        for (int i = 0; i <= 4; i++)
        {
            float t = i / 4f;
            float wave = Mathf.Sin(t * Mathf.PI * 2f) * 0.010f;
            float ry = phaseMode > 0 ? 0.94f : (phaseMode == 0 ? 0.93f : 0.92f);
            float pitch = phaseMode > 0 ? 5f : (phaseMode == 0 ? 4f : 5f);
            float yaw = phaseMode > 0 ? 12f : (phaseMode == 0 ? 10f : 8f);
            float roll = phaseMode > 0 ? -3f : 0f;
            b.RootPose(t, new Vector3(0f, ry + wave, 0f), new Vector3(pitch, yaw, roll));

            b.Muscle("Spine Front-Back", t, -0.16f);
            b.Muscle("Chest Front-Back", t, -0.10f);
            b.Muscle("UpperChest Front-Back", t, -0.05f);
            b.Muscle("Spine Twist Left-Right", t, -0.06f);
            b.Muscle("Chest Twist Left-Right", t, -0.08f);
            b.Muscle("Head Turn Left-Right", t, 0.10f);

            if (phaseMode > 0)
            {
                // ZZZ asymmetric scissor leap: high forward right knee drive (+0.76), trailing left push-off (-0.34)
                b.Muscle("Right Upper Leg Front-Back", t, 0.76f);
                b.Muscle("Right Upper Leg In-Out", t, -0.08f);
                b.Muscle("Right Lower Leg Stretch", t, 0.06f);
                b.Muscle("Right Foot Up-Down", t, -0.18f);

                b.Muscle("Left Upper Leg Front-Back", t, -0.34f);
                b.Muscle("Left Upper Leg In-Out", t, -0.08f);
                b.Muscle("Left Lower Leg Stretch", t, 0.62f);
                b.Muscle("Left Foot Up-Down", t, -0.38f);
            }
            else if (phaseMode == 0)
            {
                b.Muscle("Right Upper Leg Front-Back", t, 0.54f - wave);
                b.Muscle("Right Upper Leg In-Out", t, -0.08f);
                b.Muscle("Right Lower Leg Stretch", t, 0.16f);
                b.Muscle("Right Foot Up-Down", t, -0.08f);

                b.Muscle("Left Upper Leg Front-Back", t, 0.08f + wave);
                b.Muscle("Left Upper Leg In-Out", t, -0.08f);
                b.Muscle("Left Lower Leg Stretch", t, 0.22f);
                b.Muscle("Left Foot Up-Down", t, -0.16f);
            }
            else
            {
                b.Muscle("Right Upper Leg Front-Back", t, 0.34f);
                b.Muscle("Right Upper Leg In-Out", t, -0.08f);
                b.Muscle("Right Lower Leg Stretch", t, 0.58f);
                b.Muscle("Right Foot Up-Down", t, 0.10f);

                b.Muscle("Left Upper Leg Front-Back", t, 0.12f);
                b.Muscle("Left Upper Leg In-Out", t, -0.08f);
                b.Muscle("Left Lower Leg Stretch", t, 0.64f);
                b.Muscle("Left Foot Up-Down", t, 0.06f);
            }
        }
        return b.Save(AnimDir + name + ".anim");
    }

    static AnimationClip BuildCrouchedMocapClip(string name, AnimationClip source, float yawDeg)
    {
        var clip = new AnimationClip { name = name, frameRate = source.frameRate > 0f ? source.frameRate : 60f };
        var bindings = AnimationUtility.GetCurveBindings(source);
        AnimationCurve qx = null, qy = null, qz = null, qw = null;
        AnimationCurve tx = null, ty = null, tz = null;

        float MapCrouchMuscle(string prop, float v)
        {
            switch (prop)
            {
                case "Left Upper Leg Front-Back":
                case "Right Upper Leg Front-Back":
                    return Mathf.Clamp(v * 0.80f + 0.42f, 0.05f, 1.25f);
                case "Left Upper Leg In-Out":
                case "Right Upper Leg In-Out":
                    return Mathf.Clamp(v + 0.18f, 0.10f, 0.45f);
                case "Left Lower Leg Stretch":
                case "Right Lower Leg Stretch":
                    return Mathf.Clamp(v * 0.55f + 0.18f, -0.15f, 0.65f);
                case "Left Foot Up-Down":
                case "Right Foot Up-Down":
                    return Mathf.Clamp(v + 0.16f, -0.35f, 0.60f);
                case "Spine Front-Back":
                    return Mathf.Clamp(v + 0.14f, -1f, 1f);
                case "Chest Front-Back":
                    return Mathf.Clamp(v + 0.10f, -1f, 1f);
                default:
                    return v;
            }
        }

        foreach (var bnd in bindings)
        {
            var curve = AnimationUtility.GetEditorCurve(source, bnd);
            if (curve == null) continue;
            if (bnd.path == string.Empty && bnd.type == typeof(Animator))
            {
                switch (bnd.propertyName)
                {
                    case "RootQ.x": qx = curve; continue;
                    case "RootQ.y": qy = curve; continue;
                    case "RootQ.z": qz = curve; continue;
                    case "RootQ.w": qw = curve; continue;
                    case "RootT.x": tx = curve; continue;
                    case "RootT.y": ty = curve; continue;
                    case "RootT.z": tz = curve; continue;
                }
                if (bnd.propertyName.EndsWith("Leg Front-Back", StringComparison.Ordinal) ||
                    bnd.propertyName.EndsWith("Leg In-Out", StringComparison.Ordinal) ||
                    bnd.propertyName.EndsWith("Lower Leg Stretch", StringComparison.Ordinal) ||
                    bnd.propertyName.EndsWith("Foot Up-Down", StringComparison.Ordinal) ||
                    bnd.propertyName == "Spine Front-Back" ||
                    bnd.propertyName == "Chest Front-Back")
                {
                    var shifted = new AnimationCurve();
                    for (int k = 0; k < curve.length; k++)
                    {
                        var key = curve.keys[k];
                        key.value = MapCrouchMuscle(bnd.propertyName, key.value);
                        shifted.AddKey(key);
                    }
                    clip.SetCurve(bnd.path, bnd.type, bnd.propertyName, shifted);
                    continue;
                }
            }
            clip.SetCurve(bnd.path, bnd.type, bnd.propertyName, curve);
        }

        if (qx == null || qy == null || qz == null || qw == null)
            throw new InvalidOperationException("Source mocap clip lacks RootQ curves: " + source.name);

        Quaternion yawRot = Quaternion.Euler(0f, yawDeg, 0f);
        float len = source.length > 0.01f ? source.length : 1f;
        int samples = Mathf.Clamp(Mathf.RoundToInt(len * clip.frameRate), 24, 90);
        var rqx = new AnimationCurve();
        var rqy = new AnimationCurve();
        var rqz = new AnimationCurve();
        var rqw = new AnimationCurve();
        var rtx = tx != null ? new AnimationCurve() : null;
        var rty = ty != null ? new AnimationCurve() : null;
        var rtz = tz != null ? new AnimationCurve() : null;
        Quaternion prevQ = Quaternion.identity;

        for (int i = 0; i <= samples; i++)
        {
            float t = (i / (float)samples) * len;
            Quaternion q = new Quaternion(qx.Evaluate(t), qy.Evaluate(t), qz.Evaluate(t), qw.Evaluate(t)).normalized;
            q = yawRot * q;
            if (i > 0 && Quaternion.Dot(q, prevQ) < 0f)
                q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            prevQ = q;
            rqx.AddKey(t, q.x);
            rqy.AddKey(t, q.y);
            rqz.AddKey(t, q.z);
            rqw.AddKey(t, q.w);

            if (rtx != null && rtz != null)
            {
                Vector3 v = yawRot * new Vector3(tx.Evaluate(t), 0f, tz.Evaluate(t));
                rtx.AddKey(t, v.x);
                rtz.AddKey(t, v.z);
            }
            if (rty != null)
                rty.AddKey(t, ty.Evaluate(t) - 0.17f);
        }

        void SmoothSet(string prop, AnimationCurve c)
        {
            for (int k = 0; k < c.length; k++)
            {
                AnimationUtility.SetKeyLeftTangentMode(c, k, AnimationUtility.TangentMode.ClampedAuto);
                AnimationUtility.SetKeyRightTangentMode(c, k, AnimationUtility.TangentMode.ClampedAuto);
            }
            clip.SetCurve(string.Empty, typeof(Animator), prop, c);
        }
        SmoothSet("RootQ.x", rqx);
        SmoothSet("RootQ.y", rqy);
        SmoothSet("RootQ.z", rqz);
        SmoothSet("RootQ.w", rqw);
        if (rtx != null) SmoothSet("RootT.x", rtx);
        if (rty != null) SmoothSet("RootT.y", rty);
        if (rtz != null) SmoothSet("RootT.z", rtz);

        var srcSettings = AnimationUtility.GetAnimationClipSettings(source);
        var dstSettings = AnimationUtility.GetAnimationClipSettings(clip);
        dstSettings.loopTime = true;
        dstSettings.loopBlend = true;
        dstSettings.keepOriginalOrientation = srcSettings.keepOriginalOrientation;
        dstSettings.keepOriginalPositionY = true;
        dstSettings.keepOriginalPositionXZ = true;
        dstSettings.heightFromFeet = srcSettings.heightFromFeet;
        dstSettings.level = srcSettings.level;
        AnimationUtility.SetAnimationClipSettings(clip, dstSettings);

        return SaveOrUpdateClip(clip, AnimDir + name + ".anim");
    }

    static AnimationClip BuildJumpLandFromMocap(AnimationClip source)
    {
        float len = Mathf.Max(0.2f, source.length);
        var bindings = AnimationUtility.GetCurveBindings(source);
        AnimationCurve rootY = null;
        foreach (var bnd in bindings)
        {
            if (bnd.path == string.Empty && bnd.type == typeof(Animator) && bnd.propertyName == "RootT.y")
            {
                rootY = AnimationUtility.GetEditorCurve(source, bnd);
                break;
            }
        }

        float baseY = rootY != null ? rootY.Evaluate(0f) : 0.92f;
        float maxY = baseY;
        float tApex = len * 0.48f;
        if (rootY != null)
        {
            const int probeSteps = 120;
            for (int i = 0; i <= probeSteps; i++)
            {
                float t = (i / (float)probeSteps) * len;
                float y = rootY.Evaluate(t);
                if (y > maxY) { maxY = y; tApex = t; }
            }
            baseY = Mathf.Min(rootY.Evaluate(0f), rootY.Evaluate(len));
        }

        float tLift = len * 0.22f;
        float tTouch = len * 0.72f;
        if (rootY != null && maxY - baseY >= 0.15f)
        {
            const int probeSteps = 120;
            bool foundLift = false, foundTouch = false;
            for (int i = 0; i <= probeSteps; i++)
            {
                float t = (i / (float)probeSteps) * len;
                float y = rootY.Evaluate(t);
                if (!foundLift && y > baseY + 0.08f) { tLift = t; foundLift = true; }
                if (t > tApex && !foundTouch && y < baseY + 0.08f) { tTouch = t; foundTouch = true; }
            }
        }
        tLift = Mathf.Clamp(tLift, 0.02f, tApex - 0.05f);
        tTouch = Mathf.Clamp(tTouch, tApex + 0.05f, len - 0.08f);
        Debug.Log($"[TacticalAnimationBuilder] JUMP00B len={len:F3}s baseY={baseY:F3} maxY={maxY:F3} tLift={tLift:F3}s tApex={tApex:F3}s tTouch={tTouch:F3}s");

        AnimationClip Slice(string clipName, float start, float end, bool loop, float? fixedRootY)
        {
            float sliceLen = Mathf.Max(0.08f, end - start);
            float fps = source.frameRate > 0f ? source.frameRate : 60f;
            var clip = new AnimationClip { name = clipName, frameRate = fps };
            int steps = Mathf.Clamp(Mathf.RoundToInt(sliceLen * fps), 8, 60);

            foreach (var bnd in bindings)
            {
                var srcCurve = AnimationUtility.GetEditorCurve(source, bnd);
                if (srcCurve == null) continue;
                if (bnd.path == string.Empty && bnd.type == typeof(Animator) && (bnd.propertyName == "RootT.x" || bnd.propertyName == "RootT.z"))
                    continue;

                var dstCurve = new AnimationCurve();
                for (int i = 0; i <= steps; i++)
                {
                    float u = i / (float)steps;
                    float srcT = Mathf.Lerp(start, end, u);
                    float dstT = u * sliceLen;
                    float val = srcCurve.Evaluate(srcT);
                    if (bnd.path == string.Empty && bnd.type == typeof(Animator) && bnd.propertyName == "RootT.y")
                        val = fixedRootY.HasValue ? fixedRootY.Value : (0.91f + (val - baseY));
                    dstCurve.AddKey(dstT, val);
                }
                if (loop && dstCurve.length >= 2)
                {
                    var last = dstCurve.keys[dstCurve.length - 1];
                    last.value = dstCurve.keys[0].value;
                    dstCurve.MoveKey(dstCurve.length - 1, last);
                }
                for (int k = 0; k < dstCurve.length; k++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(dstCurve, k, AnimationUtility.TangentMode.ClampedAuto);
                    AnimationUtility.SetKeyRightTangentMode(dstCurve, k, AnimationUtility.TangentMode.ClampedAuto);
                }
                clip.SetCurve(bnd.path, bnd.type, bnd.propertyName, dstCurve);
            }

            var zeroX = AnimationCurve.Constant(0f, sliceLen, 0f);
            var zeroZ = AnimationCurve.Constant(0f, sliceLen, 0f);
            clip.SetCurve(string.Empty, typeof(Animator), "RootT.x", zeroX);
            clip.SetCurve(string.Empty, typeof(Animator), "RootT.z", zeroZ);

            var srcSettings = AnimationUtility.GetAnimationClipSettings(source);
            var dstSettings = AnimationUtility.GetAnimationClipSettings(clip);
            dstSettings.loopTime = loop;
            dstSettings.loopBlend = loop;
            dstSettings.keepOriginalOrientation = srcSettings.keepOriginalOrientation;
            dstSettings.keepOriginalPositionY = true;
            dstSettings.keepOriginalPositionXZ = true;
            dstSettings.heightFromFeet = srcSettings.heightFromFeet;
            dstSettings.level = srcSettings.level;
            AnimationUtility.SetAnimationClipSettings(clip, dstSettings);

            return SaveOrUpdateClip(clip, AnimDir + clipName + ".anim");
        }

        return Slice("Tactical_Jump_Land", tTouch, Mathf.Min(len, tTouch + 0.34f), false, null);
    }

    static AnimationClip SaveOrUpdateClip(AnimationClip clip, string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (existing != null)
        {
            EditorUtility.CopySerialized(clip, existing);
            UnityEngine.Object.DestroyImmediate(clip);
            EditorUtility.SetDirty(existing);
            return existing;
        }
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    static AnimationClip BuildAngledMocapClip(string name, AnimationClip source, float yawDeg)
    {
        var clip = new AnimationClip { name = name, frameRate = source.frameRate > 0f ? source.frameRate : 60f };
        var bindings = AnimationUtility.GetCurveBindings(source);
        AnimationCurve qx = null, qy = null, qz = null, qw = null;
        AnimationCurve tx = null, tz = null;

        foreach (var bnd in bindings)
        {
            var curve = AnimationUtility.GetEditorCurve(source, bnd);
            if (curve == null) continue;
            if (bnd.path == string.Empty && bnd.type == typeof(Animator))
            {
                switch (bnd.propertyName)
                {
                    case "RootQ.x": qx = curve; continue;
                    case "RootQ.y": qy = curve; continue;
                    case "RootQ.z": qz = curve; continue;
                    case "RootQ.w": qw = curve; continue;
                    case "RootT.x": tx = curve; continue;
                    case "RootT.z": tz = curve; continue;
                }
            }
            clip.SetCurve(bnd.path, bnd.type, bnd.propertyName, curve);
        }

        if (qx == null || qy == null || qz == null || qw == null)
            throw new InvalidOperationException("Source mocap clip lacks RootQ curves: " + source.name);

        Quaternion yawRot = Quaternion.Euler(0f, yawDeg, 0f);
        float len = source.length > 0.01f ? source.length : 1f;
        int samples = Mathf.Clamp(Mathf.RoundToInt(len * clip.frameRate), 24, 90);
        var rqx = new AnimationCurve();
        var rqy = new AnimationCurve();
        var rqz = new AnimationCurve();
        var rqw = new AnimationCurve();
        var rtx = tx != null ? new AnimationCurve() : null;
        var rtz = tz != null ? new AnimationCurve() : null;
        Quaternion prevQ = Quaternion.identity;

        for (int i = 0; i <= samples; i++)
        {
            float t = (i / (float)samples) * len;
            Quaternion q = new Quaternion(qx.Evaluate(t), qy.Evaluate(t), qz.Evaluate(t), qw.Evaluate(t)).normalized;
            q = yawRot * q;
            if (i > 0 && Quaternion.Dot(q, prevQ) < 0f)
                q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            prevQ = q;
            rqx.AddKey(t, q.x);
            rqy.AddKey(t, q.y);
            rqz.AddKey(t, q.z);
            rqw.AddKey(t, q.w);

            if (rtx != null && rtz != null)
            {
                Vector3 v = yawRot * new Vector3(tx.Evaluate(t), 0f, tz.Evaluate(t));
                rtx.AddKey(t, v.x);
                rtz.AddKey(t, v.z);
            }
        }

        void SmoothSet(string prop, AnimationCurve c)
        {
            for (int k = 0; k < c.length; k++)
            {
                AnimationUtility.SetKeyLeftTangentMode(c, k, AnimationUtility.TangentMode.ClampedAuto);
                AnimationUtility.SetKeyRightTangentMode(c, k, AnimationUtility.TangentMode.ClampedAuto);
            }
            clip.SetCurve(string.Empty, typeof(Animator), prop, c);
        }
        SmoothSet("RootQ.x", rqx);
        SmoothSet("RootQ.y", rqy);
        SmoothSet("RootQ.z", rqz);
        SmoothSet("RootQ.w", rqw);
        if (rtx != null) SmoothSet("RootT.x", rtx);
        if (rtz != null) SmoothSet("RootT.z", rtz);

        var srcSettings = AnimationUtility.GetAnimationClipSettings(source);
        var dstSettings = AnimationUtility.GetAnimationClipSettings(clip);
        dstSettings.loopTime = true;
        dstSettings.loopBlend = true;
        dstSettings.keepOriginalOrientation = srcSettings.keepOriginalOrientation;
        dstSettings.keepOriginalPositionY = true;
        dstSettings.keepOriginalPositionXZ = true;
        dstSettings.heightFromFeet = srcSettings.heightFromFeet;
        dstSettings.level = srcSettings.level;
        AnimationUtility.SetAnimationClipSettings(clip, dstSettings);

        string path = AnimDir + name + ".anim";
        var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (existing != null)
        {
            EditorUtility.CopySerialized(clip, existing);
            UnityEngine.Object.DestroyImmediate(clip);
            EditorUtility.SetDirty(existing);
            return existing;
        }
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    static AnimationClip BuildDeath(string name)
    {
        // 1.45s 2-phase death: Phase 1 (0..0.55s) drop onto both knees -> Phase 2 (0.55..1.45s) topple onto asphalt
        var b = new ClipBuilder(name, 1.45f, false);

        void Key(float t, Vector3 rootT, Vector3 rootEul, float spineFB, float chestFB, float headNod, float headTurn,
                 float armDown, float armFB, float forearm, float lUp, float lLow, float lFoot, float rUp, float rLow, float rFoot)
        {
            b.RootPose(t, rootT, rootEul);
            b.Muscle("Spine Front-Back", t, spineFB);
            b.Muscle("Chest Front-Back", t, chestFB);
            b.Muscle("UpperChest Front-Back", t, chestFB * 0.5f);
            b.Muscle("Neck Nod Down-Up", t, headNod * 0.5f);
            b.Muscle("Head Nod Down-Up", t, headNod);
            b.Muscle("Head Turn Left-Right", t, headTurn);

            b.Muscle("Left Arm Down-Up", t, armDown);
            b.Muscle("Left Arm Front-Back", t, armFB);
            b.Muscle("Left Forearm Stretch", t, forearm);
            b.Muscle("Right Arm Down-Up", t, armDown);
            b.Muscle("Right Arm Front-Back", t, armFB * 0.8f);
            b.Muscle("Right Forearm Stretch", t, forearm);

            b.Muscle("Left Upper Leg Front-Back", t, lUp);
            b.Muscle("Left Upper Leg In-Out", t, 0.16f);
            b.Muscle("Left Lower Leg Stretch", t, lLow);
            b.Muscle("Left Foot Up-Down", t, lFoot);

            b.Muscle("Right Upper Leg Front-Back", t, rUp);
            b.Muscle("Right Upper Leg In-Out", t, 0.18f);
            b.Muscle("Right Lower Leg Stretch", t, rLow);
            b.Muscle("Right Foot Up-Down", t, rFoot);
        }

        Key(0.00f, new Vector3(0f, 0.90f, 0f), new Vector3(8f, 10f, 0f), -0.18f, -0.12f, -0.15f, 0.05f, -0.46f, 0.32f, 0.28f, -0.10f, 0.72f, 0.04f, 0.04f, 0.76f, 0.04f);
        Key(0.38f, new Vector3(0f, 0.52f, 0f), new Vector3(14f, 8f, 4f), -0.38f, -0.30f, -0.48f, -0.08f, -0.68f, 0.16f, 0.42f, -0.02f, -0.34f, 0.36f, 0.02f, -0.36f, 0.36f);
        Key(0.68f, new Vector3(0f, 0.28f, 0f), new Vector3(52f, 14f, 14f), -0.22f, -0.16f, -0.20f, -0.22f, -0.52f, 0.42f, 0.46f, -0.14f, 0.12f, 0.12f, 0.06f, 0.04f, 0.12f);
        Key(1.00f, new Vector3(0f, 0.14f, 0f), new Vector3(82f, 18f, 20f), -0.08f, -0.04f, 0.08f, -0.42f, -0.38f, 0.48f, 0.56f, -0.16f, 0.62f, -0.10f, 0.08f, 0.52f, -0.10f);

        return b.Save(AnimDir + name + ".anim");
    }

    static AnimationClip BuildDodge(string name, float dx, float dz)
    {
        var b = new ClipBuilder(name, 0.34f, false);
        for (int i = 0; i <= 6; i++)
        {
            float t = i / 6f;
            float arc = Mathf.Sin(t * Mathf.PI);
            float pitch = dz * 12f * arc;
            float roll = -dx * 16f * arc;
            b.RootPose(t, new Vector3(0f, 0.91f - arc * 0.16f, 0f), new Vector3(pitch, 14f, roll));
            b.Muscle("Spine Front-Back", t, -0.12f - 0.14f * arc);
            b.Muscle("Chest Front-Back", t, -0.08f * arc);
            b.Muscle("Spine Left-Right", t, dx * 0.16f * arc);
            b.Muscle("Left Upper Leg Front-Back", t, 0.32f + arc * 0.40f * Mathf.Max(0f, dz));
            b.Muscle("Left Upper Leg In-Out", t, 0.16f);
            b.Muscle("Left Lower Leg Stretch", t, 0.72f - arc * 0.52f);
            b.Muscle("Right Upper Leg Front-Back", t, -0.14f + arc * 0.30f);
            b.Muscle("Right Upper Leg In-Out", t, 0.16f);
            b.Muscle("Right Lower Leg Stretch", t, 0.74f - arc * 0.52f);
        }
        return b.Save(AnimDir + name + ".anim");
    }
}
