// U9-W2 (2026-09-19): 콘솔 경고 소음 정리 — Phase 46 애니메이션 마이그레이션 잔여 경고 억제(실수리는 ROADMAP_NEURAL_ANIMATION). 신규 경고는 억제되지 않는다.
#pragma warning disable 618
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.Core;
using ProjectName.Systems;

namespace ProjectName.UI.Toolkit
{
    /// <summary>
    /// UI Toolkit — 월드 이름표/체력바 오버레이 (병사 / 몬스터 / NPC 이름표).
    /// 원본 IMGUI 3종(GuardHeadUI / MonsterHeadUI / NameplateDisplay)의 데이터 소스·표시 규칙을
    /// 그대로 계승하고, 체력바는 새로 "입체(음각 트로프 + 세로 그라디언트 채움)" 스타일로 구현.
    ///
    /// [데이터 계승 요약]
    ///  - 뱡사(GuardPlaceholder): 앵커 transform.position + up*2.2f, IsAlive / CurrentHP / MaxHP /
    ///    GuardName / Level, 카메라 뒤(z<=0) 스킵. 채움색: ≥0.6 녹 / 0.3~0.6 노랑 / &lt;0.3 빨강 규약 →
    ///    신규 입체바는 병사=청록·초록 그라디언트, HP&lt;30%시 주황·적 경고 전환로 계승 보강.
    ///  - 몬스터(AnimalAI): 앵커 bounds.extents.y*1.35(최소 1.2), dist&gt;40m·뒷면(vp.z&lt;0)·화면 밖
    ///    마진 40px 스킵. 표시명 MonsterDatabase.displayName, 레벨 MonsterLevelManager.GetLevelDisplay
    ///    ("Lv." 이후), 티어색 EstimateTierByName(녹/노랑/주황/빨강). HP 바 90x8 + cur/max.
    ///  - NPC(NameplateDisplay): 앵커 up*2.0, 카메라 뒤 스킵, 플레이어 3m 이내일 때만 표시(이름만).
    ///    [102차] 영주(InvadedLordEncounter)가 NameplateDisplay 부모에 붙어 있으면 체력바 슬롯으로
    ///    승격 — [271차] fill #FF0000 단일(원장 101:5) 계승 + 고스트 트레일 동일 계약.
    ///
    /// [배치] UIToolkitBootstrap.Ensure → UIRoot의 "먼저"(index 0)에 부착되어 모든 창보다 아래 깔린다
    /// (첫 자식이 맨 아래). pickingMode=Ignore 전체로 게임 월드 클릭 통과.
    ///
    /// [성능] 유닛 수집 0.3s 스로틀 FindObjectsByType, 유닛 instanceID→풀 슬롯 고정 매핑(순서 뒤섞임 방지),
    /// 초기 풀 40 / 부족 시 10씩 / 상한 80. UIElement 처리는 Update 전체 속도, 프레임 GC 최소를 위해
    /// 스크래치 리스트 재사용.
    /// </summary>
    public class NameplateOverlayUTK : MonoBehaviour
    {
        // ═══════════════ 싱글턴 / 부트스트랩 ═══════════════
        private static NameplateOverlayUTK _instance;
        private static bool _spawnRequested;

        /// <summary>멱등 부트스트랩 — UIToolkitBootstrap.Ensure가 UIRoot 생성 직후 호출.</summary>
        public static void Ensure()
        {
            if (_instance != null || _spawnRequested) return;
            _spawnRequested = true;
            var go = new GameObject("NameplateOverlayUTK");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<NameplateOverlayUTK>();
        }

        // ═══════════════ 설정 상수 ═══════════════
        private const int    PoolInitial       = 40;    // 초기 풀
        private const int    PoolGrowStep      = 10;    // 부족 시 증분
        private const int    PoolMax           = 80;    // 상한
        private const float  ScanInterval      = 0.30f; // 유닛 수집 주기(s)
        private const float  CamRefreshInterval = 0.5f; // Camera.main 재조회 주기
        private const float  HeadRefreshInterval = 2f;  // 몬스터 bounds 재계산 주기
        private const float  ScreenMargin      = 40f;   // 화면 밖 스킵 마진(px)
        private const float  MonsterMaxDist    = 40f;   // 몬스터 최대 표시거리(m)

        // 이름/바 스펙
        private const float  SlotW             = 120f;  // 슬롯 컨테이너 폭(중앙정렬 기준)
        private const float  NameH             = 18f;   // 이름 라벨 높이
        private const float  LvH               = 16f;   // 몬스터 Lv 라벨 높이
        private const float  BarW              = 78f;   // Figma 101:5 gauge-container 진실치 78 — [80차] PlateW 통일 계약 유지([144차 P8-NP #2] 기록)
        private const float  BarH              = 9.6f;
        // [80차] 이름표 2행(이름 행/바 행) 폭 통일 — "두 줄 크기가 안맞아 어색" 해소(2026-10-15 HUD 영상 실측:
        // 병사 이름 행 114px vs 바 78px로 좌우 돌출). 두 행을 PlateW로 강제하고, 몬스터 배지(20+마진4)만큼
        // 이름 라벨을 PlateW-NameBadgeReserve로 채워 행 외곽선이 정확히 일치하게 한다.
        private const float  PlateW            = 96f;
        private const float  NameBadgeReserve  = 24f;
        private const float  NpcH              = 26f;   // NPC 이름표 높이

        // 라벨 배경 (다크 갈색 아크릴 반투명) — 요구 rgba(30,24,18,0.82)
        // [F-UI Phase1] GitHub-dark 팔레트 — Figma reference-monster-health-bar(어두운 트로프+적색 채움)
        private static readonly Color LabelBgColor   = new Color(0.086f, 0.114f, 0.133f, 0.92f); // #161B22 패널
        private static readonly Color GoldRing       = new Color(46 / 255f, 52 / 255f, 61 / 255f, 1f); // #2E343D 슬레이트 스트로크
        // [144차 P8-NP] 트로프 #1F242C — 101:5 gauge-container 기준. 판별: 코드 HP바 경로(barWrap+trough)는
        // 101:5 monster-health-bar 단독 바 구조(루트+게이지 컨테이너)이며 병사/영주/NPC/몬스터가 공유한다.
        // 110:14 참조판의 hp-bar-track(#451212, 98.4×6 r1.2)은 별도 노드 — 코드에 독립 트랙 없음 → 101:5 기준 적용.
        private static readonly Color TroughBg       = new Color(0x1F / 255f, 0x24 / 255f, 0x2C / 255f, 1f); // #1F242C 트로프(HP바 트랙)
        private static readonly Color BarGlassBg     = new Color(0x16 / 255f, 0x1B / 255f, 0x22 / 255f, 0.702f); // #161B22@0.702 — [144차 P8-NP] 101:5 루트 글래스 배경(BACKGROUND_BLUR:24 UTK 미지원 — 반투명 근사)
        private static readonly Color BarRootStroke  = new Color(0x30 / 255f, 0x36 / 255f, 0x3D / 255f, 0.502f); // #30363D@0.502 — [144차 P8-NP] 101:5 루트 스트로크
        private static readonly Color GaugeStroke    = new Color(0x4F / 255f, 0x59 / 255f, 0x64 / 255f, 1f);     // #4F5964 — [144차 P8-NP] 101:27 gauge-container 스트로크
        private static readonly Color BarFillRed     = new Color(1f, 0f, 0f, 1f);                                // #FF0000@1.00 — [271차] 101:5 health-bar-fill(스펙 §2)
        // [144차 P8-NP] 베벨 하이라이트 — 101:27 스트로크 #4F5964 1.2로 대체됨(참조 잔존)
        private static readonly Color BevelTopHi     = new Color(1f, 1f, 1f, 0.16f);          // 상좌 밝은 하이라이트
        private static readonly Color BevelBottomLo  = new Color(0f, 0f, 0f, 0.45f);          // 하우 어두운 베벨

