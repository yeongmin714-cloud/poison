using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.Core;      // PlayerInventory
using ProjectName.Systems;   // GuardPlaceholder, SoldierInteractBridge
using ProjectName.UI;        // ItemIconDatabase

namespace ProjectName.UI.Toolkit
{
    /// <summary>
    /// P13 — 병사 통합 상호작용 창 (UI Toolkit).
    /// 원본: GuardPlaceholder.OnGUI 상호작용 패널 + DrawItemSelectionPopup (IMGUI) — 철거 후 이관.
    ///
    /// [진입점]
    ///  F키 → Systems(PlayerMovement) → SoldierInteractBridge.RaiseInteract(guard)
    ///       → 본 창 Open (Systems→UI 순환참조 회피 이벤트 경유 — SoldierInteractBridge 동일 패턴).
    ///  "📋 정보보기" 버튼 → SoldierInteractBridge.Raise(guard) → GuardInfoUTK 정보창 (기존 경로 유지).
    ///
    /// [R2-원형] 상호작용창 원형 디스크 재구성 — Figma 315:138 (251차)
    ///  단일 소스: docs/figma_gap_251/creation-log.md §315:138 "병사 상호작용 (원형)" 320×320
    ///  (구 314:32 사각 360×400 폐지 — 사용자 지시 "네모 박스 없는 원형"). 진실치:
    ///   본체 = 원형 디스크 fill UTKTheme.GlassPanelFill(#161B22@0.702 공용 상수) r160(사각프레임=원)
    ///   스트로크 GlassPanelStroke(#30363D@0.5) 1.2 · CenterChip 96×96 r48 @(112,112) [315:139] #1C232C 불투명 —
    ///   이름행 14/700 #F0F6FC(전역 y140 [315:146]) + Lv/체력행 12 #8B949E(전역 y160 [315:147]) 중앙 정렬
    ///   (기존 병사행 라벨 승계 — 이름/등급/체력 런타임 실데이터 바인딩, 목업 주입 금지).
    ///   메뉴 6 pill 108×34 r17 육각 링(중심 160,160 반경 105, 60° 간격 top 시작 시계방향): 상태보기(top)[315:140]
    ///   Primary #58A6FF/텍스트 #0B0E14 @(106,38) · 대화하기 @(196.9,90.5) [315:141] · 물약주기 @(196.9,195.5)
    ///   [315:142] · 음식주기 @(106,248) [315:143] · 장비주기 @(15.1,195.5) [315:144] · 정보보기 @(15.1,90.5)
    ///   [315:145] — 나머지 5개 Secondary #1C232C/텍스트 #F0F6FC, 라벨 12.6/700 중앙 정렬
    ///   (구 이모지 접두 폐지 — 진실치 라벨은 텍스트만).
    ///  Δ 기록(315:138): 타이틀/부제/구분선 [314:33~35]·FooterHint [314:49] 원형 프레임 미표기 → 폐지.
    ///   코너 데칼 폐지(원형 디스크에 L자 부자연). 상태행(명세 외 런타임)은 칩 내 3째줄(11px 액센트) 승계 —
    ///   원 내부 공간 부족 근사. 아이템 섹션(런타임)은 디스크 중앙 오버레이 @(52,52) 216×216 r14(내접근사)
    ///   로 전환 — 제목/리스트/빈상태/취소 구조 유지, 기능(선택→지급) 불변.
    ///  닫기 경로(실측): ESC 스택(UTKWindowManager)+자동닫기 폴링(사망/거리) 기존 유지 · 외부 클릭 닫기 경로 없음 ·
    ///   구 ✕은 251차 Frameless 전환 시 이미 폐지 → 마우스 닫기 수단 부재 → 중앙칩 하단 V5 원형 닫기버튼
    ///   (UTKCloseButton 32×32 r16 fill #161B22@0.8 — 288:7 진실치) @(144,212) 신설.
    ///  등배수 디자인공간: 창 박스=320×320×k(k=min(rootW/1920,rootH/1080)), 내부 raw px +
    ///   FigmaCanvasLayout.ApplyDesignSpace 단일 경로(scale=k + transformOrigin(0,0)) — X/Y 독립 스케일 절대 금지.
    ///   배치 = 병사 옆 앵커(머리 투영점 우측 — 디스크 반경 160+40 오프셋 [252차]), 투영 불가(카메라 뒤/화면 밖
    ///   ±200px) 시 창 임시 숨김·복귀 시 재표시, GeometryChanged + Show 즉시 16/120/400ms 재적용
    ///   ([270차 G] 200ms 폴링 틱 재배치 폐기 — 개방 시 확정 좌표 고정, 틱은 투영 유효성만 갱신)
    ///   (EscMenuUTK.ApplyEscapeFit/QuestChoiceUTK.ApplyWindowFit 선례) — 계약 유지(창 상수만 320×320).
    ///
    /// [메뉴] [P30-B] 2분기(RebuildMenuForGuard) — 육각 링 6슬롯(아군): 상태보기 / 대화하기 /
    ///        물약주기 / 음식주기 / 장비주기 / 정보보기.
    ///        적병사(!IsAlly)는 동일 링 토큰에 버튼 구성만 분기(별도 프레임 불요):
    ///        상태보기(top) / 말걸기(우상 — 대화하기 동일 슬롯·BeginTalk 동일 콜백) / 포섭하기(좌상 — 말걸기 좌우 대칭) /
    ///        뇌물주기(하단 대칭축) / 정보보기(좌하) — 우하 슬롯 공백(5버튼 대칭 배치, 기존 1칸 공백 승계).
    ///  - 말걸기/포섭: GuardPlaceholder public 래퍼(BeginTalk/BeginRecruit) → 기존 OnTalk/OnRecruit 로직 재사용.
    ///  - 음식/약/장비: 아이템 선택 팝업을 UTK 스크롤 리스트로 재구현 (IMGUI DrawItemSelectionPopup 대체).
    ///    GuardPlaceholder.BeginFoodSelection/BeginDrugSelection/BeginEquipmentSelection → GetInventoryItemsByMode()
    ///    필터 재사용 → GiveFood/GiveDrug/EquipAllyItem 지급(기존 경로, 데이터/규칙 불변).
    ///
    /// [자동 닫기] 200ms 자체 폴링(UTKWindowManager.Updater 미사용 — schedule.Execute):
    ///  대상 null / 사망 / 비활성 / 플레이어 거리 > 4.5m 시 Close + 선택 모드 해제.
    ///
    /// [규약] foreach만(읽기 전용) / public 멤버(CS0050) / UnityEngine.Debug /
    ///        IStyle 4면 개별 속성 / IMGUI(GUI.xxx) 금지 / USS gradient·url 절대경로 금지.
    /// </summary>
    public class SoldierInteractUTK : UTKWindowBase
    {
        // ===== 싱글턴 / 팩토리 =====
        private static SoldierInteractUTK _instance;
        public static SoldierInteractUTK Instance => _instance;

        public static void Ensure()
        {
            if (_instance == null)
                _instance = new SoldierInteractUTK();
        }

        /// <summary>병사 상호작용 창 열기 — 정적 진입점 (F키 브리지 구독 경유).</summary>
        public static void Open(GuardPlaceholder guard)
        {
            if (guard == null || !guard.IsAlive) return;
            Ensure();
            _instance.OpenForGuard(guard);
        }

