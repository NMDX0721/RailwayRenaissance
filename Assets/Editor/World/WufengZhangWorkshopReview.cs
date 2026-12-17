#if UNITY_EDITOR
using System;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
using Z=RailwayRenaissance.World.EditorTools.WufengZhangWorkshop;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>Visual proof and static clearance checks; never saves any scene.</summary>
    [InitializeOnLoad]
    public static class WufengZhangWorkshopReview
    {
        const string Armed="WF.ZhangWorkshop.PreviewOnce.1", SceneName="WufengCorridor_V1";
        public const string PreviewName="WF_ZhangWorkshop_PreviewOnly";
        public const float Setback=17f, Chainage=42f;
        const string YardShader="Assets/Shaders/World/WufengZhangYardBlend.shader";

        static Mesh yardMesh;
        static Material yardMaterial;

        static void PlaceYard(GameObject house, CorridorTerrainStreamer terrain)
        {
            var sh=AssetDatabase.LoadAssetAtPath<Shader>(YardShader);
            if(!sh || !sh.isSupported || ShaderUtil.ShaderHasError(sh))
                throw new InvalidDataException("Zhang local yard blend unavailable, leaving the lot untouched.");
            var tr=house.transform;
            var vertices=new System.Collections.Generic.List<Vector3>();
            var colors=new System.Collections.Generic.List<Color32>();
            var tris=new System.Collections.Generic.List<int>();
            const int rows=65,cols=86;
            var id=new int[rows*cols];
            Array.Fill(id,-1);
            int Resolve(int ix,int j)
            {
                int k=j*cols+ix;
                if(id[k]>=0)return id[k];
                Vector3 p=tr.TransformPoint(new Vector3(-5.4f+ix*.1697f,0,-3.37f+j*.1687f));
                if(!terrain.TrySampleHeight(p,out float h))throw new InvalidDataException("Yard extends off the current terrain.");
                p.y=h+.012f;
                id[k]=vertices.Count;
                vertices.Add(tr.InverseTransformPoint(p));
                var v=vertices[id[k]];
                float wall;
                float a=Cover(v.x,v.z,out wall);
                colors.Add(new Color32(255,(byte)Mathf.RoundToInt(wall*255f),255,(byte)Mathf.RoundToInt(a*255f)));
                return id[k];
            }
            for(int j=0;j<rows-1;j++)for(int ix=0;ix<cols-1;ix++)
            {
                float x=-5.4f+ix*.1697f,n=-3.37f+j*.1687f;
                if(Cover(x,n,out _)<.003f && Cover(x+.1697f,n,out _)<.003f &&
                    Cover(x,n+.1687f,out _)<.003f && Cover(x+.1697f,n+.1687f,out _)<.003f)continue;
                int a=Resolve(ix,j),b=Resolve(ix+1,j),c=Resolve(ix,j+1),d=Resolve(ix+1,j+1);
                tris.Add(a);tris.Add(c);tris.Add(b);tris.Add(b);tris.Add(c);tris.Add(d);
            }
            if(tris.Count<180 || tris.Count>10000)throw new InvalidDataException("Unexpected yard-blend footprint.");
            yardMesh=new Mesh{name="Zhang local ground color blend",hideFlags=HideFlags.DontSave};
            yardMesh.SetVertices(vertices);
            yardMesh.SetColors(colors);
            yardMesh.SetTriangles(tris,0);
            yardMesh.RecalculateNormals();
            yardMesh.RecalculateBounds();
            yardMaterial=new Material(sh){hideFlags=HideFlags.DontSave};
            yardMaterial.SetColor("_Tint",new Color(.327f,.254f,.185f,1f));
            var go=new GameObject("WF_Zhang_ShallowFootpath_NoCollider"){hideFlags=HideFlags.DontSave};
            go.transform.SetParent(tr,false);
            go.AddComponent<MeshFilter>().sharedMesh=yardMesh;
            var renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=yardMaterial;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=true;
            Debug.Log($"[WF ZHANG] Yard blend: {vertices.Count} native ground samples, {tris.Count/3} triangles, no terrain modifications/colliders.");
        }
        static float Cover(float x,float n,out float wallTone)
        {
            static float Dist(float x0,float n0,float w,float d)
            {
                var q=new Vector2(Mathf.Abs(x0)-w,Mathf.Abs(n0)-d);
                return new Vector2(Mathf.Max(0,q.x),Mathf.Max(0,q.y)).magnitude+Mathf.Min(0,Mathf.Max(q.x,q.y));
            }
            float house=Dist(x,n,4.78f,2.76f),store=Dist(x-7.2f,n,1.17f,1.46f);
            float walls=Mathf.Min(house,store);
            float ochre=.50f*(1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.03f,.52f,walls)));
            if(walls<-.085f)ochre=0;
            float curve=-.64f+.58f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(4f,7.4f,n));
            float scallop=.07f*Mathf.Sin(n*3.2f)+.05f*Mathf.Sin(n*4.16f-3f*x);
            float edge=(1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.26f,.91f,Mathf.Abs(x-curve)+scallop)));
            float head=Mathf.SmoothStep(0,1,Mathf.InverseLerp(3.24f,3.69f,n));
            float tail=1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(5.45f,7.38f,n));
            float path=edge*head*tail*.71f;
            float doorway=(1f-Mathf.Clamp01(new Vector2((x+.64f)/1.20f,(n-3.29f)/.70f).magnitude))*.38f;
            float shedToe=(1f-Mathf.Clamp01(new Vector2((x-7.52f)/.98f,(n-1.7f)/.79f).magnitude))*.48f;
            wallTone=Mathf.Lerp(.53f,.97f,Mathf.InverseLerp(-.08f,.34f,walls));
            return Mathf.Max(path,Mathf.Max(doorway,Mathf.Max(shedToe,ochre)));
        }


        // Register ahead of grass/undergrowth generation. A late drop-in can leave cached
        // flowers inside the home. No edits to terrain, baked meshes or scatter settings.
        static WufengZhangWorkshopReview()
        {
            if(SessionState.GetBool(Armed,false))Subscribe();
        }

        static void Subscribe()
        {
            SceneManager.sceneLoaded-=OnScene;
            SceneManager.sceneLoaded+=OnScene;
            EditorApplication.playModeStateChanged-=CancelOnExit;
            EditorApplication.playModeStateChanged+=CancelOnExit;
        }

        static void CancelOnExit(PlayModeStateChange state)
        {
            if(state==PlayModeStateChange.ExitingPlayMode || state==PlayModeStateChange.EnteredEditMode)
                ClearPreview();
        }

        // The baked Meshy canola layer is separate from WufengGroundScatter.
        // Suppress only clumps that intersect the two buildings during this Play pass.
        static readonly System.Collections.Generic.List<Renderer> covered=new();
        static GameObject preview;

        static void MaskIndoorCanola(GameObject house)
        {
            var field=GameObject.Find("Meshy_Canola_Field");
            if(!field || field.scene!=house.scene)return;
            var frame=house.transform;
            Bounds Region(float east,float width,float depth)
            {
                var bounds=new Bounds(frame.TransformPoint(new Vector3(east,1.28f,0f)),Vector3.zero);
                for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
                    bounds.Encapsulate(frame.TransformPoint(new Vector3(east+x*width*.5f,1.28f+y*1.45f,z*depth*.5f)));
                return bounds;
            }
            var room=Region(0,9.60f,5.60f);
            var store=Region(7.2f,2.36f,2.96f);
            int count=0;
            foreach(Transform clump in field.transform)
            {
                if(clump.name!="Canola_Bush" || !clump.gameObject.activeInHierarchy ||
                   (clump.position-frame.position).sqrMagnitude>144)continue;
                var parts=clump.GetComponentsInChildren<MeshRenderer>(true);
                if(!parts.Any(r=>room.Intersects(r.bounds) || store.Intersects(r.bounds)))continue;
                foreach(var r in parts)
                    if(!r.forceRenderingOff){covered.Add(r);r.forceRenderingOff=true;}
                count++;
            }
            Debug.Log($"[WF ZHANG] Masked {count} indoor canola clumps, {covered.Count} LOD renderers for Play only.");
        }

        public static void ClearPreview()
        {
            Disarm();
            EditorApplication.playModeStateChanged-=CancelOnExit;
            AssemblyReloadEvents.beforeAssemblyReload-=ClearPreview;
            foreach(var r in covered)if(r)r.forceRenderingOff=false;
            covered.Clear();
            if(preview)Object.DestroyImmediate(preview);
            if(yardMesh)Object.DestroyImmediate(yardMesh);
            if(yardMaterial)Object.DestroyImmediate(yardMaterial);
            yardMesh=null;yardMaterial=null;
            preview=null;
        }

        static void Disarm()
        {
            SessionState.EraseBool(Armed);
            SceneManager.sceneLoaded-=OnScene;
            EditorApplication.playModeStateChanged-=CancelOnExit;
        }

        [MenuItem(Z.Menu+"3 Preview south of the existing depot (Play once)")]
        public static void PreviewOnce()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().name!=SceneName ||
                SceneManager.sceneCount!=1 || (EditorSettings.enterPlayModeOptionsEnabled &&
                (EditorSettings.enterPlayModeOptions&EnterPlayModeOptions.DisableSceneReload)!=0))
                throw new InvalidOperationException("Open only WufengCorridor_V1 in Edit Mode with scene reload enabled.");
            SessionState.SetBool(Armed,true);
            Subscribe();
            EditorApplication.EnterPlaymode();
        }

        static void OnScene(Scene scene,LoadSceneMode mode)
        {
            if(!SessionState.GetBool(Armed,false) || !Application.isPlaying || scene.name!=SceneName)return;
            Disarm();
            if(GameObject.Find(PreviewName) || GameObject.Find(Z.House))return;
            var a=Object.FindAnyObjectByType<RailwayCorridorAlignment>();
            var t=Object.FindAnyObjectByType<CorridorTerrainStreamer>();
            var old=GameObject.Find("Laochen_Depot_Shed");
            if(!a || !t || !old || old.scene!=scene || t.gameObject.scene!=scene || a.gameObject.scene!=scene)
                throw new InvalidDataException("Expected the original Wufeng depot and terrain.");
            var q=a.SampleAt(0);
            var east=Vector3.ProjectOnPlane(q.Forward,Vector3.up).normalized;
            var north=Vector3.ProjectOnPlane(q.Right,Vector3.up).normalized;
            var c=a.SampleAt(Chainage).Position-north*Setback;
            var delta=c-old.transform.position;
            if(Mathf.Abs(Vector3.Dot(delta,east)-19)>.2f || Mathf.Abs(Vector3.Dot(delta,north)+11.8f)>.2f ||
                Vector3.Dot(east,Vector3.Cross(Vector3.up,north))<.999f)
                throw new InvalidDataException("Depot or route changed; re-survey before placing this preview.");
            float Ground(float e,float n)
            {
                if(!t.TrySampleHeight(c+east*e+north*n,out var h))throw new InvalidDataException("Outside terrain.");
                return h;
            }
            c.y=Ground(-.64f,3.81f)+.004f;
            float lo=float.MaxValue,hi=float.MinValue;
            for(float i=-5.12f;i<=8.62f;i+=.19f)for(float j=-3.28f;j<=4.31f;j+=.19f)
            {
                float relief=Ground(i,j)-c.y;
                // More than three centimetres remain to the lowest indoor floor at +.225 m.
                if(relief>.192f || relief<-.118f)
                    throw new InvalidDataException($"Insufficient floor clearance, terrain delta {relief:F3} m.");
                lo=Mathf.Min(lo,relief);hi=Mathf.Max(hi,relief);
            }
            for(float x=-1.59f;x<=.33f;x+=.06f)
            {
                float rise=.1125f+c.y-Ground(x,3.74f);
                if(rise<.045f || rise>.129f)throw new InvalidDataException("Unsafe step rise.");
            }
            Debug.Log($"[WF ZHANG] Yard relief {lo:F4}..{hi:F4} m; floor reserve {.225f-hi:F4} m.");
            var rot=Quaternion.LookRotation(north,Vector3.up);
            Physics.SyncTransforms();
            var obstacle=Physics.OverlapBox(c+Vector3.up*2.25f+east*1.75f+north*.78f,
                new Vector3(7.27f,2.23f,4.54f),rot,Physics.AllLayers,QueryTriggerInteraction.Ignore)
                .FirstOrDefault(b=>!(b is TerrainCollider));
            if(obstacle)throw new InvalidOperationException("Workshop candidate is occupied by "+obstacle.name);
            var house=Object.Instantiate(Load(Z.House),c,rot);
            house.name=PreviewName;
            preview=house;
            EditorApplication.playModeStateChanged+=CancelOnExit;
            AssemblyReloadEvents.beforeAssemblyReload+=ClearPreview;
            try { PlaceYard(house,t); MaskIndoorCanola(house); }
            catch { ClearPreview();throw; }
            house.hideFlags=HideFlags.DontSave;
            Physics.SyncTransforms();
            Debug.Log("[WF ZHANG] Preview placed before vegetation Start; old depot untouched.");
        }

        public static Vector3 L(float x, float y, float z)=>Z.Local(x,y,z);
        public static GameObject Load(string label)
        {
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(Z.PrefabDir+label+".prefab");
            if(!model) throw new FileNotFoundException(label);
            return model;
        }

        [MenuItem(Z.Menu+"2 Verify assets and inspect an isolated copy")]
        public static void Inspect()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Use Edit Mode.");
            var h=Load(Z.House);Validate(h,38);
            Validate(Load(Z.Cart),4);
            AssetDatabase.OpenAsset(h);
        }

        public static void Batch()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("Use in batch only.");
            string[] args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,"-zhangOutput");
            if(i<0 || i+1>=args.Length || !Path.IsPathRooted(args[i+1]))
                throw new ArgumentException("Specify -zhangOutput <absolute scratch folder>.");
            string folder=args[i+1];
            Directory.CreateDirectory(folder);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            if(args.Contains("-zhangSaveNew"))Z.BakeNew();
            var house=Object.Instantiate(Load(Z.House));
            var cart=Object.Instantiate(Load(Z.Cart));
            cart.SetActive(false);
            Validate(house,38); Validate(cart,4); Walk(house);

            var sun=new GameObject("Proof_Key").AddComponent<Light>();
            sun.type=LightType.Directional;
            sun.transform.rotation=Quaternion.LookRotation(new Vector3(.81f,-.57f,-.55f));
            sun.color=new Color(1f,.856f,.745f);
            sun.intensity=1.56f;
            sun.shadows=LightShadows.Soft;sun.shadowBias=.041f;sun.shadowNormalBias=.238f;
            RenderSettings.sun=sun;
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.61f,.672f,.76f);
            RenderSettings.ambientEquatorColor=new Color(.455f,.422f,.38f);
            RenderSettings.ambientGroundColor=new Color(.38f,.361f,.337f);
            var ground=GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale=new Vector3(11f,1f,11f);
            ground.transform.position=Vector3.down*.002f;
            var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor",new Color(.485f,.423f,.366f));
            mat.SetFloat("_Smoothness",.064f);
            ground.GetComponent<Renderer>().sharedMaterial=mat;
            var cam=ProofCamera();
            SetDoor(house,false);
            Validate(house,38);
            Shot(cam,folder,"north",L(5.39f,-12.86f,2.308f),L(-.647f,-2.273f,1.897f),34f);
            SetDoor(house,true);
            Shot(cam,folder,"entrance",L(-.85f,-6.883f,1.56f),L(.688f,-2.1f,1.356f),41f);
            Shot(cam,folder,"inside",L(.548f,-2.36f,1.673f),L(.021f,.61f,1.475f),78f);
            Shot(cam,folder,"machine",L(-1.31f,-1.792f,1.57f),L(-3.863f,.062f,1.342f),58f);
            Shot(cam,folder,"living",L(.69f,-1.694f,1.56f),L(3.043f,.631f,1.09f),62f);
            foreach (var r in house.GetComponentsInChildren<Renderer>())
                if (r.name.StartsWith("14_") || r.name.StartsWith("15_") || r.name.StartsWith("16_"))
                    r.enabled=false;
            Shot(cam,folder,"layout",L(6.731f,-12.8f,12f),L(-.83f,0,.805f),31f);
            house.SetActive(false);
            cart.SetActive(true);
            Shot(cam,folder,"handcar",L(2.861f,-3.53f,1.818f),L(0f,0f,.639f),25f);
            Debug.Log("[WF ZHANG] REVIEW_OK 7 screenshots; standalone, not live placement");
            Object.DestroyImmediate(mat);
        }

        internal static void Validate(GameObject obj,int expected)
        {
            var rs=obj.GetComponentsInChildren<MeshRenderer>(true);
            if(rs.Length!=expected)throw new InvalidDataException(obj.name+" renderer count: "+rs.Length);
            int tris=0;
            foreach(var r in rs)
            {
                var mf=r.GetComponent<MeshFilter>();
                if(!mf || !mf.sharedMesh || r.sharedMaterials.Length!=mf.sharedMesh.subMeshCount)
                    throw new InvalidDataException("Submesh slots: "+r.name);
                for(int i=0;i<mf.sharedMesh.subMeshCount;++i)tris+=(int)mf.sharedMesh.GetIndexCount(i)/3;
                foreach(var m in r.sharedMaterials)
                {
                    bool practical=m && (m.name=="WF_Zhang_Light" || m.name=="WF_Zhang_CoalFire");
                    string expectedShader=practical?"Universal Render Pipeline/Unlit":"Universal Render Pipeline/Lit";
                    if(!m || !m.GetTexture("_BaseMap") || m.shader.name!=expectedShader)
                        throw new InvalidDataException("Missing material or variant: "+r.name);
                }
            }
            var b=rs.First().bounds;
            foreach(var r in rs)b.Encapsulate(r.bounds);
            // Saved pivot is open. The leaf projects 17.7 cm past the closed envelope.
            bool opened=expected==38 && Quaternion.Angle(obj.transform.Find(Z.Hinge).localRotation,Quaternion.identity)>90f;
            if(expected==38 && (b.size-new Vector3(13.695f,4.526f,opened?7.260f:7.083f)).magnitude>.035f)
                throw new InvalidDataException("Wrong extents: "+b.ToString("F3"));
            if(expected==38 && tris>108_000)
                throw new InvalidDataException("Workshop mesh exceeds the near-scene triangle budget: "+tris);
            Debug.Log($"[WF ZHANG] {obj.name} OK; renderers={rs.Length} tris={tris} bounds={b.ToString("F3")} colliders={obj.GetComponentsInChildren<Collider>(true).Length}.");
        }

        public static void SetDoor(GameObject house,bool open)
        {
            house.transform.Find(Z.Hinge).localRotation=Quaternion.Euler(0,open?Z.SwingY:0f,0);
            Physics.SyncTransforms();
        }

        // Static swept samples: not a simulated keyboard walk or mouse-avatar test.
        public static void Walk(GameObject house)
        {
            Vector3 At(float x,float y,float z)=>house.transform.TransformPoint(L(x,y,z));
            SetDoor(house,false);
            if(!Physics.OverlapCapsule(At(.64f,-2.8f,.68f),At(.64f,-2.8f,1.5f),.38f)
                .Any(c=>c.name=="Leaf_closed" && c.transform.IsChildOf(house.transform)))
                throw new InvalidDataException("Closed door leaked.");
            SetDoor(house,true);
            int total=0;
            foreach(var size in new [] {new Vector2(.38f,1.68f),new Vector2(.29f,1.12f)})
            {
                void Segment(float u,float v,float u2,float v2)
                {
                    int n=Mathf.CeilToInt(Vector2.Distance(new Vector2(u,v),new Vector2(u2,v2))/.04f);
                    for(int i=0;i<=n;++i)
                    {
                        float x=Mathf.Lerp(u,u2,(float)i/n),y=Mathf.Lerp(v,v2,(float)i/n);
                        float floor=y< -3.733f ? 0f : y< -3.289f ? .1125f : .225f;
                        if(floor>0f && (!Physics.Raycast(At(x,y,floor+.10f),Vector3.down,out var hit,.125f,
                                Physics.AllLayers,QueryTriggerInteraction.Ignore) ||
                                Mathf.Abs(hit.point.y-house.transform.position.y-floor)>.007f))
                            throw new InvalidDataException($"Physical step missing at {x} / {y}");
                        var hits=Physics.OverlapCapsule(At(x,y,floor+.13f+size.x),At(x,y,floor+size.y-size.x),
                            size.x,~0,QueryTriggerInteraction.Ignore);
                        if(hits.Length>0)throw new InvalidDataException($"Blocked at ({x},{y}) by {hits[0].name}.");
                        ++total;
                    }
                }
                Segment(.64f,-4.75f,.64f,1.85f);
                Segment(.64f,-1.85f,-2.16f,-1.85f);
                Segment(-2.16f,-1.85f,-2.16f,.945f);
                Segment(.64f,-.104f,1.24f,-.104f);
                Segment(1.24f,-.104f,1.18f,1.14f);
            }
            Debug.Log($"[WF ZHANG] WALK_OK {total} static standing/crouching capsule checks; closed leaf block verified.");
        }

        public static Camera ProofCamera()
        {
            var cam=new GameObject("WF_Zhang_ProofCamera").AddComponent<Camera>();
            cam.enabled=false;
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.54f,.682f,.805f);
            cam.nearClipPlane=.035f;cam.farClipPlane=170f;
            cam.allowHDR=true;cam.allowMSAA=true;
            return cam;
        }

        public static void Shot(Camera camera,string folder,string id,Vector3 from,Vector3 to,float fov)
        {
            var rt=RenderTexture.GetTemporary(1600,900,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
            var old=RenderTexture.active;
            var tex=new Texture2D(1600,900,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=rt;
                camera.transform.position=from;
                camera.transform.LookAt(to);
                camera.fieldOfView=fov;
                camera.Render();
                RenderTexture.active=rt;
                tex.ReadPixels(new Rect(0,0,1600,900),0,0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(folder,"WF_Zhang_"+id+".png"),tex.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture=null;
                RenderTexture.active=old;
                Object.DestroyImmediate(tex);
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }
}
#endif

