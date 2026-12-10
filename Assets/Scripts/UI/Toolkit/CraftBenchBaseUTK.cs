using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using ProjectName.Core;
using ProjectName.UI;

namespace ProjectName.UI.Toolkit
{
    /// <summary>
    /// Shared presentation/composition for legacy weapon, cooking and alchemy benches.
    /// The recipe providers and TryCraft implementations remain owned by each concrete bench.
    /// One frameless UTK window owns three sibling Figma panel roots and its normal ESC lifecycle.
    /// </summary>
    public abstract class CraftBenchBaseUTK : UTKWindowBase
    {
        public struct BenchRecipe
        {
            public string ResultId;
            public string ResultName;
            public string[] MatIds;
            public string Note;
            public ItemRarity rarity;
        }

        public static readonly Rect CanvasBounds = new Rect(144f, 84f, 1632f, 912f);
        public static readonly Rect CraftingPanelBounds = new Rect(144f, 84f, 504f, 912f);
        public static readonly Rect DetailPanelBounds = new Rect(672f, 84f, 576f, 912f);
        public static readonly Rect StoragePanelBounds = new Rect(1272f, 84f, 504f, 912f);
        public static readonly Rect CraftHeaderBounds = new Rect(168f, 108f, 456f, 52.8f);
        public static readonly Rect CraftCombinationBounds = new Rect(168f, 236.4f, 456f, 194.4f);
        public static readonly Rect CraftRecipeListBounds = new Rect(168f, 470.4f, 456f, 419.2f);
        public static readonly Rect CraftFooterBounds = new Rect(168f, 908.8f, 456f, 63.2f);
        public static readonly Rect DetailHeaderBounds = new Rect(696f, 108f, 528f, 52.8f);
        public static readonly Rect DetailNameBounds = new Rect(696f, 180f, 528f, 75.6f);
        public static readonly Rect DetailImageBounds = new Rect(696f, 274.8f, 528f, 384f);
        public static readonly Rect DetailDescriptionBounds = new Rect(696f, 678f, 528f, 294f);
        public static readonly Rect StorageStatsBounds = new Rect(1296f, 180f, 456f, 24.6f);
        public static readonly Rect StorageGridBounds = new Rect(1296f, 223.8f, 456f, 537.6f);
        // [144차 P2-CRAFT W25/W58] 공통 진실치 — Divider(63:64 · 패널-로컬 (24,366,456,1.2)) · StorageFooter(63:297 · (24,697,456,56)).
        public static readonly Rect CraftDividerBounds = new Rect(168f, 450f, 456f, 1.2f);
        public static readonly Rect StorageFooterBounds = new Rect(1296f, 781f, 456f, 56f);
        // [253차 P-B] 25→30 수리 — StorageGridBounds(456×537.6) 기하 감사: 가로 5열(피치 91.2), 세로 총합
        // 6×81.6+5×9.6=537.6 == bounds.height 정확 일치(웨어하우스 GetStorageGridContentHeight(30)==537.6 동일 기하).
        // 25셀(5행)은 하단 1스트라이드(91.2) 빈밴드 발생 = 부정합 근원. 30셀(6행×5열)로 정합.
        public const int StorageCellCount = 30;
        public const int StorageColumnCount = 5;
        public const float StorageCellSize = 81.6f;
        public const float StorageCellGap = 9.6f;

        // ── [242차] 저장고 셀 내부 Figma 진실원(64:337 실측 2026-12-02) — 테스트 단정용 상수화 ──
        //    셀 프레임(r9.6 · fill #21262D@0.60 · stroke #30363D@0.50 1.2px) · 슬롯 아이콘 38.4² 중앙(인셋 21.6) ·
        //    카운트 텍스트 박스 원점 (57.6, 60). 그리드 뼈대(StorageCellSize/Gap/마진식/StorageGridBounds)는
        //    [144차] 확정치 — [253차 P-B] 재감사로 셀수 25→30·말행 갭 절단만 수리(셀 크기/갭/bounds 상수 불변).
        /// <summary>셀 프레임 코너 반경 — r9.6(WeaponForge W55 v1 패치를 공용 진실원으로 승격).</summary>
        public const float StorageCellRadius = 9.6f;
        /// <summary>점유 슬롯 아이콘 박스 한 변 — [255차 P4-ICON 후속] 81.6²(StorageCellSize 81.6 동일 — 셀 꽉 참 완성; 구 38.4 대체, 인셋 0 합동).</summary>
        public const float StorageSlotIconSize = 81.6f;
        /// <summary>[255차 P4-ICON] 아이콘 균등 인셋 0 — 셀 꽉 참(사용자 지시 255차; 구 21.6 중앙 계약 대체).</summary>
        public const float StorageSlotIconInset = 0f;
        /// <summary>카운트 텍스트 박스 원점 x — 57.6.</summary>
        public const float StorageCountPosX = 57.6f;
        /// <summary>카운트 텍스트 박스 원점 y — 60.</summary>
        public const float StorageCountPosY = 60f;
        /// <summary>카운트 텍스트 박스 원점 (57.6, 60) — Figma 박스 16×17 · fs13.2 fw600 #8B949E.
        /// [243차] 원점 좌표는 기록용 유지(테스트 회귀 핀) — 실렌더는 우측정렬 진실원(CountRightInset/CountBottomInset) 사용.</summary>
        public static readonly Vector2 StorageCountPos = new Vector2(StorageCountPosX, StorageCountPosY);

        // ── [243차] 셀 내부 우측정렬 진실원 상수화(Figma 64:36/64:38, 2026-12-02 실측) — 테스트 단정용 ──
        /// <summary>카운트 텍스트 박스 우측 인셋 — 7.6(Figma 64:36). UTKSlot.ApplyFigmaSlotGeometry 우측정렬 API 진실원.</summary>
        public const float CountRightInset = 7.6f;
        /// <summary>카운트 텍스트 박스 하단 인셋 — 4.6(Figma 64:36). 81.6셀 기준 top 등가 60 = 81.6-17-4.6.</summary>
        public const float CountBottomInset = 4.6f;
        /// <summary>카운트 텍스트 박스 높이 — 17(Figma 64:36).</summary>
        public const float CountBoxHeight = 17f;
        /// <summary>벤치 재료 슬롯 아이콘 박스 한 변 — [255차 P4-ICON 후속] 76.8²(표준 76.8셀 꽉 참 완성; 구 33.6 대체, 인셋 0 합동).
        /// 기록 상수(테스트 핀용 76.8셀 진실치) — 실호출은 슬롯 루프의 가변 셀 크기 ingredientSlotSize(76.8=3슬롯 · 60=2슬롯+플레이스홀더)를
        /// iconSize로 그대로 전달하여 양 분기 모두 셀 100% 꽉 참을 보장한다([255차 P4-ICON 후속] iconSize = 각 셀 크기 계약).</summary>
        public const float BenchSlotIconSize = 76.8f;
        /// <summary>[255차 P4-ICON] 벤치 재료 슬롯 아이콘 균등 인셋 0 — 셀 꽉 참(사용자 지시 255차; 구 21.6 중앙 계약 대체).</summary>
        public const float BenchSlotIconInset = 0f;
        /// <summary>셀 프레임 fill — #21262D @ 0.60(Figma paint.opacity → Unity color.a 동치; Color32 퍼센트 아님).</summary>
        public static readonly Color StorageCellFill = new Color(0x21 / 255f, 0x26 / 255f, 0x2D / 255f, 0.60f);
        /// <summary>셀 프레임 스트로크 — #30363D @ 0.50.</summary>
        public static readonly Color StorageCellStroke = new Color(0x30 / 255f, 0x36 / 255f, 0x3D / 255f, 0.50f);
        /// <summary>셀 프레임 스트로크 두께 — 1.2px.</summary>
        public const float StorageCellStrokeWidth = 1.2f;

