#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using RailwayRenaissance.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>
    /// Day 30 visual blocking beside the K5+200 culvert. This is the advertising
    /// road to 乌金岭, NOT the K23 station. No colliders, save fields or day triggers.
    /// Build once in the loaded corridor, scrub with SetProgress, then Clear.
    /// </summary>
    public static class WFSandAdHillDay30Preview
    {
        const string Menu = "Railway/World/Wufeng Chapter Drafts/Day 30 - 乌金岭广告车/";
        const string Name = "WF_CH01_Day30_AdHill_K5200";
        const string Slogan = "廉价出行新时代"; // post_001_first_sand.json
        const float Verge = 2.55f;
        const int Steps = 108; // per cubic
        const int N = Steps * 4;
        static readonly Vector3 Y = Vector3.up;
        static readonly List<Object> owned = new();
        static readonly List<Transform> hubs = new();
        static readonly Vector3[] path = new Vector3[N + 1], across = new Vector3[N + 1];
        static readonly float[] length = new float[N + 1];
        static GameObject root;
        static Transform truck;
        static Vector3 origin, along, uphill;
        static TerrainData dem;
        static Vector3 tileOrigin;
        static byte[] raw;
        static Font font;
        static Material lettering;
        static Material asphalt, concrete, wall, turf, grit, rubber, steel, alloy, cream, orange, yellow, glass, ink;
        static double started;

        [MenuItem(Menu + "1 进入走廊后布景", true)]
        static bool CanBuild() => EditorApplication.isPlaying && !WufengSite.Building;

        [MenuItem(Menu + "1 进入走廊后布景")]
        public static void Place()
        {
            var scene = SceneManager.GetSceneByName("WufengCorridor_V1");
            if (!CanBuild() || !scene.IsValid() || !scene.isLoaded)
                throw new InvalidOperationException("请在雾峰走廊 Play 中等待场景就绪。");
            foreach (var go in scene.GetRootGameObjects())
            {
                var a = go.GetComponentInChildren<RailwayCorridorAlignment>();
                if (!a) continue;
                Build(a);
                GoTo(.32f, 1);
                return;
            }
            throw new InvalidOperationException("当前场景缺少雾峰线路。");
        }

        [MenuItem(Menu + "2 涵洞与山路")]
        public static void Overview() => GoTo(.66f, 0);
        [MenuItem(Menu + "3 车身近景")]
        public static void Detail() => GoTo(.32f, 1);
        [MenuItem(Menu + "4 山顶回头弯")]
        public static void Bend() => GoTo(.76f, 2);
        [MenuItem(Menu + "5 演示上山行程")]
        public static void Climb()
        {
            GoTo(0, 1);
            started = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
        }
        [MenuItem(Menu + "2 涵洞与山路", true)]
        [MenuItem(Menu + "3 车身近景", true)]
        [MenuItem(Menu + "4 山顶回头弯", true)]
        [MenuItem(Menu + "5 演示上山行程", true)]
        [MenuItem(Menu + "6 移除预览", true)]
        static bool HasPreview() => root && truck;

        static void Tick()
        {
            if (!HasPreview()) { Clear(); return; }
            float u = Mathf.Clamp01((float)(EditorApplication.timeSinceStartup - started) / 32f);
            GoTo(Mathf.SmoothStep(0, 1, u), 1, true);
            if (u >= 1) EditorApplication.update -= Tick;
        }

        static void GoTo(float t, int shot, bool running = false)
        {
            if (!running) EditorApplication.update -= Tick;
            SetProgress(t);
            var view = SceneView.lastActiveSceneView;
            if (!view) return;
            Pose(shot, out var eye, out var look, out _);
            view.LookAt(look, Quaternion.LookRotation(look - eye, Y), Vector3.Distance(eye, look) * .49f, false, true);
            view.Repaint();
        }

        static void OnMode(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode || state == PlayModeStateChange.ExitingEditMode) Clear();
        }
        static void OnUnload(Scene scene)
        {
            if (!root || root.scene == scene) Clear();
        }

        [MenuItem(Menu + "6 移除预览")]
        public static void Clear()
        {
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnMode;
            AssemblyReloadEvents.beforeAssemblyReload -= Clear;
            SceneManager.sceneUnloaded -= OnUnload;
            if (root) Object.DestroyImmediate(root);
            foreach (var o in owned) if (o) Object.DestroyImmediate(o);
            Font.textureRebuilt -= RebindAtlas;
            lettering = null;
            owned.Clear();
            hubs.Clear();
            root = null;
            truck = null;
            raw = null;
            dem = null;
        }

        public static GameObject Build(RailwayCorridorAlignment alignment)
        {
            if (!alignment || !alignment.gameObject.scene.isLoaded || Math.Abs(alignment.CulvertS - 5200) > .01 ||
                alignment.RangeEnd < 5370 || alignment.RangeStart > 5200)
                throw new ArgumentException("Day 30 预览需要包含 K5+200 涵洞的雾峰线路。", nameof(alignment));
            if (!EditorApplication.isPlaying && !Application.isBatchMode)
                throw new InvalidOperationException("请在 Play 模式中预览，不要把临时预览写入正式场景。");
            Clear();
            var scene = alignment.gameObject.scene;
            try
            {
                var cul = alignment.SampleAt(alignment.CulvertS);
                origin = cul.Position;
                along = Vector3.ProjectOnPlane(cul.Forward, Y).normalized;
                uphill = cul.Right;
                // The switchback uses the straight K5+060..K5+440 segment.
                if (Vector3.Distance(alignment.SampleAt(5365).Position, origin + along * 165 + Y * .66f) > .35f)
                    throw new InvalidOperationException("K5+200 后线路已变更，需重新校核坡道。");
                bool localTerrain = BindTerrain(scene);
                InitMaterials();
                Plan();
                root = new GameObject(Name) { hideFlags = HideFlags.DontSave };
                SceneManager.MoveGameObjectToScene(root, scene);
                root.transform.position = origin;
                if (!localTerrain) BuildSlope();
                BuildRoad();
                BuildTruck();
                SetProgress(.32f);
                if (root.GetComponentInChildren<Collider>(true)) throw new InvalidOperationException("Unexpected preview collider.");
                EditorApplication.playModeStateChanged += OnMode;
                AssemblyReloadEvents.beforeAssemblyReload += Clear;
                SceneManager.sceneUnloaded += OnUnload;
                Debug.Log($"[WF_DAY30] K5+200 | {(localTerrain ? "场景地形" : "独立 DEM 地形")} | {length[N]:F1} m | 最高处相对轨面 {MaxHeight():F1} m | 无剧情触发");
                return root;
            }
            catch { Clear(); throw; }
        }

        static bool BindTerrain(Scene scene)
        {
            foreach (var go in scene.GetRootGameObjects())
            foreach (var t in go.GetComponentsInChildren<Terrain>())
            {
                if (!t.terrainData || !t.isActiveAndEnabled) continue;
                var p = origin - t.transform.position;
                var size = t.terrainData.size;
                if (p.x < 0 || p.z < 0 || p.x > size.x || p.z > size.z) continue;
                dem = t.terrainData;
                tileOrigin = t.transform.position;
                return true;
            }
            // Isolated capture: read the actual 513², little-endian 16-bit corridor source.
            const string folder = "Assets/Models/World/Terrain_8km/";
            tileOrigin = new Vector3(2000, -20, -4000);
            dem = AssetDatabase.LoadAssetAtPath<TerrainData>(folder + "TerrainData_Tile_1_-2.asset");
            if (!dem)
            {
                raw = File.ReadAllBytes(folder + "Tile_1_-2_DEM.raw");
                if (raw.Length != 513 * 513 * 2) throw new InvalidDataException("Unexpected K5+200 terrain tile.");
            }
            return false;
        }

        static float Ground(Vector3 p)
        {
            var v = p + origin - tileOrigin;
            var size = dem ? dem.size : new Vector3(2000, 240, 2000);
            if (v.x < 0 || v.z < 0 || v.x > size.x || v.z > size.z)
                throw new InvalidOperationException("K5+200 出界：不使用平地代替山坡。");
            if (dem) return tileOrigin.y + dem.GetInterpolatedHeight(v.x / size.x, v.z / size.z) - origin.y;
            float x = v.x * (512f / size.x), z = v.z * (512f / size.z);
            int i = Mathf.Min(511, (int)x), j = Mathf.Min(511, (int)z);
            float Read(int a, int b)
            {
                int k = 2 * (b * 513 + a);
                return raw[k] + 256 * raw[k + 1];
            }
            float lo = Mathf.Lerp(Read(i,j), Read(i+1,j), x-i), hi = Mathf.Lerp(Read(i,j+1), Read(i+1,j+1), x-i);
            return tileOrigin.y + Mathf.Lerp(lo,hi,z-j) * (size.y / 65535f) - origin.y;
        }

        // S relative to culvert / +Right. The stream curves only beyond R45.
        // A climbing traverse, then one returning bend behind the existing trees.
        static void Plan()
        {
            Vector2[] knots = {
                new(11,11), new(22,13), new(26,20), new(42,22),
                new(58,24), new(103,27), new(121,31),
                new(139,35), new(160,36), new(161,51),
                new(162,66), new(128,66), new(115,68)
            };
            for (int i = 0; i <= N; ++i)
            {
                int part = Mathf.Min(3, i / Steps), k = 3 * part;
                float t = i / (float)Steps - part, u = 1 - t;
                var p = u*u*u*knots[k] + 3*u*u*t*knots[k+1] + 3*u*t*t*knots[k+2] + t*t*t*knots[k+3];
                if (p.y < 10 || p.x < 10) throw new InvalidDataException("K5+200: rail or creek encroachment.");
                path[i] = along * p.x + uphill * p.y;
                if (i > 0) length[i] = length[i-1] + Vector3.Distance(path[i],path[i-1]);
            }
            // Preserve the DEM: the upper edge dictates grade, stone cribbing
            // carries the downhill edge. Constrain the profile in both directions.
            for (int i = 0; i <= N; ++i)
            {
                across[i] = Vector3.Cross(Y,path[Mathf.Min(i+1,N)]-path[Mathf.Max(0,i-1)]).normalized;
                float top = float.NegativeInfinity;
                for (int k = -5; k <= 5; k++) top = Mathf.Max(top, Ground(path[i] + across[i] * (k * Verge / 5)));
                path[i].y = top + .17f;
                if (i > 0) path[i].y = Mathf.Max(path[i].y, path[i-1].y - .055f * (length[i]-length[i-1]));
            }
            for (int i = N-1; i >= 0; --i)
                path[i].y = Mathf.Max(path[i].y, path[i+1].y - .12f * (length[i+1]-length[i]));
            // Round vertical creases without digging into the hill.
            for (int pass = 0; pass < 8; pass++)
            for (int i = 1; i < N; i++)
            {
                float a = (length[i]-length[i-1]) / (length[i+1]-length[i-1]);
                path[i].y = Mathf.Max(path[i].y, Mathf.Lerp(path[i-1].y,path[i+1].y,a));
            }
            float fill = 0;
            for (int i = 0; i <= N; ++i)
            {
                if (i > 0 && Mathf.Abs(path[i].y-path[i-1].y) > .122f*(length[i]-length[i-1]))
                    throw new InvalidDataException("坡道纵坡超出预览包络。");
                foreach (float side in new[] {-Verge,0,Verge})
                {
                    var p = path[i] + across[i] * side;
                    float depth = p.y - Ground(p);
                    if (depth < .05f) throw new InvalidDataException("路面穿入地形。");
                    fill = Mathf.Max(fill,depth);
                }
            }
            if (fill > 4.5f || MaxHeight() < 10f) throw new InvalidDataException("山坡高程与现有雾峰 DEM 不符。");
        }

        static float MaxHeight()
        {
            float peak = float.NegativeInfinity;
            foreach (var p in path) peak = Mathf.Max(peak,p.y);
            return peak;
        }

        static Vector3 At(float metres)
        {
            if (metres <= 0) return path[0];
            if (metres >= length[N]) return path[N];
            int i = Array.BinarySearch(length,metres);
            if (i >= 0) return path[i];
            i = ~i;
            return Vector3.Lerp(path[i-1],path[i],Mathf.InverseLerp(length[i-1],length[i],metres));
        }

        public static void SetProgress(float progress)
        {
            if (!HasPreview()) throw new InvalidOperationException("Place the Day 30 draft first.");
            // Bisect the axle points, rather than letting either end of the truck
            // float over the brow. One metre of spare road outside each bumper.
            float d = Mathf.Lerp(4f,length[N]-4f,progress);
            var front = At(d+1.62f);
            var rear = At(d-1.62f);
            truck.localPosition = (front+rear)*.5f + Y*.005f;
            truck.localRotation = Quaternion.LookRotation(front-rear,Y);
            // On a curve the two wheel tracks meet the slope at different
            // distances. Resolve each contact in the road frame, without raycasts.
            const float radius = .415f;
            var roll = Quaternion.AngleAxis(d/radius*Mathf.Rad2Deg,Vector3.right);
            foreach (var h in hubs)
            {
                var axle = h.localPosition;
                axle.y = radius;
                float s = d+axle.z;
                var tangent = At(s+.25f)-At(s-.25f);
                var forward = Vector3.ProjectOnPlane(tangent,Y).normalized;
                var center = truck.localPosition+truck.localRotation*axle;
                float shift = Vector3.Dot(center-At(s),forward);
                var normal = Vector3.Cross(tangent,Vector3.Cross(Y,tangent)).normalized;
                axle.y += At(s+shift).y+radius/normal.y-center.y-.002f;
                h.localPosition = axle;
                h.localRotation = roll;
            }
        }

        static void Pose(int shot, out Vector3 eye, out Vector3 look, out float fov)
        {
            var p = truck.position;
            if (shot == 0)
            {
                eye = origin + along*63 - uphill*98 + Y*54;
                look = origin + along*68 + uphill*22 + Y*7;
                fov = 44;
            }
            else if (shot == 2)
            {
                eye = origin + along*182 + uphill*26 + Y*31;
                look = origin + along*150 + uphill*46 + Y*17;
                fov = 38;
            }
            else
            {
                eye = p + truck.right*7.9f + truck.forward*4.1f + Y*4.10f;
                look = p + Y*1.64f - truck.forward*.28f;
                fov = 34;
            }
        }

        /// <summary>Point only a supplied review camera; never takes over the player's camera.</summary>
        public static void Frame(Camera camera, int shot)
        {
            if (!camera || !HasPreview()) throw new InvalidOperationException("Preview or review camera missing.");
            Pose(shot, out var eye, out var target, out var fov);
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target-eye,Y));
            camera.orthographic = false;
            camera.fieldOfView = fov;
        }

        static T Own<T>(T value) where T : Object
        {
            value.hideFlags = HideFlags.HideAndDontSave;
            owned.Add(value);
            return value;
        }

        static void InitMaterials()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("Missing URP/Lit.");
            Material Paint(string label, int rgb, float metal = 0f, float smooth = .25f)
            {
                var m = Own(new Material(shader) { name = "D30_" + label });
                m.SetColor("_BaseColor", new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255));
                m.SetFloat("_Metallic",metal);
                m.SetFloat("_Smoothness",smooth);
                return m;
            }
            Material Mat(string name, int fallback)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/World/Wufeng_" + name + ".mat");
                return m && m.shader && m.shader.isSupported ? m : Paint(name,fallback);
            }
            asphalt = Mat("Asphalt_Village",0x57595a);
            concrete = Mat("Platform_Concrete",0x988d7c);
            wall = Mat("Granite_Masonry",0x746658);
            turf = Own(new Material(Mat("Grass_Slope",0x708343)));
            turf.SetColor("_BaseColor",new Color(.64f,.57f,.52f));
            grit = Mat("Dirt_Road",0x9b8869);
            rubber = Paint("Tyre",0x25212a);
            steel = Paint("Pewter",0x36414a,.47f,.38f);
            alloy = Paint("Satin",0xb9bbb0,.33f,.39f);
            cream = Paint("Ceramic",0xfff2d0,.06f,.38f);
            orange = Paint("Vermilion",0xd24521,.14f,.42f);
            yellow = Paint("Saffron",0xffb21e,.1f,.35f);
            glass = Paint("Glass",0x315768,.35f,.77f);
            ink = Paint("Indigo",0x102e3c);
            font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/MiSans-Semibold.ttf");
            if (!font) throw new InvalidOperationException("需要工程中的 MiSans-Semibold。");
            // The default GUI font ignores depth. A clipped 3D material keeps the
            // far side of the advertising box from reading through the near side.
            lettering = Paint("SignInk",0xfffcdf);
            lettering.SetColor("_EmissionColor",new Color(1.07f,.94f,.74f));
            lettering.EnableKeyword("_EMISSION");
            lettering.SetFloat("_AlphaClip",1f);
            lettering.SetFloat("_Cutoff",.43f);
            lettering.EnableKeyword("_ALPHATEST_ON");
            lettering.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            font.RequestCharactersInTexture("乌金岭沙能"+Slogan,96);
            RebindAtlas(font);
            Font.textureRebuilt += RebindAtlas;
        }

        static void RebindAtlas(Font changed)
        {
            if (changed == font && lettering && font && font.material)
                lettering.SetTexture("_BaseMap",font.material.mainTexture);
        }

        static Transform Node(Transform parent, string label, Vector3 p)
        {
            var node = new GameObject(label) { hideFlags = HideFlags.DontSave }.transform;
            node.SetParent(parent,false);
            node.localPosition = p;
            return node;
        }

        static Transform Part(Transform parent, string label, Vector3 p, Vector3 size, Material mat, Vector3 angles = default, bool round = false)
        {
            var t = Node(parent,label,p);
            t.localRotation = Quaternion.Euler(angles);
            var mesh = Resources.GetBuiltinResource<Mesh>(round ? "Cylinder.fbx" : "Cube.fbx");
            if (!mesh) throw new InvalidOperationException("Missing built-in mesh: " + label);
            // Cylinder.fbx can have a diameter of two, unlike a primitive
            // with a baked 0.5 scale. Always use real metre dimensions.
            var span = mesh.bounds.size;
            t.localScale = new Vector3(size.x/span.x, size.y*(round ? 2f : 1f)/span.y, size.z/span.z);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return t;
        }

        // Each strip shares vertices along the road. UVs are in metres so the
        // same asphalt and masonry repeat at the existing village material scale.
        static void Strip(Transform parent, string label, Material mat, int rows, int cols,
                          Func<int,int,Vector3> point, float repeat = 1f)
        {
            var v = new Vector3[(rows+1)*(cols+1)];
            var uv = new Vector2[v.Length];
            var tri = new int[rows*cols*6];
            int t = 0, stride = cols + 1;
            for (int i = 0; i <= rows; i++)
            for (int j = 0; j <= cols; j++)
            {
                int a = i*stride+j, b = a+stride;
                v[a] = point(i,j);
                float s = i > 0 ? uv[a-stride].y + Vector3.Distance(v[a],v[a-stride])/repeat : 0;
                float u = j > 0 ? uv[a-1].x + Vector3.Distance(v[a],v[a-1])/repeat : 0;
                uv[a] = new Vector2(u,s);
                if (i == rows || j == cols) continue;
                tri[t++] = a; tri[t++] = b; tri[t++] = b+1;
                tri[t++] = a; tri[t++] = b+1; tri[t++] = a+1;
            }
            var mesh = Own(new Mesh { name = label, vertices = v, uv = uv, triangles = tri });
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var node = Node(parent,label,Vector3.zero);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            node.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        static void BuildSlope()
        {
            Strip(root.transform,"K5200 真高程 · 独立预览地形",turf,109,186,(i,j) =>
            {
                var p = along*(2*j-100) + uphill*(2*i-112);
                p.y = Ground(p);
                return p;
            },.75f);
            BuildIsolatedContext();
        }

        // In an empty review scene bring back the original box culvert and the
        // river bend, with a short purely visual segment of the tangent. Never
        // duplicate tracks, trees or water when placed in the actual corridor.
        static void BuildIsolatedContext()
        {
            var set = Node(root.transform,"独立取景 · 涵洞与林带",Vector3.zero);
            var bark = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/World/Wufeng_Bark.mat");
            var leaves = Own(new Material(turf));
            leaves.SetColor("_BaseColor",new Color(.42f,.52f,.45f));
            var river = Own(new Material(glass));
            river.SetColor("_BaseColor",new Color(.25f,.52f,.56f));
            void Model(string id,Vector3 p,Quaternion q,float scale,Material surface)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/World/WF_"+id+".fbx");
                if (!prefab || prefab.GetComponentInChildren<Collider>(true)) return;
                var t = Object.Instantiate(prefab,set,false).transform;
                t.localPosition = p;
                t.localRotation = q;
                t.localScale *= scale;
                foreach (var renderer in t.GetComponentsInChildren<MeshRenderer>())
                {
                    var parts = renderer.sharedMaterials;
                    for (int i=0;i<parts.Length;i++)
                        parts[i] = bark && parts[i] && parts[i].name.Contains("Bark") ? bark : surface;
                    renderer.sharedMaterials = parts;
                }
            }
            Model("Cement_Culvert",Vector3.zero,Quaternion.LookRotation(-along,Y),1,concrete);
            Strip(set,"涵洞溪流",river,184,1,(i,j) =>
            {
                float r = i-88f;
                float bend = 55*Mathf.Sin(r*.0055f)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(45,180,Mathf.Abs(r)));
                var p = uphill*r + along*bend;
                p.y = Mathf.Lerp(-3.13f,Ground(p)+.29f,Mathf.InverseLerp(5,14,Mathf.Abs(r)));
                return p + along*((j-.5f)*3.75f);
            });
            // Match the real +4 per mille railway and 1.50 m rail centre span.
            var rail = Node(set,"K5+200 参照段",along*57.5f+Y*.23f);
            rail.localRotation = Quaternion.LookRotation(along+.004f*Y,Y);
            Part(rail,"道床",new(0,-.535f,0),new(3.28f,.31f,215),grit);
            for(int s=-106;s<=106;s++)
                Part(rail,"轨枕",new(0,-.282f,s),new(2.6f,.219f,.28f),steel);
            foreach (int side in new[]{-1,1})
                Part(rail,"轨顶",new(.75f*side,-.086f,0),new(.075f,.172f,215),alloy);
            var random = new System.Random(520030);
            float Between(float lo,float hi) => Mathf.Lerp(lo,hi,(float)random.NextDouble());
            for (int n=0;n<185;n++)
            {
                float s=Between(10,210), r=Between(19,94);
                var p = along*s+uphill*r;
                bool close=false;
                for(int i=0;i<=N;i+=4)
                    if (Vector3.ProjectOnPlane(p-path[i],Y).sqrMagnitude<42) { close=true; break; }
                if (close) continue;
                p.y=Ground(p)-.23f;
                var q=Quaternion.Euler(0,Between(0,360),0);
                bool tall=r>73 || s<30 || (s<111 && r>52);
                Model(tall ? "Tree_Pine_A" : (n%4==0 ? "Rock_Outcrop_A" : "Shrub_B"),
                      p,q,Between(.74f,1.55f),!tall && n%4==0 ? wall : leaves);
            }
        }

        static void BuildRoad()
        {
            var road = Node(root.transform,"乌金岭方向 · 挂壁公路",Vector3.zero);
            const float half = 2.13f;
            Vector3 Edge(int i,float offset) => path[i]+across[i]*offset;
            Strip(road,"旧沥青面层",asphalt,N,2,(i,j) => Edge(i,(j-1)*half),3.2f);
            foreach (int sign in new[] {-1,1})
            {
                float Width(int j,float a,float b) => sign*((j == 0) == (sign > 0) ? a : b);
                Strip(road,"碎石肩",grit,N,1,(i,j) => Edge(i,Width(j,half,Verge)),1.4f);
                Strip(road,"白漆边线",cream,N,1,(i,j) => Edge(i,Width(j,1.89f,1.965f))+Y*.012f);
                Vector3 Toe(int i)
                {
                    var p = Edge(i,sign*Verge);
                    float fill = p.y-Ground(p);
                    var toe = p+across[i]*(sign*Mathf.Min(.72f,fill*.22f));
                    toe.y = Mathf.Min(p.y-.06f,Ground(toe)-.12f);
                    return toe;
                }
                Strip(road,"山石挡墙",wall,N,1,(i,j) => (j == 0) == (sign > 0) ? Edge(i,sign*Verge) : Toe(i),1.7f);
                Strip(road,"台地覆草边坡",turf,N,3,(i,j) =>
                {
                    var toe = Toe(i);
                    int outward = sign > 0 ? j : 3-j;
                    var p = toe + across[i] * (sign*outward*.81f);
                    float h = Ground(p);
                    p.y = outward == 0 ? toe.y+.24f : h+(outward == 3 ? -.10f : .15f);
                    return p;
                });
                // Chipped concrete coping, only on the actual drop side.
                if (sign < 0) continue;
                Strip(road,"挡墙压顶",concrete,N,1,(i,j) => Edge(i,2.24f+j*.3f)+Y*.055f);
                Strip(road,"护栏波形梁",alloy,N,4,(i,j) => Edge(i,2.30f+.055f*(j%2)) + Y*(.84f-j*.076f));
                Strip(road,"护栏背面",steel,N,1,(i,j) => Edge(i,2.36f)+Y*(.54f+j*.30f));
            }
            // Blend both ends into existing ground instead of leaving an open cut.
            foreach (int end in new[] {0,N})
            {
                int direction = end == N ? 1 : -1;
                var tangent = Vector3.Cross(across[end],Y) * direction;
                Strip(road,"土路接坡",grit,7,12,(i,j) =>
                {
                    var p = Edge(end,direction*Verge*(j/6f-1)) + tangent*(i*.61f);
                    p.y = Mathf.Lerp(p.y,Ground(p)-.07f,i/7f);
                    return p;
                });
            }
            for (int d = 1; d < length[N]; d += 4)
            {
                var t = Node(road,"镀锌立柱",At(d));
                t.localRotation = Quaternion.LookRotation(At(d+.7f)-At(d-.7f),Y);
                Part(t,"柱",new(2.42f,.48f,0),new(.11f,.86f,.12f),steel);
                Part(t,"反光片",new(2.42f,.94f,0),new(.12f,.09f,.13f),yellow);
                if (d < 145 || d > 173 || (d-145)%8 != 0) continue;
                Part(t,"弯道标杆",new(2.42f,1.25f,0),new(.067f,1.1f,.067f),steel);
                Part(t,"左转弯",new(2.42f,1.65f,0),new(.73f,.64f,.046f),yellow);
                foreach (int side in new[] {-1,1})
                    Part(t,"折线",new(2.42f,1.65f+side*.106f,-.028f),new(.395f,.099f,.02f),ink,new(0,0,side*37));
            }
            var signpost = Node(road,"上山路指示牌",At(23));
            signpost.localRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(At(24)-At(22),Y),Y);
            Part(signpost,"立柱",new(-2.39f,1.28f,0),new(.085f,2.56f,.085f),alloy);
            Part(signpost,"白色搪瓷包边",new(-2.39f,2.43f,0),new(1.79f,.75f,.07f),cream);
            Part(signpost,"靛蓝路牌",new(-2.39f,2.43f,-.045f),new(1.73f,.69f,.036f),ink);
            Type(signpost,"乌金岭",new(-2.39f,2.43f,-.075f),0,1.24f,Color.white);
        }

        static void Type(Transform parent, string caption, Vector3 pos, float yaw, float width, Color color)
        {
            var t = Node(parent,caption,pos);
            var line = t.gameObject.AddComponent<TextMesh>();
            line.font = font;
            line.fontSize = 96;
            line.characterSize = .05f;
            line.anchor = TextAnchor.MiddleCenter;
            line.alignment = TextAlignment.Center;
            line.color = color;
            line.text = caption;
            var renderer = line.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = lettering;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            float intrinsic = renderer.localBounds.size.x;
            if (intrinsic < .001f) intrinsic = caption.Length*.48f;
            t.localScale = Vector3.one*(width/intrinsic);
            t.localRotation = Quaternion.Euler(0,yaw,0);
        }

        static void BuildTruck()
        {
            truck = Node(root.transform,"沙能 · 流动广告车",Vector3.zero);
            var cab = Node(truck,"短头驾驶室",Vector3.zero);
            var ad = Node(truck,"车载双面广告灯箱",new(0,0,-1.11f));
            Part(truck,"底盘",new(0,.615f,-.10f),new(1.47f,.32f,5.38f),steel);
            Part(truck,"电池托盘",new(0,.48f,0),new(1.73f,.42f,1.82f),ink);
            Part(truck,"踏板",new(0,.77f,0),new(2.01f,.1f,2.20f),alloy);
            Part(truck,"后防撞梁",new(0,.51f,-2.94f),new(2.1f,.18f,.19f),steel);
            Part(cab,"下围",new(0,1.14f,1.83f),new(1.99f,.59f,1.98f),orange);
            Part(cab,"前脸",new(0,1.14f,2.81f),new(1.92f,.51f,.105f),cream);
            Part(cab,"风挡",new(0,1.89f,2.57f),new(1.91f,1.04f,.073f),glass,new(-23,0,0));
            Part(cab,"后窗隔板",new(0,1.87f,.89f),new(1.92f,1.02f,.1f),cream);
            Part(cab,"顶盖",new(0,2.38f,1.66f),new(2.01f,.145f,1.7f),cream);
            Part(cab,"遮阳檐",new(0,2.31f,2.48f),new(2.08f,.078f,.43f),orange,new(9,0,0));
            Part(cab,"前围保险杠",new(0,.71f,2.79f),new(2.01f,.32f,.22f),steel);
            Part(cab,"下护板",new(0,.58f,2.885f),new(1.52f,.085f,.08f),alloy);
            Part(cab,"下格栅",new(0,1.04f,2.874f),new(1.14f,.29f,.04f),ink);
            for (int i=0;i<3;i++)
                Part(cab,"格栅饰条",new(0,.95f+i*.088f,2.9f),new(1.06f,.024f,.018f),alloy);
            Part(ad,"箱体",new(0,2.02f,0),new(1.98f,2.25f,3.68f),ink);
            Part(ad,"底托",new(0,.913f,0),new(2.13f,.14f,3.8f),alloy);
            Part(ad,"灯箱压边",new(0,3.155f,0),new(2.11f,.105f,3.81f),yellow);
            Part(ad,"散热罩",new(0,3.26f,.14f),new(1.02f,.14f,1.56f),steel);
            for (int j=0;j<6;j++)
                Part(ad,"散热百叶",new(0,3.34f,-.56f+.086f*j),new(.83f,.035f,.037f),alloy);
            for (int j=0;j<3;j++)
                Part(ad,"前部冷却风槽",new(0,2.70f+.101f*j,1.86f),new(1.53f,.039f,.033f),steel);
            Part(ad,"后门",new(0,2f,-1.866f),new(1.8f,1.86f,.065f),orange);
            Type(ad,"沙能",new(0,2.05f,-1.912f),0,1.24f,Color.white);
            foreach (int s in new[] {-1,1})
            {
                Strip(cab,"梯形侧窗",glass,1,1,(i,j) => new Vector3(s*.946f,1.39f+.96f*i,
                    (j == 0) == (s > 0) ? .92f : 2.78f-.41f*i));
                Part(cab,"A 柱",new(s*.956f,1.9f,2.58f),new(.093f,1.06f,.105f),cream,new(-23,0,0));
                Part(cab,"窗框",new(s*.948f,1.88f,.982f),new(.1f,1.06f,.143f),cream);
                Part(cab,"车门肩线",new(s*1.006f,1.32f,1.824f),new(.026f,.086f,1.91f),yellow);
                Part(cab,"把手",new(s*1.016f,1.2f,1.16f),new(.044f,.07f,.21f),ink);
                Part(cab,"后视镜臂",new(s*1.068f,1.94f,2.5f),new(.31f,.046f,.043f),steel);
                Part(cab,"后视镜",new(s*1.2f,1.81f,2.5f),new(.19f,.34f,.105f),steel,new(0,s*11,0));
                Part(cab,"镜壳饰边",new(s*1.2f,1.84f,2.511f),new(.206f,.046f,.111f),orange,new(0,s*11,0));
                Part(cab,"前灯",new(.744f*s,1.12f,2.883f),new(.31f,.163f,.08f),cream);
                Part(cab,"示宽灯",new(.76f*s,.964f,2.883f),new(.29f,.064f,.086f),yellow);
                Part(cab,"雨刷",new(.395f*s,1.604f,2.737f),new(.68f,.025f,.027f),rubber,new(-23,0,8));
                Part(truck,"后组合灯",new(s*.79f,.74f,-2.99f),new(.343f,.124f,.074f),orange);
                Part(ad,"包角",new(s*.953f,2,-1.87f),new(.066f,2.15f,.061f),alloy);
                Part(ad,"广告橙",new(s*1.002f,2.05f,0),new(.045f,1.93f,3.52f),orange);
                Part(ad,"靛青标语底",new(s*1.035f,1.55f,0),new(.025f,.589f,3.51f),ink);
                Part(ad,"灯箱日轮",new(s*1.042f,2.44f,-s*1.018f),new(.71f,.02f,.71f),yellow,new(0,0,90),true);
                for (int j=0;j<3;j++)
                    Part(ad,"日轮层纹",new(s*1.073f,2.11f+j*.10f,-s*1.021f),new(.023f,.039f,.786f),cream);
                Type(ad,"沙能",new(s*1.062f,2.45f,s*.505f),-90*s,1.57f,Color.white);
                Type(ad,Slogan,new(s*1.061f,1.563f,0),-90*s,2.78f,Color.white);
                for (int j=0;j<7;j++)
                    Part(ad,"反光贴",new(s*1.065f,1.019f,j*.51f-1.53f),new(.03f,.067f,.23f),cream);
                Wheel(s,1.62f);
                Wheel(s,-1.62f);
                Speaker(ad,s);
            }
        }

        static void Wheel(int side,float z)
        {
            var hub = Node(truck,"旋转车轮",new(side*.874f,.415f,z));
            hubs.Add(hub);
            Part(hub,"橡胶胎",Vector3.zero,new(.83f,.144f,.83f),rubber,new(0,0,90),true);
            Part(hub,"压圈",new(side*.146f,0,0),new(.507f,.013f,.507f),alloy,new(0,0,90),true);
            Part(hub,"轮辋",new(side*.16f,0,0),new(.414f,.018f,.414f),steel,new(0,0,90),true);
            Part(hub,"轴头",new(side*.18f,0,0),new(.167f,.021f,.167f),yellow,new(0,0,90),true);
            for (int i=0;i<3;i++)
                Part(hub,"轮辐",new(side*.181f,0,0),new(.016f,.041f,.424f),alloy,new(60*i,0,0));
            Strip(truck,"轮眉",steel,18,1,(i,j) =>
            {
                float angle = Mathf.Lerp(-1.36f,1.36f,i/18f);
                return new Vector3((side > 0 ? .89f : -1.076f) + j*.186f,
                    .412f + .476f*Mathf.Cos(angle), z + .476f*Mathf.Sin(angle));
            });
            Strip(truck,"轮眉包边",alloy,18,1,(i,j) =>
            {
                float angle = Mathf.Lerp(-1.36f,1.36f,i/18f);
                float r = .476f-((side > 0 ? j : 1-j)*.045f);
                return new Vector3(side*1.076f,.412f + r*Mathf.Cos(angle), z + r*Mathf.Sin(angle));
            });
            Part(truck,"挡泥板",new(side*.884f,.49f,z-.49f),new(.297f,.39f,.041f),rubber,new(6,0,0));
        }

        static void Speaker(Transform deck,int side)
        {
            // Short flared PA bells mounted on anti-vibration blocks.
            var horn = Node(deck,"车顶广播喇叭",new(side*.36f,3.5f,.46f));
            horn.localRotation = Quaternion.Euler(0,90*side,0);
            Part(horn,"橡胶支座",new(0,-.154f,0),new(.15f,.24f,.18f),rubber);
            Part(horn,"音圈壳",Vector3.zero,new(.244f,.115f,.244f),steel,new(90,0,0),true);
            Vector3 Revolve(float radius,float depth,int j)
            {
                float a = j*Mathf.PI/12f;
                return new Vector3(Mathf.Sin(a)*radius,Mathf.Cos(a)*radius,depth);
            }
            Strip(horn,"喇叭口",cream,6,24,(i,j) =>
            {
                float t=i/6f;
                return Revolve(.089f+.216f*t*t,.10f+.515f*t,j);
            });
            Strip(horn,"喇叭内壁",ink,6,24,(i,j) =>
            {
                float t=i/6f;
                return Revolve(.077f+.209f*t*t,.10f+.515f*t,24-j);
            });
            Strip(horn,"喇叭压圈",yellow,1,24,(i,j) => Revolve(.286f+.02f*i,.615f,24-j));
        }
    }
}
#endif
