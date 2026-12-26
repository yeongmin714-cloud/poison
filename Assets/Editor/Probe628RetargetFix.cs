// [628차 청크 A] rabbit·manticore 리타깃 재수행 에디터 도구 — world-delta(HorseRetargetBaker217 원본 패턴 그대로).
// 사용: Unity.exe -batchmode -projectPath <proj> -executeMethod Probe628RetargetFix.Run -logFile TestOutput/qa628_retarget.log
// 방법: δ_i(t)=W_src_i(t)·inv(W_src_i^bind) → W'_i=δ_i·W_tgt_i^bind → local=inv(W'_parent)·W'_i (parent-first 역산),
//       회전 커브만 기록(position/scale 미기록=제자리), 샘플 15fps. 본 매칭=이름 일치(217과 동일).
// 소스: Baby_Boar627_{Idle,Walk,Run,Hit,Roar,Death}.asset(manticore용) / Baby_Fawn627_{Idle,Walk,Run,Hit}.asset(rabbit용)
//       — 627차 규약 정합 클립. rabbit Death = Baby_Boar627_Death 공유(628 원장 §3: fawn 627에 Death 없음).
// 타겟: VARCO_Baby_Manticore / VARCO_Fantasy_Rabbit (인게임 GLB — Resources 로드, Probe626ClipPoseAudit 패턴).
// 산출: Assets/Resources/Animation/MonsterClips/{Model}628_{State}.asset (레거시 Baby_Manticore_horse_*·Fantasy_Rabbit_deer_* 등 무손상)
// 루프: 교체 대상 레거시 클립(컨트롤러 현재 guid)의 AnimationClipSettings.loopTime을 그대로 이식
//       — AnimationUtility.SetAnimationClipSettings 사용. AnimationClip.isLooping 읽기 금지(CS0200).
// 안전: 컨트롤러는 열거만 하고 수정하지 않음(배선은 다음 청크). 매칭 본 수가 임계 미만이면 산출 생략('매칭부족-보존')
//       — 사실상 빈/부분 클립 납입 방지. 627 소스에 없는 상태(Attack 등)는 '소스부재-보존'으로 기록하고 건드리지 않음.
// 리포트: TestOutput/retarget628/report.txt — 컨트롤러 상태 열거 원장·종별 본 매칭 진단(매칭/미매칭 목록)·상태별 산출 행.
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;

public static class Probe628RetargetFix
{
    const string ReportDir = "TestOutput/retarget628";
    const string ReportPath = "TestOutput/retarget628/report.txt";
    const string ClipDir = "Assets/Resources/Animation/MonsterClips";
    const string ControllerDir = "Assets/Resources/Animation/Controllers";
    const string ModelResRoot = "Models/UserProvided/";
    const float SampleFps = 15f;

    // 이름 일치 매칭이 이 값 미만이면 그 상태의 산출을 생략한다(레거시 유지 + 리포트 기록).
    // 근거: 4족 보행 재현에는 최소 다리 체인+척축 일괄 매칭이 필요하다. 1~몇 본만 바뀐 클립은
    //       나머지가 bind 고정이 되어 시각 파손이 확정적이므로 납입 금지. 실측 매칭수는 리포트에 전부 기록된다.
    const int MinMatchedBonesForOutput = 10;

    sealed class SpeciesDef
    {
        public string controller;   // 컨트롤러 에셋 경로(런타임 열거 대상)
        public string targetModel;  // 타겟 인게임 GLB(Resources)
        public string outPrefix;    // 산출 클립 접두 = {Model}628
        // 상태명 → (소스 .asset 파일명(확장자 제외), 소스 샘플링 모델명)
        public Dictionary<string, (string srcAsset, string srcModel)> StateSource
            = new Dictionary<string, (string, string)>();
    }

