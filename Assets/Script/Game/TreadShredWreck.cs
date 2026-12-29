using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class TreadShredWreck
{
    private const float Gravity = 26f;
    private const int FragmentsAlong = 3;
    private const int FragmentsAcross = 2;
    private const int Sparks = 20;
    private const int SubdivisionDepth = 4;
    private const int MaxPooledSparks = 128;
    private const int MaxPooledMarks = 32;
    private const int MaxConcurrentFlashLights = 2;
    private const float FlashPhaseDuration = 0.7f;
    private const float BurnPhaseDuration = 2.2f;
    private const float PaintKept = 0.5f;
    private static readonly Color Charred = new Color(0.14f, 0.13f, 0.12f);
    private static readonly Color WhiteHot = new Color(1f, 0.78f, 0.45f) * 1.4f;
    private static readonly Color Ember = new Color(0.95f, 0.3f, 0.05f);
    private static readonly Color SparkHot = new Color(1f, 0.62f, 0.2f);
    private static readonly Color SparkCold = new Color(0.45f, 0.1f, 0.02f);
    private static readonly Color Fire = new Color(1f, 0.55f, 0.12f);
    private static readonly Color WhiteHotFlash = new Color(1f, 0.94f, 0.78f);
    private static readonly float[] CookOffs = { 0.16f, 0.34f };

    private static readonly Dictionary<Mesh, (Mesh Mesh, Vector3 Centre)[]> Cut = new Dictionary<Mesh, (Mesh, Vector3)[]>();
    private static readonly List<TreadShredDebris> ActiveDebris = new List<TreadShredDebris>();
    private static readonly Stack<TreadShredDebris> SparkPool = new Stack<TreadShredDebris>();
    private static readonly List<TreadShredMark> ActiveMarks = new List<TreadShredMark>();
    private static readonly Stack<TreadShredMark> MarkPool = new Stack<TreadShredMark>();
    private static readonly List<ActiveFlash> ActiveFlashes = new List<ActiveFlash>();
    private static WreckManager manager;
    private static Material sparkMaterial;
    private static bool quitHookRegistered;

    private struct ActiveFlash
    {
        public Light Light;
        public Transform Transform;
        public Vector3 Centre;
        public float Size;
        public float Elapsed;
        public float CookSpike;
        public float DesiredIntensity;
        public int NextCookOff;
        public bool BurnPhaseStarted;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Application.quitting -= DisposeSharedAssets;
        quitHookRegistered = false;
        Cut.Clear();
        ActiveDebris.Clear();
        SparkPool.Clear();
        ActiveMarks.Clear();
        MarkPool.Clear();
        ActiveFlashes.Clear();
        manager = null;
        sparkMaterial = null;
        TreadShredDebris.ResetPropertyBlock();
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
        if (sparkMaterial != null)
        {
            Object.Destroy(sparkMaterial);
            sparkMaterial = null;
        }
        foreach (var entry in Cut)
        {
            var source = entry.Key;
            var fragments = entry.Value;
            if (fragments == null)
                continue;
            for (var i = 0; i < fragments.Length; i++)
            {
                var mesh = fragments[i].Mesh;
                if (mesh != null && mesh != source)
                    Object.Destroy(mesh);
            }
        }
        Cut.Clear();
    }

    public static void Prewarm()
    {
        EnsureManager();
        TreadShredPrimitives.UnitCube();
        SparkMaterial();
        TreadShredDecal.Prewarm();

        var movers = Object.FindObjectsByType<MoveEnemy>(FindObjectsSortMode.None);
        for (var i = 0; i < movers.Length; i++)
            PrewarmTank(movers[i].gameObject);

        var reds = Object.FindObjectsByType<EnemyRed>(FindObjectsSortMode.None);
        for (var i = 0; i < reds.Length; i++)
            PrewarmTank(reds[i].gameObject);
    }

    private static void PrewarmTank(GameObject tank)
    {
        if (tank == null)
            return;
        var parts = TreadShredTankLook.ModelParts(tank);
        if (parts.Count == 0)
            return;
        var hull = parts[0];
        var hullSizeSq = hull.bounds.size.sqrMagnitude;
        for (var i = 1; i < parts.Count; i++)
        {
            var sizeSq = parts[i].bounds.size.sqrMagnitude;
            if (sizeSq > hullSizeSq)
            {
                hull = parts[i];
                hullSizeSq = sizeSq;
            }
        }
        var filter = hull.GetComponent<MeshFilter>();
        if (filter != null && filter.sharedMesh != null)
            Fragments(filter.sharedMesh);
    }

    public static void Spawn(GameObject tank, GameObject explosion)
    {
        var parts = TreadShredTankLook.ModelParts(tank);
        if (parts.Count == 0)
            return;

        var whole = parts[0].bounds;
        var hull = parts[0];
        var hullSizeSq = hull.bounds.size.sqrMagnitude;
        for (var i = 1; i < parts.Count; i++)
        {
            var partBounds = parts[i].bounds;
            whole.Encapsulate(partBounds);
            var sizeSq = partBounds.size.sqrMagnitude;
            if (sizeSq > hullSizeSq)
            {
                hull = parts[i];
                hullSizeSq = sizeSq;
            }
        }
        var ground = TreadShredGround.FloorHeight(whole.min.y);
        var size = Mathf.Max(whole.size.x, whole.size.z);

        for (var i = 0; i < parts.Count; i++)
        {
            var part = parts[i];
            var mesh = part.GetComponent<MeshFilter>().sharedMesh;
            if (part == hull)
            {
                var fragments = Fragments(mesh);
                for (var f = 0; f < fragments.Length; f++)
                {
                    var (fragment, centre) = fragments[f];
                    var piece = Piece(part, fragment, centre, part.name + " fragment");
                    var outward = Outward(piece.transform.position, whole.center);
                    Burn(Fly(piece, ground, outward * Random.Range(2.5f, 6.5f) + Vector3.up * Random.Range(6f, 11f),
                        Random.insideUnitSphere * 540f, Random.Range(3.6f, 4.4f)), part, size);
                }
            }
            else
            {
                var piece = Piece(part, mesh, Vector3.zero, part.name + " wreck");
                var (velocity, spin, delay) = BlownOff();
                Burn(Fly(piece, ground, velocity, spin, 4f, delay), part, size);
            }
        }

        for (var i = 0; i < Sparks; i++)
            Spark(whole.center, ground, size);
        Mark("Tread Shred Scorch", TreadShredDecal.Disc, new Color(0.03f, 0.025f, 0.02f, 0.85f), whole.center, ground, size * 0.6f,
            size * 2.3f, grow: 0.15f, life: 4.5f, fadeFrom: 3.3f);
        Mark("Tread Shred Blast Ring", TreadShredDecal.Ring, new Color(0.45f, 0.38f, 0.3f, 0.6f), whole.center, ground, size * 0.6f,
            size * 3.6f, grow: 0.45f, life: 0.45f, fadeFrom: 0.1f);

        StartBlast(whole.center, size);
    }

    public static void ShellBurst(Vector3 landing)
    {
        var ground = TreadShredGround.FloorHeight(landing.y);
        var point = new Vector3(landing.x, ground, landing.z);
        TreadShredExplosions.PlayGroundBurst(point);
        Mark("Tread Shred Scorch", TreadShredDecal.Disc, new Color(0.02f, 0.016f, 0.014f, 1f), point, ground, 1f, 5.4f,
            grow: 0.12f, life: 4f, fadeFrom: 2.4f);
    }

    internal static void MoveWreckage(Vector3 offset)
    {
        for (var i = 0; i < ActiveDebris.Count; i++)
            ActiveDebris[i].transform.position += offset;
        for (var i = 0; i < ActiveMarks.Count; i++)
            ActiveMarks[i].transform.position += offset;
        for (var i = 0; i < ActiveFlashes.Count; i++)
            ActiveFlashes[i].Transform.position += offset;
    }

    internal static void SetFlashIntensity(float intensity)
    {
        for (var i = 0; i < ActiveFlashes.Count; i++)
            ActiveFlashes[i].Light.intensity = intensity;
    }

    internal static void ClearWreckage()
    {
        for (var i = 0; i < ActiveDebris.Count; i++)
        {
            var debris = ActiveDebris[i];
            if (debris == null)
                continue;
            debris.Registered = false;
            debris.Discard();
        }
        ActiveDebris.Clear();
        for (var i = 0; i < ActiveMarks.Count; i++)
        {
            var mark = ActiveMarks[i];
            if (mark == null)
                continue;
            mark.Registered = false;
            ReleaseMark(mark);
        }
        ActiveMarks.Clear();
        for (var i = 0; i < ActiveFlashes.Count; i++)
        {
            var light = ActiveFlashes[i].Light;
            if (light == null)
                continue;
            light.enabled = false;
            Object.Destroy(light.gameObject);
        }
        ActiveFlashes.Clear();
    }

    internal static void RegisterDebris(TreadShredDebris debris)
    {
        if (debris == null || debris.Registered)
            return;
        EnsureManager();
        debris.Registered = true;
        ActiveDebris.Add(debris);
    }

    internal static void ReleaseSpark(TreadShredDebris spark)
    {
        if (spark == null)
            return;
        if (SparkPool.Count >= MaxPooledSparks)
        {
            Object.Destroy(spark.gameObject);
            return;
        }
        spark.gameObject.SetActive(false);
        SparkPool.Push(spark);
    }

    internal static void RegisterMark(TreadShredMark mark)
    {
        if (mark == null || mark.Registered)
            return;
        EnsureManager();
        mark.Registered = true;
        ActiveMarks.Add(mark);
    }

    internal static void ReleaseMark(TreadShredMark mark)
    {
        if (mark == null)
            return;
        if (MarkPool.Count >= MaxPooledMarks)
        {
            Object.Destroy(mark.gameObject);
            return;
        }
        mark.gameObject.SetActive(false);
        MarkPool.Push(mark);
    }

    private static WreckManager EnsureManager()
    {
        if (manager == null)
            manager = new GameObject("Tread Shred Wreck Pool").AddComponent<WreckManager>();
        return manager;
    }

    private static Vector3 Outward(Vector3 from, Vector3 centre)
    {
        var outward = Flat(from - centre).normalized;
        return outward == Vector3.zero ? Flat(Random.onUnitSphere).normalized : (outward + Flat(Random.insideUnitSphere) * 0.4f).normalized;
    }

    private static GameObject Piece(MeshRenderer part, Mesh mesh, Vector3 centre, string name)
    {
        var piece = new GameObject(name);
        piece.transform.SetPositionAndRotation(part.transform.TransformPoint(centre), part.transform.rotation);
        piece.transform.localScale = part.transform.lossyScale;
        piece.AddComponent<MeshFilter>().sharedMesh = mesh;
        piece.AddComponent<MeshRenderer>().sharedMaterials = part.sharedMaterials;
        return piece;
    }

    internal static (Vector3 Velocity, Vector3 Spin, float Delay) BlownOff()
    {
        var direction = Flat(Random.onUnitSphere).normalized;
        var delay = Random.value < 0.4f ? Random.Range(0.05f, 0.18f) : 0f;
        switch (Random.Range(0, 3))
        {
            case 0:
                return (direction * Random.Range(0.5f, 2f) + Vector3.up * Random.Range(15f, 19f),
                    Vector3.up * Random.Range(600f, 900f) * (Random.value < 0.5f ? -1f : 1f) + Random.insideUnitSphere * 120f, delay);
            case 1:
                return (direction * Random.Range(5f, 8f) + Vector3.up * Random.Range(7f, 10f),
                    Vector3.Cross(Vector3.up, direction) * Random.Range(600f, 900f), delay);
            default:
                return (direction * Random.Range(2.5f, 5f) + Vector3.up * Random.Range(11f, 14f),
                    Random.insideUnitSphere.normalized * Random.Range(600f, 900f), delay);
        }
    }

    private static void Burn(TreadShredDebris debris, MeshRenderer part, float size)
    {
        var paint = part.sharedMaterial != null && part.sharedMaterial.HasProperty("_Color") ? part.sharedMaterial.color : Color.white;
        debris.Smolder(paint, Color.Lerp(Charred, paint, PaintKept), WhiteHot, Ember, size);
    }

    public static void EmberFrom(Vector3 at, float ground, float size)
    {
        var debris = AcquireSpark(at, new Vector3(0.04f, 0.04f, 0.08f) * Mathf.Max(1f, size / 2f));
        debris.Launch(ground, Flat(Random.onUnitSphere).normalized * Random.Range(0.3f, 1.2f) + Vector3.up * Random.Range(2f, 4f),
            Vector3.zero, Gravity, Random.Range(0.5f, 0.9f));
        debris.Rise();
        debris.AlignToFlight();
        debris.CoolFrom(SparkHot, SparkCold, 0.7f);
    }

    private static void Spark(Vector3 centre, float ground, float size)
    {
        var debris = AcquireSpark(centre + Vector3.up * size * 0.2f,
            new Vector3(0.045f, 0.045f, Random.Range(0.1f, 0.18f)) * Mathf.Max(1f, size / 2f));
        var velocity = Flat(Random.onUnitSphere).normalized * Random.Range(9f, 17f) + Vector3.up * Random.Range(3f, 9f);
        debris.Launch(ground, velocity, Vector3.zero, Gravity, Random.Range(0.55f, 0.85f));
        debris.AlignToFlight();
        debris.CoolFrom(SparkHot, SparkCold, 0.6f);
    }

    private static TreadShredDebris AcquireSpark(Vector3 position, Vector3 scale)
    {
        var mesh = TreadShredPrimitives.UnitCube();
        var material = SparkMaterial();
        while (SparkPool.Count > 0)
        {
            var pooled = SparkPool.Pop();
            if (pooled == null)
                continue;
            var t = pooled.transform;
            t.SetPositionAndRotation(position, Quaternion.identity);
            t.localScale = scale;
            pooled.EnsureSparkAssets(mesh, material);
            pooled.gameObject.SetActive(true);
            return pooled;
        }

        var spark = new GameObject("Tread Shred Spark");
        spark.transform.position = position;
        spark.transform.localScale = scale;
        var filter = spark.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        var renderer = spark.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        var debris = spark.AddComponent<TreadShredDebris>();
        debris.InitPooledSpark(filter, renderer);
        return debris;
    }

    private static Material SparkMaterial()
    {
        if (sparkMaterial != null)
            return sparkMaterial;
        RegisterQuitHook();
        var shader = TreadShredShaders.Load("TreadShred/SparkUnlit", "Shaders/TreadShredSparkUnlit", "Sprites/Default", "Unlit/Color");
        sparkMaterial = new Material(shader) { color = Color.white, enableInstancing = true };
        return sparkMaterial;
    }

    private static void Mark(string name, Texture2D shape, Color color, Vector3 centre, float ground, float from, float to,
        float grow, float life, float fadeFrom)
    {
        var material = TreadShredDecal.SharedMaterial(shape, name);
        if (material == null)
            return;
        var mark = AcquireMark(name, material);
        mark.transform.SetPositionAndRotation(
            new Vector3(centre.x, ground + 0.03f, centre.z),
            Quaternion.Euler(90f, Random.Range(0f, 360f), 0f));
        mark.Play(color, from, to, grow, life, fadeFrom);
    }

    private static TreadShredMark AcquireMark(string name, Material material)
    {
        var mesh = TreadShredPrimitives.UnitQuad();
        while (MarkPool.Count > 0)
        {
            var pooled = MarkPool.Pop();
            if (pooled == null)
                continue;
            pooled.gameObject.name = name;
            pooled.EnsureAssets(mesh, material);
            pooled.gameObject.SetActive(true);
            return pooled;
        }

        var quad = new GameObject(name);
        var filter = quad.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        var renderer = quad.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        var mark = quad.AddComponent<TreadShredMark>();
        mark.InitPooled(filter, renderer);
        return mark;
    }

    private static TreadShredDebris Fly(GameObject piece, float ground, Vector3 velocity, Vector3 spin, float life, float delay = 0f)
    {
        var debris = piece.AddComponent<TreadShredDebris>();
        debris.Launch(ground, velocity, spin, Gravity, life, delay);
        return debris;
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    private static (Mesh Mesh, Vector3 Centre)[] Fragments(Mesh mesh)
    {
        if (Cut.TryGetValue(mesh, out var done) && done.Length > 0 && done[0].Mesh != null)
            return done;
        RegisterQuitHook();
        if (!mesh.isReadable)
        {
            Debug.LogWarning("[Wreck] " + mesh.name + " is not readable; it flies as one piece.");
            return Cut[mesh] = new[] { (mesh, Vector3.zero) };
        }
        var bounds = mesh.bounds;
        var axis0 = 0;
        var axis1 = 1;
        var axis2 = 2;
        if (bounds.size[axis1] > bounds.size[axis0])
        {
            var t = axis0;
            axis0 = axis1;
            axis1 = t;
        }
        if (bounds.size[axis2] > bounds.size[axis1])
        {
            var t = axis1;
            axis1 = axis2;
            axis2 = t;
        }
        if (bounds.size[axis1] > bounds.size[axis0])
        {
            var t = axis0;
            axis0 = axis1;
            axis1 = t;
        }

        var positions = new List<Vector3>(mesh.vertices);
        var sourceNormals = mesh.normals;
        var sourceUvs = mesh.uv;
        var normalList = sourceNormals.Length == positions.Count ? new List<Vector3>(sourceNormals) : null;
        var uvList = sourceUvs.Length == positions.Count ? new List<Vector2>(sourceUvs) : null;
        var longest = bounds.size[axis1] / FragmentsAcross * 0.75f;
        var longestSq = longest * longest;
        int Midpoint(int a, int b)
        {
            positions.Add((positions[a] + positions[b]) * 0.5f);
            normalList?.Add(((normalList[a] + normalList[b]) * 0.5f).normalized);
            uvList?.Add((uvList[a] + uvList[b]) * 0.5f);
            return positions.Count - 1;
        }

        var subMeshCount = mesh.subMeshCount;
        var subdivided = new List<int>[subMeshCount];
        var pending = new Stack<(int A, int B, int C, int Depth)>();
        for (var sub = 0; sub < subMeshCount; sub++)
        {
            var source = mesh.GetTriangles(sub);
            subdivided[sub] = new List<int>(source.Length);
            for (var t = 0; t < source.Length; t += 3)
                pending.Push((source[t], source[t + 1], source[t + 2], 0));
            while (pending.Count > 0)
            {
                var (a, b, c, depth) = pending.Pop();
                var edgeSq = Mathf.Max((positions[a] - positions[b]).sqrMagnitude,
                    Mathf.Max((positions[b] - positions[c]).sqrMagnitude, (positions[c] - positions[a]).sqrMagnitude));
                if (edgeSq <= longestSq || depth >= SubdivisionDepth)
                {
                    subdivided[sub].Add(a);
                    subdivided[sub].Add(b);
                    subdivided[sub].Add(c);
                    continue;
                }
                int ab = Midpoint(a, b), bc = Midpoint(b, c), ca = Midpoint(c, a);
                pending.Push((a, ab, ca, depth + 1));
                pending.Push((ab, b, bc, depth + 1));
                pending.Push((ca, bc, c, depth + 1));
                pending.Push((ab, bc, ca, depth + 1));
            }
        }

        var hasNormals = normalList != null && normalList.Count == positions.Count;
        var hasUvs = uvList != null && uvList.Count == positions.Count;
        var minAxis0 = bounds.min[axis0];
        var minAxis1 = bounds.min[axis1];
        var invSize0 = 1f / Mathf.Max(bounds.size[axis0], 1e-5f);
        var invSize1 = 1f / Mathf.Max(bounds.size[axis1], 1e-5f);

        var cells = new Dictionary<int, FragmentCell>(FragmentsAlong * FragmentsAcross);
        for (var sub = 0; sub < subMeshCount; sub++)
        {
            var triangles = subdivided[sub];
            for (var t = 0; t < triangles.Count; t += 3)
            {
                var i0 = triangles[t];
                var i1 = triangles[t + 1];
                var i2 = triangles[t + 2];
                var middle = (positions[i0] + positions[i1] + positions[i2]) * (1f / 3f);
                var c0 = Mathf.Clamp((int)((middle[axis0] - minAxis0) * invSize0 * FragmentsAlong), 0, FragmentsAlong - 1);
                var c1 = Mathf.Clamp((int)((middle[axis1] - minAxis1) * invSize1 * FragmentsAcross), 0, FragmentsAcross - 1);
                var key = c0 * FragmentsAcross + c1;
                if (!cells.TryGetValue(key, out var cell))
                {
                    var subTriangles = new List<int>[subMeshCount];
                    for (var s = 0; s < subMeshCount; s++)
                        subTriangles[s] = new List<int>();
                    cell = new FragmentCell(subTriangles);
                    cells[key] = cell;
                }
                for (var k = 0; k < 3; k++)
                {
                    var index = triangles[t + k];
                    if (!cell.Map.TryGetValue(index, out var mapped))
                    {
                        mapped = cell.Order.Count;
                        cell.Map[index] = mapped;
                        cell.Order.Add(index);
                    }
                    cell.Triangles[sub].Add(mapped);
                }
            }
        }

        var fragments = new (Mesh, Vector3)[cells.Count];
        var fragmentIndex = 0;
        var fragmentName = mesh.name + " fragment";
        foreach (var cell in cells.Values)
        {
            var order = cell.Order;
            var vertexCount = order.Count;
            var sum = Vector3.zero;
            for (var i = 0; i < vertexCount; i++)
                sum += positions[order[i]];
            var centre = sum / vertexCount;

            var fragVertices = new List<Vector3>(vertexCount);
            for (var i = 0; i < vertexCount; i++)
                fragVertices.Add(positions[order[i]] - centre);

            var fragment = new Mesh { name = fragmentName };
            fragment.SetVertices(fragVertices);
            if (hasNormals)
            {
                var fragNormals = new List<Vector3>(vertexCount);
                for (var i = 0; i < vertexCount; i++)
                    fragNormals.Add(normalList[order[i]]);
                fragment.SetNormals(fragNormals);
            }
            if (hasUvs)
            {
                var fragUvs = new List<Vector2>(vertexCount);
                for (var i = 0; i < vertexCount; i++)
                    fragUvs.Add(uvList[order[i]]);
                fragment.SetUVs(0, fragUvs);
            }
            fragment.subMeshCount = subMeshCount;
            for (var sub = 0; sub < subMeshCount; sub++)
                fragment.SetTriangles(cell.Triangles[sub], sub);
            fragment.RecalculateBounds();
            fragment.UploadMeshData(true);
            fragments[fragmentIndex++] = (fragment, centre);
        }
        return Cut[mesh] = fragments;
    }

    private static void StartBlast(Vector3 centre, float size)
    {
        TreadShredExplosions.PlayTankExplosion(centre, size);
        EnsureManager();
        var go = new GameObject("Tread Shred Fire Flash");
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = WhiteHotFlash;
        light.range = size * 5.5f;
        light.intensity = 16f;
        go.transform.position = centre + Vector3.up * size;

        ActiveFlashes.Add(new ActiveFlash
        {
            Light = light,
            Transform = go.transform,
            Centre = centre,
            Size = size,
            Elapsed = 0f,
            CookSpike = 0f,
            DesiredIntensity = 16f,
            NextCookOff = 0,
            BurnPhaseStarted = false
        });
        EnforceFlashLightCap();
    }

    private static void StepFlashes(float dt)
    {
        var count = ActiveFlashes.Count;
        if (count == 0)
            return;

        var totalDuration = FlashPhaseDuration + BurnPhaseDuration;
        for (var i = count - 1; i >= 0; i--)
        {
            var flash = ActiveFlashes[i];
            if (flash.Light == null)
            {
                var last = ActiveFlashes.Count - 1;
                ActiveFlashes[i] = ActiveFlashes[last];
                ActiveFlashes.RemoveAt(last);
                continue;
            }

            flash.Elapsed += dt;
            if (flash.Elapsed < FlashPhaseDuration)
            {
                if (flash.NextCookOff < CookOffs.Length && flash.Elapsed >= CookOffs[flash.NextCookOff])
                {
                    flash.CookSpike = 6.5f;
                    flash.NextCookOff++;
                }
                flash.Light.color = Color.Lerp(WhiteHotFlash, Fire, Mathf.Clamp01(flash.Elapsed / 0.18f));
                flash.DesiredIntensity = 16f * (1f - flash.Elapsed / FlashPhaseDuration) + flash.CookSpike;
                flash.Light.intensity = flash.DesiredIntensity;
                flash.CookSpike = Mathf.MoveTowards(flash.CookSpike, 0f, dt * 42f);
                ActiveFlashes[i] = flash;
            }
            else if (flash.Elapsed < totalDuration)
            {
                if (!flash.BurnPhaseStarted)
                {
                    flash.BurnPhaseStarted = true;
                    flash.Light.color = Fire;
                    flash.Light.range = flash.Size * 4.2f;
                    flash.Transform.position = flash.Centre + Vector3.up * flash.Size * 0.5f;
                }
                var burn = flash.Elapsed - FlashPhaseDuration;
                flash.DesiredIntensity = Random.Range(1.8f, 4.2f) * (1f - burn / BurnPhaseDuration);
                flash.Light.intensity = flash.DesiredIntensity;
                ActiveFlashes[i] = flash;
            }
            else
            {
                Object.Destroy(flash.Light.gameObject);
                var last = ActiveFlashes.Count - 1;
                ActiveFlashes[i] = ActiveFlashes[last];
                ActiveFlashes.RemoveAt(last);
            }
        }

        EnforceFlashLightCap();
    }

    private static void EnforceFlashLightCap()
    {
        var count = ActiveFlashes.Count;
        if (count == 0)
            return;
        if (count <= MaxConcurrentFlashLights)
        {
            for (var i = 0; i < count; i++)
            {
                var light = ActiveFlashes[i].Light;
                if (light != null && !light.enabled)
                    light.enabled = true;
            }
            return;
        }

        var best0 = -1;
        var best1 = -1;
        var val0 = float.NegativeInfinity;
        var val1 = float.NegativeInfinity;
        for (var i = 0; i < count; i++)
        {
            var intensity = ActiveFlashes[i].DesiredIntensity;
            if (intensity > val0)
            {
                val1 = val0;
                best1 = best0;
                val0 = intensity;
                best0 = i;
            }
            else if (intensity > val1)
            {
                val1 = intensity;
                best1 = i;
            }
        }

        for (var i = 0; i < count; i++)
        {
            var light = ActiveFlashes[i].Light;
            if (light != null)
                light.enabled = i == best0 || i == best1;
        }
    }

    private readonly struct FragmentCell
    {
        public readonly Dictionary<int, int> Map;
        public readonly List<int> Order;
        public readonly List<int>[] Triangles;

        public FragmentCell(List<int>[] triangles)
        {
            Map = new Dictionary<int, int>();
            Order = new List<int>();
            Triangles = triangles;
        }
    }

    private sealed class WreckManager : MonoBehaviour
    {
        private void Update()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            var debrisCount = ActiveDebris.Count;
            for (var i = debrisCount - 1; i >= 0; i--)
            {
                var debris = ActiveDebris[i];
                if (debris == null || !debris.Step(dt))
                {
                    if (debris != null)
                        debris.Registered = false;
                    var last = ActiveDebris.Count - 1;
                    ActiveDebris[i] = ActiveDebris[last];
                    ActiveDebris.RemoveAt(last);
                }
            }

            var markCount = ActiveMarks.Count;
            for (var i = markCount - 1; i >= 0; i--)
            {
                var mark = ActiveMarks[i];
                if (mark == null || !mark.Step(dt))
                {
                    if (mark != null)
                        mark.Registered = false;
                    var last = ActiveMarks.Count - 1;
                    ActiveMarks[i] = ActiveMarks[last];
                    ActiveMarks.RemoveAt(last);
                }
            }

            StepFlashes(dt);
        }

        private void OnDestroy()
        {
            if (manager == this)
            {
                manager = null;
                for (var i = 0; i < ActiveDebris.Count; i++)
                {
                    if (ActiveDebris[i] != null)
                        ActiveDebris[i].Registered = false;
                }
                ActiveDebris.Clear();
                SparkPool.Clear();
                for (var i = 0; i < ActiveMarks.Count; i++)
                {
                    if (ActiveMarks[i] != null)
                        ActiveMarks[i].Registered = false;
                }
                ActiveMarks.Clear();
                MarkPool.Clear();
                ActiveFlashes.Clear();
            }
        }
    }
}

