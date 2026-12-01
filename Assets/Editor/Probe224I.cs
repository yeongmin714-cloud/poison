using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// [Probe224I] 실내 씬(Test_PlayerCastleInterior) Play 검증 프로브 — 부트 확인 + 더미 타격 + 건설 창 캡처.
///  1) 씬 개봉 → Play → 실내 부트(PlayerCastleInteriorPlaytest Awake) 완료 대기 약 2초 + 여유.
///  2) 검증 로그: 플레이어(tag=Player)에 PlayerCombat/PlayerHealth/PlayerStats 존재,
///     재료 지급 수치(PlayerInventory.GetItemCount — 부트의 1회성 지급분 실측),
///     훈련 더미(CombatTrainingDummy) 2기 존재(부재 시 Create 보완) → 더미 TakeDamage 직접 호출
///     (HP 감소 전/후 수치 리포트 기록 — 컴포넌트 자체 로그도 [수집로그]로 원문 수집) → 방 시점 캡처 1장.
///  3) 건설 창: ConstructionWindowUTK.Open() 공개 진입점 호출(RuntimeInitializeOnLoad 자가부트 + UIRoot 직결)
///     → 1초 후 캡처 1장. 오픈 실패 시 근거 기록 후 스킵.
/// 배치 진입: -executeMethod Probe224I.Run (—quit 금지, 프로브가 Exit 호출 — 어떤 경우에도 Exit 보장).
/// 산출: TestOutput/probe224I_report.txt + probe224I_room.png / probe224I_construction.png.
/// 캡처 방식: Main Camera + URP SingleCameraRequest → ReadPixels → PNG(Probe224H/207 배치 실측 정상 패턴 재용).
///  ⚠️ 한계: UTK UI(건설 창 등)는 PanelSettings 화면 대상(Resources/UI/PanelSettings.asset m_TargetTexture: {fileID: 0})이라
///  카메라 렌더 RT에 미포함 — 캡처는 3D 실내 방만 판독. 창 오픈 유효성은 IsOpen 실측 + [수집로그]로 대체 판정.
/// </summary>
[InitializeOnLoad]
public static class Probe224I
{
    public const string Tag = "[Probe224I]";
    const string EntryTag = "Probe224I";
    const string ScenePath = "Assets/Scenes/TestScenes/Test_PlayerCastleInterior.unity";
    public const string OutDir = "C:/Unity/code/TestOutput";
    public const string ReportAbs = "C:/Unity/code/TestOutput/probe224I_report.txt";
    const string PhaseKey = "Probe224IPhase";

    static float _runAt;
    static int Phase { get { return SessionState.GetInt(PhaseKey, 0); } set { SessionState.SetInt(PhaseKey, value); } }

    static bool Armed()
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
            if (args[i] != null && args[i].Contains(EntryTag)) return true;
        return false;
    }

    static Probe224I()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.update += Tick;
    }

    /// <summary>배치 진입점 — 리포트 헤더 + 씬 개봉 + Play 진입 요청.</summary>
    public static void Run()
    {
        try
        {
            Directory.CreateDirectory(OutDir);
            File.WriteAllText(ReportAbs, "=== Probe224I 시작 " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " ===\n");
            Log("씬 개봉: " + ScenePath);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            _runAt = Time.realtimeSinceStartup;
            Phase = 1;
        }
        catch (Exception e)
        {
            Log("❌ Run 예외: " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
            EditorApplication.Exit(1);
        }
    }

    static void Tick()
    {
        if (!Armed()) return;
        if (Phase == 1 && !EditorApplication.isPlaying)
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if (Time.realtimeSinceStartup - _runAt > 180f)
                {
                    Log("❌ Play 진입 타임아웃(180초) — 실패 종료");
                    EditorApplication.Exit(1);
                    return;
                }
                Log("Play 진입 요청");
                EditorApplication.isPlaying = true;
            }
        }
    }

    static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (!Armed()) return;
        if (state == PlayModeStateChange.EnteredPlayMode && Phase < 2)
        {
            Phase = 2;
            var hostGo = new GameObject("Probe224IHost") { hideFlags = HideFlags.HideAndDontSave };
            hostGo.AddComponent<Probe224IHost>();
            Log("호스트 생성 — 시퀀스 개시");
        }
        else if (state == PlayModeStateChange.ExitingPlayMode && Phase == 2)
        {
            Phase = 3;
        }
        else if (state == PlayModeStateChange.EnteredEditMode && Phase >= 3)
        {
            Phase = 0;
            Log("편집모드 복귀 — Exit(0)");
            EditorApplication.Exit(0);
        }
    }

    public static void Log(string m)
    {
        Debug.Log(Tag + " " + m);
        AppendRaw(m);
    }

    public static void AppendRaw(string m)
    {
        try { File.AppendAllText(ReportAbs, DateTime.Now.ToString("HH:mm:ss.fff") + " " + m + "\n"); } catch { }
    }

    public static void ExitOk(string reason)
    {
        Log("=== 종료: " + reason + " ===");
        Phase = 0;
        if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
        EditorApplication.Exit(0);
    }

    public static void FailExit(int code, string reason)
    {
        Log("❌ 실패 종료(code=" + code + "): " + reason);
        Phase = 0;
        if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
        EditorApplication.Exit(code);
    }
}

