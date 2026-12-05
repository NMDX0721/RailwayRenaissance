using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class VNAudioManager : MonoBehaviour
{
    public static VNAudioManager Instance { get; private set; }

    // 歌曲开始播放时触发（参数：歌曲名）
    public event System.Action<string> OnBGMStarted;

    private AudioSource bgmSource;
    private AudioSource sfxSource;
    private string currentBGM;
    private Coroutine bgmFadeCoroutine;
    private string targetBGM;      // the track being faded to, until it takes over from currentBGM
    private float bgmTargetVolume = 0.6f;
    private const float DefaultFadeDuration = 1.0f;
    // 缓存已加载的音频资源，避免高频播放时重复Resources.Load。
    // 短音效（sfx）常驻缓存；背景音乐（bgm）一首解压后可达几十 MB，只保留正在播放的这一首，换曲后其余的释放，
    // 否则连续玩几个章节后会常驻几百 MB 的废弃音频数据。
    private readonly Dictionary<string, AudioClip> clipCache = new Dictionary<string, AudioClip>();
    private bool unloadScheduled;

    // 随身听播放时背景音乐让位（与 3D 走廊的 CorridorBgmController 一致）：淡化与音量设置只改逻辑音量，实际音量 = 逻辑音量 × 让位系数。
    private float bgmLogicalVolume;
    private float duckFactor = 1f;
    private const float DuckFadeRate = 2.5f;
    private float BgmVolume
    {
        get => bgmLogicalVolume;
        set { bgmLogicalVolume = value; if (bgmSource != null) bgmSource.volume = value * duckFactor; }
    }

    private void Update()
    {
        if (bgmSource == null) return;
        float target = RailwayRenaissance.UI.Tablet.Apps.TabletMusicAppUI.tabletIsPlaying ? 0f : 1f;
        if (Mathf.Approximately(duckFactor, target)) return;
        duckFactor = Mathf.MoveTowards(duckFactor, target, Time.unscaledDeltaTime * DuckFadeRate);
        bgmSource.volume = bgmLogicalVolume * duckFactor;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        bgmSource = gameObject.AddComponent<AudioSource>();
        bgmSource.loop = true;
        BgmVolume = 0f;

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.loop = false;
    }

    private AudioClip LoadClip(string folder, string name)
    {
        string key = folder + "/" + name;
        if (!clipCache.TryGetValue(key, out var clip))
        {
            clip = Resources.Load<AudioClip>(key);
            if (clip != null) clipCache[key] = clip;
        }
        return clip;
    }

    /// <summary>换曲后释放背景音乐缓存：只留下 keepName 这一首（可为空）。不再被任何对象引用的音频由 UnloadUnusedAssets 回收；
    /// 随身听等仍在使用的同名资源因为还有引用，不会被误卸载。</summary>
    private void TrimBgmCache(string keepName)
    {
        string keepKey = string.IsNullOrEmpty(keepName) ? null : "bgm/" + keepName;
        List<string> drop = null;
        foreach (var pair in clipCache)
            if (pair.Key.StartsWith("bgm/") && pair.Key != keepKey) (drop ??= new List<string>()).Add(pair.Key);
        if (drop == null) return;
        foreach (string key in drop) clipCache.Remove(key);
        if (!unloadScheduled) StartCoroutine(UnloadUnusedAfterFrame());
    }

    private IEnumerator UnloadUnusedAfterFrame()
    {
        unloadScheduled = true;
        yield return null;   // 等 AudioSource 换上新曲目、旧曲目不再被引用
        yield return Resources.UnloadUnusedAssets();
        unloadScheduled = false;
    }

    public void PlayBGM(string name)
    {
        PlayBGM(name, DefaultFadeDuration, true);
    }

    public void PlayBGM(string name, float fadeDuration)
    {
        PlayBGM(name, fadeDuration, true);
    }

    /// <summary>最短驻留字数（≈1800字≈4分钟）：当前曲播满之前，顺序推进的换曲请求挂起而不打断。</summary>
    private const int BgmMinResidencyChars = 1800;
    private int charsSinceBgmStart;
    private string pendingBgm;

    /// <summary>人声曲（歌曲类）：只给高潮与章末（剧本侧约束）；进入时不受前一首纯音乐的最短驻留拦截，播放后受最短驻留与尾奏保护。</summary>
    private static readonly HashSet<string> VocalBgms = new HashSet<string>
    {
        "south_wind", "starlit_rails", "chollima_ride", "train_through_keys", "sleepers",
    };

    /// <summary>环境音/白噪音铺垫音轨：短过场切换离开时不阻塞后续主题配乐。</summary>
    private static readonly HashSet<string> AmbientBgms = new HashSet<string>
    {
        "ambient_nature", "train_ambient",
    };

    /// <summary>每显示一句台词上报字数，驱动最短驻留闸门；闸门放开后补播被挂起的换曲请求。</summary>
    public void ReportChars(int chars)
    {
        if (chars <= 0) return;
        charsSinceBgmStart += chars;
        if (pendingBgm != null && charsSinceBgmStart >= BgmMinResidencyChars)
        {
            var p = pendingBgm;
            pendingBgm = null;
            if (p != currentBGM) PlayBGM(p, DefaultFadeDuration, true);
        }
    }

    /// <summary>force=true：读档/书签跳转/剧本开场等越场上下文，无视驻留闸门直接换曲；
    /// force=false：顺序推进的场景换曲，受 1800 字最短驻留约束。</summary>
    public void PlayBGM(string name, float fadeDuration, bool force)
    {
        if (string.IsNullOrEmpty(name)) return;

        // 旧 BGM 名称 → 新文件名映射（兼容旧存档）
        name = MapBgmName(name);

        // 规则2 同曲继承：相邻场景同曲不重播，进度延续（若曾切到自然播完尾奏，恢复循环）
        if (targetBGM != null)
        {
            if (name == targetBGM) { pendingBgm = null; return; }      // already on its way: do not start the fade over
            if (name == currentBGM && bgmSource.isPlaying)             // back to what is still playing: call the change off
            {
                pendingBgm = null;
                if (bgmFadeCoroutine != null) { StopCoroutine(bgmFadeCoroutine); bgmFadeCoroutine = null; }
                targetBGM = null;
                bgmSource.loop = true;
                BgmVolume = bgmTargetVolume;
                OnBGMStarted?.Invoke(name);
                return;
            }
        }
        if (currentBGM == name && bgmSource.isPlaying)
        {
            pendingBgm = null;
            if (!bgmSource.loop)
            {
                if (bgmFadeCoroutine != null) { StopCoroutine(bgmFadeCoroutine); bgmFadeCoroutine = null; }
                bgmSource.loop = true;
                BgmVolume = bgmTargetVolume;
            }
            return;
        }

        var clip = LoadClip("bgm", name);
        if (clip == null)
        {
            Debug.LogWarning("[VN Audio] BGM not found: " + name);
            return;
        }

        // 规则1 最短驻留：当前曲未播满 1800 字 → 请求挂起，到点由 ReportChars 补播
        // 例外：从非人声曲切入人声主题歌、或从白噪音环境铺垫切出时，直接按场景节点切换
        bool allowGateBypass = (!IsCurrentVocalBgm && VocalBgms.Contains(name))
            || (!string.IsNullOrEmpty(currentBGM) && AmbientBgms.Contains(currentBGM));
        if (!force && !allowGateBypass && bgmSource.isPlaying && !string.IsNullOrEmpty(currentBGM)
            && charsSinceBgmStart < BgmMinResidencyChars)
        {
            pendingBgm = name;
            Debug.Log($"[VN Audio] BGM deferred ({charsSinceBgmStart}/{BgmMinResidencyChars} chars): {currentBGM} -> {name}");
            return;
        }

        pendingBgm = null;
        charsSinceBgmStart = 0;

        if (bgmFadeCoroutine != null)
            StopCoroutine(bgmFadeCoroutine);

        targetBGM = name;      // set first: with nothing to fade out the switch happens inside StartCoroutine
        bgmFadeCoroutine = StartCoroutine(CrossfadeBGM(clip, name, fadeDuration));
        OnBGMStarted?.Invoke(name);

        // 剧情遭遇即解锁：将曲目标记存入档案库（随身听与系统退出时统一批量持久化，杜绝切歌 I/O 卡顿）
        if (PlayerPrefs.GetInt("ArchiveMusic_" + name, 0) == 0)
        {
            PlayerPrefs.SetInt("ArchiveMusic_" + name, 1);
        }
    }

    /// <summary>当前是否人声曲（歌曲类）。</summary>
    public bool IsCurrentVocalBgm => currentBGM != null && VocalBgms.Contains(currentBGM);

    /// <summary>关闭循环并让当前 BGM 自然响完余下尾奏（如序章终曲 sleepers），播完后自动清理引用。</summary>
    public void LetCurrentBgmFinishNaturally()
    {
        pendingBgm = null;
        targetBGM = null;
        charsSinceBgmStart = 0;
        if (bgmFadeCoroutine != null)
        {
            StopCoroutine(bgmFadeCoroutine);
            bgmFadeCoroutine = null;
        }
        if (bgmSource == null || !bgmSource.isPlaying)
        {
            currentBGM = null;
            return;
        }
        BgmVolume = bgmTargetVolume;
        bgmSource.loop = false;
        bgmFadeCoroutine = StartCoroutine(WaitForBgmTailCoroutine());
    }

    private IEnumerator WaitForBgmTailCoroutine()
    {
        while (bgmSource != null && bgmSource.isPlaying)
            yield return null;
        if (bgmSource != null)
        {
            bgmSource.Stop();
            bgmSource.clip = null;
            BgmVolume = 0f;
            bgmSource.loop = true;
        }
        currentBGM = null;
        bgmFadeCoroutine = null;
        TrimBgmCache(null);
    }

    public void StopBGM()
    {
        StopBGM(DefaultFadeDuration);
    }

    /// <summary>旧 BGM 名称 → 新文件名映射（兼容旧存档）。</summary>
    private string MapBgmName(string name)
    {
        switch (name)
        {
            case "determination": return "embers";
            case "emotional":     return "night_cargo";
            case "travel":        return "cloud_rail";
            case "adventure":     return "cloud_rail";
            case "suspense":      return "borderline";
            case "fun":           return "wheels_joke";
            case "warm":          return "platform";
            case "morning":       return "first_light";
            case "peaceful":      return "first_light";
            default:              return name;
        }
    }

    public void StopBGM(float fadeDuration)
    {
        pendingBgm = null;
        targetBGM = null;
        charsSinceBgmStart = 0;
        if (bgmFadeCoroutine != null)
            StopCoroutine(bgmFadeCoroutine);

        if (bgmSource.isPlaying)
            bgmFadeCoroutine = StartCoroutine(FadeOutBGM(fadeDuration));
        else
            currentBGM = null;
    }

    private IEnumerator CrossfadeBGM(AudioClip newClip, string newName, float duration)
    {
        // Fade out current
        if (bgmSource.isPlaying && BgmVolume > 0.01f)
        {
            float elapsed = 0f;
            float startVol = BgmVolume;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                BgmVolume = Mathf.Lerp(startVol, 0f, elapsed / duration);
                yield return null;
            }
        }

        // Switch clip
        bgmSource.loop = true;
        bgmSource.clip = newClip;
        bgmSource.Play();
        currentBGM = newName;
        targetBGM = null;
        TrimBgmCache(newName);

        // Fade in new
        float elapsed2 = 0f;
        while (elapsed2 < duration)
        {
            elapsed2 += Time.deltaTime;
            BgmVolume = Mathf.Lerp(0f, bgmTargetVolume, elapsed2 / duration);
            yield return null;
        }
        BgmVolume = bgmTargetVolume;
        bgmFadeCoroutine = null;
    }

    private IEnumerator FadeOutBGM(float duration)
    {
        float elapsed = 0f;
        float startVol = BgmVolume;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            BgmVolume = Mathf.Lerp(startVol, 0f, elapsed / duration);
            yield return null;
        }
        bgmSource.Stop();
        bgmSource.clip = null;   // 不再持有已停止的曲目，缓存释放后才能真正回收
        BgmVolume = 0f;
        bgmSource.loop = true;
        currentBGM = null;
        bgmFadeCoroutine = null;
        TrimBgmCache(null);
    }

    public void PlaySFX(string name)
    {
        var clip = LoadClip("sfx", name);
        if (clip == null)
        {
            Debug.LogWarning("[VN Audio] SFX not found: " + name);
            return;
        }

        sfxSource.PlayOneShot(clip, GameData.SFXVolume * GameData.MasterVolume);
    }

    public void PlayTypewriterSFX()
    {
        var clip = LoadClip("sfx", "button_click");
        if (clip == null) return;
        sfxSource.PlayOneShot(clip, GameData.TypewriterVolume * GameData.MasterVolume);
    }

    public void ApplyVolumeSettings(float master, float bgm, float sfx)
    {
        bgmTargetVolume = 0.6f * master * bgm;
        if (bgmSource.isPlaying)
            BgmVolume = bgmTargetVolume;
        sfxSource.volume = 1f;
    }
}
