// EyeLab E1.1 diagnostics only: unlit vertex colour, double sided.
Shader "Hidden/RR/E11VColor"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p : POSITION; float4 c : COLOR; };
            struct V { float4 p : SV_POSITION; float4 c : COLOR; };
            V vert(A i) { V o; o.p = TransformObjectToHClip(i.p.xyz); o.c = i.c; return o; }
            half4 frag(V i) : SV_Target { return half4(i.c.rgb, 1); }
            ENDHLSL
        }
    }
}
