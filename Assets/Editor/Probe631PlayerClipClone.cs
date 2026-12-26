// [631차 — 0pt 클립 회수] 기존 과금 클립(인간형 시맨틱 템플릿 공유)을 해골 리그용으로 클론.
// 근거: 627차 실측 — 같은 VARCO 인간형 시맨틱 템플릿(23본 표준명) 리그 간 GLB/FBX 클립 무매핑 직결.
//   Run  = ShadowAssassin_jog_looping (614차 풍성화 세트 — VARCO 인간형 jog)
//   공격 = sword_swing17 (275차 검4타 — VARCOCombatClips 기존 과금분)
// 검증은 Probe631LiftAudit이 담당 — lift 게이트 실패 시에만 VARCO 재베이크(10pt/클립)로 전환.
// 사용: Unity.exe -batchmode -projectPath <proj> -executeMethod Probe631PlayerClipClone.Run -logFile TestOutput/probe631_clone.log
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class Probe631PlayerClipClone
{
    const string OutDir = "Assets/Resources/Animation/MonsterClips";
    const string ReportPath = "TestOutput/probe631_clone_report.txt";

    // (출력명, 소스 FBX, 루프)
    static readonly (string outName, string srcFbx, bool loop)[] Sources =
    {
        ("Skeleton631_Run", "Assets/VARCOMonsterAnims_Raw/ShadowAssassin_jog_looping.fbx", true),
        ("Skeleton631_SwordAttack", "Assets/VARCOCombatClips/sword_swing17_f12225fa.fbx", false),
    };

    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"=== Probe631 0pt 클립 클론 ({System.DateTime.Now:HH:mm:ss}) ===");
        Directory.CreateDirectory(OutDir);
        int cloned = 0;
        foreach (var (outName, srcFbx, loop) in Sources)
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(srcFbx).OfType<AnimationClip>().ToList();
            if (clips.Count == 0) { sb.AppendLine($"[미로드] {srcFbx}"); continue; }
            var src = clips[0];
            var clone = Object.Instantiate(src);
            clone.name = outName;
            var settings = AnimationUtility.GetAnimationClipSettings(clone);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clone, settings);
            string outPath = $"{OutDir}/{outName}.asset";
            AssetDatabase.CreateAsset(clone, outPath);
            var bindings = AnimationUtility.GetCurveBindings(clone);
            sb.AppendLine($"[클론] {outName}.asset ← {System.IO.Path.GetFileName(srcFbx)} len={clone.length:F2}s bindings={bindings.Length} loop={loop}");
            cloned++;
        }
        AssetDatabase.SaveAssets();
        sb.AppendLine(cloned == Sources.Length ? $"DONE_PROBE631_CLONE ({cloned}/{Sources.Length})" : $"PARTIAL_PROBE631_CLONE ({cloned}/{Sources.Length})");
        System.IO.File.WriteAllText(ReportPath, sb.ToString());
        Debug.Log("[PROBE-631-CLONE] 완료 — " + ReportPath);
        EditorApplication.Exit(cloned == Sources.Length ? 0 : 1);
    }
}
