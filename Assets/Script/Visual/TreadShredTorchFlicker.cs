using UnityEngine;
using UnityEngine.Rendering;

public sealed class TreadShredTorchFlicker : MonoBehaviour
{
    [SerializeField] private float intensity = 0.12f;
    [SerializeField] private float speed = 2.1f;

    private static Texture2D sharedFlameTexture;
    private static Texture2D sharedGlowTexture;
    private static Material sharedFlameMaterial;
    private static Material sharedGlowMaterial;
    private static Material sharedEmberMaterial;
    private static Material sharedIronMaterial;
    private static Mesh sharedBrazierMesh;

    private SpriteRenderer spriteRenderer;
    private Light torchLight;
    private Transform flameRoot;
    private Transform haloTransform;
    private Renderer haloRenderer;
    private MaterialPropertyBlock haloBlock;
    private float phase;
    private float baseLightRange = 9.5f;
    private bool isNightLit;

    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        torchLight = GetComponent<Light>();
        phase = Mathf.Abs(Mathf.Sin(transform.position.x * 0.73f + transform.position.z * 1.17f)) * 17.3f;

        if (spriteRenderer != null)
            spriteRenderer.enabled = false;

        isNightLit = TreadShredBattlefieldBackdrop.IsNightScene(gameObject.scene.name);

        BuildBrazierFixture(isNightLit);

        if (!isNightLit)
        {
            if (torchLight != null)
                torchLight.enabled = false;
            enabled = false;
            return;
        }

