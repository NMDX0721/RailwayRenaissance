#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using UnityEditor;
using UnityEngine;
using E11 = RailwayRenaissance.Characters.EditorTools.SuiyueEyeLabE11;
using Lab = RailwayRenaissance.Characters.Lab;
using E12 = RailwayRenaissance.Characters.EditorTools.SuiyueEyeLabE12;

namespace RailwayRenaissance.Characters.EditorTools
{
    /// <summary>
    /// EyeLab E1.2-G3: REAL Play Mode run (Editor in batch mode, Enter Play Mode options: no domain reload / no scene reload, restored at the end).
    /// Drives <see cref="SuiyueFaceControllerLab"/> through its normal MonoBehaviour lifecycle (LateUpdate with the real Time.deltaTime).
    /// Plan file Library/E12G3/plan.txt, one run per line:  name|scn|fps|phase|guard|rec|views
    ///   scn: fix0 fix50 fix85 fix100 rise35 drop130 cancel50 double repeat150;  fps 20/30/60/120 or 0 = jitter (60 target + random sleeps);
    ///   phase: blink-start offset as a fraction of the nominal frame; guard 0/1; rec 0/1 (rec = Time.captureFramerate=fps, frames of the left-eye cam saved);  views e.g. F,L45
    /// Output: Library/E12G3/logs/name.csv (per frame) and rec/name/view_NNN.png.  Needs Library/E11/E12F2.bin (F2 mesh).
    /// </summary>
    public static class SuiyueEyeLabG3
    {
        internal const string Root = "Library/E12G3";

        public static void Run()
        {
            Directory.CreateDirectory(Root + "/logs"); Directory.CreateDirectory(Root + "/rec"); E11.Init();
            var k = E12.Kinds("E12F2").First(x => x.name == "B"); k.name = "F2"; E11.Use(k, false, 0);
            var body = SuiyueEyeLabAnatomy.body; var root = body.transform.root.gameObject;
            var hair = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Suiyue_Hair"); hair.enabled = false;
            var off = root.GetComponentsInChildren<SuiyueFaceController>(true); foreach (var f in off) f.enabled = false;   // official controller stays disabled in this isolated scene
            SuiyueEyeLabAnatomy.Pose();
            // Play Mode would start the prefab's Animator / scripts and move the head out of the lab camera framing: keep the instance in the same pose as the edit-mode renders
            foreach (var b in root.GetComponentsInChildren<Behaviour>(true)) { Debug.Log($"[B3] G3 disabled {b.GetType().Name} on {b.name} (was enabled {b.enabled})"); b.enabled = false; }
            var ctl = root.AddComponent<Lab.SuiyueFaceControllerLab>(); ctl.Bind(body); ctl.onBlinkFade = E12.SetFade;
            var r = new GameObject("g3runner").AddComponent<Lab.G3Runner>(); r.ctl = ctl; r.body = body; r.captureFn = Capture; r.finishFn = Finish;
            EditorSettings.enterPlayModeOptionsEnabled = true; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload;
            Debug.Log("[B3] G3 entering play mode"); EditorApplication.EnterPlaymode();
        }

        internal static void Finish(int code)
        {
            EditorSettings.enterPlayModeOptionsEnabled = false; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.None;
            Debug.Log("[B3] G3 finish code " + code); EditorApplication.Exit(code);
        }

        static void Capture(string dir, string view, int f)
        {
            E11.View(view); var body = SuiyueEyeLabAnatomy.body; var cam = SuiyueEyeLabAnatomy.cam; int w = 480, h = 480;
            var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(w * 2, h * 2, RenderTextureFormat.ARGB32, 24) { msaaSamples = 4 }); var o = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            SuiyueEyeLabAnatomy.body.enabled = false; SuiyueEyeLabAnatomy.body.enabled = true; cam.targetTexture = rt; cam.Render(); cam.Render(); Graphics.Blit(rt, o); var prev = RenderTexture.active; RenderTexture.active = o;
            var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply(); RenderTexture.active = prev; cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt); RenderTexture.ReleaseTemporary(o); File.WriteAllBytes($"{dir}/{view}_{f:000}.png", t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
        }
    }
}
#endif