        /// <summary>
        /// [72차] 상호작용 패널 경유 개방 — 창을 연 뒤 지정 아이템 모드(음식/약) 선택 섹션을 곧바로 표시.
        /// InteractionPanelUTK 물약주기/음식주기 위임 경로(패널은 창을 여는 다리).
        /// </summary>
        public static void OpenWithItemMode(GuardPlaceholder guard, ItemMode mode)
        {
            if (guard == null || !guard.IsAlive) return;
            Ensure();
            _instance.OpenForGuard(guard);
            _instance.ShowItemSection(mode);   // OpenForGuard→Show 내 ShowMenu() 이후 즉시 전환
        }

        /// <summary>
        /// [P13 배선] F키 병사 상호작용 — Systems(PlayerMovement) 이벤트 → UTK 상호작용 창.
        /// GuardInfoUTK.BootstrapBridge와 동일 AfterSceneLoad 패턴.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapBridge()
        {
            SoldierInteractBridge.OnInteractRequested += guard => Open(guard);
            SoldierInteractBridge.OnWarehouseGateRejected += ShowWarehouseBadgeIfOpen;   // [263차 C] 저장고 게이트 거부 → 개방 중 뱃지 표시
        }

        /// <summary>[263차 C] 저장고 게이트 거부 뱃지 — 정적 진입. 개방 중일 때만 표시
        ///  ("대화 판넬이 열려 있으면 그 위에 표시" 조건 — 닫힌 창/인스턴스 부재 시 무시).</summary>
        private static void ShowWarehouseBadgeIfOpen()
        {
            if (_instance == null || !_instance.IsOpen) return;
            _instance.ShowWarehouseBadge();
        }

        // ===== 설정 =====
        private const float WinW = 320f;                  // 315:138 원형 디스크 프레임 320×320
        private const float WinH = 320f;
        private const float MaxInteractDistance = 4.5f;   // IMGUI 시절 _interactRange(3m)×1.5 — 동일 임계 유지
        private const long PollMs = 200L;                 // 유효성/거리/상태메시지 폴링 주기

        // ── [252차] 병사 옆 앵커 상수 — 피그마 px(등배수 k 스케일로 화면 px 환산) ──
        private const float AnchorRadiusPx = 160f;   // 315:138 원형 디스크 반경(320×320의 절반)
        private const float AnchorGapPx = 40f;       // 투영점 → 창 중심 추가 오프셋(디스크 밖 여백)
        private const float AnchorMarginPx = 200f;   // 화면 밖 ±200px 마진 — 이 밖이면 투영 불가(창 숨김)

        // ── [315:139] CenterChip 96×96 r48 @(112,112) — 중앙 대상 정보칩 ──
        private const float CenterChipX = 112f;
        private const float CenterChipY = 112f;
        private const float CenterChipSize = 96f;
        private const float CenterChipRadius = 48f;
        private const float ChipNameY = 28f;      // 이름행 전역 y140 [315:146] — 칩 로컬
        private const float ChipSubY = 48f;       // Lv/체력행 전역 y160 [315:147] — 칩 로컬
        private const float ChipStatusY = 68f;    // Δ 명세 외 런타임 상태행 — 칩 내 3째줄(원 내부 공간 부족 근사)
        private const float ChipLabelW = 96f;     // 칩 전체폭 + 중앙 정렬 — x 진실치(127/146)는 목업 근사 재현
        private const float CloseBtnX = 144f;     // V5 원형 닫기버튼 32×32 @(144,212) — 칩 하단 중앙 4px 간격
        private const float CloseBtnY = 212f;     // (칩 하단 y208 ~ 음식주기 pill top y248 사이 밴드)

        // ── [315:140~145] 메뉴 pill 108×34 r17 — 육각 링 ──
        private const float RingPillW = 108f;
        private const float RingPillH = 34f;
        private const float RingPillRadius = 17f;
        private const float RingLabelSize = 12.6f;          // 라벨 12.6/700 중앙 정렬
        // 육각 링 슬롯 — 중심(160,160) 반경 105, 60° 간격, top 시작 시계방향(pill 좌상단 기준 진실치):
        //  top(106,38)·우상(196.9,90.5)·우하(196.9,195.5)·하단(106,248)·좌하(15.1,195.5)·좌상(15.1,90.5).
        private static readonly Vector2[] RingSlots =
        {
            new Vector2(106f, 38f),       // 0 top — 상태보기(공통) [315:140]
            new Vector2(196.9f, 90.5f),   // 1 우상 — 대화하기 / 적: 말걸기 [315:141]
            new Vector2(196.9f, 195.5f),  // 2 우하 — 물약주기 / 적: 공백 [315:142]
            new Vector2(106f, 248f),      // 3 하단 — 음식주기 / 적: 뇌물주기 [315:143]
            new Vector2(15.1f, 195.5f),   // 4 좌하 — 장비주기 / 적: 정보보기 [315:144]
            new Vector2(15.1f, 90.5f),    // 5 좌상 — 정보보기 / 적: 포섭하기 [315:145]
        };

        private const float ItemOverlayX = 52f;   // 아이템 섹션 — 디스크 중앙 오버레이 216×216 r14(내접 226 근사 Δ)
        private const float ItemOverlayY = 52f;
        private const float ItemOverlaySize = 216f;

        // ===== 색 — 315:138 진실치(임의색 금지 · 본체 글래스는 UTKTheme 공용 상수 참조) =====
        private static readonly Color TextMain = Hex(0xF0F6FC);                  // 주 텍스트/버튼 라벨
        private static readonly Color TextSub = Hex(0x8B949E);                   // 보조 텍스트/푸터
        private static readonly Color Accent = Hex(0x58A6FF);                    // 상태보기 fill(액센트)
        private static readonly Color ChipBg = Hex(0x1C232C);                    // 버튼 fill(내부칩) — 래퍼런스 토큰
        private static readonly Color DarkText = Hex(0x0B0E14);                  // 액센트 버튼 텍스트 [315:140]
        private static readonly Color InsetBg = Hex(0x0B0E14);                   // 슬롯 인셋 바닥(아이템 섹션 기존 유지)
        private static readonly Color Gold = Hex(0xE3B341);                      // 아이템 섹션 제목(기존 스타일 유지)
        private static readonly Color Danger = Hex(0xF85149);                    // 위험(아이템 섹션 보조 — 기존 유지)
        private static readonly Color AccentHover = new Color32(0x79, 0xC0, 0xFF, 0xFF);   // Primary hover(기존 유지)
        private static readonly Color DangerHover = new Color32(0xDA, 0x36, 0x33, 0xFF);   // Danger hover(기존 유지)
        private static readonly Color ChipHover = Hex(0x30363D);                 // Secondary hover(구 Stroke 계열 유지)
        private static readonly Color StatusOrange = Hex(0xFF9E2C);              // [263차 C] 경고 토큰 — 병사관리 창 경고색 동일값(기존 토큰)

        static Color Hex(int rgb) => new Color32((byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF), 0xFF);

