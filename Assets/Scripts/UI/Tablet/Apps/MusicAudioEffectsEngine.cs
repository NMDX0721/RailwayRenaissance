using System;
using UnityEngine;

namespace RailwayRenaissance.UI.Tablet.Apps
{
    /// <summary>
    /// 随身听声音工程与调频滤镜引擎 (MusicAudioEffectsEngine)
    /// 借鉴 Folia audioEffects (wowBranch, noiseBranch) & automix (crossfadePlanner)
    /// 包含：智能平滑交叉淡入淡出 (Crossfade)、老式磁带抖晃 (Wow & Flutter)、
    /// 荒原电台调频质感拨钮、停站自熄睡眠定时器。
    /// </summary>
    public static class MusicAudioEffectsEngine
    {
        public enum RadioFilterMode
        {
            Clean = 0,      // 纯净现代高保真
            Locomotive = 1, // 工务机车电台 (轻度磁带抖晃 + 沿线沙风微粒)
            Pioneer = 2,    // 先民真空电台 (经典电子管微晃 + 暖调老收音机)
            VintageTubeFM = 3 // 电子管调频立体声
        }

        public enum SleepTimerOption
        {
            Off = 0,
            Min15 = 15,
            Min30 = 30,
            Min45 = 45,
            EndOfTrack = 999
        }

        // 当前滤镜与定时器状态
        /// <summary>Playback speed as a tape would do it: pitch changes with speed (no time stretching).</summary>
        public static float PlaybackSpeed = 1f;
        /// <summary>The smooth hand-over between two tracks. When off, a new track simply replaces the one that is playing.</summary>
        public static bool CrossfadeEnabled = true;
        public static void SetPlaybackSpeed(float speed)
        {
            PlaybackSpeed = Mathf.Clamp(speed, 0.25f, 3f);
            if (s_deckA != null) s_deckA.pitch = PlaybackSpeed;
            if (s_deckB != null) s_deckB.pitch = PlaybackSpeed;
        }
        public static RadioFilterMode CurrentFilterMode = RadioFilterMode.Locomotive; // 默认工务机车电台质感
        public static SleepTimerOption CurrentSleepOption = SleepTimerOption.Off;
        public static float RemainingSleepSeconds = 0f;
        public static bool IsSleepTimerActive = false;

        // 双通道平滑交叉淡化 (Deck A & Deck B Crossfade)
        private static AudioSource s_deckA;
        private static AudioSource s_deckB;

        /// <summary>Real bytes of the clips the two decks hold (a standby deck may hold the next track).</summary>
        public static long ClipBytes()
        {
            long total = 0;
            if (s_deckA != null && s_deckA.clip != null) total += MusicMemory.Bytes(s_deckA.clip);
            if (s_deckB != null && s_deckB.clip != null && s_deckB.clip != (s_deckA != null ? s_deckA.clip : null)) total += MusicMemory.Bytes(s_deckB.clip);
            return total;
        }
        private static bool s_isDeckAPrimary = true;
        private static bool s_isCrossfading = false;
        private static bool s_paused;
        private static float s_crossfadeTimer = 0f;
        private static float s_crossfadeDuration = 0.4f; // 等功率交叉过渡；手动切歌不应长时间叠音
        // 手动切歌：旧曲快速淡出，新曲就绪后短淡入，避免“旧歌还在响、新歌才切”
        private static bool s_quickFading;
        private static float s_quickFadeTimer;
        private const float QuickFadeDuration = 0.18f;
        private static float s_fadeInTimer = 1f;
        private const float FadeInDuration = 0.25f;

        // ---- Tone: each listening mode is a real signal chain (band limit, drive, optional chorus, a noise bed, pitch wobble) ----
        struct Tone
        {
            public float highPass, lowPass, drive;      // Hz, Hz, 0..1 (Unity distortion level)
            public float chorusWet;                     // 0 = no chorus
            public float noiseLevel, noiseLowPass;      // noise bed volume (of the user volume) and its colour
            public float wowDepth, wowRate, flutterDepth, flutterRate;   // pitch wobble (fractions) and rates (Hz)
        }
        static Tone ToneFor(RadioFilterMode mode)
        {
            switch (mode)
            {
                case RadioFilterMode.Locomotive:   // work-train radio: narrow, a little gritty, wind and a tape that walks
                    return new Tone { highPass = 180f, lowPass = 6800f, drive = .10f, noiseLevel = .030f, noiseLowPass = 700f, wowDepth = .009f, wowRate = .6f, flutterDepth = .0025f, flutterRate = 7f };
                case RadioFilterMode.Pioneer:      // old tube radio: very narrow and warm, driven, hiss, slow heavy wow
                    return new Tone { highPass = 130f, lowPass = 4200f, drive = .24f, noiseLevel = .040f, noiseLowPass = 9000f, wowDepth = .012f, wowRate = .4f, flutterDepth = .0015f, flutterRate = 5f };
                case RadioFilterMode.VintageTubeFM: // tube FM stereo: wide and warm, soft drive, slow chorus, hardly any noise or wobble
                    return new Tone { highPass = 50f, lowPass = 14000f, drive = .08f, chorusWet = .35f, noiseLevel = .008f, noiseLowPass = 3000f };
                default:                            // clean
                    return new Tone { highPass = 10f, lowPass = 22000f };
            }
        }
        static AudioSource s_noise; static AudioLowPassFilter s_noiseLow;
        static AudioClip s_noiseClip;

