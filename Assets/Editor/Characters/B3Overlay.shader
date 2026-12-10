Shader "Hidden/B3Overlay"
{
    Properties { _ZTestMode ("ZTest", Float) = 4 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Overlay" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off ZTest [_ZTestMode] Cull Off Offset -2,-2
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p : POSITION; float4 c : COLOR; };
            struct V { float4 p : SV_POSITION; float4 c : COLOR; };
            V vert(A a) { V v; v.p = TransformObjectToHClip(a.p.xyz); v.c = a.c; return v; }
            half4 frag(V v) : SV_Target { return half4(v.c.rgb, 1); }
            ENDHLSL
        }
    }
}
