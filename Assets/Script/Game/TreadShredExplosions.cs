using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class TreadShredExplosions
{
    private const string ParticleShaderName = "TreadShred/FireParticle";
    private const int MaxTankPool = 10;
    private const int MaxGroundPool = 8;
    private const int MaxMuzzlePool = 16;
    private const int MaxImpactPool = 20;
    private const float TankExplosionDuration = 4.9f;
    private const float GroundBurstDuration = 2.6f;
    private const float GroundBurstScale = 0.9f;
    private const int SoilSystems = 2;
    private const float MuzzleBlastDuration = 0.55f;
    private const float ImpactSparksDuration = 0.45f;

    private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
    private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
    private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
    private static readonly Quaternion UpwardCone = Quaternion.Euler(-90f, 0f, 0f);

    private static readonly Stack<PooledRig> TankPool = new Stack<PooledRig>();
    private static readonly Stack<PooledRig> GroundPool = new Stack<PooledRig>();
    private static readonly Stack<PooledRig> MuzzlePool = new Stack<PooledRig>();
    private static readonly Stack<PooledRig> ImpactPool = new Stack<PooledRig>();
    private static readonly List<ActiveRig> Active = new List<ActiveRig>();

    private static Color soilTint = Color.gray;
    private static ExplosionPoolHost host;
    private static bool hooksRegistered;
    private static Shader cachedShader;
    private static Texture2D flashTexture;
    private static Texture2D flameTexture;
    private static Texture2D smokeTexture;
    private static Texture2D ringTexture;
    private static Texture2D sparkTexture;
    private static Material additiveFlashMaterial;
    private static Material additiveRingMaterial;
    private static Material additiveFlameMaterial;
    private static Material additiveSparkMaterial;
    private static Material alphaFireballMaterial;
    private static Material alphaSmokeMaterial;
    private static Material alphaDirtMaterial;

    private enum RigKind
    {
        Tank,
        Ground,
        Muzzle,
        Impact
    }

    private sealed class PooledRig
    {
        public readonly RigKind Kind;
        public readonly GameObject Root;
        public readonly Transform Transform;
        public readonly ParticleSystem[] Systems;

        public PooledRig(RigKind kind, GameObject root, ParticleSystem[] systems)
        {
            Kind = kind;
            Root = root;
            Transform = root.transform;
            Systems = systems;
        }
    }

    private struct ActiveRig
    {
        public PooledRig Rig;
        public float Remaining;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        Application.quitting -= DisposeSharedAssets;
        TankPool.Clear();
        GroundPool.Clear();
        MuzzlePool.Clear();
        ImpactPool.Clear();
        Active.Clear();
        host = null;
        hooksRegistered = false;
        cachedShader = null;
        flashTexture = null;
        flameTexture = null;
        smokeTexture = null;
        ringTexture = null;
        sparkTexture = null;
        additiveFlashMaterial = null;
        additiveRingMaterial = null;
        additiveFlameMaterial = null;
        additiveSparkMaterial = null;
        alphaFireballMaterial = null;
        alphaSmokeMaterial = null;
        alphaDirtMaterial = null;
    }

    public static void Prewarm()
    {
        EnsureHost();
        EnsureMaterials();
        PrewarmPool(RigKind.Tank, 2);
        PrewarmPool(RigKind.Ground, 2);
        PrewarmPool(RigKind.Muzzle, 2);
        PrewarmPool(RigKind.Impact, 2);
    }

    private static void PrewarmPool(RigKind kind, int targetCount)
    {
        var pool = PoolFor(kind);
        while (pool.Count < targetCount)
        {
            var rig = BuildRig(kind);
            rig.Root.SetActive(false);
            pool.Push(rig);
        }
    }

    public static void PlayTankExplosion(Vector3 center, float size)
    {
        EnsureHost();
        EnsureMaterials();
        var scale = Mathf.Clamp(size / 2.2f, 0.7f, 2.2f);
        var rig = Acquire(RigKind.Tank);
        rig.Transform.SetPositionAndRotation(center, Quaternion.identity);
        rig.Transform.localScale = Vector3.one * scale;
        StartRig(rig, TankExplosionDuration);
    }

    public static void SetSoil(Color tint)
    {
        soilTint = tint;
    }

    public static void PlayGroundBurst(Vector3 point)
    {
        EnsureHost();
        EnsureMaterials();
        var rig = Acquire(RigKind.Ground);
        rig.Transform.SetPositionAndRotation(point, Quaternion.identity);
        rig.Transform.localScale = Vector3.one * GroundBurstScale;
        for (var i = 0; i < SoilSystems; i++)
        {
            var soil = rig.Systems[i].main;
            soil.startColor = soilTint;
        }
        StartRig(rig, GroundBurstDuration);
    }

    public static void PlayMuzzleBlast(Vector3 position, Vector3 forward)
    {
        EnsureHost();
        EnsureMaterials();
        var dir = new Vector3(forward.x, 0f, forward.z);
        if (dir.sqrMagnitude < 0.0001f)
            dir = forward.sqrMagnitude > 0.0001f ? forward : Vector3.forward;
        var rig = Acquire(RigKind.Muzzle);
        rig.Transform.SetPositionAndRotation(position, Quaternion.LookRotation(dir.normalized, Vector3.up));
        rig.Transform.localScale = Vector3.one;
        StartRig(rig, MuzzleBlastDuration);
    }

    public static void PlayImpactSparks(Vector3 position, Vector3 normal)
    {
        EnsureHost();
        EnsureMaterials();
        var dir = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up;
        var lifted = (dir + Vector3.up * 0.35f).normalized;
        var upRef = Mathf.Abs(Vector3.Dot(lifted, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up;
        var rig = Acquire(RigKind.Impact);
        rig.Transform.SetPositionAndRotation(position, Quaternion.LookRotation(lifted, upRef));
        rig.Transform.localScale = Vector3.one;
        StartRig(rig, ImpactSparksDuration);
    }

    internal static void MoveActive(Vector3 offset)
    {
        for (var i = 0; i < Active.Count; i++)
            Active[i].Rig.Transform.position += offset;
    }

    internal static void AdvanceActive(float seconds)
    {
        for (var i = 0; i < Active.Count; i++)
        {
            var systems = Active[i].Rig.Systems;
            for (var s = 0; s < systems.Length; s++)
                systems[s].Simulate(seconds, false, false, false);
        }
    }

    internal static void ReleaseActive()
    {
        for (var i = 0; i < Active.Count; i++)
            Release(Active[i].Rig);
        Active.Clear();
    }

    private static void StartRig(PooledRig rig, float duration)
    {
        rig.Root.SetActive(true);
        var systems = rig.Systems;
        for (var i = 0; i < systems.Length; i++)
        {
            var ps = systems[i];
            if (ps == null)
                continue;
            ps.Clear(false);
            ps.Play(false);
        }
        Active.Add(new ActiveRig { Rig = rig, Remaining = duration });
    }

    private static PooledRig Acquire(RigKind kind)
    {
        var pool = PoolFor(kind);
        while (pool.Count > 0)
        {
            var existing = pool.Pop();
            if (existing.Root != null)
                return existing;
        }
        return BuildRig(kind);
    }

    private static PooledRig BuildRig(RigKind kind)
    {
        switch (kind)
        {
            case RigKind.Tank:
                return BuildTankRig();
            case RigKind.Ground:
                return BuildGroundRig();
            case RigKind.Muzzle:
                return BuildMuzzleRig();
            default:
                return BuildImpactRig();
        }
    }

    private static void Release(PooledRig rig)
    {
        if (rig == null || rig.Root == null)
            return;
        var systems = rig.Systems;
        for (var i = 0; i < systems.Length; i++)
        {
            if (systems[i] != null)
                systems[i].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        var pool = PoolFor(rig.Kind);
        var cap = CapFor(rig.Kind);
        if (pool.Count >= cap)
        {
            Object.Destroy(rig.Root);
            return;
        }
        rig.Root.SetActive(false);
        pool.Push(rig);
    }

    private static Stack<PooledRig> PoolFor(RigKind kind)
    {
        switch (kind)
        {
            case RigKind.Tank:
                return TankPool;
            case RigKind.Ground:
                return GroundPool;
            case RigKind.Muzzle:
                return MuzzlePool;
            default:
                return ImpactPool;
        }
    }

    private static int CapFor(RigKind kind)
    {
        switch (kind)
        {
            case RigKind.Tank:
                return MaxTankPool;
            case RigKind.Ground:
                return MaxGroundPool;
            case RigKind.Muzzle:
                return MaxMuzzlePool;
            default:
                return MaxImpactPool;
        }
    }

    private static void EnsureHost()
    {
        if (!hooksRegistered)
        {
            hooksRegistered = true;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            Application.quitting += DisposeSharedAssets;
        }
        if (host == null)
            host = new GameObject("Tread Shred Explosion Pool").AddComponent<ExplosionPoolHost>();
    }

    private static void OnSceneUnloaded(Scene _)
    {
        Active.Clear();
        TankPool.Clear();
        GroundPool.Clear();
        MuzzlePool.Clear();
        ImpactPool.Clear();
        host = null;
    }

    private static void DisposeSharedAssets()
    {
        DestroyAsset(ref additiveFlashMaterial);
        DestroyAsset(ref additiveRingMaterial);
        DestroyAsset(ref additiveFlameMaterial);
        DestroyAsset(ref additiveSparkMaterial);
        DestroyAsset(ref alphaFireballMaterial);
        DestroyAsset(ref alphaSmokeMaterial);
        DestroyAsset(ref alphaDirtMaterial);
        DestroyAsset(ref flashTexture);
        DestroyAsset(ref flameTexture);
        DestroyAsset(ref smokeTexture);
        DestroyAsset(ref ringTexture);
        DestroyAsset(ref sparkTexture);
        cachedShader = null;
    }

    private static void DestroyAsset<T>(ref T asset) where T : Object
    {
        if (asset == null)
            return;
        Object.Destroy(asset);
        asset = null;
    }

    private static void EnsureMaterials()
    {
        if (cachedShader == null)
            cachedShader = TreadShredShaders.Load(
                ParticleShaderName,
                "Shaders/TreadShredFireParticle",
                "Particles/Standard Unlit",
                "Legacy Shaders/Particles/Alpha Blended",
                "Sprites/Default");

        if (flashTexture == null)
            flashTexture = GenerateFlashTexture();
        if (flameTexture == null)
            flameTexture = GenerateFlameTexture();
        if (smokeTexture == null)
            smokeTexture = GenerateSmokeTexture();
        if (ringTexture == null)
            ringTexture = GenerateRingTexture();
        if (sparkTexture == null)
            sparkTexture = GenerateSparkTexture();

        if (additiveFlashMaterial == null)
            additiveFlashMaterial = CreateParticleMaterial(flashTexture, additive: true, intensity: 1.7f);
        if (additiveRingMaterial == null)
            additiveRingMaterial = CreateParticleMaterial(ringTexture, additive: true, intensity: 1.5f);
        if (additiveFlameMaterial == null)
            additiveFlameMaterial = CreateParticleMaterial(flameTexture, additive: true, intensity: 1.4f);
        if (additiveSparkMaterial == null)
            additiveSparkMaterial = CreateParticleMaterial(sparkTexture, additive: true, intensity: 1.8f);
        if (alphaFireballMaterial == null)
            alphaFireballMaterial = CreateParticleMaterial(flameTexture, additive: false, intensity: 1.05f);
        if (alphaSmokeMaterial == null)
            alphaSmokeMaterial = CreateParticleMaterial(smokeTexture, additive: false, intensity: 1.0f);
        if (alphaDirtMaterial == null)
            alphaDirtMaterial = CreateParticleMaterial(smokeTexture, additive: false, intensity: 0.95f);
    }

    private static Material CreateParticleMaterial(Texture2D texture, bool additive, float intensity)
    {
        var material = new Material(cachedShader)
        {
            mainTexture = texture,
            color = Color.white
        };
        if (material.HasProperty(SrcBlendId))
            material.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
        if (material.HasProperty(DstBlendId))
            material.SetFloat(DstBlendId, (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        if (material.HasProperty(IntensityId))
            material.SetFloat(IntensityId, intensity);
        return material;
    }

    private static PooledRig BuildTankRig()
    {
        var root = new GameObject("Tread Shred Tank Explosion");
        var parent = root.transform;
        var systems = new ParticleSystem[9];

        systems[0] = BuildCoreFlash(parent);
        systems[1] = BuildGroundShockwave(parent);
        systems[2] = BuildDirtKickup(parent);
        systems[3] = BuildOuterFireball(parent);
        systems[4] = BuildInnerFireCore(parent);
        systems[5] = BuildCookOffJets(parent);
        systems[6] = BuildCookOffFlares(parent);
        systems[7] = BuildLiveFlameTongues(parent);
        systems[8] = BuildDieselSmokeColumn(parent);

        return new PooledRig(RigKind.Tank, root, systems);
    }

    private static PooledRig BuildGroundRig()
    {
        var root = new GameObject("Tread Shred Ground Burst");
        var parent = root.transform;
        var systems = new ParticleSystem[6];

        systems[0] = BuildSoilFountain(parent);
        systems[1] = BuildDustSkirt(parent);
        systems[2] = BuildEmberStreaks(parent);
        systems[3] = BuildCoreFlash(parent);
        systems[4] = BuildOuterFireball(parent);
        systems[5] = BuildBurstSmoke(parent);
        var flash = systems[3].main;
        flash.startSize = new ParticleSystem.MinMaxCurve(2.2f, 3f);
        var fire = systems[4].colorOverLifetime;
        fire.color = MakeGradient(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.94f, 0.72f), 0f),
                new GradientColorKey(new Color(1f, 0.55f, 0.12f), 0.24f),
                new GradientColorKey(new Color(0.50f, 0.17f, 0.05f), 0.46f),
                new GradientColorKey(new Color(0.10f, 0.08f, 0.07f), 0.66f),
                new GradientColorKey(new Color(0.09f, 0.08f, 0.08f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.95f, 0f),
                new GradientAlphaKey(0.85f, 0.45f),
                new GradientAlphaKey(0.5f, 0.7f),
                new GradientAlphaKey(0f, 1f)
            });

        return new PooledRig(RigKind.Ground, root, systems);
    }

    private static PooledRig BuildMuzzleRig()
    {
        var root = new GameObject("Tread Shred Muzzle Blast");
        var parent = root.transform;
        var systems = new ParticleSystem[3];

        systems[0] = BuildMuzzleFlameCone(parent);
        systems[1] = BuildMuzzleFlashCore(parent);
        systems[2] = BuildMuzzleSmoke(parent);

        return new PooledRig(RigKind.Muzzle, root, systems);
    }

    private static PooledRig BuildImpactRig()
    {
        var root = new GameObject("Tread Shred Impact Sparks");
        var parent = root.transform;
        var systems = new ParticleSystem[3];

        systems[0] = BuildImpactSparkBurst(parent);
        systems[1] = BuildImpactMiniFlash(parent);
        systems[2] = BuildImpactDustPuff(parent);

        return new PooledRig(RigKind.Impact, root, systems);
    }

    private static ParticleSystem CreateEmitter(Transform parent, string name, Vector3 localPos, Quaternion localRot,
        Material material, ParticleSystemRenderMode renderMode, float sortingFudge, int maxParticles)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = maxParticles;
        main.stopAction = ParticleSystemStopAction.None;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = renderMode;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sortingFudge = sortingFudge;

        return ps;
    }

    private static ParticleSystem BuildCoreFlash(Transform parent)
    {
        var ps = CreateEmitter(parent, "CoreFlash", new Vector3(0f, 0.45f, 0f), Quaternion.identity,
            additiveFlashMaterial, ParticleSystemRenderMode.Billboard, -6f, 6);

        var main = ps.main;
        main.duration = 0.2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.10f, 0.16f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(3.4f, 4.8f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)3) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.25f;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.45f),
            new Keyframe(0.28f, 1.18f),
            new Keyframe(1f, 0.05f)));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = MakeGradient(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.99f, 0.94f), 0f),
                new GradientColorKey(new Color(1f, 0.72f, 0.22f), 0.45f),
                new GradientColorKey(new Color(1f, 0.30f, 0.02f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.85f, 0.4f),
                new GradientAlphaKey(0f, 1f)
            });

        return ps;
    }

    private static ParticleSystem BuildGroundShockwave(Transform parent)
    {
        var ps = CreateEmitter(parent, "GroundShockwave", new Vector3(0f, 0.16f, 0f), Quaternion.identity,
            additiveRingMaterial, ParticleSystemRenderMode.HorizontalBillboard, -4f, 4);

        var main = ps.main;
        main.duration = 0.35f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.30f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(5.2f, 6.6f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0f, (short)1),
            new ParticleSystem.Burst(0.05f, (short)1)
        });

        var shape = ps.shape;
        shape.enabled = false;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.14f),
            new Keyframe(0.35f, 0.72f),
            new Keyframe(1f, 1.05f)));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = MakeGradient(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.94f, 0.70f), 0f),
                new GradientColorKey(new Color(1f, 0.46f, 0.06f), 0.45f),
                new GradientColorKey(new Color(0.75f, 0.14f, 0.02f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.95f, 0f),
                new GradientAlphaKey(0.55f, 0.55f),
                new GradientAlphaKey(0f, 1f)
            });

        return ps;
    }

    private static ParticleSystem BuildDirtKickup(Transform parent)
    {
        var ps = CreateEmitter(parent, "DirtKickup", new Vector3(0f, 0.12f, 0f), UpwardCone,
            alphaDirtMaterial, ParticleSystemRenderMode.Billboard, 3f, 20);

        var main = ps.main;
        main.duration = 0.25f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(5.5f, 11.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.42f, 0.92f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 2.2f;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)14) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 44f;
        shape.radius = 0.7f;

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-3f, 3f);

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.65f),
            new Keyframe(0.5f, 1.15f),
            new Keyframe(1f, 1.45f)));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = MakeGradient(
            new[]
            {
                new GradientColorKey(new Color(0.20f, 0.15f, 0.11f), 0f),
                new GradientColorKey(new Color(0.11f, 0.09f, 0.08f), 0.65f),
                new GradientColorKey(new Color(0.08f, 0.07f, 0.07f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.88f, 0f),
                new GradientAlphaKey(0.60f, 0.55f),
                new GradientAlphaKey(0f, 1f)
            });

        return ps;
    }

    private static ParticleSystem BuildSoilFountain(Transform parent)
    {
        var ps = CreateEmitter(parent, "SoilFountain", new Vector3(0f, 0.1f, 0f), UpwardCone,
            alphaDirtMaterial, ParticleSystemRenderMode.Billboard, 0f, 32);

        var main = ps.main;
        main.duration = 0.2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.15f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 14f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.1f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 2f;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)30) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 14f;
        shape.radius = 0.45f;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.5f),
            new Keyframe(1f, 1.6f)));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = MakeGradient(
            new[]
            {
                new GradientColorKey(new Color(0.82f, 0.82f, 0.82f), 0f),
                new GradientColorKey(new Color(0.52f, 0.52f, 0.52f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.9f, 0.55f),
                new GradientAlphaKey(0f, 1f)
            });

        return ps;
    }

    private static ParticleSystem BuildDustSkirt(Transform parent)
    {
        var ps = CreateEmitter(parent, "DustSkirt", new Vector3(0f, 0.3f, 0f), UpwardCone,
            alphaDirtMaterial, ParticleSystemRenderMode.Billboard, 2f, 22);

        var main = ps.main;
        main.duration = 0.2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0.02f, (short)18) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.5f;

        var limitVel = ps.limitVelocityOverLifetime;
        limitVel.enabled = true;
        limitVel.limit = 0.5f;
        limitVel.dampen = 0.16f;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.5f),
            new Keyframe(0.4f, 1.3f),
            new Keyframe(1f, 1.9f)));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = MakeGradient(
            new[]
            {
                new GradientColorKey(new Color(0.78f, 0.78f, 0.78f), 0f),
                new GradientColorKey(new Color(0.6f, 0.6f, 0.6f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.7f, 0f),
                new GradientAlphaKey(0.4f, 0.4f),
                new GradientAlphaKey(0f, 1f)
            });

        return ps;
    }

    private static ParticleSystem BuildEmberStreaks(Transform parent)
    {
        var ps = CreateEmitter(parent, "EmberStreaks", new Vector3(0f, 0.2f, 0f), UpwardCone,
            additiveSparkMaterial, ParticleSystemRenderMode.Stretch, -5f, 30);

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.velocityScale = 0.07f;
        renderer.lengthScale = 1.6f;

        var main = ps.main;
        main.duration = 0.2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 14f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.17f);
        main.gravityModifier = 2.2f;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)28) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 50f;
        shape.radius = 0.4f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = MakeGradient(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.92f, 0.7f), 0f),
                new GradientColorKey(new Color(1f, 0.5f, 0.1f), 0.4f),
                new GradientColorKey(new Color(0.6f, 0.12f, 0.02f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.8f, 0.6f),
                new GradientAlphaKey(0f, 1f)
            });

        return ps;
    }

    private static ParticleSystem BuildBurstSmoke(Transform parent)
    {
        var ps = CreateEmitter(parent, "BurstSmoke", new Vector3(0f, 0.5f, 0f), UpwardCone,
            alphaSmokeMaterial, ParticleSystemRenderMode.Billboard, 1.5f, 14);

        var main = ps.main;
        main.startDelay = 0.16f;
        main.duration = 0.4f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 1.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.3f, 2.1f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0f, (short)7),
            new ParticleSystem.Burst(0.18f, (short)5)
        });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 30f;
        shape.radius = 0.9f;

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.6f),
            new Keyframe(1f, 1.7f)));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = MakeGradient(
            new[]
            {
                new GradientColorKey(new Color(0.16f, 0.12f, 0.10f), 0f),
                new GradientColorKey(new Color(0.26f, 0.23f, 0.21f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.9f, 0.15f),
                new GradientAlphaKey(0.6f, 0.6f),
                new GradientAlphaKey(0f, 1f)
            });

        return ps;
    }

    private static ParticleSystem BuildOuterFireball(Transform parent)
    {
        var ps = CreateEmitter(parent, "OuterFireball", new Vector3(0f, 0.35f, 0f), Quaternion.identity,
            alphaFireballMaterial, ParticleSystemRenderMode.Billboard, -1f, 24);

        var main = ps.main;
        main.duration = 0.4f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.48f, 0.74f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.6f, 2.7f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0.03f, (short)10),
            new ParticleSystem.Burst(0.13f, (short)8)
        });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.7f;

        var vol = ps.velocityOverLifetime;
        vol.enabled = true;
        vol.space = ParticleSystemSimulationSpace.World;
        vol.x = new ParticleSystem.MinMaxCurve(0f);
        vol.y = new ParticleSystem.MinMaxCurve(1.9f);
        vol.z = new ParticleSystem.MinMaxCurve(0f);

        var limitVel = ps.limitVelocityOverLifetime;
        limitVel.enabled = true;
        limitVel.limit = 1.6f;
        limitVel.dampen = 0.22f;

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-2.4f, 2.4f);

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.42f),
            new Keyframe(0.32f, 1.18f),
            new Keyframe(0.75f, 1.08f),
            new Keyframe(1f, 0.82f)));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = MakeGradient(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.96f, 0.80f), 0f),
                new GradientColorKey(new Color(1f, 0.44f, 0.04f), 0.26f),
                new GradientColorKey(new Color(0.64f, 0.10f, 0.02f), 0.56f),
                new GradientColorKey(new Color(0.08f, 0.07f, 0.07f), 0.80f),
                new GradientColorKey(new Color(0.05f, 0.05f, 0.05f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.96f, 0f),
                new GradientAlphaKey(0.92f, 0.45f),
                new GradientAlphaKey(0.58f, 0.78f),
                new GradientAlphaKey(0f, 1f)
            });

        return ps;
    }

    private static ParticleSystem BuildInnerFireCore(Transform parent)
    {
        var ps = CreateEmitter(parent, "InnerFireCore", new Vector3(0f, 0.42f, 0f), Quaternion.identity,
            additiveFlameMaterial, ParticleSystemRenderMode.Billboard, -3f, 18);

        var main = ps.main;
        main.duration = 0.35f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.50f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.25f, 2.15f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0.02f, (short)8),
            new ParticleSystem.Burst(0.12f, (short)6)
        });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.45f;

        var vol = ps.velocityOverLifetime;
        vol.enabled = true;
        vol.space = ParticleSystemSimulationSpace.World;
        vol.x = new ParticleSystem.MinMaxCurve(0f);
        vol.y = new ParticleSystem.MinMaxCurve(1.4f);
        vol.z = new ParticleSystem.MinMaxCurve(0f);

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-2.8f, 2.8f);

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.5f),
            new Keyframe(0.35f, 1.12f),
            new Keyframe(1f, 0.12f)));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = MakeGradient(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.98f, 0.86f), 0f),
                new GradientColorKey(new Color(1f, 0.54f, 0.06f), 0.42f),
                new GradientColorKey(new Color(0.72f, 0.10f, 0.01f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.84f, 0.48f),
                new GradientAlphaKey(0f, 1f)
            });

        return ps;
    }

    private static ParticleSystem BuildCookOffJets(Transform parent)
    {
        var ps = CreateEmitter(parent, "AmmoCookOffJets", new Vector3(0f, 0.32f, 0f), UpwardCone,
            additiveSparkMaterial, ParticleSystemRenderMode.Stretch, -5f, 32);

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.velocityScale = 0.14f;
        renderer.lengthScale = 2.4f;

        var main = ps.main;
        main.duration = 0.55f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(10f, 18f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.50f);
        main.gravityModifier = 0.65f;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0.16f, (short)14),
            new ParticleSystem.Burst(0.34f, (short)12)
        });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 28f;
        shape.radius = 0.42f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = MakeGradient(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.97f, 0.78f), 0f),
                new GradientColorKey(new Color(1f, 0.48f, 0.04f), 0.45f),
                new GradientColorKey(new Color(0.68f, 0.08f, 0.01f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.9f, 0.5f),
                new GradientAlphaKey(0f, 1f)
            });

        return ps;
    }

    private static ParticleSystem BuildCookOffFlares(Transform parent)
    {
        var ps = CreateEmitter(parent, "AmmoCookOffFlares", new Vector3(0f, 0.42f, 0f), Quaternion.identity,
            additiveFlameMaterial, ParticleSystemRenderMode.Billboard, -4f, 12);

        var main = ps.main;
        main.duration = 0.55f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.20f, 0.34f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.0f, 4.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.1f, 1.85f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0.16f, (short)4),
            new ParticleSystem.Burst(0.34f, (short)4)
        });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.58f;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.45f),
            new Keyframe(0.35f, 1.15f),
            new Keyframe(1f, 0.1f)));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = MakeGradient(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.96f, 0.80f), 0f),
                new GradientColorKey(new Color(1f, 0.46f, 0.05f), 0.5f),
                new GradientColorKey(new Color(0.65f, 0.08f, 0f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.95f, 0f),
                new GradientAlphaKey(0.75f, 0.5f),
                new GradientAlphaKey(0f, 1f)
            });

        return ps;
    }

    private static ParticleSystem BuildLiveFlameTongues(Transform parent)
    {
        var ps = CreateEmitter(parent, "LiveFlameTongues", new Vector3(0f, 0.24f, 0f), UpwardCone,
            additiveFlameMaterial, ParticleSystemRenderMode.Billboard, -2f, 32);

        var main = ps.main;
        main.startDelay = 0.34f;
        main.duration = 2.65f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.36f, 0.66f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 3.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.78f, 1.42f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var emission = ps.emission;
        emission.rateOverTime = new ParticleSystem.MinMaxCurve(14f, new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(0.58f, 0.85f),
            new Keyframe(0.85f, 0.35f),
            new Keyframe(1f, 0f)));
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)5) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 18f;
        shape.radius = 0.68f;

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.55f;
        noise.frequency = 2.1f;
        noise.scrollSpeed = 1.4f;
        noise.quality = ParticleSystemNoiseQuality.Low;
        noise.damping = true;

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-1.8f, 1.8f);

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.58f),
            new Keyframe(0.28f, 1.05f),
            new Keyframe(1f, 0.14f)));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = MakeGradient(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.84f, 0.32f), 0f),
                new GradientColorKey(new Color(1f, 0.38f, 0.03f), 0.45f),
                new GradientColorKey(new Color(0.58f, 0.06f, 0.01f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.92f, 0.14f),
                new GradientAlphaKey(0.75f, 0.62f),
                new GradientAlphaKey(0f, 1f)
            });

        return ps;
    }

    private static ParticleSystem BuildDieselSmokeColumn(Transform parent)
    {
        var ps = CreateEmitter(parent, "DieselSmokeColumn", new Vector3(0f, 0.38f, 0f), UpwardCone,
            alphaSmokeMaterial, ParticleSystemRenderMode.Billboard, 1.5f, 36);

        var main = ps.main;
        main.startDelay = 0.30f;
        main.duration = 2.90f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.10f, 1.52f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.9f, 3.3f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.05f, 1.72f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var emission = ps.emission;
        emission.rateOverTime = new ParticleSystem.MinMaxCurve(10f, new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(0.65f, 0.85f),
            new Keyframe(0.90f, 0.30f),
            new Keyframe(1f, 0f)));
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)4) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 16f;
        shape.radius = 0.68f;

        var vol = ps.velocityOverLifetime;
        vol.enabled = true;
        vol.space = ParticleSystemSimulationSpace.World;
        vol.x = new ParticleSystem.MinMaxCurve(0.65f);
        vol.y = new ParticleSystem.MinMaxCurve(0.55f);
        vol.z = new ParticleSystem.MinMaxCurve(0.35f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.65f;
        noise.frequency = 0.85f;
        noise.scrollSpeed = 0.45f;
        noise.quality = ParticleSystemNoiseQuality.Low;
        noise.damping = true;

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.9f, 0.9f);

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.55f),
            new Keyframe(0.45f, 1.25f),
            new Keyframe(1f, 1.92f)));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = MakeGradient(
            new[]
            {
                new GradientColorKey(new Color(0.18f, 0.11f, 0.08f), 0f),
                new GradientColorKey(new Color(0.06f, 0.055f, 0.055f), 0.22f),
                new GradientColorKey(new Color(0.09f, 0.085f, 0.085f), 0.62f),
                new GradientColorKey(new Color(0.14f, 0.14f, 0.14f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.78f, 0.18f),
                new GradientAlphaKey(0.60f, 0.58f),
                new GradientAlphaKey(0f, 1f)
            });

        return ps;
    }

    private static ParticleSystem BuildMuzzleFlameCone(Transform parent)
    {
        var ps = CreateEmitter(parent, "MuzzleFlameCone", Vector3.zero, Quaternion.identity,
            additiveFlameMaterial, ParticleSystemRenderMode.Stretch, -4f, 10);

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.velocityScale = 0.08f;
        renderer.lengthScale = 1.65f;

        var main = ps.main;
        main.duration = 0.15f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.07f, 0.13f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(6.5f, 11.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.54f);

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)7) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 17f;
        shape.radius = 0.06f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = MakeGradient(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.97f, 0.82f), 0f),
                new GradientColorKey(new Color(1f, 0.50f, 0.07f), 0.45f),
                new GradientColorKey(new Color(0.80f, 0.16f, 0.01f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.82f, 0.5f),
                new GradientAlphaKey(0f, 1f)
            });

        return ps;
    }

    private static ParticleSystem BuildMuzzleFlashCore(Transform parent)
    {
        var ps = CreateEmitter(parent, "MuzzleFlashCore", new Vector3(0f, 0f, 0.18f), Quaternion.identity,
            additiveFlashMaterial, ParticleSystemRenderMode.Billboard, -5f, 4);

        var main = ps.main;
        main.duration = 0.12f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.06f, 0.09f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.90f, 1.35f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)2) });

        var shape = ps.shape;
        shape.enabled = false;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.55f),
            new Keyframe(0.3f, 1.15f),
            new Keyframe(1f, 0.05f)));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = MakeGradient(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.96f, 0.80f), 0f),
                new GradientColorKey(new Color(1f, 0.56f, 0.10f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.95f, 0f),
                new GradientAlphaKey(0f, 1f)
            });

        return ps;
    }

    private static ParticleSystem BuildMuzzleSmoke(Transform parent)
    {
        var ps = CreateEmitter(parent, "MuzzleGunsmoke", new Vector3(0f, 0f, 0.12f), Quaternion.identity,
            alphaSmokeMaterial, ParticleSystemRenderMode.Billboard, 1f, 10);

        var main = ps.main;
        main.duration = 0.2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.46f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.40f, 0.72f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0.02f, (short)6) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 32f;
        shape.radius = 0.08f;

        var limitVel = ps.limitVelocityOverLifetime;
        limitVel.enabled = true;
        limitVel.limit = 0.7f;
        limitVel.dampen = 0.28f;

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-2f, 2f);

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.48f),
            new Keyframe(0.5f, 1.25f),
            new Keyframe(1f, 1.75f)));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = MakeGradient(
            new[]
            {
                new GradientColorKey(new Color(0.66f, 0.60f, 0.52f), 0f),
                new GradientColorKey(new Color(0.36f, 0.35f, 0.34f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.54f, 0f),
                new GradientAlphaKey(0.32f, 0.45f),
                new GradientAlphaKey(0f, 1f)
            });

        return ps;
    }

    private static ParticleSystem BuildImpactSparkBurst(Transform parent)
    {
        var ps = CreateEmitter(parent, "ImpactSparkBurst", Vector3.zero, Quaternion.identity,
            additiveSparkMaterial, ParticleSystemRenderMode.Stretch, -5f, 16);

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.velocityScale = 0.09f;
        renderer.lengthScale = 2.1f;

        var main = ps.main;
        main.duration = 0.15f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.32f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(6.5f, 13.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.22f);
        main.gravityModifier = 1.9f;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)12) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 52f;
        shape.radius = 0.05f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = MakeGradient(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.98f, 0.92f), 0f),
                new GradientColorKey(new Color(1f, 0.66f, 0.14f), 0.45f),
                new GradientColorKey(new Color(0.75f, 0.14f, 0.02f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.88f, 0.55f),
                new GradientAlphaKey(0f, 1f)
            });

        return ps;
    }

    private static ParticleSystem BuildImpactMiniFlash(Transform parent)
    {
        var ps = CreateEmitter(parent, "ImpactMiniFlash", Vector3.zero, Quaternion.identity,
            additiveFlashMaterial, ParticleSystemRenderMode.Billboard, -6f, 4);

        var main = ps.main;
        main.duration = 0.12f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.06f, 0.10f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.75f, 1.15f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)2) });

        var shape = ps.shape;
        shape.enabled = false;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.5f),
            new Keyframe(0.32f, 1.1f),
            new Keyframe(1f, 0.05f)));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = MakeGradient(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.96f, 0.82f), 0f),
                new GradientColorKey(new Color(1f, 0.46f, 0.06f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0f, 1f)
            });

        return ps;
    }

    private static ParticleSystem BuildImpactDustPuff(Transform parent)
    {
        var ps = CreateEmitter(parent, "ImpactDustPuff", Vector3.zero, Quaternion.identity,
            alphaSmokeMaterial, ParticleSystemRenderMode.Billboard, 1f, 6);

        var main = ps.main;
        main.duration = 0.15f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.38f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.56f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0.01f, (short)3) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 45f;
        shape.radius = 0.05f;

        var limitVel = ps.limitVelocityOverLifetime;
        limitVel.enabled = true;
        limitVel.limit = 0.5f;
        limitVel.dampen = 0.25f;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.55f),
            new Keyframe(1f, 1.4f)));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = MakeGradient(
            new[]
            {
                new GradientColorKey(new Color(0.38f, 0.32f, 0.26f), 0f),
                new GradientColorKey(new Color(0.20f, 0.18f, 0.16f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.48f, 0f),
                new GradientAlphaKey(0f, 1f)
            });

        return ps;
    }

    private static ParticleSystem.MinMaxGradient MakeGradient(GradientColorKey[] colors, GradientAlphaKey[] alphas)
    {
        var gradient = new Gradient();
        gradient.SetKeys(colors, alphas);
        return new ParticleSystem.MinMaxGradient(gradient);
    }

    private static Texture2D GenerateFlashTexture()
    {
        const int size = 128;
        var tex = CreateTexture(size, "TreadShredFlashTex");
        var pixels = new Color32[size * size];
        var half = size * 0.5f;
        for (var y = 0; y < size; y++)
        {
            var ny = (y + 0.5f - half) / half;
            for (var x = 0; x < size; x++)
            {
                var nx = (x + 0.5f - half) / half;
                var r = Mathf.Sqrt(nx * nx + ny * ny);
                var angle = Mathf.Atan2(ny, nx);
                var rays = 0.86f + 0.14f * Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 3f)), 4f);
                var core = Mathf.Pow(Mathf.Clamp01(1f - r), 2.1f);
                var hot = Mathf.Pow(Mathf.Clamp01(1f - r * 1.45f), 2.5f);
                var alpha = Mathf.Clamp01((core * rays * 0.85f + hot * 0.55f) * SmoothEdge(r, 0.96f));
                var lum = (byte)Mathf.Clamp(Mathf.RoundToInt(255f * Mathf.Clamp01(0.85f + hot * 0.15f)), 0, 255);
                pixels[y * size + x] = new Color32(lum, lum, lum, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static Texture2D GenerateFlameTexture()
    {
        const int size = 128;
        var tex = CreateTexture(size, "TreadShredFlameTex");
        var pixels = new Color32[size * size];
        var half = size * 0.5f;
        for (var y = 0; y < size; y++)
        {
            var ny = (y + 0.5f - half) / half;
            for (var x = 0; x < size; x++)
            {
                var nx = (x + 0.5f - half) / half;
                var r = Mathf.Sqrt(nx * nx + ny * ny);
                var n = Fbm(nx * 2.4f + 4.1f, ny * 2.4f + 7.3f, 4);
                var warpedR = r + (n - 0.5f) * 0.42f;
                var body = Mathf.Pow(Mathf.Clamp01(1f - warpedR), 1.45f);
                var edge = SmoothEdge(r, 0.96f);
                var alpha = Mathf.Clamp01(body * edge * (0.72f + 0.52f * n));
                var shade = Mathf.Clamp01(0.68f + 0.32f * n + 0.22f * Mathf.Clamp01(1f - r * 1.25f));
                var b = (byte)Mathf.RoundToInt(shade * 255f);
                pixels[y * size + x] = new Color32(b, b, b, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static Texture2D GenerateSmokeTexture()
    {
        const int size = 128;
        var tex = CreateTexture(size, "TreadShredSmokeTex");
        var pixels = new Color32[size * size];
        var half = size * 0.5f;
        for (var y = 0; y < size; y++)
        {
            var ny = (y + 0.5f - half) / half;
            for (var x = 0; x < size; x++)
            {
                var nx = (x + 0.5f - half) / half;
                var r = Mathf.Sqrt(nx * nx + ny * ny);
                var n = Fbm(nx * 2.0f + 11.7f, ny * 2.0f + 2.9f, 4);
                var warpedR = r + (n - 0.5f) * 0.34f;
                var cloud = Mathf.Pow(Mathf.Clamp01(1f - warpedR), 1.3f);
                var edge = SmoothEdge(r, 0.97f);
                var alpha = Mathf.Clamp01(cloud * edge * (0.65f + 0.50f * n));
                var shade = Mathf.Clamp01(0.76f + 0.20f * n + 0.08f * ny);
                var b = (byte)Mathf.RoundToInt(shade * 255f);
                pixels[y * size + x] = new Color32(b, b, b, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static Texture2D GenerateRingTexture()
    {
        const int size = 128;
        var tex = CreateTexture(size, "TreadShredRingTex");
        var pixels = new Color32[size * size];
        var half = size * 0.5f;
        for (var y = 0; y < size; y++)
        {
            var ny = (y + 0.5f - half) / half;
            for (var x = 0; x < size; x++)
            {
                var nx = (x + 0.5f - half) / half;
                var r = Mathf.Sqrt(nx * nx + ny * ny);
                var n = Fbm(nx * 3.2f + 19.3f, ny * 3.2f + 5.7f, 3);
                var target = 0.80f + (n - 0.5f) * 0.08f;
                var dist = Mathf.Abs(r - target);
                var width = r < target ? 0.24f : 0.11f;
                var band = Mathf.Pow(Mathf.Clamp01(1f - dist / width), 1.7f);
                var alpha = Mathf.Clamp01(band * SmoothEdge(r, 0.97f) * (0.78f + 0.32f * n));
                var b = (byte)Mathf.RoundToInt(Mathf.Clamp01(0.85f + 0.15f * n) * 255f);
                pixels[y * size + x] = new Color32(b, b, b, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static Texture2D GenerateSparkTexture()
    {
        const int size = 64;
        var tex = CreateTexture(size, "TreadShredSparkTex");
        var pixels = new Color32[size * size];
        var half = size * 0.5f;
        for (var y = 0; y < size; y++)
        {
            var ny = (y + 0.5f - half) / half;
            for (var x = 0; x < size; x++)
            {
                var nx = (x + 0.5f - half) / half;
                var r = Mathf.Sqrt(nx * nx * 2.4f + ny * ny);
                var core = Mathf.Pow(Mathf.Clamp01(1f - r), 2.0f);
                var alpha = Mathf.Clamp01(core * SmoothEdge(Mathf.Max(Mathf.Abs(nx), Mathf.Abs(ny)), 0.95f));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static Texture2D CreateTexture(int size, string name) =>
        new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

    private static float SmoothEdge(float value, float maxRadius)
    {
        var t = Mathf.Clamp01((maxRadius - value) / 0.18f);
        return t * t * (3f - 2f * t);
    }

    private static float Fbm(float x, float y, int octaves)
    {
        var sum = 0f;
        var amplitude = 0.5f;
        var frequency = 1f;
        var norm = 0f;
        for (var i = 0; i < octaves; i++)
        {
            sum += ValueNoise(x * frequency, y * frequency) * amplitude;
            norm += amplitude;
            frequency *= 2.03f;
            amplitude *= 0.5f;
        }
        return norm > 0f ? sum / norm : 0f;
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
            var h = x * 374761393 + y * 668265263;
            h = (h ^ (h >> 13)) * 1274126177;
            h ^= h >> 16;
            return (h & 0x7fffffff) / 2147483647f;
        }
    }

    private sealed class ExplosionPoolHost : MonoBehaviour
    {
        private void Update()
        {
            var count = Active.Count;
            if (count == 0)
                return;
            var dt = Time.deltaTime;
            for (var i = count - 1; i >= 0; i--)
            {
                var entry = Active[i];
                entry.Remaining -= dt;
                if (entry.Remaining <= 0f || entry.Rig.Root == null)
                {
                    Release(entry.Rig);
                    var last = Active.Count - 1;
                    Active[i] = Active[last];
                    Active.RemoveAt(last);
                }
                else
                {
                    Active[i] = entry;
                }
            }
        }

        private void OnDestroy()
        {
            if (host == this)
            {
                host = null;
                Active.Clear();
                TankPool.Clear();
                GroundPool.Clear();
                MuzzlePool.Clear();
                ImpactPool.Clear();
            }
        }
    }
}
