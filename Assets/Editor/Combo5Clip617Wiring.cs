using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using System.IO;
using System.Text;

namespace ProjectName.EditorTools
{
    /// <summary>
    /// [617차] 검 5타 콤보 — VARCO 신규 3클립 이어붙이기 배치(VarcoCombatClips275Wiring 선례 준용:
    /// -executeMethod 정적 엔트리 + EditorApplication.Exit + AssetDatabase/AnimatorController API만 사용 —
    /// YAML 직접 편집 금지 계약 §11-5 — 멱등 설계).
    ///  ① 신규 3 FBX(Assets/VARCOCombatClips) Human + sourceAvatar=null(셀프 아바타 — 275차 확정 정책) 멱등 임포트.
    ///  ② 스윙창 절단(616차 TrimRollClips616 선례): ProbeSwingTiming617 실측 활성 구간으로 clipAnimations
    ///     firstFrame/lastFrame 절단 — 클립명 "Take 001" 유지(서브클립 fileID 불변). 전주/후주 무동작 제거.
    ///  ③ Player_AC 신규 3스테이트 WeaponComboStage3/4/5 신설 + 모션 배선(1클립=1클릭). 기존 스테이트의
    ///     모션은 절대 교체 금지 — 전/후 바인딩 전수 대조 로그로 무변경 증명.
    ///  ④ 전이 없음(WeaponCombo 동형 — 진입/홀드/종료 전부 드라이버 Play/CrossFade 소유 — 홀드 리와인드
    ///     패턴과 폴백 전이 간섭 방지). 파라미터 신설 없음.
    /// 절단 상수 근거: TestOutput/probe617.log [ProbeSwing617-SUMMARY] 행.
    /// 사용: Unity.exe -batchmode -nographics -projectPath C:\Unity\code -executeMethod Combo5Clip617Wiring.Wire -logFile C:\Unity\code\TestOutput\wire617.log
    /// </summary>
    public static class Combo5Clip617Wiring
    {
        const string CtrlPath = "Assets/Resources/Animation/Controllers/Player_AC.controller";
        const string ClipsRoot = "Assets/VARCOCombatClips";

        /// <summary>[617차] 신규 3클립 절단 상수 — probe617 실측 활성창 [t0,t1] + 여유 마진(전주 브레이킹 방지
        /// 시작 -0.1s, 후주 정지 유지 +0.1s). 프레임 환산은 임포터 fps 추정으로 수행.</summary>
        struct ClipTrim { public string fileBase; public string stateName; public float t0, t1; public float apex; }

        static readonly ClipTrim[] Trims =
        {
            new ClipTrim { fileBase="sword_slash_91acd9c3",           stateName="WeaponComboStage3", t0=0.10f, t1=1.55f, apex=1.13f },
            new ClipTrim { fileBase="spin_sword_attack08_74dbaba3",   stateName="WeaponComboStage4", t0=1.00f, t1=5.50f, apex=2.28f },
            new ClipTrim { fileBase="rising_sword_slash_60b9adfe",    stateName="WeaponComboStage5", t0=1.30f, t1=3.75f, apex=2.23f },
        };

        static bool _error;

