// U9-W2 (2026-09-19): 콘솔 경고 소음 정리 — Phase 46 애니메이션 마이그레이션 잔여 경고 억제(실수리는 ROADMAP_NEURAL_ANIMATION). 신규 경고는 억제되지 않는다.
// [2026-09-22 뉴럴 애니 제거] NeuralAnimationController/HybridAnimationController/ProgressiveRolloutManager
//   전면 퇴역 — ONNX 정책 모델이 미배치 상태로 부착만 하고 출력이 0인 경로(스폰 렉+경고 소음의 뿌리)였다.
//   애니 경로는 이제 단일 계약: 4족=QuadrupedProcedural(Locomotion+Animation) / 2족=ProceduralAnimationController
//   / 특수형=SpecialCreatureAnimator / 휴머노이드(병사·NPC·플레이어)=HumanoidClipDriver+*_AC 클립.
#pragma warning disable 618
using UnityEngine;
using UnityEditor;
using ProjectName.Systems.Animation.Procedural;
using ProjectName.Systems.Animation.Procedural.Locomotion.Quadruped;
using ProjectName.Systems.Animation.Procedural.Bones;

namespace ProjectName.Systems.Animation
{
    /// <summary>
    /// GLB 모델 타입(2족/4족/비인간형) 감지 → 적절한 애니메이션 컨트롤러 자동 부착
    /// Player, Monster, Guard, NPC 등 모든 캐릭터에 부착되어야 함
    /// </summary>
    [RequireComponent(typeof(Animator))]
    [RequireComponent(typeof(ProceduralBoneMap))]
    public class ModelAnimatorAssigner : MonoBehaviour
    {
        [Header("Auto-Detection")]
        [SerializeField] bool _autoDetectOnAwake = true;
        [SerializeField] bool _forceBiped = false;
        [SerializeField] bool _forceQuadruped = false;
        [SerializeField] bool _isSpecialCreature = false;

        // ── [6.13 클립 애니 스폰 연결] 컨트롤러 정체 힌트 ──
        // 스폰 경로는 CreateMonster가 부착 전에 GO명을 "Monster_{id}_{NNNNN}"으로 개명하므로 이름 매칭이
        // 깨진다. 스폰러가 컨트롤러 조회용 몬스터명(예: "Baby_Wolf")을 여기에 설정하면 클립 분기가
        // 이름 매칭 전에 Hint를 우선 조회한다. 빈 값이면 기존 이름 매칭만 사용 — 기존 계약 무변경.
        [Header("Clip Identity — [6.13 스폰 연결]")]
        [Tooltip("컨트롤러 조회용 몬스터 정체 힌트(예: Baby_Wolf). 이름 매칭 전 우선 조회. 빈 값이면 기존 이름 매칭.")]
        public string ControllerHint;

        Animator _animator;
        ProceduralBoneMap _boneMap;
        Rigidbody _rigidbody;
        ProceduralAnimationController _proceduralAnim;
        QuadrupedProceduralLocomotion _quadrupedLocomotion;
        SpecialCreatureAnimator _specialCreatureAnim;

        void Awake()
        {
            if (!_autoDetectOnAwake) return;
            SetupAnimationSystem();
        }

