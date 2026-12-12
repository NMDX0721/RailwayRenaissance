using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using RailwayRenaissance.UI.Interact;

namespace RailwayRenaissance.Cab
{
    // Small cab lamps: timetable lamp (T) and writing-board lamp (N), one of each per cab, and the indicator lamp test (Y, held). Lamps are found by name in the scene (both cabs).
    // Each switch acts on the cab the player stands in.
    public sealed class CabDeskLamps : MonoBehaviour
    {
        public const string TimetableName = "Timetable_Lamp", WritingName = "Writing_Lamp";
        readonly List<Lamp> lamps = new List<Lamp>(); readonly List<Renderer> indicators = new List<Renderer>();
        MaterialPropertyBlock block; bool testing; CabInteriorLighting lighting;
        class Lamp { public string kind; public int end; public Light light; public Renderer head; public bool on; }
        public bool IsOn(string kind, int end) { foreach (var l in lamps) if (l.kind == kind && l.end == end) return l.on; return false; }
        public int Count => lamps.Count;
        public int IndicatorCount => indicators.Count;
        void Start() { Scan(); }
        public void Scan()
        {
            lamps.Clear(); indicators.Clear(); lighting = FindAnyObjectByType<CabInteriorLighting>();
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                string kind = l.name == TimetableName + "_Light" ? TimetableName : l.name == WritingName + "_Light" ? WritingName : null; if (kind == null) continue;
                var head = l.transform.parent != null ? l.transform.parent.GetComponentInChildren<Renderer>() : null;
                lamps.Add(new Lamp { kind = kind, end = l.transform.position.z < 30f ? 1 : 3, light = l, head = head }); l.enabled = false;
            }
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include))
            {
                var m = r.sharedMaterial; if (m == null) continue;
                if (m.name.StartsWith("CabRear_Lamp")) indicators.Add(r);
            }
        }
        public void Toggle(string kind, int end) { foreach (var l in lamps) if (l.kind == kind && l.end == end) { l.on = !l.on; Apply(); } }
        void Update()
        {
            var kb = Keyboard.current; if (kb == null) return;
            if (InteractPanel.ExternalShown) { if (testing) SetLampTest(false); return; }      // the tablet is up over the world: its keys are not the cab's
            int end = CabInteriorLighting.PlayerEnd();
            if (end != 0 && kb.tKey.wasPressedThisFrame) { CabHands.Flick(); Toggle(TimetableName, end); }
            if (end != 0 && kb.nKey.wasPressedThisFrame) { CabHands.Flick(); Toggle(WritingName, end); }
            bool t = end != 0 && kb.yKey.isPressed; if (t != testing) SetLampTest(t);
        }
        void Apply()
        {
            if (block == null) block = new MaterialPropertyBlock();
            bool power = lighting == null || lighting.MainPower || lighting.BatteryPower;
            foreach (var l in lamps)
            {
                bool on = l.on && power; if (l.light != null) l.light.enabled = on;
                if (l.head != null) { l.head.GetPropertyBlock(block); block.SetColor("_EmissionColor", on ? new Color(1f, .8f, .5f) * 2.5f : Color.black); l.head.SetPropertyBlock(block); }
            }
        }
        // lamp test: every indicator lamp lights at full strength while the switch is held
        public bool LampTestActive => testing;
        public void SetLampTest(bool on)
        {
            testing = on; if (block == null) block = new MaterialPropertyBlock();
            foreach (var r in indicators) { if (r == null) continue; if (testing) { r.GetPropertyBlock(block); block.SetColor("_EmissionColor", new Color(.4f, 1f, .45f) * 3f); r.SetPropertyBlock(block); } else r.SetPropertyBlock(null); }
        }
    }
}