        public static void Wire()
        {
            int exitCode = 0;
            try { RunBatch(); }
            catch (System.Exception ex)
            {
                Debug.LogError("[Wire617] 배치 실패: " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
                exitCode = 1;
            }
            Debug.Log("[Wire617] BUILDER_EXIT " + exitCode);
            EditorApplication.Exit(exitCode);
        }

        static void RunBatch()
        {
            // ── 1) Human + 셀프 아바타 멱등 임포트 ──
            foreach (var t in Trims)
            {
                string path = FindFbxPath(t.fileBase);
                if (path == null) throw new System.InvalidOperationException("FBX 미발견: " + t.fileBase);
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) throw new System.InvalidOperationException("임포터 없음: " + path);
                bool dirty = false;
                if (importer.animationType != ModelImporterAnimationType.Human)
                {
                    importer.animationType = ModelImporterAnimationType.Human;   // [Unity 6] 휴머노이드 멤버명=Human(275 배치 선례)
                    dirty = true;
                }
                if (importer.sourceAvatar != null)
                {
                    importer.sourceAvatar = null;   // 셀프 아바타 계약(275차 수리) — 멱등
                    dirty = true;
                }
                if (dirty) { importer.SaveAndReimport(); AssetDatabase.Refresh(); }
                Debug.Log($"[Wire617] 임포트 확인: {Path.GetFileName(path)} type={importer.animationType} srcAvatar={(importer.sourceAvatar != null ? importer.sourceAvatar.name : "null(self)")}");
            }

            // ── 2) Player_AC 사전 바인딩 전수 덤프(무변경 증명 기준선) ──
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(CtrlPath);
            if (ctrl == null) throw new System.InvalidOperationException("컨트롤러 없음: " + CtrlPath);
            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            string before = DumpBindings(sm);
            Debug.Log("[Wire617] ── 배선 전 전체 스테이트→모션 바인딩 ──\n" + before);
            int statesBefore = sm.states.Length;

            // 충돌 확인 — 후보명이 기존 스테이트와 충돌 없음을 재확인(멱등 게이트)
            AnimatorState idle = FindStateRecursive(sm, "Idle");
            if (idle == null) throw new System.InvalidOperationException("Idle 상태 미발견");

            // ── 3) 절단 + 상태 신설 + 모션 배선 ──
            int created = 0, trimmed = 0, bound = 0;
            Vector2 basePos = new Vector2(880f, 80f);
            for (int i = 0; i < Trims.Length; i++)
            {
                var t = Trims[i];
                string path = FindFbxPath(t.fileBase);
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;

                // 3-1) 절단 — 클립명 "Take 001" 유지(서브클립 fileID 불변 — 616차 계약)
                float fps = InferFps(importer, path);
                var ca = new ModelImporterClipAnimation
                {
                    takeName = "Take 001",
                    name = "Take 001",   // 클립명 유지 계약
                    firstFrame = t.t0 * fps,
                    lastFrame = t.t1 * fps,
                    loopTime = false,
                    loopPose = false
                };
                importer.clipAnimations = new[] { ca };
                importer.SaveAndReimport();
                AssetDatabase.Refresh();
                trimmed++;

                AnimationClip clip = LoadClipByPath(path);
                if (clip == null) { _error = true; Debug.LogError("[Wire617] 절단 후 클립 로드 실패: " + path); continue; }
                float newLen = clip.length;
                float impactLocal = newLen > 0.01f ? Mathf.Clamp01((t.apex - t.t0) / (t.t1 - t.t0)) : 0.5f;
                Debug.Log($"[Wire617] 절단: {Path.GetFileName(path)} fps={fps:F1} frames=[{ca.firstFrame:F0}~{ca.lastFrame:F0}] → len={newLen:F2}s " +
                          $"창=[{t.t0:F2}~{t.t1:F2}]s 정점={t.apex:F2}s → 임팩트NT={impactLocal:F3} (드라이버 WeaponMeleeSegmentTable 상수 근거)");

                // 3-2) 상태 신설 + 모션 배선(멱등 — 기존 모션과 동일하면 무이벤트)
                AnimatorState state = FindStateRecursive(sm, t.stateName);
                if (state == null)
                {
                    state = sm.AddState(t.stateName, basePos + new Vector2(i * 160f, 0f));
                    created++;
                    Debug.Log("[Wire617] 상태 신설: " + t.stateName);
                }
                if (state.motion != clip)
                {
                    string oldName = state.motion != null ? state.motion.name : "null";
                    state.motion = clip;
                    EditorUtility.SetDirty(ctrl);
                    Debug.Log($"[Wire617] 모션 배선: {t.stateName} {oldName} → {clip.name} ({newLen:F2}s)");
                }
                if (state.motion == clip) bound++;
            }
            AssetDatabase.SaveAssets();

            // ── 4) 무변경 증명 — 배선 후 전체 덤프 + 기존 스테이트 바인딩 대조(이름 키 매핑 비교) ──
            string after = DumpBindings(sm);
            Debug.Log("[Wire617] ── 배선 후 전체 스테이트→모션 바인딩 ──\n" + after);

            var beforeMap = ParseBindingDump(before);
            var afterMap = ParseBindingDump(after);
            int changedExisting = 0;
            foreach (var kv in beforeMap)   // 기존 존재 스테이트만 — 신규 3스테이트는 before에 부재
            {
                if (!afterMap.TryGetValue(kv.Key, out string afterMotion)
                    || afterMotion != kv.Value)
                {
                    changedExisting++;
                    Debug.LogError("[Wire617] 기존 스테이트 바인딩 변경 감지(금지 계약 위반!): " + kv.Key + " " + kv.Value + " → "
                        + (afterMap.TryGetValue(kv.Key, out string m) ? m : "(삭제됨)"));
                }
            }
            Debug.Log($"[Wire617] ✅ 스테이트 수 실측: {statesBefore}→{sm.states.Length}(베이스 레이어) — 신규 생성={created}, 절단={trimmed}, 바인딩={bound}/3, 기존바인딩변경={changedExisting}(계약: 0)");
            // [617차 후속] 멱등 재검증 허용 — 재실행(created=0, 기존 스테이트 존재)도 성공으로 판정한다.
            // 계약 불변식은 '바인딩 3/3 + 기존 바인딩 변경 0'이며, created==3은 최초 실행 시의 관측값일 뿐이다.
            if (bound != 3 || changedExisting != 0) _error = true;
            if (_error) throw new System.InvalidOperationException("wire617 배치 불완전 — 로그 확인");
        }

