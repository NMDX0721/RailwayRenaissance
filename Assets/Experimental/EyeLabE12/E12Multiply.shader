// EyeLab E1.2-A lab only: the double-eyelid line as a multiply tint. At _Fade = 0 the pixel underneath is untouched, so the line can fade
// continuously with the blink without changing geometry and without showing the strip's outline. The texture holds LINEAR multipliers.
Shader "Hidden/RailwayRenaissance/Lab/E12Multiply"
{
    Properties { _BaseMap ("Tint (linear)", 2D) = "white" {} _Fade ("Fade", Range(0, 1)) = 1 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor Zero
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _Fade;
            CBUFFER_END

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            V vert(A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; return o; }

            half4 frag(V i) : SV_Target
            {
                half3 tint = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                return half4(lerp(half3(1, 1, 1), tint, _Fade), 1);
            }
            ENDHLSL
        }
    }
}
