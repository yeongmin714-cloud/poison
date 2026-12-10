// U9-W2 (2026-09-19): 콘솔 경고 소음 정리 — Phase 46 애니메이션 마이그레이션 잔여 경고 억제(실수리는 ROADMAP_NEURAL_ANIMATION). 신규 경고는 억제되지 않는다.
#pragma warning disable 114
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.Core;            // PlayerInventory, PlayerStats, RecipeDiscoverySystem
using ProjectName.Systems;         // RecipeCatalog (카테고리 조합 요리 카탈로그)
using ProjectName.UI;              // ItemIconDatabase

namespace ProjectName.UI.Toolkit
{
    /// <summary>
    /// UI Toolkit — 요리 창 (Figma 3슬롯 카테고리 조합 요리 UI, 2026-09-24 리빌드).
    /// 참조 계획서: docs/UI_TOOLKIT_MIGRATION.md + Figma 'crafting-panel' 요리 변형.
    ///
    /// [기능 — Figma 3-slot flow]
    ///   ① 상단: 재료 슬롯 3개(재료 1/2/3) + 흐름 화살표(→) + 결과 미리보기 슬롯.
    ///   ② 성공률 라벨: RecipeCatalog.FindRecipe 매칭 시 100%, 미매칭 '조합 없음'.
    ///   ③ 좌측: 레시피 목록(전체/작물/생선/몬스터 탭) — 클릭 시 보유 재료로 슬롯 자동 채움 + 상세 표시.
    ///   ④ 우측: 재료 인벤토리 그리드(Meat/Food/어류 Material) — 클릭 시 첫 빈 슬롯에 배치, 슬롯 우클릭 해제.
    ///   ⑤ COOK: 재료 확인 → RemoveItem(1씩) → 요리 ItemData(id='dish_'+recipe.id) 지급 + EXP.
    ///   카테고리 해석: RecipeCatalog.CropCategory / FishCategory / MonsterCategory (표시명 기반).
    ///   [CookingUTK] 로그.
    ///
    /// 300ms 폴링 갱신 (재료 수량 반영).
    /// </summary>
    public class CookingWindowUTK : UTKWindowBase
    {
        // ===== 싱글턴 / 팩토리 =====
        private static CookingWindowUTK _instance;
        public static CookingWindowUTK Instance => _instance;

        /// <summary>팩토리 — 멱등.</summary>
        public static void Ensure()
        {
            if (_instance != null) return;
            _instance = new CookingWindowUTK();
        }

        /// <summary>요리 창 열기(팩토리 겸용).</summary>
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
        // Verified saved Figma frame 64:2 (crafting-panel), in 1920x1080 canvas pixels.
        // The three panel rectangles are sibling VisualElements inside this one transaction owner.
        public static readonly Rect FigmaBounds = new Rect(144f, 84f, 1632f, 912f);
        public static readonly Rect CraftingPanelBounds = new Rect(144f, 84f, 504f, 912f);
        public static readonly Rect DetailPanelBounds = new Rect(672f, 84f, 576f, 912f);
        public static readonly Rect StoragePanelBounds = new Rect(1272f, 84f, 504f, 912f);
        private const float SlotSize = 76.8f;
        // ── [243차] 셀 내부 진실원 상수화(Figma 64:36/64:38/64:41/64:58) — 테스트 단정용 ──
        private const float InputSlotIconSize = 76.8f;     // [255차 P4-ICON 후속] 입력셀(SlotSize 76.8) 아이콘 = 셀 크기 — 꽉 참 완성(구 33.6 대체, 인셋 0 합동)
        private const float InputSlotIconInset = 0f;       // [255차 P4-ICON] 입력셀 아이콘 인셋 0 — 셀 꽉 참(구 21.6 중앙 대체)
        private const float CountTopInset = 55.2f;         // 64:41 Count top 55.2
        private const float ResultSlotIconSize = 91.2f;    // [255차 P4-ICON 후속] 결과셀(91.2 — _resultCell.style.width 실측) 아이콘 = 셀 크기 — 꽉 참 완성(구 43.2 대체, 인셋 0 합동)
        private const float ResultSlotIconInset = 0f;      // [255차 P4-ICON] 결과셀 아이콘 인셋 0 — 셀 꽉 참(구 24 중앙 대체)

        // ── [수리] 슬롯 셀 스킨 3종 진실원(Figma 64:36 입력·64:58 결과·64:199 스토리지) — 테스트 단정용 ──
        //    셀 프레임 r9.6 · fill #21262D@0.6(결과셀 #30363D@0.8) · stroke #30363D@0.502 1.2(144차 공용 어휘).
        //    .utk-slot USS 기본(#0D1015@0.902·2px)을 셀 생성부 인라인으로 교체 — 244차 레시피 행 64:72 선례 복제.
        private static readonly Color SlotCellFill = new Color(0x21 / 255f, 0x26 / 255f, 0x2D / 255f, 0.6f);      // 64:36/64:199 셀 fill
        private static readonly Color ResultCellFill = new Color(0x30 / 255f, 0x36 / 255f, 0x3D / 255f, 0.8f);   // 64:58 결과셀 fill
        private const float StorageCellIconSize = 81.6f;    // [255차 P4-ICON 후속] 스토리지 셀(81.6 — MakeStorageGrid 셀 실측) 아이콘 = 셀 크기 — 꽉 참 완성(구 38.4 대체, 인셋 0 합동)
        private const float StorageCellIconInset = 0f;      // [255차 P4-ICON] 스토리지 셀 아이콘 인셋 0 — 셀 꽉 참(구 21.6 중앙 대체)
        private const float CountRightInset = 7f;           // 64:41/47/53 Count 우측 인셋 6.8~7.2 → ≈7(대조표 수리방향)

        // ── [244차] 요리 레시피 행 슬롯(64:72) 내부 진실원 — 테스트 단정용 상수화 ──
        //    셀 프레임 r9.6 · fill #21262D@0.6 · stroke #30363D@0.5 1.2(144차 공용 어휘) + 아이콘 = 셀 크기 52.8 꽉 참([255차 P4-ICON 후속], 인셋 0 — 구 24²@14.4 대체).
        private static readonly Color RecipeRowCellFill = new Color(0x21 / 255f, 0x26 / 255f, 0x2D / 255f, 0.6f);   // #21262D@0.6 — 64:72 셀 프레임 fill
        private const float RecipeRowCellIconSize = 52.8f;  // [255차 P4-ICON 후속] 64:72 레시피 행 셀(52.8) 아이콘 = 셀 크기 — 꽉 참 완성(구 24 대체, 인셋 0 합동)
        private const float RecipeRowCellIconInset = 0f;    // [255차 P4-ICON] 64:72 아이콘 인셋 0 — 셀 꽉 참(구 14.4 중앙 대체)
        public const int StoragePlaceholderCount = 25;
        private const int StorageGridColumns = 5;
        private const long RefreshMs = 300L;
        private const float InnerLeft = 24f;
        private const float InnerWidth = 456f;
        private static readonly Rect HeaderLocalBounds = new Rect(24f, 24f, 456f, 52.8f);
        // [수리] 64:119 Detail PanelHeader w=528(24,24,528,52.8) — 공용 456과 Δ72(상세 패널 576폭 전용).
        private static readonly Rect DetailHeaderLocalBounds = new Rect(24f, 24f, 528f, 52.8f);
        private static readonly Rect TabsLocalBounds = new Rect(24f, 96f, 456f, 37.2f);
        private static readonly Rect CombinationLocalBounds = new Rect(24f, 152.4f, 456f, 194.4f);
        private static readonly Rect RecipeLocalBounds = new Rect(24f, 386.4f, 456f, 419.2f);
        // [144차 P2-COOK C20] 64:103 CraftFooter (24,825,456,63.2) — 구식 824.8 교정.
        private static readonly Rect FooterLocalBounds = new Rect(24f, 825f, 456f, 63.2f);
        private static readonly Rect DetailNameLocalBounds = new Rect(24f, 96f, 528f, 75.6f);
        private static readonly Rect DetailImageLocalBounds = new Rect(24f, 190.8f, 528f, 384f);
        private static readonly Rect DetailDescriptionLocalBounds = new Rect(24f, 594f, 528f, 294f);
        private static readonly Rect StorageStatsLocalBounds = new Rect(24f, 96f, 456f, 24.6f);
        // [270차 Phase A1] 스펙 §1 분류 칩 — 창별 규약(요리): 칩1 '재료' = 기존 필터 로직 그대로(262차 Phase D 전 아이템 표시 연속) /
        // 칩2 '음식' = 결과 카테고리 Food. 진실원(지오메트리/색)은 CraftBenchBaseUTK.StorageChip* 단일소스.
        private const string StorageChipPrimaryLabel = "재료";
        private const string StorageChipSecondaryLabel = "음식";
        private static readonly PlayerInventory.ItemCategory[] StorageChipSecondaryCategories =
            { PlayerInventory.ItemCategory.Food };
        private static readonly Rect StorageGridLocalBounds = new Rect(24f, 139.8f, 456f, 537.6f);
        private static readonly Rect StorageFooterLocalBounds = new Rect(24f, 696.6f, 456f, 56f);

        // ===== 레시피 탭 필터 =====
        private enum RecipeTab { All, Crop, Fish, Monster }

        // ===== 상태 =====
        private readonly PlayerInventory.ItemData[] _slots = new PlayerInventory.ItemData[3];
        private RecipeTab _tab = RecipeTab.All;
        private RecipeCatalog.RecipeDef? _selectedRecipe;
        // ── [246차] 고스트 프리뷰 상태 — 좌클릭=보기/설명 · 우클릭=배치/제거 UX(사용자 승인 2026-12-02) ──
        //    구 SelectRecipe 인벤 자동 채움 폐지 → 레시피 선택 시 슬롯 3칸에 필요 cats 대표 재료를 반투명 고스트로 표시.
        private RecipeCatalog.RecipeDef? _ghostRecipe;   // 고스트 표시 대상 레시피(선택 상태 — 폴링 갱신 대응)
        private readonly PlayerInventory.ItemData[] _ghostItems = new PlayerInventory.ItemData[3];   // 슬롯별 대표 재료(인벤 보유분 스캔, 부재 시 null=테두리만)
        private PlayerInventory.ItemData _detailOverride;   // 좌클릭 선택 재료 상세 — 배치/제거/재선택 시 해제(폴링 갱신에도 유지)

