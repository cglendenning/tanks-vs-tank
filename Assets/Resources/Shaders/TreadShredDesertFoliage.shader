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
                float3 vd = normalize(_WorldSpaceCameraPos - i.worldPos);

                half ndotl = (half)dot(wn, sd);
                half wrapDiffuse = (half)saturate((ndotl + 0.42) / 1.42);
                half directKey = (half)saturate(ndotl);
                half upHemi = (half)(wn.y * 0.5 + 0.5);
                half heightLight = (half)lerp(0.64, 1.06, saturate(i.uv.y));

                half3 ambient = _AmbientTint.rgb * lerp((half)0.68, (half)1.14, upHemi);
                half3 diffuse = _SunTint.rgb * ((wrapDiffuse * 0.66 + directKey * 0.36) * heightLight);

                float3 backDir = normalize(sd + wn * 0.35);
                half backView = (half)saturate(dot(-vd, backDir));
                half sss = backView * backView * backView * (half)(0.34 + 0.66 * saturate(i.uv.y));
                half3 sssTint = lerp(tex.rgb, half3(1.0, 1.0, 1.0), (half)0.22);
                half3 sssCol = _SunTint.rgb * sssTint * (sss * _Translucency);

                half fresnelBase = (half)saturate(1.0 - abs(dot(wn, vd)));
                half fresnel = fresnelBase * fresnelBase * fresnelBase;
                half rimSun = (half)saturate(dot(-vd, sd) * 0.55 + 0.45);
                half3 rimCol = _SunTint.rgb * (fresnel * rimSun * (0.16 + 0.22 * _Translucency) * (0.42 + 0.58 * saturate(i.uv.y)));

                half3 albedo = tex.rgb * i.color.rgb;
                half3 lit = albedo * (ambient + diffuse) + sssCol * i.color.rgb + rimCol * (albedo * 0.55 + half3(0.10, 0.10, 0.10));

                fixed4 col = fixed4(saturate(lit), 1.0);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
}