        // [고스트 체력바 78차] 뒷줄(타격 흔적) 색 — 따뜻한 주황(피격 흔적 가독 — 병사 초록/몬스터 빨강 양쪽 대비)
        private static readonly Color GhostTrailColor = new Color(1f, 0.72f, 0.35f, 1f);

        // [271차] 원장 101:5 토큰 — 트랙 인셋 1.2·r=내부높이/2, fill=#FF0000 단일 r=자기높이/2.
        // 바 크기·위치·HP비율/GhostHp 로직 무수정 — 디자인 토큰만 치환(스펙 §2 "디자인만 교체").
        private const float  BarInset = 1.2f;                           // gauge-container inset 1.2
        private const float  BarTrackR = (BarH - 2f * BarInset) * 0.5f; // 트랙 r=내부높이/2 = 3.6
        private const float  BarFillH  = BarH - 2f * BarInset - 2f * 1.2f; // 트랙 스트로크(#4F5964 1.2) 안쪽 fill 높이 = 4.8
        private const float  BarFillR  = BarFillH * 0.5f;               // fill r=자기높이/2 = 2.4 (pill)

        // [272차] 원장 371:2 몬스터 명판 토큰 — 외곽 필 91.6×25.6 r6 / Lv배지 34×18 r3 / 이름 12px.
        //   HP바(271차 원장 101:5 통일본)는 무손상 — 몬스터 슬롯의 이름·Lv부만 교체(스펙 §Phase A1).
        // [273차 B2] 외곽 필 고정폭 철수 → HUG(auto) 행 + minWidth 91.6(원장 기본값) + maxWidth 160 가드.
        //   긴 이름 → [Lv배지][이름] 행이 최대 160까지 확장, 짧은 이름 → 91.6 유지(272차 Play 피드백 #3).
        //   [273차 B1] 병사도 동일 명판 승계(사용자 지시: 병사도 이름·레벨 신 UI 적용).
        private const float  MonsterPlateW   = 91.6f;   // 외곽 필 최소폭 = 원장 기본값(371:2)
        private const float  MonsterPlateMaxW = 160f;   // [273차 B2] 외곽 필 확장 상한 가드
        private const float  MonsterPlateH   = 25.6f;   // 외곽 필 높이(원장 371:2)
        private const float  MonsterPlateR   = 6f;      // 외곽 필 코너 r6
        private const float  MonsterLvBadgeW = 34f;     // Lv배지 최소폭 34(원장 기본값)×18 — [273차 B2] 텍스트 HUG
        private const float  MonsterLvBadgeH = 18f;
        private const float  MonsterLvBadgeR = 3f;      // Lv배지 r3

        // [272차] 원장 371:2 색 토큰 — #161B22@0.90 필 / #4F5964@0.70 스트로크 0.8 / #58A6FF@0.15 배지 필 /
        //   Lv 텍스트 #8CC2FF / 이름 텍스트 #F0F6FC(구 티어색 폐지 — 단일색 교체).
        private static readonly Color MonsterPlateFill   = new Color(0x16 / 255f, 0x1B / 255f, 0x22 / 255f, 0.90f); // #161B22@0.90
        private static readonly Color MonsterPlateStroke = new Color(0x4F / 255f, 0x59 / 255f, 0x64 / 255f, 0.70f); // #4F5964@0.70
        private static readonly Color MonsterLvBadgeFill = new Color(0x58 / 255f, 0xA6 / 255f, 0xFF / 255f, 0.15f); // #58A6FF@0.15
        private static readonly Color MonsterLvText      = new Color(0x8C / 255f, 0xC2 / 255f, 0xFF / 255f, 1f);    // #8CC2FF
        private static readonly Color MonsterNameText    = new Color(0xF0 / 255f, 0xF6 / 255f, 0xFC / 255f, 1f);    // #F0F6FC

        // 티어색 (MonsterHeadUI 팔레트 계승)
        // [272차] TierIntermediate/Advanced/Boss 3종·ResolveTierColor 폐지 — 원장 371:2 몬스터 이름·Lv부
        //   단일색(#8CC2FF/#F0F6FC) 교체로 EstimateTierByName 경유 티어색 소비처 소멸(근거 승계 주석).
        //   TierBeginner는 구 lvLabel(비표시 잔존 요소) 생성색으로 여전히 참조 — 잔존.
        private static readonly Color TierBeginner     = new Color(0.30f, 0.78f, 0.35f);


        // ═══════════════ 필드 ═══════════════
        private VisualElement _overlayRoot;   // 풀스크린 절대 오버레이 루트
        private float _rootW;
        private float _rootH;

        private Camera _cam;
        private float _camNextRefresh;

        private readonly List<Slot> _pool = new List<Slot>(PoolInitial);
        private readonly List<Slot> _allSlots = new List<Slot>(PoolInitial);
        private readonly Dictionary<int, Slot> _slotByUnit = new Dictionary<int, Slot>(PoolInitial);
        private readonly List<int> _removeScratch = new List<int>(16);   // 다이너서리 정리용 재사용

        private float _scanNext;

        private Transform _playerRoot;
        private float _playerNextRefresh;

        private MonsterLevelManager _levelMgr;

        // ═══════════════ 유닛 유형 ═══════════════
        private enum Kind { Guard, Monster, Npc, Duelist }   // [125차 후속25 R5] Duelist — 결투선수(병사형 이름표 계약)

        // ═══════════════ 풀 슬롯 ═══════════════
        private sealed class Slot
        {
            public int unitId;
            public bool used;
            public Kind kind;
            public Transform transform;
            public float headOffset = 2.0f;
            public float headHeight = 1.2f;
            public float headNextRefresh;

            // 데이터 참조
            public GuardPlaceholder guard;
            public AnimalAI monster;
            public NameplateDisplay npc;
            public InvadedLordEncounter lord;   // [102차] NPC 슬롯 승격 — 침략 영주 참조(병사와 동일 HP바)
            public ArenaDuelFighterTag duelist; // [125차 후속25 R5] 결투선수 — 병사형 이름표(이름행+HP바) 동일 계약

            // UI 요소
            public VisualElement root;
            public Label nameLabel;
            public Label lvLabel;
            public VisualElement barWrap;
            public VisualElement trough;
            public VisualElement fill;
            public Label ratioLabel;

            // [고스트 체력바 78차] 뒷줄(타격 흔적) — 풀 재사용 시 owner 비교로 리셋
            public VisualElement trailFill;
            public GhostHpDisplay ghost = new GhostHpDisplay();
            public Object ghostOwner;

            // [F5] 몬스터 헤드 — reference-monster-health-bar 구조 (level-badge + 이름 인라인)
            public VisualElement nameRow;     // [배지 + 이름] 가로
            public Label levelBadge;          // 티어색 배경 + 흰 레벨 숫자 (110:135 — 15.6×19.2 [144차 P8-NP])

            // [272차] 원장 371:2 몬스터 전용 명판 — 외곽 필(91.6×25.6) + Lv배지(34×18 'Lv.N') + 이름(12px).
            //   구 이름행(nameRow/levelBadge)은 영주·결투선수 공유 요소라 잔존 — [273차 B1]부터 몬스터·병사 슬롯에서 비표시 전환.
            public VisualElement monsterPlate;
            public Label monsterLvBadge;
            public Label monsterNameLabel;

