using System;
using System.Collections.Generic;
using RailwayRenaissance.Cab;
using RailwayRenaissance.UI.Interact;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using static RailwayRenaissance.World.EditorTools.Crossing185.CrossingSequence;

namespace RailwayRenaissance.World.EditorTools.Crossing185
{
    // Scope: one live WufengCorridor_V1 scene in the editor. No player build, prefab
    // changes, persistence, forced train commands or synthetic quest reports.
    [InitializeOnLoad]
    internal static class WufengCrossing
    {
        internal const string SceneName = "WufengCorridor_V1";
        internal const string Menu = "Railway/World/雾峰道口/";
        const string TogglePath = Menu + "K0+185 道口精修（本次编辑器会话）";
        const string SessionKey = "RailwayRenaissance.World.K185.Session.v1";
        internal static CrossingPass Current { get; private set; }
        static int lastFrame = -1;

        static WufengCrossing()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode) Listen();
                if (state == PlayModeStateChange.ExitingPlayMode || state == PlayModeStateChange.EnteredEditMode)
                    Remove();
            };
            AssemblyReloadEvents.beforeAssemblyReload += Remove;
            if (EnabledForSession) EditorApplication.delayCall += Listen;
        }

        internal static bool EnabledForSession
        {
            get => SessionState.GetBool(SessionKey, false);
            set
            {
                SessionState.SetBool(SessionKey, value);
                if (value) Listen(); else Remove();
            }
        }

        [MenuItem(TogglePath)]
        static void Toggle()
        {
            EnabledForSession = !EnabledForSession;
            Debug.Log("[WF185] " + (EnabledForSession ? "预览已开启。进入雾峰走廊，在控制箱前按 P 保持落杆。"
                : "已还原原场景部件。"));
        }

        [MenuItem(TogglePath, true)]
        static bool Validate()
        {
            UnityEditor.Menu.SetChecked(TogglePath, EnabledForSession);
            return true;
        }

        static void Listen()
        {
            if (!EnabledForSession || !EditorApplication.isPlaying) return;
            EditorApplication.update -= Update;
            EditorApplication.update += Update;
            lastFrame = -1;
        }

        static void Update()
        {
            if (!EditorApplication.isPlaying || !EnabledForSession) { Remove(); return; }
            if (EditorApplication.isPaused || Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            try
            {
                if (Current != null && !Current.Ready) { Current.Dispose(); Current = null; }
                if (WufengSite.Building || Time.frameCount < 4) return;
                if (Current == null)
                {
                    var scene = SceneManager.GetSceneByName(SceneName);
                    if (!scene.IsValid() || !scene.isLoaded) return;
                    Current = new CrossingPass();
                    Current.Install(scene);
                }
                Current.Update();
            }
            catch (Exception ex)
            {
                EnabledForSession = false;
                Debug.LogException(ex);
            }
        }

        static void Remove()
        {
            EditorApplication.update -= Update;
            Current?.Dispose();
            Current = null;
        }
    }

    internal sealed class CrossingPass : IDisposable
    {
        const string Folder = "Assets/Editor/World/WufengCrossing/";
        const float HalfRoad = 2.7f;
        internal const string CancelledStillClosed = "本箱保持已解除，仍不抬杆";
        internal const float BoomBase = 3.777f;
        static readonly int RoadId = Shader.PropertyToID("_Road"), RailId = Shader.PropertyToID("_Rail");
        static readonly Vector3 Hinge = new(3.13f,1.093f,BoomBase);
        static readonly Vector3 ConsoleAt = new(6.62f,0,-3.297f);
        readonly List<Action> revert = new();
        readonly Dictionary<string, Mesh> parts = new();
        readonly Transform[] booms = new Transform[2];
        readonly CrossingSequence sequence = new();
        readonly CrossingTrace trace = new();
        readonly CrossingDeskInput key = new();
        readonly Queue<string> events = new();
        WufengCorridorTrainBridge walker;
        CabConsistFollower middle, tail;
        CabRailMotion motion;
        CabSimulationDriver driver;
        Material material, boomAuraMaterial;
        Mesh boomAuraMesh;
        InteractPanel hint;
        int lastStatus = -1;
        double previousTime, nextFindCars;
        double lastCommandAt = double.NegativeInfinity;
        internal bool OperatorHold { get; private set; }
        internal string LastCommand { get; private set; } = "";
        internal CrossingTrace Trace => trace;
        internal bool CanCommand => Ready && !EditorApplication.isPaused && key.Ready(Time.unscaledTimeAsDouble);
        internal bool NativeHold => Gate && Gate.isActiveAndEnabled && Gate.IsClosed;
        internal LevelCrossingGate Gate { get; private set; }
        internal SemaphoreSignal Signal { get; private set; }
        internal Transform Origin { get; private set; }
        internal Transform Board { get; private set; }
        internal CrossingSequence State => sequence;
        internal IEnumerable<string> Events => events;
        internal bool Ready => Origin && Gate && Gate.gameObject.scene.isLoaded;
        internal bool SignalAvailable => Signal && Signal.isActiveAndEnabled;
        internal string SignalName => !SignalAvailable ? "无信号" : Signal.IsProceed ? "绿灯" : "红灯";
        internal string TrackName => sequence.Track switch
        {
            Zone.Clear => "道口空闲", Zone.Approaching => trace.Stopped ? "道口附近有车" :
                trace.Leaving ? "列车正在离开" : trace.FromStation ? "雾峰侧来车" : "茶山侧来车",
            Zone.Occupied => trace.Stopped ? "列车停在道口" :
                trace.Forward && Station>Crossing+2.7 ? "车尾未过" : "列车占用", _ => "位置不明"
        };
        internal string RoadName => sequence.Road switch
        {
            Phase.Open => "可放行", Phase.Warning => "准备落杆", Phase.Lowering => "落杆中",
            Phase.Waiting => "等待抬杆", Phase.Raising => "抬杆中", _ => "已落杆"
        };
        internal string SourceName => (OperatorHold,NativeHold) switch
        {
            (true,true) => "值班保持、手柄保持",
            (true,false) => "值班保持",
            (false,true) => "手柄保持",
            _ => "自动"
        };
        internal string Reason => sequence.Track switch
        {
            Zone.Unknown => trace.Error switch
            {
                CrossingTrace.Fault.Source => "定位丢失",
                CrossingTrace.Fault.Cars => "末车位置不明",
                CrossingTrace.Fault.OffRoute => "线路不一致",
                CrossingTrace.Fault.Pose => "车位与线路不符",
                CrossingTrace.Fault.Jump => "车位突然变化",
                CrossingTrace.Fault.Recovering => "正在确认车位",
                _ => "车位不明"
            },
            Zone.Occupied or Zone.Approaching => TrackName,
            _ => sequence.Held ? SourceName : "道口已空"
        };
        internal string Remaining => sequence.RemainingSeconds>.01 ?
            $"约 {Math.Ceiling(sequence.RemainingSeconds).ToString("0")} 秒" : "";
        internal string LastTrigger { get; private set; } = "";
        internal double Crossing { get; private set; }
        internal double Trail => motion ? motion.TrailingMetres : double.NaN;
        internal double Station => motion ? motion.Station : double.NaN;
        internal CabRailMotion Motion => motion;

        internal static void Need(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("[WF185] " + message);
        }

        static T Unique<T>(Scene scene, string name = null) where T : Component
        {
            T match = null;
            foreach (var candidate in Object.FindObjectsByType<T>())
            {
                if (candidate.gameObject.scene != scene || (name != null && candidate.name != name)) continue;
                Need(!match,"ambiguous " + typeof(T).Name);
                match = candidate;
            }
            return match;
        }

        internal void Install(Scene scene)
        {
            Need(Application.isPlaying && scene.name == WufengCrossing.SceneName, "only available in corridor Play Mode");
            var alignment = Unique<RailwayCorridorAlignment>(scene);
            Gate = Unique<LevelCrossingGate>(scene);
            Signal = Unique<SemaphoreSignal>(scene,"Semaphore_Wufeng_Out");
            Need(alignment && Gate && Signal, "expected native alignment, gate and Wufeng departure semaphore");
            var slab = Gate.transform.Find("Crossing_Road_Slab")?.GetComponent<BoxCollider>();
            Crossing = alignment.CrossingWufengS;
            var sample = alignment.SampleAt(Crossing);
            Need(slab && slab.enabled && Math.Abs(Crossing-185) < .01 &&
                (slab.bounds.size-new Vector3(52,.24f,2*HalfRoad)).sqrMagnitude < .0001f &&
                (slab.bounds.center - sample.Position + Vector3.up*.14f).sqrMagnitude < .0001f &&
                Vector3.Dot(sample.Right,Vector3.right) > .99999f &&
                Vector3.Dot(sample.Forward,Vector3.back) > .99999f,
                "existing crossing no longer matches surveyed dimensions");
            var anchor = alignment.SampleAt(alignment.SignalWufengS);
            var nativeLens = Signal.transform.Find("Signal_Lens");
            var nativeLamp = Signal.transform.Find("Signal_Light")?.GetComponent<Light>();
            Need(nativeLamp && nativeLens && nativeLens.TryGetComponent<Renderer>(out _) && 
                (nativeLens.localPosition-new Vector3(0,4.30f,.25f)).sqrMagnitude<.0001f &&
                (nativeLens.localScale-Vector3.one*.20f).sqrMagnitude<.0001f,
                "native lens seat changed");
            Need((Signal.transform.position - anchor.Position - anchor.Right*2.45f + Vector3.up*.45f).sqrMagnitude < .005f,
                "native semaphore position changed");
            walker = Unique<WufengCorridorTrainBridge>(scene);
            motion = Unique<CabRailMotion>(scene);
            driver = Unique<CabSimulationDriver>(scene);
            middle = Unique<CabConsistFollower>(scene,"Car2_Intermediate");
            tail = Unique<CabConsistFollower>(scene,"Car3_Tail");
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"WF_Crossing_Review.fbx");
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Folder+"WF_Crossing.shader");
            var print = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"WF_Crossing_Print.png");
            Need(asset && shader && print && shader.isSupported && !ShaderUtil.ShaderHasError(shader),
                "kit/atlas missing or shader unsupported");
            foreach (var mf in asset.GetComponentsInChildren<MeshFilter>(true))
            {
                Need(mf.sharedMesh && mf.sharedMesh.subMeshCount == 1, "empty or split model");
                parts.Add(mf.name,mf.sharedMesh);
            }
            Need(parts.Count == 5 && Mathf.Abs(parts["Boom"].bounds.min.x+6.156f)<.02f &&
                Mathf.Abs(parts["Deck"].bounds.max.z-3.46f)<.05f,
                "unexpected FBX basis, dimensions or node count");
            material = new Material(shader) { name="WF185 | cast iron and enamel", hideFlags=HideFlags.HideAndDontSave };
            material.SetTexture("_BaseMap",print);
            var halo=AssetDatabase.LoadAssetAtPath<Shader>(Folder+"WF_Boom_Aura.shader");
            if (halo && halo.isSupported && !ShaderUtil.ShaderHasError(halo))
            {
                boomAuraMesh=BuildBoomAura();
                boomAuraMaterial=new Material(halo)
                {
                    name="WF185 | painted boom soft edge", hideFlags=HideFlags.HideAndDontSave
                };
                boomAuraMaterial.SetTexture("_BaseMap",print);
            }
            Origin = new GameObject("WF185_Review").transform;
            SceneManager.MoveGameObjectToScene(Origin.gameObject,scene);
            Origin.SetPositionAndRotation(sample.Position,Quaternion.LookRotation(-sample.Forward,sample.Up));
            MeshNode(Origin,"Deck",Vector3.zero);
            Board = MeshNode(Origin,"Console",ConsoleAt);
            Box(Board, new Vector3(0,.673f,0),new Vector3(1.31f,2.21f,.67f));
            Box(Board, new Vector3(-.006f,-.312f,.523f),new Vector3(1.68f,.585f,.484f));
            var dress = MeshNode(Origin,"SignalDress",Origin.InverseTransformPoint(Signal.transform.position));
            dress.rotation = Signal.transform.rotation;
            // Leave the original renderer bound. Its aspect can still update for the native light
            // and the exact renderer visibility is put back when this preview is disabled.
            MaskNativeRenderers(nativeLens);
            // Its old near-surface point light painted the shell white. Still use the
            // original aspect-coloured light for a little spill; only its gain changes here.
            float previousLampGain=nativeLamp.intensity;
            revert.Add(()=>{ if (nativeLamp) nativeLamp.intensity=previousLampGain; });
            nativeLamp.intensity=previousLampGain*.0667f;
            for (int side=0;side<2;side++)
            {
                var a = MeshNode(Origin,"Approach",Vector3.zero);
                a.localRotation = Quaternion.Euler(0,side==0 ? -90 : 90,0);
                var boom = booms[side] = MeshNode(a,"Boom",Hinge);
                if(boomAuraMesh && boomAuraMaterial)
                {
                    var soft=new GameObject("BoomAura");
                    soft.transform.SetParent(boom,false);
                    soft.AddComponent<MeshFilter>().sharedMesh=boomAuraMesh;
                    var layer=soft.AddComponent<MeshRenderer>();
                    layer.sharedMaterial=boomAuraMaterial;
                    layer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    layer.receiveShadows=false;
                    layer.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off;
                    layer.reflectionProbeUsage=UnityEngine.Rendering.ReflectionProbeUsage.Off;
                }
                Box(boom,new Vector3(-3.057f,0,0),new Vector3(6.17f,.124f,.105f));
                Box(a,new Vector3(3.16f,1.565f,4.94f),new Vector3(.205f,4.15f,.205f));
                Box(a,new Vector3(-2.965f,.215f,BoomBase),new Vector3(.193f,1.623f,.194f));
                Box(a,new Vector3(-2.961f,.147f,7.87f),new Vector3(.18f,.99f,3.68f));
                Box(a,new Vector3(2.976f,.147f,9.03f),new Vector3(.18f,.99f,1.915f));
                Mask(side,a);
            }
            previousTime = Time.timeAsDouble;
            Advance(0);
            Physics.SyncTransforms();
            Debug.Log($"[WF185] Class={motion?.GetType().Name}, station={Station:F2}, followers={Trail:F2}, active={TrackName}/{RoadName}; no changes to route or quest reports.");
        }

        static Mesh BuildBoomAura()
        {
            var points=new List<Vector3>(60);
            var uv=new List<Vector2>(60);
            var kinds=new List<Vector2>(60);
            var faces=new List<int>(90);
            void Plane(float x,float y,float z,float w,float h,float side,bool glyph)
            {
                int n=points.Count;
                foreach(var p in new[]{new Vector2(-1,-1),new Vector2(1,-1),new Vector2(1,1),new Vector2(-1,1)})
                {
                    points.Add(new Vector3(x+p.x*w,y+p.y*h,z));
                    uv.Add(glyph?new Vector2(p.x*w,p.y*h):p);
                    kinds.Add(new Vector2(glyph?1:0,side));
                }
                faces.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
            }
            // Only the seven actual pale strips, on both outer faces of the beam.
            // 30 soft-edge triangles per arm, no cast shadows, colliders or dynamic lights.
            for(int j=1;j<14;j+=2)
            {
                float x=.011f-j*.44f-.22f;
                float h=(.135f-.00375f*j)*.5f+.056f;
                Plane(x,0,.051f,.241f,h,1,false);
                Plane(x,0,-.051f,.241f,h,-1,false);
            }
            // Sign front alone. UV is in the sign's own coordinates so the shader can
            // soften the actual pigment mask; visible lettering comes from the steel face.
            Plane(-3.126f,.006f,.077f,.177f,.177f,1,true);
            var halo=new Mesh{name="WF185 | boom-bound soft edge",hideFlags=HideFlags.HideAndDontSave};
            halo.SetVertices(points);
            halo.SetUVs(0,uv);
            halo.SetUVs(1,kinds);
            halo.SetTriangles(faces,0);
            halo.RecalculateBounds();
            return halo;
        }

        Transform MeshNode(Transform parent,string part,Vector3 local)
        {
            var obj = new GameObject(part);
            obj.transform.SetParent(parent,false);
            obj.transform.localPosition = local;
            obj.AddComponent<MeshFilter>().sharedMesh = parts[part];
            obj.AddComponent<MeshRenderer>().sharedMaterial = material;
            return obj.transform;
        }

        static void Box(Transform parent, Vector3 center, Vector3 size)
        {
            var box = parent.gameObject.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
        }

        void MaskNativeRenderers(Transform root)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                bool was = r.forceRenderingOff;
                revert.Add(()=>{ if (r) r.forceRenderingOff = was; });
                r.forceRenderingOff = true;
            }
        }

        void Mask(int side, Transform a)
        {
            // The original prefab contains its own unparented beam and an oversized
            // static collision box. Preserve the registered hazard and restore the exact
            // prior bounds. Never disable the original LevelCrossingGate or its quest anchor.
            var old = Gate.transform.Find("Crossing_Gate_"+side);
            var pivot = Gate.transform.Find("Gate_Bar_Pivot_"+side);
            Need(old && pivot,"no native gate kit");
            MaskNativeRenderers(old);
            MaskNativeRenderers(pivot);
            var hazard = old.GetComponent<BoxCollider>();
            Need(hazard,"native hazard missing");
            var center = hazard.center;
            var size = hazard.size;
            revert.Add(()=>{ if (hazard) { hazard.center = center; hazard.size = size; } });
            hazard.center = old.InverseTransformPoint(a.TransformPoint(new Vector3(3.13f,.391f,3.38f)));
            hazard.size = new Vector3(.611f,1.74f,.661f);
            for (int lamp=0;lamp<2;lamp++)
            {
                var lens = Gate.transform.Find($"Cross_Lamp_{side}_{lamp}");
                var flash = Gate.transform.Find($"Cross_Flash_{side}_{lamp}")?.GetComponent<Light>();
                Need(lens && flash,"no native lamp");
                MaskNativeRenderers(lens);
                float intensity = flash.intensity;
                revert.Add(()=>{ if (flash) flash.intensity = intensity; });
                flash.intensity = 0;
            }
        }


        Zone ReadLive(double dt)
        {
            if (!motion || !motion.isActiveAndEnabled || !motion.Vehicle || !motion.Vehicle.gameObject.activeInHierarchy ||
                !driver || !driver.isActiveAndEnabled || driver.Model == null || !Gate.isActiveAndEnabled)
                return trace.Lose(CrossingTrace.Fault.Source);
            var track=motion.Track;
            double station=motion.Station;
            if (track==null || !track.IsCustom || !Finite(station) ||
                station<track.RangeStart || station>track.RangeEnd)
                return trace.Lose(CrossingTrace.Fault.OffRoute);
            var marker=(track.At(Crossing,motion.TrackSeed).Position-Origin.position).sqrMagnitude;
            if(!Finite(marker) || marker>.01f)
                return trace.Lose(CrossingTrace.Fault.OffRoute);
            // A missing car leaves the preview closed; do not scan the scene every render frame.
            if((!middle || !tail) && Time.unscaledTimeAsDouble>=nextFindCars)
            {
                nextFindCars=Time.unscaledTimeAsDouble+.5;
                if(!middle) middle=Unique<CabConsistFollower>(Gate.gameObject.scene,"Car2_Intermediate");
                if(!tail) tail=Unique<CabConsistFollower>(Gate.gameObject.scene,"Car3_Tail");
            }
            if(!middle || !middle.isActiveAndEnabled || !tail || !tail.isActiveAndEnabled ||
                !Finite(motion.TrailingMetres) || motion.TrailingMetres<21)
                return trace.Lose(CrossingTrace.Fault.Cars);
            // Compare the route's displayed bogie chord with the actual front car body,
            // not the world altitude alone. A train correctly traversing a tunnel is valid.
            Vector3 a=track.At(station-6.1,motion.TrackSeed).Position,b=track.At(station+6.1,motion.TrackSeed).Position;
            Vector3 expected=(a+b)*.5f-Vector3.up*CabReviewTrack.RailDatum;
            Vector3 actual=motion.Vehicle.position+motion.Vehicle.rotation*Vector3.forward*8.6f;
            var mismatch=(actual-expected).sqrMagnitude;
            if(!Finite(mismatch) || mismatch>2.25f)
                return trace.Lose(CrossingTrace.Fault.Pose);
            return trace.Observe(station,motion.TrailingMetres,driver.Model.State.SpeedMps,
                Crossing,HalfRoad,CabWreckPhysics.HalfLength,dt);
        }

        internal bool ByDesk(Vector3 feet)
        {
            var pos=Board.InverseTransformPoint(feet);
            // Keep the operating zone on the front side, not under the hill behind the cabinet.
            return pos.z>.45f && Mathf.Abs(pos.x)<1.14f && pos.y>-.32f && pos.y<.31f &&
                (pos-Vector3.forward*1.13f).sqrMagnitude<1.85f;
        }

        internal void Update()
        {
            double now = Time.timeAsDouble;
            Advance(Math.Max(0,now-previousTime));
            previousTime = now;
            var game = EditorWindow.focusedWindow;
            bool atDesk = walker && walker.IsWorldWalking && !walker.IsFreeFlying && !walker.IsMouseScale &&
                !walker.IsBoarding && !InteractPanel.ModalShown &&
                ByDesk(walker.PlayerFeetPosition);
            var p=Keyboard.current?.pKey;
            bool focused=game && game.GetType().Name=="GameView";
            bool press=p!=null && key.Poll(p.isPressed,p.wasPressedThisFrame,atDesk && focused,Time.unscaledTimeAsDouble);
            if (press) ApplyDeskRequest();
            if (!atDesk) { CloseHint(); return; }
            if (hint == null || !hint.Alive)
            {
                CloseHint();
                Color sea=new Color(.57f,.88f,.82f), gold=new Color(.97f,.79f,.44f);
                hint = new InteractPanel(PanelDock.TopRight,330f,"道口控制箱 · K0+185",margin:92f).Passive();
                hint.Text(()=>"公路可通行",17,sea,true,()=>sequence.CanCrossRoad);
                hint.Text(()=>"公路请等候  "+RoadName+(Remaining==""?"":" "+Remaining),17,gold,true,()=>!sequence.CanCrossRoad);
                hint.Text(()=>Reason,15,visible:()=>!sequence.CanCrossRoad);
                hint.Text(()=>"出站臂板 K0+110： "+SignalName+"（只读）",14);
                hint.Text(()=>OperatorHold ? "P  解除本箱保持" : "P  保持落杆",16,sea,true);
                hint.Text(()=>LastCommand,14,visible:()=>Time.unscaledTimeAsDouble-lastCommandAt<=3.6);
            }
            hint.Refresh();
        }


        internal bool RequestDeskToggle()
        {
            if(!CanCommand || !key.Request(Time.unscaledTimeAsDouble))return false;
            ApplyDeskRequest();
            return true;
        }

        void ApplyDeskRequest()
        {
            OperatorHold=!OperatorHold;
            Advance(0);
            LastCommand=OperatorHold ? "本箱保持已开启" :
                sequence.Track!=Zone.Clear || NativeHold ? CancelledStillClosed :
                "已解除保持，等待自动抬杆";
            lastCommandAt=Time.unscaledTimeAsDouble;
            Memorize(LastCommand);
        }

        internal void ToggleDeskForBatch()
        {
            Need(Application.isBatchMode,"batch command only");
            ApplyDeskRequest();
        }

        internal void RebasePoseForBatch()
        {
            Need(Application.isBatchMode,"batch camera pose only");
            trace.RebaseReview();
        }

        void Memorize(string what)
        {
            LastTrigger=$"{Time.time:F1}s  {what}";
            if(events.Count==7)events.Dequeue();
            events.Enqueue(LastTrigger);
        }

        void CloseHint() { hint?.Remove(); hint = null; }

        internal void Advance(double dt)
        {
            sequence.Step(ReadLive(dt),OperatorHold || NativeHold,dt);
            var rot = Quaternion.Euler(0,0,-(float)sequence.Degrees);
            foreach (var arm in booms) arm.localRotation = rot;
            bool known = SignalAvailable, clear = known && Signal.IsProceed;
            // Log phase, feed and hold changes; never log flashing ticks, angle or the countdown.
            int status=(int)sequence.Track + 4*(int)sequence.Road +
                (OperatorHold ? 32 : 0)+(NativeHold ? 64 : 0)+128*(int)trace.Error;
            if(lastStatus!=status)
            {
                lastStatus=status;
                Memorize(RoadName+" · "+Reason);
            }
            material.SetVector(RoadId,new Vector4(sequence.LeftFlash ? 1 : 0,sequence.RightFlash ? 1 : 0,
                sequence.Held ? 1 : 0,sequence.Track == Zone.Unknown ? 1 : 0));
            material.SetVector(RailId,new Vector4(known && !clear ? 1 : 0,clear ? 1 : 0,
                sequence.Track == Zone.Approaching ? 1 : 0,sequence.Track == Zone.Occupied ? 1 : 0));
        }

        public void Dispose()
        {
            CloseHint();
            foreach (var undo in revert) undo();
            revert.Clear();
            if (Origin) Object.DestroyImmediate(Origin.gameObject);
            if (material) Object.DestroyImmediate(material);
            if (boomAuraMaterial) Object.DestroyImmediate(boomAuraMaterial);
            if (boomAuraMesh) Object.DestroyImmediate(boomAuraMesh);
            if (Application.isPlaying) Physics.SyncTransforms();
        }
    }
}
