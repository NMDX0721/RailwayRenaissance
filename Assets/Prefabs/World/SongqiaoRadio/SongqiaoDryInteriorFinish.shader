Shader "RailwayRenaissance/World/Songqiao Dry Interior Finish"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (.3,.3,.3,1)
        _Smoothness("Smoothness", Range(0,1)) = .22
        _Metallic("Metallic", Range(0,1)) = .15
        _DryGrain("Dry brushed variation", Range(0,.14)) = .058
        _Cutoff("Alpha cutoff", Range(0,1)) = .5
        [HideInInspector] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            // Reuse project light roll-off and painted-noise primitives. Do not apply the exterior rain/snow
            // or range fog helpers to a dry indoor object; no reliance on cab window matrices/globals.
            #include "Assets/Resources/Shaders/WufengLight.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Smoothness;
                half _Metallic;
                half _DryGrain;
                half _Cutoff;
                float _Cull;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            struct In { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Out
            {
                float4 positionCS : SV_POSITION;
                float3 ws : TEXCOORD0;
                float3 os : TEXCOORD1;
                half3 normal : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half4 fogAndVertexLight : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            Out vert(In i)
            {
                Out o=(Out)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_TRANSFER_INSTANCE_ID(i,o);
                VertexPositionInputs v=GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS=v.positionCS;
                o.ws=v.positionWS;
                o.os=i.positionOS.xyz;
                o.normal=TransformObjectToWorldNormal(i.normalOS);
                o.uv=TRANSFORM_TEX(i.uv,_BaseMap);
                o.fogAndVertexLight=half4(ComputeFogFactor(v.positionCS.z),VertexLighting(v.positionWS,o.normal));
                return o;
            }
            void AccumDryLight(Light l,half3 n,half3 v,half gloss,half metal,half3 tone,inout half3 diff,inout half3 sheen)
            {
                half noL=dot(n,l.direction);
                half feather=lerp(saturate(noL),WufengLit(noL,1.0),.23h);
                half3 e=l.color*l.distanceAttenuation*l.shadowAttenuation*tone;
                diff+=e*feather;
                half nh=saturate(dot(n,SafeNormalize(l.direction+v)));
                // Bounded very soft rubbed-metal sheen. No baked light and no sky mirror on the Bakelite.
                sheen+=e*pow(nh,lerp(12.0h,54.0h,gloss))*saturate(noL)*gloss*(.065h+.12h*metal);
            }
            half4 frag(Out i):SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 n=normalize(i.normal);
                half3 v=SafeNormalize(GetWorldSpaceViewDir(i.ws));
                half3 paint=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
                float3 body=i.os;
                // Local-space, not camera-space: doesn't swim when the player rounds the corner.
                float wear=WufengNoise(body.zy*6.2+body.x*2.3)*.72+WufengNoise(body.xy*15.0+13.0)*.28-.5;
                float micro=WufengNoise(body.zy*47.0+body.x*12.8+5.0)-.5;
                float microVisibility=1.0-saturate(max(length(ddx(body)),length(ddy(body)))*49.0);
                half g=saturate(_Smoothness+_DryGrain*wear*.64h);
                paint*=1.0h+_DryGrain*(wear*1.1h+micro*microVisibility*.22h);
                paint*=1.0h+_DryGrain*wear*half3(.35h,.05h,-.16h);

                float2 screenUV=GetNormalizedScreenSpaceUV(i.positionCS);
                half a=1.0h;
                #ifdef _SCREEN_SPACE_OCCLUSION
                    a=lerp(1.0h,GetScreenSpaceAmbientOcclusion(screenUV).indirectAmbientOcclusion,.65h);
                #endif
                half3 diff=max(0.0h,SampleSH(n))*half3(.98h,1.00h,1.06h)*.97h;
                half3 sheen=0;
                AccumDryLight(GetMainLight(TransformWorldToShadowCoord(i.ws)),n,v,g,_Metallic,half3(1.035h,1.0h,.955h),diff,sheen);
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData=(InputData)0;
                    inputData.positionWS=i.ws;
                    inputData.normalizedScreenSpaceUV=screenUV;
                    uint count=GetAdditionalLightsCount();
                    #if USE_CLUSTER_LIGHT_LOOP
                        UNITY_LOOP for(uint l=0;l<min(URP_FP_DIRECTIONAL_LIGHTS_COUNT,MAX_VISIBLE_LIGHTS);l++)
                            AccumDryLight(GetAdditionalLight(l,i.ws,half4(1,1,1,1)),n,v,g,_Metallic,1.0h,diff,sheen);
                    #endif
                    LIGHT_LOOP_BEGIN(count)
                        AccumDryLight(GetAdditionalLight(lightIndex,i.ws,half4(1,1,1,1)),n,v,g,_Metallic,1.0h,diff,sheen);
                    LIGHT_LOOP_END
                #elif defined(_ADDITIONAL_LIGHTS_VERTEX)
                    diff+=i.fogAndVertexLight.yzw;
                #endif
                half3 col=paint*diff*(1.0h-.22h*_Metallic)*a + sheen*lerp(half3(1,1,1),paint,_Metallic);
                return half4(MixFog(col,i.fogAndVertexLight.x),1);
            }
            ENDHLSL
        }
        UsePass "RailwayRenaissance/AnimeInterior/ShadowCaster"
        UsePass "RailwayRenaissance/AnimeInterior/DepthOnly"
        UsePass "RailwayRenaissance/AnimeInterior/DepthNormals"
    }
    Fallback "Universal Render Pipeline/Lit"
}


