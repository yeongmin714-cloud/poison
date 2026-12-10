using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.Core;       // PlayerInventory
using ProjectName.Core.Data;  // PoisonFoodSystem — 독약 판정 단일 소스(Core.Data static 공유 계약)

namespace ProjectName.UI.Toolkit
{
    /// <summary>
    /// 270차 — 독약 선택 창 (UI Toolkit, 5칸 페이지네이션).
    /// 진실원장: Figma 367:2 독약 선택 · 5칸 페이지 (docs/270_CRAFT_FIGMA_SPEC.md §5 + 
    /// docs/270_FIGMA_FOOD_POISON_RAW_DIGEST.txt 전수 진실치).
    /// 구조 레퍼런스: PoisonFoodWindowUTK(동일 폴더) — UTKWindowBase 상속 · UTKWindowManager 배타
    /// 등록(Show 경유, ESC 스택) · 등배수 디자인공간(FigmaCanvasLayout.ApplyDesignSpace 단일 경로) ·
    /// 앵커 배치(스크린 좌표 → UI 패널 좌표 환산 + 8px 클램프) 동일 패턴.
    ///
    /// [진입점]
    ///  InventoryWindow 음식 우클릭 → PoisonFoodWindowUTK.Open → '독뿌리기' 행(270차 D2 연결 예정) →
    ///  PoisonSelectWindowUTK.Open(anchorScreenPos, onSelected). 보유 독약 0개면 개방 거부(로그 1행 —
    ///  호출부 가드의 이중 방어).
    ///
    /// [구조 — 367:2 재현 계약, 신규 발명 금지]
    ///  본체 600×226 r12 fill #161B22@0.94 stroke #6B7D91@0.38:
    ///   · 제목 '독약 선택' 18px @(17,17) · 닫기 24² @(559,17)(기존 V5 닫기 어휘 UTKCloseButton 재사용 —
    ///     원장 탐색 아이콘은 절차 근사, 벡터 전사 금지)
    ///   · 안내 '음식에 사용할 독약을 선택하세요' 13px @(17,45)
    ///   · 그리드 @(17,77) 566×100 — 이전/다음 28×44 r6(그리드-로컬 y28 수직 중앙):
    ///     비활성 fill #FFFFFF@0.02 stroke #6B7D91@0.12 화살표 #65717D / 활성 fill #FFFFFF@0.06
    ///     stroke #6B7D91@0.30 화살표 #D8E0E9. 다음 버튼 그리드-로컬 x=538(=566−28 우측 정렬 —
    ///     digest 65020−64482 진실치; 스펙 §5 @(553,28)는 566 폭 초과 오기로 digest 우선).
    ///   · 슬롯 5개(갭 8, 첫 93.2 / 나머지 92.2 ×100, 그리드-로컬 첫 x=36 — digest 64518−64482) r7:
    ///     선택 = #23374D + stroke #58A6FF@1.00, 비선택 = #20262E + stroke #6B7D91@0.25.
    ///     아이콘 32²(수평 중앙 — digest 슬롯별 x=(w−32)/2=30.6/30.1 등가 근사, y=19) = 
    ///     ItemIconDatabase.GetOrCreateIcon(기존 절차 아이콘 어휘 — 독병 벡터 전사 금지).
    ///     라벨 13px 슬롯-로컬 y=61 + 슬롯 전체폭 중앙 정렬(digest x=(w−43)/2=25.1 중앙 등가 근사 —
    ///     PoisonFoodWindowUTK 칩 라벨 동일 근사 규약). 라벨 문자열 = item.displayName(목업 '독약 NN' 치환).
    ///   · 푸터 @(17,189): '{선택 독약 displayName} 선택됨' 12px('독약 NN 선택됨' 문장형 규약 —
    ///     실게임 데이터 displayName 치환) + 우측 페이지 안내 'N' · '/ M' 13px(우측 정렬 x=583,
    ///     간격 6 — digest 553/567 진실치 등가).
    ///
    /// [동작]
    ///  데이터 = PoisonFoodSystem.IsPoisonPotion 단일 소스로 PlayerInventory.GetAllSlots() 순회한
    ///  보유 독약 슬롯 인덱스 목록. 페이징 5칸/페이지. 슬롯 클릭 → onSelected(독약 인벤 슬롯 인덱스)
    ///  전달 + 창 닫기. 닫기 버튼/ESC(UTKWindowManager 스택) → 콜백 없이 닫기.
    ///
    /// [규약] UnityEngine.Debug / IStyle 4면 개별 속성 / IMGUI(GUI.xxx) 금지 / 367:2 토큰 외 색·문자열
    /// 발명 금지(원장 미정의 텍스트색은 기존 패밀리 어휘 #F0F6FC/#8B949E 규약 확정 — §6).
    /// </summary>
    public class PoisonSelectWindowUTK : UTKWindowBase
    {
        // ===== 싱글턴 / 팩토리 =====
        private static PoisonSelectWindowUTK _instance;
        public static PoisonSelectWindowUTK Instance => _instance;

