using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class HarborStage
{
    sealed partial class District
    {
        public List<Light> AtmosphereLights { get; } = new List<Light>();

        void FreightShed()
        {
            var shed = NewGroup("Harbor customs shed", Root, Vector3.zero);
            var painted = Material("Freight · enamel steel", "#434C4A", 0.42f, 0.28f, concrete, 1.7f);
            var roof = Material("Freight · rolled steel", "#303C40", 0.48f, 0.3f, concrete, 2.2f);
            var yellow = Material("Freight · safety ochre", "#B08245", 0.35f, 0.14f);
            var orange = Glow("Freight · warning amber", "#FF9751", 2.7f);
            var canvas = Material("Freight · cargo wrap", "#526461", 0.28f, 0f, concrete, 2.5f);

            for (int bay = 0; bay < 4; bay++)
            {
                float z = -11.8f + bay * 6.8f;
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * 5.46f;
                    Box(shed, "Concrete crash shoe", new Vector3(x, 0.35f, z), new Vector3(.85f,.7f,.82f), wall, true);
                    Box(shed, "Riveted column", new Vector3(x, 3.03f, z), new Vector3(.31f,5.45f,.32f), painted, true);
                    for (int lip = -1; lip <= 1; lip += 2)
                    {
                        Box(shed, "Column flange", new Vector3(x, 3.11f, z + lip * .171f),
                            new Vector3(.48f, 5.39f, .071f), roof);
                        Box(shed, "Column foot", new Vector3(x, .72f, z),
                            new Vector3(.64f,.09f,.58f), roof);
                    }
                    for (int stripe = 0; stripe < 3; stripe++)
                    {
                        var mark = Box(shed, "Crash shoe safety marking", new Vector3(x - .24f + stripe * .235f, .47f, z - .416f),
                            new Vector3(.095f,.27f,.012f), yellow);
                        mark.localRotation = Quaternion.Euler(0f,0f,28f);
                    }
                    Vector3 foot = new Vector3(x, 4.75f, z);
                    Vector3 top = new Vector3(side * 4.42f, 5.91f, z);
                    BoxBeam(shed, "Column gusset", foot, top, .12f, roof);
                    Box(shed, "Overhead runway rail", new Vector3(side * 4.96f, 5.44f, z + 3.37f),
                        new Vector3(.19f,.26f,6.82f), painted);
                }

                Box(shed, "Portal girder", new Vector3(0f,5.77f,z),
                    new Vector3(11.48f,.37f,.37f), painted);
                Box(shed, "Lower truss chord", new Vector3(0f,6.0f,z), new Vector3(11.82f,.11f,.17f), roof);
                Box(shed, "Upper truss chord", new Vector3(0f,6.57f,z), new Vector3(11.82f,.13f,.2f), roof);
                for (int joist = -5; joist < 5; joist++)
                {
                    float x = joist * 1.12f;
                    BoxBeam(shed, "Truss diagonal", new Vector3(x,6.05f,z),
                        new Vector3(x + .59f,6.52f,z), .085f, metal);
                    BoxBeam(shed, "Truss diagonal", new Vector3(x + .59f,6.52f,z),
                        new Vector3(x + 1.12f,6.05f,z), .085f, metal);
                }

                if (bay == 3) continue;
                for (int seam = 0; seam < 7; seam++)
                {
                    float x = -5.8f + seam * 1.78f;
                    // The open crown and alternating panel lengths leave glimpses of the harbor sky.
                    float length = (bay == 1 && seam >= 2 && seam <= 4) ? 2.9f : 6.65f;
                    Box(shed, "Standing-seam roof panel", new Vector3(x + .83f,6.71f,z + length * .5f),
                        new Vector3(1.71f,.105f,length), roof);
                    Box(shed, "Roof standing seam", new Vector3(x,6.77f,z + length * .5f),
                        new Vector3(.062f,.085f,length), painted);
                }
            }

            var signboard = NewGroup("Customs arrival board", shed, new Vector3(-.1f, 5.26f, -12.03f));
            Box(signboard, "Backplate", Vector3.zero, new Vector3(5.68f,.61f,.116f), dark);
            Box(signboard, "Amber end marker", new Vector3(-2.60f,0f,-.064f), new Vector3(.095f,.4f,.024f), orange);
            Box(signboard, "Amber end marker", new Vector3(2.60f,0f,-.064f), new Vector3(.095f,.4f,.024f), orange);
            Label(signboard, "CUSTOMS   /   PIER 04", new Vector3(0f,0f,-.078f), 0f, "#E5DCCA", .069f);

            ShedLight(shed, new Vector3(-3.8f,5.37f,-11.72f), new Vector3(-.95f,.1f,-8.8f),
                "#FFD2A1", 7.8f, 11.0f, 43f, orange);
            ShedLight(shed, new Vector3(3.34f,5.43f,-4.87f), new Vector3(.15f,.11f,-.35f),
                "#FFB273", 7.1f, 12.5f, 51f, amber);
            ShedLight(shed, new Vector3(-3.87f,5.43f,1.79f), new Vector3(-.65f,.21f,6.52f),
                "#C6E5E0", 6.6f, 12.0f, 46f, sign);
            ShedLight(shed, new Vector3(3.5f,5.4f,8.56f), new Vector3(.4f,.12f,11.84f),
                "#FFDDB8", 7.4f, 11.4f, 43f, amber);

            for (int side = -1; side <= 1; side += 2)
                Box(shed, "Freight clearance line", new Vector3(side * 3.71f,.016f,-1.9f),
                    new Vector3(.09f,.01f,17.8f), yellow);

            LoadingHoist(shed, yellow, roof, orange);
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
            probe.intensity = .75f;
        }

        void LoadingHoist(Transform shed, Material painted, Material steel, Material signal)
        {
            var head = NewGroup("Fixed freight hoist", shed, new Vector3(3.88f,4.87f,5.2f));
            Box(head, "Trolley bridge", new Vector3(0f,.34f,0f), new Vector3(2.47f,.26f,.5f), steel);
            Box(head, "Winch motor", new Vector3(0f,.1f,0f), new Vector3(.51f,.43f,.59f), painted);
            Cylinder(head, "Winch drum", new Vector3(0f,-.19f,0f), .29f, .34f, steel,
                Quaternion.Euler(90f,0f,0f));
            for (int side = -1; side <= 1; side += 2)
            {
                BoxBeam(head, "Suspension cable", new Vector3(side * .11f,-.19f,0f),
                    new Vector3(side * .065f,-1.90f,.07f), .024f, metal);
                Box(head, "Trolley wheel housing", new Vector3(side * .63f,.24f,0f),
                    new Vector3(.22f,.18f,.32f), painted);
            }
            Box(head, "Hook block", new Vector3(0f,-1.91f,.07f), new Vector3(.31f,.26f,.24f), painted);
            Box(head, "Hook shank", new Vector3(.052f,-2.17f,.07f), new Vector3(.063f,.29f,.078f), steel);
            Box(head, "Hook nose", new Vector3(-.032f,-2.282f,.07f), new Vector3(.18f,.068f,.078f), steel);
            Box(head, "Winch power indicator", new Vector3(0f,.06f,-.303f),
                new Vector3(.091f,.042f,.025f), signal);
        }

        void ShedLight(Transform parent, Vector3 pos, Vector3 target, string tint, float intensity, float range,
            float angle, Material lens)
        {
            var mount = NewGroup("Suspended loading floodlight", parent, pos);
            mount.rotation = Quaternion.LookRotation(target - pos);
            Box(mount, "Floodlight back", Vector3.back * .13f, new Vector3(.61f,.38f,.29f), dark);
            Box(mount, "Frosted lens", Vector3.forward * .038f, new Vector3(.49f,.29f,.051f), lens);
            var spot = NightLight(mount, "Loading pool and mist", Vector3.forward * .12f,
                LightType.Spot, tint, intensity, range);
            spot.spotAngle = angle;
            spot.innerSpotAngle = angle * .68f;
            spot.renderMode = LightRenderMode.ForcePixel;
            spot.shadows = LightShadows.Soft;
            spot.shadowStrength = .91f;
            spot.shadowBias = .045f;
            AtmosphereLights.Add(spot);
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
