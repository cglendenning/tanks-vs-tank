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
    private const string TerrainShaderName = "TreadShred/AridTerrain";
    private const string TerrainShaderResource = "Shaders/TreadShredAridTerrain";
    private const string FoliageShaderName = "TreadShred/DesertFoliage";
    private const string FoliageShaderResource = "Shaders/TreadShredDesertFoliage";
    private const string DecalShaderName = "TreadShred/Decal";
    private const string DecalShaderResource = "Shaders/TreadShredDecal";
    private const string SparkShaderResource = "Shaders/TreadShredSparkUnlit";
    private const float BaseSkyDomeRadius = 380f;
    private const float MinimumFarClip = 440f;
    private const int TerrainSectors = 108;
    private const int OuterTextureSize = 256;
    private const int FoliageTextureSize = 256;
    private const int DustWispCount = 6;
    private const float DistantMpbInterval = 1f / 30f;

    private static readonly float[] InnerExtraDistances =
    {
        5f, 12f, 22f, 34f, 48f, 64f, 82f
    };

    private static readonly float[] OuterExtraDistances =
    {
        46f, 60f, 76f, 96f, 120f, 148f, 178f, 210f, 244f, 280f
    };

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int GlossinessId = Shader.PropertyToID("_Glossiness");
    private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
    private static readonly int HorizonColorId = Shader.PropertyToID("_HorizonColor");
    private static readonly int MidSkyColorId = Shader.PropertyToID("_MidSkyColor");
    private static readonly int ZenithColorId = Shader.PropertyToID("_ZenithColor");
    private static readonly int GroundColorId = Shader.PropertyToID("_GroundColor");
    private static readonly int CloudTintId = Shader.PropertyToID("_CloudTint");
    private static readonly int CloudRimColorId = Shader.PropertyToID("_CloudRimColor");
    private static readonly int SunColorId = Shader.PropertyToID("_SunColor");
    private static readonly int SunDirId = Shader.PropertyToID("_SunDir");
    private static readonly int SunParamsId = Shader.PropertyToID("_SunParams");
    private static readonly int CloudSpeedId = Shader.PropertyToID("_CloudSpeed");
    private static readonly int SandColorId = Shader.PropertyToID("_SandColor");
    private static readonly int RockColorId = Shader.PropertyToID("_RockColor");
    private static readonly int StrataColorId = Shader.PropertyToID("_StrataColor");
    private static readonly int AmbientColorId = Shader.PropertyToID("_AmbientColor");
    private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
    private static readonly int RimStrengthId = Shader.PropertyToID("_RimStrength");
    private static readonly int SunTintId = Shader.PropertyToID("_SunTint");
    private static readonly int AmbientTintId = Shader.PropertyToID("_AmbientTint");

    private static bool hooked;
    private static bool quitHookRegistered;
    private static TreadShredBattlefieldBackdrop activeInstance;

    private static Texture2D cachedShrubTex;
    private static Texture2D cachedAgaveTex;
    private static Texture2D cachedGrassTex;
    private static Texture2D cachedDustTex;

    private readonly List<Mesh> createdMeshes = new List<Mesh>();
    private readonly List<Material> createdMaterials = new List<Material>();
    private readonly List<Texture2D> createdTextures = new List<Texture2D>();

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
    private DustWisp[] dustWisps;

    private Vector3 arenaCenter;
    private float floorY;
    private float innerHalfX;
    private float innerHalfZ;
    private float skyDomeRadius;
    private float requiredFarClip;
    private Bounds floorBounds;
    private bool hasFloorBounds;
    private AridPalette palette;
    private TimeOfDayConfig timeOfDay;
    private float terrainPhaseA;
    private float terrainPhaseB;
    private float passAngle;
    private uint rngState;

    private bool fogApplied;
    private bool prevFog;
    private FogMode prevFogMode;
    private Color prevFogColor;
    private float prevFogStart;
    private float prevFogEnd;

    private bool lightingApplied;
    private Light sceneSunLight;
    private Color prevSunColor;
    private float prevSunIntensity;
    private Quaternion prevSunRotation;
    private Color prevAmbientLight;
    private AmbientMode prevAmbientMode;

    private enum TimeOfDay
    {
        Sunset = 0,
        Noon = 1,
        Night = 2,
        Sunrise = 3
    }

    private readonly struct AridPalette
    {
        public readonly Color MidTerrain;
        public readonly Color HillColor;
        public readonly Color StrataAccent;
        public readonly Color ShrubBase;
        public readonly Color AgaveBase;
        public readonly Color GrassBase;
        public readonly float HillHeight;
        public readonly float MesaFlatness;

        public AridPalette(
            Color midTerrain,
            Color hillColor,
            Color strataAccent,
            Color shrubBase,
            Color agaveBase,
            Color grassBase,
            float hillHeight,
            float mesaFlatness)
        {
            MidTerrain = midTerrain;
            HillColor = hillColor;
            StrataAccent = strataAccent;
            ShrubBase = shrubBase;
            AgaveBase = agaveBase;
            GrassBase = grassBase;
            HillHeight = hillHeight;
            MesaFlatness = mesaFlatness;
        }
    }

    private readonly struct TimeOfDayConfig
    {
        public readonly Color HorizonColor;
        public readonly Color MidSkyColor;
        public readonly Color ZenithColor;
        public readonly Color GroundSkyColor;
        public readonly Color CloudTint;
        public readonly Color CloudRimColor;
        public readonly Color SunColor;
        public readonly Vector3 SunDirection;
        public readonly float SunDiscSharpness;
        public readonly float SunHaloPower;
        public readonly float GlowIntensity;
        public readonly float StarIntensity;
        public readonly Color FogColor;
        public readonly Color LightColor;
        public readonly float LightIntensity;
        public readonly Vector3 LightEuler;
        public readonly Color AmbientColor;
        public readonly Color TerrainGrade;
        public readonly Color ShrubGrade;
        public readonly Color DustColor;
        public readonly float DustAlpha;
        public readonly float TerrainRimStrength;

        public TimeOfDayConfig(
            Color horizonColor,
            Color midSkyColor,
            Color zenithColor,
            Color groundSkyColor,
            Color cloudTint,
            Color cloudRimColor,
            Color sunColor,
            Vector3 sunDirection,
            float sunDiscSharpness,
            float sunHaloPower,
            float glowIntensity,
            float starIntensity,
            Color fogColor,
            Color lightColor,
            float lightIntensity,
            Vector3 lightEuler,
            Color ambientColor,
            Color terrainGrade,
            Color shrubGrade,
            Color dustColor,
            float dustAlpha,
            float terrainRimStrength)
        {
            HorizonColor = horizonColor;
            MidSkyColor = midSkyColor;
            ZenithColor = zenithColor;
            GroundSkyColor = groundSkyColor;
            CloudTint = cloudTint;
            CloudRimColor = cloudRimColor;
            SunColor = sunColor;
            SunDirection = sunDirection.normalized;
            SunDiscSharpness = sunDiscSharpness;
            SunHaloPower = sunHaloPower;
            GlowIntensity = glowIntensity;
            StarIntensity = starIntensity;
            FogColor = fogColor;
            LightColor = lightColor;
            LightIntensity = lightIntensity;
            LightEuler = lightEuler;
            AmbientColor = ambientColor;
            TerrainGrade = terrainGrade;
            ShrubGrade = shrubGrade;
            DustColor = dustColor;
            DustAlpha = dustAlpha;
            TerrainRimStrength = terrainRimStrength;
        }
    }

    private struct DustWisp
    {
        public Transform Transform;
        public MeshRenderer Renderer;
        public Vector3 BasePosition;
        public Vector3 DriftVector;
        public float BaseScale;
        public float EndScale;
        public float Phase;
        public float Speed;
        public float RollAngle;
        public float PeakAlpha;
        public Color BaseColor;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Application.quitting -= DisposeSharedAssets;
        hooked = false;
        quitHookRegistered = false;
        activeInstance = null;
        cachedShrubTex = null;
        cachedAgaveTex = null;
        cachedGrassTex = null;
        cachedDustTex = null;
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
        DestroyStatic(ref cachedShrubTex);
        DestroyStatic(ref cachedAgaveTex);
        DestroyStatic(ref cachedGrassTex);
        DestroyStatic(ref cachedDustTex);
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
        palette = PaletteForGround(currentGround);
        timeOfDay = ConfigForTimeOfDay((TimeOfDay)((mission - 1) % 4));
        rngState = (uint)(mission * 7919 + currentGround * 104729 + 31337);
        terrainPhaseA = NextRange(0f, Mathf.PI * 2f);
        terrainPhaseB = NextRange(0f, Mathf.PI * 2f);
        passAngle = Mathf.Atan2(timeOfDay.SunDirection.z, timeOfDay.SunDirection.x);

        MeasureArena();
        EnsureCameraClipPlane();
        ApplyTimeOfDayLighting();
        ApplyFog();
        BuildSkyDome();
        BuildTerrain();
        BuildDesertFlora();
        BuildDustHaze();
        SyncSkyDome();
        UpdateDustHaze(0f, true);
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
        UpdateDustHaze(Time.deltaTime, false);
    }

    private void OnDestroy()
    {
        RestoreFog();
        RestoreTimeOfDayLighting();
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
        skyDomeRadius = Mathf.Max(BaseSkyDomeRadius, Mathf.Max(innerHalfX, innerHalfZ) + 310f);
        requiredFarClip = Mathf.Max(MinimumFarClip, skyDomeRadius + 50f);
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

    private void ApplyTimeOfDayLighting()
    {
        prevAmbientLight = RenderSettings.ambientLight;
        prevAmbientMode = RenderSettings.ambientMode;

        var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
        for (var i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null && lights[i].type == LightType.Directional && lights[i].enabled)
            {
                sceneSunLight = lights[i];
                break;
            }
        }

        if (sceneSunLight != null)
        {
            prevSunColor = sceneSunLight.color;
            prevSunIntensity = sceneSunLight.intensity;
            prevSunRotation = sceneSunLight.transform.rotation;
            sceneSunLight.color = timeOfDay.LightColor;
            sceneSunLight.intensity = timeOfDay.LightIntensity;
            sceneSunLight.transform.rotation = Quaternion.Euler(timeOfDay.LightEuler);
        }

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = timeOfDay.AmbientColor;
        lightingApplied = true;
    }

    private void RestoreTimeOfDayLighting()
    {
        if (!lightingApplied)
            return;
        lightingApplied = false;
        RenderSettings.ambientMode = prevAmbientMode;
        RenderSettings.ambientLight = prevAmbientLight;
        if (sceneSunLight != null)
        {
            sceneSunLight.color = prevSunColor;
            sceneSunLight.intensity = prevSunIntensity;
            sceneSunLight.transform.rotation = prevSunRotation;
            sceneSunLight = null;
        }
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
        var safeStart = Mathf.Clamp(arenaRadius * 2.55f + 46f, 108f, 152f);
        var safeEnd = safeStart + 250f;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = timeOfDay.FogColor;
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

        var mesh = BuildSkyDomeMesh(skyDomeRadius, 40, 20);
        createdMeshes.Add(mesh);

        var mat = new Material(shader);
        mat.SetColor(HorizonColorId, timeOfDay.HorizonColor);
        mat.SetColor(MidSkyColorId, timeOfDay.MidSkyColor);
        mat.SetColor(ZenithColorId, timeOfDay.ZenithColor);
        mat.SetColor(GroundColorId, timeOfDay.GroundSkyColor);
        mat.SetColor(CloudTintId, timeOfDay.CloudTint);
        mat.SetColor(CloudRimColorId, timeOfDay.CloudRimColor);
        mat.SetColor(SunColorId, timeOfDay.SunColor);
        mat.SetVector(SunDirId, new Vector4(timeOfDay.SunDirection.x, timeOfDay.SunDirection.y, timeOfDay.SunDirection.z, 0f));
        mat.SetVector(SunParamsId, new Vector4(timeOfDay.SunDiscSharpness, timeOfDay.SunHaloPower, timeOfDay.GlowIntensity, timeOfDay.StarIntensity));
        mat.SetFloat(CloudSpeedId, 0.014f);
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
            skyDomeTransform.position = new Vector3(camPos.x, camPos.y, camPos.z);
        }
        else
        {
            skyDomeTransform.position = new Vector3(arenaCenter.x, floorY + 14f, arenaCenter.z);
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

        var outerMat = CreateAridTerrainMaterial(outerTexture);
        CreateMeshObject("BackdropTerrainOuter", outerMesh, outerMat, false);
    }

    private Material CreateAridTerrainMaterial(Texture2D macroTexture)
    {
        var shader = TreadShredShaders.Load(TerrainShaderName, TerrainShaderResource) ?? Resources.Load<Shader>(SparkShaderResource);
        if (shader == null)
            return CreateLitMaterial(Color.white, 0f, 0.08f, macroTexture);

        var keyDir = new Vector3(timeOfDay.SunDirection.x, Mathf.Max(0.24f, timeOfDay.SunDirection.y + 0.16f), timeOfDay.SunDirection.z).normalized;
        var mat = new Material(shader)
        {
            name = "BackdropAridTerrainMat",
            mainTexture = macroTexture
        };
        if (mat.HasProperty(SandColorId))
            mat.SetColor(SandColorId, palette.MidTerrain);
        if (mat.HasProperty(RockColorId))
            mat.SetColor(RockColorId, palette.HillColor);
        if (mat.HasProperty(StrataColorId))
            mat.SetColor(StrataColorId, palette.StrataAccent);
        if (mat.HasProperty(SunDirId))
            mat.SetVector(SunDirId, new Vector4(keyDir.x, keyDir.y, keyDir.z, 0f));
        if (mat.HasProperty(SunColorId))
            mat.SetColor(SunColorId, timeOfDay.LightColor * Mathf.Clamp(timeOfDay.LightIntensity * 0.72f, 0.65f, 1.15f));
        if (mat.HasProperty(AmbientColorId))
            mat.SetColor(AmbientColorId, timeOfDay.AmbientColor * 1.15f);
        if (mat.HasProperty(RimColorId))
            mat.SetColor(RimColorId, timeOfDay.CloudRimColor);
        if (mat.HasProperty(RimStrengthId))
            mat.SetFloat(RimStrengthId, timeOfDay.TerrainRimStrength);
        createdMaterials.Add(mat);
        return mat;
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
            mat = CreateLitMaterial(palette.MidTerrain * timeOfDay.TerrainGrade, 0.0f, 0.08f, null);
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
        var ringCount = 3 + InnerExtraDistances.Length;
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
            var skirtInner = Mathf.Max(wallDist + 0.4f, floorDist - 1.2f);
            var southMask = ComputeSouthMask(dirZ, 6f);

            for (var r = 0; r < ringCount; r++)
            {
                float radial;
                float worldY;
                if (r == 0)
                {
                    radial = skirtInner;
                    worldY = floorY - 0.14f;
                }
                else if (r == 1)
                {
                    radial = floorDist + 0.6f;
                    worldY = floorY - 0.02f;
                }
                else if (r == 2)
                {
                    radial = floorDist + 2.8f;
                    var wx = arenaCenter.x + dirX * radial;
                    var wz = arenaCenter.z + dirZ * radial;
                    var swell = ValueNoise(wx * 0.08f + terrainPhaseA, wz * 0.08f + terrainPhaseB);
                    worldY = floorY + (swell * 0.35f - 0.05f) * southMask;
                }
                else
                {
                    var extra = InnerExtraDistances[r - 3];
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
                    y = SampleInnerTerrainHeight(pos.x, pos.z, extra, angle) - 1.1f;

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
        var morph = Mathf.Clamp01(extraFromFloor / 110f);
        var radial = Mathf.Lerp(floorDist, circleBase, morph * 0.72f) + extraFromFloor;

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
        var n1 = ValueNoise(worldX * 0.026f + terrainPhaseA, worldZ * 0.026f + terrainPhaseB);
        var n2 = ValueNoise(worldX * 0.062f - terrainPhaseB, worldZ * 0.062f + terrainPhaseA);
        var n3 = ValueNoise(worldX * 0.13f + 4.3f, worldZ * 0.13f - 2.7f);

        var rollRamp = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((extraDist - 6f) / 56f));
        var aridUndulation = (n1 * 2.4f + n2 * 0.9f + n3 * 0.3f - 0.65f) * rollRamp;
        var desertSlope = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((extraDist - 32f) / 54f)) * 1.4f;

        return floorY + (aridUndulation + desertSlope) * southMask;
    }

    private float SampleOuterRidgeHeight(float worldX, float worldZ, float extraDist, float angle)
    {
        var dirZ = Mathf.Sin(angle);
        var southMask = ComputeSouthMask(dirZ, extraDist);

        var baseInner = SampleInnerTerrainHeight(worldX, worldZ, Mathf.Min(extraDist, 62f), angle) - floorY;

        var n1 = ValueNoise(worldX * 0.015f + terrainPhaseA, worldZ * 0.015f + terrainPhaseB);
        var n2 = ValueNoise(worldX * 0.036f - terrainPhaseB, worldZ * 0.036f + terrainPhaseA);
        var n3 = ValueNoise(worldX * 0.075f + 2.4f, worldZ * 0.075f - 5.1f);

        var midHillRamp = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((extraDist - 52f) / 72f))
            * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((extraDist - 155f) / 90f)));
        var rawMid = Mathf.Clamp01(n1 * 0.65f + n2 * 0.35f);
        var terracedMid = ApplyMesaStep(rawMid, palette.MesaFlatness);
        var midHills = terracedMid * palette.HillHeight * 0.38f * midHillRamp;

        var farRamp = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((extraDist - 125f) / 118f));
        var ridgeWave = 0.5f + 0.5f * Mathf.Sin(angle * 4f + terrainPhaseA + n1 * 1.8f);
        var secondaryWave = 0.5f + 0.5f * Mathf.Sin(angle * 7f - terrainPhaseB + n2 * 1.4f);
        var smoothCrest = Mathf.Clamp01(ridgeWave * 0.55f + secondaryWave * 0.30f + n3 * 0.15f);
        var mesaCrest = ApplyMesaStep(smoothCrest, palette.MesaFlatness * 0.68f);

        var passDelta = Mathf.Abs(Mathf.DeltaAngle(angle * Mathf.Rad2Deg, passAngle * Mathf.Rad2Deg));
        var sunPassDip = Mathf.Lerp(0.24f, 1f, Mathf.SmoothStep(10f, 40f, passDelta));

        var farMountains = mesaCrest * palette.HillHeight * 0.70f * farRamp * sunPassDip;
        return floorY + baseInner + (midHills + farMountains) * southMask;
    }

    private static float ApplyMesaStep(float value, float flatness)
    {
        if (flatness <= 0.01f)
            return value;
        return value < 0.56f
            ? value
            : Mathf.Lerp(value, 0.56f + (value - 0.56f) * 0.25f, flatness);
    }

    private static float ComputeSouthMask(float dirZ, float outwardDist)
    {
        if (dirZ >= 0.05f)
            return 1f;
        var southFactor = Mathf.Clamp01((0.05f - dirZ) / 0.55f);
        var nearFloor = Mathf.Lerp(1f, 0.02f, southFactor);
        var farAllow = Mathf.Lerp(1f, 0.28f, southFactor);
        var distT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((outwardDist - 90f) / 70f));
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

                var gritA = ValueNoise(pos.x * 0.07f + 11.3f, pos.z * 0.07f - 7.1f);
                var gritB = ValueNoise(pos.x * 0.21f - 3.7f, pos.z * 0.21f + 9.2f);
                var strata = 0.5f + 0.5f * Mathf.Sin(h * 0.95f + gritA * 2.4f);

                var distT = Mathf.SmoothStep(0.08f, 0.82f, v);
                var elevT = Mathf.Clamp01((h - 1.5f) / Mathf.Max(1f, palette.HillHeight * 0.58f));

                var nearFloorMatch = palette.MidTerrain * 0.50f;
                var ridgeBlend = Color.Lerp(palette.MidTerrain, palette.HillColor, Mathf.Clamp01(distT * 0.55f + elevT * 0.50f));
                ridgeBlend = Color.Lerp(ridgeBlend, palette.StrataAccent, strata * (0.20f + elevT * 0.34f));
                var color = Color.Lerp(nearFloorMatch, ridgeBlend, Mathf.SmoothStep(0.0f, 0.28f, v));

                var variation = (gritA * 0.62f + gritB * 0.38f - 0.5f) * 0.16f;
                color.r = Mathf.Clamp01((color.r + variation) * timeOfDay.TerrainGrade.r);
                color.g = Mathf.Clamp01((color.g + variation * 0.95f) * timeOfDay.TerrainGrade.g);
                color.b = Mathf.Clamp01((color.b + variation * 0.90f) * timeOfDay.TerrainGrade.b);

                var aerialT = Mathf.SmoothStep(0.62f, 1.0f, v) * 0.32f;
                color = Color.Lerp(color, timeOfDay.FogColor, aerialT);

                pixels[py * OuterTextureSize + px] = color;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(true, true);
        return tex;
    }

    private static void EnsureSharedFoliageAssets()
    {
        RegisterQuitHook();
        if (cachedShrubTex == null)
            cachedShrubTex = BuildDesertShrubTexture();
        if (cachedAgaveTex == null)
            cachedAgaveTex = BuildDesertAgaveTexture();
        if (cachedGrassTex == null)
            cachedGrassTex = BuildDryGrassTexture();
        if (cachedDustTex == null)
            cachedDustTex = BuildSoftDustTexture();
    }

    private void BuildDesertFlora()
    {
        EnsureSharedFoliageAssets();
        var foliageShader = TreadShredShaders.Load(FoliageShaderName, FoliageShaderResource, DecalShaderName);
        if (foliageShader == null)
            return;

        var shrubMat = CreateFoliageMaterial(foliageShader, "BackdropDesertShrubMat", cachedShrubTex);
        var agaveMat = CreateFoliageMaterial(foliageShader, "BackdropDesertAgaveMat", cachedAgaveTex);
        var grassMat = CreateFoliageMaterial(foliageShader, "BackdropDesertGrassMat", cachedGrassTex);

        var placed = new List<Vector2>(260);

        var shrubVerts = new List<Vector3>(2200);
        var shrubNormals = new List<Vector3>(2200);
        var shrubUvs = new List<Vector2>(2200);
        var shrubCols = new List<Color32>(2200);
        var shrubTris = new List<int>(3300);

        var agaveVerts = new List<Vector3>(1100);
        var agaveNormals = new List<Vector3>(1100);
        var agaveUvs = new List<Vector2>(1100);
        var agaveCols = new List<Color32>(1100);
        var agaveTris = new List<int>(1650);

        var grassVerts = new List<Vector3>(1800);
        var grassNormals = new List<Vector3>(1800);
        var grassUvs = new List<Vector2>(1800);
        var grassCols = new List<Color32>(1800);
        var grassTris = new List<int>(2700);

        PopulateFloraClusters(
            shrubVerts, shrubNormals, shrubUvs, shrubCols, shrubTris,
            92, 6.5f, 114f, 2.0f, 4.1f, 0.56f, 4, true, 4.3f, palette.ShrubBase, placed);

        PopulateFloraClusters(
            agaveVerts, agaveNormals, agaveUvs, agaveCols, agaveTris,
            46, 5.8f, 96f, 1.55f, 2.95f, 0.72f, 3, false, 4.6f, palette.AgaveBase, placed);

        PopulateFloraClusters(
            grassVerts, grassNormals, grassUvs, grassCols, grassTris,
            125, 4.5f, 90f, 1.15f, 2.55f, 0.44f, 2, false, 2.7f, palette.GrassBase, placed);

        CreateCombinedFoliageObject("BackdropDesertShrubs", "BackdropDesertShrubsMesh", shrubVerts, shrubNormals, shrubUvs, shrubCols, shrubTris, shrubMat);
        CreateCombinedFoliageObject("BackdropDesertAgave", "BackdropDesertAgaveMesh", agaveVerts, agaveNormals, agaveUvs, agaveCols, agaveTris, agaveMat);
        CreateCombinedFoliageObject("BackdropDesertGrass", "BackdropDesertGrassMesh", grassVerts, grassNormals, grassUvs, grassCols, grassTris, grassMat);
    }

    private Material CreateFoliageMaterial(Shader shader, string matName, Texture2D texture)
    {
        var keyDir = new Vector3(timeOfDay.SunDirection.x, Mathf.Max(0.28f, timeOfDay.SunDirection.y + 0.18f), timeOfDay.SunDirection.z).normalized;
        var mat = new Material(shader)
        {
            name = matName,
            mainTexture = texture,
            color = Color.white
        };
        if (mat.HasProperty(SunDirId))
            mat.SetVector(SunDirId, new Vector4(keyDir.x, keyDir.y, keyDir.z, 0f));
        if (mat.HasProperty(SunTintId))
            mat.SetColor(SunTintId, timeOfDay.LightColor * Mathf.Clamp(timeOfDay.LightIntensity * 0.58f, 0.55f, 0.98f));
        if (mat.HasProperty(AmbientTintId))
            mat.SetColor(AmbientTintId, timeOfDay.AmbientColor * 1.18f);
        createdMaterials.Add(mat);
        return mat;
    }

    private void PopulateFloraClusters(
        List<Vector3> verts,
        List<Vector3> normals,
        List<Vector2> uvs,
        List<Color32> cols,
        List<int> tris,
        int targetCount,
        float minOutward,
        float maxOutward,
        float minWidth,
        float maxWidth,
        float heightRatio,
        int planesPerCluster,
        bool addCanopyCap,
        float minSpacing,
        Color baseTint,
        List<Vector2> placed)
    {
        var count = 0;
        var attempts = targetCount * 8;
        var minSpacingSq = minSpacing * minSpacing;

        for (var a = 0; a < attempts && count < targetCount; a++)
        {
            var angle = SampleVistaAngle();
            var outward = Mathf.Lerp(minOutward, maxOutward, Mathf.Pow(NextFloat(), 1.32f));
            var pos = SampleFloorOutwardPoint(angle, outward);

            if (IsInSouthCameraCorridor(pos.x, pos.z))
                continue;

            var flat = new Vector2(pos.x, pos.z);
            if (!HasClearance(flat, minSpacingSq, placed))
                continue;

            var distScale = Mathf.Lerp(1f, 1.52f, Mathf.Clamp01((outward - 20f) / 90f));
            var width = NextRange(minWidth, maxWidth) * distScale;
            var height = width * heightRatio * NextRange(0.84f, 1.18f);
            var tint = VaryFoliageColor(baseTint);

            AppendVolumetricCluster(verts, normals, uvs, cols, tris, pos, width, height, planesPerCluster, addCanopyCap, tint);
            placed.Add(flat);
            count++;

            if (count < targetCount && NextFloat() < 0.50f)
            {
                var offsetAngle = NextRange(0f, Mathf.PI * 2f);
                var step = NextRange(width * 0.55f, width * 1.12f);
                var nx = pos.x + Mathf.Cos(offsetAngle) * step;
                var nz = pos.z + Mathf.Sin(offsetAngle) * step;
                if (!IsInSouthCameraCorridor(nx, nz))
                {
                    var nAngle = Mathf.Atan2(nz - arenaCenter.z, nx - arenaCenter.x);
                    var nY = SampleInnerTerrainHeight(nx, nz, Mathf.Min(outward, 60f), nAngle);
                    var smallW = width * NextRange(0.55f, 0.80f);
                    var smallH = smallW * heightRatio * NextRange(0.84f, 1.12f);
                    AppendVolumetricCluster(verts, normals, uvs, cols, tris, new Vector3(nx, nY, nz), smallW, smallH, planesPerCluster, addCanopyCap, VaryFoliageColor(baseTint));
                    count++;
                }
            }
        }
    }

    private Color VaryFoliageColor(Color baseTint)
    {
        var shift = NextRange(-0.09f, 0.09f);
        var warm = NextRange(-0.04f, 0.06f);
        return new Color(
            Mathf.Clamp01((baseTint.r + shift + warm) * timeOfDay.ShrubGrade.r),
            Mathf.Clamp01((baseTint.g + shift) * timeOfDay.ShrubGrade.g),
            Mathf.Clamp01((baseTint.b + shift - warm * 0.45f) * timeOfDay.ShrubGrade.b),
            1f);
    }

    private void AppendVolumetricCluster(
        List<Vector3> verts,
        List<Vector3> normals,
        List<Vector2> uvs,
        List<Color32> cols,
        List<int> tris,
        Vector3 worldPos,
        float width,
        float height,
        int planes,
        bool addCanopyCap,
        Color tint)
    {
        var baseYaw = NextRange(0f, 180f);
        var topCol = (Color32)tint;
        var rootCol = (Color32)new Color(tint.r * 0.44f, tint.g * 0.44f, tint.b * 0.46f, 1f);
        var halfW = width * 0.5f;
        var baseY = worldPos.y - 0.14f;

        for (var p = 0; p < planes; p++)
        {
            var yaw = (baseYaw + p * (180f / planes) + NextRange(-12f, 12f)) * Mathf.Deg2Rad;
            var dx = Mathf.Cos(yaw) * halfW;
            var dz = Mathf.Sin(yaw) * halfW;
            var outX = Mathf.Sin(yaw);
            var outZ = -Mathf.Cos(yaw);
            var tilt = height * NextRange(0.10f, 0.24f) * (p % 2 == 0 ? 1f : -1f);

            var start = verts.Count;
            verts.Add(new Vector3(worldPos.x - dx, baseY, worldPos.z - dz));
            verts.Add(new Vector3(worldPos.x + dx, baseY, worldPos.z + dz));
            verts.Add(new Vector3(worldPos.x + dx + outX * tilt, baseY + height, worldPos.z + dz + outZ * tilt));
            verts.Add(new Vector3(worldPos.x - dx + outX * tilt, baseY + height, worldPos.z - dz + outZ * tilt));

            var nLeft = new Vector3(-dx, height * 0.75f, -dz).normalized;
            var nRight = new Vector3(dx, height * 0.75f, dz).normalized;
            normals.Add(nLeft);
            normals.Add(nRight);
            normals.Add((nRight + Vector3.up * 0.8f).normalized);
            normals.Add((nLeft + Vector3.up * 0.8f).normalized);

            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(1f, 0f));
            uvs.Add(new Vector2(1f, 1f));
            uvs.Add(new Vector2(0f, 1f));

            cols.Add(rootCol);
            cols.Add(rootCol);
            cols.Add(topCol);
            cols.Add(topCol);

            tris.Add(start);
            tris.Add(start + 2);
            tris.Add(start + 1);
            tris.Add(start);
            tris.Add(start + 3);
            tris.Add(start + 2);
        }

        if (addCanopyCap)
        {
            var capYaw = NextRange(0f, 360f) * Mathf.Deg2Rad;
            var c = Mathf.Cos(capYaw) * halfW * 0.82f;
            var s = Mathf.Sin(capYaw) * halfW * 0.82f;
            var capY = baseY + height * 0.56f;
            var crownCol = (Color32)new Color(
                Mathf.Clamp01(tint.r * 1.08f),
                Mathf.Clamp01(tint.g * 1.08f),
                Mathf.Clamp01(tint.b * 1.04f),
                1f);

            var start = verts.Count;
            verts.Add(new Vector3(worldPos.x - c + s, capY - height * 0.08f, worldPos.z - s - c));
            verts.Add(new Vector3(worldPos.x + c + s, capY - height * 0.06f, worldPos.z + s - c));
            verts.Add(new Vector3(worldPos.x + c - s, capY + height * 0.14f, worldPos.z + s + c));
            verts.Add(new Vector3(worldPos.x - c - s, capY + height * 0.12f, worldPos.z - s + c));

            normals.Add(Vector3.up);
            normals.Add(Vector3.up);
            normals.Add(Vector3.up);
            normals.Add(Vector3.up);

            uvs.Add(new Vector2(0.12f, 0.25f));
            uvs.Add(new Vector2(0.88f, 0.25f));
            uvs.Add(new Vector2(0.88f, 0.96f));
            uvs.Add(new Vector2(0.12f, 0.96f));

            cols.Add(topCol);
            cols.Add(topCol);
            cols.Add(crownCol);
            cols.Add(crownCol);

            tris.Add(start);
            tris.Add(start + 2);
            tris.Add(start + 1);
            tris.Add(start);
            tris.Add(start + 3);
            tris.Add(start + 2);
        }
    }

    private void CreateCombinedFoliageObject(
        string objectName,
        string meshName,
        List<Vector3> verts,
        List<Vector3> normals,
        List<Vector2> uvs,
        List<Color32> cols,
        List<int> tris,
        Material mat)
    {
        if (verts.Count == 0)
            return;
        var mesh = new Mesh
        {
            name = meshName,
            vertices = verts.ToArray(),
            normals = normals.ToArray(),
            uv = uvs.ToArray(),
            colors32 = cols.ToArray(),
            triangles = tris.ToArray()
        };
        mesh.RecalculateBounds();
        mesh.UploadMeshData(true);
        createdMeshes.Add(mesh);
        CreateMeshObject(objectName, mesh, mat, false);
    }

    private float SampleVistaAngle()
    {
        return NextRange(-0.22f, Mathf.PI + 0.22f);
    }

    private bool IsInSouthCameraCorridor(float worldX, float worldZ)
    {
        return worldZ < arenaCenter.z - innerHalfZ + 1f && Mathf.Abs(worldX - arenaCenter.x) < innerHalfX + 42f;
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

    private void BuildDustHaze()
    {
        var decalShader = TreadShredShaders.Load(DecalShaderName, DecalShaderResource);
        if (decalShader == null)
            return;

        EnsureSharedFoliageAssets();
        var quadMesh = TreadShredPrimitives.UnitQuad();

        var dustMat = new Material(decalShader)
        {
            name = "BackdropDustHazeMat",
            mainTexture = cachedDustTex,
            color = Color.white,
            enableInstancing = true
        };
        createdMaterials.Add(dustMat);

        dustWisps = new DustWisp[DustWispCount];
        for (var i = 0; i < DustWispCount; i++)
        {
            var t = (i + 0.5f) / DustWispCount;
            var angle = Mathf.Lerp(0.12f, Mathf.PI - 0.12f, t) + NextRange(-0.10f, 0.10f);
            var dist = NextRange(60f, 155f);
            var pos = SampleFloorOutwardPoint(angle, dist);
            pos.y += NextRange(3f, 9f);

            var obj = CreateMeshObject("BackdropDustWisp", quadMesh, dustMat, false);
            var rend = obj.GetComponent<MeshRenderer>();
            dustWisps[i] = new DustWisp
            {
                Transform = obj.transform,
                Renderer = rend,
                BasePosition = pos,
                DriftVector = new Vector3(NextRange(14f, 26f), NextRange(1.2f, 3.8f), NextRange(-3f, 4f)),
                BaseScale = NextRange(18f, 30f),
                EndScale = NextRange(32f, 48f),
                Phase = NextFloat(),
                Speed = NextRange(0.022f, 0.040f),
                RollAngle = NextRange(0f, 360f),
                PeakAlpha = timeOfDay.DustAlpha * NextRange(0.75f, 1.15f),
                BaseColor = timeOfDay.DustColor
            };
        }
    }

    private void UpdateDustHaze(float dt, bool forceMpb)
    {
        if (dustWisps == null)
            return;

        var cam = ActiveCamera();
        var hasCam = cam != null;
        var camRot = hasCam ? cam.transform.rotation : Quaternion.identity;

        distantMpbAccumulator += dt;
        var updateMpb = forceMpb || distantMpbAccumulator >= DistantMpbInterval;
        if (updateMpb)
            distantMpbAccumulator = dt > 0f ? distantMpbAccumulator % DistantMpbInterval : 0f;

        for (var i = 0; i < dustWisps.Length; i++)
        {
            var w = dustWisps[i];
            w.Phase += dt * w.Speed;
            if (w.Phase >= 1f)
                w.Phase -= 1f;
            dustWisps[i] = w;

            var p = w.Phase;
            var pos = w.BasePosition + w.DriftVector * p;
            if (hasCam)
                w.Transform.SetPositionAndRotation(pos, camRot * Quaternion.Euler(0f, 0f, w.RollAngle + p * 12f));
            else
                w.Transform.position = pos;

            var scale = Mathf.Lerp(w.BaseScale, w.EndScale, p);
            w.Transform.localScale = new Vector3(scale * 3.0f, scale * 0.38f, 1f);

            if (updateMpb)
            {
                var col = w.BaseColor;
                col.a = Mathf.Sin(p * Mathf.PI) * w.PeakAlpha;
                runtimeBlock.Clear();
                runtimeBlock.SetColor(ColorId, col);
                w.Renderer.SetPropertyBlock(runtimeBlock);
            }
        }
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

    private static Mesh BuildSkyDomeMesh(float radius, int segments, int rings)
    {
        var cols = segments + 1;
        var vertices = new Vector3[(rings + 1) * cols];
        var triangles = new int[rings * segments * 6];
        var maxPhi = Mathf.PI * 0.5f + 0.42f;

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

    private static Texture2D BuildDesertShrubTexture()
    {
        const int size = FoliageTextureSize;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
        {
            name = "BackdropDesertShrubTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color32[size * size];
        var twigOrigins = new[] { 0.45f, 0.48f, 0.50f, 0.52f, 0.55f, 0.43f, 0.57f, 0.47f, 0.53f, 0.41f, 0.59f };
        var twigSpreads = new[] { -0.35f, -0.23f, 0.01f, 0.23f, 0.35f, -0.41f, 0.41f, -0.11f, 0.12f, -0.29f, 0.29f };
        var twigHeights = new[] { 0.72f, 0.86f, 0.94f, 0.85f, 0.70f, 0.50f, 0.48f, 0.90f, 0.88f, 0.62f, 0.60f };

        for (var py = 0; py < size; py++)
        {
            var ny = (py + 0.5f) / size;
            for (var px = 0; px < size; px++)
            {
                var nx = (px + 0.5f) / size;
                var nFine = ValueNoise(px * 0.28f + 3.1f, py * 0.28f + 7.4f);
                var nMicro = ValueNoise(px * 0.62f - 2.3f, py * 0.62f + 5.7f);
                var nLeaf = ValueNoise(px * 0.14f - 5.2f, py * 0.14f + 2.9f);

                var branchMask = 0f;
                var foliageMask = 0f;
                var leafDepth = 0f;

                for (var t = 0; t < twigOrigins.Length; t++)
                {
                    var h = twigHeights[t];
                    if (ny > h + 0.11f)
                        continue;
                    var u = Mathf.Clamp01(ny / h);
                    var curve = Mathf.Sin(u * 5.2f + t * 1.3f) * 0.022f;
                    var bx = twigOrigins[t] + twigSpreads[t] * Mathf.Pow(u, 0.76f) + curve;
                    var dx = Mathf.Abs(nx - bx);

                    var twigHalfW = Mathf.Lerp(0.020f, 0.0035f, u);
                    if (ny <= h && dx < twigHalfW)
                        branchMask = Mathf.Max(branchMask, 1f - dx / twigHalfW);

                    if (u > 0.20f)
                    {
                        var puffR = Mathf.Lerp(0.048f, 0.125f, Mathf.Sin(u * Mathf.PI)) * (0.72f + nLeaf * 0.52f);
                        var d = Mathf.Sqrt(dx * dx + Mathf.Pow((ny - h * Mathf.Min(u, 0.96f)) * 1.45f, 2f));
                        var leaf = (1f - d / Mathf.Max(0.01f, puffR)) + (nFine - 0.5f) * 0.60f + (nMicro - 0.5f) * 0.62f;
                        if (leaf > foliageMask)
                        {
                            foliageMask = leaf;
                            leafDepth = u;
                        }
                    }
                }

                var isWood = branchMask > 0.32f && foliageMask < 0.48f;
                var alpha = Mathf.Clamp01(Mathf.Max(branchMask * 1.5f, (foliageMask - 0.24f) * 2.65f));
                if (ny < 0.04f)
                    alpha *= ny / 0.04f;

                var sunTip = Mathf.SmoothStep(0.30f, 0.95f, leafDepth) * 0.24f;
                var microShade = 0.68f + nFine * 0.26f + nMicro * 0.22f;
                var shade = Mathf.Lerp(0.42f, 1.02f, ny) * microShade + sunTip;

                var r = shade * (isWood ? 0.52f : 0.88f + sunTip * 0.35f);
                var g = shade * (isWood ? 0.43f : 0.94f + sunTip * 0.18f);
                var b = shade * (isWood ? 0.34f : 0.72f);

                pixels[py * size + px] = new Color32(
                    (byte)(Mathf.Clamp01(r) * 255f),
                    (byte)(Mathf.Clamp01(g) * 255f),
                    (byte)(Mathf.Clamp01(b) * 255f),
                    (byte)(alpha * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(true, true);
        return tex;
    }

    private static Texture2D BuildDesertAgaveTexture()
    {
        const int size = FoliageTextureSize;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
        {
            name = "BackdropDesertAgaveTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color32[size * size];
        var bladeAngles = new[] { -68f, -52f, -38f, -24f, -11f, 0f, 12f, 25f, 39f, 54f, 69f };
        var bladeLengths = new[] { 0.42f, 0.56f, 0.70f, 0.80f, 0.88f, 0.92f, 0.86f, 0.78f, 0.68f, 0.54f, 0.40f };

        for (var py = 0; py < size; py++)
        {
            var ny = (py + 0.5f) / size;
            for (var px = 0; px < size; px++)
            {
                var nx = (px + 0.5f) / size;
                var dx = nx - 0.5f;
                var dy = ny - 0.04f;
                var bestHit = 0f;
                var bestEdge = 0f;
                var bestT = 0f;

                if (dy > 0f)
                {
                    for (var b = 0; b < bladeAngles.Length; b++)
                    {
                        var rad = bladeAngles[b] * Mathf.Deg2Rad;
                        var dirX = Mathf.Sin(rad);
                        var dirY = Mathf.Cos(rad);
                        var along = dx * dirX + dy * dirY;
                        var len = bladeLengths[b];
                        if (along < 0f || along > len)
                            continue;
                        var t = along / len;
                        var curve = t * t * 0.045f * Mathf.Sign(bladeAngles[b]);
                        var perp = Mathf.Abs(dx * dirY - dy * dirX - curve);
                        var halfW = Mathf.Lerp(0.052f, 0.004f, Mathf.Pow(t, 0.72f)) * (0.85f + 0.30f * Mathf.Sin(t * Mathf.PI));
                        if (perp < halfW)
                        {
                            var hit = 1f - perp / Mathf.Max(0.002f, halfW);
                            if (hit > bestHit)
                            {
                                bestHit = hit;
                                bestEdge = perp / Mathf.Max(0.002f, halfW);
                                bestT = t;
                            }
                        }
                    }
                }

                var grain = ValueNoise(px * 0.25f + 4.1f, py * 0.25f - 2.8f);
                var rib = Mathf.Lerp(0.76f, 1.12f, 1f - bestEdge);
                var tipDry = Mathf.SmoothStep(0.78f, 1.0f, bestT);
                var shade = Mathf.Lerp(0.48f, 1.04f, bestT) * rib * (0.86f + grain * 0.22f);

                var r = shade * Mathf.Lerp(0.76f, 1.04f, tipDry);
                var g = shade * Mathf.Lerp(0.96f, 0.88f, tipDry);
                var bCol = shade * Mathf.Lerp(0.78f, 0.62f, tipDry);

                pixels[py * size + px] = new Color32(
                    (byte)(Mathf.Clamp01(r) * 255f),
                    (byte)(Mathf.Clamp01(g) * 255f),
                    (byte)(Mathf.Clamp01(bCol) * 255f),
                    (byte)(Mathf.Clamp01(bestHit * 2.2f) * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(true, true);
        return tex;
    }

    private static Texture2D BuildDryGrassTexture()
    {
        const int size = FoliageTextureSize;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
        {
            name = "BackdropDryGrassTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color32[size * size];
        var bladeOrigins = new[] { 0.22f, 0.28f, 0.34f, 0.39f, 0.44f, 0.48f, 0.52f, 0.56f, 0.61f, 0.66f, 0.72f, 0.78f };
        var bladeLeans = new[] { -0.25f, -0.18f, -0.13f, -0.09f, -0.05f, -0.01f, 0.02f, 0.06f, 0.11f, 0.16f, 0.21f, 0.26f };
        var bladeHeights = new[] { 0.50f, 0.64f, 0.74f, 0.84f, 0.90f, 0.95f, 0.93f, 0.86f, 0.78f, 0.68f, 0.58f, 0.48f };

        for (var py = 0; py < size; py++)
        {
            var ny = (py + 0.5f) / size;
            for (var px = 0; px < size; px++)
            {
                var nx = (px + 0.5f) / size;
                var best = 0f;
                for (var b = 0; b < bladeOrigins.Length; b++)
                {
                    var h = bladeHeights[b];
                    if (ny > h)
                        continue;
                    var t = ny / h;
                    var curveX = bladeOrigins[b] + bladeLeans[b] * (t * t);
                    var halfWidth = Mathf.Lerp(0.024f, 0.003f, t);
                    var dist = Mathf.Abs(nx - curveX);
                    var hit = Mathf.Clamp01(1f - dist / Mathf.Max(0.002f, halfWidth));
                    if (hit > best)
                        best = hit;
                }

                var grit = ValueNoise(px * 0.18f + 1.7f, py * 0.18f - 3.4f);
                var shade = Mathf.Lerp(0.48f, 1.08f, ny) * (0.84f + grit * 0.26f);
                pixels[py * size + px] = new Color32(
                    (byte)(Mathf.Clamp01(shade * 1.04f) * 255f),
                    (byte)(Mathf.Clamp01(shade * 0.94f) * 255f),
                    (byte)(Mathf.Clamp01(shade * 0.68f) * 255f),
                    (byte)(Mathf.Clamp01(best * 1.65f) * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(true, true);
        return tex;
    }

    private static Texture2D BuildSoftDustTexture()
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "BackdropDustTex",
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
                var n = ValueNoise(x * 0.14f + 2.3f, y * 0.14f + 5.1f);
                var radial = Mathf.Clamp01(1f - dist);
                var alpha = Mathf.Clamp01(radial * radial * (0.62f + 0.38f * n));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static AridPalette PaletteForGround(int ground)
    {
        switch (ground)
        {
            case 1:
                return new AridPalette(
                    Hex(0x9E, 0x82, 0x5B),
                    Hex(0x7E, 0x62, 0x44),
                    Hex(0xC2, 0x9E, 0x6E),
                    Hex(0x64, 0x6A, 0x46),
                    Hex(0x52, 0x6B, 0x50),
                    Hex(0x88, 0x7A, 0x4E),
                    30f, 0.58f);
            case 2:
                return new AridPalette(
                    Hex(0x88, 0x7A, 0x56),
                    Hex(0x66, 0x5A, 0x42),
                    Hex(0xA6, 0x92, 0x68),
                    Hex(0x58, 0x66, 0x42),
                    Hex(0x4C, 0x68, 0x4C),
                    Hex(0x7E, 0x74, 0x4A),
                    28f, 0.35f);
            case 3:
                return new AridPalette(
                    Hex(0x94, 0x64, 0x4A),
                    Hex(0x70, 0x46, 0x36),
                    Hex(0xBC, 0x7E, 0x5A),
                    Hex(0x62, 0x60, 0x40),
                    Hex(0x54, 0x68, 0x4C),
                    Hex(0x8E, 0x70, 0x4E),
                    34f, 0.72f);
            case 4:
                return new AridPalette(
                    Hex(0x8E, 0x82, 0x6E),
                    Hex(0x6D, 0x64, 0x58),
                    Hex(0xB0, 0xA2, 0x8C),
                    Hex(0x5C, 0x66, 0x4A),
                    Hex(0x50, 0x66, 0x56),
                    Hex(0x82, 0x7A, 0x58),
                    30f, 0.42f);
            case 5:
                return new AridPalette(
                    Hex(0xA6, 0x72, 0x4E),
                    Hex(0x80, 0x52, 0x3A),
                    Hex(0xCA, 0x8E, 0x62),
                    Hex(0x62, 0x64, 0x42),
                    Hex(0x56, 0x6C, 0x52),
                    Hex(0x92, 0x76, 0x4E),
                    36f, 0.75f);
            case 6:
                return new AridPalette(
                    Hex(0xB2, 0x92, 0x62),
                    Hex(0x8C, 0x6E, 0x46),
                    Hex(0xD4, 0xB4, 0x7E),
                    Hex(0x6A, 0x6C, 0x46),
                    Hex(0x58, 0x70, 0x52),
                    Hex(0x9A, 0x88, 0x58),
                    30f, 0.28f);
            case 7:
                return new AridPalette(
                    Hex(0x98, 0x8D, 0x7E),
                    Hex(0x72, 0x6E, 0x6B),
                    Hex(0xC2, 0xBA, 0xAF),
                    Hex(0x56, 0x60, 0x4C),
                    Hex(0x4C, 0x64, 0x58),
                    Hex(0x7E, 0x78, 0x60),
                    36f, 0.45f);
            default:
                return new AridPalette(
                    Hex(0x8E, 0x6A, 0x54),
                    Hex(0x66, 0x49, 0x3E),
                    Hex(0xB8, 0x84, 0x64),
                    Hex(0x5E, 0x5E, 0x44),
                    Hex(0x52, 0x66, 0x50),
                    Hex(0x88, 0x72, 0x54),
                    36f, 0.65f);
        }
    }

    private static TimeOfDayConfig ConfigForTimeOfDay(TimeOfDay tod)
    {
        switch (tod)
        {
            case TimeOfDay.Sunset:
                return new TimeOfDayConfig(
                    Hex(0xF6, 0x82, 0x32),
                    Hex(0x98, 0x34, 0x4A),
                    Hex(0x16, 0x18, 0x36),
                    Hex(0x46, 0x2C, 0x22),
                    Hex(0x4A, 0x24, 0x34),
                    Hex(0xFF, 0x9E, 0x46),
                    Hex(0xFF, 0xE2, 0x98),
                    new Vector3(-0.24f, 0.088f, 0.967f),
                    0.9991f, 44f, 0.80f, 0.0f,
                    Hex(0xB4, 0x64, 0x44),
                    Hex(0xFF, 0xD6, 0xA8), 1.42f, new Vector3(38f, -24f, 0f),
                    Hex(0x7C, 0x66, 0x6A),
                    new Color(1.06f, 0.88f, 0.74f, 1f),
                    new Color(0.96f, 0.84f, 0.72f, 1f),
                    Hex(0xD8, 0x8C, 0x5C), 0.06f, 0.34f);
            case TimeOfDay.Noon:
                return new TimeOfDayConfig(
                    Hex(0xE6, 0xDF, 0xCA),
                    Hex(0x4A, 0x9C, 0xE2),
                    Hex(0x14, 0x4E, 0xA6),
                    Hex(0x88, 0x7A, 0x60),
                    Hex(0xD8, 0xE2, 0xEC),
                    Hex(0xFF, 0xFD, 0xF5),
                    Hex(0xFF, 0xFA, 0xE4),
                    new Vector3(0.24f, 0.145f, 0.960f),
                    0.9993f, 64f, 0.62f, 0.0f,
                    Hex(0xCE, 0xC6, 0xB2),
                    Hex(0xFF, 0xF8, 0xEA), 1.56f, new Vector3(58f, 24f, 0f),
                    Hex(0x98, 0xA4, 0xB2),
                    new Color(1.08f, 1.04f, 0.96f, 1f),
                    new Color(1.00f, 0.98f, 0.88f, 1f),
                    Hex(0xDE, 0xD0, 0xB2), 0.05f, 0.18f);
            case TimeOfDay.Night:
                return new TimeOfDayConfig(
                    Hex(0x26, 0x3D, 0x64),
                    Hex(0x0B, 0x16, 0x32),
                    Hex(0x03, 0x06, 0x10),
                    Hex(0x0A, 0x10, 0x1E),
                    Hex(0x14, 0x20, 0x3A),
                    Hex(0x6C, 0x8C, 0xBE),
                    Hex(0xEE, 0xF5, 0xFF),
                    new Vector3(0.26f, 0.115f, 0.959f),
                    0.9992f, 70f, 0.45f, 1.0f,
                    Hex(0x1E, 0x2F, 0x4C),
                    Hex(0xA6, 0xC4, 0xFA), 1.18f, new Vector3(40f, 28f, 0f),
                    Hex(0x52, 0x62, 0x80),
                    new Color(0.56f, 0.66f, 0.86f, 1f),
                    new Color(0.54f, 0.64f, 0.84f, 1f),
                    Hex(0x46, 0x5C, 0x82), 0.04f, 0.28f);
            default:
                return new TimeOfDayConfig(
                    Hex(0xFF, 0xBA, 0x70),
                    Hex(0xC8, 0x6A, 0x78),
                    Hex(0x20, 0x32, 0x68),
                    Hex(0x52, 0x3E, 0x34),
                    Hex(0x6E, 0x4E, 0x64),
                    Hex(0xFF, 0xCC, 0x90),
                    Hex(0xFF, 0xEC, 0xB8),
                    new Vector3(0.30f, 0.085f, 0.950f),
                    0.9991f, 48f, 0.76f, 0.0f,
                    Hex(0xC8, 0x92, 0x78),
                    Hex(0xFF, 0xE2, 0xC2), 1.40f, new Vector3(34f, 34f, 0f),
                    Hex(0x76, 0x76, 0x8E),
                    new Color(1.04f, 0.94f, 0.84f, 1f),
                    new Color(0.96f, 0.90f, 0.78f, 1f),
                    Hex(0xE2, 0xB4, 0x96), 0.06f, 0.32f);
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
