// Grass, weeds, seed heads and wild flowers planted by WufengGrassField (tools/world_assets/build_wufeng_grass.py).
// Trees, shrubs and the rest stay on AnimeGrass. Matte summer meadow: dark crowded roots, plain green blades, slightly warm
// tips; the only glow is sunlight actually passing through a blade seen against the sun.
// Vertex data: uv0 (per-blade random, root-to-tip), uv1.xy + uv2.x half-width vector (object space), uv2.y across -1..1,
// colour r = petal (0.5 flower heart), g = dryness, b = openness to the sky.
Shader "RailwayRenaissance/AnimeMeadow"
{
    Properties
    {
        _Root("Root", Color) = (0.24, 0.30, 0.15, 1)
        _Leaf("Green", Color) = (0.36, 0.48, 0.21, 1)
        _LeafWarm("Green, warm", Color) = (0.46, 0.52, 0.23, 1)
        _LeafDeep("Green, deep", Color) = (0.24, 0.39, 0.21, 1)
        _LeafTip("Tip", Color) = (0.62, 0.61, 0.30, 1)
        _Straw("Straw", Color) = (0.66, 0.56, 0.36, 1)
        _FadeStart("Fade from", Float) = 62
        _FadeEnd("Fade to", Float) = 80
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "WufengSoil.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Root, _Leaf, _LeafWarm, _LeafDeep, _LeafTip, _Straw;
                float _FadeStart, _FadeEnd;
            CBUFFER_END
            float _AnimeStationDay;

            struct Attributes
            {
                float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float2 side : TEXCOORD1;
                float2 across : TEXCOORD2; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2;
                half4 kind : TEXCOORD3; half3 own : TEXCOORD4; half fog : TEXCOORD5;
            };

            Varyings vert(Attributes i)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(i);
                float3 root = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
                float3 pos = TransformObjectToWorld(i.positionOS.xyz);

                // a blade thinner than about a pixel and a half shimmers: widen it to that, never more than four times
                float3 halfWidth = mul((float3x3)UNITY_MATRIX_M, float3(i.side.x, i.side.y, i.across.x));
                float w = length(halfWidth), grown = 1.0;     // grown: how much of the drawn width is the real blade
                if (w > 1e-6)
                {
                    float pixel = distance(_WorldSpaceCameraPos, pos) * 2.0 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
                    float want = max(w, min(pixel * 0.7, w * 2.5));
                    pos += halfWidth / w * (want - w);
                    grown = w / want;
                }

                // shrink away at the far edge instead of popping
                float keep = 1.0 - smoothstep(_FadeEnd * 0.8, _FadeEnd, distance(_WorldSpaceCameraPos.xz, root.xz));
                pos = root + (pos - root) * float3(1.0, keep, 1.0);

                float h = i.uv.y;
                float gust = WufengGust(pos.xz);
                float give = h * h * saturate((pos.y - root.y) / 0.30);
                float t = WufengWindTime();
                float lean = give * (0.018 + 0.095 * gust);
                float flutter = sin(t * 4.2 + i.uv.x * 6.2832 + pos.x * 2.1) * (0.002 + 0.007 * gust) * give;
                float2 side = float2(-WufengWindDir.y, WufengWindDir.x);
                pos.xz += (WufengWindDir * lean + side * flutter) * keep;
                pos.y -= lean * lean * 2.4 * keep;

                o.positionWS = pos;
                o.positionCS = TransformWorldToHClip(pos);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = i.uv;
                o.kind = i.color;
                o.own = half3(WufengWindHash(root.xz * 3.7), i.across.y, grown);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float2 xz = i.positionWS.xz;
                half h = saturate(i.uv.y), blade = i.uv.x, clump = i.own.x;
                half petal = step(0.75h, i.kind.r), heart = step(0.25h, i.kind.r) * (1.0h - petal);
                half open = saturate(i.kind.b), dry = saturate(i.kind.g);

                // colour drifts over the meadow, then from clump to clump, then from blade to blade
                half3 body = lerp(_Leaf.rgb, _LeafWarm.rgb, smoothstep(0.42, 0.72, WufengWindNoise(xz / 11.0)));
                body = lerp(body, _LeafDeep.rgb, smoothstep(0.45, 0.75, WufengWindNoise(xz / 5.5 + 17.3)) * 0.85h);
                body = lerp(body, _LeafDeep.rgb, smoothstep(0.50h, 1.0h, clump) * 0.6h);
                body = lerp(body, _LeafWarm.rgb, smoothstep(0.45h, 0.0h, clump) * 0.35h);
                // three ages on one clump: young leaves lighter and yellower, mature as is, old ones deeper and a little tawny
                half age = frac(blade * 3.71h + clump * 1.37h);
                body = lerp(body, body * half3(1.16h, 1.18h, 0.94h) + half3(0.02h, 0.03h, 0.0h), smoothstep(0.66h, 0.95h, age) * 0.55h);
                body = lerp(body, lerp(body * 0.86h, _Straw.rgb, 0.22h), smoothstep(0.22h, 0.0h, age) * 0.5h);
                body *= 0.93h + 0.28h * blade;

                half3 rootColor = _Root.rgb * 1.25h + half3(0.02h, 0.03h, 0.01h);       // dark at the foot, never black
                half3 albedo = lerp(rootColor, body, smoothstep(0.02h, 0.45h, h));
                albedo = lerp(albedo, _LeafTip.rgb, smoothstep(0.62h, 1.0h, h) * (0.20h + 0.55h * frac(blade * 7.3h)));
                // drought: grey-olive below, straw above
                half3 straw = _Straw.rgb * (0.80h + 0.32h * blade);
                albedo = lerp(albedo, lerp(lerp(rootColor, straw, 0.35h), straw, smoothstep(0.1h, 0.6h, h)), saturate(dry * 1.15h));
                // midrib, and the two halves of the folded blade a shade apart
                half across = i.own.y;
                albedo *= 1.0h + 0.09h * (1.0h - saturate(abs(across) * 3.0h)) * (1.0h - dry) - 0.05h * saturate(across);

                // far off, tips and straw read as bright specks: let them sink back into the clump's own green
                float dist = distance(_WorldSpaceCameraPos, i.positionWS);
                half far = smoothstep(9.0, 34.0, dist);
                albedo = lerp(albedo, lerp(body, rootColor, 0.25h), far * lerp(0.75h, 0.5h, dry));
                albedo *= lerp(0.84h, 1.0h, saturate(i.own.z));             // a widened blade must not add light

                // the crowded inside of a clump sees little sky: cooler and darker there
                half occl = saturate(open * lerp(0.80h, 1.0h, h));
                albedo *= lerp(half3(0.70h, 0.74h, 0.75h), half3(1.0h, 1.0h, 1.0h), occl);

                // flowers: drifts of white, yellow or blue
                half hue = WufengWindNoise(float2(xz.x * 0.17 + 4.0, xz.y * 0.17));
                half3 bloom = half3(0.90h, 0.88h, 0.81h);
                bloom = lerp(bloom, half3(0.88h, 0.66h, 0.10h), step(0.56h, hue));
                bloom = lerp(bloom, half3(0.22h, 0.34h, 0.78h), step(hue, 0.36h));
                albedo = lerp(albedo, bloom * (0.90h + 0.18h * blade), petal);
                albedo = lerp(albedo, half3(0.80h, 0.46h, 0.04h), heart);
                half solid = saturate(petal + heart);

                half3 face = SafeNormalize(front ? i.normalWS : -i.normalWS);
                half3 N = SafeNormalize(lerp(half3(0, 1, 0), face, 0.32h));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                sun.shadowAttenuation *= WufengCloudShade(i.positionWS);
                half day = saturate(WufengDay(_AnimeStationDay));
                half lit = WufengLit(dot(N, sun.direction), sun.shadowAttenuation) * WufengSunOn(sun.color);
                half3 sunColor = sun.color * half3(1.12h, 1.00h, 0.80h);
                half3 sky = half3(0.50h, 0.72h, 1.05h) * (0.82h + 0.18h * N.y);
                half3 fill = lerp(SampleSH(N), sky, day);
                half3 color = lerp(albedo * (fill * (0.66h - 0.30h * lit) + sunColor * lit * 0.55h),
                                   albedo * WufengDayLight(lit, N, sun.color), day);

                // light through the blade when it stands against the sun: warm yellow-green, only where the sun reaches
                half3 V = SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
                // light through a blade seen against the sun. A blade drawn wider than it really is (to stay visible) glows far less:
                // those thin, bright slivers are what shimmers when the camera moves a fraction of a pixel (measured in r04_flicker*)
                half realBlade = saturate(i.own.z);
                half through = pow(saturate(dot(V, -sun.direction) * 0.85h + 0.15h), 2.5h) * lerp(0.10h, 1.0h, realBlade * realBlade);
                half reach = smoothstep(0.15h, 0.85h, sun.shadowAttenuation) * WufengSunOn(sun.color);
                color += albedo * sunColor * half3(1.35h, 1.10h, 0.30h) * through * smoothstep(0.15h, 0.85h, h) * open * reach
                         * lerp(0.90h, 0.35h, solid) * (1.0h - 0.8h * far) * (0.40h + 0.60h * saturate(i.own.z));   // a blade drawn wider than it is gets less glow: that is what flickers

                color = WufengAir(color, dist, unity_FogColor.rgb, day);
                color = MixFog(color, i.fog);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
