using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using ProjectName.Systems;
using ProjectName.Core;
using ProjectName.UI;

/// <summary>
/// [267차] 무인 Play 흐름 프로브 — 항목 A(건설 창 UI 밀림)·B(완성물 선명 GLB) 실재배치 진단.
///  B: BeginPlacement(bp_cooking) → 리플렉션 ConfirmPlacement → ForceComplete → 사이트 오브젝트 열거
///     (Hologram_Ghost_Confirmed 잔존 여부 + 완성물 GLB 머티리얼에 홀로그램 머티리얼 오염 여부) + 캡처.
///  A: 완공 전/후 ConstructionWindowUTK.Open() 각 1회 — FigmaV3 root=(x,y) 위치 로그가 에디터 로그에
///     자동 남으므로 사후 grep 대조(창 위치 이동 판정) + 캡처.
/// 리로드 대응: SessionState 프레임 카운터 + [InitializeOnLoad] 무조건 구독(266차 교정 패턴).
/// 씬: MainScene(실제 영지/영지 해석기 유효). 결과 = TestOutput/probe267/(gitignore).
/// </summary>
[InitializeOnLoad]
public static class Probe267BuildingFlow
{
    static string Dir = "TestOutput/probe267";
    static System.Text.StringBuilder _log = new System.Text.StringBuilder();

    static Probe267BuildingFlow()
    {
        EditorApplication.update += Tick;   // 무조건 구독 — Tick 내부 가드(266차 교정)
    }

    public static void Entry()
    {
        System.IO.Directory.CreateDirectory(Dir);
        SessionState.SetBool("probe267_active", true);
        SessionState.SetInt("probe267_frame", 0);
        _log.AppendLine("[start] " + System.DateTime.Now.ToString("HH:mm:ss.fff"));
        EditorSceneManager.OpenScene("Assets/Scenes/MainScene.unity", OpenSceneMode.Single);
        EditorApplication.isPlaying = true;
    }

    static void Write(string tag, string value)
    {
        _log.AppendLine($"[{tag}] {value}");
        Debug.Log($"[Probe267] {tag} = {value}");
    }

    static byte[] CaptureCam()
    {
        var cam = Camera.main;
        if (cam == null) { Write("capture", "NO-CAMERA"); return new byte[0]; }
        var rt = new RenderTexture(960, 720, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(960, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 960, 720), 0, 0);
        tex.Apply();
        cam.targetTexture = null;
        RenderTexture.active = null;
        var bytes = tex.EncodeToPNG();
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
        return bytes;
    }

    static void Tick()
    {
        if (!SessionState.GetBool("probe267_active", false)) return;
        if (!EditorApplication.isPlaying) return;
        int frame = SessionState.GetInt("probe267_frame", 0) + 1;
        SessionState.SetInt("probe267_frame", frame);

        if (frame == 120)
        {
            // ── A-1: 완공 전 건설 창 개방 + 캡처 ──
            ProjectName.UI.Toolkit.ConstructionWindowUTK.Open();
            Write("window_open_before", "called");
        }
        if (frame == 150)
            System.IO.File.WriteAllBytes(Dir + "/window_before.png", CaptureCam());
        if (frame == 170)
        {
            // ── B-1: 실배치 — bp_cooking ──
            var holo = Object.FindAnyObjectByType<ConstructionHologram>();
            if (holo == null)
            {
                ConstructionHologram.BeginPlacement("bp_cooking");
                holo = Object.FindAnyObjectByType<ConstructionHologram>();
            }
            else
            {
                ConstructionHologram.BeginPlacement("bp_cooking");
            }
            Write("begin_placement", holo != null ? "holo-found" : "holo-missing");

            // 고스트 위치 = 플레이어 전방 3m
            var pc = Object.FindAnyObjectByType<PlayerCombat>();
            Vector3 target = pc != null ? pc.transform.position + pc.transform.forward * 3f : new Vector3(0, 0, 0);
            var gf = typeof(ConstructionHologram).GetField("_ghostRoot", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var ghost = gf?.GetValue(holo) as GameObject;
            if (ghost != null) ghost.transform.position = new Vector3(target.x, 0.05f, target.z);
            Write("ghost_pos", $"{target.x:F1},{target.z:F1} ghost={(ghost != null)}");

            // 리플렉션 확정 — private ConfirmPlacement()
            var cf = typeof(ConstructionHologram).GetMethod("ConfirmPlacement",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            cf?.Invoke(holo, null);
            Write("confirm_invoked", cf != null ? "yes" : "reflect-fail");
        }
        if (frame == 200)
        {
            // ── B-2: 완공 강제 — 마지막 구조물 ForceComplete ──
            var cmType = typeof(ConstructionManager);
            var instProp = cmType.GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            var cm = instProp?.GetValue(null);
            if (cm == null)
            {
                var f = cmType.GetField("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                cm = f?.GetValue(null);
            }
            Write("cm_instance", cm != null ? "found" : "NULL");
            if (cm != null)
            {
                var structs = cmType.GetField("_structures", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(cm) as System.Collections.IEnumerable;
                string lastId = null;
                int count = 0;
                foreach (var st in structs) { count++; lastId = st.GetType().GetField("structureId")?.GetValue(st) as string; }
                Write("structures", $"count={count} last={lastId}");
                if (!string.IsNullOrEmpty(lastId))
                {
                    var fc = cmType.GetMethod("ForceComplete", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                    fc?.Invoke(cm, new object[] { lastId });
                    Write("force_complete", lastId);
                }
            }
        }
        if (frame == 240)
        {
            // ── B-3: 사이트 검증 — ghost 잔존 + 완성물 머티리얼 ──
            var confirmed = GameObject.Find("Hologram_Ghost_Confirmed");
            Write("confirmed_ghost_alive", confirmed != null ? "ALIVE(잔존!)" : "destroyed");
            var pc = Object.FindAnyObjectByType<PlayerCombat>();
            Vector3 center = pc != null ? pc.transform.position : Vector3.zero;
            int glbRends = 0, holoMats = 0;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r is ParticleSystemRenderer) continue;
                if (Vector3.Distance(r.bounds.center, center) > 8f) continue;
                glbRends++;
                foreach (var m in r.sharedMaterials)
                    if (m != null && m.name.Contains("Hologram")) holoMats++;
            }
            Write("site_renderers", $"{glbRends} within 8m / hologram-material {holoMats}");
            System.IO.File.WriteAllBytes(Dir + "/site_after.png", CaptureCam());
        }
        if (frame == 260)
        {
            // ── A-2: 완공 후 건설 창 재개방 ──
            ProjectName.UI.Toolkit.ConstructionWindowUTK.Open();
            Write("window_open_after", "called");
        }
        if (frame == 290)
            System.IO.File.WriteAllBytes(Dir + "/window_after.png", CaptureCam());
        if (frame == 310)
        {
            System.IO.File.WriteAllText(Dir + "/result.txt", _log.ToString());
            Debug.Log("[Probe267] DONE");
            SessionState.SetBool("probe267_active", false);
            EditorApplication.isPlaying = false;
            EditorApplication.Exit(0);
        }
    }
}
