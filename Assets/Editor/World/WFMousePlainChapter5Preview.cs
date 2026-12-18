// Mainline 05 • 三厘米阳光平原. Disposable station-local blocking study.
// No runtime components, dialogue writes, quest registration, scene saves or imported assets.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RailwayRenaissance.World.EditorTools
{
    public static class WFMousePlainChapter5Preview
    {
        public const string RootName = "WF_EP05_SunnyPlain_DRAFT";
        public static Transform Root { get; private set; }
        const string Menu = "Railway/World/Wufeng Chapter Drafts/05 Sunny Plain/";
        const string East = "Station_Wufeng/Wufeng_Station_Building";
        // WufengStationBuilder: +X wall 2.57 ± .13; the WEST 36 cm mouse hole is not here.
        // station_area.py: plinth top .110, outside edge 2.800; east dispatch window at z=+4.40,
        // y=1.80 with 1 m glass, trim offset -.598 and depth .17, top 1.236. All lengths in metres.
        const float Z = 4.4f, Low = .110f, High = 1.236f, Lens = 42;
        static readonly Vector3 Stone = new Vector3(2.778f, Low, Z);
        static readonly Vector3 Sill = new Vector3(2.832f, High, Z);
        static readonly Vector3 Bell = new Vector3(2.405f, 1.902f, 3.263f);
        static readonly Vector3 Box = new Vector3(2.401f, 1.891f, 2.967f);
        static readonly string[] Names = { "00_Intact", "01_Damaged", "02_RepairA_High", "03_RepairB_Seal" };
        static readonly Transform[] States = new Transform[4];
        static readonly Dictionary<int, Material> Palette = new Dictionary<int, Material>();
        static readonly List<Mesh> Meshes = new List<Mesh>();
        static readonly Dictionary<string, float> Ranges = new Dictionary<string, float>();
        static Scene stage;
        static Transform views;
        static int current;
        static string activeView = "Macro";

        const int Ink = 0x31282a, Iron = 0x42494a, Bronze = 0xad603d, Gold = 0xd69749,
            Bone = 0xf2e4c0, Cedar = 0x844837, Dark = 0x583427, Pine = 0xe6b678,
            Red = 0xc43b32, Mint = 0x388579, Jade = 0x205952, Honey = 0xe0a23e,
            Slate = 0x857b6f, Sand = 0xb0a08a, Putty = 0xe2d1aa, Chalk = 0xfff3cf;
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Transform Node(Transform parent, string name, Vector3 p = default)
        {
            var t = new GameObject(name).transform;
            if (t.gameObject.scene != stage) SceneManager.MoveGameObjectToScene(t.gameObject, stage);
            if (parent) t.SetParent(parent, false);
            t.localPosition = p;
            return t;
        }

        static BoxCollider Zone(Transform parent, string name, Vector3 p, Vector3 size, bool trigger = false)
        {
            var c = Node(parent, name, p).gameObject.AddComponent<BoxCollider>();
            c.size = size;
            c.isTrigger = trigger;
            return c;
        }

        [MenuItem(Menu + "Open review")]
        public static void Create()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Sunny Plain is an Edit Mode review only.");
            if (Root) { Show(current); return; }
            Close();
            var previous = SceneManager.GetActiveScene();
            stage = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(stage);
                Root = Node(null, RootName, V(0, 80, 0)); // separate from any open corridor
                var house = Node(Node(Root, "Station_Wufeng"), "Wufeng_Station_Building");
                BuildStation(house);
                BuildClock(house);
                BuildReference(house);
                var variants = Node(house, "Variants");
                for (int i = 0; i < 4; i++)
                {
                    var part = States[i] = Node(variants, Names[i]);
                    BuildLane(part, i);
                    BuildBellState(part, i);
                }
                views = Node(Root, "Views");
                CameraMark("Human", V(4.57f, 1.65f, 3.67f), V(2.745f, 1.165f, 4.36f));
                CameraMark("Window", V(3.58f, 1.48f, 4.17f), V(2.799f, 1.382f, 4.4f));
                CameraMark("Mouse", V(3.028f, .20f, 4.358f), Stone + V(0, .015f, 0));
                CameraMark("Junction", V(1.28f, 1.944f, 3.05f), V(2.37f, 1.982f, 2.914f));
                CameraMark("Seam", Bell + V(-.160f, .048f, .237f), Bell + V(.013f, 0, .109f));
                EditorSceneManager.sceneClosing += OnClosing;
                EditorApplication.playModeStateChanged += OnPlay;
                AssemblyReloadEvents.beforeAssemblyReload += Close;
                Show(0);
            }
            catch { Close(); throw; }
            finally { if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous); }
        }

        static void OnPlay(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode) Close();
        }

        static void OnClosing(Scene scene, bool removing)
        {
            if (scene == stage) Release();
        }

        [MenuItem(Menu + "Close review")]
        public static void Close()
        {
            var own = stage;
            if (Root) Object.DestroyImmediate(Root.gameObject);
            Release();
            if (own.IsValid() && own.isLoaded && own.rootCount == 0 && SceneManager.sceneCount > 1)
                EditorSceneManager.CloseScene(own, true);
        }

        static void Release()
        {
            EditorSceneManager.sceneClosing -= OnClosing;
            EditorApplication.playModeStateChanged -= OnPlay;
            AssemblyReloadEvents.beforeAssemblyReload -= Close;
            foreach (var m in Meshes) if (m) Object.DestroyImmediate(m);
            foreach (var m in Palette.Values) if (m) Object.DestroyImmediate(m);
            Meshes.Clear();
            Palette.Clear();
            Ranges.Clear();
            Array.Clear(States, 0, States.Length);
            Root = views = null;
            stage = default;
            activeView = "Macro";
        }

        [MenuItem(Menu + "States/0 Intact")]
        static void Intact() => Show(0);
        [MenuItem(Menu + "States/1 Damaged")]
        static void Damaged() => Show(1);
        [MenuItem(Menu + "States/2 A - east window")]
        static void HighWindow() => Show(2);
        [MenuItem(Menu + "States/3 B - sealed seam")]
        static void Seal() => Show(3);
        public static void Show(int state)
        {
            if ((uint)state >= 4u) throw new ArgumentOutOfRangeException(nameof(state));
            if (!Root) { Create(); if (state == 0) return; }
            current = state;
            for (int i = 0; i < 4; i++) States[i].gameObject.SetActive(i == current);
            var p = current == 2 ? Sill : Stone;
            CameraMark("Macro", p + V(.232f, .154f, -.058f), p + V(0, .010f, 0));
            CameraMark("Street", p + V(.076f, .060f, -.020f), p + V(0, .008f, .015f));
            CameraMark("Door", Stone + V(.066f, .036f, .121f), Stone + V(-.018f, .007f, .158f));
            Frame(activeView);
        }
        static void CameraMark(string name, Vector3 eye, Vector3 at)
        {
            var mark = views.Find(name) ?? Node(views, name);
            mark.localPosition = eye;
            mark.localRotation = Quaternion.LookRotation(at - eye);
            Ranges[name] = Vector3.Distance(at, eye);
        }

        [MenuItem(Menu + "Views/Whole east face - human 1.65m")]
        static void HumanView() => Frame("Human");
        [MenuItem(Menu + "Views/Five mice - eye 20cm")]
        static void MouseView() => Frame("Mouse");
        [MenuItem(Menu + "Views/Village macro")]
        static void MacroView() => Frame("Macro");
        [MenuItem(Menu + "Views/Toothpick bridge")]
        static void StreetView() => Frame("Street");
        [MenuItem(Menu + "Views/Dispatch east window")]
        static void WindowView() => Frame("Window");
        [MenuItem(Menu + "Views/Clock and wire junction")]
        static void JunctionView() => Frame("Junction");
        [MenuItem(Menu + "Views/Bell seam")]
        static void SeamView() => Frame("Seam");
        [MenuItem(Menu + "Views/B - small door")]
        static void DoorView() => Frame("Door");
        public static void Frame(string name)
        {
            if (!Root) Create();
            if (!Ranges.TryGetValue(name, out var distance)) throw new ArgumentException("Unknown view", nameof(name));
            activeView = name;
            if (Application.isBatchMode || !SceneView.lastActiveSceneView) return;
            var t = views.Find(name);
            var view = SceneView.lastActiveSceneView;
            view.LookAtDirect(t.position + t.forward * distance, t.rotation, distance * Mathf.Tan(Lens * Mathf.Deg2Rad * .5f));
            view.Repaint();
        }

        static void BuildStation(Transform house)
        {
            // Only this local slice of the station is reproduced. Neither the FBX nor its collision
            // aperture is modified: the exterior east window is decorative, behind the strategy board.
            var shell = Node(house, "East_Wall_Section");
            var k = new Kit();
            k.Block(V(2.57f, 1.7f, 3.83f), V(.26f, 3.18f, 3.67f), 0xd6c6aa);
            k.Block(V(1.71f, .08f, 3.83f), V(1.46f, .16f, 3.67f), Dark);
            k.Block(V(2.615f, .055f, 3.83f), V(.37f, .11f, 3.67f), Sand);
            k.Block(V(3.91f, -.036f, 3.83f), V(2.26f, .072f, 3.67f), Slate);
            k.Block(V(2.73f, 1.03f, 3.83f), V(.1f, .09f, 3.67f), Sand);
            var rng = new System.Random(50720);
            int[] stones = { 0x968772, 0x897d70, 0xa49280, 0x777568, 0x9e9485 };
            for (int r = 0; r < 6; r++)
            {
                float z = 2f;
                while (z < 5.61f)
                {
                    float length = Mathf.Min(5.66f - z, .174f + (float)rng.NextDouble() * .194f);
                    float w = .034f + .013f * (float)rng.NextDouble();
                    k.Block(V(2.70f + w / 2, .185f + r * .145f, z + length / 2), V(w, .135f, length - .009f), stones[rng.Next(5)]);
                    z += length;
                }
            }
            for (int i = 0; i < 38; i++)
            {
                float z = Z - .20f + i * .0108f;
                float d = .0009f * (1 + i % 4);
                k.Block(V(2.7974f, Low + .00003f, z), V(.0019f, .00007f, d), i % 3 == 0 ? Slate : 0xc6b398);
            }
            for (int i = 0; i < 12; i++)
            {
                float z = 2.15f + i * .295f;
                k.Block(V(2.418f, .651f, z), V(.044f, .98f, .291f), i % 2 == 0 ? Cedar : 0x794935);
            }
            k.Block(V(2.40f, 1.157f, 3.83f), V(.08f, .056f, 3.67f), Dark);
            k.Block(V(2.38f, 1.68f, 4.6f), V(.06f, 1.18f, 1.88f), Dark);
            k.Block(V(2.34f, 1.68f, 4.6f), V(.024f, .98f, 1.68f), Jade);
            k.Block(V(2.712f, 1.8f, Z), V(.012f, 1, 1), 0x526974);
            for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                var p = V(2.722f, 1.8f + j / 3f, Z + i / 3f);
                k.Block(p, V(.005f, .30f, .30f), j < 0 ? 0x6b8487 : j == 0 ? 0x82989a : 0xa5b7b2);
                k.Block(p + V(.003f, .12f, .01f), V(.003f, .014f, .28f), 0xc1cfc3);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                k.Block(V(2.752f, 1.8f, Z + s * .532f), V(.104f, 1.128f, .064f), Cedar);
                k.Block(V(2.752f, 1.8f + s * .532f, Z), V(.104f, .064f, 1), Cedar);
                k.Block(V(2.73f, 1.8f + s / 6f, Z), V(.028f, .018f, 1), Dark);
                k.Block(V(2.73f, 1.8f, Z + s / 6f), V(.028f, 1, .018f), Dark);
                k.Block(V(2.790f, 1.251f, Z + s * .34f), V(.041f, .018f, .065f), Bronze);
            }
            k.Block(V(2.775f, 1.202f, Z), V(.17f, .068f, 1.22f), 0xb9aa90);
            k.Block(V(2.762f, 2.406f, Z), V(.14f, .084f, 1.26f), Dark);
            k.Block(V(2.857f, High - .010f, Z), V(.007f, .009f, 1.21f), Sand);
            k.Finish(shell, "Granite_Timber_3x3Sash");
            Zone(shell, "Wall_East", V(2.57f, 1.76f, 3.83f), V(.26f, 3.20f, 3.67f));
            Zone(shell, "StoneCourse", V(2.723f, .545f, 3.83f), V(.046f, .87f, 3.67f));
            Zone(shell, "Plinth", V(2.615f, .055f, 3.83f), V(.37f, .11f, 3.67f));
            Zone(shell, "EastSill", V(2.775f, 1.202f, Z), V(.17f, .068f, 1.22f));
            Zone(shell, "Window_NoThroughRoute", V(2.752f, 1.8f, Z), V(.104f, 1.128f, 1.128f));
            Zone(shell, "Yard", V(3.91f, -.036f, 3.83f), V(2.26f, .072f, 3.67f));
            Zone(shell, "DispatchFloor", V(1.71f, .08f, 3.83f), V(1.46f, .16f, 3.67f));
            Node(house, "EastStone_0110", Stone);
            Node(house, "DispatchWindow_1236", Sill);
            LightAt(shell, "Morning light", V(3.71f, 1.88f, 4.12f), 2.8f, .38f, 0xffe4b9);
            LightAt(shell, "Sky fill", V(3.38f, .53f, 4.88f), 1.8f, .20f, 0xd8edff);
        }

        static void LightAt(Transform parent, string name, Vector3 pos, float range, float power, int tint)
        {
            var light = Node(parent, name, pos).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = ColorOf(tint);
            light.range = range;
            light.intensity = power;
            light.shadows = LightShadows.None;
        }

        static void BuildClock(Transform house)
        {
            var panel = Node(house, "Dispatch_Clock");
            var k = new Kit();
            Vector3 c = V(2.346f, 2.008f, 2.645f), n = Vector3.left;
            k.Block(c + V(.043f, -.073f, 0), V(.075f, .565f, .421f), Dark);
            k.Block(c + V(.022f, -.310f, 0), V(.115f, .046f, .460f), Cedar);
            k.Tube(c, c + n * .032f, .222f, Iron, 48);
            k.Tube(c + n * .032f, c + n * .038f, .20f, Bone, 48);
            k.Ring(c + n * .039f, n, .217f, .199f, .008f, Gold, 48);
            for (int i = 0; i < 60; i++)
            {
                float angle = i * Mathf.PI / 30;
                var radial = V(0, Mathf.Cos(angle), Mathf.Sin(angle));
                var basePoint = c + n * .043f;
                k.Stick(basePoint + radial * .184f, basePoint + radial * (i % 5 == 0 ? .156f : .173f),
                    .005f, i % 5 == 0 ? .011f : .004f, Ink);
            }
            // 08:34 • ringing line incident. This isn't the platform clock.
            for (int h = 0; h < 2; h++)
            {
                float a = (h == 0 ? 34 : (8 + 34 / 60f) * 5) * Mathf.PI / 30;
                var r = V(0, Mathf.Cos(a), -Mathf.Sin(a));
                var pivot = c + n * (.049f + h * .01f);
                k.Stick(pivot - r * .025f, pivot + r * (h == 0 ? .15f : .109f), .007f, h == 0 ? .012f : .020f, Ink);
            }
            k.Tube(c + n * .04f, c + n * .067f, .017f, Bronze);
            k.Block(c + V(-.011f, .275f, 0), V(.139f, .046f, .207f), Jade);
            k.Block(c + V(-.012f, .251f, 0), V(.114f, .010f, .159f), Chalk);
            LightAt(panel, "Clock lamp", c + V(-.362f, .28f, .295f), 1.65f, .35f, 0xffda9e);
            k.Block(Box, V(.072f, .181f, .159f), Iron);
            k.Block(Box + n * .042f, V(.012f, .156f, .139f), Jade);
            for (int i = -1; i <= 1; i += 2)
            for (int j = -1; j <= 1; j += 2)
            {
                var bolt = Box + V(-.046f, i * .062f, j * .052f);
                k.Tube(bolt, bolt + n * .009f, .006f, Gold);
                k.Block(bolt + n * .0095f, V(.001f, .002f, .008f), Ink);
            }
            for (int i = -1; i <= 1; i += 2)
            {
                var run = Box + V(0, .017f * i, .076f);
                k.Tube(run, run + V(0, 0, .135f), .0065f, i > 0 ? Bronze : Ink);
                k.Tube(run + V(0, 0, .08f), run + V(0, 0, .1f), .009f, Gold);
                k.Tube(Box + V(0, .088f, i * .022f), Box + V(0, .152f, i * .022f), .0065f, Ink);
                k.Tube(Box + V(0, .152f, i * .022f), Box + V(.04f, .168f, i * .022f), .0065f, Ink);
            }
            // Drop lead and a desk lip make Xiaosui's approach readable; not a new climbing mechanic.
            var a0 = Box + V(.004f, -.083f, 0);
            var a1 = Box + V(-.038f, -.416f, .035f);
            var a2 = V(2.017f, .866f, 3.03f);
            k.Tube(a0, a1, .007f, Ink);
            k.Tube(a1, a2, .007f, Ink);
            k.Block(V(1.9f, .842f, 3.038f), V(.336f, .046f, .354f), Cedar);
            for (int i = -1; i <= 1; i += 2)
            for (int j = -1; j <= 1; j += 2)
                k.Block(V(1.90f + .131f*i, .49f, 3.038f+.139f*j), V(.032f, .66f, .032f), Dark);
            k.Block(Bell, V(.054f, .273f, .193f), Iron);
            k.Block(Bell + n * .032f, V(.016f, .25f, .181f), 0x536464);
            k.Block(Bell + V(-.043f, -.058f, 0), V(.015f, .061f, .141f), Ink);
            var bowl = Bell + V(-.04f, .049f, 0);
            k.Tube(bowl, bowl + n * .019f, .082f, Bronze, 36);
            k.Tube(bowl + n * .019f, bowl + n * .039f, .076f, Gold, 36);
            k.Tube(bowl + n * .039f, bowl + n * .049f, .056f, Bronze, 36);
            k.Tube(bowl + n * .049f, bowl + n * .061f, .013f, Ink);
            k.Stick(Bell + V(-.057f, -.113f, -.033f), Bell + V(-.068f, -.051f, .014f), .012f, .009f, Gold);
            k.Tube(Bell + V(-.059f, -.048f, .017f), Bell + V(-.079f, -.048f, .017f), .011f, Bronze);
            k.Finish(panel, "Dial_Bell_Junction_Lead");
            Zone(panel, "ClockBoxSolid", Box, V(.095f, .18f, .16f));
            Zone(panel, "BellHousing", Bell + n*.036f, V(.126f, .272f, .193f));
            Zone(panel, "Inspect_Junction_20cm", Box + V(-.102f, 0, 0), V(.094f,.155f,.154f), true);
            Zone(panel, "Inspect_Bell_Human", Bell + V(-.32f, -.103f, 0), V(.41f,.43f,.278f), true);
        }
        static void BuildReference(Transform house)
        {
            // Five-mouse eye height is .20 m (CorridorFreeWalkPreview). The residents are *smaller*.
            var measure = Node(house, "Scale_200mm_NotAnEntrance", V(2.877f, 0, Z - .264f));
            var k = new Kit();
            k.Block(V(0,.1f,0), V(.004f,.2f,.020f), Bone);
            for (int i = 0; i < 20; i++)
            {
                k.Block(V(.0025f,.005f + i * .01f,-.006f), V(.001f,.010f,.008f), i % 2 == 0 ? Red : Chalk);
                k.Block(V(.0025f,.009f + i * .01f,.005f), V(.001f,.0009f,i%5==4?.010f:.004f), Ink);
            }
            k.Block(V(0,.002f,0), V(.033f,.004f,.043f), Iron);
            k.Finish(measure,"CentimetreStaff");
        }

        static void BuildBellState(Transform part, int state)
        {
            bool sealedSeam = state == 3;
            var seam = Node(part, sealedSeam ? "SealedBellSeam" : "OpenBellSeam", Bell + V(.019f, 0, .109f));
            var k = new Kit();
            k.Block(V(.013f, 0, 0), V(.005f, .119f, .021f), Ink);
            k.Tube(V(.008f,0,-.010f), V(.008f,0,.002f), .009f, Bronze);
            k.Tube(V(.008f,0,.002f), V(.008f,0,.003f), .007f, Ink);
            if (sealedSeam)
            {
                k.Block(V(.005f,0,0), V(.019f,.128f,.027f), Putty);
                for (int i = -1; i <= 1; i++)
                    k.Block(V(-.005f,.034f*i,.002f), V(.002f,.030f,.028f), i == 0 ? Mint : Red,
                        Quaternion.Euler(i*11, 0, 0));
                Zone(seam, "PuttyStop", V(.003f,0,0), V(.024f,.128f,.03f));
            }
            else Zone(seam, "Inspect_RearSlit", V(0,0,.008f), V(.035f,.089f,.035f), true);
            k.Finish(seam, sealedSeam ? "PuttyAndCandyStrips" : "OpenSlot");
            var plate = Node(part, state == 1 ? "ArmatureShimMissing" : "ArmatureShimInstalled", Bell + V(-.056f, -.078f, .038f));
            if (state != 1)
            {
                k.Block(Vector3.zero, V(.007f,.030f,.034f), 0xb4c3c0);
                k.Block(V(-.004f,0,0), V(.002f,.004f,.022f), Iron);
                k.Finish(plate, "IronShim_NotCopperTable");
            }
        }

        static void BuildLane(Transform part, int state)
        {
            bool broken = state == 1, high = state == 2, seal = state == 3;
            var lane = Node(part, "Lane", high ? Sill : Stone);
            var k = new Kit();
            // Slivers of old slate, the two lanes and the split across the middle.
            k.Block(V(0,.0001f,0), V(.042f,.0002f,.29f), high ? 0xbda987 : 0x766859);
            for (int i = 0; i < 14; i++)
            {
                float z = (i-6.5f)*.019f + (i<7?-.008f:.008f);
                k.Block(V(0, .00052f, z), V(.040f,.00072f,.0187f), i%3==0?0xaf9570:0xc7ae87);
                k.Block(V(0, .00095f, z), V(.0105f,.00017f,.0183f), i%2==0?0xe3cd9c:0xdec395);
            }
            k.Block(V(0,.00032f,0),V(.040f,.00027f,.0159f),Ink);
            k.Finish(lane,"FlagstonesAndFissure");
            for (int s = -1; s <= 1; s+=2)
                Zone(lane,s<0?"SouthFooting":"NorthFooting",V(0,.0005f,.07475f*s),V(.04f,.001f,.1335f));
            var homes = Node(lane, "MatchstickRows");
            int[] foils = { Red, Mint, Honey, Jade, 0xcc523b, 0x588365 };
            int serial = 0;
            for (int side = -1; side <= 1; side+=2)
            for (int s = -1; s <= 1; s+=2)
            for (int row = 0; row < 4; row++)
            {
                // Set the eastern row back at the bridgehead. Its first roof must not
                // hide the breakfast washer from the low mouse or macro eyeline.
                float z = side > 0 && s > 0 ? .044f + .028f * row : s * (.028f + .031f * row);
                Vector3 pos = V(.0128f*side, .00088f, z);
                float height = .014f + (serial * 5 % 7) * .0011f;
                var roof = foils[(serial + row + (high?1:0)) % foils.Length];
                var hut = Node(homes, "Hut_" + serial.ToString("00"), pos);
                if (broken) Ruin(k, serial, roof);
                else Cottage(k, height, roof, side, serial, state);
                k.Finish(hut, broken ? "BrokenFrame" : "FoilAndMatches");
                serial++;
            }
            if (!broken)
            {
                k.Tube(V(0,.0022f,-.016f),V(0,.0022f,.016f),.00135f,Pine);
                for (int s = -1; s<=1; s+=2)
                {
                    k.Tube(V(0,.0022f,s*.010f),V(0,.0022f,s*.012f),.00156f,state==0?Dark:Red);
                    if (state >= 2) k.Tube(V(.0025f*s,.002f,-.014f),V(.0025f*s,.002f,.014f),.00098f,Pine);
                }
                Zone(lane, "ToothpickCrossing", V(0,.0019f,0),V(state==0?.0027f:.007f,.0032f,.030f));
            }
            else
            {
                k.Tube(V(-.003f,.0018f,-.002f),V(-.007f,.0023f,-.016f),.00135f,Pine);
                k.Tube(V(.005f,.0018f,.003f),V(.002f,.0024f,.016f),.00135f,Pine);
                Zone(lane,"Inspect_BrokenToothpick",V(0,.006f,0),V(.019f,.012f,.022f),true);
            }
            k.Finish(lane, broken ? "TwoBrokenHalves" : "Toothpick");
            // The lost inventory washer, the iron bell shim and the filed replacement are different.
            if (!broken)
            {
                var table = Node(lane, state==0 ? "CopperWasher" : "FiledScrapWasher", V(0,.0017f,.0235f));
                float outer = state==0?.0055f:.0066f;
                k.Ring(Vector3.zero,Vector3.up,outer,.0021f,.0012f,state==0?Bronze:Gold,28);
                if (state >= 2)
                for (int i=-1; i<=1; i++)
                    k.Block(V(.0046f,.00067f,i*.00085f),V(.0032f,.0002f,.00030f),Dark,Quaternion.Euler(0,18,0));
                for(int i=0; i<5; i++)
                    Seed(k, V(-.0032f*Mathf.Cos(i*1.25f),.00116f,.0038f*Mathf.Sin(i*1.25f)),65*i);
                k.Finish(table, "SeedBreakfast");
            }
            else
            {
                for(int i=0;i<12;i++)
                    Seed(k,V(.0045f*Mathf.Sin(i*4),.0015f,.013f+i*.0033f),39*i);
                k.Finish(lane,"ScatteredBreakfast");
            }
            if (seal) SmallDoor(lane);
            if (high)
            {
                Node(lane,"Sun_0800_to_1200_StoryTarget");
                LightAt(lane,"Warm east shaft", V(.16f,.205f,0), .58f, .105f, 0xffdc95);
            }
            // Deliberately single, non-solid inspection volumes. No 20 cm avatar collision per match.
            Zone(lane,"Inspect_Street_Micro", V(0,.016f,0), V(.042f,.032f,.290f), true);
            Zone(lane,"Inspect_FromOutside_Human", V(.239f,.093f,0), V(.42f,.39f,.46f),true);
        }

        static void Seed(Kit k, Vector3 p, int twist)
        {
            k.Block(p, V(.0017f,.00078f,.00082f), Bone, Quaternion.Euler(0,twist,0));
        }

        static void Cottage(Kit k,float h,int color,int side,int i,int state)
        {
            var face = -.0056f*side;
            k.Block(V(0,h*.47f,0), V(.010f,h*.94f,.021f),i%2==0?0xe2bd86:0xd2a273);
            k.Block(V(face,.0056f,-.0041f),V(.001f,.0112f,.0056f),Dark);
            k.Block(V(face,h*.61f,.0055f),V(.0011f,.005f,.0047f),i%3==0?Ink:Honey);
            k.Block(V(face*1.11f,h*.61f,.0055f),V(.0004f,.0056f,.00054f),Cedar);
            k.Block(V(face*1.11f,h*.61f,.0055f),V(.0004f,.00055f,.0052f),Cedar);
            for (int s=-1; s<=1; s+=2)
            {
                k.Block(V(face,h*.5f,.010f*s),V(.0016f,h,.0016f),Cedar);
                k.Block(V(0,h*.5f,.010f*s),V(.010f,h,.0013f),Pine);
                // Folded candy wrappers, a turned-under edge and a contrasting stripe at each gable.
                var rot = Quaternion.Euler(0,0,-s*35);
                var p = V(.0035f*s,h+.0017f,0);
                k.Block(p,V(.00867f,.00079f,.026f),color,rot);
                k.Block(p+V(0,.00054f,.0085f*s),V(.00867f,.00026f,.00146f),Bone,rot);
                if (state>=2) k.Block(V(.0068f*s,h-.0013f,0),V(.0005f,.00183f,.026f),color);
            }
            k.Block(V(0,h+.00418f,0),V(.0013f,.00124f,.027f),Gold);
            k.Block(V(face,h-.0012f,0),V(.0012f,.0013f,.022f),Dark);
            if (i%3==1)
            {
                k.Block(V(.003f,h+.0038f,-.006f),V(.0026f,.0067f,.0033f),Cedar);
                k.Block(V(.003f,h+.007f,-.006f),V(.0031f,.001f,.0039f),Dark);
            }
            if (i%4==0)
                k.Stick(V(face, .0008f, .0012f),V(face,h-.001f,.0094f),.00072f,.00072f,Cedar);
        }

        static void Ruin(Kit k,int i,int color)
        {
            for (int j=0;j<5;j++)
            {
                var angle = Quaternion.Euler(0, (i*39+j*78)%122-60, j%2*5);
                var p = V(.003f*Mathf.Sin(j+i), .0012f+.00061f*j, .004f*Mathf.Cos(i*j));
                k.Block(p,V(.00137f,.0014f,.0165f),j%3==0?Cedar:Pine,angle);
            }
            var foil = Quaternion.Euler(8, (i*17)%37-18, i%2==0?-11:17);
            k.Block(V(0,.0044f,0),V(.012f,.0008f,.018f),color,foil);
            k.Block(V(0,.0044f,0)+foil*V(0,.00051f,.0055f),V(.012f,.0003f,.0018f),Bone,foil);
        }

        static void SmallDoor(Transform lane)
        {
            var k = new Kit();
            // New entrance in the decorative stone course only. Not a player-sized passage.
            var door = Node(lane, "SeparateDoor",V(-.030f,.0001f,.158f));
            k.Block(V(0,.0085f,0),V(.003f,.017f,.016f),Ink);
            k.Block(V(.001f,.019f,0),V(.006f,.003f,.022f),Cedar);
            for (int s=-1; s<=1; s+=2)
                k.Block(V(.001f,.009f,.009f*s),V(.005f,.018f,.002f),Pine);
            k.Block(V(.0081f,.0082f,-.006f),V(.0012f,.016f,.013f),Jade,Quaternion.Euler(0,71,0));
            k.Block(V(.011f,.009f,-.0038f),V(.002f,.0018f,.0018f),Gold);
            k.Block(V(.010f,.00055f,0),V(.017f,.001f,.017f),Pine);
            k.Finish(door,"OpenGreenLeaf");
            Zone(door,"Inspect_DoorOnly",V(.010f,.011f,0),V(.020f,.022f,.022f),true);
            for (int s=-1; s<=1; s+=2)
            {
                for (int i=0;i<24;i++)
                    k.Block(V(s*.0207f,.00035f,-.14f+i*.0121f),V(.00118f,.00057f,.01195f),i%3==0?Bone:Chalk,
                        Quaternion.Euler(0,Mathf.Sin(i*4)*1.55f,0));
                k.Block(V(0,.0004f,.145f*s),V(.042f,.00057f,.0016f),Chalk);
            }
            k.Finish(lane,"Chalk_NoStep");
        }

        [MenuItem(Menu + "Check all four states")]
        public static void Validate()
        {
            if (!Root) Create();
            int prior = current;
            try
            {
                var house = Root.Find(East);
                Require(house && house.Find("East_Wall_Section/Wall_East"), "Wrong station face.");
                Require(Mathf.Abs(views.Find("Mouse").localPosition.y - .2f) < .0001f, "Mouse eye height");
                for (int i=0; i<4; i++)
                {
                    Show(i);
                    var state = States[i];
                    for (int j=0;j<4;j++) Require(States[j].gameObject.activeInHierarchy == (j==i),"Variant overlap");
                    var lane = state.Find("Lane");
                    var target = house.Find(i==2?"DispatchWindow_1236":"EastStone_0110");
                    Require(lane && (lane.position - target.position).sqrMagnitude < 1e-9f, "Floating lane");
                    Require(lane.Find("MatchstickRows").childCount == 16, "Incomplete lane");
                    Require((lane.Find("ToothpickCrossing") != null) == (i!=1), "Bridge");
                    Require((lane.Find("CopperWasher") != null) == (i==0), "Inventory washer");
                    Require((lane.Find("FiledScrapWasher") != null) == (i>=2), "Replacement washer");
                    Require((state.Find("ArmatureShimInstalled") != null) == (i!=1), "Armature");
                    Require((lane.Find("SeparateDoor/Inspect_DoorOnly") != null) == (i==3), "Door");
                    Require((state.Find("SealedBellSeam/PuttyStop") != null) == (i==3), "Putty");
                    Require((state.Find("OpenBellSeam/Inspect_RearSlit") != null) == (i!=3), "Old slit");
                    Require((lane.Find("Sun_0800_to_1200_StoryTarget") != null) == (i==2), "Sun marker");
                    Require(lane.Find("Inspect_Street_Micro").GetComponent<BoxCollider>().isTrigger, "Solid inspection zone");
                    foreach (var f in lane.Find("MatchstickRows").GetComponentsInChildren<MeshFilter>())
                    {
                        var b = f.sharedMesh.bounds;
                        Require(b.max.y < .030f && b.max.y > .005f, "Scale drift");
                        Require(Mathf.Abs(f.transform.parent.localPosition.x + b.center.x) + b.extents.x < .025f, "Overhang");
                    }
                    if (i != 1)
                    {
                        var table = lane.Find(i == 0 ? "CopperWasher" : "FiledScrapWasher");
                        foreach (var shot in new[] { "Street", "Macro" })
                        {
                            Vector3 eye = views.Find(shot).position;
                            foreach (var hut in lane.Find("MatchstickRows").GetComponentsInChildren<MeshRenderer>())
                            {
                                ClearSight(eye, table.position, hut.bounds);
                                ClearSight(eye, lane.position + Vector3.up * .003f, hut.bounds);
                            }
                        }
                    }
                    foreach (var c in Root.GetComponentsInChildren<BoxCollider>())
                        Require(Mathf.Min(c.size.x, Mathf.Min(c.size.y,c.size.z)) > 0, "Invalid collider");
                }
                Debug.Log("WF_EP05_OK: 4 variants / 16 homes each / 3 cm cap / .20 m eye / .11 + 1.236 m landings / separate bell and door.");
            }
            finally { Show(prior); }
        }
        static void ClearSight(Vector3 eye, Vector3 target, Bounds obstacle)
        {
            var delta = target - eye;
            Require(!obstacle.IntersectRay(new Ray(eye, delta.normalized), out float hit) ||
                    hit > delta.magnitude, "A house blocks the washer or toothpick.");
        }

        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("EP05 draft: " + message);
        }

        static Color ColorOf(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        static Material Paint(int rgb)
        {
            if (Palette.TryGetValue(rgb, out var material)) return material;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (!shader) throw new InvalidOperationException("No lit shader available.");
            material = new Material(shader) { name = "EP05_" + rgb.ToString("X6"), hideFlags = HideFlags.HideAndDontSave };
            var tint = ColorOf(rgb);
            material.SetColor(material.HasProperty("_BaseColor") ? "_BaseColor" : "_Color", tint);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", rgb == Gold || rgb == Bronze ? .44f : .18f);
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", tint.linear * .14f);
            }
            Palette.Add(rgb,material);
            return material;
        }

        // Batch per logical detail instead of putting an individual collider/renderer on every match.
        sealed class Kit
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly Dictionary<int,List<int>> faces = new Dictionary<int,List<int>>();
            List<int> Triangles(int color)
            {
                if (!faces.TryGetValue(color, out var ids)) faces[color] = ids = new List<int>();
                return ids;
            }
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int color)
            {
                int n = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                var ids = Triangles(color);
                ids.Add(n); ids.Add(n+1); ids.Add(n+2);
                ids.Add(n); ids.Add(n+2); ids.Add(n+3);
            }
            void Triangle(Vector3 a,Vector3 b,Vector3 c,int color)
            {
                int n = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                var ids = Triangles(color);
                ids.Add(n); ids.Add(n+1); ids.Add(n+2);
            }
            void Face(Vector3 p,Vector3 u,Vector3 v,int color) => Quad(p-u-v,p+u-v,p+u+v,p-u+v,color);
            public void Block(Vector3 p,Vector3 size,int color,Quaternion rotation = default)
            {
                if (rotation.Equals(default(Quaternion))) rotation = Quaternion.identity;
                var x = rotation * Vector3.right * (.5f*size.x);
                var y = rotation * Vector3.up * (.5f*size.y);
                var z = rotation * Vector3.forward * (.5f*size.z);
                Face(p+x,y,z,color); Face(p-x,z,y,color);
                Face(p+y,z,x,color); Face(p-y,x,z,color);
                Face(p+z,x,y,color); Face(p-z,y,x,color);
            }
            static Vector3 Perpendicular(Vector3 axis) => Mathf.Abs(axis.y)>.96f ? Vector3.right : Vector3.up;
            public void Stick(Vector3 a,Vector3 b,float w,float h,int color)
            {
                var axis = (b-a).normalized;
                Block((a+b)*.5f,V(w,h,(b-a).magnitude),color,Quaternion.LookRotation(axis,Perpendicular(axis)));
            }
            public void Tube(Vector3 a,Vector3 b,float radius,int color,int count=14) =>
                Ring((a+b)*.5f,(b-a).normalized,radius,0,(b-a).magnitude,color,count);
            public void Ring(Vector3 p,Vector3 axis,float outer,float inner,float thickness,int color,int count)
            {
                var u = Vector3.Cross(axis,Perpendicular(axis)).normalized;
                var v = Vector3.Cross(axis,u);
                var a = p-axis*(thickness*.5f);
                var b = p+axis*(thickness*.5f);
                var r = u;
                for (int i=1;i<=count;i++)
                {
                    float t = 2*Mathf.PI*i/count;
                    var s = u*Mathf.Cos(t)+v*Mathf.Sin(t);
                    Quad(a+r*outer,a+s*outer,b+s*outer,b+r*outer,color);
                    if (inner>0)
                    {
                        Quad(a+s*inner,a+r*inner,b+r*inner,b+s*inner,color);
                        Quad(b+r*outer,b+s*outer,b+s*inner,b+r*inner,color);
                        Quad(a+s*outer,a+r*outer,a+r*inner,a+s*inner,color);
                    }
                    else
                    {
                        Triangle(b,b+r*outer,b+s*outer,color);
                        Triangle(a,a+s*outer,a+r*outer,color);
                    }
                    r=s;
                }
            }
            public void Finish(Transform parent,string name)
            {
                var mesh = new Mesh { name="EP05_" + name, hideFlags=HideFlags.HideAndDontSave };
                Meshes.Add(mesh);
                mesh.SetVertices(vertices);
                mesh.subMeshCount = faces.Count;
                var mats = new Material[faces.Count];
                int slot = 0;
                foreach (var entry in faces)
                {
                    mats[slot] = Paint(entry.Key);
                    mesh.SetTriangles(entry.Value,slot++,false);
                }
                mesh.RecalculateBounds();
                mesh.RecalculateNormals();
                var target = Node(parent,name).gameObject;
                target.AddComponent<MeshFilter>().sharedMesh = mesh;
                target.AddComponent<MeshRenderer>().sharedMaterials = mats;
                vertices.Clear();
                faces.Clear();
            }
        }
    }
}
