using System.Collections.Generic;
using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.Cab
{
    // Projected stop point (Train Sim World style): a glowing ring and beam on the track where the nose is to come to rest, and the whole
    // length of track up to it highlighted. Shown once the stop is within `showWithin` metres. Reads the ATO distance; builds its own meshes.
    public sealed class StopMarker : MonoBehaviour
    {
        public float showWithin = 600f;
        public float noseOffset = 8.6f;          // metres from the station reference of the vehicle to its nose
        public bool visible = true;
        CabRailMotion motion; CabEngineState state;
        Mesh trackMesh, pointMesh; GameObject trackObject, pointObject; Material material;
        double builtFrom = double.NaN, builtTo = double.NaN;
        readonly List<Vector3> verts = new List<Vector3>(); readonly List<Color> colours = new List<Color>(); readonly List<int> tris = new List<int>();

        bool Build()
        {
            if (trackObject != null) return true;
            var shader = Resources.Load<Shader>("Shaders/InteractGlow"); if (shader == null) return false;
            material = new Material(shader) { hideFlags = HideFlags.DontSave };
            GameObject Make(string n, out Mesh mesh)
            {
                var go = new GameObject(n, typeof(MeshFilter), typeof(MeshRenderer)) { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(null); mesh = new Mesh { name = n, hideFlags = HideFlags.DontSave };
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; return go;
            }
            trackObject = Make("StopMarker_Track", out trackMesh); pointObject = Make("StopMarker_Point", out pointMesh);
            return true;
        }

        void Show(bool on) { if (trackObject != null) { trackObject.SetActive(on); pointObject.SetActive(on); } }
        void OnDisable() => Show(false);
        void OnDestroy()
        {
            foreach (var o in new Object[] { trackObject, pointObject, trackMesh, pointMesh, material })
                if (o != null) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
        }

        void LateUpdate()
        {
            if (motion == null) motion = FindAnyObjectByType<CabRailMotion>();
            if (state == null) state = FindAnyObjectByType<CabEngineState>();
            if (motion == null || state == null) { Show(false); return; }
            float d = state.DistanceToNextStation;
            if (!visible || d > showWithin || d < .5f) { Show(false); return; }
            Draw(motion.Station, d, Camera.main);
        }

        // station = where the vehicle is now, distance = metres still to run
        public void Draw(double station, float distance, Camera cam)
        {
            if (motion == null) motion = FindAnyObjectByType<CabRailMotion>();
            if (state == null) state = FindAnyObjectByType<CabEngineState>();
            if (motion == null || !Build()) return;
            Show(true);
            // on the way back the other cab leads: its nose is behind the whole consist and the stop lies at lower stations
            bool back = state != null && state.BoundBack;
            double from = back ? station - motion.TrailingMetres - noseOffset : station + noseOffset;
            double to = back ? from - distance : from + distance;
            if (double.IsNaN(builtFrom) || System.Math.Abs(from - builtFrom) > .75 || System.Math.Abs(to - builtTo) > .25)
            {
                builtFrom = from; builtTo = to; Strip(System.Math.Min(from, to), System.Math.Max(from, to), from);
            }
            Point(to, cam);
        }

        void Clear() { verts.Clear(); colours.Clear(); tris.Clear(); }
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color near, Color far)
        {
            int i = verts.Count; verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            colours.Add(near); colours.Add(near); colours.Add(far); colours.Add(far);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }
        void Commit(Mesh m) { m.Clear(); m.SetVertices(verts); m.SetColors(colours); m.SetTriangles(tris, 0); m.RecalculateBounds(); }

        static Color A(float a) { var c = InteractTheme.Accent; c.a = a; return c; }

        void Strip(double from, double to, double train)
        {
            Clear();
            var lift = Vector3.up * .035f;
            for (double s = from; s < to - .01; )
            {
                double next = System.Math.Min(to, s + (System.Math.Abs(s - train) < 60 ? 2 : 6));
                var a = motion.Track.At(s, motion.TrackSeed); var b = motion.Track.At(next, motion.TrackSeed);
                // faint bed between the rails, bright line on each rail head
                Quad(a.Position + a.Right * -.68f + lift, a.Position + a.Right * .68f + lift, b.Position + b.Right * .68f + lift, b.Position + b.Right * -.68f + lift, A(.16f), A(.16f));
                foreach (float side in new[] { -.755f, .755f })
                    Quad(a.Position + a.Right * (side - .06f) + lift * 1.4f, a.Position + a.Right * (side + .06f) + lift * 1.4f,
                         b.Position + b.Right * (side + .06f) + lift * 1.4f, b.Position + b.Right * (side - .06f) + lift * 1.4f, A(.85f), A(.85f));
                s = next;
            }
            Commit(trackMesh);
        }

        void Point(double at, Camera cam)
        {
            var s = motion.Track.At(at, motion.TrackSeed); var centre = s.Position + Vector3.up * .06f;
            Clear();
            const int N = 48; float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 3f);
            void Ring(float inner, float outer, float a)
            {
                for (int i = 0; i < N; i++)
                {
                    float p = i * Mathf.PI * 2f / N, q = (i + 1) * Mathf.PI * 2f / N;
                    Vector3 u = new Vector3(Mathf.Cos(p), 0, Mathf.Sin(p)), v = new Vector3(Mathf.Cos(q), 0, Mathf.Sin(q));
                    Quad(centre + u * inner, centre + u * outer, centre + v * outer, centre + v * inner, A(a), A(a));
                }
            }
            Ring(1.15f, 1.45f, .95f); Ring(1.7f + pulse * .35f, 1.82f + pulse * .35f, .55f * (1f - pulse));
            // line across the track where the nose stops
            var f = s.Forward.normalized; var r = s.Right;
            Quad(centre - r * 1.1f - f * .12f, centre + r * 1.1f - f * .12f, centre + r * 1.1f + f * .12f, centre - r * 1.1f + f * .12f, A(.9f), A(.9f));
            // beam: two crossed upright sheets fading upwards, kept at least a few pixels wide far away
            float far = cam != null ? Vector3.Distance(cam.transform.position, centre) : 40f;
            float w = Mathf.Max(.5f, far * .007f), h = Mathf.Max(9f, far * .08f);
            foreach (var side in new[] { r, f })
                Quad(centre - side * w, centre + side * w, centre + side * w * .45f + Vector3.up * h, centre - side * w * .45f + Vector3.up * h, A(.9f), A(0f));
            Commit(pointMesh);
        }
    }
}
