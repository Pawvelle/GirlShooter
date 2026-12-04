using UnityEngine;

// Linear RGB is sunlit diffuse return. Alpha is the visible fraction of the upper hemisphere.
[ExecuteAlways]
public sealed class HarborDaylightVolume : MonoBehaviour
{
    [SerializeField] Texture3D field;
    [SerializeField] Vector3 minimum, size;

    public void Configure(Texture3D data, Bounds bounds)
    {
        field = data;
        minimum = bounds.min;
        size = bounds.size;
        Apply();
    }

    void OnEnable() => Apply();

    void Apply()
    {
        if (!field) return;
        Shader.SetGlobalTexture("_HarborIrradiance", field);
        Shader.SetGlobalVector("_HarborFieldMin", minimum);
        Shader.SetGlobalVector("_HarborFieldScale", new Vector4(1f / size.x, 1f / size.y, 1f / size.z, 1f));
    }

    void OnDisable() => Shader.SetGlobalVector("_HarborFieldScale", Vector4.zero);
}
