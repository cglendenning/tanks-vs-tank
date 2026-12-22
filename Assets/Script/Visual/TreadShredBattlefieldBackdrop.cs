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
    private const int OuterTerrainSectors = 192;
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
        46f, 58f, 72f, 88f, 106f, 126f, 148f, 172f, 198f, 226f, 254f, 284f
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
    private static readonly int MoonParamsId = Shader.PropertyToID("_MoonParams");
    private static readonly int CloudSpeedId = Shader.PropertyToID("_CloudSpeed");
    private static readonly int DetailTexId = Shader.PropertyToID("_DetailTex");
    private static readonly int RockTexId = Shader.PropertyToID("_RockTex");
    private static readonly int AerialColorId = Shader.PropertyToID("_AerialColor");
    private static readonly int AerialStrengthId = Shader.PropertyToID("_AerialStrength");
    private static readonly int MoonGlowColorId = Shader.PropertyToID("_MoonGlowColor");
    private static readonly int MoonGlowStrengthId = Shader.PropertyToID("_MoonGlowStrength");
    private static readonly int SandColorId = Shader.PropertyToID("_SandColor");
    private static readonly int RockColorId = Shader.PropertyToID("_RockColor");
    private static readonly int StrataColorId = Shader.PropertyToID("_StrataColor");
    private static readonly int AmbientColorId = Shader.PropertyToID("_AmbientColor");
    private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
    private static readonly int RimStrengthId = Shader.PropertyToID("_RimStrength");
    private static readonly int SunTintId = Shader.PropertyToID("_SunTint");
    private static readonly int AmbientTintId = Shader.PropertyToID("_AmbientTint");
    private static readonly int CutoffId = Shader.PropertyToID("_Cutoff");
    private static readonly int TranslucencyId = Shader.PropertyToID("_Translucency");
    private static readonly int WindParamsId = Shader.PropertyToID("_WindParams");

    private static bool hooked;
    private static bool quitHookRegistered;
    private static TreadShredBattlefieldBackdrop activeInstance;

    private static readonly Dictionary<string, Texture2D> cachedFloraResources = new Dictionary<string, Texture2D>();
    private static readonly Dictionary<string, Texture2D> cachedTerrainResources = new Dictionary<string, Texture2D>();
    private static Texture2D cachedShrubTex;
    private static Texture2D cachedAgaveTex;
    private static Texture2D cachedGrassTex;
    private static Texture2D cachedDustTex;
    private static Texture2D cachedShadowTex;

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
        MoonlitNight = 2,
        Sunrise = 3,
        StarlitNight = 4
    }

    private enum FloraFallbackKind
    {
        Shrub = 0,
        Accent = 1,
        Grass = 2
    }

    private readonly struct ClimateFloraProfile
    {
        public readonly string ShrubResource;
        public readonly string AccentResource;
        public readonly string GrassResource;
        public readonly Color ShrubTint;
        public readonly Color AccentTint;
        public readonly Color GrassTint;
        public readonly Vector4 WindParams;
        public readonly float ShrubHeightRatio;
        public readonly float AccentHeightRatio;
        public readonly float AccentWindScale;
        public readonly int AccentPlanes;
        public readonly bool AccentHasCrown;

        public ClimateFloraProfile(
            string shrubResource,
            string accentResource,
            string grassResource,
            Color shrubTint,
            Color accentTint,
            Color grassTint,
            Vector4 windParams,
            float shrubHeightRatio,
            float accentHeightRatio,
            float accentWindScale,
            int accentPlanes,
            bool accentHasCrown)
        {
            ShrubResource = shrubResource;
            AccentResource = accentResource;
            GrassResource = grassResource;
            ShrubTint = shrubTint;
            AccentTint = accentTint;
            GrassTint = grassTint;
            WindParams = windParams;
            ShrubHeightRatio = shrubHeightRatio;
            AccentHeightRatio = accentHeightRatio;
            AccentWindScale = accentWindScale;
            AccentPlanes = accentPlanes;
            AccentHasCrown = accentHasCrown;
        }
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
        public readonly float MoonVisible;
        public readonly float MoonGlow;
        public readonly float StarBoost;
        public readonly float MilkyWayBoost;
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
        public readonly Color AerialColor;
        public readonly float AerialStrength;
        public readonly Color MoonGlowColor;
        public readonly float MoonGlowStrength;
        public readonly float TerrainLightScale;
        public readonly float TerrainAmbientScale;
        public readonly Color FloraRimColor;
        public readonly float FloraRimStrength;
        public readonly float FloraTranslucency;
        public readonly Color ContactShadowColor;
        public readonly float ShadowElongation;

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
            float moonVisible,
            float moonGlow,
            float starBoost,
            float milkyWayBoost,
            Color fogColor,
            Color lightColor,
            float lightIntensity,
            Vector3 lightEuler,
            Color ambientColor,
            Color terrainGrade,
            Color shrubGrade,
            Color dustColor,
            float dustAlpha,
            float terrainRimStrength,
            Color aerialColor,
            float aerialStrength,
            Color moonGlowColor,
            float moonGlowStrength,
            float terrainLightScale,
            float terrainAmbientScale,
            Color floraRimColor,
            float floraRimStrength,
            float floraTranslucency,
            Color contactShadowColor,
            float shadowElongation)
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
            MoonVisible = moonVisible;
            MoonGlow = moonGlow;
            StarBoost = starBoost;
            MilkyWayBoost = milkyWayBoost;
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
            AerialColor = aerialColor;
            AerialStrength = aerialStrength;
            MoonGlowColor = moonGlowColor;
            MoonGlowStrength = moonGlowStrength;
            TerrainLightScale = terrainLightScale;
            TerrainAmbientScale = terrainAmbientScale;
            FloraRimColor = floraRimColor;
            FloraRimStrength = floraRimStrength;
            FloraTranslucency = floraTranslucency;
            ContactShadowColor = contactShadowColor;
            ShadowElongation = shadowElongation;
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
        cachedFloraResources.Clear();
        cachedTerrainResources.Clear();
        cachedShrubTex = null;
        cachedAgaveTex = null;
        cachedGrassTex = null;
        cachedDustTex = null;
        cachedShadowTex = null;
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
        cachedFloraResources.Clear();
        cachedTerrainResources.Clear();
        DestroyStatic(ref cachedShrubTex);
        DestroyStatic(ref cachedAgaveTex);
        DestroyStatic(ref cachedGrassTex);
        DestroyStatic(ref cachedDustTex);
        DestroyStatic(ref cachedShadowTex);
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

    private static TimeOfDay TimeOfDayForMission(int mission)
    {
        var slot = (mission - 1) % 4;
        if (slot == 2)
            return ((mission - 1) / 4) % 2 == 0 ? TimeOfDay.MoonlitNight : TimeOfDay.StarlitNight;
        return (TimeOfDay)slot;
    }

    private void Build(int mission)
    {
        activeInstance = this;
        runtimeBlock = new MaterialPropertyBlock();

        currentGround = GroundRules.GroundFor(mission);
        expectedFloorTextureName = "ground-" + currentGround;
        palette = PaletteForGround(currentGround);
        timeOfDay = ConfigForTimeOfDay(TimeOfDayForMission(mission));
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
        if (mat.HasProperty(MoonParamsId))
            mat.SetVector(MoonParamsId, new Vector4(timeOfDay.MoonVisible, timeOfDay.MoonGlow, timeOfDay.StarBoost, timeOfDay.MilkyWayBoost));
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

    private static string DetailTerrainResourceForGround(int ground)
    {
        switch (ground)
        {
            case 1:
            case 2:
            case 6:
                return "Terrain/hill-sandstone";
            case 3:
            case 5:
                return "Terrain/hill-redrock";
            default:
                return "Terrain/hill-alpine";
        }
    }

    private static Texture2D ResolveTerrainTexture(string resourcePath)
    {
        if (string.IsNullOrEmpty(resourcePath))
            return null;
        if (cachedTerrainResources.TryGetValue(resourcePath, out var cached) && cached != null)
            return cached;
        var loaded = Resources.Load<Texture2D>(resourcePath);
        if (loaded != null)
            cachedTerrainResources[resourcePath] = loaded;
        return loaded;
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
        if (mat.HasProperty(DetailTexId))
        {
            var detailTex = ResolveTerrainTexture(DetailTerrainResourceForGround(currentGround));
            if (detailTex != null)
                mat.SetTexture(DetailTexId, detailTex);
        }
        if (mat.HasProperty(RockTexId))
        {
            var rockTex = ResolveTerrainTexture("Terrain/hill-cliff");
            if (rockTex != null)
                mat.SetTexture(RockTexId, rockTex);
        }
        if (mat.HasProperty(SandColorId))
            mat.SetColor(SandColorId, palette.MidTerrain);
        if (mat.HasProperty(RockColorId))
            mat.SetColor(RockColorId, palette.HillColor);
        if (mat.HasProperty(StrataColorId))
            mat.SetColor(StrataColorId, palette.StrataAccent);
        if (mat.HasProperty(SunDirId))
            mat.SetVector(SunDirId, new Vector4(keyDir.x, keyDir.y, keyDir.z, 0f));
        if (mat.HasProperty(SunColorId))
            mat.SetColor(SunColorId, timeOfDay.LightColor * (Mathf.Clamp(timeOfDay.LightIntensity * 0.72f, 0.65f, 1.15f) * timeOfDay.TerrainLightScale));
        if (mat.HasProperty(AmbientColorId))
            mat.SetColor(AmbientColorId, timeOfDay.AmbientColor * timeOfDay.TerrainAmbientScale);
        if (mat.HasProperty(RimColorId))
            mat.SetColor(RimColorId, timeOfDay.CloudRimColor);
        if (mat.HasProperty(RimStrengthId))
            mat.SetFloat(RimStrengthId, timeOfDay.TerrainRimStrength);
        if (mat.HasProperty(AerialColorId))
            mat.SetColor(AerialColorId, timeOfDay.AerialColor);
        if (mat.HasProperty(AerialStrengthId))
            mat.SetFloat(AerialStrengthId, timeOfDay.AerialStrength);
        if (mat.HasProperty(MoonGlowColorId))
            mat.SetColor(MoonGlowColorId, timeOfDay.MoonGlowColor);
        if (mat.HasProperty(MoonGlowStrengthId))
            mat.SetFloat(MoonGlowStrengthId, timeOfDay.MoonGlowStrength);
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
        var cols = OuterTerrainSectors + 1;
        var vertices = new Vector3[ringCount * cols];
        var uvs = new Vector2[ringCount * cols];
        var triangles = new int[(ringCount - 1) * OuterTerrainSectors * 6];
        var minExtra = OuterExtraDistances[0];
        var spanExtra = OuterExtraDistances[ringCount - 1] - minExtra;

        for (var r = 0; r < ringCount; r++)
        {
            var extra = OuterExtraDistances[r];
            var v = (extra - minExtra) / spanExtra;
            for (var s = 0; s <= OuterTerrainSectors; s++)
            {
                var u = (float)s / OuterTerrainSectors;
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
            for (var s = 0; s < OuterTerrainSectors; s++)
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

        var rollRamp = SmoothRange(6f, 62f, extraDist);
        var aridUndulation = (n1 * 2.4f + n2 * 0.9f + n3 * 0.3f - 0.65f) * rollRamp;
        var desertSlope = SmoothRange(32f, 86f, extraDist) * 1.4f;

        return floorY + (aridUndulation + desertSlope) * southMask;
    }

    private float SampleOuterRidgeHeight(float worldX, float worldZ, float extraDist, float angle)
    {
        var dirX = Mathf.Cos(angle);
        var dirZ = Mathf.Sin(angle);
        var southMask = ComputeSouthMask(dirZ, extraDist);

        var baseInner = SampleInnerTerrainHeight(worldX, worldZ, Mathf.Min(extraDist, 62f), angle) - floorY;

        var ridgeMacro = RidgedMultifractal(worldX * 0.0115f, worldZ * 0.0115f, terrainPhaseA, terrainPhaseB);
        var ridgeCrag = RidgedMultifractal(worldX * 0.026f + 6.4f, worldZ * 0.026f - 4.1f, terrainPhaseB, terrainPhaseA);

        var spurA = RidgedOctave(dirX * 4.6f + terrainPhaseA * 0.7f, dirZ * 4.6f + terrainPhaseB * 0.7f);
        var spurB = RidgedOctave(dirX * 9.4f - terrainPhaseB * 0.9f + 2.3f, dirZ * 9.4f + terrainPhaseA * 0.9f - 1.7f);
        var radialSpurs = spurA * 0.65f + spurB * 0.35f;

        var canyonNoise = ValueNoise(dirX * 6.2f + worldX * 0.006f + 5.1f, dirZ * 6.2f + worldZ * 0.006f - 3.8f);
        var canyonCarve = 1f - SmoothRange(0.60f, 0.94f, canyonNoise) * 0.44f;

        var midHillRamp = SmoothRange(50f, 118f, extraDist) * (1f - SmoothRange(158f, 248f, extraDist));
        var rawMid = Mathf.Clamp01(ridgeMacro * 0.56f + radialSpurs * 0.28f + ridgeCrag * 0.16f) * canyonCarve;
        var terracedMid = ApplyMesaStep(rawMid, palette.MesaFlatness);
        var midHills = terracedMid * palette.HillHeight * 0.42f * midHillRamp;

        var farRamp = SmoothRange(112f, 242f, extraDist);
        var massifA = ValueNoise(dirX * 1.85f + terrainPhaseA * 0.5f, dirZ * 1.85f - terrainPhaseB * 0.5f);
        var massifB = ValueNoise(dirX * 3.7f - terrainPhaseB * 0.6f + 4.9f, dirZ * 3.7f + terrainPhaseA * 0.6f - 2.4f);
        var asymEnvelope = Mathf.Lerp(0.46f, 1.24f, Mathf.Clamp01(massifA * 0.64f + massifB * 0.36f));

        var sharpCrest = Mathf.Clamp01(ridgeMacro * 0.48f + ridgeCrag * 0.30f + radialSpurs * 0.22f);
        var sharpened = Mathf.Lerp(sharpCrest, Mathf.Pow(sharpCrest, 0.82f) * 1.08f, 1f - palette.MesaFlatness * 0.65f);
        var profiledCrest = ApplyMesaStep(Mathf.Clamp01(sharpened * canyonCarve), palette.MesaFlatness * 0.64f);

        var passDelta = Mathf.Abs(Mathf.DeltaAngle(angle * Mathf.Rad2Deg, passAngle * Mathf.Rad2Deg));
        var sunPassDip = Mathf.Lerp(0.26f, 1f, SmoothRange(10f, 38f, passDelta));

        var farMountains = profiledCrest * asymEnvelope * palette.HillHeight * 0.84f * farRamp * sunPassDip;
        return floorY + baseInner + (midHills + farMountains) * southMask;
    }

    private static float RidgedOctave(float x, float y)
    {
        var n = ValueNoise(x, y);
        var ridge = 1f - Mathf.Abs(2f * n - 1f);
        return ridge * ridge;
    }

    private static float RidgedMultifractal(float x, float y, float phaseA, float phaseB)
    {
        var warpX = (ValueNoise(x * 0.65f + phaseA, y * 0.65f - phaseB) - 0.5f) * 1.35f;
        var warpY = (ValueNoise(x * 0.65f - phaseB + 7.3f, y * 0.65f + phaseA - 3.9f) - 0.5f) * 1.35f;
        var wx = x + warpX;
        var wy = y + warpY;

        var r1 = RidgedOctave(wx, wy);
        var w1 = Mathf.Clamp01(r1 * 1.35f);
        var r2 = RidgedOctave(wx * 2.13f + 4.7f, wy * 2.13f - 6.1f) * (0.45f + 0.55f * w1);
        var r3 = RidgedOctave(wx * 4.41f - 9.2f, wy * 4.41f + 3.4f) * (0.35f + 0.65f * r2);
        var r4 = RidgedOctave(wx * 8.95f + 1.9f, wy * 8.95f - 8.5f) * 0.5f;

        return Mathf.Clamp01(r1 * 0.52f + r2 * 0.28f + r3 * 0.14f + r4 * 0.06f);
    }

    private static float ApplyMesaStep(float value, float flatness)
    {
        if (flatness <= 0.01f)
            return value;
        if (value < 0.54f)
            return value;
        var plateau = 0.54f + (value - 0.54f) * 0.26f;
        return Mathf.Lerp(value, plateau, flatness);
    }

    private static float ComputeSouthMask(float dirZ, float outwardDist)
    {
        if (dirZ >= 0.05f)
            return 1f;
        var southFactor = Mathf.Clamp01((0.05f - dirZ) / 0.55f);
        var nearFloor = Mathf.Lerp(1f, 0.02f, southFactor);
        var farAllow = Mathf.Lerp(1f, 0.28f, southFactor);
        var distT = SmoothRange(90f, 160f, outwardDist);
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

                var distT = SmoothRange(0.08f, 0.82f, v);
                var elevT = Mathf.Clamp01((h - 1.5f) / Mathf.Max(1f, palette.HillHeight * 0.58f));

                var nearFloorMatch = palette.MidTerrain * 0.44f;
                var ridgeBlend = Color.Lerp(palette.MidTerrain * 0.85f, palette.HillColor, Mathf.Clamp01(distT * 0.55f + elevT * 0.50f));
                ridgeBlend = Color.Lerp(ridgeBlend, palette.StrataAccent, strata * (0.18f + elevT * 0.32f));
                var color = Color.Lerp(nearFloorMatch, ridgeBlend, SmoothRange(0.06f, 0.42f, v));

                var variation = (gritA * 0.62f + gritB * 0.38f - 0.5f) * 0.16f;
                color.r = Mathf.Clamp01((color.r + variation) * timeOfDay.TerrainGrade.r);
                color.g = Mathf.Clamp01((color.g + variation * 0.95f) * timeOfDay.TerrainGrade.g);
                color.b = Mathf.Clamp01((color.b + variation * 0.90f) * timeOfDay.TerrainGrade.b);

                var aerialT = SmoothRange(0.62f, 1.0f, v) * 0.30f;
                color = Color.Lerp(color, timeOfDay.AerialColor, aerialT);

                pixels[py * OuterTextureSize + px] = color;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(true, true);
        return tex;
    }

    private static void EnsureSharedUtilityAssets()
    {
        RegisterQuitHook();
        if (cachedDustTex == null)
            cachedDustTex = BuildSoftDustTexture();
        if (cachedShadowTex == null)
            cachedShadowTex = BuildContactShadowTexture();
    }

    private static Texture2D ResolveFloraTexture(string resourcePath, FloraFallbackKind fallbackKind, out bool usedFallback)
    {
        if (!string.IsNullOrEmpty(resourcePath))
        {
            if (cachedFloraResources.TryGetValue(resourcePath, out var cached) && cached != null)
            {
                usedFallback = false;
                return cached;
            }
            var loaded = Resources.Load<Texture2D>(resourcePath);
            if (loaded != null)
            {
                cachedFloraResources[resourcePath] = loaded;
                usedFallback = false;
                return loaded;
            }
        }

        usedFallback = true;
        RegisterQuitHook();
        switch (fallbackKind)
        {
            case FloraFallbackKind.Shrub:
                if (cachedShrubTex == null)
                    cachedShrubTex = BuildDesertShrubTexture();
                return cachedShrubTex;
            case FloraFallbackKind.Accent:
                if (cachedAgaveTex == null)
                    cachedAgaveTex = BuildDesertAgaveTexture();
                return cachedAgaveTex;
            default:
                if (cachedGrassTex == null)
                    cachedGrassTex = BuildDryGrassTexture();
                return cachedGrassTex;
        }
    }

    private void BuildDesertFlora()
    {
        EnsureSharedUtilityAssets();
        var foliageShader = TreadShredShaders.Load(FoliageShaderName, FoliageShaderResource, DecalShaderName);
        if (foliageShader == null)
            return;

        var profile = FloraProfileForGround(currentGround);
        var shrubTex = ResolveFloraTexture(profile.ShrubResource, FloraFallbackKind.Shrub, out var shrubFallback);
        var accentTex = ResolveFloraTexture(profile.AccentResource, FloraFallbackKind.Accent, out var accentFallback);
        var grassTex = ResolveFloraTexture(profile.GrassResource, FloraFallbackKind.Grass, out var grassFallback);

        var shrubWind = profile.WindParams;
        var accentWind = new Vector4(
            profile.WindParams.x * Mathf.Lerp(0.75f, 1.08f, Mathf.Clamp01(profile.AccentWindScale)),
            profile.WindParams.y * profile.AccentWindScale,
            profile.WindParams.z * profile.AccentWindScale,
            profile.WindParams.w);
        var grassWind = new Vector4(
            profile.WindParams.x * 1.18f,
            profile.WindParams.y * 1.42f,
            profile.WindParams.z * 1.55f,
            profile.WindParams.w * 1.12f);

        var shrubMat = CreateFoliageMaterial(
            foliageShader, "BackdropDesertShrubMat", shrubTex,
            shrubFallback ? ScaleFallbackTint(palette.ShrubBase) : new Color(1.02f, 1.02f, 1.02f, 1f),
            0.40f, timeOfDay.FloraTranslucency, shrubWind);
        var accentMat = CreateFoliageMaterial(
            foliageShader, "BackdropDesertAgaveMat", accentTex,
            accentFallback ? ScaleFallbackTint(palette.AgaveBase) : new Color(1.02f, 1.02f, 1.02f, 1f),
            0.40f, timeOfDay.FloraTranslucency * (profile.AccentWindScale > 0.7f ? 1.08f : 0.78f), accentWind);
        var grassMat = CreateFoliageMaterial(
            foliageShader, "BackdropDesertGrassMat", grassTex,
            grassFallback ? ScaleFallbackTint(palette.GrassBase) : new Color(1.06f, 1.06f, 1.04f, 1f),
            0.36f, timeOfDay.FloraTranslucency * 1.28f, grassWind);

        var colonyCenters = new List<Vector2>(96);
        var grassPatchCenters = new List<Vector2>(32);

        var shrubVerts = new List<Vector3>(3200);
        var shrubNormals = new List<Vector3>(3200);
        var shrubUvs = new List<Vector2>(3200);
        var shrubCols = new List<Color32>(3200);
        var shrubTris = new List<int>(4800);

        var accentVerts = new List<Vector3>(1400);
        var accentNormals = new List<Vector3>(1400);
        var accentUvs = new List<Vector2>(1400);
        var accentCols = new List<Color32>(1400);
        var accentTris = new List<int>(2100);

        var grassVerts = new List<Vector3>(4200);
        var grassNormals = new List<Vector3>(4200);
        var grassUvs = new List<Vector2>(4200);
        var grassCols = new List<Color32>(4200);
        var grassTris = new List<int>(6300);

        var shadowVerts = new List<Vector3>(1200);
        var shadowUvs = new List<Vector2>(1200);
        var shadowTris = new List<int>(1800);

        PopulateShrubColonies(
            profile,
            shrubVerts, shrubNormals, shrubUvs, shrubCols, shrubTris,
            accentVerts, accentNormals, accentUvs, accentCols, accentTris,
            grassVerts, grassNormals, grassUvs, grassCols, grassTris,
            shadowVerts, shadowUvs, shadowTris,
            colonyCenters);

        PopulateOutcropAccents(
            profile,
            accentVerts, accentNormals, accentUvs, accentCols, accentTris,
            grassVerts, grassNormals, grassUvs, grassCols, grassTris,
            shadowVerts, shadowUvs, shadowTris,
            colonyCenters);

        PopulateLivingGrassPatches(
            profile,
            grassVerts, grassNormals, grassUvs, grassCols, grassTris,
            shadowVerts, shadowUvs, shadowTris,
            colonyCenters,
            grassPatchCenters);

        BuildFloraShadowsObject(shadowVerts, shadowUvs, shadowTris);
        CreateCombinedFoliageObject("BackdropDesertShrubs", "BackdropDesertShrubsMesh", shrubVerts, shrubNormals, shrubUvs, shrubCols, shrubTris, shrubMat);
        CreateCombinedFoliageObject("BackdropDesertAgave", "BackdropDesertAgaveMesh", accentVerts, accentNormals, accentUvs, accentCols, accentTris, accentMat);
        CreateCombinedFoliageObject("BackdropDesertGrass", "BackdropDesertGrassMesh", grassVerts, grassNormals, grassUvs, grassCols, grassTris, grassMat);
    }

    private static Color ScaleFallbackTint(Color c)
    {
        return new Color(
            Mathf.Clamp01(c.r * 1.45f),
            Mathf.Clamp01(c.g * 1.45f),
            Mathf.Clamp01(c.b * 1.45f),
            1f);
    }

    private Material CreateFoliageMaterial(
        Shader shader,
        string matName,
        Texture2D texture,
        Color matTint,
        float cutoff,
        float translucency,
        Vector4 windParams)
    {
        var keyDir = new Vector3(timeOfDay.SunDirection.x, Mathf.Max(0.28f, timeOfDay.SunDirection.y + 0.18f), timeOfDay.SunDirection.z).normalized;
        var mat = new Material(shader)
        {
            name = matName,
            mainTexture = texture,
            color = matTint
        };
        var groundSoilColor = new Color(
            Mathf.Clamp01(palette.MidTerrain.r * timeOfDay.TerrainGrade.r),
            Mathf.Clamp01(palette.MidTerrain.g * timeOfDay.TerrainGrade.g),
            Mathf.Clamp01(palette.MidTerrain.b * timeOfDay.TerrainGrade.b),
            1f);
        if (mat.HasProperty(CutoffId))
            mat.SetFloat(CutoffId, cutoff);
        if (mat.HasProperty(SunDirId))
            mat.SetVector(SunDirId, new Vector4(keyDir.x, keyDir.y, keyDir.z, 0f));
        if (mat.HasProperty(SunTintId))
            mat.SetColor(SunTintId, timeOfDay.LightColor * Mathf.Clamp(timeOfDay.LightIntensity * 0.64f, 0.66f, 0.96f));
        if (mat.HasProperty(AmbientTintId))
            mat.SetColor(AmbientTintId, timeOfDay.AmbientColor * 0.96f);
        if (mat.HasProperty(TranslucencyId))
            mat.SetFloat(TranslucencyId, translucency);
        if (mat.HasProperty(WindParamsId))
            mat.SetVector(WindParamsId, windParams);
        if (mat.HasProperty(GroundColorId))
            mat.SetColor(GroundColorId, groundSoilColor);
        if (mat.HasProperty(RimColorId))
            mat.SetColor(RimColorId, timeOfDay.FloraRimColor);
        if (mat.HasProperty(RimStrengthId))
            mat.SetFloat(RimStrengthId, timeOfDay.FloraRimStrength);
        createdMaterials.Add(mat);
        return mat;
    }

    private void PopulateShrubColonies(
        ClimateFloraProfile profile,
        List<Vector3> shrubVerts, List<Vector3> shrubNormals, List<Vector2> shrubUvs, List<Color32> shrubCols, List<int> shrubTris,
        List<Vector3> accentVerts, List<Vector3> accentNormals, List<Vector2> accentUvs, List<Color32> accentCols, List<int> accentTris,
        List<Vector3> grassVerts, List<Vector3> grassNormals, List<Vector2> grassUvs, List<Color32> grassCols, List<int> grassTris,
        List<Vector3> shadowVerts, List<Vector2> shadowUvs, List<int> shadowTris,
        List<Vector2> colonyCenters)
    {
        const int targetColonies = 33;
        const float minColonySpacingSq = 10.8f * 10.8f;
        var placedCount = 0;
        var attempts = targetColonies * 24;

        for (var a = 0; a < attempts && placedCount < targetColonies; a++)
        {
            var angle = SampleVistaAngle();
            var outward = Mathf.Lerp(4.8f, 54f, Mathf.Pow(NextFloat(), 1.22f));
            var basePos = SampleFloorOutwardPoint(angle, outward);

            var suitability = SampleEcologicalSuitability(basePos.x, basePos.z, outward);
            if (NextFloat() > 0.24f + suitability * 0.76f)
                continue;

            var distScale = Mathf.Lerp(0.95f, 1.38f, Mathf.Clamp01((outward - 14f) / 74f));
            var heroWidth = NextRange(3.9f, 6.4f) * distScale;
            if (!IsValidFloraPosition(basePos.x, basePos.z, heroWidth * 0.52f))
                continue;

            var flat = new Vector2(basePos.x, basePos.z);
            if (!HasClearance(flat, minColonySpacingSq, colonyCenters))
                continue;

            var heroY = SampleTerrainY(basePos.x, basePos.z);
            var heroPos = new Vector3(basePos.x, heroY, basePos.z);
            var heroHeight = heroWidth * profile.ShrubHeightRatio * NextRange(0.82f, 1.24f);
            var heroTint = VaryFoliageColor(profile.ShrubTint);

            AppendShrubGeometry(shrubVerts, shrubNormals, shrubUvs, shrubCols, shrubTris, heroPos, heroWidth, heroHeight, 4, 2, heroTint);
            AppendContactShadow(shadowVerts, shadowUvs, shadowTris, heroPos.x, heroPos.z, heroWidth * 0.60f, heroWidth * 0.60f, 0f, false, heroHeight);

            var companionCount = NextFloat() < 0.24f ? 3 : (NextFloat() < 0.56f ? 2 : 1);
            var companionBaseAngle = NextRange(0f, Mathf.PI * 2f);
            for (var c = 0; c < companionCount; c++)
            {
                var cAngle = companionBaseAngle + c * NextRange(1.75f, 2.85f) + NextRange(-0.34f, 0.34f);
                var cWidth = heroWidth * NextRange(0.46f, 0.82f);
                var cStep = NextRange(heroWidth * 0.58f, heroWidth * 1.28f);
                var cx = heroPos.x + Mathf.Cos(cAngle) * cStep;
                var cz = heroPos.z + Mathf.Sin(cAngle) * cStep;
                if (!IsValidFloraPosition(cx, cz, cWidth * 0.48f))
                    continue;
                var cy = SampleTerrainY(cx, cz);
                var cHeight = cWidth * profile.ShrubHeightRatio * NextRange(0.80f, 1.22f);
                AppendShrubGeometry(shrubVerts, shrubNormals, shrubUvs, shrubCols, shrubTris, new Vector3(cx, cy, cz), cWidth, cHeight, 4, 1, VaryFoliageColor(profile.ShrubTint));
                AppendContactShadow(shadowVerts, shadowUvs, shadowTris, cx, cz, cWidth * 0.58f, cWidth * 0.58f, 0f, false, cHeight);
            }

            if (NextFloat() < 0.58f)
            {
                var aAngle = companionBaseAngle + NextRange(3.6f, 5.4f);
                var aWidth = NextRange(2.8f, 4.5f) * distScale;
                var aStep = NextRange(heroWidth * 0.68f, heroWidth * 1.32f);
                var ax = heroPos.x + Mathf.Cos(aAngle) * aStep;
                var az = heroPos.z + Mathf.Sin(aAngle) * aStep;
                if (IsValidFloraPosition(ax, az, aWidth * 0.46f))
                {
                    var ay = SampleTerrainY(ax, az);
                    var aHeight = aWidth * profile.AccentHeightRatio * NextRange(0.90f, 1.16f);
                    AppendShrubGeometry(
                        accentVerts, accentNormals, accentUvs, accentCols, accentTris,
                        new Vector3(ax, ay, az), aWidth, aHeight, profile.AccentPlanes, profile.AccentHasCrown ? 1 : 0,
                        VaryFoliageColor(profile.AccentTint));
                    AppendContactShadow(shadowVerts, shadowUvs, shadowTris, ax, az, aWidth * 0.52f, aWidth * 0.52f, 0f, false, aHeight);
                }
            }

            var tuftCount = 3 + Mathf.FloorToInt(NextFloat() * 3f);
            var tuftStartAngle = NextRange(0f, Mathf.PI * 2f);
            for (var g = 0; g < tuftCount; g++)
            {
                var gAngle = tuftStartAngle + (g / (float)tuftCount) * Mathf.PI * 2f + NextRange(-0.36f, 0.36f);
                var gStep = NextRange(heroWidth * 0.42f, heroWidth * 1.16f);
                var gx = heroPos.x + Mathf.Cos(gAngle) * gStep;
                var gz = heroPos.z + Mathf.Sin(gAngle) * gStep;
                var gWidth = NextRange(2.0f, 3.3f) * distScale;
                if (!IsValidFloraPosition(gx, gz, gWidth * 0.42f))
                    continue;
                var gy = SampleTerrainY(gx, gz);
                var gHeight = gWidth * NextRange(0.50f, 0.72f);
                var leanX = Mathf.Cos(gAngle) * NextRange(0.08f, 0.22f);
                var leanZ = Mathf.Sin(gAngle) * NextRange(0.08f, 0.22f);
                AppendGrassTuftGeometry(
                    grassVerts, grassNormals, grassUvs, grassCols, grassTris,
                    new Vector3(gx, gy, gz), gWidth, gHeight, leanX, leanZ, VaryFoliageColor(profile.GrassTint));
            }

            colonyCenters.Add(flat);
            placedCount++;
        }
    }

    private void PopulateOutcropAccents(
        ClimateFloraProfile profile,
        List<Vector3> accentVerts, List<Vector3> accentNormals, List<Vector2> accentUvs, List<Color32> accentCols, List<int> accentTris,
        List<Vector3> grassVerts, List<Vector3> grassNormals, List<Vector2> grassUvs, List<Color32> grassCols, List<int> grassTris,
        List<Vector3> shadowVerts, List<Vector2> shadowUvs, List<int> shadowTris,
        List<Vector2> occupiedCenters)
    {
        const int targetOutcrops = 14;
        const float minSpacingSq = 9.0f * 9.0f;
        var placedCount = 0;
        var attempts = targetOutcrops * 22;

        for (var a = 0; a < attempts && placedCount < targetOutcrops; a++)
        {
            var angle = SampleVistaAngle();
            var outward = Mathf.Lerp(4.6f, 50f, Mathf.Pow(NextFloat(), 1.22f));
            var pos = SampleFloorOutwardPoint(angle, outward);
            var distScale = Mathf.Lerp(0.95f, 1.34f, Mathf.Clamp01((outward - 14f) / 68f));
            var width = NextRange(3.0f, 4.8f) * distScale;
            if (!IsValidFloraPosition(pos.x, pos.z, width * 0.48f))
                continue;

            var flat = new Vector2(pos.x, pos.z);
            if (!HasClearance(flat, minSpacingSq, occupiedCenters))
                continue;

            var py = SampleTerrainY(pos.x, pos.z);
            var worldPos = new Vector3(pos.x, py, pos.z);
            var height = width * profile.AccentHeightRatio * NextRange(0.90f, 1.18f);
            AppendShrubGeometry(
                accentVerts, accentNormals, accentUvs, accentCols, accentTris,
                worldPos, width, height, profile.AccentPlanes, profile.AccentHasCrown ? 1 : 0,
                VaryFoliageColor(profile.AccentTint));
            AppendContactShadow(shadowVerts, shadowUvs, shadowTris, worldPos.x, worldPos.z, width * 0.52f, width * 0.52f, 0f, false, height);

            if (NextFloat() < 0.48f)
            {
                var pAngle = NextRange(0f, Mathf.PI * 2f);
                var pWidth = width * NextRange(0.54f, 0.78f);
                var pStep = NextRange(width * 0.62f, width * 1.12f);
                var px = worldPos.x + Mathf.Cos(pAngle) * pStep;
                var pz = worldPos.z + Mathf.Sin(pAngle) * pStep;
                if (IsValidFloraPosition(px, pz, pWidth * 0.44f))
                {
                    var pY = SampleTerrainY(px, pz);
                    var pHeight = pWidth * profile.AccentHeightRatio * NextRange(0.86f, 1.12f);
                    AppendShrubGeometry(
                        accentVerts, accentNormals, accentUvs, accentCols, accentTris,
                        new Vector3(px, pY, pz), pWidth, pHeight, profile.AccentPlanes, profile.AccentHasCrown ? 1 : 0,
                        VaryFoliageColor(profile.AccentTint));
                    AppendContactShadow(shadowVerts, shadowUvs, shadowTris, px, pz, pWidth * 0.50f, pWidth * 0.50f, 0f, false, pHeight);
                }
            }

            var baseTufts = 2 + Mathf.FloorToInt(NextFloat() * 3f);
            for (var g = 0; g < baseTufts; g++)
            {
                var gAngle = NextRange(0f, Mathf.PI * 2f);
                var gStep = NextRange(width * 0.40f, width * 0.96f);
                var gx = worldPos.x + Mathf.Cos(gAngle) * gStep;
                var gz = worldPos.z + Mathf.Sin(gAngle) * gStep;
                var gWidth = NextRange(1.9f, 3.0f) * distScale;
                if (!IsValidFloraPosition(gx, gz, gWidth * 0.42f))
                    continue;
                var gy = SampleTerrainY(gx, gz);
                var gHeight = gWidth * NextRange(0.48f, 0.68f);
                AppendGrassTuftGeometry(
                    grassVerts, grassNormals, grassUvs, grassCols, grassTris,
                    new Vector3(gx, gy, gz), gWidth, gHeight, Mathf.Cos(gAngle) * 0.14f, Mathf.Sin(gAngle) * 0.14f,
                    VaryFoliageColor(profile.GrassTint));
            }

            occupiedCenters.Add(flat);
            placedCount++;
        }
    }

    private void PopulateLivingGrassPatches(
        ClimateFloraProfile profile,
        List<Vector3> grassVerts, List<Vector3> grassNormals, List<Vector2> grassUvs, List<Color32> grassCols, List<int> grassTris,
        List<Vector3> shadowVerts, List<Vector2> shadowUvs, List<int> shadowTris,
        List<Vector2> colonyCenters,
        List<Vector2> grassPatchCenters)
    {
        const int targetPatches = 19;
        const float minPatchSpacingSq = 10.4f * 10.4f;
        const float minColonyGapSq = 6.8f * 6.8f;
        var placedCount = 0;
        var attempts = targetPatches * 26;

        for (var a = 0; a < attempts && placedCount < targetPatches; a++)
        {
            var angle = SampleVistaAngle();
            var outward = Mathf.Lerp(4.4f, 52f, Mathf.Pow(NextFloat(), 1.18f));
            var basePos = SampleFloorOutwardPoint(angle, outward);

            var suitability = SampleEcologicalSuitability(basePos.x, basePos.z, outward);
            if (NextFloat() > 0.32f + suitability * 0.68f)
                continue;

            var distScale = Mathf.Lerp(0.96f, 1.30f, Mathf.Clamp01((outward - 12f) / 64f));
            var patchRadius = NextRange(2.8f, 4.8f) * distScale;
            if (!IsValidFloraPosition(basePos.x, basePos.z, patchRadius * 0.55f))
                continue;

            var flat = new Vector2(basePos.x, basePos.z);
            if (!HasClearance(flat, minPatchSpacingSq, grassPatchCenters))
                continue;
            if (!HasClearance(flat, minColonyGapSq, colonyCenters))
                continue;

            var patchYaw = NextRange(0f, Mathf.PI * 2f);
            var cosYaw = Mathf.Cos(patchYaw);
            var sinYaw = Mathf.Sin(patchYaw);
            var aspect = NextRange(1.25f, 1.85f);
            var majorR = patchRadius;
            var minorR = patchRadius / aspect;

            var driftLean = NextRange(0.06f, 0.16f);
            var baseLeanX = cosYaw * driftLean;
            var baseLeanZ = sinYaw * driftLean;

            var tuftCount = 6 + Mathf.FloorToInt(NextFloat() * 5f);
            var placedTufts = 0;
            var sumX = 0f;
            var sumZ = 0f;

            for (var t = 0; t < tuftCount; t++)
            {
                float lx;
                float lz;
                float sizeWeight;
                if (t < 2)
                {
                    lx = NextRange(-0.28f, 0.28f) * majorR;
                    lz = NextRange(-0.28f, 0.28f) * minorR;
                    sizeWeight = NextRange(0.96f, 1.16f);
                }
                else
                {
                    var ringAngle = ((t - 2) / (float)(tuftCount - 2)) * Mathf.PI * 2f + NextRange(-0.38f, 0.38f);
                    var radialT = Mathf.Sqrt(NextRange(0.16f, 0.94f));
                    lx = Mathf.Cos(ringAngle) * majorR * radialT;
                    lz = Mathf.Sin(ringAngle) * minorR * radialT;
                    sizeWeight = Mathf.Lerp(1.04f, 0.68f, radialT) * NextRange(0.86f, 1.14f);
                }

                var tx = basePos.x + cosYaw * lx - sinYaw * lz;
                var tz = basePos.z + sinYaw * lx + cosYaw * lz;
                var tuftWidth = NextRange(2.1f, 3.6f) * distScale * sizeWeight;
                if (!IsValidFloraPosition(tx, tz, tuftWidth * 0.38f))
                    continue;

                var ty = SampleTerrainY(tx, tz);
                var tuftHeight = tuftWidth * NextRange(0.50f, 0.74f);
                var tuftLeanX = baseLeanX + NextRange(-0.10f, 0.10f);
                var tuftLeanZ = baseLeanZ + NextRange(-0.10f, 0.10f);

                AppendGrassTuftGeometry(
                    grassVerts, grassNormals, grassUvs, grassCols, grassTris,
                    new Vector3(tx, ty, tz), tuftWidth, tuftHeight, tuftLeanX, tuftLeanZ,
                    VaryFoliageColor(profile.GrassTint));

                if (t < 2)
                    AppendContactShadow(shadowVerts, shadowUvs, shadowTris, tx, tz, tuftWidth * 0.45f, tuftWidth * 0.45f, 0f, false, tuftHeight * 0.55f);

                sumX += tx;
                sumZ += tz;
                placedTufts++;
            }

            if (placedTufts > 0)
            {
                var cx = sumX / placedTufts;
                var cz = sumZ / placedTufts;
                AppendContactShadow(
                    shadowVerts, shadowUvs, shadowTris,
                    cx, cz, majorR * 0.88f, minorR * 0.92f, patchYaw, true, 0.55f);
                grassPatchCenters.Add(flat);
                placedCount++;
            }
        }
    }

    private void BuildFloraShadowsObject(List<Vector3> verts, List<Vector2> uvs, List<int> tris)
    {
        if (verts.Count == 0)
            return;
        var decalShader = TreadShredShaders.Load(DecalShaderName, DecalShaderResource);
        if (decalShader == null)
            return;

        var shadowMat = new Material(decalShader)
        {
            name = "BackdropFloraShadowsMat",
            mainTexture = cachedShadowTex,
            color = timeOfDay.ContactShadowColor
        };
        createdMaterials.Add(shadowMat);

        var mesh = new Mesh
        {
            name = "BackdropFloraShadowsMesh",
            vertices = verts.ToArray(),
            uv = uvs.ToArray(),
            triangles = tris.ToArray()
        };
        mesh.RecalculateBounds();
        mesh.UploadMeshData(true);
        createdMeshes.Add(mesh);

        CreateMeshObject("BackdropFloraShadows", mesh, shadowMat, false);
    }

    private void AppendContactShadow(
        List<Vector3> verts,
        List<Vector2> uvs,
        List<int> tris,
        float worldX,
        float worldZ,
        float radiusX,
        float radiusZ,
        float yawRad,
        bool useExplicitYaw,
        float castHeight)
    {
        var sunHoriz = new Vector2(timeOfDay.SunDirection.x, timeOfDay.SunDirection.z);
        if (sunHoriz.sqrMagnitude > 1e-4f)
            sunHoriz.Normalize();
        else
            sunHoriz = new Vector2(0f, 1f);

        var awayX = -sunHoriz.x;
        var awayZ = -sunHoriz.y;
        var shift = castHeight * 0.14f * timeOfDay.ShadowElongation;
        var cx = worldX + awayX * shift;
        var cz = worldZ + awayZ * shift;

        float axX;
        float axZ;
        float bxX;
        float bxZ;
        if (useExplicitYaw)
        {
            var c = Mathf.Cos(yawRad);
            var s = Mathf.Sin(yawRad);
            axX = c * radiusX;
            axZ = s * radiusX;
            bxX = -s * radiusZ;
            bxZ = c * radiusZ;
        }
        else
        {
            var longR = radiusX * timeOfDay.ShadowElongation;
            var wideR = radiusZ;
            axX = awayX * longR;
            axZ = awayZ * longR;
            bxX = -awayZ * wideR;
            bxZ = awayX * wideR;
        }

        if (!useExplicitYaw)
        {
            var rootR = radiusX * 0.78f;
            var rootW = radiusZ * 0.78f;
            var rx0 = worldX - rootR;
            var rz0 = worldZ - rootW;
            var rx1 = worldX + rootR;
            var rz1 = worldZ - rootW;
            var rx2 = worldX + rootR;
            var rz2 = worldZ + rootW;
            var rx3 = worldX - rootR;
            var rz3 = worldZ + rootW;

            var rootStart = verts.Count;
            verts.Add(new Vector3(rx0, SampleTerrainY(rx0, rz0) + 0.035f, rz0));
            verts.Add(new Vector3(rx1, SampleTerrainY(rx1, rz1) + 0.035f, rz1));
            verts.Add(new Vector3(rx2, SampleTerrainY(rx2, rz2) + 0.035f, rz2));
            verts.Add(new Vector3(rx3, SampleTerrainY(rx3, rz3) + 0.035f, rz3));

            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(1f, 0f));
            uvs.Add(new Vector2(1f, 1f));
            uvs.Add(new Vector2(0f, 1f));

            tris.Add(rootStart);
            tris.Add(rootStart + 1);
            tris.Add(rootStart + 2);
            tris.Add(rootStart);
            tris.Add(rootStart + 2);
            tris.Add(rootStart + 3);
        }

        var x0 = cx - axX - bxX;
        var z0 = cz - axZ - bxZ;
        var x1 = cx + axX - bxX;
        var z1 = cz + axZ - bxZ;
        var x2 = cx + axX + bxX;
        var z2 = cz + axZ + bxZ;
        var x3 = cx - axX + bxX;
        var z3 = cz - axZ + bxZ;

        var start = verts.Count;
        verts.Add(new Vector3(x0, SampleTerrainY(x0, z0) + 0.045f, z0));
        verts.Add(new Vector3(x1, SampleTerrainY(x1, z1) + 0.045f, z1));
        verts.Add(new Vector3(x2, SampleTerrainY(x2, z2) + 0.045f, z2));
        verts.Add(new Vector3(x3, SampleTerrainY(x3, z3) + 0.045f, z3));

        uvs.Add(new Vector2(0f, 0f));
        uvs.Add(new Vector2(1f, 0f));
        uvs.Add(new Vector2(1f, 1f));
        uvs.Add(new Vector2(0f, 1f));

        tris.Add(start);
        tris.Add(start + 1);
        tris.Add(start + 2);
        tris.Add(start);
        tris.Add(start + 2);
        tris.Add(start + 3);
    }

    private float SampleEcologicalSuitability(float worldX, float worldZ, float outward)
    {
        var groveNoise = ValueNoise(worldX * 0.032f + terrainPhaseA * 1.3f, worldZ * 0.032f - terrainPhaseB * 1.1f);
        var washSignal = 1f - Mathf.Abs(ValueNoise(worldX * 0.046f - terrainPhaseB, worldZ * 0.046f + terrainPhaseA) * 2f - 1f);
        var outskirtAffinity = (1f - SmoothRange(0f, 22f, Mathf.Abs(outward - 18f))) * 0.30f;
        var foothillAffinity = (1f - SmoothRange(0f, 30f, Mathf.Abs(outward - 56f))) * 0.28f;
        return Mathf.Clamp01(groveNoise * 0.46f + washSignal * 0.34f + outskirtAffinity + foothillAffinity);
    }

    private Color VaryFoliageColor(Color baseTint)
    {
        var valueShift = NextRange(-0.08f, 0.08f);
        var warmShift = NextRange(-0.04f, 0.05f);
        var r = Mathf.Clamp((baseTint.r + valueShift + warmShift) * timeOfDay.ShrubGrade.r, 0.66f, 0.98f);
        var g = Mathf.Clamp((baseTint.g + valueShift) * timeOfDay.ShrubGrade.g, 0.66f, 0.98f);
        var b = Mathf.Clamp((baseTint.b + valueShift - warmShift * 0.5f) * timeOfDay.ShrubGrade.b, 0.64f, 0.98f);
        return new Color(r, g, b, 1f);
    }

    private static Vector3 ComputeSphericalNormal(Vector3 vertexPos, Vector3 canopyCenter, float minUp)
    {
        var n = vertexPos - canopyCenter;
        n.y = Mathf.Max(n.y * 1.15f, minUp);
        return n.sqrMagnitude > 1e-5f ? n.normalized : Vector3.up;
    }

    private void AppendShrubGeometry(
        List<Vector3> verts,
        List<Vector3> normals,
        List<Vector2> uvs,
        List<Color32> cols,
        List<int> tris,
        Vector3 worldPos,
        float width,
        float height,
        int planes,
        int crownCards,
        Color tint)
    {
        var baseYaw = NextRange(0f, 180f);
        var halfW = width * 0.5f;
        var baseY = worldPos.y - NextRange(0.20f, 0.24f);
        var clusterLeanX = NextRange(-0.14f, 0.14f) * height;
        var clusterLeanZ = NextRange(-0.14f, 0.14f) * height;
        var canopyCenter = new Vector3(worldPos.x + clusterLeanX * 0.35f, baseY + height * 0.34f, worldPos.z + clusterLeanZ * 0.35f);
        var minNormalUp = height * 0.14f;

        for (var p = 0; p < planes; p++)
        {
            var yaw = (baseYaw + p * (180f / planes) + NextRange(-16f, 16f)) * Mathf.Deg2Rad;
            var planeHalfW = halfW * NextRange(0.78f, 1.16f);
            var planeH = height * NextRange(0.78f, 1.16f);
            var planeBaseY = baseY + NextRange(-0.04f, 0.02f);
            var rootJitterX = NextRange(-0.08f, 0.08f) * width;
            var rootJitterZ = NextRange(-0.08f, 0.08f) * width;
            var dx = Mathf.Cos(yaw) * planeHalfW;
            var dz = Mathf.Sin(yaw) * planeHalfW;
            var outX = Mathf.Sin(yaw);
            var outZ = -Mathf.Cos(yaw);
            var tilt = planeH * NextRange(0.12f, 0.30f) * (p % 2 == 0 ? 1f : -1f);
            var leftH = planeH * NextRange(0.92f, 1.06f);
            var rightH = planeH * NextRange(0.92f, 1.06f);
            var flipU = (p & 1) == 1;

            var cardShade = NextRange(0.86f, 1.05f);
            var topCol = (Color32)new Color(
                Mathf.Clamp01(tint.r * 1.02f * cardShade),
                Mathf.Clamp01(tint.g * 1.02f * cardShade),
                Mathf.Clamp01(tint.b * 1.00f * cardShade),
                1f);
            var rootCol = (Color32)new Color(
                Mathf.Clamp01(tint.r * 0.30f * cardShade),
                Mathf.Clamp01(tint.g * 0.29f * cardShade),
                Mathf.Clamp01(tint.b * 0.28f * cardShade),
                1f);

            var cx = worldPos.x + rootJitterX;
            var cz = worldPos.z + rootJitterZ;
            var topShiftX = outX * tilt + clusterLeanX;
            var topShiftZ = outZ * tilt + clusterLeanZ;

            var v0 = new Vector3(cx - dx, planeBaseY, cz - dz);
            var v1 = new Vector3(cx + dx, planeBaseY, cz + dz);
            var v2 = new Vector3(cx + dx + topShiftX, planeBaseY + rightH, cz + dz + topShiftZ);
            var v3 = new Vector3(cx - dx + topShiftX, planeBaseY + leftH, cz - dz + topShiftZ);

            var start = verts.Count;
            verts.Add(v0);
            verts.Add(v1);
            verts.Add(v2);
            verts.Add(v3);

            normals.Add(ComputeSphericalNormal(v0, canopyCenter, minNormalUp));
            normals.Add(ComputeSphericalNormal(v1, canopyCenter, minNormalUp));
            normals.Add(ComputeSphericalNormal(v2, canopyCenter, minNormalUp));
            normals.Add(ComputeSphericalNormal(v3, canopyCenter, minNormalUp));

            uvs.Add(new Vector2(flipU ? 1f : 0f, 0f));
            uvs.Add(new Vector2(flipU ? 0f : 1f, 0f));
            uvs.Add(new Vector2(flipU ? 0f : 1f, 1f));
            uvs.Add(new Vector2(flipU ? 1f : 0f, 1f));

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

        for (var cIdx = 0; cIdx < crownCards; cIdx++)
        {
            var capYaw = (baseYaw + 28f + cIdx * 88f + NextRange(-24f, 24f)) * Mathf.Deg2Rad;
            var capRadius = halfW * (cIdx == 0 ? NextRange(0.70f, 0.86f) : NextRange(0.56f, 0.74f));
            var cosY = Mathf.Cos(capYaw) * capRadius;
            var sinY = Mathf.Sin(capYaw) * capRadius;
            var capY = baseY + height * (cIdx == 0 ? NextRange(0.50f, 0.60f) : NextRange(0.62f, 0.74f));
            var pitch = height * NextRange(0.14f, 0.28f);
            var roll = height * NextRange(-0.08f, 0.08f);
            var capOffX = clusterLeanX * 0.55f + NextRange(-0.10f, 0.10f) * width;
            var capOffZ = clusterLeanZ * 0.55f + NextRange(-0.10f, 0.10f) * width;
            var flipU = (cIdx & 1) == 1;

            var crownShade = NextRange(0.88f, 1.04f);
            var crownLowCol = (Color32)new Color(
                Mathf.Clamp01(tint.r * 0.78f * crownShade),
                Mathf.Clamp01(tint.g * 0.78f * crownShade),
                Mathf.Clamp01(tint.b * 0.76f * crownShade),
                1f);
            var crownHighCol = (Color32)new Color(
                Mathf.Clamp01(tint.r * 1.04f * crownShade),
                Mathf.Clamp01(tint.g * 1.04f * crownShade),
                Mathf.Clamp01(tint.b * 1.02f * crownShade),
                1f);

            var cx = worldPos.x + capOffX;
            var cz = worldPos.z + capOffZ;
            var v0 = new Vector3(cx - cosY + sinY, capY - pitch - roll, cz - sinY - cosY);
            var v1 = new Vector3(cx + cosY + sinY, capY - pitch * 0.82f + roll, cz + sinY - cosY);
            var v2 = new Vector3(cx + cosY - sinY, capY + pitch + roll * 0.7f, cz + sinY + cosY);
            var v3 = new Vector3(cx - cosY - sinY, capY + pitch * 0.88f - roll * 0.7f, cz - sinY + cosY);

            var start = verts.Count;
            verts.Add(v0);
            verts.Add(v1);
            verts.Add(v2);
            verts.Add(v3);

            normals.Add(ComputeSphericalNormal(v0, canopyCenter, height * 0.45f));
            normals.Add(ComputeSphericalNormal(v1, canopyCenter, height * 0.45f));
            normals.Add(ComputeSphericalNormal(v2, canopyCenter, height * 0.58f));
            normals.Add(ComputeSphericalNormal(v3, canopyCenter, height * 0.58f));

            uvs.Add(new Vector2(flipU ? 0.92f : 0.08f, 0.30f));
            uvs.Add(new Vector2(flipU ? 0.08f : 0.92f, 0.30f));
            uvs.Add(new Vector2(flipU ? 0.08f : 0.92f, 0.96f));
            uvs.Add(new Vector2(flipU ? 0.92f : 0.08f, 0.96f));

            cols.Add(crownLowCol);
            cols.Add(crownLowCol);
            cols.Add(crownHighCol);
            cols.Add(crownHighCol);

            tris.Add(start);
            tris.Add(start + 2);
            tris.Add(start + 1);
            tris.Add(start);
            tris.Add(start + 3);
            tris.Add(start + 2);
        }
    }

    private void AppendGrassTuftGeometry(
        List<Vector3> verts,
        List<Vector3> normals,
        List<Vector2> uvs,
        List<Color32> cols,
        List<int> tris,
        Vector3 worldPos,
        float width,
        float height,
        float leanX,
        float leanZ,
        Color tint)
    {
        var baseYaw = NextRange(0f, 180f);
        var topCol = (Color32)new Color(
            Mathf.Clamp01(tint.r * 1.03f),
            Mathf.Clamp01(tint.g * 1.03f),
            Mathf.Clamp01(tint.b * 1.00f),
            1f);
        var rootCol = (Color32)new Color(tint.r * 0.34f, tint.g * 0.33f, tint.b * 0.30f, 1f);
        var halfW = width * 0.5f;
        var baseY = worldPos.y - NextRange(0.15f, 0.19f);
        var tuftCenter = new Vector3(worldPos.x, baseY - height * 0.15f, worldPos.z);

        for (var p = 0; p < 3; p++)
        {
            var yaw = (baseYaw + p * 60f + NextRange(-15f, 15f)) * Mathf.Deg2Rad;
            var planeHalfW = halfW * NextRange(0.84f, 1.16f);
            var planeH = height * NextRange(0.82f, 1.16f);
            var dx = Mathf.Cos(yaw) * planeHalfW;
            var dz = Mathf.Sin(yaw) * planeHalfW;
            var outX = Mathf.Sin(yaw);
            var outZ = -Mathf.Cos(yaw);
            var splay = planeH * NextRange(0.18f, 0.36f) * (p % 2 == 0 ? 1f : -1f);
            var topShiftX = outX * splay + leanX * planeH;
            var topShiftZ = outZ * splay + leanZ * planeH;
            var flipU = (p & 1) == 1;

            var v0 = new Vector3(worldPos.x - dx, baseY, worldPos.z - dz);
            var v1 = new Vector3(worldPos.x + dx, baseY, worldPos.z + dz);
            var v2 = new Vector3(worldPos.x + dx + topShiftX, baseY + planeH, worldPos.z + dz + topShiftZ);
            var v3 = new Vector3(worldPos.x - dx + topShiftX, baseY + planeH, worldPos.z - dz + topShiftZ);

            var start = verts.Count;
            verts.Add(v0);
            verts.Add(v1);
            verts.Add(v2);
            verts.Add(v3);

            normals.Add(ComputeSphericalNormal(v0, tuftCenter, planeH * 0.72f));
            normals.Add(ComputeSphericalNormal(v1, tuftCenter, planeH * 0.72f));
            normals.Add(ComputeSphericalNormal(v2, tuftCenter, planeH * 0.92f));
            normals.Add(ComputeSphericalNormal(v3, tuftCenter, planeH * 0.92f));

            uvs.Add(new Vector2(flipU ? 1f : 0f, 0f));
            uvs.Add(new Vector2(flipU ? 0f : 1f, 0f));
            uvs.Add(new Vector2(flipU ? 0f : 1f, 1f));
            uvs.Add(new Vector2(flipU ? 1f : 0f, 1f));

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
    }

    private float SampleTerrainY(float worldX, float worldZ)
    {
        var dx = worldX - arenaCenter.x;
        var dz = worldZ - arenaCenter.z;
        var radial = Mathf.Sqrt(dx * dx + dz * dz);
        var angle = Mathf.Atan2(dz, dx);
        var dirX = Mathf.Cos(angle);
        var dirZ = Mathf.Sin(angle);
        var wallDist = PerimeterDistance(dirX, dirZ, innerHalfX, innerHalfZ);
        var floorDist = FloorEdgeDistance(dirX, dirZ, wallDist);
        var circleBase = Mathf.Max(innerHalfX, innerHalfZ) + 4f;

        var extra = Mathf.Max(0f, radial - floorDist);
        for (var iter = 0; iter < 3; iter++)
        {
            var morph = Mathf.Clamp01(extra / 110f);
            var predicted = Mathf.Lerp(floorDist, circleBase, morph * 0.72f) + extra;
            extra = Mathf.Max(0f, extra + (radial - predicted));
        }

        if (extra <= 2.8f)
        {
            var southMask = ComputeSouthMask(dirZ, 6f);
            var swell = ValueNoise(worldX * 0.08f + terrainPhaseA, worldZ * 0.08f + terrainPhaseB);
            var ring2Y = floorY + (swell * 0.35f - 0.05f) * southMask;
            var t = Mathf.Clamp01((extra - 0.6f) / 2.2f);
            return Mathf.Lerp(floorY - 0.02f, ring2Y, t);
        }

        var innerY = SampleInnerTerrainHeight(worldX, worldZ, extra, angle);
        var outerStartExtra = OuterExtraDistances[0];
        var outerBlendExtra = OuterExtraDistances[1];
        if (extra <= outerStartExtra)
            return innerY;

        var outerY = SampleOuterRidgeHeight(worldX, worldZ, extra, angle);
        if (extra < outerBlendExtra)
        {
            var outerStart = SampleInnerTerrainHeight(worldX, worldZ, outerStartExtra, angle) - 1.1f;
            var blendT = (extra - outerStartExtra) / (outerBlendExtra - outerStartExtra);
            var blendedOuter = Mathf.Lerp(outerStart, outerY, blendT);
            return Mathf.Max(innerY, blendedOuter);
        }

        if (extra <= 82f)
            return Mathf.Max(innerY, outerY);

        return outerY;
    }

    private bool IsValidFloraPosition(float worldX, float worldZ, float footprintRadius)
    {
        if (IsInSouthCameraCorridor(worldX, worldZ))
            return false;
        var marginX = innerHalfX + footprintRadius + 2.6f;
        var marginZ = innerHalfZ + footprintRadius + 2.6f;
        return Mathf.Abs(worldX - arenaCenter.x) > marginX || Mathf.Abs(worldZ - arenaCenter.z) > marginZ;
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
        return NextRange(-0.58f, Mathf.PI + 0.58f);
    }

    private bool IsInSouthCameraCorridor(float worldX, float worldZ)
    {
        return worldZ < arenaCenter.z - innerHalfZ - 1.5f && Mathf.Abs(worldX - arenaCenter.x) < innerHalfX + 7.5f;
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

        EnsureSharedUtilityAssets();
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

                var sunTip = SmoothRange(0.30f, 0.95f, leafDepth) * 0.24f;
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
                var tipDry = SmoothRange(0.78f, 1.0f, bestT);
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

    private static Texture2D BuildContactShadowTexture()
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "BackdropFloraShadowTex",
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
                var radial = Mathf.Clamp01(1f - dist);
                var soft = radial * radial * (3f - 2f * radial);
                var dapple = 0.80f + 0.20f * ValueNoise(x * 0.24f + 4.7f, y * 0.24f - 3.1f);
                var outerShadow = Mathf.Pow(soft, 1.15f) * dapple * 0.78f;
                var rootCore = Mathf.Pow(soft, 2.55f) * 0.50f;
                var alpha = Mathf.Clamp01(outerShadow + rootCore);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static ClimateFloraProfile FloraProfileForGround(int ground)
    {
        switch (ground)
        {
            case 1:
                return new ClimateFloraProfile(
                    "Flora/shrub-sagebrush",
                    "Flora/accent-pricklypear",
                    "Flora/grass-arid",
                    new Color(0.94f, 0.92f, 0.86f, 1f),
                    new Color(0.94f, 0.94f, 0.88f, 1f),
                    new Color(0.96f, 0.92f, 0.84f, 1f),
                    new Vector4(1.35f, 0.085f, 0.028f, 0.068f),
                    0.76f, 0.92f, 0.28f, 3, false);
            case 2:
                return new ClimateFloraProfile(
                    "Flora/shrub-chaparral",
                    "Flora/shrub-sagebrush",
                    "Flora/grass-steppe",
                    new Color(0.92f, 0.94f, 0.86f, 1f),
                    new Color(0.90f, 0.93f, 0.88f, 1f),
                    new Color(0.94f, 0.94f, 0.86f, 1f),
                    new Vector4(1.60f, 0.110f, 0.036f, 0.074f),
                    0.78f, 0.78f, 0.90f, 4, true);
            case 3:
                return new ClimateFloraProfile(
                    "Flora/shrub-mesquite",
                    "Flora/accent-agave",
                    "Flora/grass-arid",
                    new Color(0.96f, 0.90f, 0.84f, 1f),
                    new Color(0.94f, 0.92f, 0.88f, 1f),
                    new Color(0.98f, 0.90f, 0.82f, 1f),
                    new Vector4(1.45f, 0.095f, 0.032f, 0.072f),
                    0.82f, 0.84f, 0.36f, 4, true);
            case 4:
                return new ClimateFloraProfile(
                    "Flora/shrub-highland",
                    "Flora/accent-fern",
                    "Flora/grass-steppe",
                    new Color(0.90f, 0.95f, 0.90f, 1f),
                    new Color(0.90f, 0.96f, 0.90f, 1f),
                    new Color(0.92f, 0.95f, 0.88f, 1f),
                    new Vector4(2.10f, 0.155f, 0.052f, 0.086f),
                    0.78f, 0.76f, 1.25f, 4, true);
            case 5:
                return new ClimateFloraProfile(
                    "Flora/shrub-ocotillo",
                    "Flora/accent-barrelcactus",
                    "Flora/grass-arid",
                    new Color(0.96f, 0.90f, 0.84f, 1f),
                    new Color(0.95f, 0.93f, 0.86f, 1f),
                    new Color(0.98f, 0.91f, 0.82f, 1f),
                    new Vector4(1.50f, 0.092f, 0.030f, 0.070f),
                    0.96f, 0.86f, 0.16f, 4, true);
            case 6:
                return new ClimateFloraProfile(
                    "Flora/shrub-dune",
                    "Flora/accent-agave",
                    "Flora/grass-dune",
                    new Color(0.98f, 0.94f, 0.84f, 1f),
                    new Color(0.96f, 0.94f, 0.86f, 1f),
                    new Color(0.99f, 0.95f, 0.84f, 1f),
                    new Vector4(2.25f, 0.170f, 0.058f, 0.082f),
                    0.74f, 0.84f, 0.38f, 4, true);
            case 7:
                return new ClimateFloraProfile(
                    "Flora/shrub-alpine",
                    "Flora/accent-fern",
                    "Flora/grass-alpine",
                    new Color(0.88f, 0.93f, 0.96f, 1f),
                    new Color(0.88f, 0.94f, 0.95f, 1f),
                    new Color(0.90f, 0.94f, 0.95f, 1f),
                    new Vector4(1.95f, 0.135f, 0.046f, 0.088f),
                    0.82f, 0.76f, 1.20f, 4, true);
            default:
                return new ClimateFloraProfile(
                    "Flora/shrub-volcanic",
                    "Flora/accent-fern",
                    "Flora/grass-arid",
                    new Color(0.94f, 0.88f, 0.84f, 1f),
                    new Color(0.92f, 0.90f, 0.86f, 1f),
                    new Color(0.94f, 0.88f, 0.82f, 1f),
                    new Vector4(1.75f, 0.120f, 0.042f, 0.078f),
                    0.78f, 0.76f, 1.15f, 4, true);
        }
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
                    0.0f, 0.0f, 0.0f, 0.0f,
                    Hex(0xB4, 0x64, 0x44),
                    Hex(0xFF, 0xD6, 0xA8), 1.42f, new Vector3(38f, -24f, 0f),
                    Hex(0x7C, 0x66, 0x6A),
                    new Color(1.06f, 0.88f, 0.74f, 1f),
                    new Color(1.02f, 0.94f, 0.86f, 1f),
                    Hex(0xD8, 0x8C, 0x5C), 0.06f, 0.36f,
                    Hex(0xC2, 0x70, 0x4C), 0.46f,
                    Color.black, 0.0f,
                    1.0f, 1.15f,
                    Hex(0xFF, 0xA8, 0x54), 0.48f,
                    0.62f, new Color(0.10f, 0.05f, 0.06f, 0.52f), 1.28f);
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
                    0.0f, 0.0f, 0.0f, 0.0f,
                    Hex(0xCE, 0xC6, 0xB2),
                    Hex(0xFF, 0xF8, 0xEA), 1.56f, new Vector3(58f, 24f, 0f),
                    Hex(0x98, 0xA4, 0xB2),
                    new Color(1.08f, 1.04f, 0.96f, 1f),
                    new Color(1.00f, 1.00f, 0.97f, 1f),
                    Hex(0xDE, 0xD0, 0xB2), 0.05f, 0.20f,
                    Hex(0xCE, 0xC8, 0xB8), 0.36f,
                    Color.black, 0.0f,
                    1.0f, 1.15f,
                    Hex(0xFF, 0xFA, 0xE6), 0.28f,
                    0.38f, new Color(0.06f, 0.05f, 0.04f, 0.54f), 1.06f);
            case TimeOfDay.MoonlitNight:
                return new TimeOfDayConfig(
                    Hex(0x20, 0x36, 0x5C),
                    Hex(0x0B, 0x18, 0x36),
                    Hex(0x03, 0x07, 0x16),
                    Hex(0x09, 0x10, 0x20),
                    Hex(0x16, 0x24, 0x42),
                    Hex(0x7E, 0xAC, 0xE8),
                    Hex(0xEC, 0xF4, 0xFF),
                    new Vector3(0.24f, 0.125f, 0.962f),
                    0.99905f, 54f, 0.46f, 0.95f,
                    1.0f, 0.54f, 1.0f, 0.65f,
                    Hex(0x1B, 0x2C, 0x4A),
                    Hex(0xB8, 0xD2, 0xFF), 1.24f, new Vector3(42f, 28f, 0f),
                    Hex(0x4E, 0x60, 0x82),
                    new Color(0.52f, 0.64f, 0.86f, 1f),
                    new Color(0.76f, 0.85f, 1.00f, 1f),
                    Hex(0x48, 0x64, 0x92), 0.042f, 0.48f,
                    Hex(0x1E, 0x31, 0x54), 0.42f,
                    Hex(0x88, 0xB8, 0xF8), 0.38f,
                    0.68f, 0.84f,
                    Hex(0x98, 0xC4, 0xFA), 0.58f,
                    0.34f, new Color(0.02f, 0.04f, 0.09f, 0.48f), 1.22f);
            case TimeOfDay.StarlitNight:
                return new TimeOfDayConfig(
                    Hex(0x14, 0x20, 0x3C),
                    Hex(0x06, 0x0B, 0x1D),
                    Hex(0x02, 0x03, 0x0A),
                    Hex(0x04, 0x07, 0x12),
                    Hex(0x0A, 0x10, 0x20),
                    Hex(0x38, 0x50, 0x7A),
                    Hex(0x88, 0xA4, 0xD8),
                    new Vector3(-0.22f, 0.14f, 0.965f),
                    0.9992f, 70f, 0.26f, 1.0f,
                    0.0f, 0.0f, 1.75f, 1.85f,
                    Hex(0x10, 0x1A, 0x30),
                    Hex(0x9E, 0xB8, 0xEC), 1.12f, new Vector3(48f, -22f, 0f),
                    Hex(0x46, 0x54, 0x72),
                    new Color(0.42f, 0.50f, 0.68f, 1f),
                    new Color(0.66f, 0.74f, 0.88f, 1f),
                    Hex(0x28, 0x38, 0x58), 0.025f, 0.18f,
                    Hex(0x12, 0x1E, 0x38), 0.36f,
                    Hex(0x46, 0x62, 0x98), 0.0f,
                    0.56f, 0.72f,
                    Hex(0x5A, 0x78, 0xAC), 0.22f,
                    0.20f, new Color(0.01f, 0.02f, 0.05f, 0.44f), 1.08f);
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
                    0.0f, 0.0f, 0.0f, 0.0f,
                    Hex(0xC8, 0x92, 0x78),
                    Hex(0xFF, 0xE2, 0xC2), 1.40f, new Vector3(34f, 34f, 0f),
                    Hex(0x76, 0x76, 0x8E),
                    new Color(1.04f, 0.94f, 0.84f, 1f),
                    new Color(1.01f, 0.96f, 0.90f, 1f),
                    Hex(0xE2, 0xB4, 0x96), 0.06f, 0.34f,
                    Hex(0xD2, 0x9B, 0x80), 0.44f,
                    Color.black, 0.0f,
                    1.0f, 1.15f,
                    Hex(0xFF, 0xD2, 0x9A), 0.44f,
                    0.56f, new Color(0.08f, 0.06f, 0.09f, 0.50f), 1.24f);
        }
    }

    private static float SmoothRange(float edge0, float edge1, float x)
    {
        var span = edge1 - edge0;
        if (Mathf.Abs(span) < 1e-6f)
            return x >= edge1 ? 1f : 0f;
        var t = Mathf.Clamp01((x - edge0) / span);
        return t * t * (3f - 2f * t);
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
