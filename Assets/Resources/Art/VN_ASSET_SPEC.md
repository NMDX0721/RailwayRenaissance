# VN系统素材需求规格文档

## 现有篇章补图（2026-12-07）

- 运营后篇背景补齐为 `bg/office_modern`（白鹭洲咖啡厅）、`bg/press_conference`（雾峰站临时发布会）和 `bg/news_broadcast`（沙鲸事故报道）。咖啡厅沿用脚本中的旧资源 ID。发布会记者群像画在背景内。沙鲸滚动报道叠深色遮罩后显示底图，正文继续使用可滚动文字。
- 序章第 6 至 10 章补张工、李阿姨和赵师傅的对白站位。运营后篇补铁路监督员、市长陈鹤年、铁龙基金会访客和周鼎铭等出场人物的站位。对应主立绘为 `zhanggong_normal`、`liaiyi_normal`、`zhaoshifu_normal`、`chenhenian_normal`、`irondragon_envoy_normal` 和 `zhoudingming_normal`。赵师傅和赵铁山共用 `zhaoshifu`。未绘制独立差分的情绪走各角色的普通立绘。
- 新图来自内置 ImageGen。背景以雾峰站办公室的暖工业像素质感为参考，人物依据 `Assets/Documentation/CHARACTER.md` 和当前台词，使用现有立绘的描线、明暗和比例。表情补画以对应角色当前主图为准，岁月在平板激活前走 `characters/suiyue/*_no_pad`。
- 本轮共补 3 张场景、6 张主立绘和 28 张表情差分。Unity 6000.6.9f1 批处理检查了 37 张新增贴图导入、19 篇剧本中的 74 处背景调用、7 处 CG 调用、706 处立绘调用和新闻遮罩状态。所有调用均能取得贴图，其中 23 处次要表情调用回退到同角色普通立绘。

## 相册插画与剧情 CG（2026-12-07）

- 相册「插画」收录 `Resources/illustrations` 下四张正方形 Q 版画作。使用当前主立绘辨认服装和道具，统一采用约两头身、暖色粗轮廓、纸本平涂。
- `cg_village` 在序章第四章降落段末尾全屏出现，并由已有的 CG 收藏机制解锁。新增条目位于场景末尾，原有对白和分支保留原坐标。
- `cg_museum` 补齐铁路博物馆图鉴贴图。项目把博物馆列为终局内容，现阶段尚未接上剧情触发。
- Unity 批处理验证了 4 张相册插画可加载、9 张图鉴 CG 可收录，以及序章第四章的 CG 浮层使用新贴图。

## 剧情 CG 镜头（2026-12-07）

场景图负责交代空间，并让立绘和字幕有清晰的落点。剧情 CG 定格特定台词或动作，按第一人称取景，用人物、道具、前景遮挡和明暗组织视线。人物的反应属于画面本身。

| 剧情 CG | 镜头 | 播放位置 |
|---|---|---|
| `cg_first_ignition` 耕牛·首次启动 | 夜间驾驶台侧窗近景，机械仪表和老陈听见柴油机怠速后的神情 | 序章第 7 章点火成功段末 |
| `cg_irondragon_evidence` 铁龙·公开证据 | 从发言席看摊开的文件、录音笔和记者的反应，用闪光切出冷暖 | 运营后篇第 7 篇发布会段末 |
| `cg_spring_arrives` 春天来了 | 夜班室窗边近景，抱膝的岁月转头微笑，月下机车退到窗外 | 运营后篇第 9 篇窗边对白末 |

三张 CG 使用独立贴图及全屏浮层，播放后按原有规则收入相册。新增条目放在原场景末尾，保留旧对白及存档坐标。

Unity 隔离批处理确认三处剧本引用均能显示全屏浮层、正常关闭并使用独立于背景的纹理，相册 CG 目录共收录 12 张。

> 2026-11-17 主角图像口径更新：下文列出的 `lin_biaohan*` 旧男主画像及表情进度只保留为历史资源记录，全部废弃为新美术参考；VN 不使用男主画像。其他人物资产是否沿用按各自现行方案核对。本文件旧表不代表当前男主图像待制作清单。

