// [249차 P0] 병사 장비 데이터 vs 시각 부착 대조 프로브 — 배치 무인 실행(사용자 "직접 확인" 지시 계승).
// 배경: 병사 상태창 장비칸이 "플레이어 장비와 동일"이라는 사용자 리포트. 코드 정적 분석상 창은 병사 본인
// 슬롯(gp.HelmetItem 등)을 읽고 기입자도 병사 본인뿐 — 오염원 불명 → 런타임 실측으로 확정한다.
//  1) Test_10_TerritoryCombat 오픈 → 플레이 → 600프레임(병사 스폰 완료 대기)
//  2) GuardPlaceholder 전 인스턴스: 이름/IsAlly + 5슬롯(id·이름) + 자식 오브젝트명(부착 장비 GLB 흔적)
//  3) 플레이어 오브젝트 판별(Player 태그) — GuardPlaceholder 보유 여부 포함
// 결과: C:/Unity/code/Probe249_result.txt
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ProjectName.Core;
using ProjectName.Systems;

[InitializeOnLoad]
public static class Probe249SoldierGearAudit
{
    const string StageKey = "Probe249.Stage";
    const string ScenePath = "Assets/Scenes/TestScenes/Test_10_TerritoryCombat.unity";
    const string ResultPath = "C:/Unity/code/Probe249_result.txt";
    const int ObserveFrames = 600;

    static Probe249SoldierGearAudit()
    {
        EditorApplication.update += Tick;
    }

    public static void Entry()
    {
        SessionState.SetString(StageKey, "boot");
        Debug.Log("[Probe249] Entry — 스테이지=boot");
    }

    static void Tick()
    {
        string stage = SessionState.GetString(StageKey, "");
        if (stage == "boot")
        {
            if (EditorApplication.isUpdating || EditorApplication.isCompiling) return;
            SessionState.SetString(StageKey, "observe");
            Debug.Log("[Probe249] 씬 오픈 + 플레이 진입 요청");
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.EnterPlaymode();
            return;
        }
        if (stage != "observe" || !EditorApplication.isPlaying) return;
        if (Time.frameCount < ObserveFrames) return;

        EditorApplication.update -= Tick;
        string report;
        try { report = BuildReport(); }
        catch (System.Exception e) { report = "=== 관측 예외 ===\n" + e; }
        File.WriteAllText(ResultPath, report);
        Debug.Log("[Probe249] 관측 완료\n" + report);
        EditorApplication.Exit(0);
    }

    static string SlotStr(PlayerInventory.ItemData it)
    {
        return it == null ? "<빈슬롯>" : $"{it.id} / {it.displayName} / rarity={it.rarity}";
    }

    static string BuildReport()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"=== Probe249 병사 장비 데이터-vs-부착 감사 frameCount={Time.frameCount} ===");

        var player = GameObject.FindGameObjectWithTag("Player");
        sb.AppendLine($"① 플레이어 오브젝트 = {(player == null ? "<부재>" : player.name)}");
        if (player != null)
        {
            var playerGuard = player.GetComponent<GuardPlaceholder>();
            sb.AppendLine($"   플레이어 GuardPlaceholder 보유 = {playerGuard != null}");
            if (playerGuard != null)
                sb.AppendLine($"   플레이어 슬롯 — 무기:{SlotStr(playerGuard.WeaponItem)} 투구:{SlotStr(playerGuard.HelmetItem)} 갑옷:{SlotStr(playerGuard.ArmorItem)} 신발:{SlotStr(playerGuard.BootsItem)} 방패:{SlotStr(playerGuard.ShieldItem)}");
        }

        var guards = Object.FindObjectsByType<GuardPlaceholder>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        sb.AppendLine($"② GuardPlaceholder 수 = {guards.Length}");
        int shown = 0;
        foreach (var g in guards)
        {
            if (shown >= 6) { sb.AppendLine("  ...(이하 생략)"); break; }
            sb.AppendLine($"  - [{g.name}] IsAlly={g.IsAlly} level={g.Level}");
            sb.AppendLine($"    무기:{SlotStr(g.WeaponItem)}");
            sb.AppendLine($"    투구:{SlotStr(g.HelmetItem)}");
            sb.AppendLine($"    갑옷:{SlotStr(g.ArmorItem)}");
            sb.AppendLine($"    신발:{SlotStr(g.BootsItem)}");
            sb.AppendLine($"    방패:{SlotStr(g.ShieldItem)}");
            int childCount = g.transform.childCount;
            var names = new StringBuilder();
            int collected = 0;
            CollectGearChildNames(g.transform, names, ref collected);
            sb.AppendLine($"    자식 {childCount}개 중 장비 흔적: {names}");
            shown++;
        }
        sb.AppendLine("=== 끝 — 슬롯 데이터가 병사마다 다르면 창 정상, 전부 동일+플레이어와 같으면 공유 오염 ===");
        return sb.ToString();
    }

    static void CollectGearChildNames(Transform t, StringBuilder names, ref int collected)
    {
        if (collected >= 12) return;
        foreach (Transform c in t)
        {
            string n = c.name.ToLowerInvariant();
            if (n.Contains("helmet") || n.Contains("armor") || n.Contains("boot") || n.Contains("glove")
                || n.Contains("shield") || n.Contains("sword") || n.Contains("spear") || n.Contains("bow")
                || n.Contains("dagger") || n.Contains("gear") || n.Contains("equipment"))
            {
                names.Append(c.name + " | ");
                collected++;
                if (collected >= 12) return;
            }
            CollectGearChildNames(c, names, ref collected);
        }
    }
}
