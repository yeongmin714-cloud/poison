using System.Collections.Generic;
using UnityEngine;
using ProjectName.Core;   // PlayerInventory(Core 네임스페이스 — MonsterSpawner 선례)

namespace ProjectName.Systems
{
    /// <summary>
    /// [무번호 85-P3~P5] 말 시스템 — 야생 말 스폰(몬스터 배치 패턴 승계: 결정론 산포·지형 접지) +
    /// 길들이기(안장 보유 + E키 → HorseTamingUTK 미니게임 성공/실패) + 탑승/이동/하차(MountLocomotion).
    /// 말 리그 절차애니 부착 금지 — 클립 재생 방식 고정(계획 v2 계약).
    /// UI(길들이기 창)는 어셈블리 순환 방지를 위해 정적 이벤트로 역방향 알림(EInteractionPromptBridge 선례).
    /// </summary>
    public class HorseMountSystem : MonoBehaviour
    {
        public enum HorseState { Wild, Tamed }

        public class HorseEntity
        {
            public GameObject root;
            public Animator anim;
            public HorseState state;
            public string breed;
        }

        /// <summary>
        /// [214차 P4] 말 절차적 미세 idle — 애니 클립이 GLB 골격과 불호환(프로브 확정)으로 애니메이터를
        /// 부착하지 않는 대신, 바인드 자세 위에 머리/꼬리 미세 sway를 코드로 합성해 생동감을 유지한다.
        /// LateUpdate에서 바인드 로컬회전에 순수 함수 AmbientSway 산출값을 합성한다(클립 구동 없음).
        /// </summary>
        private sealed class HorseAmbientIdle : MonoBehaviour
        {
            private struct BoneBind { public Transform bone; public Quaternion bind; }
            private readonly List<BoneBind> _bones = new List<BoneBind>();

            public float HeadSwayDeg = 2.5f;   // 머리 요 스윙 진폭(도)
            public float TailSwayDeg = 6f;     // 꼬리 요 스윙 진폭(도)
            public float HeadSwayHz = 0.35f;
            public float TailSwayHz = 0.5f;

            public void CaptureBindPose()
            {
                _bones.Clear();
                foreach (var t in GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "head" || t.name == "tail.002" || t.name == "tail.003" || t.name == "tail.004")
                        _bones.Add(new BoneBind { bone = t, bind = t.localRotation });
                }
            }

            private void LateUpdate()
            {
                float time = Time.time;
                for (int i = 0; i < _bones.Count; i++)
                {
                    var b = _bones[i];
                    if (b.bone == null) continue;
                    bool isTail = b.bone.name.Contains("tail");
                    float deg = isTail ? TailSwayDeg : HeadSwayDeg;
                    float hz = isTail ? TailSwayHz : HeadSwayHz;
                    b.bone.localRotation = AmbientSway(b.bind, time, deg, hz);
                }
            }

            /// <summary>순수 판정 함수 — 바인드 로컬회전에 Y축 미세 sway 합성(EditMode 직접 검증용).</summary>
            internal static Quaternion AmbientSway(Quaternion bindLocal, float time, float swayDeg, float hz)
            {
                float phase = Mathf.Sin(time * Mathf.PI * 2f * hz);
                return bindLocal * Quaternion.Euler(0f, phase * swayDeg, 0f);
            }
        }

        struct BreedSpec { public string resPath, ctrlPath, breed; }

        static readonly BreedSpec[] Breeds = new BreedSpec[]
        {
            new BreedSpec { resPath = "Models/UserProvided/말/백마", ctrlPath = "Animation/Controllers/백마_AC", breed = "백마" },
            new BreedSpec { resPath = "Models/UserProvided/말/적토마", ctrlPath = "Animation/Controllers/적토마_AC", breed = "적토마" },
            // [166-A] 갈색말 — 파생 GLB(백마 bcf틴트, 무번호 90/91) 삭제 → 황마 GLB 사용. ctrlPath/breed 문자열 유지(세이브 호환).
            new BreedSpec { resPath = "Models/UserProvided/말/황마", ctrlPath = "Animation/Controllers/갈색말_AC", breed = "갈색말" },
        };

        // [85-P1 실측] 원본 체고 0.75m → 탑승 척도 스케일. 이동 임계는 컨트롤러 전이(0.1/3.0)와 정합.
        public const float HorseScale = 2.4f;
        /// <summary>[195차 P5] 목표 체장(m) — GLB 원본 스케일과 무관하게 수평 최대차원(체장)을 이 값으로 정규화.
        ///   실측: 적토마 GLB 원본 수평차원 ~0.45m(HorseScale 2.4 배 후에도 1.09m — 사용자 지적 "찌그러진 로드" 근원).
        ///   [체장 확대] 2.3→2.6m — 말 시인성/탑승감 확대(195차 H2 계약 핀 동기 갱신 — 값 변경 승인 기록).</summary>
        public const float HorseTargetLength = 2.6f;
        public const float InteractRadius = 3.5f;
        public const float WalkSpeed = 2.2f;
        public const float GallopSpeed = 7.5f;
        const float SpawnDist = 14f;
        // [206차] 길들인 말 안장 시각 부착 — 등 높이/안장 폭 결정론 상수(Play 튜닝 대상)
        internal const float SaddleBackHeightRatio = 0.65f;   // 등 높이 = 전신 AABB 높이 × 비율(머리 정점 제외 등 높이 근사)
        internal const float SaddleWidthRatio = 0.22f;        // 안장 폭 = 목표 체장 × 비율(2.6m × 0.22 ≈ 0.57m)

