using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.UIElements;
using T = RailwayRenaissance.UI.Interact.InteractTheme;

namespace RailwayRenaissance.Cab
{
    public enum OverspeedLevel { None, Ahead, Notice, Alarm, Danger }

    // The cab's overspeed equipment and what comes of ignoring it. It only warns, in every driving mode: it never touches a control
    // (DrivingAssist decides about stepping in). Stages follow cab practice: a chime for a limit coming up too fast, a chime and an
    // amber lamp just over, a two-tone alarm further over, a fast siren with screeching wheels when the train may leave the rails.
    // Running on past that builds up a risk which, when full, derails or overturns the train (CabDerailment).
    // Straight line: the risk comes from how far over the limit; on a curve the sideways pull v²/R adds to it.
    public sealed class CabOverspeed : MonoBehaviour
    {
        const float NoticeOver = 2f, AlarmOver = 7f, DangerOver = 15f, DangerRatio = 1.3f;
        const float DerailRatio = 1.45f, DerailOver = 18f, OverturnRatio = 1.7f;
        const float CurveLimit = 1.6f, CurveOverturn = 2.6f;              // m/s² of sideways pull the cant does not take up

        static CabOverspeed instance;
        public static OverspeedLevel Level => instance != null ? instance.level : OverspeedLevel.None;
        public static float Risk => instance != null ? instance.risk : 0f;

        public static void Ensure(AtoCameraViews views)
        {
            if (instance != null || !Application.isPlaying) return;
            instance = views.gameObject.AddComponent<CabOverspeed>(); instance.views = views;
        }

        // The rules alone, for reviews: which stage, and how fast the derailment risk grows per second.
        public static OverspeedLevel Judge(float kmh, float limitKmh, float curvature, out float rate, out bool overturn)
        {
            rate = 0f; overturn = false;
            if (limitKmh <= 0f) return OverspeedLevel.None;
            float over = kmh - limitKmh, ratio = kmh / limitKmh, mps = kmh / 3.6f, pull = mps * mps * Mathf.Abs(curvature);
            if (ratio >= DerailRatio && over >= DerailOver) rate = .04f + (ratio - DerailRatio) * .5f;
            if (pull > CurveLimit && over > NoticeOver) rate += (pull - CurveLimit) * .3f;
            overturn = ratio >= OverturnRatio && over >= DerailOver || pull >= CurveOverturn;
            if (rate > 0f || over > DangerOver || ratio >= DangerRatio && over > AlarmOver) return OverspeedLevel.Danger;
            return over > AlarmOver ? OverspeedLevel.Alarm : over > NoticeOver ? OverspeedLevel.Notice : OverspeedLevel.None;
        }

        AtoCameraViews views; CabRailMotion motion; CabSimulationDriver driver; CabEngineState facade;
        OverspeedLevel level, sounded; float risk, kmh, limit, ahead, aheadMetres, chimeAt, clock;
        float screechLevel; AudioSource horn, screech; AudioClip chime, alarm, siren, wheels;
        Light lamp;
        VisualElement sheet, edge, banner, bar, fill; Label head, advice, riskName; Texture2D vignette;

        void LateUpdate()
        {
            // behind the pause menu nothing flashes; stage and risk are kept for when it closes
            if (AtoLineLauncher.IsPaused)
            {
                if (sheet != null) sheet.style.display = DisplayStyle.None;
                if (lamp != null) lamp.enabled = false;
                return;
            }
            if (driver == null) driver = FindAnyObjectByType<CabSimulationDriver>();
            if (motion == null) motion = FindAnyObjectByType<CabRailMotion>();
            if (driver == null || driver.Model == null || motion == null) return;
            if (facade == null) facade = driver.GetComponent<CabEngineState>();
            var hud = AtoHud.Instance;
            bool live = !driver.SimulationPaused && !CabDerailment.Active && hud != null;
            level = OverspeedLevel.None; float rate = 0f; bool overturn = false; float curvature = 0f;
            if (live)
            {
                kmh = Mathf.Abs((float)driver.Model.State.SpeedMps) * 3.6f; limit = hud.speedLimitKmh;
                curvature = (float)motion.Track.At(motion.Station, motion.TrackSeed).Curvature;
                level = Judge(kmh, limit, curvature, out rate, out overturn);
                // a lower limit coming up, too fast to be down to it in time at an easy brake
                ahead = hud.nextLimitKmh; aheadMetres = hud.nextLimitMetres;
                if (level == OverspeedLevel.None && ahead > 0f && kmh > ahead + 4f)
                {
                    float v = kmh / 3.6f, w = ahead / 3.6f;
                    if (aheadMetres < (v * v - w * w) / (2f * .5f) + 60f) level = OverspeedLevel.Ahead;
                }
                risk = rate > 0f ? risk + rate * Time.deltaTime : Mathf.MoveTowards(risk, 0f, Time.deltaTime * .25f);
                if (risk >= 1f)
                {
                    risk = 0f; level = OverspeedLevel.None; Quiet();
                    CabDerailment.Begin(views, overturn, kmh, limit, curvature);
                }
            }
            else risk = 0f;
            CabInertia.Rough = level >= OverspeedLevel.Danger ? 2.4f + risk * 2f : level == OverspeedLevel.Alarm ? 1.6f : 1f;
            clock += Time.unscaledDeltaTime;
            Sound(); Lamp(); Show();
        }

