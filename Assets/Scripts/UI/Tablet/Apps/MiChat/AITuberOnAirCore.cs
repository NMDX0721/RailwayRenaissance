using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using RailwayRenaissance.VN.Mavatar;
using UnityEngine;
using UnityEngine.Networking;

namespace RailwayRenaissance.UI.Tablet.Apps.MiChat
{
    /// <summary>
    /// Full-featured C# port of shinshin86/aituber-onair pipeline:
    /// multi-provider OpenAI-compatible LLM (DeepSeek/OpenAI/Gemini/Offline fallback),
    /// real WAV TTS + AudioSource RMS lip-sync, 3-tier rolling + summarized memory,
    /// end-of-frame Vision screenshot commentary, On-Air virtual railway danmaku, and touch reactions.
    /// </summary>
    public sealed class AITuberOnAirCore : MonoBehaviour
    {
        public const string PrefBaseUrl = "MiChat_ApiBaseUrl";
        public const string PrefModel = "MiChat_Model";
        public const string PrefApiKey = "MiChat_ApiKey";
        public const string PrefTtsEnabled = "MiChat_TtsEnabled";
        public const string PrefTtsUrl = "MiChat_TtsUrl";
        public const string PrefTtsVoice = "MiChat_TtsVoice";
        public const string PrefTtsApiKey = "MiChat_TtsApiKey";

        public const string DefaultBaseUrl = "https://api.openai.com/v1/chat/completions";
        public const string DefaultModel = "gpt-4o-mini";
        public const string DefaultTtsUrl = "https://api.openai.com/v1/audio/speech";
        public const string DefaultTtsVoice = "nova";

        [Serializable]
        public sealed class ChatTurn
        {
            public string role;      // "user", "assistant", "danmaku"
            public string sender;    // display name for danmaku
            public string text;
            public string expression;
            public string timestamp;
        }

        [Serializable]
        private sealed class MemoryStore
        {
            public string longTermSummary = "";
            public List<ChatTurn> turns = new();
            public int turnsSinceSummary;   // the kept turns are capped, so their count cannot say when a summary is due
        }

        public IReadOnlyList<ChatTurn> History => memory.turns;
        public string LongTermSummary => memory.longTermSummary;
        public string LatestSubtitle { get; private set; } = "你好呀，我是五峰铁路的浅川灯里～";
        public string LatestDanmaku { get; private set; } = "";
        public bool IsGenerating { get; private set; }
        public bool OnAirEnabled { get; set; }

        public event Action OnHistoryUpdated;
        public event Action<string> OnStatusChanged;
        public event Action<string> OnSubtitleChanged;
        public event Action<string> OnDanmakuReceived;

        private readonly MemoryStore memory = new();
        private int memoryEpoch;   // bumped by ClearMemory, so a summary already on its way is thrown away
        private readonly float[] audioSamples = new float[256];
        private AudioSource audioSource;
        private IAvatarPortraitDriver driver;
        private string memoryFilePath;
        private float speakRemaining;
        private float speakPhase;
        private float nextOnAirTime;
        private int onAirIndex;
        private int touchIndex;

        private static readonly Regex TagRegex = new(@"\[([a-zA-Z0-9_]+)\]", RegexOptions.Compiled);

        private static readonly (string viewer, string comment)[] VirtualDanmakuPool =
        {
            ("五峰铁道迷", "灯里晚上好！今天 NF-5K 的鸣笛声真好听！"),
            ("老陈", "值班室茶烧好了，待会记得检查西线道岔表。"),
            ("苏星柠", "灯里姐姐～我刚刚在站台拍到了超棒的晚霞！"),
            ("通勤乘客A", "今天准点到站啦，辛苦列车乘务组！"),
            ("茶嫂", "刚出炉的红豆包留了两个在站务室桌上哦～"),
            ("铁道摄影师", "请问明天早班车是双机重联还是单机牵引？")
        };

        private void Awake()
        {
            memoryFilePath = Path.Combine(Application.persistentDataPath, "michat_memory.json");
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            LoadMemory();
            nextOnAirTime = Time.unscaledTime + 8f;
        }

        public void AttachDriver(IAvatarPortraitDriver avatarDriver) => driver = avatarDriver;

        public void SendUserMessage(string userText)
        {
            if (string.IsNullOrWhiteSpace(userText) || IsGenerating) return;
            var clean = userText.Trim();
            AppendTurn("user", "你", clean, "normal");
            StartCoroutine(GenerateReplyRoutine(clean, imageBase64: null));
        }

