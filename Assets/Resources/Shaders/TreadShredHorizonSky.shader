Shader "TreadShred/HorizonSky"
{
    Properties
    {
        _HorizonColor ("Horizon Color", Color) = (0.42, 0.30, 0.22, 1)
        _ZenithColor ("Zenith Color", Color) = (0.11, 0.14, 0.19, 1)
        _GlowColor ("Glow Color", Color) = (0.90, 0.46, 0.18, 1)
        _GroundColor ("Ground Color", Color) = (0.18, 0.15, 0.13, 1)
        _SmokeTint ("Smoke Tint", Color) = (0.14, 0.13, 0.14, 1)
        _SunDir ("Glow Direction", Vector) = (0.28, 0.12, 0.95, 0)
        _CloudSpeed ("Drift Speed", Float) = 0.018
        _GlowIntensity ("Glow Intensity", Float) = 0.75
    }
    SubShader
    {
        Tags { "Queue" = "Geometry+5" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Pass
        {
            ZWrite On
            ZTest LEqual
            Cull Off
            Fog { Mode Off }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _HorizonColor;
            fixed4 _ZenithColor;
            fixed4 _GlowColor;
            fixed4 _GroundColor;
            fixed4 _SmokeTint;
            float4 _SunDir;
            float _CloudSpeed;
            float _GlowIntensity;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float h = dir.y;
                float upT = pow(max(saturate(h * 1.95), 0.0001), 0.62);
                float downT = saturate(-h * 4.5);
                float3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, upT);
                sky = lerp(sky, _GroundColor.rgb, downT);

                float az = atan2(dir.x, dir.z);
                float t = _Time.y * _CloudSpeed;
                float w1 = sin(az * 3.0 + t * 1.1 + h * 7.5);
                float w2 = sin(az * 7.0 - t * 1.7 + h * 15.0 + w1 * 0.8);
                float w3 = sin(az * 13.0 + t * 2.3 - h * 22.0 + w2 * 0.5);
                float cloudMask = saturate((w1 * 0.45 + w2 * 0.35 + w3 * 0.20) * 0.5 + 0.5);
                float cloudBand = smoothstep(0.01, 0.14, h) * (1.0 - smoothstep(0.32, 0.72, h));
                float cloudDensity = smoothstep(0.38, 0.82, cloudMask) * cloudBand;

                float3 sunDir = normalize(_SunDir.xyz);
                float sunAlign = saturate(dot(dir, sunDir));
                float horizonBand = exp(-abs(h - 0.035) * 10.5);
                float sunGlow = pow(max(sunAlign, 0.0001), 5.0) * exp(-abs(h - 0.055) * 7.5);
                float pulse = 0.92 + 0.08 * sin(_Time.y * 0.65 + az * 2.0);
                float glowStrength = (horizonBand * 0.42 + sunGlow * 0.95) * _GlowIntensity * pulse;

                sky = lerp(sky, _SmokeTint.rgb, cloudDensity * 0.48);
                float cloudRim = cloudDensity * (horizonBand * 0.55 + sunGlow * 0.85) * _GlowIntensity;
                sky += _GlowColor.rgb * (glowStrength + cloudRim * 0.55);

                return fixed4(saturate(sky), 1.0);
            }
            ENDCG
        }
    }
}
