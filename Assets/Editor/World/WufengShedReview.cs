// Isolated Unity editor review of PR #34, chapter1_01_tuanzi.json:373–641.
// No automatic scene changes. No editor code, data or interaction anchors are added to the player.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using static RailwayRenaissance.World.EditorTools.WufengShedBlocking;
using Obj = UnityEngine.Object;

namespace RailwayRenaissance.World.EditorTools
{
    public sealed class WufengShedReview : EditorWindow
    {
        const string MenuPath = "Railway/World/Wufeng Review/Chapter 1 Shed";
        const string RootName = "WF_CH01_ShedReview";
        const string Model = "Assets/Models/World/WF_Laochen_Depot_Shed.fbx";
        const string ModelGuid = "61dd1900bc02f714d89366e81153727e";
        const string ModelHash = "c342f8e01b189a25ab592933ff5e07435e797e901785c8acc4f414f60b941cdc";
        const string MatDir = "Assets/Materials/World/Wufeng_";
        static readonly Dictionary<string, string> Slots = new Dictionary<string, string>
        {
            {"Mat_Granite","Granite_Masonry"}, {"Mat_Tile","Jiangnan_Tile"}, {"Mat_Brick","Brick_Masonry"},
            {"Mat_Timber","Timber_Warm"}, {"Mat_Steel","Steel_Dark"}, {"Mat_Concrete","Platform_Concrete"},
            {"Mat_EnamelBlue","Enamel_Blue"}, {"Mat_RedSignal","Red_Signal"},
            {"Mat_LampWarm","Lamp_Warm"}, {"Mat_WindowLit","Window_Lit"}
        };

        // References are deliberately transient. Reopening the tool never mutates a loaded scene.
        [NonSerialized] Transform draft;
        [NonSerialized] Run run;
        [NonSerialized] bool moving;
        [NonSerialized] double stamp;
        [NonSerialized] string issue;
        [NonSerialized] string metrics;
        [NonSerialized] bool fast = true;
        Vector2 scroll;

        [MenuItem(MenuPath)]
        public static void Open()
        {
            var window = GetWindow<WufengShedReview>("车棚排演");
            window.minSize = new Vector2(352, 362);
            window.Show();
        }

        void OnEnable()
        {
            SceneView.duringSceneGui -= DrawRoute;
            SceneView.duringSceneGui += DrawRoute;
            EditorApplication.playModeStateChanged -= StopOnPlay;
            EditorApplication.playModeStateChanged += StopOnPlay;
            issue = Audit(out float metres, out float squeeze, out float radius);
            metrics = $"脚本动线 {metres:F1} m • 侧身段约 {squeeze:F1} m • 最小半径 {radius:F3} m";
        }

        void OnDisable()
        {
            moving = false;
            SceneView.duringSceneGui -= DrawRoute;
            EditorApplication.playModeStateChanged -= StopOnPlay;
            SceneView.RepaintAll();
        }

        void StopOnPlay(PlayModeStateChange _) { moving = false; run = null; draft = null; }

        static bool IsSingleUntitledScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            return !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
                   PrefabStageUtility.GetCurrentPrefabStage() == null && SceneManager.sceneCount == 1 &&
                   scene.IsValid() && scene.isLoaded && string.IsNullOrEmpty(scene.path) &&
                   !EditorSceneManager.IsPreviewScene(scene);
        }

        static bool CanCreate() => IsSingleUntitledScene() && SceneManager.GetActiveScene().rootCount == 0 &&
                                   !SceneManager.GetActiveScene().isDirty;

