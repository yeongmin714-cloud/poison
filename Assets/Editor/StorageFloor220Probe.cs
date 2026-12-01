using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// [220차 A0] 영주 성 실내 창고 구역 바닥 타일 상이 원인 실측 프로브 — 배치 에디터 전용.
/// 목적: PlayerCastleInteriorBuilder.BuildPlayerCastleInterior("East", 0) 결과에서
///   바닥 평면 렌더러 전수 덤프 + storage 섹터(17..62, -10..46) vs 대조군(lobby/craft/bedroom)
///   머티리얼 이름/텍스처/mainTextureScale 집합 비교 판정 + 3구역 탑다운 ortho PNG 증거.
/// - [219차 실측 준수] 섹터 판정은 transform.position 기준만 사용(렌더러 bounds는 셸 메시
///   원점 오염으로 필터 금지). bounds.size는 증거 기록으로만 출력.
/// - 게임 코드 수정 0건 — 본 프로브는 관측만 수행(Assets/Editor 신설 1건).
/// 출력: TestOutput/qa220_storagefloor/{storage,lobby,craft}.png + facts.log
/// </summary>
public static class StorageFloor220Probe
{
    private const string Prefix = "[Storage220]";
    private static int _errors;
    private static readonly StringBuilder Facts = new StringBuilder();

    /// <summary>구획 섹터 — LordInteriorTopdown219Probe 좌표 그대로 재사용(KeepOctagon 기준형).</summary>
    private static readonly (string tag, float minX, float maxX, float minZ, float maxZ)[] Sectors =
    {
        ("STORAGE",  17f,  62f, -10f, 46f),
        ("LOBBY",   -32f,  32f, -16f, 16f),
        ("CRAFT",   -62f, -17f, -10f, 46f),
        ("BEDROOM", -20f,  20f,  13f, 46f),
        ("BARRACKS", -62f, -1f, -46f, -7f),
        ("ALCHEMY",  -1f,  62f, -46f, -7f),
    };

    /// <summary>바닥 평면 판정 키워드(이름 소문자 포함) — [220차 지시 필터].</summary>
    private static readonly string[] FloorPlaneKeywords = { "floor", "decal", "wear", "straw", "rug", "overlay" };

