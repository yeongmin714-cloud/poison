// U9-W2 (2026-09-19): 콘솔 경고 소음 정리 — Phase 46 애니메이션 마이그레이션 잔여 경고 억제(실수리는 ROADMAP_NEURAL_ANIMATION). 신규 경고는 억제되지 않는다.
#pragma warning disable 618
using UnityEngine;
using UnityEngine.InputSystem;
using ProjectName.Systems.Animation.Procedural;
using System.Linq;
using ProjectName.Core;

namespace ProjectName.Systems
{
    /// <summary>
    /// [132차] 구르기 종류 — Shift+방향 발화에 대응하는 애니 상태 분기용
    /// (Roll=전방 / RollBack=후방 / RollSideL·RollSideR=측면, HumanoidClipDriver가 소비).
    /// </summary>
    public enum RollKind { Forward, Back, Left, Right }

    /// <summary>
    /// 플레이어 이동을 담당하는 스크립트.
    /// Input System Package 기반으로 동작 (Input.GetKey 대신 Keyboard.current 사용)
    /// WASD 이동, WASD 더블탭 달리기, Shift+방향 구르기, Space 점프를 지원합니다.
    /// 
    /// C16-02: E 키 상호작용 추가 — 근처 Bed 발견 시 Bed.OnInteract() 호출.
    /// C21-01: 대쉬 시스템 — 스태미나, HUD, 카메라 효과
    /// C21-02: 구르기 시스템 — Shift+방향, 무적, 쿨다운
    /// [132차] 키 리바인드 — Q는 퀘스트 토글 전용(해방), WASD 더블탭=달리기 래치, Shift+방향=구르기(4방향).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMovement : MonoBehaviour, IVelocityProvider
    {
        [Header("Movement Settings")]
        [SerializeField] private float _walkSpeed = 5f;
        [SerializeField] private float _runSpeed = 10f;
        [SerializeField] private float _dashSpeed = 15f;
        [SerializeField] private float _jumpHeight = 2f;
        [SerializeField] private float _gravity = -9.81f;

        [Header("Interaction Settings")]
        [SerializeField] private float _interactionRadius = 2.5f;
        [SerializeField] private LayerMask _interactableLayers = -1; // Default: Everything

        [Header("Stamina Settings")]
        [SerializeField] private float _maxStamina = 100f;
        [SerializeField] private float _dashStaminaCost = 20f;     // 초당 소모
        [SerializeField] private float _staminaRegenRate = 15f;    // 초당 회복
        [SerializeField] private float _staminaRegenDelay = 2f;    // 고갈 후 대기

        [Header("Roll Settings")]
        [SerializeField] private float _rollDuration = 0.5f;
        [SerializeField] private float _rollSpeedMultiplier = 3f;  // walkSpeed × 3
        [SerializeField] private float _rollCooldown = 1.5f;
        [SerializeField] private float _doubleTapTimeWindow = 0.3f; // 더블탭 인식 시간

        private CharacterController _controller;
        private Transform _cameraTransform;
        private Camera _camera;

        // [P206-P5] 팔로우 카메라 정적 노출 — 플레이어 추적(렌더) 카메라의 단일 진실원.
        //   근거: [FollowProbe] 실측상 ApplyFollowCamera가 매 프레임 이동하는 카메라가 실렌더 카메라이며,
        //   조준 솔버가 쓰는 Camera.main은 세계 원점 매몰 별개 "Main Camera"를 반환해 조준 180° 반대 체감
        //   ([BowAim] 88건 실측). 조준 경로(PlayerCombat)가 이 접근자를 우선 사용하게 한다.
        //   마지막 캐시 시점의 인스턴스를 유지(파괴 시 Unity null 연산자로 자연 무효화).
        public static Camera FollowCamera { get; private set; }

        // [240차] _cameraTransform의 정적 미러 — TrackedAimCamera 게터 전용. 바인딩 확정 지점에서만 기록하고
        //   매 프레임 기록은 하지 않는다(프레임 예산 보호). 미러는 _cameraTransform과 항상 동일 객체 참조.
        private static Transform _trackedCameraTransform;

        // [240차] 실렌더 추적 카메라 정적 노출 — ApplyFollowCamera가 LateUpdate에서 실제 매 프레임 이동시키는
        //   카메라(_cameraTransform 소속 컴포넌트)의 조준용 게터 = 조준의 진짜 렌더 시점. 정적 바인딩
        //   FollowCamera(:62)와 별개 인스턴스일 수 있다: 239차 Play 실측에서 같은 세션 [FollowProbe]는
        //   플레이어 추적(12.2m 일정)인 반면 [BowAim] camId=-2316은 스폰 오빗 초기 위치(0.30, 11.50, -6.00)
        //   정지 — 두 카메라 분리 확정. 구현 비고: _cameraTransform은 인스턴스 필드라 정적 게터에서 직접
        //   접근 불가(CS0120) → 위 정적 미러를 통해 동일 참조를 반환한다(지연/엇갈림 없음).
        //   파괴/부재 안전: Unity null 연산자로 fake-null 일괄 처리(파괴 시 null 반환 — GetComponent 미호출).
        public static Camera TrackedAimCamera
        {
            get { return _trackedCameraTransform != null ? _trackedCameraTransform.GetComponent<Camera>() : null; }
        }

        // [253차 P-A2] 발사 시점 추적 카메라 상태 스냅샷 게터 — 조준 소비처(ArrowManager.TrySolveAim)가
        //   Update 위상의 오염 가능 live 트랜스폼(252차 실측: 외부 기록자가 position만 스폰 포즈/원점으로
        //   되돌림 — 근원 수리 [253차 P-A1] 참조) 대신, ApplyFollowCamera가 LateUpdate에 실제 대입한
        //   마지막 추적값(_lastWrittenPos = _camSmoothPos 최종 대입값)을 판독 전용으로 소비하게 한다.
        //   스냅샷 성립 조건: ①추적 카메라 유효 ②_lastWrittenPos 기록 존재(0 = 미기록 센티널 — 감사부
        //   [CameraWriterAudit] 선례와 동일 값 사용) ③대입 최근성(마지막 기록 프레임이 2프레임 이내 —
        //   씬 전환 직후 stale 스냅샷 소비 차단). 상태 갱신 일절 없음(판독 전용 계약 — EditMode 검증 가능).
        public static bool TryGetTrackedAimCameraSnapshot(out Camera camera, out Vector3 trackedPosition)
        {
            camera = TrackedAimCamera;
            if (camera == null || _lastWrittenPos == Vector3.zero
                || Time.frameCount - _lastFollowWriteFrame > 2)
            {
                trackedPosition = default;
                return false;
            }
            trackedPosition = _lastWrittenPos;
            return true;
        }

        // [207차 P1] 자가 치유 바인딩 코어 — 매 프레임 실제 이동시키는 카메라(실렌더 카메라)를 참조 삼인조
        //   (_camera/_cameraTransform/FollowCamera 정적 :62)의 단일 진실원으로 동기화하는 순수 판정부.
        //   변경 시에만 할당한다(매 프레임 재할당 금지 — 프레임 예산 보호). 목적: 어떤 경로로 카메라가
        //   생성·잔존했든(Awake 폴백 생성, TestTerritoryCombatSetup 원점 생성, 세션 잔존 등) 조준의 단일
        //   진실원이 "실렌더되는 카메라"로 고정된다. Awake 바인딩 경로는 초기값 제공용으로 무손상 유지.
        //   순수 함수로 분리한 이유: EditMode에서 다른 카메라 인스턴스가 끼어 있어도 실렌더 카메라로
        //   수렴함을 직접 호출로 검증하기 위함(BowAimAlignmentTests 계약 소스핀 — [207차 P1]).
        /// <returns>할당(변경)이 실제 일어났으면 true — 호출부가 _camera 필드를 갱신하는 근거.</returns>
        public static bool SyncFollowBindingsToRendered(Camera renderedCamera, Camera currentBound, out Camera syncedCamera)
        {
            syncedCamera = currentBound;
            if (renderedCamera == null) return false;   // 이동 대상에 카메라 컴포넌트 부재 — 기존 바인딩 유지
            if (ReferenceEquals(currentBound, renderedCamera)
                && ReferenceEquals(FollowCamera, renderedCamera)) return false;   // 변경 없음 — 재할당 금지
            FollowCamera = renderedCamera;
            syncedCamera = renderedCamera;
            return true;
        }

        // [207차 P1] 조준 카메라 유효성 1차 게이트 상수 — 플레이어↔조준 후보 카메라 최대 허용 거리(m).
        //   실렌더 팔로우 카메라는 오빗 반경 11m(휠 줌 상한 CamDistanceMax=30m)를 벗어나지 않으므로 그
        //   2배인 60m를 상한으로 삼는다. 세션 잔존/원점 매몰 카메라(y=-0.08로 지형 아래 매몰된 P0 실측
        //   사례 — camId -2578이 조준을 원점 고정시킨 결함)는 플레이어와 비정상적으로 떨어진 위치에서
        //   발견되면 이 거리 게이트로 기각된다. y 좌표 기반 판정은 실내 씬(본 지형 y≈42 아래의 정상
        //   렌더) 오탐 여지가 있어 거리 기반 1차 선별로 한다.
        public const float AimCameraPlausibleDistance = 60f;

        /// <summary>[207차 P1 → 214차 P2 갱신 → 237차 P1a] 조준 카메라 유효성 가드 — 조준 솔버에 넘기기 전 후보 카메라의 성립 조건을
        /// 검증하는 순수 판정부. ①파괴(fake-null 포함)/부재 ②컴포넌트 비활성화(enabled=false)
        /// ③계층 비활성화(activeInHierarchy=false) ④플레이어와 거리 > AimCameraPlausibleDistance(60m)
        /// ⑤[214차 P2] 월드 원점 매몰(위치 sqrMagnitude < 0.25f — 원점 반경 0.5m)
        /// 중 하나라도 해당하면 불합격(false). 원점 매몰/세션 잔존 카메라가 조준 단일 진실원을 탈취해
        /// 화살이 항상 플레이어→원점 방향으로 발사되던 P0 결함의 재발 차단용. ⑤는 계층상 살아있어도
        /// 조준 진실원 부적격인 원점 매몰 카메라의 방어선 — 플레이어가 원점 근처(11-28 실측 ~8m)면 60m
        /// 거리 규칙만으로는 통과되던 무력화 사례의 보강(60m 규칙과 병존). PlayerCombat.
        /// ResolveBowAimCamera가 FollowCamera→Camera.main 순으로 소비하고, 둘 다 불합격이면 기존 동작
        /// (null 반환 → 발사 취소 경로)으로 폴백한다. 순수 함수 — EditMode 계약테스트에서 플레이모드
        /// 없이 직접 호출로 검증 가능. [237차 P1a] 판정 본체를 EvaluateAimCamera 평가기로 위임 —
        /// 시그니처·판정 결과 무변경(기각 사유 진단은 평가기의 사유 토큰이 담당).</summary>
        public static bool IsPlausibleAimCamera(Camera c, Transform player)
        {
            return EvaluateAimCamera(c, player).plausible;   // [237차 P1a] 동작 무변경 — 평가기 단일 진실원 위임
        }

        // [237차 P1a] 조준 카메라 평가기 — 판정(부울)과 기각 사유 토큰을 동시 산출하는 단일 진실원.
        // 조건 평가 순서·판정 결과는 종전 판정부와 완전 동일(무변경)이며, 사유 토큰은 PlayerCombat 경고의
        // 진단 강화용으로만 소비된다('어떤 조건'에서 기각됐는지 로그 한 줄로 판독 — 오타진 원인 미확정 해소).
        internal static (bool plausible, string reason) EvaluateAimCamera(Camera c, Transform player)
        {
            if (c == null || player == null) return (false, "null");      // 파괴/부재 — Unity null 연산자로 fake-null 일괄 처리
            // 동치 보존: isActiveAndEnabled ≡ enabled && activeInHierarchy — 기존 조건(rejected 케이스 집합)과 완전 동치, IsPlausibleAimCamera 동작 무변경(사유 분해도만 향상).
            if (!c.enabled) return (false, "component-disabled");                       // 컴포넌트 비활성화
            if (!c.gameObject.activeInHierarchy) return (false, "hierarchy-inactive");  // 계층 비활성화
            // [214차 P2] 원점 매몰 카메라 기각 — 활성·근거리라도 조준 원점(0,0,0)을 가진 카메라는 부적격.
            // (11-28 로그: camPos=(0,0,0)·camId=-2552가 조준을 원점 고정 — 거리 규칙 병존 방어선.)
            if (c.transform.position.sqrMagnitude < 0.25f) return (false, "origin-embedded");
            float distance = Vector3.Distance(c.transform.position, player.position);
            if (distance > AimCameraPlausibleDistance)
                return (false, $"distance={distance:F1}m>{AimCameraPlausibleDistance}m");
            return (true, "plausible");
        }

        // [237차 P1a] 기각 사유 토큰 → 진단 서술 변환 — 경고 로그의 '사유=' 필드 서식 담당(판정 로직 무관,
        // 서술 전용 헬퍼). 거리 기각은 거리값이 섞인 동적 토큰이므로 접두사 정합으로 분류하고, 미지 토큰은
        // 원문 전달(미래 분기 추가 시 서술 누락 없음).
        internal static string DescribeAimCameraFailure(string reason)
        {
            if (string.IsNullOrEmpty(reason)) return "사유 없음";
            if (reason == "plausible") return "합격(plausible)";
            if (reason.StartsWith("distance=", System.StringComparison.Ordinal))
                return $"허용 거리 초과({reason})";
            switch (reason)
            {
                case "null": return "파괴/부재(null)";
                case "component-disabled": return "컴포넌트 비활성화(enabled=false)";
                case "hierarchy-inactive": return "계층 비활성화(activeInHierarchy=false)";
                case "origin-embedded": return "월드 원점 매몰(반경 0.5m)";
                default: return reason;
            }
        }

        private Vector3 _moveDirection;
        private float _verticalVelocity;
        private float _currentSpeed;
        private bool _isGrounded;

        // 이동 가속/감속 평활 속도 — 0↔5m/s 즉발 전환 제거(Idle↔Walk↔Run 애니 사이클 급전환·클립 재시작 방지).
        // 가속 12m/s², 감속 18m/s²로 평면 속도만 램프 (방향은 즉시 반영 — 조작감 유지).
        private float _smoothedPlanarSpeed;

        // [80차] 플레이어 넉백 임펄스 — PlayerHealth.KnockbackRequested 구독(몬스터 근접 타격 시 피격 방향으로
        // 감속 커브 이동). 즉시 Move(텔레포트 튐) 대신 MovePlayer에서 매 프레임 가산해 자연스럽게 밀려난다.
        private const float KnockbackDuration = 0.25f;      // 임펄스 지속(초) — 선형 감속
        private const float KnockbackSpeedPerForce = 4f;    // 강도 1당 초기 속도(m/s) — 근접 2 → 8m/s → 총 ~1m 밀림
        private Vector3 _knockbackDir;
        private float _knockbackSpeed;
        private float _knockbackTimer;

        // ── Input System 키보드 참조 (W키 간헐 드랍 수정: 캐시 금지, 매 접근 즉시 조회) ──
        // 과거 `_keyboard = Keyboard.current`를 1회 캐시하면 Input System이 디바이스를
        // 재열거(장치 재연결/포커스 복귀 등)할 때 캐시 참조가 stale이 되어 isPressed가
        // 계속 false로 읽히는 클래식 이슈(걷다가 W가 안 들림 → 이동 정지 → Idle 전환)가 발생했다.
        // 캐시 없이 매번 Keyboard.current를 새로 읽는다. AddDevice 등 무리한 재생성은 하지 않는다.
        private static Keyboard CurrentKeyboard
        {
            get
            {
                var kb = Keyboard.current;
                if (kb != null) return kb;
                // 1회 재시도: 디바이스 목록을 직접 재열거해 Keyboard를 다시 찾는다 (재연결 직후 대비)
                var devices = InputSystem.devices;
                for (int i = 0; i < devices.Count; i++)
                {
                    if (devices[i] is Keyboard enumerated) return enumerated;
                }
                return null;
            }
        }

        // --- 스태미나 관련 ---
        private float _stamina;   // [P22-5] Stamina/MaxStamina 프로퍼티는 기존 존재(1619~1620행) — 게이지가 직접 사용
        private float _staminaEmptyTime = -10f;

        // --- 대쉬 관련 ---
        private bool _isDashing = false;

        // --- 속도 수정자 (BiomeEffectController 등에서 설정) ---
        private float _speedModifier = 1f;

        // --- 이동 잠금 (MountSystem 등에서 설정 — 탑승 중 PlayerMovement 이동 방지) ---
        // private bool _movementLocked = false;

        // --- 발소리 타이머 ---
        private float _footstepTimer = 0f;

        // --- 구르기 관련 ---
        private bool _isRolling = false;
        private Vector3 _rollDirection;
        private float _rollTimer = 0f;
        private float _lastRollTime = -10f;

        // [132차] 더블탭 달리기 래치 — 같은 방향키 더블탭 시 해당 인덱스 래치, 방향키를 떼면 해제.
        // (기존 더블탭=즉시 구르기를 달리기로 용도 변경. 스태미나 소모 없음.)
        private readonly bool[] _doubleTapRunLatched = new bool[4];
        // [132차] 방향키별 최근 누름 시각 — Shift+방향 구르기의 "가장 최근 방향" 판정용
        // (게임 시작 직후 오인 방지 위해 음수 초기화 — _lastKeyTime 선례 동일)
        private readonly float[] _lastDirectionPressTime = new float[] { -10f, -10f, -10f, -10f };

        // --- 점프 관련 (로컬 추적 — RigAnimationController의 CurrentState 타이밍 이슈 해결) ---
        private bool _isJumping = false;

        // --- T2B-3 착지 흡수 (공중→접지 전환 체감 완화 — 하드 텔레포트/위치 스냅 없이) ---
        private bool _wasAirborne = false;        // 직전 프레임 공중 여부 (_isJumping || !_isGrounded)
        private float _airPeakFallSpeed = 0f;     // 공중 중 최대 낙하속도(m/s) — 강착지 판정용
        private float _landingDampTimer = 0f;     // 착지 직후 가속 램프 완화 지속시간

        // --- 더블탭 구르기 관련 ---
        private enum KeyDirection { Up, Down, Left, Right }
        // 게임 시작 직후 첫 키 입력이 더블탭으로 오인되지 않도록 음수로 초기화
        private float[] _lastKeyTime = new float[] { -10f, -10f, -10f, -10f };

        // ── DD5: WASD 입력 상태 에지 프로브 (Play 시작 120초 진단 창, 에지에서만 로그) ──
        // W키 간헐 드랍 검증용. isPressed를 순수 폴링해 상승/하강 에지에서만 1줄 출력
        // (홀드 중엔 무출력 → 스팸 방지). try-catch 없음, 동작 변경 없음.
        private const float InputProbeDuration = 120f;
        private float _inputProbeStartTime = -1f;
        private bool _inputProbeActive = false;
        private readonly bool[] _probePrevWASD = new bool[4];          // 이전 프레임 W/A/S/D 상태
        private readonly int[] _probeDownCount = new int[4];           // 상승 에지(down) 횟수
        private readonly int[] _probeUpCount = new int[4];             // 하강 에지(up) 횟수
        private readonly float[] _probePressStartTime = new float[4];  // 현재 홀드 시작 시각
        private readonly float[] _probeMaxHold = new float[4];         // 최대 홀드 시간(초)
        private static readonly string[] ProbeKeyNames = { "W", "A", "S", "D" };

        // --- 은신 관련 (Phase 34) ---
        private bool _stealthToggleHeld = false; // C 키 홀드 상태 추적

        // 웅크림(LeftCtrl 토글) / 수영(수면 근처 부유) 상태
        private bool _isCrouching = false;
        private bool _crouchToggleHeld = false;  // LeftCtrl 상승엣지 추적
        private bool _isSwimming = false;        // 수면 근처 부유 상태

        // --- 카메라 효과 관련 ---
        private float _defaultFOV;
        private float _dashFOVMultiplier = 1.1f; // 10% 줌아웃
        private float _cameraShakeTimer = 0f;
        private float _cameraShakeDuration = 0f;
        private float _cameraShakeIntensity = 0f;
        // [253차 P-A1] 구 스폰 포즈 복원 필드(바인드 시점 캡처 → 매 프레임 localPosition 복원) 폐기.
        //   근거(252차 실측 3점 일치 — 본 필드 소비부 HandleCameraShake가 유일한 모순 없는 기록자):
        //   ①[BowAim] 67발 전수 camPos 동결(스폰 포즈/원점) — HandleCameraShake가 Update 위상에서 매 프레임
        //     바인드 시점 값으로 position만 되돌려 같은 프레임 조준이 오염값을 소비.
        //   ②[CameraWriterAudit] PM LateUpdate 대입 직후 다음 프레임 진입 시 position만 (0,0,0) 리셋,
        //     rotation 생존 — localPosition 대입은 rotation을 건드리지 않고, LateUpdate가 덮어쓴 추적값을
        //     다음 프레임 Update에서 스폰 포즈로 되돌리므로 진입 값이 리셋돼 보인다.
        //   ③렌더는 정상 추적 — 실제 렌더 직전 LateUpdate에서 ApplyFollowCamera가 재기록하므로 화면은 정상.
        //   카메라는 루트(SetParent(null) 후 localPosition==position)라 좌표계 불일치 이슈도 없다.
        //   셰이크는 아래 additive 월드 오프셋(_cameraShakeLastOffset)으로 대체 — CombatCameraEffects
        //   80-P5 additive 선례(팔로우 출력 위 strip+얹기)와 동일 패턴.
        private Vector3 _cameraShakeLastOffset;   // [253차 P-A1] 직전 프레임 셰이크 오프셋(strip용 — 월드 additive)

        // Rig animation
        private RigAnimationController _rigAnim;

        // Procedural animation (PlayerModel 자식에 있음)
        private ProceduralAnimationController _proceduralAnim;

        // AA3: 접지감용 동적 블롭 섀도우 (Start에서 1회 GetOrAdd 부착)
        private BlobShadow _blobShadow;

        // 저장된 CharacterController 초기 높이 (구르기 복원용)
        private float _originalControllerHeight = 2f;

        // --- 월드 경계 클램프 (지형 ±1600m 확장, 안쪽 10m 마진) ---
        private const float WorldBound = 1590f;

        private void Awake()
                {
                    _controller = GetComponent<CharacterController>();
                    if (_controller == null)
                    {
                        Debug.LogError("[PlayerMovement] CharacterController가 필요합니다!");
                        return; // CharacterController 없이 진행 불가
                    }
            
                    // CRITICAL: Disable CC first to prevent falling before position is locked
                    _controller.enabled = false;
            
                    _originalControllerHeight = _controller.height;

                    // RigAnimationController 찾기 (PlayerPlaceholder에서 Awake로 이미 추가됨)
                    // 자동 부착 금지(2026-09-05 정책) — 씬에 명시 배치된 경우만 사용
                    _rigAnim = GetComponent<RigAnimationController>();

                    // 메인 카메라 찾기 — [207차 P1] 취득 체인(Camera.main → anyCamera 태그 부여 → 신규 생성)을
                    // BindFollowCameraFromScene으로 추출해 Awake 초기 바인딩과 ApplyFollowCamera 자가 치유
                    // 재바인딩이 동일한 체인을 공유한다(중복 신설 금지 — 동작 무손상).
                    BindFollowCameraFromScene();

                    // W키 드랍 수정: 키보드 참조 캐시 제거 — 모든 접근은 CurrentKeyboard 즉시 조회로 대체
                    _stamina = _maxStamina;

                    // PlayerModel 자식에서 ProceduralAnimationController 찾기
                    _proceduralAnim = GetComponentInChildren<ProceduralAnimationController>();
                    if (_proceduralAnim == null)
                    {
                        Transform model = transform.Find("PlayerModel");
                        if (model != null)
                            _proceduralAnim = model.GetComponent<ProceduralAnimationController>();
                    }

                    // [2026-09-22 뉴럴 애니 제거] Neural/Hybrid 획득 경로 퇴역 — Player_AC(HumanoidClipDriver) 단일 경로.

                    // 스폰 위치 적용 (PlayerSpawnConfig에서 읽어옴 — 테스트씬과 MainScene 동기화)
                    Vector3 spawnPos = PlayerSpawnConfig.SpawnPosition;
                    // 지형(Ground_Inner) 표면 위에 스폰. TerrainGenerator로 실제 지표면 높이 계산.
                    // CollisionFloor 없이 지형 MeshCollider(+ClampToGround)가 플레이어를 고정한다.
                    float spawnGroundY = spawnPos.y;
                    try
                    {
                        // 지형 높이(세계 y). Ground y=1 + 지형 굴곡(GetHeightAt은 0~0.5)
                        spawnGroundY = ProjectName.Systems.TerrainGenerator.GetHeightAt(spawnPos.x, spawnPos.z, ProjectName.Core.Data.BiomeType.Plains, 42) + 1f;
                    }
                    catch (System.Exception) { /* 기본값 유지 */ }
                    // 지형 표면 위에 캡슐 중심(height/2=1.0)을 두어 바닥이 지면에 닿게 스폰
                    transform.position = new Vector3(spawnPos.x, spawnGroundY + 1.0f, spawnPos.z);
            
                    // CRITICAL: Re-enable CC after position is finalized
                    _controller.enabled = true;
                    // NOTE: _controller.Move(down*0.2f)는 스폰 직후 플레이어를 CollisionFloor 표면보다
                    //       아래(2.80 < 3.0)로 밀어 CharacterController가 바닥을 통과해 SafetyFloor로
                    //       추락하게 만드는 범인이었음. 제거한다. ClampToGround가 표면을 유지한다.

                    // 스폰 직후 지면 콜라이더 존재 + Raycast 감지 여부를 로그 (추락 원인 파악)
                    bool cfGrab = Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down,
                        out RaycastHit _cHit, 5f, ~0, QueryTriggerInteraction.Ignore);
                    Debug.Log($"[PlayerMovement] 스폰 후 지면 Raycast 존재={cfGrab} 대상={(cfGrab ? _cHit.collider?.gameObject.name : "없음")} 플레이어y={transform.position.y:F2}");
        }

