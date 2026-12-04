using System.Collections.Generic;
using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RailwayRenaissance.Cab
{
    // The saloon's swivel seats and the seats in the two cabs: look at one within arm's reach to sit down in it (a saloon seat can also
    // be turned round). A driver's seat gives the driving view.
    public sealed class CabSeatUse : MonoBehaviour
    {
        const float Reach = 1.9f, SeatedEye = 1.12f;
        const float CabEye = 1.38f, FrontCabEnd = 2.2f, TailCabStart = 58.4f;      // vehicle frame
        sealed class Seat { public RotatingSeat swivel; public CabSeatSlide cab; public Renderer[] parts; public string title; }

        readonly List<Seat> seats = new List<Seat>();
        readonly CabContextCard card = new CabContextCard("seats");
        AtoCameraViews views; CabContextInteraction cab; Camera cam; Seat focus; int selected;
        Seat taken; Vector2 takenAt;      // the seat the hand has hold of, and where it took hold

        void Start()
        {
            views = GetComponent<AtoCameraViews>();
            foreach (var swivel in FindObjectsByType<RotatingSeat>(FindObjectsSortMode.None))
            {
                var parts = swivel.GetComponentsInChildren<Renderer>();
                if (parts.Length > 0) seats.Add(new Seat { swivel = swivel, parts = parts });
            }
            foreach (var slide in FindObjectsByType<CabSeatSlide>(FindObjectsSortMode.None))
            {
                var parts = slide.GetComponentsInChildren<Renderer>(); var motion = FindAnyObjectByType<CabRailMotion>();
                if (parts.Length == 0 || motion == null) continue;
                float z = motion.Vehicle.InverseTransformPoint(slide.transform.position).z;
                if (z > FrontCabEnd && z < TailCabStart) continue;          // left-over copies outside the cabs
                seats.Add(new Seat { cab = slide, parts = parts, title = slide.name.StartsWith("Driver") ? "司机座" : "副驾驶座" });
            }
        }

        public int Count => seats.Count;
        public string Aim => $"aimed {focus != null} taken {taken != null}";      // play-test readout

        const float WindowFrom = .83f;      // vehicle frame: a seat this far from the middle is the one by the window

        string Place(RotatingSeat swivel)
        {
            var frame = cam.transform.parent;
            return frame != null && Mathf.Abs(frame.InverseTransformPoint(swivel.transform.position).x) > WindowFrom ? "靠窗" : "靠过道";
        }

        // the other seat of the same pair
        Seat Beside(Seat s) => s.swivel == null ? null : seats.Find(o => o != s && o.swivel != null && o.swivel.transform.parent == s.swivel.transform.parent);

        static Bounds Whole(Seat s)
        {
            var b = s.parts[0].bounds; foreach (var r in s.parts) b.Encapsulate(r.bounds); return b;
        }

        // Neighbouring seats' boxes overlap on screen, so the one whose own cushion or back the eye passes nearest the middle of wins.
        Seat Under(Ray ray)
        {
            Seat best = null; float score = float.MaxValue;
            foreach (var s in seats)
            {
                Component body = s.swivel != null ? (Component)s.swivel : s.cab;
                if (body == null || (body.transform.position - ray.origin).sqrMagnitude > 9f) continue;
                foreach (var part in s.parts)
                {
                    var box = part.bounds; box.Expand(s.cab != null ? .22f : .04f);      // a cab seat is hemmed in by the desk, so its box is given some slack
                    if (!box.IntersectRay(ray, out float d) || d >= (s.cab != null ? 2.4f : Reach)) continue;
                    float off = Vector3.Cross(ray.direction, box.center - ray.origin).magnitude / Mathf.Max(.15f, box.extents.magnitude);
                    float mine = off + d * .15f;
                    if (mine < score) { score = mine; best = s; }
                }
            }
            if (best != null) return best;
            // nothing straight under the aim: a cab seat near the line of sight (within about 14 degrees) still counts
            float nearest = 14f;
            foreach (var s in seats)
            {
                if (s.cab == null) continue;
                var to = Whole(s).center - ray.origin; if (to.magnitude > 2.4f) continue;
                float angle = Vector3.Angle(ray.direction, to); if (angle < nearest) { nearest = angle; best = s; }
            }
            return best;
        }

        // Down into the aisle-side place, looking away from the backrest (found from where the seat is tallest).
        public bool Sit(RotatingSeat swivel)
        {
            var seat = seats.Find(s => s.swivel == swivel); if (seat == null || cam == null || cam.transform.parent == null) return false;
            var frame = cam.transform.parent; var whole = Whole(seat);
            var top = Vector3.zero; int n = 0;
            foreach (var r in seat.parts) if (r.bounds.max.y > whole.max.y - .2f) { top += r.bounds.center; n++; }
            var middle = frame.InverseTransformPoint(whole.center); var back = frame.InverseTransformPoint(top / Mathf.Max(1, n));
            float facing = middle.z >= back.z ? 1f : -1f;
            float across = frame.InverseTransformPoint(swivel.transform.position).x;
            views.Sit(new Vector3(Mathf.Clamp(across, -1.05f, 1.05f), SeatedEye, back.z + facing * .2f), Vector3.forward * facing);
            return true;
        }

        // the driver's place is the driving view of that cab; the other seat is simply sat in, facing the way the cab faces
        public bool SitInCab(CabSeatSlide slide)
        {
            if (slide == null || cam == null || cam.transform.parent == null) return false;
            var at = cam.transform.parent.InverseTransformPoint(slide.transform.position); bool tail = at.z > TailCabStart;
            if (slide.name.StartsWith("Driver")) { views.Show(tail ? 6 : 0); return true; }
            float facing = tail ? 1f : -1f;
            views.Sit(new Vector3(at.x, CabEye, at.z + facing * .15f), Vector3.forward * facing);
            return true;
        }

        void LateUpdate()
        {
            if (cam == null) cam = Camera.main;
            if (cab == null) cab = FindAnyObjectByType<CabContextInteraction>();
            var keys = Keyboard.current; var mouse = Mouse.current;
            bool free = cam != null && keys != null && views != null && views.Walking && !views.Seated && !AimInput.Suspended && !CabGaugeZoom.Active && (cab == null || !cab.Offering)
                && !HoloAction.Focusing && !PromptFocus.Taken(this);          // a part of a seat under the aim has the floor
            // sitting stays on the interact key; the mouse turns a swivel seat round: a plain click (press and release in place) or a sideways drag.
            // With the left button bound as the interact key, the plain click does the chosen item and a drag still turns the seat.
            bool leftBound = cab != null && cab.PrimaryPath == "<Mouse>/leftButton"; Seat tapped = null;
            if (taken != null && free && mouse != null && mouse.leftButton.wasReleasedThisFrame
                && (AimInput.Position - takenAt).magnitude < 25f * Mathf.Max(.5f, Screen.height / 1080f))
            {
                var clicked = taken; taken = null;
                if (leftBound) tapped = clicked;
                else if (clicked.swivel != null) { CabHands.Do(RailwayRenaissance.Characters.HandGesture.Palm, Whole(clicked).center, cam.transform.right * .12f); clicked.swivel.Set(!clicked.swivel.Reversed); CabFeel.Sound(CabNoise.Click, Whole(clicked).center, .6f); return; }
            }
            if (taken != null && (!free || mouse == null || !mouse.leftButton.isPressed)) taken = null;
            focus = tapped ?? taken ?? (free ? Under(cam.ScreenPointToRay(AimInput.Position)) : null);      // a seat in hand stays chosen while it is drawn
            if (focus == null) { card.Hide(); return; }
            var anchor = Whole(focus).center;
            // a seat behind a partition or a wall is not on offer
            if (taken == null && CabSight.Walled(cam.transform.position, anchor, focus.swivel != null ? focus.swivel.transform : focus.cab.transform)) { card.Hide(); return; }
            // with the mouse the seat is drawn: down to sink into it, sideways to swing it round
            if (taken == null && mouse != null && mouse.leftButton.wasPressedThisFrame) { taken = focus; takenAt = AimInput.Position; }
            // a seat in hand does not give way to a card that happens to be near: no prompt is under the aim, so the press was for it
            if (PromptFocus.Yields(this, cam.WorldToScreenPoint(anchor), taken != null, 90f)) { card.Hide(); return; }
            HoloCrosshair.Hot = true;
            float wheel = mouse != null ? mouse.scroll.ReadValue().y : 0f;
            var beside = Beside(focus);
            string title = focus.swivel != null ? Place(focus.swivel) + "座" : focus.title;
            var items = new List<CabContextCard.Item> { new CabContextCard.Item { label = (focus.swivel != null ? "坐这里（" + Place(focus.swivel) + "）" : title == "司机座" ? "坐下驾驶" : "坐下") } };
            if (beside != null) items.Add(new CabContextCard.Item { label = "坐旁边（" + Place(beside.swivel) + "）" });
            if (focus.swivel != null) items.Add(new CabContextCard.Item { label = leftBound ? "座椅转向 · 左右拖" : "座椅转向 · 鼠标点击或左右拖" });
            if (taken != null)
            {
                AimInput.Hold(); PromptFocus.Grip(this);
                var drawn = AimInput.Position - takenAt; float k = Mathf.Max(.5f, Screen.height / 1080f);
                if (focus.swivel != null && Mathf.Abs(drawn.x) > 50f * k) selected = items.Count - 1;
                if (focus.swivel != null && Mathf.Abs(drawn.x) > 150f * k && Mathf.Abs(drawn.x) > Mathf.Abs(drawn.y)) { taken = null; CabHands.Do(RailwayRenaissance.Characters.HandGesture.Palm, anchor, cam.transform.right * (drawn.x > 0f ? .12f : -.12f)); focus.swivel.Set(!focus.swivel.Reversed); CabFeel.Sound(CabNoise.Click, anchor, .6f); return; }
            }
            selected = Mathf.Clamp(selected, 0, items.Count - 1);
            bool down = wheel < 0f || keys.downArrowKey.wasPressedThisFrame, up = wheel > 0f || keys.upArrowKey.wasPressedThisFrame;
            if (down || up) selected = (selected + (down ? 1 : items.Count - 1)) % items.Count;
            string key = cab != null ? cab.PrimaryLabel : "E";
            card.Show(cam, anchor, title, items, selected, 0f, key, i => selected = i);
            bool pressed = leftBound ? tapped != null : cab != null ? cab.PrimaryPressed : keys.eKey.wasPressedThisFrame;
            if (!pressed || !PromptFocus.Leads(this)) return;
            if (focus.cab != null) SitInCab(focus.cab);
            else if (selected == 0) Sit(focus.swivel);
            else if (beside != null && selected == 1) Sit(beside.swivel);
            else focus.swivel.Set(!focus.swivel.Reversed);
        }

        void OnDisable() => card.Clear();
    }
}
