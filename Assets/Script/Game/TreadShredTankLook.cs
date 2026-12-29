using System.Collections.Generic;
using UnityEngine;

public static class TreadShredTankLook
{
    public const string TankLightName = "Tread Shred Tank Key Light";

    private const float Sheen = 0.7f;
    private const string FillLightName = "Tread Shred Tank Fill Light";
    private const float KeyLightIntensity = 0.9f;
    private const float FillLightIntensity = 1.15f;
    private static readonly Color FillLightColor = new Color(0.84f, 0.9f, 1f);
    private static readonly Quaternion FillLightRotation = Quaternion.Euler(28f, 0f, 0f);
    private static readonly int GlossinessId = Shader.PropertyToID("_Glossiness");

    private static int tankLayer = -2;
    private static Light keyLight;
    private static Quaternion sunRotation = Quaternion.Euler(50f, 0f, 0f);
    private static Color sunColor = Color.white;
    private static bool quitHookRegistered;
    private static readonly Dictionary<Material, Material> SheenMaterials = new Dictionary<Material, Material>();

    private static readonly HashSet<string> Helpers = new HashSet<string> { "Cube", "Sphere", "Capsule", "Cylinder", "Plane", "Quad" };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Application.quitting -= DisposeSharedAssets;
        quitHookRegistered = false;
        tankLayer = -2;
        keyLight = null;
        sunRotation = Quaternion.Euler(50f, 0f, 0f);
        sunColor = Color.white;
        SheenMaterials.Clear();
    }

    private static void DisposeSharedAssets()
    {
        foreach (var material in SheenMaterials.Values)
        {
            if (material != null)
                Object.Destroy(material);
        }
        SheenMaterials.Clear();
    }

    public static List<MeshRenderer> ModelParts(GameObject tank)
    {
        var renderers = tank.GetComponentsInChildren<MeshRenderer>();
        var parts = new List<MeshRenderer>(renderers.Length);
        for (var i = 0; i < renderers.Length; i++)
        {
            var renderer = renderers[i];
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.name == TreadShredGroundContact.ShadowName || TreadShredTankTracks.IsTrackPart(renderer))
                continue;
            var filter = renderer.GetComponent<MeshFilter>();
            var mesh = filter != null ? filter.sharedMesh : null;
            if (mesh != null && !Helpers.Contains(mesh.name))
                parts.Add(renderer);
        }
        return parts;
    }

    public static void SetSun(Quaternion rotation, Color color)
    {
        sunRotation = rotation;
        sunColor = color;
        TreadShredGroundContact.CastFrom(rotation * Vector3.forward);
        AimKeyLight();
    }

    public static void Apply(GameObject tank)
    {
        if (tank != null)
            TreadShredTreads.NotifyTankSpawned(tank.transform);
        var parts = ModelParts(tank);
        if (parts.Count == 0 || TreadShredTankTracks.IsAttached(tank))
            return;
        var layer = TankLayer();
        for (var i = 0; i < parts.Count; i++)
        {
            var part = parts[i];
            ApplySheen(part);
            if (layer >= 0 && part.GetComponent<Collider>() == null)
                part.gameObject.layer = layer;
        }
        if (layer >= 0)
            EnsureKeyLight(layer);

        TreadShredGroundContact.Settle(parts);
        TreadShredGroundContact.Attach(parts, TreadShredTankTracks.Attach(tank, parts, layer));
    }

    private static void ApplySheen(MeshRenderer part)
    {
        var source = part.sharedMaterials;
        var changed = false;
        for (var i = 0; i < source.Length; i++)
        {
            var mapped = SheenMaterial(source[i]);
            if (mapped == source[i])
                continue;
            source[i] = mapped;
            changed = true;
        }
        if (changed)
            part.sharedMaterials = source;
    }

    private static Material SheenMaterial(Material source)
    {
        if (source == null)
            return null;
        var hasGloss = source.HasProperty(GlossinessId);
        if (source.enableInstancing && (!hasGloss || Mathf.Approximately(source.GetFloat(GlossinessId), Sheen)))
            return source;
        if (SheenMaterials.TryGetValue(source, out var cached) && cached != null)
            return cached;
        if (!quitHookRegistered)
        {
            quitHookRegistered = true;
            Application.quitting += DisposeSharedAssets;
        }
        var created = new Material(source) { enableInstancing = true };
        if (hasGloss)
            created.SetFloat(GlossinessId, Sheen);
        SheenMaterials[source] = created;
        return created;
    }

    private static int TankLayer()
    {
        if (tankLayer != -2)
            return tankLayer;
        tankLayer = -1;
        for (var layer = 31; layer >= 8; layer--)
        {
            if (string.IsNullOrEmpty(LayerMask.LayerToName(layer)))
            {
                tankLayer = layer;
                break;
            }
        }
        if (tankLayer < 0)
            Debug.LogWarning("[TankLook] no free layer: tanks get no key light.");
        return tankLayer;
    }

    private static void EnsureKeyLight(int layer)
    {
        if (keyLight != null)
            return;
        keyLight = CreateLight(TankLightName, layer, KeyLightIntensity, LightRenderMode.ForcePixel);
        AimKeyLight();
        var fill = CreateLight(FillLightName, layer, FillLightIntensity, LightRenderMode.ForceVertex);
        fill.color = FillLightColor;
        fill.transform.rotation = FillLightRotation;
    }

    private static void AimKeyLight()
    {
        if (keyLight == null)
            return;
        keyLight.color = sunColor;
        keyLight.transform.rotation = sunRotation;
    }

    private static Light CreateLight(string name, int layer, float intensity, LightRenderMode mode)
    {
        var light = new GameObject(name).AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = intensity;
        light.renderMode = mode;
        light.shadows = LightShadows.None;
        light.cullingMask = 1 << layer;
        return light;
    }
}

