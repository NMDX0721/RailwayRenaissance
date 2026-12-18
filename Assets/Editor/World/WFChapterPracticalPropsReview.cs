// PR #34 / Chapter 1 — prop close-ups in metres. Explicit editor preview only.
// No save flags, purchases, trigger/camera/input takeover or writes to existing objects.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Obj = UnityEngine.Object;

namespace RailwayRenaissance.World.EditorTools
{
    public sealed class WFChapterPracticalPropsReview : EditorWindow
    {
        const string RootName = "WF_Chapter_PracticalProps";
        const string Prefix = "WF_PracticalPreview_";
        const string Menu = "Railway/World/Wufeng Chapter Drafts/Practical props";
        const string StationModel = "Assets/Models/World/WF_Station_Wufeng.fbx";
        const string WorldMaterials = "Assets/Materials/World/Wufeng_";
        const float Floor = 0.16f; // WufengStationBuilder.SetupWalkableWufengStationInterior
        const double LooseTieS = 2600.0;
        const string WestSiding = "wufeng_siding_west";
        public enum PressPhase { Seized2072, Freed2076, FirstImpression }
        public enum DrawerPhase { Closed, NumberPunches, StaffStamp, Rewrapped }
        public enum TiePhase { Undisturbed, Loose, Chalked, Repaired }

        [NonSerialized] GameObject draft;
        [NonSerialized] Scene scratch;
        bool signed = true, shim = true;
        PressPhase press = PressPhase.FirstImpression;
        DrawerPhase drawer = DrawerPhase.StaffStamp;
        TiePhase tie = TiePhase.Chalked;
        static readonly string[] Shots = { "Office", "Ledger", "Press", "Stamp", "Sleeper", "Shim" };

        [MenuItem(Menu)]
        public static void Open() => GetWindow<WFChapterPracticalPropsReview>("Chapter 1 • Props");

        void OnGUI()
        {
            EditorGUILayout.HelpBox("仅预览。可在运行中的雾峰走廊叠加道具，或打开临时布景。"
                + "钢印按第七晚移至 0721 客舱，未定号码不代填。各项状态独立，不写入剧情或账房。", MessageType.Info);
            if (!draft)
            {
                if (GUILayout.Button(Application.isPlaying ? "在当前 Play 场景预览" : "打开独立预览（不保存）"))
                {
                    var old = SceneManager.GetActiveScene();
                    try
                    {
                        if (!Application.isPlaying)
                        {
                            scratch = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                            SceneManager.SetActiveScene(scratch);
                        }
                        draft = Build(null);
                        // An additive draft must not coincide with another open world's track at the origin.
                        if (!Application.isPlaying) draft.transform.position = Vector3.up * 80f;
                        SetStates(draft, signed, press, drawer, tie, shim);
                        FocusShot("Office");
                    }
                    catch { Clear(); throw; }
                    finally
                    {
                        if (old.IsValid() && old.isLoaded) SceneManager.SetActiveScene(old);
                    }
                }
                return;
            }

            EditorGUI.BeginChangeCheck();
            signed = EditorGUILayout.Toggle("交接班簿已补签", signed);
            press = (PressPhase)EditorGUILayout.EnumPopup("压票机", press);
            drawer = (DrawerPhase)EditorGUILayout.EnumPopup("老木工具箱", drawer);
            tie = (TiePhase)EditorGUILayout.EnumPopup("K2+600 枕木", tie);
            shim = EditorGUILayout.Toggle("雾峰道岔有紫铜垫片", shim);
            if (EditorGUI.EndChangeCheck()) SetStates(draft, signed, press, drawer, tie, shim);
            foreach (var shot in Shots)
                if (GUILayout.Button("镜头  /  " + shot)) FocusShot(shot);
            if (GUILayout.Button("清除本次预览")) Clear();
        }

        void FocusShot(string shot)
        {
            var pose = draft.transform.Find("Views/Shot_" + shot);
            var view = SceneView.lastActiveSceneView;
            if (view && pose)
            {
                float distance = pose.GetChild(0).localPosition.z;
                view.LookAt(pose.position + pose.forward * distance, pose.rotation,
                    distance * Mathf.Sin(view.cameraSettings.fieldOfView * 0.5f * Mathf.Deg2Rad), false, true);
                view.Repaint();
            }
        }

        void OnDisable() => Clear();

        void Clear()
        {
            if (draft) DisposePreview(draft);
            if (!Application.isPlaying && scratch.IsValid() && scratch.isLoaded && scratch.path.Length == 0 &&
                scratch.rootCount == 0 && SceneManager.sceneCount > 1)
                EditorSceneManager.CloseScene(scratch, true);
            scratch = default;
        }

        public static void DisposePreview(GameObject root)
        {
            if (!root || root.name != RootName) return;
            var owned = new HashSet<Obj>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (m && m.name.StartsWith(Prefix, StringComparison.Ordinal) && !EditorUtility.IsPersistent(m)) owned.Add(m);
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
                if (f.sharedMesh && f.sharedMesh.name.StartsWith(Prefix, StringComparison.Ordinal)
                    && !EditorUtility.IsPersistent(f.sharedMesh)) owned.Add(f.sharedMesh);
            Obj.DestroyImmediate(root);
            foreach (var item in owned) if (item) Obj.DestroyImmediate(item);
        }

