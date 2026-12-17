using System.Collections.Generic;
using RailwayRenaissance.Operations;
using RailwayRenaissance.Quests;
using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.UIElements;
using T = RailwayRenaissance.UI.Interact.InteractTheme;

namespace RailwayRenaissance.World
{
    // The 3D day. Once the player is on foot the sky runs on its own: one day in `director.dayMinutes` real minutes (27) while
    // walking, and near real time while driving (`cabDayMinutes` in the timetable settings, 1.5× real time), so a 20-minute run in the
    // timetable takes about as long as it does in the cab.
    //
    // To speed it up, sit on a platform bench (director.waitSpots): wait an hour or until the next part of the day. The wait is a
    // short time-lapse: the edges of the picture darken and close in like a film, a station clock face spins with an arc for the time
    // passed, the sky and its lights run forward on an ease (slow start, fast middle, gentle stop), and a clock ticks faster as it
    // goes. Passengers keep arriving meanwhile. E, Space or Esc hurries it to the end. The world takes no input while it runs.
    // Waiting stops at `director.waitUntil` (21:30): the night is closed on the duty-room sofa, which turns GameData's day.
    public sealed partial class WorldQuestRunner
    {
        static readonly (float hour, string word)[] DayParts = { (6.5f, "早班"), (9.5f, "上午"), (12.5f, "午后"), (17f, "傍晚"), (20f, "入夜") };

        bool clockStarted, waiting, appliedWalking;
        float waitFrom, waitTo, waitAge, waitLength, waitFade, lastTick;
        bool waitDone;
        VisualElement lapse; Label lapseTime, lapseSpan;
        InteractPanel lapseBlock;
        static AudioClip tickClip; AudioSource tickSource;

        void StartClock()
        {
            if (clockStarted || bridge.Atmosphere == null) return;
            clockStarted = true;
            appliedWalking = bridge.IsWorldWalking;
            bridge.Atmosphere.SetAutoAdvance(true, DayMinutesNow());
        }

        float DayMinutesNow() => Mathf.Max(1f, bridge.IsWorldWalking ? WorldQuests.Director.dayMinutes : LineOperations.Settings.cabDayMinutes);

        // on foot and in the cab the day runs at different paces; the player's own sky toggle is left as it is
        void UpdateClockPace()
        {
            if (!clockStarted || waiting || bridge.Atmosphere == null || appliedWalking == bridge.IsWorldWalking) return;
            appliedWalking = bridge.IsWorldWalking;
            bridge.Atmosphere.SetAutoAdvance(bridge.Atmosphere.AutoAdvance, DayMinutesNow());
        }

        // a bench was used: offer an hour, the next part of the day, or nothing
        bool TryWait(CorridorInteractableAnchor a)
        {
            if (a == null || !a.anchorId.StartsWith("wait_", System.StringComparison.Ordinal)) return false;
            var atmos = bridge.Atmosphere; if (atmos == null) return true;
            float now = atmos.Hour, limit = WorldQuests.Director.waitUntil;
            if (now >= limit - .1f || now < 5f) { Say("候车长椅", "天已经黑了，回值班室沙发结算今天吧。"); return true; }

            var targets = new List<float>(); var options = new List<ChoiceOption>();
            targets.Add(Mathf.Min(now + 1f, limit)); options.Add(new ChoiceOption { word = "等一小时" });
            // the next train from this platform is the most useful thing to wait for
            string st = a.anchorId.Substring(5);
            var next = LineOperations.NextFrom(st, now);
            if (next != null && next.dep - 10f / 60f > now + .25f && next.dep <= limit)
            { targets.Add(next.dep - 10f / 60f); options.Add(new ChoiceOption { word = "等到下一班" }); }
            foreach (var (hour, word) in DayParts)
                if (hour > now + 1.05f && hour <= limit) { targets.Add(hour); options.Add(new ChoiceOption { word = "等到" + word }); break; }
            options.Add(new ChoiceOption { word = "不等了" });
            string line = next != null ? $"，下一班 {next.id} 次 {LineOperations.Clock(next.dep)}" : "";
            ChoiceCard.Show($"坐在长椅上，要等多久？（现在 {LineOperations.Clock(now)}{line}）", options, 15f, index =>
            {
                if (index < 0 || index >= targets.Count) return;
                BeginWait(targets[index]);
            });
            return true;
        }

        void BeginWait(float to)
        {
            var atmos = bridge.Atmosphere; if (atmos == null) return;
            waitFrom = atmos.Hour; waitTo = Mathf.Max(waitFrom + .05f, to);
            float hours = waitTo - waitFrom;
            waitLength = Mathf.Clamp(1.4f + hours * .55f, 1.8f, 4.2f);   // an hour ≈ 2 s, half a day ≈ 4 s
            waitAge = 0f; waitFade = 0f; waitDone = false; lastTick = waitFrom;
            waiting = true; Busy = true;
            atmos.AutoAdvance = false;
            BuildLapse();
        }

