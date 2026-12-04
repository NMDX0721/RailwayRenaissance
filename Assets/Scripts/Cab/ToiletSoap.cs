using System.Collections;
using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Wall soap dispenser: the pump head presses down, a dollop of soap drops into the basin and fades.
    public sealed class ToiletSoap : MonoBehaviour, IHandDriven
    {
        float pressed; bool gripped;
        public int Squeezes { get; private set; }
        public void Hand(float amount, bool lastStep) { Init(); if (busy) return; gripped = true; pressed = amount; Pump(); }
        public void Free(bool done) => gripped = false;
        void Pump() { if (pump != null) pump.localPosition = pumpRest + Vector3.down * (pressDepth * pressed); }
        void Update() { if (!gripped && !busy && pressed > 0f) { pressed = Mathf.MoveTowards(pressed, 0f, Time.deltaTime * 6f); Pump(); } }
        public Transform pump;             // pump head, moves down when pressed
        public Transform dollop;           // small white blob, hidden at rest
        public Vector3 tip;                // dollop start, local to this object's parent (the car)
        public float pressDepth = .014f;
        public Vector3 drift = new Vector3(-1.0f, 0f, 0f);   // toward the basin centre
        public float landY = .79f;
        Vector3 pumpRest; bool init, busy;
        void Init() { if (init) return; init = true; if (pump != null) pumpRest = pump.localPosition; if (dollop != null) dollop.gameObject.SetActive(false); }
        public void Squeeze() { Init(); if (busy) return; Squeezes++; CabFeel.Sound(CabNoise.Click, pump != null ? pump.position : transform.position, .5f); StartCoroutine(Run()); }
        IEnumerator Run()
        {
            busy = true;
            float t = pressed; pressed = 0f; gripped = false;
            while (t < 1) { t += Time.deltaTime / .16f; if (pump != null) pump.localPosition = pumpRest + Vector3.down * pressDepth * Mathf.SmoothStep(0, 1, t); yield return null; }
            if (dollop != null)
            {
                dollop.gameObject.SetActive(true); dollop.localScale = new Vector3(.010f, .013f, .010f); dollop.localPosition = tip;
                float vy = 0, age = 0;
                var pos = tip;
                while (pos.y > landY) { age += Time.deltaTime; vy -= 9.8f * Time.deltaTime; pos += new Vector3(drift.x * Time.deltaTime, vy * Time.deltaTime, 0); dollop.localPosition = pos; float s = 1f + Mathf.Min(vy * -.4f, .5f); dollop.localScale = new Vector3(.010f / Mathf.Sqrt(s), .013f * s, .010f / Mathf.Sqrt(s)); if (pump != null && age < .3f) { float u = Mathf.Clamp01(age / .3f); pump.localPosition = pumpRest + Vector3.down * pressDepth * (1 - Mathf.SmoothStep(0, 1, u)); } yield return null; }
                if (pump != null) pump.localPosition = pumpRest;
                dollop.localPosition = new Vector3(pos.x, landY, pos.z);
                float f = 0; while (f < 1) { f += Time.deltaTime / 1.6f; dollop.localScale = new Vector3(.016f, .006f, .016f) * (1f - f * .6f) ; yield return null; }
                dollop.gameObject.SetActive(false);
            }
            else { t = 1; while (t > 0) { t -= Time.deltaTime / .18f; if (pump != null) pump.localPosition = pumpRest + Vector3.down * pressDepth * Mathf.SmoothStep(0, 1, t); yield return null; } }
            if (pump != null) pump.localPosition = pumpRest;
            busy = false;
        }
    }
}
