using UnityEngine;
using UnityEngine.InputSystem;
using ProjectName.Core;
#pragma warning disable 0414

namespace ProjectName.Systems
{
    /// <summary>
    /// Phase 34: 은신 (Stealth) 코어 시스템.
    /// Ctrl 키 토글, 이동속도 50%, 카메라 낮춤,
    /// 발각 게이지 계산, 레벨 차이 보정.
    /// [269차 B] 화면 테두리 어두운 사각 드로잉은 철수 — 은신 표시 수단은 HUD가 담당.
    /// </summary>
    public class StealthSystem : MonoBehaviour
    {
        public static StealthSystem Instance { get; private set; }

        [Header("Stealth Settings")]
        [SerializeField] private float _stealthSpeedMultiplier = 0.5f;
        [SerializeField] private float _cameraLowerAmount = 0.3f;
        [SerializeField] private float _cameraLerpSpeed = 5f;

        [Header("Detection Settings")]
        [SerializeField] private float _baseDetectionRange = 15f;
        [SerializeField] private float _detectionAngle = 60f;
        [SerializeField] private float _behindAngle = 150f; // 뒤에서 30도 이내
        [SerializeField] private float _dayDetectionMultiplier = 1.5f;
        [SerializeField] private float _nightDetectionMultiplier = 0.7f;
        [SerializeField] private float _levelRangeBonus = 0.3f; // Lv 차이 +10당 감지거리 30% 감소

        // 싱글톤
        private PlayerMovement _playerMovement;
        private Camera _mainCamera;
        private Vector3 _cameraOriginalLocalPos;
        private float _cameraOriginalFOV;

        // 은신 상태
        private bool _isStealthed = false;

        // 발각 게이지
        private float _detectionGauge = 0f; // 0~100
        private float _detectionDecayRate = 10f; // 초당 감소

        // 플레이어 레벨 캐시
        private int _playerLevel = 1;

        // NPC 캐시 (매 프레임 FindObjectsByType 방지)
        private NPCAwarenessSystem[] _npcCache = new NPCAwarenessSystem[0];
        private float _npcCacheTimer;
        private const float NPC_CACHE_INTERVAL = 1.5f;

        // ===== 2026-09-11: 은신 렌더 피드 — 플레이어 렌더러 반투명 =====
        private Renderer[] _feedRenderers;                 // 렌더러 캐시 (최초 적용 시 수집)
        private Material[] _feedMaterials;                 // 인스턴스 머티리얼 평탄화 캐시
        private readonly System.Collections.Generic.Dictionary<Material, Color> _feedOrigBase
            = new System.Collections.Generic.Dictionary<Material, Color>();   // URP "_BaseColor" 원본
        private readonly System.Collections.Generic.Dictionary<Material, Color> _feedOrigColor
            = new System.Collections.Generic.Dictionary<Material, Color>();   // Built-in "_Color" 원본
        private bool _feedApplied;
        private const float STEALTH_FEED_ALPHA = 0.45f;

        // ===== [269차 A] 은신 피드 캐시 재수집 — 은신 도중 부착된 장비(본 자손 렌더러)까지 커버 =====
        private float _feedRescanTimer;                                    // 은신 유지 중 리스캔 누적 타이머
        private const float FeedRescanInterval = 0.6f;                     // 리스캔 주기(스펙 0.5~1.0s 범위)

        // ===== [272차 D] 은신 장비 완전 은닉 — 장비 렌더러는 α 피드 대상에서 분리, enabled=false 완전 숨김 =====
        // 근거(272차 지시서 D): 장비 GLB 머티리얼은 Opaque 파이프라인이라 _BaseColor α0.45 피드가
        // 화면에 반영되지 않는 구조 한계 → 장비 비주얼 루트(ArmorVisualAttachSystem 부착분 +
        // WeaponEquipManager.CurrentVisual 무기) 렌더러만 별도 캐시해 은신 중 원본 enabled 캐시 후
        // 비활성, 해제 시 복원. 플레이어 본체는 기존 반투명 피드(α0.45) 무손상 유지.
        private readonly System.Collections.Generic.Dictionary<Renderer, bool> _hiddenGearOrigEnabled
            = new System.Collections.Generic.Dictionary<Renderer, bool>();   // 장비 렌더러 → 은신 전 원본 enabled

