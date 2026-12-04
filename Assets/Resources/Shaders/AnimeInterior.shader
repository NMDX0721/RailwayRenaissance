// The painted look inside the train, after Makoto Shinkai's backgrounds. Takes the same material properties as URP Lit, so
// AnimeInterior can lay it over the interior materials at run time and take it off again: sunlight falls warm and golden, the shade
// is a clear blue-violet with colour of its own, edges catch the light of the sky, polished surfaces mirror the windows. No drawn
// lines: forms are parted by light and colour.
Shader "RailwayRenaissance/AnimeInterior"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5
        _Smoothness("Smoothness", Range(0, 1)) = 0.5
        _Metallic("Metallic", Range(0, 1)) = 0
        [Normal] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Float) = 1
        _OcclusionMap("Occlusion", 2D) = "white" {}
        _OcclusionStrength("Occlusion Strength", Range(0, 1)) = 1
        _EmissionMap("Emission Map", 2D) = "white" {}
        [HDR] _EmissionColor("Emission", Color) = (0, 0, 0, 1)
        [HideInInspector] _Cull("Cull", Float) = 2
        [HideInInspector] _AnimeSoft("Texture smoothing", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _EmissionColor;
            half _Cutoff;
            half _Smoothness;
            half _Metallic;
            half _BumpScale;
            half _OcclusionStrength;
            float _Cull;
            float _AnimeSoft;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        void Clip(float2 uv)
        {
        #ifdef _ALPHATEST_ON
            clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a * _BaseColor.a - _Cutoff);
        #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_local_fragment _ _EMISSION
            #pragma multi_compile_local _ _ALPHATEST_ON
            #pragma multi_compile_local _ _NORMALMAP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_OcclusionMap); SAMPLER(sampler_OcclusionMap);
            TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);

            // set once by AnimeInterior. Tone: x how far the tones gather into steps, y saturation, z blue held in the shade, w grain kept
            float4 _AnimeInteriorTone;
            half4 _AnimeInteriorShade;      // rgb the colour of the shade, a how far it is opened
            half4 _AnimeInteriorSun;        // rgb the colour of lit surfaces, a how much the sun is raised
            // the low sun slanting in at the side windows: car frame, where the panes are (along the car, one row a side),
            // x which side the sun is on, y sill, z head, w how far out the panes stand
            float4x4 _AnimeCar;
            float4 _AnimeBeam;
            half4 _AnimeBeamColor;
            TEXTURE2D(_AnimeWindows); SAMPLER(sampler_AnimeWindows);

            half Beam(float3 positionWS, half3 N)
            {
                float3 p = mul(_AnimeCar, float4(positionWS, 1)).xyz;
                float side = _AnimeBeam.x;
                float3 toSun = float3(side * 0.69, 0.62, 0.37);       // about forty degrees up, so it reaches the floor across the car
                float t = (_AnimeBeam.w - side * p.x) / 0.69;
                float3 hit = p + toSun * t;
                half pane = SAMPLE_TEXTURE2D_LOD(_AnimeWindows, sampler_AnimeWindows, float2(hit.z / 64.0, side > 0 ? 0.75 : 0.25), 0).r;
                pane *= smoothstep(_AnimeBeam.y - 0.03, _AnimeBeam.y + 0.05, hit.y) * (1.0 - smoothstep(_AnimeBeam.z - 0.05, _AnimeBeam.z + 0.03, hit.y));
                pane *= smoothstep(0.05, 0.30, t) * step(abs(p.x), _AnimeBeam.w + 0.05) * step(p.y, 2.5);
                float3 n = mul((float3x3)_AnimeCar, N);
                return pane * saturate(dot(n, toSun) * 1.5 + 0.08);
            }

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half3 normalWS : TEXCOORD2; half4 tangentWS : TEXCOORD3; half fog : TEXCOORD4; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings vert(Attributes i)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(i.normalOS, i.tangentOS);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.normalWS = n.normalWS;
                o.tangentWS = half4(n.tangentWS, i.tangentOS.w * GetOddNegativeScale());
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            void Gather(Light light, half3 N, half3 V, half gloss, half raise, inout half3 direct, inout half3 shine)
            {
                half reach = light.distanceAttenuation * light.shadowAttenuation * raise;
                half face = saturate(dot(N, light.direction) * 0.82h + 0.18h);       // the light wraps a little round the form
                direct += light.color * reach * face;
                half3 H = SafeNormalize(light.direction + V);
                half spot = pow(saturate(dot(N, H)), exp2(gloss * 8.0h + 2.0h));
                shine += light.color * reach * smoothstep(0.20h, 0.80h, spot) * gloss * gloss * 0.28h;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 base = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, i.uv, _AnimeSoft) * _BaseColor;      // weave and grain painted over
            #ifdef _ALPHATEST_ON
                clip(base.a - _Cutoff);
            #endif
                half3 N = i.normalWS;
            #ifdef _NORMALMAP
                half3 tn = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale * _AnimeInteriorTone.w * saturate(1.0h - _AnimeSoft));
                half3 bitangent = i.tangentWS.w * cross(i.normalWS, i.tangentWS.xyz);
                N = mul(tn, half3x3(i.tangentWS.xyz, bitangent, i.normalWS));
            #endif
                N = SafeNormalize(front ? N : -N);
                half3 V = SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
                float2 screen = GetNormalizedScreenSpaceUV(i.positionCS);
                half occ = lerp(1.0h, SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, i.uv).g, _OcclusionStrength * 0.6h);
                half aoDirect = 1.0h, aoIndirect = occ;
            #ifdef _SCREEN_SPACE_OCCLUSION
                AmbientOcclusionFactor ssao = GetScreenSpaceAmbientOcclusion(screen);
                aoDirect = lerp(1.0h, ssao.directAmbientOcclusion, 0.6h); aoIndirect *= ssao.indirectAmbientOcclusion;
            #endif
                half gloss = _Smoothness;
                half3 direct = 0, shine = 0, sun = 0;
                Gather(GetMainLight(TransformWorldToShadowCoord(i.positionWS)), N, V, gloss, _AnimeInteriorSun.a, sun, shine);
            #ifdef _ADDITIONAL_LIGHTS
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = screen;
                uint count = GetAdditionalLightsCount();
            #if USE_CLUSTER_LIGHT_LOOP
                UNITY_LOOP for (uint d = 0; d < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); d++)
                    Gather(GetAdditionalLight(d, i.positionWS, half4(1, 1, 1, 1)), N, V, gloss, 1.0h, direct, shine);
            #endif
                LIGHT_LOOP_BEGIN(count)
                    Gather(GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1)), N, V, gloss, 1.0h, direct, shine);
                LIGHT_LOOP_END
            #endif
                const half3 luma = half3(0.2126h, 0.7152h, 0.0722h);
                half3 light = sun + direct + SampleSH(N) * occ;

                // open the shade (more than the lit parts), gathering only faintly into steps: the gradients stay soft
                half lum = max(dot(light, luma), 1e-4h);
                half open = lum * _AnimeInteriorShade.a / (1.0h + lum * (_AnimeInteriorShade.a - 1.0h) * 0.9h);
                half x = log2(open) + 0.5h;
                half tone = exp2(floor(x) + smoothstep(0.25h, 0.75h, frac(x)) - 0.5h);
                half shown = lerp(open, tone, _AnimeInteriorTone.x);
                light *= shown / lum;
                // cool in the shade, warm where light falls, golden where the sun itself reaches
                half key = smoothstep(0.18h, 0.95h, shown);
                half beam = Beam(i.positionWS, N) * _AnimeBeamColor.a;
                half sunlit = max(smoothstep(0.04h, 0.45h, dot(sun, luma)), saturate(beam));
                light *= lerp(_AnimeInteriorShade.rgb, _AnimeInteriorSun.rgb, saturate(key * 0.7h + sunlit));
                light *= lerp(1.0h, aoIndirect, 0.75h) * lerp(1.0h, aoDirect, 0.5h);                // contact shade after the tones, or its noise breaks them up

                half grey = dot(base.rgb, luma);
                half3 albedo = max(lerp(grey.xxx, base.rgb, _AnimeInteriorTone.y), 0);
                half metal = _Metallic;
                half3 color = albedo * light * (1.0h - metal * 0.55h);
                // even a dark corner keeps a blue of its own, as far as there is any light about
                color += (albedo * 0.7h + 0.3h) * half3(0.004h, 0.018h, 0.075h) * _AnimeInteriorTone.z * (1.0h - key) * saturate(lum * 6.0h);
                color += shine * lerp(half3(1, 1, 1), albedo, metal);
                color += (albedo * 1.15h + 0.075h) * _AnimeBeamColor.rgb * beam;

                half facing = 1.0h - saturate(dot(N, V));
                half graze = facing * facing * facing;
                // polish: metal, smooth paint, and above all the floor, which carries the windows' light towards the eye
                half mirror = metal * lerp(0.35h, 0.8h, gloss) + graze * (gloss * gloss * 0.45h + saturate(N.y) * 0.22h);
                if (mirror > 0.01h)
                {
                    half3 around = GlossyEnvironmentReflection(reflect(-V, N), i.positionWS, 1.0h - gloss * 0.85h, aoIndirect, screen);
                    color += around * mirror * lerp(half3(1, 1, 1), albedo, metal);
                }
                // an edge of sky light round every form, gold where the sun is on it
                half3 edge = lerp(half3(0.35h, 0.62h, 1.0h), half3(1.0h, 0.78h, 0.50h), sunlit);
                color += edge * graze * graze * saturate(shown * 1.6h) * aoIndirect * 0.22h;
            #ifdef _EMISSION
                color += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).rgb * _EmissionColor.rgb;
            #endif
                color = MixFog(color, i.fog);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ _ALPHATEST_ON
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float3 _LightDirection, _LightPosition;
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i);
                float3 p = TransformObjectToWorld(i.positionOS.xyz), n = TransformObjectToWorldNormal(i.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 dir = normalize(_LightPosition - p);
            #else
                float3 dir = _LightDirection;
            #endif
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, n, dir)));
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                return o;
            }
            half4 frag(V i) : SV_Target { Clip(i.uv); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ _ALPHATEST_ON
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); return o; }
            half frag(V i) : SV_Target { Clip(i.uv); return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ _ALPHATEST_ON
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; };
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.normalWS = TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target { Clip(i.uv); return half4(normalize(front ? i.normalWS : -i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