        public static void Ensure()
        {
            if (_instance == null)
                _instance = new PoisonSelectWindowUTK();
        }

        /// <summary>독약 선택 창 열기 — 정적 진입점(음식 상호작용 창 '독뿌리기' 경유).
        /// anchorScreenPos = 호출 슬롯 중심의 스크린 좌표(y 상승 좌표계 — PoisonFoodWindowUTK.Open 선례).
        /// onSelected = 선택 확정 콜백(인자: 독약 인벤 슬롯 인덱스). 닫기/ESC 시 콜백 없음.
        /// 보유 독약 0개면 개방 거부(호출부 가드의 이중 방어 — 로그 1행).</summary>
        public static void Open(Vector2 anchorScreenPos, System.Action<int> onSelected)
        {
            if (CountPoisonSlotIndices().Count == 0)
            {
                Debug.Log("[PoisonSelect] 개방 거부 — 보유 독약 없음");
                return;
            }
            Ensure();
            _instance.OpenForSelection(anchorScreenPos, onSelected);
        }

        // ===== 설정 — 367:2 실측치(docs/270_CRAFT_FIGMA_SPEC.md §5 + 원시 digest) =====
        private const float WinW = 600f;                  // 367:2 본체 600×226
        private const float WinH = 226f;
        private const float WinRadius = 12f;              // r12

        // ── 제목/닫기/안내 행 ──
        private const float TitleX = 17f;                 // '독약 선택' 18px @(17,17)
        private const float TitleY = 17f;
        private const float TitleSize = 18f;
        private const float CloseBtnSize = 24f;           // 닫기 24² @(559,17)
        private const float CloseBtnX = 559f;
        private const float CloseBtnY = 17f;
        private const float HintX = 17f;                  // 안내 13px @(17,45)
        private const float HintY = 45f;
        private const float HintSize = 13f;

        // ── 그리드 @(17,77) 566×100 ──
        private const float GridX = 17f;
        private const float GridY = 77f;
        private const float GridW = 566f;
        private const float GridH = 100f;

        // ── 이전/다음 페이지 버튼 28×44 r6(그리드-로컬) ──
        private const float PagingBtnW = 28f;
        private const float PagingBtnH = 44f;
        private const float PagingBtnY = 28f;             // (100−44)/2 수직 중앙
        private const float PrevBtnX = 0f;                // 그리드-로컬 @(0,28)
        private const float NextBtnX = 538f;              // 그리드-로컬 @(538,28) = 566−28 우측 정렬(digest)
        private const float PagingBtnRadius = 6f;         // r6

        // ── 독약 슬롯 5칸(그리드-로컬) ──
        private const int PageSize = 5;                   // 5칸/페이지(367:2 페이징 계약)
        private const float SlotFirstW = 93.2f;           // 첫 슬롯 93.2 / 나머지 92.2 ×100
        private const float SlotW = 92.2f;
        private const float SlotGap = 8f;                 // 갭 8
        private const float SlotFirstGridX = 36f;         // 첫 슬롯 그리드-로컬 x=36(digest 64518−64482)
        private const float SlotH = 100f;
        private const float SlotRadius = 7f;              // r7
        private const float SlotIconSize = 32f;           // 아이콘 32² — 슬롯-로컬 수평 중앙, y=19
        private const float SlotIconY = 19f;
        private const float SlotLabelY = 61f;             // 라벨 13px 슬롯-로컬 y=61
        private const float SlotLabelSize = 13f;

        // ── 푸터 @(17,189) ──
        private const float FooterY = 189f;
        private const float FooterStatusSize = 12f;       // '… 선택됨' 12px 좌측
        private const float PageNumSize = 13f;            // 'N / M' 13px 우측
        private const float PageRowW = 60f;               // 페이지 안내 행 — 우측 정렬(우변=583)
        private const float PageRowGap = 6f;              // 'N'·'/ M' 간격(digest 553→567 등가)

        // ===== 문장 원장(§5 전수 — 이 외 발명 금지) =====
        private const string TitleText = "독약 선택";
        private const string HintText = "음식에 사용할 독약을 선택하세요";
        private const string FooterSelectedSuffix = " 선택됨";
        private const string PageTotalPrefix = "/ ";

