Shader "TreadShred/AridTerrain"
{
    Properties
    {
        _MainTex ("Macro Terrain", 2D) = "white" {}
        _SandColor ("Sand Color", Color) = (0.68, 0.56, 0.40, 1)
        _RockColor ("Cliff Rock Color", Color) = (0.48, 0.36, 0.27, 1)
        _StrataColor ("Strata Accent", Color) = (0.78, 0.62, 0.44, 1)
        _SunDir ("Sun Direction", Vector) = (-0.24, 0.28, 0.92, 0)
        _SunColor ("Sun Light Color", Color) = (1.0, 0.86, 0.66, 1)
        _AmbientColor ("Ambient Color", Color) = (0.42, 0.36, 0.40, 1)
        _RimColor ("Rim Glow Color", Color) = (1.0, 0.68, 0.36, 1)
        _RimStrength ("Rim Strength", Float) = 0.26
    }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _SandColor;
            fixed4 _RockColor;
            fixed4 _StrataColor;
            float4 _SunDir;
            fixed4 _SunColor;
            fixed4 _AmbientColor;
            fixed4 _RimColor;
            half _RimStrength;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
                UNITY_FOG_COORDS(3)
            };

            float Hash21(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1.0, 0.0)), u.x),
                    lerp(Hash21(i + float2(0.0, 1.0)), Hash21(i + float2(1.0, 1.0)), u.x),
                    u.y);
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed3 macro = tex2D(_MainTex, i.uv).rgb;
                float3 n = normalize(i.worldNormal);
                float3 wp = i.worldPos;

                float nCoarse = Noise2D(wp.xz * 0.055);
                float nDetail = Noise2D(wp.xz * 0.24 + float2(4.2, -2.8));
                float nFine = Noise2D(wp.xz * 0.85 + float2(-7.1, 3.6));
                float ripple = 0.5 + 0.5 * sin(wp.x * 0.42 + wp.z * 0.28 + nCoarse * 4.5);

                float slope = saturate(1.0 - n.y);
                float cliffMask = smoothstep(0.08, 0.34, slope);

                float strataWave = 0.5 + 0.5 * sin(wp.y * 1.45 + nCoarse * 3.2 + nDetail * 0.9);
                float erosion = Noise2D(float2(atan2(wp.z, wp.x) * 48.0, wp.y * 0.35));

                float bumpX = (Noise2D((wp.xz + float2(0.45, 0.0)) * 0.26) - nDetail) * 1.35;
                float bumpZ = (Noise2D((wp.xz + float2(0.0, 0.45)) * 0.26) - nDetail) * 1.35;
                float3 detailN = normalize(n + float3(bumpX, 0.0, bumpZ) * lerp(0.45, 1.15, cliffMask));

                half3 sand = _SandColor.rgb * (half)(0.86 + ripple * 0.10 + nFine * 0.14);
                half3 rock = lerp(_RockColor.rgb, _StrataColor.rgb, (half)(strataWave * 0.55 + erosion * 0.20));
                rock *= (half)(0.82 + nDetail * 0.26 + nFine * 0.10);

                half3 surface = lerp(sand, rock, (half)cliffMask);
                half3 albedo = lerp(macro, surface * macro * 1.45, (half)smoothstep(0.04, 0.26, i.uv.y));

                float3 sunDir = normalize(_SunDir.xyz);
                half ndotl = (half)saturate(dot(detailN, sunDir));
                half wrapDiffuse = (half)saturate((dot(detailN, sunDir) + 0.30) / 1.30);
                half3 lit = albedo * (_AmbientColor.rgb + _SunColor.rgb * (ndotl * 0.72 + wrapDiffuse * 0.32));

                float3 viewDir = normalize(_WorldSpaceCameraPos - wp);
                half fresnel = (half)pow(saturate(1.0 - dot(detailN, viewDir)), 3.0);
                half sunBack = (half)saturate(dot(-viewDir, sunDir) * 0.5 + 0.5);
                half ridgeMask = (half)smoothstep(0.15, 0.72, i.uv.y);
                lit += _RimColor.rgb * (fresnel * sunBack * ridgeMask * _RimStrength);

                fixed4 finalCol = fixed4(saturate(lit), 1.0);
                UNITY_APPLY_FOG(i.fogCoord, finalCol);
                return finalCol;
            }
            ENDCG
        }
    }
}