public sealed class TreadShredDebris : MonoBehaviour
{
    private const float WhiteHotSeconds = 0.2f;
    private const float CoolingSeconds = 1f;
    private const float EmberSeconds = 1.8f;
    private const float GlowFirst = 0.5f;
    private const float GlowLast = 0.2f;
    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static MaterialPropertyBlock propertyBlock;

    internal bool Registered;

    private bool pooled;
    private MeshFilter sparkFilter;
    private float ground;
    private Vector3 velocity;
    private Vector3 spin;
    private float gravity;
    private float life;
    private float age;
    private int spawnFrame;
    private bool alongFlight;
    private Vector3 scale;
    private Material[] cooling;
    private bool[] hasEmission;
    private bool usePropertyBlock;
    private Color hotColor;
    private Color coldColor;
    private float coolSeconds;
    private Renderer drawn;
    private float delay;
    private bool rising;
    private bool smoldering;
    private Color paint;
    private Color scorched;
    private Color ember;
    private float phase;
    private float nextEmber;
    private float size;

    internal static void ResetPropertyBlock()
    {
        propertyBlock = null;
    }

    internal void InitPooledSpark(MeshFilter filter, MeshRenderer renderer)
    {
        pooled = true;
        sparkFilter = filter;
        drawn = renderer;
    }

