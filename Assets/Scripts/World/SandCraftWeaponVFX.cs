using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 沙雕号（WF_SandGunship_Eagle）硬核四路武器系统开火特效控制器。
    /// <para>
    /// 武器坐标（基于 WF_SandGunship_Eagle Unity 根本地坐标）：
    /// 1. 顶部双联装 3.25m 电磁导轨主炮：(±0.30, 1.65, 3.95) —— Dahlgren 物理电枢等离子爆燃 + 制退器侧向喷射 + 45 颗炽热熔渣火花 + 深色硝烟 + 高超音速钨芯穿甲弹丸
    /// 2. 翼肩双联 6 联装 Mk41 VLS 垂发导弹舱：(±1.20, 0.96, -0.50) —— 尖锥弹头+十字尾翼精细导弹网格 + 滚滚 Al2O3 浓烟柱 + 橙红固体火箭核心
    /// 3. 机鼻颌下 30mm 双联装机炮：(±0.16, -0.74, 4.65) —— 交错湍流火球 + 硝烟 + 细锐曳光弹道
    /// 4. 尾部双联装 RWS/CIWS 近防炮：(±0.90, 1.03, -3.86) —— 高频防空曳光点射与湍流炮口焰
    /// </para>
    /// </summary>
    public class SandCraftWeaponVFX : MonoBehaviour
    {
        [Header("主炮（3.25m 双联装电磁导轨炮）")]
        public float sabotSpeed = 85f;
        public float mainCannonFlashDuration = 0.24f;
        public float mainCannonLightIntensity = 14f;

        [Header("肩部 Mk41 VLS 导弹")]
        public float missileClimbSpeed = 9.5f;
        public float missileCruiseSpeed = 28f;
        public float missileLifetime = 2.6f;

        [Header("颌下 30mm 机炮与尾部 CIWS")]
        public float autocannonTracerLength = 22f;
        public float ciwsTracerLength = 18f;

        private static readonly Vector3[] MainMuzzles =
        {
            new Vector3(-0.30f, 1.65f, 3.95f),
            new Vector3( 0.30f, 1.65f, 3.95f)
        };

        private static readonly Vector3[] VlsBays =
        {
            new Vector3(-1.20f, 0.96f, -0.50f),
            new Vector3( 1.20f, 0.96f, -0.50f)
        };

        private static readonly Vector3[] ChinMuzzles =
        {
            new Vector3(-0.16f, -0.74f, 4.65f),
            new Vector3( 0.16f, -0.74f, 4.65f)
        };

        private static readonly Vector3[] CiwsMuzzles =
        {
            new Vector3(-0.90f, 1.03f, -3.86f),
            new Vector3( 0.90f, 1.03f, -3.86f)
        };

        private Texture2D _cloudTex;
        private Material _fireCloudMat;
        private Material _smokeCloudMat;
        private Material _sparkMat;
        private Material _wakeMat;
        private Material _missileBodyMat;
        private Mesh _missileMesh;

        private int _chinToggle;
        private int _ciwsToggle;

        private void Awake()
        {
            _cloudTex = BuildFbmCloudTexture(64);
            _fireCloudMat = CreateParticleMat(new Color(1.0f, 0.52f, 0.12f, 0.92f), _cloudTex, additive: true);
            _smokeCloudMat = CreateParticleMat(new Color(0.76f, 0.78f, 0.80f, 0.42f), _cloudTex, additive: false);
            _sparkMat = CreateParticleMat(new Color(1.0f, 0.76f, 0.32f, 1.0f), _cloudTex, additive: true);
            _wakeMat = CreateParticleMat(new Color(0.35f, 0.88f, 1.0f, 0.55f), null, additive: true);
            _missileBodyMat = CreateOpaqueMetalMat(new Color(0.45f, 0.48f, 0.52f));
            _missileMesh = BuildMissileMesh();
        }

        private void OnDestroy()
        {
            if (_cloudTex != null) Destroy(_cloudTex);
            if (_fireCloudMat != null) Destroy(_fireCloudMat);
            if (_smokeCloudMat != null) Destroy(_smokeCloudMat);
            if (_sparkMat != null) Destroy(_sparkMat);
            if (_wakeMat != null) Destroy(_wakeMat);
            if (_missileBodyMat != null) Destroy(_missileBodyMat);
            if (_missileMesh != null) Destroy(_missileMesh);
        }

        /// <summary>
        /// 触发主炮齐射或单管射击（barrelIndex = -1 时双管齐射，0=左管，1=右管）。
        /// </summary>
        public void FireMainCannon(int barrelIndex = -1)
        {
            if (barrelIndex < 0)
            {
                StartCoroutine(CoMainRailgunBlast(MainMuzzles[0]));
                StartCoroutine(CoMainRailgunBlast(MainMuzzles[1]));
            }
            else
            {
                int idx = Mathf.Clamp(barrelIndex, 0, 1);
                StartCoroutine(CoMainRailgunBlast(MainMuzzles[idx]));
            }
        }

        /// <summary>
        /// 从左(0)或右(1)肩部 Mk41 VLS 发射一枚热发射战术导弹。
        /// </summary>
        public void FireShoulderMissile(int side = 0)
        {
            int idx = Mathf.Clamp(side, 0, 1);
            StartCoroutine(CoShoulderMissile(VlsBays[idx]));
        }

        /// <summary>
        /// 触发颌下 30mm 双联装机炮交替点射。
        /// </summary>
        public void FireChinAutocannon()
        {
            Vector3 localPos = ChinMuzzles[_chinToggle % 2];
            _chinToggle++;
            StartCoroutine(CoAutocannonShot(localPos, transform.forward, autocannonTracerLength, 0.08f));
        }

        /// <summary>
        /// 触发尾部双联装 CIWS/RWS 近防炮高射速点射。
        /// </summary>
        public void FireCiwsBurst()
        {
            Vector3 localPos = CiwsMuzzles[_ciwsToggle % 2];
            _ciwsToggle++;
            Vector3 aimDir = (-transform.forward + transform.up * 0.25f).normalized;
            StartCoroutine(CoAutocannonShot(localPos, aimDir, ciwsTracerLength, 0.07f));
        }

        /// <summary>
        /// 演示全武器齐射序列（主炮齐射 + 左右 VLS 发射 + 颌下机炮 6 连发 + 尾部 CIWS 4 连发）。
        /// </summary>
        public void TriggerDemoSalvo()
        {
            StartCoroutine(CoDemoSalvo());
        }

        private IEnumerator CoDemoSalvo()
        {
            FireMainCannon(-1);
            FireShoulderMissile(0);
            yield return new WaitForSeconds(0.14f);
            FireShoulderMissile(1);

            for (int i = 0; i < 6; i++)
            {
                FireChinAutocannon();
                if (i < 4) FireCiwsBurst();
                yield return new WaitForSeconds(0.085f);
            }
        }

        private IEnumerator CoMainRailgunBlast(Vector3 localMuzzle)
        {
            Vector3 worldPos = transform.TransformPoint(localMuzzle);
            Vector3 dir = Quaternion.AngleAxis(-3f, transform.right) * transform.forward;
            Vector3 right = transform.right;

            // 1. 主炮口湍流等离子爆燃云 + 制退器 ±X 侧向喷流 + 45 颗炽热熔渣火花 + 硝烟
            SpawnTurbulentBurst("Main_PlasmaFireball", worldPos + dir * 0.25f, dir, 18, 0.55f, 1.35f, 4f, 11f, 0.12f, 0.22f, _fireCloudMat, 28f);
            SpawnTurbulentBurst("Main_BrakeJet_L", worldPos - dir * 0.20f - right * 0.22f, -right, 10, 0.28f, 0.65f, 5f, 12f, 0.08f, 0.16f, _fireCloudMat, 18f);
            SpawnTurbulentBurst("Main_BrakeJet_R", worldPos - dir * 0.20f + right * 0.22f, right, 10, 0.28f, 0.65f, 5f, 12f, 0.08f, 0.16f, _fireCloudMat, 18f);
            SpawnTurbulentBurst("Main_Gunsmoke", worldPos + dir * 0.35f, dir, 14, 0.65f, 1.75f, 1.5f, 4.5f, 0.45f, 0.95f, _smokeCloudMat, 32f);
            SpawnSlagSparks(worldPos, dir, 45, 24f);

            // 2. 动态炮口火光
            var lightGo = new GameObject("MainCannon_Light");
            lightGo.transform.position = worldPos + dir * 0.45f;
            var lt = lightGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1.0f, 0.58f, 0.16f);
            lt.range = 16f;
            lt.intensity = mainCannonLightIntensity;

            // 3. 重炮口径钨芯穿甲弹丸 + 短促炽热等离子尾迹（非细长激光丝）
            var dartGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(dartGo.GetComponent<Collider>());
            dartGo.name = "Railgun_HeavyShell";
            dartGo.transform.position = worldPos + dir * 0.35f;
            dartGo.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(90f, 0f, 0f);
            dartGo.transform.localScale = new Vector3(0.095f, 0.42f, 0.095f);
            dartGo.GetComponent<MeshRenderer>().sharedMaterial = _missileBodyMat;

            var wake = dartGo.AddComponent<TrailRenderer>();
            wake.sharedMaterial = _wakeMat;
            wake.time = 0.055f;
            wake.startWidth = 0.09f;
            wake.endWidth = 0.01f;

            float elapsed = 0f;
            while (elapsed < mainCannonFlashDuration)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                float u = Mathf.Clamp01(elapsed / mainCannonFlashDuration);
                lt.intensity = mainCannonLightIntensity * (1f - u) * (1f - u);
                if (dartGo != null) dartGo.transform.position += dir * (sabotSpeed * dt);
                yield return null;
            }

            Destroy(lightGo);
            if (dartGo != null) Destroy(dartGo, 0.25f);
        }

        private IEnumerator CoAutocannonShot(Vector3 localMuzzle, Vector3 worldDir, float tracerLen, float duration)
        {
            Vector3 worldPos = transform.TransformPoint(localMuzzle);

            SpawnTurbulentBurst("Autocannon_Flash", worldPos + worldDir * 0.12f, worldDir, 7, 0.18f, 0.45f, 3f, 8f, 0.06f, 0.12f, _fireCloudMat, 22f);
            SpawnTurbulentBurst("Autocannon_Smoke", worldPos + worldDir * 0.20f, worldDir, 5, 0.24f, 0.58f, 1.2f, 3.0f, 0.25f, 0.50f, _smokeCloudMat, 28f);
            SpawnSlagSparks(worldPos, worldDir, 10, 18f);

            // 发射实体粗壮 30mm 发光炮弹 + 短促锥形尾迹，避免连续长细线
            var shellGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(shellGo.GetComponent<Collider>());
            shellGo.name = "Autocannon_30mmShell";
            shellGo.transform.position = worldPos + worldDir * 0.25f;
            shellGo.transform.rotation = Quaternion.LookRotation(worldDir) * Quaternion.Euler(90f, 0f, 0f);
            shellGo.transform.localScale = new Vector3(0.04f, 0.16f, 0.04f);
            shellGo.GetComponent<MeshRenderer>().sharedMaterial = _sparkMat;

            var trail = shellGo.AddComponent<TrailRenderer>();
            trail.sharedMaterial = _sparkMat;
            trail.time = 0.04f;
            trail.startWidth = 0.042f;
            trail.endWidth = 0.008f;

            float elapsed = 0f;
            const float flyTime = 0.35f;
            const float shellSpeed = 65f;
            while (elapsed < flyTime)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                if (shellGo != null) shellGo.transform.position += worldDir * (shellSpeed * dt);
                yield return null;
            }
            if (shellGo != null) Destroy(shellGo);
        }

        private IEnumerator CoShoulderMissile(Vector3 localBay)
        {
            Vector3 worldStart = transform.TransformPoint(localBay);

            // 精细尖锥导弹网格 + 十字尾翼
            var missileGo = new GameObject("Eagle_VLS_Missile");
            missileGo.transform.position = worldStart;
            missileGo.transform.rotation = Quaternion.LookRotation(transform.up);
            var mf = missileGo.AddComponent<MeshFilter>();
            mf.sharedMesh = _missileMesh;
            var mr = missileGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _missileBodyMat;

            // 导弹尾焰核心
            var coreGo = new GameObject("Missile_Core");
            coreGo.transform.SetParent(missileGo.transform, false);
            coreGo.transform.localPosition = new Vector3(0f, 0f, -0.62f);
            var corePs = coreGo.AddComponent<ParticleSystem>();
            var cm = corePs.main;
            cm.startLifetime = 0.09f;
            cm.startSpeed = 4.5f;
            cm.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.36f);
            cm.simulationSpace = ParticleSystemSimulationSpace.Local;
            var cs = corePs.shape;
            cs.shapeType = ParticleSystemShapeType.Cone;
            cs.angle = 8f;
            cs.rotation = new Vector3(180f, 0f, 0f);
            coreGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = _fireCloudMat;

            // 滚滚 Al2O3 浓烟柱
            var smokeGo = new GameObject("Missile_Al2O3_Smoke");
            smokeGo.transform.SetParent(missileGo.transform, false);
            smokeGo.transform.localPosition = new Vector3(0f, 0f, -0.68f);
            var smokePs = smokeGo.AddComponent<ParticleSystem>();
            var sm = smokePs.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.8f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.15f);
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            var sem = smokePs.emission;
            sem.rateOverTime = 55f;
            var ssh = smokePs.shape;
            ssh.shapeType = ParticleSystemShapeType.Cone;
            ssh.angle = 18f;
            ssh.rotation = new Vector3(180f, 0f, 0f);
            smokeGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = _smokeCloudMat;

            // 甲板垂发口扩散烟团
            SpawnTurbulentBurst("VLS_DeckBlowback", worldStart + Vector3.up * 0.15f, transform.up, 22, 0.55f, 1.45f, 2.0f, 5.5f, 0.8f, 1.6f, _smokeCloudMat, 65f);

            Vector3 velocity = transform.up * missileClimbSpeed + transform.forward * 2.5f;
            float elapsed = 0f;
            while (elapsed < missileLifetime)
            {
                float dt = Time.deltaTime;
                elapsed += dt;

                Vector3 desiredDir = elapsed < 0.35f
                    ? (transform.up * 0.88f + transform.forward * 0.12f).normalized
                    : (transform.forward * 0.96f + transform.up * 0.04f).normalized;

                float targetSpeed = elapsed < 0.35f ? missileClimbSpeed : missileCruiseSpeed;
                velocity = Vector3.Lerp(velocity, desiredDir * targetSpeed, dt * 4.5f);

                missileGo.transform.position += velocity * dt;
                if (velocity.sqrMagnitude > 0.01f)
                {
                    missileGo.transform.rotation = Quaternion.LookRotation(velocity.normalized);
                }
                yield return null;
            }

            smokePs.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            Destroy(missileGo, 1.6f);
        }

        private static void SpawnTurbulentBurst(
            string objName, Vector3 pos, Vector3 dir, int count,
            float sizeMin, float sizeMax, float speedMin, float speedMax,
            float lifeMin, float lifeMax, Material mat, float coneAngle)
        {
            var go = new GameObject(objName);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(dir);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = lifeMax + 0.1f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = coneAngle;
            shape.radius = 0.06f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.35f, 1.0f),
                new Keyframe(1f, 1.35f)));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mat;
            ps.Play();
        }

        private void SpawnSlagSparks(Vector3 worldPos, Vector3 dir, int count, float angle)
        {
            var go = new GameObject("Weapon_SlagSparks");
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.LookRotation(dir);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 0.35f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.30f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(16f, 34f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            main.gravityModifier = 0.35f;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = 0.06f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 4.5f;
            renderer.sharedMaterial = _sparkMat;
            ps.Play();
        }

        private static Texture2D BuildFbmCloudTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float n1 = Mathf.PerlinNoise(nx * 2.2f + 1.7f, ny * 2.2f + 3.1f);
                    float n2 = Mathf.PerlinNoise(nx * 4.8f + 7.3f, ny * 4.8f + 5.9f) * 0.5f;
                    float fbm = (n1 + n2) / 1.5f;
                    float alpha = Mathf.Clamp01((1f - r) * (0.45f + 0.95f * fbm));
                    alpha = Mathf.Pow(alpha, 1.35f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Mesh BuildMissileMesh()
        {
            var mesh = new Mesh { name = "VLS_TacticalMissile" };
            var verts = new List<Vector3>();
            var tris = new List<int>();
            const int segs = 12;

            // 沿 +Z 轴构建：尾端 z=-0.55，弹身半径 0.07，弹头尖端 z=+0.72
            float[] zSteps = { -0.55f, -0.50f, 0.35f, 0.55f, 0.72f };
            float[] rSteps = { 0.045f, 0.072f, 0.072f, 0.042f, 0.004f };

            for (int ri = 0; ri < zSteps.Length; ri++)
            {
                for (int s = 0; s <= segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(a) * rSteps[ri], Mathf.Sin(a) * rSteps[ri], zSteps[ri]));
                }
            }
            for (int ri = 0; ri < zSteps.Length - 1; ri++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int a = ri * (segs + 1) + s;
                    int b = a + segs + 1;
                    tris.Add(a); tris.Add(a + 1); tris.Add(b);
                    tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
                }
            }

            // 4 片十字尾翼
            for (int f = 0; f < 4; f++)
            {
                float ang = f * Mathf.PI * 0.5f;
                Vector3 radial = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
                Vector3 side = new Vector3(-radial.y, radial.x, 0f) * 0.008f;
                int baseIdx = verts.Count;
                verts.Add(radial * 0.07f + new Vector3(0f, 0f, -0.25f) - side);
                verts.Add(radial * 0.16f + new Vector3(0f, 0f, -0.48f) - side);
                verts.Add(radial * 0.16f + new Vector3(0f, 0f, -0.53f) + side);
                verts.Add(radial * 0.07f + new Vector3(0f, 0f, -0.53f) + side);
                tris.Add(baseIdx); tris.Add(baseIdx + 1); tris.Add(baseIdx + 2);
                tris.Add(baseIdx); tris.Add(baseIdx + 2); tris.Add(baseIdx + 3);
                tris.Add(baseIdx); tris.Add(baseIdx + 2); tris.Add(baseIdx + 1);
                tris.Add(baseIdx); tris.Add(baseIdx + 3); tris.Add(baseIdx + 2);
            }

            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Material CreateParticleMat(Color tint, Texture2D tex, bool additive)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Sprites/Default");

            var mat = new Material(shader);
            if (tex != null)
            {
                mat.mainTexture = tex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            return mat;
        }

        private static Material CreateOpaqueMetalMat(Color col)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.45f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.55f);
            return mat;
        }
    }
}
