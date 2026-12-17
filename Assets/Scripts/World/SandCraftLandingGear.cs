using UnityEngine;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 沙艇可收放起落架（目前用于「沙雕号」WF_SandGunship_Eagle）。
    /// FBX 内每条腿是一个以铰链为原点的独立网格，命名为 Eagle_GearLeg_{R|L}_{F|R}。
    /// 起飞离地后收起，落地前放下。收起时腿绕本地「前向轴」向机腹内侧折 90°。
    /// 首次接入请在编辑器里确认转向：若腿向外翻，勾选 invertSign；若轴不对，改 hingeAxis。
    /// </summary>
    public sealed class SandCraftLandingGear : MonoBehaviour
    {
        [Header("手动 / 自动")]
        [Tooltip("勾选后按离地高度自动收放；否则用 Retracted。")]
        public bool autoMode = true;
        public bool Retracted;
        [Tooltip("离地高于该值（米）自动收起。")]
        public float autoRetractAltitude = 3.0f;
        [Tooltip("自动模式下检测地面的最大射线距离。")]
        public float groundProbeDistance = 60f;
        public LayerMask groundMask = ~0;

        [Header("动作")]
        public float retractAngle = 90f;
        public float degreesPerSecond = 70f;
        [Tooltip("Blender 的前向 +Y 导入 Unity 后对应本地 Z。")]
        public Vector3 hingeAxis = Vector3.forward;
        public bool invertSign;

        Transform[] legs;
        float[] sign;
        Quaternion[] rest;
        float t;

        void Awake()
        {
            var list = new System.Collections.Generic.List<Transform>();
            foreach (var tr in GetComponentsInChildren<Transform>(true))
                if (tr.name.StartsWith("Eagle_GearLeg_")) list.Add(tr);
            legs = list.ToArray();
            sign = new float[legs.Length];
            rest = new Quaternion[legs.Length];
            for (int i = 0; i < legs.Length; i++)
            {
                rest[i] = legs[i].localRotation;
                sign[i] = legs[i].name.Contains("_R_") ? 1f : -1f;
            }
        }

        public void SetRetracted(bool value)
        {
            autoMode = false;
            Retracted = value;
        }

        void Update()
        {
            if (legs == null || legs.Length == 0) return;
            if (autoMode)
            {
                bool grounded = Physics.Raycast(transform.position, Vector3.down, out var hit, groundProbeDistance, groundMask, QueryTriggerInteraction.Ignore)
                                && hit.distance <= autoRetractAltitude;
                Retracted = !grounded;
            }
            float step = degreesPerSecond / Mathf.Max(1f, retractAngle) * Time.deltaTime;
            t = Mathf.MoveTowards(t, Retracted ? 1f : 0f, step);
            float eased = t * t * (3f - 2f * t);
            float flip = invertSign ? -1f : 1f;
            for (int i = 0; i < legs.Length; i++)
                legs[i].localRotation = rest[i] * Quaternion.AngleAxis(sign[i] * flip * retractAngle * eased, hingeAxis);
        }
    }
}
