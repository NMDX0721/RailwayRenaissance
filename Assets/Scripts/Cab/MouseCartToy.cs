using System;
using System.Collections.Generic;
using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // The rolling siege-tower ladder. Drag the push handle to pull it around (it trails the pointer like a hand cart), drag the stairs
    // sideways to turn it on the spot, drag the deck up or down (or use the wheel) to telescope it; the coil of rope calls it home along
    // the way it came, and the bell rings. Obstacles are boxes baked by the editor in the parent's space; poses that would hit one are refused.
    public sealed class MouseCartToy : MouseToy
    {
        public const int Body = 0, Handle = 1, Deck = 2, Coil = 3, BellPart = 4;
        public const float MinHeight = -.14f, MaxHeight = .242f;      // top: deck level with the driver's desk (0.84 m)
        const float HandleX = -.49f, WheelRadius = .0605f;
        static readonly Vector2 StairFoot = new Vector2(-.435f, .105f), StairTop = new Vector2(-.112f, .580f);
        static readonly float[] RailT = { .04f, .36f, .68f };

        public Transform upper, stringer, bell, pennant;
        public Transform[] steps = new Transform[0], rails = new Transform[0], ropes = new Transform[0], wheels = new Transform[0];
        public Vector3[] stepRest = new Vector3[0], railRest = new Vector3[0];
        public Vector3 upperRest, dockPosition;
        public float dockYaw;
        public Rect area;                          // allowed floor rectangle (x, z) in the parent's space
        public Bounds[] obstacles = new Bounds[0];
        public int[] ignore = new int[0];          // per obstacle: bit s set = hull slab s already touches it at the parked pose
        public float height, yaw;

        struct Pose { public Vector3 p; public float yaw; }
        readonly List<Pose> trail = new List<Pose>();
        float[] wheelAngle;
        float bellSwing, bellVelocity, time;
        bool homing; int grabbed = -1; Vector2 grabOffset;

        // hull slabs in the cart's own frame: x0, x1, z0, z1, y0, y1, rise (y1 grows by rise x telescope height; the stairs are cut into
        // four slices so the low end of the raised stairs does not count as tall as the deck)
        internal static readonly float[][] Hull =
        {
            new[] { -.44f, .095f, -.200f, .200f, .015f, .130f, 0f },     // wheels and chassis
            new[] { -.505f, -.44f, -.130f, .130f, .060f, .165f, 0f },    // push handle
            new[] { -.45f, -.36f, -.135f, .135f, .100f, .325f, .23f },   // stairs, foot to top
            new[] { -.36f, -.28f, -.135f, .135f, .100f, .443f, .48f },
            new[] { -.28f, -.20f, -.135f, .135f, .100f, .562f, .73f },
            new[] { -.20f, -.115f, -.135f, .135f, .100f, .685f, 1f },
            new[] { -.118f, .097f, -.172f, .150f, .100f, .695f, 1f },    // tower
        };
        public static int SlabCount => Hull.Length;

        public override void Press(int part, Ray ray)
        {
            grabbed = part;
            if (part == Handle && Floor(ray, .15f, out var hit))
            {
                var h = transform.localPosition + Quaternion.Euler(0, yaw, 0) * new Vector3(HandleX, 0, 0);
                grabOffset = new Vector2(h.x - hit.x, h.z - hit.z);
                homing = false;
            }
        }

        public override void Drag(int part, Ray ray, Vector2 d)
        {
            if (part == Body && Mathf.Abs(d.x) > 0f) { homing = false; Turn(d.x * .35f); }
            else if (part == Deck && Mathf.Abs(d.y) > 0f) SetHeight(height + d.y * .0011f);
            else if (part == Handle && Floor(ray, .15f, out var hit)) Pull(new Vector3(hit.x + grabOffset.x, 0, hit.z + grabOffset.y));
        }

        public override void Release(int part, bool tapped) => grabbed = -1;

        public override float Progress(int part) => part == Deck ? Mathf.InverseLerp(MinHeight, MaxHeight, height) : -1f;

        public override void Click(int part)
        {
            if (part == Coil) homing = true;
            else if (part == BellPart) { bellVelocity += 420f; Ring(); }
        }

        AudioSource voice; static AudioClip chime;
        // a small brass bell, made on the spot: a struck tone with its two bright overtones dying away faster
        void Ring()
        {
            if (!Application.isPlaying) return;
            if (chime == null)
            {
                const int rate = 44100; var data = new float[rate * 3 / 2];
                for (int i = 0; i < data.Length; i++)
                {
                    float s = i / (float)rate, w = 2f * Mathf.PI * s;
                    data[i] = Mathf.Min(1f, s * 900f) * (.5f * Mathf.Sin(w * 1180f) * Mathf.Exp(-3.2f * s) + .28f * Mathf.Sin(w * 3257f) * Mathf.Exp(-6f * s) + .14f * Mathf.Sin(w * 6372f) * Mathf.Exp(-11f * s));
                }
                chime = AudioClip.Create("MouseBell", data.Length, 1, rate, false); chime.SetData(data, 0);
            }
            if (voice == null) { var at = bell != null ? bell.gameObject : gameObject; voice = at.AddComponent<AudioSource>(); voice.playOnAwake = false; voice.spatialBlend = .7f; voice.minDistance = .8f; voice.maxDistance = 12f; }
            voice.PlayOneShot(chime, .7f * GameData.EffectsLevel);
        }

        public override void Scroll(int part, float notches) => SetHeight(height + notches * .03f);

        float goalHeight; bool seeking;
        public void SetHeight(float h, bool glide = false)
        {
            h = Mathf.Clamp(h, MinHeight, MaxHeight);
            if (glide) { goalHeight = h; seeking = true; return; }
            seeking = false; TryHeight(h);
        }

        bool TryHeight(float h)
        {
            if (h > height && !Free(transform.localPosition, yaw, h)) return false;
            height = h; ApplyHeight(); return true;
        }

        // pointer position on the horizontal plane y (parent space)
        bool Floor(Ray ray, float y, out Vector3 local)
        {
            var parent = transform.parent;
            var o = parent != null ? parent.InverseTransformPoint(ray.origin) : ray.origin;
            var dir = parent != null ? parent.InverseTransformDirection(ray.direction) : ray.direction;
            local = default;
            if (dir.y > -.02f) return false;
            local = o + dir * ((y - o.y) / dir.y);
            return true;
        }

        // hand-cart motion: the handle goes to `target`, the body trails behind it
        public void Pull(Vector3 target)
        {
            for (int i = 0; i < 4; i++)
            {
                var p = transform.localPosition;
                var handle = p + Quaternion.Euler(0, yaw, 0) * new Vector3(HandleX, 0, 0);
                var step = Vector3.ClampMagnitude(new Vector3(target.x - handle.x, 0, target.z - handle.z), .012f);
                if (step.sqrMagnitude < 1e-7f) return;
                var next = handle + step;
                var back = new Vector3(p.x - next.x, 0, p.z - next.z).normalized;                 // from the new handle towards the axle
                float aim = Mathf.Atan2(-back.z, back.x) * Mathf.Rad2Deg;
                float turn = Mathf.Clamp(Mathf.DeltaAngle(yaw, aim), -5f, 5f), newYaw = yaw + turn;
                var np = next - Quaternion.Euler(0, newYaw, 0) * new Vector3(HandleX, 0, 0); np.y = p.y;
                if (!Move(np, newYaw) && !Move(p + step, yaw) && !Move(p + new Vector3(step.x, 0, 0), yaw) && !Move(p + new Vector3(0, 0, step.z), yaw)) return;
            }
        }

        // turn on the spot; where there is no room it first rolls a little way out
        public void Turn(float degrees)
        {
            int n = Mathf.CeilToInt(Mathf.Abs(degrees) / 4f);
            for (int i = 0; i < n; i++)
            {
                float newYaw = yaw + degrees / n; var p = transform.localPosition;
                if (Move(p, newYaw)) continue;
                bool done = false;
                for (float r = .015f; r <= .121f && !done; r += .015f)
                    for (int k = 0; k < 8 && !done; k++)
                    {
                        var off = Quaternion.Euler(0, yaw + 180f + k * 45f, 0) * new Vector3(r, 0, 0);    // try straight out backwards first
                        if (Free(p + off * .5f, yaw, height) && Move(p + off, newYaw)) done = true;
                    }
                if (!done) return;
            }
        }

        public bool Move(Vector3 p, float newYaw)
        {
            if (!Free(p, newYaw, height)) return false;
            Record();
            Place(p, newYaw);
            return true;
        }

        void Record()
        {
            var now = new Pose { p = transform.localPosition, yaw = yaw };
            for (int i = 0; i < trail.Count; i++)           // back near an earlier pose: drop the loop
                if ((trail[i].p - now.p).sqrMagnitude < .012f * .012f && Mathf.Abs(Mathf.DeltaAngle(trail[i].yaw, now.yaw)) < 4f) { trail.RemoveRange(i, trail.Count - i); break; }
            if (trail.Count == 0 && (now.p - dockPosition).sqrMagnitude < 1e-6f && Mathf.Abs(Mathf.DeltaAngle(now.yaw, dockYaw)) < .5f) { trail.Add(now); return; }
            if (trail.Count == 0 || (trail[trail.Count - 1].p - now.p).sqrMagnitude > .008f * .008f || Mathf.Abs(Mathf.DeltaAngle(trail[trail.Count - 1].yaw, now.yaw)) > 2.5f) trail.Add(now);
        }

        void Place(Vector3 p, float newYaw)
        {
            var oldP = transform.localPosition; float oldYaw = yaw;
            if (wheels.Length > 0)
            {
                if (wheelAngle == null || wheelAngle.Length != wheels.Length) wheelAngle = new float[wheels.Length];
                for (int i = 0; i < wheels.Length; i++)
                {
                    if (wheels[i] == null) continue;
                    var w = wheels[i].localPosition; w.y = 0;
                    var moved = (p + Quaternion.Euler(0, newYaw, 0) * w) - (oldP + Quaternion.Euler(0, oldYaw, 0) * w);
                    float along = Vector3.Dot(moved, Quaternion.Euler(0, newYaw, 0) * Vector3.right);
                    wheelAngle[i] = Mathf.Repeat(wheelAngle[i] - along / WheelRadius * Mathf.Rad2Deg, 360f);
                    wheels[i].localRotation = Quaternion.Euler(0, 0, wheelAngle[i]);
                }
            }
            bellVelocity += Mathf.Min(60f, (p - oldP).magnitude * 1800f);
            yaw = newYaw; transform.localPosition = p; transform.localRotation = Quaternion.Euler(0, yaw, 0);
            CabPhysicsQueries.MarkDirty();
        }

        // whether a world point is inside the cart (give or take `margin`); anyHeight asks only about the floor it stands on
        public bool Occupies(Vector3 world, float margin, bool anyHeight)
        {
            var at = transform.parent != null ? transform.parent.InverseTransformPoint(world) : world;
            var q = Quaternion.Euler(0, -yaw, 0) * (at - transform.localPosition);
            foreach (var h in Hull)
                if (q.x > h[0] - margin && q.x < h[1] + margin && q.z > h[2] - margin && q.z < h[3] + margin
                    && (anyHeight || q.y > h[4] - margin && q.y < h[5] + h[6] * height + margin)) return true;
            return false;
        }

        // would the cart at this pose stay on the floor area and clear of every obstacle?
        public bool Free(Vector3 p, float atYaw, float atHeight) => Blocker(p, atYaw, atHeight) == -1;

        public int Blocker(Vector3 p, float atYaw, float atHeight)
        {
            var rot = Quaternion.Euler(0, atYaw, 0);
            for (int s = 0; s < Hull.Length; s++)
            {
                var h = Hull[s];
                var c = p + rot * new Vector3((h[0] + h[1]) * .5f, 0, (h[2] + h[3]) * .5f);
                Vector3 ax = rot * Vector3.right, az = rot * Vector3.forward;
                float ex = (h[1] - h[0]) * .5f, ez = (h[3] - h[2]) * .5f;
                float rx = Mathf.Abs(ax.x) * ex + Mathf.Abs(az.x) * ez, rz = Mathf.Abs(ax.z) * ex + Mathf.Abs(az.z) * ez;
                if (area.width > 0f && (c.x - rx < area.xMin || c.x + rx > area.xMax || c.z - rz < area.yMin || c.z + rz > area.yMax)) return -2;
                for (int i = 0; i < obstacles.Length; i++)
                {
                    if (i < ignore.Length && (ignore[i] & (1 << s)) != 0) continue;
                    if (SlabHits(s, p, atYaw, atHeight, obstacles[i])) return i;
                }
            }
            return -1;
        }

        // does hull slab s at this pose overlap the box b?
        public static bool SlabHits(int s, Vector3 p, float atYaw, float atHeight, Bounds b)
        {
            var h = Hull[s]; var rot = Quaternion.Euler(0, atYaw, 0);
            if (b.min.y >= p.y + h[5] + h[6] * atHeight || b.max.y <= p.y + h[4]) return false;
            Vector3 ax = rot * Vector3.right, az = rot * Vector3.forward, c = p + rot * new Vector3((h[0] + h[1]) * .5f, 0, (h[2] + h[3]) * .5f);
            float ex = (h[1] - h[0]) * .5f, ez = (h[3] - h[2]) * .5f;
            float rx = Mathf.Abs(ax.x) * ex + Mathf.Abs(az.x) * ez, rz = Mathf.Abs(ax.z) * ex + Mathf.Abs(az.z) * ez;
            float dx = b.center.x - c.x, dz = b.center.z - c.z, bx = b.extents.x, bz = b.extents.z;
            if (Mathf.Abs(dx) >= rx + bx || Mathf.Abs(dz) >= rz + bz) return false;                                   // world axes
            return Mathf.Abs(dx * ax.x + dz * ax.z) < ex + Mathf.Abs(ax.x) * bx + Mathf.Abs(ax.z) * bz                 // cart axes
                && Mathf.Abs(dx * az.x + dz * az.z) < ez + Mathf.Abs(az.x) * bx + Mathf.Abs(az.z) * bz;
        }

        public void ApplyHeight()
        {
            if (upper != null) upper.localPosition = upperRest + Vector3.up * height;
            Vector2 top = StairTop + new Vector2(0, height);
            for (int i = 0; i < steps.Length; i++)
            {
                float t = (i + .35f) / 9f; var d = (Vector2.Lerp(StairFoot, top, t) - Vector2.Lerp(StairFoot, StairTop, t));
                if (steps[i] != null) steps[i].localPosition = stepRest[i] + new Vector3(d.x, d.y, 0);
            }
            for (int i = 0; i < rails.Length; i++)
            {
                var d = Vector2.Lerp(StairFoot, top, RailT[i]) - Vector2.Lerp(StairFoot, StairTop, RailT[i]);
                if (rails[i] != null) rails[i].localPosition = railRest[i] + new Vector3(d.x, d.y, 0);
            }
            var foot = StairFoot + new Vector2(0, -.012f);
            Span(stringer, foot, top + new Vector2(0, -.012f), .02f);
            for (int i = 0; i < ropes.Length; i++)
            {
                var a = Vector2.Lerp(StairFoot, top, RailT[i]) + new Vector2(0, .086f);
                var b = i < RailT.Length - 1 ? Vector2.Lerp(StairFoot, top, RailT[i + 1]) + new Vector2(0, .086f) : new Vector2(-.100f, .652f + height);
                Span(ropes[i], a, b, 0f);
            }
            CabPhysicsQueries.MarkDirty();
        }

        // stretch a unit-length part (modelled along +x from the origin) from a to b, with `over` extra length at both ends
        static void Span(Transform t, Vector2 a, Vector2 b, float over)
        {
            if (t == null) return;
            var d = b - a; float len = d.magnitude; var n = d / len;
            t.localPosition = new Vector3(a.x - n.x * over, a.y - n.y * over, 0);
            t.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            t.localScale = new Vector3(len + over * 2f, 1f, 1f);
        }

        public override void Step(float dt)
        {
            time += dt;
            if (seeking)
            {
                float h = Mathf.MoveTowards(height, goalHeight, dt * .22f);
                if (!TryHeight(h) || Mathf.Approximately(height, goalHeight)) seeking = false;
            }
            if (homing && grabbed < 0) GoHome(dt);
            // bell: a damped pendulum; pennant: a steady flutter
            bellVelocity += (-bellSwing * 120f - bellVelocity * 2.2f) * dt; bellSwing = Mathf.Clamp(bellSwing + bellVelocity * dt, -50f, 50f);
            if (bell != null) bell.localRotation = Quaternion.Euler(bellSwing, 0, 0);
            if (pennant != null) pennant.localRotation = Quaternion.Euler(0, 13f * Mathf.Sin(time * 2.6f) + 5f * Mathf.Sin(time * 7.1f), 0);
        }

        void GoHome(float dt)
        {
            var goal = trail.Count > 0 ? trail[trail.Count - 1] : new Pose { p = dockPosition, yaw = dockYaw };
            var p = Vector3.MoveTowards(transform.localPosition, goal.p, dt * .28f);
            float a = Mathf.MoveTowardsAngle(yaw, goal.yaw, dt * 90f);
            // lower the telescope first if the way back is under something
            if (!Free(p, a, height) && height > MinHeight) { height = Mathf.MoveTowards(height, MinHeight, dt * .3f); ApplyHeight(); return; }
            Place(p, a);
            if ((p - goal.p).sqrMagnitude < 1e-7f && Mathf.Abs(Mathf.DeltaAngle(a, goal.yaw)) < .1f)
            {
                if (trail.Count > 0) trail.RemoveAt(trail.Count - 1);
                else { homing = false; SetHeight(0f, true); }
            }
        }
    }
}
