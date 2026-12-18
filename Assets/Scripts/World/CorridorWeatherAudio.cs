using UnityEngine;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 轻量程序化天气与流体环境音效：雨声（室内低通闷响）、风啸、伞面听雨声、远雷、踩水与踏雪声。
    /// 全程实时波形合成，零静态音频文件，遵守 GameData 音量设置。
    /// </summary>
    public sealed class CorridorWeatherAudio : MonoBehaviour
    {
        public static CorridorWeatherAudio Current { get; private set; }

        AudioSource rainSrc, windSrc, umbrellaSrc, sfxSrc;
        AudioLowPassFilter rainLowPass;
        AudioClip noiseClip, thunderClip, splashClip, crunchClip;

        public static CorridorWeatherAudio EnsureInScene()
        {
            if (Current != null) return Current;
            var host = CorridorWeatherController.EnsureInScene();
            return host.GetComponent<CorridorWeatherAudio>() ?? host.gameObject.AddComponent<CorridorWeatherAudio>();
        }

        void OnEnable()
        {
            Current = this;
            CorridorWeatherController.OnThunder += PlayThunder;
            if (Application.isPlaying) BuildAudio();
        }

        void OnDisable()
        {
            CorridorWeatherController.OnThunder -= PlayThunder;
            if (Current == this) Current = null;
            if (noiseClip != null) Destroy(noiseClip);
            if (thunderClip != null) Destroy(thunderClip);
            if (splashClip != null) Destroy(splashClip);
            if (crunchClip != null) Destroy(crunchClip);
        }

        void BuildAudio()
        {
            if (rainSrc != null) return;
            noiseClip = MakeFilteredNoiseLoop(2.0f, 22050);
            thunderClip = MakeThunderClip(2.4f, 22050);
            splashClip = MakeBurstClip(0.22f, 22050, crunch: false);
            crunchClip = MakeBurstClip(0.18f, 22050, crunch: true);

            rainSrc = CreateLoopSource("WeatherRainAudio", noiseClip);
            rainLowPass = rainSrc.gameObject.AddComponent<AudioLowPassFilter>();
            rainLowPass.cutoffFrequency = 18000f;

            windSrc = CreateLoopSource("WeatherWindAudio", noiseClip);
            windSrc.pitch = 0.55f;

            umbrellaSrc = CreateLoopSource("UmbrellaRainAudio", noiseClip);
            umbrellaSrc.pitch = 1.45f;

            var sfxGo = new GameObject("WeatherStepAudio");
            sfxGo.transform.SetParent(transform, false);
            sfxSrc = sfxGo.AddComponent<AudioSource>();
            sfxSrc.spatialBlend = 0f;
            sfxSrc.playOnAwake = false;
        }

        AudioSource CreateLoopSource(string goName, AudioClip clip)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.spatialBlend = 0f;
            src.volume = 0f;
            src.Play();
            return src;
        }

        void Update()
        {
            if (!Application.isPlaying || rainSrc == null) return;
            float volScale = GameData.EffectsLevel;

            bool sheltered = CorridorWeatherState.CharacterSheltered;
            float rain = CorridorWeatherState.RainIntensity;
            float wind = CorridorWeatherState.WindStrength;
            bool umbrella = CorridorWeatherState.UmbrellaOpen;

            rainSrc.volume = Mathf.Lerp(rainSrc.volume, rain * (sheltered ? 0.24f : 0.42f) * volScale, Time.deltaTime * 4f);
            if (rainLowPass != null)
                rainLowPass.cutoffFrequency = Mathf.Lerp(rainLowPass.cutoffFrequency, sheltered ? 680f : 16000f, Time.deltaTime * 5f);

            windSrc.volume = Mathf.Lerp(windSrc.volume, wind * (sheltered ? 0.10f : 0.25f) * volScale, Time.deltaTime * 3f);
            umbrellaSrc.volume = Mathf.Lerp(umbrellaSrc.volume, (umbrella && !CorridorWeatherState.CharacterUnderCover ? rain * 0.28f : 0f) * volScale, Time.deltaTime * 6f);
        }

        void PlayThunder(float strength)
        {
            if (sfxSrc == null || thunderClip == null) return;
            float vol = Mathf.Clamp01(strength) * 0.55f * GameData.EffectsLevel;
            if (vol > 0.01f) sfxSrc.PlayOneShot(thunderClip, vol);
        }

        public void PlayFootstepFluid(bool water, bool snow, float speed)
        {
            if (sfxSrc == null) return;
            float vol = Mathf.Clamp(0.16f + speed * 0.08f, 0.14f, 0.48f) * GameData.EffectsLevel;
            if (water && splashClip != null) sfxSrc.PlayOneShot(splashClip, vol);
            else if (snow && crunchClip != null) sfxSrc.PlayOneShot(crunchClip, vol * 0.85f);
        }

        static AudioClip MakeFilteredNoiseLoop(float seconds, int rate)
        {
            int len = Mathf.RoundToInt(seconds * rate);
            var data = new float[len];
            var rng = new System.Random(20261214);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.82f + w * 0.18f;
                data[i] = lp * 0.65f;
            }
            var clip = AudioClip.Create("WF_WeatherNoise", len, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip MakeThunderClip(float seconds, int rate)
        {
            int len = Mathf.RoundToInt(seconds * rate);
            var data = new float[len];
            var rng = new System.Random(198704);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float env = Mathf.SmoothStep(0f, 1f, t / 0.06f) * Mathf.Exp(-t * 2.2f);
                float rumble = Mathf.Sin(t * 95f) * 0.35f + (float)(rng.NextDouble() * 2.0 - 1.0) * 0.65f;
                lp = lp * 0.94f + rumble * 0.06f;
                data[i] = lp * env * 1.4f;
            }
            var clip = AudioClip.Create("WF_Thunder", len, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip MakeBurstClip(float seconds, int rate, bool crunch)
        {
            int len = Mathf.RoundToInt(seconds * rate);
            var data = new float[len];
            var rng = new System.Random(crunch ? 901 : 307);
            float prev = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)len;
                float env = Mathf.Exp(-t * (crunch ? 14f : 11f));
                float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                float sample = crunch ? (w - prev) * 0.65f : (prev * 0.6f + w * 0.4f);
                prev = w;
                data[i] = Mathf.Clamp(sample * env * 0.8f, -1f, 1f);
            }
            var clip = AudioClip.Create(crunch ? "WF_SnowCrunch" : "WF_WaterSplash", len, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
