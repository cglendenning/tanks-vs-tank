using System.Collections.Generic;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public sealed class TreadShredBattlefieldBackdrop : MonoBehaviour
{
    private const string RootName = "TreadShredBattlefieldBackdrop";
    private const string SkyShaderName = "TreadShred/HorizonSky";
    private const string SkyShaderResource = "Shaders/TreadShredHorizonSky";
    private const string DecalShaderName = "TreadShred/Decal";
    private const string DecalShaderResource = "Shaders/TreadShredDecal";
    private const string SparkShaderResource = "Shaders/TreadShredSparkUnlit";
    private const float BaseSkyDomeRadius = 340f;
    private const float MinimumFarClip = 380f;
    private const int TerrainSectors = 72;
    private const int OuterTextureSize = 256;
    private const int SurfaceTextureSize = 128;
    private const int SmokePlumeCount = 6;
    private const int WispsPerPlume = 5;
    private const int HorizonFlashCount = 6;
    private const int BurningSiteCount = 3;
    private const float DistantMpbInterval = 1f / 30f;

    private static readonly float[] InnerExtraDistances =
    {
        6f, 13f, 22f, 33f, 46f, 62f, 80f
    };

    private static readonly float[] OuterExtraDistances =
    {
        44f, 56f, 70f, 88f, 110f, 136f, 166f, 198f, 232f
    };

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int GlossinessId = Shader.PropertyToID("_Glossiness");
    private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
    private static readonly int HorizonColorId = Shader.PropertyToID("_HorizonColor");
    private static readonly int ZenithColorId = Shader.PropertyToID("_ZenithColor");
    private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
    private static readonly int GroundColorId = Shader.PropertyToID("_GroundColor");
    private static readonly int SmokeTintId = Shader.PropertyToID("_SmokeTint");
    private static readonly int SunDirId = Shader.PropertyToID("_SunDir");
    private static readonly int CloudSpeedId = Shader.PropertyToID("_CloudSpeed");
    private static readonly int GlowIntensityId = Shader.PropertyToID("_GlowIntensity");

    private static bool hooked;
    private static bool quitHookRegistered;
    private static TreadShredBattlefieldBackdrop activeInstance;

    private static Mesh cachedWatchtowerMesh;
    private static Mesh cachedBunkerMesh;
    private static Mesh cachedRuinMesh;
    private static Mesh cachedHedgehogMesh;
    private static Mesh cachedRockMesh;
    private static Mesh cachedHulkMesh;

    private static Texture2D cachedConcreteTex;
    private static Texture2D cachedSteelTex;
    private static Texture2D cachedRockTex;
    private static Texture2D cachedSmokeTex;
    private static Texture2D cachedGlowTex;
    private static Texture2D cachedFlameTex;

    private readonly List<Mesh> createdMeshes = new List<Mesh>();
    private readonly List<Material> createdMaterials = new List<Material>();
    private readonly List<Texture2D> createdTextures = new List<Texture2D>();
    private readonly List<Vector3> burningAnchors = new List<Vector3>(4);

    private MaterialPropertyBlock runtimeBlock;
    private Transform skyDomeTransform;
    private Camera cachedCamera;
    private Material innerTerrainMaterial;
    private Renderer arenaFloorRenderer;
    private Material lastSyncedFloorMaterial;
    private Texture lastSyncedFloorTexture;
    private string expectedFloorTextureName;
    private int floorSyncAttempts;
    private bool floorMaterialSynced;
    private int currentGround;
    private float distantMpbAccumulator;
    private SmokeWisp[] smokeWisps;
    private HorizonFlash[] horizonFlashes;
    private BurningSite[] burningSites;

    private Vector3 arenaCenter;
    private float floorY;
    private float innerHalfX;
    private float innerHalfZ;
    private float skyDomeRadius;
    private float requiredFarClip;
    private Bounds floorBounds;
    private bool hasFloorBounds;
    private BiomeConfig biome;
    private float terrainPhaseA;
    private float terrainPhaseB;
    private uint rngState;

    private bool fogApplied;
    private bool prevFog;
    private FogMode prevFogMode;
    private Color prevFogColor;
    private float prevFogStart;
    private float prevFogEnd;

    private readonly struct BiomeConfig
    {
        public readonly Color InnerTint;
        public readonly Color MidTerrain;
        public readonly Color RidgeColor;
        public readonly Color CrestAccent;
        public readonly Color HorizonColor;
        public readonly Color ZenithColor;
        public readonly Color GlowColor;
        public readonly Color FogColor;
        public readonly Color SmokeTint;
        public readonly Color ConcreteColor;
        public readonly Color SteelColor;
        public readonly Color RockColor;
        public readonly Color HulkColor;
        public readonly float RidgeHeight;
        public readonly float RidgeSharpness;
        public readonly float GlowIntensity;
        public readonly int AccentMode;

        public BiomeConfig(
            Color innerTint,
            Color midTerrain,
            Color ridgeColor,
            Color crestAccent,
            Color horizonColor,
            Color zenithColor,
            Color glowColor,
            Color fogColor,
            Color smokeTint,
            Color concreteColor,
            Color steelColor,
            Color rockColor,
            Color hulkColor,
            float ridgeHeight,
            float ridgeSharpness,
            float glowIntensity,
            int accentMode)
        {
            InnerTint = innerTint;
            MidTerrain = midTerrain;
            RidgeColor = ridgeColor;
            CrestAccent = crestAccent;
            HorizonColor = horizonColor;
            ZenithColor = zenithColor;
            GlowColor = glowColor;
            FogColor = fogColor;
            SmokeTint = smokeTint;
            ConcreteColor = concreteColor;
            SteelColor = steelColor;
            RockColor = rockColor;
            HulkColor = hulkColor;
            RidgeHeight = ridgeHeight;
            RidgeSharpness = ridgeSharpness;
            GlowIntensity = glowIntensity;
            AccentMode = accentMode;
        }
    }

    private struct SmokeWisp
    {
        public Transform Transform;
        public MeshRenderer Renderer;
        public Vector3 BasePosition;
        public Vector3 DriftVector;
        public float RiseHeight;
        public float BaseScale;
        public float EndScale;
        public float Phase;
        public float Speed;
        public float SwayAmp;
        public float SwayFreq;
        public float RollAngle;
        public float PeakAlpha;
        public Color BaseColor;
    }

    private struct HorizonFlash
    {
        public Transform Transform;
        public MeshRenderer Renderer;
        public float Timer;
        public float CycleDuration;
        public float BaseScale;
        public float PeakAlpha;
        public float DoubleShot;
        public Color FlashColor;
    }

    private struct BurningSite
    {
        public Transform OuterFlame;
        public MeshRenderer OuterRenderer;
        public Transform InnerFlame;
        public MeshRenderer InnerRenderer;
        public Transform EmberBed;
        public MeshRenderer EmberRenderer;
        public Vector3 BasePosition;
        public float FlameScale;
        public float EmberScale;
        public float Phase;
        public float Speed;
    }

    private sealed class MeshBuilder
    {
        private readonly List<Vector3> vertices = new List<Vector3>(160);
        private readonly List<int> triangles = new List<int>(240);
        private readonly List<Vector2> uvs = new List<Vector2>(160);

        public void AddBox(Vector3 center, Vector3 size, Vector3 eulerAngles)
        {
            var rot = Quaternion.Euler(eulerAngles);
            var h = size * 0.5f;
            var corners = new[]
            {
                center + rot * new Vector3(-h.x, -h.y, -h.z),
                center + rot * new Vector3( h.x, -h.y, -h.z),
                center + rot * new Vector3( h.x,  h.y, -h.z),
                center + rot * new Vector3(-h.x,  h.y, -h.z),
                center + rot * new Vector3(-h.x, -h.y,  h.z),
                center + rot * new Vector3( h.x, -h.y,  h.z),
                center + rot * new Vector3( h.x,  h.y,  h.z),
                center + rot * new Vector3(-h.x,  h.y,  h.z)
            };
            AddScaledQuad(corners[0], corners[3], corners[2], corners[1], size.x * 0.45f, size.y * 0.45f);
            AddScaledQuad(corners[5], corners[6], corners[7], corners[4], size.x * 0.45f, size.y * 0.45f);
            AddScaledQuad(corners[4], corners[7], corners[3], corners[0], size.z * 0.45f, size.y * 0.45f);
            AddScaledQuad(corners[1], corners[2], corners[6], corners[5], size.z * 0.45f, size.y * 0.45f);
            AddScaledQuad(corners[3], corners[7], corners[6], corners[2], size.x * 0.45f, size.z * 0.45f);
            AddScaledQuad(corners[4], corners[0], corners[1], corners[5], size.x * 0.45f, size.z * 0.45f);
        }

        public void AddFrustum(Vector3 baseCenter, float bottomRadius, float topRadius, float height, int sides, Vector3 eulerAngles, float topOffsetX = 0f, float topOffsetZ = 0f)
        {
            var rot = Quaternion.Euler(eulerAngles);
            var bottom = new Vector3[sides];
            var top = new Vector3[sides];
            for (var i = 0; i < sides; i++)
            {
                var angle = i * Mathf.PI * 2f / sides;
                var c = Mathf.Cos(angle);
                var s = Mathf.Sin(angle);
                bottom[i] = baseCenter + rot * new Vector3(c * bottomRadius, 0f, s * bottomRadius);
                top[i] = baseCenter + rot * new Vector3(c * topRadius + topOffsetX, height, s * topRadius + topOffsetZ);
            }
            var segWidth = bottomRadius * 2f * Mathf.PI / sides * 0.45f;
            var segHeight = height * 0.45f;
            for (var i = 0; i < sides; i++)
            {
                var next = (i + 1) % sides;
                AddScaledQuad(bottom[i], top[i], top[next], bottom[next], segWidth, segHeight);
            }
            var topCenter = baseCenter + rot * new Vector3(topOffsetX, height, topOffsetZ);
            for (var i = 0; i < sides; i++)
            {
                var next = (i + 1) % sides;
                AddTri(topCenter, top[next], top[i], topRadius * 0.5f);
            }
        }

        public void AddRockSpire(Vector3 baseCenter, float radiusX, float radiusZ, float height, Vector3 eulerAngles, uint seed)
        {
            const int sides = 6;
            var rot = Quaternion.Euler(eulerAngles);
            var ring0 = new Vector3[sides];
            var ring1 = new Vector3[sides];
            var state = seed == 0u ? 1337u : seed;
            for (var i = 0; i < sides; i++)
            {
                var angle = i * Mathf.PI * 2f / sides;
                var j0 = 0.78f + NextUnit(ref state) * 0.44f;
                var j1 = 0.42f + NextUnit(ref state) * 0.34f;
                var c = Mathf.Cos(angle);
                var s = Mathf.Sin(angle);
                ring0[i] = baseCenter + rot * new Vector3(c * radiusX * j0, 0f, s * radiusZ * j0);
                ring1[i] = baseCenter + rot * new Vector3(c * radiusX * j1, height * (0.58f + NextUnit(ref state) * 0.22f), s * radiusZ * j1);
            }
            var peak = baseCenter + rot * new Vector3((NextUnit(ref state) - 0.5f) * radiusX * 0.35f, height, (NextUnit(ref state) - 0.5f) * radiusZ * 0.35f);
            var uvScale = Mathf.Max(radiusX, radiusZ) * 0.42f;
            for (var i = 0; i < sides; i++)
            {
                var next = (i + 1) % sides;
                AddScaledQuad(ring0[i], ring1[i], ring1[next], ring0[next], uvScale, height * 0.35f);
                AddTri(ring1[i], peak, ring1[next], uvScale);
            }
        }

        private void AddScaledQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float uScale, float vScale)
        {
            var start = vertices.Count;
            var u = Mathf.Max(0.25f, uScale);
            var v = Mathf.Max(0.25f, vScale);
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(0f, v));
            uvs.Add(new Vector2(u, v));
            uvs.Add(new Vector2(u, 0f));
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 3);
        }

        private void AddTri(Vector3 a, Vector3 b, Vector3 c, float uvScale)
        {
            var start = vertices.Count;
            var s = Mathf.Max(0.25f, uvScale);
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(s * 0.5f, s));
            uvs.Add(new Vector2(s, 0f));
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
        }

        public Mesh ToMesh(string meshName)
        {
            var mesh = new Mesh
            {
                name = meshName,
                vertices = vertices.ToArray(),
                triangles = triangles.ToArray(),
                uv = uvs.ToArray()
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Application.quitting -= DisposeSharedAssets;
        hooked = false;
        quitHookRegistered = false;
        activeInstance = null;
        cachedWatchtowerMesh = null;
        cachedBunkerMesh = null;
        cachedRuinMesh = null;
        cachedHedgehogMesh = null;
        cachedRockMesh = null;
        cachedHulkMesh = null;
        cachedConcreteTex = null;
        cachedSteelTex = null;
        cachedRockTex = null;
        cachedSmokeTex = null;
        cachedGlowTex = null;
        cachedFlameTex = null;
    }

    private static void RegisterQuitHook()
    {
        if (quitHookRegistered)
            return;
        quitHookRegistered = true;
        Application.quitting += DisposeSharedAssets;
    }

    private static void DisposeSharedAssets()
    {
        DestroyStatic(ref cachedWatchtowerMesh);
        DestroyStatic(ref cachedBunkerMesh);
        DestroyStatic(ref cachedRuinMesh);
        DestroyStatic(ref cachedHedgehogMesh);
        DestroyStatic(ref cachedRockMesh);
        DestroyStatic(ref cachedHulkMesh);
        DestroyStatic(ref cachedConcreteTex);
        DestroyStatic(ref cachedSteelTex);
        DestroyStatic(ref cachedRockTex);
        DestroyStatic(ref cachedSmokeTex);
        DestroyStatic(ref cachedGlowTex);
        DestroyStatic(ref cachedFlameTex);
    }

    private static void DestroyStatic<T>(ref T asset) where T : Object
    {
        if (asset == null)
            return;
        Destroy(asset);
        asset = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (!hooked)
        {
            hooked = true;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        TryAttachToScene(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryAttachToScene(scene);
    }

    private static void TryAttachToScene(Scene scene)
    {
        if (!scene.IsValid() || !TryParseMission(scene.name, out var mission))
            return;
        if (activeInstance != null && activeInstance.gameObject.scene == scene)
            return;

        var host = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(host, scene);
        var backdrop = host.AddComponent<TreadShredBattlefieldBackdrop>();
        backdrop.Build(mission);
    }

    private static bool TryParseMission(string sceneName, out int mission)
    {
        mission = 0;
        if (string.IsNullOrEmpty(sceneName) || !sceneName.StartsWith("Lv"))
            return false;
        if (!int.TryParse(sceneName.Substring(2), out mission))
            return false;
        return mission >= 1 && mission <= ProgressionRules.MissionCount;
    }

    private void Build(int mission)
    {
        activeInstance = this;
        runtimeBlock = new MaterialPropertyBlock();

        currentGround = GroundRules.GroundFor(mission);
        expectedFloorTextureName = "ground-" + currentGround;
        biome = BiomeForGround(currentGround);
        rngState = (uint)(mission * 7919 + currentGround * 104729 + 31337);
        terrainPhaseA = NextRange(0f, Mathf.PI * 2f);
        terrainPhaseB = NextRange(0f, Mathf.PI * 2f);

        MeasureArena();
        EnsureCameraClipPlane();
        ApplyFog();
        BuildSkyDome();
        BuildTerrain();
        BuildLandmarks();
        BuildAtmosphereFX();
        SyncSkyDome();
        UpdateAtmosphereAndBillboards(0f, forceMpb: true);
    }

    private void Start()
    {
        SyncInnerTerrainMaterialWithFloor();
        TreadShredExplosions.Prewarm();
        TreadShredImpact.Prewarm();
        TreadShredWreck.Prewarm();
    }

    private void LateUpdate()
    {
        if (!floorMaterialSynced)
            SyncInnerTerrainMaterialWithFloor();
        SyncSkyDome();
        UpdateAtmosphereAndBillboards(Time.deltaTime, forceMpb: false);
    }

    private void OnDestroy()
    {
        RestoreFog();
        if (activeInstance == this)
            activeInstance = null;

        for (var i = 0; i < createdMeshes.Count; i++)
        {
            if (createdMeshes[i] != null)
                Destroy(createdMeshes[i]);
        }
        createdMeshes.Clear();

        for (var i = 0; i < createdMaterials.Count; i++)
        {
            if (createdMaterials[i] != null)
                Destroy(createdMaterials[i]);
        }
        createdMaterials.Clear();

        for (var i = 0; i < createdTextures.Count; i++)
        {
            if (createdTextures[i] != null)
                Destroy(createdTextures[i]);
        }
        createdTextures.Clear();
    }

    private void MeasureArena()
    {
        var hasWalls = false;
        var wallBounds = default(Bounds);
        var wallObjects = GameObject.FindGameObjectsWithTag("thanh");
        for (var i = 0; i < wallObjects.Length; i++)
        {
            var colliders = wallObjects[i].GetComponentsInChildren<Collider>(false);
            for (var c = 0; c < colliders.Length; c++)
            {
                var col = colliders[c];
                if (col == null || col.isTrigger || col.bounds.size.sqrMagnitude < 0.001f)
                    continue;
                if (!hasWalls)
                {
                    wallBounds = col.bounds;
                    hasWalls = true;
                }
                else
                {
                    wallBounds.Encapsulate(col.bounds);
                }
            }
        }

        if (!hasWalls && wallObjects.Length > 0)
        {
            for (var i = 0; i < wallObjects.Length; i++)
            {
                var renderers = wallObjects[i].GetComponentsInChildren<Renderer>(false);
                for (var r = 0; r < renderers.Length; r++)
                {
                    var rend = renderers[r];
                    if (rend == null || rend.bounds.size.sqrMagnitude < 0.001f)
                        continue;
                    if (!hasWalls)
                    {
                        wallBounds = rend.bounds;
                        hasWalls = true;
                    }
                    else
                    {
                        wallBounds.Encapsulate(rend.bounds);
                    }
                }
            }
        }

        hasFloorBounds = false;
        arenaFloorRenderer = null;
        var floorObj = GameObject.Find(TreadShredGround.FloorPath);
        if (floorObj != null)
        {
            var floorRenderer = floorObj.GetComponent<Renderer>();
            if (floorRenderer != null && floorRenderer.bounds.size.sqrMagnitude > 0.01f)
            {
                arenaFloorRenderer = floorRenderer;
                floorBounds = floorRenderer.bounds;
                hasFloorBounds = true;
            }
        }

        if (!hasWalls)
        {
            wallBounds = hasFloorBounds
                ? floorBounds
                : new Bounds(new Vector3(5f, 0f, 8f), new Vector3(44f, 4f, 34f));
        }

        arenaCenter = new Vector3(wallBounds.center.x, 0f, wallBounds.center.z);
        innerHalfX = Mathf.Max(8f, wallBounds.extents.x);
        innerHalfZ = Mathf.Max(8f, wallBounds.extents.z);
        skyDomeRadius = Mathf.Max(BaseSkyDomeRadius, Mathf.Max(innerHalfX, innerHalfZ) + 265f);
        requiredFarClip = Mathf.Max(MinimumFarClip, skyDomeRadius + 40f);
        floorY = hasFloorBounds ? floorBounds.max.y : wallBounds.min.y;
    }

    private Camera ActiveCamera()
    {
        if (cachedCamera == null || !cachedCamera.isActiveAndEnabled)
        {
            cachedCamera = Camera.main;
            if (cachedCamera != null && cachedCamera.farClipPlane < requiredFarClip)
                cachedCamera.farClipPlane = requiredFarClip;
        }
        return cachedCamera;
    }

    private void EnsureCameraClipPlane()
    {
        var cam = ActiveCamera();
        if (cam != null && cam.farClipPlane < requiredFarClip)
            cam.farClipPlane = requiredFarClip;
    }

    private void ApplyFog()
    {
        prevFog = RenderSettings.fog;
        prevFogMode = RenderSettings.fogMode;
        prevFogColor = RenderSettings.fogColor;
        prevFogStart = RenderSettings.fogStartDistance;
        prevFogEnd = RenderSettings.fogEndDistance;
        fogApplied = true;

        var arenaRadius = Mathf.Sqrt(innerHalfX * innerHalfX + innerHalfZ * innerHalfZ);
        var safeStart = Mathf.Clamp(arenaRadius * 2.15f + 26f, 75f, 118f);
        var safeEnd = safeStart + 210f;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = biome.FogColor;
        RenderSettings.fogStartDistance = safeStart;
        RenderSettings.fogEndDistance = safeEnd;
    }

    private void RestoreFog()
    {
        if (!fogApplied)
            return;
        fogApplied = false;
        RenderSettings.fog = prevFog;
        RenderSettings.fogMode = prevFogMode;
        RenderSettings.fogColor = prevFogColor;
        RenderSettings.fogStartDistance = prevFogStart;
        RenderSettings.fogEndDistance = prevFogEnd;
    }

    private void BuildSkyDome()
    {
        var shader = TreadShredShaders.Load(SkyShaderName, SkyShaderResource);
        if (shader == null)
            return;

        var mesh = BuildSkyDomeMesh(skyDomeRadius, 28, 14);
        createdMeshes.Add(mesh);

        var sunDir = new Vector3(0.26f, 0.10f, 0.96f).normalized;
        var mat = new Material(shader);
        mat.SetColor(HorizonColorId, biome.HorizonColor);
        mat.SetColor(ZenithColorId, biome.ZenithColor);
        mat.SetColor(GlowColorId, biome.GlowColor);
        mat.SetColor(GroundColorId, biome.MidTerrain * 0.65f);
        mat.SetColor(SmokeTintId, biome.SmokeTint);
        mat.SetVector(SunDirId, new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f));
        mat.SetFloat(CloudSpeedId, 0.022f);
        mat.SetFloat(GlowIntensityId, biome.GlowIntensity);
        createdMaterials.Add(mat);

        var dome = CreateMeshObject("BackdropSkyDome", mesh, mat, false);
        skyDomeTransform = dome.transform;
    }

    private void SyncSkyDome()
    {
        if (skyDomeTransform == null)
            return;
        var cam = ActiveCamera();
        if (cam != null)
        {
            var camPos = cam.transform.position;
            skyDomeTransform.position = new Vector3(camPos.x, floorY - 8f, camPos.z);
        }
        else
        {
            skyDomeTransform.position = new Vector3(arenaCenter.x, floorY - 8f, arenaCenter.z);
        }
    }

    private void BuildTerrain()
    {
        var innerMesh = BuildInnerTerrainMesh();
        createdMeshes.Add(innerMesh);

        innerTerrainMaterial = CreateInnerTerrainMaterial();
        CreateMeshObject("BackdropTerrainInner", innerMesh, innerTerrainMaterial, true);

        var outerMesh = BuildOuterRidgeMesh();
        createdMeshes.Add(outerMesh);

        var outerTexture = BuildOuterRidgeTexture();
        createdTextures.Add(outerTexture);

        var outerMat = CreateLitMaterial(Color.white, 0.02f, 0.14f, outerTexture);
        CreateMeshObject("BackdropTerrainOuter", outerMesh, outerMat, true);
    }

    private Material CreateInnerTerrainMaterial()
    {
        var floorMat = arenaFloorRenderer != null ? arenaFloorRenderer.sharedMaterial : null;
        Material mat;
        if (floorMat != null)
        {
            mat = new Material(floorMat)
            {
                name = "BackdropInnerGroundMat",
                enableInstancing = true
            };
        }
        else
        {
            mat = CreateLitMaterial(biome.InnerTint, 0.02f, 0.12f, null);
        }

        var groundTex = Resources.Load<Texture2D>(GroundRules.ResourcePath(currentGround));
        if (groundTex != null)
            mat.mainTexture = groundTex;
        mat.mainTextureScale = Vector2.one;
        mat.mainTextureOffset = Vector2.zero;

        if (!createdMaterials.Contains(mat))
            createdMaterials.Add(mat);
        return mat;
    }

    private void SyncInnerTerrainMaterialWithFloor()
    {
        if (innerTerrainMaterial == null || arenaFloorRenderer == null)
        {
            floorMaterialSynced = true;
            return;
        }
        floorSyncAttempts++;
        var floorMat = arenaFloorRenderer.sharedMaterial;
        if (floorMat == null)
        {
            if (floorSyncAttempts >= 3)
                floorMaterialSynced = true;
            return;
        }

        var floorTex = floorMat.mainTexture;
        if (floorMat != lastSyncedFloorMaterial || floorTex != lastSyncedFloorTexture)
        {
            lastSyncedFloorMaterial = floorMat;
            lastSyncedFloorTexture = floorTex;
            if (floorTex != null)
                innerTerrainMaterial.mainTexture = floorTex;
            if (floorMat.HasProperty(ColorId) && innerTerrainMaterial.HasProperty(ColorId))
                innerTerrainMaterial.SetColor(ColorId, floorMat.GetColor(ColorId));
            if (floorMat.HasProperty(GlossinessId) && innerTerrainMaterial.HasProperty(GlossinessId))
                innerTerrainMaterial.SetFloat(GlossinessId, floorMat.GetFloat(GlossinessId));
            if (floorMat.HasProperty(MetallicId) && innerTerrainMaterial.HasProperty(MetallicId))
                innerTerrainMaterial.SetFloat(MetallicId, floorMat.GetFloat(MetallicId));
            innerTerrainMaterial.mainTextureScale = Vector2.one;
            innerTerrainMaterial.mainTextureOffset = Vector2.zero;
        }

        if ((floorTex != null && floorTex.name == expectedFloorTextureName) || floorSyncAttempts >= 3)
            floorMaterialSynced = true;
    }

    private Mesh BuildInnerTerrainMesh()
    {
        var ringCount = 4 + InnerExtraDistances.Length;
        var cols = TerrainSectors + 1;
        var vertices = new Vector3[ringCount * cols];
        var uvs = new Vector2[ringCount * cols];
        var triangles = new int[(ringCount - 1) * TerrainSectors * 6];

        var floorSizeX = hasFloorBounds ? Mathf.Max(10f, floorBounds.size.x) : innerHalfX * 2f;
        var floorSizeZ = hasFloorBounds ? Mathf.Max(10f, floorBounds.size.z) : innerHalfZ * 2f;
        var floorMinX = hasFloorBounds ? floorBounds.min.x : arenaCenter.x - innerHalfX;
        var floorMinZ = hasFloorBounds ? floorBounds.min.z : arenaCenter.z - innerHalfZ;
        var uvScaleX = GroundRules.TilingX / floorSizeX;
        var uvScaleZ = GroundRules.TilingY / floorSizeZ;

        for (var s = 0; s <= TerrainSectors; s++)
        {
            var angle = (float)s / TerrainSectors * Mathf.PI * 2f;
            var dirX = Mathf.Cos(angle);
            var dirZ = Mathf.Sin(angle);
            var wallDist = PerimeterDistance(dirX, dirZ, innerHalfX, innerHalfZ);
            var floorDist = FloorEdgeDistance(dirX, dirZ, wallDist);
            var gap = Mathf.Max(0f, floorDist - wallDist);
            var bermInner = wallDist + Mathf.Max(1.6f, gap - 2.4f);
            var bermLip = wallDist + Mathf.Max(2.6f, gap - 0.55f);
            var bermCrest = Mathf.Max(bermLip + 1.8f, floorDist + 2.6f);
            var southMask = ComputeSouthMask(dirZ, 6f);

            for (var r = 0; r < ringCount; r++)
            {
                float radial;
                float worldY;
                if (r == 0)
                {
                    radial = wallDist;
                    worldY = floorY - 0.22f;
                }
                else if (r == 1)
                {
                    radial = bermInner;
                    worldY = floorY - 0.08f;
                }
                else if (r == 2)
                {
                    radial = bermLip;
                    var wx = arenaCenter.x + dirX * radial;
                    var wz = arenaCenter.z + dirZ * radial;
                    var n = ValueNoise(wx * 0.14f + terrainPhaseA, wz * 0.14f + terrainPhaseB);
                    worldY = floorY + Mathf.Lerp(-0.04f, 0.24f + n * 0.55f, southMask);
                }
                else if (r == 3)
                {
                    radial = bermCrest;
                    var wx = arenaCenter.x + dirX * radial;
                    var wz = arenaCenter.z + dirZ * radial;
                    var n = ValueNoise(wx * 0.11f + terrainPhaseA, wz * 0.11f - terrainPhaseB);
                    var n2 = ValueNoise(wx * 0.24f - 2.1f, wz * 0.24f + 3.7f);
                    worldY = floorY + Mathf.Lerp(-0.03f, 0.65f + n * 1.15f + n2 * 0.45f, southMask);
                }
                else
                {
                    var extra = InnerExtraDistances[r - 4];
                    var pos = SampleFloorOutwardPoint(angle, extra);
                    radial = Vector2.Distance(new Vector2(arenaCenter.x, arenaCenter.z), new Vector2(pos.x, pos.z));
                    worldY = SampleInnerTerrainHeight(pos.x, pos.z, extra, angle);
                }

                var worldX = arenaCenter.x + dirX * radial;
                var worldZ = arenaCenter.z + dirZ * radial;
                var idx = r * cols + s;
                vertices[idx] = new Vector3(worldX, worldY, worldZ);
                uvs[idx] = new Vector2((worldX - floorMinX) * uvScaleX, (worldZ - floorMinZ) * uvScaleZ);
            }
        }

        var ti = 0;
        for (var r = 0; r < ringCount - 1; r++)
        {
            for (var s = 0; s < TerrainSectors; s++)
            {
                var v00 = r * cols + s;
                var v01 = r * cols + s + 1;
                var v10 = (r + 1) * cols + s;
                var v11 = (r + 1) * cols + s + 1;

                triangles[ti++] = v00;
                triangles[ti++] = v01;
                triangles[ti++] = v11;
                triangles[ti++] = v00;
                triangles[ti++] = v11;
                triangles[ti++] = v10;
            }
        }

        var mesh = new Mesh
        {
            name = "BackdropTerrainInnerMesh",
            vertices = vertices,
            uv = uvs,
            triangles = triangles
        };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.UploadMeshData(true);
        return mesh;
    }

    private Mesh BuildOuterRidgeMesh()
    {
        var ringCount = OuterExtraDistances.Length;
        var cols = TerrainSectors + 1;
        var vertices = new Vector3[ringCount * cols];
        var uvs = new Vector2[ringCount * cols];
        var triangles = new int[(ringCount - 1) * TerrainSectors * 6];
        var minExtra = OuterExtraDistances[0];
        var spanExtra = OuterExtraDistances[ringCount - 1] - minExtra;

        for (var r = 0; r < ringCount; r++)
        {
            var extra = OuterExtraDistances[r];
            var v = (extra - minExtra) / spanExtra;
            for (var s = 0; s <= TerrainSectors; s++)
            {
                var u = (float)s / TerrainSectors;
                var angle = u * Mathf.PI * 2f;
                var pos = SampleFloorOutwardPoint(angle, extra);
                var y = SampleOuterRidgeHeight(pos.x, pos.z, extra, angle);
                if (r == 0)
                    y = SampleInnerTerrainHeight(pos.x, pos.z, extra, angle) - 1.6f;

                var idx = r * cols + s;
                vertices[idx] = new Vector3(pos.x, y, pos.z);
                uvs[idx] = new Vector2(u, v);
            }
        }

        var ti = 0;
        for (var r = 0; r < ringCount - 1; r++)
        {
            for (var s = 0; s < TerrainSectors; s++)
            {
                var v00 = r * cols + s;
                var v01 = r * cols + s + 1;
                var v10 = (r + 1) * cols + s;
                var v11 = (r + 1) * cols + s + 1;

                triangles[ti++] = v00;
                triangles[ti++] = v01;
                triangles[ti++] = v11;
                triangles[ti++] = v00;
                triangles[ti++] = v11;
                triangles[ti++] = v10;
            }
        }

        var mesh = new Mesh
        {
            name = "BackdropTerrainOuterMesh",
            vertices = vertices,
            uv = uvs,
            triangles = triangles
        };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.UploadMeshData(true);
        return mesh;
    }

    private float FloorEdgeDistance(float dirX, float dirZ, float wallDist)
    {
        if (!hasFloorBounds)
            return wallDist;
        var tx = dirX > 1e-4f ? (floorBounds.max.x - arenaCenter.x) / dirX
            : dirX < -1e-4f ? (floorBounds.min.x - arenaCenter.x) / dirX
            : 1e6f;
        var tz = dirZ > 1e-4f ? (floorBounds.max.z - arenaCenter.z) / dirZ
            : dirZ < -1e-4f ? (floorBounds.min.z - arenaCenter.z) / dirZ
            : 1e6f;
        var edge = Mathf.Max(0f, Mathf.Min(tx, tz));
        return Mathf.Clamp(edge, wallDist, wallDist + 16f);
    }

    private Vector3 SampleFloorOutwardPoint(float angle, float extraFromFloor)
    {
        var dirX = Mathf.Cos(angle);
        var dirZ = Mathf.Sin(angle);
        var wallDist = PerimeterDistance(dirX, dirZ, innerHalfX, innerHalfZ);
        var floorDist = FloorEdgeDistance(dirX, dirZ, wallDist);
        var circleBase = Mathf.Max(innerHalfX, innerHalfZ) + 4f;
        var morph = Mathf.Clamp01(extraFromFloor / 100f);
        var radial = Mathf.Lerp(floorDist, circleBase, morph * 0.65f) + extraFromFloor;

        var worldX = arenaCenter.x + dirX * radial;
        var worldZ = arenaCenter.z + dirZ * radial;
        var worldY = extraFromFloor <= 56f
            ? SampleInnerTerrainHeight(worldX, worldZ, extraFromFloor, angle)
            : SampleOuterRidgeHeight(worldX, worldZ, extraFromFloor, angle);
        return new Vector3(worldX, worldY, worldZ);
    }

    private static float PerimeterDistance(float dirX, float dirZ, float halfX, float halfZ)
    {
        var tx = Mathf.Abs(dirX) > 1e-4f ? halfX / Mathf.Abs(dirX) : 1e6f;
        var tz = Mathf.Abs(dirZ) > 1e-4f ? halfZ / Mathf.Abs(dirZ) : 1e6f;
        return Mathf.Min(tx, tz);
    }

    private float SampleInnerTerrainHeight(float worldX, float worldZ, float extraDist, float angle)
    {
        var dirZ = Mathf.Sin(angle);
        var southMask = ComputeSouthMask(dirZ, extraDist);
        var n1 = ValueNoise(worldX * 0.032f + terrainPhaseA, worldZ * 0.032f + terrainPhaseB);
        var n2 = ValueNoise(worldX * 0.075f - terrainPhaseB, worldZ * 0.075f + terrainPhaseA);
        var n3 = ValueNoise(worldX * 0.16f + 4.3f, worldZ * 0.16f - 2.7f);

        var bermFalloff = Mathf.Exp(-Mathf.Pow((extraDist - 3.5f) / 7.5f, 2f)) * (0.95f + n2 * 0.85f);
        var rollRamp = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((extraDist - 6f) / 48f));
        var rollingHills = (n1 * 4.8f + n2 * 2.1f + n3 * 0.7f - 1.1f) * rollRamp;
        var gentleSlope = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((extraDist - 24f) / 56f)) * 4.5f;

        return floorY + (bermFalloff + rollingHills + gentleSlope) * southMask;
    }

    private float SampleOuterRidgeHeight(float worldX, float worldZ, float extraDist, float angle)
    {
        var dirZ = Mathf.Sin(angle);
        var southMask = ComputeSouthMask(dirZ, extraDist);

        var baseInner = SampleInnerTerrainHeight(worldX, worldZ, Mathf.Min(extraDist, 64f), angle) - floorY;
        var ridgeRamp = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((extraDist - 46f) / 108f));

        var n1 = ValueNoise(worldX * 0.020f + terrainPhaseA, worldZ * 0.020f + terrainPhaseB);
        var n2 = ValueNoise(worldX * 0.052f - terrainPhaseB, worldZ * 0.052f + terrainPhaseA);

        var ridgeWave = 0.5f + 0.5f * Mathf.Sin(angle * 5f + terrainPhaseA + n1 * 2.1f);
        var jagged = 1f - Mathf.Abs(n2 * 2f - 1f);
        var shapedRidge = Mathf.Pow(Mathf.Clamp01(ridgeWave * 0.60f + jagged * 0.40f), biome.RidgeSharpness);

        var outerPeaks = shapedRidge * biome.RidgeHeight * ridgeRamp;
        var foothillLift = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((extraDist - 46f) / 28f)) * 2.4f;
        var rimWall = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((extraDist - 140f) / 92f)) * biome.RidgeHeight * 0.42f;
        var totalHeight = baseInner + (foothillLift + outerPeaks + rimWall) * southMask;
        return floorY + totalHeight;
    }

    private static float ComputeSouthMask(float dirZ, float outwardDist)
    {
        if (dirZ >= 0.05f)
            return 1f;
        var southFactor = Mathf.Clamp01((0.05f - dirZ) / 0.55f);
        var nearFloor = Mathf.Lerp(1f, 0.03f, southFactor);
        var farAllow = Mathf.Lerp(1f, 0.32f, southFactor);
        var distT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((outwardDist - 78f) / 65f));
        return Mathf.Lerp(nearFloor, farAllow, distT);
    }

    private Texture2D BuildOuterRidgeTexture()
    {
        var tex = new Texture2D(OuterTextureSize, OuterTextureSize, TextureFormat.RGBA32, true)
        {
            name = "BackdropOuterRidgeTex",
            wrapModeU = TextureWrapMode.Repeat,
            wrapModeV = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color32[OuterTextureSize * OuterTextureSize];
        var minExtra = OuterExtraDistances[0];
        var maxExtra = OuterExtraDistances[OuterExtraDistances.Length - 1];

        for (var py = 0; py < OuterTextureSize; py++)
        {
            var v = (py + 0.5f) / OuterTextureSize;
            var extra = Mathf.Lerp(minExtra, maxExtra, v);
            for (var px = 0; px < OuterTextureSize; px++)
            {
                var u = (px + 0.5f) / OuterTextureSize;
                var angle = u * Mathf.PI * 2f;
                var pos = SampleFloorOutwardPoint(angle, extra);
                var h = pos.y - floorY;

                var gritA = ValueNoise(pos.x * 0.09f + 11.3f, pos.z * 0.09f - 7.1f);
                var gritB = ValueNoise(pos.x * 0.27f - 3.7f, pos.z * 0.27f + 9.2f);
                var strataWave = 0.5f + 0.5f * Mathf.Sin(h * 0.85f + gritA * 2.8f);

                var ridgeT = Mathf.SmoothStep(0.05f, 0.78f, v);
                var elevT = Mathf.Clamp01((h - 3f) / Mathf.Max(1f, biome.RidgeHeight * 0.72f));

                var color = Color.Lerp(biome.MidTerrain, biome.RidgeColor, Mathf.Clamp01(ridgeT * 0.62f + elevT * 0.45f));

                var variation = (gritA * 0.6f + gritB * 0.4f - 0.5f) * 0.24f;
                color.r = Mathf.Clamp01(color.r + variation);
                color.g = Mathf.Clamp01(color.g + variation * 0.96f);
                color.b = Mathf.Clamp01(color.b + variation * 0.92f);

                if (biome.AccentMode == 0)
                {
                    color = Color.Lerp(color, biome.CrestAccent, strataWave * (0.28f + elevT * 0.36f));
                }
                else if (biome.AccentMode == 1)
                {
                    var ridgeLight = Mathf.SmoothStep(0.25f, 0.85f, strataWave * elevT + gritA * 0.35f);
                    color = Color.Lerp(color, biome.CrestAccent, ridgeLight * 0.35f);
                }
                else if (biome.AccentMode == 2)
                {
                    var snow = Mathf.SmoothStep(0.32f, 0.72f, elevT + (gritA - 0.5f) * 0.26f);
                    color = Color.Lerp(color, biome.CrestAccent, snow * 0.82f);
                }
                else if (biome.AccentMode == 3)
                {
                    var crack = Mathf.Clamp01(1f - Mathf.Abs(gritB - 0.5f) * 13f);
                    var glowZone = Mathf.SmoothStep(0.12f, 0.72f, v) * (1f - Mathf.SmoothStep(0.42f, 0.82f, elevT));
                    color = Color.Lerp(color, biome.CrestAccent, crack * glowZone * 0.68f);
                }

                pixels[py * OuterTextureSize + px] = color;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(true, true);
        return tex;
    }

    private static void EnsureSharedLandmarkAssets()
    {
        RegisterQuitHook();
        if (cachedWatchtowerMesh == null)
            cachedWatchtowerMesh = BuildWatchtowerMesh();
        if (cachedBunkerMesh == null)
            cachedBunkerMesh = BuildBunkerMesh();
        if (cachedRuinMesh == null)
            cachedRuinMesh = BuildRuinTowerMesh();
        if (cachedHedgehogMesh == null)
            cachedHedgehogMesh = BuildHedgehogMesh();
        if (cachedRockMesh == null)
            cachedRockMesh = BuildRockCragMesh();
        if (cachedHulkMesh == null)
            cachedHulkMesh = BuildTankHulkMesh();
        if (cachedConcreteTex == null)
            cachedConcreteTex = BuildSurfaceGrainTexture(0);
        if (cachedSteelTex == null)
            cachedSteelTex = BuildSurfaceGrainTexture(1);
        if (cachedRockTex == null)
            cachedRockTex = BuildSurfaceGrainTexture(2);
    }

    private static void EnsureSharedAtmosphereTextures()
    {
        RegisterQuitHook();
        if (cachedSmokeTex == null)
            cachedSmokeTex = BuildSoftSmokeTexture();
        if (cachedGlowTex == null)
            cachedGlowTex = BuildRadialGlowTexture();
        if (cachedFlameTex == null)
            cachedFlameTex = BuildFlameTongueTexture();
    }

    private void BuildLandmarks()
    {
        EnsureSharedLandmarkAssets();

        var concreteMat = CreateLitMaterial(biome.ConcreteColor, 0.02f, 0.22f, cachedConcreteTex);
        var steelMat = CreateLitMaterial(biome.SteelColor, 0.16f, 0.38f, cachedSteelTex);
        var rockMat = CreateLitMaterial(biome.RockColor, 0.01f, 0.16f, cachedRockTex);
        var hulkMat = CreateLitMaterial(biome.HulkColor, 0.14f, 0.32f, cachedSteelTex);

        var placedPositions = new List<Vector2>(112);
        var concreteCombines = new List<CombineInstance>(24);
        var steelCombines = new List<CombineInstance>(24);
        var rockCombines = new List<CombineInstance>(32);
        var hulkCombines = new List<CombineInstance>(10);
        burningAnchors.Clear();

        PlaceLandmarkGroup("BackdropTankTrap", cachedHedgehogMesh, steelCombines, 22, 4.5f, 20f, 0.92f, 1.32f, 3.2f, 0.10f, true, false, placedPositions);
        PlaceLandmarkGroup("BackdropBunker", cachedBunkerMesh, concreteCombines, 8, 9f, 36f, 0.95f, 1.42f, 7.5f, 0.22f, false, false, placedPositions);
        PlaceLandmarkGroup("BackdropArmorHulk", cachedHulkMesh, hulkCombines, 8, 10f, 44f, 0.92f, 1.18f, 8.5f, 0.15f, false, true, placedPositions);
        PlaceLandmarkGroup("BackdropWatchtower", cachedWatchtowerMesh, concreteCombines, 6, 16f, 60f, 0.95f, 1.38f, 12f, 0.30f, false, false, placedPositions);
        PlaceLandmarkGroup("BackdropRuinTower", cachedRuinMesh, concreteCombines, 8, 20f, 74f, 0.92f, 1.52f, 11f, 0.30f, false, false, placedPositions);
        PlaceLandmarkGroup("BackdropRockCrag", cachedRockMesh, rockCombines, 30, 8f, 122f, 1.1f, 3.4f, 6.2f, 0.42f, false, false, placedPositions);

        BuildCombinedLandmarkMesh("BackdropLandmarksSteel", "BackdropLandmarksSteelMesh", steelCombines, steelMat);
        BuildCombinedLandmarkMesh("BackdropLandmarksConcrete", "BackdropLandmarksConcreteMesh", concreteCombines, concreteMat);
        BuildCombinedLandmarkMesh("BackdropLandmarksHulk", "BackdropLandmarksHulkMesh", hulkCombines, hulkMat);
        BuildCombinedLandmarkMesh("BackdropLandmarksRock", "BackdropLandmarksRockMesh", rockCombines, rockMat);
    }

    private void PlaceLandmarkGroup(
        string objectName,
        Mesh sharedMesh,
        List<CombineInstance> targetCombines,
        int targetCount,
        float minOutward,
        float maxOutward,
        float minScale,
        float maxScale,
        float minSpacing,
        float sinkDepth,
        bool clusterPairs,
        bool recordBurningSites,
        List<Vector2> placedPositions)
    {
        var placed = 0;
        var attempts = targetCount * 9;
        var minSpacingSq = minSpacing * minSpacing;

        for (var a = 0; a < attempts && placed < targetCount; a++)
        {
            var angle = SampleVistaAngle();
            var outward = NextRange(minOutward, maxOutward);
            var pos = SampleFloorOutwardPoint(angle, outward);

            if (IsInSouthCameraCorridor(pos.x, pos.z))
                continue;

            var flat = new Vector2(pos.x, pos.z);
            if (!HasClearance(flat, minSpacingSq, placedPositions))
                continue;

            var scale = NextRange(minScale, maxScale);
            var worldPos = new Vector3(pos.x, pos.y - sinkDepth * scale, pos.z);
            var yaw = NextRange(0f, 360f);
            var tiltX = objectName == "BackdropArmorHulk" ? NextRange(-10f, 10f) : NextRange(-4f, 4f);
            var tiltZ = objectName == "BackdropArmorHulk" ? NextRange(-10f, 10f) : NextRange(-4f, 4f);

            targetCombines.Add(new CombineInstance
            {
                mesh = sharedMesh,
                transform = Matrix4x4.TRS(worldPos, Quaternion.Euler(tiltX, yaw, tiltZ), Vector3.one * scale)
            });
            placedPositions.Add(flat);
            placed++;

            if (recordBurningSites && burningAnchors.Count < BurningSiteCount && outward <= 36f && Mathf.Sin(angle) > 0.25f)
                burningAnchors.Add(new Vector3(pos.x, pos.y, pos.z));

            if (clusterPairs && placed < targetCount && NextFloat() < 0.65f)
            {
                var sideAngle = angle + (NextFloat() < 0.5f ? 0.06f : -0.06f);
                var neighborPos = SampleFloorOutwardPoint(sideAngle, outward + NextRange(-1.0f, 1.6f));
                var neighborFlat = new Vector2(neighborPos.x, neighborPos.z);
                if (!IsInSouthCameraCorridor(neighborPos.x, neighborPos.z) && HasClearance(neighborFlat, minSpacingSq * 0.45f, placedPositions))
                {
                    var nScale = NextRange(minScale, maxScale);
                    targetCombines.Add(new CombineInstance
                    {
                        mesh = sharedMesh,
                        transform = Matrix4x4.TRS(
                            new Vector3(neighborPos.x, neighborPos.y - sinkDepth * nScale, neighborPos.z),
                            Quaternion.Euler(NextRange(-5f, 5f), NextRange(0f, 360f), NextRange(-5f, 5f)),
                            Vector3.one * nScale)
                    });
                    placedPositions.Add(neighborFlat);
                    placed++;
                }
            }
        }
    }

    private void BuildCombinedLandmarkMesh(string objectName, string meshName, List<CombineInstance> combines, Material material)
    {
        if (combines.Count == 0)
            return;
        var combined = new Mesh { name = meshName };
        combined.CombineMeshes(combines.ToArray(), true, true);
        combined.RecalculateBounds();
        combined.UploadMeshData(true);
        createdMeshes.Add(combined);
        CreateMeshObject(objectName, combined, material, true);
    }

    private float SampleVistaAngle()
    {
        return NextRange(-0.20f, Mathf.PI + 0.20f);
    }

    private bool IsInSouthCameraCorridor(float worldX, float worldZ)
    {
        if (worldZ < arenaCenter.z - innerHalfZ + 1f && Mathf.Abs(worldX - arenaCenter.x) < innerHalfX + 38f)
            return true;
        return false;
    }

    private static bool HasClearance(Vector2 candidate, float minSpacingSq, List<Vector2> existing)
    {
        for (var i = 0; i < existing.Count; i++)
        {
            if ((existing[i] - candidate).sqrMagnitude < minSpacingSq)
                return false;
        }
        return true;
    }

    private void BuildAtmosphereFX()
    {
        var decalShader = TreadShredShaders.Load(DecalShaderName, DecalShaderResource);
        if (decalShader == null)
            return;

        var quadMesh = TreadShredPrimitives.UnitQuad();
        EnsureSharedAtmosphereTextures();

        var smokeMat = new Material(decalShader)
        {
            name = "BackdropSmokeMat",
            mainTexture = cachedSmokeTex,
            color = Color.white,
            enableInstancing = true
        };
        createdMaterials.Add(smokeMat);

        var glowMat = new Material(decalShader)
        {
            name = "BackdropHorizonGlowMat",
            mainTexture = cachedGlowTex,
            color = Color.white,
            enableInstancing = true
        };
        createdMaterials.Add(glowMat);

        var flameMat = new Material(decalShader)
        {
            name = "BackdropFlameMat",
            mainTexture = cachedFlameTex,
            color = Color.white,
            enableInstancing = true
        };
        createdMaterials.Add(flameMat);

        while (burningAnchors.Count < BurningSiteCount)
        {
            var t = (burningAnchors.Count + 0.5f) / BurningSiteCount;
            var angle = Mathf.Lerp(0.35f, Mathf.PI - 0.35f, t);
            var dist = NextRange(14f, 32f);
            burningAnchors.Add(SampleFloorOutwardPoint(angle, dist));
        }

        burningSites = new BurningSite[burningAnchors.Count];
        for (var i = 0; i < burningAnchors.Count; i++)
        {
            var anchor = burningAnchors[i];

            var emberObj = CreateMeshObject("BackdropEmberBed", quadMesh, glowMat, false);
            emberObj.transform.position = anchor + Vector3.up * 0.12f;
            emberObj.transform.rotation = Quaternion.Euler(90f, NextRange(0f, 360f), 0f);

            var outerObj = CreateMeshObject("BackdropFireCore", quadMesh, flameMat, false);
            var innerObj = CreateMeshObject("BackdropFireCore", quadMesh, flameMat, false);

            burningSites[i] = new BurningSite
            {
                OuterFlame = outerObj.transform,
                OuterRenderer = outerObj.GetComponent<MeshRenderer>(),
                InnerFlame = innerObj.transform,
                InnerRenderer = innerObj.GetComponent<MeshRenderer>(),
                EmberBed = emberObj.transform,
                EmberRenderer = emberObj.GetComponent<MeshRenderer>(),
                BasePosition = anchor,
                FlameScale = NextRange(3.2f, 4.6f),
                EmberScale = NextRange(7.5f, 10.5f),
                Phase = NextRange(0f, Mathf.PI * 2f),
                Speed = NextRange(4.8f, 7.2f)
            };
        }

        smokeWisps = new SmokeWisp[SmokePlumeCount * WispsPerPlume];
        var wispIndex = 0;
        for (var p = 0; p < SmokePlumeCount; p++)
        {
            Vector3 anchor;
            if (p < burningAnchors.Count)
            {
                anchor = burningAnchors[p];
            }
            else
            {
                var t = (p - burningAnchors.Count + 0.5f) / Mathf.Max(1, SmokePlumeCount - burningAnchors.Count);
                var angle = Mathf.Lerp(0.14f, Mathf.PI - 0.14f, t) + NextRange(-0.14f, 0.14f);
                var dist = NextRange(34f, 84f);
                anchor = SampleFloorOutwardPoint(angle, dist);
            }

            var plumeHeight = NextRange(22f, 36f);
            var windDrift = new Vector3(NextRange(6f, 13f), 0f, NextRange(-3f, 5f));
            var baseCol = Color.Lerp(biome.SmokeTint, new Color(0.16f, 0.15f, 0.15f), 0.40f);

            for (var w = 0; w < WispsPerPlume; w++)
            {
                var obj = CreateMeshObject("BackdropSmokePlume", quadMesh, smokeMat, false);
                var rend = obj.GetComponent<MeshRenderer>();
                smokeWisps[wispIndex++] = new SmokeWisp
                {
                    Transform = obj.transform,
                    Renderer = rend,
                    BasePosition = anchor + new Vector3(NextRange(-1.2f, 1.2f), 1.4f, NextRange(-1.2f, 1.2f)),
                    DriftVector = windDrift,
                    RiseHeight = plumeHeight,
                    BaseScale = NextRange(3.8f, 5.8f),
                    EndScale = NextRange(11.5f, 17.5f),
                    Phase = (w + NextRange(0f, 0.35f)) / WispsPerPlume,
                    Speed = NextRange(0.068f, 0.098f),
                    SwayAmp = NextRange(0.8f, 2.0f),
                    SwayFreq = NextRange(1.4f, 2.5f),
                    RollAngle = NextRange(0f, 360f),
                    PeakAlpha = NextRange(0.24f, 0.36f),
                    BaseColor = baseCol
                };
            }
        }

        horizonFlashes = new HorizonFlash[HorizonFlashCount];
        for (var i = 0; i < HorizonFlashCount; i++)
        {
            var t = (i + 0.5f) / HorizonFlashCount;
            var angle = Mathf.Lerp(0.10f, Mathf.PI - 0.10f, t) + NextRange(-0.10f, 0.10f);
            var dist = NextRange(145f, 205f);
            var pos = SampleFloorOutwardPoint(angle, dist);
            pos.y += NextRange(6f, 16f);

            var obj = CreateMeshObject("BackdropHorizonFlash", quadMesh, glowMat, false);
            obj.transform.position = pos;
            var rend = obj.GetComponent<MeshRenderer>();

            var cycle = NextRange(3.2f, 7.2f);
            horizonFlashes[i] = new HorizonFlash
            {
                Transform = obj.transform,
                Renderer = rend,
                Timer = NextRange(0f, cycle),
                CycleDuration = cycle,
                BaseScale = NextRange(30f, 52f),
                PeakAlpha = NextRange(0.34f, 0.54f),
                DoubleShot = NextFloat() < 0.45f ? 1f : 0f,
                FlashColor = Color.Lerp(biome.GlowColor, new Color(1f, 0.70f, 0.30f), 0.35f)
            };
        }
    }

    private void UpdateAtmosphereAndBillboards(float dt, bool forceMpb)
    {
        var cam = ActiveCamera();
        var hasCam = cam != null;
        var camRot = hasCam ? cam.transform.rotation : Quaternion.identity;

        distantMpbAccumulator += dt;
        var updateDistantMpb = forceMpb || distantMpbAccumulator >= DistantMpbInterval;
        if (updateDistantMpb)
            distantMpbAccumulator = dt > 0f ? distantMpbAccumulator % DistantMpbInterval : 0f;

        if (burningSites != null)
        {
            for (var i = 0; i < burningSites.Length; i++)
            {
                var b = burningSites[i];
                b.Phase += dt * b.Speed;
                burningSites[i] = b;

                var flicker = 0.84f + 0.16f * Mathf.Sin(b.Phase * 1.37f) + 0.10f * Mathf.Sin(b.Phase * 3.11f);
                var sway = Mathf.Sin(b.Phase * 1.15f) * 0.25f;
                var lean = Mathf.Sin(b.Phase * 1.45f) * 8f;

                var outerW = b.FlameScale * (0.90f + 0.14f * flicker);
                var outerH = b.FlameScale * (1.28f + 0.24f * flicker);
                var outerPos = b.BasePosition + new Vector3(sway, outerH * 0.44f + 0.4f, 0f);
                if (hasCam)
                    b.OuterFlame.SetPositionAndRotation(outerPos, camRot * Quaternion.Euler(0f, 0f, lean));
                else
                    b.OuterFlame.position = outerPos;
                b.OuterFlame.localScale = new Vector3(outerW, outerH, 1f);
                runtimeBlock.Clear();
                runtimeBlock.SetColor(ColorId, new Color(1f, 0.36f + 0.10f * flicker, 0.06f, 0.78f));
                b.OuterRenderer.SetPropertyBlock(runtimeBlock);

                var innerW = outerW * 0.56f;
                var innerH = outerH * 0.68f;
                var innerPos = b.BasePosition + new Vector3(sway * 0.6f, innerH * 0.42f + 0.45f, 0f);
                if (hasCam)
                    b.InnerFlame.SetPositionAndRotation(innerPos, camRot * Quaternion.Euler(0f, 0f, -lean * 0.7f));
                else
                    b.InnerFlame.position = innerPos;
                b.InnerFlame.localScale = new Vector3(innerW, innerH, 1f);
                runtimeBlock.Clear();
                runtimeBlock.SetColor(ColorId, new Color(1f, 0.84f, 0.38f, 0.88f));
                b.InnerRenderer.SetPropertyBlock(runtimeBlock);

                var emberScale = b.EmberScale * (0.94f + 0.10f * flicker);
                b.EmberBed.localScale = new Vector3(emberScale, emberScale, 1f);
                runtimeBlock.Clear();
                runtimeBlock.SetColor(ColorId, new Color(1f, 0.42f, 0.08f, 0.42f + 0.16f * flicker));
                b.EmberRenderer.SetPropertyBlock(runtimeBlock);
            }
        }

        if (smokeWisps != null)
        {
            for (var i = 0; i < smokeWisps.Length; i++)
            {
                var w = smokeWisps[i];
                w.Phase += dt * w.Speed;
                if (w.Phase >= 1f)
                    w.Phase -= 1f;
                smokeWisps[i] = w;

                var p = w.Phase;
                var sway = Mathf.Sin(p * Mathf.PI * 2f * w.SwayFreq + w.RollAngle) * w.SwayAmp * p;
                var pos = w.BasePosition
                    + Vector3.up * (w.RiseHeight * p)
                    + w.DriftVector * (p * p)
                    + new Vector3(sway, 0f, 0f);

                if (hasCam)
                    w.Transform.SetPositionAndRotation(pos, camRot * Quaternion.Euler(0f, 0f, w.RollAngle + p * 28f));
                else
                    w.Transform.position = pos;

                var scale = Mathf.Lerp(w.BaseScale, w.EndScale, p);
                w.Transform.localScale = new Vector3(scale, scale, 1f);

                if (updateDistantMpb)
                {
                    var col = w.BaseColor;
                    col.a = Mathf.Sin(p * Mathf.PI) * w.PeakAlpha;
                    runtimeBlock.Clear();
                    runtimeBlock.SetColor(ColorId, col);
                    w.Renderer.SetPropertyBlock(runtimeBlock);
                }
            }
        }

        if (horizonFlashes != null)
        {
            for (var i = 0; i < horizonFlashes.Length; i++)
            {
                var f = horizonFlashes[i];
                f.Timer += dt;
                if (f.Timer >= f.CycleDuration)
                    f.Timer -= f.CycleDuration;
                horizonFlashes[i] = f;

                var intensity = EvaluateFlashEnvelope(f.Timer);
                if (f.DoubleShot > 0.5f)
                    intensity = Mathf.Max(intensity, EvaluateFlashEnvelope(f.Timer - 0.32f) * 0.85f);

                if (intensity <= 0.001f)
                {
                    if (f.Renderer.enabled)
                        f.Renderer.enabled = false;
                    continue;
                }

                var becameActive = !f.Renderer.enabled;
                if (becameActive)
                    f.Renderer.enabled = true;

                if (hasCam)
                    f.Transform.rotation = camRot;
                var scale = f.BaseScale * (0.85f + intensity * 0.55f);
                f.Transform.localScale = new Vector3(scale, scale * 0.72f, 1f);

                if (updateDistantMpb || becameActive)
                {
                    var col = Color.Lerp(f.FlashColor, new Color(1f, 0.90f, 0.65f), intensity * 0.45f);
                    col.a = Mathf.Clamp01(intensity * f.PeakAlpha);
                    runtimeBlock.Clear();
                    runtimeBlock.SetColor(ColorId, col);
                    f.Renderer.SetPropertyBlock(runtimeBlock);
                }
            }
        }
    }

    private static float EvaluateFlashEnvelope(float elapsed)
    {
        if (elapsed < 0f || elapsed > 0.65f)
            return 0f;
        if (elapsed < 0.08f)
            return elapsed / 0.08f;
        var decay = 1f - (elapsed - 0.08f) / 0.57f;
        return decay * decay;
    }

    private GameObject CreateMeshObject(string objectName, Mesh mesh, Material material, bool useProbes)
    {
        var obj = new GameObject(objectName);
        obj.transform.SetParent(transform, false);
        obj.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = obj.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = useProbes ? LightProbeUsage.BlendProbes : LightProbeUsage.Off;
        renderer.reflectionProbeUsage = useProbes ? ReflectionProbeUsage.BlendProbes : ReflectionProbeUsage.Off;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        return obj;
    }

    private Material CreateLitMaterial(Color color, float metallic, float glossiness, Texture2D mainTexture)
    {
        var shader = TreadShredShaders.Load("Standard", null, "TreadShred/SparkUnlit") ?? Resources.Load<Shader>(SparkShaderResource);
        var mat = new Material(shader)
        {
            color = color,
            mainTexture = mainTexture,
            enableInstancing = true
        };
        if (mat.HasProperty(MetallicId))
            mat.SetFloat(MetallicId, metallic);
        if (mat.HasProperty(GlossinessId))
            mat.SetFloat(GlossinessId, glossiness);
        createdMaterials.Add(mat);
        return mat;
    }

    private static Texture2D BuildSurfaceGrainTexture(int style)
    {
        var tex = new Texture2D(SurfaceTextureSize, SurfaceTextureSize, TextureFormat.RGBA32, true)
        {
            name = "BackdropSurfaceTex" + style,
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear
        };
        var pixels = new Color32[SurfaceTextureSize * SurfaceTextureSize];
        for (var y = 0; y < SurfaceTextureSize; y++)
        {
            for (var x = 0; x < SurfaceTextureSize; x++)
            {
                var n1 = ValueNoise(x * 0.12f + style * 7.3f, y * 0.12f + 2.1f);
                var n2 = ValueNoise(x * 0.31f - 4.2f, y * 0.31f + style * 5.7f);
                float lum;
                if (style == 0)
                {
                    var seam = (y % 32 == 0 || y % 32 == 1) ? -0.10f : 0f;
                    lum = 0.78f + (n1 * 0.6f + n2 * 0.4f - 0.5f) * 0.34f + seam;
                }
                else if (style == 1)
                {
                    var streak = ValueNoise(x * 0.06f, y * 0.28f + 1.5f);
                    var panel = (x % 32 == 0 || y % 32 == 0) ? -0.12f : 0f;
                    lum = 0.76f + (streak * 0.55f + n2 * 0.45f - 0.5f) * 0.38f + panel;
                }
                else
                {
                    var strata = 0.5f + 0.5f * Mathf.Sin(y * 0.22f + n1 * 4.5f);
                    lum = 0.72f + (strata * 0.5f + n2 * 0.5f - 0.5f) * 0.46f;
                }
                var c = (byte)(Mathf.Clamp01(lum) * 255f);
                pixels[y * SurfaceTextureSize + x] = new Color32(c, c, c, 255);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(true, true);
        return tex;
    }

    private static Mesh BuildSkyDomeMesh(float radius, int segments, int rings)
    {
        var cols = segments + 1;
        var vertices = new Vector3[(rings + 1) * cols];
        var triangles = new int[rings * segments * 6];
        var maxPhi = Mathf.PI * 0.5f + 0.38f;

        for (var r = 0; r <= rings; r++)
        {
            var phi = (float)r / rings * maxPhi;
            var sinPhi = Mathf.Sin(phi);
            var cosPhi = Mathf.Cos(phi);
            for (var s = 0; s <= segments; s++)
            {
                var theta = (float)s / segments * Mathf.PI * 2f;
                var x = sinPhi * Mathf.Cos(theta) * radius;
                var y = cosPhi * radius;
                var z = sinPhi * Mathf.Sin(theta) * radius;
                vertices[r * cols + s] = new Vector3(x, y, z);
            }
        }

        var ti = 0;
        for (var r = 0; r < rings; r++)
        {
            for (var s = 0; s < segments; s++)
            {
                var v00 = r * cols + s;
                var v01 = r * cols + s + 1;
                var v10 = (r + 1) * cols + s;
                var v11 = (r + 1) * cols + s + 1;
                triangles[ti++] = v00;
                triangles[ti++] = v11;
                triangles[ti++] = v01;
                triangles[ti++] = v00;
                triangles[ti++] = v10;
                triangles[ti++] = v11;
            }
        }

        var mesh = new Mesh
        {
            name = "BackdropSkyDomeMesh",
            vertices = vertices,
            triangles = triangles
        };
        mesh.RecalculateBounds();
        mesh.UploadMeshData(true);
        return mesh;
    }

    private static Mesh BuildWatchtowerMesh()
    {
        var b = new MeshBuilder();
        b.AddBox(new Vector3(0f, 0.5f, 0f), new Vector3(3.4f, 1.0f, 3.4f), Vector3.zero);
        b.AddBox(new Vector3(-1.05f, 3.1f, -1.05f), new Vector3(0.42f, 4.6f, 0.42f), new Vector3(-5f, 0f, 5f));
        b.AddBox(new Vector3( 1.05f, 3.1f, -1.05f), new Vector3(0.42f, 4.6f, 0.42f), new Vector3(-5f, 0f, -5f));
        b.AddBox(new Vector3(-1.05f, 3.1f,  1.05f), new Vector3(0.42f, 4.6f, 0.42f), new Vector3(5f, 0f, 5f));
        b.AddBox(new Vector3( 1.05f, 3.1f,  1.05f), new Vector3(0.42f, 4.6f, 0.42f), new Vector3(5f, 0f, -5f));
        b.AddBox(new Vector3(0f, 3.2f, 0f), new Vector3(2.3f, 0.25f, 2.3f), Vector3.zero);
        b.AddBox(new Vector3(0f, 6.2f, 0f), new Vector3(3.0f, 1.8f, 3.0f), Vector3.zero);
        b.AddBox(new Vector3(0f, 7.35f, 0f), new Vector3(3.5f, 0.42f, 3.5f), Vector3.zero);
        b.AddBox(new Vector3(0.95f, 8.8f, 0.65f), new Vector3(0.14f, 2.8f, 0.14f), Vector3.zero);
        return b.ToMesh("BackdropWatchtowerMesh");
    }

    private static Mesh BuildBunkerMesh()
    {
        var b = new MeshBuilder();
        b.AddFrustum(Vector3.zero, 3.6f, 2.7f, 1.85f, 6, Vector3.zero);
        b.AddBox(new Vector3(0f, 2.05f, 0f), new Vector3(4.3f, 0.45f, 3.5f), Vector3.zero);
        b.AddBox(new Vector3(0f, 1.35f, -1.95f), new Vector3(2.4f, 0.55f, 0.7f), Vector3.zero);
        b.AddFrustum(new Vector3(0.85f, 2.25f, 0.45f), 0.55f, 0.42f, 0.55f, 6, Vector3.zero);
        return b.ToMesh("BackdropBunkerMesh");
    }

    private static Mesh BuildRuinTowerMesh()
    {
        var b = new MeshBuilder();
        b.AddBox(new Vector3(0f, 0.45f, 0f), new Vector3(3.8f, 0.9f, 3.2f), Vector3.zero);
        b.AddFrustum(new Vector3(-0.3f, 0.8f, 0f), 1.35f, 0.95f, 6.2f, 6, new Vector3(2f, 0f, -3f), 0.2f, 0.1f);
        b.AddBox(new Vector3(1.1f, 2.7f, 0.4f), new Vector3(1.1f, 4.4f, 1.0f), new Vector3(-4f, 12f, 6f));
        b.AddBox(new Vector3(-0.5f, 7.6f, 0.15f), new Vector3(0.2f, 2.4f, 0.2f), new Vector3(18f, 10f, -22f));
        b.AddBox(new Vector3(0.25f, 7.2f, -0.35f), new Vector3(0.18f, 2.1f, 0.18f), new Vector3(-14f, 20f, 16f));
        b.AddFrustum(new Vector3(0.2f, 6.6f, 0.4f), 1.45f, 0.35f, 0.7f, 8, new Vector3(48f, -25f, 12f));
        return b.ToMesh("BackdropRuinTowerMesh");
    }

    private static Mesh BuildHedgehogMesh()
    {
        var b = new MeshBuilder();
        b.AddBox(new Vector3(0f, 0.88f, 0f), new Vector3(0.26f, 2.45f, 0.26f), new Vector3(42f, 0f, 34f));
        b.AddBox(new Vector3(0f, 0.88f, 0f), new Vector3(0.26f, 2.45f, 0.26f), new Vector3(-42f, 120f, 34f));
        b.AddBox(new Vector3(0f, 0.88f, 0f), new Vector3(0.26f, 2.45f, 0.26f), new Vector3(42f, 240f, -34f));
        return b.ToMesh("BackdropHedgehogMesh");
    }

    private static Mesh BuildRockCragMesh()
    {
        var b = new MeshBuilder();
        b.AddRockSpire(Vector3.zero, 2.1f, 1.75f, 2.9f, new Vector3(3f, 12f, -4f), 101u);
        b.AddRockSpire(new Vector3(1.35f, -0.1f, 0.65f), 1.45f, 1.3f, 1.9f, new Vector3(-6f, 74f, 8f), 207u);
        b.AddRockSpire(new Vector3(-1.2f, -0.1f, -0.55f), 1.25f, 1.15f, 1.5f, new Vector3(5f, 185f, -9f), 319u);
        return b.ToMesh("BackdropRockCragMesh");
    }

    private static Mesh BuildTankHulkMesh()
    {
        var b = new MeshBuilder();
        b.AddBox(new Vector3(0f, 0.68f, 0f), new Vector3(2.55f, 0.85f, 4.1f), Vector3.zero);
        b.AddBox(new Vector3(-1.35f, 0.48f, 0f), new Vector3(0.55f, 0.78f, 4.35f), Vector3.zero);
        b.AddBox(new Vector3( 1.35f, 0.48f, 0f), new Vector3(0.55f, 0.78f, 4.35f), Vector3.zero);
        b.AddFrustum(new Vector3(0.15f, 1.05f, 0.1f), 1.15f, 0.88f, 0.72f, 6, new Vector3(6f, 28f, -11f));
        b.AddBox(new Vector3(0.95f, 1.42f, 1.65f), new Vector3(0.24f, 0.24f, 2.95f), new Vector3(12f, 28f, 0f));
        return b.ToMesh("BackdropArmorHulkMesh");
    }

    private static Texture2D BuildSoftSmokeTexture()
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "BackdropSmokeTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var pixels = new Color32[size * size];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var nx = (x + 0.5f) / size * 2f - 1f;
                var ny = (y + 0.5f) / size * 2f - 1f;
                var dist = Mathf.Sqrt(nx * nx + ny * ny);
                var n1 = ValueNoise(x * 0.14f + 2.3f, y * 0.14f + 5.1f);
                var n2 = ValueNoise(x * 0.29f - 4.7f, y * 0.29f + 1.9f);
                var radial = Mathf.Clamp01(1f - dist);
                var alpha = Mathf.Clamp01(radial * radial * (0.55f + 0.45f * (n1 * 0.65f + n2 * 0.35f)));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static Texture2D BuildRadialGlowTexture()
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "BackdropGlowTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var pixels = new Color32[size * size];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var nx = (x + 0.5f) / size * 2f - 1f;
                var ny = (y + 0.5f) / size * 2f - 1f;
                var d = Mathf.Sqrt(nx * nx + ny * ny);
                var falloff = Mathf.Clamp01(1f - d);
                var alpha = falloff * falloff * falloff;
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static Texture2D BuildFlameTongueTexture()
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "BackdropFlameTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var pixels = new Color32[size * size];
        for (var y = 0; y < size; y++)
        {
            var ny = (y + 0.5f) / size;
            var halfWidth = Mathf.Lerp(0.72f, 0.14f, Mathf.Pow(ny, 0.85f));
            for (var x = 0; x < size; x++)
            {
                var nx = Mathf.Abs((x + 0.5f) / size * 2f - 1f);
                var wisp = ValueNoise(x * 0.18f + 3.1f, y * 0.16f - 1.4f);
                var shapeX = Mathf.Clamp01(1f - nx / Mathf.Max(0.05f, halfWidth + (wisp - 0.5f) * 0.28f));
                var shapeY = Mathf.SmoothStep(0f, 0.18f, ny) * (1f - Mathf.SmoothStep(0.55f, 1.0f, ny));
                var alpha = Mathf.Clamp01(shapeX * shapeX * shapeY * (0.75f + 0.45f * wisp));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static BiomeConfig BiomeForGround(int ground)
    {
        switch (ground)
        {
            case 1:
                return new BiomeConfig(
                    Color.white,
                    Hex(0x88, 0x7A, 0x5A),
                    Hex(0x6C, 0x5B, 0x43),
                    Hex(0xB4, 0x9B, 0x6F),
                    Hex(0x5A, 0x45, 0x31),
                    Hex(0x18, 0x1E, 0x28),
                    Hex(0xE8, 0x80, 0x34),
                    Hex(0x5C, 0x4B, 0x39),
                    Hex(0x24, 0x21, 0x1E),
                    Hex(0x9A, 0x8F, 0x7B),
                    Hex(0x7C, 0x74, 0x67),
                    Hex(0x94, 0x80, 0x61),
                    Hex(0x74, 0x6B, 0x5B),
                    30f, 1.15f, 0.78f, 0);
            case 2:
                return new BiomeConfig(
                    Color.white,
                    Hex(0x68, 0x60, 0x45),
                    Hex(0x4E, 0x49, 0x38),
                    Hex(0x8A, 0x7A, 0x58),
                    Hex(0x48, 0x3E, 0x30),
                    Hex(0x15, 0x1B, 0x23),
                    Hex(0xDC, 0x6B, 0x2A),
                    Hex(0x47, 0x41, 0x35),
                    Hex(0x1E, 0x20, 0x1E),
                    Hex(0x8A, 0x87, 0x79),
                    Hex(0x6E, 0x6E, 0x65),
                    Hex(0x7C, 0x74, 0x5E),
                    Hex(0x68, 0x65, 0x56),
                    26f, 1.05f, 0.74f, 1);
            case 3:
                return new BiomeConfig(
                    Color.white,
                    Hex(0x65, 0x53, 0x46),
                    Hex(0x4B, 0x3E, 0x37),
                    Hex(0x88, 0x68, 0x52),
                    Hex(0x4D, 0x32, 0x28),
                    Hex(0x14, 0x16, 0x20),
                    Hex(0xE8, 0x5C, 0x26),
                    Hex(0x4A, 0x36, 0x2E),
                    Hex(0x1D, 0x1A, 0x1A),
                    Hex(0x86, 0x7E, 0x77),
                    Hex(0x6E, 0x64, 0x60),
                    Hex(0x79, 0x67, 0x5C),
                    Hex(0x6A, 0x5D, 0x56),
                    28f, 1.20f, 0.86f, 1);
            case 4:
                return new BiomeConfig(
                    Color.white,
                    Hex(0x76, 0x6E, 0x63),
                    Hex(0x58, 0x56, 0x54),
                    Hex(0x98, 0x92, 0x8A),
                    Hex(0x52, 0x48, 0x40),
                    Hex(0x17, 0x1F, 0x2A),
                    Hex(0xDC, 0x7C, 0x34),
                    Hex(0x52, 0x4B, 0x46),
                    Hex(0x21, 0x23, 0x26),
                    Hex(0x96, 0x92, 0x8C),
                    Hex(0x72, 0x76, 0x7C),
                    Hex(0x84, 0x7F, 0x78),
                    Hex(0x6C, 0x6F, 0x72),
                    27f, 1.10f, 0.72f, 1);
            case 5:
                return new BiomeConfig(
                    Color.white,
                    Hex(0x82, 0x66, 0x4E),
                    Hex(0x64, 0x4D, 0x3D),
                    Hex(0xAE, 0x84, 0x60),
                    Hex(0x5E, 0x40, 0x2E),
                    Hex(0x1A, 0x19, 0x26),
                    Hex(0xEC, 0x72, 0x2C),
                    Hex(0x5C, 0x44, 0x35),
                    Hex(0x23, 0x1D, 0x1E),
                    Hex(0x94, 0x84, 0x74),
                    Hex(0x76, 0x69, 0x60),
                    Hex(0x92, 0x75, 0x5D),
                    Hex(0x72, 0x63, 0x58),
                    33f, 1.25f, 0.82f, 0);
            case 6:
                return new BiomeConfig(
                    Color.white,
                    Hex(0x90, 0x77, 0x54),
                    Hex(0x72, 0x5C, 0x40),
                    Hex(0xBE, 0xA0, 0x70),
                    Hex(0x66, 0x4E, 0x36),
                    Hex(0x19, 0x20, 0x2C),
                    Hex(0xF0, 0x8C, 0x38),
                    Hex(0x64, 0x51, 0x3C),
                    Hex(0x26, 0x21, 0x1C),
                    Hex(0xA0, 0x90, 0x76),
                    Hex(0x7D, 0x72, 0x62),
                    Hex(0x9C, 0x83, 0x62),
                    Hex(0x78, 0x6B, 0x58),
                    34f, 0.95f, 0.80f, 0);
            case 7:
                return new BiomeConfig(
                    Color.white,
                    Hex(0x8E, 0x88, 0x7E),
                    Hex(0x6A, 0x6E, 0x78),
                    Hex(0xC6, 0xCC, 0xD4),
                    Hex(0x62, 0x62, 0x65),
                    Hex(0x18, 0x23, 0x33),
                    Hex(0xDA, 0x8E, 0x4E),
                    Hex(0x66, 0x68, 0x6E),
                    Hex(0x27, 0x2B, 0x33),
                    Hex(0x9E, 0xA1, 0xA5),
                    Hex(0x78, 0x7E, 0x86),
                    Hex(0x92, 0x94, 0x9A),
                    Hex(0x74, 0x78, 0x7F),
                    38f, 1.45f, 0.68f, 2);
            default:
                return new BiomeConfig(
                    Color.white,
                    Hex(0x6C, 0x62, 0x58),
                    Hex(0x4A, 0x45, 0x46),
                    Hex(0xEA, 0x62, 0x24),
                    Hex(0x52, 0x34, 0x29),
                    Hex(0x14, 0x13, 0x1C),
                    Hex(0xF6, 0x60, 0x24),
                    Hex(0x4A, 0x36, 0x2D),
                    Hex(0x1D, 0x19, 0x1B),
                    Hex(0x84, 0x7D, 0x78),
                    Hex(0x6C, 0x68, 0x6A),
                    Hex(0x74, 0x6C, 0x6B),
                    Hex(0x68, 0x62, 0x62),
                    40f, 1.55f, 0.94f, 3);
        }
    }

    private static Color Hex(byte r, byte g, byte b)
    {
        return new Color(r / 255f, g / 255f, b / 255f, 1f);
    }

    private static float ValueNoise(float x, float y)
    {
        var xi = Mathf.FloorToInt(x);
        var yi = Mathf.FloorToInt(y);
        var xf = x - xi;
        var yf = y - yi;
        var u = xf * xf * (3f - 2f * xf);
        var v = yf * yf * (3f - 2f * yf);

        var a = Hash(xi, yi);
        var b = Hash(xi + 1, yi);
        var c = Hash(xi, yi + 1);
        var d = Hash(xi + 1, yi + 1);

        return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
    }

    private static float Hash(int x, int y)
    {
        unchecked
        {
            var h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0x00FFFFFFu) / 16777215f;
        }
    }

    private float NextFloat()
    {
        return NextUnit(ref rngState);
    }

    private float NextRange(float min, float max)
    {
        return min + (max - min) * NextUnit(ref rngState);
    }

    private static float NextUnit(ref uint state)
    {
        unchecked
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state & 0x00FFFFFFu) / 16777215f;
        }
    }
}