        BuildNightFlameAssembly();
        ConfigureNightLight();
    }

    private void Update()
    {
        if (!isNightLit || Time.timeScale == 0f)
            return;

        var t = Time.time * (speed * 1.85f) + phase;
        var waveA = Mathf.Sin(t * 1.73f);
        var waveB = Mathf.Sin(t * 3.91f + 0.8f);
        var waveC = Mathf.Sin(t * 7.47f + 2.1f);
        var gust = Mathf.Sin(t * 0.67f + 1.3f);
        var flicker = 0.5f * waveA + 0.32f * waveB + 0.18f * waveC;
        var surge = Mathf.Clamp01(0.55f + flicker * 0.32f + gust * 0.14f);

        if (torchLight != null)
        {
            torchLight.intensity = Mathf.Lerp(1.38f, 2.38f, surge);
            torchLight.range = baseLightRange + flicker * 0.65f;
            torchLight.color = Color.Lerp(
                new Color(1f, 0.36f, 0.06f, 1f),
                new Color(1f, 0.62f, 0.18f, 1f),
                surge);
        }

        if (haloTransform != null)
        {
            var cam = Camera.main;
            if (cam != null)
                haloTransform.rotation = cam.transform.rotation;

            var haloScale = Mathf.Lerp(1.08f, 1.36f, surge);
            haloTransform.localScale = new Vector3(haloScale, haloScale * 1.12f, haloScale);

            if (haloRenderer != null && haloBlock != null)
            {
                var haloColor = Color.Lerp(
                    new Color(1f, 0.42f, 0.08f, 0.34f),
                    new Color(1f, 0.68f, 0.22f, 0.54f),
                    surge);
                haloBlock.SetColor(ColorId, haloColor);
                haloRenderer.SetPropertyBlock(haloBlock);
            }
        }
    }

    private void OnDestroy()
    {
        if (flameRoot != null)
            Destroy(flameRoot.gameObject);
    }

    private void ConfigureNightLight()
    {
        if (torchLight == null)
            torchLight = gameObject.AddComponent<Light>();
        torchLight.enabled = true;
        torchLight.type = LightType.Point;
        torchLight.color = new Color(1f, 0.48f, 0.12f, 1f);
        torchLight.range = baseLightRange;
        torchLight.intensity = 1.9f;
        torchLight.shadows = LightShadows.None;
    }

    private void BuildBrazierFixture(bool lit)
    {
        EnsureSharedResources();
        var rootObj = new GameObject("TorchFixture_" + gameObject.name);
        rootObj.transform.SetParent(transform.parent, true);
        rootObj.transform.position = transform.position + new Vector3(0f, -0.06f, 0f);
        rootObj.transform.rotation = Quaternion.identity;
        rootObj.transform.localScale = Vector3.one;
        flameRoot = rootObj.transform;

        var bowl = new GameObject("BrazierCup");
        bowl.transform.SetParent(flameRoot, false);
        bowl.transform.localPosition = Vector3.zero;
        var mf = bowl.AddComponent<MeshFilter>();
        mf.sharedMesh = sharedBrazierMesh;
        var mr = bowl.AddComponent<MeshRenderer>();
        mr.sharedMaterial = sharedIronMaterial;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;

        if (!lit)
            return;

        var coal = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        coal.name = "EmberBed";
        Destroy(coal.GetComponent<Collider>());
        coal.transform.SetParent(flameRoot, false);
        coal.transform.localPosition = new Vector3(0f, 0.24f, 0f);
        coal.transform.localScale = new Vector3(0.42f, 0.16f, 0.42f);
        var coalMr = coal.GetComponent<MeshRenderer>();
        coalMr.sharedMaterial = sharedEmberMaterial;
        coalMr.shadowCastingMode = ShadowCastingMode.Off;
        coalMr.receiveShadows = false;
    }

    private void BuildNightFlameAssembly()
    {
        EnsureSharedResources();

        var flameObj = new GameObject("FlameTongues");
        flameObj.transform.SetParent(flameRoot, false);
        flameObj.transform.localPosition = new Vector3(0f, 0.28f, 0f);
        var ps = flameObj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.duration = 2f;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.72f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.95f, 1.65f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.46f, 0.72f);
        main.startRotation = new ParticleSystem.MinMaxCurve(-0.22f, 0.22f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 28;
        main.gravityModifier = -0.35f;

        var emission = ps.emission;
        emission.rateOverTime = 24f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 9f;
        shape.radius = 0.14f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.96f, 0.78f), 0f),
                new GradientColorKey(new Color(1f, 0.64f, 0.14f), 0.28f),
                new GradientColorKey(new Color(0.96f, 0.26f, 0.04f), 0.68f),
                new GradientColorKey(new Color(0.45f, 0.06f, 0.01f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.95f, 0.14f),
                new GradientAlphaKey(0.75f, 0.58f),
                new GradientAlphaKey(0f, 1f)
            });
        col.color = grad;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        var sizeCurve = new AnimationCurve(
            new Keyframe(0f, 0.72f),
            new Keyframe(0.24f, 1.0f),
            new Keyframe(0.72f, 0.58f),
            new Keyframe(1f, 0.08f));
        sol.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = new ParticleSystem.MinMaxCurve(0.28f);
        noise.frequency = 1.6f;
        noise.scrollSpeed = 1.4f;
        noise.damping = true;

        var psRenderer = flameObj.GetComponent<ParticleSystemRenderer>();
        psRenderer.renderMode = ParticleSystemRenderMode.Stretch;
        psRenderer.lengthScale = 1.45f;
        psRenderer.velocityScale = 0.12f;
        psRenderer.sharedMaterial = sharedFlameMaterial;
        psRenderer.shadowCastingMode = ShadowCastingMode.Off;
        psRenderer.receiveShadows = false;
        ps.Play();

        var emberObj = new GameObject("RisingEmbers");
        emberObj.transform.SetParent(flameRoot, false);
        emberObj.transform.localPosition = new Vector3(0f, 0.48f, 0f);
        var eps = emberObj.AddComponent<ParticleSystem>();
        eps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var emain = eps.main;
        emain.playOnAwake = false;
        emain.duration = 2f;
        emain.loop = true;
        emain.prewarm = true;
        emain.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.35f);
        emain.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.0f);
        emain.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.11f);
        emain.simulationSpace = ParticleSystemSimulationSpace.World;
        emain.maxParticles = 14;
        emain.gravityModifier = -0.18f;

        var eem = eps.emission;
        eem.rateOverTime = 7f;

        var eshape = eps.shape;
        eshape.shapeType = ParticleSystemShapeType.Cone;
        eshape.angle = 20f;
        eshape.radius = 0.18f;
        eshape.rotation = new Vector3(-90f, 0f, 0f);

        var ecol = eps.colorOverLifetime;
        ecol.enabled = true;
        var egrad = new Gradient();
        egrad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.92f, 0.52f), 0f),
                new GradientColorKey(new Color(1f, 0.44f, 0.08f), 0.65f),
                new GradientColorKey(new Color(0.7f, 0.14f, 0.02f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.12f),
                new GradientAlphaKey(0.8f, 0.65f),
                new GradientAlphaKey(0f, 1f)
            });
        ecol.color = egrad;

        var enoise = eps.noise;
        enoise.enabled = true;
        enoise.strength = new ParticleSystem.MinMaxCurve(0.55f);
        enoise.frequency = 1.2f;
        enoise.scrollSpeed = 0.9f;

        var epsRenderer = emberObj.GetComponent<ParticleSystemRenderer>();
        epsRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        epsRenderer.sharedMaterial = sharedGlowMaterial;
        epsRenderer.shadowCastingMode = ShadowCastingMode.Off;
        epsRenderer.receiveShadows = false;
        eps.Play();

        var haloObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
        haloObj.name = "FlameAura";
        Destroy(haloObj.GetComponent<Collider>());
        haloObj.transform.SetParent(flameRoot, false);
        haloObj.transform.localPosition = new Vector3(0f, 0.56f, 0f);
        haloObj.transform.localScale = new Vector3(1.22f, 1.36f, 1.22f);
        haloTransform = haloObj.transform;
        haloRenderer = haloObj.GetComponent<MeshRenderer>();
        haloRenderer.sharedMaterial = sharedGlowMaterial;
        haloRenderer.shadowCastingMode = ShadowCastingMode.Off;
        haloRenderer.receiveShadows = false;
        haloBlock = new MaterialPropertyBlock();
    }

    private static void EnsureSharedResources()
    {
        if (sharedFlameTexture == null)
            sharedFlameTexture = BuildFlameTexture(64);
        if (sharedGlowTexture == null)
            sharedGlowTexture = BuildGlowTexture(64);

        var fireShader = Shader.Find("TreadShred/FireParticle")
            ?? Resources.Load<Shader>("Shaders/TreadShredFireParticle")
            ?? Shader.Find("Sprites/Default");

        if (sharedFlameMaterial == null)
        {
            sharedFlameMaterial = new Material(fireShader)
            {
                name = "TreadShredNightTorchFlameMat",
                hideFlags = HideFlags.HideAndDontSave
            };
            sharedFlameMaterial.SetTexture("_MainTex", sharedFlameTexture);
            sharedFlameMaterial.SetColor("_Color", Color.white);
            sharedFlameMaterial.SetFloat("_Intensity", 1.55f);
            sharedFlameMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            sharedFlameMaterial.SetFloat("_DstBlend", (float)BlendMode.One);
        }

        if (sharedGlowMaterial == null)
        {
            sharedGlowMaterial = new Material(fireShader)
            {
                name = "TreadShredNightTorchGlowMat",
                hideFlags = HideFlags.HideAndDontSave
            };
            sharedGlowMaterial.SetTexture("_MainTex", sharedGlowTexture);
            sharedGlowMaterial.SetColor("_Color", new Color(1f, 0.56f, 0.14f, 0.45f));
            sharedGlowMaterial.SetFloat("_Intensity", 1.35f);
            sharedGlowMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            sharedGlowMaterial.SetFloat("_DstBlend", (float)BlendMode.One);
        }

        if (sharedEmberMaterial == null)
        {
            var unlitShader = Shader.Find("TreadShred/SparkUnlit")
                ?? Resources.Load<Shader>("Shaders/TreadShredSparkUnlit")
                ?? Shader.Find("Unlit/Color");
            sharedEmberMaterial = new Material(unlitShader)
            {
                name = "TreadShredTorchEmberMat",
                hideFlags = HideFlags.HideAndDontSave
            };
            sharedEmberMaterial.SetColor("_Color", new Color(1f, 0.52f, 0.08f, 1f));
        }

        if (sharedIronMaterial == null)
        {
            var litShader = Shader.Find("Standard") ?? Shader.Find("Mobile/Diffuse") ?? Shader.Find("Diffuse");
            sharedIronMaterial = new Material(litShader)
            {
                name = "TreadShredTorchIronMat",
                hideFlags = HideFlags.HideAndDontSave
            };
            sharedIronMaterial.SetColor("_Color", new Color(0.14f, 0.15f, 0.17f, 1f));
            if (sharedIronMaterial.HasProperty("_Metallic"))
                sharedIronMaterial.SetFloat("_Metallic", 0.55f);
            if (sharedIronMaterial.HasProperty("_Glossiness"))
                sharedIronMaterial.SetFloat("_Glossiness", 0.35f);
        }

        if (sharedBrazierMesh == null)
            sharedBrazierMesh = BuildBrazierMesh();
    }

    private static Texture2D BuildFlameTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "TreadShredTorchFlameTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color32[size * size];
        for (var y = 0; y < size; y++)
        {
            var v = (y + 0.5f) / size;
            var widthScale = Mathf.Lerp(0.46f, 0.10f, Mathf.Pow(v, 0.85f));
            for (var x = 0; x < size; x++)
            {
                var u = (x + 0.5f) / size - 0.5f;
                var wisp = Mathf.Sin(v * 9.5f + u * 6.0f) * 0.055f * v;
                var dx = (u + wisp) / Mathf.Max(0.05f, widthScale);
                var dy = (v - 0.30f) / 0.62f;
                var dist = Mathf.Sqrt(dx * dx + dy * dy);
                var shape = Mathf.Clamp01(1f - dist);
                var verticalFade = Mathf.Clamp01(v / 0.16f) * Mathf.Clamp01((1f - v) / 0.32f);
                var alpha = Mathf.Pow(shape, 1.35f) * verticalFade;
                var core = Mathf.Clamp01(1f - dist * 1.45f) * verticalFade;
                var r = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(235f, 255f, core)), 0, 255);
                var g = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(150f, 255f, core)), 0, 255);
                var b = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(55f, 240f, core * core)), 0, 255);
                var a = (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255);
                pixels[y * size + x] = new Color32(r, g, b, a);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static Texture2D BuildGlowTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "TreadShredTorchGlowTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color32[size * size];
        for (var y = 0; y < size; y++)
        {
            var v = (y + 0.5f) / size * 2f - 1f;
            for (var x = 0; x < size; x++)
            {
                var u = (x + 0.5f) / size * 2f - 1f;
                var dist = Mathf.Sqrt(u * u + v * v);
                var falloff = Mathf.Pow(Mathf.Clamp01(1f - dist), 2.4f);
                var a = (byte)Mathf.Clamp(Mathf.RoundToInt(falloff * 255f), 0, 255);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static Mesh BuildBrazierMesh()
    {
        const int segs = 8;
        var verts = new Vector3[segs * 2 + 2];
        var tris = new int[segs * 12];
        for (var i = 0; i < segs; i++)
        {
            var a = i * (Mathf.PI * 2f / segs);
            var ca = Mathf.Cos(a);
            var sa = Mathf.Sin(a);
            verts[i] = new Vector3(ca * 0.14f, 0f, sa * 0.14f);
            verts[segs + i] = new Vector3(ca * 0.30f, 0.28f, sa * 0.30f);
        }
        verts[segs * 2] = new Vector3(0f, 0f, 0f);
        verts[segs * 2 + 1] = new Vector3(0f, 0.24f, 0f);

        var t = 0;
        for (var i = 0; i < segs; i++)
        {
            var next = (i + 1) % segs;
            tris[t++] = i;
            tris[t++] = segs + i;
            tris[t++] = segs + next;

            tris[t++] = i;
            tris[t++] = segs + next;
            tris[t++] = next;

            tris[t++] = segs * 2 + 1;
            tris[t++] = segs + next;
            tris[t++] = segs + i;

            tris[t++] = segs * 2;
            tris[t++] = i;
            tris[t++] = next;
        }

        var mesh = new Mesh
        {
            name = "TreadShredBrazierCup",
            hideFlags = HideFlags.HideAndDontSave
        };
        mesh.vertices = verts;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