        // Roots are layerable: station, track and toolbox never parent into the source FBX or its colliders.
        public static GameObject Build(Transform parent)
        {
            var root = Node(parent, RootName);
            root.gameObject.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
            try
            {
                var kit = new Kit(root);
                kit.BuildAll();
                SetStates(root.gameObject, true, PressPhase.FirstImpression, DrawerPhase.StaffStamp, TiePhase.Chalked, true);
                return root.gameObject;
            }
            catch { DisposePreview(root.gameObject); throw; }
        }

        public static void SetStates(GameObject root, bool signed, PressPhase press, DrawerPhase drawer, TiePhase tie, bool shimInstalled)
        {
            if (!root || root.name != RootName) throw new ArgumentException("Expected a practical-props preview.", nameof(root));
            Transform At(string path) => root.transform.Find(path) ?? throw new InvalidOperationException("Missing preview path: " + path);
            void Show(string path, bool visible) => At(path).gameObject.SetActive(visible);
            Show("Station/Office/Book/Restored", signed);
            const string machine = "Station/Press/";
            Show(machine + "Year2072", press == PressPhase.Seized2072);
            Show(machine + "Year2076", press != PressPhase.Seized2072);
            bool punched = press == PressPhase.FirstImpression;
            At(machine + "Lever").localRotation = Quaternion.Euler(punched ? -48 : -13, 0, 0);
            Show(machine + "Card", press != PressPhase.Seized2072);
            Show(machine + "Card/Impression", punched);
            At(machine + "Plunger").localPosition = V(0, punched ? -.009f : 0f, 0);
            const string box = "Toolbox/BottomDrawer";
            bool shut = drawer == DrawerPhase.Closed;
            bool reveal = drawer == DrawerPhase.StaffStamp;
            At(box).localPosition = V(0, 0, shut ? 0 : -0.220f);
            Show(box + "/Stamp", reveal);
            Show(box + "/FoldedOilcloth", reveal);
            Show(box + "/Wrapped", !reveal);
            Show(box + "/Digits", drawer != DrawerPhase.Rewrapped);
            Show(box + "/TopFold", drawer == DrawerPhase.Rewrapped);
            bool loose = tie == TiePhase.Loose || tie == TiePhase.Chalked;
            Show("Sleeper/ChalkCircle", tie == TiePhase.Chalked);
            Show("Sleeper/Undercut", loose);
            At("Sleeper/Spike").localPosition = V(.866f, loose ? -.130f : -.132f, 0);
            Show("Turnout/CopperWasher", shimInstalled);
            Show("Turnout/WitnessMark", !shimInstalled);
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Transform Node(Transform parent, string name, Vector3 position = default, float yaw = 0)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            t.localRotation = Quaternion.Euler(0, yaw, 0);
            return t;
        }

        sealed class Kit
        {
            readonly Transform root, views;
            readonly Font font;
            readonly Material wood, dark, paper, edge, iron, brass, blue, ink, red, green, coal, cloth, copper, chalk, tin;
            readonly Dictionary<(Transform parent, Material mat), List<CombineInstance>> clusters = new();
            readonly Dictionary<PrimitiveType, Mesh> primitives = new();

            public Kit(Transform owner)
            {
                root = owner;
                views = Node(root, "Views");
                font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/MiSans-Semibold.ttf");
                if (!font) throw new InvalidOperationException("Missing editor Chinese lettering font.");
                wood = Asset("Timber_Warm");
                dark = Asset("TimberDark");
                iron = Asset("Steel_Dark");
                paper = Paint("Ivory", 0xe9d8b1);
                edge = Paint("HoneyOak", 0x9a6238);
                brass = Paint("PatinatedBrass", 0xd6a45d, .54f, .42f);
                blue = Paint("Ledger", 0x27425a);
                ink = Paint("Graphite", 0x464139);
                red = Paint("Vermilion", 0xa33224);
                green = Paint("Celadon", 0x456358, .17f);
                coal = Paint("BlackTape", 0x221f1d);
                cloth = Paint("Oilskin", 0x908267);
                copper = Paint("Copper", 0xe77841, .55f, .47f);
                chalk = Paint("Chalk", 0xf3eed6);
                tin = Paint("Steel", 0xa7aba4, .5f, .38f);
            }

            static Material Asset(string suffix)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(WorldMaterials + suffix + ".mat");
                if (!m) throw new InvalidOperationException("Missing Wufeng material: " + suffix);
                return m;
            }

            static Color ColorOf(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

            static Material Paint(string label, int rgb, float metal = 0, float gloss = .26f)
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"))
                    { name = Prefix + label, hideFlags = HideFlags.DontSaveInBuild | HideFlags.DontSaveInEditor };
                m.color = ColorOf(rgb);
                m.SetFloat("_Metallic", metal);
                m.SetFloat("_Smoothness", gloss);
                return m;
            }