            public float estHeight; // 종류별 추정 높이(위치 보정)

            public void Reset()
            {
                unitId = 0;
                used = false;
                guard = null;
                monster = null;
                npc = null;
                lord = null;                    // [102차] 풀 재사용 오염 방지(80차 패턴)
                duelist = null;                 // [125차 후속25 R5] 결투선수 슬롯 재사용 오염 방지
                transform = null;
                ghostOwner = null;              // [고스트 체력바] 재사용 시 다음 바인드에서 리셋 유도
                if (root != null) root.style.display = DisplayStyle.None;
            }
        }

        // ═══════════════ Unity 생명주기 ═══════════════
        private void OnEnable()
        {
            _instance = this;
        }

        private void Update()
        {
            var root = UIToolkitBootstrap.UIRoot;
            if (root == null) return;                       // UIRoot 미준비 — 조용히 스킵

            if (_overlayRoot == null || _overlayRoot.panel == null)
                AttachToRoot(root);
            if (_overlayRoot == null) return;

            RefreshCamera();
            if (_cam == null) return;                       // 카메라 없음 — 조용히 스킵

            // [U8 수리] 창 열리면 오버레이 전체 숨김 (게이트 유지)
            if (ProjectName.Core.UITransitionState.AnyWindowOpen)
            {
                if (_overlayRoot.style.display != DisplayStyle.None)
                    _overlayRoot.style.display = DisplayStyle.None;
                return;
            }
            if (_overlayRoot.style.display != DisplayStyle.Flex)
                _overlayRoot.style.display = DisplayStyle.Flex;

            _rootW = _overlayRoot.worldBound.width;
            _rootH = _overlayRoot.worldBound.height;
            if (_rootW <= 0f || _rootH <= 0f) return;

            RefreshLevelMgr();
            ScanUnitsThrottled();

            // 활성 슬롯 위치/데이터 갱신
            foreach (var slot in _allSlots)
            {
                if (!slot.used) continue;
                RefreshSlot(slot);
            }
        }

        // ═══════════════ 루트 부착 ═══════════════
        private void AttachToRoot(VisualElement root)
        {
            _overlayRoot = new VisualElement();
            _overlayRoot.name = "NameplateOverlay";
            _overlayRoot.style.position = Position.Absolute;
            _overlayRoot.style.left = 0f; _overlayRoot.style.right = 0f;
            _overlayRoot.style.top = 0f;  _overlayRoot.style.bottom = 0f;
            _overlayRoot.pickingMode = PickingMode.Ignore;  // 클릭 통과 필수
            // 먼저(index 0) 부착 → 모든 창보다 아래 깔려 이름표가 창에 겹치지 않도록.
            root.Insert(0, _overlayRoot);
        }

        // ═══════════════ 카메라 / 레벨 / 플레이어 ═══════════════
        private void RefreshCamera()
        {
            if (_cam != null && Time.unscaledTime < _camNextRefresh) return;
            _cam = Camera.main;
            _camNextRefresh = Time.unscaledTime + CamRefreshInterval;
        }

        private void RefreshLevelMgr()
        {
            if (_levelMgr == null)
                _levelMgr = MonsterLevelManager.Instance;   // getter가 부재 시 자동 생성
        }

        private void RefreshPlayer()
        {
            if (_playerRoot != null && Time.unscaledTime < _playerNextRefresh) return;
            var go = GameObject.FindGameObjectWithTag("Player");
            _playerRoot = go != null ? go.transform : null;
            _playerNextRefresh = Time.unscaledTime + 0.5f;
        }

        // ═══════════════ 유닛 수집 (0.3s 스로틀) ═══════════════
        private void ScanUnitsThrottled()
        {
            if (Time.unscaledTime < _scanNext) return;
            _scanNext = Time.unscaledTime + ScanInterval;

            // ── 병사 ──
            var guards = Object.FindObjectsByType<GuardPlaceholder>(FindObjectsSortMode.None);
            foreach (var g in guards)
            {
                if (g == null || !g.IsAlive) continue;   // 사망 스킵 (GuardHeadUI 규칙 계승)
                Slot slot = AcquireOrGetSlot(g.GetInstanceID(), g);
                if (slot != null) BindGuard(slot, g);
            }

            // ── 몬스터 ──
            var monsters = Object.FindObjectsByType<AnimalAI>(FindObjectsSortMode.None);
            foreach (var m in monsters)
            {
                if (m == null || !m.IsAlive) continue;   // 사망 스킵 (MonsterHeadUI 규칙 계승)
                Slot slot = AcquireOrGetSlot(m.GetInstanceID(), m);
                if (slot != null) BindMonster(slot, m);
            }

            // ── NPC ──
            var npcs = Object.FindObjectsByType<NameplateDisplay>(FindObjectsSortMode.None);
            foreach (var n in npcs)
            {
                if (n == null) continue;
                Slot slot = AcquireOrGetSlot(n.transform.GetInstanceID(), n);
                if (slot != null) BindNpc(slot, n);
            }

            // [125차 후속25 R5] 결투선수 — 기존 병사형 이름표(이름행+HP바)에 선수 이름 바인딩(사용자 계약).
            //   커스텀 TextMesh/마커 폐기 — 기존 오버레이 경로만 사용.
            var duelists = Object.FindObjectsByType<ArenaDuelFighterTag>(FindObjectsSortMode.None);
            foreach (var f in duelists)
            {
                if (f == null || !f.IsAlive) continue;
                Slot slot = AcquireOrGetSlot(f.GetInstanceID(), f);
                if (slot != null) BindDuelist(slot, f);
            }

            // ── 미할당(사망/파괴/해제) 슬롯 회수 ──
            _removeScratch.Clear();
            foreach (var kv in _slotByUnit)
            {
                if (kv.Value != null && !kv.Value.used)
                    _removeScratch.Add(kv.Key);
            }
            foreach (int id in _removeScratch)
            {
                if (_slotByUnit.TryGetValue(id, out Slot slot))
                {
                    _slotByUnit.Remove(id);
                    slot.Reset();
                    _pool.Add(slot);
                    if (_allSlots.Remove(slot))
                    {
                        if (slot.root != null) slot.root.RemoveFromHierarchy();
                    }
                }
            }
        }

        /// <summary>instanceID 기준 풀 슬롯 확보(고정 매핑). 없으면 새/여유 슬롯 반환. null이면 null.</summary>
        private Slot AcquireOrGetSlot(int unitId, Component comp)
        {
            if (_slotByUnit.TryGetValue(unitId, out Slot existing))
            {
                if (existing.used) return existing;
                _slotByUnit.Remove(unitId);  // 부실 매핑 재취득
            }

            Slot slot = PopFreeSlot();
            if (slot == null) return null;   // 풀 상한 도달
            _slotByUnit[unitId] = slot;
            slot.unitId = unitId;
            slot.transform = comp.transform;
            slot.used = true;
            return slot;
        }

        private Slot PopFreeSlot()
        {
            // 여유 슬롯 우선
            for (int i = 0; i < _pool.Count; i++)
            {
                Slot free = _pool[i];
                if (!free.used) { _pool.RemoveAt(i); EnsureElements(free); _allSlots.Add(free); return free; }
            }
            // 부족 시 증분 (상한 초과 시 null)
            if (_allSlots.Count >= PoolMax) return null;
            int grow = Mathf.Min(PoolGrowStep, PoolMax - _allSlots.Count);
            for (int i = 0; i < grow; i++)
            {
                var s = new Slot();
                _pool.Add(s);
            }
            Slot got = _pool[0];
            _pool.RemoveAt(0);
            EnsureElements(got);
            _allSlots.Add(got);
            return got;
        }