        // ===== 색 — 367:2 실측치(임의색 금지) =====
        private static readonly Color WindowFill = new Color32(0x16, 0x1B, 0x22, 240);      // #161B22@0.94
        private static readonly Color WindowStroke = new Color32(0x6B, 0x7D, 0x91, 97);     // #6B7D91@0.38
        private static readonly Color SlotSelectedFill = new Color32(0x23, 0x37, 0x4D, 0xFF);   // #23374D
        private static readonly Color SlotSelectedStroke = new Color32(0x58, 0xA6, 0xFF, 0xFF); // #58A6FF@1.00
        private static readonly Color SlotFill = new Color32(0x20, 0x26, 0x2E, 0xFF);       // #20262E
        private static readonly Color SlotStroke = new Color32(0x6B, 0x7D, 0x91, 64);       // #6B7D91@0.25
        private static readonly Color PageDisabledFill = new Color32(0xFF, 0xFF, 0xFF, 5);  // #FFFFFF@0.02
        private static readonly Color PageDisabledStroke = new Color32(0x6B, 0x7D, 0x91, 31);   // #6B7D91@0.12
        private static readonly Color PageActiveFill = new Color32(0xFF, 0xFF, 0xFF, 15);   // #FFFFFF@0.06
        private static readonly Color PageActiveStroke = new Color32(0x6B, 0x7D, 0x91, 77); // #6B7D91@0.30
        private static readonly Color ArrowDisabled = new Color32(0x65, 0x71, 0x7D, 0xFF);  // #65717D
        private static readonly Color ArrowActive = new Color32(0xD8, 0xE0, 0xE9, 0xFF);    // #D8E0E9
        // 원장 미인코딩 텍스트색 — 기존 패밀리 어휘 규약 확정(§6, PoisonFoodWindowUTK 선례)
        private static readonly Color TextMain = new Color32(0xF0, 0xF6, 0xFC, 0xFF);       // #F0F6FC
        private static readonly Color TextSub = new Color32(0x8B, 0x94, 0x9E, 0xFF);        // #8B949E

        // ===== 상태 =====
        private readonly List<int> _poisonSlotIndices = new List<int>();  // 보유 독약 인벤 슬롯 인덱스 목록
        private System.Action<int> _onSelected;   // 선택 확정 콜백(독약 인벤 슬롯 인덱스)
        private Vector2 _anchorScreenPos;         // 개방 시 전달된 앵커 스크린 좌표(y 상승) — 배치 앵커
        private int _page;                        // 현재 페이지(0-based)
        private int _selectedIndex;               // 하이라이트된 독약(전역 인덱스 — 기본 첫 슬롯, digest '독약 01 슬롯 · 선택')

        // ===== UI 참조 =====
        private readonly VisualElement _designSpace;      // raw 600×226 + scale=k(ApplyDesignSpace 단일 경로)
        private readonly VisualElement[] _slotCells = new VisualElement[PageSize];   // 슬롯 5칸
        private readonly VisualElement[] _slotIcons = new VisualElement[PageSize];   // 아이콘 32²(배경 텍스처)
        private readonly Label[] _slotLabels = new Label[PageSize];                  // displayName 13px
        private VisualElement _prevButton;        // 이전 페이지 28×44(2상태)
        private VisualElement _nextButton;        // 다음 페이지 28×44(2상태)
        private Label _prevArrow;                 // 화살표 글리프(절차 근사)
        private Label _nextArrow;
        private Label _footerStatusLabel;         // '{displayName} 선택됨' 12px
        private Label _pageCurrentLabel;          // 'N' 13px
        private Label _pageTotalLabel;            // '/ M' 13px

        private PoisonSelectWindowUTK() : base(TitleText, new Vector2(WinW, WinH), UTKWindowChrome.Frameless)
        {
            // 창 박스 = 367:2 본체 600×226 r12 — fill #161B22@0.94 + stroke #6B7D91@0.38 w1.
            //   크기/위치는 ApplyWindowFit가 Figma rect×k로 재기입한다(수동 스케일 경로 없음).
            style.backgroundColor = new StyleColor(WindowFill);
            UTKTheme.ApplyElementBorder(this, WindowStroke, 1f);
            UTKTheme.ApplyRadius(this, WinRadius);
            DisableWindowShadow();   // Figma 프레임 drop shadow 없음 — rim 음각 off(PoisonFoodWindowUTK 선례)

            // Frameless — 타이틀바 없음. 닫기 = ESC 스택(UTKWindowManager) + 닫기 버튼.
            _content.style.display = DisplayStyle.None;

            // designSpace — 367:2 본체 raw 600×226 + scale=k + transformOrigin(0,0)
            //   (FigmaCanvasLayout.ApplyDesignSpace 단일 경로 — X/Y 독립 스케일 없음).
            _designSpace = new VisualElement { name = "PoisonSelectView" };
            _designSpace.style.position = Position.Absolute;
            _designSpace.style.left = 0f;
            _designSpace.style.top = 0f;
            _designSpace.style.width = WinW;
            _designSpace.style.height = WinH;
            Add(_designSpace);

            BuildHeader();
            BuildGrid();
            BuildFooter();

            RegisterCallback<GeometryChangedEvent>(OnWindowGeometryChanged);   // 루트 리사이즈 재적용

            ApplyUIToolkitFont(this);

            style.display = DisplayStyle.None;
        }

