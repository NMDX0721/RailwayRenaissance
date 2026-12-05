using UnityEngine;
using UnityEngine.InputSystem;
using RailwayRenaissance.Cab;
using RailwayRenaissance.UI.Interact;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 独立场景漫游与多尺度 3D 视角预览控制器（人眼 1.65 m 步行 / 0.20 m 五鼠贴地 / 自由巡检）。
    /// 当检测到场景内已接入 Claude 的 CabEngineState 列车控制时，本脚本自动停用让权，绝不抢占输入与相机。
    /// </summary>
    public sealed class CorridorFreeWalkPreview : MonoBehaviour
    {
        public enum PreviewScale { HumanWalk, MouseScale, FreeFly }

        [SerializeField] RailwayCorridorAlignment alignment;
        [SerializeField] PreviewScale mode = PreviewScale.HumanWalk;
        [SerializeField] bool lockCursorInPlay = false;
        [SerializeField] bool autoCycleTime = false;

        float yaw = -16f;
        float pitch = 4f;
        Vector3 eyePos;
        bool initialized;
        bool trainYielded;

        public PreviewScale CurrentMode => mode;
        public Vector3 CurrentEyePosition => eyePos;
        public float CurrentEyeHeight => mode == PreviewScale.MouseScale ? 0.20f : 1.65f;

        void Start()
        {
            if (FindAnyObjectByType<CabEngineState>() != null)
            {
                trainYielded = true;
                enabled = false;
                return;
            }
            if (alignment == null) alignment = FindAnyObjectByType<RailwayCorridorAlignment>();
            SnapToWufengPlatform();
        }

        public void SnapToWufengPlatform()
        {
            var cam = GetComponent<Camera>() ?? Camera.main;
            if (cam != null)
            {
                eyePos = cam.transform.position;
                Vector3 eul = cam.transform.eulerAngles;
                yaw = eul.y;
                pitch = eul.x > 180f ? eul.x - 360f : eul.x;
            }
            else
            {
                eyePos = new Vector3(4.2f, RailwayCorridorAlignment.RailDatum + 0.55f + 1.65f, RailwayCorridorAlignment.ZOrigin + 12f);
            }
            initialized = true;
        }

        public void SetMode(PreviewScale nextMode)
        {
            mode = nextMode;
            if (mode != PreviewScale.FreeFly) ProjectEyeOntoGround();
        }

        public bool ProjectEyeOntoGround()
        {
            Vector3 probeOrigin = new Vector3(eyePos.x, eyePos.y + 4.0f, eyePos.z);
            if (Physics.Raycast(probeOrigin, Vector3.down, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore))
            {
                eyePos.y = hit.point.y + CurrentEyeHeight;
                ApplyTransform();
                return true;
            }
            return false;
        }

        void Update()
        {
            if (trainYielded || !initialized) return;
            var kb = InteractPanel.ExternalShown ? null : Keyboard.current;      // the tablet is up over the world: the preview stands still
            var mouse = Mouse.current;
            if (kb == null) return;

            if (kb.vKey.wasPressedThisFrame)
            {
                mode = mode switch
                {
                    PreviewScale.HumanWalk => PreviewScale.MouseScale,
                    PreviewScale.MouseScale => PreviewScale.FreeFly,
                    _ => PreviewScale.HumanWalk
                };
                if (mode != PreviewScale.FreeFly) ProjectEyeOntoGround();
            }
            if (kb.gKey.wasPressedThisFrame)
            {
                foreach (var gate in FindObjectsByType<LevelCrossingGate>())
                    gate.IsClosed = !gate.IsClosed;
            }
            if (kb.hKey.wasPressedThisFrame)
            {
                foreach (var sig in FindObjectsByType<SemaphoreSignal>())
                    sig.IsProceed = !sig.IsProceed;
            }
            if (kb.tKey.wasPressedThisFrame)
            {
                if (CorridorAtmosphereController.Current != null)
                {
                    float h = CorridorAtmosphereController.Current.Hour;
                    float nextH = h < 8f ? 9.5f : (h < 11.5f ? 13.0f : (h < 15.5f ? 17.2f : (h < 18.0f ? 18.22f : (h < 20f ? 21.5f : 6.35f))));
                    CorridorAtmosphereController.Current.SetHour(nextH);
                }
                else if (CabDaylightEnvironment.Current != null)
                {
                    float h = CabDaylightEnvironment.Current.Hour;
                    float nextH = h < 13f ? 17.6f : (h < 20f ? 21.5f : 9.5f);
                    CabDaylightEnvironment.Current.SetHour(nextH);
                }
            }
            if (kb.lKey.wasPressedThisFrame && CorridorAtmosphereController.Current != null)
            {
                autoCycleTime = !autoCycleTime;
                CorridorAtmosphereController.Current.SetAutoAdvance(autoCycleTime, 4f);
            }

            if (mouse != null && (lockCursorInPlay || mouse.rightButton.isPressed))
            {
                Vector2 delta = mouse.delta.ReadValue();
                yaw += delta.x * 0.16f;
                pitch = Mathf.Clamp(pitch - delta.y * 0.16f, -82f, 82f);
            }

            Vector3 move = Vector3.zero;
            Quaternion flatRot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 fwd = mode == PreviewScale.FreeFly ? Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward : flatRot * Vector3.forward;
            Vector3 right = flatRot * Vector3.right;

            if (kb.wKey.isPressed) move += fwd;
            if (kb.sKey.isPressed) move -= fwd;
            if (kb.dKey.isPressed) move += right;
            if (kb.aKey.isPressed) move -= right;
            if (mode == PreviewScale.FreeFly)
            {
                if (kb.eKey.isPressed) move += Vector3.up;
                if (kb.qKey.isPressed) move += Vector3.down;
            }

            if (move.sqrMagnitude > 1e-5f)
            {
                float speed = mode switch
                {
                    PreviewScale.MouseScale => kb.leftShiftKey.isPressed ? 2.6f : 1.4f,
                    PreviewScale.FreeFly => kb.leftShiftKey.isPressed ? 42f : 16f,
                    _ => kb.leftShiftKey.isPressed ? 9.5f : 5.2f
                };
                eyePos += move.normalized * (speed * Time.deltaTime);
                if (mode != PreviewScale.FreeFly) ProjectEyeOntoGround();
            }

            ApplyTransform();
        }

        void ApplyTransform()
        {
            transform.SetPositionAndRotation(eyePos, Quaternion.Euler(pitch, yaw, 0f));
        }
    }
}
