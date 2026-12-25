using System.Collections.Generic;
using UnityEngine;

public static class TreadShredFloraBuilder
{
    public static string SecondaryShrubResourceForGround(int ground)
    {
        switch (ground)
        {
            case 1:
                return "Flora/shrub-juniper";
            case 2:
                return null;
            case 3:
                return "Flora/shrub-yucca";
            case 4:
                return "Flora/shrub-mountainpine";
            case 5:
                return "Flora/accent-agave";
            case 6:
                return null;
            case 7:
                return null;
            default:
                return "Flora/shrub-chaparral";
        }
    }

    public static float SecondaryShrubHeightRatioForGround(int ground)
    {
        switch (ground)
        {
            case 1:
                return 0.80f;
            case 3:
                return 1.04f;
            case 4:
                return 0.78f;
            case 5:
                return 0.84f;
            default:
                return 0.76f;
        }
    }

    public static void AppendVolumetricShrub(
        List<Vector3> verts,
        List<Vector3> normals,
        List<Vector2> uvs,
        List<Color32> cols,
        List<int> tris,
        Vector3 worldPos,
        float width,
        float height,
        Color tint,
        ref uint rngState,
        int branchCards = 4,
        int crownCaps = 2)
    {
        if (branchCards < 1)
            branchCards = 1;

        var baseYaw = NextRange(ref rngState, 0f, Mathf.PI * 2f);
        var halfW = width * 0.5f;
        var baseY = worldPos.y - NextRange(ref rngState, 0.15f, 0.22f);
        var clusterLeanX = NextRange(ref rngState, -0.12f, 0.12f) * height;
        var clusterLeanZ = NextRange(ref rngState, -0.12f, 0.12f) * height;
        var canopyCenter = new Vector3(
            worldPos.x + clusterLeanX * 0.30f,
            baseY + height * 0.30f,
            worldPos.z + clusterLeanZ * 0.30f);
        var minNormalUp = height * 0.16f;

        for (var p = 0; p < branchCards; p++)
        {
            var lobeAzimuth = baseYaw + p * (Mathf.PI * 2f / branchCards) + NextRange(ref rngState, -0.28f, 0.28f);
            var radialOutX = Mathf.Cos(lobeAzimuth);
            var radialOutZ = Mathf.Sin(lobeAzimuth);

            var offsetDist = width * NextRange(ref rngState, 0.09f, 0.16f);
            var cardYaw = lobeAzimuth + Mathf.PI * 0.5f + NextRange(ref rngState, -0.36f, 0.36f);
            var planeHalfW = halfW * NextRange(ref rngState, 0.76f, 1.08f);
            var planeH = height * NextRange(ref rngState, 0.80f, 1.12f);
            var planeBaseY = baseY + NextRange(ref rngState, -0.04f, 0.01f);

            var dx = Mathf.Cos(cardYaw) * planeHalfW;
            var dz = Mathf.Sin(cardYaw) * planeHalfW;
            var outwardTilt = planeH * NextRange(ref rngState, 0.20f, 0.34f);
            var leftH = planeH * NextRange(ref rngState, 0.92f, 1.06f);
            var rightH = planeH * NextRange(ref rngState, 0.92f, 1.06f);
            var flipU = (p & 1) == 1;

            var cardShade = NextRange(ref rngState, 0.88f, 1.06f);
            var warmShift = NextRange(ref rngState, -0.04f, 0.05f);
            var topCol = (Color32)new Color(
                Mathf.Clamp01((tint.r + warmShift) * 1.03f * cardShade),
                Mathf.Clamp01(tint.g * 1.02f * cardShade),
                Mathf.Clamp01((tint.b - warmShift * 0.45f) * 0.99f * cardShade),
                1f);
            var rootCol = (Color32)new Color(
                Mathf.Clamp01(tint.r * 0.38f * cardShade),
                Mathf.Clamp01(tint.g * 0.37f * cardShade),
                Mathf.Clamp01(tint.b * 0.34f * cardShade),
                1f);

            var cx = worldPos.x + radialOutX * offsetDist;
            var cz = worldPos.z + radialOutZ * offsetDist;
            var topShiftX = radialOutX * outwardTilt + clusterLeanX;
            var topShiftZ = radialOutZ * outwardTilt + clusterLeanZ;

            var v0 = new Vector3(cx - dx, planeBaseY, cz - dz);
            var v1 = new Vector3(cx + dx, planeBaseY, cz + dz);
            var v2 = new Vector3(cx + dx + topShiftX, planeBaseY + rightH, cz + dz + topShiftZ);
            var v3 = new Vector3(cx - dx + topShiftX, planeBaseY + leftH, cz - dz + topShiftZ);

            var start = verts.Count;
            verts.Add(v0);
            verts.Add(v1);
            verts.Add(v2);
            verts.Add(v3);

            normals.Add(ComputeSphericalNormal(v0, canopyCenter, minNormalUp));
            normals.Add(ComputeSphericalNormal(v1, canopyCenter, minNormalUp));
            normals.Add(ComputeSphericalNormal(v2, canopyCenter, height * 0.28f));
            normals.Add(ComputeSphericalNormal(v3, canopyCenter, height * 0.28f));

            uvs.Add(new Vector2(flipU ? 1f : 0f, 0f));
            uvs.Add(new Vector2(flipU ? 0f : 1f, 0f));
            uvs.Add(new Vector2(flipU ? 0f : 1f, 1f));
            uvs.Add(new Vector2(flipU ? 1f : 0f, 1f));

            cols.Add(rootCol);
            cols.Add(rootCol);
            cols.Add(topCol);
            cols.Add(topCol);

            tris.Add(start);
            tris.Add(start + 2);
            tris.Add(start + 1);
            tris.Add(start);
            tris.Add(start + 3);
            tris.Add(start + 2);
        }

        for (var cIdx = 0; cIdx < crownCaps; cIdx++)
        {
            var capYaw = baseYaw + 0.55f + cIdx * (Mathf.PI / Mathf.Max(1, crownCaps)) + NextRange(ref rngState, -0.35f, 0.35f);
            var capRadius = halfW * (cIdx == 0 ? NextRange(ref rngState, 0.68f, 0.84f) : NextRange(ref rngState, 0.54f, 0.72f));
            var cosY = Mathf.Cos(capYaw) * capRadius;
            var sinY = Mathf.Sin(capYaw) * capRadius;
            var capY = baseY + height * (cIdx == 0 ? NextRange(ref rngState, 0.52f, 0.62f) : NextRange(ref rngState, 0.64f, 0.76f));
            var pitch = height * NextRange(ref rngState, 0.16f, 0.28f);
            var domeLift = height * NextRange(ref rngState, 0.14f, 0.22f);
            var capOffX = clusterLeanX * 0.55f + NextRange(ref rngState, -0.09f, 0.09f) * width;
            var capOffZ = clusterLeanZ * 0.55f + NextRange(ref rngState, -0.09f, 0.09f) * width;
            var flipU = (cIdx & 1) == 1;

            var crownShade = NextRange(ref rngState, 0.90f, 1.06f);
            var crownLowCol = (Color32)new Color(
                Mathf.Clamp01(tint.r * 0.82f * crownShade),
                Mathf.Clamp01(tint.g * 0.82f * crownShade),
                Mathf.Clamp01(tint.b * 0.79f * crownShade),
                1f);
            var crownPeakCol = (Color32)new Color(
                Mathf.Clamp01(tint.r * 1.06f * crownShade),
                Mathf.Clamp01(tint.g * 1.05f * crownShade),
                Mathf.Clamp01(tint.b * 1.01f * crownShade),
                1f);

            var cx = worldPos.x + capOffX;
            var cz = worldPos.z + capOffZ;

            var v0 = new Vector3(cx - cosY + sinY, capY - pitch, cz - sinY - cosY);
            var v1 = new Vector3(cx + sinY, capY - pitch * 0.45f + domeLift * 0.65f, cz - cosY);
            var v2 = new Vector3(cx + cosY + sinY, capY - pitch * 0.88f, cz + sinY - cosY);
            var v3 = new Vector3(cx - cosY - sinY, capY + pitch * 0.86f, cz - sinY + cosY);
            var v4 = new Vector3(cx - sinY, capY + pitch * 0.94f + domeLift, cz + cosY);
            var v5 = new Vector3(cx + cosY - sinY, capY + pitch, cz + sinY + cosY);

            var start = verts.Count;
            verts.Add(v0);
            verts.Add(v1);
            verts.Add(v2);
            verts.Add(v3);
            verts.Add(v4);
            verts.Add(v5);

            normals.Add(ComputeSphericalNormal(v0, canopyCenter, height * 0.42f));
            normals.Add(ComputeSphericalNormal(v1, canopyCenter, height * 0.56f));
            normals.Add(ComputeSphericalNormal(v2, canopyCenter, height * 0.42f));
            normals.Add(ComputeSphericalNormal(v3, canopyCenter, height * 0.54f));
            normals.Add(ComputeSphericalNormal(v4, canopyCenter, height * 0.72f));
            normals.Add(ComputeSphericalNormal(v5, canopyCenter, height * 0.54f));

            var uLeft = flipU ? 0.92f : 0.08f;
            var uMid = 0.50f;
            var uRight = flipU ? 0.08f : 0.92f;
            uvs.Add(new Vector2(uLeft, 0.28f));
            uvs.Add(new Vector2(uMid, 0.32f));
            uvs.Add(new Vector2(uRight, 0.28f));
            uvs.Add(new Vector2(uLeft, 0.95f));
            uvs.Add(new Vector2(uMid, 0.98f));
            uvs.Add(new Vector2(uRight, 0.95f));

            cols.Add(crownLowCol);
            cols.Add(crownPeakCol);
            cols.Add(crownLowCol);
            cols.Add(crownLowCol);
            cols.Add(crownPeakCol);
            cols.Add(crownLowCol);

            tris.Add(start);
            tris.Add(start + 4);
            tris.Add(start + 1);
            tris.Add(start);
            tris.Add(start + 3);
            tris.Add(start + 4);

            tris.Add(start + 1);
            tris.Add(start + 5);
            tris.Add(start + 2);
            tris.Add(start + 1);
            tris.Add(start + 4);
            tris.Add(start + 5);
        }
    }

