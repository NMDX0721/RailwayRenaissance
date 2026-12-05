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
            SAMPLER(sampler_WufengCloudPanorama);
            float _WufengCloudClock;      // added to the time, so a review can look at the sky a moment later
            float _WufengSkyDay;          // 0 night .. 1 day, and 0 high sun .. 1 sunset: both from the atmosphere controller
            float _WufengEvening;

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
                float silver = 0.0, through = 0.0;
                float2 around = normalize(dir.xz + float2(1e-5, 0.0));

                // the clouds: three layers all round the compass, each drifting at its own pace, lit by the scene's sun
                if (y > 0.0 && y < 0.72)
                {
                    float az = atan2(around.y, around.x);
                    float clock = _Time.y + _WufengCloudClock;
                    float drift = clock * _CloudSpeed * 0.06;
                    float2 uv = float2(az / 6.2831853, asin(saturate(y)) / 0.8);
                    // pick the mip from the view angle, not from uv: uv jumps where the compass wraps
                    float lod = max(0.0, log2(max(length(fwidth(dir)) * 1304.0, 1e-4)) - 0.4);

                    float cirrus = SAMPLE_TEXTURE2D_LOD(_WufengCloudLayers, sampler_WufengCloudPanorama, uv + float2(drift * 2.2 / 6.2831853, 0), max(lod - 1.0, 0.0)).r;
                    float bank = SAMPLE_TEXTURE2D_LOD(_WufengCloudLayers, sampler_WufengCloudPanorama, uv + float2(drift * 0.35 / 6.2831853, 0), max(lod - 1.0, 0.0)).g;

                    float noonish = day * (1.0 - evening);
                    float low = evening * day;
                    // toward evening the two ends part: warmer where the light falls, a deeper cool violet where it does not
                    half3 lit = _CloudLitColor.rgb * lerp(half3(1, 1, 1), half3(1.08, 1.00, 0.92), low);
                    half3 back = _CloudShadowColor.rgb * lerp(half3(1, 1, 1), half3(0.93, 1.00, 1.09), noonish)                    // clear cool shadow by day
                                 * lerp(half3(1, 1, 1), half3(0.85, 0.83, 0.98), low);
                    // between shade and light the colour does not run straight from one to the other: by day a quiet grey-blue,
                    // toward evening a rose that neither end has
                    half3 turn = lerp(back, lit, lerp(0.42, 0.34, low)) * lerp(lerp(half3(1, 1, 1), half3(1.05, 0.94, 1.02), low), half3(0.98, 1.01, 1.05), noonish);
                    half3 body = lerp(back, lit, 0.76) * lerp(half3(1, 1, 1), half3(0.995, 1.01, 1.035), noonish);

                    // high cloud keeps the sun longest; it is ice and thin, so the sky always shows through it
                    skyCol = lerp(skyCol, lerp(body, lit, evening * 0.7), saturate(cirrus * _CirrusStrength) * 0.86);
                    sunBlock += cirrus * 0.12;
                    half3 distant = lerp(_HorizonColor.rgb, turn, 0.6);                                          // low contrast
                    skyCol = lerp(skyCol, distant, saturate(bank * _FarCloudStrength) * smoothstep(0.012, 0.035, y));
                    sunBlock += bank * 0.30;

                    // slow shape change: a smooth warp that creeps through the noise, so nothing flickers or jumps
                    float3 p = dir * 11.0 + float3(0.0, clock * 0.012, 0.0);
                    float2 warp = (float2(noise3(p), noise3(p + 17.3)) - 0.5) * float2(0.0022, 0.0060) * _CloudDeform;
                    float2 muv = uv + float2(drift / 6.2831853, 0) + warp;
                    half4 cloud = SAMPLE_TEXTURE2D_LOD(_WufengCloudPanorama, sampler_WufengCloudPanorama, muv, lod);

                    float cover = cloud.a * (1.0 + max(_CloudCoverage - 0.48, 0.0) * 2.0) - max(0.48 - _CloudCoverage, 0.0) * 1.6;
                    cover = 1.0 - pow(saturate(1.0 - cover), max(_CloudDensity, 0.05));
                    if (cover > 0.002)
                    {
                        // where the sun stands as seen from this part of the sky
                        float cloudAz = muv.x * 6.2831853;
                        float2 c = float2(cos(cloudAz), sin(cloudAz));
                        float3 s = float3(sunDir.x * c.y - sunDir.z * c.x, sunDir.y, -(sunDir.x * c.x + sunDir.z * c.y));
                        float3 w = float3(max(s.x, 0), max(-s.x, 0), max(s.y, 0));
                        w *= w;
                        float front = max(s.z, 0) * max(s.z, 0);
                        float behind = max(-s.z, 0) * max(-s.z, 0);
                        float v = dot(cloud.rgb, w) + front * ((cloud.r + cloud.g) * 0.5 + 0.08) + behind * cloud.b * 0.5;
                        v /= max(w.x + w.y + w.z + front + behind, 1e-3);
                        v = saturate(v + (_CloudScatter - 0.5) * (1.0 - v) * 0.6);
                        v = lerp(v, smoothstep(0.16, 0.84, v), low * 0.65);                       // keep the layers apart against a low sun

                        // overlapping steps, so light turns into shade gradually instead of in patches
                        half3 col = lerp(back, turn, smoothstep(0.13, 0.52, v));
                        col = lerp(col, body, smoothstep(0.42, 0.80, v));
                        // by day the crowns are close to neutral white, a touch warm so they never read blue-violet
                        half3 crown = lerp(lit * 0.94, body * 1.04, lerp(0.38 * (1.0 - evening), 0.13, noonish))
                                      * lerp(half3(1, 1, 1), half3(1.022, 1.004, 0.972), noonish);
                        col = lerp(col, crown, smoothstep(0.66, 1.02, v));                         // and below blow-out

                        // distance: a far cloud, or the low foot of a near one, has less contrast and takes the air's colour
                        // middle distance as approved (up to 0.6 in the texture); only the truly far clouds go paler and flatter
                        float aloof = SAMPLE_TEXTURE2D_LOD(_WufengCloudLayers, sampler_WufengCloudPanorama, muv, max(lod - 1.0, 0.0)).b;
                        float farOff = smoothstep(0.62, 0.84, aloof);
                        half3 air = lerp(_MidSkyColor.rgb, _HorizonColor.rgb, 0.65);
                        col = lerp(col, lerp(air, body, lerp(0.30, 0.18, farOff)), aloof * 0.50 + farOff * 0.22 * (1.0 - low * 0.6));
                        col = lerp(col, _HorizonColor.rgb, smoothstep(0.17, 0.02, y) * _CloudHorizonFade * lerp(1.0, 0.65, low));
                        float shown = cover * smoothstep(0.012, 0.035, y);
                        skyCol = lerp(skyCol, col, shown);
                        sunBlock += shown * shown;

                        // light coming round and through the cloud when the sun is behind it. Walk two steps from here toward
                        // the sun: only where little cloud lies that way, and this spot is itself thin enough, does it shine.
                        // The step length and the strength change along the edge, so the lining breaks and varies in width.
                        float toSunDot = dot(dir, sunDir);
                        if (toSunDot > 0.5 && shown > 0.01)
                        {
                            float el = muv.y * 0.8;
                            float2 to = float2((frac(atan2(sunDir.z, sunDir.x) / 6.2831853 - muv.x + 0.5) - 0.5) * 6.2831853 * cos(el),
                                               asin(clamp(sunDir.y, -1.0, 1.0)) - el);
                            float toSun = max(length(to), 1e-4);
                            to /= toSun;
                            float3 anchor = float3(cos(muv.x * 6.2831853), sin(muv.x * 6.2831853), muv.y * 0.8);     // rides with the cloud
                            float broken = noise3(anchor * 34.0);
                            float reach = min(lerp(0.003, 0.020, noise3(anchor * 19.0 + 9.0)), toSun);
                            float2 stepUv = to * reach * float2(1.0 / (6.2831853 * max(cos(el), 0.2)), 1.25);
                            // fine mips only: a coarse one would show its blocks in the lining
                            float a1 = SAMPLE_TEXTURE2D_LOD(_WufengCloudPanorama, sampler_WufengCloudPanorama, muv + stepUv, lod + 0.25).a;
                            float a2 = SAMPLE_TEXTURE2D_LOD(_WufengCloudPanorama, sampler_WufengCloudPanorama, muv + stepUv * 1.8, lod + 0.5).a;
                            float a3 = SAMPLE_TEXTURE2D_LOD(_WufengCloudPanorama, sampler_WufengCloudPanorama, muv + stepUv * 2.9, lod + 0.9).a;
                            float tauHere = -log(max(1.0 - shown, 0.05));
                            float tauSun = -log(max(1.0 - a1, 0.05)) * 0.7 - log(max(1.0 - a2, 0.05)) * 0.55 - log(max(1.0 - a3, 0.05)) * 0.4;
                            float reachesUs = exp(-tauSun * 1.2);
                            float patchy = smoothstep(0.22, 0.66, broken);
                            float underside = lerp(0.25, 1.0, smoothstep(-0.75, 0.15, to.y));          // no glowing line under a base
                            float clear = smoothstep(0.085, 0.15, y);
                            silver = (1.0 - exp(-tauHere * 3.0)) * exp(-tauHere * 0.55) * reachesUs * (0.15 + 0.85 * patchy) * underside * clear;
                            through = shown * exp(-(tauHere * 0.5 + tauSun) * 0.8) * (0.55 + 0.45 * broken) * clear;
                        }
                    }
                }

                // the sun, in separate parts: the disc, the glow of the air round it, light scattered forward through the
                // clouds, and (outside this shader) bloom, which only the small bright disc is left to feed
                {
                    float c = clamp(dot(dir, sunDir), -1.0, 1.0);
                    float T = exp(-sunBlock * _CloudSunBlock);                  // what the clouds let past
                    float up = smoothstep(-0.08, 0.02, sunDir.y);
                    float radius = radians(_SunDiscSize) * 0.5;
                    float disc = 1.0 - smoothstep(radius * 0.88, radius * 1.12, acos(c));
                    float g = _MieG;
                    float mie = pow((1.0 - g) * (1.0 - g) / max(1.0 + g * g - 2.0 * g * c, 1e-4), 1.5);
                    skyCol = lerp(skyCol, _SunColor.rgb, saturate(mie * _MieStrength * (1.0 + evening * 0.7) * lerp(0.30, 1.0, T)) * up);
                    // a low sun warms the air on its own side, most of all near the horizon
                    skyCol = lerp(skyCol, _HorizonColor.rgb * 1.04, evening * day * pow(saturate(c), 3.0) * exp(-max(y, 0.0) * 4.5) * 0.65);
                    skyCol += _SunColor.rgb * up * disc * _SunDiscIntensity * T * T;
                    skyCol += _CloudRimColor.rgb * up * (silver * pow(saturate(c), 5.5) * 2.5 + through * pow(saturate(c), 5.0) * 0.30);
                }

                // three ranges of far hills, each nearer one darker and greener, mist lying in their feet
                if (y < 0.19)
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
                            skyCol = lerp(skyCol, lerp(_HorizonColor.rgb, _CloudLitColor.rgb, 0.7), bank * 0.80 * cover * day);
                        }
                    }
                }

                return half4(skyCol, 1.0);
            }
            ENDHLSL
        }
    }
}