        /// <summary>아이템 섹션 버튼 인라인(이 창 한정 — 런타임 상태 섹션, 기존 스타일 유지 범위에서 토큰 정합):
        ///  기본 fill=내부칩 #1C232C · Primary=액센트 #58A6FF/텍스트 #0B0E14(315:140). IStyle 쇼트핸드 없음 → 4면 개별 대입.</summary>
        private static void StyleButton(Button btn, UTKButton.Variant variant)
        {
            if (btn == null) return;
            Color baseBg, hoverBg, textColor;
            switch (variant)
            {
                case UTKButton.Variant.Primary:
                    baseBg = Accent; hoverBg = AccentHover; textColor = DarkText; break;
                case UTKButton.Variant.Danger:
                    baseBg = Danger; hoverBg = DangerHover; textColor = DarkText; break;
                default:
                    baseBg = ChipBg; hoverBg = ChipHover; textColor = TextMain; break;
            }

            btn.style.backgroundImage = new StyleBackground(StyleKeyword.None);
            btn.style.backgroundColor = baseBg;
            btn.style.color = textColor;
            btn.style.borderTopWidth = btn.style.borderBottomWidth = btn.style.borderLeftWidth = btn.style.borderRightWidth = 1f;
            btn.style.borderTopColor = btn.style.borderBottomColor = btn.style.borderLeftColor = btn.style.borderRightColor = new StyleColor(baseBg);
            btn.style.borderTopLeftRadius = 6f;
            btn.style.borderTopRightRadius = 6f;
            btn.style.borderBottomLeftRadius = 6f;
            btn.style.borderBottomRightRadius = 6f;

            btn.RegisterCallback<PointerEnterEvent>(_ => btn.style.backgroundColor = hoverBg);
            btn.RegisterCallback<PointerLeaveEvent>(_ => btn.style.backgroundColor = baseBg);
        }

        /// <summary>다크 슬롯 베이스 — 공용 UTKSlot 인스턴스 한정 인라인(클래스 미수정): 인셋 바닥 #0B0E14(기존 스타일 유지).</summary>
        private static void ApplyDarkSlotBase(UTKSlot slot)
        {
            if (slot == null) return;
            slot.style.backgroundImage = new StyleBackground(StyleKeyword.None);   // 우드 베이크 이미지 제거
            slot.style.backgroundColor = InsetBg;                                  // 인셋 다크 바닥 #0B0E14
            slot.style.borderTopWidth = slot.style.borderBottomWidth = slot.style.borderLeftWidth = slot.style.borderRightWidth = 1f;
            slot.style.borderTopLeftRadius = 6f;
            slot.style.borderTopRightRadius = 6f;
            slot.style.borderBottomLeftRadius = 6f;
            slot.style.borderBottomRightRadius = 6f;   // 서브 반경 r6
        }

        /// <summary>GitHub-dark 레어도 팔레트 — epic 퍼플 #A371F7, 희귀/전설/유니크 금색 #E3B341(인벤 패턴 동일).</summary>
        private static Color? RankColor(int rarityIndex)
        {
            switch (rarityIndex)
            {
                case 0: return TextSub;                                      // common — 보조그레이
                case 1:
                case 2: return Accent;                                       // uncommon/rare — 액센트
                case 3: return new Color32(0xA3, 0x71, 0xF7, 0xFF);           // epic — 퍼플
                case 4:
                case 5: return Gold;                                         // legendary/unique — 금색
                default: return null;                                         // 범위 밖 — 스트로크 유지
            }
        }

        /// <summary>슬롯 테두리에 레어도 색 인라인 적용(utk-rank--* USS 대체 — 이 창 한정).</summary>
        private static void ApplySlotRankBorder(UTKSlot slot, int rarityIndex)
        {
            if (slot == null) return;
            var rank = RankColor(rarityIndex);
            var c = rank ?? UTKTheme.GlassPanelStroke;   // 랭크 미지정 폴백 — 본체 스트로크 동일 계열(구 Stroke 승계)
            slot.style.borderTopColor = slot.style.borderBottomColor = slot.style.borderLeftColor = slot.style.borderRightColor = new StyleColor(c);
        }

        public enum ItemMode { None, Food, Drug, Equipment }   // [202차] Equipment = 장비 착용(아군 전용 — EquipAllyItem P30-C 활성화)
        private ItemMode _itemMode = ItemMode.None;

        // ===== 상태 =====
        private GuardPlaceholder _guard;
        private GameObject _playerCache;
        private IVisualElementScheduledItem _pollTask;
        private Vector3 _anchorWorldPos;   // [252차] 개방 시 저장한 병사 앵커 월드좌표 — [270차 G] 실시간 재투영 폐기로 개방 시점 전용(zero 폴백 판독만 잔존, 폐기 아님)
        private bool _anchorSuppressed;    // [252차] 투영 불가로 창 임시 숨김 중(닫힘 아님 — 복귀 시 재표시)
        private VisualElement _warehouseBadge;                          // [263차 C] 상단 앵커 뱃지("저장고가 필요합니다") — 기본 숨김
        private IVisualElementScheduledItem _warehouseBadgeHideTask;    // [263차 C] 뱃지 자동 소멸 태스크(2.5s — 토스트 동일 시간)

        // ===== UI 참조 =====
        private Label _headerLabel;     // [315:146] 칩 이름행 — GuardName 실데이터 바인딩(기존 병사행 승계)
        private Label _chipSubLabel;    // [315:147] 칩 Lv/체력행 — Level/HP·MaxHP 실데이터 바인딩
        private Label _statusLabel;     // Δ 명세 외 런타임 상태행(칩 내 3째줄) — StatusMessage/버프 잔여(기능 승계)
        private VisualElement _menuSection;
        private VisualElement _itemSection;
        private Label _itemTitleLabel;
        private ScrollView _itemList;
        private Label _itemEmptyLabel;
        private readonly VisualElement _designSpace;   // raw 320×320 + scale=k(ApplyDesignSpace 단일 경로)

        private SoldierInteractUTK() : base("병사 상호작용", new Vector2(WinW, WinH), UTKWindowChrome.Frameless)
        {
            // 창 박스 = 315:138 원형 디스크 — fill GlassPanelFill(#161B22@0.702 UTKTheme 공용 상수) r160(원)
            //   스트로크 GlassPanelStroke 1.2. 크기/위치는 ApplyWindowFit가 Figma rect×k로 재기입한다(수동 스케일 경로 없음).
            style.backgroundColor = new StyleColor(UTKTheme.GlassPanelFill);
            UTKTheme.ApplyElementBorder(this, UTKTheme.GlassPanelStroke, 1.2f);
            UTKTheme.ApplyRadius(this, 160f);   // 320×320 r160 = 원형 디스크(4면 동일 반경)
            DisableWindowShadow();   // [112차 F-A] Figma 프레임 drop shadow 없음 — rim 음각 off(QuestChoiceUTK 선례)

            // Frameless — 원형 디스크는 타이틀바 없음(251차 승계). Δ 코너 데칼 폐지 — 원형에 L자 부자연.
            //   닫기 = ESC 스택(UTKWindowManager) + 자동닫기 폴링 + 중앙칩 하단 V5 원형 닫기버튼(마우스 수단).
            _content.style.display = DisplayStyle.None;

            // designSpace — 315:138 본체 raw 320×320 + scale=k + transformOrigin(0,0)
            //   (FigmaCanvasLayout.ApplyDesignSpace 단일 경로 — X/Y 독립 스케일 없음).
            _designSpace = new VisualElement { name = "SoldierInteractView" };
            _designSpace.style.position = Position.Absolute;
            _designSpace.style.left = 0f;
            _designSpace.style.top = 0f;
            _designSpace.style.width = WinW;
            _designSpace.style.height = WinH;
            Add(_designSpace);

            BuildCenterChip();
            BuildMenu();
            BuildItemSection();
            BuildWarehouseBadge();   // [263차 C] 상단 앵커 뱃지 — 마지막 Add(z-top, 대화 판넬 위 표시)

            RegisterCallback<GeometryChangedEvent>(OnWindowGeometryChanged);   // 루트 리사이즈 재적용

            ApplyUIToolkitFont(this);

            style.display = DisplayStyle.None;
        }

