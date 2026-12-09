Shader "RailwayRenaissance/UnderwearGlow"
{
    Properties
    {
        [MainTexture] _BaseMap("Print (RGB) + glow halo (A)", 2D) = "white" {}
        _Intensity("Emission Intensity", Range(0, 4)) = 1.2
        _PulseAmount("Pulse Amount", Range(0, 0.5)) = 0.14
        _PulseSpeed("Pulse Speed", Range(0, 8)) = 2.2
        _HaloGain("Halo Gain (night boost)", Range(0, 4)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half _Intensity;
                half _PulseAmount;
                half _PulseSpeed;
                half _HaloGain;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half pulse = 1.0h + _PulseAmount * sin(_Time.y * _PulseSpeed);
                // self-lit: colour is boosted (HDR, feeds Bloom when it is on) and ignores scene lighting
                half3 rgb = t.rgb * _Intensity * pulse;
                // the halo lives in the semi-transparent border of the texture; _HaloGain makes it wider/brighter at night
                half a = t.a > 0.99h ? 1.0h : saturate(t.a * _HaloGain);
                return half4(rgb, a);
            }
            ENDHLSL
        }
    }
}