    // 상태→소스 매핑표 = 628 원장 §3 + 컨트롤러 YAML 열거 실측(2026-12-25) 기준.
    // 컨트롤러에 상태가 있는데 이 표에 없으면 '소스부재-보존'(예: Attack — boar/fawn 627 모두 Attack 클립 없음).
    static readonly SpeciesDef[] Species =
    {
        new SpeciesDef
        {
            controller = ControllerDir + "/Baby_Manticore_AC.controller",
            targetModel = "VARCO_Baby_Manticore",
            outPrefix = "Baby_Manticore628",
            StateSource =
            {
                ["Idle"]  = ("Baby_Boar627_Idle",  "VARCO_Baby_Boar"),
                ["Walk"]  = ("Baby_Boar627_Walk",  "VARCO_Baby_Boar"),
                ["Run"]   = ("Baby_Boar627_Run",   "VARCO_Baby_Boar"),
                ["Hit"]   = ("Baby_Boar627_Hit",   "VARCO_Baby_Boar"),
                ["Roar"]  = ("Baby_Boar627_Roar",  "VARCO_Baby_Boar"),
                ["Death"] = ("Baby_Boar627_Death", "VARCO_Baby_Boar"),
            }
        },
        new SpeciesDef
        {
            controller = ControllerDir + "/Fantasy_Rabbit_AC.controller",
            targetModel = "VARCO_Fantasy_Rabbit",
            outPrefix = "Fantasy_Rabbit628",
            StateSource =
            {
                ["Idle"]  = ("Baby_Fawn627_Idle", "VARCO_Baby_Fawn"),
                ["Walk"]  = ("Baby_Fawn627_Walk", "VARCO_Baby_Fawn"),
                ["Run"]   = ("Baby_Fawn627_Run",  "VARCO_Baby_Fawn"),
                ["Hit"]   = ("Baby_Fawn627_Hit",  "VARCO_Baby_Fawn"),
                // 원장 §3: fawn 627에 Death 없음 — deer family 규약상 Boar627_Death 공유(양쪽 모두 39본 horse/deer 리그).
                ["Death"] = ("Baby_Boar627_Death", "VARCO_Baby_Boar"),
            }
        },
    };

    sealed class Bone { public string name, path; public Transform t; public Quaternion bindWorld; }
    sealed class MatchDiag { public List<string> matched, srcOnly, tgtOnly; }

    public static void Run()
    {
        Directory.CreateDirectory(ReportDir);
        Directory.CreateDirectory(ClipDir);
        var sb = new StringBuilder();
        sb.AppendLine($"=== Probe628 리타깃 재수행 ({DateTime.Now:yyyy-MM-dd HH:mm}) — world-delta(217 패턴)·회전커브만·{SampleFps:F0}fps·이름매칭 ===");
        bool ok = true;
        AnimationMode.StartAnimationMode();
        try
        {
            foreach (var def in Species)
            {
                try { ExecSpecies(sb, def); }
                catch (Exception e)
                {
                    ok = false;
                    sb.AppendLine("[EXCEPTION] " + def.outPrefix + ": " + e);
                    Debug.LogException(e);
                }
            }
            AssetDatabase.SaveAssets();
        }
        finally { AnimationMode.StopAnimationMode(); }

        sb.AppendLine(ok ? "DONE_RETARGET628" : "FAILED_RETARGET628");
        File.WriteAllText(ReportPath, sb.ToString());
        Debug.Log("[PROBE-628-RETARGET] 리포트 기록: " + ReportPath);
        EditorApplication.Exit(0);
    }