        static void EnsureNoise()
        {
            if (s_noise != null) return;
            var go = new GameObject("TabletMusic_Noise");
            UnityEngine.Object.DontDestroyOnLoad(go);
            s_noise = go.AddComponent<AudioSource>(); s_noise.loop = true; s_noise.playOnAwake = false; s_noise.spatialBlend = 0f;
            s_noiseLow = go.AddComponent<AudioLowPassFilter>();
            if (s_noiseClip == null)
            {
                int length = 44100 * 4; var data = new float[length]; var random = new System.Random(20261101);
                for (int i = 0; i < length; i++) data[i] = (float)(random.NextDouble() * 2.0 - 1.0);
                s_noiseClip = AudioClip.Create("TabletMusic_NoiseBed", length, 1, 44100, false); s_noiseClip.SetData(data, 0);
            }
            s_noise.clip = s_noiseClip;
        }

        // Unity objects are never really null when missing, so "??" cannot be used with GetComponent.
        static T Part<T>(GameObject go) where T : Component { var found = go.GetComponent<T>(); return found != null ? found : go.AddComponent<T>(); }

        static void ApplyToneChain(AudioSource deck, Tone tone)
        {
            if (deck == null) return;
            var go = deck.gameObject;
            var high = Part<AudioHighPassFilter>(go);
            var low = Part<AudioLowPassFilter>(go);
            var drive = Part<AudioDistortionFilter>(go);
            var chorus = Part<AudioChorusFilter>(go);
            high.enabled = tone.highPass > 20f; high.cutoffFrequency = tone.highPass; high.highpassResonanceQ = 1f;
            low.enabled = tone.lowPass < 20000f; low.cutoffFrequency = tone.lowPass; low.lowpassResonanceQ = 1f;
            drive.enabled = tone.drive > 0.001f; drive.distortionLevel = tone.drive;
            chorus.enabled = tone.chorusWet > 0.001f;
            if (chorus.enabled) { chorus.dryMix = .85f; chorus.wetMix1 = tone.chorusWet; chorus.wetMix2 = tone.chorusWet * .6f; chorus.wetMix3 = 0f; chorus.delay = 28f; chorus.rate = .6f; chorus.depth = .12f; }
        }

        /// <summary>Pushes the equalizer and replay gain settings to both decks (and to the clips that are playing).</summary>
        public static void RefreshEq() { MusicEqualizer.Prepare(s_deckA, s_deckA != null ? s_deckA.clip : null); MusicEqualizer.Prepare(s_deckB, s_deckB != null ? s_deckB.clip : null); }

        /// <summary>Applies the current mode now (the review uses this; playback applies it every frame).</summary>
        public static void RefreshTone(float userVolume) => UpdateTone(userVolume);

        /// <summary>The chain on both decks plus the noise bed, for the current mode.</summary>
        static void UpdateTone(float userVolume)
        {
            var tone = ToneFor(CurrentFilterMode);
            ApplyToneChain(s_deckA, tone); ApplyToneChain(s_deckB, tone);
            EnsureNoise();
            bool wanted = tone.noiseLevel > 0f && IsPlaying() && !s_paused;
            if (wanted)
            {
                s_noiseLow.cutoffFrequency = tone.noiseLowPass; s_noise.volume = userVolume * tone.noiseLevel;
                if (!s_noise.isPlaying) s_noise.Play();
            }
            else if (s_noise.isPlaying) s_noise.Stop();
        }

        // Wow & Flutter (磁带抖晃物理微扰算法，模拟老旧机车磁带走带颠簸)
        private static float s_wowTimer = 0f;
        private static float s_flutterTimer = 0f;

        // 睡眠淡出
        private static bool s_isFadingToSleep = false;
        private static float s_sleepFadeTimer = 0f;

        /// <summary>
        /// 初始化或获取双通道 AudioSource
        /// </summary>
        public static void EnsureDecks(AudioSource existingSource)
        {
            if (s_deckA == null)
            {
                if (existingSource != null)
                {
                    s_deckA = existingSource;
                    s_deckA.name = "TabletMusic_DeckA";
                }
                else
                {
                    var goA = new GameObject("TabletMusic_DeckA");
                    UnityEngine.Object.DontDestroyOnLoad(goA);
                    s_deckA = goA.AddComponent<AudioSource>();
                }
            }

            if (s_deckB == null)
            {
                var goB = new GameObject("TabletMusic_DeckB");
                UnityEngine.Object.DontDestroyOnLoad(goB);
                s_deckB = goB.AddComponent<AudioSource>();
            }
        }

