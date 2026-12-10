using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.Core;       // PlayerInventory
using ProjectName.Core.Data;  // PoisonFoodSystem / ConsumableSystem — 공유 계약(Core.Data static)

namespace ProjectName.UI.Toolkit
{
    /// <summary>
    /// 270차 D2 — 음식 상호작용 창 (UI Toolkit). [270차] Figma 366:2 '음식' 메뉴 승계 재구성.
    /// 진실원장: Figma 366:2 음식 메뉴(docs/270_CRAFT_FIGMA_SPEC.md §4). 구 원형창 358:94/358:96
    /// (원형 디스크 + 중앙 정보칩 + 슬롯 1개 + 원형 닫기버튼 — docs/264_POISON_FOOD_FIGMA_BRIEF.md §6
    /// 실측치)는 본 창에서 폐지 — 주석 패러프레이즈로 근거만 승계.
    /// 구조 레퍼런스: PoisonSelectWindowUTK(동일 폴더, 270차 동배) — UTKWindowBase 상속 · UTKWindowManager
    /// 배타 등록(Show 경유, ESC 스택) · 등배수 디자인공간(FigmaCanvasLayout.ApplyDesignSpace 단일 경로) ·
    /// 앵커 배치(스크린 좌표 → UI 패널 좌표 환산 + 8px 클램프) 동일 패턴.
    ///
    /// [진입점]
    ///  InventoryWindow 좌측 그리드 음식 우클릭 → PoisonFoodWindowUTK.Open(slot, anchorScreenPos)
    ///  (장비/Potion/Drug/Herb 게이트 블록과 AutoRoute else-if 사이 Food 분기 — IsPoisonPotion 무관,
    ///   독 든 음식(id에 _poisoned)도 개방하되 '독뿌리기' 행이 비활성 렌더).
    ///
    /// [구조 — 366:2 재현 계약, 신규 발명 금지]
    ///  본체 280×152 r12 fill #161B22@0.94 + 스트로크 #6B7D91@0.38 w1.
    ///  제목 '음식' 13px @(21,13).
    ///  '먹기' 행 262×48 r6 @(9,43) fill #58A6FF@0.12: 아이콘 22² @(12,13)(행-로컬) + '먹기' 16px @(46,12)(행-로컬).
    ///   클릭 → ConsumableSystem.UseItem(개방 슬롯 item) — 공개 섭취 진입점(Food 카테고리에서 private
    ///   ConsumeFood 발화) → 발화 후 창 닫기 + 인벤 갱신 훅.
    ///  '독뿌리기' 행 262×48 r6 @(9,95) fill #FFFFFF@0.04(무채움 — 기존 패밀리 비활성 어휘 규약, §6):
    ///   아이콘 22²(#B7C79C 스트로크 — 독 연두 절차 근사) + '독뿌리기' 16px @(46,12).
    ///   클릭(활성 시) → PoisonSelectWindowUTK.Open(anchorScreenPos, poisonSlotIndex =>
    ///   PoisonFoodSystem.ApplyPoisonToSlot(slotIndex, poisonSlotIndex, out var err)) — [270차 D2] 구 직접
    ///   호출부 폐지, 거부 로그 어휘 유지. 선택창 개방 시 UTKWindowManager 단독 배타가 본 창을 정리
    ///   (CoGroup null 규약)하므로 성공 후 인벤 갱신 훅만 수행.
    ///  독뿌리기 비활성(독약 0개 또는 재독 — id에 _poisoned) = 라벨 #8B949E + 클릭 무시(기존 판정 규약 재사용).
    ///  아이콘 22²는 원장 벡터 전사 금지 — 기존 절차 아이콘/글리프 어휘로 근사(§6, 264차 원형창 선례).
    ///
    /// [창 닫기] 닫기 버튼 신설 금지 — ESC 스택(UTKWindowManager — Show 시 배타 등록) 단일 수단.
    ///  구 원형 닫기버튼과 음식명 라벨(중앙 정보칩 내)은 366:2 원장에 없으므로 폐지.
    ///  대상이 월드 오브젝트가 아니므로 자동닫기 폴링(SoldierInteractUTK 200ms PollTick)은 불요(기존 규약).
    ///
    /// [등배수 디자인공간] PoisonSelectWindowUTK 동일 — 창 박스=280×152×k(k=min(rootW/1920,rootH/1080)),
    ///  내부 raw px + FigmaCanvasLayout.ApplyDesignSpace 단일 경로(scale=k + transformOrigin(0,0)) —
    ///  X/Y 독립 스케일 절대 금지. 배치 = 개방 시 전달받은 우클릭 슬롯 인근 스크린 좌표 앵커 중심, 화면 경계 8px 클램프.
    ///
    /// [규약] UnityEngine.Debug / IStyle 4면 개별 속성 / IMGUI(GUI.xxx) 금지 / §4·366:2 토큰 외 색·문자열
    /// 발명 금지(원장 미정의 텍스트색은 기존 패밀리 어휘 #F0F6FC/#8B949E 규약 확정 — §6, PoisonSelectWindowUTK 선례).
    /// </summary>
    public class PoisonFoodWindowUTK : UTKWindowBase
    {
        // ===== 싱글턴 / 팩토리 =====
        private static PoisonFoodWindowUTK _instance;
        public static PoisonFoodWindowUTK Instance => _instance;

