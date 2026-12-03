using UnityEngine;
using UnityEngine.Rendering;

public static partial class HarborStage
{
    sealed partial class District
    {
        void FreightShed()
        {
            var shed = NewGroup("Harbor customs shed", Root, Vector3.zero);
            var painted = Material("Freight · enamel steel", "#637373", .28f, .06f, concrete, 1.7f);
            var roof = Material("Freight · rolled steel", "#666E72", .32f, .35f, concrete, 2.2f);
            var yellow = Material("Freight · safety ochre", "#BF9C58", .22f, 0f, null, 1f);
            var orange = Glow("Freight · warning amber", "#FF8648", 3.1f);
            var canvas = Material("Freight · cargo wrap", "#566B68", .18f, 0f, concrete, 2.5f);

            for (int bay = 0; bay < 4; bay++)
            {
                float z = -11.8f + bay * 6.8f;
                var frame = bay == 0 ? NewGroup("Intake bay gameplay frame", shed, Vector3.zero) : shed;
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * 5.46f;
                    Box(frame, "Concrete crash shoe", new Vector3(x, 0.35f, z), new Vector3(.85f,.7f,.82f), wall, true);
                    Box(frame, "Riveted column", new Vector3(x, 3.03f, z), new Vector3(.31f,5.45f,.32f), painted, true);
                    for (int lip = -1; lip <= 1; lip += 2)
                    {
                        Box(frame, "Column flange", new Vector3(x, 3.11f, z + lip * .171f),
                            new Vector3(.48f, 5.39f, .071f), roof);
                        Box(frame, "Column foot", new Vector3(x, .72f, z),
                            new Vector3(.64f,.09f,.58f), roof);
                    }
                    for (int stripe = 0; stripe < 3; stripe++)
                    {
                        var mark = Box(frame, "Crash shoe safety marking", new Vector3(x - .24f + stripe * .235f, .47f, z - .416f),
                            new Vector3(.095f,.27f,.012f), yellow);
                        mark.localRotation = Quaternion.Euler(0f,0f,28f);
                    }
                    Vector3 foot = new Vector3(x, 4.75f, z);
                    Vector3 top = new Vector3(side * 4.42f, 5.91f, z);
                    BoxBeam(frame, "Column gusset", foot, top, .12f, roof);
                    Box(shed, "Overhead runway rail", new Vector3(side * 4.96f, 5.44f, z + 3.37f),
                        new Vector3(.19f,.26f,6.82f), painted);
                }

                Box(frame, "Portal girder", new Vector3(0f,5.77f,z),
                    new Vector3(11.48f,.37f,.37f), painted);
                Box(frame, "Lower truss chord", new Vector3(0f,6.0f,z), new Vector3(11.82f,.11f,.17f), roof);
                Box(frame, "Upper truss chord", new Vector3(0f,6.57f,z), new Vector3(11.82f,.13f,.2f), roof);
                for (int joist = -5; joist < 5; joist++)
                {
                    float x = joist * 1.12f;
                    BoxBeam(frame, "Truss diagonal", new Vector3(x,6.05f,z),
                        new Vector3(x + .59f,6.52f,z), .085f, metal);
                    BoxBeam(frame, "Truss diagonal", new Vector3(x + .59f,6.52f,z),
                        new Vector3(x + 1.12f,6.05f,z), .085f, metal);
                }

                if (bay == 0)
                {
                    foreach (var old in frame.GetComponentsInChildren<MeshRenderer>())
                        old.enabled = false;
                    PierModel(shed, "Loading Shed Bent", new Vector3(0f, 0f, z), Quaternion.identity);
                }

                // The entrance and exit are uncovered loading aprons between the structural portals.
                if (bay == 1 || bay == 2) WorkshopRoof(shed, z, bay, roof, painted);
            }

