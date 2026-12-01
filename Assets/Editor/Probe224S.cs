using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// [Probe224S] Test_10(TerritoryCombat) Play 검증 프로브 — 3단계 캡처 + 진단 로그 수집.
///  1) 검 장착: WeaponEquipManager.Equip(wood 계열) 호출 → 약 3초 후 게임뷰 캡처 1장(플레이어 시점 그대로)
///     + "[Weapon]" 진단 로그(그립 정렬 DATA / 팁-끝 진단 포함)를 리포트에 원문 수집.
///  2) 인벤 그리드: PlayerInventory에 재료·식료 5종 지급 → InventoryWindowUTK.Open() → 1초 후 캡처.
///  3) 폭탄 호: BombThrower 부재 시 AddComponent(RequiredComponent LineRenderer 자동) →
///     private StartCharge() 리플렉션 직접 호출(마우스 시뮬레이션 없음) → 라인 활성 후 캡처 → 해제.
/// 배치 진입: -executeMethod Probe224S.Run (—quit 금지, 프로브가 Exit 호출 — 실패 시에도 Exit).
/// 산출: TestOutput/probe224S_report.txt + probe224S_sword.png / probe224S_grid.png / probe224S_bomb.png.
/// 캡처 방식: Main Camera + URP SingleCameraRequest → ReadPixels → PNG(Probe224H/207 배치 실측 정상 패턴 재용).
///  ⚠️ 한계: UTK UI는 PanelSettings 화면 대상(Resources/UI/PanelSettings.asset m_TargetTexture: {fileID: 0})이라
///  카메라 렌더 RT에 미포함 — 캡처는 3D 씬만(검/호는 3D라 판독 충분). 그리드 창 UI 유효성은 [수집로그] 실측으로 대체.
/// </summary>
[InitializeOnLoad]
public static class Probe224S
{
    public const string Tag = "[Probe224S]";
    const string EntryTag = "Probe224S";
    const string ScenePath = "Assets/Scenes/TestScenes/Test_10_TerritoryCombat.unity";
    public const string OutDir = "C:/Unity/code/TestOutput";
    public const string ReportAbs = "C:/Unity/code/TestOutput/probe224S_report.txt";
    const string PhaseKey = "Probe224SPhase";

    static float _runAt;
    static int Phase { get { return SessionState.GetInt(PhaseKey, 0); } set { SessionState.SetInt(PhaseKey, value); } }

    static bool Armed()
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
            if (args[i] != null && args[i].Contains(EntryTag)) return true;
        return false;
    }

    static Probe224S()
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
            File.WriteAllText(ReportAbs, "=== Probe224S 시작 " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " ===\n");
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
            var hostGo = new GameObject("Probe224SHost") { hideFlags = HideFlags.HideAndDontSave };
            hostGo.AddComponent<Probe224SHost>();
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

    /// <summary>리포트 1행 추가(콘솔+파일). 로그 수집기의 재귀 방지용 AppendRaw 별도.</summary>
    public static void Log(string m)
    {
        Debug.Log(Tag + " " + m);
        AppendRaw(m);
    }

    /// <summary>파일에만 기록(콘솔 미출력) — logMessageReceived 핸들러 전용.</summary>
    public static void AppendRaw(string m)
    {
        try { File.AppendAllText(ReportAbs, DateTime.Now.ToString("HH:mm:ss.fff") + " " + m + "\n"); } catch { }
    }

    /// <summary>정상 종료 — 리포트 마감 + Play 종료 + 프로세스 Exit(0).</summary>
    public static void ExitOk(string reason)
    {
        Log("=== 종료: " + reason + " ===");
        Phase = 0;
        if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
        EditorApplication.Exit(0);
    }

    /// <summary>실패 종료 — 어떤 경우에도 Exit 호출(핑 방지).</summary>
    public static void FailExit(int code, string reason)
    {
        Log("❌ 실패 종료(code=" + code + "): " + reason);
        Phase = 0;
        if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
        EditorApplication.Exit(code);
    }
}

/// <summary>플레이 모드 구동부 — 장착/그리드/폭탄 호 단계 실행 + 카메라 캡처(URP 렌더 요청) + 로그 수집.</summary>
public class Probe224SHost : MonoBehaviour
{
    const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public | BindingFlags.Static;

    float _t0;
    int _step;
    bool _swordDone;

    void Start()
    {
        _t0 = Time.realtimeSinceStartup;
        Application.logMessageReceived += OnLog;
        Probe224S.Log("호스트 Start — 단계 타이머 기준 설정");
        Probe224S.Log("캡처 방식: URP SingleCameraRequest(Main Camera 렌더) — 한계: UTK UI는 패널이 화면 대상(m_TargetTexture: {fileID: 0})이라 카메라 RT에 미포함 → 3D 씬만 판독, 창 UI 유효성은 [수집로그] 실측으로 대체");
    }

    void OnDestroy()
    {
        Application.logMessageReceived -= OnLog;
    }

