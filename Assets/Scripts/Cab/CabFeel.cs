using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.Cab
{
    public enum CabNoise { Tick, Click, Thud, Slide, Rustle, Cushion, Call, Answer }

    // What a hand feels from the fittings: small synthesised sounds at the object, and a knock to the eye when something close by
    // hits its stop. Nothing here changes any state.
    public sealed class CabFeel : MonoBehaviour
    {
        const int Rate = 44100, Voices = 8;
        static CabFeel instance;
        static readonly Dictionary<CabNoise, AudioClip> clips = new Dictionary<CabNoise, AudioClip>();
        AudioSource[] voices; int next;
        float kick, kickAge = 9f; Quaternion held; Camera knocked;
        public static int Played { get; private set; }
        public static CabNoise Last { get; private set; }

        static CabFeel Instance
        {
            get
            {
                if (instance != null) return instance;
                var host = new GameObject("Cab_Feel") { hideFlags = HideFlags.DontSave };
                return instance = host.AddComponent<CabFeel>();
            }
        }

        public static void Sound(CabNoise kind, Vector3 at, float volume = 1f)
        {
            if (!Application.isPlaying) return;
            var self = Instance;
            self.voices ??= new AudioSource[Voices];
            var voice = self.voices[self.next];
            if (voice == null)
            {
                var o = new GameObject("Voice"); o.transform.SetParent(self.transform, false);
                voice = self.voices[self.next] = o.AddComponent<AudioSource>();
                voice.spatialBlend = .85f; voice.minDistance = .7f; voice.maxDistance = 14f; voice.dopplerLevel = 0f; voice.playOnAwake = false;
            }
            self.next = (self.next + 1) % Voices;
            if (!clips.TryGetValue(kind, out var clip) || clip == null) clips[kind] = clip = Make(kind);
            voice.transform.position = at; voice.clip = clip; voice.volume = Mathf.Clamp01(volume) * GameData.EffectsLevel; voice.pitch = Random.Range(.96f, 1.04f);
            voice.Play(); Played++; Last = kind;
        }

        // the eye takes a knock from something that hit hard within reach
        public static void Knock(Vector3 at, float degrees)
        {
            var cam = Camera.main; if (!Application.isPlaying || cam == null) return;
            float far = Vector3.Distance(cam.transform.position, at); if (far > 2.5f) return;
            var self = Instance; self.kick = degrees * Mathf.Clamp01(1.4f - far * .5f); self.kickAge = 0f;
        }

        // sound and knock together, scaled by how hard it landed
        public static void Hit(CabNoise kind, Vector3 at, float strength)
        {
            strength = Mathf.Clamp01(strength);
            Sound(kind, at, .25f + .75f * strength); if (strength > .3f) Knock(at, .55f * strength);
        }

        // the offset is only on the camera while it renders, so nothing that reads or sets the view ever sees it
        void OnEnable() { RenderPipelineManager.beginCameraRendering += Before; RenderPipelineManager.endCameraRendering += After; }
        void OnDisable() { RenderPipelineManager.beginCameraRendering -= Before; RenderPipelineManager.endCameraRendering -= After; }
        void Update() => kickAge += Time.unscaledDeltaTime;

        void Before(ScriptableRenderContext context, Camera cam)
        {
            if (kickAge > .5f || cam != Camera.main) return;
            float a = kick * Mathf.Exp(-kickAge * 11f) * Mathf.Sin(kickAge * 38f);
            knocked = cam; held = cam.transform.localRotation; cam.transform.localRotation = held * Quaternion.Euler(a, 0f, a * .35f);
        }

        void After(ScriptableRenderContext context, Camera cam)
        {
            if (knocked != cam) return;
            cam.transform.localRotation = held; knocked = null;
        }

        static AudioClip Make(CabNoise kind)
        {
            var noise = new System.Random((int)kind * 71 + 5);
            float Hiss() => (float)(noise.NextDouble() * 2.0 - 1.0);
            float Tone(float t, float f) => Mathf.Sin(2f * Mathf.PI * f * t);
            float length = kind switch { CabNoise.Tick => .05f, CabNoise.Click => .09f, CabNoise.Thud => .32f, CabNoise.Slide => .42f, CabNoise.Rustle => .45f, CabNoise.Cushion => .38f, CabNoise.Call => 1.1f, _ => .85f };
            var data = new float[(int)(Rate * length)]; float low = 0f, lower = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, n = Hiss(), s;
                low += (n - low) * .22f; lower += (n - lower) * .035f;
                switch (kind)
                {
                    case CabNoise.Tick: s = (Tone(t, 2600f) * .5f + n * .3f) * Mathf.Exp(-t * 150f) * .5f; break;
                    case CabNoise.Click: s = (Tone(t, 1450f) * .5f + low * .8f) * Mathf.Exp(-t * 70f) * .7f + Tone(t, 380f) * Mathf.Exp(-t * 45f) * .25f; break;
                    case CabNoise.Thud: s = Tone(t, 92f - 60f * t) * Mathf.Exp(-t * 17f) * .8f + lower * Mathf.Exp(-t * 28f) * 1.4f + low * Mathf.Exp(-t * 90f) * .35f; break;
                    case CabNoise.Slide: s = (low - lower) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / length)) * (.75f + .25f * Tone(t, 34f)) * .55f; break;
                    case CabNoise.Rustle: s = (n - low) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / length)) * Mathf.Max(0f, Tone(t, 11f) * .6f + Tone(t, 27f) * .5f) * .32f; break;
                    case CabNoise.Cushion: s = lower * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / length)) * Mathf.Exp(-t * 6f) * 2.2f; break;
                    case CabNoise.Call:     // two falling bell notes
                        s = Tone(t, 880f) * Mathf.Exp(-t * 4.5f) * .35f + (t > .34f ? Tone(t - .34f, 659f) * Mathf.Exp(-(t - .34f) * 3.8f) * .35f : 0f);
                        s *= Mathf.Clamp01(t * 200f); break;
                    default:                // intercom: a click, then three rising pips
                        float u = t - .12f; int pip = (int)(u / .17f);
                        s = low * Mathf.Exp(-t * 60f) * .6f;
                        if (u > 0f && pip < 3) { float v = u - pip * .17f; s += Tone(v, 520f + pip * 150f) * Mathf.Clamp01(v * 90f) * Mathf.Exp(-v * 17f) * .3f; }
                        break;
                }
                data[i] = Mathf.Clamp(s * Mathf.Clamp01((length - t) * 120f), -1f, 1f);
            }
            var clip = AudioClip.Create("Cab_" + kind, data.Length, 1, Rate, false); clip.SetData(data, 0); return clip;
        }
    }
}
