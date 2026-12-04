using UnityEngine;
using UnityEngine.Rendering;

public static partial class HarborStage
{
    sealed partial class District
    {
        void SouthCheckpoint(Transform gate)
        {
            var portal = NewGroup("Pier 04 · customs frame", gate, new Vector3(0f, .02f, -15.2f));
            foreach (int side in new[] { -1, 1 })
                SolidVolume(portal, side < 0 ? "Left arch pier collision" : "Right arch pier collision",
                    new Vector3(side * 5.85f, 3f, 0f), new Vector3(.95f, 6f, 1.05f));
            PierModel(portal, "Pier Survey Gantry", Vector3.zero, Quaternion.identity);
        }

        void RoadRenderTiles()
        {
            // The Built-in Forward path picks additional lights for each renderer's bounds.
            // Meter-space UVs keep the asphalt texture continuous across these visual tiles.
            var tiles = NewGroup("Asphalt lighting tiles", roads, Vector3.zero);
            for (int row = 0; row < 8; row++)
            {
                float z = -33f + (row + .5f) * 8.25f;
                foreach (var (x, width) in new[] { (-18f, 26f), (0f, 10f), (18f, 26f) })
                {
                    var tile = Primitive(tiles, PrimitiveType.Quad, "Continuous asphalt tile",
                        new Vector3(x, 0f, z), new Vector3(width, 8.25f, 1f), row < 3 ? apronAsphalt : asphalt);
                    tile.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    tile.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        void LoadingApron()
        {
            var group = NewGroup("South apron · pavement and utility marks", roads, Vector3.zero);
            var patch = Material("Pier04/South apron repair", "#5C6066", .20f, texture: (Texture2D)apronAsphalt.mainTexture);
            patch.SetFloat("_WorldUVScale", .72f);
            patch.SetFloat("_Variation", .18f);
            patch.SetFloat("_AlbedoStrength", .78f);
            var sawCut = Material("Port · expansion joint", "#444643", .12f);
            var cover = Material("Port · service plate", "#676D67", .28f, .27f);
            var stripe = Material("Port · pavement ochre", "#BA975D", .16f);

            foreach (var (x, z, width, length) in new[]
            {
                (-2.47f, -22.92f, 2.37f, 3.04f), (1.82f, -19.77f, 1.64f, 2.32f),
                (-2.74f, -16.90f, 1.92f, 2.16f), (2.27f, -11.96f, 2.52f, 1.52f),
                (1.20f, -9.24f, 2.38f, 1.14f)
            })
            {
                RepairPolygon(group, x, z, width, length, patch);
            }

            var previousPatch = Material("Port · asphalt repair", "#555A57", .13f,
                texture: (Texture2D)asphalt.mainTexture);
            previousPatch.SetFloat("_WorldUVScale", .72f);
            previousPatch.SetFloat("_Variation", .29f);
            foreach (var (x, z) in new[] { (1.20f, -4.24f), (-1.91f, 7.20f) })
            {
                float length = z < 0f ? 2.00f : 1.93f;
                FlatDressing(group, "Existing repaired asphalt inset", new Vector3(x, .002f, z),
                    new Vector3(2.62f, .004f, length), previousPatch);
                FlatDressing(group, "Existing asphalt saw cut", new Vector3(x - 1.31f, .004f, z),
                    new Vector3(.035f, .005f, length + .024f), sawCut);
            }

            foreach (float z in new[] { -17.40f, -12.11f, -8.25f, 6.65f })
            {
                FlatDressing(group, "Flush utility channel", new Vector3(0f, .004f, z),
                    new Vector3(8.88f, .008f, .21f), sawCut);
                for (int i = -2; i <= 2; i++)
                    FlatDressing(group, "Modular service plate", new Vector3(i * 1.71f, .008f, z),
                        new Vector3(1.66f, .009f, .138f), cover);
            }

            for (int i = 0; i < 4; i++)
            {
                var mark = FlatDressing(group, "Lay-by hatch", new Vector3(3.66f, .009f, -23.56f + i * .48f),
                    new Vector3(.048f, .008f, .59f), stripe);
                mark.localRotation = Quaternion.Euler(0f, 46f, 0f);
            }

            // ZZZ Hollow industrial diagonal hazard stripes & steel utility inspection plates (zero colliders)
            for (int side = -1; side <= 1; side += 2)
            {
                for (int h = 0; h < 6; h++)
                {
                    var haz = FlatDressing(group, "Apron industrial hazard stripe",
                        new Vector3(side * 4.10f, 0.008f, -21.8f + h * 0.56f),
                        new Vector3(0.14f, 0.006f, 0.78f), stripe);
                    haz.localRotation = Quaternion.Euler(0f, side * 42f, 0f);
                }
            }
            ImportSurface(Pier + "ZZZ_SteelDeck_Normal.png", UnityEditor.TextureImporterType.NormalMap);
            ImportSurface(Pier + "ZZZ_SteelDeck_Mask.png", UnityEditor.TextureImporterType.Default);
            var steelDeck = Material("Port · ZZZ bolted steel deck", "#7F8E9B", .46f, .52f, PierTexture("ZZZ_SteelDeck_Albedo"), 1.6f);
            steelDeck.SetTexture("_BumpMap", PierTexture("ZZZ_SteelDeck_Normal"));
            steelDeck.SetTexture("_SurfaceMap", PierTexture("ZZZ_SteelDeck_Mask"));
            steelDeck.SetFloat("_AlbedoStrength", 0.88f);
            steelDeck.SetFloat("_BumpScale", 0.52f);
            steelDeck.SetFloat("_OcclusionStrength", 0.78f);
            steelDeck.SetFloat("_Variation", 0.12f);
            steelDeck.SetFloat("_UseNormal", 1f);
            steelDeck.SetFloat("_UseMask", 1f);
            steelDeck.EnableKeyword("_HARBOR_NORMAL");
            steelDeck.EnableKeyword("_HARBOR_MASK");

            FlatDressing(group, "Riveted deck access plate", new Vector3(-2.35f, 0.007f, -21.1f),
                new Vector3(2.45f, 0.006f, 2.15f), steelDeck);
            FlatDressing(group, "Riveted deck crossing apron", new Vector3(0f, 0.006f, -15.2f),
                new Vector3(8.6f, 0.005f, 2.8f), steelDeck);
            FlatDressing(group, "Riveted deck access rim", new Vector3(-2.35f, 0.005f, -21.1f),
                new Vector3(2.58f, 0.004f, 2.28f), sawCut);

            // Sixth-Street signature recessed twin steel tram rails along Pier Avenue (zero colliders)
            foreach (float rx in new[] { -0.72f, 0.72f })
            {
                FlatDressing(group, "Tram rail groove", new Vector3(rx, 0.003f, 0f),
                    new Vector3(0.11f, 0.004f, 58f), sawCut);
                FlatDressing(group, "Tram steel rail", new Vector3(rx, 0.005f, 0f),
                    new Vector3(0.052f, 0.005f, 58f), cover);
            }

            var lettering = Label(group, "04  /  CARGO", new Vector3(2.86f, .015f, -16.46f),
                0f, "#A89360", .078f);
            lettering.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }

        static void RepairPolygon(Transform parent, float x, float z, float width, float length, Material material)
        {
            var ground = NewGroup("Saw cut asphalt infill", parent, new Vector3(x, .003f, z));
            Vector3[] outline = {
                new Vector3(-.50f * width, 0, -.43f * length), new Vector3(-.47f * width, 0, .33f * length),
                new Vector3(-.31f * width, 0, .49f * length), new Vector3(.40f * width, 0, .49f * length),
                new Vector3(.50f * width, 0, .34f * length), new Vector3(.46f * width, 0, -.39f * length),
                new Vector3(.27f * width, 0, -.52f * length)
            };
            var triangles = new int[(outline.Length - 2) * 3];
            for (int i = 0; i < outline.Length - 2; i++)
            {
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = i + 2;
            }
            var mesh = new Mesh { name = "Saw cut asphalt infill", vertices = outline, triangles = triangles };
            mesh.RecalculateNormals();
            string assetPath = Pier + System.FormattableString.Invariant($"Asphalt patch {x:+0.00;-0.00}_{z:+0.00;-0.00}.asset");
            var saved = UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (saved == null)
            {
                UnityEditor.AssetDatabase.CreateAsset(mesh, assetPath);
                saved = mesh;
            }
            else
            {
                UnityEditor.EditorUtility.CopySerialized(mesh, saved);
                Object.DestroyImmediate(mesh);
            }
            ground.gameObject.AddComponent<MeshFilter>().sharedMesh = saved;
            var renderer = ground.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        static Transform FlatDressing(Transform parent, string name, Vector3 at, Vector3 size, Material surface)
        {
            var part = Box(parent, name, at, size, surface);
            part.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return part;
        }
    }
}
