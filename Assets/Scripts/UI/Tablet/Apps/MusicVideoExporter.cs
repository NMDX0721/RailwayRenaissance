using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;
using Debug = UnityEngine.Debug;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>What to render: a stretch of a track with its lyrics, drawn by the stage in its current style, encoded by ffmpeg.</summary>
    public sealed class MusicVideoOptions
    {
        public string trackId;
        public AudioClip clip;                 // decoded (DecompressOnLoad): the audio of the video and what drives the stage
        public double startSeconds, durationSeconds = 30;
        public int width = 1280, height = 720, fps = 30, bitrateKbps = 8000;
        public string outputPath;
        public double[] stills; public string stillsPrefix;      // stills mode (review tool): only these moments, seconds from the start, are saved as png files <stillsPrefix>_t<sec>.png; nothing is encoded
        public string galleryTitle;            // when set, the finished file is registered in the tablet gallery (by path) under this title
    }

    /// <summary>A running (or finished) export. Poll Progress / Done / Error from the UI.</summary>
    public sealed class MusicVideoJob
    {
        public float Progress;                 // 0..1
        public string Status = "准备中";
        public bool Done, Failed, Cancelled;
        public string Error, OutputPath;
        public double ElapsedSeconds;
        internal bool cancelRequested;
        public void Cancel() => cancelRequested = true;
    }

    /// <summary>
    /// Renders the lyric stage offline, frame by frame, into a hidden render target and pipes the frames to ffmpeg together with the audio.
    /// Offline means the video is exact whatever the speed of the machine: every frame is one fixed step of the stage fed with levels computed from the audio samples.
    /// </summary>
    public static class MusicVideoExporter
    {
        public const string FfmpegPrefKey = "MusicFfmpegPath";

        /// <summary>ffmpeg.exe: the path the player set, one shipped next to the game, or the first one on PATH. Null when none is found.</summary>
        public static string FindFfmpeg()
        {
            string saved = PlayerPrefs.GetString(FfmpegPrefKey, "");
            if (!string.IsNullOrEmpty(saved) && File.Exists(saved)) return saved;
            string env = Environment.GetEnvironmentVariable("FFMPEG");
            if (!string.IsNullOrEmpty(env) && File.Exists(env)) return env;
            foreach (string candidate in new[]
            {
                Path.Combine(Application.streamingAssetsPath, "ffmpeg", "ffmpeg.exe"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg", "ffmpeg.exe"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe"),
            }) if (File.Exists(candidate)) return candidate;
            string path = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string directory in path.Split(Path.PathSeparator))
            {
                try { string candidate = Path.Combine(directory.Trim().Trim('"'), "ffmpeg.exe"); if (File.Exists(candidate)) return candidate; } catch (Exception) { }
            }
            return null;
        }

        public static MusicVideoJob Start(MusicVideoOptions options)
        {
            var job = new MusicVideoJob { OutputPath = options.outputPath };
            var host = new GameObject("MusicVideoExport") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<Runner>().Begin(options, job);
            return job;
        }

        sealed class Runner : MonoBehaviour
        {
            public void Begin(MusicVideoOptions options, MusicVideoJob job) => StartCoroutine(Guard(Run(options, job), job));

            // Anything the export throws (an unplugged drive, a refused path) must end the job, or it counts as running forever.
            static IEnumerator Guard(IEnumerator work, MusicVideoJob job)
            {
                while (true)
                {
                    try { if (!work.MoveNext()) yield break; }
                    catch (Exception e) { Fail(job, "导出出错：" + e.Message); Debug.LogException(e); yield break; }
                    yield return work.Current;
                }
            }

            IEnumerator Run(MusicVideoOptions o, MusicVideoJob job)
            {
                var timer = Stopwatch.StartNew();
                RenderTexture target = null; PanelSettings settings = null; GameObject sceneObject = null; Process ffmpeg = null; MfMp4Writer mf = null; string wav = null; Texture2D readback = null;
                var errors = new StringBuilder(); string partial = null; bool stillsMode = o.stills != null && o.stills.Length > 0;
                try
                {
                    if (o.clip == null || o.clip.loadType == AudioClipLoadType.Streaming || o.clip.loadState != AudioDataLoadState.Loaded) { Fail(job, "这首歌的音频还没有完整载入，不能导出。"); yield break; }
                    var track = MusicLibrarySession.Find(o.trackId);
                    if (track == null) { Fail(job, "找不到这首歌的信息。"); yield break; }
                    double available = o.clip.length - o.startSeconds;
                    double duration = Math.Min(o.durationSeconds, available);
                    if (duration <= .5) { Fail(job, "选定的时间范围没有可用的音频。"); yield break; }
                    int frames = Mathf.Max(1, Mathf.RoundToInt((float)(duration * o.fps)));
                    if (stillsMode) { double last = 0; foreach (double d in o.stills) last = Math.Max(last, d); frames = Mathf.Min(frames, Mathf.RoundToInt((float)(last * o.fps)) + 1); }
                    Directory.CreateDirectory(Path.GetDirectoryName(o.outputPath) ?? ".");
                    // written beside the target and moved over it only when finished, so an earlier video survives a cancel or a failure
                    partial = Path.Combine(Path.GetDirectoryName(o.outputPath) ?? ".", Path.GetFileNameWithoutExtension(o.outputPath) + ".partial" + Path.GetExtension(o.outputPath));

                    // ---- the scene, drawn by its own panel into a render texture ----
                    target = new RenderTexture(o.width, o.height, 0, RenderTextureFormat.ARGB32) { name = "MusicVideoTarget" }; target.Create();
                    var template = Resources.Load<PanelSettings>("UI/TitleScreenPanelSettings");
                    settings = template != null ? Instantiate(template) : ScriptableObject.CreateInstance<PanelSettings>();
                    settings.targetTexture = target; settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                    settings.referenceResolution = new Vector2Int(1280, 720); settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight; settings.match = .5f;
                    settings.clearColor = true; settings.colorClearValue = Color.black;
                    sceneObject = new GameObject("MusicVideoScene") { hideFlags = HideFlags.HideAndDontSave };
                    var document = sceneObject.AddComponent<UIDocument>(); document.panelSettings = settings;
                    var scene = new Scene(track);
                    var sheet = Resources.Load<StyleSheet>("UI/MusicTerminal"); if (sheet != null) document.rootVisualElement.styleSheets.Add(sheet);
                    document.rootVisualElement.Add(scene.root);
                    for (int i = 0; i < 3; i++) yield return null;   // let the layout settle before the first frame
                    if (!string.IsNullOrEmpty(track.provider))   // an online song: fetch its real cover first so the backdrop takes the cover's colours
                    {
                        bool coverReady = false; MusicAlbumArtResolver.LoadRemoteCover(track.id, _ => coverReady = true);
                        float until = Time.realtimeSinceStartup + 10f; while (!coverReady && Time.realtimeSinceStartup < until) yield return null;
                        if (coverReady) scene.RefreshCover();
                    }

                    // ---- audio for the video: the chosen stretch as a wav ----

                    // the encoder that ships with Windows first (no extra files); ffmpeg only when that is not available
                    int rate = o.clip.frequency, channels = o.clip.channels;
                    string mfError = null;
                    if (stillsMode) mfError = "stills";
                    else if ((rate == 44100 || rate == 48000) && (channels == 1 || channels == 2))
                        mf = MfMp4Writer.Create(partial, o.width, o.height, o.fps, Mathf.Max(500, o.bitrateKbps) * 1000, rate, channels, out mfError);
                    else mfError = "采样率或声道数不被内置编码器支持";
                    if (mf == null && !stillsMode)
                    {
                        wav = Path.Combine(Application.temporaryCachePath, "music-video-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".wav");
                        WriteWav(o.clip, o.startSeconds, duration, wav);
                        string exe = FindFfmpeg();
                        if (exe == null) { Fail(job, "内置编码器不可用（" + mfError + "），也没有找到 ffmpeg。"); yield break; }
                        Debug.Log("[MusicVideo] built-in encoder unavailable (" + mfError + "), using ffmpeg");
                        ffmpeg = StartFfmpeg(exe, o, wav, partial, errors);
                        if (ffmpeg == null) { Fail(job, "无法启动 ffmpeg"); yield break; }
                    }
                    float[] pcm = null; byte[] pcmBytes = null;
                    if (mf != null) { int from0 = Mathf.Clamp((int)(o.startSeconds * rate), 0, o.clip.samples); int count0 = Mathf.Clamp((int)(duration * rate), 0, o.clip.samples - from0); pcm = new float[count0 * channels]; o.clip.GetData(pcm, from0); pcmBytes = new byte[(rate / o.fps + 2) * channels * 2]; }
                    readback = new Texture2D(o.width, o.height, TextureFormat.RGBA32, false);
                    var analysis = new MusicAudioAnalysis(o.clip);
                    byte[] buffer = new byte[o.width * o.height * 4];
                    float step = 1f / o.fps; float simNow = 0;
                    var stream = ffmpeg?.StandardInput.BaseStream;
                    job.Status = "渲染中";

                    // a short warm-up so the flow, the glide of the bands and the first line are settled when the video starts
                    int warm = o.fps;
                    for (int i = -warm; i < frames; i++)
                    {
                        if (job.cancelRequested) { job.Cancelled = true; job.Status = "已取消"; break; }
                        double t = o.startSeconds + Math.Max(0, i) * (double)step;
                        analysis.Measure(t, out float power, out float low, out float mid, out float high);
                        simNow += step;
                        scene.Step(t, simNow, step, power, low, mid, high);
                        yield return null;   // the panel draws into the target at the end of this frame; by the next one it holds the picture
                        if (i < 0) continue;
                        if (stillsMode)
                        {
                            int hit = -1; for (int k = 0; k < o.stills.Length; k++) if (i == Mathf.RoundToInt((float)(o.stills[k] * o.fps))) hit = k;
                            if (hit >= 0)
                            {
                                RenderTexture.active = target; readback.ReadPixels(new Rect(0, 0, o.width, o.height), 0, 0); RenderTexture.active = null;
                                string png = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(o.outputPath) ?? ".", "..", "folia_compare", o.stillsPrefix + "_t" + o.stills[hit].ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ".png"));
                                Directory.CreateDirectory(Path.GetDirectoryName(png)); File.WriteAllBytes(png, readback.EncodeToPNG());
                            }
                            job.Progress = (i + 1f) / frames; job.Status = "静帧 " + (i + 1) + " / " + frames;
                            continue;
                        }
                        RenderTexture.active = target; readback.ReadPixels(new Rect(0, 0, o.width, o.height), 0, 0); RenderTexture.active = null;
                        readback.GetRawTextureData<byte>().CopyTo(buffer);
                        bool writeFailed = false;
                        if (mf != null)
                        {
                            for (int p = 0; p < buffer.Length; p += 4) { byte r = buffer[p]; buffer[p] = buffer[p + 2]; buffer[p + 2] = r; }   // RGBA -> BGRA
                            long t0 = (long)i * 10000000L / o.fps, t1 = (long)(i + 1) * 10000000L / o.fps;
                            writeFailed = !mf.WriteVideo(buffer, t0, t1 - t0);
                            int a0 = (int)((long)i * rate / o.fps), a1 = Math.Min((int)((long)(i + 1) * rate / o.fps), pcm.Length / channels);
                            int n = (a1 - a0) * channels;
                            if (!writeFailed && n > 0)
                            {
                                for (int k = 0; k < n; k++) { short v = (short)Mathf.Clamp(Mathf.RoundToInt(pcm[a0 * channels + k] * 32767f), -32768, 32767); pcmBytes[k * 2] = (byte)(v & 255); pcmBytes[k * 2 + 1] = (byte)((v >> 8) & 255); }
                                writeFailed = !mf.WriteAudio(pcmBytes, n * 2, (long)a0 * 10000000L / rate, (long)(a1 - a0) * 10000000L / rate);
                            }
                            if (writeFailed) { Fail(job, "内置编码器写入失败：" + mf.Error); yield break; }
                        }
                        else
                        {
                            try { stream.Write(buffer, 0, buffer.Length); } catch (Exception) { writeFailed = true; }
                            if (writeFailed) { Fail(job, "ffmpeg 提前结束：" + Tail(errors)); yield break; }
                        }
                        job.Progress = (i + 1f) / frames; job.ElapsedSeconds = timer.Elapsed.TotalSeconds;
                        job.Status = "渲染中 " + (i + 1) + " / " + frames;
                    }

                    if (stillsMode && !job.Cancelled) { job.Progress = 1; job.Status = "完成"; job.Done = true; job.ElapsedSeconds = timer.Elapsed.TotalSeconds; yield break; }
                    if (job.Cancelled) { try { stream?.Close(); ffmpeg?.Kill(); } catch (Exception) { } if (mf != null) { mf.Dispose(); mf = null; } yield break; }
                    job.Status = "编码收尾";
                    if (mf != null)
                    {
                        bool ok = mf.Finish(); string why = mf.Error; mf = null;
                        if (!ok || !File.Exists(partial)) { Fail(job, "内置编码器收尾失败：" + why); yield break; }
                        Publish(partial, o.outputPath);
                        job.Progress = 1; job.Status = "完成"; job.Done = true; job.ElapsedSeconds = timer.Elapsed.TotalSeconds;
                        if (!string.IsNullOrEmpty(o.galleryTitle)) TabletMediaRegistry.Add(o.outputPath, "video", o.galleryTitle, "music");
                        yield break;
                    }
                    try { stream.Close(); } catch (Exception) { }
                    while (!ffmpeg.HasExited) { if (job.cancelRequested) { try { ffmpeg.Kill(); } catch (Exception) { } job.Cancelled = true; yield break; } yield return null; }
                    if (ffmpeg.ExitCode != 0 || !File.Exists(partial)) { Fail(job, "ffmpeg 失败：" + Tail(errors)); yield break; }
                    Publish(partial, o.outputPath);
                    job.Progress = 1; job.Status = "完成"; job.Done = true; job.ElapsedSeconds = timer.Elapsed.TotalSeconds;
                    if (!string.IsNullOrEmpty(o.galleryTitle)) TabletMediaRegistry.Add(o.outputPath, "video", o.galleryTitle, "music");
                }
                finally
                {
                    if (readback != null) Destroy(readback);
                    if (sceneObject != null) Destroy(sceneObject);
                    if (settings != null) Destroy(settings);
                    if (target != null) { target.Release(); Destroy(target); }
                    if (wav != null) TryDelete(wav);
                    if (mf != null) mf.Dispose();
                    if (ffmpeg != null) { try { if (!ffmpeg.HasExited) { ffmpeg.Kill(); ffmpeg.WaitForExit(2000); } } catch (Exception) { } ffmpeg.Dispose(); }
                    if (partial != null) TryDelete(partial);      // gone already when the export succeeded
                    MusicStageBackgrounds.ReleaseLoaded(); MusicStageCappella.AvatarTrackId = null;
                    Destroy(gameObject);
                }
            }

            static void Fail(MusicVideoJob job, string message) { job.Failed = true; job.Error = message; job.Status = "失败"; Debug.LogWarning("[MusicVideo] " + message); }
            static void Publish(string from, string to) { if (File.Exists(to)) File.Replace(from, to, null); else File.Move(from, to); }
            static void TryDelete(string path) { try { if (File.Exists(path)) File.Delete(path); } catch (Exception) { } }
            static string Tail(StringBuilder text) { string s = text.ToString().Trim(); return s.Length > 300 ? s.Substring(s.Length - 300) : s; }

            static Process StartFfmpeg(string exe, MusicVideoOptions o, string wav, string target, StringBuilder errors)
            {
                int k = Mathf.Max(500, o.bitrateKbps);
                string args = "-y -hide_banner -loglevel error -f rawvideo -pix_fmt rgba -s " + o.width + "x" + o.height + " -r " + o.fps + " -i - -i \"" + wav + "\" " +
                    "-vf vflip -c:v libx264 -preset medium -b:v " + k + "k -maxrate " + (int)(k * 1.25f) + "k -bufsize " + k * 2 + "k -pix_fmt yuv420p " +
                    "-c:a aac -b:a 192k -shortest -movflags +faststart \"" + target + "\"";
                try
                {
                    var p = new Process { StartInfo = new ProcessStartInfo { FileName = exe, Arguments = args, UseShellExecute = false, CreateNoWindow = true,
                        RedirectStandardInput = true, RedirectStandardError = true, RedirectStandardOutput = true } };
                    p.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (errors) errors.AppendLine(e.Data); };
                    p.OutputDataReceived += (_, _) => { };
                    p.Start(); p.BeginErrorReadLine(); p.BeginOutputReadLine();
                    return p;
                }
                catch (Exception ex) { Debug.LogWarning("[MusicVideo] ffmpeg start failed: " + ex.Message); return null; }
            }

            // 16-bit PCM wav of [start, start + duration) of the clip.
            static void WriteWav(AudioClip clip, double start, double duration, string path)
            {
                int channels = clip.channels, rate = clip.frequency;
                int from = Mathf.Clamp((int)(start * rate), 0, clip.samples), count = Mathf.Clamp((int)(duration * rate), 0, clip.samples - from);
                var data = new float[count * channels]; clip.GetData(data, from);
                using (var file = new FileStream(path, FileMode.Create, FileAccess.Write))
                using (var w = new BinaryWriter(file))
                {
                    int bytes = data.Length * 2;
                    w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                    w.Write(16); w.Write((short)1); w.Write((short)channels); w.Write(rate); w.Write(rate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16);
                    w.Write(Encoding.ASCII.GetBytes("data")); w.Write(bytes);
                    for (int i = 0; i < data.Length; i++) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(data[i] * 32767f), -32768, 32767));
                }
            }
        }

        // The picture itself: the backdrop and the lyric stage, with the song's name in the corner.
        sealed class Scene
        {
            public readonly VisualElement root = new VisualElement { name = "music-video-scene" };
            readonly MusicReactiveStageView reactive = new MusicReactiveStageView();
            readonly MusicStageLyrics stage = new MusicStageLyrics { pickingMode = PickingMode.Ignore };
            readonly MusicTimedDocument document;
            readonly MusicLibraryTrack track;
            float chorus;

            public Scene(MusicLibraryTrack track)
            {
                this.track = track; MusicStageCappella.AvatarTrackId = track.id;
                root.AddToClassList("music-terminal"); root.style.position = Position.Absolute; root.style.left = 0; root.style.right = 0; root.style.top = 0; root.style.bottom = 0;
                root.style.backgroundColor = new Color(.04f, .05f, .05f);
                var state = MusicLibrarySession.State;
                var font = StageFonts.Pixel(); if (font != null) root.style.unityFontDefinition = new FontDefinition { font = font };
                reactive.BackdropSize = new Vector2Int(1024, 576);
                root.Add(reactive); reactive.SetTrack(track); reactive.SetLook(state.lyricMotion == 0 ? "static" : state.lyricMotion == 1 ? "follow" : state.stageStyle);
                root.Add(stage); stage.Select(state.stageStyle);
                var title = new Label((track.title ?? "") + (string.IsNullOrEmpty(track.artist) ? "" : "  ·  " + track.artist)) { pickingMode = PickingMode.Ignore, enableRichText = false };
                title.style.position = Position.Absolute; title.style.left = 28; title.style.top = 20; title.style.fontSize = 16; title.style.color = new Color(1, 1, 1, .55f);
                root.Add(title);
                document = MusicTimedText.Load(track) ?? new MusicTimedDocument();
            }

            /// <summary>Picks up the cover once it has arrived (remote covers load a moment after the track is known).</summary>
            public void RefreshCover() => reactive.SetTrack(track, true);
            public bool HasCover => MusicAlbumArtResolver.GetAlbumCover(track.id, track.category) != null;

            public void Step(double t, float simNow, float dt, float power, float low, float mid, float high)
            {
                var state = MusicLibrarySession.State;
                double offset = (MusicTimedText.Preference(track.id)?.offsetMs ?? 0) + state.lyricGlobalOffsetMs;
                double clock = t + offset / 1000d;
                int active = document.Active(clock);
                bool inChorus = active >= 0 && document.IsChorus(active);
                chorus = Mathf.Lerp(chorus, inChorus ? 1f : 0f, 1 - Mathf.Exp(-dt * (inChorus ? 2.5f : 1.2f)));
                reactive.ChorusBoost = chorus;
                reactive.Feed(simNow, power, low, mid, high, (float)t);
                reactive.Tick(null, true, false);
                stage.Select(state.stageStyle);
                stage.Tick(document, active, clock, dt, false, state.estimateWords, Mathf.Clamp(state.lyricFontSize / 24f, .75f, 1.5f), reactive.PrimaryColor, reactive.VisualEnergy,
                    state.lyricTranslation, StageTuning.FromState(state), reactive.BandLow, reactive.BandMid, reactive.BandHigh, track.title, chorus);
            }
        }
    }
}