            // Static details are batched by material per independently movable/stateful part.
            void Part(Transform p, Material m, PrimitiveType kind, Vector3 pos, Vector3 scale, Quaternion rotation)
            {
                if (!primitives.TryGetValue(kind, out var mesh))
                {
                    var source = GameObject.CreatePrimitive(kind);
                    mesh = source.GetComponent<MeshFilter>().sharedMesh;
                    Obj.DestroyImmediate(source);
                    primitives.Add(kind, mesh);
                }
                if (!clusters.TryGetValue((p, m), out var list))
                    clusters.Add((p, m), list = new List<CombineInstance>());
                list.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(pos, rotation, scale) });
            }

            void Flush()
            {
                foreach (var pair in clusters)
                {
                    var (t, m) = pair.Key;
                    var part = Node(t, m.name.Replace(Prefix, ""));
                    var mesh = new Mesh { name = Prefix + t.name, hideFlags = HideFlags.DontSaveInBuild | HideFlags.DontSaveInEditor };
                    part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                    mesh.CombineMeshes(pair.Value.ToArray(), true, true, false);
                    part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = m;
                }
                clusters.Clear();
            }

            void Box(Transform p, Material m, float x, float y, float z, float w, float h, float d, float yaw = 0) =>
                Part(p, m, PrimitiveType.Cube, V(x,y,z), V(w,h,d), Quaternion.Euler(0,yaw,0));

            void Rod(Transform p, Material m, Vector3 a, Vector3 b, float diameter)
            {
                Part(p, m, PrimitiveType.Cylinder, (a+b)*.5f, V(diameter, (b-a).magnitude*.5f, diameter),
                    Quaternion.FromToRotation(Vector3.up, b-a));
            }

            void Disc(Transform p, Material m, float x, float y, float z, float diameter, float height) =>
                Rod(p, m, V(x,y-height*.5f,z), V(x,y+height*.5f,z), diameter);

            void Ring(Transform p, Material m, Vector3 center, float radius, float width, float height, bool rough = false)
            {
                const int count = 32;
                for (int i = 0; i < count; i++)
                {
                    float degrees = i*360f/count;
                    float u = degrees*Mathf.Deg2Rad;
                    float r = radius * (rough ? 1 + .035f*Mathf.Sin(3*u)+.02f*Mathf.Sin(7*u) : 1);
                    var c = center + V(Mathf.Sin(u)*r,0,Mathf.Cos(u)*r);
                    Box(p,m,c.x,c.y,c.z,(r+width*.5f)*.204f,height,width,degrees);
                }
            }

            void Type(Transform p, string text, Vector3 pos, float height, int color = 0x2f2923, bool flat = false)
            {
                var t = Node(p, "Type_" + text, pos);
                t.localRotation = Quaternion.Euler(flat ? 90 : 0, 0, 0);
                var label = t.gameObject.AddComponent<TextMesh>();
                label.font = font;
                label.fontSize = 72;
                label.anchor = TextAnchor.MiddleCenter;
                label.alignment = TextAlignment.Center;
                label.characterSize = 10 * height / label.fontSize;
                label.color = ColorOf(color);
                label.text = text;
                var renderer = t.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = font.material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            void Shot(string name, Transform frame, Vector3 eye, Vector3 point)
            {
                var pose = Node(views, "Shot_" + name);
                pose.SetPositionAndRotation(frame.TransformPoint(eye),
                    Quaternion.LookRotation(frame.TransformDirection(point-eye), frame.up));
                Node(pose, "Focus", Vector3.forward*Vector3.Distance(point, eye));
            }

            static void Fill(Transform p, Vector3 local, float range, float intensity)
            {
                var l = Node(p, "Review_WarmBounce", local).gameObject.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f,.86f,.65f);
                l.range = range;
                l.intensity = intensity;
                l.shadows = LightShadows.None;
            }

            Transform Existing(string name)
            {
                var go = GameObject.Find(name);
                return go && go.scene == root.gameObject.scene ? go.transform : null;
            }

            public void BuildAll()
            {
                var station = Node(root, "Station");
                var real = Existing("Wufeng_Station_Building");
                if (real)
                {
                    station.SetPositionAndRotation(real.position, real.rotation);
                    station.localScale = real.lossyScale;
                }
                else
                {
                    if (Application.isPlaying)
                        throw new InvalidOperationException("Open the Wufeng corridor first; no implicit station clone in Play Mode.");
                    ReferenceStation(station);
                }
                Office(station);
                TicketPress(station);
                Toolbox();
                var alignment = Obj.FindAnyObjectByType<RailwayCorridorAlignment>();
                bool inPlace = alignment && alignment.gameObject.scene == root.gameObject.scene &&
                    alignment.Segments?.Count > 0 && Existing("Corridor_Tracks");
                if (!inPlace)
                {
                    if (Application.isPlaying)
                        throw new InvalidOperationException("Load the main corridor and its track geometry before the prop review.");
                    alignment = Node(root, "ReferenceSampler").gameObject.AddComponent<RailwayCorridorAlignment>();
                    alignment.ConfigureWufengCorridor();
                }

                try
                {
                    var tie = TrackFrame("Sleeper", alignment.SampleAt(LooseTieS), inPlace, 12f);
                    SleeperDetail(tie);
                    bool found = false;
                    foreach (var siding in alignment.Sidings)
                    {
                        if (siding.id != WestSiding || siding.deadEndAtEnd) continue;
                        // The existing +145 m rod is a preview socket, NOT a newly canonised incident chainage.
                        var turnout = TrackFrame("Turnout", alignment.SampleAt(siding.endS), inPlace, 17f);
                        TurnoutDetail(turnout, Mathf.Sign((float)siding.lateralOffset));
                        found = true;
                        break;
                    }
                    if (!found) throw new InvalidOperationException("Missing through siding: " + WestSiding);
                }
                finally { if (!inPlace) Obj.DestroyImmediate(alignment.gameObject); }
                Flush();
            }

            // Read-only reproduction of the existing station kit for empty-scene reviews.
            // Material import helpers deliberately aren't run: they write to the production project.
            void ReferenceStation(Transform station)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(StationModel);
                if (!prefab) throw new InvalidOperationException("Missing " + StationModel);
                var go = Obj.Instantiate(prefab, station, false);
                go.name = "Reference_WF_Station_Wufeng";
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var slots = r.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        string key = slots[i] ? slots[i].name.Split('.')[0].Replace("Mat_", "") : "";
                        string suffix = key switch
                        {
                            "Granite" => "Granite_Masonry", "StoneBlock" => "Stone_Block",
                            "Terracotta" => "Terracotta_Tile", "Brick" => "Brick_Masonry",
                            "Timber" => "Timber_Warm", "Steel" => "Steel_Dark", "WindowLit" => "Window_Lit",
                            "LampWarm" => "Lamp_Warm", "EnamelBlue" => "Enamel_Blue",
                            "SignWufengWall" => "Sign_Wufeng_Wall", "ClockFace" => "Clock_Face",
                            "Plaster" => "Plaster_Wall", "WhitePaint" => "White_Paint",
                            "RedSignal" => "Red_Signal", "GreenSignal" => "Green_Signal", "AmberSignal" => "Amber_Signal",
                            "Bamboo" => "Bamboo_Basket", "SakuraLight" => "Sakura_Petal",
                            "Tile" => "Jiangnan_Tile", "Concrete" => "Platform_Concrete",
                            _ => key
                        };
                        slots[i] = AssetDatabase.LoadAssetAtPath<Material>(WorldMaterials + suffix + ".mat") ?? wood;
                    }
                    r.sharedMaterials = slots;
                }
                Fill(station, V(-.25f,2.55f,3.20f), 8.5f, 3.25f);
                Fill(station, V(.45f,2.55f,-3.40f), 8.5f, 3.1f);
            }

            // The station's longitudinal centre aisle, mouse hole (z 1.27–1.63), ramp and sofa stay open.
            // The table is west of the existing dispatch desk, not a replacement for it.
            void Office(Transform station)
            {
                var room = Node(station, "Office", V(-1.40f,Floor,2.84f));
                var table = Node(room, "JointedMeetingTable");
                const float top = .76f;
                Box(table,dark,0,.707f,0,.834f,.067f,1.386f);
                for (int i = -1; i <= 1; i++)
                    Box(table,wood,.272f*i,.746f,0,.270f,.028f,1.36f);
                foreach (int side in new[] {-1,1})
                {
                    Box(table,edge,.412f*side,.738f,0,.012f,.024f,1.386f);
                    Box(table,dark,.33f*side,.642f,0,.04f,.08f,1.24f);
                    Box(table,dark,0,.22f,.59f*side,.66f,.04f,.045f);
                    foreach (int end in new[] {-1,1})
                    {
                        Box(table,wood,.33f*side,.344f,.59f*end,.071f,.686f,.071f);
                        Box(table,iron,.33f*side,.03f,.59f*end,.075f,.06f,.075f);
                        Disc(table,brass,.387f*side,.761f,.657f*end,.017f,.003f);
                    }
                }
                // Full-size chair, low ticket-sorter's stool and a third seat facing the short end.
                Chair(room,"Seat_Accountant",V(-.673f,0,.265f),90,.444f,true);
                Chair(room,"Seat_TicketClerk",V(-.666f,0,-.314f),90,.326f,false);
                Chair(room,"Seat_Dispatch",V(-.037f,0,.924f),180,.442f,true);
                Node(room,"Anchor_Stand_Technician",V(.761f,0,-.05f),-90);
                Node(room,"Anchor_Stand_Stationmaster",V(.07f,0,-1.0f));
                var files = Node(station,"DutyFiles",V(-.406f,Floor,6.744f));
                Box(files,iron,0,.061f,0,.82f,.122f,.355f);
                Box(files,green,0,.519f,0,.90f,.873f,.396f);
                Box(files,dark,0,.965f,0,.933f,.031f,.425f);
                for (int j = 0; j < 3; j++)
                {
                    float y = .245f+j*.275f;
                    Box(files,iron,0,y,-.201f,.851f,.255f,.013f);
                    Box(files,green,0,y,-.211f,.833f,.234f,.015f);
                    Box(files,brass,0,y+.048f,-.222f,.174f,.058f,.008f);
                    Box(files,paper,0,y+.048f,-.227f,.152f,.043f,.004f);
                    Type(files,new[] {"巡线日志","行车记录","交接班簿"}[j],V(0,y+.048f,-.230f),.028f);
                    foreach (int side in new[] {-1,1})
                        Rod(files,brass,V(.094f*side,y-.036f,-.218f),V(.094f*side,y-.036f,-.27f),.015f);
                    Rod(files,brass,V(-.094f,y-.036f,-.27f),V(.094f,y-.036f,-.27f),.018f);
                }
                Node(files,"Anchor_DocumentDrawer",V(0,.81f,-.276f));
                // EP06: ledger, running log, repurposed biscuit tin and Wanling's banded ticket stubs.
                var pages = Node(room,"Cashbook_And_RunningLog",V(.02f,top,-.175f),-4);
                Box(pages,green,0,.010f,0,.38f,.021f,.295f);
                Box(pages,cloth,-.176f,.011f,0,.018f,.024f,.297f);
                Box(pages,blue,-.061f,.017f,.507f,.215f,.034f,.286f,8);
                Box(pages,paper,-.058f,.035f,.536f,.150f,.002f,.071f);
                Type(pages,"行车日志",V(-.058f,.037f,.536f),.028f,0x3a3934,true);

                var book = Node(room,"Book",V(.019f,top+.0215f,-.16f),2);
                Box(book,red,0,.006f,0,.405f,.012f,.300f);
                foreach(int side in new[] {-1,1})
                {
                    Box(book,paper,.099f*side,.018f,0,.191f,.015f,.282f);
                    for(int row=0;row<8;row++)
                        Box(book,cloth,.099f*side,.026f,.071f-.025f*row,.17f,.0005f,.001f);
                }
                Box(book,dark,0,.0145f,0,.007f,.023f,.291f);
                Box(book,red,-.008f,.026f,-.086f,.006f,.001f,.158f);
                Type(book,"三月二十七日",V(-.099f,.027f,.104f),.020f,0x313e49,true);
                Type(book,"机车状态",V(.099f,.027f,.104f),.020f,0x313e49,true);
                Type(book,"不能运用",V(-.099f,.027f,.033f),.024f,0x942b1f,true);
                Type(book,"张钧",V(-.080f,.027f,-.066f),.018f,0x3c3743,true);
                Disc(book,ink,-.056f,.027f,-.073f,.0038f,.0008f);
                var restored = Node(book,"Restored");
                Type(restored,"已恢复运用",V(.099f,.027f,.033f),.024f,0x194356,true);
                Type(restored,"张钧",V(.114f,.027f,-.066f),.018f,0x194356,true);
                Node(book,"Anchor_Countersign",V(.10f,.031f,.03f));
                Rod(room,ink,V(.305f,.77f,-.305f),V(.259f,.77f,-.152f),.014f);
                Rod(room,brass,V(.258f,.77f,-.150f),V(.255f,.77f,-.141f),.01f);
                var tinBox = Node(room,"BiscuitTin",V(.239f,top,.351f));
                Disc(tinBox,green,0,.032f,0,.202f,.064f);
                Disc(tinBox,iron,0,.065f,0,.189f,.004f);
                Ring(tinBox,tin,V(0,.068f,0),.098f,.006f,.01f);
                for(int i=0;i<21;i++)
                {
                    float a = i*2.40f;
                    float r = .0167f*Mathf.Sqrt(i);
                    Disc(tinBox,i%3 == 0 ? brass : tin,r*Mathf.Cos(a),.069f+.002f*(i%3),r*Mathf.Sin(a),.027f,.004f);
                }
                for(int i=0;i<3;i++)
                {
                    var packet = Node(room,"StubBundle_"+i,V(-.275f,top,.08f+.136f*i),-7+i*6);
                    Box(packet,paper,0,.016f,0,.084f,.032f,.056f);
                    Box(packet,red,0,.017f,0,.008f,.034f,.058f);
                }
                Shot("Office",room,V(.96f,1.694f,-1.772f),V(.085f,.681f,.164f));
                Shot("Ledger",book,V(.017f,.455f,-.264f),V(0,.025f,0));
            }

            void Chair(Transform room, string name, Vector3 pos, float yaw, float height, bool back)
            {
                var seat = Node(room,name,pos,yaw);
                Box(seat,wood,0,height-.019f,0,.37f,.038f,.366f);
                foreach(int i in new[] {-1,1})
                {
                    foreach(int j in new[] {-1,1})
                        Box(seat,dark,.145f*i,(height-.034f)/2,.145f*j,.034f,height-.034f,.034f);
                    Box(seat,edge,.145f*i,.13f,0,.021f,.024f,.30f);
                    if(back) Box(seat,dark,.145f*i,height+.180f,-.16f,.029f,.38f,.032f);
                }
                if(back) Box(seat,wood,0,height+.29f,-.16f,.355f,.139f,.035f);
                Node(seat,"Anchor_Sit",V(0,height,0));
            }

            // EP02, 16:10. The actual stool, bars, granite shelf, books and public-side ticket counter
            // are already part of the FBX. The now-occupied centre bay is viewed from the +X staff side.
            void TicketPress(Transform station)
            {
                var p = Node(station,"Press",V(.900f,Floor+.920f,-4.200f),-90);
                Box(p,dark,0,.009f,0,.238f,.018f,.286f);
                Box(p,iron,0,.024f,0,.209f,.020f,.252f);
                Box(p,green,0,.037f,0,.190f,.010f,.228f);
                foreach(int s in new[] {-1,1})
                {
                    foreach(int j in new[] {-1,1})
                        Disc(p,brass,.094f*s,.037f,.113f*j,.016f,.008f);
                    Box(p,green,s*.075f,.102f,.067f,.037f,.145f,.054f);
                    // Curved paired cheeks across the cast-iron throat, leaving its paper slot open.
                    for(int i=0;i<8;i++)
                    {
                        float a=i*Mathf.PI/14;
                        Part(p,green,PrimitiveType.Cube,V(s*.075f,.171f+.089f*Mathf.Sin(a),-.022f+.089f*Mathf.Cos(a)),
                            V(.038f,.026f,.051f),Quaternion.Euler(Mathf.Rad2Deg*-a,0,0));
                    }
                    Box(p,iron,s*.075f,.215f,-.022f,.039f,.096f,.047f);
                    Rod(p,brass,V(.090f*s,.224f,-.022f),V(.105f*s,.224f,-.022f),.036f);
                    Box(p,brass,s*.041f,.052f,-.074f,.006f,.013f,.090f);
                }
                Box(p,iron,0,.047f,-.054f,.107f,.010f,.127f);
                var card = Node(p,"Card");
                Box(card,paper,0,.054f,-.098f,.073f,.004f,.103f);
                Box(card,blue,0,.0565f,-.137f,.066f,.001f,.005f);
                var impression = Node(card,"Impression");
                Type(impression,"雾峰  ›  松桥",V(0,.058f,-.114f),.010f,0x323843,true);
                Type(impression,"2076",V(0,.058f,-.094f),.009f,0x822d1c,true);
                Rod(p,tin,V(-.095f,.224f,-.022f),V(.095f,.224f,-.022f),.021f);
                Box(p,iron,0,.16f,-.028f,.133f,.055f,.051f);
                var piston = Node(p,"Plunger");
                Box(piston,tin,0,.127f,-.028f,.084f,.044f,.047f);
                Box(piston,iron,0,.085f,-.028f,.105f,.04f,.054f);
                for (int i=0;i<4;i++)
                {
                    float x=(i-1.5f)*.026f;
                    Rod(p,brass,V(x-.012f,.160f,-.053f),V(x+.012f,.160f,-.053f),.064f);
                    Box(p,coal,x,.160f,-.084f,.023f,.03f,.006f);
                }
                foreach(string year in new[] {"2072","2076"})
                {
                    var digits = Node(p,"Year"+year);
                    for(int i=0;i<4;i++)
                        Type(digits,year[i].ToString(),V((i-1.5f)*.026f,.16f,-.088f),.022f,0xffdda2);
                }
                var lever = Node(p,"Lever",V(0,.224f,-.022f));
                foreach(int s in new[] {-1,1})
                    Rod(lever,iron,V(s*.102f,0,0),V(s*.102f,.227f,0),.013f);
                Rod(lever,brass,V(-.114f,.227f,0),V(.114f,.227f,0),.013f);
                Rod(lever,dark,V(-.088f,.227f,0),V(.088f,.227f,0),.030f);
                Node(lever,"Anchor_Palm",V(0,.227f,0));
                Node(p,"Anchor_DateWheel",V(.038f,.16f,-.086f));
                Node(p,"Anchor_FirstHardTicket",V(0,.058f,-.116f));
                Node(p,"Anchor_StaffStool",V(0,-.456f,-.670f));
                var blank = Node(p,"BlankTicketTray",V(.19f,0,-.104f),-7);
                Box(blank,dark,0,.01f,0,.106f,.020f,.078f);
                Box(blank,paper,0,.041f,0,.082f,.044f,.055f);
                Box(blank,blue,0,.043f,0,.009f,.047f,.058f);
                var oil = Node(p,"OilDropper",V(-.168f,0,-.10f));
                Disc(oil,green,0,.033f,0,.054f,.066f);
                Disc(oil,brass,0,.073f,0,.032f,.015f);
                Rod(oil,brass,V(0,.081f,0),V(.045f,.121f,0),.007f);
                Shot("Press",p,V(.235f,.339f,-.735f),V(0,.181f,-.046f));
            }

            // EP06, 23:10. This old wooden case is portable. It is NOT an NF-5K control,
            // and the vehicle number 0721 is not a substitute for the unspecified staff number.
            void Toolbox()
            {
                var box = Node(root,"Toolbox");
                var socket = Existing("WF_0721_Saloon_Worktop");
                if (socket) box.SetPositionAndRotation(socket.position, socket.rotation);
                else
                {
                    // Independent close-up insert, out of play: never claim a 0721 saloon already exists.
                    box.localPosition = V(-8f, Application.isPlaying ? 72f : 1f, 0);
                    var insert = Node(box,"ReferenceOnly_FoldingWorktop");
                    Box(insert,wood,0,-.024f,-.10f,1.36f,.048f,.79f);
                    Box(insert,dark,0,-.059f,-.10f,1.38f,.032f,.802f);
                    Box(insert,blue,0,.240f,.290f,1.16f,.718f,.04f);
                    Box(insert,iron,0,.05f,.255f,1.12f,.039f,.03f);
                    Fill(insert,V(-.21f,.54f,-.37f),1.6f,.31f);
                }

                var shell=Node(box,"OldWoodenCase");
                Box(shell,dark,0,.012f,0,.443f,.024f,.260f);
                Box(shell,wood,0,.108f,.123f,.440f,.188f,.016f);
                Box(shell,dark,0,.118f,0,.440f,.015f,.244f);
                Box(shell,wood,0,.155f,0,.430f,.067f,.250f);
                Box(shell,dark,0,.190f,0,.449f,.015f,.262f);
                Box(shell,wood,0,.205f,0,.446f,.020f,.258f);
                foreach(int side in new[] {-1,1})
                {
                    Box(shell,wood,.213f*side,.074f,0,.018f,.107f,.254f);
                    Box(shell,brass,.185f*side,.164f,-.127f,.026f,.045f,.006f);
                    Box(shell,brass,.185f*side,.192f,-.133f,.020f,.02f,.008f);
                    Box(shell,iron,.175f*side,.216f,0,.020f,.003f,.254f);
                    Box(shell,brass,.063f*side,.218f,0,.038f,.008f,.043f);
                    Rod(shell,iron,V(.063f*side,.218f,0),V(.063f*side,.254f,0),.011f);
                }
                Rod(shell,dark,V(-.074f,.255f,0),V(.074f,.255f,0),.021f);
                var drawer=Node(box,"BottomDrawer");
                Box(drawer,wood,0,.031f,0,.404f,.012f,.236f);
                Box(drawer,cloth,0,.039f,0,.38f,.005f,.207f);
                Box(drawer,dark,0,.067f,-.120f,.410f,.081f,.013f);
                Box(drawer,dark,0,.065f,.111f,.404f,.079f,.012f);
                foreach(int side in new[] {-1,1})
                {
                    Box(drawer,wood,.196f*side,.065f,0,.012f,.079f,.218f);
                    Rod(drawer,brass,V(.048f*side,.068f,-.125f),V(.048f*side,.068f,-.147f),.009f);
                }
                Rod(drawer,brass,V(-.048f,.068f,-.148f),V(.048f,.068f,-.148f),.011f);
                var row=Node(drawer,"Digits");
                for(int i=0;i<10;i++)
                {
                    float x=-.163f+.023f*i;
                    var punch=Node(row,"Punch_"+i,V(x,.051f,-.011f),Mathf.Sin(i)*1.8f);
                    Box(punch,iron,0,0,0,.016f,.017f,.103f);
                    Box(punch,tin,0,.002f,-.042f,.0167f,.017f,.020f);
                    Box(punch,ink,0,.0092f,.001f,.015f,.002f,.043f);
                    Type(punch,i.ToString(),V(0,.0115f,-.042f),.014f,0x1b1a19,true);
                }
                var stamp = Node(drawer,"Stamp",V(.117f,.072f,.010f));
                // Prop the die on the folded cloth: the drawer lip must not mask its four positions.
                stamp.localRotation=Quaternion.Euler(12,-11,0);
                Box(stamp,cloth,0,-.0268f,-.05f,.065f,.022f,.027f);
                Rod(stamp,tin,V(0,0,-.047f),V(0,0,.069f),.029f);
                for(int i=0;i<9;i++)
                    Rod(stamp,i%3==0?ink:coal,V(0,0,i*.008f-.015f),V(0,0,i*.008f-.0069f),.036f);
                var face = Node(stamp,"Anchor_StaffDie_4_Unassigned",V(0,0,-.055f));
                Box(face,iron,0,0,0,.057f,.033f,.023f);
                Box(face,tin,0,0,-.012f,.052f,.028f,.003f);
                // Engraving traces only. The script supplies four positions, not four readable numerals.
                for(int i=0;i<4;i++)
                {
                    float x=(i-1.5f)*.011f;
                    Box(face,ink,x,.002f,-.014f,.0054f,.009f,.0017f);
                    Box(face,ink,x+.0017f,-.004f,-.014f,.0026f,.005f,.0017f);
                }
                var folded=Node(drawer,"FoldedOilcloth");
                for(int i=0;i<3;i++)
                    Box(folded,cloth,.163f+i*.005f,.049f+.006f*i,.016f,.03f,.008f,.136f,-5+i*2);
                Box(Node(drawer,"Wrapped"),cloth,.117f,.062f,0,.119f,.041f,.154f,-4f);
                Box(Node(drawer,"TopFold"),cloth,-.058f,.070f,0,.225f,.017f,.153f,4f);
                Node(drawer,"Anchor_PullDrawer",V(0,.068f,-.148f));
                Node(box,"Anchor_CarryCase",V(0,.255f,0));
                Shot("Stamp",box,V(.125f,.397f,-.557f),V(.02f,.060f,-.222f));
            }

            // RailwayCorridorAlignment defines +right = Forward x Up, hence local +Z is -Forward.
            Transform TrackFrame(string name, CorridorTrackSample smp, bool inPlace, float x)
            {
                var frame = Node(root,name);
                var rotation = Quaternion.LookRotation(-smp.Forward, smp.BankedUp);
                if (inPlace) frame.SetPositionAndRotation(smp.Position,rotation);
                else
                {
                    // Small isolated support geometry, NOT a second corridor. In situ the owner's
                    // existing combined sleeper, fasteners, ballast and switch mesh remain untouched.
                    frame.localPosition=V(x,0,-3f);
                    frame.localRotation=rotation;
                    var support=Node(frame,"ReferenceOnly_TrackSection");
                    var concrete=Asset("Track_Sleeper");
                    var rail=Asset("Track_Rail");
                    Box(support,Asset("Track_Ballast"),0,-.316f,0,4.75f,.224f,4.5f);
                    for(int i=-2;i<=2;i++)
                    {
                        float z=.625f*i;
                        Box(support,concrete,0,-.275f,z,1.92f,.187f,.208f);
                        foreach(int side in new[] {-1,1})
                        {
                            Part(support,concrete,PrimitiveType.Cube,V(1.105f*side,-.267f,z),V(.30f,.148f,.190f),
                                Quaternion.Euler(0,0,-5.12f*side));
                            Box(support,coal,.75f*side,-.175f,z,.2f,.012f,.21f);
                            foreach(int j in new[] {-1,1})
                            {
                                Box(support,iron,.75f*side+.084f*j,-.162f,z,.044f,.024f,.145f);
                                Box(support,iron,.75f*side+.116f*j,-.150f,z,.028f,.036f,.052f);
                            }
                        }
                    }
                    foreach(int side in new[] {-1,1})
                    {
                        Box(support,rail,.75f*side,-.162f,0,.142f,.020f,2.64f);
                        Box(support,rail,.75f*side,-.092f,0,.018f,.13f,2.64f);
                        Box(support,rail,.75f*side,-.022f,0,.065f,.044f,2.64f);
                    }
                    if (name=="Turnout") Box(support,iron,-.90f,-.14f,0,1.90f,.04f,.05f);
                    Fill(support,V(.5f,.82f,-.37f),3f,.7f);
                }
                return frame;
            }

            // EP03: the 2 mm lift is physical. The dark ballast reveal is a visual overlay,
            // not a change to the running surface or physics. K3+500 is a different inspection.
            void SleeperDetail(Transform t)
            {
                var spike=Node(t,"Spike");
                Disc(spike,iron,0,.001f,0,.018f,.006f);
                Disc(spike,tin,0,.005f,0,.026f,.005f);
                var recess=Node(t,"Undercut");
                Disc(recess,coal,.866f,-.1318f,0,.025f,.002f);
                Box(recess,coal,1.105f,-.2022f,-.109f,.249f,.003f,.029f);
                Box(recess,ink,1.244f,-.2025f,-.015f,.029f,.003f,.173f);
                for(int i=0;i<13;i++)
                {
                    float r=.012f+.004f*(i%4);
                    Part(recess,i%2==0?cloth:ink,PrimitiveType.Sphere,
                        V(.982f+.022f*i,-.201f,-.134f-.013f*Mathf.Sin(i*4f)),V(r,.55f*r,.72f*r),
                        Quaternion.Euler(16*i,61*i,3*i));
                }
                var circle = Node(t,"ChalkCircle",V(1.076f,-.1886f,0));
                circle.localRotation=Quaternion.Euler(0,0,-5.12f);
                Ring(circle,chalk,Vector3.zero,.067f,.006f,.0024f,true);
                Box(circle,chalk,.052f,.001f,.052f,.036f,.002f,.006f,27);
                Node(t,"Anchor_ThreeTaps",V(.864f,-.122f,-.022f));
                Node(t,"Anchor_Chalk",V(1.076f,-.184f,0));
                Shot("Sleeper",t,V(1.346f,.176f,-.429f),V(1.008f,-.173f,0));
            }

            // EP06 specifies a switch rod but no chainage; this is one representative fitting.
            // Its disappearing washer is intentionally independent of the K2+600 inspection.
            void TurnoutDetail(Transform t, float side)
            {
                float x=side*1.362f;
                Box(t,green,x,-.135f,0,.141f,.032f,.105f);
                foreach(int s in new[] {-1,1})
                {
                    Box(t,iron,x+.053f*s,-.114f,0,.029f,.016f,.112f);
                    Disc(t,tin,x+.053f*s,-.102f,0,.012f,.008f);
                }
                Disc(t,iron,x,-.116f,0,.075f,.010f);
                Disc(t,tin,x,-.106f,0,.025f,.027f);
                var copperShim=Node(t,"CopperWasher",V(x,-.108f,0));
                Ring(copperShim,copper,Vector3.zero,.023f,.017f,.006f);
                Ring(copperShim,brass,V(0,.0031f,0),.0302f,.0014f,.0006f);
                var mark=Node(t,"WitnessMark",V(x,-.1105f,0));
                Ring(mark,cloth,Vector3.zero,.023f,.017f,.001f);
                Disc(t,ink,x,-.095f,0,.036f,.01f);
                Box(t,tin,x,-.087f,0,.023f,.006f,.024f,32);
                Node(t,"Anchor_InspectConnectingRod",V(x,-.084f,0));
                Shot("Shim",t,V(x+.085f,.087f,-.140f),V(x,-.110f,0));
            }
        }
    }
}
