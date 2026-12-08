// 生态乔木 R4（tools/world_assets/build_wufeng_camphor_r4.py）。R2 AnimeTree.shader 与 R3 AnimeTreeR3.shader 原样保留，这里是独立的 R4 着色器。
// R4 相对 R3：树皮改成三级（大尺度起伏减弱、中尺度断续裂纹+局部皮层、小尺度风化微纹理）；苔藓更偏向根肩与裂缝；叶色适度恢复饱和并加入冠内冷暖变化。
// 与 R2 的区别：
//   树皮：绕周长可循环的噪声（不再有接缝）、纵向裂纹/板块/风化色差、由高度场推出的低强度法线（ddx/ddy，随距离淡出）、苔藓只落在裂缝凹处和枝杈夹角（成斑，不是均匀涂层）。
//   叶：叶色按 嫩叶→向阳叶→成熟叶→背阴叶→冠内叶 五档过渡；叶簇级别的叶龄差异（顶点 tone 来自叶簇噪声）；叶的明暗交界软化（只软化 N·L，不动阴影衰减）；
//       被阳光照到的叶的背面向观察者透光（仰视树冠时的暖黄绿），真逆光透射有下限。
//   不碰阴影：没有向 1 混合 shadowAttenuation，没有削弱外部树冠/建筑阴影。
// 顶点：叶 uv0=(叶随机数, 高度) uv1=(冠内深度 0 外缘..1 深处, 沿叶长)；木 uv0=(周长方向米数, 高度) uv1=(苔藓量, 沿枝弧长米)；
//       color=(种类 0.05 木 / 0.20 叶, 枯黄或树皮浅深, 色调偏移, 周长米/16)
Shader "RailwayRenaissance/AnimeTreeR6"
{
    Properties
    {
        _LeafYoung("Leaf, young tip", Color) = (0.56, 0.76, 0.36, 1)
        _LeafSun("Leaf, sunlit outer", Color) = (0.50, 0.72, 0.27, 1)
        _Leaf("Leaf, mature", Color) = (0.38, 0.62, 0.22, 1)
        _LeafShade("Leaf, shaded", Color) = (0.25, 0.46, 0.27, 1)
        _LeafDeep("Leaf, inner crown", Color) = (0.17, 0.35, 0.29, 1)
        _Dry("Dry leaf", Color) = (0.58, 0.42, 0.19, 1)
        _Bark("Bark, crack", Color) = (0.11, 0.08, 0.06, 1)
        _BarkLight("Bark, plate", Color) = (0.58, 0.46, 0.34, 1)
        _BarkWeather("Bark, weathered", Color) = (0.55, 0.50, 0.47, 1)
        _Moss("Moss", Color) = (0.28, 0.42, 0.16, 1)
        _OccFloor("Inner occlusion floor", Float) = 0.86
        _BumpStrength("Bark bump strength", Float) = 3.4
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
            half4 _LeafYoung, _LeafSun, _Leaf, _LeafShade, _LeafDeep, _Dry, _Bark, _BarkLight, _BarkWeather, _Moss;
            float _OccFloor, _BumpStrength, _ShadowDepthCut, _TreeDebug;
        CBUFFER_END
        float _AnimeStationDay;
        float _R5Abl;   // 评审消融位掩码（默认 0=正常）：1 无法线 2 无裂纹 4 无苔藓 8 阴影衰减=1 16 无微纹理/风化 32 无地面混色 64 输出 NaN/非有限检测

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

            float H21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            // 沿 x 方向以 per（整数个格）为周期的值噪声：绕树干一圈首尾相接，没有接缝
            float PN(float2 p, float per)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float x0 = fmod(i.x, per), x1 = fmod(i.x + 1.0, per);
                return lerp(lerp(H21(float2(x0, i.y)), H21(float2(x1, i.y)), f.x), lerp(H21(float2(x0, i.y + 1.0)), H21(float2(x1, i.y + 1.0)), f.x), f.y);
            }

            // 树皮三级高度场（米）。u = 绕周长米数，v = 沿枝弧长米数，C = 周长米
            //   大尺度：缓慢起伏的粗皮脊（很弱）；中尺度：断续的竖向裂纹 + 局部皮层剥片；小尺度：风化微纹理。
            float BarkField(float u, float v, float C, out float crack, out float weather, out float micro)
            {
                float Nc = max(4.0, round(C / 0.060));
                float Nw = max(2.0, round(C / 0.40));
                float wu = u / C;
                float warp = PN(float2(wu * Nw, v * 0.55), Nw);
                float warp2 = PN(float2(wu * Nw * 2.0 + 3.0, v * 1.3 + 7.0), Nw * 2.0);
                float2 p = float2(wu * Nc + (warp - 0.5) * 2.4, v * 1.5 + (warp2 - 0.5) * 1.6);
                float n1 = PN(p, Nc);
                float r = abs(n1 * 2.0 - 1.0);
                float brk = smoothstep(0.30, 0.55, PN(float2(wu * Nc * 0.8 + 17.0, v * 2.6 + warp * 2.0), max(1.0, round(Nc * 0.8))));   // 裂纹沿竖向断续：这里才有，那里断开
                float crackMain = (1.0 - smoothstep(0.0, 0.085, r)) * brk;
                crack = saturate(crackMain);
                float plate = smoothstep(0.02, 0.55, r);
                float Nf = max(3.0, round(Nc * 0.8));
                micro = PN(float2(wu * Nf, v * 1.6), Nf);
                float Nm = Nc * 2.0;
                float n2 = PN(float2(wu * Nm + 2.0, v * 5.5), Nm);
                weather = PN(float2(wu * Nw * 0.5 + 11.0, v * 0.35 + 5.0), max(1.0, round(Nw * 0.5)));
                return (plate * 0.50 + n2 * 0.50) * 0.014 - crack * 0.006;
            }

            float3 BumpNormal(float3 N, float3 pos, float hgt, float strength)
            {
                float3 dpdx = ddx(pos), dpdy = ddy(pos);
                float dhx = ddx(hgt), dhy = ddy(hgt);
                float3 r1 = cross(dpdy, N), r2 = cross(N, dpdx);
                float det = dot(dpdx, r1);
                float3 grad = sign(det) * (dhx * r1 + dhy * r2);
                // R5：先除以 |det| 再限幅（尺度无关）。根因：宏观近距离下像素足迹极小（|det|≈1e-9），原式 normalize(|det|*N - k*grad) 在
                // 单精度下损失精度并翻到地平线以下，像素变黑
                float ad = max(abs(det), 1e-30);
                float3 g = strength * grad * (sign(det) == 0 ? 0 : 1) / ad;
                float gl = length(g);
                if (gl > 0.8) g *= 0.8 / gl;
                return normalize(N - g);
            }

            half4 frag(Varyings i) : SV_Target
            {
                if (_TreeDebug > 1.5) return half4(1, 0, 1, 1);
                float2 xz = i.positionWS.xz;
                half type = i.kind.r, dry = saturate(i.kind.g), tone = i.kind.b;
                half isWood = 1.0h - step(0.1h, type);
                half isLeaf = 1.0h - isWood;
                half depth = saturate(i.uv1.x), along = i.uv1.y;
                half plant = i.own.x;
                float dist = distance(_WorldSpaceCameraPos, i.positionWS);

                // —— 叶：嫩叶 / 向阳叶 / 成熟叶 / 背阴叶 / 冠内叶 五档；叶簇之间叶龄不同（tone 来自叶簇噪声），同一簇内再有个体差
                half tone01 = tone * 0.5h + 0.5h;
                half outer = saturate(1.0h - depth * 1.5h);
                half young = smoothstep(0.45h, 1.0h, tone01) * saturate(0.35h + outer) * (0.6h + 0.4h * smoothstep(0.3h, 1.0h, along));
                half sunny = outer * (0.35h + 0.65h * smoothstep(0.15h, 0.85h, tone01 + 0.2h * (frac(i.uv.x * 11.3h) - 0.5h)));
                half3 body = lerp(_Leaf.rgb, _LeafSun.rgb, sunny);
                body = lerp(body, _LeafYoung.rgb, young * 0.24h);
                body = lerp(body, _LeafShade.rgb, smoothstep(0.12h, 0.60h, depth) * 0.85h);
                body = lerp(body, _LeafDeep.rgb, smoothstep(0.55h, 1.0h, depth) * 0.9h);
                body = lerp(body, body * half3(1.06h, 1.03h, 0.88h), smoothstep(0.40, 0.70, WufengWindNoise(xz / 11.0 + 3.1)) * 0.45h);
                body = lerp(body, body * half3(0.92h, 1.0h, 1.04h), smoothstep(0.35h, 0.95h, plant) * 0.35h);
                body *= 0.90h + 0.20h * frac(i.uv.x * 7.31h);
                body *= lerp(half3(0.95h, 1.0h, 1.06h), half3(1.06h, 1.02h, 0.92h), saturate(tone01 * 0.7h + outer * 0.5h));   // 冠内偏冷、向阳叶团偏暖：同一冠里有冷暖变化
                body = lerp(body, _Dry.rgb * (0.80h + 0.30h * i.uv.x), saturate(dry * 1.2h));
                half occl = lerp(1.0h, _OccFloor, pow(depth, 1.3h));
                half3 leaf = body * occl * lerp(half3(0.88h, 0.94h, 1.0h), half3(1, 1, 1), occl);

                // —— 木：纵向裂纹 + 板块 + 风化色差 + 低强度法线 + 斑块苔藓
                float crack, weather;
                float C = max(0.05, i.kind.a * 16.0);
                float micro;
                float bh = BarkField(i.uv.x, i.uv1.y, C, crack, weather, micro);
                uint abl = (uint)_R5Abl;
                float thinFade = smoothstep(0.35, 0.90, C);      // 细枝周长小，裂纹会变成梯子状横纹：细枝上淡掉裂纹与法线细节
                crack *= thinFade; bh *= lerp(0.0, 1.0, thinFade);
                if (abl & 2u) { crack = 0; }
                if (abl & 16u) { micro = 0.5; weather = 0.3; }
                half3 bark = lerp(_BarkLight.rgb * (0.80h + 0.30h * (1.0h - tone01)), _Bark.rgb, crack * 0.52h);
                bark *= 0.92h + 0.16h * micro;                                          // 小尺度：风化微纹理
                bark = lerp(bark, bark * half3(1.16h, 1.03h, 0.84h), smoothstep(0.50h, 0.80h, PN(float2(i.uv.x / C * 5.0 + 3.0, i.uv1.y * 0.45), 5.0)) * 0.6h);   // 大片干暖/湿冷的局部色差
                bark = lerp(bark, bark * 0.78h, saturate(dry) * 0.0h);
                bark = lerp(bark, _BarkWeather.rgb * (0.70h + 0.4h * weather), smoothstep(0.55h, 0.85h, weather) * (1.0h - crack) * 0.45h);
                bark *= 0.80h + 0.32h * smoothstep(-0.004h, 0.016h, bh);          // 裂缝/低处更暗：由高度场自带的遮蔽
                half mossAttr = saturate(i.uv1.x);
                half mossPatch = smoothstep(0.42h, 0.82h, WufengWindNoise(float2(i.uv.x * 2.3 / max(0.4, C) * 3.0 + plant * 5.0, i.uv1.y * 0.9)) + mossAttr * 0.55h);
                half mossAmt = mossAttr * mossPatch * (0.35h + 0.65h * crack);
                if (abl & 4u) mossAmt = 0;
                bark = lerp(bark, _Moss.rgb * (0.75h + 0.5h * weather), saturate(mossAmt * 0.85h));
                if (abl & 4u) mossAmt = 0;
                bark = lerp(_BarkLight.rgb, bark, (abl & 4u) ? 1.0h : 1.0h);
                half low = 1.0h - smoothstep(0.0h, 0.28h, i.positionWS.y - UNITY_MATRIX_M._m13);
                if (!(abl & 32u)) bark = lerp(bark, WufengSoil(xz) * 0.75h, low * 0.5h);

                half3 albedo = leaf * isLeaf + bark * isWood;
                half far = smoothstep(40.0, 160.0, dist);
                albedo = lerp(albedo, lerp(body * 0.85h, _LeafShade.rgb, 0.3h), far * 0.35h * isLeaf);

                half3 N = SafeNormalize(i.normalWS);
                float bumpFade = 1.0 - smoothstep(8.0, 34.0, dist);
                if (isWood > 0.5h && bumpFade > 0.01 && !(abl & 1u))
                    N = BumpNormal(N, i.positionWS, bh, _BumpStrength * bumpFade * (1.0 - 0.5 * mossAmt));

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                sun.shadowAttenuation *= WufengCloudShade(i.positionWS);
                if (abl & 8u) sun.shadowAttenuation = 1;
                half day = saturate(WufengDay(_AnimeStationDay));
                half facing = dot(N, sun.direction);
                half nearLeaf = 1.0h - smoothstep(2.0h, 14.0h, (half)dist);          // R6：近景大叶再软化明暗交界（折纸感来自相邻叶面片 N·L 断层），远处保持
                half facingL = lerp(facing, 0.50h, (0.44h + 0.22h * nearLeaf) * isLeaf);   // 叶：软化明暗交界，叶面片之间不出现生硬的亮暗断层（只动 N·L，阴影衰减原样）
                half lit = WufengLit(facingL, sun.shadowAttenuation) * WufengSunOn(sun.color);
                half3 sunColor = sun.color * half3(1.10h, 1.00h, 0.84h);
                half3 sky = half3(0.50h, 0.72h, 1.05h) * (0.80h + 0.20h * N.y);
                half3 fill = lerp(SampleSH(N), sky, day);
                half3 color = lerp(albedo * (fill * (0.66h - 0.30h * lit) + sunColor * lit * 0.55h), albedo * WufengDayLight(lit, N, sun.color), day);
                half sunLeaf = lit * saturate(1.0h - depth * 1.25h) * isLeaf;
                color += albedo * sunColor * half3(0.95h, 1.05h, 0.62h) * sunLeaf * lerp(0.20h, 0.26h, young) * day;
                color += albedo * sky * 0.30h * (1.0h - lit) * isLeaf * lerp(0.7h, 1.0h, occl);

                half3 V = SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
                half reach = lerp(0.50h, 1.0h, smoothstep(0.15h, 0.85h, sun.shadowAttenuation)) * WufengSunOn(sun.color);   // 叶是薄的：被别的叶挡住一部分仍有漏光，不黑
                half through = pow(saturate(dot(V, -sun.direction) * 0.9h + 0.1h), 2.8h);
                if (_TreeDebug < -0.5) through = 0.0h;   // R6.1 隔离测试：关闭透射（默认 0，不影响正式外观）
                color += albedo * sunColor * half3(0.88h, 0.88h, 0.46h) * through * reach * (1.0h - depth * 0.5h) * isLeaf * lerp(0.78h, 0.92h, young) * (1.0h - 0.7h * far);   // R6：透射峰值降低、少一点纯黄
                // 叶的背面：阳光从叶的另一面穿过来，仰视树冠时是暖黄绿的柔光
                half backFace = saturate(-dot(N, sun.direction) * 0.8h + 0.1h) * saturate(dot(N, V) * 0.5h + 0.5h < 0.5h ? 1.0h : 0.6h);
                color += albedo * sunColor * half3(0.80h, 0.92h, 0.40h) * backFace * reach * (1.0h - depth * 0.6h) * isLeaf * 0.26h * day;

                half pk = max(color.r, max(color.g, color.b));                          // R6：叶的亮度软肩，只压极端峰值（柠檬黄斑），不整体提亮或压暗
                color *= lerp(1.0h, (1.00h + (pk - 1.00h) * 0.45h) / max(pk, 1e-3h), isLeaf * step(1.0h, pk));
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
                r.depth = i.color.r < 0.1 ? 0.0 : i.uv1.x;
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
