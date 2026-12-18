// Transparent dressing used only on the temporary Zhang workshop approach.
Shader "Hidden/RailwayRenaissance/Wufeng Zhang Yard Blend"
{
    Properties { _Tint("Natural worn soil", Color) = (0.46,0.37,0.29,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-60" "RenderType"="Transparent" }
        Pass
        {
            Name "LocalSoilOverlap"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Resources/Shaders/WufengSoil.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
            CBUFFER_END
            struct VertInput { float4 pos : POSITION; float3 n : NORMAL; half4 cover : COLOR; };
            struct MeshOut {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 cover : TEXCOORD2;
                half fog : TEXCOORD3;
                float4 shadow : TEXCOORD4;
            };
            MeshOut Vert(VertInput i)
            {
                MeshOut o;
                VertexPositionInputs v=GetVertexPositionInputs(i.pos.xyz);
                o.clip=v.positionCS;o.world=v.positionWS;
                o.normal=TransformObjectToWorldNormal(i.n);
                o.cover=i.cover;
                o.fog=ComputeFogFactor(v.positionCS.z);
                o.shadow=GetShadowCoord(v);
                return o;
            }
            half4 Frag(MeshOut o) : SV_Target
            {
                float2 p=o.world.xz;
                half quiet=WufengWindNoise(p*1.71+float2(20.2,32.9));
                half breakup=WufengWindNoise(p*6.93+float2(11.0,8.7));
                half grains=WufengWindNoise(p*28.5+float2(1.5,7.2));
                half speckFade=saturate(1.25h-52.0h*max(length(ddx(p)),length(ddy(p))));
                half pebble=smoothstep(.64h,.82h,grains)*speckFade;
                half dry=smoothstep(.27h,.73h,breakup);
                half feather=saturate(o.cover.a*(.35h+1.01h*quiet+.34h*breakup));
                half3 base=lerp(_Tint.rgb*.67h,_Tint.rgb*1.20h,quiet*.68h+dry*.32h);
                base=lerp(base,base*half3(1.04h,1.09h,1.12h)*1.27h,pebble*.65h);
                base*=lerp(.74h,1.00h,o.cover.g);
                Light sun=GetMainLight(o.shadow);
                half3 n=normalize(o.normal);
                half3 shaded=base*(max(SampleSH(n),half3(.13h,.135h,.15h))+
                    saturate(dot(n,sun.direction))*(.37h+.63h*sun.shadowAttenuation)*sun.color*.70h);
                return half4(MixFog(shaded,o.fog),feather);
            }
            ENDHLSL
        }
    }
}