/// <summary>플레이 모드 구동부 — 부트 검증/더미 타격/건설 창 오픈 + 카메라 캡처(URP 렌더 요청) + 로그 수집.</summary>
public class Probe224IHost : MonoBehaviour
{
    float _t0;
    int _step;

    void Start()
    {
        _t0 = Time.realtimeSinceStartup;
        Application.logMessageReceived += OnLog;
        Probe224I.Log("호스트 Start — 단계 타이머 기준 설정");
        Probe224I.Log("캡처 방식: URP SingleCameraRequest(Main Camera 렌더) — 한계: UTK UI(건설 창 등)는 패널이 화면 대상이라 카메라 RT에 미포함 → 3D 방만 판독, 창 오픈 유효성은 IsOpen/[수집로그] 실측으로 대체");
    }

    void OnDestroy()
    {
        Application.logMessageReceived -= OnLog;
    }

    /// <summary>부트/더미/건설 관련 로그 원문 수집 + 에러·예외 전부.</summary>
    void OnLog(string condition, string stackTrace, LogType type)
    {
        if (string.IsNullOrEmpty(condition)) return;
        bool hit = condition.Contains("[PlayerCastleInteriorPlaytest]") ||
                   condition.Contains("[CombatTrainingDummy]") ||
                   condition.Contains("[ConstructionUTK]") ||
                   condition.Contains("[ConstructionManager]") ||
                   condition.Contains("[ConstructionHologram]");
        if (hit) { Probe224I.AppendRaw("    [수집로그] " + condition); return; }
        if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
            Probe224I.AppendRaw("    [수집로그:" + type + "] " + condition);
    }

