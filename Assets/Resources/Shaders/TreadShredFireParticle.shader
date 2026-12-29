Shader "TreadShred/FireParticle"
{
    Properties
    {
        _MainTex ("Particle Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Intensity ("Intensity", Float) = 1.0
        _SrcBlend ("Src Blend", Float) = 5
        _DstBlend ("Dst Blend", Float) = 10
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Blend [_SrcBlend] [_DstBlend]
            Cull Off
            Lighting Off
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            half _Intensity;
            float _TreadShredGroundHeight;
            half _TreadShredGrounded;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                half height : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)).xyz;
                float surface = _TreadShredGroundHeight + 0.03;
                float3 eye = _WorldSpaceCameraPos;
                float reach = (eye.y - surface) / max(0.01, eye.y - world.y);
                float buried = step(world.y, surface) * step(surface, eye.y) * _TreadShredGrounded;
                o.height = lerp(1.0, world.y - _TreadShredGroundHeight, _TreadShredGrounded);
                o.pos = mul(UNITY_MATRIX_VP, float4(lerp(world, eye + (world - eye) * reach, buried), 1.0));
                o.color = v.color * _Color;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                half alpha = saturate(tex.a * i.color.a) * smoothstep(-0.85, 0.1, i.height);
                return half4(tex.rgb * i.color.rgb * _Intensity, alpha);
            }
            ENDCG
        }
    }
}