        public void SetupAnimationSystem()
        {
            _animator = GetComponent<Animator>();
            if (_animator == null)
            {
                _animator = gameObject.AddComponent<Animator>();
            }

            // ── [클립 애니 몬스터 1단계 게임배선] 클립 분기 — 절차 분기 '앞'에 최우선 배치 ──
            // GameObject 이름 정규화로 Resources/Animation/Controllers/{이름}_AC 컨트롤러가 존재하고
            // Speed(float) 파라미터를 보유하면 MonsterClipAnimator를 부착하고 여기서 종료한다.
            //  - ProceduralBoneMap은 RequireComponent에 의해 여전히 자동 부착되지만 Initialize와
            //    절차 애니 컴포넌트(ProceduralAnimationController/QuadrupedProceduralLocomotion/
            //    SpecialCreatureAnimator) 부착은 생략된다.
            //  - 게이트 실패(컨트롤러 부재·Speed 파라미터 부재) 시 아래 기존 2족/4족/특수형 경로를
            //    그대로 통과한다 — 기존 계약 무변경.
            //  - 실측 주의: MonsterSpawner.CreateMonster(L510)는 부착 전 GO명을 "Monster_{id}_NNNNN"으로
            //    개명하므로 스폰 몬스터는 이름 매칭에 실패한다(스폰 GLB *_Rigged는 VARCO 원본과 골격
            //    불일치 — 클립 미바인딩 방지). VARCO 원본 GLB 직접 배치만 클립 경로로 진입한다.
            //  - [6.13 스폰 연결] 스폰러가 ControllerHint를 설정해 전달하면 Hint 우선 조회로 클립 경로 진입.
            if (MonsterClipAnimator.TryAttachTo(gameObject, ControllerHint)) return;

            _boneMap = GetComponent<ProceduralBoneMap>();
            _rigidbody = GetComponent<Rigidbody>();

            if (_boneMap == null)
            {
                _boneMap = gameObject.AddComponent<ProceduralBoneMap>();
            }
            if (_rigidbody == null)
            {
                _rigidbody = gameObject.AddComponent<Rigidbody>();
            }

            // 타입 감지 및 분기
            bool isBiped = _forceBiped || (!_forceQuadruped && !_isSpecialCreature && _animator.isHuman);
            bool isQuadruped = _forceQuadruped || (!_forceBiped && !_isSpecialCreature && !_animator.isHuman);
            bool isSpecial = _isSpecialCreature || (!isBiped && !isQuadruped);

            // 뼈맵 초기화 — 계열 확정 '후'에 힌트를 전달해 익명 리그 토폴로지 매핑이 계열에 맞게 배치된다
            // [2026-09-22] 4족=앞/뒤 4다리, 2족=2다리+2팔, 특수형=Root
            _animator.applyRootMotion = false;
            _animator.updateMode = AnimatorUpdateMode.Fixed;
            _animator.animatePhysics = true;
            BoneFamilyHint hint = isSpecial ? BoneFamilyHint.Special
                                : isQuadruped ? BoneFamilyHint.Quadruped
                                : BoneFamilyHint.Biped;
            _boneMap.Initialize(_animator, hint);

            if (isBiped)
            {
                SetupBiped();
            }
            else if (isQuadruped)
            {
                SetupQuadruped();
            }
            else if (isSpecial)
            {
                SetupSpecialCreature();
            }
        }

        void SetupBiped()
        {
            // ProceduralAnimationController (Locomotion/Jump/Roll/Gather 등)
            _proceduralAnim = GetComponent<ProceduralAnimationController>();
            if (_proceduralAnim == null)
            {
                _proceduralAnim = gameObject.AddComponent<ProceduralAnimationController>();
            }
            _proceduralAnim.SetBoneMap(_boneMap);
        }

        void SetupQuadruped()
        {
            // QuadrupedProceduralLocomotion (Walk/Trot/Pace/Gallop 자동 전이)
            // RequireComponent로 QuadrupedProceduralAnimation이 함께 부착된다.
            _quadrupedLocomotion = GetComponent<QuadrupedProceduralLocomotion>();
            if (_quadrupedLocomotion == null)
            {
                _quadrupedLocomotion = gameObject.AddComponent<QuadrupedProceduralLocomotion>();
            }
        }

        void SetupSpecialCreature()
        {
            _specialCreatureAnim = GetComponent<SpecialCreatureAnimator>();
            if (_specialCreatureAnim == null)
            {
                _specialCreatureAnim = gameObject.AddComponent<SpecialCreatureAnimator>();
            }
        }

        // ================================================================
        // Public API
        // ================================================================

        /// <summary>
        /// 외부에서 강제 타입 지정 후 재설정
        /// </summary>
        public void ForceBiped(bool biped = true)
        {
            _forceBiped = biped;
            _forceQuadruped = !biped;
            _isSpecialCreature = false;
            RemoveAllAnimationComponents();
            SetupAnimationSystem();
        }

        public void ForceQuadruped(bool quadruped = true)
        {
            _forceQuadruped = quadruped;
            _forceBiped = !quadruped;
            _isSpecialCreature = false;
            RemoveAllAnimationComponents();
            SetupAnimationSystem();
        }

