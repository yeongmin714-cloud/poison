using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>[223차] 로비 남측(입구 주변) 오브젝트 인벤토리 프로브 — z < −10 영역의 모든
/// 이름 있는 transform을 위치와 함께 로그. 1회 배치 실행 후 판독용.</summary>
public static class LordEntry223Probe
{
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("[Entry223] BEGIN");

        GameObject room = ProjectName.Systems.PlayerCastleInteriorBuilder.BuildPlayerCastleInterior("Empire", 0);
        if (room == null) { Debug.LogError("[Entry223] room null"); EditorApplication.Exit(2); return; }

        foreach (var t in room.GetComponentsInChildren<Transform>(true))
        {
            var p = t.position;
            if (p.z < -10f && Mathf.Abs(p.x) < 24f)
                sb.AppendLine($"[Entry223] {t.name} pos=({p.x:F2},{p.y:F2},{p.z:F2}) active={t.gameObject.activeInHierarchy}");
        }

        Debug.Log(sb.ToString());
        System.IO.File.WriteAllText("Assets/../TestOutput/entry223_report.txt", sb.ToString());
        Debug.Log("[Entry223] DONE");
        EditorApplication.Exit(0);
    }
}