        // ===== 레퍼런스 =====
        private readonly Label[] _slotLabels = new Label[3];
        private readonly UTKSlot[] _slotCells = new UTKSlot[3];
        private UTKSlot _resultCell;
        private Label _resultNameLabel;
        private Label _rateValueLabel;               // [144차 P2-COOK C14] EstimatedRate 우측 값 라벨(GeistMono700 #56D364)
        private VisualElement _tabsHost;             // [144차 P2-COOK C5] 탭바 호스트 — (24,96,456,37.2) 상단
        private string _selectedRecipeId;            // [144차 P2-COOK C19] 목록 선택 행 추적(SELECTED 배지)
        private Label _detailEnNameLabel;            // [144차 P2-COOK C25] 영문 아이템명 슬롯(데이터 부재 → "—")
        private VisualElement _detailTierBadgeHost;  // [144차 P2-COOK C26] 등급 배지 호스트(UTKTheme.CreateTierBadge)
        // [144차 P2-COOK C14/C31] Figma 진실치 값색 — 64:65 #56D364 / 64:164 #FF7B72.
        private static readonly Color CookValueGreen = new Color(0x56 / 255f, 0xD3 / 255f, 0x64 / 255f, 1f);
        // [270차 Phase C] CookStatRed 폐지 — StatsGrid 값색 전용이었다(서술형 전환으로 소비처 소멸).
        private static Font _geistMonoFont;          // [144차 P2-COOK C14/C19/C31] GeistMono 폴백 캐시
        private Label _detailLabel;
        // [270차 Phase C] _detailStats 폐지 — 분리형 StatsGrid 행 제거(서술형 설명 1건 전환).
        private PlayerInventory.ItemData _selectedDetailItem;
        private VisualElement _recipeListHost;
        private VisualElement _ingGridHost;
        private VisualElement _craftPanel;
        private readonly CraftCompletionFxPlayer _craftFx = new CraftCompletionFxPlayer();   // [241차] 공용 연출 플레이어 — 순수 장식(로직 결합 금지), 크래프트 계열 전 창 공용
        private VisualElement _detailPanel;
        private VisualElement _storagePanel;
        private VisualElement _detailItemIcon;
        private Label _detailDescriptionLabel;
        // [270차 Phase C] _detailEffectsLabel/_detailIngredients 폐지 — 분리형 StatsGrid(효과·재료 StatRow) 제거, 서술형 설명 1건으로 전환.
        private Label _messageLabel;
        private IVisualElementScheduledItem _refreshTask;
        // ── [252차 P-D 후속] 프로브 전용 — 보유재료(저장고) 그리드 rect 실측 덤프 상태(로직/값/분기 무변경) ──
        private bool _cookStorageRectDumped;                            // 개방 세션당 첫 덤프 완료 플래그 — 폴링(300ms) 재덤프 스팸 방지
        private int _cookStorageRectProbeTicksWaited;                   // 같은 프레임 틱 스킵 카운터 — Show 프레임 레이아웃 완료 후 실측 보장
        private IVisualElementScheduledItem _cookStorageRectProbeTask;  // StartingIn(1)+Every(1) 2틱 프로토콜 — tick1 스킵/tick2 덤프(벤치 T-G 선례 이식)
        private VisualElement _canvasLayoutRoot;

        private CookingWindowUTK() : base("🍳 요리 테이블", FigmaBounds.size, UTKWindowChrome.Frameless)
        {
            // One frameless owner retains the RecipeCatalog transaction and ESC lifecycle; its
            // three positioned panel roots reproduce the sibling composition from Figma 64:2.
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
            BuildTabBar();      // [144차 P2-COOK C5] 탭바 (24,96,456,37.2) 상단 이동(하단 레시피 섹션 내장 폐기)
            BuildSlotRow();
            BuildRateLabel();
            BuildMainSplit();
            BuildFooter();
            BuildStoragePanelContents();

            ApplyUIToolkitFont(this);

            RefreshAll();
            style.display = DisplayStyle.None;
            Debug.Log("[CookingUTK] 요리 창 생성됨 (3슬롯 카테고리 조합)");
        }

        private void BuildPanelRoots()
        {
            _craftPanel = CreatePanel("cooking-craft-panel", "Craft", CraftingPanelBounds);
            _detailPanel = CreatePanel("cooking-detail-panel", "Detail", DetailPanelBounds);
            _storagePanel = CreatePanel("cooking-storage-panel", "Storage", StoragePanelBounds);
            // [270차 A2] 코너 데칼 신설 — 원장 DecalTL/TR/BL/BR 14.4²×3패널(#58A6FF w1.8, 레거시 안쪽 모드)
            UTKTheme.AddCornerDecals(_craftPanel, 14.4f, 1.8f, "#58A6FF", outsideCorner: false);
            UTKTheme.AddCornerDecals(_detailPanel, 14.4f, 1.8f, "#58A6FF", outsideCorner: false);
            UTKTheme.AddCornerDecals(_storagePanel, 14.4f, 1.8f, "#58A6FF", outsideCorner: false);
            _content.Add(_craftPanel);
            _content.Add(_detailPanel);
            _content.Add(_storagePanel);

            // Reparent the existing widgets' owning containers; event handlers and recipe state remain
            // on this single CookingWindowUTK instance.
            _craftPanel.style.flexDirection = FlexDirection.Column;
            _detailPanel.style.flexDirection = FlexDirection.Column;
            _storagePanel.style.flexDirection = FlexDirection.Column;
        }

        private static VisualElement CreatePanel(string elementName, string title, Rect bounds)
        {
            var panel = new VisualElement { name = elementName };
            panel.AddToClassList("cooking-panel");
            panel.style.position = Position.Absolute;
            panel.style.left = bounds.x - FigmaBounds.x;
            panel.style.top = bounds.y - FigmaBounds.y;
            panel.style.overflow = Overflow.Hidden;
            panel.style.width = bounds.width;
            panel.style.height = bounds.height;
            panel.style.paddingLeft = panel.style.paddingRight = 0f;
            panel.style.paddingTop = panel.style.paddingBottom = 0f;
            UTKTheme.ApplyFigmaGlass(panel);   // [Figma 64:2 글래스] @0.85 + #30363D@0.5 1.2px + r14.4
            return panel;
        }

