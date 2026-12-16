// EyeLab E1.2-H2 diagnostics: draws the whole surface without culling. White = first surface seen from its front,
// red = first surface seen from behind (the view ray went through an open edge: a leak, whether or not it is enclosed).
Shader "Hidden/RailwayRenaissance/Lab/H2Backface"
{
    Properties { _BaseColor ("Front", Color) = (1,1,1,1) _BackColor ("Back", Color) = (1,0,0,1) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor; float4 _BackColor;
            CBUFFER_END
            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 frag(float4 positionCS : SV_POSITION, bool front : SV_IsFrontFace) : SV_Target { return front ? _BaseColor : _BackColor; }
            ENDHLSL
        }
    }
}
