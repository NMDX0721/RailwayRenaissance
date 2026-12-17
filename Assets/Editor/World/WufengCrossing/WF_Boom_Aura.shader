// Editor-only painted fluorescence soft edge, attached to each actual rotating boom.
Shader "RailwayRenaissance/World/Review/BoomAura185"
{
    Properties { [MainTexture] _BaseMap("Original print", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+13" }
        Pass
        {
            Name "LocalPaintAura"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend One One
            ColorMask RGB
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Resources/Shaders/WufengLight.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
            CBUFFER_END
            struct A { float3 p:POSITION; float2 uv:TEXCOORD0; float2 kind:TEXCOORD1; };
            struct V { float4 p:SV_POSITION; float3 ws:TEXCOORD0; float2 uv:TEXCOORD1; float2 kind:TEXCOORD2; };
            V Vert(A a)
            {
                V o;
                o.ws=TransformObjectToWorld(a.p);
                o.p=TransformWorldToHClip(o.ws);
                o.uv=a.uv;
                o.kind=a.kind;
                return o;
            }
            half Ink(float2 q) { return 1-SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,q).a; }
            half4 Frag(V i):SV_Target
            {
                half dark=_WufengAirColor.a>0?1-smoothstep(.16,.69,_WufengSkyDay):0;
                clip(dark-.002);
                float3 facingDir=TransformObjectToWorldNormal(float3(0,0,i.kind.y));
                half facing=dot(GetWorldSpaceNormalizeViewDir(i.ws),facingDir);
                clip(facing-.035);
                half practical;
                if(i.kind.x>.5)
                {
                    // Blur ONLY the alpha of the actual light pigment; there is no second drawn glyph.
                    float2 uv=float2((118-i.uv.x*102/.212)/1024,
                        1-(905-i.uv.y*102/.212)/1024);
                    float2 d=float2(.0098,.0098);
                    half core=Ink(uv);
                    half cross=Ink(uv+float2(d.x,0))+Ink(uv-float2(d.x,0))+
                        Ink(uv+float2(0,d.y))+Ink(uv-float2(0,d.y));
                    half corner=Ink(uv+d)+Ink(uv-d)+Ink(uv+float2(d.x,-d.y))+Ink(uv+float2(-d.x,d.y));
                    practical=(cross*.157+corner*.093)*.073*(1-.81*core);
                    practical*=1-smoothstep(.122,.174,max(abs(i.uv.x),abs(i.uv.y)));
                }
                else
                {
                    // A small transparent edge haze on the light bands. The black hinge, side
                    // furniture and red paint have no added pass or halo geometry.
                    float2 q=abs(i.uv);
                    half sideFade=1-smoothstep(.75,1,q.x);
                    half heightFade=1-smoothstep(.63,1,q.y);
                    half inkCore=1-smoothstep(.32,.58,q.y);
                    practical=.053*sideFade*heightFade*exp2(-q.y*q.y*2.9)*(1-.70*inkCore);
                }
                float meters=distance(_WorldSpaceCameraPos,i.ws);
                half falloff=1-smoothstep(38,90,meters);
                return half4(dark*practical*falloff*smoothstep(.045,.57,facing)*half3(.77,.88,1.0),0);
            }
            ENDHLSL
        }
    }
}