> 版本：v1.1
> 创建日期：2026-07-30（v1.1 更新：2026-08-13，表情矩阵对齐《美术资产AI提词.md》v2.0 与实际资源）
> 说明：序章"归乡"所有视觉/音频素材的规格要求

---

## 一、角色立绘

### 1.1 主要角色

| 角色 | 文件名 | 尺寸 | 格式 | 说明 |
|------|--------|------|------|------|
| 林彪悍 | `lin_biaohan`（扁平命名 `lin_biaohan_{表情}.png`） | 1024x2048 源图 | PNG | 主角，25岁，深蓝色工作夹克；**已有16表情**（见1.2） |
| 老陈 | `laochen`（`laochen/{表情}.png`） | 1024x2048 源图 | PNG | 68岁站长，朴实穿着；16表情 |
| 岁月 | `suiyue` | 1024x2048 源图 | PNG | AI角色，可在车内显示 |
| 导师 | `mentor` | 1024x2048 源图 | PNG | 中年男性，戴眼镜 |
| 张工 | `zhanggong` | 1024x2048 源图 | PNG | 62岁，乐观开朗；16表情 |
| 李阿姨 | `liayi` | 1024x2048 源图 | PNG | 55岁，热心；16表情 |
| 苏星柠（`xingning`） | `xingning_normal.png`（后续补全 `xingning_{表情}.png`） | 1024x1536 源图 | PNG | 26岁・150cm，野生机务学徒少女；栗棕蓬松短发呆毛＋两枚橘红一字发卡＋颈前黄铜护目镜＋浅鼠尾草绿挽袖衬衫＋炭黑九分背带裤（胸兜笔记红笔＋右腿兜红条纹抹布＋左胯素净大檐帽）＋左举黄铜六角螺母＆右持红布大扳手；`normal` 主立绘已入库（另 `tools/vn/xingning_candidates_20261126/` 收入坐/踩铁凳及车棚涂鸦等备用 CG 候选） |
| 赵师傅 | `zhaoshifu` | 1024x2048 源图 | PNG | 55岁，沉稳；16表情 |
| 浅川灯里（`akari`） | `akari_normal.png`（后续补全 `akari_{表情}.png`） | 1024x1536 源图 | PNG | 22岁・161cm，高侧马尾＋深蓝红条纹发带/领结＋合身日系微金边短马甲＋日文「当番」红袖章＋左襟哑光铜信号灯胸针＋九分和风铁道樱花金线袴式阔腿裤＋黑系带短靴＋挺括手信号旗；`normal` 主立绘已入库（待补16+3表情） |
| 紫苏（`zisu`） | `zisu_normal.png`（阶段二站务正装先行绑定） | 1024x1088 源图 | PNG | 约1岁・21cm，铁路大黄鼠站务员；藏青紫带大檐帽＋双排扣制服＋「紫苏」名牌＋白底紫边圆形信号盘＋翠绿发车手旗＋发车日志挎包；`normal` 主立绘已抠图入库（归档原图 `tools/vn/little_yellow_mice/zisu_stage2_uniform_v1.jpg`） |
| 茶嫂（`chasao`，许清芸） | `chasao_normal.png`（后续补全 `chasao_{表情}.png`） | 1024x1536 源图 | PNG | 28岁・164cm，下河村年轻茶铺女掌柜兼2号车尾「雾峰茶摊」主理人；高扎盘发＋竹簪＋浅麦米白挽袖亚麻衬衣＋深茶苔绿修身围裙＋茶样袋＋右手冷钢修茶剪＆左手捻瓜子＋深炭灰罗纹短袜＋栗棕工装靴（露出防滑鞋底）；`normal` 主立绘已抠图入库（低仰角 GTS 自由创作图归档于 `tools/vn/chasao_candidates_20261126/`） |
| 团子（`tuanzi`，原阿团） | `tuanzi_normal.png` | 1024x768 源图 | PNG | 约10个月・20cm，小黄鼠乘务组列车长；暖棕短中分留海＋左耳尖缺口＋极迷你藏青金边乘务帽与短裤＋右爪蓝绿玻璃弹珠＋肉粉长尾「0721」尾夹；已实心修复透明通道并绑定入库 |
| 豆包（`doubao`） | `doubao_normal.png` | 1024x1088 源图 | PNG | 约1岁半・20cm，后勤食仓与军需买办；2D粗褐线手绘平涂（与团子统一画风）＋左耳缘橙布条黄铜六角螺母小发夹＋信号橙斜挎袋（糖纸账本）＋三兜小围裙（葵花籽/白籽/木扣）＋分格木盒（南瓜子/齿轮/铜垫圈）＋细长环纹鼠尾；`normal` 已抠图绑定入库 |
| 小穗（`xiaosui`） | `xiaosui_normal.png` | 1024x1088 源图 | PNG | 约10个月・18cm，振动信号员（团子同窝妹妹）；2D粗褐线手绘平涂（与团子/豆包同系画风）＋黑线姬鼠燕麦灰褐背毛与深栗脊线＋纯黑无眼白锐利眸＋外耳缘黄铜U形夹连绿皮铜线＋信号绿锁边半肩搭巾（怀表游丝铜扣与金麦穗）＋顶端黄铜共鸣耳杯黑钢听诊信号杖（上红三角下绿长方旗）；`normal` 已修眼并抠图绑定入库（博物水彩等概念稿归档于 `tools/vn/little_yellow_mice/`） |
| 石头（`shitou`，原石叔） | `shitou_normal.png` | 1024x1088 源图 | PNG | 约3岁半・22cm（~420g），线路总向导；2D粗褐线手绘平涂（与团子/豆包/小穗同系画风，彻底收齐首批五鼠视觉统一）＋风化道砟土黄褐背毛＆银灰吻＋完整双大圆耳＋灰蓝褪色铁路蓝晒工程图披肩（带白铁道曲线与腰侧图卷）＋敲砟铁锤白粉笔刻度巡线小杖＋细长环纹鼠尾；`normal` 已抠图绑定入库（初稿归档于 `tools/vn/little_yellow_mice/shitou_sketch_v1.jpg`） |

