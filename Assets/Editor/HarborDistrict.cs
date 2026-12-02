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
        Material water, waterGlint, skyline, wood, red, teal, sign, neonCoral, neonBlue, neonViolet;
        Material holoBannerMat, vendingHeaderMat, gateBoardMat, containerPlateMat, darkTextured, barrierConc;
        Material canCyanMat, canCoralMat, canGoldMat, truckBodyMat, containerBodyMat, tireMat, sandbagMat;
        readonly Dictionary<Material, Material> nightWindows = new Dictionary<Material, Material>();
        readonly Dictionary<Material, Material> vanMaterials = new Dictionary<Material, Material>();
        Transform roads, blocks, props, backdrop;
        Texture2D concrete;

        public Material Material(string name, string hex, float smoothness, float metallic = 0f,
            Texture2D texture = null, float repeat = 1f, bool nightSurface = false)
        {
            string path = Art + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            var targetShader = Shader.Find(nightSurface ? "GirlShooter/AnimeNightSurface" : "Standard");
            if (material == null)
            {
                material = new Material(targetShader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = targetShader;
            material.color = Hex(hex);
            material.SetFloat("_Glossiness", smoothness);
            material.SetFloat("_Metallic", metallic);
            if (nightSurface)
            {
                material.SetFloat("_Wetness", 0.35f);
                material.SetColor("_MoonRim", Hex("#4C93FF"));
            }
            material.mainTexture = texture;
            material.mainTextureScale = new Vector2(repeat, repeat);
            EditorUtility.SetDirty(material);
            return material;
        }

        public Material Practical(string name, string tint, float intensity) => Glow(name, tint, intensity);

        Material Glow(string name, string hex, float intensity, Texture2D tex = null)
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
            material.mainTexture = tex;
            material.color = Hex(hex).linear * intensity;
            EditorUtility.SetDirty(material);
            return material;
        }

        Material Hologram(string name, string hex, float intensity, Texture2D tex)
        {
            string path = Art + name + ".mat";
            var shader = Shader.Find("GirlShooter/AnimeHologram");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.mainTexture = tex;
            material.SetColor("_Color", Hex(hex).linear * intensity);
            material.SetFloat("_Alpha", 0.88f);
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
            asphalt = TexturedStreet("Street · asphalt", "asphalt_02", "#9DA8C2", new Vector2(21f, 22f), 0.45f, true);
            asphalt.SetFloat("_Glossiness", 0.50f);
            asphalt.SetFloat("_Wetness", 0.58f);
            sidewalk = TexturedStreet("Street · paving", "concrete_pavement_02", "#B4B4C6", new Vector2(12.8f, 8.1f), 0.44f, true);
            sidewalk.SetFloat("_Wetness", 0.32f);

            wall = Material("Facade · concrete", "#757A88", 0.34f, 0.05f, concrete, 2f, true);
            dark = Material("Steel · graphite", "#1F2630", 0.46f, 0.42f, null, 1f, true);
            darkTextured = Material("Steel · textured graphite", "#1F2630", 0.44f, 0.40f, concrete, 2f, true);
            barrierConc = TexturedStreet("Barrier · weathered concrete", "concrete_pavement_02", "#8E929E", new Vector2(1.4f, 1.0f), 0.35f, true);
            metal = Material("Steel · galvanized", "#5E6E7E", 0.58f, 0.54f, null, 1f, true);
            glass = Material("Glass · blue hour", "#1D2C3A", 0.85f, 0.35f);
            lit = Glow("Glass · lit interior", "#F2BF78", 1.15f);
            amber = Glow("Light · amber", "#FFA252", 1.90f);
            white = Material("Paint · pearl", "#848B98", 0.34f, 0.05f, null, 1f, true);
            water = Material("Harbor · water", "#122238", 0.92f, 0.36f);
            waterGlint = Glow("Harbor · reflected light", "#52D6FF", 1.15f);
            skyline = Material("Harbor · skyline", "#202A3B", 0.44f, 0.14f, null, 1f, true);
            wood = Material("Street · cedar", "#725245", 0.36f, 0f,
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Env/AnimeTown/Textures/wood.png"), 2f, true);
            red = Material("Paint · vermilion", "#92363E", 0.42f, 0.18f, null, 1f, true);
            teal = Material("Paint · harbor teal", "#2A4D5A", 0.46f, 0.28f, null, 1f, true);
            sign = Glow("Sign · seafoam", "#4ED8FF", 1.75f);
            neonCoral = Glow("Night · coral neon", "#FF5C7C", 1.70f);
            neonBlue = Glow("Night · ice neon", "#5CCBFF", 1.65f);
            neonViolet = Glow("Night · violet neon", "#AE6CFF", 1.65f);

            var bannerTex = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "NeonArt/Sign_HoloBanner.png");
            holoBannerMat = Hologram("Night · Holo Banner", "#FFFFFF", 0.95f, bannerTex);
            var vendingTex = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "NeonArt/Sign_VendingHeader.png");
            vendingHeaderMat = Glow("Night · Vending Header", "#FFFFFF", 0.92f, vendingTex);
            var gateTex = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "NeonArt/Sign_NeonHarbor.png");
            gateBoardMat = Glow("Night · Gate Board", "#FFFFFF", 0.92f, gateTex);
            var plateTex = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "NeonArt/Sign_Container04.png");
            containerPlateMat = Glow("Night · Container Plate", "#FFFFFF", 0.80f, plateTex);

            canCyanMat = Material("Vending · can cyan", "#2CA4D8", 0.65f, 0.45f, null, 1f, true);
            canCoralMat = Material("Vending · can coral", "#CC3648", 0.65f, 0.45f, null, 1f, true);
            canGoldMat = Material("Vending · can gold", "#DFAA36", 0.68f, 0.55f, null, 1f, true);
            truckBodyMat = Material("Patrol · truck slate", "#223044", 0.52f, 0.42f, concrete, 2f, true);
            containerBodyMat = Material("Freight · steel slate", "#243448", 0.42f, 0.36f, concrete, 2.2f, true);
            tireMat = Material("Patrol · tire rubber", "#101218", 0.24f, 0.06f, null, 1f, true);
            sandbagMat = Material("Barrier · sandbag", "#564E40", 0.22f, 0.02f, concrete, 3f, true);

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
            RangeProps();
            NightCrossing();
            RainDetails();
            Waterfront();
            Lighting();

            foreach (var renderer in Root.GetComponentsInChildren<MeshRenderer>())
            {
                if (renderer.GetComponentInParent<HarborExplosive>() != null) continue;
                renderer.gameObject.isStatic = true;
                if (renderer.transform.IsChildOf(backdrop)) renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        Material TexturedStreet(string name, string source, string tint, Vector2 tiling, float normalStrength, bool nightSurface = true)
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
            var mat = Material(name, tint, 0.34f, 0.04f, texture, 1f, nightSurface);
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
            ArchitecturalMaterials();
            Arcade("South quay · Lantern House", -7.65f, -22.6f, 10.5f, 7.30f, 8.30f, 4, 2, "LANTERN HOUSE", true);
            UrbanBlock("Signal Station", "Building_Medium_2_001", 13.3f, -23.4f, 10.1f, 13.2f, 13.2f, "SIGNAL 02", true);
            Arcade("West quay · Tide Market arcade", -7.96f, .4f, 14.1f, 11.4f, 13.4f, 5, 3, "TIDE MARKET", true);
            Arcade("East quay · Moonlit Customs arcade", 7.93f, .8f, 13.08f, 8.20f, 11.6f, 5, 3, "MOONLIT CUSTOMS", false);
            UrbanBlock("North Wharf Offices", "Building_Medium_2_001", -12.7f, 22.0f, 10.4f, 15.3f, 12.5f, "WHARF 06", true);
            Arcade("North quay · Ferry offices", 8.40f, 21.9f, 11.54f, 10.08f, 9.62f, 4, 2, "FERRY OFFICES", false);
            UrbanBlock("West engine works", "Building_Small_1", -24.8f, -24.0f, 7.2f, 8.0f, 10.0f, "", false);
            UrbanBlock("East service depot", "Building_Large_2", 24.9f, 0.3f, 7.8f, 13.7f, 11.0f, "", false);
            UrbanBlock("West exchange", "Building_Large_2", -25.2f, 11.2f, 6.7f, 14.8f, 11.2f, "", false);
            UrbanBlock("East freight office", "Building_Small_1", 25.4f, 17.8f, 7.4f, 8.7f, 11.0f, "", false);

            // Grounded Architectural & Industrial Signage on Arcade & Building Facades
            NeonBillboard(blocks, "Billboard · Tide Market", "Sign_TideMarket.png",
                new Vector3(-5.78f, 4.35f, 0.4f), new Vector3(4.1f, 2.05f, 0.14f), Quaternion.Euler(0f, -90f, 0f),
                "#E8B066", 0.9f);
            NeonBillboard(blocks, "Billboard · Mecha Bay", "Sign_Mecha.png",
                new Vector3(5.82f, 4.35f, 1.0f), new Vector3(4.1f, 2.05f, 0.14f), Quaternion.Euler(0f, 90f, 0f),
                "#98C4E2", 0.9f);
            NeonBillboard(blocks, "Billboard · Tactical Armory", "Sign_Supply.png",
                new Vector3(-5.80f, 5.45f, -22.2f), new Vector3(3.6f, 1.80f, 0.14f), Quaternion.Euler(0f, -90f, 0f),
                "#C8CED8", 0.85f);
            NeonBillboard(blocks, "Blade · Dockside Lounge", "Sign_Arcade.png",
                new Vector3(-5.32f, 5.2f, -5.6f), new Vector3(1.15f, 2.30f, 0.12f), Quaternion.Euler(0f, -90f, 0f),
                "#D87A7E", 0.85f);
            NeonBillboard(blocks, "Blade · Night Roasters", "Sign_Cafe.png",
                new Vector3(5.35f, 5.0f, -4.8f), new Vector3(1.15f, 2.30f, 0.12f), Quaternion.Euler(0f, 90f, 0f),
                "#E4AF6C", 0.85f);

            // Subtle jewel-toned violet-rose architectural uplights on arcades (rich depth, zero road glare)
            foreach (var (lx, ly, lz, tint) in new[]
            {
                (-5.45f, 4.10f, -21.0f, "#FF6894"),
                (5.45f, 4.40f, -2.5f, "#B06CFF"),
                (-5.45f, 4.50f, 2.8f, "#B06CFF"),
                (5.45f, 4.20f, 19.5f, "#FF6894")
            })
            {
                var up = NightLight(blocks, "Facade jewel uplight", new Vector3(lx, ly, lz),
                    LightType.Point, tint, 1.45f, 9.5f);
                up.shadows = LightShadows.None;
                up.renderMode = LightRenderMode.Auto;
            }

            FerryWorks();
            var south = NewGroup("South pier frontage", backdrop, new Vector3(-6f, -1f, -45.8f));
            FitKit(south, "Building_Medium_2_001", new Vector3(13f, 10.6f, 9f), Quaternion.Euler(0f, 180f, 0f));
        }

        void NeonBillboard(Transform parent, string name, string texFile, Vector3 pos, Vector3 size,
            Quaternion rot, string glowHex, float intensity, bool addSpot = false)
        {
            var group = NewGroup(name, parent, pos);
            group.localRotation = rot;
            Box(group, "Sign casing", Vector3.zero, size, darkTextured);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "NeonArt/" + texFile);
            var mat = Glow("NeonSign · " + texFile, "#FFFFFF", 0.82f, tex);
            var face = Primitive(group, PrimitiveType.Quad, "Neon face", new Vector3(0f, 0f, -size.z * 0.55f),
                new Vector3(size.x * 0.94f, size.y * 0.90f, 1f), mat);
            face.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            var spill = NightLight(group, "Billboard glow", new Vector3(0f, -0.2f, -0.85f),
                LightType.Point, glowHex, intensity, 5.2f);
            spill.renderMode = LightRenderMode.Auto;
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
            if (name.Contains("Signal"))
            {
                NeonBillboard(root, "Billboard · Signal 02", "Sign_Signal02.png",
                    new Vector3(front + side * .32f, 3.60f, -2.0f), new Vector3(3.2f, 1.55f, 0.14f),
                    Quaternion.Euler(0f, side > 0f ? -90f : 90f, 0f), "#70CEFA", 1.0f);
                NeonBillboard(root, "Blade · Harbor Beacon", "Sign_HoloBanner.png",
                    new Vector3(front + side * .88f, 4.9f, -depth * .28f), new Vector3(0.95f, 1.95f, 0.12f),
                    Quaternion.Euler(0f, side > 0f ? -90f : 90f, 0f), "#80D2F4", 0.85f);
            }
            else if (name.Contains("Wharf"))
            {
                NeonBillboard(root, "Billboard · North Wharf 06", "Sign_Supply.png",
                    new Vector3(front + side * .32f, 2.95f, -1.9f), new Vector3(3.4f, 1.65f, 0.14f),
                    Quaternion.Euler(0f, side > 0f ? -90f : 90f, 0f), "#E8B066", 1.0f);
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

        GameObject PlaceGlbProp(Transform parent, string name, string glbFile, Vector3 pos, Quaternion rot,
            Vector3 scale, bool warmAccent = false)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Meshes/" + glbFile);
            if (prefab == null) throw new System.InvalidOperationException("Missing Blender prop: " + glbFile);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;

            foreach (var ren in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = ren.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string mn = mats[i].name;
                    if (mn.Contains("Vending_Header")) mats[i] = vendingHeaderMat;
                    else if (mn.Contains("Vending_CanCyan")) mats[i] = canCyanMat;
                    else if (mn.Contains("Vending_CanCoral")) mats[i] = canCoralMat;
                    else if (mn.Contains("Vending_CanGold")) mats[i] = canGoldMat;
                    else if (mn.Contains("Vending_Dark")) mats[i] = dark;
                    else if (mn.Contains("Truck_Body")) mats[i] = truckBodyMat;
                    else if (mn.Contains("Truck_Trim")) mats[i] = darkTextured;
                    else if (mn.Contains("Truck_Glass")) mats[i] = glass;
                    else if (mn.Contains("Truck_Tire")) mats[i] = tireMat;
                    else if (mn.Contains("Truck_Rim")) mats[i] = metal;
                    else if (mn.Contains("Truck_Headlight")) mats[i] = amber;
                    else if (mn.Contains("Truck_Taillight")) mats[i] = neonCoral;
                    else if (mn.Contains("Truck_LightbarCyan")) mats[i] = sign;
                    else if (mn.Contains("Truck_LightbarAmber")) mats[i] = amber;
                    else if (mn.Contains("Truck_Lightbar")) mats[i] = sign;
                    else if (mn.Contains("Container_Plate")) mats[i] = containerPlateMat;
                    else if (mn.Contains("Container_Body")) mats[i] = containerBodyMat;
                    else if (mn.Contains("Container_Rail")) mats[i] = darkTextured;
                    else if (mn.Contains("Container_Latch") || mn.Contains("Canister_Brass")) mats[i] = metal;
                    else if (mn.Contains("Barrier_Sandbag")) mats[i] = sandbagMat;
                    else if (mn.Contains("Prop_HoloBanner")) mats[i] = holoBannerMat;
                    else if (mn.Contains("Gate_SignBoard")) mats[i] = gateBoardMat;
                    else if (mn.Contains("Gate_CyanNeon")) mats[i] = sign;
                    else if (mn.Contains("Barrier_Light") || mn.Contains("Kiosk_Amber")) mats[i] = amber;
                    else if (mn.Contains("Gate_MagentaNeon")) mats[i] = amber;
                    else if (mn.Contains("Kiosk_Pink")) mats[i] = neonCoral;
                    else if (mn.Contains("Kiosk_Holo")) mats[i] = holoBannerMat;
                    else if (mn.Contains("Prop_LampGlow") || mn.Contains("Vending_Neon")) mats[i] = warmAccent ? amber : sign;
                    else if (mn.Contains("Canister_GlowCore")) mats[i] = Glow("Canister · glow core", "#FF6828", 2.8f);
                    else if (mn.Contains("Canister_Red")) mats[i] = red;
                    else if (mn.Contains("Barrier_Armor")) mats[i] = barrierConc;
                    else if (mn.Contains("Steel") || mn.Contains("Dark") || mn.Contains("Body") || mn.Contains("Metal"))
                        mats[i] = darkTextured;
                    else if (mn.Contains("Alloy") || mn.Contains("Silver") || mn.Contains("Trim"))
                        mats[i] = metal;
                }
                ren.sharedMaterials = mats;
            }
            return go;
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
                        glow.color = Hex(name.Contains("_1") ? "#E5AC6E" : "#8EBAD8") * 1.15f;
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
            Box(root, "Neon top", new Vector3(0f, height * .47f, -.077f), new Vector3(width, .030f, .028f), glow);
            Box(root, "Neon bottom", new Vector3(0f, -height * .47f, -.077f), new Vector3(width, .030f, .028f), glow);
            for (int side = -1; side <= 1; side += 2)
                Box(root, "Neon side", new Vector3(width * .49f * side, 0f, -.077f),
                    new Vector3(.030f, height * .92f, .028f), glow);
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
            var gate = NewGroup("Night checkpoint & neon arch", props, Vector3.zero);
            // Dramatic overhead Neon Archway Gate framing the avenue
            var arch = PlaceGlbProp(gate, "Neon Harbor Arch Gate", "NeonArchGate.glb",
                new Vector3(0f, 0.02f, -15.2f), Quaternion.identity, Vector3.one);
            SolidVolume(arch.transform, "Left arch pier collision", new Vector3(-5.85f, 3.0f, 0f), new Vector3(0.95f, 6.0f, 1.05f));
            SolidVolume(arch.transform, "Right arch pier collision", new Vector3(5.85f, 3.0f, 0f), new Vector3(0.95f, 6.0f, 1.05f));

            var archDown = NightLight(gate, "Arch checkpoint downlight", new Vector3(0f, 6.1f, -15.2f),
                LightType.Spot, "#FFE0BA", 2.6f, 13.0f);
            archDown.transform.rotation = Quaternion.LookRotation(new Vector3(0f, -1.0f, 0.12f));
            archDown.spotAngle = 68f;
            archDown.innerSpotAngle = 36f;
            archDown.shadows = LightShadows.Soft;
            archDown.shadowStrength = 0.65f;

            // Second glowing arch near North Plaza
            PlaceGlbProp(gate, "North Neon Arch", "NeonArchGate.glb",
                new Vector3(0f, 0.02f, 14.8f), Quaternion.identity, Vector3.one);

            // Interactive Explosive Energy Canisters near enemy combat lanes
            var canisters = NewGroup("Explosive Energy Canisters", props, Vector3.zero);
            Vector3[] canisterPositions = {
                new Vector3(-1.85f, 0.02f, -11.6f),
                new Vector3(2.75f, 0.02f, -6.2f),
                new Vector3(-2.40f, 0.02f, 1.2f),
                new Vector3(2.15f, 0.02f, 8.8f),
                new Vector3(-1.90f, 0.02f, 18.4f),
                new Vector3(15.2f, 0.02f, -10.8f)
            };
            for (int i = 0; i < canisterPositions.Length; i++)
            {
                var c = PlaceGlbProp(canisters, "Explosive Canister " + (i + 1), "ExplosiveCanister.glb",
                    canisterPositions[i], Quaternion.Euler(0f, i * 47f, 0f), Vector3.one);
                c.layer = 0;
                foreach (var child in c.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 0;
                var col = c.AddComponent<CapsuleCollider>();
                col.radius = 0.34f;
                col.height = 1.18f;
                col.center = new Vector3(0f, 0.59f, 0f);
                c.AddComponent<HarborExplosive>();
            }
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
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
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

            // Overhead draped utility catenary cables across Pier Avenue
            foreach (float cz in new[] { -18.2f, -4.8f, 7.2f, 18.4f })
            {
                const int segs = 10;
                for (int s = 0; s < segs; s++)
                {
                    float t0 = s / (float)segs;
                    float t1 = (s + 1) / (float)segs;
                    float x0 = Mathf.Lerp(-5.85f, 5.85f, t0);
                    float x1 = Mathf.Lerp(-5.85f, 5.85f, t1);
                    float y0 = 5.45f - 0.55f * Mathf.Sin(t0 * Mathf.PI);
                    float y1 = 5.45f - 0.55f * Mathf.Sin(t1 * Mathf.PI);
                    BoxBeam(props, "Overhead power cable", new Vector3(x0, y0, cz), new Vector3(x1, y1, cz + 0.12f), 0.024f, dark);
                }
            }

            // Glowing Anime Vending Machines & Holo Kiosks along sidewalks
            Vector3[] vendingPos = {
                new Vector3(-5.95f, 0.11f, -18.2f),
                new Vector3(6.05f, 0.11f, -10.0f),
                new Vector3(-6.15f, 0.11f, 5.2f),
                new Vector3(6.05f, 0.11f, 16.5f)
            };
            for (int i = 0; i < vendingPos.Length; i++)
            {
                bool leftSide = vendingPos[i].x < 0f;
                var vm = PlaceGlbProp(props, "Anime Vending Machine " + (i + 1), "VendingMachine_Anime.glb",
                    vendingPos[i], Quaternion.Euler(0f, leftSide ? 90f : -90f, 0f), Vector3.one, warmAccent: i % 2 == 1);
                SolidVolume(vm.transform, "Vending collision", new Vector3(0f, 1.0f, 0f), new Vector3(1.1f, 2.0f, 0.72f));
                NightLight(vm.transform, "Vending practical spill", new Vector3(0f, 1.15f, -0.75f),
                    LightType.Point, i % 2 == 0 ? "#C8DEF0" : "#FFE4C0", 0.85f, 4.5f);
            }

            Vector3[] kioskPos = {
                new Vector3(5.65f, 0.11f, -22.8f),
                new Vector3(-5.65f, 0.11f, -8.8f),
                new Vector3(5.65f, 0.11f, 10.6f)
            };
            for (int i = 0; i < kioskPos.Length; i++)
            {
                var k = PlaceGlbProp(props, "Holo Kiosk " + (i + 1), "HoloKiosk.glb",
                    kioskPos[i], Quaternion.Euler(0f, kioskPos[i].x < 0f ? -85f : 85f, 0f), Vector3.one);
                SolidVolume(k.transform, "Kiosk collision", new Vector3(0f, 1.1f, 0f), new Vector3(0.88f, 2.2f, 0.42f));
                NightLight(k.transform, "Kiosk glow", new Vector3(0f, 1.3f, 0f),
                    LightType.Point, "#C8DEF0", 0.85f, 4.5f);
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
            bool warm = (x < 0f) ^ (Mathf.Abs(z) > 12f && Mathf.Abs(z) < 22f);
            Quaternion rot = x > 0f ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            var lamp = PlaceGlbProp(props, "Harbor Street Lamp", "StreetLamp_Anime.glb",
                new Vector3(x, 0.1f, z), rot, Vector3.one, warmAccent: warm);
            Vector3 bulbLocal = new Vector3(0.92f, 4.58f, 0f);
            var light = NightLight(lamp.transform, "Street pool", bulbLocal, LightType.Spot,
                warm ? "#FFA054" : "#48D8FF", warm ? 4.0f : 3.7f, 15.8f);
            light.transform.localRotation = Quaternion.LookRotation(new Vector3(0.28f, -1f, 0.02f));
            light.spotAngle = 96f;
            light.innerSpotAngle = 48f;
            if (z < -14f || Mathf.Abs(z) < 8f)
            {
                light.shadows = LightShadows.Soft;
                light.shadowStrength = .55f;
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
            NeonBillboard(group, "Sign · Market Transit", "Sign_MarketTransit.png",
                new Vector3(0f, 3.04f, -1.48f), new Vector3(3.7f, 1.52f, 0.12f), Quaternion.identity, "#70CEFA", 0.85f);
            Box(group, "Platform striplight", new Vector3(0f, 3.14f, -0.59f),
                new Vector3(3.75f, 0.06f, 0.08f), sign);
            var lamp = NewGroup("Canopy fill", group, new Vector3(0f, 2.92f, 0f)).gameObject.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = 8.5f;
            lamp.intensity = 1.8f;
            lamp.color = Hex("#C8DFEE");
            Cover.Add(new Vector3(17.5f, 0.48f, -12.6f));
            Patrols.Add(new Vector3(18.5f, 0.48f, -11.45f));
        }

        void ServiceVan(float x, float z)
        {
            var van = NewGroup("Harbor patrol truck", props, new Vector3(x, 0.01f, z));
            PlaceGlbProp(van, "3D Patrol Truck", "PatrolTruck_3D.glb",
                Vector3.zero, Quaternion.Euler(0f, 180f, 0f), new Vector3(0.98f, 1.0f, 0.96f));
            var beaconGlow = NightLight(van, "Patrol roof beacon", new Vector3(0f, 2.35f, -0.68f),
                LightType.Point, "#62D2FF", 1.15f, 5.2f);
            beaconGlow.renderMode = LightRenderMode.Auto;
            SolidVolume(van, "Coachwork collision", new Vector3(0f, 1.05f, 0f), new Vector3(1.92f, 2.1f, 4.35f));
            Cover.Add(new Vector3(x, 0.06f, z + 2.62f));
            Cover.Add(new Vector3(x, 0.06f, z - 2.62f));
            Cover.Add(new Vector3(x - 1.50f, 0.06f, z));
        }

        void Cargo(float x, float z, bool large)
        {
            var root = NewGroup(large ? "Freight case" : "Tactical barricade", props, new Vector3(x, 0.02f, z));
            float width = large ? 2.18f : 2.00f;
            float depth = large ? 1.16f : 0.66f;
            if (large) TransitCase(root, width, 1.38f, depth);
            else
            {
                var barrier = PlaceGlbProp(root, "Beveled Tactical Barrier", "TacticalBarrier_Beveled.glb",
                    Vector3.zero, Quaternion.identity, Vector3.one);
                SolidVolume(barrier.transform, "Barrier collision", new Vector3(0f, 0.49f, 0f), new Vector3(2.0f, 0.98f, 0.62f));
            }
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
                (-1.0f,-24.4f,4.45f,4.95f), (1.27f,-20.2f,3.05f,6.8f), (-3.1f,-18.2f,2.95f,5.4f),
                (3.12f,-18.1f,3.05f,7.5f), (-0.1f,-12.3f,4.25f,5.85f), (1.25f,-5.7f,4.8f,7.0f),
                (-3.45f,-2.2f,2.9f,6.4f), (2.46f,2.0f,4.4f,7.1f), (0.4f,11.1f,3.85f,4.5f),
                (-1.1f,17.35f,4.0f,4.95f), (3.65f,24.05f,1.85f,6.4f), (-3.3f,28.25f,2.3f,4.25f),
                (18.45f,-14.2f,4.4f,2.3f), (16.3f,-8.1f,3.85f,2.55f)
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
            for (int i = 0; i < 140; i++)
            {
                float x = ((float)random.NextDouble() - 0.5f) * 155f;
                float z = (i % 2 == 0 ? 1f : -1f) * (36f + (float)random.NextDouble() * 68f);
                Material glintMat = i % 6 == 0 ? neonCoral : (i % 4 == 0 ? amber : waterGlint);
                Box(backdrop, "Water reflection", new Vector3(x, -1.033f, z),
                    new Vector3(0.8f + (float)random.NextDouble() * 5.2f, 0.014f, 0.045f), glintMat);
            }
            for (int i = 0; i < 34; i++)
            {
                float x = -97f + 6f * i;
                float h = 7f + (float)random.NextDouble() * 28f;
                float z = (i % 2 == 0 ? 1f : -1f) * (68f + (float)random.NextDouble() * 19f);
                Box(backdrop, "Distant tower", new Vector3(x, h * 0.5f - 1f, z),
                    new Vector3(4.9f, h, 4.4f), skyline);
                Box(backdrop, "Rooftop parapet", new Vector3(x, h - 1.08f, z - Mathf.Sign(z) * 2.19f),
                    new Vector3(4.9f, 0.28f, 0.22f), dark);
                Box(backdrop, "Rooftop penthouse", new Vector3(x + 0.6f, h - 0.55f, z),
                    new Vector3(2.2f, 0.9f, 1.8f), dark);
                if (i % 3 == 0 && h > 16f)
                {
                    Box(backdrop, "Comms mast", new Vector3(x - 1.1f, h + 0.6f, z), new Vector3(0.14f, 3.2f, 0.14f), metal);
                    Box(backdrop, "Aviation beacon", new Vector3(x - 1.1f, h + 2.25f, z),
                        new Vector3(0.28f, 0.28f, 0.28f), neonCoral);
                }
                for (float y = 3.5f; y < h - 2f; y += 3.1f)
                    Box(backdrop, "Distant windows", new Vector3(x, y, z - Mathf.Sign(z) * 2.21f),
                        new Vector3(3.4f, 0.22f, 0.11f),
                        random.NextDouble() < 0.35 ? lit : glass);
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
            Box(root, "Crane beacon", new Vector3(0f, 11.49f, 0f), new Vector3(0.24f, 0.24f, 0.20f), neonCoral);
        }

        void Lighting()
        {
            var moon = new GameObject("Moonlight Key").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.intensity = 0.60f;
            moon.color = Hex("#C8DDFC");
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.72f;
            moon.shadowNormalBias = 0.28f;
            moon.transform.rotation = Quaternion.Euler(36f, 214f, 0f);
            RenderSettings.sun = moon;

            string path = Art + "Midnight Anime Sky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            var skyShader = Shader.Find("GirlShooter/HarborSky");
            if (sky == null)
            {
                sky = new Material(skyShader);
                AssetDatabase.CreateAsset(sky, path);
            }
            sky.shader = skyShader;
            sky.SetColor("_Zenith", Hex("#070C22"));
            sky.SetColor("_Horizon", Hex("#18234C"));
            sky.SetColor("_HarborGlow", Hex("#3A225C"));
            EditorUtility.SetDirty(sky);

            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#2A3E68");
            RenderSettings.ambientEquatorColor = Hex("#1E2C4E");
            RenderSettings.ambientGroundColor = Hex("#10182C");
            RenderSettings.ambientIntensity = 0.96f;
            RenderSettings.reflectionIntensity = 0.82f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Hex("#0D152B");
            RenderSettings.fogStartDistance = 46f;
            RenderSettings.fogEndDistance = 190f;
        }
    }
}