        // ===== Public Properties =====
        public bool IsStealthed => _isStealthed;
        public float DetectionGauge => _detectionGauge;
        public float DetectionGaugeNormalized => Mathf.Clamp01(_detectionGauge / 100f);
        public float DetectionRangeBonus => GetLevelDetectionBonus();
        public bool IsFullyDetected => _detectionGauge >= 100f;

        // ===== Events =====
        public event System.Action<bool> OnStealthStateChanged;
        public event System.Action<float> OnDetectionGaugeChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            _playerMovement = GetComponent<PlayerMovement>();
            if (_playerMovement == null)
                _playerMovement = FindAnyObjectByType<PlayerMovement>();

            _mainCamera = Camera.main;
            if (_mainCamera != null)
            {
                _cameraOriginalLocalPos = _mainCamera.transform.localPosition;
                _cameraOriginalFOV = _mainCamera.fieldOfView;
            }

            if (PlayerStats.Instance != null)
                _playerLevel = PlayerStats.Instance.Level;

            // [269차 B] 화면 테두리 어두운 사각용 텍스처 생성은 철수 — 드로잉 경로와 함께 제거.

            Debug.Log("[StealthSystem] 은신 시스템 초기화 완료");
        }

        private void Update()
        {
            if (_playerMovement == null) return;

            // 플레이어 레벨 갱신
            if (PlayerStats.Instance != null)
                _playerLevel = PlayerStats.Instance.Level;

            // NPC 캐시 주기적 갱신 (매 프레임 FindObjectsByType 방지)
            _npcCacheTimer += Time.deltaTime;
            if (_npcCacheTimer >= NPC_CACHE_INTERVAL)
            {
                _npcCacheTimer = 0f;
                _npcCache = FindObjectsByType<NPCAwarenessSystem>();
            }

            HandleCameraLower();
            UpdateStealthFeed();   // 2026-09-11: 은신 상태 변화 시 플레이어 렌더러 반투명 토글

            // [269차 A2] 은신 유지 중 주기 리스캔 — 은신 도중 부착된 신규 장비 머티리얼까지 피드 적용.
            if (_isStealthed)
            {
                _feedRescanTimer += Time.deltaTime;
                if (_feedRescanTimer >= FeedRescanInterval)
                {
                    _feedRescanTimer = 0f;
                    RescanFeedCacheForNewAttach();
                }
            }

            UpdateDetectionGauge();

            // 발각 게이지 이벤트
            OnDetectionGaugeChanged?.Invoke(_detectionGauge);
        }

        public void ToggleStealth()
        {
            _isStealthed = !_isStealthed;

            // 속도 수정자 제거: PlayerMovement에서 직접 처리
            // SpeedModifier는 BiomeEffectController 등 다른 시스템과 충돌 방지를 위해 사용 안 함

            // 발각 게이지 리셋 (은신 해제 시)
            if (!_isStealthed)
                _detectionGauge = 0f;

            // [269차 A1] 은신 ON 진입마다 피드 캐시 강제 재수집 — 첫 토글 이후 부착된 장비
            //   (본 자손에 Instantiate된 투구/갑옷/신발/장갑/방패/무기/홀드 아이템)도 피드 대상에 포함.
            //   강제 해제(ForceExitStealth)는 복원 경로라 재수집하지 않는다.
            if (_isStealthed)
            {
                _feedRenderers = null;
                _feedMaterials = null;
                _feedRescanTimer = 0f;
            }

            OnStealthStateChanged?.Invoke(_isStealthed);

            // ===== 2026-09-12: P4 은신 클로ak VFX 훅 (기존 반투명 피드와 병행) =====
            HookCloakFX();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log($"[StealthSystem] 은신 {( _isStealthed ? "ON" : "OFF" )}");
#endif
        }

