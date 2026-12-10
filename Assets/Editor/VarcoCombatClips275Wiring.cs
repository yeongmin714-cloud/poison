using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ProjectName.EditorTools
{
    /// <summary>
    /// [275차 Phase B-1/B2] VARCO 전투 클립 18종 착지물 일괄 배치 — SpearThrustClipWiring 선례 준용
    /// (-executeMethod 정적 엔트리 + EditorApplication.Exit(0/1) + AssetDatabase/AnimatorController API만 사용
    ///  — YAML 직접 편집 금지 계약 §11-5 — 멱등 설계).
    ///  ① 18 FBX(Assets/VARCOCombatClips/*.fbx) → ModelImporter.animationType = Human + sourceAvatar =
    ///     Player_Rigged_HeatAvatar(CopyFromOther 방식 — 실패 시 CreateFromThisModel 폴백, 결과 로그 기록)
    ///  ② 막기 4클립(sword_guard03/staff_guard/dual_guard/shield_guard02) loopTime=true
    ///     (clipAnimations 비면 defaultClipAnimations/AnimationUtility 폴백 — 이 Unity 버전은 clipAnimations
    ///      자동 생성이 없는 실측(무번호 84 11-20) → 폴백이 주 경로)
    ///  ③ Player_AC 상태 8종 신설 + 모션 배선(클립 파일명으로 AssetDatabase 로드):
    ///     AttackCombo4=sword_swing17 / AttackCombo5=sword_attack146 / JumpAttack=sword_jump /
    ///     Block=sword_guard03 / DodgeF=forward_roll09 / DodgeB=backward_roll04 /
    ///     DodgeL=left_roll02 / DodgeR=right_roll
    ///  ④ 전이: 각 신규 상태 → Idle ExitTime 폴백 전이만. Block은 bool 파라미터(Idle↔Block 조건 전이).
    ///     Dodge 트리거 4종 파라미터 신설(드라이버 파라미터 유무 게이트용 — TriggerDodge).
    ///  ⑤ 무기별 오버라이드 컨트롤러는 후속 통합점으로 이번 라운드 착지물 아님(로그에 기록만).
    /// </summary>
    public static class VarcoCombatClips275Wiring
    {
        const string ClipsRoot = "Assets/VARCOCombatClips";
        const string CtrlPath = "Assets/Resources/Animation/Controllers/Player_AC.controller";
        const string AvatarFbxPath = "Assets/Resources/Models/UserProvided/fbx/Player_Rigged_Heat.fbx";
        const string AvatarName = "Player_Rigged_HeatAvatar";

        /// <summary>[275차 B1] 막기(loop) 클립 4종 — 파일명 접두 계약(해시 접미사 무관).</summary>
        static readonly string[] GuardClipPrefixes = { "sword_guard03", "staff_guard", "dual_guard", "shield_guard02" };

        /// <summary>[275차 B2] 신규 상태 8종 → 클립 파일명(해시 접미사 무관) 매핑.</summary>
        static readonly (string stateName, string clipFileBase)[] StateClipMap =
        {
            ("AttackCombo4", "sword_swing17"),
            ("AttackCombo5", "sword_attack146"),
            ("JumpAttack",   "sword_jump"),
            ("Block",        "sword_guard03"),
            ("DodgeF",       "forward_roll09"),
            ("DodgeB",       "backward_roll04"),
            ("DodgeL",       "left_roll02"),
            ("DodgeR",       "right_roll"),
        };

        public static void Wire()
        {
            int exitCode = 0;
            try
            {
                RunBatch();
            }
            catch (System.Exception ex)
            {
                Debug.LogError("[275Wire] 배치 실패: " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
                exitCode = 1;
            }
            Debug.Log("[275Wire] BUILDER_EXIT " + exitCode);
            EditorApplication.Exit(exitCode);
        }

        static void RunBatch()
        {
            // ── 1) 히트 아바타 확보 — 리타깃 공유 소스 ──
            Avatar heatAvatar = LoadHeatAvatar();
            if (heatAvatar == null)
            {
                Debug.LogError("[275Wire] 히트 아바타 미발견: " + AvatarFbxPath + " (" + AvatarName + ")");
                throw new System.InvalidOperationException("heat avatar missing");
            }

            // ── 2) 18 FBX 임포트 — Human + sourceAvatar(CopyFromOther → 폴백 CreateFromThisModel) ──
            int humanized = 0, avatarShared = 0, avatarFallback = 0;
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { ClipsRoot });
            var fbxPaths = guids
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p, System.StringComparer.Ordinal)
                .ToArray();
            foreach (string path in fbxPaths)
            {
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null)
                {
                    Debug.LogWarning("[275Wire] 임포터 없음 — 스킵: " + path);
                    continue;
                }
                bool dirty = false;
                if (importer.animationType != ModelImporterAnimationType.Human)
                {
                    importer.animationType = ModelImporterAnimationType.Human;   // [Unity 6] 휴머노이드 멤버명 = Human(SpearThrustClipWiring 선례)
                    dirty = true;
                    humanized++;
                }
                // [275차 수리] sourceAvatar 복사 금지 — Player_Rigged_Heat 아바타 설정을 VARCO 골격에
                // CopyFromOther하면 "Invalid copied Avatar Rig Configuration"(wire275.log 398행 실측)으로
                // 리그 오류 → 클립 추출 0건. 휴머노이드 클립은 소스 FBX의 유효 셀프 아바타만으로
                // 런타임 플레이어 아바타 리타깃이 성립한다(217차 루트). 전회 실패로 오염된 히트 아바타
                // 참조만 제거(멱등).
                if (importer.sourceAvatar == heatAvatar)
                {
                    importer.sourceAvatar = null;
                    dirty = true;
                    avatarFallback++;
                    Debug.LogWarning("[275Wire] 히트 아바타 참조 제거 → 셀프 아바타(Human 전환): " + path);
                }
                if (dirty)
                {
                    importer.SaveAndReimport();
                    AssetDatabase.Refresh();
                }
                Debug.Log("[275Wire] 임포트: " + System.IO.Path.GetFileName(path)
                    + " type=" + importer.animationType
                    + " srcAvatar=" + (importer.sourceAvatar != null ? importer.sourceAvatar.name : "null(self)"));
            }
            Debug.Log($"[275Wire] FBX 실측: 총={fbxPaths.Length} Human신규전환={humanized} avatar공유={avatarShared} avatar폴백={avatarFallback}");

            // ── 3) 막기 4클립 loopTime=true — clipAnimations 경로 우선, 비면 defaultClipAnimations/AnimationUtility 폴백 ──
            int loopSet = 0;
            foreach (string prefix in GuardClipPrefixes)
            {
                string path = FindFbxPath(prefix);
                if (path == null)
                {
                    Debug.LogWarning("[275Wire] 막기 FBX 미발견 — 스킵: " + prefix);
                    continue;
                }
                if (SetGuardLoopTime(path, prefix)) loopSet++;
            }
            Debug.Log("[275Wire] 막기 loopTime 적용 수: " + loopSet + "/4");

            // ── 4) Player_AC 상태 8종 신설 + 모션 배선 + 전이/파라미터 ──
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(CtrlPath);
            if (ctrl == null)
            {
                Debug.LogError("[275Wire] 컨트롤러 없음: " + CtrlPath);
                throw new System.InvalidOperationException("controller missing");
            }
            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            AnimatorState idle = FindStateRecursive(sm, "Idle");
            if (idle == null)
            {
                Debug.LogError("[275Wire] Idle 상태 미발견 — 폴백 전이 앵커 불가");
                throw new System.InvalidOperationException("Idle state missing");
            }

            // 파라미터 — Block bool(Idle↔Block 조건 전이) + Dodge 트리거 4종(드라이버 파라미터 유무 게이트용)
            EnsureParameter(ctrl, "Block", AnimatorControllerParameterType.Bool);
            foreach (string dodge in new[] { "DodgeF", "DodgeB", "DodgeL", "DodgeR" })
                EnsureParameter(ctrl, dodge, AnimatorControllerParameterType.Trigger);

            int bindings = 0, statesCreated = 0, transitionsAdded = 0;
            Vector2 basePos = new Vector2(720f, 80f);
            for (int i = 0; i < StateClipMap.Length; i++)
            {
                var (stateName, clipBase) = StateClipMap[i];
                AnimationClip clip = LoadClipByFileBase(clipBase);
                if (clip == null)
                {
                    Debug.LogError("[275Wire] 클립 로드 실패 — 상태 스킵: " + stateName + " ← " + clipBase);
                    exitPendingError = true;
                    continue;
                }

                AnimatorState state = FindStateRecursive(sm, stateName);
                if (state == null)
                {
                    state = sm.AddState(stateName, basePos + new Vector2((i % 4) * 160f, (i / 4) * 100f));
                    statesCreated++;
                }
                if (state.motion != clip)
                {
                    string oldName = state.motion != null ? state.motion.name : "null";
                    state.motion = clip;
                    EditorUtility.SetDirty(ctrl);
                    Debug.Log($"[275Wire] 모션 배선: {stateName} {oldName} → {clip.name} ({clip.length:F2}s)");
                }
                if (state.motion == clip) bindings++;

                if (stateName == "Block")
                {
                    // Idle↔Block 조건 전이 — bool 파라미터 계약(폴백 ExitTime 전이와 상호 배타 설계)
                    transitionsAdded += EnsureBoolToggleTransition(idle, state, "Block");
                }
                else
                {
                    // 각 신규 상태 → Idle ExitTime 폴백 전이만(진입은 드라이버 Play/트리거 경로 소유)
                    transitionsAdded += EnsureExitTimeFallback(state, idle);
                }
            }
            AssetDatabase.SaveAssets();

            int totalStates = sm.states.Length;
            Debug.Log($"[275Wire] ✅ 상태 수 실측: {totalStates}(베이스 레이어) — 신규 생성={statesCreated}, 클립 바인딩={bindings}/8, 전이 추가={transitionsAdded}, 파라미터={ctrl.parameters.Length}개");
            // [275차 B5-후속] 무기별 오버라이드 컨트롤러 — 이번 라운드 착지물 아님(후속 통합점 로그 기록만).
            Debug.Log("[275Wire] 무기별 오버라이드 컨트롤러(단검/둔기 등)는 후속 통합점 — 이번 라운드 착지물 아님(로그 기록만).");
            if (exitPendingError)
                throw new System.InvalidOperationException("clip binding incomplete");
        }

        static bool exitPendingError;

        static Avatar LoadHeatAvatar()
        {
            return AssetDatabase.LoadAllAssetsAtPath(AvatarFbxPath)
                .OfType<Avatar>()
                .FirstOrDefault(a => a.name == AvatarName)
                ?? AssetDatabase.LoadAllAssetsAtPath(AvatarFbxPath).OfType<Avatar>().FirstOrDefault();
        }

        static string FindFbxPath(string fileBase)
        {
            return AssetDatabase.FindAssets(fileBase, new[] { ClipsRoot })
                .Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p => System.IO.Path.GetFileName(p).StartsWith(fileBase, System.StringComparison.Ordinal)
                                     && p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>막기 클립 loopTime — importer.clipAnimations 우선, 비면 defaultClipAnimations 복제 후 설정,
        /// 그마저 실패 시 AnimationUtility 폴백(로드 클립 직접 설정). 결과 로그 기록.</summary>
        static bool SetGuardLoopTime(string fbxPath, string fileBase)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) return false;

            // 1순위 — importer.clipAnimations(이미 있으면 거기서 loopTime만)
            try
            {
                var descs = importer.clipAnimations;
                if (descs != null && descs.Length > 0)
                {
                    bool changed = false;
                    for (int i = 0; i < descs.Length; i++)
                    {
                        // [275차 수리] VARCO 클립명은 "Take 001" 계열이라 파일 스텝 매칭 불성립 —
                        // 막기 FBX는 클립 1개 가정이므로 보유 클립 전체에 loopTime 적용.
                        if (!descs[i].loopTime) { descs[i].loopTime = true; changed = true; }
                    }
                    if (changed) { importer.clipAnimations = descs; importer.SaveAndReimport(); }
                    Debug.Log("[275Wire] loopTime(clipAnimations 경로): " + fileBase + " changed=" + changed);
                    return true;
                }
                // clipAnimations 비면(이 Unity 버전 실측 — 무번호 84 11-20) defaultClipAnimations 복제 폴백
                // [275차 수리] 클립명 스텝 매칭 폐기(Take 001 계열) — 첫 클립에 loopTime 설정.
                var defaults = importer.defaultClipAnimations;
                var match = defaults.FirstOrDefault();
                if (match != null)
                {
                    match.loopTime = true;
                    importer.clipAnimations = new[] { match };
                    importer.SaveAndReimport();
                    Debug.Log("[275Wire] loopTime(defaultClipAnimations 폴백): " + fileBase);
                    return true;
                }
            }
            catch (System.Exception impEx)
            {
                Debug.LogWarning("[275Wire] importer loopTime 경로 실패 → AnimationUtility 폴백: " + fileBase
                    + " (" + impEx.GetType().Name + ": " + impEx.Message + ")");
            }

            // 2순위 폴백 — AnimationUtility로 로드 클립 직접 설정
            var clip = AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>().FirstOrDefault();
            if (clip == null)
            {
                Debug.LogWarning("[275Wire] loopTime 실패 — 클립 미로드: " + fileBase);
                return false;
            }
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssets();
            Debug.Log("[275Wire] loopTime(AnimationUtility 폴백): " + fileBase);
            return true;
        }

        static AnimationClip LoadClipByFileBase(string fileBase)
        {
            string path = FindFbxPath(fileBase);
            if (path == null) return null;
            return AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"))
                ?? AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault();
        }

        static void EnsureParameter(AnimatorController ctrl, string name, AnimatorControllerParameterType type)
        {
            if (ctrl.parameters.Any(p => p.name == name))
            {
                Debug.Log("[275Wire] 파라미터 존재 — 멱등 스킵: " + name + " (" + type + ")");
                return;
            }
            ctrl.AddParameter(name, type);
            EditorUtility.SetDirty(ctrl);
            Debug.Log("[275Wire] 파라미터 신설: " + name + " (" + type + ")");
        }

        /// <summary>신규 상태 → Idle ExitTime 폴백 전이(멱등 — Idle 행선 전이 보유 시 스킵).</summary>
        static int EnsureExitTimeFallback(AnimatorState from, AnimatorState idle)
        {
            foreach (var t in from.transitions)
                if (t.destinationState == idle)
                {
                    Debug.Log("[275Wire] 폴백 전이 존재 — 멱등 스킵: " + from.name + " → Idle");
                    return 0;
                }
            var tr = from.AddTransition(idle);
            tr.hasExitTime = true;
            tr.exitTime = 1f;
            tr.duration = 0.25f;
            tr.name = "275_FallbackExit_" + from.name;
            EditorUtility.SetDirty(from);
            Debug.Log("[275Wire] 폴백 전이 신설: " + from.name + " → Idle (exitTime=1)");
            return 1;
        }

        /// <summary>Idle↔Block bool 조건 전이(멱등 — 조건 보유 전이 존재 시 스킵). 반환: 추가 수.</summary>
        static int EnsureBoolToggleTransition(AnimatorState idle, AnimatorState block, string boolParam)
        {
            int added = 0;
            // [275차 수리] AnimatorCondition은 파라미터명을 공개 노출하지 않음(CS1061 실측) —
            // 멱등 판정은 본 스크립트가 심는 전이 이름으로 대체("275_Block_On"/"275_Block_Off").
            bool hasEntry = idle.transitions.Any(t => t.destinationState == block
                && t.name == "275_Block_On");
            if (!hasEntry)
            {
                var entry = idle.AddTransition(block);
                entry.hasExitTime = false;
                entry.duration = 0.15f;
                entry.AddCondition(AnimatorConditionMode.If, 0, boolParam);
                entry.name = "275_Block_On";
                EditorUtility.SetDirty(idle);
                added++;
                Debug.Log("[275Wire] 조건 전이 신설: Idle → Block (If " + boolParam + ")");
            }
            bool hasExit = block.transitions.Any(t => t.destinationState == idle
                && t.name == "275_Block_Off");
            if (!hasExit)
            {
                var exit = block.AddTransition(idle);
                exit.hasExitTime = false;
                exit.duration = 0.15f;
                exit.AddCondition(AnimatorConditionMode.IfNot, 0, boolParam);
                exit.name = "275_Block_Off";
                EditorUtility.SetDirty(block);
                added++;
                Debug.Log("[275Wire] 조건 전이 신설: Block → Idle (IfNot " + boolParam + ")");
            }
            return added;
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
