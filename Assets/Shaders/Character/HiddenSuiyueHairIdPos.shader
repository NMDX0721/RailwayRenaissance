Shader "Hidden/SuiyueHairIdPos"
{
    Properties { _Hair("Hair flag", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "IdPos"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4x4 _W2H;
            float _Hair;
            struct A { float4 positionOS : POSITION; };
            struct V { float4 cs : SV_POSITION; float3 hp : TEXCOORD0; };
            V vert(A i)
            {
                V o; float3 wp = TransformObjectToWorld(i.positionOS.xyz);
                o.cs = TransformWorldToHClip(wp);
                o.hp = mul(_W2H, float4(wp, 1)).xyz;
                return o;
            }
            float4 frag(V i) : SV_Target { return _Hair > 0.5 ? float4(0, 0, 0, 0.5) : float4(i.hp, 1); }
            ENDHLSL
        }
    }
}
