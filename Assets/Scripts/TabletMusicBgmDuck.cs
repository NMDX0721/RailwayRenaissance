using UnityEngine;
using RailwayRenaissance.UI.Tablet.Apps;

/// <summary>
/// 标题/登录界面的常驻 BGM（名为 "BGM" 的对象）在随身听播放时让位，与 VNAudioManager、3D 走廊的 CorridorBgmController 一致。
/// 其他代码（GameData.ApplyVolume 等）仍直接写 AudioSource.volume；这里把外部写入的值当作基准音量，实际音量 = 基准 × 让位系数。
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
