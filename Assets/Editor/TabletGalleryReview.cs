using System.IO;
using System.Linq;
using RailwayRenaissance.UI.Tablet.Apps;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>相册审查：数据分组、收藏、本机图片（授权 / 扫描 / 缩略图 / 收回）、各页面都能建出来且不抛错。</summary>
public static class TabletGalleryReview
{
    public static void Batch()
    {
        int code = 0;
        try { Run(); Debug.Log("TabletGalleryReview PASS"); }
        catch (System.Exception e) { Debug.LogError("TabletGalleryReview FAIL: " + e); code = 1; }
        EditorApplication.Exit(code);
    }

    private static void Check(bool ok, string msg) { if (!ok) throw new System.Exception(msg); }

    private static void Run()
    {
        // 清掉评审会改的偏好
        PlayerPrefs.DeleteKey("GalleryLocalEnabled"); PlayerPrefs.DeleteKey("GalleryLocalFolders"); PlayerPrefs.DeleteKey("GalleryFav_cg/cg_tea_meet");
        PlayerPrefs.DeleteKey("ArchiveChar_laochen"); PlayerPrefs.DeleteKey("ArchiveCG_cg_tea_meet");

        // ---- 数据 ----
        var scenes = TabletGalleryModel.Scenes(); var cgs = TabletGalleryModel.Cgs();
        Check(scenes.Count >= 11, "scenes missing: " + scenes.Count);
        Check(cgs.Count == 7, "cg count " + cgs.Count);
        Check(TabletGalleryModel.PlaceOf("songqiao_station") == "松桥站" && TabletGalleryModel.PlaceOf("hangar") == "0721 号", "place mapping");
        Check(scenes.Any(s => s.Group == "雾峰站"), "no 雾峰站 scenes");
        Check(TabletGalleryModel.CharacterIdOfSprite("jiaying_xu_happy") == "jiaying" && TabletGalleryModel.CharacterIdOfSprite("lin_biaohan_calm") == "lin" && TabletGalleryModel.CharacterIdOfSprite("laochen_wink") == "laochen", "sprite -> character");
        Check(TabletGalleryModel.PortraitsOf("lin").Count == 0, "protagonist portraits must stay hidden");
        Check(TabletGalleryModel.PortraitsOf("laochen").Count > 5, "laochen portraits");
        Check(TabletGalleryModel.PortraitCharacters().All(c => c.id != "laochen"), "locked character must not be listed");

        // ---- 解锁与收藏 ----
        PlayerPrefs.SetInt("ArchiveChar_laochen", 1);
        Check(TabletGalleryModel.PortraitCharacters().Any(c => c.id == "laochen"), "unlocked character listed");
        PlayerPrefs.SetInt("ArchiveCG_cg_tea_meet", 1);
        var tea = TabletGalleryModel.Cgs().First(c => c.ResPath == "cg/cg_tea_meet");
        Check(tea.Unlocked && !tea.Favorite, "unlock/fav default");
        TabletGalleryModel.SetFavorite(tea.Id, true);
        Check(TabletGalleryModel.Favorites().Any(i => i.Id == tea.Id), "favorite listed");
        TabletGalleryModel.SetFavorite(tea.Id, false);
        Check(TabletGalleryModel.Favorites().All(i => i.Id != tea.Id), "favorite removed");

        // ---- 本机图片：授权前不读，授权后只读指定目录 ----
        string dir = Path.GetFullPath("Library/GalleryReview/" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir, "sub"));
        var png = new Texture2D(64, 32); for (int y = 0; y < 32; y++) for (int x = 0; x < 64; x++) png.SetPixel(x, y, new Color(x / 64f, y / 32f, 0.5f));
        png.Apply(); byte[] bytes = png.EncodeToPNG();
        File.WriteAllBytes(Path.Combine(dir, "a.png"), bytes); File.WriteAllBytes(Path.Combine(dir, "sub", "b.png"), bytes);
        File.WriteAllText(Path.Combine(dir, "note.txt"), "not an image");
        Check(!TabletGalleryLocal.Enabled && TabletGalleryModel.LocalItems().Count == 0, "local must be off by default");
        TabletGalleryLocal.AddFolder(dir);
        Check(TabletGalleryLocal.ExtraFolders().Contains(dir), "folder added");
        bool granted = false; TabletGalleryLocal.RequestAccess(ok => granted = ok);
        Check(granted && TabletGalleryLocal.Enabled, "access granted on desktop");
        TabletGalleryLocal.Scan();
        for (int i = 0; i < 200 && TabletGalleryLocal.Scanning; i++) System.Threading.Thread.Sleep(50);
        var files = TabletGalleryLocal.Files;
        Check(files.Count(f => f.Path.StartsWith(dir)) == 2, "scan should find exactly 2 images under the test folder, got " + files.Count(f => f.Path.StartsWith(dir)));
        Check(files.All(f => !f.Path.EndsWith(".txt")), "non-images must be ignored");
        var thumb = TabletGalleryLocal.GetThumb(Path.Combine(dir, "a.png"));
        Check(thumb != null && thumb.width == 64 && thumb.height == 32, "thumb decode");
        Check(TabletGalleryLocal.GetThumb(Path.Combine(dir, "missing.png")) == null, "missing file -> null");

        // ---- 界面：每个页面都能建出来 ----
        var win = new VisualElement();
        TabletGalleryAppUI.BuildGalleryApp(win);
        foreach (string page in new[] { "photos", "albums", "sec:common", "sec:people", "sec:illust", "sec:places", "sec:memories", "sec:local", "sec:more" })
        {
            ShowPage(page);
            Check(win.Q("gallery-scroll") != null, "page failed to render: " + page);
        }
        foreach (string album in new[] { "all", "scenes", "cgs", "portraits", "fav", "illust", "local", "place:雾峰站", "char:laochen", "cgone:cg/cg_tea_meet", "folder:" + dir })
        {
            ShowPage("album", album);
            Check(win.Q("gallery-scroll") != null, "album failed to render: " + album);
        }
        Check(TabletGalleryModel.AllVisible().Any(i => i.Kind == GalleryKind.Local), "local items visible after grant");

        // ---- 收回授权 ----
        TabletGalleryLocal.Revoke();
        Check(!TabletGalleryLocal.Enabled && TabletGalleryModel.LocalItems().Count == 0 && TabletGalleryModel.AllVisible().All(i => i.Kind != GalleryKind.Local), "revoke clears local items");

        TabletGalleryLocal.RemoveFolder(dir);
        TabletGalleryLocal.ReleaseThumbs(); TabletGalleryModel.Release();
        PlayerPrefs.DeleteKey("ArchiveChar_laochen"); PlayerPrefs.DeleteKey("ArchiveCG_cg_tea_meet");
        PlayerPrefs.DeleteKey("GalleryLocalEnabled"); PlayerPrefs.DeleteKey("GalleryLocalFolders");
        // 临时目录留在 Library/GalleryReview 下（Library 不入库；按项目规则不做永久删除）

        void ShowPage(string page, string album = null) => TabletGalleryAppUI.ReviewShow(page, album);
    }
}
