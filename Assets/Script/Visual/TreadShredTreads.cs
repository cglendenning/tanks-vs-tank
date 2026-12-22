using System.Collections.Generic;
using TreadShred.Progression;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public sealed class TreadShredTreads : MonoBehaviour
{
    private const string RootName = "TreadShredTreads";
    private const string TreadShaderName = "TreadShred/TreadTrack";
    private const string TreadShaderResource = "Shaders/TreadShredTreadTrack";
    private const string DecalShaderName = "TreadShred/Decal";
    private const string DecalShaderResource = "Shaders/TreadShredDecal";
    private const int MaxPairs = 320;
    private const int MaxQuads = MaxPairs * 2;
    private const float StampDistance = 0.62f;
    private const float StampDistanceSq = StampDistance * StampDistance;
    private const float TeleportResetSq = 12f;
    private const float TrackHalfGauge = 0.72f;
    private const float TrackHalfWidth = 0.24f;
    private const float TrackHalfLength = 0.39f;
    private const float TrackElevation = 0.035f;
    private const float TrackLifetime = 15f;
    private const float FadeStartFraction = 0.45f;
    private const float RescanInterval = 0.5f;

    private static bool hooked;
    private static bool quitHookRegistered;
    private static TreadShredTreads activeInstance;
    private static Texture2D cachedTreadTex;

    private struct StampSlot
    {
        public float SpawnTime;
        public byte BaseAlpha;
        public bool Active;
    }

    private sealed class TrackedTank
    {
        public Transform Transform;
        public Vector3 LastStampPos;
        public bool HasLastPos;
    }

    private readonly List<TrackedTank> trackedTanks = new List<TrackedTank>(24);
    private readonly Dictionary<int, TrackedTank> tankById = new Dictionary<int, TrackedTank>(24);

    private Mesh treadMesh;
    private Material treadMaterial;
    private Vector3[] vertices;
    private Vector2[] uvs;
    private Color32[] colors;
    private int[] triangles;
    private StampSlot[] slots;
    private int writeIndex;
    private int activeCount;
    private float floorY;
    private float nextScanTime;
    private bool geometryDirty;
    private bool colorsDirty;
    private byte defaultAlpha = 148;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Application.quitting -= DisposeSharedAssets;
        hooked = false;
        quitHookRegistered = false;
        activeInstance = null;
        cachedTreadTex = null;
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
        if (cachedTreadTex != null)
        {
            Destroy(cachedTreadTex);
            cachedTreadTex = null;
        }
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
        var treads = host.AddComponent<TreadShredTreads>();
        treads.Initialize(mission);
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

    private void Initialize(int mission)
    {
        activeInstance = this;
        RegisterQuitHook();
        if (cachedTreadTex == null)
            cachedTreadTex = BuildTreadPatternTexture();

        var isNight = (mission - 1) % 4 == 2;
        defaultAlpha = (byte)(isNight ? 115 : 152);

        floorY = ResolveFloorY();
        AllocateMesh();
        ScanTanks();
    }

    private float ResolveFloorY()
    {
        var floorObj = GameObject.Find(TreadShredGround.FloorPath);
        if (floorObj != null)
        {
            var rend = floorObj.GetComponent<Renderer>();
            if (rend != null)
                return rend.bounds.max.y;
        }
        return 0f;
    }

    private void AllocateMesh()
    {
        vertices = new Vector3[MaxQuads * 4];
        uvs = new Vector2[MaxQuads * 4];
        colors = new Color32[MaxQuads * 4];
        triangles = new int[MaxQuads * 6];
        slots = new StampSlot[MaxPairs];

        for (var q = 0; q < MaxQuads; q++)
        {
            var vi = q * 4;
            var ti = q * 6;
            uvs[vi] = new Vector2(0f, 0f);
            uvs[vi + 1] = new Vector2(1f, 0f);
            uvs[vi + 2] = new Vector2(1f, 1f);
            uvs[vi + 3] = new Vector2(0f, 1f);
            triangles[ti] = vi;
            triangles[ti + 1] = vi + 2;
            triangles[ti + 2] = vi + 1;
            triangles[ti + 3] = vi;
            triangles[ti + 4] = vi + 3;
            triangles[ti + 5] = vi + 2;
        }

        treadMesh = new Mesh { name = "TreadShredTreadsMesh" };
        treadMesh.MarkDynamic();
        treadMesh.vertices = vertices;
        treadMesh.uv = uvs;
        treadMesh.colors32 = colors;
        treadMesh.triangles = triangles;
        treadMesh.bounds = new Bounds(Vector3.zero, new Vector3(180f, 10f, 180f));

        var shader = TreadShredShaders.Load(TreadShaderName, TreadShaderResource, DecalShaderName)
            ?? Resources.Load<Shader>(DecalShaderResource);
        treadMaterial = new Material(shader)
        {
            name = "TreadShredTreadsMat",
            mainTexture = cachedTreadTex,
            color = new Color(0.08f, 0.06f, 0.05f, 1f)
        };

        gameObject.AddComponent<MeshFilter>().sharedMesh = treadMesh;
        var rend = gameObject.AddComponent<MeshRenderer>();
        rend.sharedMaterial = treadMaterial;
        rend.shadowCastingMode = ShadowCastingMode.Off;
        rend.receiveShadows = false;
        rend.lightProbeUsage = LightProbeUsage.Off;
        rend.reflectionProbeUsage = ReflectionProbeUsage.Off;
        rend.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
    }

    private void LateUpdate()
    {
        var now = Time.time;
        if (now >= nextScanTime)
        {
            nextScanTime = now + RescanInterval;
            ScanTanks();
        }

        for (var i = trackedTanks.Count - 1; i >= 0; i--)
        {
            var entry = trackedTanks[i];
            if (entry.Transform == null)
            {
                trackedTanks.RemoveAt(i);
                continue;
            }
            if (!entry.Transform.gameObject.activeInHierarchy)
            {
                entry.HasLastPos = false;
                continue;
            }

            var pos = entry.Transform.position;
            if (!entry.HasLastPos)
            {
                entry.LastStampPos = pos;
                entry.HasLastPos = true;
                continue;
            }

            var dx = pos.x - entry.LastStampPos.x;
            var dz = pos.z - entry.LastStampPos.z;
            var distSq = dx * dx + dz * dz;
            if (distSq < StampDistanceSq)
                continue;

            if (distSq > TeleportResetSq)
            {
                entry.LastStampPos = pos;
                continue;
            }

            var invDist = 1f / Mathf.Sqrt(distSq);
            var fwdX = dx * invDist;
            var fwdZ = dz * invDist;
            var midX = (entry.LastStampPos.x + pos.x) * 0.5f;
            var midZ = (entry.LastStampPos.z + pos.z) * 0.5f;

            StampPair(midX, midZ, fwdX, fwdZ, now);
            entry.LastStampPos = pos;
        }

        if (activeCount > 0)
            FadeActiveStamps(now);

        if (geometryDirty)
        {
            treadMesh.vertices = vertices;
            treadMesh.colors32 = colors;
            geometryDirty = false;
            colorsDirty = false;
        }
        else if (colorsDirty)
        {
            treadMesh.colors32 = colors;
            colorsDirty = false;
        }
    }

    private void ScanTanks()
    {
        if (PlayerMoverment.instance != null)
            RegisterTank(PlayerMoverment.instance.transform);

        var movers = FindObjectsByType<MoveEnemy>(FindObjectsSortMode.None);
        for (var i = 0; i < movers.Length; i++)
        {
            if (movers[i] != null)
                RegisterTank(movers[i].transform);
        }

        var reds = FindObjectsByType<EnemyRed>(FindObjectsSortMode.None);
        for (var i = 0; i < reds.Length; i++)
        {
            if (reds[i] != null)
                RegisterTank(reds[i].transform);
        }
    }

    private void RegisterTank(Transform tank)
    {
        if (tank == null)
            return;
        var id = tank.GetInstanceID();
        if (tankById.ContainsKey(id))
            return;
        var entry = new TrackedTank
        {
            Transform = tank,
            LastStampPos = tank.position,
            HasLastPos = tank.gameObject.activeInHierarchy
        };
        tankById[id] = entry;
        trackedTanks.Add(entry);
    }

    private void StampPair(float centerX, float centerZ, float fwdX, float fwdZ, float now)
    {
        var rightX = fwdZ;
        var rightZ = -fwdX;
        var y = floorY + TrackElevation;

        var slotIndex = writeIndex;
        writeIndex = (writeIndex + 1) % MaxPairs;
        if (!slots[slotIndex].Active)
            activeCount++;

        slots[slotIndex] = new StampSlot
        {
            SpawnTime = now,
            BaseAlpha = defaultAlpha,
            Active = true
        };

        var leftQuad = slotIndex * 2;
        var rightQuad = leftQuad + 1;

        WriteTrackQuad(leftQuad, centerX - rightX * TrackHalfGauge, centerZ - rightZ * TrackHalfGauge, y, fwdX, fwdZ, rightX, rightZ, defaultAlpha);
        WriteTrackQuad(rightQuad, centerX + rightX * TrackHalfGauge, centerZ + rightZ * TrackHalfGauge, y, fwdX, fwdZ, rightX, rightZ, defaultAlpha);
        geometryDirty = true;
    }

    private void WriteTrackQuad(int quadIndex, float cx, float cz, float y, float fwdX, float fwdZ, float rightX, float rightZ, byte alpha)
    {
        var vi = quadIndex * 4;
        var rx = rightX * TrackHalfWidth;
        var rz = rightZ * TrackHalfWidth;
        var fx = fwdX * TrackHalfLength;
        var fz = fwdZ * TrackHalfLength;

        vertices[vi] = new Vector3(cx - rx - fx, y, cz - rz - fz);
        vertices[vi + 1] = new Vector3(cx + rx - fx, y, cz + rz - fz);
        vertices[vi + 2] = new Vector3(cx + rx + fx, y, cz + rz + fz);
        vertices[vi + 3] = new Vector3(cx - rx + fx, y, cz - rz + fz);

        var col = new Color32(255, 255, 255, alpha);
        colors[vi] = col;
        colors[vi + 1] = col;
        colors[vi + 2] = col;
        colors[vi + 3] = col;
    }

    private void FadeActiveStamps(float now)
    {
        var fadeStart = TrackLifetime * FadeStartFraction;
        var fadeSpan = TrackLifetime - fadeStart;
        var remaining = 0;

        for (var i = 0; i < MaxPairs; i++)
        {
            var slot = slots[i];
            if (!slot.Active)
                continue;

            var age = now - slot.SpawnTime;
            if (age >= TrackLifetime)
            {
                slot.Active = false;
                slots[i] = slot;
                SetPairAlpha(i, 0);
                colorsDirty = true;
                continue;
            }

            remaining++;
            if (age <= fadeStart)
                continue;

            var t = 1f - (age - fadeStart) / fadeSpan;
            var alpha = (byte)(slot.BaseAlpha * t * t);
            SetPairAlpha(i, alpha);
            colorsDirty = true;
        }

        activeCount = remaining;
    }

    private void SetPairAlpha(int slotIndex, byte alpha)
    {
        var col = new Color32(255, 255, 255, alpha);
        var vi = slotIndex * 8;
        for (var k = 0; k < 8; k++)
            colors[vi + k] = col;
    }

    private void OnDestroy()
    {
        if (activeInstance == this)
            activeInstance = null;
        if (treadMesh != null)
            Destroy(treadMesh);
        if (treadMaterial != null)
            Destroy(treadMaterial);
    }

    private static Texture2D BuildTreadPatternTexture()
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
        {
            name = "TreadShredTreadPatternTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color32[size * size];
        for (var py = 0; py < size; py++)
        {
            var v = (py + 0.5f) / size;
            var endFade = Mathf.SmoothStep(0f, 0.14f, v) * (1f - Mathf.SmoothStep(0.86f, 1f, v));
            var barPhase = Mathf.Repeat(v * 4.0f, 1f);
            var bar = Mathf.SmoothStep(0.08f, 0.24f, barPhase) * (1f - Mathf.SmoothStep(0.62f, 0.78f, barPhase));

            for (var px = 0; px < size; px++)
            {
                var u = (px + 0.5f) / size;
                var edge = Mathf.SmoothStep(0.06f, 0.20f, u) * (1f - Mathf.SmoothStep(0.80f, 0.94f, u));
                var centerGroove = 1f - 0.58f * Mathf.Exp(-Mathf.Pow((u - 0.5f) * 9.5f, 2f));
                var outerRail = Mathf.SmoothStep(0.08f, 0.16f, u) * (1f - Mathf.SmoothStep(0.18f, 0.26f, u))
                    + Mathf.SmoothStep(0.74f, 0.82f, u) * (1f - Mathf.SmoothStep(0.84f, 0.92f, u));
                var alpha = Mathf.Clamp01((bar * centerGroove * 0.92f + outerRail * 0.45f) * edge * endFade);
                var shade = (byte)(Mathf.Clamp01(0.72f + bar * 0.28f) * 255f);
                pixels[py * size + px] = new Color32(shade, shade, shade, (byte)(alpha * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(true, true);
        return tex;
    }
}
