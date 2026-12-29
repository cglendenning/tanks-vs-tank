Shader "TreadShred/ChurnedSoil"
{
    SubShader
    {
        Tags { "Queue" = "Transparent-11" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            ZWrite Off
            Cull Off
            Offset -2, -2
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ VERTEXLIGHT_ON
            #include "UnityCG.cginc"

            sampler2D _TreadShredSoilTex;
            float4 _TreadShredSoilUV;
            float _TreadShredGroundHeight;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 light : TEXCOORD1;
                half2 shape : TEXCOORD2;
                UNITY_FOG_COORDS(3)
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 world = mul(unity_ObjectToWorld, float4(v.vertex.x, 0.0, v.vertex.z, 1.0)).xyz;
                world.y = _TreadShredGroundHeight + v.vertex.y;
                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                o.uv = (world.xz - _TreadShredSoilUV.xy) * _TreadShredSoilUV.zw;
                half3 light = ShadeSH9(half4(0.0, 1.0, 0.0, 1.0));
                #ifdef VERTEXLIGHT_ON
                light += Shade4PointLights(
                    unity_4LightPosX0, unity_4LightPosY0, unity_4LightPosZ0,
                    unity_LightColor[0].rgb, unity_LightColor[1].rgb, unity_LightColor[2].rgb, unity_LightColor[3].rgb,
                    unity_4LightAtten0, world, float3(0.0, 1.0, 0.0));
                #endif
                o.light = light * v.color.r * 2.0;
                o.shape = half2(v.color.a, 0.0);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                half3 soil = tex2D(_TreadShredSoilTex, i.uv).rgb;
                half grain = dot(tex2D(_TreadShredSoilTex, i.uv * 3.7).rgb, half3(0.4, 0.4, 0.2));
                half edge = smoothstep(0.12, 0.62, i.shape.x + (grain - 0.3) * 0.7);
                fixed4 color = fixed4(soil * i.light * (0.78 + grain * 0.7), edge);
                UNITY_APPLY_FOG(i.fogCoord, color);
                return color;
            }
            ENDCG
        }
    }
}
