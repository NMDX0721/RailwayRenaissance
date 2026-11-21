using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    public enum GalleryKind { Scene, Cg, Portrait, Illustration, Local, Wallpaper }

    /// <summary>相册里的一张图：游戏内的场景 / CG / 立绘 / 插画，或玩家授权后读到的本机图片。</summary>
    public sealed class GalleryItem
    {
        public string Id;
        public string Title;
        public string Desc;
        public GalleryKind Kind;
        public string Group;        // 旅程分组（地点）或人物 id
        public string ResPath;      // Resources 路径（无扩展名）
        public string FilePath;     // 本机图片的绝对路径
        public bool Unlocked;
        public DateTime Time;       // 仅本机图片有意义
        public bool Favorite => TabletGalleryModel.IsFavorite(Id);
    }

    public sealed class GalleryAlbum
    {
        public string Id, Title, Section;
        public TabletIconKind Icon;
        public Func<List<GalleryItem>> Items;
    }

    /// <summary>相册的数据层：把游戏里已有的素材目录整理成相册分组，并保存收藏。UI 只读这里。</summary>
    public static class TabletGalleryModel
    {
        // ---------- 收藏 ----------
        private const string FavKey = "GalleryFav_";
        public static bool IsFavorite(string id) => PlayerPrefs.GetInt(FavKey + id, 0) == 1;
        public static void SetFavorite(string id, bool on)
        {
            if (on) PlayerPrefs.SetInt(FavKey + id, 1); else PlayerPrefs.DeleteKey(FavKey + id);
            PlayerPrefs.Save();
        }

        // ---------- 地点（旅程）----------
        public static readonly string[] Places = { "雾峰站", "松桥站", "机务段", "茶室", "校园", "0721 号" };

        public static string PlaceOf(string sceneId)
        {
            switch (sceneId)
            {
                case "songqiao_station": return "松桥站";
                case "depot_morning": return "机务段";
                case "tea_house": return "茶室";
                case "lab": case "professor_office": return "校园";
                case "hangar": case "cabin_interior": case "cabin_interior_night": case "car_interior": case "car_interior_night": case "train_inside": return "0721 号";
                default: return "雾峰站";
            }
        }

        // ---------- 人物 ----------
        // 男主立绘按美术方向暂不外显（VN_VISUAL_DIRECTION：男主立绘先下掉），相册里同样不列。
        private static readonly HashSet<string> HiddenCharacters = new HashSet<string> { "lin" };

        public static string CharacterIdOfSprite(string spriteName)
        {
            foreach (var c in StoryArchiveCatalog.Characters)
                if (spriteName == c.id || spriteName.StartsWith(c.id + "_")) return c.id;
            if (spriteName.StartsWith("lin_biaohan")) return "lin";
            if (spriteName.StartsWith("jiaying")) return "jiaying";
            return null;
        }

        public static bool CharacterUnlocked(string id)
        {
            foreach (var c in StoryArchiveCatalog.Characters)
                if (c.id == id) return PlayerPrefs.GetInt(c.prefsKey, 0) == 1;
            return false;
        }

        private static List<GalleryItem> s_portraits;
        private static List<GalleryItem> Portraits()
        {
            if (s_portraits != null) return s_portraits;
            s_portraits = new List<GalleryItem>();
            // 立绘数量不多（每人十几张）；只在进入人物相册时才读，离开相册后 Release() 释放
            foreach (var tex in Resources.LoadAll<Texture2D>("characters").OrderBy(t => t.name, StringComparer.Ordinal))
            {
                string cid = CharacterIdOfSprite(tex.name);
                if (cid == null || HiddenCharacters.Contains(cid) || tex.name.EndsWith("_sheet")) continue;
                var info = StoryArchiveCatalog.Characters.FirstOrDefault(c => c.id == cid);
                s_portraits.Add(new GalleryItem
                {
                    Id = "portrait/" + tex.name, Title = (info != null ? info.name : cid) + " · " + ExpressionName(tex.name, cid),
                    Desc = info != null ? info.type + " · " + info.intro : "", Kind = GalleryKind.Portrait, Group = cid,
                    ResPath = "characters/" + tex.name, Unlocked = true
                });
            }
            return s_portraits;
        }

        private static string ExpressionName(string sprite, string cid)
        {
            string tail = sprite.Length > cid.Length ? sprite.Substring(cid.Length).Trim('_') : "normal";
            switch (tail)
            {
                case "": case "normal": return "平静";
                case "angry": return "生气"; case "bored": return "无聊"; case "calm": return "沉静"; case "cry": return "落泪";
                case "curious": return "好奇"; case "excited": return "兴奋"; case "gentle": return "温和"; case "happy": return "开心";
                case "sad": return "难过"; case "serious": return "认真"; case "shocked": return "震惊"; case "shout": return "大喊";
                case "smile": return "微笑"; case "smug": return "得意"; case "surprise": return "惊讶"; case "wink": return "眨眼";
                case "worried": return "担心"; default: return tail;
            }
        }

        public static void Release() { s_portraits = null; }

        // ---------- 条目汇总 ----------
        public static List<GalleryItem> Scenes()
        {
            var list = new List<GalleryItem>();
            foreach (var m in TabletGalleryAppUI.MasterGalleryItems)
            {
                if (m.cat == 4) continue;
                list.Add(new GalleryItem { Id = "scene/" + m.resId, Title = m.title, Desc = m.desc, Kind = GalleryKind.Scene, Group = PlaceOf(m.resId), ResPath = m.resId, Unlocked = TabletGalleryAppUI.IsGalleryPhotoUnlocked(m.resId) });
            }
            return list;
        }

        public static List<GalleryItem> Cgs()
        {
            var list = new List<GalleryItem>();
            foreach (var m in TabletGalleryAppUI.MasterGalleryItems)
                if (m.cat == 4) list.Add(new GalleryItem { Id = "cg/" + m.resId, Title = m.title, Desc = m.desc, Kind = GalleryKind.Cg, Group = "剧情CG", ResPath = m.resId, Unlocked = TabletGalleryAppUI.IsGalleryPhotoUnlocked(m.resId) });
            return list;
        }

        public static List<GalleryItem> PortraitsOf(string characterId) => Portraits().Where(p => p.Group == characterId).ToList();
        public static List<GalleryItem> AllPortraits() => Portraits().Where(p => CharacterUnlocked(p.Group)).ToList();

        /// <summary>解锁了立绘的人物（至少有一张立绘资源）。</summary>
        public static List<StoryArchiveCatalog.ArchiveInfo> PortraitCharacters()
        {
            var ids = new HashSet<string>(Portraits().Select(p => p.Group));
            return StoryArchiveCatalog.Characters.Where(c => ids.Contains(c.id) && CharacterUnlocked(c.id)).ToList();
        }

        /// <summary>插画（Q 版 / 表情包风）：放进 Resources/illustrations 即自动出现；目前还没有正式资源，相册里先留好位置。</summary>
        public static List<GalleryItem> Illustrations()
        {
            var list = new List<GalleryItem>();
            foreach (var tex in Resources.LoadAll<Texture2D>("illustrations").OrderBy(t => t.name, StringComparer.Ordinal))
                list.Add(new GalleryItem { Id = "illust/" + tex.name, Title = tex.name, Kind = GalleryKind.Illustration, Group = "插画", ResPath = "illustrations/" + tex.name, Unlocked = true });
            return list;
        }

        private static readonly (string Id, string Title)[] WallpaperEntries =
        {
            ("wufeng_first_snow", "雾峰初雪"),
            ("wufeng_spring_water_light", "雾峰春水"),
            ("wufeng_valley_autumn", "雾峰秋色"),
            ("wufeng_after_rain", "雾峰雨后"),
            ("wufeng_before_first_train", "雾峰站·首班车前"),
        };

        /// <summary>没选过壁纸时桌面用的默认壁纸：《雾峰初雪》。</summary>
        public const string DefaultWallpaperId = "wufeng_first_snow";
        public static string EffectiveWallpaperId(string id) => string.IsNullOrEmpty(id) ? DefaultWallpaperId : id;

        public static string WallpaperResource(string id)
        {
            id = EffectiveWallpaperId(id);
            foreach (var entry in WallpaperEntries)
                if (entry.Id == id) return "Wallpapers/" + entry.Id;
            return null;
        }

        public static List<GalleryItem> Wallpapers()
        {
            return WallpaperEntries.Select(entry => new GalleryItem
            {
                Id = "wallpaper/" + entry.Id,
                Title = entry.Title,
                Kind = GalleryKind.Wallpaper,
                Group = entry.Id,
                ResPath = WallpaperResource(entry.Id),
                Unlocked = true
            }).ToList();
        }

        public static List<GalleryItem> LocalItems()
        {
            var list = new List<GalleryItem>();
            foreach (var f in TabletGalleryLocal.Files)
                list.Add(new GalleryItem { Id = "local/" + f.Path, Title = System.IO.Path.GetFileNameWithoutExtension(f.Path), Desc = f.Path, Kind = GalleryKind.Local, Group = System.IO.Path.GetDirectoryName(f.Path), FilePath = f.Path, Unlocked = true, Time = f.Time });
            return list;
        }

        /// <summary>所有可见的图（已解锁的游戏图 + 授权后的本机图）。</summary>
        public static List<GalleryItem> AllVisible(bool includePortraits = true)
        {
            var all = new List<GalleryItem>();
            all.AddRange(Cgs().Where(i => i.Unlocked));
            all.AddRange(Scenes().Where(i => i.Unlocked));
            if (includePortraits) all.AddRange(AllPortraits());
            all.AddRange(Illustrations());
            all.AddRange(Wallpapers());
            if (TabletGalleryLocal.Enabled) all.AddRange(LocalItems());
            return all;
        }

        public static List<GalleryItem> Favorites() => AllVisible().Where(i => i.Favorite).ToList();

        public static int LockedCount() => Cgs().Count(i => !i.Unlocked) + Scenes().Count(i => !i.Unlocked);
    }
}
