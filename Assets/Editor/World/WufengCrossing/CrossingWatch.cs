using UnityEditor;
using UnityEngine;

namespace RailwayRenaissance.World.EditorTools.Crossing185
{
    // The same road and train facts as the in-game cabinet, with an editor-only test button.
    internal sealed class CrossingWatch : EditorWindow
    {
        Vector2 scroll;
        [MenuItem(WufengCrossing.Menu + "值班台")]
        static void ShowDesk()
        {
            var panel = GetWindow<CrossingWatch>("雾峰 · 道口值班");
            panel.minSize = new Vector2(420,465);
            panel.Show();
        }

        void OnInspectorUpdate() => Repaint();

        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Space(9);
            EditorGUILayout.LabelField("道口控制箱   K0+185",EditorStyles.largeLabel);
            EditorGUILayout.LabelField("编辑器预览",EditorStyles.miniLabel);
            GUILayout.Space(5);
            var pass=WufengCrossing.Current;
            if(pass==null || !pass.Ready)
            {
                EditorGUILayout.HelpBox("请勾选「K0+185 道口精修」，并在 WufengCorridor_V1 中进入 Play。",MessageType.Info);
                if(!WufengCrossing.EnabledForSession && GUILayout.Button("开启本次会话预览"))
                    WufengCrossing.EnabledForSession=true;
                EditorGUILayout.EndScrollView();
                return;
            }

            using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(pass.State.CanCrossRoad?"公路可通行":"公路请等候",EditorStyles.boldLabel);
                EditorGUILayout.LabelField("栏杆",pass.RoadName+$"  {pass.State.Degrees:F0}°");
                if(pass.Remaining!="") EditorGUILayout.LabelField("当前阶段预计",pass.Remaining);
                EditorGUILayout.LabelField("警示双灯",pass.State.Flashing?"交替闪烁":"熄灭");
                EditorGUILayout.LabelField(pass.Reason,EditorStyles.wordWrappedLabel);
            }
            using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("列车",EditorStyles.boldLabel);
                EditorGUILayout.LabelField("当前位置",pass.TrackName);
                if(pass.State.Track!=CrossingSequence.Zone.Unknown)
                    EditorGUILayout.LabelField("车体范围（线路米标）",$"{pass.Trace.NearEnd:F1} 至 {pass.Trace.FarEnd:F1}");
                EditorGUILayout.LabelField("K0+110 出站臂板",pass.SignalName+"（只读）");
            }
            GUILayout.Space(5);
            EditorGUILayout.LabelField("控制箱",EditorStyles.boldLabel);
            EditorGUILayout.LabelField("保持来源",pass.SourceName);
            using(new EditorGUI.DisabledScope(!pass.CanCommand))
                if(GUILayout.Button(pass.OperatorHold?"解除本箱保持":"保持落杆",GUILayout.Height(30)))
                    pass.RequestDeskToggle();
            if(pass.LastCommand!="")
                EditorGUILayout.LabelField(pass.LastCommand,EditorStyles.wordWrappedLabel);
            EditorGUILayout.HelpBox("游戏里走到箱前按 P。解除保持不等于放行。",MessageType.None);
            EditorGUILayout.LabelField("最近变化 · 本次 Play",EditorStyles.boldLabel);
            foreach(var row in pass.Events) EditorGUILayout.LabelField(row,EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndScrollView();
        }
    }
}
