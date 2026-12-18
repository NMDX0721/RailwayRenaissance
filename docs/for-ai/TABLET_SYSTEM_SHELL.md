# 平板系统层与协作计划（2026-10-23）

## 白头疫苗重构调研（2026-12-11）

现有桌面和安全中心彩蛋都可进入「白头疫苗」。`TabletSystemToolsAppUI.BuildSiliVaccineApp` 目前只展示三条固定引擎状态，点击校验只弹提示。设置页沿用世界观的 SiliVaccine 8.2。重构拟保留原入口，把固定的「完全免疫」描述换成有依据的扫描范围、规则版本和最近检查结果。

朝鲜原型实机资料中，SiliVaccine 4.0 是 Windows XP 上的防病毒工具，用户可选择扫描目标，特征库有明确日期。适合借鉴目标列表和规则日期。平板用途另参考 Play Protect 的应用检查入口，以及 Windows 安全中心按时间和严重度展开的防护历史。现有资料可证实桌面原型。白头疫苗的平板布局属于游戏设定。[SiliVaccine 4.0 实测截图](https://www.nktechlab.org/2014/09/16/silivaccine-north-koreas-anti-virus-scanner/) · [Play Protect](https://support.google.com/android/answer/2812853?hl=en) · [Windows 防护历史](https://support.microsoft.com/en-us/windows/security/windows-security/protection-history-in-the-windows-security-app)

建议首版提供「总览」「扫描」「防护记录」三页。总览放最近扫描、检查范围和规则版本，主操作为快速检查。扫描对象优先选现有游戏数据，例如已安装阿里郎应用的收据与目录、已知应用数据的可读性。结果可展开查看原因，真实存在的异常再提供相应的处理入口。隔离与恢复可作为后续玩法，由游戏事件提供对象和状态。视觉沿用阿里郎的靛蓝、印刷纸色与朱红警示，保护盾图形和扫描进度用来传递状态。范围限定于游戏内数据，扫描时保留原存档和桌面任务。

首版由 `TabletSiliVaccineUI` 挂在原「白头疫苗」入口。快速检查读取已知阿里郎应用的安装凭证，完整检查另外检查桌面布局和笔记存档是否可读。扫描可取消，完成结果写入独立的 `Tablet.SiliVaccine.History.v1`，最多保留最近 20 条。防护记录显示扫描时间、范围、规则版本和逐项结果。异常项仅提示核对。

2026-12-09 应用登录弹窗。音乐、媒姬百科、笔记和相册调用同一个 `TabletXiaomiSignIn.Request`。遮罩与窗口分别过渡，窗口在约 220 毫秒内淡入并轻抬，选择账号后仅切换窗内内容，约 145 毫秒淡出后释放遮罩。标题栏拖动偏移独立于入退场动画。系统返回优先处理悬浮窗，回桌面、换任务、锁屏及收起平板清理尚未完成的请求。开启「减少动效」会立即显示和关闭。

音乐与百科沿用直接授权。笔记可选登录以给新建笔记采用账号昵称，授权前验证本机账号密码和绑定手机号的模拟短信验证码。相册可选登录显示账号头像，确认授权后直接进入手机号验证，整个流程可在当前平板内完成。短信流程参考 [Google 两步验证](https://support.google.com/accounts/answer/185839?hl=en) 的步骤，先确认掩码号码并发送，随后进入单独的六位码输入页。验证码按当前弹窗保存在内存，通过该页的「查看游戏内短信」展开，设有两分钟有效期、十五秒重发间隔和五次错误上限。

登录窗页眉使用 [小米信任中心的公开矢量标志](https://cdna.sec.miui.com/mi-trust-center/group-mi-logo-mobile.svg) 中的方形图形，按原始颜色和轮廓导出为透明的 128×128 UI 纹理。

`HeldTabletReview.Batch` 覆盖四个应用的实际入口、笔记口令与验证码错误、相册的发送和输入验证码两步、标志纹理加载、系统返回与减少动效。隔离 Unity Play Mode 日志 `Library/TabletWakeReview/unity-tablet-login-sms-stages.log` 记录 `HELD_TABLET_REVIEW done, failures 0`。Android 真机触屏与系统键盘待验证。

2026-12-11 数字键盘遮挡测量。隔离 Unity 的全屏 UI Toolkit 布局为 933×700 逻辑尺寸。对相册短信验证码页模拟贴底、全宽的软键盘遮挡层，保持画面布局尺寸不变。验证按钮距底部分别为 33.5%（收件箱收起）和 31.0%（展开），占高 35% 已部分挡住按钮，40% 时整颗按钮被挡住。输入框距底部分别为 48.5% 和 51.0%，较高键盘才会开始挡住它。日志 `Library/TabletWakeReview/unity-tablet-sms-keyboard-layout.log` 包含 `LOGIN KEYBOARD` 测量值。ADB 当时未发现可用设备，结论限于覆盖式键盘的模拟，安卓系统键盘尺寸和窗口是否重排仍需实机确认。

验证码页使用 Android 系统数字键盘，桌面直接使用实体键盘。输入验证码时，弹窗根据键盘顶部调整可用区域，并在空间不足时收起辅助内容，优先显示验证码和「验证」。键盘收起后还原完整布局。Android 11 及以上优先使用 [Unity 键盘区域](https://docs.unity.com/en-us/engine/6000.6/script-reference/unityengine/touchscreenkeyboard/area)，旧版本用 Android 可见窗口边界补位。

`HeldTabletReview.Batch` 验证系统数字键盘的输入类型，覆盖模拟键盘弹出后剩余 60%、50% 和 33% 可见高度时的布局，以及键盘收起恢复和验证码提交。隔离 Unity 日志 `Library/TabletWakeReview/unity-native-sms-keyboard.log` 记录 `HELD_TABLET_REVIEW done, failures 0`。白头疫苗检查通过原桌面入口，覆盖三页切换、异常安装凭证标记、读取桌面与笔记、结果持久化与原数据保留。安卓真机触屏及不同输入法的实际窗口行为待验证。

2026-12-09 阿里郎商店中文版。首页、菜单、应用卡和操作反馈使用简体中文，朝鲜文应用原名留在详情与搜索别名。仍使用靛蓝与浅蓝的紧凑界面。`길동무` 沿用平壤交通图册的游戏身份，提供平壤离线地点索引，现有游戏地图继续服务雾峰铁路。`만물상` 提供民用商品样本目录，`만방` 提供节目时段指南。二者的样本数据在游戏内读取，不接入既有铁路经营交易或音乐播放器。现实来源为 [平壤地图应用实测](https://www.38north.org/2024/01/a-close-up-look-at-north-koreas-digital-map-app/)、[万物商门户](https://www.nktechlab.org/2018/09/27/manmusang-website-appears-on-the-internet/) 和 [万方及手机应用调研](https://www.38north.org/2026/03/the-big-expansion-of-north-koreas-cellular-sector/)。

「朝鲜输入法」由阿里郎商店安装，安装后自动启用，卸载立即停用。依旧用原有键盘输入简体中文。平板根节点的 `TabletChineseInputRules` 对当前聚焦的可编辑文本框统一处理，包含商店搜索、笔记与聊天输入。只处理本次编辑触及的词语，既有存档保留原文。密码、验证码、访问令牌及服务地址等技术输入按原样提交。规则库由 28 条扩至 150 条，覆盖称呼与交往、流行语与流行文化、地区与时政、邮递与日常，以及终端与网络用语。按最长词组优先匹配，常用单词「手机」「电脑」「邮箱」保留原样。例如「欧巴」改为「同志」，「快递运单号」改为「包裹编号」，「北韩」遮为 `**`。词表根据实测行为做了中文游戏化改编，扩充词条含中文音译变体及游戏内用语。[Daily NK 中文实测](https://www.dailynk.com/chinese/%E5%9C%A8%E6%9C%9D%E9%B2%9C%E6%99%BA%E8%83%BD%E6%89%8B%E6%9C%BA%E7%9F%AD%E4%BF%A1%E5%B9%B3%E5%8F%B0%E8%BE%93%E5%85%A5%E9%9F%A9%E5%9B%BD%E7%A7%B0%E8%B0%93%E6%AC%A7%E5%B7%B4%EC%98%A4%EB%B9%A0/)。

隔离 Play Mode 回归 `HeldTabletReview.Batch` 通过，覆盖安装与卸载、商店和笔记搜索、词组优先级、既有文本、普通中文以及密码字段。日志 `Library/TabletWakeReview/unity-arirang-input-150.log` 包含 `HELD_TABLET_REVIEW done, failures 0`。安卓原生输入待实机验证。

2026-12-09 阿里郎商店。`GameMainUI` 保留原桌面入口与替换彩蛋路由，由 `TabletArirangStoreUI` 绘制朝鲜文刊头、朱红与纸色的应用卡、白头教育的原创铁路招贴。首页提供搜索、应用详情和安装，安装状态写入 `Tablet.Arirang.Receipt.{id}`。已安装的应用注册到桌面和任务系统，可从商店或桌面打开独立页面。已安装列表可查看和卸载应用，卸载移除桌面图标与最近任务。详情返回接入平板系统返回键。安装与运行范围为游戏内置应用。视觉参考 [朝鲜日常包装、票据与印刷展览](https://qbcentre.org.uk/made-in-north-korea-everyday-graphics-from-the-dprk-exhibition-quentin-blake-centre-for-illustration)，发行背景参考 [38 North 关于签名与线下软件交流中心的报道](https://www.38north.org/2026/03/the-big-expansion-of-north-koreas-cellular-sector/) 和 [Choson Exchange 的走访](https://choson-exchange.squarespace.com/our-blog/2019/1/21/modern-day-marketer-north-korea-lauras-observations)。

隔离 Unity Play Mode 已从平板入口验证搜索、详情返回、安装持久化、桌面图标、打开白头教育任务和卸载。日志 `Library/TabletWakeReview/unity-arirang-market.log`，截图 `Library/TabletWakeReview/ArirangMarket/`。安卓真机点击与滑动待验。

2026-12-08 桌面触控。横滑只跟踪起手触点，超过起滑阈值时立即使用完整的手指位移。再次抓住正在回弹或翻页的页面时，从可见位置接续。松手按距离和近期甩动速度吸附，取消手势回到当前页。页面和长按图标以变换移动，保持原布局。图标停在边缘可自动翻页。超级岛的播放状态与列车遥测以约 10 Hz 同步，音频和触控动画仍按原节奏运行。

桌面重绘优化。模拟时钟的固定刻度与指针分层绘制，秒针更新只重绘指针层，桌面隐藏或完整翻到第二页时跳过定时重绘。紧凑超级岛的声波与录音红点动画复用现有控件，只更新缩放与透明度。日期遮挡动效只在可见状态变化时写入，胶囊最小宽度由日期尺寸变化驱动。

`TabletDesktopDrag` 保留可选的 `onActive` 回调，兼容显式传入回调和省略回调的调用。`GameMainUI` 读取 `Active` 协调翻页，并在构造时显式传 `null`。

隔离 Unity Play Mode 通过紧凑岛声波控件复用、指针绘制分层、桌面首段位移、第二触点隔离、松手吸附和取消回页检查，同时复查全屏后列车仿真继续及切回窗口恢复渲染。日志 `Library/TabletWakeReview/unity-desktop-only.log`。Android 原生触控、图标长按手感和实际帧时间仍待设备验证。

2026-11-21 壁纸图集：平板相册的「相册 → 常用 → 壁纸图集」收录《雾峰初雪》《雾峰春水》《雾峰秋色》《雾峰雨后》《雾峰站·首班车前》。在大图页可设为桌面壁纸，再次查看当前壁纸时可恢复默认纸色。资源位于 `Resources/Wallpapers`，相册与桌面共用目录定义。桌面等比填充裁切，壁纸压暗设置同时作用于选中的壁纸和默认纸色。`TabletPresentationPreferences` 在现有 `presentation-v1.json` 保存可选 `desktopWallpaperId`，旧配置缺省时使用纸色，未知 ID 也使用纸色。锁屏继续由独立壁纸层控制。

2026-11-21 默认壁纸与相册：桌面未选壁纸时默认使用《雾峰初雪》（`TabletGalleryModel.DefaultWallpaperId`，空 ID 解析为它；相册大图页在默认壁纸正在使用时显示「当前壁纸」，换成别的后可「恢复默认壁纸」）。相册支持左侧栏与顶部「照片 / 相册」两种形态，顶部形态的胶囊最左是侧栏图标，点击切回左侧栏；顶栏浮在滚动内容之上，内容滚到下面时被模糊（原生 backdrop-filter，仅此处使用，Dock 与桌面状态栏不用）。「本机图片」授权前先列出读取位置（系统默认位置可取消勾选，取消只记文件夹名；可经 Windows 选择文件夹对话框添加），点「开始读取」后才读。

验证：五张运行时 PNG 与原图逐一同哈希，Unity 项目编译响应文件驱动的 Roslyn 检查通过。Unity 批处理的许可证客户端和 Burst 后台进程启动失败，图库点击、桌面回显和设备裁切仍待运行验收。

2026-11-03 综合体验与系统修复：
1. **音乐服务与打包兼容**：`NeteaseLocalBridge` 放开 Standalone Windows 对 `tools/music` 及可执行文件同级目录的查找，多层 fallback 消除“服务未安装”硬阻断，扫码与登录提供本地/OST降级指引。
2. **超级岛系统级图层与动效现代化**：`TabletSuperIsland` 根图层提升至系统顶层，大岛展开时置于最顶层；增加展开与收缩的平滑缩放/透明度过渡补间动画；彻底清除所有 Emoji 符号，统一替换为 `TabletIconElement` Painter2D 矢量图标。
3. **状态栏互斥让位**：`GameMainUI` 状态栏日期在超级岛活跃时互斥隐藏让位，无活跃会话时自愈恢复。
4. **系统导航方式二选一**：`TabletPresentationPreferences` 引入 `TabletNavigationMode`（全面屏手势与经典三键导航），在“设置 -> 桌面”提供二选一切换卡片，互斥管理底部三键栏与手势条。
5. **通知栏交互修复**：`TabletShellView` 修复 `_panel.pickingMode = Position` 与时间格式，解决列表空白处触控导致面板意外闪退关闭的缺陷。
6. **VN 平板适配与跳转立绘自愈**：`BackgroundManager` 背景采用 `Cover` 比例裁切，彻底消除 16:10 安卓平板挤压拉伸；`VNManager` 在 Backlog 历史跳转时回放立绘登场状态，杜绝跳句后立绘丢失。

2026-11-03更新：旧站长日志与旧Main Story界面已删除，目录/解锁/回放改为独立服务，内容分别进入归途、相册、音乐、媒姬百科、笔记及RDA。归途现承接手动/自动书签与真实位置/分支恢复。原Prefs数据保留。新增公共入口`GameMainUI.OpenTabletApp`，目标移动设备明确为Android平板。详细映射、运行证据及未做真机/Player的边界见 [最终平板验收](VN_FINAL_TABLET_ACCEPTANCE_20261103.md)。

PR #7 笔记内存修复：任务回收或关闭时仅释放属于该任务视图的笔记静态控件引用；回收前仍先捕获草稿快照，恢复时重建并还原输入。笔记视图内部重建也先释放旧控件。

Unity 图形批处理 `TabletInteractionReview.Batch` 退出 0，`tools/compile/pr7_notes_reclaim.log` 包含 `TABLET_NOTES_RECLAIM_OK`：实际任务回收后静态控件引用为空，标题与正文草稿恢复，关闭后再次清空引用。此检查不测量 Android 真机内存或证明垃圾回收时机。

PR #7 后续修正：返回和同名子页重建移除完整窗口；全部关闭清理任务页面、状态及卡片引用；每次模糊采样前隐藏壳层并等待帧结束。图形缩放采样仍需实际画面验证。

验证：Unity 图形批处理 `TabletInteractionReview.Batch` 退出 0，日志 `tools/compile/pr7_pages_followup.log`；回归检查返回后父页面可见且无残留子页窗口。全部关闭后的垃圾回收和分辨率变化时的实际捕获画面仍待专项验证。

PR #7 后续：平板模糊 shader 作为 Resources 资源纳入工程；归途和 RDA 回到前台时刷新底层页面并保留页面栈与快照；通知存储加载失败后只读直到成功加载；术语重建委托只持有选中词条状态；最近任务接收焦点并阻挡后台键盘输入。实际图形与平台验证状态见本轮验收记录。

2026-10-28 验证：Unity 图形批处理 `TabletInteractionReview.Batch` 退出 0（`tools/compile/pr7_followup_tablet_final.log`），包括损坏通知文件不被保存覆盖、有效文件重新加载后恢复写入、shader 资源加载与实际黑白边界模糊，以及既有任务回收回归。归途进度变化、RDA 运营数据刷新、最近任务键盘输入和图鉴旧视图垃圾回收尚未分别做运行时专项验证；Android 真机和实际面板视觉效果待验。验证临时使用本机同版本 Burst 包，未改变依赖配置。

PR #7 修复：计算器引擎随任务 AppState 存活，视图回收后保留当前输入与待算运算，主动关闭任务才重置；界面卸载解除引擎事件订阅。V2 本机备份缺失结构或固定键映射时拒绝恢复且不写存储。见 [修复与验证](PR7_REVIEW_REPAIR.md)。

2026-12-08 锁屏与电源。桌面端首次拿出可操作实体侧键的平板从待机开始，安卓全屏呼出直接亮屏。实体电源键在待机与锁屏间切换，无可操作实体侧键时可点击暗屏唤醒。面容识别使用剧情动画并等待玩家确认。解锁还原此前任务；笔记草稿、计算器算式等仍由原任务会话保存。锁屏壁纸、时钟和进场动效由壳层管理。详见 [3D 平板](TABLET_3D_OVERLAY.md)。

2026-12-08 3D 平板导航。3D 设备的返回、主页、最近应用、模式切换和收起交给玻璃外的游戏操作层。进入 3D 模式时收起应用通用顶栏里的系统返回键。笔记正文的「笔记总览」、设置子页的返回箭头、归途详情的「返回章节总览」各自采用应用样式，并通过 `tablet-local-back` 向系统返回提供同一子页命令。笔记与归途共用独立剧情书签架，使用场景封面、章节进度、摘录、手动/自动标记和继续阅读按钮表达回溯。笔记总览高亮最近一条有效书签，剧情书签分类汇总现有真实记录。从 3D 世界使用书签时，VN 阅读层恢复原句与保存的分支变量，原场景保留，退出回到原平板任务。独立平板模式沿用既有书签与导航流程。

2026-12-08 随身工具调整。笔记支持分类和全文检索，双栏显示列表和正文。切换笔记保留本次运行的未保存草稿，保存按钮或 Ctrl+S 写入原有 `TabletNotes`，删除前确认。成就与书签阅读入口保留，最近的运营日报来自 `DayLoopController.LastReport`，在任务前台更新。移除没有连接录音后端的语音入口。计算器支持键盘和数字小键盘，Esc、Tab 和 F 仍由原壳层处理，当前结果和最近八条计算可复制。历史属于任务状态，回收视图能恢复，关闭任务会清空。

应用隔离检查 `Library/tablet-tools-final.log` 通过旧笔记读取、正文检索、切换保留草稿、Ctrl+S 落盘、删除确认、只读日报、计算优先级、键盘输入、历史上限和除零。复制按钮的事件路径已触发，隐藏批处理的桌面无法回读系统剪贴板。广泛检查 `Library/tablet-tools-interaction-review.log` 的笔记任务回收和草稿恢复通过，随后止于归途章节完成标记的旧断言。

平板根节点加载 `Assets/Resources/UI/TabletScrollbars.uss`。默认滚动条统一为细圆角轨道，箭头按钮隐藏，保留触控、滚轮和拖动。已有专用应用样式可覆盖基础外观。笔记列表增加标题与正文摘要，正文区使用暖底与弱边界。计算器使用独立深色显示区、分色运算键、矢量工具图标，以及分行显示算式和结果的历史条目。

笔记采用可收起的分类栏和自适应卡片总览。工具栏可切换卡片或列表，按更新时间或标题排序。打开一条记录进入列表和正文并排的详情，返回键回到总览，窄窗口优先显示正文。原 `TabletNotes` 增加可选 `completed` 字段，已有待办默认未完成。计算器将算式与结果置于宽键盘上方，历史由时钟图标展开。换算页含长度、质量、速度、时间、面积、体积和温度，数值在本地换算。计算页还支持百分数转小数、平方、平方根、倒数和 π。

隔离 Unity 检查 `Library/tablet-reference-checks.log` 通过旧笔记读取、搜索、详情返回、草稿恢复、待办状态落盘和筛选，并验证平方根参与运算、历史展开、温度与长度换算以及切回计算保留结果。正式雾峰走廊的同类 UI Toolkit 批处理覆盖实际平板入口与渲染，Android 触控另行验收。

笔记和计算器精修采用局部顶点渐变、纸卡压边和实体按键色阶。笔记详情及计算/换算切页使用约 150 毫秒的 5 像素淡入，按键用背景色与 1 像素按压位移反馈。视图挂接时订阅主题变化，卸载时解订，开启「减少动效」后保留即时颜色反馈。

正式雾峰走廊验收 `Library/tablet-polish-acceptance.log` 退出 0，确认前后镜头网格可加载、键帽底边样式生效、已打开的计算器即时响应动效偏好，以及减少动效时跳过切页淡入。最终持机截图在 `Library/TabletPolishAcceptance/`。

## 2026-10-27 系统导航与最近任务首轮实现

- `GameMainUI` 提供底部返回/主页/最近任务入口；返回优先关闭系统面板，再取消重绑定，随后关闭最近任务或把 Escape 派给当前焦点控件；未消费时退回应用内上一页，最后回桌面。重绑定捕获的键有同帧消费保护。回桌面保留任务。
- `TabletPageEntry` 保存应用内页面栈和重建委托；设置的备份、图鉴、事务、剧情和应用管理子页可返回上一层，回收后重建页面路径。同标题刷新替换当前页，避免重复入栈；缺少重建委托的子页暂不回收。图鉴重建委托保留用户最后选择的词条。
- `ITabletTaskLifecycle` 统一通知视图创建/恢复、前台、后台、视图回收和任务关闭。音乐回收/关闭时暂停界面调度并清除静态控件引用，保留播放与选页状态；后台音乐提示走系统通知通道。岁月对话用任务状态保留历史，主动关闭任务后清除；现有快捷回复不代表真实 AI 或实时运营分析。
- 最近任务卡切回原任务；用户关闭卡片才结束任务。内存回收按最近激活顺序处理非活动视图，回收前暂存 `TextField` 值与 `ScrollView.scrollOffset`；恢复文本通过普通 `value` setter 通知控件回调；恢复滚动会等待有效视口和目标范围，最多一秒后按当前范围限幅。Android `Application.memoryUsageChanged` 提供系统高/临界压力信号，Windows 另用 Unity 分配内存软预算轮询。该机制不承诺后台进程保活。
- `TabletEdgeGesture` 只跟踪一根从屏幕边缘开始的触点：上沿左右区分别下拉通知/控制面板；底沿上滑后停留 0.28 秒会在松手前打开最近任务，快速上滑回桌面；侧沿只接受向内滑动。监听器不截获指针，侧沿过滤按钮、文本框、滑块、开关和滚动区；锁屏清除手势状态且不接受新手势。需用 Windows 触屏与 Android 真机验证滚动/拖动误触和多指行为。
- 通知与控制面板互斥，面板按横竖屏和宽高自适应；设置页在 760px 以下切单列，宽屏保留侧栏。`KeyBindings.ResetToDefaults()` 删除 `KB_` 键位项并保存，不清除其他 `PlayerPrefs`。
- Unity 6000.5.8f1 编译及 `TabletInteractionReview.Batch` 通过，日志 `tools/compile/tablet_interaction_review_lifecycle_final_20261027.log`，进程退出码 0，包含 `TABLET_INTERACTION_REVIEW_OK`。覆盖手势、草稿回调、返回/重绑定、锁屏、设置任务与子页回收重建、图鉴词条/直达、岁月历史及生命周期/音乐界面引用释放。音乐检查没有播放真实音频。独立 `ScrollBatch` 在无图形批处理下视口为 NaN，返回 `TABLET_SCROLL_REVIEW_NOT_RUN`（`tools/compile/tablet_scroll_review_20261027.log`，退出码 2）。滚动位置、Play Mode、真实触屏、输入法和 Android 仍需验证。
- 此工作树原先缺少 36 个与已跟踪 `.meta` 对应的音视频文件；已从本机原工程复制并逐个核对 SHA-256。这些被 Git 忽略的媒体仅存在于当前工作树，其他工作树需要自行准备。

最新状态：用户要求以双AI分工完成整体体验，完整范围及验收见 [体验升级](TABLET_EXPERIENCE_UPGRADE.md)。反重力独立ACP实际文件读写及受控原生命令探针已通过，当前模糊工程任务已发送，不再限于文本交付；具体本单只有六份文件写入权限。下方仅文本/未验收说明为历史记录；外观消费者与存储目前已由顶部所列Unity日志验收。MiMo新单基于更新后源码复核设置/导航，避免沿用旧审计结论。

## 外观偏好接入（不是列车外形设计）

反重力返回`TabletPresentationPreferences`及`TabletPresentationSettingsView`，Codex审查后接入个性化分类9。独立文件`TabletSystem/presentation-v1.json`保存在应用持久化目录，覆盖壁纸压暗、解锁减少动效、系统面板高对比度与强调色；不修改3D场景光照、VN样式或音乐独立设置。高对比度目前明确限于系统面板/该外观页，不宣称所有App已经统一主题。默认恢复只处理此文件；新版本文件只读，坏版本/写入失败保留原文件。

审查修复：不接受先删原文件再移动临时文件的降级路径；缺失schemaVersion视为损坏；恢复默认允许显式修复默认值状态的坏文件；非法强调色/非有限压暗值拒绝；视图离开面板后取消订阅。Codex还移除了开发者页无确认`PlayerPrefs.DeleteAll`入口，锁屏设置改为真实的轻触/空格操作说明，去掉空回调唤醒开关；无障碍高对比度入口统一导航到外观设置。没有改动开发者经济调试函数。

`TabletPresentationStorageReview`与扩展`TabletSystemShellReview`提供独立路径/真实UI验证。`tablet_presentation_runtime_stdout.log`退出0，`TABLET_PRESENTATION_STORAGE_OK`和`TABLET_PRESENTATION_RUNTIME_OK`通过：JSON往返、写入失败原文件保留、非法值、缺版本恢复、未来版本只读、真实分类9控件、壁纸即时压暗、减少动效即时解锁、默认恢复取消/确认；原通知/控制面板回归同轮通过。截图位于`tools/compile/tablet_presentation_review_v1/`。外观模块来自ACP源码交付，Codex修正和集成不等同反重力直接写入工作区。

## 有工作量的完整模块派单

用户随后明确要求双方承担真正工程任务：`CODEX-AGY-TABLET-BLUR-MODULE-20261023`要求模糊服务、实际Gaussian Shader、独立UI捕获预览、验证入口及文档五项交付；`CODEX-MIMO-TABLET-FULL-AUDIT-20261023`附完整24类设置源码和消费者定位，要求逐项审计、状态矩阵、>=15验收用例及后续任务卡。ACP客户端增加30..1200s受限超时参数，长任务使用600s，超时保留partialReply并按任务ID独立保存结果，防止原结果被覆盖；工具权限未扩大。

MiMo全量正文约2.15万字符已交付并存入`dispatch/reports/20261023_mimo_tablet_full_audit.md`，是基于提供材料的文本审计而非运行验收。反重力约3.3万字符正文已返回，但最后的验证脚本在finally内截断，五项交付未收齐，不能标为完整模块或已验收；源码先留`dispatch/reports/20261023_agy_tablet_blur_module.md`，未将不完整脚本放入Assets。

补交回执`dispatch/reports/20261023_agy_tablet_blur_completion.md`约9500字符，验证脚本末尾仍未收齐，文档未到；状态保持待补全/审查，未启用真实模糊，也没有未结束的代理任务被当作后台持续开发。

## 用户最新角色调整（覆盖下方历史分工）

用户要求Codex只分配和协调任务，不再亲自编写游戏实现。Codex已停止外观模块本地编码；五份未验收变更、测试要求及剩余缺口交由Antigravity负责，见[实现接管单](dispatch/orders/CODEX-AGY-TABLET-IMPLEMENTATION-TAKEOVER-20261023.md)。MiMo的完整设置审计已返回，原文`dispatch/reports/20261023_mimo_tablet_full_audit.md`。Codex负责文件归属、派单台账和验收证据核对，不把代码正文视为已应用或已通过。

现有ACP客户端只交付文本，尚未开放对方工作区写入和终端能力；该执行接管须单独接通核验。当前代码未编译/运行验收，保持待验收状态。此前“Codex集成”的描述是角色调整前历史，后续工程由AGY接管。

## 第二批实际投递

用户明确要求“投递”后，已经原生ACP发送 `CODEX-AGY-TABLET-PRESENTATION-20261023`（反重力3.8 Flash / Medium）和 `CODEX-MIMO-TABLET-SETTINGS-MATRIX-20261023`（MiMo2.6 Flash），客户端分别输出`ACP_TASK_SENT`。配置在各自新会话中设置核验。

反重力负责外观偏好独立JSON/设置视图代码（减少动效、高对比度、强调色、壁纸压暗、局部恢复默认和失败保护）、具体消费端接入建议，以及真实背景捕获与高斯模糊技术方案。MiMo收到带行号的现有设置源码节选，负责区分真实效果/仅保存/无回调/占位，整理统一行为与验收矩阵。代码返回后仍需Codex审核集成，不能因为代码文本已返回就宣称偏好已在桌面生效；模糊方案交付也不等于模糊实现。两方都不得修改正在另一聊天推进的音乐模块及经济/驾驶模拟核。当前交付状态以[派单台账](dispatch/QUEUE.md)为准。

用户要求将平板作为跨应用的一体化系统推进。Codex负责总体接口、集成和Unity验收；Antigravity负责主要实现；MiMo负责交互审计、信息提炼及验收建议。经原生ACP分别投递 `CODEX-AGY-TABLET-SHELL-20261023` 和 `CODEX-MIMO-TABLET-AUDIT-20261023`。本轮客户端提供任务内源码事实与接口，不开放文件写入/终端：反重力返回代码，由Codex审查落盘，不宣称对端直接修改了工作区。

## 首批范围

通知/控制面板跨应用存在，面板互斥，外点关闭，Escape优先关闭系统面板；锁屏隐藏并关闭面板。通知使用实际投递的标题/正文/时间，容量32条，可逐条删除/清空；没有演示通知填充。控制首批只包含本机勿扰通知和现有设置入口，不声称连接真实Wi-Fi/蓝牙、同步账户或改变设备亮度。音乐模块及其独立存储不属本轮修改范围。

`TabletShellState` 与 `TabletShellView`已由反重力返回完整代码，原文保存在 `dispatch/reports/20261023_agy_tablet_shell_reply.txt`，实际会话 `0cd2a13e-e892-4292-a95e-eb80015934aa`，`gemini-3.8-flash-medium`与`thinking_level=medium`经配置返回核验。Codex落盘后修正遮罩与入口层级、44px目标、只读通知集合、长标题和尺寸边界；`GameMainUI`保留48px系统栏区域，Escape先关面板，锁屏清除遮罩。原有应用提示接入通知列表，勿扰时收存而不弹出提示；勿扰只保存在本次进程内，不影响声音。旧固定信号格删除，铁路内网名称只是世界观标记，不代表已联网。

MiMo回执 `dispatch/reports/20261023_mimo_tablet_audit.md`，会话 `ses_ffe5e97cecaf3ffeGmyaUE2tok`，实际 `xiaomi-mimo-token-plan/mimo-v2.6-flash`。采纳面板互斥/外点关闭、Escape优先、锁屏清理、避免遮挡和勿扰真实行为五项检查。其意见基于任务附带事实，未独立全面读取源码或联网研究。

编译/运行检查由 `TabletSystemShellReview.Batch`执行：独立空场景、独立音乐存储、真实GameMainUI入口、UI事件与1440/1024布局截图。最终 `tools/compile/tablet_shell_v3_stdout.log`退出0，`TABLET_SHELL_STATE_OK`与`TABLET_SHELL_RUNTIME_OK`通过；包括面板切换的实际UI拾取、应用提示收存/勿扰、Escape分层、外点关闭、清空、设置入口、锁屏/再解锁、后台文字输入隔离与两种尺寸。截图 `tools/compile/tablet_shell_review_v3/`。使用合成UI事件，不代表Android真机触摸验收；通知跨进程持久化、实际业务生产者与沉浸模式仍未实现。

首轮检查在解锁420ms动画完成前判断，曾报“Unlock did not show shell”；改为等待真实时间后通过。图像复查发现应用提示条后加入根节点会盖住系统面板，现将其放于系统层下；打开面板保存/转移焦点，关闭时尝试恢复原焦点。为防后台输入，开放系统面板时根节点捕获并拦截来自后台的键盘事件。

由于系统栏改变所有应用的可用高度，另外执行现有 `RailwayMusicTerminalReview.Batch`，`tablet_shell_music_regression_stdout.log`退出0、`MUSIC_REVIEW_OK`通过：实际音乐入口、播放/恢复、歌词/输入框快捷键及1024布局未出现回归。未修改音乐源码。图像人工复查为系统层检查图，非真机实听验收。

## 后续分批

1. 系统导航与通知：首批基础模块；后续接实际订单/经营等生产者、分类与持久化策略，明确勿扰只控制通知呈现。
2. 设置与个性化：审计每个现有设置项，区分真实效果与占位；统一桌面/应用主题、动效开关和触摸导航，避免保存开关却不产生效果。反重力编码，MiMo整理状态矩阵。
3. 背景模糊与全域视觉：先验证UI背景捕获与渲染管线，再实现可调降采样模糊、遮挡层级与性能回退；覆盖Windows/Android目标。半透明色块不是高斯模糊完成证据。

## 验收重点

系统入口不得挡住App关闭按钮；关闭面板不得退出App；输入框/重绑定不得被快捷键抢占；锁屏与重新打开不能残留遮罩；重复构建/销毁不重复订阅。窗口缩放和触摸操作需要单独验证。实现状态以派单回执、源码与Unity日志为准。

## 已查阅的一手设计资料

Codex查阅[Android系统栏](https://developer.android.google.cn/design/ui/mobile/guides/foundations/system-bars?hl=en)：系统入口应跨应用可达，并检查各屏幕尺寸下控件不被遮挡。本项目采用独立系统栏区域，是游戏内模拟布局，不是原生Android WindowInsets实现。[AOSP设置设计指南](https://source.android.com/docs/core/settings/settings-guidelines)用于后续设置层级与反馈审计；不以参考文档存在推断本项目功能已经实现。


## 2026-10-23 preview compile compatibility

TabletBlurPreview review helpers now send a public NavigationSubmitEvent to each Button instead of calling inaccessible Clickable.Invoke. This removes CS0122 in Unity 6000.5.8f1; cab_fan_v25b_stdout.log compiles and exits 0. This is compile validation only for the blur preview, not proof of pointer routing, Gaussian quality or tablet integration.


## Settings compatibility repair during cab review

Restored the existing ShowAffairsPage/ShowStoryPage entry points from HEAD after a concurrent settings edit removed methods still called by GameMainUI. OnRestoreApp now matches actual SystemAppsEasterEgg.RestoreResult.CapsuleTriggered/InvalidIndex, replacing nonexistent AllRestored/Failed; feedback identifies capsule activation or invalid index. This is a narrow compile repair, not tablet runtime acceptance.


## 2026-10-24 系统面板真实背景高斯模糊接入完成 (Antigravity)

- **生产接入**：`TabletGaussianBlur` 二阶可分离 9-tap 归一化高斯模糊服务接入正式系统面板 (`TabletShellView` + `GameMainUI`)，彻底替换原纯色遮罩层占位。
- **捕获管线**：支持双路径捕获——离屏目标纹理模式 (`targetTexture != null`，用于批处理自动化核验及离屏管线，GPU 直接 blit 零延迟) 与屏幕空间模式 (`ScreenCapture.CaptureScreenshotIntoRenderTexture` 于 `WaitForEndOfFrame` 执行)。
- **防递归与防拖影**：面板打开瞬间先行 `PrepareForCapture()` 保证系统浮层透明度为 0，捕获完成后注入 `_blurBackground` 并恢复透明度，彻底杜绝浮层自身递归模糊与拖影。
- **资源管理与刷新策略**：采用按需刷新策略，仅在面板开启和视口分辨率发生变化时按需捕获重算，严禁每帧分配 RenderTexture；`OnDisable` 与 `OnDestroy` 显式释放 PingPong 与捕获缓冲。
- **降级与无障碍保证**：高对比度模式禁用模糊并启用实色深底遮罩；Shader 不支持或硬件受限时安全回退至扁平半透明 scrim；尊重 `ReduceMotion` 动效偏好。
- **验证证据**：Unity 6.5 batch 编译 0 `error CS`；`TabletSystemShellReview.Batch` Play Mode 自动化核验通过，包含面板打开模糊显现、面板关闭模糊清理、Escape 分层、勿扰、设置切换与 1440/1024 自适应；`TabletGaussianBlurReview.Batch` 算法验证通过。截图输出位于 `tools/compile/tablet_presentation_review_v1/`。


## 2026-10-25 设置页「通知与状态栏」接入系统面板 (Antigravity)

- **生产接入**：设置页（`TabletSettingsAppUI`）增加独立分类 11「通知与状态栏」详情页，彻底替换原三行通用占位。
- **系统面板入口**：通过 `GameMainUI.OpenSystemPanel` / `SetOpenSystemPanelHandler` 真实拉起系统面板：
  - 「打开通知中心」按钮（`settings-open-notifications-btn`）请求 `TabletSystemPanel.Notifications`；
  - 「打开控制面板」按钮（`settings-open-controls-btn`）请求 `TabletSystemPanel.Controls`；
  - 面板打开保留原有背景捕获模糊、半透明遮罩与 Escape 优先级。
- **安全降级处理**：未注入面板回调且无 `GameMainUI` 宿主时，页面展示降级说明标签（`settings-notifications-fallback-note`），点击按钮提供准确的未就绪 Toast 提示，不抛出任何异常。
- **运行事实对齐**：页面明确阐释已验证机制——通知来自应用实际提示、最多收存 32 条；开启勿扰时保留通知收存、仅屏蔽悬浮横幅；勿扰当前仅在进程内有效；内网沙箱运行、状态栏不虚拟 Wi-Fi/蓝牙/电池。
- **最终验证**：修正后的 `TabletSettingsNotificationReview.Batch` 日志 `tools/compile/tablet_settings_notifications_review_codex_20261025.log` 中前三项通过，第 4 项如实标记 `NOT RUN`，总标记为 `TABLET_SETTINGS_NOTIFICATIONS_REVIEW_PARTIAL`，退出码 0。随后独立运行 `TabletSystemShellReview.Batch`，日志 `tools/compile/tablet_system_shell_review_complete_20261025.log` 输出 `TABLET_SHELL_STATE_OK`、`TABLET_SHELL_RUNTIME_OK`、`TABLET_PRESENTATION_RUNTIME_OK`，Unity 退出码 0；验证通知状态、面板互斥/切换、遮罩关闭、Escape、勿扰收存、锁屏、模糊背景及 1440/1024 布局。设置分类 11 与系统壳回归验收完成；Android 实体设备触控 QA 未执行。


## 2026-10-26 通知中心未读与本地状态闭环 (Antigravity)

- **未读状态闭环**：
  - `TabletShellState` 引入精确 `UnreadCount` 统计与 `TabletNotification.IsRead` 标志。新通知通过 `Post` 产生时置为未读，UnreadCount 增加；
  - `TabletShellView` 通知入口按钮（`tablet-notifications-open`）新增绝对定位未读角标（`tablet-notifications-badge`）。未读数为 0 时隐藏，大于 0 时显式红底白字小圆标，上限格式化为 `99+`，配置有可访问提示（`tooltip = $"{unread}条未读通知"`），严格内嵌于入口按钮且不遮挡状态栏；
  - 打开通知面板（`TogglePanel(TabletSystemPanel.Notifications)`）后调用 `MarkAllAsRead()` 即时标记全部已读，角标隐藏；逐条关闭（`Dismiss`）、全部清除（`ClearNotifications`）及 32 条容量上限自动淘汰均准确同步未读计数与 UI。
- **勿扰偏好跨启动保留**：
  - 勿扰开关状态持久化于独立配置文件，重启后自动恢复；
  - 开启勿扰时，应用提示仍进入通知列表收存，但抑制浮层横幅 Toast；关闭勿扰时恢复横幅；不触碰音乐、游戏声音或行车系统。
- **独立本地存储与安全边界**：
  - 新增 `TabletNotificationStorage`（schemaVersion 1），持久化文件位于 `Application.persistentDataPath/TabletSystem/notifications-v1.json`；
  - 采用临时文件写入加原子替换机制（`.tmp` + `File.Replace` / `File.Move`）；
  - 坏文件保护：遇到格式损坏、空内容或缺少版本时不覆写原文件并回退默认值；高版本（`schemaVersion > 1`）仅只读，禁止覆盖写入；写入失败记录脱敏诊断日志（绝不输出通知标题或正文），内存操作依然可用；
  - 绝对不写入经营存档、`PlayerPrefs.DeleteAll` 键域或云端。
- **系统工具接线与生命周期**：
  - `TabletSystemToolsAppUI.SetToastHandler` 与 `GameMainUI.ShowBackupToast` 真实接线，时钟（闹钟/授时/秒表）、日历与气象监视的实际提示完整接入系统通知流；
  - `GameMainUI.OnDestroy` 时解绑回调（`SetToastHandler(null)`），避免旧实例引用；无 handler 时安全降级为 `Debug.Log`，不抛异常。
- **审查与验证结果**：
  - 运行命令：`& 'D:\Unity Hub\Unity 6.5\Editor\Unity.exe' -batchmode -projectPath 'D:\Unity Project\RailwayRenaissance' -executeMethod TabletSystemShellReview.Batch -logFile tools/compile/tablet_notification_state_review_20261026.log`
  - 日志输出确认：`TABLET_SHELL_STATE_OK`、`TABLET_PRESENTATION_STORAGE_OK`、`TABLET_NOTIFICATION_STORAGE_OK`、`TABLET_SHELL_RUNTIME_OK`、`TABLET_PRESENTATION_RUNTIME_OK`，Unity 进程退出码 0。
  - 截图输出更新位于 `tools/compile/tablet_presentation_review_v1/`。


## 2026-10-28 平板任务恢复与释放实际运行回归 (T316 / Antigravity)

- **任务根节点与焦点引用清空**：
  - 在 `GameMainUI.CloseTabletTask` 中，增加 `task.Root = null;` 与 `task.LastFocusedElement = null;` 清空，切断 `TabletTaskSession` 对已关闭任务根视觉树的强引用。
  - 在 `GameMainUI.CloseAllTabletTasks` 中，增加 `task.Root = null;`，配合桌面聚焦清空与页面栈清理，确保已注销任务在垃圾回收时无根存留。
  - 在 `TabletNotesAppUI.ReleaseTaskView` 中防御性兼容 `root == null` 场景，并在关闭或回收时安全清空静态 TextField 与 Label 引用。
- **UI Toolkit 调度与 WeakReference 回归验证**：
  - 在 `TabletInteractionReview.Batch` 中扩充真实 Unity 批处理回归：
    - **归途 (Return Journey)**：前序剧目完成（写入 `ArchiveStory_prologue_01_news`）后，通过任务后台回收再前台唤醒，下一幕（`prologue_02_day0`）按钮即时从“未解锁”更新为“开始本幕”，按钮 `enabledSelf == true` 且处于可交互状态（断言通过，输出 `TABLET_RETURN_JOURNEY_PROGRESSION_OK`）。
    - **RDA 运营数据前台即时同步**：修改 `GameData.Money`、`Trust`、`TrainCondition`、`ExpectedPassengers` 等核心指标后，由占位任务切回 RDA 前台，即时触发数据重算与面板标签重绘，正确反映数值变更与“亟待大修”状态（断言通过，输出 `TABLET_RDA_DATA_UPDATE_OK`）。
    - **弱引用 (WeakReference) 与真实 GC 释放**：对笔记应用（`TabletNotesAppUI` 单任务关闭）与设置图鉴（`TabletSettingsAppUI.ShowTipsPage` 全任务关闭）分别挂载 `WeakReference` 监视视图根节点、内部词条标签与输入框。通过 `desktop.Focus()`、关闭独立审查窗口以解绑 UI Toolkit Panel 的事件调度器与焦点控制器强引用，经过受控 3 轮 `GC.Collect() + GC.WaitForPendingFinalizers()` 后，全部 6 个弱引用对象（`notesRoot`、`titleField`、`bodyField`、`settingsRoot`、`tipsPage`、`termLabel`）均确认已脱离强引用链并被 GC 彻底回收（`!weakRef.IsAlive` 全部成立，输出 `TABLET_WEAKREF_RELEASE_OK`）。
- **运行验证结果**：
  - 命令：`Start-Process -FilePath "D:\Unity Hub\Unity 6.5\Editor\Unity.exe" -ArgumentList "-batchmode -projectPath ""D:\Unity Project\RailwayRenaissance"" -executeMethod TabletInteractionReview.Batch -logFile ""D:\Unity Project\RailwayRenaissance\tools\compile\t316_final_run.log""" -Wait -PassThru`
  - Unity 进程退出码 0，日志确认包含 `TABLET_INTERACTION_REVIEW_OK` 完整断言链。


## 2026-10-29 系统面板与最近任务图形交互全量回归 (T317 / Antigravity)

- **最近任务与后台输入隔离与焦点恢复**：
  - 运行时焦点隔离：在 `shell-review-input` 文本输入状态下打开最近任务，键盘事件在 `root` capture 阶段被拦截，无法修改后台文本内容；
  - 最近任务关闭机制闭环：覆盖 Escape 退出、系统返回键（`RequestSystemBack`）退出以及点击暗色遮罩（scrim）退出三种路径，退出后均成功恢复原输入框焦点（`root.panel.focusController.focusedElement == input`）；
  - 焦点销毁安全退回保护：当任务聚焦元素在最近任务或系统面板打开期间被动态销毁移除时，关闭时安全降级聚焦至桌面（`desktop`）或 root，杜绝 UI Toolkit 内部悬挂空焦点。
- **双路径模糊捕获零延迟与跨比例分辨率自适应**：
  - 离屏目标纹理模式（`targetTexture != null`）：直接于 `TriggerShellBlurCapture` 中执行 GPU 同步 Blit 与降采样模糊，彻底规避批处理模式下 `WaitForEndOfFrame` 不触发的问题；
  - 壳层防叠与自适应采样：采样前 `_overlay.style.opacity = 0`，采样完成后恢复为 1 并注入模糊纹理，确保背景不包含自身面板层级、杜绝反复变暗；
  - 跨比例图形核验：在 1440x900 (16:10) 与 1024x768 (4:3) 两种典型分辨率下验证控制中心与通知中心的自适应布局、边界不裁剪及互斥切换。
- **设置子页返回、同名页替换与全部关闭**：
  - 设置应用子页（`ShowTipsPage` 术语图鉴）正常展开，同名页再次请求时触发原地替换而非重复压栈；
  - `RequestSystemBack` 安全弹栈并恢复父页显示；
  - `CloseAllTabletTasks` 清理全部任务并隐藏应用层，安全回退到桌面壁纸层。
- **运行验证结果**：
  - 批处理命令：`Start-Process -FilePath "D:\Unity Hub\Unity 6.5\Editor\Unity.exe" -ArgumentList "-batchmode -projectPath ""D:\Unity Project\RailwayRenaissance"" -executeMethod TabletSystemShellReview.Batch -logFile ""tools/compile/t317_shell_review.log""" -Wait -PassThru`
  - 退出码：`0`
  - 日志包含：`TABLET_SHELL_STATE_OK`、`TABLET_PRESENTATION_STORAGE_OK`、`TABLET_NOTIFICATION_STORAGE_OK`、`TABLET_SYSTEM_SHELL_GRAPHIC_REVIEW_OK`；
  - 输出 10 张真实渲染截图至 `tools/compile/tablet_presentation_review_v1/`。

## 2026-10-29 触控手势与 Android 大屏适配全量回归 (T318 / Antigravity)

- **边缘手势判定决策树与状态机 (`TabletEdgeGesture`)**：
  - **顶部边缘下拉**：顶部有效高度 32px，以屏幕宽度中线为界；左侧区域向下滑动（dy > 40px, |dy| > 1.2 * |dx|）唤出通知中心（`TabletSystemPanel.Notifications`），右侧区域向下滑动唤出控制中心（`TabletSystemPanel.Controls`）；
  - **底部边缘上滑**：底部导航栏高度（44px）内向上滑动；快速上滑释放触发回桌面（`TabletGestureAction.Home`）；上滑后停留超 0.28 秒即时触发最近任务（`TabletGestureAction.Recents`），后续松手标记为 Consumed，杜绝误触发回桌面；
  - **侧沿向内滑动**：左右边缘各 24px 区域内，左边缘向右内滑（dx > 36px）或右边缘向左内滑（dx < -36px）统一触发全局系统返回（`RequestSystemBack`）；
- **操作冲突严格隔离与多指抑制**：
  - **直接操控目标免疫 (`IsDirectManipulationTarget`)**：在 `PointerDown` 阶段向上追溯 VisualElement 树，凡命中 `Button`、`TextField`、`Slider`、`Scroller`、`ScrollView`、`Toggle`、`music-progress`、`track-bar`，以及反射检查 `MusicPlayerBarView.PlayerBarHandle`（`progressTrack`、`volSlider`、`root`）时，立即置 `blockDirect = true`，严禁截断音乐进度拖拽、列表滚动或按钮点击；
  - **软键盘与输入框保护**：`TouchScreenKeyboard.visible` 为真时全阻断系统手势，杜绝输入文字时误触手势；
  - **多点触控与第二指抑制**：`activeTouchPointers.Count > 1` 时立即重置手势判定状态机，后续触点绝对不触发任何系统边缘手势；
  - **手势释放与指针捕获闭环**：在 `root` 注册 `PointerCancelEvent` 与 `PointerCaptureOutEvent`，在触控点被外部控件捕获、释放或系统取消时即时清理 `activeTouchPointers`，杜绝触点泄露与手势悬挂；
- **屏幕旋转与跨比例大屏自适应 (16:10 / 4:3 / 3:4 竖屏)**：
  - **尺寸突变归零**：在 `root` 注册 `GeometryChangedEvent`，并在 `OnApplicationFocus`/`OnApplicationPause` 中调用 `ResetSystemGesture()`，窗口发生旋转或比例变化时立即重置手势，零粘连状态；
  - **三比例真实渲染**：覆盖 1440x900 (16:10 横屏)、1024x768 (4:3 横屏) 与 768x1024 (3:4 竖屏) 全分辨率适配，控制中心与通知中心弹窗具备边界保护（`worldBound.xMin >= 0 && worldBound.xMax <= width`），无越界裁剪。
- **运行验证结果与图形证据**：
  - 批处理命令：`Start-Process -FilePath "D:\Unity Hub\Unity 6.5\Editor\Unity.exe" -ArgumentList "-batchmode -projectPath ""D:\Unity Project\RailwayRenaissance"" -executeMethod TabletGestureReview.Batch -logFile ""tools/compile/t318_gesture_review.log""" -Wait -PassThru`
  - 退出码：`0`；
  - 日志断言通过：`TABLET_GESTURE_STATE_OK`、`TABLET_GESTURE_GRAPHIC_REVIEW_OK`；
  - 回归测试通过：`TabletInteractionReview.Batch` (退出码 0, `TABLET_INTERACTION_REVIEW_OK`)、`TabletSystemShellReview.Batch` (退出码 0, `TABLET_SYSTEM_SHELL_GRAPHIC_REVIEW_OK`)；
  - 真实输出 10 张测试截图至 `tools/compile/tablet_gesture_review_v1/`：
    1. `01-portrait-desktop.png`: 768x1024 竖屏桌面解锁自适应；
    2. `02-portrait-notifications.png`: 竖屏顶部左侧下拉通知中心；
    3. `03-portrait-controls.png`: 竖屏顶部右侧下拉控制中心；
    4. `04-landscape-recents-hold.png`: 1440x900 底部上滑悬停唤出最近任务；
    5. `05-music-bar-isolation.png`: 音乐播放底栏进度条拖拽冲突隔离；
    6. `06-multitouch-isolation.png`: 多点触控第二触点手势抑制；
    7. `07-rotation-recovery.png`: 屏幕旋转与分辨率切换零粘滞恢复；
    8. `08-softkeyboard-input-isolation.png`: 文本输入与软键盘状态手势阻断；
    9. `09-edge-back-navigation.png`: 侧沿向内滑动触发图鉴子页出栈返回；
    10. `10-responsive-4x3-controls.png`: 1024x768 (4:3) 响应式停靠与防裁剪。
- **Android 物理真机状态说明**：
  - 当前环境无外接 Android 物理触控板/手机（无连接的 `adb devices`），因此物理真机触控体验标记为 **`NOT_RUN`**，绝不将 Unity 批处理模拟断言混淆为真机通过；附带详细真机手工测试规范。

## 2026-10-29 设置与控制中心可用状态闭环 (T319 / Antigravity)

- **控制中心高价值快捷开关矩阵 (`TabletShellView.RenderControls`)**：
  - **勿扰通知 (`tablet-quiet-toggle`)**：读写 `TabletShellState.QuietMode`，激活态显示 `#3d6147` 翠绿背景，静默屏蔽悬浮提示横幅；
  - **系统高对比 (`tablet-high-contrast-toggle`)**：联动 `TabletPresentationPreferences.HighContrast`，开启后壳层切换为纯黑 `#000000` 并将背景暗度提至 0.85，关闭高斯模糊以保读屏性能；
  - **减少动效 (`tablet-reduce-motion-toggle`)**：联动 `TabletPresentationPreferences.ReduceMotion`，开启后锁屏解锁跳过 420ms 延时动画即时呈现桌面；
  - **主题强调色 (`tablet-accent-cycle`)**：循环切换 `TabletAccent.Amber` (琥珀金) → `Teal` (青绿) → `Blue` (钴蓝)，即时更新全面板边框与高亮描边；
  - **壁纸防眩光 (`tablet-wallpaper-dim-toggle`)**：切换壁纸压暗（0% 与 30% 档位），联动 `desktopScrim.style.backgroundColor`；
  - **系统音频静音 (`tablet-audio-mute-toggle`)**：联动 `GameData.MasterVolume`，点击即时静音至 0，再次点击按记忆音量恢复；
- **设置双向实时同步 (Bidirectional Realtime Sync)**：
  - **分类 11 (通知与状态栏)**：新增 `settings-quiet-toggle-row` 胶囊开关与 `settings-clear-notifications-btn`，修改即时调用 `SetQuietMode(v)`，触发 `_state.Changed` 并刷新控制中心磁贴；
  - **分类 9 (个性化)**：`TabletPresentationSettingsView` 订阅 `_prefs.Changed`，控制中心修改与设置内修改实时互相同步，无递归调用；
- **沙箱隔离与真实不可用状态标定 (NOT_RUN)**：
  - 杜绝虚构开关与假蓝牙/Wi-Fi：控制中心增加 `settings-hardware-offline-box` 离线指示卡片，分类 4 (WLAN)、5 (蓝牙)、19 (电池) 均明确标注工业车载沙箱硬隔离，非移动消费级硬件，明确标注 **`NOT_RUN`**；
- **冷启动与容灾降级保障**：
  - `presentation-v1.json` 与 `notifications-v1.json` 磁盘持久化在冷启动新实例中无损还原；
  - 损坏 JSON 文件（语法破坏、版本缺失）安全降级至默认状态，控制面板提示 `LastError` 诊断，严禁覆盖或损毁原文件；更高版本（schemaVersion > 1）自动置为只读模式；
- **全量批处理断言与图形验证**：
  - 批处理命令：`Start-Process -FilePath "D:\Unity Hub\Unity 6.5\Editor\Unity.exe" -ArgumentList "-batchmode -projectPath ""D:\Unity Project\RailwayRenaissance"" -executeMethod TabletSettingsControlReview.Batch -logFile ""tools/compile/t319_control_review.log""" -Wait -PassThru`
  - 退出码：`0`；
  - 标志断言通过：`TABLET_SETTINGS_CONTROL_STATE_OK`、`TABLET_SETTINGS_CONTROL_GRAPHIC_REVIEW_OK`；
  - 回归测试全绿：T318 (`TabletGestureReview.Batch` 退出 0)、T317 (`TabletSystemShellReview.Batch` 退出 0)、T316 (`TabletInteractionReview.Batch` 退出 0)；
  - 真实输出 10 张测试截图至 `tools/compile/tablet_settings_review_v1/`。

## 2026-10-31 HyperOS 布局校正（Claude / feat/music-app-v2）

按真实 HyperOS Pad 参考截图校正：状态栏叠在壁纸上；通知中心为整屏模糊上居中一列、控制中心为靠右一列；超级岛紧凑态留在状态栏左侧、点击后在屏幕上方正中展开；顶部触发区 24px→48px；应用窗口与顶栏默认浅色；新增 `TabletTheme`、`TabletIcons`、`TabletFonts`（MiSans）。完整描述、验证日志与未验证项见 [TABLET_HYPEROS_PAD_SUPER_ISLAND.md](TABLET_HYPEROS_PAD_SUPER_ISLAND.md)（v2.0 取代 v1.0）。

此前 2026-10-29 归档的 `tablet_hyperos_aesthetic_v1` 截图存在读取时机错误（截到上一阶段画面），不能作为视觉证据；`TabletHyperOSAestheticReview.Capture` 已改为延迟到渲染后读取。控制面板中原先显示给玩家的 `NOT_RUN`、`沙箱隔离` 等调试字样已移除，改为“车载内网 · 离线沙箱”说明。

## 2026-11-15 桌面拖拽、边缘手势与滑条修复（Claude / feat/vn-term-backlog-icons）

- **桌面图标拖拽**：长按约 480 ms 拿起（手指抖动容忍 18 px），拖到「铁路」文件夹**中间一半**区域放入，拖到别的图标上互换，拖到空格放置；贴屏幕左右边缘（40 px）停 0.9 s 翻页；文件夹里的图标拖出面板（外扩 36 px）后回到桌面。排布保存在 PlayerPrefs `TabletDesktopLayout_v1`（`TabletDesktopLayout.cs`），手势在 `TabletDesktopDrag.cs`，`GameMainUI` 负责重建图标。刚放下的 0.3 s 内图标点击不当作“打开应用”。
- **Dock**：固定 7 个（米家、岁月 · AI对话、媒姬百科、浏览器、安全中心、笔记、相册）+ 最近使用的最多 3 个后台应用（关掉后台任务即消失）。其中「互联 / 搜索 / VPN」是按用户要求用现有应用平替，等用户给出平板实际设置再换。
- **边缘手势**：底部热区 48、侧边 32、顶部 48；上滑 56 px 且竖直分量大于水平即回桌面；侧滑返回 64 px。手势起点下面的按钮/滚动区不再拦手势，只拦输入框、滑块和音乐进度条；别的控件抢走或释放指针不再取消手势；占用超过 2 s 的手势视为过期。拖着手势线松手回桌面时，应用从当前缩小姿态继续缩小上飘淡出。
- **桌面翻页**：两页常驻 Flex、只改 translate，不再每帧改透明度，也不再用 display 切换，避免第二页首次出现时整页重排版、重画造成的一下卡顿。
- **亮度/音量滑条**（`TabletShellView.CreateVerticalSlider`）：按下即独占指针，抬起/取消/被抢走/被移除统一收尾；拖动期间推迟界面重建；位置用屏幕坐标；音量拖动实时生效。
- **验证**：`TabletGestureReview`、`TabletSystemShellReview`、`TabletSettingsControlReview`、`TabletDesktopLayoutReview`、`TabletHyperOSAestheticReview` 批处理均通过。**未验证**：真人触屏/鼠标下的手感与上述阈值是否合适。
