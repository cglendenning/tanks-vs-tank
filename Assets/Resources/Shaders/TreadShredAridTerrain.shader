Shader "TreadShred/AridTerrain"
{
    Properties
    {
        _MainTex ("Macro Terrain", 2D) = "white" {}
        _FloorTex ("Inner Ground Photo", 2D) = "gray" {}
        _FloorColor ("Inner Ground Color", Color) = (1, 1, 1, 1)
        _FloorUVParams ("Inner Ground UV Params", Vector) = (0, 0, 0.1, 0.1)
        _FloorSunDir ("Inner Ground Sun Dir", Vector) = (0, 0.7, 0.7, 0)
        _FloorSunColor ("Inner Ground Sun Color", Color) = (1, 1, 1, 1)
        _FloorAmbientColor ("Inner Ground Ambient Color", Color) = (0.4, 0.4, 0.4, 1)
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
            sampler2D _FloorTex;
            fixed4 _FloorColor;
            float4 _FloorUVParams;
            float4 _FloorSunDir;
            fixed4 _FloorSunColor;
            fixed4 _FloorAmbientColor;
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
                half3 knee = half3(0.82, 0.82, 0.82);
                half3 over = max(c - knee, half3(0.0, 0.0, 0.0));
                half3 compressed = knee + over / (half3(1.0, 1.0, 1.0) + over * (half)5.5556);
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
                half groundBounceMask = saturate((half)(-detailN.y * 0.5 + 0.5)) * ((half)1.0 - ndotl * (half)0.55);
                half3 groundBounce = _SandColor.rgb * _SunColor.rgb * (groundBounceMask * (half)0.20 * microAO);
                half3 coolShadow = _AmbientColor.rgb * lerp(half3(1.0, 1.0, 1.0), half3(0.84, 0.90, 1.08), leeShadow);
                half3 ambient = coolShadow * lerp((half)0.66, (half)1.12, skyOcc) * microAO + groundBounce;
                half3 direct = _SunColor.rgb * (ndotl * (half)0.92 + wrapDiffuse * (half)0.20) * lerp((half)0.82, (half)1.08, photoLum);

                float3 rockHalfVec = normalize(sunDir + viewDir + float3(0.0, 1e-4, 0.0));
                half microRoughness = lerp((half)0.88, (half)0.54, saturate(photoLum * (half)1.15 - cliffBlend * (half)0.10));
                half specPower = lerp((half)10.0, (half)34.0, (half)1.0 - microRoughness);
                half rockSpec = pow(max((half)0.0001, saturate((half)dot(detailN, rockHalfVec))), specPower)
                    * ((half)1.0 - microRoughness) * (half)0.36 * ndotl * outerMask;
                half3 lit = albedo * (ambient + direct) + _SunColor.rgb * rockSpec;

                half fresnel = pow(max((half)0.0001, saturate((half)(1.0 - dot(detailN, viewDir)))), (half)2.8);
                half sunBack = saturate((half)(dot(-viewDir, sunDir) * 0.5 + 0.5));
                half ridgeMask = smoothstep((half)0.14, (half)0.74, (half)i.uv.y);
                lit += _RimColor.rgb * (fresnel * sunBack * ridgeMask * _RimStrength);

                half moonFacing = saturate((half)(dot(detailN, sunDir) * 0.65 + 0.35));
                half topSlope = smoothstep((half)0.32, (half)0.92, (half)detailN.y);
                half moonSheen = (topSlope * (half)0.26 + fresnel * (half)0.48) * moonFacing * lerp((half)0.55, (half)1.20, photoLum);
                lit += _MoonGlowColor.rgb * (moonSheen * _MoonGlowStrength * lerp((half)0.12, (half)1.0, ridgeMask));

                float2 floorUv = (wp.xz - _FloorUVParams.xy) * _FloorUVParams.zw;
                half3 floorPhoto = tex2D(_FloorTex, floorUv).rgb * _FloorColor.rgb;
                half floorNdotL = saturate((half)dot(n, normalize(_FloorSunDir.xyz + float3(0.0, 1e-5, 0.0))));
                half3 floorLit = floorPhoto * (_FloorAmbientColor.rgb + _FloorSunColor.rgb * floorNdotL) * (half)0.46;
                half hillEdgeNoise = (detailLum - (half)0.5) * (half)0.09 + (rockLum - (half)0.5) * (half)0.08;
                half groundToHill = smoothstep((half)0.04, (half)0.30, (half)i.uv.y + hillEdgeNoise * smoothstep((half)0.0, (half)0.06, (half)i.uv.y) + slope * (half)0.36 * smoothstep((half)0.0, (half)0.06, (half)i.uv.y));
                lit = lerp(floorLit, lit, groundToHill);

                half snowPeakMask = (half)0.0;
                if (_SnowCoverage > (half)0.001)
                {
                    float2 uvST1 = wp.xz * 0.019 + float2(0.11, 0.27);
                    float2 uvST2 = rotXZ * 0.009 + float2(0.19, 0.63);
                    half3 sTopNear = tex2D(_SnowTex, uvST1).rgb;
                    half3 sTopFar = tex2D(_SnowTex, uvST2).rgb;
                    half sTopFarLum = dot(sTopFar, half3(0.299, 0.587, 0.114));
                    half3 snowTopPhoto = lerp(sTopNear * lerp((half)0.84, (half)1.16, sTopFarLum), sTopFar, (half)0.22 + distT * (half)0.30);

                    float2 uvSC1 = uvR1 * 0.56 + float2(0.17, 0.41);
                    float2 uvSC2 = uvR2 * 0.68 + float2(0.61, 0.13);
                    half3 sCliff1 = tex2D(_SnowTex, uvSC1).rgb;
                    half3 sCliff2 = tex2D(_SnowTex, uvSC2).rgb;
                    half sCliff1Lum = dot(sCliff1, half3(0.299, 0.587, 0.114));
                    half sCliff2Lum = dot(sCliff2, half3(0.299, 0.587, 0.114));
                    half3 snowCliffA = sCliff1 * lerp((half)0.86, (half)1.14, sCliff2Lum);
                    half3 snowCliffB = sCliff2 * lerp((half)0.86, (half)1.14, sCliff1Lum);
                    half3 snowCliffPhoto = lerp(snowCliffA, snowCliffB, rockMix);

                    half snowCliffBlend = smoothstep((half)0.12, (half)0.42, slope);
                    half3 snowPhoto = lerp(snowTopPhoto, snowCliffPhoto, snowCliffBlend);
                    half snowLum = dot(snowPhoto, half3(0.299, 0.587, 0.114));

                    half3 tnST1 = UnpackNormal(tex2D(_SnowNormal, uvST1));
                    half3 tnST2 = UnpackNormal(tex2D(_SnowNormal, uvST2));
                    half2 tnST2Rot = half2(
                        tnST2.x * (half)0.7986355 + tnST2.y * (half)0.6018150,
                        -tnST2.x * (half)0.6018150 + tnST2.y * (half)0.7986355);
                    half snowTopNrmMix = (half)0.32 + distT * (half)0.34;
                    half3 tnSnowTop = normalize(half3(
                        lerp(tnST1.xy, tnST2Rot, snowTopNrmMix),
                        max(lerp(tnST1.z, tnST2.z, snowTopNrmMix), (half)0.22)));
                    float3 tTopX = float3(1.0, 0.0, 0.0) - n * n.x;
                    float3 tTopZ = float3(0.0, 0.0, 1.0) - n * n.z;
                    float3 snowTopWorldN = normalize(
                        n * max((float)tnSnowTop.z, 0.22)
                        + tTopX * ((float)tnSnowTop.x * 1.10)
                        + tTopZ * ((float)tnSnowTop.y * 1.10)
                        + float3(0.0, 1e-5, 0.0));

                    half3 tnSC1 = UnpackNormal(tex2D(_SnowNormal, uvSC1));
                    half3 tnSC2 = UnpackNormal(tex2D(_SnowNormal, uvSC2));
                    float3 tSC1 = tR1 / max(length(tR1), 0.20);
                    float3 tSC2 = tR2 / max(length(tR2), 0.20);
                    float3 vSC = vCliff / max(length(vCliff), 0.20);
                    half snowCliffBump = (half)1.25;
                    float3 snowCliffN1 = n * max((float)tnSC1.z, 0.22)
                        + tSC1 * ((float)tnSC1.x * (float)snowCliffBump)
                        + vSC * ((float)tnSC1.y * (float)snowCliffBump);
                    float3 snowCliffN2 = n * max((float)tnSC2.z, 0.22)
                        + tSC2 * ((float)tnSC2.x * (float)snowCliffBump)
                        + vSC * ((float)tnSC2.y * (float)snowCliffBump);
                    float3 snowCliffWorldN = normalize(lerp(snowCliffN1, snowCliffN2, (float)rockMix) + float3(0.0, 1e-5, 0.0));
                    float3 snowDriftWorldN = normalize(lerp(snowTopWorldN, snowCliffWorldN, (float)snowCliffBlend) + float3(0.0, 1e-5, 0.0));

                    float2 sunHoriz = sunDir.xz / max(length(sunDir.xz), 1e-4);
                    half aspectShift = (half)clamp(-dot(n.xz, sunHoriz) * 1.8, -1.8, 1.8);

                    float chuteA = sin(wp.x * 0.135 + wp.z * 0.105 + (float)rockLum * 2.2);
                    float chuteB = sin(wp.x * 0.195 - wp.z * 0.165 - (float)strataMask * 1.6);
                    float chuteC = cos(wp.x * 0.275 + wp.z * 0.225 + chuteA * 0.85);
                    half couloirSignal = (half)(chuteA * 0.45 + chuteB * 0.35 + chuteC * 0.20);
                    half rockChannel = ((half)0.52 - rockLum) * (half)2.4;
                    half couloirShift = clamp(couloirSignal * (half)1.85 + rockChannel * (half)1.05, (half)-2.8, (half)2.8);
                    half snowLineOffset = clamp(aspectShift + couloirShift, (half)-3.5, (half)3.5);

                    half heightAboveSnow = (half)(wp.y - _SnowLineHeight);
                    half altSnow = smoothstep((half)-1.4, (half)3.6, heightAboveSnow + snowLineOffset);

                    half cragSlope = saturate((half)(1.0 - rockWorldN.y));
                    half effectiveSlope = lerp(slope, cragSlope, (half)0.55) + max(cragSlope - slope, (half)0.0) * (half)0.22;

                    float ribWaveA = abs(sin(wp.x * 0.095 - wp.z * 0.078 + (float)rockLum * 3.6));
                    float ribWaveB = abs(sin(wp.x * 0.145 + wp.z * 0.122 - (float)strataMask * 2.1));
                    half rockRib = smoothstep((half)0.58, (half)0.92, (half)(ribWaveA * 0.62 + ribWaveB * 0.38))
                        * smoothstep((half)0.10, (half)0.26, effectiveSlope);

                    half ledgeShelf = smoothstep((half)0.48, (half)0.78, strataMask)
                        * ((half)1.0 - smoothstep((half)0.24, (half)0.36, slope));
                    half gullyRetain = saturate(couloirSignal * (half)0.5 + (half)0.5)
                        * smoothstep((half)0.68, (half)0.28, rockLum);

                    half highAltT = saturate(heightAboveSnow * (half)0.045);
                    half slopeLimit = lerp((half)0.24, (half)0.34, highAltT)
                        + ledgeShelf * (half)0.055
                        + gullyRetain * (half)0.040
                        - rockRib * (half)0.085;
                    half fractureBias = (rockLum - (half)0.48) * (half)0.11 - (strataMask - (half)0.5) * (half)0.05;
                    half slopeSignal = slopeLimit - (effectiveSlope + fractureBias);
                    half sheerShed = (half)1.0 - smoothstep((half)0.28, (half)0.38, effectiveSlope + rockRib * (half)0.07 - ledgeShelf * (half)0.03);
                    half snowSlopeMask = sheerShed * smoothstep((half)-0.035, (half)0.045, slopeSignal);

                    half summitBand = smoothstep((half)10.0, (half)24.0, heightAboveSnow)
                        * saturate(ledgeShelf * (half)0.85 + gullyRetain * (half)0.65)
                        * ((half)1.0 - smoothstep((half)0.31, (half)0.40, effectiveSlope + rockRib * (half)0.09));

                    half rawSnow = saturate(max(altSnow * snowSlopeMask, summitBand) * _SnowCoverage * outerMask);
                    half fractureEdge = (strataMask - (half)0.5) * (half)0.16 + ((half)0.5 - rockLum) * (half)0.22;
                    half snowMask = smoothstep((half)0.26, (half)0.50, rawSnow + fractureEdge * smoothstep((half)0.04, (half)0.32, rawSnow));

                    half snowThickness = saturate(
                        snowMask
                        * ((half)1.0 - smoothstep((half)0.12, (half)0.36, effectiveSlope) * (half)0.52)
                        * lerp((half)0.70, (half)1.05, gullyRetain));
                    half rockInherit = lerp((half)0.60, (half)0.44, snowThickness);
                    float3 snowN = normalize(lerp(snowDriftWorldN, rockWorldN, (float)rockInherit) + float3(0.0, 1e-5, 0.0));

                    half rawSnowNdotL = (half)dot(snowN, sunDir);
                    half snowNdotL = saturate(rawSnowNdotL);
                    half snowDirectMask = smoothstep((half)-0.06, (half)0.44, rawSnowNdotL);
                    half snowLee = saturate(-rawSnowNdotL * (half)1.25 + (half)0.15);
                    half snowSkyOcc = saturate((half)(snowN.y * 0.55 + 0.45));

                    half rockCreaseAO = lerp((half)0.68, (half)1.08, saturate(rockLum * (half)1.55));
                    half snowTexAO = lerp((half)0.78, (half)1.10, saturate((snowLum - (half)0.32) * (half)1.52));
                    half snowAO = snowTexAO * lerp((half)1.0, rockCreaseAO, rockInherit) * lerp((half)0.78, (half)1.08, snowSkyOcc);

                    half3 snowAlbedo = _SnowColor.rgb * lerp(half3(0.88, 0.91, 0.96), snowPhoto * (half)1.14, (half)0.88);
                    half ambientLum = dot(_AmbientColor.rgb, half3(0.299, 0.587, 0.114));
                    half shadowDepth = lerp((half)0.92, (half)0.54, snowLee);
                    half3 snowShadow = _SnowShadowColor.rgb
                        * lerp((half)0.74, (half)1.18, saturate(ambientLum * (half)1.65))
                        * shadowDepth
                        * lerp((half)0.86, (half)1.18, snowSkyOcc);
                    half3 snowDirect = _SunColor.rgb * (snowNdotL * (half)0.86 + snowDirectMask * (half)0.58);

                    float3 halfVec = normalize(sunDir + viewDir + float3(0.0, 1e-4, 0.0));
                    half snowSpecBase = pow(max((half)0.0001, saturate((half)dot(snowN, halfVec))), (half)36.0);
                    half snowCrystalGlint = pow(max((half)0.0001, saturate((half)dot(snowDriftWorldN, halfVec))), (half)72.0);
                    half glintMask = saturate(snowDirectMask * (half)1.25) * lerp((half)0.55, (half)1.35, saturate(snowLum * (half)1.15));
                    half3 snowSpec = _SunColor.rgb * (snowSpecBase * (half)0.24 + snowCrystalGlint * (half)0.38) * glintMask;

                    half3 snowLit = snowAlbedo * (snowShadow * lerp((half)1.0, (half)0.16, snowDirectMask) + snowDirect) * snowAO + snowSpec;

                    half snowFresnel = pow(max((half)0.0001, saturate((half)(1.0 - dot(snowN, viewDir)))), (half)2.4);
                    half peakAltBoost = saturate(heightAboveSnow * (half)0.055 + (half)0.28);
                    half alpenglowMask = saturate(smoothstep((half)0.0, (half)0.45, rawSnowNdotL) * (half)0.92 + snowFresnel * sunBack * snowDirectMask * (half)0.45) * peakAltBoost;
                    snowLit += _AlpenglowColor.rgb * (alpenglowMask * _AlpenglowStrength * lerp((half)0.80, (half)1.18, snowLum));

                    half snowMoonFacing = saturate((half)(dot(snowN, sunDir) * 0.65 + 0.35));
                    half snowTopSlope = smoothstep((half)0.28, (half)0.88, (half)snowN.y);
                    half snowMoonSheen = (snowTopSlope * (half)0.36 + snowFresnel * (half)0.55) * snowMoonFacing * lerp((half)0.72, (half)1.28, snowLum);
                    snowLit += _MoonGlowColor.rgb * (snowMoonSheen * _MoonGlowStrength * (half)0.95 * ridgeMask);

                    snowLit = SoftHighlightRollOff(snowLit);

                    half alpineRockMask = saturate(altSnow * ((half)1.0 - snowMask) * _SnowCoverage * outerMask);
                    lit *= lerp(half3(1.0, 1.0, 1.0), half3(0.66, 0.69, 0.76), alpineRockMask * (half)0.78);

                    half borderZone = saturate(smoothstep((half)0.06, (half)0.34, rawSnow) * ((half)1.0 - snowMask));
                    half creviceFrost = smoothstep((half)0.54, (half)0.24, rockLum) * smoothstep((half)0.34, (half)0.68, strataMask * (half)0.65 + (half)0.35);
                    half frostDust = saturate(borderZone * (creviceFrost * (half)0.62 + (half)0.10)) * _SnowCoverage;
                    lit = lerp(lit, snowLit * (half)0.88, frostDust * (half)0.45);

                    lit = lerp(lit, snowLit, snowMask);
                    snowPeakMask = saturate(altSnow * outerMask * _SnowCoverage);
                }

                half aerialDist = smoothstep((half)105.0, (half)345.0, (half)viewDist);
                half aerialRadial = smoothstep((half)0.30, (half)0.98, (half)i.uv.y);
                half valleyMist = smoothstep((half)82.0, (half)225.0, (half)viewDist) * ((half)1.0 - smoothstep((half)0.04, (half)0.46, altT)) * (half)0.30;
                half valleyBias = lerp((half)1.02, (half)0.22, altT);
                half aerialT = saturate((max(aerialDist, aerialRadial * (half)0.76) * valleyBias + valleyMist) * _AerialStrength * (half)0.68);
                aerialT *= lerp((half)1.0, (half)0.48, snowPeakMask);
                half distDesat = saturate(aerialDist * (half)0.22 * ((half)1.0 - snowPeakMask));
                half litLum = dot(lit, half3(0.299, 0.587, 0.114));
                lit = lerp(lit, half3(litLum, litLum, litLum), distDesat);
                lit = lerp(lit, _AerialColor.rgb, aerialT);

                fixed4 finalCol = fixed4(saturate(lit), 1.0);
                UNITY_APPLY_FOG(i.fogCoord, finalCol);
                return finalCol;
            }
            ENDCG
        }
    }
}
