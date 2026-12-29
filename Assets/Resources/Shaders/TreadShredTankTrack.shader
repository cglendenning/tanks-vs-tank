Shader "TreadShred/TankTrack"
{
    Properties
    {
        _MainTex ("Track Albedo", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _ScrollV ("Scroll V", Float) = 0
        _MetallicSheen ("Metallic Sheen", Float) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            half _MetallicSheen;
            sampler2D _TreadShredSoilTex;
            float4 _TreadShredSoilUV;
            float _TreadShredGroundHeight;
            half _TreadShredGrounded;
            float4 _TreadShredShadowCast;

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float, _ScrollV)
            UNITY_INSTANCING_BUFFER_END(Props)

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                float3 worldPos : TEXCOORD2;
                fixed4 color : COLOR;
                UNITY_FOG_COORDS(3)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.pos = UnityObjectToClipPos(v.vertex);
                float scroll = UNITY_ACCESS_INSTANCED_PROP(Props, _ScrollV);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.uv.y += scroll;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.color = v.color * _Color;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                fixed3 tex = tex2D(_MainTex, i.uv).rgb;
                fixed3 albedo = tex * i.color.rgb;

                float3 n = normalize(i.worldNormal);
                float3 l = normalize(float3(-_TreadShredShadowCast.x, 1.0, -_TreadShredShadowCast.z));
                float3 v = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 h = normalize(l + v);

                half ndotl = saturate(dot(n, l));
                half wrap = saturate(dot(n, l) * 0.68 + 0.32);
                half spec = pow(saturate(dot(n, h)), 28.0) * _MetallicSheen * (0.4 + 0.6 * tex.r);
                half rim = pow(1.0 - saturate(dot(n, v)), 3.0) * 0.16;

                half3 ambient = half3(0.32, 0.33, 0.36);
                half3 key = half3(0.95, 0.94, 0.90) * (wrap * 0.82 + ndotl * 0.25);
                half3 col = albedo * (ambient + key) + half3(spec + rim * 0.65, spec + rim * 0.68, spec + rim * 0.74);
                half height = saturate((i.worldPos.y - _TreadShredGroundHeight) / 0.5);
                half3 sceneLight = ShadeSH9(half4(0.0, 1.0, 0.0, 1.0));
                half3 soil = tex2D(_TreadShredSoilTex, (i.worldPos.xz + i.worldPos.y * 1.7) * _TreadShredSoilUV.zw).rgb;
                half grain = dot(soil, half3(0.4, 0.4, 0.2));
                half caked = saturate(0.95 - height * 1.75 + (grain - 0.3) * 1.2) * 0.42;
                half3 grounded = lerp(col * (sceneLight * 0.5 + 0.6), soil * (sceneLight + 0.12) * (0.7 + wrap * 0.7), caked);
                grounded *= smoothstep(-0.35, 0.45, height) * (1.0 - 0.3 * smoothstep(0.45, 0.95, height)) * (1.0 - 0.75 * saturate(-n.y * 1.8));
                col = lerp(col, grounded, _TreadShredGrounded);
                fixed4 outCol = fixed4(col, 1.0);
                UNITY_APPLY_FOG(i.fogCoord, outCol);
                return outCol;
            }
            ENDCG
        }
    }
}
