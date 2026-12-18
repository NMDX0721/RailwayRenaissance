using System.Collections.Generic;
using UnityEngine;
using RailwayRenaissance.UI.Tablet.Apps;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 雾峰 3D 走廊背景音乐控制器：
    /// 1) 依据时间（晨昼/粉暮/夜巡）、五鼠尺度与行车状态自动切换对应曲目，带防抖迟滞与最小驻留；
    /// 2) 等功率（Equal-Power Cosine/Sine）双 AudioSource 平滑交叉淡入淡出（3.2s 常态 / 2.2s 手动跳时 / 1.8s 初入场）；
    /// 3) 记忆每首曲目的播放进度并在回切时从 -1.5s 处续播；未落盘曲目按优先级链平滑回退；
    /// 4) 自动解锁档案音乐条目、跟随 GameData 音量，并在平板音乐播放器播放时自动静音让位。
    /// </summary>
    public sealed class CorridorBgmController : MonoBehaviour
    {
        const string FallbackTrack = "wf_station_morning";
        const float BaseVolume = 0.42f;
        const float DefaultCrossfadeSeconds = 3.2f;
        const float ManualJumpCrossfadeSeconds = 2.2f;
        const float InitialFadeInSeconds = 1.8f;
        const float MinSwitchHoldSeconds = 6.0f;
        const float DefaultDwellSeconds = 2.5f;
        const float StopExitDwellSeconds = 5.0f;
        const float WalkExitDwellSeconds = 1.5f;
        const float DuckFadeRate = 2.5f;

        WufengCorridorTrainBridge bridge;
        RailwayCorridorAlignment alignment;
        bool zoneAnchorsBuilt;
        Vector3 chashanPos;
        Vector3[] gullyAnchors;
        AudioSource sourceA;
        AudioSource sourceB;
        bool activeIsA = true;
        float crossfadeT = 1f;
        float currentFadeDuration = InitialFadeInSeconds;
        float duckFactor = 1f;
        string currentTrackId;
        string pendingTrackId;
        float pendingSinceTime;
        float lastSwitchTime = -100f;
        float lastSampledHour = -1f;
        float nextCheckTime;
        static bool alertOverrideActive;

        public static void SetAlertActive(bool active) => alertOverrideActive = active;

        readonly Dictionary<string, AudioClip> clipCache = new();
        readonly Dictionary<string, float> trackPositions = new();

        void Awake()
        {
            bridge = GetComponent<WufengCorridorTrainBridge>();
            sourceA = CreateChannel("CorridorBGM_A");
            sourceB = CreateChannel("CorridorBGM_B");
        }

        void OnDestroy() => alertOverrideActive = false;

        void Start()
        {
            var atmos = bridge != null ? bridge.Atmosphere : CorridorAtmosphereController.Current;
            if (atmos != null) lastSampledHour = atmos.Hour;
            EvaluateTransition(immediateJump: true, isInitial: true);
        }

        void Update()
        {
            if (Time.unscaledTime >= nextCheckTime)
            {
                nextCheckTime = Time.unscaledTime + 0.25f;
                var atmos = bridge != null ? bridge.Atmosphere : CorridorAtmosphereController.Current;
                bool manualHourJump = false;
                if (atmos != null)
                {
                    if (lastSampledHour >= 0f && Mathf.Abs(atmos.Hour - lastSampledHour) > 0.5f)
                        manualHourJump = true;
                    lastSampledHour = atmos.Hour;
                }
                EvaluateTransition(immediateJump: manualHourJump, isInitial: false);
            }

            float targetDuck = TabletMusicAppUI.tabletIsPlaying || VNManager.WorldReadingActive ? 0f : 1f;
            duckFactor = Mathf.MoveTowards(duckFactor, targetDuck, Time.unscaledDeltaTime * DuckFadeRate);

            if (crossfadeT < 1f)
            {
                float dur = Mathf.Max(0.1f, currentFadeDuration);
                crossfadeT = Mathf.MoveTowards(crossfadeT, 1f, Time.unscaledDeltaTime / dur);
            }

            ApplyVolumes();
        }

        AudioSource CreateChannel(string childName)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 0f;
            return src;
        }

        void EvaluateTransition(bool immediateJump, bool isInitial)
        {
            AudioClip clip = ResolveDesiredClip(out string resolvedId);
            if (clip == null) return;

            if (resolvedId == currentTrackId)
            {
                pendingTrackId = null;
                return;
            }

            if (isInitial || immediateJump)
            {
                pendingTrackId = null;
                float fadeSec = isInitial ? InitialFadeInSeconds : ManualJumpCrossfadeSeconds;
                StartCrossfade(resolvedId, clip, fadeSec, isInitial);
                return;
            }

            float now = Time.unscaledTime;
            if (now - lastSwitchTime < MinSwitchHoldSeconds)
                return;

            if (pendingTrackId != resolvedId)
            {
                pendingTrackId = resolvedId;
                pendingSinceTime = now;
                return;
            }

            float requiredDwell = ComputeRequiredDwell(currentTrackId, resolvedId);
            if (now - pendingSinceTime >= requiredDwell)
            {
                pendingTrackId = null;
                StartCrossfade(resolvedId, clip, DefaultCrossfadeSeconds, isInitial: false);
            }
        }

        float ComputeRequiredDwell(string fromId, string toId)
        {
            if (fromId == "wf_corridor_cruise" && toId != "wf_corridor_cruise")
            {
                if (bridge != null && bridge.IsWorldWalking)
                    return WalkExitDwellSeconds;
                return StopExitDwellSeconds;
            }
            return DefaultDwellSeconds;
        }

        AudioClip ResolveDesiredClip(out string resolvedId)
        {
            // 0. 欠超高超速 / 沙能渗透险情告警最高优先级
            if (alertOverrideActive)
            {
                AudioClip alertClip = TryLoadCached("wf_sand_alert");
                if (alertClip != null)
                {
                    resolvedId = "wf_sand_alert";
                    return alertClip;
                }
            }

            // 1. 五鼠 0.20 m 尺度优先
            if (bridge != null && bridge.IsMouseScale)
            {
                AudioClip mouseClip = TryLoadCached("wf_mouse_scale");
                if (mouseClip != null)
                {
                    resolvedId = "wf_mouse_scale";
                    return mouseClip;
                }
            }

            // 2. 天时判定（夜巡 / 粉暮暖灯）
            var atmos = bridge != null ? bridge.Atmosphere : CorridorAtmosphereController.Current;
            if (atmos != null)
            {
                float h = atmos.Hour;
                if (h >= 20.0f || h < 5.5f)
                {
                    AudioClip nightClip = TryLoadCached("wf_night_depot") ?? TryLoadCached("wf_dusk_sakura");
                    if (nightClip != null)
                    {
                        resolvedId = TryLoadCached("wf_night_depot") != null ? "wf_night_depot" : "wf_dusk_sakura";
                        return nightClip;
                    }
                }
                else if ((h >= 16.5f && h < 20.0f) || (atmos.NightLampFactor >= 0.15f && h >= 16.0f && h < 20.5f))
                {
                    AudioClip duskClip = TryLoadCached("wf_dusk_sakura");
                    if (duskClip != null)
                    {
                        resolvedId = "wf_dusk_sakura";
                        return duskClip;
                    }
                }
            }

            // 3. 驾驶巡航迟滞判定（上车且车速 >= 2.5 m/s 进入；退出时若仍在车内且速度 > 0.4 m/s 则保持巡航曲）
            if (bridge != null && !bridge.IsWorldWalking)
            {
                bool alreadyCruising = currentTrackId == "wf_corridor_cruise";
                float speed = bridge.CurrentSpeedMps;
                if (speed >= 2.5f || (alreadyCruising && speed > 0.4f))
                {
                    AudioClip cruiseClip = TryLoadCached("wf_corridor_cruise");
                    if (cruiseClip != null)
                    {
                        resolvedId = "wf_corridor_cruise";
                        return cruiseClip;
                    }
                }
            }

            // 3b. 茶山站区段 (K8+000) & 3c. 溪谷涵洞巡线区段 (K2+100 / K3+500 / K5+200)
            if (EnsureZoneAnchors())
            {
                Vector3 listenerPos = GetListenerPosition();
                float chashanRadius = currentTrackId == "wf_chashan_terrace" ? 420f : 350f;
                if (XZDistanceSqr(listenerPos, chashanPos) <= chashanRadius * chashanRadius)
                {
                    AudioClip chashanClip = TryLoadCached("wf_chashan_terrace");
                    if (chashanClip != null)
                    {
                        resolvedId = "wf_chashan_terrace";
                        return chashanClip;
                    }
                }

                if (bridge != null && bridge.IsWorldWalking && gullyAnchors != null)
                {
                    float gullyRadius = currentTrackId == "wf_gully_patrol" ? 340f : 280f;
                    float gullyRadiusSqr = gullyRadius * gullyRadius;
                    for (int i = 0; i < gullyAnchors.Length; i++)
                    {
                        if (XZDistanceSqr(listenerPos, gullyAnchors[i]) <= gullyRadiusSqr)
                        {
                            AudioClip gullyClip = TryLoadCached("wf_gully_patrol");
                            if (gullyClip != null)
                            {
                                resolvedId = "wf_gully_patrol";
                                return gullyClip;
                            }
                            break;
                        }
                    }
                }
            }

            // 4. 默认/兜底：雾峰晨露
            AudioClip fallback = TryLoadCached(FallbackTrack);
            resolvedId = fallback != null ? FallbackTrack : null;
            return fallback;
        }

        void StartCrossfade(string targetId, AudioClip clip, float fadeDuration, bool isInitial)
        {
            AudioSource outgoing = activeIsA ? sourceA : sourceB;
            AudioSource incoming = activeIsA ? sourceB : sourceA;

            if (!string.IsNullOrEmpty(currentTrackId) && outgoing != null && outgoing.isPlaying)
                trackPositions[currentTrackId] = outgoing.time;

            activeIsA = !activeIsA;
            currentTrackId = targetId;
            currentFadeDuration = fadeDuration;
            lastSwitchTime = Time.unscaledTime;

            float resumeTime = 0f;
            if (trackPositions.TryGetValue(targetId, out float saved) && clip.length > 12f && saved < clip.length - 10f)
                resumeTime = Mathf.Max(0f, saved - 1.5f);

            incoming.clip = clip;
            incoming.time = resumeTime;
            incoming.volume = 0f;
            incoming.Play();

            crossfadeT = 0f;
            if (isInitial && outgoing != null)
                outgoing.Stop();

            StoryArchiveProgress.UnlockMusic(targetId);
            ApplyVolumes();
        }

        bool EnsureZoneAnchors()
        {
            if (zoneAnchorsBuilt) return true;
            if (alignment == null)
                alignment = FindAnyObjectByType<RailwayCorridorAlignment>();
            if (alignment == null) return false;

            alignment.EnsureBuilt();
            chashanPos = alignment.SampleAt(8000.0).Position;
            gullyAnchors = new[]
            {
                alignment.SampleAt(2100.0).Position,
                alignment.SampleAt(3500.0).Position,
                alignment.SampleAt(5200.0).Position
            };
            zoneAnchorsBuilt = true;
            return true;
        }

        Vector3 GetListenerPosition()
        {
            if (bridge != null && bridge.IsWorldWalking)
                return bridge.PlayerFeetPosition;
            return Camera.main != null ? Camera.main.transform.position : transform.position;
        }

        static float XZDistanceSqr(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        AudioClip TryLoadCached(string trackId)
        {
            if (string.IsNullOrEmpty(trackId)) return null;
            if (clipCache.TryGetValue(trackId, out AudioClip cached))
                return cached;

            AudioClip loaded = Resources.Load<AudioClip>("bgm/" + trackId);
            clipCache[trackId] = loaded; // 正负向同时缓存，避免未落盘曲目重复 Resources.Load
            return loaded;
        }

        void ApplyVolumes()
        {
            float master = BaseVolume * GameData.MasterVolume * GameData.BGMVolume * duckFactor;
            float angle = Mathf.Clamp01(crossfadeT) * 0.5f * Mathf.PI;
            float inGain = Mathf.Sin(angle);
            float outGain = Mathf.Cos(angle);

            AudioSource active = activeIsA ? sourceA : sourceB;
            AudioSource prev = activeIsA ? sourceB : sourceA;

            if (active != null)
                active.volume = master * inGain;

            if (prev != null)
            {
                if (prev.isPlaying)
                    prev.volume = master * outGain;
                if (crossfadeT >= 1f && prev.isPlaying)
                    prev.Stop();
            }
        }
    }
}
