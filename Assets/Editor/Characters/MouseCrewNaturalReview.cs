
using System;
using System.IO;
using System.Linq;
using RailwayRenaissance.Cab;
using RailwayRenaissance.Characters;
using RailwayRenaissance.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Runs only in a batch editor. It drives the same public corridor motor as keyboard play.
// Baseline leaves the existing prefabs; final rebuilds only the four look prefabs first.
[InitializeOnLoad]
public static class MouseCrewNaturalReview
{
    const string Session = "MouseCrew.NaturalReview";
    const float Dt = .02f;
    const int MainFrames = 248, SlopeFrames = 80;
    static string output;
    static bool baseline;
    static double deadline;
    static int look, tick, rows, failures, trailPasses;
    static WufengCorridorTrainBridge bridge;
    static CorridorMouseAvatar avatar;
    static MouseCrewSkin actor;
    static Camera cam;
    static SkinnedMeshRenderer skin;
    static Mesh mesh;
    static Transform head, left, right;
    static Vector3 origin, prior, left0, right0, pad, slope, slopeDir, slopeFace, trail, trailDir;
    static Quaternion head0;
    static Vector3[] lastV;
    static int[] leftIds, rightIds;
    static Vector3 leftSole, rightSole;
    static bool prevL, prevR, inSlope, inTrail;
    static StreamWriter csv;
    static float clearance, peakJump, peakTurnRate, peakSoleSpeed, steadySlip, turnSlip, slopeDip, slopeGain, stopLeft, stopRight;
    static float top, lastStopMotion;
    static int steps, samples, turnSamples, stopDriftSteps;
    static Vector3 maxHeadDegrees;
    static float HeightFraction => actor.appearance switch
    {
        MouseCrewLook.Zisu => .862f, MouseCrewLook.Xiaosui => .891f,
        MouseCrewLook.Shitou => .898f, MouseCrewLook.Doubao => .884f, _ => 1f
    };

    static MouseCrewNaturalReview() { if (Application.isBatchMode && SessionState.GetBool(Session,false)) Arm(); }

    public static void Batch()
    {
        if (!Application.isBatchMode) throw new Exception("Batch only");
        var flags=Environment.GetCommandLineArgs();
        if (!flags.Contains("-mouseCrewBaseline") && !flags.Contains("-mouseCrewKeepPrefabs")) MouseCrewImport.Build();
        EditorSceneManager.OpenScene("Assets/Scenes/WufengCorridor_V1.unity");
        SessionState.SetBool(Session,true);
        Arm();
        EditorApplication.EnterPlaymode();
    }

    static void Arm()
    {
        var args = Environment.GetCommandLineArgs();
        output = args[Array.IndexOf(args, "-mouseCrewOut") + 1];
        baseline = args.Contains("-mouseCrewBaseline");
        deadline = EditorApplication.timeSinceStartup + 420;
        EditorApplication.update -= Review;
        EditorApplication.update += Review;
    }

