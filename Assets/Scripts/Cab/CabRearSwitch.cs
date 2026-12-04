using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Rear-wall switch panel toggle for the cab ceiling lights (室内灯). The lever is authored in the ON pose (tilted up).
    [DisallowMultipleComponent]
    public sealed class CabRearSwitch : MonoBehaviour, IHandDriven
    {
        float? pushed;
        public bool IsOn => lighting != null && lighting.CabCeilingOn;
        public void Hand(float amount, bool lastStep) => pushed = Mathf.Lerp(IsOn ? 0f : offAngle, IsOn ? offAngle : 0f, amount * .8f);
        public void Free(bool done) => pushed = null;
        [SerializeField] CabInteriorLighting lighting;
        [SerializeField] float offAngle = -50f;
        Spring lever; bool set;
        void Start() { if (lighting == null) lighting = FindAnyObjectByType<CabInteriorLighting>(); Refresh(); }
        public void Toggle()
        {
            if (lighting == null) lighting = FindAnyObjectByType<CabInteriorLighting>();
            if (lighting == null) return;
            lighting.SetCabCeiling(!lighting.CabCeilingOn);
            CabFeel.Sound(CabNoise.Click, transform.position);
            Refresh();
        }
        void Update() { if (lighting != null) Refresh(); }
        void Refresh()
        {
            if (lighting == null) return;
            float goal = pushed ?? (lighting.CabCeilingOn ? 0 : offAngle);
            if (!Application.isPlaying || !set) { set = true; lever = new Spring(goal); }
            else lever.Step(goal, 520f, 22f, Time.unscaledDeltaTime, Mathf.Min(offAngle, 0f) - 3f, Mathf.Max(offAngle, 0f) + 3f, .35f);
            transform.localRotation = Quaternion.Euler(lever.value, 0, 0);
        }
    }
}