        // =====================================================================
        //  Figma 315:138 요소 빌드 (designSpace 내부 raw px 절대 배치)
        // =====================================================================

        /// <summary>[315:139] CenterChip 96×96 r48 @(112,112) #1C232C 불투명 — 중앙 대상 정보칩.
        ///  이름행 14/700 #F0F6FC + Lv/체력행 12 #8B949E(기존 병사행 라벨 승계 — RefreshHeader 실데이터 바인딩,
        ///  목업 주입 금지) 중앙 정렬. Δ 상태행(명세 외 런타임)은 칩 내 3째줄 11px 액센트 승계(원 내부 공간 부족).
        ///  Δ V5 원형 닫기버튼(288:7 진실치) @(144,212) — 칩 하단 중앙 4px 간격(음식주기 pill top y248 위 밴드).</summary>
        private void BuildCenterChip()
        {
            var chip = new VisualElement();
            chip.name = "CenterChip";
            chip.style.position = Position.Absolute;
            chip.style.left = CenterChipX;
            chip.style.top = CenterChipY;
            chip.style.width = CenterChipSize;
            chip.style.height = CenterChipSize;
            chip.style.backgroundColor = new StyleColor(ChipBg);   // #1C232C 불투명 — 315:139
            UTKTheme.ApplyRadius(chip, CenterChipRadius);          // r48
            _designSpace.Add(chip);

            // 이름행 14/700 #F0F6FC — 전역 y140 [315:146] → 칩 로컬 28. 칩 전체폭 + 중앙 정렬(Δ x 근사 재현).
            _headerLabel = new Label("");
            _headerLabel.name = "GuardName";
            _headerLabel.style.position = Position.Absolute;
            _headerLabel.style.left = 0f;
            _headerLabel.style.top = ChipNameY;
            _headerLabel.style.width = ChipLabelW;
            _headerLabel.style.fontSize = 14f;
            _headerLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _headerLabel.style.color = new StyleColor(TextMain);
            _headerLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _headerLabel.style.whiteSpace = WhiteSpace.Normal;
            chip.Add(_headerLabel);

            // Lv/체력행 12 #8B949E — 전역 y160 [315:147] → 칩 로컬 48(런타임 실데이터 — RefreshHeader).
            _chipSubLabel = new Label("");
            _chipSubLabel.name = "GuardLevel";
            _chipSubLabel.style.position = Position.Absolute;
            _chipSubLabel.style.left = 0f;
            _chipSubLabel.style.top = ChipSubY;
            _chipSubLabel.style.width = ChipLabelW;
            _chipSubLabel.style.fontSize = 12f;
            _chipSubLabel.style.color = new StyleColor(TextSub);
            _chipSubLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _chipSubLabel.style.whiteSpace = WhiteSpace.Normal;
            chip.Add(_chipSubLabel);

            // Δ 명세 외 런타임 상태행 — StatusMessage/아군 버프 잔여(말걸기/지급/포섭 응답) 기능 승계.
            //   원 내부 공간 부족 → 칩 내 3째줄(11px 액센트, 중앙 정렬 — 2줄 wrap 근사 Δ).
            _statusLabel = new Label("");
            _statusLabel.name = "GuardStatus";
            _statusLabel.style.position = Position.Absolute;
            _statusLabel.style.left = 0f;
            _statusLabel.style.top = ChipStatusY;
            _statusLabel.style.width = ChipLabelW;
            _statusLabel.style.fontSize = 11f;
            _statusLabel.style.color = new StyleColor(Accent);
            _statusLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _statusLabel.style.whiteSpace = WhiteSpace.Normal;
            chip.Add(_statusLabel);

            // V5 원형 닫기버튼 32×32 r16 @(144,212) — [144차 P0 V5] Figma 288:7 진실치(fill #161B22@0.8 원형).
            //   실측: 구 ✕은 251차 Frameless 전환 시 이미 폐지 + 외부 클릭 닫기 없음 → 마우스 닫기 수단 신설.
            var closeBtn = UTKCloseButton.CreateCloseButton(() => Close(), 32f);
            closeBtn.name = "CloseButton";
            closeBtn.style.position = Position.Absolute;
            closeBtn.style.left = CloseBtnX;
            closeBtn.style.top = CloseBtnY;
            _designSpace.Add(closeBtn);
        }

        private void BuildMenu()
        {
            // [315:138] 육각 링 메뉴 — 디스크 전체 컨테이너(0,0) 320×320, pill 108×34 r17은 RingSlots
            //   진실치 좌상단 절대 배치(중심 160,160 반경 105 60° 간격 top 시작 시계방향).
            //   버튼은 RebuildMenuForGuard()가 _guard.IsAlly에 따라 채운다(생성 시점엔 _guard null).
            _menuSection = new VisualElement();
            _menuSection.name = "MenuSection";
            _menuSection.style.position = Position.Absolute;
            _menuSection.style.left = 0f;
            _menuSection.style.top = 0f;
            _menuSection.style.width = WinW;
            _menuSection.style.height = WinH;
            _designSpace.Add(_menuSection);
        }