        /// <summary>
        /// AA3: 플레이어 동적 접촉 그림자(BlobShadow) 1회 부착(GetOrAdd).
        /// BlobShadow(같은 폴더 Assets/Scripts/Systems/BlobShadow.cs)는 자체 Start에서
        /// 런타임 생성되고 LateUpdate에서 GetHeightAt + GROUND_BASE(1f)로 지면을 추적하므로
        /// 플레이어 GameObject에만 부착하면 발밑에 고정 접지 그림자가 따라다닌다.
        /// 크기/알파는 컴포넌트 내장 상수(반경 0.8m, 알파 0.35)를 사용한다 — 외부 API 없음.
        /// 부착 실패 시 경고 1회만 남기고 Play를 중단하지 않는다(회귀 방지).
        /// </summary>
        private void Start()
        {
            try
            {
                _blobShadow = GetComponent<BlobShadow>();          // GetOrAdd — 중복 부착 방지
                if (_blobShadow == null)
                    _blobShadow = gameObject.AddComponent<BlobShadow>();
                if (_blobShadow != null)
                {
                    _blobShadow.enabled = true;
                    Debug.Log("[PlayerMovement] ✅ BlobShadow 동적 부착 완료 (발밑 접지 그림자, 내장 r=0.8/α=0.35)");
                }
            }
            catch (System.Exception e)
            {
                // 그림자 부재는 치명적이지 않다 — 경고 후 그림자 없이 계속 진행
                Debug.LogWarning($"[PlayerMovement] BlobShadow 부착 실패 — 그림자 없이 계속: {e.Message}");
                _blobShadow = null;
            }
        }

        // ═══════════════ [80차] 플레이어 넉백 ═══════════════
        private void OnEnable()
        {
            ProjectName.Core.PlayerHealth.KnockbackRequested += HandleKnockbackRequested;
        }

        private void OnDisable()
        {
            ProjectName.Core.PlayerHealth.KnockbackRequested -= HandleKnockbackRequested;
        }

        /// <summary>[80차] 넉백 임펄스 주입 — PlayerHealth.KnockbackRequested 이벤트에서 호출.
        /// 방향은 평면(x,z)만 사용, 강도는 KnockbackSpeedPerForce 배율로 초기 속도 환산.</summary>
        public void AddImpulse(Vector3 direction, float force)
        {
            if (direction.sqrMagnitude < 1e-6f || force <= 0f) return;
            Vector3 planar = new Vector3(direction.x, 0f, direction.z);
            if (planar.sqrMagnitude < 1e-6f) return;
            _knockbackDir = planar.normalized;
            _knockbackSpeed = force * KnockbackSpeedPerForce;
            _knockbackTimer = KnockbackDuration;
        }

        private void HandleKnockbackRequested(Vector3 direction, float force)
        {
            if (_controller == null) return;   // 초기화 전 이벤트 — 무시(다음 타격부터 적용)
            AddImpulse(direction, force);
        }

        /// <summary>[80차] 넉백 타이머 감소 — 선형 감속(뒤로 밀리다 멈춤). 0 도달 시 속도 소멸.</summary>
        private void TickKnockback(float dt)
        {
            if (_knockbackTimer <= 0f) return;
            _knockbackTimer -= dt;
            if (_knockbackTimer <= 0f)
            {
                _knockbackTimer = 0f;
                _knockbackSpeed = 0f;
            }
        }

        private void Update()
        {
            // DD5: WASD 입력 에지 프로브 (Play 시작 120초 동안만 — 진단 전용, 동작 변경 없음)
            UpdateInputProbe();

            // 카메라 보정: 메인 카메라가 항상 플레이어를 내려다보게 강제 (3인칭 시점).
            // Cinemachine vcam의 Follow/LookAt이 배치/런타임에 제대로 안 먹혀 카메라가 수평(0,0,0)으로
            // 떠 있어 발밑 지형이 안 보이던 원인 해결. 매 프레임 플레이어를 lookAt한다.
            HandleCameraInput();
            CamForwardProbe();
            WatchAndFixGround();

            // ApplyGravity()를 먼저 호출하여 _isGrounded를 최신 상태로 유지
            ApplyGravity();

            HandleMovement();
            HandleRoll();
            HandleJump();
            HandleStamina();
            MovePlayer();
            HandleSwimming(); // 수영 판정 + 부유 보정 (중력/이동/접지 적용 후)
            HandleInteraction(); // C16-02: E 키 상호작용
            TickBridgePendingWatchdog();   // [96차 F2] 브리지 안전망 — 패널 소유 미확인 정지 15s 초과 자동 재개(누락 경로 회복).
            HandleCameraShake();
            HandleDashCameraEffect();

            // Phase 8.3: 발소리 (땅에 닿고 이동 중)
            HandleFootstepSound();

            // Phase 34: 은신 입력 처리
            HandleStealthInput();

            // 웅크림 입력 처리 (LeftCtrl 상승엣지 토글)
            HandleCrouchInput();

            // Phase 34: 은신 중 암살 가능 체크 (StealthSystem으로 위임)
            // Phase 34: 은신 상태에서 속도 제한은 HandleMovement()에서 직접 적용 (_walkSpeed * 0.5f)
        }

        /// <summary>
        /// DD5: WASD 입력 상태 에지 프로브 — Play 시작 120초 동안만 활성.
        /// 매 프레임 isPressed를 폴링해 상승/하강 에지에서만 1줄 로그 (홀드 중엔 무출력).
        /// 형식: [InputProbe] t=12.3s W=down (전체상태 W=1 A=0 S=0 D=0)
        /// 120초 경과 후 키별 down/up 횟수와 최대 홀드 시간 요약 1줄 출력 후 종료.
        /// </summary>
        private void UpdateInputProbe()
        {
            // 최초 호출에서 진단 창 시작 시각 기록
            if (_inputProbeStartTime < 0f)
            {
                _inputProbeStartTime = Time.time;
                _inputProbeActive = true;
                Debug.Log("[InputProbe] 시작 — 120초간 WASD 에지 로깅 (down/up 순간에만 출력)");
            }

            float t = Time.time - _inputProbeStartTime;

            // 진단 창 종료 → 요약 1줄 출력 후 영구 비활성
            if (t > InputProbeDuration)
            {
                if (_inputProbeActive)
                {
                    _inputProbeActive = false;
                    // 120초 시점에 아직 홀드 중인 키의 홀드 시간도 최대값에 반영
                    for (int i = 0; i < 4; i++)
                    {
                        if (_probePrevWASD[i])
                        {
                            float hold = Time.time - _probePressStartTime[i];
                            if (hold > _probeMaxHold[i]) _probeMaxHold[i] = hold;
                        }
                    }
                    Debug.Log($"[InputProbe] 종료 — W down={_probeDownCount[0]}/up={_probeUpCount[0]} 최대홀드={_probeMaxHold[0]:F2}s, " +
                              $"A down={_probeDownCount[1]}/up={_probeUpCount[1]} 최대홀드={_probeMaxHold[1]:F2}s, " +
                              $"S down={_probeDownCount[2]}/up={_probeUpCount[2]} 최대홀드={_probeMaxHold[2]:F2}s, " +
                              $"D down={_probeDownCount[3]}/up={_probeUpCount[3]} 최대홀드={_probeMaxHold[3]:F2}s");
                }
                return;
            }

            var kb = CurrentKeyboard;
            if (kb == null) return;

            bool wNow = kb.wKey.isPressed;
            bool aNow = kb.aKey.isPressed;
            bool sNow = kb.sKey.isPressed;
            bool dNow = kb.dKey.isPressed;
            bool[] now = { wNow, aNow, sNow, dNow };

            for (int i = 0; i < 4; i++)
            {
                if (now[i] && !_probePrevWASD[i])
                {
                    // 상승 에지 (down)
                    _probeDownCount[i]++;
                    _probePressStartTime[i] = Time.time;
                    Debug.Log($"[InputProbe] t={t:F1}s {ProbeKeyNames[i]}=down (전체상태 W={(wNow ? 1 : 0)} A={(aNow ? 1 : 0)} S={(sNow ? 1 : 0)} D={(dNow ? 1 : 0)})");
                }
                else if (!now[i] && _probePrevWASD[i])
                {
                    // 하강 에지 (up)
                    _probeUpCount[i]++;
                    float hold = Time.time - _probePressStartTime[i];
                    if (hold > _probeMaxHold[i]) _probeMaxHold[i] = hold;
                    Debug.Log($"[InputProbe] t={t:F1}s {ProbeKeyNames[i]}=up (전체상태 W={(wNow ? 1 : 0)} A={(aNow ? 1 : 0)} S={(sNow ? 1 : 0)} D={(dNow ? 1 : 0)})");
                }
                _probePrevWASD[i] = now[i];
            }
        }

        /// <summary>LateUpdate: 모든 스크립트/Cinemachine 이후에 카메라를 최종 적용 — 플레이어 추적 보장.</summary>
        private void LateUpdate()
        {
            ApplyFollowCamera();
        }

        /// <summary>
        /// Phase 34: C 키 입력 → StealthSystem.ToggleStealth() 호출
        /// </summary>
        private void HandleStealthInput()
        {
            var kb = CurrentKeyboard;
            if (kb == null) return;

            // C 키 누름/뗌 토글 (상승엣지)
            bool cPressed = kb.cKey.isPressed;

            if (cPressed && !_stealthToggleHeld)
            {
                _stealthToggleHeld = true;
                if (StealthSystem.Instance != null)
                    StealthSystem.Instance.ToggleStealth();
            }
            else if (!cPressed && _stealthToggleHeld)
            {
                _stealthToggleHeld = false;
            }
        }

        /// <summary>
        /// 웅크림 입력: LeftCtrl 상승엣지(누를 때) → 웅크림 토글.
        /// 은신(HandleStealthInput)이 C 키 상승엣지를 사용하므로 키 충돌 없음.
        /// </summary>
        private void HandleCrouchInput()
        {
            var kb = CurrentKeyboard;
            if (kb == null) return;

            bool leftCtrlPressed = kb.leftCtrlKey.isPressed;
            if (leftCtrlPressed && !_crouchToggleHeld)
            {
                _crouchToggleHeld = true;
                _isCrouching = !_isCrouching;
            }
            else if (!leftCtrlPressed && _crouchToggleHeld)
            {
                _crouchToggleHeld = false;
            }
        }

        /// <summary>
        /// 수영 판정 + 부유 보정. Update 후반(중력/이동/접지 적용 후)에 호출.
        /// 수면 근처(pos.y+0.4 < 수면 && pos.y+1.2 > 수면-1.5)에 몸이 잠기면 수영 상태로
        /// 판정하고, 수면 아래 0.7m 높이에 떠 있도록 y를 보정한다(바닥이 더 높으면 바닥 우선).
        /// </summary>
        private void HandleSwimming()
        {
            if (_controller == null) return;

            Vector3 pos = transform.position;
            float surfaceY = NearestWaterSurfaceY(pos);

            // 수영 판정: 수면 근처 밴드(수면 위로 튀지 않고, 수면 아래 1.5m+1.2m 이내)
            _isSwimming = surfaceY != float.MinValue
                && pos.y + 0.4f < surfaceY
                && (pos.y + 1.2f) > surfaceY - 1.5f;

            if (!_isSwimming) { PlayerStatusEffectSystem.SetWet(false); return; }   // [63-B] 수영 이탈 — 젖음 해제

            PlayerStatusEffectSystem.Extinguish();   // [63-B] 물 접촉 — 화상 즉시 해제(현실감 계약)
            PlayerStatusEffectSystem.SetWet(true);

            // 부유 보정: y = Max(바닥, 수면 - 0.7) — 수면 위로 튀지 않게 하고 바닥 파묻힘도 방지
            float bottomCenterY;
            try
            {
                bottomCenterY = 1f + ProjectName.Systems.TerrainGenerator.GetHeightAt(
                    pos.x, pos.z, ProjectName.Core.Data.BiomeType.Plains, 42)
                    + _controller.height * 0.5f;
            }
            catch (System.Exception) { bottomCenterY = pos.y; }

            float swimY = Mathf.Max(bottomCenterY, surfaceY - 0.7f);
            if (!Mathf.Approximately(pos.y, swimY))
            {
                transform.position = new Vector3(pos.x, swimY, pos.z);
                _verticalVelocity = -2f;         // 하강속도 누적 방지(출수 시 급강하 방지)
                _moveDirection.y = _verticalVelocity;
                _isGrounded = false;             // 부유 중 — 접지 상태 아님
            }
        }

