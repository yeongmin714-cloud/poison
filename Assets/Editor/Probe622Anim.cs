// [622차 QA 2단계] Test_11_AnimationShowcase 배치 Play 프로브 — VARCO 클립 존 실측 판정.
// 사용: Unity.exe -batchmode -projectPath <proj> -executeMethod Probe622Anim.Run -logFile TestOutput/probe622.log
// 판정: TestOutput/probe622_report.txt (verdict=OK + [ShowcaseClip] 종별×단계 매트릭스) + TestOutput/probe622_playlog.txt(전문).
// 구조: ProbeDRun v6 정패턴 계승([InitializeOnLoad]+playModeStateChanged 상태머신 + EnteredPlayMode 호스트 생성).
//  차이점: ①씬=Test_11 ②관측 창 75s ③리포트에 [ShowcaseClip] 종별×단계 매트릭스·종별 최초 attack 원문·
//          [TestAnimShowcase] 클립 존 스킵/경고·death 발화 검증을 자동 집계 ④전문 플레이 로그 별도 산출.
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.IO;
using Debug = UnityEngine.Debug;

[InitializeOnLoad]
public static class Probe622Anim
{
    static Probe622Anim() { EditorApplication.playModeStateChanged -= OnPlayModeChanged; EditorApplication.playModeStateChanged += OnPlayModeChanged; Debug.Log("[PROBE-622] wire OK"); }

    const string PhaseKey = "Probe622AnimPhase";
    const string SceneKey = "Probe622AnimScene";
    internal const string ReportPath = "TestOutput/probe622_report.txt";
    internal const string PlayLogPath = "TestOutput/probe622_playlog.txt";
    const string EntryTag = "Probe622Anim";
    const int PlayWindowSeconds = 75;

    public static void Run() { RunScene("Assets/Scenes/TestScenes/Test_11_AnimationShowcase.unity"); }

    static void RunScene(string scenePath)
    {
        if (!Armed) { Debug.LogWarning("[PROBE-622] 미무장 — executeMethod 태그 불일치, 무시"); return; }
        SessionState.SetInt(PhaseKey, 1);
        SessionState.SetString(SceneKey, scenePath);
        Debug.Log("[PROBE-622] Run — 씬 개봉: " + scenePath);
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        Debug.Log("[PROBE-622] Play 진입 요청(직접)");
        EditorApplication.isPlaying = true;
    }

    static bool Armed
    {
        get
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (args[i] != null && args[i].Contains(EntryTag)) return true;
            return false;
        }
    }

    static int Phase { get { return SessionState.GetInt(PhaseKey, 0); } set { SessionState.SetInt(PhaseKey, value); } }

    static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (!Armed) return;
        if (state == PlayModeStateChange.EnteredPlayMode && Phase < 2)
        {
            Phase = 2;
            var hostGo = new GameObject("Probe622AnimHost") { hideFlags = HideFlags.HideAndDontSave };
            var host = hostGo.AddComponent<Probe622AnimHost>();
            host.scenePath = SessionState.GetString(SceneKey, "?");
            Debug.Log("[PROBE-622] 호스트 생성 — 관측 창 개시 (" + PlayWindowSeconds + "s)");
        }
        else if (state == PlayModeStateChange.EnteredEditMode && Phase >= 3)
        {
            Phase = 0;
            int code = SessionState.GetInt("Probe622AnimExitCode", 3);
            Debug.Log("[PROBE-622] FINISH — 편집모드 복귀, Exit(" + code + ")");
            EditorApplication.Exit(code);
        }
        else if (state == PlayModeStateChange.ExitingPlayMode && Phase == 2)
        {
            Phase = 3;
        }
    }
}

/// <summary>플레이 모드 구동부 — 전량 로그 수집 + 75s 관측 창 + 매트릭스 리포트.</summary>
public class Probe622AnimHost : MonoBehaviour
{
    public string scenePath = "?";
    readonly List<string> _logs = new List<string>(8192);
    int _err, _warn;
    float _t0;
    bool _finished;

    static readonly string[] PhaseNames = { "idle", "walk", "run", "attack", "hit", "roar" };

    void Start()
    {
        Application.logMessageReceived += OnLog;
        _t0 = Time.realtimeSinceStartup;
        Debug.Log("[PROBE-622] 호스트 Start — scene=" + scenePath);
    }

