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

    [MenuItem("GirlShooter/Rebuild Harbor District")]
    public static void Build()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var locomotion = Locomotion();
        var hero = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Harbor/Vita.vrm");
        if (hero == null) throw new InvalidOperationException("Humanoid player model import failed.");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var stage = new District();
        stage.Build();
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
        var player = PlayerCharacter(hero, locomotion, stage, gunshot, reload);
        player.name = "Vita · Harbor Range";
        player.transform.SetPositionAndRotation(new Vector3(-.55f, .021f, -20.14f), Quaternion.Euler(0f, 3.5f, 0f));
        var bot = MechanicalHound(stage, gunshot, reload);
        var savedBot = PrefabUtility.SaveAsPrefabAsset(bot, Art + "Kite-04 Patrol Automat.prefab");
        Object.DestroyImmediate(bot);

        var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
        var camera = cameraObject.AddComponent<Camera>();
        cameraObject.AddComponent<AudioListener>();
        cameraObject.AddComponent<HarborRoadReflection>();
        cameraObject.AddComponent<HarborGrade>().Configure(Shader.Find("Hidden/GirlShooter/HarborGrade"),
            Shader.Find("Hidden/GirlShooter/HarborLightShafts"), Shader.Find("Hidden/GirlShooter/HarborLampDepth"),
            stage.AtmosphereLights.ToArray());
        camera.clearFlags = CameraClearFlags.Skybox;
        camera.allowHDR = true;
        camera.allowMSAA = true;
        camera.fieldOfView = 60f;
        camera.farClipPlane = 200f;
        camera.transform.SetPositionAndRotation(new Vector3(1.6f, 1.76f, -27f), Quaternion.Euler(0f, 7f, 0f));

        const string operation = Art + "Operation/";
        var director = new GameObject("Harbor Shooting Range");
        var sound = director.AddComponent<HarborSound>();
        sound.Configure(AssetDatabase.LoadAssetAtPath<AudioClip>(operation + "Breakwater Ambience.wav"),
            AssetDatabase.LoadAssetAtPath<AudioClip>(operation + "Breakwater Tension.wav"));
        var game = director.AddComponent<ThirdPersonGame>();
        game.Configure(camera, player.GetComponent<HarborFighter>(), savedBot.GetComponent<HarborFighter>(),
            routes, cover, spawns, stage.Tracer);
        game.ConfigurePresentation(AssetDatabase.LoadAssetAtPath<Font>(operation + "Harbor Interface.ttf"),
            AssetDatabase.LoadAssetAtPath<Font>(operation + "Harbor Title.ttf"),
            AssetDatabase.LoadAssetAtPath<Font>(operation + "EBGaramond-Regular.ttf"),
            AssetDatabase.LoadAssetAtPath<Texture2D>(operation + "Vita Portrait.png"));
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new IOException("Main scene could not be saved.");
        AssetDatabase.SaveAssets();
        Debug.Log("Harbor District built. Player avatar, mechanical opponent and navigation saved.");
    }

    static NavMeshDataInstance BakeNavigation(Transform root)
    {
        var sources = new List<NavMeshBuildSource>();
        NavMeshBuilder.CollectSources(root, 1, NavMeshCollectGeometry.PhysicsColliders, 0,
            new List<NavMeshBuildMarkup>(), sources);
        var settings = NavMesh.GetSettingsByIndex(0);
        settings.agentRadius = 0.32f;
        settings.agentHeight = 1.66f;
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

    static AnimatorController Locomotion()
    {
        string path = Art + "Rifle Locomotion.controller";
        var old = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (old != null) return old;

        AnimationClip Clip(string suffix)
        {
            string source = "Assets/UnityChan/Animations/unitychan_" + suffix + ".fbx";
            return AssetDatabase.LoadAllAssetsAtPath(source).OfType<AnimationClip>()
                .First(clip => !clip.name.StartsWith("__", StringComparison.Ordinal));
        }

        var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        controller.AddParameter("Side", AnimatorControllerParameterType.Float);
        controller.AddParameter("Forward", AnimatorControllerParameterType.Float);
        controller.AddParameter("Crouched", AnimatorControllerParameterType.Float);
        var layers = controller.layers;
        layers[0].iKPass = true;
        controller.layers = layers;

        var state = layers[0].stateMachine.AddState("Rifle locomotion");
        var blend = new BlendTree { name = "Directional movement", blendType = BlendTreeType.FreeformCartesian2D,
            blendParameter = "Side", blendParameterY = "Forward", useAutomaticThresholds = false };
        AssetDatabase.AddObjectToAsset(blend, controller);
        state.motion = blend;
        blend.AddChild(Clip("WAIT00"), Vector2.zero);
        blend.AddChild(Clip("WALK00_F"), new Vector2(0f, 0.42f));
        blend.AddChild(Clip("RUN00_F"), new Vector2(0f, 1f));
        blend.AddChild(Clip("WALK00_B"), new Vector2(0f, -1f));
        blend.AddChild(Clip("WALK00_L"), new Vector2(-0.46f, 0f));
        blend.AddChild(Clip("WALK00_R"), new Vector2(0.46f, 0f));
        blend.AddChild(Clip("RUN00_L"), new Vector2(-1f, 0f));
        blend.AddChild(Clip("RUN00_R"), new Vector2(1f, 0f));
        layers[0].stateMachine.defaultState = state;
        EditorUtility.SetDirty(controller);
        return controller;
    }

    static GameObject PlayerCharacter(GameObject model, RuntimeAnimatorController controller, District art,
        AudioClip shot, AudioClip reload)
    {
        var fighter = (GameObject)PrefabUtility.InstantiatePrefab(model);
        PrefabUtility.UnpackPrefabInstance(fighter, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        var rig = fighter.GetComponent<Animator>();
        if (rig == null || rig.avatar == null || !rig.avatar.isHuman)
            throw new InvalidOperationException(model.name + " is missing a humanoid avatar.");
        rig.runtimeAnimatorController = controller;
        rig.applyRootMotion = false;
        rig.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        OutfitPatrolAvatar(rig, art);
        SetPlayerSurfaces(rig);
        foreach (var child in fighter.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 2;
        var capsule = fighter.AddComponent<CharacterController>();
        capsule.radius = 0.28f;
        capsule.height = 1.64f;
        capsule.center = new Vector3(0f, 0.82f, 0f);
        capsule.minMoveDistance = 0f;
        capsule.stepOffset = 0.25f;
        capsule.skinWidth = 0.035f;
        var rifle = NewGroup("HBR-30", fighter.transform, new Vector3(0.17f, 1.29f, 0.25f));
        Material dark = art.Material("Gun graphite", "#23333D", 0.44f, 0.47f);
        Material metal = art.Material("Gun steel", "#52626F", 0.48f, 0.55f);
        Material polymer = art.Material("Gun ivory polymer", "#B8B6A2", 0.24f);
        Material accent = art.Material("Gun accent", "#E68D58", .33f);
        void Part(string name, Vector3 p, Vector3 s, Material material, float tilt = 0f)
        {
            var part = Box(rifle, name, p, s, material);
            part.localRotation = Quaternion.Euler(tilt, 0f, 0f);
        }

        var shell = RoundedWeaponShell();
        void Housing(string name, Vector3 at, Vector3 size, Material surface)
        {
            var group = NewGroup(name, rifle, at);
            group.localScale = size;
            group.gameObject.AddComponent<MeshFilter>().sharedMesh = shell;
            group.gameObject.AddComponent<MeshRenderer>().sharedMaterial = surface;
        }

        Housing("Chamfered graphite receiver", new Vector3(0f, 0f, .074f), new Vector3(.059f,.074f,.27f), dark);
        Housing("Rounded ivory outer casing", new Vector3(0f,.017f,.08f),new Vector3(.063f,.038f,.25f),polymer);
        Housing("Shaped fore-end", new Vector3(0f,0f,.285f),new Vector3(.056f,.057f,.172f),metal);
        Housing("Dark fore-end cap", new Vector3(0f,0f,.358f),new Vector3(.058f,.060f,.025f),dark);
        for (int side = -1; side <= 1; side += 2)
        {
            Housing("Machined side insert",new Vector3(side*.0301f,-.012f,.265f),
                new Vector3(.014f,.024f,.147f), dark);
            for (int i=0;i<5;i++)
                Part("Recessed casing accent",new Vector3(side*.038f,-.010f,.209f+i*.026f),
                    new Vector3(.0029f,.0095f,.0145f),metal,-8f);
        }
        Part("Grip", new Vector3(0f, -0.063f, -0.025f), new Vector3(0.034f, 0.095f, 0.043f), dark, -22f);
        Part("Stock stem", new Vector3(0f, -0.004f, -0.111f), new Vector3(0.033f, 0.034f, 0.102f), metal);
        Part("Stock cheek rest", new Vector3(-0.009f, 0.002f, -0.143f), new Vector3(0.035f, 0.039f, 0.050f), polymer);
        Part("Butt pad", new Vector3(-0.006f, -0.007f, -0.171f), new Vector3(0.038f, 0.066f, 0.021f), dark);
        Part("Guard", new Vector3(0f, -0.063f, 0.025f), new Vector3(0.024f, 0.009f, 0.069f), metal);
        Part("Support rail", new Vector3(0f, -0.049f, 0.177f), new Vector3(0.043f, 0.023f, 0.075f), dark);
        Part("Angled foregrip", new Vector3(0f, -0.083f, 0.177f), new Vector3(0.030f, 0.068f, 0.034f), metal, -12f);
        Part("Feed housing", new Vector3(0f, -0.041f, 0.117f), new Vector3(0.044f, 0.028f, 0.065f), dark);
        var mag = Box(rifle, "Magazine", new Vector3(0f, -0.087f, 0.119f), new Vector3(0.04f, 0.089f, 0.055f), dark);
        mag.localRotation = Quaternion.Euler(-13f, 0f, 0f);
        Part("Chamber", new Vector3(0.031f, 0.007f, 0.102f), new Vector3(0.004f, 0.024f, 0.087f), metal);
        Part("Marking", new Vector3(-0.033f, 0.01f, 0.163f), new Vector3(0.004f, 0.014f, 0.043f), accent);
        for (int i = 0; i < 5; i++)
        {
            Part("Vent", new Vector3(0f, -0.011f, 0.224f + 0.029f * i), new Vector3(0.063f, 0.012f, 0.011f), dark);
            Part("Rail", new Vector3(0f, 0.042f, 0.023f + 0.027f * i), new Vector3(0.041f, 0.009f, 0.012f), dark);
        }
        Part("Sight base", new Vector3(0f, 0.051f, 0.135f), new Vector3(0.047f, 0.018f, 0.062f), metal);
        for (int side = -1; side <= 1; side += 2)
            Part("Sight post", new Vector3(side * 0.025f, 0.068f, 0.135f), new Vector3(0.008f, 0.035f, 0.019f), dark);
        Part("Sight bridge", new Vector3(0f, 0.087f, 0.135f), new Vector3(0.055f, 0.007f, 0.019f), dark);
        Cylinder(rifle, "Barrel", new Vector3(0f, 0.005f, 0.405f), 0.025f, 0.078f, metal,
            Quaternion.Euler(90f, 0f, 0f));
        Cylinder(rifle, "Muzzle device", new Vector3(0f, 0.005f, 0.451f), 0.039f, 0.046f, dark,
            Quaternion.Euler(90f, 0f, 0f));

        var muzzle = NewGroup("Muzzle", rifle, new Vector3(0f, 0.005f, 0.476f));
        var lamp = muzzle.gameObject.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = new Color(1f, 0.54f, 0.21f);
        lamp.range = 3.05f;
        lamp.intensity = 3.30f;
        lamp.enabled = false;
        var flash = muzzle.gameObject.AddComponent<ParticleSystem>();
        var main = flash.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = 0.045f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.033f, 0.105f);
        main.startColor = new Color(1f, 0.66f, 0.28f);
        var emission = flash.emission;
        emission.enabled = false;
        var shape = flash.shape;
        shape.angle = 14f;
        shape.radius = 0.03f;
        flash.GetComponent<ParticleSystemRenderer>().sharedMaterial = art.Tracer;
        var right = NewGroup("Trigger wrist", rifle, new Vector3(0.048f, -0.093f, -0.083f));
        right.localRotation = Quaternion.Euler(5f, -3f, -5f);
        var left = NewGroup("Support wrist", rifle, new Vector3(-0.092f, -0.105f, 0.096f));
        left.localRotation = Quaternion.Euler(-7f, 28f, 6f);
        var audio = fighter.AddComponent<AudioSource>();
        audio.spatialBlend = .12f;
        audio.rolloffMode = AudioRolloffMode.Logarithmic;
        audio.minDistance = 4f;
        audio.maxDistance = 65f;
        audio.playOnAwake = false;
        fighter.AddComponent<HarborFighter>().Configure(rig, rifle, muzzle, right, left, lamp, flash, audio, shot, reload, mag);
        return fighter;
    }

    static void SetPlayerSurfaces(Animator rig)
    {
        const string folder = "Assets/Characters/Harbor/Vita Surfaces";
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder("Assets/Characters/Harbor", "Vita Surfaces");
        var shader = Shader.Find("GirlShooter/Harbor Avatar Surface");
        foreach (var renderer in rig.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            var slots = renderer.sharedMaterials;
            for (int index = 0; index < slots.Length; index++)
            {
                var authored = slots[index];
                if (authored == null) continue;
                string name = authored.name;
                bool hair = name.Contains("_HAIR_01") || name.Contains("_HairBack");
                bool skin = name.Contains("_SKIN");
                bool fabric = name.Contains("_CLOTH");
                if (!hair && !skin && !fabric) continue;

                string path = folder + "/" + name + ".mat";
                var surface = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (surface == null)
                {
                    surface = new Material(shader) { name = name + " · Harbor finish" };
                    AssetDatabase.CreateAsset(surface,path);
                }
                surface.shader = shader;
                surface.mainTexture = authored.mainTexture;
                surface.SetTexture("_BumpMap",authored.GetTexture("_BumpMap"));
                surface.SetFloat("_Smoothness",hair ? .50f : skin ? .36f : .41f);
                surface.SetFloat("_Fiber",hair ? .42f : 0f);
                surface.SetFloat("_BumpScale",hair ? .61f : skin ? .26f : .39f);
                surface.SetFloat("_Cutoff",hair ? .37f : .48f);
                surface.SetFloat("_CullMode",authored.HasProperty("_CullMode") ? authored.GetFloat("_CullMode") : 2f);
                surface.color = hair ? new Color(.72f,.77f,.90f) : skin ? new Color(.91f,.90f,.94f)
                    : new Color(.87f,.91f,.98f);
                slots[index] = surface;
                EditorUtility.SetDirty(surface);
            }
            renderer.sharedMaterials = slots;
        }
    }

    static void OutfitPatrolAvatar(Animator rig, District art)
    {
        Transform root = rig.transform;
        Transform hips = rig.GetBoneTransform(HumanBodyBones.Hips);
        var belt = NewGroup("Mounted harbor utility kit", hips, Vector3.zero);
        belt.SetPositionAndRotation(root.TransformPoint(new Vector3(.166f, .953f, -.059f)), root.rotation);
        Material polymer = art.Material("Vita · sea glass equipment", "#6DABC5", .44f, .19f);
        Material graphite = art.Material("Vita · soft-touch equipment", "#284158", .38f, .10f);
        Material trim = art.Material("Vita · brushed buckle", "#A3ABBE", .44f, .48f);
        Material lamp = art.Practical("Vita · teal signal tag", "#9BE8EC", .58f);
        Mesh caseShell = RoundedWeaponShell();
        void Part(string name, Vector3 at, Vector3 size, Material surface)
        {
            var part = NewGroup(name, belt, at);
            part.localScale = size;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = caseShell;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = surface;
        }
        Part("Shaped hip pack",Vector3.zero,new Vector3(.102f,.121f,.118f),graphite);
        Part("Waterproof fabric flap",new Vector3(.039f,.026f,0f),new Vector3(.044f,.076f,.106f),polymer);
        Part("Latching clasp",new Vector3(.066f,.015f,-.023f),new Vector3(.013f,.044f,.044f),trim);
        Part("Small status tag",new Vector3(.075f,.019f,-.023f),new Vector3(.008f,.013f,.022f),lamp);
        for (int i=0;i<3;i++)
            Part("Wet-weather seam",new Vector3(.048f,.032f-i*.019f,.031f),
                new Vector3(.025f,.006f,.040f),graphite);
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

        for (int ring=0;ring<3;ring++)
        {
            float zA = ring == 0 ? -.5f : ring == 1 ? -.473f : .473f;
            float zB = ring == 0 ? -.473f : ring == 1 ? .473f : .5f;
            for (int i=0;i<section.Length;i++)
            {
                int next=(i+1)%section.Length;
                int start=vertices.Count;
                vertices.Add(Point(i,ring == 0 ? .87f : 1f,zA));
                vertices.Add(Point(next,ring == 0 ? .87f : 1f,zA));
                vertices.Add(Point(next,ring == 2 ? .87f : 1f,zB));
                vertices.Add(Point(i,ring == 2 ? .87f : 1f,zB));
                indices.AddRange(new[] {start,start+1,start+2,start,start+2,start+3});
            }
        }

        foreach (int side in new[] {-1,1})
        {
            int start=vertices.Count;
            vertices.Add(Vector3.forward*side*.5f);
            for(int i=0;i<section.Length;i++) vertices.Add(Point(i,.87f,side*.5f));
            for(int i=0;i<section.Length;i++)
            {
                int a=start+i+1, b=start+(i+1)%section.Length+1;
                indices.AddRange(side>0 ? new[] {start,a,b} : new[] {start,b,a});
            }
        }
        var mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(indices,0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh,path);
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
