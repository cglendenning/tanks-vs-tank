using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class TreadShredShellVisuals
{
    private const string TracerShaderName = "TreadShred/Tracer";
    private const string TracerShaderResource = "Shaders/TreadShredTracer";
    private const string SmokeShaderName = "TreadShred/TracerSmoke";
    private const string SmokeShaderResource = "Shaders/TreadShredTracerSmoke";
    private const string SpearChildName = "TreadShredTracerSpear";
    private const string SmokeChildName = "TreadShredTracerVapor";

    private static readonly int IntensityId = Shader.PropertyToID("_Intensity");

    private static bool quitHooked;
    private static readonly Dictionary<int, (Transform Spear, Transform Smoke)> ArcTrailCache = new Dictionary<int, (Transform, Transform)>();
    private static Texture2D tracerSpearTexture;
    private static Texture2D smokeVaporTexture;
    private static Material playerTracerMaterial;
    private static Material enemyTracerMaterial;
    private static Material playerSmokeMaterial;
    private static Material enemySmokeMaterial;
    private static Mesh playerFwdSpearMesh;
    private static Mesh enemyFwdSpearMesh;
    private static Mesh playerUpSpearMesh;
    private static Mesh enemyUpSpearMesh;
    private static Mesh playerFwdSmokeMesh;
    private static Mesh enemyFwdSmokeMesh;
    private static Mesh playerUpSmokeMesh;
    private static Mesh enemyUpSmokeMesh;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Application.quitting -= DisposeAssets;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        quitHooked = false;
        ArcTrailCache.Clear();
        tracerSpearTexture = null;
        smokeVaporTexture = null;
        playerTracerMaterial = null;
        enemyTracerMaterial = null;
        playerSmokeMaterial = null;
        enemySmokeMaterial = null;
        playerFwdSpearMesh = null;
        enemyFwdSpearMesh = null;
        playerUpSpearMesh = null;
        enemyUpSpearMesh = null;
        playerFwdSmokeMesh = null;
        enemyFwdSmokeMesh = null;
        playerUpSmokeMesh = null;
        enemyUpSmokeMesh = null;
    }

    public static void ApplyToShell(GameObject shellRoot)
    {
        if (shellRoot == null)
            return;

        EnsureAssets();

        var childBullets = shellRoot.GetComponentsInChildren<Bullet3>(true);
        if (childBullets.Length > 0 && shellRoot.GetComponent<Bullet3>() == null)
        {
            for (var i = 0; i < childBullets.Length; i++)
                ApplyToProjectile(childBullets[i].gameObject, IsEnemyProjectile(childBullets[i].gameObject), true);
            return;
        }

        ApplyToProjectile(shellRoot, IsEnemyProjectile(shellRoot), shellRoot.GetComponent<Bullet3>() != null);
    }

    private static bool IsEnemyProjectile(GameObject go)
    {
        if (go == null)
            return false;
        if (go.CompareTag("bulletemnemy") || go.CompareTag("bulletorgane") || go.CompareTag("findplayer"))
            return true;
        if (go.CompareTag("bulletplayer") || go.CompareTag("bullet3") || go.CompareTag("findemnemy"))
            return false;
        if (go.GetComponent<EnemyBullet>() != null || go.GetComponent<BulletRed>() != null)
            return true;
        return go.GetComponent<BulletVong>() == null && go.name.IndexOf("Emnemy", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static void ApplyToProjectile(GameObject projectile, bool isEnemy, bool movesAlongUp)
    {
        var existingTrails = projectile.GetComponentsInChildren<TrailRenderer>(true);
        for (var i = 0; i < existingTrails.Length; i++)
        {
            var tr = existingTrails[i];
            if (tr == null)
                continue;
            tr.emitting = false;
            tr.enabled = false;
            tr.Clear();
        }

        var parentScale = projectile.transform.lossyScale;
        var invScale = new Vector3(
            Mathf.Abs(parentScale.x) > 0.001f ? 1f / parentScale.x : 1f,
            Mathf.Abs(parentScale.y) > 0.001f ? 1f / parentScale.y : 1f,
            Mathf.Abs(parentScale.z) > 0.001f ? 1f / parentScale.z : 1f);

        var meshCenterWorld = ResolveVisualCenterWorld(projectile);
        var centerLocal = projectile.transform.InverseTransformPoint(meshCenterWorld);
        var isArcBomb = projectile.GetComponent<BulletVong>() != null || projectile.CompareTag("bulletorgane");
        var tailShiftWorld = isArcBomb
            ? Vector3.zero
            : (movesAlongUp ? new Vector3(0f, -0.18f, 0f) : new Vector3(0f, 0f, -0.18f));
        var tailOffsetLocal = centerLocal + Vector3.Scale(tailShiftWorld, invScale);

        var spearMesh = movesAlongUp
            ? (isEnemy ? enemyUpSpearMesh : playerUpSpearMesh)
            : (isEnemy ? enemyFwdSpearMesh : playerFwdSpearMesh);
        var smokeMesh = movesAlongUp
            ? (isEnemy ? enemyUpSmokeMesh : playerUpSmokeMesh)
            : (isEnemy ? enemyFwdSmokeMesh : playerFwdSmokeMesh);

        var smokeTransform = EnsureMeshChild(
            projectile.transform,
            SmokeChildName,
            tailOffsetLocal,
            invScale,
            smokeMesh,
            isEnemy ? enemySmokeMaterial : playerSmokeMaterial);

        var spearTransform = EnsureMeshChild(
            projectile.transform,
            SpearChildName,
            tailOffsetLocal,
            invScale,
            spearMesh,
            isEnemy ? enemyTracerMaterial : playerTracerMaterial);

        if (isArcBomb)
            ArcTrailCache[projectile.GetInstanceID()] = (spearTransform, smokeTransform);
    }

    public static void AlignArcTrail(GameObject shellRoot, Vector3 localVelocity)
    {
        if (shellRoot == null || localVelocity.sqrMagnitude < 0.0001f)
            return;

        var id = shellRoot.GetInstanceID();
        if (!ArcTrailCache.TryGetValue(id, out var cached) || (cached.Spear == null && cached.Smoke == null))
        {
            Transform spearFound = null;
            Transform smokeFound = null;
            var t = shellRoot.transform;
            var count = t.childCount;
            for (var i = 0; i < count; i++)
            {
                var child = t.GetChild(i);
                if (child.name == SpearChildName)
                    spearFound = child;
                else if (child.name == SmokeChildName)
                    smokeFound = child;
            }
            cached = (spearFound, smokeFound);
            ArcTrailCache[id] = cached;
        }

        var aim = Quaternion.LookRotation(localVelocity.normalized, Vector3.up);
        if (cached.Spear != null)
            cached.Spear.localRotation = aim;
        if (cached.Smoke != null)
            cached.Smoke.localRotation = aim;
    }

    private static void OnSceneUnloaded(Scene _)
    {
        ArcTrailCache.Clear();
    }

    private static Vector3 ResolveVisualCenterWorld(GameObject projectile)
    {
        var renderers = projectile.GetComponentsInChildren<MeshRenderer>(true);
        var hasBounds = false;
        Bounds combined = default;
        for (var i = 0; i < renderers.Length; i++)
        {
            var r = renderers[i];
            if (r == null || !r.enabled)
                continue;
            var childName = r.gameObject.name;
            if (childName == SpearChildName || childName == SmokeChildName)
                continue;
            if (!hasBounds)
            {
                combined = r.bounds;
                hasBounds = true;
            }
            else
            {
                combined.Encapsulate(r.bounds);
            }
        }
        return hasBounds ? combined.center : projectile.transform.position;
    }

    private static Transform EnsureMeshChild(
        Transform parent,
        string name,
        Vector3 localPos,
        Vector3 localScale,
        Mesh mesh,
        Material material)
    {
        var existing = parent.Find(name);
        GameObject obj;
        if (existing == null)
        {
            obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
        }
        else
        {
            obj = existing.gameObject;
        }
        obj.layer = 0;
        obj.transform.localPosition = localPos;
        obj.transform.localRotation = Quaternion.identity;
        obj.transform.localScale = localScale;

        if (!obj.TryGetComponent<MeshFilter>(out var mf))
            mf = obj.AddComponent<MeshFilter>();
        if (!obj.TryGetComponent<MeshRenderer>(out var mr))
            mr = obj.AddComponent<MeshRenderer>();

        mf.sharedMesh = mesh;
        mr.sharedMaterial = material;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return obj.transform;
    }

    private static void EnsureAssets()
    {
        if (playerTracerMaterial != null && enemyTracerMaterial != null && playerFwdSpearMesh != null && tracerSpearTexture != null)
            return;

        if (!quitHooked)
        {
            quitHooked = true;
            Application.quitting += DisposeAssets;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        tracerSpearTexture = BuildTracerSpearTexture();
        smokeVaporTexture = BuildSmokeVaporTexture();

        var tracerShader = TreadShredShaders.Load(
            TracerShaderName,
            TracerShaderResource,
            "Mobile/Particles/Additive",
            "Sprites/Default");
        var smokeShader = TreadShredShaders.Load(
            SmokeShaderName,
            SmokeShaderResource,
            "Sprites/Default");

        playerTracerMaterial = CreateTracerMaterial(tracerShader, "TreadShredPlayerTracerMat", tracerSpearTexture, Color.white, 1.85f);
        enemyTracerMaterial = CreateTracerMaterial(tracerShader, "TreadShredEnemyTracerMat", tracerSpearTexture, Color.white, 1.95f);
        playerSmokeMaterial = CreateTracerMaterial(smokeShader, "TreadShredPlayerSmokeMat", smokeVaporTexture, Color.white, 1.0f);
        enemySmokeMaterial = CreateTracerMaterial(smokeShader, "TreadShredEnemySmokeMat", smokeVaporTexture, Color.white, 1.0f);

        var playerSpearStops = new[]
        {
            new RingStop(0.18f, 0.36f, 0.00f, new Color(1.00f, 1.00f, 0.94f, 1.00f)),
            new RingStop(-0.18f, 0.38f, 0.16f, new Color(0.96f, 0.99f, 0.78f, 0.96f)),
            new RingStop(-0.92f, 0.24f, 0.46f, new Color(0.58f, 0.92f, 0.56f, 0.68f)),
            new RingStop(-1.75f, 0.14f, 0.78f, new Color(0.32f, 0.68f, 0.42f, 0.28f)),
            new RingStop(-2.45f, 0.04f, 1.00f, new Color(0.18f, 0.38f, 0.26f, 0.00f))
        };

        var enemySpearStops = new[]
        {
            new RingStop(0.18f, 0.38f, 0.00f, new Color(1.00f, 0.97f, 0.86f, 1.00f)),
            new RingStop(-0.18f, 0.40f, 0.16f, new Color(1.00f, 0.54f, 0.16f, 0.98f)),
            new RingStop(-0.98f, 0.26f, 0.46f, new Color(0.96f, 0.18f, 0.08f, 0.72f)),
            new RingStop(-1.85f, 0.15f, 0.78f, new Color(0.66f, 0.08f, 0.06f, 0.30f)),
            new RingStop(-2.60f, 0.04f, 1.00f, new Color(0.35f, 0.04f, 0.04f, 0.00f))
        };

        var playerSmokeStops = new[]
        {
            new RingStop(-0.25f, 0.14f, 0.00f, new Color(0.88f, 0.90f, 0.84f, 0.00f)),
            new RingStop(-0.95f, 0.22f, 0.22f, new Color(0.80f, 0.82f, 0.78f, 0.26f)),
            new RingStop(-2.20f, 0.34f, 0.62f, new Color(0.64f, 0.66f, 0.64f, 0.14f)),
            new RingStop(-3.60f, 0.48f, 1.00f, new Color(0.50f, 0.52f, 0.52f, 0.00f))
        };

        var enemySmokeStops = new[]
        {
            new RingStop(-0.25f, 0.14f, 0.00f, new Color(0.84f, 0.54f, 0.38f, 0.00f)),
            new RingStop(-1.00f, 0.24f, 0.22f, new Color(0.62f, 0.44f, 0.38f, 0.28f)),
            new RingStop(-2.30f, 0.36f, 0.62f, new Color(0.42f, 0.36f, 0.36f, 0.15f)),
            new RingStop(-3.75f, 0.50f, 1.00f, new Color(0.30f, 0.28f, 0.30f, 0.00f))
        };

        playerFwdSpearMesh = BuildRibbonMesh("TreadShredPlayerFwdSpear", false, 3, playerSpearStops);
        enemyFwdSpearMesh = BuildRibbonMesh("TreadShredEnemyFwdSpear", false, 3, enemySpearStops);
        playerUpSpearMesh = BuildRibbonMesh("TreadShredPlayerUpSpear", true, 3, playerSpearStops);
        enemyUpSpearMesh = BuildRibbonMesh("TreadShredEnemyUpSpear", true, 3, enemySpearStops);

        playerFwdSmokeMesh = BuildRibbonMesh("TreadShredPlayerFwdSmoke", false, 2, playerSmokeStops);
        enemyFwdSmokeMesh = BuildRibbonMesh("TreadShredEnemyFwdSmoke", false, 2, enemySmokeStops);
        playerUpSmokeMesh = BuildRibbonMesh("TreadShredPlayerUpSmoke", true, 2, playerSmokeStops);
        enemyUpSmokeMesh = BuildRibbonMesh("TreadShredEnemyUpSmoke", true, 2, enemySmokeStops);
    }

    private readonly struct RingStop
    {
        public readonly float AxialOffset;
        public readonly float HalfWidth;
        public readonly float U;
        public readonly Color Color;

        public RingStop(float axialOffset, float halfWidth, float u, Color color)
        {
            AxialOffset = axialOffset;
            HalfWidth = halfWidth;
            U = u;
            Color = color;
        }
    }

    private static Mesh BuildRibbonMesh(string name, bool alongUp, int planeCount, RingStop[] stops)
    {
        var ringCount = stops.Length;
        var vertsPerPlane = ringCount * 2;
        var trisPerPlane = (ringCount - 1) * 6;
        var verts = new Vector3[planeCount * vertsPerPlane];
        var uvs = new Vector2[planeCount * vertsPerPlane];
        var cols = new Color32[planeCount * vertsPerPlane];
        var tris = new int[planeCount * trisPerPlane];

        Vector3 fwd;
        Vector3 orthoA;
        Vector3 orthoB;
        if (alongUp)
        {
            fwd = Vector3.up;
            orthoA = Vector3.right;
            orthoB = Vector3.forward;
        }
        else
        {
            fwd = Vector3.forward;
            orthoA = Vector3.right;
            orthoB = Vector3.up;
        }

        for (var p = 0; p < planeCount; p++)
        {
            var angle = p * Mathf.PI / planeCount;
            var side = orthoA * Mathf.Cos(angle) + orthoB * Mathf.Sin(angle);
            var vBase = p * vertsPerPlane;
            var tBase = p * trisPerPlane;

            for (var r = 0; r < ringCount; r++)
            {
                var stop = stops[r];
                var center = fwd * stop.AxialOffset;
                var c32 = (Color32)stop.Color;
                var vi = vBase + r * 2;

                verts[vi] = center - side * stop.HalfWidth;
                verts[vi + 1] = center + side * stop.HalfWidth;
                uvs[vi] = new Vector2(stop.U, 0f);
                uvs[vi + 1] = new Vector2(stop.U, 1f);
                cols[vi] = c32;
                cols[vi + 1] = c32;

                if (r < ringCount - 1)
                {
                    var ti = tBase + r * 6;
                    tris[ti] = vi;
                    tris[ti + 1] = vi + 2;
                    tris[ti + 2] = vi + 1;
                    tris[ti + 3] = vi + 1;
                    tris[ti + 4] = vi + 2;
                    tris[ti + 5] = vi + 3;
                }
            }
        }

        var mesh = new Mesh
        {
            name = name,
            vertices = verts,
            uv = uvs,
            colors32 = cols,
            triangles = tris,
            hideFlags = HideFlags.HideAndDontSave
        };
        mesh.RecalculateBounds();
        mesh.UploadMeshData(true);
        return mesh;
    }

    private static Material CreateTracerMaterial(Shader shader, string name, Texture2D tex, Color tint, float intensity)
    {
        var mat = new Material(shader)
        {
            name = name,
            mainTexture = tex,
            color = tint,
            hideFlags = HideFlags.HideAndDontSave
        };
        if (mat.HasProperty(IntensityId))
            mat.SetFloat(IntensityId, intensity);
        return mat;
    }

    private static Texture2D BuildTracerSpearTexture()
    {
        const int w = 128;
        const int h = 64;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            name = "TreadShredTracerSpearTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color32[w * h];
        for (var y = 0; y < h; y++)
        {
            var ny = Mathf.Abs((y + 0.5f) / h * 2f - 1f);
            for (var x = 0; x < w; x++)
            {
                var u = (x + 0.5f) / w;
                var headGlow = Mathf.Exp(-((u - 0.12f) * (u - 0.12f) * 75f + ny * ny * 8.5f));
                var coreTight = Mathf.Exp(-ny * ny * Mathf.Lerp(10f, 26f, u)) * Mathf.SmoothStep(0.0f, 0.08f, u) * Mathf.Pow(Mathf.Clamp01(1f - u), 0.72f);
                var halo = Mathf.Pow(Mathf.Clamp01(1f - ny), 2.1f) * Mathf.SmoothStep(0.0f, 0.06f, u) * Mathf.Pow(Mathf.Clamp01(1f - u), 1.05f) * 0.58f;
                var flicker = 0.86f + 0.14f * Mathf.Sin(u * 42f + ny * 5f);
                var alpha = Mathf.Clamp01((headGlow * 1.15f + coreTight + halo) * flicker);
                var hot = Mathf.Clamp01(0.55f + 0.45f * Mathf.Clamp01(headGlow + coreTight));
                pixels[y * w + x] = new Color(hot, hot, hot, alpha);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static Texture2D BuildSmokeVaporTexture()
    {
        const int w = 128;
        const int h = 64;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            name = "TreadShredTracerVaporTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color32[w * h];
        for (var y = 0; y < h; y++)
        {
            var ny = Mathf.Abs((y + 0.5f) / h * 2f - 1f);
            var radial = Mathf.Pow(Mathf.Clamp01(1f - ny), 1.6f);
            for (var x = 0; x < w; x++)
            {
                var u = (x + 0.5f) / w;
                var wisp = 0.66f + 0.34f * Mathf.Sin(u * 23f + ny * 8f) * Mathf.Cos(u * 13f - ny * 6f);
                var fade = Mathf.SmoothStep(0.0f, 0.12f, u) * Mathf.Pow(Mathf.Clamp01(1f - u), 1.1f);
                var alpha = Mathf.Clamp01(radial * fade * wisp);
                pixels[y * w + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static void DisposeAssets()
    {
        DestroyObj(ref tracerSpearTexture);
        DestroyObj(ref smokeVaporTexture);
        DestroyObj(ref playerTracerMaterial);
        DestroyObj(ref enemyTracerMaterial);
        DestroyObj(ref playerSmokeMaterial);
        DestroyObj(ref enemySmokeMaterial);
        DestroyObj(ref playerFwdSpearMesh);
        DestroyObj(ref enemyFwdSpearMesh);
        DestroyObj(ref playerUpSpearMesh);
        DestroyObj(ref enemyUpSpearMesh);
        DestroyObj(ref playerFwdSmokeMesh);
        DestroyObj(ref enemyFwdSmokeMesh);
        DestroyObj(ref playerUpSmokeMesh);
        DestroyObj(ref enemyUpSmokeMesh);
    }

    private static void DestroyObj<T>(ref T obj) where T : Object
    {
        if (obj == null)
            return;
        Object.DestroyImmediate(obj);
        obj = null;
    }
}