    void OnLog(string condition, string stackTrace, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) _err++;
        else if (type == LogType.Warning) _warn++;
        _logs.Add(((int)type) + "|" + condition);
    }

    void Update()
    {
        if (_finished) return;
        float t = Time.realtimeSinceStartup - _t0;
        if (t >= 75f) Finish("OK");
        else if (t >= 160f) Finish("HARD_DEADLINE");
    }

    void Finish(string verdict)
    {
        if (_finished) return;
        _finished = true;
        Application.logMessageReceived -= OnLog;

        var sb = new StringBuilder();
        sb.AppendLine($"=== Probe622Anim verdict={verdict} scene={scenePath} window=75s errCount={_err} warnCount={_warn} totalLogLines={_logs.Count}");
        sb.AppendLine($"activeScene={SceneManager.GetActiveScene().name} frameCount={Time.frameCount} realtime={Time.realtimeSinceStartup:F1}");

        // ── 마커 분류 ──
        var clipLines = new List<string>();
        var showcaseLines = new List<string>();
        var deathLines = new List<string>();
        var errorLines = new List<string>();
        foreach (var line in _logs)
        {
            if (line.Contains("[ShowcaseClip]")) clipLines.Add(line);
            if (line.Contains("[TestAnimShowcase]")) showcaseLines.Add(line);
            if (line.Contains("→ death") || line.Contains("TriggerDeath")) deathLines.Add(line);
            if (line.StartsWith("1|") || line.StartsWith("2|") || line.StartsWith("4|")) errorLines.Add(line); // 1=Error 2=Assert 4=Exception
        }

        // ── [ShowcaseClip] 종별×단계 매트릭스 ──
        var phaseTotal = new Dictionary<string, int>();
        var speciesPhase = new Dictionary<string, Dictionary<string, int>>();
        var firstAttack = new Dictionary<string, string>();
        var parseFail = new List<string>();
        foreach (var l in clipLines)
        {
            int marker = l.IndexOf("[ShowcaseClip] ");
            int arrow = l.IndexOf(" → ");
            if (marker < 0 || arrow < 0 || arrow < marker) { parseFail.Add(l); continue; }
            string id = l.Substring(marker + 15, arrow - (marker + 15)).Trim();
            string phase = l.Substring(arrow + 3).Trim();
            if (!phaseTotal.ContainsKey(phase)) phaseTotal[phase] = 0;
            phaseTotal[phase]++;
            if (!speciesPhase.TryGetValue(id, out var pm)) { pm = new Dictionary<string, int>(); speciesPhase[id] = pm; }
            if (!pm.ContainsKey(phase)) pm[phase] = 0;
            pm[phase]++;
            if (phase == "attack" && !firstAttack.ContainsKey(id)) firstAttack[id] = l;
        }

        sb.AppendLine($"--- [ShowcaseClip] 종별×단계 매트릭스 (종수={speciesPhase.Count}, 전환로그 총 {clipLines.Count}행, 파싱실패 {parseFail.Count}행) ---");
        var sortedIds = new List<string>(speciesPhase.Keys);
        sortedIds.Sort(System.StringComparer.Ordinal);
        foreach (var id in sortedIds)
        {
            var pm = speciesPhase[id];
            var parts = new List<string>();
            foreach (var p in PhaseNames)
                if (pm.TryGetValue(p, out int c)) parts.Add(p + "=" + c);
            sb.AppendLine($"  {id}: " + string.Join(" ", parts));
        }
        sb.AppendLine("--- 단계별 총 발화 ---");
        foreach (var p in PhaseNames)
            sb.AppendLine($"  {p}: {(phaseTotal.TryGetValue(p, out int tc) ? tc.ToString() : "0")}");

        sb.AppendLine($"--- 종별 최초 attack 발화 원문 ({firstAttack.Count}종) ---");
        foreach (var id in sortedIds)
            if (firstAttack.TryGetValue(id, out string l)) sb.AppendLine("  " + l);
        foreach (var id in speciesPhase.Keys)
            if (!firstAttack.ContainsKey(id)) sb.AppendLine($"  ⚠️ {id}: attack 미발화(75s 내)");

        sb.AppendLine($"--- [TestAnimShowcase] 로그 원문 ({showcaseLines.Count}행 — 스폰/스킵/경고 포함 전량) ---");
        foreach (var l in showcaseLines) sb.AppendLine("  " + l);

        sb.AppendLine($"--- death(TriggerDeath) 발화 검증 ---");
        sb.AppendLine($"  death 마커 라인 수={deathLines.Count} (설계상 미발사 — 0이 정상)");
        foreach (var l in deathLines) sb.AppendLine("  ⚠️ " + l);

        sb.AppendLine($"--- 예외/에러 라인 ({errorLines.Count}건, 최대 20행) ---");
        for (int i = 0; i < errorLines.Count && i < 20; i++) sb.AppendLine("  " + errorLines[i]);

        sb.AppendLine("=== 종료 ===");

        // 전문 플레이 로그 별도 산출(매트릭스 재검증용)
        var full = new StringBuilder();
        foreach (var l in _logs) full.AppendLine(l);
        File.WriteAllText(Probe622Anim.PlayLogPath, full.ToString());
        File.WriteAllText(Probe622Anim.ReportPath, sb.ToString());

        SessionState.SetInt("Probe622AnimExitCode", verdict == "OK" ? 0 : 3);
        Debug.Log("[PROBE-622] 리포트 기록 완료 — Play 종료 요청 verdict=" + verdict);
        EditorApplication.isPlaying = false;
    }
}
