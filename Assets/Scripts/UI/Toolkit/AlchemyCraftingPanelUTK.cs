// [259차] 물약제작 패널 창 — CookingWindowUTK(Figma 64:2) 골격 복제·각색, Figma 64:337(BREWING) 진실원.
// 스펙: docs/259_CRAFT_PANEL_SPEC.md §1 공통 진실치 / §2 물약 델타 / §3 데이터 매핑·부록 탭 키워드.
// 좌표/색 전수 원장: docs/figma_truth_259/digest_64_337.txt (물약 300행).
//
// [259차 변형 델타 — 요리 64:2와 다른 값(digest 우선)]
//   · 탭 6개(전체/공격성/회복성/마약성/정신성/물리성) — 활성 폭 70 / 비활성 72.4 / 라벨 fs14.4/700 /
//     컨테이너 h36.2(요리 108.6/111/15.6/37.2 대체, digest 64:23-33). 탭 간격 4.8(70+5×72.4+5×4.8=456 진실).
//   · 문구: 물약 제작/BREWING · 연금 레시피 슬롯 · 제조 성공 확률 · 제조 가능한 물약 목록 ·
//     물약 제조하기 (BREW) · 물약 성분 및 제조 정보 · 물약 정보/POTIONS · 연금술 재료/REAGENTS.
//   · 스토리지 배지 '보유 연금술 재료'(digest 64:188 — 스펙 §1 '보유 재료 리스트'는 63:5 혼용 표기, 전수 원장 우선).
//   · 지오메트리: Combination y 152.4→151(캔버스 235) / RecipeList y 386.4→385 h 420.2(캔버스 469) /
//     Divider top 366→365(캔버스 449) / 성공률 행 섹션 로컬 157(캔버스 392) / 스크롤 h 393.6(캔버스 496).
//   · [270차 Phase C] 스탯그리드(64:154-162) 폐지 — 서술형 설명 1건 + 효과 키워드 강조색 #58A6FF(CraftDescriptionHighlighter)로 전환(사용자 지시가 원장에 우선).
//   · 레시피 행 부제 = 효과 텍스트 실데이터 / 우측 배지 "LV. —" 슬롯(연금술 레벨 데이터 부재 — 위조 금지 D7).
//
// [259차 §3 데이터·로직 — AlchemyBenchUTK 체인 승계(재구현 금지)]
//   · 레시피 = HerbComboDatabase.AllCombos(82조합: 재료2+결과물+효과) + DrugDatabase 단계(단계 10 제외 —
//     미정의 희귀 재료, 벤치 Recipes 체인 준용). 요리 RecipeCatalog 의존 없음.
//   · 재료 번역 = HerbIdTranslation 단일 소스(DB↔인벤 약초 + exact-id passthrough), 재고 = GetItemCount/RemoveItem.
//   · 제작 = 조합 CraftingHelper.CraftAlchemy(h1,h2)(성공률 롤·내부 소비) / 마약 TryCraftDrug 체인(확정).
//   · 성공률 라벨 = CraftingHelper.ComputeFinalCraftChance(baseSuccessRate=60) 코드 진실치
//     (Figma '100%' 목업은 무시 — [144차] A7 선례).
//   · 탭 필터 = 스펙 부록 키워드 매핑(문자열 그대로 — 임의 발명 금지). 판정 텍스트 = ResultId+결과명+효과
//     (부록 'resultId 기준' — 조합 resultId는 재료쌍 코드("A1_H2")라 §3 본문 '효과 텍스트' 병합 없이는 판정 불가).
//     미매칭 레시피는 '전체'에만 표시.
//   · [정직 기록] CraftingWindowUTK 고유 프리셋/즐겨찾기/RecipeDiscoverySystem은 피그마 패널 설계에 없어 미이식(§3).
#pragma warning disable 114
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.Core;            // PlayerInventory, CraftingHelper, DrugEffectSystem
using ProjectName.UI;              // ItemIconDatabase

namespace ProjectName.UI.Toolkit
{
    /// <summary>
    /// UI Toolkit — 물약 제작 패널 창 (Figma 64:337 crafting-panel 물약 변형, [259차] 신설).
    ///
    /// [기능 — Figma 3-slot flow]
    ///   ① 상단: 재료 슬롯 3개(재료 1/2/3) + 흐름 화살표(→) + 결과 미리보기 슬롯.
    ///   ② 성공률 라벨: 배치 멀티셋 == 레시피 MatIds 매칭 시 ComputeFinalCraftChance(60) 값.
    ///   ③ 좌측: 레시피 목록(전체/공격성/회복성/마약성/정신성/물리성 탭) — 클릭 시 고스트 프리뷰 + 상세 표시.
    ///   ④ 우측: 연금 재료(인벤 약초) 그리드 — 우클릭 배치, 슬롯 우클릭 해제, 좌클릭 상세.
    ///   ⑤ BREW: 조합 = CraftingHelper.CraftAlchemy(성공률 롤) / 마약 = TryCraftDrug 체인(확정).
    ///   [AlchPanel] 로그.
    ///
    /// 300ms 폴링 갱신 (재료 수량 반영).
    /// </summary>
    public class AlchemyCraftingPanelUTK : UTKWindowBase
    {
        // ===== 싱글턴 / 팩토리 =====
        private static AlchemyCraftingPanelUTK _instance;
        public static AlchemyCraftingPanelUTK Instance => _instance;

        /// <summary>팩토리 — 멱등.</summary>
        public static void Ensure()
        {
            if (_instance != null) return;
            _instance = new AlchemyCraftingPanelUTK();
        }

        /// <summary>물약 제작 패널 열기(팩토리 겸용).</summary>
        public static void Open()
        {
            Ensure();
            _instance.Show();
        }

        /// <summary>닫혀있으면 열고, 열려있으면 닫음.</summary>
        public static void Toggle()
        {
            if (_instance != null && _instance.IsOpen) { _instance.Close(); return; }
            Ensure();
            _instance.Show();
        }

        // ===== 설정 =====
        // Verified saved Figma frame 64:337 (crafting-panel 물약/BREWING 변형), in 1920x1080 canvas pixels.
        // The three panel rectangles are sibling VisualElements inside this one transaction owner.
        public static readonly Rect FigmaBounds = new Rect(144f, 84f, 1632f, 912f);
        public static readonly Rect CraftingPanelBounds = new Rect(144f, 84f, 504f, 912f);
        public static readonly Rect DetailPanelBounds = new Rect(672f, 84f, 576f, 912f);
        public static readonly Rect StoragePanelBounds = new Rect(1272f, 84f, 504f, 912f);
        private const float SlotSize = 76.8f;
        // ── [243차] 셀 내부 진실원 상수화(Figma 64:36/64:38/64:41/64:58 — 64:337 동형) — 테스트 단정용 ──
        private const float InputSlotIconSize = 76.8f;     // [255차 P4-ICON 후속] 입력셀(SlotSize 76.8) 아이콘 = 셀 크기 — 꽉 참 완성(구 33.6 대체, 인셋 0 합동)
        private const float InputSlotIconInset = 0f;       // [255차 P4-ICON] 입력셀 아이콘 인셋 0 — 셀 꽉 참(구 21.6 중앙 대체)
        private const float CountTopInset = 55.2f;         // 64:41 Count top 55.2
        private const float ResultSlotIconSize = 91.2f;    // [255차 P4-ICON 후속] 결과셀(91.2) 아이콘 = 셀 크기 — 꽉 참 완성(구 43.2 대체, 인셋 0 합동)
        private const float ResultSlotIconInset = 0f;      // [255차 P4-ICON] 결과셀 아이콘 인셋 0 — 셀 꽉 참(구 24 중앙 대체)

        // ── [수리] 슬롯 셀 스킨 3종 진실원(Figma 64:36 입력·64:58 결과·64:199 스토리지 — 64:337 동형) ──
        private static readonly Color SlotCellFill = new Color(0x21 / 255f, 0x26 / 255f, 0x2D / 255f, 0.6f);      // 64:36/64:199 셀 fill
        private static readonly Color ResultCellFill = new Color(0x30 / 255f, 0x36 / 255f, 0x3D / 255f, 0.8f);   // 64:58 결과셀 fill
        private const float StorageCellIconSize = 81.6f;    // [255차 P4-ICON 후속] 스토리지 셀(81.6) 아이콘 = 셀 크기 — 꽉 참 완성(구 38.4 대체, 인셋 0 합동)
        private const float StorageCellIconInset = 0f;      // [255차 P4-ICON] 스토리지 셀 아이콘 인셋 0 — 셀 꽉 참(구 21.6 중앙 대체)
        private const float CountRightInset = 7f;           // 64:41/47/53 Count 우측 인셋 6.8~7.2 → ≈7

        // ── [244차] 레시피 행 슬롯(64:72) 내부 진실원 — 테스트 단정용 상수화(64:337 행 동형) ──
        private static readonly Color RecipeRowCellFill = new Color(0x21 / 255f, 0x26 / 255f, 0x2D / 255f, 0.6f);   // #21262D@0.6 — 64:72 셀 프레임 fill
        private const float RecipeRowCellIconSize = 52.8f;  // [255차 P4-ICON 후속] 64:72 레시피 행 셀(52.8) 아이콘 = 셀 크기 — 꽉 참 완성(구 24 대체, 인셋 0 합동)
        private const float RecipeRowCellIconInset = 0f;    // [255차 P4-ICON] 64:72 아이콘 인셋 0 — 셀 꽉 참(구 14.4 중앙 대체)
        public const int StoragePlaceholderCount = 25;
        private const int StorageGridColumns = 5;
        private const long RefreshMs = 300L;
        private const float InnerLeft = 24f;
        private const float InnerWidth = 456f;
        private static readonly Rect HeaderLocalBounds = new Rect(24f, 24f, 456f, 52.8f);
        // [수리] 64:112 Detail PanelHeader w=528(24,24,528,52.8) — 공용 456과 Δ72(상세 패널 576폭 전용).
        private static readonly Rect DetailHeaderLocalBounds = new Rect(24f, 24f, 528f, 52.8f);
        // ── [259차 §1] 64:337 물약 진실치(캔버스 → 패널 로컬 = 캔버스 −(144,84)) ──
        private static readonly Rect TabsLocalBounds = new Rect(24f, 96f, 456f, 36.2f);           // 64:23 TabContainer (168,180) 456×36.2 — 물약 h36.2(요리 37.2 대체)
        private static readonly Rect CombinationLocalBounds = new Rect(24f, 151f, 456f, 194.4f);  // 64:34 CombinationSection (168,235) — 요리 152.4 대체
        private static readonly Rect RecipeLocalBounds = new Rect(24f, 385f, 456f, 420.2f);       // 64:64 RecipeListSection (168,469) 456×420.2 — 요리 386.4/419.2 대체
        // [144차 P2-COOK C20 선례] 64:97 CraftFooter (24,825,456,63.2).
        private static readonly Rect FooterLocalBounds = new Rect(24f, 825f, 456f, 63.2f);
        private static readonly Rect DetailNameLocalBounds = new Rect(24f, 96f, 528f, 75.6f);        // 64:119 ItemNameSection (696,180)
        private static readonly Rect DetailImageLocalBounds = new Rect(24f, 190.8f, 528f, 384f);     // 64:127 ItemImageSection (696,275)
        private static readonly Rect DetailDescriptionLocalBounds = new Rect(24f, 594f, 528f, 294f); // 64:152 DescriptionSection (696,678)
        private static readonly Rect StorageStatsLocalBounds = new Rect(24f, 96f, 456f, 24.6f);      // 64:185 StorageStats (1296,180)
        // [270차 Phase A1] 스펙 §1 분류 칩 — 창별 규약(물약): 칩1 '재료' = 기존 필터 로직 그대로(262차 Phase D 전 아이템 표시 연속) /
        // 칩2 '물약' = 결과 카테고리 Potion+Drug. 진실원(지오메트리/색)은 CraftBenchBaseUTK.StorageChip* 단일소스.
        private const string StorageChipPrimaryLabel = "재료";
        private const string StorageChipSecondaryLabel = "물약";
        private static readonly PlayerInventory.ItemCategory[] StorageChipSecondaryCategories =
            { PlayerInventory.ItemCategory.Potion, PlayerInventory.ItemCategory.Drug };
        private static readonly Rect StorageGridLocalBounds = new Rect(24f, 139.8f, 456f, 537.6f);   // 64:189 StorageGrid (1296,224)
        private static readonly Rect StorageFooterLocalBounds = new Rect(24f, 696.6f, 456f, 56f);    // 64:294 StorageFooter (1296,781)
        // ── [259차 §2] 물약 탭 기하 진실원(digest 64:23-33) — 활성 70 / 비활성 72.4 / 라벨 fs14.4 / h36.2 ──
        private const float TabActiveWidth = 70f;
        private const float TabInactiveWidth = 72.4f;
        private const float TabHeight = 36.2f;
        private const float TabLabelFontSize = 14.4f;
        // [259차 §3] 성공률 코드 진실치 — CraftingHelper.CraftAlchemy baseSuccessRate=60(실측).
        private const int AlchemyBaseSuccessRate = 60;

        // ===== 레시피 탭 필터 =====
        private enum RecipeTab { All, Attack, Recovery, Drug, Mental, Physical }