        public static void Ensure()
        {
            if (_instance == null)
                _instance = new PoisonFoodWindowUTK();
        }

        /// <summary>음식 상호작용 창 열기 — 정적 진입점(인벤 음식 우클릭 경유).
        /// anchorScreenPos = 우클릭 슬롯 중심의 스크린 좌표(GUIUtility.GUIToScreenPoint 계열 — y 상승 좌표계).</summary>
        public static void Open(PlayerInventory.ItemSlot slot, Vector2 anchorScreenPos)
        {
            if (slot == null || slot.item == null) return;
            Ensure();
            _instance.OpenForSlot(slot, anchorScreenPos);
        }

        // ===== 설정 — 366:2 실측치(docs/270_CRAFT_FIGMA_SPEC.md §4) =====
        private const float WinW = 280f;                  // 366:2 본체 280×152
        private const float WinH = 152f;
        private const float WinRadius = 12f;              // r12

        // ── 제목 '음식' 13px @(21,13) ──
        private const float TitleX = 21f;
        private const float TitleY = 13f;
        private const float TitleSize = 13f;

        // ── 액션 행 2개 262×48 r6(창-로컬) — 아이콘 22² @(12,13)·라벨 16px @(46,12)는 행-로컬 ──
        private const float RowW = 262f;
        private const float RowH = 48f;
        private const float RowRadius = 6f;               // r6
        private const float EatRowX = 9f;                 // '먹기' 행 @(9,43) fill #58A6FF@0.12
        private const float EatRowY = 43f;
        private const float PoisonRowX = 9f;              // '독뿌리기' 행 @(9,95) 무채움(#FFFFFF@0.04)
        private const float PoisonRowY = 95f;
        private const float RowIconSize = 22f;            // 아이콘 22² — 행-로컬 @(12,13)
        private const float RowIconX = 12f;
        private const float RowIconY = 13f;
        private const float RowLabelX = 46f;              // 라벨 16px @(46,12) — 행-로컬
        private const float RowLabelY = 12f;
        private const float RowLabelSize = 16f;

        // ===== 문장 원장(§4 전수 — 이 외 발명 금지) =====
        private const string TitleText = "음식";
        private const string EatRowLabel = "먹기";
        private const string PoisonRowLabel = "독뿌리기";
        private const string PoisonedIdSuffix = "_poisoned";   // 독 든 음식 id 마커(공유 계약)

