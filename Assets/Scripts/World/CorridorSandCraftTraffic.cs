using System;
using System.Collections.Generic;
using UnityEngine;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 雾峰 3D 走廊高空沙艇（1 代轻型「沙梭」与 3 代「沙鲸」重型原型「沙舰」）动态编队（新海诚 AnimeStation 着色）：
    /// 1) 依据 SandRivalManager.GetPenetration("wufeng") 动态决定高空巡航数量、涂装（民用银红 / 0309 工业灰 / 军绿巡逻）与低空掠过高度；
    ///    注意：0721 钴蓝涂装为主角专属座驾，高空 NPC 编队绝不刷出 0721 涂装；
    /// 2) 沿 RailwayCorridorAlignment 8 km 山谷走廊平滑巡航，转弯自然压坡度（Banking）并附带尾流云带；
    /// 3) 黄昏与夜间随 CorridorAtmosphereController.NightLampFactor 自动点亮探照灯、舷窗、引擎尾焰与红绿翼尖航行灯；
    /// 4) 移动端（Application.isMobilePlatform）自动封顶同屏最多 3 架以保帧率。
    /// </summary>
    public sealed class CorridorSandCraftTraffic : MonoBehaviour
    {
        enum Livery { CivilSilverRed, SlateGrey0309, OlivePatrol, CruiserSteel }

        sealed class CraftAgent
        {
            public GameObject Root;
            public bool IsCruiser;
            public double StationS;
            public int Direction;
            public float SpeedMps;
            public float LateralOffset;
            public float BaseAltitude;
            public float BobPhase;
            public Vector3 PrevForward;
            public float CurrentBank;
            public readonly List<Material> EmissiveMats = new();
            public readonly List<Color> BaseEmissions = new();
        }

        readonly List<CraftAgent> agents = new();
        RailwayCorridorAlignment alignment;
        CorridorAtmosphereController atmosphere;
        GameObject chollimaPrefab;
        GameObject swallowPrefab;
        GameObject falconPrefab;
        GameObject cruiserPrefab;
        Texture2D falconLiveryTex;
        Shader animeShader;
        Shader fallbackLit;
        int lastTier = -1;
        float nextPenetrationCheck;

        static readonly Color ColCivilSilver = new Color(0.76f, 0.79f, 0.83f, 1f);
        static readonly Color ColSlateGrey = new Color(0.36f, 0.40f, 0.45f, 1f);
        static readonly Color ColOlivePatrol = new Color(0.22f, 0.31f, 0.22f, 1f);
        static readonly Color ColCruiserSteel = new Color(0.31f, 0.37f, 0.44f, 1f);

        void Start()
        {
            alignment = FindAnyObjectByType<RailwayCorridorAlignment>();
            if (alignment != null) alignment.EnsureBuilt();
            atmosphere = CorridorAtmosphereController.Current ?? FindAnyObjectByType<CorridorAtmosphereController>();
            chollimaPrefab = Resources.Load<GameObject>("Models/World/WF_SandCraft_Chollima");
            swallowPrefab = Resources.Load<GameObject>("Models/World/WF_SandShuttle_Swallow");
            falconPrefab = Resources.Load<GameObject>("Models/World/WF_SandShuttle_Falcon");
            falconLiveryTex = Resources.Load<Texture2D>("Models/World/Textures/Falcon/Falcon_Body_Livery_Albedo");
            cruiserPrefab = Resources.Load<GameObject>("Models/World/WF_SandAirship_Cruiser");
            animeShader = Resources.Load<Shader>("Shaders/AnimeStation");
            fallbackLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            RefreshFleetByPenetration(force: true);
        }

        void OnDestroy() => ClearFleet();

        void Update()
        {
            if (alignment == null) return;
            if (atmosphere == null)
                atmosphere = CorridorAtmosphereController.Current ?? FindAnyObjectByType<CorridorAtmosphereController>();

            if (Time.unscaledTime >= nextPenetrationCheck)
            {
                nextPenetrationCheck = Time.unscaledTime + 2.5f;
                RefreshFleetByPenetration(force: false);
            }

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float lamp = atmosphere != null ? atmosphere.NightLampFactor : 0f;
            float strobe = Mathf.Sin(Time.unscaledTime * 5.2f) > 0.65f ? 1.6f : 0.75f;
            double sMin = Math.Max(alignment.RangeStart, 200.0);
            double sMax = Math.Min(alignment.RangeEnd, 7800.0);

            for (int i = 0; i < agents.Count; i++)
            {
                var a = agents[i];
                if (a.Root == null) continue;

                a.StationS += a.Direction * a.SpeedMps * dt;
                if (a.StationS > sMax) { a.StationS = sMax; a.Direction = -1; }
                else if (a.StationS < sMin) { a.StationS = sMin; a.Direction = 1; }

                var smp = alignment.SampleAt(a.StationS);
                Vector3 fwd = smp.Forward * a.Direction;
                if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
                fwd.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                float bob = Mathf.Sin(Time.unscaledTime * (a.IsCruiser ? 0.35f : 0.75f) + a.BobPhase) * (a.IsCruiser ? 1.2f : 0.7f);
                Vector3 pos = smp.Position + right * a.LateralOffset + Vector3.up * (a.BaseAltitude + bob);
                a.Root.transform.position = pos;

                float turnSign = Vector3.Dot(Vector3.Cross(a.PrevForward, fwd), Vector3.up);
                float targetBank = Mathf.Clamp(-turnSign * (a.IsCruiser ? 160f : 320f), -18f, 18f);
                a.CurrentBank = Mathf.Lerp(a.CurrentBank, targetBank, dt * 2.5f);
                a.PrevForward = fwd;

                Quaternion look = Quaternion.LookRotation(fwd, Vector3.up);
                a.Root.transform.rotation = look * Quaternion.Euler(0f, 0f, a.CurrentBank);

                float nightBoost = Mathf.Lerp(1.0f, 2.8f, lamp);
                for (int m = 0; m < a.EmissiveMats.Count; m++)
                {
                    var mat = a.EmissiveMats[m];
                    if (mat == null) continue;
                    Color baseEm = a.BaseEmissions[m];
                    float mul = (mat.name.Contains("glow_nav") || mat.name.Contains("glow_police")) ? nightBoost * strobe : nightBoost;
                    mat.SetColor("_EmissionColor", baseEm * mul);
                }
            }
        }

        void RefreshFleetByPenetration(bool force)
        {
            if (alignment == null) return;
            float pen = SandRivalManager.GetPenetration("wufeng");
            int tier = pen >= 0.65f ? 2 : (pen >= 0.30f ? 1 : 0); // GetPenetration 返回 0–1 的小数
            if (!force && tier == lastTier) return;
            lastTier = tier;

            ClearFleet();
            if (chollimaPrefab == null && swallowPrefab == null && falconPrefab == null && cruiserPrefab == null) return;

            int maxCraft = Application.isMobilePlatform ? 3 : 6;
            var specs = new List<(bool cruiser, Livery livery, double startS, int dir, float speed, float lat, float alt)>();

            if (tier == 0)
            {
                specs.Add((true, Livery.CruiserSteel, 4200.0, -1, 14f, 260f, 210f));
                specs.Add((false, Livery.CivilSilverRed, 1800.0, 1, 24f, -150f, 125f));
            }
            else if (tier == 1)
            {
                specs.Add((true, Livery.CruiserSteel, 4800.0, -1, 15f, 220f, 185f));
                specs.Add((false, Livery.CivilSilverRed, 1400.0, 1, 26f, -135f, 110f));
                specs.Add((false, Livery.SlateGrey0309, 6100.0, -1, 28f, 165f, 130f));
            }
            else
            {
                specs.Add((true, Livery.CruiserSteel, 2400.0, 1, 16f, 210f, 165f));
                specs.Add((false, Livery.SlateGrey0309, 1200.0, 1, 30f, -120f, 92f));
                specs.Add((false, Livery.OlivePatrol, 5200.0, -1, 29f, 140f, 102f));
                specs.Add((true, Livery.CruiserSteel, 6600.0, -1, 15f, -245f, 195f));
                specs.Add((false, Livery.CivilSilverRed, 3600.0, 1, 27f, 185f, 118f));
                specs.Add((false, Livery.OlivePatrol, 7100.0, -1, 31f, -170f, 96f));
            }

            int count = Mathf.Min(maxCraft, specs.Count);
            for (int i = 0; i < count; i++)
            {
                var sp = specs[i];
                SpawnCraft(i, sp.cruiser, sp.livery, sp.startS, sp.dir, sp.speed, sp.lat, sp.alt);
            }
        }

        void SpawnCraft(int index, bool isCruiser, Livery livery, double startS, int dir, float speed, float lat, float alt)
        {
            bool useFalcon = !isCruiser && livery == Livery.OlivePatrol && falconPrefab != null;
            bool useSwallow = !isCruiser && livery != Livery.OlivePatrol && swallowPrefab != null;
            GameObject prefab = isCruiser ? cruiserPrefab : (useFalcon ? falconPrefab : (useSwallow ? swallowPrefab : chollimaPrefab));
            if (prefab == null) return;

            var root = Instantiate(prefab, transform);
            root.name = isCruiser ? $"WF_Cruiser_{index}" : (useFalcon ? $"WF_Falcon_{index}" : (useSwallow ? $"WF_Swallow_{livery}_{index}" : $"WF_Chollima_{livery}_{index}"));

            var agent = new CraftAgent
            {
                Root = root,
                IsCruiser = isCruiser,
                StationS = startS,
                Direction = dir,
                SpeedMps = speed,
                LateralOffset = lat,
                BaseAltitude = alt,
                BobPhase = index * 1.37f,
                PrevForward = Vector3.forward,
            };

            ApplyShinkaiMaterials(root, livery, agent);
            AttachContrail(root, isCruiser);
            agents.Add(agent);
        }

        void ApplyShinkaiMaterials(GameObject root, Livery livery, CraftAgent agent)
        {
            Shader sh = animeShader != null ? animeShader : fallbackLit;
            if (sh == null) return;

            Color hullColor = livery switch
            {
                Livery.CivilSilverRed => ColCivilSilver,
                Livery.OlivePatrol => ColOlivePatrol,
                Livery.CruiserSteel => ColCruiserSteel,
                _ => ColSlateGrey,
            };

            var cache = new Dictionary<string, Material>();
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                var rend = renderers[r];
                var shared = rend.sharedMaterials;
                var next = new Material[shared.Length];
                for (int i = 0; i < shared.Length; i++)
                {
                    string matName = shared[i] != null ? shared[i].name : "hull_primary";
                    string key = StripInstance(matName);
                    if (!cache.TryGetValue(key, out Material m))
                    {
                        m = BuildShinkaiMaterial(sh, key, hullColor, livery, agent);
                        cache[key] = m;
                    }
                    next[i] = m;
                }
                rend.sharedMaterials = next;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        static string StripInstance(string name)
        {
            int idx = name.IndexOf(" (Instance)", StringComparison.Ordinal);
            return idx >= 0 ? name.Substring(0, idx) : name;
        }

        Material BuildShinkaiMaterial(Shader sh, string key, Color hullColor, Livery livery, CraftAgent agent)
        {
            var m = new Material(sh) { name = key };
            if (m.HasProperty("_WorldTone")) m.SetFloat("_WorldTone", 1f);
            if (m.HasProperty("_AnimeSoft")) m.SetFloat("_AnimeSoft", 0.25f);

            Color baseCol = hullColor;
            float smooth = 0.45f;
            float metal = 0.25f;
            Color emCol = Color.black;
            bool isEmissive = false;

            if (key.Contains("trim_gold"))
            {
                baseCol = livery == Livery.CivilSilverRed
                    ? new Color(0.78f, 0.16f, 0.14f, 1f)
                    : new Color(0.90f, 0.72f, 0.24f, 1f);
                smooth = 0.62f; metal = 0.45f;
            }
            else if (key.Contains("hull_falcon_livery"))
            {
                baseCol = Color.white;
                smooth = 0.56f; metal = 0.22f;
                if (falconLiveryTex != null)
                {
                    if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", falconLiveryTex);
                    if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", falconLiveryTex);
                }
            }
            else if (key.Contains("hull_police_blue"))
            {
                baseCol = new Color(0.05f, 0.10f, 0.22f, 1f);
                smooth = 0.48f; metal = 0.34f;
            }
            else if (key.Contains("trim_white"))
            {
                baseCol = new Color(0.91f, 0.92f, 0.94f, 1f);
                smooth = 0.48f; metal = 0.15f;
            }
            else if (key.Contains("trim_red"))
            {
                baseCol = new Color(0.76f, 0.14f, 0.12f, 1f);
                smooth = 0.40f; metal = 0.12f;
            }
            else if (key.Contains("dark_metal"))
            {
                baseCol = new Color(0.14f, 0.16f, 0.19f, 1f);
                smooth = 0.42f; metal = 0.45f;
            }
            else if (key.Contains("statue_bronze"))
            {
                baseCol = new Color(0.54f, 0.40f, 0.16f, 1f);
                smooth = 0.46f; metal = 0.72f;
            }
            else if (key.Contains("hull_interior"))
            {
                baseCol = new Color(0.24f, 0.26f, 0.23f, 1f);
                smooth = 0.28f; metal = 0.08f;
            }
            else if (key.Contains("wood_warm"))
            {
                baseCol = new Color(0.46f, 0.28f, 0.14f, 1f);
                smooth = 0.36f; metal = 0.04f;
            }
            else if (key.Contains("seat_olive"))
            {
                baseCol = new Color(0.28f, 0.36f, 0.22f, 1f);
                smooth = 0.22f; metal = 0.02f;
            }
            else if (key.Contains("fabric_warm"))
            {
                baseCol = new Color(0.78f, 0.68f, 0.60f, 1f);
                smooth = 0.18f; metal = 0.0f;
            }
            else if (key.Contains("steel_bright"))
            {
                baseCol = new Color(0.62f, 0.66f, 0.72f, 1f);
                smooth = 0.70f; metal = 0.70f;
            }
            else if (key.Contains("copper_pipe"))
            {
                baseCol = new Color(0.72f, 0.44f, 0.26f, 1f);
                smooth = 0.68f; metal = 0.85f;
            }
            else if (key.Contains("rubber_seal") || key.Contains("dash_leather"))
            {
                baseCol = new Color(0.08f, 0.08f, 0.09f, 1f);
                smooth = 0.14f; metal = 0.0f;
            }
            else if (key.Contains("dash_olive"))
            {
                baseCol = new Color(0.14f, 0.16f, 0.14f, 1f);
                smooth = 0.30f; metal = 0.28f;
            }
            else if (key.Contains("paint_red_metal"))
            {
                baseCol = new Color(0.68f, 0.12f, 0.10f, 1f);
                smooth = 0.48f; metal = 0.15f;
            }
            else if (key.Contains("guard_yellow"))
            {
                baseCol = new Color(0.84f, 0.66f, 0.14f, 1f);
                smooth = 0.35f; metal = 0.08f;
            }
            else if (key.Contains("Mat_Screen") || key.Contains("Mat_Dial") || key.Contains("Mat_Cabin"))
            {
                baseCol = new Color(0.10f, 0.14f, 0.18f, 1f);
                smooth = 0.55f; metal = 0.05f;
            }
            else if (key.Contains("cabin_plaid"))
            {
                baseCol = new Color(0.74f, 0.56f, 0.52f, 1f);
                smooth = 0.14f; metal = 0.0f;
            }
            else if (key.Contains("bottle_green"))
            {
                baseCol = new Color(0.08f, 0.34f, 0.14f, 1f);
                smooth = 0.78f; metal = 0.05f;
            }
            else if (key.Contains("luggage_"))
            {
                baseCol = key.Contains("red") ? new Color(0.62f, 0.14f, 0.18f, 1f) : new Color(0.12f, 0.18f, 0.36f, 1f);
                smooth = 0.38f; metal = 0.05f;
            }
            else if (key.Contains("glass_canopy"))
            {
                baseCol = new Color(0.12f, 0.24f, 0.38f, 1f);
                smooth = 0.90f; metal = 0.20f;
                if (m.HasProperty("_AnimeGlass")) m.SetFloat("_AnimeGlass", 1f);
            }
            else if (key.Contains("glow_screen_cyan"))
            {
                baseCol = new Color(0.12f, 0.62f, 0.88f, 1f);
                emCol = new Color(0.14f, 0.68f, 0.96f, 1f) * 1.6f;
                isEmissive = true;
            }
            else if (key.Contains("glow_cabin_warm"))
            {
                baseCol = new Color(1.0f, 0.84f, 0.56f, 1f);
                emCol = new Color(1.0f, 0.82f, 0.52f, 1f) * 1.8f;
                isEmissive = true;
            }
            else if (key.Contains("glow_police_red"))
            {
                baseCol = new Color(1.0f, 0.14f, 0.12f, 1f);
                emCol = new Color(1.0f, 0.12f, 0.10f, 1f) * 2.8f;
                isEmissive = true;
            }
            else if (key.Contains("glow_police_blue"))
            {
                baseCol = new Color(0.14f, 0.48f, 1.0f, 1f);
                emCol = new Color(0.12f, 0.45f, 1.0f, 1f) * 2.8f;
                isEmissive = true;
            }
            else if (key.Contains("glow_headlight"))
            {
                baseCol = new Color(1.0f, 0.95f, 0.80f, 1f);
                emCol = new Color(1.0f, 0.92f, 0.70f, 1f) * 2.2f;
                isEmissive = true;
            }
            else if (key.Contains("glow_amber"))
            {
                baseCol = new Color(1.0f, 0.62f, 0.16f, 1f);
                emCol = new Color(1.0f, 0.56f, 0.12f, 1f) * 2.0f;
                isEmissive = true;
            }
            else if (key.Contains("glow_sand_amber"))
            {
                baseCol = new Color(1.0f, 0.68f, 0.18f, 1f);
                emCol = new Color(1.0f, 0.62f, 0.14f, 1f) * 2.4f;
                isEmissive = true;
            }
            else if (key.Contains("glow_thruster"))
            {
                baseCol = new Color(0.40f, 0.86f, 1.0f, 1f);
                emCol = new Color(0.32f, 0.82f, 1.0f, 1f) * 2.6f;
                isEmissive = true;
            }
            else if (key.Contains("glow_nav_red") || key.Contains("glow_red"))
            {
                baseCol = new Color(1.0f, 0.18f, 0.14f, 1f);
                emCol = new Color(1.0f, 0.16f, 0.10f, 1f) * 2.4f;
                isEmissive = true;
            }
            else if (key.Contains("glow_radar_strobe"))
            {
                baseCol = new Color(1.0f, 0.42f, 0.16f, 1f);
                emCol = new Color(1.0f, 0.36f, 0.12f, 1f) * 2.6f;
                isEmissive = true;
            }
            else if (key.Contains("glow_nav_green") || key.Contains("glow_green"))
            {
                baseCol = new Color(0.18f, 0.96f, 0.40f, 1f);
                emCol = new Color(0.15f, 1.0f, 0.36f, 1f) * 2.4f;
                isEmissive = true;
            }

            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
            if (m.HasProperty("_Color")) m.SetColor("_Color", baseCol);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (isEmissive && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emCol);
                agent.EmissiveMats.Add(m);
                agent.BaseEmissions.Add(emCol);
            }
            return m;
        }

        void AttachContrail(GameObject root, bool isCruiser)
        {
            var tail = new GameObject("ContrailAnchor");
            tail.transform.SetParent(root.transform, false);
            tail.transform.localPosition = new Vector3(0f, isCruiser ? 0.5f : 1.4f, isCruiser ? -20.5f : -5.2f);
            var tr = tail.AddComponent<TrailRenderer>();
            tr.time = isCruiser ? 4.2f : 2.6f;
            tr.startWidth = isCruiser ? 2.4f : 0.85f;
            tr.endWidth = 0.08f;
            tr.minVertexDistance = 2.0f;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            var trailShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (trailShader != null)
            {
                var tm = new Material(trailShader);
                tm.color = new Color(0.95f, 0.97f, 1.0f, 0.32f);
                tr.sharedMaterial = tm;
            }
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.96f, 0.98f, 1f), 0f), new GradientColorKey(new Color(0.88f, 0.94f, 1f), 1f) },
                new[] { new GradientAlphaKey(0.32f, 0f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = grad;
        }

        void ClearFleet()
        {
            for (int i = 0; i < agents.Count; i++)
            {
                if (agents[i].Root != null) Destroy(agents[i].Root);
            }
            agents.Clear();
        }
    }
}