        // =====================================================================
        //  Figma 367:2 요소 빌드 (designSpace 내부 raw px 절대 배치)
        // =====================================================================

        /// <summary>제목 '독약 선택' 18px @(17,17) + 닫기 24² @(559,17)(기존 V5 닫기 어휘 재사용) +
        ///  안내 '음식에 사용할 독약을 선택하세요' 13px @(17,45).</summary>
        private void BuildHeader()
        {
            var titleLabel = new Label(TitleText);
            titleLabel.name = "Title";
            titleLabel.style.position = Position.Absolute;
            titleLabel.style.left = TitleX;
            titleLabel.style.top = TitleY;
            titleLabel.style.fontSize = TitleSize;
            titleLabel.style.color = new StyleColor(TextMain);
            titleLabel.style.whiteSpace = WhiteSpace.NoWrap;
            _designSpace.Add(titleLabel);

            // 기존 V5 닫기 어휘(UTKCloseButton) 24² — 원장 탐색 아이콘 16² #A9B5C3는 절차 근사 대상(벡터 전사 금지).
            var closeBtn = UTKCloseButton.CreateCloseButton(() => Close(), CloseBtnSize);
            closeBtn.name = "CloseButton";
            closeBtn.style.position = Position.Absolute;
            closeBtn.style.left = CloseBtnX;
            closeBtn.style.top = CloseBtnY;
            _designSpace.Add(closeBtn);

            var hintLabel = new Label(HintText);
            hintLabel.name = "Hint";
            hintLabel.style.position = Position.Absolute;
            hintLabel.style.left = HintX;
            hintLabel.style.top = HintY;
            hintLabel.style.fontSize = HintSize;
            hintLabel.style.color = new StyleColor(TextSub);
            hintLabel.style.whiteSpace = WhiteSpace.NoWrap;
            _designSpace.Add(hintLabel);
        }

        /// <summary>독약 그리드 @(17,77) 566×100 — 슬롯 5칸(클릭 선택) + 이전/다음 28×44 r6.</summary>
        private void BuildGrid()
        {
            var grid = new VisualElement { name = "PoisonGrid" };
            grid.style.position = Position.Absolute;
            grid.style.left = GridX;
            grid.style.top = GridY;
            grid.style.width = GridW;
            grid.style.height = GridH;
            grid.pickingMode = PickingMode.Ignore;   // 컨테이너 자체 비선택 — 슬롯/버튼이 클릭 받음
            _designSpace.Add(grid);

            // 슬롯 5칸 — 첫 93.2 / 나머지 92.2 ×100, 갭 8, r7(367:2). 클릭 → 선택 확정 경로.
            for (int i = 0; i < PageSize; i++)
            {
                int localIndex = i;
                float w = i == 0 ? SlotFirstW : SlotW;
                float x = SlotGridX(i);

                var cell = new VisualElement { name = $"PoisonSlot{i}" };
                cell.style.position = Position.Absolute;
                cell.style.left = x;
                cell.style.top = 0f;
                cell.style.width = w;
                cell.style.height = SlotH;
                UTKTheme.ApplyRadius(cell, SlotRadius);
                cell.RegisterCallback<PointerDownEvent>(evt => OnSlotClicked(localIndex));
                grid.Add(cell);
                _slotCells[i] = cell;

                // 아이콘 32² — 슬롯-로컬 수평 중앙(digest x=(w−32)/2), y=19. 텍스처는 RefreshSlot에서 바인딩.
                var icon = new VisualElement { name = $"PoisonSlotIcon{i}" };
                icon.style.position = Position.Absolute;
                icon.style.left = (w - SlotIconSize) * 0.5f;
                icon.style.top = SlotIconY;
                icon.style.width = SlotIconSize;
                icon.style.height = SlotIconSize;
                icon.pickingMode = PickingMode.Ignore;
                cell.Add(icon);
                _slotIcons[i] = icon;

                // 라벨 13px 슬롯-로컬 y=61 — 슬롯 전체폭 중앙 정렬(digest x=(w−43)/2 중앙 등가 근사).
                var label = new Label("");
                label.name = $"PoisonSlotLabel{i}";
                label.style.position = Position.Absolute;
                label.style.left = 0f;
                label.style.top = SlotLabelY;
                label.style.width = w;
                label.style.fontSize = SlotLabelSize;
                label.style.color = new StyleColor(TextMain);
                label.style.unityTextAlign = TextAnchor.MiddleCenter;
                label.style.whiteSpace = WhiteSpace.NoWrap;
                label.pickingMode = PickingMode.Ignore;
                cell.Add(label);
                _slotLabels[i] = label;
            }

            // 이전/다음 페이지 버튼 28×44 r6 — 그리드-로컬 @(0,28)/@(538,28). 화살표 = 텍스트 글리프 절차 근사
            //  (원장 벡터 전사 금지 — §6 규약). 활성/비활성 토큰 전환은 RefreshPagingButtons 담당.
            _prevButton = BuildPagingButton("PrevPageButton", PrevBtnX, "‹", false);
            _prevArrow = _prevButton.Q<Label>("ArrowGlyph");
            _nextButton = BuildPagingButton("NextPageButton", NextBtnX, "›", true);
            _nextArrow = _nextButton.Q<Label>("ArrowGlyph");
        }

