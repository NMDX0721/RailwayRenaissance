using System.Linq;
using RailwayRenaissance.UI.Interact;
using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Two things at each driving desk that are worked by hand: the horn (the desk button, or the cord that hangs ahead of the driver),
    // sounding for as long as it is held, and a three-position knob for the windscreen wipers.
    public static class CabDeskExtras
    {
        public static void Fit()
        {
            var all = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None);
            foreach (var push in all.Where(t => t.name == "Horn_Push"))
            {
                var renderer = push.GetComponent<Renderer>(); if (renderer == null) continue;
                var cab = push.root.Find("Wiper_Spindle_1") != null ? push.root : Cab(push);
                if (cab == null) continue;
                var button = renderer.bounds.center;
                var horn = cab.gameObject.AddComponent<CabHorn>(); horn.Build(push, button, cab);
                var wiper = cab.gameObject.AddComponent<CabWiper>(); wiper.Build(cab, button + cab.TransformDirection(new Vector3(-.085f, .004f, 0f)), renderer.sharedMaterial);
            }
        }

        // the car the desk belongs to: the nearest parent that also carries the wipers
        static Transform Cab(Transform from)
        {
            for (var t = from.parent; t != null; t = t.parent) if (t.Find("Wiper_Spindle_1") != null) return t;
            return null;
        }
    }

    public sealed class CabHorn : MonoBehaviour
    {
        const int Rate = 44100;
        static AudioClip clip;
        AudioSource voice; Transform handle; Vector3 rest; Renderer button; Vector3 buttonRest;
        float asked = -1f, level;
        public bool Sounding => level > .05f;
        public HoloAction Button { get; private set; }
        public HoloAction Cord { get; private set; }

        // one hand on the horn: it sounds for as long as it keeps being told to
        sealed class Grip : MonoBehaviour, IHandDriven
        {
            public CabHorn owner; public float from; public float Pulled { get; private set; }
            public void Hand(float amount, bool lastStep) { Pulled = amount; if (amount >= from) owner.Blow(); }
            public void Free(bool done) => Pulled = 0f;
        }

        public void Blow() => asked = Time.unscaledTime;

        public void Build(Transform push, Vector3 at, Transform cab)
        {
            button = push.GetComponent<Renderer>(); buttonRest = push.localPosition;
            if (clip == null) clip = Make();
            var o = new GameObject("Horn_Voice"); o.transform.SetParent(cab, false); o.transform.position = at + cab.TransformDirection(new Vector3(0f, .6f, -.8f));
            voice = o.AddComponent<AudioSource>(); voice.clip = clip; voice.loop = true; voice.playOnAwake = false; voice.spatialBlend = .6f; voice.minDistance = 4f; voice.maxDistance = 220f; voice.dopplerLevel = 0f; voice.volume = 0f;

            HoloAction Node(string name, Vector3 where, string word, float pulledFrom, out Grip grip)
            {
                var n = new GameObject(name) { layer = push.gameObject.layer }; n.transform.position = where; n.transform.SetParent(push, true);
                grip = n.AddComponent<Grip>(); grip.owner = this; grip.from = pulledFrom;
                var a = n.AddComponent<HoloAction>(); a.word = word; a.range = 1.35f; a.shy = true; a.holdSeconds = 60f; a.follower = grip; return a;
            }
            Button = Node("Holo_Action_Horn", at + cab.up * .035f, "按汽笛", 0f, out _);

            // the pull cord: a thin line from the roof with a wooden handle
            var like = button.sharedMaterial;
            var low = at + cab.TransformDirection(new Vector3(-.55f, .80f, -.05f));
            var hang = new GameObject("Horn_Cord") { layer = push.gameObject.layer }.transform; hang.SetPositionAndRotation(low, cab.rotation); hang.SetParent(cab, true);
            CabCrewService.Solid(PrimitiveType.Cylinder, "Line", hang, low + cab.up * .235f, cab.rotation, new Vector3(.006f, .22f, .006f), like, new Color(.55f, .12f, .10f), .2f);
            CabCrewService.Solid(PrimitiveType.Cylinder, "Handle", hang, low, cab.rotation * Quaternion.Euler(0f, 0f, 90f), new Vector3(.028f, .055f, .028f), like, new Color(.42f, .22f, .09f), .45f);
            handle = hang; rest = hang.localPosition;
            Cord = Node("Holo_Action_Horn_Cord", low - cab.up * .02f, "拉汽笛绳", .85f, out var pull);
            Cord.direction = HoloDirection.Down; Cord.form = PromptForm.Slide;
            cordGrip = pull; buttonGrip = Button.GetComponent<Grip>();
        }
        Grip cordGrip, buttonGrip;

        void Update()
        {
            bool on = asked >= 0f && Time.unscaledTime - asked < .08f;
            level = Mathf.MoveTowards(level, on ? 1f : 0f, Time.unscaledDeltaTime * (on ? 14f : 6f));
            if (voice != null)
            {
                voice.volume = level * .55f * GameData.EffectsLevel; voice.pitch = Mathf.Lerp(.93f, 1f, level);
                if (level > 0f && !voice.isPlaying) voice.Play(); else if (level <= 0f && voice.isPlaying) voice.Stop();
            }
            if (on) CabEngineState.ActiveInstance?.TriggerHorn();
            if (handle != null && cordGrip != null) handle.localPosition = Vector3.MoveTowards(handle.localPosition, rest + Vector3.down * (.07f * cordGrip.Pulled), Time.unscaledDeltaTime * .9f);
            if (button != null && buttonGrip != null) button.transform.localPosition = buttonRest + button.transform.parent.InverseTransformVector(-transform.up * (buttonGrip.Pulled > 0f ? .004f : 0f));
        }

        static AudioClip Make()
        {
            var data = new float[Rate];                 // one second of whole cycles, so it loops without a seam
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, s = 0f;
                foreach (var f in new[] { 311f, 370f })
                    for (int h = 1; h <= 5; h++) s += Mathf.Sin(2f * Mathf.PI * f * h * t + h) / (h * h * .8f + .2f);
                data[i] = Mathf.Clamp(s * .28f * (1f + .05f * Mathf.Sin(2f * Mathf.PI * 6f * t)), -1f, 1f);
            }
            var made = AudioClip.Create("Cab_Horn", data.Length, 1, Rate, false); made.SetData(data, 0); return made;
        }
    }

    // Parallel wipers: arm and link swing about their feet while the blade stays upright and rides across the glass.
    public sealed class CabWiper : MonoBehaviour, IHandDial
    {
        const float Sweep = 55f, GlassTilt = 8f, Slow = 1.5f, Fast = .85f, Pause = 2.6f;
        sealed class Part { public Transform t; public Vector3 at; public Quaternion turn; public Vector3 foot; public bool rides; public Vector3 joint; }
        readonly System.Collections.Generic.List<Part> parts = new System.Collections.Generic.List<Part>();
        Transform knob; Quaternion knobRest; float goal, phase = -1f, wait;
        public float Level => goal;
        public int Mode => Mathf.RoundToInt(goal * 2f);        // off, now and then, fast
        public float Angle { get; private set; }
        public HoloAction Control { get; private set; }

        public void Turn(float level) { int was = Mode; goal = Mathf.Clamp01(level); if (Mode != was) { CabFeel.Sound(CabNoise.Click, knob.position, .6f); wait = 0f; } }
        public void Settle() { goal = Mode * .5f; }
        public Vector2 Travel(Camera cam) => Vector2.right * 220f;
        static readonly string[] Names = { "关", "间歇", "快速" };

        public void Build(Transform cab, Vector3 at, Material like)
        {
            foreach (var side in new[] { "-1", "1" })
            {
                var spindle = cab.Find("Wiper_Spindle_" + side); var coupling = cab.Find("Wiper_Blade_Coupling_" + side); if (spindle == null || coupling == null) continue;
                var foot = spindle.localPosition; var joint = coupling.localPosition;
                foreach (var name in new[] { "Wiper_Spring_Arm_", "Wiper_Parallel_Link_", "Wiper_Blade_Spine_", "Wiper_Rubber_Blade_", "Wiper_Blade_Coupling_" })
                {
                    var t = cab.Find(name + side); if (t == null) continue;
                    parts.Add(new Part { t = t, at = t.localPosition, turn = t.localRotation, joint = joint, rides = name.Contains("Blade"),
                                         foot = name.Contains("Link") ? foot + Vector3.right * .025f : foot });
                }
            }
            var up = cab.up;
            var root = new GameObject("Wiper_Knob") { layer = gameObject.layer }.transform; root.SetPositionAndRotation(at, cab.rotation); root.SetParent(cab, true);
            CabCrewService.Solid(PrimitiveType.Cylinder, "Collar", root, at + up * .002f, cab.rotation, new Vector3(.036f, .002f, .036f), like, new Color(.62f, .63f, .62f), .55f);
            knob = new GameObject("Turn") { layer = root.gameObject.layer }.transform; knob.SetPositionAndRotation(at, cab.rotation); knob.SetParent(root, true); knobRest = knob.localRotation;
            CabCrewService.Solid(PrimitiveType.Cylinder, "Cap", knob, at + up * .012f, cab.rotation, new Vector3(.024f, .009f, .024f), like, new Color(.08f, .08f, .09f), .4f);
            CabCrewService.Solid(PrimitiveType.Cube, "Mark", knob, at + up * .0222f + cab.TransformDirection(Vector3.back * .006f), cab.rotation, new Vector3(.003f, .0016f, .012f), like, new Color(.95f, .93f, .85f), .3f);
            var node = new GameObject("Holo_Action_Wiper") { layer = root.gameObject.layer }; node.transform.position = at + up * .045f; node.transform.SetParent(root, true);
            Control = node.AddComponent<HoloAction>(); Control.range = 1.35f; Control.shy = true; Control.dial = this; Control.form = PromptForm.Slide;
            Control.aim = h => h.word = "雨刮 · " + Names[Mode]; Control.aim(Control);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            if (knob != null) knob.localRotation = Quaternion.RotateTowards(knob.localRotation, knobRest * Quaternion.Euler(0f, -45f + 90f * Mode * .5f, 0f), dt * 420f);
            if (Control != null) Control.word = "雨刮 · " + Names[Mode];
            // a stroke once begun is always finished, so the blades come to rest at the park position
            if (phase < 0f)
            {
                if (Mode == 0) return;
                wait -= dt; if (wait > 0f) return;
                phase = 0f;
            }
            phase += dt / (Mode == 2 ? Fast : Slow);
            if (phase >= 1f) { phase = -1f; wait = Mode == 1 ? Pause : 0f; Pose(0f); if (Mode > 0) CabFeel.Sound(CabNoise.Tick, knob.position, .15f); return; }
            Pose(Sweep * .5f * (1f - Mathf.Cos(phase * 2f * Mathf.PI)));
        }

        public void Pose(float degrees)
        {
            Angle = degrees;
            var turn = Quaternion.AngleAxis(-degrees, Quaternion.Euler(GlassTilt, 0f, 0f) * Vector3.forward);
            foreach (var p in parts)
            {
                if (p.rides) { var arm = p.joint - p.foot; p.t.localPosition = p.at + (turn * arm - arm); }
                else { p.t.localPosition = p.foot + turn * (p.at - p.foot); p.t.localRotation = turn * p.turn; }
            }
        }
    }
}
