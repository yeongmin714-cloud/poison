using UnityEditor;
using UnityEngine;
using System.IO;
using System.Text;

// 진단전용·에디터전용 배치 프로브 — [617차 §1.5] VARCO 검기술 신규 3클립의 실제 스윙 활성 구간 측정
// (616차 ProbeRollTiming616 선례 준용 — 0.5s 빈별 |Δ값| 누산 프로파일).
// 측정 대상: sword_slash_91acd9c3 / spin_sword_attack08_74dbaba3 / rising_sword_slash_60b9adfe (클립명 "Take 001").
// 산출: 스윙 창 [t0,t1](최대 빈 에너지의 3% 임계 연속 구간) + 스윙 정점(임팩트 후보) 빈 + 창 로컬 임팩트 NT.
//   → 결과는 TestOutput/probe617.log(= -logFile)로 제출되고, TrimCombo5Clips617 절단 상수와
//     HumanoidClipDriver.WeaponMeleeSegmentTable 임팩트 상수의 실측 근거가 된다(166-B 트림 루프 선례).
// 사용: Unity.exe -batchmode -nographics -projectPath C:\Unity\code -executeMethod ProbeSwingTiming617.Run -logFile C:\Unity\code\TestOutput\probe617.log
public static class ProbeSwingTiming617
{
    struct ClipSpec { public string path; public string label; public string key; }

    static readonly ClipSpec[] Clips =
    {
        new ClipSpec { path="Assets/VARCOCombatClips/sword_slash_91acd9c3.fbx",           label="sword_slash(3타)",           key="sword_slash" },
        new ClipSpec { path="Assets/VARCOCombatClips/spin_sword_attack08_74dbaba3.fbx",   label="spin_sword_attack08(4타)",   key="spin_sword" },
        new ClipSpec { path="Assets/VARCOCombatClips/rising_sword_slash_60b9adfe.fbx",    label="rising_sword_slash(5타)",    key="rising_slash" },
    };

    const float BinSeconds = 0.05f;
    const float ThresholdRatio = 0.03f;   // 활성 창 임계 — 최대 빈 에너지의 3%

    /// <summary>[617차 §1.5 임포트 정책 선집행] Human + 셀프 아바타(sourceAvatar=null) 멱등 보장 —
    /// 275차 확정 정책(CopyFromOther=InvalidRig 실패 실측). 미적용 FBX는 여기서 Human 전환 후 재임포트되고,
    /// 본 프로브는 절단 전 원본 클릭 전체 프로파일을 측정한다.</summary>
    public static void Run()
    {
        foreach (var spec in Clips)
        {
            if (!File.Exists(spec.path))
            {
                Debug.LogError($"[ProbeSwing617] FBX 미존재: {spec.path}");
                continue;
            }
            EnsureHumanImport(spec.path);
            Probe(spec);
        }
        EditorApplication.Exit(0);
    }