        /// <summary>페이징 버튼 1칸 생성 — 28×44 r6, 화살표 글리프 중앙. 그리드-로컬 좌표는 designSpace
        ///  기준으로 환산해 부착(GridX/GridY 오프셋). 토큰은 RefreshPagingButtons에서 기입.</summary>
        private VisualElement BuildPagingButton(string name, float gridLocalX, string glyph, bool isNext)
        {
            var btn = new VisualElement { name = name };
            btn.style.position = Position.Absolute;
            btn.style.left = GridX + gridLocalX;
            btn.style.top = GridY + PagingBtnY;
            btn.style.width = PagingBtnW;
            btn.style.height = PagingBtnH;
            UTKTheme.ApplyRadius(btn, PagingBtnRadius);
            _designSpace.Add(btn);

            var arrow = new Label(glyph);
            arrow.name = "ArrowGlyph";
            arrow.style.position = Position.Absolute;
            arrow.style.left = 0f;
            arrow.style.top = 0f;
            arrow.style.width = PagingBtnW;
            arrow.style.height = PagingBtnH;
            arrow.style.fontSize = 16f;
            arrow.style.unityTextAlign = TextAnchor.MiddleCenter;
            arrow.style.whiteSpace = WhiteSpace.NoWrap;
            arrow.pickingMode = PickingMode.Ignore;
            btn.Add(arrow);

            btn.RegisterCallback<PointerDownEvent>(evt => { if (isNext) OnNextPageClicked(); else OnPrevPageClicked(); });
            return btn;
        }

        /// <summary>푸터 @(17,189) — '{선택 독약} 선택됨' 12px 좌측 + 페이지 안내 'N'·'/ M' 13px 우측 정렬.</summary>
        private void BuildFooter()
        {
            _footerStatusLabel = new Label("");
            _footerStatusLabel.name = "FooterStatus";
            _footerStatusLabel.style.position = Position.Absolute;
            _footerStatusLabel.style.left = TitleX;
            _footerStatusLabel.style.top = FooterY;
            _footerStatusLabel.style.width = 300f;
            _footerStatusLabel.style.fontSize = FooterStatusSize;
            _footerStatusLabel.style.color = new StyleColor(TextSub);
            _footerStatusLabel.style.whiteSpace = WhiteSpace.NoWrap;
            _designSpace.Add(_footerStatusLabel);

            // 페이지 안내 행 — 우변 583(창 우측 17px 여백) 정렬, 'N' + 간격 6 + '/ M'(digest 553/567 등가).
            var pageRow = new VisualElement { name = "PageInfoRow" };
            pageRow.style.position = Position.Absolute;
            pageRow.style.left = WinW - TitleX - PageRowW;
            pageRow.style.top = FooterY;
            pageRow.style.width = PageRowW;
            pageRow.style.height = 20f;
            pageRow.style.flexDirection = FlexDirection.Row;
            pageRow.style.justifyContent = Justify.FlexEnd;
            pageRow.style.alignItems = Align.Center;
            pageRow.style.marginRight = 0f;
            pageRow.pickingMode = PickingMode.Ignore;
            _designSpace.Add(pageRow);

            _pageCurrentLabel = new Label("");
            _pageCurrentLabel.name = "PageCurrent";
            _pageCurrentLabel.style.fontSize = PageNumSize;
            _pageCurrentLabel.style.color = new StyleColor(TextMain);
            _pageCurrentLabel.style.whiteSpace = WhiteSpace.NoWrap;
            pageRow.Add(_pageCurrentLabel);

            _pageTotalLabel = new Label("");
            _pageTotalLabel.name = "PageTotal";
            _pageTotalLabel.style.fontSize = PageNumSize;
            _pageTotalLabel.style.color = new StyleColor(TextMain);
            _pageTotalLabel.style.whiteSpace = WhiteSpace.NoWrap;
            _pageTotalLabel.style.marginLeft = PageRowGap;
            pageRow.Add(_pageTotalLabel);
        }