        void Sound()
        {
            if (horn == null)
            {
                if (level == OverspeedLevel.None) return;
                AudioSource Source(bool loop) { var a = gameObject.AddComponent<AudioSource>(); a.spatialBlend = 0f; a.playOnAwake = false; a.loop = loop; return a; }
                horn = Source(true); screech = Source(true);
                // two notes, falling: "attention"
                chime = Clip("Overspeed_Chime", .8f, t => (t < .3f ? Tone(t, 988f) * Mathf.Exp(-t * 7f) : Tone(t - .3f, 740f) * Mathf.Exp(-(t - .3f) * 6f)) * .5f);
                // on and off, twice a second
                alarm = Clip("Overspeed_Alarm", .5f, t => t < .28f ? Square(t, 880f) * .22f * Mathf.Clamp01(t * 300f) * Mathf.Clamp01((.28f - t) * 300f) : 0f);
                // high and low, four times a second
                siren = Clip("Overspeed_Siren", .5f, t => Square(t, (t % .25f) < .125f ? 1240f : 930f) * .26f);
                // flanges against the rail
                wheels = Clip("Overspeed_Wheels", 2f, t => (Tone(t, 2350f + 60f * Tone(t, 7f)) * .35f + Tone(t, 3170f + 90f * Tone(t, 5f)) * .22f + (Mathf.PerlinNoise(t * 900f, .5f) - .5f) * .5f) * (.55f + .45f * Mathf.PerlinNoise(t * 9f, 2f)) * .5f);
            }
            var wanted = level == OverspeedLevel.Danger ? siren : level == OverspeedLevel.Alarm ? alarm : null;
            horn.volume = .8f * GameData.EffectsLevel;
            if (horn.clip != wanted || wanted != null && !horn.isPlaying) { horn.Stop(); horn.clip = wanted; if (wanted != null) horn.Play(); }
            if ((level == OverspeedLevel.Notice || level == OverspeedLevel.Ahead) && (sounded < level || clock >= chimeAt))
            {
                horn.PlayOneShot(chime, level == OverspeedLevel.Ahead ? .45f : .7f); chimeAt = clock + (level == OverspeedLevel.Ahead ? 6f : 3f);
            }
            sounded = level;
            float grind = level == OverspeedLevel.Danger ? .25f + .75f * risk : 0f;
            screechLevel = Mathf.MoveTowards(screechLevel, grind, Time.unscaledDeltaTime * 2f); screech.volume = screechLevel * GameData.EffectsLevel;
            if (screechLevel > .01f && !screech.isPlaying) { screech.clip = wheels; screech.Play(); }
            else if (screechLevel <= .01f && screech.isPlaying) screech.Stop();
        }

        void Quiet() { if (horn != null) { horn.Stop(); horn.clip = null; screech.Stop(); screech.volume = screechLevel = 0f; } sounded = OverspeedLevel.None; }

        static float Tone(float t, float f) => Mathf.Sin(2f * Mathf.PI * f * t);
        static float Square(float t, float f) => Mathf.Clamp(Tone(t, f) * 3f, -1f, 1f);
        static AudioClip Clip(string name, float seconds, System.Func<float, float> at)
        {
            const int Rate = 44100; var data = new float[(int)(Rate * seconds)];
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(at(i / (float)Rate), -1f, 1f);
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false); clip.SetData(data, 0); return clip;
        }

        // the warning lamp throws its colour about the cab
        void Lamp()
        {
            var cam = Camera.main; bool on = level >= OverspeedLevel.Notice && views != null && !views.Outside && cam != null;
            if (lamp == null)
            {
                if (!on) return;
                lamp = new GameObject("Overspeed_Lamp").AddComponent<Light>(); lamp.type = LightType.Point; lamp.range = 3.2f; lamp.shadows = LightShadows.None;
            }
            lamp.enabled = on; if (!on) return;
            lamp.transform.position = cam.transform.position + cam.transform.forward * .7f + cam.transform.up * .25f;
            lamp.color = level == OverspeedLevel.Notice ? new Color(1f, .66f, .12f) : new Color(1f, .09f, .05f);
            lamp.intensity = Blink() * (level == OverspeedLevel.Danger ? 2.6f : level == OverspeedLevel.Alarm ? 1.6f : .7f);
        }