        /// <summary>임포터 fps 추정 — clipAnimations 비면 defaultClipAnimations의 lastFrame/클립 길이(신규 임포트 경로).</summary>
        static float InferFps(ModelImporter importer, string path)
        {
            var defaults = importer != null ? importer.defaultClipAnimations : null;
            if (defaults != null && defaults.Length > 0 && defaults[0].lastFrame > 1f)
            {
                float len = ProbeClipLength(path);
                if (len > 0.01f) return defaults[0].lastFrame / len;
            }
            var existing = importer != null ? importer.clipAnimations : null;
            if (existing != null && existing.Length > 0 && existing[0].lastFrame > 1f)
            {
                float len = ProbeClipLength(path);
                if (len > 0.01f) return existing[0].lastFrame / len;
            }
            return 30f;   // VARCO 표준 폴백
        }

        static float ProbeClipLength(string path)
        {
            var clip = LoadClipByPath(path);
            return clip != null ? clip.length : -1f;
        }

        static AnimationClip LoadClipByPath(string path)
        {
            return AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"))
                ?? AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault();
        }

        static string FindFbxPath(string fileBase)
        {
            return AssetDatabase.FindAssets(fileBase, new[] { ClipsRoot })
                .Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p => Path.GetFileName(p).StartsWith(fileBase, System.StringComparison.Ordinal)
                                     && p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>전체 스테이트→모션 바인딩 덤프 — 정렬 보장(이름순)으로 전/후 대조 가능 형태.</summary>
        static string DumpBindings(AnimatorStateMachine sm)
        {
            var sb = new StringBuilder();
            var rows = new System.Collections.Generic.List<string>();
            CollectBindings(sm, rows);
            rows.Sort(System.StringComparer.Ordinal);
            foreach (var r in rows) sb.AppendLine(r);
            return sb.ToString();
        }

        static void CollectBindings(AnimatorStateMachine sm, System.Collections.Generic.List<string> rows)
        {
            if (sm == null) return;
            foreach (var st in sm.states)
                if (st.state != null)
                    rows.Add($"{st.state.name} → {(st.state.motion != null ? st.state.motion.name : "null")}");
            foreach (var child in sm.stateMachines)
                if (child.stateMachine != null) CollectBindings(child.stateMachine, rows);
        }

        /// <summary>덤프 행 "이름 → 모션" → 이름 키 매핑(무변경 대조용).</summary>
        static System.Collections.Generic.Dictionary<string, string> ParseBindingDump(string dump)
        {
            var map = new System.Collections.Generic.Dictionary<string, string>();
            foreach (var lineRaw in dump.Split('\n'))
            {
                string line = lineRaw.TrimEnd('\r');
                int arrow = line.IndexOf(" → ", System.StringComparison.Ordinal);
                if (arrow <= 0) continue;
                map[line.Substring(0, arrow)] = line.Substring(arrow + 3);
            }
            return map;
        }

        static AnimatorState FindStateRecursive(AnimatorStateMachine sm, string stateName)
        {
            if (sm == null) return null;
            foreach (var st in sm.states)
                if (st.state != null && st.state.name == stateName) return st.state;
            foreach (var child in sm.stateMachines)
                if (child.stateMachine != null)
                {
                    var found = FindStateRecursive(child.stateMachine, stateName);
                    if (found != null) return found;
                }
            return null;
        }
    }
}
