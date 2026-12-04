using UnityEngine;

namespace RailwayRenaissance.World
{
    /// <summary>雾峰村道平交道口栏杆与警示灯控制器。</summary>
    public sealed class LevelCrossingGate : MonoBehaviour
    {
        [SerializeField] Transform leftBarPivot;
        [SerializeField] Transform rightBarPivot;
        [SerializeField] Light[] flashLights;
        [SerializeField] bool isClosed;

        float barAngle = 82f; // 0 = 水平封路，82 = 高举通行

        public bool IsClosed
        {
            get => isClosed;
            set => isClosed = value;
        }

        public float CurrentElevationDegrees => barAngle;

        public void Bind(Transform leftBar, Transform rightBar, Light[] lights, bool closed = false)
        {
            leftBarPivot = leftBar;
            rightBarPivot = rightBar;
            flashLights = lights;
            isClosed = closed;
            ApplyImmediate(closed);
        }

        public void ApplyImmediate(bool closed)
        {
            isClosed = closed;
            barAngle = closed ? 0f : 82f;
            ApplyAngles();
            ApplyLights(closed);
        }

        void Update()
        {
            float target = isClosed ? 0f : 82f;
            barAngle = Mathf.MoveTowards(barAngle, target, 90f * Time.deltaTime);
            ApplyAngles();
            ApplyLights(isClosed);
        }

        void ApplyAngles()
        {
            if (leftBarPivot != null) leftBarPivot.localRotation = Quaternion.Euler(0f, 0f, barAngle);
            if (rightBarPivot != null) rightBarPivot.localRotation = Quaternion.Euler(0f, 0f, -barAngle);
        }

        void ApplyLights(bool active)
        {
            if (flashLights == null) return;
            bool phaseA = Mathf.Repeat(Time.time * 2.4f, 1f) < 0.5f;
            for (int i = 0; i < flashLights.Length; i++)
            {
                if (flashLights[i] == null) continue;
                bool lit = active && ((i % 2 == 0) ? phaseA : !phaseA);
                flashLights[i].enabled = lit;
            }
        }
    }
}
