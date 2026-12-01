using System.IO;
using UniGLTF;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRM;

public static class StageCute
{
    const string VrmPath = "Assets/Characters/Alicia/AliciaSolid.vrm";
    const string PrefabPath = "Assets/Characters/Alicia/AliciaSolid.prefab";
    const string RobotPath = "Assets/Enemies/Robot.glb";
    const string RobotPrefabPath = "Assets/Enemies/RobotEnemy.prefab";
    const string ArenaPrefabPath = "Assets/Env/Arena.prefab";
    const string FbxRoot = "Assets/Env/SciFi/FBX";
    const string MatFolder = "Assets/Characters/Alicia/AliciaSolid.Materials";
    const string TexFolder = "Assets/Characters/Alicia/AliciaSolid.Textures";

    public static void BuildAll()
    {
        AssetDatabase.ImportAsset(RobotPath, ImportAssetOptions.ForceUpdate);
        AssetDatabase.Refresh();
        ImportAliciaSync();
        FixAliciaTextures();
        EnsureRobotPrefab();
        // force rebuild arena with painted materials
        AssetDatabase.DeleteAsset(ArenaPrefabPath);
        var arena = BuildArenaPrefab();
        PlaceScene(arena);
        IncludeShaders();
        Debug.Log("StageCute ready roots=" + CountRoots());
    }

    static int CountRoots()
    {
        var scene = SceneManager.GetActiveScene();
        return scene.GetRootGameObjects().Length;
    }

    static void IncludeShaders()
    {
        var mtoon = AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.vrmc.univrm/MToon/Shaders/MToon.shader");
        var uniunlit = AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.vrmc.gltf/UniUnlit/Shaders/UniUnlit.shader");
        var toon = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/Toon.shader");
        var toonA = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/ToonAlpha.shader");
        var so = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        // Use SerializedObject on GraphicsSettings
        var graphics = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
        // Simpler: append via GraphicsSettings is hard; materials reference shaders so they should be included if used by scene prefabs.
        if (mtoon != null) Shader.Find("VRM/MToon");
        if (uniunlit != null) Shader.Find("UniGLTF/UniUnlit");
        if (toon != null) Shader.Find("GirlShooter/Toon");
        if (toonA != null) Shader.Find("GirlShooter/ToonAlpha");
    }

    static void ImportAliciaSync()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
        {
            FixAliciaTextures();
            return;
        }
        if (!File.Exists(Path.GetFullPath(VrmPath)))
        {
            Debug.LogError("Alicia VRM missing");
            EditorApplication.Exit(1);
            return;
        }
        var prefabPath = UnityPath.FromUnityPath(PrefabPath);
        var full = Path.GetFullPath(VrmPath);
        using (var data = new GlbFileParser(full).Parse())
        using (var context = new VRMImporterContext(new VRMData(data)))
        {
            var editor = new VRMEditorImporterContext(context, prefabPath);
            var loaded = context.Load();
            editor.SaveAsAsset(loaded);
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
        {
            Debug.LogError("Alicia prefab create failed");
            EditorApplication.Exit(1);
        }
    }

