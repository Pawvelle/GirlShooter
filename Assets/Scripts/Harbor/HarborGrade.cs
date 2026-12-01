using System;
using UnityEngine;

[RequireComponent(typeof(Camera))]
public sealed class HarborGrade : MonoBehaviour
{
    const int MaxBeamLights = 4;
    [SerializeField] Shader shader;
    [SerializeField] Shader shafts;
    [SerializeField] Light[] beamLights = Array.Empty<Light>();
    readonly Vector4[] positions = new Vector4[MaxBeamLights];
    readonly Vector4[] directions = new Vector4[MaxBeamLights];
    readonly Vector4[] colors = new Vector4[MaxBeamLights];

    Material material;
    Material scattering;
    Camera view;

    public void Configure(Shader effect, Shader lightShafts, Light[] lights)
    {
        shader = effect;
        shafts = lightShafts;
        beamLights = lights;
    }

    void OnEnable()
    {
        view = GetComponent<Camera>();
        view.depthTextureMode |= DepthTextureMode.Depth;
        material = MakeMaterial(shader);
        scattering = MakeMaterial(shafts);
    }

    static Material MakeMaterial(Shader effect) =>
        effect != null && effect.isSupported ? new Material(effect) { hideFlags = HideFlags.HideAndDontSave } : null;

    RenderTexture RenderShafts(RenderTexture source)
    {
        if (scattering == null) return null;
        int count = 0;
        foreach (var lamp in beamLights)
        {
            if (lamp == null || !lamp.isActiveAndEnabled) continue;
            var p = lamp.transform.position;
            var d = lamp.transform.forward;
            var c = lamp.color;
            positions[count] = new Vector4(p.x, p.y, p.z, lamp.range);
            directions[count] = new Vector4(d.x, d.y, d.z, Mathf.Cos(lamp.spotAngle * 0.5f * Mathf.Deg2Rad));
            float glow = lamp.intensity * 0.037f;
            colors[count] = new Vector4(c.r * glow, c.g * glow, c.b * glow,
                Mathf.Cos(lamp.innerSpotAngle * 0.5f * Mathf.Deg2Rad));
            if (++count == MaxBeamLights) break;
        }
        if (count == 0) return null;
        var haze = RenderTexture.GetTemporary(Mathf.Max(1, source.width / 3),
            Mathf.Max(1, source.height / 3), 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
        haze.filterMode = FilterMode.Point;
        haze.wrapMode = TextureWrapMode.Clamp;
        Vector3 eye = view.transform.position;
        Vector3 bottomLeft = view.ViewportToWorldPoint(new Vector3(0f, 0f, 1f));
        scattering.SetVector("_HarborRayBase", bottomLeft - eye);
        scattering.SetVector("_HarborRayRight", view.ViewportToWorldPoint(new Vector3(1f, 0f, 1f)) - bottomLeft);
        scattering.SetVector("_HarborRayUp", view.ViewportToWorldPoint(new Vector3(0f, 1f, 1f)) - bottomLeft);
        scattering.SetVector("_HarborViewForward", view.transform.forward);
        scattering.SetInt("_HarborLampCount", count);
        scattering.SetVectorArray("_HarborLamps", positions);
        scattering.SetVectorArray("_HarborLampDirs", directions);
        scattering.SetVectorArray("_HarborLampColors", colors);
        Graphics.Blit(source, haze, scattering);
        return haze;
    }

    void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (material == null)
        {
            Graphics.Blit(source, destination);
            return;
        }

        var bloom = RenderTexture.GetTemporary(Mathf.Max(1, source.width / 4), Mathf.Max(1, source.height / 4), 0,
            source.format);
        RenderTexture haze = null;
        try
        {
            haze = RenderShafts(source);
            material.SetTexture("_HarborHaze", haze == null ? Texture2D.blackTexture : haze);
            material.SetFloat("_HarborHazeEnabled", haze == null ? 0f : 1f);
            bloom.filterMode = FilterMode.Bilinear;
            Graphics.Blit(source, bloom, material, 0);
            material.SetTexture("_HarborGlow", bloom);
            Graphics.Blit(source, destination, material, 1);
        }
        finally
        {
            if (haze != null) RenderTexture.ReleaseTemporary(haze);
            RenderTexture.ReleaseTemporary(bloom);
        }
    }

    void OnDisable()
    {
        if (material != null) Destroy(material);
        if (scattering != null) Destroy(scattering);
    }
}
