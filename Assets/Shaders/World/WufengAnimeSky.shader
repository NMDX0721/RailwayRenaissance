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
        _CloudSpeed ("Cloud Drift Speed", Float) = 0.015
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
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fbm5(float2 p)
            {
                float v = 0.0;
                float amp = 0.52;
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                for (int i = 0; i < 5; i++)
                {
                    v += amp * vnoise(p);
                    p = mul(rot, p) * 2.04 + float2(17.1, 31.7);
                    amp *= 0.50;
                }
                return v;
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
                skyCol = lerp(skyCol, _ZenithColor.rgb, smoothstep(0.18, 0.82, hMask));
                if (y < 0.0)
                    skyCol = lerp(_HorizonColor.rgb, _GroundColor.rgb, saturate(-y * 3.5));

                // Sun disc & wide Shinkai atmospheric scattering halo
                float sunDot = saturate(dot(dir, sunDir));
                float sunHalo = pow(sunDot, 7.0) * 0.34 + pow(sunDot, 42.0) * 0.45;
                float sunDisc = smoothstep(0.9985, 0.9996, sunDot);
                skyCol += _SunColor.rgb * (sunHalo + sunDisc * 2.4);

                // Cel-painted towering cumulus & high cirrus streaks above horizon
                if (y > -0.02)
                {
                    float proj = 1.0 / max(y + 0.16, 0.08);
                    float2 cloudUV = dir.xz * proj * 0.65 + float2(_Time.y * _CloudSpeed, _Time.y * _CloudSpeed * 0.35);

                    // Domain warp for organic billowing cumulus silhouettes
                    float warp = fbm5(cloudUV * 0.65 + 4.2);
                    float2 warpedUV = cloudUV + float2(warp, warp * 0.7) * 0.48;
                    float baseNoise = fbm5(warpedUV * 1.15);
                    float billow = fbm5(warpedUV * 2.45 + float2(2.7, -1.9));
                    float density = baseNoise * 0.72 + billow * 0.28;

                    // Horizon fade & coverage threshold with crisp painted edge
                    float horizFade = smoothstep(-0.01, 0.14, y);
                    float thresh = lerp(0.72, 0.36, _CloudCoverage);
                    float cloudMask = smoothstep(thresh, thresh + 0.075, density) * horizFade;

                    // Directional sunlit cloud top vs cool shadow underside
                    float2 sunOff = normalize(sunDir.xz + float2(0.0001, 0.0001)) * 0.16;
                    float sunSample = fbm5((warpedUV + sunOff) * 1.15) * 0.72 + fbm5((warpedUV + sunOff) * 2.45 + float2(2.7, -1.9)) * 0.28;
                    float heightFactor = smoothstep(thresh, thresh + 0.24, density);
                    float selfShadow = saturate(0.55 + (density - sunSample) * 3.8 + heightFactor * 0.45);
                    float litStep = smoothstep(0.32, 0.68, selfShadow);

                    half3 cloudCol = lerp(_CloudShadowColor.rgb, _CloudLitColor.rgb, litStep);

                    // Crisp backlit rim along sun-facing cloud edges
                    float edgeRim = smoothstep(thresh + 0.14, thresh, density) * cloudMask * pow(sunDot, 3.0);
                    cloudCol += _CloudRimColor.rgb * edgeRim * 0.75;

                    // High-altitude wispy cirrus streaks
                    float2 cirrusUV = dir.xz * proj * 1.6 + float2(_Time.y * _CloudSpeed * 0.5, 0.0);
                    cirrusUV.x *= 0.22;
                    float cirrus = smoothstep(0.62, 0.78, fbm5(cirrusUV * 2.2)) * smoothstep(0.12, 0.45, y) * 0.28;

                    skyCol = lerp(skyCol, _CloudLitColor.rgb, cirrus);
                    skyCol = lerp(skyCol, cloudCol, cloudMask);
                }

                return half4(skyCol, 1.0);
            }
            ENDHLSL
        }
    }
}
