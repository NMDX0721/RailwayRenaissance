using UnityEngine;
using RailwayRenaissance.UI.Tablet.Apps;

/// <summary>
/// 标题/登录界面的常驻 BGM（名为 "BGM" 的对象）在随身听播放时让位，与 VNAudioManager、3D 走廊的 CorridorBgmController 一致。
/// 设音量请走 SetBaseVolume（GameData.ApplyVolume 已改用它）；直接写 AudioSource.volume 的旧代码仍按“外部写入即新基准”兜底，但让位到 0 时写 0 会漏掉，所以不能依赖兜底。实际音量 = 基准 × 让位系数。
/// </summary>
[DisallowMultipleComponent]
public sealed class TabletMusicBgmDuck : MonoBehaviour
{
    const float DuckFadeRate = 2.5f;
    AudioSource source;
    float baseVolume, applied = -1f, duck = 1f;

    public static void Attach(GameObject bgm)
    {
        if (bgm != null && bgm.GetComponent<TabletMusicBgmDuck>() == null) bgm.AddComponent<TabletMusicBgmDuck>();
    }

    /// <summary>Sets the BGM's own volume (before ducking). Use this instead of writing AudioSource.volume: a write to 0 while fully ducked looks like no change and would be missed.</summary>
    public static void SetBaseVolume(AudioSource src, float volume)
    {
        if (src == null) return;
        var duckComp = src.GetComponent<TabletMusicBgmDuck>();
        if (duckComp == null) { src.volume = volume; return; }
        duckComp.source = src;
        duckComp.baseVolume = volume;
        duckComp.applied = volume * duckComp.duck;
        src.volume = duckComp.applied;
    }

    void Awake() { source = GetComponent<AudioSource>(); if (source != null) baseVolume = source.volume; }

    void LateUpdate()
    {
        if (source == null) { source = GetComponent<AudioSource>(); if (source == null) return; baseVolume = source.volume; }
        // a volume someone else wrote since the last frame is the new base
        if (!Mathf.Approximately(source.volume, applied)) baseVolume = source.volume;
        duck = Mathf.MoveTowards(duck, TabletMusicAppUI.tabletIsPlaying ? 0f : 1f, Time.unscaledDeltaTime * DuckFadeRate);
        applied = baseVolume * duck;
        source.volume = applied;
    }
}
