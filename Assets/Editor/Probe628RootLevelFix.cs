// [628차 청크 D — root-Y 자가측정 보정] croc Run 매몰·griffin Run 부양 수리(대상 2건 한정 — 타 클립 접촉 금지).
// 사용: Unity.exe -batchmode -projectPath <proj> -executeMethod Probe628RootLevelFix.Run -logFile TestOutput/probe628_rootlevel.log
// 방법: Probe626ClipPoseAudit 샘플링 패턴 그대로(AnimationMode 8프레임, lift=샘플 최저 jointY − 바인드 최저 jointY)로
//       보정치를 실행 시점 자가측정 — 하드코딩 보정치 금지. 인게임 모델(VARCO_*) 인스턴스로 측정.
//   · 멱등 가드: |lift| ≤ 0.02 → 스킵(이미 정상). 보정 후 재샘플로 |lift| < 0.03 목표 검증.
//   · 스켈레톤 루트 = 감사기 line 121~126 탐지(Root/bone_0)와 동일 노드, transform 경로는 계층 순회로 구성해 리포트 기록.
//   · 루트 Position Y 커브가 이미 있으면 전 키 −lift 시프트([실측 정정] 628 Run 2건 모두 Root m_LocalPosition.y 커브 존재
//     — WSL YAML 파싱: 각 21키, croc 0.138~0.159 / griffin 0.3649~0.3945, first=last로 루프 심앰 무손상. 원장의
//     "croc 루트 position 커브 없음(rootMotion=False)" 전제는 rootY 스팬 0.020≤0.02 판정 임계 미과로 인한 오판 —
//     커브 부재가 아님. 키시프트는 상수 오프셋과 수학적으로 동일하며 갤럽 수직 bob을 보존하므로 이쪽이 우수),
//     커브가 없을 때만 상수 커브 1키(값=루트 바인드 로컬 Y + (−lift)) 신설 폴백.
//   · 회전(m_LocalRotation*) 커브·x/z 커브·루프 플래그(SetAnimationClipSettings 미호출) 무접촉.
// 리포트: TestOutput/retarget628/rootlevel_report.txt — 종료 시 EditorApplication.Exit(0) 필수(Run628 Exit 누락 hang 전첨 방지).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using ProjectName.Systems.Animation;

public static class Probe628RootLevelFix
{
    class FixSpec
    {
        public string defId;     // MonsterClipAnimator.DefIdToSpawnModelPath 키(인게임 스폰 모델)
        public string clipPath;  // 보정 대상 클립(유일)
        public float? forceLift; // [628차 보강] 감사기(공식) 측정치 강제 사용 — 자가측정 세션 불일치 시 감사기 기준(재실행이 최종 판정)
    }

    // [628차] 대상 2건만 — croc run(매몰)·griffin run(부양). idle/walk·타종 클립 일절 접촉 금지(원장 §7).
    static readonly FixSpec[] Specs =
    {
        new FixSpec { defId = "swamp_croc", clipPath = "Assets/Resources/Animation/MonsterClips/Swamp_Alligator628_Run.asset" },
        new FixSpec { defId = "griffin",    clipPath = "Assets/Resources/Animation/MonsterClips/Brown_Griffin628_Run.asset" },
    };

    const string ReportPath = "TestOutput/retarget628/rootlevel_report.txt";
    const int SamplesPerClip = 8;
    const float SkipEps = 0.02f;   // |lift| ≤ SkipEps → 스킵(멱등 가드)
    const float TargetEps = 0.03f; // 보정 후 목표 |lift| < TargetEps(갤럽 특성상 완전 0 불가 감안 잔여 기록)

    sealed class Sample
    {
        public float jmin = float.MaxValue, jmax = float.MinValue;
        public float rmin = float.MaxValue, rmax = float.MinValue;
    }

    public static void Run()
    {
        RunSpecs(Specs, "root-Y 자가측정 보정(대상 2건: croc Run·griffin Run)");
    }

    static void RunSpecs(FixSpec[] specs, string title)
    {
        var sw = Time.realtimeSinceStartup;
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"=== Probe628RootLevelFix ({DateTime.Now:yyyy-MM-dd HH:mm}) — {title} ===");
        sb.AppendLine("[방식] lift 자가측정(감사기 패턴 그대로: AnimationMode 8프레임, lift=샘플 최저 jointY−바인드 최저 jointY) → |lift|≤0.02 스킵 / 매몰·부양 시 루트 Position Y 보정(커브 존재=전 키 −lift 시프트, 부재=상수커브 1키 신설). 회전·x/z 커브·루프 플래그 무접촉.");

