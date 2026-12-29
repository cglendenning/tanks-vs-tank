using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class TreadShredGroundContact
{
    public const string ShadowName = "Tread Shred Contact Shadow";

    private const string RootName = "Tread Shred Ground Contact";
    private const string ShadowShaderName = "TreadShred/GroundShadow";
    private const string ShadowShaderResource = "Shaders/TreadShredGroundShadow";

    private const float TreadSink = 0.095f;
    private const float MaxSettle = 0.4f;
    private const float OcclusionStrength = 1f;
    private const float CastStrength = 1.1f;
    private const float Penumbra = 0.035f;
    private const int FirstShadowBit = 128;
    private const float OcclusionMargin = 0.1f;
    private const float NominalHullWidth = 2f;
    private const float NominalHullLength = 3.1f;
    private const float NominalBeltWidth = 0.42f;
    private const float NominalBeltLength = 2.7f;
    private const float BeltGroundShare = 0.92f;

    private static readonly int GroundHeightId = Shader.PropertyToID("_TreadShredGroundHeight");
    private static readonly int ShadowCastId = Shader.PropertyToID("_TreadShredShadowCast");
    private static readonly int ShadowColorId = Shader.PropertyToID("_TreadShredShadowColor");
    private static readonly int SoilTexId = Shader.PropertyToID("_TreadShredSoilTex");
    private static readonly int SoilUVId = Shader.PropertyToID("_TreadShredSoilUV");
    private static readonly int GroundedId = Shader.PropertyToID("_TreadShredGrounded");
    private static readonly int StrengthId = Shader.PropertyToID("_Strength");
    private static readonly int LayersId = Shader.PropertyToID("_Layers");
    private static readonly int LightOffsetId = Shader.PropertyToID("_LightOffset");
    private static readonly int StencilBitId = Shader.PropertyToID("_StencilBit");
    private static readonly int StencilCompId = Shader.PropertyToID("_StencilComp");
    private static readonly int StencilPassId = Shader.PropertyToID("_StencilPass");

    private static readonly Vector2[] LightSamples =
    {
        Vector2.zero, new Vector2(1f, 0.35f), new Vector2(-0.35f, 1f), new Vector2(-1f, -0.35f), new Vector2(0.35f, -1f)
    };

    private static bool quitHooked;
    private static Texture2D occlusionTexture;
    private static Material occlusionMaterial;
    private static Material[] castMaterials;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Application.quitting -= DisposeSharedAssets;
        quitHooked = false;
        occlusionTexture = null;
        occlusionMaterial = null;
        castMaterials = null;
    }

    public static void SetScene(float groundHeight, Color shadowColor, Texture soil, Vector4 soilUV)
    {
        Shader.SetGlobalFloat(GroundHeightId, groundHeight);
        Shader.SetGlobalColor(ShadowColorId, shadowColor);
        Shader.SetGlobalVector(SoilUVId, soilUV);
        Shader.SetGlobalFloat(GroundedId, soil != null ? 1f : 0f);
        if (soil != null)
            Shader.SetGlobalTexture(SoilTexId, soil);
    }

    public static void CastFrom(Vector3 lightDirection)
    {
        Shader.SetGlobalVector(ShadowCastId, lightDirection / Mathf.Max(0.1f, -lightDirection.y));
    }

    public static void Settle(List<MeshRenderer> parts)
    {
        var lowest = float.MaxValue;
        for (var i = 0; i < parts.Count; i++)
            lowest = Mathf.Min(lowest, parts[i].bounds.min.y);
        var lift = TreadShredGround.FloorHeight(lowest) - TreadSink - lowest;
        if (lift <= 0f || lift > MaxSettle)
            return;
        for (var i = 0; i < parts.Count; i++)
        {
            if (!HasAncestorIn(parts, parts[i].transform))
                parts[i].transform.position += Vector3.up * lift;
        }
    }

    public static void Attach(List<MeshRenderer> parts, TreadShredTankTracks.Layout layout)
    {
        if (layout.Host == null || !EnsureAssets())
            return;
        for (var i = 0; i < parts.Count; i++)
            Cast(parts[i]);
        Cast(layout.LeftBelt);
        Cast(layout.RightBelt);

        var root = new GameObject(RootName).transform;
        root.SetParent(layout.Host, false);
        var hostScale = layout.Host.lossyScale;

        var occlusion = CreatePart(root, ShadowName, TreadShredPrimitives.UnitQuad(), occlusionMaterial).transform;
        occlusion.localPosition = new Vector3((layout.LeftX + layout.RightX) * 0.5f, 0f, layout.CenterZ);
        occlusion.localRotation = Quaternion.Euler(90f, 0f, 0f);
        occlusion.localScale = new Vector3(
            layout.HullWidth + 2f * OcclusionMargin / Mathf.Abs(hostScale.x),
            layout.HullLength + 2f * OcclusionMargin / Mathf.Abs(hostScale.z),
            1f);
    }

    private static void Cast(MeshRenderer part)
    {
        var mesh = part.GetComponent<MeshFilter>().sharedMesh;
        for (var i = 0; i < castMaterials.Length; i++)
        {
            var cast = CreatePart(part.transform, ShadowName, mesh, castMaterials[i]);
            if (mesh.subMeshCount <= 1)
                continue;
            var materials = new Material[mesh.subMeshCount];
            for (var m = 0; m < materials.Length; m++)
                materials[m] = castMaterials[i];
            cast.sharedMaterials = materials;
        }
    }

    private static MeshRenderer CreatePart(Transform parent, string name, Mesh mesh, Material material)
    {
        var part = new GameObject(name);
        part.transform.SetParent(parent, false);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = part.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return renderer;
    }

    private static bool HasAncestorIn(List<MeshRenderer> parts, Transform child)
    {
        for (var i = 0; i < parts.Count; i++)
        {
            if (parts[i].transform != child && child.IsChildOf(parts[i].transform))
                return true;
        }
        return false;
    }

    private static bool EnsureAssets()
    {
        if (occlusionMaterial != null && castMaterials != null)
            return true;
        var shader = TreadShredShaders.Load(ShadowShaderName, ShadowShaderResource);
        if (shader == null)
        {
            Debug.LogError("[GroundContact] " + ShadowShaderName + " is missing from the build; tanks get no ground contact.");
            return false;
        }
        if (!quitHooked)
        {
            quitHooked = true;
            Application.quitting += DisposeSharedAssets;
        }
        occlusionTexture = BuildOcclusionTexture();
        occlusionMaterial = new Material(shader) { name = "TreadShredOcclusion", mainTexture = occlusionTexture, enableInstancing = true };
        occlusionMaterial.SetFloat(StrengthId, OcclusionStrength);
        castMaterials = new Material[LightSamples.Length];
        for (var i = 0; i < castMaterials.Length; i++)
        {
            var cast = new Material(shader) { name = "TreadShredCastShadow", enableInstancing = true };
            cast.SetFloat(StrengthId, CastStrength);
            cast.SetFloat(LayersId, LightSamples.Length);
            cast.SetVector(LightOffsetId, LightSamples[i] * Penumbra);
            cast.SetFloat(StencilBitId, FirstShadowBit >> i);
            cast.SetFloat(StencilCompId, (float)CompareFunction.NotEqual);
            cast.SetFloat(StencilPassId, (float)StencilOp.Replace);
            castMaterials[i] = cast;
        }
        return true;
    }

    private static Texture2D BuildOcclusionTexture()
    {
        const int width = 64;
        const int height = 96;
        var quad = new Vector2(NominalHullWidth + 2f * OcclusionMargin, NominalHullLength + 2f * OcclusionMargin);
        var hull = new Vector2(NominalHullWidth, NominalHullLength) * 0.5f;
        var belt = new Vector2(NominalBeltWidth, NominalBeltLength * BeltGroundShare) * 0.5f;
        var beltX = hull.x - NominalBeltWidth * 0.26f;
        var pixels = new Color32[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var point = new Vector2(
                    Mathf.Abs((x + 0.5f) / width - 0.5f) * quad.x,
                    Mathf.Abs((y + 0.5f) / height - 0.5f) * quad.y);
                var underHull = Falloff(DistanceOutside(point, hull), OcclusionMargin) * 0.3f;
                var underBelt = Falloff(DistanceOutside(new Vector2(Mathf.Abs(point.x - beltX), point.y), belt), OcclusionMargin);
                var dark = 1f - (1f - underHull) * (1f - underBelt);
                pixels[y * width + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(dark * 255f));
            }
        }
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "TreadShredOcclusionTex",
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private static float DistanceOutside(Vector2 point, Vector2 halfSize)
    {
        return new Vector2(Mathf.Max(0f, point.x - halfSize.x), Mathf.Max(0f, point.y - halfSize.y)).magnitude;
    }

    private static float Falloff(float distance, float reach)
    {
        var near = Mathf.Clamp01(1f - distance / reach);
        return near * near;
    }

    private static void DisposeSharedAssets()
    {
        Dispose(ref occlusionTexture);
        Dispose(ref occlusionMaterial);
        if (castMaterials == null)
            return;
        for (var i = 0; i < castMaterials.Length; i++)
            Dispose(ref castMaterials[i]);
        castMaterials = null;
    }

    private static void Dispose<T>(ref T asset) where T : Object
    {
        if (asset != null)
            Object.Destroy(asset);
        asset = null;
    }
}
