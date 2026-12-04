using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RailwayRenaissance.Cab
{
    /// <summary>
    /// F3 toggles an overlay with FPS, frame time (average / 1 % low) and the CPU / GPU split from FrameTimingManager,
    /// plus draw calls, batches, triangles and SetPass calls from the render profiler.
    /// The GPU figure is what the driver reports for the card's own work, the same number NVIDIA's overlay measures.
    /// </summary>
    public sealed class AtoPerfHud : MonoBehaviour
    {
        const int Window = 240;
        readonly float[] frames = new float[Window];
        int head, filled;
        readonly FrameTiming[] timing = new FrameTiming[1];
        double cpuMs, gpuMs, cpuRenderMs;
        float refresh;
        string text = "";
        bool shown;
        GUIStyle style;
        ProfilerRecorder drawCalls, batches, tris, setPass;

        public static void Ensure()
        {
            if (FindAnyObjectByType<AtoPerfHud>() != null) return;
            var go = new GameObject("AtoPerfHud"); DontDestroyOnLoad(go); go.AddComponent<AtoPerfHud>();
        }

        void OnEnable()
        {
            drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
        }

        void OnDisable() { drawCalls.Dispose(); batches.Dispose(); tris.Dispose(); setPass.Dispose(); }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f3Key.wasPressedThisFrame) shown = !shown;
            if (kb != null && kb.f4Key.wasPressedThisFrame) { AtoRenderQuality.CycleLevel(); refresh = 0f; }
            frames[head] = Time.unscaledDeltaTime; head = (head + 1) % Window; if (filled < Window) filled++;
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timing) > 0) { cpuMs = timing[0].cpuFrameTime; gpuMs = timing[0].gpuFrameTime; cpuRenderMs = timing[0].cpuRenderThreadFrameTime; }
            if (!shown || Time.unscaledTime < refresh) return;
            refresh = Time.unscaledTime + .4f;
            float sum = 0f, worst = 0f; var sorted = new float[filled];
            for (int i = 0; i < filled; i++) { sum += frames[i]; sorted[i] = frames[i]; }
            System.Array.Sort(sorted);
            int low = Mathf.Max(1, filled / 100); for (int i = 0; i < low; i++) worst += sorted[filled - 1 - i]; worst /= low;
            float avg = sum / Mathf.Max(1, filled);
            var sb = new StringBuilder(256);
            sb.Append("FPS ").Append(Mathf.RoundToInt(1f / avg)).Append("   (1% low ").Append(Mathf.RoundToInt(1f / worst)).Append(")\n");
            sb.Append("frame ").Append((avg * 1000f).ToString("F1")).Append(" ms\n");
            sb.Append("CPU ").Append(cpuMs.ToString("F1")).Append("  render thread ").Append(cpuRenderMs.ToString("F1")).Append("  GPU ").Append(gpuMs.ToString("F1")).Append(" ms\n");
            sb.Append("draw ").Append(drawCalls.Valid ? drawCalls.LastValue : 0).Append("  batches ").Append(batches.Valid ? batches.LastValue : 0)
              .Append("  setpass ").Append(setPass.Valid ? setPass.LastValue : 0).Append("  tris ").Append(tris.Valid ? tris.LastValue / 1000 : 0).Append("k\n");
            sb.Append("画质[F4] ").Append(AtoRenderQuality.LevelNames[AtoRenderQuality.Level]).Append("   ").Append(SystemInfo.graphicsDeviceName).Append("  ").Append(Screen.width).Append("x").Append(Screen.height);
            text = sb.ToString();
        }

        void OnGUI()
        {
            if (!shown) return;
            if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = 14, richText = false, normal = { textColor = new Color(.5f, 1f, .5f) } };
            var r = new Rect(10, 10, 640, 110);
            GUI.color = new Color(0, 0, 0, .55f); GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white;
            GUI.Label(new Rect(r.x + 8, r.y + 4, r.width - 16, r.height - 8), text, style);
        }
    }
}
