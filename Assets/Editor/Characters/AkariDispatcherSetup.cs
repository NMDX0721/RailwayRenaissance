using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RailwayRenaissance.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Obj=UnityEngine.Object;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>Explicit Akari base preview only. No scene writes or implicit Resources/World spawn.</summary>
    public static class AkariDispatcherSetup
    {
        const string Root="Assets/Models/Characters/Akari/";
        const string Prefab="Assets/Prefabs/Characters/Preview/Akari_Meshy.prefab";
        const string Controller="Assets/Models/Characters/Suiyue/Suiyue_Animator.controller";
        const string BatchKey="RR.Akari.Inspection";
        const string Menu="Railway/Characters/Akari/";
        static readonly string[] Poses={"Idle","Walk","Run","Wave","Inspect","Talk","Sit_Idle","Jump","Idle_LookAround"};
        static string Report => Path.GetFullPath(Environment.GetEnvironmentVariable("RR_AKARI_QA") ?? "Library/AkariQA");

        static void ConfigureAvatar()
        {
            var imp=(ModelImporter)AssetImporter.GetAtPath(Root+"Akari_Meshy.fbx");
            imp.materialImportMode=ModelImporterMaterialImportMode.None;
            imp.importAnimation=false;
            imp.animationType=ModelImporterAnimationType.Human;
            imp.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importCameras=imp.importLights=false;
            imp.isReadable=false;
            imp.meshCompression=ModelImporterMeshCompression.Off;
            imp.SaveAndReimport();
            var desc=imp.humanDescription;
            if (desc.human == null || desc.human.Length==0) throw new Exception("Humanoid mapping failed.");
            if (desc.human.Any(h=>h.boneName.StartsWith("Hair_")))
            {
                desc.human=desc.human.Where(h=>!h.boneName.StartsWith("Hair_")).ToArray();
                imp.humanDescription=desc;
                imp.SaveAndReimport();
            }
        }
        static Material Original()
        {
            foreach (string s in new[]{"Base","Normal"})
            {
                var img=(TextureImporter)AssetImporter.GetAtPath(Root+s+".png");
                img.maxTextureSize=s=="Base" ? 4096 : 2048;
                img.textureType=s=="Normal" ? TextureImporterType.NormalMap : TextureImporterType.Default;
                img.mipmapEnabled=true;
                img.SaveAndReimport();
            }
            var mat=AssetDatabase.LoadAssetAtPath<Material>(Root+"Akari_Original.mat");
            if(!mat)
            {
                mat=new Material(Shader.Find("RailwayRenaissance/AnimeToon"));
                AssetDatabase.CreateAsset(mat,Root+"Akari_Original.mat");
            }
            mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"Base.png"));
            mat.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"Normal.png"));
            mat.SetFloat("_NormalScale",.12f);
            mat.SetFloat("_SmoothnessScale",.12f);
            mat.SetFloat("_SpecIntensity",.07f);
            mat.SetFloat("_RimIntensity",.032f);
            mat.SetFloat("_SkinForm",.28f);
            mat.SetFloat("_HairSpecIntensity",.095f);
            mat.SetFloat("_HairSatin",.38f);
            mat.SetFloat("_FaceNormalScale",.032f);
            mat.SetFloat("_ShadowSmooth",.25f);
            mat.SetFloat("_AmbientFloor",.20f);
            mat.SetFloat("_SssIntensity",.034f);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssetIfDirty(mat);
            return mat;
        }
        static AkariDispatcherMotion.Contact[] Contacts(SkinnedMeshRenderer skin)
        {
            var mesh=skin.sharedMesh;var bones=skin.bones;var bw=mesh.boneWeights;var bind=mesh.bindposes;var pts=mesh.vertices;
            var bins=new Dictionary<Vector2Int,(int idx,float y)>();
            for(int i=0;i<pts.Length;i++)
            {
                var p=skin.transform.TransformPoint(pts[i]);
                if (p.y>.029f) continue;
                var key=new Vector2Int(Mathf.RoundToInt(p.x*50),Mathf.RoundToInt(p.z*55));
                if (!bins.TryGetValue(key,out var rec)||p.y<rec.y)bins[key]=(i,p.y);
            }
            if (bins.Count<18 || bins.Count>260) throw new Exception("Unexpected sole scale: "+bins.Count);
            return bins.Values.Select(r=>{
                var q=bw[r.idx];var pos=pts[r.idx];
                return new AkariDispatcherMotion.Contact {
                    a=bones[q.boneIndex0],b=q.weight1>0 ? bones[q.boneIndex1]:null,
                    c=q.weight2>0 ? bones[q.boneIndex2]:null,d=q.weight3>0 ? bones[q.boneIndex3]:null,
                    pa=bind[q.boneIndex0].MultiplyPoint3x4(pos),pb=bind[q.boneIndex1].MultiplyPoint3x4(pos),
                    pc=bind[q.boneIndex2].MultiplyPoint3x4(pos),pd=bind[q.boneIndex3].MultiplyPoint3x4(pos),
                    weights=new Vector4(q.weight0,q.weight1,q.weight2,q.weight3)
                };
            }).ToArray();
        }
        [MenuItem(Menu+"1. Rebuild inspection prefab")]
        public static void Build()
        {
            if(Application.isPlaying)throw new Exception("Exit Play Mode before rebuilding.");
            ConfigureAvatar();
            var root=new GameObject("Akari_Meshy");
            try
            {
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Akari_Meshy.fbx");
                var body=Obj.Instantiate(asset,root.transform,false);body.name="Akari";
                var a=body.GetComponent<Animator>();
                if(!a || !a.avatar || !a.avatar.isValid || !a.avatar.isHuman) throw new Exception("Invalid Akari avatar");
                a.runtimeAnimatorController=AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Controller);
                if(!a.runtimeAnimatorController)throw new Exception("Missing character motion controller.");
                a.cullingMode=AnimatorCullingMode.AlwaysAnimate;a.applyRootMotion=false;
                var skin=body.GetComponentsInChildren<SkinnedMeshRenderer>().Single();
                skin.sharedMaterial=Original();
                var points=Contacts(skin);
                var springs=body.AddComponent<CharacterSpringBone>();
                springs.AutoSetupChains();
                springs.ConfigureHairSag(.0004f,.0007f,.0018f);
                if(springs.ChainCount!=1)throw new Exception("Ponytail chain count: "+springs.ChainCount);
                root.AddComponent<AkariDispatcherMotion>().Configure(a,points);
                PrefabUtility.SaveAsPrefabAsset(root,Prefab,out bool ok);
                if(!ok)throw new Exception("Cannot save "+Prefab);
                Debug.Log($"AKARI_BUILD_OK human={a.avatar.isHuman} bones={skin.bones.Length} contacts={points.Length} vertices={skin.sharedMesh.vertexCount} chains={springs.ChainCount}");
                if (Application.isBatchMode)
                {
                    Directory.CreateDirectory(Report);
                    var m=skin.sharedMesh;
                    var t=m.triangles;
                    byte[] tb=new byte[t.Length*4];
                    Buffer.BlockCopy(t,0,tb,0,tb.Length);File.WriteAllBytes(Path.Combine(Report,"indices.bin"),tb);
                    Dump(m.vertices.Select(p=>skin.transform.TransformPoint(p)).ToArray(),"bind");
                }
            }
            finally{ Obj.DestroyImmediate(root); }
        }
        [MenuItem(Menu+"2. Place on Wufeng platform (Play only)")]
        public static void Place()
        {
            if(!Application.isPlaying){Debug.LogWarning("Enter Play Mode in WufengCorridor_V1 first.");return;}
            var alignment=Obj.FindAnyObjectByType<RailwayCorridorAlignment>();
            if(!alignment || !Obj.FindAnyObjectByType<WufengCorridorTrainBridge>())return;
            var s=alignment.SampleAt(0.0);
            var p=PlatformClearanceVolume.FindNearest(s.Position,45f);
            if(!p || Obj.FindAnyObjectByType<AkariDispatcherMotion>())return;
            var sign=p.spec.lateralSign<0 ? -1f:1f;
            var right=s.Right*sign;
            foreach(float offset in new[]{-3.5f,-5f,7f,-8f,10f})
            {
                var at=s.Position+right*(p.spec.edgeOffsetFromCenterX+1.45f)+s.Forward*offset;
                at.y=s.Position.y+p.spec.platformHeightAboveRail;
                if(!Physics.Raycast(at+Vector3.up*.42f,Vector3.down,out var hit,.90f,~0,QueryTriggerInteraction.Ignore)||hit.normal.y<.93f)continue;
                if(Physics.CheckCapsule(hit.point+Vector3.up*.24f,hit.point+Vector3.up*1.47f,.19f,~0,QueryTriggerInteraction.Ignore))continue;
                var npc=Obj.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab),hit.point,Quaternion.LookRotation(Vector3.ProjectOnPlane(-right,Vector3.up)));
                npc.GetComponent<AkariDispatcherMotion>().FollowGround(true);
                // Only the explicitly placed R6 inspection figure gets the blink.
                var eyes = AkariBlinkPreview.Install(npc.GetComponentInChildren<SkinnedMeshRenderer>(),
                    AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/Character/AkariBlinkForeheadPreview.shader"),
                    AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"AkariBlinkPatches.png"), AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"AkariForeheadMask.png"));
                if (!eyes) Debug.LogWarning("Akari R6 eyelid preview was not applied: unexpected model or missing asset.",npc);
                // The dedicated checkpoint owns this texture on its transient material,
                // alongside the existing blink data; all preview hair layers already mirror this block.
                if (eyes)
                {
                    var ownerMap = AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"AkariForeheadSkinOwnershipR12.png");
                    var owner = eyes.GetComponent<SkinnedMeshRenderer>();
                    if (ownerMap && owner && owner.sharedMaterial && owner.sharedMaterial.shader.FindPropertyIndex("_AkariSkinOwnershipR12") >= 0)
                    {
                        var lookState = new MaterialPropertyBlock();
                        owner.GetPropertyBlock(lookState);
                        lookState.SetTexture("_AkariSkinOwnershipR12", ownerMap);
                        owner.SetPropertyBlock(lookState);
                    }
                }
                Selection.activeGameObject=npc;
                return;
            }
            Debug.LogWarning("No free platform position for Akari.");
        }
        [MenuItem(Menu+"3. Remove inspection actor (Play only)")]
        public static void Remove()
        {
            if(!Application.isPlaying)return;
            var npc=Obj.FindAnyObjectByType<AkariDispatcherMotion>();
            if(npc && npc.gameObject.name=="Akari_Meshy(Clone)")Obj.Destroy(npc.gameObject);
        }
        static void Dump(Vector3[] v,string name)
        {
            File.WriteAllBytes(Path.Combine(Report,name+".bin"),System.Runtime.InteropServices.MemoryMarshal.AsBytes(v.AsSpan()).ToArray());
        }
        public static void Batch()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("Batch only.");
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                Build();
                if(AtStation)EditorSceneManager.OpenScene("Assets/Scenes/WufengCorridor_V1.unity");
                SessionState.SetBool(BatchKey,true);
                EditorApplication.EnterPlaymode();
            }
            catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
        [InitializeOnLoadMethod]
        static void Register()=>EditorApplication.playModeStateChanged+=mode=>{
            if(mode==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(BatchKey,false))
            {
                SessionState.SetBool(BatchKey,false);
                if(AtStation){stage=0;deadline=EditorApplication.timeSinceStartup+65;EditorApplication.update+=PlatformTick;}
                else EditorApplication.update+=Review;
            }
        };
        static bool AtStation => Environment.GetEnvironmentVariable("RR_AKARI_PLATFORM")=="1";
        static Vector3 origin;
        static void PlatformTick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new TimeoutException("Akari stage "+stage);
                if(!Application.isPlaying || Time.frameCount<10 || lastFrame==Time.frameCount)return;
                lastFrame=Time.frameCount;
                if(stage==0)
                {
                    Physics.SyncTransforms();
                    if(!EditorApplication.ExecuteMenuItem(Menu+"2. Place on Wufeng platform (Play only)"))
                        throw new Exception("Menu dispatch failed.");
                    runner=Obj.FindAnyObjectByType<AkariDispatcherMotion>();
                    if(!runner)throw new Exception("Menu did not instantiate Akari.");
                    origin=runner.transform.position;frames=0;
                    Debug.Log($"AKARI_PLACED at={origin:F4} lift={runner.DeckLift():F4}");
                    stage++;return;
                }
                if(stage==1)
                {
                    if(++frames<12)return;
                    if(!runner.Actor.isInitialized || !runner.Actor.isHuman)throw new Exception("No actor.");
                    var skin=runner.Actor.GetComponentInChildren<SkinnedMeshRenderer>();
                    var mesh=new Mesh();skin.BakeMesh(mesh);
                    float minY=mesh.vertices.Min(v=>(skin.transform.rotation*v+skin.transform.position).y);
                    float error=minY-origin.y-runner.DeckLift();
                    Debug.Log($"AKARI_DECK minimum={minY:F6} errMm={error*1000:F3} vertices={skin.sharedMesh.vertexCount} masks={skin.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color)}");
                    Obj.Destroy(mesh);
                    PlatformShot("Akari_Wufeng");
                    if(Mathf.Abs(error)>.001f)throw new Exception("Deck offset.");
                    runner.MoveTo(origin+runner.transform.right*.88f);
                    stage++;return;
                }
                if(stage==2 && !runner.Moving)
                {
                    float distance=Vector3.Distance(origin,runner.transform.position);
                    Debug.Log($"AKARI_STATION_WALK distance={distance:F4}");
                    if(distance<.83f)throw new Exception("Blocked on platform.");
                    runner.Greet();frames=0;stage++;return;
                }
                if(stage==3 && ++frames>12)
                {
                    PlatformShot("Akari_Wufeng_Wave");
                    Remove();stage++;return;
                }
                if(stage==4 && !runner)
                {
                    Debug.Log("AKARI_WUFENG_PLAY_OK placed=1 grounded=1 moved=1 removed=1");
                    EditorApplication.update-=PlatformTick;Review();
                }
            }
            catch(Exception ex){EditorApplication.update-=PlatformTick;Debug.LogException(ex);EditorApplication.Exit(1);}
        }
        static void PlatformShot(string label)
        {
            var camera=Camera.main;
            var pose=camera.transform;var pos=pose.position;var rot=pose.rotation;
            var old=camera.targetTexture;var fov=camera.fieldOfView;var near=camera.nearClipPlane;
            const int width=1440,height=860;
            var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32);
            var prev=RenderTexture.active;var tex=new Texture2D(width,height,TextureFormat.RGB24,false);
            try
            {
                var head=runner.Actor.GetBoneTransform(HumanBodyBones.Head).position+Vector3.up*.119f;
                pose.position=head+runner.transform.forward*.68f-runner.transform.right*.17f+Vector3.up*.035f;
                pose.LookAt(head+runner.transform.right*.040f);
                camera.fieldOfView=32f;camera.nearClipPlane=.024f;
                camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;
                tex.ReadPixels(new Rect(0,0,width,height),0,0);tex.Apply();
                File.WriteAllBytes(Path.Combine(Report,label+".png"),tex.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture=old;camera.nearClipPlane=near;camera.fieldOfView=fov;pose.SetPositionAndRotation(pos,rot);
                RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);Obj.Destroy(tex);
            }
        }
        static void Portrait(Animator a,string state)
        {
            var light=new GameObject("PortraitLight").AddComponent<Light>();
            light.type=LightType.Directional; light.intensity=1.18f;
            light.transform.rotation=Quaternion.LookRotation(new Vector3(.39f,-.54f,-1));
            var camera=new GameObject("Portrait").AddComponent<Camera>();camera.enabled=false;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.76f,.80f,.82f);
            camera.orthographic=true; camera.orthographicSize=.192f; camera.nearClipPlane=.05f; camera.farClipPlane=4f;
            var head=a.GetBoneTransform(HumanBodyBones.Head).position+Vector3.up*.125f;
            camera.transform.position=head+new Vector3(state=="Idle" ? 0f : -.85f,.02f,1.55f);
            camera.transform.LookAt(head);
            const int width=1000,height=920;
            var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32);
            var prev=RenderTexture.active; var tex=new Texture2D(width,height,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=rt; camera.Render();
                RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,width,height),0,0);tex.Apply();
                File.WriteAllBytes(Path.Combine(Report,"Akari_"+state+".png"),tex.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture=null;RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);
                light.enabled=false;Obj.Destroy(tex);Obj.Destroy(light.gameObject);Obj.Destroy(camera.gameObject);
            }
        }
        static AkariDispatcherMotion runner;
        static int stage,lastFrame,frames;
        static double deadline;
        static float angle;
        static bool walk,run,seat;
        static void Exercise()
        {
            try
            {
                if(!runner || EditorApplication.timeSinceStartup>deadline)
                    throw new Exception($"Movement timeout, stage {stage}, {frames} frames.");
                if(Time.frameCount==lastFrame)return;
                lastFrame=Time.frameCount;frames++;
                var t=runner.transform;
                var hash=runner.Actor.GetCurrentAnimatorStateInfo(0).shortNameHash;
                walk|=hash==Animator.StringToHash("Walk");
                run|=hash==Animator.StringToHash("Run");
                seat|=hash==Animator.StringToHash("Sit_Idle");
                if(stage==0 && !runner.Moving)
                {
                    if(Mathf.Abs(t.position.z-1.5f)>.01f)throw new Exception("Failed 1.5 m walk.");
                    runner.MoveTo(new Vector3(2,0,1.5f),true);stage++;
                }
                else if(stage==1 && !runner.Moving)
                {
                    angle=Vector3.Angle(Vector3.right,t.forward);
                    if(angle>.5f || Mathf.Abs(t.position.x-2f)>.01f)throw new Exception("Turn/run failed.");
                    var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wall.transform.position=new Vector3(2.65f,.75f,1.5f);wall.transform.localScale=new Vector3(.18f,1.5f,1.5f);
                    Physics.SyncTransforms();
                    runner.MoveTo(new Vector3(3.5f,0,1.5f));stage++;
                }
                else if(stage==2 && !runner.Moving)
                {
                    if(t.position.x>2.39f || t.position.x<2.07f)throw new Exception("Capsule clearance failed: "+t.position);
                    runner.Seated(true);stage++;
                }
                else if(stage==3 && seat)
                {
                    if(!walk || !run)throw new Exception($"Locomotion states missing walk={walk} run={run}");
                    Debug.Log($"AKARI_MOVE_OK frames={frames} walk=1.5 run=2 turnError={angle:F2} wallStop={t.position.x:F3} seated={seat}");
                    EditorApplication.update-=Exercise;EditorApplication.Exit(0);
                }
            }
            catch(Exception ex){EditorApplication.update-=Exercise;Debug.LogException(ex);EditorApplication.Exit(1);}
        }
        static void Review()
        {
            EditorApplication.update-=Review;
            try
            {
                var npc=Obj.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab)).GetComponent<AkariDispatcherMotion>();
                var a=npc.Actor;var spring=a.GetComponent<CharacterSpringBone>();
                var skin=a.GetComponentInChildren<SkinnedMeshRenderer>();skin.updateWhenOffscreen=true;
                if(!a.isHuman || !a.avatar.isValid)throw new Exception("Invalid avatar in Play");
                var mesh=new Mesh();
                using var log=new StreamWriter(Path.Combine(Report,"motion.csv"));
                log.WriteLine("pose,phase,minBeforeMm,minAfterMm,maxAfterMm,offsetMm,tipX,tipY,tipZ");
                foreach(var state in Poses)
                {
                    a.Rebind();a.SetFloat("Speed",state=="Walk" ? 2:state=="Run" ? 5:0);a.SetBool("IsSitting",state=="Sit_Idle");
                    a.SetBool("IsTalking",state=="Talk");a.SetBool("IsGrounded",state!="Jump");
                    for(int i=0;i<12;i++)
                    {
                        float phase=i/12f;
                        a.Play(state,0,phase);a.Update(0);
                        if(a.GetCurrentAnimatorStateInfo(0).shortNameHash!=Animator.StringToHash(state))throw new Exception("State "+state);
                        npc.ResolveSupport();spring.ReviewStep(1f/60f);npc.ResolvePose();
                        if (!AtStation && ((state=="Idle" && i==0)||(state=="Wave" && i==6))) Portrait(a,state);
                        skin.BakeMesh(mesh);
                        var vertices=mesh.vertices;float low=float.PositiveInfinity,hi=float.NegativeInfinity;
                        for(int j=0;j<vertices.Length;j++)
                        {
                            Vector3 v=skin.transform.rotation*vertices[j]+skin.transform.position;
                            low=Mathf.Min(low,v.y);hi=Mathf.Max(hi,v.y);vertices[j]=v;
                        }
                        if(!float.IsFinite(low)||!float.IsFinite(hi)||hi-low>2.4f||hi-low<.6f)throw new Exception("Bad scale in "+state+": "+(hi-low));
                        if(!spring.TryGetHairChainTip("Hair_Back_C",out var tip))throw new Exception("Inactive ponytail.");
                        log.WriteLine(FormattableString.Invariant($"{state},{phase:F5},{(low-npc.LastCorrection)*1000:F2},{low*1000:F2},{hi*1000:F2},{npc.LastCorrection*1000:F2},{tip.x:F5},{tip.y:F5},{tip.z:F5}"));
                        if(i%3==0)Dump(vertices,state+i);
                    }
                }
                log.Flush();
                Debug.Log("AKARI_PLAY_OK pose=9 frames=108");
                Obj.Destroy(npc.gameObject);Obj.Destroy(mesh); if(AtStation){EditorApplication.Exit(0);return;}
                var plane=GameObject.CreatePrimitive(PrimitiveType.Cube);
                plane.transform.position=Vector3.down*.05f;plane.transform.localScale=new Vector3(12f,.1f,12f);
                Physics.SyncTransforms();Time.captureFramerate=60;
                runner=Obj.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab)).GetComponent<AkariDispatcherMotion>();
                runner.FollowGround(true);runner.MoveTo(Vector3.forward*1.50f);
                stage=frames=0; lastFrame=Time.frameCount;deadline=EditorApplication.timeSinceStartup+22;
                walk=run=seat=false;
                EditorApplication.update+=Exercise;
            }
            catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
    }

    [CustomEditor(typeof(AkariDispatcherMotion))]
    public sealed class AkariInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            if (!Application.isPlaying) return;
            var npc=(AkariDispatcherMotion)target;
            if (GUILayout.Button("Walk forward 1.5 m")) npc.MoveTo(npc.transform.position+npc.transform.forward*1.5f);
            if (GUILayout.Button("Run forward 2 m")) npc.MoveTo(npc.transform.position+npc.transform.forward*2f,true);
            if (GUILayout.Button("Turn right")) npc.Face(npc.transform.position+npc.transform.right);
            if (GUILayout.Button("Wave")) npc.Greet();
            if (GUILayout.Button("Sit / stand")) npc.Seated(!npc.Actor.GetBool("IsSitting"));
            if (GUILayout.Button("Stop")) npc.Stop();
        }
    }
}


