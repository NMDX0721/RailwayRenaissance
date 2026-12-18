// Chapter 1 / EP03, PR #34 d0c225d, chapter1_03_shitou.json:352–356, 1126–1152.
// Editor-only, detached rehearsal. The louvre never opens. No scene, asset, quest or save writes.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Obj = UnityEngine.Object;

namespace RailwayRenaissance.World.EditorTools
{
    public static class WFWindDuctChapter3Preview
    {
        const string Menu = "Railway/World/Wufeng Chapter Drafts/03 车棚废弃风道/";
        const string Root = "WF_CH03_WindDuctPreview";
        const string Shed = "Assets/Models/World/WF_Laochen_Depot_Shed.fbx";
        const string ShedSha = "C342F8E01B189A25AB592933FF5E07435E797E901785C8ACC4F414F60B941CDC";
        const string Chalk = "Louvre/BentLeaf/OutwardChalk";
        const string Cap = "BlindDuct/Crown";
        // build_wufeng_world_kit.py::build_depot_shed: y=-.95±.10, x=±.70±.09, z=±8.25.
        // Use the +Z end indicated by EP01's vent cue. Extension and blind depth are staging choices.
        const float PitEnd = 8.25f, Mouth = 8.90f, End = 10.80f, Bed = -.85f;
        const string Steel = "Steel_Dark", Tin = "TinPatch", Concrete = "Platform_Concrete";
        const string Black = "Tunnel_Void", Rust = "TimberDark", White = "White_Paint"; // Matte oxide-brown swatch.

        static bool Untitled()
        {
            var s = SceneManager.GetActiveScene();
            return !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
                PrefabStageUtility.GetCurrentPrefabStage() == null && SceneManager.sceneCount == 1 &&
                s.IsValid() && s.isLoaded && string.IsNullOrEmpty(s.path) && !EditorSceneManager.IsPreviewScene(s);
        }

        static bool IsDraft(GameObject root) => Untitled() && root && root.name == Root && !root.transform.parent &&
            root.scene == SceneManager.GetActiveScene() && root.CompareTag("EditorOnly") &&
            root.transform.Find("Shed_Shell") && root.transform.Find("Solid_Seal") &&
            root.transform.Find(Chalk) && root.transform.Find(Cap) && root.transform.Find("Views/Louvre");

        static GameObject Current()
        {
            if (Untitled())
                foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                    if (IsDraft(go)) return go;
            return null;
        }

        [MenuItem(Menu + "生成 · 08时20分")]
        public static void Open()
        {
            try { Frame(Build(false), "Louvre", 1.50f); }
            catch (Exception ex) { Debug.LogError("[车棚风道] " + ex.Message); }
        }

        [MenuItem(Menu + "切换 08时20分 与 12时50分")]
        static void TimeOfDay()
        {
            var root = Current();
            SetChalk(root, !root.transform.Find(Chalk).gameObject.activeSelf);
            Frame(root, "Louvre", 1.50f);
        }

        [MenuItem(Menu + "切换地沟视角与洞内剖视")]
        static void Section()
        {
            var root = Current();
            bool expose = root.transform.Find(Cap).gameObject.activeSelf;
            SetCutaway(root, expose);
            Frame(root, expose ? "Cutaway" : "Pit", expose ? 4.1f : 3.4f);
        }

        [MenuItem(Menu + "切换 08时20分 与 12时50分", true)]
        [MenuItem(Menu + "切换地沟视角与洞内剖视", true)]
        static bool HasDraft() => Current() != null;

        static void Frame(GameObject root, string view, float distance)
        {
            var sv = SceneView.lastActiveSceneView;
            if (!sv || Application.isBatchMode) return;
            var pose = root.transform.Find("Views/" + view);
            sv.LookAt(pose.position + pose.forward * distance, pose.rotation,
                distance * Mathf.Sin(sv.camera.fieldOfView * Mathf.Deg2Rad * .5f), false, true);
            sv.Repaint();
        }

        public static void SetChalk(GameObject root, bool visible) => Show(root, Chalk, visible);
        public static void SetCutaway(GameObject root, bool visible) => Show(root, Cap, !visible);

        static void Show(GameObject root, string path, bool visible)
        {
            if (!IsDraft(root)) throw new InvalidOperationException("仅能切换独立风道预览。");
            var go = root.transform.Find(path).gameObject;
            if (go.activeSelf == visible) return;
            Undo.RecordObject(go, "切换风道演出预览");
            go.SetActive(visible);
            SceneView.RepaintAll();
        }

