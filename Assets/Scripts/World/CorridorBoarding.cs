using System.Collections.Generic;
using RailwayRenaissance.Cab;
using UnityEngine;

namespace RailwayRenaissance.World
{
    // Getting down from the train and up into it: a few rungs under the door, climbed facing the car, instead of the view dropping to the
    // ground or appearing in the aisle. The protagonist is shown doing it, hands on the door posts and feet on the rungs; a mouse hops
    // it, seen through its own eyes. Everything is measured from the door each frame, so it holds if the car settles or creeps.
    [DefaultExecutionOrder(200)]      // after the protagonist has posed itself
    public sealed class CorridorBoarding : MonoBehaviour
    {
        const float Rise = .30f, RungOut = .24f, Inside = .45f, StandingEye = 1.55f;
        public const int MostRungs = 8;

        // as many rungs as the ground under this door asks for
        public static int RungsFor(float drop) => Mathf.Clamp(Mathf.CeilToInt(drop / Rise - .35f) - 1, 0, MostRungs);
        public System.Func<Vector3, float> GroundAt;      // the height of whatever is under a point outside

        CabRailMotion motion; Camera cam; CorridorProtagonist actor; System.Action finished;
        CabSideDoor door; Vector3 ground; bool down, mouse, firstPerson; float t, seconds; int rung = -1, rungs = 3;
        Transform leftThigh, leftShin, leftFoot, rightThigh, rightShin, rightFoot, leftArm, rightArm;
        CorridorProtagonist boned;
        readonly Dictionary<CabSideDoor, (GameObject made, float drop)> steps = new Dictionary<CabSideDoor, (GameObject, float)>();

        public bool Active => door != null;
        public float Progress => Active ? t : 0f;

        // the middle of a doorway as the shut leaf fills it
        public static Vector3 Doorway(CabSideDoor side) => side.PointAt(Middle(side), 0f);