        /// <summary>
        /// 주어진 위치에서 가장 가까운 물 표면 y 반환. 호수(중심 거리 < radius*1.05)와
        /// 강(마스크 > 0.5)을 모두 검사하며, 물이 없으면 float.MinValue.
        /// NOTE: TerrainGenerator.LakesOrNull은 재귀 가드 프로퍼티로 런타임(생성 완료 후) 읽기 안전.
        /// </summary>
        private float NearestWaterSurfaceY(Vector3 pos)
        {
            float best = float.MinValue;

            var lakes = ProjectName.Systems.TerrainGenerator.LakesOrNull;
            if (lakes != null)
            {
                for (int i = 0; i < lakes.Count; i++)
                {
                    var lake = lakes[i];
                    float dx = pos.x - lake.center.x;
                    float dz = pos.z - lake.center.z;
                    float r = lake.radius * 1.05f;
                    if (dx * dx + dz * dz < r * r && lake.waterLevel > best)
                        best = lake.waterLevel;
                }
            }

            if (ProjectName.Systems.TerrainGenerator.GetRiverMask(pos.x, pos.z) > 0.5f)
            {
                float riverY = ProjectName.Systems.TerrainGenerator.GetRiverSurfaceY(pos.x, pos.z);
                if (riverY > best) best = riverY;
            }

            return best;
        }

        /// <summary>
        /// C16-02: E 키 입력 감지 → 근처 Bed 찾기 → 상호작용
        /// </summary>
        private void HandleInteraction()
        {
            var kb = CurrentKeyboard;
            if (kb == null) return;

            // E 키 (wasPressedThisFrame: 눌린 순간만 반응)
            if (kb.eKey.wasPressedThisFrame)
            {
                // 탑승 중에는 상호작용 무시 (HorseMountSystem에서 하차 처리) — [206차] 게이트 통일
                if (HorseMountSystem.IsMounted)
                    return;

                // Physics.OverlapSphere로 주변 Bed 검색
                Collider[] hits = Physics.OverlapSphere(transform.position, _interactionRadius, _interactableLayers);

                foreach (var hit in hits)
                {
                    Bed bed = hit.GetComponent<Bed>();
                    if (bed != null)
                    {
                        bed.OnInteract();
                        return; // 첫 번째 Bed만 상호작용
                    }
                }
            }

            // [U8 배선→P13] F 키 — 병사 상호작용 (통합 상호작용 창, UTK — 정보창은 창 내 '병사 정보보기')
            // PlayerMovement(Systems)는 UI 어셈블리 참조 불가 → SoldierInteractBridge 이벤트 경유.
            if (kb.fKey.wasPressedThisFrame)
            {
                Collider[] hits = Physics.OverlapSphere(transform.position, _interactionRadius, _interactableLayers);
                GuardPlaceholder nearest = null;
                float nearestDist = float.MaxValue;
                int guardHits = 0;   // [253차 P-C] 근처병사 판정 수 — 진단 로그용
                foreach (var hit in hits)
                {
                    var guard = hit.GetComponentInParent<GuardPlaceholder>();
                    if (guard != null && guard.IsAlive)
                    {
                        guardHits++;   // [253차 P-C]
                        float d = Vector3.Distance(transform.position, guard.transform.position);
                        if (d < nearestDist) { nearestDist = d; nearest = guard; }
                    }
                }
                // [253차 P-C] F키 진입 선심 — 무응답 보고(로그 0건) 국소화: 진입·스캔 규모 고정.
                Debug.Log("[253차][F키] pressed — 근처병사=" + guardHits + " hits=" + hits.Length);
                if (nearest != null)
                {
                    // [253차 P-C] 병사 발견 선심 — 발견 경로 로그 부재(스펙 §C) 보완.
                    Debug.Log("[253차][F키] 병사 발견 — " + nearest.name + " dist=" + nearestDist.ToString("F2"));
                    // [252차] F키(병사 근처) = 피그마 315:138 원형 상호작용창(SoldierInteractUTK) 직접 개방 —
                    //   사용자 지시: 병사 옆에 원형 상호작용창이 직접 부착해야 한다. RaiseInteract 브리지 →
                    //   SoldierInteractUTK.Open(guard) — 기본 상태(6메뉴 전체)로 개방(아이템 모드는 창 내 버튼 경로).
                    //   아군/적병사 구분 없이 동일 원형창(창 내부 IsAlly 2분기 유지). 병사 옆 앵커 부착은
                    //   SoldierInteractUTK 측 [252차] 앵커 경로 담당.
                    SoldierInteractBridge.RaiseInteract(nearest);
                }
                else
                {
                    // [69차 P2] 병사 미발견 → 영주(InvadedLordEncounter) 감지 — 월드 씬에서도 F키로 영주 패널 개방(좌클릭 패널과 통일).
                    //   NPC 감지보다 영주 우선(영주>NPC). Systems 동일 어셈블리 → 직접 참조.
                    InvadedLordEncounter encounter = null;
                    float lordBestDist = float.MaxValue;
                    foreach (var hit in hits)
                    {
                        var lordHit = hit.GetComponentInParent<InvadedLordEncounter>();
                        if (lordHit == null) continue;
                        float d = Vector3.Distance(transform.position, lordHit.transform.position);
                        if (d < lordBestDist) { lordBestDist = d; encounter = lordHit; }
                    }

                    // [125차 후속8] 아레나 베팅 관리인(ArenaBetManager) 감지 — 병사>영주 다음 순위로
                    //   F키 패널 개방(좌클릭 라우팅과 동일 InteractionPanelUTK 아레나 패널 — 피그마 261:3).
                    //   Systems 동일 어셈블리 → 직접 참조(리플렉션 불필요). 기존 hits 재사용 — 최근접 선택.
                    ArenaBetManager arenaManager = null;
                    float arenaBestDist = float.MaxValue;
                    foreach (var hit in hits)
                    {
                        var arenaHit = hit.GetComponentInParent<ArenaBetManager>();
                        if (arenaHit == null) continue;
                        float d = Vector3.Distance(transform.position, arenaHit.transform.position);
                        if (d < arenaBestDist) { arenaBestDist = d; arenaManager = arenaHit; }
                    }

                    if (encounter != null)
                    {
                        SoldierInteractBridge.RaiseTargetInteraction(
                            HoverTargetClassifier.TargetKind.Lord, encounter);
                    }
                    else if (arenaManager != null)   // [125차 후속8] 아레나 관리인 — 마을NPC/주민보다 선행
                    {
                        // InteractionPanelUTK 아레나 패널(대화하기/베팅하기) 개방 — SoldierInteractBridge 이벤트 경유.
                        SoldierInteractBridge.RaiseTargetInteraction(
                            HoverTargetClassifier.TargetKind.ArenaManager, arenaManager);
                        Debug.Log("[PlayerMovement] [125차 후속8] F키 — 아레나 베팅 관리인 패널 개방 요청");
                    }
                    else
                    {
                    // [64차 P3] 병사 미발견 시 NPC/영주(마을 NPC·영주 NPC — TerritoryNPCBehaviour) 감지 —
                    //   좌클릭 패널과 동일 대상을 F키로도 상호작용. Systems는 UI 참조 불가 → 리플렉션(Test_14/TerritoryManager 선례).
                    var npcType = System.Type.GetType("ProjectName.UI.TerritoryNPCBehaviour, ProjectName.UI");
                    bool villageNpcRaised = false;   // [89차 P4] P3 발화 여부 — 주민 스캔은 P3 미발화 시에만(우선순위 계약 유지)
                    if (npcType != null)
                    {
                        Component nearestNpc = null;
                        float npcBestDist = float.MaxValue;
                        foreach (var hit in hits)
                        {
                            var npc = hit.GetComponentInParent(npcType);
                            if (npc == null) continue;
                            float d = Vector3.Distance(transform.position, npc.transform.position);
                            if (d < npcBestDist) { npcBestDist = d; nearestNpc = npc; }
                        }
                        if (nearestNpc != null)
                        {
                            // [94차 F4] 마을NPC(TerritoryNPCBehaviour) — 배회 로직 없음(실측: TerritoryNPCSpawner
                            //   354행 정적 상호작용 전용 컴포넌트) → 정지 API 불요(로그만). 주민 정지는 아래
                            //   주민 분기 브리지(PauseTargetWanderForPanel) 담당.
                            // InteractionPanelUTK 구독 이벤트 경유 — NPC 패널(대화하기/상점 등) 개방.
                                // [116차 R2] 상점 NPC(ShopNPC) 분기 — 세금제안 패널 경로. 좌클릭(HoverTargetClassifier
                                //   .ClassifyAt→IsShopTerritoryNpc)과 동일 분류 단일소스. 기존 NPC 분기는 폴백 유지.
                                var fkeyNpcKind = HoverTargetClassifier.IsShopTerritoryNpc(nearestNpc.gameObject)
                                    ? HoverTargetClassifier.TargetKind.ShopNPC
                                    : HoverTargetClassifier.TargetKind.NPC;
                                SoldierInteractBridge.RaiseTargetInteraction(fkeyNpcKind, nearestNpc);
                            villageNpcRaised = true;
                        }
                    }

                    // [89차 P4] 마을 NPC(TerritoryNPCBehaviour) 미발견 → 마을 주민(NPCAmbientDialogue) 감지 —
                    //   우선순위 계약: 병사 > 영주 > 마을NPC > 주민. 동일 Systems 어셈블리 → 직접 참조(리플렉션 불필요),
                    //   기존 hits 재사용. kind는 64차 P3 좌클릭 패널과 동일 NPC — InteractionPanelUTK 대화하기 활성 경로.
                    if (!villageNpcRaised)
                    {
                        NPCAmbientDialogue nearestVillager = null;
                        float villagerBestDist = float.MaxValue;
                        foreach (var hit in hits)
                        {
                            var villager = hit.GetComponentInParent<NPCAmbientDialogue>();
                            if (villager == null) continue;
                            float d = Vector3.Distance(transform.position, villager.transform.position);
                            if (d < villagerBestDist) { villagerBestDist = d; nearestVillager = villager; }
                        }
                        if (nearestVillager != null)
                        {
                            // [94차 F4] F키 패널 개방 브리지 — 정지 API 호출 전달(즉시 정지 — 패널 개방 이벤트
                            //   전에 전달. 멱등 — InteractionPanelUTK 개방 경로와 중복 무해).
                            PauseTargetWanderForPanel(nearestVillager);
                            BridgePendingBegin(nearestVillager);   // [96차 F2] 브리지 안전망 — 정지 기록(개방 유실 대비).
                            SoldierInteractBridge.RaiseTargetInteraction(
                                HoverTargetClassifier.TargetKind.NPC, nearestVillager);
                            BridgePendingConfirm(nearestVillager);   // [96차 F2] 패널 소유 확인 — 소유 시 안전망 해제(패널 위임).
                        }
                        else
                        {
                            // [253차 P-C] 폴백 종단 선심 — 병사/영주/아레나/마을NPC/주민 전부 미발견 시 1행(무응답 국소화).
                            Debug.Log("[253차][F키] 대상 미발견 — 폴백 종료(병사/영주/아레나/마을NPC/주민 0건) hits=" + hits.Length);
                        }
                    }
                    } // [69차 P2] 영주 판정 else — NPC 블록은 영주 미발견 시에만 실행
                }
            }
        }

        /// <summary>
        /// [94차 F4] F키 패널 개방 브리지 — 정지 API 호출 전달(최소 변경). Systems 내 직접 캐스트로
        /// VillagerWanderer 접근(UI 어셈블리 경유 없이 즉시 정지). 주민=VillagerWanderer.PauseForDialogue
        /// 재사용(멱등 — '대화하기' 클릭 경로/InteractionPanelUTK 개방 경로와 중복 무해). 병사/영주는
        /// 기존 정지 체계 존재 — 호출 자체 없음(무간섭). 마을NPC는 배회 없음(실측) — 호출부 로그만.
        /// </summary>
        private static void PauseTargetWanderForPanel(NPCAmbientDialogue villager)
        {
            if (villager == null) return;
            var wanderer = villager.GetComponent<VillagerWanderer>();
            if (wanderer == null) return;
            wanderer.PauseForDialogue();
            Debug.Log($"[PlayerMovement] [94차 F4] F키 패널 개방 — 주민 {villager.DisplayName} 배회 정지 전달(PauseForDialogue)");
        }

        // ── [96차 F2] 브리지 안전망 — 패널 개방 이벤트 유실 대비 최후 방어(봉인 해소) ──

        /// <summary>[96차 F2] 브리지 안전망 타임아웃 — 정지 전달 후 패널 소유가 확인되지 않으면 이 시간(초)
        /// 경과 시 자동 재개+경고(스펙 결함 2 수리 3과 동일 15s 계약 — 어떤 누락 경로에도 회복).</summary>
        private const float BridgePendingTimeoutSeconds = 15f;
        private static NPCAmbientDialogue _bridgePendingVillager;   // 정지 전달 후 패널 소유 미확인 주민
        private static float _bridgePendingRealtime;                // 정지 전달 시각(realtime — timeScale 무관)

        /// <summary>[96차 F2] 브리지 정지 기록 — 패널이 소유를 확인할 때까지 안전망 감시 대상으로 등록.</summary>
        private static void BridgePendingBegin(NPCAmbientDialogue villager)
        {
            _bridgePendingVillager = villager;
            _bridgePendingRealtime = Time.realtimeSinceStartup;
        }

        /// <summary>[96차 F2] 패널 소유 확인 — Systems는 UI 어셈블리 참조 불가(64차 P3 리플렉션 선례).
        /// InteractionPanelUTK.IsHoldingPause 공용 게이트로 소유 이전을 확인 — 확인되면 브리지 안전망 해제
        /// (이후 재개는 패널 수렴/15s 안전망이 단일 담당 — 이중 강제 재개 경로 방지).</summary>
        private static void BridgePendingConfirm(NPCAmbientDialogue villager)
        {
            if (villager == null || _bridgePendingVillager == null) return;
            var panelType = System.Type.GetType("ProjectName.UI.Toolkit.InteractionPanelUTK, ProjectName.UI");
            var holder = panelType?.GetMethod("IsHoldingPause");
            if (holder != null && holder.Invoke(null, new object[] { villager }) is bool holding && holding)
                _bridgePendingVillager = null;   // 소유 이전 확인 — 패널 측 위임.
        }

        /// <summary>[96차 F2] 브리지 안전망 틱 — 미확인 정지 15s 초과 시 자동 재개+경고. 대화 소유권 가드 정합
        /// (대화 카메라 세션 중 강제 재개 금지 — 94차 위임 계약과 동일, 대화 중 주민 움직임 부작용 방지).</summary>
        private static void TickBridgePendingWatchdog()
        {
            if (_bridgePendingVillager == null) return;
            if (Time.realtimeSinceStartup - _bridgePendingRealtime < BridgePendingTimeoutSeconds) return;
            var pending = _bridgePendingVillager;
            _bridgePendingVillager = null;
            if (pending == null) return;   // 파괴 — 기록 해제만.
            if (DialogueCameraDirector.IsActive && DialogueCameraDirector.Target == pending) return;   // 대화 소유 — 강제 재개 금지.
            var wanderer = pending.GetComponent<VillagerWanderer>();
            if (wanderer == null) return;
            wanderer.ResumeAfterDialogue();
            Debug.LogWarning($"[PlayerMovement] [96차 F2] 브리지 안전망 — 패널 개방 미확인 {BridgePendingTimeoutSeconds:F0}s 경과 — 주민 {pending.DisplayName} 배회 강제 재개");
        }