        /// <summary>
        /// [P30-B] 메뉴 재구성 — _guard.IsAlly에 따라 _menuSection을 다시 채운다 (멱등).
        /// [315:138] 육각 링 6 pill(아군 = 프레임 그대로): 상태보기(top)[315:140 Primary]/대화하기[315:141]/
        ///  물약주기[315:142]/음식주기[315:143]/장비주기[315:144]/정보보기[315:145].
        ///  적병사(!IsAlly)는 동일 링 토큰에 버튼 구성만 분기(별도 프레임 불요):
        ///  상태보기(top)/말걸기(우상 — BeginTalk 동일 콜백)/포섭하기(좌상 — 말걸기 좌우 대칭)/
        ///  뇌물주기(하단 대칭축 — 뇌물 단가 표시)/정보보기(좌하) — 우하 슬롯 공백(5버튼 대칭 배치).
        ///  상태보기·정보보기 → SoldierInteractBridge.Raise(GuardInfoUTK) — 기존 배선 무손상
        ///  (상태보기=정보창 관례: InteractionPanelUTK 63차 81:x 상태보기★ 동일).
        ///  닫기는 ESC 스택(UTKWindowManager)+자동닫기 폴링+중앙칩 하단 V5 원형 닫기버튼.
        /// </summary>
        private void RebuildMenuForGuard()
        {
            if (_menuSection == null) return;
            _menuSection.Clear();

            // 1) 상태보기(Primary 액센트 #58A6FF/텍스트 #0B0E14) — 공통, top 슬롯
            AddRingButton("Btn-Status", "상태보기", OnInfoClicked, UTKButton.Variant.Primary, 0);   // 315:140

            if (_guard != null && _guard.IsAlly)
            {
                // 아군병사 — 명세 육각 링 그대로 6버튼
                AddRingButton("Btn-Talk", "대화하기", OnTalkClicked, UTKButton.Variant.Secondary, 1);                              // 315:141
                AddRingButton("Btn-Potion", "물약주기", () => ShowItemSection(ItemMode.Drug), UTKButton.Variant.Secondary, 2);      // 315:142
                // [202차] 장비주기 — 소속 병사(IsAlly)에 플레이어 인벤 장비 착용(EquipAllyItem 경로 활성화)
                AddRingButton("Btn-Equipment", "장비주기", () => ShowItemSection(ItemMode.Equipment), UTKButton.Variant.Secondary, 4); // 315:144
                AddRingButton("Btn-Food", "음식주기", () => ShowItemSection(ItemMode.Food), UTKButton.Variant.Secondary, 3);        // 315:143
                AddRingButton("Btn-Info", "정보보기", OnInfoClicked, UTKButton.Variant.Secondary, 5);                              // 315:145 — 상태보기와 동일 브리지(Δ)
            }
            else
            {
                // 적병사 — 구성만 분기(동일 링 토큰), 뇌물 단가 표시 — 5버튼 대칭 배치(우하 공백)
                AddRingButton("Btn-Talk", "말걸기", OnTalkClicked, UTKButton.Variant.Secondary, 1);
                AddRingButton("Btn-Recruit", "포섭하기", OnRecruitClicked, UTKButton.Variant.Secondary, 5);
                int bribeCost = _guard != null ? GuardLoyaltySystem.GetBribeCost(_guard.Level) : GuardLoyaltySystem.GetBribeCost(1);
                AddRingButton("Btn-Bribe", $"뇌물주기 ({bribeCost}골드)", OnBribeClicked, UTKButton.Variant.Secondary, 3);
                AddRingButton("Btn-Info", "정보보기", OnInfoClicked, UTKButton.Variant.Secondary, 4);
            }
        }

        /// <summary>[315:140~145] 육각 링 pill 버튼 1개 — UTKButton 팩토리 + 진실치 오버라이드.
        ///  slot 0~5 → RingSlots 좌상단 절대 배치(중심 160,160 반경 105 60° 간격 top 시계방향).
        ///  pill 108×34 r17, 라벨 12.6/700 중앙 정렬(구 이모지 접두 폐지 — 진실치 라벨 텍스트만).</summary>
        private void AddRingButton(string nodeName, string label, System.Action onClick, UTKButton.Variant variant, int slot)
        {
            var button = UTKButton.Create(label, onClick, variant);
            button.name = nodeName;
            button.style.position = Position.Absolute;
            button.style.left = RingSlots[slot].x;
            button.style.top = RingSlots[slot].y;
            button.style.width = RingPillW;
            button.style.height = RingPillH;
            StyleButton(button, variant);   // 필색: Primary=#58A6FF/텍스트 #0B0E14, Secondary=#1C232C/텍스트 #F0F6FC
            button.style.fontSize = RingLabelSize;
            button.style.unityFontStyleAndWeight = FontStyle.Bold;
            button.style.unityTextAlign = TextAnchor.MiddleCenter;   // 라벨 중앙 정렬 — 좌우 패딩 0
            button.style.paddingLeft = 0f;
            button.style.paddingRight = 0f;
            UTKTheme.ApplyRadius(button, RingPillRadius);   // r17
            _menuSection.Add(button);
        }

        private void BuildItemSection()
        {
            // 아이템 섹션(런타임 상태) — 315:138 원형 디스크에 구 312×236 사각 섹션 수용 불가 →
            //   디스크 중앙 오버레이(중앙칩 영역 대체) 전환: @(52,52) 216×216 r14(원 내접 226 근사 Δ) #1C232C 불투명
            //   + GlassPanelStroke 1.2(원 위 구분). 표시 시 메뉴 링/칩 위에 뜨며(Add 순서 z-top),
            //   제목/리스트/빈상태/취소 구조·기능(선택→지급)은 기존 유지.
            _itemSection = new VisualElement();
            _itemSection.name = "ItemSection";
            _itemSection.style.position = Position.Absolute;
            _itemSection.style.left = ItemOverlayX;
            _itemSection.style.top = ItemOverlayY;
            _itemSection.style.width = ItemOverlaySize;
            _itemSection.style.height = ItemOverlaySize;
            _itemSection.style.backgroundColor = new StyleColor(ChipBg);
            UTKTheme.ApplyElementBorder(_itemSection, UTKTheme.GlassPanelStroke, 1.2f);
            UTKTheme.ApplyRadius(_itemSection, 14f);
            _itemSection.style.paddingLeft = 10f;
            _itemSection.style.paddingRight = 10f;
            _itemSection.style.paddingTop = 10f;
            _itemSection.style.paddingBottom = 10f;
            _itemSection.style.display = DisplayStyle.None;
            _designSpace.Add(_itemSection);

            _itemTitleLabel = new Label("🥩 음식 선택");
            _itemTitleLabel.name = "ItemTitle";
            _itemTitleLabel.style.fontSize = 16.8f;
            _itemTitleLabel.style.color = new StyleColor(Gold);   // [기존 유지] 섹션 제목 — 골드
            _itemTitleLabel.style.marginTop = 2f;
            _itemSection.Add(_itemTitleLabel);

            // 인벤토리 아이템 스크롤 리스트 (IMGUI BeginScrollView 대체)
            _itemList = new ScrollView(ScrollViewMode.Vertical);
            _itemList.name = "ItemList";
            _itemList.style.flexGrow = 1f;
            _itemList.style.marginTop = 6f;
            _itemList.style.marginRight = 0f;
            _itemSection.Add(_itemList);

            _itemEmptyLabel = new Label("보유한 아이템이 없습니다.");
            _itemEmptyLabel.name = "ItemEmpty";
            _itemEmptyLabel.style.fontSize = 13.2f;
            _itemEmptyLabel.style.color = new StyleColor(TextSub);   // [기존 유지] 보조 텍스트
            _itemEmptyLabel.style.marginTop = 10f;
            _itemSection.Add(_itemEmptyLabel);

            var cancelBtn = UTKButton.Create("🔙 취소", ShowMenu, UTKButton.Variant.Secondary);
            cancelBtn.style.height = 36f;
            cancelBtn.style.marginTop = 6f;
            cancelBtn.style.marginRight = 0f;
            cancelBtn.style.marginBottom = 6f;
            _itemSection.Add(cancelBtn);
        }

