Shader "TreadShred/GroundBlend"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _MainTex ("Albedo (RGB)", 2D) = "white" {}
        _Glossiness ("Smoothness", Range(0, 1)) = 0.08
        _Metallic ("Metallic", Range(0, 1)) = 0.0
    }
    SubShader
    {
        Tags { "Queue" = "Geometry+5" "RenderType" = "Transparent" }
        Offset -1, -1
        ZWrite Off
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard alpha:fade keepalpha noshadow
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        half _Glossiness;
        half _Metallic;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
            fixed4 color : COLOR;
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            float n1 = sin(IN.worldPos.x * 0.11 + sin(IN.worldPos.z * 0.09) * 1.6);
            float n2 = cos(IN.worldPos.z * 0.15 - cos(IN.worldPos.x * 0.13) * 1.4);
            half breakup = (half)((n1 * 0.5 + n2 * 0.5) * 0.24);
            half baseAlpha = IN.color.a;
            half midEdge = sin(saturate(baseAlpha) * (half)3.14159265);
            half alpha = saturate(baseAlpha + breakup * midEdge);
            o.Albedo = c.rgb;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Alpha = alpha;
        }
        ENDCG
    }
    FallBack Off
}
