Shader "TreadShred/HorizonSky"
{
    Properties
    {
        _HorizonColor ("Horizon Color", Color) = (0.42, 0.30, 0.22, 1)
        _ZenithColor ("Zenith Color", Color) = (0.11, 0.14, 0.19, 1)
        _GlowColor ("Glow Color", Color) = (0.90, 0.46, 0.18, 1)
        _GroundColor ("Ground Color", Color) = (0.18, 0.15, 0.13, 1)
        _SmokeTint ("Smoke Tint", Color) = (0.14, 0.13, 0.14, 1)
        _SunDir ("Glow Direction", Vector) = (0.2806, 0.1202, 0.9522, 0)
        _CloudSpeed ("Drift Speed", Float) = 0.018
        _GlowIntensity ("Glow Intensity", Float) = 0.75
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
            fixed4 _ZenithColor;
            fixed4 _GlowColor;
            fixed4 _GroundColor;
            fixed4 _SmokeTint;
            half4 _SunDir;
            float _CloudSpeed;
            half _GlowIntensity;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half3 dir : TEXCOORD0;
                half4 phases : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = (half3)normalize(v.vertex.xyz);
                float t = _Time.y * _CloudSpeed;
                o.phases = half4(
                    (half)(frac(t * 0.17507044) * 6.2831853),
                    (half)(frac(t * 0.27056340) * 6.2831853),
                    (half)(frac(t * 0.36605637) * 6.2831853),
                    (half)(frac(_Time.y * 0.10345071) * 6.2831853));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                half3 dir = normalize(i.dir);
                half h = dir.y;
                half upT = pow(max(saturate(h * 1.95), 0.0001), 0.62);
                half downT = saturate(-h * 4.5);
                half3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, upT);
                sky = lerp(sky, _GroundColor.rgb, downT);

                half az = atan2(dir.x, dir.z);
                half w1 = sin(az * 3.0 + i.phases.x + h * 7.5);
                half w2 = sin(az * 7.0 - i.phases.y + h * 15.0 + w1 * 0.8);
                half w3 = sin(az * 13.0 + i.phases.z - h * 22.0 + w2 * 0.5);
                half cloudMask = saturate((w1 * 0.45 + w2 * 0.35 + w3 * 0.20) * 0.5 + 0.5);
                half cloudBand = smoothstep(0.01, 0.14, h) * (1.0 - smoothstep(0.32, 0.72, h));
                half cloudDensity = smoothstep(0.38, 0.82, cloudMask) * cloudBand;

                half sunAlign = saturate(dot(dir, _SunDir.xyz));
                half sunAlign2 = sunAlign * sunAlign;
                half horizonBand = exp(-abs(h - 0.035) * 10.5);
                half sunGlow = sunAlign2 * sunAlign2 * sunAlign * exp(-abs(h - 0.055) * 7.5);
                half pulse = 0.92 + 0.08 * sin(i.phases.w + az * 2.0);
                half glowStrength = (horizonBand * 0.42 + sunGlow * 0.95) * _GlowIntensity * pulse;

                sky = lerp(sky, _SmokeTint.rgb, cloudDensity * 0.48);
                half cloudRim = cloudDensity * (horizonBand * 0.55 + sunGlow * 0.85) * _GlowIntensity;
                sky += _GlowColor.rgb * (glowStrength + cloudRim * 0.55);

                return fixed4(saturate(sky), 1.0);
            }
            ENDCG
        }
    }
}
