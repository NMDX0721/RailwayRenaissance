using UnityEngine;

public partial class VNBacklog
{
    /// <summary>道砟纹理 64×128（以 32×64 游戏像素显示 = 2×线密度，1纹素=0.5游戏像素）：
    /// 2×2 微团全部实心同色（粒径 1 游戏像素，较上一版粗一倍）；相邻 2×2 以约 25% 概率
    /// 并成 4×4 同色（2 游戏像素大石点缀）。边缘左右各 3 纹素 70% 挖空，豁口利落少半透明。</summary>
    private static Texture2D _cachedBallastTex;
    private static Texture2D MakeBallastTex()
    {
        if (_cachedBallastTex != null) return _cachedBallastTex;
        const int s = 64, H = 128;
        var tex = new Texture2D(s, H, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Repeat,
        };

        // 石色：中性灰阶为主，掺紫灰与褐石（对照实拍道砟）
        var palette = new[]
        {
            new Color32(150, 148, 143, 255),
            new Color32(132, 130, 126, 255),
            new Color32(114, 112, 108, 255),
            new Color32(96, 94, 91, 255),
            new Color32(78, 76, 74, 255),
            new Color32(130, 120, 126, 255),   // 紫灰
            new Color32(116, 104, 96, 255),    // 褐
            new Color32(158, 152, 140, 255),   // 亮暖
        };
        // 加权抽取：灰阶占大头，紫灰/褐/亮暖点缀
        int[] weight = { 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 5, 6, 7 };

        uint seed = 20261006u;
        uint Next() { seed = seed * 1664525u + 1013904223u; return seed; }
        Color32 Pick() => palette[weight[Next() % (uint)weight.Length]];

        // 4×4 超块扫描：25% 整块并成同色大石；否则 4 个 2×2 各自实心同色微团
        for (int by = 0; by < H; by += 4)
        {
            for (int bx = 0; bx < s; bx += 4)
            {
                bool merged = Next() % 100 < 25;
                Color32 big = Pick();
                for (int cy = 0; cy < 4; cy += 2)
                {
                    for (int cx = 0; cx < 4; cx += 2)
                    {
                        Color32 cell = merged ? big : Pick();
                        for (int dy = 0; dy < 2; dy++)
                            for (int dx = 0; dx < 2; dx++)
                                tex.SetPixel((bx + cx + dx) % s, (by + cy + dy) % H, cell);
                    }
                }
            }
        }

        // 边缘豁口：左右各 3 纹素 70% 挖空（利落），少数半透明收边
        for (int y = 0; y < H; y++)
        {
            for (int x = 0; x < 3; x++)
            {
                if (Next() % 100 < 70) SetAlpha(tex, x, y, 0);
                else if (Next() % 10 == 0) SetAlpha(tex, x, y, 140);
                if (Next() % 100 < 70) SetAlpha(tex, s - 1 - x, y, 0);
                else if (Next() % 10 == 0) SetAlpha(tex, s - 1 - x, y, 140);
            }
        }
        tex.hideFlags = HideFlags.HideAndDontSave;
        tex.Apply();
        return _cachedBallastTex = tex;
    }

    private static void SetAlpha(Texture2D tex, int x, int y, byte a)
    {
        var c = tex.GetPixel(x, y);
        c.a = a / 255f;
        tex.SetPixel(x, y, c);
    }