            ShedLight(shed, new Vector3(-4.36f,5.65f,-13.2f), new Vector3(.4f,.1f,-7.63f),
                "#FFE1BA", 3.45f, 13.0f, 58f, amber, true);
            ShedLight(shed, new Vector3(4.27f,5.62f,-5.45f), new Vector3(-2.75f,.11f,-1.1f),
                "#DFE9EF", 2.45f, 12.0f, 52f, sign);
            ShedLight(shed, new Vector3(-3.87f,5.43f,1.79f), new Vector3(-.65f,.21f,6.52f),
                "#FFE1BA", 3.0f, 12.0f, 54f, amber);
            ShedLight(shed, new Vector3(3.5f,5.4f,8.56f), new Vector3(.4f,.12f,11.84f),
                "#DFE9EF", 2.2f, 11.0f, 49f, sign);

            for (int side = -1; side <= 1; side += 2)
                Box(shed, "Freight clearance line", new Vector3(side * 3.71f,.016f,-1.9f),
                    new Vector3(.09f,.01f,17.8f), yellow);

            InspectionBay(shed, roof, painted, orange);
            WorkshopAssets(shed);
            FreightPallet(shed, new Vector3(-3.83f,.02f,-5.23f), canvas, yellow, .97f);
            FreightPallet(shed, new Vector3(3.86f,.02f,3.82f), canvas, yellow, 1.3f);
            FreightPallet(shed, new Vector3(-3.72f,.02f,8.7f), canvas, yellow, .88f);
            Patrols.Add(new Vector3(.6f,.08f,-2.65f));

            var probe = NewGroup("Freight shed reflection probe", shed, new Vector3(0f,2.3f,.1f))
                .gameObject.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.resolution = 128;
            probe.size = new Vector3(13.3f,10.7f,27f);
            probe.boxProjection = true;
            probe.blendDistance = 3f;
            probe.cullingMask = ~((1 << 2) | (1 << 4));
            probe.intensity = .45f;
        }

        void InspectionBay(Transform shed, Material roof, Material frame, Material lampglow)
        {
            var bay = NewGroup("Quayside machine service gallery", shed, Vector3.zero);
            var casing = Material("Service gallery blue-steel", "#617473", .29f, .18f, concrete, 2.25f);
            var grimed = Material("Service gallery cast iron", "#535C5D", .29f, .44f, concrete, 1.45f);
            var paintedTrim = Material("Service gallery bronze safety paint", "#947256", .35f, .22f, concrete);
            var opal = Glow("Inspection canopy opal", "#FFE8C7", 2.48f);

            Box(bay, "Suspended cable tray spine", new Vector3(-4.28f,4.44f,-4.4f),
                new Vector3(.53f,.15f,15.2f), casing);
            for (int i = 0; i < 15; i++)
            {
                float z = -11.3f + i * .98f;
                Box(bay, "Wireway ladder rung", new Vector3(-4.29f,4.36f,z), new Vector3(.69f,.066f,.10f), grimed);
            }
            for (int i = 0; i < 5; i++)
            {
                float z = -10.85f + i * 3.15f;
                BoxBeam(bay, "Suspended wireway drop", new Vector3(-4.48f,4.45f,z),
                    new Vector3(-4.48f,6.37f,z), .045f, grimed);
            }
            var scrim = NewGroup("Open mezzanine gallery", bay, new Vector3(4.45f,3.43f,-2.3f));
            Box(scrim, "Mezzanine inner support", new Vector3(-.49f,.0f,0f),
                new Vector3(.17f,.27f,8.2f), grimed);
            Box(scrim, "Mezzanine exterior support", new Vector3(.47f,.0f,0f),
                new Vector3(.18f,.27f,8.2f), grimed);
            foreach (int side in new[] { -1, 1 })
                Box(scrim, "Upper handrail", new Vector3(side * .55f,1.04f,0f), new Vector3(.082f,.077f,8.35f), casing);
            for (int i = 0; i <= 25; i++)
            {
                float z = -4f + i * .322f;
                Box(scrim, "Grated catwalk rib", new Vector3(0f,.13f,z), new Vector3(1.08f,.085f,.072f), casing);
                if (i % 3 == 0)
                    Box(scrim, "Handrail post", new Vector3(-.54f,.61f,z), new Vector3(.065f,.91f,.064f), casing);
            }
            for (int i = 0; i < 3; i++)
            {
                var motor = NewGroup("Dry pump ballast assembly", bay, new Vector3(4.67f,.11f,5.95f + i*.63f));
                Box(motor,"Machine mounting skids",new Vector3(0f,.11f,0f),new Vector3(.72f,.23f,.52f),frame);
                Cylinder(motor,"Fin-cooled pump motor",new Vector3(0f,.38f,0f),.49f,.46f,grimed,Quaternion.Euler(90f,0f,0f));
                for (int j=-2;j<=2;j++)
                    Cylinder(motor,"Cooling fin",new Vector3(0f,.38f,j*.071f),.52f,.024f,
                        casing,Quaternion.Euler(90f,0f,0f));
                Box(motor,"Top junction cover",new Vector3(0f,.62f,0f),new Vector3(.27f,.11f,.27f),paintedTrim);
            }

            var practical = NewGroup("Suspended inspection fixtures", bay, Vector3.zero);
            for (int i = 0; i < 2; i++)
            {
                float z = -9.45f + i * 11.8f;
                Box(practical, "Long inspection fixture housing", new Vector3(1.04f,5.06f,z), new Vector3(.28f,.19f,1.23f), roof);
                Box(practical, "Frosted inspection light", new Vector3(1.04f,4.957f,z), new Vector3(.18f,.045f,1.07f), opal);
                for (int j = -2; j <= 2; j++)
                    Box(practical, "Lamp guard rib", new Vector3(1.04f,4.924f,z+j*.18f), new Vector3(.229f,.023f,.029f), grimed);
            }

            var bounce = NightLight(bay,"Soft quay return light",new Vector3(2.88f,2.4f,-10.97f),LightType.Spot,
                "#ADD1E4", 2.05f, 10.5f);
            bounce.transform.rotation=Quaternion.LookRotation(new Vector3(-4.1f,-1.1f,3.7f));
            bounce.spotAngle=75f;
            bounce.innerSpotAngle=51f;
            var pilot = NightLight(bay,"Winch pilot practical",new Vector3(3.75f,2.73f,7.5f),LightType.Point,
                "#FF9F6F",.92f,3.8f);
            Box(bay,"Pump junction warning bead",pilot.transform.localPosition+Vector3.right*.11f,
                new Vector3(.072f,.081f,.069f),lampglow);
        }

