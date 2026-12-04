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

            var ceramic = ArchitectureSurface("Pier04/Board formed plaster", "old_sandstone_02", "#CFCBC0", .37f);
            ceramic.SetFloat("_AlbedoStrength", .57f);
            ceramic.SetFloat("_Weathering", .10f);
            ceramic.SetFloat("_MeshOcclusion", .83f);
            pierSurfaces.Add("Ceramic", ceramic);
            var brick = ArchitectureSurface("Pier04/Glazed clay brick", "sandstone_brick_wall_01", "#B88672", .41f);
            brick.SetFloat("_AlbedoStrength", .46f);
            brick.SetFloat("_MeshOcclusion", .82f);
            pierSurfaces.Add("Brick", brick);
            var cast = ArchitectureSurface("Pier04/Precast mineral aggregate", "old_sandstone_02", "#C1B49A", .46f);
            cast.SetFloat("_AlbedoStrength", .69f);
            cast.SetFloat("_Weathering", .18f);
            cast.SetFloat("_MeshOcclusion", .84f);
            pierSurfaces.Add("Cast", cast);
            pierSurfaces.Add("Chalk", Paint("ivory", "#D7CDB8", .34f));
            pierSurfaces.Add("Blue", Paint("petrol blue", "#436F88", .31f));
            pierSurfaces.Add("Jade", Paint("harbor green", "#42756B", .29f));
            pierSurfaces.Add("Gold", Paint("signal ochre", "#CF9F45", .32f));
            pierSurfaces.Add("Red", Paint("vermilion", "#B8543B", .33f));
            pierSurfaces.Add("Zinc", Paint("galvanized steel", "#89999F", .38f, .36f));
            pierSurfaces.Add("Deep", Paint("blue-black", "#2C4251", .25f));
            pierSurfaces.Add("Rubber", Material("Pier04/Tire elastomer", "#383E41", .12f));
            var facadeGlass = Material("Pier04/Coated sky glass", "#517286", .72f, .10f);
            facadeGlass.shader = Shader.Find("GirlShooter/Pier Vehicle Glazing");
            facadeGlass.SetColor("_SkyTint", Hex("#9FC9EC"));
            facadeGlass.SetFloat("_Coating", 1f);
            EditorUtility.SetDirty(facadeGlass);
            pierSurfaces.Add("Glass", facadeGlass);
            var officeGlass = Material("Pier04/Occupied workshop window", "#516D78", .58f);
            officeGlass.shader = facadeGlass.shader;
            officeGlass.SetColor("_SkyTint", Hex("#A4CCDD"));
            officeGlass.SetFloat("_Coating", 1f);
            officeGlass.EnableKeyword("_PIER_INTERIOR");
            EditorUtility.SetDirty(officeGlass);
            pierSurfaces.Add("Room", officeGlass);
            pierSurfaces.Add("Amber", Material("Pier04/Amber optic", "#E39A3F", .53f));
            pierSurfaces.Add("Lamp", Material("Pier04/Frosted lamp lens", "#E1E7D9", .46f));
            alternateFreightPaint = Paint("freight ochre", "#CB8734", .30f);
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
            glazing.SetColor("_Color", Hex("#587481"));
            glazing.SetColor("_SkyTint", Hex("#9AC4DF"));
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
                practical.enabled = false;

            var rig = NewGroup("Pier 04 afternoon lighting", Root, Vector3.zero);
            var sun = NightLight(rig, "Sun · afternoon key", Vector3.zero,
                LightType.Directional, "#FFF0D8", 1.76f, 0f);
            var apron = NewGroup("Apron surroundings reflection", rig, new Vector3(2.65f, 1.48f, -20.4f))
                .gameObject.AddComponent<ReflectionProbe>();
            apron.mode = ReflectionProbeMode.Realtime;
            apron.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            apron.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            apron.resolution = 128;
            apron.size = new Vector3(16f, 8f, 15f);
            apron.blendDistance = 2.3f;
            apron.boxProjection = true;
            apron.cullingMask = ~((1 << 2) | (1 << 4));
            apron.intensity = .68f;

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
            sun.color = Hex("#FFF0D8");
            sun.intensity = 1.76f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .94f;
            sun.shadowBias = .035f;
            sun.shadowNormalBias = .14f;
            sun.transform.rotation = Quaternion.Euler(47f, 39f, 0f);
            RenderSettings.sun = sun;

            sky.SetTexture("_Weather", AssetDatabase.LoadAssetAtPath<Texture2D>(Pier + "Maritime cumulus.png"));
            var traffic = AssetDatabase.LoadAssetAtPath<Texture2D>(Pier + "Apron wheel paths.png");
            foreach (string name in new[] { "Street · asphalt", "Pier04/South apron asphalt", "Pier04/South apron repair", "Port · asphalt repair" })
            {
                var road = AssetDatabase.LoadAssetAtPath<Material>(Art + name + ".mat");
                road.SetTexture("_RoadWear", traffic);
                road.EnableKeyword("_HARBOR_ROAD");
                EditorUtility.SetDirty(road);
            }
            sky.SetColor("_Zenith", Hex("#357DBD"));
            sky.SetColor("_Horizon", Hex("#B6D9E8"));
            sky.SetColor("_Cloud", Hex("#F3F1DF"));
            sky.SetVector("_Sun", -sun.transform.forward);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#B2CFEB");
            RenderSettings.ambientEquatorColor = Hex("#99AFC2");
            RenderSettings.ambientGroundColor = Hex("#AD9A80");
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.reflectionIntensity = .56f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Hex("#A0BFCD");
            RenderSettings.fogStartDistance = 29f;
            RenderSettings.fogEndDistance = 174f;
        }
    }
}
