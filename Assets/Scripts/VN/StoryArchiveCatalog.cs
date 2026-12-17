using System;

public static class StoryArchiveCatalog
{
    public sealed class CgInfo
    {
        public string id;
        public string title;
        public string condition;
        public string imagePath; // Resources 路径（无扩展名），可为空
    }
    public sealed class ArchiveInfo
    {
        public string id;
        public string name;
        public string type;   // 职务/分类
        public string intro;  // 简介
        public string condition;
        public string prefsKey;
    }
    public sealed class MusicInfo
    {
        public string id;
        public string title;
        public string category;    // "BGM" 或 "歌曲"
        public string clipName;    // Resources/bgm 下的文件名（无扩展名）
        public string condition;
    }
    public sealed class SceneInfo
    {
        public string id;
        public string title;
        public string condition;
        public string imagePath;   // Resources 路径（无扩展名），可为空
    }
    public sealed class ChapterInfo
    {
        public string id;
        public string title;
        public string summary;     // 章节简介
        public string scriptName;  // 回看时加载的 JSON 脚本
        public string condition;
    }
    public static readonly CgInfo[] Cgs =
    {
        new CgInfo { id = "cg_day0_leave",   title = "启程·0721 升空",     condition = "启程时解锁",   imagePath = "cg/cg_day0_leave"   },
        new CgInfo { id = "cg_tea_meet",     title = "初会·嘉颖徐",       condition = "会面嘉颖徐时解锁",   imagePath = "cg/cg_tea_meet"     },
        new CgInfo { id = "cg_first_night",  title = "客舱·岁月初语",     condition = "启程首夜解锁",   imagePath = "cg/cg_first_night"  },
        new CgInfo { id = "cg_chase",        title = "边境·三面合围",     condition = "边境危机时解锁",   imagePath = "cg/cg_chase"        },
        new CgInfo { id = "cg_arrest",       title = "边境·引擎盖上",     condition = "边境被扣时解锁",   imagePath = "cg/cg_arrest"       },
        new CgInfo { id = "cg_village",      title = "雾峰·初见黄昏",     condition = "抵达雾峰村时解锁",   imagePath = "cg/cg_village"      },
        new CgInfo { id = "cg_team_night",   title = "旧人·灯下重逢",     condition = "团队集合时解锁",   imagePath = "cg/cg_team_night"   },
        new CgInfo { id = "cg_first_ignition", title = "耕牛·首次启动",    condition = "第一次检修点火成功后解锁", imagePath = "cg/cg_first_ignition" },
        new CgInfo { id = "cg_first_run",    title = "首班车·驶离站台",   condition = "序章首班车",       imagePath = "cg/cg_first_run"    },
        new CgInfo { id = "cg_irondragon_evidence", title = "铁龙·公开证据", condition = "运营后篇揭露铁龙计划时解锁", imagePath = "cg/cg_irondragon_evidence" },
        new CgInfo { id = "cg_spring_arrives", title = "春天来了",         condition = "运营后篇结尾解锁", imagePath = "cg/cg_spring_arrives" },
        new CgInfo { id = "cg_museum",       title = "铁路博物馆",        condition = "好感度 > 90 解锁", imagePath = "cg/cg_museum"       },
    };
    public static readonly ArchiveInfo[] Characters =
    {
        new ArchiveInfo { id = "daoshi", name = "佯明远", type = "智能调度教授", intro = "金日成综合大学智能调度课题负责人，林彪悍的研究生指导教师。", condition = "序章会见佯教授", prefsKey = "ArchiveChar_daoshi" },
        new ArchiveInfo { id = "lin",        name = "林彪悍", type = "见习站长",       intro = "25岁 · 金日成综合大学荣誉研究生，倔强、青涩但充满希望，继承爷爷的站长遗志。", condition = "序章开始解锁", prefsKey = "ArchiveChar_lin" },
        new ArchiveInfo { id = "laochen",    name = "老陈",   type = "最后一任站长",   intro = "68岁 · 雾峰村的最后一任站长，主角的铁路前辈，温暖、朴实、固执而善良。",       condition = "与老陈见面后解锁", prefsKey = "ArchiveChar_laochen" },
        new ArchiveInfo { id = "zhanggong",  name = "张工",   type = "机车检修技师",   intro = "35岁（本名张钧）· 东北南下的机务老手，修了十八年车；嘴硬心细，签过「不能运用」也亲手把车签活（维修初始3级）。", condition = "序章第七章检修", prefsKey = "ArchiveChar_zhanggong" },
        new ArchiveInfo { id = "liaiyi",     name = "李阿姨", type = "雾峰村会计",     intro = "29岁（本名李秀兰）· 替车站义务记了四年账，一分钱都要听见响动；谁叫她阿姨都要顶一句（服务初始2级）。", condition = "序章第六章", prefsKey = "ArchiveChar_liaiyi" },
        new ArchiveInfo { id = "xingning",   name = "苏星柠", type = "机务学徒",       intro = "16岁 · 12岁翻墙进车棚偷师四年的野生机械少女；精力过剩、坏点子极多、爱拿红漆做记号的大扳手敲东拆西，护短又黏人（驾驶潜力最高，上限5级）。", condition = "序章第六章", prefsKey = "ArchiveChar_xingning" },
        new ArchiveInfo { id = "zhaoshifu",  name = "赵师傅", type = "工务",           intro = "19岁（本名赵屹，小名闹吃）· 林悍的工务徒弟、灯里的师妹，非要人叫她赵师傅；嘴冲话少，开口就是老站长的老话（管理初始2级）。", condition = "序章第七章检修", prefsKey = "ArchiveChar_zhaoshifu" },
        new ArchiveInfo { id = "akari",      name = "浅川灯里", type = "调度员",         intro = "22岁 · 昔日随祖父因林悍2066年接济落脚雾峰，老站长带出的调度新秀；凡事必核对三遍、擦净时刻表与手旗，梦想亲手摇旗发首班车，做老站不熄的信号灯（服务潜力上限4级）。", condition = "序章第六章", prefsKey = "ArchiveChar_akari" },
        new ArchiveInfo { id = "suiyue",     name = "岁月",   type = "自主推演机",     intro = "0721号沙子飞猪号搭载的车载自主推演机，2053年制造，自制造起23年（2056年封存后约20年），正经精确、偶尔冷幽默。", condition = "领取0721号载具后解锁", prefsKey = "ArchiveChar_suiyue" },
        new ArchiveInfo { id = "jiaying",    name = "嘉颖徐", type = "铁路大亨",       intro = "24岁 · 东北亚铁路圈天才少女，手握多条电气化干线，爷爷林悍晚年忘年交。",     condition = "会面嘉颖徐时解锁",   prefsKey = "ArchiveChar_jiaying" },
        new ArchiveInfo { id = "chasao",     name = "茶嫂",   type = "特约茶摊主理人", intro = "19岁（本名许清芸）· 下河村茶铺女掌柜兼2号车尾「雾峰茶摊」主理人，对人爽利只认准话，对鼠戏谑掌控。", condition = "完成序章巡线解锁", prefsKey = "ArchiveChar_chasao" },
        new ArchiveInfo { id = "tuanzi",     name = "团子",   type = "乘务组列车长（大黄鼠）", intro = "约10个月·头顶约20厘米，含耳约24厘米，左耳尖缺口＋0721尾夹；第一位钻进0721的探路鼠，好奇护食爱逞强也怕黑。", condition = "第一章正式登场解锁", prefsKey = "ArchiveChar_tuanzi" },
        new ArchiveInfo { id = "doubao",     name = "豆包",   type = "后勤买办（大黄鼠）",   intro = "约1岁半·20cm，驻守2号车尾三罐食仓；信号橙斜挎袋＋三兜小围裙＋铜螺母小耳夹，双流派后勤与外交买办。", condition = "第一章正式登场解锁", prefsKey = "ArchiveChar_doubao" },
        new ArchiveInfo { id = "xiaosui",    name = "小穗",   type = "振动信号员（大黄鼠）", intro = "约10个月·18cm，团子同窝妹妹；黑线姬鼠燕麦灰褐背毛配深栗脊线，信号绿半肩搭巾＋游丝铜扣干麦穗＋黄铜钢轨听诊信号杖，擅听敲缸与3cm高频译码。", condition = "第一章正式登场解锁", prefsKey = "ArchiveChar_xiaosui" },
        new ArchiveInfo { id = "shitou",     name = "石头",   type = "线路总向导（大黄鼠）", intro = "约3岁半·22cm，2072大废线幸存的壮年老师傅；道砟土黄褐配银灰吻，灰蓝铁路蓝晒图披肩＋敲砟铁锤粉笔刻度巡线小杖，先问退路、护过松桥与矿区鼠窝。", condition = "第一章正式登场解锁", prefsKey = "ArchiveChar_shitou" },
        new ArchiveInfo { id = "zisu",       name = "紫苏",   type = "站务员（大黄鼠）", intro = "约1岁（2075年生于松桥暖管沟）· 矮壮挺拔，持白底紫边信号盘与翠绿发车旗、背发车日志挎包，急躁抢拍却盼每班车准点发车。", condition = "第一章正式登场解锁", prefsKey = "ArchiveChar_zisu" },
    };
    public static readonly ArchiveInfo[] Trains =
    {
        new ArchiveInfo { id = "nf5",  name = "NF-5K 耕牛", type = "机车", intro = "雾峰村线的内燃动力头车，兼顾驾驶与客运空间，重开前需要完成检修。",      condition = "序章初始", prefsKey = "ArchiveTrain_nf5" },
        new ArchiveInfo { id = "sy22", name = "SY-22 灰雀", type = "客车", intro = "短途支线小型客车，可载客30人。",                                            condition = "序章初始", prefsKey = "ArchiveTrain_sy22" },
    };
    public static readonly MusicInfo[] MusicEntries =
    {
        new MusicInfo { id = "iron_and_ash",    title = "Iron & Ash 铁与灰",          category = "BGM",  clipName = "iron_and_ash",    condition = "标题画面自动解锁" },
        new MusicInfo { id = "cloud_rail",      title = "Cloud-Rail 云轨",            category = "BGM",  clipName = "cloud_rail",      condition = "启程飞行途中解锁" },
        new MusicInfo { id = "embers",          title = "Embers 余烬",                category = "BGM",  clipName = "embers",          condition = "抵达雾峰站时解锁" },
        new MusicInfo { id = "night_cargo",     title = "Night Cargo 夜行货",         category = "BGM",  clipName = "night_cargo",     condition = "边境夜航时解锁" },
        new MusicInfo { id = "first_light",     title = "First Light 晨光",           category = "BGM",  clipName = "first_light",     condition = "飞越华北平原时解锁" },
        new MusicInfo { id = "platform",        title = "Platform 站台",              category = "BGM",  clipName = "platform",        condition = "到站后解锁" },
        new MusicInfo { id = "borderline",      title = "Borderline 国境线",          category = "BGM",  clipName = "borderline",      condition = "边境危机时解锁" },
        new MusicInfo { id = "wheels_joke",     title = "The Wheel's Joke 方向盘在笑", category = "BGM",  clipName = "wheels_joke",     condition = "统一便当店购物" },
        new MusicInfo { id = "train_through_keys", title = "Train Through Keys 旧曲", category = "BGM",  clipName = "train_through_keys", condition = "已废弃，保留试听" },
        new MusicInfo { id = "south_wind",      title = "남풍 南风",                  category = "歌曲", clipName = "south_wind",      condition = "统一便当店购物后解锁" },
        new MusicInfo { id = "starlit_rails",   title = "별빛 철길 星光铁轨",         category = "歌曲", clipName = "starlit_rails",   condition = "边境危机时解锁夜航" },
        new MusicInfo { id = "chollima_ride",   title = "천리마 신시대에 달리다 千里马驰骋新时代", category = "歌曲", clipName = "chollima_ride", condition = "边境途中播放新闻时解锁" },
        new MusicInfo { id = "sleepers",        title = "Sleepers 铁轨沉睡者",        category = "歌曲", clipName = "sleepers",        condition = "序章片尾曲解锁" },
        new MusicInfo { id = "wf_station_morning", title = "雾峰晨露",              category = "BGM",  clipName = "wf_station_morning", condition = "进入雾峰 3D 走廊解锁" },
        new MusicInfo { id = "wf_corridor_cruise", title = "轨缝上的春风",          category = "BGM",  clipName = "wf_corridor_cruise", condition = "驾驶 NF-5K 巡航雾峰走廊解锁" },
        new MusicInfo { id = "wf_dusk_sakura",     title = "粉暮与站灯",            category = "BGM",  clipName = "wf_dusk_sakura",     condition = "雾峰走廊黄昏站灯亮起解锁" },
        new MusicInfo { id = "wf_night_depot",     title = "地沟守夜人",            category = "BGM",  clipName = "wf_night_depot",     condition = "雾峰走廊夜间站场与地沟守夜解锁" },
        new MusicInfo { id = "wf_mouse_scale",     title = "二十厘米的站台",        category = "BGM",  clipName = "wf_mouse_scale",     condition = "按 M 键切换五鼠 0.20 m 视角解锁" },
        new MusicInfo { id = "wf_chashan_terrace", title = "茶山午后",              category = "BGM",  clipName = "wf_chashan_terrace", condition = "抵达 K8+000 茶山站区段解锁" },
        new MusicInfo { id = "wf_gully_patrol",    title = "溪谷与道尺",            category = "BGM",  clipName = "wf_gully_patrol",    condition = "徒步巡检 K2+100/K3+500/K5+200 溪谷解锁" },
        new MusicInfo { id = "wf_sand_alert",      title = "欠超高与暗涌",          category = "BGM",  clipName = "wf_sand_alert",      condition = "急弯欠超高预警或沙能渗透险情解锁" },
    };
    public static readonly SceneInfo[] SceneEntries =
    {
        new SceneInfo { id = "hangar",             title = "金日成综合大学停机坪",  condition = "领取0721号载具后解锁",         imagePath = "bg/hangar" },
        new SceneInfo { id = "lab",                title = "金日成综合大学实验室",   condition = "进入序章时解锁",        imagePath = "bg/lab" },
        new SceneInfo { id = "professor_office",   title = "佯教授办公室",             condition = "会见佯教授后解锁",           imagePath = "bg/professor_office" },
        new SceneInfo { id = "tea_house",          title = "大同江茶馆·嘉颖徐办公室", condition = "会面嘉颖徐时解锁嘉颖徐",        imagePath = "bg/tea_house" },
        new SceneInfo { id = "car_interior",       title = "0721 驾驶舱",            condition = "领取0721号载具后解锁",         imagePath = "bg/car_interior" },
        new SceneInfo { id = "car_interior_night", title = "0721 驾驶舱·夜",          condition = "第二日夜航时解锁",             imagePath = "bg/car_interior_night" },
        new SceneInfo { id = "cabin_interior",     title = "0721 客舱",              condition = "领取0721号载具后解锁",         imagePath = "bg/cabin_interior" },
        new SceneInfo { id = "cabin_interior_night", title = "0721 客舱·夜",          condition = "边境夜航时解锁",             imagePath = "bg/cabin_interior_night" },
        new SceneInfo { id = "station",            title = "雾峰站",                 condition = "抵达雾峰村时解锁",             imagePath = "bg/station" },
    };
    public static readonly ChapterInfo[] ChapterEntries =
    {
        new ChapterInfo { id = "prologue_01_news",   title = "第一章 · 广播里的时代",   summary = "2050 年沙能革命，世界第一辆沙能车的诞生，与铁路的黄昏。",                    scriptName = "prologue_01_news",   condition = "序章开始解锁" },
        new ChapterInfo { id = "prologue_02_day0",   title = "第二章 · 启程之日",       summary = "领取 0721 号，会面嘉颖徐，统一便当店采购，与岁月的初遇。",                    scriptName = "prologue_02_day0",   condition = "启程出发后解锁" },
        new ChapterInfo { id = "prologue_03_journey",title = "第三章 · 边境危机",       summary = "边境迷航，四家单位联合追捕，嘉颖徐一个电话化解十年刑期。",                   scriptName = "prologue_03_journey",condition = "穿越边境后解锁" },
        new ChapterInfo { id = "prologue_04_arrival",title = "第四章 · 抵达雾峰",       summary = "穿越群山，抵达雾峰村，看见爷爷留下的老站。",                                  scriptName = "prologue_04_arrival", condition = "抵达雾峰后解锁" },
        new ChapterInfo { id = "prologue_05_inspection", title = "第五章 · 线路巡视",   summary = "沿 23 公里线路巡视，评估爷爷留下的家底。",                                   scriptName = "prologue_05_inspection", condition = "到达后巡视线路" },
        new ChapterInfo { id = "prologue_06_team",   title = "第六章 · 旧人重逢",       summary = "站台上只剩李阿姨和灯里，车棚驾驶室里睡着一个借来的学徒。",                 scriptName = "prologue_06_team",   condition = "与老员工见面后解锁" },
        new ChapterInfo { id = "prologue_07_first_repair", title = "第七章 · 第一次检修", summary = "锤声把张工引回车棚，闹吃从老鸦峡回来归队，喷油嘴修好了。",                                     scriptName = "prologue_07_first_repair", condition = "完成车辆检修后解锁" },
        new ChapterInfo { id = "prologue_08_first_run", title = "第八章 · 首班车",      summary = "雾气里第一趟班车驶出站台，铁路重新有了心跳。",                              scriptName = "prologue_08_first_run", condition = "首发班车后解锁" },
        new ChapterInfo { id = "prologue_09_funding", title = "第九章 · 两条来路",      summary = "市里专班与乡亲筹款——两笔启动资金摆在眼前。",                              scriptName = "prologue_09_funding", condition = "序章融资" },
        new ChapterInfo { id = "prologue_10_transition", title = "第十章 · 序章落幕",   summary = "一周后，铁路复兴之旅正式开启。",                                           scriptName = "prologue_10_transition", condition = "序章完成" },
    };
}
