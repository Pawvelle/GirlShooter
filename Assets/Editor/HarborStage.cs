using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static partial class HarborStage
{
    const string Art = "Assets/Env/Harbor/";
    const string ScenePath = "Assets/Scenes/Main.unity";
    const string VesperRoot = "Assets/Characters/Vesper/";

    [MenuItem("GirlShooter/Rebuild Harbor District")]
    public static void Build() => Build(rebuildCombatAssets: true);

    [MenuItem("GirlShooter/Rebuild Harbor Art")]
    public static void BuildArt() => Build(rebuildCombatAssets: false);

    [MenuItem("GirlShooter/Bake Harbor Daylight")]
    public static void BakeDaylight()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var district = scene.GetRootGameObjects().Single(root => root.name == "Harbor District");
        District.ApplyDaylight(RenderSettings.sun, RenderSettings.skybox);
        HarborDaylightBake.Bake(district.transform, RenderSettings.sun);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save harbor daylight.");
        AssetDatabase.SaveAssets();
    }

    public static void BuildArtAndLocomotion()
    {
        TacticalAnimationBuilder.BuildAll();
        BuildArt();
    }

    static void Build(bool rebuildCombatAssets)
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var locomotion = rebuildCombatAssets ? TacticalAnimationBuilder.BuildAll()
            : AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Art + "Rifle Locomotion.controller");
        const string rivalPath = Art + "Kite-04 Patrol Automat.prefab";
        var savedBot = AssetDatabase.LoadAssetAtPath<GameObject>(rivalPath);
        if (locomotion == null || (!rebuildCombatAssets && savedBot == null))
            throw new InvalidOperationException("Harbor combat assets are missing. Run Rebuild Harbor District first.");
        var hero = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Shino/Shino.vrm");
        if (hero == null) throw new InvalidOperationException("Humanoid player base model (Shino.vrm) import failed.");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var stage = new District();
        stage.Build();
        HarborDaylightBake.Bake(stage.Root, RenderSettings.sun);
        stage.Root.gameObject.AddComponent<HarborSignage>().Configure(Shader.Find("GirlShooter/HarborWorldLettering"));
        var navigation = BakeNavigation(stage.Root);
        var routes = Markers("Patrol routes", stage.Patrols);
        var cover = Markers("Cover positions", stage.Cover);
        var spawns = Markers("Shooting range rivals", new[] {
            new Vector3(-1.45f, .06f, -12f), new Vector3(3.35f, .06f, -8.75f),
            new Vector3(-4.42f, .06f, .2f), new Vector3(2.82f, .06f, 5.90f)
        });
        navigation.Remove();

        var gunshot = AssetDatabase.LoadAssetAtPath<AudioClip>(Art + "Carbine.wav");
        var reload = AssetDatabase.LoadAssetAtPath<AudioClip>(Art + "Reload.wav");
        var emitter = AssetDatabase.LoadAssetAtPath<AudioClip>(Art + "Nocturne pulse.wav");
        var player = PlayerCharacter(hero, locomotion, stage, emitter, reload);
        player.name = "Vesper · Neon Harbor";
        player.transform.SetPositionAndRotation(new Vector3(-.55f, .021f, -20.14f), Quaternion.Euler(0f, 3.5f, 0f));

        if (rebuildCombatAssets)
        {
            var bot = MechanicalHound(stage, gunshot, reload);
            savedBot = PrefabUtility.SaveAsPrefabAsset(bot, rivalPath);
            Object.DestroyImmediate(bot);
        }

        var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
        var camera = cameraObject.AddComponent<Camera>();
        cameraObject.AddComponent<AudioListener>();
        cameraObject.AddComponent<HarborGrade>().Configure(Shader.Find("Hidden/GirlShooter/HarborGrade"), daylight: true);
        camera.renderingPath = RenderingPath.Forward;
        camera.clearFlags = CameraClearFlags.Skybox;
        camera.allowHDR = true;
        camera.allowMSAA = true;
        camera.fieldOfView = 60f;
        camera.farClipPlane = 220f;
        camera.transform.SetPositionAndRotation(new Vector3(1.4f, 1.78f, -24.2f), Quaternion.Euler(4f, 6f, 0f));

        const string operation = Art + "Operation/";
        var director = new GameObject("Harbor Shooting Range");
        var sound = director.AddComponent<HarborSound>();
        sound.Configure(AssetDatabase.LoadAssetAtPath<AudioClip>(operation + "Breakwater Ambience.wav"),
            AssetDatabase.LoadAssetAtPath<AudioClip>(operation + "Breakwater Tension.wav"));

        var game = director.AddComponent<ThirdPersonGame>();
        game.Configure(camera, player.GetComponent<HarborFighter>(), savedBot.GetComponent<HarborFighter>(),
            routes, cover, spawns, stage.Tracer);

        var portrait = AssetDatabase.LoadAssetAtPath<Texture2D>(operation + "Vesper Portrait.png")
                       ?? AssetDatabase.LoadAssetAtPath<Texture2D>(operation + "Vita Portrait.png");
        game.ConfigurePresentation(
            AssetDatabase.LoadAssetAtPath<Font>(operation + "Harbor Interface.ttf"),
            AssetDatabase.LoadAssetAtPath<Font>(operation + "BarlowCondensed-Bold.ttf"),
            AssetDatabase.LoadAssetAtPath<Font>(operation + "EBGaramond-Regular.ttf"),
            portrait);

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new IOException("Main scene could not be saved.");
        AssetDatabase.SaveAssets();
        Debug.Log("Harbor district saved with the rebuilt quay, waterfront and afternoon rendering.");
    }

    static NavMeshDataInstance BakeNavigation(Transform root)
    {
        var sources = new List<NavMeshBuildSource>();
        NavMeshBuilder.CollectSources(root, 1, NavMeshCollectGeometry.PhysicsColliders, 0,
            new List<NavMeshBuildMarkup>(), sources);
        var settings = NavMesh.GetSettingsByIndex(0);
        settings.agentRadius = 0.32f;
        settings.agentHeight = 1.72f;
        settings.agentClimb = 0.27f;
        var mesh = NavMeshBuilder.BuildNavMeshData(settings, sources,
            new Bounds(new Vector3(0f, 1.25f, 0f), new Vector3(62f, 7f, 65f)),
            Vector3.zero, Quaternion.identity);
        if (mesh == null) throw new InvalidOperationException("Navigation bake failed.");
        var saved = AssetDatabase.LoadAssetAtPath<NavMeshData>(Art + "Harbor Navigation.asset");
        if (saved == null)
        {
            AssetDatabase.CreateAsset(mesh, Art + "Harbor Navigation.asset");
            saved = mesh;
        }
        else
        {
            EditorUtility.CopySerialized(mesh, saved);
            Object.DestroyImmediate(mesh);
        }
        root.gameObject.AddComponent<HarborNavigation>().Configure(saved);
        return NavMesh.AddNavMeshData(saved);
    }

    static Transform[] Markers(string name, IEnumerable<Vector3> positions)
    {
        var group = new GameObject(name).transform;
        return positions.Select((position, i) =>
        {
            if (!NavMesh.SamplePosition(position, out var hit, 1.65f, NavMesh.AllAreas))
                throw new InvalidOperationException(name + " marker " + i + " is outside the navmesh at " + position);
            var marker = new GameObject((i + 1).ToString("00")).transform;
            marker.SetParent(group, false);
            marker.position = hit.position;
            return marker;
        }).ToArray();
    }

    static GameObject PlayerCharacter(GameObject model, RuntimeAnimatorController controller, District art,
        AudioClip shot, AudioClip reload)
    {
        var fighter = (GameObject)PrefabUtility.InstantiatePrefab(model);
        PrefabUtility.UnpackPrefabInstance(fighter, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        fighter.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        fighter.transform.localScale = Vector3.one;

        var rig = fighter.GetComponent<Animator>();
        if (rig == null || rig.avatar == null || !rig.avatar.isHuman)
            throw new InvalidOperationException(model.name + " is missing a humanoid avatar.");
        rig.runtimeAnimatorController = controller;
        rig.applyRootMotion = false;
        rig.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        fighter.AddComponent<HarborSoleContact>().Configure(
            AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Pier04/Boot contact.png"));

        HideShinoOriginalUniform(rig);
        AttachVesperBlenderOutfit(rig);
        ApplyVesperAnimeHeroSurfaces(rig);

        // Sleek 8-head Onee-san proportions (~1.71m height)
        fighter.transform.localScale = Vector3.one * 1.07f;
        var headBone = rig.GetBoneTransform(HumanBodyBones.Head);
        if (headBone != null) headBone.localScale = Vector3.one * 0.93f;
        var vrm = fighter.GetComponent<UniVRM10.Vrm10Instance>();
        if (vrm != null && headBone != null)
        {
            foreach (var spring in vrm.SpringBone.Springs)
            {
                var rootJoint = spring.Joints.FirstOrDefault(j => j != null);
                if (rootJoint == null || !rootJoint.name.StartsWith("HairJoint-", StringComparison.Ordinal))
                    continue;

                // The fringe follows the head; the long back locks retain visible lag.
                bool fringe = Vector3.Dot(rootJoint.transform.position - headBone.position,
                    fighter.transform.forward) > .016f;
                spring.Center = fringe ? headBone : fighter.transform;
                foreach (var joint in spring.Joints)
                {
                    if (joint == null) continue;
                    joint.m_dragForce = fringe ? .79f : .60f;
                    joint.m_stiffnessForce = fringe ? 2.95f : 1.70f;
                }
            }
        }
        var hipsBone = rig.GetBoneTransform(HumanBodyBones.Hips);
        foreach (var smr in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            smr.updateWhenOffscreen = true;
            smr.forceMatrixRecalculationPerRender = true;
            if (smr.rootBone == null || smr.rootBone.name == "Root")
                smr.rootBone = (smr.name == "Face" || smr.name == "Hair001") && headBone != null ? headBone : hipsBone;
            smr.localBounds = new Bounds(Vector3.zero, new Vector3(2.2f, 2.4f, 2.2f));
        }

        foreach (var child in fighter.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 2;

        var capsule = fighter.AddComponent<CharacterController>();
        capsule.radius = 0.35f;
        capsule.height = 1.70f;
        capsule.center = new Vector3(0f, 0.85f, 0f);
        capsule.minMoveDistance = 0f;
        capsule.stepOffset = 0.25f;
        capsule.skinWidth = 0.035f;

        var (rifle, muzzle, rightGrip, leftGrip, mag, lamp, flash, casings) = BuildVesperRifle(fighter.transform, art);

        var audio = fighter.AddComponent<AudioSource>();
        audio.spatialBlend = .12f;
        audio.rolloffMode = AudioRolloffMode.Logarithmic;
        audio.minDistance = 4f;
        audio.maxDistance = 65f;
        audio.playOnAwake = false;

        fighter.AddComponent<HarborFighter>().Configure(rig, rifle, muzzle, rightGrip, leftGrip,
            lamp, flash, audio, shot, reload, mag, casings);
        return fighter;
    }

    static void HideShinoOriginalUniform(Animator rig)
    {
        Transform root = rig.transform;
        foreach (var renderer in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (renderer.name.IndexOf("Hair", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                var emptyMesh = new Mesh { name = "Vesper Cleared Old Hair" };
                renderer.sharedMesh = emptyMesh;
                renderer.enabled = false;
                renderer.gameObject.SetActive(false);
                continue;
            }
            var materials = renderer.sharedMaterials;
            bool hasClothOrHair = Array.Exists(materials, m => m != null && (
                m.name.IndexOf("CLOTH", StringComparison.OrdinalIgnoreCase) >= 0
                || m.name.IndexOf("HAIR", StringComparison.OrdinalIgnoreCase) >= 0));
            if (!hasClothOrHair) continue;

            var mesh = Object.Instantiate(renderer.sharedMesh);
            var verts = mesh.vertices;
            var toRoot = root.worldToLocalMatrix * renderer.transform.localToWorldMatrix;

            for (int slot = 0; slot < mesh.subMeshCount; slot++)
            {
                var mat = slot < materials.Length ? materials[slot] : null;
                if (mat != null && (
                    mat.name.IndexOf("CLOTH", StringComparison.OrdinalIgnoreCase) >= 0
                    || mat.name.IndexOf("HAIR", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    mesh.SetTriangles(Array.Empty<int>(), slot, false);
                    continue;
                }
                // Trim torso/upper-arm skin covered by bodysuit & sleeves while keeping neck, collarbone, hands, and exposed thighs intact
                var tris = mesh.GetTriangles(slot);
                var kept = new List<int>(tris.Length);
                for (int i = 0; i < tris.Length; i += 3)
                {
                    Vector3 p = (toRoot.MultiplyPoint3x4(verts[tris[i]])
                               + toRoot.MultiplyPoint3x4(verts[tris[i + 1]])
                               + toRoot.MultiplyPoint3x4(verts[tris[i + 2]])) / 3f;
                    bool inCoveredSleeve = p.y > 1.15f && Mathf.Abs(p.x) > 0.145f && Mathf.Abs(p.x) < 0.375f;
                    bool inCoveredTorso = p.y > 0.76f && p.y < 1.33f && Mathf.Abs(p.x) < 0.168f
                        && !(p.z > 0.025f && p.y > 1.24f && Mathf.Abs(p.x) < 0.055f);
                    bool inBoot = p.y < 0.155f;
                    bool inBackScalp = p.y > 1.435f && p.z < 0.025f;
                    if (!inCoveredSleeve && !inCoveredTorso && !inBoot && !inBackScalp)
                    {
                        kept.Add(tris[i]);
                        kept.Add(tris[i + 1]);
                        kept.Add(tris[i + 2]);
                    }
                }
                mesh.SetTriangles(kept, slot, false);
            }
            mesh.name = "Vesper Retained Skin";
            AssetDatabase.CreateAsset(mesh, VesperRoot + "Vesper_BodySkin.asset");
            renderer.sharedMesh = mesh;
        }
    }

    static void AttachVesperBlenderOutfit(Animator rig)
    {
        const string meshDir = VesperRoot + "Meshes/";
        Directory.CreateDirectory(meshDir);
        var outfitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(VesperRoot + "VesperOutfit.glb");
        if (outfitPrefab == null) throw new InvalidOperationException("Missing VesperOutfit.glb");

        var outfitInstance = (GameObject)PrefabUtility.InstantiatePrefab(outfitPrefab);
        PrefabUtility.UnpackPrefabInstance(outfitInstance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        outfitInstance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        outfitInstance.transform.localScale = Vector3.one;

        var boneMap = new Dictionary<string, Transform>(StringComparer.Ordinal);
        foreach (var t in rig.GetComponentsInChildren<Transform>(true))
            if (!boneMap.ContainsKey(t.name)) boneMap[t.name] = t;

        // Detect 180-degree Y facing difference between VRM1 Shino and raw GLB outfit
        var shinoToe = rig.GetBoneTransform(HumanBodyBones.LeftToes);
        var shinoFoot = rig.GetBoneTransform(HumanBodyBones.LeftFoot);
        Transform outToe = null, outFoot = null;
        foreach (var t in outfitInstance.GetComponentsInChildren<Transform>(true))
        {
            if (shinoToe != null && t.name == shinoToe.name) outToe = t;
            if (shinoFoot != null && t.name == shinoFoot.name) outFoot = t;
        }
        if (shinoToe != null && shinoFoot != null && outToe != null && outFoot != null)
        {
            Vector3 f1 = (shinoToe.position - shinoFoot.position).normalized;
            Vector3 f2 = (outToe.position - outFoot.position).normalized;
            if (Vector3.Dot(f1, f2) < 0f)
                outfitInstance.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        }

        var hips = rig.GetBoneTransform(HumanBodyBones.Hips);
        var renderers = outfitInstance.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToList();
        int idx = 0;
        foreach (var smr in renderers)
        {
            var srcBones = smr.bones;
            var mapped = new Transform[srcBones.Length];
            for (int i = 0; i < srcBones.Length; i++)
            {
                string bName = srcBones[i] != null ? srcBones[i].name : "";
                mapped[i] = boneMap.TryGetValue(bName, out var found) ? found : hips;
            }

            // Bake smr transform into rig local space & recompute bindposes against Shino's live skeleton
            var mesh = Object.Instantiate(smr.sharedMesh);
            Matrix4x4 bake = rig.transform.worldToLocalMatrix * smr.transform.localToWorldMatrix;
            var verts = mesh.vertices;
            var norms = mesh.normals;
            var tangs = mesh.tangents;
            for (int v = 0; v < verts.Length; v++)
            {
                verts[v] = bake.MultiplyPoint3x4(verts[v]);
                if (norms != null && v < norms.Length) norms[v] = bake.MultiplyVector(norms[v]).normalized;
                if (tangs != null && v < tangs.Length)
                {
                    Vector3 tv = bake.MultiplyVector(new Vector3(tangs[v].x, tangs[v].y, tangs[v].z)).normalized;
                    tangs[v] = new Vector4(tv.x, tv.y, tv.z, tangs[v].w);
                }
            }
            mesh.vertices = verts;
            if (norms != null && norms.Length == verts.Length) mesh.normals = norms;
            if (tangs != null && tangs.Length == verts.Length) mesh.tangents = tangs;

            var bps = new Matrix4x4[mapped.Length];
            for (int i = 0; i < mapped.Length; i++)
                bps[i] = mapped[i].worldToLocalMatrix * rig.transform.localToWorldMatrix;
            mesh.bindposes = bps;
            mesh.RecalculateBounds();
            mesh.name = "Vesper_OutfitMesh_" + idx;
            AssetDatabase.CreateAsset(mesh, meshDir + mesh.name + ".asset");

            smr.sharedMesh = mesh;
            smr.bones = mapped;
            smr.rootBone = hips;
            smr.updateWhenOffscreen = true;
            smr.localBounds = new Bounds(new Vector3(0f, 0.85f, 0f), new Vector3(1.8f, 2.1f, 1.8f));
            smr.transform.SetParent(rig.transform, false);
            smr.transform.localPosition = Vector3.zero;
            smr.transform.localRotation = Quaternion.identity;
            smr.transform.localScale = Vector3.one;
            idx++;
        }
        Object.DestroyImmediate(outfitInstance);
        Debug.Log("Attached " + idx + " sculpted Vesper outfit SkinnedMeshRenderers.");
    }

    static void ApplyVesperAnimeHeroSurfaces(Animator rig)
    {
        const string matDir = VesperRoot + "Materials/";
        Directory.CreateDirectory(matDir);

        var heroShader = Shader.Find("GirlShooter/AnimeHero");
        var faceTex = AssetDatabase.LoadAssetAtPath<Texture2D>(VesperRoot + "Textures/Vesper_Face.png");
        var irisTex = AssetDatabase.LoadAssetAtPath<Texture2D>(VesperRoot + "Textures/Vesper_EyeIris.png");
        var hairTex = AssetDatabase.LoadAssetAtPath<Texture2D>(VesperRoot + "Textures/Vesper_Hair.png");
        var hairNrm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Characters/Shino/Shino.Textures/F00_000_Hair_00_nml.normal.png");
        var hairNrmImp = AssetImporter.GetAtPath("Assets/Characters/Shino/Shino.Textures/F00_000_Hair_00_nml.normal.png") as TextureImporter;
        if (hairNrmImp != null && hairNrmImp.textureType != TextureImporterType.NormalMap)
        {
            hairNrmImp.textureType = TextureImporterType.NormalMap;
            hairNrmImp.SaveAndReimport();
            hairNrm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Characters/Shino/Shino.Textures/F00_000_Hair_00_nml.normal.png");
        }
        var bodyTex = AssetDatabase.LoadAssetAtPath<Texture2D>(VesperRoot + "Textures/Vesper_Body.png");
        var fabricTex = AssetDatabase.LoadAssetAtPath<Texture2D>(VesperRoot + "Textures/Vesper_Outfit_Albedo.png");
        var sneakerTex = AssetDatabase.LoadAssetAtPath<Texture2D>(VesperRoot + "Textures/Vesper_Sneaker.png");
        var fabricNrm = AssetDatabase.LoadAssetAtPath<Texture2D>(VesperRoot + "Textures/Vesper_Outfit_Normal.png");
        var lightMapTex = AssetDatabase.LoadAssetAtPath<Texture2D>(VesperRoot + "Textures/Vesper_Outfit_LightMap.png");
        var faceSdfTex = AssetDatabase.LoadAssetAtPath<Texture2D>(VesperRoot + "Textures/Vesper_FaceSDF.png");
        var rampTex = AssetDatabase.LoadAssetAtPath<Texture2D>(VesperRoot + "Textures/Vesper_ToonRamp.png");

        var nrmImp = AssetImporter.GetAtPath(VesperRoot + "Textures/Vesper_Outfit_Normal.png") as TextureImporter;
        if (nrmImp != null && nrmImp.textureType != TextureImporterType.NormalMap)
        {
            nrmImp.textureType = TextureImporterType.NormalMap;
            nrmImp.SaveAndReimport();
            fabricNrm = AssetDatabase.LoadAssetAtPath<Texture2D>(VesperRoot + "Textures/Vesper_Outfit_Normal.png");
        }
        var sdfImp = AssetImporter.GetAtPath(VesperRoot + "Textures/Vesper_FaceSDF.png") as TextureImporter;
        if (sdfImp != null && (sdfImp.sRGBTexture || sdfImp.wrapMode != TextureWrapMode.Clamp))
        {
            sdfImp.sRGBTexture = false;
            sdfImp.wrapMode = TextureWrapMode.Clamp;
            sdfImp.SaveAndReimport();
            faceSdfTex = AssetDatabase.LoadAssetAtPath<Texture2D>(VesperRoot + "Textures/Vesper_FaceSDF.png");
        }
        var lmImp = AssetImporter.GetAtPath(VesperRoot + "Textures/Vesper_Outfit_LightMap.png") as TextureImporter;
        if (lmImp != null && lmImp.sRGBTexture)
        {
            lmImp.sRGBTexture = false;
            lmImp.SaveAndReimport();
            lightMapTex = AssetDatabase.LoadAssetAtPath<Texture2D>(VesperRoot + "Textures/Vesper_Outfit_LightMap.png");
        }
        var rampImp = AssetImporter.GetAtPath(VesperRoot + "Textures/Vesper_ToonRamp.png") as TextureImporter;
        if (rampImp != null && (rampImp.wrapMode != TextureWrapMode.Clamp || rampImp.filterMode != FilterMode.Bilinear))
        {
            rampImp.wrapMode = TextureWrapMode.Clamp;
            rampImp.filterMode = FilterMode.Bilinear;
            rampImp.SaveAndReimport();
            rampTex = AssetDatabase.LoadAssetAtPath<Texture2D>(VesperRoot + "Textures/Vesper_ToonRamp.png");
        }

        Material MakeHeroMat(string fileName, int mode, Texture mainTex, Texture bump, Color baseCol,
            Color shadeCol, float smooth, float metal, float rimStr, Color rimCol,
            float outlineW = 0.0014f, float cutoff = 0.35f, float cull = 2f,
            Color emission = default, float emissionStr = 0f,
            bool useRamp = true, bool useLightMap = false, bool useVertexAO = false, bool useFaceSdf = false)
        {
            string p = matDir + fileName + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (mat == null)
            {
                mat = new Material(heroShader) { name = fileName };
                AssetDatabase.CreateAsset(mat, p);
            }
            mat.shader = heroShader;
            mat.SetFloat("_Mode", mode);
            mat.SetTexture("_MainTex", mainTex != null ? mainTex : Texture2D.whiteTexture);
            mat.SetTexture("_BumpMap", bump);
            bool tiledCloth = mainTex != null && mainTex.name.Contains("Vesper_Outfit_Albedo");
            mat.mainTextureScale = tiledCloth ? new Vector2(6f, 6f) : Vector2.one;
            mat.SetFloat("_BumpScale", bump != null ? (tiledCloth ? 0.18f : 0.45f) : 0f);
            mat.SetColor("_Color", baseCol);
            mat.SetColor("_ShadeColor", shadeCol);
            mat.SetColor("_MidColor", Color.Lerp(shadeCol, Color.white, 0.58f));
            mat.SetFloat("_ShadeThreshold", mode == 0 ? -0.05f : 0.05f);
            mat.SetFloat("_ShadeSoftness", mode == 0 ? 0.18f : 0.09f);
            mat.SetFloat("_Smoothness", smooth);
            mat.SetFloat("_Metallic", metal);
            mat.SetColor("_SpecularColor", new Color(1.0f, 0.96f, 0.88f));
            mat.SetColor("_RimColor", rimCol);
            mat.SetFloat("_RimPower", mode == 1 ? 3.2f : 3.6f);
            mat.SetFloat("_RimStrength", rimStr);
            mat.SetColor("_OutlineColor", new Color(0.14f, 0.12f, 0.22f, 1f));
            mat.SetFloat("_OutlineWidth", outlineW);
            mat.SetFloat("_Cutoff", cutoff);
            mat.SetFloat("_CullMode", cull);
            mat.SetColor("_EmissionColor", emission);
            mat.SetFloat("_EmissionStrength", emissionStr);
            mat.SetTexture("_RampTex", rampTex != null ? rampTex : Texture2D.whiteTexture);
            mat.SetFloat("_UseRampMap", (useRamp && rampTex != null) ? 1f : 0f);
            mat.SetTexture("_LightMap", (useLightMap && lightMapTex != null) ? lightMapTex : Texture2D.whiteTexture);
            mat.SetFloat("_UseLightMap", (useLightMap && lightMapTex != null) ? 1f : 0f);
            mat.SetFloat("_UseVertexAO", useVertexAO ? 1f : 0f);
            mat.SetTexture("_FaceSDFTex", (useFaceSdf && faceSdfTex != null) ? faceSdfTex : null);
            mat.SetFloat("_UseFaceSDF", (useFaceSdf && faceSdfTex != null) ? 1f : 0f);
            Vector3 rigF = rig.transform.forward;
            Vector3 rigR = rig.transform.right;
            mat.SetVector("_HeadForward", new Vector4(rigF.x, rigF.y, rigF.z, 0f));
            mat.SetVector("_HeadRight", new Vector4(rigR.x, rigR.y, rigR.z, 0f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        var rimSun = new Color(1.00f, 0.91f, 0.76f, 1f);

        foreach (var smr in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var slots = smr.sharedMaterials;
            for (int i = 0; i < slots.Length; i++)
            {
                var src = slots[i];
                if (src == null) continue;
                string n = src.name;

                if (n.Contains("Face_00_SKIN"))
                {
                    slots[i] = MakeHeroMat("Vesper_Face", 0, faceTex, src.GetTexture("_BumpMap"),
                        new Color(1.00f, 0.95f, 0.93f), new Color(0.78f, 0.66f, 0.74f), 0.14f, 0f, 0.45f, rimSun, 0.0004f, 0.4f,
                        2f, default, 0f, useRamp: true, useLightMap: false, useVertexAO: false, useFaceSdf: true);
                }
                else if (n.Contains("Body_00_SKIN"))
                {
                    slots[i] = MakeHeroMat("Vesper_Body", 3, bodyTex, src.GetTexture("_BumpMap"),
                        new Color(0.98f, 0.93f, 0.91f), new Color(0.76f, 0.64f, 0.72f), 0.38f, 0f, 0.68f, rimSun, 0.0007f, 0.4f,
                        2f, default, 0f, useRamp: true, useLightMap: false, useVertexAO: false);
                }
                else if (n.Contains("EyeIris"))
                {
                    slots[i] = MakeHeroMat("Vesper_EyeIris", 0, irisTex, null,
                        Color.white, new Color(0.84f, 0.80f, 0.90f), 0.78f, 0f, 0.14f, Color.white, 0f, 0.35f, 2f,
                        new Color(0.62f, 0.34f, 0.08f), 0.22f, useRamp: false, useLightMap: false, useVertexAO: false);
                }
                else if (n.Contains("EyeHighlight") || n.Contains("EyeExtra"))
                {
                    slots[i] = MakeHeroMat("Vesper_" + n, 0, src.mainTexture, null,
                        Color.white, Color.white, 0.2f, 0f, 0f, Color.white, 0f, 0.32f, 0f,
                        Color.white, 0.75f, useRamp: false, useLightMap: false, useVertexAO: false);
                }
                else if (n.Contains("EyeWhite"))
                {
                    slots[i] = MakeHeroMat("Vesper_EyeWhite", 0, src.mainTexture, null,
                        new Color(0.96f, 0.96f, 0.99f), new Color(0.78f, 0.80f, 0.88f), 0.2f, 0f, 0f, Color.white, 0f, 0.2f,
                        2f, default, 0f, useRamp: false, useLightMap: false, useVertexAO: false);
                }
                else if (n.Contains("FaceBrow") || n.Contains("FaceEyeline") || n.Contains("FaceEyelash") || n.Contains("FaceMouth"))
                {
                    slots[i] = MakeHeroMat("Vesper_" + n, 0, src.mainTexture, null,
                        src.HasProperty("_Color") ? src.color : Color.white,
                        new Color(0.62f, 0.56f, 0.64f), 0.1f, 0f, 0f, Color.white, 0f, 0.32f, 0f,
                        default, 0f, useRamp: false, useLightMap: false, useVertexAO: false);
                }
                else if (n.Contains("Mat_VesperHair") || n.Contains("HAIR") || n.Contains("HairBack"))
                {
                    slots[i] = MakeHeroMat("Vesper_Hair", 1, hairTex, hairNrm,
                        new Color(0.96f, 0.98f, 1.00f), new Color(0.20f, 0.25f, 0.46f), 0.76f, 0.02f, 0.42f, rimSun, 0.00012f, 0.28f, 0f,
                        default, 0f, useRamp: true, useLightMap: false, useVertexAO: true);
                    slots[i].SetFloat("_BumpScale", hairNrm != null ? 0.30f : 0f);
                    slots[i].SetColor("_SpecularColor", new Color(0.84f, 0.94f, 1.0f));
                    slots[i].SetColor("_OutlineColor", new Color(0.08f, 0.10f, 0.18f, 1f));
                }
                else if (n.Contains("Mat_Bodysuit"))
                {
                    slots[i] = MakeHeroMat("Vesper_Mat_Bodysuit", 2, fabricTex, fabricNrm,
                        new Color(0.11f, 0.13f, 0.18f), new Color(0.24f, 0.30f, 0.44f), 0.46f, 0.08f, 0.58f, rimSun, 0.0008f, 0.1f, 0f,
                        default, 0f, useRamp: true, useLightMap: true, useVertexAO: true);
                }
                else if (n.Contains("Mat_FieldCanvas"))
                {
                    slots[i] = MakeHeroMat("Vesper_FieldCanvas", 2, fabricTex, fabricNrm,
                        new Color(0.93f, 0.92f, 0.89f), new Color(0.58f, 0.62f, 0.74f), 0.28f, 0.02f, 0.45f, rimSun, 0.0008f, 0.35f, 2f,
                        default, 0f, useRamp: true, useLightMap: true, useVertexAO: true);
                }
                else if (n.Contains("Mat_CoatOuter"))
                {
                    slots[i] = MakeHeroMat("Vesper_Mat_CoatOuter", 2, fabricTex, fabricNrm,
                        new Color(0.16f, 0.20f, 0.27f), new Color(0.24f, 0.30f, 0.42f), 0.36f, 0.04f, 0.54f, rimSun, 0.0008f, 0.1f, 0f,
                        default, 0f, useRamp: true, useLightMap: true, useVertexAO: true);
                }
                else if (n.Contains("Mat_CoatTrim"))
                {
                    slots[i] = MakeHeroMat("Vesper_Mat_CoatTrim", 2, Texture2D.whiteTexture, null,
                        new Color(0.88f, 0.92f, 0.96f), new Color(0.48f, 0.55f, 0.68f), 0.86f, 0.88f, 0.64f, Color.white, 0.0006f, 0.1f, 2f,
                        default, 0f, useRamp: true, useLightMap: false, useVertexAO: true);
                }
                else if (n.Contains("Mat_Leather"))
                {
                    slots[i] = MakeHeroMat("Vesper_Mat_Leather", 2, Texture2D.whiteTexture, fabricNrm,
                        new Color(0.08f, 0.085f, 0.105f), new Color(0.26f, 0.30f, 0.40f), 0.62f, 0.12f, 0.60f, rimSun, 0.0008f, 0.1f, 2f,
                        default, 0f, useRamp: true, useLightMap: false, useVertexAO: true);
                }
                else if (n.Contains("Mat_CrimsonAccent"))
                {
                    slots[i] = MakeHeroMat("Vesper_Mat_Crimson", 2, fabricTex, fabricNrm,
                        new Color(0.94f, 0.30f, 0.16f), new Color(0.46f, 0.16f, 0.14f), 0.48f, 0.10f, 0.56f, rimSun, 0.0008f, 0.1f, 2f,
                        default, 0f, useRamp: true, useLightMap: true, useVertexAO: true);
                }
                else if (n.Contains("Mat_SoleWhite"))
                {
                    slots[i] = MakeHeroMat("Vesper_Mat_SoleWhite", 2, Texture2D.whiteTexture, null,
                        new Color(0.93f, 0.92f, 0.89f), new Color(0.56f, 0.60f, 0.70f), 0.34f, 0.02f, 0.45f, rimSun, 0.0007f, 0.1f, 2f,
                        default, 0f, useRamp: true, useLightMap: false, useVertexAO: true);
                }
                else if (n.Contains("Mat_ZZZSneaker"))
                {
                    slots[i] = MakeHeroMat("Vesper_Mat_Sneaker", 2, sneakerTex, fabricNrm,
                        Color.white, new Color(0.42f, 0.46f, 0.58f), 0.42f, 0.06f, 0.50f, rimSun, 0.0005f, 0.1f, 2f,
                        default, 0f, useRamp: true, useLightMap: false, useVertexAO: true);
                    slots[i].SetFloat("_BumpScale", fabricNrm != null ? 0.12f : 0f);
                    slots[i].mainTextureScale = Vector2.one;
                }
                else if (n.Contains("Mat_EmissiveCyan"))
                {
                    slots[i] = MakeHeroMat("Vesper_Mat_EmissiveCyan", 2, Texture2D.whiteTexture, null,
                        new Color(0.55f, 0.82f, 0.98f), new Color(0.32f, 0.46f, 0.62f), 0.78f, 0.25f, 0.50f, rimSun, 0f, 0.1f, 2f,
                        new Color(0.48f, 0.86f, 1.00f), 2.1f, useRamp: false, useLightMap: false, useVertexAO: false);
                }
            }
            smr.sharedMaterials = slots;
        }
    }

    static (Transform rifle, Transform muzzle, Transform right, Transform left, Transform mag,
        Light lamp, ParticleSystem flash, ParticleSystem casings) BuildVesperRifle(Transform parent, District art)
    {
        var riflePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Weapons/HBR30X_Nocturne.glb");
        if (riflePrefab == null) throw new InvalidOperationException("Missing HBR30X_Nocturne.glb");

        var rifle = NewGroup("HBR-30X Nocturne", parent, new Vector3(0.17f, 1.29f, 0.25f));
        var model = (GameObject)PrefabUtility.InstantiatePrefab(riflePrefab);
        model.name = "Nocturne Geometry";
        model.transform.SetParent(rifle, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;

        Material dark = art.Material("Gun graphite", "#2B3036", .54f, .76f);
        Material metal = art.Material("Gun steel", "#8D9AA4", .66f, .86f);
        Material polymer = art.Material("Gun ivory polymer", "#DAD6CA", .40f, .04f);
        Material rubber = art.Material("Gun grip rubber", "#282A2B", .18f);
        Material gold = art.Material("Gun gold trim", "#D4A44C", .68f, .85f);
        Material cyan = art.Practical("Gun neon cyan", "#66EEFF", 1.8f);

        foreach (var ren in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mats = ren.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                string mn = mats[i].name;
                if (mn.Contains("Graphite")) mats[i] = dark;
                else if (mn.Contains("Steel")) mats[i] = metal;
                else if (mn.Contains("Ivory")) mats[i] = polymer;
                else if (mn.Contains("Rubber")) mats[i] = rubber;
                else if (mn.Contains("Gold")) mats[i] = gold;
                else if (mn.Contains("Cyan")) mats[i] = cyan;
            }
            ren.sharedMaterials = mats;
        }

        Transform mag = null;
        foreach (var t in model.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Magazine") { mag = t; break; }
        }
        if (mag == null) mag = model.transform;

        var muzzle = NewGroup("Muzzle", rifle, new Vector3(0f, 0.010f, 0.535f));
        var lamp = muzzle.gameObject.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = new Color(1f, .80f, .54f);
        lamp.range = 1.65f;
        lamp.intensity = 1.6f;
        lamp.enabled = false;

        var flash = muzzle.gameObject.AddComponent<ParticleSystem>();
        var main = flash.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = 0.055f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.145f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, .93f, .73f),
            new Color(1.0f, 0.76f, 0.35f));
        var emission = flash.emission;
        emission.enabled = false;
        var shape = flash.shape;
        shape.angle = 18f;
        shape.radius = 0.025f;
        string flashPath = Art + "Pier04/Emitter petal.mat";
        var petal = AssetDatabase.LoadAssetAtPath<Material>(flashPath);
        if (petal == null)
        {
            petal = new Material(art.Tracer);
            AssetDatabase.CreateAsset(petal, flashPath);
        }
        petal.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Pier04/Emitter petal.png");
        EditorUtility.SetDirty(petal);
        flash.GetComponent<ParticleSystemRenderer>().sharedMaterial = petal;

        // Flying brass casing ejector at receiver right port
        var ejectPort = NewGroup("Shell Eject Port", rifle, new Vector3(0.028f, 0.020f, 0.095f));
        ejectPort.localRotation = Quaternion.Euler(-22f, 75f, 0f);
        var casings = ejectPort.gameObject.AddComponent<ParticleSystem>();
        var cMain = casings.main;
        cMain.playOnAwake = false;
        cMain.loop = false;
        cMain.startLifetime = 0.45f;
        cMain.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 2.8f);
        cMain.startSize = 0.016f;
        cMain.startColor = new Color(0.95f, 0.78f, 0.35f);
        cMain.gravityModifier = 1.4f;
        cMain.simulationSpace = ParticleSystemSimulationSpace.World;
        var cEmit = casings.emission;
        cEmit.enabled = false;
        var cShape = casings.shape;
        cShape.angle = 10f;
        cShape.radius = 0.005f;
        casings.GetComponent<ParticleSystemRenderer>().sharedMaterial = art.Tracer;

        var right = NewGroup("Trigger wrist", rifle, new Vector3(.031f, -.100f, -.079f));
        right.localRotation = Quaternion.Euler(-27f, -8f, 11f);
        var left = NewGroup("Support wrist", rifle, new Vector3(-.0219f, -.0784f, .1759f));
        left.localRotation = Quaternion.Euler(-14.6f, -11f, 1.1f);

        return (rifle, muzzle, right, left, mag, lamp, flash, casings);
    }

    static Mesh RoundedWeaponShell()
    {
        const string path = Art + "HBR rounded casing.asset";
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (saved != null) return saved;
        Vector2[] section = {
            new Vector2(-.36f,-.5f),new Vector2(.36f,-.5f),new Vector2(.50f,-.32f),new Vector2(.50f,.32f),
            new Vector2(.36f,.50f),new Vector2(-.36f,.50f),new Vector2(-.50f,.32f),new Vector2(-.50f,-.32f)
        };
        var vertices = new List<Vector3>();
        var indices = new List<int>();
        Vector3 Point(int index, float radius, float z)
        {
            Vector2 position = section[index] * radius;
            return new Vector3(position.x, position.y, z);
        }

        for (int ring = 0; ring < 3; ring++)
        {
            float zA = ring == 0 ? -.5f : ring == 1 ? -.473f : .473f;
            float zB = ring == 0 ? -.473f : ring == 1 ? .473f : .5f;
            for (int i = 0; i < section.Length; i++)
            {
                int next = (i + 1) % section.Length;
                int start = vertices.Count;
                vertices.Add(Point(i, ring == 0 ? .87f : 1f, zA));
                vertices.Add(Point(next, ring == 0 ? .87f : 1f, zA));
                vertices.Add(Point(next, ring == 2 ? .87f : 1f, zB));
                vertices.Add(Point(i, ring == 2 ? .87f : 1f, zB));
                indices.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }
        }

        foreach (int side in new[] { -1, 1 })
        {
            int start = vertices.Count;
            vertices.Add(Vector3.forward * side * .5f);
            for (int i = 0; i < section.Length; i++) vertices.Add(Point(i, .87f, side * .5f));
            for (int i = 0; i < section.Length; i++)
            {
                int a = start + i + 1, b = start + (i + 1) % section.Length + 1;
                indices.AddRange(side > 0 ? new[] { start, a, b } : new[] { start, b, a });
            }
        }
        var mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    static Transform NewGroup(string name, Transform parent, Vector3 position)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        return go.transform;
    }

    static Transform Box(Transform parent, string name, Vector3 pos, Vector3 size, Material material, bool solid = false)
        => Primitive(parent, PrimitiveType.Cube, name, pos, size, material, solid);

    static Transform Cylinder(Transform parent, string name, Vector3 pos, float diameter, float height,
        Material material, Quaternion rotation, bool solid = false)
    {
        var cylinder = Primitive(parent, PrimitiveType.Cylinder, name, pos,
            new Vector3(diameter, height * 0.5f, diameter), material, solid);
        cylinder.localRotation = rotation;
        return cylinder;
    }

    static Transform Primitive(Transform parent, PrimitiveType kind, string name, Vector3 pos, Vector3 size,
        Material material, bool solid = false)
    {
        var piece = GameObject.CreatePrimitive(kind);
        piece.name = name;
        piece.transform.SetParent(parent, false);
        piece.transform.localPosition = pos;
        piece.transform.localScale = size;
        piece.GetComponent<MeshRenderer>().sharedMaterial = material;
        if (!solid) Object.DestroyImmediate(piece.GetComponent<Collider>());
        if (parent != null) piece.layer = parent.gameObject.layer;
        return piece.transform;
    }
}