    /// <summary>建设中路基纹理 32×32：夯实施工土 + 压实横纹 + 白灰放样中线 + 两侧边坡压暗 + 细土粒。</summary>
    private static Texture2D _cachedRoadbedTex;
    private static Texture2D MakeRoadbedTex()
    {
        if (_cachedRoadbedTex != null) return _cachedRoadbedTex;
        const int s = 32, H = 32;
        var tex = new Texture2D(s, H, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Repeat,
        };
        uint seed = 90210u;
        uint Next() { seed = seed * 1664525u + 1013904223u; return seed; }
        for (int y = 0; y < H; y++)
        {
            for (int x = 0; x < s; x++)
            {
                Color32 c;
                if (y % 7 == 0) c = new Color32(74, 56, 40, 255);            // 压实横纹
                else
                {
                    int m = (int)(Next() % 10);
                    if (m == 0) c = new Color32(106, 84, 60, 255);           // 亮土粒
                    else if (m == 1) c = new Color32(66, 50, 36, 255);       // 暗土粒
                    else c = new Color32(88, 68, 50, 255);                   // 夯土底
                }
                // 白灰放样中线：断续虚线（施工测量线）
                if ((x == 15 || x == 16) && y % 8 < 5) c = new Color32(198, 194, 182, 255);
                // 两侧边坡压暗（路基横断面读感）
                if (x < 3 || x > s - 4) c = new Color32((byte)(c.r * 3 / 4), (byte)(c.g * 3 / 4), (byte)(c.b * 3 / 4), 255);
                tex.SetPixel(x, y, c);
            }
        }
        // 边缘豁口（与道砟一致的破直线索引）+ 底缘抖动过渡（与夯实施工带衔接不硬切）
        for (int y = 0; y < H; y++)
        {
            for (int x = 0; x < 2; x++)
            {
                if (Next() % 10 < 5) SetAlpha(tex, x, y, 0);
                if (Next() % 10 < 5) SetAlpha(tex, s - 1 - x, y, 0);
            }
        }
        for (int y = H - 4; y < H; y++)   // 底部4行渐进挖空 → 抖动接缝
        {
            int hole = (y - (H - 4) + 1) * 20;   // 20/40/60/80%
            for (int x = 0; x < s; x++)
                if (Next() % 100 < hole) SetAlpha(tex, x, y, 0);
        }
        tex.hideFlags = HideFlags.HideAndDontSave;
        tex.Apply();
        return _cachedRoadbedTex = tex;
    }

    /// <summary>粗土平整纹理 32×32（第一遍工序）：暖棕土 + 细粒——无灰线、无压实纹、无草，
    /// 读作「推土机刚平整过的松土面」，与下方夯实带（MakeRoadbedTex 有纹有线）形成工序对比。</summary>
    private static Texture2D _cachedLeveledTex;
    private static Texture2D MakeLeveledTex()
    {
        if (_cachedLeveledTex != null) return _cachedLeveledTex;
        const int s = 32, H = 32;
        var tex = new Texture2D(s, H, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Repeat,
        };
        uint seed = 5150u;
        uint Next() { seed = seed * 1664525u + 1013904223u; return seed; }
        for (int y = 0; y < H; y++)
        {
            for (int x = 0; x < s; x++)
            {
                int m = (int)(Next() % 10);
                // 暖棕底 + 细粒明暗（比夯实带更亮更松、色相偏暖）
                Color32 c = m == 0 ? new Color32(146, 114, 78, 255)    // 亮松土粒
                         : m == 1 ? new Color32(104, 78, 52, 255)      // 暗土粒
                                  : new Color32(126, 96, 64, 255);     // 粗土底
                tex.SetPixel(x, y, c);
            }
        }
        // 边缘豁口（破直线索引，与其余路基纹理一致）
        for (int y = 0; y < H; y++)
        {
            for (int x = 0; x < 2; x++)
            {
                if (Next() % 10 < 5) SetAlpha(tex, x, y, 0);
                if (Next() % 10 < 5) SetAlpha(tex, s - 1 - x, y, 0);
            }
        }
        tex.hideFlags = HideFlags.HideAndDontSave;
        tex.Apply();
        return _cachedLeveledTex = tex;
    }

    /// <summary>机库像素画 36×56：拱门面朝轨道（图上缘），石墙三拱门 + 檐口 + 坡屋面——
    /// 人吉石造车库形制加宽加长版。使用 SetUiPixel 矫正坐标系，确保石拱门面向铁轨迎面直通。</summary>
    private static Texture2D _cachedDepotTex;
    private static Texture2D MakeDepotTex()
    {
        if (_cachedDepotTex != null) return _cachedDepotTex;
        const int W = 36, H = 56;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
        };
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                tex.SetPixel(x, y, new Color32(0, 0, 0, 0));

        // 统一 UI 坐标系映射：uiY=0 为贴铁轨顶边缘，uiY=H-1 为远离铁轨底边缘
        void SetUiPixel(int x, int uiY, Color32 c)
        {
            if (x >= 0 && x < W && uiY >= 0 && uiY < H)
                tex.SetPixel(x, H - 1 - uiY, c);
        }

