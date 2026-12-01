using UnityEngine;

[RequireComponent(typeof(Camera))]
public sealed class HarborRoadReflection : MonoBehaviour
{
    const float WaterHeight = 0.019f;
    const int WaterLayer = 4;
    static readonly int ReflectionTexture = Shader.PropertyToID("_HarborRoadMirror");
    static readonly int ReflectionReady = Shader.PropertyToID("_HarborRoadMirrorReady");

    Camera view;
    Camera mirror;
    RenderTexture image;

    void OnEnable() => view = GetComponent<Camera>();

    void OnPreCull()
    {
        if (view.cameraType != CameraType.Game || view.transform.position.y <= WaterHeight)
        {
            Shader.SetGlobalFloat(ReflectionReady, 0f);
            return;
        }

        if (mirror == null)
        {
            var owner = new GameObject("Wet road reflection") { hideFlags = HideFlags.HideAndDontSave };
            mirror = owner.AddComponent<Camera>();
        }

        int width = Mathf.Max(1, Mathf.Min(960, view.pixelWidth / 2));
        int height = Mathf.Max(1, Mathf.RoundToInt(width / Mathf.Max(0.01f, view.aspect)));
        if (image == null || image.width != width || image.height != height)
        {
            ReleaseImage();
            image = new RenderTexture(width, height, 16, RenderTextureFormat.DefaultHDR)
            {
                name = "Harbor wet road reflection",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
        }

        mirror.CopyFrom(view);
        mirror.enabled = false;
        mirror.targetTexture = image;
        mirror.allowMSAA = false;
        mirror.depthTextureMode = DepthTextureMode.None;
        // In the main view layer 2 contains the fighters and layer 4 contains the water meshes.
        mirror.cullingMask = view.cullingMask & ~((1 << 2) | (1 << WaterLayer));

        Vector3 eye = view.transform.position;
        mirror.transform.SetPositionAndRotation(
            new Vector3(eye.x, 2f * WaterHeight - eye.y, eye.z),
            Quaternion.LookRotation(Vector3.Reflect(view.transform.forward, Vector3.up),
                Vector3.Reflect(view.transform.up, Vector3.up)));
        var reflection = Matrix4x4.TRS(Vector3.up * (2f * WaterHeight), Quaternion.identity, new Vector3(1f, -1f, 1f));
        var reflectedView = view.worldToCameraMatrix * reflection;
        mirror.worldToCameraMatrix = reflectedView;
        Vector3 planePoint = reflectedView.MultiplyPoint(Vector3.up * (WaterHeight + 0.025f));
        Vector3 planeNormal = reflectedView.MultiplyVector(Vector3.up).normalized;
        mirror.projectionMatrix = view.CalculateObliqueMatrix(new Vector4(planeNormal.x, planeNormal.y, planeNormal.z,
            -Vector3.Dot(planePoint, planeNormal)));

        bool previous = GL.invertCulling;
        try
        {
            GL.invertCulling = !previous;
            mirror.Render();
        }
        finally
        {
            GL.invertCulling = previous;
        }
        Shader.SetGlobalTexture(ReflectionTexture, image);
        Shader.SetGlobalFloat(ReflectionReady, 1f);
    }

    void ReleaseImage()
    {
        if (image == null) return;
        if (mirror != null) mirror.targetTexture = null;
        image.Release();
        Destroy(image);
        image = null;
    }

    void OnDisable()
    {
        Shader.SetGlobalFloat(ReflectionReady, 0f);
        ReleaseImage();
        if (mirror != null) Destroy(mirror.gameObject);
    }
}