        // ═══════════════ 바인딩 ═══════════════
        private void BindGuard(Slot slot, GuardPlaceholder g)
        {
            slot.kind = Kind.Guard;
            slot.guard = g;
            slot.monster = null;
            slot.npc = null;
            slot.lord = null;                  // [102차] 풀 재사용 오염 방지
            slot.duelist = null;               // [125차 후속25 R5] 슬롯 재사용 오염 방지
            slot.headOffset = 2.2f;            // GuardHeadUI 앵커 계승
            // [273차 B1] 병사도 몬스터 명판(원장 371:2) 승계 — estHeight도 명판 기준으로 승계(BindMonster와 동일 앵커 보정).
            //   구 [80차] 병사 2행 기준 수식(NameH + BarH + 4f)은 제거계약으로 승계(명판 승계로 2행 높이 근거 소멸).
            slot.estHeight = MonsterPlateH + BarH + 4f;
            slot.nameRow.style.width = PlateW;                 // [80차] 두 행 폭 통일(풀 재사용 오염 방지 재설정)
            slot.nameLabel.style.width = PlateW;               // [80차] 배지 없는 병사 — 라벨이 행 전체를 채움
            slot.nameRow.style.display = DisplayStyle.None;      // [273차 B1] 병사 — 구 이름행 비표시(몬스터와 동일 계약)
            slot.monsterPlate.style.display = DisplayStyle.Flex; // [273차 B1] 병사 — 몬스터와 동일 명판 표시(이름·Lv 신 UI 승계)
            slot.lvLabel.style.display = DisplayStyle.None;
            slot.levelBadge.style.display = DisplayStyle.None;   // [F5] 배지 — 병사 미표시(구 이름행 비표시와 동일 계약)
            slot.barWrap.style.display = DisplayStyle.Flex;
        }

        private void BindMonster(Slot slot, AnimalAI m)
        {
            slot.kind = Kind.Monster;
            slot.monster = m;
            slot.guard = null;
            slot.npc = null;
            slot.lord = null;                  // [102차] 풀 재사용 오염 방지
            slot.duelist = null;               // [125차 후속25 R5] 슬롯 재사용 오염 방지
            // 병사와 동형 2행(이름+배지 행 / 바 행) — estHeight도 병사 기준(BindGuard)과 동일
            slot.estHeight = NameH + BarH + 4f;   // 병사 2행 동형 — BindGuard 기준(NameH + BarH + 4f)과 동일
            // [272차] 원장 371:2 — 몬스터 이름/Lv부를 신규 명판(91.6×25.6)으로 교체. 구 이름행(nameRow·levelBadge)은
            //   영주/결투선수 공유 요소라 생성·바인드 라인 잔존(소스계약 핀 유지) — [273차 B1]부터 병사도 비표시 전환.
            slot.nameRow.style.display = DisplayStyle.None;        // [272차] 구 이름행 비표시(티어 배지 동반 무효)
            slot.monsterPlate.style.display = DisplayStyle.Flex;   // [272차] 원장 371:2 신규 명판 표시
            slot.estHeight = MonsterPlateH + BarH + 4f;            // [272차] 명판 높이 25.6 반영 앵커 보정(위 구 산식 덮어쓰기)
            slot.lvLabel.style.display = DisplayStyle.None;        // [F5] 배지로 대체
            slot.levelBadge.style.display = DisplayStyle.Flex;     // [F5] 티어색 배지
            slot.barWrap.style.display = DisplayStyle.Flex;
            // bounds 기반 앵커 (MonsterHeadUI 계승)
            if (Time.unscaledTime >= slot.headNextRefresh)
            {
                slot.headHeight = ComputeHeadHeight(m.transform);
                slot.headNextRefresh = Time.unscaledTime + HeadRefreshInterval;
            }
        }

        private void BindDuelist(Slot slot, ArenaDuelFighterTag f)
        {
            // [125차 후속25 R5] 병사형 이름표 계약(BindGuard 동일 레이아웃) — 이름행+HP바, 배지/스탯 없음
            slot.kind = Kind.Duelist;
            slot.duelist = f;
            slot.guard = null;
            slot.monster = null;
            slot.npc = null;
            slot.lord = null;
            slot.headOffset = 2.2f;            // 병사 앵커 계승
            slot.estHeight = NameH + BarH + 4f;
            slot.nameRow.style.width = PlateW;
            slot.nameLabel.style.width = PlateW;
            slot.nameRow.style.display = DisplayStyle.Flex;      // [272차] 몬스터 명판 전환 슬롯 재사용 — 구 이름행 복원
            slot.monsterPlate.style.display = DisplayStyle.None; // [273차 B1] 몬스터 명판 — 비몬스터·비병사 슬롯 비표시(풀 재사용 오염 방지)
            slot.lvLabel.style.display = DisplayStyle.None;
            slot.levelBadge.style.display = DisplayStyle.None;
            slot.barWrap.style.display = DisplayStyle.Flex;
        }

        private void BindNpc(Slot slot, NameplateDisplay n)
        {
            slot.kind = Kind.Npc;
            slot.npc = n;
            slot.guard = null;
            slot.monster = null;
            slot.duelist = null;               // [125차 후속25 R5] 슬롯 재사용 오염 방지
            // [102차] 영주 판정 — NameplateDisplay 부모 체인의 InvadedLordEncounter. 있으면
            // 병사와 동일하게 이름+체력바 2행 슬롯으로 승격(풀 재사용 오염 방지 — 매 바인드 재판정).
            slot.lord = n != null ? n.GetComponentInParent<InvadedLordEncounter>() : null;
            slot.headOffset = 2.0f;            // NameplateDisplay 앵커 계승
            slot.estHeight = slot.lord != null ? NameH + BarH + 4f : NpcH;   // [102차] 영주=병사 2행 높이
            slot.nameRow.style.width = PlateW;                 // [80차] NPC 이름 pill도 동일 폭(시각 일관성)
            slot.nameLabel.style.width = PlateW;
            slot.nameRow.style.display = DisplayStyle.Flex;      // [272차] 몬스터 명판 전환 슬롯 재사용 — 구 이름행 복원
            slot.monsterPlate.style.display = DisplayStyle.None; // [273차 B1] 몬스터 명판 — 비몬스터·비병사 슬롯 비표시(풀 재사용 오염 방지)
            slot.lvLabel.style.display = DisplayStyle.None;
            slot.levelBadge.style.display = DisplayStyle.None;   // [F5]
            slot.barWrap.style.display = slot.lord != null
                ? DisplayStyle.Flex                              // [102차] 영주 — 체력바 표시
                : DisplayStyle.None;
        }

        // ═══════════════ 프레임 갱신 ═══════════════
        private void RefreshSlot(Slot slot)
        {
            // 사망/파괴 유닛 — [80차] 즉시 숨김 수리: used=false만 두면 루트가 마지막 위치에 DisplayStyle.Flex로
            // 남아 다음 스캔 회수(최대 0.3s)까지 이름표가 빈 공중에 부유했다(HUD 영상 00:50~ 실측).
            if (!SlotAlive(slot)) { slot.used = false; Hide(slot); return; }

            switch (slot.kind)
            {
                case Kind.Guard:   RefreshGuard(slot); break;
                case Kind.Monster: RefreshMonster(slot); break;
                case Kind.Npc:     RefreshNpc(slot); break;
                case Kind.Duelist: RefreshDuelist(slot); break;   // [125차 후속25 R5]
            }
        }