    /// <summary>진단 로그 원문 수집 — [Weapon]/[BombThrower]/[InventoryUTK]와 에러·예외 전부.</summary>
    void OnLog(string condition, string stackTrace, LogType type)
    {
        if (string.IsNullOrEmpty(condition)) return;
        bool hit = condition.Contains("[Weapon]") || condition.Contains("[BombThrower]") ||
                   condition.Contains("[InventoryUTK]") || condition.Contains("[ItemHoldManager]");
        if (hit) { Probe224S.AppendRaw("    [수집로그] " + condition); return; }
        if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
            Probe224S.AppendRaw("    [수집로그:" + type + "] " + condition);
    }

    void Update()
    {
        float t = Time.realtimeSinceStartup - _t0;
        try
        {
            switch (_step)
            {
                case 0: if (t >= 5f) { _step = 1; StepEquip(); } break;                                    // 부트 여유 후 장착
                case 1: if (t >= 8f) { _step = 2; Capture("probe224S_sword.png"); } break; // 장착 3초 후 캡처
                case 2: if (t >= 9f) { _step = 3; StepGridOpen(); } break;                                 // 재료 지급 + 창 오픈
                case 3: if (t >= 10f) { _step = 4; Capture("probe224S_grid.png"); } break; // 오픈 1초 후 캡처(UTK UI 미포함 — 3D만)
                case 4: if (t >= 11f) { _step = 5; StepBombArm(); } break;                                 // 호 라인 직접 활성
                case 5: if (t >= 12.5f) { _step = 6; Capture("probe224S_bomb.png"); } break;
                case 6: if (t >= 13.5f) { _step = 7; StepBombDisarm(); } break;
                case 7: if (t >= 14f) { _step = 8; Probe224S.ExitOk("3단계 캡처 완료(sword/grid/bomb)"); } break;
            }
            if (t > 120f && _step < 8) Probe224S.FailExit(2, "단계 타임아웃 — step=" + _step + " t=" + t.ToString("F1"));
        }
        catch (Exception e)
        {
            Probe224S.FailExit(3, "Update 예외(step=" + _step + "): " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
        }
    }

    // ── 1단계: 검 장착 ──
    void StepEquip()
    {
        var playerGo = GameObject.FindWithTag("Player");
        if (playerGo == null) { Probe224S.Log("❌ 플레이어 미발견(tag=Player) — 검 장착 스킵"); _swordDone = false; return; }
        var pt = playerGo.transform;
        Probe224S.Log("플레이어 발견: " + playerGo.name + " pos=" + pt.position.ToString("F2"));

        // 신규 full-id 경로(프로덕션 ItemData.id) 우선 → 실패 시 단축 id 폴백.
        // Equip은 내부에서 GLB 로드(Models/UserProvided/wood_sword) + 그립 정렬(+ DATA/팁 진단 로그) 수행.
        ProjectName.Systems.WeaponEquipManager.Equip("weapon_sword_wood", pt, ProjectName.Core.WeaponType.Sword);
        bool ok = ProjectName.Systems.WeaponEquipManager.IsEquipped;
        Probe224S.Log("장착 시도(weapon_sword_wood) → IsEquipped=" + ok +
                      ", CurrentId=" + ProjectName.Systems.WeaponEquipManager.CurrentId +
                      ", CurrentType=" + ProjectName.Systems.WeaponEquipManager.CurrentType);
        if (!ok)
        {
            ProjectName.Systems.WeaponEquipManager.Equip("wood_sword", pt, ProjectName.Core.WeaponType.Sword);
            ok = ProjectName.Systems.WeaponEquipManager.IsEquipped;
            Probe224S.Log("폴백 장착 시도(wood_sword) → IsEquipped=" + ok);
        }
        _swordDone = ok;
        var visual = ProjectName.Systems.WeaponEquipManager.CurrentVisual;
        if (visual == null) Probe224S.Log("⚠️ 장착 비주얼 null — 클립 모드만 전환(모델 로드 실패 근거는 [수집로그] 확인)");
        else
        {
            var bb = BoundsOf(visual);
            Probe224S.Log("장착 비주얼: " + visual.name + " parent=" + (visual.transform.parent != null ? visual.transform.parent.name : "null") +
                          " bounds size=" + bb.size.ToString("F2"));
        }
        if (!ok) Probe224S.Log("⚠️ 검 장착 실패 — 근거 로그는 위 [수집로그] 행 참조(캡처는 진행)");
    }

    // ── 2단계: 재료 지급 + 인벤 그리드 오픈 ──
    void StepGridOpen()
    {
        try
        {
            var inv = ProjectName.Core.PlayerInventory.Instance;
            if (inv == null) { Probe224S.Log("❌ PlayerInventory.Instance 부재 — 그리드 오픈 스킵"); return; }
            inv.AddItem(ProjectName.Core.PlayerInventory.Herb_Red, 3);
            inv.AddItem(ProjectName.Core.PlayerInventory.Fruit_Apple, 2);
            inv.AddItem(ProjectName.Core.PlayerInventory.Flower_Wild, 5);
            inv.AddItem(ProjectName.Core.PlayerInventory.Crop_Carrot, 4);
            inv.AddItem(ProjectName.Core.PlayerInventory.Mat_Wood, 10);
            Probe224S.Log("지급 실측(count): herb_red=" + inv.GetItemCount("herb_red") +
                          " fruit_apple=" + inv.GetItemCount("fruit_apple") +
                          " flower_wild=" + inv.GetItemCount("flower_wild") +
                          " crop_carrot=" + inv.GetItemCount("crop_carrot") +
                          " mat_wood=" + inv.GetItemCount("mat_wood"));

            ProjectName.UI.Toolkit.InventoryWindowUTK.Open();
            var win = ProjectName.UI.Toolkit.InventoryWindowUTK.Instance;
            Probe224S.Log("인벤 창 오픈 요청 — Instance=" + (win == null ? "null(스킵 근거)" : "있음 IsOpen=" + win.IsOpen));
        }
        catch (Exception e)
        {
            Probe224S.Log("❌ StepGridOpen 예외: " + e.GetType().Name + ": " + e.Message + " — 그리드 스킵");
        }
    }

    // ── 3단계: 폭탄 호 라인 직접 활성 ──
    void StepBombArm()
    {
        try
        {
            var playerGo = GameObject.FindWithTag("Player");
            if (playerGo == null) { Probe224S.Log("❌ 플레이어 미발견 — 폭탄 호 스킵"); return; }
            var bt = playerGo.GetComponent<ProjectName.Systems.BombThrower>();
            if (bt == null) bt = playerGo.AddComponent<ProjectName.Systems.BombThrower>();
            var lr = playerGo.GetComponent<LineRenderer>();
            Probe224S.Log("폭탄 투척 준비 — BombThrower=" + (bt != null) + ", LineRenderer=" + (lr != null) + "(RequireComponent 자동 부착)");

            var ty = typeof(ProjectName.Systems.BombThrower);
            var mi = ty.GetMethod("StartCharge", BindingFlags.NonPublic | BindingFlags.Instance);
            if (mi == null) { Probe224S.Log("❌ StartCharge 메서드 리플렉션 미발견 — 호 라인 스킵"); return; }
            mi.Invoke(bt, null);

            var fCharging = ty.GetField("_isCharging", F);
            var fLr = ty.GetField("_lr", F);
            var lr2 = fLr != null ? fLr.GetValue(bt) as LineRenderer : null;
            Probe224S.Log("호 라인 활성 — _isCharging=" + (fCharging != null ? fCharging.GetValue(bt) : "(필드없음)") +
                          ", _lr.enabled=" + (lr2 != null && lr2.enabled) +
                          ", positionCount=" + (lr2 != null ? lr2.positionCount : -1));
        }
        catch (Exception e)
        {
            Probe224S.Log("❌ StepBombArm 예외: " + e.GetType().Name + ": " + e.Message + " — 호 라인 스킵");
        }
    }

    void StepBombDisarm()
    {
        try
        {
            var playerGo = GameObject.FindWithTag("Player");
            var bt = playerGo != null ? playerGo.GetComponent<ProjectName.Systems.BombThrower>() : null;
            if (bt == null) return;
            var ty = typeof(ProjectName.Systems.BombThrower);
            var fCharging = ty.GetField("_isCharging", F);
            if (fCharging != null) fCharging.SetValue(bt, false);
            var fLr = ty.GetField("_lr", F);
            var lr = fLr != null ? fLr.GetValue(bt) as LineRenderer : null;
            if (lr != null) lr.enabled = false;
            Probe224S.Log("호 라인 해제 완료(_isCharging=false, _lr.enabled=false)");
        }
        catch (Exception e)
        {
            Probe224S.Log("❌ StepBombDisarm 예외: " + e.GetType().Name + ": " + e.Message);
        }
    }

    /// <summary>Main Camera + URP 단일 카메라 렌더 요청 → ReadPixels → PNG(Probe224H/207 배치 실측 정상 패턴 재용, 동기).
    ///  UTK UI는 패널이 화면 대상(m_TargetTexture: {fileID: 0})이라 카메라 렌더에 미포함 — 3D 씬만 캡처.</summary>
    void Capture(string file)
    {
        RenderTexture rt = null;
        Texture2D tex = null;
        try
        {
            var cam = Camera.main;
            if (cam == null)
            {
                Probe224S.Log("❌ 캡처 스킵(" + file + ") — Camera.main 없음");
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
            Directory.CreateDirectory(Probe224S.OutDir);
            File.WriteAllBytes(Path.Combine(Probe224S.OutDir, file), tex.EncodeToPNG());
            Probe224S.Log("캡처 완료(URP 렌더 요청): " + file + " cam=" + cam.gameObject.name + " rt=1024x576 (UTK UI 미포함 — 3D 씬만)");
        }
        catch (Exception e)
        {
            Probe224S.Log("❌ 캡처 예외(" + file + "): " + e.GetType().Name + ": " + e.Message);
        }
        finally
        {
            if (tex != null) Destroy(tex);
            if (rt != null) { RenderTexture.active = null; rt.Release(); Destroy(rt); }
        }
    }

    static Bounds BoundsOf(GameObject go)
    {
        var rends = go.GetComponentsInChildren<Renderer>(true);
        if (rends.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var b = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
        return b;
    }
}
