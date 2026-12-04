using System.Collections;
using System.Collections.Generic;
using System.Linq;
using RailwayRenaissance.UI.Interact;
using UnityEngine;

namespace RailwayRenaissance.Cab
{
    // What happens after the intercom answers: the crew comes over, asks what is wanted and brings it. Tea goes onto a lowered tray,
    // a blanket onto the nearest free cushion, and a cleaner is sent to the washrooms. (There is no crew figure yet: the visit is
    // told by the voice card, the sounds and what is left behind.)
    public sealed class CabCrewService : MonoBehaviour
    {
        public const float Walk = 3.2f;
        static CabCrewService instance;
        public static bool Busy => instance != null && instance.busy;
        public static CabCrewService Current => instance;

        bool busy; InteractPanel said; ChoiceCard card;
        public bool Asking => card != null && ChoiceCard.Open;
        public readonly List<GameObject> Delivered = new List<GameObject>();

        public static void Come()
        {
            if (instance == null) instance = new GameObject("Crew_Service").AddComponent<CabCrewService>();
            if (!instance.busy) instance.StartCoroutine(instance.Visit());
        }

        static IEnumerator Pause(float seconds) { for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null; }

        void Say(string line)
        {
            said?.Remove();
            said = new InteractPanel(PanelDock.TopCenter, 560f, margin: 14f).Offset(0f, 118f);
            said.Text(() => "乘务员", InteractTheme.Small, InteractTheme.Accent, true);
            said.Text(() => line, InteractTheme.Body, InteractTheme.Text);
            said.Refresh();
        }
        void Hush() { said?.Remove(); said = null; }

        static bool CanTalk => !PromptFocus.Busy && !AtoCameraViews.AsMouse && !ChoiceCard.Open && !FlowChartView.Open && !InteractPanel.ModalShown && !GangwayWormholeFX.CameraLocked;

        IEnumerator Visit()
        {
            busy = true;
            yield return Pause(Walk);
            for (float t = 0f; !CanTalk; t += Time.unscaledDeltaTime) { if (t > 40f) { busy = false; yield break; } yield return null; }
            var cam = Camera.main; if (cam == null) { busy = false; yield break; }
            CabFeel.Sound(CabNoise.Slide, cam.transform.position + cam.transform.forward, .5f);
            int picked = -2;
            var options = new[]
            {
                new ChoiceOption { id = "crew.tea", word = "热茶" }, new ChoiceOption { id = "crew.blanket", word = "毛毯" },
                new ChoiceOption { id = "crew.cleaner", word = "请保洁" }, new ChoiceOption { id = "crew.nothing", word = "不用了" },
            };
            card = ChoiceCard.Show("乘务员：您好，需要点什么？", options, 0f, i => picked = i);
            while (picked == -2) { if (!ChoiceCard.Open) picked = -1; yield return null; }
            card = null;
            if (picked == 0) yield return Tea();
            else if (picked == 1) yield return Blanket();
            else if (picked == 2) yield return Cleaner();
            else { Say("好的，有需要随时呼叫。"); yield return Pause(2.5f); }
            Hush(); busy = false;
        }

        static SaloonSeatFittings Fittings => FindAnyObjectByType<SaloonSeatFittings>();

        static SaloonSeatFittings.Seat LoweredTray(Vector3 near) =>
            Fittings?.Seats.Where(s => s.tray != null && s.tray.Level > .9f && s.tray.load == null && (s.tray.pivot.position - near).sqrMagnitude < 36f)
                           .OrderBy(s => (s.tray.pivot.position - near).sqrMagnitude).FirstOrDefault();