        private bool SlotAlive(Slot slot)
        {
            if (slot.transform == null) return false;
            switch (slot.kind)
            {
                case Kind.Guard:   return slot.guard != null && slot.guard.IsAlive;
                case Kind.Monster: return slot.monster != null && slot.monster.IsAlive;
                case Kind.Npc:     return slot.npc != null;
                case Kind.Duelist: return slot.duelist != null && slot.duelist.IsAlive;   // [125차 후속25 R5]
                default: return false;
            }
        }

        private void RefreshDuelist(Slot slot)
        {
            // [125차 후속25 R5] 결투선수 — 병사형 그라디언트/고스트 트레일 계약 완전 재사용(신규 UI 없음)
            ArenaDuelFighterTag f = slot.duelist;
            if (f == null) return;

            float ratio = f.HpFraction;
            float front = TickGhost(slot, f, ratio);
            slot.nameLabel.text = f.DisplayName;
            SetFillWidth(slot, front);
            SetTrailWidth(slot, slot.ghost.Trail);
            // [271차] fill #FF0000 단일(원장 101:5) — 생성 시 지정, 프레임 갱신 불필요
            slot.ratioLabel.text = Mathf.RoundToInt(ratio * 100f).ToString() + "%";

            PlaceSlot(slot);
        }

        // ─── 뱡사 ───
        private void RefreshGuard(Slot slot)
        {
            GuardPlaceholder g = slot.guard;
            if (g == null) return;

            float ratio = g.MaxHP > 0f ? Mathf.Clamp01(g.CurrentHP / g.MaxHP) : 0f;
            float front = TickGhost(slot, g, ratio);          // [고스트 체력바] 앞줄=실제 즉시, 뒷줄 추격
            slot.nameLabel.text = g.GuardName + " Lv." + g.Level.ToString();
            // [273차 B1] 병사 명판 승계 — 이름=g.GuardName / Lv=g.Level(몬스터 명판 계약과 동일 피드).
            //   구 이름행 라벨 갱신은 소스계약 핀 유지로 잔존(비표시 — BindGuard 참조). HP비율 채움은
            //   271차 원장 101:5 #FF0000 단일 계약 그대로(톤/사망 처리 기존 병사 계약 승계).
            slot.monsterLvBadge.text = "Lv." + g.Level.ToString();
            slot.monsterNameLabel.text = g.GuardName;
            SetFillWidth(slot, front);
            SetTrailWidth(slot, slot.ghost.Trail);
            // [271차] fill #FF0000 단일(원장 101:5 — 경고 그라디언트 폐지, 생성 시 지정)
            slot.ratioLabel.text = Mathf.RoundToInt(ratio * 100f).ToString() + "%";

            PlaceSlot(slot);
        }

        // ─── 몬스터 ───
        private void RefreshMonster(Slot slot)
        {
            AnimalAI m = slot.monster;
            if (m == null) return;

            string displayName = ResolveDisplayName(m);
            // [272차] 구 Color tierColor = ResolveTierColor(displayName) 폐지 — 원장 371:2 몬스터 이름·Lv부
            //   단일색(#F0F6FC/#8CC2FF) 교체, EstimateTierByName 경유 티어색 산출 소비처 소멸(근거 승계).

            slot.nameLabel.text = displayName;
            // [80차] 이름 행 폭 = 바 행 폭 통일 — 배지(20+마진4)를 제외한 라벨이 행 나머지를 채워
            // 행 외곽이 96px로 바와 정확히 일치(구: 라벨 auto 폭 → 이름 길이마다 행 폭 들쭉날쭉).
            slot.nameRow.style.width = PlateW;
            slot.nameLabel.style.width = PlateW - NameBadgeReserve;
            // [272차] 원장 371:2 Lv배지 — 'Lv.N' 배지 텍스트 이원화(N=기존 Level 값, 구 "Lv." 이후 결합 로직 대체).
            //   구 티어색 배지(levelBadge) 텍스트/배경 갱신은 비표시 전환으로 무효 — 라인 폐지(근거 승계 상단 주석).
            slot.monsterLvBadge.text = "Lv." + m.Level.ToString();
            slot.monsterNameLabel.text = displayName;

            float ratio = m.MaxHP > 0f ? Mathf.Clamp01(m.CurrentHP / m.MaxHP) : 0f;
            float front = TickGhost(slot, m, ratio);          // [고스트 체력바] 앞줄=실제 즉시, 뒷줄 추격
            SetFillWidth(slot, front);
            SetTrailWidth(slot, slot.ghost.Trail);
            // [271차] 몬스터=병사 공통 원장 101:5 fill #FF0000 단일 — [무번호 179] 그라디언트 경고 대체
            //   (사용자 지시 [271차]: "몬스터+병사 체력바 monster-health-bar 원장 통일")
            slot.ratioLabel.text = Mathf.RoundToInt(ratio * 100f).ToString() + "%";

            PlaceSlot(slot);
        }

        // ─── NPC (플레이어 근접 시만) ───
        private void RefreshNpc(Slot slot)
        {
            NameplateDisplay n = slot.npc;
            if (n == null) return;

            // [102차] 영주 슬롯 — 종결/사망 시 즉시 숨김(SlotAlive의 Npc 경로는 npc 파괴만 보므로
            // RefreshNpc 내부에서 먼저 처리해 RefreshSlot 충돌 없이 정리).
            InvadedLordEncounter lord = slot.lord;
            if (lord != null)
            {
                if (lord.IsDead || lord.State == InvadedLordEncounter.EncounterState.Resolved)
                { slot.used = false; Hide(slot); return; }

                RefreshPlayer();   // 0.5s 캐시
                bool lordNearby = false;
                if (_playerRoot != null)
                {
                    float dSqr = (n.transform.position - _playerRoot.position).sqrMagnitude;
                    lordNearby = dSqr <= n.InteractRange * n.InteractRange;
                }
                if (!lordNearby) { Hide(slot); return; }

                slot.nameLabel.text = n.DisplayName;            // "👑 세드릭 경" 그대로
                float lordRatio = lord.MaxHP > 0f ? Mathf.Clamp01(lord.CurrentHP / lord.MaxHP) : 0f;
                float lordFront = TickGhost(slot, lord, lordRatio);   // [고스트 체력바] 앞줄=실제 즉시, 뒷줄 추격
                SetFillWidth(slot, lordFront);
                SetTrailWidth(slot, slot.ghost.Trail);
                // [271차] 영주도 동일 공유 fill(#FF0000 단일 — 생성 시 지정, 원장 101:5)
                slot.ratioLabel.text = Mathf.RoundToInt(lordRatio * 100f).ToString() + "%";

                PlaceSlot(slot);
                return;
            }

            RefreshPlayer();   // 0.5s 캐시
            bool nearby = false;
            if (_playerRoot != null)
            {
                // NameplateDisplay 상호작용 범위 계승 (기본 3m)
                float range = n.InteractRange;
                float distSqr = (n.transform.position - _playerRoot.position).sqrMagnitude;
                nearby = distSqr <= range * range;
            }
            if (!nearby) { Hide(slot); return; }

            slot.nameLabel.text = n.DisplayName;
            PlaceSlot(slot);
        }