        // ===== 색 — 366:2 실측치(임의색 금지) =====
        private static readonly Color WindowFill = new Color32(0x16, 0x1B, 0x22, 240);      // #161B22@0.94
        private static readonly Color WindowStroke = new Color32(0x6B, 0x7D, 0x91, 97);     // #6B7D91@0.38
        private static readonly Color EatRowFill = new Color32(0x58, 0xA6, 0xFF, 31);       // #58A6FF@0.12
        private static readonly Color PoisonRowFill = new Color32(0xFF, 0xFF, 0xFF, 10);    // #FFFFFF@0.04 — 무채움 행(패밀리 비활성 어휘)
        private static readonly Color PoisonAccent = new Color32(0xB7, 0xC7, 0x9C, 0xFF);   // #B7C79C — 독뿌리기 아이콘 스트로크(독 연두)
        // 원장 미인코딩 텍스트색 — 기존 패밀리 어휘 규약 확정(§6, PoisonSelectWindowUTK 선례)
        private static readonly Color TextMain = new Color32(0xF0, 0xF6, 0xFC, 0xFF);       // #F0F6FC
        private static readonly Color TextSub = new Color32(0x8B, 0x94, 0x9E, 0xFF);        // #8B949E — 독뿌리기 비활성 라벨

        // ===== 상태 =====
        private PlayerInventory.ItemSlot _slot;   // 대상 음식 슬롯(우클릭 지점 — 섭취/독뿌리기 대상)
        private Vector2 _anchorScreenPos;         // 개방 시 전달된 슬롯 중심 스크린 좌표(y 상승) — 배치 앵커
        private bool? _poisonEnabled;             // 마지막 렌더 독뿌리기 활성 플래그(null=미렌더 — 첫 갱신 무조건 기입)

        // ===== UI 참조 =====
        private readonly VisualElement _designSpace;   // raw 280×152 + scale=k(ApplyDesignSpace 단일 경로)
        private Label _poisonRowLabel;                 // '독뿌리기' 16px — 활성/비활성 2상태 라벨

        private PoisonFoodWindowUTK() : base("음식 상호작용", new Vector2(WinW, WinH), UTKWindowChrome.Frameless)
        {
            // 창 박스 = 366:2 본체 280×152 r12 — fill #161B22@0.94 + stroke #6B7D91@0.38 w1.
            //   크기/위치는 ApplyWindowFit가 Figma rect×k로 재기입한다(수동 스케일 경로 없음).
            style.backgroundColor = new StyleColor(WindowFill);
            UTKTheme.ApplyElementBorder(this, WindowStroke, 1f);
            UTKTheme.ApplyRadius(this, WinRadius);
            DisableWindowShadow();   // Figma 프레임 drop shadow 없음 — rim 음각 off(PoisonSelectWindowUTK 선례)

            // Frameless — 타이틀바 없음. 닫기 = ESC 스택(UTKWindowManager) 단일 수단(닫기 버튼 신설 금지).
            _content.style.display = DisplayStyle.None;

            // designSpace — 366:2 본체 raw 280×152 + scale=k + transformOrigin(0,0)
            //   (FigmaCanvasLayout.ApplyDesignSpace 단일 경로 — X/Y 독립 스케일 없음).
            _designSpace = new VisualElement { name = "PoisonFoodView" };
            _designSpace.style.position = Position.Absolute;
            _designSpace.style.left = 0f;
            _designSpace.style.top = 0f;
            _designSpace.style.width = WinW;
            _designSpace.style.height = WinH;
            Add(_designSpace);

            BuildTitle();
            BuildEatRow();
            BuildPoisonRow();

            RegisterCallback<GeometryChangedEvent>(OnWindowGeometryChanged);   // 루트 리사이즈 재적용

            ApplyUIToolkitFont(this);

            style.display = DisplayStyle.None;
        }

        // =====================================================================
        //  Figma 366:2 요소 빌드 (designSpace 내부 raw px 절대 배치)
        // =====================================================================

        /// <summary>제목 '음식' 13px @(21,13) — 원장 미인코딩 텍스트색은 패밀리 주색 어휘(§6).</summary>
        private void BuildTitle()
        {
            var title = new Label(TitleText);
            title.name = "FoodWindowTitle";
            title.style.position = Position.Absolute;
            title.style.left = TitleX;
            title.style.top = TitleY;
            title.style.fontSize = TitleSize;
            title.style.color = new StyleColor(TextMain);
            title.style.whiteSpace = WhiteSpace.NoWrap;
            title.pickingMode = PickingMode.Ignore;
            _designSpace.Add(title);
        }

