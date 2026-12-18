using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>
    /// 0721「千里马」沙能梭车 Unity 实机 3D URP 场景与画风/光照测试工具：
    /// 1) 外壳严格使用游戏本体 RailwayRenaissance/AnimeStation 着色器；
    /// 2) 驾驶室严格使用游戏本体 RailwayRenaissance/AnimeInterior 着色器（同步 _AnimeInterior* 全局参数）+ 6 套 PBR 法线/纹理贴图；
    /// 3) 挂载 ChollimaLightingController（复用列车原生 RR/LampGlow 光晕与光束，驱动前大灯、沙能反应堆、驾驶室暖灯与尾部雷达双闪）。
    /// </summary>
    public static class SandCraftInGameReview
    {
        const string ScenePath = "Assets/Scenes/WufengCorridor_V1.unity";
        const string OutputDir = @"C:\Users\Oe_Lee\.gemini\antigravity\brain\7ceaf691-8463-46c6-9bc6-6809dfe206be\sand_craft_unity_test";
        const int Width = 1600;
        const int Height = 900;

        [MenuItem("Tools/World/Review 0721 Chollima In-Game Lighting")]
        public static void RunFromMenu() => RunInternal(exitOnFinish: false);

        public static void Batch() => RunInternal(exitOnFinish: true);

        static void RunInternal(bool exitOnFinish)
        {
            bool ok = false;
            try
            {
                Directory.CreateDirectory(OutputDir);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                EnsurePbrTexturesImported();

                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                var alignment = UnityEngine.Object.FindAnyObjectByType<RailwayCorridorAlignment>();
                if (alignment == null)
                    throw new InvalidOperationException("Missing RailwayCorridorAlignment in WufengCorridor_V1");
                alignment.EnsureBuilt();

                var atmosphere = CorridorAtmosphereController.Current ?? UnityEngine.Object.FindAnyObjectByType<CorridorAtmosphereController>();
                var prefab = Resources.Load<GameObject>("Models/World/WF_SandCraft_Chollima");
                if (prefab == null)
                    throw new InvalidOperationException("Failed to load Resources/Models/World/WF_SandCraft_Chollima");

                Vector3 craftPos = FindClearSpot(alignment, out Vector3 craftForward);
                var craftRoot = UnityEngine.Object.Instantiate(prefab);
                craftRoot.name = "__Temp_0721_Chollima_Review";

                Vector3 localFwd = DetectLocalForward(craftRoot, out Vector3 dashLocalPos);
                Quaternion alignRot = Quaternion.LookRotation(craftForward, Vector3.up) * Quaternion.FromToRotation(localFwd, Vector3.forward);
                craftRoot.transform.SetPositionAndRotation(craftPos, alignRot);

                int wingPivots = 0;
                int ctrlCount = 0;
                foreach (Transform t in craftRoot.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.StartsWith("Chollima_WingPivot_")) wingPivots++;
                    if (t.name.StartsWith("Ctrl_")) ctrlCount++;
                }
                Debug.Log($"WING_PIVOTS_OK count={wingPivots}");
                Debug.Log($"INTERACTIVE_CONTROLS_OK count={ctrlCount}");

                var emissiveMats = new List<(Material mat, Color baseEmission)>();
                Material radarMat = null, beaconMat = null;
                ApplyChollima0721Materials(craftRoot, emissiveMats, ref radarMat, ref beaconMat);

                var lightCtrl = craftRoot.AddComponent<ChollimaLightingController>();
                lightCtrl.Initialize(craftForward, radarMat, beaconMat);

                var camGo = new GameObject("__Temp_ChollimaReviewCam");
                var cam = camGo.AddComponent<Camera>();
                cam.nearClipPlane = 0.08f;
                cam.farClipPlane = 4500f;
                cam.allowHDR = true;
                var urpData = cam.GetUniversalAdditionalCameraData();
                if (urpData != null) urpData.renderPostProcessing = true;

                var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                rt.Create();

                try
                {
                    Vector3 worldRight = craftRoot.transform.TransformDirection(Vector3.Cross(Vector3.up, localFwd).normalized);
                    Vector3 worldFwd = craftRoot.transform.TransformDirection(localFwd).normalized;
                    Vector3 center = craftPos + Vector3.up * 1.45f;

                    // 1. 清晨日光前 3/4（AnimeStation 外漆 + 日间尾部雷达微光）
                    ApplyShotState(atmosphere, 9.5f, lightCtrl, emissiveMats, 0.12f, 0.04f, 1.0f);
                    CaptureView(cam, rt, center + worldFwd * 8.2f + worldRight * 6.8f + Vector3.up * 2.3f, center + worldFwd * 0.2f, 38f, "u01_day_front34.png");

                    // 2. 日光后 3/4（尾部雷达双闪高光峰值 + 翼尖反应堆尾部）
                    ApplyShotState(atmosphere, 9.5f, lightCtrl, emissiveMats, 0.25f, 0.04f, 1.0f);
                    CaptureView(cam, rt, center - worldFwd * 8.0f - worldRight * 7.0f + Vector3.up * 2.6f, center - worldFwd * 0.2f, 38f, "u02_day_rear34.png");

                    // 3. 黄昏暮色（RR/LampGlow 柔和前大灯光束 + 琥珀流化沙床 + 闪光尾雷达 + 暖光透窗驾驶室）
                    ApplyShotState(atmosphere, 18.45f, lightCtrl, emissiveMats, 1.0f, 0.04f, 2.6f);
                    CaptureView(cam, rt, center + worldFwd * 8.2f + worldRight * 6.4f + Vector3.up * 2.0f, center + worldFwd * 0.4f, 38f, "u03_dusk_lighting.png");

                    // 4. 午后金光下的驾驶室第一人称视角（真 AnimeInterior 新海诚画风 + PBR 肌理 + 顶棚暖光照明）
                    ApplyShotState(atmosphere, 16.5f, lightCtrl, emissiveMats, 0.35f, 0.04f, 1.25f);
                    Vector3 povLocal = LocalFromBlender(localFwd, 0.0f, 1.62f, 1.54f);
                    Vector3 lookLocal = dashLocalPos.sqrMagnitude > 0.01f ? dashLocalPos + Vector3.up * 0.08f : LocalFromBlender(localFwd, 0.0f, 3.05f, 1.12f);
                    CaptureView(cam, rt, craftRoot.transform.TransformPoint(povLocal), craftRoot.transform.TransformPoint(lookLocal), 54f, "u04_cockpit_ingame_pov.png");

                    // 5. 黄昏暮色下的后段生活舱视角（推拉门+发光电视+格子布沙发+壁灯+红木茶几+窗外暮色）
                    ApplyShotState(atmosphere, 18.45f, lightCtrl, emissiveMats, 1.0f, 0.04f, 1.8f);
                    Vector3 cabinPov = LocalFromBlender(localFwd, 0.0f, -2.42f, 1.54f);
                    Vector3 cabinLook = LocalFromBlender(localFwd, 0.0f, 0.40f, 1.32f);
                    CaptureView(cam, rt, craftRoot.transform.TransformPoint(cabinPov), craftRoot.transform.TransformPoint(cabinLook), 60f, "u05_living_cabin_ingame_pov.png");
                }
                finally
                {
                    cam.targetTexture = null;
                    RenderTexture.active = null;
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                    UnityEngine.Object.DestroyImmediate(camGo);
                    UnityEngine.Object.DestroyImmediate(craftRoot);
                    if (atmosphere != null)
                    {
                        atmosphere.SetHour(9.5f);
                        SyncAnimeShaderGlobals();
                    }
                }

                Debug.Log("SAND_CRAFT_UNITY_REVIEW_OK");
                ok = true;
            }
            catch (Exception ex)
            {
                Debug.LogError("SAND_CRAFT_UNITY_REVIEW_FAIL: " + ex);
            }
            finally
            {
                if (exitOnFinish)
                    EditorApplication.Exit(ok ? 0 : 1);
            }
        }

        static void ApplyShotState(CorridorAtmosphereController atm, float hour, ChollimaLightingController ctrl,
            List<(Material mat, Color baseEmission)> emissives, float nightFactor, float timeSec, float glowMul)
        {
            if (atm != null) atm.SetHour(hour);
            SyncAnimeShaderGlobals();
            foreach (var (mat, baseEm) in emissives)
            {
                if (mat == null) continue;
                mat.SetColor("_EmissionColor", baseEm * glowMul);
            }
            if (ctrl != null) ctrl.ApplyState(nightFactor, timeSec);
        }

        static void SyncAnimeShaderGlobals()
        {
            var sun = RenderSettings.sun;
            float day = sun != null && sun.isActiveAndEnabled
                ? Mathf.Clamp01(sun.color.linear.grayscale * sun.intensity) * Mathf.Clamp01(-sun.transform.forward.y * 4f)
                : 0.45f;

            Shader.SetGlobalFloat("_AnimeStationDay", day);
            // 与 WufengAnimeInterior 一致的新海诚室内全局参数（.w=0.65f 保留铸铁/皮革/拉丝法线颗粒）
            Shader.SetGlobalVector("_AnimeInteriorTone", new Vector4(0.20f, 1.28f, Mathf.Lerp(0.45f, 1.32f, day), 0.65f));
            Shader.SetGlobalVector("_AnimeInteriorShade", Vector4.Lerp(
                new Vector4(0.82f, 0.86f, 1.18f, 1.65f),
                new Vector4(0.58f, 0.76f, 1.44f, 1.65f),
                day));
            Shader.SetGlobalVector("_AnimeInteriorSun", new Vector4(1.16f, 1.02f, 0.84f, 1.45f));
        }

        static Vector3 FindClearSpot(RailwayCorridorAlignment alignment, out Vector3 forward)
        {
            for (double s = 120.0; s <= 420.0; s += 20.0)
            {
                var smp = alignment.SampleAt(s);
                foreach (float lat in new[] { 18f, -18f, 24f, -24f })
                {
                    Vector3 p = smp.Position + smp.Right * lat;
                    var terrain = WufengSite.TileAt(p.x, p.z);
                    if (terrain == null) continue;
                    if (!WufengSite.Clear(p.x, p.z, 6f) || WufengSite.Wet(p.x, p.z, 4f)) continue;

                    float gy = terrain.SampleHeight(p) + terrain.transform.position.y;
                    forward = (smp.Forward + smp.Right * (lat > 0 ? -0.35f : 0.35f)).normalized;
                    return new Vector3(p.x, gy + 0.85f, p.z);
                }
            }

            var fallback = alignment.SampleAt(120.0);
            Vector3 fp = fallback.Position + fallback.Right * 20f;
            var ft = WufengSite.TileAt(fp.x, fp.z);
            float fgy = ft != null ? ft.SampleHeight(fp) + ft.transform.position.y : fallback.Position.y;
            forward = fallback.Forward;
            return new Vector3(fp.x, fgy + 0.95f, fp.z);
        }

        static Vector3 DetectLocalForward(GameObject root, out Vector3 dashLocalPos)
        {
            dashLocalPos = Vector3.zero;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Contains("Dash_MainConsole"))
                {
                    dashLocalPos = root.transform.InverseTransformPoint(t.position);
                    break;
                }
            }

            if (Mathf.Abs(dashLocalPos.z) >= Mathf.Abs(dashLocalPos.x) && Mathf.Abs(dashLocalPos.z) > 0.2f)
                return dashLocalPos.z >= 0f ? Vector3.forward : Vector3.back;
            if (Mathf.Abs(dashLocalPos.x) > 0.2f)
                return dashLocalPos.x >= 0f ? Vector3.right : Vector3.left;

            return Vector3.forward;
        }

        static Vector3 LocalFromBlender(Vector3 localFwd, float bx, float by, float bz)
        {
            Vector3 up = Vector3.up;
            Vector3 right = Vector3.Cross(up, localFwd).normalized;
            return right * bx + localFwd * by + up * bz;
        }

        static void CaptureView(Camera cam, RenderTexture rt, Vector3 from, Vector3 to, float fov, string fileName)
        {
            cam.fieldOfView = fov;
            cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation((to - from).normalized, Vector3.up));
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;

            var tmp = RenderTexture.GetTemporary(Width, Height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(rt, tmp);
            var prev = RenderTexture.active;
            RenderTexture.active = tmp;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(tmp);

            File.WriteAllBytes(Path.Combine(OutputDir, fileName), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static void EnsurePbrTexturesImported()
        {
            const string folder = "Assets/Resources/Models/World/Textures/Chollima";
            if (!Directory.Exists(folder)) return;
            bool dirty = false;
            foreach (var file in Directory.GetFiles(folder, "*_Normal.png"))
            {
                string assetPath = file.Replace('\\', '/');
                if (AssetImporter.GetAtPath(assetPath) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    ti.wrapMode = TextureWrapMode.Repeat;
                    ti.anisoLevel = 8;
                    ti.SaveAndReimport();
                    dirty = true;
                }
            }
            foreach (var file in Directory.GetFiles(folder, "*_MetallicSmoothness.png"))
            {
                string assetPath = file.Replace('\\', '/');
                if (AssetImporter.GetAtPath(assetPath) is TextureImporter ti && (ti.sRGBTexture || ti.wrapMode != TextureWrapMode.Repeat))
                {
                    ti.sRGBTexture = false;
                    ti.alphaIsTransparency = false;
                    ti.wrapMode = TextureWrapMode.Repeat;
                    ti.anisoLevel = 8;
                    ti.SaveAndReimport();
                    dirty = true;
                }
            }
            if (dirty) AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        static void ApplyChollima0721Materials(GameObject root, List<(Material mat, Color baseEmission)> emissiveOut,
            ref Material radarMatOut, ref Material beaconMatOut)
        {
            Shader animeStation = Resources.Load<Shader>("Shaders/AnimeStation");
            Shader animeInterior = Resources.Load<Shader>("Shaders/AnimeInterior");
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (animeStation == null) animeStation = urpLit;
            if (animeInterior == null) animeInterior = animeStation;

            var cache = new Dictionary<string, Material>();
            foreach (var rend in root.GetComponentsInChildren<Renderer>(true))
            {
                var shared = rend.sharedMaterials;
                var next = new Material[shared.Length];
                for (int i = 0; i < shared.Length; i++)
                {
                    string rawName = shared[i] != null ? shared[i].name : "hull_primary";
                    string key = StripInstance(rawName);
                    if (!cache.TryGetValue(key, out Material mat))
                    {
                        mat = Create0721Material(key, animeStation, animeInterior, urpLit, emissiveOut);
                        cache[key] = mat;
                        if (key.Contains("glow_radar_strobe")) radarMatOut = mat;
                        if (key.Contains("glow_red")) beaconMatOut = mat;
                    }
                    next[i] = mat;
                }
                rend.sharedMaterials = next;
                rend.shadowCastingMode = ShadowCastingMode.On;
                rend.receiveShadows = true;
            }
        }

        static string StripInstance(string name)
        {
            int idx = name.IndexOf(" (Instance)", StringComparison.Ordinal);
            return idx >= 0 ? name.Substring(0, idx) : name;
        }

        static void BindAnimeInteriorPbr(Material m, string texPrefix, float bumpScale, float tiling = 2.5f)
        {
            var alb = Resources.Load<Texture2D>("Models/World/Textures/Chollima/" + texPrefix + "_Albedo");
            var nrm = Resources.Load<Texture2D>("Models/World/Textures/Chollima/" + texPrefix + "_Normal");
            if (alb != null && m.HasProperty("_BaseMap"))
            {
                m.SetTexture("_BaseMap", alb);
                m.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            }
            if (nrm != null && m.HasProperty("_BumpMap"))
            {
                m.EnableKeyword("_NORMALMAP");
                m.SetTexture("_BumpMap", nrm);
                m.SetTextureScale("_BumpMap", new Vector2(tiling, tiling));
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", bumpScale);
            }
        }

        static Material Create0721Material(string key, Shader animeStation, Shader animeInterior, Shader urpLit,
            List<(Material mat, Color baseEmission)> emissiveOut)
        {
            // 1. 透明玻璃座舱罩
            if (key.Contains("glass_canopy"))
            {
                var m = new Material(urpLit) { name = key };
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_ZWrite", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = 3000;
                m.SetColor("_BaseColor", new Color(0.14f, 0.28f, 0.44f, 0.22f));
                m.SetFloat("_Smoothness", 0.90f);
                m.SetFloat("_Metallic", 0.10f);
                return m;
            }

            // 2. 驾驶舱仪表/CRT 纹理材质
            string texName = key switch
            {
                var k when k.Contains("ScreenMap") => "Tex_Screen_Map",
                var k when k.Contains("ScreenRadar") => "Tex_Screen_Radar",
                var k when k.Contains("ScreenRadio") => "Tex_Screen_Radio",
                var k when k.Contains("DialSpeed") => "Tex_Dial_Speed",
                var k when k.Contains("DialAlt") => "Tex_Dial_Alt",
                var k when k.Contains("DialHorizon") => "Tex_Dial_Horizon",
                var k when k.Contains("DialGauge") => "Tex_Dial_Gauge",
                var k when k.Contains("CabinTV") => "Tex_Cabin_TV",
                var k when k.Contains("CabinPoster") => "Tex_Cabin_Poster",
                var k when k.Contains("CabinSpecPlaque") => "Tex_Cabin_SpecPlaque",
                var k when k.Contains("CabinScroll") => "Tex_Cabin_Scroll",
                _ => null,
            };
            if (texName != null)
            {
                bool isWallPrint = texName == "Tex_Cabin_Poster" || texName == "Tex_Cabin_SpecPlaque" || texName == "Tex_Cabin_Scroll";
                var m = new Material(isWallPrint ? animeInterior : urpLit) { name = key };
                var tex = Resources.Load<Texture2D>("Models/World/Textures/Chollima/" + texName);
                if (tex != null)
                {
                    m.SetTexture("_BaseMap", tex);
                    if (!isWallPrint && m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", tex);
                }
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Smoothness", isWallPrint ? 0.16f : 0.25f);
                m.SetFloat("_Metallic", 0.0f);
                if (!isWallPrint)
                {
                    m.SetFloat("_EnvironmentReflections", 0f);
                    m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                    Color em = key.Contains("ScreenMap")
                        ? new Color(0.80f, 0.90f, 0.96f) * 0.85f
                        : (key.Contains("Screen") || key.Contains("CabinTV")
                            ? new Color(0.85f, 0.95f, 1.0f) * 1.12f
                            : new Color(0.95f, 0.90f, 0.80f) * 0.62f);
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", em);
                    emissiveOut.Add((m, em));
                }
                return m;
            }

            // 3. 驾驶室/生活舱/控制台/雕像严格采用游戏本体 AnimeInterior 着色器 + 程序化 PBR 颗粒/法线贴图
            bool isInterior = key.Contains("dash_") || key.Equals("dark_metal") || key.Contains("steel_bright") ||
                              key.Contains("hull_interior") || key.Contains("seat_") || key.Contains("wood_warm") ||
                              key.Contains("paint_red_metal") || key.Contains("guard_yellow") || key.Contains("fabric_warm") ||
                              key.Contains("ceramic_white") || key.Contains("statue_bronze") || key.Contains("leaf_green") ||
                              key.Contains("cabin_plaid") || key.Contains("bottle_green") || key.Contains("luggage_");
            if (isInterior)
            {
                var m = new Material(animeInterior) { name = key };
                if (m.HasProperty("_AnimeSoft")) m.SetFloat("_AnimeSoft", 0.10f);
                Color col = new Color(0.20f, 0.22f, 0.20f, 1f);
                float smooth = 0.22f;
                float metal = 0.10f;

                if (key.Contains("dash_olive"))
                {
                    col = Color.white; smooth = 0.22f; metal = 0.28f;
                    BindAnimeInteriorPbr(m, "Tex_Mat_CastOlive", 0.95f, 2.5f);
                }
                else if (key.Contains("dash_leather"))
                {
                    col = Color.white; smooth = 0.12f; metal = 0.0f;
                    BindAnimeInteriorPbr(m, "Tex_Mat_Leather", 1.00f, 3.0f);
                }
                else if (key.Equals("dark_metal"))
                {
                    col = Color.white; smooth = 0.30f; metal = 0.55f;
                    BindAnimeInteriorPbr(m, "Tex_Mat_Gunmetal", 0.85f, 2.5f);
                }
                else if (key.Contains("steel_bright"))
                {
                    col = new Color(0.74f, 0.78f, 0.82f, 1f); smooth = 0.48f; metal = 0.78f;
                    BindAnimeInteriorPbr(m, "Tex_Mat_BrushedSteel", 0.70f, 3.0f);
                }
                else if (key.Contains("statue_bronze"))
                {
                    col = Color.white; smooth = 0.42f; metal = 0.85f;
                    BindAnimeInteriorPbr(m, "Tex_Mat_AntiqueBronze", 0.80f, 3.0f);
                }
                else if (key.Contains("wood_warm"))
                {
                    col = Color.white; smooth = 0.26f; metal = 0.02f;
                    BindAnimeInteriorPbr(m, "Tex_Mat_Mahogany", 0.75f, 2.5f);
                }
                else if (key.Contains("hull_interior"))
                {
                    col = new Color(0.24f, 0.26f, 0.23f, 1f); smooth = 0.18f; metal = 0.06f;
                    BindAnimeInteriorPbr(m, "Tex_Mat_CastOlive", 0.50f, 2.0f);
                }
                else if (key.Contains("seat_olive"))
                {
                    col = new Color(0.26f, 0.34f, 0.22f, 1f); smooth = 0.14f; metal = 0.0f;
                    BindAnimeInteriorPbr(m, "Tex_Mat_Leather", 0.55f, 3.0f);
                }
                else if (key.Contains("seat_crimson"))
                {
                    col = new Color(0.48f, 0.08f, 0.08f, 1f); smooth = 0.16f; metal = 0.0f;
                }
                else if (key.Contains("paint_red_metal"))
                {
                    col = new Color(0.70f, 0.13f, 0.11f, 1f); smooth = 0.34f; metal = 0.12f;
                }
                else if (key.Contains("guard_yellow"))
                {
                    col = new Color(0.86f, 0.68f, 0.16f, 1f); smooth = 0.24f; metal = 0.06f;
                }
                else if (key.Contains("ceramic_white"))
                {
                    col = new Color(0.74f, 0.72f, 0.68f, 1f); smooth = 0.38f; metal = 0.02f;
                }
                else if (key.Contains("leaf_green"))
                {
                    col = new Color(0.16f, 0.42f, 0.15f, 1f); smooth = 0.22f; metal = 0.0f;
                }
                else if (key.Contains("fabric_warm"))
                {
                    col = new Color(0.76f, 0.66f, 0.58f, 1f); smooth = 0.12f; metal = 0.0f;
                }
                else if (key.Contains("cabin_plaid"))
                {
                    col = Color.white; smooth = 0.12f; metal = 0.0f;
                    BindAnimeInteriorPbr(m, "Tex_Mat_PlaidFabric", 0.70f, 3.0f);
                }
                else if (key.Contains("bottle_green"))
                {
                    col = new Color(0.04f, 0.20f, 0.08f, 1f); smooth = 0.74f; metal = 0.04f;
                }
                else if (key.Contains("luggage_red"))
                {
                    col = new Color(0.64f, 0.14f, 0.18f, 1f); smooth = 0.38f; metal = 0.06f;
                }
                else if (key.Contains("luggage_navy"))
                {
                    col = new Color(0.12f, 0.18f, 0.36f, 1f); smooth = 0.28f; metal = 0.04f;
                }

                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
                return m;
            }

            // 4. 车体外观/发光件全部走新海诚 AnimeStation
            var am = new Material(animeStation) { name = key };
            if (am.HasProperty("_WorldTone")) am.SetFloat("_WorldTone", 1f);
            if (am.HasProperty("_AnimeSoft")) am.SetFloat("_AnimeSoft", 0.20f);

            Color extCol = new Color(0.13f, 0.34f, 0.68f, 1f);
            float extSmooth = 0.44f;
            float extMetal = 0.25f;
            Color emCol = Color.black;
            bool isEm = false;

            if (key.Contains("hull_accent"))
            {
                extCol = new Color(0.08f, 0.21f, 0.48f, 1f); extSmooth = 0.42f; extMetal = 0.28f;
            }
            else if (key.Contains("ext_dark_metal"))
            {
                extCol = new Color(0.13f, 0.15f, 0.18f, 1f); extSmooth = 0.40f; extMetal = 0.45f;
            }
            else if (key.Contains("rubber_seal"))
            {
                extCol = new Color(0.06f, 0.07f, 0.08f, 1f); extSmooth = 0.16f; extMetal = 0.0f;
            }
            else if (key.Contains("trim_gold"))
            {
                extCol = new Color(0.86f, 0.70f, 0.24f, 1f); extSmooth = 0.58f; extMetal = 0.55f;
            }
            else if (key.Contains("copper_pipe"))
            {
                extCol = new Color(0.72f, 0.44f, 0.26f, 1f); extSmooth = 0.62f; extMetal = 0.85f;
            }
            else if (key.Contains("glow_headlight"))
            {
                extCol = new Color(1.0f, 0.96f, 0.84f, 1f);
                emCol = new Color(1.0f, 0.92f, 0.72f, 1f) * 2.6f;
                isEm = true;
            }
            else if (key.Contains("glow_cabin_warm"))
            {
                extCol = new Color(1.0f, 0.88f, 0.66f, 1f);
                emCol = new Color(1.0f, 0.84f, 0.58f, 1f) * 2.8f;
                isEm = true;
            }
            else if (key.Contains("glow_sand_amber"))
            {
                extCol = new Color(1.0f, 0.68f, 0.18f, 1f);
                emCol = new Color(1.0f, 0.60f, 0.12f, 1f) * 2.8f;
                isEm = true;
            }
            else if (key.Contains("glow_radar_strobe"))
            {
                extCol = new Color(1.0f, 0.42f, 0.16f, 1f);
                emCol = new Color(1.0f, 0.36f, 0.12f, 1f) * 3.0f;
                isEm = true;
            }
            else if (key.Contains("glow_thruster"))
            {
                extCol = new Color(0.36f, 0.84f, 1f);
                emCol = new Color(0.28f, 0.82f, 1.0f, 1f) * 2.6f;
                isEm = true;
            }
            else if (key.Contains("glow_amber"))
            {
                extCol = new Color(1.0f, 0.60f, 0.14f, 1f);
                emCol = new Color(1.0f, 0.54f, 0.10f, 1f) * 1.9f;
                isEm = true;
            }
            else if (key.Contains("glow_red"))
            {
                extCol = new Color(1.0f, 0.16f, 0.14f, 1f);
                emCol = new Color(1.0f, 0.14f, 0.10f, 1f) * 2.4f;
                isEm = true;
            }
            else if (key.Contains("glow_green"))
            {
                extCol = new Color(0.18f, 0.94f, 0.38f, 1f);
                emCol = new Color(0.14f, 0.96f, 0.34f, 1f) * 2.1f;
                isEm = true;
            }

            if (am.HasProperty("_BaseColor")) am.SetColor("_BaseColor", extCol);
            if (am.HasProperty("_Smoothness")) am.SetFloat("_Smoothness", extSmooth);
            if (am.HasProperty("_Metallic")) am.SetFloat("_Metallic", extMetal);
            if (isEm && am.HasProperty("_EmissionColor"))
            {
                am.EnableKeyword("_EMISSION");
                am.SetColor("_EmissionColor", emCol);
                emissiveOut.Add((am, emCol));
            }
            return am;
        }
    }
}
