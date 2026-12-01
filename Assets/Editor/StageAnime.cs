using System.IO;
using UniGLTF;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class StageAnime
{
    const string HeroVrm = "Assets/Characters/Shino/Shino.vrm";
    const string HeroPrefab = "Assets/Characters/Shino/Shino.prefab";
    const string FumiVrm = "Assets/Characters/Fumiriya/Fumiriya.vrm";
    const string FumiPrefab = "Assets/Characters/Fumiriya/Fumiriya.prefab";
    const string SeedVrm = "Assets/Characters/SeedSan/Seed-san.vrm";
    const string SeedPrefab = "Assets/Characters/SeedSan/Seed-san.prefab";
    const string MapGlb = "Assets/Env/AnimeTown/SchoolStreet.glb";
    const string MapPrefab = "Assets/Env/AnimeTown/SchoolStreet.prefab";
    const string RobotPrefabPath = "Assets/Enemies/RobotEnemy.prefab";

    public static void BuildAll()
    {
        ImportMap();
        ImportHero();
        EnsureCuteRobot();
        PlaceScene();
        Debug.Log("StageAnime ready roots=" + SceneManager.GetActiveScene().GetRootGameObjects().Length);
    }

    static void ImportMap()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(MapPrefab) != null) return;
        AssetDatabase.ImportAsset(MapGlb, ImportAssetOptions.ForceUpdate);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(MapGlb);
        if (model != null)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.SaveAsPrefabAsset(instance, MapPrefab);
            Object.DestroyImmediate(instance);
            AssetDatabase.SaveAssets();
            return;
        }

        var full = Path.GetFullPath(MapGlb);
        using (var data = new GlbFileParser(full).Parse())
        using (var context = new ImporterContext(data))
        {
            var loaded = context.Load();
            loaded.ShowMeshes();
            PrefabUtility.SaveAsPrefabAsset(loaded.gameObject, MapPrefab);
            Object.DestroyImmediate(loaded.gameObject);
        }
        AssetDatabase.SaveAssets();
    }

    static void ImportHero()
    {
        AssetDatabase.ImportAsset(HeroVrm, ImportAssetOptions.ForceUpdate);
        AssetDatabase.Refresh();
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(HeroVrm);
        if (model == null)
        {
            Debug.LogWarning("Shino import failed, will fall back");
            return;
        }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
        PrefabUtility.SaveAsPrefabAsset(go, HeroPrefab);
        Object.DestroyImmediate(go);
        AssetDatabase.SaveAssets();
    }

    static void ImportSeed()
    {
        AssetDatabase.ImportAsset(SeedVrm, ImportAssetOptions.ForceUpdate);
        AssetDatabase.Refresh();
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(SeedVrm);
        if (model == null) return;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
        PrefabUtility.SaveAsPrefabAsset(go, SeedPrefab);
        Object.DestroyImmediate(go);
        AssetDatabase.SaveAssets();
    }

    static void EnsureCuteRobot()
    {
        AssetDatabase.DeleteAsset(RobotPrefabPath);
        var root = new GameObject("RobotEnemy");
        void Part(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Quaternion rot, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = rot;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var shader = Shader.Find("GirlShooter/AnimeCel") ?? Shader.Find("GirlShooter/Toon") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            mat.SetColor("_Color", color);
            if (mat.HasProperty("_ShadeColor")) mat.SetColor("_ShadeColor", color * 0.55f);
            if (mat.HasProperty("_OutlineWidth")) mat.SetFloat("_OutlineWidth", 0.005f);
            Directory.CreateDirectory("Assets/Env/Mats");
            string path = "Assets/Env/Mats/robot_" + name + ".mat";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mat, path);
            go.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(path);
        }
        // chibi-ish pastel robot
        Part(PrimitiveType.Capsule, "Body", new Vector3(0f, 0.75f, 0f), new Vector3(0.85f, 0.5f, 0.85f), Quaternion.identity, new Color(0.75f, 0.88f, 1f));
        Part(PrimitiveType.Sphere, "Head", new Vector3(0f, 1.35f, 0f), Vector3.one * 0.7f, Quaternion.identity, new Color(0.95f, 0.92f, 1f));
        Part(PrimitiveType.Cube, "Visor", new Vector3(0f, 1.38f, 0.28f), new Vector3(0.5f, 0.18f, 0.1f), Quaternion.identity, new Color(1f, 0.45f, 0.65f));
        Part(PrimitiveType.Cylinder, "Gun", new Vector3(0.4f, 0.9f, 0.35f), new Vector3(0.1f, 0.28f, 0.1f), Quaternion.Euler(90f, 0f, 0f), new Color(0.85f, 0.8f, 0.95f));
        Part(PrimitiveType.Sphere, "EarL", new Vector3(-0.35f, 1.55f, 0f), Vector3.one * 0.22f, Quaternion.identity, new Color(1f, 0.7f, 0.85f));
        Part(PrimitiveType.Sphere, "EarR", new Vector3(0.35f, 1.55f, 0f), Vector3.one * 0.22f, Quaternion.identity, new Color(1f, 0.7f, 0.85f));
        PrefabUtility.SaveAsPrefabAsset(root, RobotPrefabPath);
        Object.DestroyImmediate(root);
    }

    static void PlaceScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name != "Main Camera" && root.name != "Directional Light")
                Object.DestroyImmediate(root);
        }

        var map = AssetDatabase.LoadAssetAtPath<GameObject>(MapPrefab);
        if (map == null) map = AssetDatabase.LoadAssetAtPath<GameObject>(MapGlb);
        if (map == null)
        {
            Debug.LogError("School map missing");
            EditorApplication.Exit(1);
            return;
        }

        // Soft-polished Japanese school street, tiled into a larger campus
        var arena = new GameObject("Arena");
        var tile0 = (GameObject)PrefabUtility.InstantiatePrefab(map);
        tile0.name = "Tile_0_0";
        tile0.transform.SetParent(arena.transform, false);
        if (PrefabUtility.IsPartOfPrefabInstance(tile0))
            PrefabUtility.UnpackPrefabInstance(tile0, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        ColorizeAnimeMap(tile0);

        var tb = tile0.GetComponentsInChildren<Renderer>();
        if (tb.Length == 0)
        {
            Debug.LogError("map has no renderers");
            EditorApplication.Exit(1);
            return;
        }
        var one = tb[0].bounds;
        for (int i = 1; i < tb.Length; i++) one.Encapsulate(tb[i].bounds);
        float stepX = one.size.x * 0.94f;
        float stepZ = one.size.z * 0.94f;
        for (int tx = -1; tx <= 1; tx++)
        for (int tz = -1; tz <= 1; tz++)
        {
            if (tx == 0 && tz == 0) continue;
            var clone = Object.Instantiate(tile0);
            clone.name = "Tile_" + tx + "_" + tz;
            clone.transform.SetParent(arena.transform, false);
            clone.transform.position = new Vector3(tx * stepX, 0f, tz * stepZ);
        }

        var renders = arena.GetComponentsInChildren<Renderer>();
        var bounds = renders[0].bounds;
        for (int i = 1; i < renders.Length; i++) bounds.Encapsulate(renders[i].bounds);

        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "WalkCollider";
        ground.transform.SetParent(arena.transform, true);
        ground.transform.position = new Vector3(bounds.center.x, bounds.min.y - 0.05f, bounds.center.z);
        ground.transform.localScale = new Vector3(bounds.size.x + 6f, 0.1f, bounds.size.z + 6f);
        Object.DestroyImmediate(ground.GetComponent<MeshRenderer>());

        int added = 0;
        foreach (var mf in arena.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            if (mf.sharedMesh.bounds.size.y < 0.35f) continue;
            if (mf.GetComponent<Collider>() != null) continue;
            var mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            added++;
            if (added > 260) break;
        }

        ScatterCover(arena, bounds);
        EnsurePerimeter(arena, bounds);

        // Prefer Sendagaya Shino (classic cute VRoid), then Alicia / Fumiriya
        var hero = AssetDatabase.LoadAssetAtPath<GameObject>(HeroPrefab);
        if (hero == null) hero = AssetDatabase.LoadAssetAtPath<GameObject>(HeroVrm);
        if (hero == null) hero = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Alicia/AliciaSolid.prefab");
        if (hero == null) hero = AssetDatabase.LoadAssetAtPath<GameObject>(FumiPrefab);
        if (hero == null) hero = AssetDatabase.LoadAssetAtPath<GameObject>(SeedPrefab);
        if (hero == null)
        {
            Debug.LogError("cute hero prefab missing");
            EditorApplication.Exit(1);
            return;
        }
        var player = (GameObject)PrefabUtility.InstantiatePrefab(hero);
        player.name = "Player";
        // Prefer an outdoor-ish spawn: lowest Y among large open floors near bounds edge
        Vector3 spawn = new Vector3(bounds.center.x, bounds.min.y + 0.05f, bounds.min.z + Mathf.Max(4f, bounds.size.z * 0.18f));
        float bestScore = -1f;
        foreach (var r in renders)
        {
            var b = r.bounds;
            if (b.size.y > 0.8f) continue;
            float area = b.size.x * b.size.z;
            if (area < 8f) continue;
            float openness = area - Mathf.Abs(b.center.x - bounds.center.x) * 0.15f;
            if (openness > bestScore)
            {
                bestScore = openness;
                spawn = new Vector3(b.center.x, b.max.y + 0.05f, b.center.z);
            }
        }
        player.transform.position = spawn;
        player.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
        player.transform.localScale = Vector3.one;
        // normalize height ~1.55m using body mesh if needed
        var heroRends = player.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        if (heroRends.Length > 0)
        {
            var hb = heroRends[0].bounds;
            for (int i = 1; i < heroRends.Length; i++) hb.Encapsulate(heroRends[i].bounds);
            if (hb.size.y > 0.2f && (hb.size.y < 1.2f || hb.size.y > 2.1f))
                player.transform.localScale = Vector3.one * (1.55f / hb.size.y);
        }
        if (PrefabUtility.IsPartOfPrefabInstance(player))
            PrefabUtility.UnpackPrefabInstance(player, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        foreach (var behaviour in player.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (behaviour == null) continue;
            string n = behaviour.GetType().Name;
            if (n.Contains("FaceUpdate") || n.Contains("IdleChanger") || n.Contains("RandomWind")
                || n.Contains("CameraController") || n.Contains("ThirdPersonCamera")
                || n.Contains("UnityChanControl") || n.Contains("IKCtrl") || n.Contains("AutoBlink")
                || n.Contains("VRMLookAt") || n.Contains("LookAt") || n.Contains("Blinker"))
                Object.DestroyImmediate(behaviour);
        }
        var anim = player.GetComponentInChildren<Animator>();
        if (anim != null)
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                "Assets/UnityChan/Animators/UnityChanLocomotions.controller");
            if (ctrl != null) anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
        PolishHeroLook(player);

        var robotPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RobotPrefabPath);
        if (robotPrefab != null)
        {
            var template = (GameObject)PrefabUtility.InstantiatePrefab(robotPrefab);
            template.name = "RobotTemplate";
            template.SetActive(false);
        }

        EnsureAnimeSky();

        var cam = Camera.main;
        if (cam != null)
        {
            cam.orthographic = false;
            cam.fieldOfView = 70f;
            // PUBG-ish over-shoulder preview pose
            cam.transform.position = player.transform.position + new Vector3(1.05f, 1.45f, -2.0f);
            cam.transform.LookAt(player.transform.position + Vector3.up * 1.35f + player.transform.right * 0.15f);
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = new Color(0.45f, 0.62f, 0.92f);
            cam.allowHDR = true;
            cam.farClipPlane = 180f;
        }

        var light = Object.FindAnyObjectByType<Light>();
        if (light != null)
        {
            light.intensity = 1.2f;
            light.color = new Color(1f, 0.96f, 0.9f);
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.65f;
            light.transform.rotation = Quaternion.Euler(46f, -28f, 0f);
        }
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.48f, 0.58f, 0.82f);
        RenderSettings.ambientEquatorColor = new Color(0.52f, 0.5f, 0.56f);
        RenderSettings.ambientGroundColor = new Color(0.24f, 0.24f, 0.32f);
        RenderSettings.ambientIntensity = 0.62f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.66f, 0.76f, 0.92f);
        RenderSettings.fogStartDistance = 40f;
        RenderSettings.fogEndDistance = 140f;

        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Main.unity");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Main.unity", true) };
        AssetDatabase.SaveAssets();
        Debug.Log("Anime scene saved bounds=" + bounds.size);
    }

    static void EnsureAnimeSky()
    {
        Directory.CreateDirectory("Assets/Env/Mats");
        const string path = "Assets/Env/Mats/AnimeSky.mat";
        var skyShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/AnimeSky.shader")
                        ?? Shader.Find("GirlShooter/AnimeSky");
        if (skyShader == null) return;
        var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (sky == null)
        {
            sky = new Material(skyShader);
            AssetDatabase.CreateAsset(sky, path);
        }
        sky.shader = skyShader;
        sky.SetColor("_Top", new Color(0.28f, 0.48f, 0.95f));
        sky.SetColor("_Horizon", new Color(0.82f, 0.9f, 1f));
        sky.SetColor("_Bottom", new Color(0.48f, 0.55f, 0.72f));
        sky.SetFloat("_Exponent", 1.4f);
        EditorUtility.SetDirty(sky);
        RenderSettings.skybox = sky;
        RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox;
    }

    // Keep original map textures; only swap to soft AnimeCel and gentle grade
    static void SoftPolishMap(GameObject root)
    {
        var cel = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/AnimeCel.shader")
                  ?? Shader.Find("GirlShooter/AnimeCel");
        if (cel == null) return;
        Directory.CreateDirectory("Assets/Env/Mats/CityCel");
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            var srcs = r.sharedMaterials;
            var next = new Material[srcs.Length];
            for (int i = 0; i < srcs.Length; i++)
            {
                var src = srcs[i];
                if (src == null) { next[i] = null; continue; }
                string safe = src.name.Replace("(Instance)", "").Trim();
                foreach (char c in Path.GetInvalidFileNameChars()) safe = safe.Replace(c, '_');
                if (string.IsNullOrEmpty(safe)) safe = "mat_" + i;
                string path = "Assets/Env/Mats/CityCel/" + safe + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(cel);
                    AssetDatabase.CreateAsset(mat, path);
                }
                mat.shader = cel;
                Texture tex = src.mainTexture;
                if (tex == null && src.HasProperty("_MainTex")) tex = src.GetTexture("_MainTex");
                if (tex == null && src.HasProperty("_BaseMap")) tex = src.GetTexture("_BaseMap");
                if (tex != null) mat.mainTexture = tex;
                Color lit = Color.white;
                if (src.HasProperty("_Color")) lit = src.GetColor("_Color");
                else if (src.HasProperty("_BaseColor")) lit = src.GetColor("_BaseColor");
                // crush blown-out whites into readable anime-3D tones
                float luma = lit.r * 0.299f + lit.g * 0.587f + lit.b * 0.114f;
                if (luma > 0.82f) lit = Color.Lerp(lit, new Color(0.78f, 0.8f, 0.86f, 1f), 0.55f);
                mat.SetColor("_Color", lit);
                if (mat.HasProperty("_ShadeColor")) mat.SetColor("_ShadeColor", Color.Lerp(lit, new Color(0.4f, 0.46f, 0.62f), 0.62f));
                if (mat.HasProperty("_MidColor")) mat.SetColor("_MidColor", Color.Lerp(lit, new Color(0.7f, 0.74f, 0.82f), 0.35f));
                if (mat.HasProperty("_ShadeSoft")) mat.SetFloat("_ShadeSoft", 0.16f);
                if (mat.HasProperty("_ShadeThreshold")) mat.SetFloat("_ShadeThreshold", 0.0f);
                if (mat.HasProperty("_MidThreshold")) mat.SetFloat("_MidThreshold", 0.4f);
                if (mat.HasProperty("_OutlineWidth")) mat.SetFloat("_OutlineWidth", 0.002f);
                if (mat.HasProperty("_OutlineColor")) mat.SetColor("_OutlineColor", new Color(0.18f, 0.15f, 0.2f, 1f));
                if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", new Color(0.75f, 0.88f, 1f, 0.22f));
                if (mat.HasProperty("_Saturation")) mat.SetFloat("_Saturation", 1.08f);
                if (mat.HasProperty("_Brightness")) mat.SetFloat("_Brightness", 0.94f);
                if (mat.HasProperty("_Occlusion")) mat.SetFloat("_Occlusion", 0.28f);
                if (mat.HasProperty("_Specular")) mat.SetFloat("_Specular", 0.1f);
                EditorUtility.SetDirty(mat);
                next[i] = mat;
            }
            r.sharedMaterials = next;
        }
        AssetDatabase.SaveAssets();
    }

    static void ScatterCover(GameObject arena, Bounds bounds)
    {
        var folder = new GameObject("Cover");
        folder.transform.SetParent(arena.transform, false);
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/AnimeCel.shader")
                     ?? Shader.Find("GirlShooter/AnimeCel");
        Material Mat(Color c, string name)
        {
            string path = "Assets/Env/Mats/cover_" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetColor("_Color", c);
            if (m.HasProperty("_ShadeColor")) m.SetColor("_ShadeColor", c * new Color(0.45f, 0.5f, 0.75f, 1f));
            if (m.HasProperty("_MidColor")) m.SetColor("_MidColor", c * new Color(0.75f, 0.78f, 0.9f, 1f));
            if (m.HasProperty("_OutlineWidth")) m.SetFloat("_OutlineWidth", 0.005f);
            if (m.HasProperty("_Saturation")) m.SetFloat("_Saturation", 1.22f);
            EditorUtility.SetDirty(m);
            return m;
        }
        var crateMat = Mat(new Color(0.78f, 0.55f, 0.32f), "crate");
        var barrierMat = Mat(new Color(0.55f, 0.72f, 0.95f), "barrier");
        var boxMat = Mat(new Color(0.9f, 0.88f, 0.92f), "box");
        var rng = new System.Random(42);
        for (int i = 0; i < 28; i++)
        {
            float x = Mathf.Lerp(bounds.min.x + 4f, bounds.max.x - 4f, (float)rng.NextDouble());
            float z = Mathf.Lerp(bounds.min.z + 4f, bounds.max.z - 4f, (float)rng.NextDouble());
            // keep center spawn clearer
            if (Vector2.Distance(new Vector2(x, z), new Vector2(bounds.center.x, bounds.center.z)) < 6f) continue;
            bool tall = rng.NextDouble() > 0.55;
            var go = GameObject.CreatePrimitive(tall ? PrimitiveType.Cube : PrimitiveType.Cube);
            go.name = tall ? "Barrier" : "Crate";
            go.transform.SetParent(folder.transform, false);
            go.transform.position = new Vector3(x, tall ? 0.85f : 0.45f, z);
            go.transform.localScale = tall
                ? new Vector3(2.2f + (float)rng.NextDouble(), 1.7f, 0.45f)
                : new Vector3(0.9f, 0.9f, 0.9f) * (0.9f + (float)rng.NextDouble() * 0.5f);
            go.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            go.GetComponent<Renderer>().sharedMaterial = tall ? barrierMat : (rng.NextDouble() > 0.5 ? crateMat : boxMat);
        }
    }

    static void EnsurePerimeter(GameObject arena, Bounds bounds)
    {
        var wallMatPath = "Assets/Env/Mats/anime_sash.mat";
        var wallMat = AssetDatabase.LoadAssetAtPath<Material>(wallMatPath);
        void Wall(string name, Vector3 pos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(arena.transform, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            if (wallMat != null) go.GetComponent<Renderer>().sharedMaterial = wallMat;
        }
        float y = bounds.min.y + 1.2f;
        float h = 2.4f;
        float t = 0.6f;
        Wall("WallN", new Vector3(bounds.center.x, y, bounds.max.z + 0.5f), new Vector3(bounds.size.x + 2f, h, t));
        Wall("WallS", new Vector3(bounds.center.x, y, bounds.min.z - 0.5f), new Vector3(bounds.size.x + 2f, h, t));
        Wall("WallE", new Vector3(bounds.max.x + 0.5f, y, bounds.center.z), new Vector3(t, h, bounds.size.z + 2f));
        Wall("WallW", new Vector3(bounds.min.x - 0.5f, y, bounds.center.z), new Vector3(t, h, bounds.size.z + 2f));
    }

    static void PolishHeroLook(GameObject player)
    {
        var cel = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/AnimeCel.shader") ?? Shader.Find("GirlShooter/AnimeCel");
        var celA = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/AnimeCelAlpha.shader") ?? Shader.Find("GirlShooter/AnimeCelAlpha");
        if (cel == null) return;
        Directory.CreateDirectory("Assets/Characters/HeroCelMats");
        foreach (var r in player.GetComponentsInChildren<Renderer>(true))
        {
            var srcs = r.sharedMaterials;
            var next = new Material[srcs.Length];
            for (int i = 0; i < srcs.Length; i++)
            {
                var src = srcs[i];
                if (src == null) { next[i] = null; continue; }
                string n = src.name.ToLowerInvariant();
                bool cut = n.Contains("hair") || n.Contains("eyelashes") || n.Contains("eye_lash")
                           || n.Contains("trans") || n.Contains("eye") || n.Contains("mastuge") || n.Contains("cheek");
                bool face = n.Contains("face") || n.Contains("skin") || n.Contains("head") || n.Contains("cheek");
                bool hair = n.Contains("hair");
                string safe = src.name.Replace("(Instance)", "").Trim();
                foreach (char c in Path.GetInvalidFileNameChars()) safe = safe.Replace(c, '_');
                string path = "Assets/Characters/HeroCelMats/" + safe + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(cut && celA != null ? celA : cel);
                    AssetDatabase.CreateAsset(mat, path);
                }
                mat.shader = cut && celA != null ? celA : cel;
                Texture tex = null;
                if (src.HasProperty("_MainTex")) tex = src.GetTexture("_MainTex");
                if (tex == null) tex = src.mainTexture;
                if (tex != null) mat.mainTexture = tex;
                Color lit = Color.white;
                if (src.HasProperty("_Color")) lit = src.GetColor("_Color");
                lit = Color.Lerp(lit, new Color(0.97f, 0.97f, 0.99f, 1f), 0.2f);
                mat.SetColor("_Color", lit);
                Color shade = face
                    ? new Color(0.78f, 0.52f, 0.58f, 1f)
                    : hair
                        ? new Color(0.35f, 0.28f, 0.55f, 1f)
                        : new Color(0.42f, 0.4f, 0.65f, 1f);
                if (mat.HasProperty("_ShadeColor")) mat.SetColor("_ShadeColor", shade);
                if (mat.HasProperty("_MidColor")) mat.SetColor("_MidColor", face
                    ? new Color(0.94f, 0.84f, 0.86f, 1f)
                    : new Color(0.74f, 0.76f, 0.9f, 1f));
                if (mat.HasProperty("_ShadeThreshold")) mat.SetFloat("_ShadeThreshold", face ? -0.02f : 0.02f);
                if (mat.HasProperty("_MidThreshold")) mat.SetFloat("_MidThreshold", face ? 0.4f : 0.44f);
                if (mat.HasProperty("_ShadeSoft")) mat.SetFloat("_ShadeSoft", face ? 0.1f : 0.13f);
                if (mat.HasProperty("_OutlineWidth")) mat.SetFloat("_OutlineWidth", cut ? 0.002f : 0.0026f);
                if (mat.HasProperty("_OutlineColor")) mat.SetColor("_OutlineColor", new Color(0.16f, 0.12f, 0.14f, 1f));
                if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", new Color(0.78f, 0.9f, 1f, face ? 0.28f : 0.4f));
                if (mat.HasProperty("_RimPower")) mat.SetFloat("_RimPower", 3.4f);
                if (mat.HasProperty("_Specular")) mat.SetFloat("_Specular", hair ? 0.42f : (face ? 0.08f : 0.18f));
                if (mat.HasProperty("_Saturation")) mat.SetFloat("_Saturation", 1.1f);
                if (mat.HasProperty("_Brightness")) mat.SetFloat("_Brightness", 1.03f);
                if (mat.HasProperty("_Occlusion")) mat.SetFloat("_Occlusion", face ? 0.12f : 0.2f);
                if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.3f);
                EditorUtility.SetDirty(mat);
                next[i] = mat;
            }
            r.sharedMaterials = next;
        }
        AssetDatabase.SaveAssets();
    }

    static void ColorizeAnimeMap(GameObject arena)
    {
        Directory.CreateDirectory("Assets/Env/Mats");
        var lit = new System.Collections.Generic.Dictionary<string, Color>
        {
            { "render", new Color(0.94f, 0.9f, 0.84f) },
            { "concrete", new Color(0.48f, 0.54f, 0.68f) },
            { "timber", new Color(0.9f, 0.5f, 0.26f) },
            { "glass", new Color(0.4f, 0.72f, 0.95f) },
            { "sign", new Color(0.95f, 0.25f, 0.35f) },
            { "plastic", new Color(0.25f, 0.52f, 0.95f) },
            { "sash", new Color(0.82f, 0.86f, 0.94f) },
            { "steel", new Color(0.48f, 0.54f, 0.7f) },
            { "tile", new Color(0.34f, 0.38f, 0.5f) },
            { "tarmac", new Color(0.28f, 0.32f, 0.42f) },
            { "leaf", new Color(0.32f, 0.82f, 0.45f) },
            { "blossom", new Color(0.95f, 0.5f, 0.72f) },
        };
        var shade = new System.Collections.Generic.Dictionary<string, Color>
        {
            { "render", new Color(0.48f, 0.42f, 0.62f) },
            { "concrete", new Color(0.28f, 0.34f, 0.55f) },
            { "timber", new Color(0.45f, 0.2f, 0.22f) },
            { "glass", new Color(0.18f, 0.35f, 0.65f) },
            { "sign", new Color(0.48f, 0.08f, 0.2f) },
            { "plastic", new Color(0.12f, 0.25f, 0.65f) },
            { "sash", new Color(0.4f, 0.45f, 0.65f) },
            { "steel", new Color(0.22f, 0.26f, 0.45f) },
            { "tile", new Color(0.16f, 0.18f, 0.32f) },
            { "tarmac", new Color(0.14f, 0.16f, 0.3f) },
            { "leaf", new Color(0.12f, 0.38f, 0.28f) },
            { "blossom", new Color(0.58f, 0.22f, 0.48f) },
        };
        var mid = new System.Collections.Generic.Dictionary<string, Color>
        {
            { "render", new Color(0.82f, 0.78f, 0.86f) },
            { "concrete", new Color(0.4f, 0.46f, 0.6f) },
            { "timber", new Color(0.72f, 0.38f, 0.26f) },
            { "glass", new Color(0.32f, 0.55f, 0.82f) },
            { "sign", new Color(0.78f, 0.16f, 0.28f) },
            { "plastic", new Color(0.2f, 0.4f, 0.82f) },
            { "sash", new Color(0.66f, 0.7f, 0.84f) },
            { "steel", new Color(0.38f, 0.44f, 0.6f) },
            { "tile", new Color(0.26f, 0.3f, 0.42f) },
            { "tarmac", new Color(0.2f, 0.24f, 0.34f) },
            { "leaf", new Color(0.24f, 0.62f, 0.38f) },
            { "blossom", new Color(0.8f, 0.36f, 0.6f) },
        };
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/AnimeCel.shader")
                     ?? Shader.Find("GirlShooter/AnimeCel")
                     ?? Shader.Find("GirlShooter/Toon");
        foreach (var r in arena.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            var next = new Material[mats.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                string key = "concrete";
                string src = mats[i] != null ? mats[i].name.ToLowerInvariant() : "";
                string on = r.gameObject.name.ToLowerInvariant();
                string blob = src + " " + on;
                foreach (var kv in lit)
                {
                    if (blob.Contains(kv.Key)) { key = kv.Key; break; }
                }
                if (blob.Contains("cherry") || blob.Contains("blossom")) key = blob.Contains("bare") ? "timber" : "blossom";
                else if (blob.Contains("bike") || blob.Contains("bicycle")) key = "steel";
                else if (blob.Contains("ground") || blob.Contains("floor") || blob.Contains("road") || blob.Contains("tarmac")
                         || blob.Contains("street") || blob.Contains("pavement") || blob.Contains("yard") || blob.Contains("asphalt"))
                    key = "tarmac";
                else if (blob.Contains("glass") || blob.Contains("window")) key = "glass";
                else if (blob.Contains("desk") || blob.Contains("chair") || blob.Contains("timber") || blob.Contains("wood")) key = "timber";
                else if (blob.Contains("shop") || blob.Contains("ramen") || blob.Contains("book")) key = "render";
                // large nearly-horizontal meshes default to darker ground plate
                else if (r is MeshRenderer)
                {
                    var b = r.bounds;
                    if (b.size.y < 0.35f && b.size.x * b.size.z > 40f) key = "tarmac";
                }

                string path = "Assets/Env/Mats/anime_" + key + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(shader);
                    AssetDatabase.CreateAsset(mat, path);
                }
                mat.shader = shader;
                mat.SetColor("_Color", lit[key]);
                if (mat.HasProperty("_ShadeColor")) mat.SetColor("_ShadeColor", shade[key]);
                if (mat.HasProperty("_MidColor")) mat.SetColor("_MidColor", mid[key]);
                if (mat.HasProperty("_ShadeThreshold")) mat.SetFloat("_ShadeThreshold", 0.0f);
                if (mat.HasProperty("_MidThreshold")) mat.SetFloat("_MidThreshold", 0.42f);
                if (mat.HasProperty("_ShadeSoft")) mat.SetFloat("_ShadeSoft", 0.14f);
                if (mat.HasProperty("_OutlineWidth")) mat.SetFloat("_OutlineWidth", key == "blossom" || key == "leaf" ? 0.002f : 0.0026f);
                if (mat.HasProperty("_OutlineColor")) mat.SetColor("_OutlineColor", new Color(0.16f, 0.14f, 0.18f, 1f));
                if (mat.HasProperty("_Saturation")) mat.SetFloat("_Saturation", 1.1f);
                if (mat.HasProperty("_Brightness")) mat.SetFloat("_Brightness", 0.96f);
                if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", new Color(0.72f, 0.86f, 1f, 0.25f));
                if (mat.HasProperty("_RimPower")) mat.SetFloat("_RimPower", 3.4f);
                if (mat.HasProperty("_Occlusion")) mat.SetFloat("_Occlusion", 0.24f);
                if (mat.HasProperty("_Specular")) mat.SetFloat("_Specular", key == "glass" || key == "steel" ? 0.2f : 0.1f);
                Texture2D baked = null;
                if (key == "render") baked = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Env/AnimeTown/Textures/panel.png");
                else if (key == "concrete" || key == "tarmac") baked = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Env/AnimeTown/Textures/concrete.png");
                else if (key == "timber") baked = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Env/AnimeTown/Textures/wood.png");
                if (baked != null) mat.mainTexture = baked;
                else if (mats[i] != null)
                {
                    var tex = mats[i].mainTexture;
                    if (tex == null && mats[i].HasProperty("_MainTex")) tex = mats[i].GetTexture("_MainTex");
                    if (tex == null && mats[i].HasProperty("_BaseMap")) tex = mats[i].GetTexture("_BaseMap");
                    if (tex != null) mat.mainTexture = tex;
                }
                EditorUtility.SetDirty(mat);
                next[i] = mat;
            }
            r.sharedMaterials = next;
        }

        // Force the biggest ground slab onto darker tarmac so sky doesn't wash the floor
        MeshRenderer biggest = null;
        float best = 0f;
        foreach (var r in arena.GetComponentsInChildren<MeshRenderer>(true))
        {
            var b = r.bounds;
            if (b.size.y > 0.6f) continue;
            float area = b.size.x * b.size.z;
            if (area > best) { best = area; biggest = r; }
        }
        var tar = AssetDatabase.LoadAssetAtPath<Material>("Assets/Env/Mats/anime_tarmac.mat");
        if (biggest != null && tar != null && best > 20f)
        {
            var arr = biggest.sharedMaterials;
            for (int i = 0; i < arr.Length; i++) arr[i] = tar;
            biggest.sharedMaterials = arr;
        }
        AssetDatabase.SaveAssets();
    }
}
