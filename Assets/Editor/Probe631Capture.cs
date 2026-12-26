// [631차] Test_11 종별 근접 프레임 캡처 프로브 — griffin/lizard/rabbit/wolf 육안 결함(하늘향 걷기·관절 꺾임) 시각 증거 수집.
// 사용: Unity.exe -batchmode -projectPath <proj> -executeMethod Probe631Capture.Run -logFile TestOutput/probe631_capture.log
// 산출: TestOutput/captures631/<종>_<NN>.png (종당 최대 8장·0.5s 간격·측면 카메라) + TestOutput/probe631_capture_report.txt
// 구조: Probe622Anim 정패턴 계승(InitializeOnLoad+playModeStateChanged+Exit) + 캡처 상태머신.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

[InitializeOnLoad]
public static class Probe631Capture
{
    static Probe631Capture() { EditorApplication.playModeStateChanged -= OnPM; EditorApplication.playModeStateChanged += OnPM; Debug.Log("[PROBE-631] wire OK"); }

    const string EntryTag = "Probe631Capture";
    const string PhaseKey = "Probe631Phase";
    const string SceneKey = "Probe631Scene";
    public const string ReportPath = "TestOutput/probe631_capture_report.txt";

    public static void Run()
    {
        if (!Armed) { Debug.LogWarning("[PROBE-631] 미무장"); return; }
        SessionState.SetInt(PhaseKey, 1);
        SessionState.SetString(SceneKey, "Assets/Scenes/TestScenes/Test_11_AnimationShowcase.unity");
        EditorSceneManager.OpenScene("Assets/Scenes/TestScenes/Test_11_AnimationShowcase.unity", OpenSceneMode.Single);
        EditorApplication.isPlaying = true;
    }

    static bool Armed
    {
        get
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (args[i] != null && (args[i].Contains(EntryTag) || args[i].Contains("Probe631Host"))) return true;
            return false;
        }
    }

    static int Phase { get { return SessionState.GetInt(PhaseKey, 0); } set { SessionState.SetInt(PhaseKey, value); } }

    static void OnPM(PlayModeStateChange state)
    {
        if (!Armed) return;
        if (state == PlayModeStateChange.EnteredPlayMode && Phase < 2)
        {
            Phase = 2;
            var hostGo = new GameObject("Probe631Host") { hideFlags = HideFlags.HideAndDontSave };
            var host = hostGo.AddComponent<Probe631Host>();
            var args2 = System.Environment.GetCommandLineArgs();
            bool dump = false;
            foreach (var a in args2) if (a != null && a.Contains("RunDump")) dump = true;
            host.dumpOnly = dump;
            Debug.Log("[PROBE-631] 호스트 생성 dumpOnly=" + dump);
        }
        else if (state == PlayModeStateChange.EnteredEditMode && Phase >= 3)
        {
            Phase = 0;
            EditorApplication.Exit(SessionState.GetInt("Probe631Exit", 0));
        }
        else if (state == PlayModeStateChange.ExitingPlayMode && Phase == 2)
        {
            Phase = 3;
        }
    }
}

public class Probe631Host : MonoBehaviour
{
    static readonly (string key, float dist)[] Targets =
    {
        ("griffin", 3.2f),
        ("fire_lizard", 2.6f),
        ("rabbit", 2.2f),
        ("wolf", 2.8f),
    };

    const int ShotsPerTarget = 12;
    const float SettleSeconds = 1.0f;
    const float ShotSpacing = 0.4f;
    const float HardDeadline = 110f;

    public bool dumpOnly;
    int _ti = -1;
    Transform _cur;
    int _shots;
    float _nextShot, _t0, _t0species;
    bool _done;
    readonly List<string> _found = new List<string>();
    readonly List<string> _report = new List<string>();

    void Start()
    {
        Directory.CreateDirectory("TestOutput/captures631b");
        _t0 = Time.realtimeSinceStartup;
        Debug.Log("[PROBE-631] Start — targets=" + Targets.Length + " dumpOnly=" + dumpOnly);
        if (dumpOnly) { DumpSkeletons(); Finish(); return; }
    }