        /// <summary>'먹기' 행 262×48 r6 @(9,43) fill #58A6FF@0.12 — 아이콘 22²(행-로컬 @(12,13), 절차 근사) +
        ///  '먹기' 16px(행-로컬 @(46,12)). 클릭 → ConsumableSystem.UseItem(개방 슬롯 item) 공개 섭취 진입점
        ///  발화 → 발화 후 창 닫기 + 인벤 갱신 훅.</summary>
        private void BuildEatRow()
        {
            var row = new VisualElement { name = "Row-Eat" };
            row.style.position = Position.Absolute;
            row.style.left = EatRowX;
            row.style.top = EatRowY;
            row.style.width = RowW;
            row.style.height = RowH;
            row.style.backgroundColor = new StyleColor(EatRowFill);   // #58A6FF@0.12 — 366:5
            UTKTheme.ApplyRadius(row, RowRadius);                     // r6
            _designSpace.Add(row);

            BuildSpoonIcon(row);

            var label = new Label(EatRowLabel);
            label.name = "EatLabel";
            label.style.position = Position.Absolute;
            label.style.left = RowLabelX;
            label.style.top = RowLabelY;
            label.style.fontSize = RowLabelSize;
            label.style.color = new StyleColor(TextMain);
            label.style.whiteSpace = WhiteSpace.NoWrap;
            label.pickingMode = PickingMode.Ignore;
            row.Add(label);

            row.RegisterCallback<PointerDownEvent>(OnEatRowClicked);
        }

        /// <summary>'독뿌리기' 행 262×48 r6 @(9,95) fill #FFFFFF@0.04(무채움) — 아이콘 22²(#B7C79C 스트로크,
        ///  절차 근사) + '독뿌리기' 16px(행-로컬 @(46,12)). 런타임 적응: 활성/비활성 라벨색 전환은
        ///  RefreshPoisonRow 담당(비활성 = #8B949E + 클릭 무시 — 기존 판정 규약 재사용). 호버 토큰은
        ///  366:2 원장에 없으므로 별도 hover 색 미지정(토큰 발명 방지).</summary>
        private void BuildPoisonRow()
        {
            var row = new VisualElement { name = "Row-Poison" };
            row.style.position = Position.Absolute;
            row.style.left = PoisonRowX;
            row.style.top = PoisonRowY;
            row.style.width = RowW;
            row.style.height = RowH;
            row.style.backgroundColor = new StyleColor(PoisonRowFill);   // #FFFFFF@0.04 — 무채움
            UTKTheme.ApplyRadius(row, RowRadius);                        // r6
            _designSpace.Add(row);

            BuildBottleIcon(row);

            _poisonRowLabel = new Label(PoisonRowLabel);
            _poisonRowLabel.name = "PoisonLabel";
            _poisonRowLabel.style.position = Position.Absolute;
            _poisonRowLabel.style.left = RowLabelX;
            _poisonRowLabel.style.top = RowLabelY;
            _poisonRowLabel.style.fontSize = RowLabelSize;
            _poisonRowLabel.style.color = new StyleColor(TextMain);
            _poisonRowLabel.style.whiteSpace = WhiteSpace.NoWrap;
            _poisonRowLabel.pickingMode = PickingMode.Ignore;
            row.Add(_poisonRowLabel);

            row.RegisterCallback<PointerDownEvent>(OnPoisonRowClicked);
        }

