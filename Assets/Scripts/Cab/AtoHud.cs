using System.Collections.Generic;
using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.UIElements;
using T = RailwayRenaissance.UI.Interact.InteractTheme;

namespace RailwayRenaissance.Cab
{
    // Edge-hugging HUD (Train Sim World layout, narrative restraint), nothing in the middle of the picture:
    //   top left      the work badge (CrewBadge), under it the objective and its distance, or in the prologue one instruction
    //   top right     next stop, speed limit (when the route supplies one) and signal, while driving
    //   bottom right  speed and brake pressure while driving, a compass while walking
    //   in the world  a star marker with live distance, drawn through walls and held at the screen edge, and the projected stop point
    // Data comes from CabEngineState (ATO values).
    public sealed class AtoHud : MonoBehaviour
    {
        public enum HudMode { Auto, Driving, Walking, Hidden }

        public static AtoHud Instance { get; private set; }
        public Transform markerTarget;
        public string objectiveTitle = "前往下一站", objectiveText = "";
        public string step = "", stepNote = "";          // tutorial: replaces the objective while set
        public float speedLimitKmh;                      // 0 = the route gives none, row hidden
        public string nextLimit = "";                    // the coming change, shown under the limit
        public float nextLimitKmh, nextLimitMetres;      // the same as numbers; 0 = no change ahead
        World.RailwayCorridorAlignment corridor;
        public bool limitFromRoute = true;               // fill the two above from the route data every frame
        CabSimulationDriver simulation; Research.CabAtoResearchDriver ato; Research.AtoRouteTask sample; Label nextLine;
        public bool showMarker = true;
        public HudMode mode = HudMode.Auto;

        CabEngineState state; CabRailMotion motion; AtoCameraViews views; Camera cam;
        VisualElement sheet, topLeft, topRight, gauges, compass, marker, markerArrow, signalDot, dial, pipeBar, cylinderBar, ring;
        Label title, sub, limitLine, signalLine, speedValue, pipeValue, cylinderValue, markerText;
        VisualElement limitRow, road; Label away; float roadFrom, covered; Transform roadTarget; string roadTitle; Icon roadIcon = Icon.Walk;
        readonly CrewBadge badge = new CrewBadge(); public CrewBadge Badge => badge;
        float speed, heading, bearing = float.NaN, arrived = 10f, limitChanged = 10f; int shownLimit;
        const float DialSize = 190f, CompassSize = 172f, TopSpeed = 120f;

        public static void SetObjective(string newTitle, string text, Transform marker = null)
        {
            if (Instance == null) return;
            Instance.objectiveTitle = newTitle; Instance.objectiveText = text; Instance.markerTarget = marker; Instance.step = ""; Instance.stepNote = "";
        }
        // one instruction at a time; call with an empty instruction to go back to the objective
        public static void SetStep(string instruction, string note = "") { if (Instance == null) return; Instance.step = instruction; Instance.stepNote = note; }

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }
        void OnDisable() { badge.Remove(); sheet?.Clear(); sheet = null; if (Application.isPlaying) CrewVitals.Save(); }

        void Start()
        {
            if (markerTarget == null)   // default demo objective: the saloon light switch
            {
                var panel = FindAnyObjectByType<SaloonHoloPanel>();
                if (panel != null) { markerTarget = panel.transform; objectiveTitle = "调整客舱灯光"; objectiveText = "走到端门旁的墙面开关处"; }
            }
            if (Application.isPlaying && GetComponent<StopMarker>() == null) gameObject.AddComponent<StopMarker>();
            // the sample chapter sets the objective in normal play; batch tests drive it themselves
            if (Application.isPlaying && !Application.isBatchMode && GetComponent<TrainStoryRunner>() == null) gameObject.AddComponent<TrainStoryRunner>();
        }

