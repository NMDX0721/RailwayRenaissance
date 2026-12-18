// Chapter 1 / Act III. Static town front and a separate disposable playable review.
// This file is never an automatic install, never saves a scene and never opens the corridor.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RailwayRenaissance.World.EditorTools
{
    public static class WFClockShopTownFrontReview
    {
        const string Menu = "Railway/World/Wufeng Chapter Drafts/Clock Shop - Town front/";
        public const string Part = "TownClockFront_ActIII";
        public const string AssetsFolder = "Assets/Models/World/ClockTownFront";
        public const string SourceModel = AssetsFolder + "/WF_ClockTownFront.fbx";
        public const string BakedFolder = "Assets/Prefabs/World/ClockTownFront";
        public const string BakedPrefab = BakedFolder + "/WF_ClockTownFront.prefab";
        public const string ShaderName = "Railway/Wufeng/ClockTownPaint";
        const string StreetChild = "Town shop · tea van arrival pending";
        const string LegacyRoot = WFClockShopChapter3Review.RootName;
        const string SourcePrefix = "TownClock_";
        const string ArrivalId = SourcePrefix+"Arrival";
        const string ReturnId = SourcePrefix+"Return";
        const string ThresholdId = SourcePrefix+"ShopThreshold";
        static readonly Vector3 ArrivalRef = new Vector3(6.12f,-.087f,-2.73f);
        static readonly Vector3 ReturnRef = new Vector3(6.92f,-.087f,-2.86f);
        static readonly Vector3 ThresholdRef = new Vector3(1.28f,0,-.31f);
        const float X0=-8.6f, X1=8.6f;
        static readonly float[] zs={-5.48f,-4.48f,-4.28f,-3.25f,-2.25f,-1.64f,-1.46f,-1.35f,-.37f,-.285f};
        static readonly float[] ys={-.0715f,-.072f,-.107f,-.08f,-.093f,-.114f,-.108f,-.070f,0,0};
        static readonly (string name, string html, string tex, float grain)[] Swatches =
        {
            ("RoadStone","777C80","wf_ballast_base",.25f),("Gutter","636B72","wf_ballast_base",.23f),
            ("AshLime","C5BAA0","wf_plaster_base",.60f),("LilacLime","A4A09A","wf_plaster_base",.60f),
            ("RiverStone","7C7872","wf_ballast_base",.15f),("OldBrick","885F55",null,0),
            ("Slate","4D5F6D","wf_tile_base",.43f),("TarredWood","604A3F","wf_wood_base",.37f),
            ("PolishedWood","997957","wf_wood_base",.37f),("Iron","676E70",null,0),
            ("Leaf","4F6551",null,0),("OchreLime","AE9A79","wf_plaster_base",.60f),
            ("WarmLens","BC9A68",null,0),("ShadowBlue","434955",null,0),
            ("BottleGreen","4C655E",null,0)
        };
        static readonly string[] LegacyNames={"Street threshold","Dusk street","Across the street","Eaves"};
        static Transform Node(Transform p,string name,Vector3 at)
        {
            var go=new GameObject(name);
            go.transform.SetParent(p,false);
            go.transform.localPosition=at;
            return go.transform;
        }

        [MenuItem(Menu+"1 Open at the town arrival")]
        public static void Open()
        {
            if (!Empty()) { Debug.LogWarning("Town front needs a single new unsaved Empty scene, not the main map."); return; }
            var root=Build();
            Selection.activeGameObject=root;
            var w=root.GetComponent<WFClockShopChapter3Walk>();
            if(SceneView.lastActiveSceneView)
                SceneView.lastActiveSceneView.LookAt(w.View.transform.position+w.View.transform.forward*2.4f,
                    w.View.transform.rotation,2.4f,false,true);
        }

        [MenuItem(Menu+"2 Recheck walk and photograph")]
        public static void Audit()
        {
            var root=GameObject.Find(LegacyRoot);
            if(!root || !root.transform.Find(Part)) throw new InvalidOperationException("Open the town arrival first.");
            Check(root.GetComponent<WFClockShopChapter3Walk>());
        }

        // This menu writes only a new, dedicated asset directory; ordinary preview never calls it.
        [MenuItem(Menu+"3 Bake the isolated street prefab")]
        public static void Bake()
        {
            Require(Empty(),"Bake uses one clean, unsaved empty scene.");
            if(AssetDatabase.IsValidFolder(BakedFolder))
            {
                ValidatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BakedPrefab));
                return; // do not rewrite any existing asset or its GUID.
            }
            Require(AssetDatabase.IsValidFolder("Assets/Prefabs/World"),"The project's prefab directory is unavailable.");
            string candidate="Assets/Prefabs/World/WFClockTownFront_Staging";
            Require(!AssetDatabase.IsValidFolder(candidate),"Inspect the previous staging directory before rerunning.");
            string id=AssetDatabase.CreateFolder("Assets/Prefabs/World","WFClockTownFront_Staging");
            Require(!string.IsNullOrEmpty(id),"Unable to create the dedicated staging folder.");
            GameObject kit=null;
            try
            {
                kit=MakeKit(null,candidate,false);
                kit.name="WF_ClockTownFront";
                var pending=PrefabUtility.SaveAsPrefabAsset(kit,candidate+"/WF_ClockTownFront.prefab",out bool ok);
                Require(ok&&pending,"Prefab save failed.");
                ValidatePrefab(pending);
                string issue=AssetDatabase.MoveAsset(candidate,BakedFolder);
                Require(string.IsNullOrEmpty(issue),issue);
                ValidatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BakedPrefab));
                Debug.Log("WF_CLOCK_TOWN_BAKE_OK exact anchors + ground + fixed walls, no scripts, lights or scene changes.");
            }
            finally
            {
                if(kit) Object.DestroyImmediate(kit);
                // Never recursively delete a computed directory. During an interrupted bake, leave
                // only its named candidate assets for the next manual inspection rather than the project.
            }
        }

        public static GameObject Build()=>Build(true);

        public static GameObject Build(bool fineInterior)
        {
            Require(Empty(),"Start from a new Empty (unsaved) scene.");
            var root=WFClockShopChapter3Review.Build(); // retains baseline checks and existing authentic photograph.
            try
            {
                var w=root.GetComponent<WFClockShopChapter3Walk>();
                var old=root.transform.Find(StreetChild);
                Require(old,"Clock shop exterior anchor changed. Keep the old review intact.");
                foreach(string name in LegacyNames)
                {
                    var part=old.Find(name);
                    Require(part,"Legacy street alignment changed: "+name);
                    part.gameObject.SetActive(false);
                }
                for(int i=0;i<old.childCount;++i)
                {
                    var p=old.GetChild(i);
                    if(p.name=="Neighbour's shutters")p.gameObject.SetActive(false);
                }
                var oldThreshold=old.Find("Street threshold").GetComponent<BoxCollider>();
                Require(oldThreshold && Mathf.Abs(oldThreshold.size.y*oldThreshold.transform.lossyScale.y-.46f)<.003f,
                        "The expected blocking rehearsal threshold changed.");
                var ready=AssetDatabase.LoadAssetAtPath<GameObject>(BakedPrefab);
                GameObject street;
                if(ready)
                {
                    ValidatePrefab(ready);
                    street=(GameObject)PrefabUtility.InstantiatePrefab(ready,root.transform);
                }
                else street=MakeKit(root.transform,null,true);
                street.name=Part;
                var start=FindAnchor(street.transform,ArrivalId);
                w.Body.transform.position=new Vector3(start.position.x,Grade(start.position.z)+.021f,start.position.z);
                Vector3 eye=w.Body.transform.position+1.54f*Vector3.up;
                Vector3 look=new Vector3(1.7f,1.32f,-.25f);
                w.View.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look-eye));
                // One local source only; it is never baked into the reusable geometry prefab.
                var lamp=Node(street.transform,"Lantern bounce - rehearsal only",new Vector3(2.708f,2.025f,-.769f)).gameObject.AddComponent<Light>();
                lamp.type=LightType.Point;lamp.intensity=.53f;lamp.range=2.10f;lamp.color=new Color(1,.73f,.48f);
                Physics.SyncTransforms();
                var glyphs=root.AddComponent<WFClockTownReviewGlyphs>();
                Require(glyphs.BoundCount>=10,"The old glyphs are not depth-bound in this review.");
                var sky=Node(street.transform,"Local sky reflected up the town lane",new Vector3(-1.5f,2.92f,-3.65f))
                    .gameObject.AddComponent<Light>();
                sky.type=LightType.Point;sky.intensity=.63f;sky.range=8f;sky.color=new Color(.70f,.81f,1);
                if(fineInterior)WFClockShopInteriorDetail.Apply(root.transform,w);
                Check(w);
                return root;
            }
            catch
            {
                if(root) Object.DestroyImmediate(root);
                throw;
            }
        }

        static bool Empty()
        {
            Scene s=SceneManager.GetActiveScene();
            return !EditorApplication.isPlayingOrWillChangePlaymode &&
                   !EditorApplication.isCompiling && PrefabStageUtility.GetCurrentPrefabStage()==null &&
                   SceneManager.sceneCount==1 && s.IsValid() && s.isLoaded &&
                   s.rootCount==0 && !s.isDirty && string.IsNullOrEmpty(s.path) &&
                   !EditorSceneManager.IsPreviewScene(s);
        }

        static void Require(bool check,string why)
        { if(!check) throw new InvalidOperationException("Clock shop town front: "+why); }

        static Material Attr((string name,string html,string tex,float grain) item)
        {
            Shader sh=Shader.Find(ShaderName);
            Require(sh,"Local town paint shader not imported.");
            Require(ColorUtility.TryParseHtmlString("#"+item.html,out Color rgb),"Invalid palette entry "+item.name);
            var m=new Material(sh){name=SourcePrefix+item.name};
            m.SetColor("_BaseColor",rgb);
            m.SetFloat("_Grain",item.grain);
            m.SetFloat("_Glow",item.name=="WarmLens"?.34f:0);
            if(item.tex!=null)
            {
               var tex=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Models/World/Textures/"+item.tex+".png");
               Require(tex,"Missing reused visual texture: "+item.tex);
               m.SetTexture("_BaseMap",tex);
               m.SetTextureScale("_BaseMap",Vector2.one*(item.name=="Slate"?1.35f:.89f));
            }
            return m;
        }

        static GameObject MakeKit(Transform parent,string saveFolder,bool disposable)
        {
            var import=AssetDatabase.LoadAssetAtPath<GameObject>(SourceModel);
            Require(import,"FBX not imported: "+SourceModel);
            var root=Node(parent,Part,Vector3.zero).gameObject;
            if(disposable)root.hideFlags=HideFlags.DontSaveInBuild|HideFlags.DontSaveInEditor;
            try
            {
                var model=(GameObject)PrefabUtility.InstantiatePrefab(import,root.transform);
                Require(model,"Could not instantiate the reviewed FBX.");
                model.name="Exterior - editable Blender geometry";
                // Unpack only this new instance; the newly baked reusable prefab owns its material remap.
                PrefabUtility.UnpackPrefabInstance(model,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
                var palette=new Dictionary<string,Material>(Swatches.Length);
                foreach(var item in Swatches)
                {
                    var m=Attr(item);
                    if(saveFolder!=null)AssetDatabase.CreateAsset(m,saveFolder+"/"+m.name+".mat");
                    else m.hideFlags=HideFlags.DontSaveInEditor|HideFlags.DontSaveInBuild;
                    palette.Add(m.name,m);
                }
                int hits=0,triangles=0;
                foreach(var mr in model.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Require(palette.TryGetValue(mr.name,out var mat),"Unexpected FBX mesh "+mr.name);
                    mr.sharedMaterial=mat;
                    var mesh=mr.GetComponent<MeshFilter>().sharedMesh;
                    Require(mesh && mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color),
                            "Weather vertex colours were removed: "+mr.name);
                    triangles+=(int)mesh.GetIndexCount(0)/3;
                    ++hits;
                }
                Require(hits==Swatches.Length&&triangles>=12000&&triangles<34000,"FBX part/face count changed.");
                Require(model.GetComponentsInChildren<Collider>(true).Length==0,"Imported decorations have unknown collision.");
                var floor=Node(root.transform,"StreetFooting",Vector3.zero).gameObject.AddComponent<MeshCollider>();
                var ground=GroundMesh();
                if(saveFolder!=null)AssetDatabase.CreateAsset(ground,saveFolder+"/StreetFooting.asset");
                else ground.hideFlags=HideFlags.DontSaveInEditor|HideFlags.DontSaveInBuild;
                floor.sharedMesh=ground;
                Walls(root.transform);
                ValidateAnchors(root.transform);
                return root;
            }
            catch
            {
                if(root)Object.DestroyImmediate(root);
                throw;
            }
        }

        static void Walls(Transform root)
        {
            var t=Node(root,"Perimeter - actual visible stonework",Vector3.zero);
            void Wall(string name,float x,float z,float w,float h,float d)
            {
                var b=Node(t,name,new Vector3(x,h*.5f-.105f,z)).gameObject.AddComponent<BoxCollider>();
                b.size=new Vector3(w,h,d);
            }
            Wall("West return wall",-8.49f,-2.53f,.23f,2.45f,3.96f);
            Wall("East return wall",8.49f,-2.53f,.23f,2.45f,3.62f);
            Wall("Near flank west",-5.93f,-.27f,5.17f,3.15f,.29f);
            Wall("Near flank east",5.93f,-.28f,5.23f,3.31f,.29f);
            foreach(var a in new[]{(-6.19f,-4.86f,4.87f,3.5f),(-1.84f,-5.16f,3.70f,3.04f),
                                   (2.11f,-4.90f,4.13f,3.44f),(6.45f,-5.17f,4.45f,2.96f)})
                Wall("Far setback wall",a.Item1,a.Item2,a.Item3+.088f,a.Item4,.35f);
            // The physically visible short return and jamb at both corners close the review parcel.
            Wall("West footway return",-8.51f,-4.72f,.25f,1.30f,1.36f);
            Wall("East footway return",8.51f,-4.63f,.25f,1.30f,1.68f);
            Wall("Stone washstand",3.79f,-.584f,.529f,.484f,.465f);
        }

        static Mesh GroundMesh()
        {
            var vertices=new Vector3[zs.Length*2];
            for(int i=0;i<zs.Length;++i)
            {
                vertices[2*i]=new Vector3(X0,ys[i],zs[i]);
                vertices[2*i+1]=new Vector3(X1,ys[i],zs[i]);
            }
            var tris=new int[(zs.Length-1)*6];
            for(int i=0;i<zs.Length-1;++i)
            {
                int n=2*i,k=6*i;
                tris[k]=n;tris[k+1]=n+2;tris[k+2]=n+3;
                tris[k+3]=n;tris[k+4]=n+3;tris[k+5]=n+1;
            }
            var mesh=new Mesh{name="Clock town - continuous walking and curb profile",vertices=vertices,triangles=tris};
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static float Grade(float z)
        {
            for(int i=1;i<zs.Length;++i)
                if(z<=zs[i])return Mathf.Lerp(ys[i-1],ys[i],Mathf.InverseLerp(zs[i-1],zs[i],z));
            return ys[ys.Length-1];
        }

        static Transform FindAnchor(Transform root,string name)
        {
            foreach(var t in root.GetComponentsInChildren<Transform>(true))
                if(t.name==name) return t;
            throw new InvalidOperationException("FBX anchor not found: "+name);
        }

        static void ValidateAnchors(Transform street)
        {
            foreach(var pair in new[]{(ArrivalId,ArrivalRef),(ReturnId,ReturnRef),(ThresholdId,ThresholdRef)})
                Require(Vector3.Distance(street.InverseTransformPoint(FindAnchor(street,pair.Item1).position),pair.Item2)<.009f,
                        "FBX unit or axis mismatch at "+pair.Item1);
        }

        static void ValidatePrefab(GameObject prefab)
        {
            Require(prefab && prefab.name=="WF_ClockTownFront","No fixed street prefab at the authored path.");
            ValidateAnchors(prefab.transform);
            Require(prefab.GetComponentsInChildren<Light>(true).Length==0 &&
                    prefab.GetComponentsInChildren<Camera>(true).Length==0 &&
                    prefab.GetComponentsInChildren<MonoBehaviour>(true).Length==0,
                    "Do not bake a review lamp, actor, camera or script.");
            var ground=prefab.transform.Find("StreetFooting").GetComponent<MeshCollider>();
            Require(ground && ground.sharedMesh && ground.sharedMesh.vertexCount==20 &&
                    prefab.GetComponentsInChildren<BoxCollider>(true).Length==11,
                    "Missing exact street collision package.");
            foreach(var r in prefab.GetComponentsInChildren<MeshRenderer>(true))
                Require(r.sharedMaterial && AssetDatabase.Contains(r.sharedMaterial) &&
                        r.sharedMaterial.shader.name==ShaderName,"Non-persistent local material on "+r.name);
        }

        public static void Check(WFClockShopChapter3Walk w)
        {
            Require(w && w.Body && w.Frame && w.Photograph,"Actual original room and 2051 frame are required.");
            var kit=w.transform.Find(Part);
            Require(kit,"Town frontage missing.");
            ValidateAnchors(kit);
            Physics.SyncTransforms();
            var paths=new[]
            {
                new[]{V(6.12f,-2.73f),V(4.46f,-1.78f),V(2.48f,-1.05f),V(1.2f,-.65f),
                       V(.86f,-.30f),V(.72f,.38f)},
                new[]{V(.72f,.38f),V(1.23f,-.58f),V(2.31f,-2.38f),V(4.59f,-3.58f),V(6.92f,-2.86f)},
                new[]{V(-6.93f,-3.38f),V(-4.8f,-2.53f),V(-.95f,-2.26f),V(.87f,-.72f),
                       V(1.43f,-.32f),V(.72f,.38f)}
            };
            int examined=0;
            float largest=0;
            foreach(var path in paths)
            {
                float previous=float.NaN;
                for(int i=1;i<path.Length;++i)
                {
                    int count=Mathf.CeilToInt(Vector2.Distance(path[i-1],path[i])/.057f);
                    for(int j=0;j<=count;++j)
                    {
                        var p=Vector2.Lerp(path[i-1],path[i],j/(float)count);
                        Require(Physics.Raycast(new Vector3(p.x,.63f,p.y),Vector3.down,out var hit,.95f,
                               Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore),"no footing at "+p);
                        Require(Mathf.Abs(hit.point.y-Grade(p.y))<.028f && hit.normal.y>.94f,
                               "Wrong threshold/paving height at "+p+" "+hit.point.y);
                        Require(p.y>=-.288f || hit.collider.transform.IsChildOf(kit),"Footing is not the genuine street at "+p);
                        float floor=hit.point.y;
                        if(!float.IsNaN(previous)) largest=Mathf.Max(largest,Mathf.Abs(previous-floor));
                        previous=floor;
                        float r=w.Body.radius;
                        var p0=new Vector3(p.x,floor+r+.032f,p.y);
                        var p1=new Vector3(p.x,floor+w.Body.height-r,p.y);
                        Require(!Physics.CheckCapsule(p0,p1,r,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore),
                                "Walking capsule hit an obstruction at "+p);
                        ++examined;
                    }
                }
            }
            Require(largest<.036f,"Unexpected step; do not mask with CharacterController stepOffset: "+largest);
            WFClockShopChapter3Review.CheckWalk(w); // old 144 room/courtyard checks still pass.
            CheckPhotoGate(w);
            Debug.Log($"WF_CLOCK_TOWN_ROUTE_OK {examined} arrival, west lane and return samples; max local rise {largest*1000:F1} mm. No dialogue, save or world writes.");
        }
        static Vector2 V(float x,float z)=>new Vector2(x,z);
        static void CheckPhotoGate(WFClockShopChapter3Walk w)
        {
            var cam=w.View.transform;
            Vector3 was=cam.position; Quaternion facing=cam.rotation; bool revealed=w.AfterReveal;
            try
            {
                w.SetDemoReveal(false);
                cam.position=new Vector3(-.77f,1.54f,2.68f);cam.LookAt(w.Frame);
                Require(w.AtFrame&&!w.TryInspect(),"The photo opened before supper.");
                w.SetDemoReveal(true);
                Require(w.TryInspect()&&w.Inspecting,"The 2051 photo does not open from the original counter.");
                w.ClosePhoto();
                Require(!w.Inspecting,"Closing photo failed.");
                cam.Rotate(0,180,0,Space.World);
                Require(!w.TryInspect(),"The photo opened while facing away.");
                cam.position=was;cam.LookAt(w.Frame);
                Require(!w.TryInspect(),"The photo opened from the street.");
                Debug.Log("WF_CLOCK_TOWN_PHOTO_OK pre/post supper, close, facing and distance.");
            }
            finally { cam.SetPositionAndRotation(was,facing);w.SetDemoReveal(revealed); }
        }
    }
}

