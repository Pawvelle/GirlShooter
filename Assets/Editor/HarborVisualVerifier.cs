using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class HarborVisualVerifier
{
    const string ScenePath = "Assets/Scenes/Main.unity";
    const string PortraitPath = "Assets/Env/Harbor/Operation/Vesper Portrait.png";
    const string VerifyDir = "/Users/joey/.gemini/antigravity/brain/fde87b71-4334-4b51-9ad4-8c3538482297/scratch/verify/";

    public static void RenderVesperPortrait()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var player = GameObject.Find("Vesper · Neon Harbor");
        if (player == null) throw new InvalidOperationException("Vesper · Neon Harbor not found in scene.");

        var rig = player.GetComponent<Animator>();
        var fighter = player.GetComponent<HarborFighter>();
        InitFighterForVerify(fighter, rig);
        StepPose(fighter, rig, Vector3.zero, Quaternion.Euler(0f, 3.5f, 0f), false, false, 0.02f, false, true, 0f, false);

        var head = rig.GetBoneTransform(HumanBodyBones.Head);
        Vector3 headPos = head != null ? head.position + Vector3.up * 0.03f : player.transform.position + Vector3.up * 1.52f;

        var camGo = new GameObject("PortraitCam");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.03f, 0.04f, 0.07f, 1f);
        cam.allowHDR = true;
        cam.nearClipPlane = 0.03f;
        cam.fieldOfView = 26f;
        Vector3 fwd = player.transform.forward;
        Vector3 right = player.transform.right;
        cam.transform.position = headPos + fwd * 0.72f + right * 0.14f + Vector3.up * 0.02f;
        cam.transform.LookAt(headPos + Vector3.up * 0.01f);

        var keyGo = new GameObject("PortraitKey");
        var key = keyGo.AddComponent<Light>();
        key.type = LightType.Point;
        key.color = new Color(1.0f, 0.94f, 0.90f);
        key.intensity = 1.20f;
        key.range = 4f;
        keyGo.transform.position = headPos + fwd * 0.78f + right * 0.16f + Vector3.up * 0.18f;

        var rimGo = new GameObject("PortraitRim");
        var rim = rimGo.AddComponent<Light>();
        rim.type = LightType.Point;
        rim.color = new Color(0.78f, 0.86f, 0.98f);
        rim.intensity = 0.85f;
        rim.range = 4f;
        rimGo.transform.position = headPos - fwd * 0.45f - right * 0.45f + Vector3.up * 0.25f;

        var rt = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(512, 512, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, 512, 512), 0, 0);
        tex.Apply();
        File.WriteAllBytes(PortraitPath, tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(tex);
        UnityEngine.Object.DestroyImmediate(camGo);
        UnityEngine.Object.DestroyImmediate(keyGo);
        UnityEngine.Object.DestroyImmediate(rimGo);

        AssetDatabase.ImportAsset(PortraitPath, ImportAssetOptions.ForceSynchronousImport);
        var portraitTex = AssetDatabase.LoadAssetAtPath<Texture2D>(PortraitPath);
        var game = UnityEngine.Object.FindFirstObjectByType<ThirdPersonGame>();
        if (game != null && portraitTex != null)
        {
            var so = new SerializedObject(game);
            so.FindProperty("profileArt").objectReferenceValue = portraitTex;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
        }
        Debug.Log("Saved Vesper portrait to " + PortraitPath);
    }

    public static void CaptureAll()
    {
        Directory.CreateDirectory(VerifyDir);
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        var player = GameObject.Find("Vesper · Neon Harbor");
        var mainCamObj = GameObject.Find("Main Camera");
        if (player == null || mainCamObj == null)
            throw new InvalidOperationException("Main scene missing Vesper or Main Camera.");

        var cam = mainCamObj.GetComponent<Camera>();
        var grade = mainCamObj.GetComponent<HarborGrade>();
        var refl = mainCamObj.GetComponent<HarborRoadReflection>();
        var rig = player.GetComponent<Animator>();
        var fighter = player.GetComponent<HarborFighter>();
        var game = UnityEngine.Object.FindFirstObjectByType<ThirdPersonGame>();

        InitFighterForVerify(fighter, rig);
        InitPostFxForVerify(grade);

        // Spawn bots visibly down the street for gameplay OTS shot
        var botPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Env/Harbor/Kite-04 Patrol Automat.prefab");
        if (botPrefab != null)
        {
            var botA = (GameObject)PrefabUtility.InstantiatePrefab(botPrefab);
            botA.transform.SetPositionAndRotation(new Vector3(-1.45f, 0.06f, -12.0f), Quaternion.Euler(0, 175, 0));
            var botB = (GameObject)PrefabUtility.InstantiatePrefab(botPrefab);
            botB.transform.SetPositionAndRotation(new Vector3(3.15f, 0.06f, -8.5f), Quaternion.Euler(0, 195, 0));
        }

        Vector3 p = player.transform.position;
        Vector3 fwd = player.transform.forward;
        Vector3 right = player.transform.right;
        Quaternion baseAim = Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f);

        // 1. Hero closeup (face, hair angel-ring, collar, upper trench coat, rifle)
        for (int i = 0; i < 20; i++)
            StepPose(fighter, rig, Vector3.zero, baseAim, false, false, 0.025f, false, true, 0f, false);
        LogPosture("Idle", player.transform, rig);
        RenderShot(cam, grade, p + fwd * 1.45f + right * 0.42f + Vector3.up * 1.48f,
            p + Vector3.up * 1.42f + fwd * 0.05f, 38f, "01_hero_closeup.png");

        // 2. Hero fullbody front
        RenderShot(cam, grade, p + fwd * 2.85f + right * 0.55f + Vector3.up * 1.05f,
            p + Vector3.up * 0.90f, 45f, "02_hero_fullbody_front.png");

        // 3. Hero fullbody back (flowing coattails, belt pouches, thigh holster, boots)
        RenderShot(cam, grade, p - fwd * 2.65f - right * 0.48f + Vector3.up * 1.08f,
            p + Vector3.up * 0.88f, 45f, "03_hero_fullbody_back.png");

        // 4. Pose: ADS Aiming
        for (int i = 0; i < 12; i++)
            StepPose(fighter, rig, Vector3.zero, baseAim, false, false, 0.03f, true, true, 0f, false);
        LogPosture("ADS", player.transform, rig);
        RenderShot(cam, grade, p + fwd * 1.65f + right * 1.35f + Vector3.up * 1.28f,
            p + Vector3.up * 1.15f + fwd * 0.15f, 42f, "04_pose_ads.png");

        // 5. Pose: Tactical Sprint (Low-ready)
        for (int i = 0; i < 18; i++)
            StepPose(fighter, rig, fwd * 6.8f, baseAim, false, true, 0.03f, false, true, 0f, false);
        LogPosture("Sprint", player.transform, rig);
        RenderShot(cam, grade, p + fwd * 1.85f - right * 1.85f + Vector3.up * 1.15f,
            p + Vector3.up * 0.95f, 45f, "05_pose_sprint.png");

        // 6. Pose: Run and Gun (running forward while firing)
        for (int i = 0; i < 16; i++)
            StepPose(fighter, rig, fwd * 5.6f, baseAim, false, true, 0.03f, false, true, 0f, true);
        RenderShot(cam, grade, p + fwd * 1.95f + right * 1.55f + Vector3.up * 1.22f,
            p + Vector3.up * 1.02f + fwd * 0.12f, 45f, "06_pose_run_and_gun.png");

        // 7. Pose: Crouch (athletic cover half-squat from 3/4 side-front to verify knees & flat boots)
        for (int i = 0; i < 24; i++)
            StepPose(fighter, rig, Vector3.zero, baseAim, true, false, 0.03f, true, true, 0f, false);
        LogPosture("Crouch", player.transform, rig);
        RenderShot(cam, grade, p + fwd * 1.45f + right * 1.95f + Vector3.up * 0.88f,
            p + Vector3.up * 0.68f, 44f, "07_pose_crouch.png");

        // 8. Pose: Reloading
        fighter.TryFire();
        fighter.StartReload();
        for (int i = 0; i < 16; i++)
            StepPose(fighter, rig, Vector3.zero, baseAim, false, false, 0.04f, false, true, 0f, false);
        RenderShot(cam, grade, p + fwd * 1.45f - right * 0.95f + Vector3.up * 1.25f,
            p + Vector3.up * 1.18f + fwd * 0.18f, 40f, "08_pose_reload.png");

        // 9. Night Street Wide Shot (archway, English signage, vending machines, volumetric shafts, sky & moon)
        RenderShot(cam, grade, new Vector3(0.4f, 2.8f, -26.5f),
            new Vector3(0f, 3.6f, 0f), 58f, "09_night_street_wide.png");

        // 10. Over-The-Shoulder Gameplay View
        for (int i = 0; i < 16; i++)
            StepPose(fighter, rig, fwd * 4.5f, baseAim, false, false, 0.03f, false, true, 0f, true);
        Vector3 otsPos = fighter.Eye - Vector3.up * 0.09f + baseAim * new Vector3(0.74f, 0.24f, -2.55f);
        RenderShot(cam, grade, otsPos, fighter.Eye + fwd * 14f, 57f, "10_gameplay_ots.png");

        // 11. Pose: Tactical Slide (grounded combat slide while aiming)
        for (int i = 0; i < 14; i++)
            StepPose(fighter, rig, fwd * 8.5f, baseAim, false, false, 0.025f, false, true, 0f, true, slidingNow: true);
        LogPosture("Slide", player.transform, rig);
        RenderShot(cam, grade, p + fwd * 1.65f + right * 1.85f + Vector3.up * 0.85f,
            p + Vector3.up * 0.55f, 44f, "11_pose_slide.png");

        // 12. Scene Detail: Patrol Truck, 3D Vending Shelves, Framed Signage & Wet Puddles
        RenderShot(cam, grade, new Vector3(0.4f, 1.95f, -25.2f),
            new Vector3(-1.4f, 1.70f, -17.6f), 62f, "12_scene_detail_van_sign.png");

        // 13. Pose: Diagonal Left Run (moving left runs diagonally -55 deg while upper body & rifle aim forward)
        for (int i = 0; i < 22; i++)
            StepPose(fighter, rig, -right * 5.2f, baseAim, false, false, 0.03f, true, true, 0f, true);
        LogPosture("StrafeL", player.transform, rig);
        RenderShot(cam, grade, p + fwd * 2.15f + right * 0.65f + Vector3.up * 1.05f,
            p + Vector3.up * 0.90f, 45f, "13_pose_strafe_left.png");

        // 14. Pose: Full-Leg Kinetic Jump (3/4 side-front angle showing full-leg scissor leap)
        for (int i = 0; i < 14; i++)
            StepPose(fighter, rig, fwd * 4.0f, baseAim, false, false, 0.03f, false, false, 3.5f, false);
        LogPosture("JumpRise", player.transform, rig);
        RenderShot(cam, grade, p + fwd * 1.35f + right * 2.05f + Vector3.up * 1.05f,
            p + Vector3.up * 0.92f, 45f, "14_pose_jump.png");

        // 15. Pose: Death Phase 1 — Drops to Knees (~0.55s)
        fighter.TriggerDeath();
        for (int i = 0; i < 22; i++)
            StepPose(fighter, rig, Vector3.zero, baseAim, false, false, 0.025f, false, true, 0f, false);
        LogPosture("DeathKneel", player.transform, rig);
        RenderShot(cam, grade, p + fwd * 1.55f + right * 1.65f + Vector3.up * 0.85f,
            p + Vector3.up * 0.55f, 45f, "15_pose_death_kneel.png");

        // 16. Pose: Death Phase 2 — Collapses Down to Asphalt (~1.50s total) with crimson-noir death filter
        for (int i = 0; i < 38; i++)
            StepPose(fighter, rig, Vector3.zero, baseAim, false, false, 0.025f, false, true, 0f, false);
        LogPosture("DeathFall", player.transform, rig);
        if (grade != null) grade.SetDeathEffect(0.85f);
        RenderShot(cam, grade, p + fwd * 1.85f + right * 1.95f + Vector3.up * 0.95f,
            p + Vector3.up * 0.22f, 45f, "16_pose_death_fall.png");
        if (grade != null) grade.SetDeathEffect(0f);

        Debug.Log("All 16 visual verification screenshots written to " + VerifyDir);
    }

    static void LogPosture(string label, Transform root, Animator rig)
    {
        var head = rig.GetBoneTransform(HumanBodyBones.Head);
        var hips = rig.GetBoneTransform(HumanBodyBones.Hips);
        var lKnee = rig.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
        var rKnee = rig.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        var lFoot = rig.GetBoneTransform(HumanBodyBones.LeftFoot);
        var rFoot = rig.GetBoneTransform(HumanBodyBones.RightFoot);
        if (head == null || hips == null || lFoot == null || rFoot == null) return;
        float fwdLean = root.InverseTransformPoint(head.position).z - root.InverseTransformPoint(hips.position).z;
        float stanceW = Mathf.Abs(root.InverseTransformPoint(rFoot.position).x - root.InverseTransformPoint(lFoot.position).x);
        float headH = root.InverseTransformPoint(head.position).y;
        float minFootY = Mathf.Min(root.InverseTransformPoint(lFoot.position).y, root.InverseTransformPoint(rFoot.position).y);
        float lKneeY = lKnee != null ? root.InverseTransformPoint(lKnee.position).y : -1f;
        float rKneeY = rKnee != null ? root.InverseTransformPoint(rKnee.position).y : -1f;
        var rHand = rig.GetBoneTransform(HumanBodyBones.RightHand);
        var lHand = rig.GetBoneTransform(HumanBodyBones.LeftHand);
        var rifle = root.Find("HBR-30X Nocturne");
        var rGrip = rifle != null ? rifle.Find("Trigger wrist") : null;
        var lGrip = rifle != null ? rifle.Find("Support wrist") : null;
        var fighter = root.GetComponent<HarborFighter>();
        float eyeH = headH + 0.078f;
        float sightH = fighter != null ? root.InverseTransformPoint(fighter.Sight).y : -1f;
        Debug.Log($"[Posture:{label}] headZ-hipsZ={fwdLean:F3}m, stanceWidth={stanceW:F3}m, headY={headH:F3}m, eyeY={eyeH:F3}m, sightY={sightH:F3}m, sight-eye={(sightH - eyeH):+0.000;-0.000;0.000}m, minFootY={minFootY:F3}m, lKneeY={lKneeY:F3}m, rKneeY={rKneeY:F3}m | rHand={rHand?.position} rGrip={rGrip?.position} lHand={lHand?.position} lGrip={lGrip?.position}");
    }

    static void InitFighterForVerify(HarborFighter fighter, Animator rig)
    {
        foreach (var smr in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            smr.forceMatrixRecalculationPerRender = true;
        var awake = typeof(HarborFighter).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
        awake?.Invoke(fighter, null);
        rig.Rebind();
        rig.Update(0f);
    }

    static void InitPostFxForVerify(HarborGrade grade)
    {
        if (grade == null) return;
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(HarborGrade).GetMethod("OnEnable", flags)?.Invoke(grade, null);
        typeof(HarborGrade).GetMethod("Start", flags)?.Invoke(grade, null);
    }

    static void StepPose(HarborFighter fighter, Animator rig, Vector3 vel, Quaternion aim, bool low,
        bool sprint, float dt, bool aiming, bool grounded, float vertSpeed, bool firing, bool slidingNow = false)
    {
        fighter.Pose(vel, aim, low, sprint, dt, aiming, grounded, vertSpeed, firing, slidingNow);
        rig.Update(dt);
        var ik = typeof(HarborFighter).GetMethod("OnAnimatorIK", BindingFlags.Instance | BindingFlags.NonPublic);
        ik?.Invoke(fighter, new object[] { 0 });
        var late = typeof(HarborFighter).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
        late?.Invoke(fighter, null);
    }

    static void RenderShot(Camera cam, HarborGrade grade, Vector3 pos, Vector3 lookAt, float fov, string filename)
    {
        const int w = 1280, h = 720;
        cam.transform.position = pos;
        cam.transform.LookAt(lookAt);
        cam.fieldOfView = fov;

        var raw = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.DefaultHDR);
        var graded = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);

        cam.targetTexture = raw;
        var refl = cam.GetComponent<HarborRoadReflection>();
        if (refl != null)
        {
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(HarborRoadReflection).GetMethod("OnEnable", flags)?.Invoke(refl, null);
            typeof(HarborRoadReflection).GetMethod("OnPreCull", flags)?.Invoke(refl, null);
        }

        cam.Render();
        cam.targetTexture = null;

        if (grade != null)
        {
            var onRender = typeof(HarborGrade).GetMethod("OnRenderImage", BindingFlags.Instance | BindingFlags.NonPublic);
            onRender?.Invoke(grade, new object[] { raw, graded });
        }
        else
        {
            Graphics.Blit(raw, graded);
        }

        RenderTexture.active = graded;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.IsPathRooted(filename) ? filename : VerifyDir + filename, tex.EncodeToPNG());
        RenderTexture.active = null;
        UnityEngine.Object.DestroyImmediate(tex);
        RenderTexture.ReleaseTemporary(raw);
        RenderTexture.ReleaseTemporary(graded);
    }

    public static void VerifyActions()
    {
        string outDir = Environment.GetEnvironmentVariable("HARBOR_ACTION_DIR") ?? "/tmp/harbor_action_verify";
        Directory.CreateDirectory(outDir);
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var player = GameObject.Find("Vesper · Neon Harbor");
        var camObj = GameObject.Find("Main Camera");
        var cam = camObj.GetComponent<Camera>();
        var grade = camObj.GetComponent<HarborGrade>();
        var rig = player.GetComponent<Animator>();
        var fighter = player.GetComponent<HarborFighter>();
        InitFighterForVerify(fighter, rig);
        InitPostFxForVerify(grade);

        Quaternion aim = Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f);
        Vector3 origin = player.transform.position;
        Vector3 camOffset = new Vector3(1.85f, 1.05f, 1.95f);

        void Capture(string name, int steps, Action<int> stepFn)
        {
            for (int i = 0; i < steps; i++) stepFn(i);
            LogPosture(name, player.transform, rig);
            RenderShot(cam, grade, origin + camOffset, origin + Vector3.up * 0.85f, 38f, Path.Combine(outDir, name + ".png"));
        }

        // 1. Crouch Idle (3/4 front-right + dedicated side-profile kneel verification)
        Capture("01_crouch_idle", 22, _ => StepPose(fighter, rig, Vector3.zero, aim, true, false, 0.02f, true, true, 0f, false));
        RenderShot(cam, grade, origin + new Vector3(2.25f, 0.68f, 0.05f), origin + Vector3.up * 0.56f, 38f, Path.Combine(outDir, "01b_crouch_kneel_side.png"));
        // 2. Crouch Walk Forward
        Capture("02_crouch_walk_f", 24, _ => StepPose(fighter, rig, player.transform.forward * 2.25f, aim, true, false, 0.02f, true, true, 0f, false));
        // 3. Crouch Walk Left
        Capture("03_crouch_walk_l", 24, _ => StepPose(fighter, rig, -player.transform.right * 2.25f, aim, true, false, 0.02f, true, true, 0f, false));
        // 4. Stand settle then Jump Rise, Apex, Fall, Land
        Capture("04_jump_rise", 12, i => StepPose(fighter, rig, player.transform.forward * 4.5f, aim, false, false, 0.02f, false, i < 2, i < 2 ? 0f : 5.2f, false, false));
        Capture("05_jump_apex", 12, _ => StepPose(fighter, rig, player.transform.forward * 4.5f, aim, false, false, 0.02f, false, false, 0.1f, false, false));
        Capture("06_jump_fall", 12, _ => StepPose(fighter, rig, player.transform.forward * 4.5f, aim, false, false, 0.02f, false, false, -5.0f, false, false));
        fighter.NotifyLand(7.0f);
        Capture("07_jump_land", 6, _ => StepPose(fighter, rig, player.transform.forward * 2.5f, aim, false, false, 0.02f, false, true, -2.0f, false, false));
        // 5. ZZZ Free Run -> Quick-Stop -> 180 Pivot
        for (int i = 0; i < 20; i++)
            fighter.Pose(player.transform.forward * 6.8f, aim, false, true, 0.02f, false, true, -2f, false, false, true, 0f, 0f, 0f);
        rig.Update(0.02f);
        fighter.TriggerRunStop();
        Capture("08_run_stop", 7, _ =>
        {
            fighter.Pose(player.transform.forward * 1.2f, aim, false, false, 0.02f, false, true, -2f, false, false, true, 0f, 0f, 0f);
            rig.Update(0.02f);
            typeof(HarborFighter).GetMethod("OnAnimatorIK", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(fighter, new object[] { 0 });
            typeof(HarborFighter).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(fighter, null);
        });
        fighter.TriggerTurn180();
        Capture("09_turn_180", 6, _ =>
        {
            fighter.Pose(player.transform.forward * 2.5f, aim, false, true, 0.02f, false, true, -2f, false, false, true, 0.8f, 1.0f, 0f);
            rig.Update(0.02f);
            typeof(HarborFighter).GetMethod("OnAnimatorIK", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(fighter, new object[] { 0 });
            typeof(HarborFighter).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(fighter, null);
        });
        // 6. Side 3/4 Reclined Combat Slide & Rear-Upper Hair Crown Verification
        for (int i = 0; i < 20; i++)
            StepPose(fighter, rig, player.transform.forward * 8.2f, aim, false, true, 0.02f, false, true, 0f, false, true);
        LogPosture("10_slide_side", player.transform, rig);
        RenderShot(cam, grade, origin + new Vector3(2.25f, 0.72f, 0.15f), origin + Vector3.up * 0.48f, 40f, Path.Combine(outDir, "10_slide_side.png"));

        for (int i = 0; i < 16; i++)
            StepPose(fighter, rig, Vector3.zero, aim, false, false, 0.02f, false, true, 0f, false, false);
        var headT = rig.GetBoneTransform(HumanBodyBones.Head);
        Vector3 headCenter = headT != null ? headT.position + Vector3.up * 0.08f : origin + Vector3.up * 1.54f;
        RenderShot(cam, grade, headCenter - player.transform.forward * 0.62f + player.transform.up * 0.24f + player.transform.right * 0.12f,
            headCenter, 34f, Path.Combine(outDir, "11_crown_back_closeup.png"));

        // Close-up standing inspection of anatomical feet/sneakers, socks, stockings, and knees
        RenderShot(cam, grade, origin + new Vector3(0.75f, 0.42f, 0.92f),
            origin + Vector3.up * 0.34f, 34f, Path.Combine(outDir, "12_legs_feet_closeup.png"));

        Debug.Log("[HarborVisualVerifier] VerifyActions complete -> " + outDir);
    }
}
