using UnityEngine;

namespace ProjectName.Systems
{
    /// <summary>
    /// [631차 — 유령 절차 부양] Ghost(유령) 정적 GLB 전용 무빙 컨트롤러.
    ///
    /// 근거: 유령 GLB는 리깅 미적용 정적 단일 노드 메시(skins=0 nodes=1 설계 계약 — VARCO
    ///       텍스처드 메시 출력 특성)로 본/애니메이션 클립이 없다. 따라서 클립 애니 경로
    ///       (MonsterClipAnimator/_AC 컨트롤러)가 성립하지 않으며, 절차 변환 경로로
    ///       부양(수직 왕복)·요(Yaw) 흔들림을 제공한다.
    ///
    /// 계약:
    ///  1) 외부 시스템 의존 0 — AnimalAI/MonsterClipAnimator 미사용. 부착된 트랜스폰의 로컬
    ///     기준 자세(최초 기준 캡처 시점)를 저장하고 순수 사인 수식으로 위치/회전을 재구성한다.
    ///  2) 결정론 계약(프로젝트 관례 — Random 0건): 부양 위상은 GameObject 이름 해시에서 유도.
    ///     같은 이름 → 같은 위상 → 재현 가능한 캡처/감사.
    ///  3) EvaluateOffsetY/EvaluateYawDeg/ApplyPose 순수 함수 공개 — 편집모드 감사
    ///     (Probe631LiftAudit)·캡처(Probe631SceneCapture)가 런타임 Update 없이 동일 수식을
    ///     재현한다(단일 수식 소스 — 프로브 복제 금지). 편집모드에서 Awake가 호출되지 않는
    ///     유니티 특성 대비 지연 초기화(Lazy Init)로 순수 함수 직접 호출을 지원한다.
    ///  4) 비활성화 시 기준 자세 복원 — 프리팹/씬 오염 방지.
    /// </summary>
    public class GhostFloatController : MonoBehaviour
    {
        [Header("부양(수직 왕복)")]
        [SerializeField] float bobAmplitude = 0.15f;   // 기준 높이 ± 진폭(m)
        [SerializeField] float bobPeriod = 2.4f;       // 왕복 주기(s)

        [Header("요(Yaw) 흔들림")]
        [SerializeField] float swayAmplitudeDeg = 4f;  // 좌우 회전 진폭(deg)
        [SerializeField] float swayPeriod = 3.1f;      // 흔들림 주기(s)

        [Header("동작")]
        [SerializeField] bool animateOnStart = true;

        Vector3 _baseLocalPos;
        Quaternion _baseLocalRot;
        float _phase;        // 이름 해시 유도 위상(rad) — 결정론
        bool _initialized;
        bool _animate = true;

        public bool Animate
        {
            get { return _animate; }
            set { _animate = value; if (!value) RestoreBase(); }
        }
        /// <summary>부양 진폭(m) — 감사/캡처 프로브 판독용.</summary>
        public float BobAmplitude { get { return bobAmplitude; } }
        /// <summary>부양 주기(s) — 감사/캡처 프로브 샘플 시각 산정용.</summary>
        public float BobPeriod { get { return bobPeriod; } }

        void Awake()
        {
            EnsureInit();
            _animate = animateOnStart;
        }

        void OnEnable()
        {
            EnsureInit();
        }

        void OnDisable()
        {
            RestoreBase();
        }

        void Update()
        {
            if (!_animate) return;
            ApplyPose(Time.time);
        }

        /// <summary>
        /// 지정 시각의 부양 자세를 즉시 적용(순수 함수 경로). 편집모드 프로브·테스트가
        /// Update 없이 동일 수식을 재현하는 공식 진입점. 미초기화 시 지연 초기화한다.
        /// </summary>
        public void ApplyPose(float time)
        {
            EnsureInit();
            transform.localPosition = _baseLocalPos + Vector3.up * EvaluateOffsetY(time);
            transform.localRotation = _baseLocalRot * Quaternion.Euler(0f, EvaluateYawDeg(time), 0f);
        }

        /// <summary>지정 시각의 수직 오프셋(m) — sin 기반 순수 함수.</summary>
        public float EvaluateOffsetY(float time)
        {
            EnsureInit();
            return bobAmplitude * Mathf.Sin(PhaseOf(time, bobPeriod));
        }

        /// <summary>지정 시각의 요 각도(deg) — 부양과 독립 사인(속도 절반·위상 보정).</summary>
        public float EvaluateYawDeg(float time)
        {
            EnsureInit();
            return swayAmplitudeDeg * Mathf.Sin(PhaseOf(time, swayPeriod) * 0.5f + 1.1f);
        }

        // ── 내부 ──

        float PhaseOf(float time, float period)
        {
            float p = Mathf.Max(period, 0.01f);
            return (time / p) * 2f * Mathf.PI + _phase;
        }

        void EnsureInit()
        {
            if (_initialized) return;
            _baseLocalPos = transform.localPosition;
            _baseLocalRot = transform.localRotation;
            _phase = NamePhase(gameObject.name);
            _initialized = true;
        }

        void RestoreBase()
        {
            if (!_initialized) return;
            transform.localPosition = _baseLocalPos;
            transform.localRotation = _baseLocalRot;
        }

        // 이름 해시 → [0, 2π) 위상. djb2 계열 결정론 해시(프로젝트 관례 — Random 0건).
        static float NamePhase(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0f;
            uint h = 5381u;
            foreach (char c in name) h = h * 33u + c;
            return (h % 628u) * 0.01f; // 0~6.28 rad
        }
    }
}
