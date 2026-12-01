using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// [Probe224H] 말 스폰→탑승→질주 애니 Play 검증 프로브 — 자체 미니 씬(저장 없음, 기존 씬 무영향).
///  1) 빈 씬 생성 → Play → HorseMountSystem 인스턴스 확보(RuntimeInitializeOnLoad 자가부트 인스턴스 우선,
///     부재 시 AddComponent) → private SpawnHorse(Breeds[0], pos) 리플렉션 호출로 백마 1두 스폰.
///     스폰 직후 스케일/애니 컨트롤러 로그 실측(리포트 행). 실패 시 근거 기록 후 즉시 Exit(1).
///  2) 탑승: HorseEntity.state=Tamed 직접 세팅 → private static AttachSaddleVisual(h) 호출(안장 시각 부착) →
///     더미 플레이어 Transform을 _playerT 필드에 주입 → private Mount(h) 호출 → 1초 후 캡처(시트 스냅 확인).
///  3) 질주: _mounted 필드를 null로 해제(MountLocomotion.Tick의 매 프레임 Speed 덮어쓰기 차단) →
///     anim.SetFloat("Speed", 7.5f) → 1.5초 후 캡처(갈립 포즈) + 1초 후 추가 캡처(Rear 재발 2장 대조).
/// 리포트에 시트 localPosition·안장 bounds 상단·말 스케일 수치 기록.
/// 배치 진입: -executeMethod Probe224H.Run (—quit 금지, 프로브가 Exit 호출 — 어떤 경우에도 Exit 보장).
/// 캡처 방식: 프로브 카메라 + URP SingleCameraRequest → ReadPixels → PNG(선례 프로브 패턴 재용).
/// 산출: TestOutput/probe224H_report.txt + probe224H_mount.png / probe224H_gallop1.png / probe224H_gallop2.png.
/// </summary>
[InitializeOnLoad]
public static class Probe224H
{
    public const string Tag = "[Probe224H]";
    const string EntryTag = "Probe224H";
    public const string OutDir = "C:/Unity/code/TestOutput";
    public const string ReportAbs = "C:/Unity/code/TestOutput/probe224H_report.txt";
    const string PhaseKey = "Probe224HPhase";

    static float _runAt;
    static int Phase { get { return SessionState.GetInt(PhaseKey, 0); } set { SessionState.SetInt(PhaseKey, value); } }

