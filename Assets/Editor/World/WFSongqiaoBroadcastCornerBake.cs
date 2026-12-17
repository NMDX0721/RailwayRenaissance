#if UNITY_EDITOR
using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>Explicit local model-to-prefab bake. Does not open, create, or save a game scene.</summary>
    public static class WFSongqiaoBroadcastCornerBake
    {
        const string BaseMenu = "Railway/World/Wufeng Chapter Drafts/Songqiao radio - ";
        const string Model = "Assets/Models/World/SongqiaoRadio/WF_Songqiao_BroadcastCorner.fbx";
        const string Dir = "Assets/Prefabs/World/SongqiaoRadio";
        const string Target = Dir+"/WF_Songqiao_BroadcastCorner.prefab";
        const string Palette = "Assets/Materials/World/Wufeng_";
        const string Purple = Dir+"/SongqiaoRadio_VioletEnamel.mat";
        const string Brass = Dir+"/SongqiaoRadio_AgedBrass.mat";
        const string DryMatPrefix=Dir+"/SongqiaoRadio_Dry_";
        const string DryShaderPath=Dir+"/SongqiaoDryInteriorFinish.shader";
        // Local, non-runtime finish variants. Guard against both accidental public edits and partial installs.
        static readonly Dictionary<(string renderer,int slot),string> DryRoles = new()
        {
            [("RadioCabinet_Combined",0)]="Baked_Green_Enamel",
            [("RadioCabinet_Combined",3)]="Aged_Tinned_Panel",
            [("RadioCabinet_Combined",5)]="Dial_Matte_Plate",
            [("Knob_Combined",0)]="Bakelite_Handled_Grip",
            [("Knob_Combined",1)]="Bakelite_Matte_Centre",
            [("CastGrate_Combined",2)]="Aged_Tinned_Panel",
            [("CastGrate_Combined",3)]="Forged_Grate_Iron",
            [("CastGrate_Combined",4)]="Aged_Pipe_Brass"
        };
        const float Tolerance = .0025f;

        static readonly Dictionary<string,string> Slots = new Dictionary<string,string>(StringComparer.Ordinal)
        {
            ["Mat_LampGreen"]="LampGreen", ["Mat_Dark_Rim"]="PaintBlueDark",
            ["Mat_TinPatch"]="TinPatch", ["Mat_Tunnel_Void"]="Tunnel_Void",
            ["Mat_StoneTrim"]="StoneTrim", ["Mat_Steel_Dark"]="Steel_Dark",
            ["Mat_White_Paint"]="White_Paint", ["Mat_PaintBlueDark"]="PaintBlueDark",
            ["Mat_Bamboo_Basket"]="__brass", ["Mat_RoofTileB"]="RoofTileB",
            ["Mat_Bezel_glass_alternative"]="PaintBlueDark", ["Mat_Zisu"]="__violet"
        };
        static readonly (string path,Vector3 position)[] Anchors =
        {
            ("Oversized_button",new Vector3(-.518f,.855f,0)),
            ("Zisu_button_cue",new Vector3(-.56f,1.034f,0)),
            ("Warm_pipe_grate",new Vector3(-1.64f,.22f,-.827f)),
            ("Warm_pipe_grate/Bottlecap_scale_study",new Vector3(-1.94f,.10f,-.735f)),
            ("Warm_pipe_grate/Zisu_before_broadcast",new Vector3(-1.64f,.04f,-.677f))
        };

        [MenuItem(BaseMenu + "Bake independent prop prefab")]
        static void BakeMenu() => Bake();
        [MenuItem(BaseMenu + "Validate baked prefab")]
        static void CheckMenu() => Validate();

        static void Need(bool good,string msg)
        { if (!good) throw new InvalidOperationException("Songqiao radio: "+msg); }
        static T One<T>(IEnumerable<T> matches, string msg)
        {
            var found=matches.ToArray();
            Need(found.Length==1,msg);
            return found[0];
        }

        static bool CompatibleEditor() =>
            !EditorApplication.isCompiling && !EditorApplication.isUpdating &&
            !EditorApplication.isPlayingOrWillChangePlaymode &&
            UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage() == null;
        static Material Project(string n)
        {
            var m=AssetDatabase.LoadAssetAtPath<Material>(Palette+n+".mat");
            Need(m && m.shader && m.shader.name!="Hidden/InternalErrorShader","missing project material "+n);
            return m;
        }
        static Material ShellMat(string slot,Material violet,Material brass)
        {
            string s=slot.Replace(" (Instance)","").Trim();
            int dot=s.LastIndexOf('.');
            if (dot>=0 && int.TryParse(s.Substring(dot+1),out _)) s=s.Substring(0,dot);
            Need(Slots.TryGetValue(s,out string token),"unmapped FBX material "+slot);
            return token=="__violet" ? violet : token=="__brass" ? brass : Project(token);
        }
        static void Collision(Transform root,string name,Vector3 center,Vector3 size)
        {
            var obj=new GameObject(name);
            obj.transform.SetParent(root,false);
            var c=obj.AddComponent<BoxCollider>();
            c.center=center; c.size=size;
        }

        public static void Bake()
        {
            Need(CompatibleEditor(),"finish any Play transition and leave Prefab Mode.");
            var old=AssetDatabase.LoadAssetAtPath<GameObject>(Target);
            if(old) {Validate();return;}
            var art=AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            Need(art,"preflight: place the approved E FBX at the model path.");
            Need(!art.GetComponentInChildren<Light>(true) && !art.GetComponentInChildren<Camera>(true),
                "stage lighting or camera accidentally imported.");
            var seed = Project("PaintBlue");
            var brassSeed=Project("TinPatch");
            var root=new GameObject("Broadcast_corner");
            GameObject imported=null;
            try
            {
                imported=Object.Instantiate(art);
                var marker=One(imported.GetComponentsInChildren<Transform>(true).Where(t => t.name=="Oversized_button"),
                    "exactly one oversized button pivot required.");
                var props=marker.parent;
                Need(props!=null && props.position.sqrMagnitude<.000002f,"FBX parent moved from origin.");
                foreach(var q in Anchors)
                {
                    var present=props.Find(q.path);
                    Need(present && (present.position-q.position).magnitude<Tolerance,
                        $"axis/scale regression for {q.path}; do not correct with a guessed 90° rotation.");
                }
                var originalMeshes=props.GetComponentsInChildren<MeshRenderer>(true);
                Need(originalMeshes.Length==5,"FBX must contain exactly 5 grouped mesh renderers.");
                foreach(var r in originalMeshes)
                    foreach(var m in r.sharedMaterials)
                    {
                        Need(m,"missing imported material identifier.");
                        _=ShellMat(m.name,seed,brassSeed);
                    }
                Need(AssetDatabase.IsValidFolder("Assets/Prefabs/World"),"project World prefab folder is missing.");
                if(!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Prefabs/World","SongqiaoRadio");
                var violet=AssetDatabase.LoadAssetAtPath<Material>(Purple);
                if(!violet)
                {
                    violet=new Material(seed){name="SongqiaoRadio_VioletEnamel"};
                    string baseColor=violet.HasProperty("_BaseColor")?"_BaseColor":"_Color";
                    violet.SetColor(baseColor,new Color(.43f,.20f,.57f));
                    AssetDatabase.CreateAsset(violet,Purple);
                }
                var brass=AssetDatabase.LoadAssetAtPath<Material>(Brass);
                if(!brass)
                {
                    brass=new Material(brassSeed){name="SongqiaoRadio_AgedBrass"};
                    string baseColor=brass.HasProperty("_BaseColor")?"_BaseColor":"_Color";
                    brass.SetColor(baseColor,new Color(.32f,.23f,.12f));
                    if(brass.HasProperty("_Metallic")) brass.SetFloat("_Metallic",.64f);
                    if(brass.HasProperty("_Smoothness")) brass.SetFloat("_Smoothness",.45f);
                    AssetDatabase.CreateAsset(brass,Brass);
                }
                foreach(var r in originalMeshes)
                {
                    var current=r.sharedMaterials;
                    for(int i=0;i<current.Length;i++) current[i]=ShellMat(current[i].name,violet,brass);
                    r.sharedMaterials=current;
                }
                foreach(var c in props.Cast<Transform>().ToArray()) c.SetParent(root.transform,true);
                Collision(root.transform,"Iron_case__OriginalCollider",new Vector3(0,.76f,0),new Vector3(.77f,1.48f,1.07f));
                Collision(root.transform,"Portable_battery__OriginalCollider",new Vector3(-.28f,.213f,1.18f),new Vector3(.62f,.385f,.42f));
                Check(root);
                Need(PrefabUtility.SaveAsPrefabAsset(root,Target),"persistent prefab save was rejected.");
            }
            finally
            {
                if(imported) Object.DestroyImmediate(imported);
                Object.DestroyImmediate(root);
            }
            Validate();
        }

        public static void Validate()
        {
            var saved=AssetDatabase.LoadAssetAtPath<GameObject>(Target);
            Need(saved,"saved prefab not found.");
            var isolated=PrefabUtility.LoadPrefabContents(Target);
            try { Check(isolated); }
            finally { PrefabUtility.UnloadPrefabContents(isolated); }
            Debug.Log("WF_SONGQIAO_RADIO_PREFAB_OK: 5 renderers, 5 exact cues, 2 original collision envelopes. No scripted state.");
        }
        static void Check(GameObject root)
        {
            var rs=root.GetComponentsInChildren<MeshRenderer>(true);
            Need(rs.Length==5,"prefab renderer grouping changed.");
            foreach(var q in Anchors)
            {
                var t=root.transform.Find(q.path);
                Need(t && (root.transform.InverseTransformPoint(t.position)-q.position).magnitude<Tolerance,
                    "missing/moved persisted marker " + q.path);
            }
            Need(root.GetComponentsInChildren<BoxCollider>(true).Length==2 &&
                root.GetComponentsInChildren<Collider>(true).Length==2 &&
                root.GetComponentsInChildren<MonoBehaviour>(true).Length==0 &&
                root.GetComponentsInChildren<Light>(true).Length==0 &&
                root.GetComponentsInChildren<Camera>(true).Length==0 &&
                root.GetComponentsInChildren<AudioSource>(true).Length==0,
                "unexpected component in asset.");
            bool usesDryFinish=rs.Any(r => r.sharedMaterials.Any(m => m &&
                AssetDatabase.GetAssetPath(m).StartsWith(DryMatPrefix,StringComparison.Ordinal)));
            if(usesDryFinish)
                Need(DryRoles.All(q=>rs.Count(r=>r.name==q.Key.renderer && r.sharedMaterials.Length>q.Key.slot)==1),
                    "missing or duplicate R3B renderer slot");
            foreach(var r in rs)
            {
                Need(r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh && f.sharedMesh.vertexCount>0,
                    "missing persistent FBX mesh on "+r.name);
                var assigned=r.sharedMaterials;
                for(int i=0;i<assigned.Length;i++)
                {
                    var material=assigned[i];
                    string p=material?AssetDatabase.GetAssetPath(material):"";
                    bool allowed=DryRoles.TryGetValue((r.name,i),out string role);
                    if(usesDryFinish && allowed)
                        Need(p==DryMatPrefix+role+".mat" && material.shader &&
                            AssetDatabase.GetAssetPath(material.shader)==DryShaderPath,"expected local R3B role "+role+" on "+r.name+"/"+i);
                    else
                        Need(p==Purple || p==Brass || p.StartsWith(Palette,StringComparison.Ordinal),
                            "expected read-only project materials/local violet and brass forks on "+r.name+"/"+i);
                }
            }
        }
    }
}
#endif