        bool Attached() => draft != null && run != null && IsSingleUntitledScene() &&
            draft.gameObject.scene == SceneManager.GetActiveScene() && draft.parent == null &&
            draft.name == RootName && draft.gameObject.scene.rootCount == 1 &&
            (draft.lossyScale - Vector3.one).sqrMagnitude < .00001f &&
            draft.Find("Shed_Shell") && draft.Find("Cutaway_Proxy") && draft.Find("Story") && draft.Find("Marks");

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("雾峰  /  老陈车棚    EP01", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("只演出车棚一幕，不接正式驾驶、存档或任务。", EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space();
            if (!string.IsNullOrEmpty(issue)) EditorGUILayout.HelpBox(issue, MessageType.Error);
            if (!Attached())
            {
                moving = false;
                EditorGUILayout.HelpBox("先保存自己的工作，再用 File → New Scene → Empty 打开单个全新空场景。此工具只生成独立白盒，不打开、关闭或保存其他场景。", MessageType.Info);
                using (new EditorGUI.DisabledScope(!CanCreate()))
                    if (GUILayout.Button("在空场景生成车棚白盒", GUILayout.Height(32))) Generate();
                if (IsSingleUntitledScene() && SceneManager.GetActiveScene().rootCount == 1)
                {
                    var existing = SceneManager.GetActiveScene().GetRootGameObjects()[0];
                    if (existing.name == RootName && existing.transform.Find("Marks") &&
                        existing.transform.Find("Shed_Shell") && existing.transform.Find("Cutaway_Proxy") && existing.transform.Find("Story"))
                    {
                        if (GUILayout.Button("重新接入未保存的白盒，从头排演"))
                        {
                            draft = existing.transform;
                            if (Audit(out _, out _, out _) == null) ResetRun();
                        }
                    }
                }
                EditorGUILayout.LabelField("请使用 Scene 视图并开启 Gizmos，不需按 Play。生成后可 Ctrl+Z 撤销。", EditorStyles.wordWrappedLabel);
            }
            else
            {
                int n = Sequence.Length;
                EditorGUI.ProgressBar(EditorGUILayout.GetControlRect(false, 20), (float)run.Index/n,
                    $"已完成 {run.Index}/{n}");
                EditorGUILayout.Space();
                if (!run.Done)
                {
                    EditorGUILayout.LabelField($"{run.Index+1:00}   {run.Current.Title}", EditorStyles.boldLabel);
                    EditorGUILayout.LabelField(run.Current.Note, EditorStyles.wordWrappedLabel);
                    float d = run.Feet.Distance(run.Current.Goal);
                    string state = run.Arrived ? "已到位" : moving ? "移动中" : "等待走位";
                    EditorGUILayout.LabelField($"{state}   |   距本段终点直线 {d:F2} m");
                    EditorGUILayout.BeginHorizontal();
                    using (new EditorGUI.DisabledScope(run.Arrived))
                    {
                        if (GUILayout.Button(moving ? "暂停" : "沿线走位"))
                        { moving = !moving; stamp = EditorApplication.timeSinceStartup; }
                        if (GUILayout.Button("快走完本段"))
                        { moving = false; run.Walk(float.MaxValue); SceneView.RepaintAll(); }
                    }
                    EditorGUILayout.EndHorizontal();
                    fast = EditorGUILayout.ToggleLeft("四倍预演速度", fast);
                    string label = run.At(Beat.Zhang) ? (run.Talking ? "对话正常结束" : "开始交谈") :
                        run.At(Beat.ThreeCalls) ? $"第 {run.Calls+1} 声喊话" :
                        run.At(Beat.Signature) ? "张工签名，结束本幕" : "确认动作";
                    using (new EditorGUI.DisabledScope(!run.Arrived))
                    {
                        if (GUILayout.Button(label, GUILayout.Height(29)))
                        {
                            moving = false;
                            if (run.Confirm(run.Feet, Floor)) ApplyProps();
                        }
                    }
                    if (run.Talking && GUILayout.Button("中断谈话，不计进度")) run.CancelTalk();
                    if (GUILayout.Button(run.At(Beat.Brake) || run.At(Beat.ReturnBox) ? "切到张工的动作机位" : "从当前脚位看向本段道具")) FocusPoint();
                }
                else EditorGUILayout.HelpBox("排演完成：张工已签名。团子留在驾驶台，豆包留在车库。未写入正式任务。", MessageType.Info);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("整棚俯视")) Overview();
                bool cut = draft.Find("Cutaway_Proxy").gameObject.activeSelf;
                if (GUILayout.Button(cut ? "显示原车棚" : "无顶剖视")) SetCutaway(!cut);
                if (GUILayout.Button("从头排演")) ResetRun();
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.Space();
                EditorGUILayout.LabelField(metrics, EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.HelpBox("浅蓝为待走路线，橙色为侧身。按车体包络估算，未含踏板等突出件。车尾有 7.15 m 在棚外，后方地坪只供预演。移动模型后需重新验证。", MessageType.Warning);
            }
            EditorGUILayout.EndScrollView();
        }

        void Update()
        {
            if (!moving) return;
            if (!Attached() || run.Done) { moving = false; return; }
            double now = EditorApplication.timeSinceStartup;
            float dt = Mathf.Clamp((float)(now - stamp), 0, .10f);
            stamp = now;
            float speed = Clearance(run.Feet) < Stand + Skin ? 1.15f : 3.2f;
            run.Walk(dt * speed * (fast ? 4 : 1));
            if (run.Arrived) moving = false;
            SceneView.RepaintAll(); Repaint();
        }

        Vector3 World(Pt p, float h = 0) => draft.TransformPoint(new Vector3(p.X, Floor+h, p.Z));

        void DrawRoute(SceneView view)
        {
            if (Event.current.type != EventType.Repaint || !Attached()) return;
            var oldDepth = Handles.zTest;
            Color oldColor = Handles.color;
            try
            {
                Handles.zTest = CompareFunction.Always;
                Pt from = run.Feet;
                Color mint = new Color(.27f, .95f, .96f), warn = new Color(1,.56f,.08f);
                if (!run.Done)
                {
                    for (int i=run.Waypoint; i<run.Current.Path.Length; ++i)
                    {
                        Pt to = run.Current.Path[i];
                        float span = from.Distance(to);
                        int count = Math.Max(1, Mathf.CeilToInt(span/.12f));
                        for (int j=0;j<count;j++)
                        {
                            Pt a = from.Towards(to, span*j/count), b = from.Towards(to, span*(j+1)/count);
                            Handles.color = Clearance(a) < Stand + Skin ? warn : mint;
                            Handles.DrawLine(World(a,.04f),World(b,.04f),3);
                        }
                        from = to;
                    }
                    Handles.color = mint;
                    Handles.DrawWireDisc(World(run.Current.Goal,.05f), Vector3.up, Radius, 2f);
                    Handles.Label(World(run.Current.Goal,.65f), run.Current.Title);
                }
                Handles.color = Clearance(run.Feet) < Stand + Skin ? warn : Color.white;
                Handles.DrawSolidDisc(World(run.Feet,.06f),Vector3.up,.19f);
                Handles.DrawWireDisc(World(run.Feet,.06f),Vector3.up, Clearance(run.Feet) < Stand + Skin ? Squeeze : Stand);
                Handles.Label(World(new Pt(-1.78f,-2.5f),.45f),"0.675 m · 侧身");
                Handles.Label(World(new Pt(0,Tail),.4f),"车尾 / 站位提案");
            }
            finally { Handles.zTest = oldDepth; Handles.color = oldColor; }
        }

        static SceneView View() => SceneView.lastActiveSceneView ?? GetWindow<SceneView>();
        void SetCutaway(bool cut)
        {
            draft.Find("Shed_Shell").gameObject.SetActive(!cut);
            draft.Find("Cutaway_Proxy").gameObject.SetActive(cut);
            SceneView.RepaintAll();
        }

        void Overview()
        {
            SetCutaway(true);
            var view = View();
            view.LookAt(World(new Pt(0,-4.25f)), Quaternion.Euler(90,90,0), 15.8f, true, true);
            view.Repaint();
        }

        void FocusPoint()
        {
            if (!Attached() || run.Done) return;
            SetCutaway(false);
            var view = View();
            Vector3? eyeOverride = null;
            Vector3 aim = World(run.Current.Goal,1.05f);
            switch (run.Current.Id)
            {
                case Beat.Zhang: aim = World(new Pt(1.10f,3.56f),1.47f); break;
                case Beat.ReturnBox: eyeOverride = World(new Pt(-1.76f, .41f), 1.64f); goto case Beat.Box;
                case Beat.Box: aim = draft.TransformPoint(-2.55f,1.17f,-1.11f); break;
                case Beat.NoseCheck: aim = World(new Pt(0,Nose),.58f); break;
                case Beat.Axles: aim = World(new Pt(-1.4f,-13f),.57f); break;
                case Beat.Hood: aim = World(new Pt(1.48f,-3.7f),1.31f); break;
                case Beat.Brake: eyeOverride = World(new Pt(2.62f,-5.0f),1.44f); aim = World(new Pt(1.45f,-5.95f),.54f); break;
                default: aim = World(new Pt(1.27f,1.05f),1.96f); break;
            }
            Vector3 eye = eyeOverride ?? World(run.Feet,1.58f);
            Vector3 delta = aim-eye;
            if (delta.sqrMagnitude < .001f) return;
            float size = Mathf.Max(.2f, delta.magnitude * Mathf.Sin(view.camera.fieldOfView * Mathf.Deg2Rad * .5f));
            view.LookAt(aim,Quaternion.LookRotation(delta,Vector3.up),size,false,true); view.Repaint();
        }

        void ResetRun()
        {
            moving = false; run = new Run(); issue = null;
            ApplyProps(); Overview();
        }

        void ApplyProps()
        {
            Transform story = draft.Find("Story");
            void Show(string name, bool active)
            {
                var t = story.Find(name);
                if (t != null && t.gameObject.activeSelf != active) t.gameObject.SetActive(active);
            }
            Pt zhang = ZhangAt(run.Done ? Beat.Signature : run.Current.Id);
            var actor = draft.Find("Crew/Zhang");
            var body = draft.Find("Segmented_Clearance/Zhang_Mark");
            if (actor) actor.localPosition = new Vector3(zhang.X,Floor,zhang.Z);
            if (body) body.localPosition = new Vector3(zhang.X,Floor+.85f,zhang.Z);
            bool box = run.Passed(Beat.Zhang), covered = run.Passed(Beat.Box);
            bool first = run.Passed(Beat.FirstCall), rescued = run.Passed(Beat.Hood);
            bool returned = run.Passed(Beat.ReturnBox), log = run.Passed(Beat.Brake);
            Show("Box", box); Show("MousePair", box && !covered);
            Show("ClothLid", covered); Show("ShiftBook", box);
            Show("Squeak",first && !rescued); Show("DoubaoHood", first && !rescued);
            Show("OilyRag", first && !rescued); Show("Wrench", returned);
            Show("RagInBin", returned); Show("TuanziOnLog", log && !run.Done);
            Show("TuanziAside", run.Done); Show("Signature", run.Done);
            SceneView.RepaintAll(); Repaint();
        }

        void Generate()
        {
            if (!CanCreate()) return;
            issue = Audit(out _,out _,out _);
            if (issue != null) return;
            Transform created = null;
            try
            {
                if (AssetDatabase.AssetPathToGUID(Model) != ModelGuid)
                    throw new InvalidOperationException("车棚模型 GUID 不符，未生成。请确认目标分支与 FBX。");
                using (var sha = System.Security.Cryptography.SHA256.Create())
                using (var stream = System.IO.File.OpenRead(System.IO.Path.Combine(Application.dataPath, Model.Substring(7))))
                {
                    string hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
                    if (!string.Equals(hash, ModelHash, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("FBX 与已核对的模型不同。工作台、地沟与站位须重新量测，未生成。");
                }
                var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
                if (!fbx || fbx.GetComponentInChildren<MeshFilter>(true) == null ||
                    fbx.GetComponentInChildren<Collider>(true) || fbx.GetComponentInChildren<MonoBehaviour>(true))
                    throw new InvalidOperationException("缺少有效 FBX，或模型已含脚本/碰撞体。请检查 LFS 和导入设置。");
                created = new GameObject(RootName).transform;
                var shell = Obj.Instantiate(fbx,created,false);
                shell.name = "Shed_Shell"; shell.transform.localPosition = Vector3.zero;
                shell.transform.localRotation = Quaternion.identity;
                var renderers = shell.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) throw new InvalidOperationException("没有车棚渲染网格。");
                Bounds b = renderers[0].bounds;
                foreach (var r in renderers)
                {
                    b.Encapsulate(r.bounds);
                    var slots = r.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        if (slots[i] == null) continue;
                        string slot = slots[i].name.Split('.')[0];
                        if (Slots.TryGetValue(slot,out string name)) slots[i] = Paint(name);
                    }
                    r.sharedMaterials = slots;
                }
                if (b.size.x < 6.45f || b.size.x > 10.5f || b.size.z < 17.9f || b.size.z > 22f ||
                    b.size.y < 6.2f || b.size.y > 9.5f || Mathf.Abs(b.center.z) > .65f ||
                    Mathf.Abs(b.center.x) > .65f || Mathf.Abs(b.min.y + 1.05f) > .25f)
                    throw new InvalidOperationException($"车棚轴向/尺寸发生变化，停止：{b}。");
                BuildParts(created);
                Undo.RegisterCreatedObjectUndo(created.gameObject,"Create independent Wufeng shed review");
                draft = created;
            }
            catch (Exception ex)
            {
                if (created != null) Obj.DestroyImmediate(created.gameObject);
                issue = ex.Message; return;
            }
            ResetRun();
        }

        static Material Paint(string name)
        {
            string file = MatDir + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(file);
            if (m == null) throw new InvalidOperationException("未找到项目材质：" + file);
            return m;
        }

        static Transform Group(Transform parent, string name)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent,false);
            return t;
        }

        static Transform Part(Transform parent,string name,string paint,float x,float y,float z,
            float w,float h,float l,PrimitiveType kind=PrimitiveType.Cube)
        {
            GameObject go = GameObject.CreatePrimitive(kind);
            go.name = name;
            Collider collider = go.GetComponent<Collider>();
            if (collider) Obj.DestroyImmediate(collider);
            var t = go.transform;
            t.SetParent(parent,false);
            t.localPosition = new Vector3(x,y,z);
            t.localScale = new Vector3(w,h,l);
            go.GetComponent<Renderer>().sharedMaterial = Paint(paint);
            return t;
        }

        static void Solid(Transform parent,string name,float x,float y,float z,float w,float h,float l)
        {
            var t = Group(parent,name);
            t.localPosition = new Vector3(x,y,z);
            t.gameObject.AddComponent<BoxCollider>().size = new Vector3(w,h,l);
        }

        static void BuildParts(Transform root)
        {
            const string metal="Steel_Dark", white="White_Paint", blue="Enamel_Blue", amber="Tactile_Yellow";
            const string timber="Timber_Warm", ink="Red_Signal", concrete="Platform_Concrete";
            const PrimitiveType ball = PrimitiveType.Sphere;
            var physics = Group(root,"Segmented_Clearance");
            foreach (var b in Obstacles)
                Solid(physics,b.Id,b.X,Floor+b.Height/2,b.Z,b.W,b.Height,b.L);
            Solid(physics,"Mock_Level_Deck",0,Floor-.12f,(MinZ+MaxZ)/2,2*HalfDeck,.24f,MaxZ-MinZ);
            // The authored FBX is a single mesh. Never delete triangles to expose the roof:
            // toggle a labelled, read-only dimension surrogate instead, retaining the actual mesh.
            var cut=Group(root,"Cutaway_Proxy");
            Part(cut,"Deck",concrete,0,Floor-.105f,0,2*HalfDeck,.21f,18);
            Part(cut,"Wall","Brick_Masonry",-3.30f,Floor+.33f,0,.36f,.66f,18f);
            Part(cut,"Bench",timber,-2.55f,.90f,-2.4f,.85f,.08f,3.4f);
            Part(cut,"Bench_Support",metal,-2.55f,.54f,-2.4f,.76f,.64f,3.1f);
            foreach (var b in Obstacles)
            {
                if (b.Id.StartsWith("Shed_Drum",StringComparison.Ordinal))
                    Part(cut,b.Id,metal,b.X,Floor+b.Height/2,b.Z,b.W,b.Height/2,b.L,PrimitiveType.Cylinder);
                if (b.Id.StartsWith("Shed_Post",StringComparison.Ordinal))
                    Part(cut,b.Id,metal,b.X,Floor+.4f,b.Z,b.W,.8f,b.L);
            }
            var deck = Group(root,"Review_Apron");
            Part(deck,"Temporary_Extension",concrete,0,Floor-.08f,(MinZ-9)/2,2*HalfDeck,.16f,-9-MinZ);
            Part(deck,"Temporary_Pit_Cover",metal,0,Floor-.025f,0,1.40f,.056f,18);
            Part(deck,"Sealed_Vent",metal,0,Floor+.015f,8.04f,.92f,.03f,.48f);
            for(int i=0;i<7;i++) Part(deck,"Louvre_"+i,concrete,-.36f+i*.12f,Floor+.034f,8.04f,.048f,.012f,.43f);
            for(int side=-1;side<=1;side+=2)
            {
                Part(deck,"Track_Cue_"+side,metal,.72f*side,Floor+.012f,-4.25f,.06f,.024f,26.4f);
                Part(deck,"Apron_End_"+side,amber,2.40f*side,Floor+.006f,-17.40f,1.45f,.012f,.07f);
            }
            var train = Group(root,"NF5K_Proxy_No_Drive");
            float centre = (Tail+Nose)*.5f;
            Part(train,"Underframe",metal,0,.94f,centre,2.72f,.43f,Nose-Tail);
            Part(train,"Body",blue,0,1.53f,centre,HalfCar*2,.78f,Nose-Tail);
            Part(train,"Belt",white,0,1.84f,centre,2.902f,.095f,Nose-Tail);
            Part(train,"Rear",blue,0,2.42f,centre-1.36f,2.9f,1.02f,Nose-Tail-2.72f);
            Part(train,"Roof",white,0,3.08f,centre,2.90f,.32f,Nose-Tail);
            Part(train,"CabFace",metal,0,2.42f,1.93f,2.82f,1.0f,.10f);
            Part(train,"Dash",metal,0,2.025f,1.15f,2.8f,.18f,.65f);
            Part(train,"Hood",metal,1.447f,1.55f,-3.7f,.012f,.72f,1.15f);
            for(int i=0;i<6;i++) Part(train,"HoodLouvre_"+i,white,1.460f,1.28f+i*.1f,-3.70f,.018f,.025f,.98f);
            Part(train,"Pilot",metal,0,.70f,1.90f,2.58f,.48f,.2f);
            foreach (float z in new[]{.14f,-1.35f,-12.55f,-14.03f})
                foreach (int side in new[]{-1,1})
                    Part(train,"Wheel",metal,side*1.1f,.67f,z,.93f,.12f,.93f,PrimitiveType.Cylinder)
                        .localRotation=Quaternion.Euler(0,0,90);

            var marks=Group(root,"Marks");
            Group(marks,"Arrival").localPosition=new Vector3(Entry.X,Floor,Entry.Z);
            foreach (var cue in Sequence)
            {
                var a = Group(marks,$"CH01_Review_{(int)cue.Id:00}_{cue.Id}");
                a.localPosition = new Vector3(cue.Goal.X, Floor, cue.Goal.Z);
            }
            var crew = Group(root,"Crew");
            void Person(string who,float x,float z,float height,string colour)
            {
                var actor=Group(crew,who);
                actor.localPosition=new Vector3(x,Floor,z);
                Part(actor,"Body",colour,0,(height-.3f)/2,0,.40f,(height-.3f)/2,.40f,PrimitiveType.Capsule);
                Part(actor,"Head",white,0,height-.15f,0,.29f,.30f,.29f,ball);
            }
            Person("Zhang",1.10f,3.56f,1.70f,blue);
            Person("Xingning",-2.85f,-5.75f,1.52f,amber);
            Part(crew,"WasteBin",metal,-2.78f,Floor+.26f,-4.65f,.40f,.26f,.40f,PrimitiveType.Cylinder);

            var s = Group(root,"Story");
            var box=Group(s,"Box");
            Part(box,"Bottom",timber,-2.55f,.960f,-1.11f,.56f,.04f,.49f);
            for(int side=-1;side<=1;side+=2)
            {
                Part(box,"Side",timber,-2.55f+.26f*side,1.076f,-1.11f,.04f,.25f,.49f);
                Part(box,"End",timber,-2.55f,1.076f,-1.11f+.225f*side,.50f,.25f,.04f);
            }
            var mice=Group(s,"MousePair");
            Part(mice,"Tuanzi",amber,-2.66f,1.17f,-1.11f,.18f,.18f,.21f,ball);
            Part(mice,"Doubao",timber,-2.43f,1.16f,-1.13f,.18f,.16f,.22f,ball);
            Part(s,"ClothLid",white,-2.55f,1.217f,-1.11f,.59f,.032f,.51f);
            Part(s,"Wrench",metal,-2.55f,1.25f,-1.11f,.405f,.038f,.064f).localRotation=Quaternion.Euler(0,23,0);
            Part(s,"ShiftBook",white,-2.52f,.958f,-1.73f,.36f,.036f,.26f);
            Part(s,"Flashlight",metal,-2.52f,.988f,-2.09f,.26f,.096f,.096f);
            Part(s,"Lens",amber,-2.38f,.988f,-2.09f,.035f,.118f,.118f);
            Part(s,"Squeak",amber,1.478f,1.66f,-3.70f,.03f,.09f,.10f,ball);
            Part(s,"DoubaoHood",timber,1.493f,1.50f,-3.70f,.12f,.16f,.23f,ball);
            Part(s,"OilyRag",white,1.482f,1.36f,-3.72f,.10f,.135f,.205f,ball);
            Part(s,"RagInBin",white,-2.78f,.747f,-4.65f,.22f,.09f,.20f,ball);
            Part(s,"DepartureLog",white,1.15f,2.13f,1.14f,.37f,.03f,.31f);
            Part(s,"TuanziOnLog",amber,1.15f,2.236f,1.14f,.22f,.18f,.24f,ball);
            Part(s,"TuanziAside",amber,.78f,2.205f,1.22f,.22f,.18f,.24f,ball);
            Part(s,"Signature",ink,1.18f,2.148f,1.16f,.16f,.006f,.025f).localRotation=Quaternion.Euler(0,24,0);
        }
    }
}