    internal void EnsureSparkAssets(Mesh mesh, Material material)
    {
        if (sparkFilter != null && sparkFilter.sharedMesh != mesh)
            sparkFilter.sharedMesh = mesh;
        if (drawn != null && drawn.sharedMaterial != material)
            drawn.sharedMaterial = material;
    }

    public void Launch(float groundY, Vector3 launch, Vector3 turn, float fall, float seconds, float wait = 0f)
    {
        ground = groundY;
        velocity = launch;
        spin = turn;
        gravity = fall;
        life = seconds;
        age = 0f;
        spawnFrame = Time.frameCount;
        delay = wait;
        alongFlight = false;
        rising = false;
        smoldering = false;
        usePropertyBlock = false;
        scale = transform.localScale;
        if (drawn == null)
            drawn = GetComponent<Renderer>();
        TreadShredWreck.RegisterDebris(this);
    }

    public void Rise() => rising = true;

    public void Smolder(Color ownPaint, Color scorchedPaint, Color whiteHot, Color glow, float pieceSize)
    {
        cooling = drawn.materials;
        hasEmission = new bool[cooling.Length];
        for (var i = 0; i < cooling.Length; i++)
        {
            cooling[i].EnableKeyword("_EMISSION");
            hasEmission[i] = cooling[i].HasProperty(EmissionColor);
        }
        paint = ownPaint;
        hotColor = whiteHot;
        scorched = scorchedPaint;
        ember = glow;
        smoldering = true;
        size = pieceSize;
        phase = Random.Range(0f, 10f);
        nextEmber = Random.Range(0.15f, 0.35f);
    }

