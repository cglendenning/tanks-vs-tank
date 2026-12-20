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
    private const int TerrainTextureSize = 256;
    private const int SmokePlumeCount = 6;
    private const int WispsPerPlume = 5;
    private const int HorizonFlashCount = 6;

    private static readonly float[] RingDistances =
    {
        0f, 4f, 9f, 16f, 25f, 36f, 50f, 67f, 86f, 108f, 134f, 164f, 196f, 232f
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
    private static TreadShredBattlefieldBackdrop activeInstance;

    private readonly List<Mesh> createdMeshes = new List<Mesh>();
    private readonly List<Material> createdMaterials = new List<Material>();
    private readonly List<Texture2D> createdTextures = new List<Texture2D>();

    private MaterialPropertyBlock runtimeBlock;
    private Transform skyDomeTransform;
    private Camera cachedCamera;
    private SmokeWisp[] smokeWisps;
    private HorizonFlash[] horizonFlashes;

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
        public readonly Color InnerGround;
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
        public readonly float RidgeHeight;
        public readonly float RidgeSharpness;
        public readonly float GlowIntensity;
        public readonly int AccentMode;

        public BiomeConfig(
            Color innerGround,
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
            float ridgeHeight,
            float ridgeSharpness,
            float glowIntensity,
            int accentMode)
        {
            InnerGround = innerGround;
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

    private sealed class MeshBuilder
    {
        private readonly List<Vector3> vertices = new List<Vector3>(128);
        private readonly List<int> triangles = new List<int>(192);
        private readonly List<Vector2> uvs = new List<Vector2>(128);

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
            AddQuad(corners[0], corners[3], corners[2], corners[1]);
            AddQuad(corners[5], corners[6], corners[7], corners[4]);
            AddQuad(corners[4], corners[7], corners[3], corners[0]);
            AddQuad(corners[1], corners[2], corners[6], corners[5]);
            AddQuad(corners[3], corners[7], corners[6], corners[2]);
            AddQuad(corners[4], corners[0], corners[1], corners[5]);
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
            for (var i = 0; i < sides; i++)
            {
                var next = (i + 1) % sides;
                AddQuad(bottom[i], top[i], top[next], bottom[next]);
            }
            var topCenter = baseCenter + rot * new Vector3(topOffsetX, height, topOffsetZ);
            for (var i = 0; i < sides; i++)
            {
                var next = (i + 1) % sides;
                AddTri(topCenter, top[next], top[i]);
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
            for (var i = 0; i < sides; i++)
            {
                var next = (i + 1) % sides;
                AddQuad(ring0[i], ring1[i], ring1[next], ring0[next]);
                AddTri(ring1[i], peak, ring1[next]);
            }
        }

        private void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            var start = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(0f, 1f));
            uvs.Add(new Vector2(1f, 1f));
            uvs.Add(new Vector2(1f, 0f));
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 3);
        }

        private void AddTri(Vector3 a, Vector3 b, Vector3 c)
        {
            var start = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(0.5f, 1f));
            uvs.Add(new Vector2(1f, 0f));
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
        hooked = false;
        activeInstance = null;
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

        var ground = GroundRules.GroundFor(mission);
        biome = BiomeForGround(ground);
        rngState = (uint)(mission * 7919 + ground * 104729 + 31337);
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
        UpdateAtmosphere(0f);
    }

    private void Update()
    {
        var dt = Time.deltaTime;
        if (dt > 0f)
            UpdateAtmosphere(dt);
    }

    private void LateUpdate()
    {
        SyncSkyDome();
        OrientBillboards();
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
        var floorObj = GameObject.Find(TreadShredGround.FloorPath);
        if (floorObj != null)
        {
            var floorRenderer = floorObj.GetComponent<Renderer>();
            if (floorRenderer != null && floorRenderer.bounds.size.sqrMagnitude > 0.01f)
            {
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
        var shader = Shader.Find(SkyShaderName) ?? Resources.Load<Shader>(SkyShaderResource);
        if (shader == null)
            return;

        var mesh = BuildSkyDomeMesh(skyDomeRadius, 28, 14);
        createdMeshes.Add(mesh);

        var mat = new Material(shader);
        mat.SetColor(HorizonColorId, biome.HorizonColor);
        mat.SetColor(ZenithColorId, biome.ZenithColor);
        mat.SetColor(GlowColorId, biome.GlowColor);
        mat.SetColor(GroundColorId, biome.MidTerrain * 0.55f);
        mat.SetColor(SmokeTintId, biome.SmokeTint);
        mat.SetVector(SunDirId, new Vector4(0.26f, 0.10f, 0.96f, 0f));
        mat.SetFloat(CloudSpeedId, 0.022f);
        mat.SetFloat(GlowIntensityId, biome.GlowIntensity);
        createdMaterials.Add(mat);

        var dome = CreateMeshObject("BackdropSkyDome", mesh, mat);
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
        var terrainMesh = BuildTerrainMesh();
        createdMeshes.Add(terrainMesh);

        var terrainTexture = BuildTerrainTexture();
        createdTextures.Add(terrainTexture);

        var mat = CreateStandardMaterial(Color.white, 0.03f, 0.09f);
        mat.mainTexture = terrainTexture;
        CreateMeshObject("BackdropTerrain", terrainMesh, mat);
    }

    private Mesh BuildTerrainMesh()
    {
        var ringCount = RingDistances.Length;
        var cols = TerrainSectors + 1;
        var vertices = new Vector3[ringCount * cols];
        var uvs = new Vector2[ringCount * cols];
        var triangles = new int[(ringCount - 1) * TerrainSectors * 6];
        var maxDist = RingDistances[ringCount - 1];

        for (var r = 0; r < ringCount; r++)
        {
            var dist = RingDistances[r];
            var v = dist / maxDist;
            for (var s = 0; s <= TerrainSectors; s++)
            {
                var u = (float)s / TerrainSectors;
                var angle = u * Mathf.PI * 2f;
                var pos = SampleRingWorldPoint(angle, dist);
                var idx = r * cols + s;
                vertices[idx] = pos;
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
            name = "BackdropTerrainMesh",
            vertices = vertices,
            uv = uvs,
            triangles = triangles
        };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private Vector3 SampleRingWorldPoint(float angle, float outwardDist)
    {
        var dirX = Mathf.Cos(angle);
        var dirZ = Mathf.Sin(angle);
        var rectDist = PerimeterDistance(dirX, dirZ, innerHalfX, innerHalfZ);
        var circleBase = Mathf.Max(innerHalfX, innerHalfZ);
        var morph = Mathf.Clamp01(outwardDist / 90f);
        var radial = Mathf.Lerp(rectDist, circleBase, morph * 0.65f) + outwardDist;

        var worldX = arenaCenter.x + dirX * radial;
        var worldZ = arenaCenter.z + dirZ * radial;
        var worldY = SampleTerrainHeight(worldX, worldZ, outwardDist, angle);
        return new Vector3(worldX, worldY, worldZ);
    }

    private static float PerimeterDistance(float dirX, float dirZ, float halfX, float halfZ)
    {
        var tx = Mathf.Abs(dirX) > 1e-4f ? halfX / Mathf.Abs(dirX) : 1e6f;
        var tz = Mathf.Abs(dirZ) > 1e-4f ? halfZ / Mathf.Abs(dirZ) : 1e6f;
        return Mathf.Min(tx, tz);
    }

    private float SampleTerrainHeight(float worldX, float worldZ, float outwardDist, float angle)
    {
        if (outwardDist <= 0.1f)
            return floorY - 0.24f;

        if (IsInsideFloorPad(worldX, worldZ, 0.85f))
            return floorY - 0.18f;

        var dirZ = Mathf.Sin(angle);
        var southMask = ComputeSouthMask(dirZ, outwardDist);

        var ramp = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((outwardDist - 3.5f) / 28f));
        var farRamp = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((outwardDist - 42f) / 115f));

        var n1 = ValueNoise(worldX * 0.022f + terrainPhaseA, worldZ * 0.022f + terrainPhaseB);
        var n2 = ValueNoise(worldX * 0.055f - terrainPhaseB, worldZ * 0.055f + terrainPhaseA);
        var n3 = ValueNoise(worldX * 0.11f + 4.3f, worldZ * 0.11f - 2.7f);

        var ridgeWave = 0.5f + 0.5f * Mathf.Sin(angle * 5f + terrainPhaseA + n1 * 2.1f);
        var jagged = 1f - Mathf.Abs(n2 * 2f - 1f);
        var shapedRidge = Mathf.Pow(Mathf.Clamp01(ridgeWave * 0.62f + jagged * 0.38f), biome.RidgeSharpness);

        var midRelief = (n1 * 3.8f + n2 * 1.9f + n3 * 0.8f - 1.6f) * ramp;
        var outerPeaks = shapedRidge * biome.RidgeHeight * farRamp;
        var rimWall = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((outwardDist - 145f) / 100f)) * biome.RidgeHeight * 0.38f;

        var totalHeight = (midRelief + outerPeaks + rimWall) * southMask;
        if (outwardDist < 12f)
            totalHeight = Mathf.Min(totalHeight, (outwardDist - 2f) * 0.14f);

        return floorY - 0.16f + totalHeight;
    }

    private static float ComputeSouthMask(float dirZ, float outwardDist)
    {
        if (dirZ >= 0.05f)
            return 1f;
        var southFactor = Mathf.Clamp01((0.05f - dirZ) / 0.55f);
        var nearFloor = Mathf.Lerp(1f, 0.04f, southFactor);
        var farAllow = Mathf.Lerp(1f, 0.32f, southFactor);
        var distT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((outwardDist - 78f) / 65f));
        return Mathf.Lerp(nearFloor, farAllow, distT);
    }

    private bool IsInsideFloorPad(float worldX, float worldZ, float margin)
    {
        if (!hasFloorBounds)
            return false;
        return worldX >= floorBounds.min.x - margin && worldX <= floorBounds.max.x + margin
            && worldZ >= floorBounds.min.z - margin && worldZ <= floorBounds.max.z + margin;
    }

    private Texture2D BuildTerrainTexture()
    {
        var tex = new Texture2D(TerrainTextureSize, TerrainTextureSize, TextureFormat.RGBA32, true)
        {
            name = "BackdropTerrainTex",
            wrapModeU = TextureWrapMode.Repeat,
            wrapModeV = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color32[TerrainTextureSize * TerrainTextureSize];
        var maxDist = RingDistances[RingDistances.Length - 1];

        for (var py = 0; py < TerrainTextureSize; py++)
        {
            var v = (py + 0.5f) / TerrainTextureSize;
            var dist = v * maxDist;
            for (var px = 0; px < TerrainTextureSize; px++)
            {
                var u = (px + 0.5f) / TerrainTextureSize;
                var angle = u * Mathf.PI * 2f;
                var pos = SampleRingWorldPoint(angle, dist);
                var h = pos.y - floorY;

                var gritA = ValueNoise(pos.x * 0.17f + 11.3f, pos.z * 0.17f - 7.1f);
                var gritB = ValueNoise(pos.x * 0.43f - 3.7f, pos.z * 0.43f + 9.2f);
                var craterNoise = ValueNoise(pos.x * 0.075f + 2.1f, pos.z * 0.075f + 5.9f);

                var midT = Mathf.SmoothStep(0.03f, 0.38f, v);
                var ridgeT = Mathf.SmoothStep(0.32f, 0.88f, v);
                var elevT = Mathf.Clamp01(h / Mathf.Max(1f, biome.RidgeHeight * 0.72f));

                var color = Color.Lerp(biome.InnerGround, biome.MidTerrain, midT);
                color = Color.Lerp(color, biome.RidgeColor, Mathf.Clamp01(ridgeT * 0.65f + elevT * 0.55f));

                var variation = (gritA * 0.65f + gritB * 0.35f - 0.5f) * 0.18f;
                color.r = Mathf.Clamp01(color.r + variation);
                color.g = Mathf.Clamp01(color.g + variation * 0.95f);
                color.b = Mathf.Clamp01(color.b + variation * 0.9f);

                if (v > 0.05f && v < 0.46f && craterNoise < 0.23f)
                {
                    var scorch = (0.23f - craterNoise) / 0.23f;
                    color = Color.Lerp(color, new Color(0.09f, 0.08f, 0.07f), scorch * 0.55f);
                }

                if (biome.AccentMode == 0)
                {
                    var strata = 0.5f + 0.5f * Mathf.Sin(h * 1.15f + gritA * 2.2f);
                    color = Color.Lerp(color, biome.CrestAccent, strata * elevT * 0.32f);
                }
                else if (biome.AccentMode == 1)
                {
                    var trench = Mathf.Clamp01(1f - Mathf.Abs(gritA - 0.5f) * 6f);
                    color = Color.Lerp(color, biome.CrestAccent, trench * 0.22f * (1f - ridgeT));
                }
                else if (biome.AccentMode == 2)
                {
                    var snow = Mathf.SmoothStep(0.38f, 0.78f, elevT + (gritA - 0.5f) * 0.22f);
                    color = Color.Lerp(color, biome.CrestAccent, snow * 0.72f);
                }
                else if (biome.AccentMode == 3)
                {
                    var crack = Mathf.Clamp01(1f - Mathf.Abs(gritB - 0.5f) * 14f);
                    var glowZone = Mathf.SmoothStep(0.25f, 0.75f, v) * (1f - Mathf.SmoothStep(0.35f, 0.75f, elevT));
                    color = Color.Lerp(color, biome.CrestAccent, crack * glowZone * 0.58f);
                }

                pixels[py * TerrainTextureSize + px] = color;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(true, true);
        return tex;
    }

    private void BuildLandmarks()
    {
        var watchtowerMesh = BuildWatchtowerMesh();
        var bunkerMesh = BuildBunkerMesh();
        var ruinMesh = BuildRuinTowerMesh();
        var hedgehogMesh = BuildHedgehogMesh();
        var rockMesh = BuildRockCragMesh();
        var hulkMesh = BuildTankHulkMesh();

        createdMeshes.Add(watchtowerMesh);
        createdMeshes.Add(bunkerMesh);
        createdMeshes.Add(ruinMesh);
        createdMeshes.Add(hedgehogMesh);
        createdMeshes.Add(rockMesh);
        createdMeshes.Add(hulkMesh);

        var concreteMat = CreateStandardMaterial(biome.ConcreteColor, 0.05f, 0.14f);
        var steelMat = CreateStandardMaterial(biome.SteelColor, 0.35f, 0.28f);
        var rockMat = CreateStandardMaterial(biome.RockColor, 0.02f, 0.10f);
        var hulkMat = CreateStandardMaterial(Color.Lerp(biome.SteelColor, new Color(0.14f, 0.13f, 0.12f), 0.5f), 0.25f, 0.18f);

        var placedPositions = new List<Vector2>(96);

        PlaceLandmarkGroup("BackdropTankTrap", hedgehogMesh, steelMat, biome.SteelColor, 22, 6.5f, 22f, 0.9f, 1.35f, 3.2f, 0.12f, true, placedPositions);
        PlaceLandmarkGroup("BackdropBunker", bunkerMesh, concreteMat, biome.ConcreteColor, 8, 12f, 38f, 0.95f, 1.45f, 7.5f, 0.25f, false, placedPositions);
        PlaceLandmarkGroup("BackdropWatchtower", watchtowerMesh, concreteMat, biome.ConcreteColor, 6, 18f, 62f, 0.95f, 1.4f, 12f, 0.35f, false, placedPositions);
        PlaceLandmarkGroup("BackdropRuinTower", ruinMesh, concreteMat, Color.Lerp(biome.ConcreteColor, biome.SteelColor, 0.3f), 8, 22f, 76f, 0.9f, 1.55f, 11f, 0.35f, false, placedPositions);
        PlaceLandmarkGroup("BackdropArmorHulk", hulkMesh, hulkMat, Color.Lerp(biome.SteelColor, new Color(0.18f, 0.14f, 0.12f), 0.55f), 8, 13f, 54f, 0.85f, 1.15f, 8.5f, 0.18f, false, placedPositions);
        PlaceLandmarkGroup("BackdropRockCrag", rockMesh, rockMat, biome.RockColor, 28, 11f, 128f, 1.1f, 3.6f, 6.5f, 0.45f, false, placedPositions);
    }

    private void PlaceLandmarkGroup(
        string objectName,
        Mesh sharedMesh,
        Material sharedMaterial,
        Color baseColor,
        int targetCount,
        float minOutward,
        float maxOutward,
        float minScale,
        float maxScale,
        float minSpacing,
        float sinkDepth,
        bool clusterPairs,
        List<Vector2> placedPositions)
    {
        var placed = 0;
        var attempts = targetCount * 8;
        var minSpacingSq = minSpacing * minSpacing;

        for (var a = 0; a < attempts && placed < targetCount; a++)
        {
            var angle = SampleVistaAngle();
            var outward = NextRange(minOutward, maxOutward);
            var pos = SampleRingWorldPoint(angle, outward);

            if (IsInSouthCameraCorridor(pos.x, pos.z))
                continue;

            var flat = new Vector2(pos.x, pos.z);
            if (!HasClearance(flat, minSpacingSq, placedPositions))
                continue;

            var scale = NextRange(minScale, maxScale);
            var groundY = IsInsideFloorPad(pos.x, pos.z, 0.3f) ? floorY : pos.y;
            var worldPos = new Vector3(pos.x, groundY - sinkDepth * scale, pos.z);
            var yaw = NextRange(0f, 360f);
            var tiltX = objectName == "BackdropArmorHulk" ? NextRange(-12f, 12f) : NextRange(-4f, 4f);
            var tiltZ = objectName == "BackdropArmorHulk" ? NextRange(-12f, 12f) : NextRange(-4f, 4f);

            var shade = NextRange(0.84f, 1.14f);
            var tint = new Color(
                Mathf.Clamp01(baseColor.r * shade),
                Mathf.Clamp01(baseColor.g * shade),
                Mathf.Clamp01(baseColor.b * shade),
                1f);

            SpawnLandmarkInstance(objectName, sharedMesh, sharedMaterial, worldPos, Quaternion.Euler(tiltX, yaw, tiltZ), scale, tint);
            placedPositions.Add(flat);
            placed++;

            if (clusterPairs && placed < targetCount && NextFloat() < 0.65f)
            {
                var sideAngle = angle + (NextFloat() < 0.5f ? 0.06f : -0.06f);
                var neighborPos = SampleRingWorldPoint(sideAngle, outward + NextRange(-1.2f, 1.8f));
                var neighborFlat = new Vector2(neighborPos.x, neighborPos.z);
                if (!IsInSouthCameraCorridor(neighborPos.x, neighborPos.z) && HasClearance(neighborFlat, minSpacingSq * 0.45f, placedPositions))
                {
                    var nScale = NextRange(minScale, maxScale);
                    var nGroundY = IsInsideFloorPad(neighborPos.x, neighborPos.z, 0.3f) ? floorY : neighborPos.y;
                    SpawnLandmarkInstance(
                        objectName,
                        sharedMesh,
                        sharedMaterial,
                        new Vector3(neighborPos.x, nGroundY - sinkDepth * nScale, neighborPos.z),
                        Quaternion.Euler(NextRange(-5f, 5f), NextRange(0f, 360f), NextRange(-5f, 5f)),
                        nScale,
                        tint);
                    placedPositions.Add(neighborFlat);
                    placed++;
                }
            }
        }
    }

    private void SpawnLandmarkInstance(string objectName, Mesh mesh, Material material, Vector3 position, Quaternion rotation, float scale, Color tint)
    {
        var obj = CreateMeshObject(objectName, mesh, material);
        obj.transform.position = position;
        obj.transform.rotation = rotation;
        obj.transform.localScale = Vector3.one * scale;
        var renderer = obj.GetComponent<MeshRenderer>();
        runtimeBlock.Clear();
        runtimeBlock.SetColor(ColorId, tint);
        renderer.SetPropertyBlock(runtimeBlock);
    }

    private float SampleVistaAngle()
    {
        return NextRange(-0.22f, Mathf.PI + 0.22f);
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
        var decalShader = Shader.Find(DecalShaderName) ?? Resources.Load<Shader>(DecalShaderResource);
        if (decalShader == null)
            return;

        var quadMesh = BuildQuadMesh();
        createdMeshes.Add(quadMesh);

        var smokeTex = BuildSoftSmokeTexture();
        var glowTex = BuildRadialGlowTexture();
        createdTextures.Add(smokeTex);
        createdTextures.Add(glowTex);

        var smokeMat = new Material(decalShader)
        {
            name = "BackdropSmokeMat",
            mainTexture = smokeTex,
            color = Color.white,
            enableInstancing = true
        };
        createdMaterials.Add(smokeMat);

        var glowMat = new Material(decalShader)
        {
            name = "BackdropHorizonGlowMat",
            mainTexture = glowTex,
            color = Color.white,
            enableInstancing = true
        };
        createdMaterials.Add(glowMat);

        smokeWisps = new SmokeWisp[SmokePlumeCount * WispsPerPlume];
        var wispIndex = 0;
        for (var p = 0; p < SmokePlumeCount; p++)
        {
            var t = (p + 0.5f) / SmokePlumeCount;
            var angle = Mathf.Lerp(0.12f, Mathf.PI - 0.12f, t) + NextRange(-0.14f, 0.14f);
            var dist = NextRange(26f, 86f);
            var anchor = SampleRingWorldPoint(angle, dist);
            var plumeHeight = NextRange(22f, 38f);
            var windDrift = new Vector3(NextRange(6f, 13f), 0f, NextRange(-3f, 5f));
            var baseCol = Color.Lerp(biome.SmokeTint, new Color(0.12f, 0.11f, 0.11f), 0.45f);

            for (var w = 0; w < WispsPerPlume; w++)
            {
                var obj = CreateMeshObject("BackdropSmokePlume", quadMesh, smokeMat);
                var rend = obj.GetComponent<MeshRenderer>();
                smokeWisps[wispIndex++] = new SmokeWisp
                {
                    Transform = obj.transform,
                    Renderer = rend,
                    BasePosition = anchor + new Vector3(NextRange(-1.4f, 1.4f), 0.5f, NextRange(-1.4f, 1.4f)),
                    DriftVector = windDrift,
                    RiseHeight = plumeHeight,
                    BaseScale = NextRange(4.2f, 6.2f),
                    EndScale = NextRange(12f, 18f),
                    Phase = (w + NextRange(0f, 0.35f)) / WispsPerPlume,
                    Speed = NextRange(0.065f, 0.095f),
                    SwayAmp = NextRange(0.8f, 2.2f),
                    SwayFreq = NextRange(1.4f, 2.6f),
                    RollAngle = NextRange(0f, 360f),
                    PeakAlpha = NextRange(0.22f, 0.34f),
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
            var pos = SampleRingWorldPoint(angle, dist);
            pos.y += NextRange(6f, 16f);

            var obj = CreateMeshObject("BackdropHorizonFlash", quadMesh, glowMat);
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
                PeakAlpha = NextRange(0.32f, 0.52f),
                DoubleShot = NextFloat() < 0.45f ? 1f : 0f,
                FlashColor = Color.Lerp(biome.GlowColor, new Color(1f, 0.68f, 0.28f), 0.35f)
            };
        }
    }

    private void UpdateAtmosphere(float dt)
    {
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
                w.Transform.position = w.BasePosition
                    + Vector3.up * (w.RiseHeight * p)
                    + w.DriftVector * (p * p)
                    + new Vector3(sway, 0f, 0f);

                var scale = Mathf.Lerp(w.BaseScale, w.EndScale, p);
                w.Transform.localScale = new Vector3(scale, scale, 1f);

                var alpha = Mathf.Sin(p * Mathf.PI) * w.PeakAlpha;
                var col = w.BaseColor;
                col.a = alpha;
                runtimeBlock.Clear();
                runtimeBlock.SetColor(ColorId, col);
                w.Renderer.SetPropertyBlock(runtimeBlock);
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

                var ambientGlow = 0.07f + 0.03f * Mathf.Sin(f.Timer * 1.9f + i);
                var alpha = Mathf.Clamp01(ambientGlow + intensity * f.PeakAlpha);
                var scale = f.BaseScale * (0.85f + intensity * 0.55f);
                f.Transform.localScale = new Vector3(scale, scale * 0.72f, 1f);

                var col = Color.Lerp(f.FlashColor, new Color(1f, 0.90f, 0.65f), intensity * 0.45f);
                col.a = alpha;
                runtimeBlock.Clear();
                runtimeBlock.SetColor(ColorId, col);
                f.Renderer.SetPropertyBlock(runtimeBlock);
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

    private void OrientBillboards()
    {
        var cam = ActiveCamera();
        if (cam == null)
            return;
        var camRot = cam.transform.rotation;

        if (smokeWisps != null)
        {
            for (var i = 0; i < smokeWisps.Length; i++)
            {
                var w = smokeWisps[i];
                w.Transform.rotation = camRot * Quaternion.Euler(0f, 0f, w.RollAngle + w.Phase * 28f);
            }
        }

        if (horizonFlashes != null)
        {
            for (var i = 0; i < horizonFlashes.Length; i++)
                horizonFlashes[i].Transform.rotation = camRot;
        }
    }

    private GameObject CreateMeshObject(string objectName, Mesh mesh, Material material)
    {
        var obj = new GameObject(objectName);
        obj.transform.SetParent(transform, false);
        obj.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = obj.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        return obj;
    }

    private Material CreateStandardMaterial(Color color, float metallic, float glossiness)
    {
        var shader = Shader.Find("Standard") ?? Shader.Find("TreadShred/SparkUnlit") ?? Resources.Load<Shader>(SparkShaderResource);
        var mat = new Material(shader)
        {
            color = color,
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
        return mesh;
    }

    private static Mesh BuildQuadMesh()
    {
        var mesh = new Mesh
        {
            name = "BackdropBillboardQuad",
            vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f)
            },
            normals = new[] { -Vector3.forward, -Vector3.forward, -Vector3.forward, -Vector3.forward },
            uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) },
            triangles = new[] { 0, 2, 1, 2, 3, 1 }
        };
        mesh.RecalculateBounds();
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
        b.AddBox(new Vector3(0f, 0.88f, 0f), new Vector3(0.22f, 2.45f, 0.22f), new Vector3(42f, 0f, 34f));
        b.AddBox(new Vector3(0f, 0.88f, 0f), new Vector3(0.22f, 2.45f, 0.22f), new Vector3(-42f, 120f, 34f));
        b.AddBox(new Vector3(0f, 0.88f, 0f), new Vector3(0.22f, 2.45f, 0.22f), new Vector3(42f, 240f, -34f));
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
        b.AddBox(new Vector3(0.95f, 1.42f, 1.65f), new Vector3(0.22f, 0.22f, 2.95f), new Vector3(12f, 28f, 0f));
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

    private static BiomeConfig BiomeForGround(int ground)
    {
        switch (ground)
        {
            case 1:
                return new BiomeConfig(
                    Hex(0x4E, 0x4A, 0x35),
                    Hex(0x46, 0x3A, 0x29),
                    Hex(0x2F, 0x27, 0x1E),
                    Hex(0x78, 0x64, 0x45),
                    Hex(0x52, 0x3D, 0x2B),
                    Hex(0x16, 0x1B, 0x24),
                    Hex(0xE2, 0x7A, 0x30),
                    Hex(0x4E, 0x3E, 0x2F),
                    Hex(0x1E, 0x1B, 0x19),
                    Hex(0x5A, 0x54, 0x47),
                    Hex(0x36, 0x33, 0x2E),
                    Hex(0x4E, 0x41, 0x31),
                    30f, 1.15f, 0.78f, 0);
            case 2:
                return new BiomeConfig(
                    Hex(0x36, 0x2F, 0x1E),
                    Hex(0x2C, 0x29, 0x1D),
                    Hex(0x1D, 0x1C, 0x16),
                    Hex(0x49, 0x3C, 0x27),
                    Hex(0x3E, 0x34, 0x28),
                    Hex(0x13, 0x19, 0x20),
                    Hex(0xD4, 0x64, 0x26),
                    Hex(0x3A, 0x34, 0x2A),
                    Hex(0x18, 0x1A, 0x18),
                    Hex(0x48, 0x47, 0x40),
                    Hex(0x2D, 0x2D, 0x29),
                    Hex(0x3B, 0x37, 0x2C),
                    26f, 1.05f, 0.74f, 1);
            case 3:
                return new BiomeConfig(
                    Hex(0x2E, 0x23, 0x1D),
                    Hex(0x25, 0x1E, 0x1A),
                    Hex(0x18, 0x14, 0x13),
                    Hex(0x46, 0x30, 0x24),
                    Hex(0x43, 0x2A, 0x21),
                    Hex(0x11, 0x13, 0x1B),
                    Hex(0xE2, 0x54, 0x22),
                    Hex(0x3D, 0x2B, 0x24),
                    Hex(0x16, 0x14, 0x14),
                    Hex(0x42, 0x3E, 0x3B),
                    Hex(0x2A, 0x26, 0x25),
                    Hex(0x35, 0x2C, 0x27),
                    28f, 1.2f, 0.86f, 1);
            case 4:
                return new BiomeConfig(
                    Hex(0x44, 0x3B, 0x2F),
                    Hex(0x39, 0x36, 0x32),
                    Hex(0x24, 0x24, 0x25),
                    Hex(0x5B, 0x57, 0x52),
                    Hex(0x47, 0x3E, 0x37),
                    Hex(0x15, 0x1C, 0x26),
                    Hex(0xD6, 0x76, 0x30),
                    Hex(0x45, 0x3F, 0x3B),
                    Hex(0x1B, 0x1D, 0x20),
                    Hex(0x52, 0x50, 0x4C),
                    Hex(0x31, 0x34, 0x38),
                    Hex(0x44, 0x42, 0x3F),
                    27f, 1.1f, 0.72f, 1);
            case 5:
                return new BiomeConfig(
                    Hex(0x45, 0x37, 0x28),
                    Hex(0x3E, 0x2F, 0x23),
                    Hex(0x29, 0x1F, 0x19),
                    Hex(0x6D, 0x4E, 0x36),
                    Hex(0x54, 0x38, 0x28),
                    Hex(0x18, 0x17, 0x23),
                    Hex(0xE6, 0x6C, 0x28),
                    Hex(0x4F, 0x3A, 0x2D),
                    Hex(0x1D, 0x17, 0x18),
                    Hex(0x54, 0x4A, 0x40),
                    Hex(0x33, 0x2C, 0x28),
                    Hex(0x4D, 0x3B, 0x2D),
                    33f, 1.25f, 0.82f, 0);
            case 6:
                return new BiomeConfig(
                    Hex(0x49, 0x3B, 0x26),
                    Hex(0x4F, 0x3F, 0x2A),
                    Hex(0x36, 0x2B, 0x1E),
                    Hex(0x82, 0x6A, 0x46),
                    Hex(0x5C, 0x45, 0x2E),
                    Hex(0x17, 0x1D, 0x28),
                    Hex(0xEC, 0x86, 0x34),
                    Hex(0x58, 0x46, 0x33),
                    Hex(0x20, 0x1B, 0x16),
                    Hex(0x5F, 0x54, 0x43),
                    Hex(0x38, 0x31, 0x28),
                    Hex(0x5A, 0x49, 0x34),
                    34f, 0.95f, 0.80f, 0);
            case 7:
                return new BiomeConfig(
                    Hex(0x62, 0x55, 0x42),
                    Hex(0x54, 0x53, 0x50),
                    Hex(0x38, 0x3B, 0x42),
                    Hex(0x9A, 0xA0, 0xA6),
                    Hex(0x58, 0x57, 0x58),
                    Hex(0x15, 0x1F, 0x2E),
                    Hex(0xD2, 0x88, 0x48),
                    Hex(0x5B, 0x5C, 0x60),
                    Hex(0x21, 0x25, 0x2C),
                    Hex(0x60, 0x62, 0x64),
                    Hex(0x36, 0x3B, 0x42),
                    Hex(0x56, 0x58, 0x5C),
                    38f, 1.45f, 0.68f, 2);
            default:
                return new BiomeConfig(
                    Hex(0x45, 0x3D, 0x2F),
                    Hex(0x2E, 0x29, 0x26),
                    Hex(0x19, 0x17, 0x19),
                    Hex(0xDE, 0x54, 0x1E),
                    Hex(0x46, 0x2B, 0x21),
                    Hex(0x11, 0x10, 0x17),
                    Hex(0xF2, 0x5A, 0x20),
                    Hex(0x3D, 0x2B, 0x23),
                    Hex(0x15, 0x12, 0x14),
                    Hex(0x3F, 0x3B, 0x39),
                    Hex(0x26, 0x24, 0x26),
                    Hex(0x2C, 0x28, 0x29),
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
