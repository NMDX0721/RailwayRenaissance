using System.Linq;
using RailwayRenaissance.UI.Interact;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RailwayRenaissance.Cab
{
    // A sample chapter on the train that ties the interaction pieces together: world prompts, the choice card, the flow chart and the
    // interaction record. It is placeholder content to be replaced by real story data; nothing here belongs to the visual-novel script.
    // Progress is read from InteractRecord, so a saved game carries on where it stopped. O shows the flow chart.
    public sealed class TrainStoryRunner : MonoBehaviour
    {
        public enum Stage { OpenCabinet, CloseCabinet, Choose, OpenHatch, CloseHatch, ReleaseBrake, Ending, Done }

        public const string CabinetOpen = "cab.cabinet.open", CabinetClose = "cab.cabinet.close", Check = "story.check_hatch", Skip = "story.skip",
            HatchOpen = "cab.hatch.open", HatchClose = "cab.hatch.close", Release = "cab.parkingbrake.release", Checked = "ending.checked", Rushed = "ending.rushed";
        public const float ChoiceSeconds = 12f;

        FlowChartView chart; Texture2D picture;

        public static Stage Current
        {
            get
            {
                bool Has(string id) => InteractRecord.Has(id);
                if (Has(Checked) || Has(Rushed)) return Stage.Done;
                if (!Has(CabinetOpen)) return Stage.OpenCabinet;
                if (!Has(CabinetClose)) return Stage.CloseCabinet;
                if (!Has(Check) && !Has(Skip)) return Stage.Choose;
                if (Has(Check) && !Has(HatchOpen)) return Stage.OpenHatch;
                if (Has(Check) && !Has(HatchClose)) return Stage.CloseHatch;
                if (!Has(Release)) return Stage.ReleaseBrake;
                return Stage.Ending;
            }
        }

        void Update()
        {
            var keys = Keyboard.current;
            if (keys != null && keys.oKey.wasPressedThisFrame && !ChoiceCard.Open && !InteractPanel.ModalShown) ToggleChart();
            Advance();
        }

        // one look at the record: sets the objective, asks the question, closes the chapter
        public void Advance()
        {
            if (RailwayRenaissance.Quests.WorldQuests.HudClaimed) return;   // a world quest holds the objective line
            if (ChoiceCard.Open || FlowChartView.Open || InteractPanel.ModalShown) return;
            var stage = Current;
            switch (stage)
            {
                case Stage.OpenCabinet: Tell("打开司机室后部的配电箱", "Hatch_Cabinet"); break;
                case Stage.CloseCabinet: Tell("看过开关，合上配电箱", "Hatch_Cabinet"); break;
                case Stage.Choose: Ask(); break;
                case Stage.OpenHatch: Tell("打开座旁的检修盖板", "Hatch_Service"); break;
                case Stage.CloseHatch: Tell("看过阀件，合上检修盖板", "Hatch_Service"); break;
                case Stage.ReleaseBrake:
                    var driver = FindAnyObjectByType<CabSimulationDriver>();
                    if (driver != null && !driver.ParkingBrake) { InteractRecord.Add(Release); break; }
                    Tell("缓解停放制动", "Parking_Brake_Selector"); break;
                case Stage.Ending:
                    InteractRecord.Add(InteractRecord.Has(Check) ? Checked : Rushed); ShowChart(); break;
                default: Objective("样例章节完成", "按 O 查看流程图", null); break;
            }
        }

        void Ask()
        {
            ChoiceCard.Show("乘务提示（样例）", new[]
            {
                new ChoiceOption { id = Check, word = "检查盖板" },
                new ChoiceOption { id = Skip, word = "直接发车" },
            }, ChoiceSeconds, index => { if (index < 0) InteractRecord.Add(Skip); });
        }

        // the objective points at the thing in the head cab (the one with the smallest z)
        void Tell(string what, string target)
        {
            var at = FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name == target).OrderBy(t => t.position.z).FirstOrDefault();
            Objective(what, "样例章节 · O 看流程图", at);
        }

        static void Objective(string title, string note, Transform marker)
        {
            var hud = AtoHud.Instance; if (hud == null) return;
            if (hud.objectiveTitle != title || hud.objectiveText != note || hud.markerTarget != marker) AtoHud.SetObjective(title, note, marker);
        }

        public static FlowChartData Chart()
        {
            var data = new FlowChartData { chapter = "样例章节 · 出车之前", subtitle = "占位内容，用来串起提示、选择卡、记录和流程图" };
            data.Add("start", "出车准备", FlowNodeKind.Start, 0, 0f);
            data.Add(CabinetOpen, "打开配电箱", FlowNodeKind.Action, 1, 0f, "start");
            data.Add(CabinetClose, "合上配电箱", FlowNodeKind.Action, 2, 0f, CabinetOpen);
            data.Add(Check, "检查盖板", FlowNodeKind.Decision, 3, -1.1f, CabinetClose);
            data.Add(Skip, "直接发车", FlowNodeKind.Decision, 3, 1.1f, CabinetClose);
            data.Add(HatchOpen, "拉开检修盖板", FlowNodeKind.Action, 4, -1.1f, Check).requires = "决定检查盖板";
            data.Add(HatchClose, "合上检修盖板", FlowNodeKind.Action, 5, -1.1f, HatchOpen);
            data.Add(Release, "缓解停放制动", FlowNodeKind.Action, 6, 0f, HatchClose, Skip);
            data.Add(Checked, "稳妥发车", FlowNodeKind.Ending, 7, -1.2f, Release);
            data.Add(Rushed, "匆匆发车", FlowNodeKind.Ending, 7, 1.2f, Release);
            return data.Apply(InteractRecord.Has);
        }

        public void ToggleChart() { if (chart != null && chart.panel != null) chart.Close(); else ShowChart(); }

        public void ShowChart()
        {
            var data = Chart();
            foreach (var n in data.nodes) if (n.kind == FlowNodeKind.Ending && n.reached) n.thumbnail = picture;
            chart = FlowChartView.Show(data);
            chart.AddAction("重新开始本章", () => { Restart(); chart.Close(); });
            if (picture == null) StartCoroutine(Photograph());
        }

        // forget this chapter only
        public static void Restart()
        {
            var mine = new[] { CabinetOpen, CabinetClose, Check, Skip, HatchOpen, HatchClose, "cab.hatch.unlatch", Release, Checked, Rushed };
            InteractRecord.Load(InteractRecord.All.Where(id => !mine.Contains(id)).ToArray());
        }

        System.Collections.IEnumerator Photograph()
        {
            yield return new WaitForEndOfFrame();
            var cam = Camera.main; if (cam == null || picture != null) yield break;
            var target = RenderTexture.GetTemporary(480, 270, 24); var previous = cam.targetTexture; var active = RenderTexture.active;
            cam.targetTexture = target; cam.Render(); cam.targetTexture = previous; RenderTexture.active = target;
            picture = new Texture2D(480, 270, TextureFormat.RGB24, false); picture.ReadPixels(new Rect(0, 0, 480, 270), 0, 0); picture.Apply();
            RenderTexture.active = active; RenderTexture.ReleaseTemporary(target);
        }

        void OnDisable() { ChoiceCard.Dismiss(); if (chart != null && chart.panel != null) chart.Close(); }
        void OnDestroy() { if (picture != null) Destroy(picture); }
    }
}
