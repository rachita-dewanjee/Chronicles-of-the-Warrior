// Glowing swirl for time portals: rotating spiral bands with a bright core and soft edge.
Shader "Chronicles/Portal"
{
    Properties { _Color ("Colour", Color) = (0.55, 0.85, 1, 1) _Color2 ("Core", Color) = (1, 1, 1, 1) _Speed ("Swirl Speed", Float) = 1.2 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha One  ZWrite Off  Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) float4 _Color, _Color2; float _Speed; CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert (A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; return o; }
            half4 frag (V i) : SV_Target
            {
                float2 c = (i.uv - 0.5) * float2(1.6, 1);
                float r = length(c), a = atan2(c.y, c.x);
                float swirl = sin(a * 4 + r * 18 - _Time.y * _Speed * 4) * 0.5 + 0.5;
                float rings = sin(r * 40 - _Time.y * _Speed * 6) * 0.5 + 0.5;
                float edge = saturate((0.5 - r) / 0.12);
                float core = saturate(1 - r * 3);
                float3 col = lerp(_Color.rgb * (0.4 + swirl * 0.8 + rings * 0.2), _Color2.rgb, core * 0.8);
                return half4(col, edge * (0.55 + swirl * 0.35 + core * 0.3));
            }
            ENDHLSL
        }
    }
}
