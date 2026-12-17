using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Shared satiety and vitality for the crew badge and exterior exploration.
    public static class CrewVitals
    {
        const string SatietyKey = "Crew.Satiety.v1", VitalityKey = "Crew.Vitality.v1";
        const string LegacySpiritKey = "Crew.Spirit.v1", LegacyHealthKey = "Crew.Health.v1";
        public const float SatietyMinutes = 45f, Low = .25f;
        public const float MinimumVitality = .01f, SafeFallSpeed = 7.6f;
        static float unsaved;
        static Condition current;

        public sealed class Condition
        {
            public float Satiety { get; private set; }
            public float Vitality { get; private set; }

            public Condition(float satiety, float vitality)
            {
                Satiety = Mathf.Clamp01(satiety);
                Vitality = Mathf.Clamp(vitality, MinimumVitality, 1f);
            }

            public void Tick(float seconds)
            {
                float fade = 1f / (SatietyMinutes * 60f);
                float hungrySeconds = Mathf.Clamp(seconds - Mathf.Max(0f, Satiety - Low) / fade, 0f, seconds);
                Satiety = Mathf.Clamp01(Satiety - seconds * fade);
                Hurt(hungrySeconds * .003f);
            }

            public void SpendFastRun(float seconds)
            {
                Satiety = Mathf.Max(0f, Satiety - .045f * seconds);
                Hurt(.035f * seconds);
            }

            public void Land(float downwardSpeed)
            {
                Hurt(Mathf.Max(0f, downwardSpeed - SafeFallSpeed) * .068f);
            }

            public void Hurt(float amount) => Vitality = Mathf.Max(MinimumVitality, Vitality - amount);
            public void Eat(float amount) => Satiety = Mathf.Clamp01(Satiety + amount);
            public void Rest(float amount) => Vitality = Mathf.Clamp(Vitality + amount, MinimumVitality, 1f);
        }

        static object loadedFor;      // the world the values were read for; another world reads them again
        static Condition Current
        {
            get
            {
                object world = GameData.CurrentSeed;
                if (current == null || !ReferenceEquals(world, loadedFor)) { loadedFor = world; current = Load(); }
                return current;
            }
        }

        // a new game starts from its own seed: the last game's saved hunger and injuries (the older keys too) are dropped
        public static void NewGame()
        {
            foreach (var key in new[] { SatietyKey, VitalityKey, LegacySpiritKey, LegacyHealthKey }) PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
            current = null; loadedFor = null; unsaved = 0f;
        }

        // Saved values win; older saves only have spirit and health. A new save starts from the world seed.
        static Condition Load()
        {
            var world = GameData.CurrentSeed;
            string seed = world?.seedCode ?? world?.seedId ?? GameConfig.Load()?.seedId;
            var (satiety, vitality) = Starting(seed);
            if (PlayerPrefs.HasKey(LegacySpiritKey) || PlayerPrefs.HasKey(LegacyHealthKey))
                vitality = Mathf.Min(PlayerPrefs.GetFloat(LegacySpiritKey, 1f), PlayerPrefs.GetFloat(LegacyHealthKey, 1f));
            return new Condition(PlayerPrefs.GetFloat(SatietyKey, satiety), PlayerPrefs.GetFloat(VitalityKey, vitality));
        }

        // Base values jittered by ±0.05 from the seed, the same every time; the bare bases only when there is no seed.
        public static (float satiety, float vitality) Starting(string seed)
        {
            if (string.IsNullOrEmpty(seed)) return (.82f, 1f);
            uint hash = 2166136261;
            unchecked { foreach (char c in "crew:" + seed) { hash ^= c; hash *= 16777619; } }
            var random = new System.Random(unchecked((int)hash));
            float Jitter(float basis) => Mathf.Clamp01(basis + (float)(random.NextDouble() * .1 - .05));
            return (Jitter(.82f), Jitter(.95f));
        }
        public static float Satiety => Current.Satiety;
        public static float Vitality => Current.Vitality;
        public static bool CanOverexert => Vitality > MinimumVitality;

        public static void Tick(float seconds)
        {
            Current.Tick(seconds);
            unsaved += seconds; if (unsaved > 20f) Save();
        }

        public static void Eat(float amount) { Current.Eat(amount); Save(); }
        public static void Rest(float amount) { Current.Rest(amount); Save(); }
        public static void SpendFastRun(float seconds) => Current.SpendFastRun(seconds);
        public static void SpendWeatherExposure(float seconds, float intensity)
        {
            if (seconds <= 0f || intensity <= 0.01f) return;
            Current.Hurt(seconds * intensity * 0.0028f);
            Current.Tick(seconds * intensity * 0.35f);
        }
        public static void Land(float downwardSpeed)
        {
            if (downwardSpeed <= SafeFallSpeed) return;
            Current.Land(downwardSpeed);
            Save();
        }

        public static void Save()
        {
            unsaved = 0f;
            PlayerPrefs.SetFloat(SatietyKey, Satiety);
            PlayerPrefs.SetFloat(VitalityKey, Vitality);
            PlayerPrefs.Save();
        }
    }
}
