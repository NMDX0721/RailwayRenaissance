#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RailwayRenaissance.World.EditorTools
{
    /// <summary>
    /// Chapter 1, act III / chapter1_06_close: the tea van goes down to town.
    /// An isolated, undoable rehearsal. It neither places the shop in Wufeng village
    /// nor changes the corridor, the quest graph, build settings or a player's save.
    /// </summary>
    public static class WFClockShopChapter3Review
    {
        public const string Menu = "Railway/World/Wufeng Chapter Drafts/Clock Shop - Act III";
        public const string RootName = "WF_ClockShop_ActIII_Rehearsal";
        public const string PhotoPath = "Assets/Textures/World/Props/wf_clockshop_photo_2051.png";
        public const string EditorPhoto = "Assets/Editor/World/WFClockShop2051Preview.png";

        [MenuItem(Menu)]
        static void Open()
        {
            if (!CanBuild())
            {
                Debug.LogWarning("[ClockShop] 请先保存手头的工作，File → New Scene → Empty，在单独的新空场景里排演。");
                return;
            }
            GameObject room = Build();
            Selection.activeGameObject = room;
            if (SceneView.lastActiveSceneView)
                SceneView.lastActiveSceneView.LookAt(new Vector3(-.12f, 1.55f, 3.8f),
                    Quaternion.Euler(3, -9, 0), 2.25f, false, true);
            Debug.Log("[ClockShop] Game 视图按 Play，向右穿门到后院，G 切到饭后，返回柜台对着大钟下相框按 E。", room);
        }

        static bool CanBuild()
        {
            Scene scene = SceneManager.GetActiveScene();
            return !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
                   PrefabStageUtility.GetCurrentPrefabStage() == null && SceneManager.sceneCount == 1 &&
                   scene.IsValid() && scene.isLoaded && string.IsNullOrEmpty(scene.path) &&
                   !EditorSceneManager.IsPreviewScene(scene) && scene.rootCount == 0 && !scene.isDirty;
        }

        public static GameObject Build()
        {
            if (!CanBuild()) throw new InvalidOperationException("Clock shop requires File > New Scene > Empty, not a saved scene.");
            var root = new GameObject(RootName);
            try
            {
                var walk = root.AddComponent<WFClockShopChapter3Walk>();
                new Room(root.transform, walk).Build();
                Physics.SyncTransforms();
                CheckWalk(walk);
                if (walk.Photograph) CheckPhotoGate(walk);
                Undo.RegisterCreatedObjectUndo(root, "Rehearse clock shop");
                return root;
            }
            catch
            {
                Object.DestroyImmediate(root);
                throw;
            }
        }

        // Capsule sweeps at the actual controller radius. Layer 2 excludes the review body itself.
        public static void CheckWalk(WFClockShopChapter3Walk walk)
        {
            var stops = new[]
            {
                new Vector2(.72f, .38f), new Vector2(-.77f, 2.68f), new Vector2(.92f, 2.42f),
                new Vector2(1.93f, 3.64f), new Vector2(2.03f, 5.26f), new Vector2(1.55f, 5.48f)
            };
            float r = walk.Body.radius;
            int samples = 0;
            for (int i = 1; i < stops.Length; i++)
            {
                int count = Mathf.CeilToInt(Vector2.Distance(stops[i-1], stops[i]) / .06f);
                for (int j = 0; j <= count; ++j)
                {
                    var p = Vector2.Lerp(stops[i-1], stops[i], j / (float)count);
                    if (Physics.CheckCapsule(new Vector3(p.x, r + .025f, p.y),
                        new Vector3(p.x, walk.Body.height - r, p.y), r,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        throw new InvalidOperationException("Clock shop walk obstructed: " + p);
                    samples++;
                }
            }
            Vector3 eye = new Vector3(stops[1].x, 1.54f, stops[1].y);
            if ((walk.Frame.position - eye).magnitude >= 1.9f ||
                Physics.Linecast(eye, walk.Frame.position, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                throw new InvalidOperationException("Photo behind counter is not reachable.");
            Debug.Log($"WF_CLOCKSHOP_ROUTE_OK {samples} capsule positions; photo: " +
                (walk.Photograph ? walk.Photograph.name : "MISSING") + "; no story or save loaded.");
        }

        // Exercise the same E gate as the first-person controller; never invoke a narrative callback.
        static void CheckPhotoGate(WFClockShopChapter3Walk walk)
        {
            var view = walk.View.transform;
            Vector3 entry = view.position;
            Quaternion facing = view.rotation;
            try
            {
                view.position = new Vector3(-.77f, 1.54f, 2.68f);
                view.LookAt(walk.Frame);
                if (!walk.AtFrame || walk.TryInspect()) throw new InvalidOperationException("Invalid pre-dinner state.");
                walk.SetDemoReveal(true);
                if (!walk.TryInspect() || !walk.Inspecting) throw new InvalidOperationException("The photograph cannot open.");
                walk.ClosePhoto();
                view.Rotate(0, 180, 0, Space.World);
                if (walk.Inspecting || walk.TryInspect()) throw new InvalidOperationException("Inspection ignored facing.");
                view.position = entry;
                view.LookAt(walk.Frame);
                if (walk.TryInspect()) throw new InvalidOperationException("Inspection ignored distance.");
                Debug.Log("WF_CLOCKSHOP_PHOTO_OK: locked, inspect, close, facing, distance.");
            }
            finally
            {
                view.SetPositionAndRotation(entry, facing);
                walk.SetDemoReveal(false);
            }
        }

        sealed class Room
        {
            readonly Transform root;
            readonly WFClockShopChapter3Walk walk;
            readonly List<Transform> bobs = new();
            readonly Dictionary<string, Material> palette = new();
            readonly Shader lit;
            Material timber, oak, wall, shadow, ivory, black, iron, brass, green, glaze, amber, slate, redwood;
            public Room(Transform root, WFClockShopChapter3Walk walk)
            {
                this.root = root;
                this.walk = walk;
                lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (!lit) throw new InvalidOperationException("No review shader.");
            }

            public void Build()
            {
                // Empty scenes have no baked sky probe. Do not sample the default
                // (sometimes magenta in batch) cubemap for this enclosed room.
                // The builder is restricted to a new, single, unsaved empty scene.
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(.42f, .39f, .365f);
                RenderSettings.reflectionIntensity = 0f;
                var key = Node(root, "Last light through the street door").gameObject.AddComponent<Light>();
                key.type = LightType.Directional;
                key.transform.rotation = Quaternion.Euler(34, -18, 0);
                key.intensity = .48f;
                key.color = new Color(1f, .878f, .72f);
                key.shadows = LightShadows.None;
                timber = M("58392A"); oak = M("9C6642"); wall = M("E5CC9B");
                shadow = M("342322"); ivory = M("FFE5B3"); black = M("1B1B20");
                iron = M("435057", .39f); brass = M("D09B45", .56f, .07f);
                green = M("18604B", .10f, .16f); glaze = M("D9E1C6", .05f);
                amber = M("FFD483", .04f, 1.1f); slate = M("637481"); redwood = M("7D4131");
                // Reuse the game's grain and plaster, while keeping the room's warm palette.
                var grain = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Models/World/Textures/wf_wood_base.png");
                if (grain)
                    foreach (var board in new[] {timber, oak, redwood, M("956B50"), M("94674A"),
                             M("A67953"), M("8F644E"), M("9C7152")})
                    {
                        Color tint = board.color;
                        board.mainTexture = grain;
                        board.color = new Color(tint.r / .35f, tint.g / .22f, tint.b / .145f);
                    }
                var plaster = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Models/World/Textures/wf_plaster_base.png");
                if (plaster)
                {
                    wall.mainTexture = plaster;
                    wall.mainTextureScale = new Vector2(2, 1.5f);
                    wall.color = new Color(.99f, .97f, .85f);
                }
                walk.CaptionFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/Fonts/MiSans-Regular.ttf");
                walk.Photograph = AssetDatabase.LoadAssetAtPath<Texture2D>(PhotoPath);
                if (!walk.Photograph) walk.Photograph = AssetDatabase.LoadAssetAtPath<Texture2D>(EditorPhoto);
                if (!walk.Photograph) Debug.LogWarning("[ClockShop] Original 2051 photo missing. E cannot inspect an empty frame.");
                Shell();
                ClockWall();
                Counter();
                Bench();
                Yard();
                Rig();
                walk.Pendulums = bobs.ToArray();
            }

            Material M(string hex, float metal = 0, float glow = .09f)
            {
                if (palette.TryGetValue(hex, out var mat)) return mat;
                if (!ColorUtility.TryParseHtmlString("#" + hex, out Color tint))
                    throw new ArgumentException(hex);
                mat = new Material(lit) { name = "WF_ClockShop_" + hex };
                mat.color = tint;
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metal);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", .25f + metal * .46f);
                if (glow > .20f && mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", tint.linear * glow);
                }
                palette.Add(hex, mat);
                return mat;
            }

            static Transform Node(Transform parent, string name, float x = 0, float y = 0, float z = 0, float yaw = 0)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent, false);
                t.localPosition = new Vector3(x, y, z);
                if (yaw != 0) t.localRotation = Quaternion.Euler(0, yaw, 0);
                return t;
            }

            // All dimensions, including the cylinders, are full outer sizes in metres.
            static Transform Part(Transform parent, string name, Material mat, PrimitiveType type,
                float x, float y, float z, float w, float h, float d, bool solid = false)
            {
                var go = GameObject.CreatePrimitive(type);
                go.name = name;
                if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
                Transform t = go.transform;
                t.SetParent(parent, false);
                t.localPosition = new Vector3(x, y, z);
                t.localScale = new Vector3(w, type == PrimitiveType.Cylinder ? h * .5f : h, d);
                return t;
            }

            static Transform Box(Transform p, string name, Material mat, float x, float y, float z,
                float w, float h, float d, bool solid = false) =>
                Part(p, name, mat, PrimitiveType.Cube, x, y, z, w, h, d, solid);
            static Transform Round(Transform p, string name, Material mat, float x, float y, float z,
                float width, float height) => Part(p, name, mat, PrimitiveType.Cylinder, x, y, z, width, height, width);
            static Transform Oval(Transform p, string name, Material mat, float x, float y, float z,
                float w, float h, float d) => Part(p, name, mat, PrimitiveType.Sphere, x, y, z, w, h, d);
            static Transform Disc(Transform p, string name, Material mat, float x, float y, float z,
                float diameter, float depth)
            {
                var t = Round(p, name, mat, x, y, z, diameter, depth);
                t.localRotation = Quaternion.Euler(90, 0, 0);
                return t;
            }

            void Letter(Transform parent, string text, Color color, float x, float y, float z, float height)
            {
                if (!walk.CaptionFont) return;
                var t = Node(parent, text, x, y, z);
                var label = t.gameObject.AddComponent<TextMesh>();
                label.font = walk.CaptionFont;
                label.GetComponent<MeshRenderer>().sharedMaterial = walk.CaptionFont.material;
                label.text = text;
                label.color = color;
                label.anchor = TextAnchor.MiddleCenter;
                label.alignment = TextAlignment.Center;
                label.fontSize = 76;
                label.characterSize = height * 10f / label.fontSize;
            }

            static void Bulb(Transform p, string name, Color color, float x, float y, float z, float power, float range)
            {
                var source = Node(p, name, x, y, z).gameObject.AddComponent<Light>();
                source.type = LightType.Point;
                source.color = color;
                source.range = range;
                source.intensity = power;
                source.shadows = LightShadows.None;
            }

            void Shell()
            {
                var s = Node(root, "Town shop · tea van arrival pending");
                // A flush path: no steps or implicit teleports between the shop and the yard.
                Box(s, "Shop floor", shadow, 0,-.083f,2.1f,6.4f,.14f,4.85f,true);
                Material[] woods = { M("956B50"), M("94674A"), M("A67953"), M("8F644E"), M("9C7152") };
                for (int i = 0; i < 26; i++)
                    Box(s, "Worn boards", woods[i*3%5], -3.125f + i*.25f,-.007f,2.1f,.246f,.014f,4.85f);
                Box(s, "Ceiling", timber,0,3.45f,2.12f,6.5f,.16f,4.96f,true);
                Box(s, "Back wall", wall,-.90f,1.7f,4.56f,4.60f,3.4f,.14f,true);
                Box(s, "Yard reveal", wall,3.05f,1.7f,4.56f,.30f,3.4f,.14f,true);
                Box(s, "Yard lintel", wall,2.15f,2.90f,4.56f,1.5f,1,.14f,true);
                Box(s, "Rear skirting",timber,-.9f,.44f,4.44f,4.6f,.88f,.1f);
                Box(s, "Left wall",wall,-3.18f,1.7f,2.12f,.14f,3.4f,4.98f,true);
                Box(s, "Left skirting",timber,-3.08f,.41f,2.12f,.10f,.82f,4.98f);
                Box(s, "Window sill",timber,3.18f,.59f,2.12f,.14f,1.18f,4.98f,true);
                Box(s, "Above window",wall,3.18f,3.05f,2.12f,.14f,.70f,4.98f,true);
                Box(s, "Window · dusk",M("7088A3",0,.67f),3.18f,1.94f,2.12f,.08f,1.52f,4.98f,true);
                for(int i=0; i<9; ++i) Box(s,"Window slat",timber,3.09f,1.94f,-.14f+i*.56f,.10f,1.59f,.059f);
                for(int i=0; i<4; ++i) Box(s,"Window bar",timber,3.08f,1.19f+i*.49f,2.12f,.105f,.046f,4.95f);
                for(int i=0; i<5; ++i) Box(s,"Crossbeam",shadow,0,3.28f,-.12f+i*1.12f,6.36f,.20f,.18f);
                for(int i=0; i<3; ++i) Box(s,"Rafter",oak,-1.8f+i*1.8f,3.33f,2.14f,.09f,.09f,4.82f);
                foreach (float x in new[]{-3.03f,1.39f,2.90f}) Box(s,"Mortised upright",timber,x,1.6f,4.38f,.13f,3.2f,.18f,true);
                Box(s,"Dressed opening",timber,2.14f,2.4f,4.39f,1.72f,.15f,.24f,true);
                Box(s,"Door · open against jamb",oak,2.94f,1.17f,5.12f,.08f,2.34f,1.22f,true);
                for(int j=0;j<4;++j) Box(s,"Door panel",timber,2.88f,1.17f,4.70f+j*.28f,.04f,2.1f,.245f);
                Oval(s,"Old handle",brass,2.83f,1.0f,5.52f,.11f,.10f,.10f);
                // Half-shuttered street frontage; the outside is a sight line, not a second map.
                Box(s,"Front transom",timber,0,2.85f,-.24f,6.4f,1.1f,.18f,true);
                for(int j=0;j<10;++j)
                {
                    float x=-2.98f+.31f*j;
                    Box(s,"Shutter boards",woods[j%5],x,1.16f,-.25f,.304f,2.32f,.115f,true);
                    Box(s,"Iron shoes",iron,x,.22f,-.165f,.146f,.12f,.04f);
                }
                Box(s,"Wooden bar",shadow,-1.58f,1.1f,-.17f,3f,.16f,.06f);
                Box(s,"Street threshold",oak,1.55f,.23f,-.3f,3.2f,.46f,.12f,true);
                var dock = Node(s, "TownTeaVanDoor · no corridor coordinates", 1.27f,0,.04f,180);
                var lintel = Node(dock,"Inside sign",0,2.63f,.22f);
                Box(lintel,"Board",shadow,0,0,0,1.60f,.41f,.09f);
                Letter(lintel,"鐘 錶 修 理",new Color(.94f,.81f,.51f),0,0,-.05f,.24f);
                Box(s,"Dusk street",slate,0,-.11f,-1.80f,9f,.20f,3.20f);
                Box(s,"Across the street",M("7D8494"),0,1.48f,-3.32f,9f,3.1f,.24f);
                Box(s,"Eaves",iron,0,2.64f,-2.86f,9f,.14f,.9f);
                for(int i=0;i<8;++i) Box(s,"Neighbour's shutters",i%3==0 ? amber : iron,
                    -3.4f+i,1.30f,-3.17f,.76f,1.60f,.18f);
                Bulb(s,"Amber bounce",new Color(1,.83f,.62f),-.70f,2.48f,2.14f,1.88f,5.6f);
                Bulb(s,"Street blue",new Color(.54f,.72f,1),1.3f,2.36f,.13f,1.42f,4.1f);
            }

            void ClockWall()
            {
                var back=Node(root,"Clock wall",0,0,4.47f);
                // Leave a deliberate portrait-sized pocket directly behind the counter.
                Clock(back,-.77f,2.39f,.465f,0);
                for(int i=0; i<6; i++)
                {
                    float x = new[]{-2.67f,-2.03f,-1.53f,.01f,.54f,1.04f}[i];
                    Clock(back,x,2.78f-(i%2)*.12f,i==0?.236f:.192f,i+1);
                    if(i<4) Clock(back,x,1.91f+(i%3)*.045f,.17f+(i%2)*.032f,i+7);
                    if(i==0 || i==2) Clock(back,x,1.22f,.155f,i+13);
                }
                var side = Node(root,"Side collection",-3.09f,0,0,-90f);
                for(int i=0; i<5; ++i)
                {
                    Clock(side, .43f + i*.79f,2.55f,.272f,i+22);
                    Clock(side, .52f + i*.79f,1.64f,.20f,i+27);
                }
                var portrait=walk.Frame=Node(back,"Old frame · 2051",-.77f,1.53f,-.18f);
                Box(portrait,"Walnut frame",shadow,0,0,.052f,.440f,.516f,.104f);
                Box(portrait,"Worn gilt",brass,0,0,.005f,.383f,.459f,.016f);
                Box(portrait,"Ivory mat",ivory,0,0,-.006f,.368f,.444f,.012f);
                if(walk.Photograph)
                {
                    var image = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    image.name="wf_clockshop_photo_2051";
                    Object.DestroyImmediate(image.GetComponent<Collider>());
                    image.transform.SetParent(portrait,false);
                    image.transform.localPosition=new Vector3(0,0,-.014f);
                    image.transform.localScale=new Vector3(.32f,.32f*walk.Photograph.height/walk.Photograph.width,1);
                    var mat=M("FFFFFF",0,.05f);
                    mat.mainTexture = walk.Photograph;
                    image.GetComponent<MeshRenderer>().sharedMaterial=mat;
                }
            }

            void Clock(Transform parent, float x,float y,float radius,int index)
            {
                var clock=Node(parent,index==0?"Station clock":"Clock "+index,x,y,0);
                bool big=index==0;
                bool pendulum=!big && (index%4==1 || index%4==2) && y>1.5f;
                var rim=big?black:index%3==0?iron:index%3==1?redwood:oak;
                if (pendulum)
                {
                    Box(clock,"Wooden case",rim,0,-radius*.62f,-.071f,2.35f*radius,3.60f*radius,.14f);
                    Box(clock,"Pendulum recess",shadow,0,-1.66f*radius,-.146f,1.53f*radius,1.17f*radius,.035f);
                    Box(clock,"Crown",timber,0,1.22f*radius,-.1f,2.6f*radius,.055f,.23f);
                    var swing=Node(clock,"Pendulum pivot",0,-.77f*radius,-.177f);
                    Box(swing,"Staff",brass,0,-.52f*radius,0,.012f,1.04f*radius,.014f);
                    Disc(swing,"Bob",brass,0,-1.08f*radius,0,.53f*radius,.022f);
                    bobs.Add(swing);
                }
                float front=pendulum?-.17f:-.098f;
                Disc(clock,"Cast ring",rim,0,0,front*.5f,2.1f*radius,-front);
                Disc(clock,"Brass bezel",big?iron:brass,0,0,front-.008f,1.94f*radius,.019f);
                Disc(clock,"Dial",index%3==1?glaze:ivory,0,0,front-.018f,1.83f*radius,.017f);
                for(int j=0;j<(big?60:12);++j)
                {
                    float deg=j*(big?6f:30f), a=deg*Mathf.Deg2Rad;
                    float dx=Mathf.Sin(a)*radius,dy=Mathf.Cos(a)*radius;
                    if(big && j%5==0)
                        Letter(clock,(j==0?12:j/5).ToString(),new Color(.10f,.08f,.08f),dx*.64f,dy*.64f,front-.03f,.105f);
                    bool major=!big || j%5==0;
                    Box(clock,"Hour index",black,dx*.81f,dy*.81f,front-.029f,major?.014f:.006f,
                        (major?.135f:.055f)*radius,.005f).localRotation=Quaternion.Euler(0,0,-deg);
                }
                Transform Hand(string name,float angle,float length,float width,float z,Material material)
                {
                    var pivot=Node(clock,name,0,0,front-z);
                    Box(pivot,"Hand",material,0,length*.39f,0,width,length,.008f);
                    pivot.localRotation=Quaternion.Euler(0,0,-angle);
                    return pivot;
                }
                Hand("Hour",185f+index*8.7f,.60f*radius,big?.025f:.015f,.038f,black);
                Hand("Minute",62f+index*83f,.86f*radius,big?.016f:.008f,.048f,black);
                if (big) walk.SecondHand=Hand("Seconds",72,.94f*radius,.009f,.059f,M("AF402B"));
                Disc(clock,"Arbor",brass,0,0,front-.072f,radius*.15f,.019f);
            }

            void Counter()
            {
                var c=Node(root,"Walnut counter · pocket watches",-1.676f,0,3.49f);
                c.localScale = new Vector3(.82f, 1, 1);
                Box(c,"Walnut carcase",timber,0,.353f,0,2.82f,.706f,.83f,true);
                Box(c,"Foot rail",shadow,0,.078f,0,2.89f,.135f,.87f);
                Box(c,"Top board",oak,0,.717f,0,2.91f,.08f,.91f);
                for(int i=0; i<4; ++i)
                {
                    float x=-1.04f+i*.69f;
                    Box(c,"Recess",shadow,x,.42f,-.42f,.62f,.43f,.025f);
                    Box(c,"Drawer front",redwood,x,.42f,-.438f,.57f,.38f,.022f);
                    Box(c,"Handle",brass,x,.53f,-.468f,.135f,.025f,.04f);
                }
                Box(c,"Felt bed",green,0,.76f,0,2.72f,.024f,.77f);
                Material glass = M("BFDFE4",0,.01f);
                glass.SetFloat("_Surface",1);
                glass.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                glass.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                glass.SetFloat("_ZWrite",0);
                glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                glass.SetOverrideTag("RenderType","Transparent");
                glass.renderQueue=3000;
                var color=glass.color; color.a=.115f; glass.color=color;
                Box(c,"Glass top",glass,0,1.013f,0,2.78f,.012f,.78f,true);
                foreach(float z in new[]{-.388f,.388f})
                {
                    Box(c,"Glass pane",glass,0,.892f,z,2.74f,.245f,.008f);
                    Box(c,"Glazing bead",timber,0,1.01f,z,2.83f,.042f,.043f);
                    for(int i=0;i<4;++i) Box(c,"Upright",timber,-1.38f+.92f*i,.89f,z,.037f,.259f,.037f);
                }
                for(int i=0;i<=3;i++)
                    Box(c,"Case stile",oak,-1.38f+.92f*i,1.01f,0,.037f,.036f,.77f);
                for(int i=0; i<9; ++i)
                {
                    float x=-1.22f+.30f*i;
                    if (i%2==0) Box(c,"Leather strap",i%4==0?shadow:oak,x,.78f,.04f,.063f,.02f,.37f);
                    Round(c,"Watch shell",i%2==0?brass:iron,x,.795f,.04f,.125f,.04f);
                    Round(c,"Porcelain face",ivory,x,.818f,.04f,.10f,.009f);
                    Box(c,"Minute hand",black,x,.825f,.05f,.004f,.004f,.071f).localRotation=Quaternion.Euler(0,i*37f,0);
                    Box(c,"Folded paper tag",glaze,x,.781f,-.253f,.13f,.01f,.084f).localRotation=Quaternion.Euler(0,i%2==0?-6:7,0);
                }
                Box(c,"Paper note",ivory,.36f,.431f,-.499f,.95f,.176f,.007f);
                Letter(c,"收音機 · 小家電",new Color(.23f,.17f,.11f),.36f,.432f,-.507f,.101f);
                var rack=Node(root,"Radio repair shelf",.805f,1.013f,4.29f);
                rack.localScale = new Vector3(.66f, 1, .72f);
                Box(rack,"Shelf",timber,0,.823f,0,1.52f,.074f,.54f);
                for(int i=0;i<2;++i)
                {
                    float x=-.36f+i*.72f;
                    Box(rack,"Shelf bracket",oak,x,.698f,0,.082f,.23f,.115f).localRotation=Quaternion.Euler(-36,0,0);
                    Box(rack,"Valve radio",i==0?redwood:oak,x,1.064f,-.02f,.655f,.40f,.29f);
                    Box(rack,"Speaker",shadow,x-.113f,1.065f,-.173f,.35f,.328f,.02f);
                    for(int j=0;j<8;++j) Box(rack,"Speaker slats",oak,x-.113f, .93f+j*.038f,-.19f,.327f,.012f,.018f);
                    Box(rack,"Tuner",ivory,x+.171f,1.15f,-.177f,.18f,.086f,.024f);
                    for(int j=0;j<2;j++) Disc(rack,"Knob",iron,x+.106f+j*.129f,1,-.193f,.086f,.045f);
                }
            }

            void Bench()
            {
                // In clock_shop.png the green lamp sits just right of the framed photograph.
                var b=Node(root,"Repair bench · green shade",.424f,0,3.74f);
                b.localScale = new Vector3(.75f, 1, 1);
                Box(b,"Workbench",oak,0,.83f,0,2.24f,.106f,.82f,true);
                foreach(float x in new[]{-.92f,.92f})
                {
                    Box(b,"Cabinet",timber,x,.405f,0,.37f,.81f,.76f,true);
                    for(int j=0;j<4;++j)
                    {
                        Box(b,"Drawer",oak,x,.147f+j*.185f,-.391f,.32f,.158f,.028f);
                        Oval(b,"Pull",brass,x,.153f+j*.185f,-.42f,.052f,.039f,.033f);
                    }
                }
                Box(b,"White cloth",glaze,.05f,.89f,-.055f,.965f,.009f,.622f);
                Round(b,"Clock movement",brass,0,.91f,-.043f,.287f,.033f);
                Round(b,"Inside plate",timber,0,.933f,-.043f,.238f,.019f);
                for(int k=0;k<7;k++)
                {
                    var gear=Node(b,"Movement gear",k==0?0:k<4?-.33f:.38f,k==0?.955f:.905f,
                        k==0?-.043f:-.23f+(k%3)*.17f);
                    float r=k==0?.077f:k%2==0?.039f:.051f;
                    Round(gear,"Wheel",brass,0,0,0,r*2,.011f);
                    for(int j=0;j<12;++j)
                    {
                        float a=j*Mathf.PI/6;
                        Box(gear,"Tooth",brass,Mathf.Cos(a)*r,0,Mathf.Sin(a)*r,.014f,.012f,.012f)
                            .localRotation=Quaternion.Euler(0,-30f*j,0);
                    }
                    Round(gear,"Hub",iron,0,.01f,0,r*.43f,.018f);
                }
                Round(b,"Loupe",brass,-.52f,.937f,-.16f,.118f,.109f);
                Round(b,"Loupe glass",black,-.52f,.994f,-.16f,.087f,.01f);
                Disc(b,"Mechanical pedometer",iron,.71f,.989f,-.216f,.205f,.064f);
                Disc(b,"Pedometer dial",ivory,.71f,.989f,-.251f,.161f,.012f);
                Box(b,"Step count",shadow,.71f,1.016f,-.26f,.109f,.031f,.006f);
                Box(b,"Tool stand",timber,.82f,1.005f,.145f,.46f,.24f,.198f);
                for(int j=0;j<7;j++)
                {
                    var tool=Node(b,"Fine screwdriver",.64f+.06f*j,1.11f,.14f);
                    tool.localRotation=Quaternion.Euler(0,0,9-3*j);
                    Round(tool,"Shaft",iron,0,.056f,0,.014f,.147f);
                    Round(tool,"Handle",j%2==0?redwood:brass,0,.172f,0,.038f,.148f);
                }
                Round(b,"Lamp foot",brass,-.704f,.91f,.162f,.322f,.052f);
                Round(b,"Lamp stem",brass,-.704f,1.231f,.162f,.047f,.606f);
                Box(b,"Curved arm",brass,-.544f,1.513f,.116f,.36f,.037f,.049f).localRotation=Quaternion.Euler(0,14,-6);
                Oval(b,"Enamel shade",green,-.32f,1.465f,.023f,.526f,.228f,.343f);
                Oval(b,"Illuminated underside",amber,-.32f,1.406f,.023f,.501f,.103f,.308f);
                Oval(b,"Opal globe",amber,-.32f,1.375f,.013f,.196f,.121f,.130f);
                Bulb(b,"Task light",new Color(1,.76f,.43f),-.31f,1.28f,-.066f,.36f,1.48f);
                foreach (float x in new[] { .059f, .321f })
                foreach (float z in new[] { -.55f, -.814f })
                    Box(b,"Turned stool legs",timber,x,.247f,z,.046f,.494f,.046f);
                Box(b,"Bench stool",oak,.19f,.493f,-.682f,.37f,.054f,.36f,true);
                Round(b,"Seat cushion",green,.19f,.548f,-.682f,.478f,.054f);
            }

            void Yard()
            {
                var y=Node(root,"Dusk courtyard · three guests");
                Box(y,"Old paving",slate,0,-.105f,6.34f,6.4f,.18f,3.70f,true);
                for(int j=0;j<6;j++) for(int i=0;i<8;++i)
                    Box(y,"Stone slab",(i+3*j)%4==0?M("7D8581"):M("798086"),
                        -2.80f+i*.8f,-.009f,4.81f+j*.61f,.789f,.018f,.599f);
                Box(y,"Garden wall",M("B4A584"),0,.94f,8.12f,6.4f,1.88f,.156f,true);
                Box(y,"Wall cap",iron,0,1.93f,8.1f,6.46f,.15f,.27f);
                for(int i=0;i<27;i++) Box(y,"Tile",slate,-3.12f+i*.24f,2,8.1f,.192f,.055f,.33f);
                foreach(float x in new[]{-3.16f,3.16f})
                {
                    Box(y,"Side wall",slate,x,1,6.32f,.145f,2,3.64f,true);
                    Box(y,"Tile cap",iron,x,2.04f,6.32f,.24f,.11f,3.68f);
                }
                Box(y,"Eaves",timber,0,3.16f,5.12f,6.48f,.135f,1.2f);
                for(int i=0;i<10;++i) Box(y,"Eave rib",oak,-2.92f+i*.65f,3.06f,5.09f,.081f,.125f,1.35f);
                Round(y,"Light cord",iron,2.33f,2.71f,5.58f,.024f,.77f);
                Round(y,"Lamp socket",timber,2.33f,2.32f,5.58f,.111f,.16f);
                Oval(y,"Bulb",amber,2.33f,2.17f,5.58f,.175f,.218f,.175f);
                Bulb(y,"Dinner light",new Color(1,.76f,.47f),2.33f,2.05f,5.99f,1.16f,3.35f);
                Bulb(y,"Last blue light",new Color(.46f,.59f,1),1.82f,2.72f,7.04f,.68f,4.12f);
                Box(y,"Drying line",shadow,-1.4f,2.40f,7.57f,3.52f,.014f,.014f);
                Box(y,"Towel",glaze,-1.74f,2.05f,7.57f,.77f,.71f,.04f);
                Box(y,"Towel border",green,-1.74f,1.773f,7.54f,.774f,.045f,.012f);
                foreach(float x in new[]{-2f,-1.47f}) Box(y,"Clothespin",oak,x,2.40f,7.54f,.042f,.105f,.048f);
                Oval(y,"Pickle jar",redwood,.82f,.316f,7.55f,.572f,.631f,.57f);
                Round(y,"Clay neck",timber,.82f,.603f,7.55f,.306f,.13f);
                Round(y,"Jar cover",redwood,.82f,.69f,7.55f,.357f,.07f);
                var t=walk.Supper=Node(y,"Three place settings",1.93f,0,6.88f);
                Box(t,"Dining table",oak,0,.716f,0,1.22f,.09f,1.22f,true);
                foreach(float x in new[]{-.485f,.485f})
                foreach(float z in new[]{-.485f,.485f})
                    Box(t,"Table leg",timber,x,.337f,z,.091f,.674f,.091f,true);
                for(int i=0;i<3;++i)
                {
                    var g=Node(t,"Setting "+(i+1),i==0?-.09f:0,0,0,i==2?-90f:90f*i);
                    Round(g,"Inverted bowl",glaze,0,.775f,-.435f,.20f,.028f);
                    Oval(g,"Rice bowl",glaze,0,.786f,-.435f,.193f,.151f,.193f);
                    Round(g,"Foot",green,0,.863f,-.435f,.084f,.015f);
                    foreach(float x in new[]{.128f,.147f})
                        Box(g,"Chopstick",shadow,x,.773f,-.43f,.009f,.011f,.271f);
                    Box(g,"Bamboo seat",oak,0,.358f,-.91f,.386f,.075f,.361f,true);
                    for(int j=0;j<5;j++) Box(g,"Bamboo strip",M("CCA46B"),-.14f+.07f*j,.398f,-.91f,.062f,.023f,.346f);
                    foreach(float x in new[]{-.137f,.137f})
                    foreach(float z in new[]{-.79f,-1.03f})
                        Round(g,"Stool leg",oak,x,.17f,z,.049f,.338f);
                }
                Round(t,"Bamboo shoots and ham",iron,-.11f,.862f,-.06f,.319f,.197f);
                Round(t,"Broth",M("B35D2E"),-.11f,.964f,-.06f,.282f,.009f);
                for(int j=0;j<7;j++) Box(t,"Bamboo slice",ivory,-.11f+.08f*Mathf.Sin(j),.976f,-.06f+.08f*Mathf.Cos(j),
                    .048f,.02f,.067f).localRotation=Quaternion.Euler(0,37*j,0);
                Round(t,"Porcelain plate",glaze,.201f,.778f,.181f,.254f,.028f);
                for(int i=0;i<7;i++)
                    Oval(t,"Greens",i%2==0 ? M("81934A"):green,.2f+Mathf.Sin(i)*.05f,.808f,.18f+Mathf.Cos(i)*.042f,.088f,.05f,.082f);
                Oval(t,"Spring tea",redwood,-.202f,.866f,.417f,.215f,.20f,.217f);
                Round(t,"Teapot lid",timber,-.202f,.967f,.417f,.118f,.025f);
                Oval(t,"Finial",brass,-.202f,.996f,.417f,.041f,.046f,.041f);
                Round(t,"Spout",redwood,-.078f,.893f,.417f,.043f,.16f).localRotation=Quaternion.Euler(0,0,-48f);
                // Non-walkable silhouettes beyond the low stone wall, not georeferenced village assets.
                for(int i=0;i<8;i++)
                    Oval(y,"Distant ridge",i%2==0?M("405573",0,.62f):M("334657",0,.62f),
                        -10+i*3.1f,.3f,14+i%2*2,6.1f,5.0f+i%3*1.2f,4.6f);
            }

            void Rig()
            {
                var body=Node(root,"WalkRig",.72f,.016f,.38f);
                body.gameObject.layer=2;
                walk.Body=body.gameObject.AddComponent<CharacterController>();
                walk.Body.height=1.68f;
                walk.Body.center=Vector3.up*.84f;
                walk.Body.radius=.215f;
                walk.Body.skinWidth=.023f;
                walk.Body.stepOffset=.14f;
                walk.Body.minMoveDistance=0;
                var camera=Node(root,"Camera",.72f,1.556f,.38f);
                camera.localRotation=Quaternion.Euler(3f,-6f,0);
                walk.View=camera.gameObject.AddComponent<Camera>();
                walk.View.fieldOfView=61f;
                walk.View.nearClipPlane=.035f;
                walk.View.farClipPlane=45f;
                walk.View.clearFlags=CameraClearFlags.SolidColor;
                walk.View.backgroundColor=new Color(.32f,.36f,.56f);
                camera.gameObject.AddComponent<AudioListener>();
            }
        }
    }
}
#endif
