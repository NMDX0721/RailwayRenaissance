using System;
using System.IO;
using System.Linq;
using RailwayRenaissance.Characters;
using RailwayRenaissance.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class XingningSetup
{
    const string Root = "Assets/Models/Characters/Xingning/";
    const string Prefab = "Assets/Prefabs/Characters/Xingning.prefab";
    const string Review = "Library/XN/";
    static T Load<T>(string name) where T : Object => AssetDatabase.LoadAssetAtPath<T>(Root + name);

    static void Import(string file, bool motion)
    {
        var imp = (ModelImporter)AssetImporter.GetAtPath(Root + file);
        imp.animationType = ModelImporterAnimationType.Human;
        imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        imp.materialImportMode = ModelImporterMaterialImportMode.None;
        imp.importBlendShapes = true;
        imp.importBlendShapeNormals = ModelImporterNormals.None;
        imp.importAnimation = motion;
        if (motion)
        {
            var clips = imp.defaultClipAnimations;
            foreach (var clip in clips)
            {
                clip.name = clip.takeName.Contains("Walk") ? "Walk" : "Run";
                clip.loopTime = clip.loopPose = true;
                clip.lockRootRotation = clip.lockRootHeightY = true;
                clip.keepOriginalOrientation = true;
            }
            imp.clipAnimations = clips;
        }
        if (!motion)
        {
            // This mesh has sculpted eyes. Humanoid auto-mapping can mistake
            // paired fringe roots for eye bones and translate them during playback.
            var desc = imp.humanDescription;
            if (desc.human == null || desc.human.Length == 0)
            {
                imp.SaveAndReimport();
                desc = imp.humanDescription;
            }
            desc.human = desc.human.Where(h => !h.boneName.StartsWith("Hair_") && !h.boneName.StartsWith("XN_")).ToArray();
            if (desc.skeleton != null && desc.skeleton.Any(b => b.name.StartsWith("Hair_Fringe_L_")))
                desc.skeleton = Array.Empty<SkeletonBone>();
            imp.humanDescription = desc;
        }
        imp.SaveAndReimport();
    }

    static Material MakeMaterial(string part)
    {
        foreach (var suffix in new[] { ".png", "Normal.png" })
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(Root + part + suffix);
            importer.maxTextureSize = 4096;
            if (suffix.StartsWith("Normal")) importer.textureType = TextureImporterType.NormalMap;
            importer.SaveAndReimport();
        }
        var mat = Load<Material>(part + ".mat");
        if (!mat)
        {
            mat = new Material(Shader.Find("RailwayRenaissance/AnimeToon"));
            AssetDatabase.CreateAsset(mat, Root + part + ".mat");
        }
        mat.SetTexture("_BaseMap", Load<Texture2D>(part + ".png"));
        mat.SetTexture("_BumpMap", Load<Texture2D>(part + "Normal.png"));
        mat.SetFloat("_NormalScale", .38f);
        mat.SetFloat("_SmoothnessScale", .16f);
        mat.SetFloat("_SpecIntensity", .08f);
        mat.SetFloat("_HairSpecIntensity", .22f);
        mat.SetFloat("_SkinForm", .6f);
        if (part == "Body")
        {
            mat.SetFloat("_ToonLips", 1);
            mat.EnableKeyword("_TOON_LIPS");
        }
        else
        {
            mat.SetColor("_BaseColor", new Color(.83f,.80f,.79f,1));
            mat.SetFloat("_HairSatin", .86f);
            mat.SetFloat("_HairHemi", .32f);
            mat.SetFloat("_HairDepth", .37f);
            mat.SetFloat("_HairSoft", 0f);
            mat.SetFloat("_NormalScale", .21f);
            mat.SetFloat("_HairSpecIntensity", .19f);
            mat.SetFloat("_RimIntensity", .12f);
            mat.SetColor("_HairRingTint", new Color(1,.79f,.62f,1));
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    [MenuItem("Railway/Characters/Xingning/Rebuild")]
    public static void Build()
    {
        Import("Xingning.fbx", false);
        Import("Motion.fbx", true);
        var controller = Load<AnimatorOverrideController>("Xingning.overrideController");
        if (!controller)
        {
            controller = new AnimatorOverrideController(AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                "Assets/Models/Characters/Suiyue/Suiyue_Animator.controller"));
            AssetDatabase.CreateAsset(controller, Root + "Xingning.overrideController");
        }
        var clips = AssetDatabase.LoadAllAssetsAtPath(Root + "Motion.fbx").OfType<AnimationClip>();
        foreach (string state in new[] { "Walk", "Run" })
        {
            var clip = clips.Single(c => c.name == state && c.humanMotion);
            controller["Suiyue_" + state] = clip;
            if (controller["Suiyue_" + state] != clip) throw new Exception(state);
        }
        EditorUtility.SetDirty(controller);
        var body = MakeMaterial("Body");
        var hair = MakeMaterial("Hair");
        var go = Object.Instantiate(Load<GameObject>("Xingning.fbx"));
        try
        {
            go.name = "Xingning";
            go.transform.localScale = Vector3.one * (1.50f / 1.70f);
            var anim = go.GetComponent<Animator>();
            if (!anim || !anim.avatar || !anim.avatar.isValid || !anim.avatar.isHuman)
                throw new Exception("Invalid Xingning avatar");
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var skins = go.GetComponentsInChildren<SkinnedMeshRenderer>();
            skins.Single(s => s.name == "Hair").sharedMaterial = hair;
            var face = skins.Single(s => s.name == "BodyBase");
            face.sharedMaterial = body;
            body.SetFloat("_FittedTrim",.78f);
            EditorUtility.SetDirty(body);
            var top = skins.Single(s=>s.name=="UnderwearTop");
            var bottom = skins.Single(s=>s.name=="UnderwearBottom");
            foreach (var piece in new[]{top,bottom})
            {
                var material = Load<Material>(piece.name+".mat");
                if (!material)
                {
                    material = new Material(body);
                    material.DisableKeyword("_TOON_LIPS");
                    material.SetFloat("_ToonLips",0);
                    AssetDatabase.CreateAsset(material,Root+piece.name+".mat");
                }
                material.SetFloat("_SkinForm",0);
                material.SetFloat("_FittedTrim",.78f);
                material.SetFloat("_NormalScale",.19f);
                material.SetFloat("_SpecIntensity",.035f);
                EditorUtility.SetDirty(material);
                piece.sharedMaterial = material;
                if (piece.sharedMesh.vertexCount<8000 || piece.bones.Length<2)
                    throw new Exception("Missing garment skin "+piece.name);
            }
            if (bottom.sharedMesh.GetBlendShapeIndex("Seated")<0)
                throw new Exception("Missing seated garment shape");
            foreach (var key in new[] { "Blink", "Smile", "Joy", "Grin", "Question", "Concern", "Surprise", "Focus", "Frown", "Speak", "Seated" })
                if (face.sharedMesh.GetBlendShapeIndex(key) < 0) throw new Exception(key);
            var mouth = skins.Single(s => s.name == "Lips");
            var lipMat = Load<Material>("Lips.mat");
            if (!lipMat)
            {
                lipMat = new Material(Shader.Find("RailwayRenaissance/XingningLips"));
                AssetDatabase.CreateAsset(lipMat,Root+"Lips.mat");
            }
            mouth.sharedMaterial = lipMat;
            foreach (var key in new[] {"Smile","Frown","Speak","Round","Grin"})
                if (mouth.sharedMesh.GetBlendShapeIndex(key)<0) throw new Exception("Lip key "+key);
            go.AddComponent<XingningPose>();
            go.AddComponent<XingningHands>();
            go.AddComponent<XingningFace>().Bind(face,mouth,bottom);
            var springs = go.AddComponent<CharacterSpringBone>();
            springs.AutoSetupChains(true);
            springs.ConfigureShortBob();
            go.AddComponent<XingningWind>();
            var transforms = go.GetComponentsInChildren<Transform>();
            springs.ConfigureBodySprings(BodyNames.Select(name =>
            {
                bool rear = name.StartsWith("Glute_", StringComparison.Ordinal);
                var bone = transforms.Single(t => t.name == name);
                if (!face.bones.Contains(bone)) throw new Exception("Missing skin binding " + name);
                return new CharacterSpringBone.BreastSpring {
                    name = name, bone = bone, facesBackward = rear,
                    stiffness = rear ? 228f : 195f, damping = rear ? 19f : 14.7f,
                    inertiaScale = rear ? .34f : .47f, accelerationResponse = rear ? 18f : 23f,
                    gravitySag = rear ? .0004f : .0005f, maxAngleDeg = rear ? 3.5f : 6.3f,
                    translationGain = rear ? .49f : .91f, maxWorldOffset = rear ? .0041f : .0128f
                };
            }).ToArray());
            if (springs.ChainCount != 16) throw new Exception("Missing hair chains");
            PrefabUtility.SaveAsPrefabAsset(go, Prefab);
            AssetDatabase.SaveAssets();
        }
        finally { Object.DestroyImmediate(go); }
    }

    public static void Batch()
    {
        Build();
        if (Environment.GetCommandLineArgs().Contains("-buildStreet")) WufengStreetBuilder.Build();
        Directory.CreateDirectory(Review);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool("XNReview", true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Register() => EditorApplication.playModeStateChanged += state =>
    {
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("XNReview", false)) return;
        SessionState.SetBool("XNReview", false);
        EditorApplication.update += Tick;
    };

    static readonly string[] States = { "Idle", "Walk", "Run", "Wave", "Inspect", "Talk", "Sit_Idle", "Jump", "Idle", "Idle_LookAround", "Idle" };
    static readonly bool Movie = Environment.GetCommandLineArgs().Contains("-xingningFrames");
    static float maxOpening;
    static readonly string[] BodyNames = { "Chest_L", "Chest_R", "Glute_L", "Glute_R" };
    static readonly float[] BodyPeak = new float[4];
    static readonly float[] BodyMin = new float[4];

    // Compare the bottom 85 mm of the bob in head space with all hair
    // joints reset on the same animation frame. Exclude the moving crown.
    static Vector3[] previousBend;
    static void MeasureHair(string state, int t)
    {
        var hair = actor.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r => r.name=="Hair");
        var bind = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab).GetComponentsInChildren<Transform>();
        var bones = hair.bones.Where(b=>b && b.name.StartsWith("Hair_",StringComparison.Ordinal)).ToArray();
        var original = bones.Select(b=>b.localRotation).ToArray();
        var sample = new Mesh();
        try
        {
            hair.BakeMesh(sample);
            var active = sample.vertices;
            foreach (var b in bones) b.localRotation = bind.Single(x=>x.name==b.name).localRotation;
            hair.BakeMesh(sample);
            var neutral = sample.vertices;
            if (sample.bounds.size.y < .18f || sample.bounds.size.y > .6f)
                throw new Exception("Check hair scale "+sample.bounds.size);
            var head = actor.GetBoneTransform(HumanBodyBones.Head);
            var up = Quaternion.Inverse(hair.transform.rotation)*head.up;
            float bottom = float.MaxValue;
            foreach (var p in neutral) bottom = Mathf.Min(bottom,Vector3.Dot(p,up));
            float sum=0, peak=0, travel=0;
            if (t==2) previousBend = new Vector3[active.Length];
            var relative = Quaternion.Inverse(head.rotation)*hair.transform.rotation;
            int total=0, moved=0;
            for (int i=0; i<active.Length; i++)
            {
                if (Vector3.Dot(neutral[i],up)>bottom+.085f) continue;
                float mm = (active[i]-neutral[i]).magnitude*1000;
                var bend = relative*(active[i]-neutral[i]);
                if (t>2) travel += Vector3.Distance(previousBend[i],bend)*1000;
                previousBend[i] = bend;
                sum += mm;
                peak = Mathf.Max(peak,mm);
                total++;
                if (mm>3) moved++;
            }
            if (total==0 || !float.IsFinite(sum)) throw new Exception("Invalid hair sample");
            File.AppendAllText(Review+"hairMotion.csv",$"{state},{t},{sum/total:F3},{peak:F3},{100f*moved/total:F2},{travel/total:F3}\n");
        }
        finally
        {
            for (int j=0;j<bones.Length;j++) bones[j].localRotation=original[j];
            Object.DestroyImmediate(sample);
        }
    }
    // Export only the posed neighbourhood used by check_xingning_fold.py.
    static void ExportFold(SkinnedMeshRenderer skin, Transform[] fingers, string side, Vector3 center)
    {
        var baked = new Mesh();
        try
        {
            skin.BakeMesh(baked);
            var vertices = baked.vertices;
            var weights = skin.sharedMesh.boneWeights;
            var digit = skin.bones.Select(b=>Array.IndexOf(fingers,b)).ToArray();
            var map = new int[vertices.Length];
            int count = 0;
            using (var file = new BinaryWriter(File.Create(Review+"hand"+side+".bin")))
            {
                for (int i=0;i<vertices.Length;i++)
                {
                    // BakeMesh includes scale already.
                    var p = skin.transform.position + skin.transform.rotation*vertices[i] - center;
                    map[i] = -1;
                    if (p.sqrMagnitude > .09f*.09f) continue;
                    map[i] = count++;
                    file.Write(p.x*1000);
                    file.Write(p.y*1000);
                    file.Write(p.z*1000);
                    file.Write((float)digit[weights[i].boneIndex0]);
                }
            }
            var triangles = baked.triangles;
            using (var file = new BinaryWriter(File.Create(Review+"tri"+side+".bin")))
            {
                for (int i=0;i<triangles.Length;i+=3)
                {
                    int a=map[triangles[i]], b=map[triangles[i+1]], c=map[triangles[i+2]];
                    if (a<0 || b<0 || c<0) continue;
                    file.Write(a);
                    file.Write(b);
                    file.Write(c);
                }
            }
            File.WriteAllLines(Review+"bones"+side+".txt",fingers.Select(t=>t.name));
        }
        finally { Object.DestroyImmediate(baked); }
    }

    // Compare coincident lining and garment rims after skinning and morphs.
    static void CheckGarmentRims(string state)
    {
        var skins = actor.GetComponentsInChildren<SkinnedMeshRenderer>();
        var body = skins.Single(s=>s.name=="BodyBase");
        var sample = new Mesh();
        try
        {
            var ids = new System.Collections.Generic.Dictionary<Vector3,int>();
            var bind = body.sharedMesh.vertices;
            for (int i=0;i<bind.Length;i++) ids[bind[i]]=i;
            body.BakeMesh(sample);
            var posed = sample.vertices;
            foreach (string name in new[]{"UnderwearTop","UnderwearBottom"})
            {
                var piece = skins.Single(s=>s.name==name);
                piece.BakeMesh(sample);
                var garment = sample.vertices;
                var rest = piece.sharedMesh.vertices;
                int matches=0;
                float peak=0;
                for (int i=0;i<rest.Length;i++)
                {
                    if (!ids.TryGetValue(rest[i],out int j)) continue;
                    matches++;
                    peak = Mathf.Max(peak,Vector3.Distance(garment[i],posed[j])*1000);
                }
                File.AppendAllText(Review+"report.txt",$"{state} {name} rim samples={matches} max_mm={peak:F4}\n");
                if (matches<500 || !float.IsFinite(peak) || peak>.5f)
                    throw new Exception("Garment seam mismatch "+name+" "+state);
            }
        }
        finally { Object.DestroyImmediate(sample); }
    }
    static void MeasureSurface(string state, int t)
    {
        var body = actor.GetComponentsInChildren<SkinnedMeshRenderer>().Single(s => s.name == "BodyBase");
        var bind = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab).GetComponentsInChildren<Transform>();
        var live = actor.GetComponentsInChildren<Transform>();
        var pairs = BodyNames.Take(2).Select(n => (bone:live.Single(b=>b.name==n), rest:bind.Single(b=>b.name==n))).ToArray();
        var saved = pairs.Select(p => (p.bone.localPosition,p.bone.localRotation)).ToArray();
        var sample = new Mesh();
        try
        {
            body.BakeMesh(sample);
            var active = sample.vertices;
            foreach (var p in pairs)
                p.bone.SetLocalPositionAndRotation(p.rest.localPosition,p.rest.localRotation);
            body.BakeMesh(sample);
            var neutral = sample.vertices;
            // BakeMesh already includes the imported FBX scale. Guard against double conversion.
            if (sample.bounds.size.y < 1f || sample.bounds.size.y > 2f) throw new Exception("Check baked bounds " + sample.bounds.size);
            float peak = 0;
            int count = 0;
            for (int i=0; i<active.Length; i++)
            {
                float mm = (active[i]-neutral[i]).magnitude*1000;
                if (!float.IsFinite(mm)) throw new Exception("Invalid skinning");
                peak = Mathf.Max(peak,mm);
                if (mm > 2) count++;
            }
            File.AppendAllText(Review+"surface.csv",$"{state},{t},{peak:F3},{count}\n");
        }
        finally
        {
            for (int i=0;i<pairs.Length;i++)
                pairs[i].bone.SetLocalPositionAndRotation(saved[i].localPosition,saved[i].localRotation);
            Object.DestroyImmediate(sample);
        }
    }
    static void MeasureBody(int t, string label, bool settled = false)
    {
        var springs = actor.GetComponent<CharacterSpringBone>();
        for (int i=0; i<BodyNames.Length; i++)
        {
            if (!springs.TryGetBodySpringOffset(BodyNames[i],out float offset) ||
                !float.IsFinite(offset) || offset > (i<2 ? .01281f : .00411f))
                throw new Exception("Invalid spring " + BodyNames[i]);
            float mm = offset*1000;
            BodyPeak[i] = t==12 ? mm : Mathf.Max(BodyPeak[i],mm);
            BodyMin[i] = t==12 ? mm : Mathf.Min(BodyMin[i],mm);
            if (settled && mm>.55f) throw new Exception("Unsettled " + BodyNames[i]);
        }
        if (settled || t==45)
        {
            var ranges = BodyNames.Select((n,i) => $"{n}={BodyMin[i]:F2}..{BodyPeak[i]:F2}");
            File.AppendAllText(Review+"report.txt", label+" bone mm "+string.Join(" ",ranges)+"\n");
            if (label=="Run" && BodyPeak.Any(v => v<.65f)) throw new Exception("Body spring inactive");
        }
    }
    static Animator actor;
    static Camera camera;
    static Transform crown;
    static Quaternion rest;
    static int frame, start;
    static float peak;
    static Quaternion calm, wind;
    static float Weight(string key)
    {
        var skin = actor.GetComponentsInChildren<SkinnedMeshRenderer>().Single(s => s.name == "BodyBase");
        return skin.GetBlendShapeWeight(skin.sharedMesh.GetBlendShapeIndex(key));
    }
    // Replay the same displacement at three rates independently of rendering.
    static void CheckShelter()
    {
        var wind = actor.GetComponent<XingningWind>();
        var roof = new GameObject("Wind test roof");
        var wall = new GameObject("Wind test wall");
        try
        {
            Vector3 p = Vector3.up*25;
            roof.transform.position=p+Vector3.up*2;
            wall.transform.position=p-Vector3.right*2;
            roof.AddComponent<BoxCollider>().size=new Vector3(4,.2f,4);
            wall.AddComponent<BoxCollider>().size=new Vector3(.2f,4,4);
            Physics.SyncTransforms();
            float closed = wind.ShelterFactor(p,Vector3.right);
            float covered = wind.ShelterFactor(p,Vector3.left);
            float open = wind.ShelterFactor(p+Vector3.forward*8,Vector3.right);
            if (closed!=0 || covered<=0 || covered>=open || open!=1)
                throw new Exception("Wind shelter failed");
            File.AppendAllText(Review+"report.txt",$"Exposure open={open} roof={covered} closed={closed}\n");
        }
        finally { Object.DestroyImmediate(roof); Object.DestroyImmediate(wall); }
    }

    static void CheckDynamics()
    {
        foreach (int fps in new[]{30,60,120})
        {
            var clone = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
            try
            {
                var physics = clone.GetComponent<CharacterSpringBone>();
                physics.SetWind(Vector3.zero,0);
                var bones = clone.GetComponentsInChildren<Transform>();
                var tips = new[]{"Hair_Crown_L_02","Hair_Fringe_XN_L_02","Hair_Front_R_02","Hair_Back_C_02"}
                    .Select(name=>bones.Single(b=>b.name==name)).ToArray();
                float dt = 1f/fps;
                for (int i=0; i<fps; i++) physics.ReviewStep(dt);
                var calm = tips.Select(b=>b.localRotation).ToArray();
                var peak = new float[tips.Length];
                float chest = 0, rear = 0, settle = 0;
                for (int i=1; i<=fps*3; i++)
                {
                    float t = Mathf.Min(2f,i*dt);
                    clone.transform.position = new Vector3(.04f*Mathf.Sin(2*Mathf.PI*t),
                        .028f*Mathf.Sin(6*Mathf.PI*t),.12f*t);
                    clone.transform.rotation = Quaternion.Euler(0,24*Mathf.Sin(Mathf.PI*t),0);
                    physics.ReviewStep(dt);
                    float angle = 0;
                    for (int j=0;j<tips.Length;j++)
                    {
                        float delta = Quaternion.Angle(calm[j],tips[j].localRotation);
                        peak[j] = Mathf.Max(peak[j],delta);
                        angle = Mathf.Max(angle,delta);
                    }
                    if (!physics.TryGetBodySpringOffset("Chest_L",out float c) ||
                        !physics.TryGetBodySpringOffset("Glute_L",out float g))
                        throw new Exception("Missing physical bone");
                    chest = Mathf.Max(chest,c*1000);
                    rear = Mathf.Max(rear,g*1000);
                    if (i>fps*2 && (angle>.25f || c>.0007f || g>.0005f)) settle = i*dt-2;
                }
                clone.transform.position += Vector3.right*5;
                physics.ReviewStep(dt);
                if (!physics.TryGetBodySpringOffset("Chest_L",out float jump) || jump>.0006f ||
                    peak.Any(v=>!float.IsFinite(v) || v<.05f) || settle>=.95f)
                    throw new Exception("Unstable motion at "+fps);
                // Observe the actual rear tip after a gust, then reverse the
                // gust. The long hold distinguishes stored bias from inertia.
                var tip = tips[3];
                Vector3 TipDirection() => clone.transform.InverseTransformDirection(tip.rotation*Vector3.up);
                Vector3 Hold(float wind,int seconds)
                {
                    physics.SetWind(Vector3.right*wind,0);
                    for(int j=0;j<seconds*fps;j++) physics.ReviewStep(dt);
                    return TipDirection();
                }
                var neutral = Hold(0,1);
                var gust = Hold(3.6f,3);
                var released = Hold(0,2);
                var retained = Hold(0,14);
                Hold(-3.6f,3);
                var reversed = Hold(0,16);
                clone.transform.position += Vector3.right*5;
                var cleared = Hold(0,1);
                float Angle(Vector3 v) => Vector3.Angle(neutral,v);
                File.AppendAllText(Review+"report.txt",
                    $"Sweep {fps}fps gust={Angle(gust):F2} hold2={Angle(released):F2} hold16={Angle(retained):F2} reverse16={Angle(reversed):F2} reset={Angle(cleared):F2}\n");
                if (!(Angle(gust)>Angle(released) && Angle(released)>Angle(retained) &&
                    Angle(retained)>.1f && Vector3.Dot(retained-neutral,reversed-neutral)<0 &&
                    Angle(cleared)<.1f)) throw new Exception("Unexpected hair memory at "+fps);
                File.AppendAllText(Review+"report.txt",
                    $"Replay {fps}fps tip deg crown={peak[0]:F2} fringe={peak[1]:F2} side={peak[2]:F2} back={peak[3]:F2} chest={chest:F2}mm rear={rear:F2}mm settle={settle:F3}s teleport={jump*1000:F2}mm\n");
            }
            finally { Object.DestroyImmediate(clone); }
        }
    }
    static Vector3[] calmHair;
    static readonly int[] windCounts = new int[3];
    static int[] bands;
    // Export posed triangles in the same rigid head frame for the optional
    // Blender nearest-surface check. Keep import scale out of the transform.
    static void ContactSample(string label)
    {
        if (!Environment.GetCommandLineArgs().Contains("-xingningContacts")) return;
        var head = actor.GetBoneTransform(HumanBodyBones.Head);
        var sample = new Mesh();
        Directory.CreateDirectory(Review+"contacts");
        try
        {
            using var stream = new BinaryWriter(File.Create(Review+"contacts/"+label+".bin"));
            foreach (var name in new[]{"BodyBase","Hair"})
            {
                var renderer = actor.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r=>r.name==name);
                renderer.BakeMesh(sample);
                var vertices = sample.vertices;
                var rotation = Quaternion.Inverse(head.rotation);
                var matrix = Matrix4x4.TRS(rotation*(renderer.transform.position-head.position),
                    rotation*renderer.transform.rotation,Vector3.one);
                for (int i=0;i<vertices.Length;i++) vertices[i]=matrix.MultiplyPoint3x4(vertices[i]);
                stream.Write(vertices.Length);
                stream.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(vertices.AsSpan()));
                if (name=="BodyBase" && label=="calm")
                {
                    var triangles = sample.triangles;
                    File.WriteAllBytes(Review+"contacts/skin.idx",
                        System.Runtime.InteropServices.MemoryMarshal.AsBytes(triangles.AsSpan()).ToArray());
                }
            }
        }
        finally { Object.DestroyImmediate(sample); }
    }
    static void WindReview(int frame)
    {
        var spring = actor.GetComponent<CharacterSpringBone>();
        Vector3 flow = frame<60 || frame>=390 ? Vector3.zero :
            frame<270 ? Vector3.right*3.6f : Vector3.left*3.6f;
        spring.SetWind(flow,flow==Vector3.zero ? 0 : 1);
        if (frame%3!=2) return;
        var head = actor.GetBoneTransform(HumanBodyBones.Head);
        var centre = head.position+head.up*.056f-head.forward*.06f;
        Capture($"frames/wind{frame/3:D4}",centre,.218f,166,head.rotation);
        Capture($"frames/windFront{frame/3:D4}",centre,.218f,0,head.rotation);
        if (frame==59) ContactSample("calm");
        if (frame>60 && frame%30==17) ContactSample($"wind{frame}");
        if (frame<59 || frame%6!=5) return;
        var hair = actor.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r=>r.name=="Hair");
        var sample = new Mesh();
        try
        {
            hair.BakeMesh(sample);
            var v = sample.vertices;
            if (frame==59)
            {
                File.WriteAllText(Review+"wind.csv","frame,upper_mm,middle_mm,ends_mm\n");
                calmHair = v;
                bands = new int[v.Length];
                Array.Clear(windCounts,0,3);
                Vector3 up = Quaternion.Inverse(hair.transform.rotation)*head.up;
                float bottom = v.Min(x=>Vector3.Dot(up,x));
                for (int i=0;i<v.Length;i++)
                {
                    float h = Vector3.Dot(up,v[i])-bottom;
                    bands[i] = h<.085f ? 2 : h<.17f ? 1 : h<.239f ? 0 : -1;
                    if (bands[i]>=0) windCounts[bands[i]]++;
                }
            }
            var sums = new float[3];
            for (int i=0;i<v.Length;i++)
                if (bands[i]>=0) sums[bands[i]] += Vector3.Distance(calmHair[i],v[i])*1000;
            for (int j=0;j<3;j++) sums[j]/=windCounts[j];
            File.AppendAllText(Review+"wind.csv",$"{frame},{sums[0]:F3},{sums[1]:F3},{sums[2]:F3}\n");
        }
        finally { Object.DestroyImmediate(sample); }
    }
    static void Tick()
    {
        try
        {
            if (!actor)
            {
                Time.captureFramerate = 60;
                actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab)).GetComponent<Animator>();
                actor.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                actor.GetComponent<XingningFace>().autoBlink = false;
                crown = actor.GetComponentsInChildren<Transform>().Single(t => t.name == "Hair_Crown_L_01");
                rest = crown.localRotation;
                camera = new GameObject("Review").AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.34f,.42f,.48f);
                camera.orthographic = true;
                camera.nearClipPlane = .01f;
                var sun = new GameObject("Key").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.transform.rotation = Quaternion.Euler(35, 145, 0);
                start = Time.frameCount;
                if (Movie) Directory.CreateDirectory(Review+"frames");
                if (Movie) File.WriteAllText(Review+"hairMotion.csv","state,frame,mean_mm,max_mm,percent_over_3mm,change_100ms_mm\n");
                if (Movie) File.WriteAllText(Review+"surface.csv","state,frame,peak_mm,vertices_over_2mm\n");
                if (Movie) File.WriteAllText(Review+"motion.txt",string.Empty);
                File.WriteAllText(Review+"report.txt", "Xingning Play Mode\n");
            }
            int elapsed = Time.frameCount - start;
            if (elapsed < frame) return;
            frame = elapsed+1;
            if (Environment.GetCommandLineArgs().Contains("-xingningHands"))
            {
                var poses = new[] { SharedHandPose.OpenPalm, SharedHandPose.Fist, SharedHandPose.MiddleFinger,
                    SharedHandPose.Victory, SharedHandPose.ThumbsUp, SharedHandPose.Point, SharedHandPose.Pinch,
                    SharedHandPose.PowerGrip, SharedHandPose.Relaxed, SharedHandPose.MiddleFinger };
                int n = elapsed/54;
                if (n==poses.Length && elapsed%54==3)
                    actor.GetComponent<XingningHands>().SetDigit(false,HandDigit.Index,new Vector3(5,5,5),10);
                if (n==poses.Length && elapsed%54==42)
                {
                    var wrist = actor.GetBoneTransform(HumanBodyBones.RightHand);
                    Transform End(string digit) => wrist.Find($"XN_Right_{digit}_0/XN_Right_{digit}_1/XN_Right_{digit}_2/XN_Right_{digit}_3");
                    if (End("Index").position.y<End("Ring").position.y+.035f || End("Middle").position.y<End("Ring").position.y+.035f)
                        throw new Exception("Independent index override failed");
                    Debug.Log("XN_DIGIT_OVERRIDE_OK");
                }
                if (n==poses.Length) return;
                if (n>poses.Length)
                {
                    Debug.Log("XN_HANDS_PASSED");
                    EditorApplication.Exit(0);
                    return;
                }
                var hands = actor.GetComponent<XingningHands>();
                if (elapsed%54==4)
                    foreach (bool left in new[]{false,true})
                        if (!(n==poses.Length-1 && left) && !hands.Play(poses[n],left)) throw new Exception("Hand pose rejected");
                if (elapsed%54==46)
                {
                    if (n==poses.Length-1)
                    {
                        Capture("singleMiddleFinger",actor.GetBoneTransform(HumanBodyBones.Chest).position+Vector3.up*.13f,.355f,0);
                        return;
                    }
                    foreach (string side in new[]{"Left","Right"})
                    {
                        var fingers = hands.GetComponentsInChildren<Transform>().Where(b=>b.name.StartsWith("XN_"+side+"_")).ToArray();
                        if (fingers.Length!=20) throw new Exception("Finger count "+fingers.Length);
                        if (poses[n]==SharedHandPose.OpenPalm)
                        {
                            float LengthMm(string digit)
                            {
                                Vector3 Joint(int i) => fingers.Single(b=>b.name.EndsWith(digit+"_"+i)).position;
                                return 1000f*Enumerable.Range(0,3).Sum(i=>Vector3.Distance(Joint(i),Joint(i+1)));
                            }
                            float pinky=LengthMm("Pinky"), ring=LengthMm("Ring"), ratio=pinky/ring;
                            Debug.Log($"XN_PINKY {side} pinky_mm={pinky:F2} ring_mm={ring:F2} ratio={ratio:F3}");
                            if (!(ratio>=.76f && ratio<=.82f)) throw new Exception(side+" pinky proportions");
                        }
                        var knuckle = fingers.Single(b=>b.name.EndsWith("Middle_0")).position;
                        if (poses[n]==SharedHandPose.MiddleFinger)
                        {
                            float tipHeight(string name) => fingers.Single(b=>b.name.EndsWith(name+"_3")).position.y;
                            foreach (string other in new[]{"Index","Ring","Pinky"})
                                if (tipHeight("Middle")-tipHeight(other)<.035f)
                                    throw new Exception(side+" middle finger did not extend past "+other);
                        }
                        if (poses[n]==SharedHandPose.Victory)
                        {
                            if (side=="Left") CheckGarmentRims("Victory");
                            var joint = actor.GetBoneTransform(side=="Left" ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                            var skinMesh = actor.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r=>r.name=="BodyBase");
                            Debug.Log($"XN_SKIN {skinMesh.sharedMaterial.shader.name} form={skinMesh.sharedMaterial.GetFloat("_SkinForm")}");
                            Vector3 Finger(string digit, int i) => fingers.Single(b=>b.name.EndsWith(digit+"_"+i)).position;
                            var folded = (Finger("Ring",2)+Finger("Pinky",2))*.5f;
                            Capture("fold"+side,folded,.062f,0);
                            Capture("foldSide"+side,folded,.062f,side=="Left" ? -100 : 100);
                            var shoulder = actor.GetBoneTransform(side=="Left" ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                            Capture("strap"+side,Vector3.Lerp(shoulder.position,actor.GetBoneTransform(HumanBodyBones.Chest).position,.44f),.135f,0);
                            ExportFold(skinMesh,fingers,side,folded);
                            var posesBind = skinMesh.sharedMesh.bindposes;
                            Quaternion BindRotation(Transform bone) => posesBind[Array.IndexOf(skinMesh.bones,bone)].inverse.rotation;
                            float change = Quaternion.Angle(joint.localRotation,Quaternion.Inverse(BindRotation(joint.parent))*BindRotation(joint));
                            Debug.Log($"XN_ELBOW {side} delta={change:F1}");
                            Capture("elbow"+side,joint.position,.134f,side=="Left" ? -35 : 35);
                            Vector3 Tip(string name) => fingers.Single(b=>b.name.EndsWith(name+"_3")).position;
                            var indexTip = Tip("Index");
                            var middleTip = Tip("Middle");
                            float gap = Vector3.Distance(indexTip,middleTip);
                            float clearance = Mathf.Min(indexTip.y,middleTip.y)-Mathf.Max(Tip("Ring").y,Tip("Pinky").y);
                            Debug.Log($"XN_VICTORY {side} gap={gap*1000:F1}mm clearance={clearance*1000:F1}mm");
                            if (gap<.043f || gap>.085f || clearance<.045f) throw new Exception(side+" V gesture collapsed");
                        }
                        Capture("digit"+side+poses[n],knuckle,.113f,0);
                        Capture("side"+side+poses[n],knuckle,.113f,side=="Left" ? -65 : 65);
                    }
                    Capture("arms"+poses[n],actor.GetBoneTransform(HumanBodyBones.Chest).position,.48f,0);
                }
                return;
            }
            int duration = Movie ? 120 : 48;
            int index = elapsed / duration;
            int t = elapsed % duration;
            if (index >= States.Length)
            {
                int f = elapsed - States.Length*duration;
                actor.speed = 0;
                const int hold = 78;
                if (f < hold*6)
                {
                    var expression = (XingningFace.Emotion)((f/hold)%5);
                    actor.GetComponent<XingningFace>().SetEmotion(expression);
                    if (f%hold==60)
                    {
                        float tilt = actor.GetComponent<XingningPose>().ExpressionRoll;
                        var gaze = actor.GetComponent<XingningFace>().GazeMillimetres;
                        // Capture looks along -Z, so screen right is -X.
                        var up = actor.GetBoneTransform(HumanBodyBones.Head).up;
                        float screenRoll = Mathf.Atan2(-up.x,up.y)*Mathf.Rad2Deg;
                        File.AppendAllText(Review+"report.txt",$"{expression} roll={tilt:F2} screen={screenRoll:F2} gaze_mm={gaze:F2}\n");
                        if (Mathf.Abs(tilt)>7.5f || (expression==XingningFace.Emotion.Normal && Mathf.Abs(tilt)>.1f)
                            || (expression==XingningFace.Emotion.Curious && (tilt> -6 || screenRoll>=0 || gaze.x>=0)))
                            throw new Exception("Unexpected expression tilt");
                        ContactSample("pose"+expression);
                    }
                    if (f==3*hold-4 || f==5*hold) actor.GetComponent<XingningFace>().BlinkOnce();
                    if (f==hold+31 && (Weight("Grin")<90 || Weight("Surprise")<95 || Weight("Blink")>1))
                        throw new Exception("Check excited eyes and grin");
                    if (f==hold+31 || f==4*hold+36)
                        Capture("expressionSide"+expression,actor.GetBoneTransform(HumanBodyBones.Head).position+Vector3.up*.05f,.17f,40);
                    if (Movie && f%2==0)
                    {
                        Capture($"frames/mood{f/2:D4}",actor.GetBoneTransform(HumanBodyBones.Head).position+Vector3.up*.058f,.185f,0);
                        Capture($"frames/gesture{f/2:D4}",Vector3.up*1.16f,.51f,0);
                    }
                    if (f==hold+68)
                    {
                        if (Weight("Blink")>1 || Weight("Grin")<90) throw new Exception("Unexpected change in held grin");
                        Capture("smileOpen", actor.GetBoneTransform(HumanBodyBones.Head).position+Vector3.up*.06f,.20f,0);
                    }
                    if (f%hold==37 && f<hold*5)
                        Capture("expression"+expression,actor.GetBoneTransform(HumanBodyBones.Head).position+Vector3.up*.06f,.225f,0);
                }
                var physics = actor.GetComponent<CharacterSpringBone>();
                physics.SetWind(f < 90 || f >= 180 ? Vector3.zero : Vector3.right*2, 0);
                if (f == 89) calm = crown.localRotation;
                if (f == 179) wind = crown.localRotation;
                const int sweepStart = hold*6;
                const int windStart = sweepStart+150;
                if (f>=sweepStart && f<windStart)
                {
                    var expressionDriver = actor.GetComponent<XingningFace>();
                    int step = (f-sweepStart)/30;
                    Vector2 requested = step switch {
                        0 => Vector2.left, 1 => Vector2.right, 2 => Vector2.up,
                        3 => Vector2.down, _ => Vector2.zero
                    };
                    if (step==4) expressionDriver.ResumeActionGaze();
                    else expressionDriver.SetGaze(requested);
                    if ((f-sweepStart)%30==26)
                    {
                        var gaze = expressionDriver.GazeMillimetres;
                        if (Vector2.Distance(gaze,Vector2.Scale(requested,new Vector2(4.4f,2.3f)))>.06f)
                            throw new Exception("Gaze did not reach target "+step);
                        File.AppendAllText(Review+"report.txt",$"Gaze {step} mm={gaze:F2}\n");
                        Capture("gaze"+step,actor.GetBoneTransform(HumanBodyBones.Head).position+Vector3.up*.06f,.132f,0);
                    }
                }
                if (Movie && f>=windStart && f<windStart+480)
                {
                    WindReview(f-windStart);
                    return;
                }
                if (f >= windStart)
                {
                    MeasureBody(12, "Stopped", true);
                    float response = Quaternion.Angle(calm,wind);
                    float recovery = Quaternion.Angle(calm,crown.localRotation);
                    File.AppendAllText(Review+"report.txt", $"Frozen pose crown wind={response:F3} recovery={recovery:F3} deg\n");
                    File.AppendAllText(Review+"report.txt", $"Talk opening peak={maxOpening:F3} rest={actor.GetComponent<XingningFace>().MouthOpening:F3}\n");
                    CheckShelter();
                    CheckDynamics();
                    EditorApplication.Exit(response > .1f && recovery < response && maxOpening > .55f &&
                        actor.GetComponent<XingningFace>().MouthOpening < .01f ? 0 : 1);
                }
                return;
            }
            var face = actor.GetComponent<XingningFace>();
            var state = States[index];
            if (t==72 && (index==0 || index==2 || index==6)) CheckGarmentRims(state);
            if (t>=12 && t<=45) MeasureBody(t,state);
            if (t == 0)
            {
                actor.Play(state, 0, 0);
                actor.SetFloat("Speed", index == 1 ? 2 : index == 2 ? 5 : 0);
                actor.SetBool("IsSitting", state == "Sit_Idle");
                actor.SetBool("IsTalking", state == "Talk");
                if (state=="Wave" || state=="Inspect") face.ResumeActionEmotion();
                else face.SetEmotion(state switch {
                    "Walk" => XingningFace.Emotion.Curious,
                    "Run" => XingningFace.Emotion.Serious,
                    _ => XingningFace.Emotion.Normal
                });
                actor.GetComponent<CharacterSpringBone>().SetWind(index == 8 ? Vector3.right*2 : Vector3.zero);
                peak = 0;
            }
            peak = Mathf.Max(peak, Quaternion.Angle(rest, crown.localRotation));
            var centre = actor.GetBoneTransform(HumanBodyBones.Head).position+Vector3.up*.06f;
            if (Movie && t % 3 == 2 && index < 10)
            {
                Vector3 P(HumanBodyBones b) => actor.transform.InverseTransformPoint(actor.GetBoneTransform(b).position);
                var head = P(HumanBodyBones.Head);
                var neck = P(HumanBodyBones.Neck);
                var line = $"{state} {t} {head:F4} {neck:F4} {P(HumanBodyBones.Hips):F4} {P(HumanBodyBones.LeftUpperArm):F4} {P(HumanBodyBones.LeftLowerArm):F4} {P(HumanBodyBones.LeftHand):F4} {P(HumanBodyBones.RightUpperArm):F4} {P(HumanBodyBones.RightLowerArm):F4} {P(HumanBodyBones.RightHand):F4} {actor.GetBoneTransform(HumanBodyBones.Head).eulerAngles:F3}";
                File.AppendAllText(Review+"motion.txt",line+"\n");
            }
            if (state == "Talk" && face.MouthOpening > maxOpening)
            {
                maxOpening = face.MouthOpening;
                if (maxOpening > .55f) Capture("talkOpen",centre,.225f,0);
            }
            if (Movie && t % 3 == 2 && index != 8 && index < 10)
            {
                int number = (index == 9 ? 8 : index)*40+t/3;
                if ((index <= 2 || index == 9) && t%6==2) MeasureHair(state,t);
                if (index <= 2 || index==9)
                {
                    var anchor = actor.GetBoneTransform(HumanBodyBones.Head);
                    int sample = index==9 ? 120+t/3 : number;
                    Capture($"frames/bob{sample:D4}",anchor.position+anchor.up*.06f-anchor.forward*.074f,.223f,135,anchor.rotation);
                }
                if (t%30==14 && (index<=2 || index==9 || index==4)) ContactSample($"{state}{t}");
                if (index <= 2) MeasureSurface(state,t);
                if (index <= 2) Capture($"frames/profile{number:D4}",Vector3.up*1.17f,.47f,-90);
                Capture($"frames/body{number:D4}", Vector3.up*.82f, .94f, 0);
                Capture($"frames/head{number:D4}", centre, .225f, 0);
            }
            if (t == 25)
            {
                var clip = actor.GetCurrentAnimatorClipInfo(0).First().clip;
                var expected = state == "Walk" || state == "Run" ? state : "Suiyue_" + state;
                if (clip.name != expected) throw new Exception("Unexpected clip " + clip.name);
                if (Mathf.Abs(Weight("Seated")-(index==6 ? 100 : 0))>1) throw new Exception("Seat corrective");
                var key = state switch { "Wave"=>"Grin", "Walk"=>"Question", "Run"=>"Focus", _=>"Blink" };
                float weight = Weight(key);
                float goal = key=="Blink" ? 0 : key=="Focus" ? 85 : key=="Grin" ? 91 : 86;
                if (Mathf.Abs(weight-goal)>2) throw new Exception("Unexpected weight " + key+" "+weight);
                File.AppendAllText(Review+"report.txt", $"{state} {clip.name} {key}={weight:F1} crown={peak:F3} head={actor.GetBoneTransform(HumanBodyBones.Head).position:F3}\n");
                Capture(state+index, Vector3.up*.82f, .94f, 0);
                if (index==6) Capture("seat",Vector3.up*.79f,.46f,115);
                if (index==2) Capture("shoulders",Vector3.up*1.06f,.38f,0);
                if (index==1 || index==2 || index==6)
                    Capture("rear"+index, Vector3.up*.82f, .94f, 145);
                Capture("face"+index, actor.GetBoneTransform(HumanBodyBones.Head).position+Vector3.up*.06f, .225f, index == 8 ? 90 : 0);
                if (index == 0 || index == 2 || index == 8)
                    foreach (int yaw in new[] { -90, -50, 50, 90, -145, 155, 180 })
                        Capture($"hair{index}_{yaw}", actor.GetBoneTransform(HumanBodyBones.Head).position+Vector3.up*.06f, .225f, yaw);
                if (index == 0 || index == 2)
                {
                    var hair = actor.GetComponentsInChildren<SkinnedMeshRenderer>().Single(s => s.name == "Hair");
                    var bones = hair.bones;
                    var bind = hair.sharedMesh.bindposes;
                    var anchor = actor.GetBoneTransform(HumanBodyBones.Head);
                    var root = anchor.localToWorldMatrix * bind[System.Array.IndexOf(bones,anchor)];
                    for (int j=0; j<bones.Length; ++j)
                    {
                        if (bones[j].parent != anchor || !bones[j].name.StartsWith("Hair_")) continue;
                        float error = Vector3.Distance(bones[j].position,(root*bind[j].inverse).GetColumn(3));
                        if (error > .0001f) throw new Exception("Hair root displaced " + bones[j].name);
                        File.AppendAllText(Review+"report.txt",bones[j].name+" root mm "+error*1000+System.Environment.NewLine);
                    }
                }
                if (index == 0) face.BlinkOnce();
            }
            if (index == 0 && t == 32)
            {
                if (Weight("Blink") < 99) throw new Exception("Blink did not close");
                File.AppendAllText(Review+"report.txt", $"Blink={Weight("Blink"):F1}\n");
                Capture("blink", actor.GetBoneTransform(HumanBodyBones.Head).position+Vector3.up*.06f,.225f,0);
            }
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }

    static void Capture(string name, Vector3 target, float size, float yaw, Quaternion? frameRotation = null)
    {
        var orientation = frameRotation ?? Quaternion.identity;
        camera.transform.position = target + orientation*Quaternion.Euler(0,yaw,0)*Vector3.forward*3;
        camera.transform.LookAt(target,orientation*Vector3.up);
        camera.orthographicSize = size;
        var rt = RenderTexture.GetTemporary(640,640,24);
        var old = RenderTexture.active;
        camera.targetTexture = rt;
        camera.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(640,640,TextureFormat.RGB24,false);
        tex.ReadPixels(new Rect(0,0,640,640),0,0);
        File.WriteAllBytes(Review+name+".png",tex.EncodeToPNG());
        Object.Destroy(tex);
        RenderTexture.active = old;
        camera.targetTexture = null;
        RenderTexture.ReleaseTemporary(rt);
    }
}

