// [631차 — 신규 2종 리프트 감사] Skeleton(클립 포즈 부양 감사)·Ghost(정적 구조·부양 수식 감사).
// 사용: Unity.exe -batchmode -projectPath <proj> -executeMethod Probe631LiftAudit.Run -logFile TestOutput/probe631_lift.log
// 산출: TestOutput/probe631_lift_report.txt
// 구조: Probe626ClipPoseAudit 계승 — AnimationMode 샘플링(Unity 6 = StartAnimationMode 선행 필수)으로
//       GLB를 세운 뒤 ①루트본 월드 Y(루트모션 여부) ②스켈레톤 최저 관절 Y(접지선)를 측정해
//       바인드 포즈 대비 리프트(부양/매몰)를 수치화한다.
//       유령은 skins=0 nodes=1 정적 메시 설계 계약이라 관절이 없어 626 경로가 성립하지 않는다
//       → SMR 부재를 '고장'이 아닌 '분기 조건'으로 판정하고, 렌더러 바운딩 접지선 측정 +
//       GhostFloatController 순수 수식(EvaluateOffsetY) 샘플로 절차 부양 경로를 검증한다.
//       게임 코드 수정 0건 — 진단 전용 산출물.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using ProjectName.Systems;

public static class Probe631LiftAudit
{
    const string RawRoot = "Assets/VARCOMonsterModels_Raw";
    const string ClipDir = "Assets/Resources/Animation/MonsterClips";
    const string ReportPath = "TestOutput/probe631_lift_report.txt";
    const int SamplesPerClip = 8;
    const float LiftWarn = 0.04f;   // 626 계승 임계 — ±4cm 초과 시 부양/매몰 태그
    const float RootMoveWarn = 0.02f;

    // (표시명, GLB 경로, 감사 클립 목록(상태, 에셋경로)) — 스켈레톤은 631 추출 클립 원장.
    static readonly (string key, string glb, (string state, string path)[] states)[] Targets =
    {
        ("skeleton", RawRoot + "/Skeleton631/Skeleton631.glb", new[]  // 631차: 캐리어 삭제 후 리그본체 GLB 사용
        {
            ("idle", ClipDir + "/Skeleton631_Idle.asset"),
            ("walk", ClipDir + "/Skeleton631_Walk.asset"),
            ("run",  ClipDir + "/Skeleton631_Run.asset"),
            ("sword", ClipDir + "/Skeleton631_SwordAttack.asset"),
        }),
        ("ghost", RawRoot + "/Ghost631/Ghost631.glb", new (string, string)[0]), // 정적 — 클립 감사 없음
    };

