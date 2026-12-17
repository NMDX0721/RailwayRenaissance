Shader "Railway/World/AnimeSky"
{
    Properties
    {
        _SunDir ("Sun Direction", Vector) = (0.3, 0.6, -0.7, 0)
        _ZenithColor ("Zenith Color", Color) = (0.06, 0.28, 0.74, 1)
        _MidSkyColor ("Mid Sky Color", Color) = (0.22, 0.64, 0.96, 1)
        _HorizonColor ("Horizon Color", Color) = (0.78, 0.93, 1.00, 1)
        _GroundColor ("Ground Bounce Color", Color) = (0.28, 0.44, 0.56, 1)
        _CloudLitColor ("Cloud Lit Top", Color) = (1.00, 0.99, 0.98, 1)
        _CloudShadowColor ("Cloud Shadow Base", Color) = (0.48, 0.66, 0.86, 1)
        _CloudRimColor ("Cloud Backlit Rim", Color) = (1.00, 0.96, 0.88, 1)
        _SunColor ("Sun Color", Color) = (1.00, 0.97, 0.89, 1)
        _CloudCoverage ("Cloud Coverage", Range(0, 1)) = 0.48
        _CloudSpeed ("Wind Speed", Float) = 0.015
        _CloudDensity ("Cloud Density", Range(0.4, 2)) = 1
        _CloudScatter ("Light Scattering", Range(0, 1)) = 0.5
        _CloudDeform ("Slow Deformation", Range(0, 3)) = 1
        _CirrusStrength ("High Cirrus", Range(0, 1.5)) = 0.85
        _FarCloudStrength ("Far Cloud Bank", Range(0, 1.5)) = 0.85
        _CloudHorizonFade ("Horizon Haze on Clouds", Range(0, 1)) = 0.6
        _SunDiscSize ("Sun Disc Diameter (deg, real 0.53)", Range(0.4, 4)) = 1.2
        _SunDiscIntensity ("Sun Disc Brightness (drives bloom)", Range(0, 8)) = 2.2
        _MieStrength ("Air Glow Round the Sun", Range(0, 1.5)) = 0.34
        _MieG ("Air Glow Tightness", Range(0.5, 0.95)) = 0.8
        _CloudSunBlock ("Clouds Blocking the Sun", Range(0, 8)) = 3.5
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 viewDir     : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _SunDir;
                half4 _ZenithColor;
                half4 _MidSkyColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _CloudLitColor;
                half4 _CloudShadowColor;
                half4 _CloudRimColor;
                half4 _SunColor;
                float _CloudCoverage;
                float _CloudSpeed;
                float _CloudDensity;
                float _CloudScatter;
                float _CloudDeform;
                float _CirrusStrength;
                float _FarCloudStrength;
                float _CloudHorizonFade;
                float _SunDiscSize;
                float _SunDiscIntensity;
                float _MieStrength;
                float _MieG;
                float _CloudSunBlock;
            CBUFFER_END

            // painted offline by tools/world_assets/build_wufeng_clouds.py
            TEXTURE2D(_WufengCloudPanorama);      // rgb = lit from screen right / left / above, a = cumulus cover
            TEXTURE2D(_WufengCloudLayers);        // r = high cirrus, g = far bank, b = how far off each cumulus stands
            TEXTURE2D(_WufengStormCloudPanorama); // art-directed storm cumulonimbus & stratocumulus (EL_MAX = 1.25)
            TEXTURE2D(_WufengStormCloudLayers);   // r = high storm veil, g = far rain bank, b = depth
            SAMPLER(sampler_WufengCloudPanorama);
            float _WufengCloudClock;      // added to the time, so a review can look at the sky a moment later
            float _WufengSkyDay;          // 0 night .. 1 day, and 0 high sun .. 1 sunset: both from the atmosphere controller
            float _WufengEvening;
            float _WufengRainIntensity;
            float _WufengSnowIntensity;
            float _WufengStormCloud;
            float _WufengSunBreak;
            float _WufengCloudThickness;
            float _WufengCloudAbsorption;
            float _WufengSunVisibility;
            float4 _WufengSkyDebugMask;
            float _WufengSkyTraceMode;
            float _WufengCloudDirectScatterOff;
            float _WufengCloudDiagMode;
            float _WufengStormCloudProtoMode;
            float _WufengWideScatterOff;
            float _WufengAerialOff;

            float hash31(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float noise3(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(hash31(i),                 hash31(i + float3(1,0,0)), f.x), lerp(hash31(i + float3(0,1,0)), hash31(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(hash31(i + float3(0,0,1)), hash31(i + float3(1,0,1)), f.x), lerp(hash31(i + float3(0,1,1)), hash31(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            // skyline of one range of hills around the compass (no seam: sampled on the circle)
            float ridge(float2 around, float freq, float seed, float low, float high)
            {
                float3 p = float3(around * freq, seed);
                float peaks = 1.0 - abs(noise3(p * 2.1 + 3.0) * 2.0 - 1.0);              // creased summits and spurs
                float h = noise3(p) * 0.60 + peaks * peaks * 0.11 + noise3(p * 2.9 + 40.0) * 0.04 + noise3(p * 5.7 + 5.0) * 0.13 + noise3(p * 13.0) * 0.05;
                return lerp(low, high, smoothstep(0.24, 0.84, h));
            }

            float3 hash33(float3 p)
            {
                p = float3(
                    dot(p, float3(127.1, 311.7, 74.7)),
                    dot(p, float3(269.5, 183.3, 246.1)),
                    dot(p, float3(113.5, 271.9, 124.6))
                );
                return -1.0 + 2.0 * frac(sin(p) * 43758.5453123);
            }

            float gnoise3(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                float3 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);

                float n000 = dot(hash33(i + float3(0, 0, 0)), f - float3(0, 0, 0));
                float n100 = dot(hash33(i + float3(1, 0, 0)), f - float3(1, 0, 0));
                float n010 = dot(hash33(i + float3(0, 1, 0)), f - float3(0, 1, 0));
                float n110 = dot(hash33(i + float3(1, 1, 0)), f - float3(1, 1, 0));
                float n001 = dot(hash33(i + float3(0, 0, 1)), f - float3(0, 0, 1));
                float n101 = dot(hash33(i + float3(1, 0, 1)), f - float3(1, 0, 1));
                float n011 = dot(hash33(i + float3(0, 1, 1)), f - float3(0, 1, 1));
                float n111 = dot(hash33(i + float3(1, 1, 1)), f - float3(1, 1, 1));

                float nx00 = lerp(n000, n100, u.x);
                float nx10 = lerp(n010, n110, u.x);
                float nx01 = lerp(n001, n101, u.x);
                float nx11 = lerp(n011, n111, u.x);

                float nxy0 = lerp(nx00, nx10, u.y);
                float nxy1 = lerp(nx01, nx11, u.y);

                return lerp(nxy0, nxy1, u.z) * 0.5 + 0.5;
            }

            void EvalStormCanopy3D(float3 d, float drift, float coverage, float thickness, out float macroD, out float mesoD, out float microD)
            {
                float deckGate = smoothstep(0.22, 0.48, thickness);
                if (deckGate <= 0.001)
                {
                    macroD = 0.0;
                    mesoD = 0.0;
                    microD = 0.0;
                    return;
                }

                float3 q = float3(d.x, d.y * 2.1, d.z) + float3(drift * 0.28, 0.0, drift * 0.14);
                float3 warp = float3(
                    gnoise3(q * 1.45 + float3(3.1, 1.7, 5.3)),
                    gnoise3(q * 1.45 + float3(9.4, 4.2, 2.8)),
                    gnoise3(q * 1.45 + float3(6.7, 8.1, 1.9))
                ) - 0.5;
                float3 qw = q + warp * 0.55;

                // Macro: large continuous storm cloud banks & natural clearings
                float nMacro1 = saturate((gnoise3(qw * 1.85 + float3(2.3, 0.7, 4.1)) - 0.5) * 1.65 + 0.5);
                float nMacro2 = saturate((gnoise3(qw * 3.60 + float3(8.1, 3.3, 1.4)) - 0.5) * 1.65 + 0.5);
                float macroField = nMacro1 * 0.64 + nMacro2 * 0.36;
                float thresh = lerp(0.70, 0.40, saturate(coverage * 0.65 + thickness * 0.35));
                macroD = smoothstep(thresh - 0.16, thresh + 0.18, macroField) * deckGate;

                // Meso: sculpted billow domes inside and around the storm banks
                float nMeso1 = 1.0 - abs(gnoise3(qw * 5.8 + float3(11.2, 4.5, 7.9)) * 2.0 - 1.0);
                float nMeso2 = saturate((gnoise3(qw * 10.5 + float3(5.6, 2.1, 13.4)) - 0.5) * 1.65 + 0.5);
                float mesoBillow = nMeso1 * 0.62 + nMeso2 * 0.38;
                mesoD = smoothstep(0.36, 0.80, macroField * 0.52 + mesoBillow * 0.50) * deckGate;

                // Micro: fine edge wisps
                float nMicro = gnoise3(qw * 21.0 + float3(17.3, 6.4, 9.2));
                microD = (nMicro - 0.5) * 0.24 * deckGate;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.viewDir = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 dir = normalize(IN.viewDir);
                float3 sunDir = normalize(_SunDir.xyz);
                float y = dir.y;

                // 3-stop Makoto Shinkai sky gradient
                float hMask = saturate(y);
                half3 skyCol = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, pow(saturate(hMask * 2.1), 0.72));
                skyCol = lerp(skyCol, _ZenithColor.rgb, smoothstep(0.08, 0.62, hMask));
                if (y < 0.0)
                    skyCol = lerp(_HorizonColor.rgb, _GroundColor.rgb, saturate(-y * 3.5));

                float day = _WufengSkyDay;
                float evening = _WufengEvening;
                float sunBlock = 0.0;       // optical thickness of whatever lies between this view ray and the sun
                float cloudTauView = 0.0;   // view-ray cloud optical thickness directly in front of this pixel
                float silver = 0.0, through = 0.0;
                half3 cloudSunScatter = half3(0, 0, 0);
                float diagMacroD = 0.0, diagMacroMesoD = 0.0, diagFullD = 0.0, diagTauHere = 0.0, diagTSun = 1.0;
                half3 diagCloudLit = half3(0, 0, 0), diagComposite = skyCol;
                half3 diagDirect = half3(0, 0, 0), diagMultiple = half3(0, 0, 0), diagAmbient = half3(0, 0, 0), diagTransmission = half3(0, 0, 0);
                float diagCloudDist = 0.0, diagTAir = 1.0;
                half3 diagAirInscatter = half3(0, 0, 0);
                float2 around = normalize(dir.xz + float2(1e-5, 0.0));

                // the clouds: three layers all round the compass, each drifting at its own pace, lit by the scene's sun
                bool traceNoClouds = (_WufengSkyTraceMode > 0.5 && _WufengSkyTraceMode < 5.5);
                if (!traceNoClouds && y > 0.0)
                {
                    float az = atan2(around.y, around.x);
                    float clock = _Time.y + _WufengCloudClock;
                    float drift = clock * _CloudSpeed * 0.06;
                    float2 uv = float2(az / 6.2831853, asin(saturate(y)) / 0.8);
                    float panoFade = smoothstep(0.71, 0.54, y);
                    // pick the mip from the view angle, not from uv: uv jumps where the compass wraps
                    float lod = max(0.0, log2(max(length(fwidth(dir)) * 1304.0, 1e-4)) - 0.4);

                    float cirrus = SAMPLE_TEXTURE2D_LOD(_WufengCloudLayers, sampler_WufengCloudPanorama, uv + float2(drift * 2.2 / 6.2831853, 0), max(lod - 1.0, 0.0)).r * panoFade;
                    float bank = SAMPLE_TEXTURE2D_LOD(_WufengCloudLayers, sampler_WufengCloudPanorama, uv + float2(drift * 0.35 / 6.2831853, 0), max(lod - 1.0, 0.0)).g * panoFade;

                    float noonish = day * (1.0 - evening);
                    float low = evening * day;
                    float storm = saturate(_WufengStormCloud);
                    float sunBreak = saturate(_WufengSunBreak);
                    float thickness = saturate(_WufengCloudThickness);
                    float absorption = saturate(_WufengCloudAbsorption);
                    float sunVis = saturate(_WufengSunVisibility);
                    float deckGate = smoothstep(0.22, 0.48, thickness);
                    // toward evening the two ends part: warmer where the light falls, a deeper cool violet where it does not
                    // in storm clouds, bases deepen to volumetric grey-blue while sun-breaks keep warm-white edges
                    half3 lit = _CloudLitColor.rgb * lerp(half3(1, 1, 1), half3(1.08, 1.00, 0.92), low);
                    lit = lerp(lit, lit * lerp(half3(0.62, 0.68, 0.78), half3(1.08, 1.01, 0.90), sunVis), max(storm, thickness) * 0.85);
                    half3 back = _CloudShadowColor.rgb * lerp(half3(1, 1, 1), half3(0.93, 1.00, 1.09), noonish)                    // clear cool shadow by day
                                 * lerp(half3(1, 1, 1), half3(0.85, 0.83, 0.98), low);
                    half3 stormBase = half3(0.16, 0.22, 0.34) * lerp(1.0, 0.74, absorption) * lerp(0.86, 1.08, sunVis);
                    back = lerp(back, stormBase, max(storm, thickness) * 0.88);
                    // between shade and light the colour does not run straight from one to the other: by day a quiet grey-blue,
                    // toward evening a rose that neither end has
                    half3 turn = lerp(back, lit, lerp(0.42, 0.34, low)) * lerp(lerp(half3(1, 1, 1), half3(1.05, 0.94, 1.02), low), half3(0.98, 1.01, 1.05), noonish);
                    half3 body = lerp(back, lit, 0.76) * lerp(half3(1, 1, 1), half3(0.995, 1.01, 1.035), noonish);
                    body = lerp(body, lerp(half3(0.38, 0.46, 0.60), body, sunVis * 0.65), max(storm, absorption) * 0.60);

                    // high cloud keeps the sun longest; it is ice and thin, so the sky always shows through it
                    skyCol = lerp(skyCol, lerp(body, lit, evening * 0.7), saturate(cirrus * _CirrusStrength) * 0.86);
                    sunBlock += cirrus * 0.12;
                    cloudTauView += cirrus * 0.40 * (1.0 - deckGate);
                    half3 distant = lerp(_HorizonColor.rgb, turn, 0.6);                                          // low contrast
                    skyCol = lerp(skyCol, distant, saturate(bank * _FarCloudStrength) * smoothstep(0.012, 0.035, y));
                    sunBlock += bank * 0.30;
                    cloudTauView += bank * 0.75 * (1.0 - deckGate);

                    // slow shape change: a smooth warp that creeps through the noise, so nothing flickers or jumps
                    float3 p = dir * 11.0 + float3(0.0, clock * 0.012, 0.0);
                    float2 warp = (float2(noise3(p), noise3(p + 17.3)) - 0.5) * float2(0.0022, 0.0060) * _CloudDeform;
                    float2 muv = uv + float2(drift / 6.2831853, 0) + warp;
                    half4 cloud = SAMPLE_TEXTURE2D_LOD(_WufengCloudPanorama, sampler_WufengCloudPanorama, muv, lod);

                    int protoMode = (int)(_WufengStormCloudProtoMode + 0.5);
                    float toSunDot = dot(dir, sunDir);
                    float hgFwd = (1.0 - 0.60 * 0.60) / pow(max(1.0 + 0.60 * 0.60 - 2.0 * 0.60 * toSunDot, 1e-3), 1.5);
                    float hgBack = (1.0 - 0.22 * 0.22) / pow(max(1.0 + 0.22 * 0.22 + 2.0 * 0.22 * toSunDot, 1e-3), 1.5);
                    float P_theta = saturate((hgFwd * 0.72 + hgBack * 0.28) * 0.38);
                    float scatterGate = (_WufengCloudDirectScatterOff > 0.5) ? 0.0 : 1.0;

                    if (deckGate > 0.001 && (protoMode == 0 || protoMode == 2))
                    {
                        // Option C (locked default storm path): Art-directed painted WF_StormCloudPanorama + baked optical depth & atmospheric perspective
                        float2 uvStorm = float2(uv.x + drift * 0.22 / 6.2831853, asin(saturate(y)) / 1.25) + warp * 0.65;
                        float stormFade = smoothstep(0.97, 0.86, y);
                        half4 stormTex = SAMPLE_TEXTURE2D_LOD(_WufengStormCloudPanorama, sampler_WufengCloudPanorama, uvStorm, lod);
                        half4 stormSmooth = SAMPLE_TEXTURE2D_LOD(_WufengStormCloudPanorama, sampler_WufengCloudPanorama, uvStorm, lod + 2.2);
                        half4 stormLayers = SAMPLE_TEXTURE2D_LOD(_WufengStormCloudLayers, sampler_WufengCloudPanorama, uvStorm, max(lod - 1.0, 0.0));

                        // B2-B2 P0-01 & P0-02: 4-stage directional humid atmospheric scattering (5-20 deg mid, 20-60 deg wide, >60 deg cool)
                        float wideGate = (_WufengWideScatterOff > 0.5) ? 0.0 : 1.0;
                        float angAtmo = acos(clamp(toSunDot, -1.0, 1.0));
                        float airPath = lerp(0.65, 1.15, exp(-max(y, 0.0) * 1.4));
                        float midAtmo = exp(-pow(angAtmo / radians(18.0), 1.35)) * sunVis * wideGate;
                        float wideAtmo = pow(saturate(toSunDot * 0.5 + 0.5), 2.3) * smoothstep(-0.15, 0.90, toSunDot) * sunVis * wideGate * airPath;

                        // B2-B3 P0-01: Luminous clean rain-washed sky (no muddy grey-brown haze)
                        half3 humidBase = lerp(half3(0.16, 0.30, 0.56), half3(0.28, 0.40, 0.58), 0.30);
                        skyCol = lerp(skyCol, humidBase, deckGate * 0.32);
                        half3 wideTint = lerp(half3(0.20, 0.34, 0.56), half3(0.56, 0.59, 0.66), saturate(wideAtmo));
                        skyCol = lerp(skyCol, wideTint, saturate(wideAtmo * 0.48) * deckGate);
                        skyCol += half3(0.98, 0.84, 0.58) * (midAtmo * 0.24) * deckGate;

                        // High thin storm veil across clearings (R = wisps, G = baked tau, B = aloof distance)
                        // Attenuate high-elevation equirectangular wisps so no curved warm-grey arcs appear near the sun
                        float stormVeil = stormLayers.r * stormFade * smoothstep(0.82, 0.42, y);
                        float tauBaked = stormLayers.g;
                        float aloofS = stormLayers.b;
                        float cloudDist = saturate(aloofS * 0.85 + smoothstep(0.30, 0.02, y) * 0.55);
                        half3 veilCol = lerp(half3(0.20, 0.27, 0.38), half3(0.56, 0.54, 0.56), pow(saturate(toSunDot), 2.2) * sunVis * 0.45);
                        skyCol = lerp(skyCol, veilCol, saturate(stormVeil * 0.28) * deckGate);
                        cloudTauView += stormVeil * 0.35;

                        // Seamless zenith canopy veil above EL_MAX = 1.25 (y > 0.86)
                        float zenithVeil = (1.0 - stormFade) * (0.50 + 0.25 * gnoise3(dir * 3.2)) * deckGate;
                        skyCol = lerp(skyCol, half3(0.17, 0.23, 0.34), zenithVeil * 0.72);
                        half3 skyAirCol = skyCol;

                        // B2-B3: Soften distant cloud fringes gently while keeping near cloud edges crisp
                        float edgeSoft = smoothstep(0.03, 0.24 + cloudDist * 0.30, stormTex.a);
                        float stormCover = saturate(edgeSoft * lerp(0.88, 1.06, _CloudCoverage)) * stormFade;

                        // B2-B2 P0-03: Dual-mip 3-way directional illumination (soft vapor on lit/far regions, sculptural undersides)
                        float cloudAzS = uvStorm.x * 6.2831853;
                        float2 cs = float2(cos(cloudAzS), sin(cloudAzS));
                        float3 ss = float3(sunDir.x * cs.y - sunDir.z * cs.x, sunDir.y, -(sunDir.x * cs.x + sunDir.z * cs.y));
                        float3 ws = float3(max(ss.x, 0), max(-ss.x, 0), max(ss.y, 0));
                        ws *= ws;
                        float fronts = max(ss.z, 0) * max(ss.z, 0);
                        float behinds = max(-ss.z, 0) * max(-ss.z, 0);
                        float wDen = max(ws.x + ws.y + ws.z + fronts + behinds, 1e-3);
                        float vDetail = (dot(stormTex.rgb, ws) + fronts * ((stormTex.r + stormTex.g) * 0.5 + 0.08) + behinds * stormTex.b * 0.5) / wDen;
                        float vMacro = (dot(stormSmooth.rgb, ws) + fronts * ((stormSmooth.r + stormSmooth.g) * 0.5 + 0.08) + behinds * stormSmooth.b * 0.5) / wDen;
                        vDetail = saturate(vDetail + (_CloudScatter - 0.5) * (1.0 - vDetail) * 0.45);
                        vMacro = saturate(vMacro + (_CloudScatter - 0.5) * (1.0 - vMacro) * 0.45);
                        float detailWeight = lerp(0.42, 0.18, saturate(smoothstep(0.25, 0.78, vMacro) * 0.6 + cloudDist * 0.7));
                        float vStorm = saturate(vMacro + (vDetail - vMacro) * detailWeight);

                        // 3-step sunward optical transmission on WF_StormCloudPanorama
                        float elS = uvStorm.y * 1.25;
                        float2 toS = float2((frac(atan2(sunDir.z, sunDir.x) / 6.2831853 - uvStorm.x + 0.5) - 0.5) * 6.2831853 * max(cos(elS), 0.18),
                                            asin(clamp(sunDir.y, -1.0, 1.0)) - elS);
                        float toSunS = max(length(toS), 1e-4);
                        float2 dirS = toS / toSunS;
                        float2 stepS = dirS * min(0.032, toSunS * 0.35) * float2(1.0 / (6.2831853 * max(cos(elS), 0.22)), 1.0 / 1.25);
                        float sa1 = SAMPLE_TEXTURE2D_LOD(_WufengStormCloudPanorama, sampler_WufengCloudPanorama, uvStorm + stepS * 0.6, lod + 0.2).a;
                        float sa2 = SAMPLE_TEXTURE2D_LOD(_WufengStormCloudPanorama, sampler_WufengCloudPanorama, uvStorm + stepS * 1.5, lod + 0.5).a;
                        float sa3 = SAMPLE_TEXTURE2D_LOD(_WufengStormCloudPanorama, sampler_WufengCloudPanorama, uvStorm + stepS * 2.7, lod + 0.8).a;
                        float tauStormSun = (sa1 * 0.55 + sa2 * 0.35 + sa3 * 0.25) * (0.75 + absorption * 1.6);
                        float T_stormSun = exp(-tauStormSun);

                        diagMacroD = stormCover;
                        diagMacroMesoD = tauBaked;
                        diagFullD = stormCover;
                        diagTauHere = tauBaked;
                        diagTSun = T_stormSun;

                        if (stormCover > 0.002)
                        {
                            // B2-B1: 4-Term Cloud Scattering Model (L_direct + L_multiple + L_ambient + L_transmission)
                            float sunSide = smoothstep(-0.25, 0.72, toSunDot);

                            // 1. L_ambient: Cool Blue-Slate Sky Ambient (#303D54 -> #485974 -> #788398 -> #B4BCC8)
                            half3 deepBase = half3(0.038, 0.058, 0.112);
                            half3 coolShadow = half3(0.078, 0.116, 0.205);
                            half3 lavenderMid = half3(0.195, 0.232, 0.318);
                            half3 coolLit = half3(0.455, 0.495, 0.565);
                            half3 L_ambient = lerp(deepBase, coolShadow, smoothstep(0.05, 0.36, vStorm));
                            L_ambient = lerp(L_ambient, lavenderMid, smoothstep(0.32, 0.66, vStorm));
                            L_ambient = lerp(L_ambient, coolLit, smoothstep(0.64, 0.96, vStorm) * (0.45 + 0.55 * (1.0 - sunSide * 0.5)));
                            L_ambient *= lerp(0.82, 1.08, 1.0 - tauBaked * 0.45);

                            // 2. L_multiple: Dual-octave Multiple Scattering Approximation driven by smooth vMacro (deep internal vapor glow)
                            float T_multi = 0.52 * exp(-tauStormSun * 0.35) + 0.36 * exp(-tauStormSun * 0.12) + 0.12 * (1.0 - exp(-tauBaked * 2.2));
                            half3 multiTint = lerp(half3(0.36, 0.33, 0.40), half3(0.84, 0.64, 0.42), sunSide);
                            half3 L_multiple = multiTint * smoothstep(0.12, 0.85, vMacro * 0.65 + (1.0 - tauBaked) * 0.35)
                                               * T_multi * (0.35 + 0.65 * sunSide) * (0.35 + 0.65 * sunVis) * scatterGate * 0.34;

                            // 3. L_direct: Broad Warm Sunlit Cloud Faces (#EED2AC -> #FFF0D2)
                            float broadLit = smoothstep(0.24, 0.86, vStorm + P_theta * 0.28);
                            half3 creamGold = half3(0.85, 0.65, 0.43);
                            half3 warmRimIvory = half3(1.00, 0.87, 0.64);
                            half3 L_direct = lerp(creamGold, warmRimIvory, smoothstep(0.55, 0.94, vStorm) * (1.0 - tauBaked * 0.35))
                                             * broadLit * (0.25 + 0.75 * T_stormSun) * smoothstep(-0.15, 0.68, toSunDot) * sunVis * scatterGate * 0.78;

                            // 4. L_transmission: Gradual Edge & Thin-Cloud Transmission (no hard outline)
                            float transBand = (1.0 - smoothstep(0.06, 0.88, tauBaked)) * smoothstep(0.04, 0.35, stormCover);
                            float fwdTrans = pow(saturate(toSunDot * 0.5 + 0.5), 3.0) * smoothstep(0.0, 0.55, toSunDot);
                            half3 L_transmission = warmRimIvory * transBand * exp(-tauStormSun * 0.75) * fwdTrans * sunVis * scatterGate * 0.62;

                            half3 colStorm = L_direct + L_multiple + L_ambient + L_transmission;

                            // B2-B3: Unified Optical Aerial Perspective: L_out = T_air * L_cloud + (1 - T_air) * L_air
                            float aerialGate = (_WufengAerialOff > 0.5) ? 0.0 : 1.0;
                            float T_air = lerp(1.0, exp(-cloudDist * lerp(0.60, 1.35, max(thickness, _WufengRainIntensity * 0.55))), aerialGate);
                            half3 L_air = lerp(skyAirCol, half3(0.96, 0.84, 0.62), saturate(midAtmo * 0.38));
                            colStorm = T_air * colStorm + (1.0 - T_air) * L_air;

                            float shownS = stormCover * smoothstep(0.012, 0.035, y);
                            skyCol = lerp(skyCol, colStorm, shownS);
                            diagDirect = L_direct * shownS;
                            diagMultiple = L_multiple * shownS;
                            diagAmbient = L_ambient * shownS;
                            diagTransmission = L_transmission * shownS;
                            diagCloudDist = cloudDist * shownS;
                            diagTAir = lerp(1.0, T_air, shownS);
                            diagAirInscatter = (1.0 - T_air) * L_air * shownS;
                            diagCloudLit = colStorm;
                            diagComposite = skyCol;
                            cloudSunScatter = (L_direct + L_transmission) * shownS;
                            sunBlock += shownS * shownS;
                            cloudTauView += max(tauBaked * 4.5, -log(max(1.0 - shownS, 0.01))) * smoothstep(0.02, 0.12, shownS);

                            if (toSunDot > 0.22 && shownS > 0.01)
                            {
                                float tauHereS = max(tauBaked * 2.8, -log(max(1.0 - shownS, 0.05)));
                                float thinEdge = (1.0 - smoothstep(0.06, 0.88, tauBaked)) * smoothstep(0.04, 0.35, stormCover);
                                float reachesS = exp(-tauStormSun * 1.15);
                                float brokenS = gnoise3(dir * 16.0);
                                float patchyS = smoothstep(0.24, 0.72, brokenS);
                                float undersideS = lerp(0.35, 1.0, smoothstep(-0.70, 0.15, dirS.y));
                                float clearS = smoothstep(0.05, 0.13, y);
                                float fwdRim = pow(saturate(toSunDot), 2.4);
                                silver = thinEdge * reachesS * (0.25 + 0.75 * patchyS) * undersideS * clearS * fwdRim * scatterGate * 0.60;
                                through = shownS * exp(-(tauHereS * 0.45 + tauStormSun) * 0.75) * (0.55 + 0.45 * brokenS) * clearS * fwdRim * scatterGate * 0.45;
                            }
                        }
                    }
                    else if (deckGate > 0.001 && protoMode == 1)
                    {
                        // Option B: Rainy re-lit frozen WF_CloudPanorama (no procedural smoke)
                        float baseCoverB = cloud.a * (1.0 + max(_CloudCoverage - 0.35, 0.0) * 2.2) - max(0.35 - _CloudCoverage, 0.0) * 1.4;
                        baseCoverB = 1.0 - pow(saturate(1.0 - baseCoverB), max(_CloudDensity * 1.1, 0.05));
                        baseCoverB *= panoFade;
                        float aloofB = SAMPLE_TEXTURE2D_LOD(_WufengCloudLayers, sampler_WufengCloudPanorama, muv, max(lod - 1.0, 0.0)).b;

                        half3 rainVeilCol = lerp(half3(0.22, 0.29, 0.40), half3(0.80, 0.72, 0.62), pow(saturate(toSunDot), 2.5) * sunVis * 0.45);
                        skyCol = lerp(skyCol, rainVeilCol, saturate(cirrus * 0.65 + (1.0 - panoFade) * 0.55) * deckGate);

                        if (baseCoverB > 0.002)
                        {
                            float cloudAzB = muv.x * 6.2831853;
                            float2 cb = float2(cos(cloudAzB), sin(cloudAzB));
                            float3 sb = float3(sunDir.x * cb.y - sunDir.z * cb.x, sunDir.y, -(sunDir.x * cb.x + sunDir.z * cb.y));
                            float3 wb = float3(max(sb.x, 0), max(-sb.x, 0), max(sb.y, 0));
                            wb *= wb;
                            float frontb = max(sb.z, 0) * max(sb.z, 0);
                            float behindb = max(-sb.z, 0) * max(-sb.z, 0);
                            float vB = dot(cloud.rgb, wb) + frontb * ((cloud.r + cloud.g) * 0.5 + 0.08) + behindb * cloud.b * 0.5;
                            vB /= max(wb.x + wb.y + wb.z + frontb + behindb, 1e-3);

                            half3 stormBellyB = half3(0.13, 0.19, 0.29);
                            half3 stormBodyB = half3(0.28, 0.36, 0.48);
                            half3 colB = lerp(stormBellyB, stormBodyB, smoothstep(0.14, 0.72, vB));
                            colB += half3(1.00, 0.90, 0.72) * smoothstep(0.32, 0.90, vB + P_theta * 0.30) * sunVis * scatterGate * 0.95;
                            colB = lerp(colB, _HorizonColor.rgb * 0.85, smoothstep(0.17, 0.02, y) * _CloudHorizonFade * 0.45);
                            float shownB = baseCoverB * smoothstep(0.012, 0.035, y);
                            skyCol = lerp(skyCol, colB, shownB);
                            cloudSunScatter = colB * shownB * 0.5;
                            sunBlock += shownB * shownB;
                            cloudTauView += -log(max(1.0 - shownB, 0.01)) * smoothstep(0.02, 0.12, shownB);

                            if (toSunDot > 0.25 && shownB > 0.01)
                            {
                                float elB = muv.y * 0.8;
                                float2 toB = float2((frac(atan2(sunDir.z, sunDir.x) / 6.2831853 - muv.x + 0.5) - 0.5) * 6.2831853 * cos(elB),
                                                    asin(clamp(sunDir.y, -1.0, 1.0)) - elB);
                                float toSunB = max(length(toB), 1e-4);
                                toB /= toSunB;
                                float2 stepUvB = toB * min(0.018, toSunB) * float2(1.0 / (6.2831853 * max(cos(elB), 0.2)), 1.25);
                                float a1B = SAMPLE_TEXTURE2D_LOD(_WufengCloudPanorama, sampler_WufengCloudPanorama, muv + stepUvB, lod + 0.25).a;
                                float a2B = SAMPLE_TEXTURE2D_LOD(_WufengCloudPanorama, sampler_WufengCloudPanorama, muv + stepUvB * 1.8, lod + 0.5).a;
                                float tauHereB = -log(max(1.0 - shownB, 0.05));
                                float tauSunB = -log(max(1.0 - a1B, 0.05)) * 0.7 - log(max(1.0 - a2B, 0.05)) * 0.55;
                                silver = (1.0 - exp(-tauHereB * 3.0)) * exp(-tauHereB * 0.55) * exp(-tauSunB * 1.2) * smoothstep(0.085, 0.15, y);
                                through = shownB * exp(-(tauHereB * 0.5 + tauSunB) * 0.8) * smoothstep(0.085, 0.15, y);
                            }
                        }
                    }
                    else
                    {
                    // Option A (B1.1 procedural 3D storm canopy) + Clear-sky frozen cumulus path
                    float macroD, meso3D, micro3D;
                    EvalStormCanopy3D(dir, drift, _CloudCoverage, thickness, macroD, meso3D, micro3D);

                    // Layer 2: Preserve frozen painted Meso cumulonimbus silhouettes & lobes at native muv only
                    float baseCover = cloud.a * (1.0 + max(_CloudCoverage - 0.48, 0.0) * 2.0) - max(0.48 - _CloudCoverage, 0.0) * 1.6;
                    baseCover = 1.0 - pow(saturate(1.0 - baseCover), max(_CloudDensity, 0.05));
                    baseCover *= panoFade;
                    float aloof = SAMPLE_TEXTURE2D_LOD(_WufengCloudLayers, sampler_WufengCloudPanorama, muv, max(lod - 1.0, 0.0)).b;
                    float cumulusOccl = lerp(1.0, exp(-macroD * 0.9), deckGate * smoothstep(0.45, 0.85, aloof));
                    float mesoPanoD = baseCover * cumulusOccl;
                    float macroMeso3D = saturate(max(macroD, meso3D * 0.88));
                    float macroMesoD = saturate(max(macroMeso3D, mesoPanoD));

                    // Layer 3: Micro wispy edge detail
                    float fullD = saturate(macroMesoD + (micro3D + (cirrus - 0.5) * 0.10) * smoothstep(0.08, 0.48, macroMesoD) * (1.0 - smoothstep(0.58, 0.94, macroMesoD)) * deckGate);
                    float tauHere = -log(max(1.0 - fullD, 0.04)) * (0.8 + absorption * 0.9);

                    // 3-step directional sun transmission in seamless 3D dir space
                    float macroS1, mesoS1, microS1;
                    float macroS2, mesoS2, microS2;
                    float macroS3, mesoS3, microS3;
                    EvalStormCanopy3D(normalize(dir + sunDir * 0.055), drift, _CloudCoverage, thickness, macroS1, mesoS1, microS1);
                    EvalStormCanopy3D(normalize(dir + sunDir * 0.145), drift, _CloudCoverage, thickness, macroS2, mesoS2, microS2);
                    EvalStormCanopy3D(normalize(dir + sunDir * 0.300), drift, _CloudCoverage, thickness, macroS3, mesoS3, microS3);
                    float s1 = max(macroS1, mesoS1 * 0.88);
                    float s2 = max(macroS2, mesoS2 * 0.88);
                    float s3 = max(macroS3, mesoS3 * 0.88);
                    float tauSun = (s1 * 0.55 + s2 * 0.35 + s3 * 0.25) * (0.85 + absorption * 2.1);
                    float T_sun = exp(-tauSun);

                    float toSunDot = dot(dir, sunDir);
                    float hgFwd = (1.0 - 0.60 * 0.60) / pow(max(1.0 + 0.60 * 0.60 - 2.0 * 0.60 * toSunDot, 1e-3), 1.5);
                    float hgBack = (1.0 - 0.22 * 0.22) / pow(max(1.0 + 0.22 * 0.22 + 2.0 * 0.22 * toSunDot, 1e-3), 1.5);
                    float P_theta = saturate((hgFwd * 0.72 + hgBack * 0.28) * 0.38);
                    float scatterGate = (_WufengCloudDirectScatterOff > 0.5) ? 0.0 : 1.0;

                    diagMacroD = macroD;
                    diagMacroMesoD = macroMesoD;
                    diagFullD = fullD;
                    diagTauHere = saturate(tauHere / 3.0);
                    diagTSun = T_sun;

                    float cover = fullD;
                    if (cover > 0.002)
                    {
                        // where the sun stands as seen from this part of the sky (from painted cloud normal RGB)
                        float cloudAz = muv.x * 6.2831853;
                        float2 c = float2(cos(cloudAz), sin(cloudAz));
                        float3 s = float3(sunDir.x * c.y - sunDir.z * c.x, sunDir.y, -(sunDir.x * c.x + sunDir.z * c.y));
                        float3 w = float3(max(s.x, 0), max(-s.x, 0), max(s.y, 0));
                        w *= w;
                        float front = max(s.z, 0) * max(s.z, 0);
                        float behind = max(-s.z, 0) * max(-s.z, 0);
                        float vMeso = dot(cloud.rgb, w) + front * ((cloud.r + cloud.g) * 0.5 + 0.08) + behind * cloud.b * 0.5;
                        vMeso /= max(w.x + w.y + w.z + front + behind, 1e-3);
                        float vCanopy = saturate(0.45 + (fullD - s1) * 1.8 + (meso3D - 0.45) * 0.55 + (1.0 - fullD) * 0.25);
                        float v = lerp(vCanopy, vMeso, saturate(mesoPanoD * 1.4));
                        v = saturate(v + (_CloudScatter - 0.5) * (1.0 - v) * 0.6);
                        v = lerp(v, smoothstep(0.16, 0.84, v), low * 0.65);

                        // Clear-sky frozen cumulus path
                        half3 colClear = lerp(back, turn, smoothstep(0.13, 0.52, v));
                        colClear = lerp(colClear, body, smoothstep(0.42, 0.80, v));
                        half3 crown = lerp(lit * 0.94, body * 1.04, lerp(0.38 * (1.0 - evening), 0.13, noonish))
                                      * lerp(half3(1, 1, 1), half3(1.022, 1.004, 0.972), noonish);
                        colClear = lerp(colClear, crown, smoothstep(0.66, 1.02, v));
                        float farOff = smoothstep(0.62, 0.84, aloof);
                        half3 air = lerp(_MidSkyColor.rgb, _HorizonColor.rgb, 0.65);
                        colClear = lerp(colClear, lerp(air, body, lerp(0.30, 0.18, farOff)), aloof * 0.50 + farOff * 0.22 * (1.0 - low * 0.6));

                        // Storm / Sunshower directional cloud lighting (L_cloud = L_ambient + L_sun * T_sun * P(theta))
                        half3 stormBelly = half3(0.11, 0.16, 0.26);
                        half3 stormBody = half3(0.24, 0.31, 0.43);
                        half3 stormAmbient = lerp(stormBelly, stormBody, saturate(v * 0.65 + (1.0 - fullD) * 0.35));
                        half3 stormSunCol = half3(1.00, 0.90, 0.72) * T_sun * (0.35 + 0.65 * saturate(v * 0.70 + P_theta * 0.50)) * sunVis * scatterGate;
                        half3 colStorm = stormAmbient + stormSunCol;

                        half3 col = lerp(colClear, colStorm, deckGate);
                        diagCloudLit = col;

                        float horizonFade = _CloudHorizonFade * lerp(1.0, 0.35, thickness) * lerp(1.0, 0.65, low);
                        col = lerp(col, _HorizonColor.rgb, smoothstep(0.17, 0.02, y) * horizonFade);
                        float shown = cover * smoothstep(0.012, 0.035, y);
                        skyCol = lerp(skyCol, col, shown);
                        diagComposite = skyCol;
                        cloudSunScatter = stormSunCol * shown;
                        sunBlock += shown * shown;
                        cloudTauView += -log(max(1.0 - shown, 0.01)) * smoothstep(0.02, 0.12, shown);

                        // light coming round and through real painted cloud edges when the sun is behind them
                        float sunArcMin = lerp(0.50, 0.20, max(storm, thickness) * sunVis);
                        if (toSunDot > sunArcMin && shown > 0.01)
                        {
                            float el = muv.y * 0.8;
                            float2 to = float2((frac(atan2(sunDir.z, sunDir.x) / 6.2831853 - muv.x + 0.5) - 0.5) * 6.2831853 * cos(el),
                                               asin(clamp(sunDir.y, -1.0, 1.0)) - el);
                            float toSun = max(length(to), 1e-4);
                            to /= toSun;
                            float3 anchor = float3(cos(muv.x * 6.2831853), sin(muv.x * 6.2831853), muv.y * 0.8);
                            float broken = gnoise3(dir * 16.0);
                            float reach = min(lerp(0.003, 0.020, gnoise3(dir * 9.0 + 3.0)), toSun);
                            float2 stepUv = to * reach * float2(1.0 / (6.2831853 * max(cos(el), 0.2)), 1.25);
                            float a1 = SAMPLE_TEXTURE2D_LOD(_WufengCloudPanorama, sampler_WufengCloudPanorama, muv + stepUv, lod + 0.25).a;
                            float a2 = SAMPLE_TEXTURE2D_LOD(_WufengCloudPanorama, sampler_WufengCloudPanorama, muv + stepUv * 1.8, lod + 0.5).a;
                            float a3 = SAMPLE_TEXTURE2D_LOD(_WufengCloudPanorama, sampler_WufengCloudPanorama, muv + stepUv * 2.9, lod + 0.9).a;
                            float tauPanoHere = -log(max(1.0 - shown, 0.05));
                            float tauPanoSun = -log(max(1.0 - a1, 0.05)) * 0.7 - log(max(1.0 - a2, 0.05)) * 0.55 - log(max(1.0 - a3, 0.05)) * 0.4;
                            float reachesUs = exp(-tauPanoSun * 1.2);
                            float patchy = smoothstep(0.28, 0.72, broken);
                            float underside = lerp(0.25, 1.0, smoothstep(-0.75, 0.15, to.y));
                            float clear = smoothstep(0.085, 0.15, y);
                            float panoRimFade = panoFade * (1.0 - deckGate * 0.85);
                            silver = (1.0 - exp(-tauPanoHere * 3.0)) * exp(-tauPanoHere * 0.55) * reachesUs * (0.15 + 0.85 * patchy) * underside * clear * cumulusOccl * panoRimFade;
                            through = shown * exp(-(tauPanoHere * 0.5 + tauPanoSun) * 0.8) * (0.55 + 0.45 * broken) * clear * cumulusOccl * panoRimFade;

                            float stormRimBand = smoothstep(0.10, 0.38, fullD) * (1.0 - smoothstep(0.38, 0.78, fullD)) * deckGate;
                            float forwardPhase = pow(saturate(toSunDot), 2.6);
                            silver = max(silver, stormRimBand * T_sun * (0.25 + 0.75 * forwardPhase) * sunVis * 0.58 * scatterGate);
                            through = max(through, stormRimBand * T_sun * forwardPhase * sunVis * 0.30 * scatterGate);
                        }
                    }
                    }
                }

                int dm = (int)(_WufengCloudDiagMode + 0.5);
                if (dm >= 15 && dm <= 17)
                {
                    if (dm == 15) return half4(diagCloudDist.xxx, 1.0);
                    if (dm == 16) return half4(diagTAir.xxx, 1.0);
                    return half4(diagAirInscatter, 1.0);
                }
                if (dm >= 11 && dm <= 14)
                {
                    if (dm == 11) return half4(diagDirect, 1.0);
                    if (dm == 12) return half4(diagMultiple, 1.0);
                    if (dm == 13) return half4(diagAmbient, 1.0);
                    return half4(diagTransmission, 1.0);
                }
                if (dm >= 1 && dm <= 7)
                {
                    if (dm == 1) return half4(diagMacroD.xxx, 1.0);
                    if (dm == 2) return half4(diagMacroMesoD.xxx, 1.0);
                    if (dm == 3) return half4(diagFullD.xxx, 1.0);
                    if (dm == 4) return half4(diagTauHere.xxx, 1.0);
                    if (dm == 5) return half4(diagTSun.xxx, 1.0);
                    if (dm == 6) return half4(diagCloudLit, 1.0);
                    return half4(diagComposite, 1.0);
                }

                // the sun, in separate parts: the disc, the glow of the air round it, light scattered forward through the
                // clouds, and (outside this shader) bloom, which only the small bright disc is left to feed
                {
                    float c = clamp(dot(dir, sunDir), -1.0, 1.0);
                    float T = exp(-sunBlock * _CloudSunBlock * lerp(1.0, 0.22, saturate(_WufengSunVisibility)));                  // legacy trace modes
                    // B2-A P0-01: Separate view-ray direct disc transmission (T_disc) vs scattered halo transmission (T_halo)
                    float T_disc = exp(-cloudTauView * 2.15);
                    float T_halo = exp(-cloudTauView * 0.70);
                    float up = smoothstep(-0.08, 0.02, sunDir.y);
                    float ang = acos(c);
                    float4 dbg = dot(_WufengSkyDebugMask, float4(1, 1, 1, 1)) > 0.001 ? _WufengSkyDebugMask : float4(1, 1, 1, 1);
                    float stormRim = lerp(1.0, lerp(0.16, 0.96, saturate(_WufengSunVisibility)), max(saturate(_WufengStormCloud), saturate(_WufengCloudThickness)));
                    float stormSunVis = lerp(1.0, lerp(0.05, 1.00, saturate(_WufengSunVisibility)), max(saturate(_WufengStormCloud), saturate(_WufengCloudThickness)));

                    // B1.2-A: Restored & expanded 4-layer continuous solar optics in true Linear space
                    half3 discCol = half3(1.000, 0.982, 0.896);   // #FFFDF3
                    half3 innerCol = half3(1.000, 0.883, 0.653);  // #FFF1D2
                    half3 outerCol = half3(0.859, 0.585, 0.329);  // #EEC89A
                    half3 rimGold = half3(1.000, 0.761, 0.434);   // #FFE2B0

                    float discRadius = radians(1.45) * 0.5;
                    float discSoft = lerp(1.18, 2.35, saturate(cloudTauView * 0.75));
                    float disc = 1.0 - smoothstep(discRadius * 0.72, discRadius * discSoft, ang);
                    float innerHalo = exp(-pow(ang / radians(3.8), 1.55));
                    float outerHalo = exp(-pow(ang / radians(12.5), 1.30));
                    float wideScatter = pow(saturate(c), 3.6) * 0.24 * lerp(0.15, 1.0, T_halo) * stormSunVis;

                    int tm = (int)(_WufengSkyTraceMode + 0.5);
                    if (tm == 1)
                    {
                        // A1: sky base only
                    }
                    else if (tm == 2)
                    {
                        skyCol = discCol * up * disc * 2.50 * T_disc * stormSunVis;
                    }
                    else if (tm == 3)
                    {
                        skyCol = innerCol * up * innerHalo * 1.25 * T_halo * stormSunVis;
                    }
                    else if (tm == 4)
                    {
                        skyCol = outerCol * up * outerHalo * 1.12 * lerp(0.10, 1.0, T_halo) * stormSunVis;
                    }
                    else if (tm == 6)
                    {
                        half3 warmRimCol6 = lerp(_CloudRimColor.rgb, rimGold, saturate(_WufengStormCloud) * saturate(_WufengSunVisibility));
                        skyCol = cloudSunScatter + warmRimCol6 * up * stormRim * (silver * pow(saturate(c), 4.0) * 0.88 + through * pow(saturate(c), 3.8) * 0.34);
                    }
                    else
                    {
                        skyCol = lerp(skyCol, lerp(skyCol, outerCol, 0.72), wideScatter * up * dbg.y);
                        // a low sun warms the air on its own side, most of all near the horizon
                        skyCol = lerp(skyCol, _HorizonColor.rgb * 1.04, evening * day * pow(saturate(c), 3.0) * exp(-max(y, 0.0) * 4.5) * 0.65 * lerp(0.15, 1.0, T_halo) * dbg.y);
                        skyCol = lerp(skyCol, outerCol * 1.16, saturate(outerHalo * 0.68 * lerp(0.10, 1.0, T_halo) * stormSunVis) * up * dbg.y);
                        skyCol = lerp(skyCol, innerCol * 1.32, saturate(innerHalo * 0.86 * T_halo * stormSunVis) * up * dbg.y);
                        skyCol += innerCol * up * innerHalo * 0.36 * T_halo * stormSunVis * dbg.y;
                        skyCol = lerp(skyCol, discCol * 1.75, disc * T_disc * stormSunVis * up * dbg.x) + discCol * up * disc * 0.90 * T_disc * stormSunVis * dbg.x;

                        half3 warmRimCol = lerp(_CloudRimColor.rgb, rimGold, saturate(_WufengStormCloud) * saturate(_WufengSunVisibility));
                        skyCol += warmRimCol * up * stormRim * (silver * pow(saturate(c), 4.0) * 0.88 * dbg.w + through * pow(saturate(c), 3.8) * 0.34 * dbg.z);
                    }
                }

                // three ranges of far hills, each nearer one darker and greener, mist lying in their feet
                if (y < 0.19 && _WufengSkyTraceMode < 5.5)
                {
                    float teeth = noise3(dir * 210.0) * 0.0035 + noise3(dir * 520.0) * 0.0018;     // tree tops along the crest
                    half3 tones[4] = { half3(0.19, 0.40, 0.70), half3(0.12, 0.33, 0.55), half3(0.085, 0.28, 0.37), half3(0.075, 0.25, 0.23) };
                    float freq[4] = { 3.0, 3.8, 5.0, 6.6 };
                    float low[4] = { 0.042, 0.022, 0.006, -0.010 };
                    float high[4] = { 0.150, 0.112, 0.076, 0.046 };
                    float px = max(fwidth(y), 0.0006);
                    for (int i = 0; i < 4; i++)
                    {
                        float h = ridge(around, freq[i], 13.0 * i + 1.0, low[i], high[i]) + teeth * (0.5 + 0.4 * i);
                        float cover = smoothstep(h + px, h - px, y);
                        if (cover <= 0.0) continue;
                        // spurs running down from the crest, sunlit flanks greener than the gullies, woods speckled over both
                        float spur = noise3(dir * float3(42.0, 66.0, 42.0) + i * 7.0) * 0.65 + noise3(dir * 105.0 + i) * 0.35;
                        float wood = noise3(dir * 190.0 + i * 3.0) * 0.6 + noise3(dir * 430.0) * 0.4;
                        half3 hill = tones[i] * (0.84 + 0.34 * smoothstep(0.42, 0.66, spur));
                        hill = lerp(hill, hill * half3(1.10, 1.20, 0.88), smoothstep(0.52, 0.70, spur) * 0.20 * i);
                        hill *= 0.96 + 0.08 * smoothstep(0.38, 0.66, wood);
                        // the hills sit in the same air as the sky: they take its colour as the sun gets low, and darken at night
                        float depth[4] = { 0.82, 0.62, 0.45, 0.33 };
                        half3 aired = lerp(_MidSkyColor.rgb, _HorizonColor.rgb, 0.22) * depth[i];
                        hill = lerp(hill, aired, evening * 0.70);
                        hill = lerp(hill * 0.36, hill, day);                 // dusk silhouettes, not black cut-outs
                        // haze gathers only at the foot, a little more of it on the farther ranges
                        float mist = smoothstep(low[i] + (high[i] - low[i]) * 0.55, low[i] - 0.006, y) * (0.50 - 0.09 * i) * (0.55 + 0.9 * noise3(float3(around * 11.0, i * 5.0)));
                        hill = lerp(hill, _HorizonColor.rgb, saturate(0.06 + mist));
                        skyCol = lerp(skyCol, hill, cover);
                        // a white band of cloud lying in the valley in front of this range
                        if (i < 3)
                        {
                            float lie = low[i] + (high[i] - low[i]) * 0.22 + (noise3(float3(around * 5.0, i * 9.0)) - 0.5) * 0.022;
                            float thick = 0.0035 + 0.006 * noise3(float3(around * 17.0, i * 3.0 + 2.0));
                            float torn = noise3(dir * float3(60.0, 260.0, 60.0) + i * 3.0) - 0.5;
                            float bank = smoothstep(1.0, 0.25, abs(y - lie) / thick + torn * 1.3)
                                         * smoothstep(0.52, 0.70, noise3(float3(around * 3.4, i * 21.0 + 4.0)));
                            float weatherHide = 1.0 - saturate((_WufengRainIntensity + _WufengSnowIntensity) * 1.6);
                            skyCol = lerp(skyCol, lerp(_HorizonColor.rgb, _CloudLitColor.rgb, 0.7), bank * 0.80 * cover * day * weatherHide);
                        }
                    }
                }

                return half4(skyCol, 1.0);
            }
            ENDHLSL
        }
    }
}
