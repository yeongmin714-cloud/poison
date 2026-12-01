using System;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// [219차 P0] 영주 성 실내 탑다운 확인 캡처 — 배치 에디터 프로브.
/// 목적: InteriorFurnishingPass.ApplyCastle 배치 상태를 방별 직하향 ortho PNG로 촬영해
/// 설계도(Screenshots/실내 영주씬 예시 설계도.png)와 방별 대조하는 근거 사진 확보.
/// - 빈 씬 개봉 → PlayerCastleInteriorBuilder.BuildPlayerCastleInterior("East", 0) 직접 호출(no89 계약: 전 영주 성 단일 경로)
/// - 방 6구획(로비/침실/제작/창고/병영/연금) + 전체 조망 1컷 = 7 PNG → TestOutput/qa219_topdown/
/// - 구획 렌더러 bounds 필터는 좌표 섹터 기준(KeepOctagon 변형 고정 — no89 단일 레이아웃 계약)
/// - RT 캡처는 Cave148P4Probe/Afterlife155Probe 선례 패턴(배치 RT + ReadPixels).
/// 사용자 Play 게이트 무관(합성 캡처) — 에디터 실행 중에는 락 충돌로 사전 중단.
/// </summary>
public static class LordInteriorTopdown219Probe
{
    private static int _errors;

    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var room = ProjectName.Systems.PlayerCastleInteriorBuilder.BuildPlayerCastleInterior("East", 0);
            if (room == null) { Debug.LogError("[Topdown219] 실내 빌드 실패 — 루트 null"); EditorApplication.Exit(1); }

            // 조명 폴백 — 실내 점광 외 전역 하향광+플랫 앰비언트(방이 검정으로 나오는 것 방지)
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.55f, 1f);
            var sunGo = new GameObject("Topdown219_Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            sun.intensity = 0.9f;
            sun.shadows = LightShadows.None;

            Directory.CreateDirectory("TestOutput/qa219_topdown");
            var renderers = room.GetComponentsInChildren<Renderer>(true);
            Debug.Log($"[Topdown219] ROOM root={room.name} renderers={renderers.Length}");

            // 구획 정의 — KeepOctagon 기준형(로비 정점 ±18/±30·±14/±8, 전체 폭 117.6×88.2) 섹터 좌표.
            var zones = new (string name, float minX, float maxX, float minZ, float maxZ)[]
            {
                ("overview", -63f, 63f, -48f, 48f),
                ("lobby",    -32f, 32f, -16f, 16f),
                ("bedroom",  -20f, 20f,  13f, 46f),
                ("craft",    -62f, -17f, -10f, 46f),
                ("storage",   17f, 62f,  -10f, 46f),
                ("barracks", -62f, -1f,  -46f, -7f),
                ("alchemy",   -1f, 62f,  -46f, -7f),
            };

            foreach (var z in zones)
            {
                // [219차 P0] 프레이밍은 고정 방구획(KeepOctagon 기준형) — 렌더러 bounds는 전실 셸 메시가
                //   원점 배치라 섹터 필터에 걸려 프레임을 오염시킨다(1차 런 실측: lobby 117×88 오염). 카운트만 실측.
                int count = 0;
                foreach (var r in renderers)
                {
                    if (r == null || r.gameObject.name.Contains("Sun")) continue;
                    var p = r.transform.position;
                    if (p.x < z.minX || p.x > z.maxX || p.z < z.minZ || p.z > z.maxZ) continue;
                    count++;
                }
                if (count == 0) { Debug.LogError($"[Topdown219] {z.name} 렌더러 0 — 섹터 좌표 오류 의심"); _errors++; continue; }

                float cx = (z.minX + z.maxX) * 0.5f, cz = (z.minZ + z.maxZ) * 0.5f;
                float halfSpan = Mathf.Max(z.maxX - z.minX, z.maxZ - z.minZ) * 0.5f * 1.05f;
                var camGo = new GameObject("Topdown219_Cam_" + z.name);
                var cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.08f, 0.09f, 0.12f, 1f);
                cam.cullingMask = ~0;
                cam.transform.position = new Vector3(cx, 220f, cz);
                cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                cam.orthographicSize = halfSpan;
                Capture(cam, $"qa219_topdown/{z.name}.png");
                Debug.Log($"[Topdown219] {z.name} center=({cx:F1},{cz:F1}) span={halfSpan * 2f:F1} renderers={count}");
                UnityEngine.Object.DestroyImmediate(camGo);
            }

            Debug.Log($"[Topdown219] DONE errors={_errors}");
            EditorApplication.Exit(_errors == 0 ? 0 : 2);
        }
        catch (Exception e)
        {
            Debug.LogError("[Topdown219] 예외: " + e);
            EditorApplication.Exit(3);
        }
    }

    private static void Capture(Camera cam, string relPath)
    {
        var rt = new RenderTexture(2048, 2048, 24, RenderTextureFormat.ARGB32);
        rt.Create();
        var prevTarget = cam.targetTexture;
        var prevActive = RenderTexture.active;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        cam.targetTexture = prevTarget;
        RenderTexture.active = prevActive;
        var png = tex.EncodeToPNG();
        File.WriteAllBytes(Path.Combine("TestOutput", relPath), png);
        Debug.Log($"[Topdown219] CAPTURE {relPath} {png.Length / 1024}KB");
        UnityEngine.Object.DestroyImmediate(tex);
        rt.Release();
        UnityEngine.Object.DestroyImmediate(rt);
    }
}