        float Blink() => Mathf.Repeat(clock * (level == OverspeedLevel.Danger ? 4f : 2f), 1f) < .55f ? 1f : .15f;

        void Show()
        {
            if (level == OverspeedLevel.None && risk <= 0f) { if (sheet != null) sheet.style.display = DisplayStyle.None; return; }
            if (sheet == null || sheet.panel == null)
            {
                sheet = InteractLayer.Sheet("overspeed", InteractLayer.Hud + 1); if (sheet == null) return;
                sheet.Clear(); sheet.pickingMode = PickingMode.Ignore; sheet.style.alignItems = Align.Center;
                edge = new VisualElement { pickingMode = PickingMode.Ignore }; edge.style.position = Position.Absolute; edge.style.left = edge.style.right = edge.style.top = edge.style.bottom = 0f;
                edge.style.backgroundImage = new StyleBackground(Vignette()); sheet.Add(edge);
                banner = T.Box(); banner.pickingMode = PickingMode.Ignore; banner.style.marginTop = 168f; banner.style.paddingLeft = banner.style.paddingRight = 34f; banner.style.paddingTop = 8f; banner.style.paddingBottom = 12f; banner.style.alignItems = Align.Center; T.Round(banner, 18f); sheet.Add(banner);
                head = T.Label("", T.Body + 10, Color.white, true); banner.Add(head);
                advice = T.Label("", T.Body + 2, Color.white, true); banner.Add(advice);
                riskName = T.Label("脱轨风险", T.Small, Color.white, true); riskName.style.marginTop = 6f; banner.Add(riskName);
                bar = T.Box(); bar.style.width = 360f; bar.style.height = 10f; T.Round(bar, 5f); bar.style.backgroundColor = new Color(0f, 0f, 0f, .45f); banner.Add(bar);
                fill = T.Box(); fill.style.height = 10f; T.Round(fill, 5f); fill.style.backgroundColor = Color.white; bar.Add(fill);
            }
            sheet.style.display = DisplayStyle.Flex;
            bool amber = level <= OverspeedLevel.Notice;
            var colour = amber ? new Color(.93f, .56f, .05f) : new Color(.84f, .08f, .06f);
            float flash = level >= OverspeedLevel.Alarm ? Blink() : 1f;
            banner.style.backgroundColor = new Color(colour.r, colour.g, colour.b, .72f + .24f * flash);
            edge.style.unityBackgroundImageTintColor = new Color(colour.r, colour.g, colour.b, level >= OverspeedLevel.Danger ? .45f + .5f * flash : level == OverspeedLevel.Alarm ? .25f + .35f * flash : level == OverspeedLevel.Notice ? .25f : 0f);
            if (level == OverspeedLevel.Ahead)
            {
                head.text = $"前方限速 {Mathf.RoundToInt(ahead)} · {Mathf.RoundToInt(aheadMetres)} m";
                advice.text = "提前减速";
            }
            else
            {
                head.text = $"超速  {Mathf.RoundToInt(kmh)} / 限速 {Mathf.RoundToInt(limit)} km/h";
                advice.text = level == OverspeedLevel.Danger ? "立即紧急制动！" : level == OverspeedLevel.Alarm ? "收回牵引，施加常用制动" : level == OverspeedLevel.Notice ? "收一收牵引" : "速度已降下";
            }
            var shownRisk = risk > .01f ? DisplayStyle.Flex : DisplayStyle.None; riskName.style.display = shownRisk; bar.style.display = shownRisk;
            fill.style.width = 360f * Mathf.Clamp01(risk);
        }

        // clear in the middle, solid round the rim
        Texture2D Vignette()
        {
            if (vignette != null) return vignette;
            const int W = 128, H = 72;
            vignette = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = x / (W - 1f) * 2f - 1f, v = y / (H - 1f) * 2f - 1f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.62f, 1.25f, Mathf.Sqrt(u * u + v * v)));
                    px[y * W + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            vignette.SetPixels32(px); vignette.Apply(false, true);
            return vignette;
        }

        void OnDisable() { Quiet(); if (lamp != null) lamp.enabled = false; if (sheet != null) sheet.style.display = DisplayStyle.None; level = OverspeedLevel.None; risk = 0f; CabInertia.Rough = 1f; }
        void OnDestroy() { if (lamp != null) Destroy(lamp.gameObject); if (vignette != null) Destroy(vignette); }
    }
}
