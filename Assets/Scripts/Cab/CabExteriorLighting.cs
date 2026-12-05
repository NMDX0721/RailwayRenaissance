using UnityEngine;
using RailwayRenaissance.UI.Interact;
using UnityEngine.InputSystem;

namespace RailwayRenaissance.Cab
{
    public enum ExteriorLightMode { Off, Marker, Dim, Bright, Tail }

    // Exterior lights of one nose. Independent switches (TSW style): headlights Off / Day (Dim) / Night (Bright) on H, marker (white signal) lights on K, left and right tail lamps on , and .
    // (the tail keys act on the cab the player stands in). Mode Tail = both tail lamps lit (set automatically on the end that is not driven).
    public sealed class CabExteriorLighting : MonoBehaviour
    {
        [SerializeField] CabEngineState engineState;
        [SerializeField] Light[] beams;
        [SerializeField] Renderer[] emitters;
        [SerializeField] bool[] marker;
        [SerializeField] ExteriorLightMode mode;
        [SerializeField] bool powerAvailable = true;
        [SerializeField] bool reviewControls = true;
        [SerializeField] bool markerOn, tailLeft, tailRight;
        [SerializeField] Renderer[] glows, shafts;   // additive halo around each lens and a faint light shaft in front of the main lamps (built by HeadlampGlowBuild)
        [SerializeField] Light[] ditchBeams; [SerializeField] Renderer[] ditchEmitters;   // two low lamps (left, right); own switch, with a flashing mode
        [SerializeField] bool ditchOn, ditchFlash;
        public bool DitchOn => ditchOn;
        public bool DitchFlash => ditchFlash;
        public void SetDitchLights(Light[] beams, Renderer[] emitters) { ditchBeams = beams; ditchEmitters = emitters; Apply(); }
        MaterialPropertyBlock properties;
        bool lastLegacySwitch;
        [SerializeField] ExteriorLightMode previousOnMode = ExteriorLightMode.Dim;
        public ExteriorLightMode Mode => mode;
        public bool MarkerOn => markerOn;
        public bool TailLeft => tailLeft;
        public bool TailRight => tailRight;
        internal int ModeCommand { get; private set; }
        public bool BlocksPointer(Vector2 guiPoint) => isActiveAndEnabled && reviewControls && panel != null && panel.ContainsGui(guiPoint);
        public bool PowerAvailable => powerAvailable;
        public Light[] Beams => beams;

