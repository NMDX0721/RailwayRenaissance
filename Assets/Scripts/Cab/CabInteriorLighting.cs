using System;
using UnityEngine;
using RailwayRenaissance.UI.Interact;
using UnityEngine.InputSystem;

namespace RailwayRenaissance.Cab
{
    public enum SaloonLightMode { Standard, Bright, Soft, Reading, Sleep, Emergency }

    public enum InteriorLightCircuit { CabCeiling, Task, Instrument, PassengerFront, PassengerRear, Emergency, AssistantTask, Access }

    public sealed class CabInteriorLighting : MonoBehaviour
    {
        [Serializable]
        public struct Fixture
        {
            public Light light;
            public Light bounce;
            public float bounceIntensity;
            public Light lowerBounce;
            public float lowerBounceIntensity;
            public Renderer diffuser;
            public Light[] seatFillLights; public float seatFillIntensity;   // shadowless aisle fill so every seat back is lit
            public Light[] glowLights;          // soft lights that make the glowing strip light its own ceiling
            public float glowIntensity;
            public float extraGain;   // 0 = default 2.4 (small saloon downlight discs); washroom uses 1
            public Renderer[] extraEmitters;   // further glowing parts of the same circuit (second strip, downlight discs, wall cove)
            public InteriorLightCircuit circuit;
            public float intensity;
            public int car;            // 0/1 = the head car (default), 2 = intermediate car, 3 = tail car: lets one car's lights be switched on their own
            public int zone;           // instrument circuit only: 0 console, 1 panel (2 = dial faces, see dialRenderers)
            public Light[] readingLights; public float readingIntensity;   // per-seat reading spots: lit only in the Reading mode (a pool of light on each seat)
            public Renderer[] readingEmitters;                              // their small lenses under the luggage bin, lit with them
        }
        [SerializeField] CabEngineState engineState;
        [SerializeField] Fixture[] fixtures;
        const float BinStripGain = 14.0f;   // luggage-bin under-shelf strips only (downlight discs keep 2.4); global exposure untouched
        [SerializeField] int disabledCarMask;
        public bool CarLights(int car) => (disabledCarMask >> Mathf.Clamp(car, 0, 30) & 1) == 0;
        public void SetCarLights(int car, bool on) { int bit = 1 << Mathf.Clamp(car, 0, 30); disabledCarMask = on ? disabledCarMask & ~bit : disabledCarMask | bit; Apply(); }
        [SerializeField] bool cabCeiling, task, passengerFront, passengerRear, assistantTask, access;
        [SerializeField, Range(0,1)] float instrumentDimmer;
        [SerializeField] float[] zoneGain = { 1f, 1f, 1f };      // console / panel / dial backlight, each on top of the master dimmer
        [SerializeField] Renderer[] dialRenderers;               // dial faces lit by the third zone
        int selectedZone;
        public static readonly string[] ZoneNames = { "操纵台", "面板", "表盘" };
        public int SelectedZone => selectedZone;
        public float ZoneGain(int z) { return zoneGain != null && z >= 0 && z < zoneGain.Length ? zoneGain[z] : 1f; }
        public void SetZoneGain(int z, float v) { if (zoneGain == null || zoneGain.Length != 3) zoneGain = new[] { 1f, 1f, 1f }; zoneGain[Mathf.Clamp(z, 0, 2)] = Mathf.Clamp(v, .05f, 1f); Apply(); }
        public void SelectNextZone() { selectedZone = (selectedZone + 1) % 3; }
        public void SetDialRenderers(Renderer[] r) { dialRenderers = r; Apply(); }
        [SerializeField] float lastInstrumentDimmer = .25f;
        [SerializeField] bool mainPower = true, batteryPower = true;
        [SerializeField] bool reviewControls = true;
        [SerializeField, Range(1,4)] float lampGain = 1.35f;   // scene fixtures were tuned for a bright review room; at dusk/night they read too weak
        [SerializeField] SaloonLightMode saloonMode = SaloonLightMode.Standard;
        [SerializeField, Range(.2f, 1.3f)] float saloonBrightness = 1f;
        public SaloonLightMode SaloonMode => saloonMode;
        public float SaloonBrightness => saloonBrightness;
        public void SetSaloonMode(SaloonLightMode mode) { saloonMode = mode; Apply(); }
        public bool NightDim => saloonMode == SaloonLightMode.Sleep;   // the "night" step: its own switch, apart from standard / bright / soft
        public void ToggleNightDim() { SetSaloonMode(NightDim ? SaloonLightMode.Standard : SaloonLightMode.Sleep); }
        public void SetSaloonBrightness(float v) { saloonBrightness = Mathf.Clamp(v, .2f, 1.3f); Apply(); }
        public static string ModeLabel(SaloonLightMode m)
        {
            switch (m) { case SaloonLightMode.Bright: return "明亮"; case SaloonLightMode.Soft: return "柔和"; case SaloonLightMode.Reading: return "阅读"; case SaloonLightMode.Sleep: return "夜间"; case SaloonLightMode.Emergency: return "应急"; default: return "标准"; }
        }
        // beam (downlight spots), glow (strip-lit ceiling and wall wash), fill (seat fill), emission (strip faces)
        static (float beam, float glow, float fill, float emission) ModeScale(SaloonLightMode m)
        {
            switch (m)
            {
                case SaloonLightMode.Bright: return (1.35f, 1.3f, 1.25f, 1.25f);
                case SaloonLightMode.Soft: return (.55f, .85f, .9f, .7f);
                case SaloonLightMode.Reading: return (1.5f, .45f, .35f, .5f);
                case SaloonLightMode.Sleep: return (.12f, .22f, .3f, .16f);
                case SaloonLightMode.Emergency: return (0, 0, 0, 0);
                default: return (1, 1, 1, 1);
            }
        }
        MaterialPropertyBlock properties;
        bool previousLegacy;
        InteractPanel panel;
        int passengerFrontCommand, passengerRearCommand;
        public bool CabCeilingOn => cabCeiling;
        public bool TaskOn => task;
        public bool AssistantTaskOn => assistantTask;
        public void SetReviewControls(bool on) { reviewControls = on; }
        public bool BlocksPointer(Vector2 guiPoint) => isActiveAndEnabled && reviewControls && panel != null && panel.ContainsGui(guiPoint);
        public bool AccessOn => access;
        public bool MainPower => mainPower;
        public bool BatteryPower => batteryPower;
        public bool EmergencyActive => !mainPower && batteryPower;
        public float InstrumentDimmer => instrumentDimmer;
        [SerializeField, Range(.2f, 1.5f), Tooltip("Scale for the saloon wall washes; at 1 the wall under the windows clips to white.")] float wallWashScale = .6f;
        float Wash(Light l) => l != null && l.name.StartsWith("Saloon_Wall_Wash") ? wallWashScale : 1f;
        public Fixture[] Fixtures => fixtures;
        public bool PassengerZoneOn(int zone)
        {
            if (zone < 0 || zone > 1) throw new ArgumentOutOfRangeException(nameof(zone));
            return zone == 0 ? passengerFront : passengerRear;
        }
        internal int PassengerZoneCommand(int zone) => zone == 0 ? passengerFrontCommand : passengerRearCommand;
        public void Configure(CabEngineState state, Fixture[] bindings)
        {
            engineState = state; fixtures = bindings ?? throw new ArgumentNullException(nameof(bindings));
            AllOff();
        }
        // Appends fixtures (the driver-cab upgrade adds the visor strip light this way); existing circuits and their switches are untouched.
        public void AddFixtures(Fixture[] extra)
        {
            if (extra == null || extra.Length == 0) return;
            var merged = new Fixture[(fixtures?.Length ?? 0) + extra.Length];
            if (fixtures != null) Array.Copy(fixtures, merged, fixtures.Length);
            Array.Copy(extra, 0, merged, fixtures?.Length ?? 0, extra.Length);
            fixtures = merged; Apply();
        }
        // Drops fixtures whose light and emitter were deleted from the scene (an editor rebuild removed them); returns how many were dropped.
        public int PruneDestroyedFixtures()
        {
            if (fixtures == null) return 0;
            var keep = new System.Collections.Generic.List<Fixture>();
            foreach (var f in fixtures) if (f.light != null || f.diffuser != null) keep.Add(f);
            int dropped = fixtures.Length - keep.Count;
            if (dropped > 0) { fixtures = keep.ToArray(); Apply(); }
            return dropped;
        }
        // which cab end the player stands in: 1 = head cab, 3 = tail cab, 0 = saloon / outside
        public static int PlayerEndOverride = -1;   // test hook: forces the answer
        public static int PlayerEnd()
        {
            if (PlayerEndOverride >= 0) return PlayerEndOverride;
            var c = Camera.main; if (c == null) return 1;
            float z = c.transform.position.z; return z < 2.4f ? 1 : z > 58.18f ? 3 : 0;
        }
        [SerializeField] bool cabDim;                 // driver-cab light: off / bright / dim
        public bool CabCeilingDim => cabDim;
        public void CycleCabLight() { if (!cabCeiling) { cabCeiling = true; cabDim = false; } else if (!cabDim) cabDim = true; else { cabCeiling = false; cabDim = false; } Apply(); }
        public void SetSaloonAll(bool on) { SetPassengerZone(0, on); SetPassengerZone(1, on); }
        // luggage-shelf light: dimmed while running, back to full on approach to a station (with a chime) and while stopped
        float shelfLevel = 1f, shelfTarget = 1f; bool chimed; AudioSource chimeSource;
        public float ShelfLevel => shelfLevel;
        public float ShelfTarget => shelfTarget;
        public void SetShelfLevel(float v) { shelfLevel = Mathf.Clamp01(v); shelfTarget = shelfLevel; Apply(); }
        void ShelfAuto()
        {
            var es = CabEngineState.ActiveInstance != null ? CabEngineState.ActiveInstance : engineState;
            if (es == null || !Application.isPlaying) return;
            EvaluateShelf(es.CurrentSpeedKmh, es.DistanceToNextStation, Time.deltaTime);
        }
        // the shelf-light rule for a given speed (km/h) and distance to the next station (m); also called directly by the play test
        public void EvaluateShelf(float speedKmh, float d, float dt)
        {
            float v = Mathf.Abs(speedKmh);
            bool approaching = v > 5f && d < 1500f;
            if (approaching && !chimed) { chimed = true; Chime(); }
            if (!approaching && (d > 2200f || v < 1f)) chimed = false;
            shelfTarget = v > 5f && !approaching ? .55f : 1f;
            float next = Mathf.MoveTowards(shelfLevel, shelfTarget, dt * .5f);
            if (!Mathf.Approximately(next, shelfLevel)) { shelfLevel = next; Apply(); }
        }
        public int ChimeCount { get; private set; }
        void Chime()
        {
            ChimeCount++;
            if (chimeSource == null) { chimeSource = gameObject.AddComponent<AudioSource>(); chimeSource.spatialBlend = 0; chimeSource.volume = .5f; }
            const int rate = 44100; float[] f = { 880f, 660f }; var data = new float[(int)(rate * 1.4f)];
            for (int n = 0; n < 2; n++) for (int i = 0; i < rate * .65f; i++) { int idx = (int)(n * rate * .7f) + i; if (idx >= data.Length) break; float t = i / (float)rate; data[idx] += Mathf.Sin(2 * Mathf.PI * f[n] * t) * Mathf.Exp(-t * 4.2f) * .5f; }
            var clip = AudioClip.Create("ApproachChime", data.Length, 1, rate, false); clip.SetData(data, 0); chimeSource.PlayOneShot(clip, GameData.EffectsLevel);
        }
        void Awake() { Apply(); }
        void OnEnable() { Apply(); }
        void Update()
        {
            var kb = InteractPanel.ExternalShown ? null : Keyboard.current;      // the tablet is up over the world: its keys are not the cab's
            if (kb != null)
            {
                bool inCab = PlayerEnd() != 0;
                if (inCab && kb.lKey.wasPressedThisFrame) { CabHands.Flick(); CycleCabLight(); }      // cab light: off / bright / dim
                if (inCab && kb.iKey.wasPressedThisFrame) { CabHands.Flick(); SetInstrumentDimmer(instrumentDimmer > 0 ? 0 : lastInstrumentDimmer); }      // instrument backlight
                if (inCab && kb.uKey.wasPressedThisFrame) { CabHands.Flick(); SelectNextZone(); }      // which instrument backlight zone [ and ] adjust
                if (inCab && kb.rightBracketKey.isPressed) SetZoneGain(selectedZone, ZoneGain(selectedZone) + Time.deltaTime * .5f);
                if (inCab && kb.leftBracketKey.isPressed) SetZoneGain(selectedZone, ZoneGain(selectedZone) - Time.deltaTime * .5f);
                if (inCab && kb.vKey.wasPressedThisFrame) { CabHands.Flick(); ToggleNightDim(); }      // saloon night step
                if (inCab && kb.jKey.wasPressedThisFrame) { CabHands.Flick(); SetSaloonAll(!(passengerFront || passengerRear)); }      // the cab switch for the whole saloon lighting
            }
            ShelfAuto();
            if (engineState != null && engineState.InstrumentLightOn != previousLegacy)
                SetInstrumentDimmer(engineState.InstrumentLightOn ? lastInstrumentDimmer : 0);
        }
        public void SetCabCeiling(bool on) { cabCeiling = on; Apply(); }
        public void SetTask(bool on) { task = on; Apply(); }
        public void SetAssistantTask(bool on) { assistantTask = on; Apply(); }
        public void SetAccess(bool on) { access = on; Apply(); }
        public void SetCabPreset(int preset)
        {
            if (preset < 0 || preset > 2) throw new ArgumentOutOfRangeException(nameof(preset));
            cabCeiling = preset != 1; task = assistantTask = preset == 2; access = true;
            SetInstrumentDimmer(preset == 1 ? .25f : preset == 0 ? .5f : .65f);
        }
        public void SetPassengerZone(int zone, bool on)
        {
            if (zone < 0 || zone > 1) throw new ArgumentOutOfRangeException(nameof(zone));
            if (zone == 0) { passengerFront = on; passengerFrontCommand++; }
            else { passengerRear = on; passengerRearCommand++; }
            Apply();
        }
        public void SetInstrumentDimmer(float level)
        {
            if (float.IsNaN(level) || float.IsInfinity(level)) throw new ArgumentOutOfRangeException(nameof(level));
            instrumentDimmer = Mathf.Clamp01(level);
            if (instrumentDimmer > 0) lastInstrumentDimmer = instrumentDimmer;
            Apply();
        }
        public void SetSupply(bool normal, bool backup) { mainPower = normal; batteryPower = backup; Apply(); }
        public void AllOff()
        {
            passengerFrontCommand++;
            passengerRearCommand++;
            cabCeiling = cabDim = task = passengerFront = passengerRear = assistantTask = access = false; instrumentDimmer = 0; Apply();
        }
        float Level(InteriorLightCircuit circuit)
        {
            if (!isActiveAndEnabled) return 0;
            if (circuit == InteriorLightCircuit.Emergency) return EmergencyActive || saloonMode == SaloonLightMode.Emergency ? 1 : 0;
            if (!mainPower) return 0;
            switch (circuit)
            {
                case InteriorLightCircuit.CabCeiling: return cabCeiling ? (cabDim ? .4f : 1f) : 0;
                case InteriorLightCircuit.Task: return task ? 1 : 0;
                case InteriorLightCircuit.AssistantTask: return assistantTask ? 1 : 0;
                case InteriorLightCircuit.Access: return access ? 1 : 0;
                case InteriorLightCircuit.Instrument: return instrumentDimmer;
                case InteriorLightCircuit.PassengerFront: return passengerFront ? 1 : 0;
                case InteriorLightCircuit.PassengerRear: return passengerRear ? 1 : 0;
                default: return 0;
            }
        }
        void Apply()
        {
            previousLegacy = instrumentDimmer > 0;
            if (engineState != null) engineState.InstrumentLightOn = previousLegacy;
            if (fixtures == null) return;
            properties ??= new MaterialPropertyBlock();
            foreach (var fixture in fixtures)
            {
                float level = Level(fixture.circuit);
                if (fixture.circuit == InteriorLightCircuit.Instrument) level *= ZoneGain(fixture.zone);
                if (fixture.circuit != InteriorLightCircuit.Emergency && !CarLights(fixture.car)) level = 0;
                bool saloon = fixture.circuit == InteriorLightCircuit.PassengerFront || fixture.circuit == InteriorLightCircuit.PassengerRear;
                float gain = saloon ? lampGain * .7f : lampGain;   // the saloon has many luminaires close to a low ceiling: less each, or the ceiling washes out
                // The downlight itself must still read on the floor and seat tops below it (dark rubber has ~0.2 albedo); the soft bounce stays at the lower gain.
                float beamGain = saloon ? lampGain * 1.5f : gain;
                (float beam, float glow, float fill, float emission) m = saloon ? ModeScale(saloonMode) : (1f, 1f, 1f, 1f);
                float master = saloon ? saloonBrightness : 1f;
                float lb = level * m.beam * master, lg = level * m.glow * master, lf = level * m.fill * master, le = level * m.emission * master;
                if (fixture.light != null) { fixture.light.enabled = lb > 0; fixture.light.intensity = fixture.intensity * lb * beamGain * CabLightPalette.Comp(fixture.light); }
                if (fixture.bounce != null) { fixture.bounce.enabled = lg > 0; fixture.bounce.intensity = fixture.bounceIntensity * lg * gain * Wash(fixture.bounce) * CabLightPalette.Comp(fixture.bounce); }
                if (fixture.lowerBounce != null) { fixture.lowerBounce.enabled = lg > 0; fixture.lowerBounce.intensity = fixture.lowerBounceIntensity * lg * gain * Wash(fixture.lowerBounce) * CabLightPalette.Comp(fixture.lowerBounce); }
                if (fixture.glowLights != null)
                    foreach (var g in fixture.glowLights) if (g != null) { g.enabled = lg > 0; g.intensity = fixture.glowIntensity * lg * gain * CabLightPalette.Comp(g); }
                if (fixture.seatFillLights != null)
                    foreach (var g in fixture.seatFillLights) if (g != null) { g.enabled = lf > 0; g.intensity = fixture.seatFillIntensity * lf * gain * CabLightPalette.Comp(g); }
                float lr = saloon && saloonMode == SaloonLightMode.Reading ? level * master : 0f;   // the reading pools exist only in the Reading mode; off (not just dark) otherwise, so they cost nothing
                if (fixture.readingLights != null)
                    foreach (var g in fixture.readingLights) if (g != null) { g.enabled = lr > 0; g.intensity = fixture.readingIntensity * lr * gain * CabLightPalette.Comp(g); }
                if (fixture.readingEmitters != null)
                    foreach (var e in fixture.readingEmitters) if (e != null) { e.GetPropertyBlock(properties); properties.SetColor("_EmissionColor", new Color(1f, .9f, .75f) * (1.6f * lr)); e.SetPropertyBlock(properties); }
                if (fixture.diffuser == null) continue;
                fixture.diffuser.GetPropertyBlock(properties);
                var tint = fixture.light != null ? CabLightPalette.EmissionTint(fixture.light) : Color.white;
                // Saloon strips are HDR emitters (>1) so the camera bloom turns them into glowing light bands.
                var emission = tint * (saloon ? le : level) * (fixture.circuit == InteriorLightCircuit.Emergency ? .35f : saloon ? 1.1f : .65f);   // saloon strips sit just under the clipping point so the cream ceiling keeps its shape
                properties.SetColor("_EmissionColor", emission);
                fixture.diffuser.SetPropertyBlock(properties);
                if (fixture.extraEmitters != null)
                    foreach (var extra in fixture.extraEmitters)
                        if (extra != null) { if (extra.name == "Bin_Light_Strip" && extra.sharedMaterial != null && !extra.sharedMaterial.IsKeywordEnabled("_EMISSION")) extra.sharedMaterial.EnableKeyword("_EMISSION");   /* Lit ignores the property-block emission without the keyword; it was missing on these strips */
                            extra.GetPropertyBlock(properties); properties.SetColor("_EmissionColor", saloon ? emission * (extra.name == "Bin_Light_Strip" ? BinStripGain * shelfLevel : (fixture.extraGain > 0 ? fixture.extraGain : 2.4f)) : emission); extra.SetPropertyBlock(properties); }   // round downlights are small: drive them harder so they read as lit
            }
            if (dialRenderers != null)
            {
                float dl = !mainPower && !batteryPower ? 0f : instrumentDimmer * ZoneGain(2);
                foreach (var d in dialRenderers) if (d != null) { d.GetPropertyBlock(properties); properties.SetColor("_EmissionColor", new Color(.55f, .34f, .16f) * dl); d.SetPropertyBlock(properties); }
            }
            GetComponent<CabDiffuseFill>()?.Refresh();
        }
        void OnDisable() { Apply(); panel?.Remove(); panel = null; }
        void LateUpdate() => ReviewPanel();
        public void ReviewPanel()
        {
            if (!Application.isPlaying) return;
            if (!reviewControls) { panel?.Remove(); panel = null; return; }
            if (panel == null || !panel.Alive) BuildPanel();
            panel.Refresh();
        }
        void BuildPanel()
        {
            panel?.Remove();
            var p = panel = new InteractPanel(PanelDock.TopRight, 380f, folded: "室内照明", icon: Icon.Lamp);
            p.Text(() => "L 顶灯 · I 仪表 · J 客室 · V 夜间", InteractTheme.Small, InteractTheme.TextMute);
            p.Dials(new InteractPanel.Chip("正常", () => SetCabPreset(0)).With(Icon.Sun), new InteractPanel.Chip("夜间", () => SetCabPreset(1)).With(Icon.Moon), new InteractPanel.Chip("检修", () => SetCabPreset(2)).With(Icon.Wrench));
            p.Toggle(() => cabDim ? "司机室顶灯（暗）" : "司机室顶灯（亮）", () => cabCeiling, v => { if (v) cabDim = false; SetCabCeiling(v); });
            p.Chips(new InteractPanel.Chip(() => cabDim ? "切到亮档" : "切到暗档", () => { cabDim = !cabDim; Apply(); }, null, () => cabCeiling));
            p.Dials(new InteractPanel.Chip("工作灯", () => SetTask(!task), () => task).With(Icon.Desk),
                new InteractPanel.Chip("阅读灯", () => SetAssistantTask(!assistantTask), () => assistantTask).With(Icon.Book),
                new InteractPanel.Chip("门区灯", () => SetAccess(!access), () => access).With(Icon.Door));
            p.Space();
            for (int i = 0; i < 3; i++)
            {
                int z = i;
                p.Slider(() => (selectedZone == z ? "● " : "") + "仪表照明 · " + ZoneNames[z], .05f, 1f, () => ZoneGain(z), v => { selectedZone = z; SetZoneGain(z, v); });
            }
            p.Slider(() => "仪表照明（总）", 0f, 1f, () => instrumentDimmer, SetInstrumentDimmer);
            p.Space();
            p.Dials(new InteractPanel.Chip("客舱前区", () => SetPassengerZone(0, !passengerFront), () => passengerFront).With(Icon.ZoneFront),
                new InteractPanel.Chip("客舱后区", () => SetPassengerZone(1, !passengerRear), () => passengerRear).With(Icon.ZoneRear),
                new InteractPanel.Chip("2号车", () => SetCarLights(2, !CarLights(2)), () => CarLights(2)).With(Icon.Car));
            p.Toggle(() => "主照明电源", () => mainPower, v => SetSupply(v, batteryPower));
            p.Toggle(() => "应急电源可用", () => batteryPower, v => SetSupply(mainPower, v));
            p.Text(() => EmergencyActive ? "应急通道照明已接通" : !mainPower && !batteryPower ? "照明电源均不可用" : "应急回路待命", InteractTheme.Small, InteractTheme.TextSoft);
            p.Chips(new InteractPanel.Chip("关闭普通照明", AllOff));
        }
    }
}
