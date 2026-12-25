using System.Collections.Generic;
using ProjectName.Core;
using ProjectName.Systems;
using UnityEngine;

namespace ProjectName.Systems.Animation
{
    /// <summary>
    /// [클립 애니 몬스터 1단계 게임배선] 클립 기반 몬스터 애니메이터 드라이버.
    ///
    /// 계약:
    ///  1) 부착 시 GameObject 이름을 정규화(괄호 접미사 제거/공백→'_')하여
    ///     Resources/Animation/Controllers/{이름}_AC 컨트롤러를 찾고, 존재하면
    ///     runtimeAnimatorController에 할당한다. 미존재 시 아무 것도 하지 않는다(절차 애니 경로 존중).
    ///  2) Update: AnimalAI.CurrentSpeed(null-safe GetComponent)를 정규화해 Animator "Speed"(float)에
    ///     피드한다 — 걷기 밴드 [0,0.5], 뛰기 밴드 (0.5,1] 매핑(아래 NormalizeSpeed 근거 주석 참조).
    ///  3) TriggerAttack()/TriggerDeath() → Animator SetTrigger. 컨트롤러에 해당 파라미터가 없으면
    ///     무시(경고 스팸 방지). LastTriggerRequested로 실제 SetTrigger 호출 경로를 노출(테스트 계약).
    ///  3+) [Phase E 풍성화 — 614 위임서 §4] TriggerHit()/TriggerRoar() 동일 패턴 — 컨트롤러 확장분
    ///     (Death/Hit/Roar 상태, RunPhaseE 배치)과 짝. 피격 훅은 AnimalAI.TakeDamage(몬스터별 1.5s 인스턴스
    ///     게이트), 포효 훅은 MonsterAggroSystem의 Alert 진입 지점에서 호출한다. 절차 애니 종(컨트롤러 부재)은 no-op.
    ///  4) 사망 훅: AnimalAI.Die()는 private이므로(파일 예산상 AnimalAI 무수정) Update에서
    ///     AnimalAI.IsDead 폴링 → 1회 TriggerDeath(). 1단계 컨트롤러에는 Death 상태/트리거가 없어
    ///     가드에 의해 no-op이며, 2단계에서 Death 상태가 추가되면 코드 변경 없이 즉시 동작한다.
    ///
    /// 스폰 경로 주의(실측): MonsterSpawner.CreateMonster(L510)가 부착 전에 GO명을
    /// "Monster_{def.id}_{NNNNN}"으로 개명하고, 스폰 GLB(Resources/Models/UserProvided/*_Rigged)는
    /// VARCO 원본 GLB와 골격 경로가 불일치(GLB 노드명 교집합 0% 실측)하므로 이름 매칭은
    /// VARCO 원본 GLB를 GameObject로 직접 배치/인스턴스화하는 경로에서 성립한다.
    /// [6.13 스폰 연결 해소] 스폰 경로는 (a) 클립 보유 종의 def.id를 VARCO 원본 GLB(Resources 등록,
    /// VARCO_ 프리픽스)로 스폰하게 바꾸고 (b) 컨트롤러 정체를 ControllerHint로 전달해
    /// 이름 매칭 이전에 Hint 우선 조회로 부착한다(아래 DefIdToSpawnModelPath/TryGetControllerHint).
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class MonsterClipAnimator : MonoBehaviour
    {
        // ── 컨트롤러 파라미터 문자열 계약 (MonsterAnimImportBatch.cs와 동일 값 유지) ──
        public const string SpeedParam = "Speed";
        public const string AttackParam = "Attack";
        public const string DeathParam = "Death";
        // [Phase E 풍성화 — 614 위임서 §4] 피격/포효 트리거 — 컨트롤러 확장(RunPhaseE)과 동일 문자열 계약.
        public const string HitParam = "Hit";
        public const string RoarParam = "Roar";
        public const float WalkRunThreshold = 0.5f;   // 컨트롤러 Walk↔Run 전이 임계와 동일
        public const float IdleWalkThreshold = 0.05f; // 컨트롤러 Idle↔Walk 전이 임계와 동일

        // ── [6.13 스폰 연결] def.id → Resources 모델 경로 / 컨트롤러 힌트 (단일 소스) ──
        // 클립 보유 18종(컨트롤러 18 = def 17종 + Armored_Banshee는 def 미배치 예비 자산)의 게임 스폰 연결표.
        // [623차] griffin 추가 — def 16→17종(신형 리그 dog+cat 이중 직베이크 전환).
        //  · MonsterSpawner.GetMonsterModelPath: 이 표를 우선 조회 → Resources/Models/UserProvided/{경로} 로드
        //    (구형 *_Rigged는 VARCO 원본과 골격 불일치 → 클립 종은 VARCO 원본 GLB 스폰이 필수)
        //  · MonsterSpawner.CreateMonster: TryGetControllerHint → ModelAnimatorAssigner.ControllerHint 전달
        //  · [bone_N geometric 리타깃 3종] manticore/swamp_croc/rabbit은 bone_N 스켈레톤 GLB에
        //    39본 deer/horse 소스 클립을 기하 매핑(RETARGET_MAP.json)으로 리타깃한 클립 보유 — 6.13 확장 등록.
        //  · 클립 미보유 종은 이 표에 없음 → 구형 경로 + 절차 애니 보호 유지
        //    ([623차 갱신] griffin은 신형 리그 전환으로 클립 보유 — 본 표 17종에 등록됨, 구형 경로 해소)
        public const string VarcoModelPrefix = "VARCO_";
        public static readonly IReadOnlyDictionary<string, string> DefIdToSpawnModelPath = new Dictionary<string, string>
        {
            ["wolf"]               = "VARCO_Baby_Wolf",
            ["boar"]               = "VARCO_Baby_Boar",
            ["deer"]               = "VARCO_Baby_Fawn",
            ["salamander"]         = "VARCO_Fiery_Baby_Salamander",
            ["electric_porcupine"] = "VARCO_Electric_Spine_Hedgehog",
            ["fire_lizard"]        = "VARCO_Molten_Fire_Lizard",
            ["stone_golem"]        = "VARCO_Mossy_Stone_Golem",
            ["forest_spirit"]      = "VARCO_Wooden_Forest_Spirit",
            ["wild_troll"]         = "VARCO_Wild_Troll",
            ["ogre"]               = "VARCO_Swamp_Ogre",
            ["banshee"]            = "VARCO_Spectral_Banshee", // Armored_Banshee는 def 미배치 예비(자산만 등록)
            ["minotaur"]           = "VARCO_Armored_Minotaur",
            ["shadow_assassin"]    = "VARCO_Shadow_Assassin",
            // ── [bone_N geometric 리타깃 3종] 대상 GLB=bone_N 제네릭 스켈레톤, 매핑표 단일 소스 ──
            ["manticore"]          = "VARCO_Baby_Manticore",   // 소스: horse 세트(BabyBoar FBX)
            ["swamp_croc"]         = "VARCO_Swamp_Alligator",  // 소스: deer 세트(BabyFawn FBX)
            ["rabbit"]             = "VARCO_Fantasy_Rabbit",   // 소스: deer 세트(gallop=바운딩 도약)
            // ── [623차] 신형 리그 전환 — griffin ──
            // 근거: 신형 29본 dog+cat 이중 리그 직베이크 — horse/deer와 달리 dog/cat family 통과 실측.
            ["griffin"]            = "VARCO_Brown_Griffin",
        };

        /// <summary>def.id → 컨트롤러 힌트(모델 경로의 VARCO_ 접두 제거 종명). 클립 보유 종만 true.</summary>
        public static bool TryGetControllerHint(string defId, out string controllerHint)
        {
            controllerHint = null;
            if (string.IsNullOrEmpty(defId) || !DefIdToSpawnModelPath.TryGetValue(defId, out var path))
                return false;
            controllerHint = path.StartsWith(VarcoModelPrefix, System.StringComparison.Ordinal)
                ? path.Substring(VarcoModelPrefix.Length)
                : path;
            return !string.IsNullOrEmpty(controllerHint);
        }

        // ── [6.13 확장 — 기타 6종] 절차 애니 유지 종 def.id → VARCO 원본 GLB 스폰 매핑 ──
        // 대상: Ice_Spider(거미)/Cute_Cobra(뱀)/Cute_Green_Slime(슬라임)/Monstrous_Deep_Clam(조개)/
        //       Cute_Bat(박쥐)/Cute_Black_Crow(까마귀) — 전부 bone_N 제네릭 스켈레톤.
        // VARCO animate가 리그 family 거부로 클립 불가 → {이름}_AC 컨트롤러를 만들지 않고
        // 기존 절차 경로(SpecialCreatureAnimator/QuadrupedLocomotion)를 유지하는 설계.
        // 따라서 클립 매핑 표(DefIdToSpawnModelPath — 계약상 16종 고정, SpawnModelMapping_* 테스트)에
        // 섞지 않고 별도 표로 관리한다:
        //  · MonsterSpawner.GetMonsterModelPath가 클립 표 다음 순위로 이 표를 조회 → VARCO 원본 GLB 스폰
        //    (구형 *_Rigged는 VARCO 원본과 골격 불일치 — 절차 본 매핑도 원본 GLB 기준)
        //  · TryGetControllerHint는 이 표를 조회하지 않는다 — 컨트롤러 부재 종에 Hint를 주면
        //    ApplyControllerHint가 절차 컴포넌트를 정리해버리므로(클립 재설정 경로) 절차 보호를 위해 의도적 제외.
        //  · spider/ice_spider, clam/deep_clam은 현재 MonsterDatabase 미등록(레거시·쇼케이스 id)이지만
        //    MonsterSpawner 특수형 목록/스위치가 참조하는 키이므로 함께 등록(미래 스폰 연결 대비).
        public static readonly IReadOnlyDictionary<string, string> ProceduralDefIdToSpawnModelPath = new Dictionary<string, string>
        {
            ["spider"]       = "VARCO_Ice_Spider",
            ["ice_spider"]   = "VARCO_Ice_Spider",
            ["poison_snake"] = "VARCO_Cute_Cobra",             // 독뱀 = cobra 계열(기존 스위치 키)
            ["slime"]        = "VARCO_Cute_Green_Slime",
            ["clam"]         = "VARCO_Monstrous_Deep_Clam",
            ["deep_clam"]    = "VARCO_Monstrous_Deep_Clam",
            ["bat"]          = "VARCO_Cute_Bat",
            ["crow"]         = "VARCO_Cute_Black_Crow",
        };

        /// <summary>
        /// def.id → 절차 애니 유지 종의 VARCO 스폰 모델 경로. 클립 표와 독립 — 이 표에 걸리는 종은
        /// 컨트롤러 힌트를 절대 반환하지 않는다(절차 경로 보호 계약).
        /// </summary>
        public static bool TryGetProceduralSpawnModelPath(string defId, out string modelPath)
        {
            modelPath = null;
            if (string.IsNullOrEmpty(defId)) return false;
            return ProceduralDefIdToSpawnModelPath.TryGetValue(defId, out modelPath)
                && !string.IsNullOrEmpty(modelPath);
        }

        // ── Speed 정규화 근거 [AnimalAI.cs 실측 상수] ──
        //  · AnimalAI.cs L247  : _speed = def.baseSpeed — 기본 이동(배회/도망/기본 추격) 속도
        //    (MonsterDatabase baseSpeed 실측 범위 2(stone_golem)~8(shadow_assassin), 중앙값 4 → 폴백값)
        //  · AnimalAI.cs L108  : AGGRO_SPEED_MULT = 1.2f — 어그로 밴드 배율
        //    (L1825/L1872 도주 피드 _speed×1.2 → L1828 AnimationState.Walk = 걷기 밴드 '상한')
        //  · AnimalAI.cs L603/L690 : 돌진 피드 _speed×1.5 → L690 AnimationState.Run = 뛰기 밴드
        //  · AnimalAI.cs L730  : speedMult > 1.0f ? Run : Walk — Walk/Run 판정 경계의 선례
        // 매핑: [0, base×1.2] → [0, 0.5] 선형 / (base×1.2, base×1.5] → (0.5, 1] 선형 / 초과값 클램프.
        const float AggroSpeedMult = 1.2f;   // = AnimalAI.AGGRO_SPEED_MULT (private 상수 → 값 동기 주석)
        const float DashMult = 1.5f;         // = AnimalAI 돌진 배율 (L603/L690)
        const float FallbackBaseSpeed = 4f;  // MonsterDatabase baseSpeed 중앙값(2~8 실측)

        Animator _animator;
        AnimalAI _ai;
        bool _attached;
        bool _hasSpeed;
        float _baseSpeed = -1f;
        bool _deathFired;

        /// <summary>실제 SetTrigger 경로가 실행된 마지막 파라미터(가드 통과 시에만 기록 — 테스트 계약).</summary>
        public string LastTriggerRequested { get; private set; }

        void Awake()
        {
            TryAttachController();
        }

        void Update()
        {
            if (!_attached || _animator == null) return;

            if (_ai == null) _ai = GetComponent<AnimalAI>(); // null-safe — AI 부재 시 Speed 피드 스킵
            if (_ai != null)
            {
                if (_baseSpeed < 0f) ResolveBaseSpeed();
                if (_ai.IsDead && !_deathFired)
                {
                    _deathFired = true;
                    TriggerDeath(); // 1단계: Death 파라미터 부재 → 가드 no-op(2단계 연결 대비 배선)
                }
                FeedSpeed(_ai.CurrentSpeed);
            }
        }

        // ================================================================
        // Public API
        // ================================================================

        /// <summary>
        /// {이름}_AC 컨트롤러 탐색·할당. 성공 시 true. (ModelAnimatorAssigner 클립 분기와 Awake 양측에서 호출 — 멱등)
        /// [6.13] controllerHint가 주어지면 이름 매칭 '전에' Hint로 정체 컨트롤러를 우선 조회한다
        /// (스폰 개명 "Monster_{id}_{NNNNN}"으로 이름 매칭이 깨지는 경로용). Hint 부재·무효 시
        /// 기존 이름 매칭으로 폴백 — 기존 계약 무변경.
        /// 게이트: 컨트롤러가 Speed(float) 파라미터를 보유해야 클립 경로로 인정한다 —
        /// 비몬스터 _AC 컨트롤러(예: 말 백마_AC)가 우발적으로 클립화되어 절차 애니를 잃는 사고 차단.
        /// </summary>
        public bool TryAttachController(string controllerHint = null)
        {
            if (_attached) return true;
            if (_animator == null) _animator = GetComponent<Animator>();
            if (_animator == null) return false;

            var ctrl = ResolveController(controllerHint) ?? ResolveController(gameObject.name);
            if (ctrl == null) return false;

            _animator.runtimeAnimatorController = ctrl;
            _animator.applyRootMotion = false; // 이동은 transform 기반(AnimalAI) — 루트 모션 불사용
            _animator.updateMode = AnimatorUpdateMode.Normal; // Speed 피드가 Update 경로
            _hasSpeed = HasParameter(_animator, SpeedParam);
            _attached = _hasSpeed;
            if (!_attached)
            {
                // Speed 파라미터 없는 컨트롤러(비몬스터 _AC 등) — 클립 경로 게이트 실패, 원복.
                _animator.runtimeAnimatorController = null;
            }
            return _attached;
        }

        /// <summary>AnimalAI 실측 속도 → 정규화 Speed 피드(Update 경로와 분리 — 테스트 직접 호출 가능).</summary>
        public void FeedSpeed(float aiCurrentSpeed)
        {
            if (!_hasSpeed || _animator == null) return;
            if (_baseSpeed < 0f) ResolveBaseSpeed();
            _animator.SetFloat(SpeedParam, NormalizeSpeed(aiCurrentSpeed, _baseSpeed));
        }

        public void TriggerAttack() => RequestTrigger(AttackParam);
        public void TriggerDeath() => RequestTrigger(DeathParam);

        // [Phase E 풍성화 — 614 위임서 §4] 피격/포효 트리거 — 기존 TriggerAttack 패턴 준용:
        // 파라미터 부재 컨트롤러는 경고 스팸 방지 no-op, 가드 통과 시에만 LastTriggerRequested 기록(계약 확장).
        public void TriggerHit() => RequestTrigger(HitParam);
        public void TriggerRoar() => RequestTrigger(RoarParam);

        // ================================================================
        // 정적 유틸 — ModelAnimatorAssigner 분기·테스트 공용
        // ================================================================

        /// <summary>
        /// ModelAnimatorAssigner 클립 분기 진입점. {이름}_AC(+Speed 파라미터) 존재 시
        /// MonsterClipAnimator를 부착하고 true를 반환(호출측은 절차 애니 부착을 생략하고 종료).
        /// [6.13] controllerHint가 주어지면 Hint 우선 조회(스폰 경로 정체 전달 — TryAttachController 참조).
        /// </summary>
        public static bool TryAttachTo(GameObject go, string controllerHint = null)
        {
            if (go == null) return false;
            if (go.GetComponent<MonsterClipAnimator>() != null) return true; // 이미 부착 — 멱등
            var comp = go.AddComponent<MonsterClipAnimator>();
            if (!comp.TryAttachController(controllerHint))
            {
                Object.DestroyImmediate(comp); // 게이트 실패 — 절차 경로 오염 방지
                return false;
            }
            return true;
        }

        /// <summary>이름 또는 Hint → Resources/Animation/Controllers/{정규화}_AC 로드. 부재 시 null.</summary>
        public static RuntimeAnimatorController ResolveController(string nameOrHint)
        {
            var name = NormalizeName(nameOrHint);
            if (string.IsNullOrEmpty(name)) return null;
            return Resources.Load<RuntimeAnimatorController>($"Animation/Controllers/{name}_AC");
        }

        /// <summary>
        /// 이름 정규화: 괄호 세그먼트 접미사 제거("(Clone)", "(Variant)" 등) + 선후행 트림 +
        /// 내부 공백을 '_'로 치환("Wooden Forest Spirit(Clone)" → "Wooden_Forest_Spirit").
        /// "Monster_{id}_{NNNNN}" 스폰명은 괄호/공백이 없어 그대로 유지 → 매칭 실패(설계대로 — 상단 주석).
        /// </summary>
        public static string NormalizeName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            int paren = raw.IndexOf('(');
            var name = (paren >= 0 ? raw.Substring(0, paren) : raw).Trim();
            name = System.Text.RegularExpressions.Regex.Replace(name, @"\s+", "_");
            return name.Length == 0 ? null : name;
        }

