using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class HarborStage
{
    sealed partial class District
    {
        const string Pier = Art + "Pier04/";
        readonly Dictionary<string, Material> pierSurfaces = new Dictionary<string, Material>();
        Material alternateFreightPaint;

        Texture2D PierTexture(string name)
        {
            var asset = AssetDatabase.LoadAssetAtPath<Texture2D>(Pier + name + ".png");
            if (asset == null) throw new InvalidOperationException("Missing Pier 04 texture: " + name);
            return asset;
        }

        static void ImportSurface(string path, TextureImporterType type)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType == type && !importer.sRGBTexture && importer.anisoLevel == 8) return;
            importer.textureType = type;
            importer.sRGBTexture = false;
            importer.anisoLevel = 8;
            importer.SaveAndReimport();
        }

        void PierMaterials()
        {
            var enamel = PierTexture("Industrial enamel");
            ImportSurface(Pier + "Industrial enamel normal.png", TextureImporterType.NormalMap);
            ImportSurface(Pier + "Industrial enamel mask.png", TextureImporterType.Default);
            var normal = PierTexture("Industrial enamel normal");
            var packed = PierTexture("Industrial enamel mask");

            Material Paint(string name, string tint, float smoothness, float metal = 0f)
            {
                var result = Material("Pier04/Paint " + name, tint, smoothness, metal, enamel);
                result.SetFloat("_Variation", .10f);
                result.SetFloat("_MeshOcclusion", .81f);
                result.SetTexture("_BumpMap", normal);
                result.SetTexture("_SurfaceMap", packed);
                result.SetFloat("_AlbedoStrength", .88f);
                result.SetFloat("_BumpScale", .37f);
                result.SetFloat("_UseNormal", 1f);
                result.SetFloat("_UseMask", 1f);
                result.EnableKeyword("_HARBOR_NORMAL");
                result.EnableKeyword("_HARBOR_MASK");
                return result;
            }

            void Image(string slot, string texture)
            {
                var result = Material("Pier04/Print " + slot, "#FFF9E8", .25f,
                    texture: PierTexture(texture));
                result.SetFloat("_AlbedoStrength", 1f);
                result.SetFloat("_Variation", 0f);
                pierSurfaces.Add(slot, result);
            }

            ImportSurface(Pier + "ZZZ_ConcretePanel_Normal.png", TextureImporterType.NormalMap);
            ImportSurface(Pier + "ZZZ_ConcretePanel_Mask.png", TextureImporterType.Default);
            var concAlbedo = PierTexture("ZZZ_ConcretePanel_Albedo");
            var concNormal = PierTexture("ZZZ_ConcretePanel_Normal");
            var concMask = PierTexture("ZZZ_ConcretePanel_Mask");

            Material ConcretePanelMat(string name, string tint, float gloss, float weather)
            {
                var mat = Material(name, tint, gloss, 0f, concAlbedo, 0.55f);
                mat.SetTexture("_BumpMap", concNormal);
                mat.SetTexture("_SurfaceMap", concMask);
                mat.SetFloat("_AlbedoStrength", 0.85f);
                mat.SetFloat("_BumpScale", 0.48f);
                mat.SetFloat("_OcclusionStrength", 0.72f);
                mat.SetFloat("_Weathering", weather);
                mat.SetFloat("_MeshOcclusion", 0.84f);
                mat.SetFloat("_Variation", 0.14f);
                mat.SetFloat("_UseNormal", 1f);
                mat.SetFloat("_UseMask", 1f);
                mat.EnableKeyword("_HARBOR_NORMAL");
                mat.EnableKeyword("_HARBOR_MASK");
                return mat;
            }

            pierSurfaces.Add("Ceramic", ConcretePanelMat("Pier04/Board formed plaster", "#B8B2A4", .32f, .12f));
            var brick = ArchitectureSurface("Pier04/Glazed clay brick", "sandstone_brick_wall_01", "#9C6E5D", .44f);
            brick.SetFloat("_AlbedoStrength", .54f);
            brick.SetFloat("_MeshOcclusion", .84f);
            pierSurfaces.Add("Brick", brick);
            pierSurfaces.Add("Cast", ConcretePanelMat("Pier04/Precast mineral aggregate", "#AEA390", .38f, .18f));
            pierSurfaces.Add("Chalk", Paint("ivory", "#C8C0AF", .32f));
            pierSurfaces.Add("Blue", Paint("petrol blue", "#335066", .42f, .15f));
            pierSurfaces.Add("Jade", Paint("harbor green", "#325F5A", .38f, .08f));
            pierSurfaces.Add("Gold", Paint("signal ochre", "#C78B2E", .40f, .10f));
            pierSurfaces.Add("Red", Paint("vermilion", "#A64630", .38f, .08f));
            pierSurfaces.Add("Zinc", Paint("galvanized steel", "#7E8E98", .58f, .78f));
            pierSurfaces.Add("Deep", Paint("blue-black", "#1E2730", .36f, .32f));
            pierSurfaces.Add("Rubber", Material("Pier04/Tire elastomer", "#202326", .18f));
            var facadeGlass = Material("Pier04/Coated sky glass", "#3E6278", .80f, .14f);
            facadeGlass.shader = Shader.Find("GirlShooter/Pier Vehicle Glazing");
            facadeGlass.SetColor("_SkyTint", Hex("#BAE0F8"));
            facadeGlass.SetFloat("_Coating", 1f);
            EditorUtility.SetDirty(facadeGlass);
            pierSurfaces.Add("Glass", facadeGlass);
            var officeGlass = Material("Pier04/Occupied workshop window", "#43606E", .68f);
            officeGlass.shader = facadeGlass.shader;
            officeGlass.SetColor("_SkyTint", Hex("#BAE0F8"));
            officeGlass.SetFloat("_Coating", 1f);
            officeGlass.EnableKeyword("_PIER_INTERIOR");
            EditorUtility.SetDirty(officeGlass);
            pierSurfaces.Add("Room", officeGlass);
            pierSurfaces.Add("Amber", Material("Pier04/Amber optic", "#E89F3F", .58f));
            pierSurfaces.Add("Lamp", Material("Pier04/Frosted lamp lens", "#E9EFE2", .52f));
            alternateFreightPaint = Paint("freight ochre", "#C26B2B", .38f, .08f);
            Image("Sign", "Pier directory");
            Image("Shop", "Lantern House enamel");
            Image("Lunch", "Lantern lunch plate");
            Image("Freight", "Kestrel freight plate");
            Image("Fleet", "Tern fleet identity");
            Image("Caution", "Loading hazard ribbon");
            Image("Soda", "Day Shift Soda label");
            Image("Poster", "Kestrel ferry print");
            Image("Intake", "Intake enamel");
            Image("Market", "Tide Market authority");
            Image("North", "North transfer authority");
            Image("Customs", "Customs services authority");
            const string glazingPath = Pier + "Tern swept glazing.mat";
            var glazing = AssetDatabase.LoadAssetAtPath<Material>(glazingPath);
            if (glazing == null)
            {
                glazing = new Material(Shader.Find("GirlShooter/Pier Vehicle Glazing"));
                AssetDatabase.CreateAsset(glazing, glazingPath);
            }
            glazing.SetColor("_Color", Hex("#2C4654"));
            glazing.SetColor("_SkyTint", Hex("#B8E0FA"));
            EditorUtility.SetDirty(glazing);
            pierSurfaces.Add("VehicleGlass", glazing);
        }

        Transform PierModel(Transform parent, string name, Vector3 at,
            Quaternion rotation, bool ochreFreight = false)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Pier + name + ".glb");
            if (asset == null) throw new InvalidOperationException("Missing Pier 04 model: " + name);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            instance.name = name;
            instance.transform.SetParent(parent, false);
            instance.transform.SetLocalPositionAndRotation(at, rotation);
            foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>())
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    string slot = slots[i].name;
                    if (!pierSurfaces.TryGetValue(slot, out var surface))
                        throw new InvalidOperationException(name + " has an unknown surface slot: " + slot);
                    slots[i] = ochreFreight && slot == "Blue" ? alternateFreightPaint : surface;
                }
                renderer.sharedMaterials = slots;
            }
            return instance.transform;
        }

        static void HideArtShell(Transform root)
        {
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
                renderer.enabled = false;
        }

        Transform Borough(Transform parent, string model, Vector3 front, Quaternion rotation,
            float frontage, float depth, float height)
        {
            var part = PierModel(parent, model, front, rotation);
            part.localScale = new Vector3(frontage / 14f, height / 11.4f, depth / 9f);
            return part;
        }

        void DaySign(Transform parent, string slot, Vector3 offset, Vector2 size, Quaternion orientation)
        {
            var plate = NewGroup("Daylight enamel · " + slot, parent, offset);
            plate.localRotation = orientation;
            Box(plate, "Folded enamel sign casing", Vector3.zero,
                new Vector3(size.x, size.y, .12f), pierSurfaces["Deep"]);
            Primitive(plate, PrimitiveType.Quad, "Printed enamel", new Vector3(0f, 0f, -.066f),
                new Vector3(size.x * .96f, size.y * .90f, 1f), pierSurfaces[slot])
                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        void SouthWallPrint()
        {
            // The framed print sits on the service gable at the mouth of the loading apron.
            var root = NewGroup("Kestrel public ferry lithograph at south office", blocks, new Vector3(-10.0f, 3.13f, -6.93f));
            Box(root, "Poster bonded to enamel backing", Vector3.zero, new Vector3(2.28f, 1.56f, .11f), pierSurfaces["Blue"]);
            Primitive(root, PrimitiveType.Quad, "Original Kestrel route illustration",
                new Vector3(0f, 0f, -.061f), new Vector3(2.18f, 1.44f, 1f), pierSurfaces["Poster"])
                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        void DayLighting()
        {
            foreach (var practical in Root.GetComponentsInChildren<Light>())
                practical.enabled = practical.name.Contains("Canteen")
                                 || practical.name.Contains("Vending practical")
                                 || practical.name.Contains("Market warm");

            var rig = NewGroup("Pier 04 afternoon lighting", Root, Vector3.zero);
            var sun = NightLight(rig, "Sun · afternoon key", Vector3.zero,
                LightType.Directional, "#FFE5BD", 1.92f, 0f);
            var apron = NewGroup("Apron surroundings reflection", rig, new Vector3(1.5f, 2.1f, -19.5f))
                .gameObject.AddComponent<ReflectionProbe>();
            apron.mode = ReflectionProbeMode.Realtime;
            apron.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            apron.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            apron.resolution = 256;
            apron.size = new Vector3(22f, 10f, 22f);
            apron.blendDistance = 3f;
            apron.boxProjection = true;
            apron.cullingMask = ~((1 << 2) | (1 << 4));
            apron.intensity = .95f;

            var northProbe = NewGroup("North waterfront reflection", rig, new Vector3(0f, 3.2f, 22f))
                .gameObject.AddComponent<ReflectionProbe>();
            northProbe.mode = ReflectionProbeMode.Realtime;
            northProbe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            northProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            northProbe.resolution = 256;
            northProbe.size = new Vector3(34f, 14f, 34f);
            northProbe.blendDistance = 4f;
            northProbe.boxProjection = true;
            northProbe.cullingMask = ~((1 << 2) | (1 << 4));
            northProbe.intensity = .90f;

            const string path = Pier + "Pier 04 afternoon sky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (sky == null)
            {
                sky = new Material(Shader.Find("GirlShooter/Pier Afternoon Sky"));
                AssetDatabase.CreateAsset(sky, path);
            }
            ApplyDaylight(sun, sky);
        }

        public static void ApplyDaylight(Light sun, Material sky)
        {
            sun.color = Hex("#FFE5BD");
            sun.intensity = 1.92f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .93f;
            sun.shadowBias = .025f;
            sun.shadowNormalBias = .11f;
            sun.transform.rotation = Quaternion.Euler(27f, 52f, 0f);
            RenderSettings.sun = sun;

            var cloudPath = Pier + "Maritime cumulus.png";
            var cloudImp = AssetImporter.GetAtPath(cloudPath) as TextureImporter;
            if (cloudImp != null && (cloudImp.sRGBTexture || cloudImp.wrapModeU != TextureWrapMode.Repeat || cloudImp.wrapModeV != TextureWrapMode.Clamp))
            {
                cloudImp.sRGBTexture = false;
                cloudImp.wrapModeU = TextureWrapMode.Repeat;
                cloudImp.wrapModeV = TextureWrapMode.Clamp;
                cloudImp.SaveAndReimport();
            }
            sky.SetTexture("_Weather", AssetDatabase.LoadAssetAtPath<Texture2D>(cloudPath));

            var roadWearPath = Pier + "Apron wheel paths.png";
            ImportSurface(roadWearPath, TextureImporterType.Default);
            var traffic = AssetDatabase.LoadAssetAtPath<Texture2D>(roadWearPath);
            foreach (string name in new[] { "Street · asphalt", "Pier04/South apron asphalt", "Pier04/South apron repair", "Port · asphalt repair" })
            {
                var road = AssetDatabase.LoadAssetAtPath<Material>(Art + name + ".mat");
                road.SetTexture("_RoadWear", traffic);
                road.EnableKeyword("_HARBOR_ROAD");
                EditorUtility.SetDirty(road);
            }
            sky.SetColor("_Zenith", Hex("#164E9E"));
            sky.SetColor("_Horizon", Hex("#9AD0EE"));
            sky.SetColor("_Cloud", Hex("#FFF6E4"));
            sky.SetVector("_Sun", -sun.transform.forward);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#4B7DB2");
            RenderSettings.ambientEquatorColor = Hex("#5D7B96");
            RenderSettings.ambientGroundColor = Hex("#4C4036");
            RenderSettings.ambientIntensity = .68f;
            RenderSettings.reflectionIntensity = .82f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Hex("#A9D2EA");
            RenderSettings.fogStartDistance = 85f;
            RenderSettings.fogEndDistance = 260f;
        }
    }
}
