// Fills a marked window with flat dark before the mouse way is drawn, so a gap in the rock rim shows darkness and never the sky.
// Shares the stencil mark made by MousePortal; depth is neither tested nor written, the way draws over it.
Shader "RailwayRenaissance/MouseBackdrop"
{
    Properties { _Color ("Colour", Color) = (0.012, 0.010, 0.008, 1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+2" }
        Pass
        {
            Name "Backdrop"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back
            ZWrite Off
            ZTest Always
            Stencil { Ref 150 Comp Equal Pass Keep }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            half4 _Color;
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes input) { Varyings o; o.positionCS = TransformObjectToHClip(input.positionOS.xyz); return o; }
            half4 frag(Varyings input) : SV_Target { return _Color; }
            ENDHLSL
        }
    }
}