        public void RequestVisionComment()
        {
            if (IsGenerating) return;
            StartCoroutine(CaptureAndCommentRoutine());
        }

        public void TriggerTouchReaction()
        {
            if (IsGenerating) return;
            touchIndex++;
            string line = (touchIndex % 4) switch
            {
                0 => "[shy][blush] 哇啊！突然戳我的话会吓一跳的啦……！",
                1 => "[happy][sparkle] 嘿嘿，今天制服上的当番袖章也有好好戴正哦！",
                2 => "[surprised][exclaim] 旗子差点滑掉！林班长，信号旗可不能当玩具呀～",
                _ => "[curious][question] 怎么啦？是在确认我的精神状态吗？满分待命中！"
            };
            ProcessAssistantOutput(line, speakTts: true);
        }

        public void SummarizeMemory()
        {
            if (IsGenerating || memory.turns.Count < 2) return;
            StartCoroutine(SummarizeMemoryRoutine());
        }

        public void ClearMemory()
        {
            memory.turns.Clear();
            memory.longTermSummary = "";
            memory.turnsSinceSummary = 0;
            memoryEpoch++;
            SaveMemory();
            OnHistoryUpdated?.Invoke();
            OnStatusChanged?.Invoke("短期与长期记忆已清空");
        }

        private void Update()
        {
            if (driver == null) return;

            if (audioSource != null && audioSource.isPlaying)
            {
                audioSource.GetOutputData(audioSamples, 0);
                float sum = 0f;
                for (int i = 0; i < audioSamples.Length; i++) sum += audioSamples[i] * audioSamples[i];
                driver.SetVoiceAmplitude(Mathf.Clamp01(Mathf.Sqrt(sum / audioSamples.Length) * 5.0f));
            }
            else if (speakRemaining > 0f)
            {
                speakRemaining -= Time.unscaledDeltaTime;
                speakPhase += Time.unscaledDeltaTime * 16f;
                float env = Mathf.Clamp01(0.26f + 0.52f * Mathf.Abs(Mathf.Sin(speakPhase)) * (0.65f + 0.35f * Mathf.Sin(speakPhase * 0.37f)));
                driver.SetVoiceAmplitude(env);
                if (speakRemaining <= 0f) driver.SetVoiceAmplitude(0f);
            }

            if (OnAirEnabled && !IsGenerating && Time.unscaledTime >= nextOnAirTime)
            {
                nextOnAirTime = Time.unscaledTime + 13f;
                TriggerOnAirDanmaku();
            }
        }

        private void TriggerOnAirDanmaku()
        {
            onAirIndex++;
            var item = VirtualDanmakuPool[onAirIndex % VirtualDanmakuPool.Length];
            LatestDanmaku = $"{item.viewer}：{item.comment}";
            OnDanmakuReceived?.Invoke(LatestDanmaku);
            AppendTurn("danmaku", item.viewer, item.comment, "normal");

            string prompt = $"[直播弹幕来自 {item.viewer}] {item.comment}";
            if (!string.IsNullOrEmpty(PlayerPrefs.GetString(PrefApiKey, "").Trim()))
            {
                StartCoroutine(GenerateReplyRoutine(prompt, imageBase64: null));
                return;
            }

            string offline = (onAirIndex % VirtualDanmakuPool.Length) switch
            {
                0 => "[happy][sparkle] 五峰铁道迷晚上好！今天风笛声特别清亮，我们全线都在安全运行中哦！",
                1 => "[happy] 收到老陈！西线道岔表我刚才已经核对完毕，马上就过去喝茶～",
                2 => $"[excited][starry] 星柠也来看直播啦！第 {GameData.Day} 天的晚霞确实超级美！",
                3 => $"[happy] 谢谢支持！现在居民信任度已经有 {GameData.Trust:F0}% 了，明天也会准点发车！",
                4 => "[shy][blush] 哇，茶嫂的红豆包！谢谢茶嫂，下班我立刻飞奔过去～",
                _ => "[curious][question] 明天早班牵引编组要看夜间调度单呢，我会提前在米聊同步给大家！"
            };
            ProcessAssistantOutput(offline, speakTts: true);
        }

