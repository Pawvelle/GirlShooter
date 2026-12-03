using UnityEngine;

[RequireComponent(typeof(Camera))]
public sealed class HarborGrade : MonoBehaviour
{
    [SerializeField] Shader shader;
    [SerializeField] bool daylight;

    Material material;
    float dashPulse;
    float deathWeight;

    public void Configure(Shader effect, bool daylight = false)
    {
        shader = effect;
        this.daylight = daylight;
    }
    public void PulseDash(float strength = 1f) => dashPulse = Mathf.Max(dashPulse, Mathf.Clamp01(strength));
    public void SetDeathEffect(float weight) => deathWeight = Mathf.Clamp01(weight);

    void Update() => dashPulse = Mathf.MoveTowards(dashPulse, 0f, Time.deltaTime * 3.8f);

    void OnEnable()
    {
        GetComponent<Camera>().depthTextureMode |= DepthTextureMode.Depth;
        if (material == null && shader != null && shader.isSupported)
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
    }

    void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (material == null)
        {
            Graphics.Blit(source, destination);
            return;
        }

        int width = Mathf.Max(1, source.width / 4);
        int height = Mathf.Max(1, source.height / 4);
        var bright = RenderTexture.GetTemporary(width, height, 0, source.format);
        var glow = RenderTexture.GetTemporary(width, height, 0, source.format);
        try
        {
            bright.filterMode = FilterMode.Bilinear;
            glow.filterMode = FilterMode.Bilinear;
            bright.wrapMode = TextureWrapMode.Clamp;
            glow.wrapMode = TextureWrapMode.Clamp;
            Graphics.Blit(source, bright, material, 0);
            Graphics.Blit(bright, glow, material, 1);
            material.SetTexture("_HarborGlow", glow);
            material.SetFloat("_DashPulse", dashPulse);
            material.SetFloat("_DeathWeight", deathWeight);
            material.SetFloat("_Daylight", daylight ? 1f : 0f);
            Graphics.Blit(source, destination, material, 2);
        }
        finally
        {
            RenderTexture.ReleaseTemporary(bright);
            RenderTexture.ReleaseTemporary(glow);
        }
    }

    void OnDisable()
    {
        if (material == null) return;
        if (Application.isPlaying) Destroy(material);
        else DestroyImmediate(material);
        material = null;
    }
}
