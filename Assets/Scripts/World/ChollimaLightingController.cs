using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RailwayRenaissance.World
{
    /// <summary>
    /// 0721「千里马」实时灯光与尾部雷达频闪控制器：
    /// 只读复用列车侧原生 RR/LampGlow（Resources/Cab/Lamp_Glow & Lamp_Shaft）构建灯罩光晕与柔和前大灯光束锥，
    /// 驱动前大灯、翼尖流化硅床琥珀光、尾喷口离子光、驾驶室顶棚暖光照明，以及尾部雷达信标的航空双闪脉冲。
    /// </summary>
    public sealed class ChollimaLightingController : MonoBehaviour
    {
        struct HaloEntry
        {
            public Renderer Renderer;
            public MaterialPropertyBlock Block;
            public Color BaseColor;
            public float Size;
        }

        readonly List<HaloEntry> radarHalos = new();
        readonly List<HaloEntry> beaconHalos = new();
        readonly List<HaloEntry> headlightHalos = new();
        readonly List<Renderer> headlightShafts = new();
        readonly List<HaloEntry> sandBedHalos = new();
        readonly List<HaloEntry> domeHalos = new();

        readonly List<Light> headlightSpots = new();
        readonly List<Light> sandBedLights = new();
        readonly List<Light> ionNozzleLights = new();
        readonly List<Light> domeLights = new();
        Light tailRadarLight;
        Light rearBeaconLight;
        Light dashBounceLight;

        Material tailRadarMat;
        Material rearBeaconMat;
        Color tailRadarBaseEm = new Color(1.0f, 0.38f, 0.12f) * 3.0f;
        Color rearBeaconBaseEm = new Color(1.0f, 0.16f, 0.10f) * 2.6f;

        bool initialized;
        MaterialPropertyBlock sharedBlock;

        public void Initialize(Vector3 forwardDir, Material radarMat = null, Material beaconMat = null)
        {
            if (initialized) return;
            initialized = true;
            sharedBlock = new MaterialPropertyBlock();
            tailRadarMat = radarMat;
            rearBeaconMat = beaconMat;

            var haloMat = Resources.Load<Material>("Cab/Lamp_Glow");
            var shaftMat = Resources.Load<Material>("Cab/Lamp_Shaft");
            var quadMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            if (quadMesh == null)
            {
                var tmpQ = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quadMesh = tmpQ.GetComponent<MeshFilter>().sharedMesh;
                DestroyImmediate(tmpQ);
            }
            Mesh coneMesh = BuildConeMesh(16f, 3.6f);

            Vector3 fwd = forwardDir.sqrMagnitude > 0.001f ? forwardDir.normalized : Vector3.forward;

            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Contains("Chollima_TailRadarGlobe"))
                {
                    if (tailRadarMat == null && t.TryGetComponent<Renderer>(out var rr)) tailRadarMat = rr.sharedMaterial;
                    if (haloMat != null && quadMesh != null)
                        radarHalos.Add(CreateHalo(t, "Radar_Halo", quadMesh, haloMat, 0.65f, new Color(1.0f, 0.52f, 0.18f, 1f)));
                    tailRadarLight = CreatePointLight(t, "Radar_PointLight", Vector3.zero, new Color(1.0f, 0.48f, 0.16f), 0f, 5.5f);
                }
                else if (t.name.Contains("Chollima_RearBeacon"))
                {
                    if (rearBeaconMat == null && t.TryGetComponent<Renderer>(out var br)) rearBeaconMat = br.sharedMaterial;
                    if (haloMat != null && quadMesh != null)
                        beaconHalos.Add(CreateHalo(t, "Beacon_Halo", quadMesh, haloMat, 0.45f, new Color(1.0f, 0.22f, 0.14f, 1f)));
                    rearBeaconLight = CreatePointLight(t, "Beacon_PointLight", Vector3.up * 0.06f, new Color(1.0f, 0.18f, 0.12f), 0f, 4.2f);
                }
                else if (t.name.StartsWith("Chollima_HeadlightLensA"))
                {
                    var hlGo = new GameObject($"HeadlightSpot_{t.name}");
                    hlGo.transform.SetParent(transform, false);
                    hlGo.transform.position = t.position + fwd * 0.08f;
                    hlGo.transform.rotation = Quaternion.LookRotation((fwd + Vector3.down * 0.16f).normalized, Vector3.up);

                    var spot = hlGo.AddComponent<Light>();
                    spot.type = LightType.Spot;
                    spot.color = new Color(1.0f, 0.94f, 0.78f);
                    spot.intensity = 90f;
                    spot.range = 60f;
                    spot.spotAngle = 50f;
                    spot.innerSpotAngle = 22f;
                    spot.shadows = LightShadows.None;
                    headlightSpots.Add(spot);

                    if (haloMat != null && quadMesh != null)
                        headlightHalos.Add(CreateHalo(hlGo.transform, "Lamp_Halo", quadMesh, haloMat, 0.34f, new Color(1f, 0.92f, 0.75f, 1f)));
                    if (shaftMat != null && coneMesh != null)
                    {
                        var shGo = new GameObject("Lamp_Shaft");
                        shGo.transform.SetParent(hlGo.transform, false);
                        shGo.transform.localPosition = new Vector3(0f, 0f, 0.12f);
                        shGo.AddComponent<MeshFilter>().sharedMesh = coneMesh;
                        var sr = shGo.AddComponent<MeshRenderer>();
                        sr.sharedMaterial = shaftMat;
                        sr.shadowCastingMode = ShadowCastingMode.Off;
                        sr.receiveShadows = false;
                        headlightShafts.Add(sr);
                    }
                }
                else if (t.name.StartsWith("Chollima_HeadlightLensB"))
                {
                    if (haloMat != null && quadMesh != null)
                        headlightHalos.Add(CreateHalo(t, "Lamp_HaloB", quadMesh, haloMat, 0.28f, new Color(1f, 0.92f, 0.75f, 1f)));
                }
                else if (t.name.StartsWith("Pod_FluidizedSandBed"))
                {
                    Vector3 outward = t.position - transform.position;
                    outward.y = 0f;
                    if (outward.sqrMagnitude > 0.001f) outward.Normalize();
                    var pl = CreatePointLight(transform, $"SandBedLight_{t.name}", transform.InverseTransformPoint(t.position + outward * 0.22f),
                        new Color(1.0f, 0.56f, 0.10f), 1.4f, 2.4f);
                    sandBedLights.Add(pl);
                    if (haloMat != null && quadMesh != null)
                        sandBedHalos.Add(CreateHalo(pl.transform, "SandBed_Halo", quadMesh, haloMat, 0.24f, new Color(1.0f, 0.62f, 0.16f, 1f)));
                }
                else if (t.name.StartsWith("Pod_IonGlow"))
                {
                    var pl = CreatePointLight(transform, $"IonLight_{t.name}", transform.InverseTransformPoint(t.position - fwd * 0.55f),
                        new Color(0.32f, 0.86f, 1.0f), 1.8f, 4.0f);
                    ionNozzleLights.Add(pl);
                }
                else if (t.name.StartsWith("Cab_DomeLightLens"))
                {
                    var pl = CreatePointLight(transform, $"DomeLight_{t.name}", transform.InverseTransformPoint(t.position - Vector3.up * 0.14f),
                        new Color(1.0f, 0.85f, 0.60f), 3.2f, 4.6f);
                    domeLights.Add(pl);
                    if (haloMat != null && quadMesh != null)
                        domeHalos.Add(CreateHalo(t, "Dome_Halo", quadMesh, haloMat, 0.32f, new Color(1.0f, 0.86f, 0.62f, 1f)));
                }
                else if (t.name.Contains("Dash_MapCRTScreen"))
                {
                    dashBounceLight = CreatePointLight(transform, "DashCRT_Bounce", transform.InverseTransformPoint(t.position - fwd * 0.35f),
                        new Color(0.54f, 0.86f, 1.0f), 0.70f, 1.8f);
                }
                else if (t.name.Contains("Cabin_MainCeilingLamp"))
                {
                    var pl = CreatePointLight(transform, "LivingCabin_MainDomeLight", transform.InverseTransformPoint(t.position - Vector3.up * 0.18f),
                        new Color(1.0f, 0.80f, 0.50f), 2.1f, 4.6f);
                    domeLights.Add(pl);
                    if (haloMat != null && quadMesh != null)
                        domeHalos.Add(CreateHalo(t, "CabinDome_Halo", quadMesh, haloMat, 0.34f, new Color(1.0f, 0.84f, 0.56f, 1f)));
                }
                else if (t.name.Contains("Cabin_ReadingLampBulb"))
                {
                    var pl = CreatePointLight(transform, "LivingCabin_ReadingLight", transform.InverseTransformPoint(t.position - Vector3.up * 0.08f),
                        new Color(1.0f, 0.74f, 0.38f), 1.15f, 2.4f);
                    domeLights.Add(pl);
                    if (haloMat != null && quadMesh != null)
                        domeHalos.Add(CreateHalo(t, "ReadingLamp_Halo", quadMesh, haloMat, 0.18f, new Color(1.0f, 0.80f, 0.48f, 1f)));
                }
            }
        }

        void Update()
        {
            if (!initialized) return;
            var atm = CorridorAtmosphereController.Current;
            float night = atm != null ? atm.NightLampFactor : 0.2f;
            ApplyState(night, Time.unscaledTime);
        }

        public void ApplyState(float nightFactor, float timeSeconds)
        {
            float n = Mathf.Clamp01(nightFactor);

            // 1. 尾部雷达航空双闪脉冲（1.4s 周期，两次 0.10s 高亮峰）+ 背脊信标错相红闪
            float phase = Mathf.Repeat(timeSeconds, 1.4f);
            float radarPulse = (phase < 0.10f || (phase >= 0.22f && phase < 0.32f)) ? 1.0f : 0.14f;
            float beaconPulse = (phase >= 0.68f && phase < 0.84f) ? 1.0f : 0.10f;

            if (tailRadarMat != null && tailRadarMat.HasProperty("_EmissionColor"))
                tailRadarMat.SetColor("_EmissionColor", tailRadarBaseEm * Mathf.Lerp(0.4f, 3.6f, radarPulse) * Mathf.Lerp(0.65f, 1.35f, n));
            if (rearBeaconMat != null && rearBeaconMat.HasProperty("_EmissionColor"))
                rearBeaconMat.SetColor("_EmissionColor", rearBeaconBaseEm * Mathf.Lerp(0.3f, 3.2f, beaconPulse) * Mathf.Lerp(0.65f, 1.35f, n));

            if (tailRadarLight != null)
            {
                tailRadarLight.enabled = radarPulse > 0.2f;
                tailRadarLight.intensity = radarPulse * Mathf.Lerp(1.8f, 5.2f, n);
            }
            if (rearBeaconLight != null)
            {
                rearBeaconLight.enabled = beaconPulse > 0.2f;
                rearBeaconLight.intensity = beaconPulse * Mathf.Lerp(1.4f, 4.2f, n);
            }

            UpdateHalos(radarHalos, radarPulse * Mathf.Lerp(0.45f, 1.0f, n));
            UpdateHalos(beaconHalos, beaconPulse * Mathf.Lerp(0.40f, 1.0f, n));

            // 2. 前大灯与柔和体积光束
            foreach (var sp in headlightSpots)
            {
                if (sp == null) continue;
                sp.enabled = n > 0.15f;
                sp.intensity = Mathf.Lerp(0f, 95f, n);
            }
            UpdateHalos(headlightHalos, Mathf.Lerp(0.18f, 0.95f, n));
            for (int i = 0; i < headlightShafts.Count; i++)
            {
                var sr = headlightShafts[i];
                if (sr == null) continue;
                sr.enabled = n > 0.35f;
                if (sr.enabled)
                {
                    sharedBlock.SetColor("_Tint", new Color(1.0f, 0.92f, 0.74f, Mathf.Lerp(0f, 0.42f, n)));
                    sr.SetPropertyBlock(sharedBlock);
                }
            }

            // 3. 翼尖沙能反应堆流化床呼吸光（日间严格关闭，仅黄昏柔和暖琥珀微光）+ 尾喷口离子光
            float breathe = 0.88f + 0.12f * Mathf.Sin(timeSeconds * 3.1f);
            foreach (var sl in sandBedLights)
            {
                if (sl == null) continue;
                sl.enabled = n > 0.45f;
                sl.intensity = Mathf.Lerp(0f, 1.45f, Mathf.Clamp01((n - 0.45f) / 0.55f)) * breathe;
            }
            UpdateHalos(sandBedHalos, n > 0.50f ? Mathf.Lerp(0f, 0.24f, (n - 0.50f) / 0.50f) * breathe : 0f);
            foreach (var il in ionNozzleLights)
            {
                if (il == null) continue;
                il.enabled = n > 0.35f;
                il.intensity = Mathf.Lerp(0f, 2.0f, Mathf.Clamp01((n - 0.35f) / 0.65f));
            }

            // 4. 驾驶室与生活舱顶棚暖光照明（均衡不刺眼过曝）
            for (int i = 0; i < domeLights.Count; i++)
            {
                var dl = domeLights[i];
                if (dl == null) continue;
                dl.enabled = true;
                bool isLiving = dl.name.StartsWith("LivingCabin_");
                bool isReading = dl.name.Contains("ReadingLight");
                dl.intensity = isReading
                    ? Mathf.Lerp(0.85f, 1.25f, n)
                    : (isLiving ? Mathf.Lerp(1.6f, 2.3f, n) : Mathf.Lerp(2.6f, 4.4f, n));
            }
            UpdateHalos(domeHalos, Mathf.Lerp(0.25f, 0.65f, n));
            if (dashBounceLight != null)
            {
                dashBounceLight.enabled = true;
                dashBounceLight.intensity = Mathf.Lerp(0.55f, 1.05f, n);
            }
        }

        static void UpdateHalos(List<HaloEntry> list, float alpha)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var h = list[i];
                if (h.Renderer == null) continue;
                h.Renderer.enabled = alpha > 0.01f;
                if (!h.Renderer.enabled) continue;
                Color c = h.BaseColor;
                c.a = Mathf.Clamp01(alpha);
                h.Block.SetFloat("_Size", h.Size);
                h.Block.SetColor("_Tint", c);
                h.Renderer.SetPropertyBlock(h.Block);
            }
        }

        static HaloEntry CreateHalo(Transform parent, string name, Mesh quad, Material haloMat, float size, Color tint)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = Vector3.zero;
            g.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = haloMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return new HaloEntry
            {
                Renderer = r,
                Block = new MaterialPropertyBlock(),
                BaseColor = tint,
                Size = size,
            };
        }

        static Light CreatePointLight(Transform parent, string name, Vector3 localPos, Color col, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        static Mesh BuildConeMesh(float len, float rad)
        {
            const int seg = 16;
            var v = new Vector3[seg * 2];
            var uv = new Vector2[seg * 2];
            var tri = new int[seg * 6];
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                v[i] = new Vector3(c * 0.10f, s * 0.10f, 0f);
                v[seg + i] = new Vector3(c * rad, s * rad, len);
                uv[i] = new Vector2((float)i / seg, 0f);
                uv[seg + i] = new Vector2((float)i / seg, 1f);
                int n = (i + 1) % seg;
                int k = i * 6;
                tri[k] = i; tri[k + 1] = seg + i; tri[k + 2] = seg + n;
                tri[k + 3] = i; tri[k + 4] = seg + n; tri[k + 5] = n;
            }
            var m = new Mesh { name = "Chollima_HeadlightShaft" };
            m.vertices = v;
            m.uv = uv;
            m.triangles = tri;
            m.RecalculateNormals();
            return m;
        }
    }
}