        private void HandleMovement()
        {
            // [215차 P-M1] 탑승 중 WASD 이동 게이트 — Mount()의 PlayerMovement 전체 disable 제거([215차 P-M1])의
            //   대체 봉합. 말 이동은 MountLocomotion.Tick(HorseMountSystem Update mounted 분기)이 담당하고,
            //   카메라 팔로우(LateUpdate ApplyFollowCamera)는 무영향 — 이동 블록 선두 조건문만 봉합(Update 전체 return 금지,
            //   상호작용/스태미나 등 잔여 갱신 유지). 기존 3게이트(E침대·구르기·점프) 무손상.
            if (HorseMountSystem.IsMounted)
            {
                _moveDirection = Vector3.zero;   // 탑승 잔존 평면 관성 제거 — 부착 캡슐 슬라이드 방지
                return;
            }

            // [125차 후속27 R-B] 관전 세션 이동 차단 — 결투 중 플레이어는 관전자(아레나 밖 이탈 실측
            //   (-4.02,1.27,-24.09) 방지). 물리/중력은 유지하고 입력 이동만 차단한다.
            if (ArenaSpectatorCameraLock.Active)
            {
                _moveDirection = Vector3.zero;
                return;
            }

            // W키 드랍 수정: 캐시된 _keyboard 대신 매 프레임 즉시 조회 (stale 참조 차단)
            var kb = CurrentKeyboard;
            if (kb == null)
            {
                // 디바이스 부재 → 이동 입력 0 처리 (기존 null 가드 유지 + 관성 이동 방지)
                _moveDirection = Vector3.zero;
                return;
            }

            // 구르기 중에는 이동 입력을 새로운 방향으로 변경하지 않음
            if (_isRolling) return;

            float horizontal = 0;
            float vertical = 0;

            bool wPressed = kb.wKey.isPressed || kb.upArrowKey.isPressed;
            bool sPressed = kb.sKey.isPressed || kb.downArrowKey.isPressed;
            bool aPressed = kb.aKey.isPressed || kb.leftArrowKey.isPressed;
            bool dPressed = kb.dKey.isPressed || kb.rightArrowKey.isPressed;

            if (wPressed) vertical += 1;
            if (sPressed) vertical -= 1;
            if (aPressed) horizontal -= 1;
            if (dPressed) horizontal += 1;

            // 더블탭 감지 (구르기용)
            DetectDoubleTap();

            Vector3 inputDirection = new Vector3(horizontal, 0, vertical).normalized;

            if (inputDirection.magnitude > 0.1f && _cameraTransform != null)
            {
                Vector3 forward;
                Vector3 right;

                // 카메라가 위/아래를 보고 있으면(top-down), forward 대신 up 사용
                if (Mathf.Approximately(Mathf.Abs(_cameraTransform.forward.y), 1f))
                {
                    forward = _cameraTransform.up;
                    right = _cameraTransform.right;
                }
                else
                {
                    forward = _cameraTransform.forward;
                    right = _cameraTransform.right;
                }
                forward.y = 0;
                right.y = 0;
                forward.Normalize();
                right.Normalize();

                _moveDirection = (forward * vertical + right * horizontal).normalized;
            }
            else
            {
                _moveDirection = Vector3.zero;
            }

            // ── 마우스 커서 조준: 항상 커서가 가리키는 지면 지점을 바라봄 (탑다운 스트레이프 — Diablo/Hades 방식) ──
            // 이동 중에도 커서 방향 유지 → 걷기 애니와 독립적으로 몸이 커서를 따라 회전
            // T2B-1: 조준 회전이 실제로 개입한 프레임만 표시 — 개입 시 아래 이동 방향 회전은 건너뜀(충돌 방지)
            bool aimRotationApplied = false;
            {
                var aimMouse = UnityEngine.InputSystem.Mouse.current;
                var aimCamSource = _cameraTransform != null ? _cameraTransform : (Camera.main != null ? Camera.main.transform : null);
                if (aimMouse != null && aimCamSource != null)
                {
                    var aimCam = aimCamSource.GetComponent<Camera>();
                    if (aimCam != null)
                    {
                        var aimRay = aimCam.ScreenPointToRay(aimMouse.position.ReadValue());
                        var groundPlane = new Plane(Vector3.up, new Vector3(0f, transform.position.y, 0f));
                        if (groundPlane.Raycast(aimRay, out float aimEnter))
                        {
                            Vector3 aimPoint = aimRay.GetPoint(aimEnter);
                            Vector3 aimDir = aimPoint - transform.position;
                            aimDir.y = 0f;
                            if (aimDir.sqrMagnitude > 0.25f)
                            {
                                var aimRot = Quaternion.LookRotation(aimDir.normalized, Vector3.up);
                                transform.rotation = Quaternion.Slerp(transform.rotation, aimRot, CursorTurnSpeed * Time.deltaTime);
                                aimRotationApplied = true; // 조준 회전 개입 — 이동 방향 회전 생략 (기존 조준 동작 보존)
                            }
                        }
                    }
                }
            }

            // 걷기/달리기 — [132차] 달리기=WASD 더블탭 래치(Shift 홀드 폐지).
            // 대쉬 트리거는 이번 패치에 없음(대쉬 코드 잔존 — 별도 키 지정 대기).
            bool isMoving = _moveDirection.magnitude > 0.1f;
            bool runActive = IsDoubleTapRunActive && isMoving; // 더블탭 래치 + 실제 이동 중일 때만 달리기

            // T2B-1: 방향 전환 스무딩 — 조준 회전이 개입하지 않은 프레임에서만,
            // 이동 중 루트가 _moveDirection 방향으로 급격히 돌지 않고 부드럽게 회전하도록 Slerp.
            // (조준 중이면 위 커서 조준 Slerp가 우선 — 중복 회전/진동 방지. 구르기 중은 HandleRoll 소관.)
            if (!aimRotationApplied && isMoving && !_isRolling)
            {
                Vector3 moveDir = new Vector3(_moveDirection.x, 0f, _moveDirection.z); // y는 ApplyGravity의 vv — 제외
                if (moveDir.sqrMagnitude > 0.01f)
                {
                    var moveRot = Quaternion.LookRotation(moveDir.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, moveRot, MoveTurnSpeed * Time.deltaTime);
                }
            }

            if (runActive && isMoving)
            {
                _currentSpeed = _runSpeed;
                _isDashing = false; // [132차] 달리기는 대쉬 아님(_isDashing 경유 소모 경로 미사용)
                // [134차 F] 달리기 스태미나 소모 복원 — 더블탭 래치 활성 && 실제 이동 입력 중 초당
                //   _dashStaminaCost(20) 차감(기존 필드 주석 '초당 소모'와 정합). isMoving 게이트로
                //   서 있는 동안(입력 없음) 소모 없음. 회복(HandleStamina)과 경합 시 소모 20 > 회복 15로
                //   기존 구조상 자연스럽게 순소모(회복 로직 무수정).
                _stamina -= _dashStaminaCost * Time.deltaTime;
                if (_stamina <= 0f)
                {
                    _stamina = 0f;
                    _staminaEmptyTime = Time.time;   // 기존 고갈 계약(HandleStamina 고갈 분기와 동일 — 회복 딜레이 개시)
                    if (!PlayerStatusEffectSystem.HasEffect(StatusEffectId.Exhaustion))   // [63-B] 고갈 → 탈진 1회
                        PlayerStatusEffectSystem.AddEffect(StatusEffectId.Exhaustion, 20f);
                    for (int i = 0; i < _doubleTapRunLatched.Length; i++)
                        _doubleTapRunLatched[i] = false;   // 달리기 래치 해제 → 다음 프레임부터 보행 복귀
                    Debug.Log("[134차 F] 스태미나 고갈 — 달리기 해제");
                }
            }
            else
            {
                _currentSpeed = _walkSpeed;
                _isDashing = false;
            }

            // Phase 34: 은신 중 속도 50% 제한
            if (StealthSystem.Instance != null && StealthSystem.Instance.IsStealthed)
            {
                _currentSpeed = _walkSpeed * 0.5f;
                _isDashing = false; // 은신 중 대쉬 불가
            }

            // 웅크림 중 속도 50% (은신과 동일 패턴)
            if (_isCrouching)
            {
                _currentSpeed = _walkSpeed * 0.5f;
                _isDashing = false; // 웅크림 중 대쉬 불가
            }

            // 수영 중 속도 60% (웅크림과 중첩 시 곱연산)
            if (_isSwimming)
            {
                _currentSpeed *= 0.6f;
                _isDashing = false; // 수영 중 대쉬 불가
            }

            // 애니메이션 상태 업데이트
            if (_rigAnim != null)
            {
                // Jump 등 트리거 기반 상태는 로컬 _isJumping 추적으로 덮어쓰지 않음
                // (RigAnimationController.CurrentState는 코루틴 전환 중 지연되므로 로컬 추적 사용)
                if (_isJumping)
                    return;

                if (!isMoving)
                {
                    if (_rigAnim.CurrentState != AnimationState.Idle)
                        _rigAnim.SetState(AnimationState.Idle);
                    _rigAnim.CurrentSpeed = 0f;
                }
                else if (_isDashing)
                {
                    _rigAnim.CurrentSpeed = 1f; // Speed = 1 for Run blend
                    _rigAnim.SetState(AnimationState.Run);
                }
                else if (runActive) // [132차] 더블탭 달리기 래치 기준 Run 상태(Shift 홀드 폐지)
                {
                    _rigAnim.CurrentSpeed = 1f; // Speed = 1 for Run blend
                    _rigAnim.SetState(AnimationState.Run);
                }
                else
                {
                    _rigAnim.CurrentSpeed = 0.5f; // Speed = 0.5 for Walk blend
                    _rigAnim.SetState(AnimationState.Walk);
                }
            }
        }