        void UpdateWait(float dt)
        {
            if (!waiting) return;
            var atmos = bridge.Atmosphere;
            if (atmos == null || !bridge.IsWorldWalking) { EndWait(); return; }

            // E, Space or Esc (or screen tap on touch-only mobile): hurry to the end
            var kb = UnityEngine.InputSystem.Keyboard.current;
            bool touchSkip = CorridorMobileGamepadInput.IsTouchOnlyMode &&
                             UnityEngine.InputSystem.Touchscreen.current != null &&
                             UnityEngine.InputSystem.Touchscreen.current.primaryTouch.press.wasPressedThisFrame;
            if (!waitDone && (touchSkip || (kb != null && (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))))
                waitLength = Mathf.Min(waitLength, waitAge + .45f);

            if (!waitDone)
            {
                waitFade = Mathf.MoveTowards(waitFade, 1f, dt / .45f);
                waitAge += dt;
                float u = Mathf.Clamp01(waitAge / waitLength);
                float e = u * u * u * (u * (u * 6f - 15f) + 10f);   // smootherstep: slow start, fast middle, gentle stop
                float h = Mathf.Lerp(waitFrom, waitTo, e);
                atmos.SetHour(h);
                Tick(h, u);
                if (u >= 1f)
                {
                    waitDone = true;
                    atmos.SetHour(waitTo);
                    Say("候车长椅", "坐了一会儿，已经 " + LineOperations.Clock(waitTo) + " 了。");
                }
            }
            else
            {
                waitFade = Mathf.MoveTowards(waitFade, 0f, dt / .55f);
                if (waitFade <= 0f) { EndWait(); return; }
            }
            DressLapse(atmos.Hour);
        }

        void EndWait()
        {
            waiting = false; Busy = false;
            if (bridge.Atmosphere != null) bridge.Atmosphere.SetAutoAdvance(true, DayMinutesNow());
            lapse?.RemoveFromHierarchy(); lapse = null;
            lapseBlock?.Remove(); lapseBlock = null;
        }

        // ---------------------------------------------------------------- the time-lapse picture
        void BuildLapse()
        {
            lapse?.RemoveFromHierarchy();
            // an empty blocking window keeps the world from taking input; it is not seen
            lapseBlock?.Remove();
            lapseBlock = new InteractPanel(PanelDock.Center, 1f).Window(() => { }, false);
            var sheet = InteractLayer.Sheet("modals", InteractPanel.ModalLayer);
            for (VisualElement e = lapseBlock.Body; e != null; e = e.parent)
                if (e.parent == sheet) { e.style.opacity = 0f; break; }

            lapse = T.Fill(); lapse.pickingMode = PickingMode.Ignore; lapse.style.opacity = 0f;
            lapse.generateVisualContent += DrawLapse;
            lapseTime = T.Label("", T.Big, T.Text, true); lapseTime.style.position = Position.Absolute; lapseTime.style.left = 0; lapseTime.style.right = 0;
            lapseTime.style.top = Length.Percent(37f); lapseTime.style.unityTextAlign = TextAnchor.MiddleCenter;
            lapseSpan = T.Label("", T.Small, T.TextSoft); lapseSpan.style.position = Position.Absolute; lapseSpan.style.left = 0; lapseSpan.style.right = 0;
            lapseSpan.style.top = Length.Percent(44f); lapseSpan.style.unityTextAlign = TextAnchor.MiddleCenter;
            lapse.Add(lapseTime); lapse.Add(lapseSpan);
            InteractLayer.Sheet("timelapse", InteractPanel.ModalLayer - 1).Add(lapse);
        }

        void DressLapse(float hour)
        {
            if (lapse == null) return;
            float f = waitFade * waitFade * (3f - 2f * waitFade);
            lapse.style.opacity = f;
            lapseTime.text = LineOperations.Clock(hour);
            string skipTip = CorridorMobileGamepadInput.IsTouchOnlyMode ? "轻触跳过" : "按 E 跳过";
            lapseSpan.text = waitDone ? "" : $"{LineOperations.Clock(waitFrom)} → {LineOperations.Clock(waitTo)}　{skipTip}";
            lapse.MarkDirtyRepaint();
        }

        void DrawLapse(MeshGenerationContext ctx)
        {
            if (lapse == null) return;
            float w = lapse.layout.width, h = lapse.layout.height; if (!(w > 10f)) return;
            var atmos = bridge.Atmosphere; float hour = atmos != null ? atmos.Hour : waitTo;
            float u = Mathf.Clamp01(waitAge / Mathf.Max(.01f, waitLength)), speed = Mathf.Sin(u * Mathf.PI);   // how fast time runs now
            var shade = new Color(.03f, .04f, .12f, 1f);

            // film bars close in from top and bottom
            float bar = h * .075f;
            var mesh = ctx.Allocate(8, 12);
            void V(float x, float y, float a) => mesh.SetNextVertex(new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = T.Fade(shade, a) });
            V(0, 0, .92f); V(w, 0, .92f); V(w, bar, .92f); V(0, bar, .92f);
            V(0, h - bar, .92f); V(w, h - bar, .92f); V(w, h, .92f); V(0, h, .92f);
            foreach (var i in new ushort[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 }) mesh.SetNextIndex(i);

