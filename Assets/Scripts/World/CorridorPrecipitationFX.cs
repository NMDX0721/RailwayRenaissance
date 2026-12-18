using UnityEngine;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 相机跟随式实时雨雪粒子系统（无预制体，材质实时生成）：
    /// 雨滴按质量分为 3 层物理群体（大质量重雨滴 / 中等雨滴 / 轻质量细雨滴）+ 远景雨幕，
    /// 各自具备独立的重力加速度、风偏灵敏度与个体湍流偏向，同屏高密度自然交错；
    /// 自动执行轻量上方碰撞体遮蔽与雨伞球冠剔除，确保站房室内、车棚下、车厢内及伞下零穿漏。
    /// </summary>
    public sealed class CorridorPrecipitationFX : MonoBehaviour
    {
        public static CorridorPrecipitationFX Current { get; private set; }

        ParticleSystem rainHeavyPs, rainMedPs, rainFinePs, rainFarPs;
        ParticleSystem snowNearPs, snowFarPs, splashPs, rainMistPs;
        ParticleSystem.Particle[] workParticles = new ParticleSystem.Particle[4096];
        Material rainMat, rainFineMat, snowMat, splashMat, mistMat;
        Texture2D softDotTex, streakTex;
        CorridorTerrainStreamer streamer;
        float nextSplashCheck;

        public static CorridorPrecipitationFX EnsureInScene()
        {
            if (Current != null) return Current;
            var host = CorridorWeatherController.EnsureInScene();
            return host.GetComponent<CorridorPrecipitationFX>() ?? host.gameObject.AddComponent<CorridorPrecipitationFX>();
        }

        void OnEnable()
        {
            Current = this;
            if (Application.isPlaying) BuildSystems();
        }

        void OnDisable()
        {
            if (Current == this) Current = null;
            if (rainMat != null) Destroy(rainMat);
            if (rainFineMat != null) Destroy(rainFineMat);
            if (snowMat != null) Destroy(snowMat);
            if (splashMat != null) Destroy(splashMat);
            if (mistMat != null) Destroy(mistMat);
            if (softDotTex != null) Destroy(softDotTex);
            if (streakTex != null) Destroy(streakTex);
        }

        void BuildSystems()
        {
            if (rainHeavyPs != null) return;
            streamer = FindAnyObjectByType<CorridorTerrainStreamer>();

            softDotTex = MakeSoftDotTex();
            streakTex = MakeStreakTex();
            Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");

            rainMat = new Material(particleShader) { name = "WF_RainMat", mainTexture = streakTex };
            rainMat.SetColor("_BaseColor", new Color(0.90f, 0.97f, 1.00f, 0.46f));
            EnableAlphaBlend(rainMat);

            rainFineMat = new Material(particleShader) { name = "WF_RainFineMat", mainTexture = streakTex };
            rainFineMat.SetColor("_BaseColor", new Color(0.86f, 0.94f, 1.00f, 0.32f));
            EnableAlphaBlend(rainFineMat);

            snowMat = new Material(particleShader) { name = "WF_SnowMat", mainTexture = softDotTex };
            snowMat.SetColor("_BaseColor", new Color(0.97f, 0.99f, 1.0f, 0.92f));
            EnableAlphaBlend(snowMat);

            splashMat = new Material(particleShader) { name = "WF_RainSplashMat", mainTexture = softDotTex };
            splashMat.SetColor("_BaseColor", new Color(0.90f, 0.96f, 1.00f, 0.56f));
            EnableAlphaBlend(splashMat);

            mistMat = new Material(particleShader) { name = "WF_RainMistMat", mainTexture = softDotTex };
            mistMat.SetColor("_BaseColor", new Color(0.76f, 0.88f, 0.98f, 0.09f));
            EnableAlphaBlend(mistMat);
            mistMat.SetFloat("_SoftParticlesEnabled", 1f);
            mistMat.SetFloat("_SoftParticlesNearFadeDistance", 0.0f);
            mistMat.SetFloat("_SoftParticlesFarFadeDistance", 2.0f);
            mistMat.SetVector("_SoftParticleFadeParams", new Vector4(0.0f, 0.5f, 0f, 0f));
            mistMat.EnableKeyword("_SOFTPARTICLES_ON");
            mistMat.SetFloat("_CameraFadingEnabled", 1f);
            mistMat.SetFloat("_CameraNearFadeDistance", 2.5f);
            mistMat.SetFloat("_CameraFarFadeDistance", 6.5f);
            mistMat.SetVector("_CameraFadeParams", new Vector4(2.5f, 0.25f, 0f, 0f));
            mistMat.EnableKeyword("_FADING_ON");

            bool mobile = Application.isMobilePlatform;

            // 1. 大质量重雨滴：极细银丝、高重力、低风偏
            rainHeavyPs = CreateVolumePS("RainHeavy", rainMat, mobile ? 900 : 2800,
                new Vector3(22f, 16f, 22f), 0.008f, 0.013f, 0.72f,
                ParticleSystemRenderMode.Stretch, 0.78f, 12.5f, 15.0f, gravity: 3.0f, noiseStrength: 0.35f, noiseFreq: 0.7f);

            // 2. 中等质量雨滴：极细银丝、中速、中等风偏
            rainMedPs = CreateVolumePS("RainMedium", rainMat, mobile ? 1200 : 3800,
                new Vector3(25f, 16f, 25f), 0.006f, 0.010f, 0.95f,
                ParticleSystemRenderMode.Stretch, 0.65f, 7.8f, 10.5f, gravity: 1.8f, noiseStrength: 0.85f, noiseFreq: 1.1f);

            // 3. 轻质量细雨滴/雾雨：最细针丝、慢速、强风偏与个体湍流
            rainFinePs = CreateVolumePS("RainFine", rainFineMat, mobile ? 1000 : 3400,
                new Vector3(20f, 14f, 20f), 0.0045f, 0.0075f, 1.25f,
                ParticleSystemRenderMode.Stretch, 0.50f, 3.2f, 5.5f, gravity: 0.65f, noiseStrength: 1.55f, noiseFreq: 1.5f);

            // 4. 远景雨幕（拉出纵深感）
            rainFarPs = CreateVolumePS("RainFar", rainFineMat, mobile ? 350 : 950,
                new Vector3(54f, 22f, 54f), 0.018f, 0.028f, 1.35f,
                ParticleSystemRenderMode.Stretch, 0.88f, 11.0f, 13.5f, gravity: 1.5f, noiseStrength: 0.4f, noiseFreq: 0.5f);

            // 5. 贴地/轨面雨雾升腾（《言叶之庭》式地面水汽朦胧感）
            rainMistPs = CreateVolumePS("RainMist", mistMat, mobile ? 80 : 220,
                new Vector3(36f, 1.2f, 36f), 2.2f, 4.4f, 2.8f,
                ParticleSystemRenderMode.Billboard, 0f, 0.25f, 0.65f, gravity: -0.04f, noiseStrength: 0.45f, noiseFreq: 0.35f);

            snowNearPs = CreateVolumePS("SnowNear", snowMat, mobile ? 450 : 1100,
                new Vector3(26f, 15f, 26f), 0.065f, 0.115f, 4.0f,
                ParticleSystemRenderMode.Billboard, 0f, 1.4f, 2.1f, gravity: 0.04f, noiseStrength: 0.65f, noiseFreq: 0.8f);

            snowFarPs = CreateVolumePS("SnowFar", snowMat, mobile ? 240 : 620,
                new Vector3(52f, 20f, 52f), 0.105f, 0.145f, 5.2f,
                ParticleSystemRenderMode.Billboard, 0f, 1.2f, 1.8f, gravity: 0.03f, noiseStrength: 0.5f, noiseFreq: 0.6f);

            var splashGo = new GameObject("RainSplash");
            splashGo.transform.SetParent(transform, false);
            splashPs = splashGo.AddComponent<ParticleSystem>();
            var sm = splashPs.main;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.loop = false;
            sm.playOnAwake = false;
            sm.maxParticles = mobile ? 220 : 640;
            sm.startLifetime = 0.22f;
            sm.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.09f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 1.05f);
            sm.gravityModifier = 0.75f;
            var sem = splashPs.emission;
            sem.enabled = false;
            var sr = splashGo.GetComponent<ParticleSystemRenderer>();
            sr.sharedMaterial = splashMat;
            sr.renderMode = ParticleSystemRenderMode.Billboard;
        }

        static void EnableAlphaBlend(Material m)
        {
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
        }

        ParticleSystem CreateVolumePS(
            string psName, Material mat, int maxCount, Vector3 boxSize,
            float sizeMin, float sizeMax, float life, ParticleSystemRenderMode renderMode,
            float stretchLen, float speedMin, float speedMax, float gravity,
            float noiseStrength, float noiseFreq)
        {
            var go = new GameObject(psName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = maxCount;
            main.startLifetime = life;
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.gravityModifier = gravity;
            main.loop = true;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxSize;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;

            if (noiseStrength > 0.01f)
            {
                var noise = ps.noise;
                noise.enabled = true;
                noise.strength = noiseStrength;
                noise.frequency = noiseFreq;
                noise.octaveCount = 2;
                noise.quality = ParticleSystemNoiseQuality.Low;
            }

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mat;
            renderer.renderMode = renderMode;
            if (renderMode == ParticleSystemRenderMode.Stretch)
            {
                renderer.lengthScale = stretchLen;
                renderer.velocityScale = 0.018f;
            }
            return ps;
        }

        void LateUpdate()
        {
            if (!Application.isPlaying || rainHeavyPs == null) return;
            var cam = Camera.main;
            if (cam == null) return;

            Vector3 camPos = cam.transform.position;
            Vector3 center = camPos + cam.transform.forward * 5.5f + Vector3.up * 8.0f;
            rainHeavyPs.transform.position = center;
            rainMedPs.transform.position = center;
            rainFinePs.transform.position = center - Vector3.up * 0.8f;
            rainFarPs.transform.position = center + Vector3.up * 3.0f;
            snowNearPs.transform.position = center;
            snowFarPs.transform.position = center + Vector3.up * 2.0f;

            float rain = CorridorWeatherState.RainIntensity;
            float snow = CorridorWeatherState.SnowIntensity;
            Vector2 wdir = CorridorWeatherState.WindDirection;
            float wstr = CorridorWeatherState.WindStrength;
            Vector3 baseWind = new Vector3(wdir.x, 0f, wdir.y) * (wstr * 6.2f);

            bool mobile = Application.isMobilePlatform;
            if (rainMistPs != null)
            {
                float mistY = camPos.y - 1.1f;
                Vector3 ahead = camPos + cam.transform.forward * 12f;
                if (streamer != null && streamer.TrySampleHeight(ahead, out float gy)) mistY = gy + 1.05f;
                rainMistPs.transform.position = new Vector3(ahead.x, mistY, ahead.z);
                float mistInt = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.95f, rain));
                UpdateEmitter(rainMistPs, mistInt, mobile ? 20f : 55f, baseWind * 0.25f + Vector3.up * 0.18f);
            }
            // 大雨滴仅在中大雨明显，细雨以轻/中雨滴为主，形成自然质量分布
            float heavyWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.18f, 0.90f, rain));
            UpdateEmitter(rainHeavyPs, rain * heavyWeight, mobile ? 800f : 2400f, baseWind * 0.25f + Vector3.down * 13.5f);
            UpdateEmitter(rainMedPs, rain, mobile ? 1100f : 3400f, baseWind * 0.65f + Vector3.down * 9.0f);
            UpdateEmitter(rainFinePs, rain, mobile ? 950f : 3000f, baseWind * 1.45f + Vector3.down * 4.2f);
            UpdateEmitter(rainFarPs, rain, mobile ? 280f : 760f, baseWind * 0.70f + Vector3.down * 11.5f);

            UpdateEmitter(snowNearPs, snow, mobile ? 160f : 380f, baseWind * 0.45f + Vector3.down * 1.6f);
            UpdateEmitter(snowFarPs, snow, mobile ? 95f : 240f, baseWind * 0.45f + Vector3.down * 1.4f);

            Vector4 umb = CorridorUmbrella.Current != null && CorridorUmbrella.Current.IsOpen
                ? CorridorUmbrella.Current.GetWorldDisc()
                : Vector4.zero;
            float umbTopY = CorridorUmbrella.Current != null ? CorridorUmbrella.Current.CanopyWorldY : 0f;

            if (rain > 0.03f)
            {
                CullOccluded(rainHeavyPs, umb, umbTopY);
                CullOccluded(rainMedPs, umb, umbTopY);
                CullOccluded(rainFinePs, umb, umbTopY);
                CullOccluded(rainFarPs, umb, umbTopY);
                EmitGroundAndUmbrellaSplashes(camPos, rain, umb, umbTopY);
            }
            if (snow > 0.03f)
            {
                CullOccluded(snowNearPs, umb, umbTopY);
                CullOccluded(snowFarPs, umb, umbTopY);
            }
        }

        static void UpdateEmitter(ParticleSystem ps, float intensity, float maxRate, Vector3 velVec)
        {
            var em = ps.emission;
            em.rateOverTime = intensity > 0.02f ? intensity * maxRate : 0f;
            var vel = ps.velocityOverLifetime;
            vel.x = velVec.x;
            vel.y = velVec.y;
            vel.z = velVec.z;
        }

        void CullOccluded(ParticleSystem ps, Vector4 umb, float umbTopY)
        {
            int count = ps.GetParticles(workParticles);
            if (count == 0) return;

            bool checkUmbrella = umb.w > 0.5f;
            bool checkInterior = CorridorWeatherState.CharacterSheltered;
            Vector3 eye = Camera.main != null ? Camera.main.transform.position : Vector3.zero;

            for (int i = 0; i < count; i++)
            {
                Vector3 p = workParticles[i].position;
                if (checkUmbrella)
                {
                    float dx = p.x - umb.x;
                    float dz = p.z - umb.y;
                    if (dx * dx + dz * dz < umb.z * umb.z && p.y <= umbTopY + 0.08f)
                    {
                        workParticles[i].remainingLifetime = 0f;
                        continue;
                    }
                }
                if (checkInterior && (p - eye).sqrMagnitude < 36f)
                {
                    if (Physics.Raycast(p + Vector3.up * 0.2f, Vector3.up, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        workParticles[i].remainingLifetime = 0f;
                }
            }
            ps.SetParticles(workParticles, count);
        }

        void EmitGroundAndUmbrellaSplashes(Vector3 camPos, float rain, Vector4 umb, float umbTopY)
        {
            if (Time.time < nextSplashCheck) return;
            nextSplashCheck = Time.time + 0.025f;
            int count = Mathf.CeilToInt(rain * (Application.isMobilePlatform ? 6 : 16));
            for (int i = 0; i < count; i++)
            {
                Vector2 off = Random.insideUnitCircle * 11f;
                float wx = camPos.x + off.x;
                float wz = camPos.z + off.y;
                float wy = camPos.y - 1.4f;
                if (streamer != null && streamer.TrySampleHeight(new Vector3(wx, 0f, wz), out float ty))
                    wy = ty + 0.02f;

                if (umb.w > 0.5f && Vector2.Distance(new Vector2(wx, wz), new Vector2(umb.x, umb.y)) < umb.z)
                    wy = umbTopY + 0.03f;
                else if (Physics.Raycast(new Vector3(wx, wy + 0.4f, wz), Vector3.up, 14f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    continue;

                var ep = new ParticleSystem.EmitParams
                {
                    position = new Vector3(wx, wy, wz),
                    velocity = new Vector3(Random.Range(-0.45f, 0.45f), Random.Range(0.35f, 1.0f), Random.Range(-0.45f, 0.45f))
                };
                splashPs.Emit(ep, 1);
            }
        }

        static Texture2D MakeSoftDotTex()
        {
            var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 15.5f;
                float a = Mathf.SmoothStep(1f, 0f, Mathf.Clamp01(d));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return tex;
        }

        static Texture2D MakeStreakTex()
        {
            var tex = new Texture2D(16, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
            {
                // 前端微亮尖点、尾部利落收细的动画针状雨丝
                float t = y / 63f;
                float vy = Mathf.SmoothStep(0f, 1f, t / 0.22f) * Mathf.Pow(1f - t, 0.65f) * 1.45f;
                for (int x = 0; x < 16; x++)
                {
                    float vx = 1f - Mathf.Abs(x - 7.5f) / 7.5f;
                    float core = Mathf.Pow(Mathf.Clamp01(vx), 4.2f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(core * vy)));
                }
            }
            tex.Apply();
            return tex;
        }
    }
}
