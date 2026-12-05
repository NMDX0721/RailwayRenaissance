using System.Collections.Generic;
using System.Text.RegularExpressions;
using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace RailwayRenaissance.Cab
{
    // Reading an instrument: a left click on a dial or a screen brings the eye up to it, any further click (or Esc, right click, a
    // movement or view key) takes it back. While the eye is away nothing else in the cab answers.
    [DefaultExecutionOrder(-150)]
    public sealed class CabGaugeZoom : MonoBehaviour
    {
        const float Reach = 2.2f, Seconds = .35f;
        // the glass of each dial in the console and gauge models, and the cab's screens
        static readonly Regex Faces = new Regex("Protective_Glass|MR_BC_Glass|BP_ER_Glass|Dial_Face|__Screen$");
        static CabGaugeZoom instance;
        public static bool Active => instance != null && instance.state != 0;
        public static bool Aimed => instance != null && instance.aimed != null;

        readonly List<Renderer> faces = new List<Renderer>();
        Camera cam; Renderer aimed; int state;          // 0 free, 1 at the instrument, -1 on the way back
        float t, homeFov, nearFov; Vector3 homePosition, nearPosition; Quaternion homeRotation, nearRotation;
        InteractPanel hint; string words;

        void OnEnable() => instance = this;
        void OnDisable() { Restore(); hint?.Remove(); hint = null; if (instance == this) instance = null; }

        void Start()
        {
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (Faces.IsMatch(r.name)) faces.Add(r);
        }

        public int FaceCount => faces.Count;

        Renderer Under(Ray ray)
        {
            Renderer best = null; float near = Reach;
            foreach (var r in faces)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                var box = r.bounds; box.Expand(.02f);
                if (box.IntersectRay(ray, out float d) && d < near) { near = d; best = r; }
            }
            if (best == null) return null;
            CabPhysicsQueries.Prepare();
            if (Physics.Raycast(ray, out var hit, near + .02f, ~0, QueryTriggerInteraction.Collide))
            {
                // a handle or a switch in front keeps its own click, and so does anything solid well short of the glass
                var c = hit.collider;
                if (c.GetComponentInParent<CabDrivingTarget>() != null || c.GetComponent<CabStartupClickTarget>() != null || c.GetComponent<MouseGrip>() != null || hit.distance < near - .15f) return null;
            }
            return best;
        }

        public bool Enter(Renderer face)
        {
            if (state != 0 || face == null || cam == null || cam.transform.parent == null) return false;
            var tr = cam.transform; var frame = tr.parent;
            homePosition = tr.localPosition; homeRotation = tr.localRotation; homeFov = cam.fieldOfView;
            var centre = frame.InverseTransformPoint(face.bounds.center);
            float size = Mathf.Max(.05f, face.bounds.extents.magnitude);
            var away = homePosition - centre; float far = away.magnitude;
            float distance = Mathf.Min(far, Mathf.Clamp(size * 3.2f, .24f, .6f));
            nearPosition = centre + away / Mathf.Max(far, .001f) * distance;
            nearRotation = Quaternion.LookRotation(centre - nearPosition, Vector3.up);
            nearFov = Mathf.Clamp(2f * Mathf.Atan(size * 1.25f / distance) * Mathf.Rad2Deg, 16f, 55f);
            state = 1; t = 0f; aimed = null;
            return true;
        }

        public void Leave() { if (state == 1) state = -1; }

        void Restore()
        {
            if (state == 0 || cam == null) { state = 0; return; }
            cam.transform.localPosition = homePosition; cam.transform.localRotation = homeRotation; cam.fieldOfView = homeFov; state = 0; t = 0f;
        }

        void Update()
        {
            if (cam == null) cam = Camera.main; if (cam == null) return;
            var mouse = Mouse.current; var keys = Keyboard.current;
            if (state == 1)
            {
                bool click = mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame);
                bool key = false;
                if (keys != null)
                    foreach (var k in new[] { keys.escapeKey, keys.wKey, keys.aKey, keys.sKey, keys.dKey, keys.spaceKey, keys.tabKey, keys.zKey, keys.cKey, keys.digit1Key, keys.digit2Key, keys.digit3Key, keys.digit4Key, keys.digit5Key, keys.digit6Key, keys.digit7Key, keys.digit8Key })
                        key |= k.wasPressedThisFrame;
                if (click && t > .05f || key || AimInput.Suspended) Leave();
                return;
            }
            if (state != 0) return;
            aimed = null;
            if (mouse == null || AimInput.Suspended || PromptFocus.Busy || GangwayWormholeFX.CameraLocked || CabMouseSleep.Asleep) return;
            var pointer = AimInput.Position;
            if (!AimInput.Locked && (InteractPanel.PointerOver(new Vector2(pointer.x, Screen.height - pointer.y)) || EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())) return;
            aimed = Under(cam.ScreenPointToRay(pointer));
            if (aimed != null && mouse.leftButton.wasPressedThisFrame) Enter(aimed);
        }

        void LateUpdate()
        {
            if (cam != null && state != 0)
            {
                t = Mathf.MoveTowards(t, state > 0 ? 1f : 0f, Mathf.Min(Time.unscaledDeltaTime, .05f) / Seconds);
                float e = Mathf.SmoothStep(0f, 1f, t); var tr = cam.transform;
                tr.localPosition = Vector3.Lerp(homePosition, nearPosition, e); tr.localRotation = Quaternion.Slerp(homeRotation, nearRotation, e);
                cam.fieldOfView = Mathf.Lerp(homeFov, nearFov, e);
                if (state < 0 && t <= 0f) Restore();
            }
            Hint(state > 0 ? "点击返回 · Esc" : state == 0 && aimed != null && !AimInput.Suspended ? "点击看特写" : null);
        }

        void Hint(string text)
        {
            if (text != words) { hint?.Remove(); hint = null; words = text; }
            if (text == null) return;
            if (hint == null || !hint.Alive)
            {
                hint?.Remove(); hint = new InteractPanel(PanelDock.TopCenter, 320f).Offset(24f, 150f).Passive();
                hint.Text(() => words, InteractTheme.Body, InteractTheme.Text, true).style.unityTextAlign = TextAnchor.MiddleCenter;
            }
            hint.Refresh();
        }
    }
}
