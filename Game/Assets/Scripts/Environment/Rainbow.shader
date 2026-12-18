// Soft additive rainbow band: red outside to violet inside, faded at the ends and edges.
Shader "Chronicles/Rainbow"
{
    Properties { _Alpha ("Alpha", Range(0,1)) = 0.5 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha One   ZWrite Off   Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) float _Alpha; CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert (A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; return o; }
            half4 frag (V i) : SV_Target
            {
                float t = 1 - i.uv.y;                                     // 0 = outer (red) ... 1 = inner (violet)
                float h = t * 0.8;
                float3 col = saturate(float3(abs(h * 6 - 3) - 1, 2 - abs(h * 6 - 2), 2 - abs(h * 6 - 4)));
                float band = sin(3.14159 * i.uv.y);                       // soft edges
                float ends = smoothstep(0.0, 0.25, i.uv.x) * smoothstep(1.0, 0.75, i.uv.x);   // fade into the ground
                return half4(col, _Alpha * band * band * ends);
            }
            ENDHLSL
        }
    }
}