        public static GameObject Build(bool withChalk = true)
        {
            var scene = SceneManager.GetActiveScene();
            if (!Untitled() || scene.rootCount != 0 || scene.isDirty)
                throw new InvalidOperationException("请另建单个未修改的 Empty Scene。不会替换当前场景。");
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(Path.Combine(Application.dataPath, Shed.Substring(7))))
                if (BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "") != ShedSha)
                    throw new InvalidOperationException("车棚 FBX 已更改，请复核地沟尺寸或检查 LFS。");

            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Shed);
            if (!fbx || !fbx.GetComponentInChildren<MeshFilter>(true) || fbx.GetComponentInChildren<Collider>(true) ||
                fbx.GetComponentInChildren<MonoBehaviour>(true))
                throw new InvalidOperationException("车棚未就绪或已带脚本、碰撞，禁止叠加。");

            var root = new GameObject(Root) { tag = "EditorOnly" };
            try
            {
                var kit = new Parts();
                kit.Shell(root.transform, fbx);
                kit.Pit(root.transform);
                kit.Grille(root.transform, withChalk);
                kit.Duct(root.transform);
                kit.Lighting(root.transform);
                var views = Group(root.transform, "Views");
                Aim(views, "Louvre", new Vector3(.12f, -.07f, 7.41f), new Vector3(0f, -.38f, 8.82f));
                Aim(views, "Pit", new Vector3(.23f, .72f, 5.62f), new Vector3(0f, -.29f, 8.70f));
                Aim(views, "Cutaway", new Vector3(-1.52f, 3.11f, 7.47f), new Vector3(0f, -.38f, 9.25f));
                if (!IsDraft(root)) throw new InvalidOperationException("风道预览结构无效。");
                Undo.RegisterCreatedObjectUndo(root, "创建独立车棚风道预览");
                return root;
            }
            catch
            {
                Obj.DestroyImmediate(root);
                throw;
            }
        }

        static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static void Aim(Transform parent, string name, Vector3 from, Vector3 target)
        {
            var pose = Group(parent, name);
            pose.localPosition = from;
            pose.localRotation = Quaternion.LookRotation(target - from);
        }

        static void Solid(Transform parent, string name, float x, float y, float z, float w, float h, float d)
        {
            var t = Group(parent, name);
            t.localPosition = new Vector3(x, y, z);
            t.gameObject.AddComponent<BoxCollider>().size = new Vector3(w, h, d);
        }

        sealed class Parts
        {
            readonly Dictionary<string, Material> palette = new Dictionary<string, Material>();
            Material Paint(string id)
            {
                if (palette.TryGetValue(id, out var m)) return m;
                m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/World/Wufeng_" + id + ".mat");
                if (!m) throw new InvalidOperationException("未找到雾峰共享材质：" + id);
                palette.Add(id, m);
                return m;
            }

            Transform Part(Transform parent, string name, string mat, float x, float y, float z,
                float w, float h, float d, PrimitiveType shape = PrimitiveType.Cube)
            {
                var paint = Paint(mat);
                var go = GameObject.CreatePrimitive(shape);
                var t = go.transform;
                t.SetParent(parent, false);
                go.name = name;
                if (go.TryGetComponent(out Collider collider)) Obj.DestroyImmediate(collider);
                t.localPosition = new Vector3(x, y, z);
                t.localScale = new Vector3(w, h, d);
                go.GetComponent<Renderer>().sharedMaterial = paint;
                return t;
            }

            public void Shell(Transform root, GameObject fbx)
            {
                // Never touch the authored shed or its full-structure physics. This is a mesh-only instance.
                var shell = Obj.Instantiate(fbx, root, false);
                shell.name = "Shed_Shell";
                shell.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                var renderers = shell.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) throw new InvalidOperationException("找不到车棚渲染器。");
                Bounds b = renderers[0].bounds;
                foreach (var r in renderers)
                {
                    b.Encapsulate(r.bounds);
                    var slots = r.sharedMaterials;
                    for (int i = 0; i < slots.Length; ++i)
                    {
                        if (!slots[i]) continue;
                        string key = slots[i].name.Split('.')[0];
                        string id = key switch
                        {
                            "Mat_Steel" => Steel, "Mat_Tile" => "Jiangnan_Tile", "Mat_Timber" => "Timber_Warm",
                            "Mat_Brick" => "Brick_Masonry", "Mat_Granite" => "Granite_Masonry",
                            "Mat_Concrete" => Concrete, "Mat_EnamelBlue" => "Enamel_Blue",
                            "Mat_LampWarm" => "Lamp_Warm", "Mat_WindowLit" => "Window_Lit",
                            "Mat_RedSignal" => "Red_Signal", _ => null
                        };
                        if (id != null) slots[i] = Paint(id);
                    }
                    r.sharedMaterials = slots;
                }
                if (Mathf.Abs(b.min.y + 1.05f) > .08f || Mathf.Abs(b.size.z - 19.10f) > .12f ||
                    Mathf.Abs(b.size.x - 7.70f) > .12f || Mathf.Abs(b.center.z) > .08f || Mathf.Abs(b.center.x) > .08f)
                    throw new InvalidOperationException("导入方向或尺寸不符，已停止搭建：" + b);
            }

            public void Pit(Transform root)
            {
                var pit = Group(root, "PitExtension");
                const float mid = (PitEnd + Mouth) / 2, length = Mouth - PitEnd;
                Part(pit, "NewBed", Concrete, 0, Bed - .10f, mid, 1.50f, .20f, length);
                Solid(pit, "ContinuousPitFloor", 0, Bed - .10f, length / 2, 1.5f, .20f, Mouth + PitEnd);
                foreach (int s in new[] { -1, 1 })
                {
                    Part(pit, "ReturnWall", Concrete, s * .70f, -.45f, mid, .18f, 1.15f, length);
                    Solid(pit, "PitSide", s * .70f, -.45f, length / 2, .18f, 1.15f, Mouth + PitEnd);
                    Solid(pit, "LateralDeck", s * 2f, .08f, 0f, 2.6f, .28f, 18f);
                    Part(pit, "EdgeAngle", Steel, s * .65f, .14f, 0, .08f, .03f, 17.8f);
                    Part(pit, "RailSeat", Steel, s * .77f, .237f, 0, .14f, .034f, 18f);
                    Part(pit, "RailWeb", "Track_Rail", s * .77f, .291f, 0, .025f, .074f, 18f);
                    Part(pit, "RailHead", "Track_Rail", s * .77f, .34f, 0, .07f, .024f, 18f);
                    for (int i = 0; i < 9; ++i)
                        Part(pit, "WornEdgeMark", "Tactile_Yellow", s * .91f, .222f, 3.62f + i * .60f, .066f, .004f, .34f);
                }
                Part(pit, "Drain", Steel, .43f, Bed + .002f, 0f, .09f, .004f, 17.7f);
                for (int i = 0; i < 24; i++)
                    Part(pit, "DrainSlot", Black, .43f, Bed + .005f, 6.44f + i * .10f, .067f, .002f, .029f);
                Part(pit, "CableConduit", Steel, .576f, -.45f, 0f, .042f, .042f, 17.76f);
                for (int i = 0; i < 5; ++i)
                    Part(pit, "CableClamp", Tin, .578f, -.45f, 5.4f + i * .77f, .064f, .087f, .03f);
            }

            public void Grille(Transform root, bool withChalk)
            {
                var front = Group(root, "Louvre");
                front.localPosition = new Vector3(0f, 0f, Mouth);
                // A single non-trigger volume seals even the apparent slit, always including cutaway mode.
                Solid(root, "Solid_Seal", 0f, -.415f, (Mouth + End) / 2 - .05f, 1.56f, 1.27f, End - Mouth + .20f);
                Part(front, "Lintel", Concrete, 0, .103f, 0f, 1.40f, .234f, .20f);
                Part(front, "TopAngle", Steel, 0, .007f, -.11f, 1.16f, .085f, .037f);
                Part(front, "Sill", Steel, 0, -.822f, -.01f, 1.17f, .056f, .16f);
                Part(front, "SillEdge", Tin, 0, -.800f, -.098f, 1.11f, .012f, .025f);
                foreach (int s in new[] { -1, 1 })
                {
                    Part(front, "Jamb", Steel, s * .551f, -.397f, -.037f, .118f, .81f, .145f);
                    Part(front, "Seam", Tin, s * .501f, -.397f, -.115f, .018f, .807f, .017f);
                    for (int i = 0; i < 4; ++i)
                    {
                        float x = s * .555f, y = -.07f - i * .227f;
                        Part(front, "OxideRing", Rust, x, y, -.112f, .056f, .006f, .056f,
                            PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90, 0, 0);
                        Part(front, "SeizedScrew", Tin, x, y, -.119f, .033f, .009f, .033f,
                            PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90, 0, 0);
                        Part(front, "Slot", Black, x, y, -.129f, .024f, .005f, .003f)
                            .localRotation = Quaternion.Euler(0, 0, 17 + i * 49 * s);
                        Part(front, "RustRun", Rust, x - .008f * s, y - .039f, -.111f, .011f, .06f + .012f * i, .004f);
                    }
                }
                for (int i = 0; i < 4; ++i)
                {
                    var leaf = Group(front, "FixedLeaf_" + i);
                    leaf.localPosition = new Vector3(0, -.032f - .12f * i, -.026f);
                    leaf.localRotation = Quaternion.Euler(26f, 0, 0);
                    Part(leaf, "PressedSteel", Steel, 0, -.069f, 0, .99f, .138f, .018f);
                    Part(leaf, "Hem", Tin, 0, -.132f, -.012f, .994f, .012f, .012f);
                }

                // Local -Y along the upturned blade points back out into the pit (-Z).
                var bent = Group(front, "BentLeaf");
                bent.localPosition = new Vector3(0, -.514f, -.029f);
                bent.localRotation = Quaternion.Euler(48f, 0, 0);
                Part(bent, "LiftedBottomSlat", Steel, 0, -.13f, 0, .99f, .26f, .018f);
                Part(bent, "FoldedEdge", Tin, 0, -.252f, -.011f, .99f, .016f, .021f);
                Part(bent, "Oxide", Rust, -.314f, -.244f, -.013f, .233f, .012f, .009f);
                var mark = Group(bent, "OutwardChalk");
                mark.localPosition = new Vector3(-.086f, 0f, -.011f);
                // Ragged, broken strokes on the metal, not a marker hovering over the scene.
                void Stroke(float ax, float ay, float bx, float by, float width)
                {
                    Vector2 delta = new Vector2(bx - ax, by - ay);
                    var line = Part(mark, "Stroke", White, (ax + bx) / 2, (ay + by) / 2, 0,
                        delta.magnitude + .003f, width, .003f);
                    line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                }
                Stroke(-.018f, -.035f, -.005f, -.107f, .012f);
                Stroke(-.005f, -.114f, -.009f, -.168f, .016f);
                Stroke(-.009f, -.166f, .003f, -.222f, .016f);
                Stroke(-.078f, -.151f, -.048f, -.179f, .011f);
                Stroke(-.046f, -.181f, .003f, -.222f, .016f);
                Stroke(.003f, -.222f, .076f, -.141f, .015f);
                Stroke(.023f, -.214f, .061f, -.174f, .004f);
                mark.gameObject.SetActive(withChalk);
            }

            public void Duct(Transform root)
            {
                var t = Group(root, "BlindDuct");
                var crown = Group(t, "Crown");
                const float mid = (Mouth + End) * .5f, span = End - Mouth;
                Part(t, "ChannelBed", Steel, 0, Bed - .05f, mid, 1.26f, .10f, span);
                Part(t, "Backstop", Black, 0, -.405f, End, 1.22f, .89f, .10f);
                Part(crown, "ConcreteCover", Concrete, 0, .105f, mid + .05f, 1.34f, .23f, span - .10f);
                foreach (int side in new[] { -1, 1 })
                {
                    Part(t, "DuctWall", Steel, side * .565f, -.411f, mid, .11f, .878f, span);
                    Part(t, "CondensateLine", Rust, side * .447f, -.837f, mid, .023f, .021f, span);
                    for (int i = 0; i < 4; ++i)
                    {
                        float z = Mouth + .12f + .45f * i;
                        Part(t, "FrameSide", Tin, side * .49f, -.42f, z, .044f, .83f, .052f);
                        if (side < 0) continue;
                        Part(crown, "FrameTop", Tin, 0, -.029f, z, 1.02f, .044f, .052f);
                        Part(t, "FrameBottom", "Track_Fastener", 0, -.838f, z, .98f, .024f, .052f);
                    }
                }
            }

            public void Lighting(Transform root)
            {
                var lamp = Group(root, "PitLight");
                lamp.localPosition = new Vector3(-.552f, -.235f, 8.38f);
                Part(lamp, "Bracket", Steel, -.042f, 0, 0, .045f, .338f, .12f);
                Part(lamp, "FrostedGlass", "Lamp_Warm", .012f, 0, 0, .072f, .114f, .072f, PrimitiveType.Cylinder);
                foreach (int s in new[] { -1, 1 })
                {
                    Part(lamp, "Cap", Steel, .012f, s * .129f, 0, .117f, .019f, .117f, PrimitiveType.Cylinder);
                    Part(lamp, "Wire", Tin, .042f, 0, s * .043f, .008f, .241f, .008f);
                }
                Part(lamp, "Guard", Steel, .061f, 0, 0, .007f, .241f, .007f);

                var warm = Group(lamp, "WorkLight");
                warm.localPosition = new Vector3(.115f, 0, -.09f);
                var key = warm.gameObject.AddComponent<Light>();
                key.type = LightType.Point;
                key.color = new Color(1f, .78f, .51f);
                key.range = 2.6f;
                key.intensity = .90f;

                var fill = Group(root, "MorningFill").gameObject.AddComponent<Light>();
                fill.type = LightType.Directional;
                fill.transform.localRotation = Quaternion.Euler(46f, -34f, 0);
                fill.color = new Color(.72f, .84f, 1f);
                fill.intensity = 1.05f;
            }
        }
    }
}
