// Rain-puddle surface for URP: planar reflection (from PuddleReflection) distorted by procedural ripples,
// Fresnel blend with dark water, and a soft irregular edge so it melts into the ground.
Shader "Chronicles/Puddle"
{
    Properties
    {
        _WaterColor ("Water Colour", Color) = (0.05, 0.06, 0.05, 1)
        _Reflectivity ("Reflectivity", Range(0, 1)) = 0.85
        _RippleStrength ("Ripple Distortion", Range(0, 0.05)) = 0.012
        _RippleScale ("Ripple Scale", Float) = 9
        _EdgeSoftness ("Edge Softness", Range(0.01, 0.5)) = 0.25
        _Seed ("Shape Seed", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_PuddleReflectionTex); SAMPLER(sampler_PuddleReflectionTex);
            float _RainIntensity;   // global, set by RainStorm
            CBUFFER_START(UnityPerMaterial)
                float4 _WaterColor; float _Reflectivity, _RippleStrength, _RippleScale, _EdgeSoftness, _Seed;
            CBUFFER_END

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 screen : TEXCOORD1; float3 wpos : TEXCOORD2; };

            V vert (A i)
            {
                V o; VertexPositionInputs p = GetVertexPositionInputs(i.pos.xyz);
                o.pos = p.positionCS; o.screen = ComputeScreenPos(p.positionCS); o.wpos = p.positionWS; o.uv = i.uv; return o;
            }

            float2 ripples (float2 w, float t)
            {
                float2 d = float2(sin(w.x * _RippleScale + t * 1.7) + sin(w.y * _RippleScale * 1.3 - t * 1.3),
                                  cos(w.y * _RippleScale + t * 1.5) + cos((w.x + w.y) * _RippleScale * 0.8 + t));
                return d * 0.25;
            }

            half4 frag (V i) : SV_Target
            {
                float2 c = i.uv - 0.5;
                float ang = atan2(c.y, c.x);
                float wobble = 0.08 * sin(ang * 3 + _Seed) + 0.05 * sin(ang * 5 + _Seed * 2.3);   // irregular outline
                float r = length(c) * 2.4 - wobble;   // shrink so the wobbly outline never reaches the quad's square edge
                float alpha = saturate((1 - r) / _EdgeSoftness);
                clip(alpha - 0.01);

                float2 suv = i.screen.xy / i.screen.w;
                suv.x = 1 - suv.x;                                   // reflection image is mirrored left-right
                float rain = _RainIntensity;
                // Rain: faster, stronger ripples plus scattered raindrop rings
                float2 cell = floor(i.wpos.xz * 4); float2 f = frac(i.wpos.xz * 4) - 0.5;
                float tdrop = frac(_Time.y * 1.3 + frac(sin(dot(cell, float2(12.9, 78.2))) * 43758.5));
                float ring = sin((length(f) - tdrop * 0.5) * 60) * saturate(1 - tdrop) * saturate(0.5 - length(f)) * rain;
                suv += ripples(i.wpos.xz, _Time.y * (1 + rain * 2)) * _RippleStrength * (1 + rain * 1.5) + ring * 0.01;
                half3 refl = SAMPLE_TEXTURE2D(_PuddleReflectionTex, sampler_PuddleReflectionTex, suv).rgb;

                float3 view = normalize(GetCameraPositionWS() - i.wpos);
                float fresnel = pow(1 - saturate(view.y), 3) * 0.6 + 0.4;   // grazing angles reflect more
                half3 col = lerp(_WaterColor.rgb, refl, _Reflectivity * fresnel);
                return half4(col, alpha * 0.95);
            }
            ENDHLSL
        }
    }
}