        /// <summary>먹기 아이콘 22² — 원장 벡터 전사 금지 → 스푼 절차 근사(사발 r6 스트로크 + 손잡이 fill,
        ///  패밀리 주색 어휘). 264차 원형창 '절차 근사, 벡터 전사 금지' 선례.</summary>
        private static void BuildSpoonIcon(VisualElement row)
        {
            var icon = new VisualElement { name = "EatIcon" };
            icon.style.position = Position.Absolute;
            icon.style.left = RowIconX;
            icon.style.top = RowIconY;
            icon.style.width = RowIconSize;
            icon.style.height = RowIconSize;
            icon.pickingMode = PickingMode.Ignore;
            row.Add(icon);

            var bowl = new VisualElement { name = "EatIconBowl" };       // 사발 12×12 r6 스트로크
            bowl.style.position = Position.Absolute;
            bowl.style.left = 5f;
            bowl.style.top = 2f;
            bowl.style.width = 12f;
            bowl.style.height = 12f;
            UTKTheme.ApplyElementBorder(bowl, TextMain, 1f);
            UTKTheme.ApplyRadius(bowl, 6f);
            icon.Add(bowl);

            var stem = new VisualElement { name = "EatIconStem" };       // 손잡이 2×8 fill
            stem.style.position = Position.Absolute;
            stem.style.left = 10f;
            stem.style.top = 14f;
            stem.style.width = 2f;
            stem.style.height = 8f;
            stem.style.backgroundColor = new StyleColor(TextMain);
            icon.Add(stem);
        }

        /// <summary>독뿌리기 아이콘 22² — 원장 벡터 전사 금지 → 독병 절차 근사(병목+병체 스트로크,
        ///  #B7C79C 독 연두 액센트 — 366:8 토큰). 264차 원형창 '절차 근사, 벡터 전사 금지' 선례.</summary>
        private static void BuildBottleIcon(VisualElement row)
        {
            var icon = new VisualElement { name = "PoisonIcon" };
            icon.style.position = Position.Absolute;
            icon.style.left = RowIconX;
            icon.style.top = RowIconY;
            icon.style.width = RowIconSize;
            icon.style.height = RowIconSize;
            icon.pickingMode = PickingMode.Ignore;
            row.Add(icon);

            var neck = new VisualElement { name = "PoisonIconNeck" };    // 병목 6×7 스트로크
            neck.style.position = Position.Absolute;
            neck.style.left = 8f;
            neck.style.top = 1f;
            neck.style.width = 6f;
            neck.style.height = 7f;
            UTKTheme.ApplyElementBorder(neck, PoisonAccent, 1f);
            icon.Add(neck);

            var body = new VisualElement { name = "PoisonIconBody" };    // 병체 14×13 r3 스트로크
            body.style.position = Position.Absolute;
            body.style.left = 4f;
            body.style.top = 8f;
            body.style.width = 14f;
            body.style.height = 13f;
            UTKTheme.ApplyElementBorder(body, PoisonAccent, 1f);
            UTKTheme.ApplyRadius(body, 3f);
            icon.Add(body);
        }

        // =====================================================================
        //  생명주기
        // =====================================================================

        /// <summary>대상 슬롯 지정 후 열기 — 이미 열려있으면 대상/앵커만 교체.</summary>
        public void OpenForSlot(PlayerInventory.ItemSlot slot, Vector2 anchorScreenPos)
        {
            if (slot == null || slot.item == null) return;
            _slot = slot;
            _anchorScreenPos = anchorScreenPos;
            _poisonEnabled = null;   // 재개방 — 독뿌리기 활성 상태 강제 재렌더(대상 교체 시 판정 변화 반영)
            if (IsOpen)
            {
                // 다른 슬롯으로 대상 교체 — UI 즉시 갱신 (base.Show는 IsOpen 시 no-op)
                RefreshPoisonRow();
                ApplyWindowFit();
            }
            Show();
        }

