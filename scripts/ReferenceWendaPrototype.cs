using UnityEngine;
using System.Collections.Generic;

namespace SnakeClub
{
  // Diagnostic-only bespoke 3D silhouette. Not included in normal builds.
  public sealed class SnakeWendaPrototype : MonoBehaviour
  {
    static readonly Dictionary<string, SnakeWendaPrototype> instances = new Dictionary<string, SnakeWendaPrototype>();
    readonly List<Object> owned = new List<Object>();
    Material white, face;
    static Material Mat(Color c) { var m = new Material(Shader.Find("Standard")); m.color = c; m.SetFloat("_Glossiness", .22f); return m; }
    static Transform Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 p, Vector3 scale)
    {
      var obj = new GameObject(name); obj.transform.SetParent(parent, false); obj.transform.localPosition = p; obj.transform.localScale = scale;
      obj.AddComponent<MeshFilter>().sharedMesh = mesh; obj.AddComponent<MeshRenderer>().sharedMaterial = mat; return obj.transform;
    }
    Mesh Own(Mesh m) { owned.Add(m); return m; }
    static Mesh Prism(Vector2 a, Vector2 b, Vector2 c, float depth)
    {
      var m = new Mesh(); m.vertices = new[] { new Vector3(a.x, a.y, -depth), new Vector3(b.x, b.y, -depth), new Vector3(c.x, c.y, -depth), new Vector3(a.x, a.y, depth), new Vector3(b.x, b.y, depth), new Vector3(c.x, c.y, depth) };
      m.triangles = new[] { 0, 2, 1, 3, 4, 5, 0, 1, 4, 0, 4, 3, 1, 2, 5, 1, 5, 4, 2, 0, 3, 2, 3, 5 }; m.RecalculateNormals(); return m;
    }
    static Mesh Frustum()
    {
      const int n = 32; var v = new Vector3[n * 2 + 2]; var t = new int[n * 12];
      for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n; v[i] = new Vector3(Mathf.Cos(a) * .55f, 0, Mathf.Sin(a) * .42f); v[i + n] = new Vector3(Mathf.Cos(a) * .30f, 1.25f, Mathf.Sin(a) * .26f); }
      v[n * 2] = Vector3.zero; v[n * 2 + 1] = new Vector3(0, 1.25f, 0);
      for (int i = 0; i < n; i++) { int j = (i + 1) % n, k = i * 12; t[k] = i; t[k + 1] = i + n; t[k + 2] = j; t[k + 3] = j; t[k + 4] = i + n; t[k + 5] = j + n; t[k + 6] = n * 2; t[k + 7] = j; t[k + 8] = i; t[k + 9] = n * 2 + 1; t[k + 10] = i + n; t[k + 11] = j + n; }
      var m = new Mesh(); m.vertices = v; m.triangles = t; m.RecalculateNormals(); return m;
    }
    static Mesh FaceSurface()
    {
      const int n = 24; var vertices = new List<Vector3>(); var uv = new List<Vector2>(); var triangles = new List<int>();
      for (int y = 0; y <= n; y++) for (int x = 0; x <= n; x++)
      {
        float px = 2f * x / n - 1f, py = 2f * y / n - 1f; float r = Mathf.Min(.999f, px * px + py * py);
        float depth = Mathf.Sqrt(1f - r) + .025f;
        float tilt = 55f * Mathf.Deg2Rad, sn = Mathf.Sin(tilt), cs = Mathf.Cos(tilt);
        vertices.Add(new Vector3(px * .875f, 1.85f + .83f * (py * cs + depth * sn), .60f * (py * sn - depth * cs)));
        uv.Add(new Vector2(.5f + px * .315f, .592f + py * .192f));
      }
      for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
      {
        float px = 2f * (x + .5f) / n - 1f, py = 2f * (y + .5f) / n - 1f;
        if (px * px + py * py > .94f) continue;
        int a = y * (n + 1) + x, b = a + 1, c = a + n + 1, d = c + 1;
        triangles.Add(a); triangles.Add(c); triangles.Add(b); triangles.Add(b); triangles.Add(c); triangles.Add(d);
      }
      var mesh = new Mesh(); mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); return mesh;
    }
    void Build()
    {
      white = Mat(new Color(.95f, .97f, 1f)); owned.Add(white);
      face = new Material(Shader.Find("Sprites/Default")); face.mainTexture = SkinVisual.Texture(SnakeClub.Core.SkinCatalog.FirstReferenceIndex); owned.Add(face);
      var sphereObj = GameObject.CreatePrimitive(PrimitiveType.Sphere); var sphere = sphereObj.GetComponent<MeshFilter>().sharedMesh; Destroy(sphereObj);
      var frustum = Own(Frustum());
      Part(transform, "body", frustum, white, Vector3.zero, Vector3.one);
      Part(transform, "head", sphere, white, new Vector3(0, 1.85f, 0), new Vector3(1.75f, 1.66f, 1.20f));
      var leftEar = Own(Prism(new Vector2(-.80f, 2.05f), new Vector2(-.88f, 3.55f), new Vector2(-.18f, 2.50f), .13f));
      var rightEar = Own(Prism(new Vector2(.80f, 2.05f), new Vector2(.18f, 2.50f), new Vector2(.88f, 3.55f), .13f));
      Part(transform, "left ear", leftEar, white, Vector3.zero, Vector3.one); Part(transform, "right ear", rightEar, white, Vector3.zero, Vector3.one);
      var leftSpike = Own(Prism(new Vector2(-.55f, 1.60f), new Vector2(-1.25f, 1.85f), new Vector2(-.63f, 2.00f), .10f));
      var rightSpike = Own(Prism(new Vector2(.55f, 1.60f), new Vector2(.63f, 2.00f), new Vector2(1.25f, 1.85f), .10f));
      Part(transform, "left cheek", leftSpike, white, Vector3.zero, Vector3.one); Part(transform, "right cheek", rightSpike, white, Vector3.zero, Vector3.one);
      Part(transform, "curved face", Own(FaceSurface()), face, Vector3.zero, Vector3.one);
    }
    public static void Show(string id, Vector3 position, float scale, float heading, float visualTime, bool reducedEffects)
    {
      if (!instances.TryGetValue(id, out var model) || model == null) { var obj = new GameObject("Wenda 3D diagnostic " + id); model = obj.AddComponent<SnakeWendaPrototype>(); model.Build(); instances[id] = model; Debug.Log("SNAKE_TOUCH_REFERENCE_3D_READY " + id); }
      float bob = reducedEffects ? 0f : .04f * Mathf.Sin(visualTime * 4f);
      model.gameObject.SetActive(true); model.transform.position = new Vector3(position.x, .22f + bob, position.z); model.transform.localScale = Vector3.one * scale;
      model.transform.rotation = Quaternion.Euler(0f, Mathf.Sin(heading) * 12f, 0f);
    }
    public static void HideAll()
    {
      foreach (var model in instances.Values) if (model != null) model.gameObject.SetActive(false);
    }
    void OnDestroy() { foreach (var item in owned) if (item != null) Destroy(item); }
  }
}
