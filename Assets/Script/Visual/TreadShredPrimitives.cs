using UnityEngine;

public static class TreadShredPrimitives
{
    private static Mesh unitCube;
    private static Mesh unitQuad;
    private static bool quitHookRegistered;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Application.quitting -= Dispose;
        quitHookRegistered = false;
        unitCube = null;
        unitQuad = null;
    }

    public static Mesh UnitCube()
    {
        if (unitCube != null)
            return unitCube;
        RegisterQuitHook();
        const float h = 0.5f;
        unitCube = new Mesh
        {
            name = "Cube",
            vertices = new[]
            {
                new Vector3(-h, -h,  h), new Vector3( h, -h,  h), new Vector3( h,  h,  h), new Vector3(-h,  h,  h),
                new Vector3( h, -h, -h), new Vector3(-h, -h, -h), new Vector3(-h,  h, -h), new Vector3( h,  h, -h),
                new Vector3(-h,  h,  h), new Vector3( h,  h,  h), new Vector3( h,  h, -h), new Vector3(-h,  h, -h),
                new Vector3(-h, -h, -h), new Vector3( h, -h, -h), new Vector3( h, -h,  h), new Vector3(-h, -h,  h),
                new Vector3(-h, -h, -h), new Vector3(-h, -h,  h), new Vector3(-h,  h,  h), new Vector3(-h,  h, -h),
                new Vector3( h, -h,  h), new Vector3( h, -h, -h), new Vector3( h,  h, -h), new Vector3( h,  h,  h)
            },
            normals = new[]
            {
                Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward,
                Vector3.back, Vector3.back, Vector3.back, Vector3.back,
                Vector3.up, Vector3.up, Vector3.up, Vector3.up,
                Vector3.down, Vector3.down, Vector3.down, Vector3.down,
                Vector3.left, Vector3.left, Vector3.left, Vector3.left,
                Vector3.right, Vector3.right, Vector3.right, Vector3.right
            },
            triangles = new[]
            {
                 0,  1,  2,  0,  2,  3,
                 4,  5,  6,  4,  6,  7,
                 8,  9, 10,  8, 10, 11,
                12, 13, 14, 12, 14, 15,
                16, 17, 18, 16, 18, 19,
                20, 21, 22, 20, 22, 23
            }
        };
        unitCube.RecalculateBounds();
        unitCube.UploadMeshData(true);
        return unitCube;
    }

    public static Mesh UnitQuad()
    {
        if (unitQuad != null)
            return unitQuad;
        RegisterQuitHook();
        unitQuad = new Mesh
        {
            name = "Quad",
            vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f)
            },
            normals = new[] { -Vector3.forward, -Vector3.forward, -Vector3.forward, -Vector3.forward },
            uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) },
            triangles = new[] { 0, 2, 1, 2, 3, 1 }
        };
        unitQuad.RecalculateBounds();
        unitQuad.UploadMeshData(true);
        return unitQuad;
    }

    private static void RegisterQuitHook()
    {
        if (quitHookRegistered)
            return;
        quitHookRegistered = true;
        Application.quitting += Dispose;
    }

    private static void Dispose()
    {
        if (unitCube != null)
        {
            Object.Destroy(unitCube);
            unitCube = null;
        }
        if (unitQuad != null)
        {
            Object.Destroy(unitQuad);
            unitQuad = null;
        }
    }
}
