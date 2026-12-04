// A window through a wall that was never cut. Two materials share this shader and are drawn one after the other:
//  1. "mark": the arch card in front of the wall leaves a stencil mark where it is seen (depth tested as usual, nothing drawn);
//  2. "clear": the same card, where marked, wipes the depth behind it to the far plane (nothing drawn).
// The mouse way built behind the wall is drawn after these two, so it shows through the arch and nowhere else.
Shader "RailwayRenaissance/MousePortal"
{
    Properties
    {
        _Ref ("Stencil reference", Float) = 150
        _Comp ("Stencil compare", Float) = 8
        _Pass ("Stencil pass op", Float) = 2
        _ZTest ("Depth test", Float) = 4
        _ZWrite ("Depth write", Float) = 0
        _Far ("Write the far plane", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+1" }
        Pass
        {
            Name "Portal"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back
            ZWrite [_ZWrite]
            ZTest [_ZTest]
            ColorMask 0
            // the card sits only a few millimetres off the wall; while the train runs far from the origin the two surfaces' depths jitter
            // against each other, so the arch would flicker on and off. A small pull towards the eye keeps the card in front.
            Offset -2, -60
            Stencil { Ref [_Ref] Comp [_Comp] Pass [_Pass] }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _Far;
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                if (_Far > 0.5)
                {
                    #if UNITY_REVERSED_Z
                    output.positionCS.z = 0;
                    #else
                    output.positionCS.z = output.positionCS.w;
                    #endif
                }
                return output;
            }
            half4 frag(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
