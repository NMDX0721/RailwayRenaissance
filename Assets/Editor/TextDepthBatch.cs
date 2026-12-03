using UnityEditor;
using UnityEditor.SceneManagement;

// Batch wrapper: depth-tested text material on every world TextMesh in the graded scene, then save. Batch: TextDepthBatch.Run
public static class TextDepthBatch
{
    public static void Run() { EditorSceneManager.OpenScene(AtoLineClosedLoop.GradedScenePath); AtoTextDepth.Apply(); EditorSceneManager.MarkAllScenesDirty(); EditorSceneManager.SaveOpenScenes(); EditorApplication.Exit(0); }
}
