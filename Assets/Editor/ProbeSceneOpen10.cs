using System.Diagnostics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 진단전용·에디터전용 배치 프로브 — Test_10 씬 오픈 병목 실측 (batchmode -executeMethod)
// 사용: Unity.exe -batchmode -projectPath C:\Unity\code -executeMethod ProbeSceneOpen10.Run -logFile C:\temp\probe_scene10.log
public static class ProbeSceneOpen10
{
    public static void Run()
    {
        var sw = Stopwatch.StartNew();
        var scene = EditorSceneManager.OpenScene(
            "Assets/Scenes/TestScenes/Test_10_TerritoryCombat.unity", OpenSceneMode.Single);
        sw.Stop();

        var rootObjs = scene.GetRootGameObjects();
        int total = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None).Length;

        UnityEngine.Debug.Log($"[ProbeSceneOpen10] OK path={scene.path} rootObjects={rootObjs.Length} allObjects={total} openMs={sw.ElapsedMilliseconds}");
        EditorApplication.Exit(0);
    }
}
