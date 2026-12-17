using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.Cab
{
    // What the wheels and couplers do while driving, made visible and audible from the simulation's own state: driven wheels
    // spinning when the pull is more than the rail will take, locked wheels sliding (parking brake on the move, or a greasy rail),
    // brake shoes throwing sparks in a hard stop from speed, the slack running in and out of the couplers between the cars, and the
    // train running off the end of the line. It reads the simulation; it changes no control.
    public sealed class CabRailDynamics : MonoBehaviour
    {
        const float SlackMetres = .055f;

        static CabRailDynamics instance;
        public static bool Spinning => instance != null && instance.spin > .05f;
        public static bool Sliding => instance != null && instance.slide > .05f;
        // how far the car `index` (1 = second car) sits from its place along the head car's own z, metres
        public static float Slack(int index) => instance != null ? instance.slack * index : 0f;

        public static void Ensure(AtoCameraViews views)
        {
            if (instance != null || !Application.isPlaying) return;
            instance = views.gameObject.AddComponent<CabRailDynamics>(); instance.views = views;
        }

        AtoCameraViews views; CabRailMotion motion; CabSimulationDriver driver;
        float spin, slide, shoes, slack, slackSpeed, slackWanted, owed;
        ParticleSystem sparks; Material glow;
        AudioSource whine, skid, knock; AudioClip clunk;

        void LateUpdate()
        {
            if (driver == null) driver = FindAnyObjectByType<CabSimulationDriver>();
            if (motion == null) motion = FindAnyObjectByType<CabRailMotion>();
            if (driver == null || driver.Model == null || motion == null || motion.Vehicle == null || motion.Track == null) return;
            var s = driver.Model.State;
            bool live = !driver.SimulationPaused && !CabDerailment.Active;
            float dt = Mathf.Min(Time.deltaTime, .05f), speed = live ? Mathf.Abs((float)s.SpeedMps) : 0f;

            spin = Mathf.MoveTowards(spin, live ? Mathf.Clamp01((float)s.SlipExcess * 6f) * Mathf.Clamp01(1.4f - speed / 12f) : 0f, dt * 2f);
            slide = Mathf.MoveTowards(slide, live && s.WheelsSliding ? Mathf.Clamp01(speed / 6f) : 0f, dt * 3f);
            shoes = live && speed > 4f ? Mathf.Clamp01(((float)Math.Max(s.LocoCylinderKpa, s.TrainCylinderKpa) - 230f) / 150f) * Mathf.Clamp01((speed - 4f) / 14f) : 0f;

            // spinning wheels run ahead of the ground, locked ones stop turning while it passes
            if (live) motion.WheelSlipDegrees += (-spin * 520.0 * (s.ActiveDirection < 0 ? -1 : 1) + (slide > .5f ? s.SpeedMps / CabRailMotion.RollingRadius * 180.0 / Math.PI : 0.0)) * dt;

            Couplers(live, (float)s.TractionN, (float)s.BrakeN, speed, dt);
            Sparks(speed, dt);
            Sounds(speed);

            // off the end of the line
            if (live && speed > 1.5f && (s.SpeedMps > 0 ? motion.Station >= motion.Track.RangeEnd - 3 : motion.Station - motion.TrailingMetres <= motion.Track.RangeStart + 3))
                CabDerailment.Begin(views, false, speed * 3.6f, 0f, 0f);
        }

        // the cars hang on couplers with a little free play: stretched while pulling, bunched while braking, with a knock each way
        void Couplers(bool live, float traction, float brake, float speed, float dt)
        {
            if (!live) { slack = slackSpeed = slackWanted = 0f; return; }
            float want = Mathf.Abs(traction) > 15000f ? SlackMetres : brake > 25000f && speed > .3f ? -SlackMetres : slackWanted;
            if (want != slackWanted)
            {
                if (speed > .2f || Mathf.Abs(traction) > 15000f) { Knock(Mathf.Clamp01(.35f + speed / 25f)); slackSpeed += (want - slack) * 6f; }
                slackWanted = want;
            }
            slackSpeed += ((slackWanted - slack) * 160f - slackSpeed * 11f) * dt; slack += slackSpeed * dt;
        }

        void Knock(float loud)
        {
            Sources();
            knock.PlayOneShot(clunk, loud * GameData.EffectsLevel);
            CabMotionFx.Jolt(.08f);
        }

        void Sparks(float speed, float dt)
        {
            float rate = spin * 90f + slide * 140f + shoes * 60f;
            if (rate <= 1f || motion.Bogies == null) { owed = 0f; return; }
            if (sparks == null)
            {
                glow = new Material(Shader.Find("Sprites/Default"));
                var go = new GameObject("Wheel_Sparks"); sparks = go.AddComponent<ParticleSystem>(); sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = sparks.main; main.loop = true; main.playOnAwake = false; main.startLifetime = .35f; main.startSize = .025f; main.startColor = new Color(1f, .7f, .26f); main.startSpeed = 0f; main.gravityModifier = .8f; main.maxParticles = 600; main.simulationSpace = ParticleSystemSimulationSpace.World;
                var emission = sparks.emission; emission.enabled = false; var shape = sparks.shape; shape.enabled = false;
                var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = glow; r.shadowCastingMode = ShadowCastingMode.Off; r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .05f; r.lengthScale = 2f;
                sparks.Play();
            }
            owed += rate * dt;
            var nose = motion.Vehicle.rotation * Vector3.back;
            var going = nose * (driver.Model.State.SpeedMps >= 0 ? 1f : -1f);
            while (owed >= 1f)
            {
                owed -= 1f;
                var bogie = motion.Bogies[UnityEngine.Random.Range(0, motion.Bogies.Length)];
                var axle = bogie.axles[UnityEngine.Random.Range(0, bogie.axles.Length)];
                var across = motion.Vehicle.rotation * Vector3.right * (UnityEngine.Random.value < .5f ? -.76f : .76f);
                var at = axle.position + across + Vector3.down * (float)(CabRailMotion.RollingRadius - .03);
                // spinning wheels fling backwards; sliding and braking ones are left behind by the train
                var fling = spin > .05f ? -going * UnityEngine.Random.Range(1.5f, 5f) : going * (speed * UnityEngine.Random.Range(.35f, .8f));
                sparks.Emit(new ParticleSystem.EmitParams { position = at, velocity = fling + across.normalized * UnityEngine.Random.Range(0f, .9f) + Vector3.up * UnityEngine.Random.Range(.2f, 1.6f) }, 1);
            }
        }

        void Sources()
        {
            if (knock != null) return;
            AudioSource Source(bool loop) { var a = gameObject.AddComponent<AudioSource>(); a.spatialBlend = 0f; a.playOnAwake = false; a.loop = loop; a.volume = 0f; return a; }
            whine = Source(true); skid = Source(true); knock = Source(false); knock.volume = .7f;
            whine.clip = Clip("Wheel_Spin", 1f, (t, low, hiss) => (Mathf.Sin(2f * Mathf.PI * 410f * t) * .18f + Mathf.Sin(2f * Mathf.PI * 1230f * t) * .08f + (hiss - low) * .2f) * (.6f + .4f * Mathf.PerlinNoise(t * 30f, 4f)));
            skid.clip = Clip("Wheel_Skid", 1.5f, (t, low, hiss) => (Mathf.Sin(2f * Mathf.PI * 1710f * t + Mathf.Sin(2f * Mathf.PI * 6f * t)) * .22f + (hiss - low) * .35f) * (.55f + .45f * Mathf.PerlinNoise(t * 16f, 9f)));
            clunk = Clip("Coupler_Knock", .45f, (t, low, hiss) => (low * 2.6f + Mathf.Sin(2f * Mathf.PI * 96f * t) * .7f + Mathf.Sin(2f * Mathf.PI * 640f * t) * .2f * Mathf.Exp(-t * 30f)) * Mathf.Exp(-t * 11f));
        }

        static AudioClip Clip(string name, float seconds, Func<float, float, float, float> at)
        {
            const int Rate = 44100; var data = new float[(int)(Rate * seconds)]; var random = new System.Random(name.Length * 31); float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float n = (float)(random.NextDouble() * 2.0 - 1.0); low += (n - low) * .05f;
                data[i] = Mathf.Clamp(at(i / (float)Rate, low, n), -1f, 1f);
            }
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false); clip.SetData(data, 0); return clip;
        }

        void Sounds(float speed)
        {
            if (spin <= .01f && slide <= .01f && knock == null) return;
            Sources();
            void Loop(AudioSource a, float volume, float pitch)
            {
                a.volume = volume * GameData.EffectsLevel; a.pitch = pitch;
                if (volume > .01f && !a.isPlaying) a.Play(); else if (volume <= .01f && a.isPlaying) a.Stop();
            }
            Loop(whine, spin * .6f, .8f + spin * .6f);
            Loop(skid, slide * .75f, .85f + Mathf.Clamp01(speed / 25f) * .3f);
        }

        void OnDisable() { spin = slide = shoes = slack = 0f; if (whine != null) { whine.Stop(); skid.Stop(); } }
        void OnDestroy() { if (sparks != null) Destroy(sparks.gameObject); if (glow != null) Destroy(glow); }
    }
}
