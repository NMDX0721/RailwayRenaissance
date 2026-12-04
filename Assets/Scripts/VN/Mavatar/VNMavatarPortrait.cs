using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

namespace RailwayRenaissance.VN.Mavatar
{
    /// <summary>
    /// Renders a 2K `.mavatar` character package (base, cloth, eyes, lip-sync sprites, and 11 anime overlays)
    /// inside a UI Toolkit VisualElement with breathing, blink, gaze, and RMS/TTS lip-sync.
    /// </summary>
    public sealed class VNMavatarPortrait : MonoBehaviour, IAvatarPortraitDriver
    {
        public const string EnableKey = "VNAkariMavatarPreview";
        public const string DefaultStreamingPath = "MAvatar/akari_v7.mavatar";
        public static bool Enabled => Debug.isDebugBuild && PlayerPrefs.GetInt(EnableKey) == 1;

        public VisualElement RootView { get; private set; }

        private MavatarPackage package;
        private VNVoicePlayer voice;
        private readonly float[] samples = new float[256];

        private VisualElement stageLayer;
        private VisualElement eyeRBase, eyeLBase, eyeRSprite, eyeLSprite;
        private VisualElement mouthSprite;
        private readonly Dictionary<string, VisualElement> overlayViews = new();
        private readonly HashSet<string> activeOverlays = new();

        private string currentExpression = "normal";
        private string currentEyeState = "open";
        private string currentMouthState = "closed";
        private float nextBlinkTime;
        private float blinkStarted = -1f;
        private float smoothAmp;
        private float externalAmp = -1f;
        private Vector2 gazeOffset;
        private bool disposed;

