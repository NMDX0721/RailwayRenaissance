using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // A small thing the player handles by gesture (mouse-sized fittings and the tea stall). MouseToyInput calls Press / Drag / Release for
    // continuous gestures and Click when a whole gesture is completed. Step advances the animation and is public so edit-mode reviews can
    // run it without play mode.
    public abstract class MouseToy : MonoBehaviour
    {
        public string title = "";      // name of the fitting, shown on its prompt card
        public virtual void Press(int part, Ray ray) { }
        public virtual void Drag(int part, Ray ray, Vector2 screenDelta) { }
        public virtual void Release(int part, bool tapped) { }
        public virtual void Click(int part) { }
        public virtual void Scroll(int part, float notches) { }
        // 0..1 for the prompt ring while a continuous gesture runs; negative = nothing to show
        public virtual float Progress(int part) => -1f;
        // screen direction (pixels) the part would move in if dragged now; zero = no particular direction
        public virtual Vector2 Tangent(int part, Camera cam) => Vector2.zero;
        public abstract void Step(float dt);
        void Update() => Step(Mathf.Min(Time.unscaledDeltaTime, .05f));
    }
}
