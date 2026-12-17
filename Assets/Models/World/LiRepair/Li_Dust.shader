// Six small ribbons under actual broken roof panels, faded by cloud and solar elevation.
Shader "RailwayRenaissance/World/LiRepairDust"
{
    Properties { _Dust("Dust density", Range(0,0.22)) = 0.139 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite Off
            Blend One One
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Resources/Shaders/WufengLight.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Dust;
            CBUFFER_END
            struct App { float4 vertex:POSITION; float2 uv:TEXCOORD0; float2 localXZ:TEXCOORD1; };
            struct Stage { float4 cs:SV_POSITION; float2 uv:TEXCOORD0; float3 ws:TEXCOORD1; float factor:TEXCOORD2; };
            Stage vert(App i)
            {
                Stage o;
                float3 d=normalize(_WufengSunDir.xyz+float3(0,.00001,0));
                float3 p=TransformObjectToWorld(i.vertex.xyz);
                float top=TransformObjectToWorld(float3(0,0,0)).y+2.761+.112*(i.localXZ.y-2.252);
                float fall=max(0,top-p.y);
                p.xz-=fall*d.xz/max(.32,d.y);
                o.cs=TransformWorldToHClip(p);
                o.ws=p;
                o.uv=i.uv;
                o.factor=smoothstep(.268,.56,d.y)*saturate(_WufengSkyDay)*(1.0-.84*saturate(_WufengStormCloud));
                return o;
            }
            half4 frag(Stage i):SV_Target
            {
                float crossSection=1-smoothstep(.08,.99,abs(i.uv.x*2-1));
                float altitude=(1-smoothstep(.00,1,i.uv.y))*smoothstep(.0,.078,i.uv.y);
                float grain=.74+.43*WufengNoise(i.uv*float2(10,1.2));
                float glow=crossSection*altitude*grain*i.factor*_Dust*WufengCloudShade(i.ws);
                return half4(half3(1,.768,.462)*glow,0);
            }
            ENDHLSL
        }
    }
}
