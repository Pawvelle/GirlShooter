using System;
using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(Camera))]
public sealed class HarborGrade : MonoBehaviour
{
    const int MaxBeamLights = 6;
    const int ShadowResolution = 256;
    [SerializeField] Shader shader;
    [SerializeField] Shader shafts;
    [SerializeField] Shader lampDepth;
    [SerializeField] Light[] beamLights = Array.Empty<Light>();
    readonly Vector4[] positions = new Vector4[MaxBeamLights];
    readonly Vector4[] directions = new Vector4[MaxBeamLights];
    readonly Vector4[] colors = new Vector4[MaxBeamLights];
    readonly Matrix4x4[] lampMatrices = new Matrix4x4[MaxBeamLights];
    readonly Matrix4x4[] activeMatrices = new Matrix4x4[MaxBeamLights];
    readonly float[] shadowSlices = new float[MaxBeamLights];
    Texture2DArray shadows;

    Material material;
    Material scattering;
    Camera view;

    public void Configure(Shader effect, Shader lightShafts, Shader depth, Light[] lights)
    {
        shader = effect;
        shafts = lightShafts;
        lampDepth = depth;
        beamLights = lights;
    }

    void OnEnable()
    {
        view = GetComponent<Camera>();
        view.depthTextureMode |= DepthTextureMode.Depth;
        material = MakeMaterial(shader);
        scattering = MakeMaterial(shafts);
    }

    void Start()
    {
        if (lampDepth == null || !lampDepth.isSupported || beamLights.Length == 0
            || !SystemInfo.supports2DArrayTextures
            || (SystemInfo.copyTextureSupport & CopyTextureSupport.DifferentTypes) == 0
            || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RFloat)
            || !SystemInfo.SupportsTextureFormat(TextureFormat.RFloat))
            return;

        var owner = new GameObject("Static lamp occlusion capture") { hideFlags = HideFlags.HideAndDontSave };
        var bake = owner.AddComponent<Camera>();
        bake.enabled = false;
        bake.clearFlags = CameraClearFlags.SolidColor;
        bake.backgroundColor = Color.white;
        bake.cullingMask = 1;
        bake.allowHDR = false;
        bake.allowMSAA = false;
        bake.aspect = 1f;
        bake.nearClipPlane = .095f;
        int count = Mathf.Min(beamLights.Length, MaxBeamLights);
        var scratch = RenderTexture.GetTemporary(ShadowResolution, ShadowResolution, 24,
            RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear);
        shadows = new Texture2DArray(ShadowResolution, ShadowResolution, count, TextureFormat.RFloat, false, true)
        {
            name = "Static occlusion for harbor lamps",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Point
        };
        try
        {
            bake.targetTexture = scratch;
            for (int i = 0; i < count; i++)
            {
                var lamp = beamLights[i];
                if (lamp == null) continue;
                bake.fieldOfView = lamp.spotAngle;
                bake.farClipPlane = lamp.range;
                bake.transform.SetPositionAndRotation(lamp.transform.position, lamp.transform.rotation);
                bake.RenderWithShader(lampDepth, string.Empty);
                Graphics.CopyTexture(scratch, 0, 0, shadows, i, 0);
                lampMatrices[i] = GL.GetGPUProjectionMatrix(bake.projectionMatrix, true) * bake.worldToCameraMatrix;
            }
        }
        finally
        {
            bake.targetTexture = null;
            RenderTexture.ReleaseTemporary(scratch);
            Destroy(owner);
        }
    }

    static Material MakeMaterial(Shader effect) =>
        effect != null && effect.isSupported ? new Material(effect) { hideFlags = HideFlags.HideAndDontSave } : null;

    RenderTexture RenderShafts(RenderTexture source)
    {
        if (scattering == null) return null;
        int count = 0;
        for (int i = 0; i < Mathf.Min(beamLights.Length, MaxBeamLights); i++)
        {
            var lamp = beamLights[i];
            if (lamp == null || !lamp.isActiveAndEnabled) continue;
            activeMatrices[count] = lampMatrices[i];
            shadowSlices[count] = i;
            var p = lamp.transform.position;
            var d = lamp.transform.forward;
            var c = lamp.color;
            positions[count] = new Vector4(p.x, p.y, p.z, lamp.range);
            directions[count] = new Vector4(d.x, d.y, d.z, Mathf.Cos(lamp.spotAngle * 0.5f * Mathf.Deg2Rad));
            float glow = lamp.intensity * .039f;
            colors[count] = new Vector4(c.r * glow, c.g * glow, c.b * glow,
                Mathf.Cos(lamp.innerSpotAngle * 0.5f * Mathf.Deg2Rad));
            count++;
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
        scattering.SetFloat("_HarborShadowEnabled", shadows == null ? 0f : 1f);
        if (shadows != null)
        {
            scattering.SetTexture("_HarborShadowMap", shadows);
            scattering.SetMatrixArray("_HarborShadowMatrix", activeMatrices);
            scattering.SetFloatArray("_HarborShadowSlice", shadowSlices);
        }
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

    void OnDestroy()
    {
        if (shadows != null) Destroy(shadows);
    }

    void OnDisable()
    {
        if (material != null) Destroy(material);
        if (scattering != null) Destroy(scattering);
    }
}
