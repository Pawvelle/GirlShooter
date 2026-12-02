using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static partial class HarborStage
{
    sealed partial class District
    {
        Mesh barrierShape;
        Material barrierConcrete;

        void RangeProps()
        {
            var root = NewGroup("Dockside equipment", props, Vector3.zero);
            var oxidized = Material("Breakwater oxidized iron", "#3B4850", .32f, .38f, concrete, 1.5f);
            var structural = Material("Breakwater safety enamel", "#986343", .44f, .30f, concrete, 2f);
            var gatePaint = Material("Breakwater cargo enamel", "#315358", .40f, .37f, concrete, 2.5f);
            var rubber = Material("Breakwater black rubber", "#1E252A", .19f, .06f);
            var copper = Glow("Breakwater sodium indicator", "#FF8853", 1.62f);
            var cyan = Glow("Breakwater terminal green", "#83E8CE", 1.55f);
            var north = NewGroup("North gantry and extraction", root, Vector3.zero);
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 5.10f;
                Box(north, "Gantry crash footing", new Vector3(x, .36f, 25.25f),
                    new Vector3(1.07f, .73f, 1.16f), wall, true);
                Box(north, "Gantry column", new Vector3(x, 4.1f, 25.25f), new Vector3(.36f, 7.5f, .46f), structural, true);
                Box(north, "Gantry I flange", new Vector3(x, 4.1f, 25.0f), new Vector3(.69f, 7.5f, .054f), oxidized);
                BoxBeam(north, "Diagonal knee bracing", new Vector3(x, 5.65f, 25.21f),
                    new Vector3(side * 3.25f, 7.15f, 25.21f), .17f, metal);
                Box(north, "Gantry foot warning", new Vector3(x, .62f, 24.656f),
                    new Vector3(.68f, .14f, .028f), copper);
                Container(north, new Vector3(side * (side < 0 ? 6.9f : 6.15f), .13f, side < 0 ? 24f : 16.9f),
                    side < 0 ? gatePaint : structural, oxidized, rubber, side < 0 ? "SHORE  17" : "CUSTOMS  04");
                for (int i = 0; i < 7; i++)
                {
                    var stripe = Box(north, "Gantry apron safety stripe", new Vector3(side * (1.15f + i * .45f), .018f, 25.74f),
                        new Vector3(.19f, .012f, 1.58f), structural);
                    stripe.localRotation = Quaternion.Euler(0f, 35f, 0f);
                }
            }

            Box(north, "Gantry main beam", new Vector3(0f, 7.54f, 25.24f), new Vector3(11.1f, .57f, .61f), structural);
            Box(north, "Gantry service walkway", new Vector3(0f, 7.54f, 25.86f), new Vector3(10.45f, .11f, .79f), oxidized);
            Box(north, "Gantry top rail", new Vector3(0f, 8.46f, 26.21f), new Vector3(10.7f, .069f, .072f), metal);
            for (int i = -4; i <= 4; i++)
                Box(north, "Gantry handrail upright", new Vector3(i * 1.25f, 8f, 26.21f), new Vector3(.055f, .92f, .053f), metal);
            Box(north, "North egress sign back", new Vector3(0f, 6.91f, 24.89f), new Vector3(4.43f, .46f, .092f), rubber);
            Label(north, "NORTH GANTRY  /  03", new Vector3(0f, 6.91f, 24.824f), 0f, "#DBD6C9", .055f);

            ShedLight(north, new Vector3(-3.9f, 7.06f, 24.99f), new Vector3(-.5f, .08f, 18.2f),
                "#FFD4AB", 6.2f, 19f, 48f, copper);
            ShedLight(north, new Vector3(3.6f, 7.16f, 24.93f), new Vector3(.5f, .08f, 24.8f),
                "#95C6EB", 4.8f, 16f, 55f, cyan);

            Box(north, "Gantry control gallery", new Vector3(0f, 5.78f, 30.86f), new Vector3(8.9f, 2.53f, 1.61f), oxidized);
            Box(north, "Gantry gallery brow", new Vector3(0f, 7.07f, 30.08f), new Vector3(9.2f, .24f, 1.7f), structural);
            for (int i = -3; i <= 3; i++)
            {
                float x = i * 1.19f;
                Box(north, "Ventilation aperture", new Vector3(x, 5.89f, 30.044f), new Vector3(.93f, .69f, .058f), rubber);
                for (int slat = 0; slat < 4; slat++)
                {
                    var louver = Box(north, "Steel ventilation louver", new Vector3(x, 5.62f + slat * .172f, 29.994f),
                        new Vector3(.84f, .063f, .088f), gatePaint);
                    louver.localRotation = Quaternion.Euler(25f, 0f, 0f);
                }
            }
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 4.47f;
                Box(north, "Overhead conduit chase", new Vector3(x, 6.78f, 28.22f),
                    new Vector3(.84f, .26f, 5.78f), oxidized);
                for (int j = 0; j < 3; j++)
                {
                    float wireX = x + (j - 1) * .175f;
                    Cylinder(north, "Power conduit", new Vector3(wireX, 6.52f, 28.1f), .085f, 4.57f,
                        j == 1 ? structural : metal, Quaternion.Euler(90f, 0f, 0f));
                }
                for (int j = 0; j <= 3; j++)
                    Box(north, "Conduit saddle", new Vector3(x, 6.48f, 26.1f + j * 1.29f),
                        new Vector3(.62f, .063f, .09f), gatePaint);
            }
            Box(north, "Extraction canopy", new Vector3(0f, 3.82f, 29.63f),
                new Vector3(5.4f, .13f, 3.19f), gatePaint);
            for (int i = -2; i <= 2; i++)
                Box(north, "Canopy rib", new Vector3(i * 1.08f, 3.76f, 29.63f), new Vector3(.065f, .19f, 3.25f), oxidized);

            var booth = NewGroup("North gate inspection point", north, new Vector3(0f, 0f, 30.28f));
            Box(booth, "Gate shield", new Vector3(0f, 1.37f, .57f), new Vector3(4.72f, 2.72f, .44f), oxidized, true);
            Box(booth, "Gate casing", new Vector3(0f, 2.79f, .18f), new Vector3(4.85f, .25f, .94f), structural);
            Box(booth, "Walkway mat", new Vector3(0f, .025f, -1.09f), new Vector3(3.41f, .04f, 1.6f), rubber);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(booth, "Gate piston cover", new Vector3(side * 2.28f, 1.26f, .05f), new Vector3(.39f, 2.46f, .45f), structural);
                Box(booth, "Gate sealed status", new Vector3(side * 2.43f, 2.34f, -.21f), new Vector3(.10f, .26f, .03f), copper);
            }
            Label(booth, "AUTHORIZED EGRESS", new Vector3(0f, 2.74f, -.301f), 0f, "#DDDAD0", .041f);
            Cover.Add(new Vector3(5.79f, .1f, 21.18f));
            Cover.Add(new Vector3(-5.55f, .1f, 21.42f));

            var south = NewGroup("South cargo inspection", root, Vector3.zero);
            Container(south, new Vector3(-6.13f, .13f, -13.05f), structural, oxidized, rubber, "PIER  04");
            Container(south, new Vector3(6.31f, .13f, -11.75f), gatePaint, oxidized, rubber, "SHORE  11");
            Box(south, "Inspection bollard island", new Vector3(-2.74f, .22f, -11.46f),
                new Vector3(1.28f, .44f, 2.60f), oxidized, true);
            Box(south, "Inspection island cap", new Vector3(-2.74f, .43f, -11.46f),
                new Vector3(1.24f, .07f, 2.56f), structural);
            for (int i = -1; i <= 1; i++)
                Cylinder(south, "Inspection bollard", new Vector3(-2.74f, .62f, -11.46f + i * .84f),
                    .17f, .39f, rubber, Quaternion.identity);
            Cover.Add(new Vector3(-3.98f, .10f, -11.44f));
        }

        void TransitCase(Transform root, float width, float h, float depth)
        {
            Box(root, "Crate shell", Vector3.up * (h * .5f), new Vector3(width, h, depth), teal, true);
            Box(root, "Crate lid", Vector3.up * (h - .035f), new Vector3(width + .055f, .11f, depth + .055f), dark);
            foreach (int face in new[] { -1, 1 })
            {
                float z = face * depth * .5f;
                Box(root, "Recessed industrial face", new Vector3(0f, h * .49f, z),
                    new Vector3(width - .215f, h * .69f, .025f), dark);
                for (int i = -4; i <= 4; i++)
                    Box(root, "Pressed stiffening rib", new Vector3(i * .214f, h * .49f, z + face * .018f),
                        new Vector3(.12f, h * .62f, .047f), teal);
                foreach (int side in new[] { -1, 1 })
                {
                    float x = side * (width * .5f - .063f);
                    Box(root, "Replaceable corner extrusion", new Vector3(x, h * .5f, z),
                        new Vector3(.14f, h, .12f), metal);
                    for (int j = 0; j < 3; j++)
                        Cylinder(root, "Rivet head", new Vector3(x, .19f + j * .43f, z + face * .061f),
                            .044f, .029f, dark, Quaternion.Euler(90f, 0f, 0f));
                }
                Box(root, "Lid release keeper", new Vector3(.49f, h * .88f, z + face * .048f),
                    new Vector3(.19f, .149f, .058f), metal);
                Box(root, "Recessed keeper pull", new Vector3(.49f, h * .88f, z + face * .077f),
                    new Vector3(.071f, .047f, .027f), dark);
            }
            Box(root, "Crate locator plaque", new Vector3(-.54f, h * .72f, -depth * .5f - .058f),
                new Vector3(.39f, .145f, .026f), dark);
            Label(root, "PORT / 04", new Vector3(-.54f, h * .72f, -depth * .5f - .074f), 0f, "#C9D7CB", .028f);
            for (int i = -1; i <= 1; i++)
                Box(root, "Fork lift skid", new Vector3(i * .88f, .065f, 0f), new Vector3(.19f, .13f, depth + .15f), dark);
        }

        void ConcreteBarrier(Transform parent)
        {
            if (barrierShape == null)
            {
                barrierConcrete = TexturedStreet("Breakwater cast concrete", "concrete_pavement_02", "#B1ACA2",
                    new Vector2(.78f, .68f), .27f);
                barrierShape = BuildBarrierMesh();
            }
            var shape = NewGroup("Tapered cast concrete", parent, Vector3.zero);
            shape.gameObject.AddComponent<MeshFilter>().sharedMesh = barrierShape;
            shape.gameObject.AddComponent<MeshRenderer>().sharedMaterial = barrierConcrete;
            shape.gameObject.AddComponent<MeshCollider>().sharedMesh = barrierShape;
            for (int side = -1; side <= 1; side += 2)
            {
                Box(parent, "Reflective directional strip", new Vector3(0f, .628f, side * .213f),
                    new Vector3(.97f, .094f, .019f), dark);
                for (int i = -3; i <= 3; i++)
                {
                    var paint = Box(parent, "Amber strip", new Vector3(i * .13f, .628f, side * .226f),
                        new Vector3(.064f, .091f, .010f), i % 2 == 0 ? white : red);
                    paint.localRotation = Quaternion.Euler(0f, 0f, 22f * side);
                }
            }
            foreach (float x in new[] { -.51f, .51f })
            {
                Box(parent, "Lifting eye base", new Vector3(x, .968f, 0f), new Vector3(.15f, .012f, .093f), metal);
                Box(parent, "Rebar handle left", new Vector3(x - .042f, 1.005f, 0f),
                    new Vector3(.022f, .073f, .020f), dark);
                Box(parent, "Rebar handle right", new Vector3(x + .042f, 1.005f, 0f),
                    new Vector3(.022f, .073f, .020f), dark);
                Box(parent, "Rebar handle center", new Vector3(x, 1.04f, 0f),
                    new Vector3(.10f, .02f, .020f), dark);
            }
        }

        static Mesh BuildBarrierMesh()
        {
            const string asset = Art + "Breakwater Concrete Barrier.asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(asset);
            if (old != null) return old;
            var profile = new Vector2[] { new Vector2(0f, -.325f), new Vector2(.225f, -.325f),
                new Vector2(.52f, -.23f), new Vector2(.965f, -.135f), new Vector2(.965f, .135f),
                new Vector2(.52f, .23f), new Vector2(.225f, .325f), new Vector2(0f, .325f) };
            var points = new List<Vector3>();
            var coordinates = new List<Vector2>();
            var faces = new List<int>();
            Vector3 At(float x, int vertex) => new Vector3(x, profile[vertex].x, profile[vertex].y);
            for (int i = 0; i < profile.Length; i++)
            {
                int next = (i + 1) % profile.Length;
                int v = points.Count;
                points.AddRange(new[] { At(-.965f, i), At(.965f, i), At(.965f, next), At(-.965f, next) });
                coordinates.AddRange(new[] { new Vector2(0f,0f), new Vector2(1f,0f), new Vector2(1f,.42f), new Vector2(0f,.42f) });
                faces.AddRange(new[] { v, v + 2, v + 1, v, v + 3, v + 2 });
            }
            foreach (int side in new[] { -1, 1 })
            {
                int center = points.Count;
                points.Add(new Vector3(side * .965f, .43f, 0f));
                coordinates.Add(new Vector2(.5f, .45f));
                for (int i = 0; i < profile.Length; i++)
                {
                    points.Add(At(side * .965f, i));
                    coordinates.Add(new Vector2(.5f + profile[i].y, profile[i].x));
                }
                for (int i = 0; i < profile.Length; i++)
                {
                    int first = center + 1 + i, second = center + 1 + (i + 1) % profile.Length;
                    if (side < 0) faces.AddRange(new[] { center, second, first });
                    else faces.AddRange(new[] { center, first, second });
                }
            }
            var mesh = new Mesh { name = "Breakwater tapered concrete" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, coordinates);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, asset);
            return mesh;
        }

        void Container(Transform root, Vector3 at, Material enamel, Material frame, Material rubber, string label)
        {
            var unit = NewGroup("Ribbed freight container " + label, root, at);
            Box(unit, "Enamel body", Vector3.up * 1.29f, new Vector3(2.39f, 2.56f, 5.25f), enamel, true);
            foreach (int side in new[] { -1, 1 })
            {
                for (int i = -8; i <= 8; i++)
                    Box(unit, "Rolled panel corrugation", new Vector3(side * 1.213f, 1.3f, i * .29f),
                        new Vector3(.062f, 2.34f, .128f), enamel);
                foreach (int height in new[] { 0, 1 })
                    Box(unit, "Container edge beam", new Vector3(side * 1.214f, .093f + height * 2.39f, 0f),
                        new Vector3(.13f, .13f, 5.38f), frame);
                foreach (int end in new[] { -1, 1 })
                    Box(unit, "Container corner casting", new Vector3(side * 1.20f, 1.28f, end * 2.64f),
                        new Vector3(.15f, 2.63f, .14f), frame);
                Cylinder(unit, "Door locking rod", new Vector3(side * .52f, 1.29f, -2.669f),
                    .053f, 2.39f, frame, Quaternion.identity);
                for (int hinge = 0; hinge < 3; hinge++)
                    Box(unit, "Door hinge", new Vector3(side * 1.02f, .41f + hinge * .88f, -2.65f),
                        new Vector3(.22f, .09f, .13f), frame);
            }
            Box(unit, "Door center gasket", new Vector3(0f, 1.29f, -2.638f), new Vector3(.026f, 2.42f, .03f), rubber);
            Box(unit, "Door manufacturer plaque", new Vector3(-.81f, 1.96f, -2.654f),
                new Vector3(.29f, .21f, .035f), frame);
            Label(unit, label, new Vector3(.10f, 2.16f, -2.653f), 0f, "#E2D5BC", .043f);
        }
    }
}
