using System.Collections.Generic;
using UnityEngine;

namespace RailwayRenaissance.Characters
{
    public enum SuiyueEmotion
    {
        Neutral = 0,
        Happy = 1,
        Surprised = 2,
        Worried = 3,
        Angry = 4,
        Pout = 5,
    }

    /// <summary>
    /// Drives Suiyue_Body's 16 facial BlendShapes: automatic natural blinking,
    /// smooth emotion presets, and vowel/RMS lip-sync for dialogue & 3D cutscenes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SuiyueFaceController : MonoBehaviour
    {
        [SerializeField] SkinnedMeshRenderer targetMesh;
        [SerializeField] bool autoBlink = true;
        [SerializeField] float minBlinkInterval = 2.4f;
        [SerializeField] float maxBlinkInterval = 5.2f;
        [SerializeField] float blinkDuration = 0.14f;
        [SerializeField] SuiyueEmotion currentEmotion = SuiyueEmotion.Neutral;
        [SerializeField] float emotionLerpSpeed = 8f;
        [SerializeField] bool idleExpressionMotion;
        [Header("Gaze (painted iris moves inside the sclera)")]
        [SerializeField] float gazeRangeXMm = 4.5f;
        [SerializeField] float gazeRangeYMm = 2.6f;
        [SerializeField] float gazeSpeed = 16f;

        readonly Dictionary<string, int> shapeIndices = new Dictionary<string, int>(16);
        readonly float[] currentWeights = new float[16];
        readonly float[] targetWeights = new float[16];

        static readonly string[] ShapeNames =
        {
            "Blink", "Blink_L", "Blink_R", "Eye_Smile", "Eye_Wide",
            "Brow_Up", "Brow_Angry", "Brow_Sad",
            "Mouth_A", "Mouth_I", "Mouth_U", "Mouth_E", "Mouth_O",
            "Mouth_Smile", "Mouth_Sad", "Mouth_Pout",
        };

        // UV per millimetre of each eye tile (from tools/character_assets/eye_layers/iris_gaze.json)
        static readonly Vector2 UvPerMmRight = new Vector2(0.01078f, 0.02156f);
        static readonly Vector2 UvPerMmLeft = new Vector2(0.01004f, 0.02008f);
        static readonly int GazeRId = Shader.PropertyToID("_GazeR");
        static readonly int GazeLId = Shader.PropertyToID("_GazeL");
        const int EyeMaterialIndex = 1;

        MaterialPropertyBlock gazeBlock;
        Vector2 gazeTarget;
        Vector2 gazeCurrent;

        float nextBlinkTime;
        float blinkTimer = -1f;
        float lipSyncLevel;

        void Awake()
        {
            CacheShapes();
            ScheduleNextBlink();
        }

        void OnValidate()
        {
            if (targetMesh == null) targetMesh = GetComponentInChildren<SkinnedMeshRenderer>(true);
        }

        public void BindMesh(SkinnedMeshRenderer smr)
        {
            targetMesh = smr;
            CacheShapes();
        }

        public void EnableIdleExpressionMotion() => idleExpressionMotion = true;

        public void BlinkOnce() => blinkTimer = 0f;

        /// <summary>Look direction in -1..1 (x: toward +picture-right, y: up); the iris glides there.</summary>
        public void SetGaze(Vector2 gaze) => gazeTarget = new Vector2(Mathf.Clamp(gaze.x, -1f, 1f), Mathf.Clamp(gaze.y, -1f, 1f));

        public Vector2 CurrentGaze => gazeCurrent;

        void ApplyGaze(float dt)
        {
            if (targetMesh == null || targetMesh.sharedMaterials.Length <= EyeMaterialIndex) return;
            gazeCurrent = Vector2.Lerp(gazeCurrent, gazeTarget, 1f - Mathf.Exp(-gazeSpeed * dt));
            if (gazeBlock == null) gazeBlock = new MaterialPropertyBlock();
            targetMesh.GetPropertyBlock(gazeBlock, EyeMaterialIndex);
            var mm = new Vector2(gazeCurrent.x * gazeRangeXMm, gazeCurrent.y * gazeRangeYMm);
            gazeBlock.SetVector(GazeRId, new Vector4(mm.x * UvPerMmRight.x, mm.y * UvPerMmRight.y, 0f, 0f));
            gazeBlock.SetVector(GazeLId, new Vector4(mm.x * UvPerMmLeft.x, mm.y * UvPerMmLeft.y, 0f, 0f));
            targetMesh.SetPropertyBlock(gazeBlock, EyeMaterialIndex);
        }

        void CacheShapes()
        {
            shapeIndices.Clear();
            if (targetMesh == null) targetMesh = GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (targetMesh == null || targetMesh.sharedMesh == null) return;

            var mesh = targetMesh.sharedMesh;
            for (int i = 0; i < ShapeNames.Length; i++)
            {
                shapeIndices[ShapeNames[i]] = mesh.GetBlendShapeIndex(ShapeNames[i]);
            }
        }

        public void SetEmotion(SuiyueEmotion emotion)
        {
            currentEmotion = emotion;
            System.Array.Clear(targetWeights, 0, targetWeights.Length);

            switch (emotion)
            {
                case SuiyueEmotion.Happy:
                    SetTarget("Eye_Smile", 44f);
                    SetTarget("Brow_Up", 8f);
                    SetTarget("Mouth_Smile", 66f);
                    break;
                case SuiyueEmotion.Surprised:
                    SetTarget("Eye_Wide", 85f);
                    SetTarget("Brow_Up", 85f);
                    SetTarget("Mouth_O", 75f);
                    break;
                case SuiyueEmotion.Worried:
                    SetTarget("Brow_Sad", 80f);
                    SetTarget("Mouth_Sad", 65f);
                    break;
                case SuiyueEmotion.Angry:
                    SetTarget("Brow_Angry", 90f);
                    SetTarget("Mouth_Sad", 45f);
                    break;
                case SuiyueEmotion.Pout:
                    SetTarget("Brow_Angry", 35f);
                    SetTarget("Mouth_Pout", 88f);
                    break;
            }
        }

        public void SetLipSyncRms(float rms)
        {
            lipSyncLevel = Mathf.Clamp01(rms * 4.5f) * 85f;
        }

        public void SetMouthVowels(float a, float i, float u, float e, float o)
        {
            SetTarget("Mouth_A", Mathf.Clamp(a, 0f, 100f));
            SetTarget("Mouth_I", Mathf.Clamp(i, 0f, 100f));
            SetTarget("Mouth_U", Mathf.Clamp(u, 0f, 100f));
            SetTarget("Mouth_E", Mathf.Clamp(e, 0f, 100f));
            SetTarget("Mouth_O", Mathf.Clamp(o, 0f, 100f));
        }

        void SetTarget(string name, float weight)
        {
            for (int i = 0; i < ShapeNames.Length; i++)
            {
                if (ShapeNames[i] == name)
                {
                    targetWeights[i] = weight;
                    return;
                }
            }
        }

        void ScheduleNextBlink()
        {
            nextBlinkTime = Time.time + Random.Range(minBlinkInterval, maxBlinkInterval);
        }

        void LateUpdate()
        {
            if (targetMesh == null || targetMesh.sharedMesh == null) return;
            if (shapeIndices.Count == 0) CacheShapes();

            float dt = Time.deltaTime;
            ApplyGaze(dt);
            float blinkWeight = 0f;

            if (autoBlink || blinkTimer >= 0f)
            {
                if (blinkTimer < 0f && currentEmotion != SuiyueEmotion.Happy && Time.time >= nextBlinkTime)
                {
                    blinkTimer = 0f;
                }
                if (blinkTimer >= 0f)
                {
                    blinkTimer += dt;
                    float half = blinkDuration * 0.45f;
                    if (blinkTimer <= half)
                    {
                        blinkWeight = Mathf.SmoothStep(0f, 100f, blinkTimer / half);
                    }
                    else if (blinkTimer <= blinkDuration)
                    {
                        blinkWeight = Mathf.SmoothStep(100f, 0f, (blinkTimer - half) / (blinkDuration - half));
                    }
                    else
                    {
                        blinkTimer = -1f;
                        ScheduleNextBlink();
                    }
                }
            }

            for (int i = 0; i < ShapeNames.Length; i++)
            {
                if (!shapeIndices.TryGetValue(ShapeNames[i], out int idx) || idx < 0) continue;

                float desired = targetWeights[i];
                if (i == 0) desired = Mathf.Max(desired, blinkWeight); // Blink
                else if (i == 8 && lipSyncLevel > desired) desired = lipSyncLevel; // Mouth_A RMS fallback
                if (idleExpressionMotion && currentEmotion == SuiyueEmotion.Neutral)
                {
                    float idle = 0.5f + 0.5f * Mathf.Sin(Time.time * 1.15f);
                    if (i == 3) desired = Mathf.Max(desired, 3f * idle);
                    if (i == 5) desired = Mathf.Max(desired, 2f * idle);
                    if (i == 13) desired = Mathf.Max(desired, 7f * idle);
                }

                currentWeights[i] = i == 0 ? desired
                    : Mathf.Lerp(currentWeights[i], desired, 1f - Mathf.Exp(-emotionLerpSpeed * dt));
                targetMesh.SetBlendShapeWeight(idx, currentWeights[i]);
            }
        }
    }
}