        /// <summary>[259차 §3] 레시피 행 모델 — HerbComboDatabase 조합(재료 2)+DrugDatabase 단계(재료 2~3).
        /// 요리 RecipeCatalog.RecipeDef 대체 — 명시 MatIds(인벤 약초 id 번역본)로 멀티셋 매칭한다.</summary>
        private sealed class AlchRecipeRow
        {
            public string ResultId;      // 조합 = DB 키 원문("A1_H2" — CraftAlchemy 위임용) / 마약 = "drug_01"
            public string ResultName;
            public string[] MatIds;      // 인벤 약초 id(번역/passthrough — 벤치 체인 준용)
            public string Effect;        // 부가 효과(조합 = effect / 마약 = Description·중독성) — 행 부제·StatRow 실데이터
            public string Description;   // 상세 설명(조합 = description / 마약 = Description)
            public bool IsDrug;
            public ItemRarity Rarity = ItemRarity.Common;
        }

        // ===== 상태 =====
        private readonly PlayerInventory.ItemData[] _slots = new PlayerInventory.ItemData[3];
        private RecipeTab _tab = RecipeTab.All;
        private List<AlchRecipeRow> _recipes;               // [259차 §3] 동적 재구축(번역/passthrough는 인벤 상태 의존 — 벤치 Recipes getter 준용)
        private AlchRecipeRow _selectedRecipe;
        // ── [246차 선례] 고스트 프리뷰 상태 — 좌클릭=보기/설명 · 우클릭=배치/제거 UX ──
        private AlchRecipeRow _ghostRecipe;                 // 고스트 표시 대상 레시피(선택 상태 — 폴링 갱신 대응)
        private readonly PlayerInventory.ItemData[] _ghostItems = new PlayerInventory.ItemData[3];   // 슬롯별 대표 재료(MatIds 직조회, 부재 시 null=테두리만)
        private PlayerInventory.ItemData _detailOverride;   // 좌클릭 선택 재료 상세 — 배치/제거/재선택 시 해제(폴링 갱신에도 유지)
        private string _selectedRecipeId;                   // [144차 P2-COOK C19 선례] 목록 선택 행 추적(SELECTED 배지)

        // ===== 레퍼런스 =====
        private readonly Label[] _slotLabels = new Label[3];
        private readonly UTKSlot[] _slotCells = new UTKSlot[3];
        private UTKSlot _resultCell;
        private Label _resultNameLabel;
        private Label _rateValueLabel;               // [144차 P2-COOK C14 선례] EstimatedRate 우측 값 라벨(GeistMono700 #56D364)
        private VisualElement _tabsHost;             // 탭바 호스트 — (24,96,456,36.2) 상단
        private Label _detailEnNameLabel;            // 영문 아이템명 슬롯(데이터 부재 → "—")
        private VisualElement _detailTierBadgeHost;  // 등급 배지 호스트(UTKTheme.CreateTierBadge)
        // [144차 P2-COOK C14 선례] Figma 진실치 값색 — 64:62 #56D364(실패=#FF7B72, [243차] 값색 계약 동일).
        private static readonly Color AlchValueGreen = new Color(0x56 / 255f, 0xD3 / 255f, 0x64 / 255f, 1f);
        private static Font _geistMonoFont;          // GeistMono 폴백 캐시
        private Label _detailLabel;
        // [270차 Phase C] _detailStats 폐지 — 분리형 StatsGrid 행 제거(서술형 설명 1건 전환).
        private PlayerInventory.ItemData _selectedDetailItem;
        private VisualElement _recipeListHost;
        private VisualElement _craftPanel;
        private readonly CraftCompletionFxPlayer _craftFx = new CraftCompletionFxPlayer();   // [241차] 공용 연출 플레이어 — 순수 장식(로직 결합 금지)
        private VisualElement _detailPanel;
        private VisualElement _storagePanel;
        private VisualElement _detailItemIcon;
        private Label _detailDescriptionLabel;
        // [270차 Phase C] _detailEffectsLabel/_detailIngredients 폐지 — 분리형 StatsGrid(회복량/지속 시간/부가 효과 StatRow) 제거, 서술형 설명 1건으로 전환.
        private Label _messageLabel;
        private IVisualElementScheduledItem _refreshTask;
        private VisualElement _canvasLayoutRoot;

        private AlchemyCraftingPanelUTK() : base("🧪 물약 제작", FigmaBounds.size, UTKWindowChrome.Frameless)
        {
            // One frameless owner retains the transaction and ESC lifecycle; its three positioned
            // panel roots reproduce the sibling composition from Figma 64:337.
            pickingMode = PickingMode.Ignore;
            style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, 0f));
            _content.pickingMode = PickingMode.Position;
            style.backgroundImage = StyleKeyword.Null;
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = 0f;
            style.left = FigmaBounds.x;
            style.top = FigmaBounds.y;
            _content.style.flexGrow = 1f;
            _content.style.position = Position.Relative;
            _content.style.flexDirection = FlexDirection.Row;

            BuildPanelRoots();
            BuildPanelHeaders();
            BuildTabBar();
            BuildSlotRow();
            BuildRateLabel();
            BuildMainSplit();
            BuildFooter();
            BuildStoragePanelContents();

            ApplyUIToolkitFont(this);

