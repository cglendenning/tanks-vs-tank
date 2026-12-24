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
            CGPROGRAM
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
                clip(tex.a - _Cutoff);

                float3 wn = normalize(i.worldNormal);
                float3 sd = normalize(_SunDir.xyz);
                float3 viewVec = _WorldSpaceCameraPos - i.worldPos;
                float viewDist = length(viewVec);
                float3 vd = viewVec / max(viewDist, 1e-4);

                half uvY = (half)saturate(i.uv.y);
                half radialX = (half)abs(i.uv.x * 2.0 - 1.0);
                half coreY = (half)saturate((uvY - 0.08) * 1.15);
                half coreDist = (half)sqrt(radialX * radialX * 0.88 + coreY * coreY * 1.10);
                half radialCore = (half)saturate(1.0 - coreDist);
                half verticalAO = (half)lerp(0.42, 1.05, smoothstep(0.0, 0.50, uvY));
                half cavityAO = verticalAO * lerp((half)1.0, (half)0.32, radialCore * (half)0.84 + radialCore * radialCore * (half)0.16);
                half outerCrown = (half)saturate(1.0 - radialCore) * (half)smoothstep(0.24, 0.90, uvY);

                half ndotl = (half)dot(wn, sd);
                half wrapDiffuse = (half)saturate((ndotl + 0.30) / 1.30);
                half directKey = (half)saturate(ndotl);
                half leeShade = saturate(-ndotl * (half)0.65 + (half)0.20);
                half upHemi = (half)(wn.y * 0.5 + 0.5);
                half crownLight = (half)lerp(0.50, 1.16, uvY) * lerp((half)0.74, (half)1.10, outerCrown);

                half clampedCavity = saturate(cavityAO);
                half ambientAO = lerp((half)0.46, (half)1.0, clampedCavity);
                half directAO = cavityAO * lerp((half)0.58, (half)1.0, clampedCavity);
                half3 coolAmb = _AmbientTint.rgb * lerp(half3(1.0, 1.0, 1.0), half3(0.84, 0.91, 1.08), leeShade);
                half3 ambient = coolAmb * lerp((half)0.44, (half)1.06, upHemi) * ambientAO;
                half3 diffuse = _SunTint.rgb * ((wrapDiffuse * (half)0.48 + directKey * (half)0.64) * crownLight * directAO);

                half rootGroundT = (half)(1.0 - smoothstep(0.0, 0.17, uvY));
                half3 foliageAlbedo = tex.rgb * i.color.rgb;
                half3 rootSoilAlbedo = _GroundColor.rgb * (half)0.62;
                half3 baseLit = foliageAlbedo * (ambient + diffuse);
                half3 rootSoilLit = rootSoilAlbedo * (_AmbientTint.rgb * (half)0.76 + _SunTint.rgb * (wrapDiffuse * (half)0.34 + (half)0.08));

                float3 backDir = normalize(sd + wn * 0.32);
                half backView = (half)saturate(dot(-vd, backDir));
                half sssMask = (half)smoothstep(0.18, 0.85, uvY) * lerp((half)0.35, (half)1.0, (half)saturate(1.0 - radialCore));
                half sss = backView * backView * backView * sssMask;
                half3 sssTint = lerp(tex.rgb, half3(1.0, 0.96, 0.84), (half)0.26);
                half3 sssCol = _SunTint.rgb * sssTint * (sss * _Translucency * (half)0.98);

                half fresnelBase = (half)saturate(1.0 - abs(dot(wn, vd)));
                half fresnel = fresnelBase * fresnelBase * ((half)0.35 + (half)0.65 * fresnelBase);
                half rimSun = (half)saturate(dot(-vd, sd) * 0.45 + 0.55);
                half rimCanopy = (half)smoothstep(0.26, 0.88, uvY) * lerp((half)0.35, (half)1.0, outerCrown);
                half3 rimCol = _RimColor.rgb * (fresnel * rimSun * rimCanopy * _RimStrength);

                half canopyFactor = (half)(1.0 - rootGroundT);
                half3 lit = lerp(baseLit, rootSoilLit, rootGroundT * (half)0.88)
                    + (sssCol * i.color.rgb + rimCol * (foliageAlbedo * (half)0.58 + half3(0.16, 0.16, 0.16))) * canopyFactor;

                half distHaze = smoothstep((half)56.0, (half)172.0, (half)viewDist) * _AerialStrength * (half)0.44;
                lit = lerp(lit, _AerialColor.rgb, distHaze);

                fixed4 col = fixed4(saturate(lit), 1.0);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
}
