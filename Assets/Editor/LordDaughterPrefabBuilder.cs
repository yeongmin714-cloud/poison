// [274차] 영주딸 VARCO 캐릭터 프리팹/애니 컨트롤러 빌더 — 에디터 전용 신규 파일.
// 지시서(진실 원본): docs/274_VARCO_DAUGHTER_WIRING_SPEC.md §2-1
//
// 소스: Assets/VARCOCharacters/<캐릭터>/ 4캐릭터 × 9 FBX(cheer, laugh_looping, stomp_angry,
//       social_talk100, bow_greeting, walk_looping, standing_idle_1_looping, sit_on_chair_looping, surprise)
// 산출:
//   ① 컨트롤러  Assets/VARCOCharacters/<Name>/<Name>.controller — 기본 상태 Idle(standing_idle_1_looping),
//      트리거 전이 Cheer/Laugh/Angry/Greet/Surprise/Talk/Walk/Sit + 루프형 복귀 트리거 Reset
//      (원샷은 exit-time 후 Idle 복귀). 스테이트 9 + 트리거 파라미터 9(Cheer·Laugh·Angry·Greet·
//      Surprise·Talk·Walk·Sit·Reset).
//   ② 프리팹    Assets/Resources/LordDaughter/<Name>.prefab — 런타임 Resources.Load 계약.
//      FBX 인스턴스 높이를 렌더러 bounds 기준 1.5m로 정규화 + 발 기준 y=0 정렬 + Animator 부착.
//      FBX 파일 자체는 이동 금지(경로 보존).
//   ③ LoopTime  _looping 접미 + social_talk100 = 루프(LoopTime), 나머지 원샷 — ModelImporter
//      clipAnimations 경유 설정(스펙 §2-1.1).
// 멱등 설계 — 재실행 시 컨트롤러/프리팹을 삭제 후 재생성(항상 9 스테이트/9 클립 보장).
// 배치 실행:
//   Unity.exe -batchmode -projectPath C:\Unity\code -executeMethod Poison.Editor.LordDaughterPrefabBuilder.RunFromCommandLine -logFile TestOutput/builder274e.log
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Poison.Editor
{
    public static class LordDaughterPrefabBuilder
    {
        const string SourceRoot = "Assets/VARCOCharacters";
        const string PrefabRoot = "Assets/Resources/LordDaughter";
        const float TargetHeight = 1.5f;   // 스펙 §2-1.3 — 렌더러 bounds 기준 1.5m

        /// <summary>변형 캐릭터 4종 — 런타임 LordDaughterNPC.GetVariantName 풀과 동일 순서(스펙 §2-2).</summary>
        static readonly string[] Characters =
        {
            "ChibiBluePrincess", "GreenGownPrincess", "AnimatedBluePrincess", "ChibiMedievalGirl",
        };

        /// <summary>애니 배선 테이블 — 상태명/진입 트리거("" = Idle 기본 상태)/FBX 파일 스템(스펙 §2-1.2).</summary>
        readonly struct AnimEntry
        {
            public readonly string State;
            public readonly string Trigger;
            public readonly string Fbx;
            public AnimEntry(string state, string trigger, string fbx) { State = state; Trigger = trigger; Fbx = fbx; }
        }

        static readonly AnimEntry[] Entries =
        {
            new AnimEntry("Idle",     "",          "standing_idle_1_looping"),
            new AnimEntry("Cheer",    "Cheer",     "cheer"),
            new AnimEntry("Laugh",    "Laugh",     "laugh_looping"),
            new AnimEntry("Angry",    "Angry",     "stomp_angry"),
            new AnimEntry("Greet",    "Greet",     "bow_greeting"),
            new AnimEntry("Surprise", "Surprise",  "surprise"),
            new AnimEntry("Talk",     "Talk",      "social_talk100"),
            new AnimEntry("Walk",     "Walk",      "walk_looping"),
            new AnimEntry("Sit",      "Sit",       "sit_on_chair_looping"),
        };

        /// <summary>루프형 판정 — _looping 접미 + social_talk100(스펙 §2-1.1 LoopTime 설정 대상). 나머지 원샷.</summary>
        static bool IsLoopClip(string fbxStem)
            => fbxStem.Contains("_looping") || fbxStem == "social_talk100";

        [MenuItem("Tools/LordDaughter/Build Prefabs")]
        public static void BuildAllMenu() => BuildAll();

        /// <summary>배치모드 진입점 — 성공 Exit(0), 게이트 미달 Exit(1), 예외 Exit(2).</summary>
        public static void RunFromCommandLine()
        {
            try
            {
                bool ok = BuildAll();
                EditorApplication.Exit(ok ? 0 : 1);
            }
            catch (Exception e)
            {
                Debug.LogError($"[LordDaughterPrefabBuilder] 예외 — {e}");
                EditorApplication.Exit(2);
            }
        }

        /// <summary>4캐릭터 전수 빌드 — 전 캐릭터 스테이트 9/클립 9 충족 시 true(스펙 §3.2 게이트).</summary>
        public static bool BuildAll()
        {
            AssetDatabase.Refresh();
            EnsureFolder(PrefabRoot);

            bool allOk = true;
            foreach (string name in Characters)
                allOk &= BuildCharacter(name);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[LordDaughterPrefabBuilder] {(allOk ? "✅ 전 캐릭터 빌드 완료" : "❌ 게이트 미달 — 로그 확인")} ({string.Join(", ", Characters)})");
            return allOk;
        }

        static bool BuildCharacter(string name)
        {
            string dir = $"{SourceRoot}/{name}";
            if (!AssetDatabase.IsValidFolder(dir))
            {
                Debug.LogError($"[LordDaughterPrefabBuilder] 캐릭터 폴더 부재: {dir}");
                return false;
            }

            // ① 애니 클립 인출(FBX 서브에셋) + LoopTime 설정(스펙 §2-1.1)
            var clips = new AnimationClip[Entries.Length];
            for (int i = 0; i < Entries.Length; i++)
            {
                string fbxPath = $"{dir}/{Entries[i].Fbx}.fbx";
                if (!File.Exists(fbxPath))
                {
                    Debug.LogError($"[LordDaughterPrefabBuilder] {name}: FBX 부재 — {fbxPath}");
                    return false;
                }
                SetClipLoopTime(fbxPath, IsLoopClip(Entries[i].Fbx));
                clips[i] = AssetDatabase.LoadAllAssetsAtPath(fbxPath)
                    .OfType<AnimationClip>()
                    .FirstOrDefault();   // FBX당 단일 테이크("Take 001") — BowClipWiring 선례 준용
                if (clips[i] == null)
                {
                    Debug.LogError($"[LordDaughterPrefabBuilder] {name}: 애니 클립 인출 실패 — {fbxPath}");
                    return false;
                }
            }

            // ② AnimatorController 생성(에셋 경로 Assets/VARCOCharacters/<Name>/<Name>.controller)
            string ctrlPath = $"{dir}/{name}.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) != null)
                AssetDatabase.DeleteAsset(ctrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("Reset", AnimatorControllerParameterType.Trigger);   // 루프형 → Idle 복귀(스펙 §2-1.2)
            foreach (var e in Entries)
                if (!string.IsNullOrEmpty(e.Trigger))
                    ctrl.AddParameter(e.Trigger, AnimatorControllerParameterType.Trigger);

            var sm = ctrl.layers[0].stateMachine;
            var states = new AnimatorState[Entries.Length];
            int idleIndex = 0;
            for (int i = 0; i < Entries.Length; i++)
            {
                var e = Entries[i];
                var state = sm.AddState(e.State);
                state.motion = clips[i];
                state.writeDefaultValues = true;
                states[i] = state;
                if (string.IsNullOrEmpty(e.Trigger)) idleIndex = i;   // 기본 상태 = Idle
            }
            sm.defaultState = states[idleIndex];

            var idle = states[idleIndex];
            for (int i = 0; i < Entries.Length; i++)
            {
                if (i == idleIndex) continue;
                var e = Entries[i];
                bool isLoop = IsLoopClip(e.Fbx);

                // Idle → <상태> — 트리거 진입(exit-time 없음)
                var tIn = idle.AddTransition(states[i]);
                tIn.hasExitTime = false;
                tIn.duration = 0.1f;
                tIn.AddCondition(AnimatorConditionMode.If, 0f, e.Trigger);

                // <상태> → Idle — 원샷은 exit-time 후 복귀, 루프형은 Reset 트리거 복귀(스펙 §2-1.2)
                var tOut = states[i].AddTransition(idle);
                if (isLoop)
                {
                    tOut.hasExitTime = false;
                    tOut.duration = 0.1f;
                    tOut.AddCondition(AnimatorConditionMode.If, 0f, "Reset");
                }
                else
                {
                    tOut.hasExitTime = true;
                    tOut.exitTime = 1f;
                    tOut.duration = 0f;
                }
            }
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();

            // ③ 프리팹 — 루트 정규화: 렌더러 bounds 기준 높이 1.5m + 발 기준 y=0(스펙 §2-1.3)
            string baseFbxPath = $"{dir}/{Entries[idleIndex].Fbx}.fbx";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(baseFbxPath);
            if (model == null)
            {
                Debug.LogError($"[LordDaughterPrefabBuilder] {name}: 베이스 FBX 로드 실패 — {baseFbxPath}");
                return false;
            }
            var root = UnityEngine.Object.Instantiate(model);
            root.name = name;
            NormalizeRoot(root);

            var animator = root.GetComponent<Animator>();
            if (animator == null) animator = root.AddComponent<Animator>();
            animator.runtimeAnimatorController = ctrl;
            var avatar = AssetDatabase.LoadAllAssetsAtPath(baseFbxPath).OfType<Avatar>().FirstOrDefault();
            if (avatar != null) animator.avatar = avatar;

            // ④ 프리팹 저장 — Assets/Resources/LordDaughter/<Name>.prefab(FBX는 경로 보존, 이동 금지)
            string prefabPath = $"{PrefabRoot}/{name}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null)
                AssetDatabase.DeleteAsset(prefabPath);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);

            // ⑤ 완료 로그 — 프리팹 경로·스테이트 수·클립 수(스펙 §2-1.5)
            int stateCount = sm.states.Length;
            int clipCount = clips.Count(c => c != null);
            bool gate = stateCount == Entries.Length && clipCount == Entries.Length;
            Debug.Log($"[LordDaughterPrefabBuilder] {(gate ? "✅" : "❌")} {name}: prefab={prefabPath} states={stateCount} clips={clipCount}");
            return gate;
        }

        /// <summary>LoopTime 설정 — ModelImporter clipAnimations 경유(루프형 true/원샷 false), 변경 시에만 재임포트.</summary>
        static void SetClipLoopTime(string fbxPath, bool loop)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"[LordDaughterPrefabBuilder] ModelImporter 부재 — {fbxPath}");
                return;
            }
            var clipAnims = importer.clipAnimations;
            if (clipAnims == null || clipAnims.Length == 0)
                clipAnims = importer.defaultClipAnimations;   // 수동 설정 전 기본 테이블
            bool changed = false;
            foreach (var clip in clipAnims)
            {
                if (clip.loopTime != loop) { clip.loopTime = loop; changed = true; }
            }
            if (changed)
            {
                importer.clipAnimations = clipAnims;
                importer.SaveAndReimport();
            }
        }

        /// <summary>루트 정규화 — 전 렌더러 bounds 합산 높이를 1.5m로 스케일 + bounds 최저 y가 0에 오도록 정렬.</summary>
        static void NormalizeRoot(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                Debug.LogWarning($"[LordDaughterPrefabBuilder] {root.name}: 렌더러 부재 — 스케일 정규화 생략");
                return;
            }
            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            float height = bounds.size.y;
            if (height > 0.0001f)
                root.transform.localScale = root.transform.localScale * (TargetHeight / height);

            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            root.transform.position += Vector3.down * bounds.min.y;   // 발 기준 y=0(프리팹 루트에 베이크)
            Debug.Log($"[LordDaughterPrefabBuilder] {root.name}: 정규화 — 원본높이={height:F3}m → {TargetHeight}m, minY보정={-bounds.min.y:F3}m");
        }

        static void EnsureFolder(string assetPath)
        {
            string[] parts = assetPath.Split('/');
            string current = parts[0];   // "Assets"
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