        /// <summary>
        /// AnimalAI 실측 속도(CurrentSpeed) → 컨트롤러 Speed 파라미터 값 [0,1] 정규화.
        /// 근거·밴드 정의는 클래스 상단 주석(AnimalAI.cs L108/L247/L603/L690/L730 실측) 참조.
        /// baseSpeed <= 0(정의 조회 실패) 시 FallbackBaseSpeed 적용.
        /// </summary>
        public static float NormalizeSpeed(float currentSpeed, float baseSpeed)
        {
            if (baseSpeed <= 0f) baseSpeed = FallbackBaseSpeed;
            float walkMax = baseSpeed * AggroSpeedMult;           // 걷기 밴드 상한(×1.2 — AnimalAI L1828 Walk)
            float runMax = baseSpeed * DashMult;                  // 뛰기 밴드 상한(×1.5 — AnimalAI L690 Run)
            if (currentSpeed <= 0f) return 0f;
            if (currentSpeed <= walkMax)
                return WalkRunThreshold * (currentSpeed / walkMax);
            float runSpan = Mathf.Max(runMax - walkMax, 0.0001f);
            float t = Mathf.Clamp01((currentSpeed - walkMax) / runSpan);
            return WalkRunThreshold + WalkRunThreshold * t;
        }

        // ================================================================
        // 내부
        // ================================================================

