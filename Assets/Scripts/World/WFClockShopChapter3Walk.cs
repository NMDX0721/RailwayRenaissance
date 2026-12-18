#if UNITY_EDITOR
using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// A single-room rehearsal, never installed on the corridor or in a player build.
    /// No input or persistent state is registered outside the opt-in preview.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WFClockShopChapter3Walk : MonoBehaviour
    {
        public CharacterController Body;
        public Camera View;
        public Transform Frame, Supper, SecondHand;
        public Transform[] Pendulums;
        public Texture2D Photograph;
        public Font CaptionFont;
        public bool AfterReveal { get; private set; }
        public bool Inspecting { get; private set; }
        public bool AtSupper => Body && Supper && Body.transform.position.z > 4.65f &&
            (Vector3.ProjectOnPlane(Supper.position - Body.transform.position, Vector3.up)).sqrMagnitude < 4f;
        public bool AtFrame
        {
            get
            {
                if (!View || !Frame) return false;
                Vector3 delta = Frame.position - View.transform.position;
                return delta.z > 0 && delta.sqrMagnitude < 1.9f * 1.9f &&
                       Vector3.Dot(View.transform.forward, delta.normalized) > .78f &&
                       !Physics.Linecast(View.transform.position, Frame.position, Physics.DefaultRaycastLayers,
                           QueryTriggerInteraction.Ignore);
            }
        }

        float yaw, pitch;
        bool hideHelp;
        GUIStyle label;

        void Start()
        {
            if (!Body || !View || !Supper || !Frame)
            {
                Debug.LogError("[ClockShop] Incomplete rehearsal rig; no controls attached.", this);
                enabled = false;
                return;
            }
            Vector3 rotation = View.transform.localEulerAngles;
            yaw = rotation.y;
            pitch = Mathf.DeltaAngle(0, rotation.x);
            SetDemoReveal(false);
        }

        // This advances only a disposable preview. The shipping story must supply the after-dinner gate.
        public void SetDemoReveal(bool revealed)
        {
            AfterReveal = revealed;
            Inspecting = false;
        }

        public bool TryInspect()
        {
            if (!AfterReveal || !Photograph || !AtFrame || InteractPanel.ModalShown) return false;
            Inspecting = true;
            return true;
        }

        public void ClosePhoto() => Inspecting = false;

        void Update()
        {
            float time = Time.timeSinceLevelLoad;
            if (SecondHand) SecondHand.localRotation = Quaternion.Euler(0, 0, -6 * (12 + time));
            if (Pendulums != null)
                for (int i = 0; i < Pendulums.Length; ++i)
                    if (Pendulums[i])
                        Pendulums[i].localRotation = Quaternion.Euler(0, 0,
                            Mathf.Sin(time * (5.1f + .09f * i) + i * 1.36f) * 9);

            var keys = Keyboard.current;
            if (!Application.isFocused || keys == null || InteractPanel.ModalShown) return;
            if (Inspecting)
            {
                if (keys.eKey.wasPressedThisFrame || keys.escapeKey.wasPressedThisFrame) ClosePhoto();
                return;
            }
            if (keys.hKey.wasPressedThisFrame) hideHelp = !hideHelp;
            if (keys.gKey.wasPressedThisFrame && AtSupper) SetDemoReveal(!AfterReveal);
            if (keys.eKey.wasPressedThisFrame && TryInspect()) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            float Axis(Key a, Key b) => (keys[a].isPressed ? 1f : 0f) - (keys[b].isPressed ? 1f : 0f);
            yaw += Axis(Key.RightArrow, Key.LeftArrow) * 83f * dt;
            pitch += Axis(Key.DownArrow, Key.UpArrow) * 72f * dt;
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 aim = mouse.delta.ReadValue();
                yaw += aim.x * .13f;
                pitch -= aim.y * .13f;
            }
            pitch = Mathf.Clamp(pitch, -67f, 72f);
            Vector3 direction = new Vector3(Axis(Key.D, Key.A), 0, Axis(Key.W, Key.S));
            Vector3 velocity = Quaternion.Euler(0, yaw, 0) * Vector3.ClampMagnitude(direction, 1f) * 1.95f;
            Body.Move((velocity + Vector3.down * 2f) * dt);
            View.transform.SetPositionAndRotation(Body.transform.position + Vector3.up * 1.54f,
                Quaternion.Euler(pitch, yaw, 0));
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || InteractPanel.ModalShown || (!Inspecting && hideHelp)) return;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, font = CaptionFont };
                label.normal.textColor = new Color(1, .94f, .78f);
            }
            label.fontSize = Mathf.Clamp(Screen.height / 46, 13, 28);
            float height = label.fontSize * 2;
            void Fill(Rect rect, Color color)
            {
                var saved = GUI.color;
                GUI.color = color;
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                GUI.color = saved;
            }
            string text;
            if (Inspecting && Photograph)
            {
                Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(.042f, .032f, .023f, .93f));
                float scale = Mathf.Min(.82f * Screen.width / Photograph.width, .80f * Screen.height / Photograph.height);
                float w = Photograph.width * scale, h = Photograph.height * scale;
                Rect page = new Rect((Screen.width - w) / 2, (Screen.height - h - height) / 2, w, h);
                Fill(new Rect(page.x - 5, page.y - 5, w + 10, h + 10), new Color(.77f, .69f, .53f));
                GUI.DrawTexture(page, Photograph, ScaleMode.ScaleToFit);
                text = "2051 年春  ·  雾峰站台     E / Esc  放下相框";
            }
            else if (AtSupper)
                text = AfterReveal ? "排演  ·  饭后，回柜台看看老照片     G  重置" : "排演  ·  三副碗筷     G  跳至饭后，模拟得知往事";
            else if (AtFrame)
                text = !Photograph ? "排演  ·  合影原件缺失，暂不可查看" :
                    AfterReveal ? "E  查看旧相框" : "饭还没吃，先去右边的后院。";
            else if (Body && Body.transform.position.z < .5f)
                text = "镇上钟表铺  ·  门外接驳待定     WASD  走动     方向键 / 按住右键  环顾     H  隐藏";
            else
                text = AfterReveal ? "回柜台，面对大钟下的旧相框。     E  查看" : "WASD  走动     方向键 / 按住右键  环顾     右侧门通后院     H  隐藏";
            var strip = new Rect(0, Screen.height - height - 9, Screen.width, height);
            Fill(strip, new Color(.065f, .045f, .03f, .79f));
            label.fontSize = Mathf.Max(10, Mathf.Min(label.fontSize, Mathf.FloorToInt(Screen.width * .98f / Mathf.Max(1, text.Length))));
            GUI.Label(strip, text, label);
        }
    }
}
#endif
