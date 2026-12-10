// [273차 Phase C-1] 패링 FX 원기둥 진단 프로브 — 수리 금지·진단만.
// 지시서: docs/273_PROBE_INSTRUCTION.md / 스펙: docs/273_ROUND_SPEC.md §4 C1.
// 목적: 사용자가 본 "패링 시 원기둥(세로 기둥형 실루엣)"의 근원 프리팹 확정 + 세로 파동 프리팹
//   (VFX_Shockwave_Vertical_01_White)의 기준축/방향 실측 — 캡처 1프리팹당 1장 + 로그 덤프.
// 골격: Assets/Editor/Probe270SwordGrip.cs 준용([InitializeOnLoad]+SessionState 스테이지 머신+Tick+Exit(0/1)).
//   Probe270은 Play 진입(600프레임 대기)이었으나 본 프로브는 지시서대로 **임시 씬 EditMode**에서
//   프리팹 단독 스폰 → 파티클 Simulate(0.3s 유예 — "기존 Probe 300프레임 유예"의 EditMode 등가) →
//   512×512 캡처 → DestroyImmediate 정리. ProcRing(RingRunner Update 의존)은 EditMode 정지 프레임
//   상태(스폰 순간) 캡처 — 그 사실을 로그에 기록(지시서 명시).
// 배치 실행(compile_test.sh/run271b.sh의 wslpath 변환 선례 준용):
//   Unity.exe -batchmode -projectPath C:\Unity\code -executeMethod Poison.Editor.Probe273ParryFx.Run -logFile TestOutput/probe273.log
// 캡처: C:/Unity/code/TestOutput/Probe273_<후보명>.png 7종 / 요약: C:/Unity/code/TestOutput/probe273_result.txt
// 런타임 코드 수정 0건 — PlayerCombat/ShockwaveRingFX/ParryAssetFX/Resources 프리팹 전부 읽기 전용 관측.
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ProjectName.Systems;

namespace Poison.Editor
{
    [InitializeOnLoad]
    public static class Probe273ParryFx
    {
        const string StageKey = "Probe273.Stage";
        const string OutDir = "C:/Unity/code/TestOutput";
        const string ResultPath = OutDir + "/probe273_result.txt";
        const string Marker = "[273차][ParryFx]";
        const int CaptureW = 512, CaptureH = 512;   // 지시서 — 캡처 512×512
        const float GraceSeconds = 0.3f;            // 지시서 — 스폰 직후 0.3s 유예(EditMode는 PS.Simulate로 등가 구현)
        const float CamFov = 65f;                   // 3m 거리에서 ~3.8m 시야 — 후보 실루엣 판독용
        static readonly Vector3 SpawnPos = new Vector3(0f, 0.9f, 0f);   // 지시서 — 스폰 지점 y=0.9(접촉점 기준)
        static readonly Vector3 CamPos = new Vector3(0f, 1.2f, -3f);    // 스폰 지점에서 3m, 높이 1.2m, -Z쪽에서 +Z 응시
        static readonly Color BackgroundCol = new Color32(0x40, 0x40, 0x40, 0xFF);  // 배경 대비 #404040 솔리드

        /// <summary>후보 7종(지시서 목록 순서). RotKind: 0=identity, 1=LookRotation(Vector3.forward)(sparkDir 가설), 2=절차 Spawn.</summary>
        struct Candidate
        {
            public string Label, Path;
            public int RotKind;
            public Candidate(string label, string path, int rotKind) { Label = label; Path = path; RotKind = rotKind; }
        }
        static readonly Candidate[] Candidates =
        {
            new Candidate("Guard_01",       "Assets/Resources/VFX/Parry/Guard_01.prefab", 0),
            new Candidate("Holy_hit",       "Assets/Resources/VFX/Parry/Holy hit.prefab", 0),
            new Candidate("Hit_01",         "Assets/Resources/VFX/Parry/Hit_01.prefab", 0),
            new Candidate("FlatWhite",      "Assets/Resources/FX/Shockwaves/VFX_Shockwave_01_White_Big_1s.prefab", 0),
            new Candidate("Vertical_id",    "Assets/Vefects/Easy Shockwaves VFX URP/VFX/Shockwaves/Particles/VFX_Shockwave_Vertical_01_White_Big_1s.prefab", 0),
            new Candidate("Vertical_facing","Assets/Vefects/Easy Shockwaves VFX URP/VFX/Shockwaves/Particles/VFX_Shockwave_Vertical_01_White_Big_1s.prefab", 1),
            new Candidate("ProcRing",       null, 2),
        };

