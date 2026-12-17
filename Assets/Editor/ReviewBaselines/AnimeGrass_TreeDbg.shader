// The modelled ground cover that WufengGrassField plants (tools/world_assets/build_wufeng_vegetation.py): grass, weeds,
// seed heads, straw, flowers, pebbles, shrubs and trees, bending in the shared wind; leaf clumps are painted in broad
// warm-light / cool-shade tones from their own rounded normals.
// Vertex data: uv.x per-blade random, uv.y root-to-tip, colour r = petal (0.5 flower heart, 0.15 clumped leaves, 0.11 their core),
// g = dryness (bark lightness on wood), b = stone (0.5 wood), a = 0 soil.
Shader "RailwayRenaissance/Review/AnimeGrass_TreeDbg"
{
    Properties
    {
        _Leaf("Green", Color) = (0.40, 0.57, 0.22, 1)
        _LeafWarm("Green, warm", Color) = (0.46, 0.63, 0.27, 1)
        _LeafDeep("Green, deep", Color) = (0.26, 0.45, 0.22, 1)
        _LeafTip("Tip light", Color) = (0.66, 0.83, 0.40, 1)
        _Straw("Straw", Color) = (0.72, 0.60, 0.35, 1)
        _Petal("Petal", Color) = (0.96, 0.95, 0.90, 1)
        _Heart("Flower heart", Color) = (0.95, 0.72, 0.16, 1)
        _Gravel("Small stones", Color) = (0.56, 0.54, 0.55, 1)
        _FadeStart("Fade from", Float) = 62
        _FadeEnd("Fade to", Float) = 80
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Assets/Resources/Shaders/WufengSoil.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Leaf, _LeafWarm, _LeafDeep, _LeafTip, _Straw, _Petal, _Heart, _Gravel;
            float _FadeStart, _FadeEnd;
        CBUFFER_END
        float _AnimeStationDay;
        float _Reach;               // set per draw by WufengGroundScatter

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; half4 kind : TEXCOORD3; half2 own : TEXCOORD4; half fog : TEXCOORD5; };

        Varyings vert(Attributes i)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(i);
            float3 root = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
            float3 pos = TransformObjectToWorld(i.positionOS.xyz);

            // shrink away at the far edge instead of popping
            // small things go first; shrubs, rocks and mounds (instances set _Reach) stay much farther
            float3 scale = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), 0);
            float reachOut = _Reach > 0.5 ? _Reach : _FadeEnd;
            float keep = 1.0 - smoothstep(reachOut * 0.8, reachOut, distance(_WorldSpaceCameraPos.xz, root.xz));
            pos = root + (pos - root) * float3(1.0, keep, 1.0);

            // taller growth moves more; low mats hardly stir, pebbles not at all
            float h = i.uv.y;
            float gust = WufengGust(pos.xz);
            float reach = saturate((pos.y - root.y) / 0.30);
            float give = h * h * reach * (1.0 - step(0.25, i.color.b)) * step(0.5, i.color.a);      // wood and stone stand still
            float t = WufengWindTime();
            float lean = give * (0.018 + 0.095 * gust);
            float flutter = sin(t * 5.5 + i.uv.x * 6.2832 + pos.x * 2.1) * (0.004 + 0.012 * gust) * give;
            float2 side = float2(-WufengWindDir.y, WufengWindDir.x);
            pos.xz += (WufengWindDir * lean + side * flutter) * keep;
            pos.y -= lean * lean * 2.4 * keep;

            o.positionWS = pos;
            o.positionCS = TransformWorldToHClip(pos);
            o.normalWS = TransformObjectToWorldNormal(i.normalOS);
            o.uv = i.uv;
            o.kind = i.color;
            o.own = half2(WufengWindHash(root.xz * 3.7), gust);
            o.fog = ComputeFogFactor(o.positionCS.z);
            return o;
        }

