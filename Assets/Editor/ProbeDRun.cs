using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.IO;
using System.Text;
using Debug = UnityEngine.Debug;

// [2026-12-24 D-이전 검증] 배치 Play 프로브 — D 드라이브 게임 런타임 구동 검증 전용.
// 사용: Unity.exe -batchmode -projectPath D:\Unity\code -executeMethod ProbeDRun.Run -logFile <log>
//      (MainScene: -executeMethod ProbeDRun.RunMain)
// 판정: TestOutput/probeDrun_report.txt verdict=OK + 게임 로그 마커.
// v5: v4의 Tick 지연 요청이 임포트 웨이브 후 업데이트 펌프 기아로 불발(04:09~04:34 무로그 CPU 소모 실측)
//     → Run에서 OpenScene 직후 즉시 isPlaying=true(v1·v2 검증된 경로)로 회귀.
//     [InitializeOnLoad]+playModeStateChanged 상태머신(도메인 리로드 생존)은 유지 — Play 종료→편집모드 복귀→Exit.
[InitializeOnLoad]
public static class ProbeDRun
{
    // v6 수리(12-24): v5 결함 — OnPlayModeChanged가 정의만 있고 구독 부재(호스트 미생성→리포트/자동종료 불가).
    // 도메인 리로드마다 재구독 누적 방지 위해 -= 후 += 위생 패턴. 진단 로그로 구독 시점 가시화.
    static ProbeDRun() { EditorApplication.playModeStateChanged -= OnPlayModeChanged; EditorApplication.playModeStateChanged += OnPlayModeChanged; Debug.Log("[PROBE-D] wire OK"); }

    const string PhaseKey = "ProbeDRunPhase";
    const string SceneKey = "ProbeDRunScene";
    internal const string ReportPath = "TestOutput/probeDrun_report.txt";
    const string EntryTag = "ProbeDRun";
    const int PlayWindowSeconds = 60;

    public static void Run() { RunScene("Assets/Scenes/TestScenes/Test_10_TerritoryCombat.unity"); }
    public static void RunMain() { RunScene("Assets/Scenes/MainScene.unity"); }

    static void RunScene(string scenePath)
    {
        if (!Armed) { Debug.LogWarning("[PROBE-D] 미무장 — executeMethod 태그 불일치, 무시"); return; }
        SessionState.SetInt(PhaseKey, 1);
        SessionState.SetString(SceneKey, scenePath);
        Debug.Log("[PROBE-D] Run — 씬 개봉: " + scenePath);
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        Debug.Log("[PROBE-D] Play 진입 요청(직접)"); // v5: Tick 경유 금지 — 즉시 요청(검증된 경로)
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
            var hostGo = new GameObject("ProbeDRunHost") { hideFlags = HideFlags.HideAndDontSave };
            var host = hostGo.AddComponent<ProbeDRunHost>();
            host.scenePath = SessionState.GetString(SceneKey, "?");
            Debug.Log("[PROBE-D] 호스트 생성 — 관측 창 개시 (" + PlayWindowSeconds + "s)");
        }
        else if (state == PlayModeStateChange.EnteredEditMode && Phase >= 3)
        {
            Phase = 0;
            int code = SessionState.GetInt("ProbeDRunExitCode", 3);
            Debug.Log("[PROBE-D] FINISH — 편집모드 복귀, Exit(" + code + ")");
            EditorApplication.Exit(code);
        }
        else if (state == PlayModeStateChange.ExitingPlayMode && Phase == 2)
        {
            Phase = 3; // 종료 경유 표시 — 편집모드 복귀 시 Exit 트리거
        }
    }
}

/// <summary>플레이 모드 구동부 — 게임 로그 수집 + 관측 창 + 리포트 작성.</summary>
public class ProbeDRunHost : MonoBehaviour
{
    public string scenePath = "?";
    readonly StringBuilder _logs = new StringBuilder();
    int _err, _warn;
    float _t0;
    bool _finished;

    void Start()
    {
        Application.logMessageReceived += OnLog; // 플레이 세션 동안 유효(이후 리로드 없음)
        _t0 = Time.realtimeSinceStartup;
        Debug.Log("[PROBE-D] 호스트 Start — scene=" + scenePath);
    }

    void OnLog(string condition, string stackTrace, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) _err++;
        else if (type == LogType.Warning) _warn++;
        _logs.AppendLine(((int)type) + "|" + condition);
    }

    void Update()
    {
        if (_finished) return;
        float t = Time.realtimeSinceStartup - _t0;
        if (t >= 60f) Finish("OK");
        else if (t >= 150f) Finish("HARD_DEADLINE"); // 이론상 도달 불가(60s 선점) — 방어선
    }

    void Finish(string verdict)
    {
        if (_finished) return;
        _finished = true;
        Application.logMessageReceived -= OnLog;

        var sb = new StringBuilder();
        sb.AppendLine($"=== ProbeDRun verdict={verdict} scene={scenePath} window=60s errCount={_err} warnCount={_warn}");
        sb.AppendLine($"activeScene={SceneManager.GetActiveScene().name} frameCount={Time.frameCount} realtime={Time.realtimeSinceStartup:F1}");
        sb.AppendLine("--- play-phase log tail (up to 80 lines) ---");
        var lines = _logs.ToString().Split('\n');
        int take = Mathf.Min(lines.Length, 80);
        for (int i = lines.Length - take; i < lines.Length; i++) sb.AppendLine(lines[i]);
        File.WriteAllText(ProbeDRun.ReportPath, sb.ToString());

        SessionState.SetInt("ProbeDRunExitCode", verdict == "OK" ? 0 : 3);
        Debug.Log("[PROBE-D] 리포트 기록 완료 — Play 종료 요청 verdict=" + verdict);
        EditorApplication.isPlaying = false; // ExitingPlayMode(Phase 3) → EnteredEditMode → Exit(code)
    }
}
