// The ground under the anime look: bare earth, rock and track gravel, with the same soft step from shade into sun as
// AnimeStation and a blue haze that deepens with distance. Greenery is not painted here: it is modelled and planted on top
// (WufengGrassField and the tree models). Draws Unity terrain (up to four layers: meadow soil, hill soil, rock, gravel);
// WufengAnimeLandscape lays it over the corridor terrain at run time.
Shader "RailwayRenaissance/AnimeTerrain"
{
    Properties
    {
        [HideInInspector] _Control("Control (RGBA)", 2D) = "red" {}
        [HideInInspector] _Splat0("Layer 0", 2D) = "grey" {}
        [HideInInspector] _Splat1("Layer 1", 2D) = "grey" {}
        [HideInInspector] _Splat2("Layer 2", 2D) = "grey" {}
        [HideInInspector] _Splat3("Layer 3", 2D) = "grey" {}

        _Earth("Soil", Color) = (0.50, 0.40, 0.28, 1)
        _EarthDry("Soil, dry", Color) = (0.64, 0.53, 0.37, 1)
        _EarthDamp("Soil, damp", Color) = (0.39, 0.30, 0.21, 1)
        _SlopeEarth("Slope soil", Color) = (0.45, 0.38, 0.33, 1)
        _Stonework("Rock", Color) = (0.47, 0.42, 0.35, 1)
        _StoneworkDeep("Rock, strata", Color) = (0.36, 0.32, 0.29, 1)
        _Gravel("Gravel", Color) = (0.55, 0.52, 0.45, 1)
        _Haze("Distance haze", Color) = (0.55, 0.73, 0.90, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Geometry-100" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "TerrainCompatible" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex SplatmapVert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap

            #define _TERRAIN_INSTANCED_PERPIXEL_NORMAL
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitPasses.hlsl"

            half4 _Earth, _EarthDry, _EarthDamp, _SlopeEarth, _Stonework, _StoneworkDeep, _Gravel, _Haze;
            #include "WufengSoil.hlsl"
            float _AnimeStationDay;     // 1 in full daylight, 0 at night; set by WufengAnimeInterior
            float4 _WufengPuddles[24];  // x, z, radius, seed; set by WufengSite
            float _WufengPuddleCount;
            // where things grow, set by WufengEcology: cover, moisture, wear over the whole line; and around the eye
            // grass roots (r), contact shade (g) and leaf mould (b) stamped from what is actually planted
            TEXTURE2D(_WufengEcoMap); SAMPLER(sampler_WufengEcoMap);
            TEXTURE2D(_WufengContactMap); SAMPLER(sampler_WufengContactMap);
            float4 _WufengEcoRect;
            float _WufengEcoOn, _WufengContactScale;

            TEXTURE2D(_WufengWaterSimMap);
            TEXTURE2D(_WufengDrainMask);
            float4 _WufengWaterSimRect;
            float _WufengWaterSimOn;

            TEXTURE2D(_WufengSnowTrailMap);
            float4 _WufengSnowTrailRect;
            float _WufengSnowTrailOn;

            TEXTURE2D(_WufengPlanarReflTex);
            float _WufengPlanarReflOn;

            // 1 while the pattern spans several pixels, fading to nothing before it can shimmer; scale is cells per metre
            half Resolved(float px, float scale) { return saturate(1.7 - px * scale * 2.2); }

            float Hash(float2 p) { p = frac(p * float2(0.3183099, 0.3678794) + 0.1); p *= 17.0; return frac(p.x * p.y * (p.x + p.y)); }
            float Noise(float2 x)
            {
                float2 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            // how strongly the three dark things under plants show, each on its own
            static const half HumusStrength = 0.52h, ContactStrength = 0.34h, LitterAmount = 0.36h;

            // brush-edged patch: flat inside and out, with a short soft border
            half Patch(float2 p, float level) { return smoothstep(level - 0.035, level + 0.035, Noise(p) * 0.72 + Noise(p * 3.7 + 9.1) * 0.28); }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float2 splatUV = (IN.uvMainAndLM.xy * (_Control_TexelSize.zw - 1.0f) + 0.5f) * _Control_TexelSize.xy;
                half4 w = SAMPLE_TEXTURE2D(_Control, sampler_Control, splatUV);
                w /= max(dot(w, 1.0h), 0.001h);

                InputData data;
                InitializeInputData(IN, half3(0, 0, 1), data);
                half3 N = data.normalWS;
                float3 pos = IN.positionWS;
                float2 xz = pos.xz;
                float dist = distance(_WorldSpaceCameraPos, pos);

                float px = max(max(fwidth(xz.x), fwidth(xz.y)), 0.0005);          // metres to a pixel
                float2 warp = float2(WufengWindNoise(xz / 11.0 + 5.0), WufengWindNoise(xz / 11.0 + 71.0)) - 0.5;
                half3 soil = WufengSoil(xz, Resolved(px, 1.8));

                // hill soil is redder, mottled where rain has washed it
                float wash = WufengBrush(xz / 6.0 + warp * 1.6, 0.58);       // plan only: adding height smeared it down slopes
                half3 hill = lerp(_SlopeEarth.rgb, WufengEarthDry, wash * 0.45h) * WufengSoilGrade;
                hill = lerp(hill, soil, Patch(xz / 27.0 + 4.7, 0.60));

                float strata = Noise(float2(pos.y * 0.75 + Noise(xz / 8.0) * 2.6, 0.5));
                // earth lies over the cutting; bare stone shows where it has slid off, more of it where the face is steep
                half bare = Patch(xz / 7.0 + warp * 1.4, 0.60) * smoothstep(0.92h, 0.68h, N.y);
                half3 stone = lerp(_Stonework.rgb, _StoneworkDeep.rgb, smoothstep(0.50, 0.60, strata) * 0.7h);
                half3 rock = lerp(hill, stone, bare);

                half3 gravel = _Gravel.rgb * (0.92h + 0.16h * Patch(xz / 2.3, 0.55));

                half3 eco = _WufengEcoOn > 0.5 ? SAMPLE_TEXTURE2D(_WufengEcoMap, sampler_WufengEcoMap, (xz + warp * 10.0 - _WufengEcoRect.xy) * _WufengEcoRect.zw).rgb : half3(0.5, 0.5, 0.0);
                half cover = eco.r, moist = eco.g, worn = eco.b;
                half3 contact = _WufengEcoOn > 0.5 ? SAMPLE_TEXTURE2D(_WufengContactMap, sampler_WufengContactMap, (xz + warp * 0.22) * _WufengContactScale).rgb : half3(0, 0, 0);
                contact *= 1.0h - smoothstep(55.0, 85.0, dist);
                half earth = 1.0h - w.a;
                float2 mx = frac(xz / 64.0) * 64.0;      // fine patterns repeat every 64 m: far from the origin the hash loses precision

                // moisture over whole slopes: dark, rich ground in the hollows and pale dust on the dry shoulders
                half damp = smoothstep(0.38h, 0.80h, moist + (WufengWindNoise(xz / 6.5 + 9.0) - 0.5h) * 0.35h);
                half parched = smoothstep(0.52h, 0.20h, moist + (WufengWindNoise(xz / 9.5 + 33.0) - 0.5h) * 0.35h);
                half3 ground = soil * w.r + hill * w.g;
                ground *= lerp(half3(1, 1, 1), half3(0.88h, 0.86h, 0.83h), damp);
                ground = lerp(ground, ground * half3(1.16h, 1.12h, 1.04h), parched);
                half3 albedo = ground + rock * w.b + gravel * w.a;

                // where rain has run off a bank: pale subsoil and runnels lying down the fall of the ground
                half scoured = saturate(worn * 1.2h + smoothstep(0.84h, 0.66h, N.y) * 0.3h) * earth * smoothstep(0.35h, 0.65h, WufengWindNoise(xz / 8.0 + 14.0));
                if (scoured > 0.02h)
                {
                    half2 fall = N.xz * N.xz; fall /= max(fall.x + fall.y, 0.0001h);
                    half alongX = WufengWindNoise(float2(xz.x * 0.38, xz.y * 0.80) + warp * 5.0);
                    half alongZ = WufengWindNoise(float2(xz.x * 0.80, xz.y * 0.38) + warp * 5.0);
                    half run = lerp(0.5h, alongX * fall.x + alongZ * fall.y, Resolved(px, 1.1));
                    albedo = lerp(albedo, WufengEarthDry * WufengSoilGrade * half3(1.08h, 0.98h, 0.86h), scoured * 0.45h);
                    albedo *= 1.0h - smoothstep(0.62h, 0.84h, run) * scoured * 0.07h + smoothstep(0.40h, 0.18h, run) * scoured * 0.035h;
                }

                // patches a few metres across: clods and dust, ground full of small stones, darker litter
                half meso = WufengSoft(xz / 3.7 + 41.0, 0.55, 0.14);
                half stony = saturate(WufengSoft(xz / 5.3 + 77.0, 0.56, 0.12) * 0.85h + worn * 0.6h + w.b * 0.3h) * earth;
                albedo *= lerp(1.0h, lerp(0.86h, 1.10h, meso), earth);
                albedo = lerp(albedo, albedo * half3(0.88h, 0.89h, 0.92h), stony * 0.4h);

                // small stones that still read from some way off, thick where the ground is stony
                if (earth > 0.5h && px < 0.20 && N.y > 0.5h)
                {
                    float2 p = mx * 4.3, cell = floor(p);
                    float have = WufengWindHash(cell + 15.7);
                    if (have < 0.05 + stony * 0.30)
                    {
                        float2 d = p - cell - 0.3 - 0.4 * float2(WufengWindHash(cell + 2.2), WufengWindHash(cell + 9.4));
                        float2 sunward = normalize(_MainLightPosition.xz + 0.001);
                        float size = WufengWindHash(cell + 4.1);
                        size = (0.08 + 0.17 * size * size) * (0.72 + 0.6 * WufengWindNoise(d * 6.0 + frac(cell / 37.0) * 37.0));
                        float soft = px * 4.3 + 0.015;
                        half in0 = 1.0h - smoothstep(size - soft, size + soft, length(d * float2(1.0, 1.25)));
                        half shade0 = (1.0h - smoothstep(size - soft, size + soft + 0.04, length((d + sunward * size * 0.8) * float2(1.0, 1.25)))) * (1.0h - in0);
                        half side = saturate(dot(d, sunward) / size * 0.6h + 0.5h);
                        half3 tone = lerp(albedo * 1.24h, half3(0.48h, 0.44h, 0.38h), step(0.55h, WufengWindHash(cell + 6.6)));
                        half fade = Resolved(px, 4.3 * 0.8);
                        albedo = lerp(albedo, tone * (0.62h + 0.55h * side), in0 * fade);
                        albedo *= 1.0h - shade0 * 0.29h * fade;
                    }
                }

                // fine cracks in the trodden earth near the eye
                half close = (1.0h - smoothstep(9.0h, 28.0h, dist)) * (1.0h - w.a);
                if (close > 0.001h && N.y > 0.55h)
                {
                    half dried = WufengSoft(xz / 3.1 + 12.0, 0.68, 0.08) * parched * (1.0h - contact.r);   // only dry, bare spots
                    float edge = 1.0, soft = px * 2.6 * 0.8;
                    if (dried > 0.01h) edge = WufengCrack(xz * 2.6);
                    half seam = (1.0h - smoothstep(0.006, 0.022 + soft, edge)) * dried;
                    half lip = (1.0h - smoothstep(0.05, 0.16 + soft, edge)) * dried - seam;
                    albedo *= 1.0h - seam * 0.20h * close + saturate(lip) * 0.08h * close;
                }

                // grit: small stones sunk in the earth, each with a lit side and a thrown shadow
                if (close > 0.001h && N.y > 0.55h)
                {
                    float2 sunward = normalize(_MainLightPosition.xz + 0.001);
                    for (int layer = 0; layer < 3; layer++)
                    {
                        float grid = layer == 0 ? 11.0 : layer == 1 ? 26.0 : 61.0;
                        float2 p = mx * grid + layer * 17.3, cell = floor(p);
                        float have = WufengWindHash(cell + 5.1);
                        if (have > (layer == 0 ? 0.07 + stony * 0.20 : layer == 1 ? 0.18 + stony * 0.30 : 0.36)) continue;
                        float2 centre = cell + 0.3 + 0.4 * float2(WufengWindHash(cell), WufengWindHash(cell + 71.7));
                        float size = WufengWindHash(cell + 23.9);
                        size = 0.06 + 0.19 * size * size;                                      // many small, few large
                        size *= 0.70 + 0.65 * WufengWindNoise((p - centre) * 7.0 + frac(cell / 37.0) * 37.0);     // chipped outline
                        float2 d = p - centre;
                        float soft = px * grid + 0.02;
                        float2 shape = float2(1.0, 0.72 + 0.5 * have);
                        half stoneIn = 1.0h - smoothstep(size - soft, size + soft, length(d * shape));
                        half cast = (1.0h - smoothstep(size - soft, size + soft, length((d + sunward * size * 0.75) * shape))) * (1.0h - stoneIn);
                        half side = saturate(dot(d, sunward) / size * 0.5h + 0.55h);
                        half pick = WufengWindHash(cell + 3.3);
                        half3 tone = pick > 0.72h ? half3(0.53h, 0.49h, 0.44h) : albedo * (0.88h + 0.64h * pick);   // crumbs of earth, a few grey stones
                        half fade = close * saturate(1.0h - soft * 1.6h);
                        albedo = lerp(albedo, tone * (0.64h + 0.46h * side), stoneIn * fade * 0.85h);
                        albedo *= 1.0h - cast * 0.27h * fade;
                    }
                }

                // plant cover: one density field from broad to fine, so soil passes through thin dry grass into green and the edge
                // breaks into tufts. Faint near the eye, where the grass is modelled; it carries the colour farther out.
                half open = (1.0h - w.a) * smoothstep(0.40h, 0.68h, N.y) * (1.0h - 0.35h * bare * w.b);
                if (open > 0.001h)
                {
                    half broad = WufengWindNoise(xz / 23.0 + 11.0) * 0.55 + WufengWindNoise(xz / 7.3 + 29.0) * 0.45;
                    half clumps = lerp(0.5h, WufengWindNoise(xz / 1.7 + 5.0), saturate(1.6 - px * 1.2));
                    half tuft = lerp(0.5h, WufengWindNoise(xz * 2.7 + 17.0), saturate(1.4 - px * 4.0));
                    half away = smoothstep(14.0, 75.0, dist);
                    // the finest breakup belongs to the distance; near the eye it would show as dark freckles on the soil
                    half density = (cover - 0.5h) * 1.35h + 0.54h + (broad - 0.5h) * 0.9h + (clumps - 0.5h) * 0.8h + (tuft - 0.5h) * lerp(0.15h, 0.75h, away);
                    density += away * 0.08h - worn * 0.30h;
                    // a few ragged bare patches only where the ground is harsh: dry steep banks and hard-washed slopes
                    half harsh = saturate(smoothstep(0.35h, 0.75h, worn) + parched * smoothstep(0.93h, 0.76h, N.y) * 0.85h);
                    half broken = smoothstep(0.48h, 0.66h, WufengWindNoise(xz / 5.3 + warp * 3.0 + 123.0) * 0.65h + WufengWindNoise(xz / 1.6 + 7.0) * 0.35h);
                    density -= harsh * broken * 0.52h;
                    half thin = smoothstep(0.05h, 0.70h, density), thick = smoothstep(0.45h, 1.05h, density);
                    half3 straw = lerp(half3(0.36h, 0.33h, 0.12h), half3(0.48h, 0.43h, 0.17h), WufengWindNoise(xz / 4.1 + 7.0));
                    half hue = smoothstep(0.30h, 0.70h, WufengWindNoise(xz / 13.0 + 53.0) * 0.6 + WufengWindNoise(xz / 3.1 + 2.0) * 0.4);
                    // two plants by moisture: lush grass in the damp, short drought grass (olive) on dry ground, not bare earth
                    half3 lushGrass = lerp(half3(0.20h, 0.37h, 0.12h), half3(0.38h, 0.55h, 0.13h), hue);
                    half3 dryGrass = lerp(half3(0.31h, 0.36h, 0.095h), half3(0.43h, 0.45h, 0.125h), hue);
                    // final colour correction: lighter and less saturated on screen
                    const half3 grassGrade = half3(1.30h, 1.24h, 2.55h);
                    straw *= half3(0.96h, 1.05h, 1.75h);
                    half3 green = lerp(lushGrass, dryGrass, parched) * grassGrade * (0.93h + 0.14h * tuft);
                    green = lerp(green, green * half3(0.84h, 0.94h, 0.92h), damp);
                    half3 meadow = lerp(straw, dryGrass * grassGrade, 0.55h);                       // the sparse edge of the cover
                    // near the eye the cover is short growth in crumbs and threads between the modelled clumps, not a wash of colour
                    half threads = lerp(0.5h, WufengWindNoise(mx * 13.0 + 3.0) * 0.6 + WufengWindNoise(mx * 37.0) * 0.4, Resolved(px, 13.0));
                    half sward = smoothstep(0.44h, 0.66h, threads) * (1.0h - away);
                    // soil keeps showing through in ragged patches near the eye, so the cover never turns into a lawn
                    half gaps = smoothstep(0.28h, 0.56h, WufengWindNoise(xz * 0.85 + warp * 3.0 + 91.0) * 0.65 + WufengWindNoise(xz * 2.3 + 44.0) * 0.35);
                    half held = lerp(lerp(0.35h, 1.0h, gaps), 1.0h, away);
                    albedo = lerp(albedo, meadow, thin * saturate(lerp(0.34h, 0.82h, away) + sward * 0.40h) * held * open);
                    albedo = lerp(albedo, green, thick * saturate(lerp(0.30h, 0.90h, away) + sward * 0.50h) * held * open);

                    // low weeds: small ragged rosettes lying on the ground, each with its own shade, only near enough to see
                    half seen = Resolved(px, 7.0 * 1.2) * open * thin;
                    if (seen > 0.01h)
                    {
                        float2 p = mx * 7.0, cell = floor(p);
                        if (WufengWindHash(cell + 31.4) < thin * 0.55h * (0.35h + 0.65h * gaps))
                        {
                            float2 d = p - cell - 0.35 - 0.3 * float2(WufengWindHash(cell + 13.1), WufengWindHash(cell + 27.9));
                            float size = (0.16 + 0.16 * WufengWindHash(cell + 41.0)) * (0.45 + 1.1 * WufengWindNoise(d * 11.0 + frac(cell / 37.0) * 37.0));
                            float soft = px * 7.0 + 0.02;
                            float2 sunward = normalize(_MainLightPosition.xz + 0.001);
                            half leaf = 1.0h - smoothstep(size - soft, size + soft, length(d));
                            half cast = (1.0h - smoothstep(size - soft, size + soft + 0.04, length(d + sunward * 0.10))) * (1.0h - leaf);
                            half3 tone = WufengWindHash(cell + 3.9) > 0.80h ? straw : green * (0.86h + 0.30h * saturate(dot(d, sunward) / size * 0.5h + 0.5h));
                            albedo *= 1.0h - cast * 0.20h * seen;
                            albedo = lerp(albedo, tone, leaf * seen * 0.88h);
                        }
                    }
                }

                // the ground under each clump: darker rooted soil with a rag of dead blades and a little green
                half rooted = contact.r * earth * (1.0h - smoothstep(30.0, 70.0, dist) * 0.6h);
                if (rooted > 0.01h)
                {
                    half shred = lerp(0.5h, WufengWindNoise(mx * 19.0 + (WufengWindNoise(mx * 5.0) - 0.5) * 3.0), Resolved(px, 19.0));
                    half moss = lerp(0.5h, WufengWindNoise(mx * 9.0 + 19.0), Resolved(px, 9.0));
                    half3 under = lerp(albedo * half3(0.80h, 0.82h, 0.60h), half3(0.20h, 0.27h, 0.09h), smoothstep(0.45h, 0.72h, moss) * saturate(moist + cover - 0.4h));
                    under = lerp(under, half3(0.55h, 0.44h, 0.20h), smoothstep(0.64h, 0.80h, shred) * 0.75h);
                    albedo = lerp(albedo, under, smoothstep(0.04h, 0.85h, rooted + (moss - 0.5h) * 0.45h) * 0.66h);
                }

                // leaf mould under shrubs and trees
                half mould = contact.b * earth;
                if (mould > 0.01h)
                {
                    half crumbs = lerp(0.5h, WufengWindNoise(mx * 17.0 + 7.0), Resolved(px, 17.0));
                    half3 humus = lerp(half3(0.18h, 0.125h, 0.070h), half3(0.31h, 0.21h, 0.10h), crumbs);
                    albedo = lerp(albedo, humus, smoothstep(0.05h, 1.15h, mould + (meso - 0.5h) * 0.55h) * HumusStrength);
                }

                // fine roots, grains and fallen leaves, only where the eye is close enough to make them out
                if (earth > 0.5h && px < 0.05 && N.y > 0.5h)
                {
                    float2 q = mx * 3.1 + (float2(WufengWindNoise(mx * 5.0), WufengWindNoise(mx * 5.0 + 31.0)) - 0.5) * 1.6;
                    half root = (1.0h - smoothstep(0.004, 0.010 + px * 3.1, abs(WufengWindNoise(q) - 0.5))) * smoothstep(0.45h, 0.60h, WufengWindNoise(mx * 4.0 + 61.0));
                    half where = saturate(mould * 1.1h + rooted * 0.7h) * smoothstep(0.42h, 0.62h, WufengWindNoise(mx * 1.7 + 11.0));
                    albedo = lerp(albedo, half3(0.47h, 0.33h, 0.19h), root * where * 0.7h * Resolved(px, 14.0));

                    half grain = (WufengWindNoise(mx * 41.0) - 0.5) * Resolved(px, 41.0) + (WufengWindNoise(mx * 97.0 + 13.0) - 0.5) * Resolved(px, 97.0) * 0.7;
                    albedo *= 1.0h + grain * 0.32h;

                    for (int k = 0; k < 2; k++)
                    {
                        float grid = k == 0 ? 11.0 : 17.0;
                        float2 p = mx * grid + k * 5.3, cell = floor(p);
                        if (WufengWindHash(cell + 8.8) > 0.012 + mould * LitterAmount + rooted * 0.06) continue;
                        float2 d = p - cell - 0.5 - (float2(WufengWindHash(cell + 1.1), WufengWindHash(cell + 2.9)) - 0.5) * 0.35;
                        float turn = WufengWindHash(cell + 5.5) * 6.2832;
                        float2 axis = float2(cos(turn), sin(turn));
                        float2 l = float2(dot(d, axis), dot(d, float2(-axis.y, axis.x)));
                        float len = 0.20 + 0.14 * WufengWindHash(cell + 7.1), soft = px * grid + 0.01;
                        float body = length(float2(l.x / len, l.y / (len * 0.45 * saturate(1.15 - abs(l.x) / len * 0.7))));
                        half leaf = 1.0h - smoothstep(1.0 - soft / len, 1.0 + soft / len, body);
                        float2 away2 = d + normalize(_MainLightPosition.xz + 0.001) * 0.07;
                        half drop = (1.0h - smoothstep(len * 0.4, len * 0.75, length(away2))) * (1.0h - leaf);
                        half3 dead = lerp(half3(0.24h, 0.145h, 0.075h), half3(0.52h, 0.38h, 0.18h), WufengWindHash(cell + 12.0));
                        dead *= 1.0h - (1.0h - smoothstep(0.004, 0.012 + soft, abs(l.y))) * 0.28h;
                        half seen = Resolved(px, grid * 1.2);
                        albedo *= 1.0h - drop * 0.22h * seen;
                        albedo = lerp(albedo, dead, leaf * seen * 0.85h);
                    }
                }

                // contact: the sky cannot reach the foot of a stone, a trunk or a thick clump
                albedo *= 1.0h - contact.g * earth * ContactStrength;

                // farther still, where no trees are planted any more, paint the woods as drifts of dark crowns
                half woods = smoothstep(330.0, 650.0, dist) * (1.0h - w.a);
                if (woods > 0.001h)
                {
                    half stand = WufengBrush(xz / 150.0 + 3.0, 0.50);
                    half crowns = WufengWindNoise(xz / 31.0) * 0.65 + WufengWindNoise(xz / 12.0 + 31.0) * 0.35;
                    half3 forest = lerp(half3(0.012h, 0.060h, 0.050h), half3(0.12h, 0.26h, 0.055h), smoothstep(0.46h, 0.62h, crowns));
                    half3 open = lerp(half3(0.42h, 0.55h, 0.11h), half3(0.62h, 0.60h, 0.24h), WufengBrush(xz / 90.0 + 61.0, 0.58));
                    stand = max(stand, smoothstep(0.62h, 0.70h, crowns) * 0.8h);
                    albedo = lerp(albedo, lerp(open, forest, stand), woods);
                }

                // 4 阶段渐进湿润 + 微地形低洼先聚水洼 + 达阈值后出现水痕 + 铁路排水侧沟
                half water = 0.0h, wet = 0.0h, rim = 0.0h, ditch = 0.0h;
                float2 flowVel = float2(0, 0);
                float simDepth = 0.0;
                float poolDepth = 0.0;
                if (_WufengWaterSimOn > 0.5)
                {
                    float2 wuv = (xz - _WufengWaterSimRect.xy) * _WufengWaterSimRect.zw;
                    if (wuv.x >= 0.0 && wuv.x <= 1.0 && wuv.y >= 0.0 && wuv.y <= 1.0)
                    {
                        float4 ws = SAMPLE_TEXTURE2D(_WufengWaterSimMap, sampler_WufengEcoMap, wuv);
                        ditch = (half)SAMPLE_TEXTURE2D(_WufengDrainMask, sampler_WufengEcoMap, wuv).r;
                        simDepth = ws.r;
                        flowVel = (ws.gb - 0.5) * 8.0;
                        // 多尺度微地形凹凸：高起土坡保持湿土，低洼小坑先积水；排水沟底无需微凸门槛
                        float microH = (WufengWindNoise(xz * 0.42 + 13.1) * 0.55 + WufengWindNoise(xz * 1.45 + 5.7) * 0.30 + WufengWindNoise(xz * 3.8 + 19.3) * 0.15) * (1.0 - (float)ditch);
                        poolDepth = max(0.0, simDepth - microH * 0.015);
                        // 严格限制积水坡度：仅 <12° (N.y > 0.972) 的平坦/低洼处才可积成水洼，山坡绝不出现蓝水镜；排水沟内放宽坡度显示流水
                        half flatMask = max(smoothstep(0.972h, 0.994h, N.y), smoothstep(0.25h, 0.65h, ditch));
                        water = smoothstep(0.0010, 0.0085, poolDepth) * flatMask;
                        wet = max((half)ws.a * 0.85h, smoothstep(0.0002, 0.003, simDepth));
                        rim = smoothstep(0.0028, 0.0004, abs(poolDepth - 0.0018)) * step(0.0002, simDepth) * flatMask;
                    }
                }
                else
                {
                    for (int p = 0; p < (int)_WufengPuddleCount; p++)
                    {
                        float4 pool = _WufengPuddles[p];
                        float away = distance(xz, pool.xy);
                        if (away > pool.z * 2.2) continue;
                        float reach = pool.z * (1.0 + (WufengWindNoise(xz * 1.9 + pool.w) - 0.5) * 0.75 + (WufengWindNoise(xz * 0.8 + pool.w) - 0.5) * 0.6);
                        float q = away / max(reach, 0.05);
                        water = max(water, smoothstep(1.0, 0.955, q) * smoothstep(0.90h, 0.97h, N.y));
                        wet = max(wet, smoothstep(1.55, 1.02, q));
                        rim = max(rim, smoothstep(0.07, 0.0, abs(q - 0.985)));
                    }
                }

                // Stage 1: 初雨细腻微点斑（高频细密雨滴落点，避免粗大斑驳）
                half rainSpot = 0.0h;
                if (_WufengWetness > 0.01 && _WufengWetness < 0.65 && dist < 35.0)
                {
                    float2 spGrid = xz * 14.0;
                    float2 spCell = floor(spGrid);
                    float2 spFrac = frac(spGrid) - 0.5 - (float2(WufengWindHash(spCell + 4.1), WufengWindHash(spCell + 9.2)) - 0.5) * 0.48;
                    float spR = 0.10 + 0.28 * saturate(_WufengWetness * 1.8);
                    float hasSpot = step(lerp(0.88, 0.12, saturate(_WufengWetness * 1.8)), WufengWindHash(spCell));
                    rainSpot = (1.0h - smoothstep(spR * 0.45, spR, length(spFrac))) * hasSpot * (1.0h - smoothstep(18.0h, 35.0h, dist));
                }

                // 湿润与积雪、以及实时脚印与湿靴印
                half snowCover = 0.0h;
                half4 snowTrail = half4(0, 0, 0, 0);
                if (_WufengSnowTrailOn > 0.5)
                {
                    float2 suv = (xz - _WufengSnowTrailRect.xy) * _WufengSnowTrailRect.zw;
                    if (suv.x >= 0.0 && suv.x <= 1.0 && suv.y >= 0.0 && suv.y <= 1.0)
                        snowTrail = SAMPLE_TEXTURE2D(_WufengSnowTrailMap, sampler_WufengEcoMap, suv);
                }
                wet = max(wet, max(max((half)_WufengWetness * 0.55h, rainSpot * 0.32h), snowTrail.b * 0.80h));
                // 铁路路基混凝土/浆砌石排水侧沟：沟沿微亮混凝土边 + 沟底暗青石板
                if (ditch > 0.02h)
                {
                    half ditchWall = smoothstep(0.05h, 0.45h, ditch) * (1.0h - smoothstep(0.55h, 0.92h, ditch));
                    half3 concreteCol = lerp(half3(0.46h, 0.49h, 0.52h), half3(0.30h, 0.33h, 0.36h), smoothstep(0.35h, 0.85h, ditch));
                    concreteCol *= 1.0h + ditchWall * 0.22h;
                    albedo = lerp(albedo, concreteCol, smoothstep(0.04h, 0.40h, ditch) * (1.0h - snowCover * 0.65h));
                }

                // 新海诚雨中质感：小雨克制微润，大雨才深润积水，保留丰富绿青色彩
                half alLuma = dot(albedo, half3(0.2126h, 0.7152h, 0.0722h));
                half3 vividEarth = max(lerp(alLuma.xxx, albedo, 1.18h), 0.0h);
                half depthDarken = saturate(wet * 0.44h + (half)(poolDepth * 10.0));
                albedo = lerp(albedo, vividEarth * half3(0.64h, 0.74h, 0.83h), depthDarken);

                float snowAmt = saturate(_WufengSnowAmount);
                if (snowAmt > 0.005)
                {
                    float sPatch = WufengWindNoise(xz * 0.19 + 3.1) * 0.65 + WufengWindNoise(xz * 0.95 + 11.7) * 0.35;
                    float upSlope = smoothstep(0.40, 0.78, N.y);
                    float thresh = lerp(1.08, 0.14, snowAmt);
                    snowCover = (half)saturate(smoothstep(thresh - 0.15, thresh + 0.14, upSlope + (sPatch - 0.5) * 0.36));
                    snowCover *= (1.0h - water * 0.92h);
                    // 秒速5厘米式 2 阶淡紫蓝雪影 -> 象牙白雪面，脚印为清透冷蓝紫凹陷
                    half indent = snowTrail.r * snowCover;
                    half mound = snowTrail.g * snowCover;
                    half3 snowCol = lerp(half3(0.76h, 0.84h, 0.96h), half3(0.97h, 0.99h, 1.00h), smoothstep(0.32h, 0.68h, (half)sPatch));
                    snowCol = lerp(snowCol, half3(0.50h, 0.61h, 0.84h), indent * 0.88h);
                    snowCol *= 1.0h + mound * 0.14h;
                    albedo = lerp(albedo, snowCol, snowCover * (1.0h - indent * 0.25h));
                }

                // 地表变湿时水膜填平干土微孔，衰减粗糙粒感与起伏
                float wetSmooth = 1.0 - saturate((float)wet) * 0.68;
                if (dist < 140.0) N = WufengUneven(N, xz, (1.0 - smoothstep(40.0, 140.0, dist)) * 0.7 * wetSmooth);
                // crumbled earth near the eye: small humps, lighter on the side toward the sun. Only a gentle change of tone: bending
                // the normal instead would tip whole humps into shade on slopes the sun just grazes, as dark freckles
                float crumb = (1.0 - smoothstep(7.0, 30.0, dist)) * (1.0 - w.a) * (1.0 - water) * wetSmooth;
                if (crumb > 0.001)
                {
                    float2 e = float2(0.045, 0.0);
                    float h0 = WufengWindNoise(xz * 3.3) * 0.050 + WufengWindNoise(xz * 8.7 + 4.0) * 0.016;
                    float hx = WufengWindNoise((xz + e.xy) * 3.3) * 0.050 + WufengWindNoise((xz + e.xy) * 8.7 + 4.0) * 0.016;
                    float hz = WufengWindNoise((xz + e.yx) * 3.3) * 0.050 + WufengWindNoise((xz + e.yx) * 8.7 + 4.0) * 0.016;
                    float tilt = dot(float2(h0 - hx, h0 - hz) / e.x, normalize(_MainLightPosition.xz + 0.001));
                    albedo *= 1.0 + clamp(tilt * 3.0, -1.0, 1.0) * 0.13 * crumb;
                }
                // the same for grain-sized relief, a few centimetres across
                float fine = Resolved(px, 24.0) * (1.0 - w.a) * (1.0 - water) * wetSmooth;
                if (fine > 0.001)
                {
                    float2 e = float2(0.012, 0.0), sunward = normalize(_MainLightPosition.xz + 0.001);
                    float2 q = mx + e.x * sunward;
                    float h0 = WufengWindNoise(mx * 17.0) * 0.012 + WufengWindNoise(mx * 39.0 + 4.0) * 0.006;
                    float h1 = WufengWindNoise(q * 17.0) * 0.012 + WufengWindNoise(q * 39.0 + 4.0) * 0.006;
                    albedo *= 1.0 + clamp((h0 - h1) / e.x * 1.6, -1.0, 1.0) * 0.09 * fine;
                }

                Light sun = GetMainLight(data.shadowCoord);
                sun.shadowAttenuation *= WufengCloudShade(pos);
                half day = saturate(WufengDay(_AnimeStationDay));

                half facing = dot(N, sun.direction);
                half lit = WufengLit(facing, sun.shadowAttenuation) * WufengSunOn(sun.color);
                half3 sunColor = sun.color * half3(1.12h, 1.00h, 0.80h) * 1.10h;
                half3 sky = half3(0.50h, 0.72h, 1.05h) * (0.82h + 0.18h * N.y);
                half3 fill = lerp(SampleSH(N), sky, day);
                half3 color = lerp(albedo * (fill * (0.66h - 0.30h * lit) + sunColor * lit * 0.52h), albedo * WufengDayLight(lit, N, sun.color), day);

                // damp earth is smoother than dust and takes a faint sheen toward the light
                {
                    float3 H = normalize(normalize(_WorldSpaceCameraPos - pos) + sun.direction);
                    half dampSheen = max(damp, wet * 0.85h) * (1.0h - snowCover);
                    color += sun.color * pow(saturate(dot(N, H)), 24.0) * dampSheen * (1.0h - w.a * 0.4h) * 0.065h * lit * day;
                }

                // Stage 3: 只有当蓄水/径流到达一定阈值后才在微沟槽出现顺坡流动水痕
                float flowSpeed = length(flowVel);
                if (flowSpeed > 0.055 && simDepth > 0.0028 && snowCover < 0.35h)
                {
                    float2 fdir = flowVel / max(flowSpeed, 1e-4);
                    float phase0 = frac(_Time.y * 0.85);
                    float phase1 = frac(_Time.y * 0.85 + 0.5);
                    float blend = abs(phase0 * 2.0 - 1.0);
                    float streak0 = WufengWindNoise(xz * 4.4 - fdir * phase0 * 3.4);
                    float streak1 = WufengWindNoise(xz * 4.4 - fdir * phase1 * 3.4);
                    float streak = lerp(streak0, streak1, blend);
                    float flowVis = smoothstep(0.055, 0.32, flowSpeed) * smoothstep(0.0028, 0.0075, simDepth) * (1.0 - water * 0.6);
                    color += half3(0.65h, 0.74h, 0.86h) * smoothstep(0.54, 0.84, streak) * flowVis * 0.16h * (0.45h + 0.55h * day);
                }

                // Stage 4: 言叶之庭式清透水洼（实时平面倒影列车砖墙云霞 + 竖向波纹拉伸 + 暖金日光波光带 + 双圈细脆涟漪）
                if (water > 0.001h)
                {
                    float3 V = normalize(_WorldSpaceCameraPos - pos);
                    float2 ripple = (float2(WufengWindNoise(xz * 3.5 + _Time.y * 0.35 - flowVel * _Time.y * 0.4),
                                            WufengWindNoise(xz * 3.5 + 7.7 - _Time.y * 0.3 - flowVel * _Time.y * 0.4)) - 0.5) * 0.028;

                    half ringHighlight = 0.0h;
                    if (_WufengRainIntensity > 0.03 && dist < 38.0)
                    {
                        float2 rGrid = xz * 2.8;
                        float2 rCell = floor(rGrid);
                        float rnd = WufengWindHash(rCell);
                        float2 rndOff = (float2(WufengWindHash(rCell + 13.7), WufengWindHash(rCell + 29.3)) - 0.5) * 0.52;
                        float2 rFrac = frac(rGrid) - 0.5 - rndOff;
                        float age = frac(_Time.y * 1.65 + rnd * 6.28);
                        float ringDist = length(rFrac) - age * 0.40;
                        // 言叶之庭式双圈细脆同心银白亮丝（外圈主环 + 内圈副环）
                        float outerRing = smoothstep(0.028, 0.004, abs(ringDist));
                        float innerRing = smoothstep(0.022, 0.004, abs(ringDist + 0.065)) * 0.52;
                        float crispRing = (outerRing + innerRing) * (1.0 - age) * step(0.32, rnd);
                        float2 gradDir = normalize(rFrac + 1e-4);
                        ripple += gradDir * crispRing * 0.055 * _WufengRainIntensity * (1.0 - smoothstep(14.0, 38.0, dist));
                        ringHighlight = (half)(crispRing * 0.85 * _WufengRainIntensity * (1.0 - smoothstep(12.0, 32.0, dist)));
                    }

                    float3 waterN = normalize(float3(ripple.x * 1.6, 1.0, ripple.y * 1.6));
                    float ndotv = saturate(dot(waterN, V));
                    float fresnel = 0.06 + 0.94 * pow(1.0 - ndotv, 3.6);
                    float reflWeight = saturate(fresnel * 0.84 + 0.14) * smoothstep(0.0, 0.004, max(poolDepth, 0.002));

                    float3 R = reflect(-V, waterN);
                    R.y = max(R.y, 0.04);
                    float2 sky2 = R.xz / (R.y + 0.22) * 1.7;
                    half cloud = WufengBrush(sky2 + 3.0, 0.58) * (1.0h - saturate((half)_WufengRainIntensity * 0.72h));
                    half3 skyBase = lerp(_WufengAirColor.rgb * 1.15h, half3(0.56h, 0.74h, 0.94h), saturate(R.y * 1.4h));
                    half3 mirror = lerp(skyBase, half3(0.88h, 0.92h, 0.96h), cloud * 0.55h);
                    mirror *= lerp(0.28h, 0.96h, day) * (0.72h + 0.28h * smoothstep(0.1h, 0.8h, sun.shadowAttenuation));

                    // 若平面反射相机启用，采样真实倒影（竖向各向异性波纹拉伸，完美倒映列车、樱花窗、红砖墙与主角）
                    if (_WufengPlanarReflOn > 0.5)
                    {
                        float2 reflUV = saturate(data.normalizedScreenSpaceUV + float2(ripple.x * 0.35, ripple.y * 1.15) * 0.45);
                        half3 planarCol = SAMPLE_TEXTURE2D(_WufengPlanarReflTex, sampler_WufengEcoMap, reflUV).rgb;
                        mirror = lerp(mirror, planarCol, 0.90h);
                    }

                    // 云隙暖金日光波光带（Sun Specular Path）
                    float3 Hw = normalize(sun.direction + V);
                    half sunGlint = pow(saturate(dot(waterN, Hw)), 72.0h) * smoothstep(0.15h, 0.85h, sun.shadowAttenuation) * day;
                    mirror += sun.color * half3(1.10h, 0.95h, 0.76h) * sunGlint * 0.85h;
                    mirror += half3(0.94h, 0.98h, 1.00h) * ringHighlight * 0.30h;

                    half3 underWater = color * lerp(half3(1, 1, 1), half3(0.64h, 0.80h, 0.86h), saturate((half)(poolDepth * 16.0)));
                    color = lerp(underWater, mirror, water * (half)reflWeight);
                }
                color += half3(0.68h, 0.82h, 0.94h) * rim * 0.08h * day;

                // distance turns the land blue and pale, farthest ridges the most
                color = WufengAir(color, dist, unity_FogColor.rgb, day);

                color = lerp(MixFog(color, data.fogCoord), color, day * 0.75h);      // the blue air above already carries the distance
                return half4(color, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Terrain/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Terrain/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Terrain/Lit/DEPTHNORMALS"
    }
    Fallback "Universal Render Pipeline/Terrain/Lit"
}