        public void ForceSpecialCreature(SpecialCreatureAnimator.CreatureType type)
        {
            _isSpecialCreature = true;
            _forceBiped = false;
            _forceQuadruped = false;
            if (_specialCreatureAnim != null)
                _specialCreatureAnim.creatureType = type;
            RemoveAllAnimationComponents();
            SetupAnimationSystem();
        }

        /// <summary>
        /// [6.13 스폰 연결] 스폰 정체 힌트 적용. AddComponent 시점 Awake는 개명된 스폰명("Monster_{id}_NNNNN")
        /// 으로 이름 매칭에 실패해 절차 경로를 부착한 뒤이므로, Hint 수령 후 절차 애니 컴포넌트를 정리하고
        /// 클립 분기부터 재설정한다(Force* 재정렬과 동일한 RemoveAll→Setup 패턴).
        /// Hint가 비었거나 해당 컨트롤러가 부재하면 기존 절차 경로로 재수립 — 기존 계약 무변경.
        /// </summary>
        public void ApplyControllerHint(string hint)
        {
            ControllerHint = hint ?? string.Empty;
            if (string.IsNullOrEmpty(ControllerHint)) return;
            RemoveAllAnimationComponents();
            SetupAnimationSystem();
        }

        void RemoveAllAnimationComponents()
        {
            if (_proceduralAnim != null) DestroyImmediate(_proceduralAnim);
            if (_quadrupedLocomotion != null) DestroyImmediate(_quadrupedLocomotion);
            if (_specialCreatureAnim != null) DestroyImmediate(_specialCreatureAnim);
            // [클립 애니 1단계] 클립 경로 컴포넌트도 Force* 재정렬 시 정리 대상에 포함.
            foreach (var clipAnim in GetComponents<MonsterClipAnimator>())
                DestroyImmediate(clipAnim);
            // 자동감지가 먼저 부착했다가 ForceBiped 재정렬 시 잔존하는 컴포넌트 정리.
            // (위 필드로 추적되지 않는 타입 — RequireComponent(Rigidbody) 의존 때문에 rb 제거도 막는다)
            // 네임스페이스가 다르므로(ProjectName.Systems) 정규화된 이름으로 참조.
            foreach (var quadrupedAnim in GetComponents<ProjectName.Systems.QuadrupedProceduralAnimation>())
                DestroyImmediate(quadrupedAnim);
        }

        public ProceduralAnimationController ProceduralController => _proceduralAnim;
        public QuadrupedProceduralLocomotion QuadrupedController => _quadrupedLocomotion;
        public SpecialCreatureAnimator SpecialCreatureController => _specialCreatureAnim;
    }

    // ================================================================
    // Editor Menu for manual setup
    // ================================================================
#if UNITY_EDITOR
    public static class ModelAnimatorAssignerEditor
    {
        [MenuItem("Tools/Animation/Setup ModelAnimatorAssigner on Selection")]
        public static void SetupOnSelection()
        {
            foreach (var go in Selection.gameObjects)
            {
                var assigner = go.GetComponent<ModelAnimatorAssigner>();
                if (assigner == null)
                {
                    assigner = go.AddComponent<ModelAnimatorAssigner>();
                }
                assigner.SetupAnimationSystem();
                EditorUtility.SetDirty(go);
            }
            Debug.Log($"[ModelAnimatorAssigner] Setup complete on {Selection.gameObjects.Length} object(s)");
        }

        [MenuItem("Tools/Animation/Force Biped on Selection")]
        public static void ForceBipedOnSelection()
        {
            foreach (var go in Selection.gameObjects)
            {
                var assigner = go.GetComponent<ModelAnimatorAssigner>();
                if (assigner == null) assigner = go.AddComponent<ModelAnimatorAssigner>();
                assigner.ForceBiped(true);
                EditorUtility.SetDirty(go);
            }
        }

        [MenuItem("Tools/Animation/Force Quadruped on Selection")]
        public static void ForceQuadrupedOnSelection()
        {
            foreach (var go in Selection.gameObjects)
            {
                var assigner = go.GetComponent<ModelAnimatorAssigner>();
                if (assigner == null) assigner = go.AddComponent<ModelAnimatorAssigner>();
                assigner.ForceQuadruped(true);
                EditorUtility.SetDirty(go);
            }
        }
    }
#endif
}
