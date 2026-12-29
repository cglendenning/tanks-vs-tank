Shader "TreadShred/GroundShadow"
{
    Properties
    {
        _MainTex ("Shape (alpha)", 2D) = "white" {}
        _Strength ("Strength", Range(0, 2)) = 1
        _Layers ("Light Samples", Float) = 1
        _LightOffset ("Light Sample Offset", Vector) = (0, 0, 0, 0)
        [HideInInspector] _StencilBit ("Stencil Bit", Float) = 128
        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _StencilPass ("Stencil Pass", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            ZWrite Off
            Cull Off
            Offset -3, -3
            Blend SrcAlpha OneMinusSrcAlpha
            Stencil
            {
                Ref [_StencilBit]
                ReadMask [_StencilBit]
                WriteMask [_StencilBit]
                Comp [_StencilComp]
                Pass [_StencilPass]
            }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            half _Strength;
            half _Layers;
            float4 _LightOffset;
            float _TreadShredGroundHeight;
            float4 _TreadShredShadowCast;
            fixed4 _TreadShredShadowColor;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float height = max(0.0, world.y - _TreadShredGroundHeight);
                world.xz += (_TreadShredShadowCast.xz + _LightOffset.xy) * height;
                world.y = _TreadShredGroundHeight + 0.02;
                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1.0));
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                half shape = tex2D(_MainTex, i.uv).a;
                half dark = saturate(_TreadShredShadowColor.a * _Strength);
                half share = 1.0 - pow(1.0 - min(dark, 0.98), 1.0 / _Layers);
                return fixed4(_TreadShredShadowColor.rgb * 0.5, share * shape);
            }
            ENDCG
        }
    }
}
