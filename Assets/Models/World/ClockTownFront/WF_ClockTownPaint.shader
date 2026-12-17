Shader "Railway/Wufeng/ClockTownPaint"
{
    Properties
    {
        _BaseMap ("Source grain", 2D) = "white" {}
        _BaseColor ("Material swatch", Color) = (1,1,1,1)
        _Grain ("Grain influence", Range(0,1)) = .25
        _Glow ("Local lens glow", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Grain;
            half _Glow;
        CBUFFER_END
        struct Attributes
        {
            float4 positionOS : POSITION;
            half3 normalOS : NORMAL;
            half4 weather : COLOR;
            float2 uv : TEXCOORD0;
        };
        ENDHLSL
        Pass
        {
            Name "Town Daylight"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half3 weather : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half fog : TEXCOORD4;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs p=GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS=p.positionCS;
                output.positionWS=p.positionWS;
                output.normalWS=TransformObjectToWorldNormal(input.normalOS);
                output.weather=input.weather.rgb;
                output.uv=TRANSFORM_TEX(input.uv,_BaseMap);
                output.fog=ComputeFogFactor(p.positionCS.z);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half3 n=normalize(input.normalWS);
                half3 day=max(SampleSH(n)*.58,lerp(half3(.31,.36,.43),half3(.48,.52,.60),saturate(n.y*.75+.24)));
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord=ComputeScreenPos(TransformWorldToHClip(input.positionWS));
                #else
                    float4 shadowCoord=TransformWorldToShadowCoord(input.positionWS);
                #endif
                Light main=GetMainLight(shadowCoord);
                day+=main.color*(.77*saturate(dot(main.direction,n))*main.distanceAttenuation*main.shadowAttenuation);
                #if defined(_ADDITIONAL_LIGHTS)
                uint count=GetAdditionalLightsCount();
                for(uint j=0;j<count;++j)
                {
                    Light l=GetAdditionalLight(j,input.positionWS);
                    day+=l.color*(.51*saturate(dot(l.direction,n))*l.distanceAttenuation*l.shadowAttenuation);
                }
                #endif
                half3 source=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,input.uv).rgb;
                half grain=lerp(1.0,saturate(.83+dot(source,half3(.2126,.7152,.0722))*.68),_Grain);
                half3 a=_BaseColor.rgb*max(input.weather,half3(.55,.55,.55))*grain;
                return half4(MixFog(a*day+a*_Glow,input.fog),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Town Depth"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            Cull Back
            ColorMask R
            HLSLPROGRAM
            #pragma vertex ToDepth
            #pragma fragment Depth
            float4 ToDepth(Attributes v) : SV_POSITION { return TransformObjectToHClip(v.positionOS.xyz); }
            half4 Depth(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "Town Shadow"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            Cull Back
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ToShadow
            #pragma fragment Empty
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            float4 ToShadow(Attributes v) : SV_POSITION
            {
                float3 p=TransformObjectToWorld(v.positionOS.xyz);
                float3 n=TransformObjectToWorldNormal(v.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 l=normalize(_LightPosition-p);
                #else
                    float3 l=_LightDirection;
                #endif
                float4 q=TransformWorldToHClip(ApplyShadowBias(p,n,l));
                #if UNITY_REVERSED_Z
                    q.z=min(q.z,q.w*UNITY_NEAR_CLIP_VALUE);
                #else
                    q.z=max(q.z,q.w*UNITY_NEAR_CLIP_VALUE);
                #endif
                return q;
            }
            half4 Empty() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}