        // [시트 스냅] 탑승 좌석 — 안장 상면 bounds 최상단 스냅 기준 상수(Play 튜닝 대기/대상)
        /// <summary>[164차 H2] 상면 트림 — 안장 상면에서 이 값만큼 내려 앉힘(0→0.08 — 안장에 파묻히듯 하강 접합 강화, Play 튜닝 대기).
        /// 말 루트 로컬 단위(말 스케일 ×~2.38 증폭 → 월드 체감 ~0.19m 하강).</summary>
        public const float SeatYInset = 0.08f;
        // [260차 Phase A] 좌석 전방 트림 — 안장 시각물(SaddleVisual) bounds 중심 기준 파생 좌석에 대한
        //   전방 미세 트림 상수. 기본 0(트림 없음) — 부호/값은 Play 체감 후 튜닝(마운트 시 [260차][Seat] 진단 로그로 실측).
        //   임의 트림 금지 — [260차] 산식(z = 안장중심로컬.z + SeatZOffset)에만 개입.
        public const float SeatZOffset = 0f;
        // [260차 Phase A] 안장 부재 폴백 좌석 z — 기존(164차) 좌석 전방 오프셋 값 0.2 그대로 승계(폴백 z 변경 금지 계약).
        const float SeatFallbackZ = 0.2f;
        // [시트 스냅] 안장 부재 폴백 좌석 높이 — 기존 고정 높이 배치 승계(계약 유지, Play 튜닝 대상)
        const float SeatFallbackY = 1.05f;

        static HorseMountSystem _instance;
        public static HorseMountSystem Instance => _instance;

        /// <summary>[무번호 86-P3 → 252차 P-C] 승마 중 여부. 구 좌클릭 억제 게이트 소비는 해제됐고
        /// 현재는 PlayerMovement 이동/점프 게이트·PlayerCombat 탑승 가드(페이스타깃/런지/리코일 스킵)가 소비.</summary>
        public static bool IsMounted { get; private set; }

        /// <summary>[탑승 카메라 추종] 탑승 말 루트 Transform 접근자 — 싱글턴 인스턴스의 현재 탑승 개체에서
        /// 산출하는 계산 프로퍼티. 미탑승·인스턴스 부재·루트 파괴 시 null. 하차는 탑승 개체 기록 해제만으로
        /// 반영되므로 별도 동기 코드가 없다(상태 이중화 금지 — IsMounted·탑승 개체 단일 진실원 재용).</summary>
        internal static Transform MountedHorseRoot
        {
            get
            {
                var inst = _instance;
                var m = inst != null ? inst._mounted : null;
                return (m != null && m.root != null) ? m.root.transform : null;
            }
        }

        readonly List<HorseEntity> _horses = new List<HorseEntity>();
        Transform _playerT;
        PlayerMovement _playerMover;
        HorseEntity _mounted;
        bool _playerParented;
        Vector3 _preMountPlayerPos;
        Vector3 _preMountPlayerScale;   // [216차 P-R1] 탑승 직전 플레이어 로컬 스케일 — 하차 시 복원용

        // [무번호 86-P1] 세이브 pending — Instance 미성립 시 적용 보류 후 스폰 완료 시점에 복원
        internal static List<HorseSaveEntry> PendingImport;
        // [무번호 86-P3] 발길질 — 쿨다운/사거리 결정론 상수(Play 튜닝 대상)
        internal const float KickCooldown = 1.0f;
        internal const float KickRadius = 3f;
        // [발길질 복귀] 로코모션 복귀 임계 — 컨트롤러 전이 임계(Idle→Walk 0.1 / Walk→Gallop 3.0)와 정합
        const float KickWalkThreshold = 0.1f;
        const float KickGallopThreshold = 3f;
        float _nextKickTime;
        float _kickRecoverAt;
        HorseEntity _kickRecoverHorse;

        // [길들이기 실패 회복] 실패 Rear 연출 후 정지 복귀 대기시간(Rear 1사이클 근사 — Play 튜닝 대상)
        internal const float TamingRearRecoverDelay = 1.5f;
        float _tamingRecoverAt;
        HorseEntity _tamingRecoverHorse;