    static void ExecSpecies(StringBuilder sb, SpeciesDef def)
    {
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(def.controller);
        if (ctrl == null) throw new Exception("컨트롤러 로드 실패: " + def.controller);

        // 컨트롤러 열거(수정 없음) — 상태 전수 + 배선 클립 원장.
        var states = new List<AnimatorState>();
        foreach (var layer in ctrl.layers) CollectStates(layer.stateMachine, states);

        var tgt = LoadModel(def.targetModel, "R628_Tgt");
        var tmap = Map(tgt);
        try
        {
            sb.AppendLine($"--- [{def.outPrefix}] 컨트롤러={Path.GetFileName(def.controller)} 타겟={def.targetModel} 본수={tmap.Count} ---");

            var stateNames = states.Select(s => s.name).ToList();
            var paramOnly = ctrl.parameters.Select(p => p.name).Except(stateNames).ToList();
            sb.AppendLine("  컨트롤러 열거: 상태 " + stateNames.Count + "개 = " + string.Join(", ", stateNames)
                + (paramOnly.Count > 0 ? " | 상태없는 파라미터(트리거 등): " + string.Join(", ", paramOnly) : ""));
            foreach (var st in states)
            {
                var legacy = st.motion as AnimationClip;
                if (legacy == null)
                {
                    sb.AppendLine($"  열거 [{st.name}] 배선 모션={(st.motion == null ? "null" : st.motion.GetType().Name)} → 클립 아님(열거 원장만 기록)");
                    continue;
                }
                var lp = AssetDatabase.GetAssetPath(legacy);
                sb.AppendLine($"  열거 [{st.name}] → {Path.GetFileName(lp)} guid={AssetDatabase.AssetPathToGUID(lp)}");
            }

            var diagCache = new Dictionary<string, MatchDiag>(); // 소스 모델명 → 진단(전문 출력 1회)
            int produced = 0, preserved = 0;

            foreach (var st in states)
            {
                var legacy = st.motion as AnimationClip;
                if (legacy == null) { preserved++; continue; }
                var legacyPath = AssetDatabase.GetAssetPath(legacy);
                var legacyGuid = AssetDatabase.AssetPathToGUID(legacyPath);
                // CS0200 회피 — isLooping 읽지 않고 settings.loopTime 경로 사용.
                bool legacyLoop = AnimationUtility.GetAnimationClipSettings(legacy).loopTime;

                if (!def.StateSource.TryGetValue(st.name, out var src))
                {
                    sb.AppendLine($"  [{st.name}] 레거시={Path.GetFileName(legacyPath)} loop={legacyLoop} → 소스부재-보존(627 소스에 없는 상태 — 레거시 유지)");
                    preserved++;
                    continue;
                }
                var srcClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipDir + "/" + src.srcAsset + ".asset");
                if (srcClip == null)
                {
                    sb.AppendLine($"  [{st.name}] 소스 클립 미로드: {src.srcAsset}.asset → 소스부재-보존(레거시 유지)");
                    preserved++;
                    continue;
                }

                // 소스 인스턴스(상태별 신선한 bind) + 매칭 진단.
                var srcGo = LoadModel(src.srcModel, "R628_Src");
                var smap = Map(srcGo);
                var diag = ComputeDiag(smap, tmap);
                if (!diagCache.ContainsKey(src.srcModel))
                {
                    diagCache[src.srcModel] = diag;
                    sb.AppendLine($"  본 매칭 진단 [src={src.srcModel} {smap.Count}본 vs tgt={def.targetModel} {tmap.Count}본]: matched={diag.matched.Count}");
                    if (diag.matched.Count > 0) sb.AppendLine("    매칭본(" + diag.matched.Count + "): " + string.Join(", ", diag.matched));
                    sb.AppendLine("    미매칭-소스에만(bind 유지 대상 " + diag.srcOnly.Count + "본): " + string.Join(", ", diag.srcOnly));
                    sb.AppendLine("    타겟전용(커브 미기록 " + diag.tgtOnly.Count + "본): " + string.Join(", ", diag.tgtOnly));
                }

                if (diag.matched.Count < MinMatchedBonesForOutput)
                {
                    sb.AppendLine($"  [{st.name}] 소스={src.srcAsset}.asset len={srcClip.length:F2}s loop={legacyLoop} 매칭본={diag.matched.Count} → 매칭부족-보존(산출 없음, 레거시 유지)");
                    preserved++;
                    UnityEngine.Object.DestroyImmediate(srcGo);
                    continue;
                }

                // world-delta 베이크(217 원본 그대로) — 회전 커브만.
                int frames = Mathf.Max(2, Mathf.CeilToInt(srcClip.length * SampleFps) + 1);
                var curves = new Dictionary<string, List<float[]>>();
                for (int f = 0; f < frames; f++)
                {
                    float t = Mathf.Clamp(f / SampleFps, 0f, srcClip.length);
                    AnimationMode.BeginSampling();
                    AnimationMode.SampleAnimationClip(srcGo, srcClip, t);
                    AnimationMode.EndSampling();
                    var ordered = smap.Values.OrderBy(b => Depth(smap, b)).ToList();
                    var newWorld = new Dictionary<string, Quaternion>();
                    foreach (var b in ordered)
                    {
                        var delta = b.t.rotation * Quaternion.Inverse(b.bindWorld);
                        var wy = tmap.ContainsKey(b.name) ? tmap[b.name].bindWorld : Quaternion.identity;
                        newWorld[b.name] = delta * wy;
                    }
                    foreach (var b in ordered)
                    {
                        if (!tmap.ContainsKey(b.name)) continue;
                        var pn = (b.t.parent != null && smap.ContainsKey(b.t.parent.name)) ? b.t.parent.name : null;
                        Quaternion pw = (pn != null && newWorld.ContainsKey(pn)) ? newWorld[pn] : Quaternion.identity;
                        var local = Quaternion.Inverse(pw) * newWorld[b.name];
                        if (!curves.TryGetValue(b.path, out var rows)) curves[b.path] = rows = new List<float[]>();
                        rows.Add(new[] { t, local.x, local.y, local.z, local.w });
                    }
                }
                UnityEngine.Object.DestroyImmediate(srcGo);

                var outClip = BuildClip(curves, legacyLoop);
                var assetPath = ClipDir + "/" + def.outPrefix + "_" + st.name + ".asset";
                AssetDatabase.CreateAsset(outClip, assetPath);
                produced++;
                sb.AppendLine($"  [{st.name}] 소스={src.srcAsset}.asset frames={frames} len={srcClip.length:F2}s 매칭본={diag.matched.Count} paths={curves.Count} loop={legacyLoop} → {assetPath}");
            }

            sb.AppendLine($"  == [{def.outPrefix}] 요약: 산출 {produced}건 / 보존 {preserved}건 (레거시·컨트롤러 무변경) ==");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(tgt);
        }
    }

    static void CollectStates(AnimatorStateMachine sm, List<AnimatorState> into)
    {
        if (sm == null) return;
        foreach (var cs in sm.states) if (cs.state != null) into.Add(cs.state);
        foreach (var cm in sm.stateMachines) CollectStates(cm.stateMachine, into);
    }

    static GameObject LoadModel(string name, string prefix)
    {
        var src = Resources.Load<GameObject>(ModelResRoot + name);
        if (src == null) throw new Exception("모델 로드 실패(Resources): " + ModelResRoot + name);
        var go = UnityEngine.Object.Instantiate(src);
        go.name = prefix + "_" + name;
        return go;
    }

    // 217 원본 그대로 — GO 루트 제외 전 트랜스폼(626차 joints 카운트와 동일 기준).
    static Dictionary<string, Bone> Map(GameObject go)
    {
        var map = new Dictionary<string, Bone>();
        foreach (var t in go.GetComponentsInChildren<Transform>(true))
        {
            if (t == go.transform) continue;
            var parts = new List<string>();
            var cur = t;
            while (cur != null && cur != go.transform) { parts.Add(cur.name); cur = cur.parent; }
            parts.Reverse();
            map[t.name] = new Bone { name = t.name, path = string.Join("/", parts), t = t, bindWorld = t.rotation };
        }
        return map;
    }

    static int Depth(Dictionary<string, Bone> map, Bone b)
    {
        int d = 0; var cur = b.t.parent;
        while (cur != null && map.ContainsKey(cur.name)) { d++; cur = cur.parent; }
        return d;
    }

    static MatchDiag ComputeDiag(Dictionary<string, Bone> smap, Dictionary<string, Bone> tmap)
    {
        var d = new MatchDiag();
        d.matched = smap.Keys.Where(tmap.ContainsKey).OrderBy(k => k, StringComparer.Ordinal).ToList();
        d.srcOnly = smap.Keys.Where(k => !tmap.ContainsKey(k)).OrderBy(k => k, StringComparer.Ordinal).ToList();
        d.tgtOnly = tmap.Keys.Where(k => !smap.ContainsKey(k)).OrderBy(k => k, StringComparer.Ordinal).ToList();
        return d;
    }

    static AnimationClip BuildClip(Dictionary<string, List<float[]>> curves, bool loopTime)
    {
        var clip = new AnimationClip();
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loopTime;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        var props = new[] { "x", "y", "z", "w" };
        foreach (var kv in curves)
        {
            var rows = kv.Value.OrderBy(r => r[0]).ToList();
            for (int c = 0; c < 4; c++)
            {
                var b = EditorCurveBinding.FloatCurve(kv.Key, typeof(Transform), "m_LocalRotation." + props[c]);
                var curve = new AnimationCurve();
                foreach (var r in rows) curve.AddKey(new Keyframe(r[0], r[c + 1]));
                AnimationUtility.SetEditorCurve(clip, b, curve);
            }
        }
        return clip;
    }
}
