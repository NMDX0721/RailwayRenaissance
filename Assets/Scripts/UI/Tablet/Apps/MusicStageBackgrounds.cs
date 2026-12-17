using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using RailwayRenaissance.UI.Tablet.Account;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>
    /// The player's own stage backgrounds: any number of pictures kept in the app's data folder (shrunk to 1280 px), one of them chosen
    /// (or none: follow the cover). The stage shader lays the chosen picture under its colour flow, with dimming and blur.
    /// </summary>
    public static class MusicStageBackgrounds
    {
        const int MaxSide = 1280, BlurSide = 96, MaxPictures = 24;
        static Texture2D sharp, blurred; static string loadedFile;
        static readonly Dictionary<string, Texture2D> thumbs = new Dictionary<string, Texture2D>();

        static string Folder
        {
            get { string dir = Path.Combine(Application.persistentDataPath, "MusicStageBackgrounds"); Directory.CreateDirectory(dir); return dir; }
        }

        public static List<string> Files => MusicLibrarySession.State.stageBgFiles;

        /// <summary>The chosen picture's file name, or null while the stage follows the cover.</summary>
        public static string ChosenFile
        {
            get { var s = MusicLibrarySession.State; return s.stageBgIndex >= 0 && s.stageBgIndex < s.stageBgFiles.Count ? s.stageBgFiles[s.stageBgIndex] : null; }
        }

        /// <summary>Asks for a picture with the system window and adds it; returns an error text or null (null with nothing added when cancelled).</summary>
        public static string AddFromPicker()
        {
            if (Files.Count >= MaxPictures) return "最多保存 " + MaxPictures + " 张背景图";
            string path = TabletFilePicker.PickImage("选择舞台背景图片");
            if (string.IsNullOrEmpty(path)) return null;
            return Add(path);
        }

        /// <summary>Cross-platform async picture picker (Windows &amp; Android).</summary>
        public static void AddFromPickerAsync(Action<string> onDone)
        {
            if (Files.Count >= MaxPictures) { onDone?.Invoke("最多保存 " + MaxPictures + " 张背景图"); return; }
            TabletFilePicker.PickImageAsync("选择舞台背景图片", path =>
            {
                if (string.IsNullOrEmpty(path)) { onDone?.Invoke(null); return; }
                onDone?.Invoke(Add(path));
            });
        }

        public static string Add(string sourcePath)
        {
            try
            {
                var info = new FileInfo(sourcePath);
                if (!info.Exists) return "找不到这个文件";
                if (info.Length > 30L * 1024 * 1024) return "图片太大（超过 30 MB）";
                var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!source.LoadImage(File.ReadAllBytes(sourcePath))) { UnityEngine.Object.Destroy(source); return "无法读取这张图片"; }
                var small = Shrink(source, MaxSide, true);
                string file = Guid.NewGuid().ToString("N").Substring(0, 12) + ".jpg";
                File.WriteAllBytes(Path.Combine(Folder, file), small.EncodeToJPG(90));
                UnityEngine.Object.Destroy(small);
                var state = MusicLibrarySession.State;
                state.stageBgFiles.Add(file); state.stageBgIndex = state.stageBgFiles.Count - 1;
                MusicLibrarySession.Save(); ReleaseLoaded();
                return null;
            }
            catch (Exception ex) { return "添加失败：" + ex.Message; }
        }

        public static void Choose(int index)
        {
            var state = MusicLibrarySession.State;
            state.stageBgIndex = index >= 0 && index < state.stageBgFiles.Count ? index : -1;
            MusicLibrarySession.Save(); ReleaseLoaded();
        }

        /// <summary>Removes one picture: the app's own copy only, the original file is untouched.</summary>
        public static void Remove(int index)
        {
            var state = MusicLibrarySession.State;
            if (index < 0 || index >= state.stageBgFiles.Count) return;
            string file = state.stageBgFiles[index];
            try { File.Delete(Path.Combine(Folder, file)); } catch (Exception) { }
            state.stageBgFiles.RemoveAt(index);
            if (state.stageBgIndex == index) state.stageBgIndex = -1; else if (state.stageBgIndex > index) state.stageBgIndex--;
            MusicLibrarySession.Save(); ReleaseLoaded();
            if (thumbs.TryGetValue(file, out var t)) { if (t != null) UnityEngine.Object.Destroy(t); thumbs.Remove(file); }
        }

        /// <summary>The chosen picture and its pre-blurred copy; null while none is chosen or it cannot be read.</summary>
        public static Texture2D Current(out Texture2D blur)
        {
            blur = null; string file = ChosenFile;
            if (file == null) return null;
            if (loadedFile == file && sharp != null) { blur = blurred; return sharp; }
            ReleaseLoaded();
            try
            {
                string path = Path.Combine(Folder, file);
                if (!File.Exists(path)) return null;
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!t.LoadImage(File.ReadAllBytes(path))) { UnityEngine.Object.Destroy(t); return null; }
                t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear;
                sharp = t; blurred = Shrink(t, BlurSide, false); blurred.wrapMode = TextureWrapMode.Clamp; blurred.filterMode = FilterMode.Bilinear;
                loadedFile = file; blur = blurred; return sharp;
            }
            catch (Exception) { return null; }
        }

        /// <summary>A small texture of one stored picture for the settings gallery.</summary>
        public static Texture2D Thumb(string file)
        {
            if (thumbs.TryGetValue(file, out var cached) && cached != null) return cached;
            try
            {
                string path = Path.Combine(Folder, file);
                if (!File.Exists(path)) return null;
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!t.LoadImage(File.ReadAllBytes(path))) { UnityEngine.Object.Destroy(t); return null; }
                var small = Shrink(t, 160, true); thumbs[file] = small; return small;
            }
            catch (Exception) { return null; }
        }

        public static long Bytes()
        {
            long total = MusicMemory.Bytes(sharp) + MusicMemory.Bytes(blurred);
            foreach (var t in thumbs.Values) total += MusicMemory.Bytes(t);
            return total;
        }

        public static void ReleaseLoaded()
        {
            if (sharp != null) UnityEngine.Object.Destroy(sharp);
            if (blurred != null) UnityEngine.Object.Destroy(blurred);
            sharp = blurred = null; loadedFile = null;
        }

        public static void ReleaseAll()
        {
            ReleaseLoaded();
            foreach (var t in thumbs.Values) if (t != null) UnityEngine.Object.Destroy(t);
            thumbs.Clear();
        }

        // Scales so the long side is at most `side`. With destroySource the source is destroyed once a new texture replaces it.
        static Texture2D Shrink(Texture2D source, int side, bool destroySource)
        {
            float scale = Mathf.Min(1f, side / (float)Mathf.Max(source.width, source.height));
            int w = Mathf.Max(1, Mathf.RoundToInt(source.width * scale)), h = Mathf.Max(1, Mathf.RoundToInt(source.height * scale));
            if (scale >= 1f && destroySource) return source;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32); var previous = RenderTexture.active;
            try
            {
                source.filterMode = FilterMode.Bilinear; Graphics.Blit(source, rt); RenderTexture.active = rt;
                var small = new Texture2D(w, h, TextureFormat.RGBA32, false); small.ReadPixels(new Rect(0, 0, w, h), 0, 0); small.Apply(false);
                if (destroySource) UnityEngine.Object.Destroy(source);
                return small;
            }
            finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(rt); }
        }
    }
}
