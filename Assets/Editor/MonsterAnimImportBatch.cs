using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ProjectName.EditorTools
{
    /// <summary>
    /// [VARCO 몬스터 임포트 배치 — batchmode -executeMethod 1회 실행]
    ///  a) Assets/VARCOMonsterAnims_Raw/*.fbx 32종: Generic 설정 + "Take 001" 클립을 파일명 clipkey로 개명 추출
    ///  b) 몬스터별 AnimatorController 14종 생성: Assets/Resources/Animation/Controllers/{Monster}_AC.controller
    ///     상태: Idle(디폴트, walk클립 @speed0) / Walk / Run / (인간형 8종만) Attack
    ///     [클립 애니 1단계 게임배선] 파라미터: Speed(float)·Attack(trigger) 전종 추가.
    ///     트랜지션: Idle↔Walk(Speed 0.05), Walk↔Run(Speed 임계 0.5 양방향),
    ///               Walk·Run→Attack(Attack 트리거), Attack→Walk(클립 끝 exit time 0.95).
    ///               (인간형 8종만 Attack 상태 보유 — 4족 6종은 Speed/Attack 파라미터만 보유)
    ///     멱등: 기존 컨트롤러 자산이 있으면 해당 자산을 로드해 파라미터/트랜지션을 보완(GUID 보존 —
    ///           씬/테스트 참조 끊김 방지). 재실행 시 동일 결과.
    ///  c) identity 리타깃 3종(Baby_Wolf/Electric_Spine_Hedgehog/Molten_Fire_Lizard): FierySalamander
    ///     dog_walk/dog_gallop_left_lead 클립 할당. 바인딩 경로 불일치 시 보정 복제본 생성.
    ///  d) Baby_Boar: deer+horse 4클립 추출 확보, Walk=deer_walk / Run=deer_gallop_left_lead
    ///  e) [bone_N geometric 리타깃 3종] Baby_Manticore(42본)/Swamp_Alligator(22본)/Fantasy_Rabbit(34본):
    ///     사전 생성 매핑표 Assets/VARCOMonsterAnims_Raw/RETARGET_MAP.json(WSL Python — GLB nodes/children
    ///     계층 형태 매칭 + TRS 행렬 합성 전역좌표/정점웨이트 기하 추론)을 JsonUtility로 로드해
    ///     소스 39본 deer/horse 리그 클립의 EditorCurveBinding을 리프본명 치환으로 재바인드한
    ///     복제 클립(MonsterClips/{Monster}_{clipkey}.asset, GUID 보존 갱신)을 만들고
    ///     {Monster}_AC 컨트롤러(Idle/Walk/Run — 4족이라 Attack 상태 없음)를 빌드한다.
    ///     대상 GLB를 Resources/Models/UserProvided/VARCO_{Monster}.glb로 등록(부재 시 복사).
    ///  검증: Baby_Fawn deer_walk bindings vs Baby_Fawn.glb 스켈레톤 경로 샘플 로그
    ///  게임플레이 스크립트는 수정하지 않는다.
    /// </summary>
    public static class MonsterAnimImportBatch
    {
        const string AnimsDir = "Assets/VARCOMonsterAnims_Raw";
        const string ModelsDir = "Assets/VARCOMonsterModels_Raw";
        const string CtrlDir = "Assets/Resources/Animation/Controllers";
        const string CorrectedClipsDir = "Assets/Resources/Animation/MonsterClips";

        class Spec
        {
            public string Monster;      // GLB 이름(확장자 제외)
            public string FbxPrefix;    // FBX 파일명 접두
            public bool Humanoid;
            public string IdleClip;     // Idle/Walk 공용 walk 계열
            public string RunClip;
            public string AttackClip;   // humanoid만
            public List<string> ExtraAssetOnlyClips = new List<string>(); // 클립 자산만 확보
        }

        // 14종 컨트롤러 스펙 (컨트롤러 수: 8 인간형 + Fawn + Boar + Salamander + identity 3종 = 14)
        static readonly Spec[] Specs =
        {
            // ── 인간형 8종 ──
            NewHumanoid("Mossy_Stone_Golem",     "StoneGolem"),
            NewHumanoid("Wooden_Forest_Spirit",  "WoodenForestSpirit"),
            NewHumanoid("Wild_Troll",            "WildTroll"),
            NewHumanoid("Swamp_Ogre",            "SwampOgre"),
            NewHumanoid("Spectral_Banshee",      "SpectralBanshee"),
            NewHumanoid("Armored_Banshee",       "ArmoredBanshee"),
            NewHumanoid("Armored_Minotaur",      "ArmoredMinotaur"),
            NewHumanoid("Shadow_Assassin",       "ShadowAssassin"),
            // ── 4족 native ──
            new Spec { Monster="Baby_Fawn", FbxPrefix="BabyFawn", Humanoid=false,
                IdleClip="deer_walk", RunClip="deer_gallop_left_lead" },
            new Spec { Monster="Baby_Boar", FbxPrefix="BabyBoar", Humanoid=false,
                IdleClip="deer_walk", RunClip="deer_gallop_left_lead",
                ExtraAssetOnlyClips = { "horse_walk", "horse_gallop_left_lead" } },
            new Spec { Monster="Fiery_Baby_Salamander", FbxPrefix="FierySalamander", Humanoid=false,
                IdleClip="dog_walk", RunClip="dog_gallop_left_lead" },
            // ── identity 리타깃 3종 (소스: Fiery_Baby_Salamander) ──
            new Spec { Monster="Baby_Wolf", FbxPrefix="FierySalamander", Humanoid=false,
                IdleClip="dog_walk", RunClip="dog_gallop_left_lead" },
            new Spec { Monster="Electric_Spine_Hedgehog", FbxPrefix="FierySalamander", Humanoid=false,
                IdleClip="dog_walk", RunClip="dog_gallop_left_lead" },
            new Spec { Monster="Molten_Fire_Lizard", FbxPrefix="FierySalamander", Humanoid=false,
                IdleClip="dog_walk", RunClip="dog_gallop_left_lead" },
        };

        static Spec NewHumanoid(string monster, string fbxPrefix) => new Spec
        {
            Monster = monster, FbxPrefix = fbxPrefix, Humanoid = true,
            IdleClip = "walk_looping", RunClip = "jog_looping", AttackClip = "attack100",
        };

        static readonly List<string> Errors = new List<string>();
        static Dictionary<string, Dictionary<string, AnimationClip>> _extracted; // fbxPath -> clipkey -> clip
        static Dictionary<string, HashSet<string>> _modelPaths;                  // monster -> 경로 집합
        static readonly HashSet<string> _log = new HashSet<string>();

        [MenuItem("Tools/Monsters/Run Anim Import Batch")]
        public static void MenuRun() => RunAll();

        public static void RunAll()
        {
            var sw = Time.realtimeSinceStartup;

            Log("INFO", "===== MonsterAnimImportBatch 시작 =====");

            // 0) 신규 에셋(GLB/FBX) 임포트
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);

            // 1) FBX 임포트 설정 + 클립 추출
            _extracted = new Dictionary<string, Dictionary<string, AnimationClip>>();
            var fbxFiles = Directory.GetFiles(AnimsDir, "*.fbx")
                .Select(Path.GetFileName).OrderBy(x => x).ToList();
            Log("INFO", $"FBX 파일 수 = {fbxFiles.Count}");
            foreach (var fname in fbxFiles)
            {
                var fbxPath = AnimsDir + "/" + fname;
                var clipkey = fname.Substring(0, fname.Length - ".fbx".Length);
                var us = clipkey.IndexOf('_');
                if (us <= 0) { AddError($"FBX 파일명 규칙 위반: {fname}"); continue; }
                clipkey = clipkey.Substring(us + 1);

                var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (imp == null) { AddError($"ModelImporter 로드 실패: {fbxPath}"); continue; }

                if (imp.animationType != ModelImporterAnimationType.Generic)
                {
                    imp.animationType = ModelImporterAnimationType.Generic;
                    imp.SaveAndReimport();
                }

                var descs = imp.defaultClipAnimations;
                if (descs == null || descs.Length == 0)
                {
                    AddError($"FBX에 애니메이션 스택 없음: {fbxPath}");
                    continue;
                }
                bool dirty = false;
                foreach (var d in descs)
                {
                    if (d.name != clipkey) { d.name = clipkey; dirty = true; }
                }
                if (dirty) { imp.clipAnimations = descs; imp.SaveAndReimport(); }

                var dict = new Dictionary<string, AnimationClip>();
                foreach (var c in AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>())
                    dict[c.name] = c;
                if (!dict.ContainsKey(clipkey))
                { AddError($"클립 추출 실패: {fbxPath} (기대명 '{clipkey}')"); continue; }

                _extracted[fbxPath] = dict;
                Log("CLIP", $"{fbxPath} -> '{clipkey}' len={dict[clipkey].length:F2}s bindings={AnimationUtility.GetCurveBindings(dict[clipkey]).Length}");
            }

            // 2) GLB 모델 경로 집합 — 23종 전부 로드 검증 + 스펙 14종 확보
            _modelPaths = new Dictionary<string, HashSet<string>>();
            var allGlbs = Directory.GetFiles(ModelsDir, "*.glb").Select(Path.GetFileName)
                .Select(f => f.Substring(0, f.Length - 4)).OrderBy(x => x).ToList();
            Log("INFO", $"GLB 전체 수 = {allGlbs.Count}");
            foreach (var monster in allGlbs)
            {
                var glbPath = ModelsDir + "/" + monster + ".glb";
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
                if (go == null) { AddError($"GLB 프리팹 로드 실패: {glbPath}"); continue; }
                _modelPaths[monster] = CollectPaths(go.transform);
            }
            Log("INFO", $"GLB 로드 완료 = {_modelPaths.Count}/{allGlbs.Count} (컨트롤러 스펙 {Specs.Length}종 포함 여부: {Specs.All(s => _modelPaths.ContainsKey(s.Monster))})");

            // 3) 컨트롤러 14종 생성
            int created = 0;
            foreach (var sp in Specs)
            {
                if (!_modelPaths.ContainsKey(sp.Monster)) { AddError($"모델 경로 없음: {sp.Monster}"); continue; }
                try
                {
                    var ctrlPath = CtrlDir + "/" + sp.Monster + "_AC.controller";
                    if (BuildController(sp, ctrlPath)) created++;
                }
                catch (Exception e)
                {
                    AddError($"컨트롤러 생성 예외 {sp.Monster}: {e}");
                }
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 4) 샘플 바인딩 검증 로그
            SampleBindingCheck("Baby_Fawn", "deer_walk", "BabyFawn");
            SampleBindingCheck("Baby_Wolf", "dog_walk", "FierySalamander"); // identity 리타깃 소스 클립

            // 5) [bone_N geometric 리타깃 3종] 매핑표 기반 클립 재바인드 + 컨트롤러 + Resources 등록
            int boneN = 0;
            try { boneN = RunBoneNRetarget(); }
            catch (Exception e) { AddError($"bone_N 리타깃 예외: {e}"); }

            Log("INFO", $"생성 컨트롤러 = {created}/14 (+bone_N {boneN}/3)");
            Log("INFO", $"===== MonsterAnimImportBatch 종료 (errors={Errors.Count}, elapsed={(Time.realtimeSinceStartup - sw):F1}s) =====");
            foreach (var e in Errors) Debug.LogError("[MonsterAnimImportBatch] " + e);

            if (Errors.Count > 0)
                throw new Exception($"MonsterAnimImportBatch 실패: {Errors.Count}건 — 상세는 로그 참조");
        }

        // ── [클립 애니 1단계 게임배선] 파라미터/트랜지션 상수 ──
        // MonsterClipAnimator.cs와 동일 값을 사용한다(문자열 계약 — 양측 동기 유지).
        internal const string ParamSpeed = "Speed";
        internal const string ParamAttack = "Attack";
        internal const float WalkRunThreshold = 0.5f;   // Walk↔Run 임계(정규화 Speed)
        internal const float IdleWalkThreshold = 0.05f; // Idle↔Walk 임계(정지/이동 진입)

        static bool BuildController(Spec sp, string ctrlPath)
        {
            var walk = ResolveClip(sp.Monster, sp.IdleClip, sp.FbxPrefix);
            var run  = ResolveClip(sp.Monster, sp.RunClip, sp.FbxPrefix);
            AnimationClip attack = null;
            if (sp.Humanoid) attack = ResolveClip(sp.Monster, sp.AttackClip, sp.FbxPrefix);

            if (walk == null || run == null || (sp.Humanoid && attack == null)) return false;

            // 클립 자산만 확보하는 몬스터(Boar horse 세트)
            foreach (var key in sp.ExtraAssetOnlyClips)
            {
                var c = ResolveClip(sp.Monster, key, sp.FbxPrefix);
                if (c == null) return false;
            }

            return BuildControllerWithClips(sp.Monster, walk, run, attack, ctrlPath,
                walkKey: sp.IdleClip, runKey: sp.RunClip, attackKey: sp.Humanoid ? sp.AttackClip : null);
        }

        /// <summary>
        /// 클립이 확보된 상태의 컨트롤러 빌드 본체 — 기존 14종(/e) bone_N 리타깃 3종 공용.
        /// 멱등: 기존 자산 로드 후 파라미터/상태/트랜지션 표준 구성 재보장(GUID 보존).
        /// </summary>
        static bool BuildControllerWithClips(string monster, AnimationClip walk, AnimationClip run, AnimationClip attack,
            string ctrlPath, string walkKey = null, string runKey = null, string attackKey = null)
        {
            walkKey ??= monster + "_walk";
            runKey ??= monster + "_run";
            attackKey ??= monster + "_attack";

            // 멱등: 기존 자산이 있으면 로드해 보완(GUID 보존), 없으면 신규 생성.
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
            bool isNew = ctrl == null;
            if (isNew)
            {
                ctrl = new AnimatorController();
                AssetDatabase.CreateAsset(ctrl, ctrlPath);
                ctrl.AddLayer("Base Layer");
            }
            if (ctrl.layers.Length == 0) ctrl.AddLayer("Base Layer");

            // [실측 수정] 이전 단계 컨트롤러가 텅 비어 있었다(m_StateMachine: {fileID: 0}, 서브에셋 0개) —
            // CreateAsset 시 미등록 상태머신이 탈락한 것. 상태머신/상태/트랜지션을 명시적으로
            // 서브에셋 등록(RegisterGraphObject)해 영속화한다.
            var sm = EnsureStateMachineRegistered(ctrl);
            var idle   = EnsureState(ctrl, sm, "Idle", walk);
            idle.speed = 0f; // 빈 pose 대용: walk @speed0 (신규/기존 모두 재보장 — 멱등)
            var walkSt = EnsureState(ctrl, sm, "Walk", walk);
            var runSt  = EnsureState(ctrl, sm, "Run", run);
            AnimatorState atkSt = null;
            if (attack != null) atkSt = EnsureState(ctrl, sm, "Attack", attack);
            if (sm.defaultState == null) sm.defaultState = idle;

            // 파라미터 — Speed(float): Walk↔Run 전이 임계, Attack(trigger): 공격 진입
            EnsureParameter(ctrl, ParamSpeed, AnimatorControllerParameterType.Float);
            EnsureParameter(ctrl, ParamAttack, AnimatorControllerParameterType.Trigger);

            // 트랜지션 — 기존 것을 전량 제거 후 표준 구성으로 재배치(재실행 멱등)
            RebuildTransitions(ctrl, idle, walkSt, runSt, atkSt);

            EditorUtility.SetDirty(ctrl);

            Log("CTRL", $"{ctrlPath}{(isNew ? " 생성" : " 갱신(멱등)")}" +
                $" states=Idle(walk@0),Walk,Run{(attack != null ? ",Attack" : "")}" +
                $" params=Speed(float),Attack(trigger)" +
                $" transitions=Idle↔Walk({IdleWalkThreshold}),Walk↔Run({WalkRunThreshold})" +
                (attack != null ? ",Walk·Run→Attack(트리거),Attack→Walk(exit 0.95)" : "") +
                $" walk={walkKey}({walk.length:F2}s) run={runKey}({run.length:F2}s)" +
                (attack != null ? $" attack={attackKey}({attack.length:F2}s)" : ""));
            return true;
        }

        /// <summary>레이어 상태머신 확보 + 서브에셋 등록(미등록 상태머신은 CreateAsset/Save 시 탈락 실측).</summary>
        static AnimatorStateMachine EnsureStateMachineRegistered(AnimatorController ctrl)
        {
            var layers = ctrl.layers;
            var sm = layers[0].stateMachine;
            if (sm == null)
            {
                sm = new AnimatorStateMachine
                {
                    name = string.IsNullOrEmpty(layers[0].name) ? "Base Layer" : layers[0].name,
                    hideFlags = HideFlags.HideInHierarchy,
                };
                layers[0].stateMachine = sm;
                ctrl.layers = layers; // 구조체 배열 사본 수정 — 재대입 필요
            }
            RegisterGraphObject(sm, ctrl);
            return sm;
        }

        /// <summary>그래프 오브젝트(상태머신/상태/트랜지션)를 컨트롤러 서브에셋으로 영속화(멱등).</summary>
        static void RegisterGraphObject(UnityEngine.Object obj, AnimatorController ctrl)
        {
            if (obj == null || AssetDatabase.Contains(obj)) return;
            obj.hideFlags = HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(obj, ctrl);
        }

        /// <summary>상태 존재 보장(부재 시 AddState+모션 할당+서브에셋 등록, 기존 상태는 모션 보존).</summary>
        static AnimatorState EnsureState(AnimatorController ctrl, AnimatorStateMachine sm, string name, AnimationClip motion)
        {
            foreach (var child in sm.states)
            {
                if (child.state == null || child.state.name != name) continue;
                if (child.state.motion == null) child.state.motion = motion;
                return child.state;
            }
            var s = sm.AddState(name);
            s.motion = motion;
            RegisterGraphObject(s, ctrl);
            return s;
        }

        static void EnsureParameter(AnimatorController ctrl, string name, AnimatorControllerParameterType type)
        {
            foreach (var p in ctrl.parameters)
                if (p.name == name && p.type == type) return;
            ctrl.AddParameter(name, type);
        }

        /// <summary>
        /// 표준 트랜지션 구성 [클립 애니 1단계]:
        ///  Idle→Walk / Walk→Idle : Speed 임계 0.05(초기/정지 진입 — 없으면 디폴트 Idle에서 영구 탈출 불가)
        ///  Walk↔Run              : Speed 임계 0.5 양방향(hasExitTime=false)
        ///  Walk·Run→Attack       : Attack 트리거(hasExitTime=false, 인간형 8종만)
        ///  Attack→Walk           : 클립 끝 exit time(hasExitTime=true, exitTime=0.95)
        /// </summary>
        static void RebuildTransitions(AnimatorController ctrl, AnimatorState idle, AnimatorState walk, AnimatorState run, AnimatorState attack)
        {
            foreach (var s in new[] { idle, walk, run, attack })
            {
                if (s == null) continue;
                var snapshot = s.transitions; // 프로퍼티 사본 순회 중 RemoveTransition 안전화
                foreach (var t in snapshot)
                {
                    s.RemoveTransition(t);
                    if (AssetDatabase.Contains(t)) UnityEngine.Object.DestroyImmediate(t, true); // 서브에셋 누출 방지
                }
            }

            AddSpeedTransition(ctrl, idle, walk, AnimatorConditionMode.Greater, IdleWalkThreshold);
            AddSpeedTransition(ctrl, walk, idle, AnimatorConditionMode.Less, IdleWalkThreshold);
            AddSpeedTransition(ctrl, walk, run, AnimatorConditionMode.Greater, WalkRunThreshold);
            AddSpeedTransition(ctrl, run, walk, AnimatorConditionMode.Less, WalkRunThreshold);

            if (attack != null)
            {
                AddTriggerTransition(ctrl, walk, attack);
                AddTriggerTransition(ctrl, run, attack);
                var back = attack.AddTransition(walk);
                back.hasExitTime = true;
                back.exitTime = 0.95f;  // 클립 끝 부근 — 공격 동작 완주 후 복귀
                back.duration = 0.15f;
                RegisterGraphObject(back, ctrl);
            }
        }

        static void AddSpeedTransition(AnimatorController ctrl, AnimatorState from, AnimatorState to, AnimatorConditionMode mode, float threshold)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.exitTime = 0f;
            t.duration = 0.25f;
            t.AddCondition(mode, threshold, ParamSpeed);
            RegisterGraphObject(t, ctrl);
        }

        static void AddTriggerTransition(AnimatorController ctrl, AnimatorState from, AnimatorState to)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.exitTime = 0f;
            t.duration = 0.1f;
            t.AddCondition(AnimatorConditionMode.If, 0f, ParamAttack);
            RegisterGraphObject(t, ctrl);
        }

        /// <summary>
        /// (몬스터, clipkey, 소스FBX) → 클립 반환. 바인딩 경로가 대상 GLB 계층과 일치하는지 검사하고
        /// 불일치 시 suffix 재매핑 보정 복제본(MonsterClips/{Monster}_{clipkey}.asset)을 만들어 반환.
        /// </summary>
        static AnimationClip ResolveClip(string monster, string clipkey, string fbxPrefix)
        {
            var fbxPath = AnimsDir + "/" + fbxPrefix + "_" + clipkey + ".fbx";
            if (!_extracted.TryGetValue(fbxPath, out var dict) || !dict.TryGetValue(clipkey, out var clip))
            { AddError($"추출 클립 없음: {monster} <- {fbxPath}"); return null; }
            if (!_modelPaths.TryGetValue(monster, out var modelPaths))
            { AddError($"모델 경로 집합 없음: {monster}"); return null; }

            var bindings = AnimationUtility.GetCurveBindings(clip)
                .Select(b => b.path).Concat(AnimationUtility.GetObjectReferenceCurveBindings(clip).Select(b => b.path))
                .Where(p => p != "").Distinct().ToList();

            var missing = bindings.Where(p => !modelPaths.Contains(p)).ToList();
            if (missing.Count == 0) return clip;

            // suffix 재매핑 시도 (예: FBX "Armature/Root/spine.001" vs GLB "Root/spine.001")
            var map = new Dictionary<string, string>();
            var unmappable = new List<string>();
            foreach (var p in missing)
            {
                string best = null;
                foreach (var mp in modelPaths)
                    if (p.EndsWith(mp, StringComparison.Ordinal) && (best == null || mp.Length > best.Length))
                        best = mp;
                if (best != null) map[p] = best; else unmappable.Add(p);
            }
            if (unmappable.Count > 0)
            {
                AddError($"바인딩 경로 재매핑 불가 {monster}/{clipkey}: unmappable=[{string.Join(", ", unmappable.Take(5))}] modelSample=[{string.Join(", ", modelPaths.Take(5))}]");
                return null;
            }

            var clone = UnityEngine.Object.Instantiate(clip);
            clone.name = monster + "_" + clipkey;
            clone.legacy = false;

            foreach (var b in AnimationUtility.GetCurveBindings(clip))
            {
                var nb = b; nb.path = map.TryGetValue(b.path, out var np) ? np : b.path;
                AnimationUtility.SetEditorCurve(clone, nb, AnimationUtility.GetEditorCurve(clip, b));
            }
            foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(clip))
            {
                var nb = b; nb.path = map.TryGetValue(b.path, out var np) ? np : b.path;
                AnimationUtility.SetObjectReferenceCurve(clone, nb, AnimationUtility.GetObjectReferenceCurve(clip, b));
            }

            if (!AssetDatabase.IsValidFolder(CorrectedClipsDir))
                AssetDatabase.CreateFolder("Assets/Resources/Animation", "MonsterClips");
            var assetPath = CorrectedClipsDir + "/" + clone.name + ".asset";
            AssetDatabase.CreateAsset(clone, assetPath);

            Log("FIX", $"바인딩 경로 보정 복제본: {assetPath} remapped={map.Count} (예: {string.Join(" | ", map.Take(3).Select(kv => kv.Key + " -> " + kv.Value))})");
            return clone;
        }

        static void SampleBindingCheck(string monster, string clipkey, string fbxPrefix)
        {
            var fbxPath = AnimsDir + "/" + fbxPrefix + "_" + clipkey + ".fbx";
            if (!_extracted.TryGetValue(fbxPath, out var dict) || !dict.TryGetValue(clipkey, out var clip)
                || !_modelPaths.TryGetValue(monster, out var modelPaths))
            { AddError($"샘플 검증 대상 부재: {monster} {clipkey}"); return; }

            var bindings = AnimationUtility.GetCurveBindings(clip).Select(b => b.path).Distinct().ToList();
            int ok = 0, empty = 0; var bad = new List<string>();
            foreach (var p in bindings)
            {
                if (p == "") { empty++; continue; }
                if (modelPaths.Contains(p)) ok++; else bad.Add(p);
            }
            Log("VERIFY", $"[{monster}] '{clipkey}' bindings={bindings.Count} (root''={empty}) 모델경로일치={ok} 불일치={bad.Count}" +
                (bad.Count > 0 ? " 불일치경로=[" + string.Join(", ", bad.Take(8)) + "]" : " — 전부 일치"));
            Log("VERIFY", $"[{monster}] 모델 스켈레톤 경로 샘플: {string.Join(", ", modelPaths.Take(10))}");
        }

        // ================================================================
        // [bone_N geometric 리타깃 3종] — RETARGET_MAP.json(WSL Python 산출) 기반 재바인드
        // ================================================================

        internal const string VarcoPrefix = "VARCO_";
        static readonly string RetargetMapPath = AnimsDir + "/RETARGET_MAP.json";

        [Serializable] public class RetargetBinding
        {
            public string source;        // 소스 리프 본명(예: "spine.001")
            public List<string> targets; // 대상 본명 1개 이상(토 지곡 팬 복제 허용)
        }

        [Serializable] public class RetargetTarget
        {
            public string monster;           // 대상 GLB명(확장자 제외)
            public string source_fbx_prefix; // 소스 FBX 접두(예: "BabyBoar")
            public string walk_clip;
            public string run_clip;
            public int bone_count;
            public List<RetargetBinding> bindings;
        }

        [Serializable] public class RetargetMapFile
        {
            public List<RetargetTarget> targets;
        }

        /// <summary>
        /// bone_N 3종 리타깃 배치: Resources GLB 등록 → 리타깃 클립 생성 → {Monster}_AC 컨트롤러.
        /// 반환: 컨트롤러 빌드 성공 수. 매핑 소비 계약 — JsonUtility 필드명은 RETARGET_MAP.json 키와 불변 일치.
        /// </summary>
        static int RunBoneNRetarget()
        {
            if (!File.Exists(RetargetMapPath))
            {
                AddError("RETARGET_MAP.json 부재 — 사전 Python 생성 단계 필요(Assets/VARCOMonsterAnims_Raw/)");
                return 0;
            }
            var map = JsonUtility.FromJson<RetargetMapFile>(File.ReadAllText(RetargetMapPath));
            if (map?.targets == null || map.targets.Count == 0)
            {
                AddError("RETARGET_MAP.json 파싱 실패 또는 targets 비어 있음");
                return 0;
            }
            Log("BONE", $"매핑표 로드: {RetargetMapPath} targets={map.targets.Count}");

            const string resDir = "Assets/Resources/Models/UserProvided";
            if (!AssetDatabase.IsValidFolder(resDir))
            {
                AddError($"Resources 폴더 부재: {resDir}");
                return 0;
            }

            int built = 0;
            foreach (var rt in map.targets)
            {
                try
                {
                    var glbSrc = ModelsDir + "/" + rt.monster + ".glb";
                    var glbDst = resDir + "/" + VarcoPrefix + rt.monster + ".glb";
                    if (AssetDatabase.LoadAssetAtPath<GameObject>(glbSrc) == null)
                    { AddError($"[boneN] GLB 원본 없음: {glbSrc}"); continue; }

                    // Resources 등록 — 멱등(부재 시에만 복사, GUID 보존)
                    if (!File.Exists(glbDst))
                    {
                        if (!AssetDatabase.CopyAsset(glbSrc, glbDst))
                        { AddError($"[boneN] Resources 복사 실패: {glbDst}"); continue; }
                        Log("BONE", $"Resources 등록: {glbDst}");
                    }

                    if (!_modelPaths.TryGetValue(rt.monster, out var modelPaths))
                    { AddError($"[boneN] 모델 경로 집합 없음: {rt.monster}"); continue; }

                    // 리프본명 → 대상 전체 경로(들) 치환표 — 대상 스켈레톤 실측 경로 기반
                    var leafMap = BuildLeafMap(rt, modelPaths, rt.monster);
                    if (leafMap.Count == 0)
                    { AddError($"[boneN] 유효 매핑 0개: {rt.monster}"); continue; }

                    var walk = BuildRetargetClip(rt.monster, rt.walk_clip, rt.source_fbx_prefix, leafMap, modelPaths);
                    var run = BuildRetargetClip(rt.monster, rt.run_clip, rt.source_fbx_prefix, leafMap, modelPaths);
                    if (walk == null || run == null) continue;

                    var ctrlPath = CtrlDir + "/" + rt.monster + "_AC.controller";
                    if (BuildControllerWithClips(rt.monster, walk, run, null, ctrlPath,
                            walkKey: rt.walk_clip, runKey: rt.run_clip)) built++;
                }
                catch (Exception e)
                {
                    AddError($"[boneN] 처리 예외 {rt.monster}: {e}");
                }
            }
            return built;
        }

        /// <summary>매핑표 source(리프본명) → 대상 모델 실측 전체 경로. 대상 본명은 GLB 내 유일(bone_N) — 최장 suffix 일치.</summary>
        static Dictionary<string, List<string>> BuildLeafMap(RetargetTarget rt, HashSet<string> modelPaths, string monster)
        {
            var leafMap = new Dictionary<string, List<string>>();
            int miss = 0;
            foreach (var b in rt.bindings)
            {
                if (b?.targets == null || b.targets.Count == 0 || string.IsNullOrEmpty(b.source)) continue;
                var fulls = new List<string>();
                foreach (var tn in b.targets)
                {
                    var full = FindBonePath(modelPaths, tn);
                    if (full == null) { AddError($"[boneN] 대상 본 경로 미발견: {monster}/{tn} (source={b.source})"); miss++; continue; }
                    fulls.Add(full);
                }
                if (fulls.Count > 0) leafMap[b.source] = fulls;
            }
            Log("BONE", $"[{monster}] leafMap={leafMap.Count} 바인딩(target누락 {miss})");
            return leafMap;
        }

        /// <summary>모델 경로 집합에서 본명의 전체 경로 조회(정확 일치 우선, 이후 /{본명} suffix).</summary>
        static string FindBonePath(HashSet<string> modelPaths, string boneName)
        {
            if (modelPaths.Contains(boneName)) return boneName;
            foreach (var p in modelPaths)
                if (p.EndsWith("/" + boneName, StringComparison.Ordinal)) return p;
            return null;
        }

        /// <summary>
        /// 소스 FBX 클립의 각 EditorCurveBinding을 '리프 본명 치환'으로 재바인드한 복제 클립 생성.
        /// 매핑에 없는 소스 본(예: 대상에 없는 hoof/tail) 바인딩은 제거(탈락 카운트).
        /// 멱등: 기존 .asset이 있으면 해당 자산을 로드해 곡선을 전량 교체(GUID 보존 — 컨트롤러 참조 유지).
        /// </summary>
        static AnimationClip BuildRetargetClip(string monster, string clipkey, string fbxPrefix,
            Dictionary<string, List<string>> leafMap, HashSet<string> modelPaths)
        {
            var fbxPath = AnimsDir + "/" + fbxPrefix + "_" + clipkey + ".fbx";
            if (!_extracted.TryGetValue(fbxPath, out var dict) || !dict.TryGetValue(clipkey, out var src))
            { AddError($"[boneN] 소스 클립 없음: {monster} <- {fbxPath}"); return null; }

            if (!AssetDatabase.IsValidFolder(CorrectedClipsDir))
                AssetDatabase.CreateFolder("Assets/Resources/Animation", "MonsterClips");
            var assetPath = CorrectedClipsDir + "/" + monster + "_" + clipkey + ".asset";

            var clone = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
            if (clone == null)
            {
                clone = new AnimationClip { name = monster + "_" + clipkey };
                AssetDatabase.CreateAsset(clone, assetPath);
            }
            else
            {
                // 재실행 멱등 — 기존 곡선 전량 제거 후 재구성(에셋/GUID 유지)
                foreach (var b in AnimationUtility.GetCurveBindings(clone))
                    AnimationUtility.SetEditorCurve(clone, b, null);
                foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(clone))
                    AnimationUtility.SetObjectReferenceCurve(clone, b, null);
            }
            clone.name = monster + "_" + clipkey;

            int kept = 0, dropped = 0;
            foreach (var b in AnimationUtility.GetCurveBindings(src))
            {
                if (!leafMap.TryGetValue(LeafName(b.path), out var fulls)) { dropped++; continue; }
                foreach (var full in fulls)
                {
                    var nb = b; nb.path = full;
                    AnimationUtility.SetEditorCurve(clone, nb, AnimationUtility.GetEditorCurve(src, b));
                    kept++;
                }
            }
            foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(src))
            {
                if (!leafMap.TryGetValue(LeafName(b.path), out var fulls)) { dropped++; continue; }
                foreach (var full in fulls)
                {
                    var nb = b; nb.path = full;
                    AnimationUtility.SetObjectReferenceCurve(clone, nb, AnimationUtility.GetObjectReferenceCurve(src, b));
                    kept++;
                }
            }

            if (kept == 0)
            {
                AddError($"[boneN] 유효 바인딩 0개 — 클립 폐기: {assetPath}");
                AssetDatabase.DeleteAsset(assetPath);
                return null;
            }

            EditorUtility.SetDirty(clone);
            var paths = AnimationUtility.GetCurveBindings(clone).Select(b => b.path)
                .Concat(AnimationUtility.GetObjectReferenceCurveBindings(clone).Select(b => b.path))
                .Where(p => p != "").Distinct().ToList();
            var unresolved = paths.Where(p => !modelPaths.Contains(p)).ToList();
            Log("BONE", $"{assetPath} kept={kept} dropped={dropped} len={clone.length:F2}s paths={paths.Count} " +
                (unresolved.Count == 0 ? "모델경로 100% 일치" : "불일치=[" + string.Join(", ", unresolved.Take(4)) + "]"));
            if (unresolved.Count > 0)
                AddError($"[boneN] 재바인드 후 모델 경로 불일치 {monster}/{clipkey}: {unresolved.Count}건");
            return clone;
        }

        static string LeafName(string path)
        {
            int i = path.LastIndexOf('/');
            return i < 0 ? path : path.Substring(i + 1);
        }

        static HashSet<string> CollectPaths(Transform t)
        {
            var set = new HashSet<string>();
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                Walk(c.transform, c.name, set);
            }
            return set;
        }

        static void Walk(Transform t, string path, HashSet<string> set)
        {
            set.Add(path);
            for (int i = 0; i < t.childCount; i++)
                Walk(t.GetChild(i), path + "/" + t.GetChild(i).name, set);
        }

        static void Log(string tag, string msg) { Debug.Log($"[MonsterAnimImportBatch][{tag}] {msg}"); }
        static void AddError(string msg) { Errors.Add(msg); }
    }
}
