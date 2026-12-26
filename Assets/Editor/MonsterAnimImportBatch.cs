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
    ///  f) [Phase E 풍성화 — docs/614_PHASE_E_WIRING_DELEGATION.md] RunPhaseE: 신규 44 FBX(사망/피격/포효/브리딩/기상)에서
    ///     Death/Hit/Roar/Idle/SpawnRise 클립을 MonsterClips/*.asset으로 추출(Idle만 loop)하고, 컨트롤러 13종
    ///     (인간형 7 + 4족 3 + identity 공유 3)에 Death/Hit/Roar/SpawnRise 상태·트리거·전이를 추가한다(인간형 7종은
    ///     default state를 SpawnRise로 교체). bone_N 3종은 신규 horse/deer 클립 리타깃을 소프트 재적용한다(불가 시
    ///     제외 보고 — 기존 walk/run 유지). 게임 배선은 MonsterClipAnimator(TriggerHit/TriggerRoar)·
    ///     AnimalAI(피격 훅)·MonsterAggroSystem(포효 훅)이 담당한다.
    ///  g) [623차 신형 리그 전환 — docs/623_GRIFFIN_CROC_VARCO_SPEC.md] RunGriffinCroc623: griffin/alligator 신형
    ///     29본 dog+cat 이중 리그 직베이크 10 FBX를 MonsterClips/*.asset으로 추출(cat_idle_1만 loop)하고
    ///     Brown_Griffin_AC를 신설, Swamp_Alligator_AC는 GUID 보존 갱신(Idle/Walk/Run 모션 교체+Hit/Death 추가)한다.
    ///     4족 계약 — Attack 상태·SpawnRise 교체 없음. GLB 2종을 Resources/Models/UserProvided에 등록한다.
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
                EnsureFbxClipExtracted(fbxPath, clipkey);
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

        /// <summary>
        /// FBX 임포트 설정(Generic) 확정 + "Take 001" 클립을 파일명 clipkey로 리네임해 확보한다(275차 함정 방지).
        /// RunAll(전종)과 RunPhaseE(신규 44종) 공용 — 결과는 _extracted[fbxPath] 캐시(멱등: 이미 추출된 FBX 재처리 안 함).
        /// </summary>
        static Dictionary<string, AnimationClip> EnsureFbxClipExtracted(string fbxPath, string clipkey)
        {
            if (_extracted.TryGetValue(fbxPath, out var cached)) return cached;

            var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (imp == null) { AddError($"ModelImporter 로드 실패: {fbxPath}"); return null; }

            if (imp.animationType != ModelImporterAnimationType.Generic)
            {
                imp.animationType = ModelImporterAnimationType.Generic;
                imp.SaveAndReimport();
            }

            var descs = imp.defaultClipAnimations;
            if (descs == null || descs.Length == 0)
            {
                AddError($"FBX에 애니메이션 스택 없음: {fbxPath}");
                return null;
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
            { AddError($"클립 추출 실패: {fbxPath} (기대명 '{clipkey}')"); return null; }

            _extracted[fbxPath] = dict;
            Log("CLIP", $"{fbxPath} -> '{clipkey}' len={dict[clipkey].length:F2}s bindings={AnimationUtility.GetCurveBindings(dict[clipkey]).Length}");
            return dict;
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

        /// <summary>매핑표 source(리프본명) → 대상 모델 실측 전체 경로. 대상 본명은 GLB 내 유일(bone_N) — 최장 suffix 일치.
        /// softFail=true(Phase E 소프트 재적용)면 대상 본 미발견을 오류가 아닌 스킵 로그로 처리(배치 실패 아님).</summary>
        static Dictionary<string, List<string>> BuildLeafMap(RetargetTarget rt, HashSet<string> modelPaths, string monster, bool softFail = false)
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
                    if (full == null)
                    {
                        if (softFail) Log("PHASEE", $"[boneN-soft] 대상 본 경로 미발견 스킵: {monster}/{tn} (source={b.source})");
                        else AddError($"[boneN] 대상 본 경로 미발견: {monster}/{tn} (source={b.source})");
                        miss++; continue;
                    }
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
        /// softFail=true(Phase E 소프트 재적용)면 실패를 AddError 대신 스킵 로그로 처리하고 null 반환(§0 "제외하고 보고").
        /// </summary>
        static AnimationClip BuildRetargetClip(string monster, string clipkey, string fbxPrefix,
            Dictionary<string, List<string>> leafMap, HashSet<string> modelPaths, bool softFail = false)
        {
            var fbxPath = AnimsDir + "/" + fbxPrefix + "_" + clipkey + ".fbx";
            if (!_extracted.TryGetValue(fbxPath, out var dict) || !dict.TryGetValue(clipkey, out var src))
            {
                if (softFail) { Log("PHASEE", $"[boneN-soft] 소스 클립 없음 스킵: {monster} <- {fbxPath}"); return null; }
                AddError($"[boneN] 소스 클립 없음: {monster} <- {fbxPath}"); return null;
            }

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
                if (softFail) { Log("PHASEE", $"[boneN-soft] 유효 바인딩 0개 — 제외: {assetPath}"); AssetDatabase.DeleteAsset(assetPath); return null; }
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
            {
                if (softFail)
                {
                    Log("PHASEE", $"[boneN-soft] 재바인드 후 모델 경로 불일치 — 제외 {monster}/{clipkey}: {unresolved.Count}건");
                    AssetDatabase.DeleteAsset(assetPath);
                    return null;
                }
                AddError($"[boneN] 재바인드 후 모델 경로 불일치 {monster}/{clipkey}: {unresolved.Count}건");
            }
            return clone;
        }

        static string LeafName(string path)
        {
            int i = path.LastIndexOf('/');
            return i < 0 ? path : path.Substring(i + 1);
        }

        // ================================================================
        // [Phase E 풍성화 — docs/614_PHASE_E_WIRING_DELEGATION.md]
        //   §2 클립 추출(신규 44 FBX → MonsterClips/{FbxPrefix}_{Suffix}.asset, Idle만 loop)
        //   §3 컨트롤러 확장(10종 + identity 공유 3종): Idle 모션 교체 + Death/Hit/Roar/SpawnRise 상태·트리거·전이
        //   §0 bone_N 3종 신규 horse/deer 클립 리타깃 소프트 재적용(불가 시 제외 보고 — 기존 walk/run 유지)
        // ================================================================

        // MonsterClipAnimator.DeathParam/HitParam/RoarParam과 동일 값 유지(문자열 계약 — 양측 동기).
        internal const string ParamDeath = "Death";
        internal const string ParamHit = "Hit";
        internal const string ParamRoar = "Roar";

        class PhaseEClipMap { public string Src; public string AssetSuffix; public bool Loop; }

        class PhaseECtrlSpec
        {
            public string Monster;   // 컨트롤러명({Monster}_AC — 1단계 스펙과 동일 underscore명)
            public string FbxPrefix; // 자체 추출 클립 자산 접두(§2: {M}=FBX 접두와 동일)
            public List<PhaseEClipMap> Clips = new List<PhaseEClipMap>(); // 자체 추출분(공유 종은 빈 목록)
            public string DeathClip;      // 컨트롤러 연결 자산명(확장자 제외, null=해당 확장 생략)
            public string HitClip;
            public string RoarClip;
            public string IdleClip;
            public string SpawnRiseClip;
            public bool DefaultSpawnRise; // default state를 SpawnRise로 교체(§3 — SpawnRise 클립 보유 종만)
            public bool SwapIdle;         // Idle 상태 모션을 {M}_Idle로 교체(§3)
        }

        static PhaseECtrlSpec NewHumanoidPhaseE(string monster, string fbxPrefix) => new PhaseECtrlSpec
        {
            Monster = monster, FbxPrefix = fbxPrefix, SwapIdle = true, DefaultSpawnRise = true,
            Clips =
            {
                new PhaseEClipMap { Src = "monster_death",         AssetSuffix = "Death",     Loop = false },
                new PhaseEClipMap { Src = "hit_body_shake",        AssetSuffix = "Hit",       Loop = false },
                new PhaseEClipMap { Src = "cautious_monster_roar", AssetSuffix = "Roar",      Loop = false },
                new PhaseEClipMap { Src = "breathing_stance",      AssetSuffix = "Idle",      Loop = true  },
                new PhaseEClipMap { Src = "prone_get_up",          AssetSuffix = "SpawnRise", Loop = false },
            },
            DeathClip = fbxPrefix + "_Death", HitClip = fbxPrefix + "_Hit", RoarClip = fbxPrefix + "_Roar",
            IdleClip = fbxPrefix + "_Idle", SpawnRiseClip = fbxPrefix + "_SpawnRise",
        };

        /// <summary>
        /// §2/§3 매핑 단일 소스. 컨트롤러명은 기존 1단계 Specs와 동일 — FBX 접두는 신규 44종 실측명
        /// (주의: 신규 FBX 접두는 1단계와 다르다 — 예) 1단계 StoneGolem_walk_looping vs Phase E MossyStoneGolem_breathing_stance).
        /// identity 3종(Baby_Wolf/Electric_Spine_Hedgehog/Molten_Fire_Lizard)은 §3 "무료" 공유 — Salamander 자산 직결(29/29).
        /// </summary>
        static readonly PhaseECtrlSpec[] PhaseESpecs =
        {
            NewHumanoidPhaseE("Armored_Minotaur",      "ArmoredMinotaur"),
            NewHumanoidPhaseE("Shadow_Assassin",       "ShadowAssassin"),
            NewHumanoidPhaseE("Spectral_Banshee",      "SpectralBanshee"),
            NewHumanoidPhaseE("Wooden_Forest_Spirit",  "WoodenForestSpirit"),
            NewHumanoidPhaseE("Mossy_Stone_Golem",     "MossyStoneGolem"),
            NewHumanoidPhaseE("Wild_Troll",            "WildTroll"),
            NewHumanoidPhaseE("Swamp_Ogre",            "SwampOgre"),
            // ── 4족 3종(§2 매핑 — SpawnRise/Roar 클립 미보유분은 확장 생략) ──
            new PhaseECtrlSpec
            {
                Monster = "Baby_Boar", FbxPrefix = "BabyBoar", SwapIdle = true,
                Clips =
                {
                    new PhaseEClipMap { Src = "horse_death_front",   AssetSuffix = "Death", Loop = false },
                    new PhaseEClipMap { Src = "horse_startled_left", AssetSuffix = "Hit",   Loop = false },
                    new PhaseEClipMap { Src = "horse_idle_1",        AssetSuffix = "Idle",  Loop = true  },
                    new PhaseEClipMap { Src = "horse_rear_up",       AssetSuffix = "Roar",  Loop = false },
                },
                DeathClip = "BabyBoar_Death", HitClip = "BabyBoar_Hit",
                RoarClip = "BabyBoar_Roar", IdleClip = "BabyBoar_Idle",
            },
            new PhaseECtrlSpec
            {
                Monster = "Baby_Fawn", FbxPrefix = "BabyFawn", SwapIdle = true,
                Clips =
                {
                    new PhaseEClipMap { Src = "deer_idle_1",         AssetSuffix = "Idle", Loop = true  },
                    new PhaseEClipMap { Src = "deer_startled_left",  AssetSuffix = "Hit",  Loop = false },
                },
                DeathClip = "BabyBoar_Death", // §3 — 사망은 Boar_Death 공유(39/39 identity)
                HitClip = "BabyFawn_Hit", IdleClip = "BabyFawn_Idle",
            },
            new PhaseECtrlSpec
            {
                Monster = "Fiery_Baby_Salamander", FbxPrefix = "FieryBabySalamander", SwapIdle = true,
                Clips =
                {
                    new PhaseEClipMap { Src = "dog_death_front", AssetSuffix = "Death", Loop = false },
                    new PhaseEClipMap { Src = "dog_hit_front",   AssetSuffix = "Hit",   Loop = false },
                    new PhaseEClipMap { Src = "dog_sit_idle",    AssetSuffix = "Idle",  Loop = true  },
                },
                DeathClip = "FieryBabySalamander_Death", HitClip = "FieryBabySalamander_Hit",
                IdleClip = "FieryBabySalamander_Idle",
            },
            // ── §3 identity 공유 3종(무료) — 자체 추출 없음, Salamander 클립 직결 ──
            NewIdentityPhaseE("Baby_Wolf"),
            NewIdentityPhaseE("Electric_Spine_Hedgehog"),
            NewIdentityPhaseE("Molten_Fire_Lizard"),
        };

        static PhaseECtrlSpec NewIdentityPhaseE(string monster) => new PhaseECtrlSpec
        {
            Monster = monster, FbxPrefix = "FieryBabySalamander", SwapIdle = true,
            Clips = new List<PhaseEClipMap>(),
            DeathClip = "FieryBabySalamander_Death",
            HitClip = "FieryBabySalamander_Hit",
            IdleClip = "FieryBabySalamander_Idle",
        };

        [MenuItem("Tools/Monsters/Run Phase E Enrichment Batch")]
        public static void MenuRunPhaseE() => RunPhaseE();

        /// <summary>
        /// [Phase E 풍성화 배치] §2 클립 44종 추출 → §0 bone_N 신규 클립 리타깃(소프트) → §3 컨트롤러 확장.
        /// 멱등: 기존 자산/컨트롤러를 로드해 보완(GUID 보존), 전이는 동일 목적지+조건 중복 생성 금지. 재실행 동일 결과.
        /// batchmode: -executeMethod ProjectName.EditorTools.MonsterAnimImportBatch.RunPhaseE
        /// </summary>
        public static void RunPhaseE()
        {
            var sw = Time.realtimeSinceStartup;
            Log("INFO", "===== MonsterAnimImportBatch [Phase E] 시작 =====");

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            _extracted = new Dictionary<string, Dictionary<string, AnimationClip>>();
            _modelPaths = new Dictionary<string, HashSet<string>>();

            // 1) 검증용 GLB 모델 경로 로드 — Phase E 소스 10종 + bone_N 3종(identity 3종은 Salamander 자산 공유로 미필요)
            var monsters = PhaseESpecs.Select(s => s.Monster)
                .Concat(new[] { "Baby_Manticore", "Swamp_Alligator", "Fantasy_Rabbit" }).Distinct();
            foreach (var monster in monsters)
            {
                var glbPath = ModelsDir + "/" + monster + ".glb";
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
                if (go == null) { AddError($"GLB 프리팹 로드 실패: {glbPath}"); continue; }
                _modelPaths[monster] = CollectPaths(go.transform);
            }
            Log("INFO", $"GLB 모델 경로 로드 = {_modelPaths.Count}종(Phase E 대상)");

            // 2) §2 클립 추출 — 44 FBX → MonsterClips/{FbxPrefix}_{Suffix}.asset(Idle만 loop=true)
            int extracted = 0;
            foreach (var sp in PhaseESpecs)
                foreach (var cm in sp.Clips)
                    if (ExtractPhaseEClip(sp.FbxPrefix, cm.Src, sp.FbxPrefix + "_" + cm.AssetSuffix, cm.Loop, sp.Monster) != null)
                        extracted++;

            // 3) §0 bone_N 신규 클립 리타깃 재적용 — 소프트 실패(개별 제외+로그, 배치 실패 아님)
            var boneN = RunPhaseEBoneNRetarget();

            // 4) §3 컨트롤러 확장 — 10종 + identity 공유 3종 + bone_N 3종(리타깃 성공분)
            int extended = 0;
            foreach (var sp in PhaseESpecs)
            {
                try { if (ExtendControllerPhaseE(sp)) extended++; }
                catch (Exception e) { AddError($"[PhaseE] 컨트롤러 확장 예외 {sp.Monster}: {e}"); }
            }
            foreach (var kv in boneN)
            {
                try { if (ExtendControllerPhaseE(kv.Value)) extended++; }
                catch (Exception e) { AddError($"[PhaseE] 컨트롤러 확장 예외 {kv.Key}: {e}"); }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Log("INFO", $"[Phase E] 추출 클립={extracted}/{PhaseESpecs.Sum(s => s.Clips.Count)} " +
                $"bone_N 리타깃 종={boneN.Count}/3 컨트롤러 확장={extended}/13");
            Log("INFO", $"===== MonsterAnimImportBatch [Phase E] 종료 (errors={Errors.Count}, elapsed={(Time.realtimeSinceStartup - sw):F1}s) =====");
            foreach (var e in Errors) Debug.LogError("[MonsterAnimImportBatch] " + e);

            if (Errors.Count > 0)
                throw new Exception($"MonsterAnimImportBatch [Phase E] 실패: {Errors.Count}건 — 상세는 로그 참조");
        }

        /// <summary>
        /// §2 클립 추출 1건 — 원본 FBX 클립을 MonsterClips/{assetName}.asset으로 추출한다.
        /// 275차 함정 방지: EnsureFbxClipExtracted로 "Take 001"→의미명 리네임을 먼저 보장.
        /// 276차 계약: ResolveClip으로 대상 GLB 스켈레톤 대응 검증 + suffix 재매핑(불가 시 AddError — 배치 실패).
        /// 멱등: 기존 자산 로드 후 곡선 전량 교체(GUID 보존), 루프 설정 재적용.
        /// </summary>
        static AnimationClip ExtractPhaseEClip(string fbxPrefix, string srcClip, string assetName, bool loop, string validateMonster)
        {
            var fbxPath = AnimsDir + "/" + fbxPrefix + "_" + srcClip + ".fbx";
            var dict = EnsureFbxClipExtracted(fbxPath, srcClip);
            if (dict == null || !dict.TryGetValue(srcClip, out var src))
            { AddError($"[PhaseE] 소스 클립 없음: {fbxPath} ({srcClip})"); return null; }

            // 대상 모델 리그 대응 검증 + 바인딩 경로 보정(기존 파이프라인 계약 재사용)
            var resolved = ResolveClip(validateMonster, srcClip, fbxPrefix);
            if (resolved == null) return null;

            if (!AssetDatabase.IsValidFolder(CorrectedClipsDir))
                AssetDatabase.CreateFolder("Assets/Resources/Animation", "MonsterClips");
            var assetPath = CorrectedClipsDir + "/" + assetName + ".asset";

            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
            if (clip == null)
            {
                clip = new AnimationClip { name = assetName };
                AssetDatabase.CreateAsset(clip, assetPath);
            }
            else
            {
                // 재실행 멱등 — 기존 곡선 전량 제거 후 재구성(에셋/GUID 유지)
                foreach (var b in AnimationUtility.GetCurveBindings(clip))
                    AnimationUtility.SetEditorCurve(clip, b, null);
                foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                    AnimationUtility.SetObjectReferenceCurve(clip, b, null);
            }
            clip.name = assetName;

            foreach (var b in AnimationUtility.GetCurveBindings(src))
                AnimationUtility.SetEditorCurve(clip, b, AnimationUtility.GetEditorCurve(src, b));
            foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(src))
                AnimationUtility.SetObjectReferenceCurve(clip, b, AnimationUtility.GetObjectReferenceCurve(src, b));

            // §2 루프 계약 — Idle만 loop=true, Death/Hit/Roar/SpawnRise는 1회성(loop=false)
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);

            Log("PHASEE", $"{assetPath} src={src.name} loop={loop} len={clip.length:F2}s " +
                $"bindings={AnimationUtility.GetCurveBindings(clip).Length}");
            return clip;
        }

        static AnimationClip LoadPhaseEClipAsset(string assetName) =>
            AssetDatabase.LoadAssetAtPath<AnimationClip>(CorrectedClipsDir + "/" + assetName + ".asset");

        static void ApplyLoopSetting(AnimationClip clip, bool loop)
        {
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            if (settings.loopTime == loop) return;
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
        }

        /// <summary>
        /// [Phase E §0] bone_N 3종 — 신규 horse/deer 클립 리타깃 재적용(276차 파이프라인 재사용).
        /// 소프트 실패 계약: 개별 클립 재적용 불가 시 제외+스킵 로그(배치 실패 아님 — §0 "제외하고 보고").
        /// 반환: monster → 컨트롤러 확장 스펙(리타깃 성공 클립만 연결). Idle 모션 교체/default 교체는 하지 않는다
        /// (bone_N 3종은 기존 1단계 walk/run·Idle 계약 유지 — §0 "기존 walk/run 유지" + 기존 계약 테스트 보호).
        /// </summary>
        static Dictionary<string, PhaseECtrlSpec> RunPhaseEBoneNRetarget()
        {
            var result = new Dictionary<string, PhaseECtrlSpec>();
            if (!File.Exists(RetargetMapPath))
            {
                Log("PHASEE", "[boneN] RETARGET_MAP.json 부재 — 신규 클립 리타깃 제외(기존 walk/run 유지)");
                return result;
            }
            var map = JsonUtility.FromJson<RetargetMapFile>(File.ReadAllText(RetargetMapPath));
            if (map?.targets == null || map.targets.Count == 0)
            {
                Log("PHASEE", "[boneN] 매핑표 파싱 실패/빈 목록 — 신규 클립 리타깃 제외");
                return result;
            }

            // 소스 FBX 추출 보장 — bone_N 신규 클립 소스(horse 신규 4키 + deer 신규 2키)
            foreach (var (prefix, src) in new[]
            {
                ("BabyBoar", "horse_death_front"), ("BabyBoar", "horse_startled_left"),
                ("BabyBoar", "horse_idle_1"), ("BabyBoar", "horse_rear_up"),
                ("BabyFawn", "deer_idle_1"), ("BabyFawn", "deer_startled_left"),
            })
                EnsureFbxClipExtracted(AnimsDir + "/" + prefix + "_" + src + ".fbx", src);

            foreach (var rt in map.targets)
            {
                if (!_modelPaths.TryGetValue(rt.monster, out var modelPaths))
                { Log("PHASEE", $"[boneN] 모델 경로 미로드 — {rt.monster} 제외(기존 walk/run 유지)"); continue; }

                var leafMap = BuildLeafMap(rt, modelPaths, rt.monster, softFail: true);
                if (leafMap.Count == 0)
                { Log("PHASEE", $"[boneN] 유효 매핑 0개 — {rt.monster} 제외(기존 walk/run 유지)"); continue; }

                // 소스 세트: BabyBoar(horse 신규 4키) / BabyFawn(deer 신규 2키) — 각 대상의 매핑표 source_fbx_prefix 기준.
                // [615차] deer 소스에 사망 키 부재(QUADRUPED_ACTION deer_* 사망 없음) → horse 소스(BabyBoar) 차용 —
                // RETARGET_MAP 실측(39본 deer/horse 동일 명명·체인)으로 리바인드 동일 성립.
                var srcPrefix = rt.source_fbx_prefix;
                var wanted = srcPrefix == "BabyBoar"
                    ? new[]
                    {
                        ("BabyBoar", "horse_death_front",   "Death", false),
                        ("BabyBoar", "horse_startled_left", "Hit",   false),
                        ("BabyBoar", "horse_idle_1",        "Idle",  true),
                        ("BabyBoar", "horse_rear_up",       "Roar",  false),
                    }
                    : new[]
                    {
                        ("BabyFawn", "deer_idle_1",        "Idle", true),
                        ("BabyFawn", "deer_startled_left", "Hit",  false),
                        ("BabyBoar", "horse_death_front",  "Death", false), // [615차] 사망 horse 소스 차용
                    };

                var sp = new PhaseECtrlSpec { Monster = rt.monster, FbxPrefix = rt.monster, SwapIdle = false };
                var wired = new List<string>();
                foreach (var (srcPfx, src, suffix, loop) in wanted)
                {
                    var clip = BuildRetargetClip(rt.monster, src, srcPfx, leafMap, modelPaths, softFail: true);
                    if (clip == null)
                    { Log("PHASEE", $"[boneN] 리타깃 제외: {rt.monster}/{src} — 소프트 실패(§0 보고 대상)"); continue; }
                    if (loop) ApplyLoopSetting(clip, true);
                    switch (suffix)
                    {
                        case "Death": sp.DeathClip = clip.name; break;
                        case "Hit": sp.HitClip = clip.name; break;
                        case "Roar": sp.RoarClip = clip.name; break;
                        case "Idle": sp.IdleClip = clip.name; break; // 자산만 확보 — Idle 상태 교체는 하지 않음(상단 주석)
                    }
                    wired.Add($"{suffix}={clip.name}");
                }

                if (wired.Count == 0)
                { Log("PHASEE", $"[boneN] {rt.monster} — 재적용 성공 클립 없음(기존 walk/run 유지)"); continue; }
                Log("PHASEE", $"[boneN] {rt.monster} 리타깃 재적용: {string.Join(", ", wired)}");
                result[rt.monster] = sp;
            }
            return result;
        }

        static AnimatorState FindState(AnimatorStateMachine sm, string name) =>
            sm.states.Select(s => s.state).FirstOrDefault(s => s != null && s.name == name);

        /// <summary>
        /// [Phase E §3] 기존 {Monster}_AC 컨트롤러 확장 — Idle 모션 교체 + Death/Hit/Roar/SpawnRise 상태·트리거·전이 추가.
        /// 기존 Speed/Attack 파라미터와 Idle↔Walk↔Run·Attack 전이 계약 무변경(add-only — 기존 전이 삭제 없음).
        /// 전이 구성(§3):
        ///   Death: Idle/Walk/Run에서 트리거 수신, 출구 전이 없음(최종 상태)
        ///   Hit/Roar: Idle/Walk/Run에서 트리거 수신 → 클립 끝 exit time 0.95로 Idle 복귀
        ///   SpawnRise: default state(스폰 즉시 1회 재생 — 코드 0 계약) → Idle(exit 0.95) 복귀 +
        ///              Speed>0.5→Run / Speed>0.05→Walk / Attack 트리거→Attack 즉시 탈출(스폰 직후 전투 지연 방지)
        /// 멱등: 동일 목적지+조건 전이 중복 생성 금지.
        /// </summary>
        static bool ExtendControllerPhaseE(PhaseECtrlSpec sp)
        {
            var ctrlPath = CtrlDir + "/" + sp.Monster + "_AC.controller";
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
            if (ctrl == null) { AddError($"[PhaseE] 컨트롤러 부재: {ctrlPath}"); return false; }
            if (ctrl.layers.Length == 0) { AddError($"[PhaseE] 레이어 부재: {sp.Monster}"); return false; }
            var sm = EnsureStateMachineRegistered(ctrl);

            var idle = FindState(sm, "Idle");
            var walk = FindState(sm, "Walk");
            var run = FindState(sm, "Run");
            var atk = FindState(sm, "Attack");
            if (idle == null || walk == null || run == null)
            { AddError($"[PhaseE] 표준 상태 부재(Idle/Walk/Run): {sp.Monster}"); return false; }

            var added = new List<string>();

            // §3 Idle 모션 교체 — {M}_Idle 할당. Idle speed=0(빈 pose 대용) 기존 계약 유지.
            if (sp.SwapIdle && !string.IsNullOrEmpty(sp.IdleClip))
            {
                var idleClip = LoadPhaseEClipAsset(sp.IdleClip);
                if (idleClip == null)
                { AddError($"[PhaseE] Idle 클립 자산 부재: {sp.Monster} ← {sp.IdleClip}"); return false; }
                idle.motion = idleClip;
                added.Add($"Idle={sp.IdleClip}");
            }

            if (!string.IsNullOrEmpty(sp.DeathClip))
            {
                var clip = LoadPhaseEClipAsset(sp.DeathClip);
                if (clip == null)
                { AddError($"[PhaseE] Death 클립 자산 부재: {sp.Monster} ← {sp.DeathClip}"); return false; }
                EnsureParameter(ctrl, ParamDeath, AnimatorControllerParameterType.Trigger);
                var st = EnsureState(ctrl, sm, "Death", clip);
                st.motion = clip;
                foreach (var src in new[] { idle, walk, run })
                    AddTransitionIfMissing(ctrl, src, st, triggerParam: ParamDeath);
                added.Add($"Death={sp.DeathClip}(최종 상태)");
            }

            if (!string.IsNullOrEmpty(sp.HitClip))
            {
                var clip = LoadPhaseEClipAsset(sp.HitClip);
                if (clip == null)
                { AddError($"[PhaseE] Hit 클립 자산 부재: {sp.Monster} ← {sp.HitClip}"); return false; }
                EnsureParameter(ctrl, ParamHit, AnimatorControllerParameterType.Trigger);
                var st = EnsureState(ctrl, sm, "Hit", clip);
                st.motion = clip;
                foreach (var src in new[] { idle, walk, run })
                    AddTransitionIfMissing(ctrl, src, st, triggerParam: ParamHit);
                AddTransitionIfMissing(ctrl, st, idle, exitTime: true, exitTimeValue: 0.95f, duration: 0.15f);
                added.Add($"Hit={sp.HitClip}");
            }

            if (!string.IsNullOrEmpty(sp.RoarClip))
            {
                var clip = LoadPhaseEClipAsset(sp.RoarClip);
                if (clip == null)
                { AddError($"[PhaseE] Roar 클립 자산 부재: {sp.Monster} ← {sp.RoarClip}"); return false; }
                EnsureParameter(ctrl, ParamRoar, AnimatorControllerParameterType.Trigger);
                var st = EnsureState(ctrl, sm, "Roar", clip);
                st.motion = clip;
                foreach (var src in new[] { idle, walk, run })
                    AddTransitionIfMissing(ctrl, src, st, triggerParam: ParamRoar);
                AddTransitionIfMissing(ctrl, st, idle, exitTime: true, exitTimeValue: 0.95f, duration: 0.15f);
                added.Add($"Roar={sp.RoarClip}");
            }

            if (!string.IsNullOrEmpty(sp.SpawnRiseClip))
            {
                var clip = LoadPhaseEClipAsset(sp.SpawnRiseClip);
                if (clip == null)
                { AddError($"[PhaseE] SpawnRise 클립 자산 부재: {sp.Monster} ← {sp.SpawnRiseClip}"); return false; }
                var st = EnsureState(ctrl, sm, "SpawnRise", clip);
                st.motion = clip;
                AddTransitionIfMissing(ctrl, st, idle, exitTime: true, exitTimeValue: 0.95f, duration: 0.15f);
                AddTransitionIfMissing(ctrl, st, run, speedParam: ParamSpeed, speedThreshold: WalkRunThreshold);
                AddTransitionIfMissing(ctrl, st, walk, speedParam: ParamSpeed, speedThreshold: IdleWalkThreshold);
                if (atk != null)
                    AddTransitionIfMissing(ctrl, st, atk, triggerParam: ParamAttack);
                if (sp.DefaultSpawnRise) sm.defaultState = st;
                added.Add($"SpawnRise={sp.SpawnRiseClip}(default={sp.DefaultSpawnRise})");
            }

            EditorUtility.SetDirty(ctrl);
            Log("PHASEE", $"[CTRL] {sp.Monster}_AC 확장: {(added.Count > 0 ? string.Join(", ", added) : "변경 없음(멱등)")}");
            return true;
        }

        /// <summary>동일 목적지·조건의 전이 존재 검사(Phase E 재실행 멱등 — 중복 전이 방지).</summary>
        static bool HasEquivalentTransition(AnimatorState from, AnimatorState to, bool hasExitTime,
            string triggerParam, string speedParam, AnimatorConditionMode speedMode, float speedThreshold)
        {
            foreach (var t in from.transitions)
            {
                if (t.destinationState == null || t.destinationState.name != to.name) continue;
                if (t.hasExitTime != hasExitTime) continue;
                if (hasExitTime) { if (t.conditions.Length == 0) return true; continue; }
                int expect = (triggerParam != null ? 1 : 0) + (speedParam != null ? 1 : 0);
                if (t.conditions.Length != expect) continue;
                bool ok = true;
                if (triggerParam != null)
                    ok &= t.conditions.Any(c => c.mode == AnimatorConditionMode.If && c.parameter == triggerParam);
                if (speedParam != null)
                    ok &= t.conditions.Any(c => c.mode == speedMode && c.parameter == speedParam
                        && Mathf.Abs(c.threshold - speedThreshold) < 0.0001f);
                if (ok) return true;
            }
            return false;
        }

        static void AddTransitionIfMissing(AnimatorController ctrl, AnimatorState from, AnimatorState to,
            string triggerParam = null, string speedParam = null,
            AnimatorConditionMode speedMode = AnimatorConditionMode.Greater, float speedThreshold = 0f,
            bool exitTime = false, float exitTimeValue = 0f, float duration = 0.1f)
        {
            if (HasEquivalentTransition(from, to, exitTime, triggerParam, speedParam, speedMode, speedThreshold)) return;
            var t = from.AddTransition(to);
            t.hasExitTime = exitTime;
            t.exitTime = exitTimeValue;
            t.duration = duration;
            if (triggerParam != null) t.AddCondition(AnimatorConditionMode.If, 0f, triggerParam);
            if (speedParam != null) t.AddCondition(speedMode, speedThreshold, speedParam);
            RegisterGraphObject(t, ctrl);
        }

        // ================================================================
        // [623차 — griffin·swamp_croc 신형 VARCO 리그 전환 — docs/623_GRIFFIN_CROC_VARCO_SPEC.md]
        //   신형 29본 dog+cat 이중 리그 직베이크(horse/deer와 달리 dog/cat family 통과 실측) 10 FBX →
        //   MonsterClips/{Monster}_{clipkey}.asset(cat_idle_1만 loop) → Brown_Griffin_AC 신설 /
        //   Swamp_Alligator_AC GUID 보존 갱신(Idle/Walk/Run 모션 교체 + Hit/Death 상태·트리거 추가) →
        //   Resources GLB 등록(Brown_Griffin 신규 복사 / Swamp_Alligator 덮어쓰기 교체 — 구형은 legacy/ 보존됨).
        //   4족 계약: Attack 상태·SpawnRise 교체 없음(RunPhaseE 인간형 분기와 구분 — ExtendControllerPhaseE 4족 경로).
        // ================================================================

        // PhaseESpecs 패턴 복제(PhaseECtrlSpec 재사용) — AssetSuffix=Src 동일, 자산명은 {Monster}_{Src}.
        // cat_walk_*.fbx 2건은 미사용(원본 보존만 — 임포트 제외).
        static readonly PhaseECtrlSpec[] GriffinCroc623Specs =
        {
            new PhaseECtrlSpec
            {
                Monster = "Brown_Griffin", FbxPrefix = "griffin", SwapIdle = true,
                Clips =
                {
                    new PhaseEClipMap { Src = "dog_walk",             AssetSuffix = "dog_walk",             Loop = false },
                    new PhaseEClipMap { Src = "dog_gallop_left_lead", AssetSuffix = "dog_gallop_left_lead", Loop = false },
                    new PhaseEClipMap { Src = "dog_death_front",      AssetSuffix = "dog_death_front",      Loop = false },
                    new PhaseEClipMap { Src = "dog_hit_front",        AssetSuffix = "dog_hit_front",        Loop = false },
                    new PhaseEClipMap { Src = "cat_idle_1",           AssetSuffix = "cat_idle_1",           Loop = true  },
                },
                DeathClip = "Brown_Griffin_dog_death_front", HitClip = "Brown_Griffin_dog_hit_front",
                IdleClip = "Brown_Griffin_cat_idle_1",
            },
            new PhaseECtrlSpec
            {
                Monster = "Swamp_Alligator", FbxPrefix = "alligator", SwapIdle = true,
                Clips =
                {
                    new PhaseEClipMap { Src = "dog_walk",             AssetSuffix = "dog_walk",             Loop = false },
                    new PhaseEClipMap { Src = "dog_gallop_left_lead", AssetSuffix = "dog_gallop_left_lead", Loop = false },
                    new PhaseEClipMap { Src = "dog_death_front",      AssetSuffix = "dog_death_front",      Loop = false },
                    new PhaseEClipMap { Src = "dog_hit_front",        AssetSuffix = "dog_hit_front",        Loop = false },
                    new PhaseEClipMap { Src = "cat_idle_1",           AssetSuffix = "cat_idle_1",           Loop = true  },
                },
                DeathClip = "Swamp_Alligator_dog_death_front", HitClip = "Swamp_Alligator_dog_hit_front",
                IdleClip = "Swamp_Alligator_cat_idle_1",
            },
        };

        [MenuItem("Tools/Monsters/Run Griffin Croc 623 Batch")]
        public static void MenuRunGriffinCroc623() => RunGriffinCroc623();

        /// <summary>
        /// [623차 배치] griffin/swamp_croc 신형 리그 전환 — 클립 추출 → 컨트롤러 신설/갱신 → Resources GLB 등록.
        /// 멱등: 기존 자산/컨트롤러를 로드해 보완(GUID 보존 — Swamp_Alligator_AC는 기존 파일 유지), 재실행 동일 결과.
        /// batchmode: -executeMethod ProjectName.EditorTools.MonsterAnimImportBatch.RunGriffinCroc623
        /// </summary>
        public static void RunGriffinCroc623()
        {
            var sw = Time.realtimeSinceStartup;
            Log("INFO", "===== MonsterAnimImportBatch [GriffinCroc623] 시작 =====");

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            _extracted = new Dictionary<string, Dictionary<string, AnimationClip>>();
            _modelPaths = new Dictionary<string, HashSet<string>>();

            // 1) 검증용 GLB 모델 경로 로드 — 623차 대상 2종(신형 29본 리그)
            foreach (var sp in GriffinCroc623Specs)
            {
                var glbPath = ModelsDir + "/" + sp.Monster + ".glb";
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
                if (go == null) { AddError($"GLB 프리팹 로드 실패: {glbPath}"); continue; }
                _modelPaths[sp.Monster] = CollectPaths(go.transform);
            }
            Log("INFO", $"GLB 모델 경로 로드 = {_modelPaths.Count}/{GriffinCroc623Specs.Length}종(623차 대상)");

            // 2) 클립 추출 — 10 FBX → MonsterClips/{Monster}_{clipkey}.asset(cat_idle_1만 loop=true)
            int extracted = 0;
            foreach (var sp in GriffinCroc623Specs)
                foreach (var cm in sp.Clips)
                    if (ExtractPhaseEClip(sp.FbxPrefix, cm.Src, sp.Monster + "_" + cm.AssetSuffix, cm.Loop, sp.Monster) != null)
                        extracted++;

            // 3) 컨트롤러 — Brown_Griffin_AC 신설 + Swamp_Alligator_AC GUID 보존 갱신
            //    (4족 계약: Attack 상태·SpawnRise 교체 없음 — ExtendControllerPhaseE 4족 경로만 활용)
            int built = 0, extended = 0;

            // 3-a) Brown_Griffin_AC — 신설(BuildControllerWithClips) 후 Hit/Death 상태+트리거 추가
            {
                var sp = GriffinCroc623Specs[0];
                var walk = LoadPhaseEClipAsset(sp.Monster + "_dog_walk");
                var run = LoadPhaseEClipAsset(sp.Monster + "_dog_gallop_left_lead");
                if (walk == null || run == null)
                {
                    AddError($"[623] 컨트롤러용 클립 부재: {sp.Monster} (walk/run 추출 실패)");
                }
                else
                {
                    try
                    {
                        if (BuildControllerWithClips(sp.Monster, walk, run, null,
                                CtrlDir + "/" + sp.Monster + "_AC.controller",
                                walkKey: sp.Monster + "_dog_walk", runKey: sp.Monster + "_dog_gallop_left_lead"))
                        {
                            built++;
                            if (ExtendControllerPhaseE(sp)) extended++; // Hit/Death 상태·트리거 + Idle 교체(4족 경로)
                        }
                    }
                    catch (Exception e) { AddError($"[623] 컨트롤러 예외 {sp.Monster}: {e}"); }
                }
            }

            // 3-b) Swamp_Alligator_AC — 기존 컨트롤러 GUID 보존 로드(22차 멱등 선례) 후
            //      Idle/Walk/Run 모션을 신형 직베이크 클립으로 교체 + Hit/Death 추가.
            //      (기존 deer 소스 리타깃 클립 상태는 교체 — 컨트롤러 파일/서브에셋은 유지, 모션만 재할당)
            {
                var sp = GriffinCroc623Specs[1];
                var walk = LoadPhaseEClipAsset(sp.Monster + "_dog_walk");
                var run = LoadPhaseEClipAsset(sp.Monster + "_dog_gallop_left_lead");
                if (walk == null || run == null)
                {
                    AddError($"[623] 컨트롤러용 클립 부재: {sp.Monster} (walk/run 추출 실패)");
                }
                else
                {
                    try
                    {
                        var ctrlPath = CtrlDir + "/" + sp.Monster + "_AC.controller";
                        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
                        if (ctrl == null)
                        {
                            // 방어: 부재 시 표준 신설 경로(정상 스테이징에선 기존 자산 로드 — GUID 보존)
                            if (BuildControllerWithClips(sp.Monster, walk, run, null, ctrlPath,
                                    walkKey: sp.Monster + "_dog_walk", runKey: sp.Monster + "_dog_gallop_left_lead"))
                            {
                                built++;
                                ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
                            }
                        }
                        if (ctrl == null)
                        {
                            AddError($"[623] 컨트롤러 로드 실패: {ctrlPath}");
                        }
                        else
                        {
                            var sm = EnsureStateMachineRegistered(ctrl);
                            EnsureParameter(ctrl, ParamSpeed, AnimatorControllerParameterType.Float);
                            EnsureParameter(ctrl, ParamAttack, AnimatorControllerParameterType.Trigger);

                            // 기존 deer 소스 상태 교체 — Walk/Run 모션을 신형 클립으로 강제 재할당
                            // (Idle 모션은 ExtendControllerPhaseE §3 SwapIdle이 {M}_cat_idle_1로 교체)
                            var walkSt = EnsureState(ctrl, sm, "Walk", walk); walkSt.motion = walk;
                            var runSt = EnsureState(ctrl, sm, "Run", run); runSt.motion = run;
                            var idleSt = EnsureState(ctrl, sm, "Idle", walk);
                            idleSt.speed = 0f; // 빈 pose 대용 계약 재보장(멱등 — 기존 0 유지)
                            if (sm.defaultState == null) sm.defaultState = idleSt;
                            EditorUtility.SetDirty(ctrl);

                            if (ExtendControllerPhaseE(sp)) extended++; // Idle 교체 + Hit(모션 강제 교체)/Death 추가+트리거
                        }
                    }
                    catch (Exception e) { AddError($"[623] 컨트롤러 예외 {sp.Monster}: {e}"); }
                }
            }

            // 4) GLB 리소스 등록 — Resources/Models/UserProvided(bone_N 선례 resDir 패턴)
            const string resDir = "Assets/Resources/Models/UserProvided";
            if (!AssetDatabase.IsValidFolder(resDir))
            {
                AddError($"Resources 폴더 부재: {resDir}");
            }
            else
            {
                // Brown_Griffin — 신규 등록(부재 시에만 복사, GUID 보존 — bone_N 멱등 선례)
                var griffinSrc = ModelsDir + "/Brown_Griffin.glb";
                var griffinDst = resDir + "/" + VarcoPrefix + "Brown_Griffin.glb";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(griffinSrc) == null)
                {
                    AddError($"[623] GLB 원본 없음: {griffinSrc}");
                }
                else if (!File.Exists(griffinDst))
                {
                    if (!AssetDatabase.CopyAsset(griffinSrc, griffinDst))
                        AddError($"[623] Resources 복사 실패: {griffinDst}");
                    else
                        Log("INFO", $"Resources 등록: {griffinDst}");
                }

                // Swamp_Alligator — 신형 교체(덮어쓰기 복사 — 구형 GLB는 VARCOMonsterModels_Raw/legacy/ 보존됨).
                // File.Copy overwrite + 재임포트로 파일 갱신 — .meta/GUID 보존(기존 참조 끊김 방지).
                var crocSrc = ModelsDir + "/Swamp_Alligator.glb";
                var crocDst = resDir + "/" + VarcoPrefix + "Swamp_Alligator.glb";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(crocSrc) == null)
                {
                    AddError($"[623] GLB 원본 없음: {crocSrc}");
                }
                else
                {
                    File.Copy(crocSrc, crocDst, true);
                    AssetDatabase.ImportAsset(crocDst, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                    Log("INFO", $"Resources 교체 등록(덮어쓰기): {crocDst}");
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Log("INFO", $"[623] 추출 클립={extracted}/{GriffinCroc623Specs.Sum(s => s.Clips.Count)} " +
                $"컨트롤러 신설={built} 확장={extended}/2");
            Log("INFO", $"===== MonsterAnimImportBatch [GriffinCroc623] 종료 (errors={Errors.Count}, elapsed={(Time.realtimeSinceStartup - sw):F1}s) =====");
            foreach (var e in Errors) Debug.LogError("[MonsterAnimImportBatch] " + e);

            if (Errors.Count > 0)
                throw new Exception($"MonsterAnimImportBatch [GriffinCroc623] 실패: {Errors.Count}건 — 상세는 로그 참조");
        }

        // ================================================================
        // [628차 — 잔여 4종 수리: rabbit·manticore 리타깃 재수행 + croc/griffin 재베이크 회수]
        //   docs/628_LIFT_REPAIR_SPEC.md · TestOutput/628_state.md — batchmode:
        //   -executeMethod ProjectName.EditorTools.MonsterAnimImportBatch.Run628
        //
        //   A) 리타깃 2종 재수행 — 615차 e) 패턴 그대로(RETARGET_MAP.json bindings 리프본명 치환 재바인드
        //      복제 클립), 소스만 627 규약 .asset으로 교체:
        //        manticore ← Baby_Boar627_{Idle,Walk,Run,Hit,Roar,Death} → Baby_Manticore628_{...}.asset
        //        rabbit    ← Baby_Fawn627_{Idle,Walk,Run,Hit}             → Fantasy_Rabbit628_{...}.asset
        //                    Death=Baby_Boar627_Death(615차 horse계열 차용 전례와 동일 — 39본 동일 리그)
        //      · [제자리 계약 — 615/217·원장 §4.1] 회전 커브만 기록(position/scale 미기록).
        //        실측 근거: 627 소스의 유일 position 커브는 Root 절대위치(walk y≈0.485~0.492)이고 타겟 bone_0
        //        바인드는 0.288 — 절대 이식 시 +0.2 부양(레거시 +0.128/+0.286 결함과 동일 메커니즘) → 미기록으로
        //        차단. 627 소스는 Root 외 position/scale 커브가 없어 손실 없음(회전 38경로 전량 치환 대상).
        //      · 루프 플래그 = 소스 loopTime 계승, 컨트롤러 레거시 배선 클립과 불일치 시 레거시 우선(리포트 기록).
        //        GetAnimationClipSettings/SetAnimationClipSettings 경로만 사용(isLooping 직접읽기/대입 금지 CS0200).
        //        실측 원장(2026-12-25): 627 소스·레거시 배선 모두 Idle만 loopTime=1, Walk/Run/Hit/Roar/Death=0.
        //      · 치환 실패(kept=0 또는 치환 경로<10본) 시 산출 생략+레거시 보존+보고 — 빈/부분 클립 납입 금지.
        //   B) 628 GLB 내장 클립 추출 6건 — Probe627ExtractClips 범용 패턴(LoadAllAssetsAtPath→Instantiate):
        //        VARCOMonsterModels_Raw/SwampAlligator628/Swamp_Alligator628_{Idle,Walk,Run,Hit,Death}.glb
        //          → MonsterClips/Swamp_Alligator628_{Idle,Walk,Run,Hit,Death}.asset
        //        VARCOMonsterModels_Raw/BrownGriffin628/Brown_Griffin628_Run.glb
        //          → MonsterClips/Brown_Griffin628_Run.asset
        //      · 캐리어 GLB 삭제 금지(검증 후 부모가 삭제). 628 신규 리그 태스크 산출 GLB가 현행 623 리그와
        //        동일 노드 구성(30노드 일치 — WSL GLB 파싱 사전검증)이라 배선 호환. 그래도 추출 클립 경로를
        //        현행 모델 경로와 대조해 불일치 커브가 있으면 배선 스킵+보고(레거시 보존).
        //   C) 컨트롤러 재배선 4종 — GUID 보존 갱신(g) 패턴: 기존 컨트롤러 로드 → 기존 상태 motion만 교체.
        //      전이/파라미터/상태 구조/idle.speed 무변경(RebuildTransitions 미호출 — Death/Hit/Roar 전이 보호).
        //        Baby_Manticore_AC 6슬롯 / Fantasy_Rabbit_AC 5슬롯 / Swamp_Alligator_AC 5슬롯 / Brown_Griffin_AC Run 1슬롯.
        //      수정 전 4종 원본(.controller+.meta)을 TestOutput/backup628/로 복사(백업 실패 시 재배선 전체 스킵).
        //   리포트: TestOutput/retarget628/report.txt(청크 A 도구와 동일 경로 — Run628 산출이 현행).
        // ================================================================

        const string Report628Dir = "TestOutput/retarget628";
        const string Report628Path = "TestOutput/retarget628/report.txt";
        const string Backup628Dir = "TestOutput/backup628";
        // 치환 경로(애니 대상 타겟 본) 최소 수 — 미만이면 그 상태 산출 생략(청크 A '매칭부족-보존' 가드 계승).
        // 기대치: manticore 27경로(28바인딩 중 Root는 회전 커브 부재) / rabbit 29경로(지곡 팬 fan-out 포함).
        const int MinRetargetPaths628 = 10;

        class Retarget628Spec
        {
            public string Monster;   // RETARGET_MAP.json targets.monster / 컨트롤러 {Monster}_AC / GLB {Monster}.glb
            public (string state, string srcAsset)[] States; // state=컨트롤러 상태명=산출 접미, srcAsset=627 소스 자산명
        }

        // 상태→소스 매핑 = 628 원장 §3 + 청크 A 컨트롤러 열거 실측(manticore 6슬롯 / rabbit 5슬롯 — Attack 상태 없음).
        static readonly Retarget628Spec[] Retarget628Specs =
        {
            new Retarget628Spec
            {
                Monster = "Baby_Manticore",
                States = new[]
                {
                    ("Idle",  "Baby_Boar627_Idle"),
                    ("Walk",  "Baby_Boar627_Walk"),
                    ("Run",   "Baby_Boar627_Run"),
                    ("Hit",   "Baby_Boar627_Hit"),
                    ("Roar",  "Baby_Boar627_Roar"),
                    ("Death", "Baby_Boar627_Death"),
                },
            },
            new Retarget628Spec
            {
                Monster = "Fantasy_Rabbit",
                States = new[]
                {
                    ("Idle",  "Baby_Fawn627_Idle"),
                    ("Walk",  "Baby_Fawn627_Walk"),
                    ("Run",   "Baby_Fawn627_Run"),
                    ("Hit",   "Baby_Fawn627_Hit"),
                    ("Death", "Baby_Boar627_Death"), // [615차 전례] fawn 627에 Death 없음 — horse 계열 차용(39본 동일 리그)
                },
            },
        };

        // B) GLB 추출 6건 — (monster, 디렉터, GLB 파일명, 상태접미). 산출 자산명 = GLB 스텐({Model}628_{State}).
        static readonly (string monster, string dir, string glb, string state)[] GlbExtract628 =
        {
            ("Swamp_Alligator", "SwampAlligator628", "Swamp_Alligator628_Idle.glb",  "Idle"),
            ("Swamp_Alligator", "SwampAlligator628", "Swamp_Alligator628_Walk.glb",  "Walk"),
            ("Swamp_Alligator", "SwampAlligator628", "Swamp_Alligator628_Run.glb",   "Run"),
            ("Swamp_Alligator", "SwampAlligator628", "Swamp_Alligator628_Hit.glb",   "Hit"),
            ("Swamp_Alligator", "SwampAlligator628", "Swamp_Alligator628_Death.glb", "Death"),
            ("Brown_Griffin",   "BrownGriffin628",   "Brown_Griffin628_Run.glb",     "Run"),
        };

        // C) 재배선 4종 — (monster, 대상 상태). 클립 공급은 실행부에서 리타깃/추출 산출로 충당.
        static readonly (string monster, string[] states)[] Rewire628 =
        {
            ("Baby_Manticore",  new[] { "Idle", "Walk", "Run", "Hit", "Roar", "Death" }),
            ("Fantasy_Rabbit",  new[] { "Idle", "Walk", "Run", "Hit", "Death" }),
            ("Swamp_Alligator", new[] { "Idle", "Walk", "Run", "Hit", "Death" }),
            ("Brown_Griffin",   new[] { "Run" }), // 나머지 4상태 무변경(623 배선 유지 — 원장 C항)
        };

        [MenuItem("Tools/Monsters/Run 628 Lift Repair Batch")]
        public static void MenuRun628() => Run628();

        /// <summary>
        /// [628차 배치] A 리타깃 2종 → B GLB 추출 6건 → 컨트롤러 백업 → C 재배선 4종 → 리포트.
        /// 멱등: 628 산출 자산은 기존 GUID 보존 갱신(BuildRetargetClip/623 선례), 컨트롤러는 모션만 교체.
        /// 부분 실패 상태는 레거시 보존+리포트 기록(빈/부분 클립 납입 금지) — 구조적 부재만 AddError.
        /// </summary>
        public static void Run628()
        {
            var sw = Time.realtimeSinceStartup;
            Log("INFO", "===== MonsterAnimImportBatch [Run628] 시작 =====");

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            _extracted = new Dictionary<string, Dictionary<string, AnimationClip>>();
            _modelPaths = new Dictionary<string, HashSet<string>>();

            var report = new System.Text.StringBuilder();
            report.AppendLine($"=== MonsterAnimImportBatch Run628 ({DateTime.Now:yyyy-MM-dd HH:mm}) — 리타깃 2종 + GLB 추출 6건 + 컨트롤러 재배선 4종 ===");
            report.AppendLine("[설계] 치환=RETARGET_MAP.json bindings 리프본명 치환(e) 패턴, 소스만 627 .asset 교체 / 회전 커브만 기록(position·scale 미기록=제자리 — 615/217·원장 §4.1).");
            report.AppendLine("[설계] 근거: 627 소스 유일 position 커브=Root 절대위치(실측 y≈0.49) — 타겟 bone_0 바인드(0.288) 절대 이식 시 +0.2 부양(레거시 +0.128 결함과 동일 메커니즘) → 미기록으로 차단.");

            // 1) 모델 경로 로드(RunAll 패턴 — CollectPaths 재사용). 리타깃 타겟 2종 + 추출 검증용 2종.
            foreach (var m in new[] { "Baby_Manticore", "Fantasy_Rabbit", "Swamp_Alligator", "Brown_Griffin" })
            {
                var glbPath = ModelsDir + "/" + m + ".glb";
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
                if (go == null) { AddError($"[628] GLB 프리팹 로드 실패: {glbPath}"); continue; }
                _modelPaths[m] = CollectPaths(go.transform);
            }
            Log("INFO", $"[628] 모델 경로 로드 = {_modelPaths.Count}/4종");

            // 2) A) 리타깃 2종 — 결과: monster → state → 산출 클립
            var retargeted = new Dictionary<string, Dictionary<string, AnimationClip>>();
            try { Run628Retarget(report, retargeted); }
            catch (Exception e)
            {
                AddError($"[628] 리타깃 예외: {e}");
                report.AppendLine("[EXCEPTION] 리타깃: " + e);
            }

            // 3) B) GLB 내장 클립 추출 6건 — 결과: monster → state → 배선 가능 클립
            var extracted628 = new Dictionary<string, Dictionary<string, AnimationClip>>();
            try { Run628GlbExtract(report, extracted628); }
            catch (Exception e)
            {
                AddError($"[628] GLB 추출 예외: {e}");
                report.AppendLine("[EXCEPTION] GLB 추출: " + e);
            }

            // 4) 컨트롤러 백업(수정 전) → C) 재배선 4종. 백업 실패 시 재배선 전체 스킵(롤백 확보 우선).
            bool backupOk = BackupControllers628(report);
            int rewired = 0;
            if (backupOk)
            {
                foreach (var (monster, states) in Rewire628)
                {
                    var clips = new Dictionary<string, AnimationClip>();
                    if (retargeted.TryGetValue(monster, out var r))
                        foreach (var kv in r) clips[kv.Key] = kv.Value;
                    if (extracted628.TryGetValue(monster, out var x))
                        foreach (var kv in x) clips[kv.Key] = kv.Value;
                    try { if (RewireController628(monster, states, clips, report)) rewired++; }
                    catch (Exception e) { AddError($"[628] 컨트롤러 재배선 예외 {monster}: {e}"); }
                }
            }
            else
            {
                report.AppendLine("[CTRL] 백업 실패 — 재배선 전체 스킵(레거시 보존)");
                Log("CTRL628", "백업 실패 — 재배선 스킵");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Directory.CreateDirectory(Report628Dir);
            report.AppendLine(Errors.Count == 0 ? "DONE_RUN628" : $"FAILED_RUN628 (errors={Errors.Count})");
            File.WriteAllText(Report628Path, report.ToString());

            Log("INFO", $"[628] 리타깃 종={retargeted.Count}/2 추출={extracted628.Values.Sum(d => d.Count)}/6 " +
                $"컨트롤러 재배선={rewired}/4 backup={(backupOk ? "OK" : "FAIL")} (errors={Errors.Count}, elapsed={(Time.realtimeSinceStartup - sw):F1}s)");
            Log("INFO", "===== MonsterAnimImportBatch [Run628] 종료 =====");
            foreach (var e in Errors) Debug.LogError("[MonsterAnimImportBatch] " + e);

            if (Errors.Count > 0)
                throw new Exception($"MonsterAnimImportBatch [Run628] 실패: {Errors.Count}건 — 상세는 로그 참조");
        }

        /// <summary>
        /// A) 리타깃 2종 — e) RunBoneNRetarget의 628 변형. 소스가 FBX가 아닌 627 규약 .asset(MonsterClips)이므로
        /// EnsureFbxClipExtracted 대신 LoadPhaseEClipAsset으로 소스를 확보하고, 치환 리베이크는 스테이징 클립에서
        /// 시뮬레이션 후 커밋한다(실패 시 기존 자산/레거시 무손상 — '치환부족-보존').
        /// </summary>
        static void Run628Retarget(System.Text.StringBuilder report, Dictionary<string, Dictionary<string, AnimationClip>> result)
        {
            if (!File.Exists(RetargetMapPath))
            { AddError("[628] RETARGET_MAP.json 부재: " + RetargetMapPath); return; }
            var map = JsonUtility.FromJson<RetargetMapFile>(File.ReadAllText(RetargetMapPath));
            if (map?.targets == null || map.targets.Count == 0)
            { AddError("[628] RETARGET_MAP.json 파싱 실패/빈 목록"); return; }
            Log("BONE628", $"매핑표 로드: {RetargetMapPath} targets={map.targets.Count}");

            if (!AssetDatabase.IsValidFolder(CorrectedClipsDir))
                AssetDatabase.CreateFolder("Assets/Resources/Animation", "MonsterClips");

            foreach (var spec in Retarget628Specs)
            {
                var rt = map.targets.FirstOrDefault(t => t.monster == spec.Monster);
                if (rt == null)
                { AddError($"[628] 매핑표 타겟 부재: {spec.Monster}"); continue; }
                if (!_modelPaths.TryGetValue(spec.Monster, out var modelPaths))
                { AddError($"[628] 타겟 모델 경로 없음: {spec.Monster}"); continue; }

                var leafMap = BuildLeafMap(rt, modelPaths, spec.Monster); // 기존 헬퍼 재사용(하드 모드 — target 누락은 AddError)
                report.AppendLine($"[RETARGET] {spec.Monster} (타겟 {VarcoPrefix}{spec.Monster} bone {rt.bone_count}본, map bindings={rt.bindings.Count}) leafMap={leafMap.Count}");
                if (leafMap.Count == 0)
                { report.AppendLine("  유효 매핑 0 — 전 상태 보존(레거시 유지)"); continue; }

                var perState = new Dictionary<string, AnimationClip>();
                int produced = 0, preserved = 0;
                foreach (var (state, srcAsset) in spec.States)
                {
                    var src = LoadPhaseEClipAsset(srcAsset); // 기존 헬퍼 — MonsterClips/{name}.asset
                    if (src == null)
                    {
                        report.AppendLine($"  [{state}] 소스부재-보존: {srcAsset}.asset 미로드 — 레거시 유지");
                        preserved++;
                        continue;
                    }
                    var legacyLoop = GetLegacyLoop628(spec.Monster, state, out bool loopFallback);
                    var srcLoop = AnimationUtility.GetAnimationClipSettings(src).loopTime;

                    var clip = BuildRetargetClip628(spec.Monster, state, src, leafMap, legacyLoop,
                        out int kept, out int dropped, out int nonRot, out int paths);
                    if (clip == null)
                    {
                        report.AppendLine($"  [{state}] 소스={srcAsset}.asset kept={kept} paths={paths} → 치환부족-보존(산출 없음, 레거시 유지)");
                        preserved++;
                        continue;
                    }
                    perState[state] = clip;
                    produced++;
                    report.AppendLine($"  [{state}] 소스={srcAsset}.asset kept={kept} dropped={dropped} 비회전스킵={nonRot} paths={paths} " +
                        $"loop=src({srcLoop})→legacy({legacyLoop}){(srcLoop != legacyLoop ? " (불일치→레거시 우선)" : "")}" +
                        $"{(loopFallback ? " (레거시 배선 미확인→계약 폴백)" : "")} → {AssetDatabase.GetAssetPath(clip)}");
                }
                report.AppendLine($"  == [{spec.Monster}] 요약: 산출 {produced}/{spec.States.Length} 보존 {preserved} ==");
                if (perState.Count > 0) result[spec.Monster] = perState;
            }
        }

        /// <summary>
        /// e) BuildRetargetClip의 628 변형 — 627 .asset 소스의 EditorCurveBinding을 leafMap으로 리프본명 치환.
        /// [제자리 계약] 회전(m_LocalRotation*) 커브만 기록 — position/scale 등 비회전 커브는 미기록(스킵 카운트).
        /// 실패 시 null(파일 미생성/기존 자산 무손상), 성공 시 GUID 보존 갱신 커밋.
        /// </summary>
        static AnimationClip BuildRetargetClip628(string monster, string state, AnimationClip src,
            Dictionary<string, List<string>> leafMap, bool loopTime,
            out int kept, out int dropped, out int nonRot, out int paths)
        {
            kept = dropped = nonRot = 0;
            paths = 0;
            var assetName = monster + "628_" + state;
            var assetPath = CorrectedClipsDir + "/" + assetName + ".asset";

            // 1) 스테이징 클립에 치환 시뮬레이션(커밋 전 판정 — 실패해도 기존 자산/레거시 무손상)
            var staged = new AnimationClip();
            var usedPaths = new HashSet<string>();
            foreach (var b in AnimationUtility.GetCurveBindings(src))
            {
                if (!b.propertyName.StartsWith("m_LocalRotation", StringComparison.Ordinal))
                { nonRot++; continue; } // 제자리 계약 — Root 절대위치 이식에 의한 부양 재발 차단(상단 실측 근거)
                if (!leafMap.TryGetValue(LeafName(b.path), out var fulls)) { dropped++; continue; }
                foreach (var full in fulls)
                {
                    var nb = b; nb.path = full;
                    AnimationUtility.SetEditorCurve(staged, nb, AnimationUtility.GetEditorCurve(src, b));
                    usedPaths.Add(full);
                    kept++;
                }
            }
            paths = usedPaths.Count;
            if (kept == 0 || paths < MinRetargetPaths628)
            {
                UnityEngine.Object.DestroyImmediate(staged);
                return null;
            }

            return CommitClipAsset628(assetPath, assetName, staged, loopTime);
        }

        /// <summary>
        /// B) 628 GLB 내장 클립 추출 6건 — Probe627ExtractClips 패턴(LoadAllAssetsAtPath→Instantiate→loop 계승).
        /// 루프=컨트롤러 레거시 배선 클립 loopTime 우선(부재 시 계약 폴백: Idle만 true).
        /// 추출 클립 경로를 현행 모델 리그 경로와 대조 — 불일치 커브가 있으면 배선 스킵+보고(레거시 보존).
        /// </summary>
        static void Run628GlbExtract(System.Text.StringBuilder report, Dictionary<string, Dictionary<string, AnimationClip>> result)
        {
            if (!AssetDatabase.IsValidFolder(CorrectedClipsDir))
                AssetDatabase.CreateFolder("Assets/Resources/Animation", "MonsterClips");

            foreach (var (monster, dir, glb, state) in GlbExtract628)
            {
                var glbPath = ModelsDir + "/" + dir + "/" + glb;
                if (!File.Exists(glbPath)) { AddError($"[628] 캐리어 GLB 부재: {glbPath}"); continue; }
                var srcClips = AssetDatabase.LoadAllAssetsAtPath(glbPath).OfType<AnimationClip>().ToList();
                if (srcClips.Count == 0) { AddError($"[628] GLB 내장 클립 0건: {glbPath}"); continue; }
                var src = srcClips[0];

                var assetName = Path.GetFileNameWithoutExtension(glb); // {Model}628_{State}
                var assetPath = CorrectedClipsDir + "/" + assetName + ".asset";
                var staged = UnityEngine.Object.Instantiate(src);
                staged.name = assetName;

                var legacyLoop = GetLegacyLoop628(monster, state, out bool loopFallback);
                var srcLoop = AnimationUtility.GetAnimationClipSettings(staged).loopTime;

                // 경로 호환 검사 — 현행 인게임 모델 리그와 불일치 커브가 있으면 배선 스킵(자산은 진단용으로 남김)
                int mismatch = 0;
                var mismatchSamples = new List<string>();
                bool modelKnown = _modelPaths.TryGetValue(monster, out var modelPaths);
                if (modelKnown)
                {
                    foreach (var b in AnimationUtility.GetCurveBindings(staged))
                    {
                        if (b.path == "" || modelPaths.Contains(b.path)) continue;
                        if (mismatchSamples.Count < 5) mismatchSamples.Add(b.path);
                        mismatch++;
                    }
                }

                var clip = CommitClipAsset628(assetPath, assetName, staged, legacyLoop);
                bool wire = modelKnown && mismatch == 0;
                if (wire)
                {
                    if (!result.TryGetValue(monster, out var perState)) result[monster] = perState = new Dictionary<string, AnimationClip>();
                    perState[state] = clip;
                }
                report.AppendLine($"[EXTRACT] {glb} → {assetName}.asset len={clip.length:F2}s bindings={AnimationUtility.GetCurveBindings(clip).Length} " +
                    $"경로불일치={(modelKnown ? mismatch.ToString() : "모델미로드")} loop=src({srcLoop})→legacy({legacyLoop})" +
                    $"{(srcLoop != legacyLoop ? " (불일치→레거시 우선)" : "")}{(loopFallback ? " (레거시 배선 미확인→계약 폴백)" : "")} " +
                    $"배선={(wire ? "O" : "X(레거시 유지)")}" +
                    (mismatchSamples.Count > 0 ? " 불일치샘플=[" + string.Join(", ", mismatchSamples) + "]" : ""));
                Log("EXTRACT628", $"{assetName}.asset len={clip.length:F2}s bindings={AnimationUtility.GetCurveBindings(clip).Length} mismatch={mismatch} wire={wire}");
            }
        }

        /// <summary>
        /// 커밋 공용 — 스테이징 클립을 assetPath에 반영(기존 자산 GUID 보존 갱신 / 부재 시 신규 생성).
        /// BuildRetargetClip/ExtractPhaseEClip의 기존-자산-갱신 분기를 통합. 루프는 최종 타겟에 적용.
        /// </summary>
        static AnimationClip CommitClipAsset628(string assetPath, string assetName, AnimationClip staged, bool loopTime)
        {
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
            if (existing == null)
            {
                staged.name = assetName;
                ApplyLoopSetting(staged, loopTime); // 기존 헬퍼 재사용
                AssetDatabase.CreateAsset(staged, assetPath);
                return staged;
            }
            // 재실행 멱등 — 기존 곡선 전량 제거 후 스테이징 내용으로 교체(에셋/GUID 유지)
            foreach (var b in AnimationUtility.GetCurveBindings(existing))
                AnimationUtility.SetEditorCurve(existing, b, null);
            foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(existing))
                AnimationUtility.SetObjectReferenceCurve(existing, b, null);
            foreach (var b in AnimationUtility.GetCurveBindings(staged))
                AnimationUtility.SetEditorCurve(existing, b, AnimationUtility.GetEditorCurve(staged, b));
            foreach (var b in AnimationUtility.GetObjectReferenceCurveBindings(staged))
                AnimationUtility.SetObjectReferenceCurve(existing, b, AnimationUtility.GetObjectReferenceCurve(staged, b));
            existing.name = assetName;
            ApplyLoopSetting(existing, loopTime);
            EditorUtility.SetDirty(existing);
            UnityEngine.Object.DestroyImmediate(staged); // 스테이징 폐기
            return existing;
        }

        /// <summary>
        /// 레거시 루프 판정 — 컨트롤러 현재 배선 클립의 AnimationClipSettings.loopTime(627/628 원장 계약).
        /// 배선 미확인(컨트롤러/상태/모션 부재) 시 계약 폴백: Idle만 true(PhaseE 'Idle만 루프' 계약).
        /// </summary>
        static bool GetLegacyLoop628(string monster, string state, out bool fallback)
        {
            fallback = false;
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(CtrlDir + "/" + monster + "_AC.controller");
            AnimatorState st = null;
            if (ctrl != null && ctrl.layers.Length > 0)
            {
                var sm = ctrl.layers[0].stateMachine;
                if (sm != null) st = FindState(sm, state);
            }
            var legacy = st != null ? st.motion as AnimationClip : null;
            if (legacy == null)
            {
                fallback = true;
                return state == "Idle";
            }
            return AnimationUtility.GetAnimationClipSettings(legacy).loopTime; // isLooping 직접읽기 대신 settings 경로
        }

        /// <summary>수정 전 컨트롤러 원본 백업(.controller+.meta) — 실패 시 false(재배선 전체 스킵).</summary>
        static bool BackupControllers628(System.Text.StringBuilder report)
        {
            try
            {
                Directory.CreateDirectory(Backup628Dir);
                int n = 0;
                foreach (var (monster, _) in Rewire628)
                {
                    var srcPath = CtrlDir + "/" + monster + "_AC.controller";
                    if (!File.Exists(srcPath)) { report.AppendLine($"[BACKUP] 원본 부재: {srcPath}"); continue; }
                    File.Copy(srcPath, Backup628Dir + "/" + monster + "_AC.controller", true);
                    var meta = srcPath + ".meta";
                    if (File.Exists(meta)) File.Copy(meta, Backup628Dir + "/" + monster + "_AC.controller.meta", true);
                    n++;
                }
                report.AppendLine($"[BACKUP] TestOutput/backup628/ 컨트롤러 {n}/{Rewire628.Length}종 복사 완료(수정 전 원본 — 롤백 확보)");
                Log("CTRL628", $"백업 완료: {Backup628Dir} ({n}종)");
                return n == Rewire628.Length;
            }
            catch (Exception e)
            {
                AddError($"[628] 백업 실패: {e}");
                return false;
            }
        }

        /// <summary>
        /// C) 컨트롤러 재배선 — g) 623차 GUID 보존 갱신 패턴의 최소판: 기존 컨트롤러 로드 → 기존 상태 motion만 교체.
        /// 전이/파라미터/상태 구조/idle.speed 무변경. 산출 없는 상태는 레거시 보존+보고(부분 재배선 허용).
        /// </summary>
        static bool RewireController628(string monster, string[] states, Dictionary<string, AnimationClip> clips, System.Text.StringBuilder report)
        {
            var ctrlPath = CtrlDir + "/" + monster + "_AC.controller";
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
            if (ctrl == null) { AddError($"[628] 컨트롤러 부재: {ctrlPath}"); report.AppendLine($"[CTRL] {monster}_AC 컨트롤러 부재 — 스킵"); return false; }
            if (ctrl.layers.Length == 0) { AddError($"[628] 레이어 부재: {monster}_AC"); report.AppendLine($"[CTRL] {monster}_AC 레이어 부재 — 스킵"); return false; }
            var sm = EnsureStateMachineRegistered(ctrl); // 기존 g) 패턴 — 등록 상태 재보장(멱등 no-op)

            var wired = new List<string>();
            var skipped = new List<string>();
            foreach (var state in states)
            {
                if (!clips.TryGetValue(state, out var clip) || clip == null)
                { skipped.Add($"{state}(산출없음→레거시유지)"); continue; }
                var st = FindState(sm, state);
                if (st == null)
                { AddError($"[628] 재배선 대상 상태 부재: {monster}_AC/{state}"); skipped.Add($"{state}(상태부재)"); continue; }
                var legacy = st.motion as AnimationClip;
                st.motion = clip; // 모션만 교체 — 전이/파라미터/speed 무변경
                wired.Add($"{state}: {(legacy != null ? legacy.name : "-")} → {clip.name}");
            }
            EditorUtility.SetDirty(ctrl);
            report.AppendLine($"[CTRL] {monster}_AC 재배선 {wired.Count}/{states.Length}슬롯: {(wired.Count > 0 ? string.Join(", ", wired) : "변경 없음")}" +
                (skipped.Count > 0 ? " | 스킵: " + string.Join(", ", skipped) : ""));
            Log("CTRL628", $"[{monster}_AC] 재배선 {wired.Count}/{states.Length} — {string.Join(", ", wired)}");
            return wired.Count > 0;
        }

        // ================================================================
        // [629차] 교차 차용 3종+wolf idle·salamander run root-Y 수리 배치 (스펙: docs/629_QUADRUPED_ROOTLEVEL_FIX_SPEC.md)
        //   -executeMethod ProjectName.EditorTools.MonsterAnimImportBatch.Run629
        //   1) 복제: 소스 Fiery_Baby_Salamander627_* 전커브 복제 → {Model}629_{State}.asset (자기 소유 — 차용 아님).
        //      회전 커브 전량 계승(627 Play 검증 정합), 루프 플래그=소스 계승(Idle=True/나머지=False — 628 실측 원장).
        //      소스 원본 클립은 절대 무변경(공유 자산).
        //   2) 컨트롤러 재배선 4종: Idle/Walk/Run 슬롯 motion만(salamander는 Run만) — 전이/파라미터/idle.speed=0 무변경.
        //   3) root-Y 시프트는 별도 배치 Probe628RootLevelFix.Run629가 담당(628 2단계 구조 계승 — 자가측정 원장).
        //   리포트: TestOutput/retarget629/report.txt · 종료 시 EditorApplication.Exit 필수(Run628 hang 전첨 방지).
        // ================================================================

        const string Report629Path = "TestOutput/retarget629/report.txt";
        const string Backup629Dir = "TestOutput/backup629";

        class Copy629Spec
        {
            public string Monster;                            // 컨트롤러 {Monster}_AC / 산출 클립 {Monster}629_{State}
            public (string state, string srcAsset)[] States;  // srcAsset = MonsterClips 내 627 소스 자산명
        }

        // 상태→소스 매핑 = 629 스펙 §2. wolf는 idle만(+0.310 — walk +0.038/run +0.008은 게이트 내 유지).
        static readonly Copy629Spec[] Copy629Specs =
        {
            new Copy629Spec
            {
                Monster = "Baby_Wolf",
                States = new[] { ("Idle", "Fiery_Baby_Salamander627_Idle") },
            },
            new Copy629Spec
            {
                Monster = "Electric_Spine_Hedgehog",
                States = new[] { ("Idle", "Fiery_Baby_Salamander627_Idle"), ("Walk", "Fiery_Baby_Salamander627_Walk"), ("Run", "Fiery_Baby_Salamander627_Run") },
            },
            new Copy629Spec
            {
                Monster = "Molten_Fire_Lizard",
                States = new[] { ("Idle", "Fiery_Baby_Salamander627_Idle"), ("Walk", "Fiery_Baby_Salamander627_Walk"), ("Run", "Fiery_Baby_Salamander627_Run") },
            },
            new Copy629Spec
            {
                Monster = "Fiery_Baby_Salamander",
                States = new[] { ("Run", "Fiery_Baby_Salamander627_Run") }, // 본인 run 매몰(-0.063)만 — idle/walk는 자기 627 원본 유지
            },
        };

        // 재배선 4종 — (monster, 대상 상태). 클립 공급은 복제 산출로 충당(산출 없는 상태=레거시 유지).
        static readonly (string monster, string[] states)[] Rewire629 =
        {
            ("Baby_Wolf",               new[] { "Idle" }),
            ("Electric_Spine_Hedgehog", new[] { "Idle", "Walk", "Run" }),
            ("Molten_Fire_Lizard",      new[] { "Idle", "Walk", "Run" }),
            ("Fiery_Baby_Salamander",   new[] { "Run" }),
        };

        [MenuItem("Tools/Monsters/Run 629 Borrowed RootY Batch")]
        public static void MenuRun629() => Run629();

        /// <summary>
        /// [629차 배치] 복제 8건 → 컨트롤러 백업 → 재배선 4종 → 리포트 → Exit.
        /// 멱등: CommitClipAsset628 재사용(기존 GUID 유지 교체), 컨트롤러는 motion만 교체(RewireController628 재사용).
        /// </summary>
        public static void Run629()
        {
            var sw = Time.realtimeSinceStartup;
            Log("INFO", "===== MonsterAnimImportBatch [Run629] 시작 =====");

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);

            var report = new System.Text.StringBuilder();
            report.AppendLine($"=== MonsterAnimImportBatch Run629 ({DateTime.Now:yyyy-MM-dd HH:mm}) — 복제 8건 + 컨트롤러 재배선 4종 ===");
            report.AppendLine("[설계] 소스=Fiery_Baby_Salamander627_* 전커브 복제(회전 정합 — 627 Play 검증), root-Y만 Probe628RootLevelFix.Run629가 자가측정 시프트. 소스 원본 무변경.");

            var produced = new Dictionary<string, Dictionary<string, AnimationClip>>(); // monster → state → clip
            int copied = 0;
            foreach (var spec in Copy629Specs)
            {
                var byState = new Dictionary<string, AnimationClip>();
                foreach (var (state, srcAsset) in spec.States)
                {
                    try
                    {
                        var srcPath = CorrectedClipsDir + "/" + srcAsset + ".asset";
                        var src = AssetDatabase.LoadAssetAtPath<AnimationClip>(srcPath);
                        if (src == null)
                        {
                            AddError($"[629] 소스 클립 미로드: {srcPath}");
                            report.AppendLine($"[COPY] {spec.Monster}/{state} 소스 미로드 — 스킵");
                            continue;
                        }
                        var assetName = spec.Monster + "629_" + state;
                        var assetPath = CorrectedClipsDir + "/" + assetName + ".asset";
                        bool loopTime = AnimationUtility.GetAnimationClipSettings(src).loopTime; // 소스 계승(628 원장: Idle만 True)
                        var staged = UnityEngine.Object.Instantiate(src);
                        var clip = CommitClipAsset628(assetPath, assetName, staged, loopTime);
                        byState[state] = clip;
                        copied++;
                        report.AppendLine($"[COPY] {assetName} ← {srcAsset} loop={loopTime} (len={clip.length:F2}s)");
                    }
                    catch (Exception e)
                    {
                        AddError($"[629] 복제 실패 {spec.Monster}/{state}: {e}");
                        report.AppendLine($"[COPY-EXCEPTION] {spec.Monster}/{state}: {e}");
                    }
                }
                produced[spec.Monster] = byState;
            }

            // 컨트롤러 백업 → 재배선(628 패턴 재사용)
            bool backupOk = BackupControllers629(report);
            int rewired = 0;
            if (backupOk)
            {
                foreach (var (monster, states) in Rewire629)
                {
                    if (!produced.TryGetValue(monster, out var clips) || clips.Count == 0) continue;
                    try { if (RewireController628(monster, states, clips, report)) rewired++; }
                    catch (Exception e) { AddError($"[629] 재배선 실패 {monster}: {e}"); report.AppendLine($"[CTRL-EXCEPTION] {monster}: {e}"); }
                }
            }
            else
            {
                report.AppendLine("[CTRL] 백업 실패 — 재배선 전체 스킵(레거시 보존)");
                Log("CTRL629", "백업 실패 — 재배선 스킵");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Directory.CreateDirectory("TestOutput/retarget629");
            report.AppendLine(Errors.Count == 0 ? "DONE_RUN629" : $"FAILED_RUN629 (errors={Errors.Count})");
            File.WriteAllText(Report629Path, report.ToString());

            Log("INFO", $"[629] 복제={copied}/8 재배선={rewired}/4 backup={(backupOk ? "OK" : "FAIL")} (errors={Errors.Count}, elapsed={(Time.realtimeSinceStartup - sw):F1}s)");
            Log("INFO", "===== MonsterAnimImportBatch [Run629] 종료 =====");
            foreach (var e in Errors) Debug.LogError("[MonsterAnimImportBatch] " + e);

            EditorApplication.Exit(Errors.Count == 0 ? 0 : 1); // [628차 hang 전첨 방지] 반드시 명시 종료
        }

        /// <summary>수정 전 컨트롤러 원본 백업(.controller+.meta) — 628 패턴의 629판. 실패 시 false(재배선 전체 스킵).</summary>
        static bool BackupControllers629(System.Text.StringBuilder report)
        {
            try
            {
                Directory.CreateDirectory(Backup629Dir);
                int n = 0;
                foreach (var (monster, _) in Rewire629)
                {
                    var srcPath = CtrlDir + "/" + monster + "_AC.controller";
                    if (!File.Exists(srcPath)) { report.AppendLine($"[BACKUP] 원본 부재: {srcPath}"); continue; }
                    File.Copy(srcPath, Backup629Dir + "/" + monster + "_AC.controller", true);
                    var meta = srcPath + ".meta";
                    if (File.Exists(meta)) File.Copy(meta, Backup629Dir + "/" + monster + "_AC.controller.meta", true);
                    n++;
                }
                report.AppendLine($"[BACKUP] TestOutput/backup629/ 컨트롤러 {n}/{Rewire629.Length}종 복사 완료(수정 전 원본 — 롤백 확보)");
                Log("CTRL629", $"백업 완료: {Backup629Dir} ({n}종)");
                return n == Rewire629.Length;
            }
            catch (Exception e)
            {
                AddError($"[629] 백업 실패: {e}");
                return false;
            }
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
