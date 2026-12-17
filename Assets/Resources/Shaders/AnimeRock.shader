// 散件岩石的统一材质（tools/world_assets/build_wufeng_rocks.py 的模型）：三种岩性共用一套矿物色差、风化、细裂、
// 地衣、苔藓、沾土；光照与室外其余部分同一个太阳。所有细节用三维噪声按世界坐标取样，任何朝向的面都不会被拉成条。
// 顶点数据：uv.x 每块石头的随机数，uv.y 离资产地面的高度（米）；color.r 长苔程度，g 岩性（0 冷灰 0.5 暖灰 1 砂岩），
// b 凹凸（<0.5 凹），a 石头半宽（米）。
// 旧的圆润岩块和小石子（WF_Veg_Kit 的 boulder、pebbles）没有这些数据：绘制时给 _Legacy（模型单位下的半宽），
// 岩性、节理、离地高度、顶上的苔都在着色器里按实例位置推出来，外形不变。
Shader "RailwayRenaissance/AnimeRock"
{
    Properties
    {
        _Cool("Cool grey rock", Color) = (0.533, 0.569, 0.561, 1)
        _Warm("Warm grey rock", Color) = (0.586, 0.575, 0.527, 1)
        _Sand("Weathered sandstone", Color) = (0.690, 0.608, 0.482, 1)
        _Shade("Rock in shade", Color) = (0.384, 0.427, 0.463, 1)
        _Moss("Moss", Color) = (0.420, 0.482, 0.248, 1)
        _MossYoung("Moss new growth", Color) = (0.545, 0.590, 0.300, 1)
        _MossDeep("Moss shaded", Color) = (0.235, 0.318, 0.180, 1)
        _Lichen("Lichen", Color) = (0.714, 0.725, 0.635, 1)
        _Earth("Soil on the base", Color) = (0.537, 0.463, 0.353, 1)
        _Gain("Albedo calibration", Vector) = (0.69, 0.70, 0.76, 0)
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
            half4 _Cool, _Warm, _Sand, _Shade, _Moss, _MossYoung, _MossDeep, _Lichen, _Earth, _Gain;
            float _FadeEnd;
        CBUFFER_END
        float _AnimeStationDay;
        float _Reach;
        float _Legacy;                 // >0：旧模型
        float _RockMask;               // 验收用：1 以下输出颜色分类蒙版；1 Albedo 2 法线 3 粗糙度 4 苔藓遮罩 5 材质分层
        half4 _RockOff;                // 验收用开关：x 关矿物颗粒，y 关裂缝，z 关苔藓，w 只留基础材质

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float2 joint : TEXCOORD1; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; half4 kind : TEXCOORD3; half fog : TEXCOORD4; float2 joint : TEXCOORD5; float4 old : TEXCOORD6; };

        Varyings vert(Attributes i)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(i);
            float3 root = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
            float3 pos = TransformObjectToWorld(i.positionOS.xyz);
            float reach = _Reach > 0.5 ? _Reach : _FadeEnd;
            float keep = 1.0 - smoothstep(reach * 0.8, reach, distance(_WorldSpaceCameraPos.xz, root.xz));
            pos = root + (pos - root) * float3(1.0, keep, 1.0);
            o.positionWS = pos;
            o.positionCS = TransformWorldToHClip(pos);
            o.normalWS = TransformObjectToWorldNormal(i.normalOS);
            o.uv = i.uv;
            o.kind = i.color;
            o.joint = i.joint;
            o.old = float4(root, _Legacy * length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20)));
            o.fog = ComputeFogFactor(o.positionCS.z);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            TEXTURE2D(_WufengEcoMap); SAMPLER(sampler_WufengEcoMap);
            float4 _WufengEcoRect;
            float _WufengEcoOn;

            float Hash3(float3 p)
            {
                p = p - floor(p / 289.0) * 289.0;
                p = frac(p * 0.3183099 + 0.1) * 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise3(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash3(i), Hash3(i + float3(1, 0, 0)), f.x), lerp(Hash3(i + float3(0, 1, 0)), Hash3(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash3(i + float3(0, 0, 1)), Hash3(i + float3(1, 0, 1)), f.x), lerp(Hash3(i + float3(0, 1, 1)), Hash3(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            // 1 while a feature of this many cycles a metre is still wider than a couple of pixels
            float Seen(float pixel, float cycles) { return saturate(1.6 - pixel * cycles * 2.4); }

            // 苔藓簇：density 1 处铺满，往外碎成越来越稀的小簇；返回值 >0 的像素属于苔藓
            float Tuft(float3 p, float pixel)
            {
                float clump = Noise3(p * 38.0 + 5.0) * 0.62 + Noise3(p * 95.0 + 31.0) * 0.38;
                return lerp(0.5, clump, Seen(pixel, 38.0));
            }

            // 苔藓小垫：格子里一颗一颗的半球。返回到最近垫心的距离（格子单位）和这颗垫的随机数
            float2 Cushion(float3 x)
            {
                float3 base = floor(x - 0.5);
                float2 best = float2(4.0, 0.0);
                for (int k = 0; k < 8; k++)
                {
                    float3 cell = base + float3(k & 1, (k >> 1) & 1, (k >> 2) & 1);
                    float3 at = cell + 0.18 + 0.64 * float3(Hash3(cell), Hash3(cell + 37.0), Hash3(cell + 71.0));
                    float d = length(x - at);
                    if (d < best.x) best = float2(d, Hash3(cell + 113.0));
                }
                return best;
            }

            // 局部清晰的边：过渡宽度跟着像素走，近看利落，远看不闪
            float Edge(float value, float at, float soft) { return smoothstep(at - soft, at + soft, value); }

            struct Stone { half3 albedo; float height; half crack; };

            // ---- 岩石本体。主次：大断裂面（几何和光）→ 中尺度风化（剥落、层理）→ 节理缝 → 很淡的矿物颗粒
            Stone RockLayer(float3 p, half family, half shown, float size, float rid, float pixel, half3 face, float2 joint, bool hero, bool rounded)
            {
                Stone s;
                // 主岩石的结构全在几何上：不再画没有起伏对应的剥落斑、矿脉和折线缝
                half painted = hero ? 0.0h : 1.0h;
                half patches = rounded ? 0.22h : 1.0h;               // 圆润岩块：冷暖大色斑很淡，不出现晕染
                half detail = 1.0h - _RockOff.w;
                half3 c = family < 0.5h ? lerp(_Cool.rgb, _Warm.rgb, family * 2.0h) : lerp(_Warm.rgb, _Sand.rgb, family * 2.0h - 1.0h);
                half sandy = saturate(family * 2.0h - 1.0h);
                // 底色：柔和的大块色相变化（第二轮的画法）
                c *= 0.92h + 0.16h * Noise3(p * 2.4 + 7.0);
                c = lerp(c, c * half3(1.10h, 0.97h, 0.83h), smoothstep(0.55h, 0.74h, Noise3(p * 4.1 + 19.0)) * 0.7h * patches);
                c = lerp(c, c * half3(0.89h, 0.95h, 1.04h), smoothstep(0.58h, 0.76h, Noise3(p * 3.3 + 43.0)) * 0.65h * patches);
                // 各个断面朝向不同，冷暖明暗略有差别（连续变化，不分块）
                half side = dot(face, half3(0.63h, 0.17h, -0.76h));
                c *= 1.0h + side * half3(0.075h, 0.055h, 0.025h);
                c *= 1.0h + (Noise3(p * 11.0) - 0.5h) * 0.11h * Seen(pixel, 11.0);

                // 局部剥落：只在几处，露出稍浅的新鲜面，下缘一道浅影
                float flake = Noise3(p * float3(1.9, 3.6, 1.9) + 3.0) * 0.76 + Noise3(p * 9.0 + 9.0) * 0.18 + Noise3(p * 29.0) * 0.06;
                float soft = 0.009 + pixel * 2.0;
                float zone = Edge(Noise3(p * 1.3 + 33.0), 0.50, 0.05) * step(0.09, size) * detail;
                flake += (Noise3(p * 46.0 + 3.0) - 0.5) * 0.085 + (Noise3(p * 17.0) - 0.5) * 0.05;
                float fresh = Edge(flake, 0.605, soft) * zone * (rounded ? 1.0h : painted);
                float3 up = p + float3(0.0, 0.016, 0.0);
                float above = Noise3(up * float3(1.9, 3.6, 1.9) + 3.0) * 0.76 + Noise3(up * 9.0 + 9.0) * 0.18 + Noise3(up * 29.0) * 0.06;
                float lipShade = saturate(Edge(above + (Noise3(up * 46.0 + 3.0) - 0.5) * 0.085, 0.605, soft) * zone - fresh) * painted;
                c *= 1.0h + (half)fresh * half3(0.050h, 0.040h, 0.025h) - (half)lipShade * 0.012h * Seen(pixel, 9.0);

                // 不规则层理：沿一个倾斜的层面方向，厚薄不一，时断时续
                float along = dot(p, float3(0.22, 0.94, -0.26)) + (Noise3(p * 2.2 + 5.0) - 0.5) * 0.12;
                float bed = Noise3(float3(along * 15.0, rid * 9.0, dot(p, float3(0.9, -0.16, 0.4)) * 1.1));
                float bedZone = smoothstep(0.42, 0.62, Noise3(p * 1.7 + 51.0)) * lerp(0.55, 1.0, sandy) * detail * step(0.09, size) * (rounded ? 0.0 : 1.0);   // 圆石上层理会读成拉丝
                float dark = Edge(0.38, bed, 0.025), pale = Edge(bed, 0.64, 0.025);
                c *= 1.0h + (half)((pale * 0.095 - dark * 0.125) * bedZone * Seen(pixel, 15.0));

                // 少量浅色矿脉
                float vein = abs(frac(dot(p, float3(0.46, 0.78, 0.42)) * 0.8 + (Noise3(p * 3.4) - 0.5) * 0.22 + rid) - 0.5) / 0.8;
                float veinWidth = 0.001 + 0.0035 * Noise3(p * 9.0 + 2.0);
                float quartz = (1.0 - smoothstep(veinWidth, veinWidth + max(pixel, 0.001), vein)) * Edge(Noise3(p * 1.7 + 61.0), 0.63, 0.05) * step(0.12, size) * detail * painted;
                c = lerp(c, c * 1.22h + 0.03h, (half)quartz * 0.55h);

                // 矿物颗粒：细、淡、成片出现，不做主要图案
                half grains = Seen(pixel, 120.0) * (1.0h - _RockOff.x) * detail * (half)smoothstep(0.40, 0.65, Noise3(p * 6.0 + 15.0));
                c *= 1.0h - (half)Edge(Noise3(p * 170.0 + 3.0), 0.77, 0.03 + pixel * 20.0) * 0.075h * grains;
                c *= 1.0h + (half)Edge(Noise3(p * 130.0 + 91.0), 0.79, 0.03 + pixel * 16.0) * 0.050h * grains;
                c *= 1.0h + (Noise3(p * 48.0 + 3.0) - 0.5h) * 0.08h * Seen(pixel, 48.0) * (1.0h - _RockOff.x) * detail;

                // 节理缝：到节理面的距离存在顶点里（面和大断裂面平行），所以缝跟着石头的结构走
                half crack = 0.0h, lip = 0.0h;
                if (hero && _RockOff.y < 0.5h && detail > 0.5h)
                {
                    // 到几何节理槽的距离：缝就落在槽底，宽窄略有变化，一侧受光的棱略亮
                    float edge = max(pixel * 0.7, 0.0008);
                    for (int k = 0; k < 2; k++)
                    {
                        float d = (k == 0 ? joint.x : joint.y) + (Noise3(p * 38.0 + k * 9.0) - 0.5) * 0.008;
                        float width = 0.0012 + 0.0034 * Noise3(p * 13.0 + k * 5.0);
                        float line0 = 1.0 - smoothstep(width - edge * 0.5, width + edge, abs(d));
                        float soften = 1.0 - smoothstep(width, 0.018, abs(d));
                        // 节理范围外顶点里存的是 9，跨界三角形插值会凭空过零，画出一串虚点
                        float real0 = step(fwidth(k == 0 ? joint.x : joint.y), pixel * 8.0 + 0.004);
                        crack = max(crack, (half)((line0 * 0.40 + soften * 0.16) * real0));
                        lip = max(lip, (half)((1.0 - smoothstep(0.004, 0.012, abs(d - 0.022))) * real0));
                    }
                }
                else if (!hero && size > 0.12 && _RockOff.y < 0.5h && detail > 0.5h)
                {
                    float warp = (Noise3(p * 2.5 + 9.0) - 0.5) * 0.11 + (Noise3(p * 7.0) - 0.5) * 0.045 + (Noise3(p * 23.0) - 0.5) * 0.016;
                    float edge = max(pixel * 0.7, 0.0008);
                    warp += (abs(Noise3(p * 12.0 + 3.0) - 0.5) - 0.12) * 0.045;                  // 折线感
                    for (int k = 0; k < 3; k++)
                    {
                        float d = (k == 0 ? joint.x : k == 1 ? joint.y : joint.x - 0.23 - 0.08 * rid) + warp * (k == 2 ? -0.8 : 1.0);
                        float open = saturate((Noise3(p * 5.5 + k * 31.0 + rid * 11.0) - (k == 1 ? 0.44 : 0.42)) * 3.2)
                                     * saturate((Noise3(p * 11.0 + k * 7.0 + 19.0) - 0.30) * 3.0);
                        if (k == 1) open *= 1.0 - smoothstep(0.04, 0.17, abs(joint.x));          // 次缝从主缝分叉出来
                        float wide = Noise3(p * 8.0 + 13.0);
                        float width = open * (0.0010 + 0.0095 * wide * wide * wide);
                        float line0 = (1.0 - smoothstep(width - edge * 0.5, width + edge, abs(d))) * saturate(width / edge);
                        crack = max(crack, (half)(line0 * (k == 0 ? 1.0 : 0.7)));
                        lip = max(lip, (half)((1.0 - smoothstep(width, width * 2.5 + edge, abs(d - width * 1.9))) * open));
                    }
                }
                c *= 1.0h - crack * half3(0.30h, 0.34h, 0.37h) * (0.8h + 0.5h * (half)Noise3(p * 11.0 + 29.0));
                c *= 1.0h + lip * 0.09h;

                // 凸棱磨得发浅，凹处积尘发深
                c *= 1.0h + saturate((shown - 0.56h) * 4.0h) * 0.22h - saturate((0.45h - shown) * 2.5h) * 0.14h;
                c = lerp(c, c * half3(1.06h, 1.05h, 1.02h), saturate(face.y) * 0.6h);

                // 圆润岩块的中尺度风化：深浅不一的小块面，整体偏暖灰
                if (rounded)
                {
                    float wear = Noise3(p * 7.5 + 61.0) * 0.65 + Noise3(p * 19.0 + 5.0) * 0.35;
                    c *= 1.0h + (half)(Edge(wear, 0.56, 0.02 + pixel * 6.0) * 0.07 - Edge(0.40, wear, 0.02 + pixel * 6.0) * 0.09) * detail;
                    c *= half3(1.11h, 1.065h, 0.985h);
                }
                s.albedo = c * _Gain.rgb;
                s.crack = crack;
                s.height = (float)(Noise3(p * 13.0) * 0.0014 * detail + fresh * -0.0016 + dark * bedZone * -0.0022 + Noise3(p * 90.0) * 0.0005 * grains)
                           - crack * 0.008 * painted + quartz * 0.001;       // 几何节理不再叠高度扰动（会压出点状黑边）
                return s;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 p = i.positionWS;
                float2 xz = p.xz;
                half3 face = normalize(i.normalWS);
                half allow = i.kind.r, family = i.kind.g, shown = i.kind.b;
                bool pad = i.kind.a < 0.004h;                            // 苔垫网格
                float size = pad ? 0.3 : max(i.kind.a, 0.01), height = i.uv.y, rid = i.uv.x;
                bool rounded = rid > 3.5;                                // 游戏里成片摆放的圆润岩块
                bool hero = rid > 1.5;                                   // 结构做在几何上的石头：单独精修的主岩石和圆润岩块
                if (hero) rid -= rounded ? 4.0 : 2.0;
                float2 joint = i.joint;
                bool legacy = i.old.w > 0.0;
                if (legacy)
                {
                    float3 from = p - i.old.xyz;
                    size = i.old.w;
                    float own = Hash3(floor(i.old.xyz * 3.7) + 11.0);
                    family = own < 0.45 ? 0.0h : own < 0.85 ? 0.5h : 1.0h;
                    allow = 0.0h;                                       // 旧模型只剩草地里的小石子，不长苔
                    shown = 0.5h + 0.05h * face.y;
                    height = max(0.0, from.y - 0.08 * size / 0.39);
                    float turn = own * 40.0;
                    joint = float2(dot(from, normalize(float3(cos(turn), 0.62, sin(turn)))) - 0.2 * size,
                                   dot(from, normalize(float3(-sin(turn), 0.5, cos(turn)))) + 0.15 * size);
                }
                float3 dx = ddx(p), dy = ddy(p);
                float pixel = max(length(dx), length(dy));
                half wet = _WufengEcoOn > 0.5 ? SAMPLE_TEXTURE2D(_WufengEcoMap, sampler_WufengEcoMap, (xz - _WufengEcoRect.xy) * _WufengEcoRect.zw).g : 0.5h;

                float tuft = Tuft(p, pixel);
                // 精修岩石和圆润岩块的苔藓由一颗颗低矮的小垫组成
                float beadSize = rounded ? 34.0 : 68.0;                  // 主岩石的苔粒是圆润岩块的一半大
                float2 bead = hero && pad ? Cushion(p * beadSize + (Noise3(p * beadSize * 1.7) - 0.5) * (rounded ? 0.9 : 1.3)) : float2(0.0, 0.5);
                float beadSeen = Seen(pixel, beadSize);
                float dome = saturate(1.0 - bead.x * bead.x * 1.5);
                half mossOff = max(_RockOff.z, _RockOff.w);
                if (pad && mossOff > 0.5h) discard;
                // 苔藓覆盖度：苔垫由顶点给密度；石脚另有零星的潮湿苔点
                float density;
                if (pad)
                {
                    density = shown * (1.0 + (Noise3(p * 14.0 + 77.0) - 0.5) * 0.6
                                       + (Noise3(p * float3(11.0, 3.5, 11.0) + 5.0) - 0.5) * 1.0 * saturate(1.0 - face.y));
                    if (rounded)
                    {
                        // 同一模型的不同实例：看湿度和朝向决定苔多苔少，约三成完全不长
                        float own = Hash3(floor(i.old.xyz * 3.7) + 5.0);
                        half damp = _WufengEcoOn > 0.5 ? SAMPLE_TEXTURE2D_LOD(_WufengEcoMap, sampler_WufengEcoMap, (i.old.xz - _WufengEcoRect.xy) * _WufengEcoRect.zw, 0).g : 0.5h;
                        float amount = saturate((own - 0.28) * 2.6 + (damp - 0.5) * 0.8);
                        clip(amount - 0.08);
                        density += (amount - 0.55) * 0.55 + face.z * 0.10 + (Noise3(p * 4.0 + own * 40.0) - 0.5) * 0.30;      // 偏北的背阴面多一些
                    }
                    float fringe = (Noise3(p * 210.0 + 19.0) - 0.5) * 0.34 * Seen(pixel, 210.0) * saturate(1.4 - density * 1.3);   // 近看时边上的细绒
                    if (hero)
                    {
                        // 中心连成片，往外只剩一颗颗分开的小垫，再往外没有
                        float grow = saturate((density - 0.14 - bead.y * 0.24) * 2.2);
                        float beads = max(grow * 1.08 - bead.x + fringe * (rounded ? 0.6 : 1.5), density - 0.92);
                        if (!rounded) beads -= max(0.0, 0.95 - density) * saturate((Noise3(p * 150.0 + 7.0) - 0.45) * 4.0) * 0.8 * Seen(pixel, 150.0);   // 外缘打成碎屑
                        clip(min(lerp(density - 0.62, beads, beadSeen), (shown - 0.34) * 3.0));
                    }
                    else
                        clip(min(density + (tuft - 0.5) * 0.7 * saturate(shown * 2.2) + fringe - 0.5, (shown - 0.34) * 3.0));
                }
                else
                {
                    half low = saturate(1.0h - height / (size * 0.22h + 0.03h));
                    float patch = Noise3(p * 5.0 + 29.0) * 0.6 + Noise3(p * 14.0) * 0.4;
                    density = saturate((patch - 0.69 + (wet - 0.5) * 0.3 + (0.5 - shown) * 0.35 + low * 0.14) * 5.0)
                              * step(0.3, allow) * low * smoothstep(-0.3, 0.1, face.y);
                }
                half moss = (pad ? 1.0h : (half)(Edge(density * 0.8 + (tuft - 0.5) * 1.5, 0.42, 0.04) * saturate(density * 3.0 - 0.3))) * (1.0h - mossOff);

                // ---- 岩石本体
                if (hero && !pad) density = 0.0;                          // 主岩石只留顶上的苔垫
                if (hero && !pad) moss = 0.0h;
                Stone stone = RockLayer(p, family, pad ? 0.5h : shown, size, rid, pixel, face, joint, hero, rounded);
                half3 albedo = stone.albedo;
                float h = stone.height;
                half rough = 0.78h;

                // ---- 第二层：地衣。贴着石面的浅灰绿圆斑，边缘清楚、中心略空
                float spot = Noise3(p * 14.0 + 71.0) * 0.56 + Noise3(p * 37.0 + 13.0) * 0.28 + Noise3(p * 90.0) * 0.16;
                half lichen = (half)(Edge(spot, 0.635, 0.010 + pixel * 8.0) * Edge(Noise3(p * 3.2 + 3.0), 0.60, 0.05))
                              * smoothstep(-0.35h, 0.25h, face.y) * step(0.12, size) * (1.0h - stone.crack) * (1.0h - _RockOff.w);
                half3 crust = _Lichen.rgb * (0.88h + 0.16h * (half)Noise3(p * 70.0)) * (1.0h - 0.14h * (half)Edge(spot, 0.70, 0.02));
                lichen *= (half)smoothstep(0.30, 0.55, Noise3(p * 55.0 + 17.0));
                albedo = lerp(albedo, crust * 0.90h, lichen * 0.55h);
                rough = lerp(rough, 0.9h, lichen);
                h += lichen * 0.0008;

                // ---- 第三层：底部沾土。石脚一圈，上缘参差，带几粒溅上去的泥点
                // 主岩石摆放时会压进土里最多约 5 厘米，沾土带要高出这一截才露得出来
                float band = hero && !rounded ? 0.105 : 0.008 + 0.12 * min(size, 0.5);
                float ragged = height + (Noise3(p * 17.0) - 0.5) * band * 1.5 + (Noise3(p * 60.0) - 0.5) * band * 0.7;
                half soil = (half)(1.0 - smoothstep(band * 0.45, band * 0.9, ragged));
                soil = max(soil, (half)(Edge(Noise3(p * 75.0 + 4.0), 0.70, 0.02) * (1.0 - smoothstep(band, band * 1.6, ragged)) * Seen(pixel, 45.0)) * 0.55h);
                soil = pad ? 0.0h : soil * (1.0h - _RockOff.w);
                half3 earth = lerp(WufengSoil(xz), _Earth.rgb, 0.65h) * (0.88h + 0.24h * (half)Noise3(p * 44.0));
                albedo = lerp(albedo, earth, soil * 0.78h);
                rough = lerp(rough, 0.95h, soil);
                if (!hero) h = lerp(h, Noise3(p * 40.0) * 0.004, soil);

                albedo *= pad ? 1.0h : hero ? lerp(0.62h, 1.0h, (half)smoothstep(0.0, 0.13, height + (Noise3(p * 9.0 + 5.0) - 0.5) * 0.05))   // 主岩石脚下压得更实
                                             : lerp(0.76h, 1.0h, (half)smoothstep(0.0, 0.025 + 0.10 * min(size, 0.5), height));

                if (hero && !rounded && !pad)                             // 贴着地面的一线接触阴影
                    albedo *= lerp(0.70h, 1.0h, (half)smoothstep(0.030, 0.075, height + (Noise3(p * 31.0 + 2.0) - 0.5) * 0.018));

                // ---- 第四层：苔藓。深色内部、成熟主体、顶上的新生黄绿；细绒起伏
                float velvet = Noise3(p * 130.0 + 11.0);
                half body = (half)Edge(tuft, 0.40, 0.10);
                half young = (half)(Edge(Noise3(p * 17.0 + 23.0) * 0.55 + tuft * 0.45, 0.60, 0.07) * saturate(face.y * 1.6 - 0.2));
                half3 green = lerp(_MossDeep.rgb, _Moss.rgb, body);
                green = lerp(green, _MossYoung.rgb, young * body * 0.65h);
                green *= 1.0h + (half)(velvet - 0.5) * 0.55h * Seen(pixel, 90.0) + (half)(Noise3(p * 260.0) - 0.5) * 0.30h * Seen(pixel, 180.0);
                green *= lerp(0.87h, 1.05h, (half)smoothstep(0.30, 0.68, Noise3(p * 29.0 + 41.0)));        // 苔丘之间自己有明暗
                green *= 1.0h + (half)(Edge(Noise3(p * 72.0 + 8.0), 0.55, 0.06) - 0.4) * 0.16h * Seen(pixel, 72.0);      // 一小簇一小簇
                green *= 1.0h + (half)(Noise3(p * 520.0 + 2.0) - 0.5) * 0.34h * Seen(pixel, 380.0);          // 贴近才看得见的绒尖
                green *= lerp(1.0h, 0.82h, (half)saturate(1.0 - density * 1.4));          // 稀疏边缘压暗一点，不发荧光
                if (hero)
                {
                    // 细密低矮的小簇：两级小颗粒明暗，没有大块起伏
                    float knot = Noise3(p * 125.0 + 3.0), tip = Noise3(p * 240.0 + 27.0);
                    green = lerp(lerp(_MossDeep.rgb, _Moss.rgb, 0.45h), _Moss.rgb, (half)smoothstep(0.30, 0.60, knot * 0.65 + tuft * 0.35));
                    green = lerp(green, _MossYoung.rgb, (half)(Edge(tip, 0.60, 0.07) * Edge(knot, 0.48, 0.08)) * 0.7h * saturate(face.y * 1.6h));
                    green *= 1.0h + (half)(velvet - 0.5) * 0.30h * Seen(pixel, 90.0) + (half)(Noise3(p * 420.0) - 0.5) * 0.32h * Seen(pixel, 300.0);
                    green *= lerp(1.0h, 0.84h, (half)saturate(1.0 - density * 1.4));
                    // 垫与垫之间是深色缝，垫顶是新生的黄绿；每颗深浅略有不同
                    half top = (half)smoothstep(0.35, 0.9, dome);
                    half3 clumped = lerp(_MossDeep.rgb * 0.85h, _Moss.rgb, (half)smoothstep(0.0, 0.55, dome));
                    clumped = lerp(clumped, _MossYoung.rgb, top * (half)saturate((bead.y - 0.62) * 3.0) * saturate(face.y * 1.4h));
                    if (!rounded)
                    {
                        // 成片的低对比色区（分米级）：内部深橄榄、少量枯黄、外缘一圈嫩绿
                        half inner = (half)(smoothstep(0.48, 0.66, Noise3(p * 10.0 + 5.0)) * saturate((density - 0.6) * 2.5));
                        clumped = lerp(clumped, clumped * half3(0.80h, 0.77h, 0.68h), inner * 0.75h);
                        half dry = (half)(smoothstep(0.67, 0.79, Noise3(p * 13.0 + 57.0) + (bead.y - 0.5) * 0.12));
                        clumped = lerp(clumped, half3(0.52h, 0.48h, 0.23h) * (0.66h + 0.50h * top), dry * 0.50h);
                        half rim = (half)(saturate((0.95 - density) * 2.2) * smoothstep(0.38, 0.58, Noise3(p * 21.0 + 31.0)));
                        clumped = lerp(clumped, _MossYoung.rgb * half3(1.02h, 1.12h, 0.92h), rim * 0.75h);
                    }
                    clumped *= (0.86h + 0.28h * (half)frac(bead.y * 7.3)) * (1.0h + (half)(knot - 0.5) * 0.5h * Seen(pixel, 125.0));
                    green = lerp(green, clumped * half3(0.80h, 0.80h, 0.82h), (half)beadSeen);
                }
                albedo = lerp(albedo, green * half3(0.86h, 0.85h, 0.90h), moss);
                rough = lerp(rough, 1.0h, moss);
                float stoneHeight = h;
                h = lerp(h, tuft * 0.004 + Noise3(p * 29.0 + 41.0) * 0.0022 + Noise3(p * 72.0 + 8.0) * 0.0016 * Seen(pixel, 72.0) + velvet * 0.0028 * Seen(pixel, 90.0), moss);

                if (hero) h = lerp(stoneHeight, dome * (rounded ? 0.0065 : 0.0024) * beadSeen + Noise3(p * 125.0 + 3.0) * 0.0022 * Seen(pixel, 110.0) + Noise3(p * 240.0 + 27.0) * 0.0012 * Seen(pixel, 180.0), moss);

                // ---- 微观起伏：按屏幕导数扰动法线
                half3 N = face;
                {
                    float hx = ddx(h), hy = ddy(h);
                    float3 r1 = cross(dy, face), r2 = cross(face, dx);
                    float det = dot(dx, r1);
                    float3 grad = sign(det) * (hx * r1 + hy * r2);
                    N = normalize(abs(det) * face - clamp(grad / max(abs(det), 1e-12), -0.9, 0.9) * abs(det));
                }

                // ---- 光照：受光面偏暖、背光面冷灰蓝，中间调保持石头自己的颜色
                // 取阴影时沿表面法线和太阳方向让开几厘米：掠射角的大面上不出现扇贝状自阴影
                Light sun = GetMainLight(TransformWorldToShadowCoord(p + face * 0.035 + GetMainLight().direction * 0.025));
                sun.shadowAttenuation *= WufengCloudShade(p);
                half day = saturate(WufengDay(_AnimeStationDay));
                half sunOn = WufengSunOn(sun.color);
                half facing = dot(N, sun.direction);
                half lit = WufengLit(lerp(facing * 0.85h + 0.04h, facing * 0.55h + 0.25h, moss), sun.shadowAttenuation) * sunOn;   // 绒面受光更散
                half3 light = WufengDayLight(lit, N, sun.color);
                light = lerp(light, dot(light, half3(0.2126h, 0.7152h, 0.0722h)).xxx, 0.58h);
                half direct = saturate(facing) * lit;
                light *= lerp(1.0h, hero ? 0.66h + 0.54h * saturate(facing) : 0.76h + 0.40h * saturate(facing), lit);                          // 受光面之间分得开
                light *= lerp(half3(1.0h, 1.0h, 1.0h), half3(1.05h, 1.01h, 0.93h), direct * (1.0h - moss));
                light *= lerp(lerp(half3(0.93h, 1.00h, 1.09h), half3(1.0h, 1.0h, 1.0h), moss), half3(1.0h, 1.0h, 1.0h), lit);
                light *= lerp(1.0h, 0.92h + 0.12h * saturate(N.y * 0.5h + 0.5h), 1.0h - lit);
                light += half3(0.13h, 0.095h, 0.06h) * saturate(0.35h - N.y) * (1.0h - lit * 0.7h);  // 地面反上来的暖光
                if (hero)
                {
                    // 背光面不是一整块蓝灰：朝天的偏亮偏冷，朝对侧的稍暖，朝下的吃地面反光
                    half dark = 1.0h - lit;
                    half3 across = SafeNormalize(half3(-sun.direction.z, 0.15h, sun.direction.x));
                    half sky = saturate(N.y * 0.9h + 0.35h), side = dot(N, across);
                    light = lerp(light, dot(light, half3(0.2126h, 0.7152h, 0.0722h)) * half3(1.04h, 1.0h, 0.96h), dark * 0.80h);
                    light *= 1.0h + dark * ((sky - 0.45h) * 0.30h + side * 0.20h);
                    light += half3(0.085h, 0.062h, 0.036h) * saturate(0.45h - N.y) * dark;
                }
                half surfWet = 0.0h, surfSnow = 0.0h;
                WufengApplyWeatherSurface(albedo, p, N, 1.0h, surfWet, surfSnow);
                half3 color = albedo * lerp(SampleSH(N) + sun.color * 0.55h * lit, light, day);
                color = lerp(color, max(color, _Shade.rgb * albedo * 2.0h), (1.0h - lit) * day * (hero ? 0.25h : 0.6h));

                half3 V = SafeNormalize(GetWorldSpaceViewDir(p));
                half smooth = 1.0h - rough;
                color += sun.color * pow(saturate(dot(N, SafeNormalize(sun.direction + V))), 6.0h + smooth * 60.0h) * smooth * 0.14h * lit * step(0.1, size) * (hero ? 0.0h : 1.0h);   // 主岩石不要塑料似的高光
                color += _Moss.rgb * sun.color * pow(saturate(1.0h - dot(N, V)), 3.0h) * moss * 0.35h * sun.shadowAttenuation;   // 苔藓绒边
                color += WufengWeatherSpecular(N, V, sun.direction, sun.color * lit, surfWet, surfSnow);

                color *= lerp(half3(1.0h, 1.0h, 1.0h), half3(0.46h, 0.42h, 0.46h), saturate(_WufengEvening));   // 傍晚和土地一起暗下去；白天系数为 0
                color = WufengAir(color, distance(_WorldSpaceCameraPos, p), unity_FogColor.rgb, day);
                color = MixFog(color, i.fog);
                if (_RockMask > 6.5) return half4(face * 0.5h + 0.5h, 1);                  // 世界空间顶点法线
                if (_RockMask > 5.5)                                                        // 纯网格：逐三角面的素灰
                {
                    half3 flatN = normalize(cross(dy, dx));
                    flatN *= sign(dot(flatN, face));
                    return half4((0.22h + 0.55h * saturate(dot(flatN, sun.direction))).xxx, 1);
                }
                if (_RockMask > 4.5) return half4(moss > 0.5h ? half3(0.2h, 0.65h, 0.2h) : soil > 0.4h ? half3(0.55h, 0.35h, 0.15h)
                                          : lichen > 0.4h ? half3(0.85h, 0.85h, 0.45h) : stone.crack > 0.4h ? half3(0.05h, 0.05h, 0.05h) : half3(0.5h, 0.5h, 0.55h), 1);
                if (_RockMask > 3.5) return half4(moss.xxx, 1);
                if (_RockMask > 2.5) return half4(rough.xxx, 1);
                if (_RockMask > 1.5) return half4(N * 0.5h + 0.5h, 1);
                if (_RockMask > 0.9) return half4(albedo, 1);
                if (_RockMask > 0.5) color = moss > 0.5h ? half3(0, 4, 0) : soil > 0.4h || lichen > 0.4h ? half3(0, 0, 4)
                    : family < 0.25h ? half3(4, 0, 4) : family < 0.75h ? half3(4, 0, 0) : half3(0, 4, 4);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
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
                if (i.color.a < 0.004h) return float4(0, 0, 0, 1);
                // 往背光方向和模型内部收一点，大面上不出现自阴影细纹
                float4 clip = TransformWorldToHClip(o.positionWS - _LightDirection * 0.022 - o.normalWS * 0.01);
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
