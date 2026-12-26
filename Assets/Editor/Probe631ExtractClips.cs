// [631차 — VARCO 신규 2종 반입] Skeleton(스켈레톤) 내장 클립 추출 → 독립 .asset + Ghost(유령) 정적 GLB 구조 감사.
// 근거: 630차 선례(Cat630, Probe627ExtractClips.Run630 계승) — VARCO animated-mesh GLB 내장 클립 = 규약 정합.
//       유령 GLB는 리깅 없는 정적 단일 노드(skins=0 nodes=1 설계 계약) — 클립 추출 대상이 아니며,
//       움직임은 GhostFloatController(절차 부양)가 담당한다. 본 프로브는 그 전제를 데이터로 고정한다.
// 사용: Unity.exe -batchmode -projectPath <proj> -executeMethod Probe631ExtractClips.Run -logFile TestOutput/probe631_extract.log
// 산출: Assets/Resources/Animation/MonsterClips/Skeleton631_{State}.asset + TestOutput/probe631_extract_report.txt
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public static class Probe631ExtractClips
{
    const string RawRoot = "Assets/VARCOMonsterModels_Raw";
    const string SkeletonDir = RawRoot + "/Skeleton631";
    const string GhostDir = RawRoot + "/Ghost631";
    const string OutDir = "Assets/Resources/Animation/MonsterClips";
    const string ReportPath = "TestOutput/probe631_extract_report.txt";

    public static void Run()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"=== Probe631 신규 2종 클립 추출 ({System.DateTime.Now:HH:mm:ss}) ===");
        Directory.CreateDirectory("TestOutput");
        Directory.CreateDirectory(OutDir);
        int extracted = 0;
        bool ghostVerified = false;

        // ── 1) 스켈레톤(리깅 GLB) — {상태}.glb당 내장 클립 1건 → 독립 .asset ──
        // 파일명 규약(630 계승): Skeleton631_Idle.glb / Skeleton631_Walk.glb / Skeleton631_Run.glb
        if (Directory.Exists(SkeletonDir))
        {
            foreach (var glb in Directory.GetFiles(SkeletonDir, "*.glb"))
                extracted += ExtractOne(glb, sb);
        }
        else sb.AppendLine($"[부재] {SkeletonDir} 디렉터 없음");

        // ── 2) 유령(정적 GLB) — skins=0·nodes=1 구조 계약 고정 + 클립 0건 확인 ──
        // 정적 계약이므로 클립 0건은 '정상'이다(부재≠고장). 리깅된 유령(계약 위반)만 방어 추출한다.
        if (Directory.Exists(GhostDir))
        {
            foreach (var glb in Directory.GetFiles(GhostDir, "*.glb"))
            {
                var clips = AssetDatabase.LoadAllAssetsAtPath(glb).OfType<AnimationClip>().ToList();
                var st = InspectGlbStruct(glb);
                if (clips.Count == 0)
                {
                    sb.AppendLine($"[정적] {Path.GetFileName(glb)} 내장 클립 0건 — 예상된 결과(정적 메시) — GhostFloatController 절차 부양 경로");
                    ghostVerified = st.ok && !st.hasSkins && st.meshNodes == 1;
                    sb.AppendLine($"[구조] 유령 GLB 구조계약 skins=0·nodes=1 판정: {(ghostVerified ? "OK" : "⚠불일치(" + st.note + ")")}");
                }
                else
                {
                    // 방어 경로: 정적 계약 위반(리깅/애니 포함 유령) — 데이터화 후 불일치 표기.
                    sb.AppendLine($"[⚠계약불일치] {Path.GetFileName(glb)} 정적 계약(skins=0) 위반 — 내장 클립 {clips.Count}건 방어 추출");
                    extracted += ExtractOne(glb, sb);
                }
            }
        }
        else sb.AppendLine($"[부재] {GhostDir} 디렉터 없음");

        AssetDatabase.SaveAssets();
        sb.AppendLine(extracted > 0 ? $"DONE_PROBE631 ({extracted}건, ghostVerified={ghostVerified})" : "FAILED_PROBE631 (0건)");
        File.WriteAllText(ReportPath, sb.ToString());
        Debug.Log("[PROBE-631-EXTRACT] 완료 — " + ReportPath);
        EditorApplication.Exit(extracted > 0 ? 0 : 1);
    }

    // 공통 추출 1건 — 627/630 원전 계승: 클립[0] 클론 → loopTime 설정(Idle만 루프) → CreateAsset.
    static int ExtractOne(string glb, System.Text.StringBuilder sb)
    {
        var clips = AssetDatabase.LoadAllAssetsAtPath(glb).OfType<AnimationClip>().ToList();
        if (clips.Count == 0) { sb.AppendLine($"[미로드] {glb} — 내장 AnimationClip 0건"); return 0; }
        var src = clips[0];

        string state = Path.GetFileNameWithoutExtension(glb); // Skeleton631_Walk
        string outPath = $"{OutDir}/{state}.asset";
        var clone = Object.Instantiate(src);
        clone.name = state;

        // 루프 플래그 계약(631 VARCO 클립 기원): Idle·Walk = _looping 키 기원 → 루프 필수,
        // Attack·Hit·Death = 1회성. (631차 실측 — zombie_stiff_idle_looping/zombie_walk_looping 기원)
        // ⚠ CS0200 함정: AnimationClip.isLooping은 읽기전용(Motion) — 반드시
        //   AnimationUtility.SetAnimationClipSettings의 loopTime 경로로만 설정한다.
        bool loop = state.EndsWith("_Idle") || state.EndsWith("_Walk");
        var settings = AnimationUtility.GetAnimationClipSettings(clone);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clone, settings);
        AssetDatabase.CreateAsset(clone, outPath);

        var bindings = AnimationUtility.GetCurveBindings(clone);
        float yMin = float.MaxValue, yMax = float.MinValue;
        string rootPath = "-";
        foreach (var b in bindings)
        {
            if (b.propertyName != "m_LocalPosition.y") continue;
            if (rootPath == "-") rootPath = string.IsNullOrEmpty(b.path) ? "(none)" : b.path;
            if (b.path != "Root" && b.path != "bone_0") continue; // VARCO 리그 루트 2관례
            var c = AnimationUtility.GetEditorCurve(clone, b);
            if (c == null || c.keys.Length == 0) continue;
            foreach (var k in c.keys) { if (k.value < yMin) yMin = k.value; if (k.value > yMax) yMax = k.value; }
        }
        sb.AppendLine($"[추출] {state}.asset len={clone.length:F2}s bindings={bindings.Length} rootPath={rootPath} rootY={(yMin == float.MaxValue ? "-" : yMin.ToString("F3") + "~" + yMax.ToString("F3"))} loop={loop}");
        return 1;
    }

    // GLB 컨테이너 최소 파서 — 12B 헤더 + 청크0(JSON)만 읽어 구조 계약 증명.
    // 유령 설계 계약: skins=0(스킨 배열 부재)·nodes=1(mesh 참조 노드 1개) — 정적 단일 노드 메시.
    // (유니티 내장 JSON 파서 부재 → 정규식 계수. 정밀 검증은 반입 단계 외부 리포트가 담당.)
    public static (bool ok, bool hasSkins, int meshNodes, string note) InspectGlbStruct(string path)
    {
        try
        {
            using var fs = File.OpenRead(path);
            var header = new byte[12];
            if (fs.Read(header, 0, 12) != 12) return (false, false, 0, "헤더 12B 미달");
            uint magic = header[0] | (uint)(header[1] << 8) | (uint)(header[2] << 16) | (uint)(header[3] << 24);
            if (magic != 0x46546C67u) return (false, false, 0, "glTF 매직 불일치"); // 'glTF'
            var chunkHeader = new byte[8];
            if (fs.Read(chunkHeader, 0, 8) != 8) return (false, false, 0, "청크 헤더 미달");
            int chunkLen = chunkHeader[0] | (chunkHeader[1] << 8) | (chunkHeader[2] << 16) | (chunkHeader[3] << 24);
            uint chunkType = chunkHeader[4] | (uint)(chunkHeader[5] << 8) | (uint)(chunkHeader[6] << 16) | (uint)(chunkHeader[7] << 24);
            if (chunkType != 0x4E4F534Au) return (false, false, 0, "첫 청크가 JSON 아님"); // 'JSON'
            var jsonBytes = new byte[chunkLen];
            if (fs.Read(jsonBytes, 0, chunkLen) != chunkLen) return (false, false, 0, "JSON 청크 미달");
            string json = Encoding.UTF8.GetString(jsonBytes);
            bool hasSkins = Regex.IsMatch(json, "\"skins\"\\s*:");
            int meshNodes = Regex.Matches(json, "\"mesh\"\\s*:").Count; // mesh 참조 노드 수("meshes" 배열 키와 구분)
            return (true, hasSkins, meshNodes, "");
        }
        catch (System.Exception e)
        {
            return (false, false, 0, e.GetType().Name + ": " + e.Message);
        }
    }
}
