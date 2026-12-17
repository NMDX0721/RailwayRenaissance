using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.Cab
{
    // The gangway "jump" cutscene (Interstellar-style transit). Outside the cutscene the bellows is an ordinary black/grey fabric bellows and nothing glows.
    //
    // One run (about 14 s) takes over the camera and carries it through the gangway into the next car:
    //   0.0-3.0  anticipation : camera glides to the gangway axis and looks down it; the warm light sinks, a thin rim wakes on the pleats, the view narrows a touch
    //   3.0-4.2  ignition     : cold flash, field of view kicks out, glow, colour fringing and lens bend spike; the cosmic overlay (GangwayCosmos.shader) fades in
    //   4.2-10.8  transit      : the camera flies through while a warped starfield, nebula and a thin lensing ring stream past; light runs from cold blue to gold
    //   10.8-14  emergence     : golden flare, everything decays back to the plain bellows, the camera comes to rest inside the next car and control returns
    //
    // Triggers (all go through TryTrigger, which shares one cooldown, so runs can never be chained or spammed):
    //   * the first crossing of the gangway after the train has departed (speed rises above departSpeedKmh after standing still);
    //   * a story beat (TriggerStory());
    //   * the interact key aimed at the gangway (CabContextInteraction -> TriggerManual()).
    [ExecuteAlways]
    public sealed class GangwayWormholeFX : MonoBehaviour
    {
        public GangwayLink link;
        public Volume volume;                          // global volume with the wormhole overrides; its weight follows the level
        public Material cosmosMat;                     // GangwayCosmos material (full-screen overlay)
        public float duration = 14f;
        public float cooldown = 60f;                   // seconds after a run ends before another can start
        public float departSpeedKmh = 5f;              // speed that counts as "the train has departed"
        public float fovKick = 18f;                    // extra degrees of field of view at the peak of the transit
        public float lampBoost = 1.5f;
        public float Level { get; private set; }
        public bool Playing => playing;
        public bool Armed => armed;
        public float CooldownLeft => Mathf.Max(0f, nextAllowed - Time.time);
        public static bool CameraLocked { get; private set; }
        public void ForgetFov() { fovCam = null; }

        float baseFov = -1f; Camera fovCam; Color lampColor0; float lampIntensity0 = -1f;
        float startTime, nextAllowed = -999f; bool playing, armed = true, wasInside, stoppedSeen = true;
        Vector3 startPos; Quaternion startRot; Transform startParent;
        CabEngineState engine; MeshRenderer overlay; MaterialPropertyBlock mpb;
        float warpT, warpAt, speedNow, ringNow, wobNow;

        // One shared gate for every trigger source.
        public bool TryTrigger()
        {
            if (!Application.isPlaying || playing || Time.time < nextAllowed || link == null || link.endA == null || link.endB == null) return false;
            var cam = Camera.main; if (cam == null) return false;
            Begin(cam); startTime = Time.time; playing = true; CameraLocked = true; warpT = 0f; warpAt = 0f;
            Sound(true);
            return true;
        }
        public bool TriggerStory() => TryTrigger();
        public bool TriggerManual() => TryTrigger();

        // remembers where the camera was when the run began (review shots call this directly)
        public void Begin(Camera cam) { startParent = cam.transform.parent; startPos = Loc(cam.transform.position); startRot = LocRot(cam.transform.rotation); }
        Vector3 Loc(Vector3 w) => startParent != null ? startParent.InverseTransformPoint(w) : w;
        Quaternion LocRot(Quaternion w) => startParent != null ? Quaternion.Inverse(startParent.rotation) * w : w;

        // ---- the timeline: every curve is a function of t only ----
        static float S(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));
        static float G(float t, float c, float w) { float x = (t - c) / w; return Mathf.Exp(-x * x); }
        public float LevelAt(float t) => t < 3f ? S(0f, 3f, t) * .35f : t < 4.2f ? Mathf.Lerp(.35f, 1f, S(3f, 4.2f, t)) : t < 10.5f ? 1f : 1f - S(10.5f, 14f, t);
        float OverlayAt(float t) => S(3f, 4.4f, t) * (1f - S(10.8f, 13.6f, t));
        float GoldAt(float t) => S(7.5f, 11f, t);
        float FlashAt(float t) => .7f * G(t, 3.7f, .22f) + GoldAt(t) * .6f * G(t, 11.3f, .45f);
        float WarpSpeedAt(float t) => .25f + 4.2f * Mathf.Pow(S(3.2f, 10.8f, t), 1.6f) * (1f - S(10.8f, 12.4f, t));
        float FovAt(float t) => fovKick * S(3f, 4.6f, t) * (.5f + .5f * S(4.6f, 10.8f, t)) * (1f - S(10.8f, 13f, t)) - 3f * S(0f, 3f, t) * (1f - S(3f, 3.7f, t));
        float RollAt(float t) => .055f * Mathf.Sin(t * .9f) * S(3.4f, 5f, t) * (1f - S(10.5f, 12.5f, t));
        // the round frame is alive: a pin-point of light that grows, opens into the portal, breathes and wobbles in transit, then swells to swallow the view at the exit
        float RingAt(float t)
        {
            if (t < 3f) return .02f + .05f * S(0f, 3f, t);
            if (t < 4.4f) return Mathf.Lerp(.07f, .26f, S(3f, 4.4f, t));
            float r = .26f + .022f * Mathf.Sin(t * 1.7f) + .05f * S(7f, 10.8f, t);
            return t < 10.8f ? r : Mathf.Lerp(r, 1.3f, Mathf.Pow(S(10.8f, 12.8f, t), 2f));
        }
        float WobAt(float t) => .06f * S(4.4f, 6f, t) * (1f - S(10.8f, 12.2f, t));
        float TravelAt(float t) => Mathf.Pow(Mathf.InverseLerp(4.2f, 10.8f, t), 2.3f);   // accelerates all the way, then stops dead at the exit

        // In play the three seconds of build-up pass in one: waiting that long after walking in read as the effect being late.
        const float Lead = 1f, Anticipation = 3f;
        static float Timeline(float seconds) => seconds < Lead ? seconds * (Anticipation / Lead) : Anticipation + seconds - Lead;

        void LateUpdate()
        {
            var cam = Camera.main; if (cam == null || link == null || link.endA == null || link.endB == null) return;
            if (!Application.isPlaying) { Apply(cam, 0f, 0f, 0f, 0f); return; }
            AutoTriggers(cam);
            if (!playing) { Apply(cam, 0f, 0f, 0f, 0f); return; }
            float t = Timeline(Time.time - startTime);
            if (t >= duration)
            {
                playing = false; CameraLocked = false; nextAllowed = Time.time + cooldown; Apply(cam, 0f, 0f, 0f, 0f); Sound(false); return;
            }
            EvaluateAt(t, cam);
        }

        // Camera path + all effects at time t (runtime and review shots).
        public void EvaluateAt(float t, Camera cam)
        {
            var par = cam.transform.parent;
            Vector3 pA = par != null ? par.InverseTransformPoint(link.endA.position) : link.endA.position;
            Vector3 pB = par != null ? par.InverseTransformPoint(link.endB.position) : link.endB.position;
            Vector3 ax = pB - pA; ax.y = 0f; ax = ax.sqrMagnitude < 1e-6 ? Vector3.forward : ax.normalized;
            // from the side the walker is on to the other one
            if (Vector3.Dot(startPos - (pA + pB) * .5f, ax) > 0f) { (pA, pB) = (pB, pA); ax = -ax; }
            float h = startPos.y;
            Vector3 a0 = new Vector3(pA.x, h, pA.z) - ax * 1.0f, a1 = new Vector3(pB.x, h, pB.z) + ax * 1.8f;
            Quaternion axisRot = Quaternion.LookRotation(ax, Vector3.up);
            float k = S(0f, 3f, t);
            Vector3 pos = Vector3.Lerp(startPos, a0, k);
            pos = Vector3.Lerp(pos, a1, TravelAt(t));
            Quaternion rot = Quaternion.Slerp(startRot, axisRot, k) * Quaternion.Euler(0f, 0f, 0f);
            float roll = RollAt(t);
            if (par != null) { cam.transform.localPosition = pos; cam.transform.localRotation = rot * Quaternion.AngleAxis(roll * Mathf.Rad2Deg, Vector3.forward); }
            else { cam.transform.position = pos; cam.transform.rotation = rot * Quaternion.AngleAxis(roll * Mathf.Rad2Deg, Vector3.forward); }
            // accumulated warp "distance" (integral of the speed curve)
            if (t < warpAt) { warpAt = 0f; warpT = 0f; }
            while (warpAt < t) { float dt = Mathf.Min(.05f, t - warpAt); warpT += WarpSpeedAt(warpAt + dt * .5f) * dt; warpAt += dt; }
            speedNow = Mathf.Clamp01(WarpSpeedAt(t) / 4.45f); ringNow = RingAt(t); wobNow = WobAt(t);
            Apply(cam, LevelAt(t), OverlayAt(t), GoldAt(t), FlashAt(t), FovAt(t), roll);
        }

        void Apply(Camera cam, float level, float overlayLevel, float gold, float flash, float fovAdd = 0f, float roll = 0f)
        {
            Level = level;
            link.glowLevel = level;
            bool on = level > .001f;
            if (link.glow != null) foreach (var g in link.glow) if (g != null && g.enabled != on) g.enabled = on;   // off = no draw at all
            if (volume != null) volume.weight = level;
            if (cam != fovCam || (level <= .001f && fovAdd == 0f)) { baseFov = cam.fieldOfView; fovCam = cam; }
            else cam.fieldOfView = baseFov + fovAdd;
            if (link.lamp != null)
            {
                if (lampIntensity0 < 0f) { lampIntensity0 = link.lamp.intensity; lampColor0 = link.lamp.color; }
                link.lamp.color = Color.Lerp(lampColor0, new Color(.62f, .78f, 1f), level * .6f);
                link.lamp.intensity = lampIntensity0 * Mathf.Lerp(1f, lampBoost, level);
            }
            SetOverlay(cam, overlayLevel, gold, flash, roll);
        }

        void SetOverlay(Camera cam, float level, float gold, float flash, float roll)
        {
            bool show = (level > .001f || flash > .001f) && cosmosMat != null;
            if (!show) { if (overlay != null && overlay.enabled) overlay.enabled = false; return; }
            if (overlay == null || overlay.transform.parent != cam.transform)
            {
                if (overlay != null) { if (Application.isPlaying) Destroy(overlay.gameObject); else DestroyImmediate(overlay.gameObject); }
                var go = new GameObject("Gangway_Cosmos_Overlay") { hideFlags = HideFlags.DontSave }; go.layer = cam.gameObject.layer; go.transform.SetParent(cam.transform, false);
                var m = new Mesh { name = "CosmosQuad" };
                m.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(.5f, .5f, 0), new Vector3(-.5f, .5f, 0) };
                m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                m.triangles = new[] { 0, 1, 2, 0, 2, 3 }; m.bounds = new Bounds(Vector3.zero, Vector3.one * 100f);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                overlay = go.AddComponent<MeshRenderer>(); overlay.sharedMaterial = cosmosMat; overlay.shadowCastingMode = ShadowCastingMode.Off; overlay.receiveShadows = false;
            }
            float d = cam.nearClipPlane + .05f, hh = 2f * d * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad);
            overlay.transform.localPosition = new Vector3(0f, 0f, d); overlay.transform.localRotation = Quaternion.identity; overlay.transform.localScale = new Vector3(hh * cam.aspect * 1.2f, hh * 1.2f, 1f);
            mpb ??= new MaterialPropertyBlock(); overlay.GetPropertyBlock(mpb);
            mpb.SetFloat("_Level", level); mpb.SetFloat("_Warp", warpT); mpb.SetFloat("_Flash", flash); mpb.SetFloat("_Gold", gold); mpb.SetFloat("_Aspect", cam.aspect); mpb.SetFloat("_Roll", 0f); mpb.SetFloat("_Speed", speedNow); mpb.SetFloat("_Ring", ringNow); mpb.SetFloat("_Wob", wobNow);
            overlay.SetPropertyBlock(mpb); overlay.enabled = true;
        }

        // "First crossing after departure": arm when the train gets going from a standstill, fire when the camera first passes into the gap.
        void AutoTriggers(Camera cam)
        {
            if (engine == null) engine = FindAnyObjectByType<CabEngineState>();
            if (engine != null)
            {
                float v = Mathf.Abs(engine.CurrentSpeedKmh);
                if (v < .5f) stoppedSeen = true;
                else if (v > departSpeedKmh && stoppedSeen) { armed = true; stoppedSeen = false; }
            }
            bool inside = IsInside(cam.transform.position, .5f);     // already on the way in: half a metre short of the gap
            if (inside && !wasInside && armed && TryTrigger()) armed = false;
            wasInside = inside;
        }

        public bool IsInside(Vector3 q, float early = 0f)
        {
            Vector3 pA = link.endA.position, pB = link.endB.position; Vector3 ax = pB - pA; float dist = Mathf.Max(.05f, ax.magnitude); ax /= dist;
            Vector3 d = q - pA; float along = Vector3.Dot(d, ax); Vector3 lat = d - ax * along; lat.y = 0f;
            return along > .05f - early && along < dist - .05f + early && lat.magnitude < .55f;
        }

        // the run's own sound, made from the same curves as the picture: a rush of air that opens up with speed, a low hum that climbs,
        // a thud on each flash and a high shimmer as the light turns gold
        AudioSource voice; AudioClip roar;
        void Sound(bool on)
        {
            if (!on) { if (voice != null) voice.Stop(); return; }
            if (roar == null)
            {
                const int rate = 22050; var data = new float[(int)((duration - Anticipation + Lead) * rate)];
                var noise = new System.Random(7); float soft = 0f, softer = 0f, hum = 0f;
                for (int i = 0; i < data.Length; i++)
                {
                    float t = Timeline(i / (float)rate), level = LevelAt(t), speed = Mathf.Clamp01(WarpSpeedAt(t) / 4.45f), gold = GoldAt(t) * level;
                    float open = .02f + .30f * speed;
                    soft += open * ((float)(noise.NextDouble() * 2 - 1) - soft); softer += open * (soft - softer);
                    hum += 2f * Mathf.PI * (46f + 70f * speed) / rate;
                    float thud = G(t, 3.75f, .12f) + .8f * G(t, 11.3f, .2f);
                    float shimmer = gold * (Mathf.Sin(2f * Mathf.PI * 880f * t) + Mathf.Sin(2f * Mathf.PI * 1318.5f * t)) * (.6f + .4f * Mathf.Sin(t * 9f));
                    float s = level * (softer * (.7f + 1.1f * speed) + .22f * Mathf.Sin(hum) + .08f * Mathf.Sin(hum * 2.01f)) + .5f * thud * Mathf.Sin(2f * Mathf.PI * 52f * t) + .035f * shimmer;
                    data[i] = Mathf.Clamp(s, -1f, 1f) * Mathf.Clamp01((duration - t) * 2f);
                }
                roar = AudioClip.Create("GangwayTransit", data.Length, 1, rate, false); roar.SetData(data, 0);
            }
            if (voice == null) { voice = gameObject.AddComponent<AudioSource>(); voice.playOnAwake = false; voice.spatialBlend = 0f; voice.volume = .75f; }
            voice.clip = roar; voice.volume = .75f * GameData.EffectsLevel; voice.Play();
        }

        void OnDisable()
        {
            Sound(false);
            CameraLocked = false;
            if (fovCam != null && baseFov > 0f) fovCam.fieldOfView = baseFov;
            if (volume != null) volume.weight = 0f;
            if (overlay != null) { if (Application.isPlaying) Destroy(overlay.gameObject); else DestroyImmediate(overlay.gameObject); overlay = null; }
        }
    }
}