        // =====================================================================
        //  생명주기
        // =====================================================================

        /// <summary>데이터 지정 후 열기 — 이미 열려있으면 데이터/앵커만 교체.</summary>
        public void OpenForSelection(Vector2 anchorScreenPos, System.Action<int> onSelected)
        {
            _anchorScreenPos = anchorScreenPos;
            _onSelected = onSelected;
            RebuildPoisonList();
            if (_poisonSlotIndices.Count == 0)
            {
                // 이중 방어 — Open 가드 통과 후 인벤 변동으로 0개가 된 경로(로그 1행).
                Debug.Log("[PoisonSelect] 개방 거부 — 보유 독약 없음");
                return;
            }
            _page = 0;
            _selectedIndex = 0;   // 기본 하이라이트 = 첫 독약(digest '독약 01 슬롯 · 선택')
            if (IsOpen)
            {
                // 데이터 교체 — UI 즉시 갱신(base.Show는 IsOpen 시 no-op)
                RefreshAll();
                ApplyWindowFit();
            }
            Show();
        }

        public override void Show()
        {
            bool wasOpen = IsOpen;
            base.Show();   // UTKWindowManager 배타 등록(Show 경유 — ESC 스택 자동)
            if (wasOpen) return;

            var root = UIToolkitBootstrap.UIRoot;
            if (root != null && parent == null)
                root.Add(this);
            else if (root == null)
            {
                // 개방 실패 경로 선심 — UIRoot 미부트 시 창이 계층에 부착 불가(무음 표시 실패) — 1행 경고.
                Debug.LogWarning("[PoisonSelectWindowUTK] 개방 실패 — UIToolkitBootstrap.UIRoot null(창 미부착)");
            }

            RefreshAll();
            // 등배수 피트 — 개방 즉시 + 지연 재적용(16/120/400ms — PoisonFoodWindowUTK 선례, 부착 초 레이아웃 미확정 대비).
            ApplyWindowFit();
            schedule.Execute(ApplyWindowFit).StartingIn(16);
            schedule.Execute(ApplyWindowFit).StartingIn(120);
            schedule.Execute(ApplyWindowFit).StartingIn(400);
            Debug.Log($"[PoisonSelectWindowUTK] 독약 선택 창 열림: 보유 {_poisonSlotIndices.Count}종 · {CurrentPage()} / {TotalPages()} 페이지");
        }

        public override void Hide()
        {
            base.Hide();
            _onSelected = null;   // 창 닫힘 — 콜백 해제(닫기 버튼/ESC → 콜백 없이 닫기 계약)
            _poisonSlotIndices.Clear();
            Debug.Log("[PoisonSelectWindowUTK] 독약 선택 창 닫힘");
        }

        // =====================================================================
        //  데이터 — 보유 독약 슬롯 스캔(IsPoisonPotion 단일 소스)
        // =====================================================================

        /// <summary>보유 독약 인벤 슬롯 인덱스 목록 스캔 — PoisonFoodSystem.IsPoisonPotion 단일 소스
        ///  판정 + count > 0 가드(CountPoisonPotions L33 구현과 동일 순회 규약). 무인벤 시 빈 목록.</summary>
        private static List<int> CountPoisonSlotIndices()
        {
            var result = new List<int>();
            var inv = PlayerInventory.Instance;
            if (inv == null) return result;
            var slots = inv.GetAllSlots();
            if (slots == null) return result;   // HerbIdTranslation과 동일한 슬롯 미초기화 가드 규약
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                if (slot != null && slot.item != null && slot.count > 0 && PoisonFoodSystem.IsPoisonPotion(slot.item))
                    result.Add(i);
            }
            return result;
        }

        private void RebuildPoisonList()
        {
            _poisonSlotIndices.Clear();
            _poisonSlotIndices.AddRange(CountPoisonSlotIndices());
        }