        IEnumerator Tea()
        {
            var cam = Camera.main; var seat = LoweredTray(cam.transform.position);
            if (seat == null)
            {
                Say("请先放下一张小桌板，我把茶放上去。");
                for (float t = 0f; seat == null; t += Time.unscaledDeltaTime)
                {
                    if (t > 60f) { Say("那我先收回去了，想喝再叫我。"); yield return Pause(2.5f); yield break; }
                    yield return null; seat = LoweredTray(Camera.main.transform.position);
                }
                yield return Pause(1.2f);
            }
            Say("您的热茶，小心烫。");
            Delivered.Add(CrewCup.Pour(seat.tray));
            yield return Pause(3f);
        }

        IEnumerator Blanket()
        {
            var eye = Camera.main.transform.position;
            // the nearest cushion nobody is sitting over and no blanket is on yet
            var seat = Fittings?.Seats.Where(s => s.cushion != null && Flat(s.cushion.bounds.center - eye) > .4f && !s.cushion.GetComponentInChildren<CrewBlanket>())
                                       .OrderBy(s => (s.cushion.bounds.center - eye).sqrMagnitude).FirstOrDefault();
            if (seat == null) { Say("毛毯暂时发完了，抱歉。"); yield return Pause(2.5f); yield break; }
            Say("毛毯给您放在旁边的座位上了。");
            Delivered.Add(CrewBlanket.Lay(seat.cushion));
            yield return Pause(3f);
        }
        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        IEnumerator Cleaner()
        {
            foreach (var room in FindObjectsByType<WashroomLitter>(FindObjectsSortMode.None)) room.CallCleaner();
            Say("好的，保洁这就去打扫洗手间。");
            yield return Pause(3f);
        }

        void OnDisable() { Hush(); busy = false; }

        // a plain solid made at run time, dressed in a copy of a nearby material
        internal static Transform Solid(PrimitiveType shape, string name, Transform parent, Vector3 world, Quaternion turn, Vector3 size, Material like, Color colour, float smooth)
        {
            var o = GameObject.CreatePrimitive(shape); o.name = name; o.layer = parent.gameObject.layer; Destroy(o.GetComponent<Collider>());
            var t = o.transform; t.SetPositionAndRotation(world, turn); t.localScale = size; t.SetParent(parent, true);
            var m = new Material(like);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
            if (m.HasProperty("_BumpMap")) { m.SetTexture("_BumpMap", null); m.DisableKeyword("_NORMALMAP"); }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", colour);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            o.GetComponent<Renderer>().sharedMaterial = m; return t;
        }
    }

    // A cup of tea standing on a lowered tray. Hold to drink it; the tray cannot be stowed while it is there.
    public sealed class CrewCup : MonoBehaviour
    {
        SeatHinge tray; Transform steam; HoloAction drink; float gone = -1f; Vector3 from;
        public bool Drunk => gone >= 0f;

        public static GameObject Pour(SeatHinge tray)
        {
            var leaf = tray.pivot; var like = leaf.GetComponentInChildren<Renderer>().sharedMaterial;
            var up = leaf.root.up; var at = leaf.TransformPoint(new Vector3(.085f, .15f, .0095f));
            var root = new GameObject("Crew_Tea") { layer = leaf.gameObject.layer }; root.transform.SetPositionAndRotation(at, Quaternion.identity); root.transform.SetParent(leaf, true);
            CabCrewService.Solid(PrimitiveType.Cylinder, "Cup", root.transform, at + up * .042f, Quaternion.identity, new Vector3(.062f, .042f, .062f), like, new Color(.93f, .91f, .86f), .55f);
            CabCrewService.Solid(PrimitiveType.Cylinder, "Sleeve", root.transform, at + up * .04f, Quaternion.identity, new Vector3(.066f, .017f, .066f), like, new Color(.16f, .38f, .30f), .15f);
            CabCrewService.Solid(PrimitiveType.Cylinder, "Tea", root.transform, at + up * .0845f, Quaternion.identity, new Vector3(.052f, .001f, .052f), like, new Color(.42f, .24f, .07f), .8f);
            var cup = root.AddComponent<CrewCup>(); cup.tray = tray; tray.load = root.transform;
            var node = new GameObject("Holo_Action_Tea") { layer = root.layer }; node.transform.SetPositionAndRotation(at + up * .11f, Quaternion.identity); node.transform.SetParent(root.transform, true);
            var a = cup.drink = node.AddComponent<HoloAction>(); a.word = "喝热茶"; a.holdSeconds = .9f; a.range = 1.35f; a.singleUse = true; a.recordId = "crew.tea.drunk";
            a.Succeeded += cup.Drink;
            CabFeel.Sound(CabNoise.Tick, at, .8f); CabFeel.Sound(CabNoise.Rustle, at, .35f);
            return root;
        }