        void WorkshopRoof(Transform shed, float z, int bay, Material roof, Material frame)
        {
            const int widthSegments = 12;
            Vector3 At(int step, float localZ)
            {
                float x = (step-6) * .97f;
                float arch = 6.69f + .91f * (1f - Mathf.Pow(Mathf.Abs(x)/5.82f,1.55f));
                return new Vector3(x,arch,localZ);
            }

            for (int i = 0; i < widthSegments; i++)
            {
                Vector3 a = At(i,z), b = At(i+1,z);
                BoxBeam(shed,"Rolled canopy arch rib",a,b,.118f,frame);
                Vector3 seam = At(i,z+3.39f);
                Box(shed,"Raised standing seam",seam,new Vector3(.044f,.071f,6.72f),frame);
                bool skylight = i >= 4 && i <= 7 && (bay!= 1 || i==5 || i==6);
                if (skylight)
                {
                    for (int brace=1;brace<4;brace++)
                        BoxBeam(shed, "Skylight crossbar", At(i,z+brace*1.68f), At(i+1,z+brace*1.68f),.061f,frame);
                    continue;
                }

                var panel = Box(shed, "Segmented zinc canopy", (a + b)*.5f+Vector3.forward*3.398f,
                    new Vector3(Vector3.Distance(a,b)+.026f,.095f,6.77f), roof);
                panel.localRotation=Quaternion.Euler(0f,0f,Mathf.Atan2(b.y-a.y,b.x-a.x)*Mathf.Rad2Deg);
            }
        }

