using UnityEngine;
using UnityEngine.Rendering;

public static partial class HarborStage
{
    sealed partial class District
    {
        void SouthCheckpoint(Transform gate)
        {
            var portal = NewGroup("Pier 04 · customs frame", gate, new Vector3(0f, .02f, -15.2f));
            var oxide = OxideEnamel();
            var structural = Material("Port · painted steel", "#637276", .30f, .08f);
            var ivory = Material("Port · warm enamel", "#BEAF8A", .26f);

            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 5.85f;
                SolidVolume(portal, side < 0 ? "Left arch pier collision" : "Right arch pier collision",
                    new Vector3(x, 3f, 0f), new Vector3(.95f, 6f, 1.05f));
                Box(portal, "Cast concrete pier", new Vector3(x, .73f, 0f),
                    new Vector3(.92f, 1.46f, 1.04f), wall);
                Box(portal, "Pressed channel upright", new Vector3(x, 3.44f, 0f),
                    new Vector3(.57f, 4.38f, .70f), oxide);
                Box(portal, "Upright flange", new Vector3(x, 3.49f, -.355f),
                    new Vector3(.82f, 4.34f, .12f), structural);
                Box(portal, "Inspection index plate", new Vector3(x, 2.65f, -.426f),
                    new Vector3(.61f, 1.27f, .045f), ivory);
                Label(portal, side < 0 ? "S\n04" : "04\nN", new Vector3(x, 2.65f, -.455f),
                    0f, "#353E3B", .057f);
                BoxBeam(portal, "Portal knee brace", new Vector3(x, 4.03f, .10f),
                    new Vector3(side * 4.27f, 5.49f, .10f), .22f, oxide);

                Box(portal, "Hooded inspection lamp", new Vector3(side * 3.81f, 5.21f, -.17f),
                    new Vector3(.54f, .24f, .48f), structural);
                Box(portal, "Inspection lens", new Vector3(side * 3.81f, 5.075f, -.17f),
                    new Vector3(.40f, .045f, .30f), amber);
                Box(portal, "Pier service panel", new Vector3(x, 1.63f, -.40f),
                    new Vector3(.44f, .53f, .16f), side < 0 ? structural : oxide);

                Vector3 origin = new Vector3(side * 3.81f, 5.055f, -.17f);
                var pool = NightLight(portal, "Customs apron pool", origin, LightType.Spot,
                    side < 0 ? "#FFE1BF" : "#F0EBE0", side < 0 ? 2.65f : 1.65f, 10f);
                pool.transform.localRotation = Quaternion.LookRotation(
                    new Vector3(side * 1.35f, 0f, -2.3f) - origin);
                pool.spotAngle = 77f;
                pool.innerSpotAngle = 41f;
                if (side < 0)
                {
                    pool.shadows = LightShadows.Soft;
                    pool.shadowStrength = .75f;
                    pool.shadowResolution = LightShadowResolution.Medium;
                    pool.shadowBias = .045f;
                    pool.shadowNormalBias = .22f;
                }
            }

            Box(portal, "Portal header", new Vector3(0f, 5.53f, 0f),
                new Vector3(12.21f, .58f, .78f), oxide);
            Box(portal, "Header bottom flange", new Vector3(0f, 5.245f, 0f),
                new Vector3(12.36f, .12f, .90f), structural);
            Box(portal, "Number-board hanger", new Vector3(0f, 5.13f, -.30f),
                new Vector3(4.25f, .58f, .12f), structural);
            NeonBillboard(portal, "Pier 04 arrival board", "Sign_NeonHarbor.png",
                new Vector3(0f, 4.72f, -.43f), new Vector3(4.7f, 1.31f, .16f), Quaternion.identity);
        }

        Material OxideEnamel() => Material("Port · oxide enamel", "#AC7257", .31f, .04f);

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
                        new Vector3(x, 0f, z), new Vector3(width, 8.25f, 1f), asphalt);
                    tile.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    tile.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        void LoadingApron()
        {
            var group = NewGroup("South apron · pavement and utility marks", roads, Vector3.zero);
            var patch = Material("Port · asphalt repair", "#555A57", .14f, texture: (Texture2D)asphalt.mainTexture);
            patch.SetFloat("_WorldUVScale", .72f);
            patch.SetFloat("_Variation", .29f);
            var sawCut = Material("Port · expansion joint", "#444643", .12f);
            var cover = Material("Port · service plate", "#676D67", .28f, .27f);
            var stripe = Material("Port · pavement ochre", "#BA975D", .16f);

            foreach (var (x, z, width, length) in new[]
            {
                (-2.47f, -22.92f, 2.37f, 3.04f), (1.82f, -19.77f, 1.64f, 2.32f),
                (-2.74f, -16.90f, 1.92f, 2.16f), (2.27f, -11.96f, 2.52f, 1.52f),
                (1.20f, -4.24f, 2.62f, 2.00f), (-1.91f, 7.20f, 2.62f, 1.93f)
            })
            {
                FlatDressing(group, "Repaired asphalt inset", new Vector3(x, .002f, z),
                    new Vector3(width, .004f, length), patch);
                FlatDressing(group, "Saw-cut along repair", new Vector3(x - width * .5f, .004f, z),
                    new Vector3(.035f, .005f, length + .024f), sawCut);
            }

            foreach (float z in new[] { -17.40f, -12.11f, 6.65f })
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
            var lettering = Label(group, "04  /  CARGO", new Vector3(2.86f, .015f, -16.46f),
                0f, "#A89360", .078f);
            lettering.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }

        static Transform FlatDressing(Transform parent, string name, Vector3 at, Vector3 size, Material surface)
        {
            var part = Box(parent, name, at, size, surface);
            part.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return part;
        }
    }
}
