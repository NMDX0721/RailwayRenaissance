using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace RailwayRenaissance.VN.Mavatar
{
    /// <summary>
    /// Loads a `.mavatar` zip archive (avatar.json, built/layers.json, built/sprites/sprites.json,
    /// built/overlays/overlays.json, and PNG textures) into Bilinear Texture2D assets.
    /// </summary>
    public sealed class MavatarPackage : IDisposable
    {
        public int CanvasWidth { get; private set; } = 1774;
        public int CanvasHeight { get; private set; } = 3548;
        public string AvatarName { get; private set; } = "akari";

        public readonly Dictionary<string, Texture2D> Textures = new();
        public readonly Dictionary<string, Rect> LayerRects = new();
        public readonly Dictionary<string, Rect> SpriteRects = new();
        public readonly List<string> OverlayNames = new();

        private bool disposed;

        public static MavatarPackage LoadFromFile(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                throw new FileNotFoundException("MAvatar package not found", filePath);

            var pkg = new MavatarPackage();
            using var stream = File.OpenRead(filePath);
            using var zip = new ZipArchive(stream, ZipArchiveMode.Read);

            var avatarEntry = zip.GetEntry("avatar.json");
            if (avatarEntry != null)
            {
                var meta = JsonUtility.FromJson<AvatarMeta>(ReadText(avatarEntry));
                if (!string.IsNullOrEmpty(meta.name)) pkg.AvatarName = meta.name;
            }

            var layersEntry = zip.GetEntry("built/layers.json");
            if (layersEntry != null)
            {
                ParseRectMap(ReadText(layersEntry), out int cw, out int ch, pkg.LayerRects);
                if (cw > 0 && ch > 0)
                {
                    pkg.CanvasWidth = cw;
                    pkg.CanvasHeight = ch;
                }
            }

            var spritesEntry = zip.GetEntry("built/sprites/sprites.json");
            if (spritesEntry != null)
                ParseRectMap(ReadText(spritesEntry), out _, out _, pkg.SpriteRects);

            var overlaysEntry = zip.GetEntry("built/overlays/overlays.json");
            if (overlaysEntry != null)
            {
                var ovJson = JsonUtility.FromJson<OverlayManifest>(ReadText(overlaysEntry));
                if (ovJson?.overlays != null)
                {
                    foreach (var ov in ovJson.overlays)
                        if (!string.IsNullOrEmpty(ov.name)) pkg.OverlayNames.Add(ov.name);
                }
            }

            foreach (var entry in zip.Entries)
            {
                if (!entry.FullName.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                var tex = LoadPng(entry);
                if (tex != null) pkg.Textures[entry.FullName] = tex;
            }

            return pkg;
        }

        public Texture2D GetTexture(string key) => Textures.TryGetValue(key, out var t) ? t : null;

        private static string ReadText(ZipArchiveEntry entry)
        {
            using var s = entry.Open();
            using var r = new StreamReader(s);
            return r.ReadToEnd();
        }

        private static Texture2D LoadPng(ZipArchiveEntry entry)
        {
            using var s = entry.Open();
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: true)
            {
                name = entry.FullName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            if (!tex.LoadImage(ms.ToArray(), markNonReadable: true))
            {
                UnityEngine.Object.Destroy(tex);
                return null;
            }
            return tex;
        }

        private static void ParseRectMap(string json, out int width, out int height, Dictionary<string, Rect> target)
        {
            width = 0;
            height = 0;
            // Lightweight parser for {"size":[w,h], "layers":{"name":[x,y,w,h],...}}
            var sizeIdx = json.IndexOf("\"size\"", StringComparison.Ordinal);
            if (sizeIdx >= 0)
            {
                var arr = ExtractBracketArray(json, sizeIdx);
                if (arr != null && arr.Length >= 2)
                {
                    width = Mathf.RoundToInt(arr[0]);
                    height = Mathf.RoundToInt(arr[1]);
                }
            }

            var layersIdx = json.IndexOf("\"layers\"", StringComparison.Ordinal);
            if (layersIdx < 0) return;
            var braceStart = json.IndexOf('{', layersIdx);
            if (braceStart < 0) return;
            var braceEnd = FindMatchingBrace(json, braceStart);
            if (braceEnd <= braceStart) return;

            var body = json.Substring(braceStart + 1, braceEnd - braceStart - 1);
            int i = 0;
            while (i < body.Length)
            {
                var q1 = body.IndexOf('"', i);
                if (q1 < 0) break;
                var q2 = body.IndexOf('"', q1 + 1);
                if (q2 < 0) break;
                var key = body.Substring(q1 + 1, q2 - q1 - 1);
                var nums = ExtractBracketArray(body, q2);
                if (nums != null && nums.Length >= 4)
                    target[key] = new Rect(nums[0], nums[1], nums[2], nums[3]);
                var closeBracket = body.IndexOf(']', q2);
                i = closeBracket >= 0 ? closeBracket + 1 : q2 + 1;
            }
        }

        private static float[] ExtractBracketArray(string s, int fromIdx)
        {
            var b1 = s.IndexOf('[', fromIdx);
            if (b1 < 0) return null;
            var b2 = s.IndexOf(']', b1);
            if (b2 <= b1) return null;
            var parts = s.Substring(b1 + 1, b2 - b1 - 1).Split(',');
            var result = new float[parts.Length];
            for (int k = 0; k < parts.Length; k++)
                float.TryParse(parts[k].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out result[k]);
            return result;
        }

        private static int FindMatchingBrace(string s, int openIdx)
        {
            int depth = 0;
            for (int i = openIdx; i < s.Length; i++)
            {
                if (s[i] == '{') depth++;
                else if (s[i] == '}')
                {
                    depth--;
                    if (depth == 0) return i;
                }
            }
            return -1;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (var tex in Textures.Values)
            {
                if (tex != null) UnityEngine.Object.Destroy(tex);
            }
            Textures.Clear();
        }

        [Serializable]
        private class AvatarMeta
        {
            public string format;
            public int version;
            public string name;
        }

        [Serializable]
        private class OverlayItem
        {
            public string name;
            public string file;
        }

        [Serializable]
        private class OverlayManifest
        {
            public int version;
            public OverlayItem[] overlays;
        }
    }
}