        /// <summary>[85-P4] 길들이기 요청 — UI 측(HorseTamingUTK)이 구독해 미니게임을 열고
        /// 결과(성공=true)를 콜백으로 반환한다. 어셈블리 순환 방지 이벤트(EInteractionPromptBridge 선례).</summary>
        public static event System.Action<string, System.Action<bool>> OnTamingRequested;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            var go = new GameObject("HorseMountSystem");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<HorseMountSystem>();
        }

        void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            SpawnHorses();
            // [무번호 86-P1] 스폰 완료 후 pending 세이브 복원(길들임+위치+접지)
            // [195차 P5] pending 선클리어 후 인계 — ApplyImport가 비 MainScene이면 데이터를 pending에 재보존하므로
            //   기존처럼 호출 후 무조건 null로 지우면 보존분이 유실된다(MainScene 동작은 무변경).
            if (PendingImport != null)
            {
                var pending = PendingImport;
                PendingImport = null;
                ApplyImport(pending);
            }
            TestSceneSpawn();
        }

        // ── [85-P3] 야생 말 스폰 — 몬스터 배치 패턴 승계(결정론 황금각 산포 + 지형 접지) ──
        void SpawnHorses()
        {
            // [195차 P5] 씬 게이트 — 부트 씬이 MainScene이 아니면 야생 말 스폰 스킵(던전·테스트 씬 말 반입 차단).
            //   MainScene 동작은 무변경. 스킵 로그는 1회만(브리드 루프 진입 전 반환).
            if (!IsMainScene())
            {
                Debug.Log("[Horse] 비 MainScene(" + ActiveSceneName() + ") — 야생 말 스폰 스킵 [195차 P5]");
                return;
            }
            Vector3 basePos = Vector3.zero;
            var found = Object.FindObjectOfType<PlayerMovement>();
            if (found != null) basePos = found.transform.position;

            for (int i = 0; i < Breeds.Length; i++)
            {
                float ang = i * 137.5f;   // 황금각 — 결정론 산포(Random 금지 계약)
                Vector3 pos = basePos + Quaternion.Euler(0f, ang, 0f) * Vector3.forward * SpawnDist;
                SpawnHorse(Breeds[i], pos);
            }
        }

        // ── [204차] Test_10 전용 스폰 — 야생 말 1 + 안장 바구니 1 ──
        void TestSceneSpawn()
        {
            // [204차] Test_10 말 이동 테스트 — 야생 말 1 + 안장 바구니 1 (사용자 지시: "테스트씬 10에 안장도 하나 넣어줘 말 움직임 테스트해보게")
            // 195차 P5 야생 스폰 게이트(SpawnHorses)는 무손상 — 본 경로는 명시적 테스트 씬 전용 별도 경로.
            if (ActiveSceneName() != "Test_10_TerritoryCombat") return;

            Vector3 basePos = Vector3.zero;
            var found = Object.FindObjectOfType<PlayerMovement>();
            if (found != null) basePos = found.transform.position;

            // 야생 말 1(백마) — 길들이기(안장+E)→탑승→이동 전체 흐름 검증용. SpawnHorse 경로 재사용(크기 정규화+접지+애니 포함)
            SpawnHorse(Breeds[0], basePos + new Vector3(8f, 0f, 5f));

            // 안장 바구니 1 — 픽업해야 길들이기 가능. lifetime 3600s(기본 30s 소멸 방지 — 테스트 중 소멸 금지)
            var basket = LootBasket.Create(basePos + new Vector3(2f, 0f, 4f), 3600f);
            if (basket != null) basket.AddItem(PlayerInventory.Saddle, 1);

            Debug.Log("[Horse] Test_10 스폰 — 야생 말(백마) 1 + 안장 바구니 1 [204차]");
        }

        void SpawnHorse(BreedSpec spec, Vector3 pos)
        {
            var prefab = Resources.Load<GameObject>(spec.resPath);
            if (prefab == null) { Debug.LogWarning("[Horse] 리소스 로드 실패: " + spec.resPath); return; }

            var go = Object.Instantiate(prefab, pos, Quaternion.identity);
            go.name = "WildHorse_" + spec.breed;
            NormalizeHorseScale(go);   // [195차 P5] 크기 정규화 — "찌그러진 로드" 수리(아래 헬퍼)
            GroundTo(go.transform);

            // [217차 P2] 리타깃 보정 클립 배선 — 품종별 컨트롤러가 대상 리그 전용 보정 클립(Retarget217)을
            // 사용하므로 애니메이터 재부착이 안전해짐. Idle/Walk/Gallop/Rear 전부 실애니.
            var anim = go.GetComponentInChildren<Animator>();
            if (anim == null) anim = go.AddComponent<Animator>();
            var ctrl = Resources.Load<RuntimeAnimatorController>(spec.ctrlPath);
            if (ctrl != null)
            {
                anim.runtimeAnimatorController = ctrl;
                anim.applyRootMotion = false;   // 이동은 MountLocomotion transform 구동 — 루트모션 이중 계 금지
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            else Debug.LogWarning("[Horse] 컨트롤러 로드 실패: " + spec.ctrlPath);

            _horses.Add(new HorseEntity { root = go, anim = anim, state = HorseState.Wild, breed = spec.breed });
            Debug.Log("[Horse] 야생 말 스폰: " + spec.breed + " @ " + go.transform.position);
        }

        /// <summary>[195차 P5] 크기 정규화 — 인스턴스 렌더러 bounds 수평 최대차원(체장)을 HorseTargetLength로 맞추는
        ///   스케일. GLB 원본 스케일/피벗 무관 결정론. 렌더러 부재 시 기존 HorseScale 폴백(계약 유지).
        ///   [206차] 균일 스케일 복귀 — 205차 y축 별도 보정(전신 world-Y 압축)이 "찌그러짐"의 근원으로 확인되어 제거.
        ///   원본 GLB 비율(체고/체장 0.74~0.76)은 정상 범위 — 모델 원본 비율 유지 계약.</summary>
        static void NormalizeHorseScale(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                var b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                float maxDim = Mathf.Max(b.size.x, b.size.z);
                if (maxDim > 0.001f)
                {
                    float factor = HorseTargetLength / maxDim;
                    // [206차] 균일 스케일 복귀 — y축 별도 보정 제거(전신 world-Y 압축 = 찌그러짐 근원). 원본 비율 유지.
                    go.transform.localScale = Vector3.one * factor;
                    Debug.Log($"[Horse][195차 P5] 크기 정규화 — 원본 수평차원 {maxDim:F2}m → 균일 스케일 ×{factor:F2} (목표 체장 {HorseTargetLength}m) [206차]");
                    return;
                }
            }
            go.transform.localScale = Vector3.one * HorseScale;   // 폴백 — 기존 상수(렌더러 0건/최소차원)
        }

        static void GroundTo(Transform t)
        {
            // 지형 접지 — 상하 레이캐스트(디폴트 지면) → 실패 시 유지(수식 계약 폴백은 P4 튜닝)
            var origin = t.position + Vector3.up * 20f;
            if (Physics.Raycast(origin, Vector3.down, out var hit, 60f, ~0, QueryTriggerInteraction.Ignore))
                t.position = new Vector3(t.position.x, hit.point.y, t.position.z);
        }

        void EnsurePlayer()
        {
            if (_playerT != null) return;
            var pm = Object.FindObjectOfType<PlayerMovement>();
            if (pm == null) return;
            _playerMover = pm;
            _playerT = pm.transform;
        }

        HorseEntity Nearest(Vector3 p, float r)
        {
            HorseEntity best = null; float bestD = r * r;
            foreach (var h in _horses)
            {
                if (h.root == null) continue;
                float d = (h.root.transform.position - p).sqrMagnitude;
                if (d <= bestD) { bestD = d; best = h; }
            }
            return best;
        }

        // ── [무번호 86-P1] 세이브 연동 — 말 상태(품종/길들임/위치) 수출입 ──
        public static List<HorseSaveEntry> ExportSaveData()
        {
            var list = new List<HorseSaveEntry>();
            var inst = _instance;
            if (inst == null) return list;   // 미부트 → 빈 리스트(저장 대상 없음)
            foreach (var h in inst._horses)
            {
                if (h?.root == null) continue;
                var p = h.root.transform.position;
                list.Add(new HorseSaveEntry
                {
                    breed = h.breed,
                    tamed = h.state == HorseState.Tamed,
                    posX = p.x, posY = p.y, posZ = p.z
                });
            }
            return list;
        }

        public static void ImportSaveData(List<HorseSaveEntry> entries)
        {
            if (entries == null || entries.Count == 0) return; // 구세이브/빈 값 — 전부 야생 유지(멱등)
            var inst = _instance;
            if (inst == null) { PendingImport = new List<HorseSaveEntry>(entries); return; }
            inst.ApplyImport(entries);
        }

        void ApplyImport(List<HorseSaveEntry> entries)
        {
            // [195차 P5] 씬 게이트 — 비 MainScene에서는 말 복원(인스턴스화/상태 적용) 스킵 + 세이브 데이터 보존.
            //   entries를 pending에 재적립해 데이터 유실을 방지한다(훗날 MainScene 경로에서 소비 여지). MainScene 동작 무변경.
            if (!IsMainScene())
            {
                PendingImport = new List<HorseSaveEntry>(entries);
                Debug.Log("[Horse] 비 MainScene(" + ActiveSceneName() + ") — 말 복원 스킵, 세이브 데이터 보존 " + entries.Count + "건 [195차 P5]");
                return;
            }
            foreach (var h in _horses)
            {
                if (h?.root == null) continue;
                foreach (var e in entries)
                {
                    if (e == null || e.breed != h.breed) continue;
                    if (e.tamed) h.state = HorseState.Tamed;
                    h.root.transform.position = new Vector3(e.posX, e.posY, e.posZ);
                    GroundTo(h.root.transform);
                }
            }
        }

        // ── [195차 P5] 씬 게이트 헬퍼 — 말 야생 스폰/세이브 복원은 MainScene 전용(Assets/Scenes/MainScene.unity 실측) ──
        static bool IsMainScene()
        {
            return ActiveSceneName() == "MainScene";
        }

        static string ActiveSceneName()
        {
            return UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        }

        // ── 상호작용 폴링 ──
        void Update()
        {
            EnsurePlayer();
            if (_playerT == null) return;

            // [무번호 86-P3] 발길질 복귀 — Rear 상태 출구 전이 없음(m_Transitions: []) → 쿨다운 경과 후 로코모션 복귀.
            // [발길질 복귀 확장] 직전 로코모션 복귀 — Speed 임계로 Walk/Gallop 재개(질주 중 발길질 → 즉시 질주 재개).
            //   탑승 해제된 말은 정지 복귀(잔존 Speed로 달리기 애니만 남는 낭비 방지).
            if (_kickRecoverHorse != null && Time.time >= _kickRecoverAt)
            {
                if (_kickRecoverHorse.anim != null)
                {
                    if (_kickRecoverHorse == _mounted) RestoreLocomotionAfterKick(_kickRecoverHorse);
                    else _kickRecoverHorse.anim.CrossFade("Idle", 0.15f);
                }
                _kickRecoverHorse = null;
                _kickRecoverAt = 0f;
            }

            // [길들이기 실패 회복] — Rear 상태도 출구 전이 0건+클립 루프라 무한 앞들기 → 대기시간 경과 후 정지 복귀.
            //   발길질 복귀 패턴(쿨다운 후 CrossFade) 확장. 야생 말은 Speed 미구동(0)이라 정지 복귀가 정상 경로.
            if (_tamingRecoverHorse != null && Time.time >= _tamingRecoverAt)
            {
                if (_tamingRecoverHorse.anim != null) _tamingRecoverHorse.anim.CrossFade("Idle", 0.15f);
                _tamingRecoverHorse = null;
                _tamingRecoverAt = 0f;
            }

            if (_mounted != null)
            {
                MountLocomotion.Tick(_mounted.root.transform, _mounted.anim, WalkSpeed, GallopSpeed);
                if (Input.GetKeyDown(KeyCode.E)) Dismount();
                else TickRunStopKick(_mounted);   // [252차 P-C] 발길질 = 달리다 멈춤 연동 — 좌클릭 소비 제거(무기 공격으로 환원)
                return;
            }

            var near = Nearest(_playerT.position, InteractRadius);
            if (near == null) return;

            bool hasSaddle = PlayerInventory.Instance != null && PlayerInventory.Instance.HasItem("mat_saddle");
            if (near.state == HorseState.Wild)
            {
                string label = hasSaddle
                    ? "[E] 말 길들이기 (안장 장착)"
                    : "말 안장 필요 — 크래프트(가죽×5)";
                EInteractionPromptBridge.RaiseRegister(near.root.transform, label, InteractRadius);
                if (Input.GetKeyDown(KeyCode.E) && hasSaddle)
                {
                    Debug.Log("[Horse] 길들이기 시작 — " + near.breed);
                    OnTamingRequested?.Invoke(near.breed, ok => CompleteTaming(near, ok));
                }
            }
            else
            {
                EInteractionPromptBridge.RaiseRegister(near.root.transform, "[E] 말 탑승", InteractRadius);
                if (Input.GetKeyDown(KeyCode.E)) Mount(near);
            }
        }

        // ── [85-P4] 길들이기 완료 — HorseTamingUTK 결과 콜백 ──
        void CompleteTaming(HorseEntity h, bool success)
        {
            if (h == null || h.root == null) return;
            if (success)
            {
                h.state = HorseState.Tamed;
                if (PlayerInventory.Instance != null) PlayerInventory.Instance.RemoveItem("mat_saddle", 1);
                AttachSaddleVisual(h);   // [206차] 안장 시각 부착 — 길들이기 성공 시 등에 GLB 부착
                Debug.Log("[Horse] ✅ 길들이기 성공 — " + h.breed + " 탑승 가능");
            }
            else
            {
                // [85-P6] 실패 리액션 — 앞발 들고 서기 연출(Rear 상태 직접 재생, 시스템이 복귀 재생)
                // [길들이기 실패 회복] Rear 출구 전이 0건+클립 루프 → 1사이클 대기 후 정지 복귀 스케줄(무한 앞들기 방지)
                h.anim?.Play("Rear");
                _tamingRecoverHorse = h;
                _tamingRecoverAt = Time.time + TamingRearRecoverDelay;
                Debug.Log("[Horse] ❌ 길들이기 실패 — " + h.breed + " 재도전 가능");
            }
        }

        // ── [206차] 길들인 말 안장 시각 부착 — mat_saddle GLB(UserProvided/saddle.glb 실측 존재)를 등에 부착 ──
        // 등 높이는 말 렌더러 bounds(스포 정규화 스케일 반영) 기반 결정론. 안장 크기는 목표 체장 × 비율로 정규화.
        static void AttachSaddleVisual(HorseEntity h)
        {
            if (h?.root == null) return;
            var prev = h.root.transform.Find("SaddleVisual");
            if (prev != null) Object.Destroy(prev.gameObject);   // 멱등 — 재길들이기 중복 부착 방지

            var renderers = h.root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) { Debug.LogWarning("[Horse] 안장 부착 생략 — 말 렌더러 부재"); return; }
            var b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            float backY = b.min.y + (b.max.y - b.min.y) * SaddleBackHeightRatio;   // 등 높이(월드) — Play 튜닝 대상

            var glb = Resources.Load<GameObject>("Models/UserProvided/saddle");
            if (glb == null) { Debug.LogWarning("[Horse] 안장 GLB 로드 실패 — 시각 부착 생략"); return; }
            var saddle = Object.Instantiate(glb, h.root.transform);
            saddle.name = "SaddleVisual";

            // 안장 크기 정규화 — 목표 폭(체장 × 비율)을 말 로컬 단위로 환산(부착 시 말 정규화 스케일 상속)
            var sRenderers = saddle.GetComponentsInChildren<Renderer>();
            if (sRenderers.Length == 0) { Debug.LogWarning("[Horse] 안장 부착 생략 — 안장 GLB 렌더러 부재"); return; }
            var sb = sRenderers[0].bounds;
            for (int i = 1; i < sRenderers.Length; i++) sb.Encapsulate(sRenderers[i].bounds);
            float horseScale = Mathf.Max(h.root.transform.localScale.x, 0.001f);
            float rawWidth = Mathf.Max(sb.size.x, sb.size.z) / horseScale;   // GLB 원본 폭(말 스케일 제거)
            if (rawWidth > 0.001f)
                saddle.transform.localScale = Vector3.one * (SaddleWidthRatio * HorseTargetLength / (rawWidth * horseScale));

            // 등 배치 — 안장 bounds 중심을 등 지점에 정렬(말 루트 역변환 — 회전/스케일 반영)
            var sb2 = sRenderers[0].bounds;
            for (int i = 1; i < sRenderers.Length; i++) sb2.Encapsulate(sRenderers[i].bounds);
            Vector3 desired = new Vector3(h.root.transform.position.x, backY, h.root.transform.position.z);
            saddle.transform.localPosition += h.root.transform.InverseTransformVector(desired - sb2.center);
            Debug.Log($"[Horse][206차] 안장 시각 부착 — {h.breed} 등 높이 {backY:F2}m, 안장 폭 {SaddleWidthRatio * HorseTargetLength:F2}m (Play 튜닝 대상)");
        }

        // ── [시트 스냅] 탑승 좌석 산출 — SaddleVisual 렌더러 bounds를 말 로컬 좌표로 환산(Vector3) ──
        //   [260차 Phase A] 좌석 x/z를 안장 bounds 중심의 말 로컬 좌표에서 파생(기존: x=0 고정·z=상수 →
        //   안장 시각물이 등 중앙이 아닌 위치에 있을 때 좌석 어긋남). 안장 시각물 부재(세이브 복원분 등) 시
        //   기존 고정 배치 폴백((0, SeatFallbackY, SeatFallbackZ) — 폴백 z 변경 금지 계약).
        static Vector3 ResolveSeatLocal(HorseEntity h, out Vector3 saddleLocal)
        {
            if (h?.root == null) { saddleLocal = Vector3.zero; return new Vector3(0f, SeatFallbackY, SeatFallbackZ); }
            var saddle = h.root.transform.Find("SaddleVisual");
            if (saddle == null) { saddleLocal = Vector3.zero; return new Vector3(0f, SeatFallbackY, SeatFallbackZ); }   // 폴백 — 기존 고정 배치(계약 유지)
            var sRenderers = saddle.GetComponentsInChildren<Renderer>();
            if (sRenderers.Length == 0) { saddleLocal = Vector3.zero; return new Vector3(0f, SeatFallbackY, SeatFallbackZ); }
            var sb = sRenderers[0].bounds;
            for (int i = 1; i < sRenderers.Length; i++) sb.Encapsulate(sRenderers[i].bounds);
            // 안장 bounds 중심(월드) → 말 루트 로컬(회전/스케일 반영 역변환 — InverseTransformPoint 선례)
            var centerLocal = h.root.transform.InverseTransformPoint(sb.center);
            // 안장 상면(월드 bounds 최상단) → 말 루트 로컬 Y — 상면 트림만큼 내려 앉힘
            var topLocal = h.root.transform.InverseTransformPoint(sb.center.x, sb.max.y, sb.center.z);
            saddleLocal = new Vector3(centerLocal.x, topLocal.y, centerLocal.z);
            return new Vector3(centerLocal.x, topLocal.y - SeatYInset, centerLocal.z + SeatZOffset);
        }

        // ── [85-P5] 탑승/하차 ──
        void Mount(HorseEntity h)
        {
            if (_mounted != null || _playerT == null) return;
            _mounted = h;
            _preMountPlayerPos = _playerT.position;
            _playerT.SetParent(h.root.transform, false);
            // [216차 P-R1] 플레이어 스케일 보정 — 말 루트 균일 스케일(×2.11) 상속으로 2.11배 거대화 방지.
            //   localScale 역수 보정은 플레이어 렌더/캡슐을 1×로 되돌리고, localPosition(말 로컬 공간)은
            //   플레이어 자기 스케일과 무관해 안장 월드 위치 불변.
            _preMountPlayerScale = _playerT.localScale;
            float horseScale = h.root.transform.localScale.x;   // 스폰 시 말은 씬 루트(부모 없음) — localScale≡월드 스케일. 206차 소스핀 부분문자열 충돌 회피([216차 P-R1])
            _playerT.localScale = horseScale > 0.001f ? new Vector3(1f / horseScale, 1f / horseScale, 1f / horseScale) : Vector3.one;
            // [시트 스냅][260차 Phase A] 좌석 — 안장 bounds 중심의 말 로컬 좌표에서 x/z 파생 + 상면 스냅 y.
            //   y는 안장 상면 − SeatYInset(상면 트림), z는 안장중심로컬.z + SeatZOffset(전방 트림 — 기본 0).
            //   안장 부재(세이브 복원분 등) 시 기존 고정 배치 폴백((0, SeatFallbackY, SeatFallbackZ) — z 변경 금지).
            var seatLocal = ResolveSeatLocal(h, out var saddleLocal);
            _playerT.localPosition = seatLocal;
            _playerT.localRotation = Quaternion.identity;
            // [260차][Seat] 좌석 실측 진단(Mount 진입 1회성, 상시 유지) — 안장 로컬 중심/좌석 로컬/말 스케일
            //   Play 체감 후 SeatZOffset 부호·값 튜닝 근거. 컴파일 런(배치)에는 발화 없음 — Play 런에서 실측.
            float s = h.root != null ? h.root.transform.localScale.x : 1f;
            Debug.Log($"[260차][Seat] saddleLocal=({saddleLocal.x:F3},{saddleLocal.z:F3}) seatLocal=({seatLocal.x:F3},{seatLocal.y:F3},{seatLocal.z:F3}) horseScale={s:F3}");
            // [215차 P-M1] PlayerMovement 전체 disable 제거 — 카메라 팔로우(ApplyFollowCamera, PlayerMovement
            //   LateUpdate 소속)까지 동결시키던 근원. 컴포넌트는 상시 enabled 유지, WASD 이동 봉합은
            //   PlayerMovement 내 이동/중력 경로의 IsMounted 게이트([215차 P-M1])가 대신한다.
            MountLocomotion.ResetGroundDiag();   // [215차 P-M1] 접지 진단 리셋 — 탑승 첫 Tick에서 1행 비교 로그
            _playerParented = true;
            if (h.anim != null)
            {
                h.anim.SetFloat("Speed", 0f);   // [214차 P4] 애니 미부착(null) 가드 — 승마 NRE 금지
                // [탑승 애니 리셋] Rear 잔존 상태로 탑승하는 것 차단 — 전이 조건 무관 CrossFade로 정지 강제 복귀
                h.anim.CrossFade("Idle", 0.15f);
            }
            // [무번호 86-P2] 승마 자세 — 기존 Sit 파이프라인(SitDown→SitHold→SitUp) 진입 + 발길질 게이트 플래그
            IsMounted = true;
            _kickRunArmed = false;   // [252차 P-C] 정지 엣지 무장 플래그 리셋 — 재탑승 직후 잔존 무장 발화 방지
            var mountDriver = _playerT.GetComponentInChildren<HumanoidClipDriver>();
            if (mountDriver != null) mountDriver.SetMounted(true);
            Debug.Log("[Horse] 탑승 — " + h.breed);
        }

        void Dismount()
        {
            var h = _mounted;
            if (h == null || _playerT == null) return;
            _playerT.SetParent(null, true);
            _playerT.localScale = _preMountPlayerScale;   // [216차 P-R1] 탑승 전 스케일 복원 — 하차 후 잔존 축소 방지
            var dropPos = h.root.transform.position + h.root.transform.right * 1.2f;
            _playerT.position = new Vector3(dropPos.x, h.root.transform.position.y + 0.2f, dropPos.z);
            // [215차 P-M1] 재활성 행 제거(멱등) — Mount()의 disable 제거와 짝. PlayerMovement는 상시 enabled
            //   (카메라 팔로우 생존). _playerMover 필드·EnsurePlayer 바인딩은 유지 — 잔존 참조 없음(CS0103 없음).
            _playerParented = false;
            _mounted = null;
            // [무번호 86-P2/P3] 승마 자세 해제 + 발길질 게이트 해제
            IsMounted = false;
            var dismountDriver = _playerT.GetComponentInChildren<HumanoidClipDriver>();
            if (dismountDriver != null) dismountDriver.SetMounted(false);
            Debug.Log("[Horse] 하차 — " + h.breed);
        }

        // ── [252차 P-C] 발길질 트리거 전환 — "달리다 멈춤" 연동(사용자 지정: 발길질은 공격이 아니라
        //   달리다 멈출 때 발동하는 동작, 별도 키 불필요). 기존 [무번호 86-P3] 좌클릭 소비는 제거되어
        //   좌클릭은 PlayerCombat 무기 공격 경로로 환원됐다.
        //   동작: 이동 중(Speed > KickWalkThreshold) 프레임을 1회 이상 관측(_kickRunArmed 무장)한 뒤
        //   정지(Speed ≤ 임계) 엣지에서 1회 발화. Speed는 MountLocomotion.Tick이 매 프레임 기록하므로
        //   Tick 직후 GetFloat 값이 당 프레임 결정값. 발화 빈도 상한은 TriggerKick 내부 쿨다운
        //   (_nextKickTime, KickCooldown=1.0s)이 그대로 담당 — 연속 정지 반복 시 쿨다운 내 재발화 없음.
        bool _kickRunArmed;
        void TickRunStopKick(HorseEntity h)
        {
            float speed = h.anim != null ? h.anim.GetFloat("Speed") : 0f;
            if (speed > KickWalkThreshold) { _kickRunArmed = true; return; }   // 이동 중 — 정지 엣지 무장
            if (!_kickRunArmed) return;                                        // 정지 유지/탑승 직후 — 발화 없음
            _kickRunArmed = false;                                             // 이동→정지 엣지 소비
            TriggerKick();
        }

        // ── [무번호 86-P3 → 252차 P-C] 말 전투 — 발길질(앞발 들고 서기 + 전방 타격).
        //   트리거는 좌클릭에서 달리기 정지 엣지로 전환(사용자 지정) — 판정/피해/복귀 로직 무손상. ──
        void TriggerKick()
        {
            var h = _mounted;
            if (h == null || h.root == null) return;
            if (Time.time < _nextKickTime) return;
            _nextKickTime = Time.time + KickCooldown;

            h.anim?.Play("Rear");
            _kickRecoverHorse = h;
            _kickRecoverAt = Time.time + KickCooldown;

            var horseT = h.root.transform;
            Vector3 center = horseT.position + horseT.forward * (KickRadius * 0.5f);
            var hits = Physics.OverlapSphere(center, KickRadius, ~0, QueryTriggerInteraction.Ignore);
            float dmg = ResolveKickDamage();
            var struck = new HashSet<IDamageable>();
            foreach (var col in hits)
            {
                if (col == null) continue;
                if (col.transform.IsChildOf(horseT)) continue;                       // 말 자신 제외
                if (_playerT != null && col.transform.IsChildOf(_playerT)) continue; // 탑승자 제외
                var target = col.GetComponentInParent<IDamageable>();
                if (target == null || !struck.Add(target)) continue;
                Vector3 dir = (col.transform.position - horseT.position).normalized;
                target.TakeDamage(dmg, dir, "melee");
            }
            Debug.Log($"[Horse] 발길질 — 피해 {dmg:F0} / 판정 콜라이더 {hits.Length}건");
        }

        // ── [발길질 복귀 확장] Rear 연출 종료 후 직전 로코모션 복귀 ──
        //   Speed 임계(≥3 질주 / >0.1 걷기 / 그 외 정지)는 컨트롤러 전이 임계(0.1/3.0)와 정합 —
        //   질주 중 발길질 → 쿨다운 경과 후 즉시 질주 재개(정지 하향 없음). CrossFade는 전이 조건 무관 상태 이탈.
        static void RestoreLocomotionAfterKick(HorseEntity h)
        {
            if (h?.anim == null) return;
            float speed = h.anim.GetFloat("Speed");
            if (speed >= KickGallopThreshold) h.anim.CrossFade("Gallop", 0.15f);
            else if (speed > KickWalkThreshold) h.anim.CrossFade("Walk", 0.15f);
            else h.anim.CrossFade("Idle", 0.15f);
        }

        static float ResolveKickDamage()
        {
            // 플레이어 현재 무기 데미지 재사용(무장 부재 시 10 고정 — 계획서 최소설계)
            var pc = Instance != null && Instance._playerT != null
                ? Instance._playerT.GetComponent<PlayerCombat>()
                : null;
            return pc != null && pc.CurrentWeapon != null ? pc.CurrentWeapon.damage : 10f;
        }
    }
}