        var stone = new[]
        {
            new Color32(130, 128, 124, 255),
            new Color32(118, 116, 112, 255),
            new Color32(140, 138, 134, 255),
        };
        var mortar = new Color32(94, 92, 88, 255);
        var eave = new Color32(70, 66, 62, 255);
        var roof = new Color32(74, 74, 78, 255);
        var roofLine = new Color32(62, 62, 66, 255);
        var roofHi = new Color32(94, 94, 98, 255);
        uint seed = 77003u;
        uint Next() { seed = seed * 1664525u + 1013904223u; return seed; }

        // 1. 檐口（上缘，贴轨道侧）
        for (int x = 0; x < W; x++) { SetUiPixel(x, 0, eave); SetUiPixel(x, 1, eave); }

        // 2. 石墙 + 三拱门（拱顶朝上=门面朝轨道）：先建拱形掩膜，再分层上色
        int[] centers = { 8, 18, 28 };
        var archMask = new bool[W, H];
        for (int y = 2; y <= 27; y++)
        {
            int dy = y - 2;
            int half = dy == 0 ? 2 : dy == 1 ? 3 : 4;   // 三行收肩成拱
            if (dy < 0) continue;
            foreach (int c in centers)
                for (int x = c - half; x <= c + half; x++)
                    if (x >= 0 && x < W) archMask[x, y] = true;
        }
        var woodDark = new Color32(52, 38, 26, 255);
        var wood = new Color32(68, 50, 34, 255);
        var frame = new Color32(158, 154, 146, 255);
        var portalShadow = new Color32(24, 20, 18, 255);      // 中央进车拱门深黑暗室
        var railInside = new Color32(140, 130, 110, 255);       // 库内延伸钢轨

        for (int y = 2; y <= 27; y++)
        {
            for (int x = 0; x < W; x++)
            {
                if (archMask[x, y])
                {
                    // 中央拱门(centers=18)：出库机车门洞，深邃通透进深通道直通铁轨
                    if (Mathf.Abs(x - 18) <= 4)
                    {
                        Color32 d = portalShadow;
                        // 库内两根延伸轨缝
                        if (x == 16 || x == 20) d = railInside;
                        SetUiPixel(x, y, d);
                        continue;
                    }
                    // 左右侧门(8, 28)：古朴木板门
                    int cNear = (x < 18) ? 8 : 28;
                    Color32 woodCol = ((x - cNear + 100) % 4 == 0) ? woodDark : wood;
                    if (y <= 3) woodCol = new Color32((byte)(woodCol.r * 4 / 5), (byte)(woodCol.g * 4 / 5), (byte)(woodCol.b * 4 / 5), 255);
                    SetUiPixel(x, y, woodCol);
                    continue;
                }
                // 门框：非掩膜但 8 邻域含掩膜 → 亮石框
                bool ring = false;
                for (int ny = -1; ny <= 1 && !ring; ny++)
                    for (int nx = -1; nx <= 1 && !ring; nx++)
                    {
                        int ax = x + nx, ay = y + ny;
                        if (ax >= 0 && ax < W && ay >= 0 && ay < H && archMask[ax, ay]) ring = true;
                    }
                if (ring) { SetUiPixel(x, y, frame); continue; }
                // 墙体：石色 + 横灰缝
                Color32 s = stone[(int)(Next() % (uint)stone.Length)];
                if (y % 4 == 3) s = mortar;
                SetUiPixel(x, y, s);
            }
        }