        private IEnumerator CaptureAndCommentRoutine()
        {
            IsGenerating = true;
            OnStatusChanged?.Invoke("正在截取当前画面…");
            yield return new WaitForEndOfFrame();

            string b64 = null;
            Texture2D raw = null;
            Texture2D scaled = null;
            try
            {
                raw = ScreenCapture.CaptureScreenshotAsTexture();
                if (raw != null)
                {
                    int tw = 640, th = 360;
                    var rt = RenderTexture.GetTemporary(tw, th, 0, RenderTextureFormat.ARGB32);
                    Graphics.Blit(raw, rt);
                    var prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    scaled = new Texture2D(tw, th, TextureFormat.RGB24, false);
                    scaled.ReadPixels(new Rect(0, 0, tw, th), 0, 0);
                    scaled.Apply();
                    RenderTexture.active = prev;
                    RenderTexture.ReleaseTemporary(rt);
                    b64 = Convert.ToBase64String(scaled.EncodeToJPG(72));
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MiChat] Screenshot capture failed: " + ex.Message);
            }
            finally
            {
                if (raw != null) Destroy(raw);
                if (scaled != null) Destroy(scaled);
            }

            IsGenerating = false;
            AppendTurn("user", "你", "帮我看看当前画面～", "normal");

            if (!string.IsNullOrEmpty(b64) && !string.IsNullOrEmpty(PlayerPrefs.GetString(PrefApiKey, "").Trim()))
            {
                yield return GenerateReplyRoutine("请用浅川灯里的口吻简洁评价我发给你的这张当前游戏画面。", b64);
            }
            else
            {
                yield return new WaitForSecondsRealtime(0.25f);
                ProcessAssistantOutput($"[curious][starry] 看到啦！第 {GameData.Day} 天、资金 {GameData.Money:F0} 元、信任度 {GameData.Trust:F0}%——平板界面超整洁，接下来要继续巡线还是发车呀？", speakTts: true);
            }
        }

        private IEnumerator GenerateReplyRoutine(string userText, string imageBase64)
        {
            IsGenerating = true;
            OnStatusChanged?.Invoke("思考中…");
            driver?.SetExpression("curious");

            string apiKey = PlayerPrefs.GetString(PrefApiKey, string.Empty).Trim();
            string baseUrl = PlayerPrefs.GetString(PrefBaseUrl, DefaultBaseUrl).Trim();
            string model = PlayerPrefs.GetString(PrefModel, DefaultModel).Trim();

            if (!string.IsNullOrEmpty(apiKey) && !string.IsNullOrEmpty(baseUrl))
            {
                string reply = null;
                string err = null;
                yield return CallOpenAICompatible(baseUrl, model, apiKey, userText, imageBase64, r => reply = r, e => err = e);
                if (!string.IsNullOrEmpty(reply))
                {
                    ProcessAssistantOutput(reply, speakTts: true);
                    IsGenerating = false;
                    OnStatusChanged?.Invoke("在线 LLM 已响应");
                    if (memory.turnsSinceSummary >= 12)
                        StartCoroutine(SummarizeMemoryRoutine());
                    yield break;
                }
                Debug.LogWarning("[MiChat] LLM API fallback to local persona: " + err);
            }

            yield return new WaitForSecondsRealtime(0.32f);
            ProcessAssistantOutput(BuildOfflineAkariReply(userText), speakTts: true);
            IsGenerating = false;
            OnStatusChanged?.Invoke("本地人格待命中");
        }

        private IEnumerator SummarizeMemoryRoutine()
        {
            int epoch = memoryEpoch;
            int unsummarised = memory.turnsSinceSummary;   // more than the usual window when requests have been failing
            memory.turnsSinceSummary = 0;
            OnStatusChanged?.Invoke("正在整理长期记忆…");
            string apiKey = PlayerPrefs.GetString(PrefApiKey, string.Empty).Trim();
            string baseUrl = PlayerPrefs.GetString(PrefBaseUrl, DefaultBaseUrl).Trim();
            string model = PlayerPrefs.GetString(PrefModel, DefaultModel).Trim();

            if (!string.IsNullOrEmpty(apiKey) && !string.IsNullOrEmpty(baseUrl))
            {
                var prompt = new StringBuilder("请用两三句话总结以下对话中的关键事实、玩家偏好与运营进展：\n");
                if (!string.IsNullOrEmpty(memory.longTermSummary))
                    prompt.Append("旧摘要：").Append(memory.longTermSummary).Append('\n');
                int start = Mathf.Max(0, memory.turns.Count - Mathf.Max(16, unsummarised));
                for (int i = start; i < memory.turns.Count; i++)
                    prompt.Append(memory.turns[i].sender).Append("：").Append(memory.turns[i].text).Append('\n');

                string summary = null;
                yield return CallOpenAICompatible(baseUrl, model, apiKey, prompt.ToString(), null, r => summary = r, _ => { }, standalone: true);
                if (epoch != memoryEpoch) yield break;
                if (!string.IsNullOrEmpty(summary))
                {
                    memory.longTermSummary = TagRegex.Replace(summary, "").Trim();
                    SaveMemory();
                    OnHistoryUpdated?.Invoke();
                    OnStatusChanged?.Invoke("长期记忆已更新");
                    yield break;
                }
            }

            // Offline heuristic summary
            var sb = new StringBuilder();
            sb.Append($"第 {GameData.Day} 天（资金 {GameData.Money:F0} 元 / 信任度 {GameData.Trust:F0}%），累计交流 {memory.turns.Count} 轮。");
            int tail = Mathf.Max(0, memory.turns.Count - 3);
            for (int i = tail; i < memory.turns.Count; i++)
                if (memory.turns[i].role == "user") sb.Append(" 最近关注：").Append(memory.turns[i].text);
            memory.longTermSummary = sb.ToString();
            SaveMemory();
            OnHistoryUpdated?.Invoke();
            OnStatusChanged?.Invoke("本地记忆摘要已更新");
        }

