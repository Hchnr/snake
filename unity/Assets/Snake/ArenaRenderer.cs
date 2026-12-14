using System.Collections.Generic;
using SnakeClub.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace SnakeClub
{
    // Uses instanced spheres instead of hundreds of GameObjects, keeping the
    // large arena practical on mobile WebGL while retaining fully 3D geometry.
    public sealed class ArenaRenderer : MonoBehaviour
    {
        public static readonly Color[] Palette =
        {
            new Color(.16f, .94f, .74f), new Color(1f, .39f, .48f), new Color(.46f, .57f, 1f),
            new Color(1f, .72f, .23f), new Color(.75f, .43f, 1f), new Color(.20f, .77f, 1f),
            new Color(1f, .45f, .79f), new Color(.70f, .91f, .30f),
            new Color(.93f, .96f, 1f), new Color(.91f, .20f, .24f),
            new Color(.06f, .62f, .43f), new Color(.24f, .65f, .32f), new Color(.49f, .50f, .53f), new Color(1f, .90f, .03f),
            new Color(.84f, .85f, .86f),
            new Color(.91f, .08f, .10f), new Color(1f, .32f, .025f), new Color(.95f, .20f, .72f)
        };
        private static readonly Color[] FruitColors =
        {
            new Color(1f, .66f, .26f), new Color(.98f, .32f, .47f),
            new Color(.35f, .92f, .70f), new Color(.62f, .57f, 1f)
        };
        private const int LegacyPaletteCount = 10;
        // Single source of truth for the collectible fruit height. The drawn
        // fruit batch and the recovery-marker projection both read this, so a
        // marker can never drift off the fruit it points at (P0#2 item 5).
        public const float FruitHeight = .52f;
        private const float CameraPitch = 35f, CameraHeight = 29f;
        private const int JadePaletteIndex = 10, LanlightPaletteIndex = 11, GrayPaletteIndex = 12, SimonPaletteIndex = 13, ClukrPaletteIndex = 14, RaddyPaletteIndex = 15, OrenPaletteIndex = 16, PinkiPaletteIndex = 17;
        private static readonly int[] SkinPalette = { 0, 3, 4, 5, 8, RaddyPaletteIndex, OrenPaletteIndex, ClukrPaletteIndex, 3, 7, GrayPaletteIndex, PinkiPaletteIndex, 3, 3, 7, 5, 3, 4, 7, SimonPaletteIndex, 3, 2, 2, 2, 5, JadePaletteIndex };
        private readonly List<Matrix4x4>[] bodies = new List<Matrix4x4>[Palette.Length];
        private readonly List<Matrix4x4>[] links = new List<Matrix4x4>[Palette.Length];
        private readonly List<Matrix4x4>[] horns = new List<Matrix4x4>[Palette.Length];
        private readonly List<Matrix4x4>[] fruits = new List<Matrix4x4>[4];
        private readonly List<Matrix4x4> eyes = new List<Matrix4x4>();
        private readonly List<Matrix4x4> pupils = new List<Matrix4x4>();
        private readonly List<Matrix4x4> scales = new List<Matrix4x4>();
        private readonly List<Matrix4x4> jadeScales = new List<Matrix4x4>();
        private readonly List<Matrix4x4> weakPoints = new List<Matrix4x4>();
        private readonly List<Matrix4x4> threatMarks = new List<Matrix4x4>();
        private readonly List<Matrix4x4> trail = new List<Matrix4x4>();
        private readonly List<Matrix4x4> sparks = new List<Matrix4x4>();
        private readonly List<Matrix4x4> trailPulses = new List<Matrix4x4>();
        private readonly Dictionary<string, List<Vector3>> smoothed = new Dictionary<string, List<Vector3>>();
        private readonly Dictionary<string, SpriteRenderer> characters = new Dictionary<string, SpriteRenderer>();
        private readonly Dictionary<string, SpriteRenderer> referenceHeads = new Dictionary<string, SpriteRenderer>();
        private readonly Dictionary<string, ReferenceWenda3D> referenceModels = new Dictionary<string, ReferenceWenda3D>();
        private readonly HashSet<string> referenceBodyFallback = new HashSet<string>();
        private readonly HashSet<string> visibleReferenceModels = new HashSet<string>();
        private readonly Dictionary<string, CharacterMotion> characterMotions = new Dictionary<string, CharacterMotion>();
        private readonly Dictionary<string, StrengthReactionCursor> strengthReactions = new Dictionary<string, StrengthReactionCursor>();
        private ArenaState reactionSource;
        private readonly EliminationTransition eliminations = new EliminationTransition();
        private readonly Dictionary<string, ExitPose> exitPoses = new Dictionary<string, ExitPose>();
        private readonly Dictionary<string, ExitPose> referenceExitPoses = new Dictionary<string, ExitPose>();
        private sealed class ReferenceBodySnapshot
        {
            public readonly List<Vector3> positions = new List<Vector3>();
            public readonly List<Matrix4x4> segments = new List<Matrix4x4>();
            public bool segmented;
            public int palette;
            public StrengthAppearanceValues appearance;
        }
        private readonly Dictionary<string, ReferenceBodySnapshot> referenceBodySnapshots = new Dictionary<string, ReferenceBodySnapshot>();
        private int presentationTick = -1;
        private readonly ArenaVisualClock visualClock = new ArenaVisualClock();
        private int visualFrame = -1;
        private struct ExitPose { public Vector3 position, scale; }
        private readonly Dictionary<string, LineRenderer[]> characterTrails = new Dictionary<string, LineRenderer[]>();
        private readonly Dictionary<string, Vector3[][]> characterTrailVertices = new Dictionary<string, Vector3[][]>();
        private readonly Dictionary<string, int> characterTrailRatios = new Dictionary<string, int>();
        private readonly Dictionary<string, LineRenderer> opponentMarkers = new Dictionary<string, LineRenderer>();
        private readonly Dictionary<string, LineRenderer> protectionMarkers = new Dictionary<string, LineRenderer>();
        private readonly List<Transform> crystals = new List<Transform>();
        // Only runtime-created objects belong here. Resources-loaded assets and
        // built-in primitive meshes remain shared and must never be destroyed.
        private readonly List<UnityEngine.Object> ownedResources = new List<UnityEngine.Object>();
        private T Own<T>(T value) where T : UnityEngine.Object
        {
            if (value != null) ownedResources.Add(value);
            return value;
        }
        private Material[] bodyMaterials;
        private Material[] fruitMaterials;
        private Material eyeMaterial;
        private Material pupilMaterial;
        private Material scaleMaterial;
        private Material jadeScaleMaterial;
        private Material weakPointMaterial;
        private Material threatMaterial;
        private Material trailLineMaterial;
        private Material damageImpactMaterial;
        private Material trailPulseMaterial;
        private Material outerBackdropMaterial;
        private Mesh sphere;
        private Mesh jadeBodyMesh;
        private Mesh referenceBodyMesh, raddyBodyMesh, orenBodyMesh, pinkiBodyMesh, grayBodyMesh, simonBodyMesh, clukrBodyMesh;
        private readonly List<Vector3> simonBodyVertices = new List<Vector3>();
        private readonly List<Vector3> simonBodyNormals = new List<Vector3>();
        private readonly List<int> simonBodyTriangles = new List<int>();
        private readonly List<Vector3> grayBodyVertices = new List<Vector3>();
        private readonly List<Vector3> grayBodyNormals = new List<Vector3>();
        private readonly List<int> grayBodyTriangles = new List<int>();
        private readonly List<Vector3> pinkiBodyVertices = new List<Vector3>();
        private readonly List<Vector3> pinkiBodyNormals = new List<Vector3>();
        private readonly List<int> pinkiBodyTriangles = new List<int>();
        private readonly List<Vector3> orenBodyVertices = new List<Vector3>();
        private readonly List<Vector3> orenBodyNormals = new List<Vector3>();
        private readonly List<int> orenBodyTriangles = new List<int>();
        private readonly List<Vector3> raddyBodyVertices = new List<Vector3>();
        private readonly List<Vector3> raddyBodyNormals = new List<Vector3>();
        private readonly List<int> raddyBodyTriangles = new List<int>();
        private readonly List<Vector3> referenceSweepPoints = new List<Vector3>();
        private readonly List<Vector3> clukrBodyVertices = new List<Vector3>();
        private readonly List<Vector3> clukrBodyNormals = new List<Vector3>();
        private readonly List<int> clukrBodyTriangles = new List<int>();
        private readonly List<Vector3> referenceBodyVertices = new List<Vector3>();
        private readonly List<Vector3> referenceBodyNormals = new List<Vector3>();
        private readonly List<int> referenceBodyTriangles = new List<int>();
        private readonly List<Vector3> jadeVertices = new List<Vector3>();
        private readonly List<Vector3> jadeNormals = new List<Vector3>();
        private readonly List<int> jadeTriangles = new List<int>();
        private const int JadeBodySides = 12;
        private static readonly Vector2[] BodyRing = CreateBodyRing();
        private static Vector2[] CreateBodyRing()
        {
            var ring = new Vector2[JadeBodySides];
            for (int i = 0; i < ring.Length; i++)
            {
                float angle = i * Mathf.PI * 2f / JadeBodySides;
                ring[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            return ring;
        }
        private const int MaxInstancesPerBatch = 1023;
        private readonly Matrix4x4[] instanceBatch = new Matrix4x4[MaxInstancesPerBatch];
        private Mesh cylinder;
        private Mesh cone;
        private Mesh crystalInlayMesh;
        private Mesh ambientMesh;
        private Material ambientMaterial;
        private Vector3[] ambientVertices;
        private bool ambientVisible;
        private const int AmbientSide = 7, AmbientCount = AmbientSide * AmbientSide;
        private Mesh captureSweepMesh;
        private Color32 captureSweepColor = new Color32(255, 239, 146, 0);
        private MeshRenderer captureSweepRenderer;
        private readonly List<float> sweepIntersections = new List<float>();
        private readonly List<Vector3> sweepVertices = new List<Vector3>();
        private readonly List<int> sweepTriangles = new List<int>();
        private readonly List<Color32> sweepColors = new List<Color32>();
        private readonly List<float> sweepRows = new List<float>();
        private Camera view;
        private RenderTexture previewTexture;
        private bool previewAttempted;
        public RenderTexture PreviewTexture => previewTexture != null && previewTexture.IsCreated() ? previewTexture : null;
        private LineRenderer marker, eventRing, captureOutline, captureFlare, reboundRipple, directionArrow, bossWarning, dangerArrow;
        private LineRenderer fallbackOpeningBoostLine;
        private Vector3[] fallbackOpeningBoostVertices;
        private Transform runtimeRoot;
        private GameObject starObject;
        private bool cameraReady;
        private ArenaState strengthCameraSource;
        private int observedViewPreference;
        private bool adjustingPausedView;
        private int lastTick = -1, lastKills;
        private float burstStarted = -10f;
        private Vector3 burstPosition;
        private int shownCaptureTick = -1;
        private float captureStarted = -10f;
        private float reboundStarted = -10f, previousRebound;
        private LineRenderer strengthAttackRing, strengthDamageRing, strengthPickupPendingRing, strengthLevelRing;
        private LineRenderer strengthFruitRing;
        private readonly LineRenderer[] additionalFruitRings = new LineRenderer[2];
        private readonly Point[] additionalFruitPoints = new Point[2];
        private int additionalFruitCount;
        private LineRenderer firstBiteRing;
        private LineRenderer biteGuardMarker;
        public bool BiteGuardVisual { get; set; }
        public bool GuideFirstBite { get; set; }
        internal Rect[] FirstBiteHudBounds { get; set; }
        private ArenaState firstBiteWorld;
        private string firstBiteId = "";
        private int firstBiteSegment = -1;
        public string FirstBiteTarget(ArenaState world) => GuideFirstBite && ReferenceEquals(firstBiteWorld, world) ? firstBiteId : "";
        private readonly Dictionary<string, bool> portraitMirror = new Dictionary<string, bool>();
        // The upright portrait cannot turn with the path: its face always looks
        // at the camera while the body always trails behind the head. Offsetting
        // the portrait toward the leading side of the on-screen travel keeps the
        // trailing body attaching behind the head instead of across the face,
        // and mirroring makes the face read toward the direction of travel.
        internal static void PortraitFraming(bool plainPortrait, Vector3 forward, Vector3 camRight, Vector3 camUp,
            bool wasMirrored, out Vector3 anchorDir, out bool flipX)
        {
            anchorDir = camUp;
            flipX = false;
            if (!plainPortrait) return;
            var travel = new Vector3(forward.x, 0f, forward.z);
            float screenX = Vector3.Dot(travel, camRight);
            Vector3 leading = camRight * screenX + camUp * Vector3.Dot(travel, camUp);
            if (leading.sqrMagnitude > .0001f) anchorDir = leading.normalized;
            // Hysteresis keeps a snake that steers straight up or down the
            // screen from flickering its mirror frame to frame.
            flipX = wasMirrored ? screenX < .08f : screenX < -.08f;
        }
        internal static bool FirstBitePointOnScreen(Vector3 pixel, Rect safe, float width, float height, bool previous, float radius)
        {
            if (float.IsNaN(pixel.x) || float.IsNaN(pixel.y) || float.IsNaN(pixel.z) ||
                float.IsInfinity(pixel.x) || float.IsInfinity(pixel.y) || float.IsInfinity(pixel.z) ||
                pixel.z <= 0 || float.IsNaN(width) || float.IsNaN(height) || float.IsInfinity(width) || float.IsInfinity(height) ||
                width <= 0 || height <= 0 || float.IsNaN(radius) || float.IsInfinity(radius) || radius < 0f ||
                pixel.x < 0 || pixel.y < 0 || pixel.x >= width || pixel.y >= height) return false;
            if (safe.width <= 0 || safe.height <= 0) safe = new Rect(0, 0, width, height);
            float left = Mathf.Max(0f, safe.xMin), right = Mathf.Min(width, safe.xMax);
            float bottom = Mathf.Max(0f, safe.yMin), top = Mathf.Min(height, safe.yMax);
            if (right <= left || top <= bottom) return false;
            // Reserve the maximum projected ring radius, including its line
            // width. New targets need extra room to avoid edge flicker.
            float margin = radius + (previous ? 0f : Mathf.Min(right - left, top - bottom) * .025f);
            return pixel.x >= left + margin && pixel.x < right - margin &&
                pixel.y >= bottom + margin && pixel.y < top - margin;
        }
        internal static bool FirstBiteClearOfHud(Vector3 pixel, Rect[] obstacles, float padding)
        {
            if (obstacles == null) return true;
            padding = Mathf.Max(0f, padding);
            for (int i = 0; i < obstacles.Length; i++)
            {
                Rect r = obstacles[i];
                if (r.width <= 0f || r.height <= 0f) continue;
                if (pixel.x >= r.xMin - padding && pixel.x < r.xMax + padding &&
                    pixel.y >= r.yMin - padding && pixel.y < r.yMax + padding) return false;
            }
            return true;
        }
        private int seenStrengthFruitTick = -1;
        private float strengthFruitStarted = -10f;
        private Point strengthFruitPoint;
        private readonly LineRenderer[] recoverySupplyRings = new LineRenderer[PveFixedWorld.RecoverySupplyCount];
        private readonly LineRenderer[] openingFruitRings = new LineRenderer[4];
        private ArenaState strengthImpactSource;
        private int seenStrengthAttackTick = -1, seenStrengthDamageTick = -1, seenStrengthLevelTick = -1;
        private float strengthAttackStarted = -10f, strengthDamageStarted = -10f, strengthLevelStarted = -10f;
        private bool strengthAttackStreak;
        private Point strengthAttackPoint, strengthDamagePoint;
        private readonly Point[] additionalDamagePoints = new Point[6];
        private readonly LineRenderer[] additionalDamageRings = new LineRenderer[6];
        private int additionalDamageCount;
        private Vector3 reboundPosition;
        public int SelectedSkin { get; set; }
        public bool ReducedEffects { get; set; }
        public bool Reference3DPreview { get; set; }
        public bool LegacyDangerWarning { get; set; } = true;
        private bool strengthBodyVisual, hiddenStrengthCamera;
        public bool OpeningBoostVisual { get; set; }
        // Set only from an actual, presentation-level streak milestone.
        public int BiteStreakAttackTick { get; set; } = -1;
        public bool StrengthBodyVisual
        {
            get => strengthBodyVisual;
            set
            {
                // A hidden strength world can be replaced by a legacy world
                // before the next draw. Preserve the legacy reset in that case.
                if (!value && hiddenStrengthCamera) { cameraReady = false; adjustingPausedView = false; hiddenStrengthCamera = false; }
                strengthBodyVisual = value;
            }
        }
        public int ViewPreference { get; set; }
        public bool MotionPaused { get; set; }
        public bool VisualFallback { get; private set; }
        public bool Visible
        {
            get => view != null && view.enabled;
            set
            {
                if (view == null || view.enabled == value) return;
                view.enabled = value;
                if (!value)
                {
                    foreach (var model in referenceModels.Values) if (model != null) model.gameObject.SetActive(false);
                    // Backgrounding the same strength match must not discard an
                    // in-progress paused zoom or snap its following camera.
                    // New worlds and changes of render target reset separately.
                    hiddenStrengthCamera = StrengthBodyVisual;
                    if (!StrengthBodyVisual) { cameraReady = false; adjustingPausedView = false; }
                    eliminations.Reset(); exitPoses.Clear(); referenceExitPoses.Clear(); referenceBodySnapshots.Clear(); characterMotions.Clear(); portraitMirror.Clear(); strengthReactions.Clear(); reactionSource = null; presentationTick = -1;
                }
            }
        }

        // The wardrobe uses the same camera and renderer as a match, directed
        // to a bounded off-screen texture only while the player requests it.
        public void SetPreviewMode(bool enabled)
        {
            if (view == null) return;
            if (enabled && previewTexture != null && !previewTexture.IsCreated())
            {
                if (view.targetTexture == previewTexture) view.targetTexture = null;
                Destroy(previewTexture); previewTexture = null; previewAttempted = false;
            }
            if (enabled && previewTexture == null && !previewAttempted)
            {
                previewAttempted = true;
                try
                {
                    previewTexture = new RenderTexture(288, 512, 16, RenderTextureFormat.ARGB32) { name = "Wardrobe arena preview" };
                    if (!previewTexture.Create()) { Destroy(previewTexture); previewTexture = null; }
                }
                catch (System.Exception) { if (previewTexture != null) Destroy(previewTexture); previewTexture = null; }
            }
            if (!enabled)
            {
                previewAttempted = false;
                if (view.targetTexture != null) { view.targetTexture = null; cameraReady = false; }
                if (previewTexture != null) { previewTexture.Release(); Destroy(previewTexture); previewTexture = null; }
                return;
            }
            RenderTexture target = PreviewTexture;
            if (view.targetTexture != target) { view.targetTexture = target; cameraReady = false; }
        }

        // Kept separate so paused-resume behavior can be checked with an
        // explicit frame interval without depending on editor frame timing.
        private void AdvanceCameraZoom(float targetSize, bool newStrengthWorld, float frameDelta)
        {
            float zoomDelta = !MotionPaused || (StrengthBodyVisual && adjustingPausedView) ? frameDelta : 0f;
            if (newStrengthWorld) view.orthographicSize = targetSize;
            else view.orthographicSize = Mathf.Lerp(view.orthographicSize, targetSize, 1f - Mathf.Exp(-2.5f * zoomDelta));
            if (Mathf.Abs(view.orthographicSize - targetSize) < .01f) adjustingPausedView = false;
        }

        private void Awake() => Initialize();

        private void OnEnable()
        {
            // Unity reconstructs managed collections on a script reload in Play mode.
            if (Application.isPlaying && (view == null || bodies[0] == null)) Initialize();
        }

        private void Initialize()
        {
            for (int i = 0; i < bodies.Length; i++) { bodies[i] = new List<Matrix4x4>(); links[i] = new List<Matrix4x4>(); horns[i] = new List<Matrix4x4>(); }
            for (int i = 0; i < fruits.Length; i++) fruits[i] = new List<Matrix4x4>();
            var sample = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere = sample.GetComponent<MeshFilter>().sharedMesh;
            Destroy(sample);
            var cylinderSample = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cylinder = cylinderSample.GetComponent<MeshFilter>().sharedMesh;
            Destroy(cylinderSample);
            cone = Own(CreateCone());
            bodyMaterials = new Material[Palette.Length];
            fruitMaterials = new Material[FruitColors.Length];
            for (int i = 0; i < Palette.Length; i++)
            {
                bodyMaterials[i] = MakeMaterial(Palette[i], i == LanlightPaletteIndex ? .08f : .28f);
                if (i == JadePaletteIndex) bodyMaterials[i].SetFloat("_Glossiness", .32f);
                if (i == LanlightPaletteIndex) bodyMaterials[i].SetFloat("_Glossiness", .25f);
            }
            for (int i = 0; i < FruitColors.Length; i++) fruitMaterials[i] = MakeMaterial(FruitColors[i], .15f);
            eyeMaterial = MakeMaterial(new Color(.96f, .99f, 1f), .15f);
            pupilMaterial = MakeMaterial(new Color(.025f, .035f, .075f), .1f);
            scaleMaterial = MakeMaterial(new Color(.70f, 1f, .9f), .2f);
            // Raised detail must read against its own body. Every other skin
            // tints its scales toward white (see Draw); the jade tube used a
            // near-identical green, so its ovals dissolved and the body read as
            // a plain smooth tube. Use the same light-tint-plus-glow convention.
            jadeScaleMaterial = MakeMaterial(Color.Lerp(Palette[JadePaletteIndex], Color.white, .55f), .12f);
            scaleMaterial.EnableKeyword("_EMISSION");
            jadeScaleMaterial.EnableKeyword("_EMISSION");
            jadeScaleMaterial.SetColor("_EmissionColor", jadeScaleMaterial.color * .16f);
            weakPointMaterial = MakeMaterial(new Color(1f, .83f, .20f), .05f);
            weakPointMaterial.EnableKeyword("_EMISSION");
            weakPointMaterial.SetColor("_EmissionColor", new Color(.25f, .16f, .02f));
            threatMaterial = MakeMaterial(new Color(1f, .25f, .15f), .05f);
            threatMaterial.EnableKeyword("_EMISSION");
            threatMaterial.SetColor("_EmissionColor", new Color(.28f, .035f, .01f));
            trailPulseMaterial = MakeMaterial(new Color(.95f, 1f, .98f), .1f);
            trailPulseMaterial.EnableKeyword("_EMISSION");
            trailPulseMaterial.SetColor("_EmissionColor", new Color(.18f, .22f, .20f));
            ambientMaterial = MakeMaterial(new Color(.18f, .46f, .49f), 0f);
            CreateAmbientMesh();
            var lineShader = Shader.Find("Sprites/Default");
            trailLineMaterial = lineShader != null ? Own(new Material(lineShader)) : MakeMaterial(Color.white, 0);
            var impactShader = Resources.Load<Shader>("ImpactOverlay");
            if (impactShader != null && impactShader.isSupported) damageImpactMaterial = Own(new Material(impactShader));
            SetupScene();
        }

        private Material MakeMaterial(Color color, float metallic)
        {
            Material template = Resources.Load<Material>("ArenaMaterial");
            Material material = template != null ? new Material(template) : new Material(Shader.Find("Standard"));
            material.color = color;
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Glossiness", .55f);
            material.enableInstancing = true;
            return Own(material);
        }

        private void SetupScene()
        {
            var previous = transform.Find("Arena Runtime");
            if (previous != null) { previous.gameObject.SetActive(false); Destroy(previous.gameObject); }
            var runtime = new GameObject("Arena Runtime");
            runtime.transform.SetParent(transform, false); runtimeRoot = runtime.transform; characters.Clear(); referenceHeads.Clear(); referenceModels.Clear(); referenceBodySnapshots.Clear(); referenceBodyFallback.Clear(); visibleReferenceModels.Clear(); characterTrails.Clear(); characterTrailVertices.Clear(); opponentMarkers.Clear(); protectionMarkers.Clear();
            RenderSettings.ambientLight = new Color(.44f, .48f, .61f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(.025f, .045f, .09f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 95;
            RenderSettings.fogEndDistance = 180;

            var cameraObject = new GameObject("Arena Camera");
            cameraObject.transform.SetParent(runtimeRoot, false);
            view = cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<AudioListener>();
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = RenderSettings.fogColor;
            view.orthographic = true;
            view.orthographicSize = 21;
            view.nearClipPlane = .3f;
            view.farClipPlane = 250;
            view.cullingMask &= ~(1 << 31);
            view.transform.rotation = Quaternion.Euler(CameraPitch, 0, 0);
            cameraObject.tag = "MainCamera";

            var lightObject = new GameObject("Sun");
            lightObject.transform.SetParent(runtimeRoot, false);
            var sun = lightObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.15f;
            sun.color = new Color(.83f, .91f, 1f);
            sun.shadows = LightShadows.None;
            lightObject.transform.rotation = Quaternion.Euler(50, -30, 0);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.SetParent(runtimeRoot, false);
            floor.name = "Arena Floor";
            floor.transform.localScale = Vector3.one * (Arena.WorldHalfSize * 2 / 10f);
            Destroy(floor.GetComponent<Collider>());
            var ground = Resources.Load<Texture2D>("ArenaStage");
            if (ground == null) ground = Resources.Load<Texture2D>("ArenaFloor");
            var floorMat = MakeMaterial(ground != null ? new Color(.82f, .88f, .94f) : new Color(.17f, .26f, .36f), .05f);
            if (ground != null)
            {
                floorMat.mainTexture = ground;
                floorMat.mainTextureScale = Vector2.one * 7;
            }
            else
            {
                var grid = Own(new Texture2D(64, 64, TextureFormat.RGBA32, false));
                grid.wrapMode = TextureWrapMode.Repeat;
                for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
                {
                    float line = (x < 2 || y < 2) ? .22f : 0f;
                    float pattern = ((x / 32 + y / 32) % 2 == 0) ? .035f : 0f;
                    grid.SetPixel(x, y, new Color(.20f + line + pattern, .30f + line + pattern, .40f + line + pattern, 1));
                }
                grid.Apply(); floorMat.mainTexture = grid; floorMat.mainTextureScale = Vector2.one * 44;
            }
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;

            // The playable plane ends at the reflecting rails. Continue the
            // scenery below it so an edge-following camera never reveals a
            // hard black void; this backdrop has no collider or gameplay role.
            var outerFloor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            outerFloor.transform.SetParent(runtimeRoot, false);
            outerFloor.name = "Arena edge backdrop";
            Destroy(outerFloor.GetComponent<Collider>());
            outerFloor.transform.position = new Vector3(0, -.12f, 0);
            outerFloor.transform.localScale = Vector3.one * (Arena.WorldHalfSize * 4 / 10f);
            outerBackdropMaterial = Own(new Material(floorMat) { color = new Color(.30f, .48f, .52f) });
            outerBackdropMaterial.mainTextureScale = floorMat.mainTextureScale * 2;
            outerFloor.GetComponent<Renderer>().sharedMaterial = outerBackdropMaterial;

            var railMat = MakeMaterial(new Color(.08f, .46f, .49f), .1f);
            railMat.EnableKeyword("_EMISSION");
            railMat.SetColor("_EmissionColor", new Color(.01f, .055f, .06f));
            float edge = Arena.WorldHalfSize;
            for (int i = 0; i < 4; i++)
            {
                var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rail.transform.SetParent(runtimeRoot, false);
                rail.name = "Reflecting Boundary";
                Destroy(rail.GetComponent<Collider>());
                rail.GetComponent<Renderer>().sharedMaterial = railMat;
                rail.transform.position = i < 2 ? new Vector3(i == 0 ? -edge : edge, .20f, 0) : new Vector3(0, .20f, i == 2 ? -edge : edge);
                rail.transform.localScale = i < 2 ? new Vector3(.45f, .4f, edge * 2) : new Vector3(edge * 2, .4f, .45f);
            }

            // Decorations sit below fruit and body geometry: tall glowing
            // crystals can visually hide objects that remain collectible.
            var crystalMat = MakeMaterial(new Color(.08f, .23f, .27f), .05f);
            if (crystalInlayMesh != null) Destroy(crystalInlayMesh);
            crystalInlayMesh = new Mesh { name = "Crystal inlay" };
            crystalInlayMesh.vertices = new[] { new Vector3(0, 0, -.5f), new Vector3(-.5f, 0, 0), new Vector3(0, 0, .5f), new Vector3(.5f, 0, 0) };
            crystalInlayMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            crystalInlayMesh.RecalculateNormals(); crystalInlayMesh.RecalculateBounds();
            crystals.Clear();
            var decorationRandom = new System.Random(20261116);
            for (int i = 0; i < 32; i++)
            {
                float x = (float)(decorationRandom.NextDouble() * 194 - 97);
                float z = (float)(decorationRandom.NextDouble() * 194 - 97);
                if (Mathf.Abs(x) < 18 && Mathf.Abs(z) < 18) x += x < 0 ? -25 : 25;
                var crystal = new GameObject("Cave crystal inlay");
                crystal.transform.SetParent(runtimeRoot, false);
                crystal.AddComponent<MeshFilter>().sharedMesh = crystalInlayMesh;
                float length = 1.3f + (float)decorationRandom.NextDouble() * 1.8f;
                crystal.transform.position = new Vector3(x, .035f, z);
                crystal.transform.rotation = Quaternion.Euler(0, decorationRandom.Next(45), 0);
                crystal.transform.localScale = new Vector3(.9f, 1f, length);
                crystal.AddComponent<MeshRenderer>().sharedMaterial = crystalMat;
                crystals.Add(crystal.transform);
            }

            starObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            starObject.transform.SetParent(runtimeRoot, false);
            starObject.name = "Star core"; Destroy(starObject.GetComponent<Collider>());
            var starMaterial = MakeMaterial(new Color(1f, .78f, .30f), .35f);
            starMaterial.EnableKeyword("_EMISSION"); starMaterial.SetColor("_EmissionColor", new Color(.5f, .24f, .025f));
            starObject.GetComponent<Renderer>().sharedMaterial = starMaterial; starObject.SetActive(false);

            var ring = new GameObject("Player Marker");
            ring.transform.SetParent(runtimeRoot, false);
            marker = ring.AddComponent<LineRenderer>();
            marker.useWorldSpace = true;
            marker.loop = true;
            marker.positionCount = 48;
            marker.widthMultiplier = .08f;
            marker.sharedMaterial = trailLineMaterial; marker.sortingOrder = 4;
            marker.startColor = marker.endColor = new Color(.7f, 1f, .9f, .9f);
            marker.shadowCastingMode = ShadowCastingMode.Off;
            var arrowObject = new GameObject("Movement direction"); arrowObject.transform.SetParent(runtimeRoot, false);
            directionArrow = arrowObject.AddComponent<LineRenderer>(); directionArrow.useWorldSpace = true;
            directionArrow.positionCount = 3; directionArrow.widthMultiplier = .14f;
            directionArrow.sharedMaterial = trailLineMaterial; directionArrow.sortingOrder = 4;
            directionArrow.startColor = directionArrow.endColor = new Color(.9f, 1f, .95f, 1f);
            directionArrow.shadowCastingMode = ShadowCastingMode.Off;
            var dangerObject = new GameObject("Nearby danger direction"); dangerObject.transform.SetParent(runtimeRoot, false);
            dangerArrow = dangerObject.AddComponent<LineRenderer>(); dangerArrow.useWorldSpace = true;
            dangerArrow.positionCount = 3; dangerArrow.widthMultiplier = .18f;
            dangerArrow.sharedMaterial = trailLineMaterial; dangerArrow.sortingOrder = 5;
            dangerArrow.startColor = dangerArrow.endColor = new Color(1f, .68f, .28f, 1f);
            dangerArrow.shadowCastingMode = ShadowCastingMode.Off;
            var bossObject = new GameObject("Boss attack warning"); bossObject.transform.SetParent(runtimeRoot, false);
            bossWarning = bossObject.AddComponent<LineRenderer>(); bossWarning.useWorldSpace = true;
            bossWarning.positionCount = 2; bossWarning.widthMultiplier = .20f; bossWarning.sortingOrder = 3;
            bossWarning.sharedMaterial = trailLineMaterial; bossWarning.startColor = bossWarning.endColor = new Color(1f, .55f, .18f, 1f);
            bossWarning.shadowCastingMode = ShadowCastingMode.Off;
            var eventObject = new GameObject("Event boundary");
            eventObject.transform.SetParent(runtimeRoot, false);
            eventRing = eventObject.AddComponent<LineRenderer>();
            eventRing.useWorldSpace = true; eventRing.loop = true; eventRing.positionCount = 64;
            eventRing.widthMultiplier = .12f; eventRing.material = MakeMaterial(new Color(1f, .73f, .29f), 0);
            eventRing.startColor = eventRing.endColor = new Color(1f, .78f, .35f, .65f);
            eventRing.shadowCastingMode = ShadowCastingMode.Off;
            var captureObject = new GameObject("Capture outline"); captureObject.transform.SetParent(runtimeRoot, false);
            captureOutline = captureObject.AddComponent<LineRenderer>();
            captureOutline.useWorldSpace = true; captureOutline.loop = true; captureOutline.enabled = false;
            captureOutline.widthMultiplier = .22f; captureOutline.sharedMaterial = trailLineMaterial;
            captureOutline.startColor = captureOutline.endColor = new Color(1f, .94f, .60f, 1f);
            captureOutline.shadowCastingMode = ShadowCastingMode.Off;
            var sweepObject = new GameObject("Captured area sweep"); sweepObject.transform.SetParent(runtimeRoot, false);
            captureSweepMesh = new Mesh { name = "Capture sweep mesh" };
            captureSweepMesh.MarkDynamic();
            sweepObject.AddComponent<MeshFilter>().sharedMesh = captureSweepMesh;
            captureSweepRenderer = sweepObject.AddComponent<MeshRenderer>();
            captureSweepRenderer.sharedMaterial = trailLineMaterial;
            captureSweepRenderer.shadowCastingMode = ShadowCastingMode.Off;
            captureSweepRenderer.receiveShadows = false; captureSweepRenderer.enabled = false;
            captureFlare = MakeEffectRing("Capture closing point", new Color(1f, .94f, .60f, 1f));
            reboundRipple = MakeEffectRing("Rebound ripple", new Color(.55f, 1f, .91f, 1f));
            strengthAttackRing = MakeEffectRing("Strength attack impact", new Color(1f, .86f, .30f, 1f));
            strengthFruitRing = MakeEffectRing("Strength fruit pickup", new Color(.72f, 1f, .69f, 1f));
            firstBiteRing = MakeEffectRing("Nearby first bite", new Color(1f, .88f, .42f, 1f));
            biteGuardMarker = MakeEffectRing("Bite guard tail diamond", new Color(.36f, .90f, 1f, .95f));
            biteGuardMarker.positionCount = 4; biteGuardMarker.widthMultiplier = .12f;
            strengthDamageRing = MakeEffectRing("Strength damage impact", new Color(1f, .32f, .25f, 1f));
            if (damageImpactMaterial != null) strengthDamageRing.sharedMaterial = damageImpactMaterial;
            strengthPickupPendingRing = MakeEffectRing("Strength pickup warning", new Color(1f, .78f, .30f, 1f));
            strengthLevelRing = MakeEffectRing("Strength level up", new Color(.65f, 1f, .60f, 1f));
            for (int i = 0; i < recoverySupplyRings.Length; i++)
                recoverySupplyRings[i] = MakeEffectRing("Recovery supply " + i, new Color(.72f, 1f, .58f, 1f));
            for (int i = 0; i < openingFruitRings.Length; i++)
                openingFruitRings[i] = MakeEffectRing("Attracted opening fruit " + i, new Color(1f, .84f, .38f, 1f));
        }

        private LineRenderer MakeEffectRing(string name, Color color)
        {
            var item = new GameObject(name); item.transform.SetParent(runtimeRoot, false);
            var line = item.AddComponent<LineRenderer>(); line.useWorldSpace = true; line.loop = true;
            line.positionCount = 32; line.widthMultiplier = .09f; line.sharedMaterial = trailLineMaterial;
            line.startColor = line.endColor = color; line.sortingOrder = 5;
            line.shadowCastingMode = ShadowCastingMode.Off; line.enabled = false;
            return line;
        }

        private static void PlaceRing(LineRenderer line, Vector3 center, float radius)
        {
            for (int i = 0; i < line.positionCount; i++)
            {
                float angle = i * Mathf.PI * 2f / line.positionCount;
                line.SetPosition(i, center + new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius));
            }
        }

        public void Draw(ArenaState state, string playerId)
        {
            if (state == null) return;
            hiddenStrengthCamera = false;
            bool advancingVisualFrame = visualFrame != Time.frameCount;
            if (advancingVisualFrame)
            {
                visualFrame = Time.frameCount;
                visualClock.Advance(Time.deltaTime, MotionPaused);
            }
            if (!ReferenceEquals(reactionSource, state) || state.tick < presentationTick)
            {
                strengthReactions.Clear(); reactionSource = state;
                if (StrengthBodyVisual) smoothed.Clear();
                referenceBodyFallback.Clear();
            }
            if (state.tick < presentationTick) { eliminations.Reset(); exitPoses.Clear(); referenceExitPoses.Clear(); referenceBodySnapshots.Clear(); characterMotions.Clear(); portraitMirror.Clear(); }
            presentationTick = state.tick;
            foreach (var list in bodies) list.Clear();
            foreach (var list in links) list.Clear();
            foreach (var list in horns) list.Clear();
            foreach (var list in fruits) list.Clear();
            eyes.Clear(); pupils.Clear(); scales.Clear(); weakPoints.Clear(); threatMarks.Clear(); trail.Clear(); sparks.Clear(); trailPulses.Clear();
            jadeScales.Clear();
            jadeVertices.Clear(); jadeNormals.Clear(); jadeTriangles.Clear();
            referenceBodyVertices.Clear(); referenceBodyNormals.Clear(); referenceBodyTriangles.Clear();
            raddyBodyVertices.Clear(); raddyBodyNormals.Clear(); raddyBodyTriangles.Clear();
            orenBodyVertices.Clear(); orenBodyNormals.Clear(); orenBodyTriangles.Clear();
            pinkiBodyVertices.Clear(); pinkiBodyNormals.Clear(); pinkiBodyTriangles.Clear();
            grayBodyVertices.Clear(); grayBodyNormals.Clear(); grayBodyTriangles.Clear();
            simonBodyVertices.Clear(); simonBodyNormals.Clear(); simonBodyTriangles.Clear();
            clukrBodyVertices.Clear(); clukrBodyNormals.Clear(); clukrBodyTriangles.Clear();
            visibleReferenceModels.Clear();
            if (fallbackOpeningBoostLine != null) fallbackOpeningBoostLine.enabled = false;
            biteGuardMarker.enabled = false;
            foreach (var character in characters.Values) if (character != null) character.enabled = false;
            foreach (var referenceHead in referenceHeads.Values) if (referenceHead != null) referenceHead.enabled = false;
            foreach (var pair in characterTrails.Values) foreach (var line in pair) if (line != null) line.enabled = false;
            foreach (var ring in opponentMarkers.Values) if (ring != null) ring.enabled = false;
            foreach (var ring in protectionMarkers.Values) if (ring != null) ring.enabled = false;
            int playerVisual = SkinVisual.ResolveIndex(SelectedSkin);
            VisualFallback = playerVisual != SelectedSkin;
            bool characterMode = playerVisual >= 0;
            if (state.tick < lastTick) { shownCaptureTick = -1; captureStarted = -10f; reboundStarted = -10f; previousRebound = 0; }
            if (state.captureTick >= 0 && state.captureTick != shownCaptureTick && state.capturePolygon != null && state.capturePolygon.Count > 2)
            {
                shownCaptureTick = state.captureTick; captureStarted = visualClock.Time;
                var captureOwner = state.snakes.Find(s => s.id == state.captureOwner);
                Color captureColor = captureOwner == null ? new Color(1f, .94f, .60f) : Color.Lerp(TrailColor(captureOwner, playerId), Color.white, .35f);
                captureOutline.startColor = captureOutline.endColor = captureColor;
                captureFlare.startColor = captureFlare.endColor = captureColor;
                captureSweepColor = (Color32)captureColor;
                // Strength closures award a buff without eliminations, so their
                // captureCount is zero even when the closure is successful.
                bool successfulLoop = state.captureCount > 0 || (StrengthBodyVisual && captureOwner != null);
                BuildCaptureSweep(state.capturePolygon, successfulLoop);
                captureOutline.positionCount = state.capturePolygon.Count;
                for (int i = 0; i < state.capturePolygon.Count; i++)
                    captureOutline.SetPosition(i, new Vector3(state.capturePolygon[i].x, .20f, state.capturePolygon[i].y));
            }
            captureOutline.enabled = visualClock.Time - captureStarted < .55f;
            if (captureOutline.enabled) captureOutline.widthMultiplier = ReducedEffects ? .24f : .24f * (1f - (visualClock.Time - captureStarted) / .55f);
            float captureAge = visualClock.Time - captureStarted;
            captureSweepRenderer.enabled = !ReducedEffects && captureAge >= 0f && captureAge < .25f && sweepRows.Count > 0;
            if (captureSweepRenderer.enabled) UpdateCaptureSweep(captureAge / .25f);
            captureFlare.enabled = !ReducedEffects && captureAge >= 0f && captureAge < .4f && state.capturePolygon != null && state.capturePolygon.Count > 0;
            if (captureFlare.enabled)
            {
                var hit = state.capturePolygon[0];
                PlaceRing(captureFlare, new Vector3(hit.x, .29f, hit.y), Mathf.Lerp(.15f, .9f, captureAge / .4f));
                captureFlare.widthMultiplier = .12f * (1f - captureAge / .4f);
            }
            SnakeState focus = null, localPlayer = null;
            foreach (var candidate in state.snakes)
                if (candidate.id == playerId) { localPlayer = candidate; if (candidate.alive) focus = candidate; break; }
            if (focus == null) focus = state.snakes.Find(s => s.alive);
            // Keep the local elimination visible before following a survivor.
            // The same visual clock and reduced-effects policy govern the exit.
            bool holdExitCamera = cameraReady && Reference3DPreview && !ReducedEffects && localPlayer != null && !localPlayer.alive &&
                referenceModels.TryGetValue(playerId, out var exitingPlayer) && exitingPlayer != null && exitingPlayer.gameObject.activeSelf;
            BuildAmbient(focus);
            bool findFirstBite = GuideFirstBite && StrengthBodyVisual && state.phase == "running" &&
                string.IsNullOrEmpty(state.strengthHeadThreat) && focus != null && focus.id == playerId && focus.segments.Count > 0;
            if (!ReferenceEquals(firstBiteWorld, state) || !findFirstBite)
            { firstBiteWorld = state; firstBiteId = ""; firstBiteSegment = -1; }
            Point guideHead = findFirstBite ? focus.segments[0] : default;
            const float guideMaxDistanceSquared = 15f * 15f;
            float guideDistance = guideMaxDistanceSquared;
            Vector3 guidePoint = default;
            string guideId = ""; int guideSegment = -1;
            float previousGuideDistance = guideMaxDistanceSquared; Vector3 previousGuidePoint = default;
            bool guideFound = false, previousGuideFound = false;
            Rect guideSafeArea = findFirstBite ? Screen.safeArea : default;
            float guideScreenWidth = findFirstBite ? Screen.width : 0f, guideScreenHeight = findFirstBite ? Screen.height : 0f;
            if (!StrengthBodyVisual) strengthCameraSource = null;
            if (!holdExitCamera && focus != null && focus.segments.Count > 0)
            {
                // Strength worlds retain their projection object throughout a
                // match. A new projection means retry/new match, not a frame
                // update: start at the new player instead of following the
                // previous match's last surviving opponent across the map.
                bool newStrengthWorld = StrengthBodyVisual && !ReferenceEquals(strengthCameraSource, state);
                if (newStrengthWorld) { strengthCameraSource = state; cameraReady = false; }
                Point p = focus.segments[0];
                Vector3 target = new Vector3(p.x, CameraHeight, p.y - CameraHeight / Mathf.Tan(CameraPitch * Mathf.Deg2Rad));
                view.transform.position = cameraReady ? Vector3.Lerp(view.transform.position, target, 1f - Mathf.Exp(-5f * (MotionPaused ? 0f : Time.deltaTime))) : target;
                int preference = GrowthView.NormalizePreference(ViewPreference);
                if (newStrengthWorld) { observedViewPreference = preference; adjustingPausedView = false; }
                else if (preference != observedViewPreference) { observedViewPreference = preference; adjustingPausedView = MotionPaused; }
                float targetSize = StrengthBodyVisual ? GrowthView.CameraSize(focus.segments.Count, focus.boosting, preference) : focus.boosting ? 22f : 20f;
                AdvanceCameraZoom(targetSize, newStrengthWorld, Time.deltaTime);
                cameraReady = true;
            }
            for (int i = 0; i < crystals.Count; i++)
                if (!ReducedEffects && !MotionPaused && crystals[i] != null) crystals[i].Rotate(Vector3.up, Time.deltaTime * (5f + i % 5), Space.World);
            marker.enabled = false;
            directionArrow.enabled = false;
            dangerArrow.enabled = false;
            bossWarning.enabled = false;
            eventRing.enabled = state.eventStatus == "active" && state.eventKind == "fruit" && state.eventRadius > 0;
            if (eventRing.enabled)
                for (int i = 0; i < eventRing.positionCount; i++)
                {
                    float angle = i * Mathf.PI * 2 / eventRing.positionCount;
                    eventRing.SetPosition(i, new Vector3(state.eventPosition.x + Mathf.Cos(angle) * state.eventRadius, .1f,
                        state.eventPosition.y + Mathf.Sin(angle) * state.eventRadius));
                }
            foreach (var snake in state.snakes)
            {
                if (!snake.alive)
                {
                    referenceBodyFallback.Remove(snake.id);
                    bool exiting = eliminations.ObserveDead(snake.id, visualClock.Time, out float progress, out bool started);
                    if (exiting && characters.TryGetValue(snake.id, out var departing) && departing != null)
                    {
                        if (started) exitPoses[snake.id] = new ExitPose { position = departing.transform.position, scale = departing.transform.localScale };
                        if (!ReducedEffects && exitPoses.TryGetValue(snake.id, out var pose))
                        {
                            departing.enabled = true;
                            departing.transform.position = pose.position + view.transform.up * (.35f * progress);
                            departing.transform.localScale = pose.scale * (1f - .16f * progress);
                            departing.color = new Color(1f, 1f, 1f, 1f - progress);
                            if (referenceHeads.TryGetValue(snake.id, out var departingHead) && departingHead != null && departingHead.sprite != null)
                            { departingHead.enabled = true; departingHead.color = departing.color; }
                        }
                    }
                    else exitPoses.Remove(snake.id);
                    if (Reference3DPreview && referenceModels.TryGetValue(snake.id, out var deadModel) && deadModel != null && ResolveVisualSkin(snake, playerId, playerVisual) == deadModel.SkinIndex)
                    {
                        if (characters.TryGetValue(snake.id, out var hidden)) hidden.enabled = false;
                        if (referenceHeads.TryGetValue(snake.id, out var hiddenHead) && hiddenHead != null) hiddenHead.enabled = false;
                        if (started && deadModel.gameObject.activeSelf)
                            referenceExitPoses[snake.id] = new ExitPose { position = deadModel.transform.position, scale = deadModel.transform.localScale };
                        if (!ReducedEffects && exiting && referenceExitPoses.TryGetValue(snake.id, out var referencePose))
                        {
                            deadModel.transform.position = referencePose.position + view.transform.up * (.35f * progress);
                            deadModel.transform.localScale = referencePose.scale * (1f - progress);
                            visibleReferenceModels.Add(snake.id);
                            if (referenceBodySnapshots.TryGetValue(snake.id, out var snapshot))
                            {
                                float remaining = 1f - progress;
                                if (snapshot.segmented)
                                {
                                    // Preserve overlap along the body path while narrowing its cross-section.
                                    Matrix4x4 shrink = Matrix4x4.Scale(new Vector3(remaining, remaining, 1f));
                                    foreach (var segment in snapshot.segments) bodies[snapshot.palette].Add(segment * shrink);
                                }
                                else
                                {
                                    var exitVertices = snapshot.palette == RaddyPaletteIndex ? raddyBodyVertices : snapshot.palette == OrenPaletteIndex ? orenBodyVertices : snapshot.palette == PinkiPaletteIndex ? pinkiBodyVertices : snapshot.palette == GrayPaletteIndex ? grayBodyVertices : snapshot.palette == SimonPaletteIndex ? simonBodyVertices : snapshot.palette == ClukrPaletteIndex ? clukrBodyVertices : referenceBodyVertices;
                                    var exitNormals = snapshot.palette == RaddyPaletteIndex ? raddyBodyNormals : snapshot.palette == OrenPaletteIndex ? orenBodyNormals : snapshot.palette == PinkiPaletteIndex ? pinkiBodyNormals : snapshot.palette == GrayPaletteIndex ? grayBodyNormals : snapshot.palette == SimonPaletteIndex ? simonBodyNormals : snapshot.palette == ClukrPaletteIndex ? clukrBodyNormals : referenceBodyNormals;
                                    var exitTriangles = snapshot.palette == RaddyPaletteIndex ? raddyBodyTriangles : snapshot.palette == OrenPaletteIndex ? orenBodyTriangles : snapshot.palette == PinkiPaletteIndex ? pinkiBodyTriangles : snapshot.palette == GrayPaletteIndex ? grayBodyTriangles : snapshot.palette == SimonPaletteIndex ? simonBodyTriangles : snapshot.palette == ClukrPaletteIndex ? clukrBodyTriangles : referenceBodyTriangles;
                                    if (exitVertices.Count + (snapshot.positions.Count * 2 - 1) * JadeBodySides <= 65535)
                                    {
                                        var a = snapshot.appearance;
                                        var shrinking = new StrengthAppearanceValues(a.BodyWidth * remaining, a.HeadScale, a.TailRatio, a.Glow);
                                        AddBodySurface(snapshot.positions, shrinking, exitVertices, exitNormals, exitTriangles, false);
                                        int last = snapshot.positions.Count - 1;
                                        Vector3 tail = snapshot.positions[last]; tail.y = .30f + (tail.y - .72f) * .5f;
                                        Vector3 axis = snapshot.positions[last - 1] - tail; axis.y = 0f;
                                        Quaternion rotation = axis.sqrMagnitude > .0001f ? Quaternion.LookRotation(axis) : Quaternion.identity;
                                        float width = a.BodyWidth * a.TailRatio;
                                        bodies[snapshot.palette].Add(Matrix4x4.TRS(tail, rotation, new Vector3(width * 1.48f * remaining,
                                            width * .55f * remaining, Mathf.Max(1.18f, width * 1.75f) * remaining)));
                                    }
                                }
                            }
                        }
                        else { referenceExitPoses.Remove(snake.id); referenceBodySnapshots.Remove(snake.id); }
                    }
                    else { referenceExitPoses.Remove(snake.id); referenceBodySnapshots.Remove(snake.id); }
                    continue;
                }
                if (snake.segments.Count == 0) continue;
                int visualSkin = ResolveVisualSkin(snake, playerId, playerVisual);
                Sprite characterSprite = characterMode && visualSkin >= 0 ? SkinVisual.Sprite(visualSkin) : null;
                int color = PaletteIndex(snake, playerId, visualSkin, characterSprite != null);
                var appearance = StrengthBodyVisual ? StrengthAppearance.FromDefense(snake.strengthHeadDefense, snake.strengthTailDefense, snake.strengthEffectFactor)
                    : StrengthAppearance.FromDefense(0, 0, 0);
                if (StrengthBodyVisual)
                {
                    float bodyScale = GrowthView.BodyScale(snake.segments.Count);
                    float characterScale = GrowthView.CharacterScale(snake.segments.Count);
                    appearance = new StrengthAppearanceValues(appearance.BodyWidth * bodyScale, appearance.HeadScale * characterScale, appearance.TailRatio, appearance.Glow);
                }
                var list = bodies[color];
                List<Vector3> positions;
                if (!smoothed.TryGetValue(snake.id, out positions))
                {
                    positions = new List<Vector3>();
                    smoothed[snake.id] = positions;
                }
                while (positions.Count > snake.segments.Count) positions.RemoveAt(positions.Count - 1);
                while (positions.Count < snake.segments.Count)
                {
                    Point initial = snake.segments[positions.Count];
                    positions.Add(new Vector3(initial.x, .72f, initial.y));
                }
                for (int i = snake.segments.Count - 1; i >= 0; i--)
                {
                    Point p = snake.segments[i];
                    Vector3 target = new Vector3(p.x, .72f + (ReducedEffects ? 0f : .045f * Mathf.Sin(visualClock.Time * 7f - i * .55f)), p.y);
                    if (StrengthBodyVisual && characterSprite != null && i > 0)
                    {
                        Vector3 current = positions[i];
                        Point visual = !advancingVisualFrame && !MotionPaused && Time.deltaTime > 0f
                            ? BodyVisualMotion.Constrain(new Point(current.x, current.z), p)
                            : BodyVisualMotion.Advance(new Point(current.x, current.z), p, Time.deltaTime, !MotionPaused);
                        positions[i] = new Vector3(visual.x, target.y, visual.y);
                    }
                    else
                        positions[i] = characterMode || Vector3.Distance(positions[i], target) > 8f ? target :
                            Vector3.Lerp(positions[i], target, 1f - Mathf.Exp(-16f * (MotionPaused ? 0f : Time.deltaTime)));
                }
                // Keep the 16-bit WebGL mesh limit; unusually large bodies
                // continue to use the existing instanced segment fallback.
                bool continuousJade = StrengthBodyVisual && characterSprite != null && visualSkin == SkinCatalog.JadeSerpentIndex &&
                    positions.Count >= 2 && jadeVertices.Count + positions.Count * JadeBodySides <= 65535;
                bool referenceBodyEligible = StrengthBodyVisual && characterSprite != null && Reference3DPreview &&
                    ReferenceWenda3D.Supports(visualSkin) && positions.Count >= 2;
                var bodyVertices = visualSkin == SkinCatalog.FirstReferenceIndex + 1 ? raddyBodyVertices : visualSkin == SkinCatalog.FirstReferenceIndex + 2 ? orenBodyVertices : visualSkin == ReferenceWenda3D.PinkiIndex ? pinkiBodyVertices : visualSkin == ReferenceWenda3D.GrayIndex ? grayBodyVertices : visualSkin == ReferenceWenda3D.SimonIndex ? simonBodyVertices : visualSkin == ReferenceWenda3D.ClukrIndex ? clukrBodyVertices : referenceBodyVertices;
                var bodyNormals = visualSkin == SkinCatalog.FirstReferenceIndex + 1 ? raddyBodyNormals : visualSkin == SkinCatalog.FirstReferenceIndex + 2 ? orenBodyNormals : visualSkin == ReferenceWenda3D.PinkiIndex ? pinkiBodyNormals : visualSkin == ReferenceWenda3D.GrayIndex ? grayBodyNormals : visualSkin == ReferenceWenda3D.SimonIndex ? simonBodyNormals : visualSkin == ReferenceWenda3D.ClukrIndex ? clukrBodyNormals : referenceBodyNormals;
                var bodyTriangles = visualSkin == SkinCatalog.FirstReferenceIndex + 1 ? raddyBodyTriangles : visualSkin == SkinCatalog.FirstReferenceIndex + 2 ? orenBodyTriangles : visualSkin == ReferenceWenda3D.PinkiIndex ? pinkiBodyTriangles : visualSkin == ReferenceWenda3D.GrayIndex ? grayBodyTriangles : visualSkin == ReferenceWenda3D.SimonIndex ? simonBodyTriangles : visualSkin == ReferenceWenda3D.ClukrIndex ? clukrBodyTriangles : referenceBodyTriangles;
                bool referenceBodyCandidate = referenceBodyEligible && bodyVertices.Count + (positions.Count * 2 - 1) * JadeBodySides <= 65535;
                bool recoveringReference = referenceBodyFallback.Contains(snake.id);
                bool continuousReference = referenceBodyCandidate && CanSweepBody(positions, recoveringReference) &&
                    CanSweepReference(positions, appearance, recoveringReference);
                if (!referenceBodyCandidate || continuousReference) referenceBodyFallback.Remove(snake.id);
                else referenceBodyFallback.Add(snake.id);
                if (continuousJade) AddJadeBody(positions, appearance);
                if (continuousReference)
                {
                    AddBodySurface(positions, appearance, bodyVertices, bodyNormals, bodyTriangles, false, true);
                    if (!referenceBodySnapshots.TryGetValue(snake.id, out var snapshot))
                        referenceBodySnapshots[snake.id] = snapshot = new ReferenceBodySnapshot();
                    snapshot.segmented = false; snapshot.palette = color; snapshot.segments.Clear();
                    snapshot.positions.Clear(); snapshot.positions.AddRange(positions); snapshot.appearance = appearance;
                }
                else if (!referenceBodyEligible) referenceBodySnapshots.Remove(snake.id);
                int referenceBodyFirst = list.Count;
                // Segment rotation must use the current positions of both
                // neighbours, even when rendering from tail to head.
                for (int i = snake.segments.Count - 1; i >= 0; i--)
                {
                    Point p = snake.segments[i];
                    float taper = characterSprite != null ? .80f : i == 0 ? 1.65f : Mathf.Lerp(.72f, 1.40f, Mathf.Clamp01((snake.segments.Count - i) / 6f));
                    float fallbackPart = 1f;
                    if (characterSprite == null)
                    {
                        fallbackPart = i == 0 ? appearance.HeadScale : Mathf.Lerp(appearance.BodyWidth / .8f, appearance.BodyWidth / .8f * appearance.TailRatio,
                            (float)i / Mathf.Max(1, snake.segments.Count - 1));
                        list.Add(Matrix4x4.TRS(positions[i], Quaternion.identity, Vector3.one * (taper * fallbackPart)));
                    }
                    else if (StrengthBodyVisual && i > 0 && (!(continuousJade || continuousReference) || i == snake.segments.Count - 1))
                    {
                        // Overlapping, lit body segments give the path volume while
                        // retaining the actual simulation centres and tapered tail.
                        float progress = (float)i / Mathf.Max(1, snake.segments.Count - 1);
                        float width = appearance.BodyWidth * Mathf.Lerp(1f, appearance.TailRatio, progress);
                        Vector3 direction = positions[i - 1] - positions[i]; direction.y = 0;
                        Quaternion rotation = direction.sqrMagnitude > .0001f ? Quaternion.LookRotation(direction) : Quaternion.identity;
                        float neckWidth = Mathf.Lerp(1.28f, 1f, Mathf.Clamp01((i - 1f) / 3f));
                        Vector3 point = positions[i]; point.y = .30f + (point.y - .72f) * .5f;
                        float length = visualSkin == SkinCatalog.JadeSerpentIndex ? Mathf.Max(1.3f, width * 1.9f) : Mathf.Max(1.18f, width * 1.75f);
                        list.Add(Matrix4x4.TRS(point, rotation, new Vector3(width * 1.48f * neckWidth, width * .55f, length)));
                    }
                    if (StrengthBodyVisual && i < snake.strengthWeakSegments.Count && snake.strengthWeakSegments[i])
                    {
                        Vector3 point = positions[i];
                        // Fallback spheres also grow and taper. Place the cue
                        // above the actual drawn sphere, not its unscaled size.
                        float progress = (float)i / Mathf.Max(1, snake.segments.Count - 1);
                        float bodyWidth = appearance.BodyWidth * Mathf.Lerp(1f, appearance.TailRatio, progress);
                        // The jade continuous tube tapers its leading rings into
                        // the head, so its surface top there is correspondingly
                        // lower; keep the marker on the drawn surface rather than
                        // floating above the shrunken neck.
                        float jadeEntry = continuousJade ? Mathf.Lerp(.5f, 1f, Mathf.Clamp01(i / 3f)) : 1f;
                        float bodyTop = .30f + bodyWidth * (.275f * jadeEntry + (continuousReference ? .60f * ReferenceNeckBlend(i) : 0f));
                        point.y = characterSprite != null ? bodyTop + .20f : positions[i].y + taper * fallbackPart * .5f + .12f;
                        weakPoints.Add(Matrix4x4.TRS(point, Quaternion.identity, Vector3.one * .48f));
                        if (findFirstBite)
                        {
                            float dx = p.x - guideHead.x, dy = p.y - guideHead.y;
                            float distance = dx * dx + dy * dy;
                            // Keep the target cue outside the player's own
                            // collision marker and sprite at close contact.
                            bool previous = snake.id == firstBiteId && i == firstBiteSegment;
                            if (distance >= 4f && distance < guideMaxDistanceSquared && (previous || distance < guideDistance))
                            {
                                Vector3 guidePixel = view.WorldToScreenPoint(point + Vector3.up * .04f);
                                // Account for the full ring, not just its centre.
                                float guidePadding = guideScreenHeight * .45f / Mathf.Max(.01f, view.orthographicSize);
                                if (FirstBitePointOnScreen(guidePixel, guideSafeArea, guideScreenWidth, guideScreenHeight, previous, guidePadding) &&
                                    FirstBiteClearOfHud(guidePixel, FirstBiteHudBounds, guidePadding))
                                {
                                    if (previous)
                                    { previousGuideDistance = distance; previousGuidePoint = point; previousGuideFound = true; }
                                    if (distance < guideDistance)
                                    { guideDistance = distance; guidePoint = point; guideId = snake.id; guideSegment = i; guideFound = true; }
                                }
                            }
                        }
                    }
                    if (StrengthBodyVisual && i < snake.strengthThreatSegments.Count && snake.strengthThreatSegments[i])
                    {
                        // A cross gives the warning a distinct shape from the
                        // round edible-body markers, including in reduced mode.
                        Vector3 point = positions[i];
                        float progress = (float)i / Mathf.Max(1, snake.segments.Count - 1);
                        float bodyWidth = appearance.BodyWidth * Mathf.Lerp(1f, appearance.TailRatio, progress);
                        // The jade continuous tube tapers its leading rings into
                        // the head, so its surface top there is correspondingly
                        // lower; keep the marker on the drawn surface rather than
                        // floating above the shrunken neck.
                        float jadeEntry = continuousJade ? Mathf.Lerp(.5f, 1f, Mathf.Clamp01(i / 3f)) : 1f;
                        float bodyTop = .30f + bodyWidth * (.275f * jadeEntry + (continuousReference ? .60f * ReferenceNeckBlend(i) : 0f));
                        point.y = characterSprite != null ? bodyTop + .25f : positions[i].y + taper * fallbackPart * .5f + .20f;
                        Vector3 size = new Vector3(1.25f, .18f, .28f);
                        threatMarks.Add(Matrix4x4.TRS(point, Quaternion.Euler(0, 45, 0), size));
                        threatMarks.Add(Matrix4x4.TRS(point, Quaternion.Euler(0, -45, 0), size));
                    }
                    if (characterSprite == null && snake.id == playerId && i > 0 && i % (SelectedSkin == 1 ? 3 : 2) == 0)
                    {
                        float scale = SelectedSkin == 2 ? .45f : .35f;
                        scales.Add(Matrix4x4.TRS(positions[i] + Vector3.up * .53f, Quaternion.identity, new Vector3(scale, .17f, scale)));
                    }
                }
                if (StrengthBodyVisual && BiteGuardVisual && snake.id == playerId && state.phase == "running" && positions.Count >= 2)
                {
                    // A cyan diamond follows the visible tail; it is a status cue,
                    // not a collision outline or an indication of invulnerability.
                    Vector3 tail = positions[positions.Count - 1];
                    Vector3 axis = positions[positions.Count - 2] - tail; axis.y = 0f;
                    if (axis.sqrMagnitude < .0001f) axis = Vector3.right; else axis.Normalize();
                    Vector3 guardSide = new Vector3(-axis.z, 0f, axis.x);
                    tail.y = .55f;
                    float pulse = ReducedEffects ? 1f : 1f + .08f * Mathf.Sin(visualClock.Time * 5f);
                    biteGuardMarker.enabled = true;
                    biteGuardMarker.SetPosition(0, tail + axis * (.95f * pulse));
                    biteGuardMarker.SetPosition(1, tail + guardSide * (.68f * pulse));
                    biteGuardMarker.SetPosition(2, tail - axis * (.95f * pulse));
                    biteGuardMarker.SetPosition(3, tail - guardSide * (.68f * pulse));
                }
                if (characterSprite == null && StrengthBodyVisual && snake.id == playerId && OpeningBoostVisual)
                    DrawFallbackOpeningBoost(positions, appearance);
                for (int i = 1; i < positions.Count; i++)
                {
                    Vector3 delta = positions[i - 1] - positions[i];
                    if (delta.sqrMagnitude < .0001f) continue;
                    float diameter = characterSprite != null ? .80f : Mathf.Lerp(.70f, 1.27f, Mathf.Clamp01((positions.Count - i) / 6f));
                    if (characterSprite == null)
                    {
                        float part = Mathf.Lerp(appearance.BodyWidth / .8f, appearance.BodyWidth / .8f * appearance.TailRatio,
                            (float)i / Mathf.Max(1, positions.Count - 1));
                        links[color].Add(Matrix4x4.TRS((positions[i - 1] + positions[i]) * .5f, Quaternion.FromToRotation(Vector3.up, delta), new Vector3(diameter * part, delta.magnitude * .5f, diameter * part)));
                    }
                    else if (StrengthBodyVisual && !(continuousJade || continuousReference))
                    {
                        // A shallow lit bridge joins the actual segment centres,
                        // including the neck between the head and the first segment.
                        delta.y = 0f;
                        if (delta.sqrMagnitude < .0001f) continue;
                        float progress = (i - .5f) / Mathf.Max(1, positions.Count - 1);
                        float width = appearance.BodyWidth * Mathf.Lerp(1f, appearance.TailRatio, progress);
                        float neckWidth = Mathf.Lerp(1.28f, 1f, Mathf.Clamp01((i - .5f) / 3f));
                        Vector3 midpoint = (positions[i - 1] + positions[i]) * .5f;
                        midpoint.y = .30f + (midpoint.y - .72f) * .5f;
                        Quaternion along = Quaternion.LookRotation(delta);
                        // Give the head-to-neck join more overlap, then taper it
                        // into the existing body without changing collision geometry.
                        float neckBlend = Mathf.Clamp01((i - 1f) / 4f);
                        // The body ellipsoids use 1.48 lateral and .55 height, so
                        // the bridge must envelope both to keep the union reading
                        // as one tube instead of separately lit beads. Constants
                        // stay visual-only; collision and centres are unchanged.
                        float bridgeWidth = Mathf.Lerp(1.53f, 1.49f, neckBlend);
                        float bridgeHeight = Mathf.Lerp(.585f, .565f, neckBlend);
                        list.Add(Matrix4x4.TRS(midpoint, along, new Vector3(width * bridgeWidth * neckWidth, width * bridgeHeight, delta.magnitude + width * .55f)));
                    }
                }
                if (referenceBodyEligible && !continuousReference)
                {
                    if (!referenceBodySnapshots.TryGetValue(snake.id, out var snapshot))
                        referenceBodySnapshots[snake.id] = snapshot = new ReferenceBodySnapshot();
                    snapshot.segmented = true; snapshot.palette = color; snapshot.positions.Clear(); snapshot.segments.Clear();
                    for (int i = referenceBodyFirst; i < list.Count; i++) snapshot.segments.Add(list[i]);
                }
                Vector3 forward = new Vector3(Mathf.Cos(snake.angle), 0, Mathf.Sin(snake.angle));
                Vector3 side = new Vector3(-forward.z, 0, forward.x);
                Vector3 center = positions[0];
                Point actualHead = snake.segments[0];
                Vector3 collisionCenter = new Vector3(actualHead.x, .20f, actualHead.y);
                if (snake.id != playerId) DrawOpponentMarker(snake.id, collisionCenter, Palette[color]);
                if (snake.shield > 0) DrawProtectionMarker(snake.id, collisionCenter, snake.shield);
                if (snake.boss && snake.bossWindup > 0)
                {
                    Vector3 aim = new Vector3(snake.bossAim.x, 0, snake.bossAim.y);
                    bossWarning.enabled = true; bossWarning.SetPosition(0, center + Vector3.down * .42f);
                    bossWarning.SetPosition(1, center + aim * 10f + Vector3.down * .42f);
                    bossWarning.widthMultiplier = ReducedEffects ? .18f : .14f + .08f * (.5f + .5f * Mathf.Sin(visualClock.Time * 12f));
                }
                if (characterSprite != null)
                {
                    DrawCharacterTrail(snake.id, positions, Palette[color], StrengthBodyVisual ? 1 : 2, appearance, StrengthBodyVisual && snake.boosting, snake.id == playerId && OpeningBoostVisual);
                    if (!characters.TryGetValue(snake.id, out var character) || character == null)
                    {
                        var item = new GameObject("Full character " + snake.id); item.transform.SetParent(runtimeRoot, false);
                        character = item.AddComponent<SpriteRenderer>(); character.sortingOrder = 10;
                        characters[snake.id] = character;
                    }
                    eliminations.ObserveAlive(snake.id); exitPoses.Remove(snake.id); referenceExitPoses.Remove(snake.id);
                    // Keep the controlled character recognizable when sprites overlap.
                    // Re-evaluate every frame because online player identity can change.
                    character.sortingOrder = snake.id == playerId ? 20 : 10;
                    Sprite layerBody = null, layerHead = null;
                    bool layered = SkinVisual.TryReferenceLayers(visualSkin, out layerBody, out layerHead, out float neckY);
                    character.sprite = layered ? layerBody : characterSprite; character.color = Color.white; character.enabled = true;
                    referenceHeads.TryGetValue(snake.id, out var referenceHead);
                    if (layered && referenceHead == null)
                    {
                        var pivot = new GameObject("Reference head pivot"); pivot.transform.SetParent(character.transform, false);
                        pivot.transform.localPosition = new Vector3(0, -.32f, 0);
                        var headLayer = new GameObject("Reference head"); headLayer.transform.SetParent(pivot.transform, false);
                        headLayer.transform.localPosition = new Vector3(0, .32f, 0);
                        referenceHeads[snake.id] = referenceHead = headLayer.AddComponent<SpriteRenderer>();
                    }
                    if (referenceHead != null)
                    {
                        referenceHead.sprite = layered ? layerHead : null; referenceHead.enabled = layered; referenceHead.sortingOrder = character.sortingOrder + 1;
                        if (layered) { referenceHead.transform.parent.localPosition = new Vector3(0, neckY, 0); referenceHead.transform.localPosition = new Vector3(0, -neckY, 0); }
                    }
                    if (!characterMotions.TryGetValue(snake.id, out var motion))
                        characterMotions[snake.id] = motion = new CharacterMotion();
                    motion.Update(state.tick, snake.angle, snake.boosting, Time.deltaTime, ReducedEffects,
                        !MotionPaused && state.phase == "running");
                    float characterScale = 1.35f * motion.Scale * appearance.HeadScale;
                    var reaction = new StrengthReactionPose(1, 1, 0);
                    if (StrengthBodyVisual && state.phase == "running")
                    {
                        if (!strengthReactions.TryGetValue(snake.id, out var reactionCursor))
                            strengthReactions[snake.id] = reactionCursor = new StrengthReactionCursor();
                        reaction = reactionCursor.Observe(state.tick, snake.strengthAttackTick, snake.strengthDamageTick,
                            visualClock.Time, MotionPaused, ReducedEffects);
                    }
                    bool original = OriginalIdleMotion.TrySample(visualSkin, visualClock.Time + snake.color * .31f, ReducedEffects, out var idle);
                    float bob = original ? idle.Lift : ReducedEffects ? 0 : .06f * Mathf.Sin(visualClock.Time * 4f + snake.color);
                    float idleX = original ? idle.ScaleX : 1f, idleY = original ? idle.ScaleY : 1f;
                    // Overlap the lower silhouette with the neck while keeping
                    // the gameplay collision centre unchanged. The portrait is a
                    // screen-upright billboard (face at the top, neck below) that
                    // cannot turn with the path, while the body always trails
                    // behind the head. Placing the portrait on the leading side of
                    // the on-screen travel direction (same distance, so no pop)
                    // keeps the trailing body attaching at the back of the head
                    // instead of crossing the face when moving down-screen.
                    // Straight up-screen travel projects to the same straight-up
                    // offset, so that framing is unchanged.
                    bool plainPortrait = !layered && visualSkin != SkinCatalog.JadeSerpentIndex &&
                        !(Reference3DPreview && ReferenceWenda3D.Supports(visualSkin));
                    portraitMirror.TryGetValue(snake.id, out bool wasMirrored);
                    PortraitFraming(plainPortrait, forward, view.transform.right, view.transform.up, wasMirrored,
                        out var anchorDir, out bool flipX);
                    portraitMirror[snake.id] = flipX;
                    character.transform.position = center + anchorDir * (1.60f * characterScale * reaction.ScaleY * idleY) + view.transform.up * bob;
                    character.transform.rotation = view.transform.rotation * Quaternion.Euler(0, 0, -forward.x * 4f + motion.LeanDegrees + (original ? idle.Tilt : 0));
                    character.transform.localScale = new Vector3(characterScale * reaction.ScaleX * idleX, characterScale * reaction.ScaleY * idleY, characterScale);
                    character.flipX = flipX;
                    if (visualSkin == SkinCatalog.JadeSerpentIndex)
                    {
                        // The top-down snake art is centred on the collision
                        // head and turns with its actual direction of travel.
                        float snakeScale = .90f * motion.Scale * appearance.HeadScale;
                        character.transform.position = center + view.transform.up * bob;
                        float heading = -Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                        character.transform.rotation = view.transform.rotation * Quaternion.Euler(0f, 0f, heading);
                        character.transform.localScale = new Vector3(snakeScale * reaction.ScaleX, snakeScale * reaction.ScaleY, snakeScale);
                    }
                    if (Reference3DPreview && ReferenceWenda3D.Supports(visualSkin))
                    {
                        if (referenceModels.TryGetValue(snake.id, out var model) && model != null && model.SkinIndex != visualSkin)
                        {
                            model.gameObject.SetActive(false);
                            if (Application.isPlaying) Destroy(model.gameObject); else DestroyImmediate(model.gameObject);
                            model = null;
                        }
                        if (model == null)
                        {
                            var modelObject = new GameObject("Reference 3D preview " + snake.id);
                            modelObject.transform.SetParent(runtimeRoot, false);
                            model = modelObject.AddComponent<ReferenceWenda3D>(); model.Initialize(visualSkin);
                            referenceModels[snake.id] = model;
                        }
                        model.Show(center, characterScale, snake.angle, visualClock.Time, ReducedEffects, reaction.ScaleX, reaction.ScaleY, reaction.DamageTint,
                            positions.Count > 1 ? positions[1] - positions[0] : Vector3.zero);
                        visibleReferenceModels.Add(snake.id);
                        character.enabled = false;
                        if (referenceHead != null) referenceHead.enabled = false;
                    }
                    if (reaction.DamageTint > 0) character.color = Color.Lerp(Color.white, new Color(1f, .55f, .50f), reaction.DamageTint);
                    if (layered && referenceHead != null)
                    {
                        referenceHead.color = character.color;
                        float headTurn = ReducedEffects ? 0f : Mathf.Clamp(-motion.LeanDegrees * .45f + Mathf.Sin(visualClock.Time * 2.4f + snake.color) * 2f, -5f, 5f);
                        referenceHead.transform.parent.localRotation = Quaternion.Euler(0, 0, headTurn);
                    }
                }
                if (snake.id == playerId)
                {
                    int shape = Mathf.Clamp(SelectedSkin, 0, SkinPalette.Length - 1);
                    if (characterSprite != null) { }
                    else if (shape == 5)
                    {
                        for (int i = -2; i <= 2; i++)
                            horns[color].Add(Matrix4x4.TRS(center + side * (i * .18f) + Vector3.up * .62f,
                                Quaternion.Euler(0, 0, -i * 10f), new Vector3(.27f, .48f + (2 - Mathf.Abs(i)) * .08f, .27f)));
                    }
                    else
                        for (int sign = -1; sign <= 1; sign += 2)
                            horns[color].Add(Matrix4x4.TRS(center + side * (.48f * sign) + Vector3.up * .54f,
                                Quaternion.Euler(0, 0, sign * 15f), new Vector3(.31f, shape == 4 ? .85f : .55f, .28f)));
                    if (state.tick < lastTick) { lastKills = snake.kills; burstStarted = -10f; }
                    if (lastTick >= 0 && snake.kills > lastKills) { burstStarted = visualClock.Time; burstPosition = center; }
                    if (snake.rebound > 0 && previousRebound <= 0) { reboundStarted = visualClock.Time; reboundPosition = center; }
                    previousRebound = snake.rebound;
                    lastKills = snake.kills; lastTick = state.tick;
                }
                for (int sign = -1; characterSprite == null && sign <= 1; sign += 2)
                {
                    Vector3 eye = center + forward * .52f + side * (.37f * sign) + Vector3.up * .37f;
                    eyes.Add(Matrix4x4.TRS(eye, Quaternion.identity, Vector3.one * .38f));
                    pupils.Add(Matrix4x4.TRS(eye + forward * .14f + Vector3.up * .06f, Quaternion.identity, Vector3.one * .18f));
                }
                if (snake.id == playerId)
                {
                    if (!ReducedEffects && positions.Count >= 2)
                    {
                        Vector3 tail = positions[positions.Count - 1];
                        Vector3 back = (tail - positions[positions.Count - 2]).normalized;
                        for (int i = 1; i <= 5; i++)
                        {
                            float size = .29f * (1f - i / 6f) * (1f + .12f * Mathf.Sin(visualClock.Time * 4f + i));
                            Vector3 glow = tail + back * (i * .35f) + Vector3.up * (.12f + .04f * Mathf.Sin(visualClock.Time * 3f + i));
                            trail.Add(Matrix4x4.TRS(glow, Quaternion.identity, Vector3.one * size));
                        }
                    }
                    Point danger = default;
                    bool hasDanger = LegacyDangerWarning && (DangerProbe.Find(state, playerId, out danger) || DangerProbe.FindBeforeProtectionEnds(state, playerId, out danger));
                    if (!hasDanger && StrengthBodyVisual && !MotionPaused && state.phase == "running" && !string.IsNullOrEmpty(state.strengthHeadThreat))
                    {
                        foreach (var threat in state.snakes)
                            if (threat.id == state.strengthHeadThreat && threat.alive && threat.shield <= 0 && threat.segments.Count > 0)
                            { danger = threat.segments[0]; hasDanger = true; break; }
                    }
                    if (hasDanger)
                    {
                        Point offset = danger - snake.segments[0];
                        if (offset.Length > .01f)
                        {
                            Vector3 toward = new Vector3(offset.x, 0, offset.y).normalized;
                            Vector3 across = new Vector3(-toward.z, 0, toward.x);
                            Vector3 tip = center + toward * 2.3f + Vector3.down * .43f;
                            bool strengthThreat = StrengthBodyVisual && !LegacyDangerWarning;
                            // In strength mode this cue warns about a real
                            // dangerous head and must remain visible over art.
                            dangerArrow.sharedMaterial = strengthThreat && damageImpactMaterial != null ? damageImpactMaterial : trailLineMaterial;
                            dangerArrow.widthMultiplier = strengthThreat ? .25f : .18f;
                            dangerArrow.startColor = dangerArrow.endColor = strengthThreat
                                ? new Color(1f, .36f, .20f, 1f) : new Color(1f, .68f, .28f, 1f);
                            dangerArrow.enabled = true;
                            dangerArrow.SetPosition(0, tip - toward * .55f + across * .38f);
                            dangerArrow.SetPosition(1, tip);
                            dangerArrow.SetPosition(2, tip - toward * .55f - across * .38f);
                        }
                    }
                    marker.enabled = true;
                    directionArrow.enabled = true;
                    Vector3 arrowTip = center + forward * 1.8f + Vector3.down * .45f;
                    directionArrow.SetPosition(0, arrowTip - forward * .65f + side * .45f);
                    directionArrow.SetPosition(1, arrowTip);
                    directionArrow.SetPosition(2, arrowTip - forward * .65f - side * .45f);
                    marker.widthMultiplier = snake.rebound > 0 ? .18f : .08f;
                    for (int i = 0; i < marker.positionCount; i++)
                    {
                        float angle = i * Mathf.PI * 2 / marker.positionCount;
                        marker.SetPosition(i, collisionCenter + new Vector3(Mathf.Cos(angle) * Arena.CollisionRadius, 0, Mathf.Sin(angle) * Arena.CollisionRadius));
                    }
                }
            }
            firstBiteRing.enabled = guideFound;
            if (guideFound)
            {
                // A small distance margin avoids oscillating between adjacent
                // body segments or opponents as they move at similar distance.
                if (previousGuideFound && previousGuideDistance <= guideDistance * 1.21f + .25f)
                { guidePoint = previousGuidePoint; guideId = firstBiteId; guideSegment = firstBiteSegment; }
                firstBiteId = guideId; firstBiteSegment = guideSegment;
                float radius = ReducedEffects ? .75f : .75f + .10f * Mathf.Sin(visualClock.Time * 5f);
                firstBiteRing.widthMultiplier = .10f;
                PlaceRing(firstBiteRing, guidePoint + Vector3.up * .04f, radius);
            }
            else { firstBiteId = ""; firstBiteSegment = -1; }
            if (!ReferenceEquals(strengthImpactSource, state))
            {
                strengthImpactSource = state; seenStrengthAttackTick = seenStrengthDamageTick = seenStrengthLevelTick = -1;
                seenStrengthFruitTick = -1; strengthFruitStarted = -10f;
                strengthAttackStarted = strengthDamageStarted = strengthLevelStarted = -10f;
                strengthAttackStreak = false;
                additionalDamageCount = 0;
            }
            if (StrengthBodyVisual && !MotionPaused)
            {
                if (state.strengthFruitTick >= 0 && state.strengthFruitTick != seenStrengthFruitTick &&
                    state.tick >= state.strengthFruitTick && state.tick - state.strengthFruitTick <= 3)
                {
                    seenStrengthFruitTick = state.strengthFruitTick; strengthFruitStarted = visualClock.Time; strengthFruitPoint = state.strengthFruitPoint;
                    additionalFruitCount = Mathf.Min(additionalFruitPoints.Length, Mathf.Max(0, state.strengthFruitPoints.Count - 1));
                    for (int i = 0; i < additionalFruitCount; i++)
                    {
                        additionalFruitPoints[i] = state.strengthFruitPoints[i];
                        if (additionalFruitRings[i] == null)
                            additionalFruitRings[i] = MakeEffectRing("Strength fruit pickup " + (i + 2), new Color(.72f, 1f, .69f, 1f));
                    }
                }
                if (state.strengthLevelUpTick >= 0 && state.strengthLevelUpTick != seenStrengthLevelTick &&
                    state.tick >= state.strengthLevelUpTick && state.tick - state.strengthLevelUpTick <= 3)
                { seenStrengthLevelTick = state.strengthLevelUpTick; strengthLevelStarted = visualClock.Time; }
                if (state.strengthAttackTick >= 0 && state.strengthAttackTick != seenStrengthAttackTick &&
                    state.tick >= state.strengthAttackTick && state.tick - state.strengthAttackTick <= 3)
                {
                    seenStrengthAttackTick = state.strengthAttackTick; strengthAttackStarted = visualClock.Time;
                    strengthAttackPoint = state.strengthAttackPoint;
                    strengthAttackStreak = BiteStreakAttackTick == state.strengthAttackTick;
                }
                if (state.strengthDamageTick >= 0 && state.strengthDamageTick != seenStrengthDamageTick &&
                    state.tick >= state.strengthDamageTick && state.tick - state.strengthDamageTick <= 3)
                {
                    seenStrengthDamageTick = state.strengthDamageTick; strengthDamageStarted = visualClock.Time;
                    strengthDamagePoint = state.strengthDamagePoint;
                    additionalDamageCount = System.Math.Min(additionalDamagePoints.Length, System.Math.Max(0, state.strengthDamagePoints.Count - 1));
                    for (int i = 0; i < additionalDamageCount; i++)
                    {
                        additionalDamagePoints[i] = state.strengthDamagePoints[i + 1];
                        if (additionalDamageRings[i] == null)
                        {
                            additionalDamageRings[i] = MakeEffectRing("Strength damage impact " + (i + 2), new Color(1f, .32f, .25f, 1f));
                            if (damageImpactMaterial != null) additionalDamageRings[i].sharedMaterial = damageImpactMaterial;
                        }
                    }
                }
            }
            else if (StrengthBodyVisual && MotionPaused)
            {
                // Do not replay a newly observed event after suspension.
                if (state.strengthLevelUpTick >= 0) seenStrengthLevelTick = state.strengthLevelUpTick;
                if (state.strengthAttackTick >= 0) seenStrengthAttackTick = state.strengthAttackTick;
                if (state.strengthDamageTick >= 0) seenStrengthDamageTick = state.strengthDamageTick;
                if (state.strengthFruitTick >= 0) seenStrengthFruitTick = state.strengthFruitTick;
            }
            float fruitAge = visualClock.Time - strengthFruitStarted;
            strengthFruitRing.enabled = StrengthBodyVisual && state.phase == "running" && fruitAge >= 0f && fruitAge < .45f;
            if (strengthFruitRing.enabled)
            {
                float progress = fruitAge / .45f;
                var center = new Vector3(strengthFruitPoint.x, .36f, strengthFruitPoint.y);
                PlaceRing(strengthFruitRing, center, ReducedEffects ? .6f : Mathf.Lerp(.35f, 1.2f, progress));
                strengthFruitRing.widthMultiplier = ReducedEffects ? .13f : .16f * (1f - progress);
                if (!ReducedEffects) AddFruitSparks(center, progress);
            }
            for (int i = 0; i < additionalFruitRings.Length; i++)
            {
                var ring = additionalFruitRings[i];
                if (ring == null) continue;
                ring.enabled = strengthFruitRing.enabled && i < additionalFruitCount;
                if (!ring.enabled) continue;
                float progress = fruitAge / .45f;
                var center = new Vector3(additionalFruitPoints[i].x, .36f, additionalFruitPoints[i].y);
                PlaceRing(ring, center, ReducedEffects ? .6f : Mathf.Lerp(.35f, 1.2f, progress));
                ring.widthMultiplier = ReducedEffects ? .13f : .16f * (1f - progress);
                if (!ReducedEffects) AddFruitSparks(center, progress);
            }
            SnakeState levelPlayer = null;
            foreach (var candidate in state.snakes)
                if (candidate.id == playerId && candidate.alive && candidate.segments.Count > 0) { levelPlayer = candidate; break; }
            float levelAge = visualClock.Time - strengthLevelStarted;
            strengthLevelRing.enabled = StrengthBodyVisual && state.phase == "running" && levelPlayer != null && levelAge >= 0f && levelAge < .8f;
            if (strengthLevelRing.enabled)
            {
                Point head = levelPlayer.segments[0];
                float progress = levelAge / .8f;
                PlaceRing(strengthLevelRing, new Vector3(head.x, .34f, head.y), ReducedEffects ? 1.3f : Mathf.Lerp(1.1f, 2.1f, progress));
                strengthLevelRing.widthMultiplier = ReducedEffects ? .16f : .20f * (1f - progress);
                if (!ReducedEffects)
                {
                    // Reuse the existing pickup spark batch; no new objects or
                    // draw call, and only a real player level-up starts it.
                    for (int i = 0; i < 6; i++)
                    {
                        float angle = i * Mathf.PI / 3f + progress * .7f;
                        float radius = .7f + 1.1f * progress;
                        Vector3 point = new Vector3(head.x + Mathf.Cos(angle) * radius, .55f + 2f * progress,
                            head.y + Mathf.Sin(angle) * radius);
                        sparks.Add(Matrix4x4.TRS(point, Quaternion.identity, Vector3.one * (.20f * (1f - progress))));
                    }
                }
            }
            DrawStrengthImpact(strengthAttackRing, strengthAttackPoint, strengthAttackStarted, streak: strengthAttackStreak);
            DrawStrengthImpact(strengthDamageRing, strengthDamagePoint, strengthDamageStarted, true);
            for (int i = 0; i < additionalDamageRings.Length; i++)
            {
                if (additionalDamageRings[i] == null) continue;
                if (i < additionalDamageCount) DrawStrengthImpact(additionalDamageRings[i], additionalDamagePoints[i], strengthDamageStarted, true);
                else additionalDamageRings[i].enabled = false;
            }
            float reboundAge = visualClock.Time - reboundStarted;
            reboundRipple.enabled = !ReducedEffects && reboundAge >= 0f && reboundAge < .5f;
            if (reboundRipple.enabled)
            {
                PlaceRing(reboundRipple, new Vector3(reboundPosition.x, .27f, reboundPosition.z), Mathf.Lerp(.45f, 1.7f, reboundAge / .5f));
                reboundRipple.widthMultiplier = .12f * (1f - reboundAge / .5f);
            }
            float burstAge = visualClock.Time - burstStarted;
            if (!ReducedEffects && burstAge >= 0 && burstAge < .8f)
            {
                float progress = burstAge / .8f;
                for (int i = 0; i < 16; i++)
                {
                    float angle = i * Mathf.PI * 2 / 16f + progress;
                    Vector3 point = burstPosition + new Vector3(Mathf.Cos(angle) * progress * 3f, .5f + Mathf.Sin(progress * Mathf.PI) * 1.3f, Mathf.Sin(angle) * progress * 3f);
                    sparks.Add(Matrix4x4.TRS(point, Quaternion.identity, Vector3.one * (.28f * (1f - progress))));
                }
            }
            strengthPickupPendingRing.enabled = state.strengthPickupPending && !state.strengthPickupVisible;
            if (strengthPickupPendingRing.enabled)
            {
                Point point = state.strengthPickupPosition;
                float pulse = ReducedEffects ? 1f : .90f + .12f * Mathf.Sin(visualClock.Time * 5f);
                PlaceRing(strengthPickupPendingRing, new Vector3(point.x, .32f, point.y), pulse);
                strengthPickupPendingRing.widthMultiplier = .14f;
            }
            if (starObject != null)
            {
                starObject.SetActive(state.starVisible || state.strengthPickupVisible);
                if (state.starVisible || state.strengthPickupVisible)
                {
                    Point item = state.strengthPickupVisible ? state.strengthPickupPosition : state.starPosition;
                    starObject.transform.position = new Vector3(item.x, 1.5f + (ReducedEffects ? 0f : .2f * Mathf.Sin(visualClock.Time * 3)), item.y);
                    starObject.transform.localScale = Vector3.one * (1.2f + (ReducedEffects ? 0f : .15f * Mathf.Sin(visualClock.Time * 4)));
                }
            }
            int shownRecoveryFruit = 0, shownOpeningFruit = 0;
            foreach (var fruit in state.fruits)
            {
                Point p = fruit.position;
                float pulse = ReducedEffects ? .65f : .65f + .08f * Mathf.Sin(visualClock.Time * 2.4f + p.x + p.y);
                fruits[Mathf.Abs(fruit.color % fruits.Length)].Add(Matrix4x4.TRS(new Vector3(p.x, FruitHeight, p.y), Quaternion.identity, Vector3.one * pulse));
                if (StrengthBodyVisual && fruit.openingAttracted && !fruit.recoverySupply && shownOpeningFruit < openingFruitRings.Length)
                {
                    var ring = openingFruitRings[shownOpeningFruit++];
                    ring.enabled = true; ring.widthMultiplier = .09f;
                    PlaceRing(ring, new Vector3(p.x, .34f, p.y), ReducedEffects ? .62f : .62f + .05f * Mathf.Sin(visualClock.Time * 5f));
                }
                if (StrengthBodyVisual && fruit.recoverySupply && shownRecoveryFruit < recoverySupplyRings.Length)
                {
                    var ring = recoverySupplyRings[shownRecoveryFruit++];
                    ring.enabled = true; ring.widthMultiplier = .14f;
                    float radius = ReducedEffects ? .85f : .85f + .10f * Mathf.Sin(visualClock.Time * 4f);
                    PlaceRing(ring, new Vector3(p.x, .32f, p.y), radius);
                }
            }
            for (int i = shownRecoveryFruit; i < recoverySupplyRings.Length; i++) recoverySupplyRings[i].enabled = false;
            for (int i = shownOpeningFruit; i < openingFruitRings.Length; i++) openingFruitRings[i].enabled = false;
            foreach (var pair in referenceModels)
                if (pair.Value != null && !visibleReferenceModels.Contains(pair.Key)) pair.Value.gameObject.SetActive(false);
            if (ambientVisible) Graphics.DrawMesh(ambientMesh, Matrix4x4.identity, ambientMaterial, 0, null, 0, null, false, false);
            DrawJadeBody();
            DrawReferenceBody();
            DrawRaddyBody();
            DrawOrenBody();
            DrawPinkiBody();
            DrawGrayBody();
            DrawSimonBody();
            DrawClukrBody();
            for (int i = 0; i < bodies.Length; i++) { DrawBatch(links[i], bodyMaterials[i], cylinder); DrawBatch(bodies[i], bodyMaterials[i], sphere); DrawBatch(horns[i], bodyMaterials[i], cone); }
            for (int i = 0; i < fruits.Length; i++) DrawBatch(fruits[i], fruitMaterials[i]);
            scaleMaterial.color = Color.Lerp(Palette[SkinPalette[Mathf.Clamp(SelectedSkin, 0, SkinPalette.Length - 1)]], Color.white, .65f);
            scaleMaterial.SetColor("_EmissionColor", scaleMaterial.color * .18f);
            DrawBatch(scales, scaleMaterial); DrawBatch(jadeScales, jadeScaleMaterial); DrawBatch(weakPoints, weakPointMaterial); DrawBatch(threatMarks, threatMaterial); DrawBatch(trail, scaleMaterial); DrawBatch(trailPulses, trailPulseMaterial); DrawBatch(sparks, fruitMaterials[0]); DrawBatch(eyes, eyeMaterial); DrawBatch(pupils, pupilMaterial);
        }

        private void DrawStrengthImpact(LineRenderer ring, Point point, float started, bool damage = false, bool streak = false)
        {
            float age = visualClock.Time - started;
            ring.enabled = StrengthBodyVisual && age >= 0f && age < .45f;
            if (!ring.enabled) return;
            float progress = age / .45f;
            float initial = damage ? .85f : streak ? .55f : .35f;
            float outer = streak && !damage ? 2f : 1.5f;
            PlaceRing(ring, new Vector3(point.x, .32f, point.y), ReducedEffects ? .85f : Mathf.Lerp(initial, outer, progress));
            ring.widthMultiplier = ReducedEffects ? .16f : (streak && !damage ? .26f : .20f) * (1f - progress);
        }

        // Small ground inlays form a single dynamic mesh. They are visual
        // only, stay below fruit and never use the game random generator.
        private void CreateAmbientMesh()
        {
            ambientVertices = new Vector3[AmbientCount * 8];
            var normals = new Vector3[ambientVertices.Length];
            var triangles = new int[AmbientCount * 12];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            for (int i = 0; i < AmbientCount * 2; i++)
            {
                int v = i * 4, t = i * 6;
                triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2;
                triangles[t + 3] = v; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
            }
            ambientMesh = new Mesh { name = "Ambient floor glints" };
            ambientMesh.MarkDynamic(); ambientMesh.vertices = ambientVertices; ambientMesh.normals = normals;
            ambientMesh.triangles = triangles;
            ambientMesh.bounds = new Bounds(Vector3.zero, new Vector3(Arena.WorldHalfSize * 2 + 4, 4, Arena.WorldHalfSize * 2 + 4));
        }

        private void BuildAmbient(SnakeState focus)
        {
            ambientVisible = !ReducedEffects && ambientMesh != null && focus != null && focus.segments.Count > 0;
            if (!ambientVisible) return;
            const float spacing = 8f, height = .045f;
            int centerX = Mathf.FloorToInt(focus.segments[0].x / spacing), centerZ = Mathf.FloorToInt(focus.segments[0].y / spacing);
            int index = 0;
            for (int z = -3; z <= 3; z++) for (int x = -3; x <= 3; x++, index++)
            {
                int gx = centerX + x, gz = centerZ + z;
                uint hash = unchecked((uint)(gx * 73856093) ^ (uint)(gz * 19349663));
                float px = gx * spacing + ((hash & 255) / 255f - .5f) * 3f;
                float pz = gz * spacing + (((hash >> 8) & 255) / 255f - .5f) * 3f;
                float phase = ((hash >> 16) & 255) / 255f * Mathf.PI * 2f;
                float size = .16f + .09f * (.5f + .5f * Mathf.Sin(visualClock.Time * .9f + phase));
                if (Mathf.Abs(px) >= Arena.WorldHalfSize || Mathf.Abs(pz) >= Arena.WorldHalfSize) size = 0;
                AmbientQuad(index * 8, px, pz, size, size * .13f, height);
                AmbientQuad(index * 8 + 4, px, pz, size * .13f, size, height);
            }
            ambientMesh.vertices = ambientVertices;
        }

        private void AmbientQuad(int i, float x, float z, float halfX, float halfZ, float y)
        {
            ambientVertices[i] = new Vector3(x - halfX, y, z - halfZ);
            ambientVertices[i + 1] = new Vector3(x - halfX, y, z + halfZ);
            ambientVertices[i + 2] = new Vector3(x + halfX, y, z + halfZ);
            ambientVertices[i + 3] = new Vector3(x + halfX, y, z - halfZ);
        }

        // Thin scanline bands leave the original path and characters readable.
        // They are derived from the resolved polygon and never affect rules.
        private void BuildCaptureSweep(List<Point> polygon, bool captured)
        {
            sweepVertices.Clear(); sweepTriangles.Clear(); sweepColors.Clear(); sweepRows.Clear();
            captureSweepMesh.Clear();
            if (!captured || polygon == null || polygon.Count < 3) return;
            float bottom = polygon[0].y, top = bottom;
            foreach (var point in polygon) { bottom = Mathf.Min(bottom, point.y); top = Mathf.Max(top, point.y); }
            if (top - bottom < .001f) return;
            const int bands = 32;
            float step = (top - bottom) / bands;
            float halfWidth = Mathf.Min(.035f, step * .2f);
            for (int row = 0; row < bands; row++)
            {
                float z = bottom + (row + .5f) * step;
                CaptureGeometry.Scanline(polygon, z, sweepIntersections);
                for (int i = 0; i + 1 < sweepIntersections.Count; i += 2)
                {
                    float left = sweepIntersections[i], right = sweepIntersections[i + 1];
                    if (right - left < .001f) continue;
                    int start = sweepVertices.Count;
                    sweepVertices.Add(new Vector3(left, .025f, z - halfWidth));
                    sweepVertices.Add(new Vector3(left, .025f, z + halfWidth));
                    sweepVertices.Add(new Vector3(right, .025f, z + halfWidth));
                    sweepVertices.Add(new Vector3(right, .025f, z - halfWidth));
                    sweepTriangles.Add(start); sweepTriangles.Add(start + 1); sweepTriangles.Add(start + 2);
                    sweepTriangles.Add(start); sweepTriangles.Add(start + 2); sweepTriangles.Add(start + 3);
                    for (int v = 0; v < 4; v++) { sweepRows.Add((row + .5f) / bands); sweepColors.Add(new Color32(captureSweepColor.r, captureSweepColor.g, captureSweepColor.b, 0)); }
                }
            }
            captureSweepMesh.SetVertices(sweepVertices); captureSweepMesh.SetTriangles(sweepTriangles, 0);
            captureSweepMesh.SetColors(sweepColors); captureSweepMesh.RecalculateBounds();
        }

        private void UpdateCaptureSweep(float progress)
        {
            float wave = Mathf.Lerp(-.22f, 1.22f, progress);
            for (int i = 0; i < sweepRows.Count; i++)
            {
                float intensity = Mathf.Clamp01(1f - Mathf.Abs(sweepRows[i] - wave) / .24f);
                sweepColors[i] = new Color32(captureSweepColor.r, captureSweepColor.g, captureSweepColor.b, (byte)(intensity * 105f));
            }
            captureSweepMesh.SetColors(sweepColors);
        }

        private void OnDestroy()
        {
            if (view != null) view.targetTexture = null;
            if (previewTexture != null) { previewTexture.Release(); Destroy(previewTexture); }
            if (captureSweepMesh != null) Destroy(captureSweepMesh);
            if (crystalInlayMesh != null) Destroy(crystalInlayMesh);
            if (ambientMesh != null) Destroy(ambientMesh);
            if (jadeBodyMesh != null)
            {
                if (Application.isPlaying) Destroy(jadeBodyMesh);
                else DestroyImmediate(jadeBodyMesh);
            }
            if (simonBodyMesh != null) { if (Application.isPlaying) Destroy(simonBodyMesh); else DestroyImmediate(simonBodyMesh); }
            if (grayBodyMesh != null) { if (Application.isPlaying) Destroy(grayBodyMesh); else DestroyImmediate(grayBodyMesh); }
            if (pinkiBodyMesh != null) { if (Application.isPlaying) Destroy(pinkiBodyMesh); else DestroyImmediate(pinkiBodyMesh); }
            if (orenBodyMesh != null) { if (Application.isPlaying) Destroy(orenBodyMesh); else DestroyImmediate(orenBodyMesh); }
            if (raddyBodyMesh != null) { if (Application.isPlaying) Destroy(raddyBodyMesh); else DestroyImmediate(raddyBodyMesh); }
            if (referenceBodyMesh != null)
            {
                if (Application.isPlaying) Destroy(referenceBodyMesh);
                else DestroyImmediate(referenceBodyMesh);
            }
            foreach (var resource in ownedResources)
            {
                if (resource == null) continue;
                if (Application.isPlaying) Destroy(resource);
                else DestroyImmediate(resource);
            }
            ownedResources.Clear();
        }

        private int ResolveVisualSkin(SnakeState snake, string playerId, int playerVisual)
        {
            int visualSkin = playerVisual >= 0 ? playerVisual : SelectedSkin;
            if (snake.id != playerId)
            {
                bool referenceMode = SkinCatalog.IsReference(playerVisual);
                int count = referenceMode ? SkinCatalog.ReferenceCount : SkinCatalog.OwnedSkinCount;
                int playerChoice = referenceMode ? playerVisual - SkinCatalog.FirstReferenceIndex : SkinCatalog.DisplayPosition(playerVisual);
                playerChoice = Mathf.Clamp(playerChoice, 0, count - 1);
                int choice = Mathf.Abs(snake.color % (count - 1));
                if (choice >= playerChoice) choice++;
                visualSkin = referenceMode ? SkinCatalog.FirstReferenceIndex + choice : SkinCatalog.DisplayIndex(choice);
                if (playerVisual >= 0) visualSkin = SkinVisual.ResolveIndex(visualSkin);
            }
            return visualSkin;
        }

        private int PaletteIndex(SnakeState snake, string playerId, int visualSkin, bool hasSprite)
            => hasSprite && visualSkin == 0 ? LanlightPaletteIndex :
                hasSprite || snake.id == playerId ? SkinPalette[Mathf.Clamp(visualSkin, 0, SkinPalette.Length - 1)] : Mathf.Abs(snake.color % LegacyPaletteCount);

        // Map dots must use the exact same skin fallback and palette as trails.
        public Color TrailColor(SnakeState snake, string playerId)
        {
            int playerVisual = SkinVisual.ResolveIndex(SelectedSkin);
            int visualSkin = ResolveVisualSkin(snake, playerId, playerVisual);
            bool hasSprite = playerVisual >= 0 && visualSkin >= 0 && SkinVisual.Sprite(visualSkin) != null;
            return Palette[PaletteIndex(snake, playerId, visualSkin, hasSprite)];
        }

        private void DrawOpponentMarker(string id, Vector3 center, Color color)
        {
            if (!opponentMarkers.TryGetValue(id, out var ring) || ring == null)
            {
                ring = MakeEffectRing("Opponent collision " + id, color);
                opponentMarkers[id] = ring;
            }
            ring.enabled = true; ring.widthMultiplier = .075f;
            ring.startColor = ring.endColor = Color.Lerp(color, Color.white, .55f);
            PlaceRing(ring, new Vector3(center.x, .20f, center.z), Arena.CollisionRadius);
        }

        private void DrawProtectionMarker(string id, Vector3 center, float remaining)
        {
            if (!protectionMarkers.TryGetValue(id, out var ring) || ring == null)
            {
                ring = MakeEffectRing("Protection " + id, new Color(.40f, .88f, 1f, 1f));
                protectionMarkers[id] = ring;
            }
            bool expiring = remaining <= 1f;
            ring.enabled = true;
            ring.startColor = ring.endColor = expiring ? new Color(1f, .72f, .32f, 1f) : new Color(.40f, .88f, 1f, 1f);
            ring.widthMultiplier = expiring && !ReducedEffects ? .14f + .06f * (.5f + .5f * Mathf.Sin(visualClock.Time * 9f)) : .13f;
            PlaceRing(ring, center + Vector3.up * .03f, 1.12f);
        }

        private void DrawFallbackOpeningBoost(List<Vector3> positions, StrengthAppearanceValues appearance)
        {
            if (positions.Count < 3) return;
            if (fallbackOpeningBoostLine == null)
            {
                var item = new GameObject("Fallback opening boost"); item.transform.SetParent(runtimeRoot, false);
                fallbackOpeningBoostLine = item.AddComponent<LineRenderer>();
                fallbackOpeningBoostLine.sharedMaterial = trailLineMaterial;
                fallbackOpeningBoostLine.useWorldSpace = true;
                fallbackOpeningBoostLine.numCapVertices = 4;
                fallbackOpeningBoostLine.numCornerVertices = 3;
                fallbackOpeningBoostLine.shadowCastingMode = ShadowCastingMode.Off;
            }
            fallbackOpeningBoostLine.enabled = true;
            fallbackOpeningBoostLine.positionCount = positions.Count - 1;
            fallbackOpeningBoostLine.widthMultiplier = .20f;
            fallbackOpeningBoostLine.startColor = fallbackOpeningBoostLine.endColor = new Color(1f, .72f, .20f);
            if (fallbackOpeningBoostVertices == null || fallbackOpeningBoostVertices.Length < positions.Count - 1)
                fallbackOpeningBoostVertices = new Vector3[Mathf.Max(Arena.MaximumLength, positions.Count - 1)];
            for (int i = 1; i < positions.Count; i++)
            {
                float taper = Mathf.Lerp(.72f, 1.40f, Mathf.Clamp01((positions.Count - i) / 6f));
                float part = Mathf.Lerp(appearance.BodyWidth / .8f, appearance.BodyWidth / .8f * appearance.TailRatio,
                    (float)i / Mathf.Max(1, positions.Count - 1));
                Vector3 point = positions[i]; point.y += taper * part * .5f + .12f;
                fallbackOpeningBoostVertices[i - 1] = point;
            }
            fallbackOpeningBoostLine.SetPositions(fallbackOpeningBoostVertices);
        }

        private void DrawCharacterTrail(string id, List<Vector3> positions, Color color, int firstSegment, StrengthAppearanceValues appearance, bool boosting, bool openingBoost)
        {
            // Old rules start body collision at segment 2; strength practice
            // includes segment 1. Segment 0 remains the character's head.
            if (positions.Count < firstSegment + 2) return;
            if (!characterTrails.TryGetValue(id, out var lines) || lines[0] == null)
            {
                lines = new LineRenderer[2];
                for (int layer = 0; layer < lines.Length; layer++)
                {
                    var item = new GameObject("Character trail " + id + " " + layer); item.transform.SetParent(runtimeRoot, false);
                    var line = item.AddComponent<LineRenderer>(); line.sharedMaterial = trailLineMaterial;
                    line.useWorldSpace = true; line.numCapVertices = 4; line.numCornerVertices = 3;
                    line.widthMultiplier = layer == 0 ? .80f : .25f; line.sortingOrder = layer;
                    line.shadowCastingMode = ShadowCastingMode.Off; lines[layer] = line;
                }
                characterTrails[id] = lines; characterTrailRatios.Remove(id);
            }
            int ratio = Mathf.RoundToInt(appearance.TailRatio * 100);
            if (!characterTrailRatios.TryGetValue(id, out int oldRatio) || ratio != oldRatio)
            {
                var widthCurve = AnimationCurve.Linear(0, 1, 1, ratio / 100f);
                foreach (var line in lines) line.widthCurve = widthCurve;
                characterTrailRatios[id] = ratio;
            }
            int vertexCount = positions.Count - firstSegment;
            if (!characterTrailVertices.TryGetValue(id, out var vertices) || vertices[0].Length < vertexCount)
            {
                int capacity = Mathf.Max(Arena.MaximumLength, vertexCount);
                if (vertices != null && vertices[0].Length <= int.MaxValue / 2)
                    capacity = Mathf.Max(capacity, vertices[0].Length * 2);
                characterTrailVertices[id] = vertices = new[] { new Vector3[capacity], new Vector3[capacity] };
            }
            for (int i = 0; i < vertexCount; i++)
            {
                Vector3 point = positions[i + firstSegment];
                vertices[0][i] = new Vector3(point.x, .23f, point.z);
                vertices[1][i] = new Vector3(point.x, .25f, point.z);
            }
            for (int layer = 0; layer < lines.Length; layer++)
            {
                var line = lines[layer]; line.enabled = true; line.positionCount = vertexCount;
                line.widthMultiplier = appearance.BodyWidth * (layer == 0 ? 1f : .3125f);
                Color shade = layer == 0 ? Color.Lerp(color, Color.white, appearance.Glow * .30f) : openingBoost ? new Color(1f, .72f, .20f) : Color.Lerp(color, Color.white, .78f);
                float pulse = ReducedEffects ? 1f : .88f + .12f * Mathf.Sin(visualClock.Time * (boosting ? 7f : 4f));
                line.startColor = line.endColor = new Color(shade.r * pulse, shade.g * pulse, shade.b * pulse, 1f);
                line.SetPositions(vertices[layer]);
            }
            if (!ReducedEffects)
            {
                // Moving highlights remain inside the real collidable path.
                float phase = Mathf.Repeat(visualClock.Time * (boosting ? 5f : 3f), 5f);
                for (float sample = firstSegment + phase; sample < positions.Count - 1; sample += 5f)
                {
                    int i = Mathf.FloorToInt(sample);
                    Vector3 point = Vector3.Lerp(positions[i], positions[i + 1], sample - i);
                    float progress = sample / Mathf.Max(1, positions.Count - 1);
                    point.y = .30f + .275f * appearance.BodyWidth * Mathf.Lerp(1f, appearance.TailRatio, progress) + .13f;
                    trailPulses.Add(Matrix4x4.TRS(point, Quaternion.identity, Vector3.one * .22f));
                }
            }
        }

        private static Mesh CreateCone()
        {
            const int sides = 12;
            var mesh = new Mesh { name = "Arena character ornaments" };
            var points = new Vector3[sides + 2]; var triangles = new int[sides * 6];
            points[0] = Vector3.up; points[1] = Vector3.zero;
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2 / sides;
                points[i + 2] = new Vector3(Mathf.Cos(angle) * .5f, 0, Mathf.Sin(angle) * .5f);
                int next = (i + 1) % sides + 2, k = i * 6;
                triangles[k] = 0; triangles[k + 1] = next; triangles[k + 2] = i + 2;
                triangles[k + 3] = 1; triangles[k + 4] = i + 2; triangles[k + 5] = next;
            }
            mesh.vertices = points; mesh.triangles = triangles; mesh.RecalculateNormals();
            return mesh;
        }

        // Pixel-space bounds of the actual rendered sprite, including its
        // current scale and reaction. Projection never affects collision.
        public bool TryCharacterScreenBounds(string id, out Rect screenBounds)
        {
            screenBounds = default;
            if (Reference3DPreview && !string.IsNullOrEmpty(id) && referenceModels.TryGetValue(id, out var model) && model != null && model.TryScreenBounds(view, out screenBounds)) return true;
            if (view == null || string.IsNullOrEmpty(id) || !characters.TryGetValue(id, out var sprite) ||
                sprite == null || !sprite.enabled || sprite.sprite == null) return false;
            Bounds bounds = sprite.bounds; Vector3 min = bounds.min, max = bounds.max;
            float left = float.PositiveInfinity, right = float.NegativeInfinity, bottom = float.PositiveInfinity, top = float.NegativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                var point = view.WorldToScreenPoint(new Vector3((i & 1) == 0 ? min.x : max.x,
                    (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z));
                if (point.z <= 0) continue;
                left = Mathf.Min(left, point.x); right = Mathf.Max(right, point.x);
                bottom = Mathf.Min(bottom, point.y); top = Mathf.Max(top, point.y);
            }
            if (float.IsInfinity(left) || right <= left || top <= bottom) return false;
            screenBounds = Rect.MinMaxRect(left, bottom, right, top); return true;
        }

        // Conservative fallback for procedural heads when character art is unavailable.
        public bool TryFallbackHeadScreenBounds(Point head, out Rect screenBounds)
        {
            screenBounds = default;
            if (view == null) return false;
            Vector3 center = new Vector3(head.x, .72f, head.y);
            var a = view.WorldToScreenPoint(center - view.transform.right * 2f - view.transform.up * 2f);
            var b = view.WorldToScreenPoint(center + view.transform.right * 2f + view.transform.up * 2f);
            if (a.z <= 0 || b.z <= 0) return false;
            screenBounds = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            return screenBounds.width > 0 && screenBounds.height > 0;
        }

        public Vector3 WorldToScreen(Point point) => view.WorldToScreenPoint(new Vector3(point.x, .72f, point.y) + view.transform.up * 5.7f);
        public Vector3 NameplateAnchor(string id, Point head)
        {
            Vector3 fallback = WorldToScreen(head);
            if (TryCharacterScreenBounds(id, out Rect bounds))
                return new Vector3(bounds.center.x, bounds.yMax, fallback.z);
            return fallback;
        }
        public Vector3 HeadToScreen(Point point) => view.WorldToScreenPoint(new Vector3(point.x, .72f, point.y));

        // Invert the camera's horizontal-plane projection so a screen drag
        // stays aligned with its visible direction at any supported pitch/yaw.
        public Point ScreenDirectionToArena(Point screen)
        {
            Point fallback = screen.Normalized;
            if (view == null || !view.orthographic) return fallback;
            Vector3 right = view.transform.right, up = view.transform.up;
            float determinant = right.x * up.z - right.z * up.x;
            if (float.IsNaN(determinant) || float.IsInfinity(determinant) || Mathf.Abs(determinant) < .001f) return fallback;
            float x = (screen.x * up.z - right.z * screen.y) / determinant;
            float z = (right.x * screen.y - screen.x * up.x) / determinant;
            if (float.IsNaN(x) || float.IsNaN(z) || float.IsInfinity(x) || float.IsInfinity(z)) return fallback;
            return new Point(x, z).Normalized;
        }
        // Conservative 2D bounds around the .72-height body projection.
        // Camera is orthographic and pitched towards the arena; this allows for
        // weak/threat marker size and their different rendered heights.
        public Vector2 StrengthMarkerScreenPadding()
        {
            if (view == null || !view.orthographic || view.orthographicSize <= 0f) return Vector2.zero;
            float pixelsPerUnit = view.pixelHeight / (2f * view.orthographicSize);
            // The marker may extend from y=.45 to 2.70 around a y=.72
            // anchor. A lower camera projects more of its height vertically.
            Vector3 up = view.transform.up;
            float verticalPadding = 2f * Mathf.Abs(up.y) + .55f * (Mathf.Abs(up.x) + Mathf.Abs(up.z));
            return new Vector2(.8f * pixelsPerUnit, verticalPadding * pixelsPerUnit);
        }
        // Use the same world height as the real fruit batch. This is a visual
        // projection only; it does not change pickup or collision geometry.
        public Vector3 FruitToScreen(Point point) => view.WorldToScreenPoint(new Vector3(point.x, FruitHeight, point.y));

        private void AddFruitSparks(Vector3 center, float progress)
        {
            for (int i = 0; i < 4; i++)
            {
                float angle = i * Mathf.PI / 2f + .4f;
                Vector3 offset = new Vector3(Mathf.Cos(angle), .65f * progress, Mathf.Sin(angle)) * (.28f + .75f * progress);
                sparks.Add(Matrix4x4.TRS(center + offset, Quaternion.identity, Vector3.one * (.18f * (1f - progress))));
            }
        }

        // Sweep one smooth, flattened tube along the same presentation centres
        // as the other body cues. Shared rings avoid the seams between spheres.
        // A swept tube cannot represent an abrupt reversal or coincident rings
        // reliably: its triangles can turn inside out. Fall back to the existing
        // overlapping body segments for that snake until its path opens again.
        private static bool CanSweepBody(List<Vector3> positions, bool recovering)
        {
            Vector3 previous = Vector3.zero;
            for (int i = 1; i < positions.Count; i++)
            {
                Vector3 direction = positions[i] - positions[i - 1];
                direction.y = 0f;
                if (direction.sqrMagnitude < (recovering ? .0004f : .0001f)) return false;
                direction.Normalize();
                // Require a more open bend before returning to the tube, so
                // small position changes near the limit do not cause flicker.
                if (i > 1 && Vector3.Dot(previous, direction) < (recovering ? -.25f : -.5f)) return false;
                previous = direction;
            }
            return true;
        }

        private static float ReferenceNeckBlend(float index)
        {
            float t = Mathf.Clamp01(1f - index / 4f);
            return t * t * (3f - 2f * t);
        }

        // Interpolate a bounded midpoint between simulation centres. Keep all
        // original centres exactly, and limit curvature to avoid large visual
        // excursions on unevenly spaced segments.
        private static void SampleReferenceBody(List<Vector3> positions, List<Vector3> samples)
        {
            samples.Clear();
            for (int i = 0; i < positions.Count; i++)
            {
                Vector3 a = positions[i]; samples.Add(a);
                if (i == positions.Count - 1) continue;
                Vector3 b = positions[i + 1];
                Vector3 previous = positions[Mathf.Max(0, i - 1)];
                Vector3 next = positions[Mathf.Min(positions.Count - 1, i + 2)];
                Vector3 correction = (a + b - previous - next) * .0625f;
                correction.y = 0f;
                float length = new Vector2(b.x - a.x, b.z - a.z).magnitude;
                samples.Add((a + b) * .5f + Vector3.ClampMagnitude(correction, length * .12f));
            }
        }

        private static Vector3 ReferenceBodyAxis(List<Vector3> positions, int index)
        {
            int segment = index / 2;
            Vector3 axis = positions[Mathf.Max(0, segment - 1)] - positions[Mathf.Min(positions.Count - 1, segment + 1)];
            axis.y = 0f;
            if ((index & 1) != 0)
            {
                int next = segment + 1;
                Vector3 nextAxis = positions[Mathf.Max(0, next - 1)] - positions[Mathf.Min(positions.Count - 1, next + 1)];
                nextAxis.y = 0f;
                if (axis.sqrMagnitude > .0001f && nextAxis.sqrMagnitude > .0001f)
                    axis = axis.normalized + nextAxis.normalized;
            }
            return axis;
        }

        // Even when the centres form a valid bend, a wide inner edge can fold
        // backwards over its neighbour. Use the segmented fallback until the
        // actual rendered silhouette has opened enough to sweep safely.
        private bool CanSweepReference(List<Vector3> positions, StrengthAppearanceValues appearance, bool recovering)
        {
            SampleReferenceBody(positions, referenceSweepPoints);
            Vector3 previousCenter = Vector3.zero, previousSide = Vector3.zero;
            float previousRadius = 0f;
            for (int i = 0; i < referenceSweepPoints.Count; i++)
            {
                Vector3 axis = ReferenceBodyAxis(positions, i);
                if (axis.sqrMagnitude < .0001f) return false;
                axis.Normalize();
                Vector3 side = new Vector3(-axis.z, 0f, axis.x);
                float progress = (float)i / Mathf.Max(1, referenceSweepPoints.Count - 1);
                float width = appearance.BodyWidth * Mathf.Lerp(1f, appearance.TailRatio, progress);
                float neck = Mathf.Lerp(1.28f, 1f, Mathf.Clamp01((i * .5f - 1f) / 3f));
                float radius = width * .74f * neck;
                Vector3 center = referenceSweepPoints[i]; center.y = 0f;
                if (i > 0)
                {
                    Vector3 advance = center - previousCenter;
                    Vector3 offset = side * radius - previousSide * previousRadius;
                    float forward = advance.sqrMagnitude;
                    // Recovery requires a little more clearance to avoid toggling
                    // each frame when a bend sits on the boundary.
                    float required = recovering ? .05f * forward : 0f;
                    if (Vector3.Dot(advance + offset, advance) <= required ||
                        Vector3.Dot(advance - offset, advance) <= required) return false;
                }
                previousCenter = center; previousSide = side; previousRadius = radius;
            }
            return true;
        }

        private void AddJadeBody(List<Vector3> positions, StrengthAppearanceValues appearance)
        {
            AddBodySurface(positions, appearance, jadeVertices, jadeNormals, jadeTriangles, true);
        }

        private void AddBodySurface(List<Vector3> positions, StrengthAppearanceValues appearance,
            List<Vector3> vertices, List<Vector3> normals, List<int> triangles, bool jadeDetails, bool referenceSampled = false)
        {
            int first = vertices.Count;
            // A live reference path was sampled immediately before its fold
            // check. Exit snapshots need a fresh sample of their stored path.
            if (!jadeDetails && !referenceSampled) SampleReferenceBody(positions, referenceSweepPoints);
            List<Vector3> rings = jadeDetails ? positions : referenceSweepPoints;
            Vector3 lastAxis = Vector3.forward;
            for (int i = 0; i < rings.Count; i++)
            {
                Vector3 axis = jadeDetails ? rings[Mathf.Max(0, i - 1)] - rings[Mathf.Min(rings.Count - 1, i + 1)] : ReferenceBodyAxis(positions, i);
                axis.y = 0f;
                if (axis.sqrMagnitude > .0001f) lastAxis = axis.normalized;
                Vector3 side = new Vector3(-lastAxis.z, 0f, lastAxis.x);
                float progress = (float)i / Mathf.Max(1, rings.Count - 1);
                float width = appearance.BodyWidth * Mathf.Lerp(1f, appearance.TailRatio, progress);
                float segmentIndex = jadeDetails ? i : i * .5f;
                float neck = Mathf.Lerp(1.28f, 1f, Mathf.Clamp01((segmentIndex - 1f) / 3f));
                float horizontal = width * .74f * neck, vertical = width * .275f;
                Vector3 center = rings[i]; center.y = .30f + (center.y - .72f) * .5f;
                if (!jadeDetails)
                {
                    // Raise and round the first rings into the character torso;
                    // the actual simulation and collision centres stay unchanged.
                    float blend = ReferenceNeckBlend(segmentIndex);
                    center.y += width * .35f * blend;
                    vertical += width * .25f * blend;
                }
                else
                {
                    // The continuous tube's leading ring would otherwise stay the
                    // widest after the neck flare, so on a sharp turn its open cut
                    // cross-section shows beside the head as a flat transverse
                    // seam. Round the first rings toward the head anchor so the
                    // tube nests under the art. Visual-only: the simulation and
                    // collision centres are unchanged.
                    float entry = Mathf.Clamp01(segmentIndex / 3f);
                    float close = Mathf.Lerp(.5f, 1f, entry);
                    horizontal *= close;
                    vertical *= close;
                }
                if (jadeDetails && i > 2 && i < positions.Count - 1 && i % 3 == 0)
                {
                    // Sparse raised ovals follow the surface without forming
                    // another transverse joint across the whole body.
                    Quaternion rotation = Quaternion.LookRotation(lastAxis);
                    Vector3 size = new Vector3(width * .22f, width * .045f, width * .38f);
                    Vector3 top = center + Vector3.up * (vertical * .91f);
                    jadeScales.Add(Matrix4x4.TRS(top + side * (horizontal * .42f), rotation, size));
                    jadeScales.Add(Matrix4x4.TRS(top - side * (horizontal * .42f), rotation, size));
                }
                for (int j = 0; j < JadeBodySides; j++)
                {
                    float c = BodyRing[j].x, s = BodyRing[j].y;
                    vertices.Add(center + side * (horizontal * c) + Vector3.up * (vertical * s));
                    normals.Add((side * (c / horizontal) + Vector3.up * (s / vertical)).normalized);
                    if (i == 0) continue;
                    int a = first + (i - 1) * JadeBodySides + j;
                    int b = first + (i - 1) * JadeBodySides + (j + 1) % JadeBodySides;
                    int c0 = first + i * JadeBodySides + j;
                    int d = first + i * JadeBodySides + (j + 1) % JadeBodySides;
                    triangles.Add(a); triangles.Add(b); triangles.Add(c0);
                    triangles.Add(b); triangles.Add(d); triangles.Add(c0);
                }
            }
        }

        private void DrawJadeBody()
        {
            if (jadeVertices.Count == 0) return;
            if (jadeBodyMesh == null)
            {
                jadeBodyMesh = new Mesh { name = "Continuous jade body" };
                jadeBodyMesh.MarkDynamic();
            }
            jadeBodyMesh.Clear();
            jadeBodyMesh.SetVertices(jadeVertices);
            jadeBodyMesh.SetNormals(jadeNormals);
            jadeBodyMesh.SetTriangles(jadeTriangles, 0);
            jadeBodyMesh.RecalculateBounds();
            Graphics.DrawMesh(jadeBodyMesh, Matrix4x4.identity, bodyMaterials[JadePaletteIndex], 0, null, 0, null, false, false);
        }

        private void DrawSimonBody()
        {
            if (simonBodyVertices.Count == 0) return;
            if (simonBodyMesh == null) { simonBodyMesh = new Mesh { name = "Continuous Simon body" }; simonBodyMesh.MarkDynamic(); }
            simonBodyMesh.Clear(); simonBodyMesh.SetVertices(simonBodyVertices); simonBodyMesh.SetNormals(simonBodyNormals);
            simonBodyMesh.SetTriangles(simonBodyTriangles, 0); simonBodyMesh.RecalculateBounds();
            Graphics.DrawMesh(simonBodyMesh, Matrix4x4.identity, bodyMaterials[SimonPaletteIndex], 0, null, 0, null, false, false);
        }

        private void DrawGrayBody()
        {
            if (grayBodyVertices.Count == 0) return;
            if (grayBodyMesh == null) { grayBodyMesh = new Mesh { name = "Continuous Gray body" }; grayBodyMesh.MarkDynamic(); }
            grayBodyMesh.Clear(); grayBodyMesh.SetVertices(grayBodyVertices); grayBodyMesh.SetNormals(grayBodyNormals);
            grayBodyMesh.SetTriangles(grayBodyTriangles, 0); grayBodyMesh.RecalculateBounds();
            Graphics.DrawMesh(grayBodyMesh, Matrix4x4.identity, bodyMaterials[GrayPaletteIndex], 0, null, 0, null, false, false);
        }

        private void DrawPinkiBody()
        {
            if (pinkiBodyVertices.Count == 0) return;
            if (pinkiBodyMesh == null) { pinkiBodyMesh = new Mesh { name = "Continuous Pinki body" }; pinkiBodyMesh.MarkDynamic(); }
            pinkiBodyMesh.Clear(); pinkiBodyMesh.SetVertices(pinkiBodyVertices); pinkiBodyMesh.SetNormals(pinkiBodyNormals);
            pinkiBodyMesh.SetTriangles(pinkiBodyTriangles, 0); pinkiBodyMesh.RecalculateBounds();
            Graphics.DrawMesh(pinkiBodyMesh, Matrix4x4.identity, bodyMaterials[PinkiPaletteIndex], 0, null, 0, null, false, false);
        }

        private void DrawOrenBody()
        {
            if (orenBodyVertices.Count == 0) return;
            if (orenBodyMesh == null) { orenBodyMesh = new Mesh { name = "Continuous Oren body" }; orenBodyMesh.MarkDynamic(); }
            orenBodyMesh.Clear(); orenBodyMesh.SetVertices(orenBodyVertices); orenBodyMesh.SetNormals(orenBodyNormals);
            orenBodyMesh.SetTriangles(orenBodyTriangles, 0); orenBodyMesh.RecalculateBounds();
            Graphics.DrawMesh(orenBodyMesh, Matrix4x4.identity, bodyMaterials[OrenPaletteIndex], 0, null, 0, null, false, false);
        }

        private void DrawRaddyBody()
        {
            if (raddyBodyVertices.Count == 0) return;
            if (raddyBodyMesh == null) { raddyBodyMesh = new Mesh { name = "Continuous Raddy body" }; raddyBodyMesh.MarkDynamic(); }
            raddyBodyMesh.Clear(); raddyBodyMesh.SetVertices(raddyBodyVertices); raddyBodyMesh.SetNormals(raddyBodyNormals);
            raddyBodyMesh.SetTriangles(raddyBodyTriangles, 0); raddyBodyMesh.RecalculateBounds();
            Graphics.DrawMesh(raddyBodyMesh, Matrix4x4.identity, bodyMaterials[RaddyPaletteIndex], 0, null, 0, null, false, false);
        }

        private void DrawReferenceBody()
        {
            if (referenceBodyVertices.Count == 0) return;
            if (referenceBodyMesh == null)
            {
                referenceBodyMesh = new Mesh { name = "Continuous reference body" };
                referenceBodyMesh.MarkDynamic();
            }
            referenceBodyMesh.Clear();
            referenceBodyMesh.SetVertices(referenceBodyVertices);
            referenceBodyMesh.SetNormals(referenceBodyNormals);
            referenceBodyMesh.SetTriangles(referenceBodyTriangles, 0);
            referenceBodyMesh.RecalculateBounds();
            Graphics.DrawMesh(referenceBodyMesh, Matrix4x4.identity, bodyMaterials[8], 0, null, 0, null, false, false);
        }

        private void DrawClukrBody()
        {
            if (clukrBodyVertices.Count == 0) return;
            if (clukrBodyMesh == null) { clukrBodyMesh = new Mesh { name = "Continuous Clukr body" }; clukrBodyMesh.MarkDynamic(); }
            clukrBodyMesh.Clear(); clukrBodyMesh.SetVertices(clukrBodyVertices); clukrBodyMesh.SetNormals(clukrBodyNormals);
            clukrBodyMesh.SetTriangles(clukrBodyTriangles, 0); clukrBodyMesh.RecalculateBounds();
            Graphics.DrawMesh(clukrBodyMesh, Matrix4x4.identity, bodyMaterials[ClukrPaletteIndex], 0, null, 0, null, false, false);
        }

        private void DrawBatch(List<Matrix4x4> matrices, Material material, Mesh mesh = null)
        {
            if (matrices.Count == 0) return;
            if (mesh == null) mesh = sphere;
            if (SystemInfo.supportsInstancing)
            {
                if (matrices.Count <= MaxInstancesPerBatch)
                    Graphics.DrawMeshInstanced(mesh, 0, material, matrices, null, ShadowCastingMode.Off, false);
                else
                    for (int offset = 0; offset < matrices.Count; offset += MaxInstancesPerBatch)
                    {
                        int count = CopyInstanceBatch(matrices, instanceBatch, offset);
                        Graphics.DrawMeshInstanced(mesh, 0, material, instanceBatch, count, null, ShadowCastingMode.Off, false);
                    }
            }
            else
                foreach (var matrix in matrices) Graphics.DrawMesh(mesh, matrix, material, 0, null, 0, null, false, false);
        }

        internal static int CopyInstanceBatch(List<Matrix4x4> matrices, Matrix4x4[] buffer, int offset)
        {
            int count = Mathf.Min(buffer.Length, matrices.Count - offset);
            matrices.CopyTo(offset, buffer, 0, count);
            return count;
        }
    }
}