        // 3. 屋面（门面之后向下＝石造机库坡屋顶）
        for (int y = 28; y < H; y++)
        {
            for (int x = 0; x < W; x++)
            {
                Color32 c = roof;
                if (y == 28) c = eave;                                  // 檐线
                else if (y % 5 == 0) c = roofLine;                      // 瓦楞
                if (y > 28 && (x < 2 || x > W - 3)) c = roofLine;       // 两侧压暗
                if (y > 28 && x >= 17 && x <= 18) c = roofHi;           // 屋脊高光
                SetUiPixel(x, y, c);
            }
        }
        tex.hideFlags = HideFlags.HideAndDontSave;
        tex.Apply();
        return _cachedDepotTex = tex;
    }

    /// <summary>回顾界面和纸/沙质暗纹理 128×128：暖沙琥珀基底 + 细腻纤维横纹 + 经典菱形方格暗纹 + 悬浮金箔/沙能微粒。
    /// 仿照 Maitetsu/爱上火车等经典铁路 VN 的有色半透明和纸透景质感，透出底层 CG 与立绘，契合《铁路复兴：沙能冲击》主题。</summary>
    private static Texture2D _cachedWashiTex;
    private static Texture2D MakeBacklogWashiTex()
    {
        if (_cachedWashiTex != null) return _cachedWashiTex;
        const int S = 128;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Repeat,
        };

        uint seed = 20261017u;
        uint Next() { seed = seed * 1664525u + 1013904223u; return seed; }

        for (int y = 0; y < S; y++)
        {
            for (int x = 0; x < S; x++)
            {
                // 1. 细腻造纸纤维横纹（和纸特有的细致横向经纬丝）
                float fiber = (y % 4 == 0 ? 0.035f : 0f) + (y % 11 == 0 ? 0.025f : 0f);

                // 2. 菱形方格几何暗纹（经典铁路和纸印花 / 32px 菱形网格）
                int d1 = (x + y) % 32;
                int d2 = (x - y + 3200) % 32;
                bool isLattice = (d1 == 0 || d1 == 1 || d2 == 0 || d2 == 1);
                bool isNode = (d1 <= 2 && d2 <= 2) || (d1 >= 30 && d2 >= 30);

                // 3. 基础微噪点（沙质颗粒感）
                float noise = (float)(Next() % 100) / 1000f;

                float r = 210f / 255f;
                float g = 160f / 255f;
                float b = 100f / 255f;
                float a = 0.02f + fiber + noise * 0.03f;

                if (isLattice)
                {
                    a += 0.045f;
                    r = 230f / 255f; g = 185f / 255f; b = 125f / 255f;
                }
                if (isNode)
                {
                    a += 0.055f;
                    r = 245f / 255f; g = 205f / 255f; b = 140f / 255f;
                }

                tex.SetPixel(x, y, new Color(r, g, b, Mathf.Clamp01(a)));
            }
        }

        // 4. 散落金箔 / 沙能微晶方斑（参考图上漂浮的方块金斑微粒）
        for (int i = 0; i < 28; i++)
        {
            int gx = (int)(Next() % (uint)S);
            int gy = (int)(Next() % (uint)S);
            int sz = 2 + (int)(Next() % 3);
            float goldAlpha = 0.08f + ((Next() % 100) / 100f) * 0.12f;
            Color goldCol = new Color(255f / 255f, 225f / 255f, 150f / 255f, goldAlpha);

            for (int dy = 0; dy < sz; dy++)
            {
                for (int dx = 0; dx < sz; dx++)
                {
                    int px = (gx + dx) % S;
                    int py = (gy + dy) % S;
                    Color old = tex.GetPixel(px, py);
                    tex.SetPixel(px, py, Color.Lerp(old, goldCol, goldAlpha * 2f));
                }
            }
        }

        tex.hideFlags = HideFlags.HideAndDontSave;
        tex.Apply();
        return _cachedWashiTex = tex;
    }

    /// <summary>生成顶部 1×64 渐隐过渡纹理：暖沙褐（rgba 28,18,10）由 alpha 0.70 平滑过渡到 0.0，
    /// 与有色半透明和纸底色严丝合缝衔接，消弭文字硬切。</summary>
    private static Texture2D _cachedFadeMaskTex;
    private static Texture2D MakeBacklogFadeMaskTex()
    {
        if (_cachedFadeMaskTex != null) return _cachedFadeMaskTex;
        const int H = 64;
        var tex = new Texture2D(1, H, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        for (int y = 0; y < H; y++)
        {
            // y=0 对应贴近条目滚动深处（底），y=H-1 对应贴近顶端 header
            float t = y / (float)(H - 1); // 0 (底/透明) -> 1 (顶/实色)
            // 采用二次方缓动平滑过渡
            float alpha = Mathf.Pow(t, 1.4f) * 0.70f;
            tex.SetPixel(0, y, new Color(28f / 255f, 18f / 255f, 10f / 255f, alpha));
        }
        tex.hideFlags = HideFlags.HideAndDontSave;
        tex.Apply();
        return _cachedFadeMaskTex = tex;
    }
}