            RefreshAll();
            style.display = DisplayStyle.None;
            Debug.Log("[AlchPanel] 물약 제작 패널 생성됨 (조합 82종 + 마약 단계)");
        }

        private void BuildPanelRoots()
        {
            _craftPanel = CreatePanel("alch-craft-panel", "Craft", CraftingPanelBounds);
            _detailPanel = CreatePanel("alch-detail-panel", "Detail", DetailPanelBounds);
            _storagePanel = CreatePanel("alch-storage-panel", "Storage", StoragePanelBounds);
            // [270차 A2] 코너 데칼 신설 — 원장 DecalTL/TR/BL/BR 14.4²×3패널(#58A6FF w1.8, 레거시 안쪽 모드)
            UTKTheme.AddCornerDecals(_craftPanel, 14.4f, 1.8f, "#58A6FF", outsideCorner: false);
            UTKTheme.AddCornerDecals(_detailPanel, 14.4f, 1.8f, "#58A6FF", outsideCorner: false);
            UTKTheme.AddCornerDecals(_storagePanel, 14.4f, 1.8f, "#58A6FF", outsideCorner: false);
            _content.Add(_craftPanel);
            _content.Add(_detailPanel);
            _content.Add(_storagePanel);

            _craftPanel.style.flexDirection = FlexDirection.Column;
            _detailPanel.style.flexDirection = FlexDirection.Column;
            _storagePanel.style.flexDirection = FlexDirection.Column;
        }

        private static VisualElement CreatePanel(string elementName, string title, Rect bounds)
        {
            var panel = new VisualElement { name = elementName };
            panel.AddToClassList("alch-panel");
            panel.style.position = Position.Absolute;
            panel.style.left = bounds.x - FigmaBounds.x;
            panel.style.top = bounds.y - FigmaBounds.y;
            panel.style.overflow = Overflow.Hidden;
            panel.style.width = bounds.width;
            panel.style.height = bounds.height;
            panel.style.paddingLeft = panel.style.paddingRight = 0f;
            panel.style.paddingTop = panel.style.paddingBottom = 0f;
            UTKTheme.ApplyFigmaGlass(panel);   // [Figma 64:337 글래스] #161B22@0.702 + #30363D@0.502 1.2px + r14.4
            return panel;
        }

        private void BuildPanelHeaders()
        {
            // [259차 §2/digest] 64:16-18 물약 제작/BREWING · 64:114-116 물약 정보/POTIONS · 64:180-182 연금술 재료/REAGENTS.
            AddPanelHeader(_craftPanel, "물약 제작", "BREWING", HeaderLocalBounds, true);
            AddPanelHeader(_detailPanel, "물약 정보", "POTIONS", DetailHeaderLocalBounds, true);
            AddPanelHeader(_storagePanel, "연금술 재료", "REAGENTS", HeaderLocalBounds, true);
        }

        private void AddPanelHeader(VisualElement panel, string title, string subtitle, Rect bounds, bool close)
        {
            var header = new VisualElement { name = panel.name + "-header" };
            header.style.position = Position.Absolute;
            header.style.left = bounds.x;
            header.style.top = bounds.y;
            header.style.width = bounds.width;
            header.style.height = bounds.height;
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.justifyContent = Justify.SpaceBetween;
            var group = new VisualElement { name = panel.name + "-title-group" };
            group.style.flexDirection = FlexDirection.Row;
            group.style.alignItems = Align.Center;
            // [Figma 64:16-17 PanelHeader] 제목 24/700 #F0F6FC + 영문 서브 14.4/500 #8B949E
            var label = new Label(title);
            label.style.fontSize = UTKTheme.FontTitleLarge;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.color = new StyleColor(UTKColor.TextPrimary);
            group.Add(label);
            var subtitleLabel = new Label(subtitle);
            subtitleLabel.style.fontSize = UTKTheme.FontTab;
            subtitleLabel.style.unityFontStyleAndWeight = FontStyle.Normal;
            subtitleLabel.style.marginLeft = 10f;
            subtitleLabel.style.color = new StyleColor(UTKColor.TextSecondary);
            group.Add(subtitleLabel);
            header.Add(group);
            if (close)
            {
                var closeButton = UTKButton.Create("✕", () => panel.style.display = DisplayStyle.None, UTKButton.Variant.Secondary);
                closeButton.name = "alch-close-button";
                // [270차 A2] CloseBtn 채움 수리 — 원장 #FFFFFF@0.06(144차 전수 JSON @0.059 합동), Secondary 기본 채움 누락분
                closeButton.style.backgroundColor = new StyleColor(new Color(1f, 1f, 1f, 0.06f));
                closeButton.style.width = 31.2f;
                closeButton.style.height = 31.2f;
                header.Add(closeButton);
            }
            panel.Add(header);
        }

        private VisualElement MakeStorageGrid()
        {
            var grid = new VisualElement { name = "alch-storage-grid" };
            grid.style.position = Position.Absolute;
            grid.style.left = StorageGridLocalBounds.x;
            grid.style.top = StorageGridLocalBounds.y;
            grid.style.width = StorageGridLocalBounds.width;
            grid.style.height = StorageGridLocalBounds.height;
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.justifyContent = Justify.FlexStart;
            for (int i = 0; i < StoragePlaceholderCount; i++)
            {
                var placeholder = new VisualElement { name = "alch-storage-placeholder-" + i };
                placeholder.AddToClassList("alch-storage-placeholder");
                placeholder.style.width = 81.6f;
                placeholder.style.height = 81.6f;
                placeholder.style.flexShrink = 0f;
                placeholder.style.marginLeft = 0f;
                placeholder.style.marginTop = 0f;
                placeholder.style.marginRight = (i % StorageGridColumns == StorageGridColumns - 1) ? 0f : 9.6f;
                // [Figma 64:2 GridRow pitch 91.2 선례 — 64:337 그리드 동형] 모든 셀 세로 gap 9.6 — 마지막 행도 다음 행 예약 간격 유지
                placeholder.style.marginBottom = 9.6f;
                // [수리] 스토리지 셀 스킨 — Figma 64:199 fill #21262D@0.6 · stroke #30363D@0.502 1.2 · r9.6.
                placeholder.style.backgroundColor = new StyleColor(SlotCellFill);
                UTKTheme.ApplyElementBorder(placeholder);
                UTKTheme.ApplyRadius(placeholder, 9.6f);
                // [144차 P2-COOK C37 선례] 64:274-276 빈셀 circle-dashed 28.8 @(26,27) 근사 — ◇ 글리프 폐기.
                var emptyMark = new VisualElement { name = "alch-empty-slot-mark-" + i, pickingMode = PickingMode.Ignore };
                emptyMark.style.position = Position.Absolute;
                emptyMark.style.left = 26f;
                emptyMark.style.top = 27f;
                emptyMark.style.width = 28.8f;
                emptyMark.style.height = 28.8f;
                UTKTheme.ApplyRadius(emptyMark, 14.4f);
                var dashColor = new StyleColor(UTKTheme.BorderChrome);   // 64:276 #30363D@0.502
                emptyMark.style.borderTopColor = dashColor;
                emptyMark.style.borderBottomColor = dashColor;
                emptyMark.style.borderLeftColor = dashColor;
                emptyMark.style.borderRightColor = dashColor;
                emptyMark.style.borderTopWidth = 2.4f;
                emptyMark.style.borderBottomWidth = 2.4f;
                emptyMark.style.borderLeftWidth = 2.4f;
                emptyMark.style.borderRightWidth = 2.4f;
                placeholder.Add(emptyMark);
                grid.Add(placeholder);
                _storageCells[i] = placeholder;
            }
            return grid;
        }

        // ── [270차 Phase A1] 분류 칩 — 클릭 토글 + 활성 스타일 + 창별 카테고리 매칭 ──

        /// <summary>[270차 Phase A1] 칩 클릭 — 활성 인덱스 전환 + 활성 스타일 재적용 + 그리드 필터 전환(RefreshStoragePanel).</summary>
        private void OnStorageChipClicked(int index)
        {
            if (_storageChipIndex == index) return;
            _storageChipIndex = index;
            ApplyStorageChipVisual();
            RefreshStoragePanel();
        }

        /// <summary>[270차 Phase A1] 칩 활성 스타일 — 공용 진실원(CraftBenchBaseUTK.ApplyStorageChipActive) 단일소스.</summary>
        private void ApplyStorageChipVisual()
        {
            if (_storageChips == null) return;
            CraftBenchBaseUTK.ApplyStorageChipActive(_storageChips[0], _storageChipIndex == 0);
            CraftBenchBaseUTK.ApplyStorageChipActive(_storageChips[1], _storageChipIndex == 1);
        }

        /// <summary>[270차 Phase A1] 칩2 카테고리 매칭 — 창별 StorageChipSecondaryCategories(물약=Potion+Drug) 단일소스.</summary>
        private static bool IsStorageChipCategory(PlayerInventory.ItemCategory category)
        {
            var cats = StorageChipSecondaryCategories;
            for (int i = 0; i < cats.Length; i++)
                if (cats[i] == category) return true;
            return false;
        }

        /// <summary>[270차 Phase B] 조합 성공 → 결과 카테고리가 칩2(Potion+Drug) 매칭이면 칩1(재료)에서 칩2로 자동 전환.
        /// 이미 칩2면 무변경(멱등), 미매칭(도구/퀘스트 등)도 무변경 — 기존 칩1 필터 흐름 보존.</summary>
        private void RouteCraftResultToSecondaryChip(PlayerInventory.ItemData result)
        {
            if (result == null || _storageChipIndex != 0) return;
            if (!IsStorageChipCategory(result.category)) return;
            _storageChipIndex = 1;
            ApplyStorageChipVisual();
            RefreshStoragePanel();
        }

        private void RefreshStoragePanel()
        {
            if (_storageItemsHost == null) return;
            _storageItemsHost.Clear();
            for (int i = 0; i < _storageCells.Length; i++)
                _storageCells[i].Clear();
            var inv = PlayerInventory.Instance;
            var items = new List<PlayerInventory.ItemSlot>();
            var all = inv != null ? inv.GetAllSlots() : null;
            int occupiedSlots = 0;
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    var slot = all[i];
                    if (slot == null || slot.item == null || slot.count <= 0) continue;
                    occupiedSlots++;
                    // [262차 Phase D] 재료 전용 필터 제거 — 전 아이템 표시(음식/장비/약물 포함).
                    // 재료가방(저장고 그리드)=PlayerInventory 뷰 — 제작 결과(CraftAlchemy/CraftWeapon 인벤 AddItem)가
                    // 그대로 이 그리드에 뜬다(이중 지급 없음 — 데이터 소유자는 PlayerInventory 단일).
                    // [270차 Phase A1] 분류 칩 필터 — 칩1 '재료' = 재료 카테고리 필터 [270차 수리] / 칩2 '물약' = Potion+Drug만 표출.
                    // occupiedSlots/capacity는 필터 무관 가방 진실값(우측 '사용 슬롯' 표기 유지 계약).
                    // [270차 수리] 칩1 '재료' = 재료 카테고리만(Herb+Meat+Material — 라벨-동작 일치). 칩2 = 창별 결과 카테고리.
                    if (_storageChipIndex == 0 && !CraftBenchBaseUTK.IsStorageChipPrimaryCategory(slot.item.category)) continue;
                    if (_storageChipIndex == 1 && !IsStorageChipCategory(slot.item.category)) continue;
                    items.Add(slot);
                }
            }
            // PlayerInventory 기본 슬롯 용량 40 — 인스턴스 부재(EditMode) 시에도 진실 표기. 무게 데이터는 존재하지 않으므로 위조 금지.
            int capacity = all != null ? all.Length : 40;
            _storageCapacityLabel.text = $"사용 슬롯: {occupiedSlots} / {capacity}";
            // [144차 P2-COOK C38/C39 선례] 무게 데이터 부재 → 값 "—" 슬롯(위조 금지 D7) — 슬롯 점유율은 트랙 fill로만 표기.
            _storagePanel.Q<Label>("alch-storage-weight-value").text = "—";
            _storageCapacityFill.style.width = capacity > 0
                ? Mathf.Min(InnerWidth, InnerWidth * occupiedSlots / (float)capacity)
                : 0f;
            for (int i = 0; i < StoragePlaceholderCount; i++)
            {
                VisualElement cell = _storageCells[i];
                bool hasItem = i < items.Count;
                var emptyMark = cell.Q<VisualElement>("alch-empty-slot-mark-" + i);
                if (emptyMark != null) emptyMark.style.display = hasItem ? DisplayStyle.None : DisplayStyle.Flex;
            }

            int fixedCount = Mathf.Min(items.Count, StoragePlaceholderCount);
            for (int i = 0; i < fixedCount; i++)
            {
                var ingredient = items[i].item;
                var entry = new UTKSlot();
                entry.name = "alch-storage-item-" + i;
                entry.style.position = Position.Absolute;
                entry.style.left = 0f;
                entry.style.top = 0f;
                entry.style.width = Length.Percent(100f);
                entry.style.height = Length.Percent(100f);
                // UTKSlot's shared USS margins otherwise extend the overlay outside the fixed cell.
                entry.style.marginLeft = 0f;
                entry.style.marginRight = 0f;
                entry.style.marginTop = 0f;
                entry.style.marginBottom = 0f;
                // [수리] 점유 셀 — 셀과 동일 프레임 스타일(bg/r9.6/stroke 1.2)을 슬롯 인스턴스에도 지정(64:337 셀 진실).
                entry.style.backgroundColor = new StyleColor(SlotCellFill);
                UTKTheme.ApplyElementBorder(entry);
                UTKTheme.ApplyRadius(entry, 9.6f);
                entry.SetIcon(ItemIconDatabase.GetOrCreateIcon(items[i].item));
                // [262차 Phase F] 카운트 배지 — 진실원 ② digest 64:337 Count fs13.2/600 #8B949E = SetCount(string) 계약(이탈 수리).
                entry.SetCount(items[i].count.ToString());
                entry.SetRank(UTKRarity.ClassForIndex((int)items[i].item.rarity));
                // [255차 P4-ICON 후속] 셀 내부 지오메트리 — 아이콘 = 셀 크기 81.6 꽉 참(인셋 0, Figma 64:201 셀).
                entry.ApplyFigmaSlotGeometry(StorageCellIconSize, StorageCellIconInset);
                // [수리] 보유셀 상단 스트립 h3.6(64:200) — 재료 등급 실데이터(TierColorFor, 위조 금지).
                entry.SetTierStrip(true, TierColorFor((int)items[i].item.rarity));
                entry.tooltip = items[i].item.displayName;
                entry.pickingMode = PickingMode.Position;
                entry.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button == 1)
                        PlaceIngredient(ingredient);   // [246차 선례] 우클릭 = 배치 (좌클릭 반전)
                    else if (evt.button == 0)
                    {
                        _detailOverride = ingredient;   // 좌클릭 = 재료 상세 오버라이드
                        ShowIngredientDetail(ingredient);
                    }
                });
                _storageCells[i].Add(entry);
            }
            for (int i = StoragePlaceholderCount; i < items.Count; i++)
            {
                var entry = new UTKSlot();
                entry.name = "alch-storage-item-overflow-" + (i - StoragePlaceholderCount);
                entry.style.width = 81.6f;
                entry.style.height = 81.6f;
                entry.style.marginRight = ((i - StoragePlaceholderCount) % StorageGridColumns == StorageGridColumns - 1) ? 0f : 9.6f;
                entry.style.marginBottom = 9.6f;
                entry.SetIcon(ItemIconDatabase.GetOrCreateIcon(items[i].item));
                entry.SetCount(items[i].count);
                entry.SetRank(UTKRarity.ClassForIndex((int)items[i].item.rarity));
                entry.tooltip = items[i].item.displayName;
                entry.pickingMode = PickingMode.Ignore;
                _storageItemsHost.Add(entry);
            }
        }

        private VisualElement _storageItemsHost;
        private VisualElement _storageScroll;
        private Label _storageCapacityLabel;
        private VisualElement _storageCapacityFill;
        private readonly VisualElement[] _storageCells = new VisualElement[StoragePlaceholderCount];
        // [270차 Phase A1] 분류 칩 상태 — 0=칩1 '재료'(기존 로직 그대로) / 1=칩2(창별 카테고리). 기본 활성 = 칩1.
        private int _storageChipIndex;
        private VisualElement[] _storageChips;

        private void BuildStoragePanelContents()
        {
            // [270차 Phase A1] 64:508 StorageStats 행 — 구 BadgeItem('보유 연금술 재료' 배지)은 원장에서 분류 칩 컨테이너로
            // 승계(64:529 '재료' 칩) → 배지 채움/패딩/섹션 텍스트 폐지, 행 프레임은 무채움. 칩 지오메트리/색/클릭은
            // 공용 진실원(CraftBenchBaseUTK.BuildStorageChipRow) 단일소스 — 우측 capacity 라벨은 기존 유지.
            var statsBadge = new VisualElement { name = "alch-storage-stats-badge" };
            statsBadge.style.position = Position.Absolute;
            statsBadge.style.left = StorageStatsLocalBounds.x;
            statsBadge.style.top = StorageStatsLocalBounds.y;
            statsBadge.style.width = StorageStatsLocalBounds.width;
            statsBadge.style.height = StorageStatsLocalBounds.height;
            var chipRow = CraftBenchBaseUTK.BuildStorageChipRow(StorageChipPrimaryLabel, StorageChipSecondaryLabel, OnStorageChipClicked);
            statsBadge.Add(chipRow);
            _storageChips = new VisualElement[] { chipRow[0], chipRow[1] };
            ApplyStorageChipVisual();   // [270차] 기본 활성 = 칩1 '재료'
            _storagePanel.Add(statsBadge);
            _storageCapacityLabel = new Label("사용 슬롯: 0 / 25") { name = "alch-storage-capacity" };
            _storageCapacityLabel.style.position = Position.Absolute;
            _storageCapacityLabel.style.right = InnerLeft;
            _storageCapacityLabel.style.top = 93f;   // [144차 P2-COOK C35 선례] capacity top 96→93
            _storageCapacityLabel.style.width = 140f;
            _storageCapacityLabel.style.height = StorageStatsLocalBounds.height;
            _storageCapacityLabel.style.fontSize = 14.4f;   // digest 64:187 SlotCapacity fs14.4/400
            _storageCapacityLabel.style.unityFont = GetGeistMonoFont();
            _storageCapacityLabel.style.color = new StyleColor(UTKColor.TextSecondary);
            _storageCapacityLabel.style.unityTextAlign = TextAnchor.MiddleRight;
            _storagePanel.Add(_storageCapacityLabel);

            _storageScroll = new ScrollView(ScrollViewMode.Vertical) { name = "alch-storage-scroll" };
            _storageScroll.style.position = Position.Absolute;
            _storageScroll.style.left = StorageGridLocalBounds.x;
            _storageScroll.style.top = StorageGridLocalBounds.y;
            _storageScroll.style.width = StorageGridLocalBounds.width;
            _storageScroll.style.height = StorageGridLocalBounds.height;
            _storagePanel.Add(_storageScroll);
            var content = _storageScroll.contentContainer;
            content.style.width = StorageGridLocalBounds.width;
            content.Add(MakeStorageGrid());
            _storageItemsHost = new VisualElement { name = "alch-storage-overflow" };
            _storageItemsHost.style.position = Position.Absolute;
            _storageItemsHost.style.top = StorageGridLocalBounds.height + 12f;
            _storageItemsHost.style.left = 0f;
            _storageItemsHost.style.flexDirection = FlexDirection.Row;
            _storageItemsHost.style.flexWrap = Wrap.Wrap;
            _storageItemsHost.style.width = StorageGridLocalBounds.width;
            content.Add(_storageItemsHost);

            var footer = new VisualElement { name = "alch-storage-footer" };
            footer.style.position = Position.Absolute;
            footer.style.left = StorageFooterLocalBounds.x;
            footer.style.top = StorageFooterLocalBounds.y;
            footer.style.width = StorageFooterLocalBounds.width;
            footer.style.height = StorageFooterLocalBounds.height;
            footer.style.flexShrink = 0f;
            footer.style.flexDirection = FlexDirection.Column;
            // [수리] 64:295 StorageFooter stroke #30363D@0.502 1.2 — 보더 신설.
            UTKTheme.ApplyElementBorder(footer);

            var weightRow = new VisualElement { name = "alch-storage-capacity-row" };
            weightRow.style.position = Position.Absolute;
            weightRow.style.left = 0f;
            weightRow.style.top = 14f;   // [144차 P2-COOK C38 선례] 64:296 top 14
            weightRow.style.width = InnerWidth;
            weightRow.style.height = 20f;
            weightRow.style.flexDirection = FlexDirection.Row;
            weightRow.style.alignItems = Align.Center;
            weightRow.style.justifyContent = Justify.SpaceBetween;
            // [수리] 64:2 공용 크롬 문구 '가방 적재 중량' — 64:337 StorageFooter 동형(WeaponForge 63:302 동일 문구).
            var weightTitle = new Label("가방 적재 중량") { name = "alch-storage-weight-title" };
            weightTitle.style.fontSize = 15.6f;
            weightTitle.style.color = new StyleColor(UTKColor.TextSecondary);
            weightRow.Add(weightTitle);
            var weightValue = new Label("—") { name = "alch-storage-weight-value" };
            weightValue.style.fontSize = 15.6f;
            weightValue.style.unityFont = GetGeistMonoFont();             // GeistMono700(UIFont 폴백)
            weightValue.style.unityFontStyleAndWeight = FontStyle.Bold;
            weightValue.style.color = new StyleColor(UTKTheme.Accent);    // #58A6FF
            weightRow.Add(weightValue);
            footer.Add(weightRow);

            var track = new VisualElement { name = "alch-storage-progress-track" };
            track.style.position = Position.Absolute;
            track.style.left = 0f;
            track.style.top = 48f;   // [144차 P2-COOK C38 선례] 34.4→48
            track.style.width = InnerWidth;
            track.style.height = 7.2f;
            track.style.backgroundColor = new StyleColor(new Color(1f, 1f, 1f, 0.078f));   // #FFFFFF@0.078
            track.style.borderTopLeftRadius = track.style.borderTopRightRadius = 3.6f;
            track.style.borderBottomLeftRadius = track.style.borderBottomRightRadius = 3.6f;
            _storageCapacityFill = new VisualElement { name = "alch-storage-progress-fill" };
            _storageCapacityFill.style.height = 7.2f;
            _storageCapacityFill.style.width = 0f;
            _storageCapacityFill.style.backgroundColor = new StyleColor(UTKTheme.Accent);   // #58A6FF
            _storageCapacityFill.style.borderTopLeftRadius = _storageCapacityFill.style.borderTopRightRadius = 3.6f;
            _storageCapacityFill.style.borderBottomLeftRadius = _storageCapacityFill.style.borderBottomRightRadius = 3.6f;
            track.Add(_storageCapacityFill);
            footer.Add(track);
            _storagePanel.Add(footer);
        }

        // =====================================================================
        //  UI 빌드 — Figma crafting-panel 물약 변형(64:337)
        // =====================================================================

        /// <summary>상단: 재료 3슬롯 + → + 결과 슬롯.</summary>
        private void BuildSlotRow()
        {
            var section = new VisualElement { name = "alch-combination-section" };
            section.style.position = Position.Absolute;
            section.style.left = CombinationLocalBounds.x;
            section.style.top = CombinationLocalBounds.y;
            section.style.width = CombinationLocalBounds.width;
            section.style.height = CombinationLocalBounds.height;
            // [259차 digest 64:34] bg #FFFFFF@0.012 + 크롬 보더 1.2 + r9.6.
            section.style.backgroundColor = new StyleColor(new Color(1f, 1f, 1f, 0.012f));
            UTKTheme.ApplyElementBorder(section);
            UTKTheme.ApplyRadius(section, 9.6f);
            _craftPanel.Add(section);
            // [259차 §2/digest 64:35] '연금 레시피 슬롯' fs14.4/700 #58A6FF.
            var sectionTitle = new Label("연금 레시피 슬롯");
            sectionTitle.style.position = Position.Absolute;
            sectionTitle.style.left = 19.2f;
            sectionTitle.style.top = 19.2f;
            sectionTitle.style.fontSize = UTKTheme.FontTab;                    // [Figma] 14.4/700 #58A6FF
            sectionTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            sectionTitle.style.color = new StyleColor(UTKTheme.Accent);
            section.Add(sectionTitle);

            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var holder = new VisualElement { name = "alch-input-holder-" + idx };
                holder.style.position = Position.Absolute;
                holder.style.left = 19.2f + i * 84f;    // digest 64:37/43/49 x 187/271/355(섹션 로컬 19.2+i·84 — 64:2 동형)
                holder.style.top = 57.8f;
                holder.style.width = SlotSize;
                holder.style.height = SlotSize;
                holder.style.alignItems = Align.Center;
                section.Add(holder);

                var cell = new UTKSlot { name = "alch-input-slot-" + idx };
                cell.style.width = SlotSize;
                cell.style.height = SlotSize;
                // [수리] 입력셀 스킨 — Figma 64:36 fill #21262D@0.6 · stroke #30363D@0.502 1.2 · r9.6.
                cell.style.backgroundColor = new StyleColor(SlotCellFill);
                UTKTheme.ApplyElementBorder(cell);
                UTKTheme.ApplyRadius(cell, 9.6f);
                // [255차 P4-ICON 후속] 입력셀 내부 지오메트리 — 아이콘 = 셀 크기 76.8 꽉 참(인셋 0, Figma 64:38 셀).
                cell.ApplyFigmaSlotGeometry(InputSlotIconSize, InputSlotIconInset);
                holder.Add(cell);
                _slotCells[i] = cell;

                var lbl = new Label("—") { name = "alch-input-count-" + idx };
                lbl.style.position = Position.Absolute;
                lbl.style.top = CountTopInset;   // [243차] 64:41 Count top 55.2
                lbl.style.right = CountRightInset;
                lbl.style.height = 17f;
                lbl.style.fontSize = 13.2f;   // digest 64:41 Count fs13.2/600(GeistMono 폴백)
                lbl.style.unityFont = GetGeistMonoFont();
                lbl.style.color = new StyleColor(UTKColor.TextSecondary);
                lbl.style.unityTextAlign = TextAnchor.UpperRight;   // [수리] 우측정렬
                holder.Add(lbl);
                _slotLabels[i] = lbl;

                cell.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button == 0)
                    {
                        _detailOverride = _slots[idx] ?? _ghostItems[idx];   // 좌클릭 = 배치 재료(엔 고스트 대표) 상세 오버라이드
                        if (_detailOverride != null)
                            ShowIngredientDetail(_detailOverride);
                    }
                    else if (evt.button == 1)
                    {
                        _detailOverride = null;   // 우클릭 = 슬롯 해제 + 상세 오버라이드 해제
                        _slots[idx] = null;
                        RefreshAll();
                    }
                });
            }

            var arrow = new Label("→") { name = "alch-flow-arrow" };
            arrow.style.position = Position.Absolute;
            arrow.style.left = 278.4f;   // digest 64:54 FlowArrow x 446(섹션 로컬 ≈278)
            arrow.style.top = 86f;       // digest 64:54 y 321(섹션 로컬 86)
            arrow.style.fontSize = 21.6f;
            arrow.style.color = new StyleColor(UTKTheme.Accent);
            section.Add(arrow);

            var resultHolder = new VisualElement { name = "alch-result-holder" };
            resultHolder.style.position = Position.Absolute;
            resultHolder.style.left = 321.6f;   // digest 64:56 ResultGroup x 490(섹션 로컬 ≈322)
            resultHolder.style.top = 50.6f;     // digest 64:56 y 286(섹션 로컬 ≈51)
            resultHolder.style.width = 91.2f;
            resultHolder.style.height = 91.2f;
            resultHolder.style.alignItems = Align.Center;
            section.Add(resultHolder);
            _resultCell = new UTKSlot { name = "alch-result-slot" };
            _resultCell.style.width = 91.2f;
            _resultCell.style.height = 91.2f;
            // [수리] 64:57 결과셀 fill #30363D@0.8(보더 Accent 1.8·r9.6).
            _resultCell.style.backgroundColor = new StyleColor(ResultCellFill);
            UTKTheme.ApplyElementBorder(_resultCell, UTKTheme.Accent, 1.8f);
            // [255차 P4-ICON 후속] 결과셀 내부 지오메트리 — 아이콘 = 셀 크기 91.2 꽉 참(인셋 0, Figma 64:57 셀).
            // 결과셀 카운트는 Figma 64:57에 노드가 없으므로 표시하지 않음(SetCount 미호출 — Figma 정합 우선).
            _resultCell.ApplyFigmaSlotGeometry(ResultSlotIconSize, ResultSlotIconInset);
            resultHolder.Add(_resultCell);
            _resultNameLabel = new Label("—");
            _resultNameLabel.style.position = Position.Absolute;
            _resultNameLabel.style.left = 91.2f;
            _resultNameLabel.style.top = 33f;
            _resultNameLabel.style.width = 96f;
            _resultNameLabel.style.fontSize = 12f;
            _resultNameLabel.style.color = new StyleColor(UTKColor.AccentRare);
            _resultNameLabel.style.whiteSpace = WhiteSpace.Normal;
            resultHolder.Add(_resultNameLabel);
        }

        /// <summary>[144차 P2-COOK C14 선례] 성공률 행(슬롯 아래) — 64:60-62 EstimatedRate 좌/우 분리.
        /// 좌 '제조 성공 확률' 14.4/400 #8B949E + 우측 값 GeistMono700 #56D364 우측정렬.</summary>
        private void BuildRateLabel()
        {
            var rateRow = new VisualElement { name = "alch-rate" };
            rateRow.style.position = Position.Absolute;
            rateRow.style.left = CombinationLocalBounds.x + 19.2f;
            rateRow.style.top = CombinationLocalBounds.y + 157f;   // [259차] 64:60 ay=392 → 섹션(235) 로컬 157(요리 156.6 대체)
            rateRow.style.width = 417.6f;
            rateRow.style.height = 19f;
            rateRow.style.flexDirection = FlexDirection.Row;
            rateRow.style.alignItems = Align.Center;
            rateRow.style.justifyContent = Justify.SpaceBetween;
            var rateTitle = new Label("제조 성공 확률") { name = "alch-rate-title", pickingMode = PickingMode.Ignore };   // [259차 §2/digest 64:61]
            rateTitle.style.fontSize = UTKTheme.FontTab;   // 14.4/400
            rateTitle.style.color = new StyleColor(UTKColor.TextSecondary);   // #8B949E
            rateRow.Add(rateTitle);
            _rateValueLabel = new Label("0%") { name = "alch-rate-value", pickingMode = PickingMode.Ignore };
            _rateValueLabel.style.fontSize = UTKTheme.FontTab;
            _rateValueLabel.style.unityFont = GetGeistMonoFont();             // GeistMono700(UIFont 폴백)
            _rateValueLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _rateValueLabel.style.color = new StyleColor(AlchValueGreen);     // [259차 digest 64:62] #56D364
            rateRow.Add(_rateValueLabel);
            _craftPanel.Add(rateRow);
        }

        /// <summary>[259차 digest 64:23] 탭바 — TabContainer (24,96,456,36.2) 상단(요리 37.2 대체).</summary>
        private void BuildTabBar()
        {
            _tabsHost = new VisualElement { name = "alch-recipe-tabs" };
            _tabsHost.style.position = Position.Absolute;
            _tabsHost.style.left = TabsLocalBounds.x;
            _tabsHost.style.top = TabsLocalBounds.y;
            _tabsHost.style.width = TabsLocalBounds.width;
            _tabsHost.style.height = TabsLocalBounds.height;
            _tabsHost.style.flexDirection = FlexDirection.Row;
            _craftPanel.Add(_tabsHost);
            RefreshTabBar();
        }

        /// <summary>탭바 재구축 — 활성/비활성 폭·색 상태 반영([259차 §2] 6탭).</summary>
        private void RefreshTabBar()
        {
            if (_tabsHost == null) return;
            _tabsHost.Clear();
            AddTab(_tabsHost, "전체", RecipeTab.All, false);           // digest 64:24-25 TabActive
            AddTab(_tabsHost, "공격성", RecipeTab.Attack, false);      // digest 64:26-27
            AddTab(_tabsHost, "회복성", RecipeTab.Recovery, false);    // digest 64:28-29
            AddTab(_tabsHost, "마약성", RecipeTab.Drug, false);        // digest 64:30-31
            AddTab(_tabsHost, "정신성", RecipeTab.Mental, false);      // digest 64:32-33
            AddTab(_tabsHost, "물리성", RecipeTab.Physical, true);
        }

        /// <summary>[259차 §2/digest 64:24-33] 탭 셀 — 활성(fill #58A6FF + 텍스트 #0B0E14, 폭 70) /
        /// 비활성(투명 + 크롬 스트로크 + 텍스트 #8B949E, 폭 72.4) · r7.2 · 라벨 14.4/700.
        /// (요리 108.6/111/15.6 대체 — digest 물약 진실.) 간격 4.8(70+5×72.4+5×4.8=456 진실).</summary>
        private void AddTab(VisualElement parent, string label, RecipeTab tab, bool isLast)
        {
            bool active = _tab == tab;
            var tabEl = new VisualElement { name = "alch-recipe-tab-" + tab.ToString().ToLowerInvariant() };
            tabEl.style.width = active ? TabActiveWidth : TabInactiveWidth;   // [259차] 활성 70 / 비활성 72.4
            tabEl.style.height = TabHeight;                                   // [259차] 36.2
            tabEl.style.alignItems = Align.Center;
            tabEl.style.justifyContent = Justify.Center;
            UTKTheme.ApplyRadius(tabEl, 7.2f);            // r7.2
            if (active)
            {
                tabEl.style.backgroundColor = new StyleColor(UTKTheme.Accent);            // #58A6FF
            }
            else
            {
                tabEl.style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, 0f));  // 투명
                UTKTheme.ApplyElementBorder(tabEl);                                       // 크롬 스트로크
            }
            var tabLabel = new Label(label) { pickingMode = PickingMode.Ignore };
            tabLabel.style.fontSize = TabLabelFontSize;   // [Figma 64:25 TabLabel] 14.4/700
            tabLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            tabLabel.style.color = new StyleColor(active ? UTKTheme.BgBase : UTKColor.TextSecondary);   // #0B0E14 / #8B949E
            tabEl.Add(tabLabel);
            tabEl.style.marginRight = isLast ? 0f : 4.8f;   // 64:23 TabContainer 간격 4.8(총폭 456 진실)
            var captured = tab;
            tabEl.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0) return;
                if (_tab == captured) return;
                _tab = captured;
                RefreshTabBar();
                RefreshRecipeList();
            });
            parent.Add(tabEl);
        }

        /// <summary>Craft recipe list and center Detail panel ingredient selection.</summary>
        private void BuildMainSplit()
        {
            // Figma has a left recipe browser and a separate centered detail panel, not a nested split.

            // [259차 digest 64:63] Divider — (24,365,456,1.2) #30363D@0.502(캔버스 449 — 요리 366 대체).
            var sectionDivider = new VisualElement { name = "alch-section-divider", pickingMode = PickingMode.Ignore };
            sectionDivider.style.position = Position.Absolute;
            sectionDivider.style.left = 24f;
            sectionDivider.style.top = 365f;
            sectionDivider.style.width = 456f;
            sectionDivider.style.height = 1.2f;
            sectionDivider.style.backgroundColor = new StyleColor(UTKTheme.BorderChrome);
            _craftPanel.Add(sectionDivider);

            // ── 좌: Figma recipe list region(64:64 RecipeListSection (168,469) 456×420.2) ──
            var left = new VisualElement { name = "alch-recipe-list-section" };
            left.style.position = Position.Absolute;
            left.style.left = RecipeLocalBounds.x;
            left.style.top = RecipeLocalBounds.y;
            left.style.width = RecipeLocalBounds.width;
            left.style.height = RecipeLocalBounds.height;
            left.style.flexDirection = FlexDirection.Column;
            left.style.paddingRight = 0f;
            _craftPanel.Add(left);

            // [259차 §2/digest 64:65] '제조 가능한 물약 목록' fs14.4/700 #8B949E.
            var listTitle = new Label("제조 가능한 물약 목록");
            listTitle.style.position = Position.Absolute;
            listTitle.style.left = 0f;
            listTitle.style.top = 0f;
            listTitle.style.height = 17f;
            listTitle.style.fontSize = UTKTheme.FontTab;        // 14.4
            listTitle.style.color = new StyleColor(UTKColor.TextSecondary);   // #8B949E
            left.Add(listTitle);

            var recipeScroll = new ScrollView(ScrollViewMode.Vertical) { name = "alch-recipe-list" };
            recipeScroll.style.position = Position.Absolute;
            recipeScroll.style.left = 0f;
            recipeScroll.style.top = 27f;          // [259차] 64:66 RecipesScroll (168,496) → 섹션 로컬 27
            recipeScroll.style.width = 456f;
            recipeScroll.style.height = 393.6f;    // [259차] 64:66 h 393.6(요리 392.6 대체)
            recipeScroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            left.Add(recipeScroll);
            _recipeListHost = recipeScroll.contentContainer;

            var detailName = new VisualElement { name = "alch-detail-name-section" };
            detailName.style.position = Position.Absolute;
            detailName.style.left = DetailNameLocalBounds.x;
            detailName.style.top = DetailNameLocalBounds.y;
            detailName.style.width = DetailNameLocalBounds.width;
            detailName.style.height = DetailNameLocalBounds.height;
            detailName.style.flexDirection = FlexDirection.Row;
            detailName.style.alignItems = Align.Center;
            detailName.style.justifyContent = Justify.SpaceBetween;
            // [144차 P2-COOK C23 선례] 64:119 ItemNameSection — bg #FFFFFF@0.02 + 크롬 보더 + r9.6 + pad 14.4.
            detailName.style.backgroundColor = new StyleColor(new Color(1f, 1f, 1f, 0.02f));
            UTKTheme.ApplyElementBorder(detailName);
            UTKTheme.ApplyRadius(detailName, 9.6f);
            detailName.style.paddingLeft = detailName.style.paddingRight = 14.4f;
            detailName.style.paddingTop = detailName.style.paddingBottom = 14.4f;
            _detailPanel.Add(detailName);
            var nameGroup = new VisualElement { name = "alch-detail-name-group" };
            nameGroup.style.flexDirection = FlexDirection.Column;
            nameGroup.style.flexGrow = 1f;
            _detailLabel = new Label("레시피를 선택하세요.") { name = "alch-selected-detail" };
            _detailLabel.style.fontSize = UTKTheme.FontTitle;   // [Figma 64:121] 21.6/700
            _detailLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _detailLabel.style.color = new StyleColor(UTKColor.TextPrimary);
            _detailLabel.style.whiteSpace = WhiteSpace.Normal;
            nameGroup.Add(_detailLabel);
            // [144차 P2-COOK C25 선례] 64:122 영문 아이템명 라벨 — ItemData에 영문명 필드 부재 → "—" 슬롯 표기(위조 금지 D7).
            _detailEnNameLabel = new Label("—") { name = "alch-detail-en-name", pickingMode = PickingMode.Ignore };
            _detailEnNameLabel.style.fontSize = UTKTheme.FontTab;   // 14.4/400
            _detailEnNameLabel.style.marginTop = 4.8f;              // 64:120 ItemNameGroup gap 4.8
            _detailEnNameLabel.style.color = new StyleColor(UTKColor.TextSecondary);
            nameGroup.Add(_detailEnNameLabel);
            detailName.Add(nameGroup);
            // [144차 P2-COOK C26 선례] 64:123 TierBadge — UTKTheme.CreateTierBadge 사용(선택 레시피 등급으로 재구축).
            _detailTierBadgeHost = new VisualElement { name = "alch-detail-tier-badge-host" };
            detailName.Add(_detailTierBadgeHost);

            var image = new VisualElement { name = "alch-detail-image-section" };
            image.style.position = Position.Absolute;
            image.style.left = DetailImageLocalBounds.x;
            image.style.top = DetailImageLocalBounds.y;
            image.style.width = DetailImageLocalBounds.width;
            image.style.height = DetailImageLocalBounds.height;
            // [144차 P2-COOK C27 선례] 64:127 ItemImageSection — bg #FFFFFF@0.012 + 크롬 보더 + r9.6.
            image.style.backgroundColor = new StyleColor(new Color(1f, 1f, 1f, 0.012f));
            UTKTheme.ApplyElementBorder(image);
            UTKTheme.ApplyRadius(image, 9.6f);
            image.style.alignItems = Align.Center;
            image.style.justifyContent = Justify.Center;
            _detailPanel.Add(image);
            BuildBlueprintVisual(image);   // [144차 P2-COOK C28 선례] 64:128-150 메시 그리드 + 타원 2(64:337 동형 지오메트리)
            _detailItemIcon = new VisualElement { name = "alch-detail-item-icon" };
            _detailItemIcon.style.width = 240f;    // [144차 P2-COOK C27 선례] RenderGraphic 240×240(64:149 동일)
            _detailItemIcon.style.height = 240f;
            image.Add(_detailItemIcon);

            var description = new VisualElement { name = "alch-detail-description-section" };
            description.style.position = Position.Absolute;
            description.style.left = DetailDescriptionLocalBounds.x;
            description.style.top = DetailDescriptionLocalBounds.y;
            description.style.width = DetailDescriptionLocalBounds.width;
            description.style.height = DetailDescriptionLocalBounds.height;
            description.style.paddingLeft = description.style.paddingRight = 19.2f;
            description.style.paddingTop = 19.2f;
            // [144차 P2-COOK C29 선례] 64:152 DescriptionSection 카드 — bg #FFFFFF@0.02 + 크롬 보더 + r9.6(pad 19.2 유지).
            description.style.backgroundColor = new StyleColor(new Color(1f, 1f, 1f, 0.02f));
            description.style.paddingBottom = 19.2f;
            UTKTheme.ApplyElementBorder(description);
            UTKTheme.ApplyRadius(description, 9.6f);
            _detailPanel.Add(description);
            // [259차 §2/digest 64:153] '물약 성분 및 제조 정보' fs15.6/700 #58A6FF.
            var detailTitle = new Label("물약 성분 및 제조 정보");
            detailTitle.style.fontSize = UTKTheme.FontRowLabel;   // [Figma] 15.6/700 #58A6FF
            detailTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            detailTitle.style.color = new StyleColor(UTKTheme.Accent);
            description.Add(detailTitle);
            // [270차 Phase C] 분리형 StatsGrid(회복량/지속 시간/부가 효과 StatRow)·divider 폐지 — 사용자 지시:
            // 항목 분리 설명이 아니라 아이템 전체 서술 설명 1건 + 효과 키워드만 강조색(사용자 지시가 원장 StatsGrid에 우선 — Figma 역수정 없음).
            // 서술형 설명 라벨 — 원장 StatsGrid 자리(desc-로컬 y≈51.6, 폭 489.6)부터 확장 배치 + rich text 강조.
            _detailDescriptionLabel = new Label("") { name = "alch-detail-description" };
            _detailDescriptionLabel.style.whiteSpace = WhiteSpace.Normal;
            _detailDescriptionLabel.style.fontSize = 15.6f;   // [144차 P2-COOK C33 선례] 64:166 BioText 15.6/400(lineH 설정 금지 — IStyle.lineHeight CS1061 함정)
            _detailDescriptionLabel.style.color = new StyleColor(UTKColor.TextSecondary);
            _detailDescriptionLabel.style.marginTop = 14.8f;   // [270차 Phase C] StatsGrid 자리 y≈51.6 승계(구 64:154 marginTop 14.8)
            _detailDescriptionLabel.enableRichText = true;     // [270차 Phase C] <color> 강조 태그 렌더(Unity 6 TextElement API — dll 실측 존재)
            description.Add(_detailDescriptionLabel);
        }

        /// <summary>하단: BREW 버튼 + 결과 메시지.</summary>
        private void BuildFooter()
        {
            // [144차 P2-COOK C20 선례] 64:97 CraftFooter (24,825,456,63.2) + 64:98 버튼 456×48.8 @y14.4.
            var footer = new VisualElement { name = "alch-craft-footer" };
            footer.style.position = Position.Absolute;
            footer.style.left = FooterLocalBounds.x;
            footer.style.top = FooterLocalBounds.y;
            footer.style.width = FooterLocalBounds.width;
            footer.style.height = FooterLocalBounds.height;
            UTKTheme.ApplyElementBorder(footer);   // 64:97 stroke #30363D@0.502 1.2
            footer.style.paddingTop = 14.4f;
            _craftPanel.Add(footer);

            var brewBtn = UTKButton.Create("물약 제조하기 (BREW)", OnBrewClicked, UTKButton.Variant.Primary);   // [259차 §2/digest 64:99]
            brewBtn.style.width = FooterLocalBounds.width;   // 456 풀폭
            brewBtn.style.height = 48.8f;
            brewBtn.style.backgroundColor = new StyleColor(UTKTheme.Accent);   // fill #58A6FF
            UTKTheme.ApplyRadius(brewBtn, 7.2f);
            brewBtn.style.fontSize = 16.8f;                       // 64:99 16.8/700
            brewBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            brewBtn.style.color = new StyleColor(UTKTheme.BgBase);   // 텍스트 #0B0E14
            brewBtn.name = "alch-brew-action";
            footer.Add(brewBtn);

            _messageLabel = new Label("") { name = "alch-result-message" };
            _messageLabel.style.position = Position.Absolute;
            _messageLabel.style.left = FooterLocalBounds.x + 8f;
            _messageLabel.style.top = FooterLocalBounds.y - 20f;
            _messageLabel.style.width = FooterLocalBounds.width - 16f;
            _messageLabel.style.height = 18f;
            _messageLabel.style.fontSize = 12f;
            _messageLabel.style.color = new StyleColor(UTKColor.TextSecondary);
            _messageLabel.style.whiteSpace = WhiteSpace.Normal;
            _craftPanel.Add(_messageLabel);
        }

        /// <summary>[144차 P2-COOK C28 선례] 64:128-150 BlueprintVisual — MeshGrid 가로 8본(y0..384 pitch≈55) +
        /// 세로 12본(x22 pitch44 · h120) + Ellipse 216/96(#58A6FF@0.102/0.122) + RenderGraphic 240×240 중앙(64:337 동형).
        /// 라인/타원은 UTK 어휘(border/backgroundColor) 근사 — 벡터메시 금지 계약 준수.</summary>
        private static void BuildBlueprintVisual(VisualElement imageSection)
        {
            var blueprint = new VisualElement { name = "alch-blueprint-visual", pickingMode = PickingMode.Ignore };
            blueprint.style.position = Position.Absolute;
            blueprint.style.left = 0f;
            blueprint.style.top = 0f;
            blueprint.style.width = 528f;
            blueprint.style.height = 384f;
            float[] horizontalY = { 0f, 55f, 110f, 164f, 219f, 274f, 329f, 382.8f };   // 64:130-137(말단 384→382.8 클램프)
            foreach (float y in horizontalY)
                blueprint.Add(BuildBlueprintBar(0f, y, 528f, 1.2f, "alch-blueprint-line-h"));
            for (int i = 0; i < 12; i++)                                              // 64:139-150
                blueprint.Add(BuildBlueprintBar(22f + i * 44f, 0f, 1.2f, 120f, "alch-blueprint-line-v"));
            blueprint.Add(BuildBlueprintEllipse(156f, 84f, 216f, 0.102f, "alch-blueprint-ellipse-outer"));   // 64:148
            blueprint.Add(BuildBlueprintEllipse(216f, 144f, 96f, 0.122f, "alch-blueprint-ellipse-inner"));   // 64:149
            imageSection.Add(blueprint);
        }

        /// <summary>BlueprintVisual 라인 근사 바 — #FFFFFF@0.02(UTK 어휘).</summary>
        private static VisualElement BuildBlueprintBar(float x, float y, float w, float h, string elementName)
        {
            var bar = new VisualElement { name = elementName, pickingMode = PickingMode.Ignore };
            bar.style.position = Position.Absolute;
            bar.style.left = x;
            bar.style.top = y;
            bar.style.width = w;
            bar.style.height = h;
            bar.style.backgroundColor = new StyleColor(new Color(1f, 1f, 1f, 0.02f));   // 64:130-147
            return bar;
        }

        /// <summary>BlueprintVisual 타원 — 보더 라운드 원(UTK 어휘)으로 Ellipse 근사, #58A6FF@alpha 스트로크 1.2.</summary>
        private static VisualElement BuildBlueprintEllipse(float x, float y, float size, float alpha, string elementName)
        {
            var ellipse = new VisualElement { name = elementName, pickingMode = PickingMode.Ignore };
            ellipse.style.position = Position.Absolute;
            ellipse.style.left = x;
            ellipse.style.top = y;
            ellipse.style.width = size;
            ellipse.style.height = size;
            UTKTheme.ApplyRadius(ellipse, size * 0.5f);
            var stroke = new StyleColor(new Color(0x58 / 255f, 0xA6 / 255f, 0xFF / 255f, alpha));
            ellipse.style.borderTopColor = stroke;
            ellipse.style.borderBottomColor = stroke;
            ellipse.style.borderLeftColor = stroke;
            ellipse.style.borderRightColor = stroke;
            ellipse.style.borderTopWidth = 1.2f;
            ellipse.style.borderBottomWidth = 1.2f;
            ellipse.style.borderLeftWidth = 1.2f;
            ellipse.style.borderRightWidth = 1.2f;
            return ellipse;
        }

        // =====================================================================
        //  데이터 — [259차 §3] HerbComboDatabase.AllCombos(82조합) + DrugDatabase 단계
        //  (AlchemyBenchUTK Recipes/ResolveDrugIngredientIds 체인 승계 — 재구현 금지)
        // =====================================================================

        /// <summary>레시피 행 전수 구축 — 벤치 Recipes getter 준용(인벤 상태 의존 번역/passthrough).
        /// 조합 = HerbComboDatabase.AllCombos(재료 2·ResultId=DB 키 원문) / 마약 = DrugDatabase 단계 1~9.</summary>
        private static List<AlchRecipeRow> BuildRecipes()
        {
            var list = new List<AlchRecipeRow>();
            foreach (var kv in ProjectName.Core.Data.HerbComboDatabase.AllCombos)
            {
                // Key = "id1_id2"; current authored IDs contain no underscores.
                int sep = kv.Key.IndexOf('_');
                if (sep <= 0) continue;
                var pair = new[] { kv.Key.Substring(0, sep), kv.Key.Substring(sep + 1) };
                // [P6 벤치 준용] 조합 82종 경로도 재료를 인벤 약초 id로 번역해 노출한다 — 이후 체인 전반
                // (배치/매칭/검증)이 인벤 아이템 id 기준이고, 소비는 CraftAlchemy의 인벤 id 교체로 끝난다.
                // 번역 실패(DB 미등록 등) 시 레시피 미노출 — 마약 선례(ResolveDrugIngredientIds)와 동일.
                // [DB 약초 exact-id passthrough] 재료별로 인벤 슬롯에 DB id 원문 아이템이 실존하면
                // 번역하지 않고 원문을 노출한다 — 채집 약초가 조합 제작에 그대로 쓰인다.
                string mat1 = ProjectName.Core.Data.HerbIdTranslation.InventoryContainsDbHerbId(pair[0])
                    ? pair[0]
                    : ProjectName.Core.Data.HerbIdTranslation.TranslateDbHerbIdToInventoryHerbId(pair[0]);
                string mat2 = ProjectName.Core.Data.HerbIdTranslation.InventoryContainsDbHerbId(pair[1])
                    ? pair[1]
                    : ProjectName.Core.Data.HerbIdTranslation.TranslateDbHerbIdToInventoryHerbId(pair[1]);
                if (string.IsNullOrEmpty(mat1) || string.IsNullOrEmpty(mat2)) continue;
                list.Add(new AlchRecipeRow
                {
                    ResultId = kv.Key,
                    ResultName = kv.Value.resultName ?? "???",
                    MatIds = new[] { mat1, mat2 },
                    Effect = kv.Value.effect,
                    Description = kv.Value.description,
                    IsDrug = false,
                    Rarity = ItemRarity.Common,
                });
            }

            foreach (var drug in ProjectName.Core.Data.DrugDatabase.All)
            {
                if (drug.Stage == 10) continue; // Stage 10 explicitly requires an undefined rare ingredient — 벤치 체인 준용.
                string[] ingredients = ResolveDrugIngredientIds(drug);
                if (ingredients == null) continue;
                list.Add(new AlchRecipeRow
                {
                    ResultId = "drug_" + drug.Stage.ToString("D2"),
                    ResultName = drug.DrugName,
                    MatIds = ingredients,
                    Effect = drug.Description + " · 중독성: " + drug.Addiction,
                    Description = drug.Description,
                    IsDrug = true,
                    Rarity = ItemRarity.Common,
                });
            }
            return list;
        }

        // [벤치 체인 승계] 마약 단계 10의 "희귀 재료"는 정의되지 않은 특수 재료 — Recipes가 단계 10을 건너뛴다.
        //   단계 1~9 재료는 전부 DB 약초라 Core 번역기(HerbIdTranslation)로 번역된다. 단, 인벤 약초 6종이
        //   DB 약초 40종을 대표하므로 상호 다른 DB 재료쌍이 같은 인벤 멀티셋으로 수렴할 수 있다.
        //   [DB 약초 exact-id passthrough] 인벤 슬롯에 DB id 원문이 실존한 재료는 번역 없이 원문 노출.
        private static string[] ResolveDrugIngredientIds(ProjectName.Core.Data.DrugInfo drug)
        {
            if (string.IsNullOrWhiteSpace(drug.Ingredients)) return null;
            string[] names = drug.Ingredients.Split('+');
            if (names.Length < 2 || names.Length > 3) return null;
            var ids = new string[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                string name = names[i].Trim();
                var herb = ProjectName.Core.Data.HerbDatabase.GetHerbInfoByDisplayName(name);
                if (string.IsNullOrEmpty(herb.id)) return null;   // DB 재료명 미등록 — 레시피 미노출

                // [DB 약초 exact-id passthrough] 인벤 슬롯에 DB id 원문 아이템이 실존하면 번역하지 않고
                // 원문을 재료로 노출한다 — 이후 검증·소비는 TryCraftDrug의 GetItemCount/RemoveItem(원문 id).
                if (ProjectName.Core.Data.HerbIdTranslation.InventoryContainsDbHerbId(herb.id))
                {
                    ids[i] = herb.id;
                    continue;
                }

                // [P6 벤치 준용] DB 약초 → 인벤 약초 번역(Core 번역기 위임).
                string inventoryHerbId = ProjectName.Core.Data.HerbIdTranslation.TranslateDbHerbIdToInventoryHerbId(herb.id);
                if (string.IsNullOrEmpty(inventoryHerbId)) return null;
                ids[i] = inventoryHerbId;
            }
            return ids;
        }

        // ── [259차 §3 부록] 탭 필터 키워드 — 스펙 문자열 그대로(임의 발명 금지). ──
        // 마약성 = DrugDatabase 단계 전체(행 IsDrug) + 키워드. 미매칭 레시피는 '전체'에만 표시.
        private static readonly string[] AttackKeywords = { "attack", "power", "괴력", "화염", "독", "burn" };
        private static readonly string[] RecoveryKeywords = { "hp", "mp", "heal", "회복", "치유" };
        private static readonly string[] DrugKeywords = { "sedative", "마약" };
        private static readonly string[] MentalKeywords = { "stealth", "은신", "정신", "환각" };
        private static readonly string[] PhysicalKeywords = { "defense", "agility", "방어", "민첩", "강철" };

        private static string[] KeywordsFor(RecipeTab tab)
        {
            switch (tab)
            {
                case RecipeTab.Attack: return AttackKeywords;
                case RecipeTab.Recovery: return RecoveryKeywords;
                case RecipeTab.Drug: return DrugKeywords;
                case RecipeTab.Mental: return MentalKeywords;
                case RecipeTab.Physical: return PhysicalKeywords;
                default: return null;
            }
        }

        /// <summary>[259차 §3 부록] 탭 필터 — 키워드 포함 판정(대소문자 무시). 판정 텍스트 =
        /// ResultId + 결과명 + 효과(부록 'resultId 기준' + §3 본문 '효과 텍스트' — 조합 resultId는
        /// 재료쌍 코드라 효과 텍스트 병합 없이는 키워드 판정 불가).</summary>
        private static bool MatchesFilter(AlchRecipeRow row, RecipeTab tab)
        {
            if (tab == RecipeTab.All) return true;
            string[] keywords = KeywordsFor(tab);
            if (keywords == null) return false;
            if (tab == RecipeTab.Drug && row.IsDrug) return true;   // 마약성 = 단계 전체
            string hay = (row.ResultId ?? "") + " " + (row.ResultName ?? "") + " " + (row.Effect ?? "");
            foreach (string keyword in keywords)
            {
                if (string.IsNullOrEmpty(keyword)) continue;
                if (hay.IndexOf(keyword, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        // =====================================================================
        //  제작 — [259차 §3] 조합 = CraftingHelper.CraftAlchemy / 마약 = TryCraftDrug 체인 승계
        // =====================================================================

        private static int ParseDrugStage(string resultId)
        {
            return resultId != null && resultId.StartsWith("drug_", System.StringComparison.Ordinal) &&
                   int.TryParse(resultId.Substring("drug_".Length), out int stage) ? stage : -1;
        }

        // [벤치 체인 승계 — 재구현 금지] recipe.MatIds는 ResolveDrugIngredientIds가 인벤 약초 id로 번역해 둔 값 —
        // 재료 검증(GetItemCount)/소비(RemoveItem)/롤백(AddItem)이 실제 인벤 약초에서 끝난다. 롤 없는 확정 성공.
        private static bool TryCraftDrug(AlchRecipeRow recipe, out string message)
        {
            var inventory = PlayerInventory.Instance;
            int stage = ParseDrugStage(recipe.ResultId);
            if (inventory == null || stage < 1 || stage > 9 || recipe.MatIds == null || recipe.MatIds.Length < 2)
            {
                message = "약물 레시피 또는 인벤토리를 사용할 수 없습니다.";
                return false;
            }

            var resultItem = DrugEffectSystem.CreateDrugItem(stage);
            if (resultItem == null)
            {
                message = "약물 데이터가 없습니다.";
                return false;
            }

            var required = new Dictionary<string, int>();
            foreach (string id in recipe.MatIds)
            {
                if (string.IsNullOrEmpty(id)) continue;
                required.TryGetValue(id, out int count);
                required[id] = count + 1;
            }
            foreach (var pair in required)
            {
                if (inventory.GetItemCount(pair.Key) < pair.Value)
                {
                    var missing = PlayerInventory.GetItemById(pair.Key);
                    message = "재료 부족 — " + (missing != null ? missing.displayName : pair.Key);
                    return false;
                }
            }

            foreach (var pair in required)
                if (!inventory.RemoveItem(pair.Key, pair.Value))
                {
                    // The inventory was prevalidated; return any consumed items if a removal unexpectedly fails.
                    foreach (var rollback in required) inventory.AddItem(PlayerInventory.GetItemById(rollback.Key), rollback.Value);
                    message = "재료를 인벤토리에서 제거할 수 없습니다.";
                    return false;
                }

            if (!inventory.AddItem(resultItem, 1))
            {
                foreach (var rollback in required) inventory.AddItem(PlayerInventory.GetItemById(rollback.Key), rollback.Value);
                message = "인벤토리가 가득 찼습니다. 재료는 반환했습니다.";
                return false;
            }

            CraftingHelper.NotifyCraftSucceeded(resultItem.id);
            message = "🟢 " + resultItem.displayName + " 제조 완료! (중독성: " + ProjectName.Core.Data.DrugDatabase.GetByStage(stage)?.Addiction + ")";
            return true;
        }

        // =====================================================================
        //  갱신 — 슬롯 라벨 / 결과 미리보기 / 성공률 / 레시피 목록 / 재료 그리드
        // =====================================================================

        private void RefreshAll()
        {
            _recipes = BuildRecipes();   // [259차 §3] 동적 재구축 — 번역/passthrough는 인벤 상태 의존(벤치 준용)
            RefreshSlotRow();
            RefreshRateAndDetail();
            RefreshRecipeList();
            RefreshStoragePanel();
        }

        private void RefreshSlotRow()
        {
            for (int i = 0; i < 3; i++)
            {
                var item = _slots[i];
                // [144차 P2-COOK C11 선례] Count 형식 "보유/요구" — 조합·마약 모두 재료당 1개 요구(CraftAlchemy/TryCraftDrug 소비 진실).
                if (item != null)
                {
                    var inv = PlayerInventory.Instance;
                    _slotLabels[i].text = $"{(inv != null ? inv.GetItemCount(item.id) : 0)}/1";
                    _slotCells[i].SetIcon(ItemIconDatabase.GetOrCreateIcon(item));
                    _slotCells[i].SetRank(UTKRarity.ClassForIndex((int)item.rarity));
                    _slotCells[i].SetTierStrip(true, TierColorFor((int)item.rarity));   // [수리] 64:37/43/49 입력셀 상단 스트립 h3.6 — 배치 재료 등급 실데이터
                    continue;
                }
                // [246차 선례] 고스트 프리뷰 — 미배치 슬롯에 레시피 필요 재료 반투명 표시(실배치 아님).
                // 폴링 갱신(300ms)에도 유지되도록 본 갱신 경로에서 재적용(SetGhostIcon 멱등).
                var ghost = _ghostItems[i];
                if (_ghostRecipe != null && i < _ghostRecipe.MatIds.Length)
                {
                    var inv = PlayerInventory.Instance;
                    int held = ghost != null && inv != null ? inv.GetItemCount(ghost.id) : 0;
                    _slotLabels[i].text = ghost != null ? held + "/1" : "요구 1";   // 대표 아이콘 부재 시 요구 텍스트 폴백(테두리만)
                    _slotCells[i].SetGhostIcon(ghost != null ? ItemIconDatabase.GetOrCreateIcon(ghost) : null);
                    _slotCells[i].SetTierStrip(false, Color.clear);   // [수리] 고스트는 미배치 프리뷰 — 스트립 미표시
                    continue;
                }
                _slotLabels[i].text = "—";
                _slotCells[i].SetIcon(null);   // 고스트 미활성 슬롯 — 기존 경로(SetIcon이 잔여 고스트 원복)
                _slotCells[i].SetTierStrip(false, Color.clear);   // [수리] 빈 슬롯 — 스트립 숨김
            }
        }

        private int PlacedCount()
        {
            int count = 0;
            for (int i = 0; i < 3; i++)
                if (_slots[i] != null) count++;
            return count;
        }

        /// <summary>[259차 §3] 배치 슬롯 멀티셋 == 행 MatIds 멀티셋 매칭(순서 무관 — 벤치 매칭 규약 준용).
        /// 조합 2재료 / 마약 2~3재료. 슬롯이 가득 차지 않아도 배치분이 정확히 일치하면 매칭.</summary>
        private AlchRecipeRow FindCurrentRecipe()
        {
            if (_recipes == null) _recipes = BuildRecipes();
            var placed = new Dictionary<string, int>();
            for (int i = 0; i < 3; i++)
            {
                if (_slots[i] == null || string.IsNullOrEmpty(_slots[i].id)) continue;
                placed.TryGetValue(_slots[i].id, out int count);
                placed[_slots[i].id] = count + 1;
            }
            if (placed.Count == 0) return null;
            for (int r = 0; r < _recipes.Count; r++)
            {
                var row = _recipes[r];
                if (row.MatIds == null || row.MatIds.Length < 2 || row.MatIds.Length > 3) continue;
                var need = new Dictionary<string, int>();
                foreach (string id in row.MatIds)
                {
                    if (string.IsNullOrEmpty(id)) continue;
                    need.TryGetValue(id, out int count);
                    need[id] = count + 1;
                }
                if (need.Count != placed.Count) continue;
                bool equal = true;
                foreach (var kv in need)
                {
                    placed.TryGetValue(kv.Key, out int have);
                    if (have != kv.Value) { equal = false; break; }
                }
                if (equal) return row;
            }
            return null;
        }

        /// <summary>[259차 §3] 결과 미리보기/상세 ItemData — 마약 = DrugEffectSystem.CreateDrugItem(실데이터),
        /// 조합 = 표기용 폴백(CraftAlchemy CreatePotionItem 선형 — id=ResultId·category=Potion·maxStack=10).</summary>
        private static PlayerInventory.ItemData BuildResultItem(AlchRecipeRow row)
        {
            if (row.IsDrug)
            {
                var drugItem = DrugEffectSystem.CreateDrugItem(ParseDrugStage(row.ResultId));
                if (drugItem != null) return drugItem;
            }
            // 조합 결과물은 제조 전 인벤 미등록 아이템 — 요리 BuildDishItem 폴백 선례(위조 최소화 표기용).
            return new PlayerInventory.ItemData
            {
                id = row.ResultId ?? "",
                displayName = row.ResultName ?? "",
                description = row.Effect ?? "",        // CraftAlchemy CreatePotionItem 준용(description = effect)
                category = PlayerInventory.ItemCategory.Potion,
                rarity = ItemRarity.Common,
                maxStack = 10,                          // CreatePotionItem maxStack=10 진실
                effects = row.Effect ?? ""
            };
        }

        private void RefreshRateAndDetail()
        {
            if (_recipes == null) _recipes = BuildRecipes();
            var recipe = FindCurrentRecipe();
            _selectedRecipe = recipe;
            if (_selectedRecipe != null)
            {
                var selected = _selectedRecipe;
                _selectedDetailItem = BuildResultItem(selected);
                // [259차 §3] 성공률 = ComputeFinalCraftChance(baseSuccessRate=60) 코드 진실치 — Figma '100%' 목업 무시(A7 선례).
                int chance = CraftingHelper.ComputeFinalCraftChance(AlchemyBaseSuccessRate, selected.Rarity);
                _rateValueLabel.text = chance + "%";
                _rateValueLabel.style.color = new StyleColor(AlchValueGreen);         // #56D364
                _resultCell.SetIcon(ItemIconDatabase.GetOrCreateIcon(_selectedDetailItem));
                _resultCell.SetTierStrip(true, TierColorFor((int)_selectedDetailItem.rarity));   // [수리] 결과셀 상단 스트립 h3.6 — 실데이터
                _resultNameLabel.text = selected.ResultName;
                RenderRecipeDetail(selected, _selectedDetailItem);
                SetMessage("", UTKColor.TextSecondary);
            }
            else
            {
                _selectedDetailItem = null;
                int placed = PlacedCount();
                if (_ghostRecipe != null && placed < 2)
                {
                    // [246차 선례] 레시피 선택 고스트 상태 — 배치 전에도 선택 물약 상세 유지(폴링 갱신 대응).
                    var ghostRow = _ghostRecipe;
                    var ghostItem = BuildResultItem(ghostRow);
                    _selectedDetailItem = ghostItem;
                    _rateValueLabel.text = "0%";
                    _rateValueLabel.style.color = new StyleColor(UTKColor.TextSecondary);
                    RenderRecipeDetail(ghostRow, ghostItem);
                    SetMessage("레시피 선택 — 재료를 우클릭으로 배치하세요.", UTKColor.TextSecondary);
                }
                else if (placed >= 2)
                {
                    _rateValueLabel.text = "0%";
                    _rateValueLabel.style.color = new StyleColor(UTKColor.HealthRed);
                    SetMessage("해당 조합의 물약이 없습니다.", UTKColor.TextSecondary);
                }
                else
                {
                    _rateValueLabel.text = "0%";
                    _rateValueLabel.style.color = new StyleColor(UTKColor.TextSecondary);
                    SetMessage("재료 2~3개를 배치하세요.", UTKColor.TextSecondary);
                }
                _resultCell.SetIcon(null);
                _resultCell.SetTierStrip(false, Color.clear);   // [수리] 미매칭 — 결과셀 스트립 숨김
                _resultNameLabel.text = "—";
                if (_ghostRecipe == null)
                {
                    _detailLabel.text = "레시피를 선택하세요.";
                    _detailItemIcon.style.backgroundImage = StyleKeyword.None;
                    _detailTierBadgeHost.Clear();   // 미선택 — 배지 숨김
                    _detailDescriptionLabel.text = "";   // [270차 Phase C] StatsGrid 행 초기화 폐지 — 서술형 설명만 초기화
                }
            }

            // [246차 선례] 좌클릭 선택 재료 상세 — 배치/제거/재선택 시 해제되기 전까지 폴링 갱신에도 유지(최종 우선).
            if (_detailOverride != null)
                ShowIngredientDetail(_detailOverride);
        }

        /// <summary>[246차 선례] 레시피 상세 렌더 — 매칭/고스트 경로 공용.
        /// [270차 Phase C] StatsGrid 행 폐지 — 서술형 설명 1건(레시피 Description 원문) + 효과 키워드 강조 리치텍스트.</summary>
        private void RenderRecipeDetail(AlchRecipeRow row, PlayerInventory.ItemData item)
        {
            _detailLabel.text = row.ResultName;
            _detailTierBadgeHost.Clear();
            _detailTierBadgeHost.Add(UTKTheme.CreateTierBadge(
                item.rarity.ToString().ToUpperInvariant(),
                TierColorFor((int)item.rarity),
                "alch-detail-tier-badge"));
            var icon = ItemIconDatabase.GetOrCreateIcon(item);
            _detailItemIcon.style.backgroundImage = icon != null ? new StyleBackground(icon) : StyleKeyword.None;
            // [270차 Phase C] StatsGrid 행 갱신 폐지 — 서술형 설명 1건 + 효과 키워드 강조 리치텍스트(데이터 소스 = 기존 row.Description 유지).
            _detailDescriptionLabel.text = CraftDescriptionHighlighter.BuildHighlighted(row.Description);
        }

        // =====================================================================
        //  레시피 목록 — 탭 필터 + 클릭 시 고스트 프리뷰
        // =====================================================================

        private void RefreshRecipeList()
        {
            if (_recipeListHost == null) return;
            _recipeListHost.Clear();
            if (_recipes == null) _recipes = BuildRecipes();

            int shown = 0;
            for (int i = 0; i < _recipes.Count; i++)
            {
                var row = _recipes[i];
                if (!MatchesFilter(row, _tab)) continue;   // [259차 §3 부록] 미매칭 레시피는 '전체'에만 표시
                _recipeListHost.Add(BuildRecipeRow(row, row.ResultId == _selectedRecipeId));   // [144차 선례]
                shown++;
            }

            if (shown == 0)
            {
                var empty = new Label("(해당 탭 레시피 없음)");
                empty.style.fontSize = 13.2f;
                empty.style.color = new StyleColor(UTKColor.TextSecondary);
                _recipeListHost.Add(empty);
            }
        }

        /// <summary>[144차 P2-COOK C19 → 244차 선례] 64:67-95 RecipeRow — 456×72 행(pad 9.6, 아이콘 슬롯 52.8,
        /// 이름 16.8/700 + 부제 13.2, 우측 배지 13.2 GeistMono600, 행간 7.2). 클릭 선택 동작 유지.
        /// 부제는 실데이터(효과 텍스트) / 우측 배지 "LV. —" 슬롯(연금술 레벨 데이터 부재 — 위조 금지 D7).</summary>
        private VisualElement BuildRecipeRow(AlchRecipeRow row, bool selected)
        {
            var resultItem = BuildResultItem(row);   // 티어/아이콘 실데이터(마약=CreateDrugItem)
            var rowEl = new VisualElement { name = "alch-recipe-row-" + row.ResultId };
            rowEl.style.height = 72f;
            rowEl.style.marginBottom = 7.2f;   // 64:66 RecipesScroll gap 7.2
            rowEl.style.flexDirection = FlexDirection.Row;
            rowEl.style.alignItems = Align.Center;
            rowEl.style.paddingLeft = rowEl.style.paddingRight = 9.6f;
            rowEl.style.paddingTop = rowEl.style.paddingBottom = 9.6f;
            UTKTheme.ApplyRadius(rowEl, 7.2f);
            if (selected)
            {
                rowEl.style.backgroundColor = new StyleColor(new Color(1f, 1f, 1f, 0.039f));   // 64:67 활성 fill
                UTKTheme.ApplyElementBorder(rowEl, UTKTheme.Accent, 1.2f);                     // #58A6FF 1.2
            }
            else
            {
                UTKTheme.ApplyElementBorder(rowEl);   // 64:74 stroke #30363D@0.502 1.2
            }

            var rowLeft = new VisualElement { name = "alch-recipe-row-left" };
            rowLeft.style.flexDirection = FlexDirection.Row;
            rowLeft.style.alignItems = Align.Center;
            rowLeft.style.flexGrow = 1f;
            rowEl.Add(rowLeft);

            var rowCell = new UTKSlot { name = "alch-recipe-row-slot" };
            rowCell.style.width = 52.8f;   // 64:68 ItemSlot 52.8×52.8
            rowCell.style.height = 52.8f;
            rowCell.style.marginRight = 12f;   // 64:67 RecipeLeft gap 12
            // [244차 선례] 셀 프레임 — Figma 64:68 r9.6 · fill #21262D@0.6 · stroke #30363D@0.502 1.2.
            rowCell.style.backgroundColor = new StyleColor(RecipeRowCellFill);
            UTKTheme.ApplyElementBorder(rowCell);
            UTKTheme.ApplyRadius(rowCell, 9.6f);
            rowCell.SetTierStrip(true, TierColorFor((int)resultItem.rarity));
            // [244차 선례] 행 아이콘 — 획득 경로는 본 창 선례(_resultCell 등)와 동일 — ItemIconDatabase.GetOrCreateIcon.
            rowCell.SetIcon(ItemIconDatabase.GetOrCreateIcon(resultItem));
            // [255차 P4-ICON 후속] 아이콘 = 셀 크기 52.8 꽉 참(인셋 0) 지오메트리 — 카운트 노드는 64:68에 없으므로 명시 숨김.
            rowCell.ApplyFigmaSlotGeometry(RecipeRowCellIconSize, RecipeRowCellIconInset);
            rowCell.SetCount(0);
            rowLeft.Add(rowCell);

            var rowText = new VisualElement { name = "alch-recipe-row-text" };
            rowText.style.flexDirection = FlexDirection.Column;
            var rowName = new Label(row.ResultName) { pickingMode = PickingMode.Ignore };
            rowName.style.fontSize = 16.8f;   // 64:73 16.8/700
            rowName.style.unityFontStyleAndWeight = FontStyle.Bold;
            rowName.style.color = new StyleColor(UTKColor.TextPrimary);
            rowText.Add(rowName);
            var rowSub = new Label(row.Effect) { pickingMode = PickingMode.Ignore };   // [259차] 부제 = 효과 텍스트 실데이터
            rowSub.style.fontSize = 13.2f;    // 64:74 13.2/400
            rowSub.style.marginTop = 2.4f;    // 64:72 RecipeText gap 2.4
            rowSub.style.color = new StyleColor(UTKColor.TextSecondary);
            rowText.Add(rowSub);
            rowLeft.Add(rowText);

            var rowBadge = new Label(selected ? "SELECTED" : "LV. —")
            {
                name = selected ? "alch-recipe-row-selected" : "alch-recipe-row-level",
                pickingMode = PickingMode.Ignore,
            };
            rowBadge.style.fontSize = 13.2f;   // 64:89 13.2 GeistMono600
            rowBadge.style.unityFont = GetGeistMonoFont();   // UIFont 폴백 허용
            rowBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            rowBadge.style.color = new StyleColor(selected ? UTKTheme.Accent : UTKColor.TextSecondary);
            rowEl.Add(rowBadge);

            var captured = row;
            rowEl.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0) return;
                SelectRecipe(captured);
            });
            return rowEl;
        }

        /// <summary>[144차 P2-COOK C14/C19 선례] GeistMono 폰트 폴백 — LootWindowUTK/UTKSlot 선례
        /// (에셋 미보유 시 UIFont 폴백 — 폰트 패밀리 위조 금지 계약(C40)은 기록 보류).</summary>
        private static Font GetGeistMonoFont()
        {
            if (_geistMonoFont == null)
                _geistMonoFont = Resources.Load<Font>("Fonts/GeistMono");
            return _geistMonoFont;
        }

        /// <summary>[144차 P2-COOK C19/C26 선례] 티어 의미색 — 진실치(crafting 64:36/42/48): Common #8B949E ·
        /// Rare #1F6FEB · Epic #BC8CFF · Top(Legendary) #D29922. Uncommon/Unique는 진실치 부재 →
        /// 기존 토큰 근사(Success/Epic — UI 토큰 선택, 데이터 위조 아님).</summary>
        private static Color TierColorFor(int rarityIndex)
        {
            switch (rarityIndex)
            {
                case 1: return UTKTheme.Success;                                       // Uncommon — 근사 토큰
                case 2: return new Color(0x1F / 255f, 0x6F / 255f, 0xEB / 255f, 1f);   // Rare #1F6FEB
                case 3: return new Color(0xBC / 255f, 0x8C / 255f, 0xFF / 255f, 1f);   // Epic #BC8CFF
                case 4: return new Color(0xD2 / 255f, 0x99 / 255f, 0x22 / 255f, 1f);   // Top(Legendary) #D29922
                case 5: return new Color(0xBC / 255f, 0x8C / 255f, 0xFF / 255f, 1f);   // Unique — Epic 토큰 근사
                default: return UTKColor.TextSecondary;                                // Common #8B949E
            }
        }

        /// <summary>[246차 선례] 레시피 선택 — 좌클릭=보기/설명 UX.
        /// 고스트 대표 재료 = 레시피 명시 MatIds 직조회(요리 cats 스캔 폐기 — 데이터 진실), 보유분 부재 시 테두리만+요구 텍스트.</summary>
        private void SelectRecipe(AlchRecipeRow row)
        {
            _selectedRecipeId = row.ResultId;   // [144차 선례] 목록 SELECTED 배지 동기화
            Debug.Log($"[AlchPanel] 레시피 선택: {row.ResultName} ({row.ResultId})");
            _detailOverride = null;   // 재선택 — 좌클릭 재료 상세 오버라이드 해제
            for (int i = 0; i < 3; i++) { _slots[i] = null; _ghostItems[i] = null; }
            _ghostRecipe = row;
            ApplyGhostPreview(row);

            RefreshAll();   // 고스트 상세/안내 메시지는 RefreshRateAndDetail 고스트 분기가 표기
        }

        private void ApplyGhostPreview(AlchRecipeRow row)
        {
            int ghostCount = Mathf.Min(3, row.MatIds != null ? row.MatIds.Length : 0);
            for (int i = 0; i < ghostCount; i++)
            {
                var rep = PlayerInventory.GetItemById(row.MatIds[i]);   // 명시 재료 id — 대표 아이콘(부재 시 null=테두리만)
                _ghostItems[i] = rep;
                _slotCells[i].SetGhostIcon(rep != null ? ItemIconDatabase.GetOrCreateIcon(rep) : null);
            }
            for (int i = ghostCount; i < 3; i++)
            {
                _ghostItems[i] = null;
                _slotCells[i].SetGhostIcon(null);   // 프레임만 — 재료 부족 슬롯은 고스트 없음(요구 텍스트도 미표기)
            }
        }

        /// <summary>[246차 선례] 재료 상세(좌클릭) — 가방 셀/입력 슬롯의 재료 정보를 중앙 상세창에 표기.
        /// 기존 상세 렌더 어휘(_detailLabel/_detailTierBadgeHost/_detailItemIcon/_detailDescriptionLabel) 재사용 — 신규 노드 0.
        /// [270차 Phase C] _detailStats/_detailIngredients/_detailEffectsLabel 폐지(StatsGrid 제거) — 설명은 강조 리치텍스트 1건.</summary>
        private void ShowIngredientDetail(PlayerInventory.ItemData item)
        {
            if (item == null) return;
            _detailLabel.text = !string.IsNullOrEmpty(item.displayName) ? item.displayName : item.id;
            _detailTierBadgeHost.Clear();
            _detailTierBadgeHost.Add(UTKTheme.CreateTierBadge(
                item.rarity.ToString().ToUpperInvariant(),
                TierColorFor((int)item.rarity),
                "alch-detail-tier-badge"));
            var icon = ItemIconDatabase.GetOrCreateIcon(item);
            _detailItemIcon.style.backgroundImage = icon != null ? new StyleBackground(icon) : StyleKeyword.None;
            // [270차 Phase C] StatsGrid 행 갱신 폐지 — 서술형 설명 1건 + 효과 키워드 강조 리치텍스트.
            _detailDescriptionLabel.text = CraftDescriptionHighlighter.BuildHighlighted(item.description);
        }

        // =====================================================================
        //  재료 배치 — 연금 재료(인벤 약초) 그리드 → 슬롯
        // =====================================================================

        /// <summary>연금 재료 — 인벤 약초(ItemCategory.Herb). DB 약초 원문 id(passthrough 채집)도 Herb 범주로 흡수.</summary>
        private static bool IsAlchemyIngredient(PlayerInventory.ItemData item)
        {
            return item != null && !string.IsNullOrEmpty(item.id) && item.category == PlayerInventory.ItemCategory.Herb;
        }

        /// <summary>재료를 첫 빈 슬롯에 배치(같은 재료 id는 기존 슬롯 교체).</summary>
        private void PlaceIngredient(PlayerInventory.ItemData item)
        {
            _detailOverride = null;   // 배치 시 좌클릭 상세 오버라이드 해제
            if (!IsAlchemyIngredient(item))
            {
                SetMessage($"'{item.displayName}'은(는) 연금 재료가 아닙니다.", UTKColor.HealthRed);
                return;
            }

            for (int i = 0; i < 3; i++)
            {
                if (_slots[i] != null && _slots[i].id == item.id)
                {
                    _slots[i] = item;
                    RefreshAll();
                    return;
                }
            }

            for (int i = 0; i < 3; i++)
            {
                if (_slots[i] == null)
                {
                    _slots[i] = item;
                    RefreshAll();
                    return;
                }
            }
            SetMessage("재료 슬롯이 가득 찼습니다. (슬롯 우클릭으로 해제)", UTKColor.HealthRed);
        }

        // =====================================================================
        //  물약 제조 — [259차 §3] 멀티셋 매칭 → 조합 CraftAlchemy(롤) / 마약 TryCraftDrug(확정)
        // =====================================================================

        private void OnBrewClicked()
        {
            var inv = PlayerInventory.Instance;
            if (inv == null)
            {
                SetMessage("인벤토리를 찾을 수 없습니다.", UTKColor.HealthRed);
                return;
            }

            var row = FindCurrentRecipe();
            if (row == null)
            {
                SetMessage("해당 조합의 물약이 없습니다.", UTKColor.TextSecondary);
                Debug.Log("[AlchPanel] 알 수 없는 재료 조합 — 물약 제조 불가");
                return;
            }

            // 배치 재료 보유 사전 검증(인벤 약초 id 기준 — 벤치 체인 준용).
            for (int i = 0; i < 3; i++)
            {
                if (_slots[i] == null) continue;
                if (inv.GetItemCount(_slots[i].id) < 1)
                {
                    SetMessage($"재료 '{_slots[i].displayName}'이(가) 인벤토리에 없습니다.", UTKColor.HealthRed);
                    return;
                }
            }

            bool ok;
            string message;
            if (row.IsDrug)
            {
                ok = TryCraftDrug(row, out message);   // [259차 §3] 벤치 체인 승계(검증/소비/롤백/알림 동일)
            }
            else
            {
                int sep = row.ResultId.IndexOf('_');
                if (sep <= 0) { SetMessage("잘못된 레시피.", UTKColor.HealthRed); return; }
                // [259차 §3] 조합 = CraftingHelper.CraftAlchemy(성공률 롤·인벤 id 교체 소비 — 기존 로직 재사용).
                ok = CraftingHelper.CraftAlchemy(row.ResultId.Substring(0, sep), row.ResultId.Substring(sep + 1));
                message = ok ? "🟢 물약 제작 성공!" : "🔴 물약 제작 실패 — 재료가 없거나 손실되었다.";
            }

            SetMessage(message, ok ? UTKColor.GuildGreen : UTKColor.HealthRed);
            if (!ok) return;

            RouteCraftResultToSecondaryChip(PlayerInventory.GetItemById(row.ResultId));   // [270차 Phase B] 결과(물약/마약)가 칩2 매칭이면 보관함 분류 칩 자동 전환

            // [144차 D6 승계] 연금 성공 징글 계약(133차-P2) — 벤치 OnCraftSuccess 체인(SFX_Acquire_Common 반2D).
            ProjectName.Systems.GatherFeedbackSystem.PlayAcquireJingle(0);
            Debug.Log($"[AlchPanel] 물약 제조 성공: {row.ResultName} ({row.ResultId})");

            for (int i = 0; i < 3; i++) { _slots[i] = null; _ghostItems[i] = null; }
            _ghostRecipe = null;      // 고스트 프리뷰 해제
            _detailOverride = PlayerInventory.GetItemById(row.ResultId);   // [270차 Phase C] 조합 성공 → 설명창(DetailPanel)에 결과 아이템 표출(구: 오버라이드 해제 후 고스트 안내 — 서술형 표출 지시로 대체, 부재 시 null=기본 렌더)
            RefreshAll();

            // [241차] 물약 제조 성공 3페이즈 연출 — 로직(검증/소비/지급/토스트/슬롯 해제/RefreshAll) 전부 실행 후 순수 장식 시작.
            _craftFx.PlaySuccess(this, _slotCells, _craftPanel, _resultCell);
        }

        private void SetMessage(string message, Color color)
        {
            _messageLabel.text = message;
            _messageLabel.style.color = new StyleColor(color);
        }

        // =====================================================================
        //  생명주기 — UTKWindowBase 훅
        // =====================================================================

        public override void Show()
        {
            base.Show();
            var root = UIToolkitBootstrap.UIRoot;
            if (root != null && parent == null)
                root.Add(this);
            if (_canvasLayoutRoot != root)
            {
                if (_canvasLayoutRoot != null)
                    _canvasLayoutRoot.UnregisterCallback<GeometryChangedEvent>(OnCanvasRootGeometryChanged);
                _canvasLayoutRoot = root;
                if (_canvasLayoutRoot != null)
                    _canvasLayoutRoot.RegisterCallback<GeometryChangedEvent>(OnCanvasRootGeometryChanged);
            }
            ApplyFigmaBounds();
            for (int i = 0; i < 3; i++) _slots[i] = null;
            _detailOverride = null;   // 개방 시 좌클릭 상세 오버라이드 초기화
            SetMessage("", UTKColor.TextSecondary);
            RefreshAll();
            StartRefreshLoop();
            Debug.Log("[AlchPanel] 물약 제작 패널 열림");
        }

        protected override void OnWindowClosed()
        {
            base.OnWindowClosed();
            _craftFx.Cleanup(_slotCells, _craftPanel, _resultCell);   // [241차] 연출 중 창 닫힘 — 잔여 오버레이 제거·scale 원복 플레이어 위임
        }

        private void OnCanvasRootGeometryChanged(GeometryChangedEvent evt) => ApplyFigmaBounds();

        private void ApplyFigmaBounds()
        {
            if (_canvasLayoutRoot == null) return;
            // [Figma 정합 v3] 등배수 디자인공간 — 창 박스=FigmaBounds×k, 패널은 CreatePanel의 raw 오프셋 그대로
            // (_content가 designSpace: raw 1632×912 + scale=k). 패널 박스 재스케일 경로는 제거됨.
            FigmaCanvasLayout.ApplyDesignSpace(this, _content, FigmaBounds, _canvasLayoutRoot);
        }

        public override void Hide()
        {
            base.Hide();
            StopRefreshLoop();
            Debug.Log("[AlchPanel] 물약 제작 패널 닫힘");
        }

        // =====================================================================
        //  폴링 갱신
        // =====================================================================

        private void StartRefreshLoop()
        {
            if (_refreshTask != null) return;
            _refreshTask = schedule.Execute(() =>
            {
                if (IsOpen) { RefreshSlotRow(); RefreshRateAndDetail(); RefreshStoragePanel(); }
            }).Every(RefreshMs);
        }

        private void StopRefreshLoop()
        {
            if (_refreshTask != null)
            {
                _refreshTask.Pause();
                _refreshTask = null;
            }
        }
    }
}