        // =====================================================================
        //  표시 갱신
        // =====================================================================

        private void RefreshAll()
        {
            RefreshSlots();
            RefreshPagingButtons();
            RefreshFooter();
        }

        /// <summary>슬롯 5칸 렌더 — 현재 페이지 배치(전역 인덱스 = page×5 + 로컬). 선택 칸 = #23374D +
        ///  stroke #58A6FF@1.00, 비선택 = #20262E + stroke #6B7D91@0.25(367:2 토큰). 잔여 칸/인벤 변동
        ///  소실 칸은 비선택 토큰 빈 슬롯 렌더. 아이콘 = ItemIconDatabase.GetOrCreateIcon(기존 어휘).</summary>
        private void RefreshSlots()
        {
            var slots = PlayerInventory.Instance != null ? PlayerInventory.Instance.GetAllSlots() : null;
            for (int i = 0; i < PageSize; i++)
            {
                var cell = _slotCells[i];
                var icon = _slotIcons[i];
                var label = _slotLabels[i];
                if (cell == null || icon == null || label == null) continue;

                int globalIndex = _page * PageSize + i;
                bool hasData = slots != null && globalIndex < _poisonSlotIndices.Count;
                PlayerInventory.ItemSlot slot = null;
                if (hasData)
                {
                    int invIndex = _poisonSlotIndices[globalIndex];
                    slot = (invIndex >= 0 && invIndex < slots.Length) ? slots[invIndex] : null;
                    if (slot == null || slot.item == null || slot.count <= 0 ||
                        !PoisonFoodSystem.IsPoisonPotion(slot.item))
                        slot = null;   // 개방 후 인벤 변동 — 소실 칸 빈 렌더 폴백
                }

                bool selected = slot != null && globalIndex == _selectedIndex;
                cell.style.backgroundColor = new StyleColor(selected ? SlotSelectedFill : SlotFill);
                UTKTheme.ApplyElementBorder(cell, selected ? SlotSelectedStroke : SlotStroke, 1f);

                if (slot != null)
                {
                    var tex = ItemIconDatabase.GetOrCreateIcon(slot.item);   // 기존 절차 아이콘 어휘(캐시 내장)
                    if (tex != null) icon.style.backgroundImage = new StyleBackground(tex);
                    else icon.style.backgroundImage = new StyleBackground(StyleKeyword.None);
                    label.text = !string.IsNullOrEmpty(slot.item.displayName) ? slot.item.displayName : slot.item.id;
                }
                else
                {
                    icon.style.backgroundImage = new StyleBackground(StyleKeyword.None);
                    label.text = "";
                }
            }
        }

        /// <summary>이전/다음 버튼 활성·비활성 갱신 — 비활성 fill #FFFFFF@0.02 stroke #6B7D91@0.12
        ///  화살표 #65717D / 활성 fill #FFFFFF@0.06 stroke #6B7D91@0.30 화살표 #D8E0E9(367:2).</summary>
        private void RefreshPagingButtons()
        {
            ApplyPagingToken(_prevButton, _prevArrow, _page > 0);
            ApplyPagingToken(_nextButton, _nextArrow, _page < TotalPages() - 1);
        }

        private void ApplyPagingToken(VisualElement btn, Label arrow, bool active)
        {
            if (btn == null) return;
            btn.style.backgroundColor = new StyleColor(active ? PageActiveFill : PageDisabledFill);
            UTKTheme.ApplyElementBorder(btn, active ? PageActiveStroke : PageDisabledStroke, 1f);
            if (arrow != null)
                arrow.style.color = new StyleColor(active ? ArrowActive : ArrowDisabled);
        }

        /// <summary>푸터 갱신 — '{선택 독약 displayName} 선택됨' 12px + 'N / M' 13px 우측.</summary>
        private void RefreshFooter()
        {
            string selectedName = null;
            var slots = PlayerInventory.Instance != null ? PlayerInventory.Instance.GetAllSlots() : null;
            if (slots != null && _selectedIndex >= 0 && _selectedIndex < _poisonSlotIndices.Count)
            {
                int invIndex = _poisonSlotIndices[_selectedIndex];
                var slot = (invIndex >= 0 && invIndex < slots.Length) ? slots[invIndex] : null;
                if (slot != null && slot.item != null)
                    selectedName = !string.IsNullOrEmpty(slot.item.displayName) ? slot.item.displayName : slot.item.id;
            }
            _footerStatusLabel.text = (selectedName ?? "독약 없음") + FooterSelectedSuffix;

            _pageCurrentLabel.text = CurrentPage().ToString();
            _pageTotalLabel.text = PageTotalPrefix + TotalPages();
        }