        void WorkshopAssets(Transform parent)
        {
            var trolley = NewGroup("Enamel overhead traveling crane",parent,new Vector3(0f,2.69f,5.87f));
            FitWorkshopAsset(trolley,"overhead_crane",new Vector3(9.55f,3.03f,2.06f),Quaternion.identity);
            var cart = NewGroup("Utility hand truck",parent,new Vector3(-3.96f,.035f,-8.04f));
            FitWorkshopAsset(cart,"hand_truck",new Vector3(.47f,1.20f,.59f),Quaternion.Euler(0f,54f,0f));
            SolidVolume(cart,"Hand truck collision",new Vector3(0f,.56f,0f),new Vector3(.39f,1.12f,.42f));
        }

        static void FitWorkshopAsset(Transform root,string asset,Vector3 size,Quaternion rotation)
        {
            string path = Art + "Workshop/" + asset + "/" + asset + "_1k.gltf";
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(prefab==null) throw new System.InvalidOperationException("Missing workshop model " + path);
            var holder=NewGroup("Model fit",root,Vector3.zero);
            var item=(GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab);
            item.transform.SetParent(holder,false);
            item.transform.localRotation=rotation;
            var renderers=item.GetComponentsInChildren<MeshRenderer>();
            if(renderers.Length==0) throw new System.InvalidOperationException("Empty workshop model " + path);
            var bounds=renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            var scale=new Vector3(size.x/bounds.size.x,size.y/bounds.size.y,size.z/bounds.size.z);
            holder.localScale=scale;
            holder.localPosition=-Vector3.Scale(
                new Vector3(bounds.center.x-root.position.x,bounds.min.y-root.position.y,bounds.center.z-root.position.z),scale);
        }

        void ShedLight(Transform parent, Vector3 pos, Vector3 target, string tint, float intensity, float range,
            float angle, Material lens, bool castsShadows = false)
        {
            var mount = NewGroup("Suspended loading floodlight", parent, pos);
            mount.rotation = Quaternion.LookRotation(target - pos);
            Box(mount, "Floodlight back", Vector3.back * .13f, new Vector3(.61f,.38f,.29f), dark);
            Box(mount, "Frosted lens", Vector3.forward * .038f, new Vector3(.49f,.29f,.051f), lens);
            var spot = NightLight(mount, "Loading pool", Vector3.forward * .12f,
                LightType.Spot, tint, intensity, range);
            spot.spotAngle = angle;
            spot.innerSpotAngle = angle * .51f;
            if (castsShadows)
            {
                spot.shadows = LightShadows.Soft;
                spot.shadowStrength = .72f;
                spot.shadowResolution = LightShadowResolution.Medium;
                spot.shadowBias = .045f;
                spot.shadowNormalBias = .22f;
            }
        }

        void FreightPallet(Transform parent, Vector3 position, Material wrap, Material safety, float height)
        {
            var group = NewGroup("Strapped cargo pallet", parent, position);
            for (int i = -1; i <= 1; i++)
                Box(group, "Pallet runner", new Vector3(i * .43f,.071f,0f),
                    new Vector3(.145f,.14f,.94f), wood);
            Box(group, "Pallet deck", new Vector3(0f,.16f,0f), new Vector3(1.29f,.07f,1.02f), wood);
            Box(group, "Cargo mass", Vector3.up * (.19f + height * .5f), new Vector3(1.14f,height,.87f), wrap, true);
            foreach (float x in new[] { -.34f, .34f })
            {
                Box(group, "Cargo strap crown", new Vector3(x,height + .197f,0f), new Vector3(.065f,.014f,.9f), safety);
                for (int side = -1; side <= 1; side += 2)
                    Box(group, "Cargo strap", new Vector3(x,.19f + height * .5f,side * .439f),
                        new Vector3(.064f,height,.014f), safety);
            }
            Cover.Add(position + new Vector3(0f,0f,-.91f));
            Cover.Add(position + new Vector3(0f,0f,.91f));
        }

        static void BoxBeam(Transform parent, string name, Vector3 a, Vector3 b, float width, Material material)
        {
            var beam = Box(parent, name, (a + b) * .5f, new Vector3(width, Vector3.Distance(a, b), width), material);
            beam.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
        }
    }
}