    void Update()
    {
        float t = Time.realtimeSinceStartup - _t0;
        try
        {
            switch (_step)
            {
                case 0: if (t >= 3f) { _step = 1; StepVerifyBootAndStrike(); } break;                        // 부트 완료 대기 2초 + 여유
                case 1: if (t >= 5.5f) { _step = 2; Capture("probe224I_room.png"); } break;  // 방 시점 캡처(3D)
                case 2: if (t >= 6.5f) { _step = 3; StepOpenConstruction(); } break;                          // 건설 창 오픈
                case 3: if (t >= 7.5f) { _step = 4; Capture("probe224I_construction.png"); } break; // 오픈 1초 후(UTK UI 미포함 — 3D만)
                case 4: if (t >= 8.5f) { _step = 5; Probe224I.ExitOk("부트 검증 + 더미 타격 + 건설 창 캡처 완료"); } break;
            }
            if (t > 120f && _step < 5) Probe224I.FailExit(2, "단계 타임아웃 — step=" + _step + " t=" + t.ToString("F1"));
        }
        catch (Exception e)
        {
            Probe224I.FailExit(3, "Update 예외(step=" + _step + "): " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
        }
    }

    // ── 1단계: 부트 검증 + 더미 타격 ──
    void StepVerifyBootAndStrike()
    {
        try
        {
            var player = GameObject.FindWithTag("Player");
            if (player == null)
            {
                Probe224I.Log("❌ 플레이어(tag=Player) 미발견 — 부트 실패 추정. 근거: [수집로그]의 부트 행 확인");
            }
            else
            {
                bool hasCombat = player.GetComponent<ProjectName.Systems.PlayerCombat>() != null;
                bool hasHealth = player.GetComponent<ProjectName.Core.PlayerHealth>() != null;
                bool hasStats = player.GetComponent<ProjectName.Core.PlayerStats>() != null;
                Probe224I.Log("플레이어 컴포넌트 실측: " + player.name +
                              " PlayerCombat=" + hasCombat + " PlayerHealth=" + hasHealth + " PlayerStats=" + hasStats +
                              " pos=" + player.transform.position.ToString("F2"));
            }

            var inv = ProjectName.Core.PlayerInventory.Instance;
            if (inv == null)
            {
                Probe224I.Log("❌ PlayerInventory.Instance 부재 — 재료 수치 확인 불가(부트 실패 근거)");
            }
            else
            {
                Probe224I.Log("재료 지급 실측(count): mat_wood=" + inv.GetItemCount("mat_wood") +
                              " mat_stone=" + inv.GetItemCount("mat_stone") +
                              " iron_ore=" + inv.GetItemCount("iron_ore") +
                              " mat_boar_leather=" + inv.GetItemCount("mat_boar_leather") +
                              " crystal_shard=" + inv.GetItemCount("crystal_shard"));
            }

            var dummies = UnityEngine.Object.FindObjectsByType<ProjectName.Systems.CombatTrainingDummy>(FindObjectsSortMode.None);
            Probe224I.Log("훈련 더미 실측: " + dummies.Length + "기");
            if (dummies.Length == 0)
            {
                Probe224I.Log("⚠️ 더미 0기 — 부트 스폰 누락 추정, 프로브가 보완 생성 2기(근거 기록)");
                ProjectName.Systems.CombatTrainingDummy.Create(new Vector3(2.5f, 0f, 1f));
                ProjectName.Systems.CombatTrainingDummy.Create(new Vector3(5f, 0f, 2f));
                dummies = UnityEngine.Object.FindObjectsByType<ProjectName.Systems.CombatTrainingDummy>(FindObjectsSortMode.None);
                Probe224I.Log("보완 생성 후 더미 수: " + dummies.Length + "기");
            }

            for (int i = 0; i < dummies.Length; i++)
            {
                var d = dummies[i];
                if (d == null) continue;
                float before = d.CurrentHP;
                d.TakeDamage(30f, Vector3.forward, "probe");
                LogDummyStrike(d, i, before);
            }
        }
        catch (Exception e)
        {
            Probe224I.Log("❌ StepVerifyBootAndStrike 예외: " + e.GetType().Name + ": " + e.Message + " — 후속 단계 계속");
        }
    }

    void LogDummyStrike(ProjectName.Systems.CombatTrainingDummy d, int i, float before)
    {
        Probe224I.Log("더미[" + i + "] 타격 실측: HP " + before.ToString("F0") + " → " + d.CurrentHP.ToString("F0") +
                      " / max " + d.MaxHP.ToString("F0") + " (감소 " + (before - d.CurrentHP).ToString("F0") + ")");
    }

    // ── 2단계: 건설 창 오픈 ──
    void StepOpenConstruction()
    {
        try
        {
            ProjectName.UI.Toolkit.ConstructionWindowUTK.Open();
            var inst = ProjectName.UI.Toolkit.ConstructionWindowUTK.Instance;
            Probe224I.Log("건설 창 오픈 요청 — Instance=" + (inst == null ? "null(스킵 근거)" : "있음 IsOpen=" + inst.IsOpen));
            if (inst == null || !inst.IsOpen)
                Probe224I.Log("⚠️ 건설 창 오픈 실패 추정 — 근거: [수집로그]의 [ConstructionUTK] UIRoot 미준비 여부 확인");
        }
        catch (Exception e)
        {
            Probe224I.Log("❌ StepOpenConstruction 예외: " + e.GetType().Name + ": " + e.Message + " — 건설 창 스킵");
        }
    }

    /// <summary>Main Camera + URP 단일 카메라 렌더 요청 → ReadPixels → PNG(Probe224H/207 배치 실측 정상 패턴 재용, 동기).
    ///  UTK UI(건설 창 등)는 패널이 화면 대상(m_TargetTexture: {fileID: 0})이라 카메라 렌더에 미포함 — 3D 방만 캡처.</summary>
    void Capture(string file)
    {
        RenderTexture rt = null;
        Texture2D tex = null;
        try
        {
            var cam = Camera.main;
            if (cam == null)
            {
                Probe224I.Log("❌ 캡처 스킵(" + file + ") — Camera.main 없음");
                return;
            }
            rt = new RenderTexture(1024, 576, 24, RenderTextureFormat.ARGB32);
            var req = new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = rt };
            RenderPipeline.SubmitRenderRequest(cam, req);
            RenderTexture.active = rt;
            tex = new Texture2D(1024, 576, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1024, 576), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            Directory.CreateDirectory(Probe224I.OutDir);
            File.WriteAllBytes(Path.Combine(Probe224I.OutDir, file), tex.EncodeToPNG());
            Probe224I.Log("캡처 완료(URP 렌더 요청): " + file + " cam=" + cam.gameObject.name + " rt=1024x576 (UTK UI 미포함 — 3D 방만)");
        }
        catch (Exception e)
        {
            Probe224I.Log("❌ 캡처 예외(" + file + "): " + e.GetType().Name + ": " + e.Message);
        }
        finally
        {
            if (tex != null) Destroy(tex);
            if (rt != null) { RenderTexture.active = null; rt.Release(); Destroy(rt); }
        }
    }
}
