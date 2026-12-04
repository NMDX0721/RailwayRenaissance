using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static RailwayRenaissance.UI.Tablet.TabletUIHelper;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>
    /// 平板应用：相册。本文件保留素材目录与解锁判断；界面见 TabletGalleryAppUI.View.cs，数据分组见 TabletGalleryModel.cs，本机图片见 TabletGalleryLocal.cs。
    /// 从 GameMainUI 剥离（T306 Batch 1-B）
    /// </summary>
    public static partial class TabletGalleryAppUI
    {
    // ============ App: 相册（分类筛选 + 真实存档解锁）============
    private static int currentGalleryCategory = 0; // 0: 全部, 1: 历史车站, 2: 暮色与晨曦, 3: 车厢与机库

    private static readonly (string resId, string title, string desc, int cat)[] BaseGalleryItems = {
        ("songqiao_station", "松桥站 · 午后", "剥落红砖、生苔灰瓦、斜插狗尾草的旧铁牌。", 1),
        ("platform_evening", "雾峰站 · 暮色站台", "夕阳余晖斜照在石板上，远山如黛。", 2),
        ("platform_morning", "雾峰站 · 晨曦", "破晓的第一缕阳光穿透薄雾照耀钢轨。", 2),
        ("station", "雾峰站 · 正面全景", "老旧但依然挺立的车站主房，四年前的车站牌。", 1),
        ("station_sunset", "雾峰站 · 日落金辉", "金黄色的晚霞泼洒在梯田与铁路线上。", 2),
        ("station_office", "站务室 · 调度图", "木头老算盘、泛黄的日历与墙上的手绘时刻表。", 1),
        ("railway_track", "铁道延伸 · 枕木", "单线铁轨锈蚀严重，枕木缝里长出杂草与小黄花。", 1),
        ("depot_morning", "机务段车库 · 晨雾", "机修车间弥漫着机油与水汽的温润气息。", 3),
        ("hangar", "大学停机坪 · 0721号", "准备启程的千里马飞行载具。", 3),
        ("cabin_interior", "0721客舱 · 日间", "岁月投影与日常物件相伴的飞行客舱。", 3),
        ("tea_house", "茶室 · 梯田远眺", "山坡茶园梯田，茶树深绿弧形条带层层叠叠。", 1)
    };

    public static readonly (string resId, string title, string desc, int cat)[] MasterGalleryItems = BuildCatalogue();
    private static (string resId, string title, string desc, int cat)[] BuildCatalogue()
    {
        var items = new List<(string resId, string title, string desc, int cat)>(BaseGalleryItems);
        foreach (var scene in StoryArchiveCatalog.SceneEntries)
            if (!items.Exists(item => item.resId == scene.id)) items.Add((scene.id, scene.title, scene.condition, 3));
        foreach (var cg in StoryArchiveCatalog.Cgs)
            if (Resources.Load<Texture2D>(cg.imagePath) != null) items.Add((cg.imagePath, cg.title, cg.condition, 4));
        return items.ToArray();
    }
    public static bool IsGalleryPhotoUnlocked(string resId)
    {
        if (resId == "songqiao_station") return true;
        string id = resId.StartsWith("cg/") ? resId.Substring(3) : resId;
        return PlayerPrefs.GetInt((resId.StartsWith("cg/") ? "ArchiveCG_" : "ArchiveScene_") + id, 0) == 1;
    }
    public static Texture2D LoadGalleryTexture(string resId)
    {
        if (resId.StartsWith("cg/")) return Resources.Load<Texture2D>(resId);
        string file = resId == "cabin_interior" ? "cabin_interior_night" : resId == "cabin_interior_night" ? "cabin_interior" : resId;
        var texture = Resources.Load<Texture2D>("bg/" + file);
        return texture != null ? texture : resId == "professor_office" ? Resources.Load<Texture2D>("bg/profsessor_office") : null;
    }

    }
}
