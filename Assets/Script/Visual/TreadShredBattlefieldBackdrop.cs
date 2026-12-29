using System.Collections;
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
    private const string GroundBlendShaderName = "TreadShred/GroundBlend";
    private const string GroundBlendShaderResource = "Shaders/TreadShredGroundBlend";
    private const string FoliageShaderName = "TreadShred/DesertFoliage";
    private const string FoliageShaderResource = "Shaders/TreadShredDesertFoliage";
    private const string DecalShaderName = "TreadShred/Decal";
    private const string DecalShaderResource = "Shaders/TreadShredDecal";
    private const string SparkShaderResource = "Shaders/TreadShredSparkUnlit";
    private const float BaseSkyDomeRadius = 380f;
    private const float MinimumFarClip = 440f;
    private const int TerrainSectors = 108;
    private const int OuterTerrainSectors = 320;
    private const int OuterTextureSize = 128;
    private const int DustWispCount = 6;
    private const int SoaringBirdCount = 3;
    private const float DistantMpbInterval = 1f / 30f;

    private static readonly float[] InnerExtraDistances =
    {
        5f, 12f, 22f, 32f, 42f
    };

    private static readonly float[] BlendExtraDistances =
    {
        42f, 50f, 60f, 72f, 86f
    };

    private static readonly float[] OuterExtraDistances =
    {
        41.4f, 42f, 52f, 66f, 84f, 106f, 126f, 140f, 152f, 164f, 176f, 188f, 200f, 211f, 222f, 233f, 244f, 255f, 268f, 294f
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
    private static readonly int FloorTexId = Shader.PropertyToID("_FloorTex");
    private static readonly int FloorColorId = Shader.PropertyToID("_FloorColor");
    private static readonly int FloorUVParamsId = Shader.PropertyToID("_FloorUVParams");
    private static readonly int FloorSunDirId = Shader.PropertyToID("_FloorSunDir");
    private static readonly int FloorSunColorId = Shader.PropertyToID("_FloorSunColor");
    private static readonly int FloorAmbientColorId = Shader.PropertyToID("_FloorAmbientColor");
    private static readonly int RockTexId = Shader.PropertyToID("_RockTex");
    private static readonly int DetailNormalId = Shader.PropertyToID("_DetailNormal");
    private static readonly int RockNormalId = Shader.PropertyToID("_RockNormal");
    private static readonly int SnowTexId = Shader.PropertyToID("_SnowTex");
    private static readonly int SnowNormalId = Shader.PropertyToID("_SnowNormal");
    private static readonly int AerialColorId = Shader.PropertyToID("_AerialColor");
    private static readonly int AerialStrengthId = Shader.PropertyToID("_AerialStrength");
    private static readonly int MoonGlowColorId = Shader.PropertyToID("_MoonGlowColor");
    private static readonly int MoonGlowStrengthId = Shader.PropertyToID("_MoonGlowStrength");
    private static readonly int SnowLineHeightId = Shader.PropertyToID("_SnowLineHeight");
    private static readonly int SnowCoverageId = Shader.PropertyToID("_SnowCoverage");
    private static readonly int SnowColorId = Shader.PropertyToID("_SnowColor");
    private static readonly int SnowShadowColorId = Shader.PropertyToID("_SnowShadowColor");
    private static readonly int AlpenglowColorId = Shader.PropertyToID("_AlpenglowColor");
    private static readonly int AlpenglowStrengthId = Shader.PropertyToID("_AlpenglowStrength");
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
    private static int cachedClimateGround = -1;
    private static Texture2D cachedDustTex;
    private static Texture2D cachedShadowTex;

    private readonly List<Mesh> createdMeshes = new List<Mesh>();
    private readonly List<Material> createdMaterials = new List<Material>();
    private readonly List<Texture2D> createdTextures = new List<Texture2D>();

    private MaterialPropertyBlock runtimeBlock;
    private Transform skyDomeTransform;
    private Camera cachedCamera;
    private Material innerTerrainMaterial;
    private Material blendTerrainMaterial;
    private Material outerTerrainMaterial;
    private Renderer arenaFloorRenderer;
    private Material lastSyncedFloorMaterial;
    private Texture lastSyncedFloorTexture;
    private string expectedFloorTextureName;
    private int floorSyncAttempts;
    private bool floorMaterialSynced;
    private int currentGround;
    private float distantMpbAccumulator;
    private DustWisp[] dustWisps;
    private SoaringBird[] soaringBirds;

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
        public readonly float FloraDensity;
        public readonly float GrassDensity;
        public readonly float RockDensity;
        public readonly float HillClimbDensity;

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
            bool accentHasCrown,
            float floraDensity,
            float grassDensity,
            float rockDensity,
            float hillClimbDensity)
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
            FloraDensity = floraDensity;
            GrassDensity = grassDensity;
            RockDensity = rockDensity;
            HillClimbDensity = hillClimbDensity;
        }
    }

    private readonly struct AridPalette
    {
        public readonly Color MidTerrain;
        public readonly Color HillColor;
        public readonly Color StrataAccent;
        public readonly float HillHeight;
        public readonly float MesaFlatness;
        public readonly float SnowLineHeight;
        public readonly float SnowCoverage;
        public readonly float PeakSharpness;

        public AridPalette(
            Color midTerrain,
            Color hillColor,
            Color strataAccent,
            float hillHeight,
            float mesaFlatness,
            float snowLineHeight,
            float snowCoverage,
            float peakSharpness)
        {
            MidTerrain = midTerrain;
            HillColor = hillColor;
            StrataAccent = strataAccent;
            HillHeight = hillHeight;
            MesaFlatness = mesaFlatness;
            SnowLineHeight = snowLineHeight;
            SnowCoverage = snowCoverage;
            PeakSharpness = peakSharpness;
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
        public readonly Color SnowColor;
        public readonly Color SnowShadowColor;
        public readonly Color AlpenglowColor;
        public readonly float AlpenglowStrength;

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
            float shadowElongation,
            Color snowColor,
            Color snowShadowColor,
            Color alpenglowColor,
            float alpenglowStrength)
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
            SnowColor = snowColor;
            SnowShadowColor = snowShadowColor;
            AlpenglowColor = alpenglowColor;
            AlpenglowStrength = alpenglowStrength;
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

    private struct SoaringBird
    {
        public Transform Transform;
        public Vector3 OrbitCenter;
        public float OrbitRadiusX;
        public float OrbitRadiusZ;
        public float AltitudeAmplitude;
        public float Angle;
        public float AngularSpeed;
        public float BankAngle;
        public float Scale;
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
        cachedClimateGround = -1;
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
        UnloadClimateResourceCaches();
        DestroyStatic(ref cachedDustTex);
        DestroyStatic(ref cachedShadowTex);
    }

    private static void UnloadClimateResourceCaches()
    {
        foreach (var tex in cachedFloraResources.Values)
        {
            if (tex != null)
                Resources.UnloadAsset(tex);
        }
        cachedFloraResources.Clear();

        foreach (var tex in cachedTerrainResources.Values)
        {
            if (tex != null)
                Resources.UnloadAsset(tex);
        }
        cachedTerrainResources.Clear();
        cachedClimateGround = -1;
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

    public static bool IsNightScene(string sceneName)
    {
        if (!TryParseMission(sceneName, out var mission))
            return false;
        var tod = TimeOfDayForMission(mission);
        return tod == TimeOfDay.MoonlitNight || tod == TimeOfDay.StarlitNight;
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
        if (cachedClimateGround != -1 && cachedClimateGround != currentGround)
            UnloadClimateResourceCaches();
        cachedClimateGround = currentGround;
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
        BuildSoaringBirds();
        SyncSkyDome();
        UpdateDustHaze(0f, true);
        UpdateSoaringBirds(0f);
    }

    private void Start()
    {
        SyncInnerTerrainMaterialWithFloor();
        TreadShredExplosions.Prewarm();
        TreadShredImpact.Prewarm();
        TreadShredWreck.Prewarm();
        StartCoroutine(RehearseFirstKill());
    }

    private static IEnumerator RehearseFirstKill()
    {
        yield return null;
        TreadShredKillRehearsal.Run(Camera.main);
    }

    private void LateUpdate()
    {
        if (!floorMaterialSynced)
            SyncInnerTerrainMaterialWithFloor();
        SyncSkyDome();
        UpdateDustHaze(Time.deltaTime, false);
        UpdateSoaringBirds(Time.deltaTime);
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
        var safeEnd = safeStart + 310f;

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

        outerTerrainMaterial = CreateAridTerrainMaterial(outerTexture);
        CreateMeshObject("BackdropTerrainOuter", outerMesh, outerTerrainMaterial, false);

        var blendShader = TreadShredShaders.Load(GroundBlendShaderName, GroundBlendShaderResource);
        if (blendShader != null)
        {
            var blendMesh = BuildGroundBlendSkirtMesh();
            createdMeshes.Add(blendMesh);
            blendTerrainMaterial = CreateGroundBlendMaterial(blendShader);
            CreateMeshObject("BackdropTerrainBlend", blendMesh, blendTerrainMaterial, true);
        }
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

    private static string DetailNormalResourceForGround(int ground)
    {
        switch (ground)
        {
            case 1:
            case 2:
            case 6:
                return "Terrain/hill-sandstone-nrm";
            case 3:
            case 5:
                return "Terrain/hill-redrock-nrm";
            default:
                return "Terrain/hill-alpine-nrm";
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
        var floorSizeX = hasFloorBounds ? Mathf.Max(10f, floorBounds.size.x) : innerHalfX * 2f;
        var floorSizeZ = hasFloorBounds ? Mathf.Max(10f, floorBounds.size.z) : innerHalfZ * 2f;
        var floorMinX = hasFloorBounds ? floorBounds.min.x : arenaCenter.x - innerHalfX;
        var floorMinZ = hasFloorBounds ? floorBounds.min.z : arenaCenter.z - innerHalfZ;
        var uvScaleX = GroundRules.TilingX / floorSizeX;
        var uvScaleZ = GroundRules.TilingY / floorSizeZ;
        if (mat.HasProperty(FloorTexId))
        {
            var groundTex = Resources.Load<Texture2D>(GroundRules.ResourcePath(currentGround));
            if (groundTex != null)
                mat.SetTexture(FloorTexId, groundTex);
        }
        if (mat.HasProperty(FloorColorId))
        {
            var floorColor = Color.white;
            if (arenaFloorRenderer != null && arenaFloorRenderer.sharedMaterial != null && arenaFloorRenderer.sharedMaterial.HasProperty(ColorId))
                floorColor = arenaFloorRenderer.sharedMaterial.GetColor(ColorId);
            mat.SetColor(FloorColorId, floorColor);
        }
        if (mat.HasProperty(FloorUVParamsId))
            mat.SetVector(FloorUVParamsId, new Vector4(floorMinX, floorMinZ, uvScaleX, uvScaleZ));
        var floorLightDir = -(Quaternion.Euler(timeOfDay.LightEuler) * Vector3.forward);
        if (mat.HasProperty(FloorSunDirId))
            mat.SetVector(FloorSunDirId, new Vector4(floorLightDir.x, floorLightDir.y, floorLightDir.z, 0f));
        if (mat.HasProperty(FloorSunColorId))
            mat.SetColor(FloorSunColorId, timeOfDay.LightColor * timeOfDay.LightIntensity);
        if (mat.HasProperty(FloorAmbientColorId))
            mat.SetColor(FloorAmbientColorId, timeOfDay.AmbientColor);
        if (mat.HasProperty(DetailNormalId))
        {
            var detailNormal = ResolveTerrainTexture(DetailNormalResourceForGround(currentGround));
            if (detailNormal != null)
                mat.SetTexture(DetailNormalId, detailNormal);
        }
        if (mat.HasProperty(RockTexId))
        {
            var cliffTex = ResolveTerrainTexture("Terrain/hill-cliff");
            if (cliffTex != null)
                mat.SetTexture(RockTexId, cliffTex);
        }
        if (mat.HasProperty(RockNormalId))
        {
            var cliffNormal = ResolveTerrainTexture("Terrain/hill-cliff-nrm");
            if (cliffNormal != null)
                mat.SetTexture(RockNormalId, cliffNormal);
        }
        if (palette.SnowCoverage > 0.001f)
        {
            if (mat.HasProperty(SnowTexId))
            {
                var snowTex = ResolveTerrainTexture("Terrain/hill-snow");
                if (snowTex != null)
                    mat.SetTexture(SnowTexId, snowTex);
            }
            if (mat.HasProperty(SnowNormalId))
            {
                var snowNormal = ResolveTerrainTexture("Terrain/hill-snow-nrm");
                if (snowNormal != null)
                    mat.SetTexture(SnowNormalId, snowNormal);
            }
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
        if (mat.HasProperty(SnowLineHeightId))
            mat.SetFloat(SnowLineHeightId, floorY + palette.SnowLineHeight);
        if (mat.HasProperty(SnowCoverageId))
            mat.SetFloat(SnowCoverageId, palette.SnowCoverage);
        if (mat.HasProperty(SnowColorId))
            mat.SetColor(SnowColorId, timeOfDay.SnowColor);
        if (mat.HasProperty(SnowShadowColorId))
            mat.SetColor(SnowShadowColorId, timeOfDay.SnowShadowColor);
        if (mat.HasProperty(AlpenglowColorId))
            mat.SetColor(AlpenglowColorId, timeOfDay.AlpenglowColor);
        if (mat.HasProperty(AlpenglowStrengthId))
            mat.SetFloat(AlpenglowStrengthId, timeOfDay.AlpenglowStrength);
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

    private Material CreateGroundBlendMaterial(Shader blendShader)
    {
        var mat = new Material(blendShader)
        {
            name = "BackdropGroundBlendMat",
            enableInstancing = true
        };
        var groundTex = Resources.Load<Texture2D>(GroundRules.ResourcePath(currentGround));
        if (groundTex != null)
            mat.mainTexture = groundTex;
        mat.mainTextureScale = Vector2.one;
        mat.mainTextureOffset = Vector2.zero;

        var floorMat = arenaFloorRenderer != null ? arenaFloorRenderer.sharedMaterial : null;
        if (floorMat != null)
        {
            if (floorMat.HasProperty(ColorId) && mat.HasProperty(ColorId))
                mat.SetColor(ColorId, floorMat.GetColor(ColorId));
            if (floorMat.HasProperty(GlossinessId) && mat.HasProperty(GlossinessId))
                mat.SetFloat(GlossinessId, floorMat.GetFloat(GlossinessId));
            if (floorMat.HasProperty(MetallicId) && mat.HasProperty(MetallicId))
                mat.SetFloat(MetallicId, floorMat.GetFloat(MetallicId));
        }

        createdMaterials.Add(mat);
        return mat;
    }

    private Mesh BuildGroundBlendSkirtMesh()
    {
        var ringCount = BlendExtraDistances.Length;
        var cols = TerrainSectors + 1;
        var vertices = new Vector3[ringCount * cols];
        var uvs = new Vector2[ringCount * cols];
        var colors = new Color32[ringCount * cols];
        var triangles = new int[(ringCount - 1) * TerrainSectors * 6];

        var floorSizeX = hasFloorBounds ? Mathf.Max(10f, floorBounds.size.x) : innerHalfX * 2f;
        var floorSizeZ = hasFloorBounds ? Mathf.Max(10f, floorBounds.size.z) : innerHalfZ * 2f;
        var floorMinX = hasFloorBounds ? floorBounds.min.x : arenaCenter.x - innerHalfX;
        var floorMinZ = hasFloorBounds ? floorBounds.min.z : arenaCenter.z - innerHalfZ;
        var uvScaleX = GroundRules.TilingX / floorSizeX;
        var uvScaleZ = GroundRules.TilingY / floorSizeZ;

        var startExtra = BlendExtraDistances[0];
        var spanExtra = BlendExtraDistances[ringCount - 1] - startExtra;

        for (var r = 0; r < ringCount; r++)
        {
            var extra = BlendExtraDistances[r];
            var t = (extra - startExtra) / spanExtra;
            var alpha = 1f - (t * t * (3f - 2f * t));
            var alphaByte = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f);
            var col = new Color32(255, 255, 255, alphaByte);
            var lift = Mathf.Lerp(0.005f, 0.05f, t);

            for (var s = 0; s <= TerrainSectors; s++)
            {
                var angle = (float)s / TerrainSectors * Mathf.PI * 2f;
                var pos = SampleFloorOutwardPoint(angle, extra);
                var y = r == 0
                    ? SampleInnerTerrainHeight(pos.x, pos.z, extra, angle) + lift
                    : SampleOuterRidgeHeight(pos.x, pos.z, extra, angle) + lift;
                var idx = r * cols + s;
                vertices[idx] = new Vector3(pos.x, y, pos.z);
                uvs[idx] = new Vector2((pos.x - floorMinX) * uvScaleX, (pos.z - floorMinZ) * uvScaleZ);
                colors[idx] = col;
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
            name = "BackdropTerrainBlendMesh",
            vertices = vertices,
            uv = uvs,
            colors32 = colors,
            triangles = triangles
        };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.UploadMeshData(true);
        return mesh;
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
            {
                innerTerrainMaterial.mainTexture = floorTex;
                if (blendTerrainMaterial != null)
                    blendTerrainMaterial.mainTexture = floorTex;
                if (outerTerrainMaterial != null && outerTerrainMaterial.HasProperty(FloorTexId))
                    outerTerrainMaterial.SetTexture(FloorTexId, floorTex);
            }
            if (floorMat.HasProperty(ColorId))
            {
                var floorColor = floorMat.GetColor(ColorId);
                if (innerTerrainMaterial.HasProperty(ColorId))
                    innerTerrainMaterial.SetColor(ColorId, floorColor);
                if (blendTerrainMaterial != null && blendTerrainMaterial.HasProperty(ColorId))
                    blendTerrainMaterial.SetColor(ColorId, floorColor);
                if (outerTerrainMaterial != null && outerTerrainMaterial.HasProperty(FloorColorId))
                    outerTerrainMaterial.SetColor(FloorColorId, floorColor);
            }
            if (floorMat.HasProperty(GlossinessId))
            {
                var gloss = floorMat.GetFloat(GlossinessId);
                if (innerTerrainMaterial.HasProperty(GlossinessId))
                    innerTerrainMaterial.SetFloat(GlossinessId, gloss);
                if (blendTerrainMaterial != null && blendTerrainMaterial.HasProperty(GlossinessId))
                    blendTerrainMaterial.SetFloat(GlossinessId, gloss);
            }
            if (floorMat.HasProperty(MetallicId))
            {
                var metallic = floorMat.GetFloat(MetallicId);
                if (innerTerrainMaterial.HasProperty(MetallicId))
                    innerTerrainMaterial.SetFloat(MetallicId, metallic);
                if (blendTerrainMaterial != null && blendTerrainMaterial.HasProperty(MetallicId))
                    blendTerrainMaterial.SetFloat(MetallicId, metallic);
            }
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
                    worldY = floorY - 0.08f;
                }
                else if (r == 1)
                {
                    radial = floorDist + 0.1f;
                    worldY = floorY - 0.004f;
                }
                else if (r == 2)
                {
                    radial = floorDist + 3.2f;
                    var wx = arenaCenter.x + dirX * radial;
                    var wz = arenaCenter.z + dirZ * radial;
                    var swell = ValueNoise(wx * 0.08f + terrainPhaseA, wz * 0.08f + terrainPhaseB);
                    worldY = floorY + (swell * 0.24f - 0.03f) * southMask;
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
            var v = Mathf.Clamp01((extra - 42f) / Mathf.Max(1f, OuterExtraDistances[ringCount - 1] - 42f));
            for (var s = 0; s <= OuterTerrainSectors; s++)
            {
                var u = (float)s / OuterTerrainSectors;
                var angle = u * Mathf.PI * 2f;
                var pos = SampleFloorOutwardPoint(angle, extra);
                float y;
                if (r == 0)
                    y = SampleInnerTerrainHeight(pos.x, pos.z, extra, angle) - 0.02f;
                else if (r == 1)
                    y = SampleInnerTerrainHeight(pos.x, pos.z, extra, angle);
                else
                    y = SampleOuterRidgeHeight(pos.x, pos.z, extra, angle);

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

        if (palette.SnowCoverage > 0.01f)
            return SampleAlpineCordilleraHeight(worldX, worldZ, extraDist, angle, dirX, dirZ, southMask, baseInner);

        var ridgeMacro = RidgedMultifractal(worldX * 0.0108f, worldZ * 0.0108f, terrainPhaseA, terrainPhaseB);
        var ridgeCrag = RidgedMultifractal(worldX * 0.0245f + 6.4f, worldZ * 0.0245f - 4.1f, terrainPhaseB, terrainPhaseA);
        var backRidge = RidgedMultifractal(worldX * 0.0086f - 5.2f, worldZ * 0.0086f + 7.8f, terrainPhaseB + 1.9f, terrainPhaseA - 1.3f);
        var ridgeSerration = RidgedMultifractal(worldX * 0.046f + 2.8f, worldZ * 0.046f - 3.7f, terrainPhaseA - 2.1f, terrainPhaseB + 3.4f);

        var spurA = RidgedOctave(dirX * 5.2f + terrainPhaseA * 0.7f, dirZ * 5.2f + terrainPhaseB * 0.7f);
        var spurB = RidgedOctave(dirX * 11.4f - terrainPhaseB * 0.9f + 2.3f, dirZ * 11.4f + terrainPhaseA * 0.9f - 1.7f);
        var spurC = RidgedOctave(dirX * 21.5f + terrainPhaseA * 1.3f - 1.4f, dirZ * 21.5f - terrainPhaseB * 1.1f + 4.2f);
        var radialSpurs = spurA * 0.50f + spurB * 0.32f + spurC * 0.18f;

        var shoulderField = RidgedMultifractal(worldX * 0.0155f - terrainPhaseB * 0.8f + 3.1f, worldZ * 0.0155f + terrainPhaseA * 0.8f - 2.6f, terrainPhaseA * 0.6f, terrainPhaseB * 0.6f);
        var alpineArete = Mathf.Clamp01(shoulderField * 0.74f + ridgeSerration * 0.26f);

        var canyonNoise = ValueNoise(dirX * 6.4f + worldX * 0.0065f + 5.1f, dirZ * 6.4f + worldZ * 0.0065f - 3.8f);
        var couloirChute = RidgedOctave(worldX * 0.034f + worldZ * 0.023f + terrainPhaseA, worldZ * 0.034f - worldX * 0.019f - terrainPhaseB);
        var canyonCarve = (1f - SmoothRange(0.56f, 0.94f, canyonNoise) * 0.42f)
            * (1f - SmoothRange(0.50f, 0.95f, couloirChute) * Mathf.Lerp(0.18f, 0.34f, palette.PeakSharpness));

        var midHillRamp = SmoothRange(48f, 114f, extraDist) * (1f - SmoothRange(150f, 232f, extraDist));
        var rawMid = Mathf.Clamp01(ridgeMacro * 0.46f + radialSpurs * 0.26f + ridgeCrag * 0.20f + ridgeSerration * 0.08f) * canyonCarve;
        var terracedMid = ApplyMesaStep(rawMid, palette.MesaFlatness);
        var midHills = terracedMid * palette.HillHeight * 0.34f * midHillRamp;

        var mainRangeRamp = SmoothRange(96f, 184f, extraDist) * (1f - SmoothRange(212f, 294f, extraDist) * 0.30f);
        var backRangeRamp = SmoothRange(156f, 254f, extraDist);

        var massifA = ValueNoise(dirX * 2.15f + terrainPhaseA * 0.5f, dirZ * 2.15f - terrainPhaseB * 0.5f);
        var massifB = ValueNoise(dirX * 4.35f - terrainPhaseB * 0.6f + 4.9f, dirZ * 4.35f + terrainPhaseA * 0.6f - 2.4f);
        var asymEnvelope = Mathf.Lerp(0.52f, 1.24f, Mathf.Clamp01(massifA * 0.58f + massifB * 0.42f));

        var backMassif = ValueNoise(dirX * 2.75f - terrainPhaseA * 0.7f + 8.3f, dirZ * 2.75f + terrainPhaseB * 0.7f - 5.1f);
        var backSub = ValueNoise(dirX * 6.4f + terrainPhaseB * 0.8f - 3.2f, dirZ * 6.4f - terrainPhaseA * 0.8f + 5.6f);
        var backEnvelope = Mathf.Lerp(0.66f, 1.34f, Mathf.Clamp01(backMassif * 0.65f + backSub * 0.35f));

        var sharpCrest = Mathf.Clamp01(ridgeMacro * 0.38f + ridgeCrag * 0.26f + radialSpurs * 0.16f + alpineArete * 0.20f);
        var peakExponent = Mathf.Lerp(0.88f, 1.04f, palette.PeakSharpness);
        var cordilleraLift = Mathf.Lerp(1.02f, 1.16f, palette.PeakSharpness);
        var sharpened = Mathf.Clamp01(Mathf.Pow(sharpCrest, peakExponent) * cordilleraLift * canyonCarve);
        var profiledMain = ApplyMesaStep(sharpened, palette.MesaFlatness * 0.68f);

        var backCrestRaw = Mathf.Clamp01(backRidge * 0.42f + alpineArete * 0.28f + ridgeCrag * 0.18f + ridgeSerration * 0.12f);
        var backProfiled = ApplyMesaStep(Mathf.Clamp01(Mathf.Pow(backCrestRaw, peakExponent) * cordilleraLift * canyonCarve), palette.MesaFlatness * 0.55f);

        var passDelta = Mathf.Abs(Mathf.DeltaAngle(angle * Mathf.Rad2Deg, passAngle * Mathf.Rad2Deg));
        var sunPassDip = Mathf.Lerp(0.28f, 1f, SmoothRange(10f, 34f, passDelta));

        var mainMountains = profiledMain * asymEnvelope * palette.HillHeight * 0.76f * mainRangeRamp * sunPassDip;
        var backMountains = backProfiled * backEnvelope * palette.HillHeight * 0.96f * backRangeRamp * sunPassDip;
        var combinedMountains = Mathf.Max(mainMountains, backMountains) + Mathf.Min(mainMountains, backMountains) * 0.14f;

        return floorY + baseInner + (midHills + combinedMountains) * southMask;
    }

    private float SampleAlpineCordilleraHeight(
        float worldX,
        float worldZ,
        float extraDist,
        float angle,
        float dirX,
        float dirZ,
        float southMask,
        float baseInner)
    {
        var midHillRamp = SmoothRange(48f, 108f, extraDist) * (1f - SmoothRange(136f, 196f, extraDist));
        var foothillMacro = AlpineMassifFractal(worldX * 0.011f, worldZ * 0.011f, terrainPhaseA, terrainPhaseB);
        var foothillCrag = AlpineRidge(worldX * 0.026f + terrainPhaseA, worldZ * 0.026f - terrainPhaseB);
        var rawMid = Mathf.Clamp01(foothillMacro * 0.72f + foothillCrag * 0.28f);
        var terracedMid = ApplyMesaStep(rawMid, palette.MesaFlatness);
        var midScale = palette.SnowLineHeight > 18f ? 0.23f : 0.27f;
        var midHills = terracedMid * palette.HillHeight * midScale * midHillRamp;

        var radialDrift = (extraDist - 210f) * 0.0020f;
        var cosDrift = Mathf.Cos(radialDrift);
        var sinDrift = Mathf.Sin(radialDrift);
        var fluteDirX = dirX * cosDrift - dirZ * sinDrift;
        var fluteDirZ = dirX * sinDrift + dirZ * cosDrift;

        var hornA = AlpineRidge(fluteDirX * 3.1f + terrainPhaseA * 0.7f, fluteDirZ * 3.1f + terrainPhaseB * 0.7f);
        var hornB = AlpineRidge(fluteDirX * 5.6f - terrainPhaseB * 0.8f + 4.1f, fluteDirZ * 5.6f + terrainPhaseA * 0.8f - 2.9f);

        var cirqueBowl = (1f - SmoothRange(0.18f, 0.76f, hornA)) * (1f - SmoothRange(0.22f, 0.84f, hornB));
        var cirqueDepth = Mathf.Lerp(0.22f, 0.30f, palette.PeakSharpness);
        var cirqueCarve = 1f - cirqueBowl * cirqueDepth;

        var frontRangeRamp = SmoothRange(114f, 180f, extraDist) * (1f - SmoothRange(206f, 278f, extraDist) * 0.44f);
        var backRangeRamp = SmoothRange(150f, 234f, extraDist) * (1f - SmoothRange(280f, 300f, extraDist) * 0.10f);

        var frontEnvelope = Mathf.Lerp(0.74f, 1.12f, ValueNoise(dirX * 1.9f + terrainPhaseA * 0.55f, dirZ * 1.9f - terrainPhaseB * 0.55f));
        var backEnvelope = Mathf.Lerp(0.84f, 1.18f, ValueNoise(dirX * 2.3f - terrainPhaseA * 0.65f + 8.3f, dirZ * 2.3f + terrainPhaseB * 0.65f - 5.1f));

        var frontArete = AlpineMassifFractal(worldX * 0.0086f, worldZ * 0.0086f, terrainPhaseA, terrainPhaseB);
        var backArete = AlpineMassifFractal(worldX * 0.0074f - 4.8f, worldZ * 0.0074f + 6.2f, terrainPhaseB + 1.9f, terrainPhaseA - 1.3f);
        var ridgeMacro = RidgedMultifractal(worldX * 0.0092f + 2.4f, worldZ * 0.0092f - 3.1f, terrainPhaseA, terrainPhaseB);

        var frontFacet = Mathf.Clamp01(frontArete * 0.52f + ridgeMacro * 0.22f + hornA * 0.26f);
        var backFacet = Mathf.Clamp01(backArete * 0.48f + ridgeMacro * 0.22f + Mathf.Max(hornA, hornB * 0.86f) * 0.30f);

        var frontExponent = Mathf.Lerp(0.96f, 1.08f, palette.PeakSharpness);
        var backExponent = Mathf.Lerp(0.98f, 1.10f, palette.PeakSharpness);
        var frontProfile = Mathf.Lerp(0.22f, 1.02f, Mathf.Pow(frontFacet, frontExponent)) * cirqueCarve;
        var backProfile = Mathf.Lerp(0.30f, 1.08f, Mathf.Pow(backFacet, backExponent)) * cirqueCarve;

        var passDelta = Mathf.Abs(Mathf.DeltaAngle(angle * Mathf.Rad2Deg, passAngle * Mathf.Rad2Deg));
        var sunPassDip = Mathf.Lerp(0.32f, 1f, SmoothRange(8f, 26f, passDelta));

        var frontMountains = frontProfile * frontEnvelope * palette.HillHeight * 0.72f * frontRangeRamp * sunPassDip;
        var backMountains = backProfile * backEnvelope * palette.HillHeight * 0.88f * backRangeRamp * sunPassDip;
        var combinedMountains = Mathf.Max(frontMountains, backMountains) + Mathf.Min(frontMountains, backMountains) * 0.08f;

        return floorY + baseInner + (midHills + combinedMountains) * southMask;
    }

    private static float AlpineRidge(float x, float y)
    {
        var n = ValueNoise(x, y);
        var tent = 1f - Mathf.Abs(2f * n - 1f);
        return tent * (0.26f + 0.74f * tent);
    }

    private static float AlpineMassifFractal(float x, float y, float phaseA, float phaseB)
    {
        var u1 = x * 0.848f - y * 0.530f;
        var v1 = x * 0.530f + y * 0.848f;
        var u2 = x * 0.848f + y * 0.530f;
        var v2 = -x * 0.530f + y * 0.848f;

        var a1 = AlpineRidge(u1 * 1.55f + phaseA, v1 * 0.72f - phaseB);
        var a2 = AlpineRidge(u2 * 1.55f - phaseB + 4.3f, v2 * 0.72f + phaseA - 2.7f);
        var primaryArete = Mathf.Max(a1, a2);

        var b1 = AlpineRidge(u1 * 3.15f - phaseB + 6.1f, v1 * 1.58f + phaseA - 3.4f);
        var b2 = AlpineRidge(u2 * 3.15f + phaseA - 5.2f, v2 * 1.58f - phaseB + 7.8f);
        var secondaryArete = Mathf.Max(b1, b2) * (0.28f + 0.72f * primaryArete);

        return Mathf.Clamp01(primaryArete * 0.65f + secondaryArete * 0.35f);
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
        var stepped = value;
        if (stepped > 0.34f && stepped < 0.52f)
            stepped = Mathf.Lerp(stepped, 0.34f + (stepped - 0.34f) * 0.55f, flatness * 0.65f);
        if (stepped >= 0.56f)
            stepped = Mathf.Lerp(stepped, 0.56f + (stepped - 0.56f) * 0.24f, flatness);
        return stepped;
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

    private static Texture2D ResolveFloraTexture(string resourcePath)
    {
        if (string.IsNullOrEmpty(resourcePath))
            return null;
        if (cachedFloraResources.TryGetValue(resourcePath, out var cached) && cached != null)
            return cached;
        var loaded = Resources.Load<Texture2D>(resourcePath);
        if (loaded != null)
            cachedFloraResources[resourcePath] = loaded;
        return loaded;
    }

    private void BuildDesertFlora()
    {
        EnsureSharedUtilityAssets();
        var foliageShader = TreadShredShaders.Load(FoliageShaderName, FoliageShaderResource, DecalShaderName);
        if (foliageShader == null)
            return;

        var profile = FloraProfileForGround(currentGround);
        var shrubTex = ResolveFloraTexture(profile.ShrubResource);
        var secondaryShrubTex = ResolveFloraTexture(TreadShredFloraBuilder.SecondaryShrubResourceForGround(currentGround));
        var secondaryShrubHeightRatio = TreadShredFloraBuilder.SecondaryShrubHeightRatioForGround(currentGround);
        var accentTex = string.IsNullOrEmpty(profile.AccentResource) ? null : ResolveFloraTexture(profile.AccentResource);
        var grassTex = ResolveFloraTexture(profile.GrassResource);
        if (shrubTex == null || grassTex == null)
            return;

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
            new Color(1.02f, 1.02f, 1.02f, 1f),
            0.40f, timeOfDay.FloraTranslucency, shrubWind);
        var secondaryShrubMat = secondaryShrubTex != null
            ? CreateFoliageMaterial(
                foliageShader, "BackdropDesertShrubSecondaryMat", secondaryShrubTex,
                new Color(1.02f, 1.02f, 1.02f, 1f),
                0.40f, timeOfDay.FloraTranslucency, shrubWind)
            : null;
        var accentMat = accentTex != null
            ? CreateFoliageMaterial(
                foliageShader, "BackdropDesertAgaveMat", accentTex,
                new Color(1.02f, 1.02f, 1.02f, 1f),
                0.40f, timeOfDay.FloraTranslucency * (profile.AccentWindScale > 0.7f ? 1.08f : 0.78f), accentWind)
            : null;
        var grassMat = CreateFoliageMaterial(
            foliageShader, "BackdropDesertGrassMat", grassTex,
            new Color(1.06f, 1.06f, 1.04f, 1f),
            0.36f, timeOfDay.FloraTranslucency * 1.28f, grassWind);

        var colonyCenters = new List<Vector2>(160);
        var grassPatchCenters = new List<Vector2>(48);

        var shrubVerts = new List<Vector3>(4800);
        var shrubNormals = new List<Vector3>(4800);
        var shrubUvs = new List<Vector2>(4800);
        var shrubCols = new List<Color32>(4800);
        var shrubTris = new List<int>(7200);

        var secondaryShrubVerts = new List<Vector3>(2600);
        var secondaryShrubNormals = new List<Vector3>(2600);
        var secondaryShrubUvs = new List<Vector2>(2600);
        var secondaryShrubCols = new List<Color32>(2600);
        var secondaryShrubTris = new List<int>(3900);

        var accentVerts = new List<Vector3>(1600);
        var accentNormals = new List<Vector3>(1600);
        var accentUvs = new List<Vector2>(1600);
        var accentCols = new List<Color32>(1600);
        var accentTris = new List<int>(2400);

        var grassVerts = new List<Vector3>(15000);
        var grassNormals = new List<Vector3>(15000);
        var grassUvs = new List<Vector2>(15000);
        var grassCols = new List<Color32>(15000);
        var grassTris = new List<int>(30000);

        var shadowVerts = new List<Vector3>(1800);
        var shadowUvs = new List<Vector2>(1800);
        var shadowTris = new List<int>(2700);

        PopulateShrubColonies(
            profile,
            secondaryShrubTex != null,
            accentTex != null,
            secondaryShrubHeightRatio,
            shrubVerts, shrubNormals, shrubUvs, shrubCols, shrubTris,
            secondaryShrubVerts, secondaryShrubNormals, secondaryShrubUvs, secondaryShrubCols, secondaryShrubTris,
            accentVerts, accentNormals, accentUvs, accentCols, accentTris,
            grassVerts, grassNormals, grassUvs, grassCols, grassTris,
            shadowVerts, shadowUvs, shadowTris,
            colonyCenters);

        if (accentTex != null)
        {
            PopulateOutcropAccents(
                profile,
                accentVerts, accentNormals, accentUvs, accentCols, accentTris,
                grassVerts, grassNormals, grassUvs, grassCols, grassTris,
                shadowVerts, shadowUvs, shadowTris,
                colonyCenters);
        }

        PopulateLivingGrassPatches(
            profile,
            grassVerts, grassNormals, grassUvs, grassCols, grassTris,
            shadowVerts, shadowUvs, shadowTris,
            colonyCenters,
            grassPatchCenters);

        PopulateHillsideFoliage(
            profile,
            secondaryShrubTex != null,
            accentTex != null,
            secondaryShrubHeightRatio,
            shrubVerts, shrubNormals, shrubUvs, shrubCols, shrubTris,
            secondaryShrubVerts, secondaryShrubNormals, secondaryShrubUvs, secondaryShrubCols, secondaryShrubTris,
            accentVerts, accentNormals, accentUvs, accentCols, accentTris,
            grassVerts, grassNormals, grassUvs, grassCols, grassTris,
            shadowVerts, shadowUvs, shadowTris,
            colonyCenters);

        BuildFloraShadowsObject(shadowVerts, shadowUvs, shadowTris);
        CreateCombinedFoliageObject("BackdropDesertShrubs", "BackdropDesertShrubsMesh", shrubVerts, shrubNormals, shrubUvs, shrubCols, shrubTris, shrubMat);
        if (secondaryShrubMat != null)
            CreateCombinedFoliageObject("BackdropDesertShrubsSecondary", "BackdropDesertShrubsSecondaryMesh", secondaryShrubVerts, secondaryShrubNormals, secondaryShrubUvs, secondaryShrubCols, secondaryShrubTris, secondaryShrubMat);
        if (accentMat != null)
            CreateCombinedFoliageObject("BackdropDesertAgave", "BackdropDesertAgaveMesh", accentVerts, accentNormals, accentUvs, accentCols, accentTris, accentMat);
        CreateCombinedFoliageObject("BackdropDesertGrass", "BackdropDesertGrassMesh", grassVerts, grassNormals, grassUvs, grassCols, grassTris, grassMat);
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
        if (mat.HasProperty(AerialColorId))
            mat.SetColor(AerialColorId, timeOfDay.AerialColor);
        if (mat.HasProperty(AerialStrengthId))
            mat.SetFloat(AerialStrengthId, timeOfDay.AerialStrength);
        createdMaterials.Add(mat);
        return mat;
    }

    private void PopulateShrubColonies(
        ClimateFloraProfile profile,
        bool hasSecondaryShrub,
        bool hasAccent,
        float secondaryShrubHeightRatio,
        List<Vector3> shrubVerts, List<Vector3> shrubNormals, List<Vector2> shrubUvs, List<Color32> shrubCols, List<int> shrubTris,
        List<Vector3> secondaryShrubVerts, List<Vector3> secondaryShrubNormals, List<Vector2> secondaryShrubUvs, List<Color32> secondaryShrubCols, List<int> secondaryShrubTris,
        List<Vector3> accentVerts, List<Vector3> accentNormals, List<Vector2> accentUvs, List<Color32> accentCols, List<int> accentTris,
        List<Vector3> grassVerts, List<Vector3> grassNormals, List<Vector2> grassUvs, List<Color32> grassCols, List<int> grassTris,
        List<Vector3> shadowVerts, List<Vector2> shadowUvs, List<int> shadowTris,
        List<Vector2> colonyCenters)
    {
        var targetColonies = Mathf.RoundToInt(33f * profile.FloraDensity);
        if (targetColonies <= 0)
            return;
        const float minColonySpacingSq = 10.8f * 10.8f;
        var sparseBarren = profile.FloraDensity < 0.20f;
        var placedCount = 0;
        var attempts = Mathf.Max(40, targetColonies * 24);

        for (var a = 0; a < attempts && placedCount < targetColonies; a++)
        {
            var angle = SampleVistaAngle();
            var outward = Mathf.Lerp(4.8f, 54f, Mathf.Pow(NextFloat(), 1.22f));
            var basePos = SampleFloorOutwardPoint(angle, outward);

            var suitability = SampleEcologicalSuitability(basePos.x, basePos.z, outward);
            if (NextFloat() > 0.24f + suitability * 0.76f)
                continue;

            var distScale = Mathf.Lerp(0.95f, 1.38f, Mathf.Clamp01((outward - 14f) / 74f));
            var barrenSize = sparseBarren ? 0.62f : 1.0f;
            var heroWidth = NextRange(3.9f, 6.4f) * distScale * barrenSize;
            if (!IsValidFloraPosition(basePos.x, basePos.z, heroWidth * 0.52f))
                continue;

            var flat = new Vector2(basePos.x, basePos.z);
            if (!HasClearance(flat, minColonySpacingSq, colonyCenters))
                continue;

            var heroY = SampleTerrainY(basePos.x, basePos.z);
            var heroPos = new Vector3(basePos.x, heroY, basePos.z);
            var heroUsesSecondary = hasSecondaryShrub && NextFloat() < 0.42f;
            var heroHeight = heroWidth * (heroUsesSecondary ? secondaryShrubHeightRatio : profile.ShrubHeightRatio) * NextRange(0.82f, 1.24f);
            var heroTint = VaryFoliageColor(profile.ShrubTint);

            if (heroUsesSecondary)
                TreadShredFloraBuilder.AppendVolumetricShrub(secondaryShrubVerts, secondaryShrubNormals, secondaryShrubUvs, secondaryShrubCols, secondaryShrubTris, heroPos, heroWidth, heroHeight, heroTint, ref rngState, 4, 2);
            else
                TreadShredFloraBuilder.AppendVolumetricShrub(shrubVerts, shrubNormals, shrubUvs, shrubCols, shrubTris, heroPos, heroWidth, heroHeight, heroTint, ref rngState, 4, 2);
            AppendContactShadow(shadowVerts, shadowUvs, shadowTris, heroPos.x, heroPos.z, heroWidth * 0.60f, heroWidth * 0.60f, 0f, false, heroHeight);

            var companionCount = sparseBarren ? 0 : (NextFloat() < 0.24f ? 3 : (NextFloat() < 0.56f ? 2 : 1));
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
                var cUsesSecondary = hasSecondaryShrub && NextFloat() < 0.42f;
                var cHeight = cWidth * (cUsesSecondary ? secondaryShrubHeightRatio : profile.ShrubHeightRatio) * NextRange(0.80f, 1.22f);
                if (cUsesSecondary)
                    TreadShredFloraBuilder.AppendVolumetricShrub(secondaryShrubVerts, secondaryShrubNormals, secondaryShrubUvs, secondaryShrubCols, secondaryShrubTris, new Vector3(cx, cy, cz), cWidth, cHeight, VaryFoliageColor(profile.ShrubTint), ref rngState, 4, 1);
                else
                    TreadShredFloraBuilder.AppendVolumetricShrub(shrubVerts, shrubNormals, shrubUvs, shrubCols, shrubTris, new Vector3(cx, cy, cz), cWidth, cHeight, VaryFoliageColor(profile.ShrubTint), ref rngState, 4, 1);
                AppendContactShadow(shadowVerts, shadowUvs, shadowTris, cx, cz, cWidth * 0.58f, cWidth * 0.58f, 0f, false, cHeight);
            }

            if (hasAccent && !sparseBarren && NextFloat() < 0.58f)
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
                    TreadShredFloraBuilder.AppendVolumetricShrub(
                        accentVerts, accentNormals, accentUvs, accentCols, accentTris,
                        new Vector3(ax, ay, az), aWidth, aHeight, VaryFoliageColor(profile.AccentTint), ref rngState,
                        profile.AccentPlanes, profile.AccentHasCrown ? 1 : 0);
                    AppendContactShadow(shadowVerts, shadowUvs, shadowTris, ax, az, aWidth * 0.52f, aWidth * 0.52f, 0f, false, aHeight);
                }
            }

            var tuftCount = Mathf.RoundToInt((3 + Mathf.FloorToInt(NextFloat() * 3f)) * profile.GrassDensity);
            var tuftStartAngle = NextRange(0f, Mathf.PI * 2f);
            for (var g = 0; g < tuftCount; g++)
            {
                var gAngle = tuftStartAngle + (g / (float)Mathf.Max(1, tuftCount)) * Mathf.PI * 2f + NextRange(-0.36f, 0.36f);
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
                TreadShredFloraBuilder.AppendMultiBladeGrassTuft(
                    grassVerts, grassNormals, grassUvs, grassCols, grassTris,
                    new Vector3(gx, gy, gz), gWidth, gHeight, leanX, leanZ, VaryFoliageColor(profile.GrassTint), ref rngState);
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
        var targetOutcrops = Mathf.RoundToInt(14f * profile.FloraDensity);
        if (targetOutcrops <= 0)
            return;
        const float minSpacingSq = 9.0f * 9.0f;
        var placedCount = 0;
        var attempts = Mathf.Max(32, targetOutcrops * 22);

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
            TreadShredFloraBuilder.AppendVolumetricShrub(
                accentVerts, accentNormals, accentUvs, accentCols, accentTris,
                worldPos, width, height, VaryFoliageColor(profile.AccentTint), ref rngState,
                profile.AccentPlanes, profile.AccentHasCrown ? 1 : 0);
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
                    TreadShredFloraBuilder.AppendVolumetricShrub(
                        accentVerts, accentNormals, accentUvs, accentCols, accentTris,
                        new Vector3(px, pY, pz), pWidth, pHeight, VaryFoliageColor(profile.AccentTint), ref rngState,
                        profile.AccentPlanes, profile.AccentHasCrown ? 1 : 0);
                    AppendContactShadow(shadowVerts, shadowUvs, shadowTris, px, pz, pWidth * 0.50f, pWidth * 0.50f, 0f, false, pHeight);
                }
            }

            var baseTufts = Mathf.RoundToInt((2 + Mathf.FloorToInt(NextFloat() * 3f)) * profile.GrassDensity);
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
                TreadShredFloraBuilder.AppendMultiBladeGrassTuft(
                    grassVerts, grassNormals, grassUvs, grassCols, grassTris,
                    new Vector3(gx, gy, gz), gWidth, gHeight, Mathf.Cos(gAngle) * 0.14f, Mathf.Sin(gAngle) * 0.14f,
                    VaryFoliageColor(profile.GrassTint), ref rngState);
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
        var targetPatches = Mathf.RoundToInt(19f * profile.GrassDensity);
        if (targetPatches <= 0)
            return;
        const float minPatchSpacingSq = 10.4f * 10.4f;
        const float minColonyGapSq = 6.8f * 6.8f;
        var placedCount = 0;
        var attempts = Mathf.Max(40, targetPatches * 26);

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

                TreadShredFloraBuilder.AppendMultiBladeGrassTuft(
                    grassVerts, grassNormals, grassUvs, grassCols, grassTris,
                    new Vector3(tx, ty, tz), tuftWidth, tuftHeight, tuftLeanX, tuftLeanZ,
                    VaryFoliageColor(profile.GrassTint), ref rngState);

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

    private void PopulateHillsideFoliage(
        ClimateFloraProfile profile,
        bool hasSecondaryShrub,
        bool hasAccent,
        float secondaryShrubHeightRatio,
        List<Vector3> shrubVerts, List<Vector3> shrubNormals, List<Vector2> shrubUvs, List<Color32> shrubCols, List<int> shrubTris,
        List<Vector3> secondaryShrubVerts, List<Vector3> secondaryShrubNormals, List<Vector2> secondaryShrubUvs, List<Color32> secondaryShrubCols, List<int> secondaryShrubTris,
        List<Vector3> accentVerts, List<Vector3> accentNormals, List<Vector2> accentUvs, List<Color32> accentCols, List<int> accentTris,
        List<Vector3> grassVerts, List<Vector3> grassNormals, List<Vector2> grassUvs, List<Color32> grassCols, List<int> grassTris,
        List<Vector3> shadowVerts, List<Vector2> shadowUvs, List<int> shadowTris,
        List<Vector2> occupiedCenters)
    {
        var targetHillClusters = Mathf.RoundToInt(38f * profile.HillClimbDensity);
        if (targetHillClusters <= 0)
            return;

        var hasSnowLine = palette.SnowCoverage > 0.01f;
        var maxPlantY = hasSnowLine
            ? floorY + Mathf.Max(5.5f, palette.SnowLineHeight - 4.2f)
            : floorY + palette.HillHeight * 0.44f;
        var sparseBarren = profile.FloraDensity < 0.20f;
        var minHillSpacingSq = 10.6f * 10.6f;
        var placed = 0;
        var attempts = Mathf.Max(80, targetHillClusters * 26);

        for (var a = 0; a < attempts && placed < targetHillClusters; a++)
        {
            var angle = SampleHillsideVistaAngle();
            var hillU = Mathf.Pow(NextFloat(), 1.48f);
            var outward = Mathf.Lerp(50f, 114f, hillU);
            var basePos = SampleFloorOutwardPoint(angle, outward);
            var y = SampleTerrainY(basePos.x, basePos.z);
            if (y > maxPlantY)
                continue;

            var slope = SampleTerrainSlope(basePos.x, basePos.z);
            if (slope > 0.42f)
                continue;

            var gullySuitability = SampleEcologicalSuitability(basePos.x, basePos.z, outward);
            var altFraction = Mathf.Clamp01((y - floorY) / Mathf.Max(6f, maxPlantY - floorY));
            var climbChance = Mathf.Lerp(0.92f, 0.26f, altFraction) * Mathf.Lerp(0.35f, 1.0f, gullySuitability) * Mathf.Lerp(1.0f, 0.42f, slope / 0.42f);
            if (NextFloat() > climbChance)
                continue;

            var flat = new Vector2(basePos.x, basePos.z);
            if (!HasClearance(flat, minHillSpacingSq, occupiedCenters))
                continue;

            var naturalScale = Mathf.Lerp(1.04f, 0.68f, altFraction) * Mathf.Lerp(1.05f, 0.88f, hillU);
            var barrenScale = sparseBarren ? 0.62f : 1.0f;
            var width = NextRange(3.6f, 5.6f) * naturalScale * barrenScale;
            var useSecondary = hasSecondaryShrub && NextFloat() < Mathf.Lerp(0.40f, 0.62f, altFraction);
            var height = width * (useSecondary ? secondaryShrubHeightRatio : profile.ShrubHeightRatio) * NextRange(0.84f, 1.18f);
            var embedPos = new Vector3(basePos.x, y - width * 0.19f, basePos.z);
            var tint = VaryFoliageColor(profile.ShrubTint);

            if (useSecondary)
                TreadShredFloraBuilder.AppendVolumetricShrub(secondaryShrubVerts, secondaryShrubNormals, secondaryShrubUvs, secondaryShrubCols, secondaryShrubTris, embedPos, width, height, tint, ref rngState, 4, 2);
            else
                TreadShredFloraBuilder.AppendVolumetricShrub(shrubVerts, shrubNormals, shrubUvs, shrubCols, shrubTris, embedPos, width, height, tint, ref rngState, 4, 2);
            AppendContactShadow(shadowVerts, shadowUvs, shadowTris, basePos.x, basePos.z, width * 0.60f, width * 0.60f, 0f, false, height);

            var companions = sparseBarren ? 0 : (NextFloat() < 0.52f ? 2 : 1);
            for (var c = 0; c < companions; c++)
            {
                var cAngle = NextRange(0f, Mathf.PI * 2f);
                var cStep = NextRange(width * 0.62f, width * 1.28f);
                var cx = basePos.x + Mathf.Cos(cAngle) * cStep;
                var cz = basePos.z + Mathf.Sin(cAngle) * cStep;
                var cy = SampleTerrainY(cx, cz);
                if (cy > maxPlantY || SampleTerrainSlope(cx, cz) > 0.44f)
                    continue;
                var cWidth = width * NextRange(0.48f, 0.78f);
                var cSec = hasSecondaryShrub && NextFloat() < 0.48f;
                var cHeight = cWidth * (cSec ? secondaryShrubHeightRatio : profile.ShrubHeightRatio) * NextRange(0.80f, 1.16f);
                var cPos = new Vector3(cx, cy - cWidth * 0.19f, cz);
                if (cSec)
                    TreadShredFloraBuilder.AppendVolumetricShrub(secondaryShrubVerts, secondaryShrubNormals, secondaryShrubUvs, secondaryShrubCols, secondaryShrubTris, cPos, cWidth, cHeight, VaryFoliageColor(profile.ShrubTint), ref rngState, 4, 1);
                else
                    TreadShredFloraBuilder.AppendVolumetricShrub(shrubVerts, shrubNormals, shrubUvs, shrubCols, shrubTris, cPos, cWidth, cHeight, VaryFoliageColor(profile.ShrubTint), ref rngState, 4, 1);
                AppendContactShadow(shadowVerts, shadowUvs, shadowTris, cx, cz, cWidth * 0.56f, cWidth * 0.56f, 0f, false, cHeight);
            }

            if (hasAccent && !sparseBarren && outward < 88f && NextFloat() < 0.34f)
            {
                var aAngle = NextRange(0f, Mathf.PI * 2f);
                var aStep = NextRange(width * 0.70f, width * 1.22f);
                var ax = basePos.x + Mathf.Cos(aAngle) * aStep;
                var az = basePos.z + Mathf.Sin(aAngle) * aStep;
                var ay = SampleTerrainY(ax, az);
                if (ay <= maxPlantY && SampleTerrainSlope(ax, az) <= 0.38f)
                {
                    var aWidth = NextRange(2.5f, 3.8f) * naturalScale;
                    var aHeight = aWidth * profile.AccentHeightRatio * NextRange(0.88f, 1.14f);
                    TreadShredFloraBuilder.AppendVolumetricShrub(
                        accentVerts, accentNormals, accentUvs, accentCols, accentTris,
                        new Vector3(ax, ay - aWidth * 0.16f, az), aWidth, aHeight, VaryFoliageColor(profile.AccentTint), ref rngState,
                        profile.AccentPlanes, profile.AccentHasCrown ? 1 : 0);
                    AppendContactShadow(shadowVerts, shadowUvs, shadowTris, ax, az, aWidth * 0.50f, aWidth * 0.50f, 0f, false, aHeight);
                }
            }

            if (outward < 88f && profile.GrassDensity > 0.25f)
            {
                var hillTufts = NextFloat() < 0.60f ? 2 : 1;
                for (var g = 0; g < hillTufts; g++)
                {
                    var gAngle = NextRange(0f, Mathf.PI * 2f);
                    var gStep = NextRange(width * 0.42f, width * 1.05f);
                    var gx = basePos.x + Mathf.Cos(gAngle) * gStep;
                    var gz = basePos.z + Mathf.Sin(gAngle) * gStep;
                    var gy = SampleTerrainY(gx, gz);
                    if (gy > maxPlantY || SampleTerrainSlope(gx, gz) > 0.42f)
                        continue;
                    var gWidth = NextRange(1.9f, 3.0f) * naturalScale;
                    var gHeight = gWidth * NextRange(0.48f, 0.68f);
                    TreadShredFloraBuilder.AppendMultiBladeGrassTuft(
                        grassVerts, grassNormals, grassUvs, grassCols, grassTris,
                        new Vector3(gx, gy - gWidth * 0.14f, gz), gWidth, gHeight, Mathf.Cos(gAngle) * 0.14f, Mathf.Sin(gAngle) * 0.14f,
                        VaryFoliageColor(profile.GrassTint), ref rngState);
                }
            }

            occupiedCenters.Add(flat);
            placed++;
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

        if (extra <= 3.2f)
        {
            var southMask = ComputeSouthMask(dirZ, 6f);
            var swell = ValueNoise(worldX * 0.08f + terrainPhaseA, worldZ * 0.08f + terrainPhaseB);
            var ring2Y = floorY + (swell * 0.24f - 0.03f) * southMask;
            var t = Mathf.Clamp01((extra - 0.1f) / 3.1f);
            return Mathf.Lerp(floorY - 0.004f, ring2Y, t);
        }

        if (extra <= 42f)
            return SampleInnerTerrainHeight(worldX, worldZ, extra, angle);

        return SampleOuterRidgeHeight(worldX, worldZ, extra, angle);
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

    private float SampleHillsideVistaAngle()
    {
        return NextRange(-0.24f, Mathf.PI + 0.24f);
    }

    private float SampleTerrainSlope(float worldX, float worldZ)
    {
        const float eps = 2.0f;
        var dx = (SampleTerrainY(worldX + eps, worldZ) - SampleTerrainY(worldX - eps, worldZ)) / (eps * 2f);
        var dz = (SampleTerrainY(worldX, worldZ + eps) - SampleTerrainY(worldX, worldZ - eps)) / (eps * 2f);
        return Mathf.Sqrt(dx * dx + dz * dz);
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

    private void BuildSoaringBirds()
    {
        if (timeOfDay.StarIntensity > 0.1f)
        {
            soaringBirds = null;
            return;
        }

        var shader = TreadShredShaders.Load("TreadShred/SparkUnlit", SparkShaderResource);
        if (shader == null)
            return;

        var mesh = BuildRaptorSilhouetteMesh();
        createdMeshes.Add(mesh);

        var silhouetteCol = Color.Lerp(new Color(0.11f, 0.10f, 0.09f, 1f), timeOfDay.AerialColor, 0.28f);
        var mat = new Material(shader)
        {
            name = "BackdropSoaringRaptorMat",
            color = silhouetteCol,
            enableInstancing = true
        };
        createdMaterials.Add(mat);

        soaringBirds = new SoaringBird[SoaringBirdCount];
        for (var i = 0; i < SoaringBirdCount; i++)
        {
            var obj = CreateMeshObject("BackdropSoaringRaptor", mesh, mat, false);
            var vistaT = (i + 0.5f) / SoaringBirdCount;
            var baseAngle = Mathf.Lerp(0.32f, Mathf.PI - 0.32f, vistaT) + NextRange(-0.14f, 0.14f);
            var dist = NextRange(78f, 128f);
            var groundPoint = SampleFloorOutwardPoint(baseAngle, dist);
            var centerY = Mathf.Max(groundPoint.y, floorY + 8f) + NextRange(16f, 28f);
            var dirSign = (i & 1) == 0 ? 1f : -1f;
            var scale = NextRange(1.05f, 1.55f);

            soaringBirds[i] = new SoaringBird
            {
                Transform = obj.transform,
                OrbitCenter = new Vector3(groundPoint.x, centerY, groundPoint.z),
                OrbitRadiusX = NextRange(14f, 24f),
                OrbitRadiusZ = NextRange(10f, 18f),
                AltitudeAmplitude = NextRange(1.4f, 2.8f),
                Angle = NextRange(0f, Mathf.PI * 2f),
                AngularSpeed = dirSign * NextRange(0.12f, 0.20f),
                BankAngle = dirSign * NextRange(14f, 22f),
                Scale = scale
            };
        }
    }

    private void UpdateSoaringBirds(float dt)
    {
        if (soaringBirds == null)
            return;

        for (var i = 0; i < soaringBirds.Length; i++)
        {
            var b = soaringBirds[i];
            b.Angle += dt * b.AngularSpeed;
            soaringBirds[i] = b;

            var c = Mathf.Cos(b.Angle);
            var s = Mathf.Sin(b.Angle);
            var pos = new Vector3(
                b.OrbitCenter.x + c * b.OrbitRadiusX,
                b.OrbitCenter.y + Mathf.Sin(b.Angle * 1.5f) * b.AltitudeAmplitude,
                b.OrbitCenter.z + s * b.OrbitRadiusZ);

            var vx = -s * b.OrbitRadiusX * b.AngularSpeed;
            var vz = c * b.OrbitRadiusZ * b.AngularSpeed;
            var yaw = Mathf.Atan2(vx, vz) * Mathf.Rad2Deg;
            var glidePitch = Mathf.Cos(b.Angle * 1.5f) * 4.5f;
            b.Transform.SetPositionAndRotation(pos, Quaternion.Euler(glidePitch, yaw, -b.BankAngle));
            b.Transform.localScale = new Vector3(b.Scale, b.Scale, b.Scale);
        }
    }

    private static Mesh BuildRaptorSilhouetteMesh()
    {
        var verts = new[]
        {
            new Vector3(0f, 0f, 0.72f),
            new Vector3(0f, 0.04f, -0.58f),
            new Vector3(-0.92f, 0.14f, 0.14f),
            new Vector3(-1.45f, 0.08f, -0.18f),
            new Vector3(-0.36f, 0.02f, -0.12f),
            new Vector3(0.92f, 0.14f, 0.14f),
            new Vector3(1.45f, 0.08f, -0.18f),
            new Vector3(0.36f, 0.02f, -0.12f)
        };
        var tris = new[]
        {
            0, 4, 2,
            2, 4, 3,
            0, 5, 7,
            5, 6, 7,
            0, 7, 1,
            0, 1, 4
        };
        var mesh = new Mesh
        {
            name = "BackdropSoaringRaptorMesh",
            vertices = verts,
            triangles = tris
        };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.UploadMeshData(true);
        return mesh;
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
                    null,
                    "Flora/grass-arid",
                    new Color(0.94f, 0.92f, 0.86f, 1f),
                    new Color(0.92f, 0.92f, 0.86f, 1f),
                    new Color(0.96f, 0.92f, 0.84f, 1f),
                    new Vector4(1.35f, 0.085f, 0.028f, 0.068f),
                    0.76f, 0.76f, 0.82f, 4, true,
                    1.00f, 1.00f, 1.15f, 1.05f);
            case 2:
                return new ClimateFloraProfile(
                    "Flora/shrub-creosote",
                    null,
                    "Flora/grass-arid",
                    new Color(0.88f, 0.86f, 0.76f, 1f),
                    new Color(0.88f, 0.86f, 0.76f, 1f),
                    new Color(0.90f, 0.86f, 0.74f, 1f),
                    new Vector4(1.60f, 0.110f, 0.036f, 0.074f),
                    0.72f, 0.72f, 0.80f, 4, true,
                    0.06f, 0.08f, 2.10f, 0.08f);
            case 3:
                return new ClimateFloraProfile(
                    "Flora/shrub-mesquite",
                    "Flora/accent-pricklypear",
                    "Flora/grass-arid",
                    new Color(0.96f, 0.90f, 0.84f, 1f),
                    new Color(0.94f, 0.92f, 0.86f, 1f),
                    new Color(0.98f, 0.90f, 0.82f, 1f),
                    new Vector4(1.45f, 0.095f, 0.032f, 0.072f),
                    0.82f, 0.88f, 0.28f, 3, false,
                    0.85f, 0.85f, 1.30f, 1.00f);
            case 4:
                return new ClimateFloraProfile(
                    "Flora/shrub-highland",
                    "Flora/accent-fern",
                    "Flora/grass-steppe",
                    new Color(0.90f, 0.95f, 0.90f, 1f),
                    new Color(0.88f, 0.95f, 0.88f, 1f),
                    new Color(0.92f, 0.95f, 0.88f, 1f),
                    new Vector4(2.10f, 0.155f, 0.052f, 0.086f),
                    0.78f, 0.76f, 1.25f, 4, true,
                    1.05f, 1.05f, 1.25f, 1.18f);
            case 5:
                return new ClimateFloraProfile(
                    "Flora/shrub-ocotillo",
                    "Flora/accent-barrelcactus",
                    "Flora/grass-arid",
                    new Color(0.96f, 0.90f, 0.84f, 1f),
                    new Color(0.95f, 0.93f, 0.86f, 1f),
                    new Color(0.98f, 0.91f, 0.82f, 1f),
                    new Vector4(1.50f, 0.092f, 0.030f, 0.070f),
                    0.96f, 0.86f, 0.16f, 4, true,
                    0.95f, 0.82f, 1.15f, 1.00f);
            case 6:
                return new ClimateFloraProfile(
                    "Flora/shrub-dune",
                    null,
                    "Flora/grass-dune",
                    new Color(0.98f, 0.94f, 0.84f, 1f),
                    new Color(0.94f, 0.93f, 0.86f, 1f),
                    new Color(0.99f, 0.95f, 0.84f, 1f),
                    new Vector4(2.25f, 0.170f, 0.058f, 0.082f),
                    0.74f, 0.78f, 0.80f, 4, true,
                    0.50f, 1.20f, 0.85f, 0.65f);
            case 7:
                return new ClimateFloraProfile(
                    "Flora/shrub-alpine",
                    null,
                    "Flora/grass-alpine",
                    new Color(0.88f, 0.93f, 0.96f, 1f),
                    new Color(0.88f, 0.92f, 0.94f, 1f),
                    new Color(0.90f, 0.94f, 0.95f, 1f),
                    new Vector4(1.95f, 0.135f, 0.046f, 0.088f),
                    0.82f, 0.74f, 0.86f, 4, true,
                    0.72f, 0.85f, 1.35f, 0.88f);
            default:
                return new ClimateFloraProfile(
                    "Flora/shrub-volcanic",
                    null,
                    "Flora/grass-steppe",
                    new Color(0.94f, 0.88f, 0.84f, 1f),
                    new Color(0.90f, 0.89f, 0.85f, 1f),
                    new Color(0.90f, 0.86f, 0.78f, 1f),
                    new Vector4(1.75f, 0.120f, 0.042f, 0.078f),
                    0.78f, 0.76f, 0.82f, 4, true,
                    0.38f, 0.45f, 1.90f, 0.45f);
        }
    }

    private static AridPalette PaletteForGround(int ground)
    {
        switch (ground)
        {
            case 1:
                return new AridPalette(
                    Hex(0x9E, 0x82, 0x5B),
                    Hex(0x62, 0x56, 0x4C),
                    Hex(0xBC, 0x98, 0x6C),
                    64f, 0.08f, 24.0f, 0.94f, 0.84f);
            case 2:
                return new AridPalette(
                    Hex(0x88, 0x7A, 0x56),
                    Hex(0x62, 0x56, 0x40),
                    Hex(0xAC, 0x96, 0x6A),
                    46f, 0.34f, 99f, 0.0f, 0.48f);
            case 3:
                return new AridPalette(
                    Hex(0x94, 0x64, 0x4A),
                    Hex(0x6C, 0x42, 0x32),
                    Hex(0xC6, 0x82, 0x5A),
                    54f, 0.72f, 99f, 0.0f, 0.42f);
            case 4:
                return new AridPalette(
                    Hex(0x8E, 0x82, 0x6E),
                    Hex(0x5E, 0x5C, 0x58),
                    Hex(0xB0, 0xA4, 0x8E),
                    65f, 0.06f, 23.5f, 0.95f, 0.88f);
            case 5:
                return new AridPalette(
                    Hex(0xA6, 0x72, 0x4E),
                    Hex(0x7C, 0x4E, 0x36),
                    Hex(0xD2, 0x90, 0x60),
                    58f, 0.56f, 99f, 0.0f, 0.66f);
            case 6:
                return new AridPalette(
                    Hex(0xB2, 0x92, 0x62),
                    Hex(0x68, 0x54, 0x44),
                    Hex(0xCE, 0xAA, 0x76),
                    66f, 0.05f, 25.0f, 0.93f, 0.86f);
            case 7:
                return new AridPalette(
                    Hex(0x94, 0x8C, 0x82),
                    Hex(0x52, 0x54, 0x5A),
                    Hex(0xB4, 0xB8, 0xBE),
                    70f, 0.0f, 14.5f, 0.98f, 0.92f);
            default:
                return new AridPalette(
                    Hex(0x8E, 0x6A, 0x54),
                    Hex(0x4C, 0x3D, 0x38),
                    Hex(0xA8, 0x74, 0x58),
                    60f, 0.28f, 99f, 0.0f, 0.78f);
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
                    0.62f, new Color(0.10f, 0.05f, 0.06f, 0.52f), 1.28f,
                    Hex(0xFF, 0xF3, 0xDF), Hex(0x64, 0x6A, 0x9C), Hex(0xFF, 0x7A, 0x68), 0.78f);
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
                    0.38f, new Color(0.06f, 0.05f, 0.04f, 0.54f), 1.06f,
                    Hex(0xFC, 0xFD, 0xFF), Hex(0x52, 0x7E, 0xC6), Hex(0xFF, 0xE8, 0xD2), 0.0f);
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
                    0.34f, new Color(0.02f, 0.04f, 0.09f, 0.48f), 1.22f,
                    Hex(0xD2, 0xE4, 0xFF), Hex(0x10, 0x1E, 0x42), Color.black, 0.0f);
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
                    Hex(0x58, 0x7A, 0xB8), 0.14f,
                    0.56f, 0.72f,
                    Hex(0x5A, 0x78, 0xAC), 0.22f,
                    0.20f, new Color(0.01f, 0.02f, 0.05f, 0.44f), 1.08f,
                    Hex(0x98, 0xB2, 0xDC), Hex(0x0B, 0x13, 0x2C), Color.black, 0.0f);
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
                    0.56f, new Color(0.08f, 0.06f, 0.09f, 0.50f), 1.24f,
                    Hex(0xFF, 0xF2, 0xE8), Hex(0x5E, 0x74, 0xA8), Hex(0xFF, 0xA4, 0x78), 0.58f);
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