public static class TreadShredDecal
{
    private const string ShaderName = "TreadShred/Decal";
    private const string ShaderResource = "Shaders/TreadShredDecal";
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static MaterialPropertyBlock propertyBlock;
    private static readonly Dictionary<Texture2D, Material> SharedMaterials = new Dictionary<Texture2D, Material>();
    private static Texture2D disc;
    private static Texture2D ring;
    private static Shader decalShader;
    private static bool quitHookRegistered;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Application.quitting -= DisposeSharedAssets;
        quitHookRegistered = false;
        propertyBlock = null;
        SharedMaterials.Clear();
        disc = null;
        ring = null;
        decalShader = null;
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
        foreach (var material in SharedMaterials.Values)
        {
            if (material != null)
                Object.Destroy(material);
        }
        SharedMaterials.Clear();
        if (disc != null)
        {
            Object.Destroy(disc);
            disc = null;
        }
        if (ring != null)
        {
            Object.Destroy(ring);
            ring = null;
        }
        decalShader = null;
    }

    public static Texture2D Disc => disc != null ? disc : disc = Make(d => Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d));

    public static Texture2D Ring => ring != null ? ring : ring = Make(d => Mathf.Clamp01(1f - Mathf.Abs(d - 0.8f) / 0.2f));

    internal static void Prewarm()
    {
        TreadShredPrimitives.UnitQuad();
        SharedMaterial(Disc, "Tread Shred Scorch");
        SharedMaterial(Ring, "Tread Shred Blast Ring");
    }

    internal static void SetColor(Renderer renderer, Color color)
    {
        if (propertyBlock == null)
            propertyBlock = new MaterialPropertyBlock();
        propertyBlock.Clear();
        propertyBlock.SetColor(ColorId, color);
        renderer.SetPropertyBlock(propertyBlock);
    }

    internal static Material SharedMaterial(Texture2D texture, string name)
    {
        if (SharedMaterials.TryGetValue(texture, out var existing) && existing != null)
            return existing;
        if (decalShader == null)
            decalShader = TreadShredShaders.Load(ShaderName, ShaderResource);
        if (decalShader == null)
        {
            Debug.LogError("[Decal] " + ShaderName + " is missing from the build; no " + name + ".");
            return null;
        }
        RegisterQuitHook();
        var created = new Material(decalShader) { mainTexture = texture, color = Color.white, enableInstancing = true };
        SharedMaterials[texture] = created;
        return created;
    }

    private static Texture2D Make(System.Func<float, float> alphaAtDistance)
    {
        RegisterQuitHook();
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var d = new Vector2(x - size / 2f + 0.5f, y - size / 2f + 0.5f).magnitude / (size / 2f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * alphaAtDistance(d)));
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }
}
