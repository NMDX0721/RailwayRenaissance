using UnityEngine;
using UnityEngine.SceneManagement;

namespace RailwayRenaissance.Cab
{
    /// <summary>
    /// 主台右侧机械速度表的指针驱动。表盘 0–150 km/h、260° 弧，与 tools/cab_reference 的刻度一致；
    /// 模型里指针的初始角就是零位。场景载入后自动挂到每个 Speed_Needle_Pivot 上，不改预制体。
    /// </summary>
    public sealed class CabSpeedometer : MonoBehaviour
    {
        public const float FullScaleKmh = 150f, SweepDegrees = 260f;
        const string PivotName = "Speed_Needle_Pivot";

        Quaternion zero;
        float shown;

        public float DisplayedKmh => shown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= Install;
            SceneManager.sceneLoaded += Install;
        }

        static void Install(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == PivotName && t.GetComponent<CabSpeedometer>() == null)
                        t.gameObject.AddComponent<CabSpeedometer>();
        }

        void Awake() => zero = transform.localRotation;

        void LateUpdate()
        {
            var state = CabEngineState.ActiveInstance;
            float target = state != null ? Mathf.Clamp(Mathf.Abs(state.CurrentSpeedKmh), 0f, FullScaleKmh) : 0f;
            // 机械表有一点阻尼，指针不瞬跳
            Show(Mathf.Lerp(shown, target, 1f - Mathf.Exp(-12f * Time.deltaTime)));
        }

        public void Show(float kmh)
        {
            shown = Mathf.Clamp(kmh, 0f, FullScaleKmh);
            transform.localRotation = zero * Quaternion.AngleAxis(-SweepDegrees * shown / FullScaleKmh, Vector3.up);
        }
    }
}
