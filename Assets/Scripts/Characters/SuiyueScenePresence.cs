using RailwayRenaissance.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RailwayRenaissance.Characters
{
    // Puts Suiyue into the Wufeng corridor world as a standing NPC beside the start platform.
    // She is spawned at runtime from Resources/World/SuiyueNpc, so rebuilding the generated scene never loses her.
    // She stands idle, turns toward the player when close, and looks at the camera with her eyes.
    public sealed class SuiyueScenePresence : MonoBehaviour
    {
        public const string ResourcePath = "World/SuiyueNpc";
        const string DisableKey = "RR_NO_SUIYUE";

        public static SuiyueScenePresence Instance { get; private set; }

        [SerializeField] float sideDistance = 4.2f;
        [SerializeField] float alongTrack = 1.5f;
        [SerializeField] float noticeRadius = 7f;
        [SerializeField] float turnSpeed = 140f;

        Transform actor;
        SuiyueFaceController face;
        RailwayCorridorAlignment alignment;
        Vector3 home;
        float homeYaw;
        float giveUpAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (System.Environment.GetEnvironmentVariable(DisableKey) == "1") return;
            if (FindAnyObjectByType<WufengCorridorTrainBridge>() == null) return;
            if (FindAnyObjectByType<SuiyueScenePresence>() != null) return;
            var go = new GameObject("SuiyueScenePresence");
            SceneManager.MoveGameObjectToScene(go, SceneManager.GetActiveScene());
            Instance = go.AddComponent<SuiyueScenePresence>();
        }

        void Start()
        {
            giveUpAt = Time.time + 20f;
        }

        void Update()
        {
            if (actor == null)
            {
                if (Time.time > giveUpAt) { enabled = false; return; }
                TrySpawn();
                return;
            }
            Tick();
        }

        public bool TrySpawn()
        {
            if (actor != null) return true;
            if (alignment == null) alignment = FindAnyObjectByType<RailwayCorridorAlignment>();
            if (alignment == null) return false;
            var prefab = Resources.Load<GameObject>(ResourcePath);
            if (prefab == null) { enabled = false; return false; }

            var s = alignment.SampleAt(0.0);
            var nearest = PlatformClearanceVolume.FindNearest(s.Position, 45f);
            float sign = nearest != null && nearest.spec.lateralSign != 0f ? Mathf.Sign(nearest.spec.lateralSign) : 1f;
            Vector3 along = Vector3.Cross(Vector3.up, s.Right).normalized * -sign;
            Vector3 pos = s.Position + s.Right * (sign * sideDistance) + along * alongTrack;

            // wait for terrain / platform colliders: no ground yet means try again next frame
            if (!Physics.Raycast(pos + Vector3.up * 30f, Vector3.down, out var hit, 80f, ~0, QueryTriggerInteraction.Ignore)) return false;
            pos.y = hit.point.y;

            Vector3 faceDir = -s.Right * sign;           // toward the track
            homeYaw = Quaternion.LookRotation(Vector3.ProjectOnPlane(faceDir, Vector3.up)).eulerAngles.y;
            home = pos;
            var inst = Instantiate(prefab, pos, Quaternion.Euler(0f, homeYaw, 0f));
            inst.name = "Suiyue_NPC";
            SceneManager.MoveGameObjectToScene(inst, gameObject.scene);
            actor = inst.transform;
            face = inst.GetComponentInChildren<SuiyueFaceController>();
            return true;
        }

        public Transform Actor => actor;

        void Tick()
        {
            var cam = Camera.main;
            float targetYaw = homeYaw;
            Vector2 gaze = Vector2.zero;
            if (cam != null)
            {
                Vector3 to = cam.transform.position - actor.position;
                Vector3 flat = Vector3.ProjectOnPlane(to, Vector3.up);
                if (flat.magnitude < noticeRadius && flat.sqrMagnitude > .01f)
                {
                    targetYaw = Quaternion.LookRotation(flat).eulerAngles.y;
                    Vector3 local = actor.InverseTransformDirection(to.normalized);
                    gaze = new Vector2(Mathf.Clamp(local.x * 2f, -1f, 1f), Mathf.Clamp((local.y + .1f) * 2f, -1f, 1f));
                }
            }
            float yaw = Mathf.MoveTowardsAngle(actor.eulerAngles.y, targetYaw, turnSpeed * Time.deltaTime);
            actor.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (face != null) face.SetGaze(gaze);
        }
    }
}