    public static void AppendMultiBladeGrassTuft(
        List<Vector3> verts,
        List<Vector3> normals,
        List<Vector2> uvs,
        List<Color32> cols,
        List<int> tris,
        Vector3 worldPos,
        float width,
        float height,
        float leanX,
        float leanZ,
        Color tint,
        ref uint rngState)
    {
        const int bladePlanes = 5;
        var baseYaw = NextRange(ref rngState, 0f, Mathf.PI * 2f);
        var halfW = width * 0.5f;
        var baseY = worldPos.y - NextRange(ref rngState, 0.14f, 0.19f);
        var tuftCenter = new Vector3(worldPos.x, baseY - height * 0.12f, worldPos.z);
        var maturity = NextRange(ref rngState, 0f, 1f);

        var rootCol = (Color32)new Color(
            Mathf.Clamp01(tint.r * 0.40f),
            Mathf.Clamp01(tint.g * 0.43f),
            Mathf.Clamp01(tint.b * 0.35f),
            1f);
        var coreCol = (Color32)new Color(
            Mathf.Clamp01(tint.r * Mathf.Lerp(0.86f, 0.95f, maturity * 0.55f)),
            Mathf.Clamp01(tint.g * Mathf.Lerp(0.98f, 0.92f, maturity * 0.55f)),
            Mathf.Clamp01(tint.b * Mathf.Lerp(0.78f, 0.74f, maturity * 0.55f)),
            1f);
        var tipCol = (Color32)new Color(
            Mathf.Clamp01(tint.r * Mathf.Lerp(1.00f, 1.12f, maturity)),
            Mathf.Clamp01(tint.g * Mathf.Lerp(1.02f, 0.98f, maturity)),
            Mathf.Clamp01(tint.b * Mathf.Lerp(0.84f, 0.70f, maturity)),
            1f);

        for (var p = 0; p < bladePlanes; p++)
        {
            var spokeAngle = baseYaw + p * (Mathf.PI * 2f / bladePlanes) + NextRange(ref rngState, -0.24f, 0.24f);
            var outX = Mathf.Cos(spokeAngle);
            var outZ = Mathf.Sin(spokeAngle);
            var cardYaw = spokeAngle + Mathf.PI * 0.5f + NextRange(ref rngState, -0.22f, 0.22f);

            var planeHalfW = halfW * NextRange(ref rngState, 0.76f, 1.12f);
            var planeH = height * NextRange(ref rngState, 0.80f, 1.18f);
            var rootOffset = width * NextRange(ref rngState, 0.04f, 0.11f);
            var archOut = planeH * NextRange(ref rngState, 0.24f, 0.44f);
            var droop = planeH * NextRange(ref rngState, 0.04f, 0.11f);
            var flipU = (p & 1) == 1;

            var dx = Mathf.Cos(cardYaw) * planeHalfW;
            var dz = Mathf.Sin(cardYaw) * planeHalfW;
            var cx = worldPos.x + outX * rootOffset;
            var cz = worldPos.z + outZ * rootOffset;

            var midShiftX = outX * (archOut * 0.42f) + leanX * (planeH * 0.45f);
            var midShiftZ = outZ * (archOut * 0.42f) + leanZ * (planeH * 0.45f);
            var tipShiftX = outX * archOut + leanX * planeH;
            var tipShiftZ = outZ * archOut + leanZ * planeH;

            var midY = baseY + planeH * 0.54f;
            var tipY = baseY + planeH - droop;

            var v0 = new Vector3(cx - dx * 0.78f, baseY, cz - dz * 0.78f);
            var v1 = new Vector3(cx + dx * 0.78f, baseY, cz + dz * 0.78f);
            var v2 = new Vector3(cx - dx * 0.96f + midShiftX, midY, cz - dz * 0.96f + midShiftZ);
            var v3 = new Vector3(cx + dx * 0.96f + midShiftX, midY, cz + dz * 0.96f + midShiftZ);
            var v4 = new Vector3(cx - dx + tipShiftX, tipY, cz - dz + tipShiftZ);
            var v5 = new Vector3(cx + dx + tipShiftX, tipY, cz + dz + tipShiftZ);

            var start = verts.Count;
            verts.Add(v0);
            verts.Add(v1);
            verts.Add(v2);
            verts.Add(v3);
            verts.Add(v4);
            verts.Add(v5);

            normals.Add(ComputeSphericalNormal(v0, tuftCenter, planeH * 0.56f));
            normals.Add(ComputeSphericalNormal(v1, tuftCenter, planeH * 0.56f));
            normals.Add(ComputeSphericalNormal(v2, tuftCenter, planeH * 0.78f));
            normals.Add(ComputeSphericalNormal(v3, tuftCenter, planeH * 0.78f));
            normals.Add(ComputeSphericalNormal(v4, tuftCenter, planeH * 0.94f));
            normals.Add(ComputeSphericalNormal(v5, tuftCenter, planeH * 0.94f));

            var u0 = flipU ? 1f : 0f;
            var u1 = flipU ? 0f : 1f;
            uvs.Add(new Vector2(u0, 0f));
            uvs.Add(new Vector2(u1, 0f));
            uvs.Add(new Vector2(u0, 0.52f));
            uvs.Add(new Vector2(u1, 0.52f));
            uvs.Add(new Vector2(u0, 1f));
            uvs.Add(new Vector2(u1, 1f));

            cols.Add(rootCol);
            cols.Add(rootCol);
            cols.Add(coreCol);
            cols.Add(coreCol);
            cols.Add(tipCol);
            cols.Add(tipCol);

            tris.Add(start);
            tris.Add(start + 3);
            tris.Add(start + 1);
            tris.Add(start);
            tris.Add(start + 2);
            tris.Add(start + 3);

            tris.Add(start + 2);
            tris.Add(start + 5);
            tris.Add(start + 3);
            tris.Add(start + 2);
            tris.Add(start + 4);
            tris.Add(start + 5);
        }
    }

    private static Vector3 ComputeSphericalNormal(Vector3 vertexPos, Vector3 volumetricCenter, float minUp)
    {
        var n = vertexPos - volumetricCenter;
        n.y = Mathf.Max(n.y * 1.18f, minUp);
        return n.sqrMagnitude > 1e-5f ? n.normalized : Vector3.up;
    }

    private static float NextRange(ref uint state, float min, float max)
    {
        return min + (max - min) * NextUnit(ref state);
    }

    private static float NextUnit(ref uint state)
    {
        unchecked
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state & 0x00FFFFFFu) / 16777215f;
        }
    }
}
