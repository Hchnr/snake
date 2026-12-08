// Copied only into the disposable WebGL diagnostic project.
using System.Collections;
using SnakeClub;
using UnityEngine;

public sealed class ReferenceMeshLifecycleProbe : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartProbe() => new GameObject("reference mesh lifecycle probe").AddComponent<ReferenceMeshLifecycleProbe>();

    private IEnumerator Start()
    {
        Debug.Log("SNAKE_TOUCH_REFERENCE_MESH_STAGE start");
        var a = new GameObject("probe a");
        var b = new GameObject("probe b");
        var first = a.AddComponent<ReferenceWenda3D>(); first.Initialize();
        var second = b.AddComponent<ReferenceWenda3D>(); second.Initialize();
        Mesh shared = a.transform.Find("body").GetComponent<MeshFilter>().sharedMesh;
        if (shared != b.transform.Find("body").GetComponent<MeshFilter>().sharedMesh)
            throw new System.InvalidOperationException("Reference meshes were not shared");
        Debug.Log("SNAKE_TOUCH_REFERENCE_MESH_STAGE shared");
        Destroy(a);
        yield return null;
        yield return null;
        if (shared == null || b.transform.Find("body").GetComponent<MeshFilter>().sharedMesh != shared)
            throw new System.InvalidOperationException("Destroying one reference invalidated another");
        Debug.Log("SNAKE_TOUCH_REFERENCE_MESH_STAGE survivor");
        Destroy(b);
        yield return null;
        yield return null;
        if (shared != null) throw new System.InvalidOperationException("Final shared mesh was not destroyed");
        Debug.Log("SNAKE_TOUCH_REFERENCE_MESH_STAGE released");
        var c = new GameObject("probe c");
        var third = c.AddComponent<ReferenceWenda3D>(); third.Initialize();
        if (c.transform.Find("body").GetComponent<MeshFilter>().sharedMesh == null)
            throw new System.InvalidOperationException("Reference meshes were not recreated");
        Destroy(c);
        yield return null;
        Debug.Log("SNAKE_TOUCH_REFERENCE_MESH_LIFECYCLE_OK");
        Destroy(gameObject);
    }
}
