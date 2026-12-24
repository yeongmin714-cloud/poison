using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using System.IO;
using System.Text;

namespace ProjectName.EditorTools
{
    /// <summary>
    /// [618차] 창 5타 확장 배치 — stab11/stab12/spear_attack10 Human+셀프아바타 임포트·절단·
    /// Player_AC 신규 3스테이트(SpearComboStage3/4/5) 신설 + 모션 배선.
    /// Combo5Clip617Wiring 선례 완전 준용(-executeMethod 정적 엔트리 + EditorApplication.Exit + 멱등 +
    /// 기존 스테이트 바인딩 무변경 대조). 절단 창 근거: TestOutput/probe618.log [SPEAR] 행
    /// (stab12 스윙 정점 1.93s, spear_attack10 스윙 정점 6.03s — 절단 [정점-0.7, 정점+0.7] 통일 → 임팩트 NT 0.52).
    /// stab11은 미실측이므로 본 배치가 616차 레시피(ProbeClips618 동일 상수)로 자체 실측 후 절단.
    /// 사용: Unity.exe -batchmode -nographics -projectPath C:\Unity\code -executeMethod SpearComboStage618Wiring.Wire -logFile C:\Unity\code\TestOutput\wire618.log
    /// </summary>
    public static class SpearComboStage618Wiring
    {
        const string CtrlPath = "Assets/Resources/Animation/Controllers/Player_AC.controller";
        const string ClipsRoot = "Assets/VARCOCombatClips";
        const float BinSeconds = 0.05f;        // ProbeClips618 동일 상수 — 실측 레시피 일치
        const float ThresholdRatio = 0.03f;
        const float BurstMergeGap = 0.10f;
        const float BurstMinDuration = 0.15f;
        const float StageHalfWindow = 0.7f;    // 스테이지 절단 = 정점 ±0.7s (1.4s 클립 — 드라이버 임팩트 NT 0.52 계약)

        struct ClipTrim { public string fileBase; public string stateName; public float t0, t1, apex; public bool selfMeasure; }

        static readonly ClipTrim[] Trims =
        {
            new ClipTrim { fileBase="stab11_883484d3",         stateName="SpearComboStage3", selfMeasure=true },
            new ClipTrim { fileBase="stab12_17ded7dc",         stateName="SpearComboStage4", t0=1.20f, t1=2.60f, apex=1.93f },
            new ClipTrim { fileBase="spear_attack10_b701ba25", stateName="SpearComboStage5", t0=5.30f, t1=6.70f, apex=6.03f },
        };

        static bool _error;

