using UnityEngine;

[ExecuteAlways]
public sealed class HarborSignage : MonoBehaviour
{
    [SerializeField] Shader shader;
    Material ink;
    Font font;

    public void Configure(Shader lettering)
    {
        shader = lettering;
        Apply();
    }

    void OnEnable() => Apply();

    void Apply()
    {
        if (shader == null || !shader.isSupported) return;
        var signs = GetComponentsInChildren<TextMesh>(true);
        if (signs.Length == 0) return;
        font = signs[0].font;
        if (ink == null)
            ink = new Material(shader) { name = "Depth-tested sign lettering", hideFlags = HideFlags.HideAndDontSave };
        foreach (var sign in signs)
            sign.GetComponent<MeshRenderer>().sharedMaterial = ink;
        UpdateAtlas(font);
        Font.textureRebuilt -= UpdateAtlas;
        Font.textureRebuilt += UpdateAtlas;
    }

    void UpdateAtlas(Font changed)
    {
        if (changed == font && font != null && ink != null)
            ink.mainTexture = font.material.mainTexture;
    }

    void OnDisable()
    {
        Font.textureRebuilt -= UpdateAtlas;
    }

    void OnDestroy()
    {
        Font.textureRebuilt -= UpdateAtlas;
        if (ink != null) DestroyImmediate(ink);
    }
}
