Shader "Hidden/RR/PreviewDiag"
{
    Properties { _BaseMap("b",2D)="white"{} _BumpMap("n",2D)="bump"{} _Mode("m",Float)=0 _Scale("s",Float)=1 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            float _Mode; float _Scale;
            struct A { float4 p:POSITION; float3 n:NORMAL; float4 t:TANGENT; float2 uv:TEXCOORD0; float4 c:COLOR; };
            struct V { float4 pos:SV_POSITION; float3 n:TEXCOORD0; float3 t:TEXCOORD1; float3 b:TEXCOORD2; float2 uv:TEXCOORD3; float4 c:TEXCOORD4; };
            V vert(A i){ V o; o.pos=TransformObjectToHClip(i.p.xyz); VertexNormalInputs ni=GetVertexNormalInputs(i.n,i.t);
                o.n=ni.normalWS; o.t=ni.tangentWS; o.b=ni.bitangentWS; o.uv=i.uv; o.c=i.c; return o; }
            half4 frag(V i):SV_Target
            {
                float3 n=normalize(i.n), t=normalize(i.t), b=normalize(i.b);
                if(_Mode<0.5) return half4(SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb,1);
                if(_Mode<1.5) return half4(n*0.5+0.5,1);
                if(_Mode<2.5) return half4(t*0.5+0.5,1);
                if(_Mode<3.5) return half4(b*0.5+0.5,1);
                if(_Mode<4.5) return half4(i.c.rgb,1);
                if(_Mode<5.5){ float2 g=floor(i.uv*64); float c=fmod(g.x+g.y,2); return half4(lerp(float3(.15,.15,.15),float3(.95,.95,.95),c)*float3(frac(i.uv.x*4),frac(i.uv.y*4),0.6),1); }
                if(_Mode<6.5){ float3 nt=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv),_Scale); float3 w=normalize(mul(nt,float3x3(t,b,n))); return half4(w*0.5+0.5,1); }
                if(_Mode<7.5) return half4(i.uv.x,i.uv.y,0,1);
                // 8: simple lambert with mesh normal, flat grey
                float3 L=normalize(float3(0.4,0.6,0.7)); return half4(saturate(dot(n,L)*0.5+0.5).xxx*0.85,1);
            }
            ENDHLSL
        }
    }
}
