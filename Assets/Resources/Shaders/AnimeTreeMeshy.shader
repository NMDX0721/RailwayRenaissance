// Meshy 阔叶的独立材质副本（R3）：原模型、原贴图、原 URP/Lit 材质不动；游戏里运行时把原材质换成 AnimeStation 副本（_AnimeSoft 1.6、_WorldTone 1、风 0.17），这里与那一版同一套光照路径，
// 只做四件事：压低荧光黄绿的饱和度、压住过亮的顶冠、让冠外受光处偏暖/冠内偏冷偏暗（自然冷暖变化）、把真逆光和叶背透光做得柔和有下限。贴图细节（叶脉、树皮纹理）原样保留。
// 不动阴影：没有向 1 混合 shadowAttenuation；叶面明暗交界只软化 N·L。
Shader "RailwayRenaissance/AnimeTreeMeshy"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5
        _Smoothness("Smoothness", Range(0, 1)) = 0.14
        _Metallic("Metallic", Range(0, 1)) = 0
        [Normal] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Float) = 0.65
        _OcclusionMap("Occlusion", 2D) = "white" {}
        _OcclusionStrength("Occlusion Strength", Range(0, 1)) = 1
        _EmissionMap("Emission Map", 2D) = "white" {}
        [HDR] _EmissionColor("Emission", Color) = (0, 0, 0, 1)
        [HideInInspector] _Cull("Cull", Float) = 2
        [HideInInspector] _AnimeSoft("Texture smoothing", Float) = 1.6
        [HideInInspector] _AnimeGlass("Window glass", Float) = 0
        [HideInInspector] _WorldTone("Shared outdoor light", Float) = 1
        [HideInInspector] _WindSway("Sway in the wind (m)", Float) = 0.17
        [HideInInspector] _WindFrom("Sway starts above the root (m)", Float) = 1
        [HideInInspector] _WindOver("Sway full after (m)", Float) = 5
        [HideInInspector] _Moss("Moss", Float) = 0
        _Sat("Saturation (1 = texture as is)", Range(0.3, 1.2)) = 0.78
        _Tame("Highlight compression", Range(0, 0.8)) = 0.30
        _WarmSun("Warm tint on sunlit outer crown", Color) = (1.04, 1.00, 0.86, 1)
        _CoolIn("Cool tint inside the crown", Color) = (0.80, 0.93, 1.00, 1)
        _CrownCenter("Crown centre above the root (m)", Float) = 5.0
        _CrownRadius("Crown radius (m)", Float) = 5.5
        _Trans("Backlight transmission", Range(0, 1)) = 0.34
        _Gain("Albedo gain (R4)", Range(0.6, 1.6)) = 1.0
        _InnerFloor("Inner-crown occlusion floor (R4)", Range(0.4, 1)) = 0.72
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
            float _AnimeGlass;
            float _WindSway;
            float _WindFrom;
            float _WindOver;
            float _Moss;
            float _WorldTone;
            float _Sat, _Tame, _CrownCenter, _CrownRadius, _Trans, _Gain, _InnerFloor;
            half4 _WarmSun, _CoolIn;
        CBUFFER_END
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_local_fragment _ _NORMALMAP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "WufengWind.hlsl"
            #include "WufengLight.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            float _AnimeStationDay;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half3 normalWS : TEXCOORD2; half4 tangentWS : TEXCOORD3; half fog : TEXCOORD4; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings vert(Attributes i)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(i.normalOS, i.tangentOS);
                if (_WindSway > 0.0)
                {
                    float3 at = p.positionWS;
                    float rise = saturate((at.y - UNITY_MATRIX_M._m13 - _WindFrom) / max(_WindOver, 0.01));
                    if (rise > 0.0)
                    {
                        float2 rootXZ = float2(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m23);
                        float gust = WufengGust(rootXZ + at.xz * 0.25);
                        float t = WufengWindTime();
                        float swing = (0.35 + gust) * rise * rise + sin(t * 1.4 + WufengWindHash(rootXZ) * 6.28 + at.y * 0.35) * 0.35 * rise * rise;
                        float tremble = sin(t * 6.0 + at.x * 3.1 + at.y * 4.3 + at.z * 2.7) * (0.10 + 0.16 * gust) * rise;
                        at.xz += WufengWindDir * (swing + tremble * 0.5) * _WindSway;
                        at.y += tremble * 0.35 * _WindSway;
                        p.positionWS = at;
                        p.positionCS = TransformWorldToHClip(at);
                    }
                }
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.normalWS = n.normalWS;
                o.tangentWS = half4(n.tangentWS, i.tangentOS.w * GetOddNegativeScale());
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float Hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float Noise(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i),                 Hash(i + float3(1,0,0)), f.x), lerp(Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), f.x), lerp(Hash(i + float3(0,1,1)), Hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 base = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, i.uv, _AnimeSoft) * _BaseColor;
                half3 N = i.normalWS;
            #ifdef _NORMALMAP
                half3 tn = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale * 0.6h);
                half3 bitangent = i.tangentWS.w * cross(i.normalWS, i.tangentWS.xyz);
                N = mul(tn, half3x3(i.tangentWS.xyz, bitangent, i.normalWS));
            #endif
                N = SafeNormalize(front ? N : -N);
                half3 V = SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
                const half3 luma = half3(0.2126h, 0.7152h, 0.0722h);
                half day = saturate(WufengDay(_AnimeStationDay));

                // —— 冠体：由根部位置和树冠中心/半径估出“冠内 / 冠外”（模型没有深度顶点），用于冷暖与暗部
                float3 root = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
                float3 cc = root + float3(0, _CrownCenter, 0);
                float3 rel = i.positionWS - cc;
                half rN = saturate(length(rel) / max(0.5, _CrownRadius));
                half outward = saturate(dot(N, SafeNormalize(rel)) * 0.5h + 0.5h);
                half exposed = smoothstep(0.35h, 0.95h, rN) * outward;
                half inner = 1.0h - smoothstep(0.15h, 0.75h, rN);
                half occ = lerp(1.0h, _InnerFloor, inner * 0.8h);

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half facing = dot(N, sun.direction);
                half facingL = lerp(facing, 0.50h, 0.30h);
                half lit = WufengLit(facingL, sun.shadowAttenuation * WufengCloudShade(i.positionWS)) * WufengSunOn(sun.color);
                half3 sunColor = sun.color * sun.distanceAttenuation * half3(1.12h, 0.98h, 0.80h) * 1.12h;
                half3 night = SampleSH(N);
                half3 light = lerp(night * occ, WufengDayLight(lit, N, sun.color) * occ, day) + sunColor * lit * (1.0h - day);

                // —— 色：降饱和 + 压亮部 + 外层偏暖、内层偏冷；叶脉/树皮细节保留（只在原贴图上做乘法和去饱和）
                half grey = dot(base.rgb, luma);
                half3 albedo = max(lerp(grey.xxx, base.rgb, _Sat), 0);
                albedo *= 1.0h - _Tame * smoothstep(0.30h, 0.75h, grey);
                albedo *= _Gain;
                albedo *= lerp(half3(1, 1, 1), _WarmSun.rgb, exposed);
                albedo *= lerp(half3(1, 1, 1), _CoolIn.rgb, inner * 0.7h);
                float broad = Noise(i.positionWS * 0.9) * 0.65 + Noise(i.positionWS * 3.1) * 0.35 - 0.5;
                albedo *= 1.0h + broad * half3(0.30h, 0.22h, 0.10h);

                half surfWet = 0.0h, surfSnow = 0.0h;
                WufengApplyWeatherSurface(albedo, i.positionWS, N, 0.95h, surfWet, surfSnow);
                half3 color = albedo * light * (1.0h - _Metallic * 0.45h);
                half3 H = SafeNormalize(sun.direction + V);
                half spot = pow(saturate(dot(N, H)), exp2(_Smoothness * 8.0h + 2.0h));
                color += sunColor * lit * smoothstep(0.2h, 0.8h, spot) * _Smoothness * _Smoothness * 0.3h;
                color += WufengWeatherSpecular(N, V, sun.direction, sun.color * lit, surfWet, surfSnow);

                // —— 叶的透光：真逆光时暖黄绿且有下限（被别的叶挡住一部分仍漏光）；叶背受阳光时给仰视的暖柔光
                half reach = lerp(0.50h, 1.0h, smoothstep(0.15h, 0.85h, sun.shadowAttenuation)) * WufengSunOn(sun.color);
                half through = pow(saturate(dot(V, -sun.direction) * 0.9h + 0.1h), 2.8h);
                half leafy = saturate(base.g * 2.0h - base.r - 0.1h) * 3.0h;             // 绿色（叶）处透光，树皮不透
                half3 tcol = half3(0.90h, 0.86h, 0.36h);
                color += albedo * sunColor * tcol * through * reach * (1.0h - inner * 0.5h) * saturate(leafy) * _Trans * 1.4h;
                half backGlow = saturate(-dot(N, sun.direction) * 0.8h + 0.1h);
                color += albedo * sunColor * half3(0.80h, 0.92h, 0.40h) * backGlow * reach * (1.0h - inner * 0.6h) * saturate(leafy) * _Trans * 0.75h * day;

                color = WufengAir(color, distance(_WorldSpaceCameraPos, i.positionWS), unity_FogColor.rgb, day);
                color = MixFog(color, i.fog);
                return half4(color, 1);
            }
            ENDHLSL
        }

        UsePass "RailwayRenaissance/AnimeInterior/SHADOWCASTER"
        UsePass "RailwayRenaissance/AnimeInterior/DEPTHONLY"
        UsePass "RailwayRenaissance/AnimeInterior/DEPTHNORMALS"
    }
    FallBack "Universal Render Pipeline/Lit"
}
