// Minimal additive particle shader that renders in HDRP (the pack's graphs are URP-only): texture * vertex colour * tint.
Shader "Custom/SlashAdditiveHDRP"
{
    Properties { _MainTex ("Texture", 2D) = "white" {} [HDR] _Tint ("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "ForwardOnly" Tags { "LightMode"="ForwardOnly" }
            Blend One One  ZWrite Off  Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_ST; float4 _Tint;
            struct a { float4 v : POSITION; float4 c : COLOR; float4 uv : TEXCOORD0; };
            struct v2f { float4 p : SV_POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
            v2f vert (a i) { v2f o; o.p = UnityObjectToClipPos(i.v); o.c = i.c; o.uv = TRANSFORM_TEX(i.uv.xy, _MainTex); return o; }
            float4 frag (v2f i) : SV_Target { float4 t = tex2D(_MainTex, i.uv) * i.c * _Tint; return float4(t.rgb * t.a, 0); }
            ENDHLSL
        }
    }
}