        public void Drink()
        {
            if (Drunk) return; gone = 0f; from = transform.position;
            if (tray != null) tray.load = null;
            transform.SetParent(null, true);
        }

        void Update()
        {
            if (!Drunk) return;
            // up to the lips and away
            gone += Time.unscaledDeltaTime / .9f; var cam = Camera.main;
            if (cam != null)
            {
                var lips = cam.transform.position + cam.transform.forward * .22f - cam.transform.up * .13f;
                transform.position = Vector3.Lerp(from, lips, Mathf.SmoothStep(0f, 1f, gone * 1.6f));
                transform.rotation = Quaternion.AngleAxis(-35f * Mathf.SmoothStep(0f, 1f, (gone - .45f) * 2.5f), cam.transform.right);
            }
            if (gone >= 1f) { CabFeel.Sound(CabNoise.Rustle, transform.position, .3f); Destroy(gameObject); }
        }

        void OnDestroy() { if (tray != null && tray.load == transform) tray.load = null; }
    }

    // A folded blanket left on a seat; it can be put away again.
    public sealed class CrewBlanket : MonoBehaviour
    {
        public static GameObject Lay(Renderer cushion)
        {
            var b = cushion.bounds; var top = new Vector3(b.center.x, b.max.y, b.center.z - .04f);
            var root = new GameObject("Crew_Blanket") { layer = cushion.gameObject.layer }; root.transform.position = top; root.transform.SetParent(cushion.transform, true);
            var like = cushion.sharedMaterial;
            CabCrewService.Solid(PrimitiveType.Cube, "Fold_Low", root.transform, top + Vector3.up * .012f, Quaternion.identity, new Vector3(.34f, .026f, .27f), like, new Color(.55f, .20f, .17f), .05f);
            CabCrewService.Solid(PrimitiveType.Cube, "Fold_High", root.transform, top + new Vector3(0f, .036f, .01f), Quaternion.Euler(0f, 2.5f, 0f), new Vector3(.32f, .022f, .24f), like, new Color(.60f, .23f, .19f), .05f);
            CabCrewService.Solid(PrimitiveType.Cube, "Hem", root.transform, top + new Vector3(0f, .0485f, -.07f), Quaternion.Euler(0f, 2.5f, 0f), new Vector3(.322f, .004f, .035f), like, new Color(.86f, .80f, .66f), .05f);
            root.AddComponent<CrewBlanket>();
            var node = new GameObject("Holo_Action_Blanket") { layer = root.layer }; node.transform.position = top + Vector3.up * .09f;
            var occluder = cushion.transform.parent != null && cushion.transform.parent.parent != null ? cushion.transform.parent.parent.Find("Seat_Occluder") : null;
            node.transform.SetParent(occluder != null ? occluder : root.transform, true);
            var a = node.AddComponent<HoloAction>(); a.word = "收起毛毯"; a.range = 1.35f; a.shy = true; a.singleUse = true;
            a.aim = h => { if (root != null) h.transform.position = root.transform.position + Vector3.up * .09f; };
            a.Succeeded += () => { CabFeel.Sound(CabNoise.Rustle, top, .6f); Destroy(root); Destroy(node, .8f); };
            CabFeel.Sound(CabNoise.Rustle, top, .7f);
            return root;
        }
    }
}
