using UnityEngine;
using RailwayRenaissance.Cab;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 步行踩积水实时水波/水花/湿靴印 + 踩积雪足迹/雪粉 + 列车轮轨雪槽联动组件。
    /// 直接读取 CorridorProtagonist 真实脚骨、五鼠坐标与列车里程，无静态预制。
    /// </summary>
    public sealed class CorridorFootstepFluidFX : MonoBehaviour
    {
        public static CorridorFootstepFluidFX Current { get; private set; }

        WufengCorridorTrainBridge bridge;
        ParticleSystem splashPs, snowPuffPs;
        Material fxMat;
        Texture2D dotTex;

        Vector3 lastLeftPos, lastRightPos, lastMousePos;
        float leftCooldown, rightCooldown, mouseCooldown;
        float bootWetness;
        float lastTrainSnowS = -9999f;

        public float CurrentFootWaterDepthM { get; private set; }

        public static CorridorFootstepFluidFX EnsureInScene()
        {
            if (Current != null) return Current;
            var host = CorridorWeatherController.EnsureInScene();
            return host.GetComponent<CorridorFootstepFluidFX>() ?? host.gameObject.AddComponent<CorridorFootstepFluidFX>();
        }

        void OnEnable()
        {
            Current = this;
            if (Application.isPlaying) SetupParticles();
        }

        void OnDisable()
        {
            if (Current == this) Current = null;
            if (fxMat != null) Destroy(fxMat);
            if (dotTex != null) Destroy(dotTex);
        }

        void SetupParticles()
        {
            if (splashPs != null) return;
            dotTex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(7.5f, 7.5f)) / 7.5f;
                dotTex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, Mathf.Clamp01(d))));
            }
            dotTex.Apply();

            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            fxMat = new Material(s) { name = "WF_FootFluidMat", mainTexture = dotTex };
            fxMat.SetColor("_BaseColor", new Color(0.88f, 0.94f, 1.0f, 0.72f));
            if (fxMat.HasProperty("_Surface")) fxMat.SetFloat("_Surface", 1f);
            fxMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            fxMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            fxMat.SetInt("_ZWrite", 0);
            fxMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            fxMat.renderQueue = 3001;

            splashPs = MakeBurstPS("FootSplash", 280, 0.42f, 0.06f, 0.16f, 5.2f);
            snowPuffPs = MakeBurstPS("FootSnowPuff", 180, 0.55f, 0.08f, 0.22f, 1.1f);
        }

        ParticleSystem MakeBurstPS(string goName, int maxP, float life, float minS, float maxS, float gravity)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var m = ps.main;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.loop = false;
            m.playOnAwake = false;
            m.maxParticles = maxP;
            m.startLifetime = life;
            m.startSize = new ParticleSystem.MinMaxCurve(minS, maxS);
            m.gravityModifier = gravity;
            var em = ps.emission;
            em.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = fxMat;
            return ps;
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            if (bridge == null) bridge = FindAnyObjectByType<WufengCorridorTrainBridge>();
            if (bridge == null) return;

            float dt = Time.deltaTime;
            leftCooldown = Mathf.Max(0f, leftCooldown - dt);
            rightCooldown = Mathf.Max(0f, rightCooldown - dt);
            mouseCooldown = Mathf.Max(0f, mouseCooldown - dt);
            bootWetness = Mathf.Max(0f, bootWetness - dt * 0.12f);

            UpdateTrainSnowTrough();

            if (!bridge.IsWorldWalking)
            {
                CurrentFootWaterDepthM = 0f;
                return;
            }

            if (bridge.IsMouseScale)
            {
                Transform mt = bridge.MouseAvatarTransform != null ? bridge.MouseAvatarTransform : bridge.transform;
                Vector3 pos = mt.position;
                float moved = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(lastMousePos.x, lastMousePos.z));
                if (moved > 0.11f && mouseCooldown <= 0f)
                {
                    Vector3 fwd = (pos - lastMousePos); fwd.y = 0f;
                    HandleStep(pos, fwd.sqrMagnitude > 1e-4f ? fwd.normalized : mt.forward, moved / Mathf.Max(dt, 0.02f), isMouse: true);
                    lastMousePos = pos;
                    mouseCooldown = 0.09f;
                }
                else if (lastMousePos == Vector3.zero)
                {
                    lastMousePos = pos;
                }
                return;
            }

            var prot = bridge.WalkingProtagonist;
            if (prot == null) return;

            Vector3 lPos = prot.LeftFoot != null ? prot.LeftFoot.position : prot.transform.position - prot.transform.right * 0.14f;
            Vector3 rPos = prot.RightFoot != null ? prot.RightFoot.position : prot.transform.position + prot.transform.right * 0.14f;
            Vector3 actorFwd = prot.transform.forward;

            if (lastLeftPos == Vector3.zero) lastLeftPos = lPos;
            if (lastRightPos == Vector3.zero) lastRightPos = rPos;

            float lMove = Vector2.Distance(new Vector2(lPos.x, lPos.z), new Vector2(lastLeftPos.x, lastLeftPos.z));
            float rMove = Vector2.Distance(new Vector2(rPos.x, rPos.z), new Vector2(lastRightPos.x, lastRightPos.z));

            if (lMove > 0.24f && leftCooldown <= 0f)
            {
                HandleStep(lPos, actorFwd, lMove / Mathf.Max(dt, 0.02f), isMouse: false);
                lastLeftPos = lPos;
                leftCooldown = 0.18f;
            }
            if (rMove > 0.24f && rightCooldown <= 0f)
            {
                HandleStep(rPos, actorFwd, rMove / Mathf.Max(dt, 0.02f), isMouse: false);
                lastRightPos = rPos;
                rightCooldown = 0.18f;
            }
        }

        void HandleStep(Vector3 pos, Vector3 fwd, float speedMps, bool isMouse)
        {
            float waterDepth = 0f;
            if (CorridorSurfaceWaterSim.Current != null
                && CorridorSurfaceWaterSim.Current.TrySampleWater(pos, out float d, out _, out _))
            {
                waterDepth = d;
            }
            CurrentFootWaterDepthM = waterDepth;

            bool inWater = waterDepth > 0.004f;
            bool inSnow = !inWater && CorridorWeatherState.SnowAccumulation > 0.08f && !CorridorWeatherState.CharacterUnderCover;

            if (inWater)
            {
                bootWetness = 1f;
                float radius = isMouse ? 0.22f : 0.42f;
                float strength = Mathf.Clamp(0.25f + speedMps * 0.16f + waterDepth * 12f, 0.25f, 1.8f);
                CorridorSurfaceWaterSim.Current?.InjectImpulse(pos, radius, strength);
                EmitSplash(pos, fwd, speedMps, waterDepth, isMouse);
                CorridorWeatherAudio.Current?.PlayFootstepFluid(water: true, snow: false, speedMps);
            }
            else if (inSnow)
            {
                float hw = isMouse ? 0.08f : 0.13f;
                float hl = isMouse ? 0.10f : 0.22f;
                float depth01 = Mathf.Clamp01(0.48f + speedMps * 0.09f) * Mathf.Clamp01(CorridorWeatherState.SnowAccumulation * 1.4f);
                CorridorSnowTrailSim.Current?.StampFootprint(pos, fwd, hw, hl, depth01, isSnow: true, wetBoot01: 0f);
                if (speedMps > 2.2f) EmitSnowPuff(pos, speedMps);
                CorridorWeatherAudio.Current?.PlayFootstepFluid(water: false, snow: true, speedMps);
            }
            else if (bootWetness > 0.05f)
            {
                float hw = isMouse ? 0.07f : 0.12f;
                float hl = isMouse ? 0.09f : 0.20f;
                CorridorSnowTrailSim.Current?.StampFootprint(pos, fwd, hw, hl, 0f, isSnow: false, wetBoot01: bootWetness);
            }
        }

        void UpdateTrainSnowTrough()
        {
            if (CorridorWeatherState.SnowAccumulation < 0.06f) return;
            var driver = FindAnyObjectByType<CabSimulationDriver>();
            var align = FindAnyObjectByType<RailwayCorridorAlignment>();
            if (driver == null || driver.Model == null || align == null) return;
            float s = (float)driver.Model.State.PositionM;
            if (Mathf.Abs(s - lastTrainSnowS) < 0.55f) return;
            lastTrainSnowS = s;
            var sample = align.SampleAt(s);
            CorridorSnowTrailSim.Current?.StampRailTrough(sample.Position, sample.Forward);
        }

        public void PlayMessageSplashForTest(Vector3 pos)
        {
            EmitSplash(pos, Vector3.forward, 3.2f, 0.06f, isMouse: false);
        }

        void EmitSplash(Vector3 pos, Vector3 fwd, float speed, float depth, bool isMouse)
        {
            if (splashPs == null) return;
            int count = Mathf.Clamp(Mathf.RoundToInt((isMouse ? 4 : 9) + speed * 2.5f + depth * 120f), 4, 24);
            for (int i = 0; i < count; i++)
            {
                Vector3 rnd = Random.insideUnitSphere;
                rnd.y = Mathf.Abs(rnd.y) + 0.65f;
                Vector3 vel = (rnd * 1.4f + fwd * Mathf.Min(speed * 0.35f, 1.5f)) * (isMouse ? 0.55f : 1.0f);
                splashPs.Emit(new ParticleSystem.EmitParams
                {
                    position = pos + new Vector3(Random.Range(-0.12f, 0.12f), 0.03f, Random.Range(-0.12f, 0.12f)),
                    velocity = vel
                }, 1);
            }
        }

        void EmitSnowPuff(Vector3 pos, float speed)
        {
            if (snowPuffPs == null) return;
            int count = Mathf.Clamp(Mathf.RoundToInt(speed * 1.8f), 3, 10);
            for (int i = 0; i < count; i++)
            {
                Vector3 vel = new Vector3(Random.Range(-0.7f, 0.7f), Random.Range(0.3f, 0.9f), Random.Range(-0.7f, 0.7f));
                snowPuffPs.Emit(new ParticleSystem.EmitParams { position = pos + Vector3.up * 0.04f, velocity = vel }, 1);
            }
        }
    }
}
