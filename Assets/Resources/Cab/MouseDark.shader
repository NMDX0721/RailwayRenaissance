// The dark that closes the far ends of the mouse way: a flat colour, so that no sky or light is ever reflected in it.
Shader "RailwayRenaissance/MouseDark"
{
    Properties { _Color ("Colour", Color) = (0.012, 0.010, 0.008, 1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+3" }
        Pass
        {
            Name "Dark"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes input) { Varyings o; o.positionCS = TransformObjectToHClip(input.positionOS.xyz); return o; }
            half4 frag(Varyings input) : SV_Target { return half4(_Color.rgb, 1); }
            ENDHLSL
        }
    }
}