### 1.2 表情变体

**全部角色统一 16 种表情**（以主角已完成16表情为基准）：`normal, smile, sad, surprise, serious, curious, excited, worried, angry, bored, gentle, happy, shocked, shout, smug, wink`

| 角色 | 文件名 | 表情数 | 状态 |
|------|--------|--------|------|
| 林彪悍 | `lin_biaohan_{表情}.png`（扁平） | 16 | ✅ 已生成 |
| 老陈 `laochen` | `laochen/{表情}.png` | 16 | 待生成 |
| 张工 `zhanggong` | `zhanggong/{表情}.png` | 16 | 待生成 |
| 李阿姨 `liayi` | `liayi/{表情}.png` | 16 | 待生成 |
| 苏星柠 `xingning` | `xingning_normal.png` / `xingning_{表情}.png` | 16 | ✅ 主图 `normal` 已入库（1/16，其余差分待生成；`tools/vn/xingning_candidates_20261126/` 另收 4 张备用 CG 候选） |
| 赵师傅 `zhaoshifu` | `zhaoshifu/{表情}.png` | 16 | 待生成 |
| 浅川灯里 `akari` | `akari_normal.png` / `akari_{表情}.png` | 16 | ✅ 主图 `normal` 已入库（1/16，其余差分待生成） |
| 紫苏 `zisu` | `zisu_normal.png` | 1 | ✅ 阶段二站务正装 `normal` 已绑定入库（阶段一素身版与差分待定） |
| 团子 `tuanzi` | `tuanzi_normal.png` | 1 | ✅ 概念主图 `normal` 已实心通道修复并绑定入库（1/16，待统一画风与差分） |
| 豆包 `doubao` | `doubao_normal.png` | 1 | ✅ 2D手绘终稿 `normal` 已抠图绑定入库（1/16，与团子画风统一，待补差分） |
| 小穗 `xiaosui` | `xiaosui_normal.png` | 1 | ✅ 2D手绘差异化终稿 `normal` 已修纯黑眼、抠净封闭白隙并绑定入库（1/16，与团子/豆包画风统一，待补差分） |
| 石头 `shitou` | `shitou_normal.png` | 1 | ✅ 2D手绘终稿 `normal` 已抠图绑定入库（1/16，与团子/豆包/小穗画风统一，首批五鼠主立绘全部集齐） |
| 茶嫂 `chasao` | `chasao_normal.png` / `chasao_{表情}.png` | 16 | ✅ 主图 `normal` 已入库（1/16，其余差分待生成；低仰角 GTS 候选归档） |
| 岁月 `suiyue` | 界面头像 interface.png | 1 | 待生成 |
| 导师 `mentor` | 待定 | 16 | 待生成 |

