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

    public static AnimatorController BuildAll()
    {
        Directory.CreateDirectory(AnimDir);

        // Genuine 60fps Humanoid mocap forward/back/diagonal-angled walk & run + full-leg jump, 1-knee crouch & death
        var idle = LoadMocap("WAIT00");
        var walkF = LoadMocap("WALK00_F");
        var walkB = LoadMocap("WALK00_B");
        var runF = LoadMocap("RUN00_F");
        var walkDiagL = BuildAngledMocapClip("Tactical_Walk_DiagL", LoadMocap("WALK00_L"), -28f);
        var walkDiagR = BuildAngledMocapClip("Tactical_Walk_DiagR", LoadMocap("WALK00_R"), 28f);
        var runFwdL = BuildAngledMocapClip("Tactical_Run_FwdL", runF, -34f);
        var runFwdR = BuildAngledMocapClip("Tactical_Run_FwdR", runF, 34f);
        var runDiagL = BuildAngledMocapClip("Tactical_Run_DiagL", LoadMocap("RUN00_L"), -28f);
        var runDiagR = BuildAngledMocapClip("Tactical_Run_DiagR", LoadMocap("RUN00_R"), 28f);
        var backDiagL = BuildAngledMocapClip("Tactical_Back_DiagL", walkB, 30f);
        var backDiagR = BuildAngledMocapClip("Tactical_Back_DiagR", walkB, -30f);

        var jumpRise = BuildJumpPose("Tactical_Jump_Rise", 1);
        var jumpApex = BuildJumpPose("Tactical_Jump_Apex", 0);
        var jumpFall = BuildJumpPose("Tactical_Jump_Fall", -1);
        var slideClip = BuildSlide("Tactical_Slide");
        var deathClip = BuildDeath("Tactical_Death");

        // True knee-bent crouch & forward-leaning dodge / landing
        var crouchIdle = BuildCrouchIdle("Tactical_Crouch_Idle");
        var crouchF = BuildCrouchWalk("Tactical_Crouch_F", 1.0f, 0.0f);
        var crouchB = BuildCrouchWalk("Tactical_Crouch_B", -1.0f, 0.0f);
        var crouchL = BuildCrouchWalk("Tactical_Crouch_L", 0.0f, -1.0f);
        var crouchR = BuildCrouchWalk("Tactical_Crouch_R", 0.0f, 1.0f);

        var jumpLand = BuildLand("Tactical_Jump_Land");

        var dodgeF = BuildDodge("Tactical_Dodge_F", 0f, 1f);
        var dodgeB = BuildDodge("Tactical_Dodge_B", 0f, -1f);
        var dodgeL = BuildDodge("Tactical_Dodge_L", -1f, 0f);
        var dodgeR = BuildDodge("Tactical_Dodge_R", 1f, 0f);

        // Layer 1 upper-body tactical torso stabilization (negative Front-Back in Unity Humanoid flexes forward)
        var upperCombat = BuildUpperBodyClip("Tactical_Upper_Combat", 2.0f, -0.14f, -0.10f, -0.05f, 0.02f, 0f);
        var upperSprint = BuildUpperBodyClip("Tactical_Upper_Sprint", 1.4f, -0.22f, -0.15f, -0.07f, 0.08f, -0.06f);
        var upperCrouch = BuildUpperBodyClip("Tactical_Upper_Crouch", 1.8f, -0.28f, -0.19f, -0.10f, 0.16f, -0.12f);
        var upperAirborne = BuildUpperBodyClip("Tactical_Upper_Airborne", 1.2f, -0.22f, -0.14f, -0.06f, 0.06f, 0.14f);
        var upperSlide = BuildUpperBodyClip("Tactical_Upper_Slide", 1.2f, -0.18f, -0.12f, -0.06f, 0.08f, -0.08f);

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

        // 1) Base Layer Stand Locomotion (Idle + 14-point omnidirectional diagonal run/walk)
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

        // 2) Crouch Locomotion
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

        // 3) Tactical Slide State (Low knee-slide with extended lead leg)
        var slideState = sm.AddState("Slide");
        slideState.motion = slideClip;
        slideState.speed = 1.0f;

        // 4) Airborne & Land (3-key 1D BlendTree on VerticalSpeed: full-leg scissor leap -> apex -> landing reach)
        var airState = sm.AddState("Airborne");
        var airBlend = new BlendTree
        {
            name = "Airborne Blend",
            blendType = BlendTreeType.Simple1D,
            blendParameter = "VerticalSpeed",
            useAutomaticThresholds = false
        };
        AssetDatabase.AddObjectToAsset(airBlend, controller);
        airBlend.AddChild(jumpFall, -3.0f);
        airBlend.AddChild(jumpApex, 0.0f);
        airBlend.AddChild(jumpRise, 3.5f);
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

        // Transitions: Stand <-> Crouch (smooth ZZZ-style ease)
        var toCrouch = standState.AddTransition(crouchState);
        toCrouch.AddCondition(AnimatorConditionMode.Greater, 0.5f, "Crouched");
        toCrouch.hasExitTime = false;
        toCrouch.duration = 0.16f;

        var toStand = crouchState.AddTransition(standState);
        toStand.AddCondition(AnimatorConditionMode.Less, 0.5f, "Crouched");
        toStand.hasExitTime = false;
        toStand.duration = 0.16f;

        // Transitions: Stand/Crouch -> Slide -> Crouch/Stand/Airborne
        foreach (var s in new[] { standState, crouchState })
        {
            var toSlide = s.AddTransition(slideState);
            toSlide.AddCondition(AnimatorConditionMode.If, 0f, "Sliding");
            toSlide.hasExitTime = false;
            toSlide.duration = 0.08f;
        }

        var slideToCrouch = slideState.AddTransition(crouchState);
        slideToCrouch.AddCondition(AnimatorConditionMode.IfNot, 0f, "Sliding");
        slideToCrouch.AddCondition(AnimatorConditionMode.Greater, 0.5f, "Crouched");
        slideToCrouch.hasExitTime = false;
        slideToCrouch.duration = 0.18f;
        slideToCrouch.interruptionSource = TransitionInterruptionSource.Destination;

        var slideToStand = slideState.AddTransition(standState);
        slideToStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "Sliding");
        slideToStand.AddCondition(AnimatorConditionMode.Less, 0.5f, "Crouched");
        slideToStand.hasExitTime = false;
        slideToStand.duration = 0.18f;
        slideToStand.interruptionSource = TransitionInterruptionSource.Destination;

        // Stand/Crouch/Slide -> Airborne
        foreach (var s in new[] { standState, crouchState, slideState })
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

        var landToStand = landState.AddTransition(standState);
        landToStand.hasExitTime = true;
        landToStand.exitTime = 0.68f;
        landToStand.duration = 0.18f;
        landToStand.interruptionSource = TransitionInterruptionSource.Destination;

        // AnyState -> Dodge
        var anyDodge = sm.AddAnyStateTransition(dodgeState);
        anyDodge.AddCondition(AnimatorConditionMode.If, 0f, "Dodge");
        anyDodge.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
        anyDodge.hasExitTime = false;
        anyDodge.duration = 0.06f;

        var dodgeToStand = dodgeState.AddTransition(standState);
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
            float breath = Mathf.Sin(t * Mathf.PI * 2f) * 0.01f;
            // Balanced low tactical slide: lead leg forward & cushioned, rear leg splayed — both boots safely above asphalt
            b.RootPose(t, new Vector3(0f, 0.68f + breath, 0f), new Vector3(4f, 20f, -4f));

            b.Muscle("Spine Front-Back", t, -0.18f);
            b.Muscle("Chest Front-Back", t, -0.10f);
            b.Muscle("UpperChest Front-Back", t, -0.05f);
            b.Muscle("Spine Twist Left-Right", t, -0.12f);
            b.Muscle("Chest Twist Left-Right", t, -0.12f);
            b.Muscle("Head Turn Left-Right", t, 0.16f);

            b.Muscle("Left Upper Leg Front-Back", t, 1.0f);
            b.Muscle("Left Upper Leg In-Out", t, 0.16f);
            b.Muscle("Left Lower Leg Stretch", t, 0.36f);
            b.Muscle("Left Foot Up-Down", t, 0.22f);

            b.Muscle("Right Upper Leg Front-Back", t, 0.48f);
            b.Muscle("Right Upper Leg In-Out", t, 0.50f);
            b.Muscle("Right Upper Leg Twist In-Out", t, -0.35f);
            b.Muscle("Right Lower Leg Stretch", t, -0.40f);
            b.Muscle("Right Foot Up-Down", t, 0.18f);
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
        var b = new ClipBuilder(name, 2.0f, true);
        for (int i = 0; i <= 4; i++)
        {
            float t = i / 4f;
            float breath = Mathf.Sin(t * Mathf.PI * 2f);
            // Authentic tactical one-knee crouch with natural forward cover hunch & flat planted front boot
            b.RootPose(t, new Vector3(0f, 0.562f + 0.004f * breath, 0f), new Vector3(7f, 18f, -3f));

            b.Muscle("Spine Front-Back", t, -0.22f + 0.015f * breath);
            b.Muscle("Chest Front-Back", t, -0.14f + 0.010f * breath);
            b.Muscle("UpperChest Front-Back", t, -0.07f);
            b.Muscle("Spine Twist Left-Right", t, -0.10f);
            b.Muscle("Chest Twist Left-Right", t, -0.10f);
            b.Muscle("Neck Nod Down-Up", t, 0.10f);
            b.Muscle("Head Nod Down-Up", t, 0.10f);
            b.Muscle("Head Turn Left-Right", t, 0.14f);

            // Front supporting left leg: negative Front-Back drives thigh FORWARD, vertical shin, flat planted sole
            b.Muscle("Left Upper Leg Front-Back", t, -0.88f);
            b.Muscle("Left Upper Leg In-Out", t, 0.25f);
            b.Muscle("Left Upper Leg Twist In-Out", t, 0.08f);
            b.Muscle("Left Lower Leg Stretch", t, -0.08f);
            b.Muscle("Left Foot Up-Down", t, -0.18f);

            // Rear kneeling right leg: vertical thigh resting right knee cleanly on asphalt, toes planted
            b.Muscle("Right Upper Leg Front-Back", t, 0.06f);
            b.Muscle("Right Upper Leg In-Out", t, 0.20f);
            b.Muscle("Right Upper Leg Twist In-Out", t, -0.08f);
            b.Muscle("Right Lower Leg Stretch", t, -0.32f);
            b.Muscle("Right Foot Up-Down", t, 0.42f);
            b.Muscle("Right Toes Up-Down", t, 0.58f);
        }
        return b.Save(AnimDir + name + ".anim");
    }

    static AnimationClip BuildCrouchWalk(string name, float fwd, float side)
    {
        var b = new ClipBuilder(name, 0.85f, true);
        int steps = 10;
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            float phase = t * Mathf.PI * 2f;
            float lSin = Mathf.Sin(phase);
            float lCos = Mathf.Cos(phase);
            float rSin = Mathf.Sin(phase + Mathf.PI);
            float rCos = Mathf.Cos(phase + Mathf.PI);
            float bob = -Mathf.Cos(phase * 2f) * 0.014f;

            b.RootPose(t, new Vector3(-lSin * 0.012f, 0.74f + bob, 0f), new Vector3(6f, 15f + lSin * 3f, 0f));
            b.Muscle("Spine Front-Back", t, -0.18f);
            b.Muscle("Chest Front-Back", t, -0.10f);
            b.Muscle("UpperChest Front-Back", t, -0.05f);
            b.Muscle("Spine Twist Left-Right", t, -0.08f);
            b.Muscle("Chest Twist Left-Right", t, -0.10f);
            b.Muscle("Head Turn Left-Right", t, 0.12f);

            foreach (var (prefix, s, c, sgn) in new[] { ("Left", lSin, lCos, 1f), ("Right", rSin, rCos, -1f) })
            {
                b.Muscle(prefix + " Upper Leg Front-Back", t, 0.70f + s * 0.22f * fwd);
                b.Muscle(prefix + " Upper Leg In-Out", t, 0.20f + s * sgn * 0.16f * side);
                b.Muscle(prefix + " Lower Leg Stretch", t, Mathf.Clamp(0.25f - Mathf.Max(0f, c) * 0.24f, -0.05f, 0.52f));
                b.Muscle(prefix + " Foot Up-Down", t, 0.24f + s * 0.08f * fwd);
            }
        }
        return b.Save(AnimDir + name + ".anim");
    }

    static AnimationClip BuildJumpPose(string name, int phaseMode)
    {
        // phaseMode: 1 = Rise (kinetic full-leg scissor leap), 0 = Apex, -1 = Fall
        var b = new ClipBuilder(name, 0.72f, true);
        for (int i = 0; i <= 4; i++)
        {
            float t = i / 4f;
            float wave = Mathf.Sin(t * Mathf.PI * 2f) * 0.014f;
            float ry = phaseMode > 0 ? 0.96f : (phaseMode == 0 ? 0.94f : 0.93f);
            float pitch = phaseMode > 0 ? 5f : (phaseMode == 0 ? 4f : 6f);
            float roll = phaseMode > 0 ? -3f : 0f;
            b.RootPose(t, new Vector3(0f, ry + wave, 0f), new Vector3(pitch, 14f, roll));

            b.Muscle("Spine Front-Back", t, phaseMode > 0 ? -0.18f : (phaseMode == 0 ? -0.16f : -0.16f));
            b.Muscle("Chest Front-Back", t, -0.10f);
            b.Muscle("UpperChest Front-Back", t, -0.05f);
            b.Muscle("Spine Twist Left-Right", t, -0.06f);
            b.Muscle("Chest Twist Left-Right", t, -0.08f);
            b.Muscle("Head Turn Left-Right", t, 0.10f);

            if (phaseMode > 0)
            {
                // Explosive full-leg ZZZ leap: forward high knee drive (negative Upper Leg) + extended rear push-off (positive)
                b.Muscle("Right Upper Leg Front-Back", t, -0.60f - wave);
                b.Muscle("Right Upper Leg In-Out", t, 0.16f);
                b.Muscle("Right Lower Leg Stretch", t, 0.28f);
                b.Muscle("Right Foot Up-Down", t, -0.20f);

                b.Muscle("Left Upper Leg Front-Back", t, 0.48f + wave);
                b.Muscle("Left Upper Leg In-Out", t, 0.14f);
                b.Muscle("Left Lower Leg Stretch", t, 0.34f);
                b.Muscle("Left Foot Up-Down", t, -0.36f);
            }
            else if (phaseMode == 0)
            {
                // Mid-air hang-time gathering both legs dynamically
                b.Muscle("Right Upper Leg Front-Back", t, -0.42f - wave);
                b.Muscle("Right Upper Leg In-Out", t, 0.16f);
                b.Muscle("Right Lower Leg Stretch", t, 0.24f);
                b.Muscle("Right Foot Up-Down", t, 0.04f);

                b.Muscle("Left Upper Leg Front-Back", t, 0.16f + wave);
                b.Muscle("Left Upper Leg In-Out", t, 0.16f);
                b.Muscle("Left Lower Leg Stretch", t, 0.34f);
                b.Muscle("Left Foot Up-Down", t, -0.08f);
            }
            else
            {
                // Descent reaching down to absorb impact across entire legs
                b.Muscle("Right Upper Leg Front-Back", t, -0.34f);
                b.Muscle("Right Upper Leg In-Out", t, 0.18f);
                b.Muscle("Right Lower Leg Stretch", t, 0.56f);
                b.Muscle("Right Foot Up-Down", t, 0.16f);

                b.Muscle("Left Upper Leg Front-Back", t, -0.14f);
                b.Muscle("Left Upper Leg In-Out", t, 0.18f);
                b.Muscle("Left Lower Leg Stretch", t, 0.66f);
                b.Muscle("Left Foot Up-Down", t, 0.16f);
            }
        }
        return b.Save(AnimDir + name + ".anim");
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

    static AnimationClip BuildLand(string name)
    {
        var b = new ClipBuilder(name, 0.28f, false);
        for (int i = 0; i <= 4; i++)
        {
            float t = i / 4f;
            float dip = Mathf.Sin(t * Mathf.PI);
            b.RootPose(t, new Vector3(0f, 0.90f - dip * 0.17f, 0f), new Vector3(4f + dip * 8f, 16f, 0f));
            b.Muscle("Spine Front-Back", t, -0.16f - dip * 0.14f);
            b.Muscle("Chest Front-Back", t, -0.10f - dip * 0.10f);
            b.Muscle("Left Upper Leg Front-Back", t, 0.22f + dip * 0.36f);
            b.Muscle("Left Upper Leg In-Out", t, 0.16f);
            b.Muscle("Left Lower Leg Stretch", t, 0.72f - dip * 0.56f);
            b.Muscle("Left Foot Up-Down", t, 0.10f + dip * 0.14f);
            b.Muscle("Right Upper Leg Front-Back", t, 0.08f + dip * 0.30f);
            b.Muscle("Right Upper Leg In-Out", t, 0.16f);
            b.Muscle("Right Lower Leg Stretch", t, 0.75f - dip * 0.52f);
            b.Muscle("Right Foot Up-Down", t, 0.10f + dip * 0.14f);
        }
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
