// [270차 Phase H-1] 검 그립 프로브 — 증거 수집만(그립 상수 수리 금지).
// 배경: 사용자 보고 "검은 손잡이 윗부분을 손으로 잡는 상태 — 손잡이가 정확히 손에 부착되도록".
// 근원 후보 = WeaponEquipManager._gripTable 검 항목(bounds 최하단부 착지 방식 — WeaponEquipManager.cs
//  L13~44 구조). 본 프로브는 Test_10_TerritoryCombat 씬 → 플레이 진입 → 600프레임 스폰 대기 →
//  wood_sword 장착(폴백 steel/stone/crystal — HotbarUIUTK 473~477행 시그니처 준용) → 300프레임
//  유예(애니 안정화) → 캡처 2건(게임뷰 전체 + RightHand 근방 근접 512×512) + 그립 테이블 리플렉션 덤프.
// 결과: C:/Unity/code/Probe270_result.txt
// 캡처: C:/Unity/code/TestOutput/Probe270_grip_game.png, C:/Unity/code/TestOutput/Probe270_grip_close.png
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ProjectName.Core;
using ProjectName.Systems;
using ProjectName.UI.Toolkit;

[InitializeOnLoad]
public static class Probe270SwordGrip
{
    const string StageKey = "Probe270.Stage";
    const string ScenePath = "Assets/Scenes/TestScenes/Test_10_TerritoryCombat.unity";
    const string ResultPath = "C:/Unity/code/Probe270_result.txt";
    const string OutDir = "C:/Unity/code/TestOutput";
    const string Marker = "[270차][GripDump]";
    const int SpawnFrame = 600;   // 스폰 완료 대기(260 선례 600프레임)
    const int GraceFrames = 300;  // 장착 후 유예(애니 안정화)
    static readonly string[] SwordCandidates = { "wood_sword", "steel_sword", "stone_sword", "crystal_sword" };

    static int _equipFrame = -1;
    static readonly List<string> _weaponLogs = new List<string>();
    static bool _logHooked;

    static Probe270SwordGrip()
    {
        EditorApplication.update += Tick;
    }

    public static void Entry()
    {
        SessionState.SetString(StageKey, "boot");
        Debug.Log("[Probe270] Entry — 스테이지=boot");
    }

    static void Tick()
    {
        string stage = SessionState.GetString(StageKey, "");
        if (stage == "boot")
        {
            if (EditorApplication.isUpdating || EditorApplication.isCompiling) return;
            SessionState.SetString(StageKey, "equipwait");
            Debug.Log("[Probe270] 씬 오픈 + 플레이 진입 요청");
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.EnterPlaymode();
            return;
        }
        if (!EditorApplication.isPlaying) return;
        HookLog();
        if (stage == "equipwait")
        {
            if (Time.frameCount < SpawnFrame) return;
            SessionState.SetString(StageKey, "grace");
            _equipFrame = Time.frameCount;
            string log;
            try { log = EquipSword(); }
            catch (System.Exception e) { log = Marker + " 장착시도 예외 " + e; }
            Debug.Log(Marker + " 장착시도 완료\n" + log);
            return;
        }
        if (stage != "grace" || _equipFrame < 0 || Time.frameCount < _equipFrame + GraceFrames) return;

        EditorApplication.update -= Tick;
        string report;
        try { report = BuildReport(); }
        catch (System.Exception e) { report = "=== 관측 예외 ===\n" + e; }
        try { CaptureEvidence(); } catch (System.Exception e) { Debug.Log(Marker + " 캡처 예외(무해) " + e); }
        try { File.WriteAllText(ResultPath, report); } catch (System.Exception e) { Debug.Log(Marker + " 결과기록 예외 " + e); }
        Debug.Log("[Probe270] 관측 완료\n" + report);
        EditorApplication.Exit(0);
    }

    /// <summary>[Weapon] 로그 실시간 수집 — 결과 파일에 그립 정렬 로그 첨부용(에디터 로그 파싱 회피).</summary>
    static void HookLog()
    {
        if (_logHooked) return;
        _logHooked = true;
        Application.logMessageReceived += (condition, stack, type) =>
        {
            if (!string.IsNullOrEmpty(condition) && condition.Contains("[Weapon]"))
                _weaponLogs.Add($"f{Time.frameCount} {condition}");
        };
    }

    /// <summary>검 장착 — HotbarUIUTK 473~477행 시그니처 준용(TryResolve → Equip(equipId, player, type)).</summary>
    static string EquipSword()
    {
        var player = GameObject.FindWithTag("Player")?.transform;   // HotbarUIUTK 475행 선례
        if (player == null) return "플레이어 미발견(FindWithTag Player) — 장착 스킵";
        var sb = new StringBuilder();
        foreach (var itemId in SwordCandidates)
        {
            if (!WeaponItemResolver.TryResolve(itemId, out var equipId, out var type))
            {
                sb.AppendLine($"TryResolve 실패: {itemId}");
                continue;
            }
            Debug.Log($"[Probe270] 장착 시도 {itemId} → {equipId}/{type}");
            WeaponEquipManager.Equip(equipId, player, type);
            if (WeaponEquipManager.IsEquipped)
            {
                sb.AppendLine($"장착 성공: {itemId} → equipId={equipId} type={type} — CurrentId={WeaponEquipManager.CurrentId}");
                return sb.ToString();
            }
            sb.AppendLine($"장착 실패(모델 부재 등): {itemId} → {equipId}/{type} — 다음 후보 폴백");
        }
        return sb.ToString();
    }

