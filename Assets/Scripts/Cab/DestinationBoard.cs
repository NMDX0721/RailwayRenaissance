using UnityEngine;
using UnityEngine.InputSystem;
using RailwayRenaissance.UI.Interact;

namespace RailwayRenaissance.Cab
{
    // Exterior destination indicator beside the side doors (full-colour LED board). The backlight has its own switch (B, in a cab); the text follows the next station.
    [ExecuteAlways]
    public sealed class DestinationBoard : MonoBehaviour
    {
        [SerializeField] TextMesh[] texts, fixedTexts; [SerializeField] Renderer[] plates; [SerializeField] bool lit = true;
        public bool Lit => lit;
        public void Bind(TextMesh[] t, Renderer[] p, TextMesh[] fixedT = null) { texts = t; plates = p; fixedTexts = fixedT; Apply(); }
        public void SetLit(bool on) { lit = on; Apply(); }
        void Update()
        {
            if (!Application.isPlaying) return;
            var kb = InteractPanel.ExternalShown ? null : Keyboard.current; if (kb != null && kb.bKey.wasPressedThisFrame && CabInteriorLighting.PlayerEnd() != 0) { CabHands.Flick(); SetLit(!lit); }
            var s = FindAnyObjectByType<CabEngineState>(); if (s == null || texts == null || string.IsNullOrEmpty(s.NextStationName) || texts.Length < 2 || texts[0] == null) return;
            if (texts[0].text != s.NextStationName) { texts[0].text = s.NextStationName; if (!string.IsNullOrEmpty(s.NextStationNameEn)) texts[1].text = s.NextStationNameEn; }
        }
        void Apply()
        {
            // the dot grid of the screen and the lit text share the board's own plane (origin and axes in world space)
            var o = transform.position; var bx = transform.right; var by = transform.up;
            if (texts != null) foreach (var t in texts) if (t != null) { var r = t.GetComponent<Renderer>(); if (r != null) { r.enabled = lit; Board(r, o, bx, by); } }
            if (fixedTexts != null) foreach (var t in fixedTexts) if (t != null) { var r = t.GetComponent<Renderer>(); if (r != null) { var tb = new MaterialPropertyBlock(); r.GetPropertyBlock(tb); tb.SetColor("_Color", t.color); r.SetPropertyBlock(tb); } }
            if (plates != null) foreach (var r in plates) if (r != null) { var b = new MaterialPropertyBlock(); r.GetPropertyBlock(b); b.SetColor("_Tint", lit ? new Color(1f, .6f, .1f) : Color.black); b.SetVector("_BO", o); b.SetVector("_BX", bx); b.SetVector("_BY", by); r.SetPropertyBlock(b); }
        }
        static void Board(Renderer r, Vector3 o, Vector3 bx, Vector3 by) { var b = new MaterialPropertyBlock(); r.GetPropertyBlock(b); b.SetVector("_BO", o); b.SetVector("_BX", bx); b.SetVector("_BY", by); r.SetPropertyBlock(b); }
        void OnEnable() { Apply(); }
        void LateUpdate() { if (transform.hasChanged) { transform.hasChanged = false; Apply(); } }   // the train moves: keep the dot grid in the board's plane
    }
}