        /// <summary>은신 상태 전이에 맞춰 클로ak VFX 부착/해제 (try-catch 격리 — 기존 피드 로직 미변경).</summary>
        private void HookCloakFX()
        {
            try
            {
                var target = _playerMovement != null ? _playerMovement.gameObject : gameObject;
                if (_isStealthed)
                    StealthCloakFX.Attach(target);
                else
                    StealthCloakFX.Detach(target);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[StealthSystem] 클로ak VFX 훅 실패 (은신 코어 로직에는 영향 없음): {e.Message}");
            }
        }

        private void HandleCameraLower()
        {
            if (_mainCamera == null) return;

            Vector3 targetPos = _cameraOriginalLocalPos;
            if (_isStealthed)
                targetPos.y -= _cameraLowerAmount;

            _mainCamera.transform.localPosition = Vector3.Lerp(
                _mainCamera.transform.localPosition,
                targetPos,
                Time.deltaTime * _cameraLerpSpeed
            );
        }

        /// <summary>
        /// 발각 게이지 업데이트.
        /// 주변 NPC 거리/시야각/조명/소음 기반 계산.
        /// </summary>
        private void UpdateDetectionGauge()
        {
            if (!_isStealthed)
            {
                // 은신 중이 아니면 게이지 감소
                _detectionGauge = Mathf.Max(0f, _detectionGauge - _detectionDecayRate * Time.deltaTime);
                return;
            }

            // 주변 NPC 스캔 (캐시 사용, 매 프레임 FindObjectsByType 방지)
            float totalDetection = 0f;
            NPCAwarenessSystem[] npcs = _npcCache;
            if (npcs == null || npcs.Length == 0)
            {
                // 감지 대상 없음 → 게이지 감소
                _detectionGauge = Mathf.Max(0f, _detectionGauge - _detectionDecayRate * Time.deltaTime);
                return;
            }

            Vector3 playerPos = transform.position;
            Vector3 playerForward = transform.forward;
            bool isNight = IsNightTime();

            foreach (var npc in npcs)
            {
                if (!npc.IsActive) continue;

                float detection = CalculateNPCDetection(npc, playerPos, playerForward, isNight);
                totalDetection += detection;
            }

            // 프레임당 최대 증가량 제한 (갑작스러운 발각 방지)
            float maxIncreasePerFrame = 30f * Time.deltaTime;
            float netChange = Mathf.Clamp(totalDetection * Time.deltaTime, -_detectionDecayRate * Time.deltaTime, maxIncreasePerFrame);

            _detectionGauge = Mathf.Clamp(_detectionGauge + netChange, 0f, 100f);
        }

