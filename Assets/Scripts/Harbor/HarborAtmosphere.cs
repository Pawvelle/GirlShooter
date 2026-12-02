using UnityEngine;

public sealed class HarborAtmosphere : MonoBehaviour
{
    [SerializeField] Transform followTarget;
    [SerializeField] Material particleMaterial;

    ParticleSystem rainSystem;
    ParticleSystem motesSystem;
    Texture2D rainStreakTex;
    Texture2D moteTex;
    Material rainMat;
    Material moteMat;

    public void Configure(Transform target, Material spriteMat)
    {
        followTarget = target;
        particleMaterial = spriteMat;
    }

    void Start()
    {
        rainStreakTex = BuildRainStreakTexture();
        moteTex = BuildSoftMoteTexture();

        var shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended") ?? Shader.Find("Sprites/Default");
        rainMat = new Material(shader)
        {
            mainTexture = rainStreakTex,
            hideFlags = HideFlags.HideAndDontSave
        };
        moteMat = new Material(shader)
        {
            mainTexture = moteTex,
            hideFlags = HideFlags.HideAndDontSave
        };

        CreateRain();
        CreateNightMotes();
    }

    void OnDestroy()
    {
        if (rainStreakTex != null) Destroy(rainStreakTex);
        if (moteTex != null) Destroy(moteTex);
        if (rainMat != null) Destroy(rainMat);
        if (moteMat != null) Destroy(moteMat);
    }

    void LateUpdate()
    {
        if (followTarget == null) return;
        Vector3 p = followTarget.position;
        if (rainSystem != null) rainSystem.transform.position = new Vector3(p.x, p.y + 11.5f, p.z + 2.5f);
        if (motesSystem != null) motesSystem.transform.position = new Vector3(p.x, p.y + 2.2f, p.z + 2f);
    }

    static Texture2D BuildRainStreakTexture()
    {
        const int w = 32, h = 128;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = y / (float)(h - 1);
            // Taper gently at tail & tip
            float vertFade = Mathf.Sin(Mathf.PI * Mathf.Pow(v, 0.72f));
            for (int x = 0; x < w; x++)
            {
                float u = (x / (float)(w - 1)) * 2f - 1f;
                float gauss = Mathf.Exp(-u * u * 6.5f);
                byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(gauss * vertFade) * 255f);
                px[y * w + x] = new Color32(255, 255, 255, a);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return tex;
    }

    static Texture2D BuildSoftMoteTexture()
    {
        const int s = 32;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        var px = new Color32[s * s];
        for (int y = 0; y < s; y++)
        {
            float dy = (y / (float)(s - 1)) * 2f - 1f;
            for (int x = 0; x < s; x++)
            {
                float dx = (x / (float)(s - 1)) * 2f - 1f;
                float r2 = dx * dx + dy * dy;
                float falloff = Mathf.Exp(-r2 * 4.2f) * Mathf.Clamp01(1f - r2);
                byte a = (byte)Mathf.RoundToInt(falloff * 255f);
                px[y * s + x] = new Color32(255, 255, 255, a);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return tex;
    }

    void CreateRain()
    {
        var go = new GameObject("Harbor Rain Streaks");
        go.transform.SetParent(transform, false);
        rainSystem = go.AddComponent<ParticleSystem>();
        var main = rainSystem.main;
        main.loop = true;
        main.playOnAwake = true;
        main.maxParticles = 700;
        main.startLifetime = 0.65f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(21f, 27f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.0065f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.76f, 0.83f, 0.92f, 0.07f),
            new Color(0.86f, 0.91f, 0.97f, 0.13f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = rainSystem.emission;
        emission.rateOverTime = 420f;

        var shape = rainSystem.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(26f, 1.5f, 28f);
        go.transform.rotation = Quaternion.Euler(84f, 12f, 0f);

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = rainMat;
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = 0.028f;
        renderer.lengthScale = 12f;
        rainSystem.Play();
    }

    void CreateNightMotes()
    {
        var go = new GameObject("Harbor Mist Motes");
        go.transform.SetParent(transform, false);
        motesSystem = go.AddComponent<ParticleSystem>();
        var main = motesSystem.main;
        main.loop = true;
        main.playOnAwake = true;
        main.maxParticles = 90;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4.0f, 7.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.14f, 0.40f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.022f, 0.055f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.78f, 0.84f, 0.94f, 0.12f),
            new Color(0.95f, 0.84f, 0.68f, 0.10f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = motesSystem.emission;
        emission.rateOverTime = 14f;

        var shape = motesSystem.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(22f, 4.5f, 24f);

        var noise = motesSystem.noise;
        noise.enabled = true;
        noise.strength = 0.35f;
        noise.frequency = 0.40f;

        var col = motesSystem.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = moteMat;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        motesSystem.Play();
    }
}
