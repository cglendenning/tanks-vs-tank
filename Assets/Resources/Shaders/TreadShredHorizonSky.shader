Shader "TreadShred/HorizonSky"
{
    Properties
    {
        _HorizonColor ("Horizon Color", Color) = (0.96, 0.54, 0.22, 1)
        _MidSkyColor ("Mid Sky Color", Color) = (0.55, 0.23, 0.29, 1)
        _ZenithColor ("Zenith Color", Color) = (0.10, 0.11, 0.22, 1)
        _GroundColor ("Ground Color", Color) = (0.28, 0.20, 0.14, 1)
        _CloudTint ("Cloud Tint", Color) = (0.36, 0.22, 0.24, 1)
        _CloudRimColor ("Cloud Rim Color", Color) = (1.0, 0.72, 0.36, 1)
        _SunColor ("Sun Or Moon Color", Color) = (1.0, 0.88, 0.62, 1)
        _SunDir ("Sun Or Moon Direction", Vector) = (-0.28, 0.11, 0.95, 0)
        _SunParams ("Disc, Halo, Glow, Stars", Vector) = (0.9992, 52.0, 0.78, 0.0)
        _MoonParams ("MoonVisible, MoonGlow, StarBoost, MilkyWayBoost", Vector) = (1.0, 0.0, 1.0, 1.0)
        _CloudSpeed ("Drift Speed", Float) = 0.014
    }
    SubShader
    {
        Tags { "Queue" = "Geometry+5" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Pass
        {
            ZWrite Off
            ZTest LEqual
            Cull Back
            Fog { Mode Off }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _HorizonColor;
            fixed4 _MidSkyColor;
            fixed4 _ZenithColor;
            fixed4 _GroundColor;
            fixed4 _CloudTint;
            fixed4 _CloudRimColor;
            fixed4 _SunColor;
            float4 _SunDir;
            float4 _SunParams;
            float4 _MoonParams;
            float _CloudSpeed;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
                float4 phases : TEXCOORD1;
            };

            float Hash21(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float ValueNoise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float CloudFbm(float2 p)
            {
                float v = 0.0;
                v += ValueNoise2D(p) * 0.52;
                v += ValueNoise2D(p * 2.07 + float2(5.3, 1.7)) * 0.28;
                v += ValueNoise2D(p * 4.19 + float2(-2.9, 6.1)) * 0.14;
                v += ValueNoise2D(p * 8.31 + float2(3.4, -4.8)) * 0.06;
                return v;
            }

            float CloudFbmFast(float2 p)
            {
                return ValueNoise2D(p) * 0.65 + ValueNoise2D(p * 2.13 + float2(4.7, -2.3)) * 0.35;
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = normalize(v.vertex.xyz);
                float t = _Time.y * _CloudSpeed;
                o.phases = float4(
                    t * 0.65,
                    t * 1.15,
                    frac(_Time.y * 0.22) * 6.2831853,
                    _Time.y * 0.35);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float h = dir.y;
                float az = atan2(dir.x, dir.z);

                half midT = (half)smoothstep(-0.005, 0.072, h);
                half zenT = (half)smoothstep(0.052, 0.22, h);
                half downT = (half)saturate(-h * 6.5);

                half3 sky = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, midT);
                sky = lerp(sky, _ZenithColor.rgb, zenT);
                sky = lerp(sky, _GroundColor.rgb, downT);

                float3 sunDir = normalize(_SunDir.xyz);
                float sunDot = saturate(dot(dir, sunDir));
                float discEdge = _SunParams.x;
                float sunDisc = smoothstep(discEdge - 0.00055, discEdge + 0.00028, sunDot);
                float discRadius = sqrt(max(0.00001, 1.0 - discEdge * discEdge));

                float3 sunRight = normalize(cross(float3(0.0, 1.0, 0.0), sunDir));
                float3 sunUp = cross(sunDir, sunRight);
                float2 orbLocal = float2(dot(dir, sunRight), dot(dir, sunUp)) / max(discRadius, 0.001);

                half tightHalo = (half)(pow(max(sunDot, 0.0001), _SunParams.y) * _SunParams.z);

                float isNight = step(0.01, _SunParams.w);
                float moonVis = step(0.5, _MoonParams.x);
                float moonGlow = max(0.0, _MoonParams.y) * moonVis;
                float starBoost = max(0.0, _MoonParams.z);
                float milkyBoost = max(0.0, _MoonParams.w);

                if (isNight > 0.5)
                {
                    float effectiveDisc = sunDisc * moonVis;
                    float moonWash = lerp(1.0, saturate(1.0 - pow(max(sunDot, 0.0001), 6.5) * (0.52 + 0.36 * moonGlow)), moonVis);

                    if (moonVis > 0.5)
                    {
                        float moonAzBias = 0.62 + 0.38 * pow(max(sunDot, 0.0001), 2.0);
                        half moonMist = (half)(exp(-abs(h - 0.018) * 11.5) * smoothstep(-0.04, 0.014, h) * (0.10 + 0.16 * moonGlow) * moonAzBias);
                        sky += lerp(_HorizonColor.rgb, _CloudRimColor.rgb, (half)0.55) * moonMist;

                        half wideScatter = (half)(pow(max(sunDot, 0.0001), 3.6) * (0.06 + 0.11 * moonGlow) * smoothstep(-0.03, 0.08, h));
                        half midHalo = (half)(pow(max(sunDot, 0.0001), 18.0) * (0.10 + 0.16 * moonGlow));
                        half innerCorona = (half)(pow(max(sunDot, 0.0001), 110.0) * (0.18 + 0.22 * moonGlow));

                        sky += _CloudRimColor.rgb * half3(0.72, 0.86, 1.05) * wideScatter;
                        sky += lerp(_CloudRimColor.rgb, _SunColor.rgb, (half)0.35) * midHalo;
                        sky += _SunColor.rgb * (tightHalo * 0.28 + innerCorona);
                    }
                    else
                    {
                        half starAirglow = (half)(exp(-abs(h - 0.016) * 15.5) * smoothstep(-0.025, 0.012, h) * (0.36 + 0.14 * _SunParams.z));
                        sky += lerp(_HorizonColor.rgb, _CloudRimColor.rgb, (half)0.52) * starAirglow;
                    }

                    if (h > 0.015)
                    {
                        float galacticCurve = 0.135 + sin(az * 1.35 + 0.65) * 0.058 + cos(az * 0.65 - 0.4) * 0.018;
                        float galacticOffset = h - galacticCurve;
                        float milkyCore = exp(-pow(galacticOffset * 15.5, 2.0));
                        float milkyOuter = exp(-pow(galacticOffset * 7.5, 2.0));
                        float milkyCloudA = CloudFbmFast(float2(az * 6.5, h * 30.0));
                        float milkyCloudB = CloudFbmFast(float2(az * 14.0 - 3.2, h * 58.0 + 4.1));
                        float riftNoise = (ValueNoise2D(float2(az * 9.5 + 1.8, h * 42.0)) - 0.5) * 0.018;
                        float darkRift = exp(-pow((galacticOffset + riftNoise) * 44.0, 2.0));
                        float riftCut = 1.0 - darkRift * (0.58 * smoothstep(0.32, 0.72, milkyCloudB));
                        float milkyHorizonFade = smoothstep(0.018, 0.075, h);
                        float milkyDensity = (milkyOuter * 0.42 + milkyCore * 0.85) * (0.45 + 0.85 * milkyCloudA) * riftCut * milkyHorizonFade;
                        half3 milkyCol = lerp(half3(0.08, 0.12, 0.26), half3(0.24, 0.28, 0.42), (half)(milkyCore * milkyCloudB));
                        milkyCol += half3(0.10, 0.08, 0.14) * (half)(milkyCore * milkyCloudA * (1.0 - darkRift));
                        sky += milkyCol * (half)(milkyDensity * 0.62 * _SunParams.w * milkyBoost * moonWash);

                        float starBand = smoothstep(0.018, 0.078, h) * (1.0 - effectiveDisc) * _SunParams.w * moonWash;

                        float2 heroUv = float2(az * 42.0, h * 118.0);
                        float2 heroCell = floor(heroUv);
                        float2 heroF = frac(heroUv) - 0.5;
                        float heroRnd = Hash21(heroCell + 3.17);
                        float heroRnd2 = Hash21(heroCell + 29.41);
                        float heroDist = length(heroF - (float2(heroRnd, heroRnd2) - 0.5) * 0.58);
                        float heroMask = step(0.885, heroRnd);
                        float heroTwinkle = 0.72 + 0.28 * sin(i.phases.z * 2.1 + heroRnd2 * 34.0);
                        float heroCore = (1.0 - smoothstep(0.01, 0.115, heroDist)) * heroMask;
                        float heroBloom = (1.0 - smoothstep(0.02, 0.28, heroDist)) * heroMask * 0.34;
                        half3 heroTint = heroRnd2 < 0.38
                            ? half3(0.66, 0.84, 1.0)
                            : (heroRnd2 < 0.72 ? half3(0.98, 0.98, 1.0) : half3(1.0, 0.84, 0.58));
                        sky += heroTint * (half)((heroCore * 1.25 + heroBloom) * heroTwinkle * starBand * starBoost);

                        float2 medUv = float2(az * 78.0 + 7.3, h * 215.0 + 2.1);
                        float2 medCell = floor(medUv);
                        float2 medF = frac(medUv) - 0.5;
                        float medRnd = Hash21(medCell + 11.9);
                        float medRnd2 = Hash21(medCell + 47.6);
                        float medDist = length(medF - (float2(medRnd, medRnd2) - 0.5) * 0.60);
                        float medMask = step(0.815, medRnd);
                        float medTwinkle = 0.66 + 0.34 * sin(i.phases.z * 2.8 + medRnd2 * 29.0);
                        float medSize = lerp(0.085, 0.165, step(0.94, medRnd));
                        float medStar = (1.0 - smoothstep(0.01, medSize, medDist)) * medMask * medTwinkle;
                        half3 medTint = lerp(half3(0.74, 0.86, 1.0), half3(1.0, 0.93, 0.80), (half)medRnd2);
                        sky += medTint * (half)(medStar * 1.15 * starBand * starBoost);

                        float2 dustUv = float2(az * 156.0 + 19.4, h * 410.0 + 11.7);
                        float2 dustCell = floor(dustUv);
                        float2 dustF = frac(dustUv) - 0.5;
                        float dustRnd = Hash21(dustCell + 61.3);
                        float dustRnd2 = Hash21(dustCell + 83.7);
                        float dustDist = length(dustF - (float2(dustRnd, dustRnd2) - 0.5) * 0.56);
                        float dustThreshold = lerp(0.875, 0.72, milkyCore * saturate(milkyBoost - 0.45));
                        float dustStar = (1.0 - smoothstep(0.01, 0.11, dustDist)) * step(dustThreshold, dustRnd);
                        half3 dustTint = lerp(half3(0.70, 0.80, 0.98), half3(0.96, 0.92, 0.86), (half)dustRnd2);
                        sky += dustTint * (half)(dustStar * 0.58 * starBand * starBoost);
                    }

                    if (moonVis > 0.5)
                    {
                        float maria = CloudFbm(orbLocal * 2.4 + float2(3.1, 1.8));
                        float crater = ValueNoise2D(orbLocal * 7.5 + float2(-1.4, 2.7));
                        float limb = saturate(1.0 - dot(orbLocal, orbLocal) * 0.36);
                        float moonShade = lerp(0.72, 1.06, smoothstep(0.32, 0.72, maria * 0.78 + crater * 0.22)) * limb;
                        half3 moonCol = _SunColor.rgb * (half)moonShade;
                        sky = lerp(sky, moonCol * (half)(1.18 + 0.12 * moonGlow), (half)sunDisc);
                    }
                }
                else
                {
                    half horizonGlow = (half)(exp(-abs(h - 0.022) * 14.5) * _SunParams.z);
                    half softHalo = (half)(pow(max(sunDot, 0.0001), 6.5) * 0.30 * _SunParams.z);
                    sky += _CloudRimColor.rgb * (horizonGlow * 0.28 + softHalo);

                    float rayAngle = atan2(orbLocal.y, orbLocal.x);
                    float rayWave = 0.5 + 0.5 * sin(rayAngle * 7.0 + i.phases.w * 0.15) * cos(rayAngle * 11.0 - 0.7);
                    float godRays = pow(max(sunDot, 0.0001), 10.0) * rayWave * smoothstep(0.0, 0.05, h) * _SunParams.z;
                    float limbDark = saturate(1.0 - dot(orbLocal, orbLocal) * 0.24);
                    half3 sunBody = lerp(_CloudRimColor.rgb, _SunColor.rgb, (half)limbDark);
                    sky += _CloudRimColor.rgb * (half)(godRays * 0.32);
                    sky += _SunColor.rgb * (tightHalo * 0.62);
                    sky = lerp(sky, sunBody * 1.25, (half)sunDisc);
                }

                float cloudBand = smoothstep(0.020, 0.070, h) * (1.0 - smoothstep(0.16, 0.32, h));
                if (cloudBand > 0.001)
                {
                    float cloudH = max(h, 0.012);
                    float2 cloudUv = float2(az * 3.8 + i.phases.x, 0.42 / (cloudH + 0.085) + i.phases.y * 0.12);
                    float cMain = CloudFbm(cloudUv);
                    float cDetail = CloudFbmFast(cloudUv * 2.15 + float2(i.phases.y * 0.4, 2.3));
                    float cloudShape = cMain * 0.68 + cDetail * 0.32;

                    float sunSample = CloudFbmFast(cloudUv + float2(dot(dir, sunRight) * -0.18, -0.06));
                    float silverLining = saturate((cloudShape - sunSample) * 3.2 + 0.35);

                    if (isNight > 0.5)
                    {
                        if (moonVis > 0.5)
                        {
                            float cloudDensity = smoothstep(0.46, 0.78, cloudShape) * cloudBand;
                            float moonCloudScatter = pow(max(sunDot, 0.0001), 2.8) * (0.95 + 0.45 * moonGlow);
                            float cloudLight = saturate(0.20 + moonCloudScatter + silverLining * (0.52 + 0.22 * moonGlow));
                            half3 moonCloudCol = lerp(_CloudTint.rgb, _CloudRimColor.rgb, (half)saturate(cloudLight * 0.88));
                            half silverEdge = (half)(saturate(silverLining * moonCloudScatter * 0.65) * (0.35 + 0.45 * moonGlow));
                            moonCloudCol += _SunColor.rgb * silverEdge;
                            sky = lerp(sky, moonCloudCol, (half)(cloudDensity * 0.62));
                        }
                        else
                        {
                            float wispDensity = smoothstep(0.56, 0.86, cloudShape) * cloudBand;
                            half3 darkCloudCol = lerp(_CloudTint.rgb, _CloudRimColor.rgb, (half)(0.16 + silverLining * 0.14));
                            sky = lerp(sky, darkCloudCol, (half)(wispDensity * 0.22));
                        }
                    }
                    else
                    {
                        float cloudDensity = smoothstep(0.47, 0.78, cloudShape) * cloudBand;
                        float cloudLight = saturate(0.22 + pow(max(sunDot, 0.0001), 3.5) * 0.85 + silverLining * 0.45);
                        half3 cloudCol = lerp(_CloudTint.rgb, _CloudRimColor.rgb, (half)saturate(cloudLight * 0.82));
                        sky = lerp(sky, cloudCol, (half)(cloudDensity * 0.64));
                    }
                }

                return fixed4(saturate(sky), 1.0);
            }
            ENDCG
        }
    }
}