            // the edges darken: four soft gradients, deeper while time runs fastest
            float edge = Mathf.Min(w, h) * .34f, dark = .48f + .22f * speed;
            Edge(ctx, new Vector2(0, bar), new Vector2(w, bar), new Vector2(0, bar + edge), new Vector2(w, bar + edge), dark, shade);
            Edge(ctx, new Vector2(0, h - bar), new Vector2(w, h - bar), new Vector2(0, h - bar - edge), new Vector2(w, h - bar - edge), dark, shade);
            Edge(ctx, new Vector2(0, bar), new Vector2(0, h - bar), new Vector2(edge * 1.3f, bar), new Vector2(edge * 1.3f, h - bar), dark, shade);
            Edge(ctx, new Vector2(w, bar), new Vector2(w, h - bar), new Vector2(w - edge * 1.3f, bar), new Vector2(w - edge * 1.3f, h - bar), dark, shade);

            // a station clock face above the time
            var p = ctx.painter2D; var c = new Vector2(w * .5f, h * .25f); float r = Mathf.Min(w, h) * .085f;
            T.Disc(p, c, r + 6f, T.Fade(shade, .55f));
            T.Ring(p, c, r, T.Fade(T.Text, .85f), 2.2f);
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2f; var d = new Vector2(Mathf.Sin(a), -Mathf.Cos(a));
                T.Poly(p, new[] { c + d * (r - (i % 3 == 0 ? 11f : 6f)), c + d * (r - 2f) }, T.Fade(T.Text, .8f), i % 3 == 0 ? 2.4f : 1.4f);
            }
            // the arc of time passed, from where the wait began
            float startDeg = Mathf.Repeat(waitFrom, 12f) / 12f * 360f, nowDeg = startDeg + (hour - waitFrom) / 12f * 360f;
            if (nowDeg > startDeg + .5f) T.Ring(p, c, r + 10f, T.Accent, 3.2f, startDeg - 90f, nowDeg - 90f);
            float hourA = Mathf.Repeat(hour, 12f) / 12f * Mathf.PI * 2f, minA = Mathf.Repeat(hour, 1f) * Mathf.PI * 2f;
            T.Poly(p, new[] { c, c + new Vector2(Mathf.Sin(hourA), -Mathf.Cos(hourA)) * r * .52f }, T.Text, 3.6f);
            T.Poly(p, new[] { c, c + new Vector2(Mathf.Sin(minA), -Mathf.Cos(minA)) * r * .82f }, T.Fade(T.Text, .9f), 2.2f);
            T.Node(p, c, 3.5f, T.Accent);
            // light trails round the face, longer while it runs fast
            if (speed > .05f) T.Orbit(p, c, r * 1.55f, T.Accent2, -nowDeg * .5f, .25f + .55f * speed);
        }

        static void Edge(MeshGenerationContext ctx, Vector2 a0, Vector2 a1, Vector2 b0, Vector2 b1, float alpha, Color shade)
        {
            var mesh = ctx.Allocate(4, 6);
            mesh.SetNextVertex(new Vertex { position = new Vector3(a0.x, a0.y, Vertex.nearZ), tint = T.Fade(shade, alpha) });
            mesh.SetNextVertex(new Vertex { position = new Vector3(a1.x, a1.y, Vertex.nearZ), tint = T.Fade(shade, alpha) });
            mesh.SetNextVertex(new Vertex { position = new Vector3(b1.x, b1.y, Vertex.nearZ), tint = T.Fade(shade, 0f) });
            mesh.SetNextVertex(new Vertex { position = new Vector3(b0.x, b0.y, Vertex.nearZ), tint = T.Fade(shade, 0f) });
            foreach (var i in new ushort[] { 0, 1, 2, 0, 2, 3 }) mesh.SetNextIndex(i);
        }

        // a clock tick every quarter of an hour of the day, quicker and a touch higher as time runs faster
        void Tick(float hour, float u)
        {
            if (hour - lastTick < .25f) return;
            lastTick = hour;
            if (tickSource == null) { tickSource = gameObject.AddComponent<AudioSource>(); tickSource.playOnAwake = false; tickSource.spatialBlend = 0f; tickSource.volume = .35f; }
            tickSource.pitch = 1f + Mathf.Sin(u * Mathf.PI) * .35f;
            tickSource.PlayOneShot(TickClip(), GameData.EffectsLevel);
        }

        static AudioClip TickClip()
        {
            if (tickClip != null) return tickClip;
            const int rate = 22050; int n = rate / 20; var data = new float[n];
            for (int i = 0; i < n; i++) { float t = i / (float)rate; data[i] = Mathf.Sin(2f * Mathf.PI * 2400f * t) * Mathf.Exp(-t * 140f) * .5f; }
            tickClip = AudioClip.Create("WaitTick", n, 1, rate, false); tickClip.SetData(data, 0); return tickClip;
        }
    }
}