        /// <summary>
        /// 단일 NPC의 플레이어 감지도를 계산합니다.
        /// </summary>
        private float CalculateNPCDetection(NPCAwarenessSystem npc, Vector3 playerPos, Vector3 playerForward, bool isNight)
        {
            if (npc == null) return 0f;

            Vector3 npcPos = npc.transform.position;
            Vector3 npcForward = npc.transform.forward;
            float distance = Vector3.Distance(playerPos, npcPos);

            // 감지 거리 계산 (레벨 차이 보정)
            float detectionRange = _baseDetectionRange;
            if (npc.NPCLevel > 0)
            {
                int levelDiff = _playerLevel - npc.NPCLevel;
                if (levelDiff >= 10)
                    detectionRange *= (1f - _levelRangeBonus);
            }

            // 야간 보정
            if (isNight)
                detectionRange *= _nightDetectionMultiplier;
            else
                detectionRange *= _dayDetectionMultiplier;

            // 어두운 망토 아이템 보정 (야간 감지 거리 50% 감소)
            if (isNight && HasItemEquipped("dark_cloak"))
                detectionRange *= 0.5f;

            // 은신 부츠 보정 (발소음 50% 감소 → 감지 거리 감소)
            if (HasItemEquipped("stealth_boots"))
                detectionRange *= 0.85f; // 발소음 감소로 감지 거리 15% 추가 감소

            // 거리가 너무 멀면 감지 없음
            if (distance > detectionRange)
                return 0f;

            // 거리 기반 감지 (가까울수록 높음)
            float distanceFactor = 1f - Mathf.Clamp01(distance / detectionRange);
            float detection = distanceFactor * 40f;

            // 시야각 확인 (NPC가 플레이어를 보고 있는가)
            Vector3 dirToPlayer = (playerPos - npcPos).normalized;
            float angleToPlayer = Vector3.Angle(npcForward, dirToPlayer);

            bool inSightCone = angleToPlayer < _detectionAngle;
            bool behindPlayer = Vector3.Angle(playerForward, -dirToPlayer) < (180f - _behindAngle);

            if (inSightCone)
            {
                // 정면 시야: 감지 증가
                detection *= 2f;
            }
            else
            {
                // 시야 밖: 감지 감소
                detection *= 0.3f;
            }

            // 플레이어 뒤에서 접근 시 감지 감소
            if (behindPlayer)
                detection *= 0.5f;

            // NPC 상태에 따른 보정
            switch (npc.CurrentAwarenessState)
            {
                case NPCAwarenessSystem.AwarenessState.Suspicious:
                    detection *= 1.5f;
                    break;
                case NPCAwarenessSystem.AwarenessState.Searching:
                    detection *= 2f;
                    break;
                case NPCAwarenessSystem.AwarenessState.Alert:
                    detection *= 1.8f;
                    break;
            }

            // 은신 물약 효과 (반투명 → 감지 감소)
            if (HasBuff("StealthInvisibility"))
                detection *= 0.3f;

            return detection;
        }

        /// <summary>
        /// 야간 여부 확인 (DayNightCycle 연동).
        /// </summary>
        private bool IsNightTime()
        {
            var dnc = FindAnyObjectByType<DayNightCycle>();
            if (dnc == null) return false;

            // DayNightCycle이 태양 각도를 추적 중이면 그대로 사용
            // 간단한 방식: TimeManager의 DayProgress 확인
            var timeManager = FindAnyObjectByType<TimeManager>();
            if (timeManager == null) return false;

            float progress = timeManager.DayProgress;
            // 0.0 ~ 0.25 (새벽), 0.75 ~ 1.0 (밤)
            return progress < 0.25f || progress > 0.75f;
        }

        /// <summary>
        /// 특정 버프 보유 여부 확인.
        /// </summary>
        private bool HasBuff(string buffId)
        {
            if (BuffManager.Instance == null) return false;
            var buffs = BuffManager.Instance.GetActiveBuffs();
            foreach (var b in buffs)
            {
                if (b.BuffId == buffId) return true;
            }
            return false;
        }

