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
    static int StillWidth() { return int.TryParse(Environment.GetEnvironmentVariable("MUSIC_VIDEO_WIDTH"), out int w) && w >= 640 ? w : 1280; }
    const string Pending = "MusicVideoExportReview.Pending";
    static MusicVideoJob job; static double started, timeout, lastLog; static int stage; static string output; static AudioClip clip; static string trackId = "platform";
    // MUSIC_VIDEO_STYLES=all (or comma list) renders MUSIC_VIDEO_SECONDS from MUSIC_VIDEO_START once per style; the user's own style is restored after
    static System.Collections.Generic.Queue<string> styleQueue; static string savedStyle, currentStyle;
    static MusicVideoJob StartJob(float seconds, string suffix)
    {
        float.TryParse(Environment.GetEnvironmentVariable("MUSIC_VIDEO_START"), out float start);
        output = Path.Combine(Directory.GetCurrentDirectory(), "tools", "compile", "music_video", "export-" + (Environment.GetEnvironmentVariable("MUSIC_VIDEO_SOURCE") == "netease" ? "netease" : trackId) + suffix + ".mp4");
        double[] stills = null; string st = Environment.GetEnvironmentVariable("MUSIC_VIDEO_STILLS");
        if (!string.IsNullOrWhiteSpace(st)) { var list = new System.Collections.Generic.List<double>(); foreach (var x in st.Split(',')) if (double.TryParse(x.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v)) list.Add(v); stills = list.ToArray(); }
        return MusicVideoExporter.Start(new MusicVideoOptions { trackId = trackId, clip = clip, startSeconds = start, durationSeconds = seconds, width = StillWidth(), height = StillWidth() * 9 / 16, fps = 30, bitrateKbps = 8000, outputPath = output, galleryTitle = null, stills = stills, stillsPrefix = Environment.GetEnvironmentVariable("MUSIC_VIDEO_PREFIX") ?? "still" });
    }
    // NetEase path: MUSIC_VIDEO_SOURCE=netease MUSIC_VIDEO_QUERY=<title>; uses the editor's own saved login (persistentDataPath/MusicAuth)
    static NeteaseLocalBridge.Response reply; static bool replied; static NeteaseLocalBridge.RemoteTrack remote; static string lyricPath, translationPath; static UnityEngine.Networking.UnityWebRequest web;
    static void Ask(string method, NeteaseLocalBridge.Parameters p) { replied = false; reply = null; NeteaseLocalBridge.Instance.Send(method, p, r => { reply = r; replied = true; }); }

    static MusicVideoExportReview()
    {
        if (SessionState.GetBool(Pending, false)) { EditorApplication.update -= Update; EditorApplication.update += Update; }
        if (SessionState.GetBool(ServerKey, false)) { EditorApplication.update -= ServerUpdate; EditorApplication.update += ServerUpdate; }
    }

    // ---- the resident render server: Unity stays open, a job file in tools/compile/music_video/server asks for a render, the result is a state file. Saves the start-up of the editor on every look.
    //   Start once:  Unity.exe -batchmode -projectPath ... -executeMethod MusicVideoExportReview.Serve -logFile ...
    //   Ask:         write server/job.txt (KEY=value lines: MUSIC_VIDEO_STYLES, MUSIC_VIDEO_START, MUSIC_VIDEO_SECONDS, MUSIC_VIDEO_STILLS, MUSIC_VIDEO_PREFIX, MUSIC_VIDEO_SOURCE=netease)
    //   Answer:      server/state.txt reads ready | busy | done | fail (changed scripts are compiled before the job starts)
    //   Stop:        write server/stop.txt
    const string ServerKey = "MusicVideoExportReview.Server", RefreshedFor = "MusicVideoExportReview.RefreshedFor";
    static string ServerDir => Path.Combine(Directory.GetCurrentDirectory(), "tools", "compile", "music_video", "server");
    static double lastBeat;
    static void WriteState(string text) { try { Directory.CreateDirectory(ServerDir); File.WriteAllText(Path.Combine(ServerDir, "state.txt"), text); } catch (Exception) { } }
    public static void Serve()
    {
        SessionState.SetBool(ServerKey, true); Directory.CreateDirectory(ServerDir);
        try { File.Delete(Path.Combine(ServerDir, "stop.txt")); } catch (Exception) { }
        WriteState("ready"); EditorApplication.update -= ServerUpdate; EditorApplication.update += ServerUpdate;
    }
    static void ServerUpdate()
    {
        if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        string stop = Path.Combine(ServerDir, "stop.txt");
        if (File.Exists(stop)) { SessionState.SetBool(ServerKey, false); EditorApplication.update -= ServerUpdate; try { File.Delete(stop); } catch (Exception) { } WriteState("stopped"); EditorApplication.Exit(0); return; }
        string jobFile = Path.Combine(ServerDir, "job.txt");
        if (!File.Exists(jobFile)) return;
        string stamp = File.GetLastWriteTimeUtc(jobFile).Ticks.ToString();
        if (SessionState.GetString(RefreshedFor, "") != stamp) { SessionState.SetString(RefreshedFor, stamp); WriteState("busy"); AssetDatabase.Refresh(); return; }      // compiles what changed; a domain reload lands back here with the job still waiting
        string[] lines; try { lines = File.ReadAllLines(jobFile); File.Delete(jobFile); } catch (Exception) { return; }
        foreach (string k in new[] { "MUSIC_VIDEO_STYLES", "MUSIC_VIDEO_START", "MUSIC_VIDEO_SECONDS", "MUSIC_VIDEO_STILLS", "MUSIC_VIDEO_PREFIX", "MUSIC_VIDEO_SOURCE", "MUSIC_VIDEO_QUERY", "MUSIC_VIDEO_TRACK" }) Environment.SetEnvironmentVariable(k, null);
        foreach (string l in lines) { int eq = l.IndexOf('='); if (eq > 0) Environment.SetEnvironmentVariable(l.Substring(0, eq).Trim(), l.Substring(eq + 1).Trim()); }
        stage = 0; timeout = 0; remote = null; replied = false; reply = null; styleQueue = null; savedStyle = null; currentStyle = null; lyricPath = null; translationPath = null; job = null; clip = null;
        WriteState("busy"); Batch();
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
                    if (Environment.GetEnvironmentVariable("MUSIC_VIDEO_SOURCE") == "netease") { Ask("status", null); stage = 10; break; }
                    string name = Environment.GetEnvironmentVariable("MUSIC_VIDEO_TRACK"); if (!string.IsNullOrEmpty(name)) trackId = name;
                    clip = Resources.Load<AudioClip>("bgm/" + trackId);
                    if (clip == null) throw new Exception("No clip for " + trackId);
                    clip.LoadAudioData(); stage = 1; break;
                }
                case 10:
                    if (!replied) break;
                    Debug.Log("MUSIC_VIDEO_NETEASE status ok=" + reply.ok + " loggedIn=" + reply.result?.loggedIn + " nick=" + reply.result?.nickname + " err=" + reply.error);
                    Ask("search", new NeteaseLocalBridge.Parameters { keywords = Environment.GetEnvironmentVariable("MUSIC_VIDEO_QUERY") ?? "思い出の結晶" }); stage = 11; break;
                case 11:
                {
                    if (!replied) break;
                    if (!reply.ok || reply.result?.tracks == null || reply.result.tracks.Length == 0) throw new Exception("search failed: " + reply.error);
                    string want = Environment.GetEnvironmentVariable("MUSIC_VIDEO_QUERY") ?? "思い出の結晶";
                    foreach (var t in reply.result.tracks) { Debug.Log("MUSIC_VIDEO_NETEASE hit: " + t.title + " / " + t.artist + " / " + t.id + " / " + t.durationMs); if (remote == null && t.title != null && t.title.Contains(want)) remote = t; }
                    if (remote == null) remote = reply.result.tracks[0];
                    var track = MusicLibrarySession.RegisterRemote(remote, "netease"); trackId = track.id;
                    Ask("resolve", new NeteaseLocalBridge.Parameters { id = remote.id }); stage = 12; break;
                }
                case 12:
                {
                    if (!replied) break;
                    if (!reply.ok || string.IsNullOrEmpty(reply.result?.url)) throw new Exception("resolve failed: " + reply.error);
                    Debug.Log("MUSIC_VIDEO_NETEASE resolved trial=" + reply.result.trial + " type=" + reply.result.type);
                    var type = reply.result.type == "ogg" ? AudioType.OGGVORBIS : reply.result.type == "wav" ? AudioType.WAV : AudioType.MPEG;
                    web = UnityEngine.Networking.UnityWebRequestMultimedia.GetAudioClip(reply.result.url, type); web.timeout = 90; web.SendWebRequest(); stage = 13; break;
                }
                case 13:
                {
                    if (!web.isDone) break;
                    if (web.result != UnityEngine.Networking.UnityWebRequest.Result.Success) throw new Exception("download failed: " + web.error);
                    clip = UnityEngine.Networking.DownloadHandlerAudioClip.GetContent(web); web.Dispose();
                    Debug.Log("MUSIC_VIDEO_NETEASE clip " + clip.length.ToString("0.0") + " s " + clip.frequency + " Hz ch=" + clip.channels + " load=" + clip.loadType + "/" + clip.loadState);
                    Ask("lyric", new NeteaseLocalBridge.Parameters { id = remote.id }); stage = 14; break;
                }
                case 14:
                {
                    if (!replied) break;
                    string dir = Path.Combine(Application.temporaryCachePath, "video-review"); Directory.CreateDirectory(dir);
                    var r = reply.ok ? reply.result : null;
                    string main = r == null ? null : (!string.IsNullOrWhiteSpace(r.wordLyric) ? r.wordLyric : r.lyric);
                    if (!string.IsNullOrWhiteSpace(main)) { lyricPath = Path.Combine(dir, "ne.lrc"); File.WriteAllText(lyricPath, main, System.Text.Encoding.UTF8); if (!MusicTimedText.Import(trackId, lyricPath, false, out var msg)) Debug.LogWarning("lyric import: " + msg); }
                    if (r != null && !string.IsNullOrWhiteSpace(r.translation)) { translationPath = Path.Combine(dir, "ne-tr.lrc"); File.WriteAllText(translationPath, r.translation, System.Text.Encoding.UTF8); if (!MusicTimedText.Import(trackId, translationPath, true, out var msg2)) Debug.LogWarning("translation import: " + msg2); }
                    Debug.Log("MUSIC_VIDEO_NETEASE lyrics main=" + (main != null) + " translation=" + (translationPath != null));
                    MusicLibrarySession.State.lyricTranslation = true;
                    float seconds = 30; float.TryParse(Environment.GetEnvironmentVariable("MUSIC_VIDEO_SECONDS"), out seconds); if (seconds <= 0) seconds = 30;
                    string styles = Environment.GetEnvironmentVariable("MUSIC_VIDEO_STYLES");
                    if (!string.IsNullOrEmpty(styles))
                    {
                        savedStyle = MusicLibrarySession.State.stageStyle; styleQueue = new System.Collections.Generic.Queue<string>();
                        if (styles == "all") for (int i = 0; i < StageStyles.Count; i++) styleQueue.Enqueue(StageStyles.IdAt(i)); else foreach (var x in styles.Split(',')) styleQueue.Enqueue(x.Trim());
                        currentStyle = styleQueue.Dequeue(); MusicLibrarySession.State.stageStyle = currentStyle; job = StartJob(seconds, "-" + currentStyle);
                    }
                    else
                    {
                        output = Path.Combine(Directory.GetCurrentDirectory(), "tools", "compile", "music_video", "export-netease.mp4");
                        job = MusicVideoExporter.Start(new MusicVideoOptions { trackId = trackId, clip = clip, startSeconds = 0, durationSeconds = seconds, width = 1280, height = 720, fps = 30, bitrateKbps = 8000, outputPath = output, galleryTitle = remote.title });
                    }
                    started = EditorApplication.timeSinceStartup; stage = 2; break;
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
                    if (job.Done && styleQueue != null && styleQueue.Count > 0)
                    {
                        Debug.Log("MUSIC_VIDEO_STYLE_DONE " + currentStyle);
                        currentStyle = styleQueue.Dequeue(); MusicLibrarySession.State.stageStyle = currentStyle;
                        float sec = 10; float.TryParse(Environment.GetEnvironmentVariable("MUSIC_VIDEO_SECONDS"), out sec); job = StartJob(sec > 0 ? sec : 10, "-" + currentStyle);
                        break;
                    }
                    if (job.Done)
                    {
                        if (savedStyle != null) MusicLibrarySession.State.stageStyle = savedStyle;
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
        if (SessionState.GetBool(ServerKey, false)) { WriteState(code == 0 ? "done" : "fail"); EditorApplication.isPlaying = false; return; }      // the server stays open
        EditorApplication.isPlaying = false; EditorApplication.Exit(code);
    }
}
#endif