        // ── [270차 Phase A1] StorageStats 분류 칩 진실원(스펙 §1 · 원장 365:5/8/11 2026-12-08 실측) — 3창(요리/장비/물약) 공용 ──
        //    칩 2개(112×24.6 · r4.8 · 갭 9.6)가 StorageStats-로컬 (0,0) 컨테이너 233.6×24.6에 들어가고,
        //    기존 '사용 슬롯' 텍스트는 우측(64:531 StorageStats-로컬 (316,2.8) 140×19)에 유지된다.
        //    활성/비활성 변형은 원장 미인코딩 → 기존 패밀리 어휘 규약(스펙 §1 확정): 활성 채움 #58A6FF@0.12(음식 메뉴
        //    '먹기 선택' 하이라이트 어휘 동일) + 텍스트 #F0F6FC · 비활성 채움 #FFFFFF@0.04 + 텍스트 #8B949E. 기본 활성 = 칩1 '재료'.
        /// <summary>칩 폭 — 112.</summary>
        public const float StorageChipWidth = 112f;
        /// <summary>칩 높이 — 24.6(StorageStats 행과 동고).</summary>
        public const float StorageChipHeight = 24.6f;
        /// <summary>칩 코너 반경 — 4.8.</summary>
        public const float StorageChipRadius = 4.8f;
        /// <summary>칩 간격 — 9.6.</summary>
        public const float StorageChipGap = 9.6f;
        /// <summary>분류 컨테이너 폭 — 233.6(112×2+9.6 합동).</summary>
        public const float StorageChipContainerWidth = 233.6f;
        /// <summary>칩 텍스트 크기 — 13.2(BadgeText 어휘 · Geist Mono 600 매핑).</summary>
        public const float StorageChipFontSize = 13.2f;
        /// <summary>'사용 슬롯' 텍스트 StorageStats-로컬 x — 316(64:531 기록 진실원 · 패널-로컬은 +행 원점).</summary>
        public const float StorageChipStatsCapacityLocalX = 316f;
        /// <summary>'사용 슬롯' 텍스트 StorageStats-로컬 y — 2.8(64:531 기록 진실원).</summary>
        public const float StorageChipStatsCapacityLocalY = 2.8f;
        /// <summary>활성 칩 채움 — #58A6FF @ 0.12.</summary>
        public static readonly Color StorageChipActiveFill = new Color(0x58 / 255f, 0xA6 / 255f, 0xFF / 255f, 0.12f);
        /// <summary>비활성 칩 채움 — #FFFFFF @ 0.04.</summary>
        public static readonly Color StorageChipInactiveFill = new Color(1f, 1f, 1f, 0.04f);
        /// <summary>활성 칩 텍스트 — #F0F6FC(UTKColor.TextPrimary 합동 — 어휘 단일소스).</summary>
        public static readonly Color StorageChipActiveText = UTKColor.TextPrimary;
        /// <summary>비활성 칩 텍스트 — #8B949E(UTKColor.TextSecondary 합동 — UTK 보조색 어휘).</summary>
        public static readonly Color StorageChipInactiveText = UTKColor.TextSecondary;

