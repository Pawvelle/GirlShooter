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

        int width = Mathf.Max(1, source.width / 4);
        int height = Mathf.Max(1, source.height / 4);
        var bright = RenderTexture.GetTemporary(width, height, 0, source.format);
        var glow = RenderTexture.GetTemporary(width, height, 0, source.format);
        RenderTexture contact = null;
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
            bool useContact = daylight && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGHalf);
            material.SetFloat("_UseHarborContact", useContact ? 1f : 0f);
            if (useContact)
            {
                contact = RenderTexture.GetTemporary(Mathf.Max(1, source.width / 2),
                    Mathf.Max(1, source.height / 2), 0, RenderTextureFormat.RGHalf, RenderTextureReadWrite.Linear);
                contact.filterMode = FilterMode.Point;
                contact.wrapMode = TextureWrapMode.Clamp;
                var projection = view.projectionMatrix;
                material.SetVector("_ProjectionScale", new Vector4(1f / projection.m00, 1f / projection.m11));
                Graphics.Blit(source, contact, material, 3);
                material.SetTexture("_HarborContact", contact);
            }
            Graphics.Blit(source, destination, material, 2);
        }
        finally
        {
            RenderTexture.ReleaseTemporary(bright);
            RenderTexture.ReleaseTemporary(glow);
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