        /// <summary>[263차 C] 상단 앵커 뱃지 — "저장고가 필요합니다"(경고색 StatusOrange #FF9E2C 토큰).
        ///  315:138 원형 디스크 상단 중앙 오버레이(y8·폭150 수평 중앙 — .utk-window overflow:hidden으로
        ///  디스크 밖 음수 좌표 클립되므로 _designSpace 내부 배치). 기본 숨김 — 저장고 게이트 거부 브리지
        ///  (SoldierInteractBridge.OnWarehouseGateRejected) 발화 시 개방 중이면 표시, 2.5s 후 자동 소멸(토스트 동일).</summary>
        private void BuildWarehouseBadge()
        {
            _warehouseBadge = new VisualElement();
            _warehouseBadge.name = "WarehouseBadge";
            _warehouseBadge.style.position = Position.Absolute;
            _warehouseBadge.style.left = 85f;      // (320−150)/2 = 85 — 수평 중앙 정렬
            _warehouseBadge.style.top = 8f;
            _warehouseBadge.style.width = 150f;
            _warehouseBadge.style.height = 24f;
            _warehouseBadge.style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, 0.6f));
            UTKTheme.ApplyElementBorder(_warehouseBadge, StatusOrange, 1.2f);
            UTKTheme.ApplyRadius(_warehouseBadge, 12f);
            _warehouseBadge.style.justifyContent = Justify.Center;
            _warehouseBadge.style.alignItems = Align.Center;
            _warehouseBadge.style.display = DisplayStyle.None;
            var badgeLabel = new Label("저장고가 필요합니다");
            badgeLabel.name = "WarehouseBadgeLabel";
            badgeLabel.style.fontSize = 12f;
            badgeLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            badgeLabel.style.color = new StyleColor(StatusOrange);
            badgeLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _warehouseBadge.Add(badgeLabel);
            _designSpace.Add(_warehouseBadge);   // 메뉴/칩/아이템 섹션 뒤 Add — 뱃지가 최상위(z-top)
        }

        /// <summary>[263차 C] 뱃지 표시 — 2.5s 후 자동 소멸. 재발화 시 기존 태스크 Pause 후 재스케줄(잔여 중복 방지).</summary>
        private void ShowWarehouseBadge()
        {
            if (_warehouseBadge == null) return;
            _warehouseBadge.style.display = DisplayStyle.Flex;
            if (_warehouseBadgeHideTask != null) _warehouseBadgeHideTask.Pause();
            _warehouseBadgeHideTask = schedule.Execute(HideWarehouseBadge).StartingIn(2500);
        }

        /// <summary>[263차 C] 뱃지 숨김 — 자동 소멸/창 닫힘 공용(멱등 — 닫힌 창 재개방 시 기본 숨김 보장).</summary>
        private void HideWarehouseBadge()
        {
            if (_warehouseBadgeHideTask != null) { _warehouseBadgeHideTask.Pause(); _warehouseBadgeHideTask = null; }
            if (_warehouseBadge != null) _warehouseBadge.style.display = DisplayStyle.None;
        }

        // =====================================================================
        //  생명주기
        // =====================================================================

        /// <summary>대상 지정 후 열기 — 이미 열려있으면 대상만 교체.</summary>
        public void OpenForGuard(GuardPlaceholder guard)
        {
            if (guard == null) return;
            _guard = guard;
            _anchorWorldPos = guard.transform.position;   // [252차] ①개방 시 병사 앵커 위치 저장(투영 원점)
            _anchorSuppressed = false;                     // [252차] 재개방 — 임시 숨김 상태 초기화
            RebuildMenuForGuard();   // [P30-B] 대상 확정 후 메뉴 2분기 (적=뇌물 / 아군=기존)
            if (IsOpen)
            {
                // 다른 병사로 대상 교체 — UI 즉시 갱신 (base.Show는 IsOpen 시 no-op)
                RefreshHeader();
                RefreshStatus();
                ShowMenu();   // [252차] 재개방 — 기본 상태(6메뉴 전체) 복귀(아이템 모드는 창 내 버튼 경로)
                ApplyWindowFit();   // 대상 교체 즉시 재배치(200ms 대기 제거)
            }
            Show();
        }

        public override void Show()
        {
            bool wasOpen = IsOpen;
            base.Show();
            if (wasOpen) return;

            var root = UIToolkitBootstrap.UIRoot;
            if (root != null && parent == null)
                root.Add(this);
            else if (root == null)
            {
                // [253차 P-C] 개방 실패 경로 선심 — UIRoot 미부트 시 창이 계층에 부착 불가(무음 표시 실패) — 1행 경고.
                Debug.LogWarning("[253차][F키] SoldierInteractUTK 개방 실패 — UIToolkitBootstrap.UIRoot null(창 미부착)");
            }

            _playerCache = null;
            RefreshHeader();
            RebuildMenuForGuard();   // [P30-B] _guard.IsAlly 기준 메뉴 2분기 (멱등)
            ShowMenu();
            StartPoll();
            // [315:138] 등배수 피트 — 개방 즉시 + 지연 재적용(16/120/400ms — EscMenuUTK/QuestChoiceUTK 선례,
            //  부착 초 레이아웃 미확정 대비). 배치는 [252차] 병사 옆 앵커 단일 경로.
            ApplyWindowFit();
            schedule.Execute(ApplyWindowFit).StartingIn(16);
            schedule.Execute(ApplyWindowFit).StartingIn(120);
            schedule.Execute(ApplyWindowFit).StartingIn(400);
            Debug.Log("[SoldierInteractUTK] 병사 상호작용 창 열림: " + _guard.GuardName);
        }

        public override void Hide()
        {
            base.Hide();
            HideWarehouseBadge();   // [263차 C] 창 닫힘 — 뱃지 정리(재개방 시 기본 숨김 보장)
            StopPoll();
            if (_guard != null)
            {
                _guard.CancelItemSelection();   // 아이템 선택 중이던 모드 해제 (데이터/규칙 불변)
                _guard = null;
            }
            Debug.Log("[SoldierInteractUTK] 병사 상호작용 창 닫힘");
        }

        // =====================================================================
        //  자체 폴링 (200ms) — 유효성/거리/상태메시지
        // =====================================================================

        private void StartPoll()
        {
            if (_pollTask != null) return;
            _pollTask = schedule.Execute(PollTick).Every(PollMs);
        }

        private void StopPoll()
        {
            if (_pollTask != null)
            {
                _pollTask.Pause();
                _pollTask = null;
            }
        }

        private void PollTick()
        {
            if (!IsOpen) return;

            GuardPlaceholder guard = _guard;
            // 대상 무효 (null / 사망 / 비활성) → 자동 닫기
            if (guard == null || !guard.IsAlive || !guard.gameObject.activeInHierarchy)
            {
                Close();
                return;
            }

            // 거리 폴링 — 플레이어 캐시 (GuardPlaceholder와 동일 "Player" 태그)
            if (_playerCache == null || !_playerCache.activeInHierarchy)
                _playerCache = GameObject.FindGameObjectWithTag("Player");
            if (_playerCache != null)
            {
                float dist = Vector3.Distance(guard.transform.position, _playerCache.transform.position);
                if (dist > MaxInteractDistance)
                {
                    Close();
                    return;
                }
            }

            // 상태 메시지 갱신 (말걸기/지급/포섭 응답 + 시스템 메시지 폴링 반영)
            RefreshStatus();
            RefreshHeader();   // 315:146~147 칩 체력 실시간 — 런타임 바인딩

            // [270차 G] [P16-1 폐기] 병사 이동 시 창 추적(200ms 재투영/재배치) — 병사 애니·카메라 움직임마다
            // 창이 이동한다는 사용자 보고의 근원 → 개방 순간 확정 화면좌표 고정(패러프레이즈: 틱 추적 폐기).
            // 폴링 틱은 투영 유효성만 갱신(투영 불가 숨김/복귀 재표시 위계 유지) — 재배치 없음.
            ApplyWindowFit(false);
        }

        // =====================================================================
        //  메뉴 동작
        // =====================================================================

        private void OnTalkClicked()
        {
            if (_guard == null) return;
            _guard.BeginTalk();     // 기존 OnTalk 로직 재사용
            RefreshStatus();
        }

        private void OnRecruitClicked()
        {
            if (_guard == null) return;
            _guard.BeginRecruit();  // 기존 OnRecruit 로직 재사용
            RefreshStatus();
        }

        /// <summary>[P30-B] 💰 뇌물주기 — 적병사 전용(아군이면 무시). GuardPlaceholder.AttemptBribe(골드 차감+호감도) 경유.</summary>
        private void OnBribeClicked()
        {
            if (_guard == null || _guard.IsAlly) return;   // 아군 뇌물 금지 — 클릭 무시
            _guard.AttemptBribe();
            RefreshStatus();
        }

        /// <summary>📋 병사 정보보기 — 기존 GuardInfoUTK 구독 경로(SoldierInteractBridge.Raise) 유지.</summary>
        private void OnInfoClicked()
        {
            if (_guard == null) return;
            SoldierInteractBridge.Raise(_guard);
        }

        // =====================================================================
        //  아이템 선택 (음식/약) — IMGUI DrawItemSelectionPopup의 UTK 재구현
        // =====================================================================

        private void ShowItemSection(ItemMode mode)
        {
            if (_guard == null) return;
            _itemMode = mode;
            if (mode == ItemMode.Food) _guard.BeginFoodSelection();
            else if (mode == ItemMode.Drug) _guard.BeginDrugSelection();
            else _guard.BeginEquipmentSelection();   // [202차] 장비 모드

            _menuSection.style.display = DisplayStyle.None;
            _itemSection.style.display = DisplayStyle.Flex;
            _itemTitleLabel.text = mode == ItemMode.Food ? "🥩 음식 선택"
                                 : mode == ItemMode.Drug ? "💊 약 선택"
                                 : "🛡️ 장비 선택";
            RebuildItemList();
        }

        /// <summary>메뉴로 복귀 + 병사 쪽 선택 모드 해제.</summary>
        private void ShowMenu()
        {
            _itemMode = ItemMode.None;
            _menuSection.style.display = DisplayStyle.Flex;
            _itemSection.style.display = DisplayStyle.None;
            if (_guard == null) return;
            _guard.CancelItemSelection();
            RefreshStatus();
        }

        /// <summary>
        /// 아이템 목록 재구성 — GuardPlaceholder.GetInventoryItemsByMode() 필터 재사용
        /// (음식 = Food / 약 = Potion+Drug, 기존 IMGUI와 동일 규칙).
        /// </summary>
        private void RebuildItemList()
        {
            _itemList.Clear();
            var items = _guard != null ? _guard.GetInventoryItemsByMode() : null;
            if (items == null || items.Count == 0)
            {
                _itemEmptyLabel.style.display = DisplayStyle.Flex;
                return;
            }
            _itemEmptyLabel.style.display = DisplayStyle.None;
            foreach (var pair in items)
                _itemList.Add(BuildItemRow(pair.Key, pair.Value));
        }

        private VisualElement BuildItemRow(PlayerInventory.ItemData item, int count)
        {
            var row = new VisualElement();
            row.name = "ItemRow";
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.height = 48f;
            row.style.marginBottom = 4f;
            row.style.paddingLeft = 4f;
            row.style.paddingRight = 4f;

            var slot = new UTKSlot();
            slot.name = "ItemIcon";
            ApplyDarkSlotBase(slot);   // [GitHub-dark] 슬롯 = 인셋 다크 바닥 (bg_slot.png 제거)
            slot.style.width = 38f;
            slot.style.height = 38f;
            slot.style.flexShrink = 0f;
            slot.SetIcon(ItemIconDatabase.GetOrCreateIcon(item));
            slot.SetRank(UTKRarity.ClassForIndex((int)item.rarity));
            ApplySlotRankBorder(slot, (int)item.rarity);   // [GitHub-dark] 레어도 테두리 인라인
            row.Add(slot);

            var name = new Label(!string.IsNullOrEmpty(item.displayName) ? item.displayName : item.id);
            name.style.fontSize = 14.4f;
            name.style.color = new StyleColor(TextMain);   // [기존 유지] 기본 텍스트
            name.style.marginLeft = 8f;
            name.style.flexGrow = 1f;
            row.Add(name);

            var countLabel = new Label("x" + count);
            countLabel.style.fontSize = 13.2f;
            countLabel.style.color = new StyleColor(TextSub);   // [기존 유지] 보조 텍스트
            countLabel.style.marginRight = 8f;
            row.Add(countLabel);

            var giveBtn = UTKButton.Create("주기", () => GiveItem(item), UTKButton.Variant.Primary);
            StyleButton(giveBtn, UTKButton.Variant.Primary);   // [토큰 정합] 지급 버튼 — 액센트 #58A6FF/텍스트 #0B0E14
            giveBtn.style.width = 64f;
            giveBtn.style.height = 30f;
            giveBtn.style.flexShrink = 0f;
            row.Add(giveBtn);

            return row;
        }

        /// <summary>
        /// 아이템 지급 — [P30-C] 아군 분기: 음식=GiveAllyFood(회복+호감 유지) / 약=ApplyAllyPotion(PotionBuffData 버프 실행 —
        /// 중독 아님, 아이템 제거는 래퍼 내부). 적병사: 기존 GiveFood/GiveDrug(중독) 경로 그대로.
        /// </summary>
        private void GiveItem(PlayerInventory.ItemData item)
        {
            if (_guard == null || item == null) return;
            if (_itemMode == ItemMode.Equipment)
            {
                // [202차] 장비 착용 — EquipAllyItem(P30-C, 기존 미배선 코드) 활성화.
                //   내부 가드: 적병사 거부 메시지 + 슬롯 분류(무기/투구/갑옷/신발/장갑/방패) + 인벤 소비 + 이전 장비 반환
                //   + GuardVisualAttachSystem.RequestRefreshFor(즉시 GLB 재부착). 성공/실패 상태메시지는 메서드 내 확정.
                _guard.EquipAllyItem(item);
            }
            else if (_guard.IsAlly)
            {
                // [P30-C] 아군 — 약은 버프 실행(적병사와 달리 중독 경로 미사용)
                if (_itemMode == ItemMode.Food) _guard.GiveAllyFood(item);
                else _guard.ApplyAllyPotion(item);
            }
            else
            {
                if (_itemMode == ItemMode.Food) _guard.GiveFood(item);
                else _guard.GiveDrug(item);
            }
            ShowMenu();   // 지급 로직이 _selectionMode를 해제하지 않으므로 복귀 시 해제
        }

        // =====================================================================
        //  표시 갱신 / 헬퍼
        // =====================================================================

        /// <summary>[315:146~147] 칩 2줄 — 기존 병사행 한 줄("병사 · 카엘 — Lv.3 · 체력 78/100")을
        ///  이름행(14/700 #F0F6FC) + Lv/체력행(12 #8B949E)으로 분리 승계. GuardPlaceholder.HP/MaxHP 실측 프로퍼티
        ///  바인딩 유지 — 목업 주입 금지. Δ 구 Nation/호감도 표기는 정보보기(GuardInfoUTK) 경로로 승계(기존 유지).</summary>
        private void RefreshHeader()
        {
            if (_guard == null) return;
            _headerLabel.text = $"병사 · {_guard.GuardName}";
            _chipSubLabel.text = $"Lv.{_guard.Level} · 체력 {_guard.HP:0}/{_guard.MaxHP:0}";
        }

        /// <summary>
        /// 병사 상태메시지 표시 (GuardPlaceholder.StatusMessage public 프로퍼티).
        /// [P30-C] 아군이고 임시 버프 활성 중이면 상태메시지 위에 버프 잔여 한 줄 추가.
        /// </summary>
        private void RefreshStatus()
        {
            if (_guard == null) return;
            string msg = _guard.StatusMessage;
            msg = string.IsNullOrEmpty(msg) ? "무슨 일이냐?" : msg;

            if (_guard.IsAlly && _guard.AllyBuffRemaining > 0f)
                msg = $"⚡공격+{_guard.AllyAttackBuff:0} 🛡방어+{_guard.AllyDefenseBuff:0} 💨민첩+{_guard.AllyAgilityBuff:0} ({_guard.AllyBuffRemaining:0}초)\n{msg}";

            _statusLabel.text = msg;
        }

        // ===== 등배수 디자인공간 — 균일 k + 병사 근접 배치 (EscMenuUTK.ApplyEscapeFit 227~240행 선례) =====

        private void OnWindowGeometryChanged(GeometryChangedEvent evt) => ApplyWindowFit();

        /// <summary>
        /// 창 박스 = 320×320 × k(k=min(rootW/1920, rootH/1080)), designSpace는 raw 유지 + scale=k.
        /// 적용은 FigmaCanvasLayout.ApplyDesignSpace 단일 경로 — X/Y 독립 스케일 절대 금지.
        /// [252차] 배치 = 병사 옆 앵커 단일 경로 — 병사 머리 위치를 화면좌표로 투영해 창 중심을 투영점 우측 옆
        /// (디스크 반경 160+40 오프셋)×k에 둔다. 투영 불가(카메라 뒤/투영점 화면 밖 ±200px) 시 창을 임시 숨김하고
        /// 재적용을 건너뛴다 — 복귀 시 재표시.
        /// [270차 G] 재배치 시점 축소(패러프레이즈: 매 틱 재투영 폐기) — 개방/대상 교체/GeometryChanged/개방 지연
        /// 16/120/400ms에만 재배치한다. PollTick 200ms는 (false) 오버로드 — 투영 유효성만 갱신(창 흔들림 수리).
        /// </summary>
        private void ApplyWindowFit() => ApplyWindowFit(true);   // [314:19 핀 계약] schedule.Execute(ApplyWindowFit) 메서드그룹 원형 유지 래퍼

        private void ApplyWindowFit(bool reposition)
        {
            var root = UIToolkitBootstrap.UIRoot;
            if (root == null) return;
            float rootW = root.resolvedStyle.width;
            float rootH = root.resolvedStyle.height;
            if (rootW <= 1f || rootH <= 1f) return;   // 레이아웃 미확정 — GeometryChanged/스케줄 재적용
            float k = FigmaCanvasLayout.DesignScale(new Vector2(rootW, rootH));
            if (k <= 0f) return;

            if (!TryGuardAnchorPx(root, k, out float leftPx, out float topPx))
            {
                SetAnchorSuppressed(true);   // [252차] 투영 불가 — 창 임시 숨김(복귀 시 재표시)
                return;
            }
            SetAnchorSuppressed(false);
            if (!reposition) return;   // [270차 G] 좌표 고정 — 투영 유효성 갱신만(숨김/복귀 위계) 후 재배치 스킵
            // 화면 px → 캔버스 좌표 환산(x×k = 화면 px) — 창 박스=rect×k 균일 계약 유지.
            var placed = new Rect(leftPx / k, topPx / k, WinW, WinH);
            FigmaCanvasLayout.ApplyDesignSpace(this, _designSpace, placed, root);
        }

        /// <summary>[252차] 투영 불가 시 창 임시 숨김 — IsOpen 유지(ESC 스택/자동닫기 폴링 계속 동작),
        ///  투영 복귀 시 재표시. base.Hide()는 닫힘 정리(ESC 해제/폴링 중단/대상 해제)를 수행하므로 쓰지 않고
        ///  display만 제어한다(멱등 — 재표시는 동일 플래그 재호출에도 Flex 보장).</summary>
        private void SetAnchorSuppressed(bool suppress)
        {
            if (!IsOpen)
            {
                _anchorSuppressed = suppress;   // 닫힘 상태 — display는 Hide가 이미 None, 플래그만 동기화
                return;
            }
            if (suppress && _anchorSuppressed) return;   // 이미 숨김 — 중복 기입 없음
            _anchorSuppressed = suppress;
            style.display = suppress ? DisplayStyle.None : DisplayStyle.Flex;
        }

        /// <summary>[252차] 병사 옆 앵커 — 병사 머리 위치를 화면좌표로 투영(실렌더 카메라 기준 — Camera.main 판독,
        ///  카메라 불일치 수리는 252차 별도 진행이라 여기선 Camera.main 단일 경로)하고 창 중심을 투영점 우측 옆
        ///  (디스크 반경 160 + 40 오프셋)×k에 둔다 — 등배수 k 반영(피그마 px 오프셋 → 화면 px), 화면 경계 클램프.
        ///  투영 불가(카메라 뒤/투영점이 화면 밖 ±200px) 시 false — 호출부가 창을 임시 숨김한다.</summary>
        private bool TryGuardAnchorPx(VisualElement root, float k, out float left, out float top)
        {
            left = 0f;
            top = 0f;
            var cam = Camera.main;
            if (cam == null || _guard == null) return false;

            // [252차] 개방 시 저장한 앵커 위치를 원점 폴백으로 두고, 살아있는 대상은 실시간 위치로 투영.
            //   [270차 G] "이동 추적" 목적 폐기(패러프레이즈) — 실시간 위치 투영은 개방/재개방·지연 재적용 시점 1회뿐.
            Vector3 anchorWorld = _guard.transform.position;
            if (anchorWorld == Vector3.zero) anchorWorld = _anchorWorldPos;

            Vector3 sp = cam.WorldToScreenPoint(anchorWorld + Vector3.up * 1.2f);   // 머리 높이 투영
            if (sp.z < 0f) return false;   // 카메라 뒤 — 창 숨김

            float scale = root.worldBound.width / (float)Screen.width;
            if (scale <= 0f) scale = 1f;
            float px = sp.x * scale;
            float py = root.worldBound.height - sp.y * scale;

            // [252차] 화면 밖 ±200px 마진 밖 = 투영 불가 — 창 숨김(복귀 시 재표시).
            if (px < -AnchorMarginPx || px > root.worldBound.width + AnchorMarginPx ||
                py < -AnchorMarginPx || py > root.worldBound.height + AnchorMarginPx)
                return false;

            float winW = resolvedStyle.width > 0f ? resolvedStyle.width : WinW * k;
            float winH = resolvedStyle.height > 0f ? resolvedStyle.height : WinH * k;

            // 창 중심 = 투영점 우측 옆(디스크 반경 160 + 40 오프셋)×k — 화면 경계 클램프(8px 여백).
            float cx = px + (AnchorRadiusPx + AnchorGapPx) * k;
            float cy = py;
            left = Mathf.Clamp(cx - winW * 0.5f, 8f, Mathf.Max(8f, root.worldBound.width - winW - 8f));
            top = Mathf.Clamp(cy - winH * 0.5f, 8f, Mathf.Max(8f, root.worldBound.height - winH - 8f));
            return true;
        }
    }
}
