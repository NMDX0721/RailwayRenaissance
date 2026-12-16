#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using UnityEngine;

namespace RailwayRenaissance.Characters.Lab
{
    /// <summary>
    /// EyeLab E1.2-G3 ISOLATED copy of <see cref="SuiyueFaceController"/>.LateUpdate (compiled only inside the Editor via UNITY_EDITOR, never in a player build; official file untouched).
    /// Identical to the official logic (target/current weights, Blink bypasses smoothing, emotion lerp 1-exp(-8 dt), Happy suppresses auto blink),
    /// plus the approved lab layers: T0-T3 blink presets (T2 default), the frozen G2c Eye_Wide coordinator applied AFTER the smoothing without writing back,
    /// an optional closure guard candidate, and a per-frame callback for logging.
    /// </summary>
    public sealed class SuiyueFaceControllerLab : MonoBehaviour
    {
        public SkinnedMeshRenderer targetMesh;
        public float emotionLerpSpeed = 8f;
        public int preset = 2;                 // 0..3 = T0..T3
        public bool coordinator = true;        // G2c
        public bool closureGuard;              // candidate (G3), off = plain T2
        public float blinkOffsetMs;            // <= 0: shifts the sample phase relative to the frame (test only)
        public SuiyueEmotion currentEmotion = SuiyueEmotion.Neutral;
        public Action<SuiyueFaceControllerLab> onFrame;
        public Action<float> onBlinkFade;     // lab hook: the crease line fade material lives in the Editor lab


        // T0..T3: close / hold / open (ms), from the E1.2-C review
        public static readonly float[][] Presets = { new[] { 63f, 0f, 77f }, new[] { 50f, 10f, 100f }, new[] { 70f, 15f, 135f }, new[] { 90f, 20f, 150f } };
        static readonly string[] ShapeNames = { "Blink", "Blink_L", "Blink_R", "Eye_Smile", "Eye_Wide", "Brow_Up", "Brow_Angry", "Brow_Sad", "Mouth_A", "Mouth_I", "Mouth_U", "Mouth_E", "Mouth_O", "Mouth_Smile", "Mouth_Sad", "Mouth_Pout" };
        readonly int[] idxs = new int[16];
        public readonly float[] currentWeights = new float[16];   // smoothed (never overwritten by the coordinator)
        public readonly float[] targetWeights = new float[16];    // request

        // blink state
        float blinkTimer = -1f;
        public float BlinkWeight, EffectiveMs = -1f, FinalWide, HoldShiftMs; public bool GuardFired;
        float prevMaxB, holdShift;

        public void Bind(SkinnedMeshRenderer smr) { targetMesh = smr; for (int i = 0; i < 16; i++) idxs[i] = smr.sharedMesh.GetBlendShapeIndex(ShapeNames[i]); }
        public void BlinkOnce() { blinkTimer = 0f; prevMaxB = 0f; holdShift = 0f; GuardFired = false; }
        public void SetRequest(string name, float w) { for (int i = 0; i < 16; i++) if (ShapeNames[i] == name) targetWeights[i] = w; }
        /// <summary>Test harness only: put the smoothed state straight on the request (e.g. a long-standing Surprised).</summary>
        public void Snap() { for (int i = 1; i < 16; i++) currentWeights[i] = targetWeights[i]; blinkTimer = -1f; BlinkWeight = 0f; }
        public void ResetAll() { Array.Clear(currentWeights, 0, 16); Array.Clear(targetWeights, 0, 16); blinkTimer = -1f; BlinkWeight = 0f; currentEmotion = SuiyueEmotion.Neutral; }

        public void SetEmotion(SuiyueEmotion e)   // same table as official (only the entries this lab uses)
        {
            currentEmotion = e; Array.Clear(targetWeights, 0, 16);
            if (e == SuiyueEmotion.Surprised) { SetRequest("Eye_Wide", 85f); SetRequest("Brow_Up", 85f); SetRequest("Mouth_O", 75f); }
            else if (e == SuiyueEmotion.Happy) { SetRequest("Eye_Smile", 44f); SetRequest("Brow_Up", 8f); SetRequest("Mouth_Smile", 66f); }
        }