    public void AlignToFlight() => alongFlight = true;

    public void CoolFrom(Color hot, Color cold, float seconds)
    {
        usePropertyBlock = true;
        hotColor = hot;
        coldColor = cold;
        coolSeconds = seconds;
        ApplyBlockColor(hot);
    }

    private void ApplyBlockColor(Color color)
    {
        if (propertyBlock == null)
            propertyBlock = new MaterialPropertyBlock();
        propertyBlock.Clear();
        propertyBlock.SetColor(ColorId, color);
        drawn.SetPropertyBlock(propertyBlock);
    }

    internal bool Step(float dt)
    {
        if (Time.frameCount == spawnFrame)
            return true;
        age += dt;
        var fade = life - age;
        var sinking = !alongFlight && fade < 0.6f;
        if (smoldering)
            Glow();
        if (age < delay)
            return true;
        velocity = sinking ? Vector3.zero : rising ? velocity : velocity + Vector3.down * gravity * dt;
        transform.position += velocity * dt;
        if (alongFlight && velocity.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.LookRotation(velocity);
        else
            transform.Rotate(spin * dt, Space.World);

        var below = alongFlight
            ? ground - (transform.position.y - scale.y * 0.5f)
            : ground - drawn.bounds.min.y;
        if (!sinking && below > 0f)
        {
            transform.position += Vector3.up * below;
            if (velocity.y < -2f)
            {
                velocity = new Vector3(velocity.x * 0.5f, -velocity.y * 0.3f, velocity.z * 0.5f);
                spin *= 0.5f;
            }
            else
            {
                velocity = new Vector3(velocity.x * 0.8f, 0f, velocity.z * 0.8f);
                spin *= 0.8f;
            }
        }

        if (usePropertyBlock)
            ApplyBlockColor(Color.Lerp(hotColor, coldColor, Mathf.Clamp01(age / coolSeconds)));

        if (alongFlight)
            transform.localScale = scale * Mathf.Clamp01(fade / life * 2f);
        else if (sinking)
            transform.position += Vector3.down * dt * 0.8f;
        if (age >= life)
        {
            Discard();
            return false;
        }
        return true;
    }

    internal void Discard()
    {
        if (pooled)
        {
            TreadShredWreck.ReleaseSpark(this);
            return;
        }
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    private void Glow()
    {
        var cooled = Mathf.Clamp01((age - WhiteHotSeconds) / CoolingSeconds);
        var smolder = Mathf.Lerp(GlowFirst, GlowLast, Mathf.Clamp01(age / life));
        var flicker = 0.65f + 0.35f * Mathf.Sin(age * 9f + phase) * Mathf.Sin(age * 3.7f + phase * 2f);
        var surface = Color.Lerp(paint, scorched, cooled);
        var heat = Color.Lerp(hotColor, ember * (smolder * flicker), cooled);
        surface.a = paint.a;
        for (var i = 0; i < cooling.Length; i++)
        {
            var material = cooling[i];
            material.SetColor(ColorId, surface);
            if (hasEmission[i])
                material.SetColor(EmissionColor, heat);
        }

        if (age < EmberSeconds && age >= nextEmber)
        {
            nextEmber = age + Random.Range(0.25f, 0.45f);
            TreadShredWreck.EmberFrom(drawn.bounds.center + Vector3.up * drawn.bounds.extents.y, ground, size);
        }
    }

    private void OnDestroy()
    {
        Registered = false;
        if (cooling == null)
            return;
        for (var i = 0; i < cooling.Length; i++)
        {
            if (cooling[i] != null)
                Destroy(cooling[i]);
        }
        cooling = null;
        hasEmission = null;
    }
}

public sealed class TreadShredMark : MonoBehaviour
{
    internal bool Registered;

    private bool pooled;
    private MeshFilter meshFilter;
    private float from;
    private float to;
    private float grow;
    private float life;
    private float fadeFrom;
    private float age;
    private Renderer drawn;
    private Color baseColor;

    internal void InitPooled(MeshFilter filter, MeshRenderer renderer)
    {
        pooled = true;
        meshFilter = filter;
        drawn = renderer;
    }

    internal void EnsureAssets(Mesh mesh, Material material)
    {
        if (meshFilter != null && meshFilter.sharedMesh != mesh)
            meshFilter.sharedMesh = mesh;
        if (drawn != null && drawn.sharedMaterial != material)
            drawn.sharedMaterial = material;
    }

    public void Play(Color color, float startSize, float endSize, float spread, float seconds, float fadeAfter)
    {
        baseColor = color;
        from = startSize;
        to = endSize;
        grow = spread;
        life = seconds;
        fadeFrom = fadeAfter;
        age = 0f;
        if (drawn == null)
            drawn = GetComponent<Renderer>();
        transform.localScale = Vector3.one * from;
        if (drawn != null)
            TreadShredDecal.SetColor(drawn, color);
        TreadShredWreck.RegisterMark(this);
    }

    internal bool Step(float dt)
    {
        age += dt;
        if (age >= life)
        {
            if (pooled)
                TreadShredWreck.ReleaseMark(this);
            else
                Destroy(gameObject);
            return false;
        }
        var t = Mathf.Clamp01(age / grow);
        transform.localScale = Vector3.one * Mathf.Lerp(from, to, 1f - (1f - t) * (1f - t));
        var color = baseColor;
        color.a = age < fadeFrom ? baseColor.a : baseColor.a * (1f - (age - fadeFrom) / (life - fadeFrom));
        TreadShredDecal.SetColor(drawn, color);
        return true;
    }

    private void OnDestroy()
    {
        Registered = false;
    }
}