        public static AudioSource GetActiveDeck()
        {
            return s_isDeckAPrimary ? s_deckA : s_deckB;
        }

        public static AudioSource GetStandbyDeck()
        {
            return s_isDeckAPrimary ? s_deckB : s_deckA;
        }

        /// <summary>
        /// 启动平滑交叉淡化切歌 (Equal-Power Crossfade)
        /// </summary>
        /// <summary>手动切歌开始：让正在响的旧曲快速淡出并停下。</summary>
        public static void BeginQuickSwitch()
        {
            if (!IsPlaying()) return;
            if (s_paused) { Stop(); return; }
            s_isCrossfading = false; s_quickFading = true; s_quickFadeTimer = 0f;
        }

        public static void PlayWithCrossfade(AudioClip newClip, float baseVolume, Action onComplete = null)
        {
            if (newClip == null) return;
            if (s_quickFading) { Stop(); s_quickFading = false; }
            s_paused = false;
            s_isCrossfading = false;

            var activeDeck = GetActiveDeck();
            var nextDeck = GetStandbyDeck();
            if (!CrossfadeEnabled && activeDeck != null && activeDeck.isPlaying) activeDeck.Stop();

            if (activeDeck == null || nextDeck == null || !activeDeck.isPlaying)
            {
                if (nextDeck != null) nextDeck.Stop();
                // 无在播曲目时直接单轨起播
                if (activeDeck != null)
                {
                    activeDeck.clip = newClip; MusicEqualizer.Prepare(activeDeck, newClip);
                    activeDeck.volume = 0f; s_fadeInTimer = 0f;
                    activeDeck.pitch = PlaybackSpeed;
                    activeDeck.Play();
                }
                return;
            }

            // 启动平滑交替淡化
            nextDeck.Stop();
            nextDeck.clip = newClip; MusicEqualizer.Prepare(nextDeck, newClip);
            nextDeck.time = 0f;
            nextDeck.volume = 0f;
            nextDeck.pitch = PlaybackSpeed;
            nextDeck.Play();

            s_isDeckAPrimary = !s_isDeckAPrimary;
            s_isCrossfading = true;
            s_crossfadeTimer = 0f;
        }

        internal static AudioSource PlayWithCrossfadeAndGetTarget(AudioClip newClip, float baseVolume)
        {
            EnsureDecks(null);
            AudioSource targetDeck = GetActiveDeck();
            if (targetDeck != null && targetDeck.isPlaying)
            {
                targetDeck = GetStandbyDeck();
            }

            PlayWithCrossfade(newClip, baseVolume);
            return targetDeck;
        }