        // ═══════════════ 위치 투영 + cull ═══════════════
        private void PlaceSlot(Slot slot)
        {
            Vector3 anchor = slot.transform.position + Vector3.up
                * (slot.kind == Kind.Monster ? slot.headHeight : slot.headOffset);

            Vector3 vp = _cam.WorldToViewportPoint(anchor);
            if (vp.z <= 0f) { Hide(slot); return; }              // 카메라 뒤

            // 몬스터 거리 스킵 (MonsterHeadUI 40m 계승)
            if (slot.kind == Kind.Monster)
            {
                float dist = Vector3.Distance(_cam.transform.position, anchor);
                if (dist > MonsterMaxDist) { Hide(slot); return; }
            }

            float x = vp.x * _rootW;
            float y = (1f - vp.y) * _rootH;

            // 화면 밖 마진 스킵
            if (x < -ScreenMargin || x > _rootW + ScreenMargin ||
                y < -ScreenMargin || y > _rootH + ScreenMargin) { Hide(slot); return; }

            slot.root.style.display = DisplayStyle.Flex;
            slot.root.style.left = x - SlotW * 0.5f;
            slot.root.style.top = y - slot.estHeight;
        }

        private void SetFillWidth(Slot slot, float ratio)
        {
            float pct = Mathf.Clamp01(ratio) * 100f;
            slot.fill.style.width = new Length(pct, LengthUnit.Percent);
        }

        /// <summary>[고스트 체력바 78차] 뒷줄(타격 흔적) 폭 — 앞줄보다 클 때만 보인다(오른쪽 갭).</summary>
        private void SetTrailWidth(Slot slot, float ratio)
        {
            if (slot.trailFill == null) return;
            float pct = Mathf.Clamp01(ratio) * 100f;
            slot.trailFill.style.width = new Length(pct, LengthUnit.Percent);
        }

        /// <summary>[고스트 체력바 78차] 슬롯 틱 — 유닛 교체(풀 재사용) 리셋 + 앞줄 즉시/뒷줄 추격. 실제 비율 반환.</summary>
        private float TickGhost(Slot slot, Object owner, float actualRatio)
        {
            if (!ReferenceEquals(slot.ghostOwner, owner))
            {
                slot.ghostOwner = owner;
                slot.ghost.Reset(actualRatio);
            }
            slot.ghost.Tick(actualRatio, Time.deltaTime);
            return slot.ghost.Front;
        }

        private void Hide(Slot slot)
        {
            if (slot.root != null && slot.root.style.display != DisplayStyle.None)
                slot.root.style.display = DisplayStyle.None;
        }

        // ═══════════════ 표시명 / 레벨 / 티어 헬퍼 (MonsterHeadUI 계승) ═══════════════
        private static string ResolveDisplayName(AnimalAI ai)
        {
            string id = ai != null ? ai.MonsterId : null;
            if (string.IsNullOrEmpty(id)) return "?";
            MonsterDef def = MonsterDatabase.Get(id);
            if (def != null && !string.IsNullOrEmpty(def.displayName)) return def.displayName;
            return id;
        }

        private string ResolveLevelText(AnimalAI ai)
        {
            if (_levelMgr == null || ai == null) return "Lv.?";
            string raw = _levelMgr.GetLevelDisplay(ai.Level);   // "🟢 Lv.5"
            int idx = raw.IndexOf("Lv.", System.StringComparison.Ordinal);
            return idx >= 0 ? raw.Substring(idx) : raw;
        }

        // [272차] ResolveTierColor 폐지 — 원장 371:2 몬스터 이름·Lv부 단일색(#F0F6FC/#8CC2FF) 교체로
        //   EstimateTierByName 경유 티어색 소비처 소멸. 근거 승계: 구 몬스터 Lv 색은 티어
        //   (Beginner 녹/Intermediate 노랑/Advanced 주황/Boss 빨강) 팔레트였으며 TierIntermediate/
        //   Advanced/Boss 필드와 본 메서드를 동반 폐지(TierBeginner는 구 lvLabel 잔존 생성색으로 유지).

        /// <summary>몬스터 머리 높이 — Renderer bounds.extents.y * 1.35 (최소 1.2m), MonsterHeadUI 계승.</summary>
        private static float ComputeHeadHeight(Transform t)
        {
            Renderer[] renderers = t.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return 1.2f;
            try
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                    if (renderers[i] != null) b.Encapsulate(renderers[i].bounds);
                return Mathf.Max(b.extents.y * 1.35f, 1.2f);
            }
            catch (System.Exception)
            {
                return 1.2f;
            }
        }

