using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>
    /// 相册的「本机图片」：玩家明确允许后，才读取本机图片目录（Windows 的“图片”文件夹与玩家自己添加的文件夹；
    /// Android 的 DCIM / Pictures，需先授予系统的读图权限）。只列文件、只在本机显示：不复制、不上传、不改动任何文件。
    /// </summary>
    public static class TabletGalleryLocal
    {
        public struct LocalFile { public string Path; public DateTime Time; }

        private const string EnabledKey = "GalleryLocalEnabled";
        private const string FoldersKey = "GalleryLocalFolders";
        private const string DisabledKey = "GalleryLocalDisabledDefaults";
        private const int MaxFiles = 4000;
        private const int MaxDepth = 4;

        private static readonly string[] Extensions = { ".jpg", ".jpeg", ".png" };   // Unity 只能直接解码这几种
        private static List<LocalFile> s_files = new List<LocalFile>();
        private static readonly object Gate = new object();
        private static volatile bool s_scanning;
        private static int s_version;
        private static CancellationTokenSource s_cts;

        public static bool Enabled => PlayerPrefs.GetInt(EnabledKey, 0) == 1;
        public static bool Scanning => s_scanning;
        /// <summary>每次扫描完成加一，界面据此判断要不要重画。</summary>
        public static int Version => Volatile.Read(ref s_version);

        public static List<LocalFile> Files { get { lock (Gate) return new List<LocalFile>(s_files); } }

        public static bool PlatformSupported =>
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN || UNITY_ANDROID
            true;
#else
            false;
#endif

        public static bool CanPickFolder =>
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            true;
#else
            false;
#endif

        // ---------- 授权 ----------
        /// <summary>玩家点了「允许」。Android 会先弹系统权限框；结果通过回调返回（主线程）。</summary>
        public static void RequestAccess(Action<bool> done)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            const string perm33 = "android.permission.READ_MEDIA_IMAGES";
            const string permOld = "android.permission.READ_EXTERNAL_STORAGE";
            string perm = AndroidSdk() >= 33 ? perm33 : permOld;
            if (UnityEngine.Android.Permission.HasUserAuthorizedPermission(perm)) { Grant(); done?.Invoke(true); return; }
            var callbacks = new UnityEngine.Android.PermissionCallbacks();
            callbacks.PermissionGranted += _ => { Grant(); done?.Invoke(true); };
            callbacks.PermissionDenied += _ => done?.Invoke(false);
            callbacks.PermissionDeniedAndDontAskAgain += _ => done?.Invoke(false);
            UnityEngine.Android.Permission.RequestUserPermission(perm, callbacks);
#else
            if (!PlatformSupported) { done?.Invoke(false); return; }
            Grant();
            done?.Invoke(true);
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static int AndroidSdk()
        {
            using (var v = new AndroidJavaClass("android.os.Build$VERSION")) return v.GetStatic<int>("SDK_INT");
        }
#endif

        private static void Grant() { PlayerPrefs.SetInt(EnabledKey, 1); PlayerPrefs.Save(); }

        /// <summary>收回授权：清空文件列表，不再读取。</summary>
        public static void Revoke()
        {
            PlayerPrefs.SetInt(EnabledKey, 0);
            PlayerPrefs.Save();
            s_cts?.Cancel();
            lock (Gate) s_files = new List<LocalFile>();
            ReleaseThumbs();
            Interlocked.Increment(ref s_version);
        }

        // ---------- 目录 ----------
        public static List<string> ExtraFolders()
        {
            string raw = PlayerPrefs.GetString(FoldersKey, "");
            var list = new List<string>();
            foreach (string part in raw.Split('|')) if (part.Length > 0 && Directory.Exists(part)) list.Add(part);
            return list;
        }

        private static void SaveExtraFolders(List<string> folders)
        {
            PlayerPrefs.SetString(FoldersKey, string.Join("|", folders));
            PlayerPrefs.Save();
        }

        public static void AddFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path)) return;
            var list = ExtraFolders();
            if (!list.Contains(path)) { list.Add(path); SaveExtraFolders(list); }
        }

        public static void RemoveFolder(string path)
        {
            var list = ExtraFolders();
            if (list.Remove(path)) SaveExtraFolders(list);
        }

        public static List<string> DefaultFolders()
        {
            var roots = new List<string>();
            void Add(string p) { if (!string.IsNullOrEmpty(p) && Directory.Exists(p) && !roots.Contains(p)) roots.Add(p); }
#if UNITY_ANDROID && !UNITY_EDITOR
            foreach (string p in new[] { "/storage/emulated/0/DCIM", "/storage/emulated/0/Pictures" }) Add(p);
#else
            Add(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
#endif
            return roots;
        }

        /// <summary>系统默认位置（图片文件夹 / 相机目录）里，玩家取消勾选的那些。</summary>
        private static HashSet<string> DisabledDefaults() => new HashSet<string>(PlayerPrefs.GetString(DisabledKey, "").Split('|'));

        // 取消勾选只记「文件夹名」（pictures / dcim），不记完整路径：换用户名、换电脑或图片目录被重定向后仍然有效
        private static string DefaultKey(string path)
        {
            string name = Path.GetFileName((path ?? "").TrimEnd((char)92, '/'));
            return (string.IsNullOrEmpty(name) ? path : name).ToLowerInvariant();
        }

        public static bool IsDefaultEnabled(string path) => !DisabledDefaults().Contains(DefaultKey(path));

        public static void SetDefaultEnabled(string path, bool on)
        {
            var set = DisabledDefaults(); set.Remove("");
            if (on) set.Remove(DefaultKey(path)); else set.Add(DefaultKey(path));
            PlayerPrefs.SetString(DisabledKey, string.Join("|", set));
            PlayerPrefs.Save();
        }

        /// <summary>真正会被读取的位置：勾选着的系统默认位置 + 玩家自己添加的文件夹。</summary>
        public static List<string> AllFolders()
        {
            var all = new List<string>();
            foreach (string d in DefaultFolders()) if (IsDefaultEnabled(d)) all.Add(d);
            foreach (string f in ExtraFolders()) if (!all.Contains(f)) all.Add(f);
            return all;
        }

        // ---------- 扫描 ----------
        /// <summary>在后台线程列出图片文件（最新的在前）。只在已授权时运行；重复调用会取消上一次。</summary>
        public static void Scan()
        {
            if (!Enabled || !PlatformSupported) return;
            s_cts?.Cancel();
            var cts = new CancellationTokenSource();
            s_cts = cts;
            var roots = AllFolders();
            s_scanning = true;
            Task.Run(() =>
            {
                var found = new List<LocalFile>();
                try
                {
                    foreach (string root in roots)
                    {
                        if (cts.IsCancellationRequested || found.Count >= MaxFiles) break;
                        Walk(root, 0, found, cts.Token);
                    }
                }
                catch (Exception e) { Debug.LogWarning("[Gallery] 本机图片扫描失败: " + e.Message); }
                if (cts.IsCancellationRequested) return;
                found.Sort((a, b) => b.Time.CompareTo(a.Time));
                lock (Gate) s_files = found;
                s_scanning = false;
                Interlocked.Increment(ref s_version);
            });
        }

        private static void Walk(string dir, int depth, List<LocalFile> found, CancellationToken token)
        {
            if (token.IsCancellationRequested || found.Count >= MaxFiles) return;
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(dir); } catch (Exception) { return; }
            foreach (string file in files)
            {
                string ext = System.IO.Path.GetExtension(file).ToLowerInvariant();
                if (Array.IndexOf(Extensions, ext) < 0) continue;
                try { found.Add(new LocalFile { Path = file, Time = File.GetLastWriteTime(file) }); } catch (Exception) { }
                if (found.Count >= MaxFiles) return;
            }
            if (depth >= MaxDepth) return;
            IEnumerable<string> subs;
            try { subs = Directory.EnumerateDirectories(dir); } catch (Exception) { return; }
            foreach (string sub in subs)
            {
                string name = System.IO.Path.GetFileName(sub);
                if (name.StartsWith(".") || name.StartsWith("$")) continue;   // 隐藏 / 系统目录（含 .thumbnails）
                Walk(sub, depth + 1, found, token);
            }
        }

        // ---------- 缩略图 ----------
        private const int ThumbSize = 224;
        private static readonly Dictionary<string, Texture2D> Thumbs = new Dictionary<string, Texture2D>();

        public static bool HasThumb(string path) => Thumbs.ContainsKey(path);

        /// <summary>读取并缩小一张本机图（主线程）。失败返回 null。已缓存的直接返回。</summary>
        public static Texture2D GetThumb(string path)
        {
            if (Thumbs.TryGetValue(path, out var cached)) return cached;
            Texture2D result = null;
            try
            {
                var full = LoadFull(path, 0);
                if (full != null)
                {
                    result = Shrink(full, ThumbSize);
                    UnityEngine.Object.Destroy(full);
                }
            }
            catch (Exception) { result = null; }
            Thumbs[path] = result;
            return result;
        }

        /// <summary>大图（灯箱用）。长边限制在 maxSide 以内，避免把一张 50MP 的照片整张塞进显存。</summary>
        public static Texture2D LoadFull(string path, int maxSide)
        {
            if (!File.Exists(path)) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(tex, File.ReadAllBytes(path), false)) { UnityEngine.Object.Destroy(tex); return null; }
            if (maxSide > 0 && Mathf.Max(tex.width, tex.height) > maxSide)
            {
                var small = Shrink(tex, maxSide);
                UnityEngine.Object.Destroy(tex);
                return small;
            }
            return tex;
        }

        private static Texture2D Shrink(Texture2D src, int maxSide)
        {
            float k = Mathf.Min(1f, maxSide / (float)Mathf.Max(src.width, src.height));
            int w = Mathf.Max(1, Mathf.RoundToInt(src.width * k)), h = Mathf.Max(1, Mathf.RoundToInt(src.height * k));
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            var prev = RenderTexture.active;
            try
            {
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                var dst = new Texture2D(w, h, TextureFormat.RGBA32, false);
                dst.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                dst.Apply(false, true);
                return dst;
            }
            finally { RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); }
        }

        public static void ReleaseThumbs()
        {
            foreach (var t in Thumbs.Values) if (t != null) UnityEngine.Object.Destroy(t);
            Thumbs.Clear();
        }

        // ---------- Windows 文件夹选择框 ----------
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct BrowseInfo
        {
            public IntPtr owner; public IntPtr root; public IntPtr displayName; public string title;
            public uint flags; public IntPtr callback; public IntPtr param; public int image;
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SHBrowseForFolder(ref BrowseInfo info);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern bool SHGetPathFromIDList(IntPtr pidl, StringBuilder path);
        [DllImport("ole32.dll")] private static extern void CoTaskMemFree(IntPtr ptr);
#endif

        /// <summary>弹出系统的「选择文件夹」对话框（仅 Windows）；取消返回 null。</summary>
        public static string PickFolder()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            IntPtr buffer = Marshal.AllocHGlobal(520);
            try
            {
                var info = new BrowseInfo { displayName = buffer, title = "选择要在相册里显示的图片文件夹（只读取，不会复制或修改）", flags = 0x1 };
                IntPtr pidl = SHBrowseForFolder(ref info);
                if (pidl == IntPtr.Zero) return null;
                var sb = new StringBuilder(520);
                bool ok = SHGetPathFromIDList(pidl, sb);
                CoTaskMemFree(pidl);
                return ok ? sb.ToString() : null;
            }
            finally { Marshal.FreeHGlobal(buffer); }
#else
            return null;
#endif
        }
    }
}
