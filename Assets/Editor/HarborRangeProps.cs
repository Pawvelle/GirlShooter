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
            var oxidized = Material("Breakwater oxidized iron", "#5C6668", .31f, .38f, concrete, 1.5f);
            var structural = Material("Breakwater safety enamel", "#A6624B", .27f, .07f, concrete, 2f);
            var rubber = Material("Breakwater black rubber", "#313333", .15f, 0f, null, 1f);
            var copper = Glow("Breakwater sodium indicator", "#E58B4F", 1.8f);
            var cyan = Glow("Breakwater terminal green", "#94C2DD", 1.8f);
            var north = NewGroup("North gantry and extraction", root, Vector3.zero);
            var northStructure = NewGroup("North transfer span collision shell", north, Vector3.zero);
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 5.10f;
                SolidVolume(northStructure, "Gantry crash footing", new Vector3(x, .36f, 25.25f),
                    new Vector3(1.07f, .73f, 1.16f));
                SolidVolume(northStructure, "Gantry column", new Vector3(x, 4.1f, 25.25f),
                    new Vector3(.36f, 7.5f, .46f));
                Container(north, new Vector3(side * (side < 0 ? 6.9f : 6.15f), .13f, side < 0 ? 24f : 16.9f),
                    side < 0 ? "SHORE  17" : "CUSTOMS  04");
                for (int i = 0; i < 7; i++)
                {
                    var stripe = Box(north, "Gantry apron safety stripe", new Vector3(side * (1.15f + i * .45f), .018f, 25.74f),
                        new Vector3(.19f, .012f, 1.58f), structural);
                    stripe.localRotation = Quaternion.Euler(0f, 35f, 0f);
                }
            }

            PierModel(north, "North Transfer Span", new Vector3(0f, 0f, 25.25f), Quaternion.identity);
            ShedLight(north, new Vector3(-3.9f, 7.06f, 24.99f), new Vector3(-.5f, .08f, 18.2f),
                "#FFE0B6", 3.30f, 14.0f, 48f, copper);
            var gantryCool = NightLight(north, "North gantry cool fill", new Vector3(3.6f, 7.16f, 24.93f),
                LightType.Spot, "#E1EBEC", 2.15f, 12.5f);
            gantryCool.transform.rotation = Quaternion.LookRotation(new Vector3(.5f, .08f, 24.8f) - gantryCool.transform.position);
            gantryCool.spotAngle = 55f;
            gantryCool.innerSpotAngle = 28f;

            var booth = NewGroup("North gate inspection point", north, new Vector3(0f, 0f, 30.28f));
            SolidVolume(booth, "Gate shield", new Vector3(0f, 1.37f, .57f),
                new Vector3(4.72f, 2.72f, .44f));
            PierModel(booth, "North Transfer Gatehouse", Vector3.zero, Quaternion.identity);
            DaySign(booth, "North", new Vector3(0f, 2.91f, -.38f), new Vector2(2.68f, .62f), Quaternion.identity);
            Cover.Add(new Vector3(5.79f, .1f, 21.18f));
            Cover.Add(new Vector3(-5.55f, .1f, 21.42f));

            var south = NewGroup("South cargo inspection", root, Vector3.zero);
            Container(south, new Vector3(-6.13f, .13f, -13.05f), "PIER  04");
            Container(south, new Vector3(6.31f, .13f, -11.75f), "SHORE  11");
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
            SolidVolume(root, "Crate shell", Vector3.up * (h * .5f), new Vector3(width, h, depth));
            PierModel(root, "Port Freight Chest", Vector3.zero, Quaternion.identity);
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

        void Container(Transform root, Vector3 at, string label)
        {
            var unit = NewGroup("Ribbed freight container " + label, root, at);
            PierModel(unit, "Pier Freight Container", Vector3.zero, Quaternion.identity,
                label == "PIER  04" || label == "CUSTOMS  04");
            SolidVolume(unit, "Container collision", new Vector3(0f, 1.28f, 0f), new Vector3(2.42f, 2.56f, 5.28f));
        }
    }
}