ENDHLSL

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


            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float2 xz = i.positionWS.xz;
                half h = i.uv.y, blade = i.uv.x, clump = i.own.x;

                // colour drifts over the meadow, differs from clump to clump and again from blade to blade
                half3 base = lerp(_Leaf.rgb, _LeafWarm.rgb, smoothstep(0.40, 0.68, WufengWindNoise(xz / 13.0)));
                base = lerp(base, _LeafDeep.rgb, smoothstep(0.45, 0.75, WufengWindNoise(xz / 7.0 + 17.3)) * 0.85h);
                base = lerp(base, _LeafDeep.rgb, smoothstep(0.55h, 1.0h, clump) * 0.5h);
                base *= 0.84h + 0.32h * blade;

                half3 albedo = lerp(base, _LeafTip.rgb, smoothstep(0.45h, 1.0h, h) * (0.10h + 0.50h * frac(blade * 7.3h)));
                albedo = lerp(albedo, _Straw.rgb * (0.80h + 0.35h * blade), saturate(i.kind.g * 1.15h));
                albedo *= lerp(0.62h, 1.12h, pow(saturate(h), 0.6h));      // the crowded root sees little sky

                half petal = step(0.75h, i.kind.r), heart = step(0.25h, i.kind.r) * (1.0h - petal);
                // most flowers white, some drifts yellow or violet
                half hue = WufengWindNoise(float2(xz.x * 0.17 + 4.0, xz.y * 0.17));
                half3 bloom = lerp(_Petal.rgb, half3(0.98h, 0.80h, 0.12h), step(0.56h, hue));
                bloom = lerp(bloom, half3(0.66h, 0.46h, 0.90h), step(hue, 0.34h));
                albedo = lerp(albedo, bloom, petal);
                albedo = lerp(albedo, _Heart.rgb, heart);
                half fallen = step(0.30h, i.kind.r) * (1.0h - step(0.40h, i.kind.r));
                albedo = lerp(albedo, lerp(half3(0.62h, 0.30h, 0.13h), half3(0.86h, 0.62h, 0.28h), frac(blade * 5.7h)), fallen);
                half stone = step(0.75h, i.kind.b), wood = step(0.25h, i.kind.b) * (1.0h - stone), soil = 1.0h - step(0.5h, i.kind.a);
                albedo = lerp(albedo, _Gravel.rgb * (0.72h + 0.55h * blade) * (0.85h + 0.30h * WufengWindNoise(xz * 7.0 + i.positionWS.y * 5.0)), stone);
                half3 bark = lerp(half3(0.40h, 0.30h, 0.23h), half3(0.72h, 0.60h, 0.44h), saturate(i.kind.g));
                half streak = WufengWindNoise(float2((xz.x - xz.y) * 19.0, i.positionWS.y * 2.2));          // long upright furrows
                albedo = lerp(albedo, bark * (0.82h + 0.36h * smoothstep(0.30h, 0.70h, streak)), wood);
                albedo = lerp(albedo, WufengSoil(xz) * (0.88h + 0.30h * blade), soil);

                half solid = saturate(stone + wood + soil);
                half3 face = SafeNormalize(front || solid > 0.5h ? i.normalWS : -i.normalWS);
                half3 N = SafeNormalize(lerp(half3(0, 1, 0), face, solid > 0.5h ? 1.0h : 0.45h));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                sun.shadowAttenuation *= WufengCloudShade(i.positionWS);
                half day = saturate(WufengDay(_AnimeStationDay));
                half lit = WufengLit(dot(N, sun.direction), sun.shadowAttenuation) * WufengSunOn(sun.color);
                half3 sunColor = sun.color * half3(1.12h, 1.00h, 0.80h) * 1.10h;
                half3 sky = half3(0.50h, 0.72h, 1.05h) * (0.82h + 0.18h * N.y);
                half3 fill = lerp(SampleSH(N), sky, day);
                half3 color = lerp(albedo * (fill * (0.66h - 0.30h * lit) + sunColor * lit * 0.52h), albedo * WufengDayLight(lit, N, sun.color), day);

                // sun through the blade, and the pale ripple that runs over a field when a gust crosses it
                half3 V = SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
                half through = pow(saturate(dot(V, -sun.direction)), 3.0h);
                color += albedo * sunColor * (through * 0.35h + i.own.y * 0.08h) * h * lit * (1.0h - solid);

                // clumped leaves: broad painted light and shade by the shape of the whole clump, warm above, blue-green below
                half foliage = step(0.08h, i.kind.r) * (1.0h - step(0.25h, i.kind.r)) * (1.0h - solid);
                if (foliage > 0.5h)
                {
                    half3 puff = SafeNormalize(i.normalWS);
                    half facing = dot(puff, sun.direction);
                    half patchy = WufengWindNoise(xz * 2.3 + i.positionWS.y * 3.1) - 0.5h;
                    half step1 = smoothstep(-0.28h, 0.30h, facing + patchy * 0.45h);
                    half step2 = smoothstep(0.42h, 0.82h, facing + patchy * 0.40h);
                    half3 tint = lerp(half3(0.88h, 0.98h, 1.04h), half3(1.14h, 1.04h, 0.78h), WufengWindNoise(float2(clump * 9.0h, 3.7h)));
                    half3 shade = half3(0.045h, 0.15h, 0.21h), body = half3(0.26h, 0.50h, 0.20h), crest = half3(0.62h, 0.77h, 0.25h);
                    // the sun's direction means nothing once it is out (URP then hands over another one): settle on even light
                    half sunOn = WufengSunOn(sun.color);
                    step1 = lerp(0.35h, step1, sunOn);
                    step2 *= sunOn;
                    half shadow = lerp(1.0h, smoothstep(0.15h, 0.85h, sun.shadowAttenuation), sunOn);
                    half3 leafy = lerp(shade, body, step1 * lerp(0.45h, 1.0h, shadow));
                    leafy = lerp(leafy, crest, step2 * shadow);
                    leafy *= tint * (0.84h + 0.32h * blade) * lerp(0.90h, 1.0h, step(0.13h, i.kind.r));
                    half3 light = lerp(SampleSH(puff) + sun.color * 0.55h, lerp(half3(1.0h, 1.0h, 1.02h), WufengSunLight(sun.color) * 0.96h, step1 * shadow), day);
                    half rim = pow(saturate(1.0h - abs(dot(V, puff))), 3.0h) * saturate(dot(-V, sun.direction) + 0.4h);
                    color = leafy * light + crest * sun.color * rim * 0.30h * shadow * sunOn;
                }

                // rock painted like a background plate: warm grey in sun, blue-grey in shade, weathered streaks and patchy moss
                if (stone > 0.5h)
                {
                    half grain = WufengWindNoise(float2(xz.x + xz.y * 0.4, i.positionWS.y * 3.0) * 2.6);
                    half speck = WufengWindNoise(xz * 17.0 + i.positionWS.y * 13.0);
                    half facing = dot(face, sun.direction) + (grain - 0.5h) * 0.5h;
                    half3 rock = half3(0.52h, 0.50h, 0.48h);
                    rock *= (0.84h + 0.30h * grain) * (0.93h + 0.14h * speck) * (0.92h + 0.16h * blade);
                    half moss = smoothstep(0.62h, 0.72h, face.y * 0.65h + WufengWindNoise(xz * 4.7) * 0.5h + speck * 0.12h - 0.12h)
                                * step(0.5h, _Reach);      // the grass field's little stones stay bare
                    rock = lerp(rock, rock * half3(0.72h, 0.98h, 0.42h), moss * 0.8h);
                    if (_Reach > 0.5)                       // the larger stones: pale lichen, dark seams, earth splashed up their foot
                    {
                        float2 skin = float2(xz.x + i.positionWS.y * 0.7, xz.y - i.positionWS.y * 0.5);
                        float seen = saturate(1.7 - max(fwidth(skin.x), fwidth(skin.y)) * 22.0);
                        half lichen = smoothstep(0.62h, 0.72h, WufengWindNoise(skin * 6.3 + 17.0) * 0.7h + WufengWindNoise(skin * 19.0) * 0.3h);
                        half seam = (1.0h - smoothstep(0.008h, 0.03h, abs(WufengWindNoise(skin * 3.4 + 51.0) - 0.5h))) * smoothstep(0.5h, 0.7h, WufengWindNoise(skin * 2.1 + 7.0));
                        rock = lerp(rock, half3(0.68h, 0.68h, 0.56h), lichen * (1.0h - moss) * 0.55h * seen);
                        rock *= 1.0h - seam * 0.20h * seen;
                        half foot = smoothstep(0.35h, -0.15h, face.y);          // the sides that turn down to the ground
                        rock = lerp(rock, WufengSoil(xz) * 0.85h, foot * 0.55h);
                    }
                    color = rock * lerp(SampleSH(face) + sun.color * 0.55h, WufengDayLight(WufengLit(facing, sun.shadowAttenuation) * WufengSunOn(sun.color), face, sun.color), day);
                }

                // the same blue distance as the land
                color = WufengAir(color, distance(_WorldSpaceCameraPos, i.positionWS), unity_FogColor.rgb, day);

                color = MixFog(color, i.fog);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull Off
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex shadowVert
            #pragma fragment shadowFrag
            #pragma multi_compile_instancing

            float3 _LightDirection;

            float _TreeShadowDbg;   // 0 all, 1 no leaf, 2 no core fill, 3 no wood, 4 leaf+fill off, 5 only wood
            struct SV { float4 pos : SV_POSITION; half4 kind : TEXCOORD0; };
            SV shadowVert(Attributes i)
            {
                Varyings o = vert(i);
                float4 clip = TransformWorldToHClip(o.positionWS + _LightDirection * 0.02);
                #if UNITY_REVERSED_Z
                clip.z = min(clip.z, UNITY_NEAR_CLIP_VALUE);
                #else
                clip.z = max(clip.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                SV r; r.pos = clip; r.kind = i.color; return r;
            }

            half4 shadowFrag(SV i) : SV_Target
            {
                half r = i.kind.r, b = i.kind.b;
                bool wood = b > 0.25 && b < 0.75;
                bool core = !wood && r > 0.08 && r < 0.13;
                bool leaf = !wood && r >= 0.13 && r < 0.25;
                int m = (int)(_TreeShadowDbg + 0.5);
                if (m == 1 && leaf) discard;
                if (m == 2 && core) discard;
                if (m == 3 && wood) discard;
                if (m == 4 && (leaf || core)) discard;
                if (m == 5 && !wood) discard;
                return 0;
            }
            ENDHLSL
        }
    }
}
