Shader "RailwayRenaissance/AnimeTeethGum"
{
    // Dedicated teeth / gum shader (R8-T2.1). Same cel-shaded light model as RailwayRenaissance/AnimeToon but with NONE of the hair / face / skin / scalp / iris logic and
    // NO dependence on the vertex colour (the old (0,1,0,1) teeth vertex colour made RRAnimeToon switch on hair specular, the hair angel-ring term, the hair shadow tint and a 0.14 hair ambient floor).
    // Enamel highlight = one soft Blinn lobe + a very wide faint lobe; gum = diffuse with a tiny wet highlight. _DebugMode isolates every term for review.
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _BumpMap("Normal Map", 2D) = "bump" {}
        _NormalScale("Normal Strength", Range(0, 1.5)) = 0.3
        _ShadowColor("Shadow Tint", Color) = (0.84, 0.79, 0.80, 1)
        _ShadowThreshold("Shadow Threshold", Range(-0.5, 0.9)) = 0.36
        _ShadowSmooth("Shadow Smoothness", Range(0.005, 0.5)) = 0.22
        _AmbientFloor("Ambient Floor", Range(0, 0.6)) = 0.28
        _SpecColor("Specular Color", Color) = (1, 0.97, 0.93, 1)
        _SpecTight("Enamel Lobe Tightness", Range(4, 200)) = 36
        _SpecIntensity("Enamel Lobe Intensity", Range(0, 1)) = 0.10
        _SpecWide("Wide Sheen Intensity", Range(0, 0.3)) = 0.025
        _RimColor("Rim Colour", Color) = (1, 0.95, 0.92, 1)
        _RimPower("Rim Power", Range(1, 10)) = 4.5
        _RimIntensity("Rim Intensity", Range(0, 0.3)) = 0.0
        [KeywordEnum(Final, AlbedoOnly, GeoNormal, NormalMap, BlinnOnly, WideOnly)] _DebugMode("Debug Mode", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma shader_feature_local_fragment _DEBUGMODE_FINAL _DEBUGMODE_ALBEDOONLY _DEBUGMODE_GEONORMAL _DEBUGMODE_NORMALMAP _DEBUGMODE_BLINNONLY _DEBUGMODE_WIDEONLY

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _NormalScale;
                half4 _ShadowColor;
                half _ShadowThreshold;
                half _ShadowSmooth;
                half _AmbientFloor;
                half4 _SpecColor;
                half _SpecTight;
                half _SpecIntensity;
                half _SpecWide;
                half4 _RimColor;
                half _RimPower;
                half _RimIntensity;
            CBUFFER_END

            TEXTURE2D(_BaseMap);  SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);  SAMPLER(sampler_BumpMap);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2; half4 tangentWS : TEXCOORD3; float fogCoord : TEXCOORD4;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs p = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS = p.positionCS; OUT.positionWS = p.positionWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.normalWS = NormalizeNormalPerVertex(n.normalWS);
                OUT.tangentWS = half4(n.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
                OUT.fogCoord = ComputeFogFactor(p.positionCS.z);
                return OUT;
            }

            void EvalLight(Light light, half3 N, half3 V, out half3 irr, out half3 blinn, out half3 wide)
            {
                half NdotL = dot(N, light.direction);
                half celTerm = (NdotL * 0.5h + 0.5h) * light.shadowAttenuation * light.distanceAttenuation;
                half aa = max(_ShadowSmooth, fwidth(celTerm) * 1.5h);
                half cel = smoothstep(_ShadowThreshold - aa, _ShadowThreshold + aa, celTerm);
                irr = lerp(_ShadowColor.rgb, half3(1.0h, 1.0h, 1.0h), cel) * light.color;
                half3 H = SafeNormalize(light.direction + V);
                half NdotH = saturate(dot(N, H));
                // softened (not hard-cel) lobes: they fade with the cel term so highlights never appear inside shadow
                half lit = smoothstep(0.0h, 0.5h, cel);
                blinn = _SpecColor.rgb * light.color * pow(NdotH, _SpecTight) * _SpecIntensity * lit;
                wide  = _SpecColor.rgb * light.color * pow(NdotH, 6.0h) * _SpecWide * lit;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb * _BaseColor.rgb;
            #if defined(_DEBUGMODE_ALBEDOONLY)
                return half4(albedo, 1.0h);
            #endif
                half3 bitangentWS = SafeNormalize(IN.tangentWS.w * cross(IN.normalWS, IN.tangentWS.xyz));
                half3x3 TBN = half3x3(IN.tangentWS.xyz, bitangentWS, IN.normalWS);
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _NormalScale);
            #if defined(_DEBUGMODE_GEONORMAL)
                half3 N = SafeNormalize(IN.normalWS);
            #else
                half3 N = SafeNormalize(mul(normalTS, TBN));
            #endif
                half3 V = SafeNormalize(GetWorldSpaceViewDir(IN.positionWS));
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half3 irr, blinn, wide; EvalLight(mainLight, N, V, irr, blinn, wide);
                half3 totalIrr = irr * 0.85h; half3 totalBlinn = blinn * 0.85h; half3 totalWide = wide * 0.85h;
                half3 sh = max(SampleSH(N), _AmbientFloor.xxx);
                totalIrr += sh * 0.22h;
                #ifdef _ADDITIONAL_LIGHTS
                uint lightCount = GetAdditionalLightsCount();
                for (uint i = 0u; i < lightCount; ++i)
                {
                    Light l = GetAdditionalLight(i, IN.positionWS);
                    half3 a, b, c; EvalLight(l, N, V, a, b, c);
                    totalIrr += a * 0.35h; totalBlinn += b * 0.35h; totalWide += c * 0.35h;
                }
                #endif
                half lum = dot(totalIrr, half3(0.2126h, 0.7152h, 0.0722h));
                half lumComp = lum / (1.0h + max(lum - 0.85h, 0.0h) * 0.85h);
                totalIrr *= (lumComp / max(lum, 1e-4h));
                half fresnel = pow(1.0h - saturate(dot(N, V)), _RimPower);
                half3 rim = _RimColor.rgb * mainLight.color * fresnel * saturate(dot(N, mainLight.direction) * 0.5h + 0.5h) * _RimIntensity;
            #if defined(_DEBUGMODE_BLINNONLY)
                return half4(totalBlinn, 1.0h);
            #elif defined(_DEBUGMODE_WIDEONLY)
                return half4(totalWide, 1.0h);
            #endif
                half3 color = albedo * totalIrr + totalBlinn + totalWide + rim;
                color = MixFog(color, IN.fogCoord);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