        /// <summary>
        /// 每帧更新音频效果、磁带抖晃微扰与睡眠定时器
        /// </summary>
        public static void Update(float deltaTime, float userVolume, Action onSleepFired)
        {
            if (s_paused) return;
            var activeDeck = GetActiveDeck();
            var standbyDeck = GetStandbyDeck();

            // 1. 处理 Crossfade 交叉渐变
            if (s_quickFading)
            {
                s_quickFadeTimer += deltaTime;
                float gain = 1f - Mathf.Clamp01(s_quickFadeTimer / QuickFadeDuration);
                if (activeDeck != null) activeDeck.volume = userVolume * gain;
                if (standbyDeck != null && standbyDeck.isPlaying) standbyDeck.volume = userVolume * gain;
                if (s_quickFadeTimer >= QuickFadeDuration) { Stop(); s_quickFading = false; }
            }
            else if (s_isCrossfading && activeDeck != null && standbyDeck != null)
            {
                s_crossfadeTimer += deltaTime;
                float progress = Mathf.Clamp01(s_crossfadeTimer / s_crossfadeDuration);

                // 等功率交叉淡化曲线 (Equal Power: cos & sin)
                float outVol = Mathf.Cos(progress * Mathf.PI * 0.5f) * userVolume;
                float inVol = Mathf.Sin(progress * Mathf.PI * 0.5f) * userVolume;

                standbyDeck.volume = outVol;
                activeDeck.volume = inVol;

                if (progress >= 1.0f)
                {
                    standbyDeck.Stop();
                    standbyDeck.volume = 0f;
                    s_isCrossfading = false;
                }
            }
            else if (activeDeck != null && !s_isFadingToSleep)
            {
                float fadeIn = 1f;
                if (s_fadeInTimer < FadeInDuration) { s_fadeInTimer += deltaTime; fadeIn = Mathf.Clamp01(s_fadeInTimer / FadeInDuration); }
                activeDeck.volume = userVolume * fadeIn;
            }

            // 2. 处理 Wow & Flutter 物理抖晃音调微变 (基于 Folia wowBranch 参数)
            if (activeDeck != null && activeDeck.isPlaying)
            {
                var tone = ToneFor(CurrentFilterMode);
                if (tone.wowDepth > 0f)
                {
                    // Slow walk (wow) plus a fast gear flutter, deep enough (about 10 to 20 cents) to be heard as a tape that is not quite steady.
                    s_wowTimer += deltaTime * tone.wowRate * Mathf.PI * 2f;
                    s_flutterTimer += deltaTime * tone.flutterRate * Mathf.PI * 2f;
                    float wobble = Mathf.Sin(s_wowTimer) * tone.wowDepth + Mathf.Sin(s_flutterTimer) * tone.flutterDepth;
                    activeDeck.pitch = Mathf.Clamp(1.0f + wobble, 0.97f, 1.03f) * PlaybackSpeed;
                }
                else
                {
                    activeDeck.pitch = PlaybackSpeed;
                }
            }

            UpdateTone(userVolume);

            // 3. 处理睡眠定时器 (Sleep Timer)
            if (IsSleepTimerActive && RemainingSleepSeconds > 0f)
            {
                RemainingSleepSeconds -= deltaTime;
                if (RemainingSleepSeconds <= 3.0f && !s_isFadingToSleep)
                {
                    s_isFadingToSleep = true;
                    s_sleepFadeTimer = 0f;
                }

                if (s_isFadingToSleep && activeDeck != null)
                {
                    s_sleepFadeTimer += deltaTime;
                    float fadeRatio = Mathf.Clamp01(1f - (s_sleepFadeTimer / 3.0f));
                    activeDeck.volume = userVolume * fadeRatio;
                }

                if (RemainingSleepSeconds <= 0f)
                {
                    RemainingSleepSeconds = 0f;
                    IsSleepTimerActive = false;
                    s_isFadingToSleep = false;
                    if (activeDeck != null)
                    {
                        Pause();
                    }
                    onSleepFired?.Invoke();
                }
            }
        }

        /// <summary>
        /// 设定睡眠定时器
        /// </summary>
        public static void SetSleepTimer(SleepTimerOption option, float currentTrackRemaining = 0f)
        {
            CurrentSleepOption = option;
            s_isFadingToSleep = false;
            if (option == SleepTimerOption.Off)
            {
                IsSleepTimerActive = false;
                RemainingSleepSeconds = 0f;
            }
            else if (option == SleepTimerOption.EndOfTrack)
            {
                IsSleepTimerActive = true;
                RemainingSleepSeconds = Mathf.Max(5f, currentTrackRemaining);
            }
            else
            {
                IsSleepTimerActive = true;
                RemainingSleepSeconds = (int)option * 60f;
            }
        }

        /// <summary>A sleep timer of any length the player typed, from 1 minute to 10 hours.</summary>
        public static void SetSleepMinutes(int minutes)
        {
            minutes = Mathf.Clamp(minutes, 1, MaxSleepMinutes);
            CurrentSleepOption = (SleepTimerOption)minutes;
            s_isFadingToSleep = false;
            IsSleepTimerActive = true;
            RemainingSleepSeconds = minutes * 60f;
        }
        public const int MaxSleepMinutes = 600;

        public static string FormatSleepTimeRemaining()
        {
            if (!IsSleepTimerActive || RemainingSleepSeconds <= 0f) return "关";
            int m = (int)(RemainingSleepSeconds / 60f);
            int s = (int)(RemainingSleepSeconds % 60f);
            return $"{m:D2}:{s:D2}";
        }

        public static bool IsPlaying()
        {
            var a = GetActiveDeck();
            var b = GetStandbyDeck();
            return (a != null && a.isPlaying) || (b != null && b.isPlaying);
        }

        public static void Pause()
        {
            s_paused = true;
            if (s_noise != null && s_noise.isPlaying) s_noise.Pause();
            if (s_deckA != null && s_deckA.isPlaying) s_deckA.Pause();
            if (s_deckB != null && s_deckB.isPlaying) s_deckB.Pause();
        }

        public static void UnPause()
        {
            s_paused = false;
            var active = GetActiveDeck();
            if (active != null) active.UnPause();
            if (s_isCrossfading)
            {
                var standby = GetStandbyDeck();
                if (standby != null) standby.UnPause();
            }
        }

        public static void Stop()
        {
            s_isCrossfading = false;
            if (s_noise != null) s_noise.Stop();
            if (s_deckA != null) { s_deckA.Stop(); s_deckA.clip = null; }
            if (s_deckB != null) { s_deckB.Stop(); s_deckB.clip = null; }
        }
    }
}
