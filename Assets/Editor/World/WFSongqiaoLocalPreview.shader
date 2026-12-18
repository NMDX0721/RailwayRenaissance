
Shader "Railway/Wufeng/SongqiaoLocalPreview"
{
    Properties
    {
        _BaseMap("Surface", 2D) = "white" {}
        _OtherMap("Rock contact", 2D) = "white" {}
        _BaseColor("Albedo", Color) = (1,1,1,1)
        _OtherColor("Rock tint", Color) = (1,1,1,1)
        _Smoothness("Smoothness", Range(0,1)) = .15
        _Cutoff("Unused opaque threshold", Float) = .5
    }

    SubShader
    {
        Tags { "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "TieInPreviewForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_OtherMap); SAMPLER(sampler_OtherMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _OtherMap_ST;
                half4 _BaseColor;
                half4 _OtherColor;
                half _Smoothness;
                half _Cutoff;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 paint : TEXCOORD3;
                half4 fogAndVertex : TEXCOORD4;
            };

            Varyings Vert(Attributes a)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(a.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(a.normalOS);
                o.uv = a.uv;
                o.paint = a.color;
                o.fogAndVertex = half4(ComputeFogFactor(p.positionCS.z), VertexLighting(p.positionWS, o.normalWS));
                return o;
            }

            float PatchHash(float2 p)
            {
                return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);
            }

            float PatchNoise(float2 p)
            {
                float2 a=floor(p),f=frac(p); f=f*f*(3.0-2.0*f);
                return lerp(lerp(PatchHash(a),PatchHash(a+float2(1,0)),f.x),
                    lerp(PatchHash(a+float2(0,1)),PatchHash(a+float2(1,1)),f.x),f.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 g = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(i.uv,_BaseMap)).rgb * _BaseColor.rgb;
                half3 r = SAMPLE_TEXTURE2D(_OtherMap, sampler_OtherMap, TRANSFORM_TEX(i.uv,_OtherMap)).rgb * _OtherColor.rgb;
                // R is the contact-rock weight; G is the amortised daylight factor down the lining.
                // Feather patch boundaries via a local two-scale breakup. It cannot darken the whole world.
                float2 stable = i.positionWS.xz;
                half fleck = (PatchNoise(stable * 2.1) - .5) * .52 + (PatchNoise(stable * 7.7) - .5) * .22;
                half contact = smoothstep(.13,.87,saturate(i.paint.r + fleck * i.paint.r * (1.0-i.paint.r) * 3.0));
                half day = i.paint.g;

                InputData d = (InputData)0;
                d.positionWS = i.positionWS;
                d.positionCS = i.positionCS;
                d.normalWS = normalize(i.normalWS);
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
            #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                d.shadowCoord = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
            #else
                d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
            #endif
                d.fogCoord = i.fogAndVertex.x;
                d.vertexLighting = i.fogAndVertex.yzw;
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.bakedGI = SampleSH(d.normalWS) * lerp(.39,1,day);
                d.shadowMask = half4(1,1,1,1);

                SurfaceData s = (SurfaceData)0;
                s.albedo = lerp(g,r,contact) * lerp(.40,1,day);
                s.specular = half3(.025,.025,.025) * day;
                s.smoothness = _Smoothness;
                s.normalTS = half3(0,0,1);
                s.occlusion = 1;
                s.alpha = 1;
                half4 c = UniversalFragmentPBR(d,s);
                // Hold back direct spill when the main light's distance-limited shadows stop.
                // Near the mouth, the original scene's sunlight and blue local spill are kept.
                half veil = (1.0 - smoothstep(.25,.70,day)) * .90;
                half3 dimFill = s.albedo * lerp(.15,.24,day);
                c.rgb = lerp(c.rgb, dimFill, veil);
                // The static lamp-bounce mask affects only the column within each local pool.
                half textureResponse = .48 + .52 * saturate(dot(s.albedo, half3(.78,.76,.71)));
                c.rgb += i.paint.b * textureResponse * half3(.26,.112,.044);
                c.rgb += i.paint.a * s.albedo * half3(.214,.251,.304);
                c.rgb = MixFog(c.rgb,d.fogCoord);
                return c;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
    Fallback Off
}