        static Vector3 Middle(CabSideDoor side)
        {
            Bounds b = default; bool any = false;
            foreach (var filter in side.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null) continue;
                var local = filter.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = side.transform.InverseTransformPoint(filter.transform.TransformPoint(local.center + Vector3.Scale(local.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return any ? b.center : Vector3.zero;
        }

        void Frame(out Vector3 middle, out Vector3 outward, out Vector3 along, out float floor)
        {
            var v = motion.Vehicle; middle = Doorway(door);
            outward = v.right * (Vector3.Dot(middle - v.position, v.right) >= 0f ? 1f : -1f); outward.y = 0f; outward.Normalize();
            along = Vector3.Cross(Vector3.up, outward);
            var local = v.InverseTransformPoint(middle); floor = v.TransformPoint(new Vector3(local.x, 0f, local.z)).y;
            middle.y = floor;
        }

        // ground: where the climber's feet are outside, at the foot of the steps
        public void Begin(CabRailMotion train, Camera view, CabSideDoor side, Vector3 outsideFeet, bool alighting, bool asMouse, CorridorProtagonist figure, System.Action then, bool throughEyes = false)
        {
            motion = train; cam = view; door = side; ground = outsideFeet; down = alighting; mouse = asMouse; actor = asMouse ? null : figure; finished = then;
            firstPerson = throughEyes;
            if (actor != null) actor.FirstPersonLook = 0f;
            Frame(out _, out _, out _, out var sill);
            rungs = RungsFor(sill - ground.y);
            t = 0f; rung = -1; seconds = asMouse ? 1.1f : 1.4f + .25f * rungs;
            if (!side.WantsOpen && !CabDoorInterlock.SpeedLocked) side.Toggle();
        }

        public void Cancel() { door = null; finished = null; }

        // feet along the way, 0 = inside the car, 1 = on the ground
        Vector3 Feet(float u, Vector3 middle, Vector3 outward, float floor)
        {
            var inside = middle - outward * Inside; var sill = middle + outward * .02f;
            float drop = Mathf.Max(0f, floor - ground.y);
            if (u < .2f) return Vector3.Lerp(inside, sill, Mathf.SmoothStep(0f, 1f, u / .2f));
            if (u < .82f)
            {
                // one rung at a time: a quick move, a moment's rest
                float r = (u - .2f) / .62f * (rungs + 1); int n = Mathf.Min(rungs, (int)r); float part = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((r - n) / .7f));
                float from = floor - drop * n / (rungs + 1), to = floor - drop * (n + 1) / (rungs + 1);
                var p = middle + outward * Mathf.Lerp(n == 0 ? .02f : RungOut, RungOut, part);
                p.y = Mathf.Lerp(from, to, part); return p;
            }
            var last = middle + outward * RungOut; last.y = ground.y;
            return Vector3.Lerp(last, ground, Mathf.SmoothStep(0f, 1f, (u - .82f) / .18f));
        }

        void LateUpdate()
        {
            Dress();
            if (!Active || AtoLineLauncher.IsPaused) return;      // the climb waits where it is while the menu is open
            if (motion == null || cam == null || motion.Vehicle == null) { door = null; return; }
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f); t = Mathf.Min(1f, t + dt / seconds);
            float u = down ? t : 1f - t;
            Frame(out var middle, out var outward, out var along, out var floor);
            var feet = Feet(u, middle, outward, floor);
            int n = u > .2f && u < .82f ? (int)((u - .2f) / .62f * (rungs + 1)) : -1;
            if (n >= 0 && n != rung) { rung = n; CabFeel.Sound(CabNoise.Thud, feet, mouse ? .12f : .3f); }

            var facing = Quaternion.LookRotation(-outward, Vector3.up);
            if (mouse)
            {
                // little hops, looking where it goes
                var eye = feet + Vector3.up * (.2f + .09f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * (rungs + 1))));
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation((down ? outward : -outward) + Vector3.down * (down ? .45f : -.25f), Vector3.up));
            }
            else if (actor != null)
            {
                actor.Present(feet, -outward, false, true, false, dt, Vector3.zero, 0f);
                actor.SetFirstPerson(firstPerson);
                actor.transform.rotation = facing;
                Climb(feet, outward, along, u, floor);
                if (firstPerson)
                {
                    var eye = feet + Vector3.up * StandingEye - outward * CorridorProtagonist.FirstPersonEyeLead;
                    cam.transform.SetPositionAndRotation(eye, facing * Quaternion.Euler(38f, 0f, 0f));
                }
                else
                {
                    var pivot = middle + Vector3.up * .55f - Vector3.up * ((floor - ground.y) * .35f);
                    // watched from the side the open leaf does not stand on
                    float leaf = Vector3.Dot(door.PointAt(Middle(door), 1f) - Doorway(door), along) > 0f ? -1f : 1f;
                    var at = middle + outward * 2.7f + along * (1.7f * leaf) + Vector3.up * .95f;
                    cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(pivot - at, Vector3.up));
                }
            }
            else
            {
                float bend = Mathf.Sin(Mathf.PI * u);
                var eye = feet + Vector3.up * (StandingEye - .22f * bend);
                var look = Quaternion.Slerp(Quaternion.LookRotation(down ? outward : -outward, Vector3.up), facing, Mathf.Clamp01(bend * 2f));
                cam.transform.SetPositionAndRotation(eye, look * Quaternion.Euler(26f * bend, 0f, 0f));
            }

            if (t < 1f) return;
            var then = finished; door = null; finished = null; if (actor != null) actor.gameObject.SetActive(false);
            then?.Invoke();
        }

        // hands to the door posts and feet to the rungs, left and right in turn
        void Climb(Vector3 feet, Vector3 outward, Vector3 along, float u, float floor)
        {
            if (boned != actor)
            {
                boned = actor; leftThigh = leftShin = leftFoot = rightThigh = rightShin = rightFoot = leftArm = rightArm = null;
                var skin = actor.GetComponentInChildren<SkinnedMeshRenderer>(true); if (skin == null) return;
                foreach (var b in skin.bones)
                {
                    if (b == null) continue;
                    switch (b.name)
                    {
                        case "LeftUpLeg": leftThigh = b; break; case "LeftLeg": leftShin = b; break; case "LeftFoot": leftFoot = b; break;
                        case "RightUpLeg": rightThigh = b; break; case "RightLeg": rightShin = b; break; case "RightFoot": rightFoot = b; break;
                        case "LeftArm": leftArm = b; break; case "RightArm": rightArm = b; break;
                    }
                }
            }
            float on = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.08f, .24f, u)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.8f, .96f, u)));
            if (on <= 0f) return;
            float beat = Mathf.Sin((u - .2f) / .62f * (rungs + 1) * Mathf.PI);
            var actorRight = actor.transform.right;
            // the foot that leads reaches for the rung below, the other stays a little bent above it
            Reach(leftThigh, leftShin, leftFoot, feet + actorRight * -.13f + outward * .05f + Vector3.up * (.10f + .20f * Mathf.Max(0f, beat)), outward * -1f, on);
            Reach(rightThigh, rightShin, rightFoot, feet + actorRight * .13f + outward * .05f + Vector3.up * (.10f + .20f * Mathf.Max(0f, -beat)), outward * -1f, on);
            Transform Next(Transform b) => b != null && b.childCount > 0 ? b.GetChild(0) : null;
            var postsAt = feet - outward * (RungOut - .08f);
            Reach(leftArm, Next(leftArm), Next(Next(leftArm)), postsAt + actorRight * -.34f + Vector3.up * (1.16f + .14f * beat), actorRight * -1f + Vector3.down, on);
            Reach(rightArm, Next(rightArm), Next(Next(rightArm)), postsAt + actorRight * .34f + Vector3.up * (1.16f - .14f * beat), actorRight + Vector3.down, on);
        }

        // two bones to a point, the middle joint bending towards `bend`
        static void Reach(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 bend, float weight)
        {
            if (upper == null || lower == null || end == null) return;
            target = Vector3.Lerp(end.position, target, weight);
            float a = Vector3.Distance(upper.position, lower.position), b = Vector3.Distance(lower.position, end.position);
            if (a < .01f || b < .01f) return;
            var to = target - upper.position; float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + .002f, a + b - .002f); var axis = to.normalized;
            var side = Vector3.ProjectOnPlane(bend, axis).normalized;
            float along = (a * a - b * b + d * d) / (2f * d);
            var joint = upper.position + axis * along + side * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            var turn = end.rotation;
            upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, joint - upper.position) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(end.position - lower.position, upper.position + axis * d - lower.position) * lower.rotation;
            end.rotation = turn;
        }

        // the steps themselves: let down under a door while it stands open
        CabSideDoor[] sides; float sought = -10f;
        void Dress()
        {
            if (motion == null) motion = FindAnyObjectByType<CabRailMotion>();
            if (motion == null || motion.Vehicle == null) return;
            if (sides == null || Time.unscaledTime - sought > 5f) { sought = Time.unscaledTime; sides = FindObjectsByType<CabSideDoor>(FindObjectsSortMode.None); }
            // the ground changes as the train moves along the line: a ladder is made anew when its length no longer fits
            bool due = Time.unscaledTime - measured > 1f; if (due) measured = Time.unscaledTime;
            foreach (var side in sides)
            {
                if (side == null) continue;
                bool wanted = side.OpenFraction > .3f && !CabDoorInterlock.SpeedLocked;
                bool have = steps.TryGetValue(side, out var step);
                if (wanted && (!have || due))
                {
                    float drop = DropUnder(side);
                    if (!have || Mathf.Abs(drop - step.drop) > .12f)
                    {
                        if (have && step.made != null) Destroy(step.made);
                        steps[side] = step = (Make(side, drop), drop); have = true;
                    }
                }
                if (have && step.made != null && step.made.activeSelf != wanted) step.made.SetActive(wanted);
            }
        }

        float measured = -10f;
        float DropUnder(CabSideDoor side)
        {
            var was = door; door = side; Frame(out var middle, out var outward, out _, out var floor); door = was;
            var at = middle + outward * (RungOut + .3f);
            return GroundAt != null ? Mathf.Clamp(floor - GroundAt(at), 0f, Rise * (MostRungs + 1.35f)) : 1.1f;
        }

        GameObject Make(CabSideDoor side, float drop)
        {
            var skin = side.GetComponentInChildren<MeshRenderer>(); if (skin == null) return null;
            var was = door; door = side; Frame(out var middle, out var outward, out var along, out var floor); door = was;
            var root = new GameObject("Door_Steps"); root.transform.SetPositionAndRotation(middle, Quaternion.LookRotation(outward, Vector3.up));
            root.transform.SetParent(side.transform.parent, true);
            var steel = new Material(skin.sharedMaterial);
            if (steel.HasProperty("_BaseMap")) steel.SetTexture("_BaseMap", null);
            if (steel.HasProperty("_BaseColor")) steel.SetColor("_BaseColor", new Color(.42f, .44f, .47f));
            if (steel.HasProperty("_Metallic")) steel.SetFloat("_Metallic", .6f);
            void Bar(string name, Vector3 at, Vector3 size)
            {
                var o = GameObject.CreatePrimitive(PrimitiveType.Cube); o.name = name; o.layer = skin.gameObject.layer; Destroy(o.GetComponent<Collider>());
                o.transform.SetParent(root.transform, false); o.transform.localPosition = at; o.transform.localScale = size; o.GetComponent<Renderer>().sharedMaterial = steel;
            }
            int count = RungsFor(drop); float gap = drop / (count + 1);
            for (int i = 1; i <= count; i++) Bar("Tread", new Vector3(0f, -gap * i, RungOut), new Vector3(.56f, .028f, .17f));
            if (count > 0)
                foreach (float x in new[] { -.3f, .3f }) Bar("Stringer", new Vector3(x, -gap * (count + 1) * .5f + .03f, RungOut), new Vector3(.025f, gap * count + .08f, .05f));
            return root;
        }
    }
}
