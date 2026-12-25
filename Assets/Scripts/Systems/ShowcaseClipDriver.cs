// Test_11 쇼케이스 VARCO 클립 존 (622차 — docs/622_SHOWCASE_CLIP_ZONE_SPEC.md §1):
// 클립 기반 몬스터(varco 베이크 walk/run/attack/hit/roar/spawn)를 Play에서 실측 검증하기 위한
// 결정론 라이프사이클 드라이버. 절차 존(ShowcaseWanderDriver)과 나란히 비교하는 전용 존용.
//
// 계약(스펙 §1):
//  1) 사이클: idle 2.5s(Speed=0) → walk 4.0s(Speed=0.45) → run 3.0s(Speed=0.9)
//             → attack(TriggerAttack + Speed=0, 고정 2.5s 창) → hit(TriggerHit, 1.0s)
//             → roar(TriggerRoar, 2.0s) → 반복. 구간 길이에는 Random이 개입하지 않는다.
//  2) Speed 주입: GetComponent<Animator>().SetFloat("Speed", v) — MonsterClipAnimator는
//     AnimalAI 부재 시 Speed 피드를 스킵(MonsterClipAnimator.cs 157~166행 null-safe)하므로
//     클립 존(AI 미부착 전제)에서 이 드라이버가 Speed 소유권을 가진다(충돌 없음).
//  3) 트리거: MonsterClipAnimator public API(TriggerAttack/TriggerHit/TriggerRoar) —
//     null-safe GetComponent. 파라미터 부재 컨트롤러는 내부 가드 no-op(경고 스팸 없음).
//  4) 이동: walk/run 구간만 transform.position 이동(ShowcaseWanderDriver kinematic 선례 —
//     y 접지 고정). walk=+X 진출 / run=−X 복귀(out-and-back)로 존 이탈을 막고,
//     구간 경계(attack 진입)에서 원점 부근으로 회귀(리시클)한다.
//  5) 마리별 스태거: i * 0.6s — 첫 idle 창에 가산(CycleStaggerStep 선례, 결정론).
//  6) 로그: 단계 전환 시에만 1행 — `[ShowcaseClip] {def.id} → {단계}` (배치프로브 판정 근거, 스팸 금지).
//  7) 금지 준수: DontDestroyOnLoad·static 상태 없음. 코어 파일(MonsterClipAnimator 등) 무수정.
using UnityEngine;
using ProjectName.Systems.Animation;

namespace ProjectName.Systems
{
    public class ShowcaseClipDriver : MonoBehaviour
    {
        // ── 사이클 구간 기본값(스펙 고정) — Configure로 idle/walk/run/stagger만 조정 가능 ──
        private const float IdleSecondsDefault = 2.5f;
        private const float WalkSecondsDefault = 4.0f;
        private const float RunSecondsDefault = 3.0f;
        private const float AttackSeconds = 2.5f; // 고정 창 — TriggerAttack 발화 후 클립 재생 관측 구간
        private const float HitSeconds = 1.0f;
        private const float RoarSeconds = 2.0f;
        private const float StaggerStepDefault = 0.6f;

        // 컨트롤러 Speed 정규화 밴드(근거: MonsterClipAnimator — 걷기 (0.05,0.5] / 뛰기 (0.5,1]).
        // 0.45=걷기 밴드 / 0.9=뛰기 밴드 — Idle↔Walk(0.05)·Walk↔Run(0.5) 전이 임계와 정합.
        private const float WalkSpeedValue = 0.45f;
        private const float RunSpeedValue = 0.9f;
        private const string SpeedParam = MonsterClipAnimator.SpeedParam; // "Speed" — 문자열 단일 소스

        // transform 이동(m/s) — 존 간격 3.4m 내: walk 진출 4.0s×0.35=1.40m, run 복귀 3.0s×0.45=1.35m.
        private const float WalkMoveSpeed = 0.35f;
        private const float RunMoveSpeed = 0.45f;
        private const float TurnSpeedDegPerSec = 180f; // ShowcaseWanderDriver 선례 — 이동 방향 부드러운 정렬
        private const float RecycleSnapEpsilon = 0.05f; // 원점 회귀 스냅 판정 — 이동 잔여오차(0.05m) 이내 무시

        private enum Phase { Idle, Walk, Run, Attack, Hit, Roar }