        void Build()
        {
            if (sheet != null && sheet.panel != null) return;
            sheet = InteractLayer.Sheet("hud", InteractLayer.Hud); sheet.Clear();

            badge.Build(sheet);
            // the current task hangs under the badge: a long capsule led by a round mark, the same star as the one out in the world
            topLeft = InteractGlass.Dress(T.Absolute(), 36f, 1.5f, true, InteractGlass.Frost, 22f); topLeft.style.left = CrewBadge.Centre - 36f; topLeft.style.top = CrewBadge.TaskTop; topLeft.style.right = StyleKeyword.Auto; topLeft.style.bottom = StyleKeyword.Auto;
            topLeft.style.minWidth = 380; topLeft.style.minHeight = 72; topLeft.style.justifyContent = Justify.Center; topLeft.style.paddingLeft = 82; topLeft.style.paddingRight = 34; topLeft.style.paddingTop = 8; topLeft.style.paddingBottom = 10; sheet.Add(topLeft); var badgePane = badge.Pane; badgePane.RegisterCallback<GeometryChangedEvent>(_ => topLeft.style.minWidth = badgePane.layout.xMax - (CrewBadge.Centre - 36f));
            topLeft.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D; var c = new Vector2(36f, topLeft.layout.height * .5f);
                T.Disc(p, c, 25f, T.Fade(T.Accent, .92f)); T.Ring(p, c, 30f, T.Fade(T.Text, .30f), 3f);
                T.Ring(p, c, 30f, T.Accent, 3f, -90f, -90f + 360f * Mathf.Min(covered, Mathf.Clamp01(arrived / .6f)));
                InteractGlyph.Draw(p, c, 13f, InteractGesture.Star, T.Edge);
            };
            title = T.Label("", T.Title + 2, T.Text, true); topLeft.Add(title); sub = T.Label("", T.Body, T.TextSoft); sub.style.marginTop = 2; topLeft.Add(sub);
            var way = T.Row(); way.style.alignItems = Align.Center; way.style.marginTop = 4; topLeft.Add(way);
            road = T.Box(); road.style.width = 250; road.style.height = 26; road.style.flexShrink = 0; way.Add(road); road.generateVisualContent += PaintRoad;
            away = T.Label("", T.Body + 2, T.Accent, true); away.style.marginLeft = 12; way.Add(away);

            // the line ahead: speed limit and signal, ranged right (the next stop is in the timetable at the top left)
            topRight = T.Absolute(); topRight.style.right = 40; topRight.style.top = 28; topRight.style.width = 340; topRight.style.alignItems = Align.FlexEnd; sheet.Add(topRight);
            var under = T.Streak(220f, 3f, true); under.style.marginBottom = 8; topRight.Add(under);
            VisualElement Row(string name, out Label value)
            {
                var r = T.Row(); r.style.height = 30; topRight.Add(r);
                var n = T.Label(name, T.Small, T.TextSoft); n.style.marginRight = 12; r.Add(n); var right = T.Row(); r.Add(right); value = T.Label("", T.Body + 2, T.Text, true); right.Add(value); return right;
            }
            limitRow = Row("限速", out limitLine).parent;
            nextLine = T.Label("", T.Small, T.Urgent); topRight.Add(nextLine);
            var sig = Row("信号", out signalLine); signalDot = T.Box(T.Good); signalDot.style.width = 18; signalDot.style.height = 18; signalDot.style.marginLeft = 10; T.Round(signalDot, 9f); sig.Add(signalDot);

