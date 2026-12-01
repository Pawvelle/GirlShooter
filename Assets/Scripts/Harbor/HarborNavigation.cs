using UnityEngine;
using UnityEngine.AI;

public sealed class HarborNavigation : MonoBehaviour
{
    [SerializeField] NavMeshData mesh;
    NavMeshDataInstance instance;

    public void Configure(NavMeshData data) => mesh = data;

    void OnEnable()
    {
        if (mesh != null) instance = NavMesh.AddNavMeshData(mesh);
    }

    void OnDisable()
    {
        if (instance.valid) instance.Remove();
    }
}
