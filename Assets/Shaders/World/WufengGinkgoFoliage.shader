Shader "RailwayRenaissance/World/Wufeng Ginkgo Fan Leaves"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Assets/Resources/Shaders/WufengLight.hlsl"
        struct Attr {float4 pos:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0; half4 paint:COLOR;};
        float3 MoveLeaves(Attr a)
        {
            float3 world=TransformObjectToWorld(a.pos.xyz);
            float f=saturate(a.uv.y)*a.paint.a;
            float seed=world.x*.79+world.z*.37+world.y*.13;
            world.x+=sin(seed+_Time.y*1.51)*.042*f;
            world.z+=cos(seed*1.07+_Time.y*1.25)*.038*f;
            world.y+=sin(seed*.93+_Time.y*1.43)*.009*f;
            return world;
        }
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags{"LightMode"="UniversalForward"}
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            float _AnimeStationDay;
            struct Vary {float4 pos:SV_POSITION;float3 world:TEXCOORD0;half3 n:TEXCOORD1;
                half3 paint:TEXCOORD2;float4 shadow:TEXCOORD3;half fog:TEXCOORD4;};
            Vary Vert(Attr a)
            {
                Vary v;v.world=MoveLeaves(a);v.pos=TransformWorldToHClip(v.world);
                v.n=TransformObjectToWorldNormal(a.n);v.paint=a.paint.rgb;
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    v.shadow=ComputeScreenPos(v.pos);
                #else
                    v.shadow=TransformWorldToShadowCoord(v.world);
                #endif
                v.fog=ComputeFogFactor(v.pos.z);return v;
            }
            half4 Frag(Vary i,FRONT_FACE_TYPE af:FRONT_FACE_SEMANTIC):SV_Target
            {
                float3 n=normalize(i.n)*IS_FRONT_VFACE(af,1.0,-1.0);
                Light sun=GetMainLight(i.shadow);
                float day=saturate(WufengDay(_AnimeStationDay));
                float shadow=sun.shadowAttenuation*WufengCloudShade(i.world);
                float facing=dot(n,sun.direction);
                half lit=WufengLit(facing,shadow)*WufengSunOn(sun.color);
                half back=saturate(-facing);
                half3 tint=i.paint*half3(1.08h,1.0h,.80h);
                float v=dot(normalize(_WorldSpaceCameraPos-i.world),n);
                float rim=pow(1.0-abs(v),2.0);
                half3 light=WufengDayLight(lit,n,sun.color);
                half3 diffuse=tint*(light+half3(.33h,.25h,.05h)*back*WufengSunOn(sun.color)*day*
                    lerp(.42h,1.0h,shadow)) + tint*rim*.16h*day;
                half3 night=tint*lerp(half3(.19h,.28h,.21h),max(SampleSH(n),.09h),.48h);
                half3 col=lerp(night,diffuse,day);
                col=WufengAir(col,distance(_WorldSpaceCameraPos,i.world),unity_FogColor.rgb,day);
                return half4(lerp(MixFog(col,i.fog),col,day*.75h),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags{"LightMode"="ShadowCaster"}
            Cull Off ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection,_LightPosition;
            float4 ShadowVertex(Attr a):SV_POSITION
            {
                float3 pos=MoveLeaves(a);
                float3 n=TransformObjectToWorldNormal(a.n);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 toward=normalize(_LightPosition-pos);
                #else
                    float3 toward=_LightDirection;
                #endif
                n*=dot(n,toward)<0.0?-1.0:1.0;
                float4 clip=TransformWorldToHClip(ApplyShadowBias(pos,n,toward));
                #if UNITY_REVERSED_Z
                    clip.z=min(clip.z,clip.w*UNITY_NEAR_CLIP_VALUE);
                #else
                    clip.z=max(clip.z,clip.w*UNITY_NEAR_CLIP_VALUE);
                #endif
                return clip;
            }
            half4 ShadowFragment():SV_Target{return 0;}
            ENDHLSL
        }
    }
    Fallback Off
}
