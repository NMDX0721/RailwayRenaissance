using UnityEngine;

namespace RailwayRenaissance.World
{
    [DisallowMultipleComponent]
    public sealed class CorridorBreathing : MonoBehaviour
    {
        public const float LowStamina = .35f;
        public float Effort { get; private set; }
        public float Lift { get; private set; }
        public int AudibleBreaths { get; private set; }

        AudioSource breath;
        AudioClip inhale, exhale;
        float phase, sourceLevel;

        public void Tick(float speed, float stamina, bool sprint, bool exhausted, float dt)
        {
            float running = Mathf.InverseLerp(1.8f, CorridorProtagonist.RunSpeed, speed);
            float low = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, LowStamina, stamina));
            float lowDemand = stamina < LowStamina ? Mathf.Lerp(.30f, .88f, low) : 0f;
            float demand = exhausted ? 1f : Mathf.Max(running * (sprint ? .92f : .70f), lowDemand);
            Effort = Mathf.MoveTowards(Effort, demand, dt * (demand > Effort ? .38f : .13f));
            if (exhausted) Effort = Mathf.Max(Effort, .82f);
            float prior = phase;
            phase += dt * Mathf.Lerp(.25f, 1.20f, Effort);
            bool inhaleStarted = phase >= 1f;
            bool exhaleStarted = prior < .42f && phase >= .42f;
            phase = Mathf.Repeat(phase, 1f);
            float rise = phase < .42f ? Mathf.SmoothStep(0f, 1f, phase / .42f) :
                Mathf.SmoothStep(1f, 0f, (phase - .42f) / .58f);
            Lift = (rise - .35f) * Mathf.Lerp(.12f, 1f, Effort);

            if (Effort > .26f && (inhaleStarted || exhaleStarted))
                StartBreath(inhaleStarted);
            if (breath != null)
                breath.volume = sourceLevel * Mathf.Clamp01(Effort * 2f) * GameData.SFXVolume * GameData.MasterVolume;
        }

        void StartBreath(bool drawingIn)
        {
            if (breath == null)
            {
                breath = gameObject.AddComponent<AudioSource>();
                breath.playOnAwake = false;
                breath.spatialBlend = 0f;
                breath.priority = 100;
                inhale = CreateAirClip(true);
                exhale = CreateAirClip(false);
            }
            sourceLevel = (drawingIn ? .20f : .34f) * Mathf.Lerp(.35f, 1f, Effort);
            breath.volume = sourceLevel * Mathf.Clamp01(Effort * 2f) * GameData.SFXVolume * GameData.MasterVolume;
            breath.pitch = Mathf.Lerp(.91f, 1.23f, Effort);
            breath.clip = drawingIn ? inhale : exhale;
            breath.Play();
            AudibleBreaths++;
        }

        static AudioClip CreateAirClip(bool drawingIn)
        {
            const int rate = 24000;
            var samples = new float[Mathf.RoundToInt(rate * (drawingIn ? .29f : .39f))];
            var random = new System.Random(drawingIn ? 1129 : 8311);
            float bass = 0f, air = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float x = i / (samples.Length - 1f);
                float noise = (float)random.NextDouble() * 2f - 1f;
                bass += .045f * (noise - bass);
                air += (drawingIn ? .48f : .26f) * (noise - air);
                float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x / (drawingIn ? .39f : .17f)));
                float tail = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - x) / .68f));
                float flutter = .80f + .20f * Mathf.Sin(i * (drawingIn ? .29f : .19f));
                samples[i] = (air - bass) * rise * tail * flutter;
            }
            var clip = AudioClip.Create(drawingIn ? "Protagonist inhale" : "Protagonist exhale",
                samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public void ResetBreath()
        {
            breath?.Stop();
            Effort = Lift = phase = sourceLevel = 0f;
        }

        void OnDisable() => ResetBreath();

        void OnDestroy()
        {
            if (inhale != null) Destroy(inhale);
            if (exhale != null) Destroy(exhale);
        }
    }
}