        static readonly List<string> _fxLogs = new List<string>();
        static bool _logHooked;
        static Camera _cam;
        static readonly StringBuilder _result = new StringBuilder();

        static Probe273ParryFx()
        {
            EditorApplication.update += Tick;
        }

        /// <summary>-executeMethod 진입점(지시서 배치 명령 준수) — Probe270.Entry와 동일 역할.</summary>
        public static void Run()
        {
            SessionState.SetString(StageKey, "boot");
            Debug.Log("[Probe273] Run — 스테이지=boot (EditMode 진단 — 플레이 진입 없음)");
        }

        static void Tick()
        {
            string stage = SessionState.GetString(StageKey, "");
            if (stage == "boot")
            {
                if (EditorApplication.isUpdating || EditorApplication.isCompiling) return;
                try
                {
                    SessionState.SetString(StageKey, "capture");
                    BuildTempScene();
                    HookLog();
                    int okCount = CaptureAll();
                    WriteResult(okCount);
                    Debug.Log($"[Probe273] 관측 완료 ok={okCount}/7 → {ResultPath}");
                    EditorApplication.Exit(okCount > 0 ? 0 : 1);
                }
                catch (System.Exception e)
                {
                    Debug.Log($"{Marker} 치명예외 — Exit(1)\n{e}");
                    try { File.WriteAllText(ResultPath, $"FATAL {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}\n{e}"); } catch { }
                    EditorApplication.Exit(1);
                }
                return;
            }
            // stage "capture" 이후는 한 Tick에서 완주 설계 — 재진입 없음. 미지정 스테이지 무시.
        }

        /// <summary>임시 씬(빈 씬) + 카메라 1대 + 조명 1개 자가 구성 — 배경 오브젝트 없음(지시서).</summary>
        static void BuildTempScene()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Probe273Cam");
            _cam = camGo.AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = BackgroundCol;
            _cam.transform.position = CamPos;
            _cam.transform.LookAt(SpawnPos);      // 스폰 지점(0,0.9,0) 응시
            _cam.fieldOfView = CamFov;
            _cam.tag = "MainCamera";

            var sunGo = new GameObject("Probe273Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.0f;
            sunGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);   // Probe266 선례 — Lit 셰이더 폴백용(배경 오브젝트 아님)

            Directory.CreateDirectory(OutDir);
            _result.AppendLine($"=== [273차 Phase C-1] 패링 FX 후보 원기둥 진단 — {System.DateTime.Now:yyyy-MM-dd HH:mm:ss} ===");
            _result.AppendLine("모드: EditMode(플레이 진입 없음) — 파티클은 PS.Simulate(0.3s) 정지 상태, 절차 링(RingRunner=Update 의존)은 EditMode에서 정지 프레임 상태(스폰 순간) 캡처 — 지시서 EditMode 안전 규정 준수.");
            _result.AppendLine($"카메라 pos={CamPos.ToString("F3")} lookAt={SpawnPos.ToString("F3")} fov={CamFov} 배경=#404040 솔리드, 캡처 {CaptureW}×{CaptureH}");
            Debug.Log($"{Marker} 임시 씬 구성 완료 cam={CamPos.ToString("F3")} spawn={SpawnPos.ToString("F3")}");
        }

        static int CaptureAll()
        {
            int ok = 0;
            foreach (var c in Candidates)
            {
                string status;
                try { status = CaptureCandidate(c); }
                catch (System.Exception e) { status = $"FAILED 예외 {e.GetType().Name}: {e.Message}\n{e.StackTrace}"; }
                _result.AppendLine($"[후보] {c.Label} : {status.Split('\n')[0]}");
                Debug.Log($"{Marker} 후보 {c.Label} → {status}");
                if (status.StartsWith("OK")) ok++;
            }
            return ok;
        }