    static void Review()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException();
            if (!Application.isPlaying || Time.frameCount < 10) return;
            if (!bridge)
            {
                bridge = Object.FindAnyObjectByType<WufengCorridorTrainBridge>();
                if (!bridge) throw new Exception("Game bridge missing");
                bridge.enabled = false;
                CabHands.Suppressed = true;
                cam = Camera.main;
                if (!cam) throw new Exception("No game camera");
                cam.transform.rotation = Quaternion.identity;
                if (!bridge.StepOffTrain()) throw new Exception("Cannot disembark");
                bridge.SetMouseScale(true);
                bridge.SetThirdPerson(true);
                avatar = Object.FindAnyObjectByType<CorridorMouseAvatar>();
                var coping = avatar.transform.position;
                pad = coping + Vector3.right * 1.34f;
                FindSlope(coping, false, out slope, out slopeDir, out slopeFace);
                if (!baseline) FindSlope(coping, true, out trail, out trailDir, out _);
                mesh = new Mesh();
                csv = new StreamWriter(Path.Combine(output,"motion.csv"));
                csv.WriteLine("look,test,time,stage,motor_speed,body_yaw,head_turn,L_y,R_y,L_pin,R_pin,L_gap_mm,R_gap_mm,L_x,R_x,L_z,R_z,body_y");
                look = 0; tick = 0;
            }
            if (tick == 0 && !inSlope) NewLook();
            if (tick == 0 && inSlope)
            {
                if (slopeDir == Vector3.zero) { Finish(); return; }
                GoTo(slope, slopeDir);
                UnityEngine.Debug.Log($"NATURAL_REAL_SLOPE {actor.appearance} start={origin:F4} vector={slopeDir:F4}");
            }
            // 2 fixed motor steps per presented frame; the video is encoded at 25 fps.
            for (int i = 0; i < 2; ++i) Measure();
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                if (!inSlope && tick == 14) Capture("height-" + actor.appearance,1280,800,false);
                Capture($"{(inSlope ? "slope" : "motion")}-{look}-{tick/2-1:D3}",768,480,inSlope);
                if (!inSlope && tick == 56) Capture("game-" + actor.appearance,1200,780,false,true);
            }
            if (!inSlope && tick >= MainFrames) { inSlope = true; tick = 0; }
            else if (inSlope && tick >= SlopeFrames) Finish();
        }
        catch (Exception ex) { Debug.LogException(ex); Exit(1); }
    }

    static void GoTo(Vector3 point, Vector3 dir)
    {
        bridge.SetThirdPerson(false);
        cam.transform.rotation = Quaternion.LookRotation(dir);
        // StepOffTrain's explicit world target adds 1.15 m clearance from that input.
        if (!bridge.StepOffTrain(point - Vector3.right * 1.15f)) throw new Exception("Could not place actual motor");
        bridge.SetMouseScale(true); bridge.SetThirdPerson(true);
        bridge.ThirdPersonDistance = .67f;
        prior = origin = avatar.transform.position;
        if (Vector3.ProjectOnPlane(origin-point,Vector3.up).magnitude > .03f)
            throw new Exception($"Door clearance changed {point:F4} vs {origin:F4}");
        prevL = prevR = false; lastV = null;
    }

    static void NewLook()
    {
        GoTo(pad,Vector3.forward);
        if (avatar.Appearance != MouseCrewLook.Tuanzi || !avatar.TrySelectAppearance((MouseCrewLook)(look+1)))
            throw new Exception("Default or look selection failed.");
        actor = avatar.GetComponentInChildren<MouseCrewSkin>();
        skin = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
        var nodes = actor.GetComponentsInChildren<Transform>();
        head = nodes.Single(t=>t.name=="headfront");
        left = nodes.Single(t=>t.name=="LeftFoot");
        right = nodes.Single(t=>t.name=="RightFoot");
        var vertices = MouseCrewImport.Vertices(skin,mesh);
        float minimum = vertices.Min(p=>p.y);
        int[] Patch(Transform foot) => Enumerable.Range(0,vertices.Length)
            .Where(i => vertices[i].y < minimum+.0018f &&
                    (vertices[i]-foot.position).sqrMagnitude < (vertices[i]-(foot==left ? right : left).position).sqrMagnitude)
            .OrderBy(i => vertices[i].y).Take(48).ToArray();
        leftIds = Patch(left); rightIds = Patch(right);
        if (leftIds.Length < 5 || rightIds.Length < 5) throw new Exception("Could not identify ground patch");
        leftSole = left.InverseTransformPoint(Average(vertices,leftIds)); rightSole = right.InverseTransformPoint(Average(vertices,rightIds));
        top = vertices.Max(p => p.y)-minimum;
        slopeDip = clearance = 1f; peakJump = peakTurnRate = peakSoleSpeed = steadySlip = turnSlip = slopeGain = stopLeft = stopRight = 0f;
        lastStopMotion = 0f;
        steps = samples = turnSamples = stopDriftSteps = 0;
        left0 = left.TransformPoint(leftSole); right0 = right.TransformPoint(rightSole);
        head0 = actor.transform.rotation;
        maxHeadDegrees = Vector3.zero;
        if (!VisualFloor(origin,out float y)) throw new Exception("Camera target/pavers missing");
        float body = top * HeightFraction;
        Debug.Log($"NATURAL_HEIGHT {actor.appearance} crown={body * 100f:F4}cm max={top*100f:F4}cm groundError={(minimum-y)*1000f:F3}mm bodyFraction={HeightFraction:F3} patches={leftIds.Length}/{rightIds.Length}");
        if (!baseline)
        {
            var target = new[]{.21f,.18f,.22f,.20f}[look];
            if (Mathf.Abs(body-target)>.00025f || Mathf.Abs(minimum-y)>.001f ||
                Mathf.Abs(body-actor.CrownHeight)>.00025f) failures++;
        }
    }

    static Vector3 Average(Vector3[] v, int[] ids)
    {
        Vector3 p = Vector3.zero; foreach (var i in ids) p += v[i]; return p/ids.Length;
    }

    static void Measure()
    {
        Vector2 direction = Vector2.zero;
        bool sprint = false, jump = false;
        float pace = 0f;
        string stage = "idle";
        if (!inSlope)
        {
            if (tick >= 16 && tick < 40) { direction=Vector2.up; pace=.24f; stage="slow"; }
            else if (tick >= 40 && tick < 71) { direction=Vector2.up; stage="walk"; }
            else if (tick >= 71 && tick < 96) { direction=Vector2.up; sprint=true; stage="sprint"; }
            else if (tick >= 96 && tick < 113) { direction=Vector2.right; stage="turn90"; }
            else if (tick >= 113 && tick < 143) { direction=Vector2.left; stage="reverse"; }
            else if (tick >= 143 && tick < 162) { direction=Vector2.up; pace=.36f; stage="turn90"; }
            else if (tick >= 162 && tick < 188) stage="stop";
            else if (tick >= 188 && tick < 205) { direction=Vector2.up; stage="restart"; }
            else if (tick >= 205) { jump=tick==207; stage="hop"; }
        }
        else
        {
            if (tick >= 8 && tick < 48) { direction=Vector2.up; pace=.32f; stage="uphill"; }
            else if (tick >= 48 && tick < 71) { direction=Vector2.down; pace=.32f; stage="downhill"; }
        }
        bridge.WalkWorld(direction,sprint,jump,Dt,pace);
        var feet = avatar.transform.position;
        var velocity = Vector3.ProjectOnPlane(feet-prior,Vector3.up).magnitude / Dt;
        if (!actor.gameObject.activeInHierarchy) throw new Exception("Body hidden while reviewing");
        var v = MouseCrewImport.Vertices(skin,mesh);
        var l = left.TransformPoint(leftSole); var r = right.TransformPoint(rightSole);
        float Gap(int[] ids)
        {
            float min=float.PositiveInfinity;
            foreach(int i in ids)
            {
                if (VisualFloor(v[i],out float h))
                    min = Mathf.Min(min,v[i].y-h);
            }
            return float.IsInfinity(min) ? 0f : min;
        }
        float lg=Gap(leftIds), rg=Gap(rightIds);
        float yaw = actor.transform.eulerAngles.y;
        Vector3 h = head.position - head.parent.position;
        float turn = Mathf.DeltaAngle(yaw,Mathf.Atan2(h.x,h.z)*Mathf.Rad2Deg);
        float amount = Mathf.Abs(Mathf.DeltaAngle(yaw,head0.eulerAngles.y));
        if (tick>0)
        {
            if (direction!=Vector2.zero && amount>0f) peakTurnRate=Mathf.Max(peakTurnRate,amount/Dt);
            peakSoleSpeed=Mathf.Max(peakSoleSpeed, Mathf.Max(Vector3.Distance(l,left0),Vector3.Distance(r,right0))/Dt);
        }
        maxHeadDegrees.x = Mathf.Max(maxHeadDegrees.x, Mathf.Abs(turn));
        if (stage=="stop")
        {
            float ld = Vector3.ProjectOnPlane(l-left0,Vector3.up).magnitude;
            float rd = Vector3.ProjectOnPlane(r-right0,Vector3.up).magnitude;
            stopLeft += ld; stopRight += rd;
            if (Mathf.Max(ld,rd)>.00025f) { lastStopMotion = (tick-162)*Dt; stopDriftSteps++; }
        }
        if (stage=="hop") peakJump=Mathf.Max(peakJump,feet.y-origin.y);
        else if (!inSlope) clearance=Mathf.Min(clearance,lg,rg);
        if (inSlope)
        {
            slopeGain=Mathf.Max(slopeGain,feet.y-origin.y);
            slopeDip=Mathf.Min(slopeDip,lg,rg);
        }
        if (lastV != null)
        {
            float Slip(int[] ids) => ids.Max(i => Vector3.ProjectOnPlane(v[i]-lastV[i],Vector3.up).magnitude);
            float slip=(actor.LeftPlanted && prevL ? Slip(leftIds) : 0f);
            slip=Mathf.Max(slip, actor.RightPlanted && prevR ? Slip(rightIds) : 0f);
            if (stage=="walk" || stage=="sprint" || stage=="slow") { steadySlip=Mathf.Max(steadySlip,slip);samples++; }
            if (stage=="turn90" || stage=="reverse") { turnSlip=Mathf.Max(turnSlip,slip);turnSamples++; }
        }
        if ((actor.LeftPlanted && !prevL) || (actor.RightPlanted && !prevR)) steps++;
        csv.WriteLine(FormattableString.Invariant($"{actor.appearance},{(inTrail?"terrain":inSlope?"slope":"platform")},{tick*Dt:F3},{stage},{velocity:F5},{yaw:F4},{turn:F4},{l.y:F5},{r.y:F5},{actor.LeftPlanted},{actor.RightPlanted},{lg*1000f:F3},{rg*1000f:F3},{l.x:F5},{r.x:F5},{l.z:F5},{r.z:F5},{feet.y:F5}"));
        rows++;
        prior = feet; head0=actor.transform.rotation;
        left0=l; right0=r; lastV=v; prevL=actor.LeftPlanted; prevR=actor.RightPlanted;
        tick++;
    }

    static bool VisualFloor(Vector3 p, out float y)
    {
        if (!Physics.Raycast(p+Vector3.up*.053f,Vector3.down,out var hit,.42f,~0,QueryTriggerInteraction.Ignore) || hit.normal.y<.67f)
        {y=0f;return false;}
        y=hit.point.y;
        if (hit.collider is BoxCollider box && box.TryGetComponent<PlatformClearanceVolume>(out var deck) &&
            deck.spec.stationId=="wufeng" && Mathf.Abs(deck.spec.platformHeightAboveRail-.55f)<.001f)
        {
            var local=deck.transform.InverseTransformPoint(hit.point);
            float rx=.5f*box.size.x+(local.x-box.center.x)*deck.spec.lateralSign;
            float profile=Mathf.SmoothStep(.570f,.564f,Mathf.InverseLerp(.34f,.41f,rx));
            y+=Mathf.SmoothStep(profile,.546f,Mathf.InverseLerp(.741f,.821f,rx))-.55f;
        }
        return true;
    }

    static void FindSlope(Vector3 spawn, bool natural, out Vector3 ground, out Vector3 heading, out Vector3 face)
    {
        ground=heading=face=Vector3.zero;
        var best = float.PositiveInfinity;
        string colliderName = "";
        for(int x=6;x<=(natural?64:20);x+=(natural?2:1))
        for(int z=-12;z<=(natural?45:25);z+=(natural?2:1))
        {
            var p = new Vector3(x,spawn.y+4f,z);
            if (!Physics.Raycast(p,Vector3.down,out var first,16f,~0,QueryTriggerInteraction.Ignore) ||
                first.normal.y<.91f || first.normal.y>.996f || (natural && first.collider is not TerrainCollider) ||
                first.collider.TryGetComponent<PlatformClearanceVolume>(out _) ||
                !CorridorBodyClearance.CanStand(first.point,CorridorMouseAvatar.TraversalScale)) continue;
            var dir = -Vector3.ProjectOnPlane(first.normal,Vector3.up).normalized;
            if (Vector3.Dot(dir,Vector3.right)<-.9f) continue;
            float rise = 0f;
            for(int i=1;i<=8;i++)
            {
                var q=first.point+dir*(i*.04f);
                if (!Physics.Raycast(q+Vector3.up*.5f,Vector3.down,out var second,.9f,~0,QueryTriggerInteraction.Ignore) ||
                    second.collider!=first.collider || second.normal.y<.91f || second.normal.y>.999f ||
                    !CorridorBodyClearance.CanStand(second.point,CorridorMouseAvatar.TraversalScale))
                {rise=0f;break;}
                rise=second.point.y-first.point.y;
            }
            if(rise<.025f||rise>.135f)continue;
            float score=(spawn-first.point).magnitude+35f*Mathf.Abs(rise-.056f);
            if(score>=best)continue;
            best=score; ground=first.point; heading=dir; face=first.normal; colliderName=first.collider.name;
        }
        Debug.Log($"NATURAL_SLOPE_PROBE terrainOnly={natural} object={colliderName} point={ground:F4} up={heading:F4} normal={face:F4}");
    }

    static void Finish()
    {
        Debug.Log($"NATURAL_MEASURE {actor.appearance} flatPen={clearance*1000:F3}mm steady={steadySlip*1000:F3}mm turn={turnSlip*1000:F3}mm pairs={samples}/{turnSamples} jump={peakJump:F4}m slopeGain={slopeGain:F3}m slopePen={slopeDip*1000:F3}mm yawRate={peakTurnRate:F1}dps headLead={maxHeadDegrees.x:F1}deg stopTravel={(stopLeft+stopRight)*1000f:F2}mm stopDuration={lastStopMotion:F2}s plants={steps}");
        if(!baseline && (samples<35 || turnSamples<40 || clearance<-.0045f || steadySlip>.0035f ||
            turnSlip>.008f || peakJump<.11f || peakTurnRate>580f ||
            (slopeDir != Vector3.zero && (slopeGain<.022f||slopeDip<-.007f))))
            failures++;
        if (!baseline && trailDir != Vector3.zero)
        {
            // Separate contact check on natural DEM terrain, not the hard-surface regression fixture.
            GoTo(trail,trailDir);
            inTrail=true; tick=0; slopeDip=1f; slopeGain=0f;
            while(tick<SlopeFrames)
            {
                Measure();
                if(tick==28||tick==60) Capture("terrain-"+actor.appearance+"-"+tick,1000,650,true);
            }
            inTrail=false;
            if(slopeGain >= .021f && slopeDip >= -.007f) trailPasses++;
            else failures++;
            Debug.Log($"NATURAL_TERRAIN {actor.appearance} rise={slopeGain:F4}m soleMin={slopeDip*1000f:F3}mm");
        }
        var selected=actor.appearance;
        bridge.SetThirdPerson(false);
        if(avatar.gameObject.activeSelf)throw new Exception("Look remains visible in first person");
        bridge.SetThirdPerson(true);
        if(avatar.Appearance!=selected || !actor.gameObject.activeInHierarchy)throw new Exception("Look lost on camera change");
        if(!avatar.TrySelectAppearance(MouseCrewLook.Tuanzi)||!avatar.rig.gameObject.activeSelf)throw new Exception("Cannot restore Tuanzi");
        bridge.WalkWorld(Vector2.zero,false,false,Dt);
        if(!avatar.rig.isPlaying||avatar.GetComponentsInChildren<SkinnedMeshRenderer>().Length!=1)
            throw new Exception("Default rig did not resume");
        tick=0;inSlope=false;
        if(++look<4)return;
        Debug.Log($"NATURAL_REAL_WUFENG roles=4 steps={rows} slope={(slopeDir!=Vector3.zero)} terrainRoles={trailPasses} failures={failures}");
        Exit(failures==0?0:1);
    }

    static void Capture(string label,int width,int height,bool uphill,bool normalCamera=false)
    {
        var oldPos=cam.transform.position;var oldRot=cam.transform.rotation;
        float oldFov=cam.fieldOfView;
        var rt=RenderTexture.GetTemporary(width,height,24);
        var previous=cam.targetTexture;var active=RenderTexture.active;
        var pic = new Texture2D(width,height,TextureFormat.RGB24,false);
        try
        {
            Vector3 focus=avatar.transform.position+Vector3.up*.12f;
            Vector3 dir=uphill?(inTrail?trailDir:slopeDir):Vector3.forward;
            if(!normalCamera)
            {
                Vector3 pos=focus+dir*.385f+Vector3.Cross(Vector3.up,dir)*.292f+Vector3.up*.105f;
                cam.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(focus-pos));cam.fieldOfView=39.5f;
            }
            cam.targetTexture=rt;cam.Render();
            RenderTexture.active=rt;pic.ReadPixels(new Rect(0,0,width,height),0,0);pic.Apply();
            File.WriteAllBytes(Path.Combine(output,label+".jpg"),pic.EncodeToJPG(91));
        }
        finally
        {
            cam.transform.SetPositionAndRotation(oldPos,oldRot);cam.fieldOfView=oldFov;cam.targetTexture=previous;
            RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(pic);
        }
    }

    static void Exit(int code)
    {
        csv?.Dispose();
        SessionState.EraseBool(Session);EditorApplication.update-=Review;
        if(mesh)Object.DestroyImmediate(mesh);
        EditorApplication.Exit(code);
    }
}