    void DumpSkeletons()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=== Probe631 런타임 골격 덤프 ===");
        foreach (var t in Targets)
        {
            var m = FindMonster(t.key);
            if (m == null) { sb.AppendLine($"[{t.key}] 미발견"); continue; }
            var smr = m.GetComponentInChildren<SkinnedMeshRenderer>();
            var anim = m.GetComponentInChildren<Animator>();
            sb.AppendLine($"[{t.key}] go={m.name} pos={m.position:F2}");
            if (anim != null)
                sb.AppendLine($"  animator={anim.runtimeAnimatorController?.name} enabled={anim.enabled} rootMotion={anim.applyRootMotion} culling={anim.cullingMode}");
            else sb.AppendLine("  animator=NULL");
            if (smr != null)
            {
                var bones = smr.bones;
                sb.AppendLine($"  smr={smr.name} bones={bones.Length} rootBone={(smr.rootBone != null ? smr.rootBone.name : "NULL")}");
                string chain = "";
                for (int i = 0; i < bones.Length && i < 5; i++) chain += bones[i].name + " > ";
                sb.AppendLine($"  bones[0..4]: {chain}");
                if (bones.Length > 1)
                {
                    var b = bones[1];
                    string path = b.name;
                    var p = b.parent;
                    string top = "";
                    while (p != null) { if (p.parent == null) top = p.name; if (p != m && p.parent != null) path = p.name + "/" + path; p = p.parent; }
                    sb.AppendLine($"  bones[1] pathFromTop: {path} (topRoot={top})");
                }
            }
            else sb.AppendLine("  smr=NULL");
        }
        // [631차 확장] rabbit Walk 재생 중 본 회전 3프레임 샘플 — 클립 값 vs 런타임 값 대조 (이상 기록자 판별)
        var rab = FindMonster("rabbit");
        if (rab != null)
        {
            var anim = rab.GetComponentInChildren<Animator>();
            if (anim != null)
            {
                var smr = rab.GetComponentInChildren<SkinnedMeshRenderer>();
                var bones = smr != null ? smr.bones : new Transform[0];
                sb.AppendLine($"--- rabbit 런타임 본회전 샘플 (state={CurrentStateName(rab)}) ---");
                for (int f2 = 0; f2 < 3; f2++)
                {
                    // 3프레임 대기 후 샘플
                    for (int w = 0; w < 6; w++) EditorApplication.QueuePlayerLoopUpdate();
                    EditorApplication.QueuePlayerLoopUpdate();
                    string line = "f" + f2 + ":";
                    for (int bi = 0; bi < bones.Length && bi < 6; bi++)
                    {
                        var q = bones[bi].localRotation;
                        line += $" b{bi}=({q.x:F2},{q.y:F2},{q.z:F2},{q.w:F2})";
                    }
                    sb.AppendLine("  " + line);
                }
                sb.AppendLine($"--- 클립(628_Walk) 커브값: bone_1 첫키 ~ 참고용 별도 YAML 판독 ---");
            }
        }
        System.IO.File.WriteAllText("TestOutput/probe631_skeleton_dump.txt", sb.ToString());
        Debug.Log("[PROBE-631] 골격 덤프 기록");
    }

    void Update()
    {
        if (_done) return;
        if (Time.realtimeSinceStartup - _t0 > HardDeadline) { Finish(); return; }

        if (_cur == null || _shots >= ShotsPerTarget)
        {
            _ti++;
            if (_ti >= Targets.Length) { Finish(); return; }
            _shots = 0;
            _t0species = Time.realtimeSinceStartup;
            _nextShot = _t0species + SettleSeconds;
            _cur = FindMonster(Targets[_ti].key);
            string id = _cur != null ? _cur.name : "NULL";
            string off = _cur != null ? DisableProcedural(_cur) : "-";
            _found.Add(Targets[_ti].key + "=" + id + " off=[" + off + "]");
            Debug.Log("[PROBE-631] target=" + Targets[_ti].key + " → " + id + " proceduralOff=[" + off + "]");
            if (_cur == null) _shots = ShotsPerTarget; // 스킵
            return;
        }

        var cam = Camera.main;
        if (cam != null && _cur != null)
        {
            Vector3 p = _cur.position;
            float d = Targets[_ti].dist;
            cam.transform.position = p + new Vector3(0f, 0.9f + d * 0.18f, -d); // 측면(-Z)에서 바라봄
            cam.transform.LookAt(p + Vector3.up * 0.35f);
        }

        if (Time.realtimeSinceStartup >= _nextShot)
        {
            string state = CurrentStateName(_cur);
            string f = $"TestOutput/captures631/{Targets[_ti].key}__{state}__{_shots:D2}.png";
            CaptureOffscreen(cam, f);
            _shots++;
            _nextShot += ShotSpacing;
        }
    }

    static readonly Dictionary<int, string> StateNames = new Dictionary<int, string>();

    static string CurrentStateName(Transform monster)
    {
        var anim = monster.GetComponentInChildren<Animator>();
        if (anim == null || anim.runtimeAnimatorController == null) return "noAnim";
        var info = anim.GetCurrentAnimatorStateInfo(0);
        int hash = info.shortNameHash;
        if (StateNames.TryGetValue(hash, out string n)) return n;
        // 컨트롤러 상태 이름 역조회 (해시=문자열 해시)
        foreach (var layer in ((UnityEditor.Animations.AnimatorController)anim.runtimeAnimatorController).layers)
        {
            foreach (var st in layer.stateMachine.states)
            {
                int h = Animator.StringToHash(st.state.name);
                StateNames[h] = st.state.name;
            }
        }
        return StateNames.TryGetValue(hash, out string n2) ? n2 : "hash" + hash;
    }

    // [631차 판별 실험] 절차 애니 컴포넌트 비활성 — 클립 Animator와의 이중 구동 여부 판별용
    static string DisableProcedural(Transform monster)
    {
        var off = new List<string>();
        foreach (var mb in monster.GetComponentsInChildren<MonoBehaviour>(true))
        {
            string tn = mb.GetType().Name;
            if (tn == "QuadrupedProceduralAnimation" || tn == "QuadrupedProceduralLocomotion" ||
                tn == "ProceduralAnimationController" || tn == "SpecialCreatureAnimator")
            {
                mb.enabled = false;
                off.Add(tn);
            }
        }
        return string.Join(",", off);
    }

    static Transform FindMonster(string key)
    {
        // 전체 트랜스폼 검색 — 컨테이너 하위 스폰 대응. 한글 표기명 병행 매칭(그리폰/화염도마뱀/토끼/늑대).
        Transform fallback = null;
        foreach (var t in UnityEngine.Object.FindObjectsOfType<Transform>())
        {
            string n = t.name.ToLowerInvariant();
            bool hasBody = t.GetComponentInChildren<Renderer>() != null || t.GetComponentInChildren<Animator>() != null;
            if (n.Contains(key) && hasBody) return t;
            if (!hasBody) continue;
            // 한글 별칭 매칭
            string alias = null;
            if (key == "griffin") alias = "그리폰";
            else if (key == "fire_lizard") alias = "화염도마뱀";
            else if (key == "rabbit") alias = "토끼";
            else if (key == "wolf") alias = "늑대";
            if (alias != null && (t.name.Contains(alias) || n.Contains(key.Replace('_', ' ')))) return t;
            if (fallback == null && n.Contains(key)) fallback = t;
        }
        return fallback;
    }

    // 배치모드 오프스크린 캡처 — RT 렌더 + ReadPixels (ScreenCapture는 배치에서 무출력 실측)
    static void CaptureOffscreen(Camera cam, string relPath)
    {
        const int W = 1280, H = 720;
        var rt = new RenderTexture(W, H, 24);
        var prevTarget = cam.targetTexture;
        var prevActive = RenderTexture.active;
        try
        {
            cam.targetTexture = rt;
            RenderTexture.active = rt;
            cam.Render();
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            System.IO.File.WriteAllBytes(relPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
        finally
        {
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            Object.DestroyImmediate(rt);
        }
    }

    // [631차 진단] 런타임 스폰 골격 덤프 — 실제 SMR 본수·루트본·계층 경로 vs 클립 커브 경로 대조용
    public static void RunDump()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/TestScenes/Test_11_AnimationShowcase.unity", OpenSceneMode.Single);
        EditorApplication.isPlaying = true;
    }

    void Finish()
    {
        if (_done) return;
        _done = true;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"=== Probe631Capture ({System.DateTime.Now:HH:mm:ss}) ===");
        foreach (var l in _found) sb.AppendLine("  " + l);
        int dumped = 0;
        foreach (var go in UnityEngine.Object.FindObjectsOfType<GameObject>())
        {
            if (go.transform.parent != null) continue;
            if (go.GetComponentInChildren<Renderer>() == null) continue;
            sb.AppendLine("  [root] " + go.name);
            if (++dumped >= 40) break;
        }
        int files = Directory.Exists("TestOutput/captures631b") ? Directory.GetFiles("TestOutput/captures631b", "*.png").Length : 0;
        sb.AppendLine($"captures={files}");
        sb.AppendLine("DONE_PROBE631");
        File.WriteAllText(Probe631Capture.ReportPath, sb.ToString());
        Debug.Log("[PROBE-631] 완료 — captures=" + files);
        SessionState.SetInt("Probe631Exit", files > 0 ? 0 : 2);
        EditorApplication.isPlaying = false;
    }
}