        public static void Wire()
        {
            int exitCode = 0;
            try { RunBatch(); }
            catch (System.Exception ex)
            {
                Debug.LogError("[Wire618] 배치 실패: " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
                exitCode = 1;
            }
            Debug.Log("[Wire618] BUILDER_EXIT " + exitCode);
            EditorApplication.Exit(exitCode);
        }

        static void RunBatch()
        {
            // ── 1) Human + 셀프 아바타 멱등 임포트(617 선례) ──
            foreach (var t in Trims)
            {
                string path = FindFbxPath(t.fileBase);
                if (path == null) throw new System.InvalidOperationException("FBX 미발견: " + t.fileBase);
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) throw new System.InvalidOperationException("임포터 없음: " + path);
                bool dirty = false;
                if (importer.animationType != ModelImporterAnimationType.Human) { importer.animationType = ModelImporterAnimationType.Human; dirty = true; }
                if (importer.sourceAvatar != null) { importer.sourceAvatar = null; dirty = true; }
                if (dirty) { importer.SaveAndReimport(); AssetDatabase.Refresh(); }
                Debug.Log("[Wire618] 임포트 확인: " + Path.GetFileName(path) + " type=" + importer.animationType
                    + " srcAvatar=" + (importer.sourceAvatar != null ? importer.sourceAvatar.name : "null(self)"));
            }

            // ── 2) Player_AC 배선 전 바인딩 기준선 ──
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(CtrlPath);
            if (ctrl == null) throw new System.InvalidOperationException("컨트롤러 없음: " + CtrlPath);
            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            string before = DumpBindings(sm);
            int statesBefore = sm.states.Length;
            Debug.Log("[Wire618] ── 배선 전 전체 스테이트→모션 바인딩 ──\n" + before);

            // ── 3) 절단 + 스테이트 신설 + 모션 배선 ──
            int created = 0, trimmed = 0, bound = 0;
            Vector2 basePos = new Vector2(880f, 240f);
            for (int i = 0; i < Trims.Length; i++)
            {
                var t = Trims[i];
                string path = FindFbxPath(t.fileBase);
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;

                // 3-1) 절단 — 클립명 "Take 001" 유지(서브클립 fileID 불변 — 616/617 계약)
                var existing = importer.clipAnimations;
                if (t.selfMeasure && existing != null && existing.Length > 0 && existing[0].lastFrame > 1f)
                {
                    // 멱등 재실행 — 이미 절단된 스테이지는 기존 창 재사용(절단 후 클립 재측정 방지)
                    float len0 = ProbeClipLength(path);
                    float fps0 = existing[0].lastFrame > 1f && len0 > 0.01f ? existing[0].lastFrame / len0 : 30f;
                    t.t0 = existing[0].firstFrame / fps0;
                    t.t1 = existing[0].lastFrame / fps0;
                    t.apex = t.t0 + (t.t1 - t.t0) * 0.52f;
                    Debug.Log("[Wire618] 기절단 재사용(idempotent): " + Path.GetFileName(path) + " 창=[" + t.t0.ToString("F2") + "~" + t.t1.ToString("F2") + "]s");
                }
                else if (t.selfMeasure)
                {
                    SelfMeasure(ref t, path);   // [618차] stab11 자체 실측 — 616차 레시피 동일 상수
                }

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
                if (clip == null) { _error = true; Debug.LogError("[Wire618] 절단 후 클립 로드 실패: " + path); continue; }
                float newLen = clip.length;
                float impactLocal = newLen > 0.01f ? Mathf.Clamp01((t.apex - t.t0) / (t.t1 - t.t0)) : 0.5f;
                Debug.Log("[Wire618] 절단: " + Path.GetFileName(path) + " fps=" + fps.ToString("F1")
                    + " frames=[" + ca.firstFrame.ToString("F0") + "~" + ca.lastFrame.ToString("F0") + "] → len=" + newLen.ToString("F2") + "s"
                    + " 창=[" + t.t0.ToString("F2") + "~" + t.t1.ToString("F2") + "]s 정점=" + t.apex.ToString("F2") + "s"
                    + " → 임팩트NT=" + impactLocal.ToString("F3") + " (드라이버 SpearStage 임팩트 상수 근거)");

                // 3-2) 스테이트 신설 + 모션 배선(멱등)
                AnimatorState state = FindStateRecursive(sm, t.stateName);
                if (state == null)
                {
                    state = sm.AddState(t.stateName, basePos + new Vector2(i * 160f, 0f));
                    created++;
                    Debug.Log("[Wire618] 상태 신설: " + t.stateName);
                }
                if (state.motion != clip)
                {
                    string oldName = state.motion != null ? state.motion.name : "null";
                    state.motion = clip;
                    EditorUtility.SetDirty(ctrl);
                    Debug.Log("[Wire618] 모션 배선: " + t.stateName + " " + oldName + " → " + clip.name + " (" + newLen.ToString("F2") + "s)");
                }
                if (state.motion == clip) bound++;
            }
            AssetDatabase.SaveAssets();

            // ── 4) 무변경 증명 — 배선 후 대조 ──
            string after = DumpBindings(sm);
            var beforeMap = ParseBindingDump(before);
            var afterMap = ParseBindingDump(after);
            int changedExisting = 0;
            foreach (var kv in beforeMap)
            {
                if (!afterMap.TryGetValue(kv.Key, out string afterMotion) || afterMotion != kv.Value)
                {
                    changedExisting++;
                    Debug.LogError("[Wire618] 기존 스테이트 바인딩 변경 감지(금지 계약 위반!): " + kv.Key + " " + kv.Value + " → "
                        + (afterMap.TryGetValue(kv.Key, out string m) ? m : "(삭제됨)"));
                }
            }
            Debug.Log("[Wire618] ✅ 스테이트 수 실측: " + statesBefore + "→" + sm.states.Length + "(베이스 레이어) — 신규 생성=" + created
                + ", 절단=" + trimmed + ", 바인딩=" + bound + "/3, 기존바인딩변경=" + changedExisting + "(계약: 0)");
            if (bound != 3 || changedExisting != 0) _error = true;
            if (_error) throw new System.InvalidOperationException("wire618 배치 불완전 — 로그 확인");
            Debug.Log("[Wire618] ── 배선 후 전체 스테이트→모션 바인딩 ──\n" + after);
        }

