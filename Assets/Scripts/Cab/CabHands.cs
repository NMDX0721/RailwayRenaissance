using System.Collections.Generic;
using RailwayRenaissance.Characters;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.Cab
{
    // The player's own two arms in first person, taken from the model of whoever is being played: a second copy of the figure of
    // which only the arms are drawn, held under the camera. What they do is the project's shared hand gestures (HandActor);
    // anything in the car that is worked by hand asks for one here. Only the people have them: not the mice, not the outside views.
    [DefaultExecutionOrder(260)]      // after HeldTablet (250) has said where the hands go this frame
    public sealed class CabHands : MonoBehaviour
    {
        static readonly Vector3 Shoulders = new Vector3(0f, -.29f, -.07f);      // between the two shoulder joints, from the eye

        static CabHands instance;

        // set by whoever takes the player's own body over (the corridor world walk): the cab's arms then stay hidden
        static bool suppressed;
        public static bool Suppressed
        {
            get => suppressed;
            set
            {
                suppressed = value;
                if (suppressed && instance != null && instance.body != null)
                    instance.body.gameObject.SetActive(false);
            }
        }
        public static bool IsBodyActive => instance != null && instance.body != null && instance.body.gameObject.activeSelf;

        public static void Ensure(AtoCameraViews views)
        {
            if (instance != null || !Application.isPlaying) return;
            instance = views.gameObject.AddComponent<CabHands>(); instance.views = views;
        }

        // one movement there and back at a world point; `move` is the way the thing gives (zero = straight on)
        public static void Do(HandGesture gesture, Vector3 world, Vector3 move = default, int side = 0)
        {
            if (instance == null || instance.actor == null) return;
            instance.actor.Play(instance.Pick(side, world), gesture, world, move);
        }

        // something being worked at this world point: call every frame it lasts. twist in degrees, effort 0..1 (how far closed)
        public static void Hold(HandGesture gesture, Vector3 world, float twist = 0f, float effort = 0f, int side = 0)
        {
            if (instance == null || instance.actor == null) return;
            instance.actor.Hold(instance.Pick(side, world), gesture, world, twist, effort);
        }

        // the same, with the hand's direction given (fingers point, back of the hand faces; world directions)
        public static void HoldAligned(HandGesture gesture, Vector3 world, Vector3 fingers, Vector3 back, float effort = 0f, int side = 0)
        {
            if (instance == null || instance.actor == null) return;
            instance.actor.HoldAligned(instance.Pick(side, world), gesture, world, fingers, back, effort);
        }

        public static void Tap(Vector3 world) => Do(HandGesture.Press, world);

        // a switch worked from the keyboard: flick at the panel in front, low and to the right
        public static void Flick()
        {
            if (instance == null || instance.cam == null) return;
            var t = instance.cam.transform;
            Do(HandGesture.Flick, t.TransformPoint(new Vector3(.17f, -.17f, .46f)), t.up * -.035f, 1);
        }

        AtoCameraViews views; Camera cam; Transform body; HandActor actor; string built; Vector3 lastEye; float stride, moving; bool failed;
        readonly List<Mesh> made = new List<Mesh>();

        int Pick(int side, Vector3 world) => side != 0 ? side : cam.transform.InverseTransformPoint(world).x < -.08f ? -1 : 1;

        bool Build(string path)
        {
            var prefab = Resources.Load<GameObject>(path);
            if (prefab == null) return false;
            // made while switched off, so none of the figure's own behaviour ever starts
            var off = new GameObject("Player_Arms"); off.SetActive(false);
            var figure = Instantiate(prefab, off.transform);
            figure.transform.localPosition = Vector3.zero; figure.transform.localRotation = Quaternion.identity;
            var scripts = figure.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = scripts.Length - 1; i >= 0; i--) if (scripts[i] != null) DestroyImmediate(scripts[i]);
            var rig = HandRig.Bind(figure);                  // before the animator goes: a Humanoid figure is read through it
            foreach (var a in figure.GetComponentsInChildren<Animator>(true)) DestroyImmediate(a);
            foreach (var c in figure.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);      // the arms must never be in the way of an aim
            foreach (var t in figure.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 0;
            if (rig == null) { Destroy(off); return false; }

            var keep = new HashSet<Transform>();
            foreach (var arm in new[] { rig.Left, rig.Right }) foreach (var t in arm.upper.GetComponentsInChildren<Transform>(true)) keep.Add(t);
            bool any = false;
            foreach (var r in figure.GetComponentsInChildren<Renderer>(true))
            {
                var skin = r as SkinnedMeshRenderer;
                var mesh = skin != null && skin.sharedMesh != null && skin.sharedMesh.isReadable ? OnlyArms(skin, keep) : null;
                if (mesh == null) { r.enabled = false; continue; }
                skin.sharedMesh = mesh; skin.updateWhenOffscreen = true; skin.shadowCastingMode = ShadowCastingMode.Off; any = true;
            }
            if (!any) { Destroy(off); return false; }

            // the figure is hung so that its shoulders sit just under and behind the eye
            var middle = (rig.Left.upper.position + rig.Right.upper.position) * .5f - figure.transform.position;
            body = off.transform; body.SetParent(cam.transform, false);
            figure.transform.localPosition = Shoulders - middle;
            off.SetActive(true);
            actor = new HandActor(rig); built = path;
            return true;
        }

        // the triangles of a skinned mesh that hang on the arm bones alone; null when there are none
        Mesh OnlyArms(SkinnedMeshRenderer skin, HashSet<Transform> keep)
        {
            var source = skin.sharedMesh; var weights = source.boneWeights; var bones = skin.bones;
            if (weights.Length == 0) return null;
            bool On(int bone) => bone >= 0 && bone < bones.Length && bones[bone] != null && keep.Contains(bones[bone]);
            var mine = new bool[weights.Length];
            for (int i = 0; i < weights.Length; i++)
            {
                var w = weights[i];
                mine[i] = (On(w.boneIndex0) ? w.weight0 : 0f) + (On(w.boneIndex1) ? w.weight1 : 0f) + (On(w.boneIndex2) ? w.weight2 : 0f) + (On(w.boneIndex3) ? w.weight3 : 0f) >= .5f;
            }
            var mesh = Instantiate(source); mesh.name = source.name + " (arms)"; bool any = false;
            for (int slot = 0; slot < source.subMeshCount; slot++)
            {
                var triangles = source.GetTriangles(slot); var seen = new List<int>();
                for (int i = 0; i < triangles.Length; i += 3)
                    if (mine[triangles[i]] && mine[triangles[i + 1]] && mine[triangles[i + 2]]) { seen.Add(triangles[i]); seen.Add(triangles[i + 1]); seen.Add(triangles[i + 2]); }
                mesh.SetTriangles(seen, slot, false); any |= seen.Count > 0;
            }
            if (!any) { Destroy(mesh); return null; }
            made.Add(mesh); return mesh;
        }

        // where a wrist waits, from the eye
        static Vector3 Rest(int side) => new Vector3(side * .21f, -.29f, .35f);

        void LateUpdate()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null || views == null) return;
            bool wanted = !Suppressed && !CabDerailment.Active && views.Current < AtoCameraViews.MouseFirst && (views.Walking || views.Current == 0 || views.Current == 6);
            string path = CrewRoster.Of(views.Current).body;
            // another person is being played: their own arms
            if (body != null && wanted && path != built) { Clear(); failed = false; }
            if (body == null)
            {
                if (!wanted || failed || string.IsNullOrEmpty(path)) return;
                if (!Build(path)) { failed = true; Debug.LogWarning("CabHands: no arms could be made from " + path); return; }
                lastEye = cam.transform.position;
            }
            if (body.parent != cam.transform) body.SetParent(cam.transform, false);
            body.gameObject.SetActive(wanted);
            if (!wanted) return;
            float dt = Mathf.Max(1e-4f, Mathf.Min(Time.unscaledDeltaTime, .05f));
            actor.space = cam.transform.parent;
            // the sway follows the player's own walking, measured against the car so the train's motion does not count
            var eye = cam.transform.parent != null ? cam.transform.localPosition : cam.transform.position;
            float speed = (eye - lastEye).magnitude / dt; lastEye = eye;
            moving = Mathf.Lerp(moving, views.Walking && speed > .2f && speed < 12f ? 1f : 0f, 1f - Mathf.Exp(-6f * dt));
            stride += dt * Mathf.Lerp(4f, 11f, Mathf.Clamp01(speed / 5f)) * moving;
            for (int side = -1; side <= 1; side += 2)
            {
                var rest = Rest(side);
                rest.y += Mathf.Abs(Mathf.Sin(stride * .5f)) * .018f * moving + Mathf.Sin(Time.unscaledTime * 1.4f + side) * .003f;
                rest.z += Mathf.Sin(stride * .5f + (side > 0 ? 0f : Mathf.PI)) * .06f * moving;
                actor.Tick(side, cam.transform, rest, dt);
            }
        }

        void Clear()
        {
            if (body != null) Destroy(body.gameObject);
            body = null; actor = null;
            foreach (var mesh in made) if (mesh != null) Destroy(mesh);
            made.Clear();
        }

        void OnDisable() { if (body != null) body.gameObject.SetActive(false); }

        void OnDestroy() => Clear();
    }
}