[CustomEditor(typeof(XingningHands))]
public sealed class XingningHandsInspector : Editor
{
    bool left;
    HandDigit digit = HandDigit.Index;
    Vector3 curl;
    float spread;
    static readonly string[] Digits = { "拇指", "食指", "中指", "无名指", "小指" };
    public override void OnInspectorGUI()
    {
        var hands = (XingningHands)target;
        if (!Application.isPlaying || !hands.gameObject.scene.IsValid())
        {
            EditorGUILayout.HelpBox("在播放模式选中场景里的苏星柠，可预览手势和逐指调节。",MessageType.Info);
            return;
        }
        left = GUILayout.Toolbar(left ? 1 : 0,new[]{"右手","左手"})==1;
        void Preview(string title,SharedHandPose pose)
        {
            if (GUILayout.Button(title)) hands.Play(pose,left,8);
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            Preview("伸掌",SharedHandPose.OpenPalm);
            Preview("握拳",SharedHandPose.Fist);
            Preview("竖中指",SharedHandPose.MiddleFinger);
            Preview("比耶",SharedHandPose.Victory);
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            Preview("点赞",SharedHandPose.ThumbsUp);
            Preview("指向",SharedHandPose.Point);
            Preview("捏取",SharedHandPose.Pinch);
            Preview("握持",SharedHandPose.PowerGrip);
        }
        digit = (HandDigit)EditorGUILayout.Popup("单指调整",(int)digit,Digits);
        EditorGUI.BeginChangeCheck();
        curl.x = EditorGUILayout.Slider("指根",curl.x,0,75);
        curl.y = EditorGUILayout.Slider("中节",curl.y,0,90);
        curl.z = EditorGUILayout.Slider("末节",curl.z,0,60);
        spread = EditorGUILayout.Slider("张开",spread,-22,22);
        if (EditorGUI.EndChangeCheck()) hands.SetDigit(left,digit,curl,spread);
        if (GUILayout.Button("恢复单指")) hands.SetDigit(left,digit,null);
        Preview("恢复整只手",SharedHandPose.Relaxed);
    }
}
