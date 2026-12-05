using UnityEngine;
using RailwayRenaissance.UI.Interact;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace RailwayRenaissance.Cab
{
    public sealed class CabStartupPointer : MonoBehaviour
    {
        [SerializeField] Camera viewCamera;
        [SerializeField] LayerMask interactionMask = ~0;
        string drivingHint;
        InteractPanel hintPanel;
        void OnDisable() { hintPanel?.Remove(); hintPanel = null; }
        public void Configure(Camera camera, int mask) { viewCamera = camera; interactionMask = mask; }
        void OnEnable() { if (viewCamera == null) viewCamera = Camera.main; }
        void Update()
        {
            if (GetComponent<CabContextInteraction>() != null) return;
            var mouse = InteractPanel.ExternalShown ? null : Mouse.current;      // the tablet is up over the world: clicks are its
            drivingHint = null;
            if (mouse == null || viewCamera == null) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            var simulation=GetComponent<CabSimulationDriver>();
            if(!AimInput.Locked&&simulation!=null&&simulation.isActiveAndEnabled&&simulation.BlocksPointer(AimInput.Position))return;
            var ray = viewCamera.ScreenPointToRay(AimInput.Position);
            CabPhysicsQueries.Prepare();
            if (Physics.Raycast(ray, out var hover, 4f, interactionMask, QueryTriggerInteraction.Ignore))
            {
                var driving = hover.collider.GetComponentInParent<CabDrivingTarget>();
                if (driving != null) drivingHint = driving.Hint;
            }
            bool primary = mouse.leftButton.wasPressedThisFrame;
            bool secondary = mouse.rightButton.wasPressedThisFrame;
            if (!primary && !secondary || PromptFocus.Busy) return;
            if (hover.collider != null && hover.collider.GetComponentInParent<CabHandbrakePrompt>() != null) return;   // worked through its action prompt
            ActivateRay(ray, secondary && !primary);
        }
        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            if (drivingHint == null) { hintPanel?.Remove(); hintPanel = null; return; }
            if (hintPanel == null || !hintPanel.Alive)
            {
                hintPanel?.Remove(); var p = hintPanel = new InteractPanel(PanelDock.TopCenter, 640f).Offset(24f, 88f).Passive();
                var main = p.Text(() => drivingHint, InteractTheme.Body, InteractTheme.Text, true); main.style.unityTextAlign = TextAnchor.MiddleCenter;
                p.Text(() => "左键增加／施加 · 右键减少／缓解 · F2 收起测试面板", InteractTheme.Small).style.unityTextAlign = TextAnchor.MiddleCenter;
            }
            hintPanel.Refresh();
        }
        public bool ActivateRay(Ray ray, bool secondary = false)
        {
            CabPhysicsQueries.Prepare();
            if (!Physics.Raycast(ray, out var hit, 4f, interactionMask, QueryTriggerInteraction.Ignore)) return false;
            var target = hit.collider.GetComponent<CabStartupClickTarget>();
            if (target != null) { CabHands.Tap(hit.point); return target.Activate(secondary); }
            var driving = hit.collider.GetComponentInParent<CabDrivingTarget>();
            if (driving == null) return false;
            CabHands.Do(RailwayRenaissance.Characters.HandGesture.Grip, hit.point, hit.transform.up * (secondary ? -.05f : .05f));
            return driving.Activate(secondary);
        }
    }
}