        public void Configure(CabEngineState state, Light[] lights, Renderer[] surfaces, bool[] markers)
        {
            if (lights == null || surfaces == null || markers == null || lights.Length != surfaces.Length || lights.Length != markers.Length)
                throw new System.ArgumentException("Exterior light bindings must have matching lengths");
            engineState = state; beams = lights; emitters = surfaces; marker = markers;
            SetMode(ExteriorLightMode.Off);
        }
        void Awake() { Apply(); }
        void OnEnable() { Apply(); }
        void Start()
        {
            // the real train runs with its headlights on day and night: the head end starts in day mode (the changeover coordinator decides which end is driven)
            if (Application.isPlaying && mode == ExteriorLightMode.Off && !tailLeft && !tailRight && CabChangeover.Instance == null) SetMode(ExteriorLightMode.Dim);
        }
        void Update()
        {
            var kb = InteractPanel.ExternalShown ? null : Keyboard.current;      // the tablet is up over the world: its keys are not the cab's
            if (kb != null)
            {
                if (kb.hKey.wasPressedThisFrame && Drives()) { CabHands.Flick(); CycleMode(); }
                if (kb.kKey.wasPressedThisFrame && Drives()) { CabHands.Flick(); SetMarker(!markerOn); }
                if (kb.gKey.wasPressedThisFrame && Drives()) { CabHands.Flick(); SetDitch(!ditchOn); }
                if (kb.semicolonKey.wasPressedThisFrame && Drives()) { CabHands.Flick(); SetDitchFlash(!ditchFlash); }
                int end = CabInteriorLighting.PlayerEnd(); bool here = end != 0 && (CabChangeover.Instance == null ? end == 1 : CabChangeover.Instance.EndOf(this) == end);
                if (here && kb.commaKey.wasPressedThisFrame) { CabHands.Flick(); SetTail(true, !tailLeft); }
                if (here && kb.periodKey.wasPressedThisFrame) { CabHands.Flick(); SetTail(false, !tailRight); }
            }
            if (engineState != null && engineState.HeadlightOn != lastLegacySwitch)
                SetMode(engineState.HeadlightOn ? previousOnMode : ExteriorLightMode.Off);
        }
        bool Drives()
        {
            if (CabChangeover.Instance == null) return CabInteriorLighting.PlayerEnd() != 0 || !Application.isPlaying;
            return CabChangeover.Instance.Drives(this);
        }
        // Off -> Day -> Night -> Off (any other state, e.g. Tail, goes to Day)
        public void CycleMode() { SetMode(mode == ExteriorLightMode.Dim ? ExteriorLightMode.Bright : mode == ExteriorLightMode.Bright ? ExteriorLightMode.Off : ExteriorLightMode.Dim); }
        public void SetMode(ExteriorLightMode value)
        {
            ModeCommand++;
            mode = value;
            tailLeft = tailRight = value == ExteriorLightMode.Tail;
            if (value != ExteriorLightMode.Off && value != ExteriorLightMode.Tail) previousOnMode = value;
            Apply();
        }
        public void SetMarker(bool on) { markerOn = on; Apply(); }
        public void SetDitch(bool on) { ditchOn = on; Apply(); }
        public void SetDitchFlash(bool on) { ditchFlash = on; Apply(); }
        // flashing: the two ditch lamps alternate twice a second
        bool DitchPhase(int i) { if (!ditchFlash) return true; bool a = Mathf.FloorToInt(Time.time * 2f) % 2 == 0; return i == 0 ? a : !a; }
        float lastPhase = -1;
        void LateUpdate() { if (ditchOn && ditchFlash) { float ph = Mathf.FloorToInt(Time.time * 2f); if (ph != lastPhase) { lastPhase = ph; ApplyDitch(); } } ReviewPanel(); }
        void ApplyDitch()
        {
            if (ditchBeams == null) return; properties ??= new MaterialPropertyBlock();
            for (int i = 0; i < ditchBeams.Length; i++)
            {
                bool on = isActiveAndEnabled && powerAvailable && ditchOn && DitchPhase(i);
                if (ditchBeams[i] != null) { ditchBeams[i].enabled = on; ditchBeams[i].intensity = on ? 220 : 0; ditchBeams[i].color = new Color(1, .93f, .8f); }
                if (ditchEmitters != null && i < ditchEmitters.Length && ditchEmitters[i] != null) { ditchEmitters[i].GetPropertyBlock(properties); properties.SetColor("_EmissionColor", on ? new Color(1, .93f, .8f) * 12f : Color.black); ditchEmitters[i].SetPropertyBlock(properties); }
            }
        }
        public void SetTail(bool left, bool on)
        {
            if (left) tailLeft = on; else tailRight = on;
            if (mode == ExteriorLightMode.Tail && !(tailLeft && tailRight)) mode = tailLeft || tailRight ? ExteriorLightMode.Tail : ExteriorLightMode.Off;
            if (mode != ExteriorLightMode.Tail && tailLeft && tailRight) mode = ExteriorLightMode.Tail;
            Apply();
        }
        public void SetPowerAvailable(bool available) { powerAvailable = available; Apply(); }
        public void Refresh() { Apply(); }
        bool IsLeft(int i) { return beams[i] != null && transform.InverseTransformPoint(beams[i].transform.position).x < 0; }
        void Apply()
        {
            lastLegacySwitch = mode != ExteriorLightMode.Off;
            if (engineState != null) engineState.HeadlightOn = lastLegacySwitch;
            ApplyDitch();
            if (beams == null || emitters == null || marker == null) return;
            properties ??= new MaterialPropertyBlock();
            bool head = mode == ExteriorLightMode.Dim || mode == ExteriorLightMode.Bright;
            for (int i = 0; i < beams.Length; i++)
            {
                bool small = marker[i];
                bool red = small && (IsLeft(i) ? tailLeft : tailRight);
                bool white = small && !red && (markerOn || mode == ExteriorLightMode.Marker || head);
                bool active = isActiveAndEnabled && powerAvailable && (small ? red || white : head);
                var color = red ? new Color(1,.025f,.012f) : new Color(1,.86f,.69f);
                float intensity = small ? (red ? 3 : 5) :
                    (i == 0 ? (mode == ExteriorLightMode.Bright ? 7000 : 1100) : (mode == ExteriorLightMode.Bright ? 1800 : 350));
                if (beams[i] != null)
                {
                    beams[i].enabled = active; beams[i].color = color; beams[i].intensity = active ? intensity : 0;
                    if (!small) { beams[i].spotAngle = mode == ExteriorLightMode.Bright ? (i == 0 ? 22 : 40) : (i == 0 ? 32 : 48); }
                }
                if (glows != null && i < glows.Length && glows[i] != null)
                {
                    float ga = !active ? 0f : small ? .45f : mode == ExteriorLightMode.Bright ? .75f : .45f;
                    glows[i].GetPropertyBlock(properties); properties.SetColor("_Tint", new Color(color.r, color.g, color.b, ga)); glows[i].SetPropertyBlock(properties);
                }
                if (shafts != null && i < shafts.Length && shafts[i] != null)
                {
                    float sa = !active || small ? 0f : mode == ExteriorLightMode.Bright ? .11f : .04f;
                    shafts[i].GetPropertyBlock(properties); properties.SetColor("_Tint", new Color(color.r, color.g, color.b, sa)); shafts[i].SetPropertyBlock(properties);
                }
                if (emitters[i] == null) continue;
                emitters[i].GetPropertyBlock(properties);
                properties.SetColor("_EmissionColor", active ? color * (small ? 4 : mode == ExteriorLightMode.Bright ? 14 : 6f) : Color.black);
                properties.SetColor("_BaseColor", active ? color : new Color(.24f,.22f,.17f));
                emitters[i].SetPropertyBlock(properties);
            }
        }
        void OnDisable()
        {
            panel?.Remove(); panel = null;
            if (beams != null) foreach (var beam in beams) if (beam != null) beam.enabled = false;
            if (emitters == null) return;
            properties ??= new MaterialPropertyBlock();
            foreach (var surface in emitters) if (surface != null)
            {
                surface.GetPropertyBlock(properties); properties.SetColor("_EmissionColor", Color.black); surface.SetPropertyBlock(properties);
            }
        }
        InteractPanel panel;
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
            var p = panel = new InteractPanel(PanelDock.TopRight, 380f, folded: "外部照明", icon: Icon.Headlight);
            p.Text(() => "前照灯（H）", InteractTheme.Small, InteractTheme.TextSoft);
            p.Dials(new InteractPanel.Chip("关", () => SetMode(ExteriorLightMode.Off), () => mode == ExteriorLightMode.Off).With(Icon.Off),
                new InteractPanel.Chip("日间", () => SetMode(ExteriorLightMode.Dim), () => mode == ExteriorLightMode.Dim).With(Icon.SunSoft),
                new InteractPanel.Chip("夜间", () => SetMode(ExteriorLightMode.Bright), () => mode == ExteriorLightMode.Bright).With(Icon.Headlight));
            p.Space(6f);
            p.Text(() => "灯组", InteractTheme.Small, InteractTheme.TextSoft);
            p.Dials(new InteractPanel.Chip("标志灯 K", () => SetMarker(!markerOn), () => markerOn).With(Icon.Marker),
                new InteractPanel.Chip("沟灯 G", () => SetDitch(!ditchOn), () => ditchOn).With(Icon.Ditch),
                new InteractPanel.Chip("闪烁 ;", () => SetDitchFlash(!ditchFlash), () => ditchFlash).With(Icon.Flash),
                new InteractPanel.Chip("左尾灯 ,", () => SetTail(true, !tailLeft), () => tailLeft).With(Icon.TailLeft),
                new InteractPanel.Chip("右尾灯 .", () => SetTail(false, !tailRight), () => tailRight).With(Icon.TailRight),
                new InteractPanel.Chip("电源", () => SetPowerAvailable(!powerAvailable), () => powerAvailable).With(Icon.Power));
        }
    }
}
