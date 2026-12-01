using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class HarborStage
{
    sealed partial class District
    {
        public Transform Root { get; } = new GameObject("Harbor District").transform;
        public List<Vector3> Patrols { get; } = new List<Vector3>();
        public List<Vector3> Cover { get; } = new List<Vector3>();
        public Material Tracer { get; private set; }

        readonly System.Random random = new System.Random(2083);
        Material asphalt, sidewalk, wall, dark, metal, glass, lit, amber, white;
        Material water, waterGlint, skyline, wood, red, teal, sign, neonCoral, neonBlue;
        readonly Dictionary<Material, Material> nightWindows = new Dictionary<Material, Material>();
        Transform roads, blocks, props, backdrop;
        Texture2D concrete;

        public Material Material(string name, string hex, float smoothness, float metallic = 0f,
            Texture2D texture = null, float repeat = 1f)
        {
            string path = Art + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Standard")) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.color = Hex(hex);
            material.SetFloat("_Glossiness", smoothness);
            material.SetFloat("_Metallic", metallic);
            material.mainTexture = texture;
            material.mainTextureScale = new Vector2(repeat, repeat);
            EditorUtility.SetDirty(material);
            return material;
        }

        Material Glow(string name, string hex, float intensity)
        {
            string path = Art + name + ".mat";
            var shader = Shader.Find("GirlShooter/HarborEmissive");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.color = Hex(hex).linear * intensity;
            EditorUtility.SetDirty(material);
            return material;
        }

        static Color Hex(string s)
        {
            ColorUtility.TryParseHtmlString(s, out var color);
            return color;
        }

        public void Build()
        {
            concrete = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Env/AnimeTown/Textures/concrete.png");
            asphalt = TexturedStreet("Street · asphalt", "asphalt_02", "#CAD1E1", new Vector2(21f, 22f), 0.62f);
            asphalt.SetFloat("_Glossiness", 0.61f);
            sidewalk = TexturedStreet("Street · paving", "concrete_pavement_02", "#D2CBBE", new Vector2(12.8f, 8.1f), 0.43f);
            wall = Material("Facade · concrete", "#B3A49A", 0.25f, 0f, concrete, 2f);
            dark = Material("Steel · graphite", "#283D49", 0.36f, 0.25f);
            metal = Material("Steel · galvanized", "#708089", 0.49f, 0.32f);
            glass = Material("Glass · blue hour", "#416576", 0.72f, 0.23f);
            lit = Glow("Glass · lit interior", "#E1A977", 0.55f);
            amber = Glow("Light · amber", "#FFC191", 2.4f);
            white = Material("Paint · pearl", "#D7CFB7", 0.33f);
            water = Material("Harbor · water", "#366374", 0.87f, 0.28f);
            waterGlint = Material("Harbor · reflected light", "#638B91", 0.68f, 0.32f);
            skyline = Material("Harbor · skyline", "#5A7187", 0.35f, 0.03f);
            wood = Material("Street · cedar", "#9C6B50", 0.33f, 0f,
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Env/AnimeTown/Textures/wood.png"), 2f);
            red = Material("Paint · vermilion", "#A65442", 0.34f, 0.12f);
            teal = Material("Paint · harbor teal", "#44777B", 0.4f, 0.21f);
            sign = Glow("Sign · seafoam", "#60EBCD", 2.5f);
            neonCoral = Glow("Night · coral neon", "#FF527E", 2.3f);
            neonBlue = Glow("Night · ice neon", "#659DFF", 2.6f);

            string tracerPath = Art + "Tracer.mat";
            Tracer = AssetDatabase.LoadAssetAtPath<Material>(tracerPath);
            if (Tracer == null)
            {
                Tracer = new Material(Shader.Find("Sprites/Default"));
                AssetDatabase.CreateAsset(Tracer, tracerPath);
            }

            roads = NewGroup("Road and sidewalks", Root, Vector3.zero);
            blocks = NewGroup("Buildings", Root, Vector3.zero);
            props = NewGroup("Street furniture", Root, Vector3.zero);
            backdrop = NewGroup("Harbor and skyline", Root, Vector3.zero);

            Streets();
            Buildings();
            StreetFurniture();
            MarketPassage();
            FreightShed();
            NightCrossing();
            RainDetails();
            Waterfront();
            Lighting();

            foreach (var renderer in Root.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.gameObject.isStatic = true;
                if (renderer.transform.IsChildOf(backdrop)) renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        Material TexturedStreet(string name, string source, string tint, Vector2 tiling, float normalStrength)
        {
            string prefix = Art + "Surfaces/" + source;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "_diff_1k.jpg");
            string normalPath = prefix + "_nor_gl_1k.jpg";
            var importer = AssetImporter.GetAtPath(normalPath) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.anisoLevel = 8;
                importer.SaveAndReimport();
            }
            var mat = Material(name, tint, 0.27f, 0.015f, texture);
            mat.mainTextureScale = tiling;
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
            mat.SetFloat("_BumpScale", normalStrength);
            mat.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        void Streets()
        {
            Box(roads, "Asphalt and walkable ground", new Vector3(0f, -0.28f, 0f),
                new Vector3(62f, 0.56f, 66f), asphalt, true);
            for (int side = -1; side <= 1; side += 2)
            {
                foreach (float z in new[] { -23f, 0f, 23f })
                {
                    float length = z == 0 ? 14f : 15f;
                    Box(roads, "Paving block", new Vector3(side * 16.75f, 0.055f, z),
                        new Vector3(23.5f, 0.11f, length), sidewalk, true);
                    Box(roads, "Curb cap", new Vector3(side * 5.02f, 0.05f, z),
                        new Vector3(0.24f, 0.12f, length), wall);
                }
                Box(roads, "Side boundary", new Vector3(side * 30.6f, 0.66f, 0f),
                    new Vector3(0.6f, 1.32f, 65f), wall, true);
                Box(roads, "Road shoulder", new Vector3(side * 4.55f, 0.008f, 0f),
                    new Vector3(0.085f, 0.009f, 59f), white);
            }
            foreach (float z in new[] { -13.7f, 13.7f })
                for (int i = -5; i <= 5; i++)
                    Box(roads, "Zebra crossing", new Vector3(i * 0.77f, 0.012f, z),
                        new Vector3(0.35f, 0.01f, 1.45f), white);
            for (int i = -7; i <= 7; i++)
            {
                if (Mathf.Abs(i) == 3 || Mathf.Abs(i) == 4) continue;
                Box(roads, "Lane dash", new Vector3(0f, 0.009f, i * 4f),
                    new Vector3(0.085f, 0.01f, 1.75f), white);
            }
            foreach (float z in new[] { -32.45f, 32.45f })
            {
                Box(roads, "Harbor perimeter", new Vector3(0f, 0.68f, z),
                    new Vector3(61f, 1.36f, 0.72f), wall, true);
                Box(roads, "Harbor perimeter cap", new Vector3(0f, 1.38f, z),
                    new Vector3(61.2f, 0.12f, 0.86f), metal);
                for (int i = -14; i <= 14; i++)
                    Box(roads, "Railing post", new Vector3(i * 2.05f, 1.67f, z), new Vector3(0.055f, 0.6f, 0.07f), dark);
                Box(roads, "Railing handrail", new Vector3(0f, 1.97f, z), new Vector3(61f, 0.065f, 0.055f), dark);
            }

            Patrols.AddRange(new[]
            {
                new Vector3(-10f, 0.1f, 11f), new Vector3(2f, 0.1f, 22f),
                new Vector3(12f, 0.1f, 11f), new Vector3(23f, 0.1f, -10f),
                new Vector3(-14f, 0.1f, -11f), new Vector3(-22f, 0.1f, 10f),
                new Vector3(5.7f, 0.1f, 26f), new Vector3(-4f, 0.1f, 27f),
                new Vector3(12f, 0.1f, -11f), new Vector3(-3f, 0.1f, -19f),
                new Vector3(4f, 0.1f, 0f), new Vector3(-3.8f, 0.1f, 4.3f)
            });
        }

        void Buildings()
        {
            UrbanBlock("Breakwater Cafe", "Building_Small_1", -11.5f, -22.1f, 8.6f, 8.5f, 11.4f, "BREAKWATER", true);
            UrbanBlock("Signal Station", "Building_Medium_2_001", 13.3f, -23.4f, 10.1f, 13.2f, 13.2f, "SIGNAL 02", true);
            UrbanBlock("Commercial Hall", "Building_Large_2", -13.7f, 0.1f, 12.6f, 15.7f, 12.7f, "TIDE MARKET", true);
            UrbanBlock("Blue Hour Records", "Building_Medium_2_001", 11.7f, 0.6f, 8.0f, 11.4f, 11.2f, "BLUE HOUR", true);
            UrbanBlock("North Wharf Offices", "Building_Medium_2_001", -12.7f, 22.0f, 10.4f, 15.3f, 12.5f, "WHARF 06", true);
            UrbanBlock("Ferry Terminal", "Building_Small_1", 14.5f, 21.8f, 11.4f, 9.2f, 11.0f, "NORTH PIER", true);
            UrbanBlock("West engine works", "Building_Small_1", -24.8f, -24.0f, 7.2f, 8.0f, 10.0f, "", false);
            UrbanBlock("East service depot", "Building_Large_2", 24.9f, 0.3f, 7.8f, 13.7f, 11.0f, "", false);
            UrbanBlock("West exchange", "Building_Large_2", -25.2f, 11.2f, 6.7f, 14.8f, 11.2f, "", false);
            UrbanBlock("East freight office", "Building_Small_1", 25.4f, 17.8f, 7.4f, 8.7f, 11.0f, "", false);

            var terminal = NewGroup("Harbor exchange · distant landmark", backdrop, new Vector3(0f, -0.3f, 44.2f));
            LightImportedWindows(FitKit(terminal, "Building_Large_2", new Vector3(19f, 17.2f, 11f), Quaternion.identity));
            var terminalSign = NewGroup("Port exchange sign", terminal, new Vector3(0f, 4.6f, -5.7f));
            LitSign(terminalSign, "PORT EXCHANGE", 6.5f, 0.67f, sign, "#CBFFF2");
            var south = NewGroup("South pier frontage", backdrop, new Vector3(-6f, -1f, -45.8f));
            FitKit(south, "Building_Medium_2_001", new Vector3(13f, 10.6f, 9f), Quaternion.Euler(0f, 180f, 0f));
        }

        void UrbanBlock(string name, string asset, float x, float z, float width, float height, float depth,
            string lettering, bool frontage)
        {
            var root = NewGroup(name, blocks, new Vector3(x, 0.11f, z));
            float side = x < 0f ? 1f : -1f;
            LightImportedWindows(FitKit(root, asset, new Vector3(width, height, depth), Quaternion.Euler(0f, -side * 90f, 0f)));
            SolidVolume(root, "Building collision", new Vector3(0f, height * 0.46f, 0f),
                new Vector3(width - 0.6f, height * 0.92f, depth - 0.58f));
            if (!frontage) return;

            float front = side * width * 0.5f;
            Material glow = name.Contains("Records") ? neonCoral : (side > 0f ? amber : sign);
            string ink = name.Contains("Records") ? "#FFD4E7" : (side > 0f ? "#FFEFCE" : "#CEF9F8");
            var shopSign = NewGroup("Illuminated storefront", root, new Vector3(front + side * .29f, 2.8f, -2.1f));
            shopSign.localRotation = Quaternion.Euler(0f, side > 0f ? -90f : 90f, 0f);
            LitSign(shopSign, lettering, 3.28f, 0.5f, glow, ink);
            Box(shopSign, "Under-eave lamp", new Vector3(0f, -.27f, -.11f),
                new Vector3(2.86f, .035f, .18f), amber);
            NightLight(root, "Shop window spill", new Vector3(front + side * .65f, 2.13f, -2.1f),
                LightType.Point, "#FFC291", 2.1f, 5.3f);
            NightLight(root, "Sign colour on masonry", new Vector3(front + side * .82f, 3.12f, -2.1f),
                LightType.Point, ink, 1.15f, 4.35f);

            if (name.Contains("Records") || name.Contains("Cafe") || name.Contains("Signal"))
            {
                var blade = NewGroup("Projecting night sign", root,
                    new Vector3(front + side * .77f, 4.65f, -depth * .28f));
                string shortName = name.Contains("Records") ? "R\nE\nC" : (name.Contains("Cafe") ? "C\nA\nF\nE" : "02");
                Box(blade, "Sign bracket", new Vector3(-side * .51f, .64f, 0f), new Vector3(1.1f,.09f,.11f), metal);
                Box(blade, "Sign bracket", new Vector3(-side * .51f, -.64f, 0f), new Vector3(1.1f,.09f,.11f), metal);
                LitSign(blade, shortName, .55f, 1.72f, glow, ink, true);
                NightLight(root, "Blade sign spill", blade.localPosition + new Vector3(side * .25f, 0f, -.13f),
                    LightType.Point, name.Contains("Records") ? "#FF599E" : ink, 1.35f, 4.5f);
            }

            var condensers = NewGroup("Exterior HVAC", root, new Vector3(front + side * 0.17f, 3.4f, 2.2f));
            FitKit(condensers, "Prop_ACUnit", new Vector3(0.4f, 0.54f, 0.81f), Quaternion.Euler(0f, side * 90f, 0f));
        }

        static GameObject FitKit(Transform root, string asset, Vector3 size, Quaternion rotation)
        {
            string extension = asset.StartsWith("tree") || asset == "bush" || asset == "delivery-van" ? ".glb" : ".gltf";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "CityKit/" + asset + extension);
            if (prefab == null) throw new System.InvalidOperationException("City Kit asset failed to import: " + asset);
            var pivot = NewGroup("Model placement", root, Vector3.zero);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            model.transform.SetParent(pivot, false);
            model.transform.localRotation = rotation;
            var renderers = model.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0) throw new System.InvalidOperationException("City Kit contains no geometry: " + asset);
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            Vector3 source = bounds.size;
            if (source.x < 0.01f || source.y < 0.01f || source.z < 0.01f)
                throw new System.InvalidOperationException("Unexpected City Kit bounds: " + asset);
            Vector3 factor = new Vector3(size.x / source.x, size.y / source.y, size.z / source.z);
            pivot.localScale = factor;
            pivot.localPosition = -Vector3.Scale(new Vector3(bounds.center.x - root.position.x, bounds.min.y - root.position.y,
                bounds.center.z - root.position.z), factor);
            return model;
        }

        void LightImportedWindows(GameObject model)
        {
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var source = materials[i];
                    if (source == null) continue;
                    string name = source.name;
                    if (!name.Contains("FakeInterior_1") && !name.Contains("FakeInterior_2")) continue;
                    if (!nightWindows.TryGetValue(source, out var glow))
                    {
                        string path = Art + "Window " + model.name + " " + name + ".mat";
                        glow = AssetDatabase.LoadAssetAtPath<Material>(path);
                        var shader = Shader.Find("GirlShooter/HarborEmissive");
                        if (glow == null)
                        {
                            glow = new Material(shader);
                            AssetDatabase.CreateAsset(glow, path);
                        }
                        glow.shader = shader;
                        glow.mainTexture = source.mainTexture;
                        glow.mainTextureScale = source.mainTextureScale;
                        glow.mainTextureOffset = source.mainTextureOffset;
                        glow.color = Hex(name.Contains("_1") ? "#FFC695" : "#B1D4FF") * 1.85f;
                        EditorUtility.SetDirty(glow);
                        nightWindows.Add(source, glow);
                    }
                    materials[i] = glow;
                }
                renderer.sharedMaterials = materials;
            }
        }

        void LitSign(Transform root, string text, float width, float height, Material glow, string ink,
            bool vertical = false)
        {
            Box(root, "Lightbox backing", Vector3.zero, new Vector3(width, height, .13f), dark);
            Box(root, "Neon top", new Vector3(0f, height * .47f, -.077f), new Vector3(width, .027f, .025f), glow);
            Box(root, "Neon bottom", new Vector3(0f, -height * .47f, -.077f), new Vector3(width, .027f, .025f), glow);
            for (int side = -1; side <= 1; side += 2)
                Box(root, "Neon side", new Vector3(width * .49f * side, 0f, -.077f),
                    new Vector3(.027f, height * .92f, .026f), glow);
            Label(root, text, new Vector3(0f, 0f, -.094f), 0f, ink, vertical ? .088f : Mathf.Min(.092f, width * .0215f));
        }

        static Light NightLight(Transform root, string name, Vector3 position, LightType type, string tint,
            float intensity, float range)
        {
            var light = NewGroup(name, root, position).gameObject.AddComponent<Light>();
            light.type = type;
            light.color = Hex(tint);
            light.intensity = intensity;
            light.range = range;
            return light;
        }

        void NightCrossing()
        {
            var gate = NewGroup("Night checkpoint lighting", props, Vector3.zero);
            Vector3 foot = new Vector3(-5.13f, 0.1f, -21.35f);
            Cylinder(gate, "Pier floodlight post", foot + Vector3.up * 1.98f, 0.086f, 3.96f, metal, Quaternion.identity);
            var housing = Box(gate, "Pier floodlight housing", foot + new Vector3(.16f,3.84f,0f),
                new Vector3(.38f,.19f,.31f), dark);
            Box(gate, "Amber floodlight face", housing.localPosition + new Vector3(.19f,-.057f,0f),
                new Vector3(.026f,.087f,.229f), amber);
            var west = NightLight(gate, "Checkpoint amber flood", foot + new Vector3(.37f,3.75f,0f),
                LightType.Spot, "#FFCDA0", 4.35f, 14.8f);
            west.transform.rotation = Quaternion.LookRotation(new Vector3(4.8f, -3.3f, -2.8f));
            west.spotAngle = 88f;
            west.innerSpotAngle = 59f;
            west.shadows = LightShadows.Soft;
            west.shadowStrength = 0.7f;
            var east = NightLight(gate, "Checkpoint blue fill", new Vector3(3.8f, 3.2f, -25.8f),
                LightType.Spot, "#94B9FF", 1.62f, 11.4f);
            east.transform.rotation = Quaternion.LookRotation(new Vector3(-4f, -2.7f, 2.5f));
            east.spotAngle = 91f;
            east.innerSpotAngle = 61f;
            var post = NewGroup("Port gate lightbox", props, new Vector3(-4.7f, 1.3f, -28.3f));
            post.localRotation = Quaternion.Euler(0f, 196f, 0f);
            LitSign(post, "PIER   04", 1.68f, .36f, neonBlue, "#D2E9FF");
            Box(post, "Sign mount", new Vector3(0f, -.67f, 0f), new Vector3(.076f, 1.3f, .09f), dark);
            NightLight(gate, "Gate sign cast", new Vector3(-4.6f, 1.4f, -28.4f), LightType.Point, "#78A1FF", 1.15f, 4.3f);
        }

        static void SolidVolume(Transform root, string name, Vector3 center, Vector3 size)
        {
            var go = NewGroup(name, root, center).gameObject;
            go.AddComponent<BoxCollider>().size = size;
        }

        static void Label(Transform root, string value, Vector3 point, float yaw, string color, float size)
        {
            var group = NewGroup("Lettering · " + value, root, point);
            group.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var label = group.gameObject.AddComponent<TextMesh>();
            label.text = value;
            label.fontSize = 64;
            label.characterSize = size;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = Hex(color);
            label.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        void StreetFurniture()
        {
            foreach (float z in new[] { -27f, -18f, -5f, 7f, 18f, 28f })
            {
                StreetLamp(-5.92f, z);
                StreetLamp(5.92f, z + 1.2f);
            }

            Planter(-6.35f, -28.4f);
            Planter(6.6f, -17.6f);
            Planter(-6.6f, -3.4f);
            Planter(6.55f, 4.8f);
            Planter(-6.55f, 19.3f);
            Planter(7.1f, 28.7f);
            Cargo(-2.65f, -16.1f, false);
            Cargo(2.8f, -7.5f, true);
            Cargo(-2.55f, 2.4f, false);
            Cargo(2.25f, 9.7f, false);
            Cargo(-2.7f, 20.6f, true);
            Cargo(15.4f, -9.9f, true);
            Cargo(-17.5f, -11.3f, false);
            Cargo(-17.6f, 10.2f, true);
            Cargo(16.6f, 10.5f, false);
            Cargo(22f, 26.6f, true);
            ServiceVan(3.53f, -20.7f);

            for (int side = -1; side <= 1; side += 2)
            {
                Box(props, "Bench seat", new Vector3(side * 7.07f, 0.48f, -24.9f),
                    new Vector3(0.44f, 0.08f, 1.34f), wood);
                Box(props, "Bench back", new Vector3(side * 7.31f, 0.72f, -24.9f),
                    new Vector3(0.08f, 0.33f, 1.34f), wood);
                for (int i = -1; i <= 1; i += 2)
                    Box(props, "Bench foot", new Vector3(side * 7.07f, 0.28f, -24.9f + i * 0.49f),
                        new Vector3(0.31f, 0.38f, 0.085f), metal);
                for (int i = 0; i < 3; i++)
                {
                    var bollard = NewGroup("Cast-iron bollard", props, new Vector3(side * (5.35f + i * 0.75f), .09f, -14.45f));
                    FitKit(bollard, "Prop_Bollard", new Vector3(.19f, .73f, .19f), Quaternion.identity);
                    SolidVolume(bollard, "Bollard collision", Vector3.up * .36f, new Vector3(.17f,.72f,.17f));
                }
            }
        }

        void StreetLamp(float x, float z)
        {
            var lamp = NewGroup("Street lamp", props, new Vector3(x, 0.1f, z));
            float side = x > 0f ? -1f : 1f;
            Cylinder(lamp, "Post foot", new Vector3(0f, 0.2f, 0f), 0.24f, 0.4f, dark, Quaternion.identity);
            Cylinder(lamp, "Post", new Vector3(0f, 2.3f, 0f), 0.09f, 4.25f, metal, Quaternion.identity);
            Box(lamp, "Cantilever", new Vector3(side * 0.33f, 4.39f, 0f), new Vector3(0.77f, 0.075f, 0.07f), dark);
            Box(lamp, "Fixture", new Vector3(side * 0.69f, 4.35f, 0f), new Vector3(0.42f, 0.12f, 0.28f), dark);
            bool warm = x < 0f;
            Vector3 bulb = new Vector3(side * 0.69f, 4.265f, 0f);
            Box(lamp, "Diffuser", bulb, new Vector3(0.37f, 0.035f, 0.23f), warm ? amber : neonBlue);
            var light = NightLight(lamp, "Street pool", bulb - Vector3.up * .08f, LightType.Spot,
                warm ? "#FFD1A8" : "#A1C9FF", warm ? 3.3f : 2.65f, 11.2f);
            light.transform.rotation = Quaternion.LookRotation(new Vector3(side * .42f, -1f, .03f));
            light.spotAngle = 99f;
            light.innerSpotAngle = 57f;
            if (z < -14f || Mathf.Abs(z) < 8f)
            {
                light.shadows = LightShadows.Soft;
                light.shadowStrength = 0.61f;
            }
        }

        void Planter(float x, float z)
        {
            var group = NewGroup("Streetside rain garden", props, new Vector3(x, 0.1f, z));
            int variant = 1 + random.Next(3);
            var basin = NewGroup("Steel rain basin", group, Vector3.zero);
            FitKit(basin, "Prop_Planter_Single", new Vector3(1.28f, 0.51f, 1.62f), Quaternion.identity);
            SolidVolume(group, "Planter collision", Vector3.up * 0.25f, new Vector3(1.28f, 0.5f, 1.62f));
            var tree = NewGroup("Pavement tree", group, Vector3.up * 0.43f);
            FitKit(tree, "tree" + variant, new Vector3(2.35f, 3.15f + 0.32f * variant, 2.25f),
                Quaternion.Euler(0f, random.Next(360), 0f));
            var brush = NewGroup("Underplanting", group, new Vector3(0f, 0.42f, 0.34f));
            FitKit(brush, "bush", new Vector3(1.03f, 0.43f, 0.81f), Quaternion.identity);
        }

        void MarketPassage()
        {
            var group = NewGroup("Covered market passage", props, new Vector3(17.9f, 0.02f, -11.6f));
            Box(group, "Raised loading platform", new Vector3(0f, 0.19f, 0f),
                new Vector3(7.25f, 0.54f, 3.38f), sidewalk, true);
            foreach (int side in new[] { -1, 1 })
            {
                var ramp = Box(group, "Access ramp", new Vector3(side * 4.58f, 0.17f, 0f),
                    new Vector3(2.14f, 0.13f, 3.18f), sidewalk, true);
                ramp.localRotation = Quaternion.Euler(0f, 0f, -side * 11.5f);
                float x = side * 3.35f;
                Box(group, "Canopy stanchion", new Vector3(x, 1.78f, 1.36f),
                    new Vector3(0.14f, 3.16f, 0.14f), dark, true);
                Box(group, "Canopy stanchion", new Vector3(x, 1.78f, -1.36f),
                    new Vector3(0.14f, 3.16f, 0.14f), dark, true);
                Box(group, "Safety rail", new Vector3(side * 1.8f, 1.22f, 1.37f),
                    new Vector3(2.8f, 0.085f, 0.09f), metal);
            }
            var canopy = Box(group, "Standing seam canopy", new Vector3(0f, 3.36f, 0f),
                new Vector3(7.56f, 0.16f, 3.67f), teal);
            canopy.localRotation = Quaternion.Euler(6f, 0f, 0f);
            for (int i = -8; i <= 8; i++)
                Box(canopy, "Raised seam", new Vector3(i * 0.054f, 0.51f, 0f),
                    new Vector3(0.003f, 0.24f, 0.98f), dark);
            Box(group, "Port route lightbox", new Vector3(0f, 2.99f, -1.43f),
                new Vector3(3.8f, 0.37f, 0.14f), dark);
            Label(group, "HARBOR LINE   /   02", new Vector3(0f, 2.99f, -1.51f), 0f, "#A4E8E2", 0.063f);
            Box(group, "Platform striplight", new Vector3(0f, 3.14f, -0.59f),
                new Vector3(3.75f, 0.06f, 0.08f), sign);
            var lamp = NewGroup("Canopy fill", group, new Vector3(0f, 2.92f, 0f)).gameObject.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = 7.3f;
            lamp.intensity = 2.75f;
            lamp.color = Hex("#A9E2EA");
            Cover.Add(new Vector3(17.5f, 0.48f, -12.6f));
            Patrols.Add(new Vector3(18.5f, 0.48f, -11.45f));
        }

        void ServiceVan(float x, float z)
        {
            var van = NewGroup("Harbor service van", props, new Vector3(x, 0f, z));
            FitKit(van, "delivery-van", new Vector3(2.14f, 2.19f, 4.5f), Quaternion.Euler(0f, 180f, 0f));
            SolidVolume(van, "Coachwork collision", new Vector3(0f, 1.05f, 0f), new Vector3(1.83f, 2.1f, 4.09f));
            Cover.Add(new Vector3(x, 0.06f, z + 2.62f));
            Cover.Add(new Vector3(x, 0.06f, z - 2.62f));
            Cover.Add(new Vector3(x - 1.50f, 0.06f, z));
        }

        void Cargo(float x, float z, bool large)
        {
            var root = NewGroup(large ? "Freight case" : "Concrete barricade", props, new Vector3(x, 0.02f, z));
            float width = large ? 2.18f : 1.93f;
            float h = large ? 1.38f : 0.98f;
            float depth = large ? 1.16f : 0.68f;
            Box(root, "Solid body", Vector3.up * (h * 0.5f), new Vector3(width, h, depth), large ? teal : wall, true);
            Box(root, "Skid", Vector3.up * 0.07f, new Vector3(width + 0.12f, 0.14f, depth + 0.20f), dark);
            Box(root, "Top rail", Vector3.up * h, new Vector3(width + 0.055f, 0.09f, depth + 0.055f), metal);
            for (int i = -3; i <= 3; i++)
                Box(root, "Vertical rib", new Vector3(i * 0.285f, h * 0.49f, -depth * 0.5f - 0.027f),
                    new Vector3(large ? 0.1f : 0.15f, large ? h * 0.77f : 0.24f, 0.045f), large ? dark : (i % 2 == 0 ? red : white));
            Cover.Add(new Vector3(x, 0.1f, z - depth * 0.5f - 0.64f));
            Cover.Add(new Vector3(x, 0.1f, z + depth * 0.5f + 0.64f));
            Cover.Add(new Vector3(x + width * 0.5f + 0.68f, 0.1f, z));
        }

        void RainDetails()
        {
            const string path = Art + "Street puddles.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("GirlShooter/HarborPuddles"));
                AssetDatabase.CreateAsset(material, path);
            }
            var puddles = new (float X, float Z, float W, float L)[]
            {
                (-1.0f,-24.4f,4.05f,4.55f), (1.27f,-20.2f,2.65f,6.4f), (-3.1f,-18.2f,2.65f,5.0f),
                (3.12f,-18.1f,2.65f,7.1f), (-0.1f,-12.3f,3.85f,5.45f), (1.25f,-5.7f,4.4f,6.6f),
                (-3.45f,-2.2f,2.5f,6.1f), (2.46f,2.0f,4.1f,6.8f), (0.4f,11.1f,3.35f,4.1f),
                (-1.1f,17.35f,3.6f,4.45f), (3.65f,24.05f,1.45f,6.1f), (-3.3f,28.25f,1.9f,3.85f),
                (18.45f,-14.2f,4.2f,2f), (16.3f,-8.1f,3.45f,2.25f)
            };
            foreach (var patch in puddles)
            {
                var puddle = Primitive(roads, PrimitiveType.Quad, "Reflective rainwater", new Vector3(patch.X, .019f, patch.Z),
                    new Vector3(patch.W, patch.L, 1f), material);
                puddle.localRotation = Quaternion.Euler(90f, 0f, (float)random.NextDouble() * 8f - 4f);
                puddle.gameObject.layer = 4;
                puddle.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            foreach (float z in new[] { -26f, -19f, -9f, 2f, 11f, 21f, 29f })
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var drain = NewGroup("Storm drain", roads, new Vector3(side * 4.63f, 0.017f, z));
                    Box(drain, "Drain housing", Vector3.zero, new Vector3(0.36f, 0.02f, 0.55f), dark);
                    for (int slot = -3; slot <= 3; slot++)
                        Box(drain, "Grating", new Vector3(0f, 0.013f, slot * 0.069f),
                            new Vector3(0.32f, 0.009f, 0.019f), metal);
                }
            }
        }

        void Waterfront()
        {
            Box(backdrop, "Outer harbor water", new Vector3(0f, -1.2f, 0f),
                new Vector3(245f, 0.32f, 245f), water);
            for (int i = 0; i < 115; i++)
            {
                float x = ((float)random.NextDouble() - 0.5f) * 150f;
                float z = (i % 2 == 0 ? 1f : -1f) * (36f + (float)random.NextDouble() * 66f);
                Box(backdrop, "Water reflection", new Vector3(x, -1.033f, z),
                    new Vector3(0.7f + (float)random.NextDouble() * 6f, 0.012f, 0.04f), waterGlint);
            }
            for (int i = 0; i < 34; i++)
            {
                float x = -97f + 6f * i;
                float h = 5f + (float)random.NextDouble() * 24f;
                float z = (i % 2 == 0 ? 1f : -1f) * (68f + (float)random.NextDouble() * 19f);
                Box(backdrop, "Distant tower", new Vector3(x, h * 0.5f - 1f, z),
                    new Vector3(4.8f, h, 4.3f), skyline);
                for (float y = 3.5f; y < h - 1f; y += 3.3f)
                    Box(backdrop, "Distant windows", new Vector3(x, y, z - Mathf.Sign(z) * 2.18f),
                        new Vector3(3.2f, 0.19f, 0.10f), random.NextDouble() < 0.5 ? lit : glass);
            }
            Crane(-15f, 46f, 1f);
            Crane(18f, 51f, -1f);
            Crane(17f, -48f, 1f);
        }

        void Crane(float x, float z, float side)
        {
            var root = NewGroup("Pier gantry crane", backdrop, new Vector3(x, -0.8f, z));
            Box(root, "Pier", new Vector3(0f, 0.15f, 0f), new Vector3(7f, 0.63f, 5.6f), wall);
            for (int i = -1; i <= 1; i += 2)
            {
                Box(root, "Gantry leg", new Vector3(i * 1.8f, 5.6f, 0f), new Vector3(0.32f, 11.2f, 0.32f), red);
                var diagonal = Box(root, "Gantry bracing", new Vector3(0f, 7.4f, i * 0.21f),
                    new Vector3(0.16f, 4.9f, 0.16f), red);
                diagonal.localRotation = Quaternion.Euler(0f, 0f, i * 47f);
            }
            Box(root, "Crane trolly beam", new Vector3(side * 3f, 11.1f, 0f), new Vector3(12.7f, 0.4f, 0.45f), red);
            Box(root, "Suspension cable", new Vector3(side * 6.1f, 8.9f, 0f), new Vector3(0.06f, 4.2f, 0.06f), dark);
            Box(root, "Crane hook", new Vector3(side * 6.1f, 6.75f, 0f), new Vector3(0.27f, 0.32f, 0.17f), metal);
            Box(root, "Crane beacon", new Vector3(0f, 11.49f, 0f), new Vector3(0.18f, 0.2f, 0.16f), amber);
        }

        void Lighting()
        {
            var sun = new GameObject("Blue moon key light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.26f;
            sun.color = Hex("#A5C3FF");
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.6f;
            sun.transform.rotation = Quaternion.Euler(31f, 151f, 0f);
            RenderSettings.sun = sun;

            string path = Art + "Midnight sky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            var skyShader = Shader.Find("GirlShooter/HarborSky");
            if (sky == null)
            {
                sky = new Material(skyShader);
                AssetDatabase.CreateAsset(sky, path);
            }
            sky.shader = skyShader;
            sky.SetColor("_Zenith", Hex("#081029"));
            sky.SetColor("_Horizon", Hex("#253758"));
            sky.SetColor("_HarborGlow", Hex("#60416D"));
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#657FAF");
            RenderSettings.ambientEquatorColor = Hex("#4F6086");
            RenderSettings.ambientGroundColor = Hex("#28344E");
            RenderSettings.ambientIntensity = 0.67f;
            RenderSettings.reflectionIntensity = 0.34f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Hex("#293854");
            RenderSettings.fogStartDistance = 19f;
            RenderSettings.fogEndDistance = 134f;
        }
    }
}