            gauges = T.Row(); gauges.style.position = Position.Absolute; gauges.style.right = 40; gauges.style.bottom = 30; gauges.style.alignItems = Align.FlexEnd; sheet.Add(gauges);
            var brake = T.Row(); brake.style.marginRight = 22; brake.style.marginBottom = 10; brake.style.alignItems = Align.FlexEnd; gauges.Add(brake);
            VisualElement Bar(string name, out Label value)
            {
                var column = T.Box(); column.style.width = 62; column.style.alignItems = Align.Center; brake.Add(column);
                var track = T.Box(); track.style.width = 5; track.style.height = 96; track.style.justifyContent = Justify.FlexEnd; T.Round(track, 2.5f); track.style.backgroundColor = T.Fade(T.Text, .14f); column.Add(track);
                var fill = T.Box(T.Accent); fill.style.width = 5; T.Round(fill, 2.5f); track.Add(fill);
                value = T.Label("", T.Body, T.Text, true); value.style.marginTop = 6; column.Add(value); column.Add(T.Label(name, 14, T.TextSoft)); return fill;
            }
            pipeBar = Bar("列车管", out pipeValue); cylinderBar = Bar("制动缸", out cylinderValue);
            dial = T.Box(); dial.style.width = DialSize; dial.style.height = DialSize; dial.style.alignItems = Align.Center; dial.style.justifyContent = Justify.Center; gauges.Add(dial);
            dial.generateVisualContent += PaintDial;
            speedValue = T.Label("0", 64, T.Text, true); dial.Add(speedValue); dial.Add(T.Label("km/h", T.Small, T.TextSoft));

            compass = InteractGlass.Dress(T.Absolute(), CompassSize * .5f, .85f); compass.style.right = 32; compass.style.bottom = 28; compass.style.left = StyleKeyword.Auto; compass.style.top = StyleKeyword.Auto; compass.style.width = CompassSize; compass.style.height = CompassSize; sheet.Add(compass);
            var rose = T.Fill(); compass.Add(rose); rose.name = "rose"; rose.generateVisualContent += PaintCompass;
            foreach (var name in new[] { "车头", "车尾" }) { var l = T.Label(name, T.Small, T.Text, true); l.name = name; l.style.position = Position.Absolute; l.style.width = 40; l.style.unityTextAlign = TextAnchor.MiddleCenter; compass.Add(l); }

