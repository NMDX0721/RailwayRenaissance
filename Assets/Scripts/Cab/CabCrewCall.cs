using RailwayRenaissance.UI.Interact;
using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // The answer to a crew call point: the bell, an amber lamp beside it that breathes while the call waits, then the intercom and the
    // crew's reply with the lamp gone green. The point cannot be pressed again until the call is over.
    public sealed class CabCrewCall : MonoBehaviour
    {
        const float Wait = 2.8f, Shown = 4.5f;
        static readonly Color Amber = new Color(1f, .66f, .18f), Green = new Color(.35f, 1f, .62f);
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        HoloAction action; Transform lamp; Material glass; Light glow; InteractPanel reply;
        float since = -1f; bool answered;
        public bool Calling => since >= 0f;
        public bool Answered => Calling && answered;

        // every call point in the scene gets its answer
        public static void Fit()
        {
            foreach (var a in FindObjectsByType<HoloAction>(FindObjectsSortMode.None))
                if (a.word == "呼叫乘务" && a.GetComponent<CabCrewCall>() == null) a.gameObject.AddComponent<CabCrewCall>();
        }

        void Start()
        {
            action = GetComponent<HoloAction>(); if (action == null) return;
            action.Succeeded += Ring; action.available = () => !Calling && !CabCrewService.Busy; action.lockReason = "已呼叫，请稍候";
        }

        public void Ring()
        {
            if (Calling) return;
            since = Time.unscaledTime; answered = false; Lamp(true);
            CabFeel.Sound(CabNoise.Click, transform.position, .7f); CabFeel.Sound(CabNoise.Call, transform.position, .8f);
        }

        // a small lens on the end wall behind the point, built the first time it is needed
        void Lamp(bool on)
        {
            if (lamp == null)
            {
                var o = GameObject.CreatePrimitive(PrimitiveType.Sphere); o.name = "Call_Lamp"; Destroy(o.GetComponent<Collider>());
                lamp = o.transform; lamp.SetParent(transform.parent, false); o.layer = gameObject.layer;
                float outward = transform.localPosition.z - 2.045f, other = transform.localPosition.z - 15.63f;
                float away = Mathf.Abs(outward) < Mathf.Abs(other) ? Mathf.Sign(outward) : Mathf.Sign(other);       // from the wall into the saloon
                lamp.localPosition = transform.localPosition + new Vector3(0f, .11f, -away * .095f); lamp.localScale = new Vector3(.032f, .032f, .018f);
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                var r = o.GetComponent<Renderer>(); if (shader != null) r.sharedMaterial = glass = new Material(shader); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var l = new GameObject("Call_Glow"); l.transform.SetParent(lamp, false); l.transform.position = lamp.position + lamp.parent.TransformDirection(Vector3.forward * away * .06f);
                glow = l.AddComponent<Light>(); glow.type = LightType.Point; glow.range = .55f; glow.shadows = LightShadows.None;
            }
            lamp.gameObject.SetActive(on);
        }

        void Update()
        {
            if (!Calling) return;
            float t = Time.unscaledTime - since;
            if (!answered && t >= Wait)
            {
                answered = true; CabFeel.Sound(CabNoise.Answer, transform.position, .85f);
                reply = new InteractPanel(PanelDock.TopCenter, 520f, margin: 14f).Offset(0f, 118f);
                reply.Text(() => "乘务员", InteractTheme.Small, InteractTheme.Accent, true);
                reply.Text(() => "收到，马上就到您这边。", InteractTheme.Body, InteractTheme.Text);
            }
            var colour = answered ? Green : Amber;
            float level = answered ? 1f : .35f + .65f * (.5f + .5f * Mathf.Cos(t * 6.5f));
            if (glass != null) glass.SetColor(BaseColor, colour * (.35f + 1.4f * level));
            if (glow != null) { glow.color = colour; glow.intensity = .35f * level; }
            reply?.Refresh();
            if (t >= Wait + Shown) { End(); CabCrewService.Come(); }       // then somebody comes over
        }

        void End() { since = -1f; reply?.Remove(); reply = null; if (lamp != null) lamp.gameObject.SetActive(false); }

        void OnDisable() { if (Calling) End(); }
    }
}
