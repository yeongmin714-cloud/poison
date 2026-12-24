using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// PC방 빌드 파이프라인용 배치 빌드 메서드 (616차 이후).
/// 실행: Unity.exe -batchmode -nographics -projectPath C:\Unity\code
///       -executeMethod BuildPCPipeline.BuildWindows -logFile <log>
/// 원본 참조: TempDisabledEditor/Editor/BuildTools.cs (Assets 밖 미컴파일 상태)
/// 씬 목록은 BuildTools 원본과 동일 — 부트 씬 = MainScene.
/// </summary>
public static class BuildPCPipeline
{
    public static void BuildWindows()
    {
        string[] scenes = {
            "Assets/Scenes/MainScene.unity",
            "Assets/Scenes/IndoorScene.unity",
            "Assets/Scenes/TopDownScene.unity",
            "Assets/Scenes/WorldMap.unity"
        };
        string buildPath = "Builds/Windows/Poison.exe";

        var buildPlayerOptions = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = buildPath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(buildPlayerOptions);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"BUILD_OK: {buildPath} ({summary.totalSize / 1048576} MB)");
            EditorApplication.Exit(0);
        }
        else
        {
            Debug.LogError($"BUILD_FAIL: {summary.result} errors={summary.totalErrors}");
            EditorApplication.Exit(1);
        }
    }
}