        // ═══════════════ 슬롯 UI 구성 ═══════════════
        private void EnsureElements(Slot slot)
        {
            if (slot.root != null)
            {
                // 풀 회수 후 재사용 시 계층 재부착 (Release에서 RemoveFromHierarchy 했으므로)
                if (_overlayRoot != null && slot.root.parent == null)
                    _overlayRoot.Add(slot.root);
                return;
            }

            slot.root = new VisualElement();
            slot.root.name = "NameplateSlot";
            slot.root.style.position = Position.Absolute;
            slot.root.style.width = SlotW;
            slot.root.style.flexDirection = FlexDirection.Column;
            slot.root.style.alignItems = Align.Center;
            slot.root.pickingMode = PickingMode.Ignore;
            slot.root.style.display = DisplayStyle.None;
            _overlayRoot.Add(slot.root);

            // [F5] 이름 행 — 배지 + 이름 가로 (몬스터는 배지 표시, 병사/NPC는 배지 숨김)
            slot.nameRow = new VisualElement();
            slot.nameRow.style.flexDirection = FlexDirection.Row;
            slot.nameRow.style.alignItems = Align.Center;
            slot.nameRow.style.justifyContent = Justify.Center;
            slot.nameRow.pickingMode = PickingMode.Ignore;
            slot.root.Add(slot.nameRow);

            // 레벨 배지 — 티어색 배경 + 흰 숫자 (reference-monster-health-bar level-badge 110:135)
            // [144차 P8-NP] 15.6×19.2(구 20×18) + 스트로크 #FFFFFF@0.502 0.6 + 좌우 pad 4.8 신설, r3 유지
            slot.levelBadge = new Label();
            slot.levelBadge.style.width = 15.6f;
            slot.levelBadge.style.height = 19.2f;
            slot.levelBadge.style.fontSize = 12f;
            slot.levelBadge.style.unityFontStyleAndWeight = UnityEngine.FontStyle.Bold;
            slot.levelBadge.style.unityTextAlign = TextAnchor.MiddleCenter;
            slot.levelBadge.style.color = new StyleColor(Color.white);
            slot.levelBadge.style.borderTopLeftRadius = 3f; slot.levelBadge.style.borderTopRightRadius = 3f;
            slot.levelBadge.style.borderBottomLeftRadius = 3f; slot.levelBadge.style.borderBottomRightRadius = 3f;
            slot.levelBadge.style.borderTopWidth = 0.6f; slot.levelBadge.style.borderBottomWidth = 0.6f;
            slot.levelBadge.style.borderLeftWidth = 0.6f; slot.levelBadge.style.borderRightWidth = 0.6f;
            slot.levelBadge.style.borderTopColor = new StyleColor(new Color(1f, 1f, 1f, 0.502f));
            slot.levelBadge.style.borderBottomColor = new StyleColor(new Color(1f, 1f, 1f, 0.502f));
            slot.levelBadge.style.borderLeftColor = new StyleColor(new Color(1f, 1f, 1f, 0.502f));
            slot.levelBadge.style.borderRightColor = new StyleColor(new Color(1f, 1f, 1f, 0.502f));
            slot.levelBadge.style.paddingLeft = 4.8f; slot.levelBadge.style.paddingRight = 4.8f;
            slot.levelBadge.style.marginRight = 4f;
            slot.levelBadge.pickingMode = PickingMode.Ignore;
            slot.levelBadge.style.display = DisplayStyle.None;
            slot.nameRow.Add(slot.levelBadge);

            // 이름 라벨 — 다크 아크릴 배경 + 골드 1px + 라운드 4px
            slot.nameLabel = new Label();
            slot.nameLabel.style.backgroundColor = new StyleColor(LabelBgColor);
            slot.nameLabel.style.borderTopWidth = 1f; slot.nameLabel.style.borderBottomWidth = 1f;
            slot.nameLabel.style.borderLeftWidth = 1f; slot.nameLabel.style.borderRightWidth = 1f;
            slot.nameLabel.style.borderTopColor = new StyleColor(GoldRing);
            slot.nameLabel.style.borderBottomColor = new StyleColor(GoldRing);
            slot.nameLabel.style.borderLeftColor = new StyleColor(GoldRing);
            slot.nameLabel.style.borderRightColor = new StyleColor(GoldRing);
            slot.nameLabel.style.borderTopLeftRadius = 4f; slot.nameLabel.style.borderTopRightRadius = 4f;
            slot.nameLabel.style.borderBottomLeftRadius = 4f; slot.nameLabel.style.borderBottomRightRadius = 4f;
            slot.nameLabel.style.width = PlateW;   // [80차] 이름 행 폭 = 바 행 폭 통일
            slot.nameLabel.style.height = NameH;
            slot.nameLabel.style.fontSize = 13.2f;   // [144차 P8-NP] 110:136 monster-name 13.2(lineH 16 — UTK line-height 미지원, NameH=18로 근사)
            slot.nameLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            slot.nameLabel.style.color = new StyleColor(Color.white);
            slot.nameLabel.style.whiteSpace = WhiteSpace.NoWrap;
            slot.nameLabel.pickingMode = PickingMode.Ignore;
            slot.nameRow.Add(slot.nameLabel);

            // 몬스터 전용 Lv 라벨 (티어색)
            slot.lvLabel = new Label();
            slot.lvLabel.style.width = SlotW - 6f;
            slot.lvLabel.style.height = LvH;
            slot.lvLabel.style.fontSize = 12f;
            slot.lvLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            slot.lvLabel.style.color = new StyleColor(TierBeginner);
            slot.lvLabel.pickingMode = PickingMode.Ignore;
            slot.root.Add(slot.lvLabel);

            // ═══ 입체 HP바 ═══ (101:5 monster-health-bar 구조: 루트 barWrap + 게이지 컨테이너 trough)
            slot.barWrap = new VisualElement();
            slot.barWrap.name = "HpBarFrame";
            // [144차 P8-NP #2] Figma 진실치 78(101:5 gauge-container) — [80차] 두 행 폭 통일 계약 유지
            // (barWrap.width=PlateW=96 의도적 통일, 구 78 — 폭 계약은 유지+기록)
            slot.barWrap.style.width = PlateW;
            slot.barWrap.style.height = BarH;
            slot.barWrap.style.marginTop = 4f;
            slot.barWrap.style.marginBottom = 2f;
            slot.barWrap.style.flexShrink = 0f;
            slot.barWrap.pickingMode = PickingMode.Ignore;
            // [144차 P8-NP #4] 루트 글래스 배경 #161B22@0.702 (101:5 fills — BACKGROUND_BLUR:24 UTK 미지원, 반투명 근사)
            slot.barWrap.style.backgroundColor = new StyleColor(BarGlassBg);
            // [144차 P8-NP #5] 루트 스트로크 #30363D@0.502 0.6 (구 GoldRing #2E343D 1px)
            slot.barWrap.style.borderTopWidth = 0.6f; slot.barWrap.style.borderBottomWidth = 0.6f;
            slot.barWrap.style.borderLeftWidth = 0.6f; slot.barWrap.style.borderRightWidth = 0.6f;
            slot.barWrap.style.borderTopColor = new StyleColor(BarRootStroke);
            slot.barWrap.style.borderBottomColor = new StyleColor(BarRootStroke);
            slot.barWrap.style.borderLeftColor = new StyleColor(BarRootStroke);
            slot.barWrap.style.borderRightColor = new StyleColor(BarRootStroke);
            // [144차 P8-NP #3] 루트 코너 pill — 101:5/101:27 r1198.8 = pill(완전 원형 근사 BarH/2).
            // 110:14 track r1.2와 공존 — barWrap만 pill, 트로프(trough)는 r2 유지(아래).
            slot.barWrap.style.borderTopLeftRadius = BarH * 0.5f; slot.barWrap.style.borderTopRightRadius = BarH * 0.5f;
            slot.barWrap.style.borderBottomLeftRadius = BarH * 0.5f; slot.barWrap.style.borderBottomRightRadius = BarH * 0.5f;
            slot.root.Add(slot.barWrap);

            // 게이지 컨테이너 트로프 — 101:27 gauge-container 대응
            // [144차 P8-NP #6] fill #1F242C(101:5 기준 — 판별 주석은 TroughBg 정의 참조).
            // [144차 P8-NP #10 기록] 110:14 hp-bar-track은 98.4×6 r1.2 vs 101:5 컨테이너 78×9.6 — 코드 바 경로는
            // 병사/영주/NPC/몬스터 공유 단일 트랙이라 [80차] 폭 통일 계약(PlateW) 유지, 98.4×6 별도 적용 안 함.
            // [144차 P8-NP #5] 컨테이너 스트로크 #4F5964 1.2 (구 베벨 하이라이트/음각 대체)
            slot.trough = new VisualElement();
            slot.trough.style.position = Position.Absolute;
            // [271차] 트랙 인셋 1.2(원장 101:5 gauge-container inset — 구 1 [144차 P8-NP #5] 대체)
            slot.trough.style.left = BarInset; slot.trough.style.right = BarInset;
            slot.trough.style.top = BarInset;  slot.trough.style.bottom = BarInset;
            slot.trough.style.overflow = Overflow.Hidden;
            slot.trough.style.backgroundColor = new StyleColor(TroughBg);
            slot.trough.style.borderTopWidth = 1.2f;  slot.trough.style.borderBottomWidth = 1.2f;
            slot.trough.style.borderLeftWidth = 1.2f; slot.trough.style.borderRightWidth = 1.2f;
            slot.trough.style.borderTopColor = new StyleColor(GaugeStroke);
            slot.trough.style.borderBottomColor = new StyleColor(GaugeStroke);
            slot.trough.style.borderLeftColor = new StyleColor(GaugeStroke);
            slot.trough.style.borderRightColor = new StyleColor(GaugeStroke);
            // [271차] 트랙 r=내부높이/2(원장 101:5 — 구 r2 [144차 P8-NP #3] 대체)
            slot.trough.style.borderTopLeftRadius = BarTrackR; slot.trough.style.borderTopRightRadius = BarTrackR;
            slot.trough.style.borderBottomLeftRadius = BarTrackR; slot.trough.style.borderBottomRightRadius = BarTrackR;
            slot.trough.pickingMode = PickingMode.Ignore;
            slot.barWrap.Add(slot.trough);

            // [고스트 체력바 78차] 뒷줄(타격 흔적) — 채움보다 먼저 추가(아래 깔림), 오른쪽 갭으로 가시
            slot.trailFill = new VisualElement();
            slot.trailFill.style.position = Position.Absolute;
            slot.trailFill.style.left = 0f; slot.trailFill.style.top = 0f; slot.trailFill.style.bottom = 0f;
            slot.trailFill.style.width = new Length(0f, LengthUnit.Percent);
            slot.trailFill.style.backgroundColor = new StyleColor(GhostTrailColor);
            slot.trailFill.pickingMode = PickingMode.Ignore;
            slot.trough.Add(slot.trailFill);

            // [271차] 채움 — #FF0000 단일(원장 101:5 health-fill-layer), r=자기높이/2 pill
            slot.fill = new VisualElement();
            slot.fill.style.position = Position.Absolute;
            slot.fill.style.left = 0f; slot.fill.style.top = 0f; slot.fill.style.bottom = 0f;
            slot.fill.style.width = new Length(0f, LengthUnit.Percent);
            slot.fill.style.backgroundColor = new StyleColor(BarFillRed);
            slot.fill.style.borderTopLeftRadius = BarFillR; slot.fill.style.borderTopRightRadius = BarFillR;
            slot.fill.style.borderBottomLeftRadius = BarFillR; slot.fill.style.borderBottomRightRadius = BarFillR;
            slot.fill.pickingMode = PickingMode.Ignore;
            slot.trough.Add(slot.fill);

            // 우측 남은 HP 비율 텍스트
            slot.ratioLabel = new Label("100%");
            slot.ratioLabel.style.position = Position.Absolute;
            slot.ratioLabel.style.right = 2f;
            slot.ratioLabel.style.top = 0f; slot.ratioLabel.style.bottom = 0f;
            slot.ratioLabel.style.fontSize = 9.6f;
            slot.ratioLabel.style.unityTextAlign = TextAnchor.MiddleRight;
            slot.ratioLabel.style.color = new StyleColor(Color.white);
            slot.ratioLabel.pickingMode = PickingMode.Ignore;
            slot.trough.Add(slot.ratioLabel);

            // ═══ [272차] 원장 371:2 몬스터 명판 — [273차 B1] 병사 승계 / [273차 B2] 동적 폭 ═══
            // 외곽 필 25.6 r6 #161B22@0.90 + stroke #4F5964@0.70 0.8px — 배지 좌측/이름 우측,
            // UTK 여백 근사(좌 4/우 6, 수직 중앙 정렬). 폭은 HUG + min 91.6/max 160 가드(긴 이름 확장).
            // 몬스터·병사 공용(BindGuard/BindMonster에서 표시) — 영주/NPC/결투선수는 Bind*에서 비표시.
            slot.monsterPlate = new VisualElement();
            slot.monsterPlate.name = "MonsterPlate";
            slot.monsterPlate.style.flexDirection = FlexDirection.Row;
            slot.monsterPlate.style.alignItems = Align.Center;
            // [273차 B2] 고정폭 91.6 철수 → HUG(auto) + minWidth 91.6(원장 기본값) + maxWidth 160 가드.
            //   루트 alignItems=Center라 plate 확장 시 HP바(barWrap PlateW)와 함께 중앙 정렬 유지.
            slot.monsterPlate.style.minWidth = MonsterPlateW;
            slot.monsterPlate.style.maxWidth = MonsterPlateMaxW;
            slot.monsterPlate.style.height = MonsterPlateH;
            slot.monsterPlate.style.backgroundColor = new StyleColor(MonsterPlateFill);
            slot.monsterPlate.style.borderTopWidth = 0.8f; slot.monsterPlate.style.borderBottomWidth = 0.8f;
            slot.monsterPlate.style.borderLeftWidth = 0.8f; slot.monsterPlate.style.borderRightWidth = 0.8f;
            slot.monsterPlate.style.borderTopColor = new StyleColor(MonsterPlateStroke);
            slot.monsterPlate.style.borderBottomColor = new StyleColor(MonsterPlateStroke);
            slot.monsterPlate.style.borderLeftColor = new StyleColor(MonsterPlateStroke);
            slot.monsterPlate.style.borderRightColor = new StyleColor(MonsterPlateStroke);
            slot.monsterPlate.style.borderTopLeftRadius = MonsterPlateR; slot.monsterPlate.style.borderTopRightRadius = MonsterPlateR;
            slot.monsterPlate.style.borderBottomLeftRadius = MonsterPlateR; slot.monsterPlate.style.borderBottomRightRadius = MonsterPlateR;
            slot.monsterPlate.style.paddingLeft = 4f;    // [272차] 좌 여백 4(원장 근사)
            slot.monsterPlate.style.paddingRight = 6f;   // [272차] 우 여백 6(원장 근사)
            slot.monsterPlate.style.overflow = Overflow.Hidden;   // 이름 클립 — pill 경계 밖 텍스트 유출 방지
            slot.monsterPlate.pickingMode = PickingMode.Ignore;
            slot.monsterPlate.style.display = DisplayStyle.None;  // 기본 비표시 — BindMonster에서 Flex 전환

            // Lv배지 34×18 r3 — fill #58A6FF@0.15, 텍스트 'Lv.N' 10px bold #8CC2FF(배지 텍스트 이원화)
            slot.monsterLvBadge = new Label();
            slot.monsterLvBadge.name = "MonsterLvBadge";
            // [273차 B2] Lv배지 고정폭 34 철수 → 텍스트 HUG + minWidth 34(원장 기본값) — 'Lv.10' 자릿수 증가 수용.
            slot.monsterLvBadge.style.minWidth = MonsterLvBadgeW;
            slot.monsterLvBadge.style.height = MonsterLvBadgeH;
            slot.monsterLvBadge.style.flexShrink = 0f;
            slot.monsterLvBadge.style.fontSize = 10f;
            slot.monsterLvBadge.style.unityFontStyleAndWeight = UnityEngine.FontStyle.Bold;
            slot.monsterLvBadge.style.unityTextAlign = TextAnchor.MiddleCenter;
            slot.monsterLvBadge.style.color = new StyleColor(MonsterLvText);
            slot.monsterLvBadge.style.backgroundColor = new StyleColor(MonsterLvBadgeFill);
            slot.monsterLvBadge.style.borderTopLeftRadius = MonsterLvBadgeR; slot.monsterLvBadge.style.borderTopRightRadius = MonsterLvBadgeR;
            slot.monsterLvBadge.style.borderBottomLeftRadius = MonsterLvBadgeR; slot.monsterLvBadge.style.borderBottomRightRadius = MonsterLvBadgeR;
            slot.monsterLvBadge.pickingMode = PickingMode.Ignore;
            slot.monsterPlate.Add(slot.monsterLvBadge);

            // 이름 12px bold #F0F6FC — 배지 우측(구 티어색 로직 폐지, 단일색)
            slot.monsterNameLabel = new Label();
            slot.monsterNameLabel.name = "MonsterName";
            slot.monsterNameLabel.style.flexGrow = 1f;
            slot.monsterNameLabel.style.fontSize = 12f;
            slot.monsterNameLabel.style.unityFontStyleAndWeight = UnityEngine.FontStyle.Bold;
            slot.monsterNameLabel.style.unityTextAlign = TextAnchor.MiddleLeft;
            slot.monsterNameLabel.style.color = new StyleColor(MonsterNameText);
            slot.monsterNameLabel.style.marginLeft = 4f;   // [272차] 배지-이름 간격 근사(원장 미기재 — 4 근사)
            slot.monsterNameLabel.style.whiteSpace = WhiteSpace.NoWrap;
            slot.monsterNameLabel.pickingMode = PickingMode.Ignore;
            slot.monsterPlate.Add(slot.monsterNameLabel);

            // 행 순서 — barWrap(마지막 자식) 앞에 삽입: [이름행, Lv라벨, 몬스터 명판, HP바]
            slot.root.Insert(slot.root.childCount - 1, slot.monsterPlate);

            UTKWindowBase.ApplyUIToolkitFont(slot.root);
        }


    }
}