    static string BuildReport()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"=== [270차 H-1] 검 그립 증거 수집 — {System.DateTime.Now:yyyy-MM-dd HH:mm:ss} ===");
        sb.AppendLine($"WEM CurrentId={WeaponEquipManager.CurrentId} CurrentType={WeaponEquipManager.CurrentType} IsEquipped={WeaponEquipManager.IsEquipped}");

        // 리플렉션 그립 테이블 덤프 — private static readonly Dictionary(관측만, 수리 없음)
        var wem = typeof(WeaponEquipManager);
        const BindingFlags All = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
        var poseType = wem.GetNestedType("GripPose", BindingFlags.NonPublic);
        var table = wem.GetField("_gripTable", All)?.GetValue(null) as System.Collections.IDictionary;
        DumpPose(sb, poseType, table?[WeaponType.Sword], "type[Sword]");
        var byId = wem.GetField("_gripTableById", All)?.GetValue(null) as System.Collections.IDictionary;
        foreach (var key in new[] { "wood_sword", "steel_sword", "stone_sword", "crystal_sword" })
            DumpPose(sb, poseType, byId?[key], $"id[{key}]");

        // 손 본 + 부착 비주얼 실측 — "손잡이 윗부분을 잡는" 증거 재료
        var player = GameObject.FindWithTag("Player")?.transform;
        var animator = player != null ? player.GetComponentInChildren<Animator>() : null;
        var hand = animator != null ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
        if (hand != null)
            sb.AppendLine($"RightHand pos={hand.position.ToString("F3")} rotEuler={hand.rotation.eulerAngles.ToString("F1")}");
        else
            sb.AppendLine("RightHand <미발견>");

        var visual = WeaponEquipManager.CurrentVisual;
        if (visual == null)
        {
            sb.AppendLine("WEM CurrentVisual=<null> — 부착 비주얼 없음");
        }
        else if (hand != null)
        {
            var t = visual.transform;
            sb.AppendLine($"WeaponRoot name={visual.name} parent={(t.parent != null ? t.parent.name : "<null>")}");
            sb.AppendLine($"WeaponRoot localPos={t.localPosition.ToString("F3")} localEuler={t.localRotation.eulerAngles.ToString("F1")} worldPos={t.position.ToString("F3")} lossyScale={t.lossyScale.ToString("F3")}");
            var rends = visual.GetComponentsInChildren<Renderer>();
            foreach (var r in rends)
            {
                var b = r.bounds;
                float closest = Mathf.Sqrt(b.SqrDistance(hand.position));
                sb.AppendLine($"Renderer {r.name} center={b.center.ToString("F3")} min={b.min.ToString("F3")} max={b.max.ToString("F3")} 손거리(최근접표면/중심)={closest:F3}/{(b.center - hand.position).magnitude:F3}");
            }
        }

        sb.AppendLine("--- 수집 [Weapon] 로그(프레임 순) ---");
        if (_weaponLogs.Count == 0) sb.AppendLine("<수집된 [Weapon] 로그 없음>");
        foreach (var l in _weaponLogs) sb.AppendLine(l);
        return sb.ToString();
    }

    static void DumpPose(StringBuilder sb, System.Type poseType, object pose, string label)
    {
        if (poseType == null || pose == null) { sb.AppendLine($"GripPose {label}: <없음>"); return; }
        var parts = new List<string>();
        foreach (var f in poseType.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            parts.Add($"{f.Name}={FormatVal(f.GetValue(pose))}");
        sb.AppendLine($"GripPose {label}: {string.Join(", ", parts)}");
    }

    static string FormatVal(object v)
    {
        if (v is Vector3 v3) return v3.ToString("F3");
        if (v is float f) return f.ToString("F3");
        return v?.ToString() ?? "null";
    }

    /// <summary>캡처 2건 — 게임뷰 전체 + RightHand 근방 근접뷰(임시 카메라, perspective RT 512×512, 직후 파괴).</summary>
    static void CaptureEvidence()
    {
        Directory.CreateDirectory(OutDir);
        var cam = Camera.main;
        if (cam != null)
            File.WriteAllBytes($"{OutDir}/Probe270_grip_game.png", CaptureCamPNG(cam, 960, 720));

        var player = GameObject.FindWithTag("Player")?.transform;
        var animator = player != null ? player.GetComponentInChildren<Animator>() : null;
        var hand = animator != null ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
        if (cam == null || hand == null)
        {
            Debug.Log(Marker + " 근접캡처 스킵(main cam/hand null)");
            return;
        }

        // 임시 카메라 — 게임뷰 시선 유지한 채 손 근방 1.3m에서 손+검 프레이밍(orthographic 아님)
        var camGo = new GameObject("Probe270TempCam");
        var tc = camGo.AddComponent<Camera>();
        tc.CopyFrom(cam);
        tc.targetTexture = null;
        Vector3 fp = hand.position;
        Vector3 dir = cam.transform.forward;
        tc.transform.position = fp - dir * 1.3f + Vector3.up * 0.05f;
        tc.transform.LookAt(fp);
        tc.fieldOfView = 45f;
        tc.cullingMask = cam.cullingMask;
        File.WriteAllBytes($"{OutDir}/Probe270_grip_close.png", CaptureCamPNG(tc, 512, 512));
        Object.DestroyImmediate(camGo);   // 임시 카메라/RT 캡처 직후 파괴(CaptureCamPNG 내 RT 반환 포함)
        Debug.Log(Marker + $" 근접캡처 완료 hand={fp.ToString("F3")}");
    }

    static byte[] CaptureCamPNG(Camera cam, int w, int h)
    {
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        cam.targetTexture = null;
        RenderTexture.active = null;
        var bytes = tex.EncodeToPNG();
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
        return bytes;
    }
}