            marker = T.Absolute(); marker.style.width = 0; marker.style.height = 0; sheet.Add(marker);
            ring = T.Absolute(); ring.style.left = -26; ring.style.top = -26; ring.style.width = 52; ring.style.height = 52; marker.Add(ring);
            ring.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D; var c = new Vector2(26, 26);
                T.Glow(p, c, 15f, T.Accent, 1f); InteractGlyph.Draw(p, c, 19f, InteractGesture.Star, T.Edge); InteractGlyph.Draw(p, c, 15f, InteractGesture.Star, T.Text);
                for (int i = 0; i < 4; i++) T.Ring(p, c, 23f, T.Accent, 2f, i * 90f + 20f, i * 90f + 70f);
            };
            markerArrow = T.Absolute(); markerArrow.style.left = -40; markerArrow.style.top = -40; markerArrow.style.width = 80; markerArrow.style.height = 80; marker.Add(markerArrow);
            markerArrow.generateVisualContent += ctx => T.Head(ctx.painter2D, new Vector2(40, 3), Vector2.down, 14f, T.Accent);
            var tag = T.Box(); tag.style.position = Position.Absolute; tag.style.left = -60; tag.style.width = 120; tag.style.top = 28; tag.style.alignItems = Align.Center; marker.Add(tag);
            markerText = T.Label("", T.Body, T.Text, true); T.Pad(markerText, 6, 1); tag.Add(markerText);
        }

        void LateUpdate()
        {
            if (cam == null) cam = Camera.main; if (cam == null) return;
            if (state == null) state = FindAnyObjectByType<CabEngineState>();
            if (motion == null) motion = FindAnyObjectByType<CabRailMotion>();
            if (views == null) views = FindAnyObjectByType<AtoCameraViews>();
            var m = mode;
            if (m == HudMode.Auto) m = views == null || views.Driving ? HudMode.Driving : views.Walking ? HudMode.Walking : HudMode.Hidden;
            if (limitFromRoute) ReadLimit();
            Refresh(cam, m);
        }

        // Speed limits come from the route the automatic driver is following; without one, from the posted limits of the corridor
        // the train is on; on the test line, from the standard 900 m test route (43 km/h, 65 from 250 m, 36 from 650 m).
        public void ReadLimit()
        {
            if (simulation == null) simulation = FindAnyObjectByType<CabSimulationDriver>();
            if (ato == null && simulation != null) ato = simulation.GetComponent<Research.CabAtoResearchDriver>();
            double at;
            if (simulation != null && simulation.Model != null) at = simulation.Model.State.PositionM;
            else if (motion != null) at = motion.Station;
            else { speedLimitKmh = 0f; nextLimit = ""; nextLimitKmh = 0f; return; }
            var route = ato != null ? ato.ActiveTask : null;
            if (route == null && CorridorLimit(at)) return;
            if (route == null) route = sample ?? (sample = Research.AtoRouteTask.Standard(0));
            speedLimitKmh = (float)(route.LimitAt(at) * 3.6);
            bool change = route.NextChange(at, out var ahead, out var limit);
            nextLimit = change ? "下一限速 " + Mathf.RoundToInt((float)limit * 3.6f) + " · " + Dist((float)ahead) : "";
            nextLimitKmh = change ? (float)limit * 3.6f : 0f; nextLimitMetres = change ? (float)ahead : 0f;
        }

        // The corridor's own posted limit here, and the next different one in the direction of travel.
        bool CorridorLimit(double at)
        {
            if (motion == null || motion.Track == null || !motion.Track.IsCustom) return false;
            if (corridor == null) corridor = FindAnyObjectByType<World.RailwayCorridorAlignment>();
            if (corridor == null) return false;
            corridor.EnsureBuilt();
            var parts = corridor.Segments;
            if (parts == null || parts.Count == 0) return false;
            double from = corridor.RangeStart; int i = 0;
            while (i < parts.Count - 1 && at >= from + parts[i].length) from += parts[i++].length;
            float Posted(int n) => parts[n].postedSpeedLimitKph > 0f ? parts[n].postedSpeedLimitKph : 50f;
            speedLimitKmh = Posted(i);
            var s = simulation != null && simulation.Model != null ? simulation.Model.State : null;
            bool back = s != null && (s.SpeedMps < -.1 || s.SpeedMps <= .1 && s.ActiveDirection < 0);
            nextLimit = ""; nextLimitKmh = nextLimitMetres = 0f;
            double edge = back ? from : from + parts[i].length;
            for (int j = back ? i - 1 : i + 1; j >= 0 && j < parts.Count; j += back ? -1 : 1)
            {
                if (!Mathf.Approximately(Posted(j), speedLimitKmh))
                {
                    nextLimitKmh = Posted(j); nextLimitMetres = (float)System.Math.Abs(edge - at);
                    nextLimit = "下一限速 " + Mathf.RoundToInt(nextLimitKmh) + " · " + Dist(nextLimitMetres);
                    break;
                }
                edge += back ? -parts[j].length : parts[j].length;
            }
            return true;
        }

        public void Refresh(Camera c, HudMode m)
        {
            cam = c; Build();
            if (state == null) state = FindAnyObjectByType<CabEngineState>();
            if (motion == null) motion = FindAnyObjectByType<CabRailMotion>();
            float d = state != null ? state.DistanceToNextStation : 0f;
            speed = state != null ? Mathf.Abs(state.CurrentSpeedKmh) : 0f;
            bool tutorial = !string.IsNullOrEmpty(step);
            float toTarget = markerTarget != null ? Vector3.Distance(cam.transform.position, markerTarget.position) : -1f;

            if (Application.isPlaying) CrewVitals.Tick(Time.deltaTime);
            badge.Show(m != HudMode.Hidden, isActiveAndEnabled && !InteractEase.Instant ? Mathf.Min(Time.unscaledDeltaTime, .05f) : 0f, state);
            topLeft.style.display = m == HudMode.Hidden || badge.Editing || DriveGuideView.Showing ? DisplayStyle.None : DisplayStyle.Flex;   // the driving guide takes the task's place
           
            topLeft.MarkDirtyRepaint();
            var headline = tutorial ? step : objectiveTitle; if (title.text != headline) { title.text = headline; arrived = 0f; }
            // a new objective slides in with a flare down the side; the second line follows
            arrived += isActiveAndEnabled ? Mathf.Min(Time.unscaledDeltaTime, .05f) : 10f;
            float first = InteractEase.Stagger(arrived, 0, 0f, .45f), second = InteractEase.Stagger(arrived, 1, .12f, .45f);
            title.style.opacity = first; title.style.translate = new Translate((1f - InteractEase.Back(first)) * -60f, 0f);
            sub.style.opacity = second; sub.style.translate = new Translate((1f - InteractEase.Back(second)) * -60f, 0f);
            // somewhere to go: a road with the walker (or the train) on it; otherwise the words of the task
            bool aimed = markerTarget != null && m == HudMode.Walking, route = !tutorial && (aimed || string.IsNullOrEmpty(objectiveText));
            float metres = aimed ? toTarget : d;
            if (route)
            {
                if (roadTarget != markerTarget || roadTitle != headline) { roadTarget = markerTarget; roadTitle = headline; roadFrom = 0f; }
                roadFrom = Mathf.Max(roadFrom, metres); covered = roadFrom > .5f ? Mathf.Clamp01(1f - metres / roadFrom) : 0f;
                roadIcon = aimed ? Icon.Walk : Icon.Cab; away.text = Dist(metres); road.MarkDirtyRepaint();
            }
            else covered = 1f;
            road.parent.style.display = route ? DisplayStyle.Flex : DisplayStyle.None;
            sub.text = tutorial ? stepNote : route ? "" : markerTarget != null ? objectiveText + " · " + Dist(toTarget) : objectiveText;
            sub.style.display = string.IsNullOrEmpty(sub.text) ? DisplayStyle.None : DisplayStyle.Flex;

            bool driving = m == HudMode.Driving;
            topRight.style.display = driving ? DisplayStyle.Flex : DisplayStyle.None;
            gauges.style.display = driving ? DisplayStyle.Flex : DisplayStyle.None;
            compass.style.display = m == HudMode.Walking ? DisplayStyle.Flex : DisplayStyle.None;
            if (driving && state != null)
            {
                limitRow.style.display = speedLimitKmh > 0f ? DisplayStyle.Flex : DisplayStyle.None; limitLine.text = Mathf.RoundToInt(speedLimitKmh) + " km/h";
                nextLine.style.display = speedLimitKmh > 0f && !string.IsNullOrEmpty(nextLimit) ? DisplayStyle.Flex : DisplayStyle.None; nextLine.text = nextLimit;
                var aspect = state.CurrentSignalAspect;
                signalLine.text = aspect == CabSignalAspect.Green ? "绿灯" : aspect == CabSignalAspect.Yellow ? "黄灯" : aspect == CabSignalAspect.RedYellow ? "双黄" : "红灯";
                signalDot.style.backgroundColor = aspect == CabSignalAspect.Green ? T.Good : aspect == CabSignalAspect.Red ? T.Missed : T.Urgent;
                speedValue.text = Mathf.RoundToInt(speed).ToString();
                speedValue.style.color = speedLimitKmh > 0f && speed > speedLimitKmh + 1f ? T.Urgent : T.Text;
                pipeValue.text = Mathf.RoundToInt(state.BrakePipeKpa).ToString(); pipeBar.style.height = 96f * Mathf.Clamp01(state.BrakePipeKpa / 600f);
                cylinderValue.text = Mathf.RoundToInt(state.BrakeCylinderKpa).ToString(); cylinderBar.style.height = 96f * Mathf.Clamp01(state.BrakeCylinderKpa / 400f);
                dial.MarkDirtyRepaint();
                // a new limit announces itself
                int now = Mathf.RoundToInt(speedLimitKmh); if (now != shownLimit) { shownLimit = now; limitChanged = 0f; }
                limitChanged += isActiveAndEnabled ? Mathf.Min(Time.unscaledDeltaTime, .05f) : 10f;
                float pop = InteractEase.Instant ? 0f : Mathf.Max(0f, 1f - limitChanged / .9f);
                limitLine.style.scale = new Scale(Vector2.one * (1f + .7f * pop * pop)); limitLine.style.color = Color.Lerp(T.Text, T.Urgent, pop);
            }
            if (m == HudMode.Walking) Compass();
            Marker(m);
        }

        void PaintRoad(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D; const float From = 13f, To = 232f, Y = 13f; float at = Mathf.Lerp(From, To, covered);
            for (float x = at + 16f; x < To - 8f; x += 11f) T.Disc(p, new Vector2(x, Y), 2f, T.Fade(T.Text, .55f));
            if (at > From + 4f) T.Poly(p, new[] { new Vector2(From, Y), new Vector2(at, Y) }, T.Accent, 4f);
            // the flag at the end
            T.Poly(p, new[] { new Vector2(To + 2f, Y + 10f), new Vector2(To + 2f, Y - 11f) }, T.Text, 2.4f);
            p.fillColor = T.Accent; p.BeginPath(); p.MoveTo(new Vector2(To + 3f, Y - 11f)); p.LineTo(new Vector2(To + 16f, Y - 6.5f)); p.LineTo(new Vector2(To + 3f, Y - 2f)); p.ClosePath(); p.Fill();
            T.Disc(p, new Vector2(at, Y), 12.5f, T.Text); InteractIcon.Draw(p, new Vector2(at, Y), 8.5f, roadIcon, T.Edge, 2f);
        }

        void Compass()
        {
            // bearings are measured against the train: its nose points along -Z of the vehicle
            var nose = motion != null && motion.Vehicle != null ? motion.Vehicle.TransformDirection(Vector3.back) : Vector3.back;
            var look = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            heading = Vector3.SignedAngle(look, nose, Vector3.up);
            bool guided = DriveGuideView.Showing && DriveGuideView.HasTarget, aimed = guided || markerTarget != null && !DriveGuideView.Showing;
            var goal = guided ? DriveGuideView.TargetPosition : markerTarget != null ? markerTarget.position : Vector3.zero;
            bearing = aimed ? Vector3.SignedAngle(look, Vector3.ProjectOnPlane(goal - cam.transform.position, Vector3.up), Vector3.up) : float.NaN;
            foreach (var l in compass.Query<Label>().ToList())
            {
                var at = On(CompassSize, l.name == "车头" ? heading : heading + 180f, 52f);
                l.style.left = at.x - 20f; l.style.top = at.y - 10f; l.style.color = l.name == "车头" ? T.Accent : T.TextSoft;
            }
            compass.Q("rose").MarkDirtyRepaint();
        }

        static Vector2 On(float size, float degrees, float radius) { float a = degrees * Mathf.Deg2Rad; return new Vector2(size * .5f + Mathf.Sin(a) * radius, size * .5f - Mathf.Cos(a) * radius); }

        // a dial of the train as seen by the walker: ticks and the train itself turn, the walker's arrow stays, the star is the objective
        void PaintCompass(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D; var c = Vector2.one * CompassSize * .5f; const float Rim = 75f;
            for (int i = 0; i < 36; i++) T.Poly(p, new[] { On(CompassSize, heading + i * 10f, Rim), On(CompassSize, heading + i * 10f, i % 9 == 0 ? Rim - 9f : Rim - 4f) }, new Color(1f, 1f, 1f, i % 9 == 0 ? .85f : .38f), 1.6f);
            // the train: two cars either side of the walker, a chevron at the nose
            Vector2 At(float along) => On(CompassSize, along < 0f ? heading + 180f : heading, Mathf.Abs(along));
            T.Poly(p, new[] { At(19f), At(34f) }, T.Fade(T.Accent, .95f), 11f);
            T.Poly(p, new[] { At(-19f), At(-34f) }, T.Fade(T.Text, .45f), 11f);
            var forward = (At(40f) - c).normalized; T.Head(p, c + forward * 44f, forward, 9f, T.Accent);
            T.Disc(p, c, 15f, T.Fade(T.Shade, .35f));
            T.Head(p, c + new Vector2(0f, -12f), Vector2.down, 22f, T.Text);                       // the walker, always up
            if (!float.IsNaN(bearing)) { var at = On(CompassSize, bearing, Rim + 3f); T.Glow(p, at, 9f, T.Accent, 1f); InteractGlyph.Draw(p, at, 13f, InteractGesture.Star, T.Edge); InteractGlyph.Draw(p, at, 10f, InteractGesture.Star, T.Accent); }
        }

        void PaintDial(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D; var c = Vector2.one * DialSize * .5f;
            T.Ring(p, c, 84f, T.Fade(T.Text, .16f), 3f, 135f, 405f);
            float end = 135f + 270f * Mathf.Clamp01(speed / TopSpeed);
            bool over = speedLimitKmh > 0f && speed > speedLimitKmh + 1f;
            // the arc runs from periwinkle into aqua and ends in a point of light
            for (float a = 135f; a < end - .5f; a += 6f) T.Ring(p, c, 84f, over ? T.Urgent : Color.Lerp(T.Accent2, T.Accent, Mathf.InverseLerp(135f, end, a)), 5f, a, Mathf.Min(end, a + 6.6f));
            { float a = end * Mathf.Deg2Rad; var tip = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 84f; T.Glow(p, tip, 7f, over ? T.Urgent : T.Accent, 1f); T.Disc(p, tip, 5f, T.Text); }
            for (int i = 0; i <= 12; i++)
            {
                float a = (135f + 270f * i / 12f) * Mathf.Deg2Rad; var u = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                T.Poly(p, new[] { c + u * 75f, c + u * (i % 2 == 0 ? 68f : 72f) }, T.Fade(T.Text, .5f), 1.5f);
            }
            if (speedLimitKmh > 0f)
            {
                float a = (135f + 270f * Mathf.Clamp01(speedLimitKmh / TopSpeed)) * Mathf.Deg2Rad; var u = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                T.Head(p, c + u * 84f, -u, 13f, T.Urgent);
            }
        }

        static string Dist(float m) => m >= 1000f ? (m / 1000f).ToString("0.0") + " km" : Mathf.RoundToInt(m) + " m";

        void Marker(HudMode m)
        {
            bool on = showMarker && markerTarget != null && !DriveGuideView.Showing && m != HudMode.Hidden && !ChoiceCard.Open && !FlowChartView.Open && !InteractPanel.ModalShown;
            float dist = on ? Vector3.Distance(cam.transform.position, markerTarget.position) : 0f;
            if (on && dist < 1.6f) on = false;                       // close enough: the anchored action prompt takes over
            marker.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; if (!on) return;
            var size = InteractLayer.Size(sheet);
            var v = cam.WorldToViewportPoint(markerTarget.position);
            var at = new Vector2(v.x * size.x, (1f - v.y) * size.y);
            var centre = size * .5f;
            if (v.z < 0f) { at = centre - (at - centre); if ((at - centre).sqrMagnitude < 1f) at = centre + Vector2.up; at = centre + (at - centre).normalized * size.x; }
            var min = new Vector2(70f, 160f); var max = new Vector2(size.x - 150f, size.y - 240f);          // clear of the button rail and the compass
            bool off = v.z < 0f || at.x < min.x || at.x > max.x || at.y < min.y || at.y > max.y;
            if (off)
            {
                // slide along the line from the centre until it sits on the border
                var d = at - centre; float k = 1f;
                if (d.x > 0) k = Mathf.Min(k, (max.x - centre.x) / d.x); else if (d.x < 0) k = Mathf.Min(k, (min.x - centre.x) / d.x);
                if (d.y > 0) k = Mathf.Min(k, (max.y - centre.y) / d.y); else if (d.y < 0) k = Mathf.Min(k, (min.y - centre.y) / d.y);
                at = centre + d * k;
                markerArrow.style.rotate = new Rotate(Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg);
            }
            markerArrow.style.display = off ? DisplayStyle.Flex : DisplayStyle.None;
            marker.style.left = at.x; marker.style.top = at.y; markerText.text = Dist(dist);
        }

        // review captures
        public void ClearPreview() { sheet?.Clear(); sheet = null; }
    }
}