        static float Smoother(float x) { x = Mathf.Clamp01(x); return x * x * x * (x * (6f * x - 15f) + 10f); }
        public static float Curve(int preset, float ms)
        {
            var p = Presets[preset]; float c = p[0], h = p[1], o = p[2];
            if (ms <= 0f || ms >= c + h + o) return 0f;
            if (ms <= c) return 100f * Smoother(ms / c);
            if (ms <= c + h) return 100f;
            return 100f * (1f - Smoother(Mathf.Pow((ms - c - h) / o, 0.7f)));
        }
        public static float G2c(float smoothed, float blink) => smoothed * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.92f, blink / 100f)));

        void LateUpdate()
        {
            if (targetMesh == null) return;
            float dt = Time.deltaTime, blinkWeight = 0f; EffectiveMs = -1f;
            if (blinkTimer >= 0f)
            {
                blinkTimer += dt;
                var p = Presets[preset]; float total = p[0] + p[1] + p[2];
                float eff = blinkTimer * 1000f + blinkOffsetMs - holdShift;
                if (closureGuard && !GuardFired && prevMaxB < 99f && eff > p[0] + p[1])
                {
                    // the frame step jumped over the whole closed phase: hold ONE frame on the closed plateau and delay the rest by the skipped time
                    float target = p[0] + p[1] * 0.5f; if (p[1] <= 0f) target = p[0] - 1f; holdShift += eff - target; eff = target; GuardFired = true;
                }
                HoldShiftMs = holdShift;
                if (eff > total) { blinkTimer = -1f; }
                else { blinkWeight = Curve(preset, eff); EffectiveMs = eff; prevMaxB = Mathf.Max(prevMaxB, blinkWeight); }
            }
            BlinkWeight = blinkWeight;
            for (int i = 0; i < 16; i++)
            {
                int idx = idxs[i]; if (idx < 0) continue;
                float desired = targetWeights[i]; if (i == 0) desired = Mathf.Max(desired, blinkWeight);
                currentWeights[i] = i == 0 ? desired : Mathf.Lerp(currentWeights[i], desired, 1f - Mathf.Exp(-emotionLerpSpeed * dt));
                float write = currentWeights[i];
                if (i == 4) { write = coordinator ? G2c(currentWeights[i], blinkWeight) : currentWeights[i]; FinalWide = write; }
                targetMesh.SetBlendShapeWeight(idx, write);
            }
            onBlinkFade?.Invoke(blinkWeight);
            onFrame?.Invoke(this);
        }
    }
    public sealed class G3Runner : MonoBehaviour
    {
        public SuiyueFaceControllerLab ctl; public SkinnedMeshRenderer body; public Action<string, string, int> captureFn; public Action<int> finishFn; public string root = "Library/E12G3";
        StringBuilder csv; int frame; double start; float runStart; string runName = "";
        System.Random rnd; bool jitter; int fpsNom;

        void Start() { StartCoroutine(Safe(Go())); }

        IEnumerator Safe(IEnumerator e)
        {
            while (true)
            {
                object c; try { if (!e.MoveNext()) yield break; c = e.Current; }
                catch (Exception x) { Debug.LogError("[B3] G3 fail " + x); finishFn(1); yield break; }
                yield return c;
            }
        }

        IEnumerator Go()
        {
            for (int i = 0; i < 5; i++) yield return null;
            Debug.Log($"[B3] G3 in play mode: isPlaying {Application.isPlaying}, fixedDT {Time.fixedDeltaTime}, maxDT {Time.maximumDeltaTime}, vSync {QualitySettings.vSyncCount}");
            foreach (var line in File.ReadAllLines(root + "/plan.txt").Where(l => l.Trim().Length > 0 && !l.StartsWith("#")))
            {
                var j = line.Split('|'); yield return RunOne(j[0], j[1], int.Parse(j[2]), float.Parse(j[3], CultureInfo.InvariantCulture), j[4] == "1", j[5] == "1", j.Length > 6 ? j[6] : "F");
            }
            Debug.Log("[B3] G3 run done"); finishFn(0);
        }

        // events: (ms, action)
        static List<(float t, string a)> Scn(string s, out bool initSurprised)
        {
            initSurprised = false; var l = new List<(float, string)>();
            switch (s)
            {
                case "fix0": l.Add((0, "blink")); break;
                case "fix50": l.Add((-1, "wide50")); l.Add((0, "blink")); break;
                case "fix85": initSurprised = true; l.Add((0, "blink")); break;
                case "fix100": l.Add((-1, "wide100")); l.Add((0, "blink")); break;
                case "rise35": l.Add((0, "blink")); l.Add((35, "surprise")); break;
                case "drop130": initSurprised = true; l.Add((0, "blink")); l.Add((130, "neutral")); break;
                case "cancel50": initSurprised = true; l.Add((0, "blink")); l.Add((50, "neutral")); break;
                case "double": initSurprised = true; l.Add((0, "blink")); l.Add((300, "blink")); break;
                case "repeat150": initSurprised = true; l.Add((0, "blink")); l.Add((150, "blink")); break;
                default: throw new Exception("scn " + s);
            }
            return l;
        }

        IEnumerator RunOne(string name, string scn, int fps, float phase, bool guard, bool rec, string views)
        {
            runName = name; jitter = fps == 0; fpsNom = jitter ? 60 : fps; rnd = new System.Random(1234 + name.GetHashCode() % 1000);
            Application.targetFrameRate = rec ? -1 : fpsNom; QualitySettings.vSyncCount = 0; Time.captureFramerate = rec ? fpsNom : 0;
            ctl.ResetAll(); ctl.closureGuard = guard; ctl.coordinator = true; ctl.preset = 2; ctl.blinkOffsetMs = 0;
            var ev = Scn(scn, out var initS); foreach (var e in ev.Where(x => x.t < 0)) ctl.SetRequest("Eye_Wide", e.a == "wide50" ? 50f : 100f);
            if (initS) ctl.SetEmotion(SuiyueEmotion.Surprised); ctl.Snap();
            if (ev.Any(x => x.t < 0)) ctl.Snap();
            for (int i = 0; i < 8; i++) yield return null;      // let the frame pacing settle
            csv = new StringBuilder("frame,wall_ms,game_ms,dt_ms,unscaled_dt_ms,elapsed_ms,blink,req_wide,smoothed_wide,final_wide,rend_blink,rend_wide,hold_shift_ms,guard\n");
            string dir = null; if (rec) { dir = $"{root}/rec/{name}"; Directory.CreateDirectory(dir); }
            int ib = body.sharedMesh.GetBlendShapeIndex("Blink"), iw = body.sharedMesh.GetBlendShapeIndex("Eye_Wide");
            var pending = ev.Where(x => x.t >= 0).OrderBy(x => x.t).ToList(); int pi = 0; frame = 0; runStart = Time.time; start = Time.realtimeSinceStartupAsDouble;
            float dur = 0.72f; if (scn == "double") dur = 0.62f;
            ctl.onFrame = c =>
            {
                csv.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0},{1:F3},{2:F3},{3:F3},{4:F3},{5:F3},{6:F3},{7:F3},{8:F3},{9:F3},{10:F3},{11:F3},{12:F3},{13}", frame,
                    (Time.realtimeSinceStartupAsDouble - start) * 1000, (Time.time - runStart) * 1000, Time.deltaTime * 1000, Time.unscaledDeltaTime * 1000, c.EffectiveMs, c.BlinkWeight,
                    c.targetWeights[4], c.currentWeights[4], c.FinalWide, body.GetBlendShapeWeight(ib), body.GetBlendShapeWeight(iw), c.HoldShiftMs, c.GuardFired ? 1 : 0));
                if (rec) foreach (var v in views.Split(',')) captureFn(dir, v, frame);   // WaitForEndOfFrame never fires in batch mode, so capture right after the weights are written
            };
            while (Time.time - runStart < dur)
            {
                float t = (Time.time - runStart) * 1000f;
                while (pi < pending.Count && t >= pending[pi].t - 1e-3f)
                {
                    var a = pending[pi++].a;
                    if (a == "blink") { ctl.BlinkOnce(); ctl.blinkOffsetMs = -phase * (1000f / fpsNom); }
                    else if (a == "surprise") ctl.SetEmotion(SuiyueEmotion.Surprised);
                    else if (a == "neutral") ctl.SetEmotion(SuiyueEmotion.Neutral);
                }
                if (jitter) { int[] pool = { 0, 0, 0, 8, 12, 25, 45 }; int s = pool[rnd.Next(pool.Length)]; if (t > 90 && t < 110) s = 70; if (s > 0) Thread.Sleep(s); }
                yield return null;      // ctl.onFrame (end of the controller's LateUpdate) logs and, when recording, captures this frame
                frame++;
            }
            ctl.onFrame = null; Time.captureFramerate = 0;
            File.WriteAllText($"{root}/logs/{name}.csv", csv.ToString());
            Debug.Log($"[B3] G3 run {name} frames {frame}");
        }
    }
}
#endif