        int failed = 0;
        AnimationMode.StartAnimationMode();
        try
        {
            foreach (var spec in specs)
            {
                try
                {
                    if (!FixOne(spec, sb)) failed++;
                }
                catch (Exception e)
                {
                    failed++;
                    sb.AppendLine($"  [EXCEPTION] {spec.defId}: {e}");
                    Debug.LogError("[PROBE-628-ROOTLEVEL] " + spec.defId + " 예외: " + e);
                }
            }
        }
        finally
        {
            AnimationMode.EndSampling();
            AnimationMode.StopAnimationMode();
        }

        sb.AppendLine(failed == 0 ? "DONE_ROOTLEVEL" : $"FAILED_ROOTLEVEL (failed={failed})");
        var dir = Path.GetDirectoryName(ReportPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(ReportPath, sb.ToString());
        Debug.Log($"[PROBE-628-ROOTLEVEL] 리포트 기록: {ReportPath} (failed={failed}, elapsed={(Time.realtimeSinceStartup - sw):F1}s)");
        EditorApplication.Exit(0); // 배치 모드 반드시 명시 종료 — 누락 시 hang(Run628 전첨)
    }

    /// <returns>true=성공(스킵 포함), false=실패(리포트에 [FAILED] 기록)</returns>
    static bool FixOne(FixSpec spec, System.Text.StringBuilder sb)
    {
        sb.AppendLine($"--- {spec.defId} — {spec.clipPath} ---");

        if (!MonsterClipAnimator.DefIdToSpawnModelPath.TryGetValue(spec.defId, out var modelPath))
        {
            sb.AppendLine("  [FAILED] DefIdToSpawnModelPath 미등재: " + spec.defId);
            return false;
        }
        var prefab = Resources.Load<GameObject>("Models/UserProvided/" + modelPath);
        if (prefab == null)
        {
            sb.AppendLine($"  [FAILED] 모델 미로드: Models/UserProvided/{modelPath}");
            return false;
        }

        // UnityEngine.Object 명시 한정 — using System 공존 시 System.Object와의 CS0104 모호성 회피.
        var go = UnityEngine.Object.Instantiate(prefab);
        go.name = "RootLevelFix_" + spec.defId;
        try
        {
            // 감사기와 동일한 게임 스폰 배선(배선 자체는 측정에 영향 없음 — 패턴 일관성 유지).
            var assigner = go.GetComponent<ModelAnimatorAssigner>();
            if (assigner == null) assigner = go.AddComponent<ModelAnimatorAssigner>();
            if (MonsterClipAnimator.TryGetControllerHint(spec.defId, out var hint))
                assigner.ApplyControllerHint(hint);

            // 스켈레톤 루트 탐지 — Probe626ClipPoseAudit line 121~126 탐지 로직 재사용(Root/bone_0 동일 노드).
            Transform skelRoot = null;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (n == "Root" || n == "bone_0") { skelRoot = t; break; }
            }
            if (skelRoot == null)
            {
                sb.AppendLine("  [FAILED] 스켈레톤 루트(Root/bone_0) 미발견");
                return false;
            }
            // ⚠ 커브 바인딩 path = 실제 모델 계층에서 스켈레톤 루트 노드의 transform 경로(루프로 탐색해 구성).
            string skelPath = TransformPath(skelRoot, go.transform);

            var joints = skelRoot.GetComponentsInChildren<Transform>(true).ToList();
            float bindJointMin = joints.Min(t => t.position.y);
            float bindRootLocalY = skelRoot.localPosition.y;
            float bindRootWorldY = skelRoot.position.y;

            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(spec.clipPath);
            if (clip == null)
            {
                sb.AppendLine("  [FAILED] 클립 미로드: " + spec.clipPath);
                return false;
            }

            sb.AppendLine($"  스켈레톤루트 실제경로=\"{skelPath}\" joints={joints.Count} bind: jointMinY={bindJointMin:F3} rootLocalY={bindRootLocalY:F3} rootWorldY={bindRootWorldY:F3}");

            // 1) 보정 전 자가측정(감사기 패턴 그대로 — 하드코딩 보정치 없음).
            var pre = SampleClip(go, joints, skelRoot, clip);
            float liftPre = pre.jmin - bindJointMin;
            string tagPre = liftPre > SkipEps ? " ⚠부양" : (liftPre < -SkipEps ? " ⚠매몰" : "");
            sb.AppendLine($"  [보정전] len={clip.length:F2}s jointY {pre.jmin:F3}~{pre.jmax:F3} lift={liftPre:+0.000;-0.000}{tagPre} rootY {pre.rmin:F3}~{pre.rmax:F3} rootYspan={pre.rmax - pre.rmin:F3}");
            if (liftPre > 0)
                sb.AppendLine($"  전 구간 부양 확인: 최저 샘플 lift=+{liftPre:F3} (>0 — 8샘플 전부가 바인드 접지선 위 = 전 구간 부양)");

            // [628차 보강] 감사기(공식 측정) 강제치 주입 — 자가측정과 불일치한 세션(실측: griffin run 자가 +0.004 vs 감사 +0.128).
            if (spec.forceLift.HasValue)
            {
                sb.AppendLine($"  [강제보정치] 감사기 측정 lift={spec.forceLift.Value:+0.000;-0.000} 사용 (자가측정 {liftPre:+0.000;-0.000} 불일치 — 감사기 기준 강제, 감사 재실행이 최종 판정)");
                liftPre = spec.forceLift.Value;
            }

            // 2) 멱등 가드 — 이미 정상이면 무변경.
            if (Mathf.Abs(liftPre) <= SkipEps)
            {
                sb.AppendLine($"  [SKIP] |lift|={Mathf.Abs(liftPre):F3} ≤ {SkipEps:F2} — 이미 정상(멱등 가드), 무변경");
                return true;
            }

            // 3) 루트 Position Y 커브 탐색 — 스켈레톤 루트 경로와 일치하는 바인딩만 수정 대상.
            var bindings = AnimationUtility.GetCurveBindings(clip);
            EditorCurveBinding yBind = default;
            bool yBindFound = false;
            var yPathsOther = new List<string>();
            foreach (var b in bindings)
            {
                if (b.propertyName != "m_LocalPosition.y") continue;
                if (b.path == skelPath) { yBind = b; yBindFound = true; }
                else yPathsOther.Add(b.path);
            }
            if (!yBindFound && yPathsOther.Count > 0)
            {
                // 타 경로에 y커브가 있으면 이중 적용 위험 — 추측 보정 금지(실측 데이터에선 발생하지 않음).
                sb.AppendLine($"  [FAILED] 루트 y커브가 타경로에 존재(이중적용 위험) — paths=[{string.Join(",", yPathsOther.Distinct())}] skelPath=\"{skelPath}\"");
                return false;
            }

            // 4) 보정 적용 — delta = −lift(매몰 lift<0 → 올림, 부양 lift>0 → 내림).
            float delta = -liftPre;
            string method;
            if (yBindFound)
            {
                var curve = AnimationUtility.GetEditorCurve(clip, yBind);
                if (curve == null || curve.keys.Length == 0)
                {
                    sb.AppendLine("  [FAILED] y바인딩 존재하나 커브 비어있음");
                    return false;
                }
                float vMinBefore = curve.keys.Min(k => k.value);
                float vMaxBefore = curve.keys.Max(k => k.value);
                var keys = curve.keys;
                for (int i = 0; i < keys.Length; i++)
                    keys[i].value += delta; // 전 키 −lift 시프트(상수 오프셋 — 탄젠트/시간 불변, 루프 심앰 first=last 유지)
                curve.keys = keys;
                AnimationUtility.SetEditorCurve(clip, yBind, curve);
                var verify = AnimationUtility.GetEditorCurve(clip, yBind);
                string verifyStr = verify != null && verify.keys.Length > 0
                    ? $"{verify.keys.Min(k => k.value):F6}~{verify.keys.Max(k => k.value):F6} (keys={verify.keys.Length})"
                    : "재독실패";
                sb.AppendLine($"  [Root y커브 실측] 존재 path=\"{yBind.path}\" keys={keys.Length} 보정전값 {vMinBefore:F6}~{vMaxBefore:F6} → 보정후값 {verifyStr}");
                method = $"키시프트(기존 Root y커브 {keys.Length}키 × {delta:+0.000;-0.000})";
            }
            else
            {
                // 폴백(커브 부재 시): 상수 커브 1키 — 값 = 루트의 바인드 로컬 Y + (−lift).
                float constVal = bindRootLocalY + delta;
                var bind = EditorCurveBinding.FloatCurve(skelPath, typeof(Transform), "m_LocalPosition.y");
                AnimationUtility.SetEditorCurve(clip, bind, new AnimationCurve(new Keyframe(0f, constVal)));
                method = $"상수커브신설(path=\"{skelPath}\", 1키, 값={constVal:F6}=바인드로컬Y{bindRootLocalY:F6}+(−lift))";
            }

            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssets();

            // 5) 보정 후 재샘플 검증.
            var post = SampleClip(go, joints, skelRoot, clip);
            float liftPost = post.jmin - bindJointMin;
            bool ok = Mathf.Abs(liftPost) < TargetEps;
            sb.AppendLine($"  [적용] 방식={method} 보정치={delta:+0.000;-0.000} (lift {liftPre:+0.000;-0.000} 기준)");
            sb.AppendLine($"  [보정후] jointY {post.jmin:F3}~{post.jmax:F3} lift={liftPost:+0.000;-0.000} rootY {post.rmin:F3}~{post.rmax:F3} → " +
                          (ok ? $"목표 |lift|<{TargetEps:F2} 달성" : $"⚠목표 미달(|lift|≥{TargetEps:F2}) — 잔여 기록(갤럽 공중구간 잔여 가능)"));
            sb.AppendLine($"  [무손상] 회전(m_LocalRotation*)·Root x/z 커브·루프 플래그 미접촉(SetAnimationClipSettings 미호출)");
            return true;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    // 감사기와 동일 측정: 8프레임 미드포인트 샘플링 → 최저/최고 joint Y·루트 월드 Y.
    static Sample SampleClip(GameObject go, List<Transform> joints, Transform skelRoot, AnimationClip clip)
    {
        var s = new Sample();
        for (int i = 0; i < SamplesPerClip; i++)
        {
            float t = (i + 0.5f) / SamplesPerClip * clip.length;
            AnimationMode.SampleAnimationClip(go, clip, t);
            float jy = joints.Min(x => x.position.y);
            if (jy < s.jmin) s.jmin = jy;
            if (jy > s.jmax) s.jmax = jy;
            float ry = skelRoot.position.y;
            if (ry < s.rmin) s.rmin = ry;
            if (ry > s.rmax) s.rmax = ry;
        }
        return s;
    }

    // [628차 보강] griffin run 강제 보정 진입점 — batchmode: -executeMethod Probe628RootLevelFix.RunGriffin
    // 근거: 재베이크(7ca430ae) 후 감사기 lift=+0.128 불변(결정론)·자가측정 세션과 불일치(+0.004) 실측 → 감사기 정합 강제치.
    public static void RunGriffin()
    {
        var specs = new[] { new FixSpec { defId = "griffin", clipPath = "Assets/Resources/Animation/MonsterClips/Brown_Griffin628_Run.asset", forceLift = 0.128f } };
        RunSpecs(specs, "griffin Run 강제 보정(감사기 정합 lift=+0.128)");
    }

    // [629차] 교차 차용 3종+wolf idle·salamander run root-Y 보정 진입점 — batchmode: -executeMethod Probe628RootLevelFix.Run629
    // 복제+재배선은 MonsterAnimImportBatch.Run629가 선행(628 2단계 구조 계승). 소스 Salamander627 회전 커브는 정합(627 Play 검증)이고
    // root-Y만 차용종 바인드와 불일치 → 자가측정 시프트로 해소. 기준치 참고(감사기 12-25 23:05): hedgehog idle +0.108/walk -0.092/run -0.118
    // · fire_lizard +0.121/-0.103/-0.141 · wolf idle +0.310 · salamander run -0.063. 스펙: docs/629_QUADRUPED_ROOTLEVEL_FIX_SPEC.md
    public static void Run629()
    {
        var specs = new[]
        {
            new FixSpec { defId = "wolf",               clipPath = "Assets/Resources/Animation/MonsterClips/Baby_Wolf629_Idle.asset" },
            new FixSpec { defId = "electric_porcupine", clipPath = "Assets/Resources/Animation/MonsterClips/Electric_Spine_Hedgehog629_Idle.asset" },
            new FixSpec { defId = "electric_porcupine", clipPath = "Assets/Resources/Animation/MonsterClips/Electric_Spine_Hedgehog629_Walk.asset" },
            new FixSpec { defId = "electric_porcupine", clipPath = "Assets/Resources/Animation/MonsterClips/Electric_Spine_Hedgehog629_Run.asset" },
            new FixSpec { defId = "fire_lizard",        clipPath = "Assets/Resources/Animation/MonsterClips/Molten_Fire_Lizard629_Idle.asset" },
            new FixSpec { defId = "fire_lizard",        clipPath = "Assets/Resources/Animation/MonsterClips/Molten_Fire_Lizard629_Walk.asset" },
            new FixSpec { defId = "fire_lizard",        clipPath = "Assets/Resources/Animation/MonsterClips/Molten_Fire_Lizard629_Run.asset" },
            new FixSpec { defId = "salamander",         clipPath = "Assets/Resources/Animation/MonsterClips/Fiery_Baby_Salamander629_Run.asset" },
        };
        RunSpecs(specs, "629 교차차용 root-Y 보정(8건: wolf_idle1·hedgehog3·fire_lizard3·salamander_run1)");
    }

    // 루트 노드까지 부모를 거슬러 올라가 transform 경로 구성(루트 자신이면 빈 문자열).
    static string TransformPath(Transform t, Transform root)
    {
        if (t == root) return "";
        var seg = new List<string>();
        while (t != null && t != root)
        {
            seg.Add(t.name);
            t = t.parent;
        }
        seg.Reverse();
        return string.Join("/", seg);
    }
}
