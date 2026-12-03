using RailwayRenaissance.UI.Interact;
using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Washing the hands as one little sequence: press the soap, rub, rinse under the running tap, shut the tap off.
    // It starts by itself when the soap is pressed and is dropped if the player walks away.
    public sealed class ToiletHandwash : MonoBehaviour
    {
        public enum Stage { Idle, Rub, Rinse, ShutOff }
        const float RinseSeconds = 2.2f, GiveUp = 40f;
        public ToiletSoap soap; public ToiletTap tap;
        public Stage Now { get; private set; }
        public int Washed { get; private set; }
        public HoloAction Rubbing { get; private set; }
        int squeezes; float rinsed, idle, cheer; InteractPanel hint; string line = "";

        void Start() { if (soap != null) squeezes = soap.Squeezes; }

        public Transform tapAt, soapAt;      // where the hand goes for each
        Vector3 Basin => Vector3.Lerp(tapAt.position, soapAt.position, .5f) + Vector3.down * .04f;

        void Show(string text)
        {
            line = text;
            if (hint == null)
            {
                hint = new InteractPanel(PanelDock.TopCenter, 420f, margin: 14f).Offset(0f, 118f);
                hint.Text(() => "洗手", InteractTheme.Small, InteractTheme.Accent, true);
                hint.Text(() => line, InteractTheme.Body, InteractTheme.Text);
            }
            hint.Refresh();
        }

        void Go(Stage next)
        {
            Now = next; idle = 0f;
            if (Rubbing != null) { Destroy(Rubbing.gameObject); Rubbing = null; }
            if (next == Stage.Rub)
            {
                var node = new GameObject("Holo_Action_Rub") { layer = soap.gameObject.layer }; node.transform.position = Basin; node.transform.SetParent(transform, true);
                Rubbing = node.AddComponent<HoloAction>(); Rubbing.range = 1.5f; Rubbing.singleUse = true;
                Rubbing.steps = new System.Collections.Generic.List<HoloStep>
                { new HoloStep("搓洗手心", HoloDirection.Rotate, 0f, PromptForm.Knob), new HoloStep("搓洗手背", HoloDirection.RotateBack, 0f, PromptForm.Knob) };
                Rubbing.Succeeded += () => { CabFeel.Sound(CabNoise.Rustle, Basin, .5f); rinsed = 0f; Go(Stage.Rinse); };
                Show("在水池上方搓出泡沫");
            }
            else if (next == Stage.Rinse) Show("打开水龙头冲干净");
            else if (next == Stage.ShutOff) Show("冲好了，把水龙头关上");
            else Drop();
        }

        void Drop() { hint?.Remove(); hint = null; if (Rubbing != null) { Destroy(Rubbing.gameObject); Rubbing = null; } Now = Stage.Idle; }

        void Update()
        {
            if (soap == null || tap == null || tapAt == null || soapAt == null) return;
            if (cheer > 0f) { cheer -= Time.unscaledDeltaTime; hint?.Refresh(); if (cheer <= 0f && Now == Stage.Idle) Drop(); }
            if (soap.Squeezes != squeezes) { squeezes = soap.Squeezes; if (Now == Stage.Idle) { cheer = 0f; Go(Stage.Rub); } }
            if (Now == Stage.Idle) return;
            var cam = Camera.main; idle += Time.unscaledDeltaTime;
            if (cam == null || (cam.transform.position - Basin).sqrMagnitude > 6.25f || idle > GiveUp || AtoCameraViews.AsMouse) { Drop(); return; }
            hint?.Refresh();
            if (Now == Stage.Rinse)
            {
                if (tap.Opening > .1f)
                {
                    rinsed += Time.unscaledDeltaTime * Mathf.Lerp(.5f, 1.2f, tap.Opening); idle = 0f;
                    Show("冲洗中 " + Mathf.RoundToInt(Mathf.Clamp01(rinsed / RinseSeconds) * 100f) + "%");
                    if (rinsed >= RinseSeconds) Go(Stage.ShutOff);
                }
            }
            else if (Now == Stage.ShutOff && tap.Opening <= 0f)
            {
                Washed++; InteractRecord.Add("washroom.hands"); CabFeel.Sound(CabNoise.Answer, Basin, .35f);
                Now = Stage.Idle; Show("洗干净了"); cheer = 2f;
            }
        }

        void OnDisable() => Drop();
    }
}
