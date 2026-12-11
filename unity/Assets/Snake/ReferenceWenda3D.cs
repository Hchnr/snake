using UnityEngine;
using System.Collections.Generic;

namespace SnakeClub
{
  // Opt-in internal reference study. The reference texture is supplied only
  // by explicitly staged preview builds; normal players keep their skin.
  public sealed class ReferenceWenda3D : MonoBehaviour
  {
    readonly List<Object> owned = new List<Object>();
    static readonly Dictionary<string, Mesh> sharedMeshes = new Dictionary<string, Mesh>();
    static int meshUsers;
    bool initialized;
    public const int PinkiIndex = SnakeClub.Core.SkinCatalog.FirstReferenceIndex + 7;
    public const int ClukrIndex = SnakeClub.Core.SkinCatalog.FirstReferenceIndex + 3;
    public const int SimonIndex = SnakeClub.Core.SkinCatalog.FirstReferenceIndex + 15;
    public const int GrayIndex = SnakeClub.Core.SkinCatalog.FirstReferenceIndex + 6;
    public static bool Supports(int index) => (index >= SnakeClub.Core.SkinCatalog.FirstReferenceIndex &&
      index <= SnakeClub.Core.SkinCatalog.FirstReferenceIndex + 2) || index == PinkiIndex || index == GrayIndex || index == SimonIndex || index == ClukrIndex;
    public int SkinIndex { get; private set; } = -1;
    Color baseColor, outlineColor;
    bool poseInitialized;
    float lastHeading, lastPoseTime, turnLean;
    Renderer[] parts;
    Transform headPivot, torso;
    Material white, outline, face, headset;
    static Material Mat(Color c) { var m = new Material(Shader.Find("Standard")); m.color = c; m.SetFloat("_Glossiness", .22f); return m; }
    static Transform Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 p, Vector3 scale)
    {
      var obj = new GameObject(name); obj.transform.SetParent(parent, false); obj.transform.localPosition = p; obj.transform.localScale = scale;
      obj.AddComponent<MeshFilter>().sharedMesh = mesh; obj.AddComponent<MeshRenderer>().sharedMaterial = mat; return obj.transform;
    }
    static Mesh SharedMesh(string key, System.Func<Mesh> create)
    {
      if (!sharedMeshes.TryGetValue(key, out var mesh) || mesh == null)
      {
        mesh = create(); sharedMeshes[key] = mesh;
      }
      return mesh;
    }
    static Mesh Prism(Vector2 a, Vector2 b, Vector2 c, float depth)
    {
      var m = new Mesh(); m.vertices = new[] { new Vector3(a.x, a.y, -depth), new Vector3(b.x, b.y, -depth), new Vector3(c.x, c.y, -depth), new Vector3(a.x, a.y, depth), new Vector3(b.x, b.y, depth), new Vector3(c.x, c.y, depth) };
      bool clockwise = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) < 0f;
      m.triangles = clockwise
        ? new[] { 0, 1, 2, 3, 5, 4, 0, 4, 1, 0, 3, 4, 1, 5, 2, 1, 4, 5, 2, 3, 0, 2, 5, 3 }
        : new[] { 0, 2, 1, 3, 4, 5, 0, 1, 4, 0, 4, 3, 1, 2, 5, 1, 5, 4, 2, 0, 3, 2, 3, 5 };
      m.RecalculateNormals(); return m;
    }
    // A rounded profile keeps the torso continuous into the underside of the
    // head. Extra rings give the shoulder and lower silhouette a soft curve.
    static Mesh BodySurface()
    {
      const int sides = 32;
      float[] heights = { 0f, .07f, .22f, .46f, .72f, .95f, 1.14f, 1.32f, 1.45f };
      float[] radii = { .34f, .46f, .53f, .54f, .50f, .44f, .39f, .36f, .31f };
      var vertices = new Vector3[(heights.Length + 2) * (sides + 1)];
      var triangles = new List<int>();
      // Duplicate seam vertices and close the surface at both ends.
      for (int ring = 0; ring < heights.Length; ring++)
        for (int i = 0; i <= sides; i++)
        {
          float angle = i * Mathf.PI * 2f / sides;
          float radius = radii[ring];
          vertices[ring * (sides + 1) + i] = new Vector3(Mathf.Cos(angle) * radius, heights[ring], Mathf.Sin(angle) * radius * .78f);
          if (ring > 0 && i > 0)
          {
            int current = ring * (sides + 1) + i, previous = current - sides - 1;
            triangles.Add(previous - 1); triangles.Add(current - 1); triangles.Add(previous);
            triangles.Add(previous); triangles.Add(current - 1); triangles.Add(current);
          }
        }
      int bottom = heights.Length * (sides + 1), top = bottom + sides + 1;
      for (int i = 0; i <= sides; i++)
      {
        vertices[bottom + i] = new Vector3(0f, heights[0], 0f);
        vertices[top + i] = new Vector3(0f, heights[heights.Length - 1], 0f);
        if (i == 0) continue;
        triangles.Add(bottom + i); triangles.Add(i - 1); triangles.Add(i);
        int last = (heights.Length - 1) * (sides + 1);
        triangles.Add(top + i); triangles.Add(last + i); triangles.Add(last + i - 1);
      }
      var mesh = new Mesh(); mesh.vertices = vertices; mesh.SetTriangles(triangles, 0);
      mesh.RecalculateNormals();
      // Seam vertices share positions but not indices; explicitly join normals.
      var normals = mesh.normals;
      for (int ring = 0; ring < heights.Length; ring++)
      {
        int a = ring * (sides + 1), b = a + sides;
        Vector3 joined = (normals[a] + normals[b]).normalized;
        normals[a] = joined; normals[b] = joined;
      }
      mesh.normals = normals;
      return mesh;
    }
    // A rounded, low-poly headphone band in the head's XY plane.
    static Mesh HeadphoneBand()
    {
      const int arcs = 32, sides = 8;
      var vertices = new Vector3[(arcs + 1) * (sides + 1)];
      var triangles = new List<int>();
      for (int a = 0; a <= arcs; a++)
      {
        float angle = Mathf.PI * a / arcs, x = Mathf.Cos(angle), y = Mathf.Sin(angle);
        for (int j = 0; j <= sides; j++)
        {
          float t = 2f * Mathf.PI * j / sides, r = 1.07f + .075f * Mathf.Cos(t);
          vertices[a * (sides + 1) + j] = new Vector3(x * r, 1.94f + y * r, .02f + .075f * Mathf.Sin(t));
          if (a == 0 || j == 0) continue;
          int current = a * (sides + 1) + j, previous = current - sides - 1;
          triangles.Add(previous - 1); triangles.Add(current - 1); triangles.Add(previous);
          triangles.Add(previous); triangles.Add(current - 1); triangles.Add(current);
        }
      }
      var mesh = new Mesh(); mesh.vertices = vertices; mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); return mesh;
    }
    static Mesh FaceSurface(int skinIndex)
    {
      const int n = 24; var vertices = new List<Vector3>(); var uv = new List<Vector2>(); var triangles = new List<int>();
      for (int y = 0; y <= n; y++) for (int x = 0; x <= n; x++)
      {
        float px = 2f * x / n - 1f, py = 2f * y / n - 1f; float r = Mathf.Min(.999f, px * px + py * py);
        float depth = Mathf.Sqrt(1f - r) + .025f;
        float tilt = 35f * Mathf.Deg2Rad, sn = Mathf.Sin(tilt), cs = Mathf.Cos(tilt);
        vertices.Add(new Vector3(px * .875f, 1.85f + .83f * (py * cs + depth * sn), .60f * (py * sn - depth * cs)));
        uv.Add(skinIndex == SnakeClub.Core.SkinCatalog.FirstReferenceIndex + 1 ? new Vector2(.5f + px * .255f, .663f + py * .208f) :
          skinIndex == SnakeClub.Core.SkinCatalog.FirstReferenceIndex + 2 ? new Vector2(.47f + px * .29f, .58f + py * .185f) :
          skinIndex == PinkiIndex ? new Vector2(.5f + px * .34f, .53f + py * .18f) :
          skinIndex == GrayIndex ? new Vector2(.5f + px * .31f, .66f + py * .20f) :
          skinIndex == SimonIndex ? new Vector2(.51f + px * .24f, .58f + py * .18f) :
          skinIndex == ClukrIndex ? new Vector2(.50f + px * .28f, .56f + py * .18f) :
          new Vector2(.5f + px * .315f, .592f + py * .192f));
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
    public void Initialize() => Initialize(SnakeClub.Core.SkinCatalog.FirstReferenceIndex);
    public void Initialize(int skinIndex)
    {
      if (initialized) return;
      if (!Supports(skinIndex))
        throw new System.ArgumentOutOfRangeException(nameof(skinIndex));
      initialized = true; meshUsers++; SkinIndex = skinIndex;
      bool raddy = skinIndex == SnakeClub.Core.SkinCatalog.FirstReferenceIndex + 1;
      bool oren = skinIndex == SnakeClub.Core.SkinCatalog.FirstReferenceIndex + 2;
      bool pinki = skinIndex == PinkiIndex;
      bool gray = skinIndex == GrayIndex;
      bool simon = skinIndex == SimonIndex;
      bool clukr = skinIndex == ClukrIndex;
      baseColor = raddy ? new Color(.91f, .08f, .10f) : oren ? new Color(1f, .32f, .025f) : pinki ? new Color(.95f, .20f, .72f) : gray ? new Color(.49f, .50f, .52f) : simon ? new Color(1f, .93f, .02f) : clukr ? new Color(.84f, .85f, .86f) : new Color(.95f, .97f, 1f);
      outlineColor = raddy ? new Color(.40f, .025f, .035f) : oren ? new Color(.85f, .12f, .025f) : pinki ? new Color(.52f, .025f, .36f) : gray ? new Color(.20f, .21f, .23f) : simon ? new Color(.76f, .67f, .02f) : clukr ? new Color(.48f, .49f, .50f) : new Color(.48f, .51f, .54f);
      white = Mat(baseColor); owned.Add(white);
      outline = Mat(outlineColor); owned.Add(outline);
      face = new Material(Shader.Find("Sprites/Default")); face.mainTexture = SkinVisual.Texture(skinIndex); owned.Add(face);
      var sphereObj = GameObject.CreatePrimitive(PrimitiveType.Sphere); var sphere = sphereObj.GetComponent<MeshFilter>().sharedMesh;
      if (Application.isPlaying) Destroy(sphereObj); else DestroyImmediate(sphereObj);
      var body = SharedMesh("body", BodySurface);
      torso = Part(transform, "body", body, white, Vector3.zero, Vector3.one);
      headPivot = new GameObject("head pivot").transform;
      headPivot.SetParent(transform, false); headPivot.localPosition = new Vector3(0, 1.25f, 0);
      Transform headParts = new GameObject("head parts").transform;
      headParts.SetParent(headPivot, false); headParts.localPosition = new Vector3(0, -1.25f, 0);
      Part(headParts, "head", sphere, white, new Vector3(0, 1.85f, 0), new Vector3(1.75f, 1.66f, 1.20f));
      if (!raddy && !oren && !pinki && !gray && !simon && !clukr)
      {
      var leftEar = SharedMesh("left-ear", () => Prism(new Vector2(-.80f, 2.05f), new Vector2(-.88f, 3.55f), new Vector2(-.18f, 2.50f), .13f));
      var rightEar = SharedMesh("right-ear", () => Prism(new Vector2(.80f, 2.05f), new Vector2(.18f, 2.50f), new Vector2(.88f, 3.55f), .13f));
      Part(headParts, "left ear outline", leftEar, outline, Vector3.zero, Vector3.one);
      Part(headParts, "right ear outline", rightEar, outline, Vector3.zero, Vector3.one);
      var leftEarInset = SharedMesh("left-ear-inset", () => Prism(new Vector2(-.76f, 2.19f), new Vector2(-.83f, 3.35f), new Vector2(-.29f, 2.51f), .145f));
      var rightEarInset = SharedMesh("right-ear-inset", () => Prism(new Vector2(.76f, 2.19f), new Vector2(.29f, 2.51f), new Vector2(.83f, 3.35f), .145f));
      Part(headParts, "left ear inset", leftEarInset, white, Vector3.zero, Vector3.one);
      Part(headParts, "right ear inset", rightEarInset, white, Vector3.zero, Vector3.one);
      var leftSpike = SharedMesh("left-cheek", () => Prism(new Vector2(-.55f, 1.60f), new Vector2(-1.25f, 1.85f), new Vector2(-.63f, 2.00f), .10f));
      var rightSpike = SharedMesh("right-cheek", () => Prism(new Vector2(.55f, 1.60f), new Vector2(.63f, 2.00f), new Vector2(1.25f, 1.85f), .10f));
      Part(headParts, "left cheek outline", leftSpike, outline, Vector3.zero, Vector3.one);
      Part(headParts, "right cheek outline", rightSpike, outline, Vector3.zero, Vector3.one);
      var leftCheekInset = SharedMesh("left-cheek-inset", () => Prism(new Vector2(-.61f, 1.68f), new Vector2(-1.08f, 1.85f), new Vector2(-.67f, 1.93f), .115f));
      var rightCheekInset = SharedMesh("right-cheek-inset", () => Prism(new Vector2(.61f, 1.68f), new Vector2(.67f, 1.93f), new Vector2(1.08f, 1.85f), .115f));
      Part(headParts, "left cheek inset", leftCheekInset, white, Vector3.zero, Vector3.one);
      Part(headParts, "right cheek inset", rightCheekInset, white, Vector3.zero, Vector3.one);
      }
      else if (raddy)
      {
        // Five pointed silhouette features remain visible behind the rounded head.
        Vector2[] tips = { new Vector2(-1.52f, 2.72f), new Vector2(-.84f, 3.15f), new Vector2(0f, 3.52f), new Vector2(.84f, 3.15f), new Vector2(1.52f, 2.72f) };
        Vector2[] bases = { new Vector2(-.57f, 2.30f), new Vector2(-.43f, 2.45f), new Vector2(0f, 2.55f), new Vector2(.43f, 2.45f), new Vector2(.57f, 2.30f) };
        for (int i = 0; i < tips.Length; i++)
        {
          int partIndex = i;
          Vector2 b = bases[i], t = tips[i];
          var spike = SharedMesh("raddy-spike-" + i, () => Prism(b + new Vector2(-.22f, -.06f), t, b + new Vector2(.22f, -.06f), .16f));
          Part(headParts, "spike " + partIndex, spike, outline, Vector3.zero, Vector3.one);
          Vector2 innerTip = Vector2.Lerp(b, t, .88f);
          var inset = SharedMesh("raddy-spike-inset-" + i, () => Prism(b + new Vector2(-.14f, -.01f), innerTip, b + new Vector2(.14f, -.01f), .175f));
          Part(headParts, "spike inset " + partIndex, inset, white, Vector3.zero, Vector3.one);
        }
      }
      else if (oren)
      {
        headset = Mat(new Color(.96f, .68f, .52f)); owned.Add(headset);
        Part(headParts, "headphone band", SharedMesh("oren-band", HeadphoneBand), headset, Vector3.zero, Vector3.one);
        var cylinderObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        var cylinder = cylinderObj.GetComponent<MeshFilter>().sharedMesh;
        if (Application.isPlaying) Destroy(cylinderObj); else DestroyImmediate(cylinderObj);
        for (int sign = -1; sign <= 1; sign += 2)
        {
          var stalk = Part(headParts, "antenna stalk " + sign, cylinder, headset,
            new Vector3(sign * .82f, 2.98f, .08f), new Vector3(.11f, .34f, .11f));
          stalk.localRotation = Quaternion.Euler(0f, 0f, -sign * 30f);
          Part(headParts, "antenna tip " + sign, sphere, white, new Vector3(sign * .99f, 3.28f, .08f), new Vector3(.46f, .46f, .38f));
          Part(headParts, "earcup " + sign, sphere, outline, new Vector3(sign * .91f, 1.84f, .02f), new Vector3(.48f, .56f, .42f));
          Part(headParts, "earpad " + sign, sphere, headset, new Vector3(sign * .94f, 1.84f, -.19f), new Vector3(.20f, .45f, .18f));
        }
      }
      else if (clukr)
      {
        // A shallow 3D cymbal and post keep the silhouette legible as the
        // character turns, while the face remains on the rounded head.
        var cylinderObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        var cylinder = cylinderObj.GetComponent<MeshFilter>().sharedMesh;
        if (Application.isPlaying) Destroy(cylinderObj); else DestroyImmediate(cylinderObj);
        Part(headParts, "cymbal rim", cylinder, outline, new Vector3(0f, 3.05f, .42f), new Vector3(2.70f, .055f, 1.18f));
        Part(headParts, "cymbal top", cylinder, white, new Vector3(0f, 3.11f, .42f), new Vector3(2.60f, .045f, 1.10f));
        Part(headParts, "cymbal post", cylinder, white, new Vector3(0f, 3.48f, .42f), new Vector3(.16f, .38f, .16f));
        for (int sign = -1; sign <= 1; sign += 2)
        {
          var fork = Part(headParts, "post fork " + sign, sphere, white,
            new Vector3(sign * .12f, 3.85f, .42f), new Vector3(.28f, .12f, .18f));
          fork.localRotation = Quaternion.Euler(0f, 0f, sign * 20f);
        }
      }
      else if (simon)
      {
        var cylinderObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        var cylinder = cylinderObj.GetComponent<MeshFilter>().sharedMesh;
        if (Application.isPlaying) Destroy(cylinderObj); else DestroyImmediate(cylinderObj);
        for (int sign = -1; sign <= 1; sign += 2)
        {
          int side = sign;
          var ear = SharedMesh("simon-ear-" + side, () => Prism(
            new Vector2(side * .65f, 1.65f), new Vector2(side * 1.85f, 1.85f), new Vector2(side * .65f, 2.05f), .14f));
          Part(headParts, "pointed ear " + side, ear, white, Vector3.zero, Vector3.one);
          Part(headParts, "antenna stalk " + side, cylinder, white,
            new Vector3(side * .67f, 2.82f, .08f), new Vector3(.13f, .37f, .13f));
          Part(headParts, "antenna tip " + side, sphere, white,
            new Vector3(side * .67f, 3.50f, .08f), new Vector3(.53f, .53f, .48f));
        }
        var tuft = SharedMesh("simon-tuft", () => Prism(new Vector2(-.25f, 2.48f), new Vector2(.35f, 3.12f), new Vector2(.45f, 2.46f), .13f));
        Part(headParts, "tuft", tuft, white, Vector3.zero, Vector3.one);
      }
      else if (gray)
      {
        // Dark triangular ears retain Gray's silhouette without flattening the head.
        for (int sign = -1; sign <= 1; sign += 2)
        {
          int side = sign;
          var ear = SharedMesh("gray-ear-" + side, () => Prism(
            new Vector2(side * .36f, 2.30f), new Vector2(side * 1.40f, 3.05f), new Vector2(side * .78f, 1.98f), .16f));
          Part(headParts, "cat ear " + side, ear, outline, Vector3.zero, Vector3.one);
        }
      }
      else
      {
        // Rounded, thick ears and a bow keep Pinki recognisable from an angle.
        for (int sign = -1; sign <= 1; sign += 2)
        {
          var ear = Part(headParts, "rabbit ear " + sign, sphere, white,
            new Vector3(sign * .57f, 2.88f, .05f), new Vector3(.48f, 1.68f, .30f));
          ear.localRotation = Quaternion.Euler(0f, 0f, -sign * 8f);
          Part(headParts, "bow wing " + sign, sphere, outline,
            new Vector3(sign * .20f, 2.56f, -.44f), new Vector3(.38f, .29f, .16f));
        }
        Part(headParts, "bow knot", sphere, outline, new Vector3(0f, 2.56f, -.53f), new Vector3(.22f, .24f, .18f));
      }
      Part(headParts, "curved face", SharedMesh(clukr ? "clukr-face" : simon ? "simon-face" : gray ? "gray-face" : pinki ? "pinki-face" : oren ? "oren-face" : raddy ? "raddy-face" : "face", () => FaceSurface(skinIndex)), face, Vector3.zero, Vector3.one);
      parts = GetComponentsInChildren<Renderer>();
    }
    public void Show(Vector3 position, float scale, float heading, float visualTime, bool reducedEffects,
      float reactionScaleX = 1f, float reactionScaleY = 1f, float damageTint = 0f, Vector3 bodyDirection = default)
    {
      float bob = reducedEffects ? 0f : .04f * Mathf.Sin(visualTime * 4f);
      gameObject.SetActive(true); transform.position = new Vector3(position.x, .22f + bob, position.z);
      transform.localScale = new Vector3(scale * reactionScaleX, scale * reactionScaleY, scale);
      Color tint = Color.Lerp(Color.white, new Color(1f, .55f, .50f), Mathf.Clamp01(damageTint));
      white.color = baseColor * tint;
      outline.color = outlineColor * tint;
      if (headset != null) headset.color = new Color(.96f, .68f, .52f) * tint;
      face.color = tint;
      transform.rotation = Quaternion.Euler(0f, Mathf.Sin(heading) * 12f, 0f);
      // Anchor the shoulder under the head while the torso's base follows the
      // first body segment. A bounded lean avoids an upright, disconnected post.
      bodyDirection.y = 0f;
      Vector3 localTail = Quaternion.Inverse(transform.rotation) * bodyDirection;
      Quaternion torsoLean = localTail.sqrMagnitude > .0001f
        ? Quaternion.FromToRotation(Vector3.up, (Vector3.up - localTail.normalized * .35f).normalized)
        : Quaternion.identity;
      Vector3 shoulder = new Vector3(0f, 1.18f, 0f);
      torso.localRotation = torsoLean;
      torso.localPosition = shoulder - torsoLean * shoulder;
      if (!poseInitialized || reducedEffects || visualTime < lastPoseTime)
      {
        poseInitialized = true; lastHeading = heading; lastPoseTime = visualTime; turnLean = 0f;
      }
      else if (visualTime > lastPoseTime)
      {
        float elapsed = Mathf.Min(.1f, visualTime - lastPoseTime);
        float delta = Mathf.DeltaAngle(lastHeading * Mathf.Rad2Deg, heading * Mathf.Rad2Deg);
        float target = Mathf.Clamp(-delta / elapsed * .045f, -8f, 8f);
        turnLean = Mathf.Lerp(turnLean, target, 1f - Mathf.Exp(-8f * elapsed));
        lastHeading = heading; lastPoseTime = visualTime;
      }
      headPivot.localRotation = Quaternion.Euler(0f, 0f, HeadTilt(visualTime, reducedEffects) + turnLean);
    }
    public static float HeadTilt(float time, bool reducedEffects) => reducedEffects ? 0f : 2.5f * Mathf.Sin(time * 2.4f);
    public bool TryPose(out float tilt, out float height)
    {
      tilt = height = 0f;
      if (!gameObject.activeInHierarchy || headPivot == null) return false;
      tilt = Mathf.DeltaAngle(0f, headPivot.localEulerAngles.z);
      height = transform.position.y;
      return true;
    }
    public bool TryScreenBounds(Camera camera, out Rect result)
    {
      result = default;
      if (camera == null || !gameObject.activeInHierarchy || parts == null) return false;
      float left = float.PositiveInfinity, right = float.NegativeInfinity, bottom = float.PositiveInfinity, top = float.NegativeInfinity;
      foreach (var part in parts)
      {
        if (part == null || !part.enabled) continue;
        Bounds bounds = part.bounds;
        for (int i = 0; i < 8; i++)
        {
          Vector3 point = camera.WorldToScreenPoint(new Vector3((i & 1) == 0 ? bounds.min.x : bounds.max.x,
            (i & 2) == 0 ? bounds.min.y : bounds.max.y, (i & 4) == 0 ? bounds.min.z : bounds.max.z));
          if (point.z <= 0f) continue;
          left = Mathf.Min(left, point.x); right = Mathf.Max(right, point.x);
          bottom = Mathf.Min(bottom, point.y); top = Mathf.Max(top, point.y);
        }
      }
      if (float.IsInfinity(left) || right <= left || top <= bottom) return false;
      result = Rect.MinMaxRect(left, bottom, right, top);
      return true;
    }
    void OnDisable() { poseInitialized = false; turnLean = 0f; }
    void OnDestroy()
    {
      foreach (var item in owned)
      {
        if (item == null) continue;
        if (Application.isPlaying) Destroy(item); else DestroyImmediate(item);
      }
      owned.Clear();
      if (!initialized) return;
      initialized = false;
      if (--meshUsers != 0) return;
      foreach (var mesh in sharedMeshes.Values)
      {
        if (mesh == null) continue;
        if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
      }
      sharedMeshes.Clear();
    }
  }
}
