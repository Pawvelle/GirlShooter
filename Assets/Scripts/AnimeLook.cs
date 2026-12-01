using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(Camera))]
public class AnimeLook : MonoBehaviour
{
    [Range(0.9f, 1.5f)] public float contrast = 1.14f;
    [Range(0.9f, 1.6f)] public float saturation = 1.1f;
    [Range(0.8f, 1.3f)] public float brightness = 0.94f;
    public Color lift = new Color(0.015f, 0.02f, 0.035f, 0f);
    public Color gain = new Color(1.03f, 1.02f, 1.05f, 1f);
    [Range(0f, 0.55f)] public float bloom = 0.2f;
    [Range(0f, 1.2f)] public float vignette = 0.32f;

    Material mat;
    static readonly int ContrastId = Shader.PropertyToID("_Contrast");
    static readonly int SaturationId = Shader.PropertyToID("_Saturation");
    static readonly int BrightnessId = Shader.PropertyToID("_Brightness");
    static readonly int LiftId = Shader.PropertyToID("_Lift");
    static readonly int GainId = Shader.PropertyToID("_Gain");
    static readonly int BloomId = Shader.PropertyToID("_Bloom");
    static readonly int VignetteId = Shader.PropertyToID("_Vignette");

    void OnEnable()
    {
        EnsureMat();
    }

    void EnsureMat()
    {
        if (mat != null) return;
        var shader = Shader.Find("Hidden/GirlShooter/AnimeLook");
        if (shader != null) mat = new Material(shader);
    }

    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        EnsureMat();
        if (mat == null)
        {
            Graphics.Blit(src, dst);
            return;
        }
        mat.SetFloat(ContrastId, contrast);
        mat.SetFloat(SaturationId, saturation);
        mat.SetFloat(BrightnessId, brightness);
        mat.SetColor(LiftId, lift);
        mat.SetColor(GainId, gain);
        mat.SetFloat(BloomId, bloom);
        mat.SetFloat(VignetteId, vignette);
        Graphics.Blit(src, dst, mat);
    }

    void OnDisable()
    {
        if (mat != null)
        {
            if (Application.isPlaying) Destroy(mat);
            else DestroyImmediate(mat);
            mat = null;
        }
    }
}
