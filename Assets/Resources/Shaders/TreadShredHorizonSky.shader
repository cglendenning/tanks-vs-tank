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

                float3 sunDir = _SunDir.xyz;
                float sunDot = saturate(dot(dir, sunDir));
                float discEdge = _SunParams.x;
                float sunDisc = smoothstep(discEdge - 0.00055, discEdge + 0.00028, sunDot);
                float discRadius = sqrt(max(0.00001, 1.0 - discEdge * discEdge));

                float3 sunRight = normalize(cross(float3(0.0, 1.0, 0.0), sunDir));
                float3 sunUp = cross(sunDir, sunRight);
                float2 orbLocal = float2(dot(dir, sunRight), dot(dir, sunUp)) / max(discRadius, 0.001);

                half horizonGlow = (half)(exp(-abs(h - 0.022) * 14.5) * _SunParams.z);
                half tightHalo = (half)(pow(max(sunDot, 0.0001), _SunParams.y) * _SunParams.z);
                half softHalo = (half)(pow(max(sunDot, 0.0001), 6.5) * 0.30 * _SunParams.z);

                sky += _CloudRimColor.rgb * (horizonGlow * 0.28 + softHalo);

                if (_SunParams.w > 0.01)
                {
                    float milkyBand = exp(-pow((h - 0.11 - sin(az * 1.4 + 0.8) * 0.045) * 16.0, 2.0));
                    float milkyNoise = CloudFbm(float2(az * 7.5, h * 36.0));
                    sky += half3(0.10, 0.14, 0.24) * (half)(milkyBand * milkyNoise * 0.55 * _SunParams.w);

                    float starBand = smoothstep(0.025, 0.095, h) * (1.0 - sunDisc);
                    float2 starUv = float2(az * 66.0, h * 185.0);
                    float2 cell = floor(starUv);
                    float2 f = frac(starUv) - 0.5;
                    float rnd = Hash21(cell);
                    float rnd2 = Hash21(cell + 19.37);
                    float2 offset = (float2(rnd, rnd2) - 0.5) * 0.62;
                    float dist = length(f - offset);
                    float isStar = step(0.845, rnd);
                    float twinkle = 0.68 + 0.32 * sin(i.phases.z * 2.5 + rnd2 * 28.0);
                    float starSize = lerp(0.095, 0.20, step(0.955, rnd));
                    float starCore = smoothstep(starSize, 0.01, dist) * isStar * twinkle * starBand * _SunParams.w;
                    half3 starTint = lerp(half3(0.76, 0.88, 1.0), half3(1.0, 0.94, 0.80), (half)rnd2);
                    sky += starTint * (half)(starCore * 1.50);

                    float2 starUv2 = float2(az * 128.0 + 13.7, h * 340.0);
                    float2 cell2 = floor(starUv2);
                    float2 f2 = frac(starUv2) - 0.5;
                    float rndB = Hash21(cell2 + 41.2);
                    float dist2 = length(f2 - (float2(rndB, Hash21(cell2 + 7.1)) - 0.5) * 0.55);
                    float fineStar = smoothstep(0.11, 0.015, dist2) * step(0.90, rndB) * starBand * _SunParams.w;
                    sky += half3(0.75, 0.84, 0.98) * (half)(fineStar * 0.65);

                    float maria = CloudFbm(orbLocal * 2.4 + float2(3.1, 1.8));
                    float crater = ValueNoise2D(orbLocal * 7.5 + float2(-1.4, 2.7));
                    float limb = saturate(1.0 - dot(orbLocal, orbLocal) * 0.36);
                    float moonShade = lerp(0.72, 1.06, smoothstep(0.32, 0.72, maria * 0.78 + crater * 0.22)) * limb;
                    half3 moonCol = _SunColor.rgb * (half)moonShade;
                    sky += _SunColor.rgb * (tightHalo * 0.60);
                    sky = lerp(sky, moonCol * 1.15, (half)sunDisc);
                }
                else
                {
                    float rayAngle = atan2(orbLocal.y, orbLocal.x);
                    float rayWave = 0.5 + 0.5 * sin(rayAngle * 7.0 + i.phases.w * 0.15) * cos(rayAngle * 11.0 - 0.7);
                    float godRays = pow(max(sunDot, 0.0001), 10.0) * rayWave * smoothstep(0.0, 0.05, h) * _SunParams.z;
                    float limbDark = saturate(1.0 - dot(orbLocal, orbLocal) * 0.24);
                    half3 sunBody = lerp(_CloudRimColor.rgb, _SunColor.rgb, (half)limbDark);
                    sky += _CloudRimColor.rgb * (half)(godRays * 0.32);
                    sky += _SunColor.rgb * (tightHalo * 0.62);
                    sky = lerp(sky, sunBody * 1.25, (half)sunDisc);
                }

                float cloudH = max(h, 0.012);
                float2 cloudUv = float2(az * 3.8 + i.phases.x, 0.42 / (cloudH + 0.085) + i.phases.y * 0.12);
                float cMain = CloudFbm(cloudUv);
                float cDetail = CloudFbm(cloudUv * 2.15 + float2(i.phases.y * 0.4, 2.3));
                float cloudShape = cMain * 0.68 + cDetail * 0.32;
                float cloudBand = smoothstep(0.020, 0.070, h) * (1.0 - smoothstep(0.16, 0.32, h));
                float cloudDensity = smoothstep(0.47, 0.78, cloudShape) * cloudBand;

                float sunSample = CloudFbm(cloudUv + float2(dot(dir, sunRight) * -0.18, -0.06));
                float silverLining = saturate((cloudShape - sunSample) * 3.2 + 0.35);
                float cloudLight = saturate(0.22 + pow(max(sunDot, 0.0001), 3.5) * 0.85 + silverLining * 0.45);
                half3 cloudCol = lerp(_CloudTint.rgb, _CloudRimColor.rgb, (half)saturate(cloudLight * 0.82));
                sky = lerp(sky, cloudCol, (half)(cloudDensity * 0.64));

                return fixed4(saturate(sky), 1.0);
            }
            ENDCG
        }
    }
}
