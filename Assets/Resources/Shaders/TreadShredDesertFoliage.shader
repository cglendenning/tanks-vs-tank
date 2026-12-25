Shader "TreadShred/DesertFoliage"
{
    Properties
    {
        _MainTex ("Foliage (RGBA)", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha Cutoff", Range(0.05, 0.85)) = 0.42
        _SunDir ("Sun Direction", Vector) = (-0.24, 0.28, 0.92, 0)
        _SunTint ("Sun Tint", Color) = (0.88, 0.78, 0.62, 1)
        _AmbientTint ("Ambient Tint", Color) = (0.44, 0.42, 0.46, 1)
        _Translucency ("Translucency", Range(0.0, 1.5)) = 0.45
        _WindParams ("Wind (Speed, Sway, Flutter, GustScale)", Vector) = (1.5, 0.11, 0.036, 0.075)
        _GroundColor ("Ground Root Blend", Color) = (0.28, 0.20, 0.14, 1)
        _RimColor ("Canopy Rim Color", Color) = (1.0, 0.82, 0.56, 1)
        _RimStrength ("Canopy Rim Strength", Float) = 0.35
        _AerialColor ("Aerial Haze Color", Color) = (0.65, 0.50, 0.42, 1)
        _AerialStrength ("Aerial Haze Strength", Float) = 0.40
    }
    SubShader
    {
        Tags { "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" "IgnoreProjector" = "True" }
        Pass
        {
            Cull Off
            ZWrite On
            AlphaToMask On
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed _Cutoff;
            float4 _SunDir;
            fixed4 _SunTint;
            fixed4 _AmbientTint;
            half _Translucency;
            float4 _WindParams;
            fixed4 _GroundColor;
            fixed4 _RimColor;
            half _RimStrength;
            fixed4 _AerialColor;
            half _AerialStrength;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
                float3 worldNormal : TEXCOORD2;
                float3 worldPos : TEXCOORD3;
                UNITY_FOG_COORDS(4)
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                float bend = v.uv.y * v.uv.y;
                float t = _Time.y * _WindParams.x;
                float gs = _WindParams.w;

                float gustWave = sin(wp.x * gs + wp.z * (gs * 0.72) + t * 0.85) * 0.65
                    + sin(wp.x * (gs * 1.92) - wp.z * (gs * 1.44) + t * 1.48) * 0.35;
                float gustEnvelope = 0.56 + 0.44 * sin((wp.x * 0.62 - wp.z * 0.78) * (gs * 0.42) + t * 0.46);
                float primarySway = gustWave * gustEnvelope * _WindParams.y * bend;

                float flutterPhase = t * 3.15 + wp.x * 1.32 + wp.z * 1.18 + v.uv.x * 4.2;
                float flutterX = sin(flutterPhase) * _WindParams.z * bend;
                float flutterZ = cos(flutterPhase * 1.19 + 1.05) * _WindParams.z * bend;

                wp.x += primarySway * 0.86 + flutterX;
                wp.z += primarySway * 0.50 + flutterZ;
                wp.y -= abs(primarySway) * 0.16;

                o.pos = UnityWorldToClipPos(wp);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color * _Color;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldPos = wp;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                half rawAlpha = (half)tex.a;
                half edgeWidth = max((half)fwidth(rawAlpha), (half)0.06);
                half coverage = saturate((rawAlpha - (half)_Cutoff) / edgeWidth + (half)0.5);
                clip(coverage - (half)0.12);

                float3 wn = normalize(i.worldNormal);
                float3 sd = normalize(_SunDir.xyz);
                float3 viewVec = _WorldSpaceCameraPos - i.worldPos;
                float viewDist = length(viewVec);
                float3 vd = viewVec / max(viewDist, 1e-4);

                half uvY = (half)saturate(i.uv.y);
                half leafLum = dot((half3)tex.rgb, half3(0.299, 0.587, 0.114));
                half microRelief = saturate((leafLum - (half)0.16) * (half)1.42);
                half heightAO = lerp((half)0.48, (half)1.06, smoothstep((half)0.0, (half)0.46, uvY));

                half ndotl = (half)dot(wn, sd);
                half wrapDiffuse = saturate((ndotl + (half)0.35) / (half)1.35);
                half directKey = saturate(ndotl);
                half upHemi = saturate((half)(wn.y * 0.5 + 0.5));
                half leeShade = saturate(-ndotl * (half)0.68 + (half)0.18);

                half warmth = saturate(((half)_SunTint.r - (half)_SunTint.b) * (half)3.2);
                half coolness = saturate(((half)_SunTint.b - (half)_SunTint.r) * (half)3.2);

                half creviceFactor = leeShade * ((half)1.0 - microRelief * (half)0.45);
                half3 coolSkyCrevice = (half3)_AmbientTint.rgb * lerp(half3(1.0, 1.0, 1.0), half3(0.78, 0.88, 1.12), creviceFactor);
                half groundBounceFactor = saturate((half)(-wn.y * 0.5 + 0.5)) * ((half)1.0 - uvY * (half)0.55);
                half3 groundBounce = (half3)_GroundColor.rgb * (half3)_SunTint.rgb * (groundBounceFactor * (half)0.28);
                half3 ambient = coolSkyCrevice * lerp((half)0.50, (half)1.08, upHemi) * lerp((half)0.58, (half)1.0, saturate(heightAO)) + groundBounce;

                half crownHighlightMask = saturate(directKey * upHemi * (half)1.28) * smoothstep((half)0.20, (half)0.88, uvY);
                half3 sunCrownTint = lerp((half3)_SunTint.rgb, (half3)_SunTint.rgb * half3(1.10, 1.03, 0.88), crownHighlightMask * ((half)0.32 + warmth * (half)0.34));
                half crownLight = lerp((half)0.78, (half)1.14, upHemi) * lerp((half)0.86, (half)1.12, microRelief);
                half3 diffuse = sunCrownTint * ((wrapDiffuse * (half)0.50 + directKey * (half)0.62) * crownLight * heightAO);

                half rootGroundT = (half)1.0 - smoothstep((half)0.0, (half)0.14, uvY);
                half3 foliageAlbedo = (half3)tex.rgb * (half3)i.color.rgb;
                half3 rootSoilAlbedo = (half3)_GroundColor.rgb * (half)0.64;
                half3 baseLit = foliageAlbedo * (ambient + diffuse);
                half3 rootSoilLit = rootSoilAlbedo * ((half3)_AmbientTint.rgb * (half)0.78 + (half3)_SunTint.rgb * (wrapDiffuse * (half)0.36 + (half)0.08));

                float3 backDir = normalize(sd + wn * 0.28);
                half backView = (half)saturate(dot(-vd, backDir));
                half sssMask = smoothstep((half)0.16, (half)0.86, uvY) * lerp((half)0.45, (half)1.0, microRelief);
                half sss = backView * backView * ((half)0.35 + (half)0.65 * backView) * sssMask;
                half3 sssTint = lerp((half3)tex.rgb, half3(0.88, 0.96, 0.46), (half)0.32 + warmth * (half)0.26);
                half3 sssCol = (half3)_SunTint.rgb * sssTint * (sss * _Translucency * ((half)0.94 + warmth * (half)0.42));

                half fresnelBase = (half)saturate(1.0 - abs(dot(wn, vd)));
                half fresnel = fresnelBase * fresnelBase * ((half)0.38 + (half)0.62 * fresnelBase);
                half rimSun = (half)saturate(dot(-vd, sd) * 0.42 + 0.58);
                half rimCanopy = smoothstep((half)0.22, (half)0.86, uvY) * lerp((half)0.55, (half)1.0, upHemi);
                half3 rimCol = (half3)_RimColor.rgb * (fresnel * rimSun * rimCanopy * _RimStrength);

                half moonSheenMask = fresnel * upHemi * smoothstep((half)0.30, (half)0.92, uvY) * coolness;
                half3 moonSheen = (half3)_RimColor.rgb * (moonSheenMask * ((half)0.22 + _RimStrength * (half)0.44));

                half canopyFactor = (half)1.0 - rootGroundT;
                half3 lit = lerp(baseLit, rootSoilLit, rootGroundT * (half)0.86)
                    + (sssCol * (half3)i.color.rgb
                        + rimCol * (foliageAlbedo * (half)0.58 + half3(0.14, 0.14, 0.14))
                        + moonSheen * (foliageAlbedo * (half)0.44 + half3(0.18, 0.22, 0.28))) * canopyFactor;

                half distT = smoothstep((half)52.0, (half)168.0, (half)viewDist);
                half foliageLum = dot(lit, half3(0.299, 0.587, 0.114));
                lit = lerp(lit, half3(foliageLum, foliageLum, foliageLum), distT * (half)0.28);
                half distHaze = distT * _AerialStrength * (half)0.68;
                lit = lerp(lit, (half3)_AerialColor.rgb, distHaze);

                fixed4 col = fixed4(saturate(lit), coverage);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
}
