// 灌木（tools/world_assets/build_wufeng_shrub.py）：一片片独立的叶子长在木质枝条上，没有实心叶团。
// 叶色是偏橄榄的明快绿，不发荧光；受光面靠光照变暖，背光时才有一点透光的黄绿；冠内深处和近地处更暗更冷。
// 顶点：uv0 = (叶随机数, 高度 0..1)  uv1 = (冠内深度 0 外缘..1 深处, 沿叶长 0..1)
//       color = (种类 0.05 木质 / 0.20 叶 / 0.50 花心 / 0.85 花瓣, 枯黄程度, 色调偏移, 1)
Shader "RailwayRenaissance/AnimeShrub"
{
    Properties
    {
        _Leaf("Leaf, mature", Color) = (0.42, 0.58, 0.26, 1)
        _LeafWarm("Leaf, young", Color) = (0.60, 0.70, 0.31, 1)
        _LeafDeep("Leaf, deep", Color) = (0.21, 0.35, 0.21, 1)
        _Dry("Dry leaf", Color) = (0.58, 0.42, 0.19, 1)
        _Bark("Bark", Color) = (0.33, 0.26, 0.20, 1)
        _BarkLight("Bark, young", Color) = (0.50, 0.42, 0.30, 1)
        _FadeStart("Fade from", Float) = 190
        _FadeEnd("Fade to", Float) = 240
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "WufengSoil.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Leaf, _LeafWarm, _LeafDeep, _Dry, _Bark, _BarkLight;
            float _FadeStart, _FadeEnd;
        CBUFFER_END
        float _AnimeStationDay;
        float _Reach;
        float _ShrubDebug;     // 评审用：1 关逆光透射，2 平涂品红（轮廓遮罩）；运行时恒为 0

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

            float reachOut = _Reach > 0.5 ? _Reach : _FadeEnd;
            float keep = 1.0 - smoothstep(reachOut * 0.8, reachOut, distance(_WorldSpaceCameraPos.xz, root.xz));
            pos = root + (pos - root) * float3(1.0, keep, 1.0);

            // 风：整株随阵风轻轻倾，枝越细越高摆得越多；每片叶子再各自抖一点
            float h = i.uv.y;
            bool wood = i.color.r < 0.1;
            float gust = WufengGust(pos.xz);
            float give = h * h * saturate((pos.y - root.y) / 0.25) * (wood ? 0.45 : 1.0);
            float t = WufengWindTime();
            float lean = give * (0.012 + 0.060 * gust);
            float flutter = wood ? 0.0 : sin(t * 5.0 + i.uv.x * 6.2832 + pos.x * 2.3) * (0.004 + 0.010 * gust) * saturate(h * 1.5 + 0.2) * i.uv1.y;
            float2 side = float2(-WufengWindDir.y, WufengWindDir.x);
            pos.xz += (WufengWindDir * lean + side * flutter) * keep;
            pos.y -= lean * lean * 1.6 * keep + abs(flutter) * 0.5;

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
                if (_ShrubDebug > 1.5) return half4(1, 0, 1, 1);
                float2 xz = i.positionWS.xz;
                half h = saturate(i.uv.y), rid = i.uv.x, depth = saturate(i.uv1.x), along = i.uv1.y;
                half type = i.kind.r, dry = saturate(i.kind.g), tone = i.kind.b;
                half isWood = 1.0h - step(0.1h, type);
                half isHeart = step(0.4h, type) * (1.0h - step(0.7h, type));
                half isPetal = step(0.7h, type);
                half isLeaf = 1.0h - saturate(isWood + isHeart + isPetal);
                half plant = i.own.x;                                           // 这一株的随机数

                // 叶色：嫩叶（外缘、梢头，偏浅偏暖）→ 成熟叶 → 背阴叶 → 深层叶；再叠整片坡的缓变和每株的差别
                half young = smoothstep(0.30h, 1.0h, tone * 0.5h + 0.5h) * (1.0h - depth * 0.75h);
                half3 body = lerp(_Leaf.rgb, _LeafWarm.rgb, young * 0.80h);
                body = lerp(body, body * half3(1.07h, 1.04h, 0.88h), smoothstep(0.40, 0.70, WufengWindNoise(xz / 9.0 + 3.1)) * 0.6h);
                body = lerp(body, _LeafDeep.rgb, smoothstep(0.35h, 0.95h, plant) * 0.35h + pow(depth, 1.1h) * 0.75h);
                body *= 0.80h + 0.40h * rid + 0.05h * tone;
                body = lerp(body, body * half3(1.10h, 1.08h, 0.86h), smoothstep(0.6h, 1.0h, along) * 0.30h);     // 叶尖略黄
                body = lerp(body, _Dry.rgb * (0.80h + 0.30h * rid), saturate(dry * 1.2h));
                // 冠内深处与近地处看到的天空少：更暗更冷
                half occl = lerp(1.0h, 0.62h, pow(depth, 1.3h)) * lerp(0.70h, 1.0h, smoothstep(0.0h, 0.25h, h));
                half3 leaf = body * occl * lerp(half3(0.80h, 0.90h, 1.0h), half3(1, 1, 1), occl);

                // 木质：灰褐，细枝新枝偏浅，纵向细纹
                half3 bark = lerp(_Bark.rgb, _BarkLight.rgb, saturate(dry * 1.1h + along * 0.25h));
                half streak = WufengWindNoise(float2((xz.x - xz.y) * 21.0, i.positionWS.y * 2.6));
                bark *= (0.80h + 0.40h * streak) * (0.88h + 0.24h * tone) * lerp(0.62h, 1.0h, smoothstep(0.0h, 0.2h, h));

                // 花：每株一种颜色
                half3 bloom = lerp(half3(0.93h, 0.91h, 0.84h), half3(0.96h, 0.84h, 0.42h), step(0.50h, plant));   // 乳白为主，其次淡黄，少量浅粉
                bloom = lerp(bloom, half3(0.95h, 0.74h, 0.80h), step(0.82h, plant));
                bloom *= 0.92h + 0.12h * rid;

                half3 albedo = leaf * isLeaf + bark * isWood + bloom * isPetal + half3(0.86h, 0.55h, 0.08h) * isHeart;
                // 根部与地面衔接：贴地一小段向土色过渡
                albedo = lerp(albedo, WufengSoil(xz) * 0.80h, (1.0h - smoothstep(0.0h, 0.07h, h)) * 0.6h * isWood);
                // 远处亮点糊在一起：叶色向这一株的深绿靠拢
                float dist = distance(_WorldSpaceCameraPos, i.positionWS);
                half far = smoothstep(40.0, 150.0, dist);
                albedo = lerp(albedo, lerp(body * 0.85h, _LeafDeep.rgb, 0.3h), far * 0.45h * isLeaf);

                half solid = isWood;
                // 左右镜像的株体正反面会倒过来：不看正反面，两面都用作者给的向外法线打光
                half3 N = SafeNormalize(i.normalWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                sun.shadowAttenuation *= WufengCloudShade(i.positionWS);
                // 叶子是薄的：叶片之间的遮挡不是全黑，阴影面会漏进透过叶片的光；只软化叶对叶的自遮挡，地面和别的物体上的影子不变
                sun.shadowAttenuation = lerp(sun.shadowAttenuation, 1.0h, 0.42h * isLeaf);
                half day = saturate(WufengDay(_AnimeStationDay));
                half lit = WufengLit(dot(N, sun.direction), sun.shadowAttenuation) * WufengSunOn(sun.color);
                half3 sunColor = sun.color * half3(1.10h, 1.00h, 0.84h);
                half3 sky = half3(0.50h, 0.72h, 1.05h) * (0.80h + 0.20h * N.y);
                half3 fill = lerp(SampleSH(N), sky, day);
                half3 color = lerp(albedo * (fill * (0.66h - 0.30h * lit) + sunColor * lit * 0.55h), albedo * WufengDayLight(lit, N, sun.color), day);
                // 向阳叶：朝阳又在冠外层的叶子明显亮起来、偏黄绿（不是整株提亮：深处和背阴面不动）
                half sunLeaf = lit * saturate(1.0h - depth * 1.25h) * isLeaf;
                color += albedo * sunColor * half3(0.95h, 1.05h, 0.62h) * sunLeaf * lerp(0.26h, 0.40h, young) * day;
                // 叶子是薄的：背阴一面也会漏进一点天光，不至于成了黑块
                color += albedo * sky * 0.34h * (1.0h - lit) * isLeaf * lerp(0.7h, 1.0h, occl);

                // 逆光：叶子被阳光透过，偏橄榄的暖黄绿；被冠内别的叶子挡住（深处）的不透
                half3 V = SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
                half through = pow(saturate(dot(V, -sun.direction) * 0.9h + 0.1h), 2.8h);
                half reach = smoothstep(0.15h, 0.85h, sun.shadowAttenuation) * WufengSunOn(sun.color);
                color += (_ShrubDebug > 0.5 ? 0.0h : 1.0h) * albedo * sunColor * half3(0.90h, 0.86h, 0.36h) * through * reach * (1.0h - depth * 0.6h) * isLeaf * lerp(0.60h, 0.95h, young) * (1.0h - 0.7h * far);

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

            float4 shadowVert(Attributes i) : SV_POSITION
            {
                Varyings o = vert(i);
                float4 clip = TransformWorldToHClip(ApplyShadowBias(o.positionWS, o.normalWS, _LightDirection));   // 深度+法线偏移：叶片自己的影子别压在自己身上
                #if UNITY_REVERSED_Z
                clip.z = min(clip.z, UNITY_NEAR_CLIP_VALUE);
                #else
                clip.z = max(clip.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return clip;
            }

            half4 shadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
