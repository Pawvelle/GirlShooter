using UnityEngine;

public sealed class HarborSignage : MonoBehaviour
{
    [SerializeField] Shader shader;
    Material ink;
    Font font;

    public void Configure(Shader lettering) => shader = lettering;

    void Awake()
    {
        if (shader == null || !shader.isSupported) return;
        var signs = GetComponentsInChildren<TextMesh>();
        if (signs.Length == 0) return;
        font = signs[0].font;
        ink = new Material(shader) { name = "Depth-tested sign lettering" };
        foreach (var sign in signs)
            sign.GetComponent<MeshRenderer>().sharedMaterial = ink;
        UpdateAtlas(font);
        Font.textureRebuilt += UpdateAtlas;
    }

    void UpdateAtlas(Font changed)
    {
        if (changed == font && font != null)
            ink.mainTexture = font.material.mainTexture;
    }

    void OnDestroy()
    {
        Font.textureRebuilt -= UpdateAtlas;
        if (ink != null) Destroy(ink);
    }
}
