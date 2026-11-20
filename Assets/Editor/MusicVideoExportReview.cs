#if UNITY_EDITOR
using System;
using System.IO;
using RailwayRenaissance.UI.Tablet.Apps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Batch check of the video export: renders a short stretch of a bundled track (with generated lyrics and translation) to an mp4.
/// Run: Unity.exe -batchmode -projectPath ... -executeMethod MusicVideoExportReview.Batch   (MUSIC_VIDEO_SECONDS, MUSIC_VIDEO_TRACK optional)
/// </summary>
[InitializeOnLoad]
public static class MusicVideoExportReview
{
    const string Pending = "MusicVideoExportReview.Pending";
    static MusicVideoJob job; static double started, timeout, lastLog; static int stage; static string output; static AudioClip clip; static string trackId = "platform";

    static MusicVideoExportReview()
    {
        if (SessionState.GetBool(Pending, false)) { EditorApplication.update -= Update; EditorApplication.update += Update; }
    }

    public static void Batch()
    {
        SessionState.SetBool(Pending, true);
        Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), "tools", "compile", "music_video"));
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorApplication.isPlaying = true;
    }

    static void Update()
    {
        if (!EditorApplication.isPlaying) return;
        try
        {
            if (timeout == 0) timeout = EditorApplication.timeSinceStartup + 900;
            if (EditorApplication.timeSinceStartup > timeout) throw new TimeoutException("video export review timed out");
            switch (stage)
            {
                case 0:
                {
                    string name = Environment.GetEnvironmentVariable("MUSIC_VIDEO_TRACK"); if (!string.IsNullOrEmpty(name)) trackId = name;
                    clip = Resources.Load<AudioClip>("bgm/" + trackId);
                    if (clip == null) throw new Exception("No clip for " + trackId);
                    clip.LoadAudioData(); stage = 1; break;
                }
                case 1:
                {
                    if (clip.loadState == AudioDataLoadState.Loading) break;
                    if (clip.loadState != AudioDataLoadState.Loaded) throw new Exception("Clip did not load: " + clip.loadState);
                    string dir = Path.Combine(Application.temporaryCachePath, "video-review"); Directory.CreateDirectory(dir);
                    var lrc = new System.Text.StringBuilder(); var tr = new System.Text.StringBuilder();
                    string[] words = { "沿线试音", "归途回声", "站台的灯", "远方的风", "钢轨之间", "慢慢向前", "雾峰车站", "夕阳落下" };
                    string[] english = { "Test sound along the line", "Echoes on the way home", "The platform lamp", "Wind from afar", "Between the rails", "Slowly moving on", "Wufeng station", "The sun goes down" };
                    for (int i = 0; i < 12; i++)
                    {
                        double s = i * 2.6; string stamp = string.Format("{0:00}:{1:00.00}", (int)(s / 60), s % 60);
                        lrc.Append('[').Append(stamp).Append(']').AppendLine(words[i % words.Length]);
                        double e = s + 2.4; string st = string.Format("00:{0:00}:{1:00},{2:000}", (int)(s / 60) % 60, (int)s % 60, (int)((s % 1) * 1000)), et = string.Format("00:{0:00}:{1:00},{2:000}", (int)(e / 60) % 60, (int)e % 60, (int)((e % 1) * 1000));
                        tr.Append(i + 1).AppendLine().Append(st).Append(" --> ").AppendLine(et).AppendLine(english[i % english.Length]).AppendLine();
                    }
                    string lrcPath = Path.Combine(dir, "video.lrc"), trPath = Path.Combine(dir, "video-translation.srt");
                    File.WriteAllText(lrcPath, lrc.ToString(), System.Text.Encoding.UTF8); File.WriteAllText(trPath, tr.ToString(), System.Text.Encoding.UTF8);
                    if (!MusicTimedText.Import(trackId, lrcPath, false, out _) || !MusicTimedText.Import(trackId, trPath, true, out _)) throw new Exception("lyrics import failed");
                    MusicLibrarySession.State.lyricTranslation = true;
                    float seconds = 10; float.TryParse(Environment.GetEnvironmentVariable("MUSIC_VIDEO_SECONDS"), out seconds); if (seconds <= 0) seconds = 10;
                    output = Path.Combine(Directory.GetCurrentDirectory(), "tools", "compile", "music_video", "export-" + trackId + ".mp4");
                    job = MusicVideoExporter.Start(new MusicVideoOptions { trackId = trackId, clip = clip, startSeconds = 0, durationSeconds = seconds, width = 1280, height = 720, fps = 30, bitrateKbps = 6000, outputPath = output, galleryTitle = "导出自测" });
                    started = EditorApplication.timeSinceStartup; stage = 2; break;
                }
                case 2:
                    if (EditorApplication.timeSinceStartup > lastLog + 3) { lastLog = EditorApplication.timeSinceStartup; Debug.Log("MUSIC_VIDEO_PROGRESS: " + job.Status + " " + job.Progress.ToString("0.00")); }
                    if (job.Failed) throw new Exception("export failed: " + job.Error);
                    if (job.Done)
                    {
                        var size = new FileInfo(output).Length;
                        Debug.Log("MUSIC_VIDEO_REGISTRY: " + RailwayRenaissance.UI.Tablet.TabletMediaRegistry.All("video").Count + " entries, first=" + (RailwayRenaissance.UI.Tablet.TabletMediaRegistry.All("video").Count > 0 ? RailwayRenaissance.UI.Tablet.TabletMediaRegistry.All("video")[0].path : "none"));
                        Debug.Log("MUSIC_VIDEO_OK: " + output + " " + size + " bytes in " + (EditorApplication.timeSinceStartup - started).ToString("0.0") + " s");
                        Finish(0);
                    }
                    break;
            }
        }
        catch (Exception ex) { Debug.LogError("MUSIC_VIDEO_FAIL: " + ex); Finish(1); }
    }

    static void Finish(int code)
    {
        SessionState.SetBool(Pending, false); EditorApplication.update -= Update;
        EditorApplication.isPlaying = false; EditorApplication.Exit(code);
    }
}
#endif
