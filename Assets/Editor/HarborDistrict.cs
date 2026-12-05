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
        Material asphalt, sidewalk, apronAsphalt, apronPaving, wall, dark, metal, glass, lit, amber, white;
        Material water, wood, red, teal, sign, neonCoral;
        Material holoBannerMat, vendingHeaderMat, containerPlateMat, darkTextured, barrierConc;
        Material canCyanMat, canCoralMat, canGoldMat, truckBodyMat, containerBodyMat, tireMat, sandbagMat;
        Transform roads, blocks, props, backdrop, quays;
        Texture2D concrete;

        public Material Material(string name, string hex, float smoothness, float metallic = 0f,
            Texture2D texture = null, float repeat = 1f, bool styledSurface = true)
        {
            string path = Art + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            var targetShader = Shader.Find(styledSurface ? "GirlShooter/Harbor Surface" : "Standard");
            if (material == null)
            {
                material = new Material(targetShader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = targetShader;
            material.color = Hex(hex);
            material.SetFloat("_Glossiness", smoothness);
            material.SetFloat("_Metallic", metallic);
            if (styledSurface)
            {
                material.SetFloat("_AlbedoStrength", .68f);
                material.SetFloat("_WorldUVScale", 0f);
                material.SetFloat("_Variation", .20f);
                material.SetFloat("_Weathering", 0f);
                material.SetFloat("_UseNormal", 0f);
                material.SetFloat("_UseMask", 0f);
                material.DisableKeyword("_HARBOR_NORMAL");
                material.DisableKeyword("_HARBOR_MASK");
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
            asphalt = TexturedStreet("Street · asphalt", "asphalt_02", "#2B3038", new Vector2(21f, 22f), .26f);
            asphalt.SetFloat("_Glossiness", .34f);
            asphalt.SetFloat("_WorldUVScale", .72f);
            asphalt.SetFloat("_Variation", .36f);
            sidewalk = TexturedStreet("Street · paving", "concrete_pavement_02", "#9A9488", new Vector2(12.8f, 8.1f), .30f);
            sidewalk.SetFloat("_Glossiness", .25f);

            apronAsphalt = TexturedStreet("Pier04/South apron asphalt", "asphalt_02", "#3B4048", Vector2.one, .38f);
            apronAsphalt.SetFloat("_Glossiness", .30f);
            apronAsphalt.SetFloat("_WorldUVScale", .72f);
            apronAsphalt.SetFloat("_Variation", .32f);
            apronAsphalt.SetFloat("_AlbedoStrength", .86f);
            apronPaving = TexturedStreet("Pier04/South apron paving", "concrete_pavement_02",
                "#A69E8C", new Vector2(12.8f, 8.1f), .36f);
            apronPaving.SetFloat("_Glossiness", .24f);

            wall = Material("Facade · concrete", "#A49D8C", .19f, 0f, concrete, 2f);
            wall.SetFloat("_Weathering", .10f);
            dark = Material("Steel · graphite", "#43494A", .25f, .42f, null, 1f);
            darkTextured = Material("Steel · textured graphite", "#474B49", .29f, .38f, concrete, 2f);
            barrierConc = TexturedStreet("Barrier · weathered concrete", "concrete_pavement_02", "#A4A092", new Vector2(1.4f, 1.0f), .24f);
            metal = Material("Steel · galvanized", "#8D9390", .43f, .63f, null, 1f);
            glass = Material("Glass · blue hour", "#34424B", .66f, .13f);
            lit = Glow("Glass · lit interior", "#F3D09D", .90f);
            amber = Glow("Light · amber", "#FFD09B", 1.26f);
            white = Material("Paint · pearl", "#B6B1A0", .18f, 0f, null, 1f);
            const string waterPath = Pier + "Afternoon tidal water.mat";
            water = AssetDatabase.LoadAssetAtPath<Material>(waterPath);
            if (water == null)
            {
                water = new Material(Shader.Find("GirlShooter/Harbor Water"));
                AssetDatabase.CreateAsset(water, waterPath);
            }
            water.color = Hex("#114B5C");
            EditorUtility.SetDirty(water);
            wood = Material("Street · cedar", "#725245", 0.36f, 0f,
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Env/AnimeTown/Textures/wood.png"), 2f);
            red = Material("Paint · vermilion", "#9C4940", .28f, 0f, null, 1f);
            teal = Material("Paint · harbor teal", "#52706E", .29f, 0f, null, 1f);
            sign = Glow("Sign · seafoam", "#BDD3C9", .85f);
            neonCoral = Glow("Night · coral neon", "#DF7156", .80f);

            var bannerTex = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "NeonArt/Sign_HoloBanner.png");
            holoBannerMat = Hologram("Night · Holo Banner", "#FFFFFF", 0.95f, bannerTex);
            var vendingTex = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "NeonArt/Sign_VendingHeader.png");
            vendingHeaderMat = Glow("Night · Vending Header", "#FFFFFF", 0.92f, vendingTex);
            var plateTex = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "NeonArt/Sign_Container04.png");
            containerPlateMat = Glow("Night · Container Plate", "#FFFFFF", 0.80f, plateTex);

            canCyanMat = Material("Vending · can cyan", "#2CA4D8", 0.65f, 0.45f, null, 1f);
            canCoralMat = Material("Vending · can coral", "#CC3648", 0.65f, 0.45f, null, 1f);
            canGoldMat = Material("Vending · can gold", "#DFAA36", 0.68f, 0.55f, null, 1f);
            truckBodyMat = Material("Patrol · truck slate", "#4E625C", .37f, .05f, concrete, 2f);
            containerBodyMat = Material("Freight · steel slate", "#63817C", .27f, .06f, concrete, 2.2f);
            tireMat = Material("Patrol · tire rubber", "#272829", .12f, 0f, null, 1f);
            sandbagMat = Material("Barrier · sandbag", "#564E40", 0.22f, 0.02f, concrete, 3f);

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
            backdrop = NewGroup("Distant harbor and skyline", Root, Vector3.zero);
            quays = NewGroup("Working waterfront", Root, Vector3.zero);

            PierMaterials();
            Streets();
            Buildings();
            SouthWallPrint();
            StreetFurniture();
            MarketPassage();
            EastBreakwater();
            FreightShed();
            RangeProps();
            CustomsCrossing();
            LoadingApron();
            RoadDrainage();
            Waterfront();
            DayLighting();

            foreach (var renderer in Root.GetComponentsInChildren<MeshRenderer>())
            {
                if (renderer.GetComponentInParent<HarborExplosive>() != null) continue;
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
            var mat = Material(name, tint, .23f, 0f, texture);
            mat.mainTextureScale = tiling;
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
            mat.SetFloat("_BumpScale", normalStrength);
            mat.SetFloat("_UseNormal", 1f);
            mat.EnableKeyword("_HARBOR_NORMAL");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        void Streets()
        {
            var roadCollision = Box(roads, "Asphalt and walkable ground", new Vector3(0f, -0.28f, 0f),
                new Vector3(62f, 0.56f, 66f), asphalt, true);
            roadCollision.GetComponent<MeshRenderer>().enabled = false;
            RoadRenderTiles();
            for (int side = -1; side <= 1; side += 2)
            {
                foreach (float z in new[] { -23f, 0f, 23f })
                {
                    float length = z == 0 ? 14f : 15f;
                    Box(roads, "Paving block", new Vector3(side * 16.75f, 0.055f, z),
                        new Vector3(23.5f, 0.11f, length), z < 0f ? apronPaving : sidewalk, true);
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
            UrbanBlock("Signal Station", "Signal Exchange Block", 13.3f, -23.4f, 10.1f, 13.2f, 13.2f, "SIGNAL 02", true);
            Arcade("West quay · Tide Market arcade", -7.96f, .4f, 14.1f, 11.4f, 13.4f, 5, 3, "TIDE MARKET", true);
            Arcade("East quay · Moonlit Customs arcade", 7.93f, .8f, 13.08f, 8.20f, 11.6f, 5, 3, "MOONLIT CUSTOMS", false);
            UrbanBlock("North Wharf Offices", "Customs Services Block", -12.7f, 22.0f, 10.4f, 15.3f, 12.5f, "WHARF 06", true);
            Arcade("North quay · Ferry offices", 8.40f, 21.9f, 11.54f, 10.08f, 9.62f, 4, 2, "FERRY OFFICES", false);
            UrbanBlock("West engine works", "Tide Market Block", -24.8f, -24.0f, 7.2f, 8.0f, 10.0f, "", false);
            UrbanBlock("East service depot", "Customs Services Block", 24.9f, 0.3f, 7.8f, 13.7f, 11.0f, "", false);
            UrbanBlock("West exchange", "Signal Exchange Block", -25.2f, 11.2f, 6.7f, 14.8f, 11.2f, "", false);
            UrbanBlock("East freight office", "Tide Market Block", 25.4f, 17.8f, 7.4f, 8.7f, 11.0f, "", false);

            DaySign(blocks, "Market", new Vector3(-6.08f, 3.46f, .41f),
                new Vector2(3.25f, .78f), Quaternion.Euler(0f, -90f, 0f));
            DaySign(blocks, "Customs", new Vector3(6.45f, 3.62f, 1.02f),
                new Vector2(3.27f, .79f), Quaternion.Euler(0f, 90f, 0f));

            FerryWorks();
            var south = NewGroup("South pier frontage", backdrop, new Vector3(-6f, -1f, -45.8f));
            Borough(south, "Signal Exchange Block", Vector3.forward * 2f,
                Quaternion.Euler(0f, 180f, 0f), 13f, 9f, 10.6f);
        }

        void NeonBillboard(Transform parent, string name, string texFile, Vector3 pos, Vector3 size,
            Quaternion rot)
        {
            var group = NewGroup(name, parent, pos);
            group.localRotation = rot;
            Box(group, "Sign casing", Vector3.zero, size, darkTextured);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "NeonArt/" + texFile);
            var mat = Glow("NeonSign · " + texFile, "#FFFFFF", .56f, tex);
            var face = Primitive(group, PrimitiveType.Quad, "Neon face", new Vector3(0f, 0f, -size.z * 0.55f),
                new Vector3(size.x * 0.94f, size.y * 0.90f, 1f), mat);
            face.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        void UrbanBlock(string name, string asset, float x, float z, float width, float height, float depth,
            string lettering, bool frontage)
        {
            var root = NewGroup(name, blocks, new Vector3(x, 0.11f, z));
            float side = x < 0f ? 1f : -1f;
            Borough(root, asset, new Vector3(side * width * .5f, 0f, 0f),
                Quaternion.Euler(0f, -side * 90f, 0f), depth, width, height);
            SolidVolume(root, "Building collision", new Vector3(0f, height * 0.46f, 0f),
                new Vector3(width - 0.6f, height * 0.92f, depth - 0.58f));
            if (!frontage) return;

            float front = side * width * 0.5f;
            DaySign(root, name.Contains("Signal") ? "Customs" : "North",
                new Vector3(front + side * 1.03f, 3.47f, -1.9f),
                new Vector2(2.72f, .69f), Quaternion.Euler(0f, side > 0f ? -90f : 90f, 0f));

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
                    else if (mn.Contains("Barrier_Light") || mn.Contains("Kiosk_Amber")) mats[i] = amber;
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

        void CustomsCrossing()
        {
            var gate = NewGroup("South customs checkpoint", props, Vector3.zero);
            SouthCheckpoint(gate);

            // Interactive Explosive Energy Canisters near enemy combat lanes
            var canisters = NewGroup("Explosive Energy Canisters", props, Vector3.zero);
            const string blastPath = Art + "Canister Blast.mat";
            var blastSurface = AssetDatabase.LoadAssetAtPath<Material>(blastPath);
            if (blastSurface == null)
            {
                blastSurface = new Material(Shader.Find("GirlShooter/Canister Blast"));
                AssetDatabase.CreateAsset(blastSurface, blastPath);
            }
            var debrisSurface = Material("Canister shell fragment", "#51453C", .37f, .28f);
            var debrisMesh = ArchitectureMesh("Canister folded shell fragment", FoldedCanisterFragment);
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
                c.AddComponent<HarborExplosive>().Configure(blastSurface, debrisSurface, debrisMesh);
            }
        }

        static Mesh FoldedCanisterFragment()
        {
            var mesh = new Mesh { name = "Folded canister shell fragment" };
            mesh.vertices = new[]
            {
                new Vector3(-.39f,-.12f,-.21f), new Vector3(.49f,-.17f,-.22f),
                new Vector3(.26f,.35f,.20f), new Vector3(-.31f,.11f,.37f),
                new Vector3(.03f,-.21f,.11f)
            };
            mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up, Vector2.one * .5f };
            mesh.triangles = new[] { 0,2,1, 0,3,2, 0,4,3, 0,1,4, 1,2,4, 2,3,4 };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        static void SolidVolume(Transform root, string name, Vector3 center, Vector3 size)
        {
            var go = NewGroup(name, root, center).gameObject;
            go.AddComponent<BoxCollider>().size = size;
        }

        static Transform Label(Transform root, string value, Vector3 point, float yaw, string color, float size)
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
            return group;
        }

        void StreetFurniture()
        {
            foreach (float z in new[] { -27f, -18f, -5f, 7f, 18f, 28f })
            {
                StreetLamp(-5.92f, z);
                StreetLamp(5.92f, z + 1.2f);
            }

            // Overhead 3-wire ZZZ Sixth-Street catenary powerline bundles, pole cross-arms & sidewalk feeders
            foreach (float cz in new[] { -18.2f, -4.8f, 7.2f, 18.4f })
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Box(props, "Utility pole cross-arm", new Vector3(side * 5.85f, 5.42f, cz),
                        new Vector3(0.11f, 0.12f, 0.96f), metal);
                    for (int ins = -1; ins <= 1; ins++)
                        Cylinder(props, "Ceramic line insulator", new Vector3(side * 5.85f, 5.51f, cz + ins * 0.34f),
                            0.06f, 0.09f, white, Quaternion.identity);
                }

                for (int wire = 0; wire < 3; wire++)
                {
                    float zOff = (wire - 1) * 0.34f;
                    float sag = wire == 1 ? 0.62f : 0.48f;
                    const int segs = 10;
                    for (int s = 0; s < segs; s++)
                    {
                        float t0 = s / (float)segs;
                        float t1 = (s + 1) / (float)segs;
                        float x0 = Mathf.Lerp(-5.85f, 5.85f, t0);
                        float x1 = Mathf.Lerp(-5.85f, 5.85f, t1);
                        float y0 = 5.52f - sag * Mathf.Sin(t0 * Mathf.PI);
                        float y1 = 5.52f - sag * Mathf.Sin(t1 * Mathf.PI);
                        BoxBeam(props, "Overhead power cable", new Vector3(x0, y0, cz + zOff), new Vector3(x1, y1, cz + zOff), 0.020f, dark);
                    }
                }
            }
            for (int side = -1; side <= 1; side += 2)
            {
                float[] poles = { -18.2f, -4.8f, 7.2f, 18.4f };
                for (int p = 0; p < poles.Length - 1; p++)
                {
                    for (int s = 0; s < 6; s++)
                    {
                        float t0 = s / 6f, t1 = (s + 1) / 6f;
                        float z0 = Mathf.Lerp(poles[p], poles[p + 1], t0);
                        float z1 = Mathf.Lerp(poles[p], poles[p + 1], t1);
                        float y0 = 5.52f - 0.36f * Mathf.Sin(t0 * Mathf.PI);
                        float y1 = 5.52f - 0.36f * Mathf.Sin(t1 * Mathf.PI);
                        BoxBeam(props, "Longitudinal feeder line", new Vector3(side * 5.85f, y0, z0), new Vector3(side * 5.85f, y1, z1), 0.018f, dark);
                    }
                }
            }

            // Lantern House warm hanging cafe lanterns & practical glow under green awning (zero colliders)
            for (int i = 0; i < 4; i++)
            {
                float lz = -25.4f + i * 1.95f;
                var lantern = NewGroup("Canteen cafe lantern", props, new Vector3(-6.28f, 2.74f, lz));
                Box(lantern, "Lantern cord", new Vector3(0f, 0.24f, 0f), new Vector3(0.02f, 0.42f, 0.02f), dark);
                Cylinder(lantern, "Lantern opal shade", Vector3.zero, 0.22f, 0.28f, amber, Quaternion.identity);
                Cylinder(lantern, "Lantern cap", new Vector3(0f, 0.14f, 0f), 0.25f, 0.05f, dark, Quaternion.identity);
                if (i == 1 || i == 2)
                    NightLight(lantern, "Canteen warm lantern spill", new Vector3(0.35f, -0.15f, 0f),
                        LightType.Point, "#FFB35C", 2.6f, 6.5f);
            }
            // Warm practical arcade pools glowing inside deep cool afternoon shadows (Sixth Street style)
            NightLight(props, "Market warm arcade spill", new Vector3(-6.2f, 2.6f, 0.4f), LightType.Point, "#FFB35C", 2.4f, 6.5f);
            NightLight(props, "Market warm customs spill", new Vector3(6.2f, 2.6f, 1.0f), LightType.Point, "#FFBE72", 2.1f, 6.5f);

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
                var station = NewGroup("Vending station " + (i + 1), props, vendingPos[i]);
                station.localRotation = Quaternion.Euler(0f, leftSide ? 90f : -90f, 0f);
                PierModel(station, "Day Shift Vending", Vector3.zero, Quaternion.Euler(0f, 180f, 0f));
                SolidVolume(station, "Vending collision", new Vector3(0f, 1.0f, 0f), new Vector3(1.1f, 2.0f, 0.72f));
                NightLight(station, "Vending practical spill", new Vector3(0f, 1.15f, -0.75f),
                    LightType.Point, i % 2 == 0 ? "#C8DEF0" : "#FFE4C0", 0.85f, 4.5f).renderMode = LightRenderMode.ForceVertex;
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
                    LightType.Point, "#C8DEF0", 0.85f, 4.5f).renderMode = LightRenderMode.ForceVertex;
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
            Quaternion rotation = x > 0f ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            PierModel(props, "Port Daytime Lamp", new Vector3(x, .10f, z), rotation);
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
                SolidVolume(group, "Canopy stanchion", new Vector3(x, 1.78f, 1.36f),
                    new Vector3(0.14f, 3.16f, 0.14f));
                SolidVolume(group, "Canopy stanchion", new Vector3(x, 1.78f, -1.36f),
                    new Vector3(0.14f, 3.16f, 0.14f));
            }
            PierModel(group, "Tide Market Shelter", Vector3.zero, Quaternion.identity);

            // Surface-mounted details follow the platform edge and leave both access ramps clear.
            var surface = NewGroup("Market approach · drainage and inspection covers", roads, Vector3.zero);
            const float channelZ = -9.52f;
            FlatDressing(surface, "Drainage channel bed", new Vector3(25.34f, .003f, channelZ),
                new Vector3(9.1f, .004f, .23f), dark);
            for (int i = 0; i < 6; i++)
                FlatDressing(surface, "Flanged trench cover", new Vector3(21.58f + i * 1.5f, .006f, channelZ),
                    new Vector3(1.43f, .008f, .18f), metal);
            foreach (float x in new[] { 22.4f, 27.9f })
                PierModel(surface, "Foundry Drain", new Vector3(x, .011f, channelZ - .63f),
                    Quaternion.Euler(0f, 90f, 0f));
            for (int i = 0; i < 4; i++)
                FlatDressing(surface, "Painted loading edge", new Vector3(24.6f + i * .85f, .008f, -11.78f),
                    new Vector3(.59f, .007f, .085f), pierSurfaces["Gold"]);

            Cover.Add(new Vector3(17.5f, 0.48f, -12.6f));
            Patrols.Add(new Vector3(18.5f, 0.48f, -11.45f));
        }

        void EastBreakwater()
        {
            // Build the terminus beyond the existing side boundary, outside the combat navmesh.
            var overlook = NewGroup("East breakwater · market terminus", Root, new Vector3(30.85f, 0f, -12.4f));
            Box(overlook, "Tidal retaining wall", new Vector3(3.6f, -.52f, 0f),
                new Vector3(7.4f, 1.16f, 17.5f), wall);
            Box(overlook, "Stone boardwalk", new Vector3(3.6f, .10f, 0f),
                new Vector3(7.4f, .15f, 17.7f), sidewalk);
            Borough(overlook, "Tide Market Block", new Vector3(3.9f, .18f, -4.55f),
                Quaternion.Euler(0f, 90f, 0f), 6.4f, 3.15f, 4.35f);
            Borough(overlook, "Customs Services Block", new Vector3(4.65f, .18f, 4.6f),
                Quaternion.Euler(0f, 90f, 0f), 5.4f, 2.35f, 5.9f);
            DaySign(overlook, "Market", new Vector3(3.18f, 1.93f, -4.8f),
                new Vector2(2.4f, .55f), Quaternion.Euler(0f, 90f, 0f));

            var rail = NewGroup("Waterside rail and tide beacons", overlook, new Vector3(7.1f, .18f, 0f));
            Box(rail, "Top rail", new Vector3(0f, 1.13f, 0f), new Vector3(.09f, .075f, 17.2f), metal);
            Box(rail, "Mid rail", new Vector3(0f, .60f, 0f), new Vector3(.052f, .052f, 17.2f), dark);
            for (int i = -4; i <= 4; i++)
                Box(rail, "Rail post", new Vector3(0f, .56f, i * 2.12f), new Vector3(.08f, 1.12f, .08f), dark);
            for (int side = -1; side <= 1; side += 2)
            {
                var planted = NewGroup("Salt-tolerant planter", overlook, new Vector3(1.3f, .17f, side * 6.85f));
                Box(planted, "Ribbed planter rim", new Vector3(0f, .18f, 0f),
                    new Vector3(1.04f, .36f, 1.43f), teal);
                var tree = NewGroup("Windbreak tree", planted, Vector3.up * .30f);
                FitKit(tree, side < 0 ? "tree1" : "tree3", new Vector3(2.1f, 3.55f, 2.25f),
                    Quaternion.Euler(0f, side * 35f, 0f));
            }
        }

        void ServiceVan(float x, float z)
        {
            var van = NewGroup("Harbor patrol truck", props, new Vector3(x, 0.01f, z));
            PierModel(van, "Tern Patrol Van", Vector3.zero, Quaternion.identity);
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
                var barrier = PierModel(root, "Precast Inspection Barrier", Vector3.zero, Quaternion.identity);
                SolidVolume(barrier, "Barrier collision", new Vector3(0f, 0.49f, 0f), new Vector3(2.0f, 0.98f, 0.62f));
            }
            Cover.Add(new Vector3(x, 0.1f, z - depth * 0.5f - 0.64f));
            Cover.Add(new Vector3(x, 0.1f, z + depth * 0.5f + 0.64f));
            Cover.Add(new Vector3(x + width * 0.5f + 0.68f, 0.1f, z));
        }

        void RoadDrainage()
        {
            foreach (float z in new[] { -26f, -19f, -9f, 2f, 11f, 21f, 29f })
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var drain = NewGroup("Storm drain", roads, new Vector3(side * 4.63f, 0.017f, z));
                    PierModel(drain, "Foundry Drain", Vector3.zero, Quaternion.identity);
                }
            }
        }

        void Waterfront()
        {
            Box(backdrop, "Outer harbor water", new Vector3(0f, -1.2f, 0f),
                new Vector3(245f, 0.32f, 245f), water);
            var ferryQuay = PierModel(quays, "Pier Quay Deck", new Vector3(.1f, -.53f, 43f), Quaternion.identity);
            ferryQuay.localScale = new Vector3(1.58f, 1f, 1.13f);
            var southQuay = PierModel(quays, "Pier Quay Deck", new Vector3(-4f, -.53f, -43f), Quaternion.identity);
            southQuay.localScale = new Vector3(1.46f, 1f, 1.12f);
            var vessel = PierModel(quays, "Pier Service Ferry", new Vector3(26.4f, -.98f, 47.3f),
                Quaternion.Euler(0f, -12f, 0f));
            vessel.localScale = new Vector3(1.18f, 1.09f, 1.18f);
            PierModel(quays, "Pier Service Ferry", new Vector3(-22.5f, -1f, -47.1f),
                Quaternion.Euler(0f, 154f, 0f));
            PierModel(quays, "Harbor Pilot Launch", new Vector3(15.6f, -1.08f, 58.9f),
                Quaternion.Euler(0f, 63f, 0f));
            PierModel(quays, "Harbor Pilot Launch", new Vector3(1.7f, -1.08f, 62.1f),
                Quaternion.Euler(0f, 128f, 0f));

            // Dress North Ferry Quay deck cleanly in open quay space between Ferry Works Hall and Dock Crane (zero colliders!)
            var quayDressing = NewGroup("North ferry quay dressing", quays, Vector3.zero);
            PierModel(quayDressing, "Pier Freight Container", new Vector3(9.4f, 0.25f, 40.2f), Quaternion.Euler(0f, 8f, 0f), true);
            PierModel(quayDressing, "Pier Freight Container", new Vector3(9.4f, 2.83f, 40.2f), Quaternion.Euler(0f, 8f, 0f), false);
            PierModel(quayDressing, "Pier Freight Container", new Vector3(12.2f, 0.25f, 41.0f), Quaternion.Euler(0f, 8f, 0f), false);
            PierModel(quayDressing, "Port Freight Chest", new Vector3(13.8f, 0.25f, 44.6f), Quaternion.Euler(0f, -15f, 0f));
            PierModel(quayDressing, "Quay Shore Power", new Vector3(18.2f, .03f, 47.8f),
                Quaternion.Euler(0f, -24f, 0f));
            PierModel(quayDressing, "Quay Shore Power", new Vector3(21.4f, .03f, 49.8f),
                Quaternion.Euler(0f, 148f, 0f));
            var hazardQuay = Material("Quay · edge caution yellow", "#D49428", .36f);
            for (int h = -8; h <= 8; h++)
            {
                var stripe = Box(quayDressing, "Quay edge chevron", new Vector3(h * 1.95f + 4.5f, 0.24f, 48.2f),
                    new Vector3(0.45f, 0.02f, 0.65f), h % 2 == 0 ? hazardQuay : dark);
                stripe.localRotation = Quaternion.Euler(0f, 32f, 0f);
            }

            foreach (int shore in new[] { -1, 1 })
            {
                var island = PierModel(backdrop, "Pier Quay Deck", new Vector3(0f,-.91f,shore*95f), Quaternion.identity);
                island.localScale = new Vector3(9.4f,1f,1.43f);
            }

            // Offset the two banks to keep the skyline legible between the cranes.
            var skyBeacon = Glow("Skyline · beacon amber", "#FFB866", 2.2f);
            var skylineRandom = new System.Random(7091);
            for (int i = 0; i < 34; i++)
            {
                float x = -97f + 6f * i + (float)skylineRandom.NextDouble() * 4.6f;
                float h = 7f + (float)skylineRandom.NextDouble() * 21f;
                float z = (i % 2 == 0 ? 1f : -1f) * (88f + (float)skylineRandom.NextDouble() * 13f);
                var tower = PierModel(backdrop, i % 3 == 0 ? "Quay Skyline Survey" : "Quay Skyline Terrace",
                    new Vector3(x, -1f, z), Quaternion.Euler(0f, i % 3 == 1 ? 90f : 0f, 0f));
                float scaleY = h / 10f;
                tower.localScale = new Vector3(1.05f + (i % 3 - 1) * .20f, scaleY, 1.05f);
                if (i % 4 == 0)
                    Box(tower, "Aviation beacon", new Vector3(0.43f, 13.3f, 0.9f), new Vector3(0.28f, 0.28f, 0.28f), skyBeacon);
            }
            Crane(-15f, 46f, 1f);
            Crane(18f, 51f, -1f);
            Crane(17f, -48f, 1f);
        }

        void Crane(float x, float z, float side)
        {
            var root = NewGroup("Pier gantry crane", quays, new Vector3(x, -.14f, z));
            PierModel(root, "Cable Dock Crane", Vector3.zero,
                Quaternion.Euler(0f, side < 0f ? 180f : 0f, 0f));
        }

    }
}