        /// <summary>[270차 Phase A1] §1 분류 칩 행 생성 — 컨테이너 233.6×24.6 + 칩 2개(112×24.6 · r4.8 · 갭 9.6 · 텍스트 13.2 중앙).
        /// 라벨은 호스트 창별 주입(요리='재료'/'음식' · 장비='재료'/'장비' · 물약='재료'/'물약' — 스펙 §1 표), 클릭 시 칩 인덱스
        /// (0=재료/1=칩2) 콜백. 활성 스타일 토글은 ApplyStorageChipActive — 기본 활성(칩1) 적용은 호스트가 호출한다.
        /// StorageStats-로컬 (0,0) 배치 전제 — 호스트는 행 프레임 내부에 이 컨테이너를 절대 (0,0)로 부착.</summary>
        public static VisualElement BuildStorageChipRow(string primaryLabel, string secondaryLabel, System.Action<int> onChipClicked)
        {
            var container = new VisualElement { name = "craft-storage-chip-row" };
            container.style.position = Position.Absolute;
            container.style.left = 0f;
            container.style.top = 0f;
            container.style.width = StorageChipContainerWidth;
            container.style.height = StorageChipHeight;
            for (int i = 0; i < 2; i++)
            {
                var chip = new VisualElement { name = "craft-storage-chip-" + i, pickingMode = PickingMode.Position };
                chip.style.position = Position.Absolute;
                chip.style.left = i == 0 ? 0f : StorageChipWidth + StorageChipGap;
                chip.style.top = 0f;
                chip.style.width = StorageChipWidth;
                chip.style.height = StorageChipHeight;
                UTKTheme.ApplyRadius(chip, StorageChipRadius);
                var text = new Label(i == 0 ? primaryLabel : secondaryLabel) { name = "craft-storage-chip-text-" + i };
                text.style.position = Position.Absolute;
                text.style.left = 0f;
                text.style.right = 0f;
                text.style.top = 0f;
                text.style.bottom = 0f;
                text.style.fontSize = StorageChipFontSize;
                text.style.unityTextAlign = TextAnchor.MiddleCenter;
                chip.Add(text);
                int capturedIndex = i;
                chip.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button == 0) onChipClicked?.Invoke(capturedIndex);
                });
                container.Add(chip);
            }
            return container;
        }

        /// <summary>[270차 Phase A1] 분류 칩 활성 토글 — 활성 = 채움 #58A6FF@0.12 + 텍스트 #F0F6FC /
        /// 비활성 = 채움 #FFFFFF@0.04 + 텍스트 #8B949E(진실원 단일소스 — 호스트 창별 재정의 금지).</summary>
        public static void ApplyStorageChipActive(VisualElement chip, bool active)
        {
            chip.style.backgroundColor = new StyleColor(active ? StorageChipActiveFill : StorageChipInactiveFill);
            var text = chip.Q<Label>();
            if (text != null)
                text.style.color = new StyleColor(active ? StorageChipActiveText : StorageChipInactiveText);
        }

        /// <summary>[270차] 칩1 '재료' 필터 카테고리 — Herb+Meat+Material(InventoryWindowUTK 재료 어휘 동일 원장).</summary>
        public static readonly PlayerInventory.ItemCategory[] StorageChipPrimaryCategories =
            { PlayerInventory.ItemCategory.Herb, PlayerInventory.ItemCategory.Meat, PlayerInventory.ItemCategory.Material };

        /// <summary>[270차] 칩1 '재료' 카테고리 매칭 — 3창 공용 단일소스.</summary>
        public static bool IsStorageChipPrimaryCategory(PlayerInventory.ItemCategory category)
        {
            for (int i = 0; i < StorageChipPrimaryCategories.Length; i++)
                if (StorageChipPrimaryCategories[i] == category) return true;
            return false;
        }

        // ── [241차 전 크래프트 물결 연출] 성공 3페이즈 연출과 실패 3변형 연출 본체는 공용 플레이어(CraftCompletionFxPlayer)로 이관 ──
        //    시간/색 상수(0.72/0.12/0.3/0.35/0.85/0.84/0.25·골드 #D4AF37)도 플레이어 public const 단일 진실원으로 이전.
        //    베이스는 연출 대상 배선(호스트·재료 슬롯·조합 컨테이너·결과 슬롯)만 담당 — 순수 장식 계약 동일.
        private readonly CraftCompletionFxPlayer _craftFx = new CraftCompletionFxPlayer();

        protected virtual bool IsDiscovered(BenchRecipe recipe) => true;
        protected virtual string RateHint(BenchRecipe recipe) => "";
        protected virtual string BenchSubtitle => "CRAFTING";
        protected virtual string CombinationHeading => "조합 레시피 슬롯";
        protected virtual string RecipeHeading => "제작 가능한 레시피 목록";
        protected virtual string DetailHeading => "선택한 결과 상세";
        protected virtual string DetailDescriptionHeading => "레시피 및 아이템 정보";
        protected virtual string StorageHeading => "재료 보관함";
        protected virtual string StorageSource => "플레이어 인벤토리";
        // [270차 Phase A1] §1 분류 칩 슬롯 — 파생별 칩2 라벨/카테고리 주입용(StorageHeading 선례).
        // 칩1 '재료' = 기존 재료 필터 로직 그대로(무수정) · 칩2 = 창별 결과 카테고리(요리=Food · 장비=Weapon+Armor · 물약=Potion+Drug).
        // 상속 계열(요리 화덕/연금술 벤치/무기 제작대)은 override 시 칩 행이 표출되는 확장점 — null(미 override)은 기존 단일 행 연속.
        // 3 창(요리 테이블/무기 제작 패널/물약 제작 패널)은 본 베이스 비상속(UTKWindowBase 직계) → 각 창의 셀 필터 분기에
        // 동일 규약을 파일-로컬로 적용하되 상수/빌더는 본 클래스 진실원(CraftBenchBaseUTK.StorageChip* / BuildStorageChipRow) 단일소스 사용.
        protected virtual string StorageChipPrimaryLabel => "재료";
        protected virtual string StorageChipSecondaryLabel => null;
        protected virtual PlayerInventory.ItemCategory[] StorageChipSecondaryCategories => null;
        protected virtual string CraftActionText => "아이템 제작하기 (CRAFT)";
        // [144차 P2-CRAFT W23] 성공확률 좌측 라벨 슬롯 — 파생별 문구 주입용(v1 "제작 성공 확률"/v2 "조리 성공 확률"/v3 "제조 성공 확률" — 파생 태스크에서 override).
        protected virtual string SuccessRateLabel => "제작 성공 확률";
        // [144차 P2-CRAFT W58] StorageFooter 라벨 슬롯 — PlayerInventory 무게 데이터 부재 → D7 슬롯 표기 계약(CookingWindowUTK C39 선례).
        // kg 위조 금지 — 실사용 슬롯수 표기. 파생 판본이 실무게 데이터를 확보하면 override로 문구 주입.
        protected virtual string StorageFooterWeightLabel => "사용 슬롯";
        protected virtual bool ShowThirdIngredientPlaceholder => false;
        protected virtual IReadOnlyList<string> RecipeFilters => new[] { "전체" };
        protected virtual bool MatchesFilter(BenchRecipe recipe, string filter) => filter == "전체";
        protected virtual PlayerInventory.ItemData GetResultItemData(BenchRecipe recipe)
            => PlayerInventory.GetItemById(recipe.ResultId);
        protected virtual string IngredientDisplayName(string itemId)
        {
            var item = PlayerInventory.GetItemById(itemId);
            return item != null && !string.IsNullOrEmpty(item.displayName) ? item.displayName : itemId;
        }

        protected readonly int SlotCount;
        private readonly UTKSlot[] _slots;
        private readonly string[] _placed;
        private readonly string[] _ghostMatIds;   // [246차] 슬롯별 고스트 재료 id — 미배치 프리뷰(실배치 _placed와 분리)
        private readonly Label _status;
        private readonly Label _rate;
        private Label _detailName;
        private Label _detailRarity;
        private Label _detailDescription;
        private readonly Label _storageStats;
        private readonly Label _storageSourceLabel;
        private Label _storageFooterValue;              // [144차 P2-CRAFT W58] StorageFooter 값 라벨 — 갱신은 RefreshStorage
        private VisualElement _storageProgressFill;     // [144차 P2-CRAFT W58] StorageFooter 진행바 fill — 갱신은 RefreshStorage
        private VisualElement _detailImage;
        private readonly ScrollView _book;
        private readonly VisualElement _filterBar;
        private readonly Button _craftButton;
        private readonly UTKSlot _resultSlot;
        private readonly Label _resultLabel;
        private VisualElement _combinationContainer;   // [제작완료 연출] 조합 영역 컨테이너 — 화이트 플래시 오버레이 호스트
        private readonly VisualElement[] _storageCells = new VisualElement[StorageCellCount];
        private BenchRecipe _matched;
        private BenchRecipe _selected;
        private bool _hasSelection;
        private bool _craftable;
        private string _activeFilter = "전체";
        private bool _refreshing;
        private VisualElement _canvasLayoutRoot;   // [Figma 정합 v3] UIRoot 훅 — 등배수 디자인공간 스케일 재적용용

        // ── [252차 T-C] 프로브 전용 — 보유재료(저장고) 그리드 rect 실측 덤프 상태(로직/값/분기 무변경) ──
        private bool _craftStorageRectDumped;                                    // 개방 후 첫 덤프 완료 플래그 — 재갱신(ExecuteCraft 등) 스팸 방지
        private int _craftStorageRectProbeTicksWaited;                           // 같은 프레임 틱 스킵 카운터 — attach 프레임 레이아웃 완료 후 실측 보장
        private UnityEngine.UIElements.IVisualElementScheduledItem _craftStorageRectProbeTask;   // [252차 T-G] StartingIn(1)+Every(1) 2틱 프로토콜 — tick1 스킵/tick2 덤프(구판 단발은 덤프 틱 부재)

        public VisualElement CraftPanelRoot { get; private set; }
        public VisualElement DetailPanelRoot { get; private set; }
        public VisualElement StoragePanelRoot { get; private set; }

        protected CraftBenchBaseUTK(string title, int slotCount, Vector2 ignoredLegacySize)
            : base(title, CanvasBounds.size, UTKWindowChrome.Frameless)
        {
            SlotCount = slotCount;
            _slots = new UTKSlot[slotCount];
            _placed = new string[slotCount];
            _ghostMatIds = new string[slotCount];   // [246차] 고스트 재료 id 버퍼
            pickingMode = PickingMode.Ignore;
            style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, 0f));
            style.backgroundImage = StyleKeyword.Null;
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = 0f;
            style.left = CanvasBounds.x;
            style.top = CanvasBounds.y;
            _content.style.position = Position.Relative;
            _content.style.width = CanvasBounds.width;
            _content.style.height = CanvasBounds.height;
            _content.style.paddingLeft = _content.style.paddingRight = 0f;
            _content.style.paddingTop = _content.style.paddingBottom = 0f;
            _content.style.backgroundColor = new StyleColor(new Color(0f, 0f, 0f, 0f));
            _content.Clear();

            CraftPanelRoot = CreatePanel("craft-bench-crafting-panel", CraftingPanelBounds);
            DetailPanelRoot = CreatePanel("craft-bench-detail-panel", DetailPanelBounds);
            StoragePanelRoot = CreatePanel("craft-bench-storage-panel", StoragePanelBounds);
            _content.Add(CraftPanelRoot);
            _content.Add(DetailPanelRoot);
            _content.Add(StoragePanelRoot);

            AddPanelHeader(CraftPanelRoot, "craft-bench-crafting-header", title, BenchSubtitle, true);
            AddPanelHeader(DetailPanelRoot, "craft-bench-detail-header", DetailHeading, "SPECIFICATIONS", false);
            AddPanelHeader(StoragePanelRoot, "craft-bench-storage-header", StorageHeading, "INVENTORY", false);

            var filters = new VisualElement { name = "craft-bench-recipe-filters" };
            filters.style.position = Position.Absolute;
            filters.style.left = 24f;
            filters.style.top = 96f;
            filters.style.width = 456f;
            filters.style.height = 37.2f;
            filters.style.flexDirection = FlexDirection.Row;
            filters.style.alignItems = Align.Center;
            CraftPanelRoot.Add(filters);
            _filterBar = filters;

            var combination = CreateRegion("craft-bench-combination-section", new Rect(24f, 152.4f, 456f, 194.4f));
            CraftPanelRoot.Add(combination);
            _combinationContainer = combination;   // [제작완료 연출] 조합 영역 보관 — 플래시 오버레이 호스트
            var comboTitle = MakeLabel(CombinationHeading, 14.4f, UTKColor.TextSecondary);
            comboTitle.name = "craft-bench-combination-heading";
            comboTitle.style.position = Position.Absolute;
            comboTitle.style.left = 19.2f;
            comboTitle.style.top = 19.2f;
            combination.Add(comboTitle);

            var flow = new VisualElement { name = "craft-bench-combination-flow" };
            flow.style.position = Position.Absolute;
            flow.style.left = 19.2f;
            flow.style.top = 52f;
            flow.style.width = 417.6f;
            flow.style.height = 91.2f;
            flow.style.flexDirection = FlexDirection.Row;
            flow.style.alignItems = Align.Center;
            combination.Add(flow);
            bool showThirdSlot = ShowThirdIngredientPlaceholder && slotCount == 2;
            float ingredientSlotSize = showThirdSlot ? 60f : 76.8f;
            for (int i = 0; i < slotCount; i++)
            {
                int index = i;
                var slot = new UTKSlot { name = "BenchSlot_" + index };
                slot.style.width = ingredientSlotSize;
                slot.style.height = ingredientSlotSize;
                slot.style.marginRight = showThirdSlot ? 4f : 7.2f;
                slot.SetRank("common");
                // [144차 P2-CRAFT W18] TierStrip — 배치 전 숨김(데이터 위조 금지), 배치 시 실등급색 표시(SetSlotIcon).
                slot.SetTierStrip(false, UTKColor.TextSecondary);
                // [243차] 재료 슬롯 내부 지오메트리 — 아이콘 = 셀 크기 꽉 참([255차 P4-ICON 후속] iconSize를 가변 셀 크기
                // ingredientSlotSize(76.8=3슬롯 · 60=2슬롯+플레이스홀더)로 전달, 인셋 0 — 구 33.6² 중앙(21.6) 대체) +
                // 카운트 우측정렬(right 7.6/bottom 4.6/h 17, Figma 64:36 → 76.8셀 top 등가 55.2). 현 flex 유실 상태 수리.
                slot.ApplyFigmaSlotGeometry(ingredientSlotSize, BenchSlotIconInset, CountRightInset, CountBottomInset);
                // [246차] 계약 진화(사용자 지시 2026-12-02): 좌클릭=슬롯 재료 상세 설명, 우클릭=제거.
                // 구 좌클릭 CyclePlace(후보 순환 배치)는 폐지 — 배치는 저장고 셀 우클릭 단일 경로로 수렴.
                slot.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button == 0) ShowSlotDetail(index);
                    else if (evt.button == 1) ClearSlot(index);
                });
                _slots[index] = slot;
                flow.Add(slot);
            }
            if (showThirdSlot)
            {
                var placeholder = new UTKSlot { name = "BenchSlotPlaceholder_2", pickingMode = PickingMode.Ignore };
                placeholder.style.width = ingredientSlotSize;
                placeholder.style.height = ingredientSlotSize;
                placeholder.style.marginRight = 4f;
                placeholder.SetRank("common");
                placeholder.SetTierStrip(false, UTKColor.TextSecondary);   // [144차 P2-CRAFT W18] 플레이스홀더 — 실아이콘 부재 → 스트립 숨김 유지
                placeholder.tooltip = "추가 재료 슬롯 (시각 전용)";
                flow.Add(placeholder);
            }
            var arrow = MakeLabel("→", 21.6f, UTKColor.BorderBronze);
            arrow.name = "craft-bench-flow-arrow";
            arrow.style.marginLeft = 4f;
            arrow.style.marginRight = 8f;
            flow.Add(arrow);
            _resultSlot = new UTKSlot { name = "BenchResult" };
            _resultSlot.style.width = showThirdSlot ? 72f : 91.2f;
            _resultSlot.style.height = showThirdSlot ? 72f : 91.2f;
            _resultSlot.SetRank("common");
            _resultSlot.RegisterCallback<PointerDownEvent>(evt => { if (evt.button == 0) ExecuteCraft(); });
            flow.Add(_resultSlot);
            _resultLabel = MakeLabel("", 12f, UTKColor.TextPrimary);
            _resultLabel.style.whiteSpace = WhiteSpace.Normal;
            _resultLabel.style.maxWidth = 90f;
            _resultLabel.style.marginLeft = 8f;
            flow.Add(_resultLabel);
            _status = MakeLabel("재료를 배치하거나 레시피를 선택하세요.", 12f, UTKColor.TextSecondary);
            _status.name = "craft-bench-status";
            _status.style.position = Position.Absolute;
            _status.style.left = 19.2f;
            _status.style.top = 149f;
            _status.style.width = 280f;
            _status.style.whiteSpace = WhiteSpace.Normal;
            combination.Add(_status);
            _rate = MakeLabel("", 13.2f, UTKColor.GuildGreen);
            _rate.name = "craft-bench-success-rate";
            _rate.style.position = Position.Absolute;
            _rate.style.right = 19.2f;
            _rate.style.top = 158f;
            combination.Add(_rate);

            var recipeRegion = CreateRegion("craft-bench-recipe-list-section", new Rect(24f, 386.4f, 456f, 419.2f));
            CraftPanelRoot.Add(recipeRegion);
            var recipeHeading = MakeLabel(RecipeHeading, 14.4f, UTKColor.TextPrimary);
            recipeHeading.name = "craft-bench-recipe-heading";
            recipeRegion.Add(recipeHeading);
            _book = new ScrollView(ScrollViewMode.Vertical) { name = "craft-bench-recipe-list" };
            _book.style.position = Position.Absolute;
            _book.style.left = 0f;
            _book.style.top = 27f;
            _book.style.width = 456f;
            _book.style.height = 392.2f;
            recipeRegion.Add(_book);

            var footer = CreateRegion("craft-bench-craft-footer", new Rect(24f, 824.8f, 456f, 63.2f));
            CraftPanelRoot.Add(footer);
            _craftButton = MakeButton(CraftActionText, ExecuteCraft, "craft-bench-craft-button");
            _craftButton.style.position = Position.Absolute;
            _craftButton.style.left = 0f;
            _craftButton.style.top = 14.4f;
            _craftButton.style.width = 456f;
            _craftButton.style.height = 48.8f;
            footer.Add(_craftButton);

            BuildDetailPanel();
            _storageStats = MakeLabel("사용 슬롯: 0 / 0", 13.2f, UTKColor.TextSecondary);
            _storageStats.name = "craft-bench-storage-capacity";
            _storageStats.style.position = Position.Absolute;
            _storageStats.style.left = 24f;
            _storageStats.style.top = 96f;
            StoragePanelRoot.Add(_storageStats);
            _storageSourceLabel = MakeLabel(StorageSource, 12f, UTKColor.TextSecondary);
            _storageSourceLabel.name = "craft-bench-storage-source";
            _storageSourceLabel.style.position = Position.Absolute;
            _storageSourceLabel.style.left = 24f;
            _storageSourceLabel.style.top = 121f;
            StoragePanelRoot.Add(_storageSourceLabel);
            BuildStorageGrid();
            RebuildFilters();
            ApplyUIToolkitFont(this);
        }

        protected abstract IReadOnlyList<BenchRecipe> Recipes { get; }
        protected abstract bool TryCraft(BenchRecipe recipe, List<string> placedIds, out string message);
        protected virtual void OnCraftSuccess() => ClearAllSlots();

        protected override void OnWindowOpen()
        {
            _craftStorageRectDumped = false;   // [252차 T-C] 프로브 — 개방 전환마다 덤프 1회 재허용(로직 무변경)
            RebuildFilters();
            RebuildBook();
            RefreshMatch();
            RefreshStorage();
        }

        // =====================================================================
        //  [Figma 정합 v3] 등배수 디자인공간 스케일 — 창 박스=CanvasBounds×k, 내부 raw px+scale=k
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
            ApplyBenchLayout();

            // [252차 T-C] 프로브 전용 — attach(root.Add) 완료 후 스케줄(개방당 1회, 로직 무변경).
            // StartingIn(1)은 같은 프레임 패널 업데이트에서 조기 발화할 수 있어, 콜백에서 첫 틱을
            // 스킵해 attach 프레임의 레이아웃 완료 이후(다음 프레임 틱)에 실측한다(1프레임 지연 보장).
            if (_craftStorageRectProbeTask == null && !_craftStorageRectDumped)   // [252차 T-G] 덤프 완료 세션 재예약 방지 — scheduled/완료 마커 1:1 대응 유지
            {
                _craftStorageRectProbeTicksWaited = 0;
                // [252차 T-G] 결함 수리 — 무 Every 단발 스케줄은 유일 틱을 스킵에 소진해 덤프가
                // 미발화였고, 잔여 task 핸들이 재예약까지 봉쇄했다. Every(1)로 둘째 틱 보장,
                // tick2 덤프 후 원샷 정지(스킵 1틱 + 덤프 1틱).
                _craftStorageRectProbeTask = schedule.Execute(DumpCraftStorageRectProbe).StartingIn(1).Every(1);
                Debug.Log("[252차] [CraftStorageRect] scheduled=1 (StartingIn=1ms Every=1ms — tick1 스킵 후 tick2 덤프)");
            }
        }

        private void OnCanvasRootGeometryChanged(GeometryChangedEvent evt) => ApplyBenchLayout();

        private void ApplyBenchLayout()
        {
            if (_canvasLayoutRoot == null) return;
            FigmaCanvasLayout.ApplyDesignSpace(this, _content, CanvasBounds, _canvasLayoutRoot);
        }

        private static VisualElement CreatePanel(string elementName, Rect canvasBounds)
        {
            var panel = new VisualElement { name = elementName };
            panel.AddToClassList("craft-bench-panel");
            panel.style.position = Position.Absolute;
            panel.style.left = canvasBounds.x - CanvasBounds.x;
            panel.style.top = canvasBounds.y - CanvasBounds.y;
            panel.style.width = canvasBounds.width;
            panel.style.height = canvasBounds.height;
            panel.style.overflow = Overflow.Hidden;
            UTKTheme.ApplyFigmaGlass(panel);   // [Figma 63:5/64:337 글래스] @0.85 + #30363D@0.5 1.2px + r14.4
            return panel;
        }

        private static VisualElement CreateRegion(string elementName, Rect bounds)
        {
            var region = new VisualElement { name = elementName };
            region.style.position = Position.Absolute;
            region.style.left = bounds.x;
            region.style.top = bounds.y;
            region.style.width = bounds.width;
            region.style.height = bounds.height;
            region.style.flexDirection = FlexDirection.Column;
            return region;
        }

        private void AddPanelHeader(VisualElement panel, string elementName, string title, string subtitle, bool close)
        {
            var header = CreateRegion(elementName, new Rect(24f, 24f, panel == DetailPanelRoot ? 528f : 456f, 52.8f));
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            header.style.justifyContent = Justify.SpaceBetween;
            var group = new VisualElement();
            group.style.flexDirection = FlexDirection.Row;
            group.style.alignItems = Align.Center;
            var label = MakeLabel(title, 21.6f, UTKColor.TextPrimary);
            label.name = elementName + "-title";
            group.Add(label);
            var sub = MakeLabel(subtitle, 12f, UTKColor.TextSecondary);
            sub.style.marginLeft = 10f;
            group.Add(sub);
            header.Add(group);
            if (close)
            {
                var closeButton = MakeButton("✕", Close, "craft-bench-close-button");
                closeButton.style.width = 32f;
                closeButton.style.height = 32f;
                header.Add(closeButton);
            }
            panel.Add(header);
        }

        private void BuildDetailPanel()
        {
            var nameSection = CreateRegion("craft-bench-detail-name-section", new Rect(24f, 96f, 528f, 75.6f));
            nameSection.style.flexDirection = FlexDirection.Row;
            nameSection.style.alignItems = Align.Center;
            nameSection.style.justifyContent = Justify.SpaceBetween;
            DetailPanelRoot.Add(nameSection);
            _detailName = MakeLabel("레시피를 선택하세요.", 21.6f, UTKColor.TextPrimary);
            _detailName.name = "craft-bench-detail-name";
            _detailName.style.whiteSpace = WhiteSpace.Normal;
            nameSection.Add(_detailName);
            _detailRarity = MakeLabel("", 12f, UTKColor.AccentRare);
            _detailRarity.name = "craft-bench-detail-rarity";
            nameSection.Add(_detailRarity);

            var imageSection = CreateRegion("craft-bench-detail-image-section", new Rect(24f, 190.8f, 528f, 384f));
            imageSection.style.alignItems = Align.Center;
            imageSection.style.justifyContent = Justify.Center;
            imageSection.style.backgroundColor = new StyleColor(UTKTheme.PanelSub);
            DetailPanelRoot.Add(imageSection);
            _detailImage = new VisualElement { name = "craft-bench-detail-actual-item-icon" };
            _detailImage.style.width = 160f;
            _detailImage.style.height = 160f;
            _detailImage.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            _detailImage.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            _detailImage.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            imageSection.Add(_detailImage);

            var description = CreateRegion("craft-bench-detail-description-section", new Rect(24f, 594f, 528f, 294f));
            description.style.paddingLeft = description.style.paddingRight = 19.2f;
            description.style.paddingTop = 19.2f;
            DetailPanelRoot.Add(description);
            var heading = MakeLabel(DetailDescriptionHeading, 15.6f, UTKColor.TextPrimary);
            heading.name = "craft-bench-detail-description-heading";
            description.Add(heading);
            _detailDescription = MakeLabel("", 13.2f, UTKColor.TextSecondary);
            _detailDescription.name = "craft-bench-detail-description";
            _detailDescription.style.marginTop = 12f;
            _detailDescription.style.whiteSpace = WhiteSpace.Normal;
            _detailDescription.style.flexShrink = 1f;
            description.Add(_detailDescription);
        }

        private void BuildStorageGrid()
        {
            var grid = CreateRegion("craft-bench-storage-grid", new Rect(24f, 139.8f, 456f, 537.6f));
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            StoragePanelRoot.Add(grid);
            for (int i = 0; i < StorageCellCount; i++)
            {
                var cell = new VisualElement { name = "craft-bench-storage-cell-" + i };
                cell.style.width = StorageCellSize;
                cell.style.height = StorageCellSize;
                cell.style.marginRight = i % StorageColumnCount == StorageColumnCount - 1 ? 0f : StorageCellGap;
                cell.style.marginBottom = i >= StorageCellCount - StorageColumnCount ? 0f : StorageCellGap;   // [253차 P-B] 말행 갭 절단 — 6행 총합 537.6 == StorageGridBounds.height(오버플로우 0)
                // [242차] 빈 셀 프레임 — Figma 64:337 진실치(r9.6 · fill #21262D@0.60 · stroke #30363D@0.50 1.2px).
                // 기존 PanelSub 불투명 1px 근사 교체 — 그리드 뼈대(크기/마진식)는 무변경.
                cell.style.backgroundColor = new StyleColor(StorageCellFill);
                UTKTheme.ApplyElementBorder(cell, StorageCellStroke, StorageCellStrokeWidth);
                UTKTheme.ApplyRadius(cell, StorageCellRadius);
                grid.Add(cell);
                _storageCells[i] = cell;
            }
        }

        private static Label MakeLabel(string text, float size, Color color)
        {
            var label = new Label(text);
            label.style.fontSize = size;
            label.style.color = new StyleColor(color);
            return label;
        }

        private static Button MakeButton(string text, System.Action action, string elementName)
        {
            var button = new Button(action) { text = text, name = elementName };
            button.style.color = new StyleColor(UTKColor.TextPrimary);
            button.style.backgroundColor = new StyleColor(UTKTheme.PanelSub);
            button.style.borderTopWidth = button.style.borderBottomWidth = button.style.borderLeftWidth = button.style.borderRightWidth = 1f;
            button.style.borderTopColor = button.style.borderBottomColor = button.style.borderLeftColor = button.style.borderRightColor = UTKTheme.Stroke;
            return button;
        }

        private void RebuildFilters()
        {
            _filterBar.Clear();
            foreach (var filter in RecipeFilters)
            {
                string captured = filter;
                var button = MakeButton(filter, () =>
                {
                    _activeFilter = captured;
                    RebuildFilters();
                    RebuildBook();
                }, "craft-bench-filter-" + filter);
                button.style.height = 37.2f;
                button.style.marginRight = 4f;
                button.SetEnabled(captured != _activeFilter);
                _filterBar.Add(button);
            }
        }

        private void RebuildBook()
        {
            _book.Clear();
            foreach (var recipe in Recipes)
            {
                if (!MatchesFilter(recipe, _activeFilter)) continue;
                var row = new VisualElement { name = "craft-bench-recipe-row-" + recipe.ResultId };
                row.style.height = 72f;
                row.style.minHeight = 72f;
                row.style.marginBottom = 7.2f;
                row.style.paddingLeft = 9.6f;
                row.style.paddingRight = 9.6f;
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.backgroundColor = new StyleColor(new Color(1f, 1f, 1f, 0.035f));
                var item = GetResultItemData(recipe);
                var icon = new VisualElement { name = "recipe-result-icon" };
                icon.style.width = icon.style.height = 52.8f;
                if (item != null) icon.style.backgroundImage = UTKTextureSafe.ToBackground(ItemIconDatabase.GetOrCreateIcon(item));
                row.Add(icon);
                var text = new VisualElement();
                text.style.flexGrow = 1f;
                text.style.marginLeft = 12f;
                text.style.flexDirection = FlexDirection.Column;
                text.style.justifyContent = Justify.Center;
                var discovered = IsDiscovered(recipe);
                var name = MakeLabel(discovered ? recipe.ResultName : "?", 14.4f, UTKColor.TextPrimary);
                text.Add(name);
                var mats = MakeLabel(DescribeMats(recipe), 12f, UTKColor.TextSecondary);
                text.Add(mats);
                row.Add(text);
                var captured = recipe;
                row.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button != 0) return;
                    _selected = captured;
                    _hasSelection = true;
                    ApplyRecipeGhost(captured);   // [246차] 고스트 프리뷰 — 구 AutoFill(인벤 자동 채움) 폐지, 실배치는 우클릭 배치 경로
                    _status.text = "레시피 선택 — 보관함 재료를 우클릭으로 배치하세요.";
                    RefreshDetail(captured);
                });
                _book.Add(row);
            }
        }

        private string DescribeMats(BenchRecipe recipe)
        {
            var pieces = new List<string>();
            var seen = new List<string>();
            if (recipe.MatIds == null) return "재료 정보 없음";
            foreach (var id in recipe.MatIds)
            {
                if (string.IsNullOrEmpty(id) || seen.Contains(id)) continue;
                seen.Add(id);
                int count = 0;
                foreach (var candidate in recipe.MatIds) if (candidate == id) count++;
                pieces.Add(IngredientDisplayName(id) + " x" + count);
            }
            return pieces.Count == 0 ? "재료 정보 없음" : string.Join(" · ", pieces);
        }

        private void PlaceFromStorage(string itemId)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (!string.IsNullOrEmpty(_placed[i])) continue;
                if (!CanPlace(itemId, i)) break;
                _placed[i] = itemId;
                SetSlotIcon(i, itemId);
                RefreshMatch();
                return;
            }
            _status.text = "빈 재료 슬롯이 없거나 이 아이템은 현재 레시피 재료가 아닙니다.";
        }

        private bool CanPlace(string itemId, int targetIndex)
        {
            var inv = PlayerInventory.Instance;
            if (inv == null || inv.GetItemCount(itemId) <= 0) return false;
            int alreadyPlaced = 0;
            for (int i = 0; i < _placed.Length; i++) if (_placed[i] == itemId) alreadyPlaced++;
            return alreadyPlaced < inv.GetItemCount(itemId);
        }

        private void SetSlotIcon(int index, string itemId)
        {
            _ghostMatIds[index] = null;   // [246차] 실배치 슬롯 — 고스트 프리뷰 승계(SetIcon이 고스트 자동 해제)
            var item = PlayerInventory.GetItemById(itemId);
            _slots[index].SetIcon(item != null ? ItemIconDatabase.GetOrCreateIcon(item) : null);
        }

        /// <summary>[246차] 레시피 선택 고스트 프리뷰 — 필요 재료를 벤치 슬롯에 반투명 아이콘으로 표시(실배치 아님).
        /// 사용자 승인 UX(2026-12-02): 좌클릭=보기/설명 · 우클릭=배치/제거 — 구 AutoFill(인벤 자동 채움) 폐지.
        /// 이미 실배치된 슬롯은 선명 유지(SetIcon 경로), 고스트는 미배치 슬롯에만 적용(멱등).
        /// 카운트 라벨은 기존 "보유/요구" 형식 유지(Alchemy A8/WeaponForge W18 진실치 — 실보유량 진실 표기) —
        /// 파생 오버레이(RefreshV3/V1SlotsAndResult)는 GhostActive 슬롯을 스킵해 본 경로와 충돌 없음.</summary>
        private void ApplyRecipeGhost(BenchRecipe recipe)
        {
            var inventory = PlayerInventory.Instance;
            for (int i = 0; i < SlotCount; i++)
            {
                if (!string.IsNullOrEmpty(_placed[i])) continue;   // 실배치 슬롯 — 고스트 미적용(선명 유지)
                string matId = recipe.MatIds != null && i < recipe.MatIds.Length ? recipe.MatIds[i] : null;
                if (string.IsNullOrEmpty(matId))
                {
                    _ghostMatIds[i] = null;
                    _slots[i].ClearGhost();
                    _slots[i].SetCount(0);
                    continue;
                }
                _ghostMatIds[i] = matId;
                var item = PlayerInventory.GetItemById(matId);
                _slots[i].SetGhostIcon(item != null ? ItemIconDatabase.GetOrCreateIcon(item) : null);
                int required = 0;
                if (recipe.MatIds != null)
                    foreach (var id in recipe.MatIds) if (id == matId) required++;   // foreach(읽기전용) 규약
                int held = inventory != null ? inventory.GetItemCount(matId) : 0;
                _slots[i].SetCount(held + "/" + required);   // 기존 "보유/요구" 형식(64:360/63:43 진실치)
            }
        }

        /// <summary>[246차] 벤치 슬롯 좌클릭 — 슬롯 재료(실배치 우선, 고스트 폴백) 상세 설명.
        /// 저장고 셀 좌클릭과 동일 상세 경로(ShowIngredientDetail) — 재료 정보를 가운데 상세창에 표기.
        /// 배치/고스트 모두 없으면 기존 선택 레시피 상세(RefreshDetail) 유지.</summary>
        private void ShowSlotDetail(int index)
        {
            string id = !string.IsNullOrEmpty(_placed[index]) ? _placed[index] : _ghostMatIds[index];
            if (!string.IsNullOrEmpty(id))
            {
                ShowIngredientDetail(id);
                return;
            }
            if (_hasSelection) RefreshDetail(_selected);
        }

        /// <summary>[246차] 재료 상세 — 저장고 셀/벤치 슬롯 좌클릭 → 가운데 상세창에 재료 정보 표기.
        /// 기존 상세 렌더 어휘(_detailName/_detailRarity/_detailImage/_detailDescription) 재사용 — 신규 노드 0.</summary>
        private void ShowIngredientDetail(string itemId)
        {
            var item = PlayerInventory.GetItemById(itemId);
            if (item == null) return;
            var inventory = PlayerInventory.Instance;
            int held = inventory != null ? inventory.GetItemCount(itemId) : 0;
            _detailName.text = !string.IsNullOrEmpty(item.displayName) ? item.displayName : itemId;
            _detailRarity.text = item.rarity.ToString().ToUpperInvariant();
            _detailImage.style.backgroundImage = UTKTextureSafe.ToBackground(ItemIconDatabase.GetOrCreateIcon(item));
            var lines = new List<string>();
            if (!string.IsNullOrEmpty(item.description)) lines.Add(item.description);
            lines.Add("보유 수량: " + held);
            _detailDescription.text = string.Join("\n\n", lines);
        }

        private void ClearSlot(int index)
        {
            _placed[index] = null;
            _ghostMatIds[index] = null;   // [246차] 고스트 프리뷰도 함께 해제(SetIcon(null)이 고스트 오파시 원복)
            _slots[index].SetIcon(null);
            if (_hasSelection) ApplyRecipeGhost(_selected);   // [246차] 레시피 선택 유지 시 제거 슬롯에 고스트 복원
            RefreshMatch();
        }

        private void ClearAllSlots()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                _placed[i] = null;
                _ghostMatIds[i] = null;
                _slots[i].SetIcon(null);
            }
            RefreshMatch();
        }

        private void RefreshMatch()
        {
            var placed = new List<string>();
            foreach (var id in _placed) if (!string.IsNullOrEmpty(id)) placed.Add(id);
            _craftable = false;
            _matched = default;
            _resultSlot.SetIcon(null);
            _resultSlot.SetRank("common");
            _resultLabel.text = "";
            _rate.text = "";
            if (placed.Count == 0)
            {
                _status.text = "재료를 배치하거나 레시피를 선택하세요.";
                _craftButton.SetEnabled(false);
                return;
            }
            foreach (var recipe in Recipes)
            {
                var need = new List<string>();
                if (recipe.MatIds != null) foreach (var id in recipe.MatIds) if (!string.IsNullOrEmpty(id)) need.Add(id);
                if (!SameMultiset(need, placed)) continue;
                _matched = recipe;
                _craftable = true;
                _selected = recipe;
                _hasSelection = true;
                var item = GetResultItemData(recipe);
                bool discovered = IsDiscovered(recipe);
                if (discovered)
                {
                    _resultSlot.SetIcon(item != null ? ItemIconDatabase.GetOrCreateIcon(item) : null);
                    _resultSlot.SetRank(item != null ? UTKRarity.ClassForIndex((int)item.rarity) : "common");
                    _resultLabel.text = recipe.ResultName;
                    _rate.text = RateHint(recipe);
                    _status.text = "제작 가능 — " + recipe.ResultName;
                }
                else
                {
                    _resultLabel.text = "?";
                    _status.text = "제작 가능 — 성공 시 레시피를 획득합니다.";
                }
                _craftButton.SetEnabled(true);
                RefreshDetail(recipe);
                return;
            }
            _status.text = "일치하는 제작법이 없습니다.";
            _craftButton.SetEnabled(false);
            if (_hasSelection) RefreshDetail(_selected);
        }

        private static bool SameMultiset(List<string> first, List<string> second)
        {
            if (first.Count != second.Count) return false;
            var pool = new List<string>(second);
            foreach (var item in first)
            {
                int index = pool.FindIndex(candidate => candidate == item);
                if (index < 0) return false;
                pool.RemoveAt(index);
            }
            return pool.Count == 0;
        }

        private void RefreshDetail(BenchRecipe recipe)
        {
            var item = GetResultItemData(recipe);
            string name = IsDiscovered(recipe) ? recipe.ResultName : "미확인 레시피";
            _detailName.text = name;
            _detailRarity.text = item != null ? item.rarity.ToString().ToUpperInvariant() : recipe.rarity.ToString().ToUpperInvariant();
            _detailImage.style.backgroundImage = item != null
                ? UTKTextureSafe.ToBackground(ItemIconDatabase.GetOrCreateIcon(item))
                : null;
            var lines = new List<string>();
            if (item != null && !string.IsNullOrEmpty(item.description)) lines.Add(item.description);
            if (!string.IsNullOrEmpty(recipe.Note)) lines.Add(recipe.Note);
            lines.Add("필요 재료: " + DescribeMats(recipe));
            string rate = RateHint(recipe);
            if (!string.IsNullOrEmpty(rate)) lines.Add(rate);
            if (item == null) lines.Add("결과 아이템 상세 데이터는 등록되어 있지 않습니다.");
            _detailDescription.text = string.Join("\n\n", lines);
        }

        private void RefreshStorage()
        {
            var inventory = PlayerInventory.Instance;
            var all = inventory != null ? inventory.GetAllSlots() : null;
            int occupied = 0;
            if (all != null)
                foreach (var entry in all) if (entry != null && entry.item != null && entry.count > 0) occupied++;
            _storageStats.text = "사용 슬롯: " + occupied + " / " + (all != null ? all.Length : 0);
            _storageSourceLabel.text = StorageSource;
            for (int i = 0; i < _storageCells.Length; i++) _storageCells[i].Clear();
            if (all == null) return;
            int visible = Mathf.Min(StorageCellCount, all.Length);
            for (int i = 0; i < visible; i++)
            {
                var entry = all[i];
                if (entry == null || entry.item == null || entry.count <= 0) continue;
                int capturedIndex = i;
                var slot = new UTKSlot { name = "craft-bench-storage-item-" + i };
                slot.style.position = Position.Absolute;
                slot.style.left = slot.style.top = 0f;
                slot.style.width = Length.Percent(100f);
                slot.style.height = Length.Percent(100f);
                slot.style.marginLeft = slot.style.marginRight = slot.style.marginTop = slot.style.marginBottom = 0f;
                // [242차] 점유 셀 — 슬롯(자식 100%)이 .utk-slot USS 배경으로 셀 프레임을 덮으므로
                // 셀과 동일 프레임 스타일(bg/radius/stroke)을 슬롯 인스턴스에도 지정해 프레임 유지(Figma 64:337).
                slot.style.backgroundColor = new StyleColor(StorageCellFill);
                UTKTheme.ApplyElementBorder(slot, StorageCellStroke, StorageCellStrokeWidth);
                UTKTheme.ApplyRadius(slot, StorageCellRadius);
                slot.SetIcon(ItemIconDatabase.GetOrCreateIcon(entry.item));
                // [262차 Phase F] 카운트 배지 — 진실원 ② digest 64:337 Count fs13.2/600 #8B949E = SetCount(string) 계약
                // (구 SetCount(int)는 USS fs13/#F0F6FC — 이탈 수리).
                slot.SetCount(entry.count.ToString());
                slot.SetRank(UTKRarity.ClassForIndex((int)entry.item.rarity));
                // [262차 Phase F] 티어스트립 — 진실원 ② digest 64:337 TierStrip 81.6×3.6 상단(셀 등급색). 미호출 이탈 수리.
                slot.SetTierStrip(true, TierColorFor((int)entry.item.rarity));
                // [243차] 슬롯 내부 지오메트리 — 아이콘 38.4² 중앙(균등 인셋 21.6) + 카운트 우측정렬 진실원
                // (Figma 64:36 right 7.6/bottom 4.6/h 17). [242차] 원점 (57.6,60) 좌표는 우측정렬 API화로 대체.
                // 미호출 창(기존 어휘 사용처) 렌더 무변화 — UTKControls 참조.
                slot.ApplyFigmaSlotGeometry(StorageSlotIconSize, StorageSlotIconInset, CountRightInset, CountBottomInset);
                slot.tooltip = entry.item.displayName;
                string itemId = entry.item.id;
                // [246차] 계약 진화(사용자 지시 2026-12-02): 우클릭=재료 배치(구 좌클릭 배치 반전),
                // 좌클릭=선택/설명 — 가운데 상세창에 재료 정보(ShowIngredientDetail).
                slot.RegisterCallback<PointerDownEvent>(evt =>
                {
                    if (evt.button == 1) PlaceFromStorage(itemId);
                    else if (evt.button == 0) ShowIngredientDetail(itemId);
                });
                _storageCells[capturedIndex].Add(slot);
            }
        }

        // =====================================================================
        //  [252차 T-C] 프로브 전용 — 보유재료(저장고) 그리드 rect 실측 덤프
        //  로직/값/분기 무변경 — 진단 로그 추가만(부모 QA 게이트 대상). 개방(Show) 후
        //  attach 완료 프레임의 레이아웃이 끝난 다음 틱에 1회 덤프, 이후 갱신은 무음.
        // =====================================================================

        /// <summary>[252차] 그리드 실측 덤프 틱 — 첫 틱(같은 프레임 가능)은 스킵, 둘째 틱(=다음 프레임)에 1회 덤프.
        /// [252차 T-G] Every(1) 반복으로 둘째 틱 존재 보장(구판 단발 스케줄은 첫 틱을 스킵에 소진해 덤프 미발화).</summary>
        private void DumpCraftStorageRectProbe()
        {
            if (_craftStorageRectProbeTicksWaited == 0)
            {
                _craftStorageRectProbeTicksWaited++;   // attach 프레임 틱 스킵 — 레이아웃 1패스 이후 실측(1프레임 지연 보장)
                return;
            }
            StopCraftStorageRectProbeTask();           // 원샷 — 잔여 반복 틱 정지
            if (_craftStorageRectDumped || !IsOpen) return;
            _craftStorageRectDumped = true;
            var cell0 = _storageCells[0];
            var grid = cell0 != null ? cell0.parent : null;
            if (grid == null || panel == null)
            {
                Debug.Log("[252차] [CraftStorageRect] skip: 그리드/패널 미부착 cells=" + _storageCells.Length);
                return;
            }
            var cell1 = _storageCells[1];
            var cell5 = _storageCells[5];    // 행요소 없음(flex 직접 wrap) — 둘째 행 첫 셀로 행 피치 실측
            var cell24 = _storageCells[StorageCellCount - 1];
            float pitchX = cell1 != null ? cell1.worldBound.x - cell0.worldBound.x : float.NaN;
            float pitchY = cell5 != null ? cell5.worldBound.y - cell0.worldBound.y : float.NaN;
            // expected — StorageGridBounds(캔버스 진실원)+[144차] 상수 계산값: 셀 81.6·gap 9.6·stride 91.2,
            // c0은 그리드 원점(패딩 0), 말행 말열 셀은 c0+(4×91.2, 5×91.2) — [253차 P-B] 30셀 6행 기하. deltaC0 = 실측−기대(부모 오프셋/마진 이중부여 정량화).
            float stride = StorageCellSize + StorageCellGap;
            Rect expC0 = new Rect(grid.worldBound.x, grid.worldBound.y, StorageCellSize, StorageCellSize);
            Rect expC24 = new Rect(expC0.x + 4f * stride, expC0.y + (StorageCellCount / StorageColumnCount - 1) * stride, StorageCellSize, StorageCellSize);   // [253차 P-B] 6행 일반화 — 말행 y 피치 5×stride
            var p2 = grid.parent != null ? grid.parent.parent : null;
            var p3 = p2 != null ? p2.parent : null;
            Debug.Log("[252차] [CraftStorageRect] 완료=1 cells=" + _storageCells.Length + "(" + grid.childCount + ")"
                + " grid=" + grid.worldBound
                + " rows=(행요소 없음-직접wrap; c5=" + DescribeProbeElement(cell5)
                + " pitchX=" + pitchX.ToString("F2") + " pitchY=" + pitchY.ToString("F2") + ")"
                + " c0=" + cell0.worldBound + " c1=" + cell1.worldBound + " c24=" + cell24.worldBound
                + " expected=StorageGridBounds" + StorageGridBounds
                + " cell=" + StorageCellSize + " gap=" + StorageCellGap + " stride=" + stride.ToString("F1")
                + " expC0=" + expC0 + " expC24=" + expC24
                + " deltaC0=(" + (cell0.worldBound.x - expC0.x).ToString("F2") + "," + (cell0.worldBound.y - expC0.y).ToString("F2") + ")"
                + " chain=p1:" + DescribeProbeElement(grid.parent) + " → p2:" + DescribeProbeElement(p2) + " → p3:" + DescribeProbeElement(p3)
                + " scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        }

        /// <summary>[252차] 프로브 스케줄 정지(멱등) — 덤프 후/창 닫힘 시 잔여 틱 제거(선례: InventoryWindowUTK.StopRefreshLoop Pause).</summary>
        private void StopCraftStorageRectProbeTask()
        {
            if (_craftStorageRectProbeTask == null) return;
            _craftStorageRectProbeTask.Pause();
            _craftStorageRectProbeTask = null;
        }

        /// <summary>[252차] 부모 체인 덤프용 — name(클래스)@worldBound 한 줄 서식(진단 전용).</summary>
        private static string DescribeProbeElement(VisualElement element)
        {
            return element == null ? "null" : element.name + "(" + element.GetType().Name + ")@" + element.worldBound;
        }

        // =====================================================================
        //  [241차 전 크래프트 물결 연출] 연출 본체는 공용 플레이어(CraftCompletionFxPlayer)로 이관.
        //  베이스는 연출 대상 배선만 위임 — 순수 장식(로직 결합 금지)·16ms 드라이버·탈착 조기 종료·
        //  벡터메시 금지 계약은 플레이어가 단일 보관한다.
        // =====================================================================
        /// <summary>[262차 Phase F] 티어스트립 등급색 — 패널 TierColorFor 선례 동일 토큰(진실원 64:337 스트립 색).</summary>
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

        private void StartCraftCompletionFx()
        {
            // [241차] 성공 3페이즈 — 플레이어 위임(호출부/시그니처 유지, ExecuteCraft 흐름 무변경)
            _craftFx.PlaySuccess(this, _slots, _combinationContainer, _resultSlot);
        }

        /// <summary>[241차 전 크래프트 물결 연출] 실패 연출 — 제네릭 bool 경로는 실패 유형 정보가 없으므로 앰버(재료 보존급) 변형 사용.
        /// 실패 분기 연출 추가는 사용자 지시(2026-12-02 승인)로 계약이 진화한 것임.</summary>
        private void StartCraftFailFx()
        {
            _craftFx.PlayFailure(this, CraftCompletionFxPlayer.CraftFailVariant.MaterialPreserved, _combinationContainer);
        }

        private void ExecuteCraft()
        {
            if (!_craftable) return;
            var placed = new List<string>();
            foreach (var id in _placed) if (!string.IsNullOrEmpty(id)) placed.Add(id);
            bool craftSucceeded = TryCraft(_matched, placed, out string message);   // [제작완료 연출] 성공 판정 지역화 — 기존 분기 흐름 동일
            if (craftSucceeded)
            {
                OnCraftSuccess();
                _status.text = message;
            }
            else
            {
                RefreshMatch();
                _status.text = message;
            }
            RebuildBook();
            RefreshStorage();
            if (craftSucceeded) StartCraftCompletionFx();   // [제작완료 연출] 로직(수령/책갈피/보관함) 전부 반영 후 순수 장식 시작
            else StartCraftFailFx();   // [241차 전 크래프트 물결 연출] 실패 연출 — 로직 전부 반영 후 호출(사용자 지시 2026-12-02 승인)
        }

        protected override void OnWindowClosed()
        {
            base.OnWindowClosed();
            StopCraftStorageRectProbeTask();   // [252차 T-C] 프로브 정리 — 닫힘 시 잔여 스케줄 해제(로직 무변경)
            _craftFx.Cleanup(_slots, _combinationContainer, _resultSlot);   // [241차] 연출 중 창 닫힘 — 잔여 오버레이 제거·scale 원복 플레이어 위임(재창 시 기존 렌더 무변화)
        }
    }
}
