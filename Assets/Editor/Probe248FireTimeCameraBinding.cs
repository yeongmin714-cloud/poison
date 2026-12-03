// [248차 P0-자가검증 v2] 발사 시점 카메라 바인딩 프로브 — 배치 무인 실행(사용자 "네가 직접 확인" 지시).
// v1 결과: 프레임 300 시점 바인딩 완전 정상(추적·단일 인스턴스·무억제) → 오전의 원점 상태는
//          시간 의존(늦은 촬발) 또는 에디터 세션 전용 요인으로 판정 → v2는 장시간 관측+이상 즉시 포착.
//  1) 씬 오픈 → 플레이 진입 → 최대 24000프레임(게임시간 수 분) 관측
//  2) 30프레임마다 카메라 위치 감시 — 원점 매몰/급점프/정적 참조 변화 시 즉시 스냅샷 기록+발호 1회
//  3) 종료 시 최종 스냅샷 + 발호 1회 + 경로 요약
// 결과: C:/Unity/code/Probe248_result.txt(이상 분행 append) + probe248_run.log의 [207차]/[BowAim]/렌더바인딩 행
// 로직 무변경 — 관측 전용. 도메인 리로드 대비 SessionState 스테이지(214차 선례).
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ProjectName.Systems;

[InitializeOnLoad]
public static class Probe248FireTimeCameraBinding
{
    const string StageKey = "Probe248.Stage";
    const string ScenePath = "Assets/Scenes/TestScenes/Test_PlayerCastleInterior.unity";
    const string ResultPath = "C:/Unity/code/Probe248_result.txt";
    const int ObserveFrames = 24000;
    const int CheckInterval = 30;
    const int MaxFires = 3;

    static Vector3 _prevCamPos;
    static bool _prevValid;
    static int _fireCount;
    static PlayerCombat _combat;

    static Probe248FireTimeCameraBinding()
    {
        EditorApplication.update += Tick;
    }

    public static void Entry()
    {
        SessionState.SetString(StageKey, "boot");
        Debug.Log("[Probe248] Entry — 스테이지=boot");
    }

    static void Tick()
    {
        string stage = SessionState.GetString(StageKey, "");
        if (stage == "boot")
        {
            if (EditorApplication.isUpdating || EditorApplication.isCompiling) return;
            SessionState.SetString(StageKey, "observe");
            Debug.Log("[Probe248] 씬 오픈 + 플레이 진입 요청");
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.EnterPlaymode();
            return;
        }
        if (stage != "observe" || !EditorApplication.isPlaying) return;

        Camera cam = PlayerMovement.FollowCamera;
        if (cam == null) return;
        Vector3 pos = cam.transform.position;

        if (Time.frameCount >= ObserveFrames)
        {
            EditorApplication.update -= Tick;
            File.AppendAllText(ResultPath, $"=== 종료 시점(frameCount={Time.frameCount}, time={Time.time:F1}s) ===\n{Snapshot()}\n");
            Fire(true);
            Debug.Log("[Probe248] 관측 종료 — 배치 종료");
            EditorApplication.Exit(0);
            return;
        }

        if (Time.frameCount % CheckInterval != 0) return;
        bool anomaly = false;
        string why = "";
        if (pos.sqrMagnitude < 0.7f) { anomaly = true; why = "원점 매몰"; }
        else if (_prevValid && Vector3.Distance(pos, _prevCamPos) > 5f) { anomaly = true; why = "급점프>5m"; }
        if (anomaly)
        {
            File.AppendAllText(ResultPath,
                $"[이상 frameCount={Time.frameCount} t={Time.time:F1}s] {why} camPos={pos:F2} → {Snapshot()}\n");
            Fire(false);
        }
        _prevCamPos = pos;
        _prevValid = true;
    }

    static string Snapshot()
    {
        Camera follow = PlayerMovement.FollowCamera;
        Camera tracked = PlayerMovement.TrackedAimCamera;
        var pms = Object.FindObjectsByType<PlayerMovement>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        return $"PM인스턴스={pms.Length} Follow={(follow == null ? "<부재>" : $"{follow.name}(id={follow.GetInstanceID()}) pos={follow.transform.position:F2}")} " +
               $"Tracked={(tracked == null ? "<부재>" : $"id={tracked.GetInstanceID()}")} " +
               $"Suppressed={PlayerMovement.CameraFollowSuppressed} | {PlayerMovement.DescribeRenderCameraBinding()}";
    }

    // currentDrawRelease=true — 정상 드로-릴리즈 경로로 통과시켜 ResolveBowAimCamera→T0-4 스냅샷 유도.
    // false였던 v1은 "unauthorized shot dispatch" 즉시 취소로 카메라 경로 미도달(프로브 아티팩트).
    static void Fire(bool final)
    {
        if (_fireCount >= MaxFires) return;
        if (_combat == null) _combat = Object.FindFirstObjectByType<PlayerCombat>();
        if (_combat == null) return;
        BowAimState.CaptureReleaseAimScreenPoint(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
        MethodInfo m = _combat.GetType().GetMethod("TryBowShot", BindingFlags.NonPublic | BindingFlags.Instance);
        if (m == null) return;
        try
        {
            m.Invoke(_combat, new object[] { 1f, true });
            _fireCount++;
            File.AppendAllText(ResultPath,
                $"[발호#{_fireCount} final={final} frameCount={Time.frameCount} t={Time.time:F1}s] Screen={Screen.width}x{Screen.height}\n");
        }
        catch (System.Exception e)
        {
            File.AppendAllText(ResultPath, $"[발호 예외] {e}\n");
        }
    }
}
