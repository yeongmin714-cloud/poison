using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using ProjectName.Systems;
using ProjectName.Core;
using ProjectName.UI;

/// <summary>
/// [266차] 무인 Play 시각 프로브 — 진단 3종의 최종 판정 증거 수집(248~249차 확립 패턴).
///  ⑥ 패링 쇼크웨이브 에셋 실렌더 — TrySpawnParryShockwave(에셋) + 절차 Spawn(대조) 나란히 스폰, 프레임 캡처.
///  ② 독약 아이콘 실물 — CreateDrugItem(1) → GetOrCreateIcon → PNG 저장(vision 판독용 — GLB 베이크 vs 절차 폴백).
///  ③ 건물 완성물 GLB — LoadCompletedBlueprintGlb(bp_smithy) 스폰 + 캡처(266차 신설 헬퍼 검증).
/// 도메인 리로드 대응(248차 패턴): SessionState 카운터 + [InitializeOnLoad] 재구독 — 플레이 진입 리로드에서
/// static 구독이 소멸해도 Tick이 재개된다(1차 시도 실측: 구독 소실로 무한 대기).
/// 씬 의존 제거: 빈 씬 + 카메라/라이트/바닥 자가 구성. 결과 = TestOutput/probe266/(gitignore).
/// </summary>
[InitializeOnLoad]
public static class Probe266FXVisual
{
    static string Dir = "TestOutput/probe266";
    static System.Text.StringBuilder _log = new System.Text.StringBuilder();
    static Camera _cam;

    static Probe266FXVisual()
    {
        // [248차 패턴 + 266차 정정] 무조건 구독 — InitializeOnLoad 시점의 isPlaying 타이밍이 불안정해
        //   조건부 구독은 리로드 후 재개를 놓칠 수 있다(2차 시도 실측). Tick 내부에서 가드한다.
        EditorApplication.update += Tick;
    }

    public static void Entry()
    {
        System.IO.Directory.CreateDirectory(Dir);
        SessionState.SetBool("probe266_active", true);
        SessionState.SetInt("probe266_frame", 0);
        _log.AppendLine("[start] " + System.DateTime.Now.ToString("HH:mm:ss.fff"));

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGo = new GameObject("Cam");
        _cam = camGo.AddComponent<Camera>();
        camGo.tag = "MainCamera";
        camGo.transform.position = new Vector3(0f, 7f, -7f);
        camGo.transform.rotation = Quaternion.Euler(48f, 0f, 0f);

        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.1f;
        sunGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.localScale = new Vector3(4f, 1f, 4f);
        var mr = ground.GetComponent<Renderer>();
        mr.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"))
        { color = new Color(0.13f, 0.15f, 0.18f) };

        EditorApplication.isPlaying = true;   // 구독은 정적 ctor 단일 경로(이중 구독 = 프레임 배속 중복)
    }

    static void Write(string tag, string value)
    {
        _log.AppendLine($"[{tag}] {value}");
        Debug.Log($"[Probe266] {tag} = {value}");
    }

    static byte[] CaptureCam()
    {
        var rt = new RenderTexture(960, 720, 24);
        _cam.targetTexture = rt;
        _cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(960, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 960, 720), 0, 0);
        tex.Apply();
        _cam.targetTexture = null;
        RenderTexture.active = null;
        var bytes = tex.EncodeToPNG();
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
        return bytes;
    }

    static void Tick()
    {
        if (!SessionState.GetBool("probe266_active", false)) return;
        if (!EditorApplication.isPlaying) return;
        int frame = SessionState.GetInt("probe266_frame", 0) + 1;
        SessionState.SetInt("probe266_frame", frame);
        if (_cam == null) _cam = Object.FindAnyObjectByType<Camera>();   // 리로드 후 static 소멸 — 재획득
        if (_cam == null) return;

        if (frame == 20)
        {
            // ── ⑥ 패링 쇼크웨이브 — 에셋(좌, 원점) vs 절차 링(우, +3.5) 나란히 ──
            bool ok = ShockwaveRingFX.TrySpawnParryShockwave(new Vector3(0f, 0.05f, 0f), true);
            Write("shockwave_asset_spawn", ok ? "TRUE" : "FALSE(load-fail)");
            ShockwaveRingFX.Spawn(new Vector3(3.5f, 0.05f, 0f), 2.2f,
                new Color(FXPalette.ParryWhite.r, FXPalette.ParryWhite.g, FXPalette.ParryWhite.b, 0.45f), 0.55f);
            Write("shockwave_procedural", "spawned-for-comparison");

            // ── ③ 건물 완성물 GLB(좌후방 -5) ──
            var building = ConstructionHologram.LoadCompletedBlueprintGlb("bp_smithy", new Vector3(-5f, 0f, 0f), 2f);
            Write("building_glb", building != null ? "SPAWNED" : "LOAD-FAIL");

            // ── ② 독약 아이콘 실물 ──
            var item = DrugEffectSystem.CreateDrugItem(1);
            Write("drug_item", item != null ? $"id={item.id}" : "NULL");
            if (item != null)
            {
                var tex = ItemIconDatabase.GetOrCreateIcon(item);
                Write("drug_icon", tex != null ? $"TEX {tex.width}x{tex.height}" : "NULL");
                if (tex != null)
                    System.IO.File.WriteAllBytes(Dir + "/drug_icon.png", tex.EncodeToPNG());
            }
        }
        if (frame == 35)
            System.IO.File.WriteAllBytes(Dir + "/fx_early.png", CaptureCam());   // ~0.25s — 확산 중
        if (frame == 50)
            System.IO.File.WriteAllBytes(Dir + "/fx_late.png", CaptureCam());    // ~0.5s — 후반 잔광
        if (frame == 60)
        {
            System.IO.File.WriteAllText(Dir + "/result.txt", _log.ToString());
            Debug.Log("[Probe266] DONE");
            SessionState.SetBool("probe266_active", false);
            EditorApplication.isPlaying = false;
            EditorApplication.Exit(0);
        }
    }
}
