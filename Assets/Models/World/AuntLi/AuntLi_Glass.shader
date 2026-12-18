// Aunt Li's existing window joinery, no scene copies or emissive outdoor images.
Shader "RailwayRenaissance/World/AuntLiGlass"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "SingleSheet"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            ZTest LEqual
            ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Resources/Shaders/WufengLight.hlsl"
            struct In
            {
                float4 vertex:POSITION;
                float3 normal:NORMAL;
                float2 uv:TEXCOORD0;
                float2 localXZ:TEXCOORD1;
                float4 age:COLOR;
            };
            struct Out
            {
                float4 pos:SV_POSITION;
                float3 ws:TEXCOORD0;
                float3 n:TEXCOORD1;
                float2 uv:TEXCOORD2;
                float2 localXZ:TEXCOORD3;
                half2 age:COLOR;
            };
            Out Vert(In v)
            {
                Out o;
                o.ws=TransformObjectToWorld(v.vertex.xyz);
                o.pos=TransformWorldToHClip(o.ws);
                o.n=TransformObjectToWorldNormal(v.normal);
                o.localXZ=v.localXZ;o.uv=v.uv;o.age=v.age.rg;
                return o;
            }
            half4 Frag(Out i):SV_Target
            {
                float3 V=GetWorldSpaceNormalizeViewDir(i.ws);
                float3 n=normalize(i.n);
                n*=dot(n,V)<0?-1:1;
                float3 N=TransformWorldToObjectDir(n);
                float side=i.localXZ.x<-2.61 && i.localXZ.y>3.24 && i.localXZ.y<6.25?1:0;
                float3 toRoom=side>.5?float3(1,0,0):float3(0,0,i.localXZ.y<5.1?1:-1);
                float inside=step(.02,dot(N,toRoom));
                float3 r=reflect(-V,n);
                float sky=_WufengAirColor.a>.002?saturate(_WufengSkyDay):1.0;
                float3 air=_WufengAirColor.a>.002?_WufengAirColor.rgb:float3(.41,.58,.76);
                float3 skyR=lerp(air*.50,float3(.43,.58,.75),sky*.54)*lerp(.28,.98,saturate(r.y*.59+.57));
                float3 roomR=lerp(float3(.318,.152,.062),float3(.278,.294,.289),sky)*
                    lerp(.54,1.,saturate(r.y*.55+.50));
                float Fresnel=.035+.55*pow(1-saturate(dot(n,V)),5);
                float2 uv=i.uv;
                float2 e=min(uv,1-uv);
                float salt=i.age.x*14.7;
                float broad=WufengNoise(uv*float2(7.,11.)+salt);
                float broken=WufengNoise(uv*float2(21.,47.)+salt*2.6);
                float falloff=max(1-smoothstep(.009,.107,max(0.,min(e.x,e.y))),.44*(1-smoothstep(.05,.31,uv.y)));
                // Putty haze and age are strongest along the sill. Leave the optical centre almost clear.
                float dust=falloff*(.020+.132*smoothstep(.15,.89,broad*.64+broken*.36))*lerp(.78,1.34,i.age.y);
                float alpha=min(.56,Fresnel+dust);
                float3 shade=lerp(skyR,roomR,inside);
                Light sun=GetMainLight();
                float sliver=.125*pow(saturate(dot(r,sun.direction)),98.)*WufengSunOn(sun.color)*WufengCloudShade(i.ws)*(1-inside);
                shade+=sliver*WufengSunLight(sun.color);
                float3 haze=lerp(float3(.159,.144,.126),float3(.454,.484,.415),sky);
                return half4(shade*Fresnel+haze*dust,alpha);
            }
            ENDHLSL
        }
    }
}