        private int CurrentPage() => _page + 1;                                    // 표시용 1-based
        private int TotalPages() => Mathf.Max(1, (_poisonSlotIndices.Count + PageSize - 1) / PageSize);   // 올림 나눗셈

        // =====================================================================
        //  동작
        // =====================================================================

        /// <summary>슬롯 클릭 — 하이라이트 갱신 후 onSelected(독약 인벤 슬롯 인덱스) 전달 + 창 닫기.
        ///  콜백 누수 방지: 로컬 복사본 발화(PoisonFoodWindowUTK fake-null 방지 규약 준용).</summary>
        private void OnSlotClicked(int localIndex)
        {
            int globalIndex = _page * PageSize + localIndex;
            if (globalIndex < 0 || globalIndex >= _poisonSlotIndices.Count) return;   // 빈 칸 클릭 무시

            _selectedIndex = globalIndex;
            RefreshSlots();
            RefreshFooter();

            int invIndex = _poisonSlotIndices[globalIndex];
            var callback = _onSelected;
            callback?.Invoke(invIndex);
            Close();
        }

        private void OnPrevPageClicked()
        {
            if (_page <= 0) return;   // 비활성 상태 클릭 무시(토큰 이중 방어)
            _page--;
            RefreshAll();
        }

        private void OnNextPageClicked()
        {
            if (_page >= TotalPages() - 1) return;   // 비활성 상태 클릭 무시(토큰 이중 방어)
            _page++;
            RefreshAll();
        }

        // ===== 등배수 디자인공간 — 균일 k + 앵커 배치 (PoisonFoodWindowUTK.ApplyWindowFit 선례) =====

        /// <summary>슬롯 그리드-로컬 x — 첫 슬롯 36, 이후 92.2+8 등간(digest 64518/64619.2/64719.4/64819.6/64919.8).</summary>
        private static float SlotGridX(int index)
            => index == 0 ? SlotFirstGridX : SlotFirstGridX + SlotFirstW + SlotGap + (index - 1) * (SlotW + SlotGap);

        private void OnWindowGeometryChanged(GeometryChangedEvent evt) => ApplyWindowFit();

        /// <summary>
        /// 창 박스 = 600×226 × k(k=min(rootW/1920, rootH/1080)), designSpace는 raw 유지 + scale=k.
        /// 적용은 FigmaCanvasLayout.ApplyDesignSpace 단일 경로 — X/Y 독립 스케일 절대 금지.
        /// 배치 = 개방 시 전달받은 앵커 단일 경로 — 스크린 좌표(y 상승)를 UI 패널 좌표(y 하강)로
        /// 변환(root.worldBound.height − y×scale)해 창 중심을 앵커에 두고 화면 경계 8px 클램프.
        /// </summary>
        private void ApplyWindowFit()
        {
            var root = UIToolkitBootstrap.UIRoot;
            if (root == null) return;
            float rootW = root.resolvedStyle.width;
            float rootH = root.resolvedStyle.height;
            if (rootW <= 1f || rootH <= 1f) return;   // 레이아웃 미확정 — GeometryChanged/스케줄 재적용
            float k = FigmaCanvasLayout.DesignScale(new Vector2(rootW, rootH));
            if (k <= 0f) return;

            // 스크린 좌표(y 상승) → UI 패널 좌표(y 하강) 변환 — PoisonFoodWindowUTK 동일 환산
            float scale = root.worldBound.width / (float)Screen.width;
            if (scale <= 0f) scale = 1f;
            float px = _anchorScreenPos.x * scale;
            float py = root.worldBound.height - _anchorScreenPos.y * scale;

            float winW = resolvedStyle.width > 0f ? resolvedStyle.width : WinW * k;
            float winH = resolvedStyle.height > 0f ? resolvedStyle.height : WinH * k;

            // 창 중심 = 앵커(호출 슬롯 인근) — 화면 경계 클램프(8px 여백 — 선례 동일)
            float left = Mathf.Clamp(px - winW * 0.5f, 8f, Mathf.Max(8f, root.worldBound.width - winW - 8f));
            float top = Mathf.Clamp(py - winH * 0.5f, 8f, Mathf.Max(8f, root.worldBound.height - winH - 8f));

            // 화면 px → 캔버스 좌표 환산(x×k = 화면 px) — 창 박스=rect×k 균일 계약 유지.
            var placed = new Rect(left / k, top / k, WinW, WinH);
            FigmaCanvasLayout.ApplyDesignSpace(this, _designSpace, placed, root);
        }
    }
}