        private string _monsterId = "";
        private float _idleSeconds = IdleSecondsDefault;
        private float _walkSeconds = WalkSecondsDefault;
        private float _runSeconds = RunSecondsDefault;
        private float _staggerSeconds = StaggerStepDefault;

        private Phase _phase = Phase.Idle;
        private float _phaseRemaining;
        private Vector3 _origin;
        private float _groundY;
        private Quaternion _spawnRotation;
        private Animator _animator;
        private bool _animatorChecked; // Animator/Speed 파라미터 1회 탐색 — SetFloat 경고 소음 방지 게이트
        private bool _hasSpeedParam;
        private MonsterClipAnimator _clipAnim;

        /// <summary>로그/진단용 몬스터 식별자(CreateShowcaseClipMonster에서 def.id 전달 — SetMonsterId 선례).</summary>
        public string MonsterId => _monsterId;

        /// <summary>현재 사이클 단계명(idle/walk/run/attack/hit/roar) — 진단·프로브 대조용.</summary>
        public string CurrentPhaseName => PhaseName(_phase);

        /// <summary>
        /// 로그/진단용 몬스터 식별자 설정(ShowcaseWanderDriver.SetMonsterId 선례 — 스폰 직후 호출).
        /// </summary>
        public void SetMonsterId(string id)
        {
            _monsterId = id ?? "";
        }

        /// <summary>
        /// 사이클 파라미터 설정(스펙 Configure 계약): idle/walk/run 구간 길이 + 마리별 스태거.
        /// attack/hit/roar 창은 스펙 고정값(2.5/1.0/2.0s)을 유지한다.
        /// 정상 경로는 Start 이전 호출(스폰 직후) — Start 이후 호출 시 스태거는 무시되고
        /// 구간 길이만 다음 전환부터 적용된다(진행 중 구간 존중).
        /// </summary>
        public void Configure(float idleSeconds, float walkSeconds, float runSeconds, float staggerSeconds)
        {
            _idleSeconds = Mathf.Max(0.1f, idleSeconds);
            _walkSeconds = Mathf.Max(0.1f, walkSeconds);
            _runSeconds = Mathf.Max(0.1f, runSeconds);
            _staggerSeconds = Mathf.Max(0f, staggerSeconds);
        }

        private void Start()
        {
            // 원점/접지 확정 — Setup의 GroundModelToY가 AddComponent '이후' 위치를 보정하므로
            // Start(모든 Awake 실행 후)에 확정해야 정확하다(ShowcaseWanderDriver.Start 동일 근거).
            _origin = transform.position;
            _groundY = transform.position.y;
            _spawnRotation = transform.rotation;

            // 첫 idle 창 = idle + 마리별 스태거 — 전 종 wander/clip 창이 겹치지 않게 순차 개시(선례).
            EnterPhase(Phase.Idle, _idleSeconds + _staggerSeconds);
        }

        private void Update()
        {
            _phaseRemaining -= Time.deltaTime;
            if (_phaseRemaining > 0f)
            {
                RunPhaseMotion();
                return;
            }

            // 구간 종료 → 다음 단계 전환(결정론 — Random 개입 없음). Roar 종료 시 첫 단계로 반복.
            switch (_phase)
            {
                case Phase.Idle: EnterPhase(Phase.Walk, _walkSeconds); break;
                case Phase.Walk: EnterPhase(Phase.Run, _runSeconds); break;
                case Phase.Run: EnterPhase(Phase.Attack, AttackSeconds); break;
                case Phase.Attack: EnterPhase(Phase.Hit, HitSeconds); break;
                case Phase.Hit: EnterPhase(Phase.Roar, RoarSeconds); break;
                case Phase.Roar: EnterPhase(Phase.Idle, _idleSeconds); break;
            }
        }

        /// <summary>구간별 프레임 처리 — walk/run만 이동, 나머지는 제자리(스폰 정면 복귀 회전만).</summary>
        private void RunPhaseMotion()
        {
            switch (_phase)
            {
                case Phase.Walk:
                    MoveStep(+1f, WalkMoveSpeed);
                    break;
                case Phase.Run:
                    MoveStep(-1f, RunMoveSpeed); // 복귀 런 — 존 이탈 방지(out-and-back)
                    break;
                default:
                    SettleRotation(); // idle/attack/hit/roar — 이동 없음, 스폰 정면으로 서서히 복귀
                    break;
            }
        }

