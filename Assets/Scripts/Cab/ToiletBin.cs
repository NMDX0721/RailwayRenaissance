using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // Washroom waste bin: an open-mouthed bin with a heap of rubbish. Throw() lobs the next spare piece from the player's side onto the heap (it keeps stacking up toward the brim);
    // Empty() tips the bin out. Resting slots are deterministic (layers of six), so a given count always looks the same.
    public sealed class ToiletBin : MonoBehaviour
    {
        public Transform[] pieces;                 // children, pre-built, hidden until used
        public float baseY = .085f, layerH = .05f; public float ring = .024f;
        public Vector3 fallbackFrom = new Vector3(-.30f, .60f, 0f);   // bin-local origin of a throw when no camera is near
        [SerializeField] int count;
        int flying = -1; float t0; Vector3 from; const float Flight = .42f;

        public int Count => count;
        public bool Full => pieces == null || count >= pieces.Length;

        Vector3 Rest(int i)
        {
            int l = i / 6, s = i % 6; float h1 = Hash(i * 7 + 1), h2 = Hash(i * 13 + 5);
            float a = (s / 6f + l * .17f + h1 * .1f) * Mathf.PI * 2f, r = ring * (.7f + .6f * h2) * (l == 0 ? 1f : 1f);
            return new Vector3(Mathf.Cos(a) * r, baseY + l * layerH + (h2 - .5f) * .012f, Mathf.Sin(a) * r);
        }
        static float Hash(int n) { unchecked { uint x = (uint)n * 2654435761u; x ^= x >> 15; return (x & 0xffff) / 65535f; } }

        public void SetCount(int n)
        {
            if (pieces == null) return; count = Mathf.Clamp(n, 0, pieces.Length); flying = -1;
            for (int i = 0; i < pieces.Length; i++)
            {
                if (pieces[i] == null) continue; bool on = i < count; pieces[i].gameObject.SetActive(on);
                if (on) { pieces[i].localPosition = Rest(i); pieces[i].localRotation = Quaternion.Euler(Hash(i * 3) * 360f, Hash(i * 5) * 360f, Hash(i * 11) * 360f); }
            }
        }

        public void Throw()
        {
            if (Full) return;
            if (flying >= 0) Land();
            int i = count++; flying = i; t0 = Time.realtimeSinceStartup;
            var cam = Application.isPlaying ? Camera.main : null; Vector3 w;
            if (cam != null && (cam.transform.position - transform.position).sqrMagnitude < 9f) w = cam.transform.position + cam.transform.forward * .35f + Vector3.down * .25f;
            else w = transform.TransformPoint(fallbackFrom);
            from = transform.InverseTransformPoint(w);
            pieces[i].gameObject.SetActive(true); pieces[i].localPosition = from;
        }

        public void Empty() { SetCount(0); }

        void Land() { if (flying >= 0) { pieces[flying].localPosition = Rest(flying); flying = -1; } }

        void Update()
        {
            if (flying < 0) return;
            float k = (Time.realtimeSinceStartup - t0) / Flight;
            if (k >= 1f) { Land(); return; }
            var p = pieces[flying]; Vector3 rest = Rest(flying);
            p.localPosition = Vector3.Lerp(from, rest, k) + Vector3.up * (.5f * k * (1f - k));
            p.Rotate(540f * Time.deltaTime, 380f * Time.deltaTime, 0f, Space.Self);
        }
    }
}