    static bool Armed()
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
            if (args[i] != null && args[i].Contains(EntryTag)) return true;
        return false;
    }

    static Probe224H()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.update += Tick;
    }

    /// <summary>배치 진입점 — 빈 미니 씬 생성(저장 없음) + 리포트 헤더 + Play 진입 요청.</summary>
    public static void Run()
    {
        try
        {
            Directory.CreateDirectory(OutDir);
            File.WriteAllText(ReportAbs, "=== Probe224H 시작 " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " ===\n");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Log("미니 씬 생성: '" + scene.name + "'(저장 없음 — 활성 씬으로 자동 설정)");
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
            var hostGo = new GameObject("Probe224HHost") { hideFlags = HideFlags.HideAndDontSave };
            hostGo.AddComponent<Probe224HHost>();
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

/// <summary>플레이 모드 구동부 — 스폰/탑승/질주 단계 실행 + 프로브 카메라 캡처 + 로그 수집.</summary>
public class Probe224HHost : MonoBehaviour
{
    const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public | BindingFlags.Static;
    const string HorseGoName = "WildHorse_백마";

    float _t0;
    int _step;
    Camera _probeCam;

    void Start()
    {
        _t0 = Time.realtimeSinceStartup;
        Application.logMessageReceived += OnLog;
        var lightGo = new GameObject("Probe224H_Light");
        var li = lightGo.AddComponent<Light>();
        li.type = LightType.Directional;
        li.shadows = LightShadows.Soft;
        lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        Probe224H.Log("호스트 Start — 미니 씬 디렉셔널 라이트 1개 추가(가시성)");
    }

    void OnDestroy()
    {
        Application.logMessageReceived -= OnLog;
    }

    void OnLog(string condition, string stackTrace, LogType type)
    {
        if (string.IsNullOrEmpty(condition)) return;
        if (condition.Contains("[Horse]") || condition.Contains("[MountGround]"))
        {
            Probe224H.AppendRaw("    [수집로그] " + condition);
            return;
        }
        if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
            Probe224H.AppendRaw("    [수집로그:" + type + "] " + condition);
    }

    void Update()
    {
        float t = Time.realtimeSinceStartup - _t0;
        try
        {
            switch (_step)
            {
                case 0: if (t >= 2f) { _step = 1; StepEnsureSystem(); } break;
                case 1: if (t >= 3f) { _step = 2; StepSpawnHorse(); } break;
                case 2: if (t >= 4f) { _step = 3; if (!StepVerifyHorse()) return; } break;      // 실패 시 내부에서 Exit(1)
                case 3: if (t >= 5f) { _step = 4; StepMount(); } break;
                case 4: if (t >= 6f) { _step = 5; CaptureWorld("probe224H_mount.png"); } break; // 탑승 1초 후
                case 5: if (t >= 6.5f) { _step = 6; StepGallop(); } break;
                case 6: if (t >= 8f) { _step = 7; LogGallopState("gallop1"); CaptureWorld("probe224H_gallop1.png"); } break; // SetFloat 1.5초 후
                case 7: if (t >= 9f) { _step = 8; LogGallopState("gallop2"); CaptureWorld("probe224H_gallop2.png"); } break; // 1초 후 재캡처
                case 8: if (t >= 10f) { _step = 9; Probe224H.ExitOk("스폰/탑승/질주 캡처 3장 완료"); } break;
            }
            if (t > 120f && _step < 9) Probe224H.FailExit(2, "단계 타임아웃 — step=" + _step + " t=" + t.ToString("F1"));
        }
        catch (Exception e)
        {
            Probe224H.FailExit(3, "Update 예외(step=" + _step + "): " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
        }
    }

    // ── 1단계: 시스템 인스턴스 확보 ──
    ProjectName.Systems.HorseMountSystem _sys;

    void StepEnsureSystem()
    {
        _sys = UnityEngine.Object.FindAnyObjectByType<ProjectName.Systems.HorseMountSystem>();
        if (_sys != null)
        {
            Probe224H.Log("HorseMountSystem 기존 인스턴스 발견(RuntimeInitializeOnLoad 자가부트) — 재사용");
            return;
        }
        var go = new GameObject("Probe224H_HorseSystem");
        _sys = go.AddComponent<ProjectName.Systems.HorseMountSystem>();
        Probe224H.Log("HorseMountSystem 부재 — 신규 GameObject AddComponent 부트");
    }

    // ── 2단계: SpawnHorse 리플렉션 호출 ──
    void StepSpawnHorse()
    {
        var ty = typeof(ProjectName.Systems.HorseMountSystem);
        var breedsField = ty.GetField("Breeds", BindingFlags.NonPublic | BindingFlags.Static);
        var breeds = breedsField != null ? breedsField.GetValue(null) as Array : null;
        if (breeds == null || breeds.Length == 0)
        {
            Probe224H.FailExit(1, "❌ Breeds 배열 리플렉션 실패(null/빈 배열) — 말 스폰 불가");
            return;
        }
        var spec = breeds.GetValue(0);
        var spawnMi = ty.GetMethod("SpawnHorse", BindingFlags.NonPublic | BindingFlags.Instance);
        if (spawnMi == null)
        {
            Probe224H.FailExit(1, "❌ SpawnHorse 메서드 리플렉션 실패 — 말 스폰 불가");
            return;
        }
        spawnMi.Invoke(_sys, new object[] { spec, new Vector3(0f, 0.1f, 6f) });
        Probe224H.Log("SpawnHorse(Breeds[0]) 호출 완료 — 스폰 위치 (0, 0.1, 6)");
    }

    // ── 3단계: 스폰 실측 검증(스케일/애니 컨트롤러/bounds) — 실패 시 Exit(1) 무조건 ──
    GameObject _horse;

    bool StepVerifyHorse()
    {
        _horse = GameObject.Find(HorseGoName);
        if (_horse == null)
        {
            Probe224H.FailExit(1, "❌ '" + HorseGoName + "' 미발견 — 스폰 실패. 근거: 위 [수집로그]의 [Horse] 행(리소스 로드 실패 여부)");
            return false;
        }
        var t = _horse.transform;
        var bb = BoundsOf(_horse);
        float horizMax = Mathf.Max(bb.size.x, bb.size.z);
        Probe224H.Log("말 스폰 실측: name=" + _horse.name + " pos=" + t.position.ToString("F2") +
                      " lossyScale=" + t.lossyScale.ToString("F3") +
                      " bounds size=" + bb.size.ToString("F2") + " (수평최대=" + horizMax.ToString("F2") + "m)");
        var anim = _horse.GetComponentInChildren<Animator>();
        if (anim == null) Probe224H.Log("⚠️ 말 Animator 없음 — 탑승 애니 검증 불가(리포트에 기록)");
        else Probe224H.Log("말 애니메이터: ctrl=" + (anim.runtimeAnimatorController != null ? anim.runtimeAnimatorController.name : "null"));
        return true;
    }

    // ── 4단계: 안장 부착 + 더미 플레이어 주입 + Mount ──
    ProjectName.Systems.HorseMountSystem.HorseEntity _entity;

    void StepMount()
    {
        var ty = typeof(ProjectName.Systems.HorseMountSystem);
        var horsesField = ty.GetField("_horses", BindingFlags.NonPublic | BindingFlags.Instance);
        var horses = horsesField != null
            ? horsesField.GetValue(_sys) as List<ProjectName.Systems.HorseMountSystem.HorseEntity>
            : null;
        if (horses == null || horses.Count == 0)
        {
            Probe224H.FailExit(1, "❌ _horses 리스트 비어있음 — 엔티티 없음. 근거: 위 [수집로그] [Horse] 행");
            return;
        }
        _entity = horses[0];

        // 탑승 전제(Update 경로의 길들이기 E키 게이트)를 우회하지 않고 상태를 직접 충족:
        // state=Tamed 세팅 + 안장 시각 부착(시트 스냅 경로 활성화) → Mount는 _mounted/_playerT 게이트만 확인.
        _entity.state = ProjectName.Systems.HorseMountSystem.HorseState.Tamed;
        var attachMi = ty.GetMethod("AttachSaddleVisual", BindingFlags.NonPublic | BindingFlags.Static);
        if (attachMi != null) attachMi.Invoke(null, new object[] { _entity });
        else Probe224H.Log("⚠️ AttachSaddleVisual 리플렉션 실패 — 안장 시각 없이 진행(시트 폴백 높이)");

        var player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        player.name = "Probe224H_Player";
        player.transform.position = _horse.transform.position + new Vector3(1.5f, 1f, 0f);
        var playerT = player.transform;

        var fPlayerT = ty.GetField("_playerT", BindingFlags.NonPublic | BindingFlags.Instance);
        if (fPlayerT == null) { Probe224H.FailExit(1, "❌ _playerT 필드 리플렉션 실패 — Mount 전제 불충족"); return; }
        fPlayerT.SetValue(_sys, playerT);

        var mountMi = ty.GetMethod("Mount", BindingFlags.NonPublic | BindingFlags.Instance);
        if (mountMi == null) { Probe224H.FailExit(1, "❌ Mount 메서드 리플렉션 실패"); return; }
        mountMi.Invoke(_sys, new object[] { _entity });

        bool mounted = ProjectName.Systems.HorseMountSystem.IsMounted;
        var saddle = _horse.transform.Find("SaddleVisual");
        float saddleTopWorld = -1f;
        if (saddle != null)
        {
            var sb = BoundsOf(saddle.gameObject);
            saddleTopWorld = sb.max.y;
        }
        Probe224H.Log("탑승 실측: IsMounted=" + mounted +
                      " playerParent=" + (playerT.parent != null ? playerT.parent.name : "null") +
                      " playerLocalPos=" + playerT.localPosition.ToString("F3") +
                      " playerLocalScale=" + playerT.localScale.ToString("F3") +
                      " saddleTopWorldY=" + saddleTopWorld.ToString("F2") +
                      " (안장 부재 시 시트 폴백 높이 사용 — localPosition 값으로 판별)");
    }

    // ── 5단계: 질주 — Speed 덮어쓰기 차단 후 SetFloat ──
    void StepGallop()
    {
        var ty = typeof(ProjectName.Systems.HorseMountSystem);
        var fMounted = ty.GetField("_mounted", BindingFlags.NonPublic | BindingFlags.Instance);
        if (fMounted != null) fMounted.SetValue(_sys, null);   // Tick이 Speed를 입력값(0)으로 덮어쓰는 것 차단
        if (_entity != null && _entity.anim != null)
        {
            _entity.anim.SetFloat("Speed", 7.5f);
            Probe224H.Log("질주 트리거 — anim.SetFloat(\"Speed\", 7.5f), GetFloat 확인=" + _entity.anim.GetFloat("Speed").ToString("F2") +
                          "(_mounted 필드는 null로 해제 — 컨트롤러 전이 임계가 Gallop 상태로 유도)");
        }
        else Probe224H.Log("❌ 말 Animator 부재 — Speed 세팅 스킵(질주 캡처는 현재 포즈)");
    }

    void LogGallopState(string label)
    {
        try
        {
            if (_entity == null || _entity.anim == null) return;
            var infos = _entity.anim.GetCurrentAnimatorClipInfo(0);
            string clip = infos.Length > 0 ? infos[0].clip.name : "(클립없음)";
            Probe224H.Log("질주 상태(" + label + "): currentClip=" + clip +
                          " Speed=" + _entity.anim.GetFloat("Speed").ToString("F2") +
                          " horsePos=" + _horse.transform.position.ToString("F2"));
        }
        catch (Exception e)
        {
            Probe224H.Log("⚠️ 클립 조회 실패(" + label + "): " + e.Message);
        }
    }

    /// <summary>프로브 카메라 + URP 단일 카메라 렌더 요청 → PNG(선례 프로브 동기 캡처 패턴 재용).</summary>
    void CaptureWorld(string file)
    {
        RenderTexture rt = null;
        Texture2D tex = null;
        try
        {
            if (_horse == null) { Probe224H.Log("❌ 캡처 스킵(" + file + ") — 말 오브젝트 없음"); return; }
            var bb = BoundsOf(_horse);
            if (_probeCam == null)
            {
                var go = new GameObject("Probe224H_Cam");
                _probeCam = go.AddComponent<Camera>();
                _probeCam.fieldOfView = 50f;
                _probeCam.clearFlags = CameraClearFlags.Color;
                _probeCam.backgroundColor = new Color(0.08f, 0.08f, 0.16f);
            }
            Vector3 center = bb.center;
            _probeCam.transform.position = center + new Vector3(0f, 3f, -8f);
            _probeCam.transform.rotation = Quaternion.LookRotation(center + Vector3.up * 0.5f - _probeCam.transform.position, Vector3.up);

            rt = new RenderTexture(1024, 576, 24, RenderTextureFormat.ARGB32);
            var req = new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = rt };
            RenderPipeline.SubmitRenderRequest(_probeCam, req);
            RenderTexture.active = rt;
            tex = new Texture2D(1024, 576, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1024, 576), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            Directory.CreateDirectory(Probe224H.OutDir);
            File.WriteAllBytes(Path.Combine(Probe224H.OutDir, file), tex.EncodeToPNG());
            Probe224H.Log("캡처 완료: " + file + " boundsSize=" + bb.size.ToString("F2") + " camPos=" + _probeCam.transform.position.ToString("F2"));
        }
        catch (Exception e)
        {
            Probe224H.Log("❌ 캡처 예외(" + file + "): " + e.GetType().Name + ": " + e.Message);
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
