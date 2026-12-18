// Editor-only scene study: Chapter 1, EP04 Zisu. No writes to tracks, terrain, saves or build settings.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>
    /// V1 owns Chashan K8+000 through the level cut at K8+200. This disposable study
    /// owns only the prospective geometry beyond it, not simulation or operating authority.
    /// Station local +X = Sample.Right, -Z = increasing s, y=0 = railhead.
    /// </summary>
    public static partial class WFSongqiaoChapter4Preview
    {
        const string Menu = "Railway/World/Wufeng Chapter Drafts/Songqiao - ";
        const string Owner = "WF_Songqiao_Chapter4_Draft";
        const int Join = 8200, Stop = 15000, End = 15170;
        const int LoopIn = Stop - 140, LoopOut = Stop + 140, Lead = 48;
        const int Bridge = 14600, Span = 26, Spans = 5, FarBank = Bridge + Span * Spans;
        const float LoopX = 5.2f, Edge = LoopX + 2.15f, Deck = .55f;
        const string Kit = "Assets/Models/World/";
        const string Materials = "Assets/Materials/World/Wufeng_";
        static Draft current;
        static Scene scratch;

        [MenuItem(Menu + "Build")]
        static void BuildMenu() => Build();

        public static GameObject Build() => Build(false);

        static GameObject Build(bool tieInOnly)
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode != Application.isPlaying ||
                PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Songqiao: finish import, Play transition or Prefab mode first.");

            if (tieInOnly && (Application.isPlaying || Terrain.activeTerrains.Length != 0))
                throw new InvalidOperationException("Open an empty Edit-mode scene for the tie-in. The live terrain is never hidden or changed.");
            Clear();
            Scene source = SceneManager.GetActiveScene();
            if (!source.IsValid() || !source.isLoaded)
                throw new InvalidOperationException("Open a scene before previewing Songqiao.");
            RailwayCorridorAlignment existing = null;
            foreach (GameObject root in source.GetRootGameObjects())
            {
                if (root.name == Owner)
                    throw new InvalidOperationException("An unowned Songqiao preview already exists; remove it manually.");
                var candidate = root.GetComponentInChildren<RailwayCorridorAlignment>(true);
                if (!candidate) continue;
                if (existing) throw new InvalidOperationException("More than one corridor in this scene.");
                existing = candidate;
            }
            if (Application.isPlaying && !existing)
                throw new InvalidOperationException("In Play, open WufengCorridor_V1 first.");
            try
            {
                // Unity refuses a second untitled scene. Reuse only a genuinely empty, unsaved
                // review scene. Never mix this preview into an untitled scene with user content.
                if (!Application.isPlaying && string.IsNullOrEmpty(source.path))
                {
                    if (source.rootCount != 0 || EditorSceneManager.IsPreviewScene(source))
                        throw new InvalidOperationException("Use an empty untitled scene or a saved corridor scene for Songqiao.");
                }
                else if (!Application.isPlaying)
                {
                    scratch = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                    if (!SceneManager.SetActiveScene(scratch))
                        throw new InvalidOperationException("Could not activate the additive preview scene.");
                }
                current = new Draft();
                current.Create(existing, tieInOnly);
                AssemblyReloadEvents.beforeAssemblyReload += Clear;
                EditorApplication.playModeStateChanged += Transition;
                EditorSceneManager.sceneClosed += Closed;
                if (!Application.isBatchMode && !Application.isPlaying && SceneView.lastActiveSceneView)
                {
                    if (tieInOnly)
                    {
                        Transform camera = current.root.transform.Find("ChashanTieIn_K08200/Camera_Cut_Overview");
                        SceneView.lastActiveSceneView.LookAt(camera.position + camera.forward * 26, camera.rotation, 22, false, true);
                    }
                    else
                    {
                        Transform st = current.root.transform.Find("Station_K15");
                        Vector3 lens = st.TransformPoint(-11, 6, 17), focus = st.TransformPoint(9, 2, 0);
                        SceneView.lastActiveSceneView.LookAt(focus, Quaternion.LookRotation(focus - lens), 14, false, true);
                    }
                }
                return current.root;
            }
            catch
            {
                Clear();
                throw;
            }
            finally
            {
                if (source.IsValid() && source.isLoaded && SceneManager.GetActiveScene() != source)
                    SceneManager.SetActiveScene(source);
            }
        }

        static void Closed(Scene scene)
        {
            if (scene == scratch || (current != null && !current.root)) Clear();
        }

        static void Transition(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.ExitingPlayMode)
                Clear();
        }

        [MenuItem(Menu + "Clear")]
        public static void Clear()
        {
            AssemblyReloadEvents.beforeAssemblyReload -= Clear;
            EditorApplication.playModeStateChanged -= Transition;
            EditorSceneManager.sceneClosed -= Closed;
            Draft old = current;
            current = null;
            old?.Release();
            Scene temp = scratch;
            scratch = default;
            if (temp.IsValid() && temp.isLoaded && temp.rootCount == 0 && string.IsNullOrEmpty(temp.path)
                && SceneManager.sceneCount > 1)
                EditorSceneManager.CloseScene(temp, true);
        }

        [MenuItem(Menu + "Audit")]
        public static void Audit()
        {
            if (current == null || !current.root) throw new InvalidOperationException("Build Songqiao first.");
            current.Check();
        }

        // Every face is metric UV-mapped. One renderer per material/chunk, not an object per sleeper.
        sealed class Surface
        {
            readonly List<Vector3> vertices = new();
            readonly List<Vector2> uv = new();
            readonly List<int> indices = new();
            List<Color32> paint;

            public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
            {
                int n = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                float w = (b - a).magnitude, h = (d - a).magnitude;
                uv.Add(Vector2.zero); uv.Add(new Vector2(w, 0)); uv.Add(new Vector2(w, h)); uv.Add(new Vector2(0, h));
                bool reverse = Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0;
                int j = reverse ? 3 : 1, k = reverse ? 1 : 3;
                indices.Add(n); indices.Add(n + j); indices.Add(n + 2);
                indices.Add(n); indices.Add(n + 2); indices.Add(n + k);
            }

            // The DEM uses continuous metre coordinates so tile-sized UV resets stay out of the relief.
            public void PlanFace(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int n = uv.Count;
                Face(a, b, c, d, Vector3.up);
                uv[n] = new Vector2(a.x, a.z);
                uv[n + 1] = new Vector2(b.x, b.z);
                uv[n + 2] = new Vector2(c.x, c.z);
                uv[n + 3] = new Vector2(d.x, d.z);
            }

            // Store attributes only on meshes that actually need per-point lighting and bank masks.
            void FillPaint(int count)
            {
                if (paint == null) paint = new List<Color32>(vertices.Count);
                while (paint.Count < count) paint.Add(new Color32(0, 255, 0, 0));
            }

            public int Count => vertices.Count;

            public void SetFace(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward,
                Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                int i = uv.Count;
                Face(a,b,c,d,outward);
                uv[i] = ua; uv[i+1] = ub; uv[i+2] = uc; uv[i+3] = ud;
            }

            public void PaintFrom(int start, Func<Vector3,Vector4> painter)
            {
                FillPaint(vertices.Count);
                for (int k = start; k < vertices.Count; ++k) paint[k] = Packed(painter(vertices[k]));
            }

            public void Paint(Vector4 a, Vector4 b, Vector4 c, Vector4 d)
            {
                int n = vertices.Count - 4;
                FillPaint(n + 4);
                paint[n] = Packed(a);
                paint[n + 1] = Packed(b);
                paint[n + 2] = Packed(c);
                paint[n + 3] = Packed(d);
            }

            public void Paint(Vector2 a, Vector2 b, Vector2 c, Vector2 d) =>
                Paint(new Vector4(a.x,a.y,0,0),new Vector4(b.x,b.y,0,0),new Vector4(c.x,c.y,0,0),new Vector4(d.x,d.y,0,0));

            static Color32 Packed(Vector4 p) => new Color32((byte)Mathf.RoundToInt(255 * Mathf.Clamp01(p.x)),
                (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(p.y)), (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(p.z)),
                (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(p.w)));

            public Mesh Bake(string name)
            {
                if (vertices.Count == 0 || vertices.Count >= 65535)
                    throw new InvalidOperationException(name + " empty or outside 16-bit budget.");
                var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
                mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetTriangles(indices, 0);
                if (paint != null)
                {
                    FillPaint(vertices.Count);
                    mesh.SetColors(paint);
                }
                mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
                return mesh;
            }
        }

        readonly struct Frame
        {
            public readonly Vector3 p, f, r;
            public Frame(Vector3 point, Vector3 forward)
            {
                p = point; f = forward;
                r = Vector3.Cross(f, Vector3.up).normalized;
            }
            public Vector3 At(float x, float y) => p + r * x + Vector3.up * y;
            public Quaternion Rotation => Quaternion.LookRotation(-f, Vector3.up);
        }

        sealed partial class Draft
        {
            public readonly GameObject root = new GameObject(Owner) { tag = "EditorOnly", hideFlags = HideFlags.DontSave };
            readonly Frame[] guide = new Frame[End - Join + 1];
            readonly Dictionary<string, Material> palette = new();
            readonly List<Object> generated = new();
            readonly HashSet<string> warned = new();
            readonly List<Vector3> groundChecks = new();
            readonly HashSet<string> required = new();
            int spanCount, pierCount, sections, sleepers;
            double distance;
            Vector3 anchor, tangent;
            Font lettering;

            public void Release()
            {
                if (root)
                {
                    root.SetActive(false);
                    if (Application.isPlaying) { root.name = Owner + "_Removing"; Object.Destroy(root); }
                    else Object.DestroyImmediate(root);
                }
                foreach (Object o in generated)
                    if (o) { if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }
                generated.Clear();
            }

            void Warn(string detail)
            {
                if (warned.Add(detail)) Debug.LogWarning("[Songqiao draft] " + detail, root);
            }

            public void Create(RailwayCorridorAlignment existing, bool tieInStudy)
            {
                tieInOnly = tieInStudy;
                // Sample a private clone of the serialised profile. Never append to or reconfigure V1.
                var probe = new GameObject("Temporary alignment probe") { hideFlags = HideFlags.HideAndDontSave };
                probe.SetActive(false);
                try
                {
                    var profile = probe.AddComponent<RailwayCorridorAlignment>();
                    if (existing && existing.Segments.Count != 0)
                        EditorUtility.CopySerialized(existing, profile);
                    else
                    {
                        profile.ConfigureWufengCorridor();
                        Warn("Using the project V1 alignment recipe, not a loaded scene. Check the seam in WufengCorridor_V1.");
                    }
                    if (Math.Abs(profile.RangeEnd - Join) > .001 ||
                        !HasTeaStation(profile))
                        throw new InvalidOperationException("Chashan stop or K8+200 changed. Review the extension before attaching it.");
                    var end = profile.SampleAt(Join);
                    if (Math.Abs(end.Curvature) > 1e-6 || Math.Abs(end.GradePermille) > .01 || Math.Abs(end.ActualCantMm) > .01)
                        throw new InvalidOperationException("The cut is no longer straight, level and unbanked.");
                    anchor = end.Position; tangent = end.Forward;
                    root.transform.SetPositionAndRotation(anchor, Quaternion.LookRotation(-tangent, Vector3.up));
                    if (tieInOnly)
                    {
                        for (int s = StubStart; s < Join; s++)
                        {
                            var v1 = profile.SampleAt(s);
                            stub[s - StubStart] = new Frame(root.transform.InverseTransformPoint(v1.Position),
                                root.transform.InverseTransformDirection(v1.Forward));
                        }
                    }
                }
                finally
                {
                    if (Application.isPlaying) Object.Destroy(probe);
                    else Object.DestroyImmediate(probe);
                }
                BuildGuide();
                if (tieInOnly) { CreateTieIn(); return; }
                Transform corridor = Node(root.transform, "SurveyDraft_K8200_to_K15170");
                for (int s = Join; s < End; s += 250)
                    Track(corridor, s, Math.Min(s + 250, End), false);
                Track(corridor, LoopIn, LoopOut, true);
                BuildBridge();
                Station();
                Check();
            }

            static bool HasTeaStation(RailwayCorridorAlignment profile)
            {
                foreach (StationPlatformSpec s in profile.Stations)
                    if (s.stationId == "chashan" && Math.Abs(s.stopS - 8000) < .01 && s.endS < Join)
                        return true;
                return false;
            }

            // Proposed 1 m horizontal chainage; curved sections ease to straight before the bridge.
            // This is not a surveyed DEM or a new RailwayCorridorAlignment.
            static double Ramp(double s, double a, double b)
            {
                double t = Math.Max(0, Math.Min(1, (s - a) / (b - a)));
                return t * t * (3 - 2 * t);
            }

            static double Heading(double s) =>
                .61 * Ramp(s, 8420, 9300) - .89 * Ramp(s, 9550, 10450) +
                .92 * Ramp(s, 10600, 11750) - .51 * Ramp(s, 12000, 13000) +
                .46 * Ramp(s, 13200, 14150);
            static double Rise(double s) =>
                10 * Ramp(s, 8400, 10000) - 6 * Ramp(s, 10400, 11900) + 11 * Ramp(s, 12100, 14100);

            void BuildGuide()
            {
                double x = 0, z = 0;
                for (int s = Join; s <= End; s++)
                {
                    double yaw = Heading(s), mid = Heading(s + .5);
                    guide[s - Join] = new Frame(new Vector3((float)x, (float)Rise(s), (float)z),
                        new Vector3((float)Math.Sin(yaw), 0, (float)-Math.Cos(yaw)));
                    x += Math.Sin(mid);
                    z -= Math.Cos(mid);
                }
            }

            static float Offset(double s) =>
                LoopX * (float)(Ramp(s, LoopIn, LoopIn + Lead) - Ramp(s, LoopOut - Lead, LoopOut));

            Frame At(int s, bool loop = false)
            {
                Frame a = guide[s - Join];
                if (!loop) return a;
                return new Frame(a.At(Offset(s), 0),
                    (a.f + a.r * (Offset(s + .5) - Offset(s - .5))).normalized);
            }

            static void Rail(Surface mesh, Frame a, Frame b, float x)
            {
                const float half = (float)RailwayCorridorAlignment.RailHeadWidth / 2;
                const float foot = (float)-RailwayCorridorAlignment.RailHeight;
                mesh.Face(a.At(x - half, 0), a.At(x + half, 0), b.At(x + half, 0), b.At(x - half, 0), Vector3.up);
                for (int side = -1; side <= 1; side += 2)
                {
                    float top = x + side * half, web = x + side * .011f, flange = x + side * .07f;
                    Vector3 outwards = a.r * side;
                    mesh.Face(a.At(top, 0), b.At(top, 0), b.At(top, -.042f), a.At(top, -.042f), outwards);
                    mesh.Face(a.At(top, -.042f), b.At(top, -.042f), b.At(web, -.052f), a.At(web, -.052f), outwards);
                    mesh.Face(a.At(web, -.052f), b.At(web, -.052f), b.At(web, -.145f), a.At(web, -.145f), outwards);
                    mesh.Face(a.At(web, -.145f), b.At(web, -.145f), b.At(flange, -.158f), a.At(flange, -.158f), Vector3.up);
                    mesh.Face(a.At(flange, -.158f), b.At(flange, -.158f), b.At(flange, foot), a.At(flange, foot), outwards);
                }
            }

            // Use shared long timbers between the diverging paths to avoid doubled sleepers at the blades.
            static void Tie(Surface mesh, Frame a, float extend)
            {
                Vector3 d = a.f * .105f;
                Vector3 l = a.At(-1.25f, -.173f), r = a.At(1.25f + extend, -.173f);
                Vector3 h = Vector3.down * .13f;
                mesh.Face(l - d, l + d, r + d, r - d, Vector3.up);
                mesh.Face(l - d, l - d + h, r - d + h, r - d, -a.f);
                mesh.Face(l + d, l + d + h, r + d + h, r + d, a.f);
                mesh.Face(l - d, l - d + h, l + d + h, l + d, -a.r);
                mesh.Face(r - d, r - d + h, r + d + h, r + d, a.r);
            }

            static void Ballast(Surface bed, Frame a, Frame b, int s, bool loop)
            {
                bool bridge = s >= Bridge && s < FarBank;
                float top = bridge ? 1.51f : 1.74f;
                float foot = bridge ? 1.70f : 3.22f;
                float bottom = bridge ? -.50f : -1.35f;
                // One continuous apron at the turnout; never double a coplanar bed.
                float toA = Offset(s), toB = Offset(s + 1);
                if (loop) return;
                bed.Face(a.At(-top, -.204f), a.At(top + toA, -.204f),
                    b.At(top + toB, -.204f), b.At(-top, -.204f), Vector3.up);
                bed.Face(a.At(-top, -.204f), a.At(-foot, bottom),
                    b.At(-foot, bottom), b.At(-top, -.204f), Vector3.up);
                bed.Face(a.At(top + toA, -.204f), a.At(foot + toA, bottom),
                    b.At(foot + toB, bottom), b.At(top + toB, -.204f), Vector3.up);
            }

            void Track(Transform parent, int start, int end, bool loop)
            {
                Transform group = Node(parent, loop ? "Passing_loop_not_switched" : $"Main_{start}_{end}");
                var rail = new Surface();
                var ties = new Surface();
                var bed = new Surface();
                const float x = (float)RailwayCorridorAlignment.RailCenterSpan / 2;
                for (int s = start; s < end; s++)
                {
                    var a = At(s, loop); var b = At(s + 1, loop);
                    if (!loop || Offset(s + .5) > .055f) { Rail(rail, a, b, -x); Rail(rail, a, b, x); }
                    Ballast(bed, a, b, s, loop);
                    if (!loop)
                    {
                        Vector3 step = b.p - a.p;
                        distance += Math.Sqrt((double)step.x * step.x + (double)step.z * step.z);
                        if (s % 40 == 0 && (s < Bridge || s >= FarBank))
                            groundChecks.Add(root.transform.TransformPoint(a.p));
                    }
                }
                const double pitch = .625;
                for (double pos = Math.Ceiling(start / pitch) * pitch; pos < end; pos += pitch)
                {
                    float extra = Offset(pos);
                    if (loop && extra < 2.62f) continue;
                    int k = (int)pos;
                    Frame a = At(k, loop), b = At(k + 1, loop);
                    float t = (float)(pos - k);
                    Tie(ties, new Frame(Vector3.Lerp(a.p, b.p, t), Vector3.Lerp(a.f, b.f, t).normalized),
                        !loop && extra < 2.62f ? extra : 0);
                    sleepers++;
                }
                PutMesh(group, "Rail", rail, "Track_Rail");
                PutMesh(group, "Ties", ties, "Track_Sleeper");
                if (loop) return;
                PutMesh(group, "Ballast", bed, "Track_Ballast", true);
                if (!tieInOnly) Landscape(group, start, end);
                sections++;
            }

            // Schematic valley sections only. V1's terrain tiles remain untouched, including
            // their overlap with the proposed right of way near K8+200. No terrain sculpting.
            static readonly float[] Widths = { -380, -220, -110, -65, -30, -11, 0, 21, 33, 60, 110, 220, 380 };
            static float Land(int s, float x)
            {
                float valley = (float)(Ramp(s, Bridge - 12, Bridge + 12) - Ramp(s, FarBank - 12, FarBank + 12));
                float outside = Mathf.Max(0, Mathf.Abs(x - 5) - 16);
                float ripple = .43f + .13f * Mathf.Sin(s * .006f + x * .042f)
                    + .09f * Mathf.Sin(s * .017f + x * .035f) + .06f * Mathf.Cos(s * .039f + x * .085f);
                return -.65f - 13 * valley + outside * ripple * (1 - .86f * valley);
            }

            void Landscape(Transform parent, int start, int end)
            {
                var ground = new Surface();
                for (int s = start; s < end; s += 5)
                {
                    int next = Math.Min(s + 5, end);
                    Frame a = At(s), b = At(next);
                    for (int j = 1; j < Widths.Length; j++)
                    {
                        float x = Widths[j - 1], y = Widths[j];
                        ground.Face(a.At(x, Land(s, x)), a.At(y, Land(s, y)),
                            b.At(y, Land(next, y)), b.At(x, Land(next, x)), Vector3.up);
                    }
                }
                PutMesh(parent, "Provisional_valley_NOT_DEM", ground, "Grass_Slope", true);
            }

            void BuildBridge()
            {
                // Existing world kit, rail datum y=0. Five native spans, six pier axes.
                var bridge = Node(root.transform, "Songqiao_5x26m_K14600_Draft");
                bridge.localPosition = At(Bridge).p; bridge.localRotation = At(Bridge).Rotation;
                for (int i = 0; i <= Spans; i++)
                {
                    if (i < Spans)
                    {
                        Model(bridge, "WF_Songqiao_Viaduct_Span", $"Arch_{i + 1}", 0, 0, -(i + .5f) * Span);
                        spanCount++;
                    }
                    Model(bridge, "WF_Songqiao_Viaduct_Pier", $"Pier_axis_{i}", 0, 0, -i * Span);
                    pierCount++;
                }
                Box(bridge, "Stream_datum", 0, -10.85f, -65, 152, .36f, 71, "Water_Stream");
                for (int i = 0; i < 2; i++)
                    Box(bridge, "Approach" + i, 0, -4.55f, i == 0 ? 5 : -135, 4.42f, 8.08f, 10, "Granite_Masonry");
            }

            void Station()
            {
                Frame at = At(Stop);
                Transform st = Node(root.transform, "Station_K15");
                st.localPosition = at.p; st.localRotation = at.Rotation;
                var platform = Node(st, "Low_platform_90m", Edge, 0, 0);
                for (int i = 0; i < 9; i++)
                    Model(platform, "WF_Platform_Section_10m", $"Pavers_{i + 1}", 0, 0, i * 10 - 40);
                Hit(platform, new Vector3(2.5f, -.05f, 0), new Vector3(5, Deck + .65f, 90));
                for (int side = -1; side <= 1; side += 2)
                {
                    var ramp = Model(platform, "WF_Platform_Ramp", "End_ramp_" + side, side == 1 ? 0 : 5,
                        0, 45 * side, side == 1 ? 0 : 180);
                    var slope = Node(ramp, "Ramp_surface", 2.5f, -.012f, 2.3f);
                    slope.localRotation = Quaternion.Euler(12.38f, 0, 0);
                    Hit(slope, Vector3.zero, new Vector3(4.82f, .11f, 4.70f));
                    var lever = Model(st, "WF_Switch_Stand_Weighted", "Manual_throw_" + side, 3.45f, -.52f, side * 140);
                    Box(lever, "Pad", 0, -.085f, 0, 1.15f, .17f, 1.50f, "Platform_Concrete", true);
                    Node(st, "Check_blade_" + side, 2.1f, 0, side * 138);
                    for (int i = 0; i < 2; i++)
                    {
                        var lamp = Model(platform, "WF_Prop_StandingLamp", $"Lamp_{side}_{i}",
                            4.45f, Deck, side * (14 + 22 * i));
                        Hit(lamp, new Vector3(0, 1.8f, 0), new Vector3(.24f, 3.6f, .24f));
                    }
                }
                var bench = Model(platform, "WF_Prop_Bench", "Sun_bench", 4.25f, Deck, -4.4f);
                Hit(bench, new Vector3(0, .4f, 0), new Vector3(.52f, .8f, 1.75f));
                Node(bench, "Seat_1", 0, .47f, -.45f);
                Node(bench, "Seat_2", 0, .47f, .45f);
                Round(bench, "Old_tea_sack", -.49f, .275f, .96f, .42f, .55f, "Bamboo_Basket");
                Round(bench, "Sack_tie", -.49f, .585f, .96f, .15f, .09f, "TimberDark");

                // The stock tea pallet has five baskets. EP04 explicitly calls for two loose ones.
                for (int i = 0; i < 2; i++)
                {
                    Transform tea = Node(platform, "Chasao_basket_" + i, 3.15f + i * .78f, Deck, -41.35f - i * .37f);
                    Round(tea, "Split_bamboo", 0, .30f, 0, .61f, .60f, "Bamboo_Basket");
                    for (int j = 0; j < 3; j++)
                        Round(tea, "Hoop_" + j, 0, .07f + .25f * j, 0, .635f, .032f, "TimberDark");
                    Round(tea, "Tea", 0, .607f, 0, .58f, .045f, "Tea_Foliage");
                    Hit(tea, new Vector3(0, .31f, 0), new Vector3(.62f, .62f, .62f));
                }
                Node(platform, "Zisu_platform_cue", .77f, Deck, 1.85f);
                Node(st, "NF5K_station_reference_only", LoopX, 0, 0);
                Node(st, "Incoming_track_sightline", 0, 0, -160);
                Node(st, "Listening_NW", LoopX + 1.5f, .78f, -11).rotation =
                    Quaternion.LookRotation(new Vector3(-1, 0, 1));
                var board = Node(platform, "Retired_station_board", 4, Deck, 10.8f);
                for (int i = -1; i <= 1; i += 2)
                    Box(board, "Post_" + i, 0, .94f, i * 1.08f, .105f, 1.88f, .10f, "TimberDark", true);
                Box(board, "Rust", 0, 1.64f, 0, .11f, .97f, 2.61f, "RoofTileB");
                Box(board, "Enamel", -.066f, 1.64f, 0, .035f, .86f, 2.49f, "White_Paint");
                Label(board, "松  桥", -.089f, 1.72f, 0, .34f, new Color(.10f, .21f, .31f));
                Label(board, "雾 3    K15+000", -.089f, 1.42f, 0, .102f, new Color(.16f, .23f, .29f));
                Weeds(platform);
                Transform house = Node(st, "Abandoned_station", Edge + 5, Deck, 0);
                Building(house);
                OldStationDetails(house, st);
                TreeLine(st);
            }

            void Weeds(Transform platform)
            {
                var plants = new Surface();
                var rng = new System.Random(15004);
                for (int i = 0; i < 310; i++)
                {
                    float z = (float)rng.NextDouble() * 89 - 44.5f;
                    if (Mathf.Abs(z) < 1.4f) continue;
                    float x = i % 4 == 0 ? .17f : 4.82f - .25f * (float)rng.NextDouble();
                    if (i % 7 == 0) { x = 1.2f + .42f * rng.Next(0, 7); z = Mathf.Round(z / .42f) * .42f; }
                    for (int blade = 0; blade < 6; blade++)
                    {
                        float a = (float)rng.NextDouble() * 6.28f;
                        float h = .07f + .32f * (float)rng.NextDouble();
                        Vector3 left = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                        Vector3 tip = left * (.4f * h) + Vector3.up * h;
                        Vector3 bottom = new Vector3(x, Deck - .025f, z) + left * .04f;
                        Vector3 side = Vector3.Cross(Vector3.up, left) * .021f;
                        Vector3 end = bottom + tip;
                        plants.Face(bottom - side, bottom + side, end + side * .08f, end - side * .08f, left);
                        plants.Face(bottom - side, bottom + side, end + side * .08f, end - side * .08f, -left);
                    }
                }
                PutMesh(platform, "Paver_seam_weeds", plants, "MossPatch");
            }

            void OldStationDetails(Transform house, Transform st)
            {
                // Old pump and wall timetable are landmarks in the original Songqiao artwork.
                // Empty, corroded rows avoid inventing live departure times for the abandoned halt.
                var times = Node(house, "Disused_timetable", -.087f, 1.66f, 5.19f);
                Box(times, "Faded_frame", 0, 0, 0, .11f, 1.65f, 1.24f, "TimberDark");
                Box(times, "Paper", -.067f, 0, 0, .032f, 1.52f, 1.1f, "StoneTrim");
                Label(times, "旅客列车时刻表", -.088f, .605f, 0, .113f, new Color(.25f, .16f, .13f));
                for (int i = 0; i < 8; i++)
                    Box(times, "Row_" + i, -.087f, .42f - i * .137f, 0, .007f, .012f, .94f, "Mortar");
                for (int i = -1; i <= 1; i++)
                    Box(times, "Col_" + i, -.087f, -.06f, i * .30f, .008f, .967f, .01f, "Mortar");
                Box(times, "Cancelled", -.094f, 0, 0, .007f, .037f, 1.25f, "RoofTileB")
                    .localRotation = Quaternion.Euler(41, 0, 0);

                var pump = Node(house, "Hand_pump", -.88f, 0, -8.28f);
                Round(pump, "Foot", 0, .051f, 0, .38f, .102f, "Steel_Dark");
                Round(pump, "Iron_column", 0, .618f, 0, .158f, 1.07f, "LampGreen");
                for (int j = 0; j < 3; j++)
                    Round(pump, "Ring_" + j, 0, .18f + .44f * j, 0, .21f, .049f, "Steel_Dark");
                Round(pump, "Spout", -.19f, .83f, 0, .088f, .34f, "LampGreen", true);
                Round(pump, "Spout_lip", -.354f, .768f, 0, .094f, .148f, "LampGreen");
                Box(pump, "Lever", .042f, 1.04f, -.255f, .054f, .067f, .76f, "Steel_Dark")
                    .localRotation = Quaternion.Euler(-17, 0, 0);
                Round(pump, "Base_stone", -.346f, .041f, 0, .48f, .08f, "Granite_Masonry");
                Hit(pump, new Vector3(0, .54f, 0), new Vector3(.36f, 1.08f, .36f));

                // Broken courses of brick under the old whitewash; intentional negative space at the door.
                var brick = new Surface();
                var rng = new System.Random(2074);
                foreach (float center in new[] { -8.35f, -5.31f, -2.25f, 2.00f, 8.26f })
                {
                    for (int j = 0; j < 4; j++)
                    {
                        float y = .46f + .096f * j;
                        for (int k = 0; k < 5 - j; k++)
                        {
                            if (rng.Next(4) == 0) continue;
                            float z = center + .208f * (k - 2) + .102f * j;
                            brick.Face(new Vector3(-.012f, y, z), new Vector3(-.012f, y, z + .199f),
                                new Vector3(-.012f, y + .086f, z + .199f), new Vector3(-.012f, y + .086f, z), Vector3.left);
                        }
                    }
                }
                PutMesh(house, "Weathered_brick", brick, "RoofTileB");
                var rows = Node(st, "Tea_terraces");
                for (int row = 0; row < 4; row++)
                {
                    float x = 22.8f + row * 2.20f;
                    for (int j = -3; j <= 4; j++)
                    {
                        float z = j * 8.18f;
                        float y = Land(Stop - (int)z, x);
                        var tea = Model(rows, "WF_Tea_Row_8m", $"Terrace_{row}_{j}", x, y - .06f, z);
                        float slope = Land(Stop - (int)z - 4, x) - Land(Stop - (int)z + 4, x);
                        tea.localRotation = Quaternion.Euler(-Mathf.Atan2(slope, 8) * Mathf.Rad2Deg, 0, 0);
                    }
                }
            }

            void TreeLine(Transform st)
            {
                var trees = Node(st, "Valley_edge");
                var rng = new System.Random(14004);
                for (int i = 0; i < 33; i++)
                {
                    float z = (i - 16) * 9f;
                    float x = (i % 3 == 0 ? -1 : 1) * (32 + rng.Next(1, 13));
                    float y = Land(Stop - (int)z, x);
                    var tree = Model(trees, i % 4 == 1 ? "WF_Tree_Broadleaf_B" : "WF_Tree_Pine_A",
                        $"Hillside_{i}", x, y - .45f, z, rng.Next(0, 360));
                    tree.localScale *= .72f + .52f * (float)rng.NextDouble();
                }
                for (int i = 0; i < 19; i++)
                {
                    float z = -43 + i * 4.6f;
                    if (Mathf.Abs(z) < 10) continue;
                    var shrub = Model(trees, "WF_Shrub_A", $"Rosebay_{i}", Edge + 5.8f, -.66f, z, rng.Next(0, 360));
                    shrub.localScale *= .9f + .4f * (float)rng.NextDouble();
                }
                for (int i = -2; i <= 2; i++)
                    Model(st, "WF_Prop_TelegraphPole", "Pole_" + i, -4.9f, -.66f, i * 46);
            }

            void Building(Transform house)
            {
                // Weathered ticket hall, slate roof and blue wood doors echo bg/songqiao_station.
                // The EP04 boarding and charred fare-adjustment room take precedence over the old VN still.
                Box(house, "Base", 3.56f, -.62f, 0, 7.12f, 1.24f, 18, "Stone_Block", true);
                Box(house, "Back", 7, 1.7f, 0, .22f, 3.4f, 18, "Plaster_Wall", true);
                for (int side = -1; side <= 1; side += 2)
                {
                    Box(house, "Gable_" + side, 3.55f, 1.7f, side * 8.89f, 7.1f, 3.4f, .22f, "Plaster_Wall", true);
                    Box(house, "Roof_" + side, 3.52f + side * 2.21f, 3.94f, 0, 4.76f, .20f, 19.5f,
                        "Jiangnan_Tile").localRotation = Quaternion.Euler(0, 0, -side * 19.5f);
                    var top = new Surface();
                    top.Face(new Vector3(.10f, 3.3f, side * 8.97f), new Vector3(7, 3.3f, side * 8.97f),
                        new Vector3(3.58f, 4.66f, side * 8.97f), new Vector3(3.46f, 4.66f, side * 8.97f),
                        Vector3.forward * side);
                    PutMesh(house, "Gable_infill_" + side, top, "Plaster_Wall");
                    Box(house, "Door_jamb_" + side, .12f, 1.57f, side * 1.06f, .32f, 3.14f, .18f, "TimberDark", true);
                    Box(house, "Skirting_" + side, .09f, .22f, 5.05f * side, .27f, .44f, 7.9f, "Brick_Masonry", true);
                    Box(house, "Front_" + side, .11f, 1.86f, 5.05f * side, .22f, 2.88f, 7.9f, "Plaster_Wall", true);
                    for (int i = 0; i < 2; i++)
                        Window(house, side * (3.45f + i * 3.48f), side == 1 && i == 0);
                }
                for (int i = -9; i <= 9; i++)
                    Box(house, "Rafter_end_" + i, -.43f, 3.145f, i, .86f, .12f, .11f,
                        "TimberDark").localRotation = Quaternion.Euler(0, 0, 19.5f);
                Box(house, "Ridge", 3.52f, 4.77f, 0, .34f, .25f, 19.75f, "RoofTileB");
                Box(house, "Fascia", -.93f, 3.10f, 0, .14f, .18f, 19.5f, "TimberDark");
                Box(house, "Head", .11f, 2.84f, 0, .26f, .88f, 2.16f, "TimberDark", true);
                Box(house, "Door_plate", -.05f, 2.69f, 0, .06f, .50f, 1.63f, "White_Paint");
                Label(house, "松  桥", -.087f, 2.70f, 0, .34f, new Color(.16f, .22f, .30f));
                // Slid and pried loose on one side; the remaining gap is 1.02 m clear.
                Box(house, "Blue_leaf", .12f, 1.19f, -.51f, .13f, 2.38f, .91f, "PaintBlueDark", true);
                for (int j = 0; j < 4; j++)
                {
                    float z = -.89f + j * .222f;
                    Box(house, "Peeling_" + j, .047f, 1.2f, z, .026f, 2.27f, .192f, "PaintBlue");
                }
                for (int i = 0; i < 3; i++)
                    Box(house, "Pried_board_" + i, -.074f, .44f + i * .65f, -.69f, .093f, .19f, 1.25f,
                        "Timber_Warm").localRotation = Quaternion.Euler(5 - i * 8, 0, 0);
                Node(house, "Door_clearance", .1f, .02f, .46f);
                DispatchDisc(house, "Staff_disc", -.13f, 1.60f, -1.64f, .56f);
                Radio(Node(house, "Broadcast_corner", 5.64f, 0, -7.91f));
                Horn(Node(house, "Platform_horn", -.73f, 2.72f, -5.16f));
                for (int j = 0; j < 12; j++)
                {
                    float x = .49f + j * .56f;
                    Box(house, "Floorboard_" + j, x, .01f, 0, .545f, .02f, 17.7f, "Timber_Warm");
                }
            }

            void Window(Transform house, float z, bool burnt)
            {
                var w = Node(house, burnt ? "Black_glass_fare_room_2074" : "Sealed_window_" + z, -.025f, 1.48f, z);
                Box(w, "Glass", 0, 0, 0, .06f, 1.43f, 1.9f, burnt ? "Tunnel_Void" : "PaintBlueDark");
                for (int i = -1; i <= 1; i++)
                    Box(w, "Mullion_" + i, -.064f, 0, i * .96f, .08f, 1.53f, .092f, "TimberDark");
                for (int i = -1; i <= 1; i += 2)
                    Box(w, "Rail_" + i, -.07f, i * .75f, 0, .135f, .10f, 2.09f, "TimberDark");
                Box(w, "Sill", -.11f, -.855f, 0, .25f, .12f, 2.23f, "StoneTrim");
                if (burnt)
                {
                    Box(w, "Counter_sign", -.086f, 1.094f, 0, .115f, .40f, 1.75f, "LampGreen");
                    Label(w, "补 票 室", -.15f, 1.10f, 0, .23f, new Color(.96f, .85f, .62f));
                    for (int i = -3; i <= 3; i++)
                        Box(w, "Iron_grille_" + i, -.13f, 0, i * .245f, .032f, 1.42f, .028f, "Steel_Dark");
                }
                else
                {
                    for (int i = -2; i <= 2; i++)
                        Box(w, "Plank_" + i, -.128f, i * .282f, .015f * i, .056f, .253f, 2.19f,
                            i % 2 == 0 ? "Timber_Warm" : "TimberDark").localRotation = Quaternion.Euler(i * 1.35f, 0, 0);
                    Box(w, "Brace", -.176f, 0, 0, .061f, .145f, 2.43f,
                        "Timber_Warm").localRotation = Quaternion.Euler(z > 0 ? -32 : 32, 0, 0);
                }
            }

            void DispatchDisc(Transform p, string name, float x, float y, float z, float size)
            {
                Transform t = Node(p, name, x, y, z);
                Box(t, "Grip", 0, -.50f * size, 0, .07f * size, .90f * size, .095f * size, "TimberDark");
                Round(t, "Rust_ring", 0, 0, 0, size, size * .10f, "RoofTileB", true);
                Round(t, "Violet_rim", -.055f * size, 0, 0, size * .938f, size * .03f, "Zisu", true);
                Round(t, "Aged_white", -.076f * size, 0, .012f * size, size * .777f, size * .028f, "White_Paint", true);
            }

            void Radio(Transform p)
            {
                // A single step from the warm-pipe grate, not a second sign pasted on the facade.
                Box(p, "Iron_case", 0, .76f, 0, .77f, 1.48f, 1.07f, "LampGreen", true);
                Box(p, "Face_plate", -.408f, .82f, 0, .052f, 1.13f, .94f, "TinPatch");
                Box(p, "Scale", -.445f, 1.224f, 0, .033f, .145f, .70f, "Tunnel_Void");
                for (int i = -6; i <= 6; i++)
                    Box(p, "KHz_" + i, -.468f, 1.22f, .045f * i, .008f, i % 3 == 0 ? .072f : .035f,
                        .008f, "StoneTrim");
                for (int i = 0; i < 6; i++)
                    Box(p, "Vent_" + i, -.447f, .36f + i * .045f, 0, .022f, .018f, .7f, "Steel_Dark");
                Round(p, "Brass_bezel", -.451f, .855f, 0, .44f, .067f, "Bamboo_Basket", true);
                Round(p, "Oversized_button", -.518f, .855f, 0, .346f, .115f, "Steel_Dark", true);
                Box(p, "Index", -.582f, .98f, 0, .014f, .062f, .018f, "White_Paint");
                Node(p, "Zisu_button_cue", -.56f, 1.034f, 0);
                Box(p, "Portable_battery", -.28f, .213f, 1.18f, .62f, .385f, .42f, "Steel_Dark", true);
                for (int i = -1; i <= 1; i += 2)
                {
                    Round(p, "Terminal_" + i, -.28f + i * .20f, .43f, 1.18f, .06f, .05f,
                        i == 1 ? "RoofTileB" : "White_Paint");
                    var lead = Box(p, "Lead_" + i, -.28f + i * .20f, .54f, .86f, .017f, .017f, .68f,
                        i == 1 ? "RoofTileB" : "Steel_Dark");
                    lead.localRotation = Quaternion.Euler(17, 0, 0);
                }
                var vent = Node(p, "Warm_pipe_grate", -1.64f, .22f, -.827f);
                Box(vent, "Dark", 0, 0, 0, .85f, .38f, .055f, "Tunnel_Void");
                for (int i = -4; i <= 4; i++)
                    Box(vent, "Bar_" + i, i * .094f, 0, .033f, .021f, .4f, .025f, "Steel_Dark");
                for (int i = -1; i <= 1; i += 2)
                    Box(vent, "Lip_" + i, 0, .20f * i, .033f, .91f, .04f, .052f, "TinPatch");
                Node(vent, "Zisu_before_broadcast", 0, -.18f, .15f);
                DispatchDisc(vent, "Bottlecap_scale_study", -.30f, -.12f, .092f, .067f);
                var lamp = Node(p, "Preview_bounce", -1.7f, 2.4f, 1).gameObject.AddComponent<Light>();
                lamp.type = LightType.Point; lamp.range = 6.5f; lamp.intensity = 1.65f;
                lamp.color = new Color(1, .84f, .66f); lamp.shadows = LightShadows.None;
            }

            void Horn(Transform p)
            {
                Box(p, "Bracket", 0, .22f, 0, .05f, .46f, .066f, "Steel_Dark");
                Round(p, "Driver", 0, 0, 0, .22f, .36f, "LampGreen", true);
                var cone = new Surface();
                for (int i = 0; i < 24; i++)
                {
                    float a = i * Mathf.PI / 12, b = (i + 1) * Mathf.PI / 12;
                    var u = new Vector3(0, Mathf.Cos(a), Mathf.Sin(a));
                    var v = new Vector3(0, Mathf.Cos(b), Mathf.Sin(b));
                    Vector3 stem = Vector3.left * .15f, lip = Vector3.left * .68f;
                    for (int side = -1; side <= 1; side += 2)
                        cone.Face(stem + .10f * u, stem + .10f * v, lip + .31f * v, lip + .31f * u, u * side);
                }
                PutMesh(p, "PA_horn", cone, "TinPatch");
            }

            static Transform Node(Transform parent, string name, float x = 0, float y = 0, float z = 0)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent, false); t.localPosition = new Vector3(x, y, z);
                return t;
            }

            static void Hit(Transform parent, Vector3 center, Vector3 size)
            {
                var hit = parent.gameObject.AddComponent<BoxCollider>();
                hit.center = center; hit.size = size;
            }

            Material Mat(string token)
            {
                if (palette.TryGetValue(token, out Material mat)) return mat;
                if (token == "Zisu")
                {
                    mat = new Material(Mat("PaintBlue")) { name = "Zisu_rim_preview", hideFlags = HideFlags.DontSave };
                    generated.Add(mat);
                    mat.SetColor(mat.HasProperty("_BaseColor") ? "_BaseColor" : "_Color", new Color(.43f, .20f, .57f));
                }
                else
                {
                    string path = Materials + token + ".mat";
                    mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (!mat || !mat.shader || mat.shader.name == "Hidden/InternalErrorShader")
                        throw new InvalidOperationException("Songqiao: missing or broken project material " + path);
                }
                palette.Add(token, mat);
                return mat;
            }

            Transform Model(Transform parent, string key, string name, float x, float y, float z, float yaw = 0)
            {
                string path = Kit + key + ".fbx";
                GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!source) throw new InvalidOperationException("Missing required Songqiao model: " + path);
                required.Add(path);
                var instance = Object.Instantiate(source, parent, false);
                instance.name = name;
                instance.transform.localPosition = new Vector3(x, y, z);
                instance.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                var renderers = instance.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) throw new InvalidOperationException("Empty FBX: " + path);
                foreach (var r in renderers)
                {
                    var mats = r.sharedMaterials;
                    for (int j = 0; j < mats.Length; j++)
                    {
                        string slot = mats[j] ? mats[j].name.Replace(" (Instance)", "").Trim() : "";
                        int suffix = slot.LastIndexOf('.');
                        if (suffix > 0 && int.TryParse(slot.Substring(suffix + 1), out _)) slot = slot.Substring(0, suffix);
                        if (!slot.StartsWith("Mat_", StringComparison.Ordinal))
                            throw new InvalidOperationException("Unknown material slot in " + path + ": " + slot);
                        mats[j] = Mat(slot.Substring(4) switch
                        {
                            "Granite" => "Granite_Masonry", "Concrete" => "Platform_Concrete",
                            "Timber" => "Timber_Warm", "Bamboo" => "Bamboo_Basket", "LampWarm" => "Lamp_Warm",
                            "Pine" => "Pine_Needle", "BroadleafDark" => "Broadleaf_Dark", "RockGorge" => "Rock_Gorge",
                            "Tea" => "Tea_Foliage", "TeaDark" => "Tea_Foliage_Dark", "Steel" => "Steel_Dark", "WhitePaint" => "White_Paint",
                            "RedSignal" => "Red_Signal", "Tactile" => "Tactile_Yellow", _ => slot.Substring(4)
                        });
                    }
                    r.sharedMaterials = mats;
                }
                return instance.transform;
            }

            void PutMesh(Transform parent, string name, Surface surface, string material, bool solid = false)
            {
                var mesh = surface.Bake("Songqiao_" + name);
                generated.Add(mesh);
                Transform t = Node(parent, name);
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Mat(material);
                if (solid) t.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
            }

            Transform Shape(Transform parent, PrimitiveType type, string name, Vector3 position, Vector3 size,
                string material, bool solid)
            {
                var o = GameObject.CreatePrimitive(type);
                o.name = name; o.transform.SetParent(parent, false);
                o.transform.localPosition = position; o.transform.localScale = size;
                o.GetComponent<Renderer>().sharedMaterial = Mat(material);
                if (!solid)
                {
                    // Disable immediately to keep transient detail out of the picking/physics pass.
                    var hit = o.GetComponent<Collider>();
                    hit.enabled = false;
                    if (Application.isPlaying) Object.Destroy(hit); else Object.DestroyImmediate(hit);
                }
                return o.transform;
            }

            Transform Box(Transform parent, string name, float x, float y, float z, float w, float h, float d,
                string mat, bool solid = false) =>
                Shape(parent, PrimitiveType.Cube, name, new Vector3(x, y, z), new Vector3(w, h, d), mat, solid);

            Transform Round(Transform parent, string name, float x, float y, float z, float width, float height,
                string mat, bool axial = false)
            {
                var obj = Shape(parent, PrimitiveType.Cylinder, name, new Vector3(x, y, z),
                    new Vector3(width, height / 2, width), mat, false);
                if (axial) obj.localRotation = Quaternion.Euler(0, 0, 90);
                return obj;
            }

            void Label(Transform parent, string words, float x, float y, float z, float height, Color color, float yaw = 90f)
            {
                if (!lettering) lettering = AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/MiSans-Regular.ttf");
                if (!lettering) { Warn("MiSans missing; review station lettering after import."); return; }
                Transform t = Node(parent, words, x, y, z);
                t.localRotation = Quaternion.Euler(0, yaw, 0);
                var label = t.gameObject.AddComponent<TextMesh>();
                label.font = lettering; label.fontSize = 80; label.characterSize = height * 10f / label.fontSize;
                label.anchor = TextAnchor.MiddleCenter; label.alignment = TextAlignment.Center;
                label.color = color; label.text = words; label.GetComponent<Renderer>().sharedMaterial = lettering.material;
            }

            public void Check()
            {
                if (tieInOnly) { CheckTieIn(); return; }
                if (Vector3.Distance(root.transform.position, anchor) > .001f ||
                    Vector3.Dot(-root.transform.forward, tangent) < .99999f ||
                    Math.Abs(distance - (End - Join)) > .10 || sections != (End - Join + 249) / 250 ||
                    spanCount != Spans || pierCount != Spans + 1 || Offset(LoopIn) != 0 || Offset(LoopOut) != 0 ||
                    Mathf.Abs(Offset(Stop) - LoopX) > .001f || Edge - Offset(Stop) < 2.149f)
                    throw new InvalidOperationException("Songqiao route or approach validation failed.");
                Transform station = root.transform.Find("Station_K15");
                if (!station || !station.Find("Low_platform_90m/Sun_bench") ||
                    !station.Find("Abandoned_station/Black_glass_fare_room_2074") ||
                    !station.Find("Abandoned_station/Broadcast_corner/Oversized_button") ||
                    !station.Find("Abandoned_station/Broadcast_corner/Warm_pipe_grate/Bottlecap_scale_study") ||
                    !station.Find("Abandoned_station/Staff_disc"))
                    throw new InvalidOperationException("Missing EP04 blocking points.");
                int conflicts = 0;
                foreach (var terrain in Terrain.activeTerrains)
                {
                    if (!terrain || !terrain.terrainData) continue;
                    var origin = terrain.transform.position;
                    var size = terrain.terrainData.size;
                    foreach (var world in groundChecks)
                    {
                        Vector3 p = world - origin;
                        if (p.x >= 0 && p.z >= 0 && p.x <= size.x && p.z <= size.z &&
                            terrain.SampleHeight(world) + origin.y > world.y - .5f) conflicts++;
                    }
                }
                if (conflicts != 0)
                    Warn($"{conflicts} active terrain samples above formation at 40 m spacing; do not promote this draft.");
                Debug.Log($"[Songqiao draft] K8+000 to K15+000 = 7.0 km; cut K8+200. Drawn {distance:F1} m " +
                    $"including {End - Stop} m station tail; {sections} sections, {sleepers} sleepers, " +
                    $"{spanCount} native spans / {pierCount} pier axes, {required.Count} FBX kinds. " +
                    "Proposed route and relief only. No dispatch, train path, scripted event or terrain edits.", root);
            }
        }
    }
}
#endif