        /// <summary>후보 1종 단독 스폰 → 유예(0.3s) → 캡처 → 계층/렌더러/스케일 덤프 → DestroyImmediate. 반환 문자열 선두가 상태 토큰.</summary>
        static string CaptureCandidate(Candidate c)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"--- 후보 {c.Label} (path={c.Path ?? "<절차 ShockwaveRingFX.Spawn>"}) ---");

            if (c.RotKind == 2)
                return CaptureProcRing(sb);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(c.Path);
            if (prefab == null)
            {
                sb.AppendLine("MISSING AssetDatabase.LoadAssetAtPath 실패 — 경로 확인 요망");
                return sb.ToString();
            }

            // [273차] 회전 — 0=identity(현재 게임 동작), 1=LookRotation(Vector3.forward)(sparkDir 가설, PlayerCombat L1511 sparkDir=-kbDir)
            Quaternion rot = c.RotKind == 1 ? Quaternion.LookRotation(Vector3.forward) : Quaternion.identity;
            sb.AppendLine($"rotation={(c.RotKind == 1 ? "LookRotation(Vector3.forward)" : "identity")}"
                + (c.RotKind == 1 ? " (주의: LookRotation((0,0,1))는 수학상 identity와 동일 — 두 캡처 비교는 프리팹 기준축 자체 판정 근거)" : ""));

            var go = Object.Instantiate(prefab, SpawnPos, rot);
            go.name = c.Label;
            sb.AppendLine($"OK 스폰 worldPos={go.transform.position.ToString("F3")} rootLocalScale={go.transform.localScale.ToString("F3")}");

            // [273차] 유예 0.3s — EditMode에는 프레임 진행이 없으므로 최상위 PS에 Simulate(0.3, withChildren, restart).
            int psTop = SimulateParticles(sb, go);

            DumpHierarchy(sb, go.transform, 0);
            DumpRenderers(sb, go, out var total, out bool hasTotal);
            if (hasTotal)
                sb.AppendLine($"TOTAL boundsCenter={total.center.ToString("F3")} boundsSize={total.size.ToString("F3")} (size.y≫size.z→세로 기둥형, size.z≈0+size.y 작음→바닥 평면형 판별 근거)");

            string file = $"{OutDir}/Probe273_{c.Label}.png";   // 라벨 공백은 _ 치환(Holy hit→Holy_hit)
            File.WriteAllBytes(file, CaptureCamPNG(_cam, CaptureW, CaptureH));
            sb.AppendLine($"CAPTURE {file} (PS top={psTop}, simulate={GraceSeconds:F1}s)");

            Object.DestroyImmediate(go);   // 지시서 — 정리는 DestroyImmediate(EditMode)
            return sb.ToString();
        }

        /// <summary>절차 후보 — ShockwaveRingFX.Spawn(pos, 1.2, white, 0.55)(지시서 시그니처). HideAndDontSave라 Resources.FindObjectsOfTypeAll로 회수.</summary>
        static string CaptureProcRing(StringBuilder sb)
        {
            var before = new HashSet<int>();
            foreach (var g in Resources.FindObjectsOfTypeAll<GameObject>())
                if (g != null && g.name == "ShockwaveRing") before.Add(g.GetInstanceID());

            Color white = FXPalette.ParryWhite;   // 게임 패링 계약색(§6) — 밝기 부스트는 SpawnCore 내부 처리(관측 대상)
            ShockwaveRingFX.Spawn(SpawnPos, 1.2f, white, 0.55f);

            GameObject ring = null;
            foreach (var g in Resources.FindObjectsOfTypeAll<GameObject>())
            {
                if (g == null || g.name != "ShockwaveRing" || before.Contains(g.GetInstanceID())) continue;
                ring = g; break;
            }
            if (ring == null)
            {
                sb.AppendLine("MISSING ShockwaveRing 스폰 미확인 — [ShockwaveRingFX] 로그 참조(예산 가드/자산 로드 실패 가능)");
                return sb.ToString();
            }

            sb.AppendLine($"OK 슈표 ShockwaveRing worldPos={ring.transform.position.ToString("F3")} localScale={ring.transform.localScale.ToString("F3")}");
            string runnerType = "<없음>";
            foreach (var comp in ring.GetComponents<Component>())
                if (comp != null && comp.GetType().Name == "RingRunner") runnerType = "RingRunner 존재";
            sb.AppendLine($"Runner={runnerType} — RingRunner는 Update(Time.deltaTime) 기반 트윈 → **EditMode에서는 Update 미작동 → 정지 프레임 상태(스폰 순간 startRadius=0.2, 최대 알파) 캡처** — 확산 과정(→r=1.2, 페이드)은 미반영(지시서 기록 의무 항목)");

            foreach (var r in ring.GetComponentsInChildren<Renderer>(true))
                sb.AppendLine($"Renderer {r.GetType().Name} {r.name} enabled={r.enabled} sharedMat={(r.sharedMaterial != null ? r.sharedMaterial.name : "<null>")}"
                    + $" boundsCenter={r.bounds.center.ToString("F3")} boundsSize={r.bounds.size.ToString("F3")}");
            sb.AppendLine("단독 스폰(동시 1개 — MaxConcurrentRings=24 예산 가드 무관)");

            string file = $"{OutDir}/Probe273_ProcRing.png";
            File.WriteAllBytes(file, CaptureCamPNG(_cam, CaptureW, CaptureH));
            sb.AppendLine($"CAPTURE {file}");

            Object.DestroyImmediate(ring);   // [156차 P5 선례] EditMode 정리 — DestroyImmediate
            return sb.ToString();
        }

        /// <summary>최상위 PS만 Simulate(0.3s, withChildren, restart) — 중복 시뮬 방지. 시뮬한 top 수 반환.</summary>
        static int SimulateParticles(StringBuilder sb, GameObject go)
        {
            var tops = new List<ParticleSystem>();
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                var p = ps.transform.parent;
                bool top = true;
                while (p != null && p != go.transform)
                {
                    if (p.GetComponent<ParticleSystem>() != null) { top = false; break; }
                    p = p.parent;
                }
                if (top) tops.Add(ps);
            }
            foreach (var ps in tops)
            {
                try { ps.Simulate(GraceSeconds, true, true); }
                catch (System.Exception e) { sb.AppendLine($"PS Simulate 예외(무해) {ps.name}: {e.Message}"); }
            }
            sb.AppendLine($"ParticleSystem 총 {go.GetComponentsInChildren<ParticleSystem>(true).Length}개(최상위 {tops.Count}개) — Simulate({GraceSeconds:F1}s) 후 캡처");
            return tops.Count;
        }

        /// <summary>자식 계층 전체 덤프 — 이름/컴포넌트/localPos/localScale/localEuler(지시서 덤프 의무).</summary>
        static void DumpHierarchy(StringBuilder sb, Transform t, int depth)
        {
            var pad = new string(' ', depth * 2);
            var comps = new List<string>();
            foreach (var c in t.GetComponents<Component>()) if (c != null) comps.Add(c.GetType().Name);
            sb.AppendLine($"{pad}{t.name} [{string.Join(", ", comps)}]"
                + $" localPos=({t.localPosition.x:F3},{t.localPosition.y:F3},{t.localPosition.z:F3})"
                + $" localScale=({t.localScale.x:F3},{t.localScale.y:F3},{t.localScale.z:F3})"
                + $" localEuler=({t.localRotation.eulerAngles.x:F0},{t.localRotation.eulerAngles.y:F0},{t.localRotation.eulerAngles.z:F0})");
            for (int i = 0; i < t.childCount; i++) DumpHierarchy(sb, t.GetChild(i), depth + 1);
        }

        /// <summary>렌더러 목록 덤프 — 타입/활성/bounds/머티리얼 + 전체 bounds 집계(ParticleSystemRenderer 포함 — 실루엣 주체).</summary>
        static void DumpRenderers(StringBuilder sb, GameObject go, out Bounds total, out bool hasTotal)
        {
            total = default; hasTotal = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                sb.AppendLine($"Renderer {r.GetType().Name} {r.name} enabled={r.enabled}"
                    + $" sharedMat={(r.sharedMaterial != null ? r.sharedMaterial.name : "<null>")}"
                    + $" boundsCenter={r.bounds.center.ToString("F3")} boundsSize={r.bounds.size.ToString("F3")}");
                if (r.enabled) { if (!hasTotal) { total = r.bounds; hasTotal = true; } else total.Encapsulate(r.bounds); }
            }
        }

        /// <summary>[ShockwaveRingFX] 런타임 로그 실시간 수집 — 결과 파일 첨부용(Probe270 HookLog 선례).</summary>
        static void HookLog()
        {
            if (_logHooked) return;
            _logHooked = true;
            Application.logMessageReceived += (condition, stack, type) =>
            {
                if (!string.IsNullOrEmpty(condition) && condition.Contains("[ShockwaveRingFX]"))
                    _fxLogs.Add(condition);
            };
        }

        static void WriteResult(int okCount)
        {
            _result.AppendLine($"캡처 성공 {okCount}/7 → TestOutput/Probe273_*.png");
            _result.AppendLine("--- 수집 [ShockwaveRingFX] 로그 ---");
            if (_fxLogs.Count == 0) _result.AppendLine("<수집된 [ShockwaveRingFX] 로그 없음>");
            foreach (var l in _fxLogs) _result.AppendLine(l);
            _result.AppendLine("=== 끝 — 런타임 코드 무변경(진단만). 판정(원기둥 근원/기준축)은 부모 vision 재판정 대기 ===");
            try { File.WriteAllText(ResultPath, _result.ToString()); }
            catch (System.Exception e) { Debug.Log($"{Marker} 결과기록 예외 {e}"); }
        }

        /// <summary>RT 캡처 — Probe270SwordGrip.CaptureCamPNG 구조 준용(임시 RT+ReadPixels, 직후 해제).</summary>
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
}