        void RequestTrigger(string param)
        {
            if (_animator == null) return;
            if (!HasParameter(_animator, param)) return; // 파라미터 부재 컨트롤러 — 경고 스팸 방지 no-op
            LastTriggerRequested = param;                // 실제 SetTrigger 직전 기록(상태 노출 계약)
            _animator.SetTrigger(param);
        }

        static bool HasParameter(Animator animator, string name)
        {
            // 컨트롤러 미할당 Animator는 parameters 조회 시 "Animator is not playing an
            // AnimatorController" 예외를 던진다(실측) — 게이트 실패·컨트롤러 부재 상태의
            // Trigger 호출 no-op 계약을 위해 null 컨트롤러를 먼저 차단한다.
            if (animator == null || animator.runtimeAnimatorController == null) return false;
            foreach (var p in animator.parameters)
                if (p.name == name) return true;
            return false;
        }

        /// <summary>baseSpeed 해석: AnimalAI.MonsterId → MonsterDatabase.baseSpeed. 실패 시 폴백(중앙값 4).</summary>
        void ResolveBaseSpeed()
        {
            _baseSpeed = FallbackBaseSpeed;
            if (_ai == null) return;
            if (string.IsNullOrEmpty(_ai.MonsterId)) return; // SetMonsterId 전 — TryGetValue(null) 예외 방어
            var def = MonsterDatabase.Get(_ai.MonsterId);
            if (def != null && def.baseSpeed > 0f) _baseSpeed = def.baseSpeed;
        }
    }
}
