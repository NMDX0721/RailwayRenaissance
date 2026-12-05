using System;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>Settings group "导出舞台视频": range, size, bitrate and save location, then render the playing song's stage to an mp4.</summary>
    public sealed partial class RailwayMusicTerminalView
    {
        static readonly string[] ExportRangeNames = { "前 30 秒", "整首" };
        static readonly string[] ExportSizeNames = { "1280×720", "1920×1080" };
        static readonly int[] ExportMbps = { 4, 8, 16, 30 };
        static MusicVideoJob exportJob;
        static string exportTrackTitle;

        static string DefaultExportPath(string title)
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "铁路复兴");
            string safe = string.Join("_", (title ?? "舞台").Split(Path.GetInvalidFileNameChars()));
            return Path.Combine(dir, safe + " 舞台.mp4");
        }

        void FillVideoExportSettings()
        {
            var state = MusicLibrarySession.State;
            var group = Group("导出舞台视频");
            if (!MusicPlatform.Desktop) { var note = Box(group, "music-settings-row"); Text(note, "导出舞台视频" + MusicPlatform.DesktopOnlyNote.Replace("这项功能", ""), "music-setting-note"); return; }
            string id = TabletMusicAppUI.tabletCurrentTrackId; var track = MusicLibrarySession.Find(id);
            var clip = MusicAudioEffectsEngine.GetActiveDeck()?.clip;
            if (track == null || clip == null)
            {
                var hint = Box(group, "music-settings-row"); Text(hint, "先播放一首歌，再回到这里导出它的歌词舞台视频。", "music-setting-note"); return;
            }
            bool running = exportJob != null && !exportJob.Done && !exportJob.Failed && !exportJob.Cancelled;
            ChipsRow(group, "export-range", "范围", "前 30 秒适合先试看效果", ExportRangeNames, Mathf.Clamp(state.exportRange, 0, 1), i => { state.exportRange = i; MusicLibrarySession.Save(); });
            ChipsRow(group, "export-size", "画面大小", "越大越清晰，导出也越慢", ExportSizeNames, Mathf.Clamp(state.exportSize, 0, 1), i => { state.exportSize = i; MusicLibrarySession.Save(); });
            var rates = new string[ExportMbps.Length]; for (int i = 0; i < rates.Length; i++) rates[i] = ExportMbps[i] + " Mbps";
            ChipsRow(group, "export-bitrate", "码率", "越高画质越好，文件越大", rates, Mathf.Clamp(state.exportBitrate, 0, ExportMbps.Length - 1), i => { state.exportBitrate = i; MusicLibrarySession.Save(); });

            string path = string.IsNullOrEmpty(state.exportPath) ? DefaultExportPath(track.title) : state.exportPath;
            var where = Box(group, "music-settings-row"); where.AddToClassList("music-settings-chiprow");
            Text(where, "保存位置", "music-setting-title").style.flexGrow = 0;
            Text(where, path, "music-setting-note").name = "music-export-path";
            var buttons = Box(where, "music-settings-chips");
            var choose = Chip(buttons, "选择位置", () =>
            {
                string picked = MusicVideoSaveDialog.Pick(path);
                if (!string.IsNullOrEmpty(picked)) { state.exportPath = picked; MusicLibrarySession.Save(); RefreshSettings(); }
            }, "music-export-choose"); choose.AddToClassList("music-settings-chip");
            if (!string.IsNullOrEmpty(state.exportPath)) { var reset = Chip(buttons, "用默认位置", () => { state.exportPath = ""; MusicLibrarySession.Save(); RefreshSettings(); }, "music-export-default"); reset.AddToClassList("music-settings-chip"); }

            var go = Box(group, "music-settings-row"); go.AddToClassList("music-settings-chiprow");
            var status = Text(go, exportJob != null ? exportJob.Status : "点「开始导出」后，在这里看进度。导出完成的视频会出现在平板相册里。", "music-setting-note"); status.name = "music-export-status";
            var actions = Box(go, "music-settings-chips");
            if (running)
            {
                var cancel = Chip(actions, "取消导出", () => { exportJob.Cancel(); }, "music-export-cancel"); cancel.AddToClassList("music-settings-chip");
                Watch(status);
            }
            else
            {
                var start = Chip(actions, "开始导出", () => StartVideoExport(track, clip, path), "music-export-start"); start.AddToClassList("music-settings-chip");
            }
        }

        void StartVideoExport(MusicLibraryTrack track, AudioClip clip, string path)
        {
            var state = MusicLibrarySession.State;
            if (clip.loadType == AudioClipLoadType.Streaming || clip.loadState != AudioDataLoadState.Loaded) { ShowToast("这首歌还在边下边播，等完整载入后再导出"); return; }
            bool whole = state.exportRange == 1; bool big = state.exportSize == 1;
            exportTrackTitle = track.title;
            exportJob = MusicVideoExporter.Start(new MusicVideoOptions
            {
                trackId = track.id, clip = clip, startSeconds = 0, durationSeconds = whole ? clip.length : 30,
                width = big ? 1920 : 1280, height = big ? 1080 : 720, fps = 30, bitrateKbps = ExportMbps[Mathf.Clamp(state.exportBitrate, 0, ExportMbps.Length - 1)] * 1000, outputPath = path, galleryTitle = track.title,
            });
            RefreshSettings();
        }

        // Polls the running job, shows its progress and, when it ends, registers the file in the tablet gallery by path.
        void Watch(Label status)
        {
            var job = exportJob;
            status.schedule.Execute(() =>
            {
                if (job == null) return;
                status.text = job.Done || job.Failed || job.Cancelled ? status.text : job.Status + "  " + Mathf.RoundToInt(job.Progress * 100) + "%";
                if (!job.Done && !job.Failed && !job.Cancelled) return;
                if (exportJob != job) return;
                if (job.Done) { ShowToast("已导出，相册里可以看到"); }
                else if (job.Failed) ShowToast("导出失败：" + job.Error);
                RefreshSettings();
            }).Every(300).Until(() => job == null || job.Done || job.Failed || job.Cancelled);
        }
    }
}
