#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>A build to play directly: tools/compile/play_20261120. Never touches 发行/ or 中转站/.</summary>
public static class PlayBuild
{
    public static void Batch()
    {
        string[] scenes = Array.ConvertAll(Array.FindAll(EditorBuildSettings.scenes, s => s.enabled), s => s.path);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, locationPathName = "tools/compile/play_20261120/RailwayRenaissance.exe", target = BuildTarget.StandaloneWindows64, options = BuildOptions.None });
        if (report.summary.result != BuildResult.Succeeded) throw new Exception("Play build failed: " + report.summary.result);
        Debug.Log("PLAY_BUILD_OK " + report.summary.totalSize);
    }
}
#endif
