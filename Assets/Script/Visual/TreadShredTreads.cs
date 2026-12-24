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
    private const int MaxPairs = 160;
    private const int MaxKickupPuffs = 40;
    private const float StampDistance = 0.44f;
    private const float StampDistanceSq = StampDistance * StampDistance;
    private const float TeleportResetSq = 12f;
    private const float TrackHalfGauge = 0.70f;
    private const float TrackWidth = 0.58f;
    private const float TrackLength = 0.76f;
    private const float TrackElevation = 0.045f;
    private const float TrackLifetime = 11f;
    private const float FadeStartFraction = 0.36f;

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly List<Transform> PendingTanks = new List<Transform>(24);

    private static bool hooked;
    private static bool quitHookRegistered;
    private static TreadShredTreads activeInstance;
    private static Texture2D cachedDustTex;

    private struct StampSlot
    {
        public GameObject LeftObj;
        public GameObject RightObj;
        public Transform LeftTransform;
        public Transform RightTransform;
        public MeshRenderer LeftRenderer;
        public MeshRenderer RightRenderer;
        public float SpawnTime;
        public float BaseAlpha;
        public float LastAlpha;
        public bool Active;
    }

    private struct DirtPuff
    {
        public GameObject Obj;
        public Transform Transform;
        public MeshRenderer Renderer;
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

    private Texture2D treadTex;
    private Material treadMaterial;
    private MaterialPropertyBlock propertyBlock;
    private StampSlot[] slots;
    private int writeIndex;
    private int activeCount;

    private DirtPuff[] puffs;
    private int puffWriteIndex;
    private int activePuffCount;
    private Color dustTint;
    private uint rngState = 19381u;

    private float floorY;
    private float defaultAlpha = 0.90f;
    private int initializedFrame = -1;
    private Camera cachedCamera;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Application.quitting -= DisposeSharedAssets;
        hooked = false;
        quitHookRegistered = false;
        activeInstance = null;
        cachedDustTex = null;
        PendingTanks.Clear();
    }

    public static void NotifyTankSpawned(Transform tank)
    {
        if (tank == null)
            return;
        if (activeInstance != null && activeInstance.gameObject.scene == tank.gameObject.scene)
        {
            activeInstance.RegisterTank(tank);
            return;
        }
        if (!PendingTanks.Contains(tank))
            PendingTanks.Add(tank);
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
        for (var i = PendingTanks.Count - 1; i >= 0; i--)
        {
            var t = PendingTanks[i];
            if (t == null || t.gameObject.scene != scene)
                PendingTanks.RemoveAt(i);
        }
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
        initializedFrame = Time.frameCount;
        RegisterQuitHook();
        if (cachedDustTex == null)
            cachedDustTex = BuildDirtDustTexture();

        propertyBlock = new MaterialPropertyBlock();
        var ground = GroundRules.GroundFor(mission);
        var isNight = (mission - 1) % 4 == 2;
        defaultAlpha = isNight ? 0.78f : 0.90f;
        dustTint = DustColorForGround(ground, isNight);
        rngState = (uint)(mission * 4099 + ground * 7919 + 1337);

        floorY = ResolveFloorY();
        AllocateTreadPool(ground, isNight);
        AllocatePuffPool();
        DrainPendingTanks();
        ScanInitialTanks();
    }

    private void Start()
    {
        if (initializedFrame == Time.frameCount)
            return;
        floorY = ResolveFloorY();
        DrainPendingTanks();
        ScanInitialTanks();
    }

    private static Color RutColorForGround(int ground, bool isNight)
    {
        Color c;
        switch (ground)
        {
            case 1:
                c = new Color(0.05f, 0.032f, 0.018f, 1f);
                break;
            case 2:
                c = new Color(0.04f, 0.03f, 0.018f, 1f);
                break;
            case 3:
                c = new Color(0.06f, 0.022f, 0.014f, 1f);
                break;
            case 4:
                c = new Color(0.04f, 0.034f, 0.026f, 1f);
                break;
            case 5:
                c = new Color(0.06f, 0.022f, 0.014f, 1f);
                break;
            case 6:
                c = new Color(0.055f, 0.038f, 0.018f, 1f);
                break;
            case 7:
                c = new Color(0.035f, 0.042f, 0.055f, 1f);
                break;
            default:
                c = new Color(0.02f, 0.018f, 0.018f, 1f);
                break;
        }
        return isNight ? new Color(c.r * 0.7f, c.g * 0.75f, c.b * 0.9f, 1f) : c;
    }

    private static Color BermColorForGround(int ground, bool isNight)
    {
        Color c;
        switch (ground)
        {
            case 1:
                c = new Color(0.54f, 0.41f, 0.25f, 1f);
                break;
            case 2:
                c = new Color(0.46f, 0.38f, 0.25f, 1f);
                break;
            case 3:
                c = new Color(0.54f, 0.30f, 0.20f, 1f);
                break;
            case 4:
                c = new Color(0.46f, 0.39f, 0.31f, 1f);
                break;
            case 5:
                c = new Color(0.54f, 0.31f, 0.21f, 1f);
                break;
            case 6:
                c = new Color(0.62f, 0.50f, 0.32f, 1f);
                break;
            case 7:
                c = new Color(0.46f, 0.50f, 0.58f, 1f);
                break;
            default:
                c = new Color(0.36f, 0.31f, 0.28f, 1f);
                break;
        }
        if (isNight)
            c = new Color(c.r * 0.52f, c.g * 0.58f, c.b * 0.74f, 1f);
        return c;
    }

    private static Color DustColorForGround(int ground, bool isNight)
    {
        Color c;
        switch (ground)
        {
            case 1:
                c = new Color(0.72f, 0.58f, 0.39f, 1f);
                break;
            case 2:
                c = new Color(0.60f, 0.51f, 0.36f, 1f);
                break;
            case 3:
                c = new Color(0.72f, 0.43f, 0.30f, 1f);
                break;
            case 4:
                c = new Color(0.60f, 0.52f, 0.43f, 1f);
                break;
            case 5:
                c = new Color(0.70f, 0.43f, 0.30f, 1f);
                break;
            case 6:
                c = new Color(0.78f, 0.66f, 0.45f, 1f);
                break;
            case 7:
                c = new Color(0.58f, 0.62f, 0.68f, 1f);
                break;
            default:
                c = new Color(0.42f, 0.38f, 0.36f, 1f);
                break;
        }
        if (isNight)
            c = new Color(c.r * 0.50f, c.g * 0.56f, c.b * 0.70f, 1f);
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

    private void AllocateTreadPool(int ground, bool isNight)
    {
        var rutColor = RutColorForGround(ground, isNight);
        var bermColor = BermColorForGround(ground, isNight);
        treadTex = BuildTreadPatternTexture(rutColor, bermColor);

        var shader = TreadShredShaders.Load(TreadShaderName, TreadShaderResource, DecalShaderName)
            ?? Resources.Load<Shader>(DecalShaderResource);
        treadMaterial = new Material(shader)
        {
            name = "TreadShredTreadsMat",
            mainTexture = treadTex,
            color = Color.white,
            enableInstancing = true
        };

        var quadMesh = TreadShredPrimitives.UnitQuad();
        slots = new StampSlot[MaxPairs];
        for (var i = 0; i < MaxPairs; i++)
        {
            var left = CreatePooledQuad("TreadStampL", quadMesh, treadMaterial, out var leftRenderer);
            var right = CreatePooledQuad("TreadStampR", quadMesh, treadMaterial, out var rightRenderer);
            slots[i] = new StampSlot
            {
                LeftObj = left,
                RightObj = right,
                LeftTransform = left.transform,
                RightTransform = right.transform,
                LeftRenderer = leftRenderer,
                RightRenderer = rightRenderer
            };
        }
    }

    private void AllocatePuffPool()
    {
        var puffMat = TreadShredDecal.SharedMaterial(cachedDustTex, "Tread Shred Dirt Puff");
        var quadMesh = TreadShredPrimitives.UnitQuad();
        puffs = new DirtPuff[MaxKickupPuffs];
        if (puffMat == null)
            return;

        for (var i = 0; i < MaxKickupPuffs; i++)
        {
            var obj = CreatePooledQuad("TreadDirtPuff", quadMesh, puffMat, out var renderer);
            puffs[i] = new DirtPuff
            {
                Obj = obj,
                Transform = obj.transform,
                Renderer = renderer
            };
        }
    }

    private GameObject CreatePooledQuad(string quadName, Mesh quadMesh, Material material, out MeshRenderer renderer)
    {
        var obj = new GameObject(quadName);
        obj.transform.SetParent(transform, false);
        obj.AddComponent<MeshFilter>().sharedMesh = quadMesh;
        renderer = obj.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        obj.SetActive(false);
        return obj;
    }

    private void LateUpdate()
    {
        var now = Time.time;
        var dt = Time.deltaTime;

        if (PendingTanks.Count > 0)
            DrainPendingTanks();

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

        if (activePuffCount > 0 && dt > 0f)
            UpdateDirtPuffs(dt);
    }

    private void DrainPendingTanks()
    {
        var myScene = gameObject.scene;
        for (var i = PendingTanks.Count - 1; i >= 0; i--)
        {
            var t = PendingTanks[i];
            if (t == null)
            {
                PendingTanks.RemoveAt(i);
                continue;
            }
            if (t.gameObject.scene != myScene)
                continue;
            RegisterTank(t);
            PendingTanks.RemoveAt(i);
        }
    }

    private void ScanInitialTanks()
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
        if (slots == null)
            return;

        var rightX = fwdZ;
        var rightZ = -fwdX;
        var y = floorY + TrackElevation;
        var yawDeg = Mathf.Atan2(fwdX, fwdZ) * Mathf.Rad2Deg;
        var rot = Quaternion.Euler(90f, yawDeg, 0f);
        var scale = new Vector3(TrackWidth, TrackLength, 1f);

        var slotIndex = writeIndex;
        writeIndex = (writeIndex + 1) % MaxPairs;
        var slot = slots[slotIndex];
        if (!slot.Active)
            activeCount++;

        var lx = centerX - rightX * TrackHalfGauge;
        var lz = centerZ - rightZ * TrackHalfGauge;
        var rx = centerX + rightX * TrackHalfGauge;
        var rz = centerZ + rightZ * TrackHalfGauge;

        slot.LeftTransform.SetPositionAndRotation(new Vector3(lx, y, lz), rot);
        slot.LeftTransform.localScale = scale;
        slot.RightTransform.SetPositionAndRotation(new Vector3(rx, y, rz), rot);
        slot.RightTransform.localScale = scale;

        ApplyColor(slot.LeftRenderer, new Color(1f, 1f, 1f, defaultAlpha));
        ApplyColor(slot.RightRenderer, new Color(1f, 1f, 1f, defaultAlpha));

        if (!slot.LeftObj.activeSelf)
            slot.LeftObj.SetActive(true);
        if (!slot.RightObj.activeSelf)
            slot.RightObj.SetActive(true);

        slot.SpawnTime = now;
        slot.BaseAlpha = defaultAlpha;
        slot.LastAlpha = defaultAlpha;
        slot.Active = true;
        slots[slotIndex] = slot;

        var rearShift = 0.88f;
        SpawnDirtPuff(lx - fwdX * rearShift, floorY + 0.18f, lz - fwdZ * rearShift, -fwdX, -fwdZ, -rightX, -rightZ);
        SpawnDirtPuff(rx - fwdX * rearShift, floorY + 0.18f, rz - fwdZ * rearShift, -fwdX, -fwdZ, rightX, rightZ);
    }

    private void SpawnDirtPuff(float x, float y, float z, float backX, float backZ, float outX, float outZ)
    {
        if (puffs == null)
            return;

        var idx = puffWriteIndex;
        puffWriteIndex = (puffWriteIndex + 1) % MaxKickupPuffs;
        var p = puffs[idx];
        if (p.Obj == null)
            return;

        if (!p.Active)
            activePuffCount++;

        var speedBack = NextRange(0.70f, 1.45f);
        var speedOut = NextRange(0.15f, 0.50f);
        var speedUp = NextRange(0.75f, 1.35f);

        p.Position = new Vector3(x + NextRange(-0.08f, 0.08f), y, z + NextRange(-0.08f, 0.08f));
        p.Velocity = new Vector3(backX * speedBack + outX * speedOut, speedUp, backZ * speedBack + outZ * speedOut);
        p.Age = 0f;
        p.Lifetime = NextRange(0.45f, 0.65f);
        p.StartSize = NextRange(0.32f, 0.44f);
        p.EndSize = NextRange(0.92f, 1.28f);
        p.Roll = NextRange(0f, 360f);
        p.RollSpeed = NextRange(-95f, 95f);
        p.PeakAlpha = NextRange(0.34f, 0.48f);
        p.Active = true;
        puffs[idx] = p;

        p.Transform.position = p.Position;
        p.Transform.localScale = new Vector3(p.StartSize, p.StartSize, 1f);
        ApplyColor(p.Renderer, new Color(dustTint.r, dustTint.g, dustTint.b, 0.05f));
        if (!p.Obj.activeSelf)
            p.Obj.SetActive(true);
    }

    private void UpdateDirtPuffs(float dt)
    {
        if (cachedCamera == null)
            cachedCamera = Camera.main;
        var camRot = cachedCamera != null ? cachedCamera.transform.rotation : Quaternion.identity;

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
                if (p.Obj != null && p.Obj.activeSelf)
                    p.Obj.SetActive(false);
                continue;
            }

            var t = p.Age / p.Lifetime;
            p.Position += p.Velocity * dt;
            p.Velocity.x *= 1f - Mathf.Min(0.85f, dt * 2.4f);
            p.Velocity.z *= 1f - Mathf.Min(0.85f, dt * 2.4f);
            p.Velocity.y -= dt * 1.15f;
            if (p.Position.y < floorY + 0.14f)
                p.Position.y = floorY + 0.14f;
            p.Roll += p.RollSpeed * dt;
            puffs[i] = p;

            var size = Mathf.Lerp(p.StartSize, p.EndSize, Mathf.SmoothStep(0f, 1f, t));
            p.Transform.SetPositionAndRotation(p.Position, camRot * Quaternion.Euler(0f, 0f, p.Roll));
            p.Transform.localScale = new Vector3(size, size, 1f);

            var env = SmoothRange(0f, 0.18f, t) * (1f - t) * (1f - t);
            var alpha = Mathf.Clamp01(env * p.PeakAlpha);
            ApplyColor(p.Renderer, new Color(dustTint.r, dustTint.g, dustTint.b, alpha));
            alive++;
        }

        activePuffCount = alive;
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
                if (slot.LeftObj != null && slot.LeftObj.activeSelf)
                    slot.LeftObj.SetActive(false);
                if (slot.RightObj != null && slot.RightObj.activeSelf)
                    slot.RightObj.SetActive(false);
                continue;
            }

            remaining++;
            if (age <= fadeStart)
                continue;

            var t = 1f - (age - fadeStart) / fadeSpan;
            var alpha = slot.BaseAlpha * t * t;
            if (Mathf.Abs(alpha - slot.LastAlpha) < 0.015f)
                continue;

            slot.LastAlpha = alpha;
            slots[i] = slot;
            var c = new Color(1f, 1f, 1f, alpha);
            ApplyColor(slot.LeftRenderer, c);
            ApplyColor(slot.RightRenderer, c);
        }

        activeCount = remaining;
    }

    private void ApplyColor(MeshRenderer renderer, Color color)
    {
        if (renderer == null)
            return;
        propertyBlock.Clear();
        propertyBlock.SetColor(ColorId, color);
        renderer.SetPropertyBlock(propertyBlock);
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
        if (treadMaterial != null)
            Destroy(treadMaterial);
        if (treadTex != null)
            Destroy(treadTex);
    }

    private static float SmoothRange(float edge0, float edge1, float x)
    {
        var t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    private static Texture2D BuildTreadPatternTexture(Color rutColor, Color bermColor)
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
            var endFade = SmoothRange(0f, 0.14f, v) * (1f - SmoothRange(0.86f, 1f, v));

            for (var px = 0; px < size; px++)
            {
                var u = (px + 0.5f) / size;
                var chevronShift = Mathf.Abs(u - 0.5f) * 0.22f;
                var barPhase = Mathf.Repeat((v + chevronShift) * 4.0f, 1f);
                var cleatDark = SmoothRange(0.06f, 0.20f, barPhase) * (1f - SmoothRange(0.58f, 0.74f, barPhase));
                var cleatCrest = SmoothRange(0.68f, 0.80f, barPhase) * (1f - SmoothRange(0.88f, 0.98f, barPhase));

                var innerBand = SmoothRange(0.14f, 0.24f, u) * (1f - SmoothRange(0.76f, 0.86f, u));
                var centerGap = 1f - 0.55f * Mathf.Exp(-Mathf.Pow((u - 0.5f) * 11f, 2f));
                var outerBerm = SmoothRange(0.02f, 0.12f, u) * (1f - SmoothRange(0.16f, 0.26f, u))
                    + SmoothRange(0.74f, 0.84f, u) * (1f - SmoothRange(0.88f, 0.98f, u));

                var darkAlpha = (cleatDark * centerGap * 0.92f + 0.36f) * innerBand;
                var bermAlpha = outerBerm * 0.58f + cleatCrest * innerBand * 0.34f;
                var totalAlpha = Mathf.Clamp01(Mathf.Max(darkAlpha, bermAlpha) * endFade);
                var bermMix = Mathf.Clamp01(bermAlpha / Mathf.Max(0.001f, darkAlpha + bermAlpha));

                var rgb = Color.Lerp(rutColor, bermColor, bermMix);
                pixels[py * size + px] = new Color32(
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(rgb.r) * 255f),
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(rgb.g) * 255f),
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(rgb.b) * 255f),
                    (byte)Mathf.RoundToInt(totalAlpha * 255f));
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
