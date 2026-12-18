using UnityEngine;
using RailwayRenaissance.Cab;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 实用功能长柄雨伞（无静态预制体，代码实时构建 8 骨弧面伞盖与弯柄）：
    /// 1) 挂接至林彪悍右手腕骨，复用 RaiseHand + Grip 手部 IK；
    /// 2) 真实挡雨挡雪（上报 CorridorSurfaceWaterSim 形成伞下干区+伞檐滴水、屏蔽降水粒子）；
    /// 3) 阻断隐性淋湿/寒意累积，间接保护 CrewVitals 活力与饱食；
    /// 4) 上车、五鼠尺度、翻越攀爬或力竭撑腿时自动收伞。
    /// </summary>
    public sealed class CorridorUmbrella : MonoBehaviour
    {
        public static CorridorUmbrella Current { get; private set; }

        [SerializeField] float canopyRadius = 0.68f;
        [SerializeField] float shaftLength = 0.86f;

        GameObject umbrellaRoot;
        Mesh canopyMesh, shaftMesh;
        Material canopyMat, shaftMat;
        WufengCorridorTrainBridge bridge;
        bool isOpen;
        float openAnim;

        public bool IsOpen => isOpen;
        public float CanopyWorldY => umbrellaRoot != null ? umbrellaRoot.transform.position.y + shaftLength : 0f;

        public static CorridorUmbrella EnsureInScene()
        {
            if (Current != null) return Current;
            var host = CorridorWeatherController.EnsureInScene();
            return host.GetComponent<CorridorUmbrella>() ?? host.gameObject.AddComponent<CorridorUmbrella>();
        }

        void OnEnable()
        {
            Current = this;
            if (Application.isPlaying) BuildMesh();
        }

        void OnDisable()
        {
            if (Current == this) Current = null;
            CorridorWeatherState.UmbrellaOpen = false;
            if (umbrellaRoot != null) Destroy(umbrellaRoot);
            if (canopyMesh != null) Destroy(canopyMesh);
            if (shaftMesh != null) Destroy(shaftMesh);
            if (canopyMat != null) Destroy(canopyMat);
            if (shaftMat != null) Destroy(shaftMat);
        }

        public bool Toggle()
        {
            SetOpen(!isOpen);
            return isOpen;
        }

        public void SetOpen(bool open, bool instant = false)
        {
            if (open && !CanHoldUmbrella()) open = false;
            isOpen = open;
            if (instant) openAnim = open ? 1f : 0f;
            CorridorWeatherState.UmbrellaOpen = open;
            if (bridge == null) bridge = FindAnyObjectByType<WufengCorridorTrainBridge>();
            var prot = bridge != null ? bridge.WalkingProtagonist : null;
            if (prot != null)
            {
                prot.SetUmbrellaHolding(open);
                prot.SetInteractionHandPose(false, SharedHandPose.PowerGrip, open ? 1f : 0f);
            }
            if (instant) SyncPose();
        }

        bool CanHoldUmbrella()
        {
            if (bridge == null) bridge = FindAnyObjectByType<WufengCorridorTrainBridge>();
            if (bridge == null) return false;
            return bridge.IsWorldWalking && !bridge.IsMouseScale && !bridge.IsFreeFlying
                && !bridge.IsBoarding && bridge.ActiveTraversal == WorldTraversalKind.None
                && bridge.WalkingProtagonist != null;
        }

        public Vector4 GetWorldDisc()
        {
            if (!isOpen || umbrellaRoot == null || !umbrellaRoot.activeInHierarchy)
                return Vector4.zero;
            Vector3 p = umbrellaRoot.transform.position;
            return new Vector4(p.x, p.z, canopyRadius * Mathf.Clamp01(openAnim), 1f);
        }

        void BuildMesh()
        {
            if (umbrellaRoot != null) return;
            umbrellaRoot = new GameObject("Wufeng_Umbrella_Runtime");
            umbrellaRoot.SetActive(false);

            Shader s = Resources.Load<Shader>("Shaders/AnimeStation") ?? Shader.Find("Universal Render Pipeline/Lit");
            canopyMat = new Material(s) { name = "WF_UmbrellaCanopyMat" };
            // 新海诚标志性清透天青蓝雨伞（避开沉闷死黑）
            canopyMat.SetColor("_BaseColor", new Color(0.28f, 0.58f, 0.90f, 1f));
            if (canopyMat.HasProperty("_Smoothness")) canopyMat.SetFloat("_Smoothness", 0.72f);
            if (canopyMat.HasProperty("_WorldTone")) canopyMat.SetFloat("_WorldTone", 1f);
            if (canopyMat.HasProperty("_Cull")) canopyMat.SetFloat("_Cull", 0f);

            shaftMat = new Material(s) { name = "WF_UmbrellaShaftMat" };
            shaftMat.SetColor("_BaseColor", new Color(0.28f, 0.19f, 0.12f, 1f));
            if (shaftMat.HasProperty("_WorldTone")) shaftMat.SetFloat("_WorldTone", 1f);

            // 8 骨弧面伞盖
            canopyMesh = BuildCanopyMesh(8, canopyRadius, 0.18f, shaftLength);
            var canopyGo = new GameObject("Canopy");
            canopyGo.transform.SetParent(umbrellaRoot.transform, false);
            canopyGo.AddComponent<MeshFilter>().sharedMesh = canopyMesh;
            canopyGo.AddComponent<MeshRenderer>().sharedMaterial = canopyMat;

            // 伞杆
            shaftMesh = BuildShaftMesh(0.011f, shaftLength);
            var shaftGo = new GameObject("Shaft");
            shaftGo.transform.SetParent(umbrellaRoot.transform, false);
            shaftGo.AddComponent<MeshFilter>().sharedMesh = shaftMesh;
            shaftGo.AddComponent<MeshRenderer>().sharedMaterial = shaftMat;
        }

        void LateUpdate()
        {
            if (!Application.isPlaying || umbrellaRoot == null) return;
            if (isOpen && !CanHoldUmbrella())
                SetOpen(false);

            openAnim = Mathf.MoveTowards(openAnim, isOpen ? 1f : 0f, Time.deltaTime * 7.5f);
            SyncPose();
            UpdateExposureAndVitals(Time.deltaTime);
        }

        void SyncPose()
        {
            if (umbrellaRoot == null) return;
            bool visible = openAnim > 0.02f;
            if (umbrellaRoot.activeSelf != visible)
                umbrellaRoot.SetActive(visible);

            if (visible && bridge != null && bridge.WalkingProtagonist != null)
            {
                var prot = bridge.WalkingProtagonist;
                Transform anchor = prot.RightWrist != null ? prot.RightWrist : prot.transform;
                if (prot.RightWrist != null)
                {
                    umbrellaRoot.transform.position = anchor.position + Vector3.up * 0.03f;
                    // 伞杆竖直略向前倾，随风微晃
                    float swayX = Mathf.Sin(Time.time * 2.1f) * CorridorWeatherState.WindStrength * 4.5f;
                    float swayZ = Mathf.Cos(Time.time * 1.7f) * CorridorWeatherState.WindStrength * 4.5f;
                    umbrellaRoot.transform.rotation = Quaternion.Euler(7f + swayX, prot.transform.eulerAngles.y, swayZ);
                }
                else
                {
                    umbrellaRoot.transform.position = prot.transform.position + Vector3.up * 1.32f + prot.transform.right * 0.22f;
                    umbrellaRoot.transform.rotation = Quaternion.Euler(6f, prot.transform.eulerAngles.y, 0f);
                }
                float spread = Mathf.Lerp(0.22f, 1f, openAnim);
                umbrellaRoot.transform.localScale = new Vector3(spread, 1f, spread);
                prot.SetUmbrellaHolding(isOpen);
                prot.SetInteractionHandPose(false, SharedHandPose.PowerGrip, isOpen ? 1f : 0f);
            }
        }

        public void StepExposureForReview(float dt) => UpdateExposureAndVitals(dt);

        void UpdateExposureAndVitals(float dt)
        {
            if (dt <= 0f) return;
            if (bridge == null) bridge = FindAnyObjectByType<WufengCorridorTrainBridge>();

            bool inTrain = bridge == null || !bridge.IsWorldWalking;
            bool underRoof = false;
            if (!inTrain && bridge != null)
            {
                Vector3 probe = bridge.WalkingProtagonist != null
                    ? bridge.WalkingProtagonist.transform.position
                    : (Camera.main != null ? Camera.main.transform.position : Vector3.zero);
                underRoof = Physics.Raycast(probe + Vector3.up * 0.5f, Vector3.up, 14f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            }

            bool sheltered = inTrain || underRoof || isOpen;
            CorridorWeatherState.CharacterSheltered = sheltered;
            CorridorWeatherState.CharacterUnderCover = inTrain || underRoof;

            float precip = Mathf.Max(CorridorWeatherState.RainIntensity, CorridorWeatherState.SnowIntensity);
            float cold = Mathf.Clamp01(Mathf.InverseLerp(8f, -5f, CorridorWeatherState.AmbientTempC));

            if (!sheltered && precip > 0.04f)
            {
                // 隐性淋湿与寒意累积
                CorridorWeatherState.CharacterWetness = Mathf.Clamp01(CorridorWeatherState.CharacterWetness + precip * 0.045f * dt);
                CorridorWeatherState.CharacterChill = Mathf.Clamp01(CorridorWeatherState.CharacterChill + (precip * 0.025f + cold * 0.03f) * dt);
            }
            else
            {
                float dryRate = inTrain ? 0.08f : (underRoof ? 0.045f : 0.03f);
                CorridorWeatherState.CharacterWetness = Mathf.Clamp01(CorridorWeatherState.CharacterWetness - dryRate * dt);
                CorridorWeatherState.CharacterChill = Mathf.Clamp01(CorridorWeatherState.CharacterChill - dryRate * 0.85f * dt);
            }

            // 当隐性淋湿/寒意超过阈值且仍处于未遮蔽状态，最终作用于 CrewVitals 显式活力与饱食
            float exposure = Mathf.Clamp01((CorridorWeatherState.CharacterWetness + CorridorWeatherState.CharacterChill) * 0.5f);
            if (!sheltered && exposure > 0.35f)
                CrewVitals.SpendWeatherExposure(dt, (exposure - 0.35f) / 0.65f);
        }

        static Mesh BuildCanopyMesh(int ribs, float radius, float domeDrop, float topY)
        {
            var verts = new Vector3[ribs + 1];
            var uvs = new Vector2[ribs + 1];
            var tris = new int[ribs * 3];

            verts[0] = new Vector3(0f, topY + 0.05f, 0f);
            uvs[0] = new Vector2(0.5f, 0.5f);

            for (int i = 0; i < ribs; i++)
            {
                float a = i * Mathf.PI * 2f / ribs;
                float x = Mathf.Cos(a) * radius;
                float z = Mathf.Sin(a) * radius;
                verts[i + 1] = new Vector3(x, topY - domeDrop, z);
                uvs[i + 1] = new Vector2(0.5f + x / (radius * 2f), 0.5f + z / (radius * 2f));

                int next = (i + 1) % ribs + 1;
                tris[i * 3 + 0] = 0;
                tris[i * 3 + 1] = next;
                tris[i * 3 + 2] = i + 1;
            }

            var mesh = new Mesh { name = "WF_UmbrellaCanopy" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            return mesh;
        }

        static Mesh BuildShaftMesh(float r, float length)
        {
            const int sides = 8;
            var verts = new Vector3[sides * 2];
            var tris = new int[sides * 6];
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                float x = Mathf.Cos(a) * r;
                float z = Mathf.Sin(a) * r;
                verts[i * 2 + 0] = new Vector3(x, -0.05f, z);
                verts[i * 2 + 1] = new Vector3(x, length + 0.08f, z);

                int next = (i + 1) % sides;
                int b0 = i * 2, t0 = i * 2 + 1, b1 = next * 2, t1 = next * 2 + 1;
                tris[i * 6 + 0] = b0; tris[i * 6 + 1] = t0; tris[i * 6 + 2] = t1;
                tris[i * 6 + 3] = b0; tris[i * 6 + 4] = t1; tris[i * 6 + 5] = b1;
            }
            var mesh = new Mesh { name = "WF_UmbrellaShaft" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
