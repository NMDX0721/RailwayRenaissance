// The ground under the anime look: bare earth, rock and track gravel, with the same soft step from shade into sun as
// AnimeStation and a blue haze that deepens with distance. Greenery is not painted here: it is modelled and planted on top
// (WufengGrassField and the tree models). Draws Unity terrain (up to four layers: meadow soil, hill soil, rock, gravel);
// WufengAnimeLandscape lays it over the corridor terrain at run time.
Shader "Hidden/GroundPerf/flat"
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
            #include "WufengSoil_round1.hlsl"
            float _AnimeStationDay;     // 1 in full daylight, 0 at night; set by WufengAnimeInterior
            float4 _WufengPuddles[24];  // x, z, radius, seed; set by WufengSite
            float _WufengPuddleCount;

            float Hash(float2 p) { p = frac(p * float2(0.3183099, 0.3678794) + 0.1); p *= 17.0; return frac(p.x * p.y * (p.x + p.y)); }
            float Noise(float2 x)
            {
                float2 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            // brush-edged patch: flat inside and out, with a short soft border
            half Patch(float2 p, float level) { return smoothstep(level - 0.035, level + 0.035, Noise(p) * 0.72 + Noise(p * 3.7 + 9.1) * 0.28); }

            half4 frag(Varyings IN) : SV_Target
            {
                return half4(0.5h, 0.4h, 0.3h, 1.0h);       // the cost of drawing the terrain with no material at all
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

                half3 soil = WufengSoil(xz);

                // hill soil is redder, mottled where rain has washed it
                float wash = WufengBrush(float2(xz.x / 6.0 + pos.y * 0.22, xz.y / 6.0 - pos.y * 0.14), 0.58);
                half3 hill = lerp(_SlopeEarth.rgb, WufengEarthDry, wash * 0.45h);
                hill = lerp(hill, soil, Patch(xz / 27.0 + 4.7, 0.60));

                float strata = Noise(float2(pos.y * 0.75 + Noise(xz / 8.0) * 2.6, 0.5));
                // earth lies over the cutting; bare stone shows where it has slid off, more of it where the face is steep
                half bare = Patch(xz / 7.0 + pos.y * 0.13, 0.60) * smoothstep(0.92h, 0.68h, N.y);
                half3 stone = lerp(_Stonework.rgb, _StoneworkDeep.rgb, smoothstep(0.50, 0.60, strata) * 0.7h);
                half3 rock = lerp(hill, stone, bare);

                half3 gravel = _Gravel.rgb * (0.92h + 0.16h * Patch(xz / 2.3, 0.55));

                half3 albedo = soil * w.r + hill * w.g + rock * w.b + gravel * w.a;

                // fine cracks in the trodden earth near the eye
                half close = (1.0h - smoothstep(9.0h, 28.0h, dist)) * (1.0h - w.a);
                if (close > 0.001h && N.y > 0.55h)
                {
                    float2 p = xz * 2.6;
                    float edge = WufengCrack(p), soft = max(fwidth(p.x), fwidth(p.y)) * 0.8;
                    half dried = WufengSoft(xz / 3.1 + 12.0, 0.70, 0.08);          // only here and there, where mud has dried out
                    half seam = (1.0h - smoothstep(0.006, 0.022 + soft, edge)) * dried;
                    half lip = (1.0h - smoothstep(0.05, 0.16 + soft, edge)) * dried - seam;
                    albedo *= 1.0h - seam * 0.20h * close + saturate(lip) * 0.08h * close;
                }

                // grit: small stones sunk in the earth, each with a lit side and a thrown shadow
                if (close > 0.001h && N.y > 0.55h)
                {
                    float2 sunward = normalize(_MainLightPosition.xz + 0.001);
                    for (int layer = 0; layer < 2; layer++)
                    {
                        float grid = layer == 0 ? 11.0 : 26.0;
                        float2 p = xz * grid + layer * 17.3, cell = floor(p);
                        float have = WufengWindHash(cell + 5.1);
                        if (have > (layer == 0 ? 0.13 : 0.30)) continue;
                        float2 centre = cell + 0.3 + 0.4 * float2(WufengWindHash(cell), WufengWindHash(cell + 71.7));
                        float size = WufengWindHash(cell + 23.9);
                        size = 0.06 + 0.19 * size * size;                                      // many small, few large
                        size *= 0.70 + 0.65 * WufengWindNoise((p - centre) * 7.0 + cell);     // chipped outline
                        float2 d = p - centre;
                        float soft = max(fwidth(p.x), fwidth(p.y)) + 0.02;
                        float2 shape = float2(1.0, 0.72 + 0.5 * have);
                        half stoneIn = 1.0h - smoothstep(size - soft, size + soft, length(d * shape));
                        half cast = (1.0h - smoothstep(size - soft, size + soft, length((d + sunward * size * 0.75) * shape))) * (1.0h - stoneIn);
                        half side = saturate(dot(d, sunward) / size * 0.5h + 0.55h);
                        half pick = WufengWindHash(cell + 3.3);
                        half3 tone = pick > 0.72h ? half3(0.56h, 0.54h, 0.52h) : albedo * (0.80h + 0.85h * pick);   // crumbs of earth, a few grey stones
                        half fade = close * saturate(1.0h - soft * 1.6h);
                        albedo = lerp(albedo, tone * (0.64h + 0.46h * side), stoneIn * fade * 0.85h);
                        albedo *= 1.0h - cast * 0.34h * fade;
                    }
                }

                // plant cover: one density field from broad to fine, so soil passes through thin dry grass into green and the edge
                // breaks into tufts. Faint near the eye, where the grass is modelled; it carries the colour farther out.
                half open = (1.0h - w.a) * smoothstep(0.50h, 0.76h, N.y) * (1.0h - 0.20h * w.b);
                if (open > 0.001h)
                {
                    float px = max(fwidth(xz.x), fwidth(xz.y));               // metres to a pixel: finer detail than that fades out
                    half broad = WufengWindNoise(xz / 23.0 + 11.0) * 0.55 + WufengWindNoise(xz / 7.3 + 29.0) * 0.45;
                    half clumps = lerp(0.5h, WufengWindNoise(xz / 1.7 + 5.0), saturate(1.6 - px * 1.2));
                    half tuft = lerp(0.5h, WufengWindNoise(xz * 2.7 + 17.0), saturate(1.4 - px * 4.0));
                    half away = smoothstep(14.0, 75.0, dist);
                    // the finest breakup belongs to the distance; near the eye it would show as dark freckles on the soil
                    half density = (broad - 0.5h) * 2.4h + 0.55h + (clumps - 0.5h) * 0.9h + (tuft - 0.5h) * lerp(0.15h, 0.75h, away);
                    half thin = smoothstep(0.05h, 0.70h, density), thick = smoothstep(0.45h, 1.05h, density);
                    half3 straw = lerp(half3(0.36h, 0.32h, 0.15h), half3(0.50h, 0.45h, 0.20h), WufengWindNoise(xz / 4.1 + 7.0));
                    half hue = smoothstep(0.30h, 0.70h, WufengWindNoise(xz / 13.0 + 53.0) * 0.6 + WufengWindNoise(xz / 3.1 + 2.0) * 0.4);
                    half3 green = lerp(half3(0.19h, 0.32h, 0.15h), half3(0.40h, 0.51h, 0.17h), hue) * (0.93h + 0.14h * tuft);
                    albedo = lerp(albedo, straw, thin * lerp(0.16h, 0.78h, away) * open);
                    albedo = lerp(albedo, green, thick * lerp(0.10h, 0.90h, away) * open);
                }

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

                // standing water and the dark wet earth around it
                half water = 0.0h, wet = 0.0h, rim = 0.0h;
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
                albedo *= lerp(half3(1, 1, 1), half3(0.56h, 0.55h, 0.62h), wet);

                N = WufengUneven(N, xz, (1.0 - smoothstep(40.0, 140.0, dist)) * 0.7);
                // crumbled earth near the eye: small humps, lighter on the side toward the sun. Only a gentle change of tone: bending
                // the normal instead would tip whole humps into shade on slopes the sun just grazes, as dark freckles
                float crumb = (1.0 - smoothstep(7.0, 30.0, dist)) * (1.0 - w.a) * (1.0 - water);
                if (crumb > 0.001)
                {
                    float2 e = float2(0.045, 0.0);
                    float h0 = WufengWindNoise(xz * 3.3) * 0.050 + WufengWindNoise(xz * 8.7 + 4.0) * 0.016;
                    float hx = WufengWindNoise((xz + e.xy) * 3.3) * 0.050 + WufengWindNoise((xz + e.xy) * 8.7 + 4.0) * 0.016;
                    float hz = WufengWindNoise((xz + e.yx) * 3.3) * 0.050 + WufengWindNoise((xz + e.yx) * 8.7 + 4.0) * 0.016;
                    float tilt = dot(float2(h0 - hx, h0 - hz) / e.x, normalize(_MainLightPosition.xz + 0.001));
                    albedo *= 1.0 + clamp(tilt * 3.0, -1.0, 1.0) * 0.13 * crumb;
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

                // the sky and its clouds lie in the water
                if (water > 0.001h)
                {
                    float3 V = normalize(_WorldSpaceCameraPos - pos);
                    float2 ripple = (float2(WufengWindNoise(xz * 3.1 + _Time.y * 0.35), WufengWindNoise(xz * 3.1 + 7.7 - _Time.y * 0.3)) - 0.5) * 0.035;
                    float3 R = normalize(float3(-V.x + ripple.x, max(V.y, 0.04), -V.z + ripple.y));
                    float2 sky2 = R.xz / (R.y + 0.22) * 1.7;
                    half cloud = WufengBrush(sky2 + 3.0, 0.58);
                    half3 mirror = lerp(half3(0.70h, 0.83h, 0.97h), half3(0.20h, 0.43h, 0.84h), saturate(R.y * 1.5h));
                    mirror = lerp(mirror, half3(0.97h, 0.97h, 1.0h), cloud * 0.9h);
                    mirror = lerp(half3(0.13h, 0.13h, 0.15h), mirror * (0.62h + 0.38h * smoothstep(0.1h, 0.8h, sun.shadowAttenuation)), 0.86h);
                    mirror *= lerp(0.18h, 1.0h, day);
                    color = lerp(color, mirror, water);
                }
                color += half3(0.75h, 0.82h, 0.95h) * rim * 0.22h * day * (0.4h + 0.6h * lit);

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
