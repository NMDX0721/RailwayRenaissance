using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RailwayRenaissance.Cab
{
    // The derailed train as rigid bodies, in a physics world of its own so that nothing in the game's world is touched: each car
    // is a body box on two bogie boxes, neighbours are held by couplers that can break, and the ground is the line's own meshes
    // taken as colliders. The cars that are seen only follow these stand-ins. Stepped by hand, so slow motion costs nothing.
    public sealed class CabWreckPhysics
    {
        public const float Step = 1f / 240f;
        const float Mass = 40000f;
        // a car as the physics sees it (metres, heights above the rail)
        public const float HalfLength = 10.5f, HalfWidth = 1.45f, Height = 4.05f, BogieAt = 6.3f;

        public sealed class Car
        {
            public Transform body; public CabConsistFollower follower;
            public Rigidbody proxy; public float centreZ, delay; public bool released;      // centreZ: the car's middle, in the head car's frame
            public Vector3 start; public Quaternion startTurn;                   // the seen car, as it was
            Vector3 offset; Quaternion relative;
            internal Vector3 lastPosition, shownPosition; internal Quaternion lastTurn, shownTurn;
            public Vector3 Position => shownPosition;
            public Quaternion Turn => shownTurn;

            internal void Bind() { var q = Quaternion.Inverse(proxy.rotation); offset = q * (body.position - proxy.position); relative = q * body.rotation; lastPosition = shownPosition = proxy.position; lastTurn = shownTurn = proxy.rotation; }
            internal void Show(float between)
            {
                if (body == null || proxy == null) return;
                shownPosition = Vector3.Lerp(lastPosition, proxy.position, between); shownTurn = Quaternion.Slerp(lastTurn, proxy.rotation, between);
                body.SetPositionAndRotation(shownPosition + shownTurn * offset, shownTurn * relative);
            }
        }

        public struct Contact { public Car car; public Vector3 point, inward; public float jolt, sliding; }

        sealed class Listener : MonoBehaviour
        {
            public Car car; public CabWreckPhysics world;
            void OnCollisionEnter(Collision hit) => world.Heard(car, hit);
            void OnCollisionStay(Collision hit) => world.Heard(car, hit);
        }

        public readonly List<Car> Cars = new List<Car>();
        public readonly List<Contact> Contacts = new List<Contact>();
        public Scene Scene { get; private set; }
        PhysicsScene physics;
        PhysicsMaterial steel, wheels, earth;
        float owed, time, speed, side; bool overturn; int used;
        // names of the first meshes taken as ground, and how many there were, for checking
        public string Used = "";
        public int GroundCount => used;
        Vector3 forward, right, along;

        public void Build(List<Car> cars, Vector3 ahead, float railY, Vector3[] rail, float metresPerSecond, bool tips, float way)
        {
            forward = ahead; right = Vector3.Cross(Vector3.up, ahead).normalized; speed = metresPerSecond; overturn = tips; side = way;
            Scene = SceneManager.CreateScene("Derail_Physics_" + Time.frameCount, new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            physics = Scene.GetPhysicsScene();
            PhysicsMaterial Surface(string name, float grip, float spring) => new PhysicsMaterial(name) { dynamicFriction = grip, staticFriction = grip + .1f, bounciness = spring };
            steel = Surface("Body", .42f, .08f); wheels = Surface("Wheels", .55f, 0f); earth = Surface("Earth", .55f, 0f);
            Ground(cars, ahead, railY, rail);
            var head = cars[0].body; var at = head.position; var turned = head.rotation;
            var lie = turned * Vector3.back; if (Vector3.Dot(lie, ahead) < 0f) lie = -lie;
            along = lie;

            Cars.Clear(); Cars.AddRange(cars);
            foreach (var car in Cars)
            {
                // along the head car's own slope: the line climbs and falls
                var centre = at + turned * new Vector3(0f, CabReviewTrack.RailDatum + .04f, car.centreZ);
                var go = new GameObject("Proxy_" + car.body.name); SceneManager.MoveGameObjectToScene(go, Scene);
                go.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(lie, Vector3.up));
                void Box(Vector3 at, Vector3 size, PhysicsMaterial material) { var c = go.AddComponent<BoxCollider>(); c.center = at; c.size = size; c.sharedMaterial = material; }
                Box(new Vector3(0f, (1f + Height) * .5f, 0f), new Vector3(HalfWidth * 2f, Height - 1f, HalfLength * 2f), steel);
                foreach (var end in new[] { -1f, 1f }) Box(new Vector3(0f, .53f, end * BogieAt), new Vector3(2f, .96f, 3.4f), wheels);
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = Mass; rb.automaticCenterOfMass = false; rb.centerOfMass = new Vector3(0f, 1.65f, 0f);
                rb.maxDepenetrationVelocity = 2.5f; rb.solverIterations = 24; rb.solverVelocityIterations = 8;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; rb.maxAngularVelocity = 4f;
                rb.linearVelocity = lie * speed; rb.angularDamping = .25f;
                var ear = go.AddComponent<Listener>(); ear.car = car; ear.world = this;
                car.proxy = rb; car.released = false; car.Bind();
            }
            // couplers, front car to back along the line
            var order = new List<Car>(Cars); order.Sort((a, b) => Vector3.Dot(b.proxy.position, forward).CompareTo(Vector3.Dot(a.proxy.position, forward)));
            for (int i = 1; i < order.Count; i++)
            {
                Car lead = order[i - 1], tail = order[i];
                var joint = tail.proxy.gameObject.AddComponent<ConfigurableJoint>();
                joint.connectedBody = lead.proxy; joint.autoConfigureConnectedAnchor = false;
                var mine = new Vector3(0f, 1.1f, HalfLength + .1f);
                joint.anchor = mine; joint.connectedAnchor = lead.proxy.transform.InverseTransformPoint(tail.proxy.transform.TransformPoint(mine));
                joint.axis = Vector3.forward; joint.secondaryAxis = Vector3.up;
                joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Limited;
                joint.linearLimit = new SoftJointLimit { limit = .22f };
                joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Limited;
                joint.lowAngularXLimit = new SoftJointLimit { limit = -32f }; joint.highAngularXLimit = new SoftJointLimit { limit = 32f };
                joint.angularYLimit = new SoftJointLimit { limit = overturn ? 38f : 22f }; joint.angularZLimit = new SoftJointLimit { limit = 14f };
                joint.breakForce = Mass * 45f; joint.breakTorque = Mass * 110f;
                joint.enableCollision = true;
            }
        }

        // the line's own meshes near the place, as colliders; a flat floor under everything as a backstop
        void Ground(List<Car> cars, Vector3 ahead, float railY, Vector3[] rail)
        {
            // the rail's height where a mesh lies (the line climbs and falls): the highest rail point over it, else the nearest
            float RailAt(Bounds b)
            {
                float over = float.MinValue, nearest = railY, best = float.MaxValue;
                foreach (var p in rail)
                {
                    if (p.x > b.min.x - 2f && p.x < b.max.x + 2f && p.z > b.min.z - 2f && p.z < b.max.z + 2f) over = Mathf.Max(over, p.y);
                    float x = p.x - b.center.x, z = p.z - b.center.z, far = x * x + z * z;
                    if (far < best) { best = far; nearest = p.y; }
                }
                return over > float.MinValue ? over : nearest;
            }
            var from = cars[0].body.position; var reach = new Bounds(from + ahead * 30f, new Vector3(30f, 30f, 30f)); reach.Encapsulate(from + ahead * 140f); reach.Encapsulate(from - ahead * 90f); reach.Expand(new Vector3(24f, 0f, 24f));
            foreach (var filter in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                var mesh = filter.sharedMesh; var r = filter.GetComponent<MeshRenderer>();
                if (mesh == null || r == null || !r.enabled || !mesh.isReadable || mesh.vertexCount > 90000) continue;
                var b = r.bounds;
                // only the line itself: what lies wholly under the rails, and the land. Anything standing higher may be part of the
                // train that is not a child of a car (gangways, people), and a collider inside a car would fling it into the air
                bool land = filter.name.StartsWith("Terrain");
                if (!b.Intersects(reach) || !land && b.max.y > RailAt(b) + .12f) continue;
                if (filter.name.StartsWith("Ballast_Stones_") || cars.Exists(c => filter.transform.IsChildOf(c.body))) continue;
                if (mesh.GetTopology(0) != MeshTopology.Triangles || b.size.x * b.size.z < .02f) continue;
                var go = new GameObject("Ground"); SceneManager.MoveGameObjectToScene(go, Scene);
                var t = filter.transform; go.transform.SetPositionAndRotation(t.position, t.rotation); go.transform.localScale = t.lossyScale;
                var collider = go.AddComponent<MeshCollider>(); collider.sharedMesh = mesh; collider.sharedMaterial = earth;
                Used += used++ < 14 ? filter.name + " " : "";
            }
            var floor = new GameObject("Floor"); SceneManager.MoveGameObjectToScene(floor, Scene);
            floor.transform.position = new Vector3(from.x, railY - 12f, from.z);       // only so that nothing can fall for ever
            var box = floor.AddComponent<BoxCollider>(); box.size = new Vector3(600f, 1f, 600f); box.sharedMaterial = earth;
            // the land beside it: the world's own terrain colliders, copied across
            foreach (var other in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (!other.enabled || other.isTrigger || !other.name.StartsWith("Terrain") || !other.bounds.Intersects(reach)) continue;
                var go = new GameObject("Land"); SceneManager.MoveGameObjectToScene(go, Scene);
                go.transform.SetPositionAndRotation(other.transform.position, other.transform.rotation); go.transform.localScale = other.transform.lossyScale;
                Collider copy = null;
                if (other is TerrainCollider hill) { var c = go.AddComponent<TerrainCollider>(); c.terrainData = hill.terrainData; copy = c; }
                else if (other is MeshCollider shape) { var c = go.AddComponent<MeshCollider>(); c.sharedMesh = shape.sharedMesh; copy = c; }
                else { Object.Destroy(go); continue; }
                copy.sharedMaterial = earth; Used += used++ < 14 ? other.name + " " : "";
            }
        }

        public void Advance(float seconds)
        {
            owed = Mathf.Min(owed + seconds, Step * 60f);
            while (owed >= Step)
            {
                owed -= Step; time += Step;
                foreach (var car in Cars) { car.lastPosition = car.proxy.position; car.lastTurn = car.proxy.rotation; Drive(car); }
                physics.Simulate(Step);
            }
            foreach (var car in Cars) car.Show(owed / Step);
        }

        // up to its moment a car is still on the rails; then it is thrown off them, and from there on it is all gravity and friction
        void Drive(Car car)
        {
            var rb = car.proxy;
            if (car.released)
            {
                if (overturn) return;
                // a derailment that is not an overturn: what still holds the car (the couplers' stiffness, the bogies' own width
                // in the ballast) keeps it from rolling over, leaning as the ground lies
                var axis = rb.rotation * Vector3.forward;
                float lean = Vector3.Dot(Vector3.Cross(rb.rotation * Vector3.up, Vector3.up), axis);
                rb.AddTorque(axis * (lean * 7f - Vector3.Dot(rb.angularVelocity, axis) * 3f), ForceMode.Acceleration);
                return;
            }
            if (time < car.delay) { var v = rb.linearVelocity; rb.linearVelocity = along * speed + Vector3.up * Mathf.Min(0f, v.y - along.y * speed); rb.angularVelocity = Vector3.zero; return; }
            car.released = true;
            float share = car.delay > .01f ? .8f : 1f;
            var nose = rb.position + along * BogieAt + Vector3.up * .5f;
            if (overturn)
            {
                rb.AddTorque(forward * (-side * 1.55f * share), ForceMode.VelocityChange);      // enough to carry it past the point of no return
                rb.AddForce(right * (side * 1.3f * share), ForceMode.VelocityChange);
                rb.AddForceAtPosition(right * (side * .5f), nose, ForceMode.VelocityChange);
            }
            else
            {
                rb.AddForceAtPosition(right * (side * .6f * share), nose + Vector3.up, ForceMode.VelocityChange);      // level with the weight: it slews, it does not roll
                rb.angularDamping = 1.3f;     // the other bogie and the couplers still hold it more or less upright and in line
            }
        }

        // the colliders of the cars' stand-ins (loose debris is told to pass them by: it starts inside them)
        public List<Collider> Hulls()
        {
            var list = new List<Collider>();
            foreach (var car in Cars) if (car.proxy != null) list.AddRange(car.proxy.GetComponents<Collider>());
            return list;
        }

        // where the ground is under a point, for standing a camera on it
        public float GroundUnder(Vector3 at, float otherwise)
            => physics.Raycast(at + Vector3.up * 12f, Vector3.down, out var hit, 30f) && hit.rigidbody == null ? hit.point.y : otherwise;

        void Heard(Car car, Collision hit)
        {
            if (!car.released || hit.contactCount == 0 || Contacts.Count > 48) return;
            var c = hit.GetContact(0);
            var v = car.proxy.GetPointVelocity(c.point);
            Contacts.Add(new Contact { car = car, point = c.point, inward = c.normal, jolt = hit.impulse.magnitude / car.proxy.mass, sliding = Vector3.ProjectOnPlane(v, c.normal).magnitude });
        }

        // each car: how high its middle is over what lies under it, how fast it moves, and what its lowest side touches, for checking
        public string Heights()
        {
            var text = "";
            foreach (var car in Cars)
            {
                var c = car.proxy.worldCenterOfMass; string under = "nothing"; float high = 99f;
                var hits = new RaycastHit[8];
                int n = physics.Raycast(c, Vector3.down, hits, 40f);
                for (int i = 0; i < n; i++) if (hits[i].rigidbody == null && hits[i].distance < high) { high = hits[i].distance; under = hits[i].collider.name; }
                text += $" [h {high:F1} over {under} v {car.proxy.linearVelocity.magnitude:F1} y {car.proxy.linearVelocity.y:F1}]";
            }
            return text;
        }

        public void Close()
        {
            Contacts.Clear(); Cars.Clear();
            if (Scene.IsValid()) SceneManager.UnloadSceneAsync(Scene);
            foreach (var m in new[] { steel, wheels, earth }) if (m != null) Object.Destroy(m);
        }
    }
}
