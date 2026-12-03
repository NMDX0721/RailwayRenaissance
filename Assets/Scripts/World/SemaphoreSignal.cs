using UnityEngine;

namespace RailwayRenaissance.World
{
    /// <summary>机械臂板信号机控制器：切换 0° 水平红灯（禁止）与 -45° 上扬绿灯（准许）。</summary>
    public sealed class SemaphoreSignal : MonoBehaviour
    {
        [SerializeField] Transform armPivot;
        [SerializeField] Renderer lensRenderer;
        [SerializeField] Light beaconLight;
        [SerializeField] Material redMat;
        [SerializeField] Material greenMat;
        [SerializeField] bool isProceed;

        float currentAngle;

        public bool IsProceed
        {
            get => isProceed;
            set
            {
                isProceed = value;
                ApplyAspect(immediate: false);
            }
        }

        public float CurrentArmAngle => armPivot != null ? armPivot.localEulerAngles.z : currentAngle;

        public void Bind(Transform pivot, Renderer lens, Light lightComp, Material red, Material green, bool proceed = false)
        {
            armPivot = pivot;
            lensRenderer = lens;
            beaconLight = lightComp;
            redMat = red;
            greenMat = green;
            isProceed = proceed;
            ApplyAspect(immediate: true);
        }

        void Start() => ApplyAspect(immediate: true);

        void Update()
        {
            float target = isProceed ? -45f : 0f;
            currentAngle = Mathf.MoveTowards(currentAngle, target, 120f * Time.deltaTime);
            if (armPivot != null) armPivot.localRotation = Quaternion.Euler(0f, 0f, currentAngle);
        }

        public void ApplyImmediate(bool proceed)
        {
            isProceed = proceed;
            ApplyAspect(immediate: true);
        }

        void ApplyAspect(bool immediate)
        {
            float target = isProceed ? -45f : 0f;
            if (immediate)
            {
                currentAngle = target;
                if (armPivot != null) armPivot.localRotation = Quaternion.Euler(0f, 0f, currentAngle);
            }
            if (lensRenderer != null) lensRenderer.sharedMaterial = isProceed ? greenMat : redMat;
            if (beaconLight != null) beaconLight.color = isProceed ? new Color(0.25f, 1f, 0.45f) : new Color(1f, 0.25f, 0.18f);
        }
    }
}