        public override void Show()
        {
            bool wasOpen = IsOpen;
            base.Show();   // UTKWindowManager 배타 등록(Show 경유 — CoGroup null = 단독 배타)
            if (wasOpen) return;

            var root = UIToolkitBootstrap.UIRoot;
            if (root != null && parent == null)
                root.Add(this);
            else if (root == null)
            {
                // 개방 실패 경로 선심 — UIRoot 미부트 시 창이 계층에 부착 불가(무음 표시 실패) — 1행 경고.
                Debug.LogWarning("[PoisonFoodWindowUTK] 개방 실패 — UIToolkitBootstrap.UIRoot null(창 미부착)");
            }

            RefreshPoisonRow();
            // 등배수 피트 — 개방 즉시 + 지연 재적용(16/120/400ms — PoisonSelectWindowUTK 선례, 부착 초 레이아웃 미확정 대비).
            ApplyWindowFit();
            schedule.Execute(ApplyWindowFit).StartingIn(16);
            schedule.Execute(ApplyWindowFit).StartingIn(120);
            schedule.Execute(ApplyWindowFit).StartingIn(400);
            Debug.Log("[PoisonFoodWindowUTK] 음식 상호작용 창 열림: " +
                      (_slot != null && _slot.item != null ? _slot.item.displayName : "(슬롯 없음)"));
        }

        public override void Hide()
        {
            base.Hide();
            _slot = null;   // 창 닫힘 — 대상 해제(재개방 시 Open 경유 재지정)
            Debug.Log("[PoisonFoodWindowUTK] 음식 상호작용 창 닫힘");
        }

        // =====================================================================
        //  표시 갱신
        // =====================================================================

        /// <summary>독뿌리기 행 활성/비활성 라벨 렌더 — 기존 판정 규약 재사용:
        ///  활성 = PoisonFoodSystem.CountPoisonPotions()>0 && 슬롯 아이템 id에 "_poisoned" 없음(재독 방지).
        ///  활성 = 라벨 #F0F6FC / 비활성 = 라벨 #8B949E(행 fill 무채움 유지 — 클릭 무시는 동작부 가드).</summary>
        private void RefreshPoisonRow()
        {
            if (_poisonRowLabel == null) return;

            bool poisoned = _slot != null && _slot.item != null &&
                            !string.IsNullOrEmpty(_slot.item.id) && _slot.item.id.Contains(PoisonedIdSuffix);
            bool active = PoisonFoodSystem.CountPoisonPotions() > 0 && !poisoned;

            if (_poisonEnabled.HasValue && _poisonEnabled.Value == active) return;   // 동일 상태 중복 기입 없음
            _poisonEnabled = active;
            _poisonRowLabel.style.color = new StyleColor(active ? TextMain : TextSub);
        }

        // =====================================================================
        //  동작
        // =====================================================================

        /// <summary>'먹기' 행 클릭 — ConsumableSystem.UseItem(개방 슬롯 item) 공개 섭취 진입점 발화
        ///  (Food 카테고리에서 private ConsumeFood 발화 — Core.Data static 공유 계약). 발화 후 창 닫기 +
        ///  인벤 갱신 훅(InventoryWindow.RefreshInventory).</summary>
        private void OnEatRowClicked(PointerDownEvent evt)
        {
            // 가드 — 슬롯 무효/빈 슬롯 무시 + 음식 전용창 계약(비음식 카테고리 클릭 무시)
            if (_slot == null || _slot.item == null) return;
            if (_slot.item.category != PlayerInventory.ItemCategory.Food) return;

            ConsumableSystem.UseItem(_slot.item);
            Debug.Log("[PoisonFood] 먹기 섭취 발화 — " + _slot.item.displayName);

            // 발화 완료 = 섭취 성공 경로 규약(void 진입점 — 성공 판정 분리 없음) → 창 닫기 + 인벤 갱신 훅
            //  (Unity 파괴 객체 판정은 ?. 대신 명시 null 비교 — fake-null 방지)
            Close();
            if (InventoryWindow.Instance != null)
                InventoryWindow.Instance.RefreshInventory();
        }

