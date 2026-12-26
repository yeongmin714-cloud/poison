// [631차 — 신규 2종 씬 캡처] 배치 오프스크린 촬영 — 스켈레톤 보행·유령 부양의 육안 증거 수집.
// 사용: Unity.exe -batchmode -projectPath <proj> -executeMethod Probe631SceneCapture.Run -logFile TestOutput/probe631_scene.log
// 산출: TestOutput/captures631c/*.png + TestOutput/probe631_scene_report.txt
// ⚠ 배치 함정 계약: ScreenCapture API는 배치모드에서 무출력(631차 실측) — 금지.
//   본 프로브는 RenderTexture 오프스크린 렌더(cam.targetTexture + cam.Render + ReadPixels)만 사용한다.
// 구조: Probe631Capture 계승 — 단, Play 모드 상태머신 대신 편집모드 단일 패스(배치 안정성·결정론).
//   스켈레톤은 AnimationMode 샘플링으로 보행 프레임을 고정하고, 유령은 GhostFloatController
//   순수 함수(ApplyPose)로 부양 위상 3샘플을 배치한다. 게임 씬·에셋 무변경(임시 신규 씬, 미저장).
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ProjectName.Systems;

public static class Probe631SceneCapture
{
    const string RawRoot = "Assets/VARCOMonsterModels_Raw";
    const string SkeletonGlb = RawRoot + "/Skeleton631/Skeleton631.glb";  // 631차: 리그본체(캐리어 삭제 후)
    const string ClipDir = "Assets/Resources/Animation/MonsterClips";
    // 촬영 상태 세트: (상태명, 샷 수)
    static readonly (string state, int shots)[] SkelStates = { ("Walk", 4), ("Run", 4), ("SwordAttack", 4), ("Idle", 2) };
    const string GhostGlb = RawRoot + "/Ghost631/Ghost631.glb";
    const string OutDir = "TestOutput/captures631c";
    const string ReportPath = "TestOutput/probe631_scene_report.txt";
    const int W = 1280, H = 720;
    const int SkeletonShots = 4;   // 보행 클립 4분위 샘플
    const int GhostShots = 3;      // 부양 위상 3샘플(0, 1/3, 2/3 주기)

    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"=== Probe631 신규 2종 씬 캡처 ({System.DateTime.Now:HH:mm:ss}) — RT {W}x{H} 오프스크린 ===");
        int files = 0;
        string fail = null;

        // 임시 신규 씬(기본 GameObject 세트 = Main Camera + Directional Light) — 저장하지 않는다.
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var cam = Camera.main;
        if (cam == null)
        {
            var camGo = new GameObject("CaptureCamera") { tag = "MainCamera" };
            cam = camGo.AddComponent<Camera>();
        }
        if (Object.FindObjectOfType<Light>() == null)
        {
            var lightGo = new GameObject("CaptureLight");
            var li = lightGo.AddComponent<Light>();
            li.type = LightType.Directional;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        // ── 1) 스켈레톤: 추출 .asset 클립 다중 상태 촬영(측면) ──
        AnimationMode.StartAnimationMode();
        try
        {
            var skelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SkeletonGlb);
            if (skelPrefab == null)
            {
                fail = "스켈레톤 GLB 미로드: " + SkeletonGlb;
                sb.AppendLine("[스킵] " + fail);
            }
            else
            {
                var skel = (GameObject)Object.Instantiate(skelPrefab);
                skel.name = "Capture_Skeleton";
                foreach (var (state, shots) in SkelStates)
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{ClipDir}/Skeleton631_{state}.asset");
                    if (clip == null) { sb.AppendLine($"[스킵] {state} 클립 미로드"); continue; }
                    sb.AppendLine($"[스켈레톤:{state}] clip={clip.name} len={clip.length:F2}s shots={shots}");
                    for (int s = 0; s < shots; s++)
                    {
                        float time = (s + 0.5f) / shots * clip.length;
                        AnimationMode.SampleAnimationClip(skel, clip, time);
                        var b = CombinedBounds(skel);
                        skel.transform.position += Vector3.down * b.min.y; // 접지 보정
                        b = CombinedBounds(skel);
                        Frame(cam, b.center, b.size.y);
                        files += CaptureOffscreen(cam, $"{OutDir}/skeleton631_{state.ToLower()}_{s:D2}.png");
                        sb.AppendLine($"  shot{s}: t={time:F2}s boundsH={b.size.y:F2}");
                    }
                }
                Object.DestroyImmediate(skel);
            }
        }
        finally
        {
            AnimationMode.EndSampling();
            AnimationMode.StopAnimationMode();
        }

        // ── 2) 유령: GhostFloatController 부착 + 부양 위상 3샘플 촬영 ──
        var ghostPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GhostGlb);
        if (ghostPrefab == null)
        {
            fail = fail ?? "유령 GLB 미로드: " + GhostGlb;
            sb.AppendLine("[스킵] 유령 GLB 미로드");
        }
        else
        {
            var ghost = (GameObject)Object.Instantiate(ghostPrefab);
            ghost.name = "Capture_Ghost";
            var floatCtl = ghost.AddComponent<GhostFloatController>();
            var gb = CombinedBounds(ghost);
            ghost.transform.position += Vector3.down * gb.min.y; // 접지 기준
            float period = Mathf.Max(floatCtl.BobPeriod, 0.01f);
            sb.AppendLine($"[유령] {Path.GetFileName(GhostGlb)} amp={floatCtl.BobAmplitude:F3}m period={period:F2}s shots={GhostShots}(ApplyPose 위상 샘플)");
            for (int s = 0; s < GhostShots; s++)
            {
                float time = s * period / 3f;
                floatCtl.ApplyPose(time); // 순수 함수 경로 — 런타임 Update 불요
                var b = CombinedBounds(ghost);
                Frame(cam, b.center, b.size.y);
                files += CaptureOffscreen(cam, $"{OutDir}/ghost631_float_{s:D2}.png");
                sb.AppendLine($"  shot{s}: t={time:F2}s dy={floatCtl.EvaluateOffsetY(time):+0.000;-0.000}m yaw={floatCtl.EvaluateYawDeg(time):+0.0;-0.0}deg");
            }
            Object.DestroyImmediate(ghost);
        }

        sb.AppendLine($"captures={files}");
        sb.AppendLine(files > 0 ? "DONE_PROBE631_SCENE" : "FAILED_PROBE631_SCENE" + (fail != null ? $" ({fail})" : ""));
        File.WriteAllText(ReportPath, sb.ToString());
        Debug.Log("[PROBE-631-SCENE] 완료 — captures=" + files);
        EditorApplication.Exit(files > 0 ? 0 : 2);
    }

    // 대상 바운딩에 맞춘 측면(-Z) 프레이밍 — 631Capture 측면 촬영 계승.
    static void Frame(Camera cam, Vector3 center, float height)
    {
        float d = height * 2.4f + 0.6f;
        cam.transform.position = center + new Vector3(0f, height * 0.08f, -d);
        cam.transform.LookAt(center);
    }

    static Bounds CombinedBounds(GameObject go)
    {
        var rends = go.GetComponentsInChildren<Renderer>();
        var b = rends[0].bounds;
        foreach (var r in rends.Skip(1)) b.Encapsulate(r.bounds);
        return b;
    }

    // 배치모드 오프스크린 캡처 — RT 렌더 + ReadPixels (ScreenCapture는 배치에서 무출력 실측 — 631 원전 계승)
    static int CaptureOffscreen(Camera cam, string relPath)
    {
        var rt = new RenderTexture(W, H, 24);
        var prevTarget = cam.targetTexture;
        var prevActive = RenderTexture.active;
        try
        {
            cam.targetTexture = rt;
            RenderTexture.active = rt;
            cam.Render();
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            File.WriteAllBytes(relPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            return 1;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[PROBE-631-SCENE] 캡처 실패 " + relPath + " — " + e.Message);
            return 0;
        }
        finally
        {
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            Object.DestroyImmediate(rt);
        }
    }
}
