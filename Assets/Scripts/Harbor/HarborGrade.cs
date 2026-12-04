using UnityEngine;

[RequireComponent(typeof(Camera))]
public sealed class HarborGrade : MonoBehaviour
{
    [SerializeField] Shader shader;
    [SerializeField] bool daylight;

    Material material;
    Camera view;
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
        view = GetComponent<Camera>();
        view.depthTextureMode |= DepthTextureMode.Depth;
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

        int w2 = Mathf.Max(1, source.width / 2);
        int h2 = Mathf.Max(1, source.height / 2);
        int w4 = Mathf.Max(1, source.width / 4);
        int h4 = Mathf.Max(1, source.height / 4);
        int w8 = Mathf.Max(1, source.width / 8);
        int h8 = Mathf.Max(1, source.height / 8);

        var bright = RenderTexture.GetTemporary(w4, h4, 0, source.format);
        var blur1 = RenderTexture.GetTemporary(w4, h4, 0, source.format);
        var blur2 = RenderTexture.GetTemporary(w8, h8, 0, source.format);
        var glow = RenderTexture.GetTemporary(w4, h4, 0, source.format);
        RenderTexture contactRaw = null;
        RenderTexture contact = null;

        try
        {
            bright.filterMode = FilterMode.Bilinear;
            blur1.filterMode = FilterMode.Bilinear;
            blur2.filterMode = FilterMode.Bilinear;
            glow.filterMode = FilterMode.Bilinear;
            bright.wrapMode = TextureWrapMode.Clamp;
            blur1.wrapMode = TextureWrapMode.Clamp;
            blur2.wrapMode = TextureWrapMode.Clamp;
            glow.wrapMode = TextureWrapMode.Clamp;

            material.SetFloat("_DashPulse", dashPulse);
            material.SetFloat("_DeathWeight", deathWeight);
            material.SetFloat("_Daylight", daylight ? 1f : 0f);

            // Feed view basis and sun vector for aerial perspective & sun in-scattering
            var projection = view.projectionMatrix;
            material.SetVector("_ProjectionScale", new Vector4(1f / projection.m00, 1f / projection.m11));
            Vector3 sunDir = RenderSettings.sun != null
                ? -RenderSettings.sun.transform.forward
                : new Vector3(0.45f, 0.67f, -0.58f).normalized;
            material.SetVector("_SunDir", sunDir);
            material.SetVector("_CamForward", view.transform.forward);
            material.SetVector("_CamRight", view.transform.right);
            material.SetVector("_CamUp", view.transform.up);
            material.SetVector("_CamPos", view.transform.position);
            material.SetFloat("_FarClip", view.farClipPlane);

            // 2-stage dual-scale sunlit bloom pyramid
            Graphics.Blit(source, bright, material, 0);
            material.SetFloat("_BlurSpread", 1.25f);
            Graphics.Blit(bright, blur1, material, 1);
            material.SetFloat("_BlurSpread", 1.85f);
            Graphics.Blit(blur1, blur2, material, 1);
            material.SetTexture("_BloomDetail", blur1);
            Graphics.Blit(blur2, glow, material, 5);
            material.SetTexture("_HarborGlow", glow);

            // Half-resolution metric-radius SSAO + depth-aware 3x3 bilateral denoiser
            bool useContact = daylight && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGHalf);
            material.SetFloat("_UseHarborContact", useContact ? 1f : 0f);
            if (useContact)
            {
                contactRaw = RenderTexture.GetTemporary(w2, h2, 0, RenderTextureFormat.RGHalf, RenderTextureReadWrite.Linear);
                contact = RenderTexture.GetTemporary(w2, h2, 0, RenderTextureFormat.RGHalf, RenderTextureReadWrite.Linear);
                contactRaw.filterMode = FilterMode.Point;
                contact.filterMode = FilterMode.Point;
                contactRaw.wrapMode = TextureWrapMode.Clamp;
                contact.wrapMode = TextureWrapMode.Clamp;

                Graphics.Blit(source, contactRaw, material, 3);
                Graphics.Blit(contactRaw, contact, material, 4);
                material.SetTexture("_HarborContact", contact);
            }

            Graphics.Blit(source, destination, material, 2);
        }
        finally
        {
            RenderTexture.ReleaseTemporary(bright);
            RenderTexture.ReleaseTemporary(blur1);
            RenderTexture.ReleaseTemporary(blur2);
            RenderTexture.ReleaseTemporary(glow);
            if (contactRaw != null) RenderTexture.ReleaseTemporary(contactRaw);
            if (contact != null) RenderTexture.ReleaseTemporary(contact);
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