    public static void Run()
    {
        try
        {
            Fact($"=== [Storage220] 진단 개시 — Unity {Application.unityVersion} ===");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var room = ProjectName.Systems.PlayerCastleInteriorBuilder.BuildPlayerCastleInterior("East", 0);
            if (room == null)
            {
                Debug.LogError($"{Prefix} 실내 빌드 실패 — 루트 null");
                Fact($"{Prefix} 실내 빌드 실패 — 루트 null");
                FlushFacts();
                EditorApplication.Exit(1);
                return;
            }
            Fact($"{Prefix} ROOM root={room.name} pos={room.transform.position}");

            // 렌더러 선수집(조명 생성 전 — Sun 오염 방지)
            var renderers = room.GetComponentsInChildren<Renderer>(true);
            Fact($"{Prefix} renderers_total={renderers.Length}");

            // 조명 폴백 — 실내 점광 외 전역 하향광+플랫 앰비언트(219 선례, 방이 검정으로 나오는 것 방지)
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.55f, 1f);
            var sunGo = new GameObject("Storage220_Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            sun.intensity = 0.9f;
            sun.shadows = LightShadows.None;

            Directory.CreateDirectory("TestOutput/qa220_storagefloor");

            // ── (b) 바닥 후보 렌더러 전수 덤프 ─────────────────────────────
            // 필터: (i) transform.position.y < 2.0 또는 (ii) 이름에 Floor/Decal/Wear/Straw/Rug/Overlay 포함.
            // 섹터 태그는 transform.position 기준(219차 실측 — bounds 필터 금지).
            int dumped = 0;
            // 섹터별 바닥 평면 머티리얼 시그니처 집합: sector → { "mat|tex|sx x sy" }
            var sectorFloorSigs = new Dictionary<string, SortedSet<string>>();
            var baseFloorSig = new List<string>();
            var baseFloorInfo = new List<string>();

            foreach (var r in renderers)
            {
                if (r == null) continue;
                var p = r.transform.position;
                string lower = r.gameObject.name.ToLowerInvariant();
                bool byHeight = p.y < 2.0f;
                bool byName = false;
                foreach (var kw in FloorPlaneKeywords) { if (lower.Contains(kw)) { byName = true; break; } }
                if (!byHeight && !byName) continue;
                dumped++;

                string tags = SectorTags(p);
                var mat = r.sharedMaterial;
                string matName = mat != null ? mat.name : "null";
                string shaderName = mat != null && mat.shader != null ? mat.shader.name : "null";
                string texName = mat != null && mat.mainTexture != null ? mat.mainTexture.name : "null";
                Vector2 scale = mat != null ? mat.mainTextureScale : Vector2.zero;
                Color col = mat != null ? mat.color : new Color(0f, 0f, 0f, 0f);
                Vector3 bsize = r.bounds.size;

                string line = $"{Prefix} FLOOR name={r.gameObject.name} pos=({p.x:F2},{p.y:F2},{p.z:F2}) " +
                              $"bounds=({bsize.x:F2}x{bsize.y:F2}x{bsize.z:F2}) mat={matName} shader={shaderName} " +
                              $"tex={texName} scale=({scale.x:F2},{scale.y:F2}) " +
                              $"color=({col.r:F2},{col.g:F2},{col.b:F2},{col.a:F2}) tags={tags}";
                Debug.Log(line);
                Fact(line);

                // 바닥 평면(지면 부근 + 바닥계열 이름)만 시그니처 집합에 가입
                bool floorPlane = p.y < 0.5f && byName;
                if (!floorPlane) continue;
                string sig = $"{matName}|{texName}|{scale.x:F2}x{scale.y:F2}";
                if (r.gameObject.name == "Floor")
                {
                    // 기반 바닥 단일 평면 — 성 전체를 덮는 1장(태그는 위치상 LOBBY에만 걸림)
                    if (!baseFloorSig.Contains(sig)) baseFloorSig.Add(sig);
                    baseFloorInfo.Add($"{r.gameObject.name} pos=({p.x:F2},{p.y:F2},{p.z:F2}) bounds=({bsize.x:F1}x{bsize.z:F1}) sig={sig}");
                }
                foreach (var s in Sectors)
                {
                    if (!InSector(p, s)) continue;
                    if (!sectorFloorSigs.TryGetValue(s.tag, out var set))
                    {
                        set = new SortedSet<string>();
                        sectorFloorSigs[s.tag] = set;
                    }
                    set.Add(sig);
                }
            }
            Fact($"{Prefix} dumped={dumped} (필터 통과 렌더러)");

            // 기반 바닥 명시 — 전 구획 공통 레이어(비교 시 모든 섹터 집합의 공통 바탕)
            foreach (var b in baseFloorInfo) Fact($"{Prefix} BASE_FLOOR {b}");

            // ── (c) 요약 판정 ─────────────────────────────────────────────
            Fact($"{Prefix} --- 판정: 섹터별 바닥 평면 머티리얼 시그니처 집합 (mat|tex|scale) ---");
            foreach (var s in Sectors)
            {
                sectorFloorSigs.TryGetValue(s.tag, out var set);
                string joined = set == null || set.Count == 0 ? "(없음)" : string.Join(" ; ", set);
                Fact($"{Prefix} SET[{s.tag}] = {joined}");
            }

            string storageOnly = SetMinus(sectorFloorSigs, "STORAGE", new[] { "LOBBY", "CRAFT", "BEDROOM" });
            Fact($"{Prefix} STORAGE_ONLY(대조 3구역 어디에도 없는 storage 바닥 머티리얼) = {storageOnly}");

            foreach (var cmp in new[] { "LOBBY", "CRAFT", "BEDROOM" })
            {
                sectorFloorSigs.TryGetValue("STORAGE", out var a);
                sectorFloorSigs.TryGetValue(cmp, out var b);
                bool same = a != null && b != null && a.SetEquals(b);
                if (same)
                    Fact($"{Prefix} VERDICT storage vs {cmp} = 동일 (집합 완전 일치)");
                else
                {
                    string onlyA = SetMinus(sectorFloorSigs, "STORAGE", new[] { cmp });
                    string onlyB = SetMinus(sectorFloorSigs, cmp, new[] { "STORAGE" });
                    Fact($"{Prefix} VERDICT storage vs {cmp} = 상이 (storage 고유: {onlyA} / {cmp} 고유: {onlyB})");
                }
            }
            if (baseFloorSig.Count > 0)
                Fact($"{Prefix} VERDICT 기반 바닥(\"Floor\" 단일 평면, 머티리얼 {string.Join(",", baseFloorSig)})는 성 전체를 덮는 공통 레이어 — 섹터 판정은 이 위 얹히는 오버레이 유무로 해석할 것.");
            else
                Fact($"{Prefix} VERDICT 기반 바닥(\"Floor\") 미검출 — 비정상, 수동 확인 필요.");

            // ── (d) 탑다운 캡처 3컷(219 방식 — y 220 상공, ortho, 반폭×1.05) ──
            var caps = new (string name, float minX, float maxX, float minZ, float maxZ)[]
            {
                ("storage", 17f, 62f, -10f, 46f),
                ("lobby",  -32f, 32f, -16f, 16f),
                ("craft",  -62f, -17f, -10f, 46f),
            };
            foreach (var z in caps)
            {
                int count = 0;
                foreach (var r in renderers)
                {
                    if (r == null) continue;
                    var p = r.transform.position;
                    if (p.x < z.minX || p.x > z.maxX || p.z < z.minZ || p.z > z.maxZ) continue;
                    count++;
                }
                if (count == 0) { Debug.LogError($"{Prefix} {z.name} 렌더러 0 — 섹터 좌표 오류 의심"); _errors++; }

                float cx = (z.minX + z.maxX) * 0.5f, cz = (z.minZ + z.maxZ) * 0.5f;
                float halfSpan = Mathf.Max(z.maxX - z.minX, z.maxZ - z.minZ) * 0.5f * 1.05f;
                var camGo = new GameObject("Storage220_Cam_" + z.name);
                var cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.08f, 0.09f, 0.12f, 1f);
                cam.cullingMask = ~0;
                cam.transform.position = new Vector3(cx, 220f, cz);
                cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                cam.orthographicSize = halfSpan;
                string rel = $"qa220_storagefloor/{z.name}.png";
                Capture(cam, rel);
                Fact($"{Prefix} CAPTURE {rel} center=({cx:F1},{cz:F1}) span={halfSpan * 2f:F1} renderers={count}");
                UnityEngine.Object.DestroyImmediate(camGo);
            }

            Fact($"{Prefix} DONE errors={_errors}");
            FlushFacts();
            EditorApplication.Exit(_errors == 0 ? 0 : 2);
        }
        catch (Exception e)
        {
            Debug.LogError($"{Prefix} 예외: {e}");
            Fact($"{Prefix} 예외: {e}");
            FlushFacts();
            EditorApplication.Exit(3);
        }
    }

    private static bool InSector(Vector3 p, (string tag, float minX, float maxX, float minZ, float maxZ) s) =>
        p.x >= s.minX && p.x <= s.maxX && p.z >= s.minZ && p.z <= s.maxZ;

    private static string SectorTags(Vector3 p)
    {
        var tags = new List<string>();
        foreach (var s in Sectors) { if (InSector(p, s)) tags.Add($"[{s.tag}]"); }
        return tags.Count == 0 ? "[NONE]" : string.Join("", tags.ToArray());
    }

    /// <summary>a 섹터 집합에서 b 섹터들(합집합)에 없는 항목만 추출.</summary>
    private static string SetMinus(Dictionary<string, SortedSet<string>> sets, string a, string[] b)
    {
        if (!sets.TryGetValue(a, out var sa) || sa == null || sa.Count == 0) return "(없음)";
        var result = new SortedSet<string>();
        foreach (var item in sa)
        {
            bool found = false;
            foreach (var other in b)
            {
                if (sets.TryGetValue(other, out var sb) && sb != null && sb.Contains(item)) { found = true; break; }
            }
            if (!found) result.Add(item);
        }
        return result.Count == 0 ? "(없음)" : string.Join(" ; ", result);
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
        byte[] png = tex.EncodeToPNG();
        string fullPath = Path.Combine("TestOutput", relPath);
        File.WriteAllBytes(fullPath, png);
        if (png == null || png.Length == 0 || !File.Exists(fullPath)) { Debug.LogError($"{Prefix} 캡처 실패 {relPath}"); _errors++; }
        Debug.Log($"{Prefix} CAPTURE_OK {relPath} {(png != null ? png.Length / 1024 : 0)}KB");
        UnityEngine.Object.DestroyImmediate(tex);
        rt.Release();
        UnityEngine.Object.DestroyImmediate(rt);
    }

    private static void Fact(string line)
    {
        Facts.AppendLine(line);
    }

    private static void FlushFacts()
    {
        try
        {
            string dir = Path.Combine("TestOutput", "qa220_storagefloor");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "facts.log"), Facts.ToString(), new UTF8Encoding(false));
            Debug.Log($"{Prefix} FACTS_LOG written TestOutput/qa220_storagefloor/facts.log ({Facts.Length} chars)");
        }
        catch (Exception e)
        {
            Debug.LogError($"{Prefix} facts.log 기록 실패: {e}");
        }
    }
}