> 注：v1.0 中的 determined/think/tired/nervous/confused/sympathy/amused/moved/grateful/sleepy 等表情已废弃，以 v2.0 统一 16 表情清单为准。

### 1.3 立绘规格

- **分辨率**：1024x2048像素（1:2比例），PNG with alpha通道
- **格式**：PNG with alpha通道
- **风格**：16-bit retro pixel art，暖色调（STARDEW VALLEY STYLE，与《美术资产AI提词.md》一致）
- **显示区域**：底部约30%被对话框遮挡，实际显示上半身
- **文件命名**：主角为扁平命名 `lin_biaohan_{表情ID}.png`（实际已如此）；其余角色为目录命名 `{角色ID}/{表情ID}.png`（CharacterSpriteManager 按 `characters/` 前缀 + 名字加载，见提词v2.0）
- **主图约束**：单人立绘，禁止参考图集/多人（提示词首行含 SINGLE CHARACTER, ONE PERSON ONLY，见提词v2.0 通用规范）
- **差分产出**：用提词 v2.0 §1.9 的"16表情差分图谱"一次性生成 4×4 网格（1024×1536，半身头到腰部），按格裁剪为 16 张单图

---

## 二、背景素材

### 2.1 场景列表

| 场景ID | 文件名 | 尺寸 | 说明 |
|--------|--------|------|------|
| `black` | 纯黑 | 1920x1080 | 开场/过渡 |
| `abandoned_station` | 废弃车站 | 1920x1080 | 开场旁白背景 |
| `lab` | 实验室 | 1920x1080 | 金日成综合大学实验室 |
| `professor_office` | 导师办公室 | 1920x1080 | 简朴办公室 |
| `hangar` | 停机坪 | 1920x1080 | 沙子飞猪号停放处 |
| `car_interior` | 车内（白天） | 1920x1080 | 沙子飞猪号内部 |
| `car_interior_night` | 车内（夜晚） | 1920x1080 | 夜间版本 |
| `border_town` | 边境小镇 | 1920x1080 | 中国边境补给站 |
| `supply_station` | 补给站 | 1920x1080 | 加沙子的地方 |
| `china_sky` | 中国上空 | 1920x1080 | 飞行中俯瞰 |
| `hebei_town` | 河北小镇 | 1920x1080 | 第二次补给 |
| `henan_town` | 河南小镇 | 1920x1080 | 第三次补给 |
| `wufeng_village` | 雾峰村 | 1920x1080 | 目的地，山谷村落 |
| `wufeng_station` | 雾峰村车站 | 1920x1080 | 破旧站台 |

### 2.2 背景规格

- **分辨率**：1920x1080像素（16:9）
- **格式**：PNG或JPG（无透明度要求）
- **风格**：2D像素风/手绘风格
- **文件命名**：`{场景ID}.png`

---

## 三、BGM音乐

### 3.1 音乐列表

| 音乐ID | 文件名 | 时长 | 情绪 | 使用场景 |
|--------|--------|------|------|----------|
| `melancholy` | melancholy.ogg | 2-3分钟 | 忧伤 | 废弃铁路、历史回顾 |
| `emotional` | emotional.ogg | 2-3分钟 | 感动 | 对话、离别、重逢 |
| `calm` | calm.ogg | 2-3分钟 | 平静 | 日常对话、办公室 |
| `adventure` | adventure.ogg | 2-3分钟 | 冒险 | 出发、新旅程 |
| `mystery` | mystery.ogg | 2-3分钟 | 神秘 | AI初遇、未知 |
| `peaceful` | peaceful.ogg | 2-3分钟 | 宁静 | 夜晚、休息 |
| `travel` | travel.ogg | 2-3分钟 | 旅途 | 飞行中、旅途 |
| `morning` | morning.ogg | 2-3分钟 | 清晨 | 新的一天开始 |
| `hope` | hope.ogg | 2-3分钟 | 希望 | 问题解决、前景光明 |
| `warm` | warm.ogg | 2-3分钟 | 温暖 | 团聚、友好氛围 |

