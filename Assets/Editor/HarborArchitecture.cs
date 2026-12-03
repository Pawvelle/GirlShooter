using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class HarborStage
{
    sealed partial class District
    {
        Material facadeBrick, pierStone, coping, roofTile, windowFrame, interiorDark, interiorGold, interiorBlue;
        Material warmLantern;
        Mesh archBlocks, doorFan, pitchedRoof;

        void ArchitecturalMaterials()
        {
            facadeBrick = ArchitectureSurface("Wharf kiln brick", "sandstone_brick_wall_01", "#A88F7E", .34f);
            pierStone = ArchitectureSurface("Wharf carved limestone", "old_sandstone_02", "#A8A498", .29f);
            coping = Material("Wharf trim stone", "#AAA392", .24f, 0f, concrete, 1.23f);
            roofTile = Material("Wharf folded zinc", "#565D62", .35f, .39f, concrete, 1.75f);
            windowFrame = Material("Wharf dark bronze glazing frames", "#514941", .33f, .43f, null, 1f);
            interiorDark = Material("Wharf darkened recessed glazing", "#3A4B53", .60f, .12f);
            interiorGold = WindowGlass("Wharf glass · golden recess", "#F0B97C", .90f);
            interiorBlue = WindowGlass("Wharf glass · moonlit recess", "#A6BBC0", .56f);
            warmLantern = Glow("Wharf lantern opal glass", "#FFD89B", 2.2f);
            archBlocks = ArchitectureMesh("Carved Wharf arch", BuildArch);
            doorFan = ArchitectureMesh("Wharf arched glazing", BuildDoorFan);
            pitchedRoof = ArchitectureMesh("Wharf pitched roof", BuildPitchedRoof);
        }

        static Material WindowGlass(string name, string tint, float intensity)
        {
            string path = Art + name + ".mat";
            var shader = Shader.Find("GirlShooter/HarborRecessedGlass");
            var surface = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (surface == null)
            {
                surface = new Material(shader);
                AssetDatabase.CreateAsset(surface, path);
            }
            surface.shader = shader;
            surface.SetColor("_Tint", Hex(tint));
            surface.SetFloat("_Strength", intensity);
            EditorUtility.SetDirty(surface);
            return surface;
        }

        Material ArchitectureSurface(string name, string source, string color, float normal)
        {
            var material = TexturedStreet(name, source, color, new Vector2(1.23f, .82f), normal);
            string path = Art + "Surfaces/" + source + "_surface_1k.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new System.InvalidOperationException("Missing facade shading map: " + source);
            if (importer.sRGBTexture || importer.anisoLevel < 4)
            {
                importer.sRGBTexture = false;
                importer.anisoLevel = 4;
                importer.SaveAndReimport();
            }
            var shading = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            material.SetTexture("_SurfaceMap", shading);
            material.SetFloat("_OcclusionStrength", .58f);
            material.SetFloat("_Weathering", .13f);
            material.SetFloat("_UseMask", 1f);
            material.EnableKeyword("_HARBOR_MASK");
            return material;
        }

        static Mesh ArchitectureMesh(string name, System.Func<Mesh> build)
        {
            string path = Art + name + ".asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old != null) return old;
            var mesh = build();
            mesh.name = name;
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static Transform ArchitecturePiece(Transform parent, string name, Vector3 at, Vector3 scale,
            Mesh mesh, Material surface)
        {
            var item = NewGroup(name, parent, at);
            item.localScale = scale;
            item.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            item.gameObject.AddComponent<MeshRenderer>().sharedMaterial = surface;
            return item;
        }

        void Arcade(string name, float x, float z, float width, float depth, float height, int bays, int floors,
            string lettering, bool left)
        {
            const float spring = 2.52f;
            float bayWidth = width / bays;
            float archRadius = bayWidth * .386f;
            float archRise = Mathf.Min(1.32f, archRadius);
            float groundBayHeight = spring + archRise + .56f;
            float floorHeight = (height - groundBayHeight) / floors;
            var root = NewGroup(name, blocks, new Vector3(x, .11f, z));
            root.localRotation = Quaternion.Euler(0f, left ? -90f : 90f, 0f);
            Material masonry = left ? facadeBrick : pierStone;
            Material archTrim = left ? pierStone : coping;

            // Brick mass begins behind the recessed glazing. The end elevations and roof return to the alley.
            Box(root, "Recessed building core", new Vector3(0f, height * .5f, 1.11f + depth * .5f),
                new Vector3(width, height, depth), masonry, true);
            foreach (int side in new[] { -1, 1 })
            {
                Box(root, "Masonry side return", new Vector3(side * (width * .5f - .24f), height * .5f, .51f),
                    new Vector3(.50f, height, 1.02f), masonry, true);
                Box(root, "Projecting corner pilaster", new Vector3(side * (width * .5f - .21f), height * .5f, -.085f),
                    new Vector3(.57f, height, .30f), archTrim);
                for (int band = 0; band < 8; band++)
                    Box(root, "Corner ashlar", new Vector3(side * (width * .5f - .21f), .72f + band * .43f, -.26f),
                        new Vector3(band % 2 == 0 ? .62f : .47f, .396f, .21f), archTrim);
            }

            Box(root, "Stone plinth and threshold", new Vector3(0f,.14f,.08f),
                new Vector3(width + .37f,.27f,.78f), pierStone);
            for (int i = 0; i < bays; i++)
            {
                float center = (i - (bays - 1) * .5f) * bayWidth;
                ArcadeBay(root, center, bayWidth, i, spring, archRadius, archRise, archTrim, left);
            }
            Cornice(root, groundBayHeight - .12f, width, archTrim);

            for (int floor = 0; floor < floors; floor++)
            {
                float bottom = groundBayHeight + floorHeight * floor;
                float top = bottom + floorHeight;
                float windowH = floorHeight * .61f;
                float windowW = bayWidth * (left ? .54f : .60f);
                float sill = bottom + floorHeight * .18f;
                float lintel = sill + windowH;
                Box(root, "Masonry band below upper openings", new Vector3(0f, (bottom + sill) * .5f, .19f),
                    new Vector3(width, sill - bottom, .55f), masonry);
                Box(root, "Masonry band above upper openings", new Vector3(0f, (lintel + top) * .5f, .19f),
                    new Vector3(width, top - lintel, .55f), masonry);
                for (int i = 0; i < bays; i++)
                {
                    float center = (i - (bays - 1) * .5f) * bayWidth;
                    for (int edge = -1; edge <= 1; edge += 2)
                        Box(root, "Window opening masonry",
                            new Vector3(center + edge * (windowW + bayWidth) * .25f, (sill + lintel) * .5f, .20f),
                            new Vector3((bayWidth - windowW) * .5f, windowH, .55f), masonry);
                    int pattern = (i * 3 + floor * 5 + (left ? 0 : 2)) % 8;
                    UpperWindow(root, center, sill, windowW, windowH, pattern, archTrim);
                    if (floor == 0 && i % 2 == (left ? 0 : 1) && bayWidth > 1.72f)
                        Balcony(root, center, sill, bayWidth * .68f);
                }
                if (floor % 2 == 0) Cornice(root, top - .02f, width, archTrim);
            }
            Cornice(root, height - .03f, width + .20f, archTrim);
            ArchitecturePiece(root, "Folded hip roof", new Vector3(0f,height + .03f,(depth + 1.08f) * .50f),
                new Vector3(width + .78f, left ? 2.61f : 2.07f, depth + 2.18f), pitchedRoof, roofTile);
            Box(root, "Roof crest", new Vector3(0f, height + (left ? 2.66f : 2.12f), (depth + 1.08f) * .5f),
                new Vector3(width * .66f, .106f, .185f), metal);

            float boardX = left ? -bayWidth * .28f : bayWidth * .35f;
            string texFile = lettering.Contains("LANTERN") ? "Sign_LanternHouse.png"
                : lettering.Contains("TIDE") ? "Sign_TideMarket.png"
                : lettering.Contains("CUSTOMS") ? "Sign_CustomsPier04.png"
                : "Sign_NorthGantry.png";
            NeonBillboard(root, "Enamel address signboard", texFile,
                new Vector3(boardX, groundBayHeight - .32f, -.32f),
                new Vector3(Mathf.Min(width, 3.30f), 1.38f, .12f),
                Quaternion.identity);

            // Ground-floor sloped architectural awnings over arcade bays
            var awning = Box(root, "Ground storefront awning", new Vector3(0f, spring + 0.18f, -.66f),
                new Vector3(width * 0.92f, 0.10f, 1.18f), roofTile);
            awning.localRotation = Quaternion.Euler(14f, 0f, 0f);
            Box(root, "Awning front fascia", new Vector3(0f, spring + 0.04f, -1.24f),
                new Vector3(width * 0.92f, 0.11f, 0.06f), metal);

            for (int i = 0; i < bays - 1; i++)
            {
                if (i % 2 != 0) continue;
                float px = (i + .5f - (bays - 1) * .5f) * bayWidth;
                WallLantern(root, new Vector3(px, 2.7f, -.47f), i == 0);
            }
            RainPipe(root, -width * .5f + .64f, height);
            RainPipe(root, width * .5f - .65f, height);
            if (lettering == "TIDE MARKET" || lettering == "MOONLIT CUSTOMS")
                ArcadeServiceEnd(root, width, left);
            if (lettering == "LANTERN HOUSE")
            {
                foreach (var old in root.GetComponentsInChildren<MeshRenderer>())
                    old.enabled = false;
                PierModel(root, "Lantern House", Vector3.zero, Quaternion.identity);
            }
        }

        void ArcadeServiceEnd(Transform root, float width, bool market)
        {
            int side = market ? -1 : 1;
            var service = NewGroup("Arcade service elevation", root,
                new Vector3(side * (width * .5f + .045f), 0f, 3.23f));
            service.localRotation = Quaternion.Euler(0f, side > 0 ? -90f : 90f, 0f);
            var enamel = market ? roofTile : teal;
            Box(service, "Folding service door casing", new Vector3(0f, 1.73f, -.08f),
                new Vector3(2.64f, 3.22f, .31f), enamel);
            Box(service, "Door recess", new Vector3(0f, 1.68f, -.25f),
                new Vector3(2.37f, 2.96f, .07f), windowFrame);
            for (int i = 0; i < 9; i++)
                Box(service, "Pressed shutter panel", new Vector3(0f, .40f + i * .302f, -.29f),
                    new Vector3(2.26f, .26f, .08f), enamel);
            Box(service, "Service door lintel", new Vector3(0f, 3.29f, -.31f),
                new Vector3(2.87f, .18f, .49f), coping);

            for (int i = -1; i <= 1; i += 2)
            {
                float x = i * .66f;
                Box(service, "Ventilation recess", new Vector3(x, 5.57f, -.067f),
                    new Vector3(1.03f, .84f, .23f), windowFrame);
                for (int slat = 0; slat < 4; slat++)
                {
                    var vane = Box(service, "Rain baffle", new Vector3(x, 5.28f + slat * .17f, -.21f),
                        new Vector3(.89f, .073f, .10f), metal);
                    vane.localRotation = Quaternion.Euler(25f, 0f, 0f);
                }
            }

            Box(service, "Service schedule plate", new Vector3(0f, 3.79f, -.16f),
                new Vector3(1.89f, .50f, .10f), market ? red : teal);
            Label(service, market ? "MARKET SERVICE" : "CUSTOMS STAFF",
                new Vector3(0f, 3.79f, -.221f), 0f, "#DDCCAA", .028f);
        }

        void ArcadeBay(Transform root, float x, float width, int i, float spring, float radius, float rise,
            Material stone, bool harborMarket)
        {
            var bay = NewGroup("Recessed arcade bay", root, new Vector3(x, 0f, 0f));
            float trim = Mathf.Max(.115f, radius * .16f);
            float h = spring + rise;
            foreach (int side in new[] { -1, 1 })
            {
                Box(bay, "Structural pier", new Vector3(side * (radius + (width * .5f - radius) * .5f), spring * .5f, .03f),
                    new Vector3(width * .5f - radius, spring, .58f), stone);
                Box(bay, "Moulded impost", new Vector3(side * (radius + trim * .42f), spring - .034f, -.16f),
                    new Vector3(.32f, .13f, .49f), coping);
                Box(bay, "Reveal side masonry", new Vector3(side * (radius + .031f), spring * .5f, .36f),
                    new Vector3(.091f, spring, .70f), pierStone);
            }
            ArchitecturePiece(bay, "Cut stone voussoirs", new Vector3(0f, spring, -.21f),
                new Vector3(radius * 2f, rise, .53f), archBlocks, stone);
            // Tall late-night glass is inset behind the masonry and mullions, so it reads as depth from the street.
            Material glassTint = (i + (harborMarket ? 0 : 1)) % 3 == 0 ? interiorGold
                : !harborMarket && i == 1 ? interiorBlue : interiorDark;
            ArchitecturePiece(bay, "Fanlight behind voussoirs", new Vector3(0f, spring, .39f),
                new Vector3(radius * 2f, rise, 1f), doorFan, glassTint);
            Box(bay, "Recessed doorway glazing", new Vector3(0f,spring*.49f,.46f),
                new Vector3(radius*1.94f,spring*.98f,.047f), glassTint);
            Box(bay, "Fanlight transom", new Vector3(0f,spring,.23f),
                new Vector3(radius*2f,.086f,.12f), windowFrame);
            for (int division = -1; division <= 1; division++)
            {
                float px = division * radius * .53f;
                float top = rise * Mathf.Sqrt(1f - px * px / (radius * radius)) * .91f;
                Box(bay, "Fanlight mullion", new Vector3(px, spring + top * .50f, .285f),
                    new Vector3(.052f, top, .065f), windowFrame);
                Box(bay, "Door mullion", new Vector3(px, spring * .51f, .315f),
                    new Vector3(.064f, spring * .95f, .083f), windowFrame);
                if (glassTint == interiorGold)
                    Box(bay, "Interior half curtains", new Vector3(px + radius * .143f, spring * .32f, .421f),
                        new Vector3(radius * .16f, spring * .60f, .042f), wood);
            }
            Box(bay, "Door lower kick plate", new Vector3(0f,.30f,.30f), new Vector3(radius*1.96f,.31f,.08f), windowFrame);
            Box(bay, "Arcade spandrel", new Vector3(0f,h+.21f,.18f),
                new Vector3(width,.46f,.46f), harborMarket ? facadeBrick : pierStone);
        }

        void UpperWindow(Transform root, float x, float bottom, float width, float height, int pattern, Material stone)
        {
            var unit = NewGroup("Inset sash window", root, new Vector3(x, bottom, 0f));
            var color = pattern == 0 || pattern == 3 ? interiorGold : pattern == 5 ? interiorBlue : interiorDark;
            Box(unit, "Glazing behind wall plane", new Vector3(0f, height * .5f, .38f),
                new Vector3(width, height, .035f), color);
            Box(unit, "Sloped drip sill", new Vector3(0f, .03f, -.06f), new Vector3(width + .24f,.115f,.49f), stone);
            Box(unit, "Header", new Vector3(0f, height - .045f,-.12f), new Vector3(width + .23f,.17f,.19f), stone);
            Box(unit, "Sash meeting rail", new Vector3(0f, height * .52f,.23f), new Vector3(width,.058f,.09f), windowFrame);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(unit, "Deep window reveal", new Vector3(side * width * .5f,height*.5f,.13f),
                    new Vector3(.095f,height,.49f), stone);
                Box(unit, "Sash jamb", new Vector3(side * width * .46f,height*.5f,.24f),
                    new Vector3(.056f,height,.09f), windowFrame);
            }
            Box(unit, "Sash divider", new Vector3(0f,height*.5f,.265f), new Vector3(.047f,height,.075f), windowFrame);
            if (pattern == 0 || pattern == 3)
            {
                float bias = pattern == 0 ? -1f : 1f;
                Box(unit, "Parted linen curtain", new Vector3(bias * width * .36f, height*.53f,.328f),
                    new Vector3(width*.25f,height*.82f,.046f), wood);
            }
        }

        void Balcony(Transform root, float x, float y, float width)
        {
            var balcony = NewGroup("Iron balcony with stone corbels", root, new Vector3(x, y - .15f, -.22f));
            Box(balcony, "Stone balcony plate", new Vector3(0f,0f,-.25f), new Vector3(width,.15f,.65f), pierStone);
            foreach (int side in new[] { -1, 1 })
            {
                BoxBeam(balcony, "Splayed balcony corbel", new Vector3(side*width*.33f,-.32f,.09f),
                    new Vector3(side*width*.33f,-.04f,-.43f), .12f, coping);
                Box(balcony, "Guardrail return", new Vector3(side*width*.47f,.66f,-.26f),
                    new Vector3(.047f,.04f,.61f), metal);
            }
            Box(balcony, "Bronze cap rail", new Vector3(0f,.66f,-.57f), new Vector3(width,.046f,.06f), metal);
            Box(balcony, "Bottom rail", new Vector3(0f,.15f,-.57f), new Vector3(width,.044f,.038f), windowFrame);
            for (int i = -3; i <= 3; i++)
            {
                float px = i * width * .134f;
                Box(balcony, "Turned railing spindle", new Vector3(px,.405f,-.57f),
                    new Vector3(.029f,.53f,.037f), windowFrame);
                var diamond = Box(balcony, "Railing ornament", new Vector3(px,.446f,-.57f),
                    new Vector3(.093f,.093f,.043f), metal);
                diamond.localRotation = Quaternion.Euler(0f,0f,45f);
            }
        }

        void Cornice(Transform root, float y, float width, Material stone)
        {
            Box(root, "Deep cornice shadow", new Vector3(0f, y - .11f, -.065f),
                new Vector3(width,.12f,.22f), stone);
            Box(root, "Projecting cornice crown", new Vector3(0f, y, -.17f),
                new Vector3(width + .15f,.107f,.32f), coping);
            Box(root, "Cornice rain edge", new Vector3(0f, y + .066f, -.234f),
                new Vector3(width + .18f,.040f,.22f), roofTile);
        }

        void RainPipe(Transform root, float x, float y)
        {
            Cylinder(root, "Copper rainwater pipe", new Vector3(x, y*.50f,-.41f),
                .093f, y - .55f, roofTile, Quaternion.identity);
            for (float clamp = 1f; clamp < y; clamp += 1.52f)
            {
                Cylinder(root, "Rainwater pipe collar", new Vector3(x,clamp,-.41f), .139f,.053f, metal, Quaternion.identity);
                Box(root, "Pipe standoff", new Vector3(x,clamp,-.275f), new Vector3(.072f,.057f,.24f), windowFrame);
            }
        }

        void WallLantern(Transform root, Vector3 point, bool shadow)
        {
            var lantern = NewGroup("Opal wall lantern", root, point);
            Box(lantern, "Bronze arm", new Vector3(0f,.134f,.11f), new Vector3(.088f,.075f,.38f), windowFrame);
            Cylinder(lantern, "Opal diffuser", Vector3.zero, .209f,.21f,warmLantern,Quaternion.identity);
            Cylinder(lantern, "Lantern cap", Vector3.up * .12f, .27f,.07f,roofTile,Quaternion.identity);
            Cylinder(lantern, "Lantern lower collar", Vector3.down * .113f, .156f,.044f,windowFrame,Quaternion.identity);
            foreach (int side in new[] {-1, 1})
                Box(lantern, "Diffuser cage", new Vector3(side*.095f,0f,-.065f), new Vector3(.022f,.24f,.022f), windowFrame);

            var glow = NightLight(lantern, "Short range wall bounce", new Vector3(0f,0f,-.13f),
                LightType.Point, "#FFD8AD", .62f, 3.05f);
            glow.renderMode = LightRenderMode.Auto;
            if (!shadow) return;
            var pool = NightLight(lantern, "Lantern projected pool", new Vector3(0f,-.07f,-.19f),
                LightType.Spot, "#FFDFB8", 1.45f, 5.4f);
            pool.transform.localRotation = Quaternion.LookRotation(new Vector3(0f,-1f,-.31f));
            pool.innerSpotAngle = 48f;
            pool.spotAngle = 89f;
        }

        void FerryWorks()
        {
            var terminal = NewGroup("Ferry works · north landmark", backdrop, new Vector3(0f,-.30f,43.0f));
            Box(terminal,"Ferry shed wings", new Vector3(0f,3.11f,2.3f), new Vector3(19.8f,6.22f,10.1f), pierStone);
            Box(terminal,"Tall railway equipment hall", new Vector3(0f,5.17f,1.8f), new Vector3(13.3f,10.34f,11.1f), facadeBrick);
            for (int i = -2; i <= 2; i++)
            {
                float x = i * 2.45f;
                Box(terminal,"Masonry buttress", new Vector3(x+1.24f,5.11f,-3.94f),
                    new Vector3(.25f,10.18f,.35f), pierStone);
                ArchitecturePiece(terminal, "Ferry hall high arch", new Vector3(x,8.44f,-3.98f),
                    new Vector3(1.63f,.96f,.26f),archBlocks,pierStone);
                ArchitecturePiece(terminal, "Ferry hall arched glass", new Vector3(x,8.43f,-3.77f),
                    new Vector3(1.64f,.95f,1f),doorFan,i % 2 == 0 ? interiorGold : interiorBlue);
                Box(terminal,"Ferry upper clerestory", new Vector3(x,7.93f,-3.785f),
                    new Vector3(1.63f,1.13f,.045f),i % 2 == 0 ? interiorGold : interiorBlue);
                Box(terminal,"Clerestory spine", new Vector3(x,8.49f,-3.89f),
                    new Vector3(.055f,1.87f,.055f),windowFrame);
            }
            Cornice(terminal,10.29f,13.52f,pierStone);
            ArchitecturePiece(terminal,"Ferry hall hipped roof", new Vector3(0f,10.34f,1.7f),
                new Vector3(14.05f,4.03f,11.75f),pitchedRoof,roofTile);
            Box(terminal,"Roof ventilator riser", new Vector3(0f,14.29f,1.6f), new Vector3(4.23f,.69f,1.94f), windowFrame);
            Box(terminal,"Ventilator canopy", new Vector3(0f,14.66f,1.6f), new Vector3(4.65f,.12f,2.28f), roofTile);
            for (int i=-3;i<=3;i++)
                Box(terminal,"Cupola louvers", new Vector3(i*.54f,14.24f,.612f), new Vector3(.41f,.43f,.04f),roofTile);
            NeonBillboard(terminal, "Ferry works signboard", "Sign_NorthGantry.png",
                new Vector3(0f, 5.10f, -3.98f), new Vector3(5.6f, 2.2f, 0.14f), Quaternion.identity);
        }

        static Mesh BuildArch()
        {
            var points = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            const int stones = 15;
            for (int segment = 0; segment < stones; segment++)
            {
                float a = Mathf.PI * (segment + .026f) / stones;
                float b = Mathf.PI * (segment + .974f) / stones;
                Vector3 P(float angle, float radius, float z) =>
                    new Vector3(Mathf.Cos(angle) * .5f * radius, Mathf.Sin(angle) * radius, z);
                Vector3 f0 = P(a,.98f,0f), f1 = P(b,.98f,0f), f2 = P(b,1.184f,0f), f3 = P(a,1.184f,0f);
                Vector3 back = Vector3.forward;
                Quad(points,uv,triangles,f0,f1,f2,f3,Vector3.back);
                Quad(points,uv,triangles,f0+back,f3+back,f2+back,f1+back,Vector3.forward);
                Quad(points,uv,triangles,f0,f0+back,f1+back,f1,new Vector3(-Mathf.Cos((a+b)*.5f),-Mathf.Sin((a+b)*.5f)));
                Quad(points,uv,triangles,f3,f2,f2+back,f3+back,new Vector3(Mathf.Cos((a+b)*.5f),Mathf.Sin((a+b)*.5f)));
                Quad(points,uv,triangles,f0,f3,f3+back,f0+back,new Vector3(Mathf.Sin(a),-Mathf.Cos(a)));
                Quad(points,uv,triangles,f1,f1+back,f2+back,f2,new Vector3(-Mathf.Sin(b),Mathf.Cos(b)));
            }
            return FinalizeMesh(points,uv,triangles);
        }

        static Mesh BuildDoorFan()
        {
            var points = new List<Vector3> { Vector3.zero };
            var uv = new List<Vector2> { new Vector2(.5f,0f) };
            var triangles = new List<int>();
            const int segments = 28;
            for (int i=0;i<=segments;i++)
            {
                float angle = i * Mathf.PI / segments;
                var p = new Vector3(Mathf.Cos(angle)*.50f,Mathf.Sin(angle),0f);
                points.Add(p);
                uv.Add(new Vector2(p.x+.5f,p.y));
                if (i>0) triangles.AddRange(new[] {0,i+1,i});
            }
            return FinalizeMesh(points,uv,triangles);
        }

        static Mesh BuildPitchedRoof()
        {
            var pts = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            var a = new Vector3(-.5f,0f,-.5f);
            var b = new Vector3(.5f,0f,-.5f);
            var c = new Vector3(.5f,0f,.5f);
            var d = new Vector3(-.5f,0f,.5f);
            var e = new Vector3(-.334f,1f,0f);
            var f = new Vector3(.334f,1f,0f);
            Quad(pts,uv,tri,a,b,f,e,Vector3.up+Vector3.back);
            Quad(pts,uv,tri,d,e,f,c,Vector3.up+Vector3.forward);
            Quad(pts,uv,tri,a,e,d,d,Vector3.up+Vector3.left);
            Quad(pts,uv,tri,b,c,f,f,Vector3.up+Vector3.right);
            return FinalizeMesh(pts,uv,tri);
        }

        static void Quad(List<Vector3> pts, List<Vector2> uv, List<int> indices,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 expected)
        {
            int i = pts.Count;
            pts.AddRange(new[] { a, b, c, d });
            uv.AddRange(new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up });
            if (Vector3.Dot(Vector3.Cross(b-a,c-a),expected) >= 0f)
                indices.AddRange(new[] { i,i+1,i+2,i,i+2,i+3 });
            else
                indices.AddRange(new[] { i,i+2,i+1,i,i+3,i+2 });
        }

        static Mesh FinalizeMesh(List<Vector3> points, List<Vector2> uv, List<int> triangles)
        {
            var mesh = new Mesh();
            mesh.SetVertices(points);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
