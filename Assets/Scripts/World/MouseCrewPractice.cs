
using System;
using System.Collections.Generic;
using RailwayRenaissance.Characters;
using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace RailwayRenaissance.World
{
    /// <summary>An opt-in Wufeng mouse-scale skills corner, not connected to railway state.</summary>
    [DefaultExecutionOrder(40)]
    [DisallowMultipleComponent]
    public sealed class MouseCrewPractice : MonoBehaviour
    {
        public enum Exercise { Ready, Pick, Carry, Put, Tune }
        const string RadioResource="World/MouseCrew/PracticeRadio";
        const float Height=.152f, Width=.55f, Depth=.71f, NearEdge=1.44f;
        const float ReachTimeout=.99f;
        WufengCorridorTrainBridge bridge;
        GameObject kit;
        MouseCrewSkin skin;
        Transform plug, knobPivot, tuningLamp;
        Renderer lamp;
        Material timber, dark, brass, off, on, cloth;
        readonly List<Material> created=new();
        InteractPanel hint;
        string hintText="";
        readonly Vector3[] socket = { new(-.110f,Height+.101f,NearEdge+.16f), new(.117f,Height+.101f,NearEdge+.16f) };
        int plugSlot, targetSlot;
        float elapsed, knobDegrees, oldKnobDegrees, tuneBlend;
        float hintEnd;
        bool leftSide, held, contacted;
        Quaternion plugRelative;
        public Exercise Current { get; private set; }
        public bool IsOpen => kit != null;
        public int KeyboardToggles { get; private set; }
        public int KeyboardUses { get; private set; }
        public string LastOpenCheck { get; private set; } = "No F11";
        public string LastUseCheck { get; private set; } = "No F";
        public bool HasItem => held;
        public int TuningCount { get; private set; }
        public int Grabs { get; private set; }
        public int Puts { get; private set; }
        public float PeakGripGap { get; private set; }
        public float ClosestUseGap { get; private set; }=float.PositiveInfinity;
        public float BestTuningGap { get; private set; }=float.PositiveInfinity;
        public Vector3 CrateFront => kit ? kit.transform.TransformPoint(Vector3.forward*NearEdge) : Vector3.zero;
        public Vector3 SocketPoint(int i) => kit ? kit.transform.TransformPoint(socket[Mathf.Clamp(i,0,1)]) : Vector3.zero;
        public Vector3 TunerGrip => knobPivot ? knobPivot.TransformPoint(new Vector3(.0075f,.004f,-.0082f)) : Vector3.zero;
        public float TunerAngle => knobDegrees;
        public Vector3 CourseForward => kit ? kit.transform.forward : Vector3.forward;
        public float WorkingSide => skin ? skin.HandSide(leftSide) : 1f;
#if UNITY_EDITOR
        // Render a batch shot after the same late hand overlay that normal gameplay applies.
        // The review motor runs on the editor callback, after the game's LateUpdate.
        public void RefreshContactForCapture()
        { if (Application.isBatchMode && IsOpen && skin) Advance(0f); }
#endif
        public bool HoldsStill(MouseCrewSkin owner) => owner==skin && IsOpen &&
            (Current is Exercise.Pick or Exercise.Put or Exercise.Tune);

        void Awake() => bridge=GetComponent<WufengCorridorTrainBridge>();
        void OnDisable() => Close();
        void OnDestroy() => Close();

        MouseCrewSkin Selected()
        {
            if(!bridge || !bridge.IsWorldWalking || !bridge.IsMouseScale || !bridge.IsThirdPerson) return null;
            var t=bridge.MouseAvatarTransform;
            return t ? t.GetComponent<CorridorMouseAvatar>()?.AlternateSkin : null;
        }

        void Update()
        {
            MouseCrewSkin owner=Selected();
            if(IsOpen)
            {
                if(!owner || (owner.transform.position-kit.transform.position).sqrMagnitude>25f) {Close();return;}
                if(skin!=owner)
                {
                    skin=owner;
                    held=false; contacted=false;
                    SnapPlug(plugSlot);
                    Current=Exercise.Ready;
                }
            }
            var keys=Keyboard.current;
            if(!owner || keys==null || InteractPanel.ModalShown) return;
            if(keys.f11Key.wasPressedThisFrame)
            {
                KeyboardToggles++;
                ToggleTraining();
                return;
            }
            if(IsOpen)
            {
                if(keys.fKey.wasPressedThisFrame) { KeyboardUses++; UseTraining(); }
                if(hint==null||!hint.Alive) Hint(RouteText(),0f);
                hint?.Refresh();
            }
            if(!IsOpen && hintEnd>0f && Time.unscaledTime>hintEnd) RemoveHint();
        }

        void LateUpdate()
        {
            if(!IsOpen||!skin) return;
            if(!InteractPanel.ModalShown) Advance(Mathf.Min(.08f,Time.deltaTime));
            if(hintEnd>0f && Time.unscaledTime>hintEnd)
            {
                hintEnd=0f; Hint(RouteText(),0f);
            }
        }

        string RouteText()
        {
            if(held)return "拿着试验插头  ·  F 放在任一空架  /  F11 收起";
            if(Current==Exercise.Tune)return "正在转动调谐旋钮";
            return "Space 攀上木台  ·  靠近物品按 F 拿放或调谐  /  F11 收起";
        }

        void Hint(string text,float seconds)
        {
            if(hint!=null && hint.Alive && hintText==text) {hintEnd=seconds>0?Time.unscaledTime+seconds:0f;return;}
            RemoveHint();
            hintText=text;
            hintEnd=seconds>0?Time.unscaledTime+seconds:0f;
            hint=new InteractPanel(PanelDock.BottomCenter,470f,"鼠形练习台",margin:106f).Passive();
            hint.Text(()=>hintText,InteractTheme.Small);
        }
        void RemoveHint(){hint?.Remove();hint=null;hintEnd=0f;}
        public bool ToggleTraining()
        {
            if(IsOpen) { Close(); return true; }
            var owner=Selected();
            if(!owner || InteractPanel.ModalShown) {LastOpenCheck="No alternate mouse or UI modal"; return false;}
            if(TryOpen(owner)) return true;
            Hint("在雾峰站平整的站台上，面向站台长边再按 F11。",2.8f);
            return false;
        }

        bool TryOpen(MouseCrewSkin owner)
        {
            var radio=Resources.Load<GameObject>(RadioResource);
            if(!radio) {LastOpenCheck="Missing practice radio";return false;}
            if(!Deck(owner.transform.position,out var at,out var platform))
            {LastOpenCheck=$"Not on Wufeng deck @ {owner.transform.position:F4}";return false;}
            Vector3 f=Vector3.ProjectOnPlane(platform.transform.forward,Vector3.up).normalized;
            if(Camera.main && Vector3.Dot(f,Camera.main.transform.forward)<0f) f=-f;
            Vector3 right=Vector3.Cross(Vector3.up,f);
            foreach(float x in new[]{0f,.16f,-.16f})
            {
                Vector3 anchor=at+right*x;
                if(!Fits(anchor,f,platform,out var why)) {LastOpenCheck=why;continue;}
                Build(anchor,f,radio);
                skin=owner; Current=Exercise.Ready;
                LastOpenCheck="Open";
                Hint(RouteText(),0f);
                return true;
            }
            return false;
        }

        static bool Deck(Vector3 p,out Vector3 ground,out PlatformClearanceVolume platform)
        {
            ground=default;platform=null;
            if(!Physics.Raycast(p+Vector3.up*.21f,Vector3.down,out var hit,.59f,~0,QueryTriggerInteraction.Ignore)
                || hit.normal.y<.99f || !hit.collider.TryGetComponent(out platform) ||
                platform.spec.stationId!="wufeng")return false;
            ground=hit.point;
            return true;
        }

        static bool Fits(Vector3 origin,Vector3 f,PlatformClearanceVolume desired,out string why)
        {
            why="Fits";
            float depth=NearEdge+Depth+.06f;
            var side=Vector3.Cross(Vector3.up,f);
            for(int i=0;i<=12;i++)
            for(int j=-1;j<=1;j++)
            {
                Vector3 point=origin+f*(i/12f*depth)+side*(j*(Width*.5f+.025f));
                if(!Deck(point,out var g,out var other)||other!=desired||Mathf.Abs(g.y-origin.y)>.002f)
                {why=$"Deck footprint {i}/{j} @ {point:F4}";return false;}
                if(!CorridorBodyClearance.CanStand(point+Vector3.up*.0018f,CorridorMouseAvatar.TraversalScale))
                {why=$"Avatar clearance {i}/{j} @ {point:F4}";return false;}
            }
            var center=origin+f*(NearEdge+Depth*.5f)+Vector3.up*.155f;
            var hit=Physics.OverlapBox(center,new Vector3(Width*.5f,.147f,Depth*.5f),Quaternion.LookRotation(f),
                ~0,QueryTriggerInteraction.Ignore);
            if(hit.Length==0)return true;
            why=$"Kit clearance: {hit[0].name}";
            return false;
        }

        void Build(Vector3 origin,Vector3 f,GameObject radioPrefab)
        {
            kit=new GameObject("Wufeng_Mouse_Crew_Optional_Practice");
            SceneManager.MoveGameObjectToScene(kit,gameObject.scene);
            kit.transform.SetPositionAndRotation(origin,Quaternion.LookRotation(f));
            timber=Make("Dull walnut",new Color(.278f,.164f,.098f),.14f,0f);
            dark=Make("Patinated steel",new Color(.129f,.148f,.143f),.23f,.42f);
            brass=Make("Antiqued brass",new Color(.546f,.364f,.157f),.32f,.55f);
            cloth=Make("Faded direction stripe",new Color(.61f,.47f,.27f),.20f,0f);
            off=Make("Radio dial amber",new Color(.37f,.24f,.070f),.19f,0f);
            on=Make("Radio dial green",new Color(.46f,.79f,.53f),.31f,0f);
            if(on.HasProperty("_EmissionColor"))
            {
                on.EnableKeyword("_EMISSION");
                on.SetColor("_EmissionColor",new Color(.095f,.30f,.139f));
            }
            var root=kit.transform;
            Box(root,"Lift case • traversable",new Vector3(0,Height*.5f-.001f,NearEdge+Depth*.5f),
                new Vector3(Width,Height+.002f,Depth),timber,true);
            for(int i=0;i<5;i++)
            {
                Box(root,"Inset oak lid seam",new Vector3((i-2)*.092f,Height+.0003f,NearEdge+Depth*.5f),
                    new Vector3(.0022f,.0016f,Depth-.015f),dark);
            }
            for(int l=-1;l<=1;l+=2)
            {
                Box(root,"Corner strap",new Vector3(l*(Width*.5f-.026f),.076f,NearEdge-.0008f),
                    new Vector3(.031f,.143f,.0038f),dark);
                foreach(float y in new[]{.024f,.125f})
                    Ball(root,"Peened rivet",new Vector3(l*(Width*.5f-.027f),y,NearEdge-.0027f),.006f,brass);
                Box(root,"Scuffed tread marker",new Vector3(l*.099f,.0025f,NearEdge-.053f),new Vector3(.070f,.0014f,.018f),cloth);
            }
            for(int i=0;i<socket.Length;i++)
            {
                Vector3 p=socket[i];
                Box(root,"Oak foot",p+new Vector3(0,-.094f,.004f),new Vector3(.062f,.015f,.035f),timber);
                for(int leg=-1;leg<=1;leg+=2)
                    Box(root,"Stamped cradle post",p+new Vector3(leg*.019f,-.050f,.009f),
                        new Vector3(.010f,.078f,.014f),dark);
                Box(root,"Recessed holder",p+Vector3.down*.014f,new Vector3(.049f,.007f,.024f),timber);
                Box(root,"Rolled socket rim",p+new Vector3(0,-.011f,-.014f),new Vector3(.051f,.005f,.006f),brass);
            }
            var tool=new GameObject("Loose brass test plug");
            plug=tool.transform;
            plug.SetParent(root,false);
            Cylinder(plug,"Flared body",new Vector3(.008f,0,0),.0062f,.021f,brass,Quaternion.Euler(0,0,90f));
            Cylinder(plug,"Dark knurled grip",Vector3.zero,.0072f,.011f,dark,Quaternion.Euler(0,0,90f));
            Cylinder(plug,"Locator pins",new Vector3(-.006f,0,0),.003f,.010f,brass,Quaternion.Euler(0,0,90f));
            plugSlot=0;SnapPlug(plugSlot);

            var radio=Instantiate(radioPrefab,root,false);
            radio.name="Songqiao radio • isolated practice copy";
            radio.transform.localPosition=new Vector3(.013f,Height,NearEdge+.34f);
            radio.transform.localRotation=Quaternion.Euler(0f,-90f,0f);
            radio.transform.localScale=Vector3.one*.127f;
            foreach(Collider collider in radio.GetComponentsInChildren<Collider>(true)) collider.enabled=false;
            var heater=radio.transform.Find("Warm_pipe_grate");
            if(heater)heater.gameObject.SetActive(false);
            // Put the moving control exactly on the copied station radio's approved button cue.
            var cue=radio.transform.Find("Oversized_button");
            var basePosition=root.InverseTransformPoint(cue.position)+new Vector3(0,0,-.011f);
            knobPivot=new GameObject("Physical tuning shaft").transform;
            knobPivot.SetParent(root,false);
            knobPivot.localPosition=basePosition;
            Cylinder(knobPivot,"Washer",Vector3.zero,.0133f,.006f,dark,Quaternion.Euler(-90,0,0));
            Cylinder(knobPivot,"Thumbwheel",new Vector3(0,0,-.0045f),.0100f,.0108f,brass,Quaternion.Euler(-90,0,0));
            Box(knobPivot,"Index mark",new Vector3(.0020f,.006f,-.0108f),new Vector3(.0028f,.006f,.0010f),cloth);
            for(int i=0;i<10;i++)
            {
                float a=i/10f*Mathf.PI*2f;
                var p=new Vector3(Mathf.Cos(a)*.0094f,Mathf.Sin(a)*.0094f,-.0045f);
                var grip=Box(knobPivot,"Thumbwheel knurl",p,new Vector3(.0018f,.002f,.009f),dark);
                grip.transform.localRotation=Quaternion.Euler(0,0,a*Mathf.Rad2Deg);
            }
            tuningLamp=Ball(root,"Local reception indicator",basePosition+new Vector3(.026f,.020f,.0275f),.008f,off).transform;
            lamp=tuningLamp.GetComponent<Renderer>();
            elapsed=knobDegrees=0f;
            TuningCount=Grabs=Puts=0;PeakGripGap=0f;BestTuningGap=ClosestUseGap=float.PositiveInfinity;
            held=false;contacted=false;
        }

        static float Horizontal(Vector3 a,Vector3 b)=>Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z));
        bool InReach(Vector3 t)
        {
            Vector3 d=t-skin.transform.position, p=new(d.x,0f,d.z);
            return Mathf.Abs(d.y)<skin.CrownHeight*.96f && Horizontal(t,skin.transform.position)<.235f &&
                Vector3.Dot(p,skin.transform.forward)>-.025f;
        }

        public void UseTraining()
        {
            if(!IsOpen || !skin || InteractPanel.ModalShown) return;
            LastUseCheck=$"{Current} at {skin.transform.position:F4} facing {skin.transform.eulerAngles.y:F1}";
            if(HoldsStill(skin) || bridge.ActiveTraversal!=WorldTraversalKind.None) return;
            // Ground motor height for world contact, not the camera or the mesh silhouette.
            if(skin.transform.position.y < kit.transform.position.y+Height-.009f)
            {
                Hint("先走到木台前，按 Space 攀上。",1.65f);return;
            }

            if(held)
            {
                int a=Horizontal(skin.transform.position,SocketPoint(0))<
                    Horizontal(skin.transform.position,SocketPoint(1))?0:1;
                int b=1-a;
                if(CanStart(SocketPoint(a),onlySamePaw:true)) targetSlot=a;
                else if(CanStart(SocketPoint(b),onlySamePaw:true)) targetSlot=b;
                else {Hint("再靠近一个空支架，把插头放回去。",1.6f);return;}
                Begin(Exercise.Put);
                return;
            }
            Vector3 aPoint=SocketPoint(plugSlot), bPoint=TunerGrip;
            if(Horizontal(skin.transform.position,aPoint)<=Horizontal(skin.transform.position,bPoint))
            {
                if(CanStart(aPoint)) {Begin(Exercise.Pick);return;}
                if(CanStart(bPoint)) {Begin(Exercise.Tune);return;}
            }
            else
            {
                if(CanStart(bPoint)) {Begin(Exercise.Tune);return;}
                if(CanStart(aPoint)) {Begin(Exercise.Pick);return;}
            }
            Hint("向前靠近插头或旋钮，正对它再按 F。",1.7f);
        }
        bool CanStart(Vector3 target,bool onlySamePaw=false)
        {
            if(!InReach(target))return false;
            bool preferred=skin.appearance is MouseCrewLook.Xiaosui or MouseCrewLook.Shitou;
            if(onlySamePaw)return skin.ReachMargin(leftSide,target)>.0015f;
            if(skin.ReachMargin(preferred,target)>.0024f)
            {
                leftSide=preferred;return true;
            }
            if(skin.ReachMargin(!preferred,target)>.0040f)
            {
                leftSide=!preferred;return true;
            }
            return false;
        }
        void Begin(Exercise next)
        {
            elapsed=0f;contacted=false;
            LastUseCheck=next.ToString();
            oldKnobDegrees=knobDegrees;
            tuneBlend=0f;
            Current=next;
            Hint(next switch {Exercise.Pick=>"伸手拿试验插头",Exercise.Put=>"对准支架放回插头",_=>"压住旋钮，转过一格"},0f);
        }

        static float Smooth(float t,float a,float b)
        { t=Mathf.InverseLerp(a,b,t);return t*t*(3f-2f*t); }

        void Advance(float dt)
        {
            elapsed+=dt;
            if(Current==Exercise.Pick)
            {
                Vector3 at=SocketPoint(plugSlot);
                if(!contacted)
                {
                    float take=Smooth(elapsed,.01f,.34f);
                    skin.AttendTo(at,take);
                    var err=skin.ReachPalm(leftSide,at,take,3f);
                    if(elapsed>.35f) ClosestUseGap=Mathf.Min(ClosestUseGap,err);
                    if(elapsed>.35f&&err<.009f)
                    {
                        plugRelative=Quaternion.Inverse(skin.HandSocketRotation(leftSide))*plug.rotation;
                        held=contacted=true;
                        Grabs++;
                    }
                }
                if(contacted)
                {
                    float blend=Smooth(elapsed,.38f,.67f);
                    skin.ReachPalm(leftSide,Vector3.Lerp(at,skin.CarrySocket(leftSide),blend),1f,8f);
                    FollowHand();
                    if(elapsed>.68f){Current=Exercise.Carry;Hint(RouteText(),0f);}
                }
                else if(elapsed>ReachTimeout) Abort("没抓稳，靠近半步再试。");
            }
            else if(Current==Exercise.Carry && held)
            {
                skin.ReachPalm(leftSide,skin.CarrySocket(leftSide),.92f,7f);
                FollowHand();
            }
            else if(Current==Exercise.Put)
            {
                Vector3 at=SocketPoint(targetSlot);
                float release=Smooth(elapsed,.43f,.67f);
                if(!contacted)
                {
                    float facing=Smooth(elapsed,.04f,.28f);
                    skin.AttendTo(at,facing);
                    Vector3 next=Vector3.Lerp(skin.CarrySocket(leftSide),at,facing);
                    var err=skin.ReachPalm(leftSide,next,1f,5f);
                    FollowHand();
                    if(elapsed>.32f && err<.010f)
                    {
                        ClosestUseGap=Mathf.Min(ClosestUseGap,err);
                        plugSlot=targetSlot;
                        SnapPlug(plugSlot);
                        held=false;contacted=true;
                        Puts++;
                    }
                }
                if(contacted)
                {
                    skin.ReachPalm(leftSide,at,1f-release,4f);
                    if(release>=.999f){Current=Exercise.Ready;Hint(RouteText(),0f);}
                }
                else if(elapsed>ReachTimeout) Abort("没对准支架，向它走半步。");
            }
            else if(Current==Exercise.Tune)
            {
                float strength=Smooth(elapsed,.03f,.27f)*(1f-Smooth(elapsed,.65f,.88f));
                if(contacted)
                {
                    tuneBlend=Mathf.MoveTowards(tuneBlend,1f,dt*2.9f);
                    knobDegrees=oldKnobDegrees+Mathf.SmoothStep(0f,51f,tuneBlend);
                    knobPivot.localRotation=Quaternion.Euler(0f,0f,-knobDegrees);
                }
                Vector3 at=TunerGrip;
                skin.AttendTo(at,strength);
                float err=skin.ReachPalm(leftSide,at,strength,6f);
                if(elapsed>.29f && err<.010f)
                {
                    contacted=true;
                    BestTuningGap=Mathf.Min(BestTuningGap,err);
                }
                if(contacted && tuneBlend>=.999f && elapsed>.877f)
                {
                    TuningCount++;
                    lamp.sharedMaterial=TuningCount%3==0?off:on;
                    Current=Exercise.Ready;Hint("试验旋钮到位  ·  F 继续调谐，F11 收起",1.6f);
                }
                else if(elapsed>ReachTimeout) Abort("没有碰到旋钮，面向旋钮靠近一点。");
            }
        }
        void FollowHand()
        {
            var now=skin.HandSocket(leftSide);
            plug.SetPositionAndRotation(now,skin.HandSocketRotation(leftSide)*plugRelative);
            PeakGripGap=Mathf.Max(PeakGripGap,Vector3.Distance(now,plug.position));
        }
        void SnapPlug(int i) => plug.SetPositionAndRotation(SocketPoint(i),kit.transform.rotation);
        void Abort(string message)
        {
            if(Current==Exercise.Tune)
            {
                knobDegrees=oldKnobDegrees;
                knobPivot.localRotation=Quaternion.Euler(0f,0f,-knobDegrees);
            }
            Current=held?Exercise.Carry:Exercise.Ready;Hint(message,1.75f);
        }
        void Close()
        {
            RemoveHint();
            if(kit) Destroy(kit);
            kit=null;skin=null;held=false;Current=Exercise.Ready;
            foreach(Material m in created)if(m)Destroy(m);
            created.Clear();
        }

        Material Make(string name,Color c,float gloss,float metal)
        {
            var sh=Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat=new Material(sh){name=name,color=c};
            if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",gloss);
            if(mat.HasProperty("_Metallic"))mat.SetFloat("_Metallic",metal);
            created.Add(mat);
            return mat;
        }

        static GameObject Box(Transform parent,string title,Vector3 at,Vector3 size,Material mat,bool solid=false)
            => Part(parent,title,PrimitiveType.Cube,at,size,Quaternion.identity,mat,solid);
        static GameObject Ball(Transform parent,string title,Vector3 at,float d,Material mat)
            => Part(parent,title,PrimitiveType.Sphere,at,Vector3.one*d,Quaternion.identity,mat);
        static GameObject Cylinder(Transform parent,string title,Vector3 at,float radius,float h,Material mat,Quaternion turn)
            => Part(parent,title,PrimitiveType.Cylinder,at,new Vector3(radius*2,h*.5f,radius*2),turn,mat);

        static GameObject Part(Transform parent,string title,PrimitiveType type,Vector3 at,Vector3 size,Quaternion turn,Material mat,bool solid=false)
        {
            var obj=GameObject.CreatePrimitive(type);
            obj.name=title;obj.transform.SetParent(parent,false);obj.transform.localPosition=at;
            obj.transform.localScale=size;obj.transform.localRotation=turn;
            obj.GetComponent<Renderer>().sharedMaterial=mat;
            if(!solid && obj.TryGetComponent<Collider>(out var c)){c.enabled=false;Destroy(c);}
            return obj;
        }
    }
}


