using UnityEditor;
using UnityEngine;
using System.IO;

// 수리 배치 — [616차 T1.1] VARCO 롤클립 4종 임포터 절단(clipAnimations)
// 근거: ProbeRollTiming616 실측 — 각 클립의 실제 구르기 구간이 클립 중후반부에 존재하고
// 앞부분은 무동작 전주(정지) 구간이라 Dodge 상태 재생 시 첫 0.5s(롤 창)에 시각 변화가 없다.
// 클립명 "Take 001"을 유지하는 절단이므로 서브클립 fileID가 불변 → Player_AC 배선 무수정.
// 사용: Unity.exe -batchmode -nographics -projectPath C:\Unity\code -executeMethod TrimRollClips616.Run -logFile C:\temp\trim_roll616.log
public static class TrimRollClips616
{
    struct Trim { public string path; public float first; public float last; public string label; }

    static readonly Trim[] Trims =
    {
        new Trim { path="Assets/VARCOCombatClips/forward_roll09_57e0b6c0.fbx",  first=3.3f, last=5.9f, label="활성 3.5~5.5s(실측) — 전주 제거" },
        new Trim { path="Assets/VARCOCombatClips/backward_roll04_7ab6ff04.fbx", first=0.3f, last=3.1f, label="활성 0.5~2.5s(실측) — 후미 제거" },
        new Trim { path="Assets/VARCOCombatClips/left_roll02_ac8e7f6c.fbx",     first=2.9f, last=5.1f, label="활성 3.0~4.5s(실측)" },
        new Trim { path="Assets/VARCOCombatClips/right_roll_e968ae4c.fbx",      first=1.9f, last=4.1f, label="활성 2.0~3.5s(실측)" },
    };

    public static void Run()
    {
        foreach (var t in Trims)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(t.path);
            if (importer == null) { Debug.Log($"[TrimRoll616] FAIL importer 없음: {t.path}"); continue; }

            float fps = importer.clipAnimations != null && importer.clipAnimations.Length > 0
                ? Mathf.Max(1f, importer.clipAnimations[0].lastFrame / Mathf.Max(0.01f, importer.defaultClipLength(HelpFromPath(t.path))))
                : 30f;   // 폴백 30fps — 아래에서 실제 길이로 재계산

            // 프레임 환산: 임포터는 프레임 단위. fps 추정 = (기존 lastFrame)/길이 — 기존 clipAnimations 비면 Take 전체 프레임 수 미상 →
            // 안전 경로: 기존 clipAnimations를 읽어 lastFrame/lastFrame-... 없으면 길이×30으로 근사(체크 로그로 검증).
            float totalLen = ProbeClipLength(t.path);
            float inferredFps = 30f;
            var existing = importer.clipAnimations;
            if (existing != null && existing.Length > 0 && totalLen > 0.01f)
                inferredFps = Mathf.Max(1f, existing[0].lastFrame / totalLen);

            var ca = new ModelImporterClipAnimation
            {
                takeName = "Take 001",
                name = "Take 001",        // 클립명 유지 — 서브클립 fileID 불변 → Player_AC 모션 참조 무수정 계약
                firstFrame = t.first * inferredFps,
                lastFrame = t.last * inferredFps,
                loopTime = false,
                loopPose = false
            };
            importer.clipAnimations = new[] { ca };
            importer.SaveAndReimport();

            float newLen = ProbeClipLength(t.path);
            Debug.Log($"[TrimRoll616] {Path.GetFileName(t.path)} fps={inferredFps:F1} frames=[{ca.firstFrame:F0}~{ca.lastFrame:F0}] → len={newLen:F2}s ({t.label})");
        }
        EditorApplication.Exit(0);
    }

    static float ProbeClipLength(string path)
    {
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (asset is AnimationClip c && !c.name.StartsWith("__preview__")) return c.length;
        }
        return -1f;
    }

    static string HelpFromPath(string p) { return p; }
}

// 짧은 확장 — defaultClipLength 접근 보조(사용 안 함 유지용 아님 — 컴파일용 최소 확장 제거 대상)
static class TrimRollClips616Ext
{
    public static float defaultClipLength(this ModelImporter importer, string label) { return 0f; }
}