        /// <summary>[618차] stab11 자체 실측 — 616차 머슴 커브 레시피(ProbeClips618 동일 상수):
        /// 전 커브 키프레임 |Δv|를 0.05s 빈에 누산 → 버스트 클러스터 → 정점 에너지 최대 버스트의 정점 기준
        /// [정점-0.7, 정점+0.7] 절단 창 산출(클립 경계 클램프).</summary>
        static void SelfMeasure(ref ClipTrim t, string path)
        {
            AnimationClip clip = LoadClipByPath(path);
            if (clip == null) throw new System.InvalidOperationException("자체 실측 클립 로드 실패: " + path);
            float len = clip.length;
            int bins = Mathf.Max(1, Mathf.CeilToInt(len / BinSeconds));
            var energy = new float[bins];
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, binding);
                if (curve == null || curve.keys.Length < 2) continue;
                bool isRot = binding.propertyName.StartsWith("m_LocalRotation") || binding.propertyName.StartsWith("RootQ");
                bool isPos = binding.propertyName.StartsWith("m_LocalPosition") || binding.propertyName.StartsWith("RootT");
                if (!isRot && !isPos) continue;   // 머슴/로컬 변환만 — [616차] 필터 계약
                var keys = curve.keys;
                float prev = keys[0].value;
                for (int k = 1; k < keys.Length; k++)
                {
                    float d = Mathf.Abs(keys[k].value - prev);
                    prev = keys[k].value;
                    int b = Mathf.Clamp((int)(keys[k].time / BinSeconds), 0, bins - 1);
                    energy[b] += d;
                }
            }
            float max = energy.Max();
            if (max <= 0f) throw new System.InvalidOperationException("자체 실측 실패 — 에너지 0: " + path);
            float threshold = max * ThresholdRatio;
            var bursts = new System.Collections.Generic.List<Vector3>();   // (t0, t1, apexT)
            int i0 = -1, last = -1, apexBin = 0;
            for (int i = 0; i < bins; i++)
            {
                if (energy[i] >= threshold)
                {
                    if (i0 >= 0 && (i - last) * BinSeconds > BurstMergeGap) { AddBurst(bursts, i0, last, apexBin, len); i0 = -1; }
                    if (i0 < 0) { i0 = i; apexBin = i; }
                    last = i;
                    if (energy[i] > energy[apexBin]) apexBin = i;
                }
            }
            if (i0 >= 0) AddBurst(bursts, i0, last, apexBin, len);
            if (bursts.Count == 0) throw new System.InvalidOperationException("자체 실측 실패 — 버스트 0건: " + path);
            // 정점 에너지 최대 버스트 선택
            Vector3 best = bursts[0];
            foreach (var b in bursts)
            {
                int bi = Mathf.Clamp((int)((b.z) / BinSeconds), 0, bins - 1);
                int ii = Mathf.Clamp((int)((best.z) / BinSeconds), 0, bins - 1);
                if (energy[bi] > energy[ii]) best = b;
            }
            float apex = Mathf.Clamp(best.z, StageHalfWindow, len - StageHalfWindow);
            t.apex = apex;
            t.t0 = Mathf.Max(0f, apex - StageHalfWindow);
            t.t1 = Mathf.Min(len, apex + StageHalfWindow);
            Debug.Log("[Wire618] 자체 실측: " + Path.GetFileName(path) + " 원본길이=" + len.ToString("F2") + "s 버스트=" + bursts.Count
                + " 선택정점=" + apex.ToString("F2") + "s → 창=[" + t.t0.ToString("F2") + "~" + t.t1.ToString("F2") + "]s (ProbeClips618 레시피)");
        }

        static void AddBurst(System.Collections.Generic.List<Vector3> bursts, int b0, int b1, int apexBin, float len)
        {
            float t0 = b0 * BinSeconds, t1 = Mathf.Min((b1 + 1) * BinSeconds, len);
            if (t1 - t0 < BurstMinDuration) return;
            bursts.Add(new Vector3(t0, t1, (apexBin + 0.5f) * BinSeconds));
        }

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
            return 30f;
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
                    rows.Add(st.state.name + " → " + (st.state.motion != null ? st.state.motion.name : "null"));
            foreach (var child in sm.stateMachines)
                if (child.stateMachine != null) CollectBindings(child.stateMachine, rows);
        }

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
