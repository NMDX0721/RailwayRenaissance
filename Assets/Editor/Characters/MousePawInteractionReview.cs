using System;
using System.IO;
using System.Linq;
using System.Reflection;
using RailwayRenaissance.Cab;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class MousePawInteractionReview
{
    const string Pending = "MousePawInteractionReview.Pending";
    const string Output = "Library/MousePawInteractionReview";

    static MousePawInteractionReview()
    {
        if (SessionState.GetBool(Pending, false)) EditorApplication.update += Review;
    }

    public static void Batch()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/WufengCorridor_V1.unity");
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }

    static void Review()
    {
        if (!Application.isPlaying || Time.frameCount < 8) return;
        EditorApplication.update -= Review;
        SessionState.EraseBool(Pending);
        try
        {
            var views = UnityEngine.Object.FindFirstObjectByType<AtoCameraViews>();
            var paws = UnityEngine.Object.FindFirstObjectByType<MousePaws>();
            var step = typeof(MousePaws).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
            var cam = Camera.main;
            Directory.CreateDirectory(Output);

            Inspect(AtoCameraViews.MouseFirst + 1, grip =>
                grip.toy is MouseToggleToy && grip.toy.name == "Leaf_Hinge", "door");
            Inspect(AtoCameraViews.MouseFirst + 2, grip =>
                grip.toy is MouseToggleToy && grip.toy.name == "Curtain", "curtain");

            void Inspect(int view, Func<MouseGrip, bool> select, string name)
            {
                views.Show(view);
                var grip = MouseGrip.All.Where(select).OrderBy(candidate =>
                    Vector3.Distance(candidate.GripPoint, cam.transform.position)).First();
                Vector3 eyeDirection = (cam.transform.position - grip.GripPoint).normalized;
                var toy = (MouseToggleToy)grip.toy;
                float closed = toy.value;
                toy.Set(!toy.on);
                for (int i = 0; i < 12; i++) toy.Step(.02f);
                if (Mathf.Abs(toy.value - closed) < .12f) throw new Exception(name + " did not move");
                Vector3 handle = grip.GripPoint;
                Vector3 eye = handle + eyeDirection * .089f + cam.transform.right * -.031f + Vector3.up * .020f;
                cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(handle - eye - Vector3.up * .009f));
                MousePaws.EndWork();
                for (int i = 0; i < 32; i++) step.Invoke(paws, null);
                var right = cam.transform.Find("Mouse_Paws/Paw_Right");
                var skin = right.GetComponent<SkinnedMeshRenderer>();
                var original = Resources.Load<RailwayRenaissance.Characters.PawSet>("World/TuanziPaws");
                if (skin.sharedMesh != original.originalRight.mesh || skin.sharedMaterial != original.material)
                    throw new Exception("Paw renderer did not use original model geometry and material");
                if (skin.bones.Length != 4 || !right.Find("Elbow surface") || skin.sharedMesh.vertexCount < 10000)
                    throw new Exception("Missing rounded arm geometry or elbow surface joint");
                var shoulder = right.Find("Shoulder");
                var elbow = right.Find("Elbow");
                var wrist = right.Find("Wrist");
                CaptureSkinPose(cam, $"{Output}/{name}-released.png");
                float rest = skin.GetBlendShapeWeight(0);
                float peakWrist = 0f;
                float leastElbow = 180f, peakElbow = 0f;
                for (int i = 0; i < 24; i++)
                {
                    MouseToyInput.PresentGrip(grip, toy.value, 0f);
                    step.Invoke(paws, null);
                    if (Mathf.Abs(Vector3.Distance(shoulder.position, elbow.position) - original.originalRight.upper) > .0002f ||
                        Mathf.Abs(Vector3.Distance(elbow.position, wrist.position) - original.originalRight.forearm) > .0002f)
                        throw new Exception("Paw limb changed length");
                    Vector3 upper = elbow.position - shoulder.position;
                    Vector3 lower = wrist.position - elbow.position;
                    float elbowBend = Vector3.Angle(upper, lower);
                    float wristBend = Vector3.Angle(lower, wrist.forward);
                    leastElbow = Mathf.Min(elbowBend, leastElbow);
                    peakElbow = Mathf.Max(elbowBend, peakElbow);
                    peakWrist = Mathf.Max(wristBend, peakWrist);
                    if (elbowBend < 17f || elbowBend > 109f || wristBend > 33f)
                        throw new Exception($"Paw joint exceeded range: elbow={elbowBend:F1}, wrist={wristBend:F1}");
                }
                float gripWeight = skin.GetBlendShapeWeight(grip.PinchGrip ? 1 : 0);
                if (gripWeight < 25f) throw new Exception(name + " did not activate original-mesh grip");
                CaptureSkinPose(cam, $"{Output}/{name}.png");
                MousePaws.EndWork();
                for (int i = 0; i < 32; i++) step.Invoke(paws, null);
                if (Mathf.Abs(rest - skin.GetBlendShapeWeight(0)) > 5f || skin.GetBlendShapeWeight(1) > 5f)
                    throw new Exception(name + " did not release paw");
                Debug.Log($"MOUSE_ORIGINAL_PAW_OK {name} weight={gripWeight:F1} shoulderToTip={(original.originalRight.upper + original.originalRight.forearm + original.originalRight.tip):F4}m elbow={leastElbow:F1}..{peakElbow:F1} wristMax={peakWrist:F1}");
            }

            views.Show(5);
            step.Invoke(paws, null);
            if (cam.transform.Find("Mouse_Paws").gameObject.activeSelf) throw new Exception("Paws visible as person");
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    // The review advances several pose samples in one frame. Bake each shot so the renderer
    // does not reuse the first skinning result of that frame for all subsequent camera renders.
    static void CaptureSkinPose(Camera camera, string path)
    {
        var originals = camera.transform.Find("Mouse_Paws").GetComponentsInChildren<SkinnedMeshRenderer>();
        var copies = new GameObject[originals.Length];
        var meshes = new Mesh[originals.Length];
        try
        {
            for (int i = 0; i < originals.Length; i++)
            {
                var skin = originals[i];
                var mesh = meshes[i] = new Mesh();
                skin.BakeMesh(mesh);
                var copy = copies[i] = new GameObject("Captured paw skin");
                copy.transform.SetParent(skin.transform, false);
                copy.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = copy.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = skin.sharedMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                skin.enabled = false;
            }
            AtoLightReview.Shoot(camera, path);
        }
        finally
        {
            for (int i = 0; i < originals.Length; i++)
            {
                originals[i].enabled = true;
                UnityEngine.Object.DestroyImmediate(copies[i]);
                UnityEngine.Object.DestroyImmediate(meshes[i]);
            }
        }
    }
}