    static void EnsureHumanImport(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null) { Debug.LogError($"[ProbeSwing617] 임포터 없음: {path}"); return; }
        bool dirty = false;
        if (importer.animationType != ModelImporterAnimationType.Human)
        {
            importer.animationType = ModelImporterAnimationType.Human;   // [Unity 6] 휴머노이드 멤버명=Human(275 배치 선례)
            dirty = true;
        }
        if (importer.sourceAvatar != null)
        {
            importer.sourceAvatar = null;   // 셀프 아바타 계약(275차 수리 — 히트 아바타 참조 오염 제거, 멱등)
            dirty = true;
        }
        if (dirty) { importer.SaveAndReimport(); AssetDatabase.Refresh(); }
        Debug.Log($"[ProbeSwing617] 임포트 확인: {Path.GetFileName(path)} type={importer.animationType} srcAvatar={(importer.sourceAvatar != null ? importer.sourceAvatar.name : "null(self)")}");
    }

    static void Probe(ClipSpec spec)
    {
        AnimationClip clip = null;
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(spec.path))
            if (asset is AnimationClip c && !c.name.StartsWith("__preview__")) { clip = c; break; }
        if (clip == null) { Debug.LogError($"[ProbeSwing617] 클립 없음: {spec.path}"); return; }

        float len = clip.length;
        int bins = Mathf.Max(1, Mathf.CeilToInt(len / BinSeconds));
        float[] rootEnergy = new float[bins];
        float[] allEnergy = new float[bins];
        int rootBindings = 0, allBindings = 0;
        var bindingTotals = new System.Collections.Generic.List<(string name, float total)>();

        foreach (var binding in AnimationUtility.GetCurveBindings(clip))
        {
            AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, binding);
            if (curve == null || curve.keys.Length < 2) continue;
            var keys = curve.keys;
            float total = 0f;
            float prev = keys[0].value;
            bool isRoot = binding.propertyName.StartsWith("RootT") || binding.propertyName.StartsWith("RootQ");
            if (isRoot) rootBindings++;
            allBindings++;
            for (int i = 1; i < keys.Length; i++)
            {
                float d = Mathf.Abs(keys[i].value - prev);
                prev = keys[i].value;
                int b = Mathf.Clamp((int)(keys[i].time / BinSeconds), 0, bins - 1);
                total += d;
                allEnergy[b] += d;
                if (isRoot) rootEnergy[b] += d;
            }
            bindingTotals.Add((binding.path + "/" + binding.propertyName, total));
        }

        // 프로파일 문자열
        string RenderProfile(float[] e)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < e.Length; i++) sb.Append(e[i].ToString("F2")).Append(',');
            return sb.ToString();
        }

        // 활성 창 산출 — 전체 바인딩 프로파일 기준(루트가 인플레이스 평탄화돼도 보완)
        float maxAll = 0f; int argAll = 0;
        for (int i = 0; i < bins; i++) { if (allEnergy[i] > maxAll) { maxAll = allEnergy[i]; argAll = i; } }
        float threshold = maxAll * ThresholdRatio;
        int t0 = argAll, t1 = argAll;
        while (t0 > 0 && allEnergy[t0 - 1] >= threshold) t0--;
        while (t1 < bins - 1 && allEnergy[t1 + 1] >= threshold) t1++;
        float winStart = t0 * BinSeconds;
        float winEnd = Mathf.Min((t1 + 1) * BinSeconds, len);
        // 정점 — 창 내 최대 빈(중심 시각)
        int apexBin = argAll;
        float apex = (apexBin + 0.5f) * BinSeconds;
        float impactLocal = winEnd - winStart > 0.01f ? Mathf.Clamp01((apex - winStart) / (winEnd - winStart)) : 0.5f;

        // 루트 전용 프로파일도 산출(616차 비교 축)
        float maxRoot = 0f;
        for (int i = 0; i < bins; i++) maxRoot = Mathf.Max(maxRoot, rootEnergy[i]);

        bindingTotals.Sort((a, b) => b.total.CompareTo(a.total));
        var top = new StringBuilder();
        for (int i = 0; i < Mathf.Min(8, bindingTotals.Count); i++)
            top.Append(bindingTotals[i].name).Append('=').Append(bindingTotals[i].total.ToString("F2")).Append("  ");

        Debug.Log($"[ProbeSwing617] {spec.label} file={Path.GetFileName(spec.path)} clip='{clip.name}' len={len:F2}s bindings={allBindings}(root={rootBindings})\n" +
                  $"  root(0.05s)=[{RenderProfile(rootEnergy)}]\n" +
                  $"  all(0.05s)=[{RenderProfile(allEnergy)}]\n" +
                  $"  활성창 t0={winStart:F2}s t1={winEnd:F2}s ({winEnd - winStart:F2}s) 정점={apex:F2}s 창로컬임팩트NT={impactLocal:F3} rootMax={maxRoot:F2} allMax={maxAll:F2}\n" +
                  $"  상위바인딩: {top}");

        // 머신 판독용 단일 행 요약 — TrimCombo5Clips617 절단 상수와 드라이버 테이블 임팩트의 근거행
        Debug.Log($"[ProbeSwing617-SUMMARY] key={spec.key} len={len:F2} t0={winStart:F2} t1={winEnd:F2} apex={apex:F2} impactNT={impactLocal:F3}");
    }
}
