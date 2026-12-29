using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class TreadShredTankTracks
{
    private const string RootName = "TreadShredTankTracks";
    private const string LeftBeltName = "TreadShredLeftTrackBelt";
    private const string RightBeltName = "TreadShredRightTrackBelt";
    private const string WheelsName = "TreadShredTrackWheels";
    private const string TrackShaderName = "TreadShred/TankTrack";
    private const string TrackShaderResource = "Shaders/TreadShredTankTrack";

    private static readonly int ScrollVId = Shader.PropertyToID("_ScrollV");

    private static bool quitHooked;
    private static Texture2D trackShoeTexture;
    private static Texture2D wheelSteelTexture;
    private static Material trackBeltMaterial;
    private static Material wheelHardwareMaterial;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Application.quitting -= DisposeSharedAssets;
        quitHooked = false;
        trackShoeTexture = null;
        wheelSteelTexture = null;
        trackBeltMaterial = null;
        wheelHardwareMaterial = null;
    }

    public readonly struct Layout
    {
        public readonly Transform Host;
        public readonly float LeftX;
        public readonly float RightX;
        public readonly float CenterZ;
        public readonly MeshRenderer LeftBelt;
        public readonly MeshRenderer RightBelt;
        public readonly float HullWidth;
        public readonly float HullLength;

        public Layout(Transform host, float leftX, float rightX, float centerZ, MeshRenderer leftBelt, MeshRenderer rightBelt, float hullWidth, float hullLength)
        {
            Host = host;
            LeftX = leftX;
            RightX = rightX;
            CenterZ = centerZ;
            LeftBelt = leftBelt;
            RightBelt = rightBelt;
            HullWidth = hullWidth;
            HullLength = hullLength;
        }
    }

    public static bool IsAttached(GameObject tank)
    {
        return HostOf(tank).Find(RootName) != null;
    }

    private static Transform HostOf(GameObject tank)
    {
        return tank.transform.childCount > 1 ? tank.transform.GetChild(1) : tank.transform;
    }

    public static bool IsTrackPart(Renderer renderer)
    {
        if (renderer == null)
            return false;
        var n = renderer.name;
        return n == LeftBeltName || n == RightBeltName || n == WheelsName;
    }

    public static Layout Attach(GameObject tank, List<MeshRenderer> parts, int tankLayer)
    {
        if (tank == null || parts == null || parts.Count == 0 || IsAttached(tank))
            return default;

        var hostTransform = HostOf(tank);

        EnsureAssets();

        if (!TryComputeHullLocalBounds(hostTransform, parts, out var hullBounds, out var minFootprintY))
            return default;

        var hullCenterX = hullBounds.center.x;
        var hullW = hullBounds.size.x;
        var hullHalfW = hullBounds.extents.x;
        var hullCenterZ = hullBounds.center.z;
        var hullLen = hullBounds.size.z;
        var hullHeight = Mathf.Max(0.2f, hullBounds.max.y - minFootprintY);

        var trackLen = hullLen * 0.88f;
        var trackWidth = hullW * 0.21f;
        var trackHeight = hullHeight * 0.38f;
        var bottomY = minFootprintY + hullHeight * 0.015f;
        var trackOffsetX = hullHalfW - trackWidth * 0.26f;

        var leftCenterX = hullCenterX - trackOffsetX;
        var rightCenterX = hullCenterX + trackOffsetX;

        var isPlayer = tank.GetComponent<PlayerMoverment>() != null;
        var root = new GameObject(RootName);
        root.transform.SetParent(hostTransform, false);
        root.transform.localPosition = Vector3.zero;
        root.transform.localRotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;
        if (tankLayer >= 0)
            root.layer = tankLayer;

        var leftBeltMesh = BuildTrackBeltMesh(leftCenterX, bottomY, hullCenterZ, trackWidth, trackHeight, trackLen);
        var rightBeltMesh = BuildTrackBeltMesh(rightCenterX, bottomY, hullCenterZ, trackWidth, trackHeight, trackLen);
        var wheelsMesh = BuildTrackHardwareMesh(leftCenterX, rightCenterX, bottomY, hullCenterZ, trackWidth, trackHeight, trackLen, isPlayer);

        var leftRenderer = CreatePart(root.transform, LeftBeltName, leftBeltMesh, trackBeltMaterial, tankLayer);
        var rightRenderer = CreatePart(root.transform, RightBeltName, rightBeltMesh, trackBeltMaterial, tankLayer);
        CreatePart(root.transform, WheelsName, wheelsMesh, wheelHardwareMaterial, tankLayer);

        var worldGauge = trackOffsetX * Mathf.Abs(hostTransform.lossyScale.x);
        var animator = root.AddComponent<TreadShredTankTrackAnimator>();
        animator.Initialize(hostTransform, leftRenderer, rightRenderer, worldGauge, leftBeltMesh, rightBeltMesh, wheelsMesh);
        return new Layout(hostTransform, leftCenterX, rightCenterX, hullCenterZ, leftRenderer, rightRenderer, hullW, hullLen);
    }

    private static bool TryComputeHullLocalBounds(Transform tankTransform, List<MeshRenderer> parts, out Bounds hullBounds, out float minFootprintY)
    {
        hullBounds = default;
        minFootprintY = float.MaxValue;
        var hasHull = false;
        var widest = 0f;

        for (var i = 0; i < parts.Count; i++)
        {
            var part = parts[i];
            if (part == null)
                continue;
            var mf = part.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null)
                continue;

            var b = TransformBoundsToLocal(mf.sharedMesh.bounds, part.transform, tankTransform);
            if (b.min.y < minFootprintY)
                minFootprintY = b.min.y;

            if (!part.transform.IsChildOf(tankTransform))
                continue;

            if (b.size.x > widest)
            {
                widest = b.size.x;
                hullBounds = b;
                hasHull = true;
            }
        }

        return hasHull && minFootprintY < float.MaxValue;
    }

    private static Bounds TransformBoundsToLocal(Bounds meshBounds, Transform from, Transform to)
    {
        var min = meshBounds.min;
        var max = meshBounds.max;
        var result = new Bounds(to.InverseTransformPoint(from.TransformPoint(new Vector3(min.x, min.y, min.z))), Vector3.zero);
        result.Encapsulate(to.InverseTransformPoint(from.TransformPoint(new Vector3(max.x, min.y, min.z))));
        result.Encapsulate(to.InverseTransformPoint(from.TransformPoint(new Vector3(min.x, max.y, min.z))));
        result.Encapsulate(to.InverseTransformPoint(from.TransformPoint(new Vector3(max.x, max.y, min.z))));
        result.Encapsulate(to.InverseTransformPoint(from.TransformPoint(new Vector3(min.x, min.y, max.z))));
        result.Encapsulate(to.InverseTransformPoint(from.TransformPoint(new Vector3(max.x, min.y, max.z))));
        result.Encapsulate(to.InverseTransformPoint(from.TransformPoint(new Vector3(min.x, max.y, max.z))));
        result.Encapsulate(to.InverseTransformPoint(from.TransformPoint(new Vector3(max.x, max.y, max.z))));
        return result;
    }

    private static MeshRenderer CreatePart(Transform parent, string name, Mesh mesh, Material material, int layer)
    {
        var obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        if (layer >= 0)
            obj.layer = layer;
        obj.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = obj.AddComponent<MeshRenderer>();
        mr.sharedMaterial = material;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return mr;
    }

    private static Mesh BuildTrackBeltMesh(float centerX, float bottomY, float centerZ, float width, float height, float length)
    {
        var halfW = width * 0.5f;
        var halfL = length * 0.5f;
        var topY = bottomY + height;
        var midFrontY = bottomY + height * 0.42f;
        var midRearY = bottomY + height * 0.4f;
        var bottomHalfL = halfL * 0.92f;
        var topHalfL = halfL * 0.88f;

        var profile = new[]
        {
            new Vector2(centerZ - bottomHalfL, bottomY),
            new Vector2(centerZ + bottomHalfL, bottomY),
            new Vector2(centerZ + halfL, midFrontY),
            new Vector2(centerZ + topHalfL, topY),
            new Vector2(centerZ - topHalfL, topY),
            new Vector2(centerZ - halfL, midRearY),
            new Vector2(centerZ - bottomHalfL, bottomY)
        };

        var segCount = profile.Length - 1;
        var verts = new List<Vector3>(segCount * 16);
        var normals = new List<Vector3>(segCount * 16);
        var uvs = new List<Vector2>(segCount * 16);
        var cols = new List<Color32>(segCount * 16);
        var tris = new List<int>(segCount * 24);

        var beltThickness = height * 0.24f;
        var tilePerMeter = 9.0f / Mathf.Max(0.5f, length);
        var vCursor = 0f;
        var outerCol = new Color32(236, 238, 242, 255);
        var sideCol = new Color32(214, 214, 212, 255);
        var innerCol = new Color32(72, 74, 78, 255);

        for (var i = 0; i < segCount; i++)
        {
            var a = profile[i];
            var b = profile[i + 1];
            var dz = b.x - a.x;
            var dy = b.y - a.y;
            var segLen = Mathf.Sqrt(dz * dz + dy * dy);
            var vNext = vCursor + segLen * tilePerMeter;

            var outNormal = new Vector3(0f, -dz, dy).normalized;
            var inward = new Vector2(-outNormal.z, -outNormal.y) * beltThickness;
            var aIn = a + inward;
            var bIn = b + inward;

            var xL = centerX - halfW;
            var xR = centerX + halfW;

            AddQuad(verts, normals, uvs, cols, tris,
                new Vector3(xL, a.y, a.x),
                new Vector3(xR, a.y, a.x),
                new Vector3(xR, b.y, b.x),
                new Vector3(xL, b.y, b.x),
                outNormal,
                new Vector2(0f, vCursor), new Vector2(1f, vCursor),
                new Vector2(1f, vNext), new Vector2(0f, vNext),
                outerCol);

            AddQuad(verts, normals, uvs, cols, tris,
                new Vector3(xL, aIn.y, aIn.x),
                new Vector3(xL, a.y, a.x),
                new Vector3(xL, b.y, b.x),
                new Vector3(xL, bIn.y, bIn.x),
                Vector3.left,
                new Vector2(0.05f, vCursor), new Vector2(0.22f, vCursor),
                new Vector2(0.22f, vNext), new Vector2(0.05f, vNext),
                sideCol);

            AddQuad(verts, normals, uvs, cols, tris,
                new Vector3(xR, a.y, a.x),
                new Vector3(xR, aIn.y, aIn.x),
                new Vector3(xR, bIn.y, bIn.x),
                new Vector3(xR, b.y, b.x),
                Vector3.right,
                new Vector2(0.78f, vCursor), new Vector2(0.95f, vCursor),
                new Vector2(0.95f, vNext), new Vector2(0.78f, vNext),
                sideCol);

            AddQuad(verts, normals, uvs, cols, tris,
                new Vector3(xR, aIn.y, aIn.x),
                new Vector3(xL, aIn.y, aIn.x),
                new Vector3(xL, bIn.y, bIn.x),
                new Vector3(xR, bIn.y, bIn.x),
                -outNormal,
                new Vector2(0f, vCursor), new Vector2(1f, vCursor),
                new Vector2(1f, vNext), new Vector2(0f, vNext),
                innerCol);

            vCursor = vNext;
        }

        var mesh = new Mesh
        {
            name = "TreadShredTrackBeltMesh",
            vertices = verts.ToArray(),
            normals = normals.ToArray(),
            uv = uvs.ToArray(),
            colors32 = cols.ToArray(),
            triangles = tris.ToArray()
        };
        mesh.RecalculateBounds();
        mesh.UploadMeshData(true);
        return mesh;
    }

    private static Mesh BuildTrackHardwareMesh(
        float leftCenterX,
        float rightCenterX,
        float bottomY,
        float centerZ,
        float trackWidth,
        float trackHeight,
        float trackLen,
        bool isPlayer)
    {
        var verts = new List<Vector3>(1600);
        var normals = new List<Vector3>(1600);
        var uvs = new List<Vector2>(1600);
        var cols = new List<Color32>(1600);
        var tris = new List<int>(2400);

        var rubberCol = new Color32(42, 44, 48, 255);
        var rimCol = isPlayer ? new Color32(138, 152, 134, 255) : new Color32(154, 98, 172, 255);
        var hubCol = isPlayer ? new Color32(188, 192, 198, 255) : new Color32(182, 132, 198, 255);
        var innerCoreCol = new Color32(34, 36, 40, 255);
        var fenderCol = isPlayer ? new Color32(52, 68, 48, 255) : new Color32(108, 64, 122, 255);

        var halfL = trackLen * 0.5f;
        var wheelWidth = trackWidth * 0.78f;
        var roadWheelRadius = trackHeight * 0.31f;
        var roadWheelY = bottomY + roadWheelRadius + trackHeight * 0.24f;
        var sprocketRadius = trackHeight * 0.33f;
        var sprocketY = bottomY + trackHeight * 0.58f;

        for (var side = 0; side < 2; side++)
        {
            var cx = side == 0 ? leftCenterX : rightCenterX;
            var outwardSign = side == 0 ? -1f : 1f;

            AddBox(verts, normals, uvs, cols, tris,
                new Vector3(cx - outwardSign * trackWidth * 0.05f, bottomY + trackHeight * 0.52f, centerZ),
                new Vector3(trackWidth * 0.54f, trackHeight * 0.66f, trackLen * 0.78f),
                innerCoreCol);

            AddBox(verts, normals, uvs, cols, tris,
                new Vector3(cx, bottomY + trackHeight + trackHeight * 0.04f, centerZ),
                new Vector3(trackWidth * 0.96f, trackHeight * 0.08f, trackLen * 0.84f),
                fenderCol);

            const int bogieCount = 5;
            var bogieSpan = halfL * 0.68f;
            for (var w = 0; w < bogieCount; w++)
            {
                var t = (w / (float)(bogieCount - 1)) * 2f - 1f;
                var wz = centerZ + t * bogieSpan;
                AddWheel(verts, normals, uvs, cols, tris, cx, roadWheelY, wz, roadWheelRadius, wheelWidth, outwardSign, rubberCol, rimCol, hubCol);
            }

            AddWheel(verts, normals, uvs, cols, tris, cx, sprocketY, centerZ + halfL * 0.80f, sprocketRadius, wheelWidth * 1.04f, outwardSign, rubberCol, hubCol, hubCol);
            AddWheel(verts, normals, uvs, cols, tris, cx, sprocketY - 0.02f, centerZ - halfL * 0.80f, sprocketRadius * 0.94f, wheelWidth * 1.02f, outwardSign, rubberCol, hubCol, hubCol);
        }

        var mesh = new Mesh
        {
            name = "TreadShredTrackHardwareMesh",
            vertices = verts.ToArray(),
            normals = normals.ToArray(),
            uv = uvs.ToArray(),
            colors32 = cols.ToArray(),
            triangles = tris.ToArray()
        };
        mesh.RecalculateBounds();
        mesh.UploadMeshData(true);
        return mesh;
    }

    private static void AddWheel(
        List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<Color32> cols, List<int> tris,
        float cx, float cy, float cz, float radius, float width, float outwardSign,
        Color32 tireCol, Color32 rimCol, Color32 hubCol)
    {
        const int sides = 10;
        var halfW = width * 0.5f;
        var xOut = cx + outwardSign * halfW;
        var xIn = cx - outwardSign * halfW;
        var outNorm = new Vector3(outwardSign, 0f, 0f);
        var hubOffset = outwardSign * width * 0.10f;

        for (var i = 0; i < sides; i++)
        {
            var a0 = (i / (float)sides) * Mathf.PI * 2f;
            var a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;
            var c0 = Mathf.Cos(a0);
            var s0 = Mathf.Sin(a0);
            var c1 = Mathf.Cos(a1);
            var s1 = Mathf.Sin(a1);

            var r0 = new Vector3(0f, s0, c0);
            var r1 = new Vector3(0f, s1, c1);
            var midNorm = (r0 + r1).normalized;

            var pOut0 = new Vector3(xOut, cy + s0 * radius, cz + c0 * radius);
            var pOut1 = new Vector3(xOut, cy + s1 * radius, cz + c1 * radius);
            var pIn0 = new Vector3(xIn, cy + s0 * radius, cz + c0 * radius);
            var pIn1 = new Vector3(xIn, cy + s1 * radius, cz + c1 * radius);

            if (outwardSign > 0f)
                AddQuad(verts, normals, uvs, cols, tris, pIn0, pOut0, pOut1, pIn1, midNorm, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, tireCol);
            else
                AddQuad(verts, normals, uvs, cols, tris, pOut0, pIn0, pIn1, pOut1, midNorm, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, tireCol);

            var rimR = radius * 0.72f;
            var hubR = radius * 0.34f;
            var pRim0 = new Vector3(xOut + outwardSign * width * 0.025f, cy + s0 * rimR, cz + c0 * rimR);
            var pRim1 = new Vector3(xOut + outwardSign * width * 0.025f, cy + s1 * rimR, cz + c1 * rimR);
            var pHub0 = new Vector3(xOut + hubOffset, cy + s0 * hubR, cz + c0 * hubR);
            var pHub1 = new Vector3(xOut + hubOffset, cy + s1 * hubR, cz + c1 * hubR);
            var pCenter = new Vector3(xOut + hubOffset + outwardSign * width * 0.045f, cy, cz);

            if (outwardSign > 0f)
            {
                AddQuad(verts, normals, uvs, cols, tris, pOut0, pRim0, pRim1, pOut1, outNorm, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, tireCol);
                AddQuad(verts, normals, uvs, cols, tris, pRim0, pHub0, pHub1, pRim1, outNorm, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, rimCol);
                AddTri(verts, normals, uvs, cols, tris, pHub0, pCenter, pHub1, outNorm, hubCol);
            }
            else
            {
                AddQuad(verts, normals, uvs, cols, tris, pRim0, pOut0, pOut1, pRim1, outNorm, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, tireCol);
                AddQuad(verts, normals, uvs, cols, tris, pHub0, pRim0, pRim1, pHub1, outNorm, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, rimCol);
                AddTri(verts, normals, uvs, cols, tris, pCenter, pHub0, pHub1, outNorm, hubCol);
            }
        }
    }

    private static void AddBox(
        List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<Color32> cols, List<int> tris,
        Vector3 center, Vector3 size, Color32 col)
    {
        var h = size * 0.5f;
        var p000 = center + new Vector3(-h.x, -h.y, -h.z);
        var p100 = center + new Vector3(h.x, -h.y, -h.z);
        var p110 = center + new Vector3(h.x, h.y, -h.z);
        var p010 = center + new Vector3(-h.x, h.y, -h.z);
        var p001 = center + new Vector3(-h.x, -h.y, h.z);
        var p101 = center + new Vector3(h.x, -h.y, h.z);
        var p111 = center + new Vector3(h.x, h.y, h.z);
        var p011 = center + new Vector3(-h.x, h.y, h.z);

        AddQuad(verts, normals, uvs, cols, tris, p010, p011, p111, p110, Vector3.up, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, col);
        AddQuad(verts, normals, uvs, cols, tris, p001, p000, p100, p101, Vector3.down, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, col);
        AddQuad(verts, normals, uvs, cols, tris, p001, p011, p010, p000, Vector3.left, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, col);
        AddQuad(verts, normals, uvs, cols, tris, p100, p110, p111, p101, Vector3.right, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, col);
        AddQuad(verts, normals, uvs, cols, tris, p101, p111, p011, p001, Vector3.forward, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, col);
        AddQuad(verts, normals, uvs, cols, tris, p000, p010, p110, p100, Vector3.back, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, col);
    }

    private static void AddQuad(
        List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<Color32> cols, List<int> tris,
        Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3, Vector3 normal,
        Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3, Color32 col)
    {
        var s = verts.Count;
        verts.Add(v0);
        verts.Add(v1);
        verts.Add(v2);
        verts.Add(v3);
        normals.Add(normal);
        normals.Add(normal);
        normals.Add(normal);
        normals.Add(normal);
        uvs.Add(uv0);
        uvs.Add(uv1);
        uvs.Add(uv2);
        uvs.Add(uv3);
        cols.Add(col);
        cols.Add(col);
        cols.Add(col);
        cols.Add(col);
        tris.Add(s);
        tris.Add(s + 1);
        tris.Add(s + 2);
        tris.Add(s);
        tris.Add(s + 2);
        tris.Add(s + 3);
    }

    private static void AddTri(
        List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<Color32> cols, List<int> tris,
        Vector3 v0, Vector3 v1, Vector3 v2, Vector3 normal, Color32 col)
    {
        var s = verts.Count;
        verts.Add(v0);
        verts.Add(v1);
        verts.Add(v2);
        normals.Add(normal);
        normals.Add(normal);
        normals.Add(normal);
        uvs.Add(Vector2.zero);
        uvs.Add(Vector2.one * 0.5f);
        uvs.Add(Vector2.right);
        cols.Add(col);
        cols.Add(col);
        cols.Add(col);
        tris.Add(s);
        tris.Add(s + 1);
        tris.Add(s + 2);
    }

    private static void EnsureAssets()
    {
        if (trackBeltMaterial != null && wheelHardwareMaterial != null && trackShoeTexture != null)
            return;

        if (!quitHooked)
        {
            quitHooked = true;
            Application.quitting += DisposeSharedAssets;
        }

        trackShoeTexture = BuildTrackShoeTexture();
        wheelSteelTexture = BuildSteelTexture();

        var shader = TreadShredShaders.Load(TrackShaderName, TrackShaderResource, "Standard");
        trackBeltMaterial = new Material(shader)
        {
            name = "TreadShredTankTrackBeltMat",
            mainTexture = trackShoeTexture,
            color = Color.white,
            enableInstancing = true,
            hideFlags = HideFlags.HideAndDontSave
        };
        wheelHardwareMaterial = new Material(shader)
        {
            name = "TreadShredTankTrackWheelsMat",
            mainTexture = wheelSteelTexture,
            color = Color.white,
            enableInstancing = true,
            hideFlags = HideFlags.HideAndDontSave
        };
    }

    private static Texture2D BuildTrackShoeTexture()
    {
        const int size = 256;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
        {
            name = "TreadShredTrackShoeTex",
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear,
            anisoLevel = 4,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color32[size * size];
        for (var y = 0; y < size; y++)
        {
            var v = (y + 0.5f) / size;
            var linkV = Mathf.Repeat(v * 4f, 1f);
            var gap = linkV < 0.14f || linkV > 0.90f;
            var ridge = Mathf.SmoothStep(0.14f, 0.24f, linkV) * (1f - Mathf.SmoothStep(0.32f, 0.42f, linkV));
            var pad = Mathf.SmoothStep(0.42f, 0.50f, linkV) * (1f - Mathf.SmoothStep(0.80f, 0.88f, linkV));
            for (var x = 0; x < size; x++)
            {
                var u = (x + 0.5f) / size;
                var centerSlot = Mathf.Abs(u - 0.5f) < 0.085f;
                var edgePin = u < 0.11f || u > 0.89f;
                var padBlock = (u > 0.15f && u < 0.40f) || (u > 0.60f && u < 0.85f);

                float val;
                if (gap)
                {
                    val = 0.08f;
                }
                else if (centerSlot)
                {
                    val = 0.14f + ridge * 0.12f;
                }
                else if (edgePin)
                {
                    val = 0.34f + ridge * 0.28f;
                }
                else if (padBlock && pad > 0.5f)
                {
                    val = 0.20f + 0.06f * Mathf.Sin(u * 60f);
                }
                else
                {
                    val = 0.28f + ridge * 0.42f;
                }

                var grit = (Mathf.Sin(x * 0.73f + y * 1.19f) * 0.5f + 0.5f) * 0.05f;
                var r = Mathf.Clamp01(val + grit);
                var g = Mathf.Clamp01(val + grit * 0.95f);
                var b = Mathf.Clamp01(val * 1.04f + grit);
                pixels[y * size + x] = new Color(r, g, b, 1f);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(true, true);
        return tex;
    }

    private static Texture2D BuildSteelTexture()
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
        {
            name = "TreadShredWheelSteelTex",
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color32[size * size];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var brushed = 0.86f + 0.14f * Mathf.Sin(x * 0.62f + y * 0.31f);
                var c = (byte)Mathf.RoundToInt(Mathf.Clamp01(brushed) * 255f);
                pixels[y * size + x] = new Color32(c, c, c, 255);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(true, true);
        return tex;
    }

    private static void DisposeSharedAssets()
    {
        DestroyObj(ref trackShoeTexture);
        DestroyObj(ref wheelSteelTexture);
        DestroyObj(ref trackBeltMaterial);
        DestroyObj(ref wheelHardwareMaterial);
    }

    private static void DestroyObj<T>(ref T obj) where T : Object
    {
        if (obj == null)
            return;
        Object.DestroyImmediate(obj);
        obj = null;
    }

    private sealed class TreadShredTankTrackAnimator : MonoBehaviour
    {
        private const float ScrollMultiplier = 1.65f;

        private Transform tankTransform;
        private MeshRenderer leftRenderer;
        private MeshRenderer rightRenderer;
        private float halfGauge;
        private Vector3 lastPosition;
        private float lastYaw;
        private float leftScroll;
        private float rightScroll;
        private bool initialized;
        private MaterialPropertyBlock leftBlock;
        private MaterialPropertyBlock rightBlock;
        private Mesh leftMesh;
        private Mesh rightMesh;
        private Mesh hardwareMesh;

        public void Initialize(
            Transform tank,
            MeshRenderer left,
            MeshRenderer right,
            float gauge,
            Mesh leftBelt,
            Mesh rightBelt,
            Mesh hardware)
        {
            tankTransform = tank;
            leftRenderer = left;
            rightRenderer = right;
            halfGauge = gauge;
            leftMesh = leftBelt;
            rightMesh = rightBelt;
            hardwareMesh = hardware;
            leftBlock = new MaterialPropertyBlock();
            rightBlock = new MaterialPropertyBlock();
            lastPosition = tank.position;
            lastYaw = tank.eulerAngles.y;
            initialized = true;
        }

        private void LateUpdate()
        {
            if (!initialized || tankTransform == null)
                return;

            var pos = tankTransform.position;
            var yaw = tankTransform.eulerAngles.y;
            var delta = pos - lastPosition;
            delta.y = 0f;

            var fwdDelta = Vector3.Dot(delta, tankTransform.forward);
            var yawDeltaRad = Mathf.DeltaAngle(lastYaw, yaw) * Mathf.Deg2Rad;

            lastPosition = pos;
            lastYaw = yaw;

            if (Mathf.Abs(fwdDelta) < 0.0004f && Mathf.Abs(yawDeltaRad) < 0.0005f)
                return;

            var turnArc = yawDeltaRad * halfGauge;
            leftScroll = Mathf.Repeat(leftScroll - (fwdDelta + turnArc) * ScrollMultiplier, 1f);
            rightScroll = Mathf.Repeat(rightScroll - (fwdDelta - turnArc) * ScrollMultiplier, 1f);

            if (leftRenderer != null)
            {
                leftBlock.SetFloat(ScrollVId, leftScroll);
                leftRenderer.SetPropertyBlock(leftBlock);
            }
            if (rightRenderer != null)
            {
                rightBlock.SetFloat(ScrollVId, rightScroll);
                rightRenderer.SetPropertyBlock(rightBlock);
            }
        }

        private void OnDestroy()
        {
            if (leftMesh != null)
                Destroy(leftMesh);
            if (rightMesh != null)
                Destroy(rightMesh);
            if (hardwareMesh != null)
                Destroy(hardwareMesh);
        }
    }
}
