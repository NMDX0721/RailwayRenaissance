using System;
using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Soft things: signal flags flutter all the time and wave hard when clicked; the nest rustles. part = which entry was clicked.
    public sealed class MouseWiggleToy : MouseToy
    {
        [Serializable]
        public struct Item
        {
            public Transform target;
            public Vector3 axis;
            public float idleDegrees, kickDegrees, squash;
            public Quaternion rest;
            public Vector3 restPosition, lift;     // lift: how far the item rises while it is excited
        }

        public Item[] items = new Item[0];
        float[] energy;
        float time;

        public event Action<int> Clicked;

        public override void Click(int part)
        {
            Clicked?.Invoke(part);
            if (energy == null || energy.Length != items.Length) energy = new float[items.Length];
            if (part >= 0 && part < energy.Length) energy[part] = 1f;
        }

        public float Energy(int i) => energy != null && i < energy.Length ? energy[i] : 0f;

        public override void Step(float dt)
        {
            if (energy == null || energy.Length != items.Length) energy = new float[items.Length];
            time += dt;
            for (int i = 0; i < items.Length; i++)
            {
                var it = items[i]; if (it.target == null) continue;
                float e = energy[i];
                float a = it.idleDegrees * (Mathf.Sin(time * 1.7f + i * 2.1f) + .35f * Mathf.Sin(time * 4.3f + i)) + it.kickDegrees * e * Mathf.Sin(time * 11f + i * 1.3f);
                it.target.localRotation = it.rest * Quaternion.AngleAxis(a, it.axis);
                it.target.localPosition = it.restPosition + it.lift * Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, e * 2.2f));
                if (it.squash > 0f) { float s = it.squash * e * Mathf.Sin(time * 17f); it.target.localScale = new Vector3(1f + s * .5f, 1f - s, 1f + s * .5f); }
                energy[i] = Mathf.MoveTowards(e, 0f, dt * .45f);
            }
        }
    }
}