        private IEnumerator CallOpenAICompatible(string url, string model, string apiKey, string latestUserPrompt, string imageBase64, Action<string> onSuccess, Action<string> onError, bool standalone = false)
        {
            // standalone: latestUserPrompt is the whole request (the memory summary), not a turn of the chat
            var sysPrompt = new StringBuilder();
            if (standalone) sysPrompt.Append("你是对话摘要助手。只输出摘要正文，不扮演角色，不加标签。");
            else
            {
            sysPrompt.Append("你是《铁路复兴》中的浅川灯里（17岁铁路信号与当番值班少女），在米聊与用户/观众实时互动。请在回复开头附带1~2个情绪或演出标签，如[happy][sad][angry][surprised][relaxed][shy][worried][excited][sweat][starry][sparkle][blush][question][exclaim][gloom]，语气自然有活力。");
            sysPrompt.Append($" 当前游戏状态：第{GameData.Day}天，资金{GameData.Money:F0}元，信任度{GameData.Trust:F0}%。");
            if (!string.IsNullOrEmpty(memory.longTermSummary))
                sysPrompt.Append(" 长期记忆摘要：").Append(memory.longTermSummary);
            }

            var sb = new StringBuilder();
            sb.Append("{\"model\":\"").Append(EscapeJson(model)).Append("\",\"temperature\":0.75,\"messages\":[");
            sb.Append("{\"role\":\"system\",\"content\":\"").Append(EscapeJson(sysPrompt.ToString())).Append("\"}");

            int end = standalone ? 0 : memory.turns.Count;
            // the picture goes out as the user turn, in place of the line that announced it
            if (end > 0 && !string.IsNullOrEmpty(imageBase64) && memory.turns[end - 1].role == "user") end--;
            for (int i = Mathf.Max(0, end - 10); i < end; i++)
            {
                var t = memory.turns[i];
                string role = t.role == "assistant" ? "assistant" : "user";
                string content = t.role == "danmaku" ? $"[弹幕 {t.sender}] {t.text}" : t.text;
                sb.Append(",{\"role\":\"").Append(role).Append("\",\"content\":\"").Append(EscapeJson(content)).Append("\"}");
            }

            if (!string.IsNullOrEmpty(imageBase64))
            {
                sb.Append(",{\"role\":\"user\",\"content\":[{\"type\":\"text\",\"text\":\"")
                  .Append(EscapeJson(latestUserPrompt))
                  .Append("\"},{\"type\":\"image_url\",\"image_url\":{\"url\":\"data:image/jpeg;base64,")
                  .Append(imageBase64).Append("\"}}]}");
            }
            else if (standalone)
                sb.Append(",{\"role\":\"user\",\"content\":\"").Append(EscapeJson(latestUserPrompt)).Append("\"}");
            sb.Append("]}");

            using var req = new UnityWebRequest(url, "POST");
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(sb.ToString()));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("Authorization", "Bearer " + apiKey);
            req.timeout = 22;

            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                onError?.Invoke(req.error);
                yield break;
            }