        public static VNMavatarPortrait TryCreate(Transform owner, VNVoicePlayer voicePlayer, string relativeStreamingPath = DefaultStreamingPath)
        {
            var fullPath = Path.Combine(Application.streamingAssetsPath, relativeStreamingPath);
#if UNITY_ANDROID && !UNITY_EDITOR
            fullPath = Unpack(fullPath);      // inside the APK there is no file to open: copy it out first
#endif
            if (fullPath == null || !File.Exists(fullPath)) return null;

            GameObject go = null;
            VNMavatarPortrait comp = null;
            try
            {
                go = new GameObject("VN Akari MAvatar");
                if (owner != null) go.transform.SetParent(owner, false);
                comp = go.AddComponent<VNMavatarPortrait>();
                comp.Initialize(fullPath, voicePlayer);
                return comp;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[VN MAvatar] Failed to load .mavatar: " + ex.Message);
                if (comp != null) comp.Dispose();
                else if (go != null) Destroy(go);
                return null;
            }
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static string Unpack(string url)
        {
            // a local read out of the APK, waited for here so that loading stays synchronous; given up after five seconds
            var copy = Path.Combine(Application.temporaryCachePath, Path.GetFileName(url));
            using var request = UnityEngine.Networking.UnityWebRequest.Get(url);
            var read = request.SendWebRequest(); var clock = System.Diagnostics.Stopwatch.StartNew();
            while (!read.isDone && clock.Elapsed.TotalSeconds < 5) System.Threading.Thread.Sleep(2);
            if (!read.isDone || request.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
            { Debug.LogWarning("[VN MAvatar] Could not read the packaged avatar: " + request.error); return null; }
            try { File.WriteAllBytes(copy, request.downloadHandler.data); return copy; }
            catch (Exception ex) { Debug.LogWarning("[VN MAvatar] Could not unpack the avatar: " + ex.Message); return null; }
        }
#endif

        private void Initialize(string fullPath, VNVoicePlayer voicePlayer)
        {
            package = MavatarPackage.LoadFromFile(fullPath);
            voice = voicePlayer;
            nextBlinkTime = Time.unscaledTime + 2.4f;

            RootView = new VisualElement
            {
                name = "mavatar-root",
                pickingMode = PickingMode.Ignore
            };
            RootView.style.width = Length.Percent(100);
            RootView.style.height = Length.Percent(100);
            RootView.style.overflow = Overflow.Visible;

            stageLayer = new VisualElement { pickingMode = PickingMode.Ignore };
            stageLayer.style.position = Position.Absolute;
            RootView.Add(stageLayer);
            RootView.RegisterCallback<GeometryChangedEvent>(_ => UpdateStageRect());

            // Base cloth + skirt (fallback to base.png if base_cloth.png is absent)
            if (package.GetTexture("built/base_cloth.png") != null)
                AddFullCanvasLayer("built/base_cloth.png");
            else
                AddFullCanvasLayer("built/base.png");
            AddRectLayer("built/cloth_skirt.png", "cloth_skirt", package.LayerRects);

            // Eyes (base ball + lash/low + dynamic sprite override)
            eyeRBase = AddRectLayer("built/eye0_ball.png", "eye0_ball", package.LayerRects);
            eyeLBase = AddRectLayer("built/eye1_ball.png", "eye1_ball", package.LayerRects);
            AddRectLayer("built/eye0_low.png", "eye0_low", package.LayerRects);
            AddRectLayer("built/eye1_low.png", "eye1_low", package.LayerRects);
            AddRectLayer("built/eye0_lash.png", "eye0_lash", package.LayerRects);
            AddRectLayer("built/eye1_lash.png", "eye1_lash", package.LayerRects);
            AddRectLayer("built/eye0_crease.png", "eye0_crease", package.LayerRects);
            AddRectLayer("built/eye1_crease.png", "eye1_crease", package.LayerRects);

            eyeRSprite = AddSpriteHolder("eyes_closed_0");
            eyeLSprite = AddSpriteHolder("eyes_closed_1");
            mouthSprite = AddSpriteHolder("mouth_a");

            // 11 full-canvas expression overlays
            foreach (var ovName in package.OverlayNames)
            {
                var ov = AddFullCanvasLayer($"built/overlays/{ovName}.png");
                if (ov != null)
                {
                    ov.style.display = DisplayStyle.None;
                    overlayViews[ovName] = ov;
                }
            }

            ApplyExpressionVisuals();
        }

        private VisualElement AddFullCanvasLayer(string texPath)
        {
            var tex = package.GetTexture(texPath);
            if (tex == null) return null;
            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            el.style.position = Position.Absolute;
            el.style.left = 0;
            el.style.top = 0;
            el.style.width = Length.Percent(100);
            el.style.height = Length.Percent(100);
            el.style.backgroundImage = Background.FromTexture2D(tex);
            el.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            stageLayer.Add(el);
            return el;
        }

        private void UpdateStageRect()
        {
            if (RootView == null || stageLayer == null || package == null) return;
            float rw = RootView.resolvedStyle.width;
            float rh = RootView.resolvedStyle.height;
            if (rw <= 1f || rh <= 1f) return;
            float scale = Mathf.Min(rw / package.CanvasWidth, rh / package.CanvasHeight);
            float sw = package.CanvasWidth * scale;
            float sh = package.CanvasHeight * scale;
            stageLayer.style.width = sw;
            stageLayer.style.height = sh;
            stageLayer.style.left = (rw - sw) * 0.5f;
            stageLayer.style.top = (rh - sh) * 0.5f;
        }

        private VisualElement AddRectLayer(string texPath, string rectKey, Dictionary<string, Rect> dict)
        {
            var tex = package.GetTexture(texPath);
            if (tex == null || !dict.TryGetValue(rectKey, out var r)) return null;
            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            PositionByNormalizedRect(el, r);
            el.style.backgroundImage = Background.FromTexture2D(tex);
            el.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            stageLayer.Add(el);
            return el;
        }

        private VisualElement AddSpriteHolder(string rectKey)
        {
            var el = new VisualElement { pickingMode = PickingMode.Ignore };
            if (package.SpriteRects.TryGetValue(rectKey, out var r))
                PositionByNormalizedRect(el, r);
            el.style.display = DisplayStyle.None;
            stageLayer.Add(el);
            return el;
        }

        private void PositionByNormalizedRect(VisualElement el, Rect r)
        {
            el.style.position = Position.Absolute;
            el.style.left = Length.Percent(r.x / package.CanvasWidth * 100f);
            el.style.top = Length.Percent(r.y / package.CanvasHeight * 100f);
            el.style.width = Length.Percent(r.width / package.CanvasWidth * 100f);
            el.style.height = Length.Percent(r.height / package.CanvasHeight * 100f);
        }

        public void SetExpression(string expressionKey)
        {
            var next = string.IsNullOrEmpty(expressionKey) ? "normal" : expressionKey.ToLowerInvariant();
            if (next == currentExpression) return;
            currentExpression = next;
            ApplyExpressionVisuals();
        }

        public void SetVoiceAmplitude(float amplitude01) => externalAmp = Mathf.Clamp01(amplitude01);

        public void SetOverlay(string overlayName, bool active)
        {
            if (string.IsNullOrEmpty(overlayName)) return;
            if (active) activeOverlays.Add(overlayName);
            else activeOverlays.Remove(overlayName);
            if (overlayViews.TryGetValue(overlayName, out var view))
                view.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void ClearOverlays()
        {
            activeOverlays.Clear();
            foreach (var kv in overlayViews)
                kv.Value.style.display = DisplayStyle.None;
        }

        public void SetGaze(Vector2 normalizedGaze)
        {
            gazeOffset = new Vector2(Mathf.Clamp(normalizedGaze.x, -1f, 1f), Mathf.Clamp(normalizedGaze.y, -1f, 1f));
            ApplyGazeTransform();
        }

        private void ApplyGazeTransform()
        {
            var tx = new Translate(gazeOffset.x * 2.5f, -gazeOffset.y * 1.8f);
            if (eyeRBase != null) eyeRBase.style.translate = tx;
            if (eyeLBase != null) eyeLBase.style.translate = tx;
        }

        private void ApplyExpressionVisuals()
        {
            ClearOverlays();
            switch (currentExpression)
            {
                case "happy":
                case "smile":
                case "excited":
                    currentEyeState = "smile";
                    if (currentExpression == "excited") SetOverlay("sparkle_aura", true);
                    break;
                case "sad":
                case "worried":
                case "gloom":
                    currentEyeState = "sad";
                    if (currentExpression == "sad") SetOverlay("tears", true);
                    if (currentExpression == "worried") SetOverlay("sweat", true);
                    if (currentExpression == "gloom") SetOverlay("gloom", true);
                    break;
                case "surprise":
                case "shocked":
                    currentEyeState = "surprise";
                    SetOverlay("exclaim", true);
                    break;
                case "angry":
                    currentEyeState = "open";
                    SetOverlay("anger", true);
                    break;
                case "shy":
                    currentEyeState = "half";
                    SetOverlay("blush_heavy", true);
                    break;
                case "curious":
                    currentEyeState = "open";
                    SetOverlay("question", true);
                    break;
                case "sleepy":
                case "bored":
                    currentEyeState = "half";
                    break;
                default:
                    currentEyeState = "open";
                    break;
            }
            UpdateEyeDisplay(currentEyeState);
        }

        private void UpdateEyeDisplay(string eyeState)
        {
            if (eyeState == "open")
            {
                if (eyeRSprite != null) eyeRSprite.style.display = DisplayStyle.None;
                if (eyeLSprite != null) eyeLSprite.style.display = DisplayStyle.None;
                return;
            }

            SetSpriteFrame(eyeRSprite, $"built/sprites/eyes_{eyeState}_0.png");
            SetSpriteFrame(eyeLSprite, $"built/sprites/eyes_{eyeState}_1.png");
        }

        private void SetSpriteFrame(VisualElement holder, string texPath)
        {
            if (holder == null) return;
            var tex = package.GetTexture(texPath);
            if (tex == null)
            {
                holder.style.display = DisplayStyle.None;
                return;
            }
            holder.style.backgroundImage = Background.FromTexture2D(tex);
            holder.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            holder.style.display = DisplayStyle.Flex;
        }

        private void Update()
        {
            if (disposed || stageLayer == null) return;
            float now = Time.unscaledTime;

            // Gentle breathing + sway
            float breathY = Mathf.Sin(now * 2.1f) * 2.2f;
            float swayX = Mathf.Sin(now * 1.15f) * 1.0f;
            stageLayer.style.translate = new Translate(swayX, breathY);

            // Autonomous blink
            if (now >= nextBlinkTime && blinkStarted < 0f) blinkStarted = now;
            if (blinkStarted >= 0f)
            {
                float elapsed = now - blinkStarted;
                if (elapsed < 0.06f) UpdateEyeDisplay("half");
                else if (elapsed < 0.14f) UpdateEyeDisplay("closed");
                else if (elapsed < 0.20f) UpdateEyeDisplay("half");
                else
                {
                    blinkStarted = -1f;
                    nextBlinkTime = now + UnityEngine.Random.Range(2.4f, 4.6f);
                    UpdateEyeDisplay(currentEyeState);
                }
            }

            // Voice RMS / external TTS lip-sync
            float targetAmp = externalAmp >= 0f ? externalAmp : SampleVoiceRms();
            smoothAmp = Mathf.Lerp(smoothAmp, targetAmp, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
            string nextMouth = smoothAmp > 0.42f ? "mouth_a"
                : smoothAmp > 0.20f ? "mouth_o"
                : smoothAmp > 0.08f ? "mouth_a_half"
                : (currentExpression == "angry" ? "mouth_angry" : currentExpression == "sad" ? "mouth_sad" : "closed");

            if (nextMouth != currentMouthState)
            {
                currentMouthState = nextMouth;
                if (nextMouth == "closed")
                {
                    if (mouthSprite != null) mouthSprite.style.display = DisplayStyle.None;
                }
                else
                {
                    SetSpriteFrame(mouthSprite, $"built/sprites/{nextMouth}.png");
                }
            }
        }

        private float SampleVoiceRms()
        {
            if (voice == null || !voice.IsPlaying) return 0f;
            var src = voice.GetComponent<AudioSource>();
            if (src == null || !src.isPlaying) return 0f;
            src.GetOutputData(samples, 0);
            float sum = 0f;
            for (int i = 0; i < samples.Length; i++) sum += samples[i] * samples[i];
            return Mathf.Clamp01(Mathf.Sqrt(sum / samples.Length) * 4.5f);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            RootView?.RemoveFromHierarchy();
            package?.Dispose();
            package = null;
            if (this != null && gameObject != null) Destroy(gameObject);
        }

        private void OnDestroy() => Dispose();
    }
}
