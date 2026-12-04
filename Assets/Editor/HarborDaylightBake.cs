using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

static class HarborDaylightBake
{
    const string Path = "Assets/Env/Harbor/Pier skylight.asset";
    const int Width = 66, Height = 15, Depth = 80;
    const float Spacing = 1.4f;
    static readonly Bounds Region = new Bounds(new Vector3(0f, Height * Spacing / 2f - .35f, 0f),
        new Vector3(Width, Height, Depth) * Spacing);

    public static void Bake(Transform district, Light sun)
    {
        var scratch = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var backfaces = Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces = true;
        const int sampleLayer = 31;
        try
        {
            var swatches = new Dictionary<Collider, Color>();
            foreach (var part in district.GetComponentsInChildren<MeshRenderer>())
            {
                if (!part.enabled || !Region.Intersects(part.bounds) || part.bounds.size.sqrMagnitude < 1.8f ||
                    part.shadowCastingMode == ShadowCastingMode.Off || part.GetComponentInParent<HarborExplosive>()) continue;
                var filter = part.GetComponent<MeshFilter>();
                if (!filter || !filter.sharedMesh || !part.sharedMaterial || part.sharedMaterial.renderQueue >= 3000) continue;
                var copy = new GameObject(part.name);
                copy.layer = sampleLayer;
                SceneManager.MoveGameObjectToScene(copy, scratch);
                copy.transform.SetPositionAndRotation(part.transform.position, part.transform.rotation);
                copy.transform.localScale = part.transform.lossyScale;
                var shape = copy.AddComponent<MeshCollider>();
                shape.cookingOptions = MeshColliderCookingOptions.UseFastMidphase;
                shape.sharedMesh = filter.sharedMesh;
                var dye = part.sharedMaterial;
                swatches[shape] = dye.HasProperty("_Color") ? dye.color.linear : Color.gray;
            }
            var space = scratch.GetPhysicsScene();
            Physics.SyncTransforms();
            const int rays = 32;
            var directions = new Vector3[rays];
            for (int i = 0; i < rays; i++)
            {
                // Include low incident angles for reflected light from nearby vertical facades.
                float y = (i + .5f) / rays;
                float ring = Mathf.Sqrt(1f - y * y);
                float angle = i * 2.3999632f;
                directions[i] = new Vector3(Mathf.Cos(angle) * ring, y, Mathf.Sin(angle) * ring);
            }
            var colors = new Color32[Width * Height * Depth];
            Vector3 key = -sun.transform.forward;
            for (int z = 0; z < Depth; z++)
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                Vector3 point = Region.min + new Vector3(x + .5f, y + .5f, z + .5f) * Spacing;
                float sky = 0f;
                Color bounce = Color.black;
                foreach (var direction in directions)
                {
                    if (!space.Raycast(point, direction, out var hit, 18f, 1 << sampleLayer, QueryTriggerInteraction.Ignore))
                    {
                        sky += 1f;
                        continue;
                    }
                    float open = Mathf.SmoothStep(0f, 1f, hit.distance / 18f);
                    sky += open * .55f;
                    float incident = Vector3.Dot(key, hit.normal);
                    if (incident <= 0f || space.Raycast(hit.point + hit.normal * .09f, key, out _, 60f, 1 << sampleLayer, QueryTriggerInteraction.Ignore)) continue;
                    bounce += swatches[hit.collider] * ((1f - open) * incident);
                }
                bounce *= 1f / rays;
                bounce.a = sky / rays;
                colors[x + Width * (y + Height * z)] = bounce;
            }
            var field = AssetDatabase.LoadAssetAtPath<Texture3D>(Path);
            if (!field)
            {
                field = new Texture3D(Width, Height, Depth, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm,
                    UnityEngine.Experimental.Rendering.TextureCreationFlags.None);
                AssetDatabase.CreateAsset(field, Path);
            }
            field.name = "Pier daylight transport";
            field.filterMode = FilterMode.Bilinear;
            field.wrapMode = TextureWrapMode.Clamp;
            field.SetPixels32(colors);
            field.Apply(false);
            EditorUtility.SetDirty(field);
            var volume = district.GetComponent<HarborDaylightVolume>();
            if (!volume) volume = district.gameObject.AddComponent<HarborDaylightVolume>();
            volume.Configure(field, Region);
            Debug.Log($"Pier daylight baked from {swatches.Count} static mesh instances into {colors.Length} probes.");
        }
        finally
        {
            Physics.queriesHitBackfaces = backfaces;
            EditorSceneManager.CloseScene(scratch, true);
        }
    }
}
