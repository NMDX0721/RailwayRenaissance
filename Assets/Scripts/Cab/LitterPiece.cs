using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // A piece of rubbish on the floor. Picked up, it comes up into the hand before it is gone.
    public sealed class LitterPiece : MonoBehaviour
    {
        public WashroomLitter owner;
        const float Flight = .45f;
        float since = -1f; Vector3 home, homeScale; Quaternion homeTurn;
        public bool Shown => gameObject.activeSelf && since < 0f;
        public void Show() { Land(); gameObject.SetActive(true); }
        public void Hide() { Land(); gameObject.SetActive(false); }

        public void Pick()
        {
            if (!Shown) return;
            if (owner != null) owner.PickedUp();
            if (!Application.isPlaying || Camera.main == null) { gameObject.SetActive(false); return; }
            home = transform.localPosition; homeScale = transform.localScale; homeTurn = transform.localRotation; since = 0f;
            CabFeel.Sound(CabNoise.Rustle, transform.position, .8f);
        }

        // back to where it lay, ready for next time
        void Land()
        {
            if (since < 0f) return;
            since = -1f; transform.localPosition = home; transform.localScale = homeScale; transform.localRotation = homeTurn;
        }

        void Update()
        {
            if (since < 0f) return;
            var cam = Camera.main; since += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(since / Flight), s = t * t * (3f - 2f * t);
            if (cam == null || t >= 1f) { Hide(); return; }
            var start = transform.parent != null ? transform.parent.TransformPoint(home) : home;
            var eye = cam.transform; var hand = eye.position + eye.forward * .32f + eye.right * .12f - eye.up * .2f;
            transform.position = Vector3.Lerp(start, hand, s) + Vector3.up * (Mathf.Sin(Mathf.PI * t) * .14f);
            transform.localScale = homeScale * Mathf.Lerp(1f, .3f, t * t);
            transform.localRotation = homeTurn * Quaternion.Euler(220f * s, 140f * s, 0f);
        }

        void OnDisable() => Land();
    }
}