        /// <summary>
        /// 특정 아이템 장착 여부 확인 (임시 — 실제 장비 시스템 연동 필요).
        /// 인벤토리에 해당 아이템이 있는지 간단히 확인.
        /// </summary>
        private bool HasItemEquipped(string itemId)
        {
            // TODO: 실제 장비 슬롯 시스템 연동 (Phase 4 장비 시스템)
            // 현재는 임시로 인벤토리 확인
            if (PlayerInventory.Instance == null) return false;

            var slots = PlayerInventory.Instance.GetAllSlots();
            foreach (var slot in slots)
            {
                if (slot != null && slot.item != null && slot.item.id == itemId && slot.count > 0)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// 레벨 차이에 따른 감지 거리 보정 계수를 반환합니다.
        /// 플레이어 Lv > NPC Lv +10 → 감지거리 30% 감소
        /// </summary>
        private float GetLevelDetectionBonus()
        {
            return _levelRangeBonus;
        }

        /// <summary>
        /// 강제로 은신 해제 (암살 발각 등).
        /// </summary>
        public void ForceExitStealth()
        {
            if (!_isStealthed) return;
            _isStealthed = false;

            // SpeedModifier는 PlayerMovement에서 직접 관리하므로 제거

            _detectionGauge = 0f;
            OnStealthStateChanged?.Invoke(false);

            // ===== 2026-09-12: P4 은신 클로ak VFX 훅 — 강제 해제 시에도 클로ak 제거 =====
            HookCloakFX();
        }

        /// <summary>
        /// 발각 게이지 즉시 증가 (소음 발생 등).
        /// </summary>
        public void AddDetection(float amount)
        {
            if (!_isStealthed) return;
            _detectionGauge = Mathf.Clamp(_detectionGauge + amount, 0f, 100f);
        }

        // ===== 2026-09-11: 은신 렌더 피드 — 상태 변화 시에만 토글 =====
        private void UpdateStealthFeed()
        {
            if (_feedApplied == _isStealthed) return;
            _feedApplied = _isStealthed;
            ApplyStealthFeed(_isStealthed);
        }

        /// <summary>플레이어 하위 렌더러/머티리얼 캐시 수집 (중복 방지).</summary>
        private void EnsureFeedCache()
        {
            if (_feedMaterials != null && _feedMaterials.Length > 0) return;

            try
            {
                var target = _playerMovement != null ? _playerMovement.gameObject : gameObject;
                var rends = target.GetComponentsInChildren<Renderer>(true);
                // [272차 D] 장비 렌더러 집합 — 피드 수집에서 분리(본체 전용 피드 유지 계약)
                var gearSet = new System.Collections.Generic.HashSet<Renderer>();
                CollectGearRendererSet(gearSet);
                var matSet = new System.Collections.Generic.HashSet<Material>();
                var rendList = new System.Collections.Generic.List<Renderer>();

                foreach (var r in rends)
                {
                    if (r == null) continue;
                    if (gearSet.Contains(r)) continue;   // [272차 D] 장비는 피드 제외 — 완전 숨김 경로 소속
                    var mats = r.materials; // 인스턴스 머티리얼
                    bool added = false;
                    foreach (var m in mats)
                    {
                        if (m == null) continue;
                        if (matSet.Add(m)) added = true;
                    }
                    if (added) rendList.Add(r);
                }

                _feedRenderers = rendList.ToArray();
                var matList = new System.Collections.Generic.List<Material>(matSet);
                _feedMaterials = matList.ToArray();
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[StealthSystem] 피드 캐시 수집 실패: {e.Message}");
                _feedRenderers = new Renderer[0];
                _feedMaterials = new Material[0];
            }
        }

        /// <summary>
        /// [269차 A2/A3] 은신 유지 중 피드 캐시 리스캔 — 은신 도중 부착된 신규 렌더러/머티리얼만
        /// 캐시에 병합한 뒤 기존 적용 경로로 재적용한다. 원본색 캡처 맵은 유지되며 ContainsKey 가드로
        /// 기존 머티리얼의 원본이 중복/덮어쓰기되지 않는다(멱등). 복원은 병합된 캐시 전체를 캡처 맵
        /// 기준으로 원복하므로 적용 중 머티리얼의 원복 소실이 없다.
        /// </summary>
        private void RescanFeedCacheForNewAttach()
        {
            try
            {
                var target = _playerMovement != null ? _playerMovement.gameObject : gameObject;
                var rends = target.GetComponentsInChildren<Renderer>(true);

                var knownMats = new System.Collections.Generic.HashSet<Material>();
                if (_feedMaterials != null)
                    foreach (var m in _feedMaterials)
                        if (m != null) knownMats.Add(m);

                var knownRends = new System.Collections.Generic.HashSet<Renderer>();
                if (_feedRenderers != null)
                    foreach (var r in _feedRenderers)
                        if (r != null) knownRends.Add(r);

                // [272차 D] 재부착 장비 은닉 — 피드 조기 반환(newMats==0)과 무관하게 리스캔마다
                // 신규 장비 렌더러를 숨김 캐시에 등록·은닉(기존 추적분은 은닉 재단언).
                var gearSet = new System.Collections.Generic.HashSet<Renderer>();
                CollectGearRendererSet(gearSet);
                TrackAndHideGearRenderers(gearSet);

                var newMats = new System.Collections.Generic.List<Material>();
                var newRends = new System.Collections.Generic.List<Renderer>();
                foreach (var r in rends)
                {
                    if (r == null) continue;
                    if (gearSet.Contains(r)) continue;   // [272차 D] 장비는 피드 병합 제외 — 숨김 경로 소속
                    var mats = r.materials; // 인스턴스 머티리얼
                    bool anyNew = false;
                    foreach (var m in mats)
                    {
                        if (m == null) continue;
                        if (knownMats.Add(m))
                        {
                            newMats.Add(m);
                            anyNew = true;
                        }
                    }
                    if (anyNew && knownRends.Add(r)) newRends.Add(r);
                }

                if (newMats.Count == 0) return;   // 신규 부착 없음 — 캐시/캡처 무변경

                var mergedMats = new System.Collections.Generic.List<Material>(_feedMaterials ?? new Material[0]);
                mergedMats.AddRange(newMats);
                _feedMaterials = mergedMats.ToArray();

                var mergedRends = new System.Collections.Generic.List<Renderer>(_feedRenderers ?? new Renderer[0]);
                mergedRends.AddRange(newRends);
                _feedRenderers = mergedRends.ToArray();

                ApplyStealthFeed(true);   // 전체 재적용 — 캡처 맵 가드로 신규분만 실효 반영(멱등)
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[StealthSystem] 은신 중 피드 리스캔 실패 (은신 코어에는 영향 없음): {e.Message}");
            }
        }

        /// <summary>은신 피드 적용/해제 — 실패해도 은신 코어 로직은 절대 막히지 않게 전체 try-catch.</summary>
        private void ApplyStealthFeed(bool on)
        {
            try
            {
                EnsureFeedCache();

                // [272차 D] 장비 렌더러는 피드와 별도 경로 — ON: enabled=false 완전 숨김, OFF: 원본 복원.
                //   피드 머티리얼 조기 반환과 무관하게 항상 처리(해제 경로 누락 방지).
                ApplyGearHide(on);

                if (_feedMaterials == null) return;

                foreach (var mat in _feedMaterials)
                {
                    if (mat == null) continue;

                    if (on)
                    {
                        // URP 전용: Opaque → Transparent 전환
                        if (mat.HasProperty("_Surface"))
                            mat.SetFloat("_Surface", 1f);
                        if (mat.HasProperty("_BaseColor"))
                        {
                            if (!_feedOrigBase.ContainsKey(mat))
                                _feedOrigBase[mat] = mat.GetColor("_BaseColor");
                            Color c = _feedOrigBase[mat];
                            c.a = STEALTH_FEED_ALPHA;
                            mat.SetColor("_BaseColor", c);
                        }
                        if (mat.HasProperty("_Color"))
                        {
                            if (!_feedOrigColor.ContainsKey(mat))
                                _feedOrigColor[mat] = mat.GetColor("_Color");
                            Color c = _feedOrigColor[mat];
                            c.a = STEALTH_FEED_ALPHA;
                            mat.SetColor("_Color", c);
                        }

                        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                        mat.SetInt("_ZWrite", 0);
                        mat.DisableKeyword("_ALPHATEST_ON");
                        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    }
                    else
                    {
                        // 원본색 복원 + Opaque 복귀
                        if (mat.HasProperty("_BaseColor") && _feedOrigBase.TryGetValue(mat, out Color baseCol))
                            mat.SetColor("_BaseColor", baseCol);
                        if (mat.HasProperty("_Color") && _feedOrigColor.TryGetValue(mat, out Color col))
                            mat.SetColor("_Color", col);

                        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
                        mat.SetInt("_ZWrite", 1);
                        mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        mat.renderQueue = -1;
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[StealthSystem] 은신 피드 적용 실패 (은신 자체에는 영향 없음): {e.Message}");
            }
        }

        // ===== [272차 D] 은신 장비 완전 은닉 — 장비 렌더러 수집/숨김/복원 =====

        /// <summary>[272차 D] 장비 렌더러 집합 수집 — ArmorVisualAttachSystem 부착 비주얼 루트
        /// (GetAttachedVisualRoots — getter 신설) + WeaponEquipManager.CurrentVisual 무기 비주얼
        /// 하위 렌더러(비활성 포함). 실패는 격리(부분 집합 — 은신 코어에 영향 없음).</summary>
        private void CollectGearRendererSet(System.Collections.Generic.HashSet<Renderer> into)
        {
            try
            {
                var avas = ArmorVisualAttachSystem.Instance;
                if (avas != null)
                {
                    foreach (var root in avas.GetAttachedVisualRoots())
                    {
                        if (root == null) continue;
                        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                            if (r != null) into.Add(r);
                    }
                }
                var weapon = WeaponEquipManager.CurrentVisual;
                if (weapon != null)
                {
                    foreach (var r in weapon.GetComponentsInChildren<Renderer>(true))
                        if (r != null) into.Add(r);
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[StealthSystem] 장비 렌더러 수집 실패 (은신 코어에는 영향 없음): {e.Message}");
            }
        }

        /// <summary>[272차 D] 장비 렌더러 은닉 등록 — 원본 enabled 캐시(멱등 — 기존 캐시 보존) 후
        /// enabled=false 완전 숨김. 기존 추적분은 은닉 재단언(은신 중 외부 재활성 복구 방지).</summary>
        private void TrackAndHideGearRenderers(System.Collections.Generic.HashSet<Renderer> gearSet)
        {
            if (gearSet == null) return;
            foreach (var r in gearSet)
            {
                if (r == null) continue;
                if (!_hiddenGearOrigEnabled.ContainsKey(r))
                    _hiddenGearOrigEnabled[r] = r.enabled;   // 원본 상태 캐시 — OFF 복원 기준
                r.enabled = false;
            }
        }

        /// <summary>[272차 D] 장비 렌더러 복원 — 캐시된 원본 enabled로 되돌린 뒤 캐시 비움.
        /// 파괴된 렌더러(재부착 소멸)는 Unity null 판정으로 복원 스킵.</summary>
        private void RestoreGearRenderers()
        {
            foreach (var kv in _hiddenGearOrigEnabled)
            {
                var r = kv.Key;
                if (r == null) continue;
                r.enabled = kv.Value;
            }
            _hiddenGearOrigEnabled.Clear();
        }

        /// <summary>[272차 D] 장비 은닉 토글 — ApplyStealthFeed 격리 패턴 준용(전체 try-catch,
        /// 실패해도 은신 코어 로직은 절대 막히지 않음). Renderer.enabled 복원은 EditMode/Play 동일 동작.</summary>
        private void ApplyGearHide(bool on)
        {
            try
            {
                if (on)
                {
                    var gearSet = new System.Collections.Generic.HashSet<Renderer>();
                    CollectGearRendererSet(gearSet);
                    TrackAndHideGearRenderers(gearSet);
                }
                else
                {
                    RestoreGearRenderers();
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[StealthSystem] 장비 렌더러 숨김/복원 실패 (은신 자체에는 영향 없음): {e.Message}");
            }
        }

        // [269차 B] 화면 테두리 어두운 사각 드로잉(전용 IMGUI 훅 4면 스트립)은 전면 철수 —
        //   사용자 지시 "은신 시 화면 테두리 어두운 사각 제거". 은신 표시는 HUD 아이콘/발각 게이지가 담당하며
        //   드로잉 전용 훅/텍스처/색상·두께 필드군도 함께 정리됐다.

        private void OnDestroy()
        {
            // [272차 D] 파괴 시 장비 은닉 잔존 방지 — 은신 유지 중 시스템 파괴(씬 전환/도메인 정리)라도
            // 장비 렌더러가 enabled=false로 남지 않게 복원. 본체 피드 무복원은 기존 계약 그대로(무손상),
            // 기존 파괴 경로(isPlaying 분기 계약)는 미수정 — 신규 복원은 격리 try-catch.
            try { RestoreGearRenderers(); }
            catch (System.Exception) { /* 파괴 경로 격리 — 복원 실패가 파괴 자체를 막지 않음 */ }

            if (Instance == this)
                Instance = null;
        }
    }
}
