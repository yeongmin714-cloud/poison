using UnityEditor;
using UnityEngine;
using System.Text;

// [618차 B1] Slash VFX 반원 기하 실측 — "FX/Slash/Slash VFX" 프리팹의 8 MeshRenderer 결합 바운드를
// 인스턴스 루트 로컬 축으로 실측해 반원 볼록 방향(±Z)·원점→링 깊이를 수치화한다(SpawnFallbackSlashStage
// 수리 근거 — 몸 안쪽 반원 결함의 방향 판정). LookRotation(dir) 적용 상태 = +Z가 타겟 방향.
// 사용: Unity.exe -batchmode -nographics -projectPath C:\Unity\code -executeMethod SlashArcBounds618Probe.Run -logFile C:\Unity\code\TestOutput\arcbounds618.log
public static class SlashArcBounds618Probe
{
    public static void Run()
    {
        int exit = 0;
        try
        {
            var prefab = Resources.Load<GameObject>("FX/Slash/Slash VFX");
            if (prefab == null) throw new System.InvalidOperationException("프리팹 미발견: FX/Slash/Slash VFX");
            var inst = Object.Instantiate(prefab);
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            var sbs = new StringBuilder();
            bool anyParticle = false;
            foreach (var ps in inst.GetComponentsInChildren<ParticleSystem>(true))
            {
                var pr = ps.GetComponent<ParticleSystemRenderer>();
                string meshInfo = "";
                if (pr != null && pr.renderMode == ParticleSystemRenderMode.Mesh && pr.mesh != null)
                {
                    var mb = pr.mesh.bounds;
                    meshInfo = $" renderMesh={pr.mesh.name} c=({mb.center.x:F2},{mb.center.y:F2},{mb.center.z:F2}) e=({mb.extents.x:F2},{mb.extents.y:F2},{mb.extents.z:F2})";
                }
                var shape = ps.shape;
                sbs.AppendLine($"  ps={ps.gameObject.name} shape={shape.shapeType} radius={shape.radius:F2} simSpace={ps.main.simulationSpace}{meshInfo}");
                // 파티클 실측 — 0.15s 시뮬 후 실제 발화 좌표의 로컬(인스턴스) 바운드 누적
                var inst2 = ps.gameObject;
                try
                {
                    ps.Simulate(0.15f, true, true);
                    var parts = new ParticleSystem.Particle[ps.main.maxParticles];
                    int n = ps.GetParticles(parts);
                    bool worldSpace = ps.main.simulationSpace == ParticleSystemSimulationSpace.World;
                    for (int i = 0; i < n; i++)
                    {
                        Vector3 p = parts[i].position;
                        Vector3 instLocal = worldSpace
                            ? inst.transform.InverseTransformPoint(p)
                            : inst.transform.InverseTransformPoint(inst2.transform.TransformPoint(p));
                        min = Vector3.Min(min, instLocal);
                        max = Vector3.Max(max, instLocal);
                        anyParticle = true;
                    }
                }
                catch (System.Exception pex) { sbs.AppendLine($"    (파티클 실측 실패: {pex.Message})"); }
            }
            if (!anyParticle)
            {
                min = Vector3.zero; max = Vector3.zero;
                sbs.AppendLine("  (파티클 0 — 시뮬 좌표 실측 불가)");
            }
            var allTypes = inst.GetComponentsInChildren<Component>(true);
            var typeNames = new StringBuilder();
            foreach (var c in allTypes) typeNames.Append(c.GetType().Name).Append(' ');
            Debug.Log($"[ArcProbe618] 컴포넌트 전수: {typeNames}");
            Debug.Log($"[ArcProbe618] 결합 로컬 바운드 min=({min.x:F3},{min.y:F3},{min.z:F3}) max=({max.x:F3},{max.y:F3},{max.z:F3})");
            Debug.Log($"[ArcProbe618] Z 돌출: 앞(+Z)={max.z:F3} 뒤(-Z)={min.z:F3} → 반원 볼록 방향={(Mathf.Abs(max.z) > Mathf.Abs(min.z) ? "+Z(타겟 쪽 — 정상)" : "-Z(플레이어 쪽 — 몸 안쪽 반원 결함)")}");
            Debug.Log("[ArcProbe618] per-renderer:\n" + sbs.ToString());
            Object.DestroyImmediate(inst);
        }
        catch (System.Exception ex) { Debug.LogError("[ArcProbe618] 실패: " + ex.GetType().Name + ": " + ex.Message); exit = 1; }
        Debug.Log("[ArcProbe618] PROBE_EXIT " + exit);
        EditorApplication.Exit(exit);
    }
}