        /// <summary>
        /// 이동 1프레임 — 이동 방향(xDir) 정렬 회전 후 transform 직접 이동(ShowcaseWanderDriver
        /// kinematic 선례). y는 확정 지면값 고정 — 부유/파묻힘 없음.
        /// </summary>
        private void MoveStep(float xDirection, float moveSpeed)
        {
            Vector3 dir = new Vector3(xDirection, 0f, 0f);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, Quaternion.LookRotation(dir), TurnSpeedDegPerSec * Time.deltaTime);

            Vector3 next = transform.position + dir * (moveSpeed * Time.deltaTime);
            next.y = _groundY; // 접지 y 고정
            transform.position = next;
        }

        /// <summary>정지 구간 회전 정합 — 복귀 런으로 뒤돌아본 자세를 스폰 정면으로 되돌린다.</summary>
        private void SettleRotation()
        {
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, _spawnRotation, TurnSpeedDegPerSec * Time.deltaTime);
        }

        /// <summary>
        /// 단계 진입 — Speed 주입/트리거 발화/회귀 수행 후 전환 로그 1행.
        /// Speed 주입은 컨트롤러 Speed(float) 파라미터 확인 후에만(부재 컨트롤러 무해 no-op).
        /// </summary>
        private void EnterPhase(Phase phase, float duration)
        {
            _phase = phase;
            _phaseRemaining = Mathf.Max(0.01f, duration);

            switch (phase)
            {
                case Phase.Idle:
                    SetSpeed(0f);
                    break;
                case Phase.Walk:
                    SetSpeed(WalkSpeedValue);
                    break;
                case Phase.Run:
                    SetSpeed(RunSpeedValue);
                    break;
                case Phase.Attack:
                    SetSpeed(0f);
                    RecycleToOrigin(); // 구간 경계 회귀(리시클) — 존 이탈 방지
                    if (_clipAnim == null) _clipAnim = GetComponent<MonsterClipAnimator>();
                    if (_clipAnim != null) _clipAnim.TriggerAttack();
                    break;
                case Phase.Hit:
                    if (_clipAnim == null) _clipAnim = GetComponent<MonsterClipAnimator>();
                    if (_clipAnim != null) _clipAnim.TriggerHit();
                    break;
                case Phase.Roar:
                    if (_clipAnim == null) _clipAnim = GetComponent<MonsterClipAnimator>();
                    if (_clipAnim != null) _clipAnim.TriggerRoar();
                    break;
            }

            // 단계 전환 로그 1행(전환 시에만 — 스팸 금지). 배치프로브는 이 행으로 각 단계 발화를 판정한다.
            Debug.Log($"[ShowcaseClip] {_monsterId} → {PhaseName(phase)}");
        }

        /// <summary>원점 회귀(리시클) — attack 진입 시점에 원점 부근(수평)으로 스냅. 잔여오차 이내면 무시.</summary>
        private void RecycleToOrigin()
        {
            Vector3 snapped = new Vector3(_origin.x, _groundY, _origin.z);
            if ((transform.position - snapped).sqrMagnitude > RecycleSnapEpsilon * RecycleSnapEpsilon)
                transform.position = snapped;
        }

        /// <summary>
        /// Animator "Speed" float 주입 — AI 부재(MonsterClipAnimator 피드 스킵) 전제의 단일 소유 경로.
        /// 파라미터 부재/컨트롤러 미할당 Animator는 무해 no-op(SetFloat 경고 소음 방지).
        /// </summary>
        private void SetSpeed(float value)
        {
            if (_animator == null && !_animatorChecked)
            {
                _animator = GetComponent<Animator>();
                _animatorChecked = true;
                _hasSpeedParam = false;
                if (_animator != null && _animator.runtimeAnimatorController != null)
                {
                    foreach (var p in _animator.parameters)
                    {
                        if (p.name == SpeedParam)
                        {
                            _hasSpeedParam = true;
                            break;
                        }
                    }
                }
            }
            if (_animator == null || !_hasSpeedParam) return;
            _animator.SetFloat(SpeedParam, value);
        }

        private static string PhaseName(Phase phase)
        {
            switch (phase)
            {
                case Phase.Idle: return "idle";
                case Phase.Walk: return "walk";
                case Phase.Run: return "run";
                case Phase.Attack: return "attack";
                case Phase.Hit: return "hit";
                case Phase.Roar: return "roar";
                default: return phase.ToString();
            }
        }
    }
}
