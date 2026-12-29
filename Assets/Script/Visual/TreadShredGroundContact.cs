using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class TreadShredGroundContact
{
    public const string ShadowName = "Tread Shred Contact Shadow";

    private const string RootName = "Tread Shred Ground Contact";
    private const string ShadowShaderName = "TreadShred/GroundShadow";
    private const string ShadowShaderResource = "Shaders/TreadShredGroundShadow";
    private const string SoilShaderName = "TreadShred/ChurnedSoil";
    private const string SoilShaderResource = "Shaders/TreadShredChurnedSoil";

    private const float TreadSink = 0.045f;
    private const float MaxSettle = 0.4f;
    private const float ShadowReach = 0.95f;
    private const float OcclusionStrength = 1.7f;
    private const float CastStrength = 1.3f;
    private const float OcclusionMargin = 0.6f;
    private const float NominalHullWidth = 2f;
    private const float NominalHullLength = 3.1f;
    private const float NominalBeltWidth = 0.42f;
    private const float NominalBeltLength = 2.7f;
    private const float BeltGroundShare = 0.8f;

    private static readonly int GroundHeightId = Shader.PropertyToID("_TreadShredGroundHeight");
    private static readonly int ShadowCastId = Shader.PropertyToID("_TreadShredShadowCast");
    private static readonly int ShadowColorId = Shader.PropertyToID("_TreadShredShadowColor");
    private static readonly int SoilTexId = Shader.PropertyToID("_TreadShredSoilTex");
    private static readonly int SoilUVId = Shader.PropertyToID("_TreadShredSoilUV");
    private static readonly int GroundedId = Shader.PropertyToID("_TreadShredGrounded");
    private static readonly int StrengthId = Shader.PropertyToID("_Strength");
    private static readonly int StencilCompId = Shader.PropertyToID("_StencilComp");
    private static readonly int StencilPassId = Shader.PropertyToID("_StencilPass");

    private static bool quitHooked;
    private static Texture2D occlusionTexture;
    private static Material occlusionMaterial;
    private static Material castMaterial;
    private static Material soilMaterial;
    private static Mesh soilMesh;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Application.quitting -= DisposeSharedAssets;
        quitHooked = false;
        occlusionTexture = null;
        occlusionMaterial = null;
        castMaterial = null;
        soilMaterial = null;
        soilMesh = null;
    }

    public static void SetScene(float groundHeight, Vector3 sunDirection, float elongation, Color shadowColor, Texture soil, Vector4 soilUV)
    {
        var away = new Vector3(-sunDirection.x, 0f, -sunDirection.z).normalized * (ShadowReach * elongation);
        Shader.SetGlobalFloat(GroundHeightId, groundHeight);
        Shader.SetGlobalVector(ShadowCastId, away);
        Shader.SetGlobalColor(ShadowColorId, shadowColor);
        Shader.SetGlobalVector(SoilUVId, soilUV);
        Shader.SetGlobalFloat(GroundedId, soil != null ? 1f : 0f);
        if (soil != null)
            Shader.SetGlobalTexture(SoilTexId, soil);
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
        {
            var mesh = parts[i].GetComponent<MeshFilter>().sharedMesh;
            var cast = CreatePart(parts[i].transform, ShadowName, mesh, castMaterial);
            if (mesh.subMeshCount <= 1)
                continue;
            var materials = new Material[mesh.subMeshCount];
            for (var m = 0; m < materials.Length; m++)
                materials[m] = castMaterial;
            cast.sharedMaterials = materials;
        }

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

        CreateSoil(root, layout, layout.LeftX);
        CreateSoil(root, layout, layout.RightX);
    }

    private static void CreateSoil(Transform root, TreadShredTankTracks.Layout layout, float beltX)
    {
        var soil = CreatePart(root, ShadowName, soilMesh, soilMaterial).transform;
        soil.localPosition = new Vector3(beltX, 0f, layout.CenterZ);
        soil.localScale = new Vector3(layout.BeltWidth / NominalBeltWidth, 1f, layout.BeltLength / NominalBeltLength);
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
        if (occlusionMaterial != null && castMaterial != null && soilMaterial != null && soilMesh != null)
            return true;
        var shadowShader = TreadShredShaders.Load(ShadowShaderName, ShadowShaderResource);
        var soilShader = TreadShredShaders.Load(SoilShaderName, SoilShaderResource);
        if (shadowShader == null || soilShader == null)
        {
            Debug.LogError("[GroundContact] " + (shadowShader == null ? ShadowShaderName : SoilShaderName) + " is missing from the build; tanks get no ground contact.");
            return false;
        }
        if (!quitHooked)
        {
            quitHooked = true;
            Application.quitting += DisposeSharedAssets;
        }
        if (occlusionTexture == null)
            occlusionTexture = BuildOcclusionTexture();
        occlusionMaterial = new Material(shadowShader) { name = "TreadShredOcclusion", mainTexture = occlusionTexture, enableInstancing = true };
        occlusionMaterial.SetFloat(StrengthId, OcclusionStrength);
        castMaterial = new Material(shadowShader) { name = "TreadShredCastShadow", enableInstancing = true };
        castMaterial.SetFloat(StrengthId, CastStrength);
        castMaterial.SetFloat(StencilCompId, (float)CompareFunction.NotEqual);
        castMaterial.SetFloat(StencilPassId, (float)StencilOp.Replace);
        soilMaterial = new Material(soilShader) { name = "TreadShredChurnedSoil", enableInstancing = true };
        soilMesh = BuildSoilMesh();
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
                var underHull = Falloff(DistanceOutside(point, hull), OcclusionMargin) * 0.8f;
                var underBelt = Falloff(DistanceOutside(new Vector2(Mathf.Abs(point.x - beltX), point.y), belt), 0.3f) * 0.95f;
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

    private static Mesh BuildSoilMesh()
    {
        const int steps = 80;
        var rings = new (float Out, float Height, float Shade, float Cover)[]
        {
            (-0.08f, 0.06f, 0.30f, 1f),
            (0.05f, 0.12f, 0.6f, 1f),
            (0.17f, 0.06f, 0.52f, 0.7f),
            (0.38f, 0.004f, 0.46f, 0f)
        };
        var half = new Vector2(NominalBeltWidth, NominalBeltLength * BeltGroundShare) * 0.5f;
        var vertices = new Vector3[steps * rings.Length];
        var colors = new Color[vertices.Length];
        var triangles = new int[steps * (rings.Length - 1) * 6];
        for (var s = 0; s < steps; s++)
        {
            var (point, normal) = AroundBelt(s / (float)steps, half);
            var angle = s / (float)steps * Mathf.PI * 2f;
            var rough = 1f + 0.16f * Mathf.Sin(angle * 7f) + 0.1f * Mathf.Sin(angle * 13f + 1.3f);
            for (var r = 0; r < rings.Length; r++)
            {
                var ring = rings[r];
                var reach = r == 0 ? ring.Out : ring.Out * rough;
                var index = s * rings.Length + r;
                vertices[index] = new Vector3(point.x + normal.x * reach, ring.Height * (r == 1 ? rough : 1f), point.y + normal.y * reach);
                colors[index] = new Color(ring.Shade, ring.Shade, ring.Shade, ring.Cover);
            }
        }
        var t = 0;
        for (var s = 0; s < steps; s++)
        {
            var here = s * rings.Length;
            var next = (s + 1) % steps * rings.Length;
            for (var r = 0; r < rings.Length - 1; r++)
            {
                triangles[t++] = here + r;
                triangles[t++] = next + r;
                triangles[t++] = here + r + 1;
                triangles[t++] = here + r + 1;
                triangles[t++] = next + r;
                triangles[t++] = next + r + 1;
            }
        }
        var mesh = new Mesh { name = "TreadShredChurnedSoilMesh", vertices = vertices, colors = colors, triangles = triangles };
        mesh.RecalculateBounds();
        mesh.UploadMeshData(true);
        return mesh;
    }

    private static (Vector2 Point, Vector2 Normal) AroundBelt(float share, Vector2 half)
    {
        const float corner = 0.12f;
        var straightX = 2f * (half.x - corner);
        var straightZ = 2f * (half.y - corner);
        var arc = Mathf.PI * 0.5f * corner;
        var side = share * 4f;
        var quarter = Mathf.Min(3, Mathf.FloorToInt(side));
        var alongZ = quarter % 2 == 0;
        var straight = alongZ ? straightZ : straightX;
        var travelled = (side - quarter) * (straight + arc);
        var onStraight = Mathf.Min(travelled, straight);
        var turn = Mathf.Max(0f, travelled - straight) / corner;
        var facing = quarter * Mathf.PI * 0.5f;
        var outward = new Vector2(Mathf.Cos(facing), Mathf.Sin(facing));
        var forward = new Vector2(-outward.y, outward.x);
        var reach = alongZ ? half.x : half.y;
        var center = outward * (reach - corner) + forward * (onStraight - straight * 0.5f);
        var normal = outward * Mathf.Cos(turn) + forward * Mathf.Sin(turn);
        return (center + normal * corner, normal);
    }

    private static void DisposeSharedAssets()
    {
        Dispose(ref occlusionTexture);
        Dispose(ref occlusionMaterial);
        Dispose(ref castMaterial);
        Dispose(ref soilMaterial);
        Dispose(ref soilMesh);
    }

    private static void Dispose<T>(ref T asset) where T : Object
    {
        if (asset != null)
            Object.Destroy(asset);
        asset = null;
    }
}
