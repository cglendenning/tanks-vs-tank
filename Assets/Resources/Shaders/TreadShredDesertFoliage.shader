Shader "TreadShred/DesertFoliage"
{
    Properties
    {
        _MainTex ("Foliage (RGBA)", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha Cutoff", Range(0.05, 0.8)) = 0.34
        _SunDir ("Sun Direction", Vector) = (-0.24, 0.28, 0.92, 0)
        _SunTint ("Sun Tint", Color) = (1.0, 0.88, 0.68, 1)
        _AmbientTint ("Ambient Tint", Color) = (0.48, 0.44, 0.46, 1)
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
                half lightFactor : TEXCOORD2;
                UNITY_FOG_COORDS(1)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color * _Color;
                float3 wn = normalize(UnityObjectToWorldNormal(v.normal));
                float3 sd = normalize(_SunDir.xyz);
                half wrap = (half)saturate(dot(wn, sd) * 0.55 + 0.55);
                o.lightFactor = wrap;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                clip(tex.a - _Cutoff);
                half3 lighting = _AmbientTint.rgb + _SunTint.rgb * (i.lightFactor * (half)(0.52 + i.uv.y * 0.48));
                fixed4 col = fixed4(saturate(tex.rgb * i.color.rgb * lighting), 1.0);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
}
