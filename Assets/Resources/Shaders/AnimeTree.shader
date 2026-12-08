// 生态乔木（tools/world_assets/build_wufeng_camphor.py）：独立于 AnimeGrass，没有实心叶团填充体，也没有固定的青黑涂色。
// 叶：偏橄榄的成熟绿；受光面向暖，真逆光时透出暖黄绿；冠内深处偏冷偏暗但有下限（不出现大面积青黑平涂）。
// 木：灰褐树皮，纹理沿枝条方向（uv0.x=绕周长的米数，uv1.y=沿枝弧长米数），背阴下部与根上有苔藓（uv1.x）。
// 顶点：叶 uv0=(叶随机数, 高度)  uv1=(冠内深度 0 外缘..1 深处, 沿叶长)
//       木 uv0=(周长方向米数, 高度)  uv1=(苔藓量, 沿枝弧长米)
//       color=(种类 0.05 木 / 0.20 叶, 枯黄或树皮浅深, 色调偏移, 1)
Shader "RailwayRenaissance/AnimeTree"
{
    Properties
    {
        _Leaf("Leaf, mature", Color) = (0.44, 0.62, 0.22, 1)
        _LeafWarm("Leaf, young", Color) = (0.66, 0.74, 0.28, 1)
        _LeafDeep("Leaf, deep", Color) = (0.17, 0.33, 0.21, 1)
        _Dry("Dry leaf", Color) = (0.58, 0.42, 0.19, 1)
        _Bark("Bark", Color) = (0.27, 0.22, 0.19, 1)
        _BarkLight("Bark, light", Color) = (0.50, 0.44, 0.36, 1)
        _Moss("Moss", Color) = (0.28, 0.40, 0.16, 1)
        _OccFloor("Inner occlusion floor", Float) = 0.80
        _ShadowDepthCut("Shadow: skip leaves deeper than", Float) = 2
        _TreeDebug("Debug", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Assets/Resources/Shaders/WufengSoil.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Leaf, _LeafWarm, _LeafDeep, _Dry, _Bark, _BarkLight, _Moss;
            float _OccFloor, _ShadowDepthCut, _TreeDebug;
        CBUFFER_END
        float _AnimeStationDay;

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings
        {
            float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; float2 uv1 : TEXCOORD3;
            half4 kind : TEXCOORD4; half2 own : TEXCOORD5; half fog : TEXCOORD6;
        };

        Varyings vert(Attributes i)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(i);
            float3 root = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
            float3 pos = TransformObjectToWorld(i.positionOS.xyz);
            bool wood = i.color.r < 0.1;
            float h = i.uv.y;
            float gust = WufengGust(pos.xz);
            float give = h * h * (wood ? 0.35 : 1.0);
            float t = WufengWindTime();
            float lean = give * (0.030 + 0.16 * gust);
            float flutter = wood ? 0.0 : sin(t * 4.2 + i.uv.x * 6.2832 + pos.x * 1.7) * (0.010 + 0.030 * gust) * saturate(h * 1.4 + 0.2) * i.uv1.y;
            float2 side = float2(-WufengWindDir.y, WufengWindDir.x);
            pos.xz += WufengWindDir * lean + side * flutter;
            pos.y -= lean * lean * 0.8 + abs(flutter) * 0.5;

            o.positionWS = pos;
            o.positionCS = TransformWorldToHClip(pos);
            o.normalWS = TransformObjectToWorldNormal(i.normalOS);
            o.uv = i.uv;
            o.uv1 = i.uv1;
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

            half4 frag(Varyings i) : SV_Target
            {
                if (_TreeDebug > 1.5) return half4(1, 0, 1, 1);
                float2 xz = i.positionWS.xz;
                half type = i.kind.r, dry = saturate(i.kind.g), tone = i.kind.b;
                half isWood = 1.0h - step(0.1h, type);
                half isLeaf = 1.0h - isWood;
                half h = saturate(i.uv.y), rid = i.uv.x;
                half depth = saturate(i.uv1.x), along = i.uv1.y;
                half plant = i.own.x;

                // —— 叶：嫩叶（外缘梢头，浅而暖）→ 成熟 → 深层；每株、每片各有差别
                half young = smoothstep(0.30h, 1.0h, tone * 0.5h + 0.5h) * (1.0h - depth * 0.75h);
                half3 body = lerp(_Leaf.rgb, _LeafWarm.rgb, young * 0.75h);
                body = lerp(body, body * half3(1.07h, 1.04h, 0.88h), smoothstep(0.40, 0.70, WufengWindNoise(xz / 11.0 + 3.1)) * 0.55h);
                body = lerp(body, _LeafDeep.rgb, smoothstep(0.35h, 0.95h, plant) * 0.30h + pow(depth, 1.2h) * 0.65h);
                body *= 0.82h + 0.36h * frac(rid * 7.31h) + 0.05h * tone;
                body = lerp(body, body * half3(1.10h, 1.08h, 0.86h), smoothstep(0.6h, 1.0h, along) * 0.25h);
                body = lerp(body, _Dry.rgb * (0.80h + 0.30h * rid), saturate(dry * 1.2h));
                half occl = lerp(1.0h, _OccFloor, pow(depth, 1.3h));
                half3 leaf = body * occl * lerp(half3(0.86h, 0.93h, 1.0h), half3(1, 1, 1), occl);

                // —— 木：灰褐树皮，纹理沿枝条方向（竖向沟脊），局部苔藓
                half grainA = WufengWindNoise(float2(i.uv.x * 8.0 + plant * 9.0, i.uv1.y * 0.9));
                half grainB = WufengWindNoise(float2(i.uv.x * 21.0, i.uv1.y * 2.6 + 4.0));
                half ridge = smoothstep(0.30h, 0.75h, 1.0h - abs(grainA * 2.0h - 1.0h));
                half3 bark = lerp(_Bark.rgb, _BarkLight.rgb, saturate(dry * 0.9h + tone * 0.1h + 0.05h));
                bark *= (0.42h + 0.80h * ridge) * (0.88h + 0.24h * grainB) * (0.90h + 0.20h * tone);
                half mossAmt = saturate(i.uv1.x) * smoothstep(0.10h, 0.90h, grainB + i.uv1.x * 0.5h);
                bark = lerp(bark, _Moss.rgb * (0.80h + 0.4h * grainB), mossAmt * 0.6h);
                half low = 1.0h - smoothstep(0.0h, 0.30h, i.positionWS.y - UNITY_MATRIX_M._m13);
                bark = lerp(bark, WufengSoil(xz) * 0.75h, low * 0.55h);

                half3 albedo = leaf * isLeaf + bark * isWood;
                float dist = distance(_WorldSpaceCameraPos, i.positionWS);
                half far = smoothstep(40.0, 160.0, dist);
                albedo = lerp(albedo, lerp(body * 0.85h, _LeafDeep.rgb, 0.3h), far * 0.4h * isLeaf);

                half3 N = SafeNormalize(i.normalWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                sun.shadowAttenuation *= WufengCloudShade(i.positionWS);
                half day = saturate(WufengDay(_AnimeStationDay));
                half lit = WufengLit(dot(N, sun.direction), sun.shadowAttenuation) * WufengSunOn(sun.color);
                half3 sunColor = sun.color * half3(1.10h, 1.00h, 0.84h);
                half3 sky = half3(0.50h, 0.72h, 1.05h) * (0.80h + 0.20h * N.y);
                half3 fill = lerp(SampleSH(N), sky, day);
                half3 color = lerp(albedo * (fill * (0.66h - 0.30h * lit) + sunColor * lit * 0.55h), albedo * WufengDayLight(lit, N, sun.color), day);
                half sunLeaf = lit * saturate(1.0h - depth * 1.25h) * isLeaf;
                color += albedo * sunColor * half3(0.95h, 1.05h, 0.62h) * sunLeaf * lerp(0.22h, 0.36h, young) * day;
                color += albedo * sky * 0.32h * (1.0h - lit) * isLeaf * lerp(0.7h, 1.0h, occl);

                // 逆光：叶被阳光透过，偏橄榄的暖黄绿；冠内被别的叶挡住的不透
                half3 V = SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
                half through = pow(saturate(dot(V, -sun.direction) * 0.9h + 0.1h), 2.8h);
                half reach = lerp(0.50h, 1.0h, smoothstep(0.15h, 0.85h, sun.shadowAttenuation)) * WufengSunOn(sun.color);   // 叶是薄的：被别的叶挡住一部分仍有漏光，不黑
                color += albedo * sunColor * half3(0.90h, 0.86h, 0.36h) * through * reach * (1.0h - depth * 0.5h) * isLeaf * lerp(0.80h, 1.15h, young) * (1.0h - 0.7h * far);

                color = WufengAir(color, dist, unity_FogColor.rgb, day);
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
            struct SV { float4 pos : SV_POSITION; float depth : TEXCOORD0; };

            SV shadowVert(Attributes i)
            {
                Varyings o = vert(i);
                SV r;
                r.pos = TransformWorldToHClip(ApplyShadowBias(o.positionWS, o.normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                r.pos.z = min(r.pos.z, UNITY_NEAR_CLIP_VALUE);
                #else
                r.pos.z = max(r.pos.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                r.depth = i.color.r < 0.1 ? 0.0 : i.uv1.x;      // 叶的冠内深度：可选地让深处的叶不进阴影图
                return r;
            }

            half4 shadowFrag(SV i) : SV_Target
            {
                if (i.depth > _ShadowDepthCut) discard;
                return 0;
            }
            ENDHLSL
        }
    }
}
