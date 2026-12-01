using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>[222차-후속] 로비 벤치 실측 프로브 — 1회 배치 실행 후 폐기 예정.
/// 목적: Lobby_Bench_* 실제 world position/rotation과 로비 정점·대각벽 렌더러 bounds를 로그로 산출해
/// "변(벽선) 위치" 정합 수리 상수를 확정한다. 코드 수정 0건(본 프로브 신설만), 씬 변경 없음.</summary>
public static class LordBench222Probe
{
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("[Bench222] BEGIN");

        GameObject room = ProjectName.Systems.PlayerCastleInteriorBuilder.BuildPlayerCastleInterior("Empire", 0);
        if (room == null) { Debug.LogError("[Bench222] room null"); EditorApplication.Exit(2); return; }

        var verts = ProjectName.Systems.PlayerCastleInteriorBuilder.GetLobbyVertices();
        for (int i = 0; i < verts.Length; i++)
            sb.AppendLine($"[Bench222] vertex[{i}] = ({verts[i].x:F2},{verts[i].y:F2})");

        foreach (var t in room.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("Lobby_Bench"))
            {
                var p = t.position; var e = t.eulerAngles;
                sb.AppendLine($"[Bench222] {t.name} pos=({p.x:F2},{p.y:F2},{p.z:F2}) rotY={e.y:F1} localScale={t.localScale}");
            }
        }
        // 벽난로·횃불·통나무 위치도 참조 로그
        foreach (var t in room.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("Lobby_Fireplace") || t.name.StartsWith("Lobby_Torch") || t.name.StartsWith("Lobby_Decal"))
            {
                var p = t.position;
                sb.AppendLine($"[Bench222] {t.name} pos=({p.x:F2},{p.y:F2},{p.z:F2})");
            }
        }
        // 대각벽 렌더러 bounds — Lobby_NorthEast 등 이름의 렌더러
        foreach (var r in room.GetComponentsInChildren<Renderer>(true))
        {
            if (r.name.Contains("Lobby_NorthEast") || r.name.Contains("Lobby_West_") || r.name.Contains("Lobby_East_"))
            {
                var b = r.bounds;
                sb.AppendLine($"[Bench222] wall {r.name} bounds center=({b.center.x:F2},{b.center.z:F2}) size=({b.size.x:F2},{b.size.z:F2})");
            }
        }

        Debug.Log(sb.ToString());
        System.IO.File.WriteAllText("Assets/../TestOutput/bench222_report.txt", sb.ToString());
        Debug.Log("[Bench222] DONE");
        EditorApplication.Exit(0);
    }
}
