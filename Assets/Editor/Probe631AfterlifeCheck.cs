// [631차 — 이계 배선 EditMode 검증] AfterlifeEnemy 시각 종류 분기 + 리소스 체인 확인.
// 근거: 편집 모드에서 Start 미실행 — BuildVisual을 리플렉션으로 직호출(프로브 전용, 프로덕션 무영향).
// 사용: Unity.exe -batchmode -projectPath <proj> -executeMethod Probe631AfterlifeCheck.Run -logFile TestOutput/probe631_afterlife.log
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class Probe631AfterlifeCheck
{
    const string ReportPath = "TestOutput/probe631_afterlife_report.txt";

    public static void Run()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"=== Probe631 이계 배선 검증 ({System.DateTime.Now:HH:mm:ss}) ===");
        bool allOk = true;

        // 1) 리소스 체인 — Resources 경로 3종
        var skel = Resources.Load<GameObject>("Models/UserProvided/VARCO_Skeleton631");
        var ghost = Resources.Load<GameObject>("Models/UserProvided/VARCO_Ghost631");
        var ctrl = Resources.Load<RuntimeAnimatorController>("Animation/Controllers/Skeleton631_AC");
        sb.AppendLine($"[리소스] VARCO_Skeleton631={(skel != null ? "OK" : "누락")} VARCO_Ghost631={(ghost != null ? "OK" : "누락")} Skeleton631_AC={(ctrl != null ? "OK" : "누락")}");
        allOk &= skel != null && ghost != null && ctrl != null;

        // 2) 스켈레톤 분기 — BuildVisual 후 GLB 자식 + Animator 부착 확인
        var goS = new GameObject("Check_Skeleton");
        var enemyS = goS.AddComponent<ProjectName.Systems.AfterlifeEnemy>();
        enemyS.SetVisualKind(ProjectName.Systems.AfterlifeEnemy.AfterlifeVisualKind.Skeleton);
        InvokeBuildVisual(enemyS);
        var visS = goS.transform.Find("Skeleton631_Visual");
        var animS = visS != null ? visS.GetComponent<Animator>() : null;
        bool skelOk = visS != null && animS != null && animS.runtimeAnimatorController == ctrl;
        sb.AppendLine($"[스켈레톤] GLB비주얼={(visS != null ? "OK" : "누락")} 컨트롤러바인딩={(skelOk ? "OK" : "불일치")}");
        allOk &= skelOk;
        Object.DestroyImmediate(goS);

        // 3) 유령 분기 — GLB 자식 + GhostFloatController 부착 확인
        var goG = new GameObject("Check_Ghost");
        var enemyG = goG.AddComponent<ProjectName.Systems.AfterlifeEnemy>();
        enemyG.SetVisualKind(ProjectName.Systems.AfterlifeEnemy.AfterlifeVisualKind.Ghost);
        InvokeBuildVisual(enemyG);
        var visG = goG.transform.Find("Ghost631_Visual");
        var flt = visG != null ? visG.GetComponent<ProjectName.Systems.GhostFloatController>() : null;
        bool ghostOk = visG != null && flt != null;
        sb.AppendLine($"[유령] GLB비주얼={(visG != null ? "OK" : "누락")} GhostFloatController={(flt != null ? "OK" : "누락")}");
        allOk &= ghostOk;
        Object.DestroyImmediate(goG);

        // 4) 기존 프리미티브 폴백 — Default kind는 캡슐 비주얼 유지(계약 무손상)
        var goD = new GameObject("Check_Default");
        var enemyD = goD.AddComponent<ProjectName.Systems.AfterlifeEnemy>();
        InvokeBuildVisual(enemyD);
        bool fallbackOk = goD.GetComponentInChildren<MeshRenderer>() != null;
        sb.AppendLine($"[폴백] Default 프리미티브 경로={(fallbackOk ? "OK" : "파손")}");
        allOk &= fallbackOk;
        Object.DestroyImmediate(goD);

        sb.AppendLine(allOk ? "DONE_PROBE631_AFTERLIFE (전 항목 OK)" : "FAILED_PROBE631_AFTERLIFE");
        System.IO.File.WriteAllText(ReportPath, sb.ToString());
        Debug.Log("[PROBE-631-AFTERLIFE] 완료 — " + ReportPath);
        EditorApplication.Exit(allOk ? 0 : 1);
    }

    static void InvokeBuildVisual(Component enemy)
    {
        var mi = enemy.GetType().GetMethod("BuildVisual", BindingFlags.NonPublic | BindingFlags.Instance);
        mi?.Invoke(enemy, null);
    }
}
