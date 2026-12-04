Shader "RR/LampGlow"
{
    Properties { _Tint ("Tint", Color) = (1,1,1,0) _Size ("Size (halo)", Float) = 0.5 _Mode ("Mode 0 halo 1 shaft", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off Cull Off ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint; float _Size; float _Mode;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 nrm : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float fres : TEXCOORD1; };
            V vert(A i)
            {
                V o; o.uv = i.uv; o.fres = 1;
                if (_Mode < .5)
                {
                    float3 centre = TransformObjectToWorld(float3(0,0,0));
                    float3 vp = TransformWorldToView(centre) + float3(i.pos.xy * _Size * 2, 0);
                    o.cs = TransformWViewToHClip(vp);
                }
                else
                {
                    float3 wp = TransformObjectToWorld(i.pos.xyz);
                    float3 wn = TransformObjectToWorldNormal(i.nrm);
                    float3 vd = normalize(GetCameraPositionWS() - wp);
                    o.fres = pow(saturate(abs(dot(wn, vd))), 1.6);
                    o.cs = TransformWorldToHClip(wp);
                }
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float a;
                if (_Mode < .5) { float r = length(i.uv - .5) * 2; a = saturate(1 - r); a = a * a * a + pow(a, 9) * 2; }
                else { float t = i.uv.y; a = pow(saturate(1 - t), 1.7) * smoothstep(0, .03, t) * i.fres; }
                return half4(_Tint.rgb, _Tint.a * a);
            }
            ENDHLSL
        }
    }
}