    static void FixAliciaTextures()
    {
        var map = new System.Collections.Generic.Dictionary<string, Texture2D>();
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexFolder }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex != null) map[tex.name] = tex;
        }
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { MatFolder }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) continue;
            Texture2D tex = null;
            if (mat.name.Contains("wear")) tex = Pick(map, "Alicia_wear");
            else if (mat.name.Contains("hair")) tex = Pick(map, "Alicia_hair");
            else if (mat.name.Contains("face") || mat.name.Contains("mastuge")) tex = Pick(map, "Alicia_face");
            else if (mat.name.Contains("eye")) tex = Pick(map, "Alicia_eye");
            else if (mat.name.Contains("body")) tex = Pick(map, "Alicia_body");
            else if (mat.name.Contains("other")) tex = Pick(map, "Alicia_other");
            else tex = Pick(map, "Alicia");
            if (tex == null) continue;
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_ShadeTexture")) mat.SetTexture("_ShadeTexture", tex);
            EditorUtility.SetDirty(mat);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Alicia textures linked");
    }

    static Texture2D Pick(System.Collections.Generic.Dictionary<string, Texture2D> map, string key)
    {
        Texture2D tex;
        return map.TryGetValue(key, out tex) ? tex : null;
    }

    static void EnsureRobotPrefab()
    {
        AssetDatabase.DeleteAsset(RobotPrefabPath);
        var root = BuildFallbackRobot();
        root.name = "RobotEnemy";
        PaintTree(root, new Color(0.62f, 0.72f, 0.82f));
        // accent visor
        var visor = root.transform.Find("Visor");
        if (visor != null)
        {
            var mat = new Material(Shader.Find("GirlShooter/Toon") ?? Shader.Find("Standard"));
            mat.color = new Color(1f, 0.35f, 0.4f);
            visor.GetComponent<Renderer>().sharedMaterial = mat;
        }
        PrefabUtility.SaveAsPrefabAsset(root, RobotPrefabPath);
        Object.DestroyImmediate(root);
    }

    static GameObject BuildFallbackRobot()
    {
        var root = new GameObject("RobotEnemy");
        void Part(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Quaternion rot)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = rot;
            Object.DestroyImmediate(go.GetComponent<Collider>());
        }
        Part(PrimitiveType.Capsule, "Body", new Vector3(0f, 0.9f, 0f), new Vector3(0.7f, 0.55f, 0.7f), Quaternion.identity);
        Part(PrimitiveType.Cube, "Head", new Vector3(0f, 1.55f, 0f), new Vector3(0.55f, 0.35f, 0.55f), Quaternion.identity);
        Part(PrimitiveType.Cylinder, "Gun", new Vector3(0.35f, 1.05f, 0.4f), new Vector3(0.12f, 0.35f, 0.12f), Quaternion.Euler(90f, 0f, 0f));
        Part(PrimitiveType.Cube, "Visor", new Vector3(0f, 1.58f, 0.28f), new Vector3(0.45f, 0.12f, 0.08f), Quaternion.identity);
        return root;
    }

    static Material MakeMat(Color color, string name)
    {
        Directory.CreateDirectory("Assets/Env/Mats");
        string path = "Assets/Env/Mats/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            existing.color = color;
            EditorUtility.SetDirty(existing);
            return existing;
        }
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/Toon.shader");
        if (shader == null) shader = Shader.Find("GirlShooter/Toon");
        if (shader == null) shader = Shader.Find("Standard");
        var mat = new Material(shader);
        mat.name = name;
        mat.color = color;
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static void PaintTree(GameObject root, Color color)
    {
        string key = "c_" + ColorUtility.ToHtmlStringRGB(color);
        var mat = MakeMat(color, key);
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            r.sharedMaterial = mat;
    }

    static void FitEnemy(GameObject root)
    {
        var renders = root.GetComponentsInChildren<Renderer>();
        if (renders.Length == 0) return;
        var bounds = renders[0].bounds;
        for (int i = 1; i < renders.Length; i++) bounds.Encapsulate(renders[i].bounds);
        float height = Mathf.Max(0.2f, bounds.size.y);
        root.transform.localScale *= 1.7f / height;
        renders = root.GetComponentsInChildren<Renderer>();
        bounds = renders[0].bounds;
        for (int i = 1; i < renders.Length; i++) bounds.Encapsulate(renders[i].bounds);
        root.transform.position = new Vector3(0f, -bounds.min.y, 0f);
        foreach (var c in root.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
    }

    static GameObject LoadFbx(string relative)
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>(FbxRoot + "/" + relative);
    }

    static Transform SpawnPainted(GameObject prefab, Transform parent, Vector3 pos, Vector3 euler, Color color, float scale = 1f)
    {
        if (prefab == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = Vector3.one * scale;
        PaintTree(go, color);
        return go.transform;
    }

    static GameObject BuildArenaPrefab()
    {
        var floor = LoadFbx("FloorTile_Basic.fbx");
        var floor2 = LoadFbx("FloorTile_Basic2.fbx");
        var wall = LoadFbx("Walls/Wall_2.fbx");
        var wallDoor = LoadFbx("Walls/DoorSingle_Wall_SideA.fbx");
        var column = LoadFbx("Column_2.fbx");
        var crate = LoadFbx("Props_Crate.fbx");
        var crateLong = LoadFbx("Props_CrateLong.fbx");
        var computer = LoadFbx("Props_Computer.fbx");
        var shelf = LoadFbx("Props_Shelf.fbx");
        var pod = LoadFbx("Props_Pod.fbx");
        var pipes = LoadFbx("Pipes.fbx");
        var roof = LoadFbx("RoofTile_Empty.fbx") ?? LoadFbx("RoofTile_Plate.fbx");
        var laser = LoadFbx("Props_Laser.fbx");

        var root = new GameObject("Arena");
        float tile = 2f;
        int n = 9;
        float origin = -(n - 1) * tile * 0.5f;
        var floorA = new Color(0.35f, 0.42f, 0.55f);
        var floorB = new Color(0.28f, 0.34f, 0.46f);
        var wallC = new Color(0.45f, 0.55f, 0.68f);
        var propC = new Color(0.55f, 0.4f, 0.28f);
        var metal = new Color(0.55f, 0.62f, 0.7f);
        var accent = new Color(0.25f, 0.75f, 0.85f);

        for (int x = 0; x < n; x++)
        for (int z = 0; z < n; z++)
        {
            var prefab = ((x + z) % 2 == 0) ? floor : (floor2 != null ? floor2 : floor);
            SpawnPainted(prefab, root.transform, new Vector3(origin + x * tile, 0f, origin + z * tile), Vector3.zero,
                ((x + z) % 2 == 0) ? floorA : floorB);
        }

        for (int i = 0; i < n; i++)
        {
            float p = origin + i * tile;
            var useDoor = i == n / 2;
            var w = useDoor && wallDoor != null ? wallDoor : wall;
            SpawnPainted(w, root.transform, new Vector3(p, 0f, origin - tile * 0.5f), Vector3.zero, wallC);
            SpawnPainted(w, root.transform, new Vector3(p, 0f, -origin + tile * 0.5f), new Vector3(0f, 180f, 0f), wallC);
            SpawnPainted(w, root.transform, new Vector3(origin - tile * 0.5f, 0f, p), new Vector3(0f, 90f, 0f), wallC);
            SpawnPainted(w, root.transform, new Vector3(-origin + tile * 0.5f, 0f, p), new Vector3(0f, -90f, 0f), wallC);
        }

        SpawnPainted(crate, root.transform, new Vector3(-4f, 0f, 3f), Vector3.zero, propC);
        SpawnPainted(crate, root.transform, new Vector3(-3.2f, 0f, 3f), Vector3.zero, propC);
        SpawnPainted(crateLong, root.transform, new Vector3(4.5f, 0f, -2f), new Vector3(0f, 35f, 0f), propC);
        SpawnPainted(crate, root.transform, new Vector3(5f, 0f, 4f), new Vector3(0f, 12f, 0f), propC);
        SpawnPainted(computer, root.transform, new Vector3(-6f, 0f, -5f), new Vector3(0f, 40f, 0f), metal);
        SpawnPainted(shelf, root.transform, new Vector3(6f, 0f, 6f), new Vector3(0f, -30f, 0f), metal);
        SpawnPainted(pod, root.transform, new Vector3(-2f, 0f, -6f), Vector3.zero, accent);
        SpawnPainted(pod, root.transform, new Vector3(2.5f, 0f, 6.5f), new Vector3(0f, 90f, 0f), accent);
        SpawnPainted(column, root.transform, new Vector3(-5f, 0f, -2f), Vector3.zero, wallC);
        SpawnPainted(column, root.transform, new Vector3(5f, 0f, 2f), Vector3.zero, wallC);
        SpawnPainted(column, root.transform, new Vector3(-2f, 0f, 5f), Vector3.zero, wallC);
        SpawnPainted(column, root.transform, new Vector3(3f, 0f, -5f), Vector3.zero, wallC);
        SpawnPainted(pipes, root.transform, new Vector3(0f, 0f, -7.5f), Vector3.zero, metal);
        SpawnPainted(laser, root.transform, new Vector3(6.5f, 0f, -6f), new Vector3(0f, -45f, 0f), accent);

        // solid base so gaps don't read as a void
        var pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pad.name = "FloorPad";
        pad.transform.SetParent(root.transform, false);
        pad.transform.localPosition = new Vector3(0f, -0.08f, 0f);
        pad.transform.localScale = new Vector3(n * tile + 1.5f, 0.12f, n * tile + 1.5f);
        Object.DestroyImmediate(pad.GetComponent<Collider>());
        pad.GetComponent<Renderer>().sharedMaterial = MakeMat(new Color(0.18f, 0.22f, 0.3f), "floor_pad");

        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "WalkCollider";
        ground.transform.SetParent(root.transform, false);
        ground.transform.localPosition = new Vector3(0f, -0.05f, 0f);
        ground.transform.localScale = new Vector3(n * tile + 2f, 0.1f, n * tile + 2f);
        Object.DestroyImmediate(ground.GetComponent<MeshRenderer>());

        PrefabUtility.SaveAsPrefabAsset(root, ArenaPrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        return AssetDatabase.LoadAssetAtPath<GameObject>(ArenaPrefabPath);
    }

    static void PlaceScene(GameObject arenaPrefab)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        // clear default objects we'll replace carefully
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name != "Main Camera" && root.name != "Directional Light")
                Object.DestroyImmediate(root);
        }

        if (arenaPrefab != null)
        {
            var arena = (GameObject)PrefabUtility.InstantiatePrefab(arenaPrefab);
            arena.name = "Arena";
            PrefabUtility.UnpackPrefabInstance(arena, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }

        var alicia = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (alicia == null)
        {
            Debug.LogError("Alicia prefab missing after import");
            EditorApplication.Exit(1);
            return;
        }
        var player = (GameObject)PrefabUtility.InstantiatePrefab(alicia);
        player.name = "Player";
        player.transform.position = new Vector3(0f, 0.02f, 0f);
        PrefabUtility.UnpackPrefabInstance(player, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        var anim = player.GetComponentInChildren<Animator>();
        if (anim != null)
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                "Assets/UnityChan/Animators/UnityChanLocomotions.controller");
            if (ctrl != null) anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        var robotPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RobotPrefabPath);
        if (robotPrefab != null)
        {
            var template = (GameObject)PrefabUtility.InstantiatePrefab(robotPrefab);
            template.name = "RobotTemplate";
            template.SetActive(false);
        }

        var cam = Camera.main;
        if (cam != null)
        {
            cam.orthographic = false;
            cam.fieldOfView = 55f;
            cam.transform.position = new Vector3(0f, 1.7f, -4.6f);
            cam.transform.rotation = Quaternion.Euler(12f, 0f, 0f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.07f, 0.12f);
        }

        var light = Object.FindAnyObjectByType<Light>();
        if (light != null)
        {
            light.intensity = 1.35f;
            light.color = new Color(0.9f, 0.95f, 1f);
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
        }

        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Main.unity", true) };
        AssetDatabase.SaveAssets();
        Debug.Log("Scene saved roots=" + scene.GetRootGameObjects().Length);
    }
}