        private void BuildPanelHeaders()
        {
            AddPanelHeader(_craftPanel, "요리 제작", "COOKING", HeaderLocalBounds, true);
            AddPanelHeader(_detailPanel, "요리 정보", "RECIPE", DetailHeaderLocalBounds, true);   // [144차 P2-COOK C22] 64:121-122 진실 문구 · [수리] 64:119 헤더 폭 456→528
            AddPanelHeader(_storagePanel, "재료 가방", "INGREDIENTS", HeaderLocalBounds, true);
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
            // [Figma 64:2 PanelHeader] 제목 24/700 + 영문 서브 14.4/500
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
                closeButton.name = "cooking-close-button";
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
            var grid = new VisualElement { name = "cooking-storage-grid" };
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
                var placeholder = new VisualElement { name = "cooking-storage-placeholder-" + i };
                placeholder.AddToClassList("cooking-storage-placeholder");
                placeholder.style.width = 81.6f;
                placeholder.style.height = 81.6f;
                placeholder.style.flexShrink = 0f;
                placeholder.style.marginLeft = 0f;
                placeholder.style.marginTop = 0f;
                placeholder.style.marginRight = (i % StorageGridColumns == StorageGridColumns - 1) ? 0f : 9.6f;
                // [Figma 64:2 GridRow pitch 91.2] 모든 셀 세로 gap 9.6 — 마지막 행도 다음 행 예약 간격 유지
                placeholder.style.marginBottom = 9.6f;
                // [수리] 스토리지 셀 스킨 — Figma 64:199 fill #21262D@0.6 · stroke #30363D@0.502 1.2 · r9.6.
                //   (구 PanelSub 단색 #21262D@1.0 / Stroke #2E343D 1px / radius 부재 — 242차 벤치 64:337 선례 동형 수리).
                placeholder.style.backgroundColor = new StyleColor(SlotCellFill);
                UTKTheme.ApplyElementBorder(placeholder);
                UTKTheme.ApplyRadius(placeholder, 9.6f);
                // [144차 P2-COOK C37] 64:274-276 빈셀 circle-dashed 28.8 @(26,27) 근사 — ◇ 글리프 폐기.
                // (V3 SetEmptyIcon 38.4 진실치는 loot 전용 — 본 창은 64:274 진실 28.8 @(26,27) 직접 근사)
                var emptyMark = new VisualElement { name = "cooking-empty-slot-mark-" + i, pickingMode = PickingMode.Ignore };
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

        /// <summary>[270차 Phase A1] 칩2 카테고리 매칭 — 창별 StorageChipSecondaryCategories(요리=Food) 단일소스.</summary>
        private static bool IsStorageChipCategory(PlayerInventory.ItemCategory category)
        {
            var cats = StorageChipSecondaryCategories;
            for (int i = 0; i < cats.Length; i++)
                if (cats[i] == category) return true;
            return false;
        }

        /// <summary>[270차 Phase B] 조합 성공 → 결과 카테고리가 칩2(Food) 매칭이면 칩1(재료)에서 칩2로 자동 전환.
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
                    // [262차 Phase D] 재료 전용 필터 제거 — 전 아이템 표시(요리 결과 포함).
                    // 재료가방(저장고 그리드)=PlayerInventory 뷰 — CraftCook 인벤 AddItem 결과가 그대로 뜬다.
                    // [270차 Phase A1] 분류 칩 필터 — 칩1 '재료' = 재료 카테고리 필터 [270차 수리] / 칩2 '음식' = Food만 표출.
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
            // [144차 P2-COOK C38/C39] 무게 데이터 부재 → 값 "—" 슬롯(위조 금지 D7) — 슬롯 점유율은 트랙 fill로만 표기.
            _storagePanel.Q<Label>("cooking-storage-weight-value").text = "—";
            _storageCapacityFill.style.width = capacity > 0
                ? Mathf.Min(InnerWidth, InnerWidth * occupiedSlots / (float)capacity)
                : 0f;
            for (int i = 0; i < StoragePlaceholderCount; i++)
            {
                VisualElement cell = _storageCells[i];
                bool hasItem = i < items.Count;
                var emptyMark = cell.Q<VisualElement>("cooking-empty-slot-mark-" + i);
                if (emptyMark != null) emptyMark.style.display = hasItem ? DisplayStyle.None : DisplayStyle.Flex;
            }

            int fixedCount = Mathf.Min(items.Count, StoragePlaceholderCount);
            for (int i = 0; i < fixedCount; i++)
            {
                var ingredient = items[i].item;
                var entry = new UTKSlot();
                entry.name = "cooking-storage-item-" + i;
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
                // [수리] 점유 셀 — 100% 오버레이 슬롯이 .utk-slot USS 배경(#0D1015@0.902·2px)으로 셀 프레임을 덮으므로
                // 셀과 동일 프레임 스타일(bg/r9.6/stroke 1.2)을 슬롯 인스턴스에도 지정(242차 벤치 64:337 선례, Figma 64:199).
                entry.style.backgroundColor = new StyleColor(SlotCellFill);
                UTKTheme.ApplyElementBorder(entry);
                UTKTheme.ApplyRadius(entry, 9.6f);
                entry.SetIcon(ItemIconDatabase.GetOrCreateIcon(items[i].item));
                entry.SetCount(items[i].count);
                entry.SetRank(UTKRarity.ClassForIndex((int)items[i].item.rarity));
                // [255차 P4-ICON 후속] 셀 내부 지오메트리 — 아이콘 = 셀 크기 81.6 꽉 참(인셋 0, Figma 64:201 셀). 구 38.4² 중앙(21.6)·100% 채움 폐기.
                entry.ApplyFigmaSlotGeometry(StorageCellIconSize, StorageCellIconInset);
                // [수리] 보유셀 상단 스트립 h3.6(64:200) — 재료 등급 실데이터(TierColorFor, 위조 금지).
                entry.SetTierStrip(true, TierColorFor((int)items[i].item.rarity));
                entry.tooltip = items[i].item.displayName;
                entry.pickingMode = PickingMode.Position;
                entry.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button == 1)
                        PlaceIngredient(ingredient);   // [246차] 우클릭 = 배치 (좌클릭 반전)
                    else if (evt.button == 0)
                    {
                        _detailOverride = ingredient;   // [246차] 좌클릭 = 재료 상세 오버라이드
                        ShowIngredientDetail(ingredient);
                    }
                });
                _storageCells[i].Add(entry);
            }
            for (int i = StoragePlaceholderCount; i < items.Count; i++)
            {
                var entry = new UTKSlot();
                entry.name = "cooking-storage-item-overflow-" + (i - StoragePlaceholderCount);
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

        // =====================================================================
        //  [252차 P-D 후속] 프로브 전용 — 보유재료(저장고) 그리드 rect 실측 덤프
        //  로직/값/분기 무변경 — 진단 로그 추가만(부모 QA 게이트 대상). 요리창은
        //  CraftBenchBaseUTK 파생이 아니어서 벤치 [CraftStorageRect] 덤프가 미발화 →
        //  선례(CraftBenchBaseUTK [252차 T-C/T-G])를 이식해 측정 커버 확장.
        //  개방(Show) 후 attach 프레임의 레이아웃이 끝난 다음 틱에 1회 덤프, 이후 갱신은 무음.
        // =====================================================================

        /// <summary>[252차] 그리드 실측 덤프 틱 — 첫 틱(같은 프레임 가능)은 스킵, 둘째 틱(=다음 프레임)에 1회 덤프.
        /// 벤치 T-G 선례: Every(1) 반복으로 둘째 틱 존재 보장(단발 스케줄은 첫 틱을 스킵에 소진해 덤프 미발화).</summary>
        private void DumpCookStorageRectProbe()
        {
            if (_cookStorageRectProbeTicksWaited == 0)
            {
                _cookStorageRectProbeTicksWaited++;   // Show 프레임 틱 스킵 — 레이아웃 1패스 이후 실측(1프레임 지연 보장)
                return;
            }
            StopCookStorageRectProbeTask();           // 원샷 — 잔여 반복 틱 정지
            if (_cookStorageRectDumped || !IsOpen) return;
            _cookStorageRectDumped = true;
            var cell0 = _storageCells[0];
            var grid = cell0 != null ? cell0.parent : null;
            if (grid == null)
            {
                Debug.Log("[252차] [CookStorageRect] skip: 그리드 미부착 cells=" + _storageCells.Length);
                return;
            }
            var cell1 = _storageCells[1];
            var cell5 = _storageCells[5];    // 행요소 없음(flex 직접 wrap) — 둘째 행 첫 셀로 행 피치 실측
            var cell24 = _storageCells[StoragePlaceholderCount - 1];
            float pitchX = cell1 != null ? cell1.worldBound.x - cell0.worldBound.x : float.NaN;
            float pitchY = cell5 != null ? cell5.worldBound.y - cell0.worldBound.y : float.NaN;
            // expected — StorageGridLocalBounds(캔버스 진실원)+[144차] 상수 계산값: 셀 81.6·gap 9.6·stride 91.2,
            // c0은 그리드 원점(grid 패딩 0), c24는 c0+(4×91.2, 4×91.2). deltaC0 = 실측−기대(부모 오프셋/마진 이중부여 정량화).
            const float cookStorageCell = 81.6f;   // MakeStorageGrid 리터럴 동일값 — 신규 클래스 상수 없이 지역 const(프로브 전용)
            const float cookStorageGap = 9.6f;
            float stride = cookStorageCell + cookStorageGap;
            Rect expC0 = new Rect(grid.worldBound.x, grid.worldBound.y, cookStorageCell, cookStorageCell);
            Rect expC24 = new Rect(expC0.x + 4f * stride, expC0.y + 4f * stride, cookStorageCell, cookStorageCell);
            var p2 = grid.parent != null ? grid.parent.parent : null;
            var p3 = p2 != null ? p2.parent : null;
            Debug.Log("[252차] [CookStorageRect] 완료=1 cells=" + _storageCells.Length + "(" + grid.childCount + ")"
                + " grid=" + grid.worldBound
                + " rows=(행요소 없음-직접wrap; c5=" + DescribeProbeElement(cell5)
                + " pitchX=" + pitchX.ToString("F2") + " pitchY=" + pitchY.ToString("F2") + ")"
                + " c0=" + cell0.worldBound + " c1=" + cell1.worldBound + " c24=" + cell24.worldBound
                + " expected=StorageGridLocalBounds" + StorageGridLocalBounds
                + " cell=" + cookStorageCell + " gap=" + cookStorageGap + " stride=" + stride.ToString("F1")
                + " expC0=" + expC0 + " expC24=" + expC24
                + " deltaC0=(" + (cell0.worldBound.x - expC0.x).ToString("F2") + "," + (cell0.worldBound.y - expC0.y).ToString("F2") + ")"
                + " chain=p1:" + DescribeProbeElement(grid.parent) + " → p2:" + DescribeProbeElement(p2) + " → p3:" + DescribeProbeElement(p3)
                + " scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        }

        /// <summary>[252차] 프로브 스케줄 정지(멱등) — 덤프 후/창 닫힘 시 잔여 틱 제거(선례: StopRefreshLoop Pause).</summary>
        private void StopCookStorageRectProbeTask()
        {
            if (_cookStorageRectProbeTask == null) return;
            _cookStorageRectProbeTask.Pause();
            _cookStorageRectProbeTask = null;
        }

        /// <summary>[252차] 부모 체인 덤프용 — name(클래스)@worldBound 한 줄 서식(진단 전용).</summary>
        private static string DescribeProbeElement(VisualElement element)
        {
            return element == null ? "null" : element.name + "(" + element.GetType().Name + ")@" + element.worldBound;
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
            // [270차 Phase A1] 64:193 StorageStats 행 — 구 BadgeItem(64:194 '보유 재료 리스트' 배지)은 원장에서 분류 칩
            // 컨테이너로 승계(64:194 노드가 '재료' 칩으로 재이용) → 배지 채움/패딩/섹션 텍스트 폐지, 행 프레임은 무채움.
            // 칩 지오메트리/색/클릭은 공용 진실원(CraftBenchBaseUTK.BuildStorageChipRow) 단일소스 — 우측 capacity 라벨은 기존 유지.
            var statsBadge = new VisualElement { name = "cooking-storage-stats-badge" };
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
            _storageCapacityLabel = new Label("사용 슬롯: 0 / 25") { name = "cooking-storage-capacity" };
            _storageCapacityLabel.style.position = Position.Absolute;
            _storageCapacityLabel.style.right = InnerLeft;
            _storageCapacityLabel.style.top = 93f;   // [144차 P2-COOK C35] capacity top 96→93
            _storageCapacityLabel.style.width = 140f;
            _storageCapacityLabel.style.height = StorageStatsLocalBounds.height;
            _storageCapacityLabel.style.fontSize = 14.4f;   // [144차 P2-COOK C35] 12→14.4(GeistMono400 폴백)
            _storageCapacityLabel.style.unityFont = GetGeistMonoFont();
            _storageCapacityLabel.style.color = new StyleColor(UTKColor.TextSecondary);
            _storageCapacityLabel.style.unityTextAlign = TextAnchor.MiddleRight;
            _storagePanel.Add(_storageCapacityLabel);

            _storageScroll = new ScrollView(ScrollViewMode.Vertical) { name = "cooking-storage-scroll" };
            _storageScroll.style.position = Position.Absolute;
            _storageScroll.style.left = StorageGridLocalBounds.x;
            _storageScroll.style.top = StorageGridLocalBounds.y;
            _storageScroll.style.width = StorageGridLocalBounds.width;
            _storageScroll.style.height = StorageGridLocalBounds.height;
            _storagePanel.Add(_storageScroll);
            var content = _storageScroll.contentContainer;
            content.style.width = StorageGridLocalBounds.width;
            content.Add(MakeStorageGrid());
            _storageItemsHost = new VisualElement { name = "cooking-storage-overflow" };
            _storageItemsHost.style.position = Position.Absolute;
            _storageItemsHost.style.top = StorageGridLocalBounds.height + 12f;
            _storageItemsHost.style.left = 0f;
            _storageItemsHost.style.flexDirection = FlexDirection.Row;
            _storageItemsHost.style.flexWrap = Wrap.Wrap;
            _storageItemsHost.style.width = StorageGridLocalBounds.width;
            content.Add(_storageItemsHost);

            var footer = new VisualElement { name = "cooking-storage-footer" };
            footer.style.position = Position.Absolute;
            footer.style.left = StorageFooterLocalBounds.x;
            footer.style.top = StorageFooterLocalBounds.y;
            footer.style.width = StorageFooterLocalBounds.width;
            footer.style.height = StorageFooterLocalBounds.height;
            footer.style.flexShrink = 0f;
            footer.style.flexDirection = FlexDirection.Column;
            // [수리] 64:327 StorageFooter stroke #30363D@0.502 1.2 — 보더 신설(구 무보더).
            UTKTheme.ApplyElementBorder(footer);

            var weightRow = new VisualElement { name = "cooking-storage-capacity-row" };
            weightRow.style.position = Position.Absolute;
            weightRow.style.left = 0f;
            weightRow.style.top = 14f;   // [144차 P2-COOK C38] 64:328 top 14
            weightRow.style.width = InnerWidth;
            weightRow.style.height = 20f;
            weightRow.style.flexDirection = FlexDirection.Row;
            weightRow.style.alignItems = Align.Center;
            weightRow.style.justifyContent = Justify.SpaceBetween;
            // [수리] 64:332 문구 "가방 적재 중량"(WeaponForge StorageFooterWeightLabel 63:302 동일 문구) — 구 "재료 적재 중량" 폐기.
            // 값은 무게 데이터 부재 → "—" 슬롯 유지(D7).
            var weightTitle = new Label("가방 적재 중량") { name = "cooking-storage-weight-title" };
            weightTitle.style.fontSize = 15.6f;   // [C38] 12→15.6
            weightTitle.style.color = new StyleColor(UTKColor.TextSecondary);
            weightRow.Add(weightTitle);
            var weightValue = new Label("—") { name = "cooking-storage-weight-value" };
            weightValue.style.fontSize = 15.6f;   // [C38] 12→15.6
            weightValue.style.unityFont = GetGeistMonoFont();             // GeistMono700(UIFont 폴백)
            weightValue.style.unityFontStyleAndWeight = FontStyle.Bold;
            weightValue.style.color = new StyleColor(UTKTheme.Accent);    // [C38] #58A6FF
            weightRow.Add(weightValue);
            footer.Add(weightRow);

            var track = new VisualElement { name = "cooking-storage-progress-track" };
            track.style.position = Position.Absolute;
            track.style.left = 0f;
            track.style.top = 48f;   // [144차 P2-COOK C38] 34.4→48
            track.style.width = InnerWidth;
            track.style.height = 7.2f;
            track.style.backgroundColor = new StyleColor(new Color(1f, 1f, 1f, 0.078f));   // [144차 P2-COOK C38] #FFFFFF@0.078
            track.style.borderTopLeftRadius = track.style.borderTopRightRadius = 3.6f;
            track.style.borderBottomLeftRadius = track.style.borderBottomRightRadius = 3.6f;
            _storageCapacityFill = new VisualElement { name = "cooking-storage-progress-fill" };
            _storageCapacityFill.style.height = 7.2f;
            _storageCapacityFill.style.width = 0f;
            _storageCapacityFill.style.backgroundColor = new StyleColor(UTKTheme.Accent);   // [144차 P2-COOK C38] #E3B341→#58A6FF
            _storageCapacityFill.style.borderTopLeftRadius = _storageCapacityFill.style.borderTopRightRadius = 3.6f;
            _storageCapacityFill.style.borderBottomLeftRadius = _storageCapacityFill.style.borderBottomRightRadius = 3.6f;
            track.Add(_storageCapacityFill);
            footer.Add(track);
            _storagePanel.Add(footer);
        }

        // =====================================================================
        //  UI 빌드 — Figma crafting-panel 요리 변형
        // =====================================================================

        /// <summary>상단: 재료 3슬롯 + → + 결과 슬롯.</summary>
        private void BuildSlotRow()
        {
            var section = new VisualElement { name = "cooking-combination-section" };
            section.style.position = Position.Absolute;
            section.style.left = CombinationLocalBounds.x;
            section.style.top = CombinationLocalBounds.y;
            section.style.width = CombinationLocalBounds.width;
            section.style.height = CombinationLocalBounds.height;
            // [144차 P2-COOK C8] 64:32 bg #FFFFFF@0.012 + 크롬 보더 1.2 + r9.6(PanelSub 단색/1px Stroke 폐기).
            section.style.backgroundColor = new StyleColor(new Color(1f, 1f, 1f, 0.012f));
            UTKTheme.ApplyElementBorder(section);
            UTKTheme.ApplyRadius(section, 9.6f);
            _craftPanel.Add(section);
            var sectionTitle = new Label("요리 레시피 슬롯");
            sectionTitle.style.position = Position.Absolute;
            sectionTitle.style.left = 19.2f;
            sectionTitle.style.top = 19.2f;
            sectionTitle.style.fontSize = UTKTheme.FontTab;                    // [Figma] 14.4/700 #58A6FF
            sectionTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            sectionTitle.style.color = new StyleColor(UTKTheme.Accent);   // [144차 P2-COOK C9] AccentRare #E3B341→#58A6FF
            section.Add(sectionTitle);

            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var holder = new VisualElement { name = "cooking-input-holder-" + idx };
                holder.style.position = Position.Absolute;
                holder.style.left = 19.2f + i * 84f;
                holder.style.top = 57.8f;
                holder.style.width = SlotSize;
                holder.style.height = SlotSize;
                holder.style.alignItems = Align.Center;
                section.Add(holder);

                var cell = new UTKSlot { name = "cooking-input-slot-" + idx };
                cell.style.width = SlotSize;
                cell.style.height = SlotSize;
                // [수리] 입력셀 스킨 — Figma 64:36 fill #21262D@0.6 · stroke #30363D@0.502 1.2 · r9.6
                //   (.utk-slot USS 기본 #0D1015@0.902·2px 교체 — 244차 레시피 행 64:72 선례 복제).
                cell.style.backgroundColor = new StyleColor(SlotCellFill);
                UTKTheme.ApplyElementBorder(cell);
                UTKTheme.ApplyRadius(cell, 9.6f);
                // [255차 P4-ICON 후속] 입력셀 내부 지오메트리 — 아이콘 = 셀 크기 76.8 꽉 참(인셋 0, Figma 64:38 셀). 구 33.6² 중앙(21.6) 대체.
                cell.ApplyFigmaSlotGeometry(InputSlotIconSize, InputSlotIconInset);
                holder.Add(cell);
                _slotCells[i] = cell;

                var lbl = new Label("—") { name = "cooking-input-count-" + idx };
                lbl.style.position = Position.Absolute;
                lbl.style.top = CountTopInset;   // [243차] 64:41 Count top 55→55.2(진실치 소수 1자리, CountTopInset=55.2f)
                // [수리] 64:41/47/53 Count 우측정렬 — 우측 인셋 6.8~7.2 → ≈7(구 left 0·width 76.8·MiddleCenter 폐기, Δx 최대 ≈19.2).
                lbl.style.right = CountRightInset;
                lbl.style.height = 17f;
                lbl.style.fontSize = 13.2f;   // [144차 P2-COOK C11] 12→13.2(GeistMono600 폴백)
                lbl.style.unityFont = GetGeistMonoFont();
                lbl.style.color = new StyleColor(UTKColor.TextSecondary);
                lbl.style.unityTextAlign = TextAnchor.UpperRight;   // [수리] 우측정렬(구 MiddleCenter)
                holder.Add(lbl);
                _slotLabels[i] = lbl;

                cell.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button == 0)
                    {
                        _detailOverride = _slots[idx] ?? _ghostItems[idx];   // [246차] 좌클릭 = 배치 재료(엔 고스트 대표) 상세 오버라이드
                        if (_detailOverride != null)
                            ShowIngredientDetail(_detailOverride);
                    }
                    else if (evt.button == 1)
                    {
                        _detailOverride = null;   // [246차] 우클릭 = 슬롯 해제 + 상세 오버라이드 해제
                        _slots[idx] = null;
                        RefreshAll();
                    }
                });
            }

            var arrow = new Label("→") { name = "cooking-flow-arrow" };
            arrow.style.position = Position.Absolute;
            arrow.style.left = 278.4f;
            arrow.style.top = 86f;   // [144차 P2-COOK C12] 64:54 FlowArrow y 70→86
            arrow.style.fontSize = 21.6f;
            arrow.style.color = new StyleColor(UTKTheme.Accent);   // [144차 P2-COOK C12] #E3B341→#58A6FF
            section.Add(arrow);

            var resultHolder = new VisualElement { name = "cooking-result-holder" };
            resultHolder.style.position = Position.Absolute;
            resultHolder.style.left = 321.6f;
            resultHolder.style.top = 50.6f;
            resultHolder.style.width = 91.2f;
            resultHolder.style.height = 91.2f;
            resultHolder.style.alignItems = Align.Center;
            section.Add(resultHolder);
            _resultCell = new UTKSlot { name = "cooking-result-slot" };
            _resultCell.style.width = 91.2f;
            _resultCell.style.height = 91.2f;
            // [수리] 64:58 결과셀 fill #30363D@0.8(.utk-slot USS 기본 #0D1015@0.902 교체 — 보더 Accent 1.8·r9.6은 기존 일치).
            _resultCell.style.backgroundColor = new StyleColor(ResultCellFill);
            UTKTheme.ApplyElementBorder(_resultCell, UTKTheme.Accent, 1.8f);   // [144차 P2-COOK C13] 64:58 #58A6FF 1.8(UTKSlot 기본 2px #2E343D 교체)
            // [255차 P4-ICON 후속] 결과셀 내부 지오메트리 — 아이콘 = 셀 크기 91.2 꽉 참(인셋 0, Figma 64:58 셀). 구 43.2² 중앙(24) 대체.
            // 결과셀 카운트는 Figma 64:58에 노드가 없으므로 표시하지 않음(SetCount 미호출 — Figma 정합 우선).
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

        /// <summary>[144차 P2-COOK C14] 성공률 행 (슬롯 아래) — 64:63 EstimatedRate 좌/우 분리.
        /// 좌 "조리 성공 확률" 14.4 #8B949E + 우측 값 GeistMono700 #56D364 우측정렬(기존 병합 단일 라벨 폐기).</summary>
        private void BuildRateLabel()
        {
            var rateRow = new VisualElement { name = "cooking-rate" };
            rateRow.style.position = Position.Absolute;
            rateRow.style.left = CombinationLocalBounds.x + 19.2f;
            rateRow.style.top = CombinationLocalBounds.y + 156.6f;   // 64:63 ay=396 → 섹션 로컬 156.6
            rateRow.style.width = 417.6f;
            rateRow.style.height = 19f;
            rateRow.style.flexDirection = FlexDirection.Row;
            rateRow.style.alignItems = Align.Center;
            rateRow.style.justifyContent = Justify.SpaceBetween;
            var rateTitle = new Label("조리 성공 확률") { name = "cooking-rate-title", pickingMode = PickingMode.Ignore };
            rateTitle.style.fontSize = UTKTheme.FontTab;   // 14.4/400
            rateTitle.style.color = new StyleColor(UTKColor.TextSecondary);   // #8B949E
            rateRow.Add(rateTitle);
            _rateValueLabel = new Label("0%") { name = "cooking-rate-value", pickingMode = PickingMode.Ignore };
            _rateValueLabel.style.fontSize = UTKTheme.FontTab;
            _rateValueLabel.style.unityFont = GetGeistMonoFont();             // GeistMono700(UIFont 폴백)
            _rateValueLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _rateValueLabel.style.color = new StyleColor(CookValueGreen);     // [C14] #56D364
            rateRow.Add(_rateValueLabel);
            _craftPanel.Add(rateRow);
        }

        /// <summary>[144차 P2-COOK C5] 탭바 — 64:23 TabContainer (24,96,456,37.2) 상단(하단 레시피 섹션 내장 폐기).</summary>
        private void BuildTabBar()
        {
            _tabsHost = new VisualElement { name = "cooking-recipe-tabs" };
            _tabsHost.style.position = Position.Absolute;
            _tabsHost.style.left = TabsLocalBounds.x;
            _tabsHost.style.top = TabsLocalBounds.y;
            _tabsHost.style.width = TabsLocalBounds.width;
            _tabsHost.style.height = TabsLocalBounds.height;
            _tabsHost.style.flexDirection = FlexDirection.Row;
            _craftPanel.Add(_tabsHost);
            RefreshTabBar();
        }

        /// <summary>탭바 재구축 — 활성/비활성 폭·색 상태 반영(C6/C7).</summary>
        private void RefreshTabBar()
        {
            if (_tabsHost == null) return;
            _tabsHost.Clear();
            AddTab(_tabsHost, "전체", RecipeTab.All, false);
            AddTab(_tabsHost, "주식", RecipeTab.Crop, false);
            AddTab(_tabsHost, "부식", RecipeTab.Fish, false);
            AddTab(_tabsHost, "소스", RecipeTab.Monster, true);
        }

        /// <summary>Craft recipe list and center Detail panel ingredient selection.</summary>
        private void BuildMainSplit()
        {
            // Figma has a left recipe browser and a separate centered detail panel, not a nested split.

            // [144차 P2-COOK C15] 64:66 Divider — (24,366,456,1.2) #30363D@0.502 신설(조합 섹션과 레시피 섹션 사이).
            var sectionDivider = new VisualElement { name = "cooking-section-divider", pickingMode = PickingMode.Ignore };
            sectionDivider.style.position = Position.Absolute;
            sectionDivider.style.left = 24f;
            sectionDivider.style.top = 366f;
            sectionDivider.style.width = 456f;
            sectionDivider.style.height = 1.2f;
            sectionDivider.style.backgroundColor = new StyleColor(UTKTheme.BorderChrome);
            _craftPanel.Add(sectionDivider);

            // ── 좌: Figma recipe list region ──
            var left = new VisualElement { name = "cooking-recipe-list-section" };
            left.style.position = Position.Absolute;
            left.style.left = RecipeLocalBounds.x;
            left.style.top = RecipeLocalBounds.y;
            left.style.width = RecipeLocalBounds.width;
            left.style.height = RecipeLocalBounds.height;
            left.style.flexDirection = FlexDirection.Column;
            left.style.paddingRight = 0f;
            _craftPanel.Add(left);

            var listTitle = new Label("조리 가능한 레시피 목록");
            listTitle.style.position = Position.Absolute;
            listTitle.style.left = 0f;
            listTitle.style.top = 0f;
            listTitle.style.height = 17f;
            listTitle.style.fontSize = UTKTheme.FontTab;        // [144차 P2-COOK C17] 15.6→14.4
            listTitle.style.color = new StyleColor(UTKColor.TextSecondary);   // [C17] TextPrimary→#8B949E
            left.Add(listTitle);

            // 탭바는 [144차 P2-COOK C5] BuildTabBar로 상단 (24,96) 이동 — 하단 내장 폐기.
            var recipeScroll = new ScrollView(ScrollViewMode.Vertical) { name = "cooking-recipe-list" };
            recipeScroll.style.position = Position.Absolute;
            recipeScroll.style.left = 0f;
            recipeScroll.style.top = 27f;          // [144차 P2-COOK C18] 64:69 top → RecipeLocal.y+27 = 413.4
            recipeScroll.style.width = 456f;
            recipeScroll.style.height = 392.6f;    // [C18] 352.2→392.6
            recipeScroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            left.Add(recipeScroll);
            _recipeListHost = recipeScroll.contentContainer;

            var detailName = new VisualElement { name = "cooking-detail-name-section" };
            detailName.style.position = Position.Absolute;
            detailName.style.left = DetailNameLocalBounds.x;
            detailName.style.top = DetailNameLocalBounds.y;
            detailName.style.width = DetailNameLocalBounds.width;
            detailName.style.height = DetailNameLocalBounds.height;
            detailName.style.flexDirection = FlexDirection.Row;
            detailName.style.alignItems = Align.Center;
            detailName.style.justifyContent = Justify.SpaceBetween;
            // [144차 P2-COOK C23] 64:126 ItemNameSection — bg #FFFFFF@0.02 + 크롬 보더 + r9.6 + pad 14.4.
            detailName.style.backgroundColor = new StyleColor(new Color(1f, 1f, 1f, 0.02f));
            UTKTheme.ApplyElementBorder(detailName);
            UTKTheme.ApplyRadius(detailName, 9.6f);
            detailName.style.paddingLeft = detailName.style.paddingRight = 14.4f;
            detailName.style.paddingTop = detailName.style.paddingBottom = 14.4f;
            _detailPanel.Add(detailName);
            var nameGroup = new VisualElement { name = "cooking-detail-name-group" };
            nameGroup.style.flexDirection = FlexDirection.Column;
            nameGroup.style.flexGrow = 1f;
            _detailLabel = new Label("레시피를 선택하세요.") { name = "cooking-selected-detail" };
            _detailLabel.style.fontSize = UTKTheme.FontTitle;   // [Figma] 21.6/700
            _detailLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _detailLabel.style.color = new StyleColor(UTKColor.TextPrimary);
            _detailLabel.style.whiteSpace = WhiteSpace.Normal;
            nameGroup.Add(_detailLabel);
            // [144차 P2-COOK C25] 64:129 영문 아이템명 라벨 — ItemData에 영문명 필드 부재 → "—" 슬롯 표기(위조 금지 D7).
            _detailEnNameLabel = new Label("—") { name = "cooking-detail-en-name", pickingMode = PickingMode.Ignore };
            _detailEnNameLabel.style.fontSize = UTKTheme.FontTab;   // 14.4/400
            _detailEnNameLabel.style.marginTop = 4.8f;              // 64:127 ItemNameGroup gap 4.8
            _detailEnNameLabel.style.color = new StyleColor(UTKColor.TextSecondary);
            nameGroup.Add(_detailEnNameLabel);
            detailName.Add(nameGroup);
            // [144차 P2-COOK C26] 64:130 TierBadge — UTKTheme.CreateTierBadge 사용(플레인 텍스트 폐기).
            // 배지는 선택된 레시피 등급에 맞춰 RefreshRateAndDetail에서 재구축한다.
            _detailTierBadgeHost = new VisualElement { name = "cooking-detail-tier-badge-host" };
            detailName.Add(_detailTierBadgeHost);

            var image = new VisualElement { name = "cooking-detail-image-section" };
            image.style.position = Position.Absolute;
            image.style.left = DetailImageLocalBounds.x;
            image.style.top = DetailImageLocalBounds.y;
            image.style.width = DetailImageLocalBounds.width;
            image.style.height = DetailImageLocalBounds.height;
            // [144차 P2-COOK C27] 64:132 ItemImageSection — bg #FFFFFF@0.012 + 크롬 보더 + r9.6(PanelSub 폐기).
            image.style.backgroundColor = new StyleColor(new Color(1f, 1f, 1f, 0.012f));
            UTKTheme.ApplyElementBorder(image);
            UTKTheme.ApplyRadius(image, 9.6f);
            image.style.alignItems = Align.Center;
            image.style.justifyContent = Justify.Center;
            _detailPanel.Add(image);
            BuildBlueprintVisual(image);   // [144차 P2-COOK C28] 64:133-157 메시 그리드 + 타원 2(아이콘 하층)
            _detailItemIcon = new VisualElement { name = "cooking-detail-item-icon" };
            _detailItemIcon.style.width = 240f;    // [144차 P2-COOK C27] RenderGraphic 240×240(기존 160 교체)
            _detailItemIcon.style.height = 240f;
            image.Add(_detailItemIcon);

            var description = new VisualElement { name = "cooking-detail-description-section" };
            description.style.position = Position.Absolute;
            description.style.left = DetailDescriptionLocalBounds.x;
            description.style.top = DetailDescriptionLocalBounds.y;
            description.style.width = DetailDescriptionLocalBounds.width;
            description.style.height = DetailDescriptionLocalBounds.height;
            description.style.paddingLeft = description.style.paddingRight = 19.2f;
            description.style.paddingTop = 19.2f;
            // [144차 P2-COOK C29] 64:159 DescriptionSection 카드 — bg #FFFFFF@0.02 + 크롬 보더 + r9.6(pad 19.2 유지).
            description.style.backgroundColor = new StyleColor(new Color(1f, 1f, 1f, 0.02f));
            description.style.paddingBottom = 19.2f;
            UTKTheme.ApplyElementBorder(description);
            UTKTheme.ApplyRadius(description, 9.6f);
            _detailPanel.Add(description);
            var detailTitle = new Label("요리 사양 및 조리 정보");
            detailTitle.style.fontSize = UTKTheme.FontRowLabel;   // [Figma] 15.6/700 #58A6FF
            detailTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            detailTitle.style.color = new StyleColor(UTKTheme.Accent);   // [144차 P2-COOK C30] #E3B341→#58A6FF
            description.Add(detailTitle);
            // [270차 Phase C] 분리형 StatsGrid(요리 분류/레시피 재료/효과 StatRow)·divider 폐지 — 사용자 지시:
            // 항목 분리 설명이 아니라 아이템 전체 서술 설명 1건 + 효과 키워드만 강조색(사용자 지시가 원장 StatsGrid에 우선 — Figma 역수정 없음).
            // 서술형 설명 라벨 — 원장 StatsGrid 자리(desc-로컬 y≈51.6, 폭 489.6)부터 확장 배치 + rich text 강조.
            _detailDescriptionLabel = new Label("") { name = "cooking-detail-description" };
            _detailDescriptionLabel.style.whiteSpace = WhiteSpace.Normal;
            _detailDescriptionLabel.style.fontSize = 15.6f;   // [144차 P2-COOK C33] 13.2→15.6(lineH 23.4 설정 금지 — IStyle.lineHeight CS1061 함정)
            _detailDescriptionLabel.style.color = new StyleColor(UTKColor.TextSecondary);
            _detailDescriptionLabel.style.marginTop = 14.8f;   // [270차 Phase C] StatsGrid 자리 y≈51.6 승계(구 64:161 marginTop 14.8)
            _detailDescriptionLabel.enableRichText = true;     // [270차 Phase C] <color> 강조 태그 렌더(Unity 6 TextElement API — dll 실측 존재)
            description.Add(_detailDescriptionLabel);

            _ingGridHost = null; // Figma detail frame owns specs/description, not a second ingredient inventory.
        }

        /// <summary>[144차 P2-COOK C6/C7] 탭 셀 — 64:24-31 활성(fill #58A6FF + 텍스트 #0B0E14, 폭 108.6) /
        /// 비활성(투명 + 크롬 스트로크 + 텍스트 #8B949E, 폭 111) · r7.2 · 15.6/700. UTKButton Secondary(#21262D r3) 폐기.</summary>
        private void AddTab(VisualElement parent, string label, RecipeTab tab, bool isLast)
        {
            bool active = _tab == tab;
            var tabEl = new VisualElement { name = "cooking-recipe-tab-" + tab.ToString().ToLowerInvariant() };
            tabEl.style.width = active ? 108.6f : 111f;   // [C6] 활성 108.6 유지 / 비활성 108.6→111
            tabEl.style.height = 37.2f;
            tabEl.style.alignItems = Align.Center;
            tabEl.style.justifyContent = Justify.Center;
            UTKTheme.ApplyRadius(tabEl, 7.2f);            // [C7] r7.2
            if (active)
            {
                tabEl.style.backgroundColor = new StyleColor(UTKTheme.Accent);          // #58A6FF
            }
            else
            {
                tabEl.style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, 0f)); // 투명
                UTKTheme.ApplyElementBorder(tabEl);                                      // 크롬 스트로크
            }
            var tabLabel = new Label(label) { pickingMode = PickingMode.Ignore };
            tabLabel.style.fontSize = 15.6f;              // [Figma 64:25 TabLabel] 15.6/700
            tabLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            tabLabel.style.color = new StyleColor(active ? UTKTheme.BgBase : UTKColor.TextSecondary);   // [C7] #0B0E14 / #8B949E
            tabEl.Add(tabLabel);
            tabEl.style.marginRight = isLast ? 0f : 4.8f;   // 64:23 TabContainer gap 4.8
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

        /// <summary>하단: COOK 버튼 + 결과 메시지.</summary>
        private void BuildFooter()
        {
            // [144차 P2-COOK C20] 64:103 CraftFooter (24,825,456,63.2) + 64:104 버튼 456×48.8 @y14.4
            // (기존 "버튼이 footer를 통째로 차지" 구조 교체).
            var footer = new VisualElement { name = "cooking-craft-footer" };
            footer.style.position = Position.Absolute;
            footer.style.left = FooterLocalBounds.x;
            footer.style.top = FooterLocalBounds.y;
            footer.style.width = FooterLocalBounds.width;
            footer.style.height = FooterLocalBounds.height;
            UTKTheme.ApplyElementBorder(footer);   // 64:103 stroke #30363D@0.502 1.2
            footer.style.paddingTop = 14.4f;
            _craftPanel.Add(footer);

            var cookBtn = UTKButton.Create("요리 제작하기 (COOK)", OnCookClicked, UTKButton.Variant.Primary);   // [C20] D7 문구 정합 64:105
            cookBtn.style.width = FooterLocalBounds.width;   // 456 풀폭
            cookBtn.style.height = 48.8f;
            cookBtn.style.backgroundColor = new StyleColor(UTKTheme.Accent);   // fill #58A6FF
            UTKTheme.ApplyRadius(cookBtn, 7.2f);
            cookBtn.style.fontSize = 16.8f;                       // [C20] 64:105 16.8/700
            cookBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            cookBtn.style.color = new StyleColor(UTKTheme.BgBase);   // 텍스트 #0B0E14
            cookBtn.name = "cooking-cook-action";
            footer.Add(cookBtn);

            _messageLabel = new Label("") { name = "cooking-result-message" };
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

        // =====================================================================
        //  카테고리 해석 — ItemData 표시명 → RecipeCatalog.IngredientCategory
        // =====================================================================

        /// <summary>
        /// ItemData → 요리 재료 카테고리. 몬스터 재료(id 접두) → FishCategory(🐟 접두 허용) →
        /// CropCategory 순 조회. 미등록이면 None.
        /// </summary>
        private static RecipeCatalog.IngredientCategory ResolveCategory(PlayerInventory.ItemData item)
        {
            if (item == null || string.IsNullOrEmpty(item.displayName)) return RecipeCatalog.None;
            if (!string.IsNullOrEmpty(item.id) && item.id.StartsWith("monster_meat_"))
            {
                var mc = RecipeCatalog.MonsterCategory(item.displayName);
                if (mc != RecipeCatalog.None) return mc;
            }
            var fc = RecipeCatalog.FishCategory(item.displayName);
            if (fc != RecipeCatalog.None) return fc;
            return RecipeCatalog.CropCategory(item.displayName);
        }

        /// <summary>현재 배치된 재료(카테고리 해석 성공) 목록.</summary>
        private List<RecipeCatalog.IngredientCategory> PlacedCategories()
        {
            var list = new List<RecipeCatalog.IngredientCategory>(3);
            for (int i = 0; i < 3; i++)
            {
                if (_slots[i] == null) continue;
                var c = ResolveCategory(_slots[i]);
                if (c != RecipeCatalog.None && !list.Contains(c)) list.Add(c);
            }
            return list;
        }

        /// <summary>배치된 카테고리로 FindRecipe 조회 (2개 → 2인자, 3개 → 3인자).</summary>
        private RecipeCatalog.RecipeDef? FindCurrentRecipe()
        {
            var cats = PlacedCategories();
            if (cats.Count == 2)
                return RecipeCatalog.FindRecipe(cats[0], cats[1]);
            if (cats.Count == 3)
                return RecipeCatalog.FindRecipe(cats[0], cats[1], cats[2]);
            return null;
        }

        // =====================================================================
        //  갱신 — 슬롯 라벨 / 결과 미리보기 / 성공률 / 레시피 목록 / 재료 그리드
        // =====================================================================

        private void RefreshAll()
        {
            RefreshSlotRow();
            RefreshRateAndDetail();
            RefreshRecipeList();
            RefreshIngredientGrid();
            RefreshStoragePanel();
        }

        private void RefreshSlotRow()
        {
            for (int i = 0; i < 3; i++)
            {
                var item = _slots[i];
                // [144차 P2-COOK C11] 64:41 Count 형식 "보유/요구" — 보유=인벤토리 실보유량, 요구=1(제작 시 슬롯당 1개 차감).
                if (item != null)
                {
                    _slotLabels[i].text = $"{(PlayerInventory.Instance != null ? PlayerInventory.Instance.GetItemCount(item.id) : 0)}/1";
                    _slotCells[i].SetIcon(ItemIconDatabase.GetOrCreateIcon(item));
                    _slotCells[i].SetRank(UTKRarity.ClassForIndex((int)item.rarity));
                    _slotCells[i].SetTierStrip(true, TierColorFor((int)item.rarity));   // [수리] 64:37/43/49 입력셀 상단 스트립 h3.6 — 배치 재료 등급 실데이터(위조 금지)
                    continue;
                }
                // [246차] 고스트 프리뷰 — 미배치 슬롯에 필요 cats 대표 재료 반투명 표시(실배치 아님).
                // 폴링 갱신(300ms)에도 유지되도록 본 갱신 경로에서 재적용(SetGhostIcon 멱등).
                var ghost = _ghostItems[i];
                if (_ghostRecipe.HasValue && i < _ghostRecipe.Value.cats.Length)
                {
                    var inv = PlayerInventory.Instance;
                    int held = ghost != null && inv != null ? inv.GetItemCount(ghost.id) : 0;
                    _slotLabels[i].text = ghost != null ? held + "/1" : "요구 1";   // 대표 아이콘 부재 시 요구 텍스트 폴백(테두리만)
                    _slotCells[i].SetGhostIcon(ghost != null ? ItemIconDatabase.GetOrCreateIcon(ghost) : null);
                    _slotCells[i].SetTierStrip(false, Color.clear);   // [수리] 고스트는 미배치 프리뷰 — 스트립 미표시(64:37은 실배치 셀 진실)
                    continue;
                }
                _slotLabels[i].text = "—";
                _slotCells[i].SetIcon(null);   // 고스트 미활성 슬롯 — 기존 경로(SetIcon이 잔여 고스트 원복)
                _slotCells[i].SetTierStrip(false, Color.clear);   // [수리] 빈 슬롯 — 스트립 숨김(표시 이력 정리)
            }
        }

        private void RefreshRateAndDetail()
        {
            var recipe = FindCurrentRecipe();
            _selectedRecipe = recipe;
            if (_selectedRecipe.HasValue)
            {
                var selected = _selectedRecipe.Value;
                _selectedDetailItem = BuildDishItem(selected);
                _rateValueLabel.text = "100%";                                        // [C14] 우측 값만 갱신
                _rateValueLabel.style.color = new StyleColor(CookValueGreen);         // #56D364
                _resultCell.SetIcon(ItemIconDatabase.GetOrCreateIcon(_selectedDetailItem));
                _resultCell.SetTierStrip(true, TierColorFor((int)_selectedDetailItem.rarity));   // [수리] 64:59 결과셀 상단 스트립 h3.6 — dish 등급 실데이터(위조 금지)
                // [243차] 결과셀 SetCount(1) 제거 — Figma 64:58에 카운트 노드가 없음(데이터 위조 금지 — Figma 정합 우선).
                _resultNameLabel.text = selected.name;
                RenderRecipeDetail(selected, _selectedDetailItem);   // [246차] 상세 렌더 추출 — 고스트 경로와 공용
                SetMessage("", UTKColor.TextSecondary);
            }
            else
            {
                _selectedDetailItem = null;
                int placed = PlacedCategories().Count;
                if (_ghostRecipe.HasValue && placed < 2)
                {
                    // [246차] 레시피 선택 고스트 상태 — 배치 전에도 선택 요리 상세 유지(폴링 갱신 대응).
                    // 결과셀은 실매칭 전까지 공백 유지(기존 어휘 — 조합 확정 전 데이터 표기 금지).
                    var ghostDef = _ghostRecipe.Value;
                    var ghostDish = BuildDishItem(ghostDef);
                    _selectedDetailItem = ghostDish;
                    _rateValueLabel.text = "0%";
                    _rateValueLabel.style.color = new StyleColor(UTKColor.TextSecondary);
                    RenderRecipeDetail(ghostDef, ghostDish);
                    SetMessage("레시피 선택 — 재료를 우클릭으로 배치하세요.", UTKColor.TextSecondary);
                }
                else if (placed >= 2)
                {
                    _rateValueLabel.text = "0%";
                    _rateValueLabel.style.color = new StyleColor(UTKColor.HealthRed);
                    SetMessage("해당 조합의 요리가 없습니다.", UTKColor.TextSecondary);
                }
                else
                {
                    _rateValueLabel.text = "0%";
                    _rateValueLabel.style.color = new StyleColor(UTKColor.TextSecondary);
                    SetMessage("재료 2~3개를 배치하세요.", UTKColor.TextSecondary);
                }
                _resultCell.SetIcon(null);
                _resultCell.SetTierStrip(false, Color.clear);   // [수리] 미매칭 — 결과셀 스트립 숨김(64:59는 매칭 결과셀 진실)
                _resultNameLabel.text = "—";
                if (!_ghostRecipe.HasValue)
                {
                    _detailLabel.text = "레시피를 선택하세요.";
                    _detailItemIcon.style.backgroundImage = StyleKeyword.None;
                    _detailTierBadgeHost.Clear();   // [C26] 미선택 — 배지 숨김
                    _detailDescriptionLabel.text = "";   // [270차 Phase C] StatsGrid 행 초기화 폐지 — 서술형 설명만 초기화
                }
            }

            // [246차] 좌클릭 선택 재료 상세 — 배치/제거/재선택 시 해제되기 전까지 폴링 갱신에도 유지(최종 우선).
            if (_detailOverride != null)
                ShowIngredientDetail(_detailOverride);
        }

        /// <summary>[246차] 레시피 상세 렌더 — 기존 매칭 경로의 상세 갱신 블록 추출(어휘/노드 무변화).
        /// 고스트 상태(레시피 선택, 미배치)에서도 동일 상세를 표기하기 위해 공용화.</summary>
        private void RenderRecipeDetail(RecipeCatalog.RecipeDef recipe, PlayerInventory.ItemData dish)
        {
            _detailLabel.text = recipe.name;
            // [144차 P2-COOK C26] TierBadge — 선택 dish 등급 실데이터(DishDatabase)로 재구축.
            _detailTierBadgeHost.Clear();
            _detailTierBadgeHost.Add(UTKTheme.CreateTierBadge(
                dish.rarity.ToString().ToUpperInvariant(),
                TierColorFor((int)dish.rarity),
                "cooking-detail-tier-badge"));
            var icon = ItemIconDatabase.GetOrCreateIcon(dish);
            _detailItemIcon.style.backgroundImage = icon != null ? new StyleBackground(icon) : StyleKeyword.None;
            // [270차 Phase C] StatsGrid 행 갱신 폐지 — 서술형 설명 1건 + 효과 키워드 강조 리치텍스트.
            _detailDescriptionLabel.text = CraftDescriptionHighlighter.BuildHighlighted(dish.description);
        }

        private static PlayerInventory.ItemData BuildDishItem(RecipeCatalog.RecipeDef recipe)
        {
            string dishName = recipe.name ?? "";
            var authoredDish = ProjectName.Core.Data.DishDatabase.GetDishInfoByName(dishName);
            if (authoredDish != null) return authoredDish.ToItemData();
            return new PlayerInventory.ItemData
            {
                id = recipe.id ?? "",
                displayName = dishName,
                description = CategoryKo(recipe.cats),
                category = PlayerInventory.ItemCategory.Food,
                rarity = ItemRarity.Common,
                maxStack = 99,
                effects = ""
            };
        }

        private static string CategoryKo(RecipeCatalog.IngredientCategory[] cats)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < cats.Length; i++)
            {
                if (i > 0) sb.Append(" + ");
                sb.Append(CategoryKo(cats[i]));
            }
            return sb.ToString();
        }

        private static string CategoryKo(RecipeCatalog.IngredientCategory cat)
        {
            foreach (var g in RecipeCatalog.MonsterGroups)
                if (g.category == cat) return g.categoryKo;
            switch (cat)
            {
                case RecipeCatalog.IngredientCategory.Fruit: return "과일류";
                case RecipeCatalog.IngredientCategory.Veg: return "채소류";
                case RecipeCatalog.IngredientCategory.RootVeg: return "뿌리채소류";
                case RecipeCatalog.IngredientCategory.LeafVeg: return "엽채류";
                case RecipeCatalog.IngredientCategory.Grain: return "곡류";
                case RecipeCatalog.IngredientCategory.Legume: return "콩류";
                case RecipeCatalog.IngredientCategory.Nut: return "견과류";
                case RecipeCatalog.IngredientCategory.Herb: return "허브";
                case RecipeCatalog.IngredientCategory.Spice: return "향신료";
                case RecipeCatalog.IngredientCategory.Drink: return "음료류";
                case RecipeCatalog.IngredientCategory.Salmon: return "연어·송어류";
                case RecipeCatalog.IngredientCategory.BlueFish: return "등푸른 해양어";
                case RecipeCatalog.IngredientCategory.FlatFish: return "넙치·가자미류";
                case RecipeCatalog.IngredientCategory.Catfish: return "메기류";
                case RecipeCatalog.IngredientCategory.Carp: return "잉어·붕어류";
                case RecipeCatalog.IngredientCategory.SmallFresh: return "소형 민물어";
                case RecipeCatalog.IngredientCategory.Eel: return "장어류";
                default: return cat.ToString();
            }
        }

        // =====================================================================
        //  레시피 목록 — 탭 필터 + 클릭 시 슬롯 자동 채움
        // =====================================================================

        private static bool InTab(RecipeCatalog.IngredientCategory c, RecipeTab tab)
        {
            const int CropFirst = (int)RecipeCatalog.IngredientCategory.Fruit;
            const int CropLast = (int)RecipeCatalog.IngredientCategory.Drink;
            const int FishFirst = (int)RecipeCatalog.IngredientCategory.Salmon;
            const int FishLast = (int)RecipeCatalog.IngredientCategory.Eel;
            const int MonFirst = (int)RecipeCatalog.IngredientCategory.RegularMeat;
            const int MonLast = (int)RecipeCatalog.IngredientCategory.Mystic;
            int v = (int)c;
            switch (tab)
            {
                case RecipeTab.Crop: return v >= CropFirst && v <= CropLast;
                case RecipeTab.Fish: return v >= FishFirst && v <= FishLast;
                case RecipeTab.Monster: return v >= MonFirst && v <= MonLast;
                default: return true;
            }
        }

        private void RefreshRecipeList()
        {
            _recipeListHost.Clear();

            var all = RecipeCatalog.All();
            int shown = 0;
            for (int i = 0; i < all.Count; i++)
            {
                var r = all[i];
                if (r.cats == null || r.cats.Length == 0) continue;
                if (!InTab(r.cats[0], _tab)) continue;

                var def = r;
                _recipeListHost.Add(BuildRecipeRow(def, def.id == _selectedRecipeId));   // [144차 P2-COOK C19]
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

        /// <summary>[144차 P2-COOK C19 → 244차] 64:70-101 RecipeRow — 456×72 행(pad 9.6, 아이콘 슬롯 52.8,
        /// 이름 16.8/700 + 부제 13.2, 우측 LV./SELECTED 배지 13.2 GeistMono600, 행간 7.2).
        /// 기존 UTKButton h26 텍스트 전용 행 폐기. 클릭 선택 동작 유지.
        /// 레벨 데이터 판정(2026-10-31): RecipeDef/DishDatabase에 요리 레벨 필드 부재 → 우측 "LV. —" 슬롯(위조 금지 D7),
        /// 부제는 실데이터(재료 카테고리명)로 표기. 티어 스트립은 DishDatabase 등급 실데이터 사용.
        /// [244차] 아이콘 슬롯 내부 정합 — 프레임(r9.6·#21262D@0.6·크롬 스트로크 1.2) + dish 실데이터 아이콘 = 셀 크기 52.8 꽉 참([255차 P4-ICON 후속], 인셋 0 — 구 24²@(14.4,14.4) 대체)
        /// (구 "GLB 베이크 비용 미장착" 판정 철회 — 2026-12-02 사용자 승인 전 창 Figma 정합, ItemIconDatabase 1줄 연결).</summary>
        private VisualElement BuildRecipeRow(RecipeCatalog.RecipeDef def, bool selected)
        {
            var row = new VisualElement { name = "cooking-recipe-row-" + def.id };
            row.style.height = 72f;
            row.style.marginBottom = 7.2f;   // 64:69 RecipesScroll gap 7.2
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingLeft = row.style.paddingRight = 9.6f;
            row.style.paddingTop = row.style.paddingBottom = 9.6f;
            UTKTheme.ApplyRadius(row, 7.2f);
            if (selected)
            {
                row.style.backgroundColor = new StyleColor(new Color(1f, 1f, 1f, 0.039f));   // 64:70 활성 fill
                UTKTheme.ApplyElementBorder(row, UTKTheme.Accent, 1.2f);                     // #58A6FF 1.2
            }
            else
            {
                UTKTheme.ApplyElementBorder(row);   // 64:81 stroke #30363D@0.502 1.2
            }

            var rowLeft = new VisualElement { name = "cooking-recipe-row-left" };
            rowLeft.style.flexDirection = FlexDirection.Row;
            rowLeft.style.alignItems = Align.Center;
            rowLeft.style.flexGrow = 1f;
            row.Add(rowLeft);

            var rowCell = new UTKSlot { name = "cooking-recipe-row-slot" };
            rowCell.style.width = 52.8f;   // 64:72 ItemSlot 52.8×52.8
            rowCell.style.height = 52.8f;
            rowCell.style.marginRight = 12f;   // 64:71 RecipeLeft gap 12
            // [244차] 셀 프레임 — Figma 64:72 r9.6 · fill #21262D@0.6 · stroke #30363D@0.5 1.2
            //   (144차 공용 어휘 — .utk-slot USS 기본(#0D1015@0.902·2px)을 행 슬롯 진실치로 교체).
            rowCell.style.backgroundColor = new StyleColor(RecipeRowCellFill);
            UTKTheme.ApplyElementBorder(rowCell);
            UTKTheme.ApplyRadius(rowCell, 9.6f);
            var dish = BuildDishItem(def);   // 티어 실데이터(DishDatabase) — 위조 금지
            rowCell.SetTierStrip(true, TierColorFor((int)dish.rarity));
            // [244차] 행 아이콘 — Figma 64:72는 아이콘 보유(axe 목업 → 실데이터=dish 아이콘).
            //   획득 경로는 본 창 기존 선례(_resultCell 등)와 동일 — ItemIconDatabase.GetOrCreateIcon(BuildDishItem(def)).
            rowCell.SetIcon(ItemIconDatabase.GetOrCreateIcon(dish));
            // [255차 P4-ICON 후속] 아이콘 = 셀 크기 52.8 꽉 참(인셋 0) 지오메트리 — 카운트 노드는 64:72에 없으므로 명시 숨김(빈 텍스트+display None).
            rowCell.ApplyFigmaSlotGeometry(RecipeRowCellIconSize, RecipeRowCellIconInset);
            rowCell.SetCount(0);
            rowLeft.Add(rowCell);

            var rowText = new VisualElement { name = "cooking-recipe-row-text" };
            rowText.style.flexDirection = FlexDirection.Column;
            var rowName = new Label(def.name) { pickingMode = PickingMode.Ignore };
            rowName.style.fontSize = 16.8f;   // 64:78 16.8/700
            rowName.style.unityFontStyleAndWeight = FontStyle.Bold;
            rowName.style.color = new StyleColor(UTKColor.TextPrimary);
            rowText.Add(rowName);
            var rowSub = new Label(CategoryKo(def.cats)) { pickingMode = PickingMode.Ignore };
            rowSub.style.fontSize = 13.2f;    // 64:79 13.2/400
            rowSub.style.marginTop = 2.4f;    // 64:77 RecipeText gap 2.4
            rowSub.style.color = new StyleColor(UTKColor.TextSecondary);
            rowText.Add(rowSub);
            rowLeft.Add(rowText);

            var rowBadge = new Label(selected ? "SELECTED" : "LV. —")
            {
                name = selected ? "cooking-recipe-row-selected" : "cooking-recipe-row-level",
                pickingMode = PickingMode.Ignore,
            };
            rowBadge.style.fontSize = 13.2f;   // 64:80 13.2 GeistMono600
            rowBadge.style.unityFont = GetGeistMonoFont();   // UIFont 폴백 허용
            rowBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            rowBadge.style.color = new StyleColor(selected ? UTKTheme.Accent : UTKColor.TextSecondary);
            row.Add(rowBadge);

            var captured = def;
            row.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0) return;
                SelectRecipe(captured);
            });
            return row;
        }

        /// <summary>[144차 P2-COOK C14/C19/C31] GeistMono 폰트 폴백 — LootWindowUTK/UTKSlot 선례
        /// (에셋 미보유 시 UIFont 폴백 — 폰트 패밀리 위조 금지 계약(C40)은 기록 보류).</summary>
        private static Font GetGeistMonoFont()
        {
            if (_geistMonoFont == null)
                _geistMonoFont = Resources.Load<Font>("Fonts/GeistMono");
            return _geistMonoFont;
        }

        /// <summary>[144차 P2-COOK C19/C26] 티어 의미색 — 진실치(crafting 64:36/42/48): Common #8B949E ·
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

        /// <summary>[144차 P2-COOK C28] 64:133-157 BlueprintVisual — MeshGrid 가로 8본(y0..384 pitch≈55) +
        /// 세로 12본(x22 pitch44 · h120) + Ellipse 216/96(#58A6FF@0.102/0.122) + RenderGraphic 240×240 중앙.
        /// [144차 P2-WF W46] WeaponForgeUTK 구현 재사용. 라인/타원은 UTK 어휘(border/backgroundColor) 근사 — 벡터메시 금지 계약 준수.</summary>
        private static void BuildBlueprintVisual(VisualElement imageSection)
        {
            var blueprint = new VisualElement { name = "cooking-blueprint-visual", pickingMode = PickingMode.Ignore };
            blueprint.style.position = Position.Absolute;
            blueprint.style.left = 0f;
            blueprint.style.top = 0f;
            blueprint.style.width = 528f;
            blueprint.style.height = 384f;
            float[] horizontalY = { 0f, 55f, 110f, 164f, 219f, 274f, 329f, 382.8f };   // 64:135-142(말단 384→382.8 클램프)
            foreach (float y in horizontalY)
                blueprint.Add(BuildBlueprintBar(0f, y, 528f, 1.2f, "cooking-blueprint-line-h"));
            for (int i = 0; i < 12; i++)                                              // 64:144-155
                blueprint.Add(BuildBlueprintBar(22f + i * 44f, 0f, 1.2f, 120f, "cooking-blueprint-line-v"));
            blueprint.Add(BuildBlueprintEllipse(156f, 84f, 216f, 0.102f, "cooking-blueprint-ellipse-outer"));   // 64:156
            blueprint.Add(BuildBlueprintEllipse(216f, 144f, 96f, 0.122f, "cooking-blueprint-ellipse-inner"));   // 64:157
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
            bar.style.backgroundColor = new StyleColor(new Color(1f, 1f, 1f, 0.02f));   // 64:135-155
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

        /// <summary>[246차] 레시피 선택 — 좌클릭=보기/설명 UX(사용자 승인 2026-12-02).
        /// 구 인벤 자동 채움 루프(_slots[slotIdx++] 채움) 폐지 →
        /// ①슬롯 3칸 고스트 프리뷰(필요 cats 대표 재료 아이콘 — 보유분 스캔, 부재 시 테두리만+요구 텍스트)
        /// ②중앙 상세창에 결과 요리 설명(RefreshRateAndDetail 고스트 분기 — _ghostRecipe 연결)
        /// ③우클릭 배치 안내 메시지. 실배치는 재료 그리드/보관함 우클릭 경로.</summary>
        private void SelectRecipe(RecipeCatalog.RecipeDef def)
        {
            _selectedRecipeId = def.id;   // [144차 P2-COOK C19] 목록 SELECTED 배지 동기화
            Debug.Log($"[CookingUTK] 레시피 선택: {def.name} ({def.id})");
            _detailOverride = null;   // [246차] 재선택 — 좌클릭 재료 상세 오버라이드 해제
            for (int i = 0; i < 3; i++) { _slots[i] = null; _ghostItems[i] = null; }
            _ghostRecipe = def;
            ApplyGhostPreview(def);

            RefreshAll();   // 고스트 상세/안내 메시지는 RefreshRateAndDetail 고스트 분기가 표기
        }

        /// <summary>[246차] 고스트 대표 재료 결정 — RecipeDef에는 재료 id 필드가 없고(id/name/cats만),
        /// 카테고리→아이템 정적 매핑 DB도 부재(2026-12-02 실측) → 인벤 보유 재료 스캔으로 대표 아이콘 확정
        /// (ResolveCategory 일치 우선). 보유분 부재 시 SetGhostIcon(null) = 테두리만 + "요구 1" 텍스트 폴백
        /// (RefreshSlotRow 고스트 분기 — 데이터 위조 없는 진실 표기).</summary>
        private void ApplyGhostPreview(RecipeCatalog.RecipeDef def)
        {
            var inv = PlayerInventory.Instance;
            var held = new List<PlayerInventory.ItemData>();
            if (inv != null)
            {
                var slots = inv.GetAllSlots();
                if (slots != null)
                    foreach (var s in slots)
                    {
                        if (s == null || s.item == null || s.count <= 0) continue;
                        if (ResolveCategory(s.item) == RecipeCatalog.None) continue;
                        held.Add(s.item);   // foreach(읽기전용) 규약 — 스캔은 목록 구축 후 단일 순회
                    }
            }
            int ghostCount = Mathf.Min(3, def.cats != null ? def.cats.Length : 0);
            for (int i = 0; i < ghostCount; i++)
            {
                PlayerInventory.ItemData rep = null;
                foreach (var candidate in held)
                {
                    if (def.cats[i] != RecipeCatalog.None && ResolveCategory(candidate) == def.cats[i]) { rep = candidate; break; }
                }
                _ghostItems[i] = rep;
                _slotCells[i].SetGhostIcon(rep != null ? ItemIconDatabase.GetOrCreateIcon(rep) : null);
            }
            for (int i = ghostCount; i < 3; i++)
            {
                _ghostItems[i] = null;
                _slotCells[i].SetGhostIcon(null);   // 프레임만 — cats 부족 슬롯은 고스트 없음(요구 텍스트도 미표기)
            }
        }

        /// <summary>[246차] 재료 상세(좌클릭) — 가방 셀/입력 슬롯의 재료 정보를 중앙 상세창에 표기.
        /// 기존 상세 렌더 어휘(_detailLabel/_detailTierBadgeHost/_detailItemIcon/_detailDescriptionLabel) 재사용 — 신규 노드 0.
        /// [270차 Phase C] _detailStats/_detailIngredients/_detailEffectsLabel 폐지(StatsGrid 제거) — 설명은 강조 리치텍스트 1건. 우클릭 배치/제거 계약과 분리.</summary>
        private void ShowIngredientDetail(PlayerInventory.ItemData item)
        {
            if (item == null) return;
            _detailLabel.text = !string.IsNullOrEmpty(item.displayName) ? item.displayName : item.id;
            _detailTierBadgeHost.Clear();
            _detailTierBadgeHost.Add(UTKTheme.CreateTierBadge(
                item.rarity.ToString().ToUpperInvariant(),
                TierColorFor((int)item.rarity),
                "cooking-detail-tier-badge"));
            var icon = ItemIconDatabase.GetOrCreateIcon(item);
            _detailItemIcon.style.backgroundImage = icon != null ? new StyleBackground(icon) : StyleKeyword.None;
            // [270차 Phase C] StatsGrid 행 갱신 폐지 — 서술형 설명 1건 + 효과 키워드 강조 리치텍스트.
            _detailDescriptionLabel.text = CraftDescriptionHighlighter.BuildHighlighted(item.description);
        }

        // =====================================================================
        //  재료 인벤토리 그리드 — Meat / Food / 어류 Material
        // =====================================================================

        private static bool IsCookingIngredient(PlayerInventory.ItemData item)
        {
            if (item == null || string.IsNullOrEmpty(item.id)) return false;
            if (item.id.StartsWith("dish_")) return false;   // 완성 요리는 재료 아님
            var cat = item.category;
            if (cat == PlayerInventory.ItemCategory.Meat) return true;
            if (cat == PlayerInventory.ItemCategory.Food) return true;
            if (cat == PlayerInventory.ItemCategory.Herb) return true;
            if (cat == PlayerInventory.ItemCategory.Material
                && (item.id.StartsWith("fish_glb_") || ResolveCategory(item) != RecipeCatalog.None))
                return true;
            return false;
        }

        private void RefreshIngredientGrid()
        {
            if (_ingGridHost == null) return;
            _ingGridHost.Clear();

            var inv = PlayerInventory.Instance;
            var items = new List<PlayerInventory.ItemSlot>();
            if (inv != null)
            {
                var all = inv.GetAllSlots();
                if (all != null)
                    for (int i = 0; i < all.Length; i++)
                    {
                        var s = all[i];
                        if (s == null || s.item == null || s.count <= 0) continue;
                        if (!IsCookingIngredient(s.item)) continue;
                        items.Add(s);
                    }
            }

            if (items.Count == 0)
            {
                var empty = new Label("(요리 재료 없음)");
                empty.style.fontSize = 13.2f;
                empty.style.color = new StyleColor(UTKColor.TextSecondary);
                _ingGridHost.Add(empty);
                return;
            }

            for (int i = 0; i < items.Count; i++)
            {
                var invSlot = items[i];
                var cell = new UTKSlot();
                cell.style.width = SlotSize;
                cell.style.height = SlotSize;
                cell.style.marginTop = 2f;
                cell.style.marginBottom = 2f;
                cell.style.marginLeft = 3f;
                cell.style.marginRight = 3f;
                cell.SetIcon(ItemIconDatabase.GetOrCreateIcon(invSlot.item));
                cell.SetCount(invSlot.count);
                cell.SetRank(UTKRarity.ClassForIndex((int)invSlot.item.rarity));
                cell.tooltip = invSlot.item.displayName;
                cell.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button == 1)
                        PlaceIngredient(invSlot.item);   // [246차] 우클릭 = 배치 (좌클릭 반전)
                    else if (evt.button == 0)
                    {
                        _detailOverride = invSlot.item;   // [246차] 좌클릭 = 재료 상세 오버라이드
                        ShowIngredientDetail(invSlot.item);
                    }
                });
                _ingGridHost.Add(cell);
            }
        }

        /// <summary>재료를 첫 빈 슬롯에 배치 (중복 카테고리는 기존 슬롯 교체).</summary>
        private void PlaceIngredient(PlayerInventory.ItemData item)
        {
            _detailOverride = null;   // [246차] 배치 시 좌클릭 상세 오버라이드 해제
            var cat = ResolveCategory(item);
            if (cat == RecipeCatalog.None)
            {
                SetMessage($"'{item.displayName}'은(는) 요리 재료 카테고리가 아닙니다.", UTKColor.HealthRed);
                return;
            }

            // 이미 같은 카테고리가 배치되어 있으면 해당 슬롯 교체
            for (int i = 0; i < 3; i++)
            {
                if (_slots[i] != null && ResolveCategory(_slots[i]) == cat)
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
        //  요리 실행 — RecipeCatalog.FindRecipe 매칭 → 재료 차감 → 요리 지급 + EXP
        // =====================================================================

        private void OnCookClicked()
        {
            var inv = PlayerInventory.Instance;
            if (inv == null)
            {
                SetMessage("인벤토리를 찾을 수 없습니다.", UTKColor.HealthRed);
                return;
            }

            var recipe = FindCurrentRecipe();
            if (!recipe.HasValue)
            {
                SetMessage("해당 조합의 요리가 없습니다.", UTKColor.TextSecondary);
                Debug.Log("[CookingUTK] 알 수 없는 카테고리 조합 — 요리 불가");
                return;
            }
            var r = recipe.Value;

            // 배치된 재료 아이템 확정 (카테고리 매칭분)
            var usedItems = new List<PlayerInventory.ItemData>();
            var cats = PlacedCategories();
            for (int i = 0; i < 3 && usedItems.Count < cats.Count; i++)
            {
                if (_slots[i] == null) continue;
                if (ResolveCategory(_slots[i]) == RecipeCatalog.None) continue;
                usedItems.Add(_slots[i]);
            }

            // 인벤토리 보유 확인
            foreach (var item in usedItems)
            {
                if (inv.GetItemCount(item.id) < 1)
                {
                    SetMessage($"재료 '{item.displayName}'이(가) 인벤토리에 없습니다.", UTKColor.HealthRed);
                    return;
                }
            }

            // 재료 차감
            foreach (var item in usedItems)
                inv.RemoveItem(item.id, 1);

            PlayerInventory.ItemData dish = BuildDishItem(r);
            bool added = inv.AddItem(dish, 1);
            if (added) RouteCraftResultToSecondaryChip(dish);   // [270차 Phase B] 결과(음식)가 칩2 매칭이면 보관함 분류 칩 자동 전환

            if (PlayerStats.Instance != null)
                PlayerStats.Instance.AddExp(10);

            // MarkDiscovered는 static — 인스턴스 확인 없이 호출
            RecipeDiscoverySystem.MarkDiscovered(r.name);

            SetMessage($"🟢 요리 성공! '{r.name}' 획득!{(added ? "" : " (인벤토리 부족 — 일부 미지급)")}", UTKColor.GuildGreen);
            // [129차 Q1] 요리 성공 — 애니 없이 환호만 발화
            var cheerPlayer = GameObject.FindGameObjectWithTag("Player");
            var cheerDriver = cheerPlayer != null ? (cheerPlayer.GetComponent<HumanoidClipDriver>() ?? cheerPlayer.GetComponentInChildren<HumanoidClipDriver>()) : null;
            cheerDriver?.TriggerCheer();
            Debug.Log($"[CookingUTK] 요리 성공: {string.Join(" + ", cats.ToArray())} → {r.name} ({r.id})");

            for (int i = 0; i < 3; i++) { _slots[i] = null; _ghostItems[i] = null; }
            _ghostRecipe = null;      // [246차] 고스트 프리뷰 해제
            _detailOverride = dish;   // [270차 Phase C] 조합 성공 → 설명창(DetailPanel)에 결과 아이템 표출(구: 오버라이드 해제 후 고스트 안내 — 서술형 표출 지시로 대체, 폴링 갱신 유지)
            RefreshAll();

            // [241차] 요리 성공 3페이즈 연출 — 로직(차감/지급/책갈피/경험치/토스트/슬롯 해제/RefreshAll) 전부 실행 후 순수 장식 시작.
            // 이 창은 판정 후 실패 분기가 없다(미매칭 조합은 로직 전 사전 리턴 — 연출 대상 아님) → 성공 전용 배선.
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
            _detailOverride = null;   // [246차] 개방 시 좌클릭 상세 오버라이드 초기화
            SetMessage("", UTKColor.TextSecondary);
            RefreshAll();
            StartRefreshLoop();
            // [252차 P-D 후속] 프로브 전용 — Show(개방) 후 스케줄(개방당 1회, 로직 무변경).
            // 벤치 선례([252차 T-C/T-G]): StartingIn(1)은 같은 프레임 패널 갱신에서 조기 발화할 수 있어,
            // 콜백에서 첫 틱을 스킵해 레이아웃 완료 이후(다음 프레임 틱)에 실측한다(1프레임 지연 보장).
            if (_cookStorageRectProbeTask == null && !_cookStorageRectDumped)   // [252차] 덤프 완료 세션 재예약 방지 — scheduled/완료 마커 1:1 대응 유지
            {
                _cookStorageRectProbeTicksWaited = 0;
                // [252차] 벤치 T-G 선례 이식 — Every(1)로 둘째 틱 보장(단발 스케줄은 유일 틱을 스킵에 소진해 덤프 미발화).
                _cookStorageRectProbeTask = schedule.Execute(DumpCookStorageRectProbe).StartingIn(1).Every(1);
                Debug.Log("[252차] [CookStorageRect] scheduled=1 (StartingIn=1ms Every=1ms — tick1 스킵 후 tick2 덤프)");
            }
            Debug.Log("[CookingUTK] 요리 창 열림");
        }

        protected override void OnWindowClosed()
        {
            base.OnWindowClosed();
            _craftFx.Cleanup(_slotCells, _craftPanel, _resultCell);   // [241차] 연출 중 창 닫힘 — 잔여 오버레이 제거·scale 원복 플레이어 위임(재창 시 기존 렌더 무변화)
            StopCookStorageRectProbeTask();   // [252차 P-D 후속] 프로브 정리 — 잔여 틱 제거(멱등, 벤치 선례 Pause+null)
            _cookStorageRectDumped = false;   // [252차] 세션 리셋 — 재개방 시 덤프 1회 재허용(개방당 1회 보장)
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
            Debug.Log("[CookingUTK] 요리 창 닫힘");
        }

        // =====================================================================
        //  폴링 갱신
        // =====================================================================

        private void StartRefreshLoop()
        {
            if (_refreshTask != null) return;
            _refreshTask = schedule.Execute(() =>
            {
                if (IsOpen) { RefreshSlotRow(); RefreshIngredientGrid(); RefreshStoragePanel(); RefreshRateAndDetail(); }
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
