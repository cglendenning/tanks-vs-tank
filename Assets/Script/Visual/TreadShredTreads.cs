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
    private const string KickupShaderName = "TreadShred/TracerSmoke";
    private const string KickupShaderResource = "Shaders/TreadShredTracerSmoke";
    private const int MaxPairs = 360;
    private const int MaxQuads = MaxPairs * 2;
    private const int MaxKickupPuffs = 64;
    private const float StampDistance = 0.56f;
    private const float StampDistanceSq = StampDistance * StampDistance;
    private const float TeleportResetSq = 12f;
    private const float TrackHalfGauge = 0.76f;
    private const float TrackHalfWidth = 0.25f;
    private const float TrackHalfLength = 0.37f;
    private const float TrackElevation = 0.036f;
    private const float TrackLifetime = 22f;
    private const float FadeStartFraction = 0.52f;
    private const float RescanInterval = 0.5f;

    private static bool hooked;
    private static bool quitHookRegistered;
    private static TreadShredTreads activeInstance;
    private static Texture2D cachedTreadTex;
    private static Texture2D cachedDustTex;

    private struct StampSlot
    {
        public float SpawnTime;
        public byte BaseAlpha;
        public bool Active;
    }

    private struct DirtPuff
    {
        public Vector3 Position;
        public Vector3 Velocity;
        public float Age;
        public float Lifetime;
        public float StartSize;
        public float EndSize;
        public float Roll;
        public float RollSpeed;
        public float PeakAlpha;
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

    private Mesh puffMesh;
    private Material puffMaterial;
    private Vector3[] puffVerts;
    private Vector2[] puffUvs;
    private Color32[] puffColors;
    private int[] puffTris;
    private DirtPuff[] puffs;
    private int puffWriteIndex;
    private int activePuffCount;
    private Color dustTint;
    private uint rngState = 19381u;

    private float floorY;
    private float nextScanTime;
    private bool geometryDirty;
    private bool colorsDirty;
    private byte defaultAlpha = 188;
    private Camera cachedCamera;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Application.quitting -= DisposeSharedAssets;
        hooked = false;
        quitHookRegistered = false;
        activeInstance = null;
        cachedTreadTex = null;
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
        if (cachedTreadTex != null)
        {
            DestroyImmediate(cachedTreadTex);
            cachedTreadTex = null;
        }
        if (cachedDustTex != null)
        {
            DestroyImmediate(cachedDustTex);
            cachedDustTex = null;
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
        if (cachedDustTex == null)
            cachedDustTex = BuildDirtDustTexture();

        var ground = GroundRules.GroundFor(mission);
        var isNight = (mission - 1) % 4 == 2;
        defaultAlpha = (byte)(isNight ? 136 : 196);
        dustTint = DustColorForGround(ground, isNight);
        rngState = (uint)(mission * 4099 + ground * 7919 + 1337);

        floorY = ResolveFloorY();
        AllocateTreadMesh(ground, isNight);
        AllocatePuffMesh();
        ScanTanks();
    }

    private static Color RutColorForGround(int ground, bool isNight)
    {
        Color c;
        switch (ground)
        {
            case 1:
                c = new Color(0.16f, 0.11f, 0.06f, 1f);
                break;
            case 2:
                c = new Color(0.13f, 0.10f, 0.06f, 1f);
                break;
            case 3:
                c = new Color(0.19f, 0.08f, 0.05f, 1f);
                break;
            case 4:
                c = new Color(0.13f, 0.10f, 0.08f, 1f);
                break;
            case 5:
                c = new Color(0.18f, 0.08f, 0.05f, 1f);
                break;
            case 6:
                c = new Color(0.18f, 0.13f, 0.07f, 1f);
                break;
            case 7:
                c = new Color(0.10f, 0.11f, 0.13f, 1f);
                break;
            default:
                c = new Color(0.06f, 0.05f, 0.05f, 1f);
                break;
        }
        return isNight ? c * 0.72f : c;
    }

    private static Color DustColorForGround(int ground, bool isNight)
    {
        Color c;
        switch (ground)
        {
            case 1:
                c = new Color(0.68f, 0.54f, 0.36f, 1f);
                break;
            case 2:
                c = new Color(0.56f, 0.48f, 0.34f, 1f);
                break;
            case 3:
                c = new Color(0.68f, 0.40f, 0.28f, 1f);
                break;
            case 4:
                c = new Color(0.56f, 0.48f, 0.40f, 1f);
                break;
            case 5:
                c = new Color(0.66f, 0.40f, 0.28f, 1f);
                break;
            case 6:
                c = new Color(0.74f, 0.62f, 0.42f, 1f);
                break;
            case 7:
                c = new Color(0.54f, 0.56f, 0.60f, 1f);
                break;
            default:
                c = new Color(0.38f, 0.34f, 0.32f, 1f);
                break;
        }
        if (isNight)
            c = new Color(c.r * 0.48f, c.g * 0.54f, c.b * 0.68f, 1f);
        return c;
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

    private void AllocateTreadMesh(int ground, bool isNight)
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
            color = RutColorForGround(ground, isNight)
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

    private void AllocatePuffMesh()
    {
        puffVerts = new Vector3[MaxKickupPuffs * 4];
        puffUvs = new Vector2[MaxKickupPuffs * 4];
        puffColors = new Color32[MaxKickupPuffs * 4];
        puffTris = new int[MaxKickupPuffs * 6];
        puffs = new DirtPuff[MaxKickupPuffs];

        for (var i = 0; i < MaxKickupPuffs; i++)
        {
            var vi = i * 4;
            var ti = i * 6;
            puffUvs[vi] = new Vector2(0f, 0f);
            puffUvs[vi + 1] = new Vector2(1f, 0f);
            puffUvs[vi + 2] = new Vector2(1f, 1f);
            puffUvs[vi + 3] = new Vector2(0f, 1f);
            puffTris[ti] = vi;
            puffTris[ti + 1] = vi + 1;
            puffTris[ti + 2] = vi + 2;
            puffTris[ti + 3] = vi;
            puffTris[ti + 4] = vi + 2;
            puffTris[ti + 5] = vi + 3;
        }

        puffMesh = new Mesh { name = "TreadShredDirtKickupMesh" };
        puffMesh.MarkDynamic();
        puffMesh.vertices = puffVerts;
        puffMesh.uv = puffUvs;
        puffMesh.colors32 = puffColors;
        puffMesh.triangles = puffTris;
        puffMesh.bounds = new Bounds(Vector3.zero, new Vector3(180f, 20f, 180f));

        var shader = TreadShredShaders.Load(KickupShaderName, KickupShaderResource, DecalShaderName, "Sprites/Default");
        puffMaterial = new Material(shader)
        {
            name = "TreadShredDirtKickupMat",
            mainTexture = cachedDustTex,
            color = Color.white
        };

        var puffObj = new GameObject("TreadShredDirtKickup");
        puffObj.transform.SetParent(transform, false);
        puffObj.AddComponent<MeshFilter>().sharedMesh = puffMesh;
        var rend = puffObj.AddComponent<MeshRenderer>();
        rend.sharedMaterial = puffMaterial;
        rend.shadowCastingMode = ShadowCastingMode.Off;
        rend.receiveShadows = false;
        rend.lightProbeUsage = LightProbeUsage.Off;
        rend.reflectionProbeUsage = ReflectionProbeUsage.Off;
        rend.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
    }

    private void LateUpdate()
    {
        var now = Time.time;
        var dt = Time.deltaTime;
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

        if (activePuffCount > 0 && dt > 0f)
            UpdateDirtPuffs(dt);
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

        var lx = centerX - rightX * TrackHalfGauge;
        var lz = centerZ - rightZ * TrackHalfGauge;
        var rx = centerX + rightX * TrackHalfGauge;
        var rz = centerZ + rightZ * TrackHalfGauge;

        WriteTrackQuad(leftQuad, lx, lz, y, fwdX, fwdZ, rightX, rightZ, defaultAlpha);
        WriteTrackQuad(rightQuad, rx, rz, y, fwdX, fwdZ, rightX, rightZ, defaultAlpha);
        geometryDirty = true;

        var rearShift = 1.05f;
        SpawnDirtPuff(lx - fwdX * rearShift, floorY + 0.16f, lz - fwdZ * rearShift, -fwdX, -fwdZ, -rightX, -rightZ);
        SpawnDirtPuff(rx - fwdX * rearShift, floorY + 0.16f, rz - fwdZ * rearShift, -fwdX, -fwdZ, rightX, rightZ);
    }

    private void SpawnDirtPuff(float x, float y, float z, float backX, float backZ, float outX, float outZ)
    {
        var idx = puffWriteIndex;
        puffWriteIndex = (puffWriteIndex + 1) % MaxKickupPuffs;
        if (!puffs[idx].Active)
            activePuffCount++;

        var speedBack = NextRange(0.75f, 1.55f);
        var speedOut = NextRange(0.15f, 0.55f);
        var speedUp = NextRange(0.75f, 1.35f);

        puffs[idx] = new DirtPuff
        {
            Position = new Vector3(x + NextRange(-0.08f, 0.08f), y, z + NextRange(-0.08f, 0.08f)),
            Velocity = new Vector3(backX * speedBack + outX * speedOut, speedUp, backZ * speedBack + outZ * speedOut),
            Age = 0f,
            Lifetime = NextRange(0.45f, 0.68f),
            StartSize = NextRange(0.32f, 0.44f),
            EndSize = NextRange(0.95f, 1.32f),
            Roll = NextRange(0f, Mathf.PI * 2f),
            RollSpeed = NextRange(-1.8f, 1.8f),
            PeakAlpha = NextRange(0.34f, 0.48f),
            Active = true
        };
    }

    private void UpdateDirtPuffs(float dt)
    {
        if (cachedCamera == null)
            cachedCamera = Camera.main;
        var camRight = cachedCamera != null ? cachedCamera.transform.right : Vector3.right;
        var camUp = cachedCamera != null ? cachedCamera.transform.up : Vector3.up;

        var alive = 0;
        for (var i = 0; i < MaxKickupPuffs; i++)
        {
            var p = puffs[i];
            if (!p.Active)
                continue;

            p.Age += dt;
            if (p.Age >= p.Lifetime)
            {
                p.Active = false;
                puffs[i] = p;
                ClearPuffQuad(i);
                continue;
            }

            var t = p.Age / p.Lifetime;
            p.Position += p.Velocity * dt;
            p.Velocity.x *= 1f - Mathf.Min(0.85f, dt * 2.4f);
            p.Velocity.z *= 1f - Mathf.Min(0.85f, dt * 2.4f);
            p.Velocity.y -= dt * 1.15f;
            if (p.Position.y < floorY + 0.12f)
                p.Position.y = floorY + 0.12f;
            p.Roll += p.RollSpeed * dt;
            puffs[i] = p;

            var halfSize = Mathf.Lerp(p.StartSize, p.EndSize, Mathf.SmoothStep(0f, 1f, t)) * 0.5f;
            var cos = Mathf.Cos(p.Roll);
            var sin = Mathf.Sin(p.Roll);
            var uAxis = (camRight * cos + camUp * sin) * halfSize;
            var vAxis = (-camRight * sin + camUp * cos) * halfSize;

            var vi = i * 4;
            puffVerts[vi] = p.Position - uAxis - vAxis;
            puffVerts[vi + 1] = p.Position + uAxis - vAxis;
            puffVerts[vi + 2] = p.Position + uAxis + vAxis;
            puffVerts[vi + 3] = p.Position - uAxis + vAxis;

            var env = Mathf.SmoothStep(0f, 0.18f, t) * (1f - t) * (1f - t);
            var alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(env * p.PeakAlpha * 255f), 0, 255);
            var c = new Color32(
                (byte)Mathf.RoundToInt(dustTint.r * 255f),
                (byte)Mathf.RoundToInt(dustTint.g * 255f),
                (byte)Mathf.RoundToInt(dustTint.b * 255f),
                alpha);
            puffColors[vi] = c;
            puffColors[vi + 1] = c;
            puffColors[vi + 2] = c;
            puffColors[vi + 3] = c;
            alive++;
        }

        activePuffCount = alive;
        puffMesh.vertices = puffVerts;
        puffMesh.colors32 = puffColors;
    }

    private void ClearPuffQuad(int index)
    {
        var vi = index * 4;
        var zero = new Color32(0, 0, 0, 0);
        puffColors[vi] = zero;
        puffColors[vi + 1] = zero;
        puffColors[vi + 2] = zero;
        puffColors[vi + 3] = zero;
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

    private float NextRange(float min, float max)
    {
        unchecked
        {
            rngState ^= rngState << 13;
            rngState ^= rngState >> 17;
            rngState ^= rngState << 5;
            return min + (max - min) * ((rngState & 0x00FFFFFFu) / 16777215f);
        }
    }

    private void OnDestroy()
    {
        if (activeInstance == this)
            activeInstance = null;
        if (treadMesh != null)
            Destroy(treadMesh);
        if (treadMaterial != null)
            Destroy(treadMaterial);
        if (puffMesh != null)
            Destroy(puffMesh);
        if (puffMaterial != null)
            Destroy(puffMaterial);
    }

    private static Texture2D BuildTreadPatternTexture()
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
        {
            name = "TreadShredTreadPatternTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };

        var pixels = new Color32[size * size];
        for (var py = 0; py < size; py++)
        {
            var v = (py + 0.5f) / size;
            var endFade = Mathf.SmoothStep(0f, 0.14f, v) * (1f - Mathf.SmoothStep(0.86f, 1f, v));

            for (var px = 0; px < size; px++)
            {
                var u = (px + 0.5f) / size;
                var chevronShift = Mathf.Abs(u - 0.5f) * 0.24f;
                var barPhase = Mathf.Repeat((v + chevronShift) * 4.5f, 1f);
                var bar = Mathf.SmoothStep(0.06f, 0.22f, barPhase) * (1f - Mathf.SmoothStep(0.60f, 0.76f, barPhase));

                var edge = Mathf.SmoothStep(0.05f, 0.18f, u) * (1f - Mathf.SmoothStep(0.82f, 0.95f, u));
                var centerGroove = 1f - 0.62f * Mathf.Exp(-Mathf.Pow((u - 0.5f) * 10.5f, 2f));
                var outerRail = Mathf.SmoothStep(0.06f, 0.14f, u) * (1f - Mathf.SmoothStep(0.16f, 0.24f, u))
                    + Mathf.SmoothStep(0.76f, 0.84f, u) * (1f - Mathf.SmoothStep(0.86f, 0.94f, u));
                var compactedBase = 0.26f * edge;
                var alpha = Mathf.Clamp01((bar * centerGroove * 0.92f + outerRail * 0.52f + compactedBase) * edge * endFade);
                var shade = (byte)(Mathf.Clamp01(0.65f + bar * 0.35f) * 255f);
                pixels[py * size + px] = new Color32(shade, shade, shade, (byte)(alpha * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(true, true);
        return tex;
    }

    private static Texture2D BuildDirtDustTexture()
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "TreadShredDirtDustTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };

        var pixels = new Color32[size * size];
        for (var y = 0; y < size; y++)
        {
            var ny = (y + 0.5f) / size * 2f - 1f;
            for (var x = 0; x < size; x++)
            {
                var nx = (x + 0.5f) / size * 2f - 1f;
                var r = Mathf.Sqrt(nx * nx + ny * ny);
                var n = 0.5f + 0.5f * Mathf.Sin(nx * 5.2f + ny * 3.8f) * Mathf.Cos(ny * 4.7f - nx * 2.9f);
                var warped = Mathf.Clamp01(1f - (r + (n - 0.5f) * 0.26f));
                var alpha = Mathf.Clamp01(warped * warped * (0.72f + 0.28f * n));
                var shade = (byte)Mathf.RoundToInt(Mathf.Clamp01(0.82f + 0.18f * n) * 255f);
                pixels[y * size + x] = new Color32(shade, shade, shade, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }
}