### 3.2 音乐规格

- **格式**：OGG Vorbis（Unity推荐）
- **采样率**：44.1kHz
- **比特率**：128-192kbps
- **循环**：支持无缝循环
- **文件命名**：`{音乐ID}.ogg`
- **存放路径**：`Assets/Resources/bgm/`

---

## 四、音效素材

### 4.1 音效列表

| 音效ID | 文件名 | 时长 | 说明 |
|--------|--------|------|------|
| `button_click` | button_click.ogg | 0.1秒 | 按钮点击 |
| `typewriter` | typewriter.ogg | 循环 | 打字机效果（可选） |
| `page_turn` | page_turn.ogg | 0.3秒 | 翻页效果 |
| `phone_ring` | phone_ring.ogg | 2秒 | 手机响起 |
| `car_start` | car_start.ogg | 1秒 | 车辆启动 |
| `car_fly` | car_fly.ogg | 循环 | 飞行中环境音 |
| `wind` | wind.ogg | 循环 | 风声 |
| `crowd` | crowd.ogg | 循环 | 人群嘈杂（小镇） |

### 4.2 音效规格

- **格式**：OGG Vorbis
- **采样率**：44.1kHz
- **比特率**：128kbps
- **文件命名**：`{音效ID}.ogg`
- **存放路径**：`Assets/Resources/sfx/`

---

## 五、素材优先级

### P0 — 必须有（可运行）

| 素材 | 数量 | 说明 |
|------|------|------|
| 林彪悍立绘 | 16张 | 全部表情（已生成） |
| 老陈立绘 | 16张 | 统一16表情集 |
| 岁月立绘 | 1张 | interface.png |
| 背景 | 5个 | black, lab, car_interior, wufeng_village, wufeng_station |
| BGM | 3首 | calm, emotional, hope |
| 音效 | 2个 | button_click, typewriter |

### P1 — 应该有（完整体验）

| 素材 | 数量 | 说明 |
|------|------|------|
| 所有角色立绘 | 9人×平均5张 | 完整表情系统 |
| 所有背景 | 14个 | 完整场景 |
| 所有BGM | 10首 | 完整音乐 |
| 所有音效 | 8个 | 完整音效 |

### P2 — 锦上添花

| 素材 | 数量 | 说明 |
|------|------|------|
| 角色立绘动画 | 各角色 | 呼吸、眨眼等微动画 |
| 环境音效 | 多种 | 更沉浸的氛围 |
| 过渡特效 | 多种 | 更丰富的转场 |

---

## 六、素材存放路径

```
Assets/Resources/
├── characters/          # 角色立绘
│   ├── lin_biaohan_normal.png   # 主角：扁平命名（已有16表情）
│   ├── lin_biaohan_smile.png
│   ├── ...                      # lin_biaohan_{表情}.png
│   ├── laochen/                 # 其余角色：目录命名（待生成）
│   │   ├── normal.png
│   │   └── ...
│   ├── zhanggong/
│   └── ...
├── bg/                  # 背景
│   ├── lab.png
│   ├── car_interior.png
│   └── ...
├── bgm/                 # 背景音乐
│   ├── calm.ogg
│   └── ...
├── sfx/                 # 音效
│   ├── button_click.ogg
│   └── ...
└── Scripts/             # JSON剧本
    ├── prologue_01_news.json
    ├── prologue_02_day0.json
    └── prologue_03_journey.json
```

---

## 七、制作建议

### 角色立绘
- 建议使用AI生成工具（如Midjourney、Stable Diffusion）生成基础立绘
- 统一风格：温暖色调、柔和线条
- 注意表情一致性：同一角色不同表情保持面部特征一致

### 背景
- 可使用AI生成或手绘
- 注意透视一致性
- 色调与游戏整体风格统一

### 音乐
- 可使用免费音乐库（如FreeMusicArchive、Incompetech）
- 或使用AI音乐生成工具（如Suno、AIVA）
- 注意循环点处理

---

*本文档随素材制作进度持续更新*
