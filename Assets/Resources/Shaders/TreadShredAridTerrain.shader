Shader "TreadShred/AridTerrain"
{
    Properties
    {
        _MainTex ("Macro Terrain", 2D) = "white" {}
        _DetailTex ("Soil Slope Photo", 2D) = "gray" {}
        _RockTex ("Cliff Rock Photo", 2D) = "gray" {}
        _DetailNormal ("Soil Normal", 2D) = "bump" {}
        _RockNormal ("Cliff Normal", 2D) = "bump" {}
        _SnowTex ("Snow Albedo", 2D) = "white" {}
        _SnowNormal ("Snow Normal", 2D) = "bump" {}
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
        _SnowLineHeight ("Snow Line Height", Float) = 24.0
        _SnowCoverage ("Snow Coverage", Range(0, 1)) = 0.0
        _SnowColor ("Snow Color", Color) = (0.94, 0.96, 1.0, 1)
        _SnowShadowColor ("Snow Shadow Color", Color) = (0.42, 0.56, 0.78, 1)
        _AlpenglowColor ("Alpenglow Color", Color) = (1.0, 0.62, 0.42, 1)
        _AlpenglowStrength ("Alpenglow Strength", Float) = 0.0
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
            sampler2D _DetailNormal;
            sampler2D _RockNormal;
            sampler2D _SnowTex;
            sampler2D _SnowNormal;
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
            float _SnowLineHeight;
            half _SnowCoverage;
            fixed4 _SnowColor;
            fixed4 _SnowShadowColor;
            fixed4 _AlpenglowColor;
            half _AlpenglowStrength;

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

            half3 SoftHighlightRollOff(half3 c)
            {
                half3 knee = half3(0.72, 0.72, 0.72);
                half3 over = max(c - knee, half3(0.0, 0.0, 0.0));
                half3 compressed = knee + over / (half3(1.0, 1.0, 1.0) + over * (half)3.5714);
                return min(c, compressed);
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
                float3 n = normalize(i.worldNormal + float3(0.0, 1e-5, 0.0));
                float3 wp = i.worldPos;

                float3 viewVec = _WorldSpaceCameraPos - wp;
                float viewDist = length(viewVec);
                float3 viewDir = viewVec / max(viewDist, 1e-4);
                half distT = smoothstep((half)72.0, (half)260.0, (half)viewDist);
                half outerMask = smoothstep((half)0.10, (half)0.44, (half)i.uv.y);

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
                half rockMix = lerp(axisBlend, (half)0.52, distT * (half)0.42);
                half rALum = dot(rA, half3(0.299, 0.587, 0.114));
                half rBLum = dot(rB, half3(0.299, 0.587, 0.114));
                half3 rockA = rA * lerp((half)0.76, (half)1.26, rBLum);
                half3 rockB = rB * lerp((half)0.76, (half)1.26, rALum);
                half3 rockPhoto = lerp(rockA, rockB, rockMix);

                half detailLum = dot(detailPhoto, half3(0.299, 0.587, 0.114));
                half rockLum = dot(rockPhoto, half3(0.299, 0.587, 0.114));
                half slope = saturate((half)(1.0 - n.y));
                half altT = saturate((half)((wp.y - 1.2) * 0.017));
                half cliffBlend = smoothstep(
                    (half)0.075,
                    (half)0.32,
                    slope + altT * (half)0.16 + (rockLum - detailLum) * (half)0.18);

                half3 tnD1 = UnpackNormal(tex2D(_DetailNormal, uvD1));
                half3 tnD2 = UnpackNormal(tex2D(_DetailNormal, uvD2));
                half2 tnD2Rot = half2(
                    tnD2.x * (half)0.7986355 + tnD2.y * (half)0.6018150,
                    -tnD2.x * (half)0.6018150 + tnD2.y * (half)0.7986355);
                half detailNrmMix = distT * (half)0.45;
                half3 tnDetail = normalize(half3(
                    lerp(tnD1.xy, tnD2Rot, detailNrmMix),
                    max(lerp(tnD1.z, tnD2.z, detailNrmMix), (half)0.25)));
                half soilBumpScale = lerp((half)0.45, (half)1.05, outerMask);
                float3 soilWorldN = normalize(float3(
                    n.x + (float)(tnDetail.x * soilBumpScale),
                    n.y * (float)tnDetail.z,
                    n.z + (float)(tnDetail.y * soilBumpScale)) + float3(0.0, 1e-5, 0.0));

                half3 tnR1 = UnpackNormal(tex2D(_RockNormal, uvR1));
                half3 tnR2 = UnpackNormal(tex2D(_RockNormal, uvR2));
                float3 hAxis1 = float3(0.8115, 0.0, 0.5843);
                float3 hAxis2 = float3(-0.6164, 0.0, 0.7874);
                float3 tR1 = hAxis1 - n * dot(hAxis1, n);
                float3 tR2 = hAxis2 - n * dot(hAxis2, n);
                float3 vCliff = float3(0.0, 1.0, 0.0) - n * n.y;
                half rockBumpScale = lerp((half)0.55, (half)1.35, outerMask);
                float3 rockN1 = n * max((float)tnR1.z, 0.25)
                    + tR1 * ((float)tnR1.x * (float)rockBumpScale)
                    + vCliff * ((float)tnR1.y * (float)rockBumpScale);
                float3 rockN2 = n * max((float)tnR2.z, 0.25)
                    + tR2 * ((float)tnR2.x * (float)rockBumpScale)
                    + vCliff * ((float)tnR2.y * (float)rockBumpScale);
                float3 rockWorldN = normalize(lerp(rockN1, rockN2, (float)rockMix) + float3(0.0, 1e-5, 0.0));

                float3 detailN = normalize(lerp(soilWorldN, rockWorldN, (float)cliffBlend));
                half photoLum = lerp(detailLum, rockLum, cliffBlend);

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

                if (_SnowCoverage > (half)0.001)
                {
                    float2 uvS1 = wp.xz * 0.028 + float2(wp.y * 0.006, wp.y * 0.004);
                    float2 uvS2 = rotXZ * 0.011 + float2(0.19, 0.63);
                    half3 sNear = tex2D(_SnowTex, uvS1).rgb;
                    half3 sFar = tex2D(_SnowTex, uvS2).rgb;
                    half3 snowPhoto = lerp(sNear, sFar, (half)0.32 + distT * (half)0.38);
                    half snowLum = dot(snowPhoto, half3(0.299, 0.587, 0.114));

                    half3 tnS1 = UnpackNormal(tex2D(_SnowNormal, uvS1));
                    half3 tnS2 = UnpackNormal(tex2D(_SnowNormal, uvS2));
                    half2 tnS2Rot = half2(
                        tnS2.x * (half)0.7986355 + tnS2.y * (half)0.6018150,
                        -tnS2.x * (half)0.6018150 + tnS2.y * (half)0.7986355);
                    half snowNrmMix = (half)0.35 + distT * (half)0.35;
                    half3 tnSnow = normalize(half3(
                        lerp(tnS1.xy, tnS2Rot, snowNrmMix),
                        max(lerp(tnS1.z, tnS2.z, snowNrmMix), (half)0.25)));
                    float3 snowWorldN = normalize(float3(
                        n.x + (float)(tnSnow.x * (half)0.82),
                        n.y * (float)tnSnow.z,
                        n.z + (float)(tnSnow.y * (half)0.82)) + float3(0.0, 1e-5, 0.0));

                    float gullyA = wp.x * 0.048 + wp.z * 0.036;
                    float gullyB = wp.x * 0.032 - wp.z * 0.054;
                    float gullyC = wp.x * 0.086 + wp.z * 0.064;
                    float waveA = sin(gullyA + sin(gullyB * 1.45) * 1.5);
                    float waveB = sin(gullyB * 2.35 + cos(gullyA * 1.85) * 1.25);
                    float waveC = sin(gullyC - cos(gullyB * 1.7) * 1.1);
                    half couloirNoise = (half)(waveA * 0.46 + waveB * 0.30 + waveC * 0.24 + ((float)rockLum - 0.5) * 1.15);
                    half snowLineOffset = couloirNoise * (half)8.5 + (snowLum - (half)0.5) * (half)4.6;

                    half heightAboveSnow = (half)(wp.y - _SnowLineHeight);
                    half altSnow = smoothstep((half)-3.5, (half)8.5, heightAboveSnow + snowLineOffset);

                    half cragSlope = saturate((half)(1.0 - rockWorldN.y));
                    half effectiveSlope = max(slope, lerp(slope, cragSlope, (half)0.68));
                    half rockRib = saturate((half)(0.5 + 0.5 * sin(wp.x * 0.072 - wp.z * 0.058 + (float)rockLum * 4.8))) * smoothstep((half)0.12, (half)0.32, effectiveSlope);
                    half sheerShed = (half)1.0 - smoothstep((half)0.24, (half)0.40, effectiveSlope + rockRib * (half)0.12);
                    half snowSlopeLimit = lerp((half)0.18, (half)0.35, saturate(altSnow * (half)1.15));
                    half cragBreakup = (rockLum - (half)0.48) * (half)0.18 + rockRib * (half)0.11;
                    half snowSlopeMask = sheerShed * ((half)1.0 - smoothstep(snowSlopeLimit - (half)0.12, snowSlopeLimit, effectiveSlope + cragBreakup));
                    half summitPatch = smoothstep((half)14.0, (half)32.0, heightAboveSnow) * ((half)1.0 - smoothstep((half)0.32, (half)0.46, effectiveSlope + rockRib * (half)0.14)) * (half)0.52;
                    half combinedSnowCov = saturate(max(altSnow * snowSlopeMask, summitPatch));

                    half snowMask = smoothstep((half)0.08, (half)0.58, saturate(combinedSnowCov * _SnowCoverage * outerMask));
                    float3 snowN = normalize(lerp(rockWorldN, snowWorldN, saturate(snowMask * (half)1.35)) + float3(0.0, 1e-5, 0.0));

                    half snowNdotL = saturate((half)dot(snowN, sunDir));
                    half snowSunTerm = smoothstep((half)0.02, (half)0.82, snowNdotL);
                    half snowSkyOcc = saturate((half)(snowN.y * 0.5 + 0.5));
                    half snowAO = lerp((half)0.74, (half)1.08, saturate(snowLum * (half)1.35)) * lerp((half)0.82, (half)1.08, snowSkyOcc);
                    half3 snowAlbedo = _SnowColor.rgb * lerp(half3(0.86, 0.89, 0.94), snowPhoto * (half)1.10, (half)0.62);

                    half ambientLum = dot(_AmbientColor.rgb, half3(0.299, 0.587, 0.114));
                    half3 snowAmbient = _SnowShadowColor.rgb * lerp((half)0.64, (half)1.08, saturate(ambientLum * (half)1.80));
                    half3 snowDirect = _SunColor.rgb * (snowNdotL * (half)0.82 + snowSunTerm * (half)0.24);
                    half3 snowLit = snowAlbedo * (snowAmbient * lerp((half)0.96, (half)0.36, snowSunTerm) + snowDirect) * snowAO;

                    half snowFresnel = pow(max((half)0.0001, saturate((half)(1.0 - dot(snowN, viewDir)))), (half)2.4);
                    half peakAltBoost = saturate(heightAboveSnow * (half)0.05 + (half)0.32);
                    half alpenglowMask = saturate(snowNdotL * (half)0.88 + snowFresnel * sunBack * (half)0.52) * peakAltBoost;
                    snowLit += _AlpenglowColor.rgb * (alpenglowMask * _AlpenglowStrength * lerp((half)0.78, (half)1.18, snowLum));

                    half snowMoonFacing = saturate((half)(dot(snowN, sunDir) * 0.65 + 0.35));
                    half snowTopSlope = smoothstep((half)0.28, (half)0.88, (half)snowN.y);
                    half snowMoonSheen = (snowTopSlope * (half)0.36 + snowFresnel * (half)0.55) * snowMoonFacing * lerp((half)0.72, (half)1.28, snowLum);
                    snowLit += _MoonGlowColor.rgb * (snowMoonSheen * _MoonGlowStrength * (half)0.95 * ridgeMask);

                    snowLit = SoftHighlightRollOff(snowLit);

                    half snowEdgeWet = saturate(altSnow * ((half)1.0 - snowMask) * (half)1.45);
                    lit *= lerp((half)1.0, (half)0.72, snowEdgeWet * _SnowCoverage);
                    lit = lerp(lit, snowLit, snowMask);
                }

                half aerialDist = smoothstep((half)105.0, (half)345.0, (half)viewDist);
                half aerialRadial = smoothstep((half)0.30, (half)0.98, (half)i.uv.y);
                half valleyMist = smoothstep((half)82.0, (half)225.0, (half)viewDist) * ((half)1.0 - smoothstep((half)0.04, (half)0.46, altT)) * (half)0.30;
                half valleyBias = lerp((half)1.02, (half)0.22, altT);
                half aerialT = saturate((max(aerialDist, aerialRadial * (half)0.76) * valleyBias + valleyMist) * _AerialStrength * (half)0.68);
                lit = lerp(lit, _AerialColor.rgb, aerialT);

                fixed4 finalCol = fixed4(saturate(lit), 1.0);
                UNITY_APPLY_FOG(i.fogCoord, finalCol);
                return finalCol;
            }
            ENDCG
        }
    }
}