        /// <summary>'독뿌리기' 행 클릭(활성 시) — [270차 D2] 독약 선택 창(367:2) 연결.
        ///  구 직접 호출부(ApplyPoisonToSlot(slotIndex, out))는 폐지 — PoisonSelectWindowUTK.Open에
        ///  슬롯 인덱스 클로저로 Core 규약 2인자 시그니처 ApplyPoisonToSlot(slotIndex, poisonSlotIndex, out)
        ///  위임(거부 로그 어휘 유지). 선택창 개방 자체가 UTKWindowManager 단독 배타로 본 창을 정리
        ///  (CoGroup null 규약 — Show 경유)하므로 성공 후 인벤 갱신 훅만 수행.</summary>
        private void OnPoisonRowClicked(PointerDownEvent evt)
        {
            // 가드 — 슬롯 무효/빈 슬롯 무시 + 비활성 상태 클릭 무시(재독 방지 — ApplyPoisonToSlot 이중 방어)
            if (_slot == null || _slot.item == null) return;
            if (!_poisonEnabled.HasValue || !_poisonEnabled.Value) return;

            // 슬롯 인덱스 해석 — 참조 동일성 스캔(개방 후 슬롯 이동에도 안전, GetAllSlots 라이브 배열 규약)
            int slotIndex = -1;
            var slots = PlayerInventory.Instance != null ? PlayerInventory.Instance.GetAllSlots() : null;
            if (slots != null)
            {
                for (int i = 0; i < slots.Length; i++)
                {
                    if (ReferenceEquals(slots[i], _slot)) { slotIndex = i; break; }
                }
            }
            if (slotIndex < 0) { Debug.Log("[PoisonFood] 독뿌리기 거부 — 슬롯 참조 상실(개방 후 인벤 변동)"); return; }

            // [270차 D2] 독뿌리기 → 독약 선택 창(367:2) — 선택 확정 콜백에서 Core 규약 발화
            PoisonSelectWindowUTK.Open(_anchorScreenPos, poisonSlotIndex =>
            {
                if (!PoisonFoodSystem.ApplyPoisonToSlot(slotIndex, poisonSlotIndex, out var applyError))
                {
                    Debug.Log($"[PoisonFood] 독뿌리기 거부 — {applyError}");
                    return;
                }

                // 성공 — 인벤 갱신 훅(본 창은 선택창 개방 시 단독 배타로 이미 정리 — Close 재호출 불요)
                if (InventoryWindow.Instance != null)
                    InventoryWindow.Instance.RefreshInventory();
            });
        }

        // ===== 등배수 디자인공간 — 균일 k + 우클릭 슬롯 앵커 배치 (PoisonSelectWindowUTK.ApplyWindowFit 선례) =====

        private void OnWindowGeometryChanged(GeometryChangedEvent evt) => ApplyWindowFit();

        /// <summary>
        /// 창 박스 = 280×152 × k(k=min(rootW/1920, rootH/1080)), designSpace는 raw 유지 + scale=k.
        /// 적용은 FigmaCanvasLayout.ApplyDesignSpace 단일 경로 — X/Y 독립 스케일 절대 금지.
        /// 배치 = 개방 시 전달받은 우클릭 슬롯 중심 앵커 단일 경로 — 스크린 좌표(y 상승)를 UI 패널 좌표(y 하강)로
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

            // 스크린 좌표(y 상승) → UI 패널 좌표(y 하강) 변환 — PoisonSelectWindowUTK 앵커 환산 동일
            float scale = root.worldBound.width / (float)Screen.width;
            if (scale <= 0f) scale = 1f;
            float px = _anchorScreenPos.x * scale;
            float py = root.worldBound.height - _anchorScreenPos.y * scale;

            float winW = resolvedStyle.width > 0f ? resolvedStyle.width : WinW * k;
            float winH = resolvedStyle.height > 0f ? resolvedStyle.height : WinH * k;

            // 창 중심 = 앵커(우클릭 슬롯 인근) — 화면 경계 클램프(8px 여백 — 패밀리 동일)
            float left = Mathf.Clamp(px - winW * 0.5f, 8f, Mathf.Max(8f, root.worldBound.width - winW - 8f));
            float top = Mathf.Clamp(py - winH * 0.5f, 8f, Mathf.Max(8f, root.worldBound.height - winH - 8f));

            // 화면 px → 캔버스 좌표 환산(x×k = 화면 px) — 창 박스=rect×k 균일 계약 유지.
            var placed = new Rect(left / k, top / k, WinW, WinH);
            FigmaCanvasLayout.ApplyDesignSpace(this, _designSpace, placed, root);
        }
    }
}