        /// <summary>
        /// 더블탭 방향키 감지 — 같은 방향키를 _doubleTapTimeWindow 내에 두 번 누르면 달리기 래치
        /// ([132차] 기존 즉시 구르기 → 달리기로 용도 변경. 구르기는 Shift+방향으로 발화한다.)
        /// </summary>
        private void DetectDoubleTap()
        {
            var kb = CurrentKeyboard;
            if (kb == null) return;

            // [132차] 달리기 래치 갱신 — 해당 방향키를 떼면(isPressed 아님) 래치 해제.
            // 더블탭한 방향키를 계속 누르는 동안에만 달리기가 유지된다.
            for (int i = 0; i < _doubleTapRunLatched.Length; i++)
            {
                if (_doubleTapRunLatched[i] && !IsDirectionKeyHeld(kb, (KeyDirection)i))
                    _doubleTapRunLatched[i] = false;
            }

            // 각 키의 wasPressedThisFrame 확인
            if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)
                CheckDoubleTap(KeyDirection.Up);
            if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)
                CheckDoubleTap(KeyDirection.Down);
            if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
                CheckDoubleTap(KeyDirection.Left);
            if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
                CheckDoubleTap(KeyDirection.Right);
        }

        private void CheckDoubleTap(KeyDirection dir)
        {
            int idx = (int)dir;
            float now = Time.time;

            if (now - _lastKeyTime[idx] < _doubleTapTimeWindow)
            {
                // [132차] 더블탭 감지 → 달리기 래치 설정(기존: 즉시 구르기 — 구르기는 Shift+방향으로 이동).
                // 래치 해제는 DetectDoubleTap의 홀드 갱신이 담당. 스태미나 소모 없음.
                _doubleTapRunLatched[idx] = true;
                _lastKeyTime[idx] = 0f; // 더블탭 중복 방지
            }
            else
            {
                _lastKeyTime[idx] = now;
            }
        }

        private Vector3 GetDirectionVector(KeyDirection dir)
        {
            if (_cameraTransform == null) return transform.forward;

            Vector3 forward = _cameraTransform.forward;
            Vector3 right = _cameraTransform.right;
            forward.y = 0;
            right.y = 0;
            forward.Normalize();
            right.Normalize();

            switch (dir)
            {
                case KeyDirection.Up:    return forward;
                case KeyDirection.Down:  return -forward;
                case KeyDirection.Left:  return -right;
                case KeyDirection.Right: return right;
                default: return transform.forward;
            }
        }

        private void HandleRoll()
        {
            var kb = CurrentKeyboard;
            if (kb == null || _controller == null) return;

            // [132차] Shift+방향 구르기 트리거(양엣지) — Q는 퀘스트 토글 전용으로 해방(기존 Q 구르기 분기 제거).
            //  (a) 방향키 wasPressedThisFrame && Shift 홀드 → 구르기
            //  (b) Shift wasPressedThisFrame && 방향키 홀드 → 구르기(가장 최근에 누른 방향 우선, 동률 시 W/S > A/D)
            //  방향 없는 Shift 단독 = 무동작. 방향 벡터는 기존 GetDirectionVector(카메라 상대) 재사용.
            TrackDirectionPressTimes(kb);
            bool groundedForRoll = _isGrounded;
            // [159차 P1] 실내 접지 폴백 — CC.isGrounded/SphereCast가 실내 바닥(쿼드 MeshCollider)에서
            //   false로 떨어지는 회선(사용자 보고: 실내 영지씬 구르기 불가)에 대비한 2차 판정.
            //   짧은 하향 Raycast가 바닥을 즉시 잡으면 접지로 취급+AA3 동일 마이크로 하강 Move로
            //   CC 접촉을 복원(다음 프레임 isGrounded 자연 회복). 실내에서만 발화, 월드 로직 무영향.
            if (!groundedForRoll && ProjectName.Core.UITransitionState.IndoorActive)
            {
                float probeDist = _controller.height * 0.5f + 0.3f;
                if (Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, out _, probeDist, ~0, QueryTriggerInteraction.Ignore))
                {
                    groundedForRoll = true;
                    _controller.Move(Vector3.down * 0.02f);
                }
            }
            if (!_isRolling && groundedForRoll && Time.time - _lastRollTime > _rollCooldown)
            {
                KeyDirection? dir = null;

                // (a) 방향키 새 입력 && Shift 홀드 — 이번 프레임에 새로 누른 방향키(W/S > A/D 우선)
                if (kb.leftShiftKey.isPressed)
                    dir = GetFreshDirection(kb);

                // (b) Shift 새 입력 && 방향키 홀드 — 홀드 중 방향키 중 가장 최근에 누른 것
                if (dir == null && kb.leftShiftKey.wasPressedThisFrame)
                    dir = GetMostRecentHeldDirection(kb);

                if (dir != null)
                    StartRoll(GetDirectionVector(dir.Value), ToRollKind(dir.Value));
                else if (kb.leftShiftKey.wasPressedThisFrame && !_isRolling && Time.time - _lastRollTime <= _rollCooldown)
                {
                    // [159차 P1] 차단 원인 실측 — Shift 입력 감지 시 게이트 상태 1회 로그(재현 근거 수집).
                    Debug.Log($"[RollProbe] Shift 입력 감지 — blocked: rolling={_isRolling} grounded={_isGrounded} indoorGrounded={groundedForRoll} cooldown={Time.time - _lastRollTime:F2}s/{_rollCooldown}s");
                }
            }

            // 구르기 진행
            if (_isRolling)
            {
                _rollTimer += Time.deltaTime;

                // 구르기 모션: walkSpeed * ROLL_SPEED_MULTIPLIER
                Vector3 rollMotion = _rollDirection * (_walkSpeed * _rollSpeedMultiplier * AfterlifeCardSystem.RollDistanceFactor); // [156차 P5] 그림자 부츠 — 런 외부 1f 무영향
                rollMotion.y = _verticalVelocity; // 중력 유지
                _controller.Move(rollMotion * Time.deltaTime);
                ClampToWorldBounds(); // 구르기 이동도 월드 경계 안으로 클램프

                // 구르기 중 플레이어 높이 약간 낮춤 (스케일을 일시적으로 줄임)
                // 간단히 CharacterController의 height를 조정 (대신 transform scale 사용)
                if (_controller.height > _originalControllerHeight * 0.5f)
                {
                    _controller.height = Mathf.Lerp(_controller.height, _originalControllerHeight * 0.5f, Time.deltaTime * 10f);
                }

                // 구르기 종료
                if (_rollTimer >= _rollDuration)
                {
                    _isRolling = false;
                    _rollTimer = 0f;
                    _controller.height = _originalControllerHeight; // 저장된 원래 높이로 복구

                    // 카메라 흔들림 효과 (구르기 종료 시 약간)
                    TriggerCameraShake(0.05f, 0.05f);
                }
                else
                {
                    // 구르기 시작 시 카메라 흔들림
                    if (_rollTimer < 0.1f)
                    {
                        TriggerCameraShake(0.1f, 0.1f);
                    }
                }
            }
        }

        // ── [132차] Shift+방향 구르기 보조 ──

        /// <summary>[132차] 방향키별 최근 누름 시각 갱신 — Shift 입력 시점 기준 "가장 최근 방향" 판정용.</summary>
        private void TrackDirectionPressTimes(Keyboard kb)
        {
            if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)
                _lastDirectionPressTime[(int)KeyDirection.Up] = Time.time;
            if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)
                _lastDirectionPressTime[(int)KeyDirection.Down] = Time.time;
            if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
                _lastDirectionPressTime[(int)KeyDirection.Left] = Time.time;
            if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
                _lastDirectionPressTime[(int)KeyDirection.Right] = Time.time;
        }

        /// <summary>[132차] 방향키 홀드 여부(화살표 대체키 포함 — 기존 WASD 이동과 동일 매핑).</summary>
        private static bool IsDirectionKeyHeld(Keyboard kb, KeyDirection dir)
        {
            switch (dir)
            {
                case KeyDirection.Up:    return kb.wKey.isPressed || kb.upArrowKey.isPressed;
                case KeyDirection.Down:  return kb.sKey.isPressed || kb.downArrowKey.isPressed;
                case KeyDirection.Left:  return kb.aKey.isPressed || kb.leftArrowKey.isPressed;
                case KeyDirection.Right: return kb.dKey.isPressed || kb.rightArrowKey.isPressed;
                default: return false;
            }
        }

        /// <summary>[132차] 이번 프레임에 새로 누른 방향키(W/S > A/D 우선). 없으면 null.</summary>
        private static KeyDirection? GetFreshDirection(Keyboard kb)
        {
            if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) return KeyDirection.Up;
            if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) return KeyDirection.Down;
            if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) return KeyDirection.Left;
            if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) return KeyDirection.Right;
            return null;
        }

        /// <summary>
        /// [132차] 홀드 중인 방향키 중 가장 최근에 누른 것. 동률(같은 프레임)이면 W/S > A/D 우선.
        /// 홀드 중인 방향키가 없으면 null — 방향 없는 Shift 단독은 무동작(스펙 그대로).
        /// </summary>
        private KeyDirection? GetMostRecentHeldDirection(Keyboard kb)
        {
            KeyDirection? best = null;
            float bestTime = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                var dir = (KeyDirection)i;
                if (!IsDirectionKeyHeld(kb, dir)) continue;

                float t = _lastDirectionPressTime[i];
                bool vertical = dir == KeyDirection.Up || dir == KeyDirection.Down;
                if (best == null || t > bestTime || (Mathf.Approximately(t, bestTime) && vertical))
                {
                    best = dir;
                    bestTime = t;
                }
            }
            return best;
        }

        /// <summary>[132차] 방향키 → 구르기 종류 매핑(애니 상태 분기용).</summary>
        private static RollKind ToRollKind(KeyDirection dir)
        {
            switch (dir)
            {
                case KeyDirection.Down:  return RollKind.Back;
                case KeyDirection.Left:  return RollKind.Left;
                case KeyDirection.Right: return RollKind.Right;
                default:                 return RollKind.Forward;
            }
        }

        private void StartRoll(Vector3 direction, RollKind kind = RollKind.Forward)
        {
            // 탑승 중 구르기 불가 (HorseMountSystem) — [132차] Shift 트리거가 탑승 질주 입력(Shift)과 겹쳐
            // 탑승자 구르기 오발을 유발하므로 HandleJump 선례대로 봉합한다.
            if (HorseMountSystem.IsMounted)   // [206차] 게이트 통일 — 레거시 MountSystem 참조 제거
                return;

            if (_isSwimming) return; // 수영 중 구르기 무시
            if (PlayerStatusEffectSystem.BlocksRoll()) return;   // [63-B] 골절 — 구르기 불가

            // [132차] 발화 종류 기록 — HumanoidClipDriver가 IsRolling 상승엣지에서 애니 트리거
            // (Roll/RollBack/RollSideL/RollSideR) 분기에 사용. 기본값 Forward(기존 호출부 호환).
            LastRollKind = kind;

            _isRolling = true;
            _rollTimer = 0f;
            _lastRollTime = Time.time;
            _rollDirection = direction.normalized;
            _rollDirection.y = 0;

            // [134차 E6] 측면 롤(Left/Right) 발화 시 진행 방향으로 몸을 즉시 주시 — 몸이 구르는 방향을
            // 향해야 스핀축(±right)이 이동 방향에 수직이 되어 "옆으로 전복"으로 보인다. 미적용 시 몸은
            // 기존 시선 유지 + 진행축 ∥ 스핀축 = 제자리 트위스트로만 보여 "앞으로만 구르는"으로 지각됨
            // (구르기 2 영상 관측 — 몸 각도 고정 슬라이드). 전방/후방 롤은 시선과 진행이 이미 일치해 무수정.
            // 롤 중 다른 회전 경로는 전부 게이트(이동 조준 L897 !isRolling / 경사 정렬 ApplySlopeAlignment
            // _isRolling early-return)라 이 요 스냅이 롤 내내 유지되고, 종료 후 자연 이동 회전으로 이어진다.
            if (kind == RollKind.Left || kind == RollKind.Right)
            {
                Vector3 rollFacing = _rollDirection;
                rollFacing.y = 0f;
                if (rollFacing.sqrMagnitude > 0.001f)
                    transform.rotation = Quaternion.LookRotation(rollFacing.normalized, Vector3.up);
            }

            // 구르기 시작 시 카메라 흔들림
            TriggerCameraShake(0.1f, 0.1f);
            _proceduralAnim?.TriggerAction("roll");

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log($"[PlayerMovement] 🌀 구르기 시작! 방향: {_rollDirection}");
#endif
        }

        private void HandleJump()
        {
            var kb = CurrentKeyboard;
            if (kb == null) return;

            // 구르기 중 점프 불가
            if (_isRolling) return;

            // 수영 중 점프 무시 (부유 상태에서 수면 위로 튀어오름 방지)
            if (_isSwimming) return;

            // 탑승 중 점프 불가 (HorseMountSystem) — [206차] 게이트 통일
            if (HorseMountSystem.IsMounted)
                return;

            // [JumpProbe] 점프 무반응 원인 분리 — Space 입력 순간 판정 변수 스냅샷(진단 로그 전용, 동작 변경 없음)
            // [31차] 낚시 중(출조 대기/입질/미니게임) Space는 낚시 전용 입력 — 점프 완전 차단(사용자 요구).
            bool fishingBlocksJump = FishingSystem.Instance != null
                                     && (FishingSystem.Instance.IsFishing
                                         || FishingSystem.Instance.IsWaitingForBite
                                         || FishingSystem.Instance.IsMinigameActive);
            if (kb.spaceKey.wasPressedThisFrame)
            {
                Debug.Log($"[JumpProbe] Space입력: grounded={_isGrounded} rolling={_isRolling} mountBlocked={HorseMountSystem.IsMounted} fishingBlocked={fishingBlocksJump} vv={_verticalVelocity:F2}");
            }

            if (kb.spaceKey.wasPressedThisFrame && _isGrounded && !fishingBlocksJump)
            {
                _verticalVelocity = Mathf.Sqrt(_jumpHeight * -2f * _gravity);
                _isJumping = true;
                _isCrouching = false; // 점프 시 웅크림 해제
                if (_rigAnim != null) _rigAnim.SetState(AnimationState.Jump);
                _proceduralAnim?.TriggerAction("jump");
            }

            // 땅에 닿으면 점프 상태 해제
            if (_isJumping && _isGrounded && _verticalVelocity <= 0f)
            {
                _isJumping = false;
            }
        }

        private void HandleStamina()
        {
            // 대쉬 중 스태미나 소모
            if (_isDashing && _stamina > 0f)
            {
                _stamina -= _dashStaminaCost * Time.deltaTime;
                if (_stamina <= 0f)
                {
                    _stamina = 0f;
                    _staminaEmptyTime = Time.time;
                    _isDashing = false;
                    if (!PlayerStatusEffectSystem.HasEffect(StatusEffectId.Exhaustion))   // [63-B] 고갈 → 탈진 1회
                        PlayerStatusEffectSystem.AddEffect(StatusEffectId.Exhaustion, 20f);
                }
            }
            else
            {
                // 스태미나 회복 (고갈 후 딜레이 확인)
                if (_stamina < _maxStamina)
                {
                    if (Time.time - _staminaEmptyTime > _staminaRegenDelay)
                    {
                        _stamina += _staminaRegenRate * PlayerStatusEffectSystem.StaminaRegenMultiplier() * Time.deltaTime;   // [63-B] 회복 계수
                        _stamina = Mathf.Min(_stamina, _maxStamina);
                    }
                }
            }
        }

        private void ApplyGravity()
        {
            if (_controller == null) return;

            // [215차 P-M1] 탑승 중 수직속도/중력 갱신 게이트 — 중력 누적을 끊어 하차 직후 급강하를 방지하고
            //   부착된 플레이어 캡슐의 중력 성분 이동이 말 이동(MountLocomotion.Tick)과 경합하지 않게 한다.
            //   WASD 이동 게이트(HandleMovement 선두)와 짝 — 이동 블록 선두 조건문 방식(Update 전체 return 아님).
            if (HorseMountSystem.IsMounted)
            {
                _isGrounded = true;              // 탑승 중 접지 판정 고정(기존 구르기/점프 게이트와 정합)
                _verticalVelocity = 0f;          // 중력 누적 방지
                _moveDirection.y = 0f;           // 수직 성분 고정 — MovePlayer 잔존 y 이동 차단
                return;
            }

            // Use CharacterController's isGrounded as primary
            _isGrounded = _controller.isGrounded;

            // Fallback: Manual raycast ground check if CC isn't grounded (handles edge cases)
            if (!_isGrounded)
            {
                float rayDistance = _controller.height * 0.5f + _controller.skinWidth + 0.1f;
                _isGrounded = Physics.SphereCast(
                    transform.position + Vector3.up * _controller.skinWidth,
                    _controller.radius * 0.9f,
                    Vector3.down,
                    out _,
                    rayDistance,
                    ~0, // All layers
                    QueryTriggerInteraction.Ignore
                );
            }

            if (_isGrounded && _verticalVelocity < 0)
            {
                _verticalVelocity = -2f; // Small downward force to keep grounded
            }

            _verticalVelocity += _gravity * Time.deltaTime;

            // AA3: 물리 접촉 복구 — CC.isGrounded=false인데 아래 raycast(SphereCast)로
            // 지면이 확인되면 소량 하강 Move를 1회 실행해 CC가 실제로 지면과 충돌하게 만든다.
            // (ClampToGroundByHeight의 위치 고정이 CC 충돌 판정을 무력화해 isGrounded가
            //  false로 지속되던 문제의 보완. 점프 상승(vv>0)·구르기 중에는 개입하지 않는다.)
            if (!_controller.isGrounded && _isGrounded && _verticalVelocity < 0f && !_isRolling)
            {
                _controller.Move(Vector3.down * 0.02f);
                if (_controller.isGrounded)
                {
                    _verticalVelocity = -2f;   // 접지 규약 유지 (적은 하강속도로 접지 유지)
                    _isGrounded = true;
                }
            }

            if (!_isRolling)
            {
                _moveDirection.y = _verticalVelocity;
            }
        }

        private void MovePlayer()
        {
            if (_controller == null) return;

            // [215차 P-M1] 탑승 중 이동 적용 스킵 — 이동/중력 갱신 경로 게이트의 적용단. 부착된 캡슐의
            //   _controller.Move와 ClampToGroundByHeight/ApplySlopeAlignment가 말 부착 트랜스폼(안장 오프셋)
            //   과 경합하지 않게 한다. 카메라 팔로우(LateUpdate)는 무영향.
            if (HorseMountSystem.IsMounted) return;

            if (_isRolling)
            {
                // 구르기 중에는 HandleRoll에서 이미 Move 처리
                return;
            }

            // ── 이동 가속/감속 스무딩: 목표 속도 = 입력 있음 ? 기존 속도값(_currentSpeed × _speedModifier) : 0 ──
            // 방향은 즉시 반영(조작감 유지), 평면 속도만 램프: 가속 12m/s², 감속 18m/s².
            // 대시는 _currentSpeed=15로 target이 자동 상향되고, 구르기는 별도 경로(HandleRoll)라 무영향.
            // 주의: ApplyGravity()가 _moveDirection.y에 _verticalVelocity를 기록하므로 y 오염을 제거한
            //       평면 성분(x,z)만 판정/정규화에 사용한다 — 그대로 쓰면 정지 시 sqrMagnitude≈4로
            //       "입력 있음" 오판, 이동 시 크기 sqrt(1+vv²)로 나뉘어 실제 평면 속도가 절반 이하로 감소.
            Vector3 planarDir = new Vector3(_moveDirection.x, 0f, _moveDirection.z);
            bool hasInput = planarDir.sqrMagnitude > 0.01f;
            float targetSpeed = hasInput ? _currentSpeed * _speedModifier : 0f;

            // T2B-3: 착지 흡수 — 공중(점프/추락)→접지 전환 프레임에 가속 램프를 잠시 완화해
            // 착지 후 급출발/클립 팝 체감을 줄인다. 위치는 건드리지 않는다(하드 텔레포트 금지 —
            // ClampToGroundByHeight의 기존 접지 수리는 그대로 유지).
            bool airborneNow = !_isGrounded || _isJumping;
            if (airborneNow)
            {
                _airPeakFallSpeed = Mathf.Max(_airPeakFallSpeed, -_verticalVelocity); // 낙하 강도 추적
            }
            else if (_wasAirborne)
            {
                // 착지 프레임 — 강착지(낙하속도 > HardLandingSpeed)일 때만 짧고 약한 카메라 흔들림
                if (_airPeakFallSpeed > HardLandingSpeed)
                    TriggerCameraShake(0.1f, 0.08f);
                _landingDampTimer = LandingDampTime;
                _airPeakFallSpeed = 0f;
            }
            _wasAirborne = airborneNow;
            if (_landingDampTimer > 0f) _landingDampTimer -= Time.deltaTime;

            // 가속/감속 램프 — 착지 직후(_landingDampTimer > 0)만 가속 계수를 40%로 완화
            float accel = targetSpeed > _smoothedPlanarSpeed ? 12f : 18f;
            if (_landingDampTimer > 0f) accel *= 0.4f;
            _smoothedPlanarSpeed = Mathf.MoveTowards(
                _smoothedPlanarSpeed, targetSpeed,
                accel * Time.deltaTime);
            Vector3 motion = planarDir.normalized * _smoothedPlanarSpeed;
            // [80차] 넉백 임펄스 — 감속 커브(선형)로 평면에 가산. 구르기 중엔 HandleRoll 전용 경로라 무영향.
            if (_knockbackTimer > 0f)
                motion += _knockbackDir * (_knockbackSpeed * (_knockbackTimer / KnockbackDuration));
            motion.y = _verticalVelocity;
            _controller.Move(motion * Time.deltaTime);
            TickKnockback(Time.deltaTime);   // [80차] 이동 적용 후 타이머 감소 — 다음 프레임 속도 반영
            ClampToWorldBounds(); // 월드 경계 클램프 — 지형 밖(±1600m 초과) 이동 차단

            // === 지면 고정 (추락 영구 방지 / 지형 위 안착) ===
            // 물리 충돌·Raycast에 의존하지 않고, 지형을 만든 TerrainGenerator.GetHeightAt으로
            // 현재 x,z의 지표면 높이를 수학적으로 도출해 그 위에 붙인다.
            ClampToGroundByHeight();
            ApplySlopeAlignment(); // T2B-2: 경사 정렬(가벼운 개선) — 접지 수리 이후에만 미세 기울임
        }

        /// <summary>
        /// 월드 경계 클램프: XZ 위치를 ±WorldBound(1590m)로 강제 — 지형(±1600m) 밖 이동 차단.
        /// 위치만 보정하고 속도/상태(_verticalVelocity, _moveDirection 등)는 건드리지 않는다.
        /// </summary>
        private void ClampToWorldBounds()
        {
            var p = transform.position;
            float nx = Mathf.Clamp(p.x, -WorldBound, WorldBound);
            float nz = Mathf.Clamp(p.z, -WorldBound, WorldBound);
            if (nx != p.x || nz != p.z)
            {
                p.x = nx;
                p.z = nz;
                transform.position = p;
            }
        }

        /// <summary>탑다운(3/4 뷰) 카메라: 마우스 회전 + 휠 줌 + 플레이어 추적.
        /// Cinemachine vcam의 Follow가 배치에서 직렬화 안 돼 카메라가 고정되던 문제는
        /// vcam/Brain을 완전 비활성하고 LateUpdate에서 강제 적용하는 것으로 차단한다.</summary>
        private float _camYaw = 0f;
        // 2026-09-09(3): 에지 팬 비활성 — 커서 조준+카메라 팬 이중 반응 루프 차단(고정 오빗). true로 재활용 가능.
        private const bool CameraEdgePan = false;
        private Vector3 _camSmoothPos;                    // 카메라 평활 위치(끊김 제거)
        // [카메라통일] 전 씬 57° — 9/20 실내 예시(50~60°) 정렬, 사용자 확정(전 씬 통일).
        //   단일 기록자 계약: 실게임 카메라 = 본 ApplyFollowCamera뿐(IndoorCameraFollow는 Test_23 관람 전용 경로).
        private float _camPitch = 57f;
        private float _camDistance = 11f;
        private const float CamDistanceMin = 4f;
        private const float CamDistanceMax = 30f;
        private const float ZoomStepPerNotch = 1.5f;
        private const float MouseSensitivity = 0.12f;
        // [164차 H1] 마우스 델타 시야 회전 감도 — GetAxis("Mouse X") 축단위당 기록자 yaw 증분(도).
        //   근거: 164차 진단 — 유일한 yaw 기록자 갱신점이 CameraEdgePan(false 봉인, 2026-09-09 이중반응 차단)
        //   블록 내부에만 존재해 온발·탑승 모두 마우스 시야 회전 경로 0건. 봉인 블록 밖에 살아있는 별도
        //   갱신점을 신설한다(HandleCameraInput — 온발/탑승 공유, 탑승 게이트 없음).
        //   [239차] 계약 진화 — 델타 기록은 온발 전용 게이트로 전환(탑승은 커서 조향+카메라 추종 단일 경로,
        //   사용자 피드백(2026-12-02 '버벅거림') 승인). 위 '온발/탑승 공유'는 164차 당시 계약의 역사 기록.
        //   값은 Play 튜닝 대기 초안(2.5) — 기본 감도 축단위 ~0.1/틱 기준 초당 수십 도 대역 체감 목표.
        private const float MouseYawSensitivity = 2.5f;
        // [237차] 탑승 카메라 yaw 추종 계수 — 탑승 중 기록자 yaw가 말 yaw로 수렴하는 지수 평활율(1/초).
        //   [239차] 상향 — 온발 조향 계수 10과 동일 대역 — 사용자 체감 피드백(2026-12-02 '버벅거림'),
        //   Play 튜닝 대기.
        private const float MountCamYawFollowRate = 12f;
        // [카메라통일 A4] 휠 줌 거리 공개 접근 — IndoorSceneTransition이 실내 진입/복귀 시 적정 거리를
        //   세팅/복원(Systems 동일 어셈블리 협업 — 필드 직접 노출 대신 클램프 내재화 프로퍼티 최소 노출).
        public float CameraDistance
        {
            get => _camDistance;
            set => _camDistance = Mathf.Clamp(value, CamDistanceMin, CamDistanceMax);
        }
        // 몸 회전 속도 (Slerp 계수/초) — 이동 방향/커서 조준 공용
        private const float TurnSpeed = 12f;
        private const float CursorTurnSpeed = 10f;
        // [MountCursorAim] 온발 커서 조향 계수 공유 별칭 — MountLocomotion이 탑승 중 커서 조향(무조건 경로)에서
        //   같은 컴파일타임 상수를 Slerp 계수로 재용(온발/탑승 동일 체감 — 단일 진실원, 값 복사 금지 계약).
        internal const float CursorTurnSpeedShared = CursorTurnSpeed;
        // T2B-1: 이동 방향 회전 (조준 회전이 개입하지 않는 프레임에만 사용 — CursorTurnSpeed와 독립)
        private const float MoveTurnSpeed = 9f;      // Slerp 계수/초 — 8~10 rad/s 대역, 급회전 방지
        // T2B-2: 경사 정렬 (가벼운 개선 — 과한 기울기 방지 상한)
        private const float SlopeTiltMaxDeg = 6f;    // 기울임 각도 상한
        private const float SlopeAlignSpeed = 6f;    // 정렬 Slerp 계수/초 — 서서히 들어가고 나옴
        // T2B-3: 착지 흡수
        private const float LandingDampTime = 0.2f;  // 착지 직후 가속 완화 지속시간
        private const float HardLandingSpeed = 8f;   // 낙하속도 이상이면 강착지 판정(카메라 흔들림)
        private float _followProbeTimer = 0f;
        private int _followProbeCount = 0;
        private const float PitchMin = 30f;   // 탑다운 유지 (너무 수평 안 되게)
        private const float PitchMax = 82f;   // 거의 수직 탑다운까지
        private bool _cinemachineDisabled = false;

        /// <summary>Update: 마우스 델타/휠 입력만 처리 (카메라 적용은 LateUpdate).</summary>
        private void HandleCameraInput()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null) return;

            // ── [164차 H1] 마우스 델타 → 카메라 yaw 기록자([239차] 온발 전용 게이트) ──
            // [239차] 계약 진화 — 사용자 피드백(2026-12-02): 탑승 중 회전이 온발 감도와 불일치·버벅거림.
            //   원인은 탑승 중 델타 가산과 추종 블록의 되돌림이 동시에 기록자를 건드리는 이중 경로(러버밴드).
            //   탑승 중엔 커서→말 조향→카메라 추종 단일 경로만 사용하고, 온발에서만 델타를 기록자에 반영한다.
            //   휠 줌 등 본 메서드의 다른 입력 경로는 게이트 밖 원형 유지(메서드 전체 조기 반환 없음).
            // 간섭 가드: 커서 조향·활 조준은 카메라 yaw를 따라 지면 투영점이 이동하는 특성을 그대로 유지하며,
            //   근거리 진동은 조향 데드존(sqrMagnitude 0.25)이 흡수한다 — 본 경로는 yaw 기록만 수행(조향 무손상).
            if (!HorseMountSystem.IsMounted)
            {
                float mouseX = Input.GetAxis("Mouse X");
                _camYaw += mouseX * MouseYawSensitivity;
            }

            // ── 커서 좌우 위치 → 카메라 요(yaw) 소프트 패닝 ──
            // 커서가 화면 중앙 35% 데드존 안이면 유지, 좌우 가장자리로 갈수록
            // 최대 90°/s로 카메라가 해당 방향으로 회전 (RTS식 소프트 팬)
            var cursorPos = mouse.position.ReadValue();
            var camPixel = Camera.main != null
                ? new Vector2(Camera.main.pixelWidth, Camera.main.pixelHeight)
                : new Vector2(1920f, 1080f);
            float nx = camPixel.x > 1f ? (cursorPos.x / camPixel.x) * 2f - 1f : 0f; // -1(좌) ~ +1(우)
            // 2026-09-09(3) FIX: 커서 조준(플레이어 회전)과 카메라 팬의 이중 반응 루프가
            // "카메라가 계속 도는/시선이 끊기는" 현상의 원인 — 에지 팬 비활성(고정 오빗, 휠 줌만 유지).
            // 재활용하려면 아래 CameraEdgePan을 true로.
            if (CameraEdgePan && Mathf.Abs(nx) > 0.35f)
            {
                float edge = (Mathf.Abs(nx) - 0.35f) / 0.65f;          // 0(데드존 끝) ~ 1(가장자리)
                _camYaw += Mathf.Sign(nx) * edge * 90f * Time.deltaTime;
            }

            // ── 커서 상하 위치 → 카메라 피치 소프트 팬 ──
            // 위쪽 = 시야 앞쪽(40°, 카메라 낮아짐) / 아래쪽 = 수직 탑다운(80°, 카메라 높아짐)
            float ny = camPixel.y > 1f ? (cursorPos.y / camPixel.y) * 2f - 1f : 0f; // -1(위) ~ +1(아래)
            if (CameraEdgePan && Mathf.Abs(ny) > 0.35f)
            {
                float edgeY = (Mathf.Abs(ny) - 0.35f) / 0.65f;
                // 부호 반전: 커서 위(ny=+1) = 피치 감소(40°, 전방 시야) / 커서 아래(ny=-1) = 피치 증가(80°, 탑다운)
                // Input System은 y축 원점이 화면 하단 → ny=+1이 "위". 90°/s로 부드럽게.
                _camPitch = Mathf.Clamp(_camPitch - Mathf.Sign(ny) * edgeY * 90f * Time.deltaTime, 40f, 80f);
            }

            // 줌은 항상 휠
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.001f)
                _camDistance = Mathf.Clamp(_camDistance - Mathf.Sign(scroll) * ZoomStepPerNotch, CamDistanceMin, CamDistanceMax);
        }

        /// <summary>LateUpdate: 모든 스크립트/Cinemachine 이후에 카메라를 최종 적용 — 플레이어 추적 보장.</summary>
        private bool _cameraUnparented = false;

        // [93차 F1] 대화 중 카메라 추적 억제 게이트(정적 — 전역 1개 스위치, 기본 false).
        // 근거(마을씬 테스트 4.mp4 영상4): DialogueCameraDirector.Begin 로그 pos=(-429.8,3.2,-87.1) boundsY=1.80
        // — 1.8m 고정 계약 프레이밍이 정확히 적용됐는데, 같은 순간 영상(대화창 표시 19~22s)은 탑다운 원거리
        // 그대로 줌인 전무(1fps 10프레임 전수 판정 — NPC 크기 변화 0, 화면은 살아있음). 원인 = ApplyFollowCamera가
        // LateUpdate에서 "모든 스크립트 이후 카메라 최종 적용" 계약대로 대화 중에도 매 프레임 플레이어 추적
        // 오빗을 강제 적용 → Director의 Begin/ReframeCamera 프레이밍을 즉시 덮어써 화면 도달 불가(Begin 로그는
        // 덮어쓰기 전 시점이라 정상 기록 — 로그와 화면의 모순 완전 해명). 대화 세션 동안 true면 LateUpdate
        // 추적이 스스로 건너뛰고 End에서 복구된다(세터는 DialogueCameraDirector Begin/End — 멱등).
        public static bool CameraFollowSuppressed;

        // [248차] T0-1 발사 시점 렌더 카메라 바인딩 스냅샷 — 로직 무변경 순수 진단 게터(계측 전용, 상태 갱신 없음).
        //   소비처: PlayerCombat [207차] 조준 카메라 불합격 1회 경고 블록(T0-4 덧붙임 — 발사 취소 케이스의 유일 관측점).
        //   _cameraTransform/_camSmoothPos는 인스턴스 필드라 씬의 첫 PlayerMovement를 판독원으로 사용하며,
        //   이중 인스턴스 의심(248차 후보 (a)) 감별을 위해 발견 인스턴스의 id도 함께 출력한다.
        private static int _lastFollowWriteFrame = -1;   // T0-3 스탬프 — ApplyFollowCamera 최종 대입 직후 기록(기본 -1)

        /// <summary>[248차] 발사 시점 실렌더 카메라 바인딩 상태 문자열 — 진단 게터(판독 전용).</summary>
        public static string DescribeRenderCameraBinding()
        {
            PlayerMovement owner = FindFirstObjectByType<PlayerMovement>();
            if (owner == null)
            {
                return $"렌더바인딩[248차] PlayerMovement 인스턴스 없음 CameraFollowSuppressed={CameraFollowSuppressed} " +
                    $"_lastFollowWriteFrame={_lastFollowWriteFrame}(간격={Time.frameCount - _lastFollowWriteFrame})";
            }
            Transform t = owner._cameraTransform;
            string tState;
            string tDetail;
            if (ReferenceEquals(t, null))
            {
                tState = "진짜null";
                tDetail = "";
            }
            else if (t == null)
            {
                tState = "파괴(fake-null)";
                tDetail = "";
            }
            else
            {
                tState = "유효";
                Camera tCam = t.GetComponent<Camera>();
                string camDesc = tCam == null ? "없음" : $"있음(id={tCam.GetInstanceID()})";
                tDetail = $"(id={t.GetInstanceID()}) pos=({t.position.x:F2},{t.position.y:F2},{t.position.z:F2}) " +
                    $"소속Camera={camDesc}";
            }
            return $"렌더바인딩[248차] 인스턴스(id={owner.GetInstanceID()}) _cameraTransform={tState}{tDetail} " +
                $"FollowCamera={(FollowCamera == null ? "<무효>" : $"id={FollowCamera.GetInstanceID()}")} " +
                $"CameraFollowSuppressed={CameraFollowSuppressed} " +
                $"_lastFollowWriteFrame={_lastFollowWriteFrame}(간격={Time.frameCount - _lastFollowWriteFrame}) " +
                $"_camSmoothPos=({owner._camSmoothPos.x:F2},{owner._camSmoothPos.y:F2},{owner._camSmoothPos.z:F2})";
        }

        // [252차 T-D] 발사 시점 PlayerMovement 인스턴스 전수 + 활성 카메라 전수 덤프 — 신설 판독 전용 게터(로직 무변경).
        //   배경(252차 T-A 실측 후속): 발사 시점 4참조(render/TrackedAim/Main/fired camId)가 전부 Main Camera#-2410·
        //   transform 초기 궤도(0.30,11.50,-6.00) 정지 판독(6발 전부)인 반면 같은 세션 [FollowProbe] actual=는 추적 중.
        //   유력 분기 ①PlayerMovement 이중 인스턴스 경쟁(한 인스턴스의 카메라만 매 프레임 이동) ②ApplyFollowCamera
        //   계산→대입 단락 불일치 — 판정 결정타는 전수 덤프. DescribeRenderCameraBinding(:1681)은
        //   FindFirstObjectByType로 인스턴스 1개만 판독하므로 이중 인스턴스 경쟁을 감별하지 못한다.
        //   구현 비고: 상태 변경 0(문자열 조립만). 복수형 API(FindObjectsInactive.Include)로 비활성 인스턴스까지 전수 —
        //   Unity 6 단수형 2인자 오버로드 부재(CS1501 — PlayerCombat :383 계산서와 동일 근거). Camera.allCameras는
        //   씬 활성(활성화+계층 활성) 렌더 카메라 전수.
        /// <summary>[252차 T-D] 씬 내 PlayerMovement 인스턴스 전수(각 인스턴스 id + 그 인스턴스의 _cameraTransform
        /// id/pos/소속 Camera id)와 Camera.allCameras 전수(name/InstanceId/pos/enabled/depth/tag)를 한 줄로 판독 —
        /// 진단 게터(판독 전용, 상태 변경 없음). 인스턴스가 1개면 "x1" 마커를 명시한다.</summary>
        public static string DescribeAllAimBinding()
        {
            PlayerMovement[] instances = FindObjectsByType<PlayerMovement>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            string countMarker = instances.Length == 1
                ? "x1(단일 인스턴스)"   // 이중 인스턴스 경쟁 분기 ① 배제 근거 마커
                : $"x{instances.Length}(복수 인스턴스!)";
            string instanceDump = "";
            for (int i = 0; i < instances.Length; i++)
            {
                PlayerMovement pm = instances[i];
                Transform t = pm._cameraTransform;
                string tState;
                string tDetail;
                if (ReferenceEquals(t, null))
                {
                    tState = "진짜null";
                    tDetail = "";
                }
                else if (t == null)
                {
                    tState = "파괴(fake-null)";
                    tDetail = "";
                }
                else
                {
                    tState = "유효";
                    Camera tCam = t.GetComponent<Camera>();
                    string camDesc = tCam == null ? "없음" : $"id={tCam.GetInstanceID()}";
                    // [252차 P-A] _cameraTransform.hasChanged 플래그 병기 — 판독 후 리셋 금지(리셋은 로직 변경).
                    tDetail = $"(id={t.GetInstanceID()}) pos=({t.position.x:F2},{t.position.y:F2},{t.position.z:F2}) hasChanged={t.hasChanged} 소속Camera={camDesc}";
                }
                instanceDump += $" [{i}]id={pm.GetInstanceID()} _cameraTransform={tState}{tDetail}";
            }

            Camera[] activeCams = Camera.allCameras;
            string cameraDump = "";
            for (int i = 0; i < activeCams.Length; i++)
            {
                Camera c = activeCams[i];
                if (c == null)
                {
                    cameraDump += $" [{i}]<무효>";
                    continue;
                }
                Vector3 p = c.transform.position;
                // [252차 P-A] 외부 기록자 특정용 확장 판독(전부 읽기 전용, 로직 무변경) — ①활성 카메라 GO의
                //   컴포넌트 전수(TypeName+enabled, Behaviour 파생만 on/off·비파생은 '-') ②transform.localEulerAngles
                //   ③transform.hasChanged 플래그(판독 후 리셋 금지). 컴포넌트 전수가 범인 후보명(예: TopDownCameraController
                //   재부착, DialogueCameraDirector 등)을 로그로 직접 노출한다.
                string compDump = "";
                Component[] comps = c.GetComponents<Component>();
                for (int j = 0; j < comps.Length; j++)
                {
                    Component comp = comps[j];
                    if (comp == null) { compDump += " <missing>"; continue; }
                    Behaviour beh = comp as Behaviour;
                    string enabledState = beh != null ? (beh.enabled ? "on" : "off") : "-";
                    compDump += $" {comp.GetType().Name}({enabledState})";
                }
                cameraDump += $" [{i}]{c.name}(InstanceId={c.GetInstanceID()}) pos=({p.x:F2},{p.y:F2},{p.z:F2}) rot(Euler)={c.transform.localEulerAngles:F1} hasChanged={c.transform.hasChanged} enabled={c.enabled} depth={c.depth} tag={c.tag} comps=[{compDump}]";
            }
            return $"인스턴스전수[252차] PlayerMovement={countMarker} |{instanceDump} | 활성카메라={activeCams.Length}개 |{cameraDump}";
        }

        /// <summary>[207차 P1 → 214차 P2 갱신] 팔로우 카메라 취득 체인 — ①셋업 주도 등록 적립분(RegisterFollowCamera)
        /// → ②Camera.main → ③미태그 카메라(anyCamera, MainCamera 태그 부여). Awake의 인라인 체인을 추출한 것으로
        /// 동작 무손상(로그·태그 부여·FOV·흔들림 원위치 캐시 포함). ApplyFollowCamera의 자가 치유 재바인딩이
        /// 파괴·비활성 바인딩 회복 시 이 동일 체인을 재실행한다 — 취득 로직의 단일 진실원(중복 구현 금지).
        /// [214차 P2] 신규 생성 분기는 완전 제거 — 미발견 시 null 유지 + 스로틀 로그만 출력한다(원점 매몰
        /// 카메라 봉인의 근원 소멸). 실렌더 카메라는 셋업 부트가 생성하며, 자가 치유(1) 루프가 다음 프레임
        /// 재시도해 바인딩한다(ApplyFollowCamera의 _cameraTransform null 가드가 null 구간을 내성 처리).</summary>
        private void BindFollowCameraFromScene()
        {
            // [214차 P2] 셋업 주도 등록 적립분 최우선 소비 — TestTerritoryCombatSetup.SetupCamera가
            // PlayerMovement 인스턴스화 이전에 등록해도(SetupCamera가 SetupPlayer보다 선행) 타이밍과
            // 무관하게 셋업이 채택/생성한 카메라가 단일 진실원이 된다. 파괴된 적립분은 폐기하고 기존 체인 진행.
            if (_pendingRegisteredFollowCamera != null)
            {
                Camera registered = _pendingRegisteredFollowCamera;
                _pendingRegisteredFollowCamera = null;   // 1회 소비 — 이후 파괴/교체는 자가 치유 체인이 재확정
                BindRegisteredFollowCamera(registered);
                return;
            }

            if (Camera.main != null)
            {
                _cameraTransform = Camera.main.transform;
                _trackedCameraTransform = _cameraTransform;   // [240차] TrackedAimCamera 정적 미러 동기화
                _camera = Camera.main;
                FollowCamera = _camera;   // [P206-P5] 렌더 카메라 정적 노출
                _defaultFOV = _camera.fieldOfView;
                // [253차 P-A1] 구 원위치 복원 필드 캡처 폐기 — 스폰 포즈 복원 기록자 제거(필드 주석 근거).
                return;
            }

            // Try to find any camera
            var anyCamera = FindAnyObjectByType<Camera>();
            if (anyCamera != null)
            {
                _cameraTransform = anyCamera.transform;
                _trackedCameraTransform = _cameraTransform;   // [240차] TrackedAimCamera 정적 미러 동기화
                _camera = anyCamera;
                FollowCamera = _camera;   // [P206-P5] 렌더 카메라 정적 노출
                _defaultFOV = _camera.fieldOfView;
                // [253차 P-A1] 구 원위치 복원 필드 캡처 폐기 — 스폰 포즈 복원 기록자 제거(필드 주석 근거).
                anyCamera.tag = "MainCamera"; // Tag it for future use
                Debug.LogWarning("[PlayerMovement] No MainCamera tagged camera found, using first available camera and tagging it.");
                return;
            }

            // [214차 P2] 원점 신규 생성 분기 제거(근본 수리) — 구 분기는 씬 카메라 미발견 시 원점(0,0,0)에
            // new Main Camera를 생성해 FollowCamera를 원점 매몰 카메라로 봉인했다(11-28 로그 실측:
            // [BowAim] camPos=(0,0,0)·camId=-2552 — 조준이 원점에서 해결되어 화살이 발사 즉시 지면으로 꽂힘).
            // 자가 치유(1)는 파괴/비활성만 재바인딩하므로 살아있는 원점 카메라는 치유 불가 → 생성 자체를 소멸한다.
            // 미발견 시 null 유지 + 스로틀 로그 — 자가 치유(1) 루프가 매 프레임 이 체인을 재시도하므로
            // 실렌더 카메라(셋업 부트가 생성) 출현 시 수 프레임 내 자동 바인딩된다.
            LogMissingSceneCameraThrottled();
        }

        // [214차 P2] 셋업 주도 조기 등록 적립 슬롯 — SetupCamera가 PlayerMovement 인스턴스화 전에 호출할 수
        // 있으므로(SetupCamera가 SetupPlayer보다 선행) 카메라를 정적으로 적립하고, 취득 체인이 최우선 소비한다.
        private static Camera _pendingRegisteredFollowCamera;

        // [214차 P2] 씬 카메라 미발견 스로틀 로그 — 자가 치유(1) 루프가 프레임마다 취득 체인을 재시도하므로
        // 무제한 로그는 매 프레임 스팸이 된다. 최초 1회 즉시 + 이후 5s 주기 제한(진단 가능성 계약).
        private static float _lastMissingCameraLogRealtime = -999f;
        private const float MissingCameraLogIntervalSeconds = 5f;

        private static void LogMissingSceneCameraThrottled()
        {
            float now = Time.realtimeSinceStartup;
            if (now - _lastMissingCameraLogRealtime < MissingCameraLogIntervalSeconds) return;
            _lastMissingCameraLogRealtime = now;
            Debug.LogWarning("[PlayerMovement] 씬에 카메라가 없습니다 — 생성하지 않고 대기합니다 " +
                "(셋업 부트/씬 카메라 출현 시 자가 치유 재바인딩. RegisterFollowCamera로 조기 등록 가능).");
        }

        /// <summary>[214차 P2] 셋업 주도 조기 등록 API — 셋업 스크립트(TestTerritoryCombatSetup.SetupCamera 등)가
        /// 카메라 생성/채택 직후 호출해 팔로우 카메라를 타이밍과 무관하게 조기 확정한다(단일 진실원).
        /// PlayerMovement 인스턴스가 이미 있으면 즉시 바인딩하고, 없으면 적립 슬롯에 보관해 다음 취득 체인
        /// (Awake/자가 치유)이 최우선 소비한다. 로그 1행.</summary>
        public static void RegisterFollowCamera(Camera cam)
        {
            if (cam == null) return;   // 무효 등록 무시 — 자가 치유 루프가 후속 바인딩을 담당

            _pendingRegisteredFollowCamera = cam;
            PlayerMovement owner = FindAnyObjectByType<PlayerMovement>();
            if (owner != null) owner.BindRegisteredFollowCamera(cam);
            Debug.Log($"[PlayerMovement][214차] 셋업 주도 팔로우 카메라 등록 — '{cam.name}'(id={cam.GetInstanceID()}) " +
                $"바인딩={(owner == null ? "적립(다음 취득 체인 소비)" : "즉시")}");
        }

        /// <summary>[239차] 조준 카메라 자가 수렴 채택 API — PlayerCombat.ResolveBowAimCamera 3티어가
        /// 씬 전수 순회로 발견한 합격 카메라를 팔로우 카메라(단일 진실원)로 입양한다. 정적 바인딩과
        /// 실렌더 카메라가 어긋난 잔여 경로를 런타임에서 봉합하는 목적. null·현 바인딩 동일 시 무시(멱등).
        /// 로그 1행.</summary>
        public static void AdoptFollowCamera(Camera c)
        {
            if (c == null) return;                          // 무효 채택 무시 — 자가 치유 루프가 후속 바인딩 담당
            if (ReferenceEquals(FollowCamera, c)) return;   // 현 바인딩 동일 — 재할당·로그 스팸 방지
            FollowCamera = c;
            Debug.Log($"[PlayerMovement][239차] 조준 카메라 자가 수렴 — 팔로우 카메라 입양 '{c.name}'(id={c.GetInstanceID()})");
        }

        /// <summary>[214차 P2] 등록 카메라 바인딩 — 취득 체인의 Camera.main/anyCamera 바인딩과 동일 세팅
        /// (_camera/_cameraTransform/FollowCamera/_defaultFOV — [253차 P-A1] 구 원위치 복원 필드 폐기).
        /// 중복 구현 방지용
        /// 단일 진입점(RegisterFollowCamera 즉시 바인딩 + 적립분 소비 양쪽에서 소비).</summary>
        private void BindRegisteredFollowCamera(Camera cam)
        {
            _camera = cam;
            _cameraTransform = cam.transform;
            _trackedCameraTransform = _cameraTransform;   // [240차] TrackedAimCamera 정적 미러 동기화
            FollowCamera = cam;   // [P206-P5] 렌더 카메라 정적 노출
            _defaultFOV = cam.fieldOfView;
            // [253차 P-A1] 구 원위치 복원 필드 캡처 폐기 — 스폰 포즈 복원 기록자 제거(필드 주석 근거).
        }

        // [248차] T0-3 외부 기록자 감사 상태 — static 유지(이중 PlayerMovement 인스턴스가 같은 카메라를
        //   경쟁 기록하는 248차 후보 (a)를 교차 관측하기 위함). 초기화 판정은 별도 bool 없이
        //   "_lastWrittenPos != Vector3.zero" 플래그로 대체한다(신규 static 필드 2개 한도 준수).
        //   [252차 P-A] rot 대조용 _lastWrittenRot 1개 추가(관측 전용 — 로직 무변경, 총 3개).
        private static Vector3 _lastWrittenPos;    // 마지막 감사 기준 우리 기록 위치(_camSmoothPos 최종 대입값)
        private static float _lastWriterAuditTime;  // 감사 경고 0.5초 스로틀 기준 시각(Time.time) — [252차 P-A] 1초→0.5초
        private static Vector3 _lastWrittenRot;    // [252차 P-A] 마지막 감사 기준 우리 기록 회전(Euler) — rot 동결 판별용(관측 전용)
        private static bool _camPhaseProbeAttached;  // [252차 P-A] 위상 포렌식 프로브 부착 1회 가드(관측 전용 — 부착만, 로직 무변경)

        private void ApplyFollowCamera()
        {
            // [125차 후속27 R-A] 관전 세션 중 추적 기록 금지 — 락 세션 플래그 게이트(1차 차단).
            //   근거: 락 로그 — Update 페이즈에서 매 프레임 (0,0,0) 기록(파괴/무효 대상 참조 패턴 의심).
            if (ArenaSpectatorCameraLock.Active) return;

            if (CameraFollowSuppressed) return;
            // DialogueCameraDirector.Begin=true / End=false. 대화 프레이밍이 매 프레임 덮어써지던
            // 결함1의 단일 수정점 — 다른 프레이밍 수리는 이 게이트 없이 화면에 도달할 수 없다.
            if (CameraFollowSuppressed) return;
            // ── [207차 P1 / 214차 P2 갱신] 자가 치유 바인딩(1) — 파괴·비활성·미바인딩 경량 검증(매 프레임, 할당 없음) ──
            // _cameraTransform 파괴(fake-null) 또는 _camera 파괴/컴포넌트 비활성화/계층 비활성화 상태면
            // Awake와 동일한 취득 체인(①셋업 등록 적립분 → Camera.main → anyCamera 태그 부여)을 재실행해
            // 재바인딩한다. [214차 P2] 신규 생성 분기는 제거됐다 — 미발견 시 null 유지 + 스로틀 로그,
            // 이 루프가 매 프레임 재시도하므로 셋업 부트가 만든 실렌더 카메라 출현 시 수 프레임 내 바인딩.
            // 로그는 실제 전이(참조 변화) 시 1회만 — 매 프레임 스팸 금지.
            if (_cameraTransform == null || _camera == null
                || !_camera.isActiveAndEnabled || !_camera.gameObject.activeInHierarchy)
            {
                Camera prevCamera = _camera;
                Transform prevTransform = _cameraTransform;
                BindFollowCameraFromScene();   // 기존 취득 체인 재사용(추출 공유 — 중복 신설 금지)
                if (!ReferenceEquals(prevCamera, _camera) || !ReferenceEquals(prevTransform, _cameraTransform))
                    Debug.Log($"[PlayerMovement][207차] 팔로우 카메라 자가 치유 재바인딩 — " +
                        $"이전={(prevCamera == null ? "<파괴/부재>" : prevCamera.name)} → " +
                        $"신규={_camera.name}(id={_camera.GetInstanceID()}) (취득 체인 재실행)");
            }
            // [214차 P2] 방어 갱신 — 취득 체인의 신규 생성 분기가 제거되어 미발견 시 바인딩은 null일 수 있다.
            // null이면 이번 프레임 추적 적용을 건너뛴다(다음 프레임 자가 치유 재시도 — 프레임 단위 내성).
            if (_cameraTransform == null) return;

            // ── [207차 P1] 자가 치유 바인딩(2) — 실렌더(이동 대상) 카메라 확정 후 단일 진실원 동기화 ──
            // LateUpdate가 실제로 매 프레임 이동시키는 카메라 = _cameraTransform 소속 인스턴스. 이것이
            // 조준의 단일 진실원이다. _camera/FollowCamera가 어긋나 있으면(세션 잔존/원점 매몰 카메라가
            // Camera.main을 탈취한 P0 실측 사례) 여기서 실렌더 카메라로 수렴시킨다 — 변경 시에만 할당
            // (매 프레임 재할당 금지, 프레임 예산 보호). Awake 바인딩 경로는 초기값 제공용 무손상.
            if (SyncFollowBindingsToRendered(_cameraTransform.GetComponent<Camera>(), _camera, out Camera syncedCamera))
                _camera = syncedCamera;

            // ── [207차 P1] 자가 치유 바인딩(3) — FollowCamera=_camera 불변식 매 프레임 유지 ──
            // (2)가 실렌더 정합을 먼저 보장하므로 평시 no-op. 렌더 컴포넌트 소실 등 잔여 틈에서는
            // _camera 기준으로 정적 노출을 동기화해 조준 참조가 실바인딩과 어긋나지 않게 한다.
            if (_camera != null && !ReferenceEquals(FollowCamera, _camera))
                FollowCamera = _camera;

            // ── 카메라가 본/프롭의 자식으로 저장돼 있으면 분리 (과거 세션 잔재) ──
            // 부모가 본이면 애니메이션/이동에 카메라가 끌려가 추적이 깨진다. 루트로 분리 후 월드 추적.
            if (!_cameraUnparented && _cameraTransform.parent != null)
            {
                _cameraTransform.SetParent(null, true); // worldPositionStays
                _cameraUnparented = true;
                Debug.LogWarning($"[PlayerMovement] 카메라 부모 분리: '{_cameraTransform.parent?.name}'에서 루트로 (본 부착 잔해 제거)");
            }

            // Cinemachine 완전 차단 (1회): vcam 비활성 + Brain 비활성(문자열/순회 이중화)
            if (!_cinemachineDisabled)
            {
                _cinemachineDisabled = true;

                var vcam = GameObject.Find("Player Camera");
                if (vcam != null && vcam != gameObject)
                {
                    vcam.SetActive(false);
                    Debug.Log("[PlayerMovement] vcam('Player Camera') 비활성 — Follow null로 카메라 고정되던 원인 차단");
                }

                bool brainFound = false;
                var brain = _camera.GetComponent("CinemachineBrain") as Behaviour;
                if (brain != null) { brain.enabled = false; brainFound = true; }
                if (!brainFound)
                {
                    foreach (var comp in _camera.GetComponents<Component>())
                    {
                        if (comp != null && comp.GetType().Name == "CinemachineBrain")
                        {
                            ((Behaviour)comp).enabled = false;
                            brainFound = true;
                            break;
                        }
                    }
                }
                Debug.Log($"[PlayerMovement] CinemachineBrain 비활성={brainFound} → 탑다운 카메라가 플레이어 추적");

                // 구버전 TopDownCameraController가 LateUpdate에서 transform을 덮어써
                // 피치가 ±10°로 고정(사실상 정지)되는 원인 — 제거한다. (같은 namespace 참조)
                var tdc = _camera.GetComponent<TopDownCameraController>();
                if (tdc != null)
                {
                    Object.Destroy(tdc);
                    Debug.Log("[PlayerMovement] 구버전 TopDownCameraController 제거 — 피치가 덮어써져 정지하던 원인 차단");
                }
            }

            // [237차] 탑승 중 카메라 yaw가 말 yaw를 지수 평활 추종 — 사용자 지시: 탑승 시 말+플레이어 시야가 커서에 따라 이동.
            // 말은 MountLocomotion 커서 조향으로 회전하므로 카메라 추종만으로 시야가 커서 방향으로 스윙한다. 하차 시 게이트 미실행 — 오빗 연속성 유지(스냅백 없음).
            if (HorseMountSystem.IsMounted)
            {
                Transform mountedHorse = HorseMountSystem.MountedHorseRoot;
                if (mountedHorse != null)
                    _camYaw = Mathf.LerpAngle(_camYaw, mountedHorse.eulerAngles.y,
                        1f - Mathf.Exp(-MountCamYawFollowRate * Time.deltaTime));
            }

            Transform playerT = transform;
            Quaternion orbitRot = Quaternion.Euler(_camPitch, _camYaw, 0f);
            Vector3 camPos = playerT.position + new Vector3(0f, 1.4f, 0f) + orbitRot * new Vector3(0f, 0f, -_camDistance);

            // 카메라가 지형 밑으로 못 가게 지표면 위 0.6m 유지
            // 2026-09-09(3) FIX: 실내 씬(IndoorScene) 활성 시 클램프 스킵 — 실내는 본 지형(y≈42) 아래 y=0에 있고,
            // 클램프가 카메라를 지표 위로 밀어올려 지형 표면만 보이던 것이 "실내 렌더링 실패"의 원인.
            // 지형 메시는 아래에서 보면 컬링되어 실내가 정상 렌더된다.
            try
            {
                bool indoorActive = UnityEngine.SceneManagement.SceneManager.GetSceneByName("IndoorScene").isLoaded;
                if (!indoorActive)
                {
                    float gY = 1f + ProjectName.Systems.TerrainGenerator.GetHeightAt(
                        camPos.x, camPos.z, ProjectName.Core.Data.BiomeType.Plains, 42);
                    if (camPos.y < gY + 0.6f) camPos.y = gY + 0.6f;
                }
            }
            catch (System.Exception) { }

            // [248차] T0-3 외부 기록자 감사 — 위치 쓰기 직전 진입 시점 캡처(로직 무변경, 관측 전용).
            // [252차 P-A] 회전 진입값 동시 캡처 — 외부 기록자가 pos+rot을 생성 포즈로 되돌림 252차 실측에 따른
            //   rot 동결 판별용(판독 전용). posBefore는 [FollowProbe] enter= 병기(메서드 말미 actual 로그)에도 재사용.
            Vector3 posBefore = _cameraTransform.position;
            Vector3 rotBefore = _cameraTransform.eulerAngles;   // [252차 P-A] 진입 시점 회전(Euler)

            _cameraTransform.position = camPos;
            // 2026-09-09(3): 카메라 위치/시선 평활 — 직접 대입 스냅 제거(부드러운 추적)
            if (_camSmoothPos.sqrMagnitude < 0.001f) _camSmoothPos = camPos;
            _camSmoothPos = Vector3.Lerp(_camSmoothPos, camPos, 1f - Mathf.Exp(-14f * Time.deltaTime));
            _cameraTransform.position = _camSmoothPos;

            // [248차] T0-1 스탬프 — 최종 대입(_camSmoothPos) 블록 끝에서 기록 프레임 갱신(기본 -1).
            //   감사 판정은 스탬프 갱신 '직전' 간격 스냅샷으로 수행한다(억제 간극 후 재개 프레임에서
            //   간격>2가 성립 — 248차 후보 (b) CameraFollowSuppressed 토글 간극 관측점).
            int writerFrameGap = Time.frameCount - _lastFollowWriteFrame;
            _lastFollowWriteFrame = Time.frameCount;

            // [252차 P-A] 감사 조건 완화 — writerFrameGap>2 게이트 제거(간격 무관 평가). 252차 실측: 대입은
            //   매 프레임 실행(간격=1)이라 구 게이트가 영구 무음이었다. 스로틀 1초→0.5초로 단축해
            //   posBefore≠_lastWrittenPos>0.5m가 스로틀 주기마다 관측된다(리셋 빈도·시점 위상 판별 재료).
            //   rot 진입값(Euler)·직전 기록 rot·playerPos 병기 — rot 동결 여부를 한 줄에서 판별.
            //   판정 후 기록을 갱신한다(출력 여부와 무관 — 다음 프레임 비교 기준 확보).
            if (_lastWrittenPos != Vector3.zero
                && Vector3.Distance(posBefore, _lastWrittenPos) > 0.5f
                && Time.time - _lastWriterAuditTime >= 0.5f)
            {
                _lastWriterAuditTime = Time.time;
                // [252차 P-A] 리셋 감지 순간 — 판독 전용 위상 포렌식 프로브를 카메라 GO에 동적 부착(1회 한정).
                //   AddComponent만 수행(신규 GO 생성/DontDestroyOnLoad 없음 — 파괴 수명은 카메라 GO를 따라감).
                //   프로브가 5초간 Update/LateUpdate/렌더 직전(onPreCull + URP beginCameraRendering) 위상별
                //   pos/localPos/parent를 기록해 리셋 발생 위상을 특정한다(스로틀: 변화 즉시/무변화 0.25s 심박).
                if (!_camPhaseProbeAttached && _cameraTransform != null)
                {
                    _camPhaseProbeAttached = true;
                    CameraPhaseProbe252.Attach(_cameraTransform);
                }
                Debug.LogWarning($"[CameraWriterAudit] 외부 기록자 의심 — {writerFrameGap}프레임 전 기록={_lastWrittenPos:F1} → 진입 시={posBefore:F1} rot진입(Euler)={rotBefore:F0} 직전기록rot={_lastWrittenRot:F0} playerPos={playerT.position:F1} parent={(_cameraTransform.parent != null ? _cameraTransform.parent.name : "<루트>")} localPos={_cameraTransform.localPosition:F1} t2w={(_cameraTransform.parent != null ? _cameraTransform.parent.TransformPoint(_cameraTransform.localPosition) : _cameraTransform.localPosition):F1}");   // [252차 P-A] parent/localPos 병기 — CombatCameraEffects localPosition 산술 대조용(로컬/월드 불일치 판별 재료). t2w=parent 기준 로컬→월드 재구성값(≠진입 pos면 좌표계 이중 기록자)
            }
            _lastWrittenPos = _camSmoothPos;   // [248차] 기록 갱신 — 감사 판정 후
            Vector3 lookTarget = playerT.position + new Vector3(0f, 1.2f, 0f);
            _cameraTransform.rotation = Quaternion.LookRotation(lookTarget - _camSmoothPos);
            _lastWrittenRot = _cameraTransform.eulerAngles;   // [252차 P-A] 기록 갱신 — rot 감사 대조 기준(관측 전용, 로직 무변경)

            // 추적 진단 (처음 10회, 2초 간격): 카메라가 실제로 플레이어를 따라가는지 수치 확인
            _followProbeTimer += Time.deltaTime;
            if (_followProbeTimer >= 2f && _followProbeCount < 10)
            {
                _followProbeTimer = 0f;
                _followProbeCount++;
                Debug.Log($"[FollowProbe#{_followProbeCount}] camPos={camPos:F1} playerPos={playerT.position:F1} dist={Vector3.Distance(camPos, playerT.position):F1}m" +
                    $" actual={_cameraTransform.position:F1} suppressed={CameraFollowSuppressed}" +
                    $" enter={posBefore:F1}");   // [248차] T0-2 — camPos는 계산치이므로 실제 transform.position 병기(원점 매몰 감별) / [252차 P-A] enter=진입 시점 pos 병기 — actual(LateUpdate 종료) vs 다음 프레임 진입 posBefore 대조로 같은 LateUpdate 내 후순위 기록자 판별
            }
        }

        // 캐디거 지형 로그: 카메라 전방 raycast로 화면이 실제 뭘 보는지 수회 확정
        private int _camProbeCount = 0;
        private float _camProbeTimer = 0f;
        private void CamForwardProbe()
        {
            if (_cameraTransform == null) return;
            // 처음 5회만, 0.3초 간격으로 로그
            if (_camProbeCount >= 5) return;
            _camProbeTimer += Time.deltaTime;
            if (_camProbeTimer < 0.3f) return;
            _camProbeTimer = 0f;

            Vector3 o = _cameraTransform.position + _cameraTransform.forward * 1f;
            bool hit = Physics.Raycast(o, _cameraTransform.forward, out RaycastHit h, 40f, ~0, QueryTriggerInteraction.Ignore);
            _camProbeCount++;

            string matName = "-";
            if (hit && h.collider != null)
            {
                var mrTmp = h.collider.GetComponent<MeshRenderer>();
                if (mrTmp != null && mrTmp.sharedMaterial != null)
                    matName = mrTmp.sharedMaterial.name;
                else
                    matName = "(재질없음:" + h.collider.gameObject.name + ")";
            }

            Debug.Log($"[CamProbe#{_camProbeCount}] 카메라방향(정면40m)={hit} 대상={(hit && h.collider != null ? h.collider?.gameObject.name + " y=" + h.point.y.ToString("F2") : "없음(허공)")} 재질={matName}");
            Debug.Log($"[CamProbe#{_camProbeCount}] camPos=({_cameraTransform.position.x:F1},{_cameraTransform.position.y:F1},{_cameraTransform.position.z:F1}) fwd=({_cameraTransform.forward.x:F2},{_cameraTransform.forward.y:F2},{_cameraTransform.forward.z:F2})");
        }

        // 지형 상태 지속 감시 + 자동 복구: Ground_Inner가 언제/왜 안 보이게 되는지 포착
        // 감시 대상은 Ground_Inner 전용(GameObject.Find). 주의: 청크 완료 시 renderer 비활성은
        // RuntimeTerrainChunkManager의 정상 동작이므로 복구하지 않는다(오판 시 구/신 지형 이중 렌더).
        // 활성(activeInHierarchy)·메시 파손만 감시/복구한다.
        private string _lastGroundState = "";
        private GameObject _groundWatchCache;
        private void WatchAndFixGround()
        {
            if (_groundWatchCache == null)
                _groundWatchCache = GameObject.Find("Ground_Inner");
            var g = _groundWatchCache;
            if (g == null)
            {
                if (_lastGroundState != "GONE")
                {
                    Debug.LogWarning("[GroundWatch] Ground_Inner가 씬에서 사라짐!");
                    _lastGroundState = "GONE";
                }
                return;
            }

            var mrW = g.GetComponent<MeshRenderer>();
            var mfW = g.GetComponent<MeshFilter>();
            string state = $"active={g.activeInHierarchy} mrEnabled={(mrW != null ? mrW.enabled.ToString() : "noMR")} mesh={(mfW != null && mfW.sharedMesh != null ? mfW.sharedMesh.name : "NULL")} vtx={(mfW != null && mfW.sharedMesh != null ? mfW.sharedMesh.vertexCount : 0)}";

            if (state != _lastGroundState)
            {
                Debug.Log($"[GroundWatch] 상태변화: {state}");
                _lastGroundState = state;
            }

            // 자동 복구: 비활성/메시없음이면 즉시 복구.
            // renderer 비활성(mrW.enabled==false)은 청크 매니저의 정상 완료 동작이므로 broken에 넣지 않음.
            bool broken = !g.activeInHierarchy || (mfW == null || mfW.sharedMesh == null);
            if (broken)
            {
                if (!g.activeSelf) g.SetActive(true);
                Debug.LogWarning($"[GroundWatch] 지형 상태 이상 감지 → 자동 복구 시도: {state}");
            }
        }


        /// <summary>
        /// 지형 높이 함수(GetHeightAt)로 현재 x,z의 지표면 세계 y를 계산해,
        /// 점프 중이 아닐 때 플레이어를 지표면 위에 "온전히 서게" 고정한다.
        /// NOTE: CharacterController position = 캡슐 중심(height 2)이므로
        ///       position.y = 표면 + height/2 여야 캡슐 바닥이 지면에 닿는다.
        ///       (이전 표면+0.05는 캡슐 하단 1m가 지형에 파묻혀 위에서 안 보였음)
        /// </summary>
        private void ClampToGroundByHeight()
        {
            if (_controller == null) return;

            if (ProjectName.Core.UITransitionState.IndoorActive) return;   // [146차 P1] 실내는 지형 공식 클램프 금지 — 실내 바닥은 물리 접지 단일 소스(프로브 실측: 월드 공식이 실내에서 플레이어를 바닥 위 1.2m에 영구 부유시킴)

            // 점프 중에는 지표면 고정하지 않음 (점프 상승)
            if (_isJumping) return;

            // ── 1) 물리 접촉 우선 ──
            // CC가 아직 접지 안 됐고 중력 하강 중이면 소량 하강 Move로 지형/데코/건물 콜라이더와
            // 실제 충돌하도록 유도. 데코 위에 서 있으면 여기서 자연 접지된다.
            if (!_controller.isGrounded && _verticalVelocity <= 0f && !_isRolling)
            {
                _controller.Move(Vector3.down * 0.05f);
                if (_controller.isGrounded)
                {
                    _verticalVelocity = -2f;   // 접지 규약 (적은 하강속도로 접지 유지)
                    _isGrounded = true;
                    return;                    // 물리 접지 성공 — 수식 개입 없음
                }
            }

            // ── 2) 이탈/추락 안전망 (수식, GetHeightAt = 지형 표면 함수) ──
            // 지형 메시는 TerrainTextureApplier가 GetHeightAt으로 재표본되므로 GetHeightAt은
            // 지형 표면과 정확히 일치. 물리 접지가 실패했을 때만 수식으로 구제한다.
            // (데코/건물 콜라이더 위에 서 있으면 feetY > formulaY라 여기 본문에 안 걸림 → 자연 유지)
            float formulaY;
            try
            {
                formulaY = 1f + ProjectName.Systems.TerrainGenerator.GetHeightAt(
                    transform.position.x, transform.position.z,
                    ProjectName.Core.Data.BiomeType.Plains, 42);
            }
            catch (System.Exception) { formulaY = 1.24f; }

            // 캡슐 바닥(feet) = center - height/2
            float feetY = transform.position.y - _controller.height * 0.5f;

            if (feetY < formulaY - 0.5f)
            {
                // 지표면보다 0.5m+ 아래 = 지형 콜라이더 유실 등 낙하 위험 → 수식으로 복귀
                transform.position = new Vector3(
                    transform.position.x,
                    formulaY + _controller.height * 0.5f + 0.02f,
                    transform.position.z);
                _verticalVelocity = 0f;
                _isGrounded = true;
            }
            else if (feetY < formulaY + 0.02f)
            {
                // 소량 파묻힘(캡슐 바닥이 지표면 살짝 아래) → 표면 위로 정렬
                transform.position = new Vector3(
                    transform.position.x,
                    formulaY + _controller.height * 0.5f + 0.02f,
                    transform.position.z);
                _verticalVelocity = -2f;
                _isGrounded = true;
            }
            // feetY ≥ formulaY+0.02 (데코 위, 구릉 정상 등) → 개입 안 함 — CC가 물리 접지 유지
        }

        /// <summary>
        /// T2B-2 경사 정렬(가벼운 개선): 접지 + 이동 중일 때 지형 경사 방향으로 몸을 최대 ±6°까지만 기울인다.
        /// 법선은 ClampToGroundByHeight와 동일한 TerrainGenerator.GetHeightAt 인접 표본(±0.5m)으로
        /// 수학적으로 추정 — 물리 쿼리 없음, 결정론적, 추가 콜라이더 비용 없음.
        /// 데코/건물 위(feetY가 지형 표면과 1m 이상 괴리)에서는 개입하지 않고, Slerp로 서서히
        /// 들어가고 나오므로 조준/이동의 요(yaw) 회전과 충돌하지 않는다(피치/롤만 미세 보정).
        /// </summary>
        private void ApplySlopeAlignment()
        {
            if (_controller == null || _isRolling) return;

            if (ProjectName.Core.UITransitionState.IndoorActive) return;   // [146차 P1] 실내는 지형 공식 클램프 금지 — 실내 바닥은 물리 접지 단일 소스(프로브 실측: 월드 공식이 실내에서 플레이어를 바닥 위 1.2m에 영구 부유시킴)

            // 개입 조건(접지+이동 중) 벗어남 → 기울임을 서서히 해제(요 회전은 조준/이동 로직 소관)
            if (_isJumping || !_isGrounded || _smoothedPlanarSpeed < 0.1f)
            {
                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    Quaternion.Euler(0f, transform.eulerAngles.y, 0f),
                    SlopeAlignSpeed * Time.deltaTime);
                return;
            }

            float hC, hX, hZ;
            try
            {
                hC = ProjectName.Systems.TerrainGenerator.GetHeightAt(
                    transform.position.x, transform.position.z,
                    ProjectName.Core.Data.BiomeType.Plains, 42);
                hX = ProjectName.Systems.TerrainGenerator.GetHeightAt(
                    transform.position.x + 0.5f, transform.position.z,
                    ProjectName.Core.Data.BiomeType.Plains, 42);
                hZ = ProjectName.Systems.TerrainGenerator.GetHeightAt(
                    transform.position.x, transform.position.z + 0.5f,
                    ProjectName.Core.Data.BiomeType.Plains, 42);
            }
            catch (System.Exception) { return; }

            // 지형이 아닌 곳(데코/건물 위)은 높이 함수 기울기가 무의미 → 건너뜀
            float formulaY = 1f + hC;
            float feetY = transform.position.y - _controller.height * 0.5f;
            if (Mathf.Abs(feetY - formulaY) > 1f) return;

            // 표면 법선 추정: n = (-dh/dx, 1, -dh/dz)
            const float sample = 0.5f;
            Vector3 normal = new Vector3(-(hX - hC) / sample, 1f, -(hZ - hC) / sample).normalized;

            // 요(yaw)는 현재값 유지, 경사 성분만 피치/롤로 미세 반영 (각 ±6° 클램프 — 과한 기울기 방지)
            float yaw = transform.eulerAngles.y;
            Quaternion yawOnly = Quaternion.Euler(0f, yaw, 0f);
            Vector3 fwd = yawOnly * Vector3.forward;
            Vector3 rgt = yawOnly * Vector3.right;
            float pitchDeg = Mathf.Atan2(Vector3.Dot(fwd, normal), normal.y) * Mathf.Rad2Deg; // + = 전방 내리막
            float rollDeg = Mathf.Atan2(Vector3.Dot(rgt, normal), normal.y) * Mathf.Rad2Deg;  // + = 우측 내리막
            if (Mathf.Abs(pitchDeg) < 1.5f && Mathf.Abs(rollDeg) < 1.5f)
            {
                // 준평지 — 기울임 없이 서서히 직립 복귀
                transform.rotation = Quaternion.Slerp(transform.rotation, yawOnly, SlopeAlignSpeed * Time.deltaTime);
                return;
            }
            pitchDeg = Mathf.Clamp(pitchDeg, -SlopeTiltMaxDeg, SlopeTiltMaxDeg);
            rollDeg = Mathf.Clamp(rollDeg, -SlopeTiltMaxDeg, SlopeTiltMaxDeg);

            Quaternion tiltTarget = Quaternion.Euler(pitchDeg, yaw, -rollDeg);
            transform.rotation = Quaternion.Slerp(transform.rotation, tiltTarget, SlopeAlignSpeed * Time.deltaTime);
        }

        /// <summary>
        /// 아래로 Raycast/SphereCast 해 지면 표면을 찾고,
        /// 플레이어 발이 지면보다 아래로 내려가면 그 표면 바로 위(0.05m)로 y를 강제로 교정한다.
        /// 물리 시뮬레이션 충돌(shrl)에 의존하지 않아 CharacterController가 뚫어도 항상 작동한다.
        /// 아래 지면이 없으면(낭떠러지) 하늘로 안 올리고 그대로 둔다.
        /// </summary>
        private void ClampToGround()
        {
            if (_controller == null) return;

            // 오리진을 발 아래가 아니라 살짝 위에서 시작해, 그 아래 지면(RaycastAll)을 찾는다.
            // 플레이어 자신(CharacterController/Collider)의 콜라이더는 지면이 아니므로 반드시 무시한다.
            const float searchDistance = 4f;
            Vector3 origin = new Vector3(transform.position.x, transform.position.y + 0.3f, transform.position.z);

            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, searchDistance, ~0, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) return;

            // 자기 자신이 아닌 가장 가까운 지면 hit를 찾는다.
            // (RaycastAll 결과는 거리순이 아니므로, 자기 자신을 제외한 최근접을 선택)
            RaycastHit groundHit = default;
            bool found = false;
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider == null) continue;
                // 자기 자신(이 GameObject 또는 자식)은 건너뜀
                if (h.collider.transform.IsChildOf(transform) || h.collider.transform == transform)
                    continue;
                if (h.distance < best)
                {
                    best = h.distance;
                    groundHit = h;
                    found = true;
                }
            }
            if (!found) return;

            float surfaceY = groundHit.point.y + 0.05f;   // 발이 지면 위 0.05m
            float playerFootY = transform.position.y;

            // 점프/낙하가 아닐 때, 발이 지면과 가까우면(아래거나 바로 위 0.15m) 표면에 고정.
            bool belowOrNear = playerFootY < surfaceY + 0.15f;
            bool airborne = playerFootY > surfaceY + 0.5f; // 지면 위 0.5m 이상은 강제 안함
            if (belowOrNear && !airborne)
            {
                transform.position = new Vector3(transform.position.x, surfaceY, transform.position.z);
                _verticalVelocity = 0f;
                _isGrounded = true;
            }
        }

        /// <summary>
        /// 카메라 흔들림 트리거
        /// </summary>
        /// [133차] public 전환 — GatherFeedbackSystem이 채집 타격 시 호출(바디 무변경, 내부 호출 유지).
        public void TriggerCameraShake(float duration, float intensity)
        {
            // 진행 중인 흔들림보다 강한 효과만 덮어쓰기 (약한 효과는 무시)
            if (_cameraShakeTimer > 0f && intensity <= _cameraShakeIntensity)
                return;

            _cameraShakeTimer = duration;
            _cameraShakeDuration = duration;
            _cameraShakeIntensity = intensity;
        }

        /// <summary>
        /// 카메라 흔들림 효과 처리 — [253차 P-A1] 월드 additive 오프셋(스폰 포즈 복원 폐기).
        /// 구 구현은 흔들림 활성 여부와 무관하게 매 프레임 구 원위치 복원 필드(바인드 시점
        /// 캡처 = 스폰 포즈)으로 localPosition을 되돌려 LateUpdate 팔로우 기록(ApplyFollowCamera)과
        /// 충돌했다 — 카메라는 루트(localPosition==position)라 Update 위상 라이브 트랜스폼이 스폰 포즈로
        /// 동결됐고, 같은 프레임 Update 위상의 조준([BowAim])이 그 오염값을 소비했다(252차 실측 근원 —
        /// 필드 선두 주석의 3점 실측 참조). 수리: 마지막 적용분을 strip 후 신규 오프셋을 얹는 additive
        /// 방식(CombatCameraEffects 80-P5 선례 동일 패턴). 팔로우 활성 시 본 쓰기는 같은 프레임
        /// LateUpdate가 덮어쓰므로 렌더 무영향(현행과 동일), 억제(대화/관전) 중에는 프레이밍 위에
        /// 정상 additive 셰이크로 동작한다. 불변 계약: 비활성+오프셋 0 상태에서는 카메라 위치를
        /// 일절 기록하지 않는다(외부 기록자 재발 방지).
        /// </summary>
        private void HandleCameraShake()
        {
            if (_cameraTransform == null) return;   // [253차 P-A1] 무바인딩 프레임 — 위치 일절 무기록
            if (_cameraShakeTimer > 0f)
            {
                _cameraShakeTimer -= Time.deltaTime;

                float progress = 1f - (_cameraShakeTimer / Mathf.Max(_cameraShakeDuration, 0.001f));
                float decay = 1f - Mathf.Clamp01(progress);
                float shakeAmount = _cameraShakeIntensity * decay;

                Vector3 shakeOffset = new Vector3(
                    Random.Range(-1f, 1f) * shakeAmount,
                    Random.Range(-1f, 1f) * shakeAmount,
                    Random.Range(-1f, 1f) * shakeAmount
                );

                // [253차 P-A1] additive — 현재 월드 위치에서 직전 적용분을 strip 후 신규 오프셋을 얹는다.
                //   스폰 포즈로 되돌리지 않는다 — 원위치 복원은 ApplyFollowCamera의 LateUpdate 기록이 담당.
                Vector3 basePos = _cameraTransform.position - _cameraShakeLastOffset;
                _cameraTransform.position = basePos + shakeOffset;
                _cameraShakeLastOffset = shakeOffset;
            }
            else if (_cameraShakeLastOffset != Vector3.zero)
            {
                // [253차 P-A1] 흔들림 종료 — 직전 오프셋만 제거(팔로우 기록이 원위치를 소유 — 임의 복원 금지).
                _cameraTransform.position -= _cameraShakeLastOffset;
                _cameraShakeLastOffset = Vector3.zero;
            }
        }

        /// <summary>
        /// 대쉬 중 카메라 효과 — FOV 증가, 비네트 효과 (화면 어두워짐)
        /// </summary>
        private void HandleDashCameraEffect()
        {
            if (_camera == null) return;

            if (_isDashing && _stamina > 0f)
            {
                // FOV 10% 증가
                float targetFOV = _defaultFOV * _dashFOVMultiplier;
                _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, targetFOV, Time.deltaTime * 5f);
            }
            else
            {
                // FOV 복구
                _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, _defaultFOV, Time.deltaTime * 5f);
            }
        }

        /// <summary>
        // [P22-5 수리] IMGUI 스태미나 바 삭제 — 좌하단 UTK 원형 게이지(StatusGaugesUTK)로 대체.
        //   OnGUI/DrawingStaminaBar 전면 제거 (IMGUI HUD 은퇴 규약).

        /// <summary>
        /// Phase 8.3: 발소리 처리 — 땅에 닿고 이동 중일 때 0.5초 간격
        /// FootstepSoundController가 존재하면 해당 컴포넌트에 위임 (표면 인지, 속도별 간격)
        /// </summary>
        private void HandleFootstepSound()
        {
            // FootstepSoundController가 존재하면 자체 발소리 처리 생략
            // (표면 인지 및 속도별 간격을 지원하는 더 정교한 버전이 처리함)
            if (TryGetComponent<FootstepSoundController>(out _))
                return;

            if (!_isGrounded) return;

            // CharacterController.velocity로 실제 이동 속도 확인
            Vector3 velocity = _controller != null ? _controller.velocity : Vector3.zero;
            velocity.y = 0f; // 수직 속도 제외

            if (velocity.magnitude > 0.5f)
            {
                _footstepTimer += Time.deltaTime;
                if (_footstepTimer >= 0.5f)
                {
                    _footstepTimer = 0f;
                    SoundEffectManager.Instance?.PlaySFX(SoundEffectManager.SFXType.Footstep);
                }
            }
            else
            {
                // 정지 시 타이머 리셋 (다음 이동 시 바로 첫 발소리)
                _footstepTimer = 0f;
            }
        }

        // --- public 속성 (테스트용, UI 표시용) ---
        public float WalkSpeed => _walkSpeed;
        public float RunSpeed => _runSpeed;
        public float DashSpeed => _dashSpeed;
        public float JumpHeight => _jumpHeight;
        public bool IsSprinting
        {
            get
            {
                // [132차] 달리기=WASD 더블탭 래치(Shift 홀드 폐지) — 래치 활성 + 실제 이동 중이면 달리기.
                // 사용처: SoundRefinement 발소리 인터벌(IsDashing → IsSprinting 순 판정, 의미 유지).
                return IsDoubleTapRunActive && _moveDirection.magnitude > 0.1f;
            }
        }
        public bool IsDashing => _isDashing;
        /// <summary>[132차] 더블탭 달리기 래치 활성 여부 — 더블탭한 방향키를 누르는 동안 true(달리기 판정 근거).</summary>
        public bool IsDoubleTapRunActive => _doubleTapRunLatched[0] || _doubleTapRunLatched[1]
            || _doubleTapRunLatched[2] || _doubleTapRunLatched[3];
        public bool IsJumping => _isJumping;

        /// <summary>T-D3 이동 파라미터 확장: 로컬(캐릭터 기준) 이동 벡터(X=측면, Z=전후). 입력 없으면 zero.</summary>
        public Vector3 LocalMoveDirection
        {
            get
            {
                if (_moveDirection.sqrMagnitude < 0.0001f) return Vector3.zero;
                Vector3 local = transform.InverseTransformDirection(new Vector3(_moveDirection.x, 0f, _moveDirection.z));
                return new Vector3(Mathf.Clamp(local.x, -1f, 1f), 0f, Mathf.Clamp(local.z, -1f, 1f));
            }
        }
        public Vector3 Velocity => _controller != null ? _controller.velocity : Vector3.zero;

        public float InteractionRadius => _interactionRadius;

        // --- 스태미나 속성 ---
        public float Stamina => _stamina;
        public float MaxStamina => _maxStamina * PlayerStatusEffectSystem.MaxStaminaMultiplier();   // [63-B] 허기 시 최대 −30%
        public float StaminaRatio => _maxStamina > 0f ? Mathf.Clamp01(_stamina / _maxStamina) : 0f;
        public float StaminaEmptyTime => _staminaEmptyTime;

        // --- 속도 수정자 ---
        public float SpeedModifier { get => _speedModifier; set => _speedModifier = Mathf.Max(0.1f, value); }


        // --- 구르기 속성 ---
        public bool IsRolling => _isRolling;
        /// <summary>[132차] 마지막 구르기 종류 — StartRoll에서 설정, HumanoidClipDriver가 애니 분기에 사용. 기본값 Forward.</summary>
        public RollKind LastRollKind { get; private set; } = RollKind.Forward;

        // --- 웅크림/수영 속성 ---
        public bool IsCrouching => _isCrouching;
        public bool IsSwimming => _isSwimming;
        public float RollTimer => _rollTimer;
        public float RollDuration => _rollDuration;
        public float RollCooldown => _rollCooldown;
        public float LastRollTime => _lastRollTime;

        // --- 대쉬 속성 ---
        public float DashStaminaCost => _dashStaminaCost;
        public float StaminaRegenRate => _staminaRegenRate;
        public float StaminaRegenDelay => _staminaRegenDelay;

        public float RollSpeedMultiplier => _rollSpeedMultiplier;

        // ──────────────────────────────────────────────
        // IVelocityProvider 구현 (ProceduralAnimationController 연동)
        // ──────────────────────────────────────────────

        public Vector3 CurrentVelocity => _controller != null ? _controller.velocity : Vector3.zero;
        public float CurrentSpeed => _currentSpeed;
        public bool IsGrounded => _isGrounded;
    }
}