            string parsed = ExtractFirstChoiceContent(req.downloadHandler.text);
            if (string.IsNullOrEmpty(parsed)) onError?.Invoke("Empty choice content");
            else onSuccess?.Invoke(parsed);
        }

        private void ProcessAssistantOutput(string taggedText, bool speakTts)
        {
            string expr = "normal";
            driver?.ClearOverlays();

            foreach (Match m in TagRegex.Matches(taggedText))
            {
                string tag = m.Groups[1].Value.ToLowerInvariant();
                switch (tag)
                {
                    case "happy":
                    case "smile":
                    case "excited":
                    case "sad":
                    case "angry":
                    case "worried":
                    case "curious":
                    case "shy":
                    case "sleepy":
                        expr = tag;
                        break;
                    case "surprised": expr = "surprise"; break;
                    case "relaxed": expr = "gentle"; break;
                    case "sparkle": driver?.SetOverlay("sparkle_aura", true); break;
                    case "blush": driver?.SetOverlay("blush_heavy", true); break;
                    case "shock": driver?.SetOverlay("shock_lines", true); break;
                    case "sweat":
                    case "tears":
                    case "starry":
                    case "gloom":
                    case "anger":
                    case "question":
                    case "exclaim":
                    case "crying":
                        driver?.SetOverlay(tag, true);
                        break;
                }
            }

            string clean = TagRegex.Replace(taggedText, "").Trim();
            if (string.IsNullOrEmpty(clean)) clean = taggedText;

            driver?.SetExpression(expr);
            LatestSubtitle = clean;
            OnSubtitleChanged?.Invoke(clean);
            AppendTurn("assistant", "浅川灯里", clean, expr);

            if (speakTts && PlayerPrefs.GetInt(PrefTtsEnabled, 0) == 1)
            {
                string ttsKey = PlayerPrefs.GetString(PrefTtsApiKey, "").Trim();
                if (string.IsNullOrEmpty(ttsKey)) ttsKey = PlayerPrefs.GetString(PrefApiKey, "").Trim();
                string ttsUrl = PlayerPrefs.GetString(PrefTtsUrl, DefaultTtsUrl).Trim();
                if (!string.IsNullOrEmpty(ttsKey) && !string.IsNullOrEmpty(ttsUrl))
                {
                    StartCoroutine(SpeakViaTtsRoutine(clean, ttsUrl, ttsKey));
                    return;
                }
            }

            speakRemaining = Mathf.Clamp(clean.Length * 0.085f, 0.8f, 4.5f);
        }

        private IEnumerator SpeakViaTtsRoutine(string text, string ttsUrl, string apiKey)
        {
            string voice = PlayerPrefs.GetString(PrefTtsVoice, DefaultTtsVoice).Trim();
            if (string.IsNullOrEmpty(voice)) voice = DefaultTtsVoice;
            string json = $"{{\"model\":\"tts-1\",\"input\":\"{EscapeJson(text)}\",\"voice\":\"{EscapeJson(voice)}\",\"response_format\":\"wav\"}}";

            using var req = new UnityWebRequest(ttsUrl, "POST");
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("Authorization", "Bearer " + apiKey);
            req.timeout = 20;

            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success && TryDecodePcm16Wav(req.downloadHandler.data, out var clip))
            {
                if (audioSource != null)
                {
                    if (audioSource.clip != null) Destroy(audioSource.clip);
                    audioSource.clip = clip;
                    audioSource.Play();
                    yield break;
                }
            }
            speakRemaining = Mathf.Clamp(text.Length * 0.085f, 0.8f, 4.5f);
        }

        // walks the chunks: others may stand before fmt and data, and a streamed file leaves the data length open (0xFFFFFFFF)
        private static bool TryDecodePcm16Wav(byte[] bytes, out AudioClip clip)
        {
            clip = null;
            if (bytes == null || bytes.Length < 44) return false;
            if (bytes[0] != 'R' || bytes[1] != 'I' || bytes[2] != 'F' || bytes[3] != 'F') return false;

            int channels = 0, sampleRate = 0, bitsPerSample = 0;
            long pos = 12;
            while (pos + 8 <= bytes.Length)
            {
                int at = (int)pos;
                string id = Encoding.ASCII.GetString(bytes, at, 4);
                long size = BitConverter.ToUInt32(bytes, at + 4);
                at += 8;
                long left = bytes.Length - at;
                if (id == "fmt " && size >= 16 && left >= 16)
                {
                    channels = BitConverter.ToInt16(bytes, at + 2);
                    sampleRate = BitConverter.ToInt32(bytes, at + 4);
                    bitsPerSample = BitConverter.ToInt16(bytes, at + 14);
                }
                else if (id == "data")
                {
                    if (bitsPerSample != 16 || channels <= 0 || sampleRate <= 0) return false;
                    int frames = (int)(Math.Min(size == 0 ? left : size, left) / (2 * channels));
                    if (frames <= 0) return false;
                    var samples = new float[frames * channels];
                    for (int i = 0; i < samples.Length; i++)
                        samples[i] = BitConverter.ToInt16(bytes, at + i * 2) / 32768f;
                    clip = AudioClip.Create("MiChatTTS", frames, channels, sampleRate, false);
                    clip.SetData(samples, 0);
                    return true;
                }
                pos = at + size + (size & 1);      // chunks are padded to an even length
            }
            return false;
        }

        private string BuildOfflineAkariReply(string userText)
        {
            string low = userText.ToLowerInvariant();
            if (low.Contains("钱") || low.Contains("资金") || low.Contains("运营") || low.Contains("报告"))
                return $"[happy][starry] 第 {GameData.Day} 天运营快报：当前资金 {GameData.Money:F0} 元，居民信任度 {GameData.Trust:F0}%！需要我帮你核对发车表吗？";
            if (low.Contains("累") || low.Contains("难") || low.Contains("焦虑"))
                return "[worried][sweat] 辛苦啦……先喝口热茶休息三分钟吧，信号值班的事交给我和大家一起扛！";
            if (low.Contains("你好") || low.Contains("早") || low.Contains("晚"))
                return "[happy][sparkle] 你好呀！浅川灯里今天也精神满满待命中～有什么想聊的吗？";
            if (low.Contains("害羞") || low.Contains("可爱") || low.Contains("喜欢"))
                return "[shy][blush] 突、突然说这种话我会不好意思的啦……！";
            if (low.Contains("?") || low.Contains("？") || low.Contains("什么") || low.Contains("怎么"))
                return "[curious][question] 嗯？这个问题很有意思呢，让我想想怎么结合线路日志回答你～";
            return "[happy] 收到！我已经记进米聊记忆本里啦，随时可以继续和我聊铁路或日常哦！";
        }

        private void AppendTurn(string role, string sender, string text, string expr)
        {
            memory.turns.Add(new ChatTurn
            {
                role = role,
                sender = sender,
                text = text,
                expression = expr,
                timestamp = DateTime.Now.ToString("HH:mm")
            });
            if (memory.turns.Count > 40)
                memory.turns.RemoveRange(0, memory.turns.Count - 40);
            memory.turnsSinceSummary++;
            SaveMemory();
            OnHistoryUpdated?.Invoke();
        }

        private void LoadMemory()
        {
            try
            {
                if (!File.Exists(memoryFilePath)) return;
                var loaded = JsonUtility.FromJson<MemoryStore>(File.ReadAllText(memoryFilePath, Encoding.UTF8));
                if (loaded != null)
                {
                    memory.longTermSummary = loaded.longTermSummary ?? "";
                    memory.turnsSinceSummary = loaded.turnsSinceSummary;
                    if (loaded.turns != null) memory.turns.AddRange(loaded.turns);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MiChat] Failed to load memory: " + ex.Message);
            }
        }

        private void SaveMemory()
        {
            try { File.WriteAllText(memoryFilePath, JsonUtility.ToJson(memory, true), Encoding.UTF8); }
            catch (Exception ex) { Debug.LogWarning("[MiChat] Failed to save memory: " + ex.Message); }
        }

        private static string EscapeJson(string s)
            => s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "");

        // the first "content" that holds a string (a refusal or a tool call leaves it null), with its escapes undone
        private static string ExtractFirstChoiceContent(string json)
        {
            var found = ContentRegex.Match(json);
            if (!found.Success) return null;
            var sb = new StringBuilder();
            for (int i = found.Index + found.Length; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '"') break;
                if (c != '\\' || i + 1 >= json.Length) { sb.Append(c); continue; }
                char n = json[++i];
                if (n == 'u' && i + 4 < json.Length && ushort.TryParse(json.Substring(i + 1, 4), System.Globalization.NumberStyles.HexNumber, null, out var code))
                {
                    sb.Append((char)code);
                    i += 4;
                }
                else sb.Append(n == 'n' ? '\n' : n == 'r' ? '\r' : n == 't' ? '\t' : n == 'b' ? '\b' : n == 'f' ? '\f' : n);
            }
            return sb.ToString();
        }
        private static readonly Regex ContentRegex = new Regex("\"content\"\\s*:\\s*\"");
    }
}
