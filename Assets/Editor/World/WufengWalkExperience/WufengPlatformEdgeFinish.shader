// The painted look for the station out of doors, after Makoto Shinkai's backgrounds. The outdoor sister of AnimeInterior: takes the
// same material properties as URP Lit, so WufengAnimeInterior can lay it over the station materials at run time and take it off
// again. A low golden sun with a soft painted terminator, shade filled with the blue of the open sky, warm light thrown back up from
// the paving, broad uneven brushwork, and an edge of sky light. No drawn lines.
Shader "RailwayRenaissance/Editor/Wufeng East Coping Finish"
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
        [HideInInspector] _AnimeGlass("Window glass", Float) = 0
        [HideInInspector] _WorldTone("Shared outdoor light", Float) = 0
        [HideInInspector] _WindSway("Sway in the wind (m)", Float) = 0
        [HideInInspector] _WindFrom("Sway starts above the root (m)", Float) = 1
        [HideInInspector] _WindOver("Sway full after (m)", Float) = 5
        [HideInInspector] _CopingWorldFrame("Chainage origin, right", Vector) = (0,0,1,0)
        [HideInInspector] _CopingChain("Chainage direction", Vector) = (0,-1,0,0)
        [HideInInspector] _CopingDatum("Native rail height and face type", Vector) = (0,0,0,0)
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
            float _WorldTone;       // 1 on the scenery: the same sun and shade as the ground and plants; the train keeps its own
            float4 _CopingWorldFrame, _CopingChain, _CopingDatum;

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
            #pragma multi_compile_local_fragment _ _EMISSION
            #pragma multi_compile_local _ _ALPHATEST_ON
            #pragma multi_compile_local _ _NORMALMAP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Resources/Shaders/WufengWind.hlsl"
            #include "Assets/Resources/Shaders/WufengLight.hlsl"

            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_OcclusionMap); SAMPLER(sampler_OcclusionMap);
            TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
            TEXTURE2D(_WufengWaterSimMap);
            float4 _WufengWaterSimRect;
            float _WufengWaterSimOn;
            TEXTURE2D(_WufengSnowTrailMap);
            float4 _WufengSnowTrailRect;
            float _WufengSnowTrailOn;
            TEXTURE2D(_WufengPlanarReflTex);
            float _WufengPlanarReflOn;

            float _AnimeStationDay;     // 1 in full daylight, 0 at night; set by WufengAnimeInterior

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half3 normalWS : TEXCOORD2; half4 tangentWS : TEXCOORD3; half fog : TEXCOORD4; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings vert(Attributes i)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(i.normalOS, i.tangentOS);
                // plants only: trunks stand, crowns swing slowly with the gusts and the leaves tremble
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
            #ifdef _ALPHATEST_ON
                clip(base.a - _Cutoff);
            #endif
                half3 N = i.normalWS;
            #ifdef _NORMALMAP
                half3 tn = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale * 0.6h);
                half3 bitangent = i.tangentWS.w * cross(i.normalWS, i.tangentWS.xyz);
                N = mul(tn, half3x3(i.tangentWS.xyz, bitangent, i.normalWS));
            #endif
                N = SafeNormalize(front ? N : -N);
                half3 V = SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
                float2 screen = GetNormalizedScreenSpaceUV(i.positionCS);
                half occ = lerp(1.0h, SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, i.uv).g, _OcclusionStrength * 0.6h);
            #ifdef _SCREEN_SPACE_OCCLUSION
                AmbientOcclusionFactor ssao = GetScreenSpaceAmbientOcclusion(screen);
                occ *= lerp(1.0h, ssao.indirectAmbientOcclusion, 0.8h);
            #endif
                const half3 luma = half3(0.2126h, 0.7152h, 0.0722h);
                half day = saturate(_WorldTone > 0.5 ? WufengDay(_AnimeStationDay) : _AnimeStationDay);

                // the sun: one broad painted step from shade into light, golden
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half facing = dot(N, sun.direction);
                half lit = smoothstep(-0.02h, 0.22h, facing) * smoothstep(0.15h, 0.85h, sun.shadowAttenuation);
                lit *= lerp(0.82h, 1.0h, saturate(facing));
                half3 sunColor = sun.color * sun.distanceAttenuation * half3(1.12h, 0.98h, 0.80h) * 1.12h;

                // the shade: filled by the open sky from above and by warm paving from below, never grey
                half up = N.y * 0.5h + 0.5h;
                half3 sky = lerp(half3(0.54h, 0.72h, 0.98h), half3(0.52h, 0.76h, 1.16h), up);
                half3 bounce = half3(0.52h, 0.44h, 0.30h) * saturate(0.65h - N.y);
                half3 daylight = sky * 0.94h + bounce * 0.36h;
                half3 night = SampleSH(N);
                half3 fill = lerp(night, daylight + SampleSH(N) * 0.12h, day) * occ;

                half3 light = fill * (1.0h - 0.45h * lit) + sunColor * lit;
                half world = step(0.5, _WorldTone);
                if (world > 0.5h)
                {
                    lit = WufengLit(facing, sun.shadowAttenuation * WufengCloudShade(i.positionWS)) * WufengSunOn(sun.color);
                    light = lerp(night * occ, WufengDayLight(lit, N, sun.color) * occ, day) + sunColor * lit * (1.0h - day);
                }

            #ifdef _ADDITIONAL_LIGHTS
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = screen;
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                    light += l.color * l.distanceAttenuation * l.shadowAttenuation * saturate(dot(N, l.direction) * 0.82h + 0.18h);
                LIGHT_LOOP_END
            #endif

                half grey = dot(base.rgb, luma);
                half3 albedo = max(lerp(grey.xxx, base.rgb, 1.10h), 0);
                // brushwork: broad patches a little lighter and warmer, or darker and cooler, plus a gentle fade down tall walls
                float broad = Noise(i.positionWS * 0.9) * 0.65 + Noise(i.positionWS * 3.1) * 0.35 - 0.5;
                albedo *= 1.0h + broad * half3(0.26h, 0.20h, 0.12h);
                // old masonry: moss on the ledges and in tongues running down the face (set at run time on the line's walls)
                if (_Moss > 0.0)
                {
                    float3 at = i.positionWS;
                    float tuft = Noise(at * 0.85) * 0.55 + Noise(at * 3.7) * 0.30 + Noise(at * 11.0) * 0.15;
                    float drip = Noise(float3(at.x * 2.4, at.y * 0.32, at.z * 2.4));
                    half moss = smoothstep(0.56h, 0.63h, tuft + max(0.0h, N.y) * 0.16h + (drip - 0.5) * 0.42h) * _Moss;
                    albedo = lerp(albedo, albedo * half3(0.62h, 1.15h, 0.34h) * (0.80h + 0.5h * Noise(at * 17.0)), moss);
                }

                // A hand-finished part of the EAST platform made of the existing stones.
                // These are surface signals; joints come exclusively from the source mesh.
                // At both ends the formula is exactly native with no ruler-straight seam.
                float2 measured = i.positionWS.xz - _CopingWorldFrame.xy;
                float ch=dot(measured,_CopingChain.xy);
                float lat=dot(measured,_CopingWorldFrame.zw);
                float zh=i.positionWS.y-_CopingDatum.x;
                half patch=smoothstep(25.65f,28.4f,ch)*(1.0h-smoothstep(39.4f,43.2f,ch));
                half cap=_CopingDatum.y; // 1 for coping; 0 for facing masonry underneath
                half ablation=0, run=0;
                if(patch>.001h)
                {
                    float pixels=max(max(fwidth(ch),fwidth(lat)),max(fwidth(zh),.001));
                    half detail=1.0h-smoothstep(.012,.064,pixels);
                    float wob=Noise(float3(ch*.41,lat*.47,12.84));
                    half rainHold=saturate(_WufengWetness*1.44h);
                    if(cap>.5h)
                    {
                        // Ranges come from the stock mesh, not a foreign platform image.
                        // Outer rounding is where luggage and day-to-day cleaning lighten
                        // the existing edge, then it fades toward the untouched yellow strip.
                        half top=smoothstep(.58h,.96h,N.y);
                        half lead=(1.0h-smoothstep(2.188f,2.350f,lat))*smoothstep(.463f,.555f,zh);
                        half gneissMask=Noise(float3(ch*7.8,lat*9.9,zh*6.28+3.25));
                        half chips=(Noise(float3(ch*38.4,lat*58.3,zh*55.72))-.5h)*detail;
                        half3 mineral=albedo*half3(.82h,.90h,.96h);
                        mineral*=.877h+.173h*gneissMask+.074h*wob+chips*.105h;
                        mineral+=half3(.036h,.035h,.032h)*lead*(.4h+.6h*wob);
                        // Stick to visibly wet parts of the actual stone nose, not the warning band.
                        run=rainHold*lead*(.27h+.53h*gneissMask)*top;
                        albedo=lerp(albedo,mineral*(1.0h-run*.13h),patch);
                        ablation=lead*(.48h+.31h*gneissMask)*(.34h+.66h*top)*patch;
                    }
                    else
                    {
                        half face=1.0h-smoothstep(.18h,.67h,N.y);
                        half nearCoping=smoothstep(-.02f,.265f,zh);
                        // Directional mineral traces point down from the real upper lip;
                        // it never draws a horizontal/vertical joint or lifts vertices.
                        float verticalSeed=Noise(float3(ch*2.30+28.1,zh*.73+.16,lat*1.34));
                        float speck=Noise(float3(ch*21.3,lat*11.1,zh*16.4));
                        half tracks=smoothstep(.43h,.69h,verticalSeed)*nearCoping*face*
                            smoothstep(.16h,.75h,wob);
                        half capShadow=smoothstep(.35f,.414f,zh)*(1.0h-smoothstep(.438f,.476f,zh))*face;
                        run=rainHold*tracks;
                        half3 stone=albedo*half3(.906h,.938h,.957h);
                        stone*=1.0h-(.138h+run*.11h)*capShadow-tracks*.066h+(.047h*detail)*(speck-.49h);
                        albedo=lerp(albedo,stone,patch);
                    }
                }

                half surfWet = 0.0h, surfSnow = 0.0h;
                half waterPuddle = 0.0h;
                if (world > 0.5h || _AnimeGlass < 0.1)
                {
                    WufengApplyWeatherSurface(albedo, i.positionWS, N, 1.0h, surfWet, surfSnow);
                    if (_WufengWaterSimOn > 0.5 && N.y > 0.72h)
                    {
                        float2 wuv = (i.positionWS.xz - _WufengWaterSimRect.xy) * _WufengWaterSimRect.zw;
                        if (wuv.x >= 0.0 && wuv.x <= 1.0 && wuv.y >= 0.0 && wuv.y <= 1.0)
                        {
                            float4 ws = SAMPLE_TEXTURE2D(_WufengWaterSimMap, sampler_BaseMap, wuv);
                            float micro = Noise(i.positionWS * 1.8) * 0.005;
                            float poolD = max(0.0, ws.r - micro);
                            waterPuddle = smoothstep(0.0005, 0.0045, poolD);
                            surfWet = max(surfWet, (half)ws.a * 0.85h);
                            albedo *= lerp(half3(1, 1, 1), half3(0.56h, 0.58h, 0.64h), surfWet * 0.65h);
                        }
                    }
                    if (_WufengSnowTrailOn > 0.5 && N.y > 0.72h)
                    {
                        float2 suv = (i.positionWS.xz - _WufengSnowTrailRect.xy) * _WufengSnowTrailRect.zw;
                        if (suv.x >= 0.0 && suv.x <= 1.0 && suv.y >= 0.0 && suv.y <= 1.0)
                        {
                            half4 tr = SAMPLE_TEXTURE2D(_WufengSnowTrailMap, sampler_BaseMap, suv);
                            albedo = lerp(albedo, half3(0.50h, 0.61h, 0.84h), tr.r * surfSnow * 0.88h);
                            albedo *= 1.0h + tr.g * surfSnow * 0.14h;
                            albedo *= 1.0h - tr.b * 0.38h * (1.0h - surfSnow);
                        }
                    }
                }

                half3 color = albedo * light * (1.0h - _Metallic * 0.45h);

                half3 H = SafeNormalize(sun.direction + V);
                half smoothCoping=clamp(_Smoothness + ablation*.055h + run*patch*.013h,0.0h,1.0h);
                half spot = pow(saturate(dot(N, H)), exp2(smoothCoping * 8.0h + 2.0h));
                color += sunColor * lit * smoothstep(0.2h, 0.8h, spot) * smoothCoping * smoothCoping * 0.3h;
                color += WufengWeatherSpecular(N, V, sun.direction, sun.color * lit, surfWet, surfSnow);
                if (waterPuddle > 0.01h)
                {
                    float ndotv = saturate(dot(half3(0, 1, 0), V));
                    float fresnel = 0.06 + 0.94 * pow(1.0 - ndotv, 3.6);
                    half3 R = reflect(-V, half3(0, 1, 0));
                    half3 skyRefl = lerp(_WufengAirColor.rgb * 1.15h, half3(0.56h, 0.74h, 0.94h), saturate(R.y * 1.4h)) * lerp(0.28h, 0.96h, day);
                    if (_WufengPlanarReflOn > 0.5)
                    {
                        half3 planarCol = SAMPLE_TEXTURE2D(_WufengPlanarReflTex, sampler_BaseMap, screen).rgb;
                        skyRefl = lerp(skyRefl, planarCol, 0.90h);
                    }
                    color = lerp(color, skyRefl, waterPuddle * (half)saturate(fresnel * 0.82 + 0.12));
                }

                half graze = 1.0h - saturate(dot(N, V));
                graze = graze * graze * graze;
                half3 edge = lerp(half3(0.35h, 0.62h, 1.0h), half3(1.0h, 0.80h, 0.52h), lit);
                color += edge * graze * graze * day * occ * 0.30h;
                // window panes: by day they hold the sky, with a soft slant of light across them; after dark the lamp inside takes over
                half pane = saturate(_AnimeGlass) * day;
                if (pane > 0.0h)
                {
                    half3 R = reflect(-V, N);
                    half3 mirrored = lerp(half3(0.30h, 0.54h, 0.86h), half3(0.06h, 0.19h, 0.56h), saturate(R.y * 1.6h + (frac(i.positionWS.y * 0.55) - 0.4h)));
                    float slant = frac((i.positionWS.x + i.positionWS.z) * 0.42 + i.positionWS.y * 0.62);
                    mirrored += 0.20h * smoothstep(0.05, 0.12, slant) * (1.0 - smoothstep(0.24, 0.34, slant));
                    color = lerp(color, mirrored * (1.0h - 0.30h * (1.0h - lit)), pane * 0.88h);
                }
            #ifdef _EMISSION
                color += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).rgb * _EmissionColor.rgb * (1.0h - pane * 0.88h);
            #endif
                if (world > 0.5h) color = WufengAir(color, distance(_WorldSpaceCameraPos, i.positionWS), unity_FogColor.rgb, day);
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
