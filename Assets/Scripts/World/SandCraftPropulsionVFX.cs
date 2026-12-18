using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 沙雕号（WF_SandGunship_Eagle）全自动 VTOL 推进与马赫环离子焰 VFX 控制器。
    /// <para>
    /// 特性：
    /// 1. 带滞回保护（EMA 速度平滑 + 最小驻留时间）的 5 态自动飞行状态机：
    ///    Parked（停机）→ Takeoff（垂直起飞）→ Hover（低空悬停）→ Cruise（平飞巡航）→ Landing（降落进近），
    ///    自动驱动双侧倾转短舱（Eagle_NacellePivot_L/R）倾转并联动同级 SandCraftLandingGear 起落架收放。
    /// 2. 3 层叠加马赫环离子喷焰（128×256 程序化径向衰减+轴向锥化+3 道马赫激波环纹理，URP Additive 透明），
    ///    每台短舱与尾部主加速喷口配备动态点光源、硅基电弧琥珀脉动及贴地 VTOL 扬尘粒子（喷口本身只喷离子焰不喷沙）。
    /// </para>
    /// </summary>
    public class SandCraftPropulsionVFX : MonoBehaviour
    {
        public enum FlightMode
        {
            Parked = 0,
            Takeoff = 1,
            Hover = 2,
            Cruise = 3,
            Landing = 4
        }

        [Header("状态机与自动控制")]
        [Tooltip("启用后自动根据速度与离地高度切换 5 个飞行状态并联动起落架")]
        public bool autoDriveFromMotion = true;

        [Tooltip("速度 EMA 平滑时间常数（秒）")]
        public float velocitySmoothTime = 0.25f;

        [Tooltip("状态切换最小驻留时间（秒），防止边界抖动")]
        public float stateHoldTime = 0.45f;

        [Tooltip("垂直起飞/降落离地高度阈值（米）")]
        public float groundClearanceThreshold = 1.6f;

        [Tooltip("悬停与巡航切换的水平速度阈值（米/秒）")]
        public float cruiseSpeedEnter = 8.5f;
        public float cruiseSpeedExit = 5.5f;

        [Tooltip("静止判定速度阈值（米/秒）")]
        public float idleSpeedThreshold = 0.45f;

        [Tooltip("地面探测最大距离与层级")]
        public float groundProbeDistance = 60f;
        public LayerMask groundMask = ~0;

        [Header("短舱倾转与起落架联动")]
        [Tooltip("VTOL 垂直状态下的短舱 X 轴倾角（负值使尾喷口朝下 -Y）")]
        public float vtolTiltAngleDeg = -88f;
        public float nacelleTiltSpeed = 140f;

        [Header("手动覆盖参数（autoDriveFromMotion = false 时生效）")]
        [Range(0f, 1f)] public float manualThrottle01 = 0.5f;
        [Range(0f, 1f)] public float manualVtolTilt01 = 0.0f;

        [Header("马赫环火焰外观")]
        public float maxPlumeLength = 2.4f;
        public float maxPlumeRadius = 0.24f;
        public float sternPlumeScale = 1.35f;
        public float lightBaseIntensity = 4.2f;
        public float lightRange = 9.0f;

        public FlightMode CurrentMode => _currentMode;

        private FlightMode _currentMode = FlightMode.Parked;
        private float _stateTimer;
        private Vector3 _lastPos;
        private Vector3 _smoothVel;
        private bool _hasLastPos;

        private Transform _pivotL;
        private Transform _pivotR;
        private SandCraftLandingGear _landingGear;

        private float _currentTilt01;
        private float _currentThrottle01;
        private float _targetTilt01;
        private float _targetThrottle01;

        private Texture2D _machPlumeTex;
        private Material _coreMat;
        private Material _midMat;
        private Material _haloMat;
        private Material _amberMat;

        private struct PlumeUnit
        {
            public Transform Root;
            public Transform InnerCore;
            public Transform MidPlume;
            public Transform OuterHalo;
            public Light DynamicLight;
            public float BaseLength;
            public float BaseRadius;
            public float PhaseOffset;
            public bool IsStern;
        }

        private PlumeUnit[] _plumes;
        private Mesh _coneMesh;
        private ParticleSystem _groundDustPs;
        private Renderer[] _amberGlowRenderers;
        private Color _amberBaseColor = new Color(1.0f, 0.55f, 0.12f, 1f);

        private void Awake()
        {
            _pivotL = FindDeepChild(transform, "Eagle_NacellePivot_L");
            _pivotR = FindDeepChild(transform, "Eagle_NacellePivot_R");
            _landingGear = GetComponent<SandCraftLandingGear>();

            BuildMachPlumeAssets();
            BuildPlumeUnits();
            BuildGroundDustParticleSystem();
            CacheAmberGlowRenderers();

            _lastPos = transform.position;
            _hasLastPos = true;
        }

        private void OnDestroy()
        {
            if (_machPlumeTex != null) Destroy(_machPlumeTex);
            if (_coreMat != null) Destroy(_coreMat);
            if (_midMat != null) Destroy(_midMat);
            if (_haloMat != null) Destroy(_haloMat);
            if (_coneMesh != null) Destroy(_coneMesh);
        }

        /// <summary>
        /// 外部脚本直接设置油门与短舱倾转目标（会自动关闭 autoDriveFromMotion）。
        /// </summary>
        public void SetFlightState(float throttle01, float vtolTilt01)
        {
            autoDriveFromMotion = false;
            manualThrottle01 = Mathf.Clamp01(throttle01);
            manualVtolTilt01 = Mathf.Clamp01(vtolTilt01);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (autoDriveFromMotion)
            {
                UpdateAutoStateMachine(dt);
            }
            else
            {
                _targetThrottle01 = Mathf.Clamp01(manualThrottle01);
                _targetTilt01 = Mathf.Clamp01(manualVtolTilt01);
                _currentMode = _targetThrottle01 < 0.05f
                    ? FlightMode.Parked
                    : (_targetTilt01 > 0.45f ? FlightMode.Hover : FlightMode.Cruise);
            }

            // 平滑逼近油门与倾转角
            _currentThrottle01 = Mathf.MoveTowards(_currentThrottle01, _targetThrottle01, dt * 2.2f);
            float tiltRate = nacelleTiltSpeed / Mathf.Max(1f, Mathf.Abs(vtolTiltAngleDeg));
            _currentTilt01 = Mathf.MoveTowards(_currentTilt01, _targetTilt01, dt * tiltRate);

            ApplyNacelleTilt(_currentTilt01);
            UpdatePlumes(dt);
            UpdateAmberPulse();
            UpdateGroundDust();
        }

        private void UpdateAutoStateMachine(float dt)
        {
            Vector3 pos = transform.position;
            if (!_hasLastPos)
            {
                _lastPos = pos;
                _hasLastPos = true;
            }

            Vector3 rawVel = (pos - _lastPos) / dt;
            _lastPos = pos;

            float alpha = 1f - Mathf.Exp(-dt / Mathf.Max(0.02f, velocitySmoothTime));
            _smoothVel = Vector3.Lerp(_smoothVel, rawVel, alpha);

            float horizSpeed = new Vector2(_smoothVel.x, _smoothVel.z).magnitude;
            float vertSpeed = _smoothVel.y;
            float totalSpeed = _smoothVel.magnitude;
            float altitude = ProbeGroundAltitude();

            _stateTimer += dt;
            FlightMode nextMode = _currentMode;

            if (_stateTimer >= stateHoldTime)
            {
                switch (_currentMode)
                {
                    case FlightMode.Parked:
                        if (altitude > groundClearanceThreshold || vertSpeed > 0.6f || totalSpeed > idleSpeedThreshold)
                            nextMode = FlightMode.Takeoff;
                        break;

                    case FlightMode.Takeoff:
                        if (horizSpeed >= cruiseSpeedEnter)
                            nextMode = FlightMode.Cruise;
                        else if (altitude > groundClearanceThreshold * 1.4f && Mathf.Abs(vertSpeed) < 0.9f)
                            nextMode = FlightMode.Hover;
                        else if (altitude <= groundClearanceThreshold * 0.65f && totalSpeed < idleSpeedThreshold)
                            nextMode = FlightMode.Parked;
                        break;

                    case FlightMode.Hover:
                        if (horizSpeed >= cruiseSpeedEnter)
                            nextMode = FlightMode.Cruise;
                        else if (vertSpeed < -0.75f && altitude < groundClearanceThreshold * 3.0f)
                            nextMode = FlightMode.Landing;
                        else if (altitude <= groundClearanceThreshold * 0.65f && totalSpeed < idleSpeedThreshold)
                            nextMode = FlightMode.Parked;
                        break;

                    case FlightMode.Cruise:
                        if (horizSpeed <= cruiseSpeedExit)
                            nextMode = (vertSpeed < -0.75f && altitude < groundClearanceThreshold * 3.5f)
                                ? FlightMode.Landing
                                : FlightMode.Hover;
                        break;

                    case FlightMode.Landing:
                        if (altitude <= groundClearanceThreshold * 0.6f && totalSpeed < idleSpeedThreshold)
                            nextMode = FlightMode.Parked;
                        else if (horizSpeed >= cruiseSpeedEnter)
                            nextMode = FlightMode.Cruise;
                        else if (vertSpeed > 0.6f)
                            nextMode = FlightMode.Takeoff;
                        break;
                }

                if (nextMode != _currentMode)
                {
                    _currentMode = nextMode;
                    _stateTimer = 0f;
                }
            }

            switch (_currentMode)
            {
                case FlightMode.Parked:
                    _targetThrottle01 = 0.0f;
                    _targetTilt01 = 0.0f;
                    SyncLandingGear(retracted: false);
                    break;
                case FlightMode.Takeoff:
                    _targetThrottle01 = 0.88f;
                    _targetTilt01 = 1.0f;
                    SyncLandingGear(retracted: false);
                    break;
                case FlightMode.Hover:
                    _targetThrottle01 = 0.68f;
                    _targetTilt01 = 0.92f;
                    SyncLandingGear(retracted: altitude > 3.2f);
                    break;
                case FlightMode.Cruise:
                    _targetThrottle01 = Mathf.Clamp01(0.65f + (horizSpeed - cruiseSpeedExit) * 0.025f);
                    _targetTilt01 = 0.0f;
                    SyncLandingGear(retracted: true);
                    break;
                case FlightMode.Landing:
                    _targetThrottle01 = 0.54f;
                    _targetTilt01 = 0.95f;
                    SyncLandingGear(retracted: false);
                    break;
            }
        }

        private void SyncLandingGear(bool retracted)
        {
            if (_landingGear != null)
            {
                _landingGear.SetRetracted(retracted);
            }
        }

        private float ProbeGroundAltitude()
        {
            Vector3 origin = transform.position + Vector3.up * 0.4f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, groundProbeDistance, groundMask, QueryTriggerInteraction.Ignore))
            {
                return Mathf.Max(0f, hit.distance - 0.4f);
            }
            return Mathf.Max(0f, transform.position.y);
        }

        private void ApplyNacelleTilt(float tilt01)
        {
            Quaternion rot = Quaternion.Euler(vtolTiltAngleDeg * tilt01, 0f, 0f);
            if (_pivotL != null) _pivotL.localRotation = rot;
            if (_pivotR != null) _pivotR.localRotation = rot;
        }

        private void BuildMachPlumeAssets()
        {
            // 128x256 程序化马赫激波环射流纹理：径向柔边 + 轴向锥衰减 + 3 道高光马赫环
            const int w = 128;
            const int h = 256;
            _machPlumeTex = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            _machPlumeTex.wrapMode = TextureWrapMode.Clamp;
            _machPlumeTex.filterMode = FilterMode.Bilinear;

            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1); // 0=喷口根部, 1=尾焰尖端
                float axial = Mathf.Pow(1f - v, 1.35f);
                // 3 道马赫激波环（集中在前 75% 射流段）
                float diamond = 0f;
                if (v < 0.82f)
                {
                    float wave = Mathf.Sin((v / 0.82f) * Mathf.PI * 3f);
                    diamond = Mathf.Pow(Mathf.Clamp01(wave), 4f) * (1f - v * 0.65f);
                }

                for (int x = 0; x < w; x++)
                {
                    float u = (x / (float)(w - 1)) * 2f - 1f;
                    // 圆柱侧面在 UV 上包绕，使用平滑正弦包络防止接缝硬边
                    float radial = Mathf.Pow(Mathf.Clamp01(Mathf.Cos(u * Mathf.PI * 0.42f)), 0.7f);
                    float intensity = Mathf.Clamp01(axial * radial * (0.62f + 0.68f * diamond));
                    pixels[y * w + x] = new Color(1f, 1f, 1f, intensity);
                }
            }
            _machPlumeTex.SetPixels(pixels);
            _machPlumeTex.Apply();

            _coreMat = CreateAdditivePlumeMaterial(new Color(0.88f, 0.99f, 1.0f, 0.95f));
            _midMat = CreateAdditivePlumeMaterial(new Color(0.20f, 0.84f, 1.0f, 0.72f));
            _haloMat = CreateAdditivePlumeMaterial(new Color(0.08f, 0.52f, 1.0f, 0.34f));

            _coneMesh = BuildTaperedTubeMesh(16);
        }

        private Material CreateAdditivePlumeMaterial(Color tint)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            var mat = new Material(shader);
            mat.mainTexture = _machPlumeTex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _machPlumeTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            return mat;
        }

        private static Mesh BuildTaperedTubeMesh(int segments)
        {
            var mesh = new Mesh { name = "MachPlumeTube" };
            int rings = 14;
            int vertCount = (segments + 1) * rings;
            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[segments * (rings - 1) * 6];

            for (int r = 0; r < rings; r++)
            {
                float v = r / (float)(rings - 1);
                // 喷口根部(v=0)保持宽幅，沿轴向(z=0到-1)锥形收束并叠加4节马赫激波膨胀调制
                float machWave = 1f + 0.14f * Mathf.Sin(v * 4f * Mathf.PI * 2f) * (1f - v * 0.45f);
                float radius = Mathf.Lerp(1.0f, 0.14f, Mathf.Pow(v, 0.85f)) * machWave;
                for (int s = 0; s <= segments; s++)
                {
                    float u = s / (float)segments;
                    float ang = u * Mathf.PI * 2f;
                    int idx = r * (segments + 1) + s;
                    verts[idx] = new Vector3(Mathf.Cos(ang) * radius, Mathf.Sin(ang) * radius, -v);
                    uvs[idx] = new Vector2(u, v);
                }
            }

            int ti = 0;
            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = r * (segments + 1) + s;
                    int b = a + segments + 1;
                    tris[ti++] = a;
                    tris[ti++] = b;
                    tris[ti++] = a + 1;
                    tris[ti++] = a + 1;
                    tris[ti++] = b;
                    tris[ti++] = b + 1;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void BuildPlumeUnits()
        {
            var list = new System.Collections.Generic.List<PlumeUnit>(5);

            // 双侧倾转短舱各 2 个喷口（Unity 坐标相对于 Pivot: (±0.21, 0.02, -1.94)）
            if (_pivotL != null)
            {
                list.Add(CreatePlumeUnit("Plume_L_In", _pivotL, new Vector3(-0.21f, 0.02f, -1.94f), 1.0f, false, 0.0f));
                list.Add(CreatePlumeUnit("Plume_L_Out", _pivotL, new Vector3(0.21f, 0.02f, -1.94f), 1.0f, false, 1.3f));
            }
            if (_pivotR != null)
            {
                list.Add(CreatePlumeUnit("Plume_R_In", _pivotR, new Vector3(-0.21f, 0.02f, -1.94f), 1.0f, false, 2.6f));
                list.Add(CreatePlumeUnit("Plume_R_Out", _pivotR, new Vector3(0.21f, 0.02f, -1.94f), 1.0f, false, 3.9f));
            }

            // 尾部中央主加速喷口（Unity 根本地坐标: (0.0, 0.08, -4.48)）
            list.Add(CreatePlumeUnit("Plume_Stern", transform, new Vector3(0f, 0.08f, -4.48f), sternPlumeScale, true, 5.1f));

            _plumes = list.ToArray();
        }

        private PlumeUnit CreatePlumeUnit(string unitName, Transform parent, Vector3 localPos, float scaleMul, bool isStern, float phase)
        {
            var root = new GameObject(unitName).transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            root.localRotation = Quaternion.identity;

            Transform inner = CreatePlumeLayer("Core", root, _coreMat);
            Transform mid = CreatePlumeLayer("Mid", root, _midMat);
            Transform halo = CreatePlumeLayer("Halo", root, _haloMat);

            var lightGo = new GameObject("PlumeLight");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.localPosition = new Vector3(0f, 0f, -0.55f);
            var lt = lightGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(0.25f, 0.88f, 1.0f);
            lt.range = lightRange * scaleMul;
            lt.intensity = 0f;

            return new PlumeUnit
            {
                Root = root,
                InnerCore = inner,
                MidPlume = mid,
                OuterHalo = halo,
                DynamicLight = lt,
                BaseLength = maxPlumeLength * scaleMul,
                BaseRadius = maxPlumeRadius * scaleMul,
                PhaseOffset = phase,
                IsStern = isStern
            };
        }

        private Transform CreatePlumeLayer(string layerName, Transform parent, Material mat)
        {
            var go = new GameObject(layerName);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _coneMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        private void UpdatePlumes(float dt)
        {
            if (_plumes == null) return;
            float t = Time.time;

            for (int i = 0; i < _plumes.Length; i++)
            {
                PlumeUnit p = _plumes[i];
                // 尾部加速喷口仅在巡航/高油门且非纯悬停时全功率开启
                float drive = p.IsStern
                    ? Mathf.Clamp01(_currentThrottle01 * (1f - _currentTilt01 * 0.72f))
                    : _currentThrottle01;

                bool active = drive > 0.03f;
                p.Root.gameObject.SetActive(active);
                if (!active) continue;

                float flicker = 0.92f + 0.08f * Mathf.Sin(t * 38f + p.PhaseOffset) * Mathf.Cos(t * 23f);
                float len = p.BaseLength * Mathf.Lerp(0.25f, 1.0f, drive) * flicker;
                float rad = p.BaseRadius * Mathf.Lerp(0.55f, 1.0f, drive);

                p.InnerCore.localScale = new Vector3(rad * 0.42f, rad * 0.42f, len * 0.78f);
                p.MidPlume.localScale = new Vector3(rad * 0.85f, rad * 0.85f, len * 1.0f);
                p.OuterHalo.localScale = new Vector3(rad * 1.45f, rad * 1.45f, len * 1.15f);

                if (p.DynamicLight != null)
                {
                    p.DynamicLight.intensity = lightBaseIntensity * drive * flicker;
                }
            }
        }

        private void CacheAmberGlowRenderers()
        {
            var renderers = GetComponentsInChildren<Renderer>(true);
            var list = new System.Collections.Generic.List<Renderer>();
            foreach (var r in renderers)
            {
                if (r.sharedMaterial != null && r.sharedMaterial.name.Contains("glow_sand_amber"))
                {
                    list.Add(r);
                }
            }
            _amberGlowRenderers = list.ToArray();
        }

        private void UpdateAmberPulse()
        {
            if (_amberGlowRenderers == null || _amberGlowRenderers.Length == 0) return;
            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 4.5f);
            float mult = Mathf.Lerp(0.4f, 2.4f, _currentThrottle01) * pulse;
            for (int i = 0; i < _amberGlowRenderers.Length; i++)
            {
                var r = _amberGlowRenderers[i];
                if (r == null) continue;
                var m = r.material;
                if (m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", _amberBaseColor * mult);
                }
            }
        }

        private void BuildGroundDustParticleSystem()
        {
            var go = new GameObject("VTOL_GroundWashDust");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, -1.8f, -0.5f);

            _groundDustPs = go.AddComponent<ParticleSystem>();
            var main = _groundDustPs.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 7.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.5f);
            main.startColor = new Color(0.76f, 0.65f, 0.48f, 0.32f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false;

            var emission = _groundDustPs.emission;
            emission.rateOverTime = 0f;

            var shape = _groundDustPs.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 2.6f;
            shape.rotation = new Vector3(90f, 0f, 0f);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            if (s != null)
            {
                var mat = new Material(s);
                mat.color = new Color(0.76f, 0.65f, 0.48f, 0.30f);
                renderer.sharedMaterial = mat;
            }
        }

        private void UpdateGroundDust()
        {
            if (_groundDustPs == null) return;
            float alt = ProbeGroundAltitude();
            bool nearGround = alt < 5.5f && _currentThrottle01 > 0.25f && _currentTilt01 > 0.35f;

            var emission = _groundDustPs.emission;
            if (nearGround)
            {
                float factor = (1f - alt / 5.5f) * _currentThrottle01;
                emission.rateOverTime = 35f * factor;
                _groundDustPs.transform.position = transform.position - Vector3.up * alt + Vector3.up * 0.15f;
                if (!_groundDustPs.isPlaying) _groundDustPs.Play();
            }
            else
            {
                emission.rateOverTime = 0f;
                if (_groundDustPs.isPlaying) _groundDustPs.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private static Transform FindDeepChild(Transform parent, string name)
        {
            if (parent == null) return null;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform c = parent.GetChild(i);
                if (c.name == name) return c;
                Transform found = FindDeepChild(c, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