    public static void Run()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"=== Probe631 신규 2종 리프트 감사 ({System.DateTime.Now:yyyy-MM-dd HH:mm}) — 샘플/클립={SamplesPerClip} ===");
        bool skeletonOk = false, ghostVerified = false;

        AnimationMode.StartAnimationMode();
        try
        {
            foreach (var t in Targets)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(t.glb);
                if (prefab == null) { sb.AppendLine($"{t.key}: GLB 미로드 {t.glb}"); continue; }
                var go = (GameObject)Object.Instantiate(prefab);
                go.name = "Audit_" + t.key;
                try
                {
                    var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
                    if (smr == null)
                    {
                        // 유령 경로 — 정적 메시(관절 0)는 626 관절 샘플링 대상이 아니다(설계 계약).
                        var r = AuditStatic((GameObject)go, t.glb, sb);
                        if (t.key == "ghost") ghostVerified = r;
                        continue;
                    }

                    // 스켈레톤 루트(Root/bone_0) 하위 관절만 계측(626 계승) — VARCO 리그 관례 2종 + rootBone 폴백.
                    Transform skelRoot = null;
                    foreach (var tr in go.GetComponentsInChildren<Transform>(true))
                    {
                        string n = tr.name;
                        if (n == "Root" || n == "bone_0") { skelRoot = tr; break; }
                    }
                    if (skelRoot == null) skelRoot = smr.rootBone;
                    if (skelRoot == null) { sb.AppendLine($"{t.key}: 스켈레톤 루트(Root/bone_0/rootBone) 미발견"); continue; }
                    var joints = skelRoot.GetComponentsInChildren<Transform>(true).ToList();

                    float bindJointMin = joints.Min(x => x.position.y);
                    float bindRootY = skelRoot.position.y;
                    sb.AppendLine($"--- {t.key} ({Path.GetFileName(t.glb)}) joints={joints.Count} root={skelRoot.name} bind: jointMinY={bindJointMin:F3} rootY={bindRootY:F3} ---");

                    bool anySampled = false;
                    foreach (var (state, path) in t.states)
                    {
                        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                        if (clip == null) { sb.AppendLine($"  [{state}] 클립 미로드: {path}"); continue; }

                        float jmin = float.MaxValue, jmax = float.MinValue;
                        float rmin = float.MaxValue, rmax = float.MinValue;
                        for (int s = 0; s < SamplesPerClip; s++)
                        {
                            float time = (s + 0.5f) / SamplesPerClip * clip.length;
                            AnimationMode.SampleAnimationClip(go, clip, time);
                            float jy = joints.Min(x => x.position.y);
                            if (jy < jmin) jmin = jy;
                            if (jy > jmax) jmax = jy;
                            float ry = skelRoot.position.y;
                            if (ry < rmin) rmin = ry;
                            if (ry > rmax) rmax = ry;
                        }
                        anySampled = true;
                        // 부양 = (샘플 최저 관절 Y) − (바인드 최저 관절 Y). +면 바인드 접지선보다 높게 떠 있음(626 계승).
                        float lift = jmin - bindJointMin;
                        string liftTag = lift > LiftWarn ? " ⚠부양" : (lift < -LiftWarn ? " ⚠매몰" : "");
                        bool rootMoves = (rmax - rmin) > RootMoveWarn;
                        sb.AppendLine($"  [{state}] {Path.GetFileName(path)} len={clip.length:F2}s jointY {jmin:F3}~{jmax:F3} lift={lift:+0.000;-0.000}{liftTag} rootY {rmin:F3}~{rmax:F3} rootMotion={rootMoves}");
                    }
                    if (t.key == "skeleton") skeletonOk = anySampled;
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            }
        }
        finally
        {
            AnimationMode.EndSampling();
            AnimationMode.StopAnimationMode();
        }

        sb.AppendLine($"=== 판정: skeleton={(skeletonOk ? "OK" : "불가")} ghost={(ghostVerified ? "OK(정적 계약+부양수식)" : "미확인")} ===");
        var dir = Path.GetDirectoryName(ReportPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(ReportPath, sb.ToString());
        Debug.Log("[PROBE-631-LIFT] 리포트 기록: " + ReportPath);
        EditorApplication.Exit(0);
    }

    // 유령(정적 메시) 감사 — 관절 대신 렌더러 바운딩 접지선 + GhostFloatController 부양 수식 샘플.
    static bool AuditStatic(GameObject go, string glbPath, System.Text.StringBuilder sb)
    {
        var st = Probe631ExtractClips.InspectGlbStruct(glbPath);
        var rends = go.GetComponentsInChildren<Renderer>();
        if (rends.Length == 0) { sb.AppendLine($"ghost: 렌더러 0개 — 감사 불가"); return false; }
        var bounds = rends[0].bounds;
        foreach (var r in rends.Skip(1)) bounds.Encapsulate(r.bounds);
        sb.AppendLine($"--- ghost ({Path.GetFileName(glbPath)}) 정적 메시 감사( skins={(st.hasSkins ? "있음⚠" : "0")}, mesh노드={st.meshNodes} ) ---");
        sb.AppendLine($"  [바인드] rendererBounds minY={bounds.min.y:F3} height={bounds.size.y:F3} center={bounds.center:F2} (접지선 기준 — min≈0이 이상적)");

        var floatCtl = go.AddComponent<GhostFloatController>();
        float period = Mathf.Max(floatCtl.BobPeriod, 0.01f);
        sb.AppendLine($"  [부양수식] GhostFloatController amp={floatCtl.BobAmplitude:F3}m period={period:F2}s — 위상 3샘플:");
        for (int s = 0; s < 3; s++)
        {
            float time = s * period / 3f;
            float dy = floatCtl.EvaluateOffsetY(time);
            float yaw = floatCtl.EvaluateYawDeg(time);
            sb.AppendLine($"    t={time:F2}s dy={dy:+0.000;-0.000}m yaw={yaw:+0.0;-0.0}deg");
        }
        Object.DestroyImmediate(floatCtl); // 측정 후 원복 — 감사 대상 오염 방지
        bool ok = st.ok && !st.hasSkins && st.meshNodes == 1;
        sb.AppendLine($"  [판정] 정적 계약(skins=0·nodes=1) {(ok ? "OK — 절차 부양 경로 확정" : "⚠불일치 — 클립 애니 재검토 필요")}");
        return ok;
    }
}
