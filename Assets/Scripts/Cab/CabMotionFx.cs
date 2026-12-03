using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RailwayRenaissance.Cab
{
    // The picture's own reaction to speed and violence, drawn live: motion blur that grows with speed (outside the cab and in the
    // crash), colour fringes and a closing rim on a heavy blow or when the ride is about to go wrong. It uses a volume of its own
    // on a spare layer; when the camera had no post-processing it is switched on for just that long, seeing only this volume.
    public sealed class CabMotionFx : MonoBehaviour
    {
        const int Layer = 31;

        static CabMotionFx instance;
        public static bool Enabled = true;

        public static void Ensure(AtoCameraViews views)
        {
            if (instance != null || !Application.isPlaying) return;
            instance = views.gameObject.AddComponent<CabMotionFx>(); instance.views = views;
        }

        // a blow felt: 0..1
        public static void Jolt(float strength) { if (instance != null) instance.jolt = Mathf.Max(instance.jolt, Mathf.Clamp01(strength)); }

        AtoCameraViews views; CabSimulationDriver driver; float jolt, blur, rim;
        Volume volume; VolumeProfile profile; MotionBlur motion; ChromaticAberration fringe; Vignette vignette;
        UniversalAdditionalCameraData data; bool had; LayerMask mask; bool borrowed;

        void LateUpdate()
        {
            if (driver == null) driver = FindAnyObjectByType<CabSimulationDriver>();
            var cam = Camera.main; if (cam == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            jolt = Mathf.MoveTowards(jolt, 0f, dt * 1.8f);
            float speed = driver != null && driver.Model != null && !driver.SimulationPaused ? Mathf.Abs((float)driver.Model.State.SpeedMps) : 0f;
            float wantBlur = CabDerailment.Active ? CabDerailment.Finished ? 0f : .55f : views != null && views.Outside ? .6f * Mathf.InverseLerp(12f, 30f, speed) : .25f * Mathf.InverseLerp(20f, 30f, speed);
            float wantRim = CabOverspeed.Level >= OverspeedLevel.Danger ? .25f + .35f * CabOverspeed.Risk : 0f;
            blur = Mathf.MoveTowards(blur, wantBlur, dt * 2f); rim = Mathf.MoveTowards(rim, wantRim, dt * 1.5f);
            if (!Enabled || blur <= .01f && rim <= .01f && jolt <= .01f) { Off(); return; }

            if (volume == null)
            {
                var go = new GameObject("Cab_Motion_Fx") { layer = Layer }; go.transform.SetParent(transform, false);
                volume = go.AddComponent<Volume>(); volume.isGlobal = true; volume.priority = 200f;
                profile = ScriptableObject.CreateInstance<VolumeProfile>(); volume.sharedProfile = profile;
                motion = profile.Add<MotionBlur>(); fringe = profile.Add<ChromaticAberration>(); vignette = profile.Add<Vignette>();
                motion.quality.Override(MotionBlurQuality.Medium); motion.clamp.Override(.06f);
                vignette.color.Override(new Color(.05f, 0f, 0f)); vignette.smoothness.Override(.45f);
            }
            if (data == null || data.gameObject != cam.gameObject) { Off(); data = cam.GetUniversalAdditionalCameraData(); }
            if (!borrowed)
            {
                borrowed = true; had = data.renderPostProcessing; mask = data.volumeLayerMask;
                data.volumeLayerMask = had ? mask | (1 << Layer) : (LayerMask)(1 << Layer); data.renderPostProcessing = true;
            }
            volume.enabled = true;
            motion.intensity.Override(Mathf.Clamp01(blur + jolt * .3f));
            fringe.intensity.Override(Mathf.Clamp01(jolt * .8f + rim * .35f));
            vignette.intensity.Override(Mathf.Clamp(rim * .7f + jolt * .25f, 0f, .55f));
        }

        void Off()
        {
            if (volume != null) volume.enabled = false;
            if (!borrowed) return;
            borrowed = false;
            if (data != null) { data.renderPostProcessing = had; data.volumeLayerMask = mask; }
        }

        void OnDisable() => Off();
        void OnDestroy() { Off(); if (profile != null) Destroy(profile); if (volume != null) Destroy(volume.gameObject); }
    }
}
