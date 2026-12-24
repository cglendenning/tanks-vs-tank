Shader "TreadShred/AridTerrain"
{
    Properties
    {
        _MainTex ("Macro Terrain", 2D) = "white" {}
        _DetailTex ("Soil Slope Photo", 2D) = "gray" {}
        _RockTex ("Cliff Rock Photo", 2D) = "gray" {}
        _SandColor ("Sand Color", Color) = (0.68, 0.56, 0.40, 1)
        _RockColor ("Cliff Rock Color", Color) = (0.48, 0.36, 0.27, 1)
        _StrataColor ("Strata Accent", Color) = (0.78, 0.62, 0.44, 1)
        _SunDir ("Sun Direction", Vector) = (-0.24, 0.28, 0.92, 0)
        _SunColor ("Sun Light Color", Color) = (1.0, 0.86, 0.66, 1)
        _AmbientColor ("Ambient Color", Color) = (0.42, 0.36, 0.40, 1)
        _RimColor ("Rim Glow Color", Color) = (1.0, 0.68, 0.36, 1)
        _RimStrength ("Rim Strength", Float) = 0.26
        _AerialColor ("Aerial Haze Color", Color) = (0.65, 0.50, 0.42, 1)
        _AerialStrength ("Aerial Haze Strength", Float) = 0.42
        _MoonGlowColor ("Moonlight Glow Color", Color) = (0.55, 0.72, 1.0, 1)
        _MoonGlowStrength ("Moonlight Glow Strength", Float) = 0.0
    }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            sampler2D _DetailTex;
            sampler2D _RockTex;
            fixed4 _SandColor;
            fixed4 _RockColor;
            fixed4 _StrataColor;
            float4 _SunDir;
            fixed4 _SunColor;
            fixed4 _AmbientColor;
            fixed4 _RimColor;
            half _RimStrength;
            fixed4 _AerialColor;
            half _AerialStrength;
            fixed4 _MoonGlowColor;
            half _MoonGlowStrength;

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
                float3 n = normalize(i.worldNormal + float3(0.0, 1e-5, 0.0));
                float3 wp = i.worldPos;

                float3 viewVec = _WorldSpaceCameraPos - wp;
                float viewDist = length(viewVec);
                float3 viewDir = viewVec / max(viewDist, 1e-4);
                half distT = smoothstep((half)72.0, (half)260.0, (half)viewDist);

                float2 rotXZ = float2(
                    wp.x * 0.7986355 - wp.z * 0.6018150,
                    wp.x * 0.6018150 + wp.z * 0.7986355);
                float2 uvD1 = wp.xz * 0.032 + float2(wp.y * 0.012, -wp.y * 0.008);
                float2 uvD2 = rotXZ * 0.0112 + float2(0.37, 0.71);

                half3 dNear = tex2D(_DetailTex, uvD1).rgb;
                half3 dFar = tex2D(_DetailTex, uvD2).rgb;
                half dFarLum = dot(dFar, half3(0.299, 0.587, 0.114));
                half3 detailCrisp = dNear * lerp((half)0.70, (half)1.32, dFarLum);
                half3 detailPhoto = lerp(detailCrisp, dFar, distT * (half)0.48);

                float2 uvR1 = float2(
                    wp.x * 0.025 + wp.z * 0.018,
                    wp.y * 0.052 + (wp.x - wp.z) * 0.007);
                float2 uvR2 = float2(
                    wp.z * 0.0138 - wp.x * 0.0108,
                    wp.y * 0.026 - (wp.x + wp.z) * 0.004) + float2(0.53, 0.29);

                half3 rA = tex2D(_RockTex, uvR1).rgb;
                half3 rB = tex2D(_RockTex, uvR2).rgb;
                float2 horizRaw = n.xz;
                float horizLen = length(horizRaw);
                float2 horizN = horizLen > 1e-4 ? (horizRaw / horizLen) : float2(1.0, 0.0);
                half axisBlend = smoothstep((half)0.18, (half)0.82, (half)abs(dot(horizN, float2(0.816, 0.578))));
                half rALum = dot(rA, half3(0.299, 0.587, 0.114));
                half rBLum = dot(rB, half3(0.299, 0.587, 0.114));
                half3 rockA = rA * lerp((half)0.76, (half)1.26, rBLum);
                half3 rockB = rB * lerp((half)0.76, (half)1.26, rALum);
                half3 rockPhoto = lerp(rockA, rockB, lerp(axisBlend, (half)0.52, distT * (half)0.42));

                half detailLum = dot(detailPhoto, half3(0.299, 0.587, 0.114));
                half rockLum = dot(rockPhoto, half3(0.299, 0.587, 0.114));
                half slope = saturate((half)(1.0 - n.y));
                half altT = saturate((half)((wp.y - 1.2) * 0.024));
                half cliffBlend = smoothstep(
                    (half)0.075,
                    (half)0.32,
                    slope + altT * (half)0.16 + (rockLum - detailLum) * (half)0.18);

                half photoLum = lerp(detailLum, rockLum, cliffBlend);
                float h = (float)photoLum;
                float3 dpdx = ddx(wp);
                float3 dpdy = ddy(wp);
                float dhdx = ddx(h);
                float dhdy = ddy(h);
                float3 r1 = cross(dpdy, n);
                float3 r2 = cross(n, dpdx);
                float det = dot(dpdx, r1);
                float detSign = det >= 0.0 ? 1.0 : -1.0;
                float invScale = rsqrt(max(abs(det), 1e-5));
                half outerMask = smoothstep((half)0.10, (half)0.44, (half)i.uv.y);
                float bumpStrength = lerp(0.65, lerp(2.6, 4.4, (float)cliffBlend), (float)outerMask);
                float3 bumpVec = detSign * (dhdx * r1 + dhdy * r2) * (invScale * bumpStrength);
                float bumpLen = length(bumpVec);
                bumpVec *= min(1.0, 0.78 / max(bumpLen, 1e-4));
                float3 detailN = normalize(n - bumpVec);

                float strataPhase = wp.y * 0.54 + (float)rockLum * 3.4 + (float)dFarLum * 1.8;
                half strataLayer = (half)(0.5 + 0.5 * sin(strataPhase));
                half strataFine = (half)(0.5 + 0.5 * sin(strataPhase * 2.7 + 1.3));
                half strataMask = saturate((strataLayer * (half)0.68 + strataFine * (half)0.32) * lerp((half)0.32, (half)0.92, altT));

                half3 sandTinted = lerp(detailPhoto * (half)0.88, _SandColor.rgb * (detailLum * (half)1.48), (half)0.52);
                half3 rockPalette = lerp(_RockColor.rgb, _StrataColor.rgb, strataMask);
                half3 rockTinted = lerp(rockPhoto * (half)0.86, rockPalette * (rockLum * (half)1.54), (half)0.58);
                half3 surface = lerp(sandTinted, rockTinted, cliffBlend);

                half macroLum = dot(macro, half3(0.299, 0.587, 0.114));
                half3 macroGrade = min(macro / max(macroLum, (half)0.12), half3(1.5, 1.5, 1.5));
                half3 gradedSurface = surface
                    * lerp(half3(1.0, 1.0, 1.0), macroGrade, (half)0.34)
                    * lerp((half)0.78, (half)1.16, saturate(macroLum * (half)1.40));
                half3 nearGround = macro * lerp((half)0.78, (half)1.14, detailLum);
                half3 albedo = lerp(nearGround, gradedSurface, outerMask);

                float3 sunDir = normalize(_SunDir.xyz + float3(0.0, 1e-5, 0.0));
                half rawNdotL = (half)dot(detailN, sunDir);
                half ndotl = saturate(rawNdotL);
                half wrapDiffuse = saturate((rawNdotL + (half)0.18) / (half)1.18);
                half leeShadow = saturate(-rawNdotL * (half)0.75 + (half)0.18);
                half microAO = lerp((half)0.62, (half)1.10, saturate(photoLum * (half)1.65));
                half skyOcc = saturate((half)(detailN.y * 0.5 + 0.5));
                half3 coolShadow = _AmbientColor.rgb * lerp(half3(1.0, 1.0, 1.0), half3(0.84, 0.90, 1.08), leeShadow);
                half3 ambient = coolShadow * lerp((half)0.66, (half)1.12, skyOcc) * microAO;
                half3 direct = _SunColor.rgb * (ndotl * (half)0.92 + wrapDiffuse * (half)0.20) * lerp((half)0.82, (half)1.08, photoLum);
                half3 lit = albedo * (ambient + direct);

                half fresnel = pow(max((half)0.0001, saturate((half)(1.0 - dot(detailN, viewDir)))), (half)2.8);
                half sunBack = saturate((half)(dot(-viewDir, sunDir) * 0.5 + 0.5));
                half ridgeMask = smoothstep((half)0.14, (half)0.74, (half)i.uv.y);
                lit += _RimColor.rgb * (fresnel * sunBack * ridgeMask * _RimStrength);

                half moonFacing = saturate((half)(dot(detailN, sunDir) * 0.65 + 0.35));
                half topSlope = smoothstep((half)0.32, (half)0.92, (half)detailN.y);
                half moonSheen = (topSlope * (half)0.26 + fresnel * (half)0.48) * moonFacing * lerp((half)0.55, (half)1.20, photoLum);
                lit += _MoonGlowColor.rgb * (moonSheen * _MoonGlowStrength * lerp((half)0.12, (half)1.0, ridgeMask));

                half aerialDist = smoothstep((half)95.0, (half)325.0, (half)viewDist);
                half aerialRadial = smoothstep((half)0.26, (half)0.98, (half)i.uv.y);
                half valleyMist = smoothstep((half)78.0, (half)215.0, (half)viewDist) * ((half)1.0 - smoothstep((half)0.04, (half)0.52, altT)) * (half)0.32;
                half valleyBias = lerp((half)1.06, (half)0.64, altT);
                half aerialT = saturate((max(aerialDist, aerialRadial * (half)0.82) * valleyBias + valleyMist) * _AerialStrength * (half)0.76);
                lit = lerp(lit, _AerialColor.rgb, aerialT);

                fixed4 finalCol = fixed4(saturate(lit), 1.0);
                UNITY_APPLY_FOG(i.fogCoord, finalCol);
                return finalCol;
            }
            ENDCG
        }
    }
}
