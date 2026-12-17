const fs = require('fs');
const path = require('path');

const notesFile = path.resolve('Assets/Scripts/UI/Tablet/Apps/TabletNotesAppUI.cs');
let notesCode = fs.readFileSync(notesFile, 'utf8');

// Replace BuildWikiApp in TabletNotesAppUI.cs
const wikiOldRegex = /\/\/ ============ App: 媒姬百科（铁路百科）============[\s\S]*?public static void BuildWikiApp\(VisualElement win\)[\s\S]*?\n    \}/;

const wikiNewCode = `// ============ App: 媒姬百科（铁路知识图鉴中枢）============
    private static string s_wikiCategoryFilter = "全部";
    private static string s_wikiSearchKeyword = "";

    private class WikiEntry
    {
        public string name;
        public string category; // "人物", "机车", "线路", "世界观"
        public string icon;
        public Color badgeColor;
        public string statusTag;
        public Color tagBg;
        public Color tagColor;
        public string[] metrics;
        public string summary;
        public string detail;
    }

    private static readonly WikiEntry[] s_masterWikiEntries = {
        new WikiEntry
        {
            name = "林彪悍",
            category = "人物",
            icon = "👨‍🎓",
            badgeColor = new Color(0.23f, 0.51f, 0.96f, 1f),
            statusTag = "在役调度",
            tagBg = new Color(0.23f, 0.51f, 0.96f, 0.15f),
            tagColor = new Color(0.23f, 0.51f, 0.96f, 1f),
            metrics = new[] { "25岁", "荣誉研究生", "智能调度方向" },
            summary = "带着金日成综合大学铁道系行囊回到故乡，立志以数字化与先民内燃机技术重振雾峰村线。",
            detail = "在金日成综合大学铁道技术研究所专攻数字闭塞与动力学优化。面对沙能载具冲击与四年停运的废弃支线，决心复活祖辈遗留的内燃机车与信号网络。"
        },
        new WikiEntry
        {
            name = "老陈",
            category = "人物",
            icon = "👷",
            badgeColor = new Color(0.96f, 0.62f, 0.10f, 1f),
            statusTag = "守线元老",
            tagBg = new Color(0.96f, 0.62f, 0.10f, 0.15f),
            tagColor = new Color(0.85f, 0.50f, 0.08f, 1f),
            metrics = new[] { "68岁", "守线四年", "线路巡道工" },
            summary = "雾峰村线最后的守护者，手持万能道尺走过每一根枕木，对铁道有着刻入骨髓的敬畏。",
            detail = "在支线停运的四年里独自维护站房与关键轨段，防止沙粒侵蚀道床与道岔生锈。是全村最熟悉每一处曲线超高与接头轨缝的老工务人。"
        },
        new WikiEntry
        {
            name = "岁月",
            category = "人物",
            icon = "🤖",
            badgeColor = new Color(0.55f, 0.32f, 0.95f, 1f),
            statusTag = "AI原型",
            tagBg = new Color(0.55f, 0.32f, 0.95f, 0.15f),
            tagColor = new Color(0.55f, 0.32f, 0.95f, 1f),
            metrics = new[] { "2053年制造", "沉睡23年", "神经拟态核" },
            summary = "先民智慧时代遗留的列车决策AI原型，在机务段机库沉睡二十余载后被重新唤醒。",
            detail = "机身搭载先民最高规格的神经拟态协处理器，具备深度的情感认知、行车安全预警与跨时代铁道工程推演能力。"
        },
        new WikiEntry
        {
            name = "NF-5 耕牛",
            category = "机车",
            icon = "🚂",
            badgeColor = new Color(0.85f, 0.45f, 0.15f, 1f),
            statusTag = "国家定型",
            tagBg = new Color(0.85f, 0.45f, 0.15f, 0.15f),
            tagColor = new Color(0.85f, 0.45f, 0.15f, 1f),
            metrics = new[] { "1965定型", "重载电传动", "1500kg沙容" },
            summary = "1965年定型的经典重载先民内燃机车，皮实耐用，是雾峰村线三十年货运与通勤的钢铁基石。",
            detail = "采用经典的六轴柴油-电力传动架构，配备高刚性铸钢转向架，对恶劣多沙轨面拥有极高适应性与牵引附着力。"
        },
        new WikiEntry
        {
            name = "0721 沙子飞猪",
            category = "机车",
            icon = "🚄",
            badgeColor = new Color(0.98f, 0.45f, 0.12f, 1f),
            statusTag = "特许运营",
            tagBg = new Color(0.98f, 0.45f, 0.12f, 0.15f),
            tagColor = new Color(0.98f, 0.45f, 0.12f, 1f),
            metrics = new[] { "先民机密型", "沙能点火", "双节客厢" },
            summary = "沉睡在机务段深处的特种动力机车，搭载沙本位混合点火与电驱总成，动力澎湃。",
            detail = "在先民工程部秘密改装，能够以高纯度动力沙作为燃烧催化流体，兼具内燃机的机械韧性与沙能的极高热膨胀做功效率。"
        },
        new WikiEntry
        {
            name = "雾峰村-矿区线",
            category = "线路",
            icon = "🛤",
            badgeColor = new Color(0.12f, 0.72f, 0.50f, 1f),
            statusTag = "特许支线",
            tagBg = new Color(0.12f, 0.72f, 0.50f, 0.15f),
            tagColor = new Color(0.12f, 0.72f, 0.50f, 1f),
            metrics = new[] { "全长23.0 km", "4座车站", "茶煤混运" },
            summary = "穿行于茶园梯田与荒野矿区之间的生命支线，承载两万居民通勤生计与工业原料外运。",
            detail = "途经雾峰村、茶山、松桥与乌金岭矿区，全线最大坡度18‰，跨越三座花岗岩石拱桥，是区域内唯一的铁路骨干通道。"
        },
        new WikiEntry
        {
            name = "沙能",
            category = "世界观",
            icon = "⚡",
            badgeColor = new Color(0.96f, 0.72f, 0.15f, 1f),
            statusTag = "全球本位",
            tagBg = new Color(0.96f, 0.72f, 0.15f, 0.15f),
            tagColor = new Color(0.85f, 0.60f, 0.10f, 1f),
            metrics = new[] { "2050年诞生", "高能流体", "结算通货" },
            summary = "冲击并取代传统化石能源的新生高能流体，成为全球工业动力与货币流通的核心本位。",
            detail = "沙能具有极高的能量密度与流动催化特性，其衍生出的沙币货币体系已彻底重塑全球贸易格局，迫使旧工业加速转型。"
        },
        new WikiEntry
        {
            name = "铁龙计划",
            category = "世界观",
            icon = "🐉",
            badgeColor = new Color(0.92f, 0.28f, 0.60f, 1f),
            statusTag = "USET暗面",
            tagBg = new Color(0.92f, 0.28f, 0.60f, 0.15f),
            tagColor = new Color(0.92f, 0.28f, 0.60f, 1f),
            metrics = new[] { "资本垄断", "特许吞并", "地缘博弈" },
            summary = "沙能联合体（USET）推行的战略扩张企图，以现代化改造之名，意图全盘吞并传统地方铁路。",
            detail = "通过操纵沙能牌价、限制备件供应以及在沿线开设高速沙能公路班线，逐步蚕食地方铁道的货运基本盘与民间信任。"
        },
        new WikiEntry
        {
            name = "嘉颖徐铁路基金",
            category = "世界观",
            icon = "🏛",
            badgeColor = new Color(0.20f, 0.55f, 0.98f, 1f),
            statusTag = "文化遗产",
            tagBg = new Color(0.20f, 0.55f, 0.98f, 0.15f),
            tagColor = new Color(0.20f, 0.55f, 0.98f, 1f),
            metrics = new[] { "非营利基金", "技术文献", "物资援助" },
            summary = "致力于保护与复兴全球铁道文化遗产的国际非营利基金，为雾峰村线提供关键背书与物资支持。",
            detail = "由先民铁道学者与文物保护先驱共同发起，拥有庞大的机车图纸档案库与历史配件储备，是抵御商业垄断的重要盟友。"
        }
    };

    public static void BuildWikiApp(VisualElement win)
    {
        var body = BuildAppBody(win, "媒姬百科", "Meiji Wiki · 铁路人物、机车图鉴与先民档案中枢");

        // 顶栏控制条：搜索胶囊 + 分类胶囊群
        var controlBar = new VisualElement();
        controlBar.style.flexDirection = FlexDirection.Row;
        controlBar.style.alignItems = Align.Center;
        controlBar.style.justifyContent = Justify.SpaceBetween;
        controlBar.style.marginBottom = 16;
        body.Add(controlBar);

        // 搜索框（左侧 300px）
        var searchBox = BuildSearchInput("搜索条目名称或关键字...", kw =>
        {
            s_wikiSearchKeyword = (kw ?? "").Trim().ToLowerInvariant();
            RefreshWikiGrid(body, win);
        });
        searchBox.style.width = 300;
        controlBar.Add(searchBox);

        // 类别筛选胶囊（右侧）
        var catTabs = new VisualElement();
        catTabs.style.flexDirection = FlexDirection.Row;
        catTabs.style.alignItems = Align.Center;
        controlBar.Add(catTabs);

        string[] cats = { "全部", "人物", "机车", "线路", "世界观" };
        foreach (var c in cats)
        {
            string catName = c;
            bool isSelected = (s_wikiCategoryFilter == catName);
            var tabBtn = new Button(() =>
            {
                s_wikiCategoryFilter = catName;
                BuildWikiApp(win);
            }) { text = catName };
            tabBtn.style.height = 32;
            tabBtn.style.paddingLeft = 14; tabBtn.style.paddingRight = 14;
            tabBtn.style.fontSize = 12; tabBtn.style.unityFontDefinition = Fd();
            tabBtn.style.borderTopLeftRadius = RadiusPill; tabBtn.style.borderTopRightRadius = RadiusPill;
            tabBtn.style.borderBottomLeftRadius = RadiusPill; tabBtn.style.borderBottomRightRadius = RadiusPill;
            tabBtn.style.borderTopWidth = 0; tabBtn.style.borderBottomWidth = 0;
            tabBtn.style.borderLeftWidth = 0; tabBtn.style.borderRightWidth = 0;
            tabBtn.style.marginLeft = 6;
            tabBtn.style.backgroundColor = isSelected ? AccentSystem : SurfaceCard;
            tabBtn.style.color = isSelected ? Color.white : InkSecondary;
            catTabs.Add(tabBtn);
        }

        // 网格内容容器
        var gridContainer = new VisualElement { name = "wiki-grid-container" };
        body.Add(gridContainer);
        RenderWikiGrid(gridContainer, win);
    }

    private static void RefreshWikiGrid(VisualElement body, VisualElement win)
    {
        var grid = body.Q("wiki-grid-container");
        if (grid == null) return;
        grid.Clear();
        RenderWikiGrid(grid, win);
    }

    private static void RenderWikiGrid(VisualElement container, VisualElement win)
    {
        var grid = new VisualElement();
        grid.style.flexDirection = FlexDirection.Row;
        grid.style.flexWrap = Wrap.Wrap;
        grid.style.justifyContent = Justify.SpaceBetween;
        container.Add(grid);

        var matches = new List<WikiEntry>();
        foreach (var e in s_masterWikiEntries)
        {
            if (s_wikiCategoryFilter != "全部" && e.category != s_wikiCategoryFilter) continue;
            if (!string.IsNullOrEmpty(s_wikiSearchKeyword))
            {
                bool matchName = e.name.ToLowerInvariant().Contains(s_wikiSearchKeyword);
                bool matchSummary = e.summary.ToLowerInvariant().Contains(s_wikiSearchKeyword);
                bool matchCategory = e.category.ToLowerInvariant().Contains(s_wikiSearchKeyword);
                if (!matchName && !matchSummary && !matchCategory) continue;
            }
            matches.Add(e);
        }

        if (matches.Count == 0)
        {
            var emptyCard = BuildAppCard();
            emptyCard.style.width = new Length(100, LengthUnit.Percent);
            emptyCard.style.alignItems = Align.Center;
            emptyCard.style.paddingTop = 40; emptyCard.style.paddingBottom = 40;
            var emptyLbl = new Label("未找到匹配的图鉴条目");
            emptyLbl.style.fontSize = 15; emptyLbl.style.color = InkTertiary; emptyLbl.style.unityFontDefinition = Fd();
            emptyCard.Add(emptyLbl);
            grid.Add(emptyCard);
            return;
        }

        foreach (var item in matches)
        {
            var card = BuildAppCard();
            card.style.width = new Length(49, LengthUnit.Percent);
            card.style.marginBottom = 12;
            card.pickingMode = PickingMode.Position;

            // 顶行：彩色图标 Squircle + 标题与分类 + 状态胶囊标签
            var headerRow = new VisualElement();
            headerRow.style.flexDirection = FlexDirection.Row;
            headerRow.style.alignItems = Align.Center;
            headerRow.style.justifyContent = Justify.SpaceBetween;
            card.Add(headerRow);

            var titleGroup = new VisualElement();
            titleGroup.style.flexDirection = FlexDirection.Row;
            titleGroup.style.alignItems = Align.Center;
            headerRow.Add(titleGroup);

            var badge = BuildSquircleBadge(item.icon, item.badgeColor, 34f);
            titleGroup.Add(badge);

            var textGroup = new VisualElement();
            textGroup.style.marginLeft = 10;
            titleGroup.Add(textGroup);

            var nameLbl = new Label(item.name);
            nameLbl.style.fontSize = 15; nameLbl.style.color = InkPrimary;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.unityFontDefinition = Fd();
            textGroup.Add(nameLbl);

            var catLbl = new Label(item.category + " · 铁道档案");
            catLbl.style.fontSize = 11; catLbl.style.color = InkTertiary;
            catLbl.style.unityFontDefinition = Fd();
            catLbl.style.marginTop = 1;
            textGroup.Add(catLbl);

            var tag = BuildTagPill(item.statusTag, item.tagBg, item.tagColor, 10f);
            headerRow.Add(tag);

            // 规格参数条
            if (item.metrics != null && item.metrics.Length > 0)
            {
                var metricStrip = new VisualElement();
                metricStrip.style.flexDirection = FlexDirection.Row;
                metricStrip.style.alignItems = Align.Center;
                metricStrip.style.marginTop = 10;
                card.Add(metricStrip);

                foreach (var m in item.metrics)
                {
                    var mPill = BuildTagPill(m, SurfaceHover, InkSecondary, 10f);
                    mPill.style.marginRight = 6;
                    metricStrip.Add(mPill);
                }
            }

            // 简介段落
            var summaryLbl = new Label(item.summary);
            summaryLbl.style.fontSize = 12; summaryLbl.style.color = InkSecondary;
            summaryLbl.style.unityFontDefinition = Fd();
            summaryLbl.style.marginTop = 8;
            summaryLbl.style.whiteSpace = WhiteSpace.Normal;
            card.Add(summaryLbl);

            // 点击查看详细档案
            string detailText = item.detail;
            string entryName = item.name;
            card.RegisterCallback<ClickEvent>(_ =>
            {
                ShowToast($"【{entryName}】{detailText}");
            });

            grid.Add(card);
        }
    }`;

notesCode = notesCode.replace(wikiOldRegex, wikiNewCode);
fs.writeFileSync(notesFile, notesCode, 'utf8');
console.log('Successfully updated TabletNotesAppUI.cs with Modern HyperOS Wiki!');
