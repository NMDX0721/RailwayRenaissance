using System;
using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Passenger-information display above the saloon end doors (Shinkansen-style bilingual board): next station in Chinese and English,
    // distance and speed from the cab state. Every string is data: labels and number formats are fields, station names come from the route
    // (CabEngineState.NextStationName / NextStationNameEn) or the fallback list below, and each text is scaled down to fit its own box,
    // so longer names or other languages never overlap the neighbouring field.
    public class SaloonInfoDisplay : MonoBehaviour
    {
        [Serializable] public struct Station { public string cn, en; }

        public TextMesh stationCn, stationEn, distance, speed, labelNext, labelDistance, labelSpeed, exitCn, exitEn;
        public float stationMaxWidth = .40f, englishMaxWidth = .40f, distanceMaxWidth = .22f, speedMaxWidth = .22f, labelMaxWidth = .42f, smallLabelMaxWidth = .22f;
        public string nextLabel = "下一站  Next Stop", distanceLabel = "距离  Dist.", speedLabel = "车速  Speed", exitCnText = "出口", exitEnText = "EXIT";
        public string speedFormat = "{0} km/h", kmFormat = "{0:0.0} km", mFormat = "{0} m";
        public Station[] fallbackStations = { new Station { cn = "雾峰", en = "Wufeng" }, new Station { cn = "分水岭", en = "Fenshuiling" }, new Station { cn = "茶山", en = "Chashan" } };
        public CabEngineState state;
        int index; float last = float.MaxValue, timer;
        readonly System.Collections.Generic.Dictionary<TextMesh, float> baseSize = new System.Collections.Generic.Dictionary<TextMesh, float>();

        void Update()
        {
            timer -= Time.deltaTime; if (timer > 0) return; timer = .5f;
            if (state == null) { state = FindAnyObjectByType<CabEngineState>(); if (state == null) return; }
            Refresh();
        }

        // Set the text, then shrink its character size so the rendered width stays inside maxWidth (local units of the board).
        void Put(TextMesh t, string text, float maxWidth)
        {
            if (t == null) return;
            if (!baseSize.TryGetValue(t, out var bs)) { bs = t.characterSize; baseSize[t] = bs; }
            t.characterSize = bs; t.text = text;
            var r = t.GetComponent<MeshRenderer>(); if (r == null) return;
            float scale = transform.lossyScale.x <= 0 ? 1 : transform.lossyScale.x;
            float w = r.bounds.size.x / scale;   // bounds follow the mesh built for the current text
            if (w > maxWidth && w > 0) t.characterSize = bs * maxWidth / w;
        }

        public void Refresh()
        {
            float d = state != null ? state.DistanceToNextStation : 1200f, v = state != null ? Mathf.Abs(state.CurrentSpeedKmh) : 0f;
            if (fallbackStations != null && fallbackStations.Length > 0 && d > last + 200f) index = (index + 1) % fallbackStations.Length;
            last = d;
            var fb = fallbackStations != null && fallbackStations.Length > 0 ? fallbackStations[index] : default;
            string cn = state != null && !string.IsNullOrEmpty(state.NextStationName) ? state.NextStationName : fb.cn;
            string en = state != null && !string.IsNullOrEmpty(state.NextStationNameEn) ? state.NextStationNameEn : (state != null && !string.IsNullOrEmpty(state.NextStationName) ? "" : fb.en);
            Put(labelNext, nextLabel, labelMaxWidth); Put(labelDistance, distanceLabel, smallLabelMaxWidth); Put(labelSpeed, speedLabel, smallLabelMaxWidth);
            Put(stationCn, cn, stationMaxWidth); Put(stationEn, en, englishMaxWidth);
            Put(distance, d >= 1000f ? string.Format(kmFormat, d / 1000f) : string.Format(mFormat, Mathf.RoundToInt(d)), distanceMaxWidth);
            Put(speed, string.Format(speedFormat, Mathf.RoundToInt(v)), speedMaxWidth);
            Put(exitCn, exitCnText, .15f); Put(exitEn, exitEnText, .15f);
        }
    }
}
